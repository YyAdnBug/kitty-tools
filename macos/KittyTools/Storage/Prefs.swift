// 偏好键名与默认值的唯一出处（PLAN §4）。键名一经发布不改（改名会丢用户设置），新键一律 camelCase。
// 设置的导出 / 导入（SettingsArchive）按 defaults 这张表知道有哪些设置、各是什么类型：注册了默认值的键都会跟着文件走；
// 窗口位置、上次区域、「进行中」、授权状态这类每台机器各自的状态不要注册默认值。

import Foundation

enum Prefs {
  /// AppKit 原生悬停提示的初始延迟（毫秒）；GUI 入口单独注册，不进 defaults 的导出 / 同步清单。
  static let toolTipDelay = "NSInitialToolTipDelay"
  /// 外观（AppAppearance.rawValue）：system 跟随系统 / light 浅色 / dark 深色
  static let appearance = "appearance"
  /// 强调色（AccentChoice.rawValue）：system 跟随系统（默认）/ blue / purple / pink（品牌粉）/ red / orange / yellow / green / graphite
  static let accent = "accent"
  /// 在菜单栏显示图标（第 9 批 M1，默认开）；关掉后再打开一次本 App（访达 / 启动器）打开主界面，快捷键照常
  static let statusItemVisible = "statusItemVisible"
  /// macOS 26 上程序坞 / ⌘⇥ 里一直留着图标（PR #1，2026-11-12；只在 26 上有这一项，见 NSApplication.keepsDockIcon）
  static let dockIconOnTahoe = "dockIconOnTahoe"
  /// 菜单栏图标样式（StatusItem.IconStyle.rawValue）：template 单色剪影（默认）/ color 彩色 App 图标（第 9 批 M2；2026-12-08 删过，
  /// 没发布，12-12 用户「默认还是灰色、设置里留给用户选」恢复原样）
  static let statusItemStyle = "statusItemStyle"
  /// 主界面（2026-11-28 issue #60，设置 › 通用 › 菜单栏）：格子挪过的先后、藏掉的格子（都是一行一个编号 = Home.Tile.id，
  /// 读的时候过 Home.Layout；这一版不认识的编号留着）、按功能分组（默认开）。
  /// 空着 = 照原来的先后、全显示。跟着设置导出、同步
  static let homeOrder = "homeOrder"
  static let homeHidden = "homeHidden"
  static let homeGrouped = "homeGrouped"
  /// 放到主界面的启动器命令（issue #60 第 3 批）：一行一个命令表的编号（builtin:port、system:lock、bundled:…、script:~/…），
  /// 放的先后；拿掉就是删掉那一行。这台 Mac 上没有的（别的 Mac 上的脚本）留着、不画。跟着设置导出、同步
  static let homeCommands = "homeCommands"
  /// 左键点菜单栏图标：true 打开主界面（默认）/ false 弹出菜单，同右键（2026-12-19 用户：「设置里面是否添加一个一键关闭的按钮」）。
  /// 选哪个跟这台 Mac 无关：跟着设置导出、同步（同 homeGrouped）
  static let homeOnLeftClick = "homeOnLeftClick"
  /// 剪贴板面板点外即关；底栏图钉 / ⌘P = 把它关掉（固定）。设置页不再有这个开关（体检 A9），只存图钉状态
  static let clipboardHideOnUnfocus = "clipboardHideOnUnfocus"
  /// 启动器搜哪些浏览器的书签：开着的浏览器 id（Browsers.all 里的，换行分隔；第 12 批起一个键管全部）
  static let launcherBrowserBookmarks = "launcherBrowserBookmarks"
  /// 书签开着的浏览器里，哪些也搜浏览历史（同上，默认都关；书签开关关着的不算，体检 D8）
  static let launcherBrowserHistory = "launcherBrowserHistory"
  /// 书签默认只开 Chrome（网址是启动器里用得最多的；macOS 27 之前 Chromium 系的书签不要授权，27 起要，见 Browsers）；
  /// Safari 要完全磁盘访问权限，默认关。
  /// 新装时再加上系统默认浏览器那一家（seedNewInstall，产品体检 C2），注册的默认值不动
  static let defaultBookmarkIDs = "chrome"
  /// 启动器里提示过一次「允许读取 X 书签」了（产品体检 C2：书签开着、系统不让读时，搜索结果的第 2 行；露过一次就不再出）。
  /// 按要去的那一项记：Safari（完全磁盘访问权限）一个，别家（文件与文件夹）合用一个。这台电脑自己的状态，
  /// 不注册默认值（不跟着导出、同步走）
  static func launcherAccessHinted(_ access: Permissions.Kind) -> String {
    access == .fullDiskAccess ? "launcherSafariAccessHinted" : "launcherBrowserAccessHinted"
  }
  /// 旧键（第 12 批前每家一个开关，id、键名、当时的默认值）：migrate 里搬到上面两个列表
  static let launcherBookmarksLegacy = [
    ("chrome", "launcherBookmarksChrome", true), ("edge", "launcherBookmarksEdge", false),
    ("brave", "launcherBookmarksBrave", false),
  ]
  static let launcherHistoryChromeLegacy = "launcherHistoryChrome"
  /// 网页搜索与快捷链接列表（JSON，见 WebSearch）
  static let launcherWebSearchEngines = "launcherWebSearchEngines"
  /// 兜底搜索在有本地结果时也附在最后（默认只在没有结果时出现）
  static let launcherFallbackAlways = "launcherFallbackAlways"
  /// 空搜索框里在收藏后面列「常用」（默认开；issue #2：想要只有搜索框的关掉，有收藏时只列收藏）
  static let launcherShowsFrequent = "launcherShowsFrequent"
  /// 路径模式列文件夹时带不带隐藏的项（面板里那只眼睛、⇧⌘. 拨，不在设置里）
  static let launcherPathHidden = "launcherPathHidden"
  /// 启动器出现在哪（设置 › 启动器，2026-11-04）：同剪贴板面板的 clipboardPanelPosition（top / mouse / last）
  static let launcherPanelPosition = "launcherPanelPosition"
  /// 呼出启动器时搜索框只用英文输入法（Alfred 的 Force Keyboard；离开启动器后恢复）
  static let launcherRomanInput = "launcherRomanInput"
  /// 启动器路径模式里点过「允许读取」外接盘、网络盘（2026-11-18，PathBrowser）：之后才去读 /Volumes 下的盘（系统可能弹框）。
  /// 这台电脑自己的，**不注册默认值**（不导出、不同步）
  static let launcherVolumesAllowed = "launcherVolumesAllowed"
  /// 启动器文件搜索另外搜的文件夹（issue #107，2026-12-22，设置 › 启动器 › 搜索范围）：绝对路径的数组，加的先后。
  /// 跟着这台 Mac 插的盘走，**不注册默认值**（不导出、不同步）
  static let launcherFileFolders = "launcherFileFolders"
  /// 计算器汇率换算用的那一天的汇率表（ExchangeRates.Table 的 JSON）：取来的缓存，**不注册默认值**（不导出、不同步）
  static let launcherExchangeRates = "launcherExchangeRates"
  /// 计算器汇率换算用过的货币（代码，最近的在前，最多 8 种）：货币候选排前面；这台电脑自己的，**不注册默认值**
  static let launcherRecentCurrencies = "launcherRecentCurrencies"
  /// 启动器的脚本命令（2026-11-07 拍板 E2，默认开）：关掉后自带的和自己的脚本都不出现，内置命令不受影响
  static let launcherScripts = "launcherScripts"
  /// 启动器搜索、运行系统的「快捷指令」（第四轮体检 X10，默认开；SystemShortcuts）
  static let launcherShortcuts = "launcherShortcuts"
  /// 脚本命令另外添加的文件夹（换行分隔的路径，ScriptLibrary）：这台电脑自己的路径，**不注册默认值**（不导出、不同步）
  static let scriptFolders = "scriptFolders"
  /// 跑脚本用的 PATH：从用户的登录 shell 读到的那一份（ScriptRunner）；这台电脑自己的，**不注册默认值**
  static let scriptShellPath = "scriptShellPath"
  /// 启动器「命令」表里改过的别名（JSON：编号 → 别名，"" = 不要别名；LauncherCommands.Settings）：注册默认值 ""，跟着设置
  /// 导出、同步（拍板 E1：只是设置；别的 Mac 上没有那个脚本就先留着不用）
  static let launcherCommandAliases = "launcherCommandAliases"
  /// 应用别名（AppAliases，JSON：bundle id / 路径 → 逗号分隔的别名）；跟着设置导出、同步。
  static let launcherAppAliases = "launcherAppAliases"
  /// 启动器「命令」表里关掉的（一行一个编号）：同上
  static let launcherCommandsOff = "launcherCommandsOff"
  /// 启动器「命令」表里每条命令的快捷键（JSON：编号 → 组合；脚本命令第三轮 D1，LauncherModel.commandHotKeys）：同上，
  /// 读的时候按录制框的规矩过一遍（文件、同步来的是不可信输入）；别的 Mac 上没有那条脚本就不注册
  static let launcherCommandHotKeys = "launcherCommandHotKeys"
  /// 在这些 App 里停用快捷键（一条一个 App：「bundle id」或「bundle id|动作,动作」，HotKeyBlock；2026-11-10）：注册默认值 []，
  /// 跟着设置导出、备份、同步走（同剪贴板「不记录」的 App）
  static let hotKeyBlockedApps = "hotKeyBlockedApps"
  /// 鼠标按键（issue #92，2026-12-13）：中键、侧键各做什么，一行一颗「4=action:clipboard」「3.2048=command:<编号>」
  /// （MouseButtonBindings）。注册默认值 ""（一颗都不设）：跟着导出、备份；不同步（SettingsSync.localKeys：要这台的辅助功能授权、
  /// 各台接的鼠标不一样，同平滑滚动的反向）
  static let mouseButtonBindings = "mouseButtonBindings"
  /// 别的 App 开着安全输入时，只带 ⌥ 的出字的快捷键临时多一个「加 ⌃」的（设置 › 快捷键「输密码时加按 ⌃」，默认开；
  /// 2026-12-04，issue #27 第三轮，HotKeyCenter.applyFallbacks）。nonisolated：KVO 用的 UserDefaults 属性（HotKeyCenter）读它
  nonisolated static let hotkeysSecureInputFallback = "hotkeysSecureInputFallback"
  /// 剪贴板、启动器、翻译浮窗呼出时用挤压入场（设置 › 通用「动效」，默认关；2026-09-29 用户要求三块面板统一，设置从启动器页
  /// 挪到通用页；2026-10-03 转正，去掉「实验」）
  static let panelSqueezeEntrance = "panelSqueezeEntrance"
  /// 触控板触感（设置 › 通用 › 高级「动效」，默认开；2026-12-09 手感 F1）：截图框选吸到窗口边 / 屏幕边时轻轻一下。
  /// 触感都归它，刘海岛的也是（2026-12-22 D1；以前在刘海岛页单独关过的 islandHaptics 照旧算数）
  static let haptics = "haptics"
  /// 旧键：只管启动器时的开关，migrate 里搬到 panelSqueezeEntrance
  static let launcherSqueezeEntranceLegacy = "launcherSqueezeEntrance"
  /// 便签屏幕边缘的「标签倾斜」开关（2026-10-13 加、2026-10-15 去掉：标签一律斜着）：0.5.0 测试包里存过的删掉
  static let notesDeckTiltLegacy = "notesDeckTilt"
  /// 文件搜索已经请求过桌面 / 文稿 / 下载 / iCloud 云盘的访问授权（之后才能读目录判断授权状态，读之前会弹框）
  static let folderAccessRequested = "folderAccessRequested"
  /// 翻译浮窗固定：失焦不隐藏（Esc、⌘W 照样关，体检 A9）
  static let floatingPinned = "floatingPinned"

  /// 普通历史（非收藏 / 片段）保留天数：1 / 7 / 30 / 90 / 365，0 = 永久（体检 A4：只剩这一个旋钮，条数上限的旧键不再读）。
  /// 注册的默认 7 天；新装明写成 30 天（seedNewInstall，产品体检 A7）
  static let clipboardRetentionDays = "clipboardHistoryRetentionDays"
  /// 「保留普通历史」的档位（天，0 = 永久）
  static let clipboardRetentionChoices = [1, 7, 30, 90, 365, 0]
  /// 普通图片总占用上限（MB），0 = 不限；超出时从最旧的普通图片开始删（收藏 / 片段的不算，体检 B2）
  static let clipboardImageBudgetMB = "clipboardImageCacheMaxMb"
  /// 来源 App 的 bundle ID 在这里就不记录（精确匹配，体检 A11）
  static let clipboardExcludedBundleIDs = "clipboardExcludedBundleIDs"
  /// 旧版排除列表（名称或 bundle ID 关键词，子串匹配）：只在 migrate() 里读一次，换成上面的 bundle ID 列表
  static let clipboardExcludedAppsLegacy = "clipboardExcludedApps"
  static let clipboardBlockSensitive = "clipboardBlockSensitive"
  /// 默认粘贴为纯文本：↩ / 双击 / ⌘1–9 走纯文本，⌥↩ 变「保留格式粘贴」（体检 A5；格式总是记下来，旧的采集开关不再读）
  static let clipboardPastePlain = "clipboardPastePlainByDefault"
  static let clipboardImageOCR = "clipboardImageOcr"
  static let clipboardClearOnQuit = "clipboardClearOnExit"
  static let clipboardClearOnLock = "clipboardClearOnLock"
  static let clipboardShowPreview = "clipboardShowPreview"
  /// 列表里直接显示图片（2026-11-20，默认开）：图片条目画成 64 高的图片行，选中时图在原地长大；关掉 = 24 pt 小方块
  static let clipboardImageRows = "clipboardImageRows"
  /// 检查器的链接卡联网取网页标题、头图和图标（LinkPreview）
  static let clipboardLinkPreview = "clipboardLinkPreview"
  /// 单击条目直接粘贴（设置 › 剪贴板「面板」，默认关 = 单击选中、双击粘贴）；⌘ 单击、⇧ 单击不看它，照常多选
  static let clipboardPasteOnClick = "clipboardPasteOnClick"
  /// 剪贴板面板出现在哪（设置 › 剪贴板「面板」，2026-11-04 用户要求和翻译浮窗一致）：top 鼠标所在屏的上方正中（默认）/
  /// mouse 光标右下（放不下翻到另一侧）/ last 上次拖到的地方（没拖过 = 屏幕上方）。启动器同一套（launcherPanelPosition）
  static let clipboardPanelPosition = "clipboardPanelPosition"
  /// 剪贴板面板的样子（设置 › 剪贴板「面板样式」，issue #88，2026-12-10）：list 贴在屏幕上方的列表（默认）/ cards 屏幕底部
  /// 横跨的一排卡片（ClipShelfView）。卡片样式固定在屏幕底部，不看「面板位置」「面板大小」
  static let clipboardStyle = "clipboardStyle"
  /// 列表样式的搜索框右边摆一排范围标签：全部 · 收藏 · 各个收藏夹 · 片段（设置 › 剪贴板「搜索框右边显示收藏和收藏夹」，
  /// 2026-12-16 用户要收藏做成按钮、又要默认不变：默认关 = 原来的样子，收藏夹按 Tab 筛选）。卡片样式一直有这一排，不看它
  static let clipboardListTabs = "clipboardListTabs"

