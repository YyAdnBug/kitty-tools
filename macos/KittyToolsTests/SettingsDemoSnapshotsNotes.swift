// 「设置的演示」最后一批（便签页、「屏幕边缘」子页、便签插件的介绍页）的截图自检：便签页那块舞台一段段摆出来（几种设置下的
// 关键几步），「屏幕边缘」舞台换成的每一段（开着 / 关着），便签大小的四张缩略图，两页和介绍页各拍一整页。浅 / 深各一张，英文加
// -testLanguage en -testRegion US；十几秒，图以 notes-demo- 开头：
// -only-testing:'KittyToolsTests/SnapshotProbeTests/settingsDemosNotes()'。偏好全在临时偏好域里，不碰 Dev 版的。

import AppKit
import Carbon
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
    func sheet(_ name: String, _ views: [AnyView], width: CGFloat = 640) throws {
      for dark in [false, true] {
        try snapshot(
          VStack(spacing: 10) { ForEach(views.indices, id: \.self) { views[$0] } }.padding(20),
          size: NSSize(width: width, height: CGFloat(views.count) * 130 + 30),
          dark: dark, to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }

    // 默认的；另一种（特大、宽松、Markdown 关着、设了全部便签的键、清掉了快速记一条的键、那叠在左边）
    let usual = try prefs([:])
    let other = try prefs([
      Prefs.notesFontSize: 20, Prefs.notesLineSpacing: NoteStyles.Spacing.relaxed.rawValue,
      Prefs.notesMarkdown: false, Prefs.notesDeckEdge: NoteDeckOptions.Edge.left.rawValue,
      HotKeyAction.noteAll.prefsKey: HotKeyAction.stored(
        HotKey(keyCode: kVK_ANSI_A, modifiers: optionKey | cmdKey)),
      HotKeyAction.noteCapture.prefsKey: HotKeyAction.stored(nil),
    ])
    let small = try prefs([
      Prefs.notesFontSize: 13, Prefs.notesLineSpacing: NoteStyles.Spacing.compact.rawValue,
    ])

    // MARK: 便签页的舞台
    typealias PageRow = (NotesDemoScene, NotesDemoFrame, UserDefaults)
    let textRows: [PageRow] = [
      (.markdown, .init(beat: 0), usual),
      (.markdown, .still(.markdown), usual),
      (.markdown, .still(.markdown), other),
      (.fontSize, .init(beat: 0), usual),
      (.fontSize, .still(.fontSize), other),
      (.fontSize, .still(.fontSize), small),
      (.lineSpacing, .init(beat: 0), other),
      (.lineSpacing, .still(.lineSpacing), other),
      (.lineSpacing, .still(.lineSpacing), small),
    ]
    let keyRows: [PageRow] = [
      (.openAll, .init(beat: 1), usual),
      (.openAll, .still(.openAll), usual),
      (.openAll, .still(.openAll), other),
      (.keys, .init(beat: 1), usual),
      (.keys, .still(.keys), usual),
      (.keys, .init(beat: 3), usual),
      (.keys, .init(beat: 4), usual),
      (.keys, .init(beat: 4), other),
      (.exportMarkdown, .init(beat: 0), usual),
      (.exportMarkdown, .still(.exportMarkdown), usual),
      (.importMarkdown, .init(beat: 0), usual),
      (.importMarkdown, .still(.importMarkdown), usual),
    ]
    func page(_ rows: [PageRow]) -> [AnyView] {
      rows.map { scene, frame, defaults in
        AnyView(NotesDemo(staged: (scene, frame)).defaultAppStorage(defaults))
      }
    }
    try sheet("notes-demo-text", page(textRows))
    try sheet("notes-demo-keys", page(keyRows))

    // MARK: 「屏幕边缘」的舞台
    let deckOn = try prefs([
      Prefs.notesDeckAlwaysFanned: true, Prefs.notesDeckHidesPill: true,
      Prefs.notesDeckPreview: false, Prefs.notesDeckOpensOnHover: true,
      Prefs.notesDeckOverFullScreen: true, Prefs.notesDeckNoteSize: "extraLarge",
      Prefs.notesDeckDisplay: "all",
    ])
    let hidden = try prefs([
      Prefs.notesDeckHidesPill: true, Prefs.notesDeckNoteSize: "small",
      Prefs.notesDeckDisplay: "chosen", Prefs.notesDeckChosenDisplay: "DELL U2720Q",
      Prefs.notesDeckEdge: "left", Prefs.notesDeckStyle: "chips",
    ])
    let noPreview = try prefs([Prefs.notesDeckPreview: false])
    func stage(_ scene: PreviewScene, _ step: Int, _ defaults: UserDefaults) -> AnyView {
      AnyView(
        PreviewStage(still: .notesDeck, staged: (scene, step)).defaultAppStorage(defaults))
    }
    let deckRows: [AnyView] = [
      stage(.notes(.display), 0, usual), stage(.notes(.display), 1, usual),
      stage(.notes(.display), 1, deckOn), stage(.notes(.display), 1, hidden),
      stage(.notes(.alwaysFanned), 0, usual), stage(.notes(.alwaysFanned), 2, usual),
      stage(.notes(.alwaysFanned), 2, deckOn), stage(.notes(.alwaysFanned), 2, hidden),
      stage(.notes(.hidesPill), 0, usual), stage(.notes(.hidesPill), 0, hidden),
      stage(.notes(.hidesPill), 2, hidden), stage(.notes(.hidesPill), 2, deckOn),
    ]
    let hoverRows: [AnyView] = [
      stage(.notes(.preview), 1, usual), stage(.notes(.preview), 2, usual),
      stage(.notes(.preview), 2, hidden), stage(.notes(.preview), 2, noPreview),
      stage(.notes(.preview), 2, deckOn),
      stage(.notes(.opensOnHover), 2, usual), stage(.notes(.opensOnHover), 3, usual),
      stage(.notes(.opensOnHover), 2, noPreview),
      stage(.notes(.opensOnHover), 2, deckOn),
      stage(.notes(.overFullScreen), 0, usual), stage(.notes(.overFullScreen), 2, usual),
      stage(.notes(.overFullScreen), 2, deckOn),
      stage(.notes(.noteSize), 1, usual), stage(.notes(.noteSize), 2, usual),
      stage(.notes(.noteSize), 2, deckOn), stage(.notes(.noteSize), 2, hidden),
      stage(.notesDeck, 0, deckOn), stage(.notesDeck, 2, deckOn),
    ]
    try sheet("notes-demo-deck", deckRows)
    try sheet("notes-demo-hover", hoverRows)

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
            PluginIntroPage(plugin: .notes, granted: { _ in true }, stillPreview: true)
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
