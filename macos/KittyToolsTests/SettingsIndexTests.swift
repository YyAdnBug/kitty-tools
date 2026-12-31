// 设置项登记表（设置改版 S7 S8，Settings/SettingsIndex.swift）的单测：每一项都挂在页面上、只挂一次（读源码），
// 偏好键都是注册了默认值的，每页都有登记，搜索的排序和条数上限，选了一项之后导航落到哪。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

struct SettingsIndexTests {
  private static let settings = URL(filePath: #filePath).deletingLastPathComponent()
    .deletingLastPathComponent().appending(path: "KittyTools/Settings")

  /// 源码里挂了哪些锚（`.settingsAnchor(.x)` 的 x），一项一次
  private static func anchors() throws -> [String] {
    let files = try FileManager.default.contentsOfDirectory(
      at: settings, includingPropertiesForKeys: nil
    ).filter { $0.pathExtension == "swift" && $0.lastPathComponent != "SettingsIndex.swift" }
    return try files.flatMap { file in
      try String(contentsOf: file, encoding: .utf8).matches(of: /\.settingsAnchor\(\.(\w+)\)/)
        .map { String($0.output.1) }
    }
  }

  /// 每一项都挂在了页面上、只挂了一次（挂两次：搜索滚过去时两处都描）；挂的都是登记过的
  @Test func everyItemIsAnchoredOnce() throws {
    let names = try Self.anchors()
    let cases = Set(SettingsItem.allCases.map { "\($0)" })
    #expect(
      Set(names) == cases, "没挂的：\(cases.subtracting(names))；没登记的：\(Set(names).subtracting(cases))")
    let twice = Dictionary(grouping: names, by: { $0 }).filter { $0.value.count > 1 }.keys
    #expect(twice.isEmpty, "挂了不止一次：\(twice.sorted())")
  }

  /// 登记的偏好键都注册了默认值（恢复默认靠它回到默认；不注册的是这台电脑自己的，不该登记进来）
  @Test func keysAreRegisteredDefaults() {
    let registered = Set(Prefs.defaults.keys)
    for item in SettingsItem.allCases {
      for key in item.info.keys {
        #expect(registered.contains(key), "\(item) 的 \(key) 没注册默认值")
      }
    }
  }

  /// 除了「全部插件」（那一页的行是插件，另有描边），每一页都至少登记了一行
  @Test func everyPageHasItems() {
    let pages = Set(SettingsItem.allCases.map(\.page))
    for page in SettingsPage.allCases where page != .plugins {
      #expect(pages.contains(page), "\(page) 一行都没登记")
    }
  }

  /// 快捷键页分四类（2026-12-20）：搜索落到这一页的每一项都认得出在哪一类（不然换不过去、滚不到）；功能照侧栏的组归类
  @Test func hotkeysKinds() {
    for item in SettingsItem.allCases where item.page == .hotkeys {
      #expect(HotkeysTab.Kind(item) != nil, "\(item) 不知道在哪一类")
    }
    #expect(HotkeysTab.Kind(nil) == .general)
    #expect(HotkeysTab.Kind(.snippets) == .text)
    #expect(HotkeysTab.Kind(.translate) == .text)
    #expect(HotkeysTab.Kind(.record) == .capture)
    #expect(HotkeysTab.Kind(.notes) == .plugins)
    #expect(HotkeysTab.Kind(.island) == .plugins)
  }

  /// 搜索：标题打头的排最前，同一档按侧栏的页序；只靠搜索词也找得到；最多 12 条；侧栏里没有的页不列
  @Test func searchRanksAndLimits() {
    #expect(SettingsItem.matching("强调色", hidden: []).first == .generalAccent)
    #expect(SettingsItem.matching("透镜", hidden: []).first == .clipboardLens)
    // issue #126、#129 和同类工具里问得最多的「网盘里没有右键」
    #expect(SettingsItem.matching("自定义脚本", hidden: []).contains(.finderScripts))
    #expect(SettingsItem.matching("OneDrive", hidden: []).contains(.finderMenu))
    #expect(SettingsItem.matching("分身", hidden: []).contains(.finderItems))
    #expect(SettingsItem.matching("晾衣绳", hidden: []).contains(.screenshotPlacement))
    // 两页都有「面板位置」：剪贴板在启动器前面（侧栏的页序）
    let position = SettingsItem.matching("面板位置", hidden: [])
    #expect(Array(position.prefix(2)) == [.clipboardPanelPosition, .launcherPanelPosition])
    // 标题打头的（「显示光标」）排在标题中间有的（「框选时显示操作提示」）前面
    let shows = SettingsItem.matching("显示", hidden: [])
    #expect(shows.count == SettingsItem.resultLimit)
    #expect(shows.firstIndex(of: .recordCursor)! < shows.firstIndex(of: .screenshotHint) ?? .max)
    #expect(SettingsItem.matching("刘海", hidden: [.island]).allSatisfy { $0.page != .island })
    #expect(SettingsItem.matching("  ", hidden: []).isEmpty)
  }

