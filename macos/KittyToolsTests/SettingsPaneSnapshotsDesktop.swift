// 右边的演示窗格推到程序坞预览、启动台、菜单栏收纳、访达右键、触控板手势、App 快捷键、键位映射七页（2026-12-18，第 4 路「Desktop」；
// 画面在 Settings/DockPreviewPane、LaunchpadPane、MenuBarTidyPane、FinderMenuPane、TrackpadGesturesPane、AppShortcutsPane、
// KeyRemappingPane）的截图自检：整扇设置窗（带标题栏和工具栏、宽 1060）停在这几页和程序坞预览的「外观与窗口」子页——没停在任何
// 一行、停在几行（卡片在不同高度、描圈在不同部位）、刚改了一项（之前 / 之后两帧）、窗口窄了（窗格收起、页头退回那一条）、深色；
// 外加每一页每一行那张卡的画廊（过程类另摆前几步）。英文加 -testLanguage en -testRegion US。图以 settings-pane-desk- 开头：
// -only-testing:'KittyToolsTests/SnapshotProbeTests/settingsPaneDesktop()'。
// 偏好全在临时偏好域里（导航状态也用它），不碰 Dev 版的；访达右键每一项放在哪读的是这台的（只读）。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

extension SnapshotProbeTests {
  @Test(.enabled(if: directory != nil)) func settingsPaneDesktop() throws {
    let out = try #require(Self.directory)
    try FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
    Prefs.registerDefaults()
    var suites: [String] = []
    defer { for name in suites { TestDefaults.remove(name) } }
    let plugins: [Feature] = [
      .dockPreview, .launchpad, .menuBarTidy, .finderMenu, .trackpadGestures, .appShortcuts,
      .keyRemapping,
    ]
    func prefs(_ values: [String: Any]) throws -> UserDefaults {
      let name = TestDefaults.name("kitty-snapshot-pane-desk")
      let defaults = try #require(UserDefaults(suiteName: name))
      suites.append(name)
      for feature in plugins { defaults.set(true, forKey: feature.prefsKey) }
      for (key, value) in values { defaults.set(value, forKey: key) }
      return defaults
    }

    /// 菜单栏收纳布局里的几格（没 start()：不放小箭头、不读菜单栏）
    func tidy(_ defaults: UserDefaults) -> MenuBarTidy {
      let tidy = MenuBarTidy(defaults: defaults)
      tidy.apps = [
        .init(
          bundleID: "com.apple.Safari", name: "Safari", pid: -1, count: 1,
          outsideApplications: false),
        .init(
          bundleID: "com.apple.iCal", name: "Calendar", pid: -1, count: 1,
          outsideApplications: false),
        .init(
          bundleID: "com.apple.Notes", name: "Notes", pid: -1, count: 1, outsideApplications: false),
      ]
      tidy.sections = [
        "com.apple.Safari": .hidden, "com.apple.iCal": .hidden, "com.apple.Notes": .shown,
      ]
      return tidy
    }

    /// 整扇设置窗：停在 page（推进到 path）、指着 item / detail（nil = 没停过），过程摆到 step
    func window(
      _ name: String, page: SettingsPage, path: [String] = [], defaults: UserDefaults,
      item: SettingsItem?, detail: String? = nil, step: Int? = nil,
      size: NSSize = SettingsPane.firstWindow, dark: Bool = false
    ) throws {
      let file = "\(out)/settings-pane-desk-\(name)\(dark ? "-dark" : "").png"
      guard Self.wants(file) else { return }
      let navigation = SettingsNavigation(defaults: defaults)
      navigation.page = page
      navigation.path = path
      // 窗口放不放得下窗格：真的设置窗在 windowDidResize 里量（SettingsWindow），这里照窗口宽摆
      navigation.pane.fits = size.width >= SettingsPane.minWindowWidth
      if let item { navigation.pane.point(at: item, detail: detail, frame: nil) }
      let menuBar = tidy(defaults)
      let root = SettingsRoot(navigation: navigation) { page in
        switch page {
        // 私有接口在不在按固定的「都在」画；授权按固定的「给了」画（图不跟着机器变）
        case .dockPreview: AnyView(DockPreviewTab(missing: []))
        case .launchpad: AnyView(LaunchpadTab())
        case .menuBarTidy: AnyView(MenuBarTidyTab(tidy: menuBar, trusted: true, legacy: false))
        case .finderMenu:
          AnyView(
            FinderMenuTab(
              extensionEnabled: true, extensionStalled: false, finderAutomation: .granted,
              desktopInICloud: false, accessibilityTrusted: true))
        case .trackpadGestures: AnyView(TrackpadGesturesTab(fixed: .init()))
        case .appShortcuts: AnyView(AppShortcutsTab(trusted: true))
        // 没 start()：不列键盘、不碰系统的键位
        case .keyRemapping: AnyView(KeyRemappingTab(remapping: KeyRemapping(rulesKey: "unused")))
        default: AnyView(EmptyView())
        }
      } onboarding: {
        AnyView(EmptyView())
      }
      .environment(\.paneStaged, step)
      .defaultAppStorage(defaults)
      let titled = DeskPaneSnapshotWindow(contentViewController: .windowContent(root))
      titled.title = page.title
      titled.styleMask = [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView]
      titled.toolbarStyle = .unified
      titled.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
      titled.setContentSize(size)
      titled.setFrameOrigin(NSPoint(x: -20000, y: -20000))
      titled.orderFront(nil)
      defer { titled.orderOut(nil) }
      for _ in 0..<14 { RunLoop.main.run(until: Date.now.addingTimeInterval(0.1)) }
      let frame = try #require(titled.contentView?.superview)
      let bitmap = try #require(frame.bitmapImageRepForCachingDisplay(in: frame.bounds))
      frame.cacheDisplay(in: frame.bounds, to: bitmap)
      try #require(bitmap.representation(using: .png, properties: [:])).write(
        to: URL(filePath: file))
    }

