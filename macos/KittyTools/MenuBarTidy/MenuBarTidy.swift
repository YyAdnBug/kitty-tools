// 菜单栏收纳（插件，2026-12-09 立项，PLAN §10「菜单栏收纳」）的执行层：收起 / 展开、菜单栏上的小箭头、自动收回、
// 新出现的 App 归哪段，跟着 App 起停、醒来、系统菜单栏进程重启重新上。
// - 名单和「这一刻放行哪些」在 MenuBarSections（纯函数）；27 上的收起办法在 MenuBarAllowList（私有接口），15–26 上是
//   MenuBarDividers（两条分隔线，公开接口；第 2 批）；谁在菜单栏上有图标在 MenuBarItems（辅助功能，主线程外）；麦克风 / 摄像头在
//   CaptureActivity。15–26 上名单不起作用（图标归哪段看它在哪条线左边），白名单、麦克风那一套都不碰。
// - 没什么要藏时不开白名单（开着会连带藏掉正在播放、麦克风提示这些系统图标）：展开时只要没有「始终隐藏」的，白名单就整个撤掉。
// - 换一份名单先开新的、开成了再撤旧的（不闪）；正在开的回话之前不撤，回话了过时的当场撤掉（generation，评审 2）。
// - 收不起的三种情况（block）：这台系统没有这套接口、Kitty 不在「应用程序」文件夹里（系统不认它的放行，会把它自己的图标和小箭头
//   一起藏掉，D4）、另一个收纳工具在跑（两边互相顶掉，D17）。这时一律展开着，点小箭头在岛上说为什么。
// - 停（插件移除、退出）= 撤掉白名单、拿掉小箭头。崩溃时系统 1.5 s 内自己收回（27.0.1 实测）。
// - 照 Ice（2026-12-12 用户「尽量保持和 ice 的操作一样」）：小箭头画在 Kitty 自己的图标左边、同一格里（StatusItem.arrow；27 上新建的
//   状态栏项一律排在已有图标的最左，单独一项摆不到 Kitty 旁边、图标一多就被刘海挡住；Kitty 的图标藏着时退回单独一项），Kitty 图标就是界线：15–26 第一次添加时竖线
//   摆到它紧左边，27 第一次添加时它左边的 App 记成收起；按住 ⌘ 在菜单栏上按下先全部露出来，27 上拖过 Kitty 图标就换段；「始终隐藏」
//   默认关；点空白处露着再点连始终隐藏一起露；悬停多久能调。

import AppKit
import os

@MainActor @Observable final class MenuBarTidy {
  /// 为什么现在收不起来
  enum Block: Equatable {
    /// noAccess：系统开关方式（D2）读不了系统设置里那份偏好（访问权没了）
    case unavailable, outsideApplications, rival, noAccess
  }

  private(set) var state: MenuBarSections.State = .collapsed
  /// nil = 能收
  /// 截图自检直接摆（正常由 apply 算）
  var block: Block?
  /// 设置页列的：在菜单栏上有图标的 App（scan 读的，按名字排好）
  var apps: [MenuBarItems.App] = []
  private(set) var isScanning = false
  /// 三段名单（偏好里那份读出来的；截图自检直接摆）
  var sections: [String: MenuBarSections.Section] = [:]

  /// 岛上说一声（AppDelegate 接；单测里是 nil）
  @ObservationIgnored weak var island: Island?
  /// 小箭头右键菜单里的「设置…」（AppDelegate 接）
  @ObservationIgnored var openSettings: () -> Void = {}
  /// Kitty 图标上的小箭头（AppDelegate 接到 StatusItem）：画哪个方向 / 不画、在屏幕上哪、从它下面弹菜单
  @ObservationIgnored var setArrow: (StatusItem.Arrow?) -> Void = { _ in }
  @ObservationIgnored var arrowFrame: () -> NSRect? = { nil }
  @ObservationIgnored var popArrowMenu: (NSMenu) -> Void = { _ in }
  /// Kitty 图标在屏幕上的位置（藏着时 nil）、系统给它记位置用的名字（15–26 读它的位置摆竖线）
  @ObservationIgnored var kittyFrame: () -> NSRect? = { nil }
  @ObservationIgnored var kittyAutosaveName: () -> String? = { nil }

  @ObservationIgnored private let defaults: UserDefaults
  @ObservationIgnored private var assertion: NSObject?
  /// 正在开、还没回话的那几份（按 generation）：回话之前不撤（框架没说回话前撤了算不算），回话了再看——最新的换上，
  /// 过时的、没开成的当场撤掉。不然一份晚到、开成了的白名单就没人拿着、撤不掉，图标一直藏到 Kitty 退出（评审 2）
  @ObservationIgnored private var inFlight: [Int: NSObject] = [:]
  /// 最近一次要的名单（一样就不重开）
  @ObservationIgnored private var wanted = MenuBarSections.Plan.none
  /// 上一次没开成：下一次 apply 不按「名单一样就跳过」算，watch 每 10 秒重试一次（评审 3）
  @ObservationIgnored private var needsRetry = false
  @ObservationIgnored private var generation = 0
  /// 开白名单时的系统菜单栏进程：它换了（重启过），白名单跟着没了，要重新开
  @ObservationIgnored private var agentPID: pid_t?
  /// Kitty 的图标藏着时退回单独的小箭头（用户 2026-12-12 拍板；27 上新建的状态栏项排在最左，图标多时可能被挤到刘海后面）
  @ObservationIgnored private var chevron: NSStatusItem?
  /// 防重入：建 / 拿掉状态栏项、设 autosaveName 时系统同步写自己的偏好键、发 didChangeNotification，回到 prefsChanged 又进来
  /// （Kitty 自己的图标 2026-09-29 就这样递归到栈溢出，StatusItem.applyPrefs）
  @ObservationIgnored private var isApplyingChevron = false
  /// 按住 ⌘ 拖的那个 App（27：松手后看它落在 Kitty 图标哪边）
  @ObservationIgnored private var dragged: String?
  @ObservationIgnored private var dragTask: Task<Void, Never>?
  @ObservationIgnored private var rehide: Task<Void, Never>?
  @ObservationIgnored private var watch: Task<Void, Never>?
  @ObservationIgnored private var scanTask: Task<Void, Never>?
  @ObservationIgnored private var observers: [(NotificationCenter, NSObjectProtocol)] = []
  /// 在跑的 App 的列表（KVO）：只住在菜单栏里的 App（LSUIElement）系统不发「启动 / 退出」的通知，菜单栏 App 大多是这种（评审 1）
  @ObservationIgnored private var runningObservation: NSKeyValueObservation?
  /// 上一次看时麦克风 / 摄像头在不在用（开始用的那一下才展开）；不管开没开白名单每秒都看，免得拿着过时的值
  @ObservationIgnored private var captureWasOn = false
  /// 上一次看到本 App 还在录屏 / 录音的时刻：录完了 replayd 的输入还要几百毫秒才关（收尾不等停流回来），这几秒照样算自己的
  @ObservationIgnored private var recordedAt = Date.distantPast
  /// 偏好里和这个插件有关的那几样上一次的样子（别的偏好变了不动）
  @ObservationIgnored private var lastPrefs: [String] = []
  /// 这次运行里问过「收不收」的 App（不反复问）
  @ObservationIgnored private var asked: Set<String> = []
  @ObservationIgnored private var isApplyingPrefs = false
  @ObservationIgnored private(set) var isRunning = false

  /// 15–26 用两条分隔线（MenuBarDividers），27 起用白名单（MenuBarAllowList：27 上撑宽的分隔线会被系统踢出菜单栏）
  nonisolated static var usesDividers: Bool {
    if #available(macOS 27, *) { return false }
    return true
  }

  /// 这台系统上能用：15–26 的分隔线一直能用；27 起看两种方式的私有接口还在不在
  nonisolated static var isAvailable: Bool {
    usesDividers || MenuBarAllowList.isAvailable || MenuBarSystemSwitch.isAvailable
  }

  /// 27 上用「系统开关」收（D2，设置里选的、接口还在）；别的时候用白名单
  var usesSystemSwitch: Bool {
    !Self.usesDividers && MenuBarSystemSwitch.isAvailable
      && defaults.string(forKey: Prefs.menuBarTidyEngine) == "systemSwitch"
  }

  /// 「始终隐藏」那一段开着（照 Ice 默认关）
  var alwaysHiddenOn: Bool { defaults.bool(forKey: Prefs.menuBarTidyAlwaysHidden) }

  /// 算放行、填面板用的名单：「始终隐藏」关着时名单里的始终隐藏算收起
  private var effectiveSections: [String: MenuBarSections.Section] {
    MenuBarSections.effective(sections, always: alwaysHiddenOn)
  }

  /// 15–26 的两条分隔线（27 上不建）
  @ObservationIgnored private let dividers = MenuBarDividers()
  /// 收起图标的面板（用时建、收起后放掉）
  @ObservationIgnored private lazy var panel = TransientPanel { [unowned self] in makePanel() }
  @ObservationIgnored private let panelModel = MenuBarPanelModel()
  /// 面板里左键点开时哪个 App 认哪种办法（按 / 真点，pressOrClick 记的，存在 Prefs.menuBarTidyPressMethods）
  @ObservationIgnored private var pressMethods: [String: MenuBarSections.PressMethod] = [:]
  /// 15–26：从面板点开时临时挪出来的图标（菜单关了挪回它原来的邻居旁边，lend / returnLent），一次只有一个
  private struct Lent {
    let window: CGWindowID
    let neighbor: CGWindowID
    let side: MenuBarSections.Side
    let name: String
  }
  @ObservationIgnored private var lent: Lent?
  @ObservationIgnored private var lentWait: Task<Void, Never>?
  /// 正在挪回去的那一趟（另起的 Task：叫它的那个被取消了也照样挪完；同时又要挪回去的等它）
  @ObservationIgnored private var returning: Task<Void, Never>?
  /// 从面板点开、临时放出来的 App（27：菜单关了再收回去）
  @ObservationIgnored private var revealing: Set<String> = []
  /// 面板刚被收起的时刻：点小箭头时按下那一下先被当成点了外面收起面板、松开时又来开（27 上系统不把这一下交给我们），
  /// 刚收的不再开
  @ObservationIgnored private var panelClosedAt: CFTimeInterval = 0
  /// 记下来的图标菜单（第 4 批 D9）：「bundle id#第几个」→ 菜单里各条路径（Prefs.menuBarTidyMenus，这台 Mac 自己的）
  @ObservationIgnored private(set) var menus: [String: [[String]]] = [:]
  /// 这次运行里每个图标上一次读到的菜单（只在内存）：和下一次比，两次都一样的项才记
  @ObservationIgnored private var menuSeen: [String: [[String]]] = [:]
  /// 搜索的行（apps、menus 没变就不重建）
  @ObservationIgnored private var searchCache:
    (apps: [String], menus: [String: [[String]]], rows: [MenuBarSearch.Row])?
  /// 悬停、点空白处、滚动、系统图标那一段（第 4 批）
  @ObservationIgnored private let reveal = MenuBarReveal()
  /// 按条件露出（第 5 批 D10）：哪个 App 带着哪几条（Prefs.menuBarTidyConditions）
  private(set) var conditions: [String: [MenuBarSections.Condition]] = [:]
  /// 配置档（第 5 批，27）：全部几套（默认那套名字是空的、总在第一个）和此刻用的那套
  private(set) var profiles: [MenuBarSections.Profile] = []
  private(set) var profile = ""
  /// 演示模式（第 5 批 D11）：手动开着的；isPresenting = 手动或者自动（Kitty 截图 / 录屏、投屏）
  private(set) var presenting = false
  private(set) var isPresenting = false
  /// 演示模式时藏起来的敏感 App（Prefs.menuBarTidySensitive）
  private(set) var sensitive: Set<String> = []
  /// 此刻是不是在录屏（AppDelegate 接）
  @ObservationIgnored var isRecordingScreen: () -> Bool = { false }
  /// 此刻是不是在录屏或录音（AppDelegate 接）：这时 replayd 开着的输入是本 App 的（CaptureActivity）
  @ObservationIgnored var isRecording: () -> Bool = { false }
  @ObservationIgnored let signals = MenuBarSignals()
  /// 27：条件满足、此刻露出来的 App；刚打开、先露几秒的 App 到什么时候
  @ObservationIgnored private var conditional: Set<String> = []
  @ObservationIgnored private var briefly: [String: Date] = [:]
  /// 15–26：因为条件满足展开着（条件不满足了再收）；上一秒满足的（只在新满足时展开）
  @ObservationIgnored private var conditionHeld = false
  @ObservationIgnored private var lastMet: Set<String> = []
  /// Kitty 正在截图 / 录屏框选的有几次（prepareForCapture 到 captureEnded；两次截图会叠着：出图在框选标记外面做）
  @ObservationIgnored private var capturing = 0
  /// 上一次自动挑的配置档（只在它变了时换：手动换过的不被每秒拉回去）
  @ObservationIgnored private var lastAutoProfile: String?
  @ObservationIgnored private var startedAt = Date.distantPast
  /// 系统开关方式上一次拨成的「该藏哪些」（一样就不再读写 cfprefsd）；读不了系统那份偏好；写完过一会儿复查
  @ObservationIgnored private var switchedTo: Set<String>?
  @ObservationIgnored private var switchAccessFailed = false
  @ObservationIgnored private var recheck: Task<Void, Never>?
  /// D5：指针在系统图标那一段上，白名单先放开（apply 照「不藏」算）；离开、系统的面板收了再收回
  @ObservationIgnored private var suspended = false
  @ObservationIgnored private var resumeTask: Task<Void, Never>?

