// 设置窗（Whisker §6 设置）：普通 NSWindow 里放 SwiftUI 的 NavigationSplitView。左边侧栏 = 家族色块 + 页名，
// 顶上的搜索框按每页的关键词筛页；右边每页一个页头（一句说明 + 功能页的总开关；标题只在工具栏里，2026-12-16）+ 分组表单。
// 记住上次看的页，窗口标题跟着页走；首次安装时盖一层欢迎引导（OnboardingView）。
// 工具栏常驻工具栏项（SettingsBackButton）：插件页及翻译服务、网页搜索、状态屏的状态等推进页在左侧放「‹ 返回」（⌘[ 同效），根页改在右侧放空占位维持标题栏高度、不把标题往右顶；
// 主菜单「显示 › 返回 ⌘[」同效（SettingsCommands，HIG：工具栏上的操作菜单栏里也要有）。
// 不用 SwiftUI Settings scene：LSUIElement 应用里它会被压到别的 App 后面，浮层上的齿轮也调不到 openSettings。
// 打开：先收起浮层 → 切成 .regular（出现 Dock 图标）并激活；关闭时切回 .accessory。
// 侧栏选中自己画（SidebarRow）：AppKit 画侧栏选中时会把 App 的强调色大幅压深（品牌粉变成暗红，截图实测约 #9C2F3E），
// 选了 8 色时也仍是系统强调色，没有公开 API 改。保留 List(selection:)（点选、↑↓、VoiceOver「已选中」、
// 跟着 navigation.page 走都还是系统的），只把外面那个 NSTableView 的 selectionHighlightStyle 设成 .none
// 让它不画（NativeHighlightOff），再用 listRowBackground 按系统同样的几何画一块。不自己写行 + 键盘导航：
// 那样焦点、↑↓、无障碍都要重做，代码多、手感还不如系统的。

import AppKit
import SwiftUI

enum SettingsPage: String, CaseIterable, Identifiable {
  // 和菜单栏、快捷键页、引导、速查表同序（记住的上次页存的是 rawValue，调顺序不受影响）。2026-11-04 功能管理拍板 M3：
  // 便签、提醒、状态屏一组，启动台、程序坞预览一组（启动台原来在便签后面）
  // 2026-11-13 起便签之后都是插件（Feature.plugins），刘海岛（2026-11-12 PR #17 加的页）也成了插件、挪到最后。
  // 2026-11-17 插件页改版（A1）：插件组第一行固定是「全部插件」（plugins，不是哪个功能的页）
  // 片段（2026-12-05 从剪贴板里分出来的功能）紧跟在剪贴板后面
  case general, clipboard, snippets, launcher, translate, screenshot, record, plugins, notes,
    reminders, statusScreen, launchpad, dockPreview, finderMenu, keepAwake, bluetoothSnooze,
    smoothScroll, appShortcuts, keyRemapping, trackpadGestures, transcribe, menuBarTidy,
    windowLayout, island,
    hotkeys, about

  var id: String { rawValue }

  /// 侧栏和搜索里列的页：macOS 15 上没有启动台（`Launchpad.isAvailable`）
  static let visible = visible(launchpad: Launchpad.isAvailable)

  /// 侧栏的分组（功能管理拍板 M2 M3；2026-11-13 插件化 P3）：通用 ｜ 文字与搜索 ｜ 截图与录制 ｜ 插件 ｜ 快捷键、关于。
  /// 和 allCases 同序，单测锁住。中间两组带标题、能折叠（section）。插件只有一行「插件」（2026-11-23 插件侧栏改版，
  /// 拍板页 https://claude.ai/artifact/Rq4GQz9jMdPrVK18HmxLAY「全部按推荐」L1：全添加 13 个时侧栏 22 行、默认窗口要滚）：
  /// 各插件的页不进侧栏，从插件页推进（sidebarPage），侧栏亮「插件」那一行
  static let groups: [[SettingsPage]] = [
    [.general], [.clipboard, .snippets, .launcher, .translate], [.screenshot, .record], [.plugins],
    [.hotkeys, .about],
  ]

  /// 侧栏里代表这一页的那一行：插件的页是「插件」（2026-11-23 L1），别的页是自己
  var sidebarPage: SettingsPage { feature?.isPlugin == true ? .plugins : self }

  /// 侧栏的一组：标题（没有就不画）、组里的页；isOff 是最底下「已关闭」那组
  struct SidebarGroup: Equatable, Identifiable {
    let title: LocalizedStringResource?
    let pages: [SettingsPage]
    var isOff = false
    /// 不拿显示出来的标题当 id（换了界面语言就变）：带标题的组用 SidebarSection 的 rawValue
    var id: String { isOff ? "off" : pages.first?.section?.rawValue ?? pages.first?.rawValue ?? "" }
  }

  /// 侧栏这一刻怎么分组（纯函数）：只留 pages 里有的（搜索匹配、这台系统有；插件的页算「插件」那一行），空了的组不画；
  /// 关着的功能（off）不在原来的组里，照侧栏顺序挪进最底下的「已关闭（N）」组（2026-11-05 用户提议，对标 VS Code 扩展栏
  /// 底下折叠着的「已停用」）
  static func sidebar(_ pages: [SettingsPage], off: Set<SettingsPage>) -> [SidebarGroup] {
    let listed = Set(pages.map(\.sidebarPage))
    let shown = groups.compactMap { group -> SidebarGroup? in
      let kept = group.filter { listed.contains($0) && !off.contains($0) }
      return kept.isEmpty ? nil : SidebarGroup(title: group.first?.section?.title, pages: kept)
    }
    let closed = allCases.filter { pages.contains($0) && off.contains($0) }
    return closed.isEmpty
      ? shown : shown + [SidebarGroup(title: "已关闭（\(closed.count)）", pages: closed, isOff: true)]
  }

  /// 侧栏里带标题的组（2026-11-04 真机反馈「间距那里有个提示」：同访达、邮件侧栏的小标题，点一下收起 / 展开，对标 PowerToys
  /// 导航的分组）。通用、快捷键与关于两组没有：一头一尾，收起来也省不了地方；「插件」只剩一行（2026-11-23 L1），也不要标题
  var section: SidebarSection? {
    switch self {
    case .clipboard, .snippets, .launcher, .translate: .text
    case .screenshot, .record: .capture
    default: nil
    }
  }

  /// 侧栏带标题、能收起的组。收起了哪几组按 rawValue 存进偏好（多语言拍板 D6：不存显示的标题，换了界面语言也认得）；
  /// 0.9.0 及以前存的是中文标题，读的时候照样认（init(stored:)），下次收起 / 展开时换成 rawValue。0.10.2 及以前还有
  /// 「插件」（plugins / 插件）一组，存着的认不出、不管
  enum SidebarSection: String {
    case text, capture

    var title: LocalizedStringResource {
      switch self {
      case .text: "文字与搜索"
      case .capture: "截图与录制"
      }
    }

    /// 偏好里存的一项：rawValue，或者旧版本存的中文标题；认不出的 nil
    init?(stored: String) {
      let legacy: [String: Self] = ["文字与搜索": .text, "截图与录制": .capture]
      guard let section = Self(rawValue: stored) ?? legacy[stored] else { return nil }
      self = section
    }
  }

  /// 这一页是哪个功能的设置（通用、快捷键、关于不是）：功能关着时侧栏里这一行变淡、标「已关闭」（M1）
  var feature: Feature? { Feature(rawValue: rawValue) }

  /// 单测喂 false 看 macOS 15 上的样子
  static func visible(launchpad: Bool) -> [SettingsPage] {
    allCases.filter { launchpad || $0 != .launchpad }
  }

  /// 没添加的插件的页（侧栏、搜索里都没有它；现读偏好）
  static func absentPlugins() -> Set<SettingsPage> {
    Set(Feature.plugins.filter { !$0.isOn }.map(\.page))
  }

  var title: String { String(localized: titleResource) }

  /// 能本地化的页名（菜单、主界面、功能名都读它；key 是中文原文）
  var titleResource: LocalizedStringResource {
    switch self {
    case .general: "通用"
    case .plugins: "插件"
    case .island: "刘海岛"
    case .clipboard: "剪贴板"
    // 「片段」在别处是单数（Snippet，条目的种类）：页名、功能名显式 key 分开
    case .snippets:
      LocalizedStringResource("settings.page.snippets", defaultValue: "片段", comment: "设置页名、功能名")
    case .launcher: "启动器"
    case .launchpad: "启动台"
    case .screenshot: "截图"
    case .record: "录制"
    case .notes: "便签"
    case .statusScreen: "状态屏"
    case .reminders: "提醒"
    case .dockPreview: "程序坞预览"
    case .finderMenu: "访达右键"
    case .keepAwake: "保持唤醒"
    case .bluetoothSnooze: "睡眠关蓝牙"
    case .smoothScroll: "平滑滚动"
    case .appShortcuts: "App 快捷键"
    case .keyRemapping: "键位映射"
    // 启动台页「触控板手势」那一行是 Trackpad gesture（捏合）：插件名显式 key 分开
    case .trackpadGestures:
      LocalizedStringResource(
        "trackpadGestures.title", defaultValue: "触控板手势", comment: "插件名：三到五指轻点、双击、长按")
    case .transcribe: "转文字"
    case .menuBarTidy: "菜单栏收纳"
    case .windowLayout: "窗口布局"
    case .translate: "翻译"
    case .hotkeys: "快捷键"
    case .about: "关于"
    }
  }

