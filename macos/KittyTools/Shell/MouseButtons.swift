// 鼠标中键、侧键当快捷键（issue #92，2026-12-13 拍板页 https://claude.ai/artifact/XoVR1NbXnrG1Venc4op9ZM，用户「全部按推荐」；
// PLAN §10「鼠标按键」）：设置 › 快捷键「鼠标按键」一节给中键和第 4 颗起的键（可带 ⌘⌥⌃⇧）设一个全局动作或一条启动器命令，
// 按下就做。键盘快捷键不受影响；不归平滑滚动，不装插件也能用。系统的全局快捷键接口只认键盘，要按下就做、App 又收不到，
// 只能建一处会吞事件的拦截。
// **全仓库第八处事件拦截**（mac-overlay-panel §11，用户在拍板页第 4 题同意加；菜单栏收纳的 MenuBarMover 同日先合进来，是第七处）。红线：
// - 只收中键和侧键（otherMouseDown / Dragged / Up）。左右键、指针移动、滚轮、按键一概不收：会吞事件的拦截收什么，什么就要等
//   这条线程回话才往下送（企业微信点卡片卡顿那次），普通点击、拖动、滚轮不能经过它
// - 只吞设了的那一下：按下时键和修饰键（只比 ⌘⌥⌃⇧）都对上、这一下要送去的 App 没让出、热键没停着、没锁屏，就吞掉这次按下、
//   把那颗键投回主线程去做，它的拖动和抬起一起吞；别的整次原样放行。吞了按下就吞抬起，放了按下就放抬起（MouseCapture，单测锁住）
// - 让出按这一下要送去的进程判（拦截建在加了注解的那一点，事件上带着 eventTargetUnixProcessID；平滑滚动、访达 ⌘X 同样读它），
//   不按前台：指针停在后面那扇窗口上按中键，键是给那扇窗口的。让出的有快捷键页「在这些 App 里停用」（停了这颗键的动作；命令只跟
//   「全部」）和平滑滚动那份虚拟机、远程桌面、游戏。主线程记着正在运行的 App 的进程号，算好「哪个进程让出哪几颗键」交给拦截线程
// - 热键停着（录快捷键、录这里的鼠标键、截图框选、状态屏：HotKeyCenter.suspend）时整条放行，锁屏时放行。状态屏开着时这里放行，
//   所以重建时就算排到状态屏那一处前面也不漏键（不用像 MediaKeys 那样等它退出再建）
// - 单独的线程（Thread + 自己的 run loop，同 MediaKeys），回调里不碰主线程、不碰 AppKit，只读 MouseShared；被系统停掉当场重新打开
// - 有设了的、此刻用得上的键（动作的功能开着、命令要启动器开着）、有「辅助功能」授权才建；回到前台、醒来、辅助功能名单变了时
//   整条重建。授权显示有却建不起来（或端口自己失效）记成 failed，设置页说一句，等下一次重建
// 绑定存在 Prefs.mouseButtonBindings（注册了默认值 ""：跟着导出、备份；不同步，SettingsSync.localKeys），一行一颗键
// 「4=action:clipboard」「3.2048=command:<编号>」「5=keys:33.256」「9=system:missionControl」，目标的写法同触控板手势
// （TrackpadGestureTarget）。2026-12-18 起也收发送快捷键（发给前台 App，同触控板手势）和系统动作（用户「鼠标按键加上发送快捷键和
// 系统动作」，推翻 #92 拍板第 3 题；0.11.0 读到这两种当认不出的行原样留着）。
// ponytail: 按下就做、不等松手（同键盘快捷键）；以后要长按、双击再改成松手判，那时单击要等

import AppKit
import Carbon.HIToolbox
import Synchronization