    let usual = try prefs([
      Prefs.menuBarTidySections: MenuBarSections.encode([
        "com.apple.Safari": .hidden, "com.apple.iCal": .hidden, "com.apple.Notes": .shown,
      ])
    ])
    let tall = NSSize(width: SettingsPane.firstWindow.width, height: 1000)
    let narrow = NSSize(width: 900, height: 640)
    let switcher = [SettingsSubpage.dockPreviewSwitcher.route]

    // MARK: 程序坞预览
    let dockOff = try prefs([
      Prefs.dockPreviewHover: false, Prefs.dockPreviewCmdTab: false,
      Prefs.dockPreviewClickHide: true, Prefs.dockPreviewClickStyle: "minimize",
      Prefs.dockPreviewClickMultiple: "front", Prefs.dockPreviewReplaceCmdTab: true,
      Prefs.dockPreviewSwitcherLook: "icons", Prefs.dockPreviewSwitcherMerges: true,
      Prefs.dockPreviewSwitcherPreview: true, Prefs.dockPreviewSwitcherRelease: "stay",
      Prefs.dockPreviewSwitcherScreen: "front", Prefs.dockPreviewSwitcherOrder: "app",
      Prefs.dockPreviewSwitcherTucked: "hide", Prefs.dockPreviewSwitcherWindowless: true,
      Prefs.dockPreviewSwitcherSpaces: false, Prefs.dockPreviewSwitcherSize: "large",
    ])
    let titles = try prefs([Prefs.dockPreviewSwitcherLook: "titles"])
    for dark in [false, true] {
      try window("dock-rest", page: .dockPreview, defaults: usual, item: nil, dark: dark)
      try window(
        "dock-switcher", page: .dockPreview, defaults: usual, item: .dockPreviewSwitcher, step: 1,
        dark: dark)
    }
    try window("dock-delay", page: .dockPreview, defaults: usual, item: .dockPreviewDelay, step: 1)
    // 刚改了一项：停在图标上时弹出，改之前（开着）/ 改之后（关着，那里一圈虚线）
    try window("dock-hover-before", page: .dockPreview, defaults: usual, item: .dockPreviewHover)
    try window("dock-hover-after", page: .dockPreview, defaults: dockOff, item: .dockPreviewHover)
    try window("dock-cmdtab", page: .dockPreview, defaults: usual, item: .dockPreviewCmdTab)
    try window(
      "dock-click", page: .dockPreview, defaults: dockOff, item: .dockPreviewClickMultiple, step: 2,
      size: tall)
    try window(
      "dock-narrow", page: .dockPreview, defaults: usual, item: .dockPreviewHover, size: narrow)
    try window(
      "dock-sub-look", page: .dockPreview, path: switcher, defaults: usual,
      item: .dockPreviewSwitcherLook)
    try window(
      "dock-sub-badges", page: .dockPreview, path: switcher, defaults: usual,
      item: .dockPreviewSwitcherBadges)
    try window(
      "dock-sub-screen", page: .dockPreview, path: switcher, defaults: dockOff,
      item: .dockPreviewSwitcherScreen, size: tall)
    try window(
      "dock-sub-spaces", page: .dockPreview, path: switcher, defaults: dockOff,
      item: .dockPreviewSwitcherSpaces, size: tall, dark: true)
    try window(
      "dock-sub-excluded", page: .dockPreview, path: switcher, defaults: titles,
      item: .dockPreviewSwitcherExcluded, size: tall)

