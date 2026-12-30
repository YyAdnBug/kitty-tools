// 设置 › 菜单栏收纳（插件，2026-12-09，PLAN §10「菜单栏收纳」）。页头由 SettingsRoot 画（家族色梅子紫）。
// 2026-12-17 全局优化 A2 A4（用户「我发现我不会操作」，「全部按推荐」）起页上只留常用的：收不起来时最上面一行橙字说为什么
// （不在「应用程序」里、另一个收纳工具在跑）、旧版系统开关留下要核对的（#101）；缺辅助功能时「权限」在最上面；
// 「菜单栏上的图标」——三排布局（MenuBarTidyLayout：一直显示 / 收起 / 始终隐藏，拖到哪排就在哪排，点图标、右键是原来每行「⋯」
//   里的那些）和「始终隐藏」开关；「收起和展开」——点小箭头、几秒收回；「出了问题」——一键还原（2026-12-10 用户：把插件改过的
//   全部撤回，MenuBarTidy.restoreEverything）、打开 系统设置 › 菜单栏（要永久不显示的去那里关，D17）；最后「关于这个插件」。
// 别的一个不删，都在「高级…」表单里：新出现的图标、面板、切 App 收回、刚打开先露、小箭头开关、麦克风、展开方式、搜索、收起方式、
// 配置档、演示模式、图标间距（SettingsIndex 里这些行的 place 是 .advanced，搜到了打开表单落到那一行）。行为在 MenuBarTidy/。
// 照 Ice（2026-12-12 用户「尽量保持和 ice 的操作一样」）：小箭头画在 Kitty 图标左边，Kitty 图标就是界线——按住 ⌘ 在菜单栏上把图标
// 拖到它左边收起、右边常显，和在这一页的布局里拖是一回事；「始终隐藏」默认关；悬停多久能调。
// 15–26（第 2 批，分隔线）：没有按 App 的名单，一个图标一格、按它在哪条线左边分排，拖到别的排由 Kitty 在真菜单栏上替用户按住 ⌘ 拖
// （MenuBarTidy.classify → MenuBarMover）；没有辅助功能授权时读不到、也拖不了，布局上面一行橙字说；被刘海挡住的列在布局下面。
// 「新出现的图标」「麦克风、摄像头」不出（分隔线不藏系统的提示，图标归哪段看位置）。
// 「高级…」里的多选一是缩略图（MenuBarTidyThumbnails），开关的说明在行尾 ⓘ。

import SwiftUI

struct MenuBarTidyTab: View {
  let tidy: MenuBarTidy
  /// 截图自检传固定的；正常是 nil = 现问
  var trusted: Bool?
  /// 截图自检摆 15–26 的样子；nil = 看这台系统
  var legacy: Bool?
  /// 截图自检摆刘海（辅助功能的坐标）；nil = 读这台的屏幕
  var notches: [CGRect]?
  /// 截图自检摆 27 上被系统收进「«」的；nil = MenuBarTidy 读到的
  var overflowed: Set<String>?
  /// 截图自检直接画「高级…」表单（sheet 画不进屏外截图）；advancedHeight：把表单拉高、一张拍全
  var drawsAdvanced = false
  var advancedHeight: CGFloat?

  private var usesDividers: Bool { legacy ?? MenuBarTidy.usesDividers }
  /// 「始终隐藏」那一行的小字（先给一个不可选的值：三目直接写进可选参数只抽得到第一个分支，TRANSLATION.md）
  private var alwaysHiddenSubtitle: LocalizedStringResource {
    usesDividers
      ? "多一排，菜单栏上竖线左边再多一条双线（‖）" : "布局里多一排，⌥ 点小箭头才露出来"
  }
  /// 「点菜单栏空白处展开」那一行的小字（同上：先给一个不可选的值）。跟着「点小箭头」（MenuBarSections.emptyClick）
  private var clickEmptySubtitle: LocalizedStringResource {
    switch MenuBarSections.Click(rawValue: click) ?? .auto {
    case .panel: "同点小箭头：打开面板"
    case .auto: "同点小箭头：有刘海的屏上打开面板，别的屏露出来"
    case .bar: alwaysHidden ? "露着时再点连始终隐藏的一起露，全露着再点收起" : "露着时再点一下收起"
    }
  }
  /// 设置窗重新当 key 时 +1：「权限」组重查、重新读一遍菜单栏
  @State private var accessChecks = 0
  @AppStorage(Prefs.menuBarTidyNewApps) private var newApps = MenuBarSections.NewApps.shown.rawValue
  @AppStorage(Prefs.menuBarTidyRehide) private var rehide = 10
  @AppStorage(Prefs.menuBarTidyCollapseOnSwitch) private var collapseOnSwitch = false
  @AppStorage(Prefs.menuBarTidyStaysOpen) private var staysOpen = false
  @AppStorage(Prefs.menuBarTidyChevron) private var chevron = true
  @AppStorage(Prefs.statusItemVisible) private var kittyVisible = true
  @AppStorage(Prefs.menuBarTidyCaptureExpands) private var captureExpands = true
  @AppStorage(Prefs.menuBarTidyClick) private var click = MenuBarSections.Click.auto.rawValue
  @AppStorage(Prefs.menuBarTidyPanelPlace) private var panelPlace = MenuBarSections.PanelPlace
    .chevron.rawValue
  @AppStorage(Prefs.menuBarTidyGrid) private var grid = false
  @AppStorage(Prefs.menuBarTidyGroups) private var groupsText = ""
  @AppStorage(Prefs.menuBarTidyOrder) private var orderText = ""
  @AppStorage(Prefs.menuBarTidyHover) private var hover = false
  @AppStorage(Prefs.menuBarTidyHoverDelay) private var hoverDelay = 0.4
  @AppStorage(Prefs.menuBarTidyAlwaysHidden) private var alwaysHidden = false
  @AppStorage(Prefs.menuBarTidyClickEmpty) private var clickEmpty = false
  @AppStorage(Prefs.menuBarTidyScroll) private var scroll = false
  @AppStorage(Prefs.menuBarTidySystemRelease) private var systemRelease = true
  @AppStorage(Prefs.menuBarTidyRemembersMenus) private var remembersMenus = true
  @AppStorage(Prefs.menuBarTidyPresentAuto) private var presentAuto = true
  @AppStorage(Prefs.menuBarTidyShowNewApps) private var showNewApps = true
  @AppStorage(Prefs.menuBarTidyEngine) private var engine = "allowList"
  /// 图标间距此刻是哪一档（打开表单时读系统的；"" = 别处改成了别的数）
  @State private var spacing = MenuBarSpacing.current()?.rawValue ?? ""
  /// 确认框列的那几个 App（确认后就重开它们，不再重算：中间新出现的不会没经确认就被退出）
  @State private var toRelaunch: [NSRunningApplication]?
  @State private var confirmsRestore = false
  /// 「新建配置档…」的名字（nil = 没在起）
  @State private var newProfile: String?
  /// 「新建分组…」给哪个 App 起名（nil = 没在起）
  @State private var naming: String?
  @State private var newGroup = ""