/// 一颗鼠标键加修饰键
nonisolated struct MouseButton: Hashable, Sendable, Comparable {
  /// 第几颗键，从 1 数（左键 1、右键 2、中键 3、侧键 4 / 5……）= CGEvent 的 buttonNumber + 1
  let number: Int
  /// Carbon 修饰键位（cmdKey / optionKey / controlKey / shiftKey，同 HotKey）
  let modifiers: UInt32

  /// 能设的键：中键起（左右键不能设），到 32 为止（再大的系统也不发）
  static let numbers = 3...32
  static let modifierMask = UInt32(cmdKey | optionKey | controlKey | shiftKey)

  init?(number: Int, modifiers: UInt32 = 0) {
    guard Self.numbers.contains(number), modifiers & ~Self.modifierMask == 0 else { return nil }
    self.number = number
    self.modifiers = modifiers
  }

  /// 事件上读到的：CGEvent 的 buttonNumber（0 左键、1 右键、2 中键……）和修饰键
  init?(buttonNumber: Int64, flags: CGEventFlags) {
    var modifiers = 0
    if flags.contains(.maskCommand) { modifiers |= cmdKey }
    if flags.contains(.maskAlternate) { modifiers |= optionKey }
    if flags.contains(.maskControl) { modifiers |= controlKey }
    if flags.contains(.maskShift) { modifiers |= shiftKey }
    guard buttonNumber < Int64(Self.numbers.upperBound) else { return nil }
    self.init(number: Int(buttonNumber) + 1, modifiers: UInt32(modifiers))
  }

  /// 偏好里一行等号前面那截：「4」「3.2048」
  init?(key: some StringProtocol) {
    let parts = key.split(separator: ".", omittingEmptySubsequences: false)
    guard (1...2).contains(parts.count), let number = Int(parts[0]),
      let modifiers = parts.count == 2 ? UInt32(parts[1]) : 0
    else { return nil }
    self.init(number: number, modifiers: modifiers)
  }

  var key: String { modifiers == 0 ? String(number) : "\(number).\(modifiers)" }

  /// 键的名字：中键、侧键 4、侧键 5、鼠标键 6……
  var name: String {
    switch number {
    case 3: String(localized: "中键")
    case 4, 5: String(localized: "侧键 \(number)")
    default: String(localized: "鼠标键 \(number)")
    }
  }

  /// 例如「⌥侧键 4」（修饰键的写法同 HotKey.display）
  var display: String { HotKey.symbols(modifiers) + name }

  /// 设置页、速查表里的先后：按键号，同一颗键不带修饰键的在前
  static func < (lhs: Self, rhs: Self) -> Bool {
    (lhs.number, lhs.modifiers) < (rhs.number, rhs.modifiers)
  }
}

/// 偏好里那一段：认得的键 → 目标，加上认不出、原样留着的行（同 TrackpadGestureBindings）
struct MouseButtonBindings: Equatable {
  /// 最多读这么多行（文件、导入来的再多也不看）
  static let maxLines = 64

  private(set) var targets: [MouseButton: TrackpadGestureTarget] = [:]
  /// 认不出的行（原样）：更新版本加的写法
  private var unknown: [String] = []

  init(text: String) {
    var seen = Set<String>()
    for line in text.split(separator: "\n").prefix(Self.maxLines) {
      guard let equals = line.firstIndex(of: "=") else { continue }
      let key = line[..<equals]
      guard !key.isEmpty, seen.insert(String(key)).inserted else { continue }
      // 同一颗键换个写法（「4.0」和「4」）也只认第一行
      if let button = MouseButton(key: key), targets[button] != nil { continue }
      if let button = MouseButton(key: key),
        let target = TrackpadGestureTarget(stored: line[line.index(after: equals)...])
      {
        targets[button] = target
      } else {
        unknown.append(String(line))
      }
    }
  }

  /// 写回偏好的样子：认得的按键号排，认不出的照原来的先后排在后面
  var text: String {
    let known = buttons.compactMap { button in targets[button].map { button.key + "=" + $0.stored }
    }
    return (known + unknown).joined(separator: "\n")
  }

  /// 设了的键，按键号排
  var buttons: [MouseButton] { targets.keys.sorted() }

  /// 改一颗（nil = 不设）：这颗键原来写的认不出的行一起换掉
  subscript(button: MouseButton) -> TrackpadGestureTarget? {
    get { targets[button] }
    set {
      unknown.removeAll { $0.hasPrefix(button.key + "=") }
      targets[button] = newValue
    }
  }

  /// 从偏好现读、改一颗、写回（录制框录好发送的快捷键时用，同 TrackpadGestureBindings.change）
  static func change(
    _ button: MouseButton, to target: TrackpadGestureTarget?, in defaults: UserDefaults = .standard
  ) {
    var fresh = MouseButtonBindings(text: defaults.string(forKey: Prefs.mouseButtonBindings) ?? "")
    fresh[button] = target
    defaults.set(fresh.text, forKey: Prefs.mouseButtonBindings)
  }

  /// 此刻用得上的那几颗（动作的功能开着、命令要启动器开着、发送的快捷键录好了）
  var active: [MouseButton: TrackpadGestureTarget] { targets.filter { $0.value.isActive } }
}