  /// 用户在 issue 里的说法搜得到那一行（2026-12-08 可发现性 S1 S2；证据表在 macos/build/research/discoverability-2026-12-08）
  @Test func usersWordsFindTheRow() {
    func hits(_ query: String) -> [SettingsItem] {
      SettingsItem.matching(query, hidden: [], limit: .max)
    }
    // 2026-12-19 用户：主界面格子全关了左键还开空面板，要「一键关闭」
    #expect(hits("一键关闭").first == .generalHomeClick)
    #expect(hits("左键菜单").first == .generalHomeClick)
    // 2026-12-28 用户截图：「这一版 macOS 拒绝了收起菜单栏图标的请求」是什么原因
    #expect(hits("拒绝收起").first == .menuBarTidyEngine)
    // 2026-12-18 用户：装了平滑滚动想「按键映射」给侧键设动作，找到键位映射那边要填 HID 编号
    #expect(hits("按键映射").first == .hotkeysMouse)
    #expect(hits("鼠标侧键").first == .hotkeysMouse)
    #expect(hits("侧键映射").first == .hotkeysMouse)
    // 2026-12-28 用户：只开着 Chrome 时书签读不到，不知道去哪打开「磁盘权限」
    #expect(hits("没找到书签").first == .launcherBrowsers)
    #expect(hits("磁盘权限").contains(.launcherBrowsers))
    // 2026-12-29 用户：「保持唤醒不生效了……插电状态下盒盖」（「盒盖」是原话）
    #expect(hits("合盖").first == .keepAwakeStopOnLock)
    #expect(hits("盒盖").first == .keepAwakeStopOnLock)
    // 2026-12-28 用户：「增加 llm api 的附加请求参数」
    #expect(hits("附加请求参数").first == .translateServices)
    #expect(hits("temperature").first == .translateServices)
    #expect(hits("extra body").first == .translateServices)
    // #107：资料在外接盘上，open / find 搜不到（用户说的是「外接盘」「/Volumes」「自定义目录」）
    #expect(hits("外接盘").first == .launcherFileFolders)
    #expect(hits("/Volumes").first == .launcherFileFolders)
    #expect(hits("自定义目录").first == .launcherFileFolders)
    // #126：要「选区键盘微调」（方向键一直能推，用户没找到）
    #expect(hits("像素微调").first == .hotkeysShotOutput)
    #expect(hits("微调").first == .hotkeysShotOutput)
    // #109：访达右键的「识别二维码」默认不显示，搜得到在哪打开
    #expect(hits("识别二维码").first == .finderItems)
    #expect(hits("扫码").contains(.finderItems))
    // 2026-12-16 用户：截图里「识字」能切成在图上直接选字（用户说的是「提取文字」「选择想拷贝的文字」）
    // 2026-12-30 起默认就在图上选字、没有开关，落到截图时按哪个键识字
    #expect(hits("提取文字").first == .hotkeysShotOutput)
    #expect(hits("图上选字").first == .hotkeysShotOutput)
    // 便签边缘原来的两个开关合成一行
    #expect(hits("一直展开").first == .notesDeckRest)
    #expect(hits("不显示药丸").first == .notesDeckRest)
    // #74：译文盖回原图现在一律这样、没有开关了（2026-12-30），落到截图时按哪个键翻译
    #expect(hits("截图工具栏 翻译").contains(.hotkeysShotOutput))
    #expect(hits("原图").first == .hotkeysShotOutput)
    #expect(hits("覆盖").contains(.hotkeysShotOutput))
    #expect(hits("盖回原图").contains(.hotkeysShotOutput))
    // 空格隔开的几个词各自对上；拼音、拼音首字母
    #expect(hits("截图 翻译").contains(.translateCopyRecognized))
    #expect(hits("jietufanyi").contains(.translateCopyRecognized))
    #expect(hits("caidanlan").contains(.generalMenuBarIcon))
    #expect(hits("jtfy").contains(.translateCopyRecognized))
    // 不打空格、字按顺序出现（「菜单图标」不是哪个标题、搜索词的一段，只有按顺序那一档对得上）
    #expect(hits("菜单图标").contains(.generalMenuBarIcon))
    #expect(SettingsItem.generalMenuBarIcon.rank("菜单图标") == 4)
    #expect(hits("app里停用").contains(.hotkeysBlocked))
    // 两个英文字母不靠夹在全拼中间的那一段凑数（评审：「an」原来多出 163 行、侧栏列出几乎所有页）
    // （中文界面里英文标题也进第 3 档：and、any、animation 这些词的开头照样对得上，只是不再有夹在拼音中间的那一大片）
    let loose = SettingsItem.allCases.filter { $0.rank("an") == 3 }.count
    #expect(loose < 40, "「an」第 3 档 \(loose) 行")
    #expect(SettingsItem.allCases.filter { $0.rank("ai") == 3 }.count < 5)
    #expect(hits("定时清空").first == .clipboardAutoClear)
    #expect(hits("清空历史").contains(.clipboardClearNow))
    #expect(hits("清空历史").contains(.screenshotHistoryClear))
    // #88：「面板样式」「卡片」「横排」落到剪贴板的面板样式
    #expect(hits("面板样式").first == .clipboardStyle)
    #expect(hits("卡片").contains(.clipboardStyle) && hits("横排").contains(.clipboardStyle))
    #expect(hits("搜文件").first == .launcherFileSearch)
    #expect(hits("默认搜文件").first == .launcherFileSearch)  // issue #86
    #expect(hits("工作流").first == .launcherScripts)
    #expect(hits("workflow").first == .launcherScripts)
    #expect(hits("恢复默认").contains(.hotkeysPanels))
    #expect(hits("缩放").contains(.smoothExcluded))
    // #85：访达右键的图标能关
    #expect(hits("关闭图标").contains(.finderIcons))
    // #76：拖法在「启动台的按键」那一行（速查表）
    // 2026-12-13：本地的系统翻译、没网也能用（系统翻译在「翻译服务」的「+」里）
    #expect(hits("系统翻译").first == .translateServices)
    #expect(hits("本地翻译").first == .translateServices)
    // 2026-12-14：「整条菜单栏都是触发器」，问能不能自定义触发范围
    #expect(hits("触发范围").contains(.screenshotClotheslineReveal))
    #expect(hits("晾衣绳 误触").contains(.screenshotClotheslineReveal))
    #expect(hits("离线翻译").first == .translateServices)
    #expect(hits("离线").first == .translateServices)
    #expect(hits("没网").first == .translateServices)
    #expect(hits("断网").contains(.translateServices))
    // #93：从启动台的原话找到入口、平滑翻页和已有的滚轮反向。
    #expect(hits("添加到程序坞").contains(.launchpadDock))
    #expect(hits("平滑翻页").contains(.launchpadSmoothPaging))
    // #93 第二条回复：只想改启动台的翻页方向，别的 App 不动
    #expect(hits("翻页方向").first == .launchpadWheelDirection)
    #expect(hits("启动台 滚轮方向").contains(.launchpadWheelDirection))
    #expect(hits("滚轮反向").contains(.smoothReverseVertical))
    #expect(hits("拖放位置").contains(.launchpadKeys))
    // #76 要的就是留空位：原话「不自动排列」「留空」「自定义排列」都落到开关上
    #expect(hits("不自动排列").first == .launchpadGaps)
    #expect(hits("留空").contains(.launchpadGaps))
    #expect(hits("自定义排列").contains(.launchpadGaps))
    #expect(hits("启动台 拖动").first == .launchpadKeys)
    #expect(hits("F4").contains(.launchpadF4))
    #expect(hits("启动台键").contains(.launchpadF4))
    #expect(hits("解散文件夹").first == .launchpadKeys)
    // 放宽的两档排在原来三档后面：标题里就有「截图翻译」的排在只是拼音对上的前面
    #expect(hits("截图翻译").first == .translateCopyRecognized)
    // 2026-12-10 macOS 26.6.2 上「关闭设置窗口，dock 的图标不消失」：只在 26 上列进结果，这里直接看它对不对得上；
    // 被问到过就不放「高级…」（mac-native §1 ④）
    for words in ["图标不消失", "dock图标", "关闭设置", "程序坞图标"] {
      #expect(SettingsItem.generalDockIcon.rank(words) != nil, "\(words)")
    }
    #expect(SettingsItem.generalDockIcon.place == .page)
    // 2026-12-24 用户「一键快捷键取消所有钉图」：落到快捷键页「关闭全部钉图」那一行
    for words in ["取消钉图", "取消所有钉图", "关闭钉图", "关闭所有钉图", "一键关闭钉图", "close pins"] {
      #expect(hits(words).first == .hotkeysPinsClose, "\(words)")
    }
    // 2026-12-24 用户「把设快捷键的选择权交给用户」：给 App 设快捷键落到「自己加的」
    for words in ["打开App的快捷键", "给 App 设快捷键", "自定义快捷键", "应用快捷键"] {
      #expect(hits(words).first == .hotkeysCustom, "\(words)")
    }
    // 不是设置的一行，落到页上：录成 GIF 在录制页、关掉刘海岛在刘海岛页（没添加时在插件页）
    #expect(SettingsPage.matching("GIF", hidden: []).contains(.record))
    #expect(SettingsPage.matching("关闭刘海", hidden: []).contains(.island))
    #expect(SettingsPage.matching("关闭刘海", hidden: [.island]).contains(.plugins))
  }

