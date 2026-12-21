// 「设置的演示」第 9 批（访达右键、保持唤醒、转文字、睡眠关蓝牙、平滑滚动、键位映射、触控板手势「高级…」，连七个介绍页）留下的截图自检：
// 触控板手势一排几个的缩略图；几页、「高级…」表单、七个介绍页各拍一整页（「高级…」ⓘ 里的小舞台 2026-12-21 删了）。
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

    // MARK: 触控板手势「高级…」一排几个的缩略图
    for dark in [false, true] {
      try snapshot(
        HStack(spacing: 10) {
          ForEach([1, 5, 9, 14, 20], id: \.self) { EdgeSlotsThumbnail(slots: $0) }
        }.padding(20), size: NSSize(width: 460, height: 90), dark: dark,
        to: "\(out)/b9-trackpad-slots\(dark ? "-dark" : "").png")
    }

    // MARK: 整页
    let apps = ["com.apple.Safari", "com.apple.dt.Xcode", "com.apple.TextEdit"]
    let excluded = ["com.apple.TextEdit", "com.apple.Preview"]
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
      .snippets, .finderMenu, .keepAwake, .transcribe, .bluetoothSnooze, .smoothScroll,
      .appShortcuts,
      .keyRemapping,
    ]
    let introPages = intros.map { plugin in
      (
        "b9-intro-\(plugin.rawValue)",
        AnyView(
          NavigationStack {
            PluginIntroPage(plugin: plugin, granted: { _ in true })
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
