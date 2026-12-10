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

import AppKit
import os

@MainActor @Observable final class MenuBarTidy {
  /// 为什么现在收不起来
  enum Block: Equatable {
    case unavailable, outsideApplications, rival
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
  @ObservationIgnored private var chevron: NSStatusItem?
  @ObservationIgnored private var rehide: Task<Void, Never>?
  @ObservationIgnored private var watch: Task<Void, Never>?
  @ObservationIgnored private var scanTask: Task<Void, Never>?
  @ObservationIgnored private var observers: [(NotificationCenter, NSObjectProtocol)] = []
  /// 在跑的 App 的列表（KVO）：只住在菜单栏里的 App（LSUIElement）系统不发「启动 / 退出」的通知，菜单栏 App 大多是这种（评审 1）
  @ObservationIgnored private var runningObservation: NSKeyValueObservation?
  /// 上一次看时麦克风 / 摄像头在不在用（开始用的那一下才展开）；不管开没开白名单每秒都看，免得拿着过时的值
  @ObservationIgnored private var captureWasOn = false
  /// 偏好里和这个插件有关的那几样上一次的样子（别的偏好变了不动）
  @ObservationIgnored private var lastPrefs: [String] = []
  /// 这次运行里问过「收不收」的 App（不反复问）
  @ObservationIgnored private var asked: Set<String> = []
  @ObservationIgnored private var isApplyingPrefs = false
  @ObservationIgnored private var isApplyingChevron = false
  @ObservationIgnored private(set) var isRunning = false

  /// 15–26 用两条分隔线（MenuBarDividers），27 起用白名单（MenuBarAllowList：27 上撑宽的分隔线会被系统踢出菜单栏）
  nonisolated static var usesDividers: Bool {
    if #available(macOS 27, *) { return false }
    return true
  }

  /// 这台系统上能用：15–26 的分隔线一直能用；27 起看私有框架还在不在
  nonisolated static var isAvailable: Bool { usesDividers || MenuBarAllowList.isAvailable }

