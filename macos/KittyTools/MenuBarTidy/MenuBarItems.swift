// 菜单栏收纳读别的 App 在菜单栏上的图标（PLAN §10「菜单栏收纳」）：谁有图标、有几个，和「此刻有没有菜单开着」。
// - 有没有图标：辅助功能读每个 App 的 AXExtrasMenuBar（收着的 App 照样在，位置是旧的；27.0.1 实测第一次问一个 App 20–60 ms、
//   Chrome 一个能卡到超时），所以在主线程外问（mac-native §3 @concurrent「AX 读」那一类），每个 App 0.25 s、整次 3 s 封顶，
//   只收值类型、交回值类型。没有辅助功能授权时什么都读不到（交回空的）。
// - 有没有菜单开着：窗口列表里有没有弹出菜单那一层（101）的窗口——只读层级和属主，不要授权（同 SnippetExpander 看候选窗）。
//   自动收回前看一眼：用户正在点某个刚露出来的图标的菜单时不收。

import AppKit

nonisolated enum MenuBarItems {
  /// 一个在菜单栏上有图标的 App
  struct App: Sendable, Equatable, Identifiable {
    let bundleID: String
    let name: String
    let pid: pid_t
    /// 它在菜单栏上有几个图标（27 上只能整个 App 一起收）
    let count: Int
    /// 装在「应用程序」文件夹外面：收起时系统不认它的放行，总是被藏（27.0.1 实测）
    let outsideApplications: Bool

    var id: String { bundleID }
  }

  /// 要问的一个 App（主线程上从 NSRunningApplication 取好的值）
  struct Candidate: Sendable {
    let bundleID: String
    let name: String
    let pid: pid_t
    let path: String
  }

  /// 一个在跑的 App 可能有菜单栏图标：普通 App 和只住在菜单栏里的（accessory）；纯后台的（各种 Web Content、XPC 服务）
  /// 建不了菜单栏图标，输入法、SystemUIServer 例外。白名单只按这些算：纯后台的进程起起落落不用跟着换名单（每换一次系统菜单栏
  /// 要重排一遍）
  @MainActor static func mayShowItems(_ app: NSRunningApplication) -> Bool {
    guard let bundle = app.bundleIdentifier else { return false }
    return app.activationPolicy != .prohibited || MenuBarSections.systemExtras.contains(bundle)
  }

  /// 在跑的、可能有菜单栏图标的 App 的 bundle id（白名单按它算）
  @MainActor static func runningBundles() -> [String] {
    NSWorkspace.shared.runningApplications.filter(mayShowItems).compactMap(\.bundleIdentifier)
  }

  /// 在跑的 App 里可能有菜单栏图标的（不问自己）。主线程调
  @MainActor static func candidates() -> [Candidate] {
    let own = ProcessInfo.processInfo.processIdentifier
    return NSWorkspace.shared.runningApplications.compactMap { app in
      guard app.processIdentifier != own, mayShowItems(app), let bundle = app.bundleIdentifier
      else { return nil }
      return Candidate(
        bundleID: bundle, name: app.localizedName ?? bundle, pid: app.processIdentifier,
        path: app.bundleURL?.path ?? "")
    }
  }

  /// 哪些在菜单栏上有图标，按名字排好
  @concurrent static func scan(_ candidates: [Candidate]) async -> [App] {
    guard AXIsProcessTrusted() else { return [] }
    let deadline = Date.now.addingTimeInterval(3)
    var found: [App] = []
    for candidate in candidates {
      guard Date.now < deadline, !Task.isCancelled else { break }
      let count = itemCount(pid: candidate.pid)
      guard count > 0 else { continue }
      found.append(
        App(
          bundleID: candidate.bundleID, name: candidate.name, pid: candidate.pid, count: count,
          outsideApplications: !MenuBarSections.isInApplications(candidate.path)))
    }
    return found.sorted { $0.name.localizedStandardCompare($1.name) == .orderedAscending }
  }

  /// 一个 App 在菜单栏上有几个图标（读不到 0）
  private static func itemCount(pid: pid_t) -> Int {
    let app = AXUIElementCreateApplication(pid)
    AXUIElementSetMessagingTimeout(app, 0.25)
    var bar: CFTypeRef?
    guard AXUIElementCopyAttributeValue(app, "AXExtrasMenuBar" as CFString, &bar) == .success,
      let bar, CFGetTypeID(bar) == AXUIElementGetTypeID()
    else { return 0 }
    AXUIElementSetMessagingTimeout(bar as! AXUIElement, 0.25)  // 超时按元素记：卡住的 App 不能等默认的 6 秒（评审 9）
    var count: CFIndex = 0
    guard
      AXUIElementGetAttributeValueCount(
        bar as! AXUIElement, kAXChildrenAttribute as CFString, &count)
        == .success
    else { return 0 }
    return count
  }

  /// 此刻有没有弹出菜单开着（菜单栏图标的菜单、App 的菜单、控制中心的面板都在 101 层）
  @MainActor static func menuIsOpen() -> Bool {
    guard
      let windows = CGWindowListCopyWindowInfo(
        [.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID)
        as? [[String: Any]]
    else { return false }
    let popUp = Int(CGWindowLevelForKey(.popUpMenuWindow))
    return windows.contains { ($0[kCGWindowLayer as String] as? Int) == popUp }
  }
}
