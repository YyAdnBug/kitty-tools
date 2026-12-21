// 设置项登记表（设置改版 S7 S8，2026-11-18，规格 macos/build/research/settings-redesign-2026-11-18/SPEC.md §1.7–1.9）：
// 设置里的每一行登记一项——在哪一页、标题（和页面上同一个字面量，目录里是同一个 key）、额外的搜索词、读写哪些偏好键。
// 侧栏搜索时最上面一组「设置项」列对上的行，选一项就打开那一页、滚到那一行、描一圈强调色两秒（SettingsNavigation.open）；
// 剪贴板面板、翻译浮窗这些地方的「设置…」也经它直达那一行（AppDelegate.showSettings(_:)）。
// 视图上每一行挂 `.settingsAnchor(.x)`，每张分组表单外面挂 `.settingsScrollTarget()`；单测（SettingsIndexTests）读源码查每一项
// 都挂了、只挂了一次。新加一行设置就在这里加一项、写明它的演示（demo）、在那一行挂上锚。

import SwiftUI

/// 一行设置的演示（2026-12-16「设置的演示」D6，mac-whisker/settings.md）：
/// 每一行在登记表里写明它的演示方式（2026-12-17 起全部配齐，原来逐行销账的那份名单和「待补」这一种已删）。
/// 新加一行必须同时给真实演示；单测（SettingsDemosTests）查标识非空、不配图的只许下面两类。
enum SettingsDemo: Hashable {
  /// 行右边的缩略图或整行大卡（ThumbnailRow / AppearancePicker / AccentPicker 等）
  case thumbnail(String)
  /// 行上面的悬停预览（PreviewStage，只剩通用「高级…」的挤压弹开）演哪一段
  case preview(PreviewScene)
  /// 行内实时预览（如翻译字号真卡片、识字接换行前后对照）
  case inline(String)
  /// 「高级…」表单或详情页里行尾 ⓘ 弹出框内的小舞台演示（D7）
  case infoPopover(String)
  /// 右边演示窗格里那张卡（2026-12-18，SettingsDemoPane.swift）：停在这一行上卡片挪过来、指它管的那一块。
  /// 页面外面和它推进的子页上的行都是它；「高级…」表单里的用 ⓘ（表单盖着页面，看不到窗格）
  case pane(String)
  /// 不配图（D2 仅允许两类：连接信息填空、列表搜索框；当前登记表 301 行全配图）
  case exempt(ExemptReason)

  var isPane: Bool {
    if case .pane = self { true } else { false }
  }

  enum ExemptReason: String, CaseIterable, Hashable {
    /// 地址、密钥、密码、用户名、区域、HID 编号这类要填的连接信息
    case connectionField
    /// 列表上面的搜索框
    case listSearch
  }
}

enum SettingsItem: String, CaseIterable, Identifiable {
  // 通用
  case generalFeatures = "general.features"
  case generalPlugins = "general.plugins"
  case generalLanguage = "general.language"
  case generalAppearance = "general.appearance"
  case generalAccent = "general.accent"
  case generalSqueeze = "general.squeeze"
  case generalHaptics = "general.haptics"
  case generalMenuBarIcon = "general.menuBarIcon"
  case generalIconStyle = "general.iconStyle"
  case generalHomeClick = "general.homeClick"
  case generalHomeGrouped = "general.homeGrouped"
  case generalHomeTiles = "general.homeTiles"
  case generalDockIcon = "general.dockIcon"
  case generalLogin = "general.login"
  case generalNoticeLength = "general.noticeLength"
  case generalHidesInFullScreen = "general.hidesInFullScreen"
  case generalHidesFromCapture = "general.hidesFromCapture"
  case generalExternalNotices = "general.externalNotices"
  case generalExternalSound = "general.externalSound"
  case generalExternalFormat = "general.externalFormat"
  case generalAccessibility = "general.accessibility"
  case generalScreenRecording = "general.screenRecording"
  case generalMicrophone = "general.microphone"
  case generalClipboardAccess = "general.clipboardAccess"
  case generalSync = "general.sync"
  case generalSyncPeers = "general.syncPeers"
  case generalTransfer = "general.transfer"
  case generalBackup = "general.backup"
  case generalRestore = "general.restore"
  case generalMirror = "general.mirror"
  case generalDataFolder = "general.dataFolder"
  // 剪贴板
  case clipboardRetention = "clipboard.retention"
  case clipboardImageBudget = "clipboard.imageBudget"
  case clipboardImageUsage = "clipboard.imageUsage"
  case clipboardLens = "clipboard.lens"
  case clipboardImageRows = "clipboard.imageRows"
  case clipboardLinkPreview = "clipboard.linkPreview"
  case clipboardPasteOnClick = "clipboard.pasteOnClick"
  case clipboardStyle = "clipboard.style"
  case clipboardPanelPosition = "clipboard.panelPosition"
  case clipboardListTabs = "clipboard.listTabs"
  case clipboardPanelSize = "clipboard.panelSize"
  case clipboardPastePlain = "clipboard.pastePlain"
  case clipboardOCR = "clipboard.ocr"
  case clipboardBlockSensitive = "clipboard.blockSensitive"
  case clipboardAutoClear = "clipboard.autoClear"
  case clipboardClearNow = "clipboard.clearNow"
  case clipboardExcludedApps = "clipboard.excludedApps"
  // 片段（2026-12-05 从剪贴板页挪过来）
  case snippetsExpand = "snippets.expand"
  case snippetsExcluded = "snippets.excluded"
  // 启动器
  case launcherRomanInput = "launcher.romanInput"
  case launcherPanelPosition = "launcher.panelPosition"
  case launcherPanelSize = "launcher.panelSize"
  case launcherKeys = "launcher.keys"
  case launcherAppAliases = "launcher.appAliases"
  case launcherFileSearch = "launcher.fileSearch"
  case launcherBrowsers = "launcher.browsers"
  case launcherWebSearch = "launcher.webSearch"
  case launcherScripts = "launcher.scripts"
  case launcherScriptsEnabled = "launcher.scriptsEnabled"
  case launcherScriptsGuide = "launcher.scriptsGuide"
  case launcherScriptsAI = "launcher.scriptsAI"
  case launcherScriptsFolder = "launcher.scriptsFolder"
  case launcherScriptsOtherFolders = "launcher.scriptsOtherFolders"
  case launcherScriptsImport = "launcher.scriptsImport"
  case launcherCommands = "launcher.commands"
  case launcherShortcuts = "launcher.shortcuts"
  case launcherFrequent = "launcher.frequent"
  case launcherClearUsage = "launcher.clearUsage"
  // 翻译
  case translateFirst = "translate.first"
  case translateSecond = "translate.second"
  case translateFontScale = "translate.fontScale"
  case translateSystemDictionary = "translate.systemDictionary"
  case translateWordMode = "translate.wordMode"
  case translateDictionaryApp = "translate.dictionaryApp"
  case translatePronunciation = "translate.pronunciation"
  case translateSpeechSpeed = "translate.speechSpeed"
  case translatePanelPosition = "translate.panelPosition"
  case translatePanelSize = "translate.panelSize"
  case translateRemoveNewlines = "translate.removeNewlines"
  case translateCopyToTranslate = "translate.copyToTranslate"
  case translateAutoCopy = "translate.autoCopy"
  case translateOverlay = "translate.overlay"
  case translateCopyRecognized = "translate.copyRecognized"
  case translateHistory = "translate.history"
  case translateHistoryLimit = "translate.historyLimit"
  case translateHistoryExport = "translate.historyExport"
  case translateKeys = "translate.keys"
  case translateServices = "translate.services"
  // 截图
  case screenshotSaveFolder = "screenshot.saveFolder"
  case screenshotCopyAs = "screenshot.copyAs"
  case screenshotCorners = "screenshot.corners"
  case screenshotPicksText = "screenshot.picksText"
  case screenshotShutter = "screenshot.shutter"
  case screenshotCursor = "screenshot.cursor"
  case screenshotHideDesktop = "screenshot.hideDesktop"
  case screenshotJPEG = "screenshot.jpeg"
  case screenshotOneX = "screenshot.oneX"
  case screenshotWindowShadow = "screenshot.windowShadow"
  case screenshotDelay = "screenshot.delay"
  case screenshotHistory = "screenshot.history"
  case screenshotHistoryDays = "screenshot.historyDays"
  case screenshotHistorySize = "screenshot.historySize"
  case screenshotHistoryOpen = "screenshot.historyOpen"
  case screenshotHistoryClear = "screenshot.historyClear"
  case screenshotUploadService = "screenshot.uploadService"
  case screenshotUploadAuto = "screenshot.uploadAuto"
  case screenshotUploadFormat = "screenshot.uploadFormat"
  case screenshotHint = "screenshot.hint"
  case screenshotLoupe = "screenshot.loupe"
  case screenshotToolbar = "screenshot.toolbar"
  case screenshotKeepsColors = "screenshot.keepsColors"
  case screenshotPointerScreen = "screenshot.pointerScreen"
  case screenshotElements = "screenshot.elements"
  case screenshotPlacement = "screenshot.placement"
  case screenshotClotheslineReveal = "screenshot.clotheslineReveal"
  case screenshotClotheslineDelay = "screenshot.clotheslineDelay"
  case screenshotPinText = "screenshot.pinText"
  case screenshotJoinLines = "screenshot.joinLines"
  case screenshotReleaseOCR = "screenshot.releaseOCR"
  case screenshotKeys = "screenshot.keys"
  case screenshotEditKeys = "screenshot.editKeys"
  // 录制
  case recordSaveFolder = "record.saveFolder"
  case recordFrameRate = "record.frameRate"
  case recordSharpness = "record.sharpness"
  case recordCodec = "record.codec"
  case recordCountdown = "record.countdown"
  case recordCursor = "record.cursor"
  case recordMicrophone = "record.microphone"
  case recordKeysShown = "record.keysShown"
  case recordAudioSource = "record.audioSource"
  case recordStartsImmediately = "record.startsImmediately"
  case recordKeys = "record.keys"
  // 便签
  case notesFontSize = "notes.fontSize"
  case notesLineSpacing = "notes.lineSpacing"
  case notesMarkdown = "notes.markdown"
  case notesDeck = "notes.deck"
  case notesDeckEdge = "notes.deckEdge"
  case notesDeckDisplay = "notes.deckDisplay"
  case notesDeckStyle = "notes.deckStyle"
  case notesDeckSize = "notes.deckSize"
  case notesDeckSense = "notes.deckSense"
  case notesDeckAlwaysFanned = "notes.deckAlwaysFanned"
  case notesDeckHidesPill = "notes.deckHidesPill"
  case notesDeckPreview = "notes.deckPreview"
  case notesDeckOpensOnHover = "notes.deckOpensOnHover"
  case notesDeckOverFullScreen = "notes.deckOverFullScreen"
  case notesDeckNoteSize = "notes.deckNoteSize"
  case notesOpenAll = "notes.openAll"
  case notesKeys = "notes.keys"
  case notesExport = "notes.export"
  case notesImport = "notes.import"
  // 提醒
  case remindersList = "reminders.list"
  case remindersSnooze = "reminders.snooze"
  case remindersFocus = "reminders.focus"
  case remindersCalls = "reminders.calls"
  // 状态屏
  case statusList = "statusScreen.list"
  case statusEntersFirst = "statusScreen.entersFirst"
  case statusAnimations = "statusScreen.animations"
  case statusEmojiDownloads = "statusScreen.emojiDownloads"
  case statusExit = "statusScreen.exit"
  case statusExitHint = "statusScreen.exitHint"
  // 启动台
  case launchpadDock = "launchpad.dock"
  case launchpadSmoothPaging = "launchpad.smoothPaging"
  case launchpadKeys = "launchpad.keys"
  case launchpadColumns = "launchpad.columns"
  case launchpadRows = "launchpad.rows"
  case launchpadFrequent = "launchpad.frequent"
  case launchpadHidden = "launchpad.hidden"
  case launchpadCorner = "launchpad.corner"
  case launchpadImport = "launchpad.import"
  case launchpadReset = "launchpad.reset"
  case launchpadPinch = "launchpad.pinch"
  // 程序坞预览
  case dockPreviewDelay = "dockPreview.delay"
  case dockPreviewCmdTab = "dockPreview.cmdTab"
  case dockPreviewHover = "dockPreview.hover"
  case dockPreviewSwitcher = "dockPreview.switcher"
  case dockPreviewReplaceCmdTab = "dockPreview.replaceCmdTab"
  case dockPreviewSwitcherLook = "dockPreview.switcherLook"
  case dockPreviewSwitcherMerges = "dockPreview.switcherMerges"
  case dockPreviewSwitcherTitles = "dockPreview.switcherTitles"
  case dockPreviewSwitcherBadges = "dockPreview.switcherBadges"
  case dockPreviewSwitcherDelay = "dockPreview.switcherDelay"
  case dockPreviewSwitcherPreview = "dockPreview.switcherPreview"
  case dockPreviewSwitcherSize = "dockPreview.switcherSize"
  case dockPreviewSwitcherScreen = "dockPreview.switcherScreen"
  case dockPreviewSwitcherRelease = "dockPreview.switcherRelease"
  case dockPreviewSwitcherOrder = "dockPreview.switcherOrder"
  case dockPreviewSwitcherSpaces = "dockPreview.switcherSpaces"
  case dockPreviewSwitcherScreens = "dockPreview.switcherScreens"
  case dockPreviewSwitcherTucked = "dockPreview.switcherTucked"
  case dockPreviewSwitcherWindowless = "dockPreview.switcherWindowless"
  case dockPreviewSwitcherExcluded = "dockPreview.switcherExcluded"
  case dockPreviewClickHide = "dockPreview.clickHide"
  case dockPreviewClickStyle = "dockPreview.clickStyle"
  case dockPreviewClickMultiple = "dockPreview.clickMultiple"
  // 访达右键：「右键菜单」一组登记一项（每一项那一行是 FinderMenuItem 排出来的）
  case finderMenu = "finderMenu.menu"
  case finderItems = "finderMenu.items"
  case finderIcons = "finderMenu.icons"
  case finderCompressSkip = "finderMenu.compressSkip"
  case finderFolders = "finderMenu.folders"
  case finderOpenWith = "finderMenu.openWith"
  case finderNewFile = "finderMenu.newFile"
  case finderKeys = "finderMenu.keys"
  case finderTrashAfterExtract = "finderMenu.trashAfterExtract"
  // 保持唤醒
  case keepAwakeNow = "keepAwake.now"
  case keepAwakeDisplay = "keepAwake.display"
  case keepAwakeSchedule = "keepAwake.schedule"
  case keepAwakeApps = "keepAwake.apps"
  case keepAwakeStopOnLock = "keepAwake.stopOnLock"
  case keepAwakeLowBattery = "keepAwake.lowBattery"
  case transcribeLanguage = "transcribe.language"
  case transcribeOpen = "transcribe.open"
  case transcribeGlossary = "transcribe.glossary"
  case transcribeLive = "transcribe.live"
  case transcribeHoldToTalk = "transcribe.holdToTalk"
  case transcribeHoldKey = "transcribe.holdKey"
  case transcribeLiveCorrect = "transcribe.liveCorrect"
  // 睡眠关蓝牙
  case bluetoothLidOnly = "bluetoothSnooze.lidOnly"
  case bluetoothReopen = "bluetoothSnooze.reopen"
  // 平滑滚动
  case smoothStrength = "smoothScroll.strength"
  case smoothDistance = "smoothScroll.distance"
  case smoothAcceleration = "smoothScroll.acceleration"
  case smoothHorizontal = "smoothScroll.horizontal"
  case smoothOptionKey = "smoothScroll.optionKey"
  case smoothControlKey = "smoothScroll.controlKey"
  case smoothReverseVertical = "smoothScroll.reverseVertical"
  case smoothReverseHorizontal = "smoothScroll.reverseHorizontal"
  case smoothExcluded = "smoothScroll.excluded"
  case smoothEdges = "smoothScroll.edges"
  // App 快捷键
  case appShortcutsHold = "appShortcuts.hold"
  case appShortcutsKey = "appShortcuts.key"
  case appShortcutsDelay = "appShortcuts.delay"
  case menuBarTidyApps = "menuBarTidy.apps"
  case menuBarTidyNewApps = "menuBarTidy.newApps"
  case menuBarTidyRehide = "menuBarTidy.rehide"
  case menuBarTidyCollapseOnSwitch = "menuBarTidy.collapseOnSwitch"
  case menuBarTidyChevron = "menuBarTidy.chevron"
  case menuBarTidyCaptureExpands = "menuBarTidy.captureExpands"
  case menuBarTidyReset = "menuBarTidy.reset"
  case menuBarTidyClick = "menuBarTidy.click"
  case menuBarTidyGrid = "menuBarTidy.grid"
  case menuBarTidyPanelPlace = "menuBarTidy.panelPlace"
  case menuBarTidyHover = "menuBarTidy.hover"
  case menuBarTidyHoverDelay = "menuBarTidy.hoverDelay"
  case menuBarTidyAlwaysHidden = "menuBarTidy.alwaysHidden"
  case menuBarTidyClickEmpty = "menuBarTidy.clickEmpty"
  case menuBarTidyScroll = "menuBarTidy.scroll"
  case menuBarTidySystemRelease = "menuBarTidy.systemRelease"
  case menuBarTidyRemembersMenus = "menuBarTidy.remembersMenus"
  case menuBarTidyShowNewApps = "menuBarTidy.showNewApps"
  case menuBarTidyProfiles = "menuBarTidy.profiles"
  case menuBarTidyPresent = "menuBarTidy.present"
  case menuBarTidyPresentAuto = "menuBarTidy.presentAuto"
  case menuBarTidySpacing = "menuBarTidy.spacing"
  case menuBarTidyEngine = "menuBarTidy.engine"
  // 窗口布局（2026-12-19）：页上只有「快捷键 ›」那一行（录制框在快捷键页）
  case windowLayoutHotKeys = "windowLayout.hotKeys"
  case islandMenuBarIcons = "island.menuBarIcons"
  case keyRemappingKeyboard = "keyRemapping.keyboard"
  // 触控板手势（一组一项：每行是同一个偏好里的一种）
  case trackpadThreeFingers = "trackpadGestures.three"
  case trackpadFourFingers = "trackpadGestures.four"
  case trackpadFiveFingers = "trackpadGestures.five"
  case trackpadCorners = "trackpadGestures.corners"
  case trackpadEdges = "trackpadGestures.edges"
  case trackpadEdgeStep = "trackpadGestures.edgeStep"
  case trackpadEdgeHaptics = "trackpadGestures.edgeHaptics"
  case trackpadEdgeFine = "trackpadGestures.edgeFine"
  case trackpadEdgeSlots = "trackpadGestures.edgeSlots"
  // 刘海岛
  case islandNowPlaying = "island.nowPlaying"
  case islandTrackPeek = "island.trackPeek"
  case islandMediaColor = "island.mediaColor"
  case islandMusicFavorite = "island.musicFavorite"
  case islandHidesWhenActive = "island.hidesWhenActive"
  case islandNextEvent = "island.nextEvent"
  case islandEventChime = "island.eventChime"
  case islandNextEventLead = "island.nextEventLead"
  case islandEventAlert = "island.eventAlert"
  case islandHourlyChime = "island.hourlyChime"
  case islandCalendar = "island.calendar"
  case islandCalendarDots = "island.calendarDots"
  case islandCalendarColors = "island.calendarColors"
  case islandShowDeclined = "island.showDeclined"
  case islandKeyLevels = "island.keyLevels"
  case islandLevelStay = "island.levelStay"
  case islandLevelAccent = "island.levelAccent"
  case islandLevelPercent = "island.levelPercent"
  case islandFocus = "island.focus"
  case islandFocusPinned = "island.focusPinned"
  case islandFocusSleepSound = "island.focusSleepSound"
  case islandFocusWaveform = "island.focusWaveform"
  case islandFocusQuiet = "island.focusQuiet"
  case islandActions = "island.actions"
  case islandShowsHistory = "island.showsHistory"
  case islandShelf = "island.shelf"
  case islandDisplay = "island.display"
  case islandIdleNotch = "island.idleNotch"
  case islandNotchClicks = "island.notchClicks"
  case islandHoverExpands = "island.hoverExpands"
  case islandHoverDelay = "island.hoverDelay"
  case islandHaptics = "island.haptics"
  case islandBlur = "island.blur"
  case islandOutlined = "island.outlined"
  case islandNoticePower = "island.noticePower"
  case islandNoticeBattery = "island.noticeBattery"
  case islandNoticeHeadphones = "island.noticeHeadphones"
  case islandNoticeNetwork = "island.noticeNetwork"
  case islandNoticeLowPower = "island.noticeLowPower"
  // 快捷键、关于
  case hotkeysShotTools = "hotkeys.shotTools"
  case hotkeysShotOutput = "hotkeys.shotOutput"
  case hotkeysPanels = "hotkeys.panels"
  case hotkeysBlocked = "hotkeys.blocked"
  case hotkeysSecureInput = "hotkeys.secureInput"
  case hotkeysMouse = "hotkeys.mouse"
  case aboutAutoCheck = "about.autoCheck"
  case aboutInstallOnQuit = "about.installOnQuit"
  case aboutEarlyAccess = "about.earlyAccess"

