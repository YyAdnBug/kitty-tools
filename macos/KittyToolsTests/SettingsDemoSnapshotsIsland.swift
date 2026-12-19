// 「设置的演示」第 5 批（刘海岛页）的截图自检：页头舞台换成的每一段（几种设置下的关键几步，有刘海 / 没刘海的胶囊）、
// ⓘ 弹出框里的小舞台、显示在 / 跳动条的颜色 / 日程开始时的缩略图，和刘海岛页、六个子页、「高级…」整页（插件添加着）。
// 浅 / 深各一张，英文加 -testLanguage en -testRegion US；几十秒，图以 settings-demo-island- 开头：
// -only-testing:'KittyToolsTests/SnapshotProbeTests/settingsDemosIsland()'。偏好全在临时偏好域里，岛是摆出来的（不建窗口、
// 不读本机的播放 / 日历 / 专注模式 / 电源），日程与月历页当作有授权、不碰 EventKit；不碰 Dev 版的偏好和钥匙串。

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

    // 默认的；另一种（开关全拨到另一边：主显示器、空闲时也显示、列提示、不列菜单栏图标、不暂存文件、识字关掉、不垂歌名、强调色、不要收藏、
    // 切到放歌的 App 时收起、提前 5 分钟、边框、月历 / 日程点 / 日历颜色 / 已拒绝都开、关掉一个日历、停 3.5 秒、强调色细条、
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
      Prefs.islandHourlyChime: true, Prefs.islandCalendar: true, Prefs.islandCalendarDots: true,
      Prefs.islandCalendarColors: true, Prefs.islandShowDeclined: true,
      Prefs.islandHiddenCalendars: "cal-hidden", Prefs.islandKeyLevels: true,
      Prefs.islandLevelStay: 3.5, Prefs.islandLevelAccent: true, Prefs.islandLevelPercent: true,
      Prefs.islandFocus: false, Prefs.islandFocusPinned: false, Prefs.islandFocusSleepSound: true,
      Prefs.islandFocusWaveform: true, Prefs.islandFocusQuiet: true,
      Prefs.islandNoticePower: true, Prefs.islandNoticeBattery: true,
      Prefs.islandNoticeHeadphones: true, Prefs.islandNoticeNetwork: true,
      Prefs.islandNoticeLowPower: true, Prefs.islandHaptics: false, Prefs.islandBlur: false,
      Prefs.islandOutlined: true, Prefs.islandShelf: false,
    ])
    func stage(_ scene: IslandPreview, _ step: Int, _ defaults: UserDefaults, notch: Bool = true)
      -> AnyView
    {
      AnyView(
        PreviewStage(still: .notchClick, staged: (.island(scene), step), notch: notch)
          .defaultAppStorage(defaults))
    }
    let pink = CalendarSwatch(id: "cal-shown", color: NSColor.systemPink.cgColor)
    let hidden = CalendarSwatch(id: "cal-hidden", color: NSColor.systemGreen.cgColor)

    let main: [AnyView] = [
      stage(.idleNotch, 0, usual), stage(.idleNotch, 1, usual), stage(.idleNotch, 1, other),
      stage(.history, 0, usual), stage(.history, 1, usual), stage(.history, 1, other),
      stage(.menuBarIcons, 1, usual), stage(.menuBarIcons, 1, other),
      stage(.shelf, 0, usual), stage(.shelf, 1, usual), stage(.shelf, 1, other),
      stage(.shelf, 1, usual, notch: false),
    ]
    let actions: [AnyView] = [
      stage(.actions, 1, usual), stage(.action(.screenshot), 1, usual),
      stage(.action(.screenRecord), 1, other), stage(.action(.recognizeText), 1, other),
      stage(.history, 1, other, notch: false), stage(.action(.screenshot), 1, usual, notch: false),
    ]
    let media: [AnyView] = [
      stage(.trackPeek, 0, usual), stage(.trackPeek, 1, usual), stage(.trackPeek, 1, other),
      stage(.favorite, 1, usual), stage(.favorite, 1, other), stage(.hidesWhenActive, 0, usual),
      stage(.hidesWhenActive, 1, usual), stage(.hidesWhenActive, 1, other),
      stage(.trackPeek, 1, usual, notch: false),
    ]
    let calendar: [AnyView] = [
      stage(.eventLead, 0, usual), stage(.eventLead, 1, usual), stage(.eventLead, 1, other),
      stage(.month, 1, usual), stage(.month, 1, other), stage(.dots, 1, usual),
      stage(.dots, 1, other),
    ]
    let calendar2: [AnyView] = [
      stage(.colors, 0, usual), stage(.colors, 0, other), stage(.colors, 1, usual),
      stage(.colors, 1, other), stage(.declined, 0, other), stage(.declined, 1, usual),
      stage(.declined, 1, other), stage(.calendarPick(pink), 1, other),
      stage(.calendarPick(hidden), 1, other),
    ]
    let focus: [AnyView] = [
      stage(.levelStay, 0, usual), stage(.levelStay, 1, usual), stage(.levelStay, 1, other),
      stage(.focus, 1, usual), stage(.focus, 1, other), stage(.focusPinned, 0, usual),
      stage(.focusPinned, 1, usual), stage(.focusPinned, 1, other),
      stage(.levelStay, 1, other, notch: false),
    ]
    let focus2: [AnyView] = [
      stage(.sleep, 1, usual), stage(.sleep, 1, other), stage(.focusWaveform, 1, usual),
      stage(.focusWaveform, 1, other), stage(.focusQuiet, 0, usual), stage(.focusQuiet, 1, usual),
      stage(.focusQuiet, 1, other), stage(.focus, 1, usual, notch: false),
    ]
    let notices: [AnyView] =
      IslandPreview.Notice.allCases.map { stage(.notice($0), 1, other) } + [
        stage(.notice(.power), 1, usual), stage(.notice(.network), 1, other, notch: false),
        stage(.notice(.headphones), 1, other, notch: false),
      ]

    // ⓘ 弹出框（D7）：说明照真的写（目录里的原文当 key）
    func popover(_ text: String, _ demo: some View) -> AnyView {
      AnyView(InfoDemoPopover(text: Self.key(text)) { demo }.defaultAppStorage(usual))
    }
    let haptics = "两指左右滑切歌、展开刘海两边的卡片、进度条拖到头时，触控板轻轻一下；用的是触控板自己的触感，鼠标上没有。"
    let blur = "系统设置里开着「降低透明度」时不模糊。"
    let outline = "刘海屏上的岛外面描一圈淡淡的细边：全屏的黑底、深色壁纸上也看得清它的轮廓。收着时藏在刘海后面，看不见。"
    let popovers: [AnyView] = [
      popover(haptics, IslandHapticsDemo(on: true, staged: 0)),
      popover(haptics, IslandHapticsDemo(on: true, staged: 1)),
      popover(haptics, IslandHapticsDemo(on: false, staged: 1)),
      popover(blur, IslandBlurDemo(on: true, staged: 0)),
      popover(blur, IslandBlurDemo(on: true, staged: 1)),
      popover(blur, IslandBlurDemo(on: false, staged: 1)),
      popover(outline, IslandOutlineDemo(on: true, staged: 1)),
      popover(outline, IslandOutlineDemo(on: false, staged: 1)),
    ]
    // 三排缩略图（每一项各选中一次）
    let thumbnails = AnyView(
      Form {
        ForEach([Island.Display.notched, .main], id: \.self) { display in
          ThumbnailRow(
            title: "显示在", caption: IslandDemoText.display(display), options: [.notched, .main],
            name: { $0 == .main ? String(localized: "主显示器") : String(localized: "有刘海的屏") },
            selection: .constant(display)
          ) { IslandDisplayThumbnail(main: $0 == .main) }
        }
        ForEach(Island.MediaColor.allCases, id: \.self) { color in
          ThumbnailRow(
            title: "跳动条和进度条的颜色", caption: IslandDemoText.mediaColor(color),
            options: Island.MediaColor.allCases, name: { $0.rawValue },
            selection: .constant(color)
          ) { MediaColorThumbnail(color: $0) }
        }
        ForEach(NextEvent.StartAlert.allCases, id: \.self) { alert in
          ThumbnailRow(
            title: "日程开始时", caption: IslandDemoText.eventAlert(alert),
            options: NextEvent.StartAlert.allCases, name: { String(localized: $0.titleResource) },
            selection: .constant(alert)
          ) { EventAlertThumbnail(alert: $0) }
        }
      }
      .formStyle(.grouped))

    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      for (name, views) in [
        ("main", main), ("actions", actions), ("media", media), ("calendar", calendar),
        ("calendar2", calendar2), ("focus", focus), ("focus2", focus2), ("notices", notices),
      ] {
        try snapshot(
          VStack(spacing: 10) { ForEach(views.indices, id: \.self) { views[$0] } }.padding(20),
          size: NSSize(width: 600, height: CGFloat(views.count) * 130 + 30),
          dark: dark, to: "\(out)/settings-demo-island-\(name)\(suffix).png")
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
        size: NSSize(width: 700, height: CGFloat(rows.count) * 250 + 40), dark: dark,
        to: "\(out)/settings-demo-island-popovers\(suffix).png")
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
          IslandTab(notch: true).defaultAppStorage(defaults).environment(navigation),
          size: NSSize(width: 590, height: 900), dark: dark,
          to: "\(out)/settings-demo-island-page\(name)\(suffix).png")
        for subpage in SettingsSubpage.allCases where subpage.page == .island {
          let page: AnyView
          if subpage == .islandCalendar {
            page = AnyView(
              NavigationStack { IslandCalendarPage(calendarAccess: true) }
                .defaultAppStorage(defaults))
          } else {
            navigation.path = [subpage.route]
            page = AnyView(
              IslandTab(keyStatus: .running, notch: true).defaultAppStorage(defaults)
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
        IslandTab(drawsAdvanced: true).defaultAppStorage(usual),
        size: NSSize(width: 480, height: 480),
        dark: dark, to: "\(out)/settings-demo-island-advanced\(suffix).png")
    }
  }
}
