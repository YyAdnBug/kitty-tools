// 设置 › 刘海岛（2026-11-12，PR #17 SeyoZhou 提的，收进来时改成本 App 的写法；2026-11-18 设置改版 S3 拆成子页）。
// 外面：点刘海（点刘海打开、停在刘海上自动展开、停多久展开、快捷动作、列出最近的提示、文件暂存），活动五个推进行
// （正在播放、日程与月历、音量与亮度、专注模式、系统提示；子页在 IslandPages.swift，行尾写开着几样 / 关），「高级…」
// （触感反馈、模糊四周、细边）。没有刘海屏的 Mac 上最上面一组是「打开刘海岛」的快捷键（产品体检 A4：点刘海用不了，加了插件
// 得有个入口）。「提示停多久」「全屏时藏起来」「截图录屏时不显示」2026-11-27 挪到 设置 › 通用「提示」（产品体检 D4：不随插件）。
// 停多久展开、整个「高级…」和子页里的几行改过才列（SettingsItem.retired，2026-12-22）。
// 岛上的提示是全 App 的轻提示，没有总开关（mac-native §1）。2026-11-13 起这一页是刘海岛插件的页（点刘海那一张、两边的活动、
// 系统提示归它，拍板 P1b）：没添加时不在侧栏，页底「关于这个插件」（后台、同步、移除）。
// 页头画在自己的 NavigationStack 里，推进子页时一起换掉。
// 「显示在」是两张缩略图。

import SwiftUI

struct IslandTab: View {
  /// 音量、亮度键的那个拦截（AppDelegate 给）：建不起来时「音量与亮度」那一页一行橙字（第五轮体检 U6）
  private let mediaKeys: MediaKeys?
  /// 截图自检摆一种状态（不建真的拦截）；nil = 看 mediaKeys
  private let keyStatus: MediaKeys.Status?
  /// 截图自检直接画「高级…」表单（sheet 画不进屏外截图）
  private let drawsAdvanced: Bool
  /// 截图自检指定有没有刘海；nil = 看这台 Mac 的屏
  private let notch: Bool?
  @AppStorage(Prefs.islandDisplay) private var display = Island.Display.notched
  @AppStorage(Prefs.islandIdleNotch) private var idleNotch = false
  @AppStorage(Prefs.islandShowsActions) private var showsActions = true
  @AppStorage(Prefs.islandShowsHistory) private var showsHistory = false
  @AppStorage(Prefs.islandMenuBarIcons) private var menuBarIcons = true
  @AppStorage(Prefs.islandShelf) private var shelf = true
  @AppStorage(Prefs.islandNotchClicks) private var notchClicks = true
  @AppStorage(Prefs.islandHoverExpands) private var hoverExpands = false
  @AppStorage(Prefs.islandHoverDelay) private var hoverDelay = 0.3
  // 推进行行尾要的几样（改在各自的子页）
  @AppStorage(Prefs.islandNowPlaying) private var nowPlaying = false
  @AppStorage(Prefs.islandNextEvent) private var nextEvent = false
  @AppStorage(Prefs.islandCalendar) private var monthCalendar = false
  @AppStorage(Prefs.islandHourlyChime) private var hourlyChime = false
  @AppStorage(Prefs.islandKeyLevels) private var keyLevels = false
  @AppStorage(Prefs.islandFocus) private var focus = true
  @AppStorage(Prefs.islandNoticePower) private var noticePower = false
  @AppStorage(Prefs.islandNoticeBattery) private var noticeBattery = false
  @AppStorage(Prefs.islandNoticeHeadphones) private var noticeHeadphones = false
  @AppStorage(Prefs.islandNoticeNetwork) private var noticeNetwork = false
  @AppStorage(Prefs.islandNoticeLowPower) private var noticeLowPower = false
  // 「高级…」
  @AppStorage(Prefs.islandHaptics) private var haptics = true
  @AppStorage(Prefs.islandBlur) private var blur = true
  @AppStorage(Prefs.islandOutlined) private var outlined = false
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?
  /// 没有刘海时第一组的快捷键录制框（AppDelegate 挂进环境；截图自检没挂就不画）
  @Environment(HotKeyCenter.self) private var center: HotKeyCenter?
  /// 本 App 回到前台时加一：「音量与亮度」行尾照现在的辅助功能授权重算（从系统设置授权回来）
  @State private var accessChecks = 0

