// 触控板手势插件（issue #59 第 2 批，拍板页 https://claude.ai/artifact/YZGddAG3tNeKwEHBQwaLhg「全部按推荐」，
// PLAN §10「触控板手势」）：三到五根手指轻点、双击、长按，单指在四个角轻点、双击（2026-11-28），做设置里给它们绑的全局动作或启动器命令；
// 单指顺着四条边滑动调亮度、音量（2026-11-30 E1，EdgeSlides.swift）、切换 App（E2，AppSwitcher.swift）、快进快退（E2，方向键），
// 滑着时指针钉在原处（EdgePointer.swift，第六处事件拦截）。
// `Shell/Touchpad` 的一个订阅者（和启动台的捏合共用一路触点，macOS 15 上也能用）：插件添加着、至少有一种绑了此刻用得上的东西
// （或者至少一条边设了动作、有辅助功能授权）才订，不然退订（apply：启动时、偏好变了时 AppDelegate 调，没变不动）。
// 框架线程上每帧交给 Mutex 里的识别器（GestureTracker：每个设备一个 FingerGesture），认出一下、而且这种手指数（这个角）绑了东西才
// DispatchQueue.main.async 回主线程——收帧和派回去的闭包都在 nonisolated 的静态函数里建（G1：工程默认 MainActor 隔离，在主线程
// 上下文里建的闭包到了框架线程上一执行就 trap），框架线程上不碰主线程状态（mac-native §3）。
// 主线程上轻点过一遍 TapDispatch（这种手指数没绑双击就当场算轻点，拍板 B1；绑了就等 0.29 s 看有没有第二下）。真的去做（快捷键页
// 「在这些 App 里停用」、状态屏、正在录快捷键）由 AppDelegate 的 perform 管。Touchpad 重新枚举设备之后（醒来、插拔）换一个新的
// 识别器、丢掉在等的那一下。
// 角落的一下**让给系统的点按**（2026-11-28 角落拍板）：开着「轻点来点按」时系统可能把它当成一次点按，拇指在下面两个角快快按下去一下
// 也像轻点；那次点按我们吞不掉（不建事件拦截、不要辅助功能），所以这一下不做。绑了角落时挂着鼠标按下的全局 + 本地监听（只记时刻，
// 本地的原样放过），主线程收到角落的一下后等 ClickYield.after 再看前后有没有鼠标按下（ClickYield.coincides），有就扔掉、连这个角
// 在等的第一下一起作废，没有才过 TapDispatch。
// 打字时（最近 1 秒按过键）落下的一根不开角落和边缘滑动、认出滑动那一刻鼠标键按着的不算滑动（第七轮体检 E9，systemBusy）。
// 边缘滑动：识别器每走满一步才派一次回主线程（不是每帧），主线程照这条边的设置打触感（HapticCadence，按设备记）、发媒体键
// （EdgeEffect.perform）；状态屏开着、锁屏时不发（allowsEdges）。钉指针不经主线程：识别器每帧把这个设备上滑动走到哪了交给
// EdgePointer 的共享状态。发键和钉指针都要辅助功能授权：没有授权时边缘不开滑动（当普通的挪指针），回到前台、醒来、
// 辅助功能的名单变了（分布式通知，等一秒）时照现在的授权重来一遍（refresh，同平滑滚动）。
// 切换 App、快进快退要知道前台换到了谁：有边设了这两种时听 NSWorkspace 的激活通知（watchFront），记进切换 App 的先后、告诉识别器
// （快进快退的边只在前台是浏览器、视频播放器时开，开了以后前台换了就停）。切换 App 每一步都重重地打一下触感（他的 emphasis），
// 停下时 commit（抬起来）才换过去；换识别器、退订时不换、收起面板。
// 三到五指按下去的点按算轻点（E3，他的 capturedClick）：有手指数绑了轻点或双击、有辅助功能授权时，EdgePointer 那处另建一个收鼠标键
// 的拦截，平时关着：识别器每帧看有没有能认领的手指搭着（settleClicks），有才打开；按下时问识别器认不认领（claimClick），认领了的那次
// 点按整个吞掉、抬起时交一次轻点（clickFingers 定哪几种手指数接）。

import AppKit
import Carbon.HIToolbox
import Foundation
import Synchronization

