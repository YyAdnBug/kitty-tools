// 「设置的演示」第 3 批（翻译页）留下的截图自检：截图翻译那一行的两张缩略图，和翻译页、三个子页、「高级…」、
// 服务详情页整页（功能开着；ⓘ 里的小舞台 2026-12-21 删了）。浅 / 深各一张，英文加
// -testLanguage en -testRegion US；几十秒，图以 settings-demo-translate- 开头：
// -only-testing:'KittyToolsTests/SnapshotProbeTests/settingsDemosTranslate()'。偏好全在临时偏好域里，服务列表是摆的一份
// （不读也不写用户的），不碰 Dev 版的偏好和钥匙串。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

extension SnapshotProbeTests {
  @Test(.enabled(if: directory != nil)) func settingsDemosTranslate() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    var suites: [String] = []
    defer {
      for name in suites { UserDefaults(suiteName: name)?.removePersistentDomain(forName: name) }
    }
    func prefs(_ values: [String: Any]) throws -> UserDefaults {
      let name = "kitty-snapshot-demo-translate-\(UUID().uuidString)"
      let defaults = try #require(UserDefaults(suiteName: name))
      suites.append(name)
      defaults.set(true, forKey: Feature.translate.prefsKey)  // 整页不灰
      for (key, value) in values { defaults.set(value, forKey: key) }
      return defaults
    }

    // 摆的服务列表：智谱、DeepL、微软开着，有道词典关着
    var deepl = TranslateService.builtin(.deepl)
    deepl.isEnabled = true
    var microsoft = TranslateService.builtin(.microsoft)
    microsoft.isEnabled = true
    var youdao = TranslateService.builtin(.youdaoDict)
    youdao.isEnabled = false
    let services = TranslateServiceStore(services: [.zhipu, deepl, microsoft, youdao])

    let usual = try prefs([:])

    // 截图翻译那一行的两张缩略图（两种选中）
    let thumbnails: [AnyView] = [false, true].map { overlay in
      AnyView(
        Form {
          ThumbnailRow(
            title: "截图翻译", caption: "译文按原来的位置盖回图上", options: [false, true],
            name: { $0 ? String(localized: "盖回原图") : String(localized: "在浮窗里看") },
            selection: .constant(overlay)
          ) { TranslateOverlayThumbnail(overlay: $0) }
        }
        .formStyle(.grouped))
    }

    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      try snapshot(
        VStack(spacing: 0) { ForEach(thumbnails.indices, id: \.self) { thumbnails[$0] } },
        size: NSSize(width: 560, height: 230), dark: dark,
        to: "\(out)/settings-demo-translate-thumbnails\(suffix).png")
    }

    // 整页（功能开着）：翻译页、三个子页、「高级…」、服务详情（写了附加要求的智谱）
    let speaker = Speaker()
    let historyStore = try HistoryStore(db: Database(path: ":memory:"))
    let navigation = SettingsNavigation(defaults: nil)  // 换页不写用户的偏好
    var explaining = TranslateService.zhipu
    explaining.extraPrompt = "术语保留英文；每个词多给一个例句"
    let detailStore = TranslateServiceStore(services: [explaining, deepl])
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      navigation.path = []
      try snapshot(
        TranslateTab(services: services, history: historyStore, speaker: speaker)
          .defaultAppStorage(usual).environment(navigation),
        size: NSSize(width: 590, height: 1300), dark: dark,
        to: "\(out)/settings-demo-translate-page\(suffix).png")
      for subpage in [SettingsSubpage.translateServices, .translateLookup, .translateHistory] {
        navigation.path = [subpage.route]
        try snapshot(
          TranslateTab(services: services, history: historyStore, speaker: speaker)
            .defaultAppStorage(usual).environment(navigation),
          size: NSSize(width: 590, height: 760), dark: dark,
          to:
            "\(out)/settings-demo-translate-\(subpage.rawValue.replacing(".", with: "-"))\(suffix).png"
        )
      }
      navigation.path = []
      try snapshot(
        TranslateTab(
          services: services, history: historyStore, speaker: speaker, drawsAdvanced: true
        )
        .defaultAppStorage(usual).environment(navigation),
        size: NSSize(width: 480, height: 520), dark: dark,
        to: "\(out)/settings-demo-translate-advanced\(suffix).png")
      try snapshot(
        TranslateServiceDetail(store: detailStore, id: explaining.id).defaultAppStorage(usual),
        size: NSSize(width: 590, height: 720), dark: dark,
        to: "\(out)/settings-demo-translate-detail\(suffix).png")
    }
  }
}
