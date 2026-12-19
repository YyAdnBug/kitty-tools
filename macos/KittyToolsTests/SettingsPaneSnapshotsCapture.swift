// 右边的演示窗格推到截图、录制、转文字、状态屏四页（2026-12-18，ScreenshotPane / ScreenshotSubpagePane / RecordPane /
// TranscribePane / StatusScreenPane）的截图自检：整扇设置窗（带标题栏和工具栏、宽 1060）停在这四页和截图的两个子页——没停在任何
// 一行、停在几行（卡片在不同高度、描圈在不同部位）、刚改了一项（之前 / 之后两帧）、窗口窄了（窗格收起、页头退回那一条）、深色；
// 外加每一页每一行那张卡的画廊（过程类另摆前几步）。英文加 -testLanguage en -testRegion US。几分钟，图以 settings-pane-capture-
// 开头：-only-testing:'KittyToolsTests/SnapshotProbeTests/settingsPaneCapture()'。
// 偏好全在临时偏好域里（导航状态也用它），状态列表也写在临时域里（状态屏页传固定的那份，不读钥匙串），不碰 Dev 版的偏好。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

extension SnapshotProbeTests {
  @Test(.enabled(if: directory != nil)) func settingsPaneCapture() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    var suites: [String] = []
    defer { for name in suites { TestDefaults.remove(name) } }
    var meeting = StatusPreset.new(id: "meeting")
    meeting.title = "开会中"
    meeting.detail = "三点回来"
    meeting.symbol = "busts"
    let statuses = [meeting] + StatusPreset.builtIn
    func prefs(_ values: [String: Any]) throws -> UserDefaults {
      let name = TestDefaults.name("kitty-snapshot-pane-capture")
      let defaults = try #require(UserDefaults(suiteName: name))
      suites.append(name)
      for feature in [Feature.screenshot, .record, .transcribe, .statusScreen] {
        defaults.set(true, forKey: feature.prefsKey)
      }
      defaults.set(StatusPreset.encoded(statuses), forKey: Prefs.statusScreenPresets)
      for (key, value) in values { defaults.set(value, forKey: key) }
      return defaults
    }
    let center = TranscribeCenter(
      dataDirectory: URL.temporaryDirectory.appending(path: "kitty-snap-pane-capture"))