  var body: some View {
    form
      .advancedSheet(.menuBarTidy, inline: drawsAdvanced, inlineHeight: advancedHeight) {
        advanced
      }
      .onSettingsBecameKey {
        accessChecks += 1
        if tidy.isRunning { tidy.scan() }
      }
  }

  private var form: some View {
    Form {
      if let block = tidy.block {
        Section {
          HStack {
            Label {
              Text(plain: Self.blockWording(block))
                .fixedSize(horizontal: false, vertical: true)
            } icon: {
              Image(systemName: "exclamationmark.triangle.fill")
            }
            .foregroundStyle(.orange)
            if let title = Self.blockButton(block) {
              Spacer(minLength: 8)
              Button(title) { tidy.useSystemSwitch() }
                .fixedSize()
            }
          }
        }
      }
      if !usesDividers { reviewSection }
      permissions(at: .top)
      layoutSection
      Section {
        SettingRow(
          title: "点小箭头", subtitle: "面板在菜单栏下面，不会被刘海挡住",
          info: "「有刘海时用面板」：小箭头在有刘海的屏上时打开面板，别的屏在菜单栏上露出来。⌥ 点小箭头时，面板只列「始终隐藏」的图标，在菜单栏上则全部展开。"
        ) {
          Picker("点小箭头", selection: $click) {
            Text("有刘海时用面板").tag(MenuBarSections.Click.auto.rawValue)
            Text("打开面板").tag(MenuBarSections.Click.panel.rawValue)
            Text("在菜单栏上露出来").tag(MenuBarSections.Click.bar.rawValue)
          }
        }
        .gated(by: .menuBarTidy)
        .settingsAnchor(.menuBarTidyClick)
        SettingRow(title: "展开后自动收回", subtitle: "指针在菜单栏上、有菜单开着时会等一等") {
          Picker("展开后自动收回", selection: $rehide) {
            ForEach(MenuBarSections.rehideChoices, id: \.self) { seconds in
              Text(Self.rehideTitle(seconds)).tag(seconds)
            }
          }
        }
        .gated(by: .menuBarTidy)
        .settingsAnchor(.menuBarTidyRehide)
      } header: {
        InfoHeader(
          "收起和展开",
          info:
            "点 Kitty 图标左边的小箭头露出收起的图标，再点一下收起；⌥ 点查看始终隐藏的图标，右键小箭头是它的菜单。按住 ⌘ 在菜单栏上拖图标时各段都会露出来。快捷键默认没设，到 设置 › 快捷键 里设。"
        )
      }
      Section {
        LabeledContent {
          HStack(spacing: 8) {
            Button("一键还原…") { confirmsRestore = true }
            Button("打开系统设置") { Self.openSystemSettings() }
          }
        } label: {
          Text("出了问题")
          Text("一键还原：把这个插件改过的全部撤回；要某个图标永远不出现，去 系统设置 › 菜单栏 里关掉它")
        }
        .gated(by: .menuBarTidy)
        .settingsAnchor(.menuBarTidyReset)
        .confirmationDialog(
          "把菜单栏收纳改过的全部还原？", isPresented: $confirmsRestore, titleVisibility: .visible
        ) {
          Button("还原", role: .destructive) {
            tidy.restoreEverything()
            spacing = MenuBarSpacing.current()?.rawValue ?? ""
          }
        } message: {
          Text(MenuBarTidy.restoreExplanation)
        }
      }
      permissions(at: .bottom)
      Section {
      } footer: {
        AdvancedButton(page: .menuBarTidy)
      }
      PluginAboutSection(plugin: .menuBarTidy)
    }
    .formStyle(.grouped)
    .settingsScrollTarget()
    .sheet(
      isPresented: Binding {
        naming != nil
      } set: {
        if !$0 { naming = nil }
      }
    ) {
      VStack(alignment: .leading, spacing: 12) {
        Text("新建分组").font(.headline)
        TextField("分组的名字", text: $newGroup)
          .textFieldStyle(.roundedBorder)
          .frame(width: 260)
          .onSubmit(commitGroup)
        HStack {
          Spacer()
          Button("取消") { naming = nil }
            .keyboardShortcut(.cancelAction)
          Button("新建", action: commitGroup)
            .keyboardShortcut(.defaultAction)
            .disabled(MenuBarSections.groupName(newGroup) == nil)
        }
      }
      .padding(20)
      .appAccent()
    }
  }

  private func commitGroup() {
    guard let bundle = naming, let name = MenuBarSections.groupName(newGroup) else { return }
    setGroup(name, for: bundle)
    naming = nil
  }

  // MARK: - 高级…（第 6 批：图标间距 D14；2026-12-17 A4 起页上不常用的全在这里，一个不删）

