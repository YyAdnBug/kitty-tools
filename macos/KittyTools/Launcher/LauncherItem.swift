// 启动器的一条结果：App、内置动作、网址（含系统设置面板、浏览历史）、文件路径、系统命令、脚本命令（这六类记使用、能收藏），
// 以及网页搜索、关键词提示、计算结果、「cb」「fy」那一行、kill / port 列的进程、「ip」列的地址（不记）。
// id = 类型 + 目标，使用记录按它累计。内置动作和菜单栏同一份（体检 A26）：副标题只写「Kitty Tools」（两个开关写开没开），
// 英文别名只进 names 参与匹配（N10）。

import Foundation
import UniformTypeIdentifiers

struct LauncherItem: Identifiable, Hashable, Sendable {
  enum Kind: String {
    case app, action, url, path
    /// 系统命令（锁定屏幕、清倒废纸篓…，目标是 Alfred 关键词，见 SystemCommands）
    case system
    /// 网页搜索（目标是搜索页网址；不记使用，修旧版把搜索结果页记进频率，§11 #32）
    case search
    /// 计算结果：↩ 粘贴 payload
    case calculation
    /// 「cb [关键词]」那一行（目标是关键词）：↩ 呼出剪贴板面板并把关键词填进它的搜索框（N9）。「sn [关键词]」（2026-12-05）
    /// 也是它，payload 是 snippetsPayload：呼出面板停在片段
    case clip
    /// 有关键词的网页搜索、文件搜索的提示：↩ / Tab 把「关键词 」补进输入框
    case prompt
    /// 「fy 文本」那一行（目标是文本）：↩ 收起启动器、翻译浮窗直接翻译（体检 D10）
    case translate
    /// 「kill 空格」列的后台进程（目标是 PID，体检 D12）、「port 空格」列的在监听的端口（一个端口一行，
    /// 目标是「PID:端口」）：↩ 结束、⌘↩ 强制结束，进程本身在 process 里
    case process
    /// 「ip」列的本机 / 外网地址（IPAddresses；目标是网卡 + 地址或「public」）：↩ 粘贴 payload、⌘↩ 只复制，
    /// 没有 payload 的（外网还在查、没查到，没连上网络）不能粘贴
    case ip
    /// 「提醒 …」列的提醒（2026-11-04，PLAN §10「提醒」D2 D4）：目标是提醒的 id，↩ 打开 / 暂停、⌘↩ 到设置里编辑；
    /// 目标空着的是「建一条」那一行（payload 是关键词后面那句话），↩ 建好
    case reminder
    /// 脚本命令（2026-11-07，ScriptCommand；目标是脚本文件的路径）：↩ 跑它，输出按它写的 mode 交出去
    case script
    /// 列表脚本给出的一条结果（目标是「脚本路径⏎第几条」）：↩ 粘贴 payload、⌘↩ / ⌘C 只复制；payload 是 nil 的（脚本标了不能选、
    /// 出错的那一行）按了只响提示音。写了 url / path 的（opens）↩ 打开，文件另有 ⌘↩ 在访达中显示、⌘Y 快速查看
    case scriptResult
    /// 前台 App 的一个菜单项（第五轮体检 N3，MenuSearch；目标是「pid⏎位置」，菜单项本身在 menuItem 里）：↩ 执行它（不记使用）
    case menuItem
    /// 菜单栏收纳插件（2026-12-10 第 4 批 D9）：一个菜单栏图标（目标「bundle id#第几个」，↩ 打开它的菜单），或者记下来的
    /// 它菜单里的一项（目标再接一个换行和各级标题，用 U+001F 隔开；↩ 打开那个菜单、按那一项）。payload 是 App 的路径（画图标）
    case menuBarItem
    /// 一扇窗口（2026-12-15 窗口切换器加强第 4 批，WindowSwitcher.launcherMatches；归程序坞预览插件、要辅助功能授权）：
    /// 目标是窗口编号，payload 是它 App 的路径（画图标）；↩ 切过去（不记使用：窗口说没就没）
    case window