  var id: String { rawValue }

  /// 一项登记了什么
  struct Info {
    let page: SettingsPage
    /// 和页面上那一行同一个字面量（目录里同一个 key：英文现成）
    let title: LocalizedStringResource
    /// 标题之外还认的词（逗号隔开；英文给英文界面里的叫法）
    let keywords: LocalizedStringResource?
    /// 这一行读写的偏好键（恢复默认用；按钮、状态行、用户自己攒的列表空着）
    let keys: [String]
    /// 在页里哪儿：外面、哪个子页、「高级…」表单
    let place: Place
    /// 这一行的演示（D6，不给默认值：新加一行必须明写）
    let demo: SettingsDemo
  }

  /// 一行在页里的位置（设置改版 S1）
  enum Place: Hashable {
    case page
    case subpage(SettingsSubpage)
    case advanced
  }

  /// 有搜索词的一项。title、keywords 经参数传进来：switch 的每个分支都抽得进目录（TRANSLATION.md 二）
  private static func row(
    _ page: SettingsPage, _ title: LocalizedStringResource, _ keywords: LocalizedStringResource,
    keys: [String] = [], place: Place = .page, demo: SettingsDemo
  ) -> Info {
    Info(page: page, title: title, keywords: keywords, keys: keys, place: place, demo: demo)
  }

  /// 只靠标题就找得到的一项
  private static func row(
    _ page: SettingsPage, _ title: LocalizedStringResource, keys: [String] = [],
    place: Place = .page, demo: SettingsDemo
  ) -> Info {
    Info(page: page, title: title, keywords: nil, keys: keys, place: place, demo: demo)
  }