  init(defaults: UserDefaults = .standard) { self.defaults = defaults }

  private var ownBundle: String { Bundle.main.bundleIdentifier ?? "" }

  // MARK: - 起停

  func start() {
    guard !isRunning else { return }
    isRunning = true
    state = .collapsed
    sections = MenuBarSections.decode(defaults.string(forKey: Prefs.menuBarTidySections) ?? "")
    menus = MenuBarSections.decodeMenus(defaults.string(forKey: Prefs.menuBarTidyMenus) ?? "")
    pressMethods = MenuBarSections.decodePressMethods(
      defaults.dictionary(forKey: Prefs.menuBarTidyPressMethods))
    forgetMenusIfOff()
    loadRules()
    // 上次用系统开关、没打开回来就退了（崩了、换了方式）：这次不用它了的话先按账打开回来
    if !usesSystemSwitch { restoreSwitchedOff() }
    switchedTo = nil
    switchAccessFailed = false
    startedAt = .now
    lastPrefs = prefsSnapshot()
    captureWasOn = captureInUse() != nil
    // 列表在主线程的事件循环里变（NSWorkspace 文档），回调里只取值、投回主线程
    runningObservation = NSWorkspace.shared.observe(\.runningApplications, options: [.new]) {
      @Sendable [weak self] _, change in
      let launched = (change.newValue ?? []).compactMap(Self.candidate(of:))
      Task { @MainActor in
        self?.apply()
        for app in launched {
          self?.noticeLaunch(of: app)
          self?.revealBriefly(app.bundleID, known: true)
        }
      }
    }
    let workspace = NSWorkspace.shared.notificationCenter
    observe(workspace, NSWorkspace.didWakeNotification) { [weak self] in self?.apply(force: true) }
    observe(workspace, NSWorkspace.didActivateApplicationNotification) { [weak self] in
      guard let self, defaults.bool(forKey: Prefs.menuBarTidyCollapseOnSwitch), state != .collapsed
      else { return }
      collapseWhenIdle(after: 0)
    }
    observe(NotificationCenter.default, UserDefaults.didChangeNotification) { [weak self] in
      self?.prefsChanged()
    }
    // 「始终隐藏」照 Ice 默认关；这台从测试包升上来、名单里已经有始终隐藏的，替他打开（不然那几个点小箭头就露出来了）
    if defaults.object(forKey: Prefs.menuBarTidyAlwaysHidden) == nil,
      sections.values.contains(.alwaysHidden)
    {
      defaults.set(true, forKey: Prefs.menuBarTidyAlwaysHidden)
    }
    applyChevron()
    if Self.usesDividers {
      // 收着时撑开的那条线占着菜单栏左边一大片空白：点它只在开了「点菜单栏空白处展开、收起」时算（展开着时它是一条细线，照常点）
      dividers.clicked = { [weak self] in
        guard let self else { return }
        if state == .collapsed, !defaults.bool(forKey: Prefs.menuBarTidyClickEmpty) { return }
        toggle()
      }
      installDividers()
    }
    reveal.onExpand = { [weak self] in
      guard let self, isRunning, block == nil, state == .collapsed else { return }
      move(to: .expanded, announce: false)
    }
    reveal.onCollapse = { [weak self] in
      guard let self, isRunning, state != .collapsed else { return }
      move(to: .collapsed)
    }
    reveal.onToggle = { [weak self] in
      guard let self, isRunning, block == nil else { return }
      move(to: MenuBarSections.emptyClicked(state, always: alwaysHiddenOn), announce: false)
    }
    reveal.onCommandDown = { [weak self] point in self?.commandDragBegan(at: point) }
    reveal.onCommandUp = { [weak self] in self?.commandDragEnded() }
    reveal.onSystemZone = { [weak self] inside in self?.systemZone(inside) }
    reveal.isCollapsed = { [weak self] in self?.state == .collapsed }
    configureReveal()
    apply()
    scan()
    // 第一次添加：Kitty 的图标刚建好时可能还没摆上菜单栏、量不到位置，过一会儿再读一遍
    if !defaults.bool(forKey: Prefs.menuBarTidyLaidOut) {
      Task { [weak self] in
        try? await Task.sleep(for: .seconds(3))
        guard let self, isRunning else { return }
        if Self.usesDividers, !defaults.bool(forKey: Prefs.menuBarTidyLaidOut) { installDividers() }
        scan()
      }
    }
    watch = Task { [weak self] in
      var tick = 0
      while !Task.isCancelled {
        try? await Task.sleep(for: .seconds(1))
        tick += 1
        self?.watchTick(tick)
      }
    }
  }

  func stop() {
    guard isRunning else { return }
    isRunning = false
    // 临时挪出来、还没挪回去的就留在原地（见 returnLentWhenIdle 的 ponytail）
    lentWait?.cancel()
    lentWait = nil
    lent = nil
    for (center, token) in observers { center.removeObserver(token) }
    observers = []
    runningObservation?.invalidate()
    runningObservation = nil
    watch?.cancel()
    rehide?.cancel()
    scanTask?.cancel()
    reveal.stop()
    resumeTask?.cancel()
    suspended = false
    signals.stop()
    conditional = []
    briefly = [:]
    conditionHeld = false
    capturing = 0
    lastMet = []
    presenting = false
    isPresenting = false
    lastAutoProfile = nil
    generation += 1  // 还在开的那几份回话时一律当过时的撤掉
    release()
    // 系统开关方式：Kitty 关掉的全部打开回来
    recheck?.cancel()
    restoreSwitchedOff()
    switchedTo = nil
    wanted = .none
    needsRetry = false
    setArrow(nil)
    if let chevron { NSStatusBar.system.removeStatusItem(chevron) }
    chevron = nil
    dragTask?.cancel()
    dragged = nil
    dividers.remove()
    panel.panel?.hide()
    revealing = []
    apps = []
    block = nil
    state = .collapsed
  }

  private func observe(
    _ center: NotificationCenter, _ name: Notification.Name,
    _ handler: @escaping @MainActor () -> Void
  ) {
    let token = center.addObserver(forName: name, object: nil, queue: .main) { _ in
      MainActor.assumeIsolated { handler() }
    }
    observers.append((center, token))
  }

  /// 一个 App 取成值（KVO 的回调里调，不在主线程隔离里）
  nonisolated private static func candidate(of app: NSRunningApplication) -> MenuBarItems.Candidate?
  {
    guard let bundle = app.bundleIdentifier else { return nil }
    return MenuBarItems.Candidate(
      bundleID: bundle, name: app.localizedName ?? bundle, pid: app.processIdentifier,
      path: app.bundleURL?.path ?? "")
  }

  // MARK: - 收起 / 展开

  /// 点小箭头、快捷键「显示收起的图标」：收着就展开，露着就收起；all = 连「始终隐藏」的一起（⌥ 点、「全部展开」）
  func toggle(all: Bool = false) {
    guard explainBlock() else { return }
    move(to: MenuBarSections.toggled(state, all: all))
  }

  func expand(all: Bool = false) {
    guard explainBlock() else { return Log.menuBarTidy.warning("展开不了（被挡着）") }
    Log.menuBarTidy.info(all ? "展开全部" : "展开")
    move(to: all ? .expandedAll : .expanded)
  }

  func collapse() {
    guard block == nil else { return }
    Log.menuBarTidy.info("收起")
    move(to: .collapsed)
  }

  /// 换到 next；15–26 演示模式拦住了返回 false。announce：被拦时岛上说不说（用户自己点的才说；悬停、条件、刚打开这些不说）
  @discardableResult private func move(to next: MenuBarSections.State, announce: Bool = true)
    -> Bool
  {
    // 15–26 演示模式开着：要露出的那段里有敏感 App 就不展开（这里只能整段露）
    if Self.usesDividers, isPresenting, next != .collapsed, exposesSensitive(next) {
      if announce {
        island?.show(
          "演示模式开着", detail: "收起的图标里有要藏的 App，先不展开", tone: .info, symbol: Self.presentSymbol)
      }
      return false
    }
    // 从面板点开、临时放出来的：换了状态就不再单独放（不然收着时它一直露着）
    revealing = []
    conditionHeld = false
    state = next
    apply()
    applyChevron()
    if state == .collapsed {
      rehide?.cancel()
      // 15–26：图标的位置是展开时读的，收起后重读一遍（条件、演示模式按位置认哪段，评审）
      if Self.usesDividers {
        Task { [weak self] in
          try? await Task.sleep(for: .milliseconds(400))
          guard let self, isRunning, state == .collapsed else { return }
          scan()
        }
      }
    } else {
      let seconds = defaults.integer(forKey: Prefs.menuBarTidyRehide)
      if seconds > 0 { collapseWhenIdle(after: seconds) } else { rehide?.cancel() }
      // 15–26：收着时扫的位置在屏幕外，展开后等系统画好重读一遍（面板、条件按位置认哪段）
      if Self.usesDividers {
        Task { [weak self] in
          try? await Task.sleep(for: .milliseconds(400))
          guard let self, isRunning, state != .collapsed else { return }
          let found = await MenuBarItems.scan(MenuBarItems.candidates())
          guard isRunning, state != .collapsed else { return }
          apps = found
        }
      }
    }
    return true
  }

  /// 收不起来时在岛上说为什么、手上的白名单撤掉；能收 true
  private func explainBlock() -> Bool {
    let next = currentBlock()
    if next != block {
      block = next
      apply()
      applyChevron()
    }
    guard let next else { return true }
    switch next {
    case .unavailable:
      island?.show("这台 Mac 上收不了菜单栏图标", tone: .warning, symbol: Self.symbol)
    case .outsideApplications:
      island?.show(
        "把 Kitty Tools 挪进「应用程序」文件夹才能收起",
        detail: "放在别处时系统会把它自己的图标也一起藏掉；或者在设置里把收起方式换成「系统开关」",
        tone: .warning, symbol: Self.symbol)
    case .rival:
      island?.show(
        "另一个收纳菜单栏图标的 App 正在运行", detail: "两个一起用会互相顶掉，先不收起", tone: .warning,
        symbol: Self.symbol)
    case .noAccess:
      island?.show(
        "读不了系统设置里菜单栏的开关", detail: "重新选一次那份文件，或者在设置里把收起方式换回「白名单」",
        tone: .warning, symbol: Self.symbol,
        actions: [Island.Action("选文件…", opens: true) { [weak self] in self?.regainAccess() }])
    }
    return false
  }

  /// 过一会儿收起；指针还在菜单栏上、有菜单开着（多半是刚露出来的那个图标的菜单、弹窗）时再等一秒。
  /// 自动收回和「切换 App 时收回」都走这里：点开一个图标的弹窗常会把它的 App 切到前台，不能当场收（评审 4）
  private func collapseWhenIdle(after seconds: Int) {
    rehide?.cancel()
    rehide = Task { [weak self] in
      if seconds > 0 { try? await Task.sleep(for: .seconds(seconds)) }
      while !Task.isCancelled {
        guard let self, state != .collapsed || !revealing.isEmpty else { return }
        if !Self.pointerInMenuBar(), !MenuBarItems.menuIsOpen() {
          revealing = []
          return state == .collapsed ? apply() : collapse()
        }
        try? await Task.sleep(for: .seconds(1))
      }
    }
  }