    /// 只有这些记使用、能出现在「常用」里、能收藏
    var isRecorded: Bool { [.app, .action, .url, .path, .system, .script].contains(self) }
  }

  let kind: Kind
  /// App / 文件的路径、网址、内置动作 id、系统命令关键词（存进使用记录，改名会丢记录）
  let target: String
  let title: String
  /// 浏览历史搜到时拼上「3 天前」（按搜的那一刻算）
  var subtitle: String
  /// 参与匹配的名字（已折叠）：标题、文件名、中文名、拼音全拼
  var names: [String] = []
  /// 首字母缩写（已折叠）：Visual Studio Code → vsc，活动监视器 → hdjsq
  var initials: [String] = []
  /// 应用别名用的稳定标识（AppCatalog 在后台读）；不参与结果 id、打开目标或使用记录。
  var appBundleID: String?
  /// ↩ 粘贴的内容（计算结果）
  var payload: String?
  /// Tab 补进输入框的文字（计算结果、目录路径、「关键词 」）；nil 时 App、动作、网址补标题
  var completion: String?
  /// 文件搜索的结果：Spotlight 给的类型。图标、右侧种类按它取，不碰文件本身（桌面 / 文稿 / 下载里的文件
  /// 读图标、stat 都可能弹授权框）；有它的才算文件搜索结果（find 模式下 ↩ 在访达中显示）
  var contentType: UTType?
  /// 路径模式的行（PathBrowser）：当前文件夹画成面包屑，里面的文件夹行尾有箭头、隐藏的淡一点；别的结果是 nil
  var pathRole: PathRole?
  enum PathRole: Hashable {
    /// 输入的这个文件夹本身；showsHidden：隐藏的项现在列着没有（那只眼睛），nil = 里面没有隐藏的
    case current(showsHidden: Bool?)
    case entry(hidden: Bool)
  }
  /// 浏览历史：最后访问的时间（副标题的「3 天前」按它算）
  var visitedAt: Date?
  /// kill / port 列的进程：结束时要的 PID 和名字；port 列的程序坞 App 另有包路径和显示名（↩ 走退出）
  var process: Processes.Entry?
  /// 状态屏的一个状态、一条提醒：它选的表情（空 = 没选，行里用家族色块垫）；别的结果是 nil
  var presetEmoji: String?
  /// 状态屏列表里排在最前面的那个状态，而且设置里打开了「按快捷键直接进入排在最前面的状态」：全局快捷键进的就是它，
  /// 选中时右侧显示键帽（同别的带全局快捷键的内置动作）。开关关着时（默认）快捷键是先出选状态的面板，哪一行都不带键帽
  var isFirstStatusPreset = false
  /// 脚本命令头部写的图标（emoji、SF 符号、图片、https 网址）和深色主题用的；别的结果是 nil
  var scriptIcon: ScriptCommand.Icon?
  var scriptIconDark: ScriptCommand.Icon?
  /// 「关键词 空格 文字」那一行（脚本命令）：交给脚本的参数；nil = 普通的一行（要参数的脚本 ↩ 先补关键词）
  var arguments: [String]?
  /// 列表脚本的结果写了 url / path（第三轮 B1）：↩ 打开它，不粘贴
  var opens: ScriptCommand.Line.Opens?
  /// 列表脚本的结果写了 text.copy（第三轮 B2）：⌘C 复制它
  var copyText: String?
  /// 来自每次搜索都从源头重新列出来的列表（浏览器书签、快捷链接）：使用记录不靠自己把它找回来，源头删了就不再出现
  /// （issue #10：以前打开过的书签在浏览器里删了，还以「用过的网址」搜得到）
  var listed = false
  /// App：系统记的最近使用（Spotlight 的 kMDItemUsedDates 按天衰减求和，AppCatalog.systemUse）。只在启动器 / 启动台的
  /// 分数相同时用来排先后：刚装上本 App、还没在这里用过时，常用的 App 也排在前面（同 Alfred 没记录时看系统的使用日期）
  var systemUse = 0.0
  /// 菜单项（.menuItem）：哪个 App 的哪一项、路径的搜索名；别的结果是 nil
  var menuItem: MenuSearch.Entry?