  // swift-format-ignore: 一项一行，排成表好对着页面看
  var info: Info {
    switch self {
    case .generalFeatures:
      Self.row(
        .general, "功能",
        LocalizedStringResource("search.general.features", defaultValue: "模块,关闭,停用,启用"),
        demo: .pane("general.features"))
    case .generalPlugins:
      Self.row(
        .general, "插件", LocalizedStringResource("search.general.plugins", defaultValue: "扩展,添加"),
        demo: .pane("general.plugins"))
    case .generalLanguage:
      Self.row(
        .general, GeneralTab.languageLabel,
        LocalizedStringResource("search.general.language", defaultValue: "英文,中文,English,界面语言"),
        demo: .pane("general.language"))
    case .generalAppearance:
      Self.row(
        .general, "外观",
        LocalizedStringResource("search.general.appearance", defaultValue: "浅色,深色,暗黑,主题"),
        keys: [Prefs.appearance], demo: .pane("general.appearance"))
    case .generalAccent:
      Self.row(
        .general, "强调色", LocalizedStringResource("search.general.accent", defaultValue: "主题色,颜色"),
        keys: [Prefs.accent], demo: .pane("general.accent"))
    case .generalSqueeze:
      Self.row(
        .general, "呼出面板时挤压弹开",
        LocalizedStringResource("search.general.squeeze", defaultValue: "挤压,弹开,动画,动效"),
        keys: [Prefs.panelSqueezeEntrance], place: .advanced, demo: .preview(.squeeze))
    case .generalHaptics:
      Self.row(
        .general, "触控板触感",
        LocalizedStringResource("search.general.haptics", defaultValue: "触感,震动,吸附,对齐"),
        keys: [Prefs.haptics], place: .advanced, demo: .infoPopover("general.haptics"))
    case .generalMenuBarIcon:
      Self.row(
        .general, "在菜单栏显示图标",
        LocalizedStringResource(
          "search.general.menuBarIcon", defaultValue: "菜单栏,状态栏,隐藏图标,菜单栏图标,藏起图标"),
        keys: [Prefs.statusItemVisible], place: .subpage(.generalMenuBar),
        demo: .pane("general.menuBar.icon"))
    case .generalIconStyle:
      Self.row(
        .general, "图标样式",
        LocalizedStringResource(
          "search.general.iconStyle", defaultValue: "菜单栏图标,彩色,单色,灰色,黑白,剪影,图标颜色"),
        keys: [Prefs.statusItemStyle], place: .subpage(.generalMenuBar),
        demo: .pane("general.menuBar.iconStyle"))
    case .generalHomeClick:
      // 2026-12-19 用户把主界面的格子一个个全关了、左键还开出一块空面板，问「设置里面是否添加一个一键关闭的按钮」：原话补进搜索词
      Self.row(
        .general, "左键点图标",
        LocalizedStringResource(
          "search.general.homeClick",
          defaultValue: "主界面,左键,左键菜单,弹出菜单,菜单栏图标,点图标,关闭主界面,不要主界面,一键关闭,空面板"),
        keys: [Prefs.homeOnLeftClick], place: .subpage(.generalMenuBar),
        demo: .pane("general.menuBar.homeClick"))
    case .generalHomeGrouped:
      Self.row(
        .general, "按功能分组",
        LocalizedStringResource("search.general.homeGrouped", defaultValue: "主界面,分组,分节"),
        keys: [Prefs.homeGrouped], place: .subpage(.generalMenuBar),
        demo: .pane("general.menuBar.grouped"))
    case .generalHomeTiles:
      Self.row(
        .general, "主界面里的格子",
        LocalizedStringResource("search.general.homeTiles", defaultValue: "主界面,隐藏,排序,顺序,左键"),
        // 放进来的启动器命令（Prefs.homeCommands）是用户攒的，恢复默认只管顺序和隐藏、不拿掉它们（第七轮体检 U2）
        keys: [Prefs.homeOrder, Prefs.homeHidden],
        place: .subpage(.generalMenuBar), demo: .pane("general.menuBar.tiles"))
    case .generalDockIcon:
      // 2026-12-10 有人在 macOS 26.6.2 上问「关闭设置窗口，dock 的图标不消失」：原话补进搜索词、挪出「高级…」
      Self.row(
        .general, "在程序坞显示图标",
        LocalizedStringResource(
          "search.general.dockIcon", defaultValue: "程序坞,Dock,Dock图标,程序坞图标,图标不消失,图标一直在,关闭设置窗口"),
        keys: [Prefs.dockIconOnTahoe], demo: .pane("general.dockIcon"))
    case .generalLogin:
      Self.row(
        .general, "登录时自动打开",
        LocalizedStringResource("search.general.login", defaultValue: "开机,登录,自启,登录项"),
        demo: .pane("general.login"))
    // 「提示」三行（产品体检 D4，2026-11-27 从 刘海岛 › 高级 挪来，偏好键不变）
    case .generalNoticeLength:
      Self.row(
        .general, "提示停多久",
        LocalizedStringResource("search.general.noticeLength", defaultValue: "提示,刘海岛,停留"),
        keys: [Prefs.islandNoticeLength], demo: .pane("general.noticeLength"))
    case .generalHidesInFullScreen:
      Self.row(
        .general, "全屏时藏起来",
        LocalizedStringResource("search.general.hidesInFullScreen", defaultValue: "全屏,提示,刘海岛"),
        keys: [Prefs.islandHidesInFullScreen], demo: .pane("general.hidesInFullScreen"))
    case .generalHidesFromCapture:
      Self.row(
        .general, "截图、录屏时藏起来",
        LocalizedStringResource("search.general.hidesFromCapture", defaultValue: "截图,录屏,提示,刘海岛"),
        keys: [Prefs.islandHidesFromCapture], demo: .pane("general.hidesFromCapture"))
    // 其他 App 发来的提示（issue #78）：开关和名单是这台 Mac 自己的、不注册默认值，所以不登记键
    case .generalExternalNotices:
      Self.row(
        .general, "接收其他 App 发来的提示",
        LocalizedStringResource(
          "search.general.externalNotices",
          defaultValue: "刘海岛,通知,推送,外部,脚本,AI,钩子,hooks,网址,kittytools"),
        place: .subpage(.generalExternal), demo: .pane("general.external.receive"))
    case .generalExternalSound:
      Self.row(
        .general, "提示音",
        LocalizedStringResource(
          "search.general.externalSound", defaultValue: "声音,铃声,sound,外部推送"),
        place: .subpage(.generalExternal), demo: .pane("general.external.sound"))
    case .generalExternalFormat:
      Self.row(
        .general, "怎么发",
        LocalizedStringResource(
          "search.general.externalFormat",
          defaultValue: "网址,格式,例子,notify,url scheme,open,Claude Code,Codex,hooks,快捷指令,脚本"),
        place: .subpage(.generalExternal), demo: .pane("general.external.format"))
    case .generalAccessibility:
      Self.row(
        .general, "辅助功能",
        LocalizedStringResource("search.general.accessibility", defaultValue: "权限,授权"),
        place: .subpage(.generalPermissions), demo: .pane("general.permissions.accessibility"))
    case .generalScreenRecording:
      Self.row(
        .general, "屏幕录制",
        LocalizedStringResource("search.general.screenRecording", defaultValue: "权限,授权"),
        place: .subpage(.generalPermissions), demo: .pane("general.permissions.screenRecording"))
    case .generalMicrophone:
      Self.row(
        .general, "麦克风",
        LocalizedStringResource("search.general.microphone", defaultValue: "权限,授权"),
        place: .subpage(.generalPermissions), demo: .pane("general.permissions.microphone"))
    case .generalClipboardAccess:
      Self.row(
        .general, "剪贴板访问",
        LocalizedStringResource("search.general.clipboardAccess", defaultValue: "权限,隐私,从其他 App 粘贴"),
        place: .subpage(.generalPermissions), demo: .pane("general.permissions.clipboard"))
    case .generalSync:
      Self.row(
        .general, "同步",
        LocalizedStringResource("search.general.sync", defaultValue: "iCloud,云盘,WebDAV,服务器,多台,另一台"),
        place: .subpage(.generalSync), demo: .pane("general.sync"))
    case .generalSyncPeers:
      Self.row(
        .general, "其他电脑",
        LocalizedStringResource("search.general.syncPeers", defaultValue: "同步,另一台,Mac,电脑"),
        place: .subpage(.generalSync), demo: .pane("general.sync.peers"))
    case .generalTransfer:
      Self.row(
        .general, "设置与数据",
        LocalizedStringResource("search.general.transfer", defaultValue: "导出,导入,迁移,换电脑,配置"),
        place: .subpage(.generalBackup), demo: .pane("general.backup.transfer"))
    case .generalBackup:
      Self.row(
        .general, "每天自动备份", LocalizedStringResource("search.general.backup", defaultValue: "备份"),
        place: .subpage(.generalBackup), demo: .pane("general.backup.daily"))
    case .generalRestore:
      Self.row(
        .general, "已有的备份",
        LocalizedStringResource("search.general.restore", defaultValue: "从备份恢复,恢复"),
        place: .subpage(.generalBackup), demo: .pane("general.backup.restore"))
    case .generalMirror:
      Self.row(
        .general, "另存一份到",
        LocalizedStringResource("search.general.mirror", defaultValue: "备份,文件夹,云盘"),
        place: .subpage(.generalBackup), demo: .pane("general.backup.mirror"))
    case .generalDataFolder:
      Self.row(
        .general, "数据目录",
        LocalizedStringResource("search.general.dataFolder", defaultValue: "数据,访达,文件夹"),
        place: .advanced, demo: .infoPopover("general.dataFolder"))
    case .clipboardRetention:
      Self.row(
        .clipboard, "保留普通历史",
        LocalizedStringResource("search.clipboard.retention", defaultValue: "历史,天数,保留,永久"),
        keys: [Prefs.clipboardRetentionDays], demo: .pane("clipboard.retention"))
    case .clipboardImageBudget:
      Self.row(
        .clipboard, "图片最多占用",
        LocalizedStringResource("search.clipboard.imageBudget", defaultValue: "图片,占用,空间"),
        keys: [Prefs.clipboardImageBudgetMB], demo: .pane("clipboard.imageBudget"))
    case .clipboardImageUsage: Self.row(.clipboard, "图片当前占用", demo: .pane("clipboard.imageUsage"))
    case .clipboardLens:
      Self.row(
        .clipboard, "选中时原地展开预览",
        LocalizedStringResource("search.clipboard.lens", defaultValue: "透镜,预览"),
        keys: [Prefs.clipboardShowPreview], demo: .pane("clipboard.lens"))
    case .clipboardImageRows:
      Self.row(
        .clipboard, "列表里直接显示图片",
        LocalizedStringResource("search.clipboard.imageRows", defaultValue: "图片,缩略图,预览,大图"),
        keys: [Prefs.clipboardImageRows], demo: .pane("clipboard.imageRows"))
    case .clipboardLinkPreview:
      Self.row(
        .clipboard, "链接显示网页标题和图片",
        LocalizedStringResource("search.clipboard.linkPreview", defaultValue: "链接,网页,标题"),
        keys: [Prefs.clipboardLinkPreview], demo: .pane("clipboard.linkPreview"))
    case .clipboardPasteOnClick:
      Self.row(
        .clipboard, "单击条目直接粘贴",
        LocalizedStringResource("search.clipboard.pasteOnClick", defaultValue: "单击,双击,点击"),
        keys: [Prefs.clipboardPasteOnClick], demo: .pane("clipboard.pasteOnClick"))
    case .clipboardStyle:
      Self.row(
        .clipboard, "面板样式",
        LocalizedStringResource(
          "search.clipboard.style", defaultValue: "样式,卡片,横排,底部,列表,面板样式,一屏显示更多"),
        keys: [Prefs.clipboardStyle], demo: .pane("clipboard.style"))
    case .clipboardPanelPosition:
      Self.row(
        .clipboard, "面板位置",
        LocalizedStringResource(
          "search.clipboard.panelPosition", defaultValue: "位置,跟随鼠标,上次位置,屏幕上方"),
        keys: [Prefs.clipboardPanelPosition], demo: .pane("clipboard.panelPosition"))
    case .clipboardListTabs:
      Self.row(
        .clipboard, "搜索框右边显示收藏和收藏夹",
        LocalizedStringResource(
          "search.clipboard.listTabs", defaultValue: "收藏,收藏夹,分组,标签,按钮,切换,范围,全部,片段"),
        keys: [Prefs.clipboardListTabs], demo: .pane("clipboard.listTabs"))
    case .clipboardPanelSize:
      Self.row(
        .clipboard, "面板大小",
        LocalizedStringResource("search.clipboard.panelSize", defaultValue: "宽度,行数"),
        place: .advanced, demo: .infoPopover("clipboard.panelSize"))
    case .clipboardPastePlain:
      Self.row(
        .clipboard, "默认粘贴为纯文本",
        LocalizedStringResource("search.clipboard.pastePlain", defaultValue: "纯文本,格式"),
        keys: [Prefs.clipboardPastePlain], demo: .pane("clipboard.pastePlain"))
    case .clipboardOCR:
      Self.row(
        .clipboard, "识别图片中的文字，用于搜索",
        LocalizedStringResource("search.clipboard.ocr", defaultValue: "识别,文字,OCR"),
        keys: [Prefs.clipboardImageOCR], place: .advanced, demo: .infoPopover("clipboard.ocr"))
    case .clipboardBlockSensitive:
      Self.row(
        .clipboard, "不记录疑似密钥和银行卡号",
        LocalizedStringResource("search.clipboard.blockSensitive", defaultValue: "密钥,银行卡,密码,敏感"),
        keys: [Prefs.clipboardBlockSensitive], demo: .pane("clipboard.blockSensitive"))
    case .clipboardAutoClear:
      Self.row(
        .clipboard, "自动清空普通历史",
        LocalizedStringResource(
          "search.clipboard.autoClear", defaultValue: "清空,退出,锁屏,定时清空,自动删除,清空历史"),
        keys: [Prefs.clipboardClearOnQuit, Prefs.clipboardClearOnLock],
        demo: .pane("clipboard.autoClear"))
    case .clipboardClearNow:
      Self.row(
        .clipboard, "立即清空普通历史…",
        LocalizedStringResource("search.clipboard.clearNow", defaultValue: "清空,清空历史,一键清空,全部删除"),
        demo: .pane("clipboard.clearNow"))
    case .clipboardExcludedApps:
      Self.row(
        .clipboard, "不记录这些 App 里的复制",
        LocalizedStringResource("search.clipboard.excludedApps", defaultValue: "排除,不记录"),
        demo: .pane("clipboard.excludedApps"))
    case .snippetsExpand:
      Self.row(
        .snippets, "打关键词展开片段",
        LocalizedStringResource(
          "search.clipboard.snippetExpand", defaultValue: "片段,关键词,展开,自动展开,缩写,文本扩展,文字替换"),
        keys: [Prefs.clipboardSnippetExpand], demo: .pane("snippets.expand"))
    case .snippetsExcluded:
      Self.row(
        .snippets, "在这些 App 里不展开片段",
        LocalizedStringResource("search.clipboard.snippetExcluded", defaultValue: "不展开,密码管理器,终端"),
        keys: [Prefs.clipboardSnippetExcluded], place: .advanced,
        demo: .infoPopover("snippets.excluded"))
    case .launcherRomanInput:
      Self.row(
        .launcher, "呼出时切到英文输入法",
        LocalizedStringResource("search.launcher.romanInput", defaultValue: "英文,输入法"),
        keys: [Prefs.launcherRomanInput], place: .advanced,
        demo: .infoPopover("launcher.romanInput"))
    case .launcherPanelPosition:
      Self.row(
        .launcher, "面板位置",
        LocalizedStringResource("search.launcher.panelPosition", defaultValue: "位置,跟随鼠标,上次位置,屏幕上方"),
        keys: [Prefs.launcherPanelPosition], demo: .pane("launcher.panelPosition"))
    case .launcherPanelSize:
      Self.row(
        .launcher, "面板大小",
        LocalizedStringResource("search.launcher.panelSize", defaultValue: "宽度,行数"),
        place: .advanced, demo: .infoPopover("launcher.panelSize"))
    case .launcherKeys:
      Self.row(
        .launcher, "启动器里的按键",
        LocalizedStringResource("search.launcher.keys", defaultValue: "按键,速查"),
        demo: .pane("launcher.keys"))
    case .launcherAppAliases:
      Self.row(
        .launcher, "应用别名",
        LocalizedStringResource("search.launcher.appAliases", defaultValue: "别名"),
        demo: .pane("launcher.aliases"))
    case .launcherFileSearch:
      Self.row(
        .launcher, "桌面、文稿、下载、iCloud 云盘",
        LocalizedStringResource(
          "search.launcher.fileSearch",
          defaultValue: "文件,文件搜索,搜文件,找文件,open,find,文件夹授权,默认搜文件,直接搜文件,空格开头"),
        demo: .pane("launcher.fileSearch"))
    case .launcherBrowsers:
      Self.row(
        .launcher, "浏览器书签与历史",
        LocalizedStringResource(
          "search.launcher.browsers",
          defaultValue: "书签,浏览历史,浏览器,Safari,Chrome,Edge,Arc,Brave,Firefox,完全磁盘访问"),
        keys: [Prefs.launcherBrowserBookmarks, Prefs.launcherBrowserHistory],
        demo: .pane("launcher.browsers"))
    case .launcherWebSearch:
      Self.row(
        .launcher, "网页搜索与快捷链接",
        LocalizedStringResource("search.launcher.webSearch", defaultValue: "搜索引擎,快捷链接,关键词,兜底"),
        demo: .pane("launcher.webSearch"))
    case .launcherScripts:
      Self.row(
        .launcher, "脚本命令",
        LocalizedStringResource(
          "search.launcher.scripts", defaultValue: "脚本,AI,新建脚本,工作流,workflow,自动化"),
        demo: .pane("launcher.scripts"))
    case .launcherScriptsEnabled:
      Self.row(
        .launcher, "启用脚本命令",
        LocalizedStringResource("search.launcher.scriptsEnabled", defaultValue: "脚本,脚本命令"),
        keys: [Prefs.launcherScripts], place: .subpage(.launcherScripts),
        demo: .pane("launcher.scriptsEnabled"))
    case .launcherScriptsGuide:
      Self.row(
        .launcher, "怎么写脚本",
        LocalizedStringResource("search.launcher.scriptsGuide", defaultValue: "脚本,写法,例子"),
        place: .subpage(.launcherScripts), demo: .pane("launcher.scriptsGuide"))
    case .launcherScriptsAI:
      Self.row(
        .launcher, "让 AI 来写",
        LocalizedStringResource("search.launcher.scriptsAI", defaultValue: "AI,脚本,剪贴板"),
        place: .subpage(.launcherScripts), demo: .pane("launcher.scriptsAI"))
    case .launcherScriptsFolder:
      Self.row(
        .launcher, "脚本文件夹",
        LocalizedStringResource("search.launcher.scriptsFolder", defaultValue: "脚本,新建脚本,文件夹"),
        place: .subpage(.launcherScripts), demo: .pane("launcher.scriptsFolder"))
    case .launcherScriptsOtherFolders:
      Self.row(
        .launcher, "其他文件夹",
        LocalizedStringResource(
          "search.launcher.scriptsOtherFolders", defaultValue: "脚本,iCloud,文件夹"),
        place: .subpage(.launcherScripts), demo: .pane("launcher.scriptsOtherFolders"))
    case .launcherScriptsImport:
      Self.row(
        .launcher, "把脚本文件拖到这里导入",
        LocalizedStringResource("search.launcher.scriptsImport", defaultValue: "脚本,导入,拖"),
        place: .subpage(.launcherScripts), demo: .pane("launcher.scriptsImport"))
    case .launcherCommands:
      Self.row(
        .launcher, "命令和别名",
        LocalizedStringResource("search.launcher.commands", defaultValue: "命令,别名,系统命令"),
        demo: .pane("launcher.commands"))
    case .launcherShortcuts:
      Self.row(
        .launcher, "搜索快捷指令",
        LocalizedStringResource("search.launcher.shortcuts", defaultValue: "快捷指令,Shortcuts"),
        keys: [Prefs.launcherShortcuts], demo: .pane("launcher.shortcuts"))
    case .launcherFrequent:
      Self.row(
        .launcher, "空搜索框里列出常用",
        LocalizedStringResource("search.launcher.frequent", defaultValue: "常用,最近,使用记录,收藏"),
        keys: [Prefs.launcherShowsFrequent], demo: .pane("launcher.frequent"))
    case .launcherClearUsage:
      Self.row(
        .launcher, "清空使用记录…",
        LocalizedStringResource("search.launcher.clearUsage", defaultValue: "使用记录,清空"),
        place: .advanced, demo: .infoPopover("launcher.clearUsage"))
    case .translateFirst:
      Self.row(
        .translate, "第一语言", keys: [Prefs.translateFirst], demo: .pane("translate.first"))
    case .translateSecond:
      Self.row(
        .translate, "第二语言", keys: [Prefs.translateSecond], demo: .pane("translate.second"))
    case .translateFontScale:
      Self.row(
        .translate, "译文字号",
        LocalizedStringResource("search.translate.fontScale", defaultValue: "字号,大小"),
        keys: [Prefs.translateFontScale], place: .advanced, demo: .inline("translateFontScale"))
    case .translateSystemDictionary:
      Self.row(
        .translate, "查单个词时显示系统词典的释义",
        LocalizedStringResource("search.translate.systemDictionary", defaultValue: "词典,释义,查词"),
        keys: [Prefs.translateSystemDictionary], place: .subpage(.translateLookup),
        demo: .pane("translate.systemDictionary"))
    case .translateWordMode:
      Self.row(
        .translate, "查单个词时大模型按词典回答（读音、词性、例句）",
        LocalizedStringResource("search.translate.wordMode", defaultValue: "查词,音标,例句"),
        keys: [Prefs.translateWordMode], place: .subpage(.translateLookup),
        demo: .pane("translate.wordMode"))
    case .translateDictionaryApp:
      Self.row(
        .translate, "系统词典的中文释义",
        LocalizedStringResource("search.translate.dictionaryApp", defaultValue: "词典,牛津"),
        place: .subpage(.translateLookup), demo: .pane("translate.dictionaryApp"))
    case .translatePronunciation:
      Self.row(
        .translate, "英文单词发音",
        LocalizedStringResource(
          "search.translate.pronunciation", defaultValue: "发音,真人,有道,美音,英音,系统声音"),
        keys: [Prefs.translateWordRecording, Prefs.translateWordAccent],
        place: .subpage(.translateLookup), demo: .pane("translate.pronunciation"))
    case .translateSpeechSpeed:
      Self.row(
        .translate, "朗读速度",
        LocalizedStringResource("search.translate.speechSpeed", defaultValue: "朗读,语速,慢速"),
        keys: [Prefs.translateSpeechSpeed], place: .subpage(.translateLookup),
        demo: .pane("translate.speechSpeed"))
    case .translatePanelPosition:
      Self.row(
        .translate, "浮窗位置",
        LocalizedStringResource("search.translate.panelPosition", defaultValue: "位置,跟随鼠标"),
        keys: [Prefs.translatePanelPosition], demo: .pane("translate.panelPosition"))
    case .translatePanelSize:
      Self.row(
        .translate, "面板大小",
        LocalizedStringResource("search.translate.panelSize", defaultValue: "宽度,高度"),
        place: .advanced, demo: .infoPopover("translate.panelSize"))
    case .translateRemoveNewlines:
      Self.row(
        .translate, "翻译前把同一段里的换行接起来（适合 PDF 复制的文字）",
        LocalizedStringResource("search.translate.removeNewlines", defaultValue: "换行,PDF"),
        keys: [Prefs.translateRemoveNewlines], place: .advanced,
        demo: .infoPopover("translate.removeNewlines"))
    case .translateCopyToTranslate:
      Self.row(
        .translate, "复制即译",
        LocalizedStringResource("search.translate.copyTwice", defaultValue: "连按两下,⌘C,两次复制"),
        keys: [Prefs.translateCopyToTranslate, Prefs.translateCopyTwice],
        demo: .pane("translate.copyToTranslate"))
    case .translateAutoCopy:
      Self.row(
        .translate, "自动复制译文", keys: [Prefs.translateAutoCopy], demo: .pane("translate.autoCopy"))
    // 这两行 12-08 从「高级…」挪回外面「行为」一组（可发现性 L1：#74 问过的不放高级），盖回那一行改成两项的选单
    case .translateOverlay:
      Self.row(
        .translate, "截图翻译",
        LocalizedStringResource(
          "search.translate.overlay",
          defaultValue:
            "截图翻译,盖回,盖回原图,原图,原图翻译,覆盖,原位,原处,贴回,就地,浮窗,在浮窗里看,截图工具栏,翻译按钮"),
        keys: [Prefs.translateScreenshotOverlay], demo: .pane("translate.overlay"))
    case .translateCopyRecognized:
      Self.row(
        .translate, "截图翻译时复制识别出的原文",
        LocalizedStringResource(
          "search.translate.copyRecognized", defaultValue: "截图翻译,原文,复制原文,识别"),
        keys: [Prefs.translateCopyRecognized], demo: .pane("translate.copyRecognized"))
    case .translateHistory:
      Self.row(
        .translate, "记录翻译历史",
        LocalizedStringResource("search.translate.history", defaultValue: "历史"),
        keys: [Prefs.translateHistoryEnabled], place: .subpage(.translateHistory),
        demo: .pane("translate.history"))
    case .translateHistoryLimit:
      Self.row(
        .translate, "历史最多保留",
        LocalizedStringResource("search.translate.historyLimit", defaultValue: "历史,条数"),
        keys: [Prefs.translateHistoryLimit], place: .subpage(.translateHistory),
        demo: .pane("translate.historyLimit"))
    case .translateHistoryExport:
      Self.row(
        .translate, "导出和清空",
        LocalizedStringResource(
          "search.translate.historyExport", defaultValue: "导出,CSV,Anki,清空,历史,清空历史"),
        place: .subpage(.translateHistory), demo: .pane("translate.historyExport"))
    case .translateKeys:
      Self.row(
        .translate, "翻译浮窗里的按键",
        LocalizedStringResource("search.translate.keys", defaultValue: "按键,速查"),
        demo: .pane("translate.keys"))
    case .translateServices:
      Self.row(
        .translate, "翻译服务",
        LocalizedStringResource(
          "search.translate.services",
          // 2026-12-13 用户问「能不能用本地的系统翻译、没网也能用」：系统翻译要从「+」加，原来搜不到
          defaultValue:
            "服务,密钥,智谱,OpenAI,Anthropic,DeepL,Google,百度,有道,微软,哔哩哔哩,Index,阿里云,阿里翻译,机器翻译,AccessKey,AI,模型,系统翻译,本地翻译,离线翻译,本机,没网,断网,不联网"
        ), place: .subpage(.translateServices), demo: .pane("translate.services"))
    case .screenshotSaveFolder:
      Self.row(
        .screenshot, "快速保存到",
        LocalizedStringResource("search.screenshot.saveFolder", defaultValue: "保存,存储,目录,文件夹"),
        demo: .pane("screenshot.saveFolder"))
    case .screenshotCopyAs:
      Self.row(
        .screenshot, "截图拷贝为",
        LocalizedStringResource("search.screenshot.copyAs", defaultValue: "拷贝,复制,文件,PNG,对拷线"),
        keys: [Prefs.screenshotCopyAs], demo: .pane("screenshot.copyAs"))
    case .screenshotPicksText:
      Self.row(
        .screenshot, "识字",
        LocalizedStringResource(
          "search.screenshot.picksText",
          defaultValue: "识字,选字,图上选字,提取文字,挑着拷,拷贝部分文字,OCR,识别文字,实况文本"),
        keys: [Prefs.screenshotPicksText], demo: .pane("screenshot.picksText"))
    case .screenshotCorners:
      Self.row(
        .screenshot, "截图圆角",
        LocalizedStringResource(
          "search.screenshot.corners", defaultValue: "圆角,直角,四角,透明,半径"),
        keys: [Prefs.screenshotCornerRadius], place: .subpage(.screenshotCapture),
        demo: .pane("screenshot.corners"))
    case .screenshotShutter:
      Self.row(
        .screenshot, "截图时播放快门声",
        LocalizedStringResource("search.screenshot.shutter", defaultValue: "快门,声音"),
        keys: [Prefs.screenshotShutterSound], demo: .pane("screenshot.shutter"))
    case .screenshotCursor:
      Self.row(
        .screenshot, "截图带上鼠标指针",
        LocalizedStringResource("search.screenshot.cursor", defaultValue: "指针,鼠标指针"),
        keys: [Prefs.screenshotCursor], place: .subpage(.screenshotCapture),
        demo: .pane("screenshot.cursor")
      )
    case .screenshotHideDesktop:
      Self.row(
        .screenshot, "截图、录屏时隐藏桌面图标",
        LocalizedStringResource("search.screenshot.hideDesktop", defaultValue: "桌面图标,隐藏"),
        keys: [Prefs.captureHideDesktopIcons], place: .subpage(.screenshotCapture),
        demo: .pane("screenshot.hideDesktop"))
    case .screenshotJPEG:
      Self.row(
        .screenshot, "存成 JPG",
        LocalizedStringResource("search.screenshot.jpeg", defaultValue: "JPG,JPEG,格式,文件大小,压缩"),
        keys: [Prefs.screenshotSavesJPEG], place: .advanced, demo: .infoPopover("screenshot.jpeg"))
    case .screenshotOneX:
      Self.row(
        .screenshot, "Retina 屏按 1 倍大小存",
        LocalizedStringResource("search.screenshot.oneX", defaultValue: "1 倍,一倍,缩小,尺寸,分辨率,文件大小"),
        keys: [Prefs.screenshotSavesOneX], place: .advanced, demo: .infoPopover("screenshot.oneX"))
    case .screenshotWindowShadow:
      Self.row(
        .screenshot, "窗口截图带阴影",
        LocalizedStringResource("search.screenshot.windowShadow", defaultValue: "阴影,窗口,圆角,透明"),
        keys: [Prefs.screenshotWindowShadow], place: .subpage(.screenshotCapture),
        demo: .pane("screenshot.windowShadow"))
    case .screenshotDelay:
      Self.row(
        .screenshot, "延时截图倒数",
        LocalizedStringResource("search.screenshot.delay", defaultValue: "延时,定时,倒数,计时器"),
        keys: [Prefs.screenshotDelay], place: .advanced, demo: .infoPopover("screenshot.delay"))
    case .screenshotHistory:
      Self.row(
        .screenshot, "保留截图历史",
        LocalizedStringResource("search.screenshot.history", defaultValue: "历史,截图历史"),
        keys: [Prefs.shotHistory], place: .subpage(.screenshotHistory),
        demo: .pane("screenshot.history"))
    case .screenshotHistoryDays:
      Self.row(
        .screenshot, "保留",
        LocalizedStringResource("search.screenshot.historyDays", defaultValue: "截图历史,天数"),
        keys: [Prefs.shotHistoryDays], place: .subpage(.screenshotHistory),
        demo: .pane("screenshot.historyDays"))
    case .screenshotHistorySize:
      Self.row(
        .screenshot, "最多占用",
        LocalizedStringResource("search.screenshot.historySize", defaultValue: "截图历史,空间"),
        keys: [Prefs.shotHistoryMegabytes], place: .subpage(.screenshotHistory),
        demo: .pane("screenshot.historySize"))
    case .screenshotHistoryOpen:
      Self.row(
        .screenshot, "打开截图历史…",
        LocalizedStringResource("search.screenshot.historyOpen", defaultValue: "截图历史,窗口"),
        place: .subpage(.screenshotHistory), demo: .pane("screenshot.historyOpen"))
    case .screenshotHistoryClear:
      Self.row(
        .screenshot, "现在清空…",
        LocalizedStringResource(
          "search.screenshot.historyClear", defaultValue: "清空,删除,截图历史,清空历史,一键清空"),
        place: .subpage(.screenshotHistory), demo: .pane("screenshot.historyClear"))
    // 上传（2026-12-19，ShotUpload）：传到哪和截完自动上传是这台电脑自己的状态（偏好不注册默认值，不登记键）
    case .screenshotUploadService:
      Self.row(
        .screenshot, "传到哪",
        LocalizedStringResource(
          "search.screenshot.uploadService",
          defaultValue: "上传,图床,链接,S3,R2,OSS,COS,七牛,MinIO,WebDAV,存储桶,Access Key"),
        place: .subpage(.screenshotUpload), demo: .pane("screenshot.upload"))
    case .screenshotUploadAuto:
      Self.row(
        .screenshot, "截完自动上传",
        LocalizedStringResource(
          "search.screenshot.uploadAuto", defaultValue: "自动上传,上传,图床,链接"),
        place: .subpage(.screenshotUpload), demo: .pane("screenshot.uploadAuto"))
    case .screenshotUploadFormat:
      Self.row(
        .screenshot, "链接拷贝成",
        LocalizedStringResource(
          "search.screenshot.uploadFormat", defaultValue: "链接,网址,Markdown,HTML,图片链接,上传"),
        keys: [Prefs.shotUploadFormat], place: .subpage(.screenshotUpload),
        demo: .pane("screenshot.uploadFormat"))
    case .screenshotHint:
      Self.row(
        .screenshot, "框选时显示操作提示",
        LocalizedStringResource("search.screenshot.hint", defaultValue: "提示"),
        keys: [Prefs.screenshotShowsHint], place: .subpage(.screenshotCapture),
        demo: .pane("screenshot.hint"))
    case .screenshotLoupe:
      Self.row(
        .screenshot, "框选时的放大镜",
        LocalizedStringResource("search.screenshot.loupe", defaultValue: "放大镜,取色,色值"),
        keys: [Prefs.screenshotLoupe], place: .subpage(.screenshotCapture),
        demo: .pane("screenshot.loupe"))
    case .screenshotToolbar:
      Self.row(
        .screenshot, "工具栏位置",
        LocalizedStringResource("search.screenshot.toolbar", defaultValue: "工具栏,靠右,居中,录制条"),
        keys: [Prefs.screenshotToolbarAlign], place: .subpage(.screenshotCapture),
        demo: .pane("screenshot.toolbar"))
    case .screenshotKeepsColors:
      Self.row(
        .screenshot, "框选时保持屏幕原色",
        LocalizedStringResource("search.screenshot.keepsColors", defaultValue: "原色,压暗,遮罩"),
        keys: [Prefs.screenshotKeepsColors], place: .subpage(.screenshotCapture),
        demo: .pane("screenshot.keepsColors"))
    case .screenshotPointerScreen:
      Self.row(
        .screenshot, "只冻结鼠标所在的屏幕",
        LocalizedStringResource(
          "search.screenshot.pointerScreen", defaultValue: "冻结,屏幕,副屏,多屏,外接屏,显示器,视频"),
        keys: [Prefs.captureFreezesPointerScreen], place: .subpage(.screenshotCapture),
        demo: .pane("screenshot.pointerScreen"))
    case .screenshotElements:
      Self.row(
        .screenshot, "悬停时识别",
        LocalizedStringResource("search.screenshot.elements", defaultValue: "元素,识别,悬停,窗口,网页,浏览器"),
        keys: [Prefs.screenshotFindsElements, Prefs.screenshotFindsWebElements],
        place: .subpage(.screenshotCapture), demo: .pane("screenshot.elements"))
    case .screenshotPlacement:
      Self.row(
        .screenshot, "截完图放哪",
        LocalizedStringResource("search.screenshot.placement", defaultValue: "缩略图,晾衣绳,角落"),
        keys: [Prefs.screenshotPlacement], demo: .pane("screenshot.placement"))
    case .screenshotClotheslineReveal:
      Self.row(
        .screenshot, "叫出晾衣绳",
        LocalizedStringResource(
          "search.screenshot.clotheslineReveal",
          defaultValue: "晾衣绳,菜单栏,悬停,触发范围,误触,热区,左边,左半边,刘海左边,右边,快捷键"),
        keys: [Prefs.clotheslineReveal],
        demo: .pane("screenshot.clotheslineReveal"))
    case .screenshotClotheslineDelay:
      Self.row(
        .screenshot, "叫出晾衣绳前停多久",
        LocalizedStringResource(
          "search.screenshot.clotheslineDelay", defaultValue: "晾衣绳,悬停,停留,延迟,等多久"),
        keys: [Prefs.clotheslineRevealDelay], place: .advanced,
        demo: .infoPopover("screenshot.clotheslineDelay"))
    case .screenshotPinText:
      Self.row(
        .screenshot, "钉图上的字可以直接选",
        LocalizedStringResource("search.screenshot.pinText", defaultValue: "钉图,选字"),
        keys: [Prefs.pinSelectsText], place: .advanced, demo: .infoPopover("screenshot.pinText"))
    case .screenshotJoinLines:
      Self.row(
        .screenshot, "识字后把同一段里的换行接起来",
        LocalizedStringResource("search.screenshot.joinLines", defaultValue: "识字,换行,二维码"),
        keys: [Prefs.ocrJoinLines], place: .advanced, demo: .inline("joinLines"))
    case .screenshotReleaseOCR:
      Self.row(
        .screenshot, "空闲时释放识字模型",
        LocalizedStringResource("search.screenshot.releaseOCR", defaultValue: "识字,OCR,模型,空闲,释放,内存"),
        keys: [Prefs.ocrReleaseWhenIdle], place: .advanced,
        demo: .infoPopover("screenshot.releaseOCR"))
    case .screenshotKeys:
      Self.row(
        .screenshot, "框选、标注、长截图和录屏的按键",
        LocalizedStringResource("search.screenshot.keys", defaultValue: "按键,速查"),
        demo: .pane("screenshot.keys"))
    case .screenshotEditKeys:
      Self.row(
        .screenshot, "截图里的快捷键…",
        LocalizedStringResource("search.screenshot.editKeys", defaultValue: "快捷键,改键,改按键"),
        demo: .pane("screenshot.editKeys"))
    case .recordSaveFolder:
      Self.row(
        .record, "保存到", LocalizedStringResource("search.record.saveFolder", defaultValue: "保存,文件夹"),
        demo: .pane("record.saveFolder"))
    case .recordFrameRate:
      Self.row(
        .record, "帧率", LocalizedStringResource("search.record.frameRate", defaultValue: "fps"),
        keys: [Prefs.screenRecordFrameRate], place: .advanced,
        demo: .infoPopover("record.frameRate"))
    case .recordSharpness:
      Self.row(
        .record, "清晰度",
        LocalizedStringResource("search.record.sharpness", defaultValue: "分辨率,画质,文件大小"),
        keys: [Prefs.screenRecordSharpness], demo: .pane("record.sharpness"))
    case .recordCodec:
      Self.row(
        .record, "编码",
        LocalizedStringResource("search.record.codec", defaultValue: "H.264,HEVC,体积"),
        keys: [Prefs.screenRecordCodec], place: .advanced, demo: .infoPopover("record.codec"))
    case .recordCountdown:
      Self.row(
        .record, "开始前倒数", LocalizedStringResource("search.record.countdown", defaultValue: "倒数"),
        keys: [Prefs.screenRecordCountdown], demo: .pane("record.countdown"))
    case .recordCursor:
      Self.row(
        .record, "显示光标", LocalizedStringResource("search.record.cursor", defaultValue: "光标"),
        keys: [Prefs.screenRecordShowsCursor], demo: .pane("record.cursor"))
    case .recordMicrophone:
      Self.row(
        .record, "麦克风",
        LocalizedStringResource("search.record.microphone", defaultValue: "输入,话筒,录音"),
        demo: .pane("record.microphone"))
    case .recordKeysShown:
      Self.row(
        .record, "显示按键时",
        LocalizedStringResource("search.record.keysShown", defaultValue: "按键,只显示快捷键"),
        keys: [Prefs.screenRecordKeysShortcutsOnly], demo: .pane("record.keysShown"))
    case .recordAudioSource:
      Self.row(
        .record, "来源",
        LocalizedStringResource("search.record.audioSource", defaultValue: "录音,系统声音,麦克风"),
        keys: [Prefs.audioRecordSource], demo: .pane("record.audioSource"))
    case .recordStartsImmediately:
      Self.row(
        .record, "按快捷键后立即开始录音",
        LocalizedStringResource("search.record.startsImmediately", defaultValue: "立即开始,控制条"),
        keys: [Prefs.audioRecordStartsImmediately], place: .advanced,
        demo: .infoPopover("record.startsImmediately"))
    case .recordKeys:
      Self.row(
        .record, "录屏和录音的按键", LocalizedStringResource("search.record.keys", defaultValue: "按键,速查"),
        demo: .pane("record.keys"))
    case .notesFontSize:
      Self.row(
        .notes, "正文字号", LocalizedStringResource("search.notes.fontSize", defaultValue: "字号,字体大小"),
        keys: [Prefs.notesFontSize], demo: .pane("notes.fontSize"))
    case .notesLineSpacing:
      Self.row(
        .notes, "行距", LocalizedStringResource("search.notes.lineSpacing", defaultValue: "行高,间距"),
        keys: [Prefs.notesLineSpacing], demo: .pane("notes.lineSpacing"))
    case .notesMarkdown:
      Self.row(
        .notes, "Markdown 样式",
        LocalizedStringResource("search.notes.markdown", defaultValue: "粗体,斜体,链接,代码块"),
        keys: [Prefs.notesMarkdown], demo: .pane("notes.markdown"))
    case .notesDeck:
      Self.row(
        .notes, "在屏幕边缘显示便签",
        LocalizedStringResource("search.notes.deck", defaultValue: "屏幕边缘,边缘,药丸,标签"),
        keys: [Prefs.notesDeckEnabled], place: .subpage(.notesDeck), demo: .pane("notes.deck"))
    case .notesDeckEdge:
      Self.row(
        .notes, "位置", LocalizedStringResource("search.notes.deckEdge", defaultValue: "屏幕边缘,左边,右边"),
        keys: [Prefs.notesDeckEdge], place: .subpage(.notesDeck), demo: .pane("notes.deckEdge"))
    case .notesDeckDisplay:
      Self.row(
        .notes, "显示器",
        LocalizedStringResource("search.notes.deckDisplay", defaultValue: "屏幕边缘,主显示器"),
        keys: [Prefs.notesDeckDisplay], place: .subpage(.notesDeck),
        demo: .pane("notes.deckDisplay"))
    case .notesDeckStyle:
      Self.row(
        .notes, "样式", LocalizedStringResource("search.notes.deckStyle", defaultValue: "标签,色块"),
        keys: [Prefs.notesDeckStyle], place: .subpage(.notesDeck), demo: .pane("notes.deckStyle")
      )
    case .notesDeckSize:
      Self.row(
        .notes, "大小", LocalizedStringResource("search.notes.deckSize", defaultValue: "屏幕边缘,标签"),
        keys: [Prefs.notesDeckSize], place: .subpage(.notesDeck), demo: .pane("notes.deckSize"))
    case .notesDeckSense:
      Self.row(
        .notes, "感应范围", keys: [Prefs.notesDeckSense], place: .subpage(.notesDeck),
        demo: .pane("notes.deckSense"))
    case .notesDeckAlwaysFanned:
      Self.row(
        .notes, "一直展开", keys: [Prefs.notesDeckAlwaysFanned], place: .subpage(.notesDeck),
        demo: .pane("notes.deckAlwaysFanned"))
    case .notesDeckHidesPill:
      Self.row(
        .notes, "不显示药丸", LocalizedStringResource("search.notes.deckHidesPill", defaultValue: "药丸"),
        keys: [Prefs.notesDeckHidesPill], place: .subpage(.notesDeck),
        demo: .pane("notes.deckHidesPill"))
    case .notesDeckPreview:
      Self.row(
        .notes, "悬停预览", keys: [Prefs.notesDeckPreview], place: .subpage(.notesDeck),
        demo: .pane("notes.deckPreview"))
    case .notesDeckOpensOnHover:
      Self.row(
        .notes, "悬停即打开", keys: [Prefs.notesDeckOpensOnHover], place: .subpage(.notesDeck),
        demo: .pane("notes.deckOpensOnHover"))
    case .notesDeckOverFullScreen:
      Self.row(
        .notes, "盖在全屏 App 上",
        LocalizedStringResource("search.notes.deckOverFullScreen", defaultValue: "全屏"),
        keys: [Prefs.notesDeckOverFullScreen], place: .subpage(.notesDeck),
        demo: .pane("notes.deckOverFullScreen")
      )
    case .notesDeckNoteSize:
      Self.row(
        .notes, "便签大小", keys: [Prefs.notesDeckNoteSize], place: .subpage(.notesDeck),
        demo: .pane("notes.deckNoteSize"))
    case .notesOpenAll:
      Self.row(
        .notes, HotKeyAction.noteAll.titleResource,
        LocalizedStringResource("search.notes.openAll", defaultValue: "归档,最近删除"),
        demo: .pane("notes.openAll"))
    case .notesKeys:
      Self.row(
        .notes, "便签的按键", LocalizedStringResource("search.notes.keys", defaultValue: "按键,速查"),
        demo: .pane("notes.keys"))
    case .notesExport:
      Self.row(
        .notes, "导出为 Markdown",
        LocalizedStringResource("search.notes.export", defaultValue: "导出,备份"),
        demo: .pane("notes.export"))
    case .notesImport:
      Self.row(
        .notes, "从 Markdown 导入", LocalizedStringResource("search.notes.import", defaultValue: "导入"),
        demo: .pane("notes.import"))
    case .remindersList:
      Self.row(
        .reminders, "提醒",
        LocalizedStringResource("search.reminders.list", defaultValue: "定时,闹钟,倒计时"),
        demo: .pane("reminders.list"))
    case .remindersSnooze:
      Self.row(
        .reminders, "「稍后」推多久",
        LocalizedStringResource("search.reminders.snooze", defaultValue: "稍后,推迟"),
        keys: [Prefs.remindersSnoozeMinutes], demo: .pane("reminders.snooze"))
    case .remindersFocus:
      Self.row(
        .reminders, "专注模式开着时，到点的提醒",
        LocalizedStringResource("search.reminders.focus", defaultValue: "专注模式,勿扰"),
        keys: [Prefs.remindersDuringFocus], demo: .pane("reminders.focus"))
    case .remindersCalls:
      Self.row(
        .reminders, "开会、通话时也算专注模式",
        LocalizedStringResource("search.reminders.calls", defaultValue: "开会,通话,会议,麦克风,勿扰"),
        keys: [Prefs.remindersDuringCalls], demo: .pane("reminders.calls"))
    case .statusList:
      Self.row(
        .statusScreen, "状态",
        LocalizedStringResource("search.statusScreen.list", defaultValue: "告示,样式"),
        demo: .pane("statusScreen.list"))
    case .statusEntersFirst:
      Self.row(
        .statusScreen, "按快捷键直接进入排在最前面的状态",
        LocalizedStringResource("search.statusScreen.entersFirst", defaultValue: "直接进入,预览卡片"),
        keys: [Prefs.statusScreenHotKeyEntersFirst], demo: .pane("statusScreen.entersFirst"))
    case .statusAnimations:
      Self.row(
        .statusScreen, "告示上的动画",
        LocalizedStringResource("search.statusScreen.animations", defaultValue: "动画,表情,出场"),
        keys: [Prefs.statusScreenAnimations], demo: .pane("statusScreen.animations"))
    // 设置 › 提醒「图标」那一组也有这一行（同一个偏好）：登记在状态屏这一处，搜到了落到这里（第七轮体检 U10）
    case .statusEmojiDownloads:
      Self.row(
        .statusScreen, "自动下载动画表情",
        LocalizedStringResource(
          "search.statusScreen.emojiDownloads", defaultValue: "表情,下载,联网,动画,缩略图"),
        keys: [Prefs.emojiPackDownloads], demo: .pane("statusScreen.emojiDownloads"))
    case .statusExit:
      Self.row(
        .statusScreen, "怎么退出",
        LocalizedStringResource("search.statusScreen.exit", defaultValue: "退出,Esc"),
        demo: .pane("statusScreen.exit"))
    case .statusExitHint:
      Self.row(
        .statusScreen, "有人碰键盘或鼠标时显示怎么退出",
        LocalizedStringResource("search.statusScreen.exitHint", defaultValue: "退出,提示"),
        keys: [Prefs.statusScreenExitHint], demo: .pane("statusScreen.exitHint"))
    case .launchpadDock:
      Self.row(
        .launchpad, "启动台图标",
        LocalizedStringResource("search.launchpad.dock", defaultValue: "添加到程序坞,独立图标,程序坞图标,Dock"),
        demo: .pane("launchpad.dock"))
    case .launchpadSmoothPaging:
      Self.row(
        .launchpad, "滚轮平滑翻页",
        LocalizedStringResource(
          "search.launchpad.smoothPaging", defaultValue: "鼠标,滚轮,平滑滚动,连续翻页,一格一页"),
        keys: [Prefs.launchpadSmoothPaging], demo: .pane("launchpad.smoothPaging"))
    case .launchpadKeys:
      Self.row(
        .launchpad, "启动台的按键",
        // 拖法在速查表里（issue #76 原话「自定义拖放位置」）
        LocalizedStringResource(
          "search.launchpad.keys", defaultValue: "按键,速查,拖动,拖放,拖放位置,拖动位置,排列,移动,文件夹,抖动,删除"),
        demo: .pane("launchpad.keys"))
    case .launchpadColumns:
      Self.row(
        .launchpad, "一页几列",
        LocalizedStringResource("search.launchpad.columns", defaultValue: "列,排列"),
        keys: [Prefs.launchpadColumns], demo: .pane("launchpad.columns"))
    case .launchpadRows:
      Self.row(
        .launchpad, "一页几行", LocalizedStringResource("search.launchpad.rows", defaultValue: "行,排列"),
        keys: [Prefs.launchpadRows], demo: .pane("launchpad.rows"))
    case .launchpadFrequent:
      Self.row(
        .launchpad, "顶上一排常用的 App",
        LocalizedStringResource("search.launchpad.frequent", defaultValue: "常用,最近,经常,使用次数"),
        keys: [Prefs.launchpadFrequentRow], demo: .pane("launchpad.frequent"))
    case .launchpadHidden:
      Self.row(
        .launchpad, "隐藏的 App",
        LocalizedStringResource("search.launchpad.hidden", defaultValue: "隐藏,显示,不显示,去掉"),
        keys: [Prefs.launchpadHiddenApps], demo: .pane("launchpad.hidden"))
    case .launchpadCorner:
      Self.row(
        .launchpad, "屏幕角", LocalizedStringResource("search.launchpad.corner", defaultValue: "触发角"),
        keys: [Prefs.launchpadCorner], demo: .pane("launchpad.corner"))
    case .launchpadImport:
      Self.row(
        .launchpad, "从系统启动台导入",
        LocalizedStringResource("search.launchpad.import", defaultValue: "导入"),
        demo: .pane("launchpad.import"))
    case .launchpadReset:
      Self.row(
        .launchpad, "恢复默认排列",
        LocalizedStringResource("search.launchpad.reset", defaultValue: "恢复默认,排列"),
        demo: .pane("launchpad.reset"))
    case .launchpadPinch:
      Self.row(
        .launchpad, "触控板手势",
        LocalizedStringResource("search.launchpad.pinch", defaultValue: "捏合,四指,五指"),
        keys: [Prefs.launchpadPinchGesture, Prefs.launchpadPinchSense],
        demo: .pane("launchpad.pinch"))
    case .dockPreviewDelay:
      Self.row(
        .dockPreview, "停多久再弹出",
        LocalizedStringResource("search.dockPreview.delay", defaultValue: "延迟,多久"),
        keys: [Prefs.dockPreviewDelay], demo: .pane("dockPreview.delay"))
    case .dockPreviewHover:
      Self.row(
        .dockPreview, "停在图标上时弹出",
        LocalizedStringResource("search.dockPreview.hover", defaultValue: "悬停,停留,弹出,程序坞"),
        keys: [Prefs.dockPreviewHover], demo: .pane("dockPreview.hover"))
    case .dockPreviewSwitcher:
      Self.row(
        .dockPreview, "切换窗口",
        LocalizedStringResource(
          "search.dockPreview.switcher",
          defaultValue: "窗口切换,切换窗口,所有窗口,Alt Tab,Option Tab,⌥Tab,缩略图"),
        demo: .pane("dockPreview.switcher"))
    case .dockPreviewReplaceCmdTab:
      Self.row(
        .dockPreview, "换掉系统的 ⌘Tab",
        LocalizedStringResource(
          "search.dockPreview.replaceCmdTab", defaultValue: "Command Tab,⌘Tab,替换,切换器,接管"),
        keys: [Prefs.dockPreviewReplaceCmdTab], demo: .pane("dockPreview.replaceCmdTab"))
    case .dockPreviewSwitcherLook:
      Self.row(
        .dockPreview, "样式",
        LocalizedStringResource(
          "search.dockPreview.switcherLook", defaultValue: "样式,缩略图,App 图标,标题,列表"),
        keys: [Prefs.dockPreviewSwitcherLook], place: .subpage(.dockPreviewSwitcher),
        demo: .pane("dockPreview.switcherLook"))
    case .dockPreviewSwitcherMerges:
      Self.row(
        .dockPreview, "同一个 App 合成一格",
        LocalizedStringResource("search.dockPreview.switcherMerges", defaultValue: "合并,分组,一个 App"),
        keys: [Prefs.dockPreviewSwitcherMerges], place: .subpage(.dockPreviewSwitcher),
        demo: .pane("dockPreview.switcherMerges"))
    case .dockPreviewSwitcherTitles:
      Self.row(
        .dockPreview, "缩略图下面写窗口标题",
        LocalizedStringResource("search.dockPreview.switcherTitles", defaultValue: "标题,窗口名"),
        keys: [Prefs.dockPreviewSwitcherTitles], place: .subpage(.dockPreviewSwitcher),
        demo: .pane("dockPreview.switcherTitles"))
    case .dockPreviewSwitcherBadges:
      Self.row(
        .dockPreview, "显示角标",
        LocalizedStringResource("search.dockPreview.switcherBadges", defaultValue: "角标,最小化,隐藏"),
        keys: [Prefs.dockPreviewSwitcherBadges], place: .subpage(.dockPreviewSwitcher),
        demo: .pane("dockPreview.switcherBadges"))
    case .dockPreviewSwitcherDelay:
      Self.row(
        .dockPreview, "出现前等多久",
        LocalizedStringResource("search.dockPreview.switcherDelay", defaultValue: "延迟,等待,闪"),
        keys: [Prefs.dockPreviewSwitcherDelay], place: .subpage(.dockPreviewSwitcher),
        demo: .pane("dockPreview.switcherDelay"))
    case .dockPreviewSwitcherPreview:
      Self.row(
        .dockPreview, "预览所选窗口",
        LocalizedStringResource("search.dockPreview.switcherPreview", defaultValue: "预览,全尺寸,原来的位置"),
        keys: [Prefs.dockPreviewSwitcherPreview], place: .subpage(.dockPreviewSwitcher),
        demo: .pane("dockPreview.switcherPreview"))
    case .dockPreviewSwitcherSize:
      Self.row(
        .dockPreview, "大小",
        LocalizedStringResource("search.dockPreview.switcherSize", defaultValue: "大小,缩略图,自动,小,中,大"),
        keys: [Prefs.dockPreviewSwitcherSize], place: .subpage(.dockPreviewSwitcher),
        demo: .pane("dockPreview.switcherSize"))
    case .dockPreviewSwitcherScreen:
      Self.row(
        .dockPreview, "显示在",
        LocalizedStringResource(
          "search.dockPreview.switcherScreen", defaultValue: "屏幕,显示器,多屏,主屏幕,鼠标"),
        keys: [Prefs.dockPreviewSwitcherScreen], place: .subpage(.dockPreviewSwitcher),
        demo: .pane("dockPreview.switcherScreen"))
    case .dockPreviewSwitcherRelease:
      Self.row(
        .dockPreview, "松开修饰键后",
        LocalizedStringResource("search.dockPreview.switcherRelease", defaultValue: "松开,按住,保持开着"),
        keys: [Prefs.dockPreviewSwitcherRelease], place: .subpage(.dockPreviewSwitcher),
        demo: .pane("dockPreview.switcherRelease"))
    case .dockPreviewSwitcherOrder:
      Self.row(
        .dockPreview, "排序",
        LocalizedStringResource("search.dockPreview.switcherOrder", defaultValue: "排序,分组,最近用过"),
        keys: [Prefs.dockPreviewSwitcherOrder], place: .subpage(.dockPreviewSwitcher),
        demo: .pane("dockPreview.switcherOrder"))
    case .dockPreviewSwitcherSpaces:
      Self.row(
        .dockPreview, "别的桌面上的",
        LocalizedStringResource("search.dockPreview.switcherSpaces", defaultValue: "桌面,空间,调度中心"),
        keys: [Prefs.dockPreviewSwitcherSpaces], place: .subpage(.dockPreviewSwitcher),
        demo: .pane("dockPreview.switcherSpaces"))
    case .dockPreviewSwitcherScreens:
      Self.row(
        .dockPreview, "别的屏幕上的",
        LocalizedStringResource("search.dockPreview.switcherScreens", defaultValue: "屏幕,显示器,多屏"),
        keys: [Prefs.dockPreviewSwitcherScreens], place: .subpage(.dockPreviewSwitcher),
        demo: .pane("dockPreview.switcherScreens"))
    case .dockPreviewSwitcherTucked:
      Self.row(
        .dockPreview, "最小化和隐藏的",
        LocalizedStringResource("search.dockPreview.switcherTucked", defaultValue: "最小化,隐藏"),
        keys: [Prefs.dockPreviewSwitcherTucked], place: .subpage(.dockPreviewSwitcher),
        demo: .pane("dockPreview.switcherTucked"))
    case .dockPreviewSwitcherWindowless:
      Self.row(
        .dockPreview, "没有窗口的 App",
        LocalizedStringResource("search.dockPreview.switcherWindowless", defaultValue: "没有窗口,打开"),
        keys: [Prefs.dockPreviewSwitcherWindowless], place: .subpage(.dockPreviewSwitcher),
        demo: .pane("dockPreview.switcherWindowless"))
    case .dockPreviewSwitcherExcluded:
      Self.row(
        .dockPreview, "不列这些 App",
        LocalizedStringResource(
          "search.dockPreview.switcherExcluded", defaultValue: "排除,不列,虚拟机,远程桌面,例外"),
        keys: [Prefs.dockPreviewSwitcherExcluded], place: .subpage(.dockPreviewSwitcher),
        demo: .pane("dockPreview.switcherExcluded"))
    case .dockPreviewCmdTab:
      Self.row(
        .dockPreview, "按 ⌘Tab 时也显示",
        LocalizedStringResource("search.dockPreview.cmdTab", defaultValue: "Command Tab,切换器"),
        keys: [Prefs.dockPreviewCmdTab], demo: .pane("dockPreview.cmdTab"))
    case .dockPreviewClickHide:
      Self.row(
        .dockPreview, "点图标收起前台 App",
        LocalizedStringResource("search.dockPreview.clickHide", defaultValue: "隐藏,收起,最小化,任务栏"),
        keys: [Prefs.dockPreviewClickHide], demo: .pane("dockPreview.clickHide"))
    case .dockPreviewClickStyle:
      Self.row(
        .dockPreview, "收起方式",
        LocalizedStringResource("search.dockPreview.clickStyle", defaultValue: "隐藏,最小化,动画"),
        keys: [Prefs.dockPreviewClickStyle], demo: .pane("dockPreview.clickStyle"))
    case .dockPreviewClickMultiple:
      Self.row(
        .dockPreview, "有多扇窗口时",
        LocalizedStringResource("search.dockPreview.clickMultiple", defaultValue: "多个窗口,一扇,最前面,双击"),
        keys: [Prefs.dockPreviewClickMultiple], demo: .pane("dockPreview.clickMultiple"))
    case .finderMenu:
      Self.row(
        .finderMenu, "访达右键",
        LocalizedStringResource("search.finderMenu.menu", defaultValue: "右键菜单,子菜单,扩展"),
        demo: .pane("finderMenu.menu"))
    case .finderItems:
      Self.row(
        .finderMenu, "右键菜单",
        LocalizedStringResource(
          "search.finderMenu.items",
          defaultValue:
            "第一层,子菜单,拷贝路径,拷贝名称,移动,复制,剪切,粘贴,压缩,解压,乱码,终端,隐藏,哈希,替身,彻底删除,吸附到网格,整理,对齐图标,排列图标"
        ),
        demo: .pane("finderMenu.items"))
    case .finderIcons:
      Self.row(
        .finderMenu, "菜单里显示图标",
        LocalizedStringResource(
          "search.finderMenu.icons", defaultValue: "图标,关闭图标,彩色,样式,统一,原生,系统菜单,对齐"),
        keys: [Prefs.finderMenuIcons], demo: .pane("finderMenu.icons"))
    case .finderCompressSkip:
      Self.row(
        .finderMenu, "压缩时跳过",
        LocalizedStringResource(
          "search.finderMenu.compressSkip", defaultValue: "node_modules,.git,忽略"),
        keys: [Prefs.finderCompressSkip], demo: .pane("finderMenu.compressSkip"))
    case .finderFolders:
      Self.row(
        .finderMenu, "「移动到」「复制到」的常用文件夹",
        LocalizedStringResource("search.finderMenu.folders", defaultValue: "常用文件夹"),
        demo: .pane("finderMenu.folders"))
    case .finderOpenWith:
      Self.row(
        .finderMenu, "在 App 中打开",
        LocalizedStringResource("search.finderMenu.openWith", defaultValue: "终端,编辑器,打开方式"),
        demo: .pane("finderMenu.openWith"))
    case .finderNewFile:
      Self.row(
        .finderMenu, "模板文件夹",
        LocalizedStringResource("search.finderMenu.newFile", defaultValue: "新建文件,模板,后缀"),
        place: .advanced, demo: .infoPopover("finderMenu.templates"))
    case .finderKeys:
      Self.row(
        .finderMenu, "在访达里用 ⌘X 剪切、⌘V 移动",
        LocalizedStringResource("search.finderMenu.keys", defaultValue: "快捷键,剪切,粘贴,移动"),
        place: .advanced, demo: .infoPopover("finderMenu.keys"))
    case .finderTrashAfterExtract:
      Self.row(
        .finderMenu, "解压后把压缩包移到废纸篓",
        LocalizedStringResource("search.finderMenu.trashAfterExtract", defaultValue: "解压,废纸篓"),
        keys: [Prefs.finderTrashAfterExtract], place: .advanced,
        demo: .infoPopover("finderMenu.trashAfterExtract"))
    case .keepAwakeNow:
      Self.row(
        .keepAwake, "现在", LocalizedStringResource("search.keepAwake.now", defaultValue: "时长,停止"),
        demo: .pane("keepAwake.now"))
    case .keepAwakeDisplay:
      Self.row(
        .keepAwake, "屏幕也不熄",
        LocalizedStringResource("search.keepAwake.display", defaultValue: "屏幕,熄屏"),
        keys: [Prefs.keepAwakeDisplay], demo: .pane("keepAwake.display"))
    case .keepAwakeSchedule:
      Self.row(
        .keepAwake, "按时段自动保持唤醒",
        LocalizedStringResource("search.keepAwake.schedule", defaultValue: "定时,时段,工作日"),
        keys: [Prefs.keepAwakeSchedule], demo: .pane("keepAwake.schedule"))
    case .keepAwakeApps:
      // 用户自己攒的名单：不登记键（「恢复默认」不该清掉它，同主界面里放的命令）
      Self.row(
        .keepAwake, "这些 App 开着时",
        LocalizedStringResource("search.keepAwake.apps", defaultValue: "App,应用,自动,开着"),
        demo: .pane("keepAwake.apps"))
    case .keepAwakeStopOnLock:
      Self.row(
        .keepAwake, "锁屏后停",
        LocalizedStringResource("search.keepAwake.stopOnLock", defaultValue: "锁屏,离开,自动停"),
        keys: [Prefs.keepAwakeStopOnLock], demo: .pane("keepAwake.stopOnLock"))
    case .keepAwakeLowBattery:
      Self.row(
        .keepAwake, "电量低时停",
        LocalizedStringResource(
          "search.keepAwake.lowBattery", defaultValue: "电量,电池,低电量模式,省电,自动停"),
        keys: [Prefs.keepAwakeStopOnLowBattery, Prefs.keepAwakeBatteryThreshold],
        demo: .pane("keepAwake.lowBattery"))
    case .transcribeLanguage:
      Self.row(
        .transcribe, "识别语言",
        LocalizedStringResource("search.transcribe.language", defaultValue: "语言,中文,英文,语言模型,下载"),
        keys: [Prefs.transcribeLanguage], demo: .pane("transcribe.language"))
    case .transcribeOpen:
      Self.row(
        .transcribe, "转一个文件",
        LocalizedStringResource("search.transcribe.open", defaultValue: "文件,音频,视频,打开,选择"),
        demo: .pane("transcribe.open"))
    case .transcribeLive:
      Self.row(
        .transcribe, "录屏、录音时边录边出字",
        LocalizedStringResource(
          "search.transcribe.live", defaultValue: "边录边转,实时,字幕,录屏,录音,会议,我,对方"),
        keys: [Prefs.transcribeLive], demo: .pane("transcribe.live"))
    case .transcribeHoldToTalk:
      Self.row(
        .transcribe, "按住一个键说话，松开就打出字",
        LocalizedStringResource(
          "search.transcribe.holdToTalk",
          defaultValue: "按住说话,语音输入,听写,口述,说话打字,麦克风,右边的 Command"),
        keys: [Prefs.holdToTalk], demo: .pane("transcribe.holdToTalk"))
    case .transcribeHoldKey:
      Self.row(
        .transcribe, "按住哪个键",
        LocalizedStringResource(
          "search.transcribe.holdKey", defaultValue: "按住说话,右 Command,右 Option,快捷键,语音输入"),
        keys: [Prefs.holdToTalkKey, Prefs.holdToTalkShortcut],
        demo: .pane("transcribe.holdKey"))
    case .transcribeLiveCorrect:
      Self.row(
        .transcribe, "说完让大模型改错字",
        LocalizedStringResource(
          "search.transcribe.liveCorrect", defaultValue: "边录边改,实时纠错,大模型,错字,会议,按住说话"),
        keys: [Prefs.transcribeLiveCorrect], demo: .pane("transcribe.liveCorrect"))
    case .transcribeGlossary:
      Self.row(
        .transcribe, "词表",
        LocalizedStringResource(
          "search.transcribe.glossary", defaultValue: "词表,人名,术语,纠错,总结,大模型,错字"),
        keys: [Prefs.transcribeGlossary], demo: .pane("transcribe.glossary"))
    case .bluetoothLidOnly:
      Self.row(
        .bluetoothSnooze, "只在合上盖子时关",
        LocalizedStringResource("search.bluetoothSnooze.lidOnly", defaultValue: "合盖,盖子"),
        keys: [Prefs.bluetoothSnoozeLidOnly], demo: .pane("bluetoothSnooze.lidOnly"))
    case .bluetoothReopen:
      Self.row(
        .bluetoothSnooze, "醒来时重新打开蓝牙",
        LocalizedStringResource("search.bluetoothSnooze.reopen", defaultValue: "唤醒"),
        keys: [Prefs.bluetoothSnoozeReopen], demo: .pane("bluetoothSnooze.reopen"))
    case .smoothStrength:
      Self.row(
        .smoothScroll, "平滑程度",
        LocalizedStringResource("search.smoothScroll.strength", defaultValue: "平滑,惯性"),
        keys: [Prefs.smoothScrollStrength], demo: .pane("smoothScroll.strength"))
    case .smoothDistance:
      Self.row(
        .smoothScroll, "滚动距离",
        LocalizedStringResource("search.smoothScroll.distance", defaultValue: "速度,距离"),
        keys: [Prefs.smoothScrollSpeed], demo: .pane("smoothScroll.distance"))
    case .smoothAcceleration:
      Self.row(
        .smoothScroll, "快速拨时滚得更远",
        LocalizedStringResource("search.smoothScroll.acceleration", defaultValue: "加速,滚轮加速,快速滚动"),
        keys: [Prefs.smoothScrollAccelerates], demo: .pane("smoothScroll.acceleration"))
    case .smoothHorizontal:
      Self.row(
        .smoothScroll, "左右滚动也平滑",
        LocalizedStringResource("search.smoothScroll.horizontal", defaultValue: "横向,左右,水平滚动"),
        keys: [Prefs.smoothScrollHorizontal], demo: .pane("smoothScroll.horizontal"))
    case .smoothOptionKey:
      Self.row(
        .smoothScroll, "按住 ⌥ 时",
        LocalizedStringResource(
          "search.smoothScroll.optionKey", defaultValue: "修饰键,Option,快速滚动,精细滚动,滚慢"),
        keys: [Prefs.smoothScrollOptionAction], demo: .pane("smoothScroll.optionKey"))
    case .smoothControlKey:
      Self.row(
        .smoothScroll, "按住 ⌃ 时",
        LocalizedStringResource(
          "search.smoothScroll.controlKey", defaultValue: "修饰键,Control,快速滚动,精细滚动,滚慢,缩放"),
        keys: [Prefs.smoothScrollControlAction], demo: .pane("smoothScroll.controlKey"))
    case .smoothReverseVertical:
      Self.row(
        .smoothScroll, "鼠标上下反向",
        LocalizedStringResource(
          "search.smoothScroll.reverseVertical", defaultValue: "反向,自然滚动,滚轮反向,启动台滚轮方向"),
        keys: [Prefs.smoothScrollReverseVertical], demo: .pane("smoothScroll.reverseVertical"))
    case .smoothReverseHorizontal:
      Self.row(
        .smoothScroll, "鼠标左右反向",
        LocalizedStringResource("search.smoothScroll.reverseHorizontal", defaultValue: "反向,横向"),
        keys: [Prefs.smoothScrollReverseHorizontal], demo: .pane("smoothScroll.reverseHorizontal"))
    case .smoothExcluded:
      Self.row(
        .smoothScroll, "在这些 App 里停用",
        LocalizedStringResource(
          "search.smoothScroll.excluded", defaultValue: "停用,游戏,虚拟机,远程桌面,缩放,放大缩小"),
        demo: .pane("smoothScroll.excluded"))
    case .smoothEdges:
      Self.row(
        .smoothScroll, "屏幕边上的滚轮",
        LocalizedStringResource(
          "search.smoothScroll.edges", defaultValue: "边缘,左边,右边,上边,下边,菜单栏,亮度,音量,滚轮"),
        keys: FingerGesture.Edge.allCases.map(\.wheelEffectKey), demo: .pane("smoothScroll.edges"))
    case .keyRemappingKeyboard:
      Self.row(
        .keyRemapping, "键盘",
        LocalizedStringResource("search.keyRemapping.keyboard", defaultValue: "改键,映射,源键,目标键"),
        demo: .pane("keyRemapping.keyboard"))
    case .trackpadThreeFingers:
      Self.row(
        .trackpadGestures, "三指",
        LocalizedStringResource(
          "search.trackpadGestures.fingers",
          defaultValue: "轻点,双击,长按,手势,按下,发送快捷键,静音,系统截图,全屏,调度中心,只在App里"),
        keys: [Prefs.trackpadGestureBindings], demo: .pane("trackpadGestures.three"))
    case .trackpadFourFingers:
      Self.row(
        .trackpadGestures, "四指",
        LocalizedStringResource(
          "search.trackpadGestures.fingers",
          defaultValue: "轻点,双击,长按,手势,按下,发送快捷键,静音,系统截图,全屏,调度中心,只在App里"),
        keys: [Prefs.trackpadGestureBindings], demo: .pane("trackpadGestures.four"))
    case .trackpadFiveFingers:
      Self.row(
        .trackpadGestures, "五指",
        LocalizedStringResource(
          "search.trackpadGestures.fingers",
          defaultValue: "轻点,双击,长按,手势,按下,发送快捷键,静音,系统截图,全屏,调度中心,只在App里"),
        keys: [Prefs.trackpadGestureBindings], demo: .pane("trackpadGestures.five"))
    case .trackpadCorners:
      Self.row(
        .trackpadGestures, "角落",
        LocalizedStringResource(
          "search.trackpadGestures.corners",
          defaultValue: "左上角,右上角,左下角,右下角,单指,轻点,双击,手势,发送快捷键,静音,只在App里"),
        keys: [Prefs.trackpadGestureBindings], demo: .pane("trackpadGestures.corners"))
    case .trackpadEdges:
      Self.row(
        .trackpadGestures, "边缘滑动",
        LocalizedStringResource(
          "search.trackpadGestures.edges",
          defaultValue: "左边,右边,上边,下边,亮度,音量,切换App,快进,快退,方向键,视频,滑动,边缘,单指"),
        keys: FingerGesture.Edge.allCases.map(\.effectKey), demo: .pane("trackpadGestures.edges"))
    case .trackpadEdgeStep:
      Self.row(
        .trackpadGestures, "每步距离",
        LocalizedStringResource("search.trackpadGestures.edgeStep", defaultValue: "边缘滑动,灵敏度,步长"),
        keys: FingerGesture.Edge.allCases.map(\.stepKey), place: .advanced,
        demo: .infoPopover("trackpad.edgeStep")
      )
    case .trackpadEdgeHaptics:
      Self.row(
        .trackpadGestures, "触感",
        LocalizedStringResource(
          "search.trackpadGestures.edgeHaptics", defaultValue: "边缘滑动,震动,反馈,强劲"),
        keys: FingerGesture.Edge.allCases.map(\.hapticsKey), place: .advanced,
        demo: .infoPopover("trackpad.edgeHaptics"))
    case .trackpadEdgeFine:
      Self.row(
        .trackpadGestures, "细调",
        LocalizedStringResource(
          "search.trackpadGestures.edgeFine", defaultValue: "边缘滑动,亮度,音量,四分之一"),
        keys: FingerGesture.Edge.allCases.map(\.fineKey), place: .advanced,
        demo: .infoPopover("trackpad.edgeFine")
      )
    case .trackpadEdgeSlots:
      Self.row(
        .trackpadGestures, "切换 App 一排几个",
        LocalizedStringResource(
          "search.trackpadGestures.edgeSlots", defaultValue: "边缘滑动,切换App,图标,宽度,个数"),
        keys: FingerGesture.Edge.allCases.map(\.slotsKey), place: .advanced,
        demo: .thumbnail("trackpad.edgeSlots"))
    case .appShortcutsHold:
      Self.row(
        .appShortcuts, "按住一个键叫出来",
        LocalizedStringResource("search.appShortcuts.hold", defaultValue: "按住,长按"),
        keys: [Prefs.appShortcutsHold], demo: .pane("appShortcuts.hold"))
    case .appShortcutsKey:
      Self.row(
        .appShortcuts, "按哪个键",
        LocalizedStringResource("search.appShortcuts.key", defaultValue: "⌘,Command"),
        keys: [Prefs.appShortcutsHoldKey], demo: .pane("appShortcuts.key"))
    case .appShortcutsDelay:
      Self.row(
        .appShortcuts, "按住多久",
        LocalizedStringResource("search.appShortcuts.delay", defaultValue: "多久"),
        keys: [Prefs.appShortcutsDelay], demo: .pane("appShortcuts.delay"))
    case .menuBarTidyApps:
      Self.row(
        .menuBarTidy, "菜单栏上的图标",
        LocalizedStringResource(
          "search.menuBarTidy.apps", defaultValue: "收起,隐藏,常显,一直显示,始终隐藏,图标,App,拖,布局,排列,不会用,怎么用"),
        keys: [Prefs.menuBarTidySections, Prefs.menuBarTidyGroups],
        demo: .pane("menuBarTidy.apps"))
    case .menuBarTidyNewApps:
      Self.row(
        .menuBarTidy, "新出现的图标",
        LocalizedStringResource("search.menuBarTidy.newApps", defaultValue: "新图标,新 App,问我"),
        keys: [Prefs.menuBarTidyNewApps], place: .advanced,
        demo: .thumbnail("menuBarTidyNewApps"))
    case .menuBarTidyRehide:
      Self.row(
        .menuBarTidy, "展开后自动收回",
        LocalizedStringResource("search.menuBarTidy.rehide", defaultValue: "自动收回,自动隐藏,秒"),
        keys: [Prefs.menuBarTidyRehide], demo: .pane("menuBarTidy.rehide"))
    case .menuBarTidyCollapseOnSwitch:
      Self.row(
        .menuBarTidy, "切换 App 时收回",
        LocalizedStringResource("search.menuBarTidy.collapseOnSwitch", defaultValue: "切换,收回"),
        keys: [Prefs.menuBarTidyCollapseOnSwitch], place: .advanced,
        demo: .infoPopover("menuBarTidy.collapseOnSwitch"))
    case .menuBarTidyChevron:
      Self.row(
        .menuBarTidy, "在 Kitty 图标左边显示小箭头",
        LocalizedStringResource(
          "search.menuBarTidy.chevron", defaultValue: "小箭头,箭头,分隔,看不到小箭头,找不到箭头"),
        keys: [Prefs.menuBarTidyChevron], place: .advanced,
        demo: .infoPopover("menuBarTidy.chevron"))
    case .menuBarTidyAlwaysHidden:
      Self.row(
        .menuBarTidy, "始终隐藏",
        LocalizedStringResource("search.menuBarTidy.alwaysHidden", defaultValue: "始终隐藏,双线,⌥ 点,永远藏"),
        keys: [Prefs.menuBarTidyAlwaysHidden], demo: .pane("menuBarTidy.alwaysHidden"))
    case .menuBarTidyCaptureExpands:
      Self.row(
        .menuBarTidy, "麦克风、摄像头开始用时展开",
        LocalizedStringResource("search.menuBarTidy.capture", defaultValue: "麦克风,摄像头,隐私,提示"),
        keys: [Prefs.menuBarTidyCaptureExpands], place: .advanced,
        demo: .infoPopover("menuBarTidy.capture"))
    case .menuBarTidyHover:
      Self.row(
        .menuBarTidy, "悬停在菜单栏空白处时展开",
        LocalizedStringResource("search.menuBarTidy.hover", defaultValue: "悬停,鼠标停,空白处,自动展开"),
        keys: [Prefs.menuBarTidyHover], place: .advanced,
        demo: .infoPopover("menuBarTidy.hover"))
    case .menuBarTidyHoverDelay:
      Self.row(
        .menuBarTidy, "悬停多久展开",
        LocalizedStringResource("search.menuBarTidy.hoverDelay", defaultValue: "悬停,延迟,多久,停多久"),
        keys: [Prefs.menuBarTidyHoverDelay], place: .advanced,
        demo: .infoPopover("menuBarTidy.hover"))
    case .menuBarTidyClickEmpty:
      Self.row(
        .menuBarTidy, "点菜单栏空白处展开",
        LocalizedStringResource("search.menuBarTidy.clickEmpty", defaultValue: "点空白,点击空白处,菜单栏空白"),
        keys: [Prefs.menuBarTidyClickEmpty], place: .advanced,
        demo: .infoPopover("menuBarTidy.clickEmpty"))
    case .menuBarTidyScroll:
      Self.row(
        .menuBarTidy, "在菜单栏上滚动",
        LocalizedStringResource("search.menuBarTidy.scroll", defaultValue: "滚动,滚轮,下拉,手势"),
        keys: [Prefs.menuBarTidyScroll], place: .advanced,
        demo: .infoPopover("menuBarTidy.scroll"))
    case .menuBarTidySystemRelease:
      Self.row(
        .menuBarTidy, "指针移到系统图标上时先放开",
        LocalizedStringResource(
          "search.menuBarTidy.systemRelease", defaultValue: "时钟,点不动,电池,Wi-Fi,通知中心,控制中心"),
        keys: [Prefs.menuBarTidySystemRelease], place: .advanced,
        demo: .infoPopover("menuBarTidy.systemRelease"))
    case .menuBarTidyRemembersMenus:
      Self.row(
        .menuBarTidy, "记下图标菜单里的项",
        LocalizedStringResource("search.menuBarTidy.remembersMenus", defaultValue: "搜索,菜单项,记住菜单"),
        keys: [Prefs.menuBarTidyRemembersMenus], place: .advanced,
        demo: .infoPopover("menuBarTidy.remembersMenus"))
    case .windowLayoutHotKeys:
      Self.row(
        .windowLayout, SettingsPage.hotkeys.titleResource,
        LocalizedStringResource(
          "search.windowLayout.hotKeys",
          defaultValue: "左半屏,右半屏,上半屏,下半屏,四分之一,三分之一,三分之二,最大化,居中,还原,换屏,分屏"),
        demo: .pane("windowLayout.tour"))
    case .menuBarTidyEngine:
      Self.row(
        .menuBarTidy, MenuBarTidyTab.engineTitle,
        LocalizedStringResource(
          "search.menuBarTidy.engine", defaultValue: "白名单,系统开关,允许在菜单栏中显示,时钟点不动,正在播放"),
        place: .advanced,
        demo: .infoPopover("menuBarTidy.engine"))
    case .menuBarTidySpacing:
      Self.row(
        .menuBarTidy, "图标间距",
        LocalizedStringResource("search.menuBarTidy.spacing", defaultValue: "间距,图标挤,紧凑,图标太多,刘海"),
        place: .advanced, demo: .thumbnail("menuBarTidySpacing"))
    case .menuBarTidyShowNewApps:
      Self.row(
        .menuBarTidy, "刚打开的 App 先露 8 秒",
        LocalizedStringResource("search.menuBarTidy.showNewApps", defaultValue: "新打开,启动时露出,刚打开"),
        keys: [Prefs.menuBarTidyShowNewApps], place: .advanced,
        demo: .infoPopover("menuBarTidy.showNewApps"))
    case .menuBarTidyProfiles:
      Self.row(
        .menuBarTidy, "配置档",
        LocalizedStringResource("search.menuBarTidy.profiles", defaultValue: "配置档,预设,外接屏,切换名单"),
        place: .advanced,
        demo: .infoPopover("menuBarTidy.profiles"))
    case .menuBarTidyPresent:
      Self.row(
        .menuBarTidy, "演示模式",
        LocalizedStringResource("search.menuBarTidy.present", defaultValue: "演示,隐私,敏感,录屏,投屏,共享屏幕"),
        place: .advanced,
        demo: .infoPopover("menuBarTidy.present"))
    case .menuBarTidyPresentAuto:
      Self.row(
        .menuBarTidy, "Kitty 截图、录屏和投屏时自动打开",
        LocalizedStringResource("search.menuBarTidy.presentAuto", defaultValue: "演示,截图,录屏,投屏,镜像"),
        keys: [Prefs.menuBarTidyPresentAuto], place: .advanced,
        demo: .infoPopover("menuBarTidy.presentAuto"))
    case .menuBarTidyClick:
      Self.row(
        .menuBarTidy, "点小箭头",
        LocalizedStringResource("search.menuBarTidy.click", defaultValue: "面板,刘海,点击,第二条栏"),
        keys: [Prefs.menuBarTidyClick], demo: .pane("menuBarTidy.click"))
    case .menuBarTidyGrid:
      Self.row(
        .menuBarTidy, "面板布局",
        LocalizedStringResource("search.menuBarTidy.grid", defaultValue: "紧凑横条,网格,五列,图标,横排,分区"),
        keys: [Prefs.menuBarTidyGrid], place: .advanced,
        demo: .thumbnail("menuBarTidyGrid"))
    case .menuBarTidyPanelPlace:
      Self.row(
        .menuBarTidy, "快捷键打开的面板",
        LocalizedStringResource("search.menuBarTidy.panelPlace", defaultValue: "面板,位置,指针,屏幕上方"),
        keys: [Prefs.menuBarTidyPanelPlace], place: .advanced,
        demo: .thumbnail("menuBarTidyPanelPlace"))
    case .islandMenuBarIcons:
      Self.row(
        .island, "列出收起的菜单栏图标",
        LocalizedStringResource("search.island.menuBarIcons", defaultValue: "菜单栏,收纳,收起的图标"),
        keys: [Prefs.islandMenuBarIcons], demo: .pane("island.menuBarIcons"))
    case .menuBarTidyReset:
      Self.row(
        .menuBarTidy, "出了问题",
        LocalizedStringResource(
          "search.menuBarTidy.reset", defaultValue: "一键还原,还原,恢复,改回,修复,误操作,全部显示,系统设置,永远不显示"),
        demo: .pane("menuBarTidy.reset"))
    case .islandNowPlaying:
      Self.row(
        .island, "在刘海上显示正在播放",
        LocalizedStringResource("search.island.nowPlaying", defaultValue: "正在播放,音乐,封面,切歌"),
        keys: [Prefs.islandNowPlaying], place: .subpage(.islandMedia),
        demo: .pane("island.nowPlaying"))
    case .islandTrackPeek:
      Self.row(
        .island, "换歌时显示歌名", LocalizedStringResource("search.island.trackPeek", defaultValue: "歌名"),
        keys: [Prefs.islandTrackPeek], place: .subpage(.islandMedia),
        demo: .pane("island.trackPeek"))
    case .islandMediaColor:
      Self.row(
        .island, "跳动条和进度条的颜色",
        LocalizedStringResource("search.island.mediaColor", defaultValue: "封面,颜色"),
        keys: [Prefs.islandMediaColor], place: .subpage(.islandMedia),
        demo: .pane("island.mediaColor"))
    case .islandMusicFavorite:
      Self.row(
        .island, "播放卡片上显示收藏按钮",
        LocalizedStringResource("search.island.musicFavorite", defaultValue: "收藏,音乐"),
        keys: [Prefs.islandMusicFavorite], place: .subpage(.islandMedia),
        demo: .pane("island.musicFavorite"))
    case .islandHidesWhenActive:
      Self.row(
        .island, "正在用放歌的 App 时不显示", keys: [Prefs.islandNowPlayingHidesWhenActive],
        place: .subpage(.islandMedia), demo: .pane("island.hidesWhenActive"))
    case .islandNextEvent:
      Self.row(
        .island, "在刘海上显示下一个日程",
        LocalizedStringResource("search.island.nextEvent", defaultValue: "日程,日历,会议"),
        place: .subpage(.islandCalendar), demo: .pane("island.nextEvent"))
    case .islandNextEventLead:
      Self.row(
        .island, "提前多久显示",
        LocalizedStringResource("search.island.nextEventLead", defaultValue: "日程,日历,会议,提前,倒数"),
        keys: [Prefs.islandNextEventLead], place: .subpage(.islandCalendar),
        demo: .pane("island.nextEventLead"))
    case .islandEventAlert:
      Self.row(
        .island, "日程开始时",
        LocalizedStringResource("search.island.eventAlert", defaultValue: "日程,会议,边框,全屏,加入会议"),
        keys: [Prefs.islandEventAlert], place: .subpage(.islandCalendar),
        demo: .pane("island.eventAlert"))
    case .islandEventChime:
      Self.row(
        .island, "日程开始时响一声",
        LocalizedStringResource("search.island.eventChime", defaultValue: "日程"),
        keys: [Prefs.islandEventChime], place: .subpage(.islandCalendar),
        demo: .pane("island.eventChime"))
    case .islandHourlyChime:
      Self.row(
        .island, "整点报时", LocalizedStringResource("search.island.hourlyChime", defaultValue: "报时"),
        keys: [Prefs.islandHourlyChime], place: .subpage(.islandCalendar),
        demo: .pane("island.hourlyChime"))
    case .islandCalendar:
      Self.row(
        .island, "点刘海打开时显示月历",
        LocalizedStringResource("search.island.calendar", defaultValue: "月历,日历"),
        keys: [Prefs.islandCalendar], place: .subpage(.islandCalendar),
        demo: .pane("island.calendar"))
    case .islandCalendarDots:
      Self.row(
        .island, "月历上标出有日程的日子",
        LocalizedStringResource("search.island.calendarDots", defaultValue: "月历"),
        keys: [Prefs.islandCalendarDots], place: .subpage(.islandCalendar),
        demo: .pane("island.calendarDots"))
    case .islandCalendarColors:
      Self.row(
        .island, "用日历的颜色",
        LocalizedStringResource("search.island.calendarColors", defaultValue: "日历,颜色"),
        keys: [Prefs.islandCalendarColors], place: .subpage(.islandCalendar),
        demo: .pane("island.calendarColors"))
    case .islandShowDeclined:
      Self.row(
        .island, "显示已拒绝的日程",
        LocalizedStringResource("search.island.showDeclined", defaultValue: "日程,拒绝"),
        keys: [Prefs.islandShowDeclined], place: .subpage(.islandCalendar),
        demo: .pane("island.showDeclined"))
    case .islandKeyLevels:
      Self.row(
        .island, "按音量键、亮度键时显示在刘海上",
        LocalizedStringResource("search.island.keyLevels", defaultValue: "音量,亮度,静音"),
        place: .subpage(.islandLevels), demo: .pane("island.keyLevels"))
    case .islandLevelStay:
      Self.row(
        .island, "停多久", LocalizedStringResource("search.island.levelStay", defaultValue: "音量,亮度"),
        keys: [Prefs.islandLevelStay], place: .subpage(.islandLevels),
        demo: .pane("island.levelStay"))
    case .islandLevelAccent:
      Self.row(
        .island, "细条用强调色",
        LocalizedStringResource("search.island.levelAccent", defaultValue: "音量,亮度"),
        keys: [Prefs.islandLevelAccent], place: .subpage(.islandLevels),
        demo: .pane("island.levelAccent"))
    case .islandLevelPercent:
      Self.row(
        .island, "细条旁边显示百分比",
        LocalizedStringResource("search.island.levelPercent", defaultValue: "音量,亮度,百分比"),
        keys: [Prefs.islandLevelPercent], place: .subpage(.islandLevels),
        demo: .pane("island.levelPercent"))
    case .islandFocus:
      Self.row(
        .island, "在刘海上显示专注模式",
        LocalizedStringResource("search.island.focus", defaultValue: "专注模式,勿扰,睡眠"),
        keys: [Prefs.islandFocus], place: .subpage(.islandFocus), demo: .pane("island.focus"))
    case .islandFocusPinned:
      Self.row(
        .island, "开着时一直挂在刘海上",
        LocalizedStringResource("search.island.focusPinned", defaultValue: "专注模式"),
        keys: [Prefs.islandFocusPinned], place: .subpage(.islandFocus),
        demo: .pane("island.focusPinned"))
    case .islandFocusSleepSound:
      Self.row(
        .island, "睡眠模式打开时响一声",
        LocalizedStringResource("search.island.focusSleepSound", defaultValue: "专注模式,睡眠"),
        keys: [Prefs.islandFocusSleepSound], place: .subpage(.islandFocus),
        demo: .pane("island.focusSleepSound"))
    case .islandFocusWaveform:
      Self.row(
        .island, "跳动条换成专注模式的图标",
        LocalizedStringResource("search.island.focusWaveform", defaultValue: "专注模式"),
        keys: [Prefs.islandFocusWaveform], place: .subpage(.islandFocus),
        demo: .pane("island.focusWaveform"))
    case .islandFocusQuiet:
      Self.row(
        .island, "专注模式时不弹系统提示",
        LocalizedStringResource("search.island.focusQuiet", defaultValue: "专注模式"),
        keys: [Prefs.islandFocusQuiet], place: .subpage(.islandFocus),
        demo: .pane("island.focusQuiet"))
    case .islandActions:
      Self.row(
        .island, "快捷动作", LocalizedStringResource("search.island.actions", defaultValue: "那一张,排序"),
        keys: [Prefs.islandActionOrder, Prefs.islandActionsOff], place: .subpage(.islandActions),
        demo: .pane("island.actions"))
    case .islandShowsHistory:
      Self.row(
        .island, "列出最近的提示",
        LocalizedStringResource("search.island.showsHistory", defaultValue: "通知"),
        keys: [Prefs.islandShowsHistory], demo: .pane("island.showsHistory"))
    case .islandShelf:
      Self.row(
        .island, "文件暂存",
        LocalizedStringResource(
          "search.island.shelf", defaultValue: "暂存,拖文件,文件架,隔空投送,共享,临时存放,shelf"),
        keys: [Prefs.islandShelf], demo: .pane("island.shelf"))
    case .islandDisplay:
      Self.row(
        .island, "显示在",
        LocalizedStringResource(
          "search.island.display", defaultValue: "主显示器,外接显示器,显示器,没有刘海,假刘海"),
        keys: [Prefs.islandDisplay], demo: .pane("island.display"))
    case .islandIdleNotch:
      Self.row(
        .island, "空闲时也显示",
        LocalizedStringResource(
          "search.island.idleNotch", defaultValue: "一直显示,常驻,假刘海,黑色刘海,外接显示器,主显示器,hover"),
        keys: [Prefs.islandIdleNotch], demo: .pane("island.idleNotch"))
    case .islandNotchClicks:
      Self.row(
        .island, "点刘海打开",
        LocalizedStringResource("search.island.notchClicks", defaultValue: "那一张,点刘海"),
        keys: [Prefs.islandNotchClicks], demo: .pane("island.notchClicks"))
    case .islandHoverExpands:
      Self.row(
        .island, "停在刘海上自动展开",
        LocalizedStringResource("search.island.hoverExpands", defaultValue: "悬停,自动展开"),
        keys: [Prefs.islandHoverExpands], demo: .pane("island.hoverExpands"))
    case .islandHoverDelay:
      Self.row(.island, "停多久展开", keys: [Prefs.islandHoverDelay], demo: .pane("island.hoverDelay"))
    case .islandHaptics:
      Self.row(
        .island, "触感反馈", LocalizedStringResource("search.island.haptics", defaultValue: "触感,震动"),
        keys: [Prefs.islandHaptics], place: .advanced, demo: .infoPopover("island.haptics"))
    case .islandBlur:
      Self.row(
        .island, "展开时模糊四周", LocalizedStringResource("search.island.blur", defaultValue: "模糊"),
        keys: [Prefs.islandBlur], place: .advanced, demo: .infoPopover("island.blur"))
    case .islandOutlined:
      Self.row(
        .island, "描一圈细边", LocalizedStringResource("search.island.outlined", defaultValue: "细边,轮廓"),
        keys: [Prefs.islandOutlined], place: .advanced, demo: .infoPopover("island.outlined"))
    case .islandNoticePower:
      Self.row(
        .island, "接上、拔掉电源",
        LocalizedStringResource("search.island.noticePower", defaultValue: "电源,充电"),
        keys: [Prefs.islandNoticePower], place: .subpage(.islandNotices),
        demo: .pane("island.noticePower"))
    case .islandNoticeBattery:
      Self.row(
        .island, "电量低", LocalizedStringResource("search.island.noticeBattery", defaultValue: "电池"),
        keys: [Prefs.islandNoticeBattery], place: .subpage(.islandNotices),
        demo: .pane("island.noticeBattery"))
    case .islandNoticeHeadphones:
      Self.row(
        .island, "耳机连上",
        LocalizedStringResource("search.island.noticeHeadphones", defaultValue: "耳机,AirPods"),
        keys: [Prefs.islandNoticeHeadphones], place: .subpage(.islandNotices),
        demo: .pane("island.noticeHeadphones"))
    case .islandNoticeNetwork:
      Self.row(
        .island, "断网、网络恢复",
        LocalizedStringResource("search.island.noticeNetwork", defaultValue: "网络,Wi-Fi"),
        keys: [Prefs.islandNoticeNetwork], place: .subpage(.islandNotices),
        demo: .pane("island.noticeNetwork"))
    case .islandNoticeLowPower:
      Self.row(
        .island, "低电量模式打开、关掉",
        LocalizedStringResource("search.island.noticeLowPower", defaultValue: "低电量模式"),
        keys: [Prefs.islandNoticeLowPower], place: .subpage(.islandNotices),
        demo: .pane("island.noticeLowPower"))
    case .hotkeysShotTools:
      Self.row(
        .hotkeys, "截图时：标注工具",
        LocalizedStringResource("search.hotkeys.shotTools", defaultValue: "截图,标注"),
        demo: .pane("hotkeys.shotTools"))
    case .hotkeysShotOutput:
      Self.row(
        .hotkeys, "截图时：出图和操作",
        LocalizedStringResource("search.hotkeys.shotOutput", defaultValue: "截图,钉图,长截图,识字"),
        demo: .pane("hotkeys.shotOutput"))
    case .hotkeysPanels:
      Self.row(
        .hotkeys, "面板里的按键",
        LocalizedStringResource("search.hotkeys.panels", defaultValue: "速查,恢复默认,全部恢复默认,还原快捷键"),
        demo: .pane("hotkeys.panels"))
    case .hotkeysBlocked:
      Self.row(
        .hotkeys, "在这些 App 里停用",
        LocalizedStringResource("search.hotkeys.blocked", defaultValue: "停用,屏蔽,不响应"),
        demo: .pane("hotkeys.blocked"))
    case .hotkeysSecureInput:
      Self.row(
        .hotkeys, "输密码时加按 ⌃",
        LocalizedStringResource("search.hotkeys.secureInput", defaultValue: "密码,安全输入,不响应,没反应"),
        keys: [Prefs.hotkeysSecureInputFallback], demo: .pane("hotkeys.secureInput"))
    case .hotkeysMouse:
      Self.row(
        .hotkeys, "鼠标按键",
        LocalizedStringResource(
          "search.hotkeys.mouse",
          defaultValue: "鼠标,中键,侧键,侧边键,鼠标键,按键,前进键,后退键,按键映射,鼠标按键映射,鼠标映射,侧键映射,改鼠标键,鼠标改键,鼠标侧键"),
        keys: [Prefs.mouseButtonBindings], demo: .pane("hotkeys.mouse"))
    case .aboutAutoCheck:
      Self.row(
        .about, "自动检查更新", LocalizedStringResource("search.about.autoCheck", defaultValue: "更新"),
        keys: [Prefs.updateAutoCheck], demo: .pane("about.autoCheck"))
    case .aboutInstallOnQuit:
      Self.row(
        .about, "在后台下载新版本，退出时安装",
        LocalizedStringResource("search.about.installOnQuit", defaultValue: "更新,下载"),
        keys: [Prefs.updateInstallOnQuit], demo: .pane("about.installOnQuit"))
    case .aboutEarlyAccess:
      Self.row(
        .about, "抢先体验",
        LocalizedStringResource("search.about.earlyAccess", defaultValue: "更新,预发布,测试版,beta"),
        keys: [Prefs.updateEarlyAccess], demo: .pane("about.earlyAccess"))
    }
  }

