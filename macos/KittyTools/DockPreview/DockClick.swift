// 程序坞预览的「点图标收起前台 App」（issue #75，2026-12-08 用户拍板：现在做；12-09 加「最小化」和「有多扇窗口时」）：
// 打开后，点已经在前台、屏上有看得见的窗口的那个 App 的程序坞图标，就把它收起来，再点一下回来。设置 › 程序坞预览，默认关
// （Prefs.dockPreviewClickHide）；收起方式（Prefs.dockPreviewClickStyle）：
// - 隐藏（默认，同 ⌘H）：没有动画；再点由程序坞自己显示回来，别的桌面上的窗口一起（系统本来就这样，不用补）。
// - 最小化：当前桌面上看得见的窗口逐扇设 AXMinimized，缩进程序坞，记下这次收了哪几扇（remembered）。收完这个 App 屏上一扇都
//   不剩时把前台交给屏上最上面那扇窗口（DockWindows.bringNextToFront，12-09 用户「也做这个」：不然它没窗口了还占着前台，菜单栏
//   和键盘还在它身上）；只收了最前面一扇、还剩别的时不交。
// 有多扇窗口时（Prefs.dockPreviewClickMultiple，Multiple；「几扇」= 此刻屏上看得见的普通窗口，自己最小化的不算）：
// - 全部收起（默认）：同上；
// - 只收最前面的（只管最小化，隐藏是整个 App 一起藏，选了也按全部）：单击只收最前面那一扇，双击收全部；
// - 不收（12-09 用户转来的需求，同 Windows 任务栏合并的多窗口按钮）：照系统原样，停在图标上看缩略图。
// 只有一扇时三种都是点一下收、再点一下回来。
// 还原：记录里还有最小化着的，单击就把它们从后往前还原、原来最前面那扇抬到最前（程序坞自己最多还原一扇）——不看屏上还有没有
// 窗口，不然「只收最前面」时再点一下会接着收下一扇、收起的那扇回不来。之前就最小化着的不在记录里，不还原。
// 双击（12-09 真机反馈：收起后双击只回来一扇）：第二下按下时第一下多半还没动手（要等松开后 settle），原来第二下一按就把它取消了、
// 自己又只认「收剩下的」，结果只剩程序坞自己还原的那一扇。现在第二下接着第一下的事做：第一下是还原，第二下还原全部；第一下是
// 收起，第二下把还没收的收掉——第一下已经收完时，程序坞会把第二下当成点了一个窗口全最小化 / 隐藏着的 App、放回一扇或显示回来，
// 这一下再收一次（慢一点的双击会闪一下，结果对）。
// 只听不吞：NSEvent 全局监听左键按下 / 抬起（同 DockPreview.watchClicks），不建事件拦截。吞掉点击才挡得住程序坞的激活，
// 但会吞的拦截里收鼠标按下会拖慢全系统的点击（2026-11-30 企业微信，mac-overlay-panel §11），所以等程序坞处理完这一下再动手：
// 程序坞在松开时激活 App（对已在前台的是空操作），松开后 settle 才收 / 还原（对标的几个是按下后 0.15 秒，按得慢的会先收、
// 松开时又被程序坞激活回来）。系统忙、程序坞晚处理时最坏是收了又被激活回来，等于这次没收。
// 「在前面」（12-09 用户：Chrome 最小化后它还占着前台，露在最上面的 Claude 窗口要点两下才收）：App 在前台，或者它最前面那扇窗口
// 没被别的 App 的窗口挡住（DockWindows.look）都算。后者第一下照样收：程序坞先把它切到前台，这里等切过去（最多 1 秒）再收；
// 被挡住时第一下照系统先切过来（同 Windows 任务栏：点没激活的窗口是切过去）。
// 「点之前」的样子在按下那一刻记：在不在前台、屏上有几扇看得见的窗口、露没露着（DockWindows.look，不碰辅助功能）、记录里还有没有
// 最小化着的（有记录时才读辅助功能）。
// 照系统原样的（action / counts）：带修饰键的（⌥ / ⌘⌥ 点是系统自己的隐藏、⌘ 点是在访达中显示）、第一下不归我们管的双击
// （第一下刚把它切过来）、按住超过 holdLimit（出菜单）或按着挪了超过 dragLimit
// （挪图标）、点之前不在前台、窗口也被挡着又没有要还原的、屏上没有看得见的窗口又没有要还原的（访达只剩桌面、自己最小化的、窗口在别的桌面：
// 程序坞照旧开新窗口、还原、切过去）、当前窗口全屏、Kitty 自己；隐藏时还有访达（隐藏访达会连桌面图标一起藏），最小化时访达照收。
// 点图标时悬停卡片照旧立刻收（DockPreview 自己的点击判断），这里不管。
// 开关打开、程序坞预览起着时才挂监听；偏好变化自己看着（同 FinderKeys.apply）。