  /// 源语言：没设 = 自动检测。只在翻译浮窗顶部切换，全局记住
  static let translateSource = "translateSourceLang"
  /// 目标语言：没设 = 自动（第一 ⇄ 第二语言）。只在翻译浮窗顶部切换，全局记住
  static let translateTarget = "translateTargetLang"
  /// 第一 / 第二语言（键名是 M4 起的旧名，改名会丢设置）；读取统一走 Lang.preferredPair
  static let translateFirst = "translateNativeLang"
  static let translateSecond = "translateForeignLang"
  static let translateRemoveNewlines = "translateDeleteNewline"
  /// 自动复制译文（主结果：按列表顺序第一个翻成功的服务）
  static let translateAutoCopy = "autoCopy"
  /// 截图翻译时把识别出的原文也写进剪贴板（2026-10-23 用户要的，⌘V 就能贴原文）；默认关：照旧只记进剪贴板历史、
  /// 不换掉剪贴板里原来的东西
  static let translateCopyRecognized = "translateCopyRecognized"
  /// 截图翻译（⌥S）和截图工具栏的「翻译」把译文直接盖回截图上、留在截图页里（2026-11-05，PR #5）。2026-12-30 起默认开、
  /// 开关删掉（SettingsItem.retired）；存过 false 的（特意选过「在浮窗里看」）照旧走翻译浮窗
  static let translateScreenshotOverlay = "translateScreenshotOverlay"
  /// 截图翻译盖回原图先用哪家服务（服务的 id）：没设 = 按设置里的列表顺序。只在截图页里换（翻译旁的 ▾、译文卡片上的地球），记住
  static let translateOverlayService = "translateOverlayService"
  static let translateHistoryEnabled = "translateHistoryEnabled"
  /// 翻译历史保留条数（收藏不算、永不淘汰），0 = 不限（体检 A18：1000 / 5000 / 不限，默认 5000）
  static let translateHistoryLimit = "translateHistoryLimit"
  /// 「保留条数」的档位（0 = 不限）；旧档位（100–2000）在 migrate 里挪到下一档
  static let translateHistoryLimitChoices = [1000, 5000, 0]
  /// 翻译浮窗出现的位置（体检 A13；2026-10-29 加 top 并改成默认）：top 屏幕上方（鼠标所在屏的上方正中，同启动器）/
  /// mouse 跟随鼠标（划词 / 截图翻译 / 复制即译 / 剪贴板「翻译」在光标右下）/ last 上次位置（用户拖到哪就在哪）。
  /// 输入翻译总是上次拖到的位置（top 时没拖过就在上方）。旧版本读到 top 当跟随鼠标（只认 last）
  static let translatePanelPosition = "translatePanelPosition"
  /// 翻译浮窗字号倍数（⌘+ / ⌘- / ⌘0）
  static let translateFontScale = "translateFontScale"
  /// 折叠着的服务 id（换行分隔），跨重启记住
  static let translateCollapsedServices = "translateCollapsedServices"
  /// 复制即译：复制文本后自动弹出翻译浮窗（不抢键盘）
  static let translateCopyToTranslate = "translateClipboardMonitor"
  /// 连按两下 ⌘C 才翻（产品体检 N1，默认关）：复制即译关着时，选中后快速按两次 ⌘C 弹出翻译；复制即译开着时每次复制都翻，这一项不起作用
  static let translateCopyTwice = "translateCopyTwice"
  /// 查单个词时在结果区最上面出系统词典的释义（D4）
  static let translateSystemDictionary = "translateSystemDictionary"
  /// 查单个词时大模型按词典格式回答：读音、词性释义、例句（D4）
  static let translateWordMode = "translateWordMode"
  /// 三块主面板拖出来的大小（2026-11-05 拍板 W1 W2）：宽度（pt）、启动器 / 剪贴板最多露几行（x.5）、翻译浮窗最高多高（pt）。
  /// 都是这台电脑自己的状态（屏幕不一样大），**不注册默认值**、不跟导出走；0 / 没写过 = 默认
  static let launcherPanelWidth = "launcherPanelWidth"
  static let clipboardPanelWidth = "clipboardPanelWidth"
  static let translatePanelWidth = "translatePanelWidth"
  static let launcherPanelRows = "launcherPanelRows"
  static let clipboardPanelRows = "clipboardPanelRows"
  static let translatePanelMaxHeight = "translatePanelMaxHeight"
  /// 英文单词用真人发音（有道词典的录音；关掉或取不到时用系统声音，2026-11-05 拍板 R3）
  static let translateWordRecording = "translateWordRecording"
  /// 英文单词的发音：us（美音，默认）/ uk（英音）
  static let translateWordAccent = "translateWordAccent"
  /// 朗读速度（倍数，issue #35）：Speaker.speeds 的四档之一，默认 1（正常）；所有喇叭都按它，真人录音也跟着变
  static let translateSpeechSpeed = "translateSpeechSpeed"

  /// 截图 ⌘S 快速保存的目录（设置 › 截图「快速保存到」选的；「另存为」不改它，体检 A28）；没设 = 系统截屏的存储位置
  nonisolated static let screenshotSaveDirectory = "screenshotSaveDirectory"
  /// 那个文件夹在访达里的名字（「桌面」）：选的那一刻取了存下（第五轮体检 P2，同 settingsBackupFolderName）。截图工具栏、
  /// 钉图菜单、截图历史窗口、设置页只读它，不每次去问文件夹（它可能在卡住的网络盘上）。这台电脑自己的状态：不注册默认值
  nonisolated static let screenshotSaveDirectoryName = "screenshotSaveDirectoryName"
  /// 上次截图的区域（NSStringFromRect，全局坐标）：框选时按 D、或用「截取上次区域」热键
  static let screenshotLastRegion = "screenshotLastRegion"
  /// 上次录屏的区域（同上，框选时按 D）：2026-12-30 起和截图的分开记，录一次屏不再把 ⌥X 要截的那块换掉；没录过用截图的。
  /// 这台电脑自己的状态：不注册默认值
  static let recordingLastRegion = "recordingLastRegion"
  /// 每个标注工具上次用的样式（JSON 字典，键是 Annotation.Tool 的 rawValue 字符串）；没存过的工具
  /// 由 Annotation.Style.remembered 给默认（红色中号、荧光笔黄色），不进 registerDefaults
  static let screenshotToolStyles = "screenshotToolStyles"
  /// 截图（复制、保存、钉图）时放快门声；还要系统「播放用户界面音效」开着
  static let screenshotShutterSound = "screenshotShutterSound"
  /// 截图带上鼠标指针（第四轮体检 X8，默认关；Windows ScreenshotCursor）：按快捷键那一刻的指针画进冻结帧。只管截图
  /// （截图快捷键、截取上次区域）；识字、截图翻译不带（指针会挡字）
  static let screenshotCursor = "screenshotCursor"
  /// 截图、录屏时隐藏桌面图标（第四轮体检 X9，默认关；Windows CaptureHideDesktopIcons）：访达画桌面图标的那扇窗口
  /// 不进冻结帧、不进录屏画面（ScreenCapture.desktopIconWindows）。识字、截图翻译用的同一张冻结帧，也不带
  static let captureHideDesktopIcons = "captureHideDesktopIcons"
  /// 只冻结鼠标所在的屏幕（2026-12-20 用户反馈：副屏在放视频，截主屏时不想它也停住；默认关；Windows CaptureFreezePointerScreen）：
  /// 按快捷键时只截鼠标那块屏、只在那块屏上盖遮罩，别的屏照常显示（ScreenCapture.pointerScreen）。截图、截图翻译、识字、
  /// 录屏的框选都管；截取上次区域冻结上次区域所在的那块屏
  static let captureFreezesPointerScreen = "captureFreezesPointerScreen"
  /// 截完图放哪（2026-10-26 晾衣绳拍板 B1，ShotPlacement 的 rawValue）：corner 右下角的常驻缩略图（默认，
  /// 体检 D18 原来那样）/ clothesline 挂到屏幕顶上的晾衣绳上 / none 都不要（只进历史，飞行卡片落地停 0.9 s 就滑走）
  static let screenshotPlacement = "screenshotPlacement"
  /// 晾衣绳怎么叫出来（2026-12-14 用户反馈「整条菜单栏都是触发器」，拍板 D1，ClotheslineReveal 的 rawValue）：
  /// left 刘海左边那一整段（默认；没刘海的屏是左半边）/ right 刘海右边 / whole 整条菜单栏 / off 不用悬停（只用快捷键、主界面）。
  /// 0.11.0 的默认是 middle（正中三分之一）：刘海屏上大半是刘海、再让出岛的耳朵就只剩两条窄缝，右边那条又压着菜单栏图标，
  /// 2026-12-17 用户「不是很好触发」「整个刘海的左侧都可以触发」，换成 left；存着 middle 的读出来认不得、按默认的 left
  static let clotheslineReveal = "clotheslineReveal"
  /// 指针在那一段上停住多久才叫出来（拍板 D2，秒：0.3 / 0.6 / 1，默认 0.3；同刘海岛的「停多久展开」）
  static let clotheslineRevealDelay = "clotheslineRevealDelay"
  /// 晾衣绳上挂着的、固定的那几张（截图历史的编号字符串，挂上 / 固定的先后；2026-12-11 用户「全部保留」：重新安装、
  /// 更新、重启后照旧挂着，推翻拍板 B3 的「退出即清」）。这台电脑自己的状态、**不注册默认值**（不导出、不同步：
  /// 编号只对这台的截图历史有意义）；关掉截图、「截完图放哪」换成别的时清掉（Clothesline.stop）
  static let clotheslinePegged = "clotheslinePegged"
  static let clotheslineKept = "clotheslineKept"
  /// 截图工具栏（和录屏的录制条、开录后的录制 HUD）贴选区哪边（2026-11-05 拍板，设置 › 截图「工具栏位置」）：
  /// right 栏的右边线对齐选区右边线（默认：从左上往右下拖完，✓ 就在鼠标旁边）/ center 选区下方居中（0.7.1 及之前）。
  /// 读它用 toolbarAlignsRight
  static let screenshotToolbarAlign = "screenshotToolbarAlign"
  /// 截图拷贝为（2026-11-06 拍板，设置 › 截图「截图拷贝为」）：image 剪贴板里放图像（默认）/ file 放一个 PNG 文件，
  /// 同在访达里拷贝一个文件——只搬文字和文件的跨电脑剪贴板（USB 对拷线的配套软件、有的远程工具）也传得过去。
  /// 读它用 copiesShotAsFile
  static let screenshotCopyAs = "screenshotCopyAs"
  /// 截图存成 JPG（2026-11-27 产品体检 C6，默认关；设置 › 截图 › 高级）：存储、快速保存、另存为、拖出去、拷贝成文件、
  /// 共享出去的文件是 JPG（质量 ScreenshotOutput.jpegQuality，透明处铺白）；拷贝成图像照旧是 PNG，截图历史里留的原图不跟。
  /// 读它用 ScreenshotOutput.Format.current
  nonisolated static let screenshotSavesJPEG = "screenshotSavesJPEG"
  /// 截图的文件名规则（2026-12-30，设置 › 截图 › 高级）：「{日期} {时间} {App}」这样的一句，空的 = 默认。读它用 ShotFileName.rule
  nonisolated static let screenshotFileName = "screenshotFileName"
  /// Retina 屏的截图按 1 倍大小存（产品体检 C6，默认关）：同上那几份 + 拷贝成图像都缩成点的大小（长宽各除以倍率）；
  /// 截图历史里留的原图不跟
  nonisolated static let screenshotSavesOneX = "screenshotSavesOneX"
  /// 截图「上传并拷贝链接」（2026-12-19 拍板 U1–U3，ShotUpload）：传到哪（ShotUpload.Service 的 rawValue：s3 / webdav，
  /// 没存过 = s3）、两种各自的配置（JSON，ShotUpload.S3 / ShotUpload.DAV；密钥、密码在钥匙串）、截完自动上传（默认关）。
  /// 这几样决定截图发到哪、发不发：这台电脑自己的状态、**不注册默认值**——不跟着导出 / 导入、全局同步走（别人给的文件
  /// 不该能把截图改发到他的服务器、替你打开自动上传；同截图的存储文件夹、同步的服务器）
  nonisolated static let shotUploadService = "shotUploadService"
  nonisolated static let shotUploadS3 = "shotUploadS3"
  nonisolated static let shotUploadWebDAV = "shotUploadWebDAV"
  nonisolated static let shotUploadAuto = "shotUploadAuto"
  /// 传完拷成什么（ShotUpload.LinkFormat 的 rawValue：url 网址（默认）/ markdown / html）：只管写进剪贴板的样子，跟着导出走
  nonisolated static let shotUploadFormat = "shotUploadFormat"
  /// 长截图自动滚动的速度（长截图面板按钮行上面那一行，记住上次；2026-11-04 用户反馈太快；ScrollSpeed 的 rawValue）：
  /// 每秒滚出 0.3 / 0.6 / 1.2 个选区高，normal 是默认
  static let scrollCaptureSpeed = "scrollCaptureSpeed"
  /// 框选时保持屏幕原色（2026-11-06 用户：截图时像蒙了一层粉色滤镜，取色不友好）：打开后不压暗、悬停的窗口只描边不染色、
  /// 放大镜的十字带只描边。默认关（照 Whisker 压暗 + 粉色高亮）；截图、截图翻译 / 识字、录屏的框选都管
  static let screenshotKeepsColors = "screenshotKeepsColors"
  /// 框选时显示操作提示（2026-11-17 拍板 A1–A2，默认开）：刚开始框选时屏幕上方那条 3 秒的提示（拖动框选 · 单击选中 · …）。
  /// 关掉只关这一条：操作被挡下时临时说的那一句（flashHint）照出。截图、截图翻译 / 识字、录屏的框选都管
  static let screenshotShowsHint = "screenshotShowsHint"
  /// 框选时的放大镜（2026-11-17 拍板 B1–B3，Loupe 的 rawValue）：full 放大镜和色值（默认）/ loupe 只显示放大镜 / off 不显示。
  /// 读它用 Loupe.current
  static let screenshotLoupe = "screenshotLoupe"
  /// 钉图上的字可以直接选（2026-11-17 拍板 C2，默认开）：鼠标第一次停到钉图上时用系统的实况文本认出图里的字，字上拖动选字、
  /// ⌘C 拷贝；空白处照旧拖着挪，按住 ⌥ 在哪都能挪。关掉 = 原来的样子（任意处拖动都是挪）
  nonisolated static let pinSelectsText = "pinSelectsText"
  /// 钉图藏起边框和阴影（2026-12-29，issue #126，默认关）：不圆角、不描边、没有系统阴影，只剩图本身。钉图右键菜单里切换，
  /// 管所有钉图；设置里没有这一行
  static let pinHidesFrame = "pinHidesFrame"
  /// 截图工具栏上的「识字」（O）在图上选字（2026-12-16 拍板，用户要的「在截图上直接选想拷贝的字」）。2026-12-30 起默认开、
  /// 设置里那一行删掉（SettingsItem.retired）；存过 false 的（选过「拷贝全部文字」）照旧整段拷走：
  /// 在图上选字 = 遮罩里用系统的实况文本认字、把字标出来，拖动选、⌘C / ↩ 拷贝选中的（SelectionView+PickText）。
  /// 识字按钮旁的 ▾ 里另一种只管这一次，不写它；长图标注、⌥O 不跟它（照旧拷全部）
  static let screenshotPicksText = "screenshotPicksText"
  /// 截完贴进过哪几个 App（bundle id，最近的在前，ShotPaste）。这台 Mac 自己的：不注册默认值，不导出、不同步
  static let screenshotPasteApps = "screenshotPasteApps"
  /// 截图 / 录屏框选时悬停识别窗口里的元素（侧栏、列表、按钮，2026-11-08；拍板 D1 是默认开，同日用户改成默认关）：要辅助功能授权，
  /// 没授权时照旧只认窗口。关掉 = 只认窗口（原来的样子）。截图翻译 / 识字没有悬停，不管它
  static let screenshotFindsElements = "screenshotFindsElements"
  /// 识别元素时也认网页里的元素（2026-11-15 第三轮拍板 B1，子开关、默认关）：浏览器内核的 App（Chromium、Electron）
  /// 不主动交出网页里的元素，开着时第一次问一个 App 前读一次它的角色，请它打开最轻的一档辅助功能（一直开到它退出）。
  /// 总开关关着时不管它
  static let screenshotFindsWebElements = "screenshotFindsWebElements"
  /// 窗口截图带阴影（第五轮体检 N1，默认开；设置 › 截图 › 框选与截取）：单击窗口截下、出图时单独截那一扇窗口（四角透明）、
  /// 四周画上窗口阴影（WindowShot）；关着时照旧按矩形从冻结帧里裁
  static let screenshotWindowShadow = "screenshotWindowShadow"
  /// 截图圆角（点，0 = 直角，默认直角，见 screenshotCornerRadiusDefault；2026-11-20 用户：「我想要圆角，截图后图片也有圆角，设置里能调」；设置 › 截图）：
  /// 框选时的框（悬停、拖动、选中）和截出来的图（拷贝 / 存储 / 钉图，四角透明）都按它；单击的整扇窗口开着阴影时按窗口自己的。
  /// 录屏、长截图、识字 / 翻译的输入不圆
  static let screenshotCornerRadius = "screenshotCornerRadius"
  /// 截图圆角的默认值（点）：直角（2026-11-27 产品体检 A6：系统 ⌘⇧4 截的区域也是直角；圆角会切掉表格、文档四角的字和标注，
  /// 粘进不认透明的程序四角变黑 / 白）。原来跟系统窗口的圆角（11-20「和苹果统一」：15 上 10、26 起 16）——动过滑块的存着值、
  /// 不变，没动过的跟着新默认。整扇窗口开着「窗口截图带阴影」时照旧按它量出来的真实圆角（SelectionView.selectionRadius），不读它。
  /// 全 App 一套、不分系统版本（导出、同步里「没有这一项 = 默认值」）
  nonisolated static let screenshotCornerRadiusDefault: Double = 0
  /// 截图圆角能调到多大（点；滑块按 2 一格）
  nonisolated static let screenshotCornerRadii: ClosedRange<Double> = 0...24
  /// 延时截图等几秒（第五轮体检 N2，默认 5；设置 › 截图 › 高级）：按「延时截图」后倒数这么久再冻结、进框选。
  /// 读它用 screenshotDelaySeconds
  static let screenshotDelay = "screenshotDelay"
  nonisolated static let screenshotDelayChoices = [5, 10]
  /// 旧键（0.7.0 之前是「留不留常驻缩略图」一个布尔）：migrate 里升成上面那个三选一，关过它的人升级后是「都不要」
  static let screenshotShelfLegacy = "screenshotShelf"
  /// 保留截图历史（2026-10-26 拍板 B3，默认开）：关掉之后不再往历史里记，已经记下的留着（设置里另有「现在清空」）
  static let shotHistory = "shotHistory"
  /// 截图历史留多少天（拍板 A3，默认 30；0 = 不按天清）
  static let shotHistoryDays = "shotHistoryDays"
  /// 截图历史总共最多占多少 MB（拍板 A3，默认 2 GB；超了先删最旧的。0 = 不限）
  static let shotHistoryMegabytes = "shotHistoryMegabytes"
  /// 「最多占用」的档位（MB，0 = 不限）
  static let shotHistoryMegabyteChoices = [1024, 2 * 1024, 5 * 1024, 0]
  /// 旧键（0.7.0 测试版按字节存）：字节数超出设置导出 / 同步收的整数范围（0…100 万），导入、同步、恢复会把 1 / 5 GB 丢回
  /// 默认，所以换成上面按 MB 存的新键（第三轮体检 R9）——不沿用旧键名：更早的测试版收到 MB 的数会当字节用，把历史删到只剩
  /// 一条。migrate 换算一次、删掉旧键；开着同步的旧测试版那台收到旧键的墓碑，回到默认 2 GB（可以接受）
  static let shotHistoryBytesLegacy = "shotHistoryBytes"