  var page: SettingsPage { info.page }

  var place: Place { info.place }

  var demo: SettingsDemo { info.demo }

  /// 侧栏结果那一行下面写的位置：页名，挪进子页、「高级…」的写成「截图 › 截图历史」「截图 · 高级」
  var location: String {
    switch place {
    case .page: page.title
    case .subpage(let subpage): subpage.location
    case .advanced: page.advancedTitle
    }
  }

  /// 这一页的「高级…」表单里有没有新功能（WhatsNew 按行的标题认）：按钮左边挂「新」
  static func advancedIsNew(on page: SettingsPage, fresh: Set<String>) -> Bool {
    allCases.contains {
      $0.page == page && $0.place == .advanced
        && WhatsNew.marks(section: $0.info.title, of: page, in: fresh)
    }
  }

  /// 这个子页里有没有新功能：推进行标题后挂「新」（新功能标在子页名上的也算，如 0.9.0 的「正在播放」）
  static func subpageIsNew(_ subpage: SettingsSubpage, fresh: Set<String>) -> Bool {
    WhatsNew.marks(section: subpage.title, of: subpage.page, in: fresh)
      || allCases.contains {
        $0.place == .subpage(subpage)
          && WhatsNew.marks(section: $0.info.title, of: subpage.page, in: fresh)
      }
  }