  var symbol: String {
    switch self {
    case .general: "kitty.general"
    case .plugins: "puzzlepiece.extension.fill"
    case .island: HotKeyAction.island.symbol
    case .clipboard: HotKeyAction.clipboard.symbol
    // 自己画的（2026-11-22 片段展开插件时画的，12-05 拿回来）：左上一颗闪光 + 三行字
    case .snippets: "kitty.snippets"
    case .launcher: HotKeyAction.launcher.symbol
    case .launchpad: HotKeyAction.launchpad.symbol
    case .screenshot: HotKeyAction.screenshot.symbol
    case .record: HotKeyAction.screenRecord.symbol
    case .notes: HotKeyAction.noteAll.symbol
    case .statusScreen: HotKeyAction.statusScreen.symbol
    // 自己画的闹钟（拍板 F2；icons/feature/kitty.reminders.svg）
    case .reminders: "kitty.reminders"
    case .dockPreview: "kitty.dock.preview"
    case .finderMenu: "kitty.finder.menu"
    case .keepAwake: "kitty.keep.awake"
    case .bluetoothSnooze: "kitty.bluetooth.snooze"
    case .smoothScroll: "kitty.smooth.scroll"
    case .appShortcuts: "kitty.app.shortcuts"
    case .keyRemapping: "keyboard"
    case .trackpadGestures: "hand.tap.fill"
    case .transcribe: TranscribeCenter.symbol
    case .menuBarTidy: MenuBarTidy.symbol
    // 四格窗格（快捷键页那一节、速查表那一组也是它）
    case .windowLayout: "rectangle.split.2x2.fill"
    case .translate: "kitty.translate"
    case .hotkeys: "kitty.hotkeys"
    case .about: "kitty.about"  // 品牌页：猫头
    }
  }

  /// 功能家族色（mac-whisker §3）
  var color: Color {
    switch self {
    case .general: Style.Family.general
    case .plugins: Style.Family.general
    case .island: Style.Family.general
    // 片段是剪贴板库里的东西：用剪贴板的家族色
    case .clipboard, .snippets: Style.Family.clipboard
    case .launcher: Style.Family.command
    case .launchpad: Style.Family.launchpad
    // 转文字接着录制：同一个家族色
    case .screenshot, .record, .transcribe: Style.Family.screenshot
    case .notes: Style.Family.notes
    case .statusScreen: Style.Family.statusScreen
    case .reminders: Style.Family.reminders
    case .dockPreview: Style.Family.dockPreview
    case .finderMenu: Style.Family.finderMenu
    case .keepAwake: Style.Family.keepAwake
    case .bluetoothSnooze: Style.Family.bluetoothSnooze
    // 触控板手势和平滑滚动同是指点设备
    case .smoothScroll, .trackpadGestures: Style.Family.smoothScroll
    case .appShortcuts, .keyRemapping: Style.Family.keyboard
    case .menuBarTidy: Style.Family.menuBarTidy
    case .windowLayout: Style.Family.windowLayout
    case .translate: Style.Family.translate
    case .hotkeys: Style.Family.keyboard
    case .about: Color(nsColor: AccentPalette.brandPink)  // 关于是品牌页，不随强调色变
    }
  }

  /// 页头下面的一句说明：只给光看名字猜不出是什么的那几页（2026-11-27 产品体检 L2），别的页只有标题。
  /// 写 return：可选类型的 switch 表达式里的字面量抽不进目录（PLAN §10「设置改版」抽字的坑）
  var summary: LocalizedStringResource? {
    switch self {
    case .island: return "点刘海叫出什么，刘海两边挂什么"
    case .statusScreen: return "拦住键盘鼠标的全屏告示"
    case .dockPreview: return "停在程序坞图标上看窗口缩略图，⌥Tab 切换窗口"
    case .appShortcuts: return "按住一个键，看当前 App 的全部快捷键"
    case .keyRemapping: return "在选定键盘上把一个键改成另一个键"
    default: return nil
    }
  }

  /// 侧栏搜索按这些词筛页（页里各项设置的叫法）：一页一条、逗号隔开，能本地化——英文给英文界面里的叫法，不逐词直译
  /// （多语言拍板 D7）。中文原文就是 key：搜索时当前语言那组和中文那组都认（searchWords）
  var keywords: LocalizedStringResource {
    switch self {
    case .general:
      "语言,英文,中文,English,Language,外观,浅色,深色,暗黑,主题,跟随系统,强调色,主题色,颜色,开机,登录,自启,权限,辅助功能,屏幕录制,麦克风,剪贴板访问,隐私,菜单栏,状态栏,图标,隐藏,彩色,单色,挤压,弹开,动画,动效,导出,导入,备份,恢复,迁移,换电脑,配置,功能,模块,关闭,停用,启用,不用,同步,iCloud,云盘,多台,几台,另一台,数据,数据目录,访达,文件夹"
    case .plugins:
      // 插件自己的名字和词不放这里：没添加的插件的页对上了，算这一页对上（matching）
      "插件,添加,移除,扩展,更多功能,全部插件,新插件"
    case .island:
      // 不放快捷动作的名字（截图、录屏…）：搜它们要停在那个功能的页，这一页排在前面会先被选中
      "刘海,灵动岛,那一张,快捷动作,排序,最近的提示,通知,正在播放,音乐,封面,切歌,日程,日历,月历,会议,模糊,触感,自动展开,音量,亮度,静音,关闭刘海,关掉刘海"
    case .clipboard:
      "历史,天数,保留,永久,图片,占用,预览,链接,网页,格式,纯文本,识别,文字,OCR,隐私,密钥,银行卡,清空,退出,锁屏,排除,App,收藏,收藏夹,密码,敏感,网站,标题,透镜,单击,双击,点击,粘贴,位置,面板位置,鼠标,跟随鼠标,上次位置"
    case .snippets:
      "片段,模板,常用语,关键词,展开,自动展开,替换,缩写,文本扩展,文字替换,邮箱,签名,占位符,填空,光标,不展开,密码管理器,输入法"
    case .launcher:
      "英文,输入法,书签,浏览历史,历史,浏览器,Safari,Chrome,Edge,Arc,Brave,Firefox,完全磁盘访问,搜索,引擎,快捷链接,关键词,兜底,使用记录,常用,最近,收藏,文件,open,find,Spotlight,位置,面板位置,鼠标,跟随鼠标,上次位置,脚本,脚本命令,命令,别名,写法,AI,新建脚本,导入,快捷指令,Shortcuts"
    case .launchpad:
      "启动台,图标,网格,全屏,应用,App,排法,排列,列,行,翻页,页,搜索,App 文件夹,拖动,抖动,删除,卸载,App Store,捏合,触控板,四指,五指,触发角,导入,系统启动台,Launchpad,快捷键"
    case .screenshot:
      "保存,存储,目录,文件夹,快门,声音,缩略图,识字,换行,二维码,标注,长截图,钉图,按键,速查,工具栏,位置,靠右,居中,录制条,原色,压暗,遮罩,滤镜,取色,颜色,拷贝,复制,文件,PNG,对拷线,远程,元素,识别,悬停,网页,浏览器,指针,鼠标指针,桌面图标,隐藏"
    case .record:
      "录屏,录音,视频,保存,文件夹,系统声音,麦克风,来源,立即开始,控制条,倒数,帧率,光标,按键,速查,清晰度,分辨率,画质,编码,H.264,HEVC,文件大小,体积,压缩,只显示快捷键,GIF,动图"
    case .notes:
      "笔记,备忘,便利贴,快速记,记一条,字号,字体大小,最近删除,归档,备份,导出,导入,屏幕边缘,边缘,药丸,标签,色块,感应范围,一直展开,悬停,预览,全屏,显示器,便签大小,Markdown,粗体,斜体,链接,引用,行距,行高,间距,代码块"
    case .statusScreen:
      "清洁,擦屏幕,请勿触碰,马上回来,告示,防误触,退出,Esc,提示,熄屏,透出,样式,图标,电源,不睡眠,屏幕常亮,自动结束,键盘,鼠标,拦截,预览卡片,直接进入,选择状态,动画,表情,出场"
    case .reminders:
      "提醒,定时,闹钟,倒计时,喝水,休息,护眼,久坐,走走,稍后,推迟,间隔,每天,工作日,每周,每月,一次,刘海岛,边框,全屏,声音,提示音,朗读,催促,错过"
    case .dockPreview:
      "程序坞,Dock,预览,缩略图,窗口,切换,悬停,延迟,多久,⌘Tab,Command Tab,切换器,最小化,桌面,全屏,辅助功能,屏幕录制"
    case .finderMenu:
      "访达,Finder,右键,右键菜单,上下文菜单,拷贝路径,复制路径,路径,终端,Terminal,编辑器,打开方式,用 App 打开,在 App 中打开,改名,扩展,登录项与扩展,新建文件,新建,模板,后缀,Word,Excel,PPT,Markdown,文本,压缩,解压,zip,7z,tar,tar.gz,tgz,跳过,排除,忽略,node_modules"
    case .keepAwake:
      "插件,保持唤醒,唤醒,防息屏,息屏,熄屏,防止睡眠,睡眠,不睡眠,屏幕常亮,常亮,定时,工作日,时段,awake,caffeinate,咖啡因,下载,后台任务"
    case .bluetoothSnooze:
      "蓝牙,Bluetooth,睡眠,休眠,合盖,盖子,唤醒,误唤醒,鼠标,键盘,耳机,外接显示器,包里"
    case .smoothScroll:
      "平滑,平滑滚动,滚动,滚轮,鼠标,顺滑,惯性,反向,方向,自然滚动,滚动方向,速度,距离,停用,游戏,虚拟机,远程桌面,smooth,scroll"
    case .appShortcuts:
      "按住,长按,⌘,Command,菜单,菜单栏,快捷键列表,快捷键提示,当前 App,多久,辅助功能"
    case .keyRemapping:
      "键位映射,改键,键盘,源键,目标键,Globe,Fn,F24"
    case .transcribe:
      "转文字,转写,语音识别,语音转文字,字幕,SRT,VTT,录音,录屏,视频,语言,语言模型,下载,文字稿,transcribe,subtitles"
    case .windowLayout:
      "窗口,分屏,半屏,左半屏,右半屏,四分之一,三分之一,三分之二,最大化,几乎最大化,居中,还原,换屏,上一块屏幕,下一块屏幕,显示器,快捷键,辅助功能,window,snap,tile,maximize"
    case .menuBarTidy:
      "菜单栏,状态栏,图标,收纳,收起,隐藏,隐藏图标,整理,小箭头,刘海,挡住,溢出,始终隐藏,自动收回,新图标,麦克风,摄像头,menu bar,menubar,hide"
    case .trackpadGestures:
      "触控板,手势,多指,三指,四指,五指,轻点,双击,长按,查询,三指拖移,妙控板,角落,左下角,右下角,左上角,右上角,边缘,边缘滑动,滑动,亮度,音量,触感"
    case .translate:
      "语言,第一语言,第二语言,字号,换行,自动复制,复制即译,历史,导出,CSV,Anki,位置,浮窗位置,鼠标,清空,服务,密钥,查词,词典,单词,音标,例句,生词本,收藏,智谱,OpenAI,Anthropic,DeepL,Google,百度,有道,微软,火山,腾讯,AI,模型"
    case .hotkeys:
      // 「钉图」：动作名是「钉住剪贴板内容」，搜「钉图」也要找得到这一页；动作名另外加（searchWords）
      "快捷键,热键,冲突,录制,恢复默认,速查,按键,钉图,停用,屏蔽,App,不响应"
    case .about:
      "版本,更新,日志,发布,欢迎,引导"
    }
  }

