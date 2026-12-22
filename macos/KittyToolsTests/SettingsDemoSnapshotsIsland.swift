// 「设置的演示」第 5 批（刘海岛页）留下的截图自检：显示在 / 跳动条的颜色 / 日程开始时的缩略图，和刘海岛页、六个子页、
// 「高级…」整页（插件添加着；「高级…」ⓘ 里的小舞台 2026-12-21 删了）。浅 / 深各一张，英文加 -testLanguage en -testRegion US；几十秒，图以
// settings-demo-island- 开头：-only-testing:'KittyToolsTests/SnapshotProbeTests/settingsDemosIsland()'。偏好全在临时偏好域里，
// 日程与月历页当作有授权、不碰 EventKit；不碰 Dev 版的偏好和钥匙串。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

extension SnapshotProbeTests {
  @Test(.enabled(if: directory != nil)) func settingsDemosIsland() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    var suites: [String] = []
    defer {
      for name in suites { UserDefaults(suiteName: name)?.removePersistentDomain(forName: name) }
    }
    func prefs(_ values: [String: Any]) throws -> UserDefaults {
      let name = "kitty-snapshot-demo-island-\(UUID().uuidString)"
      let defaults = try #require(UserDefaults(suiteName: name))
      suites.append(name)
      defaults.set(true, forKey: Feature.island.prefsKey)  // 整页不灰
      for (key, value) in values { defaults.set(value, forKey: key) }
      return defaults
    }

    // 默认的（删掉了的那几行不列，SettingsItem.retired）；另一种（开关全拨到另一边：主显示器、空闲时也显示、列提示、不列菜单栏图标、不暂存文件、识字关掉、不垂歌名、强调色、不要收藏、
    // 切到放歌的 App 时收起、提前 5 分钟、边框、月历、已拒绝都开、日程点和日历颜色关掉、关掉一个日历、停 3.5 秒、强调色细条、
    // 百分比、专注模式的几样反过来、系统提示全开、高级三样反过来）
    let usual = try prefs([:])
    let other = try prefs([
      Prefs.islandDisplay: Island.Display.main.rawValue, Prefs.islandIdleNotch: true,
      Prefs.islandShowsHistory: true, Prefs.islandMenuBarIcons: false,
      Prefs.islandActionsOff: "recognizeText", Prefs.islandTrackPeek: false,
      Prefs.islandMediaColor: Island.MediaColor.accent.rawValue, Prefs.islandMusicFavorite: false,
      Prefs.islandNowPlayingHidesWhenActive: true, Prefs.islandNowPlaying: true,
      Prefs.islandNextEvent: true, Prefs.islandNextEventLead: 5,
      Prefs.islandEventAlert: NextEvent.StartAlert.glow.rawValue, Prefs.islandEventChime: true,
      Prefs.islandHourlyChime: true, Prefs.islandCalendar: true, Prefs.islandCalendarDots: false,
      Prefs.islandCalendarColors: false, Prefs.islandShowDeclined: true,
      Prefs.islandHiddenCalendars: "cal-hidden", Prefs.islandKeyLevels: true,
      Prefs.islandLevelStay: 3.5, Prefs.islandLevelAccent: true, Prefs.islandLevelPercent: true,
      Prefs.islandFocus: false, Prefs.islandFocusPinned: false, Prefs.islandFocusSleepSound: true,
      Prefs.islandFocusWaveform: true, Prefs.islandFocusQuiet: true,
      Prefs.islandNoticePower: true, Prefs.islandNoticeBattery: true,
      Prefs.islandNoticeHeadphones: true, Prefs.islandNoticeNetwork: true,
      Prefs.islandNoticeLowPower: true, Prefs.islandHaptics: false, Prefs.islandBlur: false,
      Prefs.islandOutlined: true, Prefs.islandShelf: false,
    ])
    // 三排缩略图（每一项各选中一次）
    let thumbnails = AnyView(
      Form {
        ForEach([Island.Display.notched, .main], id: \.self) { display in
          ThumbnailRow(
            title: "显示在", caption: IslandCaption.display(display), options: [.notched, .main],
            name: { $0 == .main ? String(localized: "主显示器") : String(localized: "有刘海的屏") },
            selection: .constant(display)
          ) { IslandDisplayThumbnail(main: $0 == .main) }
        }
        ForEach(Island.MediaColor.allCases, id: \.self) { color in
          ThumbnailRow(
            title: "跳动条和进度条的颜色", caption: IslandCaption.mediaColor(color),
            options: Island.MediaColor.allCases, name: { $0.rawValue },
            selection: .constant(color)
          ) { MediaColorThumbnail(color: $0) }
        }
        ForEach(NextEvent.StartAlert.allCases, id: \.self) { alert in
          ThumbnailRow(
            title: "日程开始时", caption: IslandCaption.eventAlert(alert),
            options: NextEvent.StartAlert.allCases, name: { String(localized: $0.titleResource) },
            selection: .constant(alert)
          ) { EventAlertThumbnail(alert: $0) }
        }
      }
      .formStyle(.grouped))

    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      try snapshot(
        thumbnails, size: NSSize(width: 600, height: 860), dark: dark,
        to: "\(out)/settings-demo-island-thumbnails\(suffix).png")
    }

    // 整页（插件添加着）：刘海岛页、六个子页（日程与月历页当作有授权、不碰 EventKit）、「高级…」
    let navigation = SettingsNavigation(defaults: nil)  // 换页不写用户的偏好
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      for (name, defaults) in [("", usual), ("-other", other)] {
        navigation.path = []
        try snapshot(
          IslandTab(notch: true).settingsDefaults(defaults).environment(navigation),
          size: NSSize(width: 590, height: 900), dark: dark,
          to: "\(out)/settings-demo-island-page\(name)\(suffix).png")
        for subpage in SettingsSubpage.allCases where subpage.page == .island {
          let page: AnyView
          if subpage == .islandCalendar {
            page = AnyView(
              NavigationStack { IslandCalendarPage(calendarAccess: true) }
                .settingsDefaults(defaults))
          } else {
            navigation.path = [subpage.route]
            page = AnyView(
              IslandTab(keyStatus: .running, notch: true).settingsDefaults(defaults)
                .environment(navigation))
          }
          try snapshot(
            page, size: NSSize(width: 590, height: 860), dark: dark,
            to:
              "\(out)/settings-demo-island-\(subpage.rawValue.replacing(".", with: "-"))\(name)\(suffix).png"
          )
        }
      }
      navigation.path = []
      try snapshot(
        IslandTab(drawsAdvanced: true).settingsDefaults(other),
        size: NSSize(width: 480, height: 480),
        dark: dark, to: "\(out)/settings-demo-island-advanced\(suffix).png")
    }
  }
}