    /// 整扇设置窗：停在 page（推进到 path）、指着 item / detail（nil = 没停过），过程摆到 step
    func window(
      _ name: String, page: SettingsPage = .screenshot, path: [String] = [],
      defaults: UserDefaults, item: SettingsItem?, detail: String? = nil, step: Int? = nil,
      size: NSSize = SettingsPane.firstWindow, dark: Bool = false
    ) throws {
      let file = "\(out)/settings-pane-capture-\(name)\(dark ? "-dark" : "").png"
      guard Self.wants(file) else { return }
      let navigation = SettingsNavigation(defaults: defaults)
      navigation.page = page
      navigation.path = path
      navigation.pane.fits = size.width >= SettingsPane.minWindowWidth
      if let item { navigation.pane.point(at: item, detail: detail, frame: nil) }
      let root = SettingsRoot(navigation: navigation) { page in
        switch page {
        case .screenshot: AnyView(ScreenshotTab(shots: nil))
        case .record: AnyView(RecordTab())
        case .transcribe: AnyView(TranscribeTab(center: center, hotKeys: HotKeyCenter()))
        case .statusScreen: AnyView(StatusScreenTab(fixed: statuses))
        default: AnyView(EmptyView())
        }
      } onboarding: {
        AnyView(EmptyView())
      }
      .environment(\.paneStaged, step)
      .defaultAppStorage(defaults)
      let titled = CapturePaneSnapshotWindow(contentViewController: .windowContent(root))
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
    // 另一种：晾衣绳、拷成 JPG 文件、在图上选字、选过文件夹、快门声关、居中、连网页里的也认、保持原色、不出提示、圆角 16、
    // 不带阴影、带指针、藏桌面图标、历史 7 天 / 1 GB，录屏不倒数、不显示光标、只显示快捷键、标准清晰度、显示点按和按键、
    // 两路都录、选过麦克风，转文字英文、词表、边录边出字和跟着改，状态屏直接进入、动画关、不提示怎么退出、不下载表情
    let other = try prefs([
      Prefs.screenshotPlacement: Prefs.ShotPlacement.clothesline.rawValue,
      Prefs.screenshotCopyAs: "file", Prefs.screenshotSavesJPEG: true,
      Prefs.screenshotPicksText: true,
      Prefs.screenshotSaveDirectory: "/tmp/kitty-snapshot/截图收件箱",
      Prefs.screenshotSaveDirectoryName: "截图收件箱", Prefs.screenshotShutterSound: false,
      Prefs.screenshotToolbarAlign: "center", Prefs.screenshotFindsElements: true,
      Prefs.screenshotFindsWebElements: true, Prefs.screenshotKeepsColors: true,
      Prefs.screenshotShowsHint: false, Prefs.screenshotCornerRadius: 16.0,
      Prefs.screenshotWindowShadow: false, Prefs.screenshotCursor: true,
      Prefs.captureHideDesktopIcons: true, Prefs.shotHistoryDays: 7,
      Prefs.shotHistoryMegabytes: 1024, Prefs.screenRecordCountdown: 0,
      Prefs.screenRecordShowsCursor: false, Prefs.screenRecordKeysShortcutsOnly: true,
      Prefs.screenRecordSharpness: ScreenRecorder.Sharpness.standard.rawValue,
      Prefs.screenRecordShowsClicks: true, Prefs.screenRecordShowsKeys: true,
      Prefs.screenRecordMicrophone: true,
      Prefs.audioRecordSource: AudioRecorder.Source.both.rawValue,
      Prefs.screenRecordMicrophoneDevice: "snapshot-microphone",
      Prefs.transcribeLanguage: "en_US", Prefs.transcribeGlossary: "SwiftUI\n张伟",
      Prefs.transcribeLive: true, Prefs.transcribeLiveCorrect: true,
      Prefs.statusScreenHotKeyEntersFirst: true, Prefs.statusScreenAnimations: false,
      Prefs.statusScreenExitHint: false, Prefs.emojiPackDownloads: false,
    ])
    let noHistory = try prefs([Prefs.shotHistory: false])
    let none = try prefs([Prefs.screenshotPlacement: Prefs.ShotPlacement.none.rawValue])
    let windows = try prefs([Prefs.screenshotFindsElements: true])
    let capture = [SettingsSubpage.screenshotCapture.route]
    let history = [SettingsSubpage.screenshotHistory.route]

    // MARK: 截图
    for dark in [false, true] {
      try window("rest", defaults: usual, item: nil, dark: dark)
      try window("placement", defaults: usual, item: .screenshotPlacement, dark: dark)
    }
    // 刚改了一项：截完图放哪，改之前（角落）/ 改之后（晾衣绳）；都不要
    try window("placement-after", defaults: other, item: .screenshotPlacement)
    try window("placement-none", defaults: none, item: .screenshotPlacement)
    try window("reveal", defaults: other, item: .screenshotClotheslineReveal, step: 1)
    try window("copyas-before", defaults: usual, item: .screenshotCopyAs)
    try window("copyas-after", defaults: other, item: .screenshotCopyAs)
    try window("picks", defaults: other, item: .screenshotPicksText)
    try window("save", defaults: other, item: .screenshotSaveFolder, step: 1, size: tall)
    try window("keys", defaults: usual, item: .screenshotKeys, step: 1, size: tall)
    try window("narrow", defaults: usual, item: .screenshotCopyAs, size: narrow)
    // 子页：框选与截取
    try window("loupe", path: capture, defaults: usual, item: .screenshotLoupe)
    try window("toolbar-before", path: capture, defaults: usual, item: .screenshotToolbar)
    try window("toolbar-after", path: capture, defaults: other, item: .screenshotToolbar)
    try window("elements", path: capture, defaults: windows, item: .screenshotElements)
    try window(
      "elements-web", path: capture, defaults: other, item: .screenshotElements, dark: true)
    try window("hint", path: capture, defaults: usual, item: .screenshotHint)
    try window("shadow", path: capture, defaults: usual, item: .screenshotWindowShadow, size: tall)
    try window("cursor", path: capture, defaults: other, item: .screenshotCursor, size: tall)
    try window(
      "hide-desktop", path: capture, defaults: other, item: .screenshotHideDesktop, size: tall)
    // 子页：截图历史（靠下的行：卡片底边和那一行底边齐平）
    try window("history", path: history, defaults: usual, item: .screenshotHistory)
    try window("history-off", path: history, defaults: noHistory, item: .screenshotHistory)
    try window(
      "history-days", path: history, defaults: other, item: .screenshotHistoryDays, step: 1)
    try window(
      "history-clear", path: history, defaults: usual, item: .screenshotHistoryClear, step: 2)

    // MARK: 录制
    for dark in [false, true] {
      try window("record-rest", page: .record, defaults: usual, item: nil, dark: dark)
    }
    try window("record-countdown", page: .record, defaults: usual, item: .recordCountdown, step: 0)
    try window("record-keys-before", page: .record, defaults: usual, item: .recordKeysShown)
    try window("record-keys-after", page: .record, defaults: other, item: .recordKeysShown)
    try window("record-cursor", page: .record, defaults: usual, item: .recordCursor)
    try window("record-sharpness", page: .record, defaults: other, item: .recordSharpness)
    try window(
      "record-source", page: .record, defaults: other, item: .recordAudioSource, size: tall)
    try window("record-mic", page: .record, defaults: usual, item: .recordMicrophone, size: tall)
    try window("record-save", page: .record, defaults: usual, item: .recordSaveFolder, step: 1)
    try window("record-shortcuts", page: .record, defaults: usual, item: .recordKeys, step: 2)
    try window("record-narrow", page: .record, defaults: usual, item: .recordCursor, size: narrow)

    // MARK: 转文字
    for dark in [false, true] {
      try window("transcribe-rest", page: .transcribe, defaults: usual, item: nil, dark: dark)
    }
    try window(
      "transcribe-language", page: .transcribe, defaults: other, item: .transcribeLanguage)
    try window(
      "transcribe-open", page: .transcribe, defaults: usual, item: .transcribeOpen, step: 0)
    try window(
      "transcribe-glossary", page: .transcribe, defaults: other, item: .transcribeGlossary)
    try window("transcribe-live-off", page: .transcribe, defaults: usual, item: .transcribeLive)
    try window(
      "transcribe-correct", page: .transcribe, defaults: other, item: .transcribeLiveCorrect,
      step: 1, dark: true)

    // MARK: 状态屏
    for dark in [false, true] {
      try window("status-rest", page: .statusScreen, defaults: usual, item: nil, dark: dark)
    }
    try window(
      "status-list", page: .statusScreen, defaults: usual, item: .statusList, detail: "back")
    try window(
      "status-enters-before", page: .statusScreen, defaults: usual, item: .statusEntersFirst,
      step: 1)
    try window(
      "status-enters-after", page: .statusScreen, defaults: other, item: .statusEntersFirst,
      step: 1)
    try window("status-animations", page: .statusScreen, defaults: usual, item: .statusAnimations)
    try window(
      "status-exit", page: .statusScreen, defaults: usual, item: .statusExit, step: 1, size: tall)
    try window(
      "status-hint-off", page: .statusScreen, defaults: other, item: .statusExitHint, size: tall)

    // MARK: 画廊：每一页每一行那张卡（过程类摆最后一步）；另一张摆过程的前几步和另一种设置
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
        dark: dark, to: "\(out)/settings-pane-capture-\(name)\(dark ? "-dark" : "").png")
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
    let pages: [(String, SettingsPage)] = [
      ("screenshot", .screenshot), ("record", .record), ("transcribe", .transcribe),
      ("status", .statusScreen),
    ]
    for (name, page) in pages {
      for dark in [false, true] {
        try gallery(
          "\(name)-cards", items(page).map { card(page, $0, step: nil, usual) }, dark: dark)
      }
      try gallery(
        "\(name)-steps",
        steps(page, usual) + items(page).map { card(page, $0, step: nil, other) }
          + (page == .statusScreen
            ? statuses.prefix(4).map { card(page, .statusList, detail: $0.id, step: nil, usual) }
            : []),
        dark: false)
    }
  }
}

/// 截图自检：有标题栏的窗口摆在屏外（系统默认会把它挪回屏幕里）
private final class CapturePaneSnapshotWindow: NSWindow {
  override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect {
    frameRect
  }
}
