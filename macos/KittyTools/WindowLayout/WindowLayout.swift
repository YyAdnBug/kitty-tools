// 窗口布局（插件，2026-12-19，拍板 W1–W5、E3，PLAN §10「窗口布局」）：快捷键、菜单栏、启动器、触控板手势、鼠标键按下时，把前台 App
// 的当前窗口摆到半屏、四分之一、三分之一、最大化、居中，还原到摆之前，或挪到上一块 / 下一块屏（位置怎么算在 WindowPlacement）。
// 要「辅助功能」授权：读写别的 App 窗口的位置和大小只有这一条公开的路。都在主线程、按下才做，后台什么都不跑、不听。
// 摆法照 Rectangle（MIT）：设大小 → 设位置 → 再设一遍大小（先缩小再挪，挪到别的屏上不被屏幕边卡住；挪完再设一次，换屏后放开了的
// 限制）；App 开着 AXEnhancedUserInterface（读屏这类辅助工具打开的）时设大小会一路动画、读回来是半路的，摆之前临时关掉、摆完打开回来；
// 换屏后大小没对上再摆一遍；读回来大小不对（最小尺寸、固定大小）就照贴着的边对齐、挪回屏里。
// 读窗口用 DockWatcher 的 0.3 s 超时；写大小位置、摆完读回来放宽到 writeTimeout（1 s：重的 App 改大小要重排版）。一下写超时就不再写
// 后面几下，所以那个 App 卡住时主线程最坏约 4 s（读 0.3 + 关增强界面 1 + 写超时 1 + 读回 1 + 开回增强界面 1）；读回来读不到不当成摆好了。
// 「还原」的记账在 WindowRestores（纯的）：辅助功能对象按 CFEqual 认同一扇窗口。
// ponytail: 关掉了的窗口那一条留到 App 退出或被挤掉（最多 64 条，不另外挂窗口关闭的观察者）；本 App 自己在前台（设置窗、
// 全部便签）时只响一声——主线程用辅助功能问自己要等到超时（ElementFinder 踩过），要摆它们再加一条 NSWindow.setFrame 的路。
// ponytail: visibleFrame 是按下那一刻读的，程序坞跟着鼠标换屏的那一下可能还是旧的（Rectangle 另有 DockUtil 校正）；
// 真遇到摆进程序坞底下再补校正

import AppKit
import ApplicationServices

@MainActor final class WindowLayout {
  /// 没有「辅助功能」授权时（AppDelegate 接：岛上说一声、弹系统的授权框）
  var onNeedsAccess: () -> Void = {}

  private var restores = WindowRestores<AXUIElement>()
  /// 写大小位置、摆完读回来最多等多久（秒）
  static let writeTimeout: Float = 1

  /// 插件移除时
  func forgetAll() { restores.forgetAll() }

  /// 常见的别的摆窗口工具（2026-12-19 审查：全局快捷键是非独占注册，同一个组合两边都会响）。按 bundle id 认：
  /// Rectangle（它自己的工程）、Rectangle Pro，和 Rectangle 自己认的那几个（Spectacle、Magnet、BetterSnapTool、Moom）。
  /// 界面上不写名字（mac-native §8）
  static let otherManagers: Set<String> = [
    "com.knollsoft.Rectangle", "com.knollsoft.Hookshot", "com.divisiblebyzero.Spectacle",
    "com.crowdcafe.windowmagnet", "com.hegenberg.BetterSnapTool", "com.manytricks.Moom",
  ]

  /// 这些 App 里有没有别的摆窗口工具（纯的，单测）
  static func otherManagerRunning(in bundleIDs: [String?]) -> Bool {
    bundleIDs.contains { $0.map(otherManagers.contains) == true }
  }

  /// 此刻有没有别的摆窗口工具在跑（设置页、介绍页那一行橙字；打开页面、设置窗重新当 key 时看一次）
  static var otherManagerRunning: Bool {
    otherManagerRunning(in: NSWorkspace.shared.runningApplications.map(\.bundleIdentifier))
  }

  func perform(_ action: HotKeyAction) {
    guard Permissions.isAccessibilityTrusted else { return onNeedsAccess() }
    let screens = NSScreen.screens
    guard let primary = screens.first, let app = NSWorkspace.shared.frontmostApplication,
      app.processIdentifier != ProcessInfo.processInfo.processIdentifier
    else { return fail(action, "前台没有别的 App") }
    let pid = app.processIdentifier
    let element = AXUIElementCreateApplication(pid)
    guard let window = Self.focusedWindow(of: element), let current = Self.frame(of: window) else {
      return fail(action, "读不到前台窗口")
    }
    // 全屏的窗口在自己的桌面上，挪不动也不该挪
    guard DockWatcher.value(window, "AXFullScreen") as? Bool != true else {
      return fail(action, "全屏的窗口")
    }
    restores.forget { NSRunningApplication(processIdentifier: $0) == nil }
    if action == .layoutRestore {
      guard let before = restores.restore(window) else { return fail(action, "这扇窗口没摆过") }
      Self.withEnhancedUIOff(element) { _ = Self.setFrame(window, before) }
      return Log.windowLayout.info("还原")
    }
    let height = primary.frame.maxY
    let frames = screens.map(\.frame)
    let cocoa = WindowPlacement.flipped(current, primaryHeight: height)
    // 一块都不沾（窗口整个在屏外）当在主屏上
    let source = WindowPlacement.screen(containing: cocoa, in: frames) ?? 0
    var destination = source
    let target: CGRect
    switch action {
    case .layoutPreviousDisplay, .layoutNextDisplay:
      guard
        let next = WindowPlacement.neighbor(
          of: source, in: frames, next: action == .layoutNextDisplay)
      else { return fail(action, "只有一块屏") }
      destination = next
      target = WindowPlacement.transferred(
        cocoa, from: screens[source].visibleFrame, to: screens[next].visibleFrame)
    default:
      guard
        let frame = WindowPlacement.frame(
          for: action, in: screens[source].visibleFrame, window: cocoa)
      else { return fail(action, "不是窗口布局的动作") }
      target = frame
    }
    let wanted = WindowPlacement.flipped(target, primaryHeight: height)
    guard wanted != current else { return }
    let before = restores.before(window, current: current)
    let placed = Self.withEnhancedUIOff(element) {
      Self.place(
        window, at: wanted, visible: screens[destination].visibleFrame, primaryHeight: height,
        acrossScreens: destination != source)
    }
    // 读不回来（那个 App 太忙）：照要的记，下次它在那儿就接着用这一次之前的框
    restores.record(window, owner: pid, before: before, placed: placed ?? wanted)
    Log.windowLayout.info(
      "\(action.rawValue)\(destination != source ? "（换屏）" : "")\(placed == nil ? "，读不回来" : "")")
  }