    // MARK: 启动台
    let launchpadOn = try prefs([
      Prefs.launchpadFrequentRow: true, Prefs.launchpadColumns: 6, Prefs.launchpadRows: 4,
      Prefs.launchpadSmoothPaging: true, Prefs.launchpadCorner: "bottomRight",
      Prefs.launchpadPinchGesture: "five",
    ])
    for dark in [false, true] {
      try window("launchpad-rest", page: .launchpad, defaults: usual, item: nil, dark: dark)
    }
    // 刚改了一项：一页几列，改之前（7 列）/ 改之后（6 列，常用那一排开着）
    try window(
      "launchpad-columns-before", page: .launchpad, defaults: usual, item: .launchpadColumns)
    try window(
      "launchpad-columns-after", page: .launchpad, defaults: launchpadOn, item: .launchpadColumns)
    try window("launchpad-frequent", page: .launchpad, defaults: usual, item: .launchpadFrequent)
    try window(
      "launchpad-hidden", page: .launchpad, defaults: usual, item: .launchpadHidden, step: 1)
    try window(
      "launchpad-pinch", page: .launchpad, defaults: launchpadOn, item: .launchpadPinch, step: 1,
      size: tall)
    try window(
      "launchpad-corner", page: .launchpad, defaults: launchpadOn, item: .launchpadCorner, step: 1,
      size: tall, dark: true)

    // MARK: 菜单栏收纳
    let tidyOn = try prefs([
      Prefs.menuBarTidyAlwaysHidden: true, Prefs.menuBarTidyClick: "bar",
      Prefs.statusItemStyle: StatusItem.IconStyle.color.rawValue,
      Prefs.menuBarTidySections: MenuBarSections.encode([
        "com.apple.Safari": .alwaysHidden, "com.apple.iCal": .hidden,
      ]),
    ])
    for dark in [false, true] {
      try window("tidy-rest", page: .menuBarTidy, defaults: usual, item: nil, dark: dark)
      try window(
        "tidy-tile", page: .menuBarTidy, defaults: usual, item: .menuBarTidyApps,
        detail: "com.apple.Safari", dark: dark)
    }
    // 刚改了一项：点小箭头，改之前（有刘海时用面板）/ 改之后（在菜单栏上露出来，挤到刘海后面）
    try window("tidy-click-before", page: .menuBarTidy, defaults: usual, item: .menuBarTidyClick)
    try window("tidy-click-after", page: .menuBarTidy, defaults: tidyOn, item: .menuBarTidyClick)
    try window(
      "tidy-always", page: .menuBarTidy, defaults: tidyOn, item: .menuBarTidyAlwaysHidden)
    try window(
      "tidy-reset", page: .menuBarTidy, defaults: usual, item: .menuBarTidyReset, size: tall)
    try window(
      "tidy-narrow", page: .menuBarTidy, defaults: usual, item: .menuBarTidyRehide, size: narrow)