  /// 这台 Mac 上、这会儿页面上有没有这一行（只在 macOS 26 上的、15.4 起才有的、多块屏才有的、截图功能开着才有的）：
  /// 没有的不列进搜索结果——点了只会换到一页、找不到那一行。跟着一个开关才露出来的另见 landing
  var isShown: Bool {
    switch self {
    case .generalDockIcon: ProcessInfo.processInfo.operatingSystemVersion.majorVersion == 26
    case .generalClipboardAccess:
      if #available(macOS 15.4, *) { true } else { false }
    case .notesDeckDisplay: NSScreen.screens.count > 1
    case .hotkeysShotTools, .hotkeysShotOutput: Feature.screenshot.isOn
    // 菜单栏收纳：15–26 上图标归哪段看它在哪条线左边，没有「新出现的图标」；分隔线不藏麦克风提示（第 2 批）
    case .menuBarTidyNewApps, .menuBarTidyCaptureExpands, .menuBarTidySystemRelease,
      .menuBarTidyProfiles, .menuBarTidyEngine:
      !MenuBarTidy.usesDividers
    case .islandMenuBarIcons: Feature.menuBarTidy.isOn
    default: true
    }
  }

  /// 选了这一项落到哪一行：跟着一个开关才露出来、这会儿藏着的，落到那个开关上（开了它才看得到）。defaults：单测给临时的
  func landing(_ defaults: UserDefaults = .standard) -> SettingsItem {
    switch self {
    case .screenshotHistoryDays, .screenshotHistorySize:
      defaults.bool(forKey: Prefs.shotHistory) ? self : .screenshotHistory
    // 「叫出晾衣绳」只在截完图挂到晾衣绳上时才有
    case .screenshotClotheslineReveal:
      Prefs.ShotPlacement.current(defaults) == .clothesline ? self : .screenshotPlacement
    case .generalMirror: SettingsBackup.isEnabled(defaults) ? self : .generalBackup
    // 换掉了系统的 ⌘Tab，「按 ⌘Tab 时也显示」那一行不列（DockPreviewTab）
    case .dockPreviewCmdTab:
      defaults.bool(forKey: Prefs.dockPreviewReplaceCmdTab) ? .dockPreviewReplaceCmdTab : self
    // 切换窗口：「同一个 App 合成一格」只在 App 图标样式时有、「缩略图下面写窗口标题」只在缩略图样式时有，别的样式落到「样式」
    case .dockPreviewSwitcherMerges:
      defaults.string(forKey: Prefs.dockPreviewSwitcherLook) == SwitcherOptions.Look.icons.rawValue
        ? self : .dockPreviewSwitcherLook
    case .dockPreviewSwitcherTitles:
      (defaults.string(forKey: Prefs.dockPreviewSwitcherLook)
        ?? SwitcherOptions.Look.thumbnails.rawValue)
        == SwitcherOptions.Look.thumbnails.rawValue ? self : .dockPreviewSwitcherLook
    // 「其他电脑」只在同步开着时有
    case .generalSyncPeers:
      defaults.string(forKey: Prefs.notesSyncFolder) != nil ? self : .generalSync
    default: self
    }
  }

