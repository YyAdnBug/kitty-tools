// 右边的演示窗格推到全部页（2026-12-18）第 3 路的截图自检：刘海岛（连六个子页）、保持唤醒、睡眠关蓝牙、平滑滚动四页。整扇设置窗
// （带标题栏和工具栏、宽 1060）停在这几页和刘海岛的几个子页——没停在任何一行、停在几行（卡片在不同高度、描圈在岛上不同的块）、
// 刚改了一项（之前 / 之后两帧）、过程走到中间一步、窗口窄了（窗格收起、页头退回那一条）、深色；外加每一页每一行那张卡的画廊
// （过程类另摆前几步、另一套设置）。英文加 -testLanguage en -testRegion US。图以 settings-pane-island- / -awake- / -bluetooth- /
// -smooth- 开头：-only-testing:'KittyToolsTests/SnapshotProbeTests/settingsPaneIsland()'。
// 岛的形体框是画面里一个 .task 读回来的：同步地转 RunLoop 时主队列被测试自己占着、那个任务接不上，所以这个测试是 async 的，
// 摆好窗口以后 await 等（让出主线程，窗口照常排版、画，那个任务也接得上）再拍。偏好全在临时偏好域里（导航状态也用它）；岛是摆出来的（不建窗口、不读本机的播放 / 日历 / 专注模式 / 电源），日程与月历子页当作
// 有授权、不碰 EventKit；不碰 Dev 版的偏好和钥匙串。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

extension SnapshotProbeTests {
  @Test(.enabled(if: directory != nil)) func settingsPaneIsland() async throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    var suites: [String] = []
    defer { for name in suites { TestDefaults.remove(name) } }
    func prefs(_ values: [String: Any]) throws -> UserDefaults {
      let name = TestDefaults.name("kitty-snapshot-pane-island")
      let defaults = try #require(UserDefaults(suiteName: name))
      suites.append(name)
      for feature in [Feature.island, .keepAwake, .bluetoothSnooze, .smoothScroll, .menuBarTidy] {
        defaults.set(true, forKey: feature.prefsKey)
      }
      for (key, value) in values { defaults.set(value, forKey: key) }
      return defaults
    }

    /// 让出主线程一会儿：岛的形体框读回来、描圈摆好
    func yieldToIsland() async {
      try? await Task.sleep(for: .milliseconds(700))
    }