  /// 同一个 App 开着几份时（open -n、多开工具），带对象模式里一份一行，靠它分清（对标排查 scripts-A10）；只有一份的是 nil
  var pid: Int32?

  var id: String { kind.rawValue + "\n" + target + (pid.map { "\n\($0)" } ?? "") }

  /// 内置动作此刻的状态（AppDelegate 在每次搜索时给）：暂停记录剪贴板了没有、复制即译开没开、钉图（nil = 没有钉图，
  /// true = 藏着）、能不能检查更新（正式版）、正在录的是录屏还是录音（录着时那一项是「停止录屏」/「停止录音」；nil = 没在录）、
  /// 状态屏有哪些状态（每个一条结果）、它的全局快捷键是不是直接进排在最前面的那个（是的话那一条带键帽）、
  /// 开着哪些功能（Feature：关着的功能的动作和它那一节的菜单栏项都不列；放在这里，缓存才会跟着开关变）
  struct ActionState: Equatable {
    var recordingPaused = false
    /// 「忽略下一次复制」等着（第七轮体检 U6）
    var skipsNextCopy = false
    var copyToTranslate = false
    var pinsHidden: Bool?
    var checksUpdates = false
    var recording: HotKeyAction?
    /// 在录的那一段暂停着（issue #48：「暂停 / 继续录制」那一项叫「继续录制」）
    var recordPaused = false
    /// 保持唤醒手动开着一段（那一项叫「停止保持唤醒」）
    var awake = false
    /// 菜单栏收纳露着收起的图标（那一项叫「收起菜单栏图标」）
    var menuBarExpanded = false
    var statusPresets: [StatusPreset] = []
    var statusEntersFirst = false
    /// 不遮屏、鼠标没拦着时正在的那个状态（菜单栏最上面「退出「X」」，issue #60 B6）；别的时候 nil
    var statusExitTitle: String?
    /// 剪贴板的粘贴队列排着时是「2 / 5」（第七轮体检 N9：「粘贴下一条」「停止粘贴队列」只在这时列）；nil = 没在排队
    var pasteQueue: String?
    var features = Set(Feature.allCases.filter(\.isAvailable))

    /// 这一项正在进行（标题换成「停止…」）：录屏 / 录音在录、保持唤醒手动开着；暂停 / 继续录制是「暂停着」（叫「继续录制」），
    /// 隐藏 / 显示全部钉图是「藏着」（叫「显示全部钉图」）
    func isRunning(_ action: HotKeyAction) -> Bool {
      if action == .recordPause { return recordPaused }
      if action == .pinsToggle { return pinsHidden == true }
      return recording == action || (action == .keepAwake && awake)
        || (action == .menuBarTidy && menuBarExpanded)
    }

    /// 菜单栏、启动器、主界面列不列这一项：暂停 / 继续录制只在录屏 / 录音录着时列，粘贴下一条只在排着粘贴队列时列，
    /// 隐藏 / 关闭全部钉图只在有钉图时列；
    /// 窗口切换器（2026-12-14）一直不列：按住修饰键连按、松开就切的东西，从菜单里点开没有可松的键
    /// （快捷键页、速查表照常列：那里是设键的地方）；弹出访达右键菜单（2026-12-31）也是：菜单出在鼠标旁边，从别处点开没有意义
    func lists(_ action: HotKeyAction) -> Bool {
      switch action {
      case .recordPause: recording != nil
      case .pasteNext: pasteQueue != nil
      case .pinsToggle, .pinsClose: pinsHidden != nil
      case .windowSwitcher, .windowSwitcherApp, .finderPopup: false
      default: true
      }
    }
  }

