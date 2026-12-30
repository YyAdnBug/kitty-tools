// 平滑滚动的事件拦截（拍板 C2：放在 Kitty 里单独的一条线程上；全仓库第三处事件拦截，mac-overlay-panel §11）。
// 会话层加了注解的那一点、尾插、会吞事件的拦截，只收滚轮（2026-12-17 B6：原来头插，同一点上排在后面的别的工具——
// BetterTouchTool、Hammerspoon 这类——收到的是改过的帧，「在菜单栏上拨滚轮调音量」这种设置会失效；同类工具也是尾插。
// 2026-11-24 issue #50 从会话层挪过来：这一点上的滚轮带着系统定好的目标进程，帧要照它投）；三种鼠标按下另走同一点上
// 一个只听的（2026-11-30，企业微信点聊天卡片卡顿：鼠标按下
// 进了会吞事件的拦截，就算原样放行，每一下点击也要等这条线程回话才往下送；同类工具同一个坑，改成只听才好）。
// 为什么不在主线程（同状态屏的 InputBlock 那样）：会吞事件的拦截在回调返回之前，这一下滚动谁都收不到；挂在主线程上，Kitty 一忙
// （同步一轮、导入设置、排一篇长便签）全系统的滚轮都会顿，超时系统还会停掉拦截。这里一条专门的线程（Thread + 它自己的运行环，
// 照刘海岛 MediaKeys 的写法）：拦截的回调、出帧的定时器都在它上面。红线：
// - 线程上的东西（拦截、定时器、正在滑的那一段）只在这条线程上碰，回调里**不碰主线程的任何东西、不碰 AppKit**（不转 NSEvent）；
//   主线程只经 ScrollShared 写设置、停用名单、前台 App 停没停用，用 Mutex 护着
// - 停用按这一格去的那个 App 判（2026-12-17 B2，同类工具也这样：原来只看前台 App，前台是游戏、远程桌面时指针停在后面别的
//   窗口上也不平滑，issue #89 的「偶尔失效几秒」）：一格一格的滚轮按目标进程查 ScrollShared 里的表；表里还没有就请主线程按
//   系统认的 bundle id 和分类算好写回来（SmoothScroll.resolveTarget），这一格先照前台。拦截回调里不读盘（审查：App 在睡着的
//   外置盘、受保护的文件夹里时读一次能把全系统的滚轮卡住）；系统认不出是哪个 App 的（Wine 包着的游戏、Java 游戏）一直照前台
// - 归不归它管、怎么滑都是纯函数（ScrollSmoothing）。自己发出去的合成滚动带一个记号（eventSourceUserData），回到这里原样放过；
//   Dev 版和正式版用同一个记号，两个都开着也不会平滑两遍
// - 合成的滚动是像素单位、标成连续的（App 照触控板那样按像素滚，不再自己加一层滚轮动画），修饰键清空（滑到一半按下 ⌘ 不会
//   变成缩放，NonCoalesced 那一位照新建时的留着）；按屏幕刷新一帧帧发，滑完就停掉定时器，没在滑时这条线程只是在等事件。
// - 帧投到最近那一格滚轮去的地方，不跟着鼠标走（issue #50：原来发到会话层、系统按发出那一刻的光标重新找窗口，滑着时鼠标挪到
//   别的窗口，剩下那截就滚到了那边）：帧是那一格（注解过的）的拷贝，改成像素距离——位置和系统给它记的都是它的（进程里 AppKit
//   按位置找窗口和视图；光标下的窗口那两个字段在这一点上的滚轮也是 0、新建的事件写不进去，都实测过），postToPid 直接投给它的
//   目标进程，不再经会话层重新找。同触控板的惯性：甩出去之后鼠标挪走，惯性还在原来的窗口里滑完。再拨一格换了地方（别的进程、
//   离上一格远过 40 点）时原来没滚完的扔掉（Motion.add）。认不出目标进程的（是 0）、探针的帧照旧发到会话层
// - 拷贝带着原滚轮的事件源：发出去时 eventSourceUserData 按事件源上的算（真滚轮的 0、探针的探针记号），写在字段上的不算
//   （liveProbe 实测；setSource(nil) 也不行）。帧换上这条线程自己的私有事件源、记号写在它上面——不然帧回到拦截里认不出是自己的，
//   当成触控板把这一段停掉
// - 帧上照抄原滚轮「方向已经按自然滚动翻过」的标记（没公开的字段 137，NSEvent.isDirectionInvertedFromDevice；
//   反向开关反过的再翻一次）：按物理方向算的地方（截图框选里滚轮换层）才不会反
// - 鼠标按下、触控板来了（连续的滚动）、按着修饰键拨了一格（缩放，issue #37）时把正在滑的那一段停掉（同触控板上手指一碰，
//   惯性就停；ScrollSmoothing.halts）。鼠标按下是只听的那个报来的：系统不等它，点击照常往下送，这边停晚一帧也无妨
// - 妙控鼠标和触控板发的滚动一模一样（连续、带开始 / 变化 / 结束和惯性阶段，2026-11-18 只听的探针实测）：按发送设备分——没公开的
//   字段 87 是 IORegistry 里那台设备（AppleMultitouchDevice）的编号，惯性阶段的也带着；它挂在妙控鼠标的驱动
//   （AppleMultitouchMouseHIDEventDriver）下就是妙控鼠标（触控板挂 …TrackpadHIDEventDriver）。查一次 IOKit、按编号记下。
//   高分辨率滚轮（issue #103：罗技 MagSpeed 自由滚动时）发的是连续、不带阶段的像素滚动，同样按发送设备认：字段 87 是真的设备、
//   不是 AppleMultitouchDevice 的就是滚轮鼠标，平滑（ScrollTap.device）。合成的事件字段 87 是 0，照旧放过——别的工具平滑过的、
//   长截图自己发的都不再平滑一遍
// - 投给一格一页的系统界面的那一格（issue #72：15 及以前的系统启动台是程序坞画的）不平滑、照样反向：一格一格的滚轮才看
//   目标进程的可执行文件（libproc 的 proc_pidpath，一格一次、本机量约 1 微秒，不缓存：程序坞重启换了编号也认得），在
//   ScrollSmoothing.pagedProcesses 里就是。触控板、妙控鼠标的事件不查
// - 按住 ⌘ 平滑缩放（2026-12-30，偏好 smoothScrollCommandZooms，默认关 = ⌘ 滚轮原样交给 App）：这一格吞掉，换成一串双指捏合事件
//   （magnify：开始 → 每帧变化 → 结束）发到会话层，和滚动共用 Motion 和出帧的定时器。按着 ⌘ 时一直是同一次捏合；松开 ⌘ 后把剩下的
//   滑完再结束——出帧时现读 ⌘ 按没按着，不为它多听一种按键事件。点一下鼠标、碰触控板、不按 ⌘ 拨一格、线程停下时当场结束，
//   不留一个没结束的捏合给 App
// - 只就地改的（按着修饰键时的反向、妙控鼠标的反向）三种距离要先全读出来再按 行 → 像素 → 定点 写：写行数时系统会按新的行数重算后两个
// - 屏幕边上的滚轮（issue #71，2026-12-05 用户同意这一处「多吞一种」）：指针顶在设了动作的那条外沿上时，一格一格的鼠标滚轮
//   （没按修饰键、前台没停用、不是探针）整格吞掉——平滑关着（程度 0）时也吞——投回主线程发一下系统的亮度 / 音量键
//   （SmoothScroll.edgeScrolled）。哪几条边开着、各块屏在哪由主线程写进 ScrollShared；认边、算方向是纯函数（ScrollSmoothing）。
//   四条边都关着时一格都不多吞
// - 拦截被系统停用（回调超时、用户输入）就当场把两个都重新打开；醒来、本 App 回到前台时 SmoothScroll 整条重建
// - 停：主线程 cancel 线程、往它上面排一个 wake 把运行环转停，这边撤定时器、停用并作废拦截，线程退出
// - 探针（SmoothScrollTests/liveProbe，按需）：probe 开着时真的滚轮一概原样放过，只认带探针记号的事件（也不看前台 App 停没停用）；
//   放出去的帧换一个探针帧的记号、回到这里记下时刻和距离再吞掉——一个都到不了别的 App，同时开着的另一个 Kitty 的帧照常放过
// - 出帧的节奏（ScrollClock，PR #128）：柔和模式、或者几块屏刷新率不一样时，跟滚轮所在那块屏的刷新信号（NSScreen.displayLink，
//   主线程建、交给这条线程挂上和撤掉），信号断了定时器接管；别的时候就是定时器，间隔 = 一帧