  /// 15–26 的两条分隔线（27 上不建）
  @ObservationIgnored private let dividers = MenuBarDividers()
  /// 截到过的真图标（面板里画，第 3 批）
  @ObservationIgnored let icons = MenuBarIcons()
  /// 收起图标的面板（用时建、收起后放掉）
  @ObservationIgnored private lazy var panel = TransientPanel { [unowned self] in makePanel() }
  @ObservationIgnored private let panelModel = MenuBarPanelModel()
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
    forgetMenusIfOff()
    lastPrefs = prefsSnapshot()
    captureWasOn = captureInUse() != nil
    // 列表在主线程的事件循环里变（NSWorkspace 文档），回调里只取值、投回主线程
    runningObservation = NSWorkspace.shared.observe(\.runningApplications, options: [.new]) {
      @Sendable [weak self] _, change in
      let launched = (change.newValue ?? []).compactMap(Self.candidate(of:))
      Task { @MainActor in
        self?.apply()
        for app in launched { self?.noticeLaunch(of: app) }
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
    // 小箭头先建、分隔线后建：新建的状态栏项排在最左，线在小箭头左边（15–26）
    applyChevron()
    if Self.usesDividers {
      // 收着时撑开的那条线占着菜单栏左边一大片空白：点它只在开了「点菜单栏空白处展开、收起」时算（展开着时它是一条细线，照常点）
      dividers.clicked = { [weak self] in
        guard let self else { return }
        if state == .collapsed, !defaults.bool(forKey: Prefs.menuBarTidyClickEmpty) { return }
        toggle()
      }
      dividers.install()
    }
    reveal.onExpand = { [weak self] in
      guard let self, isRunning, block == nil, state == .collapsed else { return }
      move(to: .expanded)
    }
    reveal.onCollapse = { [weak self] in
      guard let self, isRunning, state != .collapsed else { return }
      move(to: .collapsed)
    }
    reveal.onToggle = { [weak self] in
      guard let self, isRunning, block == nil else { return }
      move(to: state == .collapsed ? .expanded : .collapsed)
    }
    reveal.onSystemZone = { [weak self] inside in self?.systemZone(inside) }
    reveal.isCollapsed = { [weak self] in self?.state == .collapsed }
    configureReveal()
    apply()
    scan()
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
    generation += 1  // 还在开的那几份回话时一律当过时的撤掉
    release()
    wanted = .none
    needsRetry = false
    if let chevron { NSStatusBar.system.removeStatusItem(chevron) }
    chevron = nil
    dividers.remove()
    panel.panel?.hide()
    icons.clear()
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
    guard explainBlock() else { return }
    move(to: all ? .expandedAll : .expanded)
  }

  func collapse() {
    guard block == nil else { return }
    move(to: .collapsed)
  }

  private func move(to next: MenuBarSections.State) {
    // 从面板点开、临时放出来的：换了状态就不再单独放（不然收着时它一直露着）
    revealing = []
    state = next
    apply()
    applyChevron()
    if state == .collapsed {
      rehide?.cancel()
    } else {
      let seconds = defaults.integer(forKey: Prefs.menuBarTidyRehide)
      if seconds > 0 { collapseWhenIdle(after: seconds) } else { rehide?.cancel() }
      captureSoon()
    }
  }

  /// 露出来之后等系统画好（约 0.4 s）顺手截一条菜单栏，面板里画真图标（D7）
  private func captureSoon() {
    Task { [weak self] in
      try? await Task.sleep(for: .milliseconds(400))
      guard let self, isRunning, state != .collapsed || !revealing.isEmpty else { return }
      // 15–26 的位置是扫的那一刻的（收着时扫的那些在屏幕外）：展开后重读一遍再裁
      if Self.usesDividers {
        let found = await MenuBarItems.scan(MenuBarItems.candidates())
        guard isRunning, state != .collapsed else { return }
        apps = found
      }
      await icons.capture(await drawnIcons())
    }
  }

  /// 菜单栏上此刻画着的第三方图标（主人换成 bundle id）：27 读系统菜单栏进程，15–26 读各 App 自己的位置（scan 记下的）
  private func drawnIcons() async -> [(bundle: String, frame: CGRect)] {
    if Self.usesDividers {
      return apps.flatMap { app in app.frames.map { (app.bundleID, $0) } }
        .filter { $0.1.minX >= 0 }
    }
    return await drawnItems().filter { !$0.system }.compactMap { item in
      NSRunningApplication(processIdentifier: item.pid)?.bundleIdentifier.map { ($0, item.frame) }
    }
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
        "把 Kitty Tools 挪进「应用程序」文件夹才能收起", detail: "放在别处时系统会把它自己的图标也一起藏掉",
        tone: .warning, symbol: Self.symbol)
    case .rival:
      island?.show(
        "另一个收纳菜单栏图标的 App 正在运行", detail: "两个一起用会互相顶掉，先不收起", tone: .warning,
        symbol: Self.symbol)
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
    var plan =
      block == nil && !suspended
      ? MenuBarSections.plan(
        running: running, sections: sections, state: state, own: ownBundle, revealing: revealing)
      : .none
    // 要藏东西了、指针却已经停在系统图标那一段上（停在时钟上时用滚动 / 快捷键收起、插件刚开）：先放开，离开了再收（D5）
    if plan.holds, reveal.inSystemZone, defaults.bool(forKey: Prefs.menuBarTidySystemRelease) {
      suspended = true
      plan = .none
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
      Log.menuBar.error("menubar-tidy: 开不了白名单")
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
      Log.menuBar.error("menubar-tidy: 白名单没开成")
      return
    }
    if let assertion { MenuBarAllowList.invalidate(assertion) }
    assertion = next
    agentPID = Self.agentPID()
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
    if !Self.usesDividers, !MenuBarSections.isInApplications(Bundle.main.bundlePath) {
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
    if needsRetry, tick % 10 == 0 { apply() }
    if assertion != nil, tick % 30 == 0, Self.agentPID() != agentPID { apply(force: true) }
    // 15–26 的分隔线不藏系统的麦克风提示：不用看
    guard !Self.usesDividers, defaults.bool(forKey: Prefs.menuBarTidyCaptureExpands) else { return }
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
    if let pid = CaptureActivity.microphoneUsers().first {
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

  /// 「全部常显」：名单里每个 App 都放回常显（收不回来时的一键修复）
  func showEverything() {
    save(sections.mapValues { _ in .shown })
    move(to: .collapsed)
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
    configureReveal()
    applyChevron()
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
    ]
  }

  /// 按开关挂上 / 拿掉展开方式的监听；系统图标那一段只在 27 的白名单方式下看（15–26 的分隔线不藏系统图标）
  private func configureReveal() {
    reveal.configure(
      hover: defaults.bool(forKey: Prefs.menuBarTidyHover),
      click: defaults.bool(forKey: Prefs.menuBarTidyClickEmpty),
      scroll: defaults.bool(forKey: Prefs.menuBarTidyScroll),
      systemZone: !Self.usesDividers && defaults.bool(forKey: Prefs.menuBarTidySystemRelease))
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
      place(found, firstScan: sections.isEmpty)
      // 面板开着：照新读到的再填一次
      if let open = panel.panel, open.isVisible {
        fillPanel()
        open.setContentHeight(panelHeight())
      }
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
      place(found, firstScan: sections.isEmpty)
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
      panel.panel?.setContentHeight(panelHeight(), animated: true)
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
    for app in apps {
      let sectionsOfIcons: [MenuBarSections.Section?] =
        Self.usesDividers
        ? app.frames.map { dividers.section(of: $0) }
        : Array(
          repeating: MenuBarSections.section(of: app.bundleID, in: sections), count: app.count)
      for (index, section) in sectionsOfIcons.enumerated() {
        let id = MenuBarIcons.key(app.bundleID, index)
        names[id] = MenuBarTidyTab.displayName(app)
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
    panelModel.images = icons.images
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
    panel.panel?.hide()
    guard
      let pid = NSRunningApplication.runningApplications(withBundleIdentifier: item.bundleID).first?
        .processIdentifier
    else { return }
    Task { [weak self] in
      guard let self else { return }
      var revealed = false
      if Self.usesDividers {
        let section = dividers.section(
          of: apps.first { $0.bundleID == item.bundleID }?.frames[safe: item.index])
        let needed: MenuBarSections.State? =
          section == .alwaysHidden
          ? (state == .expandedAll ? nil : .expandedAll)
          : (state == .collapsed && section != .shown ? .expanded : nil)
        if let needed {
          move(to: needed)
          revealed = true
          try? await Task.sleep(for: .milliseconds(250))
        }
      } else if await !drawnItems().contains(where: { $0.pid == pid }) {
        revealing.insert(item.bundleID)
        apply()
        revealed = true
        // 等它真的画出来再按（按一个没画出来的图标会把系统菜单栏卡住），最多 1 秒；等不到就不按
        var drawn = false
        for _ in 0..<20 {
          try? await Task.sleep(for: .milliseconds(50))
          if await drawnItems().contains(where: { $0.pid == pid }) {
            drawn = true
            break
          }
        }
        guard drawn, isRunning else {
          revealing.remove(item.bundleID)
          if isRunning {
            apply()
            island?.show("它的图标没出来，菜单栏可能放不下了", tone: .warning, symbol: Self.symbol)
          }
          return
        }
      }
      guard isRunning else { return }
      // 还没截到过它：按下去之前截（按下去以后是高亮的样子）
      if icons.images[item.id] == nil {
        await icons.capture(await drawnIcons().filter { $0.bundle == item.bundleID })
      }
      let pressed = MenuBarItems.press(pid: pid, index: item.index, showMenu: showMenu)
      if revealed { collapseWhenIdle(after: 1) }
      guard pressed else {
        Log.menuBar.error("menubar-tidy: 按不到图标")
        if path != nil { island?.show("按不到「\(item.name)」的图标", tone: .warning, symbol: Self.symbol) }
        return
      }
      guard !showMenu else { return }
      await afterPress(item, pid: pid, path: path)
    }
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
    let stamp = apps.map { "\($0.bundleID)#\($0.count)" }
    if searchCache?.apps != stamp || searchCache?.menus != menus {
      let (icons, names, paths) = searchable()
      let rows =
        MenuBarSearch.iconRows(icons, paths: paths)
        + MenuBarSearch.menuRows(menus, names: names, paths: paths)
      searchCache = (stamp, menus, rows)
    }
    return MenuBarSearch.matched(searchCache?.rows ?? [], query: query, limit: limit)
  }

  /// 搜得到的图标（bundle id#第几个 → 名字，在跑的、有图标的 App，同设置页）和 App 的路径
  private func searchable() -> (
    icons: [(key: String, name: String)], names: [String: String], paths: [String: String]
  ) {
    var icons: [(key: String, name: String)] = []
    var names: [String: String] = [:]
    var paths: [String: String] = [:]
    for app in apps where app.bundleID != ownBundle {
      let name = MenuBarTidyTab.displayName(app)
      paths[app.bundleID] = NSRunningApplication(processIdentifier: app.pid)?.bundleURL?.path
      for index in 0..<app.count {
        let key = MenuBarIcons.key(app.bundleID, index)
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
        id: item.id, name: item.name, bundleID: item.bundleID, image: icons.images[item.id]
      ) { [weak self] in self?.open(item, showMenu: false) }
    }
  }

  // MARK: - 小箭头

  static let symbol = "menubar.arrow.up.rectangle"

  /// 按偏好放上 / 拿掉小箭头，换方向。防重入：建 / 拿掉状态栏项、设 autosaveName 时系统同步写自己的偏好键、发
  /// didChangeNotification，回到 prefsChanged 又进来（Kitty 自己的图标 2026-09-29 就这样递归到栈溢出，StatusItem.applyPrefs）
  private func applyChevron() {
    guard !isApplyingChevron else { return }
    isApplyingChevron = true
    defer { isApplyingChevron = false }
    let wants = isRunning && defaults.bool(forKey: Prefs.menuBarTidyChevron)
    if !wants {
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
          self?.showChevronMenu()
          return true
        }
      ])
    }
    guard let button = chevron?.button else { return }
    let collapsed = state == .collapsed && block == nil
    let config = NSImage.SymbolConfiguration(pointSize: 12, weight: .semibold)
    let image = NSImage(
      systemSymbolName: collapsed ? "chevron.left" : "chevron.right",
      accessibilityDescription: collapsed
        ? String(localized: "显示收起的图标") : String(localized: "收起菜单栏图标"))?
      .withSymbolConfiguration(config)
    image?.isTemplate = true
    button.image = image
    button.toolTip =
      collapsed
      ? String(localized: "显示收起的图标（⌥ 点：连始终隐藏的一起）") : String(localized: "收起菜单栏图标")
  }

  @objc private func chevronClicked() {
    let event = NSApp.currentEvent
    if StatusItem.showsMenu(
      type: event?.type, flags: event?.modifierFlags ?? [],
      pressedButtons: NSEvent.pressedMouseButtons,
      held: NSEvent.modifierFlags)
    {
      return showChevronMenu()
    }
    let option = (event?.modifierFlags ?? NSEvent.modifierFlags).contains(.option)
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
      (chevron?.button?.window?.screen ?? NSScreen.main).map { Island.notchRect(of: $0) != nil }
        ?? false
    }
  }

  private func chevronFrame() -> NSRect? {
    guard let chevron, chevron.isVisible else { return nil }
    return chevron.button?.window?.frame
  }

  private func showChevronMenu() {
    guard let button = chevron?.button else { return }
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
    add(String(localized: "菜单栏收纳设置…")) { [weak self] in self?.openSettings() }
    let below = button.isFlipped ? button.bounds.maxY + 5 : button.bounds.minY - 5
    menu.popUp(positioning: nil, at: NSPoint(x: 0, y: below), in: button)
  }
}

/// 菜单项点了跑一个闭包（菜单项的 representedObject 拿着它）
private final class ClosureMenuTarget: NSObject {
  private let run: () -> Void
  init(_ run: @escaping () -> Void) { self.run = run }
  @objc func fire() { run() }
}