  /// 内置动作（体检 A26）：和菜单栏同名同序——按 HotKeyAction.sections（只列开着的功能，启动器自己除外），每节末尾接上那一节的
  /// MenuExtra（暂停记录剪贴板、复制即译），最后设置、快捷键速查表、关于、检查更新（正式版）、
  /// 退出 Kitty Tools（菜单栏图标隐藏时只剩这里能退出，第 9 批 M1）。状态屏那一节不是一条「状态屏」，而是每个状态一条（Z10）。
  /// 老的 6 个 id 保留（使用记录按 id 累计），新加的用 HotKeyAction.rawValue / MenuExtra.rawValue。
  /// 按状态缓存：每敲一个字都要列一遍，拼音转写不便宜
  /// caching：false = 不读也不写缓存（只缓存一份，偶尔要一次别的状态时别把常用的那份顶掉）
  static func actions(_ state: ActionState = .init(), caching: Bool = true) -> [LauncherItem] {
    if caching, let cached = actionCache, cached.state == state { return cached.items }
    var items: [LauncherItem] = []
    let extras = MenuExtra.allCases.filter { $0.isAvailable(state) }
    for section in HotKeyAction.visibleSections(enabled: state.features) {
      for hotKey in section.actions where hotKey != .launcher && state.lists(hotKey) {
        if hotKey == .statusScreen {
          var statuses = state.statusPresets.map(statusPreset)
          if !statuses.isEmpty, state.statusEntersFirst { statuses[0].isFirstStatusPreset = true }
          items += statuses
          continue
        }
        items.append(
          action(
            actionID(hotKey), hotKey.titleResource(recording: state.isRunning(hotKey)),
            aliases[hotKey] ?? "")
        )
      }
      for extra in extras where section.actions.contains(where: { $0 == extra.section }) {
        items.append(action(extra, state))
      }
    }
    items += extras.filter { $0.section == nil }.map { action($0, state) }
    if caching { actionCache = (state, items) }
    return items
  }

  /// 菜单栏那一项的启动器版：标题去掉菜单的「…」，开关写开没开
  private static func action(_ extra: MenuExtra, _ state: ActionState) -> LauncherItem {
    let subtitle =
      switch (extra, extra.isOn(state)) {
      case (.pauseClipboard, let on?): on ? String(localized: "已暂停") : String(localized: "正在记录")
      case (.skipNextCopy, let on?): on ? String(localized: "等着下一次复制") : "Kitty Tools"
      case (_, let on?): on ? String(localized: "已开启") : String(localized: "已关闭")
      default: "Kitty Tools"
      }
    return action(
      extra.rawValue, extra.titleResource, extra.alias, subtitle: subtitle, trimsEllipsis: true)
  }

  private static var actionCache: (state: ActionState, items: [LauncherItem])?

  /// 状态屏的状态在启动器里的 id 前缀（后面接 StatusPreset.id；收藏按它认）
  /// nonisolated：排序（LauncherMatch.priority，不绑主线程）要读
  nonisolated static let statusPresetPrefix = "statusScreen:"

  nonisolated var isStatusPreset: Bool {
    kind == .action && target.hasPrefix(Self.statusPresetPrefix)
  }

  /// 状态屏的一个状态：标题是状态的标题，副标题同别的内置动作，右侧类型写「状态屏」；输状态的标题、「状态屏」、
  /// 拼音都搜得到。↩ 直接进入、不确认，所以同分时排在别的结果后面、也不记使用（LauncherMatch.priority、LauncherModel）
  private static func statusPreset(_ preset: StatusPreset) -> LauncherItem {
    var item = action(statusPresetPrefix + preset.id, preset.titleResource, "Status Screen")
    let family = searchTerms(
      HotKeyAction.statusScreen.title, HotKeyAction.statusScreen.titleResource)
    item.names += family.names.filter { !item.names.contains($0) }
    item.initials += family.initials.filter { !item.initials.contains($0) }
    item.presetEmoji = preset.symbol
    return item
  }

