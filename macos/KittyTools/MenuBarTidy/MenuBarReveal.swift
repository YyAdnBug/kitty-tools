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
//   放开后露出来的图标排在它们左边，时钟不会从指针下面挪走（自己把系统图标 ⌘ 拖到中间的，这一段会盖住几个第三方图标）。
// - 按住 ⌘ 在菜单栏上按下 / 松开（照 Ice：⌘ 拖的时候各段都露出来，27 上拖过 Kitty 图标就换段）：onCommandDown 带按下的位置，
//   之后的那次松开 onCommandUp。插件开着就一直听（只是鼠标监听，不要授权）。
// - 只在用得着时监听（三个开关都关、又不看系统图标那一段、也不听 ⌘ 拖时一个都不挂）。

import AppKit

@MainActor final class MenuBarReveal {
  /// 悬停在空白处够久、往下拉：展开
  var onExpand: () -> Void = {}
  /// 往上推：收起
  var onCollapse: () -> Void = {}
  /// 点空白处：展开着就收、收着就展开
  var onToggle: () -> Void = {}
  /// 指针进 / 出系统图标那一段（D5）
  var onSystemZone: (Bool) -> Void = { _ in }
  /// 此刻有没有收起来的（没有就不用悬停展开）
  var isCollapsed: () -> Bool = { false }
  /// 按住 ⌘ 在菜单栏上按下（位置是辅助功能的坐标）、之后松开
  var onCommandDown: (CGPoint) -> Void = { _ in }
  var onCommandUp: () -> Void = {}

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
  private var readAt = Date.distantPast
  private var refreshing: Task<Void, Never>?
  /// 菜单栏那几条（读窗口列表，一秒最多一次）
  private var strips: [CGRect] = []
  private var stripsAt = Date.distantPast
  private var dwell: Task<Void, Never>?
  private var clicking: Task<Void, Never>?
  private var scrollState = MenuBarSections.Scroll()

  /// 悬停多久算数（设置「悬停多久」，MenuBarTidy 设）
  var hoverDelay: Duration = .milliseconds(400)

  /// 按开关挂上 / 拿掉监听
  func configure(hover: Bool, click: Bool, scroll: Bool, systemZone: Bool, commandDrag: Bool) {
    self.hover = hover
    self.click = click
    self.scroll = scroll
    self.systemZone = systemZone
    self.commandDrag = commandDrag
    guard hover || click || scroll || systemZone || commandDrag else { return stop() }
    guard monitors.isEmpty else { return }
    // 回调在主线程上（AppKit 文档）；事件不出闭包，只取值
    let global: NSEvent.EventTypeMask = [.mouseMoved, .leftMouseDown, .leftMouseUp, .scrollWheel]
    if let monitor = NSEvent.addGlobalMonitorForEvents(
      matching: global,
      handler: { [weak self] event in
        let input = Input(event)
        MainActor.assumeIsolated { self?.handle(input) }
      })
    {
      monitors.append(monitor)
    }
    // 发给本 App 自己窗口（15–26 撑开的分隔线）的移动和滚动
    let local: NSEvent.EventTypeMask = [.mouseMoved, .scrollWheel]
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
    dwell?.cancel()
    dwell = nil
    clicking?.cancel()
    clicking = nil
    if inSystemZone {
      inSystemZone = false
      onSystemZone(false)
    }
    hover = false
    click = false
    scroll = false
    systemZone = false
    commandDrag = false
    commandHeld = false
  }

  /// 一个鼠标事件里用得着的值（事件本身不出监听的闭包）
  private struct Input {
    let type: NSEvent.EventType
    let synthetic: Bool
    let command: Bool
    let deltaY: CGFloat
    let natural: Bool
    let time: TimeInterval

    nonisolated init(_ event: NSEvent) {
      synthetic =
        event.cgEvent?.getIntegerValueField(.eventSourceUserData) == MenuBarItems.eventMark
      type = event.type
      command = event.modifierFlags.contains(.command)
      // 普通鼠标滚轮按「行」报，一行约 16 点（同长截图 ScrollCapture）
      deltaY =
        event.type == .scrollWheel
        ? event.scrollingDeltaY * (event.hasPreciseScrollingDeltas ? 1 : 16) : 0
      natural = event.type == .scrollWheel && event.isDirectionInvertedFromDevice
      time = event.timestamp
    }
  }

