// 截完一键贴进 App（2026-12-30）：截图工具栏上的「贴进 App」= 拷贝 + 切到那个 App + 替用户按 ⌘V。
// 第一次点先选（▾ 里列着：贴过的在前，再是屏幕上从前到后的窗口是谁的，最后是别的开着的 App），选过就记住：
// 钮换成那个 App 的图标，以后点一下直接贴。没有设置、不记你用过哪些 App：只存自己贴过的那几个（Prefs.screenshotPasteApps）。
// 贴之前认准了才按：那个 App 真到了前台、有接键盘的窗口、剪贴板还是这张图；等不到就只留在剪贴板里，岛上说一声。

import AppKit

enum ShotPaste {
  /// 菜单里最多列几个、最多记几个贴过的
  static let listed = 8
  static let remembered = 5

  /// 菜单的顺序：贴过的（还开着的）→ 屏幕上的窗口从前到后 → 别的开着的。纯函数，配单测
  static func order(remembered: [String], onScreen: [String], running: [String]) -> [String] {
    let open = Set(running)
    var seen = Set<String>()
    return Array(
      (remembered + onScreen + running).filter { open.contains($0) && seen.insert($0).inserted }
        .prefix(listed))
  }

  /// 能贴的 App：有程序坞图标的，去掉本 App 和访达（往访达里贴图是没反应的，存储就是干这个的）
  private static var running: [NSRunningApplication] {
    NSWorkspace.shared.runningApplications.filter {
      $0.activationPolicy == .regular && !$0.isTerminated && $0.bundleURL != nil
        && $0.bundleIdentifier != Bundle.main.bundleIdentifier
        && $0.bundleIdentifier != "com.apple.finder"
    }
  }

  private static func stored(in defaults: UserDefaults) -> [String] {
    defaults.stringArray(forKey: Prefs.screenshotPasteApps) ?? []
  }

  /// 菜单里列的。owners：冻结那一刻屏幕上的窗口是哪些进程的，从前到后
  static func targets(owners: [pid_t], in defaults: UserDefaults) -> [NSRunningApplication] {
    let running = running
    let onScreen = owners.compactMap { pid in
      running.first { $0.processIdentifier == pid }?.bundleIdentifier
    }
    return order(
      remembered: stored(in: defaults), onScreen: onScreen,
      running: running.compactMap(\.bundleIdentifier)
    ).compactMap { id in running.first { $0.bundleIdentifier == id } }
  }

  /// 点一下就贴的那个：上次贴过、还开着的
  static func preferred(in defaults: UserDefaults) -> NSRunningApplication? {
    let running = running
    return stored(in: defaults).firstNonNil { id in running.first { $0.bundleIdentifier == id } }
  }

  static func remember(_ id: String, in defaults: UserDefaults) {
    let others = stored(in: defaults).filter { $0 != id }
    defaults.set(Array(([id] + others).prefix(remembered)), forKey: Prefs.screenshotPasteApps)
  }

  enum Outcome {
    case pasted
    /// 没有辅助功能授权：切过去了，⌘V 要自己按
    case noPermission
    /// 没等到它能接键盘（窗口没出来、又切走了、剪贴板换了别的）
    case notReady
  }

  /// 剪贴板已经写好了：切到它、等它接得了键盘，按 ⌘V。
  /// ponytail: 只等到它有接键盘的窗口，不管光标在不在输入框里（聊天 App 切回来时一般就在上次那个输入框）；
  /// 有人反馈贴不进去再加「读焦点元素是不是输入框」
  static func paste(into id: String) async -> Outcome {
    guard let app = running.first(where: { $0.bundleIdentifier == id }), let url = app.bundleURL
    else { return .notReady }
    let written = NSPasteboard.general.changeCount
    HoverKeyPanel.releaseAll()  // 停在晾衣绳的卡片上时键盘在它那儿，⌘V 别落到卡片上
    // 同点它的程序坞图标：最小化、关掉的窗口会回来；从不激活的本 App 调 activate 会被系统驳回（SecureInputRelease 实测）
    let configuration = NSWorkspace.OpenConfiguration()
    configuration.addsToRecentItems = false
    _ = try? await NSWorkspace.shared.openApplication(at: url, configuration: configuration)
    guard Permissions.canControl(app) else { return .noPermission }
    let deadline = ContinuousClock.now + .seconds(2)
    var ready = 0
    while ContinuousClock.now < deadline {
      let isUp =
        NSWorkspace.shared.frontmostApplication?.bundleIdentifier == id && NSApp.keyWindow == nil
        && DockWindows.hasFocusedWindow(app)
      ready = isUp ? ready + 1 : 0
      // 连着三次都对才按：刚切过来的那一下，前台已经是它、键盘可能还没到
      if ready == 3 {
        guard NSPasteboard.general.changeCount == written else { return .notReady }
        return Paster.pasteToFrontmost() ? .pasted : .noPermission
      }
      try? await Task.sleep(for: .milliseconds(40))
    }
    return .notReady
  }
}
