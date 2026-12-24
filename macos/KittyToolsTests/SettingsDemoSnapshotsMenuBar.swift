// 「设置的演示」第 6 批（菜单栏收纳、快捷键、关于）留下的截图自检：菜单栏收纳的四排缩略图（新出现的图标、面板布局、面板位置、
// 图标间距，0.11.1 起都在「高级…」里）连整页一起拍，浅深各一张；快捷键页、关于页各拍一整页。「高级…」ⓘ 里的小舞台 2026-12-21 删了。
// 偏好一律放临时域（用完删），不碰 Dev 版的偏好。
// 用法：TEST_RUNNER_KITTY_SNAPSHOT_DIR=<目录> xcodebuild … test -only-testing:'KittyToolsTests/SnapshotProbeTests/settingsDemosMenuBar()'
// 图以 b6- 开头。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

extension SnapshotProbeTests {
  @Test(.enabled(if: directory != nil)) func settingsDemosMenuBar() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    var suites: [(name: String, defaults: UserDefaults)] = []
    defer { for suite in suites { suite.defaults.removePersistentDomain(forName: suite.name) } }
    func prefs(_ values: [String: Any]) throws -> UserDefaults {
      let name = "kitty-snapshot-b6-\(UUID().uuidString)"
      let defaults = try #require(UserDefaults(suiteName: name))
      suites.append((name, defaults))
      for (key, value) in values { defaults.set(value, forKey: key) }
      return defaults
    }

    let usual = try prefs([:])

    // MARK: 菜单栏收纳整页（三排布局、「高级…」画在页里：四排缩略图、各行的 ⓘ）
    let page = try prefs([
      Feature.menuBarTidy.prefsKey: true,
      Prefs.menuBarTidyNewApps: MenuBarSections.NewApps.ask.rawValue,
      Prefs.menuBarTidyGrid: true,
    ])
    let tidy = MenuBarTidy(defaults: page)
    tidy.apps = [
      .init(
        bundleID: "io.clash.verge", name: "Clash Verge", pid: -1, count: 1,
        outsideApplications: false),
      .init(
        bundleID: "com.example.weather", name: "Weather", pid: -1, count: 1,
        outsideApplications: false),
      .init(
        bundleID: "com.example.notes", name: "Notes", pid: -1, count: 2,
        outsideApplications: false),
    ]
    tidy.sections = ["io.clash.verge": .hidden, "com.example.weather": .hidden]
    for dark in [false, true] {
      // 深色那张关掉小箭头：「面板位置」的说明换成挂在 Kitty 图标下面
      page.set(!dark, forKey: Prefs.menuBarTidyChevron)
      try snapshot(
        MenuBarTidyTab(tidy: tidy, trusted: true).settingsDefaults(page),
        size: NSSize(width: 640, height: 1100), dark: dark,
        to: "\(out)/b6-menubar-page\(dark ? "-dark" : "").png")
      try snapshot(
        MenuBarTidyTab(tidy: tidy, trusted: true, drawsAdvanced: true, advancedHeight: 2900)
          .settingsDefaults(page),
        size: NSSize(width: 640, height: 2900), dark: dark,
        to: "\(out)/b6-menubar-advanced\(dark ? "-dark" : "").png")
    }

    // MARK: 快捷键页、关于页（整页）
    for dark in [false, true] {
      try snapshot(
        HotkeysTab(center: HotKeyCenter()).settingsDefaults(usual),
        size: NSSize(width: 640, height: 900), dark: dark,
        to: "\(out)/b6-hotkeys-page\(dark ? "-dark" : "").png")
    }

    for dark in [false, true] {
      try snapshot(
        AboutTab(updater: Updater()).settingsDefaults(usual),
        size: NSSize(width: 640, height: 620), dark: dark,
        to: "\(out)/b6-about-page\(dark ? "-dark" : "").png")
    }
  }
}