/// 框架线程上的那一半：每个设备一个识别器（Mutex 里），认出一下、这种手指数（这个角）要听才交给 `onEvent`。
/// 快进快退的边只在前台是浏览器、视频播放器时开，开了以后前台换了 App 就停（他的 permitsSlide / slideTargets）：前台是谁由主线程
/// 在它换了时写进来（setFront），每个设备记下开这一段时的前台。**必须 `nonisolated`**（G1，同 PinchTracker）
nonisolated final class GestureTracker: Sendable {
  /// 前台 App：pid（0 = 不知道）、bundle id（按下去的点按看限定的 App）、能不能快进快退
  struct Front: Equatable, Sendable {
    var pid: pid_t = 0
    var bundle: String?
    var seeks = false
  }

  /// 一个设备上的识别器，和快进快退开这一段时的前台（没在快进快退是 nil）
  private struct Entry {
    var gesture = FingerGesture()
    var target: pid_t?
  }

  private let gestures = Mutex<[UInt: Entry]>([:])
  private let front = Mutex(Front())
  /// 哪几种手指数绑了轻点或双击、绑了长按
  private let taps: Set<Int>
  private let holds: Set<Int>
  /// 哪几个角绑了轻点或双击
  private let corners: Set<FingerGesture.Corner>
  /// 设了动作的边和每步多远；前台不能快进快退时开得了的那几条（去掉快进快退的边）
  private let edges: [FingerGesture.Edge: Double]
  private let withoutSeek: [FingerGesture.Edge: Double]
  private let seekEdges: Set<FingerGesture.Edge>
  /// 几根手指按下去的点按算轻点（E3）：手指数 → 它的轻点、双击各限定在哪个 App（nil = 哪里都做）
  private let clicks: [Int: [String?]]
  /// 边缘滑动时钉指针、接点按的拦截开不开（有边设了动作、有手指数要接点按时才有）
  private let pin: PointerPinShared?
  /// 此刻在打字、鼠标键按着（FingerGesture.update 的 busy，E9）：订阅时给 TrackpadGestures.systemBusy，单测给定值
  private let busy: @Sendable () -> Bool
  /// 设备、认出的那一下、那一帧的时间
  let onEvent: @Sendable (UInt, FingerGesture.Event, Double) -> Void

  init(
    taps: Set<Int>, holds: Set<Int>, corners: Set<FingerGesture.Corner>,
    edges: [FingerGesture.Edge: Double] = [:], seekEdges: Set<FingerGesture.Edge> = [],
    clicks: [Int: [String?]] = [:], pin: PointerPinShared? = nil,
    busy: @escaping @Sendable () -> Bool = { false },
    onEvent: @escaping @Sendable (UInt, FingerGesture.Event, Double) -> Void
  ) {
    self.busy = busy
    self.taps = taps
    self.holds = holds
    self.corners = corners
    self.edges = edges
    self.seekEdges = seekEdges
    withoutSeek = edges.filter { !seekEdges.contains($0.key) }
    self.clicks = clicks
    self.pin = pin
    self.onEvent = onEvent
  }

  /// 前台换了（主线程，NSWorkspace 的激活通知）
  func setFront(_ value: Front) { front.withLock { $0 = value } }

  /// 拦截线程上来了一次鼠标按下（他的 mouseEvent 里按下那一段）：哪个设备上正按着三到五根没挪过的手指、这种手指数的轻点或双击
  /// 在前台这个 App 里做，就把那一下记成用掉了（抬起来不再算轻点）、返回设备和手指数，这次点按归它；不是 nil（点按照常）
  func claimClick() -> (device: UInt, fingers: Int)? {
    guard !clicks.isEmpty else { return nil }
    let bundle = front.withLock { $0.bundle }
    return gestures.withLock { table in
      for (device, var entry) in table {
        guard let fingers = claimable(entry.gesture, bundle: bundle),
          entry.gesture.consumePress() != nil
        else { continue }
        table[device] = entry
        return (device, fingers)
      }
      return nil
    }
  }

  /// 这一下按下去能不能认领（claimClick、settleClicks 共用）：按着的手指数要接、在前台这个 App 里做
  private func claimable(_ gesture: FingerGesture, bundle: String?) -> Int? {
    guard let fingers = gesture.pressCandidate,
      clicks[fingers]?.contains(where: { $0 == nil || $0 == bundle }) == true
    else { return nil }
    return fingers
  }

  /// 接点按的拦截照现在开关（每帧之后；拦截线程吞完一次之后）：哪个设备上的那一下能认领就开（EdgePointer 文件头）
  func settleClicks() {
    guard !clicks.isEmpty, let pin else { return }
    let bundle = front.withLock { $0.bundle }
    pin.settleClicks {
      gestures.withLock { table in
        table.values.contains { claimable($0.gesture, bundle: bundle) != nil }
      }
    }
  }

  /// 吞掉的那次点按抬起来了：手指一直没挪过（按着拖过的不算；手指已经全抬起来了的当没挪过）才交一次轻点（同全抬起来时认出的
  /// 轻点，主线程照样分轻点 / 双击）
  func deliverTap(device: UInt, fingers: Int) {
    guard gestures.withLock({ $0[device]?.gesture.isStill ?? true }) else { return }
    onEvent(device, .tap(fingers: fingers), ProcessInfo.processInfo.systemUptime)
  }

  func feed(device: UInt, frame: TouchFrame) {
    let front = self.front.withLock { $0 }
    // ponytail: busy（两次 CGEventSource 的跨进程读）在锁里调，拦截线程的 claimClick 这时要等它；只在一根手指落在角上 / 设了
    // 动作的边上、认出滑动的那一刻调（一次手势最多两次），挪到锁外得先在锁外把这一帧要不要问算一遍。真有人觉得按下去的点按慢了再挪
    let (event, phase) = gestures.withLock {
      table -> (FingerGesture.Event?, FingerGesture.SlidePhase) in
      var entry = table[device] ?? Entry()
      let event = entry.gesture.update(
        frame.touches, at: frame.time, slides: front.seeks ? edges : withoutSeek,
        allowed: entry.target.map { $0 == front.pid } ?? true, busy: busy)
      // 快进快退的一段开出来的那一帧记下前台；停了清掉
      entry.target =
        entry.gesture.slideEdge.map(seekEdges.contains) == true
        ? entry.target ?? front.pid : nil
      table[device] = entry.gesture.idle ? nil : entry
      return (event, entry.gesture.slidePhase)
    }
    if !edges.isEmpty { pin?.frame(device: device, phase: phase) }
    settleClicks()
    guard let event else { return }
    let wanted =
      switch event {
      case .tap(let fingers): taps.contains(fingers)
      case .hold(let fingers): holds.contains(fingers)
      case .corner(let corner): corners.contains(corner)
      // 只有设了动作的边开得了滑动
      case .slide, .slideEnded: true
      }
    if wanted { onEvent(device, event, frame.time) }
  }
}