import AppKit
import IOKit
import QuartzCore
import Synchronization

/// 主线程和滚动线程共用的：主线程写、滚动线程读
nonisolated final class ScrollShared: NSObject, Sendable {
  struct State: Sendable {
    var settings = ScrollSmoothing.Settings()
    /// 前台 App 停用了平滑（反向照旧；ScrollSmoothing.isExcluded，主线程在前台 App 换了、设置变了时算好）。只在认不出这一格
    /// 去哪个 App 时用：认得出的按那个 App 自己判（B2：前台是游戏、远程桌面时，指针停在后面别的窗口上照样平滑，反过来也一样）
    var excluded = false
    /// Kitty 自己要一格一格滚轮的面板当 key（启动台、截图框选）：一律当停用
    var paused = false
    /// 有 App 开着菜单（下拉框、弹出按钮、右键菜单）：上一次看见它开着的时刻，没开着是 nil。菜单收到几个滚动就走几项，一格拆成
    /// 几十帧会跳过几十项，所以开着时一律当停用。主线程听系统的开合通知写（SmoothScroll.menuBegan）；合上那一声可能漏掉（那个
    /// App 崩了），隔了 menuRecheck 秒还拨就请主线程再看一眼
    var menuSeen: TimeInterval?
    /// 用户的「在这些 App 里停用」（bundle id）：主线程按它给每个目标进程算停没停用
    var excludedList: Set<String> = []
    /// 目标进程（pid）→ 那个 App 停没停用：主线程按系统认的 bundle id 和分类算好写进来（SmoothScroll.resolveTarget），滚动线程
    /// 只查表——拦截回调里不读盘（2026-12-17 审查：App 在睡着的外置盘、受保护的文件夹里时读一次能把全系统的滚轮卡住）。
    /// 名单变了整张清掉，App 退出时去掉它
    var targets: [Int32: ScrollSmoothing.TargetExclusion] = [:]
    var clocks: [ScrollClock.Display] = []
    /// 屏幕边上拨滚轮调亮度 / 音量开着的边（issue #71），和各块屏的全局坐标（ScrollSmoothing.globalFrames）
    var edges: Set<FingerGesture.Edge> = []
    var displays: [CGRect] = []
    /// 此刻能不能在屏幕边上调（SmoothScroll.allowsEdges：状态屏开着、会话切走时不能）：不能时那一格滚轮照常放过、不吞
    /// （第七轮体检 U11 评审）。主线程在 push 时写（状态屏进出时 AppDelegate 调 edgesAllowanceChanged）
    var edgesAllowed = true
    /// 探针模式（只给 SmoothScrollProbeTests）：真的滚轮放过，只认探针的；放出去的帧记下来、吞掉
    var probe = false
    var probeFrames: [ProbeFrame] = []
    var probeDisplayTicks = 0
  }

  struct ProbeFrame: Sendable {
    let time: TimeInterval
    let dx: Int
    let dy: Int
    /// 帧的位置、回到拦截里时系统注解的目标进程（issue #50：帧照那一格投）
    let location: CGPoint
    let targetPID: Int64
  }

  let state = Mutex(State())
  /// 拦截建成了、正在听的滚动线程有几条（滚动线程写；重建时新的建好了、旧的还没撤完那一下会是 2）
  let listening = Atomic<Int>(0)
  var isListening: Bool { listening.load(ordering: .relaxed) > 0 }

  /// 排到滚动线程上：把这一轮运行环转停（线程已经 cancel，随后退出）
  @objc func wake() { CFRunLoopStop(CFRunLoopGetCurrent()) }
}