  /// 指针在哪块屏的菜单栏那一条上（刘海屏的菜单栏比别的高）。顶上那一排像素 y == maxY，frame.contains 不算它（评审 6）
  private static func pointerInMenuBar() -> Bool {
    let point = NSEvent.mouseLocation
    guard let screen = NSScreen.screens.first(where: { NSMouseInRect(point, $0.frame, false) })
    else {
      return false
    }
    let height = max(NSStatusBar.system.thickness, screen.safeAreaInsets.top)
    return point.y >= screen.frame.maxY - height - 2
  }

  // MARK: - 白名单

  /// 按现在的名单、状态算该放行哪些，变了就换一份。force：名单没变也重开（醒来、系统菜单栏进程重启过）
  func apply(force: Bool = false) {
    guard isRunning else { return }
    block = currentBlock()
    // 15–26：只管两条线多宽；收不起来时（别的收纳工具在跑）两条都露着
    if Self.usesDividers { return dividers.apply(block == nil ? state : .expandedAll) }
    let running = MenuBarItems.runningBundles()
    if usesSystemSwitch {
      // 拨系统设置的开关：不开白名单（没有它的副作用，D5 的放开也用不着）
      if assertion != nil || !inFlight.isEmpty || wanted != .none {
        generation += 1
        wanted = .none
        release()
      }
      suspended = false
      let plan =
        block == nil
        ? MenuBarSections.plan(
          running: running, sections: effectiveSections, state: state, own: ownBundle,
          revealing: revealing.union(conditional).union(briefly.keys),
          hiding: isPresenting ? sensitive : [])
        : .none
      // Kitty 自己的两个版本（正式版、Dev 版）都不碰
      let hide: Set<String> =
        plan.holds
        ? Set(running).subtracting(plan.allowed).filter { !$0.hasPrefix("com.yy.kitty-tools") }
        : []
      return switchSystem(hide, force: force)
    }
    // D5 放开着时只藏演示模式要藏的那几个（不然指针一挪到时钟上，录屏里就有它们，评审）
    let presentingOnly =
      isPresenting
      ? MenuBarSections.plan(
        running: running, sections: [:], state: .expandedAll, own: ownBundle, hiding: sensitive)
      : .none
    var plan =
      block != nil
      ? .none
      : suspended
        ? presentingOnly
        : MenuBarSections.plan(
          running: running, sections: effectiveSections, state: state, own: ownBundle,
          revealing: revealing.union(conditional).union(briefly.keys),
          hiding: isPresenting ? sensitive : [])
    // 要藏东西了、指针却已经停在系统图标那一段上（停在时钟上时用滚动 / 快捷键收起、插件刚开）：先放开，离开了再收（D5）
    if !suspended, plan.holds, reveal.inSystemZone,
      defaults.bool(forKey: Prefs.menuBarTidySystemRelease)
    {
      suspended = true
      plan = presentingOnly
    }
    guard force || needsRetry || plan != wanted else { return }
    wanted = plan
    needsRetry = false
    generation += 1
    guard plan.holds else { return release() }
    let current = generation
    guard
      let next = MenuBarAllowList.activate(
        allowing: plan.allowed,
        done: { [weak self] succeeded in self?.activated(succeeded, generation: current) })
    else {
      needsRetry = true
      Log.menuBarTidy.error("menubar-tidy: 开不了白名单")
      return
    }
    inFlight[current] = next
  }

  private func activated(_ succeeded: Bool, generation current: Int) {
    guard let next = inFlight.removeValue(forKey: current) else { return }
    // 过时的（后来又要了别的、或者已经停了）：开成了也撤掉
    guard current == generation, isRunning else { return MenuBarAllowList.invalidate(next) }
    guard succeeded else {
      MenuBarAllowList.invalidate(next)
      needsRetry = true
      Log.menuBarTidy.error("menubar-tidy: 白名单没开成")
      return
    }
    if let assertion { MenuBarAllowList.invalidate(assertion) }
    assertion = next
    agentPID = Self.agentPID()
  }

  /// 系统开关方式：按「此刻该藏哪些」拨系统设置的开关（MenuBarSystemSwitch.plan：只关开着的、只开账上的）。先记账（当场落盘）
  /// 再写；打开的那几个**先不从账上去掉**，过 2 秒复查读回来确认开着了才去（写完被系统菜单栏进程整段盖回去的，复查时再打开）。
  /// 读写不成的每 10 秒重试；读不了（访问权没了）算收不起（.noAccess），岛上说、给重新选文件
  private func switchSystem(_ hide: Set<String>, force: Bool) {
    guard force || needsRetry || hide != switchedTo else { return }
    needsRetry = false
    let ledger = MenuBarSystemSwitch.ledger(defaults)
    guard let data = MenuBarSystemSwitch.read(), let allowed = MenuBarSystemSwitch.allowed(in: data)
    else {
      needsRetry = true
      if !switchAccessFailed {
        switchAccessFailed = true
        Log.menuBarTidy.error("menubar-tidy: 读不了系统开关")
        block = currentBlock()
        applyChevron()
      }
      return
    }
    if switchAccessFailed {
      // 又读得到了：解除收不起，照常再来一遍
      switchAccessFailed = false
      Task { [weak self] in self?.apply(force: true) }
      return
    }
    let plan = MenuBarSystemSwitch.plan(hide: hide, switchedOff: ledger, allowed: allowed)
    let before = ledger.union(plan.switchedOff)
    if before != ledger { MenuBarSystemSwitch.saveLedger(before, defaults) }
    if !plan.changes.isEmpty {
      guard let next = MenuBarSystemSwitch.setting(plan.changes, in: data) else { return }
      switch MenuBarSystemSwitch.write(next, over: data, expecting: plan.changes) {
      case .written: break
      case .stale:
        // 读和写之间系统刚改过：马上重读重算
        switchedTo = nil
        scheduleRecheck(after: .milliseconds(300))
        return
      case .failed:
        needsRetry = true
        Log.menuBarTidy.error("menubar-tidy: 系统开关没写成")
        return
      }
      scheduleRecheck(after: .seconds(2))
    } else if plan.switchedOff != before {
      // 这一轮没有要拨的：账上已经确认开着的去掉
      MenuBarSystemSwitch.saveLedger(plan.switchedOff, defaults)
    }
    // 该藏的里有系统还没记过的 App：先不记「拨好了」，下一轮再看
    switchedTo = hide.allSatisfy { allowed[$0] != nil } ? hide : nil
  }

  private func scheduleRecheck(after delay: Duration) {
    recheck?.cancel()
    recheck = Task { [weak self] in
      try? await Task.sleep(for: delay)
      guard let self, !Task.isCancelled, isRunning, usesSystemSwitch else { return }
      switchedTo = nil
      apply()
    }
  }

  /// 按账打开回来；还有打不开的，岛上说是哪几个、去哪开
  private func restoreSwitchedOff() {
    if let left = MenuBarSystemSwitch.restore(defaults) {
      Self.announceStillOff(left, island: island)
    }
  }

  /// 系统设置 › 菜单栏 里还关着 Kitty 关掉的这几个（打开回来没成）
  static func announceStillOff(_ bundles: [String], island: Island?) {
    island?.show(
      "这几个 App 还关在 系统设置 › 菜单栏 里", detail: "\(MenuBarSystemSwitch.names(bundles))：是 Kitty 关的，没能打开回来",
      tone: .warning, symbol: symbol,
      actions: [Island.Action("打开系统设置", opens: true) { MenuBarTidyTab.openSystemSettings() }])
  }

  /// 「选文件…」：重新请用户选一次那份文件，读得到了照常收
  func regainAccess() {
    guard MenuBarSystemSwitch.requestAccess() else { return }
    switchAccessFailed = false
    apply(force: true)
  }

  /// 设置里换成「系统开关」：没选过那份文件的先请用户选一次（打开面板），读得到才换
  func useSystemSwitch() -> Bool {
    guard MenuBarSystemSwitch.isAvailable, MenuBarSystemSwitch.requestAccess() else { return false }
    defaults.set("systemSwitch", forKey: Prefs.menuBarTidyEngine)
    return true
  }

  /// 撤掉手上的白名单（全部图标回来）；还在开的那几份回话时按过时的撤（调用前 generation 已经变过）
  private func release() {
    if let assertion { MenuBarAllowList.invalidate(assertion) }
    assertion = nil
    agentPID = nil
  }

  private func currentBlock() -> Block? {
    if !Self.isAvailable { return .unavailable }
    // 不在「应用程序」里只碍着 27 的白名单（系统不认放行）；15–26 的分隔线不管 App 在哪
    if usesSystemSwitch, switchAccessFailed { return .noAccess }
    if !Self.usesDividers, !usesSystemSwitch,
      !MenuBarSections.isInApplications(Bundle.main.bundlePath)
    {
      return .outsideApplications
    }
    let running = NSWorkspace.shared.runningApplications.compactMap(\.bundleIdentifier)
    if running.contains(where: MenuBarSections.isRival) { return .rival }
    return nil
  }

  private static func agentPID() -> pid_t? {
    NSRunningApplication.runningApplications(withBundleIdentifier: "com.apple.MenuBarAgent").first?
      .processIdentifier
  }

  /// 每秒一次：麦克风 / 摄像头开始用了、白名单正开着就全部展开一次；开着白名单时每 30 秒看系统菜单栏进程换没换；
  /// 上次没开成的每 10 秒重试一次
  private func watchTick(_ tick: Int) {
    evaluate()
    if needsRetry, tick % 10 == 0 { apply() }
    // 不用系统开关了、账上还有没打开回来的（上一次读不了）：每 10 秒再试，不出声
    if tick % 10 == 5, !usesSystemSwitch,
      !MenuBarSystemSwitch.ledger(defaults).isEmpty
    {
      MenuBarSystemSwitch.restore(defaults)
    }
    if assertion != nil, tick % 30 == 0, Self.agentPID() != agentPID { apply(force: true) }
    // 15–26 的分隔线不藏系统的麦克风提示：不用看
    // 系统开关方式也不藏系统的提示
    guard !Self.usesDividers, !usesSystemSwitch,
      defaults.bool(forKey: Prefs.menuBarTidyCaptureExpands)
    else { return }
    let user = captureInUse()
    defer { captureWasOn = user != nil }
    // 指针在系统图标那一段上、白名单先放开着（D5）时也算：放开结束后照样会把提示藏起来
    guard let user, !captureWasOn, assertion != nil || suspended else { return }
    move(to: .expandedAll)
    switch user {
    case .camera:
      island?.show(
        "摄像头开始用了", detail: "收起的图标先露出来，让系统的提示看得见", tone: .info, symbol: "video.fill")
    case .microphone(let name):
      island?.show(
        "「\(name)」在用麦克风", detail: "收起的图标先露出来，让系统的提示看得见", tone: .info, symbol: "mic.fill")
    }
  }

  private enum CaptureUser {
    case microphone(String)
    case camera
  }

  private func captureInUse() -> CaptureUser? {
    if isRecording() { recordedAt = .now }
    let ownCapture = Date.now.timeIntervalSince(recordedAt) < 3
    if let pid = CaptureActivity.microphoneUsers(ownCapture: ownCapture).first {
      let name =
        NSRunningApplication(processIdentifier: pid)?.localizedName ?? String(localized: "一个 App")
      return .microphone(name)
    }
    return CaptureActivity.cameraInUse() ? .camera : nil
  }

  // MARK: - 名单

  /// 设置页改一个 App 的段
  func setSection(_ section: MenuBarSections.Section, for bundle: String) {
    var next = sections
    next[bundle] = section
    save(next)
  }

  /// 一键还原（用户 2026-12-10「防止用户误操作」）：这个插件对菜单栏和系统改过的全部撤回——系统开关里 Kitty 关掉的按账打开、
  /// 收起方式换回白名单、图标间距改回系统默认、名单全部改回常显（先换回默认那套配置档）、关掉演示模式，图标当场全部露出来。
  /// Kitty 自己的分组、配置档里存的名单、记下的菜单项不动。15–26 上图标归哪段看位置，只能全部展开（不自动收回）
  func restoreEverything() {
    guard isRunning else { return }
    presenting = false
    if !profile.isEmpty { switchProfile(to: "", announce: false) }
    let left = MenuBarSystemSwitch.restore(defaults)
    defaults.removeObject(forKey: Prefs.menuBarTidyEngine)
    let spacingChanged = MenuBarSpacing.current() != .standard
    if spacingChanged { MenuBarSpacing.set(.standard) }
    if Self.usesDividers {
      move(to: .expandedAll)
      rehide?.cancel()
    } else {
      save(sections.mapValues { _ in .shown })
      move(to: .collapsed)
    }
    if let left { return Self.announceStillOff(left, island: island) }
    let detail: LocalizedStringResource =
      Self.usesDividers
      ? "要一直露着，按住 ⌘ 把图标拖到竖线（|）右边" : "菜单栏上的图标全部露出来了"
    island?.show(
      spacingChanged ? "都还原了，图标间距要各 App 重新打开才变回去" : "都还原了", detail: detail,
      tone: .success, symbol: Self.symbol)
  }