  @Test func charactersInOrder() {
    #expect(SettingsItem.appearsInOrder("菜单栏图标", in: ["在菜单栏显示图标"]))
    #expect(SettingsItem.appearsInOrder("app里停用", in: ["在这些 App 里停用"]))
    #expect(!SettingsItem.appearsInOrder("图标菜单栏", in: ["在菜单栏显示图标"]))
    // 一两个字不按顺序认；不带汉字的不认（英文交给拼音和首字母那一档）
    #expect(!SettingsItem.appearsInOrder("菜图", in: ["在菜单栏显示图标"]))
    #expect(!SettingsItem.appearsInOrder("mbi", in: ["menu bar icon"]))
  }

  /// 每一项的标题就是那一行（或那一节标题）的字面量：锚点前 25 行里能找到它。不查的：标题不是字面量的（语言那一行用显式
  /// key、打开全部便签那一行用动作名），和标题写在共用零件里的（权限行、面板大小那一行、另存一份到那一行、自动下载动画表情）
  @Test func titlesMatchTheirRows() throws {
    let files = try FileManager.default.contentsOfDirectory(
      at: Self.settings, includingPropertiesForKeys: nil
    ).filter { $0.pathExtension == "swift" && $0.lastPathComponent != "SettingsIndex.swift" }
    var near: [String: String] = [:]
    for file in files {
      let lines = try String(contentsOf: file, encoding: .utf8).components(separatedBy: "\n")
      for (index, line) in lines.enumerated() {
        guard let match = line.firstMatch(of: /\.settingsAnchor\(\.(\w+)\)/) else { continue }
        near[String(match.output.1)] = lines[max(0, index - 25)...index].joined(separator: "\n")
      }
    }
    let skipped: Set<SettingsItem> = [
      .generalLanguage, .notesOpenAll, .generalAccessibility, .generalScreenRecording,
      .generalMirror, .clipboardPanelSize, .launcherPanelSize, .translatePanelSize,
      .statusEmojiDownloads,
      // 推进行的标题是子页名（SettingsSubpage.title）；翻译服务的锚点在子页里那张列表的组标题「已添加的服务」上
      .launcherScripts, .launcherFileScope, .translateServices,
      // 「收起方式」别处同字不同义，用显式 key（MenuBarTidyTab.engineTitle）
      .menuBarTidyEngine,
      // 「快捷键 ›」那一行的标题在共用零件 HotKeysLink 里（页名 SettingsPage.hotkeys）
      .windowLayoutHotKeys,
      // 快捷键页全局动作那一行的标题是动作名
      .hotkeysPinsClose,
    ]
    for item in SettingsItem.allCases where !skipped.contains(item) {
      let title = "\"" + item.info.title.key + "\""
      #expect(near["\(item)"]?.contains(title) == true, "\(item) 的标题 \(title) 不在锚点前面")
    }
  }