  /// 页名两种：当前语言的和中文原文（英文界面里打中文也停得到这一页）
  var titles: [String] { [title, titleResource.chinese] }

  /// 搜索认的全部词：页名、关键词，各取当前语言和中文原文两份（拍板 D7；中文界面里两份一样）。
  /// 快捷键页另加开着的全局动作的名字
  var searchWords: [String] {
    let lists = [String(localized: keywords), keywords.chinese]
    var words =
      titles
      + lists.flatMap { $0.split(separator: ",").map { $0.trimmingCharacters(in: .whitespaces) } }
    if self == .hotkeys {
      let actions = HotKeyAction.allCases.filter(\.isActive)
      words += actions.map(\.title) + actions.map(\.titleResource.chinese)
    }
    return words
  }

  func matches(_ query: String) -> Bool {
    let query = query.trimmingCharacters(in: .whitespaces)
    guard !query.isEmpty else { return true }
    return searchWords.contains { $0.localizedCaseInsensitiveContains(query) }
  }

  /// 搜索时停在哪页：页名对上的优先（「录制」也是通用页的「屏幕录制」、快捷键页的「录制」，「快捷键」也是录制页的
  /// 「只显示快捷键」，按侧栏顺序会先停在别处），页名一字不差的又在前（「快捷键」停在快捷键页，不停在排在前面的
  /// 「App 快捷键」）；否则当前页还在结果里就不动，不在就去第一个，一页都没有也不动。
  /// hidden：侧栏里没有的页（没添加的插件，SettingsRoot 现读）
  static func page(
    for query: String, current: SettingsPage, hidden: Set<SettingsPage> = []
  ) -> SettingsPage {
    let query = query.trimmingCharacters(in: .whitespaces)
    let matches = matching(query, hidden: hidden)
    if !query.isEmpty,
      let named = matches.first(where: {
        $0.titles.contains { $0.compare(query, options: .caseInsensitive) == .orderedSame }
      })
        ?? matches.first(where: {
          $0.titles.contains { $0.localizedCaseInsensitiveContains(query) }
        })
    {
      return named
    }
    return matches.contains(current) ? current : matches.first ?? current
  }

  /// 搜索对上的页（侧栏列它们）：侧栏里没有的页（没添加的插件）不列，但对上了它的词就算「全部插件」对上——那一页里
  /// 有它那一行（插件页改版 A4，原来落到通用页）；添加了的插件搜它的词停在它自己那页
  static func matching(_ query: String, hidden: Set<SettingsPage>) -> [SettingsPage] {
    // 这台用不了的插件（15 上的启动台、台式机上的睡眠关蓝牙）「全部插件」里没有它那一行，不算
    let wantsPlugins = hidden.contains { $0.feature?.isAvailable == true && $0.matches(query) }
    return visible.filter {
      !hidden.contains($0) && ($0.matches(query) || ($0 == .plugins && wantsPlugins))
    }
  }

  /// 侧栏搜索时列的页：页的词对上的，加上搜到的那些行所在的页（全部的、不止「设置项」里列出的 12 条）——选了一行，
  /// 侧栏选中落在它的页上、搜索词不被清掉。打字时停到哪一页照旧只看页的词（page(for:)）
  static func listed(_ query: String, hidden: Set<SettingsPage>) -> [SettingsPage] {
    let pages = matching(query, hidden: hidden)
    let rowPages = Set(SettingsItem.matching(query, hidden: hidden, limit: .max).map(\.page))
    return visible.filter { pages.contains($0) || rowPages.contains($0) }
  }

  /// 换到这一页时留不留着搜索词（侧栏不留一个没选中的残局）：这一页在侧栏的那一行还列着就留。插件的页算「插件」那一行
  /// （2026-11-23 L1，评审 1）：搜「最近删除」停在便签页、侧栏只剩「插件」，点它或 ‹ 回插件页时搜索词不能被清掉
  static func keepsQuery(on page: SettingsPage, matches: [SettingsPage]) -> Bool {
    matches.contains { $0.sidebarPage == page.sidebarPage }
  }

  /// 搜索落到「全部插件」时描出哪一行：对上了的第一个这台用得了、没添加的插件（按侧栏的先后）；搜的是「全部插件」
  /// 自己的词（插件、添加……）时不描——保持唤醒的关键词里也有「插件」
  static func hiddenPlugin(matching query: String, hidden: Set<SettingsPage>) -> Feature? {
    let query = query.trimmingCharacters(in: .whitespaces)
    guard !query.isEmpty, !SettingsPage.plugins.matches(query) else { return nil }
    return allCases.first {
      hidden.contains($0) && $0.feature?.isAvailable == true && $0.matches(query)
    }?.feature
  }
}

/// 设置窗的导航状态：当前页（记住）、页里推进的详情页、欢迎引导开没开、窗口是不是 key
@Observable final class SettingsNavigation {
  var page: SettingsPage {
    didSet {
      // 换页时推进的详情页、开着的「高级…」表单一起收（同步清：open(item) 先换页再设它们，放进 onChange 会晚一拍清掉）
      if page != oldValue {
        path = []
        advanced = nil
        highlighted = nil
        focusedHotKeys = nil
        pane.reset()
      }
      // 侧栏点了还没换过去的那一下作废：别处直接换了页（菜单栏、搜索、‹），以它为准
      cancelPick()
    }
  }
  /// 侧栏选中块此刻画在哪一页：点下去这一帧就换（pick），右栏的页下一帧才跟上；nil = 就是 page
  private(set) var picked: SettingsPage?
  /// 记住上次的页写在哪；单测 / 截图自检传 nil（从通用页开始、换页不写用户的偏好）
  let defaults: UserDefaults?
  @ObservationIgnored weak var pageCache: SettingsPageCache?

  /// 侧栏点了一行（↑↓ 也走这里）：选中块当场换，新的一页等这一帧画出去再建（2026-12-14 用户：「点了没有立即响应」）。
  /// 建一页要 75–330 ms（-O、屏外，2026-12-15 量），原来选中块和新页在同一帧里出来，点下去那段时间什么都不动；
  /// 等着的时候又点了别的，只建最后点的那页
  func pick(_ next: SettingsPage) {
    picked = next
    guard pendingPick == nil else { return }
    pendingPick = Task { [weak self] in
      // ponytail: 等一帧（16 ms）：跑环处理完点击先提交这一帧（选中块）再睡，到点醒来才建页。万一建页抢在提交前面，
      // 也只是退回原来「和新页一起出来」；要严格排在提交之后得挂跑环观察者（C 接口，不在 mac-native §3 的白名单里）
      do { try await Task.sleep(for: .milliseconds(16)) } catch { return }
      guard !Task.isCancelled, let self, let picked else { return }
      pendingPick = nil
      page = picked
    }
  }

  @ObservationIgnored private var pendingPick: Task<Void, Never>?

  /// 一轮连点共用一个等待任务，别让旧任务提前提交下一轮的选中。
  private func cancelPick() {
    pendingPick?.cancel()
    pendingPick = nil
    picked = nil
  }

  /// 记住当前页（下次打开设置窗从这页开始）：关窗、设置窗失去焦点、App 退出时写，不在换页时写——写一次偏好，窗口里
  /// 带 @AppStorage 的视图都要重算一遍，AppDelegate 跟着偏好变化的那一串、同步的记账也跟着跑，全压在点下去的那一帧里
  func remember() {
    guard let defaults, defaults.string(forKey: Prefs.settingsPage) != page.rawValue else { return }
    defaults.set(page.rawValue, forKey: Prefs.settingsPage)
  }
  /// 当前页推进的详情页（翻译服务 / 网页搜索 / 状态屏的状态的 id；TranslateTab、LauncherTab、StatusScreenTab 的
  /// NavigationStack 用它），换页时清空。推进、退回时窗格指着的那一行跟着清（行不在了）
  var path: [String] = [] {
    didSet { if path != oldValue { pane.reset() } }
  }
  /// 右边的演示窗格（SettingsDemoPane.swift）：剪贴板页是单独一个宿主视图，窗格的状态挂在这里跟着导航状态带过去
  let pane: SettingsPane

  /// 命令表直接占用启动器栈的根位置，窗口的「返回」负责退回主表。
  var showsLauncherCommands: Bool { page == .launcher && path == [LauncherCommandsPage.route] }

