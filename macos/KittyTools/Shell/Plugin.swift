// 插件的声明（2026-11-17 插件页改版，拍板页 https://claude.ai/artifact/FddFbxDbUETWmu2x7asZQv「全部按推荐」，PLAN §10「插件页改版」）：
// 每个插件归哪一组（A2）、要哪些授权和各自为什么要（C1：结构化，各自现查这台给没给）、添加状态跟不跟同步（F2）、
// 介绍页的「能做什么」「怎么用」「后台」（A5）。「全部插件」页、介绍页、插件自己页的「权限」组、同步留在本机的键
// （SettingsSync.localKeys）都读这里；新加插件在这里补齐（PluginTests 查每个插件都写了）。

import Foundation

/// 插件要的一项授权：哪一种、为什么要（介绍页和插件页「权限」组那一行的说明）、什么时候才要
struct PluginPermission {
  let kind: Permissions.Kind
  let reason: LocalizedStringResource
  /// 打开这个偏好（Bool，按 bool(forKey:) 读，注册过默认值的照默认值）才要；nil = 添加了就要。例外：Prefs.trackpadEdge 是「四条边里有一条设了动作，或者有手势发快捷键、系统动作」（isOn(_:in:)）
  var option: String? = nil

  /// 此刻缺不缺：要它（添加了就要，或开关开着）、而且这台确定没给（查不了的不算缺）
  func isMissing(isOn: (String) -> Bool, granted: (Permissions.Kind) -> Bool?) -> Bool {
    (option.map(isOn) ?? true) && granted(kind) == false
  }

  /// option 开没开：一般是一个开关；触控板手势的边缘滑动不是一个开关，是四条边里有一条设了动作（issue #59 E1）
  static func isOn(_ option: String, in defaults: UserDefaults) -> Bool {
    option == Prefs.trackpadEdge
      ? EdgeSlide.anyOn(in: defaults)
        || TrackpadGestureBindings(
          text: defaults.string(forKey: Prefs.trackpadGestureBindings) ?? ""
        ).needsAccessibility
      : defaults.bool(forKey: option)
  }
}

extension Feature {
  /// 「全部插件」页的分组（拍板 A2：按用途；组内按 Feature 的先后，空的组不画）。「键盘与鼠标」是拍板页上预留的，
  /// 2026-11-17 平滑滚动先来、建了这一组
  enum PluginGroup: CaseIterable {
    case notesAndReminders, desktop, keyboardAndMouse, sleepAndScreen

    var title: LocalizedStringResource {
      switch self {
      case .notesAndReminders: "记录与提醒"
      case .desktop: "桌面"
      case .keyboardAndMouse: "键盘与鼠标"
      case .sleepAndScreen: "睡眠与屏幕"
      }
    }

    /// 这一组里这台系统上有的插件（按 Feature 的先后）
    var plugins: [Feature] {
      Feature.allCases.filter { $0.isPlugin && $0.isAvailable && $0.pluginGroup == self }
    }
  }

  /// 归哪一组；不是插件的 nil
  var pluginGroup: PluginGroup? {
    switch self {
    case .snippets, .notes, .reminders, .transcribe: .notesAndReminders
    case .launchpad, .dockPreview, .finderMenu, .menuBarTidy, .windowLayout, .island: .desktop
    case .smoothScroll, .appShortcuts, .keyRemapping, .trackpadGestures: .keyboardAndMouse
    case .statusScreen, .keepAwake, .bluetoothSnooze: .sleepAndScreen
    default: nil
    }
  }