  /// 侧栏列的页包括搜到的每一行所在的页（不止「设置项」里列出来的 12 条）：选了哪一行都不会把搜索词清掉
  @Test func sidebarListsEveryResultPage() {
    for query in ["显示", "提示", "历史", "刘海", "颜色", "快捷键"] {
      let listed = Set(SettingsPage.listed(query, hidden: []))
      for item in SettingsItem.matching(query, hidden: [], limit: .max) {
        #expect(listed.contains(item.page), "搜「\(query)」时 \(item) 的页不在侧栏里")
      }
    }
  }

  /// 删掉了的选项（界面做减法 D1）：没改过的不列；存着、但和默认值一样的也不列；改过的列。每一项都有键、默认值都注册了
  @Test func retiredRowsShowOnlyWhenChanged() throws {
    let suite = TestDefaults.name("kitty-test")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    #expect(SettingsItem.retired.count == 29)
    for item in SettingsItem.retired {
      let key = try #require(item.info.keys.first, "\(item) 没登记偏好键")
      #expect(!item.isListed(defaults), "\(item)")
      #expect(Prefs.defaults[key] != nil, "\(item) 没注册默认值")
      defaults.set(Prefs.defaults[key], forKey: key)
      #expect(!item.isListed(defaults), "\(item)")
      defaults.set(SettingsPlacesTests.changedValue(for: key), forKey: key)
      #expect(item.isListed(defaults), "\(item)")
    }
    #expect(SettingsItem.islandLevelPercent.isListed(defaults))
    // 日历那两项从关变成开：以前关着没动过的跟着新默认，打开过的（= 新默认）不再列
    #expect(Prefs.defaults[Prefs.islandCalendarDots] as? Bool == true)
    #expect(Prefs.defaults[Prefs.islandCalendarColors] as? Bool == true)
  }

  /// 2026-12-24 用户：点空白处打开的面板「不能固定屏幕上方」，「放回给所有人看」：没改过的人也列「面板位置」，几种叫法都搜得到
  @Test func panelPlaceWords() throws {
    let suite = TestDefaults.name("kitty-test")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    #expect(SettingsItem.menuBarTidyPanelPlace.isListed(defaults))
    for query in ["固定", "屏幕上方", "点空白处", "快捷键打开的面板"] {
      #expect(SettingsItem.menuBarTidyPanelPlace.rank(query) != nil, "搜「\(query)」对不上")
    }
  }

  /// 页面上每一行删掉了的都包着 RetiredRows（漏了的话页面照旧列、搜索里却没有）
  @Test func retiredRowsAreWrapped() throws {
    let sources = try FileManager.default.contentsOfDirectory(
      at: Self.settings, includingPropertiesForKeys: nil
    ).filter { $0.pathExtension == "swift" }.map { try String(contentsOf: $0, encoding: .utf8) }
      .joined()
    for item in SettingsItem.retired {
      #expect(sources.contains("RetiredRows([.\(item)]) {"), "\(item) 没包")
    }
  }

