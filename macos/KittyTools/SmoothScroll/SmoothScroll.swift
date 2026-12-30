// 平滑滚动（插件，2026-11-17，issue #14；PLAN §10「平滑滚动」）的主线程这一半：跟着插件添没添加、授权起停那条滚动线程
// （ScrollTap），把设置（偏好）、停用名单和「前台 App 停没停用」写进它的 ScrollShared（滚动线程按每一格去的 App 判停用，
// 认不出去哪才看前台，2026-12-17 B2）。
// - 起停只有 apply 一个口子：启动时、偏好一变（AppDelegate 的偏好监听）都调，没变不动；插件移除 = 线程停掉、拦截撤掉
// - 要「辅助功能」授权（会吞事件的拦截要它；只查不弹框，运行中添加时 AppDelegate 当场要一次）。没有授权不起，设置页说清楚、给「去授权」
// - 本 App 回到前台、醒来、设置窗当 key、系统设置里辅助功能的名单变了（分布式通知，等一秒再看）时整条重建（refresh）：授权可能
//   刚给 / 刚收回，拦截可能在睡着时被系统停了而通知没到
// - 授权显示有、拦截却建不起来（Dev 版重签后系统记的还是旧的那份），或者端口自己失效了：记成 failed，不每次偏好变化都重起，
//   等下一次 refresh
// - 屏幕边上的滚轮（issue #71）：哪几条边设了动作、各块屏在哪（换屏、改分辨率时跟上）写给滚动线程；它认出来一格就投回
//   edgeScrolled，照这条边的动作发一下系统的亮度 / 音量键。偏好四个键 smoothScrollEdgeLeft…（wheelEffectKey），默认关，
//   跟着这台 Mac 的屏幕和鼠标、不同步（SettingsSync.localKeys）
// - Kitty 自己要一格一格滚轮的面板当 key 时（启动台：一格一页；截图框选：一格换一层）当成停用（pausesSmoothing；停用 = 不平滑、
//   反向照旧：框选换层按物理方向算、不跟着反，见 ScrollTap 的字段 137；启动台翻页跟着反）：
//   这两块面板不激活本 App，前台还是别的 App。15 及以前的系统启动台（程序坞画的）不在这里认：滚动线程按每格的目标进程认
//   （ScrollTap，issue #72）
// - 别的 App 的菜单开着时（网页的下拉框、弹出按钮、右键菜单：收到几个滚动就走几项）也不平滑：听系统的菜单开合通知（menuBegan）

import AppKit
import Synchronization

@MainActor @Observable final class SmoothScroll: NSObject {
  enum Status: Equatable {
    /// 插件没添加
    case off
    /// 添加了，没有辅助功能授权
    case needsPermission
    /// 授权有，拦截建不起来（或者自己失效了）
    case failed
    case running
  }

  private(set) var status = Status.off

  let shared = ScrollShared()
  @ObservationIgnored private var thread: Thread?
  /// 起过第几条线程：建不起来的回调晚到时（这期间已经重建过）认得出不是现在这条
  @ObservationIgnored private var generation = 0
  private let defaults: UserDefaults
  /// 前台 App 和它的分类（游戏自动停用）：换前台时在主线程读好
  @ObservationIgnored private var front: (id: String?, category: String?)
  /// 当 key 的、要一格一格滚轮的 Kitty 面板
  @ObservationIgnored private var pausingPanel: ObjectIdentifier?
  /// 醒来后过几秒再跟一次屏幕的刷新率（woke）
  @ObservationIgnored private var wakeChecks: Task<Void, Never>?