  private func fail(_ action: HotKeyAction, _ reason: String) {
    Log.windowLayout.info("\(action.rawValue) 没摆：\(reason)")
    NSSound.beep()
  }

  // MARK: 辅助功能

  /// App 的当前窗口：焦点所在的那扇，没有就第一扇；表单（AXSheet）不摆
  private static func focusedWindow(of app: AXUIElement) -> AXUIElement? {
    let found =
      DockWatcher.value(app, kAXFocusedWindowAttribute)
      ?? (DockWatcher.value(app, kAXWindowsAttribute) as? [AnyObject])?.first
    guard let found, CFGetTypeID(found) == AXUIElementGetTypeID() else { return nil }
    let window = found as! AXUIElement
    return DockWatcher.value(window, kAXRoleAttribute) as? String == kAXSheetRole ? nil : window
  }

  /// 窗口的框（辅助功能坐标）；timeout：摆完读回来时放宽
  private static func frame(
    of window: AXUIElement, timeout: Float = DockWatcher.messagingTimeout
  ) -> CGRect? {
    guard let origin = DockWatcher.point(window, kAXPositionAttribute, timeout: timeout),
      let size = DockWatcher.size(window, kAXSizeAttribute, timeout: timeout)
    else { return nil }
    return CGRect(origin: origin, size: size)
  }

  /// 摆到 wanted（辅助功能坐标），交回摆完读回来的框（写超时、读不回来是 nil，不当成摆好了）：换屏后大小没对上再摆一遍；
  /// 还不对（最小尺寸、固定大小）就照贴边对齐、挪回 visible（目标屏的可用区域，Cocoa 坐标）里
  private static func place(
    _ window: AXUIElement, at wanted: CGRect, visible: CGRect, primaryHeight: CGFloat,
    acrossScreens: Bool
  ) -> CGRect? {
    guard setFrame(window, wanted), var actual = frame(of: window, timeout: writeTimeout) else {
      return nil
    }
    if acrossScreens, !WindowPlacement.sizeMatches(actual, wanted) {
      guard setFrame(window, wanted), let again = frame(of: window, timeout: writeTimeout) else {
        return nil
      }
      actual = again
    }
    guard !WindowPlacement.sizeMatches(actual, wanted) else { return actual }
    let settled = WindowPlacement.flipped(
      WindowPlacement.settled(
        WindowPlacement.flipped(actual, primaryHeight: primaryHeight),
        target: WindowPlacement.flipped(wanted, primaryHeight: primaryHeight), visible: visible),
      primaryHeight: primaryHeight)
    guard settled.origin != actual.origin else { return actual }
    guard set(window, kAXPositionAttribute, settled.origin) else { return nil }
    return frame(of: window, timeout: writeTimeout)
  }

  /// 大小、位置、再大小（Rectangle 的 setFrame）；有一下超时（那个 App 卡住了）就不再写后面的，交回 false
  private static func setFrame(_ window: AXUIElement, _ frame: CGRect) -> Bool {
    set(window, kAXSizeAttribute, frame.size) && set(window, kAXPositionAttribute, frame.origin)
      && set(window, kAXSizeAttribute, frame.size)
  }

  /// 写一下：超时（cannotComplete）是 false；别的失败（这扇窗口不让改大小）算写过了，读回来再对齐
  private static func set(_ window: AXUIElement, _ attribute: String, _ point: CGPoint) -> Bool {
    var point = point
    guard let value = AXValueCreate(.cgPoint, &point) else { return true }
    return write(window, attribute, value)
  }

  private static func set(_ window: AXUIElement, _ attribute: String, _ size: CGSize) -> Bool {
    var size = size
    guard let value = AXValueCreate(.cgSize, &size) else { return true }
    return write(window, attribute, value)
  }

  private static func write(_ element: AXUIElement, _ attribute: String, _ value: CFTypeRef)
    -> Bool
  {
    AXUIElementSetMessagingTimeout(element, writeTimeout)
    return AXUIElementSetAttributeValue(element, attribute as CFString, value) != .cannotComplete
  }

  /// App 开着 AXEnhancedUserInterface 时先关掉、做完打开回来（开着时设大小会一路动画，读回来是半路的）
  private static func withEnhancedUIOff<T>(_ app: AXUIElement, _ body: () -> T) -> T {
    let attribute = "AXEnhancedUserInterface"
    let enhanced = DockWatcher.value(app, attribute) as? Bool == true
    if enhanced { _ = write(app, attribute, kCFBooleanFalse) }
    defer { if enhanced { _ = write(app, attribute, kCFBooleanTrue) } }
    return body()
  }
}