  /// 页面上那一行：改过才列，改回默认当场不消失，关掉设置窗再打开才没有（窗口关掉只是藏起来，视图还是那一份）
  @Test func retiredRowsLeaveWhenTheWindowCloses() throws {
    let suite = TestDefaults.name("kitty-test")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    let navigation = SettingsNavigation(defaults: nil)
    var pass = 0.0
    func rows() -> some View {
      VStack(spacing: 0) {
        RetiredRows([.islandHourlyChime]) {
          // 内容每次都不一样，SwiftUI 才会重算（页面上是开关的值变了）
          Color.red.opacity(pass / 100).frame(width: 40, height: 30)
        }
      }
      .frame(width: 40).environment(navigation).environment(\.settingsDefaults, defaults)
    }
    let host = NSHostingView(rootView: rows())
    let window = NSWindow(
      contentRect: NSRect(x: -20000, y: -20000, width: 40, height: 30), styleMask: [.borderless],
      backing: .buffered, defer: false)
    window.contentView = host
    window.orderFront(nil)
    defer { window.orderOut(nil) }
    /// 重算一遍（设置里别的行一动、偏好一变，整页都会重算），量那一行占多高
    func height() -> CGFloat {
      pass += 1
      host.rootView = rows()
      for _ in 0..<5 { RunLoop.main.run(until: .now.addingTimeInterval(0.02)) }
      return host.fittingSize.height
    }
    #expect(height() == 0)
    defaults.set(true, forKey: Prefs.islandHourlyChime)
    #expect(height() == 30)
    navigation.windowClosed()
    #expect(height() == 30, "还是改过的，关窗再开照旧在")
    defaults.set(false, forKey: Prefs.islandHourlyChime)
    #expect(height() == 30, "改回默认的那一下不从手底下消失")
    navigation.windowClosed()
    #expect(height() == 0)
    // 再改、再改回去：同样当场不消失
    defaults.set(true, forKey: Prefs.islandHourlyChime)
    #expect(height() == 30)
    defaults.set(false, forKey: Prefs.islandHourlyChime)
    #expect(height() == 30)
  }

  /// 页的搜索词里也不留删掉的行的叫法：没改过的人搜它们不会被带到一个找不到那一行的页
  @Test func pageKeywordsDropRetiredRows() {
    for (query, page) in [
      ("模糊", SettingsPage.island), ("触感", .island), ("快捷指令", .launcher), ("出场", .statusScreen),
    ] {
      #expect(!SettingsPage.listed(query, hidden: []).contains(page), "搜「\(query)」还列着 \(page)")
    }
  }

  /// 跟着开关才露出来的行，开关关着时落到那个开关上
  @Test func hiddenRowsLandOnTheirSwitch() throws {
    let suite = TestDefaults.name("kitty-test")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    defaults.set(false, forKey: Prefs.shotHistory)
    defaults.set(false, forKey: Prefs.settingsBackupEnabled)
    #expect(SettingsItem.screenshotHistoryDays.landing(defaults) == .screenshotHistory)
    #expect(SettingsItem.generalMirror.landing(defaults) == .generalBackup)
    #expect(SettingsItem.generalSyncPeers.landing(defaults) == .generalSync)
    #expect(SettingsItem.screenshotClotheslineReveal.landing(defaults) == .screenshotPlacement)
    defaults.set(Prefs.ShotPlacement.clothesline.rawValue, forKey: Prefs.screenshotPlacement)
    #expect(
      SettingsItem.screenshotClotheslineReveal.landing(defaults) == .screenshotClotheslineReveal)
    defaults.set(true, forKey: Prefs.shotHistory)
    defaults.set(true, forKey: Prefs.settingsBackupEnabled)
    #expect(SettingsItem.screenshotHistorySize.landing(defaults) == .screenshotHistorySize)
    #expect(SettingsItem.generalMirror.landing(defaults) == .generalMirror)
    #expect(SettingsItem.clipboardLens.landing(defaults) == .clipboardLens)
    // 切换窗口：合成一格只在 App 图标样式、缩略图下面写标题只在缩略图样式（没存过 = 缩略图）
    #expect(SettingsItem.dockPreviewSwitcherMerges.landing(defaults) == .dockPreviewSwitcherLook)
    #expect(SettingsItem.dockPreviewSwitcherTitles.landing(defaults) == .dockPreviewSwitcherTitles)
    defaults.set(SwitcherOptions.Look.icons.rawValue, forKey: Prefs.dockPreviewSwitcherLook)
    #expect(SettingsItem.dockPreviewSwitcherMerges.landing(defaults) == .dockPreviewSwitcherMerges)
    #expect(SettingsItem.dockPreviewSwitcherTitles.landing(defaults) == .dockPreviewSwitcherLook)
  }

  /// 选了一项：换到那一页、退回推进的详情页、描那一行
  @MainActor @Test func openLandsOnTheRow() {
    let navigation = SettingsNavigation(defaults: nil)
    navigation.page = .translate
    navigation.path = ["google"]
    navigation.open(.clipboardLens)
    #expect(navigation.page == .clipboard)
    #expect(navigation.path.isEmpty)
    #expect(navigation.highlighted == .clipboardLens)
    // 两秒内再选同一项：次数往上走，表单再滚一次
    let round = navigation.highlightRound
    navigation.open(.clipboardLens)
    #expect(navigation.highlightRound == round + 1)
  }
}