import AppKit

@MainActor final class DockClick {
  /// 收起方式（Prefs.dockPreviewClickStyle 存 rawValue；认不出的按隐藏）
  enum Style: String {
    case hide, minimize
  }

  /// 有多扇窗口时怎么办（Prefs.dockPreviewClickMultiple 存 rawValue；认不出的按全部收起）
  enum Multiple: String {
    case all, front, ignore
  }

  /// 这一下点了要做什么
  enum Action: Equatable {
    /// 收起：隐藏整个 App，或最小化（全部看得见的 / 只收最前面那一扇）
    case collapse
    /// 双击的第二下、第一下是收起：把还没收的收掉（隐藏；最小化时剩下看得见的全收，接在记录后面）
    case collapseRest
    /// 把上次最小化收起的那几扇还原
    case restore
  }

  /// 鼠标停着的那个程序坞图标（DockWatcher.current）
  var hovered: () -> DockWatcher.Item? = { nil }
  /// 图标指向的开着的 App
  var app: (URL?) -> NSRunningApplication? = { _ in nil }

  /// 按下那一刻记下的：点的是哪个 App、要做什么、在哪、什么时候（事件的时间戳）
  private struct Press {
    let app: NSRunningApplication
    let action: Action
    let location: CGPoint
    let time: TimeInterval
  }
  private var press: Press?
  /// 上一下按下是对哪个进程做什么（双击的第二下接着它做）
  private var lastPress: (pid: pid_t, action: Action)?
  private var monitor: Any?
  private var defaultsObserver: NSObjectProtocol?
  private var pending: Task<Void, Never>?
  /// 最小化收起的：进程 → 收了哪几扇（前后顺序，最前面的在头）。还原时用掉；关掉开关时清掉
  /// ponytail: 不跟着 App 退出清，一个 App 一条、只几个辅助功能对象；进程退了这几个对象就失效，还原时设不上也不出错
  private var remembered: [pid_t: [AXUIElement]] = [:]

  /// 按住超过这么久算长按（程序坞要出菜单），不收
  nonisolated static let holdLimit: TimeInterval = 0.5
  /// 按着挪了超过这么多点算拖（挪图标、拖出程序坞），不收。宁可严：挪了一点、程序坞仍当成点的，最多是这次没收
  nonisolated static let dragLimit: CGFloat = 4
  /// 松开后等程序坞处理完这一下再动手（对标的几个都是 0.15 秒）
  static let settle: Duration = .milliseconds(150)

  static var style: Style {
    Style(rawValue: UserDefaults.standard.string(forKey: Prefs.dockPreviewClickStyle) ?? "")
      ?? .hide
  }

  static var multiple: Multiple {
    Multiple(rawValue: UserDefaults.standard.string(forKey: Prefs.dockPreviewClickMultiple) ?? "")
      ?? .all
  }

  /// 单击只收最前面那一扇（只在最小化时有意义）
  static var frontOnly: Bool { style == .minimize && multiple == .front }

