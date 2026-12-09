// 程序坞预览的「点图标隐藏前台 App」（issue #75，2026-12-08 用户拍板：现在做、只做隐藏）：打开后，点已经在前台、屏上有看得见
// 的窗口的那个 App 的程序坞图标，就把它隐藏（同 ⌘H）；再点一下由程序坞自己显示回来（系统本来就这样，不用补）。
// 设置 › 程序坞预览，默认关（Prefs.dockPreviewClickHide）。
// 只听不吞：NSEvent 全局监听左键按下 / 抬起（同 DockPreview.watchClicks），不建事件拦截。吞掉点击才挡得住程序坞的激活，
// 但会吞的拦截里收鼠标按下会拖慢全系统的点击（2026-11-30 企业微信，mac-overlay-panel §11），所以等程序坞处理完这一下再藏：
// 程序坞在松开时激活 App（对已在前台的是空操作），松开后 settle 还在前台才藏（对标的几个是按下后 0.15 秒，按得慢的会先藏、
// 松开时又被程序坞激活回来）。系统忙、程序坞晚处理时最坏是藏了又被激活回来，等于这次没藏。
// 「点之前」的样子在按下那一刻记：在不在前台、屏上有没有看得见的窗口（DockWindows.showsWindow，不碰辅助功能）。
// 照系统原样的（hides / counts）：带修饰键的（⌥ / ⌘⌥ 点是系统自己的隐藏、⌘ 点是在访达中显示）、双击的第二下（第一下刚把它
// 切过来）、按住超过 holdLimit（出菜单）或按着挪了超过 dragLimit（挪图标）、点之前不在前台、屏上没有看得见的窗口（访达只剩桌面、全最小化了、窗口在别的
// 桌面：程序坞照旧开新窗口、还原、切过去）、当前窗口全屏、访达（隐藏访达会连桌面图标一起藏）、Kitty 自己。
// 点图标时悬停卡片照旧立刻收（DockPreview 自己的点击判断），这里不管。
// 开关打开、程序坞预览起着时才挂监听；偏好变化自己看着（同 FinderKeys.apply）。

import AppKit

@MainActor final class DockClick {
  /// 鼠标停着的那个程序坞图标（DockWatcher.current）
  var hovered: () -> DockWatcher.Item? = { nil }
  /// 图标指向的开着的 App
  var app: (URL?) -> NSRunningApplication? = { _ in nil }

  /// 按下那一刻记下的：点的是哪个 App、在哪、什么时候（事件的时间戳）
  private struct Press {
    let app: NSRunningApplication
    let location: CGPoint
    let time: TimeInterval
  }
  private var press: Press?
  private var monitor: Any?
  private var defaultsObserver: NSObjectProtocol?
  private var pending: Task<Void, Never>?

  /// 按住超过这么久算长按（程序坞要出菜单），不藏
  nonisolated static let holdLimit: TimeInterval = 0.5
  /// 按着挪了超过这么多点算拖（挪图标、拖出程序坞），不藏。宁可严：挪了一点、程序坞仍当成点的，最多是这次没藏
  nonisolated static let dragLimit: CGFloat = 4
  /// 松开后等程序坞处理完这一下再藏（对标的几个都是 0.15 秒）
  static let settle: Duration = .milliseconds(150)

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
      pending?.cancel()
    }
  }

  private func handle(_ event: NSEvent) {
    // 全局监听的事件没有窗口：位置就是屏幕坐标（AppKit，原点在主屏左下），和 DockWatcher.Item.frame 同一套
    let mouse = event.locationInWindow
    if event.type == .leftMouseDown {
      pending?.cancel()
      press = nil
      guard let item = hovered(), Self.onIcon(mouse, frame: item.frame),
        let target = app(item.bundleURL)
      else { return }
      let pid = target.processIdentifier
      guard
        Self.hides(
          wasFrontmost: NSWorkspace.shared.frontmostApplication?.processIdentifier == pid,
          clickCount: event.clickCount, modifiers: event.modifierFlags,
          excluded: Self.excluded(bundleID: target.bundleIdentifier, isSelf: pid == getpid()),
          showsWindow: { DockWindows.showsWindow(pid: pid) })
      else { return }
      press = Press(app: target, location: mouse, time: event.timestamp)
    } else {
      guard let press else { return }
      self.press = nil
      guard
        Self.counts(
          held: event.timestamp - press.time,
          moved: hypot(mouse.x - press.location.x, mouse.y - press.location.y))
      else { return }
      let target = press.app
      pending = Task { [weak self] in
        try? await Task.sleep(for: Self.settle)
        guard !Task.isCancelled, self != nil,
          NSWorkspace.shared.frontmostApplication?.processIdentifier == target.processIdentifier,
          !target.isHidden, !DockWindows.isFullScreen(target)
        else { return }
        DockWindows.hide(target)
      }
    }
  }

  // MARK: 纯函数（DockPreviewTests）

  /// 按下这一下要不要准备藏：点之前就在前台、单击、不带修饰键、不是访达 / Kitty 自己、屏上有看得见的窗口。
  /// 窗口最后问（要查一次窗口服务器），前面的不成就不查
  nonisolated static func hides(
    wasFrontmost: Bool, clickCount: Int, modifiers: NSEvent.ModifierFlags, excluded: Bool,
    showsWindow: () -> Bool
  ) -> Bool {
    wasFrontmost && clickCount == 1
      && modifiers.intersection([.command, .option, .control, .shift]).isEmpty && !excluded
      && showsWindow()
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

  /// 不藏的 App：访达（隐藏它会连桌面图标一起藏）、Kitty 自己
  nonisolated static func excluded(bundleID: String?, isSelf: Bool) -> Bool {
    isSelf || bundleID == "com.apple.finder"
  }
}