/// 第 2 批：子页、「高级…」、恢复默认、合起来的两个选单、推进行行尾
struct SettingsPlacesTests {
  /// 选了子页里、「高级…」里的一项：推进那个子页 / 打开那页的表单
  @MainActor @Test func openGoesIntoSubpagesAndAdvanced() {
    let navigation = SettingsNavigation(defaults: nil)
    navigation.open(.screenshotHistoryDays)
    #expect(navigation.page == .screenshot)
    #expect(navigation.path == [SettingsSubpage.screenshotHistory.route])
    #expect(navigation.advanced == nil)
    navigation.open(.clipboardPanelSize)
    #expect(navigation.page == .clipboard)
    #expect(navigation.path.isEmpty)
    #expect(navigation.advanced == .clipboard)
    // 换页收起表单、退回子页
    navigation.page = .general
    #expect(navigation.advanced == nil)
  }

  /// 每个子页都有登记的行；子页的路由认得回来，不和服务 id 这类路由撞
  @Test func subpagesHaveRowsAndRoutes() {
    for subpage in SettingsSubpage.allCases {
      #expect(SettingsItem.allCases.contains { $0.place == .subpage(subpage) }, "\(subpage) 没有行")
      #expect(SettingsSubpage(route: subpage.route) == subpage)
    }
    #expect(SettingsSubpage(route: "google") == nil)
  }

  /// 恢复默认不碰功能开关、上限和没注册默认值的键
  @Test func resetKeysSkipLimitsAndFeatures() {
    let keys = Set(SettingsReset.keys(of: SettingsItem.allCases))
    #expect(keys.isDisjoint(with: SettingsReset.limits))
    #expect(keys.isDisjoint(with: Feature.allCases.map(\.prefsKey)))
    #expect(keys.isSubset(of: Prefs.defaults.keys))
  }

  /// 只删改过的；撤销原样写回
  @Test func resetRemovesOnlyChangedAndRestores() throws {
    let suite = TestDefaults.name("kitty-test")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    defaults.set(true, forKey: Prefs.screenshotCursor)
    defaults.set("center", forKey: Prefs.screenshotToolbarAlign)
    defaults.set(9, forKey: Prefs.shotHistoryDays)  // 不在这次的键里：不动
    let keys = [Prefs.screenshotCursor, Prefs.screenshotToolbarAlign, Prefs.screenshotLoupe]
    let before = SettingsReset.reset(keys, in: defaults, domain: suite)
    #expect(Set(before.keys) == [Prefs.screenshotCursor, Prefs.screenshotToolbarAlign])
    let stored = defaults.persistentDomain(forName: suite) ?? [:]
    #expect(stored.keys.sorted() == [Prefs.shotHistoryDays])
    #expect(!SettingsReset.differs(keys, in: defaults))
    SettingsReset.restore(before, in: defaults)
    #expect(SettingsReset.differs(keys, in: defaults))
    #expect(defaults.bool(forKey: Prefs.screenshotCursor))
    #expect(defaults.string(forKey: Prefs.screenshotToolbarAlign) == "center")
    #expect(SettingsReset.changed(keys, in: defaults, domain: suite).count == 2)
    // 存着、但和默认值一样：按钮不亮，恢复默认不删、不数它
    defaults.set(Prefs.defaults[Prefs.screenshotLoupe], forKey: Prefs.screenshotLoupe)
    #expect(!SettingsReset.differs([Prefs.screenshotLoupe], in: defaults))
    let again = SettingsReset.reset(keys, in: defaults, domain: suite)
    #expect(Set(again.keys) == [Prefs.screenshotCursor, Prefs.screenshotToolbarAlign])
    #expect(defaults.persistentDomain(forName: suite)?[Prefs.screenshotLoupe] != nil)
    // 恢复默认之后又改了一项再点「撤销」：又改的那项不被盖回去，别的照样回来
    defaults.set("left", forKey: Prefs.screenshotToolbarAlign)
    SettingsReset.restore(again, in: defaults)
    #expect(defaults.string(forKey: Prefs.screenshotToolbarAlign) == "left")
    #expect(defaults.bool(forKey: Prefs.screenshotCursor))
  }

