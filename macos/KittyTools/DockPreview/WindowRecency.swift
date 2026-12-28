// 窗口切换器的「最近用过」：一扇一扇窗口记先后（2026-12-25，对标排查 dock-A1；WindowSwitcher 排序用，开着功能时一直记）。
// 原来只记 App 的先后，窗口的先后现问窗口服务器「此刻屏上谁压着谁」，两处不对：
// - 到了全屏 App、别的桌面，原来那个桌面的窗口都不在屏上了，只剩 App 的先后 + 窗口编号：按一下 ⌥Tab 回到的是那个 App 最早开的
//   那扇，不是刚才用的那扇；那个 App 在这边也有窗口时，去的干脆是前台 App 自己的另一扇；
// - 点程序坞图标，那个 App 的窗口全部抬上来，压在刚才用的那扇前面，再按 ⌥Tab 去的是一扇很久没用过的。
// 记法：换 App、换桌面、同一个 App 里换窗口时，把正在用的那扇挪到最前（refresh）。同一个 App 里换窗口系统没有通知，听前台 App 的
// kAXFocusedWindowChangedNotification（同一时刻只听一个 App，换了前台就换；观察者的写法同 DockWatcher）。漏听了的（App 不发、
// 没授权）下一次 refresh 时按屏上的前后把同一个 App 的几扇对齐。
// ponytail: 只在本次运行里记；停在一个桌面上从没点过的窗口按当时屏上的前后排在用过的后面。

import AppKit
import ApplicationServices

@MainActor final class WindowRecency {
  /// 用过的窗口，最近的在前
  private(set) var windows: [CGWindowID] = []
  /// App 最近被激活的先后（最近的在前）：没记到的窗口按它排
  private(set) var apps: [pid_t] = []

  private var observers: [NSObjectProtocol] = []
  private var settling: Task<Void, Never>?
  private var focus: (observer: AXObserver, element: AXUIElement, pid: pid_t)?

  /// 收到通知后等多久再看：窗口服务器的前后、焦点窗口要过一会儿才跟上；切桌面时接连来两三条，合成一次
  static let settle: Duration = .milliseconds(150)
  static let limit = 200
  /// 每换一次前台 App 都要问它两三句：它卡着时每句最多等这么久（在主线程）
  static let focusTimeout: Float = 0.1

  /// 观察者拿的是不持有的 self：放掉之前一定摘干净
  isolated deinit { stop() }

  func start() {
    guard observers.isEmpty else { return }
    if let front = NSWorkspace.shared.frontmostApplication { apps = [front.processIdentifier] }
    let center = NSWorkspace.shared.notificationCenter
    observers = [
      center.addObserver(
        forName: NSWorkspace.didActivateApplicationNotification, object: nil, queue: .main
      ) { [weak self] note in
        let app = note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication
        guard let pid = app?.processIdentifier else { return }
        MainActor.assumeIsolated { self?.activated(pid) }
      },
      center.addObserver(
        forName: NSWorkspace.activeSpaceDidChangeNotification, object: nil, queue: .main
      ) { [weak self] _ in
        MainActor.assumeIsolated { self?.refreshSoon() }
      },
    ]
    refresh()
  }

  func stop() {
    for observer in observers { NSWorkspace.shared.notificationCenter.removeObserver(observer) }
    observers = []
    settling?.cancel()
    settling = nil
    unwatch()
    (windows, apps) = ([], [])
  }

  private func activated(_ pid: pid_t) {
    apps = Self.moved(pid, toFrontOf: apps, limit: 64)
    refreshSoon()
  }

  /// 切换器、启动器自己切过去的那扇：当场记，不等通知
  func used(_ id: CGWindowID) { windows = Self.moved(id, toFrontOf: windows, limit: Self.limit) }

  fileprivate func refreshSoon() {
    settling?.cancel()
    settling = Task { [weak self] in
      try? await Task.sleep(for: Self.settle)
      guard !Task.isCancelled else { return }
      self?.refresh()
    }
  }

  /// 照此刻的样子对一遍：前台 App 正在用的那扇挪到最前，屏上还没记过的补在后面。换 App / 桌面 / 窗口之后、切换器列窗口之前调
  /// （screen：调用方刚读过在屏列表就给，少读一遍）
  func refresh(screen snapshot: [DockWindows.ScreenWindow]? = nil) {
    guard !observers.isEmpty else { return }
    settling?.cancel()
    settling = nil
    let front = NSWorkspace.shared.frontmostApplication?.processIdentifier
    if focus?.pid != front { watch(front) }
    let screen = snapshot ?? DockWindows.normalScreenWindows()
    let candidates = screen.filter { $0.pid == front }.map(\.id)
    let current = Self.current(
      focused: front.flatMap(Self.focusedWindow), onScreen: candidates, known: windows)
    windows = Self.updated(windows, screen: screen.map { ($0.id, $0.pid) }, front: current)
  }