  /// 推进到提醒详情页的、还没存的那一条（「+」›「新提醒」、启动器一句话认出的重复提醒，产品体检 C4）：第一次改动或点「添加」
  /// 才加进列表
  var freshReminder: Reminder?
  var showsOnboarding = false {
    didSet { if oldValue, !showsOnboarding { onboardingClosed() } }
  }
  /// 欢迎引导关掉了（「开始使用」、Esc、关掉设置窗都算走完）：AppDelegate 这时才记「看过这一版」（第四轮体检 E1）
  @ObservationIgnored var onboardingClosed: () -> Void = {}
  /// 启动器 ⌘K「改别名…」要的那一行（「命令和别名」页只列它、别名框拿焦点，用过就清掉）
  var focusedCommand: String?
  /// 侧栏搜索搜到的没添加的插件、刚移除的插件：「全部插件」滚到它那一行、描一圈强调色，过一会儿清掉
  var focusedPlugin: Feature?
  /// 功能页第一组「快捷键 ›」点过来的那一族（产品体检 B5）：快捷键页滚到它那一节、节标题描一圈强调色，过一会儿清掉
  var focusedHotKeys: Feature?
  /// 开着「高级…」表单的那一页（设置改版 S1；每页自己挂 sheet，AdvancedSheet.swift）
  var advanced: SettingsPage?
  /// 快捷键速查表（启动器里的「快捷键速查表」打开设置窗时盖上；页面里的「查看全部快捷键…」按钮自己管）
  var showsShortcuts = false
  /// 「新建脚本」的小表单（脚本命令第三轮 D2：设置里的按钮、启动器里的「新建脚本」都打开它；挂在窗口根上，同速查表——
  /// 第 3 批评审：挂在启动器页那一节上时，那一节不在屏上就出不来、标记一直留着）
  var showsNewScript = false
  /// 新建好了（文件的位置）：AppDelegate 重读脚本、岛上说一声
  @ObservationIgnored var newScriptCreated: (URL) -> Void = { _ in }
  /// 设置窗是 key（SettingsWindow 的窗口代理写）。开着 sheet（确认框、速查表、引导）或别的面板在前时不是
  var isKey = false
  /// 新功能标记（Shell/WhatsNew.swift）：设置窗里此刻要标的那几个（WhatsNew.Entry.id）——侧栏那一行、收起的组、页里那一节。
  /// 换页时 visit 现算（看着的那页留着，换页才没）；截图自检直接摆
  var fresh: Set<String> = []
  /// 换到一页了（打开设置窗也算）：记下碰过、重算 fresh（AppDelegate 接上；单测、截图自检不接，不写偏好）
  @ObservationIgnored var visit: (SettingsPage) -> Void = { _ in }

  /// 停在某个插件自己的页上（2026-11-23 L1：插件的页是从插件页推进来的，侧栏亮「插件」）：「‹」/ ⌘[ 回插件页
  var isInPlugin: Bool { page != .plugins && page.sidebarPage == .plugins }

  /// 主菜单「返回」能不能用：只在设置窗自己在前、推进了详情页或停在插件的页上时
  var canGoBack: Bool { isKey && (!path.isEmpty || isInPlugin) }

  /// 主菜单「返回」：菜单项的可用状态要到打开菜单时才同步（SwiftUI 在 menuNeedsUpdate 里刷，实测），
  /// 过期的可用状态可能还在，所以这里再判断一次（空路径 removeLast 会崩）。先退推进的详情页，再从插件的页退回插件页
  func goBack() {
    guard canGoBack else { return }
    backOneLevel()
  }

  /// 窗口工具栏自身能收到点击时也能返回（启用窗口的第一次点击不必等 isKey 通知）。
  func backOneLevel() {
    if !path.isEmpty { path.removeLast() } else if isInPlugin { page = .plugins }
  }

  /// 搜索结果、别处直达的那一行（设置改版 S7 S8）：那一页滚到它、描一圈强调色，两秒后清掉
  var highlighted: SettingsItem?
  /// 第几次描：两秒内再选同一项时 highlighted 没变，表单按它再滚一次；清掉的时候只清自己那一次
  private(set) var highlightRound = 0

  /// 打开那一行所在的页、推进它在的子页或打开「高级…」表单，滚过去描一圈；这会儿藏着的行落到露出它的那个开关上
  func open(_ item: SettingsItem) {
    let item = item.landing()
    if page != item.page { page = item.page } else { cancelPick() }
    focusedHotKeys = nil
    switch item.place {
    case .page:
      path = []
      advanced = nil
    case .subpage(let subpage):
      path = [subpage.route]
      advanced = nil
    case .advanced:
      path = []
      advanced = item.page
    }
    highlighted = item
    highlightRound += 1
    let round = highlightRound
    Task {
      try? await Task.sleep(for: .seconds(2.2))
      if highlightRound == round { highlighted = nil }
    }
  }

  init(defaults: UserDefaults? = .standard) {
    self.defaults = defaults
    pane = SettingsPane(defaults: defaults)
    // 记住的是这台系统上没有的页（导入了 26 上的设置）就回通用页；已经移除的插件的页回「全部插件」（同 SettingsWindow.show）
    let saved = defaults?.string(forKey: Prefs.settingsPage).flatMap(SettingsPage.init)
    let hidden = defaults == nil ? [] : SettingsPage.absentPlugins()
    page =
      saved.flatMap {
        SettingsPage.visible.contains($0) ? hidden.contains($0) ? .plugins : $0 : nil
      } ?? .general
  }
}

final class SettingsWindow: NSObject, NSWindowDelegate {
  /// 最小的内容尺寸（各页 SwiftUI 自己算的最小只有 294–490 × 150–160，2026-10-18 量）
  static let minSize = NSSize(width: 700, height: 460)

  /// 只读：单测看窗口的内容和最小尺寸
  let window: NSWindow
  let navigation: SettingsNavigation
  /// 关窗时（AppDelegate 排一次空闲回收：闲下来把关着的设置窗整个放掉）
  var onClose: () -> Void = {}

  /// - Parameters:
  ///   - navigation: 导航状态（AppDelegate 持有，主菜单的「返回」也读它；窗口是懒建的）
  ///   - page: 每页的表单
  ///   - onboarding: 欢迎引导（sheet 里，关掉用 dismiss）
  ///   - frameName: 记住窗口位置和大小用的名字（单测传 nil：不写偏好）
  ///   - island / hotKeys: 整个设置窗都要的（见 SettingsRoot.island）
  init(
    navigation: SettingsNavigation, page: @escaping (SettingsPage) -> AnyView,
    island: Island? = nil, hotKeys: HotKeyCenter? = nil, onboarding: @escaping () -> AnyView,
    frameName: String? = "Settings"
  ) {
    self.navigation = navigation
    // 内容包在普通容器里：宿主视图当窗口的 contentView 会闪退（见 windowContent）
    window = NSWindow(
      contentViewController: .windowContent(
        SettingsRoot(
          navigation: navigation, page: page, island: island, hotKeys: hotKeys,
          onboarding: onboarding)))
    // 标题桥接要等 SwiftUI 那边第一次变化才写进窗口，刚建出来是「未命名」（实测，换一次页才对）：先按当前页填上
    window.title = navigation.page.title
    window.styleMask = [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView]
    window.toolbarStyle = .unified
    window.isReleasedWhenClosed = false
    window.collectionBehavior = [.fullScreenAuxiliary]
    // 第一次打开（没存过大小）放宽到放得下右边的演示窗格；存过大小的照用户的（窄了窗格自己收起）
    window.setContentSize(SettingsPane.firstWindow)
    window.contentMinSize = Self.minSize
    super.init()
    window.delegate = self
    navigation.pane.widen = { [weak self] in self?.widenForPane() }
    navigation.pane.narrow = { [weak self] in self?.narrowAfterPane() }
    defer { fitPane() }
    guard let frameName else { return }
    if !window.setFrameUsingName(frameName) { window.center() }
    window.setFrameAutosaveName(frameName)
  }

  /// 开关打开窗格时放宽前后的窗口框（关掉时收回去用）
  private var widened: (before: NSRect, after: NSRect)?

  /// 演示窗格的开关打开时窗口放不下：放宽到放得下（往左挪着不出屏幕；屏幕本身放不下就不动）
  private func widenForPane() {
    let width = SettingsPane.firstWindow.width
    guard let visible = window.screen?.visibleFrame, window.frame.width < width,
      width <= visible.width
    else { return }
    var frame = window.frame
    frame.size.width = width
    frame.origin.x = min(frame.origin.x, visible.maxX - width)
    widened = (window.frame, frame)
    window.setFrame(frame, display: true, animate: !Style.reduceMotion)
  }

  /// 开关关掉窗格：打开时是它放宽的窗口就收回原来的宽度（2026-12-20 用户：关掉后窗口一直宽着、表单被拉宽）
  private func narrowAfterPane() {
    guard let last = widened else { return }
    widened = nil
    guard let frame = Self.unwidened(window.frame, last) else { return }
    window.setFrame(frame, display: true, animate: !Style.reduceMotion)
  }

  /// 放宽过的窗口收回去的样子：宽度还是放宽后的才收（之后拖过宽度 = 用户自己定的，nil）；放宽时往左挪了多少挪回去，
  /// 之后整扇窗口挪过、拉过高度的照留着
  static func unwidened(_ frame: NSRect, _ widened: (before: NSRect, after: NSRect)) -> NSRect? {
    guard abs(frame.width - widened.after.width) < 1 else { return nil }
    var restored = frame
    restored.origin.x += widened.before.minX - widened.after.minX
    restored.size.width = widened.before.width
    return restored
  }