    // MARK: 访达右键
    let finderOff = try prefs([
      Prefs.finderMenuIcons: false, Prefs.finderCompressSkip: "node_modules, .git",
    ])
    for dark in [false, true] {
      try window("finder-rest", page: .finderMenu, defaults: usual, item: nil, dark: dark)
      try window(
        "finder-item", page: .finderMenu, defaults: usual, item: .finderItems,
        detail: FinderMenuItem.extract.rawValue, size: tall, dark: dark)
    }
    // 刚改了一项：菜单里显示图标，改之前（带图标）/ 改之后（不带）
    try window("finder-icons-before", page: .finderMenu, defaults: usual, item: .finderIcons)
    try window("finder-icons-after", page: .finderMenu, defaults: finderOff, item: .finderIcons)
    try window(
      "finder-skip", page: .finderMenu, defaults: finderOff, item: .finderCompressSkip, step: 1,
      size: tall)
    try window(
      "finder-folders", page: .finderMenu, defaults: usual, item: .finderFolders, size: tall)

    // MARK: 触控板手势
    let gestures = try prefs([
      Prefs.trackpadGestureBindings:
        "4.tap=action:clipboard\n3.doubleTap=app:com.apple.Safari;system:fullscreen\n5.hold=system:missionControl\ntopLeft.tap=action:screenshot",
      FingerGesture.Edge.left.effectKey: EdgeEffect.brightness.rawValue,
      FingerGesture.Edge.bottom.effectKey: EdgeEffect.switchApps.rawValue,
    ])
    for dark in [false, true] {
      try window("trackpad-rest", page: .trackpadGestures, defaults: usual, item: nil, dark: dark)
    }
    try window(
      "trackpad-four", page: .trackpadGestures, defaults: gestures, item: .trackpadFourFingers,
      detail: "g:4.tap", step: 1)
    try window(
      "trackpad-five", page: .trackpadGestures, defaults: gestures, item: .trackpadFiveFingers,
      detail: "g:5.hold", step: 2, size: tall)
    try window(
      "trackpad-edge", page: .trackpadGestures, defaults: gestures, item: .trackpadEdges,
      detail: "edge:bottom", step: 2, size: tall, dark: true)

    // MARK: App 快捷键、键位映射
    let shortcutsOff = try prefs([Prefs.appShortcutsHold: false])
    for dark in [false, true] {
      try window(
        "shortcuts-hold", page: .appShortcuts, defaults: usual, item: .appShortcutsHold, step: 2,
        dark: dark)
      try window(
        "remap-keyboard", page: .keyRemapping, defaults: usual, item: .keyRemappingKeyboard,
        dark: dark)
    }
    // 刚改了一项：按住一个键叫出来，改之前（开着，面板出来）/ 改之后（关着，那里一圈虚线）
    try window(
      "shortcuts-off", page: .appShortcuts, defaults: shortcutsOff, item: .appShortcutsHold)
    try window(
      "shortcuts-delay", page: .appShortcuts, defaults: usual, item: .appShortcutsDelay, step: 1)

