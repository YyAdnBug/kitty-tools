// 菜单栏收纳的展开方式（PLAN §10「菜单栏收纳」第 4 批）：在菜单栏空白处悬停 / 点一下、在菜单栏上滚动，和 27 上白名单收着时
// 指针移到系统图标那一段先放开（D5）。
// - 只听不拦（D5 a）：鼠标监听（mouseMoved / leftMouseDown / scrollWheel，不要授权、吞不掉事件），不建事件拦截、不发合成
//   输入。点空白处那一下照样落到菜单栏上（空白处本来就没东西接它）。全局监听收不到发给本 App 窗口的事件：15–26 收着时空白处
//   多半是本 App 撑开的分隔线，那里的移动、滚动另用本地监听收（点它由分隔线自己的按钮管，MenuBarTidy 里按开关放行）。
// - 哪一条算菜单栏（MenuBarItems.strips）：此刻真画着菜单栏的那几块屏——全屏 App、自动隐藏菜单栏时顶上那一条是 App 的内容。
// - 哪里算空白（纯函数 MenuBarSections.isEmpty）：菜单栏那一条减去前台 App 的菜单标题（辅助功能只给活动那块屏上的位置，照着
//   平移到每一条上）、每个图标（27 读系统菜单栏进程，15–26 读 25 层的图标窗口）、刘海。悬停到点、点下去时现读一遍再判断
//   （刚展开、刚换 App 时缓存是旧的：会把刚露出来的图标当成空白、点它反而收起来）；mouseMoved 里只用缓存。
//   没有辅助功能授权时读不到菜单和图标，整条都像空白：悬停、点空白处都不做。
// - 系统图标那一段（D5）：最左边那个系统图标到菜单栏右端；指针进去时 onSystemZone(true)，出来 false。默认排布下系统图标在右端，
//   放开后露出来的图标排在它们左边，时钟不会从指针下面挪走。夹在系统图标之间的第三方图标和 Kitty 自己仍然跳过。
// - 按住 ⌘ 在菜单栏上按下 / 松开（照 Ice：⌘ 拖的时候各段都露出来，27 上拖过 Kitty 图标就换段）：onCommandDown 带按下的位置，
//   之后的那次松开 onCommandUp。插件开着就一直听（只是鼠标监听，不要授权）。
// - 只在用得着时监听（三个开关都关、又不看系统图标那一段、也不听 ⌘ 拖时一个都不挂）。

import AppKit

@MainActor final class MenuBarReveal {
  /// 悬停在空白处够久（true）、往下拉（false）：展开
  var onExpand: (_ hovering: Bool) -> Void = { _ in }
  /// 往上推：收起
  var onCollapse: () -> Void = {}
  /// 点空白处（点在哪、屏幕坐标；点下去的时刻 CACurrentMediaTime）：做什么由 MenuBarSections.emptyClick 定
  var onEmptyClick: (NSPoint, CFTimeInterval) -> Void = { _, _ in }
  /// 指针进 / 出系统图标那一段（D5）
  var onSystemZone: (Bool) -> Void = { _ in }
  /// 此刻有没有收起来的（没有就不用悬停展开）
  var isCollapsed: () -> Bool = { false }
  /// 按住 ⌘ 在菜单栏上按下（位置是辅助功能的坐标）、之后松开
  var onCommandDown: (CGPoint) -> Void = { _ in }
  var onCommandUp: () -> Void = {}
  /// 刘海岛（画出来的刘海、两边的耳朵、提示占着的不算空白；MenuBarTidy 接）
  var island: () -> Island? = { nil }

  /// 指针此刻在系统图标那一段上（MenuBarTidy.apply 补放开时看）
  private(set) var inSystemZone = false