  /// 正在录的屏的文件路径（ScreenRecorder.workFile，开录时写、收尾时删）：启动时还在 = 上次闪退了，
  /// ScreenRecorder.recover 把能播的挪进快速保存目录（录屏第 1 批，C7）
  static let screenRecordingInProgress = "screenRecordingInProgress"
  /// 正在录的音的文件路径（录音第 5 批，AudioRecorder 开录时写、收尾时删；闪退后同样由 ScreenRecorder.recover 接手）
  static let audioRecordingInProgress = "audioRecordingInProgress"
  /// 暂停过的录屏 / 录音所有段的路径（数组，issue #48；继续时写、收尾时删）：闪退后 ScreenRecorder.recover 先把它们拼成一个。
  /// 没有默认值，不进设置导出和同步
  static let screenRecordingParts = "screenRecordingParts"
  static let audioRecordingParts = "audioRecordingParts"
  /// 正在压缩的录屏的隐藏临时文件路径（数组；VideoExport.compress 开始时记、做完 / 失败 / 取消时划掉）：启动时还在 =
  /// 上次压到一半退出了，VideoExport.removePartials 删掉那几个文件（第四轮体检 E24）。没有默认值，不进设置导出和同步
  static let compressingFiles = "compressingFiles"
  /// 录屏帧率：30（默认）/ 60（设置 › 录制「录屏」，录屏第 2 批；大屏上 60 不保证满帧，PLAN §10 第 0 批实测）
  static let screenRecordFrameRate = "screenRecordFrameRate"
  /// 开录前倒数几秒：0 不倒数 / 3（默认）/ 5（拍板 R9-a；倒数不进文件）
  static let screenRecordCountdown = "screenRecordCountdown"
  nonisolated static let screenRecordCountdownChoices = [0, 3, 5]
  /// 录屏里画光标（默认开）
  static let screenRecordShowsCursor = "screenRecordShowsCursor"
  /// 录屏的清晰度和编码（第二轮体检 R1，设置 › 录制「录屏」）：ScreenRecorder.Sharpness / Codec 的 rawValue——
  /// 原始（默认，按屏幕像素）/ 标准（按 1x 点尺寸）；H.264（默认）/ HEVC
  static let screenRecordSharpness = "screenRecordSharpness"
  static let screenRecordCodec = "screenRecordCodec"
  /// 显示按键时只显示快捷键（R2，默认关 = 全部按键）：带 ⌘ / ⌃ / ⌥ 的组合、Esc、F 键才进画面，打字不显示
  nonisolated static let screenRecordKeysShortcutsOnly = "screenRecordKeysShortcutsOnly"
  /// 录制条的四个开关，记住上次（录屏第 4 批；设置页不重复，拍板 C4-a）：录系统声音（默认开）、录麦克风（默认关；
  /// 没问过授权时打开只记偏好，按开始、遮罩收起后才问）、显示点按（默认关；点按处画圈，自己画的 InputOverlay）、
  /// 显示按键（手测反馈第 2 批，默认关；按下的键显示在画面底部的胶囊里，同一个 InputOverlay。全局键盘监听要辅助功能授权：
  /// 没授权时打开只记偏好，开录时发现没授权这次不显示、写回关）
  nonisolated static let screenRecordSystemAudio = "screenRecordSystemAudio"
  nonisolated static let screenRecordMicrophone = "screenRecordMicrophone"
  nonisolated static let screenRecordShowsClicks = "screenRecordShowsClicks"
  nonisolated static let screenRecordShowsKeys = "screenRecordShowsKeys"
  /// 录制条最前面的「GIF」开关（issue #73，2026-12-08 拍板页 FrLBPS1LxvoiQ2y1hcKKr9「全部按推荐」；默认关，记住上次，设置页
  /// 不重复）：开着时不录声音（系统声音、麦克风、边录边出字三颗变灰，它们自己记的值不动）、录满 1 分钟自动停，停下后
  /// 自动转成 GIF（VideoJob）、只留 GIF；转不成 / 取消就存成录屏
  nonisolated static let screenRecordGIF = "screenRecordGIF"
  /// 录制条的「摄像头」开关（2026-12-19 拍板 R1–R2，PLAN §10「录屏叠加摄像头」；默认关，记住上次，设置页不重复）：开着时屏幕上
  /// 一个圆形的摄像头小窗（RecordCamera），录屏照常把它录进去。没问过授权时打开只记偏好，按开始、遮罩收起后才问；被拒写回关。
  /// 跟着这台 Mac 的摄像头和授权走：不同步（SettingsSync.localKeys），照常跟着导出
  nonisolated static let screenRecordCamera = "screenRecordCamera"
  /// 摄像头小窗的大小：RecordCamera.Size 的 rawValue——小 / 中（默认）/ 大（小窗悬停时下面那条控件里换）
  nonisolated static let screenRecordCameraSize = "screenRecordCameraSize"
  /// 录屏、录音用哪个麦克风（第四轮体检 X18，Windows RecordMicrophoneDevice；第七轮体检 N8 起录音也用，键名照旧）：
  /// AVCaptureDevice 的 uniqueID，没有 = 跟随系统输入。设备编号是这台 Mac 的：**不注册默认值**，不导出、不同步
  nonisolated static let screenRecordMicrophoneDevice = "screenRecordMicrophoneDevice"
  /// 录音的来源（录音第 6 批，设置 › 录制「录音」）：AudioRecorder.Source 的 rawValue——麦克风（默认）/ 系统声音 / 两者；
  /// 「两者」被拒麦克风授权时弹回「系统声音」（同录制条的麦克风开关）
  nonisolated static let audioRecordSource = "audioRecordSource"
  /// 按录音快捷键（或点菜单栏、启动器里的「录音」）后立即开始录（手测反馈第 3 批，设置 › 录制「录音」，默认关）：关着时先在
  /// 屏幕底部出录音控制条、不录，点 ● 或再按一次才开始
  static let audioRecordStartsImmediately = "audioRecordStartsImmediately"

  /// 识字后把同一段的换行合成一行（中日文直接连、其它加空格）
  static let ocrJoinLines = "ocrJoinLines"
  /// 面板收起两分钟后放掉进程内的识字模型（默认开，同原来；关掉的模型一直留着，开着截图或翻译时启动就在后台预热，
  /// AppDelegate.warmRecognitionIfKept，PR #39）
  static let ocrReleaseWhenIdle = "ocrReleaseWhenIdle"
  /// 0.10.2 及以前记「识字模型为哪个系统版本编好了」的键（PR #42 起改看缓存目录里的标记 OCR.preparationMarker）：migrate 删掉
  static let ocrPreparedSystemLegacy = "ocrPreparedSystem"

  /// 状态屏的状态列表（StatusPreset 数组的 JSON）。**不注册默认值**：没存过 / 解不出 / 为空时用自带的三个
  /// （StatusPreset.load）。照样跟着设置的导出 / 导入和每日备份走——SettingsArchive.kinds 里单独登记（文件里写成一组状态，
  /// 导入时过 StatusPreset.sanitized 再编回 JSON）。键名都带 statusScreen：单说 status 指的是菜单栏图标（StatusItem）
  nonisolated static let statusScreenPresets = "statusScreenPresets"
  /// 状态屏里有人碰了键盘鼠标时浮出退出提示（默认开；关了只剩按住 esc 两秒）
  static let statusScreenExitHint = "statusScreenExitHint"
  /// 按状态屏的全局快捷键时直接进入排在最前面的状态（默认关：先出一排预览卡片，选一个再进，StatusScreen/StatusPicker.swift）
  static let statusScreenHotKeyEntersFirst = "statusScreenHotKeyEntersFirst"
  /// 告示上的动画（Z18a，默认开）：表情动、进入时的出场、有人碰时表情甩一下、屏幕边上探出来的眼睛（有人碰时、隔一阵自己冒）。关着（或系统开着
  /// 「减弱动态效果」）时表情只显示静止画面
  static let statusScreenAnimations = "statusScreenAnimations"
  /// 上次进入的状态的 id（StatusScreen.enter 进入成功时写；选状态的面板默认选中它）。这台电脑自己的状态，
  /// **不注册默认值**：不跟着导出 / 导入走
  static let statusScreenLastPreset = "statusScreenLastPreset"

  /// 提醒列表（Reminder 数组的 JSON，PLAN §10「提醒」）。**不注册默认值**：没存过时是三条示例（都关着，Reminder.load）。
  /// 跟着设置的导出 / 导入和每日备份走——SettingsArchive.kinds 里单独登记（文件里写成一组提醒，导入时按 id 合并）
  nonisolated static let reminders = "reminders"
  /// 每条提醒处理到哪一刻、「稍后」推到几点（ReminderState 的 JSON）。这台电脑自己的状态：不注册默认值、不导出
  nonisolated static let remindersState = "remindersState"
  /// 专注模式滤镜上一次说的（ReminderFocusStyle 的 rawValue，照常时不存）：启动时问到系统之前先按它（ReminderFocus）。
  /// 这台电脑自己的状态：不注册默认值、不导出、不同步
  nonisolated static let remindersFocus = "remindersFocus"
  /// 专注模式开着时到点的提醒怎么出（ReminderFocusStyle 的 rawValue：light 只在刘海上挂图标 / hold 结束后再响 / normal 照常；
  /// 2026-11-17 拍板 B2，设置 › 提醒）：对任何专注模式都算（SystemFocus 读系统日志认出来的），某个模式的滤镜另选了的以滤镜为准。
  /// 默认 light；跟着设置导出、同步
  nonisolated static let remindersDuringFocus = "remindersDuringFocus"
  /// 开会、通话时（麦克风正被别的 App 用着）也算专注模式开着：到点的提醒照上面那一档出，日程开始时的边框 / 全屏卡降成照常，
  /// 整点报时、日程的提示音不响（第七轮体检 N6，设置 › 提醒，默认开；ReminderFocus.inCall）。跟着设置导出、同步
  nonisolated static let remindersDuringCalls = "remindersDuringCalls"
  /// 系统现在开着的专注模式（SystemFocus.Mode 的 JSON，都关了不存）：刚启动、往回查日志的那两秒先按它。这台电脑自己的状态：
  /// 不注册默认值、不导出、不同步
  nonisolated static let focusMode = "focusMode"
  /// 上面那个模式系统排好的结束时刻（Date；「直到关闭」的、都关了不存）：过了它还没听到下一条就当已经关了（issue #79）。
  /// 同上，这台电脑自己的状态
  nonisolated static let focusUntil = "focusUntil"

  /// 保持唤醒（第一个插件，2026-11-12，KeepAwake/）：屏幕也不熄（默认开；关掉只防系统睡眠）
  nonisolated static let keepAwakeDisplay = "keepAwakeDisplay"
  /// 转文字的识别语言（Locale.identifier，如 zh_CN；空 = 跟翻译的第一语言）
  nonisolated static let transcribeLanguage = "transcribeLanguage"
  /// 转文字的词表（一行一个人名、产品名、术语；纠错和总结时交给大模型，TranscriptAI.glossary）
  nonisolated static let transcribeGlossary = "transcribeGlossary"
  /// 录屏、录音时边录边出字（转文字第 5 批，拍板 L1：默认关；录制条上和设置 › 转文字是同一个开关）
  nonisolated static let transcribeLive = "transcribeLive"
  /// 让大模型改错字（拍板 A1：默认关；打开那一刻说明文字会发出去）：边录边出字时每说完一句改，按住说话松开后先改再粘（2026-12-19）
  nonisolated static let transcribeLiveCorrect = "transcribeLiveCorrect"
  /// 按住说话（转文字插件，2026-12-19 拍板 V1–V4，Transcribe/HoldToTalk.swift）：默认关——按着键时开麦克风。下面三个跟着这台 Mac
  /// （麦克风、辅助功能授权和接的键盘各台不同）：注册默认值、导出 / 导入带着，不同步（SettingsSync.localKeys）
  nonisolated static let holdToTalk = "holdToTalk"
  /// 按住哪个键（HoldToTalkKey 的 rawValue；默认 rightCommand，shortcut = 下面录的组合）
  nonisolated static let holdToTalkKey = "holdToTalkKey"
  /// 按住说话录的组合（HotKey 的 JSON；空 = 没录。HoldToTalk.storedShortcut 读时再查一遍能不能用）
  nonisolated static let holdToTalkShortcut = "holdToTalkShortcut"
  /// 保持唤醒的定时（KeepAwakePlan.Schedule 的 JSON；注册默认值 "" = 关着、工作日 9:00–18:00）：跟着设置导出，
  /// **不同步**（SettingsSync.localKeys，拍板 B4：台式机要、笔记本不一定要）
  nonisolated static let keepAwakeSchedule = "keepAwakeSchedule"
  /// 保持唤醒「这些 App 开着时」（bundle id 的数组；第七轮体检 N7，注册默认值空数组）：列表里任何一个开着就保持唤醒。
  /// 跟着设置导出，**不同步**（SettingsSync.localKeys：装了哪些 App 每台不同，同定时）
  nonisolated static let keepAwakeApps = "keepAwakeApps"
  /// 保持唤醒：锁屏后停（2026-12-17 全局优化 C1）：手动那一段停掉，定时、App 触发的解锁后接着来。0.12.0 默认开，
  /// 升级上来的人一锁屏就停、接着外接屏合盖的跟着睡（用户反馈），2026-12-29 起默认关
  nonisolated static let keepAwakeStopOnLock = "keepAwakeStopOnLock"
  /// 保持唤醒：电量低或开着低电量模式时停（C1，默认开）；阈值是下面那个（没接电源、低于它就停）
  nonisolated static let keepAwakeStopOnLowBattery = "keepAwakeStopOnLowBattery"
  /// 保持唤醒「电量低于」的阈值（%，KeepAwake.batteryThresholds 那几档，默认 20）
  nonisolated static let keepAwakeBatteryThreshold = "keepAwakeBatteryThreshold"
  /// 点「稍后」推几分钟（设置 › 提醒，默认 5，C8）
  static let remindersSnoozeMinutes = "remindersSnoozeMinutes"
  /// 挑的系统表情有动画版时自动下载（EmojiPack，2026-11-05，默认开；设置 › 状态屏 / 提醒两页各一行）
  nonisolated static let emojiPackDownloads = "emojiPackDownloads"
  /// 发表情包之前在本机试：从这台 Mac 上的临时服务器下（只认 http://127.0.0.1 / localhost，EmojiPack.remoteURL）。没有界面，
  /// defaults write 设、用完删；不注册默认值（不导出、不同步）
  nonisolated static let emojiPackTestServer = "emojiPackTestServer"
  /// 「动画表情」气泡里最近挑过的（编号，新的在前，最多 18 个 = 三行；顶上「常用」那一段）。这台电脑自己的：不注册默认值、不导出不同步
  static let emojiPackRecent = "emojiPackRecent"