  @ViewBuilder private var advanced: some View {
    Section {
      ThumbnailRow(
        title: "新出现的图标", caption: Self.newAppsCaption(newApps, legacy: usesDividers),
        info: usesDividers ? Self.newAppsLegacyInfo : Self.newAppsInfo,
        options: MenuBarSections.NewApps.allCases,
        name: Self.newAppsName,
        selection: Binding {
          MenuBarSections.NewApps(rawValue: newApps) ?? .shown
        } set: {
          newApps = $0.rawValue
        }
      ) { MenuBarNewAppsThumbnail(choice: $0, legacy: usesDividers) }
      .gated(by: .menuBarTidy)
      .settingsAnchor(.menuBarTidyNewApps)
      ThumbnailRow(
        title: "面板布局",
        caption: grid ? "大图标带名字，一行五个" : "小图标排成一条，放不下就换行",
        info: "在图标上按住 ⌥ 点右键可以换分区",
        options: [false, true],
        name: { $0 ? String(localized: "五列网格") : String(localized: "紧凑横条") },
        selection: $grid
      ) { MenuBarGridThumbnail(grid: $0) }
      .gated(by: .menuBarTidy)
      .settingsAnchor(.menuBarTidyGrid)
      ThumbnailRow(
        title: "面板位置",
        caption: Self.panelPlaceCaption(panelPlace, chevron: chevron, kitty: kittyVisible),
        info: "点菜单栏空白处、悬停、往下拉，和快捷键、菜单、启动器打开的面板都照这里；点小箭头打开的总在小箭头下面。",
        options: MenuBarSections.PanelPlace.allCases,
        name: Self.panelPlaceName,
        selection: Binding {
          MenuBarSections.PanelPlace(rawValue: panelPlace) ?? .chevron
        } set: {
          panelPlace = $0.rawValue
        }
      ) { MenuBarPanelPlaceThumbnail(place: $0) }
      .gated(by: .menuBarTidy)
      .settingsAnchor(.menuBarTidyPanelPlace)
      RetiredRows([.menuBarTidyCollapseOnSwitch]) {
        SettingRow(
          title: "切换 App 时收回", info: "切到别的 App 时，露出来的图标马上收回去，不等「展开后自动收回」。"
        ) {
          Toggle("切换 App 时收回", isOn: $collapseOnSwitch).toggleStyle(.accentSwitch)
        }
        .gated(by: .menuBarTidy)
        .settingsAnchor(.menuBarTidyCollapseOnSwitch)
      }
      SettingRow(
        title: "接着外接屏时不收起", info: "接着外接屏时，收起的图标一直露着，拔掉再收回去。自己点小箭头收起的照收，到下次接上为止。"
      ) {
        Toggle("接着外接屏时不收起", isOn: $staysOpen).toggleStyle(.accentSwitch)
      }
      .gated(by: .menuBarTidy)
      .settingsAnchor(.menuBarTidyStaysOpen)
      RetiredRows([.menuBarTidyShowNewApps]) {
        SettingRow(
          title: "刚打开的 App 先露 8 秒", subtitle: "收起的 App 打开时让它的图标露一下，看得见它起来了",
          info: "收起的 App 刚打开时，它的图标在菜单栏上露 8 秒再收回去；一直显示的那些不受影响。"
        ) {
          Toggle("刚打开的 App 先露 8 秒", isOn: $showNewApps).toggleStyle(.accentSwitch)
        }
        .gated(by: .menuBarTidy)
        .settingsAnchor(.menuBarTidyShowNewApps)
      }
      SettingRow(
        title: "在 Kitty 图标左边显示小箭头", subtitle: "关掉后右键 Kitty 图标 › 菜单栏收纳，或用快捷键展开",
        info: "小箭头和 Kitty 图标在同一格里，拖到哪都跟着。菜单栏上的 Kitty 图标藏着时，小箭头单独排在菜单栏上，图标多时可能被挤到刘海后面。"
      ) {
        Toggle("在 Kitty 图标左边显示小箭头", isOn: $chevron).toggleStyle(.accentSwitch)
      }
      .gated(by: .menuBarTidy)
      .settingsAnchor(.menuBarTidyChevron)
      if !usesDividers {
        SettingRow(
          title: "麦克风、摄像头开始用时展开", subtitle: "让系统的提示露出来",
          info:
            "收着时系统会把「谁在用麦克风、摄像头」的提示也一起藏起来。开始用的那一刻全部展开，用着的时候不自动收回；自己点小箭头收起照收，提示也跟着藏起来。屏幕角上的小圆点一直都在。"
        ) {
          Toggle("麦克风、摄像头开始用时展开", isOn: $captureExpands).toggleStyle(.accentSwitch)
        }
        .gated(by: .menuBarTidy)
        .settingsAnchor(.menuBarTidyCaptureExpands)
      }
    } header: {
      Text("收起和展开")
    }
    revealSection
    Section {
      SettingRow(
        title: "记下图标菜单里的项", subtitle: "从面板或启动器打开同一菜单两次，就能搜索其中不变的选项",
        info: "图标的菜单是点开时才有的，所以只认打开过的。只记菜单项的标题，太长的（剪贴板内容这类）不记；只存在这台 Mac 上，不导出、不同步。关掉就全部忘掉。"
      ) {
        Toggle("记下图标菜单里的项", isOn: $remembersMenus).toggleStyle(.accentSwitch)
      }
      .gated(by: .menuBarTidy)
      .settingsAnchor(.menuBarTidyRemembersMenus)
    } header: {
      InfoHeader("搜索", info: "启动器里打 App 的名字或它菜单里的项；面板里按 / 搜。中文按拼音、首字母都认。")
    }
    if !usesDividers {
      engineSection
      profilesSection
    }
    presentSection
    spacingSection
  }

  /// 图标间距（D14）
  private var spacingSection: some View {
    Section {
      // 别处改成了别的数（spacing 是 ""）时四张都不选，小字说一声
      ThumbnailRow(
        title: "图标间距", caption: Self.spacingCaption(spacing),
        info:
          "改的是这台 Mac 的系统设置，所有 App 的菜单栏图标都跟着变，移除这个插件也不会改回来。系统只在 App 建图标的那一刻读它：要各 App 重新打开；系统自己的图标（时钟、控制中心）要重新登录。改回「标准」就回到系统默认。",
        options: MenuBarSpacing.Level.allCases.map(\.rawValue),
        name: {
          MenuBarSpacing.Level(rawValue: $0).map { String(localized: Self.spacingTitle($0)) } ?? ""
        },
        selection: spacingBinding
      ) { MenuBarSpacingThumbnail(level: MenuBarSpacing.Level(rawValue: $0) ?? .standard) }
      .gated(by: .menuBarTidy)
      .settingsAnchor(.menuBarTidySpacing)
      LabeledContent {
        Button("重新打开它们…") {
          toRelaunch = MenuBarSpacing.relaunchable(tidy.apps.map(\.pid))
        }
        .disabled(tidy.isRelaunching || tidy.apps.isEmpty)
      } label: {
        Text("重新打开菜单栏上的 App")
        Text("会退出再打开，有没存的东西的 App 会先问你")
      }
      .gated(by: .menuBarTidy)
      .confirmationDialog(
        "重新打开 \(toRelaunch?.count ?? 0) 个 App？",
        isPresented: Binding {
          toRelaunch?.isEmpty == false
        } set: {
          if !$0 { toRelaunch = nil }
        },
        titleVisibility: .visible
      ) {
        Button("重新打开", role: .destructive) {
          tidy.relaunch(toRelaunch ?? [])
          toRelaunch = nil
        }
      } message: {
        Text(
          verbatim: ListFormatter.localizedString(
            byJoining: (toRelaunch ?? []).map { $0.localizedName ?? "" }))
      }
    } header: {
      Text("图标间距")
    }
  }

  private var spacingBinding: Binding<String> {
    Binding {
      spacing
    } set: { raw in
      guard let level = MenuBarSpacing.Level(rawValue: raw) else { return }
      MenuBarSpacing.set(level)
      spacing = raw
    }
  }

  /// 图标间距那一行名字下面那句（跟着选的档换；改完要各 App 重新打开）
  static func spacingCaption(_ raw: String) -> LocalizedStringResource {
    switch MenuBarSpacing.Level(rawValue: raw) {
    case .standard: "系统默认；改完要各 App 重新打开才变"
    case .compact: "挨得近一点；改完要各 App 重新打开才变"
    case .tighter: "再近一些；改完要各 App 重新打开才变"
    case .tightest: "挨得最近；改完要各 App 重新打开才变"
    case nil: "别处改过的间距"
    }
  }

  static func spacingTitle(_ level: MenuBarSpacing.Level) -> LocalizedStringResource {
    switch level {
    case .standard: "标准"
    case .compact: "紧凑"
    case .tighter: "更紧"
    case .tightest: "最紧"
    }
  }

  /// 收起方式（D2，27）：白名单（默认）/ 拨系统设置的开关
  private var engineSection: some View {
    Section {
      SettingRow(
        title: Self.engineTitle,
        subtitle: engineSubtitle,
        info: MenuBarSystemSwitch.isAvailable ? Self.engineInfo : Self.allowListInfo
      ) {
        if MenuBarSystemSwitch.isAvailable {
          Picker(selection: engineBinding) {
            Text("白名单").tag("allowList")
            Text("系统开关").tag("systemSwitch")
          } label: {
            Text(Self.engineTitle)
          }
        } else {
          Text("白名单")
        }
      }
      .gated(by: .menuBarTidy)
      .settingsAnchor(.menuBarTidyEngine)
    }
  }