  /// 标题的几种说法：当前语言的、中文原文（英文界面里打中文也找得到，同 SettingsPage.titles）
  var titles: [String] { Self.words[self]?.titles ?? [] }

  /// 一项拿来比的词
  private struct Words {
    /// 标题：当前语言的、中文原文
    let titles: [String]
    /// 搜索词（两种语言）和子页名
    let keywords: [String]
    /// 启动器那一套（LauncherItem.searchTerms）：标题、中文、英文、全拼、搜索词（折叠过），和首字母
    let names: [String]
    let initials: [String]
    /// 标题、搜索词折叠好的（LauncherMatch.fold）：每打一个字都要和全部 271 项比，折叠只在这里做一次
    let foldedTitles: [String]
    let foldedKeywords: [String]
  }

  /// 界面语言要重新打开才换：每项的词算一次就够（每打一个字都要扫一遍全部）
  private static let words: [SettingsItem: Words] =
    Dictionary(
      uniqueKeysWithValues: allCases.map { item in
        let info = item.info
        let lists = info.keywords.map { [String(localized: $0), $0.chinese] } ?? []
        var keywords = lists.flatMap {
          $0.split(separator: ",").map { $0.trimmingCharacters(in: .whitespaces) }
        }
        // 子页的名字（「音量与亮度」「查词与朗读」）算在这个子页第一行的搜索词里：搜它落进那个子页
        if case .subpage(let subpage) = info.place,
          allCases.first(where: { $0.place == .subpage(subpage) }) == item
        {
          keywords += [String(localized: subpage.title), subpage.title.chinese]
        }
        let title = String(localized: info.title)
        let titles = [title, info.title.chinese]
        let terms = LauncherItem.searchTerms(title, info.title, aliases: keywords)
        return (
          item,
          Words(
            titles: titles, keywords: keywords, names: terms.names, initials: terms.initials,
            foldedTitles: titles.map(LauncherMatch.fold),
            foldedKeywords: keywords.map(LauncherMatch.fold))
        )
      })