  /// 全部便签窗口里正文的字号（设置 › 便签，pt；档位见 notesFontSizeChoices，默认 15）。读它走 Prefs.notesFontSize(_:)：
  /// 存了不在档位里的值（导入的文件、手改的偏好）按默认算
  static let notesFontSize = "notesFontSize"
  nonisolated static let notesFontSizeChoices = [13, 15, 17, 20]

  /// 存着的字号 → 真用的字号（纯函数）：不在档位里的回到默认 15
  nonisolated static func notesFontSize(_ stored: Int) -> CGFloat {
    CGFloat(notesFontSizeChoices.contains(stored) ? stored : 15)
  }

  /// 便签正文里的 Markdown 样式（设置 › 便签，默认开；便签第 6 批）：开着时 # 标题、**粗体**、`代码`、[链接](地址)
  /// 这些写法显示成样式，标记只在光标所在的行露出来；关掉后正文照原样显示（任务不归它管）
  static let notesMarkdown = "notesMarkdown"

  /// 便签正文的行距（设置 › 便签，NoteStyles.Spacing 的 rawValue：compact 1.2 / standard 1.45（默认）/ relaxed 1.7；
  /// 手测反馈第 4 批）：全部便签窗口、屏幕边缘的便签、浮动便签都是它。存了不认识的值按默认算（@AppStorage 的初值）
  static let notesLineSpacing = "notesLineSpacing"

  /// 屏幕边缘那叠（设置 › 便签「屏幕边缘」，便签第 3 批）。读它们一律走 NoteDeckOptions(defaults)：不认识的值按默认算。
  /// 总开关（默认开；关掉一个窗口都不建）、哪条边（right 默认 / left；按住 ⌥ 拖药丸也写它）、显示器（main 默认 /
  /// all / chosen = 指定的那一块，是哪块在 notesDeckChosenDisplay）、样式（tabs 带标题的标签，默认 / chips 只有色块）、
  /// 大小（small 0.85 / standard / large 1.25）、感应范围（点：8 / 14 默认 / 28 / 44）、一直展开、不显示药丸、
  /// 悬停预览（默认开）、悬停即打开、盖在全屏 App 上、打开的便签多大（small / medium 默认 / large / extraLarge）、
  /// 标签倾斜（默认关：正着放；开着时那一列标签每张斜 3°，2026-10-13 用户要的）
  nonisolated static let notesDeckEnabled = "notesDeckEnabled"
  nonisolated static let notesDeckEdge = "notesDeckEdge"
  nonisolated static let notesDeckDisplay = "notesDeckDisplay"
  nonisolated static let notesDeckStyle = "notesDeckStyle"
  nonisolated static let notesDeckSize = "notesDeckSize"
  nonisolated static let notesDeckSense = "notesDeckSense"
  nonisolated static let notesDeckAlwaysFanned = "notesDeckAlwaysFanned"
  nonisolated static let notesDeckHidesPill = "notesDeckHidesPill"
  nonisolated static let notesDeckPreview = "notesDeckPreview"
  nonisolated static let notesDeckOpensOnHover = "notesDeckOpensOnHover"
  nonisolated static let notesDeckOverFullScreen = "notesDeckOverFullScreen"
  nonisolated static let notesDeckNoteSize = "notesDeckNoteSize"
  /// 下面四个是这台电脑自己的状态，**不注册默认值**（不跟着导出 / 导入走）：药丸的纵向位置（0 = 可见区最上，1 = 最下；
  /// 没存过 = 0.5 正中，⌥ 拖药丸时写）、「指定某一块」指的是哪块显示器（它的名字；不在时退回主显示器）、
  /// 「便签在屏幕右边缘」那句提示说过了没有（每台电脑只说一次）、示例便签放过了没有（Notes/NoteSample.swift：
  /// 从没有过便签的人第一次给一条，只放一次）
  nonisolated static let notesDeckPosition = "notesDeckPosition"
  nonisolated static let notesDeckChosenDisplay = "notesDeckChosenDisplay"
  nonisolated static let notesDeckHintShown = "notesDeckHintShown"
  nonisolated static let notesSampleAdded = "notesSampleAdded"
  /// 浮动便签（便签第 4 批，Notes/NoteFloat.swift）记着的两样，同样是这台电脑自己的状态、**不注册默认值**：
  /// 拉过的大小（NSStringFromSize 的字符串；下次浮出来还是这么大）、固定着浮在屏幕上的那一张（字典：便签的编号 +
  /// NSStringFromRect 的位置；只有固定着的才记，重启后回到原处——NoteFloatLayout.Place）
  nonisolated static let notesFloatSize = "notesFloatSize"
  /// 0.6.0 之前只记一张的那个键：NoteFloats.restore 读成一条、删掉（同时浮几张之后记在 notesFloatPlaces）
  nonisolated static let notesFloatPlace = "notesFloatPlace"
  /// 固定着浮在屏幕上的**每一张**在哪（便签未来计划 C4，2026-10-22；一组同上的字典，NoteFloats），同样不注册默认值
  nonisolated static let notesFloatPlaces = "notesFloatPlaces"
  /// 便签纸色「最近用过」的自定义颜色（便签未来计划 B4，2026-10-22；一组 "#RRGGBB"，最近的在前、最多 8 个，
  /// NoteColorPicker）：这台电脑自己的状态、**不注册默认值**——别人给的导出文件不该换掉你的最近用过
  nonisolated static let notesRecentColors = "notesRecentColors"
  /// 便签同步（便签未来计划 A，2026-10-22；NoteSyncer）：同步的文件夹（路径字符串）和它的库编号（文件夹根上标记里的那个）。
  /// 这台电脑自己的状态、**不注册默认值**——别人给的导出文件不该改你同步到哪；没有 = 没开同步（A2 默认关）
  nonisolated static let notesSyncFolder = "notesSyncFolder"
  nonisolated static let notesSyncLibrary = "notesSyncLibrary"
  /// 连 WebDAV 服务器同步时（issue #18，2026-11-13；NoteSyncer / NoteSyncServer）：服务器上那个文件夹的网址、用户名（密码在
  /// 钥匙串 NoteSyncer.passwordKey）。这时 notesSyncFolder 是数据目录里的镜像。同样是这台电脑自己的状态、**不注册默认值**
  nonisolated static let syncServer = "syncServer"
  nonisolated static let syncServerUser = "syncServerUser"
  /// 这台电脑上不同步的几部分（全局同步 A3：设置页每类一个勾；"notes" 和 SyncRecords.Kind 的名字），同样是这台电脑自己的
  /// 状态、不注册默认值（没有 = 都同步）
  nonisolated static let syncSkipped = "syncSkipped"
  /// 设置页「同步」那一节要不要说「现在也能同步别的几类」（从只同步便签的版本升上来时存下，勾上哪一类、看过那一节就删；NoteSyncer），
  /// 同样是这台电脑自己的状态、不注册默认值
  nonisolated static let syncNewKindsHint = "syncNewKindsHint"
  /// 全部便签窗口上次用的显示方式（NotesWindowModel.Layout 的 rawValue：wall 便签墙 / list 列表；没存过 = 便签墙，
  /// 2026-10-15 手测反馈）。同窗口位置一样是这台电脑自己的状态、**不注册默认值**：不跟着导出 / 导入走
  nonisolated static let notesWindowLayout = "notesWindowLayout"
  /// 全部便签窗口「全部」的排法（NotesWindowModel.Sort：manual 手动顺序 / modified 最近修改，第四轮体检 X19；没存过 = 手动）。
  /// 同显示方式，这台电脑自己的状态、不注册默认值
  nonisolated static let notesWindowSort = "notesWindowSort"

  /// 功能开关（2026-10-21，Shell/Feature.swift）：九个功能各一个键「feature.<Feature.rawValue>」（Feature.prefsKey 拼），
  /// 注册的默认值是 Feature.defaultOn（程序坞预览关、别的开；跟着导出 / 导入的「设置」一类走）。读用 Feature.isOn
  nonisolated static let featurePrefix = "feature."
  /// 启动台原来的总开关（启动台没发布过；2026-10-21 并进功能开关 feature.launchpad，migrate 挪一次）
  static let launchpadEnabledLegacy = "launchpadEnabled"

  /// 启动台（第八族，2026-10-18，SPEC §3）：开没开是功能开关 feature.launchpad（Feature）；
  /// 一页几列几行（默认 7 × 5，范围见 choices；改了之后按新容量重新分页，SPEC R10）；布局本身（JSON 字符串，
  /// LaunchpadLayout；**注册空串默认值**，这样 SettingsArchive 的「设置」一类知道它是字符串、用户存过才跟着导出走；
  /// 空串 = 还没存过，第一次打开按系统旧启动台导入或默认排法）。捏合、触发角三个键在第 3 批加在这里
  nonisolated static let launchpadColumns = "launchpadColumns"
  nonisolated static let launchpadRows = "launchpadRows"
  nonisolated static let launchpadLayout = "launchpadLayout"
  /// 存过但读不出来的布局的原文（另存一份，出问题时还能捞回来；不注册默认值、不跟着导出）
  nonisolated static let launchpadLayoutUnreadable = "launchpadLayoutUnreadable"
  /// 拿掉过 App 之前的布局（LaunchpadLayout.Recall 的 JSON，记 7 天；不注册默认值、不跟着导出）
  nonisolated static let launchpadRecall = "launchpadRecall"
  /// 上一次导入 / 恢复默认 / 改行列数 / 关掉留空位之前的布局（设置页和岛上的「撤销」用；不注册默认值、不跟着导出）
  nonisolated static let launchpadUndoLayout = "launchpadUndoLayout"
  /// 撤销点是改行列数留的时候，改之前的 [列, 行]（第四轮体检 E12；撤销时一起换回去）。不注册默认值
  nonisolated static let launchpadUndoGrid = "launchpadUndoGrid"
  /// 认到捏合、却因为系统的捏合手势开着让给了系统的那一下，刘海岛说过没有（第四轮体检 U5，只说一次）。不注册默认值
  nonisolated static let launchpadPinchYieldTold = "launchpadPinchYieldTold"
  /// 不在启动台网格里的 App（issue #44，2026-11-22）：App 的 id（bundle id，没有的是路径）一行一个，空串 = 都显示。
  /// 排布时当成没装（LaunchpadLayout 的不变式不用改），搜索里照样搜得到；取消隐藏的接在最后一页末尾（同新装）
  nonisolated static let launchpadHiddenApps = "launchpadHiddenApps"
  /// 网格上面多一排常用的 App（issue #44，默认关 = 照 macOS 15 原样）：按系统记的使用（Spotlight 按天）+ 在 Kitty 里打开的次数排
  nonisolated static let launchpadFrequentRow = "launchpadFrequentRow"
  /// 允许留空位（issue #76，默认关 = 照 macOS 15，每页从前往后挨着排）：拖到哪一格就留在哪一格，拿走的地方空着
  nonisolated static let launchpadKeepsGaps = "launchpadKeepsGaps"
  /// 连拨滚轮时接着上一格的速度滑向新的一页（#93），不改变一格一页。
  nonisolated static let launchpadSmoothPaging = "launchpadSmoothPaging"
  /// 上下拨鼠标滚轮翻页的方向和别的 App 相反（#93）；在「鼠标上下反向」之后再反一次，只管启动台，触控板不变
  nonisolated static let launchpadWheelReversed = "launchpadWheelReversed"
  /// F4 打开启动台（2026-12-30，默认关）：Apple 键盘的 F4（放大镜键、老键盘的启动台键）换成打开启动台，AppDelegate.applyLaunchpadKey
  nonisolated static let launchpadF4 = "launchpadF4"
  /// 系统登记在 F4 上的动作现在是被本 App 关着的（同 dockPreviewCmdTabTaken）。这台 Mac 自己的状态，不注册默认值
  nonisolated static let launchpadF4Taken = "launchpadF4Taken"
  nonisolated static let launchpadColumnChoices = 5...10
  nonisolated static let launchpadRowChoices = 4...8
  /// 触控板手势（PinchFingers 的 rawValue：off / four / five，默认四指；系统的捏合还开着时我们认到也不打开，
  /// 见 mac-launchpad §6）和灵敏度（PinchRecognizer.Sensitivity 的 rawValue：tight / standard / loose）
  nonisolated static let launchpadPinchGesture = "launchpadPinchGesture"
  nonisolated static let launchpadPinchSense = "launchpadPinchSense"
  /// 触发角（LaunchpadCornerOption 的 rawValue：off / topLeft / topRight / bottomLeft / bottomRight，默认关）
  nonisolated static let launchpadCorner = "launchpadCorner"
  /// 程序坞预览：鼠标停在 App 图标上多久才弹出（毫秒；2026-11-06 用户「悬停一下再出预览」，设置 › 程序坞预览）。
  /// 只管收着时第一次弹，弹着时换图标照旧停稳 80 毫秒就换；读它用 DockPreview.showDelay（认不出的值按 400）
  nonisolated static let dockPreviewDelay = "dockPreviewDelay"
  nonisolated static let dockPreviewDelayChoices = [200, 400, 700, 1000]
  /// 程序坞预览：按 ⌘Tab 切换时也在切换器上方弹窗口预览（2026-11-06 拍板 C2，默认开；程序坞预览关着时不生效）
  nonisolated static let dockPreviewCmdTab = "dockPreviewCmdTab"
  /// 停在程序坞图标上时弹出（2026-12-14 窗口切换器拍板 B2，默认开）：只用窗口切换器的人关掉它
  nonisolated static let dockPreviewHover = "dockPreviewHover"
  /// 窗口切换器换掉系统的 ⌘Tab（2026-12-14 拍板 B3，默认关）
  nonisolated static let dockPreviewReplaceCmdTab = "dockPreviewReplaceCmdTab"
  /// 这台 Mac 上系统的 ⌘Tab 现在是被本 App 关着的（关成了记 true，还回去记 false）：闪退后下次启动认出来、该还的还回去。
  /// 这台 Mac 自己的状态，不注册默认值（不导出、不同步）
  nonisolated static let dockPreviewCmdTabTaken = "dockPreviewCmdTabTaken"
  /// 窗口切换器的外观和列法（2026-12-15 拍板页 CH6mvPSgZDrQa9mTbeXpFz，DockPreview/SwitcherOptions.swift；都跟着导出走）：
  /// 缩略图多大（SwitcherOptions.Size：auto 默认 / small / medium / large）、松开修饰键后（Release：focus 切过去，默认 / stay 一直开着）、
  /// 面板出在哪块屏（Screen：mouse 默认 / front / main）、最小化和隐藏的（Tucked：show / last 排在最后，默认 / hide）、排法
  /// （Order：recent 默认 / app）、列不列别的桌面 / 别的屏幕上的（默认都列）、列不列没有窗口的 App（默认不列）、不列的 App（bundle id）
  nonisolated static let dockPreviewSwitcherSize = "dockPreviewSwitcherSize"
  /// 第 2 批：样式（SwitcherOptions.Look：thumbnails 默认 / icons / titles）、App 图标样式里同一 App 合成一格（默认关）、
  /// 缩略图下面写标题（默认开）、角标（默认开）、出现前等多久（毫秒，0 / 100 / 200，默认 0）
  nonisolated static let dockPreviewSwitcherLook = "dockPreviewSwitcherLook"
  nonisolated static let dockPreviewSwitcherMerges = "dockPreviewSwitcherMerges"
  nonisolated static let dockPreviewSwitcherTitles = "dockPreviewSwitcherTitles"
  nonisolated static let dockPreviewSwitcherBadges = "dockPreviewSwitcherBadges"
  nonisolated static let dockPreviewSwitcherDelay = "dockPreviewSwitcherDelay"
  /// 第 3 批：预览所选窗口（默认关）
  nonisolated static let dockPreviewSwitcherPreview = "dockPreviewSwitcherPreview"
  nonisolated static let dockPreviewSwitcherRelease = "dockPreviewSwitcherRelease"
  nonisolated static let dockPreviewSwitcherScreen = "dockPreviewSwitcherScreen"
  nonisolated static let dockPreviewSwitcherTucked = "dockPreviewSwitcherTucked"
  nonisolated static let dockPreviewSwitcherOrder = "dockPreviewSwitcherOrder"
  nonisolated static let dockPreviewSwitcherSpaces = "dockPreviewSwitcherSpaces"
  nonisolated static let dockPreviewSwitcherScreens = "dockPreviewSwitcherScreens"
  nonisolated static let dockPreviewSwitcherWindowless = "dockPreviewSwitcherWindowless"
  nonisolated static let dockPreviewSwitcherExcluded = "dockPreviewSwitcherExcluded"
  /// 程序坞预览：点已经在前台、屏上有窗口的 App 的程序坞图标就收起它，再点回来（issue #75，2026-12-08，默认关；
  /// DockPreview/DockClick.swift）。键名是只做隐藏时起的，12-09 加了最小化，没改名
  nonisolated static let dockPreviewClickHide = "dockPreviewClickHide"
  /// 上面那个怎么收：DockClick.Style 的 rawValue（hide 隐藏 / minimize 最小化，默认隐藏；认不出的按隐藏）
  nonisolated static let dockPreviewClickStyle = "dockPreviewClickStyle"
  /// 有多扇窗口时怎么办：DockClick.Multiple 的 rawValue（all 全部收起，默认 / front 只收最前面的、双击收全部，只管最小化 /
  /// ignore 不收、只有一扇时才收；12-09 用户先要 front、又转来 ignore 的需求，合成这一个选单）
  nonisolated static let dockPreviewClickMultiple = "dockPreviewClickMultiple"

