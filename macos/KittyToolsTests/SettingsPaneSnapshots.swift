// 右边的演示窗格（2026-12-18 试点，Settings/SettingsDemoPane.swift、ClipboardPane / LauncherPane / GeneralPane）的截图自检：整扇设置窗
// （带标题栏和工具栏、宽 1060）停在剪贴板、启动器、通用三页和它们的几个子页——没停在任何一行、停在几行（卡片在不同高度、描圈在
// 不同部位）、刚改了一项（之前 / 之后两帧）、窗口窄了（窗格收起、页头退回那一条）、深色；外加每一页每一行那张卡的画廊（过程类摆
// 几步）。英文加 -testLanguage en -testRegion US。约五分钟（只看一页加 TEST_RUNNER_KITTY_SNAPSHOT_ONLY=settings-pane-launcher 这类前缀），
// 图以 settings-pane- 开头：
// -only-testing:'KittyToolsTests/SnapshotProbeTests/settingsPane()'。
// 偏好全在临时偏好域里（导航状态也用它：换页、窗格开关写进去的都是临时的），不碰 Dev 版的。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

extension SnapshotProbeTests {
  @Test(.enabled(if: directory != nil)) func settingsPane() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    var suites: [String] = []
    defer { for name in suites { TestDefaults.remove(name) } }
    func prefs(_ values: [String: Any]) throws -> UserDefaults {
      let name = TestDefaults.name("kitty-snapshot-pane")
      let defaults = try #require(UserDefaults(suiteName: name))
      suites.append(name)
      for feature in [Feature.clipboard, .launcher] { defaults.set(true, forKey: feature.prefsKey) }
      for (key, value) in values { defaults.set(value, forKey: key) }
      return defaults
    }
    let dir = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)
    try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: dir) }
    let store = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: dir))
    let history = try HistoryStore(db: Database(path: ":memory:"))
    let transfer = SettingsTransfer(
      services: TranslateServiceStore(services: []), clipboard: store, history: history,
      backupFolder: dir)
    let syncDefaults = try prefs([
      Prefs.notesSyncFolder: SyncSection.iCloudDrive.appending(path: "Kitty Tools 同步").path,
      Prefs.notesSyncLibrary: "库",
    ])
    let syncer = NoteSyncer(
      store: try NoteStore(db: Database(path: ":memory:")), defaults: syncDefaults)
    syncer.status = .idle
    syncer.lastSync = .now.addingTimeInterval(-120)

    /// 整扇设置窗：停在 page（推进到 path）、指着 item / detail（nil = 没停过），过程摆到 step
    func window(
      _ name: String, page: SettingsPage = .clipboard, path: [String] = [],
      defaults: UserDefaults, item: SettingsItem?, detail: String? = nil, step: Int? = nil,
      size: NSSize = SettingsPane.firstWindow, dark: Bool = false
    ) throws {
      let file = "\(out)/settings-pane-\(name)\(dark ? "-dark" : "").png"
      guard Self.wants(file) else { return }
      let navigation = SettingsNavigation(defaults: defaults)
      navigation.page = page
      navigation.path = path
      // 窗口放不放得下窗格：真的设置窗在 windowDidResize 里量（SettingsWindow），这里照窗口宽摆
      navigation.pane.fits = size.width >= SettingsPane.minWindowWidth
      if let item { navigation.pane.point(at: item, detail: detail, frame: nil) }
      let root = SettingsRoot(navigation: navigation) { page in
        switch page {
        case .clipboard: AnyView(ClipboardTab(store: store))
        case .launcher: AnyView(LauncherTab())
        case .general: AnyView(GeneralTab(transfer: transfer, sync: syncer))
        case .plugins: AnyView(PluginsPage(fixed: .init(added: [.notes, .island], lacking: [])))
        default: AnyView(EmptyView())
        }
      } onboarding: {
        AnyView(EmptyView())
      }
      .environment(\.paneStaged, step)
      .defaultAppStorage(defaults)
      let titled = PaneSnapshotWindow(contentViewController: .windowContent(root))
      titled.title = page.title
      titled.styleMask = [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView]
      titled.toolbarStyle = .unified
      titled.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
      titled.setContentSize(size)
      titled.setFrameOrigin(NSPoint(x: -20000, y: -20000))
      titled.orderFront(nil)
      defer { titled.orderOut(nil) }
      for _ in 0..<14 { RunLoop.main.run(until: Date.now.addingTimeInterval(0.1)) }
      let frame = try #require(titled.contentView?.superview)
      let bitmap = try #require(frame.bitmapImageRepForCachingDisplay(in: frame.bounds))
      frame.cacheDisplay(in: frame.bounds, to: bitmap)
      try #require(bitmap.representation(using: .png, properties: [:])).write(
        to: URL(filePath: file))
    }

    let usual = try prefs([:])
    let tall = NSSize(width: SettingsPane.firstWindow.width, height: 1000)
    let narrow = NSSize(width: 900, height: 640)

    // MARK: 剪贴板
    let other = try prefs([
      Prefs.clipboardListTabs: true, Prefs.clipboardPastePlain: true,
      Prefs.clipboardPasteOnClick: true,
      Prefs.clipboardImageRows: false, Prefs.clipboardShowPreview: false,
      Prefs.clipboardLinkPreview: false, Prefs.clipboardRetentionDays: 1,
    ])
    let cards = try prefs([Prefs.clipboardStyle: "cards"])
    for dark in [false, true] {
      try window("rest", defaults: usual, item: nil, dark: dark)
      try window("lens", defaults: usual, item: .clipboardLens, dark: dark)
    }
    try window("tabs", defaults: other, item: .clipboardListTabs)
    try window("style-cards", defaults: cards, item: .clipboardStyle)
    try window("position", defaults: usual, item: .clipboardPanelPosition)
    try window("link", defaults: usual, item: .clipboardLinkPreview)
    try window("retention-mark", defaults: usual, item: .clipboardRetention, step: 1)
    try window("retention", defaults: other, item: .clipboardRetention, step: 2, size: tall)
    try window("images", defaults: usual, item: .clipboardImageBudget, step: 0, size: tall)
    // 刚改了一项：默认粘贴为纯文本，改之前（带格式）/ 改之后（纯文本），都是粘进去那一步
    try window("plain-before", defaults: usual, item: .clipboardPastePlain, step: 2, size: tall)
    try window("plain-after", defaults: other, item: .clipboardPastePlain, step: 2, size: tall)
    try window("sensitive", defaults: usual, item: .clipboardBlockSensitive, step: 2, size: tall)
    try window("excluded", defaults: usual, item: .clipboardExcludedApps, step: 2, size: tall)
    // 640 高的窗口里靠下的行：卡片底边和那一行底边齐平
    try window("bottom-row", defaults: usual, item: .clipboardImageUsage)
    // 刚好放得下窗格的最窄（表单最窄的样子）
    try window(
      "fit-min", defaults: other, item: .clipboardListTabs,
      size: NSSize(width: SettingsPane.minWindowWidth, height: 640))
    // 窗口窄了：窗格收起，页头退回一条矮的（指着一行；另一张没指着）；用户自己关了窗格也是这样
    try window("narrow", defaults: usual, item: .clipboardLens, size: narrow)
    try window("narrow-rest", defaults: usual, item: nil, size: narrow, dark: true)
    let closed = try prefs([Prefs.settingsDemoPane: false])
    try window("closed", defaults: closed, item: .clipboardListTabs)

    // MARK: 启动器
    let launcherOff = try prefs([
      Prefs.launcherShowsFrequent: false, Prefs.launcherShortcuts: false,
      Prefs.launcherBrowserBookmarks: "", Prefs.launcherScripts: false,
    ])
    let launcherHistory = try prefs([Prefs.launcherBrowserHistory: "safari"])
    let scripts = [SettingsSubpage.launcherScripts.route]
    for dark in [false, true] {
      try window("launcher-rest", page: .launcher, defaults: usual, item: nil, dark: dark)
      try window(
        "launcher-browsers", page: .launcher, defaults: launcherHistory, item: .launcherBrowsers,
        detail: "safari", dark: dark)
    }
    try window(
      "launcher-position", page: .launcher, defaults: usual, item: .launcherPanelPosition)
    try window(
      "launcher-frequent", page: .launcher, defaults: usual, item: .launcherFrequent, step: 1)
    // 刚改了一项：搜索快捷指令，改之前（开着）/ 改之后（关着，那里一圈虚线）
    try window(
      "launcher-shortcuts-before", page: .launcher, defaults: usual, item: .launcherShortcuts)
    try window(
      "launcher-shortcuts-after", page: .launcher, defaults: launcherOff, item: .launcherShortcuts)
    try window(
      "launcher-keys", page: .launcher, defaults: usual, item: .launcherKeys, step: 2, size: tall)
    try window(
      "launcher-aliases", page: .launcher, defaults: usual, item: .launcherAppAliases, step: 1,
      size: tall)
    try window(
      "launcher-scripts-guide", page: .launcher, path: scripts, defaults: usual,
      item: .launcherScriptsGuide)
    try window(
      "launcher-scripts-run", page: .launcher, path: scripts, defaults: usual,
      item: .launcherScriptsEnabled, step: 2)
    try window(
      "launcher-scripts-import", page: .launcher, path: scripts, defaults: usual,
      item: .launcherScriptsImport, step: 2, dark: true)
    try window(
      "launcher-narrow", page: .launcher, defaults: usual, item: .launcherShortcuts, size: narrow)

    // MARK: 通用
    let generalOn = try prefs([
      Prefs.islandHidesInFullScreen: true, Prefs.islandHidesFromCapture: true,
      Prefs.statusItemStyle: StatusItem.IconStyle.color.rawValue, Prefs.appearance: "dark",
      Prefs.homeHidden: "clipboard", Prefs.externalNotices: true,
      Prefs.settingsBackupFolder: "/tmp/kitty-pane-mirror",
    ])
    let receiving = try prefs([
      Prefs.externalNotices: true,
      Prefs.externalSources: PublicLinks.encode([
        .init(key: "cli", name: nil, path: nil, allowed: true, lastSeen: .now),
        .init(
          key: "notes", name: "Notes", path: "/System/Applications/Notes.app", allowed: false,
          lastSeen: .now),
      ]),
    ])
    let general = SettingsPage.general
    for dark in [false, true] {
      try window("general-rest", page: general, defaults: usual, item: nil, dark: dark)
      try window(
        "general-language", page: general, defaults: usual, item: .generalLanguage, dark: dark)
    }
    try window("general-appearance", page: general, defaults: generalOn, item: .generalAppearance)
    try window("general-accent", page: general, defaults: usual, item: .generalAccent)
    try window("general-login", page: general, defaults: usual, item: .generalLogin, step: 2)
    try window(
      "general-notice", page: general, defaults: usual, item: .generalNoticeLength, step: 0,
      size: tall)
    // 刚改了一项：全屏时藏起来，改之前（提示照出）/ 改之后（藏起来，那里一圈虚线）
    try window(
      "general-fullscreen-before", page: general, defaults: usual,
      item: .generalHidesInFullScreen, size: tall)
    try window(
      "general-fullscreen-after", page: general, defaults: generalOn,
      item: .generalHidesInFullScreen, size: tall)
    try window(
      "general-capture", page: general, defaults: usual, item: .generalHidesFromCapture, size: tall
    )
    try window(
      "general-features", page: general, path: [FeaturesPage.route], defaults: usual,
      item: .generalFeatures, detail: Feature.record.rawValue)
    try window("general-plugins", page: general, defaults: usual, item: .generalPlugins)
    try window(
      "general-menubar", page: general, path: [SettingsSubpage.generalMenuBar.route],
      defaults: generalOn, item: .generalHomeTiles, detail: "clipboard")
    try window(
      "general-external", page: general, path: [SettingsSubpage.generalExternal.route],
      defaults: receiving, item: .generalExternalNotices)
    try window(
      "general-external-source", page: general, path: [SettingsSubpage.generalExternal.route],
      defaults: receiving, item: .generalExternalNotices, detail: "notes", dark: true)
    try window(
      "general-permissions", page: general, path: [SettingsSubpage.generalPermissions.route],
      defaults: usual, item: .generalScreenRecording)
    try window(
      "general-sync", page: general, path: [SettingsSubpage.generalSync.route], defaults: usual,
      item: .generalSync, detail: SyncRecords.Kind.clips.rawValue)
    try window(
      "general-backup", page: general, path: [SettingsSubpage.generalBackup.route],
      defaults: generalOn, item: .generalMirror)
    try window(
      "general-narrow", page: general, defaults: usual, item: .generalLanguage, size: narrow)

    // MARK: 插件页和介绍页：停在一个插件上（借通用页「插件」那一项、detail 是插件）、推进到介绍页，画它自己那一页的样子
    try window("plugins-rest", page: .plugins, defaults: usual, item: nil)
    for dark in [false, true] {
      try window(
        "plugins-hover", page: .plugins, defaults: usual, item: .generalPlugins,
        detail: Feature.dockPreview.rawValue, dark: dark)
    }
    try window(
      "plugins-intro", page: .plugins, path: [PluginsPage.route(.launchpad)], defaults: usual,
      item: nil)
    try window(
      "plugins-intro-narrow", page: .plugins, path: [PluginsPage.route(.statusScreen)],
      defaults: usual, item: nil, size: narrow)

    // MARK: 画廊：每一页每一行那张卡（过程类摆最后一步）；另一张摆过程的前几步和另几种设置
    func card(
      _ page: SettingsPage, _ item: SettingsItem?, detail: String? = nil, step: Int?,
      _ defaults: UserDefaults
    ) -> AnyView {
      let last = max(PaneContent.point(page, item, detail: detail).beats.count - 1, 0)
      return AnyView(
        SettingsPaneCard(page: page, item: item, detail: detail)
          .environment(\.paneStaged, step ?? last)
          .defaultAppStorage(defaults)
          .frame(width: SettingsPaneCard.picture.width, height: 300, alignment: .top))
    }
    func gallery(_ name: String, _ cards: [AnyView], dark: Bool) throws {
      let columns = 4
      let rows = (cards.count + columns - 1) / columns
      try snapshot(
        VStack(alignment: .leading, spacing: 16) {
          ForEach(0..<rows, id: \.self) { row in
            HStack(alignment: .top, spacing: 24) {
              ForEach(row * columns..<min(row * columns + columns, cards.count), id: \.self) {
                cards[$0]
              }
            }
          }
        }
        .padding(20),
        size: NSSize(width: CGFloat(columns) * 280 + 20, height: CGFloat(rows) * 316 + 40),
        dark: dark, to: "\(out)/settings-pane-\(name)\(dark ? "-dark" : "").png")
    }
    func items(_ page: SettingsPage) -> [SettingsItem?] {
      [nil] + SettingsItem.allCases.filter { $0.page == page && $0.demo.isPane }.map(Optional.some)
    }
    /// 过程类每一行摆到最后一步之前的每一步
    func steps(_ page: SettingsPage, _ defaults: UserDefaults) -> [AnyView] {
      items(page).compactMap { $0 }.flatMap { item in
        (0..<max(PaneContent.point(page, item).beats.count - 1, 0)).map {
          card(page, item, step: $0, defaults)
        }
      }
    }
    for dark in [false, true] {
      try gallery(
        "cards", items(.clipboard).map { card(.clipboard, $0, step: nil, usual) }, dark: dark)
      try gallery(
        "launcher-cards", items(.launcher).map { card(.launcher, $0, step: nil, usual) },
        dark: dark)
      try gallery(
        "general-cards",
        items(.general).map { card(.general, $0, step: nil, usual) }
          + [
            card(.general, .generalFeatures, detail: Feature.translate.rawValue, step: nil, usual),
            card(.general, .generalHomeTiles, detail: "screenshot", step: nil, generalOn),
            card(.general, .generalSync, detail: NoteSyncer.notesPart, step: nil, usual),
            card(.general, .generalExternalNotices, detail: "notes", step: nil, receiving),
          ], dark: dark)
      try gallery(
        "plugins-cards",
        Feature.plugins.sorted { $0.rawValue < $1.rawValue }.map {
          card(.plugins, .generalPlugins, detail: $0.rawValue, step: nil, usual)
        }, dark: dark)
    }
    let process = items(.clipboard).compactMap { $0 }.filter {
      !PaneContent.point(.clipboard, $0).beats.isEmpty
    }
    try gallery(
      "steps",
      process.flatMap {
        [card(.clipboard, $0, step: 0, usual), card(.clipboard, $0, step: 1, usual)]
      }
        + process.map { card(.clipboard, $0, step: nil, other) }
        + [
          card(.clipboard, nil, step: nil, cards),
          card(.clipboard, .clipboardListTabs, step: nil, cards),
        ],
      dark: false)
    try gallery(
      "launcher-steps",
      steps(.launcher, usual)
        + items(.launcher).map { card(.launcher, $0, step: nil, launcherOff) },
      dark: false)
    try gallery(
      "general-steps",
      steps(.general, usual) + items(.general).map { card(.general, $0, step: nil, generalOn) },
      dark: false)
  }
}

/// 截图自检：有标题栏的窗口摆在屏外（系统默认会把它挪回屏幕里）
private final class PaneSnapshotWindow: NSWindow {
  override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect {
    frameRect
  }
}