  /// 旧版系统开关留下、要用户自己核对的（#101）：要处理的事，放在页上（不收进「高级…」）
  @ViewBuilder private var reviewSection: some View {
    if !tidy.pendingSwitchReview.isEmpty {
      Section {
        VStack(alignment: .leading, spacing: 8) {
          Text("请在「系统设置 › 菜单栏」里核对：\(MenuBarSystemSwitch.names(tidy.pendingSwitchReview))")
            .fixedSize(horizontal: false, vertical: true)
          // 磁盘上那份可能还记着「关」，重启后系统从磁盘读时才生效；点了「已核对」以后 Kitty 不再提醒（#101）
          Text("重启电脑后要是哪个图标不见了，也在那里打开")
            .font(.subheadline).foregroundStyle(.secondary)
            .fixedSize(horizontal: false, vertical: true)
          HStack {
            Button("打开系统设置") { Self.openSystemSettings() }
            Button("已核对") { tidy.confirmSwitchReview() }
          }
        }
      }
    }
  }

  private var engineSubtitle: LocalizedStringResource {
    guard MenuBarSystemSwitch.isAvailable else { return Self.switchUnavailable }
    return engine == "systemSwitch" ? Self.switchSubtitle : Self.allowListSubtitle
  }

  private static let switchUnavailable: LocalizedStringResource = "当前 macOS 版本可能忽略更改，已停用「系统开关」"
  private static let allowListInfo: LocalizedStringResource =
    "白名单只显示没收起的 App。为方便点按时钟、电池和 Wi‑Fi，指针移到系统图标上时会暂时展开。你可以在「展开方式」里关闭这个选项。"
  private static let engineInfo: LocalizedStringResource =
    "白名单：不要任何授权，Kitty 退出、崩了图标都自己回来；但收着时时钟、电池、Wi‑Fi 点了没反应，快捷键也打不开通知中心和控制中心，iPhone 来电可能只响铃、不出接听的提示，正在播放、专注模式、麦克风提示这些系统图标也跟着藏。系统开关：直接拨 系统设置 › 菜单栏「允许在菜单栏中显示」，没有这些副作用，Kitty 不在「应用程序」里也能收；第一次要你选一次系统的那份偏好文件，Kitty 在收着时崩了，那几个 App 要等 Kitty 再打开才回来。只会打开 Kitty 自己关掉的，你在系统设置里关掉的不碰。白名单被系统拒绝时，选过那份文件就自动换成系统开关；系统开关拨了菜单栏却没变时换回白名单。"

  // 分开写成不可选的：三目直接写进可选参数只抽得到第一个分支（TRANSLATION.md）
  private static let newAppsInfo: LocalizedStringResource =
    "第一次添加这个插件时，Kitty 图标左边的 App 收起、右边的常显；以后新出现的照这里放。选「问我」时刘海岛上问一句，没答之前算常显。"
  private static let newAppsLegacyInfo: LocalizedStringResource =
    "系统总把新图标排在最左边，会落进收起。Kitty 等你停下鼠标和键盘，再把它挪到这里选的地方，指针会跟着动一下。一次加好几个图标的 App 分不清哪个是哪个，不挪，要自己拖。"

  /// 「新出现的图标」那一行名字下面那句、缩略图下面的名字
  static func newAppsCaption(_ raw: String, legacy: Bool) -> LocalizedStringResource {
    switch MenuBarSections.NewApps(rawValue: raw) ?? .shown {
    case .shown where legacy: "新出现的图标放在竖线（|）右边，一直显示"
    case .shown: "新出现的图标放在 Kitty 图标右边，一直显示"
    case .hidden: "新出现的图标收进小箭头后面"
    case .ask where legacy: "刘海岛上问一句，没答之前先收着"
    case .ask: "刘海岛上问一句，没答之前算常显"
    }
  }

  static func newAppsName(_ choice: MenuBarSections.NewApps) -> String {
    switch choice {
    case .shown: String(localized: "常显")
    case .hidden: String(localized: hiddenTitle)
    case .ask: String(localized: "问我")
    }
  }

  /// 「面板位置」那一行名字下面那句（chevron、kitty：小箭头、菜单栏上的 Kitty 图标开着；关着时照实说开在哪，
  /// MenuBarSections.panelAnchor / panelSpot）、缩略图下面的名字
  static func panelPlaceCaption(
    _ raw: String, chevron: Bool, kitty: Bool
  ) -> LocalizedStringResource {
    switch MenuBarSections.PanelPlace(rawValue: raw) ?? .chevron {
    case .chevron where !chevron && kitty: "小箭头关着：面板挂在 Kitty 图标下面"
    case .chevron where !chevron: "小箭头关着：从菜单栏打开的在指针旁边，别的在屏幕上方正中"
    case .chevron: "面板挂在小箭头下面"
    case .pointer: "面板开在指针旁边"
    case .top: "面板开在屏幕上方正中"
    }
  }

  static func panelPlaceName(_ place: MenuBarSections.PanelPlace) -> String {
    switch place {
    case .chevron: String(localized: "小箭头下面")
    case .pointer: String(localized: "指针旁边")
    case .top: String(localized: "屏幕上方")
    }
  }

  /// 「收起方式」：别处的同字是别的意思，显式 key 分开；副标题两句各一个（三元式里只抽得出第一个字面量）
  static let engineTitle = LocalizedStringResource(
    "menuBarTidy.engine.title", defaultValue: "收起方式", comment: "菜单栏收纳在 27 上用哪种办法收起图标")
  static let switchSubtitle: LocalizedStringResource = "拨 系统设置 › 菜单栏 里各 App 的开关"
  static let allowListSubtitle: LocalizedStringResource = "让系统只显示没收起的 App"

  private var engineBinding: Binding<String> {
    Binding {
      engine
    } set: { next in
      guard next == "systemSwitch" else {
        engine = next
        return
      }
      tidy.useSystemSwitch()
    }
  }