/// 一次按键吞不吞（纯状态，单测锁住）：按下时决定，拖动和抬起跟着按下走。放在 MouseShared 里、几条拦截线程共用一份：
/// 回到前台时整条重建，按着的那颗键在旧线程上吞了按下，抬起由新线程接住照样吞（评审：放在每条线程自己那里的话抬起会漏给 App）
nonisolated struct MouseCapture: Sendable {
  enum Phase: Sendable { case down, drag, up }

  /// 按下时吞了、还没抬起的键（CGEvent 的 buttonNumber）
  private(set) var held: Set<Int64> = []

  /// takes：这一下归不归 Kitty（只有按下时用得上）
  mutating func event(_ phase: Phase, button: Int64, takes: Bool) -> Bool {
    switch phase {
    case .down:
      // 上一次的抬起没收到（拦截被系统停过一阵）：这一下重新算，别把这次的抬起白吞了
      held.remove(button)
      guard takes else { return false }
      held.insert(button)
      return true
    case .drag:
      return held.contains(button)
    case .up:
      return held.remove(button) != nil
    }
  }
}

/// 拦截线程要知道的（主线程算好整份换上）：设了哪些键、哪个进程让出哪几颗、热键停着没有
nonisolated struct MouseRoute: Equatable, Sendable {
  var bound: Set<MouseButton> = []
  var yields: [Int32: Set<MouseButton>] = [:]
  var paused = false

  /// 这一下归不归 Kitty（pid：这一下要送去的进程，读不到是 0）
  func takes(_ button: MouseButton, pid: Int32) -> Bool {
    !paused && bound.contains(button) && yields[pid]?.contains(button) != true
  }
}

/// 主线程和拦截线程共用的：路由（主线程写、拦截线程读）、锁屏着没有、吞着的那几颗键（只有拦截线程碰；重建时新旧两条共用）
nonisolated final class MouseShared: NSObject, Sendable {
  let route = Mutex(MouseRoute())
  let locked = Atomic<Bool>(false)
  let capture = Mutex(MouseCapture())

  /// 排到拦截线程上：把这一轮 run loop 转停（线程已经 cancel，随后退出）
  @objc func wake() { CFRunLoopStop(CFRunLoopGetCurrent()) }
}

@MainActor @Observable final class MouseButtons: NSObject {
  enum Status: Equatable {
    /// 没有设了的、此刻用得上的键
    case off
    /// 设了，没有「辅助功能」授权
    case needsPermission
    /// 授权显示有，拦截建不起来（或者自己失效了）
    case failed
    case running
  }

  private(set) var status = Status.off
  /// 做设了的那一下（AppDelegate.performTarget：状态屏、录快捷键、锁屏时不做）
  @ObservationIgnored var perform: (TrackpadGestureTarget) -> Void = { _ in }

  nonisolated private let shared = MouseShared()
  private let defaults: UserDefaults
  @ObservationIgnored private var thread: Thread?
  /// 起过第几条线程：建不起来的回调晚到时（这期间已经重建过）认得出不是现在这条
  @ObservationIgnored private var generation = 0
  @ObservationIgnored private var gaveUp = false
  /// 热键停着（HotKeyCenter.suspend / reload 写）
  @ObservationIgnored private var paused = false
  @ObservationIgnored private var bindings = MouseButtonBindings(text: "")
  /// 正在运行的 App：进程号 → bundle id 和 Info.plist 里的分类（游戏让出）。有设了的键时才记
  @ObservationIgnored private var apps: [Int32: (id: String, category: String?)] = [:]
  @ObservationIgnored private var appsKnown = false