  init(
    mediaKeys: MediaKeys? = nil, keyStatus: MediaKeys.Status? = nil, drawsAdvanced: Bool = false,
    notch: Bool? = nil
  ) {
    self.mediaKeys = mediaKeys
    self.keyStatus = keyStatus
    self.drawsAdvanced = drawsAdvanced
    self.notch = notch
  }

  var body: some View {
    // 截图自检单独画这一页时没有导航状态：给一个自己的栈
    if let navigation {
      NavigationStack(path: Bindable(navigation).path) { page }
    } else {
      NavigationStack { page }
    }
  }

  /// 这台 Mac 上岛有家、点得了刘海（有刘海屏，或者「显示在」选了主显示器；截图自检可以指定）
  private var hasNotch: Bool { notch ?? (Island.findHome(display: display) != nil) }

  /// 没有刘海屏时页头那一句（不说「点刘海」，产品体检 A4）
  static let notchlessSummary: LocalizedStringResource = "用快捷键叫出什么，菜单栏上挂什么"

  private var page: some View {
    VStack(spacing: 0) {
      PageHeader(page: .island, summary: hasNotch ? nil : Self.notchlessSummary)
      form
    }
    .navigationTitle(SettingsPage.island.title)
    .navigationDestination(for: String.self) { route in
      Group {
        switch SettingsSubpage(route: route) {
        case .islandMedia?: IslandMediaPage()
        case .islandCalendar?: IslandCalendarPage()
        case .islandLevels?: IslandLevelsPage(mediaKeys: mediaKeys, keyStatus: keyStatus)
        case .islandFocus?: IslandFocusPage()
        case .islandNotices?: IslandNoticesPage()
        default: EmptyView()
        }
      }
    }
    .advancedSheet(.island, inline: drawsAdvanced) { advanced }
    .onReceive(
      NotificationCenter.default.publisher(for: NSApplication.didBecomeActiveNotification)
    ) { _ in accessChecks += 1 }
  }