  private func save(_ map: [String: MenuBarSections.Section]) {
    sections = map
    defaults.set(MenuBarSections.encode(map), forKey: Prefs.menuBarTidySections)
    apply()
  }

  /// 偏好变了：只在和这个插件有关的那几样变了时动（别的偏好一天写很多次）
  private func prefsChanged() {
    guard isRunning, !isApplyingPrefs else { return }
    let snapshot = prefsSnapshot()
    guard snapshot != lastPrefs else { return }
    lastPrefs = snapshot
    isApplyingPrefs = true
    defer { isApplyingPrefs = false }
    let stored = MenuBarSections.decode(defaults.string(forKey: Prefs.menuBarTidySections) ?? "")
    if stored != sections { sections = stored }
    forgetMenusIfOff()
    // 换回白名单：系统开关里 Kitty 关掉的打开回来（换成系统开关时 apply 自己撤白名单）
    if !usesSystemSwitch { restoreSwitchedOff() }
    switchedTo = nil
    // 配置档的自动条件改了（导入、同步）才重新挑；别的偏好变了不清（不然手动换过的会被拉回去，评审）
    let triggers = profiles.map { [$0.name, $0.trigger?.code ?? ""] }
    loadRules()
    if profiles.map({ [$0.name, $0.trigger?.code ?? ""] }) != triggers { lastAutoProfile = nil }
    evaluate()
    configureReveal()
    applyChevron()
    // 15–26：「始终隐藏」开关换了，双线跟着建 / 拿掉
    if Self.usesDividers, dividers.isInstalled, dividers.hasAlways != alwaysHiddenOn {
      installDividers()
    }
    apply()
  }

  private func prefsSnapshot() -> [String] {
    [
      defaults.string(forKey: Prefs.menuBarTidySections) ?? "",
      "\(defaults.bool(forKey: Prefs.menuBarTidyChevron))",
      "\(defaults.bool(forKey: Prefs.menuBarTidyHover))",
      "\(defaults.bool(forKey: Prefs.menuBarTidyClickEmpty))",
      "\(defaults.bool(forKey: Prefs.menuBarTidyScroll))",
      "\(defaults.bool(forKey: Prefs.menuBarTidySystemRelease))",
      "\(defaults.bool(forKey: Prefs.menuBarTidyRemembersMenus))",
      defaults.string(forKey: Prefs.menuBarTidyConditions) ?? "",
      defaults.string(forKey: Prefs.menuBarTidyProfiles) ?? "",
      defaults.string(forKey: Prefs.menuBarTidyProfile) ?? "",
      (defaults.stringArray(forKey: Prefs.menuBarTidySensitive) ?? []).joined(separator: ","),
      "\(defaults.bool(forKey: Prefs.menuBarTidyPresentAuto))",
      defaults.string(forKey: Prefs.menuBarTidyEngine) ?? "",
      "\(alwaysHiddenOn)",
      "\(defaults.double(forKey: Prefs.menuBarTidyHoverDelay))",
      // Kitty 的图标藏起来 / 露出来：小箭头在它上面和单独一项之间换
      "\(defaults.bool(forKey: Prefs.statusItemVisible))",
    ]
  }

  /// 按开关挂上 / 拿掉展开方式的监听；系统图标那一段只在 27 的白名单方式下看（15–26 的分隔线不藏系统图标）
  private func configureReveal() {
    let delay = min(3, max(0.1, defaults.double(forKey: Prefs.menuBarTidyHoverDelay)))
    reveal.hoverDelay = .milliseconds(Int(delay * 1000))
    reveal.configure(
      hover: defaults.bool(forKey: Prefs.menuBarTidyHover),
      click: defaults.bool(forKey: Prefs.menuBarTidyClickEmpty),
      scroll: defaults.bool(forKey: Prefs.menuBarTidyScroll),
      systemZone: !Self.usesDividers && !usesSystemSwitch
        && defaults.bool(forKey: Prefs.menuBarTidySystemRelease),
      commandDrag: true)
  }

  /// D5：指针进了系统图标那一段、白名单正收着——先放开（收起的图标露一下，时钟、电池、Wi‑Fi 点得动）；出来了、系统的面板
  /// （控制中心、通知中心、图标的菜单）都收了再收回
  private func systemZone(_ inside: Bool) {
    resumeTask?.cancel()
    if inside {
      guard !suspended, wanted.holds else { return }
      suspended = true
      apply()
      return
    }
    guard suspended else { return }
    // 在边上来回晃不反复开关（每开一次系统菜单栏重排一次）、点了 Wi‑Fi 往下移时面板还没出来：先等 0.8 s；有菜单 / 面板开着
    // 再等，最多 30 s（有的 App 一直挂着一扇 101 层的窗口）
    resumeTask = Task { [weak self] in
      try? await Task.sleep(for: .milliseconds(800))
      for _ in 0..<100 {
        guard let self, !Task.isCancelled else { return }
        if !MenuBarItems.menuIsOpen() { break }
        try? await Task.sleep(for: .milliseconds(300))
      }
      guard let self, !Task.isCancelled else { return }
      suspended = false
      apply()
    }
  }

  /// 「记下图标菜单里的项」关着：已经记下的一起忘掉（不管插件在不在跑、内存里有没有）
  private func forgetMenusIfOff() {
    guard !defaults.bool(forKey: Prefs.menuBarTidyRemembersMenus) else { return }
    menus = [:]
    menuSeen = [:]
    if defaults.object(forKey: Prefs.menuBarTidyMenus) != nil {
      defaults.removeObject(forKey: Prefs.menuBarTidyMenus)
    }
  }

  /// 重新读一遍谁在菜单栏上有图标（设置页打开时、启动时）；第一次读到的一律常显，以后新出现的照「新出现的图标」那一档
  func scan() {
    scanTask?.cancel()
    isScanning = true
    let candidates = MenuBarItems.candidates()
    scanTask = Task { [weak self] in
      let found = await MenuBarItems.scan(candidates)
      guard let self, !Task.isCancelled else { return }
      isScanning = false
      apps = found
      // 第一次添加、Kitty 的图标还量不到位置：先不往名单里写（不然一律记成常显，就再也不会照位置收起了）
      if layOutFirstTime(found) { place(found, firstScan: sections.isEmpty) }
      // 面板开着：照新读到的再填一次
      if let open = panel.panel, open.isVisible {
        fillPanel()
        open.setContentHeight(panelHeight())
      }
    }
  }

  /// 第一次添加（27，照 Ice）：Kitty 图标左边的 App 记成收起、右边的常显，菜单栏当场变短，小箭头一定看得见。只做一次
  /// （Prefs.menuBarTidyLaidOut），只在名单还空着时做（测试包里已经排好的不动）；Kitty 的图标藏着时不量、照旧一律常显。
  /// Kitty 的图标刚建好、量不到位置时返回 false：这一次先不写名单，下一次再来
  private func layOutFirstTime(_ found: [MenuBarItems.App]) -> Bool {
    guard !Self.usesDividers, !defaults.bool(forKey: Prefs.menuBarTidyLaidOut), !found.isEmpty
    else { return true }
    guard sections.isEmpty, defaults.bool(forKey: Prefs.statusItemVisible) else {
      defaults.set(true, forKey: Prefs.menuBarTidyLaidOut)
      return true
    }
    guard let kitty = kittyFrame(), kitty.width > 0, kitty.minX > 0 else { return false }
    defaults.set(true, forKey: Prefs.menuBarTidyLaidOut)
    let next = MenuBarSections.firstLayout(
      found.map { ($0.bundleID, $0.frames) }, boundary: kitty.minX, existing: sections)
    if next != sections { save(next) }
    return true
  }

  /// 15–26：建分隔线。第一次（Prefs.menuBarTidyLaidOut）把竖线摆到 Kitty 图标紧左边（照 Ice：它的图标和「隐藏」线挨着），
  /// 双线（「始终隐藏」开着才建）摆到竖线紧左边。位置是系统记的（本 App 偏好里的 NSStatusItem Preferred Position，离屏幕右边多远，
  /// 越大越靠左），建之前写好；之后用户 ⌘ 拖到哪就在哪。Kitty 的位置读不到（图标藏着、刚建好）时照旧建在最左、下次启动再摆
  private func installDividers() {
    let standard = UserDefaults.standard
    let key = { (autosave: String) in "NSStatusItem Preferred Position \(autosave)" }
    if !defaults.bool(forKey: Prefs.menuBarTidyLaidOut),
      let kitty = MenuBarSections.anchorPosition(
        stored: kittyAutosaveName().flatMap { standard.object(forKey: key($0)) as? Double },
        frame: kittyFrame(),
        screenMaxX: kittyFrame().flatMap { frame in
          NSScreen.screens.first { $0.frame.intersects(frame) }?.frame.maxX
        } ?? 0)
    {
      // 已经建过的（测试包里排在最左的）拿掉重摆
      defaults.set(true, forKey: Prefs.menuBarTidyLaidOut)
      dividers.remove()
      standard.set(kitty + 1, forKey: key(MenuBarDividers.hiddenName))
      standard.set(kitty + 2, forKey: key(MenuBarDividers.alwaysName))
    } else if alwaysHiddenOn, !dividers.hasAlways,
      standard.object(forKey: key(MenuBarDividers.alwaysName)) == nil,
      let hidden = standard.object(forKey: key(MenuBarDividers.hiddenName)) as? Double
    {
      // 后来才打开「始终隐藏」：双线摆到竖线紧左边
      standard.set(hidden + 1, forKey: key(MenuBarDividers.alwaysName))
    }
    dividers.install(always: alwaysHiddenOn)
    dividers.apply(block == nil ? state : .expandedAll)
  }

  /// 按住 ⌘ 在菜单栏上按下（照 Ice：⌘ 拖的时候各段都露出来）：先记下按在哪个 App 的图标上（27：松手后看它落在 Kitty 图标哪边），
  /// 再全部露出来。点在空白处、自己的图标上也露（Ice 一样）
  private func commandDragBegan(at point: CGPoint) {
    guard isRunning, block == nil else { return }
    dragTask?.cancel()
    dragTask = Task { [weak self] in
      guard let self else { return }
      if !Self.usesDividers {
        let hit = await drawnItems().first { !$0.system && $0.frame.contains(point) }
        guard !Task.isCancelled else { return }
        dragged = hit.flatMap { NSRunningApplication(processIdentifier: $0.pid)?.bundleIdentifier }
          .flatMap { $0 == ownBundle ? nil : $0 }
      }
      if state != .expandedAll { move(to: .expandedAll, announce: false) }
    }
  }

  /// 松手：27 上那个 App 的图标落在 Kitty 图标左边 = 收起、右边 = 常显（同设置里改，岛上说一声）；15–26 图标归哪段看位置，重读一遍
  private func commandDragEnded() {
    guard isRunning else { return }
    let began = dragTask
    Task { [weak self] in
      await began?.value
      // 等系统菜单栏放好
      try? await Task.sleep(for: .milliseconds(500))
      guard let self, isRunning else { return }
      if Self.usesDividers { return scan() }
      guard let bundle = dragged else { return }
      dragged = nil
      guard let kitty = kittyFrame(), kitty.width > 0,
        let pid = NSRunningApplication.runningApplications(withBundleIdentifier: bundle).first?
          .processIdentifier
      else { return }
      let frames = await drawnItems().filter { $0.pid == pid }.map(\.frame)
      guard isRunning,
        let next = MenuBarSections.dropped(
          frames: frames, boundary: kitty.minX,
          current: MenuBarSections.section(of: bundle, in: sections))
      else { return }
      setSection(next, for: bundle)
      let name = apps.first { $0.bundleID == bundle }.map(MenuBarTidyTab.displayName) ?? bundle
      // 先给不可选的值：三目直接写进可选参数只抽得到第一个分支（TRANSLATION.md）
      let detail: LocalizedStringResource =
        next == .shown ? "拖到 Kitty 图标左边就收起" : "点 Kitty 图标左边的小箭头露出来；拖回右边一直显示"
      island?.show(
        next == .shown ? "「\(name)」一直显示" : "「\(name)」收起来了", detail: detail, tone: .info,
        symbol: Self.symbol)
    }
  }