/// 主线程上一下轻点怎么办（他的 handleTap；纯的，时间从外面给）
struct TapDispatch {
  enum Step: Equatable {
    case fire(TrackpadGesture)
    /// 绑了双击：等 TapSequence.interval 再 expire
    case wait(TapSequence.Pending)
    case none
  }

  private var sequence = TapSequence()

  mutating func tap(
    device: UInt, source: TrackpadGesture.Source, at time: Double,
    bound: (TrackpadGesture) -> Bool
  ) -> Step {
    let single = TrackpadGesture(source, .tap)
    let double = TrackpadGesture(source, .doubleTap)
    guard bound(double) else { return bound(single) ? .fire(single) : .none }
    guard let pending = sequence.tap(.init(device: device, source: source), at: time) else {
      return .fire(double)
    }
    return .wait(pending)
  }

  /// 等够了：第一下没凑成双击就当轻点（轻点没绑就什么都不做）
  mutating func expire(_ pending: TapSequence.Pending, bound: (TrackpadGesture) -> Bool)
    -> TrackpadGesture?
  {
    guard sequence.takeSingle(pending) else { return nil }
    let single = TrackpadGesture(pending.key.source, .tap)
    return bound(single) ? single : nil
  }

  /// 这个设备上这一种在等的第一下作废（角落的一下让给了点按：前后两下里有一下是点按，就都不算）
  mutating func cancel(device: UInt, source: TrackpadGesture.Source) {
    sequence.cancel(.init(device: device, source: source))
  }
}

