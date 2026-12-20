// 「设置的演示」第 6 批（菜单栏收纳、快捷键、关于）的截图自检：菜单栏收纳的四排缩略图（新出现的图标、面板布局、快捷键打开的面板、
// 图标间距，0.11.1 起都在「高级…」里）连整页一起拍，「高级…」里开关和过程的 ⓘ 弹出框另拍一张（b6-menubar-popovers），
// 浅深各一张；快捷键页、关于页各拍一整页。页头的舞台 2026-12-18 改成右边的演示窗格（截图在 SettingsPaneSnapshots*.swift），
// 原来那几张舞台图删了。偏好一律放临时域（用完删），不碰 Dev 版的偏好。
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

    // MARK: 菜单栏收纳「高级…」里的行：ⓘ 弹出框里的小舞台（MenuBarTidyDemo），两列
    let usual = try prefs([:])
    let on = try prefs([Prefs.menuBarTidyCollapseOnSwitch: true])
    let off = try prefs([
      Prefs.menuBarTidySystemRelease: false, Prefs.menuBarTidyRemembersMenus: false,
      Prefs.menuBarTidyShowNewApps: false, Prefs.menuBarTidyPresentAuto: false,
    ])
    let switching = try prefs([Prefs.menuBarTidyEngine: "systemSwitch"])
    let info = "（截图自检）弹出框下面这一段是这一行 ⓘ 的说明。"
    let noChevron = try prefs([Prefs.menuBarTidyChevron: false])
    let reveals = try prefs([
      Prefs.menuBarTidyHover: true, Prefs.menuBarTidyClickEmpty: true,
      Prefs.menuBarTidyScroll: true,
    ])
    typealias Pop = (MenuBarTidyDemoScene, MenuBarTidyDemoFrame, UserDefaults, Bool)
    let pops: [Pop] = [
      (.collapseOnSwitch, .init(event: .window), on, false),
      (.collapseOnSwitch, .init(open: true, event: .window), usual, false),
      (.showNewApps, .still(.showNewApps), usual, false),
      (.showNewApps, .init(event: .window), off, false),
      (.chevron, .init(open: true, pointer: .chevron), usual, false),
      (
        .chevron, .init(pointer: .chevron, click: true),
        noChevron, false
      ),
      (.capture, .still(.capture), usual, false),
      (
        .hover, .init(open: true, pointer: .empty), reveals, false
      ),
      (.hover, .init(pointer: .empty), usual, false),
      (
        .clickEmpty, .init(open: true, pointer: .empty, click: true),
        reveals, false
      ),
      (
        .scroll, .init(open: true, pointer: .empty, wheel: 1),
        reveals, false
      ),
      (.systemRelease, .still(.systemRelease), usual, false),
      (.systemRelease, .init(pointer: .clock, event: .blocked), off, false),
      (.remembersMenus, .init(open: true, pointer: .star, event: .menu), usual, false),
      (.remembersMenus, .init(event: .search), usual, false),
      (.engine, .init(event: .engine), usual, false),
      (.engine, .init(event: .engine), switching, false),
      (.profiles, .init(alt: true, event: .badge("arrow.2.squarepath")), usual, false),
      (.present, .still(.present), usual, true),
      (.present, .init(open: true), usual, false),
      (.presentAuto, .still(.presentAuto), usual, false),
      (.presentAuto, .init(open: true, event: .capture), off, false),
    ]
    let popViews = pops.map { scene, frame, defaults, presenting in
      AnyView(
        InfoDemoPopover(text: Self.key(info)) {
          MenuBarTidyDemo(scene, staged: frame, notch: false, presenting: presenting)
        }
        .defaultAppStorage(defaults))
    }
    for dark in [false, true] {
      try snapshot(
        LazyVGrid(columns: [GridItem(.fixed(324)), GridItem(.fixed(324))], spacing: 8) {
          ForEach(popViews.indices, id: \.self) { popViews[$0] }
        }
        .padding(16),
        size: NSSize(width: 700, height: CGFloat((popViews.count + 1) / 2) * 196 + 40),
        dark: dark, to: "\(out)/b6-menubar-popovers\(dark ? "-dark" : "").png")
    }

    // MARK: 菜单栏收纳整页（三排布局、「高级…」画在页里：四排缩略图、各行的 ⓘ）
    let page = try prefs([
      Feature.menuBarTidy.prefsKey: true,
      Prefs.menuBarTidyNewApps: MenuBarSections.NewApps.ask.rawValue,
      Prefs.menuBarTidyGrid: true, Prefs.menuBarTidyPanelPlace: "pointer",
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
      try snapshot(
        MenuBarTidyTab(tidy: tidy, trusted: true).defaultAppStorage(page),
        size: NSSize(width: 640, height: 1100), dark: dark,
        to: "\(out)/b6-menubar-page\(dark ? "-dark" : "").png")
      try snapshot(
        MenuBarTidyTab(tidy: tidy, trusted: true, drawsAdvanced: true, advancedHeight: 2900)
          .defaultAppStorage(page),
        size: NSSize(width: 640, height: 2900), dark: dark,
        to: "\(out)/b6-menubar-advanced\(dark ? "-dark" : "").png")
    }

    // MARK: 快捷键页、关于页（2026-12-18 舞台改成右边的演示窗格，SettingsPaneSnapshotsText.swift；这里只拍整页）
    for dark in [false, true] {
      try snapshot(
        HotkeysTab(center: HotKeyCenter()).defaultAppStorage(usual),
        size: NSSize(width: 640, height: 900), dark: dark,
        to: "\(out)/b6-hotkeys-page\(dark ? "-dark" : "").png")
    }

    for dark in [false, true] {
      try snapshot(
        AboutTab(updater: Updater()).defaultAppStorage(usual),
        size: NSSize(width: 640, height: 620), dark: dark,
        to: "\(out)/b6-about-page\(dark ? "-dark" : "").png")
    }
  }
}