  /// 配置档（第 5 批，27）：几套「收起哪些」，手动换、快捷键按顺序换、条件满足时自动换过去
  private var profilesSection: some View {
    Section {
      ForEach(tidy.profiles, id: \.name) { entry in
        LabeledContent {
          HStack(spacing: 8) {
            if !entry.name.isEmpty {
              Picker(selection: triggerBinding(entry.name)) {
                Text("只手动换").tag("")
                ForEach(Self.profileTriggers, id: \.code) {
                  Text(Self.conditionTitle($0)).tag($0.code)
                }
              } label: {
                Text(verbatim: entry.name)
              }
              .labelsHidden()
              .fixedSize()
            }
            if entry.name == tidy.profile {
              Text("在用").foregroundStyle(.secondary)
            } else {
              Button("换到这一套") { tidy.switchProfile(to: entry.name) }
            }
            if !entry.name.isEmpty {
              Button {
                tidy.removeProfile(entry.name)
              } label: {
                Image(systemName: "minus.circle").foregroundStyle(Style.danger)
              }
              .buttonStyle(.borderless)
              .help(Text("删掉这一套"))
              .accessibilityLabel(Text("删掉这一套"))
            }
          }
        } label: {
          if entry.name.isEmpty {
            Text("默认")
          } else {
            Text(verbatim: entry.name)
          }
          Text("收起 \(Self.hiddenCount(entry, active: tidy)) 个 App")
        }
      }
      Button("新建配置档…") { newProfile = "" }
    } header: {
      InfoHeader(
        "配置档",
        info:
          "几套不同的「收起哪些」。新建的照现在的名单抄一份；换到哪一套，上面的名单改的就是那一套。快捷键「切换菜单栏配置档」按顺序换；设了条件的，条件满足时自动换过去，不满足了换回默认。"
      )
    }
    .gated(by: .menuBarTidy)
    .settingsAnchor(.menuBarTidyProfiles)
    .sheet(
      isPresented: Binding {
        newProfile != nil
      } set: {
        if !$0 { newProfile = nil }
      }
    ) {
      VStack(alignment: .leading, spacing: 12) {
        Text("新建配置档").font(.headline)
        TextField(
          "配置档的名字",
          text: Binding {
            newProfile ?? ""
          } set: {
            newProfile = $0
          }
        )
        .textFieldStyle(.roundedBorder)
        .frame(width: 260)
        .onSubmit(commitProfile)
        HStack {
          Spacer()
          Button("取消") { newProfile = nil }
            .keyboardShortcut(.cancelAction)
          Button("新建", action: commitProfile)
            .keyboardShortcut(.defaultAction)
            .disabled(!Self.isNewProfileName(newProfile ?? "", in: tidy.profiles))
        }
      }
      .padding(20)
      .appAccent()
    }
  }

  /// 配置档能用的自动切换条件（菜单里的先后）
  static let profileTriggers: [MenuBarSections.Condition] = [
    .externalDisplay, .focus(nil), .meeting, .charging, .offline,
  ]

  static func isNewProfileName(_ name: String, in profiles: [MenuBarSections.Profile]) -> Bool {
    MenuBarSections.groupName(name).map { name in !profiles.contains { $0.name == name } } ?? false
  }

  /// 那一套收起几个 App（在用的那一套看此刻的名单）
  static func hiddenCount(_ entry: MenuBarSections.Profile, active tidy: MenuBarTidy) -> Int {
    let sections = entry.name == tidy.profile ? tidy.sections : entry.sections
    return sections.values.filter { $0 != .shown }.count
  }

  private func commitProfile() {
    guard let name = newProfile, Self.isNewProfileName(name, in: tidy.profiles) else { return }
    tidy.addProfile(name)
    newProfile = nil
  }

  private func triggerBinding(_ name: String) -> Binding<String> {
    Binding {
      tidy.profiles.first { $0.name == name }?.trigger?.code ?? ""
    } set: { code in
      let trigger = MenuBarSections.Condition(code: code)
      guard trigger == .meeting else { return tidy.setTrigger(trigger, for: name) }
      withCalendar { tidy.setTrigger(trigger, for: name) }
    }
  }

  /// 有「日历」授权才做（没问过当场问，给了才做；以前拒绝过的岛上说去哪开）
  private func withCalendar(_ action: @escaping () -> Void) {
    if NextEvent.isAuthorized { return action() }
    guard NextEvent.canAsk else {
      tidy.island?.show(
        "没有日历的授权",
        detail: "在 系统设置 › \(Permissions.privacyPane) › 日历 里打开 Kitty Tools", tone: .warning,
        symbol: "calendar")
      return
    }
    Task {
      if await NextEvent.requestAccess() { action() }
    }
  }

  /// 演示模式（第 5 批 D11）：手动开关、截图录屏投屏时自动开、要藏哪些
  private var presentSection: some View {
    Section {
      SettingRow(
        title: "演示模式", subtitle: "要藏的 App 收起来，连面板、刘海岛、搜索里都不出，点也不出",
        info: "开着时，挑出来要藏的 App 不管在哪一排都收起来，点小箭头也不出。在布局里点一个图标，勾「演示时藏起来」来挑。"
      ) {
        Toggle(
          "演示模式",
          isOn: Binding {
            tidy.isPresenting
          } set: { _ in
            tidy.togglePresenting()
          }
        )
        .toggleStyle(.accentSwitch)
      }
      .gated(by: .menuBarTidy)
      .settingsAnchor(.menuBarTidyPresent)
      SettingRow(
        title: "Kitty 截图、录屏和投屏时自动打开",
        info: "用 Kitty 截图、录屏，或者有屏幕在镜像时，先自动打开演示模式，拍完、停了再关上。"
      ) {
        Toggle("Kitty 截图、录屏和投屏时自动打开", isOn: $presentAuto).toggleStyle(.accentSwitch)
      }
      .gated(by: .menuBarTidy)
      .settingsAnchor(.menuBarTidyPresentAuto)
      LabeledContent("要藏的 App") {
        if tidy.sensitive.isEmpty {
          Text(usesDividers ? "没挑：收起的都不露。点布局里的图标来挑" : "没挑：第三方的全藏。点布局里的图标来挑")
            .foregroundStyle(.secondary)
        } else {
          Text(
            verbatim: ListFormatter.localizedString(
              byJoining: tidy.sensitive.sorted().map(Self.installedName))
          )
          .foregroundStyle(.secondary)
        }
      }
    } header: {
      InfoHeader(
        "演示模式",
        info: usesDividers
          ? "这台系统上只能整段收起：演示模式开着时，要藏的 App 在收起的那段里，那一段就不展开；放在常显那段的照样看得见。投屏指有屏幕在镜像。"
          : "投屏指有屏幕在镜像。截图时先把要藏的 App 藏好再定住屏幕，多等不到半秒。"
      )
    }
  }

