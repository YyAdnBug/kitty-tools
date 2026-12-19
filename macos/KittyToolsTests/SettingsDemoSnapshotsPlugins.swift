// 「设置的演示」第 9 批（访达右键、保持唤醒、转文字、睡眠关蓝牙、平滑滚动、键位映射、触控板手势「高级…」，连七个介绍页）的截图自检：
// 几块舞台一段段摆出来（开着 / 关着、名单有 / 没有各一张），浅深各一张；「高级…」里的 ⓘ 弹出框和一排几个的缩略图；
// 几页、「高级…」表单、七个介绍页各拍一整页。
// 偏好一律放临时域（用完删），不碰 Dev 版的偏好；名单由参数直接给。
// 用法：TEST_RUNNER_KITTY_SNAPSHOT_DIR=<目录> xcodebuild … test -only-testing:'KittyToolsTests/SnapshotProbeTests/settingsDemosPlugins()'
// 图以 b9- 开头。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

extension SnapshotProbeTests {
  @Test(.enabled(if: directory != nil)) func settingsDemosPlugins() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    var suites: [(name: String, defaults: UserDefaults)] = []
    defer { for suite in suites { suite.defaults.removePersistentDomain(forName: suite.name) } }
    func prefs(_ values: [String: Any]) throws -> UserDefaults {
      let name = "kitty-snapshot-b9-\(UUID().uuidString)"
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
    func pop(_ text: LocalizedStringResource, _ demo: some View) -> AnyView {
      AnyView(InfoDemoPopover(text: text) { demo })
    }
    let usual = try prefs([:])

    // MARK: 访达右键
    let folders = Prefs.finderTransferDefault
    let terminal = ["com.apple.Terminal"]
    let skips = try prefs([Prefs.finderCompressSkip: "node_modules, .git"])
    let oneSkip = try prefs([Prefs.finderCompressSkip: "node_modules"])
    typealias FinderRow = (
      FinderMenuDemoScene, FinderMenuDemoFrame, [String], [String], UserDefaults
    )
    let finderRows: [FinderRow] = [
      (.overview, .init(beat: 0), folders, terminal, usual),
      (.overview, .init(beat: 1, pressed: true), folders, terminal, usual),
      (.overview, .still(.overview), folders, terminal, usual),
      (.compressSkip, .init(beat: 1, row: 3), folders, terminal, skips),
      (.compressSkip, .init(beat: 2), folders, terminal, skips),
      (.compressSkip, .still(.compressSkip), folders, terminal, skips),
      (.compressSkip, .still(.compressSkip), folders, terminal, oneSkip),
      (.compressSkip, .still(.compressSkip), folders, terminal, usual),
      (.folders, .init(beat: 2, row: 2), folders, terminal, usual),
      (.folders, .still(.folders), folders, terminal, usual),
      (.folders, .init(beat: 2, row: 2), [], terminal, usual),
      (.folders, .still(.folders), [], terminal, usual),
      (.openWith, .init(beat: 1, row: 2), folders, terminal, usual),
      (.openWith, .still(.openWith), folders, terminal, usual),
      (.openWith, .still(.openWith), folders, [], usual),
    ]
    try sheet(
      "b9-finder-demo",
      finderRows.map { scene, frame, folders, apps, defaults in
        AnyView(
          FinderMenuDemo(staged: (scene, frame), folders: folders, apps: apps)
            .defaultAppStorage(defaults))
      })
    try grid(
      "b9-finder-popovers",
      [
        pop("放进这个文件夹的文件，右键「新建文件 ▸」里就多一项。", FinderTemplateDemo(staged: 0)),
        pop("放进这个文件夹的文件，右键「新建文件 ▸」里就多一项。", FinderTemplateDemo(staged: 2)),
        pop("剪切之后按 ⌘V 是移动。", FinderKeysDemo(on: true, staged: 1)),
        pop("剪切之后按 ⌘V 是移动。", FinderKeysDemo(on: true, staged: 2)),
        pop("剪切之后按 ⌘V 是移动。", FinderKeysDemo(on: false, staged: 2)),
        pop("解压好了，压缩包挪进废纸篓。", FinderTrashAfterExtractDemo(on: true, staged: 1)),
        pop("解压好了，压缩包挪进废纸篓。", FinderTrashAfterExtractDemo(on: true, staged: 2)),
        pop("解压好了，压缩包挪进废纸篓。", FinderTrashAfterExtractDemo(on: false, staged: 2)),
      ])

    // MARK: 保持唤醒
    func schedule(_ change: (inout KeepAwakePlan.Schedule) -> Void) -> String {
      var schedule = KeepAwakePlan.Schedule()
      change(&schedule)
      return schedule.encoded
    }
    let workdays = try prefs([Prefs.keepAwakeSchedule: schedule { $0.isOn = true }])
    let overnight = try prefs([
      Prefs.keepAwakeSchedule: schedule {
        $0.isOn = true
        $0.weekdays = [6, 7]
        $0.start = 22 * 60
        $0.end = 2 * 60
      }
    ])
    let allDay = try prefs([
      Prefs.keepAwakeSchedule: schedule {
        $0.isOn = true
        $0.allDay = true
        $0.weekdays = Set(1...7)
      }
    ])
    let dark = try prefs([Prefs.keepAwakeDisplay: false])
    let apps = ["com.apple.Safari", "com.apple.dt.Xcode", "com.apple.TextEdit"]
    /// 时段那一段的静止帧（同 KeepAwakeDemo.still：「现在」停在时段正中，在时段里亮着）
    func scheduleStill(_ text: String) -> KeepAwakeDemoFrame {
      let schedule = KeepAwakePlan.Schedule.decode(text)
      var frame = KeepAwakeDemoFrame.still(.schedule)
      frame.marker = KeepAwakeDemo.mid(schedule)
      if !schedule.isOn {
        frame.screen = .asleep
        frame.active = false
      }
      return frame
    }
    // 自动停（0.11.1 合进来的两行）：都关着、阈值 30%
    let stopsOff = try prefs([
      Prefs.keepAwakeStopOnLock: false, Prefs.keepAwakeStopOnLowBattery: false,
      Prefs.keepAwakeBatteryThreshold: 30,
    ])
    typealias AwakeRow = (KeepAwakeDemoScene, KeepAwakeDemoFrame, Int, [String], UserDefaults)
    let awakeRows: [AwakeRow] = [
      (.now, .init(ring: 0.25, active: true), 1, [], usual),
      (.now, .still(.now), 1, [], usual),
      (.now, .init(screen: .asleep, ring: 1, work: 0.9), 1, [], usual),
      (.now, .init(ring: 1, active: true, work: 0.55), 4, [], usual),
      (.display, .still(.display), 1, [], usual),
      (.display, .init(screen: .dark, ring: 1, active: true, work: 0.7), 1, [], dark),
      (.schedule, scheduleStill(schedule { $0.isOn = true }), 1, [], workdays),
      (.schedule, .init(screen: .asleep, marker: 0.15), 1, [], workdays),
      (
        .schedule, scheduleStill(overnight.string(forKey: Prefs.keepAwakeSchedule) ?? ""), 1, [],
        overnight
      ),
      (
        .schedule, scheduleStill(allDay.string(forKey: Prefs.keepAwakeSchedule) ?? ""), 1, [],
        allDay
      ),
      (.schedule, scheduleStill(""), 1, [], usual),
      (.apps, .still(.apps), 1, apps, usual),
      (.apps, .init(screen: .asleep), 1, apps, usual),
      (.apps, .init(screen: .asleep), 1, [], usual),
      (.stopOnLock, .init(active: true, work: 0.5, locked: true), 1, [], usual),
      (.stopOnLock, .still(.stopOnLock), 1, [], usual),
      (.stopOnLock, .init(active: true, work: 0.7, locked: true), 1, [], stopsOff),
      (.lowBattery, .init(active: true, work: 0.5, battery: 30), 1, [], usual),
      (.lowBattery, .init(screen: .asleep, work: 0.6, battery: 20), 1, [], usual),
      (.lowBattery, .init(screen: .dark, work: 0.6, battery: 60, lowPower: true), 1, [], usual),
      (.lowBattery, .init(active: true, work: 0.7, battery: 30), 1, [], stopsOff),
    ]
    try sheet(
      "b9-keep-awake-demo",
      awakeRows.map { scene, frame, preset, apps, defaults in
        AnyView(
          KeepAwakeDemo(staged: (scene, frame), preset: preset, apps: apps)
            .defaultAppStorage(defaults))
      })

    // MARK: 转文字
    let english = try prefs([Prefs.transcribeLanguage: "en_US"])
    let glossary = try prefs([Prefs.transcribeGlossary: "SwiftUI\n张伟"])
    let live = try prefs([Prefs.transcribeLive: true])
    let correct = try prefs([Prefs.transcribeLive: true, Prefs.transcribeLiveCorrect: true])
    typealias TranscribeRow = (TranscribeDemoScene, TranscribeDemoFrame, UserDefaults)
    let transcribeRows: [TranscribeRow] = [
      (.open, .init(lines: 1, file: true), usual),
      (.open, .still(.open), usual),
      (.language, .still(.language), usual),
      (.language, .still(.language), english),
      (.glossary, .init(lines: 4, talk: 0), glossary),
      (.glossary, .still(.glossary), glossary),
      (.glossary, .init(lines: 4, talk: 0), usual),
      (.live, .still(.live), live),
      (.live, .still(.live), usual),
      (.liveCorrect, .init(lines: 2, talk: 2), correct),
      (.liveCorrect, .still(.liveCorrect), correct),
      (.liveCorrect, .init(lines: 2, talk: 2), live),
    ]
    try sheet(
      "b9-transcribe-demo",
      transcribeRows.map { scene, frame, defaults in
        AnyView(TranscribeDemo(staged: (scene, frame)).defaultAppStorage(defaults))
      })

    // MARK: 睡眠关蓝牙
    let anySleep = try prefs([
      Prefs.bluetoothSnoozeLidOnly: false, Prefs.bluetoothSnoozeReopen: false,
    ])
    typealias BluetoothRow = (BluetoothSnoozeDemoScene, BluetoothSnoozeDemoFrame, UserDefaults)
    let bluetoothRows: [BluetoothRow] = [
      (.lidOnly, .init(closed: true, asleep: true, bluetooth: false, beat: 0), usual),
      (.lidOnly, .init(beat: 1), usual),
      (.lidOnly, .still(.lidOnly, lidOnly: true, reopen: true), usual),
      (.lidOnly, .still(.lidOnly, lidOnly: false, reopen: false), anySleep),
      (.reopen, .init(closed: true, asleep: true, bluetooth: false, beat: 0), usual),
      (.reopen, .still(.reopen, lidOnly: true, reopen: true), usual),
      (.reopen, .still(.reopen, lidOnly: false, reopen: false), anySleep),
    ]
    try sheet(
      "b9-bluetooth-demo",
      bluetoothRows.map { scene, frame, defaults in
        AnyView(BluetoothSnoozeDemo(staged: (scene, frame)).defaultAppStorage(defaults))
      })

    // MARK: 平滑滚动（左右反向、停用的 App）和键位映射
    let reversed = try prefs([Prefs.smoothScrollReverseHorizontal: true])
    let excluded = ["com.apple.TextEdit", "com.apple.Preview"]
    let smoothRows: [AnyView] = [
      AnyView(
        SmoothScrollDemo(staged: (.horizontal, .init(notches: 1, smoothed: true)))
          .defaultAppStorage(usual)),
      AnyView(
        SmoothScrollDemo(staged: (.horizontal, .still(.horizontal))).defaultAppStorage(usual)),
      AnyView(
        SmoothScrollDemo(staged: (.horizontal, .still(.horizontal))).defaultAppStorage(reversed)),
      AnyView(
        SmoothScrollDemo(staged: (.excluded, .still(.excluded)), excluded: excluded)
          .defaultAppStorage(usual)),
      AnyView(SmoothScrollDemo(staged: (.excluded, .still(.excluded))).defaultAppStorage(usual)),
    ]
    try sheet("b9-smooth-demo", smoothRows)

    // MARK: 触控板手势「高级…」
    let edges = try prefs([
      FingerGesture.Edge.left.effectKey: EdgeEffect.brightness.rawValue,
      FingerGesture.Edge.right.effectKey: EdgeEffect.volume.rawValue,
      FingerGesture.Edge.top.effectKey: EdgeEffect.switchApps.rawValue,
      FingerGesture.Edge.left.stepKey: 0.02,
      FingerGesture.Edge.right.stepKey: 0.2,
      FingerGesture.Edge.left.hapticsKey: EdgeHaptics.light.rawValue,
      FingerGesture.Edge.right.hapticsKey: EdgeHaptics.strong.rawValue,
      FingerGesture.Edge.bottom.hapticsKey: EdgeHaptics.off.rawValue,
      FingerGesture.Edge.left.fineKey: true,
    ])
    func edge(_ view: some View) -> AnyView { AnyView(view.defaultAppStorage(edges)) }
    try grid(
      "b9-trackpad-popovers",
      [
        edge(pop("手指顺着边滑多远算一步。", EdgeStepDemo(edge: .left, effect: .brightness, staged: 1))),
        edge(pop("手指顺着边滑多远算一步。", EdgeStepDemo(edge: .left, effect: .brightness, staged: 2))),
        edge(pop("手指顺着边滑多远算一步。", EdgeStepDemo(edge: .right, effect: .volume, staged: 2))),
        AnyView(
          pop("手指顺着边滑多远算一步。", EdgeStepDemo(edge: .bottom, effect: .off, staged: 2))
            .defaultAppStorage(usual)),
        edge(pop("滑过一步时触控板震一下。", EdgeHapticsDemo(edge: .left, effect: .brightness, staged: 2))),
        edge(pop("滑过一步时触控板震一下。", EdgeHapticsDemo(edge: .top, effect: .switchApps, staged: 2))),
        edge(pop("滑过一步时触控板震一下。", EdgeHapticsDemo(edge: .right, effect: .volume, staged: 2))),
        edge(pop("滑过一步时触控板震一下。", EdgeHapticsDemo(edge: .bottom, effect: .seek, staged: 2))),
        edge(pop("亮度、音量每一步只走四分之一格。", EdgeFineDemo(edge: .left, effect: .brightness, staged: 2))),
        edge(pop("亮度、音量每一步只走四分之一格。", EdgeFineDemo(edge: .right, effect: .volume, staged: 2))),
        edge(pop("亮度、音量每一步只走四分之一格。", EdgeFineDemo(edge: .top, effect: .switchApps, staged: 2))),
        edge(pop("亮度、音量每一步只走四分之一格。", EdgeFineDemo(edge: .left, effect: .brightness, staged: 0))),
      ])
    for dark in [false, true] {
      try snapshot(
        HStack(spacing: 10) {
          ForEach([1, 5, 9, 14, 20], id: \.self) { EdgeSlotsThumbnail(slots: $0) }
        }.padding(20), size: NSSize(width: 460, height: 90), dark: dark,
        to: "\(out)/b9-trackpad-slots\(dark ? "-dark" : "").png")
    }

    // MARK: 整页
    let page = try prefs([
      Feature.finderMenu.prefsKey: true, Feature.keepAwake.prefsKey: true,
      Feature.transcribe.prefsKey: true, Feature.bluetoothSnooze.prefsKey: true,
      Feature.smoothScroll.prefsKey: true, Feature.keyRemapping.prefsKey: true,
      Feature.trackpadGestures.prefsKey: true, Feature.appShortcuts.prefsKey: true,
      Prefs.finderMenuKeys: true, Prefs.finderTrashAfterExtract: true,
      FingerGesture.Edge.top.effectKey: EdgeEffect.switchApps.rawValue,
      FingerGesture.Edge.left.effectKey: EdgeEffect.brightness.rawValue,
    ])
    let navigation = SettingsNavigation(defaults: nil)
    let center = TranscribeCenter(
      dataDirectory: URL.temporaryDirectory.appending(path: "kitty-snap-b9"))
    let pages: [(String, AnyView, CGFloat)] = [
      (
        "b9-page-finder",
        AnyView(
          FinderMenuTab(
            extensionEnabled: true, finderAutomation: .granted, desktopInICloud: false,
            defaults: page)), 1000
      ),
      (
        "b9-page-finder-advanced",
        AnyView(
          FinderMenuTab(
            extensionEnabled: true, finderAutomation: .granted, desktopInICloud: false,
            accessibilityTrusted: true, drawsAdvanced: true, defaults: page)), 560
      ),
      (
        "b9-page-keep-awake",
        AnyView(KeepAwakeTab(keepAwake: KeepAwake(defaults: page), apps: apps)), 1100
      ),
      ("b9-page-transcribe", AnyView(TranscribeTab(center: center, hotKeys: HotKeyCenter())), 900),
      ("b9-page-bluetooth", AnyView(BluetoothSnoozeTab(requestAccess: {}, authorized: true)), 640),
      (
        "b9-page-smooth",
        AnyView(
          SmoothScrollTab(
            smoothScroll: SmoothScroll(defaults: page, observes: false), authorized: true,
            others: [], natural: true, excluded: excluded)), 1500
      ),
      (
        "b9-page-trackpad-advanced",
        AnyView(TrackpadGesturesTab(fixed: .init(), drawsAdvanced: true)), 900
      ),
    ]
    let intros: [Feature] = [
      .finderMenu, .keepAwake, .transcribe, .bluetoothSnooze, .smoothScroll, .appShortcuts,
      .keyRemapping,
    ]
    let introPages = intros.map { plugin in
      (
        "b9-intro-\(plugin.rawValue)",
        AnyView(
          NavigationStack {
            PluginIntroPage(plugin: plugin, granted: { _ in true }, stillPreview: true)
          }), CGFloat(760)
      )
    }
    for (name, view, height) in pages + introPages {
      for dark in [false, true] {
        try snapshot(
          view.defaultAppStorage(page).environment(navigation),
          size: NSSize(width: 640, height: height), dark: dark,
          to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }
  }
}