  private var hover = false
  private var click = false
  private var scroll = false
  private var systemZone = false
  private var commandDrag = false
  /// ⌘ 按下了、还没松开
  private var commandHeld = false
  private var monitors: [Any] = []
  /// 上一次读到的：别的东西占着的位置、系统图标的位置（辅助功能的坐标）
  private var occupied: [CGRect] = []
  private var system: [CGRect] = []
  private var otherIcons: [CGRect] = []
  private var readAt = Date.distantPast
  private var refreshing: Task<Void, Never>?
  /// 菜单栏那几条（读窗口列表，一秒最多一次）
  private var strips: [CGRect] = []
  private var stripsAt = Date.distantPast
  private var dwell: Task<Void, Never>?
  private var dwellOrigin: CGPoint?
  /// 指针停在屏幕顶上，等自动隐藏的菜单栏滑出来（awaitBar）
  private var awaitingBar: Task<Void, Never>?
  /// ⌘ 拖着，等松手（followRelease）
  private var releasing: Task<Void, Never>?
  /// 在菜单栏上按过一下：指针离开菜单栏之前不再悬停展开（不然点空白处刚收起，手一动又展开了；照 Ice）
  private var hoverPaused = false
  private var clicking: Task<Void, Never>?
  private var scrollState = MenuBarSections.Scroll()

  /// 悬停多久算数（设置「悬停多久」，MenuBarTidy 设）
  var hoverDelay: Duration = .milliseconds(400)

  /// 默认只听 ⌘ 拖动时，不让每次鼠标移动和滚动都进 App。
  nonisolated static func eventMask(
    hover: Bool, click: Bool, scroll: Bool, systemZone: Bool, commandDrag: Bool
  ) -> NSEvent.EventTypeMask {
    var mask: NSEvent.EventTypeMask = []
    if hover || systemZone { mask.insert(.mouseMoved) }
    if scroll { mask.insert(.scrollWheel) }
    if click || commandDrag { mask.insert(.leftMouseDown) }
    if commandDrag { mask.insert(.leftMouseUp) }
    return mask
  }

  /// 按开关挂上 / 拿掉监听
  func configure(hover: Bool, click: Bool, scroll: Bool, systemZone: Bool, commandDrag: Bool) {
    let previous = Self.eventMask(
      hover: self.hover, click: self.click, scroll: self.scroll, systemZone: self.systemZone,
      commandDrag: self.commandDrag)
    if !hover { cancelDwell() }
    if !click { clicking?.cancel() }
    if !scroll { scrollState = .init() }
    if !systemZone { setSystemZone(false) }
    if self.hover != hover || self.systemZone != systemZone { readAt = .distantPast }
    let wasPress = self.click || self.hover
    self.hover = hover
    self.click = click
    self.scroll = scroll
    self.systemZone = systemZone
    self.commandDrag = commandDrag
    let global = Self.eventMask(
      hover: hover, click: click, scroll: scroll, systemZone: systemZone, commandDrag: commandDrag)
    guard !global.isEmpty else { return stop() }
    guard monitors.isEmpty || previous != global || wasPress != (click || hover) else { return }
    for monitor in monitors { NSEvent.removeMonitor(monitor) }
    monitors = []
    // 回调在主线程上（AppKit 文档）；事件不出闭包，只取值
    if let monitor = NSEvent.addGlobalMonitorForEvents(
      matching: global,
      handler: { [weak self] event in
        let input = Input(event)
        MainActor.assumeIsolated { self?.handle(input) }
      })
    {
      monitors.append(monitor)
    }
    // 发给本 App 自己的：15 上撑开的分隔线上的移动、滚动和按下（按下了就不再悬停展开）；Kitty 自己在前台（设置窗开着）时点菜单栏，
    // 按下只发给本 App
    var local = global.intersection([.mouseMoved, .scrollWheel])
    if click || hover || commandDrag { local.insert(.leftMouseDown) }
    guard !local.isEmpty else { return }
    if let monitor = NSEvent.addLocalMonitorForEvents(
      matching: local,
      handler: { [weak self] event in
        let input = Input(event)
        MainActor.assumeIsolated { self?.handle(input) }
        return event
      })
    {
      monitors.append(monitor)
    }
  }

  func stop() {
    for monitor in monitors { NSEvent.removeMonitor(monitor) }
    monitors = []
    releasing?.cancel()
    invalidateLayout()
    scrollState = .init()
    hover = false
    click = false
    scroll = false
    systemZone = false
    commandDrag = false
    commandHeld = false
    hoverPaused = false
  }

