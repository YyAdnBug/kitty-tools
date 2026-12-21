// 「设置的演示」第 7 批（通用页、它的子页和「高级…」）留下的截图自检：通用页、功能页、菜单栏 / 提示 / 权限 / 同步 / 备份几个子页
// 和「高级…」各拍一整页，浅深各一张（「高级…」ⓘ 里的小舞台、导出 / 导入表单顶上那一条 2026-12-21 删了）。
// 偏好一律放临时域（用完删），不碰 Dev 版的偏好。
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
    let sources = PublicLinks.encode([
      .init(key: "cli", name: nil, path: nil, allowed: true, lastSeen: .now),
      .init(key: "blocked", name: "Notes", path: nil, allowed: false, lastSeen: .now),
    ])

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
