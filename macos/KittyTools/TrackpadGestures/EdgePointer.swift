// 边缘滑动时把指针钉在原处（触控板手势插件，issue #59 E1，2026-11-30，用户拍板：滑着时指针不动、为它加第六处事件拦截，要
// 「辅助功能」授权、只在至少一条边设了动作时才建；PLAN §10「触控板手势」「边缘滑动」）。照 Trackpad Edges（MIT，Copyright 2026
// Jiao77）main.swift 的 updateCursor / warpCursor / mouseEvent：一根手指落在设了动作的边上时记下指针在哪，认出是滑动的那一刻把指针
// 挪回那里，之后滑着的每一次「指针移动」都吞掉、再挪回去；滑动停了（抬起来、离开这条边、落下第二根手指）就松开；0.35 秒没收到这个
// 触控板的帧也松开（触控板断开时可能收不到抬手那一帧，指针要能自己恢复）。
// 同一处拦截另管「几根手指按下去的点按算轻点」（E3，2026-11-30，照他的 capturedClick）：三到五根手指没挪过、按了下去，这种手指数
// 绑了轻点或双击（在前台这个 App 里做）时，把这次点按的按下、拖动、抬起都吞掉，抬起时交一次轻点（ClickCapture；识别器那一下
// 记成用掉了，抬手时不再重复算）。角落不接（照旧让给系统的点按）。
// **全仓库第六处事件拦截**（mac-overlay-panel §11）。红线：
// - 钉指针的那个只收「指针移动」（mouseMoved，有边设了动作时），只在钉着时吞，**平时也关着**（2026-12-25 对标排查 input-A2：开着
//   就要全系统的每一次指针移动都等这条线程回话）：手指落在设了动作的边上（记下指针在哪）才打开，松开就关（settlePin，框架线程每帧；
//   「很久没来帧」那条路在拦截线程上关）。滚轮、按键一概不收。会话层、头插、会吞事件
// - 接点按的是同一条线程上另一个拦截，收左右键的按下、拖动、抬起，**平时关着**（2026-12-13：会吞事件的拦截收着鼠标键，就算原样
//   放行，每一下点击也要等这条线程回话——企业微信点卡片卡顿那次，§11「会吞事件的拦截都不收鼠标按下 / 抬起」）：识别器看到哪个
//   触控板上搭着三到五根没挪过、这种手指数在前台这个 App 里要接的手指（能认领）才打开，吞着一次点按时开到它的抬起，别的时候关上
//   （settleClicks，框架线程每帧、拦截线程吞完一次之后看；没被认领的手指搭到 0.55 s 就算长按、不能认领了，所以每次最多开约半秒）。
//   只吞归了手势的那一次。先后：要先看到那一帧、打开拦截，按下才吞得到；赶不上的那一下照常点按、抬手也算轻点（同没授权时）
// - 拦截在**单独的线程**上（Thread + 自己的 run loop，同 MediaKeys / ScrollTap / FinderKeys / KeywordTap）：Kitty 主线程卡住时
//   全系统的指针不跟着卡；回调里不碰主线程、不碰 AppKit，只读写 PointerPinShared（Mutex 护着的钉在哪、接点按的那一份和它的开关，
//   Atomic 的「拦截建着」），接点按时另调识别器（GestureTracker 的 claimClick / deliverTap，它自己的锁；轻点经它投回主线程）
// - 钉没钉、钉在哪由框架线程（识别器，GestureTracker）写：读指针位置（CGEvent(source: nil).location）、认出滑动那一刻挪回去
//   （CGWarpMouseCursorPosition）都在那条线程上；拦截没建起来时不钉（光挪不吞，指针会一跳一跳）
// - 被系统停掉（回调超时、用户输入）：钉指针的松开、当成关着，下一帧还在滑就重新钉上、打开；接点按的该开着才重新打开。回到前台、
//   醒来、辅助功能的名单变了时整条重建（TrackpadGestures.refresh）；建不起来、端口失效记成 failed（设置页说一句），等下一次重建
// - 停：主线程 cancel 线程、往它上面排一个 wake 把 run loop 转停，这边停用并作废拦截、松开，线程退出（同 ScrollTap）
// ponytail: 锁屏时滑边缘照样钉住指针（发键在主线程挡住了）；真有人在登录窗口上碰到再给拦截线程加一个锁屏标记（同 MediaKeys.Shared.locked）