  /// 展开方式（第 4 批）：悬停、点空白处、滚动，27 上系统图标那一段（D5）
  private var revealSection: some View {
    Section {
      SettingRow(
        title: "悬停在菜单栏空白处时展开", subtitle: "停一下就露出来，离开就收回",
        info: "指针在菜单栏的空白处停一下，就露出收起的图标，离开菜单栏一秒就收回去。和点小箭头一样：用面板时打开面板，指针离开菜单栏和面板一秒就收。"
      ) {
        Toggle("悬停在菜单栏空白处时展开", isOn: $hover).toggleStyle(.accentSwitch)
      }
      .gated(by: .menuBarTidy)
      .settingsAnchor(.menuBarTidyHover)
      RetiredRows([.menuBarTidyHoverDelay]) {
        // 档位同 MenuBarSections.hoverChoices
        SettingRow(
          title: "悬停多久展开", info: "指针在空白处停这么久才展开；太短的话，从菜单栏上划过去也会展开。"
        ) {
          Picker("悬停多久展开", selection: $hoverDelay) {
            Text("0.2 秒").tag(0.2)
            Text("0.4 秒").tag(0.4)
            Text("0.7 秒").tag(0.7)
            Text("1 秒").tag(1.0)
            Text("1.5 秒").tag(1.5)
          }
          .disabled(!hover)
        }
        .gated(by: .menuBarTidy)
        .settingsAnchor(.menuBarTidyHoverDelay)
      }
      SettingRow(
        title: "点菜单栏空白处展开", subtitle: clickEmptySubtitle,
        info: "在菜单栏的空白处点一下，和点小箭头一样：用面板时打开面板，不然露出收起的图标，露着时再点一下收回去。要点在菜单栏那一条上，下面一点就不算。"
      ) {
        Toggle("点菜单栏空白处展开", isOn: $clickEmpty).toggleStyle(.accentSwitch)
      }
      .gated(by: .menuBarTidy)
      .settingsAnchor(.menuBarTidyClickEmpty)
      SettingRow(
        title: "在菜单栏上滚动", subtitle: "往下拉展开，往上推收起",
        info: "指针在菜单栏上时，往下拉（滚轮或两指）露出收起的图标，往上推收回去。用面板时（同点小箭头）往下拉打开面板。"
      ) {
        Toggle("在菜单栏上滚动", isOn: $scroll).toggleStyle(.accentSwitch)
      }
      .gated(by: .menuBarTidy)
      .settingsAnchor(.menuBarTidyScroll)
      if !usesDividers {
        SettingRow(
          title: "指针移到系统图标上时先放开", subtitle: "暂时展开收起的图标，让时钟、电池、Wi‑Fi 点得动",
          info:
            "收着时系统不理时钟、电池、Wi‑Fi 这些图标的点击。指针移过去时先全部放开（收起的图标会露一下），移开、它们的面板关了再收回。按 🌐 N 打开通知中心这个办法帮不上，收着时还是打不开。"
        ) {
          Toggle("指针移到系统图标上时先放开", isOn: $systemRelease).toggleStyle(.accentSwitch)
        }
        .gated(by: .menuBarTidy)
        .settingsAnchor(.menuBarTidySystemRelease)
      }
    } header: {
      InfoHeader("展开方式", info: "这几样都只是看着指针：点在空白处的那一下照样落到菜单栏上，不拦、也不替你发按键或点击。")
    }
  }

  // MARK: - 菜单栏上的图标（三排布局，2026-12-17 A2）

  /// 第一块：三排布局 +「始终隐藏」开关（打开就多出第三排）。15–26 没有辅助功能授权时读不到图标、也拖不了，先说这个
  private var layoutSection: some View {
    let items = layoutItems
    return Section {
      if usesDividers && tidy.apps.isEmpty && !(trusted ?? Permissions.isAccessibilityTrusted) {
        Text(plain: Permissions.lacking("给 Kitty 辅助功能授权后，才读得到菜单栏上的图标、在这里拖"))
          .foregroundStyle(.orange)
      } else if items.isEmpty {
        Text(tidy.isScanning ? "正在读菜单栏…" : "还没读到菜单栏上的图标")
          .foregroundStyle(.secondary)
      } else {
        Text("把图标拖到另一排，在「收起」里拖能排顺序；点图标有更多选项")
          .font(.subheadline).foregroundStyle(.secondary)
      }
      MenuBarTidyLayout(items: items, always: alwaysHidden, move: move, reorder: reorder) {
        tileMenu($0)
      }
      crowdedRow
      SettingRow(
        title: "始终隐藏", subtitle: alwaysHiddenSubtitle,
        info: "普通面板、刘海岛和启动器搜索会略过这些图标。⌥ 点小箭头查看。关掉后，这些图标归到「收起」。"
      ) {
        Toggle("始终隐藏", isOn: $alwaysHidden).toggleStyle(.accentSwitch)
      }
      .gated(by: .menuBarTidy)
      .settingsAnchor(.menuBarTidyAlwaysHidden)
    } header: {
      // 锚在标题上（挂在整组上，描圈会套在「始终隐藏」那一行外面）
      InfoHeader("菜单栏上的图标", info: usesDividers ? Self.dividerLayoutInfo : Self.listLayoutInfo)
        .settingsAnchor(.menuBarTidyApps)
    }
    .gated(by: .menuBarTidy)
  }

  private static let listLayoutInfo: LocalizedStringResource =
    "把图标拖到哪一排就放在哪一排；按住 ⌘ 在菜单栏上把图标拖到 Kitty 图标左边也是收起、拖到右边是一直显示。点图标或右键能分组、设什么时候也露出来。按 App 收：一个 App 有几个图标就一起收、一起出（系统只认 App），重启、换显示器后照样对得上；半透明的是名单里此刻没在运行的。系统图标里 Wi‑Fi、电池、蓝牙、声音、显示器、控制中心、时钟能收（「收起方式」选系统开关时不能）；别的挪不了，收着时系统会把它们一起藏起来（正在播放、专注模式这些），想一直看得见就改用系统开关。"
  private static let dividerLayoutInfo: LocalizedStringResource =
    "把图标拖到另一排，Kitty 就在菜单栏上替你按住 ⌘ 把它拖过去，指针会跟着动一下。也可以自己按住 ⌘ 在菜单栏上拖：Kitty 图标左边那条竖线（|）左边是收起；打开「始终隐藏」后再往左多一条双线（‖），双线左边是始终隐藏。图标在哪段系统按位置记着，重启后照样。收起后时钟不显示日期了，就在系统设置的时钟选项里把「显示日期」改成「始终」。"

  /// 布局里的格子：27 一个 App 一格（名单里没在运行的半透明接在后面），15–26 一个图标一格（系统菜单用它的符号）
  private var layoutItems: [MenuBarLayoutItem] {
    // 27 用白名单收时 Wi‑Fi、电池这些能单独收的系统图标拆成了各自一格（tidy.listed）
    let listed = tidy.listed
    let all = MenuBarSections.tiles(
      apps: listed.map { ($0.bundleID, $0.count) },
      scanned: usesDividers ? tidy.tileSections : nil,
      pinned: Set(
        listed.flatMap { app in
          MenuBarSections.pinned(app).map { MenuBarSections.iconKey(app.bundleID, $0) }
        }), list: tidy.sections, always: alwaysHidden)
    // 收起 / 始终隐藏照排过的顺序（同面板）；一直显示那排照原来的（顺序只管面板，挪不了真菜单栏）
    let tiles =
      all.filter { $0.section == .shown }
      + MenuBarSections.ordered(
        all.filter { $0.section != .shown }, by: MenuBarSections.decodeOrder(orderText)
      ) { ($0.bundle, $0.index) }
    return tiles.map { tile in
      let app = listed.first { $0.bundleID == tile.bundle }
      // 27 上一个 App 一格，系统图标（fixed）和只有一个图标的系统菜单（VPN 这类）照样用它的符号和名字
      let extra = usesDividers || tile.fixed || app?.count == 1 ? app?.extras[tile.index] : nil
      let base = app.map(Self.displayName) ?? Self.installedName(tile.bundle)
      let numbered = usesDividers && (app?.count ?? 1) > 1
      let switches = MenuBarSystemSwitch.isAvailable && engine == "systemSwitch"
      // 系统开关只收得了系统设置里列着的
      let stuck = !usesDividers && switches && tidy.unswitchable.contains(tile.bundle)
      // 白名单不认「应用程序」外面的 App 的放行（27.0.1 实测）；15–26 的分隔线不管装在哪
      let outside =
        !usesDividers && app?.outsideApplications == true
        && !switches
      var notes: [String] = []
      if outside { notes.append(String(localized: "装在「应用程序」外面，收着时总是被藏")) }
      if stuck { notes.append(String(localized: "系统设置里没有它的开关，收不掉")) }
      if tile.fixed {
        notes.append(
          usesDividers
            ? String(localized: "系统固定的，挪不了")
            : switches
              ? String(localized: "系统图标，一直显示")
              : String(localized: "系统图标，收着时系统会一起藏"))
      } else if !usesDividers, let app, app.count > 1 {
        notes.append(String(localized: "\(app.count) 个图标，一起收"))
      }
      if tile.absent {
        // 27：开着、可它自己关了图标，或系统还没把图标建出来
        notes.append(
          NSRunningApplication.runningApplications(withBundleIdentifier: tile.bundle).isEmpty
            ? String(localized: "没在运行") : String(localized: "开着，现在没有图标"))
      }
      if let summary = summary(tile.bundle) { notes.append(summary) }
      // 输入法画当前输入法自己的图标，换输入法跟着换（同面板）；苹果自带的键盘布局取不到图，画键盘符号
      let input =
        tile.bundle == "com.apple.TextInputMenuAgent"
        ? MenuBarItems.InputSourceIcon.shared.image : nil
      return MenuBarLayoutItem(
        tile: tile, name: extra?.name ?? (numbered ? "\(base) \(tile.index + 1)" : base),
        symbol: extra?.symbol
          ?? (tile.bundle == "com.apple.TextInputMenuAgent" && input == nil ? "keyboard" : nil),
        image: input ?? app.flatMap { NSRunningApplication(processIdentifier: $0.pid)?.icon }
          ?? Self.installedIcon(tile.bundle),
        notes: notes, warns: outside || stuck)
    }
  }

