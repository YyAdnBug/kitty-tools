// 「设置的演示」最后一批（便签页、「屏幕边缘」子页、便签插件的介绍页）的截图自检：便签大小的四张缩略图，两页和介绍页各拍一整页。
// 设置页、介绍页上的演示 2026-12-18 改成右边的演示窗格（SettingsPaneSnapshotsText.swift），原来那几块舞台删了。浅 / 深各一张，英文加
// -testLanguage en -testRegion US；十几秒，图以 notes-demo- 开头：
// -only-testing:'KittyToolsTests/SnapshotProbeTests/settingsDemosNotes()'。偏好全在临时偏好域里，不碰 Dev 版的。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

extension SnapshotProbeTests {
  @Test(.enabled(if: directory != nil)) func settingsDemosNotes() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    var suites: [String] = []
    defer {
      for name in suites { UserDefaults(suiteName: name)?.removePersistentDomain(forName: name) }
    }
    func prefs(_ values: [String: Any]) throws -> UserDefaults {
      let name = "kitty-snapshot-demo-notes-\(UUID().uuidString)"
      let defaults = try #require(UserDefaults(suiteName: name))
      suites.append(name)
      // 便签插件添加着（整页不灰）
      defaults.set(true, forKey: Feature.notes.prefsKey)
      for (key, value) in values { defaults.set(value, forKey: key) }
      return defaults
    }
    let usual = try prefs([:])

    // MARK: 便签大小的缩略图
    let thumbnails = VStack(spacing: 10) {
      ForEach(NoteDeckOptions.Edge.allCases, id: \.self) { edge in
        HStack(spacing: 10) {
          ForEach(NoteDeckOptions.NoteSize.allCases, id: \.self) { size in
            NoteSizeThumbnail(size: size, edge: edge)
              .frame(width: ThumbnailMetrics.size.width, height: ThumbnailMetrics.size.height)
              .clipShape(RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous))
          }
        }
      }
    }
    for dark in [false, true] {
      try snapshot(
        thumbnails.padding(20), size: NSSize(width: 380, height: 150), dark: dark,
        to: "\(out)/notes-demo-thumbnails\(dark ? "-dark" : "").png")
    }

    // MARK: 整页
    let navigation = SettingsNavigation(defaults: nil)
    let deckNavigation = SettingsNavigation(defaults: nil)
    deckNavigation.path = [SettingsSubpage.notesDeck.route]
    let displays = ["内建视网膜显示器", "DELL U2720Q"]
    let pages: [(String, AnyView, CGFloat)] = [
      (
        "notes-demo-page",
        AnyView(NotesTab(openNotes: {}, displays: displays).environment(navigation)),
        1000
      ),
      (
        "notes-demo-page-deck",
        AnyView(NotesTab(openNotes: {}, displays: displays).environment(deckNavigation)), 1240
      ),
      (
        "notes-demo-intro",
        AnyView(
          NavigationStack {
            PluginIntroPage(plugin: .notes, granted: { _ in true })
          }.environment(navigation)), 760
      ),
    ]
    for (name, view, height) in pages {
      for dark in [false, true] {
        try snapshot(
          view.defaultAppStorage(usual), size: NSSize(width: 640, height: height), dark: dark,
          to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }
  }
}
