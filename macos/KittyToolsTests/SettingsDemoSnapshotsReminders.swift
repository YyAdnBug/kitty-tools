// 「设置的演示」第 8 批（提醒、状态屏、启动台三页，连详情页和介绍页）留下的截图自检：提醒详情、状态详情的大卡和小缩略图
// （浅深各一张）；三页、两个详情页、三个介绍页各拍一整页（ⓘ 里的小舞台 2026-12-21 删了）。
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

    // MARK: 状态屏页的状态列表
    var meetingStatus = StatusPreset.new(id: "meeting")
    meetingStatus.title = "开会中"
    meetingStatus.detail = "三点回来"
    meetingStatus.symbol = "busts"
    let signFirst = [meetingStatus] + StatusPreset.builtIn

    // MARK: 提醒详情、状态详情的大卡和小缩略图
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
            PluginIntroPage(plugin: .reminders, granted: { _ in true })
          }), 760
      ),
      (
        "b8-intro-status-screen",
        AnyView(
          NavigationStack {
            PluginIntroPage(plugin: .statusScreen, granted: { _ in true })
          }), 760
      ),
      (
        "b8-intro-launchpad",
        AnyView(
          NavigationStack {
            PluginIntroPage(plugin: .launchpad, granted: { _ in true })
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