  /// 外面：显示在、（没有刘海时）快捷键、点刘海、活动、高级…、关于这个插件
  private var form: some View {
    Form {
      Section {
        // 显示在哪块屏（2026-12-08 拍板 A1）：没有刘海屏的 Mac、合盖只用外接屏时，选主显示器就在菜单栏正中画一个
        // 两张缩略图（「设置的演示」第 5 批）：岛挂在笔记本的刘海上 / 外接显示器的菜单栏正中
        ThumbnailRow(
          title: "显示在", caption: IslandCaption.display(display),
          info:
            "选主显示器时，它没有刘海就在菜单栏正中画一个：平时挂着东西、有提示、指针停上去时才长出来，打开「空闲时也显示」就一直画着。它全屏、菜单栏自动隐藏时，挂着的东西回到菜单栏右边。提示照旧出在指针所在的屏上。",
          options: [Island.Display.notched, .main],
          name: {
            $0 == .main ? String(localized: "主显示器") : String(localized: "有刘海的屏")
          },
          selection: $display
        ) { IslandDisplayThumbnail(main: $0 == .main) }
        .settingsAnchor(.islandDisplay)
        // 画出来的刘海空闲时也画着（2026-12-14 用户：外接屏上空闲时什么都看不见）；只对主显示器有用，别的时候灰着
        SettingRow(
          title: "空闲时也显示",
          subtitle: "菜单栏正中一直留一块黑色刘海",
          info:
            "选了主显示器、它又没有刘海时才有用：像真刘海那样一直画着，指针停上去照常鼓起、能点。关着时空闲不画，挂着东西、有提示、指针停上去才长出来。主显示器全屏、菜单栏自动隐藏时照旧不画。"
        ) {
          Toggle("空闲时也显示", isOn: $idleNotch)
            .toggleStyle(.accentSwitch)
        }
        .disabled(display != .main)
        .settingsAnchor(.islandIdleNotch)
        // 没有家（Mac mini、iMac、合盖只用外接屏，又没选主显示器）：点刘海用不了，打开它就靠这个键（没有默认键）
        if let center, !hasNotch {
          HotKeyRow(target: .global(.island), center: center, label: HotKeyRow.pluginLabel)
        }
      }
      Section {
        SettingRow(
          title: "点刘海打开",
          info: "两指往下滑也行；刘海两边挂着东西时打开它的卡片，没有时是快捷动作。装了别的刘海 App 时可以关掉：提示和挂在刘海两边的录制计时这些照常，快捷键照样能叫出快捷动作。"
        ) {
          Toggle("点刘海打开", isOn: $notchClicks)
            .toggleStyle(.accentSwitch)
        }
        .settingsAnchor(.islandNotchClicks)
        SettingRow(
          title: "停在刘海上自动展开",
          info: "关着时停上去只鼓起一点、点一下才展开；打开后刘海两边挂着东西时，指针停一下就展开成卡片。"
        ) {
          Toggle("停在刘海上自动展开", isOn: $hoverExpands)
            .toggleStyle(.accentSwitch)
        }
        .settingsAnchor(.islandHoverExpands)
        RetiredRows([.islandHoverDelay]) {
          Picker("停多久展开", selection: $hoverDelay) {
            Text("0.3 秒").tag(0.3)
            Text("0.6 秒").tag(0.6)
            Text("1 秒").tag(1.0)
          }
          .disabled(!hoverExpands)
          .settingsAnchor(.islandHoverDelay)
        }
        SettingRow(
          title: "快捷动作",
          info:
            "点刘海、两指往下滑或者按「打开刘海岛」的快捷键（到 设置 › 快捷键 里设）叫出来的那一排，就是主界面最上面的常用，到 通用 › 菜单栏 里挑。刘海两边挂着东西（在放歌、在录制）时，点刘海先展开它，再往下滑一次才是这一排。"
        ) {
          Toggle("快捷动作", isOn: $showsActions)
            .toggleStyle(.accentSwitch)
        }
        .settingsAnchor(.islandActions)
        SettingRow(
          title: "列出最近的提示",
          info: "本次启动以来的，新的在前；不列也不影响提示照常弹出。"
        ) {
          Toggle("列出最近的提示", isOn: $showsHistory)
            .toggleStyle(.accentSwitch)
        }
        .settingsAnchor(.islandShowsHistory)
        // 菜单栏收纳插件添加了才有这一行（那一排就是它收起的图标）
        if Feature.menuBarTidy.isOn {
          Toggle(isOn: $menuBarIcons) {
            Text("列出收起的菜单栏图标")
            Text("点一个打开它的菜单")
          }
          .settingsAnchor(.islandMenuBarIcons)
        }
        // 文件暂存（2026-12-19）：拖着文件靠近刘海长出一格、那一张上一排暂存的文件
        SettingRow(
          title: "文件暂存",
          subtitle: "拖着文件靠近刘海，先放在这里",
          info:
            "拖着文件靠近刘海时岛长出一格，松手就放进去；点刘海那一张上能打开、拖走、共享。只记位置、不拷贝文件：原文件被删或挪走，就从这里消失。拖到别处后从这里拿掉，按住 ⌥ 拖是拷贝、留着。"
        ) {
          Toggle("文件暂存", isOn: $shelf)
            .toggleStyle(.accentSwitch)
        }
        .settingsAnchor(.islandShelf)
      } header: {
        Text("点刘海")
      }
      Section("活动") {
        pushRow(.islandMedia, value: IslandMediaPage.value(on: nowPlaying))
        pushRow(
          .islandCalendar,
          value: IslandCalendarPage.value(
            nextEvent: nextEvent, calendar: monthCalendar, hourly: hourlyChime)
        )
        let _ = accessChecks  // 授权回来重画
        let levels = IslandLevelsPage.value(
          on: keyLevels,
          catches: !keyLevels || IslandLevelsPage.catches(keyStatus ?? mediaKeys?.status))
        pushRow(.islandLevels, value: levels.text, isProblem: levels.isProblem)
        pushRow(.islandFocus, value: IslandMediaPage.value(on: focus))
        pushRow(
          .islandNotices,
          value: IslandNoticesPage.value([
            noticePower, noticeBattery, noticeHeadphones, noticeNetwork, noticeLowPower,
          ])
        )
      }
      // 里面三项都是删掉了的（SettingsItem.retired）：一项都没改过时连按钮也不放。按现在的值看，不用 RetiredRows：
      // 它会一直留着，在表单里全改回默认后再点开就是空的
      if !haptics || !blur || outlined {
        Section {
        } footer: {
          AdvancedButton(page: .island)
        }
      }
      PluginAboutSection(plugin: .island)
    }
    .formStyle(.grouped)
    .settingsScrollTarget()
  }