    // MARK: 画廊：每一页每一行那张卡（过程类摆最后一步）；另一张摆过程的前几步和另几种设置
    func card(
      _ page: SettingsPage, _ item: SettingsItem?, detail: String? = nil, step: Int?,
      _ defaults: UserDefaults
    ) -> AnyView {
      let last = max(PaneContent.point(page, item, detail: detail).beats.count - 1, 0)
      return AnyView(
        SettingsPaneCard(page: page, item: item, detail: detail)
          .environment(\.paneStaged, step ?? last)
          .defaultAppStorage(defaults)
          .frame(width: SettingsPaneCard.picture.width, height: 300, alignment: .top))
    }
    func gallery(_ name: String, _ cards: [AnyView], dark: Bool) throws {
      let columns = 4
      let rows = (cards.count + columns - 1) / columns
      try snapshot(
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
        dark: dark, to: "\(out)/settings-pane-desk-\(name)\(dark ? "-dark" : "").png")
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
    let gestureRows: [(SettingsItem, String)] =
      TrackpadGesture.all.map {
        (
          $0.fingers.map {
            [3: .trackpadThreeFingers, 4: .trackpadFourFingers][$0] ?? .trackpadFiveFingers
          }
            ?? .trackpadCorners, TrackpadGesturesPane.detail($0)
        )
      }
      + FingerGesture.Edge.allCases.map { (.trackpadEdges, TrackpadGesturesPane.detail($0)) }
    for dark in [false, true] {
      try gallery(
        "dock-cards", items(.dockPreview).map { card(.dockPreview, $0, step: nil, usual) },
        dark: dark)
      try gallery(
        "launchpad-cards", items(.launchpad).map { card(.launchpad, $0, step: nil, usual) },
        dark: dark)
      try gallery(
        "small-cards",
        [.menuBarTidy, .appShortcuts, .keyRemapping].flatMap { page in
          items(page).map { card(page, $0, step: nil, usual) }
        }
          + [
            card(.menuBarTidy, .menuBarTidyApps, detail: "com.apple.Safari", step: nil, usual),
            card(
              .keyRemapping, .keyRemappingKeyboard,
              detail: KeyRemappingPane.detail(source: 0x7_0000_0039, target: 0xC_0000_006F),
              step: nil,
              usual),
          ], dark: dark)
      try gallery(
        "finder-cards",
        items(.finderMenu).map { card(.finderMenu, $0, step: nil, usual) }
          + [FinderMenuItem.translateText, .newFile, .transcribe, .erase, .openWith].map {
            card(.finderMenu, .finderItems, detail: $0.rawValue, step: nil, usual)
          }, dark: dark)
      try gallery(
        "trackpad-cards",
        items(.trackpadGestures).map { card(.trackpadGestures, $0, step: nil, gestures) }
          + gestureRows.map { card(.trackpadGestures, $0.0, detail: $0.1, step: nil, gestures) },
        dark: dark)
    }
    try gallery(
      "dock-steps",
      steps(.dockPreview, usual)
        + items(.dockPreview).map { card(.dockPreview, $0, step: nil, dockOff) },
      dark: false)
    try gallery(
      "launchpad-steps",
      steps(.launchpad, usual)
        + items(.launchpad).map { card(.launchpad, $0, step: nil, launchpadOn) },
      dark: false)
    try gallery(
      "small-steps",
      steps(.menuBarTidy, usual) + steps(.appShortcuts, usual) + steps(.finderMenu, finderOff)
        + [
          (SettingsItem.trackpadThreeFingers, "g:3.doubleTap"), (.trackpadFiveFingers, "g:5.hold"),
          (.trackpadCorners, "g:topLeft.tap"), (.trackpadEdges, "edge:left"),
        ].flatMap { item, detail in
          (0..<2).map { card(.trackpadGestures, item, detail: detail, step: $0, gestures) }
        }
        + items(.menuBarTidy).map { card(.menuBarTidy, $0, step: nil, tidyOn) }
        + [card(.appShortcuts, .appShortcutsHold, step: nil, shortcutsOff)]
        + items(.finderMenu).map { card(.finderMenu, $0, step: nil, finderOff) },
      dark: false)
  }
}

/// 截图自检：有标题栏的窗口摆在屏外（系统默认会把它挪回屏幕里）
private final class DeskPaneSnapshotWindow: NSWindow {
  override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect {
    frameRect
  }
}
