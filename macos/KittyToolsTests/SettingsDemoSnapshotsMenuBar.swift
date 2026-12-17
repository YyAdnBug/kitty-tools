// 「设置的演示」第 6 批（菜单栏收纳、快捷键、关于）的截图自检：几块舞台一段段摆出来（开着 / 关着各一张），浅深各一张；
// 菜单栏收纳的四排缩略图（新出现的图标、面板布局、快捷键打开的面板、「高级…」里的图标间距）连整页一起拍，快捷键页、关于页
// 带着舞台各拍一整页。偏好一律放临时域（用完删），不碰 Dev 版的偏好。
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
    func sheet(_ name: String, _ views: [AnyView]) throws {
      for dark in [false, true] {
        try snapshot(
          VStack(spacing: 10) { ForEach(views.indices, id: \.self) { views[$0] } }.padding(20),
          size: NSSize(width: 640, height: CGFloat(views.count) * 130 + 30),
          dark: dark, to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }

    // MARK: 菜单栏收纳的舞台
    let usual = try prefs([:])
    let on = try prefs([
      Prefs.menuBarTidyCollapseOnSwitch: true, Prefs.menuBarTidyAlwaysHidden: true,
      Prefs.menuBarTidyNewApps: MenuBarSections.NewApps.ask.rawValue,
    ])
    let hiddenNew = try prefs([Prefs.menuBarTidyNewApps: MenuBarSections.NewApps.hidden.rawValue])
    let off = try prefs([
      Prefs.menuBarTidySystemRelease: false, Prefs.menuBarTidyRemembersMenus: false,
      Prefs.menuBarTidyShowNewApps: false, Prefs.menuBarTidyPresentAuto: false,
    ])
    let switching = try prefs([Prefs.menuBarTidyEngine: "systemSwitch"])
    typealias Tidy = (MenuBarTidyDemoScene, MenuBarTidyDemoFrame, UserDefaults)
    let tidyRows: [Tidy] = [
      (.newApp, .init(peek: true), usual),
      (.newApp, .init(peek: true, event: .ask), on),
      (.newApp, .init(peek: true), hiddenNew),
      (.collapseOnSwitch, .init(event: .window), on),
      (.collapseOnSwitch, .init(open: true, event: .window), usual),
      (.alwaysHidden, .still(.alwaysHidden), on),
      (.alwaysHidden, .init(open: true, pointer: .chevron), usual),
      (.systemRelease, .still(.systemRelease), usual),
      (.systemRelease, .init(pointer: .clock, event: .blocked), off),
      (.remembersMenus, .init(open: true, pointer: .star, event: .menu), usual),
      (.remembersMenus, .init(event: .search), usual),
      (.remembersMenus, .init(event: .search), off),
      (.engine, .init(event: .engine), usual),
      (.engine, .init(event: .engine), switching),
      (.showNewApps, .still(.showNewApps), usual),
      (.showNewApps, .init(event: .window), off),
    ]
    try sheet(
      "b6-menubar-demo-a",
      tidyRows.map { scene, frame, defaults in
        AnyView(
          MenuBarTidyDemo(staged: (scene, frame), notch: false).defaultAppStorage(defaults))
      })
    // 配置档、演示模式、一键还原、名单里的几行
    let apps: [String: MenuBarTidyDemoApp] = [
      "battery": .init(section: .hidden, condition: .batteryBelow(20)),
      "chat": .init(section: .hidden, sensitive: true),
      "press": .init(section: .hidden, accessibility: true),
      "shown": .init(section: .shown),
      "deep": .init(section: .alwaysHidden, condition: .externalDisplay),
    ]
    typealias More = (MenuBarTidyDemoScene, MenuBarTidyDemoFrame, UserDefaults, Bool, Bool)
    let moreRows: [More] = [
      (.profiles, .init(), usual, false, true),
      (.profiles, .init(alt: true, event: .badge("display.2")), usual, false, true),
      (.profiles, .init(alt: true, event: .badge("arrow.2.squarepath")), usual, false, false),
      (.present, .still(.present), usual, true, false),
      (.present, .init(open: true), usual, false, false),
      (.presentAuto, .still(.presentAuto), usual, false, false),
      (.presentAuto, .init(open: true, event: .capture), off, false, false),
      (.reset, .init(event: .badge(MenuBarTidyDemoFrame.restoreSymbol)), usual, false, false),
      (.reset, .still(.reset), usual, false, false),
    ]
    let appRows: [(String, MenuBarTidyDemoFrame)] = [
      ("battery", .init(open: true, pointer: .chevron)),
      ("battery", .init(peek: true, event: .badge("battery.25percent"), beat: .condition)),
      (
        "chat",
        .init(open: true, veil: true, event: .badge(MenuBarTidy.presentSymbol), beat: .sensitive)
      ),
      ("press", .init(pointer: .panelStar, panel: true, beat: .accessibility)),
      ("press", .init(pointer: .panelStar, event: .menu, beat: .accessibility)),
      ("shown", .init()),
      ("deep", .init(open: true, pointer: .chevron, deep: true, option: true)),
    ]
    try sheet(
      "b6-menubar-demo-b",
      moreRows.map { scene, frame, defaults, presenting, trigger in
        AnyView(
          MenuBarTidyDemo(
            staged: (scene, frame), notch: true, presenting: presenting,
            profileTrigger: trigger ? .externalDisplay : nil
          ).defaultAppStorage(defaults))
      }
        + appRows.map { bundle, frame in
          AnyView(
            MenuBarTidyDemo(staged: (.app(bundle), frame), notch: false, apps: apps)
              .defaultAppStorage(usual))
        })

    // MARK: 菜单栏收纳整页（四排缩略图、「高级…」画在页里）
    let page = try prefs([
      Feature.menuBarTidy.prefsKey: true,
      Prefs.menuBarTidyNewApps: MenuBarSections.NewApps.ask.rawValue,
      Prefs.menuBarTidyGrid: true, Prefs.menuBarTidyPanelPlace: "pointer",
    ])
    let tidy = MenuBarTidy(defaults: page)
    tidy.apps = [
      .init(
        bundleID: "io.clash.verge", name: "Clash Verge", pid: -1, count: 1,
        outsideApplications: false)
    ]
    tidy.sections = ["io.clash.verge": .hidden]
    for dark in [false, true] {
      try snapshot(
        MenuBarTidyTab(tidy: tidy, trusted: true).defaultAppStorage(page),
        size: NSSize(width: 640, height: 2300), dark: dark,
        to: "\(out)/b6-menubar-page\(dark ? "-dark" : "").png")
      try snapshot(
        MenuBarTidyTab(tidy: tidy, trusted: true, drawsAdvanced: true).defaultAppStorage(page),
        size: NSSize(width: 640, height: 700), dark: dark,
        to: "\(out)/b6-menubar-advanced\(dark ? "-dark" : "").png")
    }

    // MARK: 快捷键页的舞台
    let mouse = try prefs([Prefs.mouseButtonBindings: "3=action:clipboard"])
    let fallbackOff = try prefs([Prefs.hotkeysSecureInputFallback: false])
    let homeHidden = try prefs([Prefs.homeHidden: Home.Layout.text(hidden: ["clipboard"])])
    let middle = try #require(MouseButton(number: 3))
    let side = try #require(MouseButton(number: 4))
    typealias Key = (HotkeysDemoScene, HotkeysDemoFrame, UserDefaults)
    let keyRows: [Key] = [
      (.global(.clipboard), .init(held: true, result: true, keys: ["⌥", "C"]), usual),
      (.global(.clipboard), .init(result: true, second: true, keys: ["⌥", "C"]), usual),
      (.global(.clipboard), .init(result: true, second: true, keys: ["⌥", "C"]), homeHidden),
      (.global(.launchpad), .init(keys: []), usual),
      (.shotTools, .still(.shotTools), usual),
      (.shotOutput, .still(.shotOutput), usual),
      (.secureInput, .init(held: true, result: true), usual),
      (.secureInput, .init(held: true, result: true, second: true), usual),
      (.secureInput, .init(held: true, result: true, second: true), fallbackOff),
      (.panels, .still(.panels), usual),
      (.mouse(middle), .still(.mouse(middle)), mouse),
      (.mouse(side), .still(.mouse(side)), mouse),
      (.blocked, .init(held: true, result: true), usual),
      (.blocked, .init(held: true, result: true, second: true, partial: true), usual),
    ]
    try sheet(
      "b6-hotkeys-demo",
      keyRows.map { scene, frame, defaults in
        AnyView(HotkeysDemo(staged: (scene, frame)).defaultAppStorage(defaults))
      })
    for dark in [false, true] {
      try snapshot(
        HotkeysTab(center: HotKeyCenter()).defaultAppStorage(usual),
        size: NSSize(width: 640, height: 900), dark: dark,
        to: "\(out)/b6-hotkeys-page\(dark ? "-dark" : "").png")
    }

    // MARK: 关于页的舞台
    let updatesOff = try prefs([
      Prefs.updateAutoCheck: false, Prefs.updateInstallOnQuit: false,
      Prefs.updateEarlyAccess: false,
    ])
    let early = try prefs([Prefs.updateEarlyAccess: true])
    typealias About = (AboutDemoScene, AboutDemoFrame, UserDefaults)
    let aboutRows: [About] = [
      (.autoCheck, .still(.autoCheck), usual),
      (.autoCheck, .still(.autoCheck), updatesOff),
      (.installOnQuit, .init(found: true, progress: 1), usual),
      (.installOnQuit, .still(.installOnQuit), usual),
      (.installOnQuit, .init(found: true, quit: true, updated: true), updatesOff),
      (.earlyAccess, .still(.earlyAccess), early),
      (.earlyAccess, .still(.earlyAccess), usual),
    ]
    try sheet(
      "b6-about-demo",
      aboutRows.map { scene, frame, defaults in
        AnyView(AboutDemo(staged: (scene, frame)).defaultAppStorage(defaults))
      })
    for dark in [false, true] {
      try snapshot(
        AboutTab(updater: Updater()).defaultAppStorage(usual),
        size: NSSize(width: 640, height: 620), dark: dark,
        to: "\(out)/b6-about-page\(dark ? "-dark" : "").png")
    }
  }
}