  /// 睡眠关蓝牙（插件，2026-11-17）：只在合上盖子时关（默认开；关掉 = 每次睡眠都关）、醒来时重新打开睡前关掉的（默认开）。
  /// 跟着导出、同步
  nonisolated static let bluetoothSnoozeLidOnly = "bluetoothSnoozeLidOnly"
  nonisolated static let bluetoothSnoozeReopen = "bluetoothSnoozeReopen"
  /// 睡眠关蓝牙：蓝牙是我们睡前关掉的、还没打开（醒来、启动时据此打开）；上次关掉、打开的时刻（秒，设置页那一行）。
  /// 这台电脑自己的状态，**不注册默认值**
  nonisolated static let bluetoothSnoozeHeld = "bluetoothSnoozeHeld"
  nonisolated static let bluetoothSnoozeOffAt = "bluetoothSnoozeOffAt"
  nonisolated static let bluetoothSnoozeOnAt = "bluetoothSnoozeOnAt"
  /// 睡眠关蓝牙：关之前连着的设备（蓝牙地址的数组，2026-12-17 全局优化 C2），醒来蓝牙打开后逐个连回、用完就删。
  /// 同上，这台电脑自己的状态，**不注册默认值**（不导出、不同步）
  nonisolated static let bluetoothSnoozeDevices = "bluetoothSnoozeDevices"

  /// 平滑滚动（插件，2026-11-17，SmoothScroll/）：平滑程度 0…100（默认 50）、滚动距离（百分比 50…300，默认 100）、
  /// 鼠标上下 / 左右反向（默认关；跟着这台 Mac 接的鼠标，不同步，SettingsSync.localKeys）、停用的 App（bundle id 的数组，
  /// 默认空；虚拟机、远程桌面、游戏不用放进来，自动照原样）
  nonisolated static let smoothScrollMode = "smoothScrollMode"
  nonisolated static let smoothScrollStrength = "smoothScrollStrength"
  nonisolated static let smoothScrollSpeed = "smoothScrollSpeed"
  nonisolated static let smoothScrollReverseVertical = "smoothScrollReverseVertical"
  nonisolated static let smoothScrollReverseHorizontal = "smoothScrollReverseHorizontal"
  nonisolated static let smoothScrollExcluded = "smoothScrollExcluded"
  /// 平滑滚动（2026-12-21 对标优化）：快速拨时滚得更远（默认开，关掉一格一行）、左右滚动也平滑（默认开）、按住 ⌥ / ⌃ 时做什么
  /// （ScrollSmoothing.ModifierAction 的原始值 raw / fast / slow，默认 raw）。跟着导出、同步
  nonisolated static let smoothScrollAccelerates = "smoothScrollAccelerates"
  nonisolated static let smoothScrollHorizontal = "smoothScrollHorizontal"
  nonisolated static let smoothScrollOptionAction = "smoothScrollOptionAction"
  nonisolated static let smoothScrollControlAction = "smoothScrollControlAction"
  /// 平滑滚动：按住 ⌘ 拨滚轮换成双指捏合、平滑缩放（2026-12-30，默认关 = 交给 App）
  nonisolated static let smoothScrollCommandZooms = "smoothScrollCommandZooms"
  /// 平滑滚动：鼠标指针顶在屏幕某条边上时拨滚轮做什么（issue #71，2026-12-05）：四个键「smoothScrollEdgeLeft」…
  /// （FingerGesture.Edge.wheelEffectKey，EdgeEffect 的原始值，只认 off / brightness / volume），默认 off，下面 defaults 里一起注册。
  /// 跟着导出；留在本机不同步（SettingsSync.localKeys：跟着这台的屏幕和鼠标，右边常贴着滚动条）
  nonisolated static let smoothScrollEdge = "smoothScrollEdge"
  /// App 快捷键（插件，2026-11-17）：按住 ⌘ 叫出来（默认开）、按住多久（毫秒，AppShortcuts.delayChoices，默认 1000；
  /// 读它走 AppShortcuts.delay，认不出的按 1 秒）。跟着导出、同步
  nonisolated static let appShortcutsHold = "appShortcutsHold"
  nonisolated static let appShortcutsDelay = "appShortcutsDelay"
  /// App 快捷键：按住哪个修饰键（ModifierTaps.Key 的 rawValue：command / option / control / shift，默认 command；2026-11-18
  /// 用户要能换）。读它走 AppShortcuts.holdKey，认不出的按 ⌘。跟着导出、同步
  nonisolated static let appShortcutsHoldKey = "appShortcutsHoldKey"
  /// 菜单栏收纳（插件，2026-12-09，PLAN §10「菜单栏收纳」）：三段名单（{bundle id: shown / hidden / alwaysHidden} 的 JSON，
  /// MenuBarSections.decode / encode；没写进去的 App 算常显）、新出现的图标归哪段（MenuBarSections.NewApps，默认常显）、
  /// 展开后几秒收回（MenuBarSections.rehideChoices，-1 = 点别处时，0 = 不自动，默认 10）、切换 App 时收回（默认关）、菜单栏上放小箭头（默认开）、
  /// 麦克风 / 摄像头开始用时展开（默认开）。都跟着导出；名单跟着这台装的 App 和屏幕，先留在本机不同步（SettingsSync.localKeys，
  /// 拍板 D15：跨 Mac 同步默认关、第 6 批做成能勾）
  nonisolated static let menuBarTidySections = "menuBarTidySections"
  nonisolated static let menuBarTidyNewApps = "menuBarTidyNewApps"
  nonisolated static let menuBarTidyRehide = "menuBarTidyRehide"
  nonisolated static let menuBarTidyCollapseOnSwitch = "menuBarTidyCollapseOnSwitch"
  /// 接着外接屏时不收起（2026-12-24，默认关；跟着导出，留在本机不同步：跟着这台接的屏）
  nonisolated static let menuBarTidyStaysOpen = "menuBarTidyStaysOpen"
  nonisolated static let menuBarTidyChevron = "menuBarTidyChevron"
  nonisolated static let menuBarTidyCaptureExpands = "menuBarTidyCaptureExpands"
  /// 菜单栏收纳第 3 批：点小箭头做什么（MenuBarSections.Click，默认 auto = 有刘海的屏上开面板）、面板开在哪
  /// （PanelPlace，默认挂在小箭头下面、小箭头关着时挂在 Kitty 图标下面；点小箭头打开的不看它）、面板里的分组（{bundle id: 分组名} 的 JSON，MenuBarSections.decodeGroups）。都跟着导出；
  /// 分组同名单留在本机（SettingsSync.localKeys）
  nonisolated static let menuBarTidyClick = "menuBarTidyClick"
  nonisolated static let menuBarTidyPanelPlace = "menuBarTidyPanelPlace"
  nonisolated static let menuBarTidyGroups = "menuBarTidyGroups"
  /// 收起 / 始终隐藏在面板里的顺序（2026-12-21，设置页那两排里拖出来的；格子 id 的 JSON 数组，MenuBarSections.decodeOrder）。
  /// 跟着导出；同名单留在本机（SettingsSync.localKeys）
  nonisolated static let menuBarTidyOrder = "menuBarTidyOrder"
  /// 菜单栏收纳第 4 批：悬停在菜单栏空白处展开、点空白处展开 / 收起、在菜单栏上滚动（往下拉展开、往上推收起），默认都关；
  /// 27 上指针移到系统图标那一段时白名单先放开（D5，默认开）；记下图标菜单里的项（D9，默认开）。都跟着导出
  nonisolated static let menuBarTidyHover = "menuBarTidyHover"
  nonisolated static let menuBarTidyClickEmpty = "menuBarTidyClickEmpty"
  nonisolated static let menuBarTidyScroll = "menuBarTidyScroll"
  nonisolated static let menuBarTidySystemRelease = "menuBarTidySystemRelease"
  nonisolated static let menuBarTidyRemembersMenus = "menuBarTidyRemembersMenus"
  /// 菜单栏收纳第 5 批：按条件露出（{bundle id: [条件]} 的 JSON，MenuBarSections.decodeConditions）、配置档（MenuBarSections.
  /// decodeProfiles 的 JSON）和此刻用的那一套（名字，空 = 默认）、演示模式时藏的敏感 App、Kitty 截图 / 录屏 / 投屏时自动开
  /// 演示模式（默认开）、刚打开的 App 先露 8 秒（默认开）。名单类的（条件、配置档、敏感 App）同三段名单留在本机
  /// （SettingsSync.localKeys），跟着导出
  nonisolated static let menuBarTidyConditions = "menuBarTidyConditions"
  nonisolated static let menuBarTidyProfiles = "menuBarTidyProfiles"
  nonisolated static let menuBarTidyProfile = "menuBarTidyProfile"
  nonisolated static let menuBarTidySensitive = "menuBarTidySensitive"
  nonisolated static let menuBarTidyPresentAuto = "menuBarTidyPresentAuto"
  nonisolated static let menuBarTidyShowNewApps = "menuBarTidyShowNewApps"
  /// 菜单栏收纳在 27 上怎么收（D2）："allowList"（白名单，没存过 = 它）/ "systemSwitch"（拨系统设置 › 菜单栏的开关，要用户选一次
  /// 控制中心的偏好文件）。跟着这台 Mac 有没有那份文件的访问：不注册默认值（不导出、不同步，导入换不了它）
  nonisolated static let menuBarTidyEngine = "menuBarTidyEngine"
  /// 系统开关方式下 Kitty 关掉了哪些 App（bundle id 的数组，MenuBarSystemSwitch 的账本）：这台 Mac 自己的，不注册默认值
  nonisolated static let menuBarTidySwitchedOff = "menuBarTidySwitchedOff"
  /// 记下来的图标菜单（MenuBarSections.decodeMenus 的 JSON）：这台 Mac 自己的，不注册默认值（不导出、不同步）
  nonisolated static let menuBarTidyMenus = "menuBarTidyMenus"
  /// 仅本机、用户手选的辅助功能兼容名单。旧的 menuBarTidyPressMethods 自动学习结果不再读。
  nonisolated static let menuBarTidyAXApps = "menuBarTidyAXApps"
  nonisolated static let menuBarTidyGrid = "menuBarTidyGrid"
  /// 照 Ice（2026-12-12 用户「尽量保持和 ice 的操作一样」）：「始终隐藏」那一段开不开（默认关，Ice 0.11.3 起新用户默认关；关着时
  /// 名单里的始终隐藏算收起，15–26 不建双线；跟着导出，同名单留在本机）、悬停多久展开（秒，MenuBarSections.hoverChoices，默认 0.4）
  nonisolated static let menuBarTidyAlwaysHidden = "menuBarTidyAlwaysHidden"
  nonisolated static let menuBarTidyHoverDelay = "menuBarTidyHoverDelay"
  /// 第一次添加时摆过了：15–26 把竖线摆到 Kitty 图标紧左边、27 把 Kitty 左边的 App 记成收起（各只做一次）。这台 Mac 自己的，不注册默认值
  nonisolated static let menuBarTidyLaidOut = "menuBarTidyLaidOut"
  /// 第一次添加时刘海岛那一句「Kitty 左边的图标收起来了」说过了（2026-12-17 全局优化 A3）；false = 排好了、还没能收下去，等着说。
  /// 这台 Mac 自己的，不注册默认值
  nonisolated static let menuBarTidyIntroduced = "menuBarTidyIntroduced"
  /// 上一次按条件自动挑的配置档（空 = 默认）：重启后还分得清此刻这一套是自动换上的还是用户自己挑的。这台 Mac 自己的，不注册默认值
  nonisolated static let menuBarTidyAutoProfile = "menuBarTidyAutoProfile"
  /// 15–26：每个图标原来在哪段（{「bundle id#第几个」: 段}），App 重开后跑了位的照它挪回去。这台 Mac 自己的，不注册默认值
  nonisolated static let menuBarTidyPlaces = "menuBarTidyPlaces"
  /// 设置 › 刘海岛「列出收起的菜单栏图标」（菜单栏收纳插件添加了才有那一排，默认开；跟着导出、同步）
  nonisolated static let islandMenuBarIcons = "islandMenuBarIcons"
  /// 键位映射插件（PR #43）：每把键盘的规则（KeyRemapping.Profile 数组的 JSON，键盘按「厂商:产品:连接方式:序列号」认）。
  /// 跟着这台 Mac 接的键盘走，**不注册默认值**：不跟着导出 / 导入、同步走（别人给的设置文件不该能改你的键）；没存过 = 没有规则
  nonisolated static let keyRemappingRules = "keyRemappingRules"
  /// 触控板手势插件（issue #59）：九种手势各绑了什么，一行一种「4.tap=action:clipboard」（TrackpadGestureBindings；默认四指轻点
  /// 是剪贴板历史，拍板 B5）。跟着导出、同步（绑什么和这台有没有触控板无关；插件添加没添加只在这台，Feature.syncsAddition）
  nonisolated static let trackpadGestureBindings = "trackpadGestureBindings"
  /// 触控板手势的边缘滑动（issue #59 E1，2026-11-30）：四条边各四个键，「trackpadEdgeLeft」（做什么，EdgeEffect 的原始值，默认 off）、
  /// 「trackpadEdgeLeftStep」（每步多远，归一化，0 = 跟着动作的默认）、「…Haptics」（触感，EdgeHaptics，默认 layered）、「…Fine」
  /// （细调，默认关）；键名在 FingerGesture.Edge.effectKey 那几个（TrackpadGestures/EdgeSlides.swift），默认值下面 defaults 里一起注册。
  /// 跟着导出；「做什么」那四个留在本机不同步（SettingsSync.localKeys：要这台的辅助功能授权、跟这台有没有触控板有关），
  /// 每步、触感、细调照常同步
  nonisolated static let trackpadEdge = "trackpadEdge"
  /// 片段展开（剪贴板的一项，2026-11-22；11-24 用户：不做成插件）：打关键词展开片段（默认开：没有片段设关键词时根本不听键盘），
  /// 在这些 App 里不展开（bundle id 的数组，默认同剪贴板「不记录」的那几个密码管理器和钥匙串访问、「密码」；密码框不用放进来，
  /// 系统本来就不让看按键）。都跟着导出、同步
  nonisolated static let clipboardSnippetExpand = "clipboardSnippetExpand"
  nonisolated static let clipboardSnippetExcluded = "clipboardSnippetExcluded"