  /// 要的授权（拍板 C1）。只列这个插件自己要的；「打开某个开关才要」的写 option
  @MainActor var pluginPermissions: [PluginPermission] {
    switch self {
    case .snippets:
      [
        PluginPermission(
          kind: .accessibility, reason: "打关键词展开片段要它",
          option: Prefs.clipboardSnippetExpand)
      ]
    case .statusScreen:
      [PluginPermission(kind: .accessibility, reason: "进入时拦住键盘鼠标；没有它进不了状态屏")]
    case .dockPreview:
      [
        PluginPermission(kind: .accessibility, reason: "知道鼠标停在哪个图标上，列出、切换和关掉窗口；没有它用不了"),
        PluginPermission(kind: .screenRecording, reason: "截窗口的缩略图；没有它只列窗口的名字"),
      ]
    case .finderMenu:
      [
        PluginPermission(kind: .finderExtension, reason: "系统要你自己打开一次访达扩展，右键里才会出现这几项"),
        PluginPermission(
          kind: .accessibility, reason: "打开「⌘X 剪切、⌘V 移动」时接住访达里的这两个键", option: Prefs.finderMenuKeys),
      ]
    case .bluetoothSnooze:
      [PluginPermission(kind: .bluetooth, reason: "开关蓝牙；没有它这个插件什么都不做")]
    case .smoothScroll:
      [PluginPermission(kind: .accessibility, reason: "接住鼠标滚轮再滑出去；没有它用不了")]
    case .appShortcuts:
      [PluginPermission(kind: .accessibility, reason: "知道那个键有没有按住、读当前 App 的菜单；没有它用不了")]
    case .menuBarTidy:
      [PluginPermission(kind: .accessibility, reason: "看哪些 App 在菜单栏上有图标；没有它列不出来，收起照常")]
    case .windowLayout:
      [PluginPermission(kind: .accessibility, reason: "读写前台窗口的位置和大小；没有它摆不了窗口")]
    case .island:
      [
        PluginPermission(kind: .calendar, reason: "打开「下一个日程」时读日历", option: Prefs.islandNextEvent),
        PluginPermission(
          kind: .accessibility, reason: "打开「音量和亮度」时接管那五个键", option: Prefs.islandKeyLevels),
        PluginPermission(
          kind: .automation, reason: "正在播放读不到时，控制「音乐」「Spotify」的播放", option: Prefs.islandNowPlaying),
        PluginPermission(
          kind: .systemAudio, reason: "让正在播放的跳动条跟着声音跳；不给的话条不动", option: Prefs.islandNowPlaying),
      ]
    case .trackpadGestures:
      [
        PluginPermission(
          kind: .accessibility, reason: "设了边缘滑动、发快捷键或系统动作时发按键，滑着时让指针停在原处",
          option: Prefs.trackpadEdge)
      ]
    // 按住说话（2026-12-19）：两项都挂在那个开关下面（设置 › 转文字）
    case .transcribe:
      [
        PluginPermission(
          kind: .microphone, reason: "打开「按住说话」时听你说话，只在按着键的时候开", option: Prefs.holdToTalk),
        PluginPermission(
          kind: .accessibility, reason: "打开「按住说话」时认出按住的键、把字粘进输入框", option: Prefs.holdToTalk),
      ]
    default: []
    }
  }

  /// 添加着时此刻缺的授权（「全部插件」那一行的「要授权」、插件页「权限」组排到最上面，拍板 C2）；没添加的不算缺。
  /// 查授权要跨进程问系统：列表这种常重画的地方在页面出现、设置窗重新当 key 时查一次存起来，别在每次画行时调
  @MainActor func missingPermissions(_ defaults: UserDefaults = .standard) -> [PluginPermission] {
    guard isOn else { return [] }
    return pluginPermissions.filter {
      $0.isMissing(isOn: { PluginPermission.isOn($0, in: defaults) }, granted: \.isGranted)
    }
  }

  /// 添加状态跟不跟同步（拍板 F2）：一添加就要这台弹授权框、去系统设置打开的（程序坞预览、访达右键、睡眠关蓝牙、平滑滚动、
  /// App 快捷键——同步
  /// 过去会在那台凭空弹框；平滑滚动还跟这台接没接鼠标有关），和跟这台的屏幕、触控板有关的（启动台，连同它整页的设置）只在这台。
  /// 状态屏只在进入时才要辅助功能，跟着同步。触控板手势跟这台有没有触控板、系统的三指手势开没开有关，也只在这台（绑了什么照样同步）。
  /// 窗口布局（2026-12-19）一添加就占一整套 ⌃⌥ 快捷键、按下就要辅助功能，只在这台
  var syncsAddition: Bool {
    ![
      .launchpad, .dockPreview, .finderMenu, .bluetoothSnooze, .smoothScroll, .appShortcuts,
      .keyRemapping, .trackpadGestures, .menuBarTidy, .windowLayout,
    ]
    .contains(self)
  }

