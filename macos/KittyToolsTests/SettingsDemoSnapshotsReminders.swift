// 「设置的演示」第 8 批（提醒、状态屏、启动台三页，连详情页和介绍页）的截图自检：三块舞台一段段摆出来（开着 / 关着各一张），
// 浅深各一张；提醒详情、状态详情的大卡、小缩略图和 ⓘ 弹出框；三页、两个详情页、两个介绍页各拍一整页。
// 偏好一律放临时域（用完删），不碰 Dev 版的偏好；提醒列表、状态列表、「现在」由参数直接给。
// 用法：TEST_RUNNER_KITTY_SNAPSHOT_DIR=<目录> xcodebuild … test -only-testing:'KittyToolsTests/SnapshotProbeTests/settingsDemosReminders()'
// 图以 b8- 开头。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

extension SnapshotProbeTests {
  @Test(.enabled(if: directory != nil)) func settingsDemosReminders() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    var suites: [(name: String, defaults: UserDefaults)] = []
    defer { for suite in suites { suite.defaults.removePersistentDomain(forName: suite.name) } }
    func prefs(_ values: [String: Any]) throws -> UserDefaults {
      let name = "kitty-snapshot-b8-\(UUID().uuidString)"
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
    let usual = try prefs([:])
    var calendar = Calendar(identifier: .gregorian)
    calendar.timeZone = .current
    let now = calendar.date(from: DateComponents(year: 2026, month: 11, day: 2, hour: 8))!
    var meeting = Reminder(
      id: "meeting", title: "周会", detail: "带上周报", symbol: "busts",
      schedule: .init(kind: .weekly, time: 10 * 60, days: [2]))
    meeting.nagMinutes = 5
    var rent = Reminder(
      id: "rent", title: "交房租", schedule: .init(kind: .monthly, time: 9 * 60, day: 31),
      alert: .full)
    rent.fullSeconds = 20
    let nap = Reminder(
      id: "nap", title: "午休", symbol: "sleeping-face",
      schedule: .init(kind: .weekly, time: 12 * 60 + 30, days: Reminder.Schedule.workdays),
      alert: .status, statusID: "back")
    var water = Reminder.examples[0]
    water.isOn = true
    let reminders = [water, meeting, rent, nap] + Reminder.examples.dropFirst()

    // MARK: 提醒页的舞台
    let light = try prefs([Prefs.remindersDuringFocus: ReminderFocusStyle.light.rawValue])
    let hold = try prefs([
      Prefs.remindersDuringFocus: ReminderFocusStyle.hold.rawValue,
      Prefs.remindersSnoozeMinutes: 30,
    ])
    let normal = try prefs([
      Prefs.remindersDuringFocus: ReminderFocusStyle.normal.rawValue,
      Prefs.remindersDuringCalls: false, Prefs.emojiPackDownloads: false,
    ])
    typealias ReminderRow = (RemindersDemoScene, RemindersDemoFrame, Bool, UserDefaults)
    let reminderRows: [ReminderRow] = [
      (.list, .init(beat: 1), true, usual),
      (.list, .still(.list), true, usual),
      (.snooze, .init(beat: 1), true, usual),
      (.snooze, .still(.snooze), true, usual),
      (.snooze, .init(beat: 3, elapsed: 1), true, hold),
      (.focus, .still(.focus), true, light),
      (.focus, .still(.focus), false, light),
      (.focus, .still(.focus), true, hold),
      (.focus, .init(beat: 3), true, hold),
      (.focus, .still(.focus), true, normal),
      (.calls, .still(.calls), true, light),
      (.calls, .still(.calls), true, normal),
      (.emojiDownloads, .init(beat: 1, progress: 0.5), true, usual),
      (.emojiDownloads, .init(beat: 2, progress: 1, wiggle: 1), true, usual),
      (.emojiDownloads, .still(.emojiDownloads), true, normal),
    ]
    try sheet(
      "b8-reminders-demo",
      reminderRows.map { scene, frame, island, defaults in
        AnyView(
          RemindersDemo(staged: (scene, frame), reminders: reminders, islandAdded: island)
            .defaultAppStorage(defaults))
      })

    // MARK: 状态屏页的舞台
    var meetingStatus = StatusPreset.new(id: "meeting")
    meetingStatus.title = "开会中"
    meetingStatus.detail = "三点回来"
    meetingStatus.symbol = "busts"
    let signFirst = [meetingStatus] + StatusPreset.builtIn
    let statusOff = try prefs([
      Prefs.statusScreenHotKeyEntersFirst: true, Prefs.statusScreenAnimations: false,
      Prefs.statusScreenExitHint: false, Prefs.emojiPackDownloads: false,
    ])
    typealias StatusRow = (StatusDemoScene, StatusDemoFrame, [StatusPreset], UserDefaults)
    let statusRows: [StatusRow] = [
      (.list, .init(beat: 1), StatusPreset.builtIn, usual),
      (.list, .still(.list), StatusPreset.builtIn, usual),
      (.list, .still(.list), signFirst, usual),
      (.entersFirst, .init(beat: 2), signFirst, usual),
      (.entersFirst, .init(beat: 3), signFirst, usual),
      (.entersFirst, .still(.entersFirst), signFirst, statusOff),
      (.animations, .init(beat: 1, wiggle: 1), signFirst, usual),
      (.animations, .still(.animations), signFirst, statusOff),
      (.emojiDownloads, .init(beat: 1, progress: 0.5), signFirst, usual),
      (.emojiDownloads, .still(.emojiDownloads), signFirst, statusOff),
      (.exit, .still(.exit), signFirst, usual),
      (.exit, .init(beat: 2, progress: 1), signFirst, usual),
      (.exitHint, .still(.exitHint), signFirst, usual),
      (.exitHint, .still(.exitHint), signFirst, statusOff),
    ]
    try sheet(
      "b8-status-demo",
      statusRows.map { scene, frame, presets, defaults in
        AnyView(
          StatusScreenDemo(staged: (scene, frame), presets: presets).defaultAppStorage(defaults))
      })

    // MARK: 启动台页的舞台
    let small = try prefs([Prefs.launchpadColumns: 5, Prefs.launchpadRows: 4])
    let big = try prefs([
      Prefs.launchpadColumns: 10, Prefs.launchpadRows: 8, Prefs.launchpadFrequentRow: true,
    ])
    let smooth = try prefs([
      Prefs.launchpadSmoothPaging: true, Prefs.launchpadFrequentRow: true,
    ])
    typealias LaunchpadRow = (LaunchpadDemoScene, LaunchpadDemoFrame, UserDefaults)
    let launchpadRows: [LaunchpadRow] = [
      (.dock, .init(beat: 1), usual),
      (.dock, .still(.dock), usual),
      (.dock, .init(open: 1, beat: 3), usual),
      (.smoothPaging, .init(open: 1, beat: 1, page: 0.5), smooth),
      (.smoothPaging, .still(.smoothPaging), usual),
      (.keys, .still(.keys), usual),
      (.grid, .init(open: 1, beat: 0), usual),
      (.grid, .still(.grid), small),
      (.grid, .still(.grid), big),
      (.frequent, .still(.frequent), smooth),
      (.frequent, .still(.frequent), usual),
      (.hidden, .still(.hidden), usual),
      (.hidden, .init(open: 1, beat: 2), usual),
      (.importSystem, .init(open: 1, beat: 0), usual),
      (.importSystem, .still(.importSystem), usual),
      (.reset, .init(open: 1, beat: 0), usual),
      (.reset, .still(.reset), usual),
    ]
    try sheet(
      "b8-launchpad-demo",
      launchpadRows.map { scene, frame, defaults in
        AnyView(LaunchpadDemo(staged: (scene, frame)).defaultAppStorage(defaults))
      })

    // MARK: 提醒详情的大卡和 ⓘ
    let thumbnails = HStack(spacing: 10) {
      ForEach(Reminder.Alert.allCases, id: \.self) { alert in
        ReminderAlertThumbnail(alert: alert, reminder: meeting)
          .frame(width: 128, height: ThumbnailMetrics.largeHeight)
          .clipShape(RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous))
      }
    }
    let statusThumbnails = VStack(spacing: 10) {
      HStack(spacing: 10) {
        ForEach(StatusPreset.Look.allCases, id: \.self) { look in
          StatusLookThumbnail(look: look)
            .frame(width: 128, height: ThumbnailMetrics.largeHeight)
            .clipShape(RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous))
        }
      }
      HStack(spacing: 10) {
        ForEach(StatusPreset.Power.allCases, id: \.self) { power in
          StatusPowerThumbnail(power: power)
            .frame(width: ThumbnailMetrics.size.width, height: ThumbnailMetrics.size.height)
            .clipShape(RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous))
        }
        ForEach(Reminder.Alert.allCases, id: \.self) { alert in
          ReminderAlertThumbnail(alert: alert, reminder: water)
            .frame(width: ThumbnailMetrics.size.width, height: ThumbnailMetrics.size.height)
            .clipShape(RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous))
        }
      }
    }
    for dark in [false, true] {
      try snapshot(
        VStack(spacing: 14) {
          thumbnails
          statusThumbnails
        }.padding(20), size: NSSize(width: 600, height: 330), dark: dark,
        to: "\(out)/b8-thumbnails\(dark ? "-dark" : "").png")
    }
    let back = StatusPreset.builtIn.first { $0.id == "back" }
    func pop(_ text: LocalizedStringResource, _ demo: some View) -> AnyView {
      AnyView(InfoDemoPopover(text: text) { demo })
    }
    let reminderPopovers: [AnyView] = [
      pop("全屏提醒过了这么久自己收起。", ReminderFullCloseDemo(seconds: 20, reminder: rent, staged: 0)),
      pop("全屏提醒过了这么久自己收起。", ReminderFullCloseDemo(seconds: 0, reminder: rent, staged: 1)),
      pop("到点直接进入这个状态。", ReminderStatusDemo(preset: back, reminder: nap, staged: 1)),
      pop(
        "给要紧的提醒用。",
        ReminderDuringFocusDemo(on: true, outcome: .ear, reminder: meeting, staged: 1)),
      pop(
        "给要紧的提醒用。",
        ReminderDuringFocusDemo(on: false, outcome: .hold, reminder: meeting, staged: 1)),
      pop("隔这么久再响一次。", ReminderNagDemo(minutes: 5, staged: 3)),
      pop("隔这么久再响一次。", ReminderNagDemo(minutes: 0, staged: 1)),
      pop("日历上标着的日子会响。", ReminderCalendarDemo(schedule: meeting.schedule, now: now)),
      pop(
        "日历上标着的日子会响。",
        ReminderCalendarDemo(
          schedule: .init(kind: .interval, days: Reminder.Schedule.workdays), now: now)),
      pop("日历上标着的日子会响。", ReminderCalendarDemo(schedule: rent.schedule, now: now)),
      pop(
        "日历上标着的日子会响。",
        ReminderCalendarDemo(
          schedule: .init(kind: .once, date: now.addingTimeInterval(5 * 86400)), now: now)),
      pop("到点时刘海上那张卡写的就是这一行。", ReminderTextDemo(line: .title, reminder: meeting)),
      pop("写在标题下面一行。", ReminderTextDemo(line: .detail, reminder: meeting)),
    ]
    let statusPopovers: [AnyView] = [
      pop("键盘一直拦着。", StatusPointerDemo(blocks: true, staged: 1)),
      pop("键盘一直拦着。", StatusPointerDemo(blocks: false, staged: 1)),
      pop("不想让人看出离开了多久，就关掉。", StatusClockDemo(shows: true)),
      pop("不想让人看出离开了多久，就关掉。", StatusClockDemo(shows: false)),
      pop("过了这么久自己退出状态屏。", StatusAutoEndDemo(minutes: 15, staged: 1)),
      pop("过了这么久自己退出状态屏。", StatusAutoEndDemo(minutes: 0, staged: 0)),
      pop("告示正中的大字。", StatusTextDemo(line: .title)),
      pop("写在标题下面一行。", StatusTextDemo(line: .detail)),
    ]
    func grid(_ name: String, _ views: [AnyView]) throws {
      let rows = (views.count + 2) / 3
      for dark in [false, true] {
        try snapshot(
          Grid(horizontalSpacing: 14, verticalSpacing: 14) {
            ForEach(0..<rows, id: \.self) { row in
              GridRow(alignment: .top) {
                ForEach(row * 3..<min(views.count, row * 3 + 3), id: \.self) { views[$0] }
              }
            }
          }.padding(14), size: NSSize(width: 1020, height: CGFloat(rows) * 200 + 30), dark: dark,
          to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }
    try grid("b8-reminder-popovers", reminderPopovers)
    try grid("b8-status-popovers", statusPopovers)

    // MARK: 整页
    let page = try prefs([
      Feature.reminders.prefsKey: true, Feature.statusScreen.prefsKey: true,
      Feature.launchpad.prefsKey: true, Feature.island.prefsKey: true,
    ])
    let navigation = SettingsNavigation(defaults: nil)
    let added: Set<Feature> = [.reminders, .island, .statusScreen]
    let pages: [(String, AnyView, CGFloat)] = [
      (
        "b8-page-reminders",
        AnyView(RemindersTab(fixed: reminders, now: now, plugins: added)), 1000
      ),
      (
        "b8-page-reminder-full",
        AnyView(ReminderDetail(id: "rent", fixed: reminders, now: now, plugins: added)), 1300
      ),
      (
        "b8-page-reminder-status",
        AnyView(ReminderDetail(id: "nap", fixed: reminders, now: now, plugins: added)), 1300
      ),
      ("b8-page-status", AnyView(StatusScreenTab(fixed: signFirst)), 1000),
      ("b8-page-status-detail", AnyView(StatusPresetDetail(id: "meeting", fixed: signFirst)), 1200),
      (
        "b8-page-status-detail-clear", AnyView(StatusPresetDetail(id: "keys", fixed: signFirst)),
        1200
      ),
      ("b8-page-launchpad", AnyView(LaunchpadTab()), 1100),
      (
        "b8-intro-reminders",
        AnyView(
          NavigationStack {
            PluginIntroPage(plugin: .reminders, granted: { _ in true }, stillPreview: true)
          }), 760
      ),
      (
        "b8-intro-launchpad",
        AnyView(
          NavigationStack {
            PluginIntroPage(plugin: .launchpad, granted: { _ in true }, stillPreview: true)
          }), 760
      ),
    ]
    for (name, view, height) in pages {
      for dark in [false, true] {
        try snapshot(
          view.defaultAppStorage(page).environment(navigation),
          size: NSSize(width: 640, height: height), dark: dark,
          to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }
  }
}