import AppKit
import Observation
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
  /// 很久没来帧（顺手松开；还没认出是滑动的也松，不然触控板断开后拦截一直开着）是 nil（放行）
  mutating func moved(at now: Double) -> CGPoint? {
    guard let current = pin else { return nil }
    guard now - current.lastFrame <= Self.stale else {
      pin = nil
      return nil
    }
    return current.active ? current.origin : nil
  }

  /// 松开（挪不回去、拦截被系统停了一下、换了识别器）
  mutating func release() { pin = nil }
}

/// 按下去的点按算轻点（他的 capturedClick；纯的，单测喂）：拦截线程上每来一次鼠标键的事件问它吞不吞
nonisolated struct ClickCapture: Sendable {
  /// 吞着的这一次：哪个键的抬起、拖动，归哪个设备几根手指
  struct Held: Equatable, Sendable {
    var up: CGEventType
    var drag: CGEventType
    var device: UInt
    var fingers: Int
  }

  /// 在接点按的识别器（主线程订阅时放进来；没有手指数要接时 nil）
  var tracker: GestureTracker?
  private(set) var held: Held?

  /// 一次鼠标键的事件：吞不吞，吞掉的那次抬起来了交给谁。claim 是识别器认领（GestureTracker.claimClick）
  mutating func event(_ type: CGEventType, claim: () -> (device: UInt, fingers: Int)?)
    -> (swallow: Bool, tap: (device: UInt, fingers: Int)?)
  {
    if let current = held {
      if type == current.drag { return (true, nil) }
      if type == current.up {
        held = nil
        return (true, (current.device, current.fingers))
      }
      return (false, nil)
    }
    let pair: (CGEventType, CGEventType)? =
      switch type {
      case .leftMouseDown: (.leftMouseUp, .leftMouseDragged)
      case .rightMouseDown: (.rightMouseUp, .rightMouseDragged)
      default: nil
      }
    guard let (up, drag) = pair, let claimed = claim() else { return (false, nil) }
    held = Held(up: up, drag: drag, device: claimed.device, fingers: claimed.fingers)
    return (true, nil)
  }

  /// 拦截被系统停了一下：吞着的那次作废（抬起照常放行，他的做法）
  mutating func reset() { held = nil }
}

