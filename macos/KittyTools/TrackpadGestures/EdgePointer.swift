// 边缘滑动时把指针钉在原处（触控板手势插件，issue #59 E1，2026-11-30，用户拍板：滑着时指针不动、为它加第六处事件拦截，要
// 「辅助功能」授权、只在至少一条边设了动作时才建；PLAN §10「触控板手势」「边缘滑动」）。照 Trackpad Edges（MIT，Copyright 2026
// Jiao77）main.swift 的 updateCursor / warpCursor / mouseEvent：一根手指落在设了动作的边上时记下指针在哪，认出是滑动的那一刻把指针
// 挪回那里，之后滑着的每一次「指针移动」都吞掉、再挪回去；滑动停了（抬起来、离开这条边、落下第二根手指）就松开；0.35 秒没收到这个
// 触控板的帧也松开（触控板断开时可能收不到抬手那一帧，指针要能自己恢复）。
// **全仓库第六处事件拦截**（mac-overlay-panel §11）。红线：
// - 只收「指针移动」（mouseMoved），只在钉着时吞；拖动、点按、滚轮、按键一概不收。会话层、头插、会吞事件
// - 拦截在**单独的线程**上（Thread + 自己的 run loop，同 MediaKeys / ScrollTap / FinderKeys / KeywordTap）：Kitty 主线程卡住时
//   全系统的指针不跟着卡；回调里不碰主线程、不碰 AppKit，只读写 PointerPinShared（Mutex 护着的钉在哪、Atomic 的「拦截建着」）
// - 钉没钉、钉在哪由框架线程（识别器，GestureTracker）写：读指针位置（CGEvent(source: nil).location）、认出滑动那一刻挪回去
//   （CGWarpMouseCursorPosition）都在那条线程上；拦截没建起来时不钉（光挪不吞，指针会一跳一跳）
// - 被系统停掉（回调超时、用户输入）当场重新打开，同时松开（他的做法：停的那一阵钉不住，别留着半截）；回到前台、醒来、辅助功能的
//   名单变了时整条重建（TrackpadGestures.refresh）；建不起来、端口失效记成 failed（设置页说一句），等下一次重建
// - 停：主线程 cancel 线程、往它上面排一个 wake 把 run loop 转停，这边停用并作废拦截、松开，线程退出（同 ScrollTap）
// ponytail: 锁屏时滑边缘照样钉住指针（发键在主线程挡住了）；真有人在登录窗口上碰到再给拦截线程加一个锁屏标记（同 MediaKeys.Shared.locked）

import AppKit
import Synchronization

/// 钉在哪（他的 CursorPin；纯的，时间从外面给，单测喂）：框架线程每帧写、拦截线程每次指针移动读，经 PointerPinShared 的 Mutex
nonisolated struct PointerPin: Equatable, Sendable {
  /// 这么久没收到钉着的那个触控板的帧就松开（他的 0.35 s）
  static let stale = 0.35

  struct Pin: Equatable, Sendable {
    var device: UInt
    var origin: CGPoint
    /// 最近一帧（开机以来的秒数）
    var lastFrame: Double
    /// 认出是滑动了：开始吞指针移动
    var active = false
  }

  private(set) var pin: Pin?

  /// 框架线程上，一个设备的一帧识别完之后（他的 updateCursor）：没在滑就松开（是这个设备钉的才松）；刚落在边上就记下指针在哪
  /// （location 只在这时读）；认出是滑动的那一帧返回要挪回去的位置，别的帧 nil
  mutating func frame(
    device: UInt, phase: FingerGesture.SlidePhase, at now: Double, location: () -> CGPoint?
  ) -> CGPoint? {
    // 别的设备钉着、却很久没来帧（拔掉了、重新枚举换了编号）：当没有
    if let current = pin, current.device != device, now - current.lastFrame > Self.stale {
      pin = nil
    }
    guard phase != .none else {
      if pin?.device == device { pin = nil }
      return nil
    }
    if pin == nil, let origin = location() {
      pin = Pin(device: device, origin: origin, lastFrame: now)
    }
    guard var current = pin, current.device == device else { return nil }
    current.lastFrame = now
    var warp: CGPoint?
    if phase == .sliding, !current.active {
      current.active = true
      warp = current.origin
    }
    pin = current
    return warp
  }

  /// 拦截线程上来了一次指针移动（他的 mouseEvent 里 mouseMoved 那一段）：钉着就返回挪回哪（吞掉这一下）；没钉、还没认出是滑动、
  /// 很久没来帧（顺手松开）是 nil（放行）
  mutating func moved(at now: Double) -> CGPoint? {
    guard let current = pin, current.active else { return nil }
    guard now - current.lastFrame <= Self.stale else {
      pin = nil
      return nil
    }
    return current.origin
  }

  /// 松开（挪不回去、拦截被系统停了一下、换了识别器）
  mutating func release() { pin = nil }
}

/// 框架线程、拦截线程、主线程共用的：钉在哪、拦截建着几个（重建时新的建好了、旧的还没撤完那一下会是 2，同 ScrollShared）。
/// NSObject：主线程要往拦截线程上排 wake
nonisolated final class PointerPinShared: NSObject, Sendable {
  let pin = Mutex(PointerPin())
  let listening = Atomic<Int>(0)

  /// 框架线程上，一个设备的一帧识别完之后：照这个设备上滑动走到哪了钉 / 松，认出滑动的那一刻把指针挪回去。拦截没建着时不钉
  func frame(device: UInt, phase: FingerGesture.SlidePhase) {
    guard listening.load(ordering: .relaxed) > 0 else {
      pin.withLock { $0.release() }
      return
    }
    let now = ProcessInfo.processInfo.systemUptime
    let warp = pin.withLock { state in
      state.frame(device: device, phase: phase, at: now) { CGEvent(source: nil)?.location }
    }
    if let warp, CGWarpMouseCursorPosition(warp) != .success {
      pin.withLock { $0.release() }
    }
  }

  /// 排到拦截线程上：把这一轮 run loop 转停（线程已经 cancel，随后退出）
  @objc func wake() { CFRunLoopStop(CFRunLoopGetCurrent()) }
}