  /// page：要切到的页；nil 保持上次的页。onboarding：盖上欢迎引导（首次安装、关于页里重看）
  /// path：换到 page 之后推进的详情页（主界面「管理…」直接到「功能」，同全部插件页的推进写法）
  func show(page: SettingsPage? = nil, path: [String] = [], onboarding: Bool = false) {
    // 页面上开着 sheet（快捷键速查表、确认框等）时不换页：换页会把那一页连同 sheet 和没保存的输入一起拆掉
    // 挂着的是「高级…」表单就照样换（它没有要存的输入，换页时跟着收起）
    if let page, window.attachedSheet == nil || navigation.advanced != nil {
      navigation.page = page
      // 同一页上开着的「高级…」表单换页时不收（didSet 只在换了页时清），这里一起收
      navigation.advanced = nil
      if !path.isEmpty { navigation.path = path }
    }
    // 停在已经移除的插件页上（设置窗关着时同步来的移除：带回「全部插件」的那一步只在页面开着时跟，评审 7）：回「全部插件」
    if SettingsPage.absentPlugins().contains(navigation.page) { navigation.page = .plugins }
    // 新功能标记：打开设置窗也算打开了那一页（换了页时 SettingsRoot 的 onChange 也会来一次，重复的不写偏好）
    navigation.visit(navigation.page)
    if onboarding { navigation.showsOnboarding = true }
    NSApp.setActivationPolicy(.regular)
    window.makeKeyAndOrderFront(nil)
    NSApp.activate()
    // macOS 14 起 activate() 是协作式的，前台 App 不让出时可能到不了最前：退回旧 API
    // （M3 验收实测三个入口，结论记进 mac-overlay-panel 技能）
    if !NSApp.isActive { NSApp.activate(ignoringOtherApps: true) }
  }

  func windowDidBecomeKey(_ notification: Notification) {
    navigation.pageCache?.windowVisible = true
    navigation.isKey = true
  }
  func windowDidResignKey(_ notification: Notification) {
    navigation.isKey = false
    navigation.remember()
    // 离开设置窗才可能去系统设置改登录项：回来后通用页再出现时现读一遍
    LaunchAtLogin.isFresh = false
  }

  /// 窗口放不放得下右边的演示窗格：拖窄到放不下时窗格收起（SettingsPane.fits）。在这里量、不在 SwiftUI 的排版里量——
  /// 排版当中改窗格出不出，inspector 只认第一次（2026-12-18 屏外实测：窗格停在反着的样子）
  func windowDidResize(_ notification: Notification) { fitPane() }

  private func fitPane() {
    let fits = window.frame.width >= SettingsPane.minWindowWidth
    if navigation.pane.fits != fits { navigation.pane.fits = fits }
  }

  func windowDidMiniaturize(_ notification: Notification) {
    navigation.pageCache?.windowVisible = false
  }
  func windowDidDeminiaturize(_ notification: Notification) {
    navigation.pageCache?.windowVisible = true
  }

  func windowWillClose(_ notification: Notification) {
    navigation.pageCache?.windowVisible = false
    navigation.remember()
    // 引导开着时关掉设置窗也算关掉了引导（E1）
    if navigation.showsOnboarding { navigation.showsOnboarding = false }
    NSApp.leaveDockIfNoWindows(closing: window)
    onClose()
  }
}

extension NSViewController {
  /// 普通窗口（设置窗、全部便签窗口）的内容：SwiftUI 的宿主控制器包在一个普通容器里，宿主视图不当窗口的 contentView、
  /// 也不按内容定大小（sizingOptions = []，同 OverlayPanel），窗口的大小和最小尺寸只由窗口这边定。
  /// 宿主视图当了 contentView 时，SwiftUI 会按内容改窗口的最小 / 最大尺寸（手写的被它覆盖成每个视图自己算的，小得多）、
  /// 在动画里跟着改窗口大小，和约束更新互相触发，轮数超了 AppKit 抛异常直接闪退（2026-10-18 0.5.0 正式版的一次闪退；
  /// 只设 sizingOptions = [] 不够——它照样在动画里改窗口大小、还把最小尺寸清成 0；屏外复现和回归见 NotesWindowTests）。
  /// 标题和工具栏照常桥接
  static func windowContent(_ rootView: some View) -> NSViewController {
    let hosting = NSHostingController(rootView: rootView)
    hosting.sizingOptions = []
    hosting.sceneBridgingOptions = [.title, .toolbars]
    let container = NSViewController()
    container.view = NSView(frame: NSRect(x: 0, y: 0, width: 800, height: 600))
    container.addChild(hosting)
    hosting.view.frame = container.view.bounds
    hosting.view.autoresizingMask = [.width, .height]
    container.view.addSubview(hosting.view)
    return container
  }
}

extension NSApplication {
  /// macOS 26 上程序坞 / ⌘⇥ 里一直留着图标、从启动到退出都是 .regular（PR #1 作者 sspu-wyl 查出的根因：Tahoe 上
  /// .regular → .accessory 切过一次，之后弹出的不激活面板就接不到键盘——关掉设置窗后捏合打开启动台不能打字、Esc 不响应；
  /// 延后切、换时机都不行，只能不切）。设置 › 通用「在程序坞显示图标」只在 26 上出现、默认开；关掉 = 原来的样子
  /// （普通窗口都关了就收起图标），代价是上面那个问题。别的系统版本没有这个问题，不受这一项影响。纯函数配单测
  static func keepsDockIcon(osMajor: Int, defaults: UserDefaults) -> Bool {
    osMajor == 26 && (defaults.object(forKey: Prefs.dockIconOnTahoe) as? Bool ?? true)
  }

  /// 这台 Mac 现在是不是这样（启动入口在注册默认值之前就要读：没存过按开）
  static var keepsDockIcon: Bool {
    keepsDockIcon(
      osMajor: ProcessInfo.processInfo.operatingSystemVersion.majorVersion, defaults: .standard)
  }

  /// 普通窗口关闭时共用：macOS 26 从启动起保持 .regular 到退出，避免切换策略后浮层丢键盘；
  /// 其他系统等最后一扇普通窗口关闭后切回 .accessory，收起程序坞图标。
  func leaveDockIfNoWindows(closing: NSWindow) {
    // 程序坞图标常驻时（macOS 26 默认）从启动起就是 .regular，运行中不再降策略
    if Self.keepsDockIcon { return }
    if !Self.hasOrdinaryWindow(in: windows, besides: closing) { setActivationPolicy(.accessory) }
  }

  /// 除了正在关的那个，还有没有开着的普通窗口（纯函数）：看得见、能当主窗口的（带标题栏的）；浮层、岛、遮罩、钉图都是
  /// 面板或无边框窗口，当不了主窗口；挂着的表单（sheet）不算
  static func hasOrdinaryWindow(in windows: [NSWindow], besides closing: NSWindow) -> Bool {
    windows.contains { $0 !== closing && $0.isVisible && $0.canBecomeMain && !$0.isSheet }
  }
}

/// 主菜单「显示 › 返回 ⌘[」：设置窗不是 key（开着 sheet、别的面板在前）或没推进详情页时置灰。
/// 工具栏按钮上也挂着 ⌘[：SwiftUI 到打开菜单时才把状态同步到菜单项（实测），只靠菜单的话推进后没打开过菜单
/// 就按不动；两边做的是同一件事（这边经 goBack 再判断一次），谁接住都一样。这里主要是让菜单栏里看得到、点得到
struct SettingsCommands: Commands {
  let navigation: SettingsNavigation

  var body: some Commands {
    CommandGroup(before: .toolbar) {
      Button("返回", action: navigation.goBack)
        .keyboardShortcut("[")
        .disabled(!navigation.canGoBack)
      // 工具栏右边那个演示开关（只在有窗格的页上）
      Toggle(
        "显示演示",
        isOn: Binding(
          get: { navigation.showsPane },
          set: { _ in navigation.togglePane() })
      )
      .disabled(!navigation.isKey || !navigation.coversPane)
    }
  }
}

/// 侧栏 + 页面。搜索时侧栏只留匹配的页，搜的是页名就跳到那页，当前页不在结果里就跳到第一个匹配的
struct SettingsRoot: View {
  @Bindable var navigation: SettingsNavigation
  let page: (SettingsPage) -> AnyView
  let onboarding: () -> AnyView
  /// 刘海岛、热键中心：在这里（分栏视图外面）注入，不在各页上注入——注入在右栏里的只到得了各页 NavigationStack 的根，
  /// 推进去的子页、详情页和从它们弹出的表单里读到的是 nil（macOS 27 实测）：子页的「恢复默认」点了没反应、
  /// 备份与导出导入的提示不出、触控板手势和命令的快捷键录不了
  let island: Island?
  let hotKeys: HotKeyCenter?
  @State private var query: String

  /// query：截图自检摆一个搜索词（侧栏最上面「设置项」那一组）；平时空着
  init(
    navigation: SettingsNavigation, page: @escaping (SettingsPage) -> AnyView, query: String = "",
    island: Island? = nil, hotKeys: HotKeyCenter? = nil, onboarding: @escaping () -> AnyView
  ) {
    _navigation = Bindable(wrappedValue: navigation)
    self.page = page
    self.island = island
    self.hotKeys = hotKeys
    self.onboarding = onboarding
    _query = State(initialValue: query)
  }
  /// 收起了的组（SidebarSection 的 rawValue，换行隔开；旧版本存的中文标题也认；这台电脑自己的）
  @AppStorage(Prefs.settingsCollapsedGroups) private var collapsedGroups = ""
  /// 底下「已关闭」那组展开着没有（默认收起）
  @AppStorage(Prefs.settingsShowsOffFeatures) private var showsOff = false
  /// 关着的功能的页：开关一变（偏好变化的通知）跟着挪组
  @State private var off = Self.offPages()
  /// 没添加的插件的页：侧栏、搜索里都没有（偏好变化时跟着变）
  @State private var absent = SettingsPage.absentPlugins()
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  /// 插件不算（没添加的插件不进「已关闭」，见 absent）
  static func offPages() -> Set<SettingsPage> {
    Set(Feature.listed.filter { !$0.isOn }.map(\.page))
  }

  /// 「已关闭」那组：搜索时、当前页就在里面时一直展开（不然对上的、正看着的那页藏在收起的组里）
  private var offExpanded: Binding<Bool> {
    Binding {
      !query.isEmpty || showsOff || off.contains(navigation.page)
    } set: {
      showsOff = $0
    }
  }