  private func handle(_ input: Input) {
    guard !input.synthetic else { return }
    let point = Self.pointer()
    let strip = currentStrips().first { $0.contains(point) }
    switch input.type {
    case .mouseMoved: moved(point, strip: strip)
    case .leftMouseDown where input.command:
      // 按住 ⌘ 按在菜单栏上：要拖图标，不算点空白处
      guard commandDrag, strip != nil else { return }
      commandHeld = true
      onCommandDown(point)
    case .leftMouseUp:
      guard commandHeld else { return }
      commandHeld = false
      onCommandUp()
    case .leftMouseDown:
      // 点下去那一刻菜单开着：这一下是去关菜单的，不算
      guard click, let strip, Permissions.isAccessibilityTrusted, !MenuBarItems.menuIsOpen() else {
        return
      }
      clicking?.cancel()
      clicking = Task { [weak self] in
        guard let self else { return }
        let (taken, _) = await read()
        guard !Task.isCancelled, click else { return }
        if MenuBarSections.isEmpty(point, strip: strip, occupied: taken) { onToggle() }
      }
    case .scrollWheel:
      guard scroll, strip != nil else { return }
      switch MenuBarSections.scroll(
        &scrollState, deltaY: input.deltaY, natural: input.natural, at: input.time)
      {
      case .expand?: onExpand()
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
      return
    }
    if Date.now.timeIntervalSince(readAt) > 2 { refresh() }
    if systemZone {
      let zone = MenuBarSections.systemZone(system, strip: strip)
      setSystemZone(zone?.contains(point) == true)
    }
    guard hover, isCollapsed(), Permissions.isAccessibilityTrusted,
      MenuBarSections.isEmpty(point, strip: strip, occupied: occupied)
    else { return cancelDwell() }
    guard dwell == nil else { return }
    let delay = hoverDelay
    dwell = Task { [weak self] in
      try? await Task.sleep(for: delay)
      guard let self, !Task.isCancelled else { return }
      let (taken, _) = await read()
      // 到点、读完时指针还在附近、还是空白（读的时候移走了 moved 会取消这一次；取消了的不碰 dwell：那时它可能已经是下一次的）
      defer { if !Task.isCancelled { dwell = nil } }
      let now = Self.pointer()
      guard !Task.isCancelled, abs(now.x - point.x) < 6, abs(now.y - point.y) < 6, isCollapsed()
      else { return }
      if MenuBarSections.isEmpty(now, strip: strip, occupied: taken) { onExpand() }
    }
  }

  private func cancelDwell() {
    dwell?.cancel()
    dwell = nil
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

  /// 在后台刷新缓存（mouseMoved 用；同一时刻只一次）
  private func refresh() {
    guard refreshing == nil else { return }
    refreshing = Task { [weak self] in
      _ = await self?.read()
      self?.refreshing = nil
    }
  }

  /// 现读一遍别的东西占着的位置和系统图标的位置（主线程外），顺手换上缓存
  private func read() async -> (occupied: [CGRect], system: [CGRect]) {
    let front = NSWorkspace.shared.frontmostApplication?.processIdentifier
    let menus = await MenuBarItems.appMenus(pid: front)
    var items: [CGRect]
    var systemItems: [CGRect] = []
    if MenuBarTidy.usesDividers {
      items = MenuBarItems.statusWindows()
    } else {
      let drawn = await MenuBarItems.drawnItems(
        agent: NSRunningApplication.runningApplications(
          withBundleIdentifier: "com.apple.MenuBarAgent"
        ).first?.processIdentifier)
      items = drawn.map(\.frame)
      systemItems = drawn.filter(\.system).map(\.frame)
    }
    let taken =
      MenuBarSections.replicated(menus, across: MenuBarItems.strips()) + items
      + MenuBarItems.notchesInAXSpace()
    occupied = taken
    system = systemItems
    readAt = .now
    return (taken, systemItems)
  }

  /// 指针在辅助功能的坐标里（左上角为原点，以主屏的顶边为 0）
  private static func pointer() -> CGPoint {
    let point = NSEvent.mouseLocation
    let top = NSScreen.screens.first?.frame.maxY ?? 0
    return CGPoint(x: point.x, y: top - point.y)
  }
}