  /// 旧屏幕上的空白处和系统图标范围不再有效，未完成的读取也不能再覆盖缓存。
  func invalidateLayout() {
    cancelDwell()
    awaitingBar?.cancel()
    awaitingBar = nil
    clicking?.cancel()
    clicking = nil
    refreshing?.cancel()
    refreshing = nil
    stripsAt = .distantPast
    readAt = .distantPast
    occupied = []
    system = []
    otherIcons = []
    setSystemZone(false)
  }

  /// 一个鼠标事件里用得着的值（事件本身不出监听的闭包）
  private struct Input {
    let type: NSEvent.EventType
    let synthetic: Bool
    /// 落在本 App 自己的窗口上（本地监听才有）：状态栏图标、15–26 的分隔线、刘海岛这些自己管点击
    let ownWindow: Bool
    let command: Bool
    let deltaY: CGFloat
    let natural: Bool
    let time: TimeInterval

    nonisolated init(_ event: NSEvent) {
      synthetic =
        event.cgEvent?.getIntegerValueField(.eventSourceUserData) == MenuBarItems.eventMark
      type = event.type
      ownWindow = event.window != nil
      command = event.modifierFlags.contains(.command)
      // 普通鼠标滚轮按「行」报，一行约 16 点（同长截图 ScrollCapture）
      deltaY =
        event.type == .scrollWheel
        ? event.scrollingDeltaY * (event.hasPreciseScrollingDeltas ? 1 : 16) : 0
      natural = event.type == .scrollWheel && event.isDirectionInvertedFromDevice
      time = event.timestamp
    }
  }

  /// 按下是发给本 App 的（自家窗口上，或 Kitty 正在前台）时收不到松开那一下：看着鼠标键，松了就当拖完了
  private func followRelease() {
    releasing?.cancel()
    releasing = Task { [weak self] in
      repeat {
        try? await Task.sleep(for: .milliseconds(100))
      } while !Task.isCancelled && NSEvent.pressedMouseButtons != 0
      guard !Task.isCancelled, let self, commandHeld else { return }
      commandHeld = false
      onCommandUp()
    }
  }

  private func handle(_ input: Input) {
    guard !input.synthetic else { return }
    // 默认只监听 ⌘ 拖动时，鼠标移动不需要查屏幕、菜单和窗口列表。
    if input.type == .mouseMoved && !hover && !systemZone { return }
    if input.type == .scrollWheel && !scroll { return }
    if input.type == .leftMouseUp && !commandHeld { return }
    if input.type == .leftMouseDown && !input.command && !click && !hover { return }
    let point = Self.pointer()
    // 点空白处现读菜单栏那几条：缓存的可能是菜单栏还没滑出来（自动隐藏、全屏）时读的，刚滑出来那一下会被丢掉
    let fresh = input.type == .leftMouseDown && !input.command && click
    let strip = (fresh ? freshStrips() : currentStrips()).first { $0.contains(point) }
    switch input.type {
    case .mouseMoved: moved(point, strip: strip)
    case .leftMouseDown where input.command:
      // 按住 ⌘ 按在菜单栏上：要拖图标，不算点空白处。盖着别的东西的，按的是它
      guard commandDrag, strip != nil,
        input.ownWindow || !MenuBarItems.isCovered(NSEvent.mouseLocation)
      else { return }
      commandHeld = true
      // 15 上分隔线、小箭头的窗口是自己的：不用再全露出来，松手后重读一遍谁在哪段就行
      if !input.ownWindow { onCommandDown(point) }
      followRelease()
    case .leftMouseUp:
      guard commandHeld else { return }
      commandHeld = false
      onCommandUp()
    case .leftMouseDown:
      if strip != nil {
        cancelDwell()
        hoverPaused = true
      }
      // 点在自家窗口上的它自己管；点在分隔线上由线的按钮管（MenuBarDividers.clicked）——26 上同一下两边都收得到，都管就展开了
      // 又收起来，要当场看：等读完菜单，线已经缩回去、那一点成了空白（细的那条反过来：已经撑开，不当它占着）。点下去那一刻
      // 菜单开着：这一下是去关菜单的，不算；盖着别的东西的，点的是它
      let location = NSEvent.mouseLocation
      guard click, !input.ownWindow, let strip, Permissions.isAccessibilityTrusted,
        !Self.isOnItem(point), !MenuBarItems.menuIsOpen(), !MenuBarItems.isCovered(location)
      else { return }
      let at = CACurrentMediaTime()
      clicking?.cancel()
      clicking = Task { [weak self] in
        guard let self else { return }
        let taken = await read()
        guard !Task.isCancelled, click else { return }
        if MenuBarSections.isEmpty(point, strip: strip, occupied: taken) {
          onEmptyClick(location, at)
        }
      }
    case .scrollWheel:
      guard scroll, strip != nil, !MenuBarItems.isCovered(NSEvent.mouseLocation) else { return }
      switch MenuBarSections.scroll(
        &scrollState, deltaY: input.deltaY, natural: input.natural, at: input.time)
      {
      case .expand?: onExpand(false)
      case .collapse?: onCollapse()
      case nil: break
      }
    default: break
    }
  }

