// 主界面（Shell/HomePanel.swift，2026-10-29 拍板）的纯函数：分节和菜单同一份、插件收成一节、开关不占格子、关着的功能有几个、
// 面板的高、选中怎么移动、按键对应什么。

import AppKit
import Carbon.HIToolbox
import Testing

@testable import KittyTools

struct HomeTests {
  private let all = Set(Feature.allCases)

  /// 全开：功能的节名和菜单同名同序（「打开主界面」不列它自己，「钉住剪贴板内容」也不列）；插件（便签、提醒、状态屏、
  /// 启动台、保持唤醒、刘海岛）按菜单的先后全收进最后一节「插件」；开关（暂停记录剪贴板、复制即译）不占格子；
  /// 快捷键是传进来的那份，没设的空着
  @Test func sectionsFollowTheMenu() {
    var state = LauncherItem.ActionState(statusPresets: StatusPreset.builtIn)
    state.features = all
    let sections = Home.sections(state: state, keys: [.screenshot: "⌥A"])
    #expect(sections.map(\.title) == ["剪贴板与启动器", "翻译", "截图与录制", "插件"])
    let tiles = sections.flatMap(\.tiles)
    #expect(!tiles.contains { $0.target == .action(.home) || $0.target == .action(.pinClipboard) })
    #expect(sections[0].tiles.map(\.target) == [.action(.clipboard), .action(.launcher)])
    #expect(sections[1].tiles.last?.target == .action(.screenshotTranslate))
    #expect(
      sections.last?.tiles.map(\.target) == [
        .action(.noteCapture), .action(.noteNew), .action(.noteAll), .action(.noteDeck),
        .action(.reminderNew),
        .action(.statusScreen), .action(.launchpad), .action(.keepAwake), .action(.appShortcuts),
        .action(.island),
      ])
    #expect(tiles.first { $0.target == .action(.screenshot) }?.key == "⌥A")
    #expect(tiles.first { $0.target == .action(.clipboard) }?.key == nil)
    // 开关不是格子（在右键菜单、启动器里）
    #expect(
      !tiles.contains {
        $0.target == .extra(.pauseClipboard) || $0.target == .extra(.copyToTranslate)
      })
    // 名字、符号、家族色和菜单 / 启动器同一份（主界面里用的符号都在）
    for tile in tiles {
      #expect(
        NSImage.symbol(tile.symbol) != nil,
        "\(tile.symbol)")
      if case .action(let action) = tile.target {
        #expect(tile.title == action.title && tile.color == action.color)
      }
    }
    #expect(
      NSImage.symbol(HotKeyAction.home.symbol) != nil)
  }

  /// 开关开着、有钉图、在录屏时：格子跟着现在的样子（开关开着也不出现）
  @Test func sectionsFollowState() {
    var state = LauncherItem.ActionState(
      recordingPaused: true, copyToTranslate: true, pinsHidden: true, recording: .screenRecord)
    state.features = all
    let tiles = Home.sections(state: state, keys: [:]).flatMap(\.tiles)
    #expect(
      !tiles.contains {
        $0.target == .extra(.pauseClipboard) || $0.target == .extra(.copyToTranslate)
      })
    #expect(tiles.first { $0.target == .action(.screenRecord) }?.title == "停止录屏")
    // 钉图两项（动作）接在截图那一节末尾
    let shot = Home.sections(state: state, keys: [:])[2].tiles
    #expect(shot.suffix(2).map(\.target) == [.extra(.pinsToggle), .extra(.pinsClose)])
    #expect(shot.suffix(2).first?.title == "显示全部钉图")
    // 设置、关于、检查更新、退出不是格子（底栏 / 右键菜单里）
    #expect(!tiles.contains { $0.target == .extra(.settings) || $0.target == .extra(.quit) })
  }

  /// 关掉功能：它的格子不在；两个功能合一节的只剩一个时节名换成它的；功能只剩一格的节不画标题（顺序不变）；
  /// 插件只添加了一个也是带标题的「插件」一节，一个都没添加就没有这一节
  @Test func sectionsFollowFeatures() {
    var state = LauncherItem.ActionState()
    state.features = all.subtracting([.clipboard, .notes])
    let sections = Home.sections(state: state, keys: [:])
    // 只剩「启动器」一格：不画标题，排在原来的位置
    #expect(
      sections.first?.title == nil && sections.first?.tiles.map(\.target) == [.action(.launcher)])
    #expect(sections.last?.title == Home.pluginsTitle)
    #expect(!sections.flatMap(\.tiles).contains { $0.target == .action(.noteCapture) })

    state.features = all.subtracting([.screenshot])
    #expect(Home.sections(state: state, keys: [:]).contains { $0.title == "录制" })

    // 新装默认（五个功能，产品体检 A5 并进录制）：三节，没有「插件」；再添加一个提醒：最后多一节「插件」，里面一格
    state.features = Feature.core
    #expect(
      Home.sections(state: state, keys: [:]).map(\.title) == ["剪贴板与启动器", "翻译", "截图与录制"])
    #expect(Home.offCount(enabled: Feature.core, available: all) == 0)
    state.features = Feature.core.union([.reminders])
    let one = Home.sections(state: state, keys: [:])
    #expect(
      one.count == 4 && one[3].title == Home.pluginsTitle
        && one[3].tiles.map(\.target) == [.action(.reminderNew)])

    // 只剩刘海岛插件时只有它那一格；全关了一格都没有（打开刘海岛 2026-11-13 起归刘海岛插件）
    state.features = [.island]
    let island = Home.sections(state: state, keys: [:])
    #expect(
      island.count == 1 && island[0].title == Home.pluginsTitle
        && island[0].tiles.map(\.target) == [.action(.island)])
    state.features = []
    #expect(Home.sections(state: state, keys: [:]).isEmpty)
  }

  /// 关着的功能有几个：只算这台系统上有、而且有入口的（程序坞预览、访达右键没有全局动作，关着不算；macOS 15 没有启动台，不算）
  @Test func offCount() {
    #expect(Home.offCount(enabled: all, available: all) == 0)
    #expect(
      Home.offCount(enabled: all.subtracting([.dockPreview, .finderMenu]), available: all) == 0)
    #expect(Home.offCount(enabled: all.subtracting([.translate, .record]), available: all) == 2)
    // 没添加的插件不算「关着的功能」（2026-11-12 拍板 A1；2026-11-13 起便签这些也是插件）
    #expect(Home.offCount(enabled: all.subtracting([.keepAwake, .notes]), available: all) == 0)
    let noLaunchpad = all.subtracting([.launchpad])
    #expect(Home.offCount(enabled: noLaunchpad, available: noLaunchpad) == 0)
  }

  /// 每节自己折行；面板的高按节、行、关着的功能那一行、底栏算；宽放得下 5 格
  @Test func layout() {
    var state = LauncherItem.ActionState()
    state.features = all
    let sections = Home.sections(state: state, keys: [:])
    // 2 / 4 / 8 / 9（截图与录制 8 格折成 5 + 3，第五轮体检 N2 加了延时截图；插件 9 格折成 5 + 4：便签三格、新建提醒、
    // 状态屏、启动台、保持唤醒、显示 App 快捷键、刘海岛）
    #expect(Home.rows(sections).map(\.count) == [2, 4, 5, 3, 5, 5])
    #expect(Home.rows(sections).flatMap { $0 } == Array(0..<24))
    let rows: CGFloat = 6
    let expected =
      Home.top + Home.bottom + 4 * Home.titleHeight + rows * Home.tile.height
      + (rows - 4) * Home.gap + Home.barHeight
    #expect(Home.height(sections, offCount: 0) == expected)
    #expect(Home.height(sections, offCount: 2) == expected + Home.noteHeight)
    // 安全输入挡着快捷键那一行（issue #27）：和关着的功能那一行各占一行
    #expect(Home.height(sections, offCount: 0, secureInput: true) == expected + Home.noteHeight)
    #expect(Home.height(sections, offCount: 2, secureInput: true) == expected + 2 * Home.noteHeight)
    #expect(Home.width == 2 * Home.inset + 5 * Home.tile.width + 4 * Home.gap)
  }

  /// 名字一行放不下（英文）：整块面板的格子都高一行、面板跟着高；中文都是一行，高度不变（多语言第 1 批）
  @Test func longNamesWrapToTwoLines() {
    var state = LauncherItem.ActionState()
    state.features = all
    #expect(Home.tileHeight(Home.sections(state: state, keys: [:])) == Home.tile.height)
    let long = Home.Tile(
      target: .action(.translateReplace), title: "Translate and Replace Selection",
      symbol: "kitty.translate.replace", color: HotKeyAction.translateReplace.color, key: nil)
    let short = Home.Tile(
      target: .action(.launcher), title: "Launcher", symbol: "kitty.launcher",
      color: HotKeyAction.launcher.color, key: nil)
    #expect(Home.fitsOneLine(short) && !Home.fitsOneLine(long))
    let wide = [Home.Section(title: nil, tiles: [short, long])]
    #expect(Home.tileHeight(wide) == Home.tile.height + Home.secondLine)
    #expect(
      Home.height(wide, offCount: 0)
        == Home.top + Home.bottom + Home.tile.height + Home.secondLine + Home.barHeight)
  }

  /// 菜单栏菜单「只有一项、节标题和它同名的不画节标题」按目录的 key 比（不比显示的字）：启动台那一节、只剩启动器的那一节
  @Test func sectionKeysMatchTheirOnlyAction() {
    let launchpad = HotKeyAction.visibleSections(enabled: [.launchpad]).first
    #expect(launchpad?.key == HotKeyAction.launchpad.titleResource.key)
    let launcher = HotKeyAction.visibleSections(enabled: [.launcher]).first
    #expect(launcher?.actions == [.launcher])
    #expect(launcher?.key == HotKeyAction.launcher.titleResource.key)
    // 动作「截图」和页名「截图」是两个 key（英文不同）
    #expect(HotKeyAction.screenshot.titleResource.key != SettingsPage.screenshot.titleResource.key)
    #expect(HotKeyAction.screenshot.title == SettingsPage.screenshot.title)
  }

  /// 点菜单栏图标打开的挂在图标下面：右边对着图标的右边、顶边在菜单栏下面 6 pt；靠屏幕左边的图标往里挪
  @Test func placedBelowTheIcon() {
    let visible = NSRect(x: 0, y: 0, width: 1470, height: 918)
    let size = NSSize(width: Home.width, height: 600)
    let icon = NSRect(x: 1143, y: 918, width: 29, height: 38)
    let frame = OverlayPanel.frame(below: icon, size: size, in: visible)
    #expect(frame.maxX == icon.maxX && frame.maxY == visible.maxY - 6 && frame.size == size)
    let left = OverlayPanel.frame(
      below: NSRect(x: 40, y: 918, width: 29, height: 38), size: size, in: visible)
    #expect(left.minX == 8)
    let right = OverlayPanel.frame(
      below: NSRect(x: 1450, y: 918, width: 29, height: 38), size: size, in: visible)
    #expect(right.maxX == visible.maxX - 8)
  }

  /// 屏幕上方（E14）：高 606 的主界面在 665 高的可见区里底边原来掉出去 74 pt——整体往上挪到底边贴底；760、900 高的照旧
  /// 顶边在 20% 处；比可见区还高时顶边贴顶
  @Test func placedAtTopStaysOnScreen() {
    let size = NSSize(width: 520, height: 606)
    func bottom(_ height: CGFloat) -> CGFloat {
      OverlayPanel.frame(atTopOf: NSRect(x: 0, y: 0, width: 1470, height: height), size: size).minY
    }
    #expect(bottom(665) == 0)
    #expect(bottom(760) == 2)
    #expect(bottom(900) == 114)
    for height: CGFloat in [665, 760, 900] {
      let visible = NSRect(x: 0, y: 25, width: 1470, height: height)
      let frame = OverlayPanel.frame(atTopOf: visible, size: size)
      #expect(frame.size == size && frame.midX == visible.midX)
      #expect(frame.minY >= visible.minY && frame.maxY <= visible.maxY, "\(height)")
    }
    let tall = OverlayPanel.frame(
      atTopOf: NSRect(x: 0, y: 0, width: 1470, height: 500), size: size)
    #expect(tall.maxY == 500)
  }

  /// ←→ 按顺序走、到头回绕；↑↓ 换行、列不变，短的那行落在最后一格，第一行 / 最后一行不动；还没选中时是第一格
  @Test func movement() {
    let rows = [[0, 1, 2], [3, 4, 5, 6, 7], [8, 9]]
    #expect(Home.moved(nil, .down, rows: rows) == 0)
    #expect(Home.moved(0, .left, rows: rows) == 9)
    #expect(Home.moved(9, .right, rows: rows) == 0)
    #expect(Home.moved(2, .down, rows: rows) == 5)
    #expect(Home.moved(7, .up, rows: rows) == 2)
    #expect(Home.moved(6, .down, rows: rows) == 9)
    #expect(Home.moved(1, .up, rows: rows) == 1)
    #expect(Home.moved(8, .down, rows: rows) == 8)
    #expect(Home.moved(nil, .right, rows: []) == nil)
  }

  /// 按键：方向键、Tab 选，↩ / 空格执行，Esc 收起；带 ⌘⌃⌥ 的不管；⌘, 设置、⌘Q 退出（大写锁定不碍事）
  @Test func keys() {
    #expect(Home.key(code: kVK_DownArrow, modifiers: []) == .move(.down))
    #expect(Home.key(code: kVK_Tab, modifiers: .shift) == .move(.left))
    #expect(Home.key(code: kVK_Space, modifiers: []) == .run)
    #expect(Home.key(code: kVK_Return, modifiers: []) == .run)
    #expect(Home.key(code: kVK_Escape, modifiers: []) == .cancel)
    #expect(Home.key(code: kVK_Return, modifiers: .command) == nil)
    #expect(Home.key(code: kVK_ANSI_A, modifiers: []) == nil)
    #expect(Home.command(code: kVK_ANSI_Comma, modifiers: .command) == .settings)
    #expect(Home.command(code: kVK_ANSI_Q, modifiers: [.command, .capsLock]) == .quit)
    #expect(Home.command(code: kVK_ANSI_Q, modifiers: [.command, .shift]) == nil)
    #expect(Home.command(code: kVK_ANSI_W, modifiers: .command) == nil)
  }

  /// 模型：点了格子先收面板再做；没选中时 ↩ 什么都不做；刷新时选中留着、超出了落到最后一格
  @Test func modelRunsTiles() {
    var state = LauncherItem.ActionState()
    state.features = all
    let model = HomeModel()
    model.update(Home.sections(state: state, keys: [:]), offCount: 0, appearing: true)
    var hidden = 0
    var done: [Home.Tile.Target] = []
    model.hidePanel = { hidden += 1 }
    model.perform = { done.append($0) }
    model.handle(.run)
    #expect(done.isEmpty)
    model.activate(0)
    #expect(done.last == .action(.clipboard) && hidden == 1)
    model.handle(.move(.left))
    #expect(model.selection == 0)
    model.handle(.move(.left))
    #expect(model.selection == model.tiles.count - 1)
    state.features = [.island]
    model.update(Home.sections(state: state, keys: [:]), offCount: 0, appearing: false)
    #expect(model.selection == 0)
    model.update(Home.sections(state: state, keys: [:]), offCount: 0, appearing: true)
    #expect(model.selection == nil)
    model.run(.quit)
    #expect(done.last == .extra(.quit) && hidden == 2)
  }
}