  /// 一个子页的推进行（新功能标记看子页里的行和子页名，如 0.9.0 的「正在播放」）
  private func pushRow(
    _ subpage: SettingsSubpage, value: LocalizedStringResource, isProblem: Bool = false
  ) -> some View {
    SettingsPushRow(
      subpage: subpage,
      isNew: navigation.map { SettingsItem.subpageIsNew(subpage, fresh: $0.fresh) } ?? false,
      value: value, valueIsProblem: isProblem
    ) {
      navigation?.path = [subpage.route]
    }
  }

  /// 「高级…」表单：触感、模糊、细边
  @ViewBuilder private var advanced: some View {
    Section {
      RetiredRows([.islandHaptics]) {
        SettingRow(
          title: "触感反馈", subtitle: "切歌、展开时触控板轻轻一下",
          info: "两指左右滑切歌、展开刘海两边的卡片、进度条拖到头时，触控板轻轻一下；用的是触控板自己的触感，鼠标上没有。"
        ) {
          Toggle("触感反馈", isOn: $haptics)
            .toggleStyle(.accentSwitch)
        }
        .settingsAnchor(.islandHaptics)
      }
      RetiredRows([.islandBlur]) {
        SettingRow(
          title: "展开时模糊四周",
          info: "系统设置里开着「降低透明度」时不模糊。"
        ) {
          Toggle("展开时模糊四周", isOn: $blur)
            .toggleStyle(.accentSwitch)
        }
        .settingsAnchor(.islandBlur)
      }
      RetiredRows([.islandOutlined]) {
        SettingRow(
          title: "描一圈细边", subtitle: "深色桌面上也看得清轮廓",
          info: "刘海屏上的岛外面描一圈淡淡的细边：全屏的黑底、深色壁纸上也看得清它的轮廓。收着时藏在刘海后面，看不见。"
        ) {
          Toggle("描一圈细边", isOn: $outlined)
            .toggleStyle(.accentSwitch)
        }
        .settingsAnchor(.islandOutlined)
      }
    }
  }

  /// 「音量和亮度」那一节的橙字（纯函数，配单测）：授权有、拦截却接不住时说为什么、怎么办；别的状态（关着、没授权——
  /// 上面另有一行带按钮的、正常）没有
  static func keyWarning(_ status: MediaKeys.Status?) -> String? {
    switch status {
    case .unreadable:
      String(localized: "这一版系统上认不出这几个键，照旧是系统自己的音量、亮度提示。")
    case .failed:
      String(
        localized: "授权显示给了，却接不住这几个键：到 系统设置 › \(Permissions.privacyPane) › 辅助功能 里把它关掉再打开。")
    default: nil
    }
  }

}

/// 缩略图那几行的副标题（「显示在」、子页的「跳动条和进度条的颜色」「日程开始时」），随选项换；别写成三元式：抽字会漏
enum IslandCaption {
  static func display(_ display: Island.Display) -> LocalizedStringResource {
    if display == .main { return "主显示器没有刘海时，在菜单栏正中画一个" }
    return "挂在有刘海的那块屏上"
  }

  static func mediaColor(_ color: Island.MediaColor) -> LocalizedStringResource {
    switch color {
    case .artwork: "封面的颜色：跟着每首歌的封面变"
    case .accent: "跟着强调色"
    case .white: "一律白色"
    }
  }

  static func eventAlert(_ alert: NextEvent.StartAlert) -> LocalizedStringResource {
    switch alert {
    case .normal: "刘海上照常倒数，开始后挂 5 分钟"
    case .glow: "四边亮一圈，刘海上一张卡能加入会议"
    case .full: "每块屏一张全屏卡，能加入会议"
    }
  }
}
