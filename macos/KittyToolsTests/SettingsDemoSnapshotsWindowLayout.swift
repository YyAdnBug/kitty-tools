// 窗口布局插件（2026-12-19）的截图自检：设置页
// （辅助功能没给 / 给了）和介绍页各拍一整页。偏好放临时域（用完删）。键帽照测试宿主（= Dev 版）现在设的键读，没设时是问号。英文加 -testLanguage en -testRegion US。
// 几秒，图以 window-layout- 开头：-only-testing:'KittyToolsTests/SnapshotProbeTests/windowLayout()'

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

extension SnapshotProbeTests {
  @Test(.enabled(if: directory != nil)) func windowLayout() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    // 添加着（设置页）、没添加（介绍页）各一份临时偏好
    let added = "kitty-snapshot-window-layout-\(UUID().uuidString)"
    let absent = "kitty-snapshot-window-layout-off-\(UUID().uuidString)"
    let defaults = try #require(UserDefaults(suiteName: added))
    let notAdded = try #require(UserDefaults(suiteName: absent))
    defer {
      defaults.removePersistentDomain(forName: added)
      notAdded.removePersistentDomain(forName: absent)
    }
    defaults.set(true, forKey: Feature.windowLayout.prefsKey)
    notAdded.set(false, forKey: Feature.windowLayout.prefsKey)

    // MARK: 整页
    let navigation = SettingsNavigation(defaults: nil)
    let pages: [(String, AnyView, CGFloat, UserDefaults)] = [
      (
        "window-layout-page", AnyView(WindowLayoutTab(trusted: false, fixed: (false, false))), 760,
        defaults
      ),
      (
        "window-layout-page-granted",
        AnyView(WindowLayoutTab(trusted: true, fixed: (false, false))), 640, defaults
      ),
      // 别的摆窗口工具在跑、旁白开着：「快捷键 ›」下面那两行
      (
        "window-layout-page-notes", AnyView(WindowLayoutTab(trusted: true, fixed: (true, true))),
        700, defaults
      ),
      (
        "window-layout-intro",
        AnyView(
          NavigationStack {
            PluginIntroPage(plugin: .windowLayout, granted: { _ in false })
          }), 1500, notAdded
      ),
    ]
    for (name, view, height, prefs) in pages {
      for dark in [false, true] {
        try snapshot(
          view.defaultAppStorage(prefs).environment(navigation),
          size: NSSize(width: 640, height: height), dark: dark,
          to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }
  }
}