  /// 介绍页「能做什么」：两三条
  var pluginPoints: [LocalizedStringResource] {
    switch self {
    case .snippets:
      Self.points(
        "常用的一段文字存成片段：地址、签名、回复模板，在剪贴板面板里一按就粘",
        "给片段设一个关键词，在任何 App 里打出来就换成全文；输密码时、你指定的 App 里不展开",
        "片段里能留光标停的位置，也能插入最近复制的内容或当场填的字")
    case .notes:
      Self.points(
        "快速记一条，记完就收起来", "屏幕边缘的那一叠：鼠标靠过去就扇开，点开就能改",
        "Markdown 样式、任务清单、行内图片；能导出导入、几台 Mac 同步")
    case .reminders:
      Self.points(
        "一次、每天、每周、每月，或每隔一阵提醒一次", "到点在刘海岛、屏幕边框或全屏提醒你，能稍后再响",
        "启动器里打一句话就能建一条")
    case .statusScreen:
      Self.points(
        "离开电脑时盖住所有屏幕，显示「马上回来」这类告示", "拦住键盘鼠标，擦屏幕、孩子乱按都不怕；按住 Esc 退出",
        "有哪些状态、各是什么样子都能自己改")
    case .launchpad:
      Self.points("全屏的 App 图标网格：翻页、搜索、拖成文件夹", "触控板捏合、触发角或 F4 打开")
    case .dockPreview:
      Self.points(
        "鼠标停在程序坞的 App 图标上，弹出它所有窗口的缩略图", "点一张切过去，悬停点 ✕ 关掉；按 ⌘Tab 时也能显示",
        "按 ⌥Tab 一次看所有窗口的缩略图，按住挑、松开就切过去")
    case .finderMenu:
      Self.points(
        "在访达里右键：新建文件、拷贝路径、用指定的 App 打开", "移动、复制到常用的位置（也能用 ⌘X、⌘V），压缩和解压",
        "列上自己写的脚本；网盘的文件夹里没有右键项，用快捷键弹出同样的菜单")
    case .keepAwake:
      Self.points(
        "手动开一段：无限期、几小时，或到某一刻", "按时段自动开，比如工作日 9:00–18:00；也能在指定的 App 开着时自动开",
        "可以只防系统睡眠、让屏幕照常熄")
    case .bluetoothSnooze:
      Self.points("合上盖子睡下去时关掉蓝牙，放进包里不会被蓝牙鼠标、键盘弄醒", "醒来时只打开睡前自己关掉的蓝牙；接着外接显示器时不关")
    case .smoothScroll:
      Self.points(
        "普通鼠标的滚轮像触控板那样滑着滚；滑多久、一格滚多远都能调，按住 ⌥ 或 ⌃ 能滚快、滚慢，按住 ⌘ 能平滑缩放",
        "鼠标单独反向（妙控鼠标也行），触控板不变；指针顶在屏幕边上拨滚轮能调亮度、音量",
        "在游戏、虚拟机这类自己管滚轮的 App 里自动不平滑（反向照旧），也能自己加")
    case .appShortcuts:
      Self.points(
        "在任何 App 里单独按住 ⌘ 一会儿，弹出它菜单里的全部快捷键，按菜单分组；按哪个键能换成 ⌥ ⌃ ⇧",
        "按着那个键再按别的键，这一下照常给 App；点一行直接执行",
        "点一下搜索框能留住，打字搜菜单里的名字；启动器里打字也搜得到当前 App 的菜单项，没有快捷键的也算")
    case .keyRemapping:
      Self.points("为每把键盘分别选择源键和目标键", "支持 F1–F24 和苹果的 🌐 Globe / Fn")
    case .trackpadGestures:
      Self.points(
        "三指、四指、五指的轻点、双击、长按，和单指在四个角的轻点、双击，各打开一个功能、运行一条启动器命令、发一个快捷键或做一样系统动作，也能只在某个 App 里做",
        "一根手指顺着触控板的边滑动调亮度、音量、切换 App、快进快退，滑着时指针停在原处", "在快捷键页里停用了快捷键的 App 里，轻点、长按同样不响应")
    case .transcribe:
      Self.points(
        "录音、录屏转成文字：在这台 Mac 上识别，不联网，录音不上传",
        "任意音频、视频文件也能转；导出文字、SRT 和 VTT 字幕",
        "文字稿按段带时间，点一下从那里播放；1 小时的录音约 1 分钟转完")
    case .menuBarTidy:
      Self.points(
        "挑出不常用的 App，把它们的菜单栏图标收起来；新出现的图标能自动收起或先问你",
        "点小箭头或按快捷键露出来，过一会儿自己收回；⌥ 点查看始终隐藏的图标",
        "重启、换显示器后照样记得；麦克风、摄像头开始用时自动露出来")
    case .windowLayout:
      Self.points(
        "按快捷键把当前窗口摆到左右上下半屏、四个角、三分之一或三分之二，最大化、居中",
        "挪到上一块 / 下一块屏时大小和位置按比例换算；摆错了一键还原",
        "启动器、菜单栏、触控板手势和鼠标按键里也能摆")
    case .island:
      // 「点刘海叫出快捷动作」页头那句说明（blurb）和「怎么用」已经说了，这里不重复（产品体检 L4；介绍页顶上的小预览 2026-12-18 起没了）
      Self.points(
        "录屏计时、提醒倒数、正在播放的歌挂在刘海两边", "能另外打开下一个日程、音量和亮度",
        "文件拖到刘海上先放着，点刘海拿出来打开、拖走或隔空投送")
    default: []
    }
  }

