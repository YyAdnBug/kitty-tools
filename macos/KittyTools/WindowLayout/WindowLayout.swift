// 窗口布局（插件，2026-12-19，拍板 W1–W5、E3，PLAN §10「窗口布局」）：快捷键、菜单栏、启动器、触控板手势、鼠标键按下时，把前台 App
// 的当前窗口摆到半屏、四分之一、三分之一、最大化、居中，还原到摆之前，或挪到上一块 / 下一块屏（位置怎么算在 WindowPlacement）。
// 要「辅助功能」授权：读写别的 App 窗口的位置和大小只有这一条公开的路。都在主线程、按下才做，后台什么都不跑、不听。
// 摆法照 Rectangle（MIT）：设大小 → 设位置 → 再设一遍大小（先缩小再挪，挪到别的屏上不被屏幕边卡住；挪完再设一次，换屏后放开了的
// 限制），大小没变就只挪位置（少闪一下）；App 开着 AXEnhancedUserInterface（读屏这类辅助工具打开的）时设大小会一路动画、
// 读回来是半路的，摆之前临时关掉、摆完打开回来；
// 换屏后大小没对上再摆一遍，过 25 ms 再核一次（recheck），然后把窗口拿到最前（bringForward）；读回来大小不对（最小尺寸、固定大小）
// 就照贴着的边对齐、挪回屏里。
// 读窗口用 DockWatcher 的 0.3 s 超时；写大小位置、摆完读回来放宽到 writeTimeout（1 s：重的 App 改大小要重排版）。一下写超时就不再写
// 后面几下，所以那个 App 卡住时主线程最坏约 4 s（读 0.3 + 关增强界面 1 + 写超时 1 + 读回 1 + 开回增强界面 1）；读回来读不到不当成摆好了，
// 换屏后的再核和拿到最前也不做了。
// 「还原」的记账在 WindowRestores（纯的）：辅助功能对象按 CFEqual 认同一扇窗口。
// ponytail: 关掉了的窗口那一条留到 App 退出或被挤掉（最多 64 条，不另外挂窗口关闭的观察者）；本 App 自己在前台（设置窗、
// 全部便签）时只响一声——主线程用辅助功能问自己要等到超时（ElementFinder 踩过），要摆它们再加一条 NSWindow.setFrame 的路。
// ponytail: visibleFrame 是按下那一刻读的，程序坞跟着鼠标换屏的那一下可能还是旧的（Rectangle 另有 DockUtil 校正）；
// 真遇到摆进程序坞底下再补校正。自动隐藏时底下留一条空的那种别补：系统连 App 的大小一起限制着，校正后空隙变成上下两条
// （Rectangle #1922，27.2.1 上量的）

import AppKit
import ApplicationServices

@MainActor final class WindowLayout {
  /// 没有「辅助功能」授权时（AppDelegate 接：岛上说一声、弹系统的授权框）
  var onNeedsAccess: () -> Void = {}

