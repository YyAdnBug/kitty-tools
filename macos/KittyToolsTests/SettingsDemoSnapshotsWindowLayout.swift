// 窗口布局插件（2026-12-19）的截图自检：页头和介绍页那块演示一拍拍摆出来（静止帧、一开始、左半屏按下去描出要去的那块、到位、
// 左上四分之一、左三分之一、最大化、还原、没设键的几乎最大化灰字），浅深各一张；设置页（辅助功能没给 / 给了）和介绍页各拍一整页。
// 偏好放临时域（用完删），键帽上的字由帧直接给（默认键），不读 Dev 版的偏好。英文加 -testLanguage en -testRegion US。
// 几秒，图以 window-layout- 开头：-only-testing:'KittyToolsTests/SnapshotProbeTests/windowLayout()'

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

extension SnapshotProbeTests {
  @Test(.enabled(if: directory != nil)) func windowLayout() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    // 添加着（设置页）、没添加（介绍页）各一份临时偏好
    let added = "kitty-snapshot-window-layout-\(UUID().uuidString)"
    let absent = "kitty-snapshot-window-layout-off-\(UUID().uuidString)"
    let defaults = try #require(UserDefaults(suiteName: added))
    let notAdded = try #require(UserDefaults(suiteName: absent))
    defer {
      defaults.removePersistentDomain(forName: added)
      notAdded.removePersistentDomain(forName: absent)
    }
    defaults.set(true, forKey: Feature.windowLayout.prefsKey)
    notAdded.set(false, forKey: Feature.windowLayout.prefsKey)

    // MARK: 演示
    let tour = WindowLayoutDemoFrame.tour
    func step(
      _ index: Int, window: CGRect? = nil, zone: CGRect? = nil, held: Bool = false
    ) -> WindowLayoutDemoFrame {
      let action = tour[index].action
      return WindowLayoutDemoFrame(
        action: action, window: window ?? tour[index].window, zone: zone, held: held,
        keys: KeyCombo.caps(action.defaultHotKey?.display ?? ""))
    }
    var still = WindowLayoutDemoFrame.still
    still.keys = KeyCombo.caps(HotKeyAction.layoutLeftHalf.defaultHotKey?.display ?? "")
    let almost = WindowLayoutDemoFrame(
      action: .layoutAlmostMaximize,
      window: WindowPlacement.frame(
        for: .layoutAlmostMaximize, in: WindowLayoutDemoFrame.screen,
        window: WindowLayoutDemoFrame.home) ?? WindowLayoutDemoFrame.home, keys: [])
    let frames: [WindowLayoutDemoFrame] = [
      still,
      step(0, window: WindowLayoutDemoFrame.home),
      step(1, window: tour[0].window, zone: tour[1].window, held: true),
      step(1), step(3), step(4), step(5), step(6), almost,
    ]
    for dark in [false, true] {
      try snapshot(
        VStack(spacing: 10) {
          ForEach(frames.indices, id: \.self) { WindowLayoutDemo(staged: frames[$0]) }
        }
        .padding(20),
        size: NSSize(width: 640, height: CGFloat(frames.count) * 130 + 30),
        dark: dark, to: "\(out)/window-layout-demo\(dark ? "-dark" : "").png")
    }

    // MARK: 整页
    let navigation = SettingsNavigation(defaults: nil)
    let pages: [(String, AnyView, CGFloat, UserDefaults)] = [
      (
        "window-layout-page", AnyView(WindowLayoutTab(trusted: false, fixed: (false, false))), 760,
        defaults
      ),
      (
        "window-layout-page-granted",
        AnyView(WindowLayoutTab(trusted: true, fixed: (false, false))), 640, defaults
      ),
      // 别的摆窗口工具在跑、旁白开着：「快捷键 ›」下面那两行
      (
        "window-layout-page-notes", AnyView(WindowLayoutTab(trusted: true, fixed: (true, true))),
        700, defaults
      ),
      (
        "window-layout-intro",
        AnyView(
          NavigationStack {
            PluginIntroPage(plugin: .windowLayout, granted: { _ in false }, stillPreview: true)
          }), 1500, notAdded
      ),
    ]
    for (name, view, height, prefs) in pages {
      for dark in [false, true] {
        try snapshot(
          view.defaultAppStorage(prefs).environment(navigation),
          size: NSSize(width: 640, height: height), dark: dark,
          to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }
  }
}
