// 右边的演示窗格推到全部页（2026-12-18，第 1 路「Text」：翻译、片段、便签、提醒、快捷键、关于，连它们推进的子页）的截图自检：
// 整扇设置窗（带标题栏和工具栏、宽 1060）停在这几页——没停在任何一行、停在几行（卡片在不同高度、描圈在不同部位）、刚改了一项
// （之前 / 之后两帧）、窗口窄了（窗格收起、页头退回那一条）、子页、深色；外加每一页每一行那张卡的画廊（过程类另摆前几步）。
// 英文加 -testLanguage en -testRegion US。图以 settings-pane-text- 开头（只看一页加 TEST_RUNNER_KITTY_SNAPSHOT_ONLY=settings-pane-text-notes 这类前缀）：
// -only-testing:'KittyToolsTests/SnapshotProbeTests/settingsPaneText()'。
// 偏好全在临时偏好域里（导航状态也用它：换页、窗格开关写进去的都是临时的），不碰 Dev 版的。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

extension SnapshotProbeTests {
  @Test(.enabled(if: directory != nil)) func settingsPaneText() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    var suites: [String] = []
    defer { for name in suites { TestDefaults.remove(name) } }
    // 服务列表：智谱、DeepL、Google 开着（浮窗里三张卡）
    var deepl = TranslateService.builtin(.deepl)
    deepl.isEnabled = true
    var google = TranslateService.builtin(.google)
    google.isEnabled = true
    let services = [TranslateService.zhipu, deepl, google]
    let servicesData = try JSONEncoder().encode(services)
    func prefs(_ values: [String: Any]) throws -> UserDefaults {
      let name = TestDefaults.name("kitty-snapshot-pane-text")
      let defaults = try #require(UserDefaults(suiteName: name))
      suites.append(name)
      for feature in [Feature.translate, .snippets, .notes, .reminders, .island] {
        defaults.set(true, forKey: feature.prefsKey)
      }
      defaults.set(servicesData, forKey: TranslateServiceStore.key)
      for (key, value) in values { defaults.set(value, forKey: key) }
      return defaults
    }
    let dir = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)
    try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: dir) }
    let store = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: dir))
    let history = try HistoryStore(db: Database(path: ":memory:"))
    let serviceStore = TranslateServiceStore(services: services)
    let speaker = Speaker()
    let center = HotKeyCenter()
    let now = Calendar.current.date(bySettingHour: 9, minute: 30, second: 0, of: .now) ?? .now
    let reminderList = Array(Reminder.examples)

    /// 整扇设置窗：停在 page（推进到 path）、指着 item / detail（nil = 没停过），过程摆到 step
    func window(
      _ name: String, page: SettingsPage, path: [String] = [], defaults: UserDefaults,
      item: SettingsItem?, detail: String? = nil, step: Int? = nil,
      size: NSSize = SettingsPane.firstWindow, dark: Bool = false
    ) throws {
      let file = "\(out)/settings-pane-text-\(name)\(dark ? "-dark" : "").png"
      guard Self.wants(file) else { return }
      let navigation = SettingsNavigation(defaults: defaults)
      navigation.page = page
      navigation.path = path
      navigation.pane.fits = size.width >= SettingsPane.minWindowWidth
      if let item { navigation.pane.point(at: item, detail: detail, frame: nil) }
      let root = SettingsRoot(navigation: navigation) { page in
        switch page {
        case .translate:
          AnyView(TranslateTab(services: serviceStore, history: history, speaker: speaker))
        case .snippets: AnyView(SnippetsTab(store: store))
        case .notes: AnyView(NotesTab(openNotes: {}, displays: ["Studio Display", "DELL U2723QE"]))
        case .reminders:
          AnyView(RemindersTab(fixed: reminderList, now: now, plugins: [.reminders, .island]))
        case .hotkeys: AnyView(HotkeysTab(center: center))
        case .about: AnyView(AboutTab(updater: Updater()))
        default: AnyView(EmptyView())
        }
      } onboarding: {
        AnyView(EmptyView())
      }
      .environment(\.paneStaged, step)
      .defaultAppStorage(defaults)
      let titled = TextPaneSnapshotWindow(contentViewController: .windowContent(root))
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

    // MARK: 翻译
    let translate = SettingsPage.translate
    let translateOther = try prefs([
      Prefs.translatePanelPosition: "mouse", Prefs.translateCopyTwice: true,
      Prefs.translateAutoCopy: true, Prefs.translateScreenshotOverlay: true,
      Prefs.translateCopyRecognized: true, Prefs.translateSystemDictionary: false,
      Prefs.translateWordMode: false, Prefs.translateHistoryEnabled: false,
      Prefs.translateWordAccent: "uk", Prefs.translateSpeechSpeed: 0.75,
    ])
    let lookup = [SettingsSubpage.translateLookup.route]
    let historyPath = [SettingsSubpage.translateHistory.route]
    for dark in [false, true] {
      try window("translate-rest", page: translate, defaults: usual, item: nil, dark: dark)
      try window(
        "translate-lookup", page: translate, path: lookup, defaults: usual,
        item: .translateSystemDictionary, dark: dark)
    }
    try window("translate-first", page: translate, defaults: usual, item: .translateFirst)
    try window(
      "translate-position", page: translate, defaults: translateOther,
      item: .translatePanelPosition)
    try window(
      "translate-services-push", page: translate, defaults: usual, item: .translateServices,
      detail: "push")
    try window(
      "translate-copy", page: translate, defaults: translateOther, item: .translateCopyToTranslate,
      step: 3, size: tall)
    // 刚改了一项：截图翻译，在浮窗里看（之前）/ 盖回原图（之后）
    try window(
      "translate-overlay-before", page: translate, defaults: usual, item: .translateOverlay,
      size: tall)
    try window(
      "translate-overlay-after", page: translate, defaults: translateOther, item: .translateOverlay,
      size: tall)
    try window(
      "translate-recognized", page: translate, defaults: translateOther,
      item: .translateCopyRecognized, step: 1, size: tall)
    try window(
      "translate-keys", page: translate, defaults: usual, item: .translateKeys, step: 1, size: tall)
    try window(
      "translate-pronunciation", page: translate, path: lookup, defaults: translateOther,
      item: .translatePronunciation)
    try window(
      "translate-speed", page: translate, path: lookup, defaults: translateOther,
      item: .translateSpeechSpeed)
    try window(
      "translate-dict-app", page: translate, path: lookup, defaults: usual,
      item: .translateDictionaryApp, step: 1)
    try window(
      "translate-history-limit", page: translate, path: historyPath, defaults: usual,
      item: .translateHistoryLimit, step: 1)
    try window(
      "translate-history-export", page: translate, path: historyPath, defaults: usual,
      item: .translateHistoryExport, dark: true)
    try window(
      "translate-services", page: translate, path: [SettingsSubpage.translateServices.route],
      defaults: usual, item: .translateServices)
    try window(
      "translate-narrow", page: translate, defaults: usual, item: .translateAutoCopy, size: narrow)

    // MARK: 片段
    let snippetsOff = try prefs([Prefs.clipboardSnippetExpand: false])
    try window("snippets-rest", page: .snippets, defaults: usual, item: nil)
    try window("snippets-typing", page: .snippets, defaults: usual, item: .snippetsExpand, step: 3)
    try window(
      "snippets-expanded", page: .snippets, defaults: usual, item: .snippetsExpand, step: 6,
      dark: true)
    try window("snippets-off", page: .snippets, defaults: snippetsOff, item: .snippetsExpand)

    // MARK: 便签
    let notes = SettingsPage.notes
    let notesOther = try prefs([
      Prefs.notesMarkdown: false, Prefs.notesFontSize: 20,
      Prefs.notesLineSpacing: NoteStyles.Spacing.relaxed.rawValue,
      Prefs.notesDeckEdge: NoteDeckOptions.Edge.left.rawValue,
      Prefs.notesDeckStyle: NoteDeckOptions.TabStyle.chips.rawValue,
      Prefs.notesDeckSize: NoteDeckOptions.Size.large.rawValue,
      Prefs.notesDeckAlwaysFanned: true, Prefs.notesDeckOverFullScreen: true,
      Prefs.notesDeckNoteSize: NoteDeckOptions.NoteSize.extraLarge.rawValue,
      Prefs.notesDeckDisplay: NoteDeckOptions.DisplayMode.all.rawValue, Prefs.notesDeckSense: 44,
    ])
    let deckPath = [SettingsSubpage.notesDeck.route]
    for dark in [false, true] {
      try window("notes-rest", page: notes, defaults: usual, item: nil, dark: dark)
      try window(
        "notes-deck-preview", page: notes, path: deckPath, defaults: usual,
        item: .notesDeckPreview, dark: dark)
    }
    // 刚改了一项：Markdown 样式，开着（之前）/ 关着（之后，连字号特大、行距宽松）
    try window("notes-markdown-before", page: notes, defaults: usual, item: .notesMarkdown)
    try window("notes-markdown-after", page: notes, defaults: notesOther, item: .notesMarkdown)
    try window("notes-open-all", page: notes, defaults: usual, item: .notesOpenAll)
    try window("notes-keys", page: notes, defaults: usual, item: .notesKeys, step: 2, size: tall)
    try window(
      "notes-export", page: notes, defaults: usual, item: .notesExport, step: 2, size: tall)
    try window(
      "notes-import", page: notes, defaults: usual, item: .notesImport, step: 2, size: tall)
    try window("notes-push", page: notes, defaults: usual, item: .notesDeck, detail: "push")
    try window(
      "notes-deck-style", page: notes, path: deckPath, defaults: notesOther, item: .notesDeckStyle)
    try window(
      "notes-deck-sense", page: notes, path: deckPath, defaults: usual, item: .notesDeckSense,
      step: 1)
    try window(
      "notes-deck-hides-pill", page: notes, path: deckPath, defaults: usual,
      item: .notesDeckHidesPill)
    try window(
      "notes-deck-hover-open", page: notes, path: deckPath, defaults: usual,
      item: .notesDeckOpensOnHover, step: 2, size: tall)
    try window(
      "notes-deck-display", page: notes, path: deckPath, defaults: notesOther,
      item: .notesDeckDisplay)
    try window(
      "notes-deck-fullscreen", page: notes, path: deckPath, defaults: notesOther,
      item: .notesDeckOverFullScreen, size: tall)
    try window(
      "notes-deck-note-size", page: notes, path: deckPath, defaults: notesOther,
      item: .notesDeckNoteSize, size: tall)
    try window("notes-narrow", page: notes, defaults: usual, item: .notesFontSize, size: narrow)

    // MARK: 提醒
    let remindersPage = SettingsPage.reminders
    let hold = try prefs([
      Prefs.remindersDuringFocus: ReminderFocusStyle.hold.rawValue,
      Prefs.remindersSnoozeMinutes: 15,
    ])
    let normal = try prefs([Prefs.remindersDuringFocus: ReminderFocusStyle.normal.rawValue])
    for dark in [false, true] {
      try window("reminders-rest", page: remindersPage, defaults: usual, item: nil, dark: dark)
    }
    try window(
      "reminders-list", page: remindersPage, defaults: usual, item: .remindersList, step: 0)
    try window(
      "reminders-snooze", page: remindersPage, defaults: hold, item: .remindersSnooze, step: 2)
    // 刚改了一项：专注模式开着时，只挂刘海（之前）/ 先不响（之后）；照常
    try window(
      "reminders-focus-before", page: remindersPage, defaults: usual, item: .remindersFocus)
    try window("reminders-focus-after", page: remindersPage, defaults: hold, item: .remindersFocus)
    try window(
      "reminders-calls", page: remindersPage, defaults: normal, item: .remindersCalls, dark: true)
    try window(
      "reminders-narrow", page: remindersPage, defaults: usual, item: .remindersSnooze, size: narrow
    )

    // MARK: 快捷键
    let hotkeys = SettingsPage.hotkeys
    let hotkeysOther = try prefs([
      Prefs.hotkeysSecureInputFallback: false,
      Prefs.mouseButtonBindings: "4=action:launcher\n5=action:selectionTranslate",
    ])
    for dark in [false, true] {
      try window("hotkeys-rest", page: hotkeys, defaults: usual, item: nil, dark: dark)
    }
    try window(
      "hotkeys-launcher", page: hotkeys, defaults: usual, item: .hotkeysPanels,
      detail: HotKeyAction.launcher.rawValue, step: 1)
    try window(
      "hotkeys-translate", page: hotkeys, defaults: usual, item: .hotkeysPanels,
      detail: HotKeyAction.selectionTranslate.rawValue)
    try window(
      "hotkeys-screenshot", page: hotkeys, defaults: usual, item: .hotkeysPanels,
      detail: HotKeyAction.screenshot.rawValue)
    try window(
      "hotkeys-shot-tool", page: hotkeys, defaults: usual, item: .hotkeysShotTools,
      detail: ShotKey.arrow.rawValue, size: tall)
    try window(
      "hotkeys-shot-pin", page: hotkeys, defaults: usual, item: .hotkeysShotOutput,
      detail: ShotKey.pin.rawValue, size: tall)
    try window(
      "hotkeys-secure-before", page: hotkeys, defaults: usual, item: .hotkeysSecureInput, step: 3,
      size: tall)
    try window(
      "hotkeys-secure-after", page: hotkeys, defaults: hotkeysOther, item: .hotkeysSecureInput,
      step: 3, size: tall)
    try window("hotkeys-sheet", page: hotkeys, defaults: usual, item: .hotkeysPanels, size: tall)
    try window(
      "hotkeys-mouse", page: hotkeys, defaults: hotkeysOther, item: .hotkeysMouse, detail: "4",
      size: tall)
    try window(
      "hotkeys-blocked", page: hotkeys, defaults: usual, item: .hotkeysBlocked, size: tall,
      dark: true)
    try window(
      "hotkeys-narrow", page: hotkeys, defaults: usual, item: .hotkeysPanels,
      detail: HotKeyAction.clipboard.rawValue, size: narrow)

    // MARK: 关于
    let about = SettingsPage.about
    let aboutOther = try prefs([
      Prefs.updateAutoCheck: false, Prefs.updateInstallOnQuit: false, Prefs.updateEarlyAccess: true,
    ])
    for dark in [false, true] {
      try window("about-rest", page: about, defaults: usual, item: nil, dark: dark)
    }
    try window("about-install", page: about, defaults: usual, item: .aboutInstallOnQuit, step: 0)
    // 刚改了一项：抢先体验，关着（之前）/ 开着（之后）
    try window("about-early-before", page: about, defaults: usual, item: .aboutEarlyAccess)
    try window("about-early-after", page: about, defaults: aboutOther, item: .aboutEarlyAccess)
    try window("about-narrow", page: about, defaults: usual, item: .aboutAutoCheck, size: narrow)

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
      let file = "\(out)/settings-pane-text-\(name)\(dark ? "-dark" : "").png"
      guard Self.wants(file) else { return }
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
        dark: dark, to: file)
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
    let hotkeyExtras: [AnyView] =
      [
        HotKeyAction.clipboard, .launcher, .selectionTranslate, .noteCapture, .noteAll, .home,
        .screenRecord, .statusScreen,
      ].map { card(hotkeys, .hotkeysPanels, detail: $0.rawValue, step: nil, usual) }
      + [ShotKey.rectangle, .text, .counter, .save].map {
        card(hotkeys, .hotkeysShotTools, detail: $0.rawValue, step: nil, usual)
      }
      + [card(hotkeys, .hotkeysMouse, detail: "5", step: nil, hotkeysOther)]
    let pages: [(String, SettingsPage, UserDefaults, [AnyView])] = [
      ("translate", translate, translateOther, []),
      ("snippets", .snippets, snippetsOff, []),
      ("notes", notes, notesOther, []),
      ("reminders", remindersPage, hold, [card(remindersPage, .remindersFocus, step: nil, normal)]),
      ("hotkeys", hotkeys, hotkeysOther, hotkeyExtras),
      ("about", about, aboutOther, []),
    ]
    for (name, page, other, extras) in pages {
      for dark in [false, true] {
        try gallery(
          "\(name)-cards", items(page).map { card(page, $0, step: nil, usual) } + extras,
          dark: dark)
      }
      try gallery(
        "\(name)-steps",
        steps(page, usual) + items(page).map { card(page, $0, step: nil, other) }, dark: false)
    }
  }
}

/// 截图自检：有标题栏的窗口摆在屏外（系统默认会把它挪回屏幕里）
private final class TextPaneSnapshotWindow: NSWindow {
  override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect {
    frameRect
  }
}