  /// 新启动的 App 过一会儿（图标要等它建好）看它有没有图标
  private func noticeLaunch(of candidate: MenuBarItems.Candidate) {
    let bundle = candidate.bundleID
    guard sections[bundle] == nil, bundle != ownBundle else { return }
    Task { [weak self] in
      try? await Task.sleep(for: .seconds(2))
      let found = await MenuBarItems.scan([candidate])
      guard let self, isRunning, !found.isEmpty else { return }
      apps = (apps.filter { $0.bundleID != bundle } + found).sorted {
        $0.name.localizedStandardCompare($1.name) == .orderedAscending
      }
      // 第一次添加还没照位置排好（27）：等 scan 那一轮一起排
      if Self.usesDividers || defaults.bool(forKey: Prefs.menuBarTidyLaidOut) {
        place(found, firstScan: sections.isEmpty)
      }
      revealBriefly(bundle, known: false, found: found)
    }
  }

  /// 没在名单里的 App 写进去（或者问一句）。15–26 上图标归哪段看位置，不记名单、不问
  private func place(_ found: [MenuBarItems.App], firstScan: Bool) {
    guard !Self.usesDividers else { return }
    let rule =
      MenuBarSections.NewApps(rawValue: defaults.string(forKey: Prefs.menuBarTidyNewApps) ?? "")
      ?? .shown
    var next = sections
    for app in found where next[app.bundleID] == nil {
      if let section = MenuBarSections.placement(rule: rule, firstScan: firstScan) {
        next[app.bundleID] = section
      } else if !asked.contains(app.bundleID) {
        asked.insert(app.bundleID)
        ask(about: app)
      }
    }
    if next != sections { save(next) }
  }

  /// 「新出现的图标：问我」：岛上问收不收
  private func ask(about app: MenuBarItems.App) {
    let bundle = app.bundleID
    island?.show(
      "「\(app.name)」在菜单栏上加了图标", detail: "要收起来吗？", tone: .info, symbol: Self.symbol,
      actions: [
        Island.Action(
          LocalizedStringResource(
            "menuBarTidy.ask.hide", defaultValue: "收起", comment: "刘海岛上问新图标收不收：收起")
        ) {
          [weak self] in self?.setSection(.hidden, for: bundle)
        },
        Island.Action("一直显示") { [weak self] in self?.setSection(.shown, for: bundle) },
      ])
  }

  // MARK: - 面板（第 3 批）

  /// 27 上系统菜单栏此刻画着的图标（主线程外读，第一次约 0.24 s）
  private func drawnItems() async -> [MenuBarItems.Drawn] {
    await MenuBarItems.drawnItems(
      agent: NSRunningApplication.runningApplications(
        withBundleIdentifier: "com.apple.MenuBarAgent"
      )
      .first?.processIdentifier)
  }

  /// 快捷键「打开收起的图标」、菜单、启动器：开着就收，没开就照设置的位置开
  func togglePanel() {
    let place =
      MenuBarSections.PanelPlace(
        rawValue: defaults.string(forKey: Prefs.menuBarTidyPanelPlace) ?? "")
      ?? .chevron
    switch place {
    case .chevron: togglePanel(below: chevronFrame())
    case .pointer: togglePanel(anchor: NSEvent.mouseLocation)
    case .top: togglePanel(below: nil)
    }
  }

  private func togglePanel(below icon: NSRect? = nil, anchor: NSPoint? = nil) {
    if let open = panel.panel, open.isVisible { return open.dismiss() }
    guard explainBlock() else { return }
    fillPanel()
    let shown = panel.open()
    shown.setContentHeight(panelHeight())
    shown.present(makingKey: true, anchor: anchor, atTop: icon == nil && anchor == nil, below: icon)
    scan()  // 读一遍最新的（新开的 App、换了位置的）；读回来再填一次
  }

  private func makePanel() -> OverlayPanel {
    panelModel.onOpen = { [unowned self] item, showMenu in open(item, showMenu: showMenu) }
    panelModel.onSettings = { [unowned self] in
      panel.panel?.hide()
      openSettings()
    }
    panelModel.search = { [unowned self] in searchRows($0, limit: 8) }
    panelModel.onRun = { [unowned self] target in
      panel.panel?.hide()
      open(target: target)
    }
    panelModel.onResize = { [unowned self] in
      panel.panel?.setContentHeight(panelHeight(), animated: !panelModel.isTyping)
    }
    let made = OverlayPanel(
      size: NSSize(width: MenuBarPanelLayout.width, height: panelHeight()), firstMouse: true,
      autoHide: .clickOutside, isPinned: { false }, content: MenuBarPanelView(model: panelModel))
    made.onHide = { [unowned self] in panelClosedAt = CACurrentMediaTime() }
    return made
  }

  private func panelHeight() -> CGFloat {
    if panelModel.query != nil {
      return MenuBarPanelLayout.searchHeight(rows: panelModel.results.count)
    }
    return MenuBarPanelLayout.height(itemsPerGroup: panelModel.groups.map(\.items.count))
  }

  /// 面板里列哪些：27 是名单里收起 / 始终隐藏、此刻在跑、有图标的 App（一个图标一格）；15–26 是两条线左边的，和被刘海挡住的
  private func fillPanel() {
    // 新开的面板不接着上次的搜索
    if !(panel.panel?.isVisible ?? false) {
      panelModel.query = nil
      panelModel.results = []
    }
    let groups = MenuBarSections.decodeGroups(
      defaults.string(forKey: Prefs.menuBarTidyGroups) ?? "")
    var entries: [(id: String, bundle: String, section: MenuBarSections.Section)] = []
    var names: [String: String] = [:]
    var notched: [String] = []
    let notches = MenuBarItems.notchesInAXSpace()
    for app in apps where !(isPresenting && sensitive.contains(app.bundleID)) {
      let sectionsOfIcons: [MenuBarSections.Section?] =
        Self.usesDividers
        ? app.frames.map { dividers.section(of: $0) }
        : Array(
          repeating: MenuBarSections.section(of: app.bundleID, in: effectiveSections),
          count: app.count)
      let name = MenuBarTidyTab.displayName(app)
      for (index, section) in sectionsOfIcons.enumerated() {
        let id = MenuBarSections.iconKey(app.bundleID, index)
        // 格子上画的是 App 图标：一个 App 有几个图标时名字带序号分开（同搜索）
        names[id] = sectionsOfIcons.count > 1 ? "\(name) \(index + 1)" : name
        if let section, section != .shown {
          entries.append((id, app.bundleID, section))
        } else if Self.usesDividers, app.frames.indices.contains(index),
          MenuBarSections.coveredByNotch([app.frames[index]], notches: notches)
        {
          notched.append(id)
        }
      }
    }
    // id 分开自己起的名字和三种段（起的名字可能正好叫「收起」）
    var built = MenuBarSections.panelGroups(entries, groups: groups).map { group in
      if let name = group.name { return (id: "custom:\(name)", title: name, ids: group.items) }
      return group.section == .alwaysHidden
        ? (id: "section:always", title: String(localized: "始终隐藏"), ids: group.items)
        : (
          id: "section:hidden", title: String(localized: MenuBarTidyTab.hiddenTitle),
          ids: group.items
        )
    }
    if !notched.isEmpty {
      built.append((id: "section:notch", title: String(localized: "被刘海挡住的"), ids: notched))
    }
    let hints = MenuBarSections.hints(for: built.flatMap(\.ids).map { names[$0] ?? "" })
    var hintIndex = 0
    panelModel.groups = built.map { id, title, ids in
      MenuBarPanelModel.Group(
        id: id, title: title,
        items: ids.map { id in
          defer { hintIndex += 1 }
          let parts = id.split(separator: "#")
          return MenuBarPanelModel.Item(
            id: id, bundleID: String(parts.first ?? ""), index: Int(parts.last ?? "") ?? 0,
            name: names[id] ?? "", hint: hints[hintIndex])
        })
    }
    if let selection = panelModel.selection,
      !panelModel.flat.contains(where: { $0.id == selection })
    {
      panelModel.selection = nil
    }
  }

  /// 点开面板里的一个图标（showMenu = 右键）：先放出来、等系统画好再按；只有这一下自己放出来的，它的菜单关了、
  /// 指针离开菜单栏再收回去（用户本来就展开着的不替他收）。path：接着按它菜单里的这一项（启动器搜到的，D9）。
  /// 打开的是菜单（不是一扇窗口）、「记下图标菜单里的项」开着时，当场读一遍记下来
  func open(_ item: MenuBarPanelModel.Item, showMenu: Bool, path: [String]? = nil) {
    // 用户在哪块屏上点的（27：菜单要开在这块屏的菜单栏上）：面板开着就是面板那块屏（键盘点开的，鼠标不一定在那儿）
    let pointer =
      panel.panel.flatMap { $0.isVisible ? NSPoint(x: $0.frame.midX, y: $0.frame.midY) : nil }
      ?? NSEvent.mouseLocation
    panel.panel?.hide()
    if isPresenting, sensitive.contains(item.bundleID) {
      return island?.show("演示模式开着，先不打开它", tone: .info, symbol: Self.presentSymbol) ?? ()
    }
    guard
      let pid = NSRunningApplication.runningApplications(withBundleIdentifier: item.bundleID).first?
        .processIdentifier
    else { return }
    Task { [weak self] in
      guard let self else { return }
      // 15–26 临时挪过去以后，它在这个 App 的几个图标里排第几会变
      var item = item
      var revealed = false
      var borrowed = false
      if Self.usesDividers {
        // 上一个临时挪出来的还没挪回去：先挪回去（一次只借一个）
        lentWait?.cancel()
        lentWait = nil
        await returnLent()
        let section = dividers.section(
          of: apps.first { $0.bundleID == item.bundleID }?.frames[safe: item.index])
        let needed: MenuBarSections.State? =
          section == .alwaysHidden
          ? (state == .expandedAll ? nil : .expandedAll)
          : (state == .collapsed && section != .shown ? .expanded : nil)
        if let needed {
          guard move(to: needed) else { return }
          revealed = true
        }
        // 等它真的露在菜单栏上、位置停了再按（对着屏幕外、刘海后面的图标按，弹出来的开在屏幕左下角）；露不出来的照 Ice
        // 临时挪到放得下的地方（lend），菜单关了再挪回去
        if await !shownInBar(item, pid: pid) {
          guard let moved = await lend(item, pid: pid) else {
            if revealed { collapseWhenIdle(after: 1) }
            return
          }
          item = moved
          borrowed = true
          guard await shownInBar(item, pid: pid) else {
            await returnLent()
            if revealed { collapseWhenIdle(after: 1) }
            return sayNoRoom()
          }
        }
      } else if await !drawnItems().contains(where: { $0.pid == pid }) {
        revealing.insert(item.bundleID)
        apply()
        revealed = true
        // 等它真的画出来、位置停了再按（按一个没画出来的图标会把系统菜单栏卡住；刚放回来时邻居还在挪），最多 1 秒；
        // 画出来了却一直在挪的，到点照样按，一直没画出来的不按
        var drawn = false
        var last: [CGRect] = []
        // 系统开关方式要等系统把图标重新放回去：多等一会儿
        for _ in 0..<(usesSystemSwitch ? 40 : 20) {
          try? await Task.sleep(for: .milliseconds(50))
          let frames = await drawnItems().filter { $0.pid == pid }.map(\.frame)
          if MenuBarSections.settled(last, frames) {
            drawn = true
            break
          }
          last = frames
        }
        if !drawn, !last.isEmpty { drawn = true }
        guard drawn, isRunning else {
          revealing.remove(item.bundleID)
          if isRunning {
            apply()
            // 系统开关方式下用户自己在系统设置里关掉的：不是放不下，是关着
            let userOff =
              usesSystemSwitch
              && MenuBarSystemSwitch.read().flatMap(MenuBarSystemSwitch.allowed(in:))?[
                item.bundleID]
                == false
              && !MenuBarSystemSwitch.ledger(defaults).contains(item.bundleID)
            if userOff {
              island?.show(
                "「\(item.name)」在 系统设置 › 菜单栏 里是关着的", tone: .warning, symbol: Self.symbol)
            } else {
              island?.show("它的图标没出来，菜单栏可能放不下了", tone: .warning, symbol: Self.symbol)
            }
          }
          return
        }
      }
      // 27：在用户这块屏的菜单栏上找它那一格，真看得见才开（刘海后面、收进 « 的按下去，弹出来的开在别处）；有几块屏时
      // 真点这一格——辅助功能按下去，菜单开在「活动」的那条菜单栏上，可能是另一块屏（Thaw 记的，2026-12-13 用户视频）
      var spot: CGPoint?
      if !Self.usesDividers {
        let drawn = await drawnItems().map { (pid: $0.pid, frame: $0.frame) }
        guard isRunning else { return }
        guard let strip = MenuBarItems.strip(at: pointer),
          let slot = MenuBarSections.visibleSlot(
            index: item.index, of: pid, in: drawn, strip: strip,
            notches: MenuBarItems.notchesInAXSpace())
        else {
          if revealed {
            revealing.remove(item.bundleID)
            apply()
          }
          island?.show("它的图标没出来，菜单栏可能放不下了", tone: .warning, symbol: Self.symbol)
          return
        }
        if NSScreen.screens.count > 1 { spot = CGPoint(x: slot.midX, y: slot.midY) }
      }
      guard isRunning else { return }
      let pressed: Bool
      if let spot {
        MenuBarItems.click(at: spot, right: showMenu)
        pressed = true
      } else if showMenu {
        pressed = MenuBarItems.press(pid: pid, index: item.index, showMenu: true)
      } else {
        pressed = await pressOrClick(item, pid: pid)
      }
      if borrowed {
        returnLentWhenIdle(collapsing: revealed)
      } else if revealed {
        collapseWhenIdle(after: 1)
      }
      guard pressed else {
        Log.menuBarTidy.error("menubar-tidy: 按不到图标")
        if path != nil { island?.show("按不到「\(item.name)」的图标", tone: .warning, symbol: Self.symbol) }
        return
      }
      guard !showMenu else { return }
      await afterPress(item, pid: pid, path: path)
    }
  }

