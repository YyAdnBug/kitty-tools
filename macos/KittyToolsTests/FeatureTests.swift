// 功能开关（Shell/Feature.swift，2026-10-21）：每个快捷键动作归一个功能、关掉的功能在分节 / 启动器内置动作 / 速查表里
// 都不出现（纯函数喂集合，不读也不写用户的偏好）、只剩一个功能的合并节改名、启动台原来的总开关迁过来。

import Foundation
import Testing

@testable import KittyTools

@MainActor
struct FeatureTests {
  private let all = Set(Feature.allCases)

  /// 通用页「功能」那一行的小字：关着的少列关着的，开着的少列开着的
  @Test func featuresSummary() {
    let list: [Feature] = [.clipboard, .launcher, .translate, .screenshot, .record, .notes]
    #expect(FeaturesPage.summary(on: Set(list), available: list) == "6 个功能都开着")
    #expect(FeaturesPage.summary(on: [], available: list) == "\(list.count) 个功能都关着")
    #expect(
      FeaturesPage.summary(on: Set(list).subtracting([.notes]), available: list)
        == "开着 5 个；关着：便签")
    #expect(
      FeaturesPage.summary(on: [.clipboard, .launcher], available: list)
        == "开着：剪贴板、启动器；另外 4 个关着")
  }

  /// 每个动作恰好归一个功能，就是它所在那一节里的；每个功能至少一个动作（程序坞预览 2026-12-14 起有窗口切换器的两个键；
  /// 访达右键 2026-12-31 起有「弹出访达右键菜单」；睡眠关蓝牙没有，跟着睡眠自己动；平滑滚动也是，跟着滚轮自己动；键位映射也是）；
  /// 和设置页同名。打开主界面（全部功能的入口，2026-10-29）不归哪个功能；
  /// 打开刘海岛 2026-11-13 起归刘海岛插件（原来不归哪个功能）
  @Test func everyActionBelongsToOneFeature() {
    for feature in Feature.allCases {
      #expect(
        HotKeyAction.allCases.contains { $0.feature == feature }
          == ![
            .bluetoothSnooze, .smoothScroll, .keyRemapping, .trackpadGestures,
          ].contains(feature))
      #expect(feature.page.rawValue == feature.rawValue)
    }
    #expect(HotKeyAction.screenshotTranslate.feature == .translate)
    #expect(HotKeyAction.pinClipboard.feature == .screenshot)
    #expect(HotKeyAction.pinsClose.feature == .screenshot)
    #expect(HotKeyAction.pinsToggle.feature == .screenshot)
    #expect(HotKeyAction.audioRecord.feature == .record)
    #expect(HotKeyAction.island.feature == .island)
    #expect(HotKeyAction.reminderNew.feature == .reminders)
    #expect(HotKeyAction.home.feature == nil && HotKeyAction.home.isActive)
    // 菜单栏的非热键项跟着它那一节的动作走
    #expect(MenuExtra.pauseClipboard.section?.feature == .clipboard)
    #expect(MenuExtra.copyToTranslate.section?.feature == .translate)
    #expect(MenuExtra.quit.section == nil)
  }

  /// 关掉的功能的动作不列、空了的节不列；两个功能合一节的只剩一个时节标题换成它的名字
  @Test func sectionsFollowFeatures() {
    let full = HotKeyAction.visibleSections(enabled: all)
    #expect(Set(full.flatMap(\.actions)) == Set(HotKeyAction.allCases))
    #expect(full.first?.title == "剪贴板与启动器")
    // 功能全关时只剩不归功能的那一节（刘海岛 2026-11-13 起是插件）
    #expect(HotKeyAction.visibleSections(enabled: []).map(\.title) == ["主界面"])
    #expect(HotKeyAction.visibleSections(enabled: [.island]).map(\.title) == ["刘海岛", "主界面"])

    // 粘贴下一条（第七轮体检 N9）紧跟剪贴板历史
    #expect(full.first?.actions == [.clipboard, .pasteNext, .snippets, .launcher])
    // 剪贴板、片段、启动器一节（2026-12-05）：关掉一个时剩下两个的名字连起来，只剩一个时是它的名字
    let noClipboard = HotKeyAction.visibleSections(enabled: all.subtracting([.clipboard]))
    #expect(noClipboard.first?.title == "片段与启动器")
    #expect(noClipboard.first?.actions == [.snippets, .launcher])
    let noLauncher = HotKeyAction.visibleSections(enabled: all.subtracting([.launcher]))
    #expect(noLauncher.first?.title == "剪贴板与片段")
    let onlyLauncher = HotKeyAction.visibleSections(
      enabled: all.subtracting([.clipboard, .snippets]))
    #expect(onlyLauncher.first?.title == "启动器")
    #expect(onlyLauncher.first?.actions == [.launcher])
    #expect(
      HotKeyAction.visibleSections(enabled: all.subtracting([.clipboard, .launcher])).first?.title
        == "片段")

    let noRecord = HotKeyAction.visibleSections(enabled: all.subtracting([.record]))
    let shots = noRecord.first { $0.actions.contains(.screenshot) }
    #expect(shots?.title == "截图")
    #expect(shots?.actions.contains(.screenRecord) == false)

    let noShots = HotKeyAction.visibleSections(enabled: all.subtracting([.screenshot]))
    let records = noShots.first { $0.actions.contains(.screenRecord) }
    #expect(records?.title == "录制")
    #expect(records?.actions == [.screenRecord, .audioRecord, .recordPause])

    // 一个功能一节的（翻译）关掉就整节没有
    let noTranslate = HotKeyAction.visibleSections(enabled: all.subtracting([.translate]))
    #expect(!noTranslate.contains { $0.title == "翻译" })
    #expect(noTranslate.count == full.count - 1)
  }

  /// 同步的「片段与收藏」跟着剪贴板、片段两个功能，哪个开着都合（2026-12-05：这一类是一份记录，拆不开）；别的部分各跟一个
  @Test func clipsSyncFollowsClipboardOrSnippets() {
    #expect(AppDelegate.syncFeatures[SyncRecords.Kind.clips.rawValue] == [.clipboard, .snippets])
    #expect(AppDelegate.syncFeatures[NoteSyncer.notesPart] == [.notes])
    for (part, features) in AppDelegate.syncFeatures where part != SyncRecords.Kind.clips.rawValue {
      #expect(features.count == 1, "\(part)")
    }
  }

  /// 产品体检 B5：功能页「快捷键 ›」那一行带的主快捷键是快捷键页里这一族排最前的那一项
  @Test func primaryHotKeyOfFeature() {
    #expect(HotKeyAction.primary(of: .clipboard) == .clipboard)
    #expect(HotKeyAction.primary(of: .snippets) == .snippets)
    #expect(HotKeyAction.primary(of: .launcher) == .launcher)
    #expect(HotKeyAction.primary(of: .translate) == .selectionTranslate)
    #expect(HotKeyAction.primary(of: .screenshot) == .screenshot)
    #expect(HotKeyAction.primary(of: .record) == .screenRecord)
    #expect(HotKeyAction.primary(of: .finderMenu) == .finderPopup)
    #expect(HotKeyAction.finderPopup.defaultHotKey == nil)
    #expect(HotKeyAction.primary(of: .bluetoothSnooze) == nil)
  }

  /// 启动器的内置动作（和菜单栏同一份）：关掉的功能的动作、它那一节的菜单栏项、状态屏的各个状态都不列；
  /// 同样的其它状态换了开着的功能不吃旧缓存
  @Test func launcherActionsFollowFeatures() {
    var state = LauncherItem.ActionState(statusPresets: StatusPreset.builtIn)
    state.features = all
    let full = Set(LauncherItem.actions(state).map(\.target))
    #expect(full.contains(LauncherItem.actionID(.selectionTranslate)))
    #expect(full.contains(MenuExtra.copyToTranslate.rawValue))
    #expect(full.contains { $0.hasPrefix(LauncherItem.statusPresetPrefix) })

    let off: Set<Feature> = [.translate, .statusScreen, .clipboard]
    state.features = all.subtracting(off)
    let reduced = Set(LauncherItem.actions(state).map(\.target))
    for action in HotKeyAction.allCases where action.feature.map(off.contains) == true {
      #expect(!reduced.contains(LauncherItem.actionID(action)))
    }
    #expect(!reduced.contains(MenuExtra.copyToTranslate.rawValue))
    #expect(!reduced.contains(MenuExtra.pauseClipboard.rawValue))
    #expect(!reduced.contains { $0.hasPrefix(LauncherItem.statusPresetPrefix) })
    // 不归功能的几项照旧在
    #expect(reduced.contains(LauncherItem.actionID(.island)))
    #expect(reduced.contains(MenuExtra.settings.rawValue))
    #expect(reduced.contains(MenuExtra.quit.rawValue))
    #expect(reduced.contains(LauncherItem.actionID(.screenshot)))
  }

  /// 启动器里归关着的功能的内置动作收藏：只藏不删（空搜索框每次都会清还原不出来的收藏），打开功能就回到原位
  @Test func hiddenFavoritesSurvive() throws {
    let usage = try LauncherUsage(db: Database(path: ":memory:"))
    let model = LauncherModel(usage: usage, apps: [])
    var state = LauncherItem.ActionState()
    state.features = all
    model.actionState = { state }
    let shot = try #require(
      LauncherItem.actions(state).first { $0.target == LauncherItem.actionID(.screenshot) })
    usage.toggleFavorite(shot)
    model.query = ""
    #expect(model.results.first?.target == shot.target)
    state.features = all.subtracting([.screenshot])
    model.query = "x"
    model.query = ""
    #expect(!model.results.contains { $0.target == shot.target })
    #expect(usage.favorites.map(\.target) == [shot.target])
    state.features = all
    model.query = "x"
    model.query = ""
    #expect(model.results.first?.target == shot.target)
  }

  /// 速查表：关掉的功能那几组不列；列出来的组里关着的功能的全局键、指向它的行也去掉
  @Test func cheatSheetFollowsFeatures() {
    let full = ShortcutsSheet.groups(enabled: all)
    let noTranslate = ShortcutsSheet.groups(enabled: all.subtracting([.translate]))
    #expect(!noTranslate.contains { $0.title.key.hasPrefix("翻译") })
    let clipboard = noTranslate.first { $0.title.key == "剪贴板" }
    #expect(clipboard?.entries.contains { $0.keys == ["⌘T"] } == false)
    #expect(full.first { $0.title.key == "剪贴板" }?.entries.contains { $0.keys == ["⌘T"] } == true)
    #expect(
      noTranslate.first { $0.title.key == "启动器" }?.entries.contains { $0.keys == ["fy"] } == false)

    // 框选也是截图翻译和录屏的第一步：截图关了、翻译开着时这一组还在，只是没有截图的全局键
    let noShots = ShortcutsSheet.groups(enabled: all.subtracting([.screenshot]))
    let selecting = noShots.first { $0.title.key == "截图 · 框选" }
    #expect(selecting?.globals.isEmpty == true)
    #expect(!noShots.contains { $0.title.key == "截图 · 标注" })
    #expect(!noShots.contains { $0.title.key == "钉图" })

    let noRecord = ShortcutsSheet.groups(enabled: all.subtracting([.record]))
    #expect(!noRecord.contains { $0.title.key == "录屏" })
    #expect(
      noRecord.first { $0.title.key == "截图 · 出图" }?.entries.contains { $0.keys == ["R"] } == false)

    // 片段（2026-12-05）：剪贴板那一组两个都开着时带「片段」的全局键和 ⌘N；只剩片段时组名换成「片段」、收藏和范围那几行不列；
    // 片段关着时没有 ⌘N、启动器没有 sn
    let clipboardGroup = full.first { $0.title.key == "剪贴板" }
    #expect(clipboardGroup?.globals == [.clipboard, .pasteNext, .snippets])
    #expect(clipboardGroup?.entries.contains { $0.keys == ["⌘N"] } == true)
    let onlySnippets = ShortcutsSheet.groups(enabled: all.subtracting([.clipboard]))
    #expect(!onlySnippets.contains { $0.title.key == "剪贴板" })
    let snippetsGroup = onlySnippets.first { $0.title.key == "settings.page.snippets" }
    #expect(snippetsGroup?.globals == [.snippets] && snippetsGroup?.page == .snippets)
    #expect(snippetsGroup?.entries.contains { $0.keys == ["⌘N"] } == true)
    #expect(snippetsGroup?.entries.contains { $0.keys == ["⌘D"] || $0.keys == ["⇧Tab"] } == false)
    #expect(
      snippetsGroup?.entries.first { $0.keys == ["Tab"] }?.text.key == "打开 / 关闭筛选面板（形态、来源）")
    #expect(snippetsGroup?.entries.first { $0.keys == ["⌘,"] }?.text.key == "打开 设置 › 片段")
    let noSnippets = ShortcutsSheet.groups(enabled: all.subtracting([.snippets]))
    #expect(noSnippets.first { $0.title.key == "剪贴板" }?.globals == [.clipboard, .pasteNext])
    #expect(
      noSnippets.first { $0.title.key == "剪贴板" }?.entries.contains { $0.keys == ["⌘N"] } == false)
    #expect(
      noSnippets.first { $0.title.key == "启动器" }?.entries.contains { $0.keys == ["sn"] } == false)

    // 都关掉只剩不归功能的那几组；刘海岛那一组一直列，没添加插件时只剩「提示怎么停住、收起」那一行（评审 5）
    let none = ShortcutsSheet.groups(enabled: [])
    #expect(none.map(\.title.key) == ["刘海岛", "主界面", "设置"])
    #expect(none[0].globals.isEmpty && none[0].entries.count == 1)
  }

  /// 新装（没看过任何一版）第一次启动把开关明写进偏好：五个功能开（2026-12-05 加的片段 2026-12-21 起是插件）、插件关（功能管理拍板 M4 M5，产品体检 A5 并进录制）；已经存过的不动
  /// （引导里改过、中途退出再开）；升级上来的（看过某一版，或 0.7.1 开过引导）一个都不写，没动过的照旧按 defaultOn
  @Test func seedsNewInstallOnly() throws {
    let suite = TestDefaults.name("kitty-test")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    func stored() -> [String: Any] { defaults.persistentDomain(forName: suite) ?? [:] }
    defaults.set(true, forKey: Feature.notes.prefsKey)
    Feature.seedNewInstall(defaults, domainName: suite)
    #expect(
      Feature.allCases.filter { stored()[$0.prefsKey] as? Bool == true }
        == [.clipboard, .launcher, .translate, .screenshot, .record, .notes])
    #expect(Feature.allCases.allSatisfy { stored()[$0.prefsKey] is Bool })
    // 再来一次不变
    defaults.set(false, forKey: Feature.clipboard.prefsKey)
    Feature.seedNewInstall(defaults, domainName: suite)
    #expect(stored()[Feature.clipboard.prefsKey] as? Bool == false)

    let upgraded = TestDefaults.name("kitty-test")
    let old = try #require(UserDefaults(suiteName: upgraded))
    defer { TestDefaults.remove(upgraded) }
    old.set("0.7.1", forKey: Prefs.lastSeenVersion)
    Feature.seedNewInstall(old, domainName: upgraded)
    #expect(old.persistentDomain(forName: upgraded)?.keys.sorted() == [Prefs.lastSeenVersion])
    // 0.7.1 开过引导、没走完（看过哪一版还空着）：也算升级上来的
    old.removeObject(forKey: Prefs.lastSeenVersion)
    old.set(1, forKey: Prefs.onboardingScreen)
    Feature.seedNewInstall(old, domainName: upgraded)
    #expect(old.persistentDomain(forName: upgraded)?.keys.sorted() == [Prefs.onboardingScreen])
  }

  /// 启动台原来的总开关（launchpadEnabled，没发布过）挪进功能开关一次：只在新键没存过时搬，旧键都删
  @Test func migratesLaunchpadSwitch() throws {
    let suite = TestDefaults.name("kitty-test")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    let key = Feature.launchpad.prefsKey
    Prefs.migrate(defaults, domainName: suite)
    #expect(defaults.persistentDomain(forName: suite)?[key] == nil)

    defaults.set(false, forKey: Prefs.launchpadEnabledLegacy)
    Prefs.migrate(defaults, domainName: suite)
    #expect(defaults.object(forKey: key) as? Bool == false)
    #expect(defaults.object(forKey: Prefs.launchpadEnabledLegacy) == nil)

    // 新键已经有值：旧键只删不搬
    defaults.set(true, forKey: key)
    defaults.set(false, forKey: Prefs.launchpadEnabledLegacy)
    Prefs.migrate(defaults, domainName: suite)
    #expect(defaults.object(forKey: key) as? Bool == true)
    #expect(defaults.object(forKey: Prefs.launchpadEnabledLegacy) == nil)
  }

  /// 开关注册了默认值（跟着导出的「设置」一类走），默认开；程序坞预览默认关（拍板 A3），访达右键默认关（2026-11-08 拍板 D2），
  /// 新做的插件默认不添加（2026-11-12 拍板 A1）；2026-11-13 从功能转过来的插件照旧用原来的默认值、刘海岛默认添加着（P2：
  /// 没拨过开关的老用户升级上来便签、提醒、点刘海都还在，0.8.x 导出的文件里没有这一项也不会把它们关掉）
  @Test func switchesAreExportedSettings() {
    #expect(
      Feature.allCases.filter { !$0.defaultOn } == [
        .dockPreview, .finderMenu, .keepAwake, .bluetoothSnooze, .smoothScroll, .appShortcuts,
        .keyRemapping, .trackpadGestures, .transcribe, .menuBarTidy, .windowLayout,
      ])
    #expect(
      [Feature.notes, .reminders, .statusScreen, .launchpad, .island].allSatisfy {
        $0.isPlugin && $0.defaultOn
      })
    #expect(
      Feature.allCases.filter(\.isPlugin).allSatisfy {
        $0.pluginBackground != nil && !$0.pluginWords.isEmpty
      })
    for feature in Feature.allCases {
      #expect(Prefs.defaults[feature.prefsKey] as? Bool == feature.defaultOn)
      #expect(SettingsArchive.kinds[feature.prefsKey] != nil)
    }
  }

  /// 插件（2026-11-12 拍板 A1 A3）：「功能」列表、引导、主界面不列；新装第一次启动也明写成不添加；没添加的插件页不进侧栏和搜索
  @Test func pluginsStayOutUntilAdded() throws {
    #expect(!Feature.listed.contains { $0.isPlugin })
    #expect(
      Feature.listed.count + Feature.plugins.count == Feature.allCases.filter(\.isAvailable).count)
    let suite = TestDefaults.name("kitty-test-plugins")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    Feature.seedNewInstall(defaults, domainName: suite)
    // 新装一个插件都没添加（转过来的、刘海岛也是）
    for plugin in Feature.plugins {
      #expect(defaults.object(forKey: plugin.prefsKey) as? Bool == false, "\(plugin)")
    }
    // 功能剩核心五个（2026-11-13 插件化 P1；2026-12-05 分出来的片段 2026-12-21 起是插件）
    #expect(
      Feature.allCases.filter { !$0.isPlugin } == [
        .clipboard, .launcher, .translate, .screenshot, .record,
      ])
    // 片段升级上来没拨过的照旧开着（默认值不变，不迁移）
    #expect(Feature.snippets.isPlugin && Feature.snippets.defaultOn)
    // 搜插件的名字：没添加时落到「全部插件」、描出它那一行（插件页改版 A4），添加了停在它自己那页
    #expect(SettingsPage.page(for: "保持唤醒", current: .about, hidden: [.keepAwake]) == .plugins)
    #expect(SettingsPage.page(for: "防息屏", current: .about, hidden: [.keepAwake]) == .plugins)
    #expect(SettingsPage.hiddenPlugin(matching: "防息屏", hidden: [.keepAwake]) == .keepAwake)
    #expect(SettingsPage.hiddenPlugin(matching: "防息屏", hidden: []) == nil)
    #expect(SettingsPage.hiddenPlugin(matching: " ", hidden: [.keepAwake]) == nil)
    #expect(SettingsPage.page(for: "插件", current: .about) == .plugins)
    // 搜的是「全部插件」自己的词不描行（保持唤醒的关键词里也有「插件」）；这台用不了的插件不算（列表里没有它那一行）
    #expect(SettingsPage.hiddenPlugin(matching: "插件", hidden: [.keepAwake]) == nil)
    for page in SettingsPage.allCases
    where page.feature.map({ $0.isPlugin && !$0.isAvailable }) == true {
      #expect(SettingsPage.hiddenPlugin(matching: page.title, hidden: [page]) == nil, "\(page)")
    }
    #expect(SettingsPage.page(for: "保持唤醒", current: .about) == .keepAwake)
    // 添加了之后搜它的词停在它自己那页，不落到「全部插件」
    #expect(SettingsPage.matching("访达右键", hidden: []) == [.finderMenu])
    #expect(SettingsPage.finderMenu.sidebarPage == .plugins)
    #expect(SettingsPage.page(for: "防息屏", current: .about) == .keepAwake)
    #expect(SettingsPage.matching("防息屏", hidden: []) == [.keepAwake])
    #expect(SettingsPage.keepAwake.sidebarPage == .plugins)
  }
}