  /// observes：听醒来、回到前台、App 启动退出、锁屏、辅助功能名单这些通知。截图自检传 false（不然测试宿主被激活时会照
  /// 临时偏好真的建起拦截）
  init(defaults: UserDefaults = .standard, observes: Bool = true) {
    self.defaults = defaults
    super.init()
    guard observes else { return }
    let workspace = NSWorkspace.shared.notificationCenter
    workspace.addObserver(
      self, selector: #selector(refresh), name: NSWorkspace.didWakeNotification, object: nil)
    workspace.addObserver(
      self, selector: #selector(appsChanged), name: NSWorkspace.didLaunchApplicationNotification,
      object: nil)
    workspace.addObserver(
      self, selector: #selector(appsChanged),
      name: NSWorkspace.didTerminateApplicationNotification, object: nil)
    NotificationCenter.default.addObserver(
      self, selector: #selector(refresh), name: NSApplication.didBecomeActiveNotification,
      object: nil)
    // 本 App 几乎从不在前台：分布式通知要 deliverImmediately（同 MediaKeys、SmoothScroll）；启动时可能已经锁着，先看一眼
    shared.locked.store(InputBlock.isSessionAway, ordering: .relaxed)
    let distributed = DistributedNotificationCenter.default()
    distributed.addObserver(
      self, selector: #selector(screenLocked), name: .init("com.apple.screenIsLocked"),
      object: nil, suspensionBehavior: .deliverImmediately)
    distributed.addObserver(
      self, selector: #selector(screenUnlocked), name: .init("com.apple.screenIsUnlocked"),
      object: nil, suspensionBehavior: .deliverImmediately)
    distributed.addObserver(
      self, selector: #selector(accessibilityChanged), name: .init("com.apple.accessibility.api"),
      object: nil, suspensionBehavior: .deliverImmediately)
  }

  @objc nonisolated private func screenLocked() { shared.locked.store(true, ordering: .relaxed) }
  @objc nonisolated private func screenUnlocked() { shared.locked.store(false, ordering: .relaxed) }

  /// 系统设置里改了辅助功能的名单：这一刻读授权可能还是旧的，等一秒再重建（同 SmoothScroll）
  @objc nonisolated private func accessibilityChanged() {
    Task { @MainActor [weak self] in
      try? await Task.sleep(for: .seconds(1))
      self?.refresh()
    }
  }

  /// 热键停着没有（HotKeyCenter.isActive 算上「没停着」：截图框选、状态屏结束时据此决定要不要 reload——没停着就说明不是
  /// 嵌在录快捷键这类别的停用里，结束时一定要恢复，不然只设了鼠标键、或者当时还没建拦截的人会一直停着；评审）
  var isPaused: Bool { paused }

  /// 热键停了 / 恢复了（HotKeyCenter.suspend / reload）：停着时整条放行
  func setPaused(_ value: Bool) {
    guard paused != value else { return }
    paused = value
    push()
  }

  /// 照偏好和授权起 / 停、路由跟上（启动时、偏好变了时 AppDelegate 调）：没变不动
  func apply() {
    bindings = MouseButtonBindings(
      text: defaults.string(forKey: Prefs.mouseButtonBindings) ?? "")
    guard !bindings.active.isEmpty else {
      gaveUp = false
      stop()
      apps = [:]
      appsKnown = false
      push()
      if status != .off { status = .off }
      return
    }
    guard Permissions.isAccessibilityTrusted else {
      stop()
      if status != .needsPermission { status = .needsPermission }
      return
    }
    if !appsKnown { scanApps() }
    push()
    if thread == nil, !gaveUp { start() }
    let next: Status = gaveUp ? .failed : .running
    if status != next { status = next }
  }

  /// 回到前台、醒来、辅助功能名单变了：照现在的授权整条重建一遍（建不起来那次也再试）。锁没锁也重看一眼
  @objc func refresh() {
    shared.locked.store(InputBlock.isSessionAway, ordering: .relaxed)
    gaveUp = false
    stop()
    apply()
  }

  /// 有 App 启动、退出：进程号表跟上（没设键时不记）
  @objc private func appsChanged() {
    guard appsKnown else { return }
    scanApps()
    push()
  }

  private func scanApps() {
    var next: [Int32: (id: String, category: String?)] = [:]
    for app in NSWorkspace.shared.runningApplications {
      guard let id = app.bundleIdentifier else { continue }
      let pid = app.processIdentifier
      // 分类只读一次（按网址读 Info.plist，同 SmoothScroll.describe）；只有普通 App 才看是不是游戏
      if let known = apps[pid], known.id == id {
        next[pid] = known
      } else {
        let info =
          app.activationPolicy == .regular
          ? app.bundleURL.flatMap {
            CFBundleCopyInfoDictionaryForURL($0 as CFURL) as? [String: Any]
          }
          : nil
        next[pid] = (id, info?["LSApplicationCategoryType"] as? String)
      }
    }
    apps = next
    appsKnown = true
  }

  /// 路由写给拦截线程（没变不写）
  private func push() {
    let active = bindings.active
    let route = MouseRoute(
      bound: Set(active.keys),
      yields: Self.yields(
        apps: apps, active: active,
        blocked: defaults.stringArray(forKey: Prefs.hotKeyBlockedApps) ?? []),
      paused: paused)
    shared.route.withLock { if $0 != route { $0 = route } }
  }

  /// 哪个进程让出哪几颗键（纯函数，配单测）：快捷键页「在这些 App 里停用」停了这颗键的目标（动作看那一条，命令只跟「全部」），
  /// 虚拟机、远程桌面、游戏全让出（平滑滚动那份）
  static func yields(
    apps: [Int32: (id: String, category: String?)], active: [MouseButton: TrackpadGestureTarget],
    blocked: [String]
  ) -> [Int32: Set<MouseButton>] {
    guard !active.isEmpty else { return [:] }
    var result: [Int32: Set<MouseButton>] = [:]
    for (pid, app) in apps {
      let excluded =
        ScrollSmoothing.builtInExcluded.contains(app.id)
        || ScrollSmoothing.isGame(category: app.category)
      let rule: HotKeyBlock.Rule? = excluded ? .all : HotKeyBlock.rule(for: app.id, in: blocked)
      guard let rule else { continue }
      let yielded = Set(active.filter { $0.value.isBlocked(by: rule) }.keys)
      if !yielded.isEmpty { result[pid] = yielded }
    }
    return result
  }

  /// 拦截线程投回来的一下：热键这会儿停了、键改了没了就不做（这一下已经吞了，只能丢掉）
  private func fired(_ button: MouseButton) {
    guard !paused, let target = bindings.active[button] else { return }
    perform(target)
  }

  /// 此刻开着的、也会改鼠标按键的工具的名字（设置页现读；名字是那个 App 自己的）
  static func runningOtherTools() -> [String] {
    runningOtherTools(
      NSWorkspace.shared.runningApplications.map { ($0.bundleIdentifier, $0.localizedName) })
  }

  /// 认得出的、也会改鼠标按键的工具（bundle id；界面上只显示它们自己的名字，不写进文案）：同一颗键两边都设了只有一边生效。
  /// ponytail: 只列了 bundle id 确定的几个；厂商驱动的后台进程名各版本不一，没列
  static let otherTools: Set<String> = [
    "com.nuebling.mac-mouse-fix.helper", "com.lujjjh.LinearMouse", "com.naotanhaocan.BetterMouse",
    "com.hegenberg.BetterTouchTool",
  ]

  static func runningOtherTools(_ apps: [(id: String?, name: String?)]) -> [String] {
    apps.compactMap { app in
      guard let id = app.id, otherTools.contains(id) else { return nil }
      return app.name ?? id
    }
  }

  // MARK: 起停

  private func stop() {
    guard let thread else { return }
    thread.cancel()
    shared.perform(#selector(MouseShared.wake), on: thread, with: nil, waitUntilDone: false)
    self.thread = nil
  }

  private func tapFailed(_ failed: Int) {
    guard thread != nil, failed == generation else { return }
    thread = nil
    gaveUp = true
    status = .failed
  }

  private func start() {
    generation += 1
    let current = generation
    let failed: @Sendable () -> Void = { [weak self] in
      Task { @MainActor in self?.tapFailed(current) }
    }
    // 吞下的那一下投回主线程去做
    let report: @Sendable (MouseButton) -> Void = { [weak self] button in
      Task { @MainActor in self?.fired(button) }
    }
    let thread = Thread { [shared] in
      if !MouseButtons.run(shared: shared, report: report) { failed() }
    }
    thread.name = "kitty.mouse-buttons"
    thread.qualityOfService = .userInteractive
    thread.start()
    self.thread = thread
  }

  // MARK: 拦截线程上

  /// 收哪些：中键、侧键的按下、抬起（单测锁住：没有左右键、指针移动、滚轮）
  nonisolated static let mask =
    CGEventMask(1) << CGEventMask(CGEventType.otherMouseDown.rawValue)
    | CGEventMask(1) << CGEventMask(CGEventType.otherMouseUp.rawValue)
  /// 拖动另放一个拦截，吞着某一颗时才开：一直开着的话，在建模、绘图软件里按着中键拖每一下都要等这条线程回话（对标排查 input-A2）
  nonisolated static let dragMask =
    CGEventMask(1) << CGEventMask(CGEventType.otherMouseDragged.rawValue)

  /// 只在拦截线程上用的：两个端口（被系统停掉时要拿它重新打开）、投回主线程的回调
  nonisolated private final class Box {
    let shared: MouseShared
    let report: @Sendable (MouseButton) -> Void
    var port: CFMachPort?
    var dragPort: CFMachPort?

    init(shared: MouseShared, report: @escaping @Sendable (MouseButton) -> Void) {
      self.shared = shared
      self.report = report
    }
  }

  /// 线程的全部；false = 拦截没建起来，或者没让它停它自己停了
  nonisolated private static func run(
    shared: MouseShared, report: @escaping @Sendable (MouseButton) -> Void
  ) -> Bool {
    let box = Box(shared: shared, report: report)
    let create = { (mask: CGEventMask) in
      CGEvent.tapCreate(
        tap: .cgAnnotatedSessionEventTap, place: .headInsertEventTap, options: .defaultTap,
        eventsOfInterest: mask,
        callback: { _, type, event, refcon in
          guard let refcon else { return Unmanaged.passUnretained(event) }
          let box = Unmanaged<Box>.fromOpaque(refcon).takeUnretainedValue()
          // 这条线程只转 CFRunLoop：自动释放的东西要自己清（同 MediaKeys）
          let swallow = autoreleasepool { MouseButtons.handle(box, type, event) }
          return swallow ? nil : Unmanaged.passUnretained(event)
        }, userInfo: Unmanaged.passUnretained(box).toOpaque())
    }
    guard let port = create(mask) else { return false }
    guard let dragPort = create(dragMask) else {
      CFMachPortInvalidate(port)
      return false
    }
    box.port = port
    box.dragPort = dragPort
    // 重建时上一条线程可能正吞着一颗：拖动那个照它开关
    CGEvent.tapEnable(tap: dragPort, enable: shared.capture.withLock { !$0.held.isEmpty })
    for port in [port, dragPort] {
      CFRunLoopAddSource(
        CFRunLoopGetCurrent(), CFMachPortCreateRunLoopSource(nil, port, 0), .commonModes)
    }
    CGEvent.tapEnable(tap: port, enable: true)
    // 一直转到 stop（cancel + 排一个 wake 把这一轮转停）。端口失效了（.finished：没有源了）就退出，不空转
    while !Thread.current.isCancelled {
      if CFRunLoopRunInMode(.defaultMode, 3600, false) == .finished { break }
    }
    for port in [port, dragPort] {
      CGEvent.tapEnable(tap: port, enable: false)
      CFMachPortInvalidate(port)
    }
    withExtendedLifetime(box) {}
    return Thread.current.isCancelled
  }

  /// 一条事件来了：吞不吞（true = 吞掉）。只在拦截线程上调，不碰 AppKit
  nonisolated private static func handle(_ box: Box, _ type: CGEventType, _ event: CGEvent) -> Bool
  {
    let phase: MouseCapture.Phase
    switch type {
    case .tapDisabledByTimeout, .tapDisabledByUserInput:
      // 先判这个（这时 event 里是什么没有保证），当场重新打开。吞着的那几颗不清：抬起来了照样吞（不给 App 一个没头的抬起）
      if let port = box.port { CGEvent.tapEnable(tap: port, enable: true) }
      settleDrag(box)
      return false
    case .otherMouseDown: phase = .down
    case .otherMouseDragged: phase = .drag
    case .otherMouseUp: phase = .up
    default: return false
    }
    let number = event.getIntegerValueField(.mouseEventButtonNumber)
    let shared = box.shared
    // 归不归 Kitty 只在按下时看（先看完再进 capture 的锁，两把锁不套着拿）
    var pressed: MouseButton?
    if phase == .down, let button = MouseButton(buttonNumber: number, flags: event.flags),
      !shared.locked.load(ordering: .relaxed)
    {
      let pid = Int32(truncatingIfNeeded: event.getIntegerValueField(.eventTargetUnixProcessID))
      if shared.route.withLock({ $0.takes(button, pid: pid) }) { pressed = button }
    }
    let swallow = shared.capture.withLock {
      $0.event(phase, button: number, takes: pressed != nil)
    }
    if swallow, let pressed { box.report(pressed) }
    if phase != .drag { settleDrag(box) }
    return swallow
  }

  /// 拖动那个拦截：吞着哪一颗就开着，都抬起来了关上（按下、抬起时调，不在它自己的回调里关）
  nonisolated private static func settleDrag(_ box: Box) {
    guard let port = box.dragPort else { return }
    let wanted = box.shared.capture.withLock { !$0.held.isEmpty }
    if CGEvent.tapIsEnabled(tap: port) != wanted { CGEvent.tapEnable(tap: port, enable: wanted) }
  }
}