  /// 介绍页「怎么用」那一句（快捷键另外按动作自动列）
  var pluginHowTo: LocalizedStringResource? {
    switch self {
    case .snippets: "在剪贴板面板的「片段」里新建和粘贴；启动器里打 sn 直接打开"
    case .notes: "屏幕边缘的那一叠一直在；菜单栏、主界面和启动器里也有"
    case .reminders: "启动器里打一句话，或在菜单栏、主界面里新建"
    case .statusScreen: "从菜单栏、主界面或启动器进入"
    case .launchpad: "触控板捏合、触发角，或从菜单栏、启动器打开"
    case .dockPreview: "鼠标停在程序坞的图标上；按 ⌥Tab 切换窗口"
    case .finderMenu: "添加后在访达里右键；第一次要在系统设置里打开访达扩展"
    case .keepAwake: "菜单栏、主界面，或在启动器里打「awake 2小时」"
    case .bluetoothSnooze: "添加后自己工作，没有快捷键和菜单"
    case .smoothScroll: "添加后拨鼠标滚轮就是；按住 ⌥ 滚动临时不平滑，按住 ⇧ 左右滚"
    case .appShortcuts: "单独按住 ⌘ 约 1 秒（按哪个键、多久都能改）；不想长按的话在快捷键页另设一个组合"
    case .keyRemapping: "选中键盘，再添加一条映射规则"
    case .trackpadGestures: "添加后四指轻点触控板打开剪贴板历史；别的手势、四个角和四条边在这个插件的设置里选"
    case .transcribe: "录音卡、视频卡上点「转文字」，或者从菜单栏打开文件、把音频视频拖进转文字窗口"
    case .menuBarTidy: "在设置里挑要收起的 App；点菜单栏上的小箭头或按快捷键露出来，过一会儿自己收回"
    case .windowLayout: "添加后按 ⌃⌥← → ↑ ↓ 摆到半屏、⌃⌥↩ 最大化；别的键在快捷键页里看和改"
    case .island: "点刘海、指针停在刘海上，或用快捷键打开"
    default: nil
    }
  }

  /// 菜单栏收纳的「后台」：27 是白名单，15–26 是两条分隔线（三元式里只抽得出第一个字面量，各写一个）
  private static let tidyAllowListBackground: LocalizedStringResource =
    "收着时让系统只显示没收起的 App 的图标；收着时每秒看一眼麦克风、摄像头有没有开始用。退出、移除时图标全部放回来"
  private static let tidySwitchBackground: LocalizedStringResource =
    "收着时在 系统设置 › 菜单栏 里把收起的 App 关掉，露出来时打开；退出、移除时全部打开回来。Kitty 在收着时意外退出的话，要等它再打开才回来"
  private static let tidyDividersBackground: LocalizedStringResource =
    "收着时把分隔线撑开，把它左边的图标推出屏幕；有新图标、图标跑了位时，等你停下鼠标和键盘再把它挪好。退出、移除时图标全部放回来"