  /// 搜索对上的行（侧栏最上面「设置项」那一组，设置改版 S7）
  private var results: [SettingsItem] { SettingsItem.matching(query, hidden: absent) }

  /// 侧栏列的页：页的词对上的，加上「设置项」里那几行所在的页（选了那一行，侧栏选中落在它的页上、不清搜索词）。
  /// 打字时停到哪一页照旧只看页的词（SettingsPage.page(for:)）
  private var matches: [SettingsPage] { SettingsPage.listed(query, hidden: absent) }

  /// 一组展开没有：搜索时都展开（不然对上的页藏在收起的组里）
  private func expanded(_ section: SettingsPage.SidebarSection) -> Binding<Bool> {
    Binding {
      !query.isEmpty || !collapsed.contains(section)
    } set: { open in
      var sections = collapsed
      if open { sections.remove(section) } else { sections.insert(section) }
      collapsedGroups = sections.map(\.rawValue).sorted().joined(separator: "\n")
    }
  }

  private var collapsed: Set<SettingsPage.SidebarSection> {
    Set(collapsedGroups.split(separator: "\n").compactMap { .init(stored: String($0)) })
  }

  /// 选中块画在当前页在侧栏的那一行上（SidebarRow 自己看，点下去只重画这几行）：插件的页亮「插件」（List 的选中还是那一页、
  /// 不在列表里，点「插件」那一行才会换页回去）。「插件」那一行的「新」汇总了各插件页里的（WhatsNew.marksPlugins）
  private func rows(_ group: [SettingsPage]) -> some View {
    ForEach(group) { page in
      SidebarRow(
        page: page,
        isNew: page == .plugins
          ? WhatsNew.marksPlugins(in: navigation.fresh) : WhatsNew.marks(page, in: navigation.fresh)
      )
      // 系统的「已选中」只给 List 真选中的那一行；停在插件的页上时「插件」那一行自己报
      .accessibilityAddTraits(page == .plugins && navigation.isInPlugin ? .isSelected : [])
      .tag(SidebarItem.page(page))
    }
  }

  /// 功能组的小标题；收起着、里面有新功能时后面一个小圆点（拍板 A4：标记藏在收起的组里等于没标）
  private func header(_ section: SettingsPage.SidebarSection, _ pages: [SettingsPage]) -> some View
  {
    HStack(spacing: 5) {
      Text(plain: section.title)
      if !expanded(section).wrappedValue,
        pages.contains(where: { WhatsNew.marks($0, in: navigation.fresh) })
      {
        NewDot()
      }
    }
  }

  var body: some View {
    NavigationSplitView {
      List(selection: selection) {
        // 搜索时最上面一组「设置项」：对上的那几行，选了就落到那一行（S7）
        if !results.isEmpty {
          Section {
            ForEach(results) { SearchResultRow(item: $0).tag(SidebarItem.item($0)) }
          } header: {
            Text("设置项（\(results.count)）")
          }
        }
        // 分组：功能两组带小标题、点标题收起 / 展开（同访达的侧栏）；通用、插件、快捷键与关于不写标题；关着的功能在最底下
        // 「已关闭」那组（默认收起）
        ForEach(SettingsPage.sidebar(matches, off: off)) { group in
          if group.isOff, let title = group.title {
            Section(isExpanded: offExpanded) {
              rows(group.pages)
            } header: {
              Text(plain: title)
            }
          } else if let section = group.pages.first?.section {
            Section(isExpanded: expanded(section)) {
              rows(group.pages)
            } header: {
              header(section, group.pages)
            }
          } else {
            Section { rows(group.pages) }
          }
        }
      }
      .overlay {
        if matches.isEmpty && results.isEmpty {
          Text("没有匹配的设置").font(.callout).foregroundStyle(.secondary)
        }
      }
      .searchable(text: $query, placement: .sidebar, prompt: "搜索设置")
      .navigationSplitViewColumnWidth(min: 170, ideal: 190, max: 240)
    } detail: {
      // 换页瞬时（2026-12-15 去掉了淡入）。不随页换 id：换了身份工具栏每次重建「‹」，换一页多 25–40 ms（SettingsMotion）
      SettingsDetail(page: navigation.page, content: page).equatable()
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
        .navigationTitle(navigation.page.title)
        // 提醒详情、插件和启动器命令共用这一项。栈里推进的目的页自己声明返回项。
        .toolbar {
          SettingsBackButton(
            action: navigation.isInPlugin || navigation.showsLauncherCommands
              ? { navigation.backOneLevel() } : nil)
        }
        // 右边的演示窗格和工具栏开关（2026-12-18 试点，SettingsDemoPane.swift）：只给改好了的页，窗口窄了自己收起；
        // 栈里推进的子页自己再挂一次（推进以后这一层的工具栏和窗格被换掉）
        .settingsPane()
    }
    .toolbar(removing: .sidebarToggle)
    .environment(navigation)
    .environment(island)
    .environment(hotKeys)
    .onChange(of: query) {
      let page = SettingsPage.page(for: query, current: navigation.page, hidden: absent)
      if page != navigation.page { navigation.page = page }
      // 落到「全部插件」是因为对上了一个没添加的插件：描出那一行（A4）
      if page == .plugins, let plugin = SettingsPage.hiddenPlugin(matching: query, hidden: absent) {
        // 推进着介绍页时先回列表：描边画在列表上
        navigation.path = []
        navigation.focusedPlugin = plugin
      }
    }
    // 从菜单栏等处直接跳到一页，而旧搜索词把它筛掉了：清掉搜索词（侧栏不留一个没选中的残局）；那一页在收起的组里就展开
    .onChange(of: navigation.page) {
      navigation.visit(navigation.page)
      if !SettingsPage.keepsQuery(on: navigation.page, matches: matches) { query = "" }
      if let section = navigation.page.section, collapsed.contains(section) {
        expanded(section).wrappedValue = true
      }
    }
    .onReceive(NotificationCenter.default.publisher(for: UserDefaults.didChangeNotification)) { _ in
      let now = Self.offPages()
      if now != off {
        navigation.pageCache?.dropHidden()
        off = now
        // 开关变了：关着的功能不标（拍板 B5），重算一遍
        navigation.visit(navigation.page)
      }
      let missing = SettingsPage.absentPlugins()
      if missing != absent {
        navigation.pageCache?.dropHidden()
        absent = missing
        // 正看着的插件页被移除了（它自己页底的「移除」、别的 Mac 同步来的）：回到「全部插件」、描出它那一行，能再添加
        if missing.contains(navigation.page) {
          let removed = navigation.page.feature
          navigation.page = .plugins
          navigation.focusedPlugin = removed
        }
      }
    }
    .sheet(isPresented: $navigation.showsOnboarding) {
      onboarding().symbolEffectsRemoved(reduceMotion).appAccent()
    }
    .sheet(isPresented: $navigation.showsShortcuts) {
      ShortcutsButton.sheet().symbolEffectsRemoved(reduceMotion).appAccent()
    }
    .sheet(isPresented: $navigation.showsNewScript) {
      NewScriptSheet { url in
        navigation.showsNewScript = false
        navigation.newScriptCreated(url)
      } cancel: {
        navigation.showsNewScript = false
      }
      .appAccent()
    }
    .symbolEffectsRemoved(reduceMotion)
    .appAccent()
  }

  /// List 的单选要可选值；点空白处（nil）时保持当前页。选了「设置项」里的一行：落到那一行，侧栏选中回到它的页
  /// （结果行只是入口，选中块不停在它上面）。停在插件的页上时这里是那一页、不是任何一行的 tag（L1：这样点「插件」那一行
  /// 才算换了选中、回插件页）。
  /// ponytail: 这时表格里没有选中行，侧栏有焦点时按 ↑↓ 从头 / 尾一行开始走（不是从「插件」旁边）；要从「插件」接着走，
  /// 就得让选中停在「插件」、另外接住点已选中那一行（List 不报重复的选中）
  private var selection: Binding<SidebarItem?> {
    Binding {
      .page(navigation.picked ?? navigation.page)
    } set: {
      switch $0 {
      case .page(let page)?: navigation.pick(page)
      case .item(let item)?: navigation.open(item)
      case nil: break
      }
    }
  }
}

/// 右栏：页头 + 那一页，只看 page。侧栏的选中一变，NavigationSplitView 就把右栏重算一遍（2026-12-15 屏外数过：点一下
/// 侧栏，右栏那页的 body 当场多算一次），原来连带当前这页整页重算、重排，点下去的那一帧多 20–80 ms；页没换就按 == 跳过
/// （各页自己的状态、偏好照旧自己跟着变）
private struct SettingsDetail: View, Equatable {
  let page: SettingsPage
  let content: (SettingsPage) -> AnyView
  /// 比较用（== 不在主线程隔离里，读不了 SettingsPage 本身）
  private let key: String

  init(page: SettingsPage, content: @escaping (SettingsPage) -> AnyView) {
    self.page = page
    self.content = content
    key = page.rawValue
  }

  nonisolated static func == (a: Self, b: Self) -> Bool { a.key == b.key }

  var body: some View {
    VStack(spacing: 0) {
      // 关于是品牌页、没有页头；通用、截图、翻译、启动器、便签、刘海岛、启动台、状态屏、提醒、访达右键、程序坞预览把页头画在
      // 各自的列表页里，打开详情页、子页时一起换掉（N12）
      if ![
        .about, .general, .screenshot, .plugins, .translate, .launcher, .notes, .island,
        .launchpad,
        .statusScreen, .reminders, .finderMenu, .dockPreview,
      ].contains(page) {
        PageHeader(page: page)
      }
      ZStack {
        SettingsCachedPages(page: page, content: content)
        if !SettingsCachedPages.accepts(page) { content(page) }
      }
    }
  }
}

