// 「设置的演示」第 7 批（通用页、它的子页和「高级…」）的截图自检：几块舞台一段段摆出来（开着 / 关着各一张），浅深各一张；
// 「高级…」里两个 ⓘ 弹出框、导出 / 导入表单顶上那一条；通用页、功能页、菜单栏 / 提示 / 权限 / 同步 / 备份几个子页带着舞台各拍一整页。
// 偏好一律放临时域（用完删），不碰 Dev 版的偏好；开着的功能、界面语言、登录项、同步开没开由舞台的参数直接给。
// 用法：TEST_RUNNER_KITTY_SNAPSHOT_DIR=<目录> xcodebuild … test -only-testing:'KittyToolsTests/SnapshotProbeTests/settingsDemosGeneral()'
// 图以 b7- 开头。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

extension SnapshotProbeTests {
  @Test(.enabled(if: directory != nil)) func settingsDemosGeneral() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    var suites: [(name: String, defaults: UserDefaults)] = []
    defer { for suite in suites { suite.defaults.removePersistentDomain(forName: suite.name) } }
    func prefs(_ values: [String: Any]) throws -> UserDefaults {
      let name = "kitty-snapshot-b7-\(UUID().uuidString)"
      let defaults = try #require(UserDefaults(suiteName: name))
      suites.append((name, defaults))
      for (key, value) in values { defaults.set(value, forKey: key) }
      return defaults
    }
    func sheet(_ name: String, _ views: [AnyView], width: CGFloat = 640) throws {
      for dark in [false, true] {
        try snapshot(
          VStack(spacing: 10) { ForEach(views.indices, id: \.self) { views[$0] } }.padding(20),
          size: NSSize(width: width, height: CGFloat(views.count) * 130 + 30),
          dark: dark, to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }
    let core = Feature.core.filter(\.isAvailable)
    let usual = try prefs([:])

    // MARK: 通用页的舞台
    let on = try prefs([
      Prefs.islandHidesInFullScreen: true, Prefs.islandHidesFromCapture: true,
      Prefs.islandNoticeLength: Island.DwellLength.long.rawValue,
      Prefs.statusItemStyle: StatusItem.IconStyle.color.rawValue,
    ])
    let off = try prefs([
      Prefs.dockIconOnTahoe: false, Prefs.islandNoticeLength: Island.DwellLength.short.rawValue,
    ])
    typealias Row = (
      GeneralDemoScene, GeneralDemoFrame, Set<Feature>, InterfaceLanguage, Bool, UserDefaults
    )
    let generalRows: [Row] = [
      (.features(nil), .still(.features(nil)), core, .system, true, usual),
      (.features(.clipboard), .init(beat: 1), core, .system, true, on),
      (
        .features(.record), .still(.features(.record)), core.subtracting([.record]), .system, true,
        usual
      ),
      (.plugins, .init(beat: 0), core.union([.notes]), .system, true, usual),
      (.plugins, .still(.plugins), core.union([.notes]), .system, true, usual),
      (.language, .init(beat: 0), core, .chinese, true, usual),
      (.language, .still(.language), core, .english, true, usual),
      (.login, .init(beat: 0), core, .system, true, usual),
      (.login, .still(.login), core, .system, true, on),
      (.login, .still(.login), core, .system, false, usual),
      (.dockIcon, .init(beat: 1), core, .system, true, usual),
      (.dockIcon, .still(.dockIcon), core, .system, true, usual),
      (.dockIcon, .still(.dockIcon), core, .system, true, off),
    ]
    let noticeRows: [Row] = [
      (.noticeLength, .still(.noticeLength), core, .system, true, off),
      (.noticeLength, .still(.noticeLength), core, .system, true, usual),
      (.noticeLength, .still(.noticeLength), core, .system, true, on),
      (.hidesInFullScreen, .init(beat: 1), core, .system, true, usual),
      (.hidesInFullScreen, .still(.hidesInFullScreen), core, .system, true, on),
      (.hidesInFullScreen, .still(.hidesInFullScreen), core, .system, true, usual),
      (.hidesFromCapture, .init(beat: 1), core, .system, true, usual),
      (.hidesFromCapture, .still(.hidesFromCapture), core, .system, true, on),
      (.hidesFromCapture, .still(.hidesFromCapture), core, .system, true, usual),
    ]
    func general(_ rows: [Row]) -> [AnyView] {
      rows.map { scene, frame, enabled, language, login, defaults in
        AnyView(
          GeneralDemo(
            staged: (scene, frame), enabled: enabled, language: language, loginOn: login
          ).defaultAppStorage(defaults))
      }
    }
    try sheet("b7-general-demo-a", general(generalRows))
    try sheet("b7-general-demo-b", general(noticeRows))

    // MARK: 「高级…」的 ⓘ 弹出框
    let popovers: [AnyView] = [
      AnyView(
        InfoDemoPopover(text: "截图框选时吸到窗口边、屏幕边，触控板轻轻一下。刘海岛的触感在刘海岛那一页另外开关。") {
          GeneralHapticsDemo(on: true, staged: 1)
        }),
      AnyView(
        InfoDemoPopover(text: "截图框选时吸到窗口边、屏幕边，触控板轻轻一下。刘海岛的触感在刘海岛那一页另外开关。") {
          GeneralHapticsDemo(on: false, staged: 1)
        }),
      AnyView(
        InfoDemoPopover(text: "剪贴板历史、便签、截图历史和每天的自动备份都存在这个文件夹里。") {
          GeneralDataFolderDemo(staged: 0)
        }),
      AnyView(
        InfoDemoPopover(text: "剪贴板历史、便签、截图历史和每天的自动备份都存在这个文件夹里。") {
          GeneralDataFolderDemo(staged: 1)
        }),
    ]
    for dark in [false, true] {
      try snapshot(
        HStack(alignment: .top, spacing: 16) {
          VStack(spacing: 16) {
            popovers[0]
            popovers[1]
          }
          VStack(spacing: 16) {
            popovers[2]
            popovers[3]
          }
        }.padding(16),
        size: NSSize(width: 700, height: 440), dark: dark,
        to: "\(out)/b7-general-popovers\(dark ? "-dark" : "").png")
    }

    // MARK: 菜单栏子页的舞台
    let colored = try prefs([Prefs.statusItemStyle: StatusItem.IconStyle.color.rawValue])
    let hiddenIcon = try prefs([Prefs.statusItemVisible: false])
    let ungrouped = try prefs([Prefs.homeGrouped: false])
    let hiddenTile = try prefs([Prefs.homeHidden: "clipboard"])
    // 「左键点图标」选了弹出菜单；格子全藏光了（2026-12-19）：垂下来的都是菜单
    let clickMenu = try prefs([Prefs.homeOnLeftClick: false])
    let allHidden = try prefs([
      Prefs.homeHidden: Home.catalog(available: core).flatMap(\.tiles).map(\.id).joined(
        separator: "\n")
    ])
    let menuRows: [(MenuBarHomeDemoScene, MenuBarHomeDemoFrame, UserDefaults)] = [
      (.open, .still(.open), usual),
      (.open, .still(.open), clickMenu),
      (.open, .still(.open), allHidden),
      (.open, .init(beat: 1), colored),
      (.open, .still(.open), hiddenIcon),
      (.grouped, .still(.grouped), usual),
      (.grouped, .still(.grouped), ungrouped),
      (.tile("clipboard"), .still(.tile("clipboard")), usual),
      (.tile("clipboard"), .still(.tile("clipboard")), hiddenTile),
      (.tile("clipboard"), .init(beat: 1), usual),
    ]
    try sheet(
      "b7-menubar-demo",
      menuRows.map { scene, frame, defaults in
        AnyView(MenuBarHomeDemo(staged: (scene, frame), enabled: core).defaultAppStorage(defaults))
      }
        // 插件全添加了：格子缩小一档还放得下
        + [
          AnyView(
            MenuBarHomeDemo(
              staged: (.open, .still(.open)), enabled: Set(Feature.allCases.filter(\.isAvailable))
            ).defaultAppStorage(usual))
        ])

    // MARK: 外来提示子页的舞台
    let sources = PublicLinks.encode([
      .init(key: "cli", name: nil, path: nil, allowed: true, lastSeen: .now),
      .init(key: "blocked", name: "Notes", path: nil, allowed: false, lastSeen: .now),
    ])
    let receiving = try prefs([Prefs.externalNotices: true, Prefs.externalSources: sources])
    let silent = try prefs([
      Prefs.externalNotices: true, Prefs.externalSources: sources, Prefs.externalSound: "",
    ])
    let externalRows: [(ExternalNoticesDemoScene, ExternalNoticesDemoFrame, UserDefaults)] = [
      (.receive, .still(.receive), receiving),
      (.receive, .init(beat: 1), receiving),
      (.receive, .still(.receive), usual),
      (.sound, .still(.sound), receiving),
      (.sound, .still(.sound), silent),
      (.source("cli"), .still(.source("cli")), receiving),
      (.source("blocked"), .still(.source("blocked")), receiving),
      (.format, .init(beat: 2, level: 0), receiving),
      (.format, .init(beat: 2, level: 2), receiving),
      (.format, .init(beat: 2, level: 3), receiving),
    ]
    try sheet(
      "b7-external-demo",
      externalRows.map { scene, frame, defaults in
        AnyView(ExternalNoticesDemo(staged: (scene, frame)).defaultAppStorage(defaults))
      })

    // MARK: 权限、同步、备份三个子页的舞台
    let permissionRows: [AnyView] = PermissionsDemoScene.tour.map {
      AnyView(PermissionsDemo(staged: ($0, .still($0))))
    }
    let allParts = Set([NoteSyncer.notesPart] + SyncRecords.Kind.allCases.map(\.rawValue))
    let syncRows: [AnyView] = [
      AnyView(SyncDemo(staged: (.sync, .still(.sync)), isOn: true, parts: allParts)),
      AnyView(SyncDemo(staged: (.sync, .init(beat: 0)), isOn: true, parts: allParts)),
      AnyView(SyncDemo(staged: (.sync, .still(.sync)), isOn: false, parts: allParts)),
      AnyView(
        SyncDemo(
          staged: (.part(SyncRecords.Kind.clips.rawValue), .still(.sync)), isOn: true,
          parts: allParts)),
      AnyView(
        SyncDemo(
          staged: (.part(SyncRecords.Kind.reminders.rawValue), .still(.sync)), isOn: true,
          parts: allParts.subtracting([SyncRecords.Kind.reminders.rawValue]))),
      AnyView(SyncDemo(staged: (.peers, .still(.peers)), isOn: true, parts: allParts)),
    ]
    let backupOff = try prefs([Prefs.settingsBackupEnabled: false])
    let mirrored = try prefs([Prefs.settingsBackupFolder: "/tmp/kitty-b7-mirror"])
    let backupRows: [(BackupDemoScene, BackupDemoFrame, UserDefaults)] = [
      (.transfer, .init(beat: 0), usual),
      (.transfer, .still(.transfer), usual),
      (.backup, .still(.backup), usual),
      (.backup, .still(.backup), backupOff),
      (.restore, .init(beat: 0), usual),
      (.restore, .still(.restore), usual),
      (.mirror, .still(.mirror), mirrored),
      (.mirror, .still(.mirror), usual),
      (.mirror, .still(.mirror), backupOff),
    ]
    try sheet(
      "b7-data-demo",
      permissionRows + syncRows
        + backupRows.map { scene, frame, defaults in
          AnyView(BackupDemo(staged: (scene, frame)).defaultAppStorage(defaults))
        })

    // MARK: 导出 / 导入表单顶上那一条
    let previews: [AnyView] = [
      AnyView(
        TransferPreview(
          sections: SettingsArchive.Section.allCases,
          chosen: [.preferences, .hotkeys, .services, .notes])),
      AnyView(
        TransferPreview(
          sections: SettingsArchive.Section.allCases,
          chosen: Set(SettingsArchive.Section.allCases), sealed: true)),
      AnyView(
        TransferPreview(
          sections: [.preferences, .hotkeys, .clips, .notes], chosen: [.preferences, .notes],
          importing: true)),
    ]
    for dark in [false, true] {
      try snapshot(
        VStack(spacing: 12) { ForEach(previews.indices, id: \.self) { previews[$0] } }
          .padding(20),
        size: NSSize(width: 460, height: 330), dark: dark,
        to: "\(out)/b7-transfer-preview\(dark ? "-dark" : "").png")
    }

    // MARK: 整页
    let images = FileManager.default.temporaryDirectory.appending(path: "kitty-b7-\(UUID())")
    defer { try? FileManager.default.removeItem(at: images) }
    let store = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: images))
    let history = try HistoryStore(db: Database(path: ":memory:"))
    let services = TranslateServiceStore(services: [])
    let page = try prefs([
      Prefs.externalNotices: true, Prefs.externalSources: sources,
      Prefs.notesSyncFolder: SyncSection.iCloudDrive.appending(path: "Kitty Tools 同步").path,
      Prefs.notesSyncLibrary: "库", Prefs.syncSkipped: [SyncRecords.Kind.reminders.rawValue],
    ])
    let notes = try NoteStore(db: Database(path: ":memory:"))
    let syncer = NoteSyncer(store: notes, defaults: page)
    syncer.status = .idle
    syncer.lastSync = .now.addingTimeInterval(-120)
    let transfer = SettingsTransfer(
      services: services, clipboard: store, history: history, backupFolder: images)
    let navigation = SettingsNavigation(defaults: nil)
    func tab(_ path: [String], advanced: Bool = false) -> some View {
      GeneralTab(transfer: transfer, sync: syncer, drawsAdvanced: advanced)
        .defaultAppStorage(page)
        .environment(navigation)
    }
    let pages: [(String, [String], CGFloat)] = [
      ("b7-page-general", [], 1000),
      ("b7-page-features", [FeaturesPage.route], 760),
      ("b7-page-menubar", [SettingsSubpage.generalMenuBar.route], 700),
      ("b7-page-external", [SettingsSubpage.generalExternal.route], 760),
      ("b7-page-permissions", [SettingsSubpage.generalPermissions.route], 560),
      ("b7-page-sync", [SettingsSubpage.generalSync.route], 1000),
      ("b7-page-backup", [SettingsSubpage.generalBackup.route], 640),
    ]
    for (name, path, height) in pages {
      for dark in [false, true] {
        navigation.path = path
        try snapshot(
          tab(path), size: NSSize(width: 640, height: height), dark: dark,
          to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }
    navigation.path = []
    for dark in [false, true] {
      try snapshot(
        tab([], advanced: true), size: NSSize(width: 520, height: 520), dark: dark,
        to: "\(out)/b7-page-advanced\(dark ? "-dark" : "").png")
    }
  }
}
