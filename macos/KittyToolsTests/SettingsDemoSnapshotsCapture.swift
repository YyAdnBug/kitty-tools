// 「设置的演示」第 4 批（截图页、录制页）的截图自检：「高级…」ⓘ 弹出框里的小舞台、识字 / 窗口阴影的缩略图，和截图页、两个子页、
// 「高级…」、录制页、录制「高级…」整页（功能开着）。外面和子页的行 2026-12-18 起在右边的演示窗格里，截图在
// SettingsPaneSnapshotsCapture.swift。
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

    // ⓘ 弹出框（D7）：说明照真的写（目录里的原文当 key）
    func popover(_ text: String, _ demo: some View) -> AnyView {
      AnyView(InfoDemoPopover(text: Self.key(text)) { demo }.defaultAppStorage(usual))
    }
    let jpeg = "存储、拖出去、拷贝成文件、共享的都是 JPG；拷贝的图像照旧是 PNG。截图历史里留的原图不变。"
    let oneX = "存储、拖出去、拷贝、共享的都按这个大小。截图历史里留的原图不变。"
    let delay = "数完再冻结屏幕、开始框选，工具提示、菜单这类一按键就消失的也截得到。倒数时按 Esc 或点 ✕ 取消，点数字马上截；快捷键在快捷键页设。"
    let reveal = "挪动了就重新计时，所以划过菜单栏不会叫出来。"
    let pin = "⌘C 拷贝。空白处照旧拖着挪，按住 ⌥ 在哪都能挪。"
    let ocr = "面板收起两分钟后释放识字模型占用的内存，下次识字时要重新加载。关掉后模型一直留着，开着截图或翻译时启动就在后台加载好，第一次识字快一点。"
    let fps = "60 fps 更顺，文件大约大一半；大屏上可能录不满 60。"
    let codec = "HEVC 同样的画面小三分之一左右，部分 App 和旧设备可能放不了。"
    let immediate = "按快捷键（或点菜单栏、启动器里的「录音」）先在屏幕底部打开录音控制条，点 ● 或再按一次才开始录。"
    let popovers: [AnyView] = [
      popover(jpeg, ShotFormatDemo(jpeg: false, staged: 1)),
      popover(jpeg, ShotFormatDemo(jpeg: true, staged: 1)),
      popover(oneX, ShotScaleDemo(oneX: false, staged: 1)),
      popover(oneX, ShotScaleDemo(oneX: true, staged: 1)),
      popover(delay, ShotDelayDemo(seconds: 5, staged: 0)),
      popover(delay, ShotDelayDemo(seconds: 10, staged: 3)),
      popover(reveal, ClotheslineDelayDemo(delay: 0.6, enabled: true, staged: 2)),
      popover(reveal, ClotheslineDelayDemo(delay: 0.3, enabled: true, staged: 3)),
      popover(reveal, ClotheslineDelayDemo(delay: 0.3, enabled: false, staged: 3)),
      popover(reveal, ClotheslineDelayDemo(delay: 0.3, enabled: true, zone: .right, staged: 2)),
      popover(reveal, ClotheslineDelayDemo(delay: 0.3, enabled: true, zone: .whole, staged: 3)),
      popover(pin, PinTextDemo(on: true, staged: 2)),
      popover(pin, PinTextDemo(on: false, staged: 2)),
      popover(ocr, ReleaseOCRDemo(on: true, staged: 2)),
      popover(ocr, ReleaseOCRDemo(on: false, staged: 2)),
      popover(fps, FrameRateDemo(fps: 30, staged: 1)),
      popover(fps, FrameRateDemo(fps: 60, staged: 1)),
      popover(codec, CodecDemo(hevc: false, staged: 1)),
      popover(codec, CodecDemo(hevc: true, staged: 1)),
      popover(immediate, StartsImmediatelyDemo(on: true, staged: 1)),
      popover(immediate, StartsImmediatelyDemo(on: false, staged: 1)),
      popover(immediate, StartsImmediatelyDemo(on: false, staged: 2)),
    ]
    // 识字、窗口阴影的两张缩略图（两种选中）
    let thumbnails = AnyView(
      Form {
        ForEach([false, true], id: \.self) { picks in
          ThumbnailRow(
            title: "识字", caption: ScreenshotTab.picksTextCaption(picks), options: [false, true],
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
      }
      .formStyle(.grouped))

    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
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
        to: "\(out)/settings-demo-capture-popovers\(suffix).png")
      try snapshot(
        thumbnails, size: NSSize(width: 560, height: 500), dark: dark,
        to: "\(out)/settings-demo-capture-thumbnails\(suffix).png")
    }

    // 整页（功能开着）：截图页、两个子页、「高级…」、录制页、录制「高级…」
    let navigation = SettingsNavigation(defaults: nil)  // 换页不写用户的偏好
    for dark in [false, true] {
      let suffix = dark ? "-dark" : ""
      for (name, defaults) in [("", usual), ("-other", other)] {
        navigation.path = []
        try snapshot(
          ScreenshotTab(shots: nil).defaultAppStorage(defaults).environment(navigation),
          size: NSSize(width: 590, height: 900), dark: dark,
          to: "\(out)/settings-demo-capture-page\(name)\(suffix).png")
        for subpage in [SettingsSubpage.screenshotCapture, .screenshotHistory] {
          navigation.path = [subpage.route]
          try snapshot(
            ScreenshotTab(shots: nil).defaultAppStorage(defaults).environment(navigation),
            size: NSSize(width: 590, height: 860), dark: dark,
            to:
              "\(out)/settings-demo-capture-\(subpage.rawValue.replacing(".", with: "-"))\(name)\(suffix).png"
          )
        }
      }
      navigation.path = []
      try snapshot(
        ScreenshotTab(shots: nil, drawsAdvanced: true).defaultAppStorage(usual)
          .environment(navigation),
        size: NSSize(width: 480, height: 560), dark: dark,
        to: "\(out)/settings-demo-capture-advanced\(suffix).png")
      try snapshot(
        RecordTab().defaultAppStorage(usual), size: NSSize(width: 590, height: 760), dark: dark,
        to: "\(out)/settings-demo-capture-recordpage\(suffix).png")
      try snapshot(
        RecordTab(drawsAdvanced: true).defaultAppStorage(usual),
        size: NSSize(width: 480, height: 420),
        dark: dark, to: "\(out)/settings-demo-capture-recordadvanced\(suffix).png")
    }
  }
}