  /// 每一处「恢复默认」（有键的子页、有键的高级…表单）：把它管的键全改成别的值，点一下全回到默认、一项不剩，撤销全回来。
  /// 管的键一个都没有的地方不放按钮（SubpageForm、高级…表单都看 keys 空不空）
  @Test func everyResetPlaceRestoresItsKeys() throws {
    var places = SettingsSubpage.allCases.map { ($0.location, $0.resetKeys) }
    places += SettingsPage.allCases.map { ($0.advancedTitle, $0.advancedResetKeys) }
    for (place, keys) in places where !keys.isEmpty {
      let suite = TestDefaults.name("kitty-test")
      let defaults = try #require(UserDefaults(suiteName: suite))
      defer { TestDefaults.remove(suite) }
      for key in keys { defaults.set(try #require(Self.changedValue(for: key)), forKey: key) }
      #expect(SettingsReset.differs(keys, in: defaults), "\(place)")
      let before = SettingsReset.reset(keys, in: defaults, domain: suite)
      #expect(Set(before.keys) == Set(keys), "\(place)")
      #expect(!SettingsReset.differs(keys, in: defaults), "\(place)")
      #expect((defaults.persistentDomain(forName: suite) ?? [:]).isEmpty, "\(place)")
      SettingsReset.restore(before, in: defaults)
      #expect(Set((defaults.persistentDomain(forName: suite) ?? [:]).keys) == Set(keys), "\(place)")
    }
    // 菜单栏收纳的高级…（2026-12-17 A4 起页上不常用的都挪了进去）：有恢复默认，但不碰用户自己攒的名单、分组、条件、
    // 配置档、演示时要藏的 App
    let tidyKeys = SettingsPage.menuBarTidy.advancedResetKeys
    #expect(tidyKeys.contains(Prefs.menuBarTidyHover))
    #expect(
      Set(tidyKeys).isDisjoint(with: [
        Prefs.menuBarTidySections, Prefs.menuBarTidyGroups, Prefs.menuBarTidyConditions,
        Prefs.menuBarTidyProfiles, Prefs.menuBarTidyProfile, Prefs.menuBarTidySensitive,
      ]))
    #expect(!SettingsSubpage.generalMenuBar.resetKeys.isEmpty)
  }

  /// 和注册的默认值不一样、类型一样的一个值
  static func changedValue(for key: String) -> Any? {
    switch Prefs.defaults[key] {
    case let number as NSNumber where CFGetTypeID(number) == CFBooleanGetTypeID():
      return !number.boolValue
    case let number as NSNumber where CFNumberIsFloatType(number):
      return number.doubleValue + 0.5
    case let number as NSNumber: return number.intValue + 1
    case let text as String: return text + "x"
    case let list as [Any]: return list + ["x"]
    case is Data: return Data([1])
    case let dictionary as [String: Any]: return dictionary.merging(["x": 1]) { $1 }
    default: return nil
    }
  }

  /// 「自动清空普通历史」：两个键的四种组合读得回来，换一项只写变了的键
  @Test func autoClearWritesOnlyChangedKeys() {
    typealias Choice = ClipboardTab.AutoClear
    for quit in [false, true] {
      for lock in [false, true] {
        let old = Choice(quit: quit, lock: lock)
        #expect(old.quit == quit && old.lock == lock)
        for new in Choice.allCases {
          let writes = new.writes(from: old)
          #expect(writes.count == [new.quit != quit, new.lock != lock].filter { $0 }.count)
          for write in writes {
            #expect(write.value == (write.key == Prefs.clipboardClearOnQuit ? new.quit : new.lock))
          }
        }
      }
    }
  }

  /// 「悬停时识别」：选「关」不动网页那个键；只写变了的
  @Test func elementDetectionWritesOnlyChangedKeys() {
    typealias Choice = ScreenshotTab.ElementDetection
    #expect(Choice(finds: false, web: true) == .off)
    #expect(Choice(finds: true, web: false) == .windows)
    #expect(Choice(finds: true, web: true) == .web)
    #expect(Choice.off.writes(finds: true, web: true).map(\.key) == [Prefs.screenshotFindsElements])
    #expect(Choice.web.writes(finds: true, web: true).isEmpty)
    let fromOff = Choice.web.writes(finds: false, web: false)
    #expect(
      fromOff.map(\.key) == [Prefs.screenshotFindsElements, Prefs.screenshotFindsWebElements])
    #expect(fromOff.allSatisfy { $0.value })
    #expect(
      Choice.windows.writes(finds: false, web: false).map(\.key) == [Prefs.screenshotFindsElements])
  }

  /// 推进行行尾那一句
  @Test func pushRowValues() {
    func text(_ value: LocalizedStringResource) -> String { String(localized: value) }
    #expect(text(GeneralTab.permissionsValue(missing: 0)) == "都已允许")
    #expect(text(GeneralTab.permissionsValue(missing: 2)) == "缺 2 项")
    #expect(
      GeneralTab.missingPermissions(
        needs: [.accessibility, .screenRecording], granted: { $0 == .accessibility },
        clipboardBlocked: true) == 2)
    #expect(text(GeneralTab.syncValue(status: .off, lastSync: nil).text) == "关")
    #expect(GeneralTab.syncValue(status: .stopped(.missingFolder), lastSync: nil).isProblem)
    #expect(text(GeneralTab.syncValue(status: .idle, lastSync: nil).text) == "开着")
    #expect(GeneralTab.backupValue(isOn: true, failed: true, latest: nil).isProblem)
    #expect(text(GeneralTab.backupValue(isOn: false, failed: true, latest: nil).text) == "自动备份关着")
    #expect(text(GeneralTab.backupValue(isOn: true, failed: false, latest: nil).text) == "还没有备份")
    let now = Date.now
    #expect(
      text(GeneralTab.backupValue(isOn: true, failed: false, latest: now).text)
        == SettingsBackup.when(now))
    #expect(text(ScreenshotTab.historyValue(keeps: false, days: 30, megabytes: 2048)) == "关")
    #expect(
      text(ScreenshotTab.historyValue(keeps: true, days: 30, megabytes: 2048))
        == "30 天 · 2 GB")
  }
}