  /// observes：听前台 App、醒来、回到前台、窗口当 key、辅助功能名单这些通知（一直听着：插件没添加时 apply / refresh 什么都
  /// 不起，只多读几个偏好）。截图自检、内存探针传 false：不然测试宿主被激活时会照临时偏好真的建起拦截
  init(defaults: UserDefaults = .standard, observes: Bool = true) {
    self.defaults = defaults
    front = Self.describe(NSWorkspace.shared.frontmostApplication)
    super.init()
    guard observes else { return }
    let workspace = NSWorkspace.shared.notificationCenter
    workspace.addObserver(
      self, selector: #selector(frontChanged), name: NSWorkspace.didActivateApplicationNotification,
      object: nil)
    workspace.addObserver(
      self, selector: #selector(woke), name: NSWorkspace.didWakeNotification, object: nil)
    workspace.addObserver(
      self, selector: #selector(appTerminated),
      name: NSWorkspace.didTerminateApplicationNotification, object: nil)
    let local = NotificationCenter.default
    local.addObserver(
      self, selector: #selector(refresh), name: NSApplication.didBecomeActiveNotification,
      object: nil)
    local.addObserver(
      self, selector: #selector(keyChanged), name: NSWindow.didBecomeKeyNotification, object: nil)
    local.addObserver(
      self, selector: #selector(keyChanged), name: NSWindow.didResignKeyNotification, object: nil)
    local.addObserver(
      self, selector: #selector(screensChanged),
      name: NSApplication.didChangeScreenParametersNotification, object: nil)
    // 本 App 几乎从不在前台：分布式通知要 deliverImmediately，不然被系统压着等下次激活（同 MediaKeys）
    DistributedNotificationCenter.default().addObserver(
      self, selector: #selector(accessibilityChanged), name: .init("com.apple.accessibility.api"),
      object: nil, suspensionBehavior: .deliverImmediately)
    for (name, selector) in [
      ("beginMenuTrackingNotification", #selector(menuBegan)),
      ("endMenuTrackingNotification", #selector(menuEnded)),
    ] {
      DistributedNotificationCenter.default().addObserver(
        self, selector: selector, name: .init("com.apple.HIToolbox." + name), object: nil,
        suspensionBehavior: .deliverImmediately)
    }
  }

  /// 哪个 App 开了菜单（下拉框、弹出按钮、右键菜单）/ 合上了：开着时不平滑（ScrollShared.State.menuSeen）
  @objc func menuBegan() {
    shared.state.withLock { $0.menuSeen = ProcessInfo.processInfo.systemUptime }
  }
  @objc func menuEnded() { shared.state.withLock { $0.menuSeen = nil } }

  /// 滚动线程请主线程看一眼菜单是不是真的还开着（合上的那一声漏了的话，不然一直不平滑）
  static func recheckMenu(shared: ScrollShared, isOpen: Bool = MenuBarItems.menuIsOpen()) {
    shared.state.withLock {
      // 问的时候开着、这会儿已经收到合上了：不再记成开着
      guard $0.menuSeen != nil else { return }
      $0.menuSeen = isOpen ? ProcessInfo.processInfo.systemUptime : nil
    }
  }

  /// App 退出：从目标表里去掉它（编号可能被新进程用上）
  @objc private func appTerminated(_ note: Notification) {
    guard
      let pid = (note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication)?
        .processIdentifier
    else { return }
    shared.state.withLock { _ = $0.targets.removeValue(forKey: pid) }
  }

  @objc private func frontChanged(_ note: Notification) {
    front = Self.describe(
      note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication)
    push()
  }

  @objc private func keyChanged(_ note: Notification) {
    guard let window = note.object as? NSWindow else { return }
    if note.name == NSWindow.didBecomeKeyNotification {
      pausingPanel = Self.pausesSmoothing(window) ? ObjectIdentifier(window) : nil
    } else if pausingPanel == ObjectIdentifier(window) {
      pausingPanel = nil
    }
    push()
  }

  /// 接上 / 拔掉屏幕、改了分辨率和排列：屏幕边上的滚轮认的外沿、一帧多久跟上
  @objc private func screensChanged() { push() }

  /// 醒来：整条重建；屏幕刚醒时报的刷新率可能还不对（同类工具 issue 区实测醒来先报 60 Hz），2、4、8 秒各再跟一次
  @objc private func woke() {
    refresh()
    wakeChecks?.cancel()
    wakeChecks = Task { [weak self] in
      for delay in [2, 2, 4] {
        try? await Task.sleep(for: .seconds(delay))
        guard !Task.isCancelled else { return }
        self?.push()
      }
    }
  }

  /// 系统设置里改了辅助功能的名单：这一刻读授权可能还是旧的，等一秒再重建
  @objc nonisolated private func accessibilityChanged() {
    Task { @MainActor [weak self] in
      try? await Task.sleep(for: .seconds(1))
      self?.refresh()
    }
  }

  /// 要一格一格滚轮的 Kitty 面板：启动台（一格一页）、截图框选（一格换一层）
  static func pausesSmoothing(_ window: NSWindow) -> Bool {
    window is LaunchpadPanel || window is SelectionOverlay
  }

  /// 偏好里的设置
  static func settings(_ defaults: UserDefaults) -> ScrollSmoothing.Settings {
    ScrollSmoothing.Settings(
      strength: defaults.object(forKey: Prefs.smoothScrollStrength) as? Int ?? 50,
      mode: ScrollSmoothing.Mode(rawValue: defaults.string(forKey: Prefs.smoothScrollMode) ?? "")
        ?? .classic,
      speed: defaults.object(forKey: Prefs.smoothScrollSpeed) as? Int ?? 100,
      reverseVertical: defaults.bool(forKey: Prefs.smoothScrollReverseVertical),
      reverseHorizontal: defaults.bool(forKey: Prefs.smoothScrollReverseHorizontal),
      accelerates: defaults.object(forKey: Prefs.smoothScrollAccelerates) as? Bool ?? true,
      smoothsHorizontal: defaults.object(forKey: Prefs.smoothScrollHorizontal) as? Bool ?? true,
      optionAction: modifierAction(Prefs.smoothScrollOptionAction, in: defaults),
      controlAction: modifierAction(Prefs.smoothScrollControlAction, in: defaults),
      commandZooms: defaults.bool(forKey: Prefs.smoothScrollCommandZooms))
  }

  /// 按住 ⌥ / ⌃ 做什么：偏好里是别的、认不出的都当原样
  static func modifierAction(_ key: String, in defaults: UserDefaults)
    -> ScrollSmoothing.ModifierAction
  {
    defaults.string(forKey: key).flatMap(ScrollSmoothing.ModifierAction.init(rawValue:)) ?? .raw
  }

  /// 照插件开关、授权起 / 停，设置和前台 App 跟上（启动时、偏好变了时 AppDelegate 调）：没变不动
  func apply() {
    push()
    let added =
      defaults.object(forKey: Feature.smoothScroll.prefsKey) as? Bool
      ?? Feature.smoothScroll.defaultOn
    guard added else {
      halt()
      status = .off
      return
    }
    guard Permissions.isAccessibilityTrusted else {
      Log.smoothScroll.warning("没有辅助功能授权，没开")
      halt()
      status = .needsPermission
      return
    }
    guard status != .failed, thread == nil else { return }
    generation += 1
    let current = generation
    thread = ScrollTap.start(shared: shared) { [weak self] in
      Task { @MainActor in self?.tapFailed(generation: current) }
    }
    status = .running
  }

  /// 回到前台、醒来、设置窗当 key：照现在的授权整条重建一遍（建不起来那次也再试）
  @objc func refresh() {
    halt()
    if status == .failed { status = .off }
    apply()
  }

  private func halt() {
    guard let thread else { return }
    ScrollTap.stop(thread, shared: shared)
    self.thread = nil
  }

  private func tapFailed(generation failed: Int) {
    guard thread != nil, failed == generation else { return }
    thread = nil
    status = .failed
  }

  /// 屏幕边上拨滚轮能做的（issue #71）：关、亮度、音量（触控板手势那几种别的不要）
  static let wheelEffects: [EdgeEffect] = [.off, .brightness, .volume]

  /// 注册的默认值（Prefs.defaults 并进去）：四条边都关
  static var edgeDefaults: [String: Any] {
    Dictionary(
      uniqueKeysWithValues: FingerGesture.Edge.allCases.map {
        ($0.wheelEffectKey, EdgeEffect.off.rawValue as Any)
      })
  }

  /// 屏幕这条边上拨滚轮做什么：偏好里是别的、认不出的都当关
  static func wheelEffect(_ edge: FingerGesture.Edge, in defaults: UserDefaults) -> EdgeEffect {
    let effect = EdgeEffect(rawValue: defaults.string(forKey: edge.wheelEffectKey) ?? "") ?? .off
    return wheelEffects.contains(effect) ? effect : .off
  }

  /// 此刻能不能发屏幕边上滚轮的键（AppDelegate 接，同触控板手势的 allowsEdges：状态屏开着——不遮屏时滚轮照常到这里，
  /// 发出去的键被它的拦截吞掉、算一次触碰——、会话切走时不发，第七轮体检 U11）
  static var allowsEdges: () -> Bool = { true }

  /// 滚动线程认出指针顶在边上拨了一格（issue #71）：照这条边设的动作发一下系统的亮度 / 音量键（同触控板手势的边缘滑动：
  /// 刘海岛插件开着「音量和亮度」时岛上显示，不然是系统自己的提示）。现读偏好：滚动线程只知道哪几条边开着
  static func edgeScrolled(_ edge: FingerGesture.Edge, step: Int) {
    guard allowsEdges() else { return }
    wheelEffect(edge, in: .standard).perform(steps: step, fine: false)
  }

  /// 状态屏进出（AppDelegate 调）：把「能不能在屏幕边上调」写给滚动线程，不能时那一格滚轮放过、不吞（U11 评审）
  func edgesAllowanceChanged() { push() }

  /// 设置、前台 App 停没停用、屏幕边上的滚轮写给滚动线程（没变不写）
  private func push() {
    let settings = Self.settings(defaults)
    let edges = Set(
      FingerGesture.Edge.allCases.filter { Self.wheelEffect($0, in: defaults) != .off })
    let screens = NSScreen.screens
    let displays = ScrollSmoothing.globalFrames(screens.map(\.frame))
    let clocks = zip(screens, displays).map { screen, frame in
      ScrollClock.Display(frame: frame, id: screen.displayID, rate: screen.maximumFramesPerSecond)
    }
    let list = Set(defaults.stringArray(forKey: Prefs.smoothScrollExcluded) ?? [])
    let excluded = ScrollSmoothing.isExcluded(app: front.id, category: front.category, list: list)
    let paused = pausingPanel != nil
    let allowed = Self.allowsEdges()
    shared.state.withLock {
      if $0.settings != settings { $0.settings = settings }
      if $0.excluded != excluded { $0.excluded = excluded }
      if $0.paused != paused { $0.paused = paused }
      if $0.excludedList != list {
        $0.excludedList = list
        $0.targets = [:]
      }
      if $0.clocks != clocks { $0.clocks = clocks }
      if $0.edges != edges { $0.edges = edges }
      if $0.displays != displays { $0.displays = displays }
      if $0.edgesAllowed != allowed { $0.edgesAllowed = allowed }
    }
  }

  /// 滚动线程碰到一个还没认过的目标进程（ScrollTap.exclusion）：按系统认的 bundle id 和分类算它停没停用，写回共享表。
  /// 不在拦截回调里读盘（2026-12-17 审查）。系统认不出的记 unknown，滚动线程照前台判。
  /// ponytail: 浏览器装成 App 的网页（PWA）窗口属于浏览器主进程，把那个外壳 App 加进停用名单不生效；有人报了再按前台补
  static func resolveTarget(_ pid: Int32, shared: ScrollShared) {
    let app = NSRunningApplication(processIdentifier: pid)
    let (id, category) = describe(app)
    shared.state.withLock {
      $0.targets[pid] = ScrollSmoothing.targetExclusion(
        app: id, category: category, list: $0.excludedList)
    }
  }

  /// App 的 bundle id 和它 Info.plist 里写的分类
  nonisolated private static func describe(_ app: NSRunningApplication?) -> (
    id: String?, category: String?
  ) {
    // 按网址读 Info.plist，不建 Bundle（T3：Bundle(url:) 会常驻一份；这里每换一次前台都读）
    let info = app?.bundleURL.flatMap {
      CFBundleCopyInfoDictionaryForURL($0 as CFURL) as? [String: Any]
    }
    let category = info?["LSApplicationCategoryType"] as? String
    return (app?.bundleIdentifier, category)
  }

  /// 此刻开着的、也会改鼠标滚轮的工具的名字（设置页、添加插件时的提示现读）
  static func runningOtherTools() -> [String] {
    ScrollSmoothing.runningOtherTools(
      NSWorkspace.shared.runningApplications.map { ($0.bundleIdentifier, $0.localizedName) })
  }

  /// 系统设置里的「自然滚动」开着没有（鼠标和触控板是同一个开关；没存过 = 开着）
  static var naturalScrolling: Bool {
    UserDefaults.standard.object(forKey: "com.apple.swipescrolldirection") as? Bool ?? true
  }
}

extension FingerGesture.Edge {
  /// 屏幕这条边上拨滚轮做什么的偏好键（issue #71）：「smoothScrollEdgeLeft」…，值是 EdgeEffect 的原始值（只认关 / 亮度 / 音量）
  nonisolated var wheelEffectKey: String {
    Prefs.smoothScrollEdge + rawValue.prefix(1).uppercased() + rawValue.dropFirst()
  }
}
