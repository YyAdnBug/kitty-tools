// 主界面（Shell/HomePanel.swift，2026-10-29 拍板）的纯函数：分节和菜单同一份、插件收成一节、开关不占格子、关着的功能有几个、
// 面板的高、选中怎么移动、按键对应什么。

import AppKit
import Carbon.HIToolbox
import Foundation
import Testing

@testable import KittyTools

struct HomeTests {
  private let all = Set(Feature.allCases)

  /// 全开：功能的节名和菜单同名同序（「打开主界面」不列它自己，「钉住剪贴板里的图或文字」也不列）；插件（便签、提醒、状态屏、
  /// 启动台、保持唤醒、刘海岛）按菜单的先后全收进最后一节「插件」；开关（暂停记录剪贴板、复制即译）不占格子；
  /// 快捷键是传进来的那份，没设的空着
  @Test func sectionsFollowTheMenu() {
    var state = LauncherItem.ActionState(statusPresets: StatusPreset.builtIn)
    state.features = all
    let sections = Home.sections(state: state, keys: [.screenshot: "⌥A"])
    #expect(sections.map(\.title) == ["剪贴板与启动器", "翻译", "截图与录制", "插件"])
    let tiles = sections.flatMap(\.tiles)
    #expect(!tiles.contains { $0.target == .action(.home) || $0.target == .action(.pinClipboard) })
    #expect(
      sections[0].tiles.map(\.target) == [
        .action(.clipboard), .action(.snippets), .action(.launcher),
      ])
    #expect(sections[1].tiles.last?.target == .action(.screenshotTranslate))
    #expect(
      sections.last?.tiles.map(\.target) == [
        .action(.noteCapture), .action(.noteNew), .action(.noteAll), .action(.noteDeck),
        .action(.reminderNew),
        .action(.statusScreen), .action(.launchpad), .action(.keepAwake), .action(.appShortcuts),
        .action(.menuBarTidy), .action(.island),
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
    #expect(shot.suffix(2).map(\.target) == [.action(.pinsToggle), .action(.pinsClose)])
    #expect(shot.suffix(2).first?.title == "显示全部钉图")
    // 有钉图时才出现：右键没有「从主界面隐藏」
    #expect(shot.suffix(2).allSatisfy { !$0.canHide } && shot[0].canHide)
    state.pinsHidden = nil
    let without = Home.sections(state: state, keys: [:])[2].tiles.map(\.id)
    #expect(without == shot.dropLast(2).map(\.id))
    // 设置、关于、检查更新、退出不是格子（底栏 / 右键菜单里）
    #expect(!tiles.contains { $0.target == .extra(.settings) || $0.target == .extra(.quit) })
  }

