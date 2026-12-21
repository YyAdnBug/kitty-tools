// 「设置的演示」第 2 批（剪贴板、片段、启动器）留下的截图自检：三页整页和「高级…」、网页搜索、命令和别名、新建脚本的小表单
// （功能开着；ⓘ 里的小舞台和新建脚本里那块预览 2026-12-21 删了）。浅 / 深各一张，英文加 -testLanguage en -testRegion US；
// 几十秒，图以 settings-demo-page- 开头：
// -only-testing:'KittyToolsTests/SnapshotProbeTests/settingsDemosClipboard()'。偏好全在临时偏好域里，不碰 Dev 版的。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

extension SnapshotProbeTests {
  @Test(.enabled(if: directory != nil)) func settingsDemosClipboard() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    var suites: [String] = []
    defer {
      for name in suites { UserDefaults(suiteName: name)?.removePersistentDomain(forName: name) }
    }
    func prefs(_ values: [String: Any]) throws -> UserDefaults {
      let name = "kitty-snapshot-demo-clipboard-\(UUID().uuidString)"
      let defaults = try #require(UserDefaults(suiteName: name))
      suites.append(name)
      // 页面的功能开关设成开（整页不灰）
      for feature in [Feature.clipboard, .snippets, .launcher] {
        defaults.set(true, forKey: feature.prefsKey)
      }
      for (key, value) in values { defaults.set(value, forKey: key) }
      return defaults
    }

    let usual = try prefs([:])
    let other = try prefs([
      Prefs.clipboardListTabs: true, Prefs.clipboardPasteOnClick: true,
      Prefs.clipboardPastePlain: true, Prefs.clipboardBlockSensitive: false,
      Prefs.clipboardRetentionDays: 0, Prefs.clipboardImageBudgetMB: 0,
      Prefs.clipboardClearOnLock: true,
    ])

    // 整页（功能开着）：剪贴板（收藏标签开着）和它的「高级…」、启动器和脚本命令子页、「高级…」、片段「高级…」、
    // 网页搜索页和一条的详情页、命令和别名页、新建脚本的小表单
    let dir = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)
    try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: dir) }
    let store = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: dir))
    let navigation = SettingsNavigation(defaults: nil)  // 换页不写用户的偏好
    let engines = try prefs([:])
    engines.set(
      SearchEngineDetail.encode(WebSearch.defaults), forKey: Prefs.launcherWebSearchEngines)
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      try snapshot(
        ClipboardTab(store: store).defaultAppStorage(other), size: NSSize(width: 640, height: 1300),
        dark: dark, to: "\(out)/settings-demo-page-clipboard\(suffix).png")
      try snapshot(
        ClipboardTab(store: store, drawsAdvanced: true).defaultAppStorage(usual),
        size: NSSize(width: 480, height: 480), dark: dark,
        to: "\(out)/settings-demo-page-clipboard-advanced\(suffix).png")
      navigation.path = []
      try snapshot(
        LauncherTab().defaultAppStorage(engines).environment(navigation),
        size: NSSize(width: 590, height: 1300), dark: dark,
        to: "\(out)/settings-demo-page-launcher\(suffix).png")
      navigation.path = [SettingsSubpage.launcherScripts.route]
      try snapshot(
        LauncherTab().defaultAppStorage(engines).environment(navigation),
        size: NSSize(width: 590, height: 900), dark: dark,
        to: "\(out)/settings-demo-page-launcher-scripts\(suffix).png")
      navigation.path = []
      try snapshot(
        LauncherTab(drawsAdvanced: true).defaultAppStorage(engines).environment(navigation),
        size: NSSize(width: 480, height: 480), dark: dark,
        to: "\(out)/settings-demo-page-launcher-advanced\(suffix).png")
      // 片段页（2026-12-21 起是插件：最下面多「关于这个插件」）
      try snapshot(
        SnippetsTab(store: store).defaultAppStorage(usual),
        size: NSSize(width: 590, height: 760), dark: dark,
        to: "\(out)/settings-demo-page-snippets\(suffix).png")
      try snapshot(
        SnippetsTab(store: store, drawsAdvanced: true).defaultAppStorage(usual),
        size: NSSize(width: 480, height: 480), dark: dark,
        to: "\(out)/settings-demo-page-snippets-advanced\(suffix).png")
      try snapshot(
        NavigationStack { WebSearchPage() }.defaultAppStorage(engines).environment(navigation),
        size: NSSize(width: 590, height: 760), dark: dark,
        to: "\(out)/settings-demo-page-websearch\(suffix).png")
      try snapshot(
        SearchEngineDetail(id: "bing").defaultAppStorage(engines),
        size: NSSize(width: 590, height: 400), dark: dark,
        to: "\(out)/settings-demo-page-websearch-detail\(suffix).png")
      try snapshot(
        NavigationStack { LauncherCommandsPage(library: nil) }.defaultAppStorage(engines),
        size: NSSize(width: 590, height: 600), dark: dark,
        to: "\(out)/settings-demo-page-commands\(suffix).png")
      try snapshot(
        NewScriptSheet(created: { _ in }, cancel: {}), size: NSSize(width: 420, height: 400),
        dark: dark, to: "\(out)/settings-demo-page-new-script\(suffix).png")
    }
  }
}