  private var restores = WindowRestores<AXUIElement>()
  /// 换屏后等着再核一次、拿到最前的那一下；又摆了就不再核（框已经是新的了），照样拿到最前
  private var settling: Task<Void, Never>?
  /// 写大小位置、摆完读回来最多等多久（秒）
  static let writeTimeout: Float = 1
  /// 换屏后隔多久再核一次大小（Rectangle、Loop 都是 25 ms）
  private static let settleDelay = Duration.milliseconds(25)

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
    guard Permissions.canControlFrontmost else { return onNeedsAccess() }
    // 调度中心开着时看不见摆的是哪扇，摆了也只会弄乱它的缩略图（Rectangle #1935；只认 macOS 27，见那个文件头）
    guard !LaunchpadMissionControl.isActive() else { return fail(action, "调度中心开着") }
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
    let height = primary.frame.maxY
    let frames = screens.map(\.frame)
    let cocoa = WindowPlacement.flipped(current, primaryHeight: height)
    // 一块都不沾（窗口整个在屏外）当在主屏上
    let source = WindowPlacement.screen(containing: cocoa, in: frames) ?? 0
    var destination = source
    let target: CGRect
    switch action {
    case .layoutRestore:
      guard let saved = restores.saved(window) else { return fail(action, "这扇窗口没摆过") }
      target = WindowPlacement.restored(
        WindowPlacement.flipped(saved, primaryHeight: height), in: frames,
        visible: screens[source].visibleFrame)
      destination = WindowPlacement.screen(containing: target, in: frames) ?? source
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
    guard wanted != current else {
      if action == .layoutRestore { restores.forget(window) }
      return
    }
    // 还原不用记「摆之前」（nil）：成了就忘掉
    let before = action == .layoutRestore ? nil : restores.before(window, current: current)
    let visible = screens[destination].visibleFrame
    let acrossScreens = destination != source
    // 换到别的屏时大小限制不一样，差一点也重写
    let resize =
      acrossScreens
      ? current.size != wanted.size
      : restores.needsResize(window, current: current, wanted: wanted)
    settling?.cancel()
    let placed = Self.withEnhancedUIOff(element) {
      Self.place(
        window, at: wanted, resize: resize, visible: visible, primaryHeight: height,
        acrossScreens: acrossScreens)
    }
    if let before {
      // 读不回来（那个 App 太忙）：照要的记，下次它在那儿就接着用这一次之前的框
      restores.record(
        window, owner: pid, before: before, placed: placed ?? wanted, asked: wanted.size)
    } else if placed != nil {
      restores.forget(window)
    }
    Log.windowLayout.info(
      "\(action.rawValue)\(acrossScreens ? "（换屏）" : "")\(placed == nil ? "，读不回来" : "")")
    // 那个 App 卡住了（读不回来）就到此为止，别再等它
    guard acrossScreens, placed != nil else { return }
    settling = Task {
      try? await Task.sleep(for: Self.settleDelay)
      if !Task.isCancelled {
        let settled = Self.withEnhancedUIOff(element) {
          Self.recheck(window, at: wanted, visible: visible, primaryHeight: height)
        }
        guard let settled else { return }
        if let before {
          restores.record(
            window, owner: pid, before: before, placed: settled, asked: wanted.size)
        }
      }
      Self.bringForward(window, of: app)
    }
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

  /// 摆到 wanted（辅助功能坐标；resize：大小要不要写），交回摆完读回来的框（写超时、读不回来是 nil，不当成摆好了）：换屏后大小没对上再摆一遍；
  /// 还不对（最小尺寸、固定大小）就照贴边对齐、挪回 visible（目标屏的可用区域，Cocoa 坐标）里
  private static func place(
    _ window: AXUIElement, at wanted: CGRect, resize: Bool, visible: CGRect,
    primaryHeight: CGFloat, acrossScreens: Bool
  ) -> CGRect? {
    guard setFrame(window, wanted, resize: resize),
      var actual = frame(of: window, timeout: writeTimeout)
    else { return nil }
    if acrossScreens, !WindowPlacement.sizeMatches(actual, wanted) {
      guard setFrame(window, wanted, resize: true),
        let again = frame(of: window, timeout: writeTimeout)
      else { return nil }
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

  /// 换屏后过一会儿再核一次大小：系统把窗口的大小限制在它当时算在的那块屏里（27.3 实测），刚挪过去时可能还按旧屏算，读回来却已经
  /// 是要的大小（Loop #1148、Rectangle 的 crossDisplayRetries）。没对上时先只写大小：写得进去才整个重摆；写不进去的是最小尺寸、
  /// 固定大小，已经对齐好了，别再挪出去又挪回来。交回最后的框，读不回来是 nil
  private static func recheck(
    _ window: AXUIElement, at wanted: CGRect, visible: CGRect, primaryHeight: CGFloat
  ) -> CGRect? {
    guard let now = frame(of: window, timeout: writeTimeout) else { return nil }
    guard !WindowPlacement.sizeMatches(now, wanted) else { return now }
    guard set(window, kAXSizeAttribute, wanted.size),
      let tried = frame(of: window, timeout: writeTimeout)
    else { return nil }
    guard tried.size != now.size else { return tried }
    return place(
      window, at: wanted, resize: true, visible: visible, primaryHeight: primaryHeight,
      acrossScreens: false)
  }

  /// 换屏后把那扇窗口拿到最前：那块屏正开着全屏 App 时，窗口落在它后面的桌面上，像是不见了，键盘也跟丢（Rectangle #120 / #255）。
  /// 同切窗口的 DockWindows.focus：本 App 从不在前台，公开的 activate 常被驳回，先走窗口服务器那条
  private static func bringForward(_ window: AXUIElement, of app: NSRunningApplication) {
    let fronted = WindowServer.windowID(of: window).map {
      WindowServer.bringToFront(pid: app.processIdentifier, window: $0)
    }
    if fronted != true { app.activate() }
    _ = write(window, kAXMainAttribute, kCFBooleanTrue)
    AXUIElementPerformAction(window, kAXRaiseAction as CFString)
  }

  /// 大小、位置、再大小（Rectangle 的 setFrame）；resize 是 false 就只写位置（写同样的大小有的 App 也重排版、闪一下，
  /// Rectangle #1899）。有一下超时（那个 App 卡住了）就不再写后面的，交回 false
  private static func setFrame(_ window: AXUIElement, _ frame: CGRect, resize: Bool) -> Bool {
    guard resize else { return set(window, kAXPositionAttribute, frame.origin) }
    return set(window, kAXSizeAttribute, frame.size)
      && set(window, kAXPositionAttribute, frame.origin)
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