  /// 15–26：展开了也放不下的那个图标照 Ice 挪到菜单栏上放得下的地方（MenuBarMover：竖线右边、刘海和前台 App 菜单的右边），
  /// 记下挪回去落在谁旁边。挪不成岛上说一声、交回 nil（挪了一半的先挪回去）。交回挪过去以后的它（一个 App 几个图标时，
  /// 排第几跟着变：取离它的窗口最近的那个）
  private func lend(_ item: MenuBarPanelModel.Item, pid: pid_t) async -> MenuBarPanelModel.Item? {
    guard let candidate = MenuBarItems.candidates().first(where: { $0.pid == pid }),
      let frame = await MenuBarItems.scan([candidate]).first?.frames[safe: item.index]
    else {
      sayNoRoom()
      return nil
    }
    let menus = await MenuBarItems.appMenus(
      pid: NSWorkspace.shared.frontmostApplication?.processIdentifier)
    guard isRunning else { return nil }
    let windows = MenuBarMover.statusWindows()
    guard let window = MenuBarSections.statusWindow(of: pid, near: frame, in: windows),
      let spot = MenuBarSections.returnSpot(for: window.id, in: windows),
      let line = dividers.lineMaxX
    else {
      sayNoRoom()
      return nil
    }
    // 落下去以后整个要在刘海、前台 App 菜单的右边（只看菜单栏这一行上的）
    let row = window.frame
    let limit =
      (MenuBarItems.notchesInAXSpace() + menus)
      .filter { $0.minY < row.maxY && $0.maxY > row.minY }
      .map(\.maxX).max() ?? 0
    guard
      let target = MenuBarSections.dropTarget(
        width: window.frame.width, in: windows, rightOf: line, clearOf: limit, excluding: window.id)
    else {
      sayNoRoom()
      return nil
    }
    let borrowed = Lent(
      window: window.id, neighbor: spot.neighbor, side: spot.side, name: item.name)
    guard await MenuBarMover.move(window, to: .leftOf, of: target), isRunning else {
      // 挪了一半（落在别处）的先挪回去
      if let now = MenuBarMover.frame(of: window.id), now != window.frame {
        lent = borrowed
        await returnLent()
      }
      island?.show(
        "挪不动「\(item.name)」的图标", detail: "按住 ⌘ 把它拖到小箭头右边，就能直接点开", tone: .warning,
        symbol: Self.symbol)
      return nil
    }
    lent = borrowed
    let frames = await MenuBarItems.scan([candidate]).first?.frames ?? []
    let moved = MenuBarMover.frame(of: window.id) ?? .zero
    let index =
      frames.indices.min {
        abs(frames[$0].midX - moved.midX) < abs(frames[$1].midX - moved.midX)
      } ?? item.index
    return MenuBarPanelModel.Item(
      id: item.id, bundleID: item.bundleID, index: index, name: item.name, hint: item.hint)
  }

  /// 15–26：那个图标露不出来、也挪不出地方时岛上说一声
  private func sayNoRoom() {
    island?.show(
      "它的图标没出来，菜单栏可能放不下了", detail: "把不常用的拖到双线（‖）左边，给它腾出地方", tone: .warning,
      symbol: Self.symbol)
  }

  /// 把临时挪出来的挪回它原来的邻居旁边；挪不回去（邻居没了、挪不动）岛上说一声。之后重读一遍菜单栏
  private func returnLent() async {
    if let returning { return await returning.value }
    guard let borrowed = lent else { return }
    lent = nil
    let task = Task { await self.moveBack(borrowed) }
    returning = task
    await task.value
    returning = nil
  }

  private func moveBack(_ borrowed: Lent) async {
    let windows = MenuBarMover.statusWindows()
    guard let window = windows.first(where: { $0.id == borrowed.window }) else { return }
    let back: Bool
    if let neighbor = windows.first(where: { $0.id == borrowed.neighbor }) {
      back = await MenuBarMover.move(window, to: borrowed.side, of: neighbor)
    } else {
      back = false
    }
    if !back {
      island?.show(
        "「\(borrowed.name)」没挪回原处", detail: "按住 ⌘ 把它拖回原来的地方", tone: .warning,
        symbol: Self.symbol)
    }
    scan()
  }

  /// 它的菜单关了、指针离开菜单栏、没按着鼠标时挪回去，再照常收起（展开过的）。
  /// ponytail: 挪回去之前 Kitty 退出、插件移除的，它就留在小箭头那边（还看得见），要用户自己 ⌘-拖回去
  private func returnLentWhenIdle(collapsing: Bool) {
    lentWait?.cancel()
    lentWait = Task { [weak self] in
      try? await Task.sleep(for: .seconds(1))
      while !Task.isCancelled {
        guard let self, isRunning else { return }
        if !Self.pointerInMenuBar(), !MenuBarItems.menuIsOpen(), NSEvent.pressedMouseButtons == 0 {
          await returnLent()
          if collapsing { collapseWhenIdle(after: 0) }
          return
        }
        try? await Task.sleep(for: .seconds(1))
      }
    }
  }

  /// 15–26：这个图标此刻露在菜单栏上（MenuBarSections.isShown）、位置连读两次一样，最多等 1 秒。位置现读
  /// （只问这一个 App，主线程外）：展开后各 App 的图标窗口要挪一会儿，scan 记下的是挪之前的
  private func shownInBar(_ item: MenuBarPanelModel.Item, pid: pid_t) async -> Bool {
    guard let candidate = MenuBarItems.candidates().first(where: { $0.pid == pid }) else {
      return false
    }
    var last: [CGRect] = []
    for _ in 0..<20 {
      let frames = await MenuBarItems.scan([candidate]).first?.frames ?? []
      guard isRunning else { return false }
      let current = frames.indices.contains(item.index) ? [frames[item.index]] : []
      if let frame = current.first,
        MenuBarSections.isShown(
          frame, strips: MenuBarItems.strips(), notches: MenuBarItems.notchesInAXSpace()),
        MenuBarSections.settled(last, current)
      {
        return true
      }
      last = current
      try? await Task.sleep(for: .milliseconds(50))
    }
    return false
  }

  /// 左键点开一个图标（照 Thaw）：没记过的先用辅助功能按（不挪指针），看它开没开出新窗口（菜单、弹出框、窗口），没开出来
  /// 再真点一下；记下哪一种（MenuBarSections.learned，存进偏好），下次直接用。按过有用的这次没看到反应也不补点。
  /// 交回送没送到。一点就切换、没有菜单也没有窗口的图标只在第一次（还没记过时）切两下，之后记成「点」
  private func pressOrClick(_ item: MenuBarPanelModel.Item, pid: pid_t) async -> Bool {
    var delivered = false
    for method in MenuBarSections.pressPlan(learned: pressMethods[item.bundleID]) {
      let before = MenuBarItems.windows(of: pid)
      switch method {
      case .press:
        guard MenuBarItems.press(pid: pid, index: item.index, showMenu: false) else { continue }
      case .click:
        guard let frame = MenuBarItems.itemFrame(pid: pid, index: item.index) else { continue }
        let drawn =
          Self.usesDividers
          ? MenuBarItems.statusWindows()
          : await drawnItems().filter { $0.pid == pid }.map(\.frame)
        guard isRunning, let point = MenuBarSections.clickPoint(item: frame, drawn: drawn) else {
          continue
        }
        MenuBarItems.click(at: point)
      }
      delivered = true
      // 菜单一般 0.1–0.3 s 开出来；有的 App 现建菜单慢，多等一点免得按开了又补点一下
      var reacted = false
      for _ in 0..<8 {
        try? await Task.sleep(for: .milliseconds(100))
        if !MenuBarItems.windows(of: pid).subtracting(before).isEmpty {
          reacted = true
          break
        }
      }
      if let learned = MenuBarSections.learned(after: method, reacted: reacted) {
        learn(learned, for: item.bundleID)
        return true
      }
    }
    return delivered
  }

  private func learn(_ method: MenuBarSections.PressMethod, for bundle: String) {
    guard pressMethods[bundle] != method else { return }
    pressMethods[bundle] = method
    defaults.set(pressMethods.mapValues(\.rawValue), forKey: Prefs.menuBarTidyPressMethods)
  }

  /// 按下去之后：等菜单开出来（最多 1 秒），记下来、要按的那一项按下去
  private func afterPress(_ item: MenuBarPanelModel.Item, pid: pid_t, path: [String]?) async {
    let remembers = defaults.bool(forKey: Prefs.menuBarTidyRemembersMenus)
    guard remembers || path != nil else { return }
    var read: MenuBarItems.MenuRead?
    for _ in 0..<10 {
      try? await Task.sleep(for: .milliseconds(100))
      read = await MenuBarItems.readMenu(pid: pid, index: item.index)
      if read != nil { break }
    }
    guard isRunning else { return }
    let excluded = Set(defaults.stringArray(forKey: Prefs.clipboardExcludedBundleIDs) ?? [])
    if let read, remembers, MenuBarSections.remembersMenu(of: item.bundleID, excluded: excluded) {
      remember(read, for: item.id)
    }
    guard let path else { return }
    let name = path.last ?? ""
    switch await MenuBarItems.pressMenuItem(pid: pid, index: item.index, path: path) {
    case .pressed: break
    case .missing:
      await MenuBarItems.closeMenu(pid: pid, index: item.index)
      forget(path, for: item.id)
      island?.show("菜单里没有「\(name)」了", detail: "已经从搜索里拿掉", tone: .warning, symbol: Self.symbol)
    case .disabled:
      island?.show("「\(name)」此刻用不了", detail: "它在菜单里是灰的", tone: .warning, symbol: Self.symbol)
    case .refused:
      island?.show("「\(item.name)」没接这一下", tone: .warning, symbol: Self.symbol)
    case .notOpen:
      island?.show("「\(item.name)」打开的不是菜单", tone: .warning, symbol: Self.symbol)
    }
  }

  /// 读到一次菜单：只新记两次打开都一样的项（MenuBarSections.rememberedMenu），这一次的留着下次比
  private func remember(_ read: MenuBarItems.MenuRead, for key: String) {
    let next = MenuBarSections.rememberedMenu(
      existing: menus[key], previous: menuSeen[key], read: read.paths, finished: read.finished)
    let cleaned = MenuBarSections.cleanMenu(read.paths)
    if !cleaned.isEmpty { menuSeen[key] = cleaned }
    guard menus[key] != next else { return }
    menus[key] = next
    defaults.set(MenuBarSections.encodeMenus(menus), forKey: Prefs.menuBarTidyMenus)
  }

