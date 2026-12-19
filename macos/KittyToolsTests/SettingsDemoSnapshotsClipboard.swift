// 「设置的演示」第 2 批（剪贴板、片段、启动器）的截图自检：ⓘ 弹出框里的小舞台、新建脚本表单里那一块，和三页整页（功能开着）
// （剪贴板、启动器外面和脚本命令子页的行 2026-12-18 起在右边的窗格里，截图在 SettingsPaneSnapshots.swift）。浅 / 深各一张，
// 英文加 -testLanguage en -testRegion US；几十秒，图以 settings-demo-popovers / settings-demo-script-modes / settings-demo-page- 开头：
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

    // 剪贴板页外面的行 2026-12-18 起在右边的演示窗格里（SettingsPaneSnapshots.swift）；这里留「高级…」的 ⓘ 和整页
    let usual = try prefs([:])
    let other = try prefs([
      Prefs.clipboardListTabs: true, Prefs.clipboardPasteOnClick: true,
      Prefs.clipboardPastePlain: true, Prefs.clipboardBlockSensitive: false,
      Prefs.clipboardRetentionDays: 0, Prefs.clipboardImageBudgetMB: 0,
      Prefs.clipboardClearOnLock: true,
    ])

    // ⓘ 弹出框（D7）：说明照真的写（目录里的原文当 key）
    func popover(_ text: String, _ demo: some View) -> AnyView {
      AnyView(InfoDemoPopover(text: Self.key(text)) { demo })
    }
    let size = "拖左右两边改宽度，拖下边改最多显示几行。"
    let popovers: [AnyView] = [
      popover(size, PanelSizeDemo(kind: .clipboard, staged: 0)),
      popover(size, PanelSizeDemo(kind: .clipboard, staged: 2)),
      popover("图片进历史后在这台 Mac 上识别里面的文字，搜索时也搜它；不上传。", ClipboardOCRDemo(on: true, staged: 1)),
      popover("图片进历史后在这台 Mac 上识别里面的文字，搜索时也搜它；不上传。", ClipboardOCRDemo(on: true, staged: 2)),
      popover("图片进历史后在这台 Mac 上识别里面的文字，搜索时也搜它；不上传。", ClipboardOCRDemo(on: false, staged: 2)),
      popover(
        "列表里的 App 在前台时，打关键词照原样留着。密码框不用放进来：输密码时系统不让任何程序看到按键。默认放着几个密码管理器。",
        SnippetExcludedDemo(staged: 1)),
      popover("要搜中文时先关掉。", RomanInputDemo(on: true, staged: 1)),
      popover("要搜中文时先关掉。", RomanInputDemo(on: false, staged: 1)),
      popover(size, PanelSizeDemo(kind: .launcher, staged: 1)),
      popover("清掉的是每样东西用过几次、什么时候用的；收藏和别名不动。", ClearUsageDemo(staged: 1)),
      popover(
        "没有本地结果时，列表里开着兜底的搜索接着用你打的字搜；打开这一项，有本地结果时它们也列在最后。",
        FallbackDemo(mode: .always(false), staged: 1)),
      popover(
        "没有本地结果时，列表里开着兜底的搜索接着用你打的字搜；打开这一项，有本地结果时它们也列在最后。",
        FallbackDemo(mode: .always(true), staged: 2)),
      popover(
        "没有本地结果时，列表里开着兜底的搜索接着用你打的字搜；打开这一项，有本地结果时它们也列在最后。",
        FallbackDemo(mode: .always(false), staged: 2)),
      popover("启动器里搜不到本地的东西时，用这个网站搜你打的字。", FallbackDemo(mode: .engine(true), staged: 1)),
      popover("启动器里搜不到本地的东西时，用这个网站搜你打的字。", FallbackDemo(mode: .engine(false), staged: 1)),
      popover(
        "在表里右键一行，选「在主界面显示」：点菜单栏图标打开的主界面里多一格，点它就跑这条命令。", HomePinDemo(staged: 1)),
      popover(
        "在表里右键一行，选「在主界面显示」：点菜单栏图标打开的主界面里多一格，点它就跑这条命令。", HomePinDemo(staged: 2)),
    ]
    let languages = ScriptLibrary.Language.allCases
    let modes: [AnyView] = ScriptCommand.Mode.allCases.enumerated().map { index, mode in
      AnyView(
        ScriptModePreview(mode: mode, language: languages[index % languages.count], staged: 1)
          .frame(width: 380))
    }

    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      let rows = stride(from: 0, to: popovers.count, by: 2).map {
        Array(popovers[$0..<min($0 + 2, popovers.count)])
      }
      try snapshot(
        VStack(alignment: .leading, spacing: 12) {
          ForEach(rows.indices, id: \.self) { row in
            HStack(alignment: .top, spacing: 12) {
              ForEach(rows[row].indices, id: \.self) { rows[row][$0] }
            }
          }
        }
        .padding(16),
        size: NSSize(width: 700, height: CGFloat(rows.count) * 196 + 40), dark: dark,
        to: "\(out)/settings-demo-popovers\(suffix).png")
      try snapshot(
        VStack(spacing: 10) { ForEach(modes.indices, id: \.self) { modes[$0] } }.padding(20),
        size: NSSize(width: 420, height: CGFloat(modes.count) * 114 + 30), dark: dark,
        to: "\(out)/settings-demo-script-modes\(suffix).png")
    }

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