  // MARK: 听前台 App 换窗口

  private func watch(_ pid: pid_t?) {
    unwatch()
    // 不听自己：主线程问自己的辅助功能会卡到超时（换自家窗口时靠 refresh 按屏上的前后对）
    guard let pid, pid != getpid(), Permissions.isAccessibilityTrusted else { return }
    let element = AXUIElementCreateApplication(pid)
    AXUIElementSetMessagingTimeout(element, Self.focusTimeout)
    var created: AXObserver?
    guard AXObserverCreate(pid, focusedWindowChanged, &created) == .success, let created,
      AXObserverAddNotification(
        created, element, kAXFocusedWindowChangedNotification as CFString,
        Unmanaged.passUnretained(self).toOpaque()) == .success
    else { return }
    CFRunLoopAddSource(
      CFRunLoopGetMain(), AXObserverGetRunLoopSource(created), CFRunLoopMode.commonModes)
    focus = (created, element, pid)
  }

  private func unwatch() {
    guard let focus else { return }
    AXObserverRemoveNotification(
      focus.observer, focus.element, kAXFocusedWindowChangedNotification as CFString)
    CFRunLoopRemoveSource(
      CFRunLoopGetMain(), AXObserverGetRunLoopSource(focus.observer), CFRunLoopMode.commonModes)
    self.focus = nil
  }

  private static func focusedWindow(_ pid: pid_t) -> CGWindowID? {
    guard pid != getpid() else {
      return NSApp.mainWindow.flatMap { CGWindowID(exactly: $0.windowNumber) }
    }
    guard Permissions.isAccessibilityTrusted,
      let window = DockWatcher.value(
        AXUIElementCreateApplication(pid), kAXFocusedWindowAttribute, timeout: focusTimeout),
      CFGetTypeID(window) == AXUIElementGetTypeID()
    else { return nil }
    let element = window as! AXUIElement
    AXUIElementSetMessagingTimeout(element, focusTimeout)
    return WindowServer.windowID(of: element)
  }

  // MARK: 纯函数

  static func moved<T: Equatable>(_ item: T, toFrontOf list: [T], limit: Int) -> [T] {
    Array(([item] + list.filter { $0 != item }).prefix(limit))
  }

  /// 正在用的是哪扇：焦点窗口在屏上（onScreen：前台 App 屏上的普通窗口，从前到后）或者以前记过（known）就是它——切桌面的动画里
  /// 它可能还没到屏上，这时认屏上那扇会把同一个 App 的另一扇排到前面；都不是（面板、小浮窗当着焦点）认屏上最前面那扇
  static func current(
    focused: CGWindowID?, onScreen: [CGWindowID], known: [CGWindowID]
  ) -> CGWindowID? {
    if let focused, onScreen.contains(focused) || known.contains(focused) { return focused }
    return onScreen.first
  }

  /// 照此刻屏上的窗口（从前到后，带进程号）更新名单：
  /// - 同一个 App 的几扇在名单里占的位置不动，按屏上的前后重新填（漏听了换窗口时靠它对齐）。**不同 App 之间不按屏上的前后动**：
  ///   点程序坞图标会把那个 App 的窗口全抬上来，它们不是都刚用过；
  /// - 屏上有、名单里没有的补在最后；
  /// - front（正在用的那扇）挪到最前
  static func updated(
    _ used: [CGWindowID], screen: [(id: CGWindowID, pid: pid_t)], front: CGWindowID?
  ) -> [CGWindowID] {
    let known = Set(used)
    let owner = Dictionary(screen.map { ($0.id, $0.pid) }, uniquingKeysWith: { first, _ in first })
    var waiting = Dictionary(grouping: screen.filter { known.contains($0.id) }, by: \.pid)
      .mapValues { $0.map(\.id)[...] }
    var result = used.map { id in owner[id].flatMap { waiting[$0]?.popFirst() } ?? id }
    result += screen.map(\.id).filter { !known.contains($0) }
    if let front { return moved(front, toFrontOf: result, limit: limit) }
    return Array(result.prefix(limit))
  }
}

/// 前台 App 换了焦点窗口：C 回调，源挂在主运行循环上，所以就在主线程（context 是不持有的 WindowRecency，换 App / 停之前先摘掉）
nonisolated private func focusedWindowChanged(
  _ observer: AXObserver, _ element: AXUIElement, _ notification: CFString,
  _ context: UnsafeMutableRawPointer?
) {
  guard let context else { return }
  let recency = Unmanaged<WindowRecency>.fromOpaque(context).takeUnretainedValue()
  MainActor.assumeIsolated { recency.refreshSoon() }
}