/// 拦截的起停（主线程，TrackpadGestures 拿着）
@MainActor final class EdgePointer {
  let shared = PointerPinShared()
  private var thread: Thread?
  /// 起过第几条线程：建不起来的回调晚到时（这期间已经重建过）认得出不是现在这条
  private var generation = 0
  /// 授权显示有、拦截却建不起来（或者端口自己失效了）：不每次偏好变化都重试，等下一次 reset（设置页照它说一句）
  private(set) var failed = false

  /// 要不要拦（至少一条边设了动作、有辅助功能授权）：没变不动
  func apply(on: Bool) {
    guard on else {
      failed = false
      stop()
      return
    }
    guard thread == nil, !failed else { return }
    generation += 1
    let current = generation
    thread = Self.start(shared: shared) { [weak self] in
      Task { @MainActor in self?.tapFailed(current) }
    }
  }

  /// 回到前台、醒来、辅助功能的名单变了：拆掉，下一次 apply 重建（建不起来那次也再试）
  func reset() {
    failed = false
    stop()
  }

  private func tapFailed(_ failedGeneration: Int) {
    guard thread != nil, failedGeneration == generation else { return }
    thread = nil
    failed = true
  }

  private func stop() {
    guard let thread else { return }
    thread.cancel()
    shared.perform(#selector(PointerPinShared.wake), on: thread, with: nil, waitUntilDone: false)
    self.thread = nil
  }

  // MARK: 拦截线程上

  /// 只在拦截线程上用：拦截的端口（被系统停掉时要拿它重新打开）
  nonisolated private final class Box {
    let shared: PointerPinShared
    var port: CFMachPort?

    init(shared: PointerPinShared) { self.shared = shared }
  }

  /// 起一条拦截线程：建拦截、转 run loop，直到 stop。建不起来、端口自己失效了（不是 stop 停的）时调 failed（在那条线程上调）
  nonisolated private static func start(
    shared: PointerPinShared, failed: @escaping @Sendable () -> Void
  ) -> Thread {
    let thread = Thread {
      if !run(shared: shared) { failed() }
    }
    thread.name = "kitty.edge-pointer"
    thread.qualityOfService = .userInteractive
    thread.start()
    return thread
  }

  /// 线程的全部；false = 拦截没建起来，或者没让它停它自己停了
  nonisolated private static func run(shared: PointerPinShared) -> Bool {
    let box = Box(shared: shared)
    guard
      let port = CGEvent.tapCreate(
        tap: .cgSessionEventTap, place: .headInsertEventTap, options: .defaultTap,
        eventsOfInterest: CGEventMask(1) << CGEventMask(CGEventType.mouseMoved.rawValue),
        callback: { _, type, event, refcon in
          guard let refcon else { return Unmanaged.passUnretained(event) }
          let box = Unmanaged<Box>.fromOpaque(refcon).takeUnretainedValue()
          // 这条线程只转 CFRunLoop：自动释放的东西要自己清（同 MediaKeys）
          let swallow = autoreleasepool { EdgePointer.handle(box, type) }
          return swallow ? nil : Unmanaged.passUnretained(event)
        }, userInfo: Unmanaged.passUnretained(box).toOpaque())
    else { return false }
    box.port = port
    CFRunLoopAddSource(
      CFRunLoopGetCurrent(), CFMachPortCreateRunLoopSource(nil, port, 0), .commonModes)
    CGEvent.tapEnable(tap: port, enable: true)
    shared.listening.add(1, ordering: .relaxed)
    // 一直转到 stop（cancel + 排一个 wake 把这一轮转停）。端口失效了（.finished：没有源了）就退出，不空转
    while !Thread.current.isCancelled {
      if CFRunLoopRunInMode(.defaultMode, 3600, false) == .finished { break }
    }
    shared.listening.subtract(1, ordering: .relaxed)
    shared.pin.withLock { $0.release() }
    CGEvent.tapEnable(tap: port, enable: false)
    CFMachPortInvalidate(port)
    withExtendedLifetime(box) {}
    return Thread.current.isCancelled
  }

  /// 一条事件来了：吞不吞（true = 吞掉）。只在拦截线程上调，不碰 AppKit
  nonisolated private static func handle(_ box: Box, _ type: CGEventType) -> Bool {
    switch type {
    case .tapDisabledByTimeout, .tapDisabledByUserInput:
      // 先判这个（这时 event 里是什么没有保证），当场重新打开、松开
      if let port = box.port { CGEvent.tapEnable(tap: port, enable: true) }
      box.shared.pin.withLock { $0.release() }
      return false
    case .mouseMoved:
      let now = ProcessInfo.processInfo.systemUptime
      guard let origin = box.shared.pin.withLock({ $0.moved(at: now) }) else { return false }
      guard CGWarpMouseCursorPosition(origin) == .success else {
        box.shared.pin.withLock { $0.release() }
        return false
      }
      return true
    default:
      return false
    }
  }
}
