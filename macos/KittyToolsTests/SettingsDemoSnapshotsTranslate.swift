// 「设置的演示」第 3 批（翻译页）的截图自检：页头舞台换成的每一段（几种设置下的关键几步）、三个子页的舞台、ⓘ 弹出框里的小舞台、
// 截图翻译那一行的两张缩略图，和翻译页、三个子页、「高级…」、服务详情页整页（功能开着）。浅 / 深各一张，英文加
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
    let none = TranslateServiceStore(services: [youdao])

    // 默认的；另一种（日语 / 英语、每次复制、自动复制、盖回原图、复制原文、词典和词典式回答都关、系统英音、0.6×、历史关、1000 条）；
    // 再一种（连按两下 ⌘C、开着复制原文没开自动复制、真人英音、1.25×、不限）
    let usual = try prefs([:])
    let other = try prefs([
      Prefs.translateFirst: Lang.ja.rawValue, Prefs.translateSecond: Lang.en.rawValue,
      Prefs.translateCopyToTranslate: true, Prefs.translateAutoCopy: true,
      Prefs.translateScreenshotOverlay: true, Prefs.translateCopyRecognized: true,
      Prefs.translateSystemDictionary: false, Prefs.translateWordMode: false,
      Prefs.translateWordRecording: false, Prefs.translateWordAccent: "uk",
      Prefs.translateSpeechSpeed: 0.6, Prefs.translateHistoryEnabled: false,
      Prefs.translateHistoryLimit: 1000,
    ])
    let third = try prefs([
      Prefs.translateCopyTwice: true, Prefs.translateCopyRecognized: true,
      Prefs.translateWordAccent: "uk", Prefs.translateSpeechSpeed: 1.25,
      Prefs.translateHistoryLimit: 0,
    ])
    func stage(
      _ scene: TranslatePreview, _ step: Int, _ defaults: UserDefaults,
      _ store: TranslateServiceStore = services
    ) -> AnyView {
      AnyView(
        PreviewStage(still: .translatePopup, staged: (.translate(scene), step), notch: false)
          .defaultAppStorage(defaults).environment(store))
    }
    let main: [AnyView] = [
      stage(.languages, 1, usual), stage(.languages, 2, usual), stage(.languages, 2, other),
      stage(.services, 1, usual), stage(.services, 1, usual, none),
      stage(.copy, 1, usual), stage(.copy, 1, other), stage(.copy, 3, other),
      stage(.copy, 2, third), stage(.copy, 3, third),
    ]
    let behavior: [AnyView] = [
      stage(.autoCopy, 0, other), stage(.autoCopy, 2, other), stage(.autoCopy, 3, usual),
      stage(.overlay, 1, usual), stage(.overlay, 2, usual), stage(.overlay, 2, other),
      stage(.copyRecognized, 1, other), stage(.copyRecognized, 2, other),
      stage(.copyRecognized, 3, other), stage(.copyRecognized, 3, third),
      stage(.copyRecognized, 3, usual),
    ]
    let keys: [AnyView] = [
      stage(.keys, 0, usual), stage(.keys, 1, usual), stage(.keys, 2, usual),
      stage(.keys, 3, usual),
    ]
    let lookup: [AnyView] = [
      stage(.dictionary, 1, usual), stage(.dictionary, 1, other),
      stage(.wordMode, 1, usual), stage(.wordMode, 1, other),
      stage(.dictionaryApp, 0, usual), stage(.dictionaryApp, 2, usual),
      stage(.pronunciation, 1, usual), stage(.pronunciation, 2, other),
      stage(.pronunciation, 2, third),
      stage(.speechSpeed, 3, usual), stage(.speechSpeed, 3, other), stage(.speechSpeed, 3, third),
    ]
    let history: [AnyView] = [
      stage(.history, 0, usual), stage(.history, 2, usual), stage(.history, 3, other),
      stage(.historyLimit, 0, usual), stage(.historyLimit, 1, usual),
      stage(.historyLimit, 1, other), stage(.historyLimit, 1, third),
      stage(.historyExport, 0, usual), stage(.historyExport, 1, usual),
      stage(.historyExport, 2, usual), stage(.historyExport, 3, usual),
    ]

    // ⓘ 弹出框（D7）：说明照真的写（目录里的原文当 key）
    func popover(_ text: String, _ demo: some View) -> AnyView {
      AnyView(InfoDemoPopover(text: Self.key(text)) { demo })
    }
    let size = "拖左右两边改宽度，拖下边改最高多高（内容少时照样变矮）。"
    let newlines = "PDF 里复制出来的文字常常一行一断：开着时先把同一段里的行接起来再翻，空行照样分段。"
    let enable = "开着时翻译浮窗里多一张它的结果卡，按服务列表里的顺序排。"
    let prompt = "比如写「更口语一些」「术语保留英文」，翻译、查词、讲解时都照着做。"
    let explain = "只讲译成第一语言的一句外文；几句话、长段落照常只给译文。"
    let popovers: [AnyView] = [
      popover(size, TranslatePanelSizeDemo(staged: 0)),
      popover(size, TranslatePanelSizeDemo(staged: 2)),
      popover(newlines, RemoveNewlinesDemo(on: true, staged: 1)),
      popover(newlines, RemoveNewlinesDemo(on: false, staged: 1)),
      popover(enable, ServiceEnableDemo(service: deepl, on: true, staged: 1)),
      popover(enable, ServiceEnableDemo(service: youdao, on: false, staged: 2)),
      popover(explain, ExplainSentencesDemo(service: .zhipu, on: true, staged: 2)),
      popover(explain, ExplainSentencesDemo(service: .zhipu, on: false, staged: 2)),
      popover(prompt, ExtraPromptDemo(written: true, staged: 2)),
      popover(prompt, ExtraPromptDemo(written: false, staged: 3)),
    ]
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
      for (name, views) in [
        ("main", main), ("behavior", behavior), ("keys", keys), ("lookup", lookup),
        ("history", history),
      ] {
        try snapshot(
          VStack(spacing: 10) { ForEach(views.indices, id: \.self) { views[$0] } }.padding(20),
          size: NSSize(width: 600, height: CGFloat(views.count) * 130 + 30),
          dark: dark, to: "\(out)/settings-demo-translate-\(name)\(suffix).png")
      }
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
        to: "\(out)/settings-demo-translate-popovers\(suffix).png")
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