/// 框架线程、拦截线程、主线程共用的：钉在哪、接点按的那一份和它的拦截开没开、拦截建着几个（重建时新的建好了、旧的还没撤完那一下
/// 会是 2，同 ScrollShared）。NSObject：主线程要往拦截线程上排 wake
nonisolated final class PointerPinShared: NSObject, Sendable {
  let pin = Mutex(PointerPin())
  let clicks = Mutex(ClickCapture())
  let listening = Atomic<Int>(0)

  /// 两个拦截的开关（都平时关着）
  fileprivate let clickGate = TapGate()
  fileprivate let pinGate = TapGate()

  /// 接点按的、钉指针的拦截现在开着没有（单测、实机核对看）
  var clicksArmed: Bool { clickGate.isArmed }
  var pinArmed: Bool { pinGate.isArmed }

  /// 接点按的拦截开不开：能认领（claimable：三到五根没挪过的手指搭着、这种手指数在前台这个 App 里要接）或者正吞着一次 = 开，别的关。
  /// 框架线程每帧、拦截线程吞完一次之后（回调返回以后，不在它自己的回调里关它）、主线程换识别器时调。锁的先后：开关 → 识别器 /
  /// clicks，反过来的没有
  func settleClicks(claimable: () -> Bool) {
    clickGate.settle { claimable() || clicks.withLock { $0.held != nil } }
  }

  /// 钉指针的拦截开不开：记着指针在哪（手指在设了动作的边上）= 开。框架线程每帧、拦截线程松开之后（同上，回调返回以后）调
  func settlePin() {
    pinGate.settle { pin.withLock { $0.pin != nil } }
  }

  /// 换接点按的识别器（主线程：订、换识别器、退订）：吞着的那次作废，拦截先关上，等新识别器的帧
  func replaceClicks(_ tracker: GestureTracker?) {
    clicks.withLock { $0 = ClickCapture(tracker: tracker) }
    settleClicks { false }
  }

  /// 框架线程上，一个设备的一帧识别完之后：照这个设备上滑动走到哪了钉 / 松（拦截跟着开 / 关），认出滑动的那一刻把指针挪回去。
  /// 拦截没建着时不钉
  func frame(device: UInt, phase: FingerGesture.SlidePhase) {
    defer { settlePin() }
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

/// 一个平时关着的拦截的开关：端口（现在那条拦截线程上的：建好放进来、退出时拿走）、开着没有
nonisolated private final class TapGate: Sendable {
  private struct State {
    var port: GatedTapPort?
    var armed = false
  }

  private let state = Mutex(State())

  var isArmed: Bool { state.withLock { $0.armed } }

  /// 该开就开、该关就关，变了才动拦截。wanted 在锁里算：几处一起调时后开关的那个看的是最新的状态
  func settle(_ wanted: () -> Bool) {
    state.withLock {
      let on = wanted()
      guard on != $0.armed else { return }
      $0.armed = on
      $0.port?.enable(on)
    }
  }

  /// 拦截线程上：拦截建好了（建出来就关着），该开着才打开
  func publish(_ port: GatedTapPort) {
    state.withLock {
      $0.port = port
      if $0.armed { port.enable(true) }
    }
  }

  /// 拦截线程退出前：拿走自己那个（重建时旧线程退得晚，别拿走新线程的）
  func withdraw(_ port: GatedTapPort) {
    state.withLock { if $0.port === port { $0.port = nil } }
  }

  /// 被系统停了一下：该开着才重新打开（自己关上的别打开）
  func reenable() {
    state.withLock { if $0.armed { $0.port?.enable(true) } }
  }

  /// 停用的通知来了：是系统停的就当成关着（下一次 settle 该开再开），返回 true。自己关上来的那一条不用管，见 isSystemStop
  func markStopped() -> Bool {
    state.withLock {
      let port = $0.port
      guard EdgePointer.isSystemStop(armed: $0.armed, enabled: port?.isEnabled == true) else {
        return false
      }
      $0.armed = false
      return true
    }
  }
}

/// 平时关着的那两个拦截的端口（一条拦截线程各一个）。CFMachPort 不是 Sendable，框架线程、拦截线程都要开关它：端口只在这个锁里建、碰
nonisolated private final class GatedTapPort: Sendable {
  typealias Callback =
    @convention(c) @Sendable (
      CGEventTapProxy, CGEventType, CGEvent, UnsafeMutableRawPointer?
    ) -> Unmanaged<CGEvent>?

  private let port = Mutex<CFMachPort?>(nil)

  /// 拦截线程上：建出来（callback 拿到的是 shared）、当场关上（平时关着）、挂上这条线程的运行环；建不起来是 nil
  init?(_ types: [CGEventType], shared: PointerPinShared, callback: @escaping Callback) {
    let built = port.withLock { slot in
      slot = CGEvent.tapCreate(
        tap: .cgSessionEventTap, place: .headInsertEventTap, options: .defaultTap,
        eventsOfInterest: EdgePointer.mask(types), callback: callback,
        userInfo: Unmanaged.passUnretained(shared).toOpaque())
      guard let tap = slot else { return false }
      CGEvent.tapEnable(tap: tap, enable: false)
      CFRunLoopAddSource(
        CFRunLoopGetCurrent(), CFMachPortCreateRunLoopSource(nil, tap, 0), .commonModes)
      return true
    }
    guard built else { return nil }
  }

  /// 开 / 关（变了才调，TapGate 看）
  func enable(_ on: Bool) {
    port.withLock { if let tap = $0 { CGEvent.tapEnable(tap: tap, enable: on) } }
  }

  var isEnabled: Bool { port.withLock { $0.map { CGEvent.tapIsEnabled(tap: $0) } ?? false } }

  /// 系统没把它作废（拦截线程的运行环每转一圈看）
  var isValid: Bool { port.withLock { $0.map { CFMachPortIsValid($0) } ?? false } }

  /// 拦截线程退出时：关上、作废
  func close() {
    port.withLock {
      if let tap = $0 {
        CGEvent.tapEnable(tap: tap, enable: false)
        CFMachPortInvalidate(tap)
      }
      $0 = nil
    }
  }
}

/// 拦截的起停（主线程，TrackpadGestures 拿着）。可观察的只有 failed：设置页开着时建不起来也当场说（第七轮体检 U11）
@MainActor @Observable final class EdgePointer {
  @ObservationIgnored let shared = PointerPinShared()
  @ObservationIgnored private var thread: Thread?
  /// 起过第几条线程：建不起来的回调晚到时（这期间已经重建过）认得出不是现在这条
  @ObservationIgnored private var generation = 0
  /// 授权显示有、拦截却建不起来（或者端口自己失效了）：不每次偏好变化都重试，等下一次 reset（设置页照它说一句）
  private(set) var failed = false
  /// 建着的是哪两个拦截
  @ObservationIgnored private var built = (pin: false, clicks: false)

  /// 要不要拦：pin = 至少一条边设了动作，clicks = 有手指数要接按下去的点按（都要辅助功能授权，调用方看）。没变不动，变了重建
  func apply(pin: Bool, clicks: Bool) {
    guard pin || clicks else {
      if failed { failed = false }
      stop()
      return
    }
    if thread != nil, (pin, clicks) != built { stop() }
    guard thread == nil, !failed else { return }
    generation += 1
    built = (pin, clicks)
    let current = generation
    thread = Self.start(shared: shared, pin: pin, clicks: clicks) { [weak self] in
      Task { @MainActor in self?.tapFailed(current) }
    }
  }

  /// 钉指针的拦截收的：只有指针移动——平时关着，手指在设了动作的边上时才开（PointerPinShared.settlePin）。**不许有鼠标键**（单测锁住）
  nonisolated static let pinTypes: [CGEventType] = [.mouseMoved]
  /// 接点按的拦截收的：左右键的按下、拖动、抬起——平时关着，能认领、吞着一次时才开（PointerPinShared.settleClicks）
  nonisolated static let clickTypes: [CGEventType] = [
    .leftMouseDown, .leftMouseUp, .leftMouseDragged, .rightMouseDown, .rightMouseUp,
    .rightMouseDragged,
  ]

  nonisolated static func mask(_ types: [CGEventType]) -> CGEventMask {
    types.reduce(0) { $0 | CGEventMask(1) << CGEventMask($1.rawValue) }
  }

  /// 回到前台、醒来、辅助功能的名单变了：拆掉，下一次 apply 重建（建不起来那次也再试）
  func reset() {
    if failed { failed = false }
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

  /// 起一条拦截线程：建拦截、转 run loop，直到 stop。建不起来、端口自己失效了（不是 stop 停的）时调 failed（在那条线程上调）
  nonisolated private static func start(
    shared: PointerPinShared, pin: Bool, clicks: Bool, failed: @escaping @Sendable () -> Void
  ) -> Thread {
    let thread = Thread {
      if !run(shared: shared, pin: pin, clicks: clicks) { failed() }
    }
    thread.name = "kitty.edge-pointer"
    thread.qualityOfService = .userInteractive
    thread.start()
    return thread
  }

  /// 线程的全部；false = 拦截没建起来，或者没让它停它自己停了
  nonisolated private static func run(shared: PointerPinShared, pin: Bool, clicks: Bool) -> Bool {
    // 回调在这条线程上调；它只转 CFRunLoop，自动释放的东西要自己清（同 MediaKeys）
    let pinPort =
      pin
      ? GatedTapPort(pinTypes, shared: shared) { _, type, event, refcon in
        guard let refcon else { return Unmanaged.passUnretained(event) }
        let shared = Unmanaged<PointerPinShared>.fromOpaque(refcon).takeUnretainedValue()
        let swallow = autoreleasepool { EdgePointer.handlePin(shared, type) }
        return swallow ? nil : Unmanaged.passUnretained(event)
      } : nil
    guard pinPort != nil || !pin else { return false }
    let clickPort =
      clicks
      ? GatedTapPort(clickTypes, shared: shared) { _, type, event, refcon in
        guard let refcon else { return Unmanaged.passUnretained(event) }
        let shared = Unmanaged<PointerPinShared>.fromOpaque(refcon).takeUnretainedValue()
        let swallow = autoreleasepool { EdgePointer.handleClick(shared, type) }
        return swallow ? nil : Unmanaged.passUnretained(event)
      } : nil
    guard clickPort != nil || !clicks else {
      pinPort?.close()
      return false
    }
    // 两个都是建出来就关着：照现在该不该开着开关
    if let pinPort { shared.pinGate.publish(pinPort) }
    if let clickPort { shared.clickGate.publish(clickPort) }
    shared.listening.add(1, ordering: .relaxed)
    // 一直转到 stop（cancel + 排一个 wake 把这一轮转停）。端口失效了就退出、不空转：两个拦截时一个失效了，运行环不会因为没有源了
    // 自己停，所以每处理一个事件回来看一眼（同 ScrollTap）
    while !Thread.current.isCancelled, pinPort?.isValid ?? true, clickPort?.isValid ?? true {
      _ = CFRunLoopRunInMode(.defaultMode, 3600, true)
    }
    shared.listening.subtract(1, ordering: .relaxed)
    shared.pin.withLock { $0.release() }
    shared.settlePin()
    // 吞着的那次点按不在这里作废：重建时旧线程退出得晚，会清掉新拦截刚吞下的按下（那次抬起就漏给 App、轻点丢了）；
    // 留着由新的拦截接住抬起，换识别器、退订时 TrackpadGestures 整份换掉
    if let clickPort {
      shared.clickGate.withdraw(clickPort)
      clickPort.close()
    }
    if let pinPort {
      shared.pinGate.withdraw(pinPort)
      pinPort.close()
    }
    return Thread.current.isCancelled
  }

  /// 收到停用的通知，是不是系统停的：记着开、端口却关着才是。自己每关一次也来一条（15.7、27.3 都是），可能晚到、这中间又开过了，
  /// 都不用管。**收到通知不许再关**：关已经关着的还会再来一条，关了又来停不下来，不碰触控板也占半个核（PR #124）
  nonisolated static func isSystemStop(armed: Bool, enabled: @autoclosure () -> Bool) -> Bool {
    armed && !enabled()
  }

  /// 钉指针的拦截来了一条事件（它开着才来）：吞不吞（true = 吞掉）。只在拦截线程上调，不碰 AppKit
  nonisolated private static func handlePin(_ shared: PointerPinShared, _ type: CGEventType) -> Bool
  {
    switch type {
    case .tapDisabledByTimeout, .tapDisabledByUserInput:
      // 先判这个（这时 event 里是什么没有保证）：系统停的就松开、当成关着，下一帧还在滑就重新钉上、打开
      if shared.pinGate.markStopped() { shared.pin.withLock { $0.release() } }
      return false
    case .mouseMoved:
      let now = ProcessInfo.processInfo.systemUptime
      let (origin, pinned) = shared.pin.withLock { ($0.moved(at: now), $0.pin != nil) }
      if let origin, CGWarpMouseCursorPosition(origin) == .success { return true }
      if origin != nil { shared.pin.withLock { $0.release() } }
      // 松开了（很久没来帧、挪不回去）：不会再有帧来关它，自己关——回调返回以后，不在它自己的回调里关
      if origin != nil || !pinned {
        CFRunLoopPerformBlock(CFRunLoopGetCurrent(), CFRunLoopMode.defaultMode.rawValue) {
          shared.settlePin()
        }
      }
      return false
    default:
      return false
    }
  }

  /// 接点按的拦截来了一条事件（它开着才来）：吞不吞。只在拦截线程上调，不碰 AppKit
  nonisolated fileprivate static func handleClick(_ shared: PointerPinShared, _ type: CGEventType)
    -> Bool
  {
    switch type {
    case .tapDisabledByTimeout, .tapDisabledByUserInput:
      // 先判这个：该开着才重新打开，吞着的那次作废（抬起照常放行，他的做法）。自己关上来的那一条也作废：认领了、还没记成吞着的
      // 那一瞬间框架线程刚好关上它，抬起就收不到了，留着会吞掉下一次点击的抬起
      shared.clickGate.reenable()
      shared.clicks.withLock { $0.reset() }
      return false
    case .leftMouseDown, .leftMouseUp, .leftMouseDragged, .rightMouseDown, .rightMouseUp,
      .rightMouseDragged:
      // 认领在锁外面做（识别器有自己的锁；吞着一次时、不是按下时不认领）。held 只在这条线程上改，两次进锁之间不会变
      let (tracker, idle) = shared.clicks.withLock { ($0.tracker, $0.held == nil) }
      guard let tracker else { return false }
      let claimed =
        idle && (type == .leftMouseDown || type == .rightMouseDown) ? tracker.claimClick() : nil
      let result = shared.clicks.withLock { $0.event(type) { claimed } }
      if let tap = result.tap {
        tracker.deliverTap(device: tap.device, fingers: tap.fingers)
        // 吞完了这一次：回调返回以后再看还要不要开着（手指可能已经抬起来、不会再来帧了；不在它自己的回调里关它）
        CFRunLoopPerformBlock(CFRunLoopGetCurrent(), CFRunLoopMode.defaultMode.rawValue) {
          tracker.settleClicks()
        }
      }
      return result.swallow
    default:
      return false
    }
  }
}