/// 第 3 批：翻译、启动器、便签、刘海岛的子页
struct SettingsPagesTests {
  private func text(_ value: LocalizedStringResource) -> String { String(localized: value) }

  /// 「英文单词发音」：两个键的四种组合读得回来，换一项只写变了的键
  @Test func wordVoiceWritesOnlyChangedKeys() {
    typealias Choice = TranslateTab.WordVoice
    for recording in [false, true] {
      for accent in ["us", "uk"] {
        let old = Choice(recording: recording, accent: accent)
        #expect(old.recording == recording && old.accent == accent)
        for new in Choice.allCases {
          let writes = new.writes(from: old)
          #expect(writes.recording == (new.recording == recording ? nil : new.recording))
          #expect(writes.accent == (new.accent == accent ? nil : new.accent))
        }
      }
    }
    // 导入、同步来的怪值当美音
    #expect(Choice(recording: true, accent: "xx") == .humanUS)
  }

  /// 搜子页的名字，落到那个子页的第一行
  @Test func subpageTitlesAreSearchable() {
    for subpage in SettingsSubpage.allCases {
      let first = SettingsItem.allCases.first { $0.place == .subpage(subpage) }
      let hits = SettingsItem.matching(String(localized: subpage.title), hidden: [], limit: .max)
      #expect(
        first.map(hits.contains) == true, "搜「\(String(localized: subpage.title))」找不到 \(subpage)")
    }
  }

  /// 推进行行尾那一句
  @Test func pushRowValues() {
    #expect(text(TranslateTab.lookupValue(dictionary: true, voice: .humanUK)) == "词典 · 真人英音")
    #expect(text(TranslateTab.lookupValue(dictionary: false, voice: .systemUS)) == "系统美音")
    #expect(text(TranslateTab.historyValue(enabled: false, limit: 5000)) == "关")
    #expect(text(TranslateTab.historyValue(enabled: true, limit: 0)) == "不限")
    // 数字按界面语言排（5,000）
    #expect(
      text(TranslateTab.historyValue(enabled: true, limit: 5000))
        == String(localized: "最多 \(5000) 条"))
    #expect(text(LauncherTab.scriptsValue(on: false, scripts: 3, problems: 1).text) == "关")
    #expect(LauncherTab.scriptsValue(on: true, scripts: 3, problems: 1).isProblem)
    #expect(text(LauncherTab.scriptsValue(on: true, scripts: 3, problems: 0).text) == "3 个脚本")
    #expect(text(NotesTab.deckValue(enabled: true, edge: .left)) == "开着 · 左边")
    #expect(text(NotesTab.deckValue(enabled: false, edge: .left)) == "关")
    #expect(
      text(IslandCalendarPage.value(nextEvent: true, calendar: false, hourly: true)) == "开着 2 样")
    #expect(text(IslandNoticesPage.value([false, false])) == "关")
    #expect(IslandLevelsPage.value(on: true, catches: false).isProblem)
    #expect(text(IslandLevelsPage.value(on: false, catches: false).text) == "关")
  }
}

/// 刘海岛、热键中心在设置窗的根上注入，各页 NavigationStack 推进去的子页里也读得到（2026-12-11：原来注入在各页上，
/// 推进去的子页里是 nil，子页的「恢复默认」点了没反应）。真的设置窗、摆在屏幕外、frameName 传 nil（不写偏好）
@MainActor struct SettingsWindowEnvironmentTests {
  @Test func pushedPagesSeeTheIsland() {
    let island = Island(showing: nil)
    let seen = PushSeen()
    let settings = SettingsWindow(
      navigation: SettingsNavigation(defaults: nil),
      page: { _ in AnyView(PushingPage(seen: seen)) }, island: island,
      onboarding: { AnyView(EmptyView()) }, frameName: nil)
    settings.window.setFrameOrigin(NSPoint(x: -20000, y: -20000))
    settings.window.orderFront(nil)
    defer { settings.window.orderOut(nil) }
    for _ in 0..<60 where seen.pushed == nil {
      RunLoop.main.run(until: .now.addingTimeInterval(0.05))
    }
    #expect(seen.root == true)
    #expect(seen.pushed == true)
  }
}

@MainActor private final class PushSeen {
  var root: Bool?
  var pushed: Bool?
}

/// 一页：自己的 NavigationStack，出来以后推进一个子页（同 GeneralTab 推进 设置 › 通用 › 菜单栏）
private struct PushingPage: View {
  let seen: PushSeen
  @State private var path: [String] = []
  @Environment(Island.self) private var island: Island?

  var body: some View {
    NavigationStack(path: $path) {
      Text(verbatim: "root")
        .onAppear {
          seen.root = island != nil
          path = ["sub"]
        }
        .navigationDestination(for: String.self) { _ in PushedPage(seen: seen) }
    }
  }
}

private struct PushedPage: View {
  let seen: PushSeen
  @Environment(Island.self) private var island: Island?

  var body: some View {
    Text(verbatim: "sub").onAppear { seen.pushed = island != nil }
  }
}