  private func moved(_ point: CGPoint, strip: CGRect?) {
    guard let strip else {
      cancelDwell()
      setSystemZone(false)
      hoverPaused = false
      return awaitBar()
    }
    if Date.now.timeIntervalSince(readAt) > 2 { refresh() }
    if systemZone {
      updateSystemZone(point, strip: strip)
    }
    guard hover, !hoverPaused, isCollapsed(), Permissions.isAccessibilityTrusted,
      MenuBarSections.isEmpty(point, strip: strip, occupied: occupied)
    else { return cancelDwell() }
    // 划过一段空白后停住也要重新计时，不能等下一次鼠标移动。
    if let origin = dwellOrigin, abs(point.x - origin.x) >= 6 || abs(point.y - origin.y) >= 6 {
      cancelDwell()
    }
    guard dwell == nil else { return }
    dwellOrigin = point
    let delay = hoverDelay
    dwell = Task { [weak self] in
      try? await Task.sleep(for: delay)
      guard let self, !Task.isCancelled else { return }
      let taken = await read()
      // 到点、读完时指针还在附近、还是空白（读的时候移走了 moved 会取消这一次；取消了的不碰 dwell：那时它可能已经是下一次的）
      defer {
        if !Task.isCancelled {
          dwell = nil
          dwellOrigin = nil
        }
      }
      let now = Self.pointer()
      // 菜单开着时指针划回来的不算：展开会在菜单底下挪图标
      guard !Task.isCancelled, hover, abs(now.x - point.x) < 6, abs(now.y - point.y) < 6,
        isCollapsed(), !MenuBarItems.menuIsOpen(), !MenuBarItems.isCovered(NSEvent.mouseLocation),
        // 指针推到顶上是去点调度中心的那排桌面
        !LaunchpadMissionControl.isActive()
      else { return }
      if MenuBarSections.isEmpty(now, strip: strip, occupied: taken) { onExpand(true) }
    }
  }

  /// 自动隐藏的菜单栏，指针推到顶上停住它才滑出来，之后没有新的 mouseMoved（Thaw #1673）：停在顶上的一秒半里自己再看几次
  private func awaitBar() {
    func isAtTop() -> Bool {
      let point = NSEvent.mouseLocation
      return NSScreen.containing(point).map { point.y >= $0.frame.maxY - 3 } == true
    }
    guard awaitingBar == nil, isAtTop() else { return }
    awaitingBar = Task { [weak self] in
      for _ in 0..<5 {
        try? await Task.sleep(for: .milliseconds(300))
        guard !Task.isCancelled, let self, isAtTop() else { break }
        let point = Self.pointer()
        guard let strip = freshStrips().first(where: { $0.contains(point) }) else { continue }
        moved(point, strip: strip)
        break
      }
      if !Task.isCancelled { self?.awaitingBar = nil }
    }
  }

  private func cancelDwell() {
    dwell?.cancel()
    dwell = nil
    dwellOrigin = nil
  }