  func start() {
    guard defaultsObserver == nil else { return }
    defaultsObserver = NotificationCenter.default.addObserver(
      forName: UserDefaults.didChangeNotification, object: UserDefaults.standard, queue: .main
    ) { [weak self] _ in
      MainActor.assumeIsolated { self?.apply() }
    }
    apply()
  }

  func stop() {
    if let defaultsObserver { NotificationCenter.default.removeObserver(defaultsObserver) }
    defaultsObserver = nil
    listen(false)
  }

  private func apply() {
    listen(UserDefaults.standard.bool(forKey: Prefs.dockPreviewClickHide))
  }

  private func listen(_ on: Bool) {
    if on, monitor == nil {
      monitor = NSEvent.addGlobalMonitorForEvents(matching: [.leftMouseDown, .leftMouseUp]) {
        [weak self] event in
        MainActor.assumeIsolated { self?.handle(event) }
      }
    } else if !on, let monitor {
      NSEvent.removeMonitor(monitor)
      self.monitor = nil
      press = nil
      lastPress = nil
      pending?.cancel()
      remembered = [:]
    }
  }

  private func handle(_ event: NSEvent) {
    // 全局监听的事件没有窗口：位置就是屏幕坐标（AppKit，原点在主屏左下），和 DockWatcher.Item.frame 同一套
    let mouse = event.locationInWindow
    if event.type == .leftMouseDown {
      pending?.cancel()
      press = nil
      let previous = lastPress
      lastPress = nil
      guard let item = hovered(), Self.onIcon(mouse, frame: item.frame),
        let target = app(item.bundleURL)
      else { return }
      let pid = target.processIdentifier
      // 记录里的窗口都不再最小化着了（自己点回来了、关掉了）：这份记录没用了，扔掉
      let restorable = remembered[pid].map(DockWindows.anyMinimized) ?? false
      if !restorable { remembered[pid] = nil }
      guard
        let action = Self.action(
          wasFrontmost: NSWorkspace.shared.frontmostApplication?.processIdentifier == pid,
          clickCount: event.clickCount, modifiers: event.modifierFlags,
          excluded: Self.excluded(
            bundleID: target.bundleIdentifier, isSelf: pid == getpid(), style: Self.style),
          onlySingle: Self.multiple == .ignore,
          follows: previous?.pid == pid ? previous?.action : nil, restorable: restorable,
          look: { DockWindows.look(pid: pid) })
      else { return }
      lastPress = (pid, action)
      press = Press(app: target, action: action, location: mouse, time: event.timestamp)
    } else {
      guard let press else { return }
      self.press = nil
      guard
        Self.counts(
          held: event.timestamp - press.time,
          moved: hypot(mouse.x - press.location.x, mouse.y - press.location.y))
      else { return }
      pending = Task { [weak self] in
        try? await Task.sleep(for: Self.settle)
        // 点之前在后台（窗口露在最上面）：等程序坞把它切到前台再收，切过去之后再等一下它处理完程序坞的「重新打开」——
        // 不然收完它又自己放回一扇；1 秒还没切过来就不收了（perform 里看前台）
        if press.action != .restore {
          var waited = false
          for _ in 0..<20
          where NSWorkspace.shared.frontmostApplication?.processIdentifier
            != press.app.processIdentifier
          {
            waited = true
            try? await Task.sleep(for: .milliseconds(50))
          }
          if waited { try? await Task.sleep(for: Self.settle) }
        }
        guard !Task.isCancelled, let self else { return }
        self.perform(press.action, on: press.app)
      }
    }
  }