  /// 拖到另一排、菜单里「移到…」、读屏的自定义动作都走这里：27 改名单，15–26 在真菜单栏上替用户 ⌘ 拖（0.11.1 的「移到…」）
  private func move(_ tile: MenuBarSections.Tile, to section: MenuBarSections.Section) {
    tidy.classify(section, bundle: tile.bundle, index: tile.index)
  }

  /// 落在收起 / 始终隐藏那排的第 index 格（或读屏的「往前挪」「往后挪」）：从别的排来的先换排，再排进那一格
  private func reorder(
    _ tile: MenuBarSections.Tile, into section: MenuBarSections.Section, row: [String],
    at index: Int
  ) {
    if tile.section != section { move(tile, to: section) }
    orderText = MenuBarSections.encodeOrder(
      MenuBarSections.reordered(
        row, moving: tile.id, at: index, previous: MenuBarSections.decodeOrder(orderText)))
  }

  /// 菜单栏放不下、看不见的：15–26 挤到刘海后面的，27 被系统收进「«」的
  @ViewBuilder private var crowdedRow: some View {
    let crowded = tidy.apps.filter {
      usesDividers
        ? MenuBarSections.coveredByNotch(
          $0.frames, notches: notches ?? MenuBarItems.notchesInAXSpace())
        : (overflowed ?? tidy.overflowed).contains($0.bundleID)
    }
    if !crowded.isEmpty {
      let names = crowded.map(Self.displayName).formatted(.list(type: .and))
      VStack(alignment: .leading, spacing: 2) {
        Text(usesDividers ? "被刘海挡住的：\(names)" : "放不下、被系统收进「«」的：\(names)")
          .foregroundStyle(.orange)
        Text("把不常用的拖到「收起」，给它们腾出地方")
          .font(.subheadline).foregroundStyle(.secondary)
      }
    }
  }

  /// 点一格、右键一格出的菜单（原来每个 App 一行右边「⋯」里的全部）：移到另一排、面板里的分组、收着时也露出来的条件（第 5 批 D10）、
  /// 演示时藏起来（D11）、用辅助功能打开（#97）
  @ViewBuilder private func tileMenu(_ item: MenuBarLayoutItem) -> some View {
    let bundle = item.tile.bundle
    let system = MenuBarSections.systemNumber(bundle: bundle) != nil
    let groups = MenuBarSections.decodeGroups(groupsText)
    let current = groups[bundle]
    let names = Set(groups.values).sorted { $0.localizedStandardCompare($1) == .orderedAscending }
    Text(verbatim: item.name)
    ForEach(item.notes, id: \.self) { Text(verbatim: $0) }
    // 系统定死的收不了：菜单里只有名字和为什么
    if !item.tile.fixed {
      Divider()
      if !usesDividers && (tidy.listed.first { $0.bundleID == bundle }?.count ?? 1) > 1 {
        Text("应用到这个 App 的所有图标")
      }
      ForEach(MenuBarSections.Section.allCases.filter { $0 != item.tile.section }, id: \.self) {
        section in
        Button {
          move(item.tile, to: section)
        } label: {
          Text(plain: MenuBarSections.moveTitle(section, always: alwaysHidden))
        }
      }
      Divider()
      Menu("放进分组") {
        Toggle(
          isOn: Binding {
            current == nil
          } set: {
            if $0 { setGroup(nil, for: bundle) }
          }
        ) {
          Text("不分组")
        }
        if !names.isEmpty { Divider() }
        ForEach(names, id: \.self) { name in
          Toggle(
            isOn: Binding {
              current == name
            } set: {
              if $0 { setGroup(name, for: bundle) }
            }
          ) {
            Text(verbatim: name)
          }
        }
        Divider()
        Button("新建分组…") {
          newGroup = ""
          naming = bundle
        }
      }
      Menu("收着时也露出来") {
        // 单独收的系统图标（Wi‑Fi、电池……）没有「在前台」这回事，菜单也不能用辅助功能按（同一个进程好几格）
        if !system { conditionToggle(.frontmost, bundle: bundle) }
        Picker("电量低于", selection: batteryBinding(bundle)) {
          Text("不看").tag(0)
          ForEach(MenuBarSections.batteryChoices, id: \.self) { Text("\($0)%").tag($0) }
        }
        ForEach(Self.otherConditions, id: \.code) { conditionToggle($0, bundle: bundle) }
      }
      Toggle(isOn: sensitiveBinding(bundle)) { Text("演示时藏起来") }
      if !system {
        Divider()
        Toggle(
          "用辅助功能打开图标",
          isOn: Binding {
            tidy.activation(for: bundle) == .accessibility
          } set: {
            tidy.useAccessibility($0, for: bundle)
          })
      }
    }
  }

  /// 电量以外、能按 App 设的条件（菜单里的先后）
  static let otherConditions: [MenuBarSections.Condition] = [
    .charging, .offline, .focus(nil), .meeting, .externalDisplay,
  ]

  private func conditionToggle(_ condition: MenuBarSections.Condition, bundle: String) -> some View
  {
    Toggle(
      isOn: Binding {
        tidy.conditions[bundle]?.contains(condition) == true
      } set: { on in
        // 开会要读日历：在这里勾的那一刻问一次授权，给了才勾上（mac-native §2「日历」）
        guard on, condition == .meeting else {
          return tidy.setCondition(condition, on: on, for: bundle)
        }
        withCalendar { tidy.setCondition(condition, on: true, for: bundle) }
      }
    ) {
      Text(Self.conditionTitle(condition))
    }
  }