  /// 访达右键（第十一族，2026-11-08，FinderLink）：扩展把动作交过来时带的凭证（App 第一次启动时生成，FinderLink.ensureKey；
  /// 扩展从 App 的偏好里读）。这台电脑自己的、**不注册默认值**：不跟着导出 / 导入、同步走
  nonisolated static let finderMenuKey = "finderMenuKey"
  /// 访达右键「用 X 打开」列哪几个 App（bundle id 的数组，默认只有终端；设置 › 访达右键）。扩展读同一个键，
  /// 键名和默认值在 KittyToolsFinder/FinderMenu 里抄了一份
  nonisolated static let finderOpenWithApps = "finderOpenWithApps"
  nonisolated static let finderOpenWithDefault = ["com.apple.Terminal"]
  /// 0.10.6 及以前的「全部收进一个「Kitty Tools ▸」子菜单」（2026-11-08，默认关）。2026-12-09 起每一项自己选放哪
  /// （FinderMenuItem.topKey），新版本不读这个键，只在迁移时看一眼：开着、每一项又都没存过放哪时换成每一项都收进去
  /// （FinderMenuItem.migrateLegacy）。不删、仍注册默认值：退回旧版本、和旧版本的电脑同步、导入旧版本导出的文件都照认
  nonisolated static let finderMenuGrouped = "finderMenuGrouped"
  /// 访达右键里我们的项带不带图标（issue #85，2026-12-10；设置 › 访达右键「右键菜单」，默认带）：关掉后整棵菜单一个图标都不带
  /// （macOS 15 上访达自己的项没有图标，带着的话我们的字往右错开一截）。注册了默认值，跟着导出、同步；扩展读同一个键
  /// （键名和默认值在 KittyToolsFinder/FinderMenu 里抄了一份）
  nonisolated static let finderMenuIcons = "finderMenuIcons"
  /// 访达里用 ⌘X 剪切、⌘V 移动（FinderMenu/FinderKeys.swift，issue #33，2026-11-18）：没存过 = 关；要「辅助功能」授权。
  /// 只有 App 读。跟着这台 Mac 的授权走：**不注册默认值**——不导出、不同步（同 islandKeyLevels）
  static let finderMenuKeys = "finderMenuKeys"
  /// 访达右键压缩时另外跳过的名字（设置 › 访达右键「压缩时跳过」，2026-11-13 拍板 Z1）：逗号隔开，* ? 通配，只认名字不认路径，
  /// 默认空 = 和原来一样（Mac 杂文件照旧总跳过）。只有 App 读，扩展不读；注册了默认值，跟着导出、同步（Z4）
  nonisolated static let finderCompressSkip = "finderCompressSkip"
  /// 访达右键「解压到这里」解成功后把压缩包移到废纸篓（设置 › 访达右键「压缩和解压」，2026-11-17 拍板 B2，默认关；同系统归档实用工具的
  /// 「展开后：将归档移到废纸篓」）。只有 App 读；注册了默认值，跟着导出、同步
  nonisolated static let finderTrashAfterExtract = "finderTrashAfterExtract"
  /// 列在访达右键里的脚本（issue #126，FinderMenu/FinderScripts：一条是 path、title、icon、when）：App 写、扩展读。
  /// 照着这台电脑的脚本文件夹写的、**不注册默认值**：不导出、不同步
  nonisolated static let finderScripts = "finderScripts"
  /// 访达右键里每一项显示不显示、放不放第一层：键是「finderMenu<名字>」「finderMenuTop<名字>」，见 FinderMenu/FinderMenuItem
  /// （默认值按项，下面 defaults 里一起注册）。
  /// 访达右键「移动到」「复制到」的常用文件夹（~ 开头的写法；设置 › 访达右键，没存过是桌面、文稿、下载）。这台电脑自己的、
  /// **不注册默认值**（同截图的存储文件夹：别人给的设置文件不该能往右键菜单里加一个文件夹）。扩展读同一个键（键名和默认值
  /// 在 KittyToolsFinder/FinderMenu 里抄了一份）
  nonisolated static let finderTransferFolders = "finderTransferFolders"
  /// 最近用「移动到 / 复制到 ▸ 选择文件夹…」选过的（~ 开头的写法，最近的在前，存 5 个、子菜单里列 3 个；FileMoves.remember）。
  /// 这台电脑自己的、不注册默认值（同常用文件夹）；扩展读同一个键
  nonisolated static let finderRecentFolders = "finderRecentFolders"
  nonisolated static let finderTransferDefault = ["~/Desktop", "~/Documents", "~/Downloads"]
  /// 访达右键「剪切」了几样、那一刻剪贴板的 changeCount（FileMoves.cut）：扩展看到剪贴板没换过才列「粘贴 N 项」。剪切的清单
  /// 本身只在 App 内存里（别的程序改偏好塞不进要搬的东西）。这台电脑自己的、**不注册默认值**，App 启动时清掉
  nonisolated static let finderCutCount = "finderCutCount"
  nonisolated static let finderCutChange = "finderCutChange"
  /// 访达右键移动、复制、压缩、解压用着的隐藏临时名（路径；FileMoves.temporary）：App 退出时没收尾的，下次启动删掉。
  /// 这台电脑自己的状态、不注册默认值
  nonisolated static let finderTemporaries = "finderTemporaries"
  /// 访达右键「新建文件 ▸ 自定义后缀…」上次填的后缀（框里先填好它）。这台电脑自己的、不注册默认值
  nonisolated static let finderLastSuffix = "finderLastSuffix"
  /// 访达右键「压缩为 ▸ 其他格式和选项…」上次选的格式（Archives.Format 的 rawValue）、级别（Archives.Level 的 rawValue）、
  /// 分别压缩每一项（2026-11-25 格式扩充第 2 批）。框里的界面状态，同 finderLastSuffix：这台电脑自己的、不注册默认值
  nonisolated static let finderCompressFormat = "finderCompressFormat"
  nonisolated static let finderCompressLevel = "finderCompressLevel"
  nonisolated static let finderCompressSeparately = "finderCompressSeparately"

  /// 看过的版本号：没有 = 首次安装（打开欢迎引导），和当前不同 = 刚更新（刘海岛「已更新到 x」+ 本版摘要，不开设置窗，体检 A29）。
  /// 首次安装时**引导走完才记**（点「开始使用」或关掉引导；第四轮体检 E1）：中途退出（授权屏幕录制后系统要求重开）下次接着开
  nonisolated static let lastSeenVersion = "lastSeenVersion"
  /// 新装时按这台的键盘布局替用户空着的默认快捷键（HotKeyAction 的 rawValue 列表；第五轮体检 E9，HotKeyAction.seedNewInstall）：
  /// 没存过 `hotkey.<动作>` 的当没设。跟着这台 Mac 的布局走：不注册默认值（不导出、不同步）
  nonisolated static let hotkeysWithheld = "hotkeysWithheld"
  /// 欢迎引导做到了第几屏（OnboardingView.Screen 的 rawValue）：没走完就退出、下次接着开时从哪一屏起（E1）；走完删掉。
  /// 这台电脑自己的状态，不注册默认值
  nonisolated static let onboardingScreen = "onboardingScreen"
  /// 本 App 自己的界面语言（系统的键名，值是 ["en"] 这样的列表；InterfaceLanguage）：没有 = 跟随系统。系统设置 › 通用 ›
  /// 语言与地区 › 应用程序 里选的也写在这里。这台电脑自己的，不注册默认值（不导出、不同步）；只在启动时读一次
  nonisolated static let appleLanguages = "AppleLanguages"
  /// 带英文界面的版本第一次打开过了（InterfaceLanguage.keepChineseOnUpgrade 只在这之前做一次）。这台电脑自己的，不注册默认值
  nonisolated static let languageIntroduced = "languageIntroduced"
  /// 「去授权」请求过辅助功能 / 屏幕录制的系统授权框没有（第四轮体检 U10：系统只弹一次，请求过了再点就直接打开系统设置那一页，
  /// 不再两个窗一起出来）。这台电脑自己的状态，不注册默认值
  static let accessibilityRequested = "accessibilityRequested"
  static let screenRecordingRequested = "screenRecordingRequested"
  /// 自动检查更新（启动后一次、之后每天一次）
  static let updateAutoCheck = "updateAutoCheck"
  /// 已经用刘海岛提示过的新版本号（后台检查每个版本只提示一次）
  static let updateNotifiedVersion = "updateNotifiedVersion"
  /// 「跳过这个版本」跳过的版本号（第四轮体检 X11）：菜单栏的角标、菜单和面板底栏的「更新到 x」、后台检查的岛都不再提它，
  /// 更新的版本出来照常提。这台电脑自己的状态，不注册默认值
  static let updateSkippedVersion = "updateSkippedVersion"
  /// 发现新版本就在后台下载好，退出时装上（X11，默认开）
  static let updateInstallOnQuit = "updateInstallOnQuit"
  /// 抢先体验（2026-11-27 产品体检 P1，默认关）：更新检查也认 GitHub 上的预发布。用户的选择，注册默认值、跟着导出和同步走
  /// （同「自动检查更新」）
  static let updateEarlyAccess = "updateEarlyAccess"
  /// 上次看崩溃报告的时刻（Date，产品体检 P2，CrashReport）：比它新的本 App 的报告才问「反馈」。这台电脑自己的状态，不注册默认值；
  /// 没有 = 还没看过，这次只记时间不问（不把装之前的旧报告翻出来）
  static let crashReportsCheckedAt = "crashReportsCheckedAt"
  /// 上一次更新清单先回来的那个站（Updater.Site 的 rawValue，2026-11-25 GitCode 国内分发）：「打开发布页」、动画表情包先找它。
  /// 跟着这台电脑的网络走：不注册默认值（不导出、不同步），没有 = GitHub
  nonisolated static let updateSite = "updateSite"
  /// 设置窗上次看的页（SettingsPage.rawValue）
  static let settingsPage = "settingsPage"
  /// 设置侧栏收起了哪几组（SettingsPage.SidebarSection 的 rawValue，换行隔开；0.9.0 及以前存的是中文组标题，读时照样认；SettingsRoot）。这台电脑自己的界面状态：不注册默认值、不导出不同步
  static let settingsCollapsedGroups = "settingsCollapsedGroups"
  /// 设置侧栏底下「已关闭」那组展开着没有（默认收起；SettingsRoot）。这台电脑自己的界面状态：不注册默认值、不导出不同步
  static let settingsShowsOffFeatures = "settingsShowsOffFeatures"
  /// 刘海岛那一张（点刘海、快捷键「打开刘海岛」叫出来的）上快捷动作的先后、关掉的几个（设置 › 刘海岛，2026-11-12 PR #17）：
  /// 一行一个 HotKeyAction 的 rawValue，读的时候过 HotKeyAction.islandOrder / islandOff；空着 = 照原来的先后、全开。
  /// 跟着设置导出、同步
  static let islandActionOrder = "islandActionOrder"
  static let islandActionsOff = "islandActionsOff"
  /// 2026-12-22 的测试版里那一张的快捷动作有过一个总开关（界面做减法第三批，同日撤回）；只在 migrate 里认它
  private static let islandShowsActionsRetired = "islandShowsActions"
  /// 那一张上列不列最近的提示（2026-11-14 起默认不列：各家刘海 App 都不在刘海里放提示历史；这个开关是 0.9.0 加的，那一版默认列）
  static let islandShowsHistory = "islandShowsHistory"
  /// 刘海岛的文件暂存（2026-12-19，Shell/IslandShelf.swift）：拖着文件靠近刘海时长出一格、那一张上一排暂存的文件（默认开；
  /// 跟着导出、同步）。关着时不装拖放的监听，架子上的东西留着
  static let islandShelf = "islandShelf"
  /// 架子上的文件（路径数组，新放的在前；IslandShelf 存取）。这台 Mac 自己的东西：**不注册默认值**——不导出、不同步
  static let islandShelfItems = "islandShelfItems"
  /// 架子上外接盘、网络盘里的文件，放进来时那块盘的 UUID（路径 → UUID；另起一个键，旧版本照样读得懂上面那个数组）。
  /// 同上，不注册默认值
  static let islandShelfVolumes = "islandShelfVolumes"
  /// 那一张上显示月历（默认关；2026-11-14，Shell/IslandCalendar.swift）。日期网格不要授权，所以它照常导出、同步；
  /// 旁边今天的日程看这台 Mac 给没给「日历」授权
  static let islandCalendar = "islandCalendar"
  /// 点刘海、停在刘海上、两指往下滑打开（有活动是它的卡片，没有是那一张；设置里叫「点刘海打开」。默认开；刘海岛扩展 G2：装了别的刘海 App 的人关掉）
  static let islandNotchClicks = "islandNotchClicks"
  /// 刘海岛显示在哪块屏（设置 › 刘海岛「显示在」，2026-12-08）：Island.Display 的 rawValue，有刘海的屏（默认）/ 主显示器 /
  /// 所有显示器（2026-12-30）。
  /// 跟着这台 Mac 接的显示器走：不同步（SettingsSync.localKeys），照常导出
  static let islandDisplay = "islandDisplay"
  /// 主显示器上画出来的刘海空闲时也画着（设置 › 刘海岛「空闲时也显示」，2026-12-14 用户）：默认关（拍板 B1 是空闲时不画）。
  /// 同「显示在」跟着这台 Mac 接的显示器：不同步，照常导出
  static let islandIdleNotch = "islandIdleNotch"
  /// 刘海岛上的系统一瞬提示（刘海岛扩展 D1，Shell/SystemNotices.swift）：接上 / 拔掉电源、低电量、耳机连上、断网 / 恢复，
  /// 每种一个开关，默认都关（不开就不监听）
  static let islandNoticePower = "islandNoticePower"
  static let islandNoticeBattery = "islandNoticeBattery"
  static let islandNoticeHeadphones = "islandNoticeHeadphones"
  static let islandNoticeNetwork = "islandNoticeNetwork"
  /// 低电量模式打开 / 关掉时提示（2026-11-17 照 Alcove，「系统提示」一节，默认关）
  static let islandNoticeLowPower = "islandNoticeLowPower"
  /// 整点响一声、日程开始时响一声（2026-11-17 照 Alcove，「日程」一节，默认关；Shell/Chime.swift）
  static let islandHourlyChime = "islandHourlyChime"
  static let islandEventChime = "islandEventChime"
  /// 下一个日程开始前几分钟挂到刘海上（第七轮体检 U3：1 / 5 / 10 / 15，默认 10，NextEvent.leadChoices）。不跟授权走：注册默认值、
  /// 跟着导出和同步（开关 islandNextEvent 本身不注册）
  static let islandNextEventLead = "islandNextEventLead"
  /// 下一个日程开始的那一刻怎么提醒（NextEvent.StartAlert 的 rawValue：normal 照常 / glow 边框 / full 全屏；第七轮体检 N6，
  /// 默认照常）。不跟授权走：注册默认值、跟着导出和同步（同提前几分钟）
  static let islandEventAlert = "islandEventAlert"
  /// 截图、录屏里不出现刘海岛（2026-11-17 照 Alcove，默认关；设置 › 通用「提示」，2026-11-27 产品体检 D4 起不随刘海岛插件）
  static let islandHidesFromCapture = "islandHidesFromCapture"
  /// 2026-11-17 第 4 批（照 Alcove 能调，默认同原来）：提示停多久（Island.DwellLength 的 rawValue；设置 › 通用「提示」，产品体检 D4）、停在刘海上多久展开（秒）、
  /// 音量 / 亮度那一行停多久（秒）、细条用强调色、细条旁写百分比、正在用放歌的 App 时刘海两边不显示正在播放
  static let islandNoticeLength = "islandNoticeLength"
  static let islandHoverDelay = "islandHoverDelay"
  static let islandLevelStay = "islandLevelStay"
  static let islandLevelAccent = "islandLevelAccent"
  static let islandLevelPercent = "islandLevelPercent"
  static let islandNowPlayingHidesWhenActive = "islandNowPlayingHidesWhenActive"
  /// 2026-11-17 第 5 批，日历：日程用它所在日历的颜色、月历上标出有日程的日子（2026-12-22 D1 起默认开），拒绝 / 取消的也列（默认关）
  static let islandCalendarColors = "islandCalendarColors"
  static let islandShowDeclined = "islandShowDeclined"
  static let islandCalendarDots = "islandCalendarDots"
  /// 不看的日历（EKCalendar.calendarIdentifier，一行一个；设置 › 刘海岛「选择日历」）。编号只在这台 Mac 上有意义：
  /// **不注册默认值**——不导出、不同步
  static let islandHiddenCalendars = "islandHiddenCalendars"
  /// 刘海屏上的岛描一圈细边（2026-11-17 第 7 批，照 Alcove 的对比描边，默认关）
  static let islandOutlined = "islandOutlined"
  /// 2026-11-18 最后一批（照 Alcove，默认关 / 同原来）：前台 App 全屏时藏起刘海岛（设置 › 通用「提示」，产品体检 D4 起不随插件、每块屏都认）、正在播放的颜色（Island.MediaColor 的
  /// rawValue：封面的颜色 / 强调色 / 白色）、播放卡片上「音乐」的收藏按钮（默认开，只在放「音乐」时出）
  static let islandHidesInFullScreen = "islandHidesInFullScreen"
  static let islandMediaColor = "islandMediaColor"
  static let islandMusicFavorite = "islandMusicFavorite"
  /// 正在播放的跳动条跟着声音跳（2026-12-30，Shell/AudioLevels.swift）：默认开（用户定的）；要「系统录音」授权，跟着这台 Mac 走、
  /// 不同步（SettingsSync.localKeys）。关着时条摆着不动
  static let islandLiveBars = "islandLiveBars"
  /// 跳动条在这台 Mac 上听到过声音 = 给过「系统录音」授权（系统没有公开的办法查）：静音时接着听还是停手看它。
  /// **不注册默认值**（不导出、不同步）
  static let islandBarsHeard = "islandBarsHeard"
  /// 正在播放的歌词在哪显示（Lyrics.Place 的 rawValue，2026-12-30；默认 off：歌名会发给 lrclib.net）
  static let islandLyrics = "islandLyrics"
  /// 刘海岛上的「正在播放」（刘海岛扩展第 2 期，Shell/NowPlaying.swift）：默认关（2026-11-13 拍板：归刘海岛插件、一组开关）；
  /// 关着时不连正在播放服务、服务不起
  static let islandNowPlaying = "islandNowPlaying"
  /// 刘海岛上的「下一个日程」（Shell/NextEvent.swift，2026-11-14）：没存过 = 关；要「日历」授权，只在设置里打开它时问。
  /// 跟着这台 Mac 的授权走：**不注册默认值**——不导出、不同步（导入到没授权的 Mac 上只会是一个开着却读不了的开关）
  static let islandNextEvent = "islandNextEvent"
  /// 按音量键、亮度键时在刘海岛上显示、系统自己的提示不出（Shell/MediaKeys.swift，2026-11-14）：没存过 = 关；要「辅助功能」
  /// 授权。跟着这台 Mac 的授权和键盘走：**不注册默认值**——不导出、不同步（同 islandNextEvent）
  static let islandKeyLevels = "islandKeyLevels"
  /// 其他 App 发来的提示（issue #78，Shell/PublicLinks.swift，设置 › 通用 › 其他 App 发来的提示）：总开关（没存过 = 关）和
  /// 来源名单（JSON，PublicLinks.Source 的数组）。这台 Mac 自己的：**不注册默认值**——不导出、不同步（别人给的设置文件
  /// 不该能替你打开它、替你允许谁）
  static let externalNotices = "externalNotices"
  static let externalSources = "externalSources"
  /// 网址里带 sound=1 的提示响哪一声（同提醒的声音编号：系统 / 个人「声音」文件夹里的名字，或者 file:… 自己选的文件）；
  /// 没存过 = 玻璃，空串 = 不响。同上不注册默认值（自己选的文件只在这台 Mac 上）
  static let externalSound = "externalSound"
  /// 以 Alcove 为准的那一轮（2026-11-13，都默认开）：换歌时从耳朵垂下一小条歌名（Island.glance）、停在刘海 / 耳朵上
  /// 自动展开活动的卡片、触感反馈
  static let islandTrackPeek = "islandTrackPeek"
  static let islandHoverExpands = "islandHoverExpands"
  static let islandHaptics = "islandHaptics"
  /// 岛展开成卡片 / 那一张时四周渐进模糊（默认开；2026-11-14，Shell/IslandBackdrop.swift）
  static let islandBlur = "islandBlur"
  /// 系统专注模式开、关、换模式时在刘海两边提示一下（默认开；2026-11-17 拍板 B1，Shell/SystemFocus.swift）
  static let islandFocus = "islandFocus"
  /// 专注模式那一节的另外三样（2026-11-17，照 Alcove，都默认关）：睡眠模式打开时响一声、正在播放的右耳跳动条换成专注模式的图标、
  /// 专注模式开着时不弹电源 / 电量 / 耳机 / 网络的提示
  static let islandFocusSleepSound = "islandFocusSleepSound"
  static let islandFocusWaveform = "islandFocusWaveform"
  static let islandFocusQuiet = "islandFocusQuiet"
  /// 开着专注模式时一直挂在刘海两边（2026-11-18 用户「alcove 好像是一直展示的」，默认开）
  static let islandFocusPinned = "islandFocusPinned"
  /// 新功能标记（Shell/WhatsNew.swift，2026-11-05）的账：各版本在这台 Mac 上第一次打开的时刻（版本号 → Date，从这一刻起挂 30 天）、
  /// 碰过哪几个（WhatsNew.Entry.id 的数组）。这台电脑自己的状态：不注册默认值、不导出不同步
  static let whatsNewStarted = "whatsNewStarted"
  static let whatsNewTouched = "whatsNewTouched"
  /// 设置与数据的每日自动备份（Storage/SettingsBackup.swift，2026-10-08）。下面六个都是这台电脑自己的状态，**不注册默认值**：
  /// 不跟着导出 / 导入走（别人给的文件不该能关掉备份、改备份存到哪）。
  /// 开关：没存过 = 开——读它用 SettingsBackup.isEnabled 或 @AppStorage 的初值 true，别用 bool(forKey:)
  nonisolated static let settingsBackupEnabled = "settingsBackupEnabled"
  /// 每天那份另存一份到哪（用户选的文件夹的路径）；没选 = 只存在本机的数据目录里
  nonisolated static let settingsBackupFolder = "settingsBackupFolder"
  /// 那个文件夹在访达里的名字：选的那一刻取了存下。设置页显示它，不每次去问文件夹（它可能在卡住的网络盘上）
  nonisolated static let settingsBackupFolderName = "settingsBackupFolderName"
  /// 这台电脑的编号（4 位十六进制，SettingsBackup.installID 第一次要用时生成）：另存的文件夹里文件名带它
  nonisolated static let settingsBackupID = "settingsBackupID"
  /// 本机那份上次没备成的原因、哪一类太多没带（设置 › 通用「已有的备份」下面的橙字）；都成了就删掉这个键
  nonisolated static let settingsBackupProblem = "settingsBackupProblem"
  /// 另存的那份上次没存成的原因（「另存一份到」下面的橙字）；存成了、换了文件夹就删掉这个键
  nonisolated static let settingsBackupFolderProblem = "settingsBackupFolderProblem"