  private func updateSystemZone(_ point: CGPoint, strip: CGRect) {
    setSystemZone(
      MenuBarSections.shouldRelease(at: point, strip: strip, system: system, others: otherIcons))
  }

  private func setSystemZone(_ inside: Bool) {
    guard inside != inSystemZone else { return }
    inSystemZone = inside
    onSystemZone(inside)
  }

  private func currentStrips() -> [CGRect] {
    if Date.now.timeIntervalSince(stripsAt) > 1 {
      strips = MenuBarItems.strips()
      stripsAt = .now
    }
    return strips
  }

  private func freshStrips() -> [CGRect] {
    stripsAt = .distantPast
    return currentStrips()
  }

  /// 在后台刷新缓存（mouseMoved 用；同一时刻只一次）
  private func refresh() {
    guard refreshing == nil else { return }
    refreshing = Task { [weak self] in
      guard let self else { return }
      _ = await read()
      guard !Task.isCancelled else { return }
      refreshing = nil
      // 第一次进菜单栏就停住时没有第二个 mouseMoved，读完再核对一次当前位置。
      let point = Self.pointer()
      if systemZone, let strip = currentStrips().first(where: { $0.contains(point) }) {
        updateSystemZone(point, strip: strip)
      }
    }
  }

  /// 现读一遍别的东西占着的位置和系统图标的位置（主线程外），顺手换上缓存
  private func read() async -> [CGRect] {
    // 菜单栏上是谁的菜单：没有菜单栏的 App（面板、小工具）在前台时，还是前一个 App 的
    let front = NSWorkspace.shared.menuBarOwningApplication?.processIdentifier
    // 前台是 Kitty 自己（设置窗开着）：它的菜单标题只能在主线程读（MenuBarItems 文件头）
    let menus =
      !(hover || click)
      ? []
      : front == getpid() ? MenuBarItems.ownMenus() : await MenuBarItems.appMenus(pid: front)
    guard !Task.isCancelled else { return [] }
    let items: [CGRect]
    var systemItems: [CGRect] = []
    var others: [CGRect] = []
    if MenuBarTidy.usesDividers {
      // 撑开的分隔线（至少 500 点，MenuBarSections.dividerLengths）底下是空白。26 起它的窗口归控制中心，看不出是自家的，只能按宽认：
      // 不去掉的话收着时整条都像被占着，悬停展开从来不动
      items = MenuBarItems.statusWindows().filter { $0.width < 500 }
    } else {
      let drawn = await MenuBarItems.drawnItems(
        agent: NSRunningApplication.runningApplications(
          withBundleIdentifier: "com.apple.MenuBarAgent"
        ).first?.processIdentifier)
      systemItems = drawn.filter(\.system).map(\.frame)
      // 系统图标报的只有图案那么宽（27.3 实测：Wi‑Fi 22 点、一格 38 点），缝里和时钟右边到屏角点下去还是它们，不算空白
      items =
        drawn.map(\.frame)
        + MenuBarItems.strips().compactMap { MenuBarSections.systemZone(systemItems, strip: $0) }
      others = drawn.filter { !$0.system }.map(\.frame)
    }
    guard !Task.isCancelled else { return [] }
    otherIcons = others
    let taken =
      MenuBarSections.taken(menus: menus, items: items, strips: MenuBarItems.strips())
      + MenuBarItems.notchesInAXSpace(island: island())
    occupied = taken
    system = systemItems
    readAt = .now
    return taken
  }

  /// 此刻点在分隔线（细的、撑开的）或图标上（15–26）。26 起每块屏的菜单栏上各有一份、窗口都归控制中心，线自己只报得出一块屏上的
  /// 那份：照窗口列表认
  private static func isOnItem(_ point: CGPoint) -> Bool {
    MenuBarTidy.usesDividers && MenuBarItems.statusWindows().contains { $0.contains(point) }
  }

  /// 指针在辅助功能的坐标里（左上角为原点，以主屏的顶边为 0）
  private static func pointer() -> CGPoint {
    let point = NSEvent.mouseLocation
    let top = NSScreen.screens.first?.frame.maxY ?? 0
    return CGPoint(x: point.x, y: top - point.y)
  }
}