  private func perform(_ action: Action, on target: NSRunningApplication) {
    let pid = target.processIdentifier
    let collapsible = {
      NSWorkspace.shared.frontmostApplication?.processIdentifier == pid && !target.isHidden
        && !DockWindows.isFullScreen(target)
    }
    switch action {
    case .collapse:
      guard collapsible() else { return }
      switch Self.style {
      case .hide:
        DockWindows.hide(target)
      case .minimize:
        let windows = DockWindows.minimizeVisible(target, frontOnly: Self.frontOnly)
        remembered[pid] = windows.isEmpty ? nil : windows
        DockWindows.bringNextToFront(after: target)
      }
    case .collapseRest:
      // 第一下要是还没来得及收（被这一下的按下取消了），这里一起收；第一下收完了、程序坞又放回来的，这里再收一次
      guard collapsible() else { return }
      switch Self.style {
      case .hide:
        DockWindows.hide(target)
      case .minimize:
        let earlier = remembered[pid] ?? []
        let added = DockWindows.minimizeVisible(target, frontOnly: false).filter { window in
          !earlier.contains { CFEqual($0, window) }
        }
        let windows = earlier + added
        remembered[pid] = windows.isEmpty ? nil : windows
        DockWindows.bringNextToFront(after: target)
      }
    case .restore:
      // 程序坞已经还原了一扇（或者把隐藏的 App 显示回来）：剩下的这里还原
      DockWindows.restore(remembered.removeValue(forKey: pid) ?? [])
    }
  }

  // MARK: 纯函数（DockPreviewTests）

  /// 按下这一下要做什么（nil = 照系统原样）。不带修饰键、不是排除的 App 才看：
  /// - 双击的第二下（follows = 第一下对这个 App 要做的）：第一下是收起 → 收剩下的；第一下是还原、还有没还原的 → 还原；
  ///   第一下不归我们管（比如刚把它切过来）→ 照系统；
  /// - 单击：上次最小化收起的还有没还原的 → 还原；点之前就在前台、或者它最前面那扇窗口没被别的 App 挡住（look 的 uncovered），
  ///   屏上又有看得见的窗口 → 收起（onlySingle =「有多扇窗口时不收」：屏上看得见的不止一扇就照系统）。
  /// 窗口最后问（要查一次窗口服务器），前面的不成就不查
  nonisolated static func action(
    wasFrontmost: Bool, clickCount: Int, modifiers: NSEvent.ModifierFlags, excluded: Bool,
    onlySingle: Bool, follows: Action?, restorable: Bool,
    look: () -> (visible: Int, uncovered: Bool)
  ) -> Action? {
    guard modifiers.intersection([.command, .option, .control, .shift]).isEmpty, !excluded
    else { return nil }
    if clickCount == 2 {
      switch follows {
      case .collapse?, .collapseRest?: return .collapseRest
      case .restore?: return restorable ? .restore : nil
      case nil: return nil
      }
    }
    guard clickCount == 1 else { return nil }
    if restorable { return .restore }
    let seen = look()
    guard wasFrontmost || seen.uncovered else { return nil }
    return seen.visible > 0 && !(onlySingle && seen.visible > 1) ? .collapse : nil
  }

  /// 松开这一下算不算点：没按太久（长按是出菜单）、按着没挪（挪了是拖图标）
  nonisolated static func counts(held: TimeInterval, moved: CGFloat) -> Bool {
    held < holdLimit && moved <= dragLimit
  }

  /// 鼠标还算不算在这个图标上。程序坞报的选中已经说了停在哪个图标上，这里只防它没清掉的旧选中（鼠标早离开了程序坞）：
  /// 用选中那一刻读的框（不再问程序坞，免得每点一下都跨进程读），四周各放宽一个图标——放大的动画会挪位置，
  /// 贴着屏幕边点、点在图标之间的缝里也都算
  nonisolated static func onIcon(_ mouse: CGPoint, frame: CGRect) -> Bool {
    frame.insetBy(dx: -frame.width, dy: -frame.height).contains(mouse)
  }

  /// 不收的 App：Kitty 自己；隐藏时还有访达（隐藏它会连桌面图标一起藏），最小化时访达照收
  nonisolated static func excluded(bundleID: String?, isSelf: Bool, style: Style) -> Bool {
    isSelf || (style == .hide && bundleID == "com.apple.finder")
  }
}