  private func batteryBinding(_ bundle: String) -> Binding<Int> {
    Binding {
      tidy.conditions[bundle]?.firstNonNil { condition -> Int? in
        if case .batteryBelow(let percent) = condition { percent } else { nil }
      } ?? 0
    } set: {
      tidy.setCondition(.batteryBelow(max($0, 1)), on: $0 > 0, for: bundle)
    }
  }

  private func sensitiveBinding(_ bundle: String) -> Binding<Bool> {
    Binding {
      tidy.sensitive.contains(bundle)
    } set: {
      tidy.setSensitive($0, for: bundle)
    }
  }

  private func setGroup(_ name: String?, for bundle: String) {
    var groups = MenuBarSections.decodeGroups(groupsText)
    groups[bundle] = name.flatMap(MenuBarSections.groupName)
    groupsText = MenuBarSections.encodeGroups(groups)
  }

  /// 一格的小字（悬停提示、菜单第二行）：收着时也露出来的条件、演示时藏、分组
  private func summary(_ bundle: String) -> String? {
    var parts: [String] = []
    if let list = tidy.conditions[bundle], !list.isEmpty {
      let joined = ListFormatter.localizedString(byJoining: list.map(Self.conditionShort))
      parts.append(String(localized: "收着时也露出：\(joined)"))
    }
    if tidy.sensitive.contains(bundle) {
      parts.append(
        String(
          localized: "menuBarTidy.summary.sensitive", defaultValue: "演示时藏起来",
          comment: "设置里一个 App 下面的小字：演示模式时藏起它"))
    }
    if let group = MenuBarSections.decodeGroups(groupsText)[bundle] {
      parts.append(String(localized: "分组：\(group)"))
    }
    return parts.isEmpty ? nil : parts.joined(separator: " · ")
  }

  // MARK: - 字

  /// 条件在菜单里的说法
  static func conditionTitle(_ condition: MenuBarSections.Condition) -> String {
    switch condition {
    case .frontmost: String(localized: "它在前台时")
    case .batteryBelow(let percent): String(localized: "电量低于 \(percent)% 时")
    case .charging: String(localized: "在充电时")
    case .offline: String(localized: "断网时")
    case .focus: String(localized: "专注模式开着时")
    case .meeting: String(localized: "日历里在开会时")
    case .externalDisplay: String(localized: "接着外接显示器时")
    }
  }

  /// 条件在一行小字里的短说法
  static func conditionShort(_ condition: MenuBarSections.Condition) -> String {
    switch condition {
    case .frontmost: String(localized: "在前台")
    case .batteryBelow(let percent): String(localized: "电量低于 \(percent)%")
    case .charging: String(localized: "在充电")
    case .offline: String(localized: "断网")
    case .focus: String(localized: "专注模式")
    case .meeting: String(localized: "开会")
    case .externalDisplay: String(localized: "接外接屏")
    }
  }

  /// 段名「收起」：别处的「收起」是动词（Collapse），这里是一段的名字，显式 key 分开
  static let hiddenTitle = LocalizedStringResource(
    "menuBarTidy.section.hidden", defaultValue: "收起", comment: "菜单栏收纳的一段：点小箭头才露出来的图标")

  static func blockWording(_ block: MenuBarTidy.Block) -> LocalizedStringResource {
    switch block {
    case .unavailable: "这台 Mac 上收不了菜单栏图标"
    case .outsideApplications:
      "把 Kitty Tools 挪进「应用程序」文件夹才能收起：放在别处时系统会把它自己的图标也一起藏掉"
    case .rival: "另一个收纳菜单栏图标的 App 正在运行：两个一起用会互相顶掉，先不收起"
    case .refused where MenuBarSystemSwitch.isAvailable:
      "这一版 macOS 不让用「白名单」收起图标：先都露着，可以改用「系统开关」，第一次要选一个系统文件"
    case .refused: "这一版 macOS 拒绝了收起菜单栏图标的请求：图标先都露着，醒来或重开插件时再试"
    case .unanswered: "系统的菜单栏没有回应：图标先都露着，每分钟会再试一次，也可以改用「系统开关」"
    case .switchFailed:
      "读不了或改不了系统开关，「白名单」也被这一版 macOS 拒绝了：再试一次，要选文件时选中「group.com.apple.controlcenter.plist」"
    case .ignored:
      "这台 Mac 上收不了菜单栏图标：「白名单」被系统拒绝，「系统开关」拨了也没变化。醒来或重开插件时再试"
    }
  }

  /// 收不成时能做的那一下（设置页顶上和刘海岛上同一个，都走 useSystemSwitch）；没有别的办法时 nil
  static func blockButton(_ block: MenuBarTidy.Block) -> LocalizedStringResource? {
    switch block {
    case .refused, .unanswered: MenuBarSystemSwitch.isAvailable ? switchButton : nil
    case .switchFailed: retryButton
    case .unavailable, .outsideApplications, .rival, .ignored: nil
    }
  }

  private static let switchButton: LocalizedStringResource = "改用系统开关"
  private static let retryButton: LocalizedStringResource = "再试一次"

  static func rehideTitle(_ seconds: Int) -> String {
    switch seconds {
    case 0: String(localized: "不自动收回")
    case MenuBarSections.rehideOnClick: String(localized: "点别处时")
    default:
      String(
        localized: "menuBarTidy.seconds", defaultValue: "\(seconds) 秒", comment: "展开后几秒自动收回：10 秒")
    }
  }

  /// 系统的两个旧式图标换成看得懂的名字；别的用 App 自己的名字
  static func displayName(_ app: MenuBarItems.App) -> String {
    switch app.bundleID {
    case "com.apple.TextInputMenuAgent": String(localized: "输入法")
    case "com.apple.systemuiserver": String(localized: "系统菜单（VPN 等）")
    default: app.name
    }
  }

  /// 没在运行的：装着的 App 取它在访达里的名字，找不到就写 bundle id
  static func installedName(_ bundle: String) -> String {
    guard let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundle) else {
      return bundle
    }
    return FileManager.default.displayName(atPath: url.path).replacingOccurrences(
      of: ".app", with: "")
  }

  static func installedIcon(_ bundle: String) -> NSImage? {
    NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundle).map {
      NSWorkspace.shared.icon(forFile: $0.path)
    }
  }

  static func openSystemSettings() {
    if let url = URL(string: "x-apple.systempreferences:com.apple.ControlCenter-Settings.extension")
    {
      NSWorkspace.shared.open(url)
    }
  }

  /// 「权限」组（辅助功能）；没给时画在最上面
  private func permissions(at placement: PluginPermissionPlacement) -> some View {
    PluginPermissionSection(
      plugin: .menuBarTidy, at: placement, checks: accessChecks,
      granted: trusted.map { value in { (_: Permissions.Kind) -> Bool? in value } })
  }
}
