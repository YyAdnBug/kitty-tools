// 「设置的演示」第 4 批（截图页、录制页）留下的截图自检：识字 / 窗口阴影的缩略图，和截图页、两个子页、「高级…」、录制页、
// 录制「高级…」整页（功能开着；「高级…」ⓘ 里的小舞台 2026-12-21 删了）。
// 浅 / 深各一张，英文加 -testLanguage en -testRegion US；几十秒，图以 settings-demo-capture- 开头：
// -only-testing:'KittyToolsTests/SnapshotProbeTests/settingsDemosCapture()'。偏好全在临时偏好域里（选过的保存文件夹是一个
// 临时文件夹的路径，只记名字、不碰它），不碰 Dev 版的偏好和钥匙串。

import AppKit
import Carbon.HIToolbox
import SwiftUI
import Testing

@testable import KittyTools

extension SnapshotProbeTests {
  @Test(.enabled(if: directory != nil)) func settingsDemosCapture() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    var suites: [String] = []
    defer {
      for name in suites { UserDefaults(suiteName: name)?.removePersistentDomain(forName: name) }
    }
    func prefs(_ values: [String: Any]) throws -> UserDefaults {
      let name = "kitty-snapshot-demo-capture-\(UUID().uuidString)"
      let defaults = try #require(UserDefaults(suiteName: name))
      suites.append(name)
      // 整页不灰
      defaults.set(true, forKey: Feature.screenshot.prefsKey)
      defaults.set(true, forKey: Feature.record.prefsKey)
      for (key, value) in values { defaults.set(value, forKey: key) }
      return defaults
    }

    // 默认的；另一种（选过文件夹、拷成 JPG 文件、快门声关、方框键改成 B、整条菜单栏叫晾衣绳、连网页里的也认、保持原色、
    // 不出提示、带指针、藏桌面图标、历史关、7 天、不限、录屏标准清晰度、选过麦克风、录屏键清除了）
    let usual = try prefs([:])
    let other = try prefs([
      Prefs.screenshotSaveDirectory: "/tmp/kitty-snapshot/截图收件箱",
      Prefs.screenshotSaveDirectoryName: "截图收件箱",
      Prefs.screenshotCopyAs: "file", Prefs.screenshotSavesJPEG: true,
      Prefs.screenshotShutterSound: false,
      ShotKey.rectangle.prefsKey: HotKeyAction.stored(HotKey(keyCode: kVK_ANSI_B, modifiers: 0)),
      Prefs.clotheslineReveal: Prefs.ClotheslineReveal.whole.rawValue,
      Prefs.screenshotFindsElements: true, Prefs.screenshotFindsWebElements: true,
      Prefs.screenshotKeepsColors: true, Prefs.screenshotShowsHint: false,
      Prefs.screenshotCursor: true, Prefs.captureHideDesktopIcons: true,
      Prefs.shotHistory: false, Prefs.shotHistoryDays: 7, Prefs.shotHistoryMegabytes: 0,
      Prefs.screenRecordSharpness: ScreenRecorder.Sharpness.standard.rawValue,
      Prefs.screenRecordMicrophoneDevice: "snapshot-microphone",
      HotKeyAction.screenRecord.prefsKey: HotKeyAction.stored(nil),
      Prefs.screenshotCornerRadius: 16.0, Prefs.screenshotWindowShadow: false,
      Prefs.screenshotPicksText: true,
    ])

    // 识字、窗口阴影的两张缩略图（两种选中）
    let thumbnails = AnyView(
      Form {
        ForEach([false, true], id: \.self) { picks in
          ThumbnailRow(
            title: "识字", options: [false, true],
            name: { $0 ? String(localized: "在图上选字") : String(localized: "拷贝全部文字") },
            selection: .constant(picks)
          ) { PicksTextThumbnail(picks: $0) }
        }
        ForEach([true, false], id: \.self) { shadow in
          ThumbnailRow(
            title: "窗口截图带阴影", caption: ScreenshotTab.shadowCaption(shadow), options: [true, false],
            name: { $0 ? String(localized: "带阴影") : String(localized: "不带阴影") },
            selection: .constant(shadow)
          ) { WindowShadowThumbnail(shadow: $0) }
        }
        // 只在选了晾衣绳时露出来，整页的图里没有
        ThumbnailRow(
          title: "叫出晾衣绳", options: Prefs.ClotheslineReveal.allCases, name: \.title,
          selection: .constant(.left)
        ) { ClotheslineRevealThumbnail(reveal: $0) }
        // ⓘ 的弹出框拍不到：里面的几种按钮单独摆出来
        PathButtons(
          text: "设置 › 刘海岛 › 音量与亮度，设置 › 快捷键，系统设置 › 声音")
      }
      .formStyle(.grouped))

    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      try snapshot(
        thumbnails.environment(SettingsNavigation(defaults: nil)),
        size: NSSize(width: 560, height: 640), dark: dark,
        to: "\(out)/settings-demo-capture-thumbnails\(suffix).png")
    }

    // 整页（功能开着）：截图页、两个子页、「高级…」、录制页、录制「高级…」
    let navigation = SettingsNavigation(defaults: nil)  // 换页不写用户的偏好
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      for (name, defaults) in [("", usual), ("-other", other)] {
        navigation.path = []
        try snapshot(
          ScreenshotTab(shots: nil).settingsDefaults(defaults).environment(navigation),
          size: NSSize(width: 590, height: 900), dark: dark,
          to: "\(out)/settings-demo-capture-page\(name)\(suffix).png")
        for subpage in [SettingsSubpage.screenshotCapture, .screenshotHistory] {
          navigation.path = [subpage.route]
          try snapshot(
            ScreenshotTab(shots: nil).settingsDefaults(defaults).environment(navigation),
            size: NSSize(width: 590, height: 860), dark: dark,
            to:
              "\(out)/settings-demo-capture-\(subpage.rawValue.replacing(".", with: "-"))\(name)\(suffix).png"
          )
        }
      }
      navigation.path = []
      try snapshot(
        ScreenshotTab(shots: nil, drawsAdvanced: true).settingsDefaults(usual)
          .environment(navigation),
        size: NSSize(width: 480, height: 560), dark: dark,
        to: "\(out)/settings-demo-capture-advanced\(suffix).png")
      try snapshot(
        RecordTab().settingsDefaults(usual), size: NSSize(width: 590, height: 760), dark: dark,
        to: "\(out)/settings-demo-capture-recordpage\(suffix).png")
      try snapshot(
        RecordTab(drawsAdvanced: true).settingsDefaults(usual),
        size: NSSize(width: 480, height: 420),
        dark: dark, to: "\(out)/settings-demo-capture-recordadvanced\(suffix).png")
    }
  }
}