  /// 对得上全局热键的内置动作的 id：老的 5 个和钉图两项沿用旧名（使用记录按 id 累计，改名会丢），新加的用 rawValue
  static func actionID(_ action: HotKeyAction) -> String {
    switch action {
    case .clipboard: "clipboard"
    case .inputTranslate: "translate-input"
    case .screenshot: "screenshot"
    case .screenshotTranslate: "translate-screenshot"
    case .recognizeText: "ocr"
    case .pinsToggle: "pins-toggle"
    case .pinsClose: "pins-close"
    default: action.rawValue
    }
  }

  /// 脚本命令的两条内置动作（2026-11-07 第二轮 D2）：新建脚本（第三轮 D2 起打开设置里那张小表单）、复制给 AI 的写法说明；
  /// 脚本命令关着时不列（LauncherModel.scriptsOn）
  static let newScriptID = "scripts-new"
  static let scriptGuideID = "scripts-ai-guide"
  static let scriptActions: [LauncherItem] = [
    action(newScriptID, "新建脚本", "New Script Command 脚本命令"),
    action(scriptGuideID, "复制脚本写法说明（给 AI）", "Copy Script Guide AI 脚本写法 提示词"),
  ]

  /// 英文别名（只进 names）
  private static let aliases: [HotKeyAction: String] = [
    .clipboard: "Clipboard History", .snippets: "Snippets Text Expansion Templates",
    .selectionTranslate: "Selection Translate",
    .inputTranslate: "Translate Input", .translateReplace: "Translate Replace",
    .screenshotTranslate: "Screenshot Translate", .screenshot: "Screenshot Capture",
    .screenshotLastRegion: "Capture Last Region",
    .delayedScreenshot: "Delayed Screenshot Timer Self-timer 延时 定时 倒计时",
    .recognizeText: "OCR Recognize Text QR",
    .scrollScreenshot: "Scrolling Screenshot Long Full Page 滚动截图 滚动截屏 整页截图 长图",
    .pickColor: "Color Picker Eyedropper Hex 取色器 吸管 拾色 颜色 色值",
    .screenRecord: "Screen Recording Record Video",
    .audioRecord: "Audio Recording Record Voice Microphone",
    .recordPause: "Pause Resume Recording 暂停录屏 继续录屏 暂停录音 继续录音",
    // 「钉图」：标题是「钉住剪贴板里的图或文字」，不放进来搜「钉图」找不到它（菜单里的另两项都叫「…钉图」）；剪贴板里的文字也能钉（issue #4），
    // 别家叫「贴图」
    .pinClipboard: "Pin Clipboard Image Text 钉图 贴图",
    .pinsToggle: "Show Hide Pins 隐藏钉图 显示钉图 贴图",
    .pinsClose: "Close Unpin Dismiss Pins 关闭钉图 取消钉图 取消所有钉图 一键关闭钉图 贴图",
    // 「便签」：标题是「快速记一条」，不放进来搜「便签」找不到它（另两项标题里就有）
    .noteCapture: "Quick Note Capture 便签", .noteNew: "New Note", .noteAll: "All Notes",
    .noteDeck: "Notes on Screen Edge 便签 侧边",
    // 产品体检 C7：搜「便签」「划词」「选中」都找得到
    .noteFromSelection: "Note Selected Text Selection 便签 划词 选中 记成便签",
    // 第八族：搜「启动台」「launchpad」「应用」都找得到它（和现有的「启动器」是两个东西，名字分开）
    .launchpad: "Launchpad 启动台 应用",
    // 转文字（插件，2026-12-03）：搜「字幕」「转写」「语音」都找得到
    .transcribe: "Transcribe Speech to Text Subtitles Captions 字幕 转写 语音转文字 录音转文字 视频转文字",
    // 主界面（2026-10-29）：搜「全部功能」「功能」也找得到
    .home: "Home Main Window 全部功能",
    // 粘贴下一条（第七轮体检 N9）：搜「队列」「下一条」都找得到
    .pasteNext: "Paste Next Queue Stack 粘贴队列 下一条",
    // 保持唤醒（插件）：搜「awake」「防息屏」「不睡眠」都找得到这一项（按一下开无限期，开着时叫「停止保持唤醒」）
    .keepAwake: "Keep Awake Caffeinate Caffeine Prevent Sleep 防息屏 防止睡眠 不睡眠 屏幕常亮",
    // 菜单栏收纳（插件，2026-12-09）：搜「菜单栏」「隐藏图标」「收纳」都找得到
    .menuBarTidy: "Show Hidden Menu Bar Icons Menu Bar Tidy 菜单栏 隐藏图标 收纳",
    .menuBarTidyAll: "Show All Menu Bar Icons Menu Bar Tidy 菜单栏 全部图标 收纳",
    .menuBarTidyPanel: "Open Hidden Icons Panel Menu Bar Tidy 菜单栏 面板 收纳",
    .menuBarTidyProfile: "Switch Menu Bar Profile 菜单栏 配置档 收纳",
    .menuBarTidyPresent: "Menu Bar Presentation Mode 菜单栏 演示 隐私 收纳",
    // 窗口布局（插件，2026-12-19，拍板 W5）：打「左半」「最大化」「居中」、英文的 left half、maximize 都出这一项；都带「窗口」「窗口布局」
    .layoutLeftHalf: "Left Half Window Snap Tile 左半 左边 左屏 窗口 分屏 窗口布局",
    .layoutRightHalf: "Right Half Window Snap Tile 右半 右边 右屏 窗口 分屏 窗口布局",
    .layoutTopHalf: "Top Half Window Snap 上半 上边 窗口 分屏 窗口布局",
    .layoutBottomHalf: "Bottom Half Window Snap 下半 下边 窗口 分屏 窗口布局",
    .layoutTopLeft: "Top Left Quarter Corner Window 左上 左上角 窗口 分屏 窗口布局",
    .layoutTopRight: "Top Right Quarter Corner Window 右上 右上角 窗口 分屏 窗口布局",
    .layoutBottomLeft: "Bottom Left Quarter Corner Window 左下 左下角 窗口 分屏 窗口布局",
    .layoutBottomRight: "Bottom Right Quarter Corner Window 右下 右下角 窗口 分屏 窗口布局",
    .layoutFirstThird: "First Left Third Window 左三分之一 三分之一 窗口 分屏 窗口布局",
    .layoutCenterThird: "Center Middle Third Window 中间三分之一 三分之一 窗口 分屏 窗口布局",
    .layoutLastThird: "Last Right Third Window 右三分之一 三分之一 窗口 分屏 窗口布局",
    .layoutFirstTwoThirds: "First Left Two Thirds Window 左三分之二 三分之二 窗口 分屏 窗口布局",
    .layoutLastTwoThirds: "Last Right Two Thirds Window 右三分之二 三分之二 窗口 分屏 窗口布局",
    .layoutMaximize: "Maximize Window Fill Zoom 最大化 铺满 放大 全屏 窗口 窗口布局",
    .layoutAlmostMaximize: "Almost Maximize Window 几乎最大化 接近最大化 最大化 窗口 窗口布局",
    .layoutCenter: "Center Window Middle 居中 中间 窗口 窗口布局",
    .layoutRestore: "Restore Window Undo Layout 还原 恢复 撤销 窗口 窗口布局",
    .layoutPreviousDisplay: "Previous Display Screen Monitor Move Window 上一块屏幕 上一个显示器 换屏 窗口 窗口布局",
    .layoutNextDisplay: "Next Display Screen Monitor Move Window 下一块屏幕 下一个显示器 换屏 窗口 窗口布局",
  ]