  /// 关掉功能：它的格子不在；两个功能合一节的只剩一个时节名换成它的；功能只剩一格的节不画标题（顺序不变）；
  /// 插件只添加了一个也是带标题的「插件」一节，一个都没添加就没有这一节
  @Test func sectionsFollowFeatures() {
    var state = LauncherItem.ActionState()
    state.features = all.subtracting([.clipboard, .snippets, .notes])
    let sections = Home.sections(state: state, keys: [:])
    // 只剩「启动器」一格：不画标题，排在原来的位置
    #expect(
      sections.first?.title == nil && sections.first?.tiles.map(\.target) == [.action(.launcher)])
    #expect(sections.last?.title == Home.pluginsTitle)
    #expect(!sections.flatMap(\.tiles).contains { $0.target == .action(.noteCapture) })
    // 剪贴板关、片段开（2026-12-05）：那一节剩两格，节名是两个的名字连起来；片段 2026-12-21 起是插件，这一节照旧算功能的
    // （看这一节原本打头的剪贴板，不看剩下的第一项，HotKeyAction.sectionLead），不挪进「插件」
    state.features = all.subtracting([.clipboard])
    let snippets = Home.sections(state: state, keys: [:])
    #expect(snippets.first?.title == "片段与启动器")
    #expect(snippets.first?.tiles.map(\.target) == [.action(.snippets), .action(.launcher)])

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
    // 3 / 4 / 8 / 11（2026-12-05 剪贴板那一节加了片段；截图与录制 8 格折成 5 + 3，第五轮体检 N2 加了延时截图；插件 11 格折成
    // 5 + 5 + 1：便签四格、新建提醒、状态屏、启动台、保持唤醒、显示 App 快捷键、显示收起的图标（2026-12-09）、刘海岛）
    #expect(Home.rows(sections).map(\.count) == [3, 4, 5, 3, 5, 5, 1])
    #expect(Home.rows(sections).flatMap { $0 } == Array(0..<26))
    // 没传快捷键：每一行都不留快捷键那行小字（产品体检 V4）
    let rows: CGFloat = 7
    let expected =
      Home.top + Home.bottom + 4 * Home.titleHeight + rows * (Home.tile.height - Home.keyLine)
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
        == Home.top + Home.bottom + Home.tile.height + Home.secondLine - Home.keyLine
        + Home.barHeight)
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

  // MARK: 自己挑、自己排（issue #60）

  private var allOn: LauncherItem.ActionState {
    var state = LauncherItem.ActionState()
    state.features = all
    return state
  }

  private func ids(_ section: Home.Section) -> [String] { section.tiles.map(\.id) }

  /// 偏好按不可信的读：去空白和空行、去重；写回去时藏掉的排好序、先后里这一版不认识的接在后面
  @Test func layoutParsesStoredText() {
    let layout = Home.Layout(
      order: " screenshot\n\nclipboard\nscreenshot\nfuture.action\n", hidden: "b\na\n\na",
      grouped: false)
    #expect(layout.order == ["screenshot", "clipboard", "future.action"])
    #expect(layout.hidden == ["a", "b"])
    #expect(!layout.grouped)
    #expect(Home.Layout.text(hidden: ["b", "a"]) == "a\nb")
    #expect(
      Home.Layout.text(order: ["clipboard", "screenshot"], keeping: layout.order)
        == "clipboard\nscreenshot\nfuture.action")
    #expect(layout.hiding("c", true) == ["a", "b", "c"] && layout.hiding("a", false) == ["b"])
    #expect(
      Home.Layout.ids(
        String(repeating: "x\n", count: 10) + (0..<1000).map(String.init).joined(separator: "\n")
      ).count == Home.Layout.maxIDs)
    #expect(Home.Layout() == Home.Layout(order: "", hidden: "", grouped: true))
  }

  /// 藏掉的不出现；挪过的排在那一节前面、按挪过的先后，没挪过的跟在后面照原来的先后；不认识的编号不碍事
  @Test func hiddenAndOrdered() {
    let layout = Home.Layout(
      order: ["recognizeText", "future.action", "screenshot"], hidden: ["screenshotLastRegion"])
    let sections = Home.sections(state: allOn, keys: [:], layout: layout)
    let shot = sections[2]
    #expect(shot.title == "截图与录制")
    #expect(Array(ids(shot).prefix(3)) == ["recognizeText", "screenshot", "delayedScreenshot"])
    #expect(!sections.flatMap(\.tiles).contains { $0.id == "screenshotLastRegion" })
    // 节和节之间不挪：分组时剪贴板那一节还是第一节
    #expect(ids(sections[0]) == ["clipboard", "snippets", "launcher"])
  }

  /// 挪过以后才有的新功能（先后里没有它）落在它那一节最后
  @Test func newTilesFallToTheEndOfTheirSection() {
    let order = ["launcher", "clipboard"]
    let sections = Home.sections(state: allOn, keys: [:], layout: Home.Layout(order: order))
    // 片段（2026-12-05）就是这种：先后里没有它，落在那一节最后
    #expect(ids(sections[0]) == ["launcher", "clipboard", "snippets"])
    var state = allOn
    state.features = all.subtracting([.launcher, .snippets])
    // 藏掉 / 关掉一格后那一节只剩一格：不画标题、和前后同样一格的并成一行（同原来的规矩）
    let alone = Home.sections(state: state, keys: [:], layout: Home.Layout(order: order))
    #expect(alone[0].title == nil && ids(alone[0]) == ["clipboard"])
    let hidden = Home.sections(
      state: allOn, keys: [:], layout: Home.Layout(hidden: ["launcher", "snippets"]))
    #expect(hidden[0].title == nil && ids(hidden[0]) == ["clipboard"])
  }

  /// 不分组：一整片、没有节标题，整片照挪过的先后（插件也能排到最前面）
  @Test func ungrouped() throws {
    let layout = Home.Layout(order: ["island", "clipboard"], grouped: false)
    let sections = Home.sections(state: allOn, keys: [:], layout: layout)
    #expect(sections.count == 1 && sections[0].title == nil)
    // 没挪过的跟在它那一节挪过的最后一格后面：别的插件跟着刘海岛、启动器跟着剪贴板；一格都没挪过的节（翻译）排在最后
    let flat = ids(sections[0])
    #expect(flat.first == "island" && flat[1] == "noteCapture")
    let clipboard = try #require(flat.firstIndex(of: "clipboard"))
    #expect(flat[clipboard + 1] == "snippets" && flat[clipboard + 2] == "launcher")
    #expect(try #require(flat.firstIndex(of: "selectionTranslate")) > clipboard)
    #expect(
      sections[0].tiles.count == Home.sections(state: allOn, keys: [:]).flatMap(\.tiles).count)
    // 全藏光了：没有节
    let everything = Set(sections[0].tiles.map(\.id))
    #expect(Home.sections(state: allOn, keys: [:], layout: Home.Layout(hidden: everything)).isEmpty)
  }

  /// 一行里有一格带快捷键就留那行小字，一格都没有就矮一截（V4）；全藏光了时中间那一块
  @Test func rowsWithoutKeysAreShorter() {
    let sections = Home.sections(state: allOn, keys: [.screenshot: "⌥A"])
    let base = Home.tileHeight(sections)
    let shot = Home.chunks(sections[2].tiles)
    #expect(Home.rowHeight(shot[0], base: base) == base)
    #expect(Home.rowHeight(shot[1], base: base) == base - Home.keyLine)
    let none = Home.height([], offCount: 0)
    #expect(Home.height([], offCount: 0, emptied: true) == none + Home.emptyHeight)
  }

  /// 设置里列的格子：关着的功能、没添加的插件也列（设置里灰着），不列 unlisted；插件收在最后一节
  @Test func catalogListsEverythingAvailable() {
    let groups = Home.catalog(available: all)
    #expect(groups.map(\.title) == ["剪贴板与启动器", "翻译", "截图与录制", "插件"])
    #expect(groups.last?.isPlugins == true)
    let tiles = groups.flatMap(\.tiles)
    #expect(
      !tiles.contains {
        $0.id == HotKeyAction.home.rawValue || $0.id == HotKeyAction.pinClipboard.rawValue
      })
    // 暂停 / 继续录制只在录着时出现，这里也列（能先藏掉）；钉图那两项不列
    #expect(tiles.contains { $0.id == HotKeyAction.recordPause.rawValue })
    #expect(!tiles.contains { !$0.canHide })
    #expect(!tiles.contains { $0.id == HotKeyAction.pinsClose.rawValue })
    // 不分组时整片一起排
    let flat = Home.ordered(groups, order: ["island"], grouped: false)
    #expect(flat.count == 1 && flat[0].tiles.first?.id == "island")
  }

  /// 分组时在一节里挪：只换这一节的几格在整片先后里的位置，别的格子（不分组时排到最前的刘海岛）不动
  @Test func groupedMoveKeepsTheFlatOrder() {
    let flat = ["island", "clipboard", "launcher", "selectionTranslate", "inputTranslate"]
    #expect(
      Home.merged(flat, section: ["inputTranslate", "selectionTranslate"])
        == ["island", "clipboard", "launcher", "inputTranslate", "selectionTranslate"])
    #expect(Home.merged(flat, section: []) == flat)
  }

  /// 不分组、挪过先后之后：钉图那两项（不在设置的列表里、没有位置）跟在截图那一节挪过的最后一格后面，不掉到插件后面
  @Test func pinsStayWithScreenshotWhenUngrouped() {
    var state = allOn
    state.pinsHidden = false
    let order = Home.ordered(Home.catalog(available: all), order: [], grouped: false)[0].tiles
      .map(\.id)
    let flat = Home.sections(
      state: state, keys: [:], layout: Home.Layout(order: order, grouped: false))[
        0
      ].tiles.map(\.id)
    let pins = flat.firstIndex(of: HotKeyAction.pinsToggle.rawValue)
    let clothesline = flat.firstIndex(of: HotKeyAction.clothesline.rawValue)
    #expect(pins != nil && clothesline != nil && pins! == clothesline! + 1)
  }

  /// 放进来的启动器命令（第 3 批）：单独一节「命令」，在功能之后、插件之前；只放了一条也带标题；不分组时照排的先后混在一起
  @Test func commandsSection() {
    let port = Home.Tile(
      target: .command("builtin:port"), title: "查看端口占用", symbol: "network",
      color: Style.Family.command, key: nil)
    let sections = Home.sections(state: allOn, keys: [:], commands: [port])
    #expect(sections.map(\.title) == ["剪贴板与启动器", "翻译", "截图与录制", "命令", "插件"])
    #expect(ids(sections[3]) == ["builtin:port"])
    var state = allOn
    state.features = Feature.core
    #expect(Home.sections(state: state, keys: [:], commands: [port]).last?.title == "命令")
    let flat = Home.sections(
      state: allOn, keys: [:], layout: Home.Layout(order: ["builtin:port"], grouped: false),
      commands: [port])
    #expect(flat[0].tiles.first?.id == "builtin:port")
    #expect(
      Home.catalog(available: all, commands: [port]).map(\.isCommands) == [
        false, false, false, true, false,
      ])
  }

  /// 放上接在最后、拿掉删掉那一行、不重复；读的时候不信偏好
  @Test func pinnedCommands() throws {
    let suite = TestDefaults.name("kitty-home")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    Home.setPinned("builtin:port", true, defaults)
    Home.setPinned("system:lock", true, defaults)
    Home.setPinned("builtin:port", true, defaults)
    #expect(Home.pinnedCommands(defaults) == ["system:lock", "builtin:port"])
    Home.setPinned("system:lock", false, defaults)
    #expect(Home.pinnedCommands(defaults) == ["builtin:port"])
    defaults.set("a\n\n a \nb", forKey: Prefs.homeCommands)
    #expect(Home.pinnedCommands(defaults) == ["a", "b"])
  }
}