  /// 介绍页「后台」那一行：添加着时在后台做什么
  var pluginBackground: LocalizedStringResource? {
    switch self {
    case .snippets: "打开了「打关键词展开片段」、又有片段设了关键词时，看你打的字认关键词，不记录打的内容；一条都没设关键词时不听键盘"
    case .notes: "屏幕边缘一条细药丸；开着同步时跟着合"
    case .reminders: "等着下一条提醒；开会时算专注模式的话，有开着的提醒时另看别的 App 有没有在用麦克风（不听声音）；一条都没有时什么都不跑"
    case .statusScreen: "没进入时什么都不跑"
    case .launchpad: "看着触控板捏合和触发角，装卸 App 时重扫一遍"
    case .dockPreview: "看着程序坞；鼠标停在图标上、按切换窗口的快捷键时才截缩略图；记着最近用过哪些 App；打开了「点图标收起前台 App」才看着鼠标点在哪个图标上"
    case .finderMenu: "只在你右键、按快捷键时动；打开了「⌘X 剪切、⌘V 移动」才看着按给访达的这两个键，别的键不看、不记"
    case .keepAwake: "开着时让系统别睡；设了 App 时另看正在运行的 App，没开时别的什么都不跑"
    case .bluetoothSnooze: "等着电脑睡下去；醒来时只打开睡前自己关掉的蓝牙"
    case .smoothScroll: "接住鼠标滚轮，在单独一条线程上滑出去；不碰触控板，没在滚时什么都不做"
    case .appShortcuts: "看着设的那个键有没有单独按住；按够了、或者在启动器里打字时才读一次前台 App 的菜单，启动器收起半分钟后丢掉"
    case .keyRemapping: "映射交给系统做，不看你按了什么键；只在键盘连上、断开和电脑醒来时核对一遍"
    case .trackpadGestures:
      "设了手势才读触控板上的手指，只认没挪动的轻点和长按；设了角落时另看鼠标什么时候按下，碰上系统的点按就不做；设了边缘滑动时另看指针移动，只在滑着时把它留在原处；设了切换 App、快进快退时另记前台换到了哪个 App；有辅助功能授权时另看鼠标键，几根手指一起按下去的那一下算轻点、不再点到东西；一个都没设时什么都不读"
    case .transcribe: "没在转的时候什么都不跑；打开了「按住说话」时看着那个键有没有单独按住，按着时才开麦克风；识别在系统服务里做"
    case .menuBarTidy:
      MenuBarTidy.usesDividers
        ? Self.tidyDividersBackground
        : UserDefaults.standard.string(forKey: Prefs.menuBarTidyEngine) == "systemSwitch"
          ? Self.tidySwitchBackground : Self.tidyAllowListBackground
    case .windowLayout: "什么都不跑；按下快捷键时才读写那一扇窗口，记着摆之前的大小好还原"
    case .island:
      "看着指针有没有停在刘海上；开着文件暂存时看鼠标的按下、拖动、松开，按下时读一下拖放剪贴板变没变，拖到刘海附近才看里面有没有文件；打开了系统提示才听电源、耳机、网络，打开了正在播放才起一个读播放信息的小进程，放歌时听那个 App 的声音算跳动条的高低（不保存，能单独关掉），打开了下一个日程才读日历，打开了整点报时、日程的提示音或开始时的卡才看别的 App 有没有在用麦克风（不听声音），打开了音量和亮度才接那五个键。不添加时提示照常弹"
    default: nil
    }
  }

  // 没有刘海屏的 Mac 上刘海岛换一套说法（产品体检 A4，2026-11-27）：点刘海用不了，介绍页、插件页那一行、欢迎引导里不说「点刘海」。
  // notch 由界面传（Island.hasHome：有刘海的屏，或者「显示在」选了主显示器、所有显示器；截图自检摆），别的插件照旧

  /// 一句话（插件页那一行、介绍页页头、引导）
  func blurb(notch: Bool) -> LocalizedStringResource {
    guard self == .island, !notch else { return blurbResource }
    return "用快捷键叫出快捷动作，提醒倒数、下一个日程挂在菜单栏上、点开是卡片，文件拖到菜单栏正中暂存"
  }

  /// 介绍页「能做什么」
  func pluginPoints(notch: Bool) -> [LocalizedStringResource] {
    guard self == .island, !notch else { return pluginPoints }
    return Self.points(
      "用快捷键叫出快捷动作和最近的提示；文件拖到菜单栏正中先放着，叫出来再拿走", "提醒倒数、下一个日程挂在菜单栏上，点一下展开成卡片",
      "能另外打开下一个日程、音量和亮度")
  }

  /// 介绍页「怎么用」那一句
  func pluginHowTo(notch: Bool) -> LocalizedStringResource? {
    guard self == .island, !notch else { return pluginHowTo }
    return "用快捷键打开，添加后在它的设置页第一行设"
  }

  /// switch 的分支是数组字面量时只有第一个分支的字被抽进目录（同元组，TRANSLATION.md 二）：经这个收参数的小函数传
  private static func points(
    _ first: LocalizedStringResource, _ second: LocalizedStringResource,
    _ third: LocalizedStringResource? = nil
  ) -> [LocalizedStringResource] {
    [first, second] + (third.map { [$0] } ?? [])
  }
}