  static func registerDefaults() { UserDefaults.standard.register(defaults: defaults) }

  /// 新装才明写的几项（2026-11-27 产品体检 A7、C2；时机、条件同 Feature.seedNewInstall：registerDefaults 之前，没看过任何一版、
  /// 引导也没开过，只补没存过的）。注册的默认值不动——导出、同步里「没有这一项 = 默认值」，各台不同会把没动过的设置悄悄换掉；
  /// 升级上来的不碰：
  /// - 剪贴板普通历史留 30 天（注册的 7 天是迁移期沿用的一周；「上周复制的那段找不到了」是剪贴板工具最常见的失望）；
  /// - 书签开 Chrome + 系统默认浏览器那一家（defaultBrowser：Browsers.all 里的 id；认不出、就是 Chrome 的不写）。Chrome 留着：
  ///   Arc 的 Bookmarks 常常是空的（Browsers.all 的 ponytail），只开它会什么都搜不到；这台先开同步、老 Mac 后加入时也不会把
  ///   老 Mac 的 Chrome 书签关掉。Safari 要完全磁盘访问权限，没给时启动器里提示一次（LauncherModel.accessItem）。
  ///   只在新装时问一次默认浏览器
  static func seedNewInstall(
    _ defaults: UserDefaults = .standard, domainName: String? = Bundle.main.bundleIdentifier,
    defaultBrowser: () -> String? = { Browsers.defaultBrowser()?.id }
  ) {
    let stored = domainName.flatMap(defaults.persistentDomain(forName:)) ?? [:]
    guard stored[lastSeenVersion] == nil, stored[onboardingScreen] == nil else { return }
    if stored[clipboardRetentionDays] == nil { defaults.set(30, forKey: clipboardRetentionDays) }
    if stored[launcherBrowserBookmarks] == nil, let id = defaultBrowser(), id != defaultBookmarkIDs
    {
      defaults.set(
        Browsers.setting(id, on: true, in: defaultBookmarkIDs), forKey: launcherBrowserBookmarks)
    }
  }

  /// 各项设置的默认值（registerDefaults 注册的就是它）
  static var defaults: [String: Any] {
    [
      appearance: AppAppearance.system.rawValue,
      accent: AccentChoice.system.rawValue,
      statusItemVisible: true,
      dockIconOnTahoe: true,
      statusItemStyle: StatusItem.IconStyle.template.rawValue,
      homeOrder: "",
      homeHidden: "",
      homeGrouped: true,
      homeCommands: "",
      homeOnLeftClick: true,
      clipboardHideOnUnfocus: true,
      launcherBrowserBookmarks: defaultBookmarkIDs,
      launcherBrowserHistory: "",
      launcherFallbackAlways: false,
      launcherShowsFrequent: true,
      launcherPathHidden: true,
      launcherRomanInput: false,
      launcherScripts: true,
      launcherShortcuts: true,
      launcherCommandAliases: "",
      launcherAppAliases: "",
      launcherCommandsOff: "",
      launcherCommandHotKeys: "",
      hotKeyBlockedApps: [String](),
      mouseButtonBindings: "",
      hotkeysSecureInputFallback: true,
      launchpadColumns: 7,
      launchpadRows: 5,
      launchpadLayout: "",
      launchpadHiddenApps: "",
      launchpadFrequentRow: false,
      launchpadKeepsGaps: false,
      launchpadSmoothPaging: false,
      launchpadWheelReversed: false,
      launchpadF4: false,
      launchpadPinchGesture: PinchFingers.four.rawValue,
      launchpadPinchSense: PinchRecognizer.Sensitivity.standard.rawValue,
      launchpadCorner: LaunchpadCornerOption.off.rawValue,
      dockPreviewDelay: 400,
      dockPreviewCmdTab: true,
      dockPreviewHover: true,
      dockPreviewReplaceCmdTab: false,
      dockPreviewSwitcherSize: SwitcherOptions.Size.auto.rawValue,
      dockPreviewSwitcherLook: SwitcherOptions.Look.thumbnails.rawValue,
      dockPreviewSwitcherMerges: false,
      dockPreviewSwitcherTitles: true,
      dockPreviewSwitcherBadges: true,
      dockPreviewSwitcherDelay: 0,
      dockPreviewSwitcherPreview: false,
      dockPreviewSwitcherRelease: SwitcherOptions.Release.focus.rawValue,
      dockPreviewSwitcherScreen: SwitcherOptions.Screen.mouse.rawValue,
      dockPreviewSwitcherTucked: SwitcherOptions.Tucked.last.rawValue,
      dockPreviewSwitcherOrder: SwitcherOptions.Order.recent.rawValue,
      dockPreviewSwitcherSpaces: true,
      dockPreviewSwitcherScreens: true,
      dockPreviewSwitcherWindowless: false,
      dockPreviewSwitcherExcluded: [String](),
      dockPreviewClickHide: false,
      dockPreviewClickStyle: DockClick.Style.hide.rawValue,
      dockPreviewClickMultiple: DockClick.Multiple.all.rawValue,
      bluetoothSnoozeLidOnly: true,
      bluetoothSnoozeReopen: true,
      smoothScrollStrength: 50,
      smoothScrollMode: ScrollSmoothing.Mode.classic.rawValue,
      smoothScrollSpeed: 100,
      smoothScrollReverseVertical: false,
      smoothScrollReverseHorizontal: false,
      smoothScrollExcluded: [String](),
      smoothScrollAccelerates: true,
      smoothScrollHorizontal: true,
      smoothScrollOptionAction: ScrollSmoothing.ModifierAction.raw.rawValue,
      smoothScrollControlAction: ScrollSmoothing.ModifierAction.raw.rawValue,
      smoothScrollCommandZooms: false,
      appShortcutsHold: true,
      appShortcutsDelay: 1000,
      appShortcutsHoldKey: ModifierTaps.Key.command.rawValue,
      menuBarTidySections: "",
      menuBarTidyNewApps: MenuBarSections.NewApps.shown.rawValue,
      menuBarTidyRehide: 10,
      menuBarTidyCollapseOnSwitch: false,
      menuBarTidyStaysOpen: false,
      menuBarTidyChevron: true,
      menuBarTidyCaptureExpands: true,
      menuBarTidyClick: MenuBarSections.Click.auto.rawValue,
      menuBarTidyPanelPlace: MenuBarSections.PanelPlace.chevron.rawValue,
      menuBarTidyGrid: false,
      menuBarTidyGroups: "",
      menuBarTidyOrder: "",
      islandMenuBarIcons: true,
      menuBarTidyHover: false,
      menuBarTidyClickEmpty: false,
      menuBarTidyScroll: false,
      menuBarTidySystemRelease: true,
      menuBarTidyRemembersMenus: true,
      menuBarTidyConditions: "",
      menuBarTidyProfiles: "",
      menuBarTidyProfile: "",
      menuBarTidySensitive: [String](),
      menuBarTidyPresentAuto: true,
      menuBarTidyShowNewApps: true,
      menuBarTidyAlwaysHidden: false,
      menuBarTidyHoverDelay: 0.4,
      trackpadGestureBindings: TrackpadGestureBindings.defaultText,
      clipboardSnippetExpand: true,
      clipboardSnippetExcluded: ClipboardFilter.defaultExcluded,
      finderOpenWithApps: finderOpenWithDefault,
      panelSqueezeEntrance: false,
      haptics: true,
      floatingPinned: false,
      updateAutoCheck: true,
      updateInstallOnQuit: true,
      updateEarlyAccess: false,
      clipboardRetentionDays: 7,
      clipboardImageBudgetMB: 512,
      clipboardExcludedBundleIDs: ClipboardFilter.defaultExcluded,
      clipboardBlockSensitive: true,
      clipboardPastePlain: false,
      clipboardImageOCR: true,
      clipboardClearOnQuit: false,
      clipboardClearOnLock: false,
      clipboardShowPreview: true,
      clipboardImageRows: true,
      clipboardLinkPreview: true,
      clipboardPasteOnClick: false,
      clipboardPanelPosition: "top",
      clipboardStyle: "list",
      clipboardListTabs: false,
      launcherPanelPosition: "top",
      translateFirst: Lang.zhHans.rawValue,
      translateSecond: Lang.en.rawValue,
      translateRemoveNewlines: false,
      translateAutoCopy: false,
      translateScreenshotOverlay: true,
      translateCopyRecognized: false,
      translateHistoryEnabled: true,
      translateHistoryLimit: 5000,
      translatePanelPosition: "top",
      translateCopyToTranslate: false,
      translateCopyTwice: false,
      translateSystemDictionary: true,
      translateWordMode: true,
      translateWordRecording: true,
      translateWordAccent: "us",
      translateSpeechSpeed: 1.0,
      translateFontScale: 1.0,
      translateCollapsedServices: "",
      ocrJoinLines: false,
      ocrReleaseWhenIdle: true,
      screenshotShutterSound: true,
      screenshotCursor: false,
      captureHideDesktopIcons: false,
      captureFreezesPointerScreen: false,
      screenshotPlacement: ShotPlacement.corner.rawValue,
      clotheslineReveal: ClotheslineReveal.left.rawValue,
      clotheslineRevealDelay: 0.3,
      screenshotToolbarAlign: "right",
      screenshotCopyAs: "image",
      screenshotSavesJPEG: false,
      screenshotSavesOneX: false,
      screenshotFileName: "",
      shotUploadFormat: "url",
      scrollCaptureSpeed: ScrollSpeed.normal.rawValue,
      screenshotKeepsColors: false,
      screenshotShowsHint: true,
      pinSelectsText: true,
      pinHidesFrame: false,
      screenshotPicksText: true,
      screenshotLoupe: Loupe.full.rawValue,
      screenshotFindsElements: false,
      screenshotFindsWebElements: false,
      screenshotWindowShadow: true,
      screenshotCornerRadius: screenshotCornerRadiusDefault,
      screenshotDelay: 5,
      shotHistory: true,
      shotHistoryDays: 30,
      shotHistoryMegabytes: 2 * 1024,
      screenRecordFrameRate: 30,
      screenRecordCountdown: 3,
      screenRecordShowsCursor: true,
      screenRecordSharpness: ScreenRecorder.Sharpness.original.rawValue,
      screenRecordCodec: ScreenRecorder.Codec.h264.rawValue,
      screenRecordKeysShortcutsOnly: false,
      screenRecordSystemAudio: true,
      screenRecordMicrophone: false,
      screenRecordShowsClicks: false,
      screenRecordShowsKeys: false,
      screenRecordGIF: false,
      screenRecordCamera: false,
      screenRecordCameraSize: RecordCamera.Size.medium.rawValue,
      audioRecordSource: AudioRecorder.Source.microphone.rawValue,
      audioRecordStartsImmediately: false,
      statusScreenExitHint: true,
      statusScreenHotKeyEntersFirst: false,
      statusScreenAnimations: true,
      remindersSnoozeMinutes: 5,
      remindersDuringFocus: ReminderFocusStyle.light.rawValue,
      remindersDuringCalls: true,
      emojiPackDownloads: true,
      notesFontSize: 15,
      notesMarkdown: true,
      notesLineSpacing: NoteStyles.Spacing.standard.rawValue,
      notesDeckEnabled: true,
      notesDeckEdge: NoteDeckOptions.Edge.right.rawValue,
      notesDeckDisplay: NoteDeckOptions.DisplayMode.main.rawValue,
      notesDeckStyle: NoteDeckOptions.TabStyle.tabs.rawValue,
      notesDeckSize: NoteDeckOptions.Size.standard.rawValue,
      notesDeckSense: 14,
      notesDeckAlwaysFanned: false,
      notesDeckHidesPill: false,
      notesDeckPreview: true,
      notesDeckOpensOnHover: false,
      notesDeckOverFullScreen: false,
      notesDeckNoteSize: NoteDeckOptions.NoteSize.medium.rawValue,
      finderMenuGrouped: false,
      finderMenuIcons: true,
      finderCompressSkip: "",
      finderTrashAfterExtract: false,
      islandActionOrder: "",
      islandActionsOff: "",
      islandShowsHistory: false,
      islandCalendar: false,
      islandShelf: true,
      islandNotchClicks: true,
      islandDisplay: Island.Display.notched.rawValue,
      islandIdleNotch: false,
      islandNoticePower: false,
      islandNoticeBattery: false,
      islandNoticeHeadphones: false,
      islandNoticeNetwork: false,
      islandNoticeLowPower: false,
      islandHourlyChime: false,
      islandEventChime: false,
      islandNextEventLead: NextEvent.defaultLead,
      islandEventAlert: NextEvent.StartAlert.normal.rawValue,
      islandHidesFromCapture: false,
      islandNoticeLength: Island.DwellLength.standard.rawValue,
      islandHoverDelay: 0.3,
      islandLevelStay: 2.2,
      islandLevelAccent: false,
      islandLevelPercent: false,
      islandNowPlayingHidesWhenActive: false,
      islandCalendarColors: true,
      islandShowDeclined: false,
      islandCalendarDots: true,
      islandOutlined: false,
      islandHidesInFullScreen: false,
      islandMediaColor: Island.MediaColor.artwork.rawValue,
      islandMusicFavorite: true,
      islandLyrics: Lyrics.Place.off.rawValue,
      islandNowPlaying: false,
      islandTrackPeek: true,
      islandLiveBars: true,
      // 默认关（2026-11-14，用户：Alcove 是点了才展开；它的实录里指针停 2–5 秒都只是鼓起）。这一项没发布过
      islandHoverExpands: false,
      islandHaptics: true,
      islandBlur: true,
      islandFocus: true,
      islandFocusSleepSound: false,
      islandFocusWaveform: false,
      islandFocusQuiet: false,
      islandFocusPinned: true,
      keepAwakeDisplay: true,
      transcribeLanguage: "",
      transcribeGlossary: "",
      transcribeLive: false,
      transcribeLiveCorrect: false,
      holdToTalk: false,
      holdToTalkKey: HoldToTalkKey.rightCommand.rawValue,
      holdToTalkShortcut: "",
      keepAwakeSchedule: "",
      keepAwakeApps: [String](),
      keepAwakeStopOnLock: false,
      keepAwakeStopOnLowBattery: true,
      keepAwakeBatteryThreshold: 20,
    ].merging(Feature.allCases.map { ($0.prefsKey, $0.defaultOn as Any) }) { current, _ in current }
      .merging(FinderMenuItem.allCases.map { ($0.prefsKey, $0.defaultOn as Any) }) { current, _ in
        current
      }
      .merging(FinderMenuItem.allCases.map { ($0.topKey, $0.defaultTop as Any) }) { current, _ in
        current
      }
      .merging(EdgeSlide.defaults) { current, _ in current }
      .merging(SmoothScroll.edgeDefaults) { current, _ in current }
  }