/// 只在滚动线程上用：拦截的端口、出帧的定时器、正在滑的那一段
nonisolated final class ScrollTap: NSObject {
  /// 自己发出去的合成滚动的记号（'KTSC'）
  static let ownMarker: Int64 = 0x4B54_5343
  /// 探针打进来的「滚轮」的记号（'KTSP'）、探针模式下放出去的帧的记号（'KTSF'）
  static let probeMarker: Int64 = 0x4B54_5350
  static let probeFrameMarker: Int64 = 0x4B54_5346
  /// 菜单说是开着、却隔了这么久（秒）没再核过：拨一格就请主线程看一眼（ScrollShared.State.menuSeen）
  static let menuRecheck = 1.0
  /// 「方向已经按自然滚动翻过」（没公开的字段 137：NSEvent.isDirectionInvertedFromDevice 读的就是它，2026-11-17 只建不发的
  /// 小程序逐个字段试出来的）。只在滚轮事件之间照抄、翻转，不拿它判断别的
  static let invertedField = CGEventField(rawValue: 137)
  /// 发这个事件的设备在 IORegistry 里的编号（没公开的字段 87，2026-11-18 只听的探针实测：触控板、妙控鼠标的滚动和惯性都带着）
  static let senderField = CGEventField(rawValue: 87)

  private let shared: ScrollShared
  /// 发送设备的编号 → 哪种设备（只记连续滚动的；认不出的记 nil；重连换编号，多一条）
  private var devices: [Int64: Device?] = [:]
  /// 吞滚轮的那个、只听鼠标按下的那个（建得起来的话）
  private var ports: [CFMachPort] = []
  private var timer: Timer?
  private var deliveryTimer: Timer?
  private var clock: ScrollClock?
  private var pulse: ScrollPulse?
  private var mode = ScrollSmoothing.Mode.classic
  private var motion = ScrollSmoothing.Motion()
  private var bounce = ScrollSmoothing.Bounce()
  private var lastTick: TimeInterval = 0
  /// 正在滑的那一段的帧上写的「方向已经翻过」（最近一格的）
  private var inverted: Int64 = 0
  /// 最近那一格滚轮的拷贝：帧从它改出来（frame(from:…)）
  private var template: CGEvent?
  /// 帧的事件源（记号写在它上面，见文件头）
  private let source = CGEventSource(stateID: .privateState)
  /// 问过主线程的目标进程和问的时刻（表里一直没有就隔一秒再问：App 退出后编号被新进程用了、名单变了都会清表）
  private var asked: [Int32: TimeInterval] = [:]
  /// 发出滚轮的进程的可执行文件 → 要不要另外对待（不用的记 nil）
  private var senders: [String: ScrollSmoothing.Sender?] = [:]
  /// 正在滑的那一段投给按整行滚的终端（ScrollSmoothing.wantsWholeLines）
  private var wholeLines = false
  private var flicks = ScrollSmoothing.Flicks()
  /// 正按着 ⌘ 缩放：捏合发了开始、还没发结束。这时 motion 里装的是倍数的对数 × pinchUnit
  private var pinching = false
  /// 这一次缩放拨了几格（记日志用）
  private var pinchNotches = 0
  /// 捏合的一份 = 万分之一（Motion 只放整数，放大一万倍装进去）
  static let pinchUnit = 10_000.0

  private init(shared: ScrollShared) { self.shared = shared }

  /// 起一条滚动线程：建拦截、转运行环，直到 stop。拦截建不起来、端口自己失效了（不是 stop 停的）时线程退出、调 failed
  /// （在那条线程上调）
  static func start(shared: ScrollShared, failed: @escaping @Sendable () -> Void) -> Thread {
    let thread = Thread {
      if !run(shared: shared) { failed() }
    }
    thread.name = "kitty.smooth-scroll"
    thread.qualityOfService = .userInteractive
    thread.start()
    return thread
  }

  /// 让那条线程自己停下、撤掉拦截（主线程上调）
  static func stop(_ thread: Thread, shared: ScrollShared) {
    thread.cancel()
    shared.perform(#selector(ScrollShared.wake), on: thread, with: nil, waitUntilDone: false)
  }

  /// 会吞事件的那个拦截只收滚轮；鼠标按下（只用来停掉正在滑的那一段）另走只听的（见文件头，单测锁住）
  static let swallowedTypes: [CGEventType] = [.scrollWheel]
  static let listenedTypes: [CGEventType] = [.leftMouseDown, .rightMouseDown, .otherMouseDown]

  static func mask(_ types: [CGEventType]) -> CGEventMask {
    types.reduce(CGEventMask(0)) { $0 | CGEventMask(1) << CGEventMask($1.rawValue) }
  }

  /// 线程的全部；返回 false = 拦截没建起来，或者没让它停它自己停了
  private static func run(shared: ScrollShared) -> Bool {
    let tap = ScrollTap(shared: shared)
    let callback: CGEventTapCallBack = { _, type, event, refcon in
      guard let refcon else { return Unmanaged.passUnretained(event) }
      let tap = Unmanaged<ScrollTap>.fromOpaque(refcon).takeUnretainedValue()
      // 这条线程只转 CFRunLoop：每下点击、每格滚轮自动释放的东西要自己清
      let swallow = autoreleasepool { tap.handle(type, event) }
      return swallow ? nil : Unmanaged.passUnretained(event)
    }
    func create(_ types: [CGEventType], _ place: CGEventTapPlacement, _ options: CGEventTapOptions)
      -> CFMachPort?
    {
      CGEvent.tapCreate(
        tap: .cgAnnotatedSessionEventTap, place: place, options: options,
        eventsOfInterest: mask(types), callback: callback,
        userInfo: Unmanaged.passUnretained(tap).toOpaque())
    }
    guard let port = create(swallowedTypes, .tailAppendEventTap, .defaultTap) else { return false }
    // 只听鼠标按下的建不起来也照样平滑，只是点一下不停
    tap.ports = [port] + [create(listenedTypes, .tailAppendEventTap, .listenOnly)].compactMap { $0 }
    for port in tap.ports {
      CFRunLoopAddSource(
        CFRunLoopGetCurrent(), CFMachPortCreateRunLoopSource(nil, port, 0), .commonModes)
      CGEvent.tapEnable(tap: port, enable: true)
    }
    shared.listening.add(1, ordering: .relaxed)
    // 一直转到 stop（cancel + 排一个 wake 把这一轮转停）。吞滚轮的端口失效了就退出、不空转：只听的那个还挂着时运行环不会因为
    // 没有源了自己停，所以每处理一个事件回来看一眼
    while !Thread.current.isCancelled, CFMachPortIsValid(port) {
      _ = CFRunLoopRunInMode(.defaultMode, 3600, true)
    }
    tap.halt()
    for port in tap.ports {
      CGEvent.tapEnable(tap: port, enable: false)
      CFMachPortInvalidate(port)
    }
    shared.listening.subtract(1, ordering: .relaxed)
    withExtendedLifetime(tap) {}
    return Thread.current.isCancelled
  }

  /// 一条事件来了：吞不吞（true = 吞掉）
  private func handle(_ type: CGEventType, _ event: CGEvent) -> Bool {
    switch type {
    case .tapDisabledByTimeout, .tapDisabledByUserInput:
      // 先判这个（这时 event 里是什么没有保证），当场重新打开
      for port in ports { CGEvent.tapEnable(tap: port, enable: true) }
      return false
    case .leftMouseDown, .rightMouseDown, .otherMouseDown:
      halt()
      return false
    case .scrollWheel:
      break
    default:
      return false
    }
    let marker = event.getIntegerValueField(.eventSourceUserData)
    if marker == Self.ownMarker { return false }
    let (settings, frontExcluded, paused, menuSeen, targets, probe, edges, displays, clocks) =
      shared.state.withLock {
        (
          $0.settings, $0.excluded, $0.paused, $0.menuSeen, $0.targets, $0.probe,
          $0.edgesAllowed ? $0.edges : [], $0.displays, $0.clocks
        )
      }
    if marker == Self.probeFrameMarker {
      guard probe else { return false }
      let frame = ScrollShared.ProbeFrame(event)
      shared.state.withLock { $0.probeFrames.append(frame) }
      return true
    }
    // 探针开着时只认探针的：真的滚轮原样放过
    if probe, marker != Self.probeMarker { return false }
    let wheel = Self.wheel(event, device: device(_:))
    let inverted = Self.invertedField.map { event.getIntegerValueField($0) != 0 } ?? false
    let target = Self.target(event)
    let checks = !probe && wheel.isMouseWheel
    // 这一格去的那个 App 停没停用（一格一格的滚轮才查：别的不看停用）；表里还没有、认不出（不在 App 包里的进程，如 Wine 包着的
    // 游戏、Java 游戏）就照前台 App
    let targetExcluded = checks ? exclusion(of: target.pid, in: targets) : nil
    // 远程控制软件在这台 Mac 上注入的滚轮（被别人控制时）：对面已经平滑过一遍，这边再平滑会「一滚就飞」，只反向（B7）。
    // 截图工具自动滚动这类自己定好滚多远的：整个放过，也不在屏幕边上换成调音量
    let sender = checks ? sender(of: event, in: targets) : nil
    if sender == .scroller {
      halt()
      return false
    }
    // 有菜单开着：一格原样给它
    if let menuSeen, ProcessInfo.processInfo.systemUptime - menuSeen > Self.menuRecheck {
      let shared = shared
      Task { @MainActor in SmoothScroll.recheckMenu(shared: shared) }
    }
    let excluded =
      paused || menuSeen != nil || sender == .remoteControl || (targetExcluded ?? frontExcluded)
    // 顶在设了动作的边上：这一格换成调一档，投回主线程发键（issue #71）
    if !probe, !edges.isEmpty,
      let step = ScrollSmoothing.edgeStep(wheel, inverted: inverted, excluded: excluded),
      let edge = ScrollSmoothing.edge(at: event.location, displays: displays, wanted: edges)
    {
      Task { @MainActor in SmoothScroll.edgeScrolled(edge, step: step) }
      return true
    }
    // 一格一页的系统界面（issue #72）、按整行滚的终端：只在鼠标滚轮上查
    let path = checks ? Self.executablePath(pid: target.pid) : nil
    let paged = path.map { ScrollSmoothing.pagedProcesses.contains($0) } ?? false
    // 按着 ⌘ 平滑缩放：这一格换成捏合。Kitty 自己的窗口（钉图按着 ⌘ 是调透明度）、不认捏合的、按下 ⌘ 之后又按过键的（⌘Tab
    // 切换器开着时滚轮是挑 App）照旧交给 App
    let pinch = ScrollSmoothing.pinch(executable: path)
    if !probe, target.pid != getpid(), pinch != .unsupported,
      let zoom = ScrollSmoothing.zoomStep(
        wheel, settings: settings, inverted: inverted, excluded: excluded || paged),
      !Self.keyPressedSinceModifier()
    {
      // 先去抖再开始：这一格不算的话没有定时器来结束它
      guard bounce.accept(dx: 0, dy: zoom, time: Double(event.timestamp) / 1e9) else { return true }
      // 按着 ⌘ 挪到别的 App 上接着拨：那边没收到过开始，重新来一次
      if !pinching || motion.target.pid != target.pid {
        halt()
        startPinch(pinch, zoom: zoom)
      }
      // 缩放一直用经典曲线：柔和那条是按滚动的点数调的，这里装的是倍数
      mode = .classic
      motion.add(dx: 0, dy: zoom * Self.pinchUnit, to: target)
      pinchNotches += 1
      let next = ScrollClock.select(mode, at: target.location, displays: clocks)
      if clock != next { begin(next) }
      return true
    }
    if pinching, ScrollSmoothing.halts(wheel, decision: .pass) { halt() }
    let decision = ScrollSmoothing.decide(
      wheel, settings: settings, excluded: excluded && !probe, paged: paged)
    if ScrollSmoothing.halts(wheel, decision: decision) { halt() }
    switch decision {
    case .pass:
      return false
    case .flip(let vertical, let horizontal):
      if vertical { Self.negate(event, axis: 1) }
      if horizontal { Self.negate(event, axis: 2) }
      Self.toggleInverted(event)
      return false
    case .smooth(let dx, let dy, let flipped):
      // 抖的那一格也吞掉：交给系统的话它会按原样反着滚一下
      let time = Double(event.timestamp) / 1e9
      guard bounce.accept(dx: dx, dy: dy, time: time) else { return true }
      self.inverted = inverted != flipped ? 1 : 0
      // 连着快拨越滚越远：高分辨率滚轮能自己转很久、按着滚快 / 滚慢的已经定了倍数，都不再加
      let boost =
        settings.accelerates && !wheel.continuous && !wheel.option && !wheel.control
        ? flicks.factor(dx: dx, dy: dy, time: time, to: target) : 1
      // 高分辨率滚轮可能只有零点几像素，保留原来的起步和收尾。
      mode = settings.mode(for: wheel)
      motion.add(dx: dx * boost, dy: dy * boost, to: target)
      template = event.copy()
      wholeLines = path.map { ScrollSmoothing.wantsWholeLines(executable: $0) } ?? false
      let next = ScrollClock.select(mode, at: target.location, displays: clocks)
      if clock != next { begin(next) }
      return true
    }
  }

  /// 这一格要去的地方：目标进程（会话层加了注解的那一点才有）和位置
  static func target(_ event: CGEvent) -> ScrollSmoothing.Target {
    ScrollSmoothing.Target(
      pid: Int32(clamping: event.getIntegerValueField(.eventTargetUnixProcessID)),
      location: event.location)
  }

  /// 这个进程的可执行文件的路径（libproc；没有这个进程、读不到：nil）。路径放在栈上，不在拦截线程上分配
  static func executablePath(pid: Int32) -> String? {
    guard pid > 0 else { return nil }
    // PROC_PIDPATHINFO_MAXSIZE（4 × MAXPATHLEN）导不进来
    return withUnsafeTemporaryAllocation(of: CChar.self, capacity: Int(MAXPATHLEN) * 4) { buffer in
      guard let base = buffer.baseAddress, proc_pidpath(pid, base, UInt32(buffer.count)) > 0 else {
        return nil
      }
      return String(cString: base)
    }
  }

  /// 从滚轮事件里取出 decide 要看的几样（单测锁住修饰键：⌘ 交给 App 缩放，⌃ 默认也是，issue #37；⌃ 设了滚快 / 滚慢时照它）；
  /// device 只在连续 / 带阶段的事件上问
  static func wheel(_ event: CGEvent, device: (CGEvent) -> Device?) -> ScrollSmoothing.Wheel {
    let flags = event.flags
    let continuous = event.getIntegerValueField(.scrollWheelEventIsContinuous) != 0
    let phased =
      event.getIntegerValueField(.scrollWheelEventScrollPhase) != 0
      || event.getIntegerValueField(.scrollWheelEventMomentumPhase) != 0
    // 本 App 自己发的（长截图自动滚动发到 HID 层）不问设备：发出去以后系统会不会给它记上设备编号没实测，照旧放过
    let own = event.getIntegerValueField(.eventSourceUnixProcessID) == ownProcess
    let sender = (continuous || phased) && !own ? device(event) : nil
    return ScrollSmoothing.Wheel(
      continuous: continuous, phased: phased,
      magicMouse: sender == .magicMouse, wheelMouse: sender == .wheelMouse,
      dy: lines(
        event, fixed: .scrollWheelEventFixedPtDeltaAxis1, whole: .scrollWheelEventDeltaAxis1),
      dx: lines(
        event, fixed: .scrollWheelEventFixedPtDeltaAxis2, whole: .scrollWheelEventDeltaAxis2),
      py: event.getDoubleValueField(.scrollWheelEventPointDeltaAxis1),
      px: event.getDoubleValueField(.scrollWheelEventPointDeltaAxis2),
      option: flags.contains(.maskAlternate), shift: flags.contains(.maskShift),
      command: flags.contains(.maskCommand), control: flags.contains(.maskControl))
  }

  private static let ownProcess = Int64(getpid())

  /// 发滚动的设备（字段 87 在 IORegistry 里认）
  enum Device: Sendable {
    /// 触控板（别的多点触控设备也算）
    case trackpad
    case magicMouse
    /// 别的真设备：滚轮鼠标（高分辨率滚轮发连续的像素滚动，issue #103）
    case wheelMouse
  }

  /// 这一格是不是要另外对待的程序发的：先按发出这一格的进程的可执行文件认（同一个文件只认一次），再看它在不在停用名单里（用户
  /// 自己加的；同一张目标表，第一次碰到时表里还没有，那一格照旧）。硬件的滚轮没有发送进程（0）
  private func sender(
    of event: CGEvent, in targets: [Int32: ScrollSmoothing.TargetExclusion]
  ) -> ScrollSmoothing.Sender? {
    let pid = Int32(clamping: event.getIntegerValueField(.eventSourceUnixProcessID))
    guard pid > 0, pid != getpid(), let path = Self.executablePath(pid: pid) else { return nil }
    let known: ScrollSmoothing.Sender?
    if let cached = senders[path] {
      known = cached
    } else {
      known = ScrollSmoothing.sender(executable: path)
      senders.updateValue(known, forKey: path)
    }
    return known ?? (exclusion(of: pid, in: targets) == true ? .scroller : nil)
  }

  /// 这一格的目标 App 停没停用：查主线程写好的表（targets）；没有就请主线程去认、这一格先当认不出（照前台）。
  /// 没有目标进程、认不出的 nil
  private func exclusion(
    of pid: Int32, in targets: [Int32: ScrollSmoothing.TargetExclusion]
  ) -> Bool? {
    guard pid > 0 else { return nil }
    if let known = targets[pid] { return known.excluded }
    let now = ProcessInfo.processInfo.systemUptime
    if now - (asked[pid] ?? -.infinity) > 1 {
      asked[pid] = now
      let shared = shared
      Task { @MainActor in SmoothScroll.resolveTarget(pid, shared: shared) }
    }
    return nil
  }

  /// 这个连续的滚动是哪种设备发的（按发送设备的编号记下，同一台只查一次 IOKit）
  private func device(_ event: CGEvent) -> Device? {
    guard let field = Self.senderField else { return nil }
    let sender = event.getIntegerValueField(field)
    if let known = devices[sender] { return known }
    let found = Self.device(sender: sender)
    devices.updateValue(found, forKey: sender)
    return found
  }

  /// IORegistry 里这个编号的设备：触控板、妙控鼠标发滚动的是 AppleMultitouchDevice，挂在各自的驱动下（2026-11-18 探针、本机
  /// ioreg）；别的都是滚轮鼠标。合成的事件（字段 87 是 0）、找不到设备的：nil。钉图的滚动分流也用（PinView.device(of:)）
  static func device(sender: Int64) -> Device? {
    guard sender > 0 else { return nil }
    let service = IOServiceGetMatchingService(
      kIOMainPortDefault, IORegistryEntryIDMatching(UInt64(sender)))
    guard service != 0 else { return nil }
    defer { IOObjectRelease(service) }
    var parent: io_registry_entry_t = 0
    let hasParent =
      IORegistryEntryGetParentEntry(service, kIOServicePlane, &parent) == KERN_SUCCESS
    defer { if hasParent { IOObjectRelease(parent) } }
    func conforms(_ name: String) -> Bool {
      IOObjectConformsTo(service, name) != 0 || hasParent && IOObjectConformsTo(parent, name) != 0
    }
    if conforms("AppleMultitouchMouseHIDEventDriver") { return .magicMouse }
    if conforms("AppleMultitouchDevice") || conforms("AppleMultitouchTrackpadHIDEventDriver") {
      return .trackpad
    }
    return isForeignPointer(service) ? nil : .wheelMouse
  }

  /// 不是滚轮的指针设备（B4，#103 之后）：通用控制把另一台 Mac 的触控板挪过来，接收端是一台虚拟鼠标（V-UC Automouse，
  /// Transport UniversalControl、厂商号 0xff00；同类工具 issue 区的 hidutil 实录），数位板（主用途页 0x0D）——它们发的连续滚动
  /// 当成滚轮会被平滑、反向一遍。属性挂在 HID 设备上，从这一项往上找
  static func isForeignPointer(_ service: io_registry_entry_t) -> Bool {
    func property(_ key: String) -> Any? {
      IORegistryEntrySearchCFProperty(
        service, kIOServicePlane, key as CFString, kCFAllocatorDefault,
        IOOptionBits(kIORegistryIterateRecursively | kIORegistryIterateParents))
    }
    return ScrollSmoothing.isForeignPointer(
      transport: property("Transport") as? String, vendor: property("VendorID") as? Int,
      usagePage: property("PrimaryUsagePage") as? Int)
  }

  /// 系统给的行数：定点的那个有小数（带加速）；万一是 0 退回整数的那个
  private static func lines(_ event: CGEvent, fixed: CGEventField, whole: CGEventField) -> Double {
    let value = event.getDoubleValueField(fixed)
    return value != 0 ? value : Double(event.getIntegerValueField(whole))
  }

  /// 把一个轴的三种距离（行、像素、定点）都反过来：先全读出来，再按 行 → 像素 → 定点 写（写行数时系统会按新的行数重算
  /// 后两个，边读边写会把它们反两遍；单测 SmoothScrollTests.negateFlipsAllThree 锁住）
  static func negate(_ event: CGEvent, axis: Int) {
    let (line, point, fixed): (CGEventField, CGEventField, CGEventField) =
      axis == 1
      ? (
        .scrollWheelEventDeltaAxis1, .scrollWheelEventPointDeltaAxis1,
        .scrollWheelEventFixedPtDeltaAxis1
      )
      : (
        .scrollWheelEventDeltaAxis2, .scrollWheelEventPointDeltaAxis2,
        .scrollWheelEventFixedPtDeltaAxis2
      )
    let values = (
      event.getIntegerValueField(line), event.getIntegerValueField(point),
      event.getDoubleValueField(fixed)
    )
    event.setIntegerValueField(line, value: -values.0)
    event.setIntegerValueField(point, value: -values.1)
    event.setDoubleValueField(fixed, value: -values.2)
    // iPhone 镜像不看上面三个、读的是没公开的 175–178（加速过的 X / Y、原始的 X / Y，小数；同类工具实验出来的，B5）：
    // 一起反，镜像里反向才生效
    for field in axis == 1 ? rawFields.vertical : rawFields.horizontal {
      event.setDoubleValueField(field, value: -event.getDoubleValueField(field))
    }
  }

  /// 字段 175–178：加速过的 X、Y，原始的 X、Y（iPhone 镜像读它们）
  private static let rawFields = (
    horizontal: [175, 177].compactMap { CGEventField(rawValue: $0) },
    vertical: [176, 178].compactMap { CGEventField(rawValue: $0) }
  )

  /// 就地反过向的事件：「方向已经翻过」的标记跟着翻
  static func toggleInverted(_ event: CGEvent) {
    guard let field = invertedField else { return }
    event.setIntegerValueField(field, value: event.getIntegerValueField(field) == 0 ? 1 : 0)
  }

  /// 首帧立即发。换屏只换时钟，保留已有的时间基准和位移余量。
  private func begin(_ next: ScrollClock) {
    let starting = clock == nil
    stopClock()
    clock = next
    if starting { lastTick = ProcessInfo.processInfo.systemUptime - next.interval }
    let timer = Timer(
      timeInterval: next.interval, target: self, selector: #selector(timerFired), userInfo: nil,
      repeats: true)
    timer.tolerance = 0
    RunLoop.current.add(timer, forMode: .common)
    self.timer = timer
    if let display = next.displayID {
      pulse = ScrollPulse(display: display, tap: self)
    }
    if starting { tick() }
  }

  private func stopClock() {
    pulse?.stop()
    pulse = nil
    deliveryTimer?.invalidate()
    deliveryTimer = nil
    timer?.invalidate()
    timer = nil
    clock = nil
  }

  /// 同步信号尚未到达或已中断时，定时器照目标屏幕的频率出帧。
  @objc private func timerFired() { tick() }

  fileprivate func refreshFrame() {
    guard let clock, let timer, pulse != nil else { return }
    if deliveryTimer != nil {
      // 上一拍安排的偏移投递尚未发出，避免重复显示信号叠发。
      timer.fireDate = Date(timeIntervalSinceNow: clock.timeout)
      return
    }
    let next = clock.pulse(elapsed: ProcessInfo.processInfo.systemUptime - lastTick)
    timer.fireDate = Date(timeIntervalSinceNow: next.fallbackDelay)
    guard next.emit else { return }
    if next.delay > 0 {
      let scheduled = Timer(
        timeInterval: next.delay, target: self, selector: #selector(deliveryFired),
        userInfo: nil, repeats: false)
      scheduled.tolerance = 0
      RunLoop.current.add(scheduled, forMode: .common)
      deliveryTimer = scheduled
    } else {
      tick(fromDisplay: true)
    }
  }

  @objc private func deliveryFired() {
    deliveryTimer = nil
    guard clock != nil, pulse != nil else { return }
    tick(fromDisplay: true)
  }

  /// 停掉正在滑的那一段；正在缩放的话把捏合结束掉
  private func halt() {
    if pinching {
      pinching = false
      Self.magnify(.ended)?.post(tap: .cgSessionEventTap)
      // 拦截的回调里也走到这里：写日志文件要读写盘，放到主线程记
      let notches = pinchNotches
      Task { @MainActor in Log.smoothScroll.info("按住 ⌘ 缩放了一次，\(notches) 格") }
      pinchNotches = 0
    }
    stopClock()
    motion = .init()
    template = nil
  }

  /// 放一帧：发一个像素单位的合成滚动（带记号）；滑完了停掉定时器
  private func tick(fromDisplay: Bool = false) {
    autoreleasepool {
      let now = ProcessInfo.processInfo.systemUptime
      let (tau, probe, menu) = shared.state.withLock {
        ($0.settings.tau, $0.probe, $0.menuSeen != nil)
      }
      // 滑着时菜单开了（用键盘打开的；点开的那一下按下鼠标已经停了）：剩下那截不滚进菜单里
      if menu, !probe { return halt() }
      if probe && fromDisplay { shared.state.withLock { $0.probeDisplayTicks += 1 } }
      let step = motion.step(
        dt: now - lastTick, tau: tau, mode: mode, nominalInterval: clock?.interval)
      lastTick = now
      if pinching {
        // 按着 ⌘ 把指针挪走了：捏合照光标找窗口，趁多半还在原来那个 App 里先结束，不然结束送给了后来那个
        if let pointer = CGEvent(source: nil)?.location,
          !motion.target.isSamePlace(as: .init(pid: motion.target.pid, location: pointer))
        {
          return halt()
        }
        if step.dy != 0 {
          Self.magnify(.changed, by: expm1(Double(step.dy) / Self.pinchUnit))?
            .post(tap: .cgSessionEventTap)
        }
        // 按着 ⌘ 时一直算同一次捏合（开头那一截只发一次）；松开了、剩下的也滑完了就结束
        if motion.isIdle, !Self.commandIsDown { halt() }
        return
      }
      if step.dx != 0 || step.dy != 0,
        let frame = Self.frame(
          from: template, dx: step.dx, dy: step.dy, lines: step.lines, wholeLines: wholeLines,
          inverted: inverted, marker: probe ? Self.probeFrameMarker : Self.ownMarker,
          source: source)
      {
        // 探针的帧要回到拦截里吞掉：照旧发到会话层
        let pid = motion.target.pid
        if pid > 0, !probe { frame.postToPid(pid) } else { frame.post(tap: .cgSessionEventTap) }
      }
      if motion.isIdle { halt() }
    }
  }

  // MARK: 按住 ⌘ 平滑缩放

  /// 捏合的阶段（IOHIDEventPhaseBits）
  enum PinchPhase: Int64 {
    case began = 1
    case changed = 2
    case ended = 4
  }

  /// 一个双指捏合事件，App 收到的是 NSEvent.magnify；by 是这一下放大多少（倍数减一）。没有公开的建法：手势事件（类型 29）、
  /// 字段 110 = 8 是缩放、132 是阶段、113 是多少，几个同类工具一直这么发，单测锁住 AppKit 认得出来。发到会话层，由系统照光标找
  /// 窗口（真的捏合也这样；直接投给进程时浏览器不认，同类工具试过）。修饰键清空，不然 App 当成 ⌘ + 捏合
  static func magnify(_ phase: PinchPhase, by magnification: Double = 0) -> CGEvent? {
    guard let event = CGEvent(source: nil), let type = CGEventType(rawValue: 29),
      let kind = CGEventField(rawValue: 110), let phaseField = CGEventField(rawValue: 132),
      let amount = CGEventField(rawValue: 113)
    else { return nil }
    event.type = type
    event.setIntegerValueField(kind, value: 8)
    event.setIntegerValueField(phaseField, value: phase.rawValue)
    event.setDoubleValueField(amount, value: magnification)
    event.flags = []
    return event
  }

  private func startPinch(_ pinch: ScrollSmoothing.Pinch, zoom: Double) {
    pinching = true
    Self.magnify(.began)?.post(tap: .cgSessionEventTap)
    if let opening = pinch.opening(zoom: zoom) {
      Self.magnify(.changed, by: opening)?.post(tap: .cgSessionEventTap)
    }
  }

  private static var commandIsDown: Bool {
    CGEventSource.flagsState(.combinedSessionState).contains(.maskCommand)
  }

  /// 修饰键最后一次变化之后又按过别的键（只读系统记的时刻，不听键盘、不要授权）
  private static func keyPressedSinceModifier() -> Bool {
    let state = CGEventSourceStateID.combinedSessionState
    return CGEventSource.secondsSinceLastEventType(state, eventType: .keyDown)
      < CGEventSource.secondsSinceLastEventType(state, eventType: .flagsChanged)
  }

  /// 一帧：最近那一格滚轮（template）的拷贝，换上 source（记号写在它上面，见文件头），距离照新建的像素滚动写（行 → 像素 →
  /// 定点：写行数时系统重算另外两个，同 negate），时刻换成现在、滚动次数清零（新建的是 0）；没有那一格或 source 时就是新建的
  /// 那个。只有整数行数不照新建的（那里不到一行也写 1）：写 lines（Motion.step 攒的）。拷贝上留着原滚轮的 175–178（整整一格、
  /// 也没跟着反向）：换成这一帧的像素，读它们的地方才不会一帧滚一格。wholeLines：定点那份也写成 lines（按整行滚的终端，
  /// ScrollSmoothing.wantsWholeLines）。单测锁住和新建的一样、位置跟着那一格、事件源上是记号
  static func frame(
    from template: CGEvent?, dx: Int, dy: Int, lines: (x: Int, y: Int), wholeLines: Bool = false,
    inverted: Int64, marker: Int64, source: CGEventSource?
  ) -> CGEvent? {
    guard
      let fresh = CGEvent(
        scrollWheelEvent2Source: nil, units: .pixel, wheelCount: 2,
        wheel1: Int32(clamping: dy), wheel2: Int32(clamping: dx), wheel3: 0)
    else { return nil }
    fresh.setIntegerValueField(.scrollWheelEventIsContinuous, value: 1)
    var event = fresh
    if let source, let copy = template?.copy() {
      source.userData = marker
      copy.setSource(source)
      event = copy
      // 先标成连续再写距离（行数按连续的算，和新建的一样）
      event.setIntegerValueField(.scrollWheelEventIsContinuous, value: 1)
      event.setIntegerValueField(.scrollWheelEventScrollCount, value: 0)
      event.timestamp = DispatchTime.now().uptimeNanoseconds
    }
    for (line, point, fixed, count, raws, pixels) in [
      (
        CGEventField.scrollWheelEventDeltaAxis1, CGEventField.scrollWheelEventPointDeltaAxis1,
        CGEventField.scrollWheelEventFixedPtDeltaAxis1, lines.y, rawFields.vertical, dy
      ),
      (
        .scrollWheelEventDeltaAxis2, .scrollWheelEventPointDeltaAxis2,
        .scrollWheelEventFixedPtDeltaAxis2, lines.x, rawFields.horizontal, dx
      ),
    ] {
      // 先读出来再写：event 可能就是 fresh
      let (points, fixedPoints) = (
        fresh.getIntegerValueField(point), fresh.getDoubleValueField(fixed)
      )
      event.setIntegerValueField(line, value: Int64(count))
      event.setIntegerValueField(point, value: points)
      event.setDoubleValueField(fixed, value: wholeLines ? Double(count) : fixedPoints)
      for raw in raws { event.setDoubleValueField(raw, value: Double(pixels)) }
    }
    event.flags = fresh.flags.intersection(.maskNonCoalesced)
    if let field = invertedField { event.setIntegerValueField(field, value: inverted) }
    event.setIntegerValueField(.eventSourceUserData, value: marker)
    return event
  }
}

extension ScrollShared.ProbeFrame {
  nonisolated fileprivate init(_ event: CGEvent) {
    self.init(
      time: ProcessInfo.processInfo.systemUptime,
      dx: Int(event.getIntegerValueField(.scrollWheelEventPointDeltaAxis2)),
      dy: Int(event.getIntegerValueField(.scrollWheelEventPointDeltaAxis1)),
      location: event.location, targetPID: event.getIntegerValueField(.eventTargetUnixProcessID))
  }
}

/// AppKit 只在主线程创建显示链接。通过运行环把链接交给滚动线程，之后只在该线程安装、回调和撤销。
private nonisolated final class ScrollPulse: NSObject {
  private let display: UInt32
  private weak var worker: Thread? = .current
  private let active = Mutex(true)
  private weak var tap: ScrollTap?
  private var link: CADisplayLink?

  init(display: UInt32, tap: ScrollTap) {
    self.display = display
    self.tap = tap
    super.init()
    performSelector(onMainThread: #selector(prepare), with: nil, waitUntilDone: false)
  }

  @MainActor @objc private func prepare() {
    guard active.withLock({ $0 }),
      let screen = NSScreen.screens.first(where: { $0.displayID == display })
    else { return }
    let candidate = screen.displayLink(target: self, selector: #selector(frame(_:)))
    // stop 先取消投递，再退出线程。已入队的旧请求由 install 丢弃。
    active.withLock { running in
      guard running, let thread = worker else { return candidate.invalidate() }
      perform(#selector(install(_:)), on: thread, with: candidate, waitUntilDone: false)
    }
  }

  @objc private func install(_ candidate: CADisplayLink) {
    guard tap != nil else { return candidate.invalidate() }
    link = candidate
    candidate.add(to: .current, forMode: .common)
  }

  @objc private func frame(_ sender: CADisplayLink) {
    tap?.refreshFrame()
  }

  func stop() {
    active.withLock { $0 = false }
    tap = nil
    link?.invalidate()
    link = nil
  }
}
