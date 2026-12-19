// 「设置的演示」第 7 批（通用页、它的子页和「高级…」）的截图自检：「高级…」里两个 ⓘ 弹出框、导出 / 导入表单顶上那一条；
// 通用页、功能页、菜单栏 / 提示 / 权限 / 同步 / 备份几个子页各拍一整页，浅深各一张（外面和子页的行 2026-12-18 起在右边的演示窗格里，
// 截图在 SettingsPaneSnapshots.swift）。偏好一律放临时域（用完删），不碰 Dev 版的偏好。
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

    let sources = PublicLinks.encode([
      .init(key: "cli", name: nil, path: nil, allowed: true, lastSeen: .now),
      .init(key: "blocked", name: "Notes", path: nil, allowed: false, lastSeen: .now),
    ])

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