  private func forget(_ path: [String], for key: String) {
    guard var paths = menus[key] else { return }
    paths.removeAll { $0 == path }
    menus[key] = paths.isEmpty ? nil : paths
    defaults.set(MenuBarSections.encodeMenus(menus), forKey: Prefs.menuBarTidyMenus)
  }

  /// 启动器、面板（D9）：菜单栏图标和记下来的菜单项里对上 query 的
  func searchRows(_ query: String, limit: Int = MenuBarSearch.limit) -> [LauncherItem] {
    guard isRunning else { return [] }
    // 行（含拼音）只在图标、记下的菜单变了时重建：每打一个字都重算几百条的拼音太慢
    let stamp =
      apps.map { "\($0.bundleID)#\($0.count)" } + ["\(isPresenting)"] + sensitive.sorted()
    if searchCache?.apps != stamp || searchCache?.menus != menus {
      let (icons, names, paths) = searchable()
      let rows =
        MenuBarSearch.iconRows(icons, paths: paths)
        + MenuBarSearch.menuRows(menus, names: names, paths: paths)
      searchCache = (stamp, menus, rows)
    }
    return MenuBarSearch.matched(searchCache?.rows ?? [], query: query, limit: limit)
  }

  /// 正在重新打开菜单栏上的 App（图标间距，设置 › 高级…；放在这里不放在页面上：换一页再回来不复位、不会叠着开第二轮）
  private(set) var isRelaunching = false

  /// 重新打开确认过的那几个 App（MenuBarSpacing.relaunch），完了岛上说结果
  func relaunch(_ apps: [NSRunningApplication]) {
    guard !isRelaunching, !apps.isEmpty else { return }
    isRelaunching = true
    Task {
      let skipped = await MenuBarSpacing.relaunch(apps)
      isRelaunching = false
      if skipped.isEmpty {
        island?.show("重新打开好了", tone: .success, symbol: Self.symbol)
      } else {
        island?.show(
          "这几个没有重新打开", detail: "\(ListFormatter.localizedString(byJoining: skipped))",
          tone: .warning, symbol: Self.symbol)
      }
    }
  }

  /// 空闲回收（AppDelegate.reclaimIdleMemory）：丢掉搜索的行，下次搜时重建
  func dropSearchCache() { searchCache = nil }

  /// 搜得到的图标（bundle id#第几个 → 名字，在跑的、有图标的 App，同设置页）和 App 的路径
  private func searchable() -> (
    icons: [(key: String, name: String)], names: [String: String], paths: [String: String]
  ) {
    var icons: [(key: String, name: String)] = []
    var names: [String: String] = [:]
    var paths: [String: String] = [:]
    for app in apps
    where app.bundleID != ownBundle && !(isPresenting && sensitive.contains(app.bundleID)) {
      let name = MenuBarTidyTab.displayName(app)
      paths[app.bundleID] = NSRunningApplication(processIdentifier: app.pid)?.bundleURL?.path
      for index in 0..<app.count {
        let key = MenuBarSections.iconKey(app.bundleID, index)
        let shown = app.count > 1 ? "\(name) \(index + 1)" : name
        icons.append((key, shown))
        names[key] = name
      }
    }
    return (icons, names, paths)
  }

  /// 启动器那一行的 ↩（MenuBarSearch.target）：打开那个图标的菜单，要按的项按下去
  func open(target: String) {
    guard let (key, path) = MenuBarSearch.target(target),
      let (bundle, index) = MenuBarSections.iconKey(key),
      let app = apps.first(where: { $0.bundleID == bundle })
    else { return NSSound.beep() }
    // 收不起来时（block）图标本来就都露着，照样按
    open(
      MenuBarPanelModel.Item(
        id: key, bundleID: bundle, index: index, name: MenuBarTidyTab.displayName(app), hint: nil),
      showMenu: false, path: path)
  }

  /// 刘海岛那一张上的一排（D8）：同面板里列的那些，点了打开它真的菜单
  func islandIcons() -> [Island.MenuBarIcon] {
    guard isRunning, block == nil else { return [] }
    fillPanel()
    return panelModel.flat.map { item in
      Island.MenuBarIcon(
        id: item.id, name: item.name, bundleID: item.bundleID
      ) { [weak self] in self?.open(item, showMenu: false) }
    }
  }

  // MARK: - 条件、配置档、演示模式（第 5 批）

  static let presentSymbol = "rectangle.on.rectangle.slash"

  /// 条件或配置档里用到了专注模式（SystemFocus 要跑起来才知道开没开）
  nonisolated static func usesFocus(_ defaults: UserDefaults) -> Bool {
    let conditions = MenuBarSections.decodeConditions(
      defaults.string(forKey: Prefs.menuBarTidyConditions) ?? "")
    let profiles = MenuBarSections.decodeProfiles(
      defaults.string(forKey: Prefs.menuBarTidyProfiles) ?? "")
    return (Array(conditions.values.joined()) + profiles.compactMap(\.trigger)).contains {
      if case .focus = $0 { true } else { false }
    }
  }

  /// 读偏好里的条件、配置档、敏感 App（启动、偏好变了时）
  private func loadRules() {
    conditions = MenuBarSections.decodeConditions(
      defaults.string(forKey: Prefs.menuBarTidyConditions) ?? "")
    sensitive = Set(defaults.stringArray(forKey: Prefs.menuBarTidySensitive) ?? [])
    guard !Self.usesDividers else { return }
    profiles = MenuBarSections.decodeProfiles(
      defaults.string(forKey: Prefs.menuBarTidyProfiles) ?? "")
    if !profiles.contains(where: { $0.name.isEmpty }) {
      profiles.insert(.init(name: "", sections: sections, trigger: nil), at: 0)
    }
    let active = defaults.string(forKey: Prefs.menuBarTidyProfile) ?? ""
    profile = profiles.contains { $0.name == active } ? active : ""
  }

  /// 每秒一次：读此刻的情况，算该露哪些、该用哪套配置档、演示模式开没开；变了才重开白名单
  private func evaluate() {
    guard isRunning else { return }
    let before = briefly.count
    briefly = briefly.filter { $0.value > .now }
    var changed = briefly.count != before
    let triggers = profiles.compactMap(\.trigger)
    let all = Array(conditions.values.joined()) + triggers
    let current: MenuBarSections.Signals?
    if all.isEmpty {
      // 条件全删掉了：网络监听也停
      signals.stop()
      current = nil
    } else {
      current = signals.read(
        needsNetwork: all.contains(.offline), needsMeeting: all.contains(.meeting))
    }
    if setPresenting(presenting || isAutoPresenting(), announce: false) { changed = true }
    // 配置档：自动挑的那套变了才换（手动换过的不被每秒拉回去；lastAutoProfile 只在条件改了时清，见 setTrigger、loadRules）
    if let current, profiles.count > 1 {
      let target = MenuBarSections.autoProfile(profiles, signals: current)
      if target != lastAutoProfile {
        let first = lastAutoProfile == nil
        lastAutoProfile = target
        if target != profile, !(first && target.isEmpty) { switchProfile(to: target) }
      }
    }
    let met = current.map { MenuBarSections.conditionsMet(conditions, signals: $0) } ?? []
    if Self.usesDividers {
      holdForConditions(met)
    } else if met != conditional {
      conditional = met
      changed = true
    }
    if changed { apply() }
  }

  /// 15–26：条件新满足的 App 在收起那段里就整段展开（在始终隐藏段的全部展开），满足过的都不满足了收回——只收自己展开的，
  /// 用户中间收起过就不管；被演示模式挡住的静静跳过（评审：不然每秒弹一次岛）
  private func holdForConditions(_ met: Set<String>) {
    let fresh = met.subtracting(lastMet)
    lastMet = met
    if !fresh.isEmpty, state == .collapsed, block == nil {
      let sections = fresh.flatMap { bundle in
        apps.first { $0.bundleID == bundle }?.frames.compactMap { dividers.section(of: $0) } ?? []
      }
      let target: MenuBarSections.State? =
        sections.contains(.alwaysHidden)
        ? .expandedAll : sections.contains(.hidden) ? .expanded : nil
      if let target, move(to: target, announce: false) {
        rehide?.cancel()
        conditionHeld = true
      }
    } else if met.isEmpty, conditionHeld {
      conditionHeld = false
      collapseWhenIdle(after: 0)
    }
  }

  /// 刚打开的 App 先露几秒（Prefs.menuBarTidyShowNewApps）：27 临时放行它，15–26 它的图标在收起那段时整段展开一下。
  /// known：27 上已经在名单里、此刻收着的；没在名单里的等 noticeLaunch 读到它有图标（found）再来。插件刚开的半分钟里
  /// （登录时一堆 App 一起起来）不做
  private func revealBriefly(_ bundle: String, known: Bool, found: [MenuBarItems.App] = []) {
    guard isRunning, block == nil, defaults.bool(forKey: Prefs.menuBarTidyShowNewApps),
      Date.now.timeIntervalSince(startedAt) > 30, state == .collapsed,
      !(isPresenting && sensitive.contains(bundle))
    else { return }
    if Self.usesDividers {
      guard !known else { return }
      let sections = found.flatMap(\.frames).compactMap { dividers.section(of: $0) }
      let target: MenuBarSections.State? =
        sections.contains(.alwaysHidden)
        ? .expandedAll : sections.contains(.hidden) ? .expanded : nil
      guard let target, move(to: target, announce: false) else { return }
      collapseWhenIdle(after: 8)
    } else {
      guard sections[bundle] != nil, MenuBarSections.section(of: bundle, in: sections) != .shown
      else { return }
      // 图标要等它建好：多给一秒
      briefly[bundle] = .now.addingTimeInterval(9)
      apply()
    }
  }

  /// 演示模式换了：返回变没变
  @discardableResult private func setPresenting(_ next: Bool, announce: Bool) -> Bool {
    guard next != isPresenting else { return false }
    isPresenting = next
    if next, Self.usesDividers, state != .collapsed, exposesSensitive(state) {
      move(to: .collapsed)
    }
    // 面板开着：照新的样子再填一次（不收起：截图要能截到本 App 开着的浮层）
    if let open = panel.panel, open.isVisible {
      fillPanel()
      open.setContentHeight(panelHeight())
    }
    if announce {
      island?.show(
        next ? "演示模式开着" : "演示模式关了",
        detail: next ? "要藏的 App 连面板里都不出" : nil, tone: .info, symbol: Self.presentSymbol)
    }
    return true
  }

  /// 快捷键、小箭头菜单「演示模式」。截图、录屏、投屏自动开着时手动关不掉：说一声什么时候自己关
  func togglePresenting() {
    guard isRunning else { return }
    if isPresenting, !presenting, isAutoPresenting() {
      return island?.show(
        "演示模式自动开着", detail: "截图、录屏或投屏结束后自己关", tone: .info, symbol: Self.presentSymbol) ?? ()
    }
    presenting.toggle()
    if setPresenting(presenting || isAutoPresenting(), announce: true) { apply() }
    if presenting, sensitive.isEmpty {
      island?.show(
        "还没挑要藏的 App", detail: "在 设置 › 菜单栏收纳 每个 App 的 ⋯ 里勾「演示时藏起来」", tone: .info,
        symbol: Self.presentSymbol)
    }
  }

  private func isAutoPresenting() -> Bool {
    defaults.bool(forKey: Prefs.menuBarTidyPresentAuto)
      && (capturing > 0 || isRecordingScreen() || MenuBarSignals.isMirroring())
  }

  /// 15–26：露到 state 时有没有敏感 App 跟着露出来
  private func exposesSensitive(_ state: MenuBarSections.State) -> Bool {
    let exposed: Set<MenuBarSections.Section> =
      state == .expandedAll ? [.hidden, .alwaysHidden] : state == .expanded ? [.hidden] : []
    return apps.contains { app in
      sensitive.contains(app.bundleID)
        && app.frames.contains { dividers.section(of: $0).map(exposed.contains) == true }
    }
  }

  /// Kitty 截图 / 录屏框选开始前（AppDelegate.beginCapture）：开着「截图、录屏时自动打开」、有要藏的 App 时先藏好再冻结屏幕，
  /// 最多等 0.3 s（27 的白名单约 0.05 s 生效）。返回 true 时出完图要调 captureEnded（两次截图会叠着，按次数记）
  @discardableResult func prepareForCapture() async -> Bool {
    guard isRunning, !sensitive.isEmpty, defaults.bool(forKey: Prefs.menuBarTidyPresentAuto)
    else { return false }
    capturing += 1
    let collapses = Self.usesDividers && state != .collapsed && exposesSensitive(state)
    guard setPresenting(true, announce: false) else { return true }
    apply()
    if Self.usesDividers {
      // 真的收起了才等它收好
      if collapses { try? await Task.sleep(for: .milliseconds(250)) }
      return true
    }
    let pids = Set(
      sensitive.flatMap { NSRunningApplication.runningApplications(withBundleIdentifier: $0) }
        .map(\.processIdentifier))
    for _ in 0..<6 {
      if await !drawnItems().contains(where: { pids.contains($0.pid) }) { break }
      try? await Task.sleep(for: .milliseconds(50))
    }
    return true
  }