/// 侧栏的一项：一页，或者搜索时「设置项」里的一行
enum SidebarItem: Hashable {
  case page(SettingsPage)
  case item(SettingsItem)
}

/// 「设置项」里的一行：20 pt 页的色块 + 那一行的标题，下面一行小字写它在哪一页
private struct SearchResultRow: View {
  let item: SettingsItem

  var body: some View {
    Label {
      VStack(alignment: .leading, spacing: 1) {
        Text(plain: item.info.title).lineLimit(1).truncationMode(.tail)
        Text(item.location).font(.caption).foregroundStyle(.secondary).lineLimit(1)
      }
    } icon: {
      KindTile(symbol: item.page.symbol, color: item.page.color, size: 20)
    }
    .background(NativeHighlightOff())
    .accessibilityElement(children: .combine)
  }
}

/// 侧栏一行 + 选中高亮（为什么自己画见文件头）：窗口是 key 时 = 强调色填充 + onBrand 字（系统侧栏的样子，
/// 颜色取 Style.brand，增强对比度时它自己换压深的填充）；不是 key 时退成中性 selectedFill + 普通字，像系统那样
/// 在后台不喊人。换页是瞬时的，和系统侧栏一样不滑（不用管减弱动态效果）
private struct SidebarRow: View {
  let page: SettingsPage
  /// 新功能标记：行尾系统的徽标「新」（拍板 C1）
  var isNew = false
  @Environment(\.controlActiveState) private var activeState
  @Environment(SettingsNavigation.self) private var navigation

  /// 点下去的那一页（还没换过去时）或当前页：插件的页亮「插件」
  private var isSelected: Bool { page == (navigation.picked ?? navigation.page).sidebarPage }

  /// 系统侧栏选中块的几何（macOS 15.7 屏外实测，和原生高亮逐像素对过）：左右各内缩 10、整行高、圆角 5
  private static let inset: CGFloat = 10
  private static let radius: CGFloat = 5

  var body: some View {
    let emphasized = isSelected && activeState == .key
    Group {
      // 只在强调色上设字色：显式设了前景（哪怕是 .foreground）会盖掉侧栏自己的字色（后台窗口变灰那套）
      if emphasized { label.foregroundStyle(Style.onBrand) } else { label }
    }
    // 徽标在外面那层字色之外：强调色的选中行上跟着页名换成 onBrand，别处用强调色的字（系统默认是灰的，不显眼；
    // 和主界面的小圆点、页里的「新」同一个颜色，2026-11-06 用户要的）
    .badge(
      isNew
        ? Text(WhatsNew.label).foregroundStyle(emphasized ? Style.onBrand : Style.brandInk)
        : nil
    )
    .background(NativeHighlightOff())
    .listRowBackground(isSelected ? highlight(emphasized: emphasized) : nil)
  }

  @ViewBuilder private var label: some View {
    if let feature = page.feature {
      FeatureSidebarLabel(
        page: page, feature: feature)
    } else {
      Label {
        Text(page.title)
      } icon: {
        if page == .about {
          Image(nsImage: Self.aboutIcon)
        } else {
          KindTile(symbol: page.symbol, color: page.color, size: 20)
        }
      }
    }
  }

  /// 「关于」那一行的图标：平面 App 图标裁掉四周留白的主体（资源里的 ColorIcon20，同菜单栏的彩色图标），和别的色块一样大的
  /// 20 pt。直接把 App 图标缩到 20 的话主体只有 16（1024 的画布四边各留 100），而且 26 起它跟着系统图标风格变色
  private static let aboutIcon = NSImage(named: "ColorIcon20") ?? NSImage()

  private func highlight(emphasized: Bool) -> some View {
    let shape = RoundedRectangle(cornerRadius: Self.radius, style: .continuous)
    return shape.fill(emphasized ? Style.brand : Style.selectedFill)
      .overlay { if !emphasized { shape.contrastSelectionBorder() } }
      .padding(.horizontal, Self.inset)
  }
}

/// 功能页那一行：看着它的开关（@AppStorage，开关一变就跟上）。关着时色块变淡（功能管理拍板 M1：页面照样留在侧栏里、点进去
/// 第一行就是开关，对标 PowerToys / Raycast 的自带功能）；关着的都在最底下「已关闭」那组里（2026-11-05），行尾不再另写
/// 「已关闭」。名字不另设字色：选中时的 onBrand、后台窗口变灰都由外面那层管
private struct FeatureSidebarLabel: View {
  let page: SettingsPage
  @AppStorage private var isOn: Bool

  init(page: SettingsPage, feature: Feature) {
    self.page = page
    _isOn = AppStorage(wrappedValue: feature.defaultOn, feature.prefsKey)
  }

  var body: some View {
    Label {
      Text(page.title).lineLimit(1).truncationMode(.tail)
    } icon: {
      KindTile(symbol: page.symbol, color: page.color, size: 20)
        .opacity(isOn ? 1 : Style.disabledOpacity)
    }
    .accessibilityElement(children: .ignore)
    .accessibilityLabel(isOn ? "\(page.title)" : "\(page.title)，已关闭")
  }
}

/// 关掉外面那个 NSTableView（SwiftUI 的侧栏 List 在 macOS 上就是它）的原生选中高亮。每行挂一个，行建出来时设一次。
/// ponytail: 依赖 List 由 NSTableView 实现（macOS 15 实测是 NSOutlineView 子类）；哪天不是了就找不到，原生高亮
/// 回来垫在自绘那块下面（key 时被不透明的强调色盖住、后台时灰得深一点），那时改成自己画行 + onKeyPress 导航。
/// 全部便签窗口的列表（Notes/NotesWindowView.swift）也用它：那边的选中是中性高亮
struct NativeHighlightOff: NSViewRepresentable {
  func makeNSView(context: Context) -> Probe { Probe() }
  func updateNSView(_ view: Probe, context: Context) { view.apply() }

  final class Probe: NSView {
    override func viewDidMoveToWindow() {
      super.viewDidMoveToWindow()
      apply()
    }

    /// 不接鼠标：点选照旧交给表格
    override func hitTest(_ point: NSPoint) -> NSView? { nil }

    func apply() {
      let table = sequence(first: self as NSView, next: \.superview).firstNonNil {
        $0 as? NSTableView
      }
      table?.selectionHighlightStyle = .none
    }
  }
}

/// 工具栏的「‹ 返回」：有上一级时（插件页、推进的详情页和子页）在左侧 `.navigation` 放能点的「‹」（`⌘[` 同效）；
/// 根页（`action == nil`）不在左侧占位（2026-12-16：左侧藏透明按钮会把标题顶向右约 30 pt，和下面正文左边线错开），
/// 改在右侧 `.primaryAction` 放无界面占位维持工具栏存在——工具栏一出一没，标题栏高度（28/32 ↔ 52）和整页内容都会跳。
/// 要自己放、还得两处都放（macOS 15 实测）：NavigationStack 自带的返回按钮桥接不进 NSHostingController 的窗口工具栏；
/// 外层声明的工具栏项在内层 NavigationStack 推进后整个丢掉
struct SettingsBackButton: ToolbarContent {
  var action: (() -> Void)?

  var body: some ToolbarContent {
    if let action {
      ToolbarItem(placement: .navigation) {
        Button("返回", systemImage: "chevron.backward", action: action)
          .keyboardShortcut("[")
          .help("返回")
      }
    } else if #available(macOS 26, *) {
      // 原生 NSToolbarSpaceItem：无视图、无玻璃底、不接事件，放在右侧维持工具栏高度，不顶开左侧标题
      ToolbarSpacer(.fixed, placement: .primaryAction)
    } else {
      ToolbarItem(placement: .primaryAction) {
        Color.clear
          .frame(width: 1, height: 1)
          .allowsHitTesting(false)
          .accessibilityHidden(true)
      }
    }
  }
}

/// 页头：一句说明（callout secondary）+ 功能页（不是插件的那几个）右边这个功能的总开关，那一句就是功能的说明（2026-12-09
/// 设置焕新 A3：原来是每页第一行的「启用 X」）。**不画标题和色块**（2026-12-16 用户「每个页面的 title 好像都重复了，只保留顶部的」：
/// 标题在工具栏里，色块侧栏那一行已经有）；两样都没有的页不画，表单从第一组开始
struct PageHeader: View {
  let page: SettingsPage
  /// 换掉页头那一句（没有刘海屏时的刘海岛页，产品体检 A4）；nil = page.summary，功能页是功能的说明
  var summary: LocalizedStringResource? = nil

  /// 页头带总开关的功能：插件在插件页添加 / 移除，不在页头开关
  private var master: Feature? { page.feature.flatMap { $0.isPlugin ? nil : $0 } }

  var body: some View {
    let line = summary ?? page.summary ?? master?.blurbResource
    if line != nil || master != nil {
      HStack(spacing: 12) {
        if let line { Text(plain: line).font(.callout).foregroundStyle(.secondary) }
        Spacer(minLength: 0)
        if let master { FeatureSwitch(feature: master) }
      }
      .pageHeaderInsets()
    }
  }
}

extension View {
  /// 页头在页里的位置：左右 20（设置窗边距）、上 14、下 2。列表页的 PageHeader 和三种详情页的 DetailHeader 共用——
  /// 推进详情页时页头的图标和标题原地换，不跳（2026-10-12 视觉对齐前详情页的页头放在分组表单的 Section header 里，
  /// 比列表页的右移 10、下移 6）
  func pageHeaderInsets() -> some View {
    padding(.horizontal, 20).padding(.top, 14).padding(.bottom, 2)
  }
}