  /// trimsEllipsis：菜单栏那一项的标题去掉菜单的「…」（中文原文、英文同样去掉再进搜索名）
  private static func action(
    _ id: String, _ resource: LocalizedStringResource, _ alias: String,
    subtitle: String = "Kitty Tools", trimsEllipsis: Bool = false
  ) -> LauncherItem {
    let trim = { (text: String) in trimsEllipsis ? text.replacing("…", with: "") : text }
    let title = trim(String(localized: resource))
    let terms = searchTerms(
      title, chinese: trim(resource.chinese), english: trim(resource.english), aliases: [alias])
    return LauncherItem(
      kind: .action, target: id, title: title, subtitle: subtitle, names: terms.names,
      initials: terms.initials)
  }

  /// 搜索中英都认（拍板 D7，TRANSLATION.md「搜索中英都认」）：显示的标题、中文原文和它的全拼、英文、另给的英文别名都进 names
  /// （折叠过、不重复），首字母取别名、英文的缩写和中文的拼音首字母。title 是显示的那个（英文界面里是英文）；resource 是 nil 的
  /// （用户自己起的名字）只按 title 和它的拼音。中文界面里的名字和以前一样，只多出英文（多半已经在别名里）
  nonisolated static func searchTerms(
    _ title: String, _ resource: LocalizedStringResource?, aliases: [String] = []
  ) -> (names: [String], initials: [String]) {
    searchTerms(title, chinese: resource?.chinese, english: resource?.english, aliases: aliases)
  }