  /// 截图 / 录屏框选完了（出图之后；开始录了的话录着时照样开着）
  func captureEnded() {
    guard capturing > 0 else { return }
    capturing -= 1
    evaluate()
  }

  /// 设置页：一个 App 的一条条件开 / 关（电量那一条只留一档）
  func setCondition(_ condition: MenuBarSections.Condition, on: Bool, for bundle: String) {
    var list = conditions[bundle] ?? []
    if case .batteryBelow = condition {
      list.removeAll { if case .batteryBelow = $0 { true } else { false } }
    } else {
      list.removeAll { $0 == condition }
    }
    if on { list.append(condition) }
    conditions[bundle] = list.isEmpty ? nil : list
    defaults.set(MenuBarSections.encodeConditions(conditions), forKey: Prefs.menuBarTidyConditions)
  }

  /// 设置页：演示时藏不藏这个 App
  func setSensitive(_ on: Bool, for bundle: String) {
    if on { sensitive.insert(bundle) } else { sensitive.remove(bundle) }
    defaults.set(sensitive.sorted(), forKey: Prefs.menuBarTidySensitive)
  }

  /// 换到某一套配置档（名字空的是默认）：先把现在的名单存回这一套，再换上那一套的
  func switchProfile(to name: String, announce: Bool = true) {
    guard isRunning, !Self.usesDividers, name != profile,
      let index = profiles.firstIndex(where: { $0.name == name })
    else { return }
    if let current = profiles.firstIndex(where: { $0.name == profile }) {
      profiles[current].sections = sections
    }
    profile = name
    sections = profiles[index].sections
    // 三个键一起写：写到一半 prefsChanged 不能从偏好里读回旧的（评审：不然会把默认那套的名单写坏）
    let outer = isApplyingPrefs
    isApplyingPrefs = true
    defaults.set(MenuBarSections.encode(sections), forKey: Prefs.menuBarTidySections)
    defaults.set(MenuBarSections.encodeProfiles(profiles), forKey: Prefs.menuBarTidyProfiles)
    defaults.set(name, forKey: Prefs.menuBarTidyProfile)
    isApplyingPrefs = outer
    lastPrefs = prefsSnapshot()
    apply()
    guard announce else { return }
    island?.show(
      name.isEmpty ? "换回默认的配置档" : "换到配置档「\(name)」", tone: .info, symbol: Self.symbol)
  }

  /// 快捷键「切换菜单栏配置档」：按顺序换到下一套
  func cycleProfile() {
    if Self.usesDividers {
      return island?.show(
        "这台系统上没有配置档", detail: "图标归哪段看它在哪条线左边，换名单换不动", tone: .info,
        symbol: Self.symbol) ?? ()
    }
    guard profiles.count > 1 else {
      return island?.show(
        "还没有别的配置档", detail: "在 设置 › 菜单栏收纳 里新建", tone: .info, symbol: Self.symbol) ?? ()
    }
    let index = profiles.firstIndex { $0.name == profile } ?? 0
    switchProfile(to: profiles[(index + 1) % profiles.count].name)
  }

  /// 设置页：新建一套（照现在的名单）、删一套、改它的自动切换条件
  func addProfile(_ name: String) {
    guard let name = MenuBarSections.groupName(name), !profiles.contains(where: { $0.name == name })
    else { return }
    if !profiles.contains(where: { $0.name.isEmpty }) {
      profiles.insert(.init(name: "", sections: sections, trigger: nil), at: 0)
    }
    if let current = profiles.firstIndex(where: { $0.name == profile }) {
      profiles[current].sections = sections
    }
    profiles.append(.init(name: name, sections: sections, trigger: nil))
    saveProfiles()
  }

  func removeProfile(_ name: String) {
    guard !name.isEmpty else { return }
    if profile == name { switchProfile(to: "") }
    profiles.removeAll { $0.name == name }
    saveProfiles()
  }

  func setTrigger(_ trigger: MenuBarSections.Condition?, for name: String) {
    guard let index = profiles.firstIndex(where: { $0.name == name }), !name.isEmpty else { return }
    profiles[index].trigger = trigger
    lastAutoProfile = nil
    saveProfiles()
  }

  private func saveProfiles() {
    defaults.set(MenuBarSections.encodeProfiles(profiles), forKey: Prefs.menuBarTidyProfiles)
  }

  /// 小箭头菜单「一键还原…」：先问一句（和设置页同一段说明）
  private func confirmRestore() {
    let alert = NSAlert()
    alert.messageText = String(localized: "把菜单栏收纳改过的全部还原？")
    alert.informativeText = String(localized: Self.restoreExplanation)
    alert.addButton(withTitle: String(localized: "还原"))
    alert.addButton(withTitle: String(localized: "取消"))
    alert.buttons.first?.hasDestructiveAction = true
    NSApp.activate()
    guard alert.runModal() == .alertFirstButtonReturn else { return }
    restoreEverything()
  }

  /// 一键还原会做什么（设置页的确认框、小箭头菜单的弹框同一段）
  static let restoreExplanation: LocalizedStringResource =
    "所有图标都露出来、改回常显（先换回默认的配置档）；系统开关方式下 Kitty 关掉的 App 打开回来、换回白名单；图标间距改回系统默认；关掉演示模式。分组、配置档里存的名单、记下的菜单项都留着。"

  // MARK: - 小箭头

  static let symbol = "menubar.arrow.up.rectangle"

  /// 按偏好画上 / 拿掉小箭头，换方向：平时画在 Kitty 图标上（StatusItem 只在变了时重画）；Kitty 的图标藏着时退回单独一项
  private func applyChevron() {
    guard !isApplyingChevron else { return }
    isApplyingChevron = true
    defer { isApplyingChevron = false }
    let wants = isRunning && defaults.bool(forKey: Prefs.menuBarTidyChevron)
    let collapsed = state == .collapsed && block == nil
    let onKitty = wants && defaults.bool(forKey: Prefs.statusItemVisible)
    setArrow(onKitty ? StatusItem.Arrow(collapsed: collapsed) : nil)
    guard wants, !onKitty else {
      if let chevron { NSStatusBar.system.removeStatusItem(chevron) }
      chevron = nil
      return
    }
    if chevron == nil {
      let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
      chevron = item
      item.autosaveName = "kitty.menuBarTidy.chevron"
      item.button?.target = self
      item.button?.action = #selector(chevronClicked)
      item.button?.sendAction(on: [.leftMouseUp, .rightMouseUp])
      item.button?.setAccessibilityCustomActions([
        NSAccessibilityCustomAction(name: String(localized: "显示菜单")) { [weak self] in
          self?.showArrowMenu()
          return true
        }
      ])
    }
    guard let button = chevron?.button else { return }
    let image = NSImage(
      systemSymbolName: collapsed ? "chevron.left" : "chevron.right",
      accessibilityDescription: collapsed
        ? String(localized: "显示收起的图标") : String(localized: "收起菜单栏图标"))?
      .withSymbolConfiguration(NSImage.SymbolConfiguration(pointSize: 12, weight: .semibold))
    image?.isTemplate = true
    button.image = image
    button.toolTip =
      collapsed
      ? String(localized: "显示收起的图标（⌥ 点：连始终隐藏的一起）") : String(localized: "收起菜单栏图标")
  }

  /// 单独的小箭头被点了：右键、⌃点是它的菜单，别的同点 Kitty 图标上的小箭头
  @objc private func chevronClicked() {
    let event = NSApp.currentEvent
    if StatusItem.showsMenu(
      type: event?.type, flags: event?.modifierFlags ?? [],
      pressedButtons: NSEvent.pressedMouseButtons, held: NSEvent.modifierFlags)
    {
      return showArrowMenu()
    }
    arrowClicked(option: (event?.modifierFlags ?? NSEvent.modifierFlags).contains(.option))
  }

  /// 点了 Kitty 图标上的小箭头（右键、⌃点由 StatusItem 交给 showArrowMenu）
  func arrowClicked(option: Bool) {
    guard isRunning else { return }
    if !option, clickShowsPanel() {
      if CACurrentMediaTime() - panelClosedAt < 0.4 { return }
      return togglePanel(below: chevronFrame())
    }
    toggle(all: option)
  }

  /// 点小箭头开面板还是在菜单栏上露出来（设置「点小箭头」）：自动 = 小箭头在有刘海的屏上时用面板
  private func clickShowsPanel() -> Bool {
    switch MenuBarSections.Click(rawValue: defaults.string(forKey: Prefs.menuBarTidyClick) ?? "")
      ?? .auto
    {
    case .bar: false
    case .panel: true
    case .auto:
      (chevronFrame().flatMap { frame in NSScreen.screens.first { $0.frame.intersects(frame) } }
        ?? NSScreen.main).map { Island.notchRect(of: $0) != nil } ?? false
    }
  }

  /// 小箭头在屏幕上的位置：单独的那一项露着就是它，不然是 Kitty 图标上的那一块
  private func chevronFrame() -> NSRect? {
    if let chevron, chevron.isVisible, let frame = chevron.button?.window?.frame { return frame }
    return arrowFrame()
  }

  /// 小箭头的右键菜单（从小箭头下面弹）
  func showArrowMenu() {
    guard isRunning else { return }
    let menu = NSMenu()
    menu.autoenablesItems = false
    func add(_ title: String, enabled: Bool = true, _ run: @escaping () -> Void) {
      let item = NSMenuItem(
        title: title, action: #selector(ClosureMenuTarget.fire), keyEquivalent: "")
      let target = ClosureMenuTarget(run)
      item.target = target
      item.representedObject = target
      item.isEnabled = enabled
      menu.addItem(item)
    }
    add(
      String(
        localized: "menuBarTidy.menu.collapse", defaultValue: "收起", comment: "小箭头右键菜单的一项：把图标收起来"),
      enabled: state != .collapsed
    ) { [weak self] in self?.collapse() }
    add(String(localized: "显示收起的图标"), enabled: state != .expanded) { [weak self] in self?.expand() }
    add(String(localized: "打开面板")) { [weak self] in
      guard let self else { return }
      togglePanel(below: chevronFrame())
    }
    add(
      String(
        localized: "menuBarTidy.menu.showAll", defaultValue: "全部显示",
        comment: "小箭头右键菜单的一项：连始终隐藏的一起露出来"),
      enabled: state != .expandedAll
    ) { [weak self] in
      self?.expand(all: true)
    }
    menu.addItem(.separator())
    add(String(localized: "演示模式")) { [weak self] in self?.togglePresenting() }
    menu.items.last?.state = isPresenting ? .on : .off
    if profiles.count > 1 {
      let submenu = NSMenu()
      for entry in profiles {
        let title = entry.name.isEmpty ? String(localized: "默认") : entry.name
        let item = NSMenuItem(
          title: title, action: #selector(ClosureMenuTarget.fire), keyEquivalent: "")
        let target = ClosureMenuTarget { [weak self] in self?.switchProfile(to: entry.name) }
        item.target = target
        item.representedObject = target
        item.state = entry.name == profile ? .on : .off
        submenu.addItem(item)
      }
      let holder = NSMenuItem(title: String(localized: "配置档"), action: nil, keyEquivalent: "")
      holder.submenu = submenu
      menu.addItem(holder)
    }
    menu.addItem(.separator())
    add(String(localized: "一键还原…")) { [weak self] in self?.confirmRestore() }
    add(String(localized: "菜单栏收纳设置…")) { [weak self] in self?.openSettings() }
    if let button = chevron?.button {
      let below = button.isFlipped ? button.bounds.maxY + 5 : button.bounds.minY - 5
      menu.popUp(positioning: nil, at: NSPoint(x: 0, y: below), in: button)
    } else {
      popArrowMenu(menu)
    }
  }
}

/// 菜单项点了跑一个闭包（菜单项的 representedObject 拿着它）
private final class ClosureMenuTarget: NSObject {
  private let run: () -> Void
  init(_ run: @escaping () -> Void) { self.run = run }
  @objc func fire() { run() }
}