  /// 先把全部项的词算好（约 0.1 s，拼音转写占大头）：开机闲下来时做（AppDelegate.prewarmPanels），别等到启动器里第一次
  /// 打够两个字时现算（2026-12-11 用户说 0.11.0 启动器打字卡：那一下原来卡 1.4 s，见 LocalizedStringResource.english）
  static func prepareSearch() { _ = words.count }

  /// 打的字，每一项都要用的几样先算好
  private struct Query {
    let folded: String
    /// 第 3 档启动器打分用的（折叠、切好一次，别对每一项都折叠一遍）
    let match: LauncherMatch.Query
    /// 第 3 档算不算（LauncherMatch.isLongEnough），夹在名字中间的算不算（带汉字或至少 4 个字母）
    let loose: Bool
    let looseMiddle: Bool
    /// 第 4 档按顺序认的那几个字（折叠过、去掉空白）；不按顺序认时 nil
    let inOrder: [Character]?

    init(_ text: String) {
      folded = LauncherMatch.fold(text)
      match = LauncherMatch.Query(text)
      loose = LauncherMatch.isLongEnough(text)
      let han = text.contains(/\p{Han}/)
      looseMiddle = han || text.filter { !$0.isWhitespace }.count >= 4
      inOrder = SettingsItem.inOrderCharacters(text, han: han)
    }
  }