  /// 同上，中文原文、英文另给（标题去掉了「…」的、脚本头部两种语言各写一份的）；chinese 是 nil 时按 title 转拼音
  nonisolated static func searchTerms(
    _ title: String, chinese: String?, english: String?, aliases: [String] = []
  ) -> (names: [String], initials: [String]) {
    let pinyin = AppCatalog.pinyin(chinese ?? title)
    var names: [String] = []
    for name in [title, chinese] + aliases + [english, pinyin?.full] {
      guard let name = name.map(LauncherMatch.fold), !name.isEmpty, !names.contains(name) else {
        continue
      }
      names.append(name)
    }
    var initials: [String] = []
    let latin = (aliases + [english]).compactMap { $0 }.filter { !$0.isEmpty }
    for initial in latin.map(LauncherMatch.initials) + [pinyin?.initials].compactMap({ $0 })
    where !initial.isEmpty && !initials.contains(initial) {
      initials.append(initial)
    }
    return (names, initials)
  }

  var symbol: String {
    // 状态屏的状态：行里画的是表情（LauncherPanelView），没选表情时才用到这个垫的符号
    if presetEmoji != nil { return StatusPreset.plainSymbol }
    // 对得上全局热键的内置动作（和 cb 那一行）用 HotKeyAction 的符号：和菜单栏、快捷键页是同一个图标
    if kind == .action || kind == .clip, let action = hotKeyAction { return action.symbol }
    return switch (kind, target) {
    case (.action, Self.newScriptID): "plus.square.fill"
    case (.action, Self.scriptGuideID): "doc.on.clipboard.fill"
    case (.action, _): MenuExtra(rawValue: target)?.symbol ?? "gearshape"
    case (.translate, _): SettingsPage.translate.symbol
    case (.system, let target) where target.hasPrefix(SystemShortcuts.prefix):
      "square.stack.3d.up.fill"
    case (.system, _): SystemCommand(rawValue: target)?.symbol ?? "power"
    case (.process, _), (.script, _), (.scriptResult, _): "terminal.fill"
    case (.ip, let target):
      target.hasPrefix("public")
        ? "globe.asia.australia.fill" : IPAddresses.isVPN(target) ? "lock.shield.fill" : "network"
    case (.url, _): "globe"
    case (.search, _), (.prompt, _): "magnifyingglass"
    case (.calculation, _): "equal.square"
    default: "doc"
    }
  }

  /// 「sn」那一行的 payload（同是 .clip，搜的是片段）
  static let snippetsPayload = "snippets"
  var isSnippetsClip: Bool { kind == .clip && payload == Self.snippetsPayload }

  /// 对应的全局热键：内置动作、cb 那一行（剪贴板）、sn 那一行（片段）、fy 那一行（输入翻译）选中时右侧显示它的键帽（N10）
  var hotKeyAction: HotKeyAction? {
    switch kind {
    case .clip: isSnippetsClip ? .snippets : .clipboard
    case .translate: .inputTranslate
    case .action:
      isFirstStatusPreset
        ? .statusScreen : HotKeyAction.allCases.first { Self.actionID($0) == target }
    default: nil
    }
  }
}