/// 「面板大小」一行（2026-11-05 W3）：启动器、剪贴板、翻译浮窗各一行。拖边改过的大小（宽度、最多几行 / 最高多高）
/// 都是这台电脑自己的偏好；「恢复默认大小」把宽度写回默认（面板下次出现时按它摆）、高度上限清掉。没拖过时按钮是灰的
struct PanelSizeRow: View {
  let detail: LocalizedStringResource
  /// 行尾 ⓘ（设置改版 S5）
  let info: LocalizedStringResource?
  let widthKey: String
  let heightKey: String
  let defaultWidth: CGFloat
  /// ⓘ 里的小舞台（「设置的演示」第 2 批 D7：剪贴板、启动器的拖边改大小）；nil = 只有说明
  let demo: AnyView?
  @AppStorage private var width: Double
  @AppStorage private var height: Double

  init(
    detail: LocalizedStringResource, info: LocalizedStringResource? = nil, widthKey: String,
    heightKey: String, defaultWidth: CGFloat, demo: AnyView? = nil
  ) {
    self.detail = detail
    self.info = info
    self.widthKey = widthKey
    self.heightKey = heightKey
    self.defaultWidth = defaultWidth
    self.demo = demo
    _width = AppStorage(wrappedValue: 0, widthKey)
    _height = AppStorage(wrappedValue: 0, heightKey)
  }

  var body: some View {
    LabeledContent {
      HStack(spacing: 8) {
        if let info, let demo {
          InfoButton(info, about: "面板大小") { demo }
        } else if let info {
          InfoButton(info, about: "面板大小")
        }
        Button("恢复默认大小") {
          width = Double(defaultWidth)
          UserDefaults.standard.removeObject(forKey: heightKey)
        }
        .disabled((width == 0 || width == Double(defaultWidth)) && height == 0)
      }
    } label: {
      Text("面板大小")
      Text(plain: detail)
    }
  }
}

/// 行尾、组标题旁的 ⓘ（设置改版 S5；2026-12-16「设置的演示」D7 扩展）：
/// 原理、隐私、具体规则、举例收在这里，点开一块能选字的说明（callout、宽 280）；
/// 「高级…」表单和详情页里的行还可以附一块小舞台（demo），点开上面演一遍、下面一句说明（InfoDemoPopover）。
/// 读屏不点开也听得到全文（hint），不另挂 help
struct InfoButton<Demo: View>: View {
  let text: LocalizedStringResource
  /// 是哪一行 / 哪一组的说明（读屏的名字）
  let about: LocalizedStringResource
  let hasDemo: Bool
  @ViewBuilder let demo: () -> Demo
  @State private var shows = false

  init(
    _ text: LocalizedStringResource, about: LocalizedStringResource,
    @ViewBuilder demo: @escaping () -> Demo
  ) {
    self.text = text
    self.about = about
    self.hasDemo = true
    self.demo = demo
  }

  var body: some View {
    Button {
      shows.toggle()
    } label: {
      Image(systemName: "info.circle")
        .font(.system(size: 13))
        .foregroundStyle(.secondary)
    }
    .buttonStyle(.borderless)
    // 功能、上一级开关关着时说明照样能看（原来副标题、页脚的字淡着也能读）：外层的 .disabled 管不到它
    .environment(\.isEnabled, true)
    .popover(isPresented: $shows, arrowEdge: .bottom) {
      if hasDemo {
        InfoDemoPopover(text: text, demo: demo)
          .appAccent()
      } else {
        Text(plain: text)
          .font(.callout)
          .multilineTextAlignment(.leading)
          .textSelection(.enabled)
          .fixedSize(horizontal: false, vertical: true)
          .frame(width: 280, alignment: .leading)
          .padding(12)
          .appAccent()
      }
    }
    .accessibilityLabel(Text("「\(String(localized: about))」的说明"))
    .accessibilityHint(Text(plain: text))
  }
}

extension InfoButton where Demo == EmptyView {
  init(_ text: LocalizedStringResource, about: LocalizedStringResource) {
    self.text = text
    self.about = about
    self.hasDemo = false
    self.demo = { EmptyView() }
  }
}

/// ⓘ 弹出框里带演示舞台时的内容（D7，「高级…」表单和详情页里的行共用；截图自检也可以直接摆它）
struct InfoDemoPopover<Demo: View>: View {
  static var width: CGFloat { 300 }
  static var stageHeight: CGFloat { 104 }

  let text: LocalizedStringResource
  @ViewBuilder let demo: () -> Demo

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    VStack(alignment: .leading, spacing: 10) {
      demo()
        .frame(maxWidth: .infinity)
        .frame(height: Self.stageHeight)
        .background(Color(nsColor: .controlBackgroundColor))
        .clipShape(shape)
        .overlay(shape.hairlineBorder())
        .accessibilityHidden(true)
      Text(plain: text)
        .font(.callout)
        .multilineTextAlignment(.leading)
        .textSelection(.enabled)
        .fixedSize(horizontal: false, vertical: true)
    }
    .frame(width: Self.width, alignment: .leading)
    .padding(12)
  }
}

/// 带 ⓘ 的一行（设置改版 S5；D7 可附 ⓘ 弹出框里的小舞台演示）：左边标题（可挂「新」）和一句副标题，右边 ⓘ + 控件，间距 8
/// （同系统设置 › 通用 › 共享）。控件的标签藏起来（读屏照旧读它的标题）；开关写 .toggleStyle(.accentSwitch)。不带 ⓘ 的行不用它
struct SettingRow<Control: View, Demo: View>: View {
  let title: LocalizedStringResource
  var subtitle: LocalizedStringResource? = nil
  var info: LocalizedStringResource? = nil
  var isNew = false
  let hasDemo: Bool
  @ViewBuilder let control: Control
  @ViewBuilder let demo: () -> Demo

  init(
    title: LocalizedStringResource, subtitle: LocalizedStringResource? = nil,
    info: LocalizedStringResource, isNew: Bool = false,
    @ViewBuilder control: () -> Control, @ViewBuilder demo: @escaping () -> Demo
  ) {
    self.title = title
    self.subtitle = subtitle
    self.info = info
    self.isNew = isNew
    self.hasDemo = true
    self.control = control()
    self.demo = demo
  }

  var body: some View {
    LabeledContent {
      HStack(spacing: 8) {
        if let info {
          if hasDemo {
            InfoButton(info, about: title, demo: demo)
          } else {
            InfoButton(info, about: title)
          }
        }
        control.labelsHidden()
      }
    } label: {
      HStack(spacing: 6) {
        Text(plain: title)
        if isNew { NewTag() }
      }
      if let subtitle { Text(plain: subtitle) }
    }
  }
}

extension SettingRow where Demo == EmptyView {
  init(
    title: LocalizedStringResource, subtitle: LocalizedStringResource? = nil,
    info: LocalizedStringResource? = nil, isNew: Bool = false,
    @ViewBuilder control: () -> Control
  ) {
    self.title = title
    self.subtitle = subtitle
    self.info = info
    self.isNew = isNew
    self.hasDemo = false
    self.control = control()
    self.demo = { EmptyView() }
  }
}

/// 分组标题 + 右边的 ⓘ（解释一整组的，原来写在页脚里的那段）；「高级…」里的名单还可以附 ⓘ 弹出框的小舞台（D7，第 2 批）
struct InfoHeader<Demo: View>: View {
  let title: LocalizedStringResource
  let info: LocalizedStringResource
  let hasDemo: Bool
  @ViewBuilder let demo: () -> Demo

  init(
    _ title: LocalizedStringResource, info: LocalizedStringResource,
    @ViewBuilder demo: @escaping () -> Demo
  ) {
    self.title = title
    self.info = info
    self.hasDemo = true
    self.demo = demo
  }

  var body: some View {
    HStack(spacing: 6) {
      Text(plain: title)
      if hasDemo {
        InfoButton(info, about: title, demo: demo)
      } else {
        InfoButton(info, about: title)
      }
    }
  }
}

extension InfoHeader where Demo == EmptyView {
  init(_ title: LocalizedStringResource, info: LocalizedStringResource) {
    self.title = title
    self.info = info
    self.hasDemo = false
    self.demo = { EmptyView() }
  }
}

/// 分组页脚：解释整组的说明小字，所有设置页和详情页共用（2026-10-12 视觉对齐前有五种写法，有的靠右、折行后参差）。
/// caption secondary；一律靠左、折行也靠左（分组表单的页脚默认靠右排，折到第二行的字也是：两样都要写）；
/// 左右各缩 10，和分组标题、卡片里的行文字同一条左边线（卡片的内边距是 10）。
/// 设置改版（S5）起只留三种：要授权、会删数据 / 不能撤销、文件不加密；解释一行的写成副标题 + ⓘ，解释一组的放 InfoHeader
struct SectionFootnote: View {
  let text: LocalizedStringResource

  /// 传用户的数据、别处算好的字时写 "\(x)"（TRANSLATION.md 二）
  init(_ text: LocalizedStringResource) { self.text = text }

  var body: some View {
    Text(plain: text)
      .font(.caption)
      .foregroundStyle(.secondary)
      .multilineTextAlignment(.leading)
      .frame(maxWidth: .infinity, alignment: .leading)
      .padding(.horizontal, 10)
  }
}

extension View {
  /// 设置窗自己成为 key 时跑一下（从系统设置授权回来、关掉表单回到页面时刷新授权、登录项这些；第四轮体检 F3）。
  /// 原来听的是全局的 didBecomeKeyNotification：剪贴板面板、启动器、启动台、截图遮罩……任何窗口成为 key 都把每页的
  /// 检查跑一遍（读授权、读系统手势、读浏览器历史）。没有设置窗的地方（截图自检）不跑
  func onSettingsBecameKey(perform action: @escaping () -> Void) -> some View {
    modifier(SettingsBecameKey(action: action))
  }
}

private struct SettingsBecameKey: ViewModifier {
  @Environment(SettingsPageSession.self) private var session: SettingsPageSession?
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?
  let action: () -> Void

  func body(content: Content) -> some View {
    content.onChange(of: navigation?.isKey == true && session?.active != false) { _, isKey in
      if isKey { action() }
    }
  }
}