  /// 对上了哪一档（越小越靠前）：0 标题以它开头、1 标题里有、2 只有搜索词里有；后两档是 12-08 可发现性 S2 放宽的、排在
  /// 最后：3 照启动器的匹配（空格隔开的几个词各自对上、拼音、首字母、中文界面里打英文），4 不打空格的中文按顺序出现在
  /// 标题里（appearsInOrder）；nil 没对上。前三档都按折叠过的比（不分大小写、全半角、变音符号）
  func rank(_ query: String) -> Int? { rank(Query(query)) }

  private func rank(_ query: Query) -> Int? {
    guard let words = Self.words[self] else { return nil }
    if words.foldedTitles.contains(where: { $0.hasPrefix(query.folded) }) { return 0 }
    if words.foldedTitles.contains(where: { LauncherMatch.contains($0, query.folded) }) { return 1 }
    if words.foldedKeywords.contains(where: { LauncherMatch.contains($0, query.folded) }) {
      return 2
    }
    if Self.loosely(query, words: words) { return 3 }
    guard let wanted = query.inOrder else { return nil }
    return Self.appearsInOrder(wanted, inFolded: words.foldedTitles) ? 4 : nil
  }

  /// 第 3 档：启动器的打分。只是某个名字中间夹着它（40 分）的，要带汉字或者至少 4 个字母才算——拼音是连写的全拼，
  /// 「ai」「an」「ji」这种两三个字母夹在几十行的拼音中间，侧栏会列出几乎所有页（评审实测「an」多 163 行）；
  /// 拼音开头、词的开头、首字母（≥ 50 分）照算
  private static func loosely(_ query: Query, words: Words) -> Bool {
    guard query.loose else { return false }
    let score = LauncherMatch.score(query.match, names: words.names, initials: words.initials)
    return score >= 50 || (score > 0 && query.looseMiddle)
  }

  /// 中文的字按顺序出现在某个标题里（下面那个的单测入口）
  static func appearsInOrder(_ query: String, in titles: [String]) -> Bool {
    guard let wanted = inOrderCharacters(query, han: query.contains(/\p{Han}/)) else {
      return false
    }
    return appearsInOrder(wanted, inFolded: titles.map(LauncherMatch.fold))
  }

  /// 第 4 档按顺序认的那几个字：带汉字、去掉空白后至少 3 个字才认
  private static func inOrderCharacters(_ query: String, han: Bool) -> [Character]? {
    guard han else { return nil }
    let wanted = Array(LauncherMatch.fold(query).filter { !$0.isWhitespace })
    return wanted.count >= 3 ? wanted : nil
  }

  /// 中文的字按顺序出现在某个标题里，中间能隔着别的字（「菜单图标」→「在菜单栏显示图标」）：用户照自己的说法打、不打空格。
  /// 3 个字起，一两个字按顺序认会搜出一大片；夹着英文的（「app里停用」）不分大小写。titles 是折叠过的
  private static func appearsInOrder(_ wanted: [Character], inFolded titles: [String]) -> Bool {
    titles.contains { title in
      var rest = wanted[...]
      for character in title where character == rest.first {
        rest = rest.dropFirst()
        if rest.isEmpty { return true }
      }
      return false
    }
  }

  /// 侧栏「设置项」那一组列多少条
  static let resultLimit = 12

  /// 搜索对上的行（侧栏最上面那一组）：标题打头的 > 标题里有的 > 只有搜索词里有的，同一档按侧栏的页序、页里按登记的
  /// 先后；侧栏里没有的页（没添加的插件、这台系统上没有的启动台）的行不列
  /// limit：侧栏那一组列多少条；算侧栏该列哪几页时不截（第 12 条以后那几行所在的页也要在）
  static func matching(
    _ query: String, hidden: Set<SettingsPage>, limit: Int = resultLimit
  ) -> [SettingsItem] {
    let text = query.trimmingCharacters(in: .whitespaces)
    guard !text.isEmpty else { return [] }
    let query = Query(text)
    let pages = SettingsPage.visible.filter { !hidden.contains($0) }
    let hits = allCases.enumerated().compactMap { index, item -> (Int, Int, Int, SettingsItem)? in
      guard item.isShown, let page = pages.firstIndex(of: item.page), let rank = item.rank(query)
      else { return nil }
      return (rank, page, index, item)
    }
    return hits.sorted { ($0.0, $0.1, $0.2) < ($1.0, $1.1, $1.2) }.prefix(limit).map(\.3)
  }
}

extension View {
  /// 设置里的一行（S7）：搜索、别处直达时滚到这里、描一圈强调色（SettingsNavigation.highlighted）
  func settingsAnchor(_ item: SettingsItem) -> some View { modifier(SettingsAnchor(item: item)) }

  /// 外面描一圈 2 pt 强调色（圆角 card、往外 6），淡入淡出；设置项锚点和「全部插件」那一行共用
  func settingsHighlight(_ isOn: Bool) -> some View { modifier(SettingsHighlight(isOn: isOn)) }

  /// 分组表单外面挂一个：要描的那一行在这张表单里时滚过去（不在的话 scrollTo 什么都不做）
  func settingsScrollTarget() -> some View { modifier(SettingsScrollTarget()) }
}

private struct SettingsAnchor: ViewModifier {
  let item: SettingsItem
  /// 截图自检单独画一页时没有导航状态
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?

  func body(content: Content) -> some View {
    // 登记成窗格的行：停上去报给右边的演示窗格（SettingsDemoPane.swift）
    if item.demo.isPane, let pane = navigation?.pane {
      content.id(item).settingsHighlight(navigation?.highlighted == item).paneRow(item, pane: pane)
    } else {
      content.id(item).settingsHighlight(navigation?.highlighted == item)
    }
  }
}

private struct SettingsHighlight: ViewModifier {
  let isOn: Bool
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  func body(content: Content) -> some View {
    content.overlay {
      RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
        .strokeBorder(Style.brand, lineWidth: 2)
        .padding(-6)
        .opacity(isOn ? 1 : 0)
        .animation(reduceMotion ? nil : Style.Curve.highlightOut, value: isOn)
        .allowsHitTesting(false)
        .accessibilityHidden(true)
    }
  }
}

private struct SettingsScrollTarget: ViewModifier {
  @Environment(SettingsPageSession.self) private var session: SettingsPageSession?
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?

  func body(content: Content) -> some View {
    ScrollViewReader { proxy in
      // 按次数认（highlightRound）：两秒内再选同一项，highlighted 没变，照样要再滚一次
      content.task(id: navigation?.highlightRound) {
        guard session?.active != false, let item = navigation?.highlighted else { return }
        // 直达时表单一次建全，等行排好再滚。切页或又点了另一项时放弃这一次。
        do { try await Task.sleep(for: .milliseconds(150)) } catch { return }
        guard !Task.isCancelled, session?.active != false, navigation?.highlighted == item else {
          return
        }
        proxy.scrollTo(item, anchor: .center)
      }
    }
  }
}