/// 角落的一下让给系统的点按（纯的，时间都是开机以来的秒数：NSEvent.timestamp 和 systemUptime 同一个钟；MultitouchSupport 给的帧时间
/// 是另一个钟，别拿来比）
enum ClickYield {
  /// 主线程收到那一下之前这么久里按下过鼠标就算：真按下去的那一下，按下在抬起之前（轻点最长 0.34 s，再加上派回主线程的那一点）
  static let before = 0.5
  /// 之后这么久里：「轻点来点按」的那次点按是系统认出轻点之后才发的，送到全局监听也要一会儿；也是收到之后等多久再定
  static let after = 0.15

  /// 主线程在 `time` 收到的那一下，前后有没有鼠标按下
  static func coincides(tapAt time: Double, mouseDowns: [Double]) -> Bool {
    mouseDowns.contains { $0 >= time - before && $0 <= time + after }
  }
}

/// 触控板手势的监听（AppDelegate 拿着）。NSObject：听分布式通知要 deliverImmediately（selector 的写法）
@MainActor
final class TrackpadGestures: NSObject {
  /// 在 Touchpad 上订的那一份
  static let key = "trackpadGestures"

  /// 订着时听哪几种（纯的，单测喂）
  struct Listening: Equatable {
    var taps: Set<Int>
    var holds: Set<Int>
    var corners: Set<FingerGesture.Corner> = []
    /// 设了动作的边和每步多远（有辅助功能授权时才有）
    var edges: [FingerGesture.Edge: Double] = [:]
    /// 其中设了快进快退的（只在浏览器、视频播放器在前台时开）
    var seekEdges: Set<FingerGesture.Edge> = []
    /// 几根手指按下去的点按算轻点（有辅助功能授权时才有，clickFingers）
    var clicks: [Int: [String?]] = [:]
  }

  /// 真的去做（AppDelegate 接：动作走 run、命令走启动器；停用的 App、状态屏、录快捷键时不做）
  var perform: (TrackpadGestureTarget) -> Void = { _ in }
  /// 此刻能不能发边缘滑动的键（AppDelegate 接：状态屏开着、锁屏时不发）
  var allowsEdges: () -> Bool = { true }

  /// 钉指针的拦截（设置页看它建没建起来）
  let pointer = EdgePointer()
  private let switcher = AppSwitcher()
  /// 在听 NSWorkspace 的激活通知（有边设了切换 App、快进快退）
  private var watchingFront = false
  private var bindings = TrackpadGestureBindings(text: "")
  /// 四条边的设置（apply 时读好）
  private var slides: [FingerGesture.Edge: EdgeSlide] = [:]
  /// 每个设备的触感节奏
  private var cadences: [UInt: HapticCadence] = [:]
  /// 订着时的那一份；nil = 没在听
  private var listening: Listening?
  private var tracker: GestureTracker?
  private var dispatch = TapDispatch()
  /// 每次订 / 退订换一代：派回主线程的旧手势、旧的「等第二下」看到代号变了就不做（同 TouchpadWatcher）
  private var generation = 0
  /// 绑了角落时挂着的鼠标按下监听（全局 + 本地），和最近的几次按下（开机以来的秒数）
  private var clickMonitors: [Any] = []
  private var mouseDowns: [Double] = []