    /// 同 snapshot，拍之前让出主线程（见文件头）
    func capture(_ view: some View, size: NSSize, dark: Bool, to path: String) async throws {
      guard Self.wants(path) else { return }
      let window = NSWindow(
        contentRect: NSRect(origin: NSPoint(x: -20000, y: -20000), size: size),
        styleMask: [.borderless], backing: .buffered, defer: false)
      window.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
      let background = NSVisualEffectView(frame: NSRect(origin: .zero, size: size))
      background.material = .popover
      background.state = .active
      let host = NSHostingView(rootView: view.frame(width: size.width, height: size.height))
      host.frame = background.bounds
      background.addSubview(host)
      window.contentView = background
      window.orderFront(nil)
      defer { window.orderOut(nil) }
      try? await Task.sleep(for: .milliseconds(500))
      await yieldToIsland()
      let bitmap = try #require(background.bitmapImageRepForCachingDisplay(in: background.bounds))
      background.cacheDisplay(in: background.bounds, to: bitmap)
      try #require(bitmap.representation(using: .png, properties: [:])).write(
        to: URL(filePath: path))
    }

    /// 整扇设置窗：停在 page（推进到 path）、指着 item / detail（nil = 没停过），过程摆到 step
    func window(
      _ name: String, page: SettingsPage = .island, path: [String] = [],
      defaults: UserDefaults, item: SettingsItem?, detail: String? = nil, step: Int? = nil,
      size: NSSize = SettingsPane.firstWindow, dark: Bool = false
    ) async throws {
      let file = "\(out)/settings-pane-\(name)\(dark ? "-dark" : "").png"
      guard Self.wants(file) else { return }
      let navigation = SettingsNavigation(defaults: defaults)
      navigation.page = page
      navigation.path = path
      navigation.pane.fits = size.width >= SettingsPane.minWindowWidth
      if let item { navigation.pane.point(at: item, detail: detail, frame: nil) }
      let calendar = path == [SettingsSubpage.islandCalendar.route]
      let root = SettingsRoot(navigation: navigation) { page in
        switch page {
        // 日程与月历子页照刘海岛页那样推进（同一个导航栈，推进的那一层换掉外面的工具栏和窗格），但当作有授权、不碰 EventKit
        case .island where calendar:
          AnyView(
            NavigationStack(path: Bindable(navigation).path) {
              Color.clear.navigationDestination(for: String.self) { _ in
                IslandCalendarPage(calendarAccess: true)
              }
            })
        case .island: AnyView(IslandTab(keyStatus: .running, notch: true))
        case .keepAwake: AnyView(KeepAwakeTab(keepAwake: KeepAwake(defaults: defaults), apps: []))
        case .bluetoothSnooze: AnyView(BluetoothSnoozeTab(requestAccess: {}, authorized: true))
        case .smoothScroll:
          AnyView(
            SmoothScrollTab(
              smoothScroll: SmoothScroll(observes: false), authorized: true, others: [],
              natural: false, excluded: ["com.apple.ScreenSharing"]))
        default: AnyView(EmptyView())
        }
      } onboarding: {
        AnyView(EmptyView())
      }
      .environment(\.paneStaged, step)
      .defaultAppStorage(defaults)
      let titled = IslandPaneSnapshotWindow(contentViewController: .windowContent(root))
      titled.title = page.title
      titled.styleMask = [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView]
      titled.toolbarStyle = .unified
      titled.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
      titled.setContentSize(size)
      titled.setFrameOrigin(NSPoint(x: -20000, y: -20000))
      titled.orderFront(nil)
      defer { titled.orderOut(nil) }
      try? await Task.sleep(for: .milliseconds(800))
      await yieldToIsland()
      let frame = try #require(titled.contentView?.superview)
      let bitmap = try #require(frame.bitmapImageRepForCachingDisplay(in: frame.bounds))
      frame.cacheDisplay(in: frame.bounds, to: bitmap)
      try #require(bitmap.representation(using: .png, properties: [:])).write(
        to: URL(filePath: file))
    }

    // 默认的；另一种（开关全拨到另一边）
    let usual = try prefs([:])
    let other = try prefs([
      Prefs.islandDisplay: Island.Display.main.rawValue, Prefs.islandIdleNotch: true,
      Prefs.islandShowsHistory: true, Prefs.islandMenuBarIcons: false,
      Prefs.islandNotchClicks: false, Prefs.islandHoverExpands: true,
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
      Prefs.islandNoticeLowPower: true,
      // 保持唤醒：屏幕会熄、工作日 9:00–18:00、锁屏 / 电量低时不停
      Prefs.keepAwakeDisplay: false,
      Prefs.keepAwakeSchedule: KeepAwakePlan.Schedule(isOn: true, start: 9 * 60, end: 18 * 60)
        .encoded,
      Prefs.keepAwakeStopOnLock: false, Prefs.keepAwakeStopOnLowBattery: false,
      Prefs.keepAwakeBatteryThreshold: 30,
      // 睡眠关蓝牙两项都关
      Prefs.bluetoothSnoozeLidOnly: false, Prefs.bluetoothSnoozeReopen: false,
      // 平滑滚动：不平滑、远、反向，右边调音量、上边调亮度
      Prefs.smoothScrollStrength: 0, Prefs.smoothScrollSpeed: 250,
      Prefs.smoothScrollReverseVertical: true, Prefs.smoothScrollReverseHorizontal: true,
      FingerGesture.Edge.right.wheelEffectKey: EdgeEffect.volume.rawValue,
      FingerGesture.Edge.top.wheelEffectKey: EdgeEffect.brightness.rawValue,
    ])
    // 推进到「正在播放」子页的那几张：「在刘海上显示正在播放」照默认关着。那一页拨这个开关时记「新」标记（WhatsNew.touch，
    // 写的是 Dev 版的偏好）；这里的值和第一次读到的默认值不一样时，画出来那一刻 onChange 会被当成拨了一下（2026-12-18 实测）
    let media = try prefs([
      Prefs.islandMediaColor: Island.MediaColor.accent.rawValue, Prefs.islandMusicFavorite: false,
    ])
    let tall = NSSize(width: SettingsPane.firstWindow.width, height: 1000)
    let narrow = NSSize(width: 900, height: 640)
    let island = SettingsPage.island
    func sub(_ subpage: SettingsSubpage) -> [String] { [subpage.route] }

    // MARK: 刘海岛
    for dark in [false, true] {
      try await window("island-rest", defaults: usual, item: nil, dark: dark)
      try await window(
        "island-history-after", defaults: other, item: .islandShowsHistory, dark: dark)
    }
    // 刚改了一项：列出最近的提示，改之前（关着，那一张下面一圈虚线）/ 改之后（列出来）
    try await window("island-history-before", defaults: usual, item: .islandShowsHistory)
    try await window("island-display", defaults: usual, item: .islandDisplay)
    try await window("island-display-main", defaults: other, item: .islandDisplay)
    try await window("island-idle", defaults: other, item: .islandIdleNotch)
    try await window("island-notchclick-0", defaults: usual, item: .islandNotchClicks, step: 0)
    try await window("island-hover-1", defaults: other, item: .islandHoverExpands, step: 1)
    try await window(
      "island-push-media", defaults: other, item: .islandNowPlaying,
      detail: IslandPane.pushDetail, size: tall, dark: true)
    try await window(
      "island-actions", path: sub(.islandActions), defaults: usual, item: .islandActions,
      detail: HotKeyAction.screenshot.rawValue)
    try await window(
      "island-favorite", path: sub(.islandMedia), defaults: usual, item: .islandMusicFavorite)
    try await window(
      "island-mediacolor", path: sub(.islandMedia), defaults: media, item: .islandMediaColor,
      dark: true)
    try await window(
      "island-dots", path: sub(.islandCalendar), defaults: other, item: .islandCalendarDots,
      size: tall)
    try await window(
      "island-eventalert", path: sub(.islandCalendar), defaults: other, item: .islandEventAlert,
      size: tall)
    try await window(
      "island-levelstay", path: sub(.islandLevels), defaults: usual, item: .islandLevelStay,
      step: 1)
    try await window(
      "island-percent", path: sub(.islandLevels), defaults: other, item: .islandLevelPercent)
    try await window(
      "island-pinned-off", path: sub(.islandFocus), defaults: other, item: .islandFocusPinned,
      step: 1)
    try await window(
      "island-network", path: sub(.islandNotices), defaults: other, item: .islandNoticeNetwork,
      step: 1, size: tall)
    try await window("island-narrow", defaults: other, item: .islandShowsHistory, size: narrow)
    try await window(
      "island-narrow-sub", path: sub(.islandMedia), defaults: usual, item: .islandNowPlaying,
      size: narrow, dark: true)

    // MARK: 保持唤醒
    let awake = SettingsPage.keepAwake
    for dark in [false, true] {
      try await window("awake-rest", page: awake, defaults: usual, item: nil, dark: dark)
      try await window("awake-now", page: awake, defaults: usual, item: .keepAwakeNow, dark: dark)
    }
    // 刚改了一项：屏幕也不熄，改之前（亮着）/ 改之后（熄掉，下载照走）
    try await window("awake-display-before", page: awake, defaults: usual, item: .keepAwakeDisplay)
    try await window("awake-display-after", page: awake, defaults: other, item: .keepAwakeDisplay)
    try await window("awake-schedule", page: awake, defaults: other, item: .keepAwakeSchedule)
    try await window("awake-apps", page: awake, defaults: usual, item: .keepAwakeApps, size: tall)
    try await window(
      "awake-lock", page: awake, defaults: usual, item: .keepAwakeStopOnLock, step: 1, size: tall)
    try await window(
      "awake-battery", page: awake, defaults: usual, item: .keepAwakeLowBattery, step: 2,
      size: tall)
    try await window(
      "awake-narrow", page: awake, defaults: usual, item: .keepAwakeNow, size: narrow)

    // MARK: 睡眠关蓝牙
    let bluetooth = SettingsPage.bluetoothSnooze
    for dark in [false, true] {
      try await window("bluetooth-rest", page: bluetooth, defaults: usual, item: nil, dark: dark)
    }
    try await window(
      "bluetooth-lidonly-0", page: bluetooth, defaults: usual, item: .bluetoothLidOnly, step: 0)
    // 刚改了一项：只在合上盖子时关，开着（开着盖子睡着蓝牙照旧）/ 关着（也关掉）
    try await window(
      "bluetooth-lidonly-on", page: bluetooth, defaults: usual, item: .bluetoothLidOnly)
    try await window(
      "bluetooth-lidonly-off", page: bluetooth, defaults: other, item: .bluetoothLidOnly)
    try await window(
      "bluetooth-reopen-0", page: bluetooth, defaults: usual, item: .bluetoothReopen, step: 0,
      dark: true)
    try await window(
      "bluetooth-narrow", page: bluetooth, defaults: usual, item: .bluetoothReopen, size: narrow)

    // MARK: 平滑滚动
    let smooth = SettingsPage.smoothScroll
    for dark in [false, true] {
      try await window("smooth-rest", page: smooth, defaults: usual, item: nil, dark: dark)
      try await window(
        "smooth-strength-1", page: smooth, defaults: usual, item: .smoothStrength, step: 1,
        dark: dark)
    }
    try await window("smooth-distance", page: smooth, defaults: other, item: .smoothDistance)
    try await window("smooth-reverse", page: smooth, defaults: other, item: .smoothReverseVertical)
    try await window(
      "smooth-edges", page: smooth, defaults: other, item: .smoothEdges, size: tall)
    try await window(
      "smooth-edge-right", page: smooth, defaults: other, item: .smoothEdges,
      detail: FingerGesture.Edge.right.rawValue, step: 4, size: tall)
    try await window(
      "smooth-excluded", page: smooth, defaults: usual, item: .smoothExcluded, size: tall)
    try await window(
      "smooth-narrow", page: smooth, defaults: usual, item: .smoothStrength, size: narrow)

    // MARK: 画廊：每一页每一行那张卡（过程类摆最后一步）；另一张摆过程的前几步和另一套设置
    func card(
      _ page: SettingsPage, _ item: SettingsItem?, detail: String? = nil, step: Int? = nil,
      _ defaults: UserDefaults
    ) -> AnyView {
      let last = max(PaneContent.point(page, item, detail: detail).beats.count - 1, 0)
      return AnyView(
        SettingsPaneCard(page: page, item: item, detail: detail)
          .environment(\.paneStaged, step ?? last)
          .defaultAppStorage(defaults)
          .frame(width: SettingsPaneCard.picture.width, height: 300, alignment: .top))
    }
    func gallery(_ name: String, _ cards: [AnyView], dark: Bool) async throws {
      let columns = 4
      let rows = (cards.count + columns - 1) / columns
      try await capture(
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
        dark: dark, to: "\(out)/settings-pane-\(name)\(dark ? "-dark" : "").png")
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
    let pink = IslandPane.calendarDetail(id: "cal-shown", color: NSColor.systemPink.cgColor)
    let hidden = IslandPane.calendarDetail(id: "cal-hidden", color: NSColor.systemGreen.cgColor)
    let islandExtras: (UserDefaults) -> [AnyView] = { defaults in
      [
        card(island, .islandActions, detail: HotKeyAction.screenRecord.rawValue, defaults),
        card(island, .islandActions, detail: HotKeyAction.recognizeText.rawValue, defaults),
        card(island, .islandNextEvent, detail: pink, defaults),
        card(island, .islandNextEvent, detail: hidden, defaults),
        card(island, .islandFocus, detail: IslandPane.pushDetail, defaults),
        card(smooth, .smoothEdges, detail: FingerGesture.Edge.right.rawValue, defaults),
        card(smooth, .smoothEdges, detail: FingerGesture.Edge.left.rawValue, defaults),
      ]
    }
    for dark in [false, true] {
      try await gallery(
        "island-cards", items(island).map { card(island, $0, usual) } + islandExtras(usual),
        dark: dark)
      try await gallery(
        "awake-cards",
        items(awake).map { card(awake, $0, usual) }
          + items(bluetooth).map {
            card(bluetooth, $0, usual)
          } + items(smooth).map { card(smooth, $0, usual) }, dark: dark)
    }
    try await gallery(
      "island-steps",
      steps(island, usual) + items(island).map { card(island, $0, other) }
        + islandExtras(other), dark: false)
    try await gallery(
      "awake-steps",
      steps(awake, usual) + steps(bluetooth, usual) + steps(smooth, usual)
        + items(awake).map { card(awake, $0, other) }
        + items(bluetooth).map { card(bluetooth, $0, other) }
        + items(smooth).map { card(smooth, $0, other) }, dark: false)
  }
}

/// 截图自检：有标题栏的窗口摆在屏外（系统默认会把它挪回屏幕里）
private final class IslandPaneSnapshotWindow: NSWindow {
  override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect {
    frameRect
  }
}
