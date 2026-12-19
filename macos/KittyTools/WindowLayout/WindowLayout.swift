// 窗口布局（插件，2026-12-19，拍板 W1–W5、E3，PLAN §10「窗口布局」）：快捷键、菜单栏、启动器、触控板手势、鼠标键按下时，把前台 App
// 的当前窗口摆到半屏、四分之一、三分之一、最大化、居中，还原到摆之前，或挪到上一块 / 下一块屏（位置怎么算在 WindowPlacement）。
// 要「辅助功能」授权：读写别的 App 窗口的位置和大小只有这一条公开的路。都在主线程、按下才做，后台什么都不跑、不听。
// 摆法照 Rectangle（MIT）：设大小 → 设位置 → 再设一遍大小（先缩小再挪，挪到别的屏上不被屏幕边卡住；挪完再设一次，换屏后放开了的
// 限制）；App 开着 AXEnhancedUserInterface（读屏这类辅助工具打开的）时设大小会一路动画、读回来是半路的，摆之前临时关掉、摆完打开回来；
// 换屏后大小没对上再摆一遍；读回来大小不对（最小尺寸、固定大小）就照贴着的边对齐、挪回屏里。
// 「还原」按窗口记摆之前的框（辅助功能对象按 CFEqual 认同一扇）：第一次摆之前那一下；窗口被手动挪过（现在的框和上次摆完读回来的
// 不一样）就重记；还原一次就忘掉。App 退了的扔掉，最多记 maxRemembered 扇，插件移除时全忘。
// ponytail: 关掉了的窗口那一条留到 App 退出或被挤掉（最多 64 条，不另外挂窗口关闭的观察者）；本 App 自己在前台（设置窗、
// 全部便签）时只响一声——主线程用辅助功能问自己要等到超时（ElementFinder 踩过），要摆它们再加一条 NSWindow.setFrame 的路。

import AppKit
import ApplicationServices

@MainActor final class WindowLayout {
  /// 没有「辅助功能」授权时（AppDelegate 接：岛上说一声、弹系统的授权框）
  var onNeedsAccess: () -> Void = {}

  /// 一扇窗口摆之前的样子（辅助功能坐标）
  private struct Memory {
    let window: AXUIElement
    let pid: pid_t
    let before: CGRect
    /// 上次摆完读回来的框：现在的框和它不一样 = 被手动挪过
    let placed: CGRect
  }

  /// 按摆的先后，最近的在后面
  private var memories: [Memory] = []
  static let maxRemembered = 64

  /// 插件移除时
  func forgetAll() { memories = [] }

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
    memories.removeAll { NSRunningApplication(processIdentifier: $0.pid) == nil }
    let remembered = memories.firstIndex { $0.window == window }
    if action == .layoutRestore {
      guard let remembered else { return fail(action, "这扇窗口没摆过") }
      let before = memories.remove(at: remembered).before
      Self.withEnhancedUIOff(element) { Self.setFrame(window, before) }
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
    // 上次摆完以后没动过：接着用最早那一次之前的框（左半屏再右半屏，还原回到两次之前）
    let before = remembered.flatMap { memories[$0].placed == current ? memories[$0].before : nil }
    if let remembered { memories.remove(at: remembered) }
    let placed = Self.withEnhancedUIOff(element) {
      Self.place(
        window, at: wanted, visible: screens[destination].visibleFrame, primaryHeight: height,
        acrossScreens: destination != source)
    }
    memories.append(Memory(window: window, pid: pid, before: before ?? current, placed: placed))
    if memories.count > Self.maxRemembered { memories.removeFirst() }
    Log.windowLayout.info("\(action.rawValue)\(destination != source ? "（换屏）" : "")")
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

  /// 窗口的框（辅助功能坐标）
  private static func frame(of window: AXUIElement) -> CGRect? {
    guard let origin = DockWatcher.point(window, kAXPositionAttribute),
      let size = DockWatcher.size(window, kAXSizeAttribute)
    else { return nil }
    return CGRect(origin: origin, size: size)
  }

  /// 摆到 wanted（辅助功能坐标），交回摆完读回来的框：换屏后大小没对上再摆一遍；还不对（最小尺寸、固定大小）就照贴边对齐、挪回
  /// visible（目标屏的可用区域，Cocoa 坐标）里
  private static func place(
    _ window: AXUIElement, at wanted: CGRect, visible: CGRect, primaryHeight: CGFloat,
    acrossScreens: Bool
  ) -> CGRect {
    setFrame(window, wanted)
    var actual = frame(of: window) ?? wanted
    if acrossScreens, !WindowPlacement.sizeMatches(actual, wanted) {
      setFrame(window, wanted)
      actual = frame(of: window) ?? wanted
    }
    guard !WindowPlacement.sizeMatches(actual, wanted) else { return actual }
    let settled = WindowPlacement.flipped(
      WindowPlacement.settled(
        WindowPlacement.flipped(actual, primaryHeight: primaryHeight),
        target: WindowPlacement.flipped(wanted, primaryHeight: primaryHeight), visible: visible),
      primaryHeight: primaryHeight)
    guard settled.origin != actual.origin else { return actual }
    set(window, kAXPositionAttribute, settled.origin)
    return frame(of: window) ?? settled
  }

  /// 大小、位置、再大小（Rectangle 的 setFrame）
  private static func setFrame(_ window: AXUIElement, _ frame: CGRect) {
    set(window, kAXSizeAttribute, frame.size)
    set(window, kAXPositionAttribute, frame.origin)
    set(window, kAXSizeAttribute, frame.size)
  }

  private static func set(_ window: AXUIElement, _ attribute: String, _ point: CGPoint) {
    var point = point
    guard let value = AXValueCreate(.cgPoint, &point) else { return }
    AXUIElementSetAttributeValue(window, attribute as CFString, value)
  }

  private static func set(_ window: AXUIElement, _ attribute: String, _ size: CGSize) {
    var size = size
    guard let value = AXValueCreate(.cgSize, &size) else { return }
    AXUIElementSetAttributeValue(window, attribute as CFString, value)
  }

  /// App 开着 AXEnhancedUserInterface 时先关掉、做完打开回来（开着时设大小会一路动画，读回来是半路的）
  private static func withEnhancedUIOff<T>(_ app: AXUIElement, _ body: () -> T) -> T {
    let attribute = "AXEnhancedUserInterface" as CFString
    let enhanced = DockWatcher.value(app, attribute as String) as? Bool == true
    if enhanced { AXUIElementSetAttributeValue(app, attribute, kCFBooleanFalse) }
    defer { if enhanced { AXUIElementSetAttributeValue(app, attribute, kCFBooleanTrue) } }
    return body()
  }
}