  override init() {
    super.init()
    // 辅助功能授权可能刚给 / 刚收回、钉指针的拦截可能在睡着时被系统停了而通知没到：回到前台、醒来时照现在的授权重来一遍
    NotificationCenter.default.addObserver(
      self, selector: #selector(refresh), name: NSApplication.didBecomeActiveNotification,
      object: nil)
    NSWorkspace.shared.notificationCenter.addObserver(
      self, selector: #selector(refresh), name: NSWorkspace.didWakeNotification, object: nil)
    // 本 App 几乎从不在前台：分布式通知要 deliverImmediately（同平滑滚动）
    DistributedNotificationCenter.default().addObserver(
      self, selector: #selector(accessibilityChanged), name: .init("com.apple.accessibility.api"),
      object: nil, suspensionBehavior: .deliverImmediately)
  }

  /// 系统设置里改了辅助功能的名单：这一刻读授权可能还是旧的，等一秒再来
  @objc nonisolated private func accessibilityChanged() {
    Task { @MainActor [weak self] in
      try? await Task.sleep(for: .seconds(1))
      self?.refresh()
    }
  }

  /// 照现在的授权重来一遍：钉指针的拦截整条重建（建不起来那次也再试）
  @objc private func refresh() {
    pointer.reset()
    apply()
  }

  /// 绑了这几种、这几条边设了动作时听什么：轻点、双击都要认轻点；一种都没有 = 不听
  static func listening(
    for gestures: [TrackpadGesture], edges: [FingerGesture.Edge: Double] = [:],
    seekEdges: Set<FingerGesture.Edge> = []
  ) -> Listening? {
    var listening = Listening(taps: [], holds: [], corners: [], edges: edges, seekEdges: seekEdges)
    for gesture in gestures {
      switch (gesture.source, gesture.kind) {
      case (.fingers(let fingers), .hold): listening.holds.insert(fingers)
      case (.fingers(let fingers), _): listening.taps.insert(fingers)
      case (.corner(let corner), _): listening.corners.insert(corner)
      }
    }
    return listening == Listening(taps: [], holds: []) ? nil : listening
  }

  /// 照插件添没添加、绑了什么、边设了什么订 / 退订（启动时、偏好变了时）：要听的没变不动（G8：别把正在按着的那一下清掉）。
  /// 边缘滑动要辅助功能授权（发键、钉指针）：没有就不开滑动，同时不建钉指针的拦截
  func apply() {
    let defaults = UserDefaults.standard
    bindings = TrackpadGestureBindings(
      text: defaults.string(forKey: Prefs.trackpadGestureBindings) ?? "")
    slides = EdgeSlide.all(in: defaults)
    let added = Feature.trackpadGestures.isOn
    var edges = added ? EdgeSlide.steps(slides) : [:]
    if !edges.isEmpty, !Permissions.isAccessibilityTrusted { edges = [:] }
    let effects = Set(edges.keys.compactMap { slides[$0]?.effect })
    let seekEdges = Set(edges.keys.filter { slides[$0]?.effect == .seek })
    var wanted =
      added ? Self.listening(for: bindings.active, edges: edges, seekEdges: seekEdges) : nil
    if wanted != nil, Permissions.isAccessibilityTrusted {
      wanted?.clicks = Self.clickFingers(
        bindings, threeFingerDrag: TrackpadSystemConflicts.current().drag)
    }
    let clicks = !(wanted?.clicks.isEmpty ?? true)
    pointer.apply(pin: !edges.isEmpty, clicks: clicks)
    watchFront(effects.contains(.switchApps) || effects.contains(.seek) || clicks)
    guard wanted != listening else { return }
    listening = wanted
    if wanted == nil { stop() } else { subscribe() }
  }

  /// 哪几种手指数按下去的点按算轻点（他的 mouseEvent：绑了轻点或双击的）、各限定在哪个 App。系统的三指拖移开着时三指不算——
  /// 三指一放上去系统就发按下、拖动，算成轻点就把三指拖移整个吞了
  /// ponytail: 三指拖移的开关只在 apply 时读（偏好变了、回到前台、醒来）；在系统设置里刚打开、还没切回来的那一阵三指拖移会被吞
  static func clickFingers(_ bindings: TrackpadGestureBindings, threeFingerDrag: Bool) -> [Int:
    [String?]]
  {
    var clicks: [Int: [String?]] = [:]
    for gesture in bindings.active where gesture.kind != .hold {
      guard let fingers = gesture.fingers, !(fingers == 3 && threeFingerDrag) else { continue }
      clicks[fingers, default: []].append(bindings.apps[gesture])
    }
    return clicks
  }

  /// 授权显示有、钉指针的拦截却建不起来（设置页说一句）
  var edgesFailed: Bool { pointer.failed }

  /// 换一个新的识别器订上（同一个 key：Touchpad 只换快照，设备不动）
  private func subscribe() {
    guard let listening else { return }
    generation += 1
    dispatch = TapDispatch()
    cadences = [:]
    // 换识别器（重新枚举过设备、编号变了）：旧的钉着的那一下松开，切到一半的不换
    pointer.shared.pin.withLock { $0.release() }
    switcher.cancel()
    let tracker = GestureTracker(
      taps: listening.taps, holds: listening.holds, corners: listening.corners,
      edges: listening.edges, seekEdges: listening.seekEdges, clicks: listening.clicks,
      pin: listening.edges.isEmpty && listening.clicks.isEmpty ? nil : pointer.shared,
      busy: Self.systemBusy,
      onEvent: Self.forwarder(to: self, generation: generation))
    tracker.setFront(Self.front(NSWorkspace.shared.frontmostApplication))
    pointer.shared.replaceClicks(listening.clicks.isEmpty ? nil : tracker)
    watchClicks(!listening.corners.isEmpty)
    self.tracker = tracker
    Touchpad.shared.subscribe(
      Self.key, consumer: Self.consumer(feeding: tracker),
      onReset: { [weak self] in
        // 重新枚举过设备：旧的设备编号和做到一半的手势都作废
        guard let self, self.tracker != nil else { return }
        self.subscribe()
      })
  }

  private func stop() {
    generation += 1
    dispatch = TapDispatch()
    cadences = [:]
    switcher.cancel()
    watchClicks(false)
    pointer.shared.replaceClicks(nil)
    guard tracker != nil else { return }
    tracker = nil
    Touchpad.shared.unsubscribe(Self.key)
  }

  /// 框架线程上收帧的那一下：在 nonisolated 的上下文里建，闭包不会被推成 MainActor（G1）
  nonisolated static func consumer(feeding tracker: GestureTracker) -> TouchConsumer {
    { device, frame in tracker.feed(device: device, frame: frame) }
  }

  /// 认出的那一下派回主线程：同上，在 nonisolated 的上下文里建（它是在框架线程上被调的，G1）。带上框架线程交出来的那一刻
  /// （开机以来的秒数：触感只跟着手指现在的位置，晚到的不打，HapticCadence）；帧自己的时间是另一个钟，不拿来比
  nonisolated static func forwarder(
    to owner: TrackpadGestures, generation: Int
  ) -> @Sendable (UInt, FingerGesture.Event, Double) -> Void {
    { [weak owner] device, event, _ in
      let sampled = ProcessInfo.processInfo.systemUptime
      DispatchQueue.main.async {
        MainActor.assumeIsolated {
          guard let owner, owner.generation == generation else { return }
          owner.received(event, device: device, sampledAt: sampled)
        }
      }
    }
  }

  /// 最近这么多秒里按过键就不认长按、落下的一根不开角落和边缘滑动（E9）
  nonisolated static let typingQuiet = 1.0
  /// 系统记的最后一次按下和本 App 最后一次发键差不到这么多秒，就是本 App 发的（OwnKeys）
  nonisolated static let ownKeySlack = 0.05

  /// 正在打字（纯函数）：两手掌搭在触控板边上打字时会被认成四指长按（2026-11-28 真机探针），手掌又不抬起来、不算轻点；搭在边上、
  /// 角上会开出边缘滑动、角落轻点（第七轮体检 E9）。多指轻点不挡：复制完马上四指轻点开剪贴板是常见用法。
  /// 最后一次按下是本 App 自己发的（快进快退的 ← / →、手势绑的键、粘贴的 ⌘V：离现在的秒数和 secondsSinceOwnKey 差不到
  /// ownKeySlack）不算（E9 评审：不然快进快退 1 秒内再划一下不开滑动、角落连点第二下被吞）
  nonisolated static func isTyping(secondsSinceKey: Double, secondsSinceOwnKey: Double = .infinity)
    -> Bool
  {
    secondsSinceKey < typingQuiet && !(abs(secondsSinceKey - secondsSinceOwnKey) < ownKeySlack)
  }

  /// 此刻在不在打字：读系统的最后一次按下（CGEventSource，跨进程、不碰 AppKit）和 OwnKeys
  nonisolated static func typingNow() -> Bool {
    let sinceKey = CGEventSource.secondsSinceLastEventType(
      .combinedSessionState, eventType: .keyDown)
    let sinceOwn = ProcessInfo.processInfo.systemUptime - OwnKeys.lastSent
    return isTyping(secondsSinceKey: sinceKey, secondsSinceOwnKey: sinceOwn)
  }

  /// 识别器的 busy（E9）：正在打字，或者鼠标左键按着（按下去拖着沿边走）。读的是系统的按键 / 按钮状态（CGEventSource，跨进程、
  /// 不碰 AppKit），框架线程上调；只在一根手指落在角上 / 边上、认出滑动的那一刻调
  nonisolated static func systemBusy() -> Bool {
    CGEventSource.buttonState(.combinedSessionState, button: .left) || typingNow()
  }

  private func received(_ event: FingerGesture.Event, device: UInt, sampledAt sampled: Double) {
    switch event {
    case .slide(let edge, let steps): slide(edge, steps: steps, device: device, sampledAt: sampled)
    case .slideEnded(_, let commit):
      cadences[device]?.endStroke()
      // 切换 App：抬起来才换过去（这个触控板上没在切时什么都不做）；状态屏开着、锁屏时不换
      switcher.finish(device: device, commit: commit && allowsEdges())
    case .hold(let fingers):
      guard !Self.typingNow() else { return }
      fire(TrackpadGesture(fingers: fingers, kind: .hold))
    case .tap(let fingers): tap(.fingers(fingers), device: device)
    case .corner(let corner):
      // 先等系统的点按送到（ClickYield.after）：前后有鼠标按下就让给它，这个角在等的第一下一起作废；之后照手指的轻点走，
      // 两下都晚同样的一截，双击的间隔不变
      let received = ProcessInfo.processInfo.systemUptime
      let current = generation
      Task { [weak self] in
        try? await Task.sleep(for: .seconds(ClickYield.after))
        guard let self, self.generation == current else { return }
        guard !ClickYield.coincides(tapAt: received, mouseDowns: self.mouseDowns) else {
          self.dispatch.cancel(device: device, source: .corner(corner))
          return
        }
        self.tap(.corner(corner), device: device)
      }
    }
  }

  /// 边缘滑动走了几步（他的 move）：照这条边的设置先打触感、再发键（切换 App 是挪选中、弹出面板）。状态屏开着、锁屏时不做；
  /// 快进快退时前台不是浏览器、视频播放器了不发（识别器那边按激活通知停这一段，这里是通知还没到的那一下）
  private func slide(
    _ edge: FingerGesture.Edge, steps: Int, device: UInt, sampledAt sampled: Double
  ) {
    guard let slide = slides[edge], slide.effect != .off, allowsEdges() else { return }
    switch slide.effect {
    case .switchApps:
      guard switcher.move(device: device, steps: steps, slots: slide.slots) else { return }
    case .seek:
      guard EdgeEffect.seeks(NSWorkspace.shared.frontmostApplication?.bundleIdentifier) else {
        return
      }
    case .off, .brightness, .volume: break
    }
    var cadence = cadences[device] ?? HapticCadence()
    let pulse = cadence.step(
      slide.haptics, count: abs(steps), emphasis: slide.effect == .switchApps, sampledAt: sampled,
      now: ProcessInfo.processInfo.systemUptime)
    cadences[device] = cadence
    pulse?.play(on: device)
    slide.effect.perform(steps: steps, fine: slide.fineAdjust && slide.effect.hasFineAdjust)
  }

  /// 一下轻点过 TapDispatch。双击按主线程收到的时刻算（同他的 handleTap），不按框架给的帧时间：等第二下的 0.29 s 也是从主线程
  /// 收到时起算，主线程卡一下时两边才对得上（不然第一下先被当成轻点做掉、第二下又开一轮，评审）
  private func tap(_ source: TrackpadGesture.Source, device: UInt) {
    let now = ProcessInfo.processInfo.systemUptime
    switch dispatch.tap(device: device, source: source, at: now, bound: isBound) {
    case .fire(let gesture): fire(gesture)
    case .wait(let pending):
      let current = generation
      Task { [weak self] in
        try? await Task.sleep(for: .seconds(TapSequence.interval))
        guard let self, self.generation == current,
          let gesture = self.dispatch.expire(pending, bound: self.isBound)
        else { return }
        self.fire(gesture)
      }
    case .none: break
    }
  }

  /// 开始 / 停止听前台换成了谁（有边设了切换 App、快进快退才听）
  private func watchFront(_ on: Bool) {
    guard on != watchingFront else { return }
    watchingFront = on
    let center = NSWorkspace.shared.notificationCenter
    let name = NSWorkspace.didActivateApplicationNotification
    if on {
      center.addObserver(self, selector: #selector(appActivated(_:)), name: name, object: nil)
    } else {
      center.removeObserver(self, name: name, object: nil)
    }
  }

  @objc private func appActivated(_ note: Notification) {
    let app = note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication
    if let app { switcher.activated(app) }
    tracker?.setFront(Self.front(app))
  }

  /// 交给识别器的前台：pid、能不能快进快退
  static func front(_ app: NSRunningApplication?) -> GestureTracker.Front {
    GestureTracker.Front(
      pid: app?.processIdentifier ?? 0, bundle: app?.bundleIdentifier,
      seeks: EdgeEffect.seeks(app?.bundleIdentifier))
  }

  /// 挂上 / 摘掉鼠标按下的监听（绑了角落才挂；不要授权）。只记时刻，本地的原样放过
  private func watchClicks(_ on: Bool) {
    guard on != !clickMonitors.isEmpty else { return }
    mouseDowns = []
    guard on else {
      clickMonitors.forEach(NSEvent.removeMonitor)
      clickMonitors = []
      return
    }
    let downs: NSEvent.EventTypeMask = [.leftMouseDown, .rightMouseDown, .otherMouseDown]
    let global = NSEvent.addGlobalMonitorForEvents(matching: downs) { [weak self] event in
      MainActor.assumeIsolated { self?.mouseDown(at: event.timestamp) }
    }
    let local = NSEvent.addLocalMonitorForEvents(matching: downs) { [weak self] event in
      MainActor.assumeIsolated { self?.mouseDown(at: event.timestamp) }
      return event
    }
    clickMonitors = [global, local].compactMap { $0 }
  }

  /// 记一次鼠标按下；只留最近一秒的（够 ClickYield 看）
  private func mouseDown(at time: Double) {
    mouseDowns.removeAll { $0 < time - 1 }
    mouseDowns.append(time)
  }

  /// 前台是这个 App 时这一种做不做（限定了 App 的只在那个 App 里，他的 applies(to:)）：轻点 / 双击怎么分也看它——双击只在别的
  /// App 里设了时，这里的轻点不等
  private func isBound(_ gesture: TrackpadGesture) -> Bool {
    bindings.applies(gesture, front: NSWorkspace.shared.frontmostApplication?.bundleIdentifier)
  }

  private func fire(_ gesture: TrackpadGesture) {
    guard isBound(gesture), let target = bindings[gesture] else { return }
    perform(target)
  }

  /// 发一个组合给前台 App（他的 sendKey）：按下、抬起各一条、带修饰键，发到 HID 层（同真按了一下；要「辅助功能」授权）
  static func send(_ key: HotKey) {
    OwnKeys.sent()
    for down in [true, false] { keyEvent(key, down: down)?.post(tap: .cghidEventTap) }
  }

  /// 一条按键事件。方向键照真键盘带上「小键盘」「Fn」两位（不带的话系统的 ⌃↑ 这类快捷键认不出）
  /// ponytail: 只补了方向键；F 键、Home / End 这些真键盘也带 Fn 位，有人录了发出去不灵再补
  static func keyEvent(_ key: HotKey, down: Bool) -> CGEvent? {
    let event = CGEvent(
      keyboardEventSource: nil, virtualKey: CGKeyCode(key.keyCode), keyDown: down)
    var flags: CGEventFlags = []
    if key.modifiers & UInt32(cmdKey) != 0 { flags.insert(.maskCommand) }
    if key.modifiers & UInt32(shiftKey) != 0 { flags.insert(.maskShift) }
    if key.modifiers & UInt32(optionKey) != 0 { flags.insert(.maskAlternate) }
    if key.modifiers & UInt32(controlKey) != 0 { flags.insert(.maskControl) }
    if (kVK_LeftArrow...kVK_UpArrow).contains(Int(key.keyCode)) {
      flags.formUnion([.maskNumericPad, .maskSecondaryFn])
    }
    event?.flags = flags
    return event
  }

  /// 系统动作（他的 PressEffect）：静音发媒体键（刘海岛插件开着「音量和亮度」时它接住、画在刘海上），调度中心打开系统自带的
  /// 「调度中心」App（他发 ⌃↑；系统设置里改过这个键、关了的照样能开），别的发系统的快捷键
  static func perform(_ action: TrackpadSystemAction) {
    switch action {
    case .mute:
      for down in [true, false] {
        EdgeEffect.mediaKey(.mute, down: down, fine: false)?.post(tap: .cghidEventTap)
      }
    case .missionControl:
      NSWorkspace.shared.open(URL(filePath: "/System/Applications/Mission Control.app"))
    default:
      if let keys = action.keys { send(keys) }
    }
  }
}