  /// 截图工具栏贴选区右边（screenshotToolbarAlign 不是 center 都算靠右：没存过、认不出来按默认）
  static func toolbarAlignsRight(_ defaults: UserDefaults = .standard) -> Bool {
    defaults.string(forKey: screenshotToolbarAlign) != "center"
  }

  /// 截图拷贝成 PNG 文件（screenshotCopyAs 是 file；没存过、认不出来按默认的图像）
  static func copiesShotAsFile(_ defaults: UserDefaults = .standard) -> Bool {
    defaults.string(forKey: screenshotCopyAs) == "file"
  }

  /// 延时截图等几秒（screenshotDelay 是导入、同步来的，不信它：不是 5 / 10 按默认 5）
  static func screenshotDelaySeconds(_ defaults: UserDefaults = .standard) -> Int {
    let stored = defaults.integer(forKey: screenshotDelay)
    return screenshotDelayChoices.contains(stored) ? stored : 5
  }

  /// 截完图放哪（2026-10-26 晾衣绳拍板 B1）：右下角的常驻缩略图 / 挂到晾衣绳上 / 都不要（只进历史）。
  /// 两处放图二选一：挂到绳子上就不飞角落了
  enum ShotPlacement: String, CaseIterable {
    case corner, clothesline, none

    var title: String {
      switch self {
      case .corner: String(localized: "角落的缩略图")
      case .clothesline: String(localized: "挂到晾衣绳上")
      case .none: String(localized: "都不要")
      }
    }

    /// 偏好里存的（认不出来按默认的角落）
    static func current(_ defaults: UserDefaults = .standard) -> ShotPlacement {
      defaults.string(forKey: Prefs.screenshotPlacement).flatMap(ShotPlacement.init(rawValue:))
        ?? .corner
    }
  }

  /// 晾衣绳从菜单栏哪一段叫出来（clotheslineReveal，拍板 D1；2026-12-17 正中换成左 / 右半边）
  enum ClotheslineReveal: String, CaseIterable {
    case left, right, whole, off

    var title: String {
      switch self {
      case .left: String(localized: "左半边")
      case .right: String(localized: "右半边")
      case .whole: String(localized: "任意处")
      case .off: String(localized: "不用悬停")
      }
    }

    /// 偏好里存的（导入、同步来的不信，0.11.0 的 middle 也认不得：都按默认的左半边）
    static func current(_ defaults: UserDefaults = .standard) -> ClotheslineReveal {
      defaults.string(forKey: Prefs.clotheslineReveal).flatMap(ClotheslineReveal.init(rawValue:))
        ?? .left
    }
  }

  /// 晾衣绳停多久才叫出来（导入、同步来的不信：夹在 0.1–3 秒里，同刘海岛的「停多久展开」）
  static func clotheslineRevealDelay(_ defaults: UserDefaults = .standard) -> Duration {
    .milliseconds(Int(min(max(defaults.double(forKey: clotheslineRevealDelay), 0.1), 3) * 1000))
  }

  /// 框选时的放大镜（screenshotLoupe）：格子和下面那张色值卡（色块 + HEX + 坐标 +「C」）分开开关。色值不显示时 C 不取色
  /// （看不见要拷的是什么，误按一下这次截图就结束了），标注托盘的吸管照常：点了吸管放大镜和色值照常出来
  enum Loupe: String, CaseIterable {
    case full, loupe, off

    var title: String {
      switch self {
      case .full: String(localized: "放大镜和色值")
      case .loupe: String(localized: "只显示放大镜")
      case .off:
        String(
          localized: "shot.loupe.off", defaultValue: "不显示", comment: "设置 › 截图「框选时的放大镜」的一项：不显示放大镜")
      }
    }

    /// 偏好里存的（认不出来按默认的放大镜和色值）
    static func current(_ defaults: UserDefaults = .standard) -> Loupe {
      defaults.string(forKey: Prefs.screenshotLoupe).flatMap(Loupe.init(rawValue:)) ?? .full
    }
  }

  /// 长截图自动滚动的速度（scrollCaptureSpeed）：每秒想滚出几个选区高，实际发多少滚轮由 ScrollCapture 按量出来的位移校准
  enum ScrollSpeed: String, CaseIterable {
    case slow, normal, fast

    var title: String {
      switch self {
      case .slow: String(localized: "慢")
      // 录屏清晰度也有个「标准」（Standard）：这里是速度的中间档（Normal），显式 key
      case .normal:
        String(localized: "shot.scrollSpeed.normal", defaultValue: "标准", comment: "长截图自动滚动的速度：中间那档")
      case .fast: String(localized: "快")
      }
    }

    /// 每秒滚出几个选区高（自动滚动是匀速的，2026-11-05；以前一步一跳、平均每秒一个半到两个选区高）
    var heightsPerSecond: CGFloat {
      switch self {
      case .slow: 0.3
      case .normal: 0.6
      case .fast: 1.2
      }
    }

    /// 偏好里存的（认不出来按标准）
    static func current(_ defaults: UserDefaults = .standard) -> ScrollSpeed {
      defaults.string(forKey: Prefs.scrollCaptureSpeed).flatMap(ScrollSpeed.init(rawValue:))
        ?? .normal
    }
  }

  /// 旧偏好升级（启动时在 registerDefaults 之后跑，幂等）：
  /// 排除 App 从关键词换成 bundle ID 列表（只在新键没存过、旧键改过时跑一次，体检 A11）；
  /// 保留天数不在新档位里的（旧的 3 / 14 天）挪到下一档，免得弹出菜单显示空白（体检 A4）；
  /// 翻译历史保留条数同理（旧的 100–2000 挪到 1000 / 5000，体检 A18）；
  /// 浏览器书签 / 历史的每家一个开关搬进两个 id 列表（第 12 批，只在新键没存过、旧键改过时，删掉旧键）；
  /// 去掉了的「标签倾斜」开关（notesDeckTiltLegacy）、识字模型准备好的系统版本（ocrPreparedSystemLegacy）存过的值删掉；
  /// 启动台原来的总开关 launchpadEnabled 挪进功能开关 feature.launchpad（只在新键没存过时，删掉旧键）；
  /// 常驻缩略图的布尔开关 screenshotShelf 升成「截完图放哪」三选一（晾衣绳拍板 B1，只在新键没存过、旧键关着时）；
  /// 截图历史的上限从旧键（字节）换进新键（MB，只在新键没存过时；0 照旧是不限），删掉旧键；
  /// 2026-12-22 测试版里刘海岛快捷动作的总开关（已撤回）关着的，换回「六个都关」
  static func migrate(
    _ defaults: UserDefaults = .standard, domainName: String? = Bundle.main.bundleIdentifier
  ) {
    // 只看用户自己存过的值（registerDefaults 给的默认不在持久域里）
    let domain = domainName.flatMap(defaults.persistentDomain(forName:)) ?? [:]
    FinderMenuItem.migrateLegacy(defaults, domain: domain)
    if domain[clipboardExcludedBundleIDs] == nil,
      let old = domain[clipboardExcludedAppsLegacy] as? [String]
    {
      defaults.set(ClipboardFilter.migratedExcluded(old), forKey: clipboardExcludedBundleIDs)
      defaults.removeObject(forKey: clipboardExcludedAppsLegacy)
    }
    if domain[panelSqueezeEntrance] == nil, let old = domain[launcherSqueezeEntranceLegacy] as? Bool
    {
      defaults.set(old, forKey: panelSqueezeEntrance)
    }
    defaults.removeObject(forKey: launcherSqueezeEntranceLegacy)
    // 常驻缩略图的布尔开关升成「截完图放哪」三选一（晾衣绳拍板 B1）：关过它的人是「都不要」，
    // 没存过（= 开着）照常是角落的缩略图。旧键留着不删：退回旧版本还能用
    if domain[screenshotPlacement] == nil, domain[screenshotShelfLegacy] as? Bool == false {
      defaults.set(ShotPlacement.none.rawValue, forKey: screenshotPlacement)
    }
    if domain[shotHistoryMegabytes] == nil, let bytes = domain[shotHistoryBytesLegacy] as? Int {
      // 不到 1 MB 的正数算 1 MB（换成 0 就成了不限）
      defaults.set(bytes > 0 ? max(1, bytes / (1024 * 1024)) : 0, forKey: shotHistoryMegabytes)
    }
    defaults.removeObject(forKey: shotHistoryBytesLegacy)
    defaults.removeObject(forKey: notesDeckTiltLegacy)
    defaults.removeObject(forKey: ocrPreparedSystemLegacy)
    let launchpad = Feature.launchpad.prefsKey
    if domain[launchpad] == nil, let old = domain[launchpadEnabledLegacy] as? Bool {
      defaults.set(old, forKey: launchpad)
    }
    defaults.removeObject(forKey: launchpadEnabledLegacy)
    if domain[launcherBrowserBookmarks] == nil,
      launcherBookmarksLegacy.contains(where: { domain[$0.1] != nil })
    {
      let on = launcherBookmarksLegacy.filter { domain[$0.1] as? Bool ?? $0.2 }.map { $0.0 }
      defaults.set(on.joined(separator: "\n"), forKey: launcherBrowserBookmarks)
    }
    if domain[launcherBrowserHistory] == nil, domain[launcherHistoryChromeLegacy] as? Bool == true {
      defaults.set("chrome", forKey: launcherBrowserHistory)
    }
    for key in launcherBookmarksLegacy.map({ $0.1 }) + [launcherHistoryChromeLegacy] {
      defaults.removeObject(forKey: key)
    }
    // 2026-12-22 的测试版把「六个快捷动作全关着」换成了一个总开关、删了旧键（界面做减法第三批，同日撤回）：关着它的人
    // 换回原来的写法——六个都关。排过的先后那一版已经删了，回不来
    if domain[islandShowsActionsRetired] as? Bool == false, domain[islandActionsOff] == nil {
      defaults.set(
        HotKeyAction.islandShortcuts.map(\.rawValue).joined(separator: "\n"),
        forKey: islandActionsOff)
    }
    defaults.removeObject(forKey: islandShowsActionsRetired)
    let days = defaults.integer(forKey: clipboardRetentionDays)
    if !clipboardRetentionChoices.contains(days) {
      defaults.set(
        clipboardRetentionChoices.first { $0 >= days } ?? 0, forKey: clipboardRetentionDays)
    }
    let limit = defaults.integer(forKey: translateHistoryLimit)
    if !translateHistoryLimitChoices.contains(limit) {
      defaults.set(
        translateHistoryLimitChoices.first { $0 >= limit } ?? 0, forKey: translateHistoryLimit)
    }
  }
}
