// 主界面（Shell/HomePanel.swift，2026-10-29 拍板）的纯函数：常用在最前面、其余按颜色那几组分开、开关不列、关着的功能有几个、
// 面板的高和折行、选中怎么移动、按键对应什么；常用的读法和放进 / 移出（界面做减法 B1）。

import AppKit
import Carbon.HIToolbox
import Foundation
import Testing

@testable import KittyTools

struct HomeTests {
  private let all = Set(Feature.allCases)

  private let familyNames = ["文字与搜索", "截图与录制", "记录与提醒", "桌面", "键盘与鼠标", "睡眠与屏幕"]

  /// 全开：最前面是常用一排，其余按颜色那几组分开、组里照快捷键页的先后（「打开主界面」不列它自己，「钉住剪贴板内容」也不列）；
  /// 每个动作只出现一次；开关（暂停记录剪贴板、复制即译）不列；快捷键是传进来的那份，没设的空着
  @Test func sectionsGroupLikeTheColors() {
    var state = LauncherItem.ActionState(statusPresets: StatusPreset.builtIn)
    state.features = all
    let sections = Home.sections(state: state, keys: [.screenshot: "⌥A"])
    #expect(sections.map(\.title) == [""] + familyNames)
    #expect(sections.map(\.isFavorites) == [true] + familyNames.map { _ in false })
    let tiles = sections.flatMap(\.tiles)
    #expect(Set(tiles.map(\.id)).count == tiles.count)
    #expect(!tiles.contains { $0.target == .action(.home) || $0.target == .action(.pinClipboard) })
    #expect(sections[0].tiles.map(\.target) == Home.defaultFavorites.map { .action($0) })
    #expect(
      ids(sections[1]) == ["inputTranslate", "translateReplace", "screenshotTranslate"])
    // 片段的颜色是「记录与提醒」那组的，就在那一组里
    #expect(
      ids(sections[3]) == ["snippets", "noteNew", "noteAll", "noteDeck", "reminderNew"])
    #expect(ids(sections[4]) == ["launchpad", "menuBarTidy", "island"])
    #expect(ids(sections[5]) == ["appShortcuts"])
    #expect(ids(sections[6]) == ["statusScreen", "keepAwake"])
    #expect(tiles.first { $0.target == .action(.screenshot) }?.key == "⌥A")
    #expect(tiles.first { $0.target == .action(.clipboard) }?.key == nil)
    #expect(
      !tiles.contains {
        $0.target == .extra(.pauseClipboard) || $0.target == .extra(.copyToTranslate)
      })
    // 一组一个颜色：前面那个小方块取第一项的，和组里每一项都一样
    for section in sections.dropFirst() {
      #expect(Set(section.tiles.map(\.color)).count == 1, "\(section.title)")
    }
    // 名字、符号、家族色和菜单 / 启动器同一份（主界面里用的符号都在）
    for tile in tiles {
      #expect(NSImage.symbol(tile.symbol) != nil, "\(tile.symbol)")
      if case .action(let action) = tile.target {
        #expect(tile.title == action.title && tile.color == action.color)
      }
    }
    #expect(NSImage.symbol(HotKeyAction.home.symbol) != nil)
  }

  /// 开关开着、有钉图、在录屏时：跟着现在的样子（开关开着也不出现）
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
    // 钉图两项（动作）接在截图那一组末尾
    let shot = Home.sections(state: state, keys: [:])[2].tiles
    #expect(shot.suffix(2).map(\.target) == [.extra(.pinsToggle), .extra(.pinsClose)])
    #expect(shot.suffix(2).first?.title == "显示全部钉图")
    // 设置、关于、检查更新、退出不列（底栏 / 右键菜单里）
    #expect(!tiles.contains { $0.target == .extra(.settings) || $0.target == .extra(.quit) })
  }

  /// 关掉功能：常用里它那一格不在、别的补齐铺开，它那一组没了就整组不画；新装默认只有常用四格和两组
  @Test func sectionsFollowFeatures() {
    var state = LauncherItem.ActionState()
    state.features = all.subtracting([.clipboard, .notes])
    let sections = Home.sections(state: state, keys: [:])
    #expect(ids(sections[0]) == ["launcher", "screenshot", "selectionTranslate"])
    #expect(!sections.flatMap(\.tiles).contains { $0.target == .action(.noteAll) })

    state.features = Feature.core
    let core = Home.sections(state: state, keys: [:])
    #expect(core.map(\.title) == ["", "文字与搜索", "截图与录制"])
    #expect(ids(core[0]) == ["clipboard", "launcher", "screenshot", "selectionTranslate"])
    #expect(Home.offCount(enabled: Feature.core, available: all) == 0)
    state.features = Feature.core.union([.reminders])
    #expect(Home.sections(state: state, keys: [:]).last.map(ids) == ["reminderNew"])

    // 只剩刘海岛插件时只有它那一组（没有常用）；全关了一个都没有
    state.features = [.island]
    let island = Home.sections(state: state, keys: [:])
    #expect(island.count == 1 && island[0].title == "桌面" && !island[0].isFavorites)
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

  /// 常用一行、每组自己折行，编号连着；折出来的每一行都放得下，面板的高照行数算
  @Test func layout() {
    var state = LauncherItem.ActionState()
    state.features = all
    let sections = Home.sections(state: state, keys: [:])
    let (rows, centers) = Home.rows(sections)
    let count = sections.flatMap(\.tiles).count
    #expect(rows.flatMap { $0 } == Array(0..<count) && centers.count == count)
    #expect(rows[0] == [0, 1, 2, 3, 4])
    // 中文每组都是一行
    #expect(rows.count == sections.count)
    let expected =
      Home.top + Home.bottom + Home.tile.height - Home.keyLine + Home.favoritesGap
      + 6 * Home.itemHeight + 5 * Home.groupGap + Home.barHeight
    #expect(Home.height(sections, offCount: 0) == expected)
    #expect(Home.height(sections, offCount: 2) == expected + Home.noteHeight)
    // 安全输入挡着快捷键那一行（issue #27）：和关着的功能那一行各占一行
    #expect(Home.height(sections, offCount: 0, secureInput: true) == expected + Home.noteHeight)
    #expect(Home.height(sections, offCount: 2, secureInput: true) == expected + 2 * Home.noteHeight)
    #expect(Home.width == 2 * Home.inset + 5 * Home.tile.width + 4 * Home.gap)

    // 放不下就换行；一项比一整行还宽时收到一整行
    let line = Home.contentWidth - Home.markerWidth
    let many = Home.Section(title: "x", tiles: (0..<30).map { tile("第 \($0) 个") })
    let wrapped = Home.wrapped(many)
    #expect(wrapped.count > 1 && wrapped.flatMap { Array($0) } == Array(0..<30))
    for range in wrapped {
      #expect(many.tiles[range].reduce(0) { $0 + Home.itemWidth($1, in: line) } <= line)
    }
    #expect(Home.itemWidth(tile(String(repeating: "很长", count: 60)), in: line) == line)
    #expect(Home.wrapped(Home.Section(title: "", tiles: [])).isEmpty)
  }

  private func tile(_ title: String, isNew: Bool = false) -> Home.Tile {
    Home.Tile(
      target: .command(title), title: title, symbol: "network", color: Style.Family.text, key: nil,
      isNew: isNew)
  }

  /// 常用里有一个的名字一行放不下（英文）：整排高一行；中文都是一行（多语言第 1 批）。一个快捷键都没有时矮一行小字
  @Test func longNamesWrapToTwoLines() {
    var state = LauncherItem.ActionState()
    state.features = all
    let usual = Home.sections(state: state, keys: [.clipboard: "⌥C"])[0].tiles
    #expect(Home.favoritesHeight(usual) == Home.tile.height)
    let long = Home.Tile(
      target: .action(.translateReplace), title: "Translate and Replace Selection",
      symbol: "kitty.translate.replace", color: HotKeyAction.translateReplace.color, key: nil)
    let short = Home.Tile(
      target: .action(.launcher), title: "Launcher", symbol: "kitty.launcher",
      color: HotKeyAction.launcher.color, key: nil)
    #expect(Home.fitsOneLine(short) && !Home.fitsOneLine(long))
    #expect(
      Home.favoritesHeight([short, long]) == Home.tile.height + Home.secondLine - Home.keyLine)
    #expect(
      Home.itemWidth(tile("a", isNew: true), in: 400)
        == Home.itemWidth(tile("a"), in: 400) + Home.dotWidth)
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
    // 给了横向中点：落在离得最近的那个上（主界面：上面一排大格子、下面几行宽窄不一的小字）
    let centers: [CGFloat] = [47, 234, 421, 30, 70, 120, 200, 260, 40, 300]
    #expect(Home.moved(2, .down, rows: rows, centers: centers) == 7)
    #expect(Home.moved(0, .down, rows: rows, centers: centers) == 3)
    #expect(Home.moved(7, .down, rows: rows, centers: centers) == 9)
    #expect(Home.moved(9, .up, rows: rows, centers: centers) == 7)
    #expect(Home.moved(1, .up, rows: rows, centers: centers) == 1)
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
      favorites: "", order: " screenshot\n\nclipboard\nscreenshot\nfuture.action\n",
      hidden: "b\na\n\na", grouped: false)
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
    #expect(
      Home.Layout()
        == Home.Layout(
          favorites: Home.Layout.text(favorites: Home.defaultFavorites), order: "", hidden: "",
          grouped: true))
  }

  /// 藏掉的不出现（常用里的也是）；挪过的排在那一组前面、按挪过的先后，没挪过的跟在后面照原来的先后；不认识的编号不碍事
  @Test func hiddenAndOrdered() {
    let layout = Home.Layout(
      order: ["recognizeText", "future.action", "shotHistory"],
      hidden: ["screenshotLastRegion", "launcher"])
    let sections = Home.sections(state: allOn, keys: [:], layout: layout)
    #expect(sections[2].title == "截图与录制")
    #expect(
      Array(ids(sections[2]).prefix(3)) == ["recognizeText", "shotHistory", "delayedScreenshot"])
    #expect(!sections.flatMap(\.tiles).contains { $0.id == "screenshotLastRegion" })
    #expect(
      ids(sections[0]) == ["clipboard", "screenshot", "selectionTranslate", "noteCapture"])
    #expect(!sections.flatMap(\.tiles).contains { $0.id == "launcher" })
    // 设置里的列表：藏掉的照样列着（在自己那一组里，开关是关的）
    let listed = Home.arranged(
      Home.catalog(available: all), layout: layout, keepsHidden: true)
    #expect(listed[1].tiles.contains { $0.id == "launcher" })
    #expect(!listed[0].tiles.contains { $0.id == "launcher" })
  }

  /// 不分组：常用照旧在最前面，其余一整片、没有组名，照挪过的先后
  @Test func ungrouped() throws {
    let layout = Home.Layout(order: ["island", "inputTranslate"], grouped: false)
    let sections = Home.sections(state: allOn, keys: [:], layout: layout)
    #expect(sections.count == 2 && sections[0].isFavorites && sections[1].title.isEmpty)
    // 没挪过的跟在它那一组挪过的最后一个后面：桌面那组的跟着刘海岛、翻译那组的跟着输入翻译；一个都没挪过的组排在最后
    let flat = ids(sections[1])
    #expect(flat.first == "island" && flat[1] == "launchpad")
    let input = try #require(flat.firstIndex(of: "inputTranslate"))
    #expect(flat[input + 1] == "translateReplace")
    #expect(try #require(flat.firstIndex(of: "screenRecord")) > input)
    let grouped = Home.sections(state: allOn, keys: [:]).flatMap(\.tiles)
    #expect(sections.flatMap(\.tiles).count == grouped.count)
    // 全藏光了：没有节
    let everything = Set(grouped.map(\.id))
    #expect(Home.sections(state: allOn, keys: [:], layout: Home.Layout(hidden: everything)).isEmpty)
    let none = Home.height([], offCount: 0)
    #expect(Home.height([], offCount: 0, emptied: true) == none + Home.emptyHeight)
  }

  // MARK: 常用（界面做减法 B1）

  /// 读的时候不信偏好：不认识的、重复的、主界面里不列的丢掉，藏掉的不算，最多 5 个；空着就是一个都没有
  @Test func favoritesParse() {
    #expect(
      Home.favorites("shotHistory\nunknown\nhome\nlauncher\nshotHistory\nbuiltin:port\n")
        == [.shotHistory, .launcher])
    #expect(Home.favorites("launcher\nclipboard", hidden: ["launcher"]) == [.clipboard])
    #expect(Home.favorites("").isEmpty)
    let many = [HotKeyAction.shotHistory, .island, .launchpad, .keepAwake, .snippets, .launcher]
    #expect(Home.favorites(Home.Layout.text(favorites: many)) == Array(many.prefix(5)))
    #expect(Home.defaultFavorites.count == Home.maxFavorites)
    #expect(Home.defaultFavorites.allSatisfy(Home.canFavorite))
    #expect(!Home.canFavorite(.recordPause) && !Home.canFavorite(.home))
  }

  /// 放进去接在最后，满了放不下；看不见的（插件没添加的）占着位子时挤掉它
  @Test func favoriting() {
    let usual = Home.defaultFavorites
    #expect(Home.favoriting(.launchpad, true, in: usual, isActive: { _ in true }) == nil)
    #expect(
      Home.favoriting(.screenRecord, true, in: usual, isActive: { $0 != .noteCapture })
        == [.clipboard, .launcher, .screenshot, .selectionTranslate, .screenRecord])
    #expect(
      Home.favoriting(.launcher, false, in: usual)
        == [.clipboard, .screenshot, .selectionTranslate, .noteCapture])
    #expect(Home.favoriting(.launcher, true, in: [.launcher, .island]) == [.island, .launcher])
  }

  /// 写偏好：放进藏着的那个时顺带不再藏
  @Test func setFavoriteWritesPrefs() throws {
    let suite = TestDefaults.name("kitty-home")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    #expect(Home.Layout.stored(defaults).favorites == Home.defaultFavorites)
    Home.setFavorite(.launcher, false, defaults)
    defaults.set("shotHistory\nisland", forKey: Prefs.homeHidden)
    Home.setFavorite(.shotHistory, true, defaults)
    #expect(
      Home.Layout.stored(defaults).favorites == [
        .clipboard, .screenshot, .selectionTranslate, .noteCapture, .shotHistory,
      ])
    #expect(defaults.string(forKey: Prefs.homeHidden) == "island")
  }

  /// 升级上来：主界面不分组、整片排过的，最前面五个就是常用；刘海岛那一排六个全关过的，「快捷动作」关着；两个旧键删掉
  @Test func migratesOldOrders() throws {
    let suite = TestDefaults.name("kitty-home")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    defaults.set(false, forKey: Prefs.homeGrouped)
    defaults.set(
      "island\nshotHistory\nbuiltin:port\nlauncher\nclipboard\nscreenshot\nsnippets",
      forKey: Prefs.homeOrder)
    defaults.set("shotHistory", forKey: Prefs.homeHidden)
    defaults.set("noteCapture\nscreenshot", forKey: "islandActionOrder")
    defaults.set("recognizeText", forKey: "islandActionsOff")
    Prefs.migrate(defaults, domainName: suite)
    #expect(
      Home.Layout.stored(defaults).favorites == [
        .island, .launcher, .clipboard, .screenshot, .snippets,
      ])
    #expect(defaults.persistentDomain(forName: suite)?[Prefs.islandShowsActions] == nil)
    #expect(defaults.string(forKey: "islandActionOrder") == nil)
    #expect(defaults.string(forKey: "islandActionsOff") == nil)
    // 再跑一遍不动已经有的常用
    defaults.set("launcher", forKey: Prefs.homeFavorites)
    defaults.set(
      "screenshot\nrecognizeText\nscreenshotTranslate\nscreenRecord\naudioRecord\nnoteCapture",
      forKey: "islandActionsOff")
    Prefs.migrate(defaults, domainName: suite)
    #expect(Home.Layout.stored(defaults).favorites == [.launcher])
    #expect(defaults.persistentDomain(forName: suite)?[Prefs.islandShowsActions] as? Bool == false)
  }

  /// 只迁一次：升级之后在新版里关掉分组、拖过「其他」，下次启动（或导入设置）常用还是原来的五个；旧排法里关着的功能不占位子
  @Test func migratesFavoritesOnlyOnce() throws {
    let suite = TestDefaults.name("kitty-home")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    Prefs.migrate(defaults, domainName: suite)
    defaults.set(false, forKey: Prefs.homeGrouped)
    defaults.set("shotHistory\nscreenRecord\nsnippets", forKey: Prefs.homeOrder)
    Prefs.migrate(defaults, domainName: suite)
    #expect(Home.Layout.stored(defaults).favorites == Home.defaultFavorites)

    let old = TestDefaults.name("kitty-home-old")
    let upgraded = try #require(UserDefaults(suiteName: old))
    defer { TestDefaults.remove(old) }
    upgraded.set(false, forKey: Prefs.homeGrouped)
    upgraded.set(false, forKey: Feature.launcher.prefsKey)
    upgraded.set(
      "launcher\nclipboard\nscreenshot\nscreenRecord\nselectionTranslate\nrecognizeText",
      forKey: Prefs.homeOrder)
    Prefs.migrate(upgraded, domainName: old)
    #expect(
      Home.Layout.stored(upgraded).favorites == [
        .clipboard, .screenshot, .screenRecord, .selectionTranslate, .recognizeText,
      ])
  }

  /// 设置里列的：关着的功能、没添加的插件也列（设置里灰着），不列 unlisted；暂停录制只在录着时出现、这里也列；钉图两项不列
  @Test func catalogListsEverythingAvailable() {
    let tiles = Home.catalog(available: all)
    #expect(
      !tiles.contains {
        $0.id == HotKeyAction.home.rawValue || $0.id == HotKeyAction.pinClipboard.rawValue
      })
    #expect(tiles.contains { $0.id == HotKeyAction.recordPause.rawValue })
    #expect(!tiles.contains { if case .extra = $0.target { true } else { false } })
    #expect(Home.families(tiles).map(\.title) == familyNames)
  }

  /// 分组时在一组里挪：只换这一组的几个在整片先后里的位置，别的（不分组时排到最前的刘海岛）不动
  @Test func groupedMoveKeepsTheFlatOrder() {
    let flat = ["island", "clipboard", "launcher", "selectionTranslate", "inputTranslate"]
    #expect(
      Home.merged(flat, section: ["inputTranslate", "selectionTranslate"])
        == ["island", "clipboard", "launcher", "inputTranslate", "selectionTranslate"])
    #expect(Home.merged(flat, section: []) == flat)
  }

  /// 不分组、挪过先后之后：钉图那两项（不在设置的列表里、没有位置）跟在截图那一组挪过的最后一个后面，不掉到插件后面
  @Test func pinsStayWithScreenshotWhenUngrouped() throws {
    var state = allOn
    state.pinsHidden = false
    let order = Home.ordered(
      Home.families(Home.catalog(available: all)), order: [], grouped: false)[0].tiles.map(\.id)
    let flat = ids(
      Home.sections(state: state, keys: [:], layout: Home.Layout(order: order, grouped: false))[1])
    let pins = try #require(flat.firstIndex(of: "extra." + MenuExtra.pinsToggle.rawValue))
    #expect(flat[pins - 1] == HotKeyAction.clothesline.rawValue)
  }

  /// 放进来的启动器命令（第 3 批）：单独一组「命令」，在功能之后、插件之前；不分组时照排的先后混在一起
  @Test func commandsSection() {
    let port = Home.Tile(
      target: .command("builtin:port"), title: "查看端口占用", symbol: "network",
      color: Style.Family.text, key: nil)
    let sections = Home.sections(state: allOn, keys: [:], commands: [port])
    var names = familyNames
    names.insert("命令", at: 2)
    #expect(sections.map(\.title) == [""] + names && ids(sections[3]) == ["builtin:port"])
    var state = allOn
    state.features = Feature.core
    #expect(Home.sections(state: state, keys: [:], commands: [port]).last?.title == "命令")
    let flat = Home.sections(
      state: allOn, keys: [:], layout: Home.Layout(order: ["builtin:port"], grouped: false),
      commands: [port])
    #expect(flat[1].tiles.first?.id == "builtin:port")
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
