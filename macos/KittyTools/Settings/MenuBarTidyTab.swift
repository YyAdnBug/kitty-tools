// 设置 › 菜单栏收纳（插件，2026-12-09，PLAN §10「菜单栏收纳」）。页头由 SettingsRoot 画（家族色梅子紫）。几组（27 上；15–26 见下）：
// 收不起来时最上面一行橙字说为什么（不在「应用程序」里、另一个收纳工具在跑）；缺辅助功能时「权限」在最上面；
// 「菜单栏上的图标」——在菜单栏上有图标的 App 一行一个，各选常显 / 收起 / 始终隐藏（27 上系统按 App 收，D5），没在运行的
//   名单里那几个折在下面；「收起和展开」——新出现的图标归哪段、几秒收回、切 App 时收回、小箭头、麦克风摄像头；
// 「出了问题」——一键还原（2026-12-10 用户：把插件改过的全部撤回，MenuBarTidy.restoreEverything）、打开 系统设置 › 菜单栏
// （要永久不显示的去那里关，D17）；最后「关于这个插件」。行为在 MenuBarTidy/。
// 照 Ice（2026-12-12 用户「尽量保持和 ice 的操作一样」）：小箭头画在 Kitty 图标左边，Kitty 图标就是界线——27 上按住 ⌘ 把图标拖到
// 它左边收起、右边常显（同名单里改）；「始终隐藏」默认关、在「收起和展开」里打开；悬停多久能调。
// 15–26（第 2 批，分隔线）：没有按 App 的名单——第一组换成「怎么收起」一句（按住 ⌘ 拖到竖线左边）和被刘海挡住的图标；
// 「新出现的图标」「麦克风、摄像头」不出（分隔线不藏系统的提示，图标归哪段看位置）。
// 页头下面钉着一块演示（2026-12-11，MenuBarTidyDemo）：打开先演一遍（收起、点小箭头、开着的展开方式、麦克风），停在名单、
// 「点小箭头」「展开后自动收回」「在菜单栏上显示小箭头」、麦克风和三种展开方式那几行上演那一段，改了演一遍。

import SwiftUI

struct MenuBarTidyTab: View {
  let tidy: MenuBarTidy
  /// 截图自检传固定的；正常是 nil = 现问
  var trusted: Bool?
  /// 截图自检摆 15–26 的样子；nil = 看这台系统
  var legacy: Bool?
  /// 截图自检摆刘海（辅助功能的坐标）；nil = 读这台的屏幕
  var notches: [CGRect]?
  /// 截图自检直接画「高级…」表单（sheet 画不进屏外截图）
  var drawsAdvanced = false

  private var usesDividers: Bool { legacy ?? MenuBarTidy.usesDividers }
  /// 「始终隐藏」那一行的小字（先给一个不可选的值：三目直接写进可选参数只抽得到第一个分支，TRANSLATION.md）
  private var alwaysHiddenSubtitle: LocalizedStringResource {
    usesDividers
      ? "竖线左边再多一条双线（‖），拖过它的 ⌥ 点才露出来" : "每个 App 多一档「始终隐藏」，⌥ 点小箭头才露出来"
  }
  /// 设置窗重新当 key 时 +1：「权限」组重查、重新读一遍菜单栏
  @State private var accessChecks = 0
  @AppStorage(Prefs.menuBarTidyNewApps) private var newApps = MenuBarSections.NewApps.shown.rawValue
  @AppStorage(Prefs.menuBarTidyRehide) private var rehide = 10
  @AppStorage(Prefs.menuBarTidyCollapseOnSwitch) private var collapseOnSwitch = false
  @AppStorage(Prefs.menuBarTidyChevron) private var chevron = true
  @AppStorage(Prefs.menuBarTidyCaptureExpands) private var captureExpands = true
  @AppStorage(Prefs.menuBarTidyClick) private var click = MenuBarSections.Click.auto.rawValue
  @AppStorage(Prefs.menuBarTidyPanelPlace) private var panelPlace = MenuBarSections.PanelPlace
    .chevron.rawValue
  @AppStorage(Prefs.menuBarTidyGrid) private var grid = false
  @AppStorage(Prefs.menuBarTidyGroups) private var groupsText = ""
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
  /// 页头下面那块演示
  @State private var demo = MenuBarTidyDemoFocus()

  var body: some View {
    VStack(spacing: 0) {
      MenuBarTidyDemo(
        notch: notches.map { !$0.isEmpty }, presenting: tidy.isPresenting,
        profileTrigger: tidy.profiles.firstNonNil(\.trigger), apps: demoApps
      )
      .padding(.horizontal, 20)
      .padding(.top, 10)
      .gatedPreview(by: .menuBarTidy)
      form
    }
    .environment(demo)
    .onAppear {
      demo.play(
        MenuBarTidyDemoScene.tour(
          hover: hover, clickEmpty: clickEmpty, scroll: scroll,
          capture: !usesDividers && captureExpands))
    }
    .onChange(of: click) { demo.changed(.chevron) }
    .onChange(of: chevron) { demo.changed(.chevron) }
    .onChange(of: rehide) { demo.changed(.rehide) }
    .onChange(of: hover) { demo.changed(.hover) }
    .onChange(of: clickEmpty) { demo.changed(.clickEmpty) }
    .onChange(of: scroll) { demo.changed(.scroll) }
    .onChange(of: captureExpands) { demo.changed(.capture) }
    .onChange(of: newApps) { demo.changed(.newApp) }
    .onChange(of: alwaysHidden) { demo.changed(.alwaysHidden) }
    .onChange(of: collapseOnSwitch) { demo.changed(.collapseOnSwitch) }
    .onChange(of: showNewApps) { demo.changed(.showNewApps) }
    .onChange(of: systemRelease) { demo.changed(.systemRelease) }
    .onChange(of: remembersMenus) { demo.changed(.remembersMenus) }
    .onChange(of: engine) { demo.changed(.engine) }
    .onChange(of: presentAuto) { demo.changed(.presentAuto) }
    .onChange(of: tidy.isPresenting) { demo.changed(.present) }
    .onChange(of: tidy.profiles) { demo.changed(.profiles) }
    .advancedSheet(.menuBarTidy, inline: drawsAdvanced) { advanced }
    .onSettingsBecameKey {
      accessChecks += 1
      if tidy.isRunning { tidy.scan() }
    }
  }

  private var form: some View {
    Form {
      if let block = tidy.block {
        Section {
          Label {
            Text(plain: Self.blockWording(block))
          } icon: {
            Image(systemName: "exclamationmark.triangle.fill")
          }
          .foregroundStyle(.orange)
        }
      }
      permissions(at: .top)
      appsSection
      if !usesDividers { engineSection }
      Section {
        if !usesDividers {
          ThumbnailRow(
            title: "新出现的图标", caption: Self.newAppsCaption(newApps),
            info: "第一次添加这个插件时，Kitty 图标左边的 App 收起、右边的常显；以后新出现的照这里放。选「问我」时刘海岛上问一句，没答之前算常显。",
            options: MenuBarSections.NewApps.allCases,
            name: Self.newAppsName,
            selection: Binding {
              MenuBarSections.NewApps(rawValue: newApps) ?? .shown
            } set: {
              newApps = $0.rawValue
            }
          ) { MenuBarNewAppsThumbnail(choice: $0) }
          .gated(by: .menuBarTidy)
          .demoHover(MenuBarTidyDemoScene.newApp)
          .settingsAnchor(.menuBarTidyNewApps)
        }
        SettingRow(
          title: "始终隐藏", subtitle: alwaysHiddenSubtitle,
          info: "普通面板、刘海岛和启动器搜索会略过这些图标。⌥ 点小箭头查看。关掉后，这些图标归到「收起」。"
        ) {
          Toggle("始终隐藏", isOn: $alwaysHidden).toggleStyle(.accentSwitch)
        }
        .gated(by: .menuBarTidy)
        .demoHover(MenuBarTidyDemoScene.alwaysHidden)
        .settingsAnchor(.menuBarTidyAlwaysHidden)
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
        .demoHover(MenuBarTidyDemoScene.chevron)
        .settingsAnchor(.menuBarTidyClick)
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
          title: "快捷键打开的面板", caption: Self.panelPlaceCaption(panelPlace),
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
        SettingRow(title: "展开后自动收回", subtitle: "指针在菜单栏上、有菜单开着时会等一等") {
          Picker("展开后自动收回", selection: $rehide) {
            ForEach(MenuBarSections.rehideChoices, id: \.self) { seconds in
              Text(Self.rehideTitle(seconds)).tag(seconds)
            }
          }
        }
        .gated(by: .menuBarTidy)
        .demoHover(MenuBarTidyDemoScene.rehide)
        .settingsAnchor(.menuBarTidyRehide)
        Toggle("切换 App 时收回", isOn: $collapseOnSwitch)
          .gated(by: .menuBarTidy)
          .demoHover(MenuBarTidyDemoScene.collapseOnSwitch)
          .settingsAnchor(.menuBarTidyCollapseOnSwitch)
        Toggle(isOn: $showNewApps) {
          Text("刚打开的 App 先露 8 秒")
          Text("收起的 App 打开时让它的图标露一下，看得见它起来了")
        }
        .gated(by: .menuBarTidy)
        .demoHover(MenuBarTidyDemoScene.showNewApps)
        .settingsAnchor(.menuBarTidyShowNewApps)
        SettingRow(
          title: "在 Kitty 图标左边显示小箭头", subtitle: "关掉后右键 Kitty 图标 › 菜单栏收纳，或用快捷键展开",
          info: "小箭头和 Kitty 图标在同一格里，拖到哪都跟着。菜单栏上的 Kitty 图标藏着时，小箭头单独排在菜单栏上，图标多时可能被挤到刘海后面。"
        ) {
          Toggle("在 Kitty 图标左边显示小箭头", isOn: $chevron).toggleStyle(.accentSwitch)
        }
        .gated(by: .menuBarTidy)
        .demoHover(MenuBarTidyDemoScene.chevron)
        .settingsAnchor(.menuBarTidyChevron)
        if !usesDividers {
          SettingRow(
            title: "麦克风、摄像头开始用时展开", subtitle: "让系统的提示露出来",
            info: "收着时系统会把「谁在用麦克风、摄像头」的提示也一起藏起来。开始用的那一刻全部展开一次，之后照常收回；屏幕角上的小圆点一直都在。"
          ) {
            Toggle("麦克风、摄像头开始用时展开", isOn: $captureExpands).toggleStyle(.accentSwitch)
          }
          .gated(by: .menuBarTidy)
          .demoHover(MenuBarTidyDemoScene.capture)
          .settingsAnchor(.menuBarTidyCaptureExpands)
        }
      } header: {
        InfoHeader(
          "收起和展开",
          info:
            "点 Kitty 图标左边的小箭头露出收起的图标，再点一下收起；⌥ 点查看始终隐藏的图标，右键小箭头是它的菜单。按住 ⌘ 在菜单栏上拖图标时各段都会露出来。快捷键默认没设，到 设置 › 快捷键 里设。"
        )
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
        .demoHover(MenuBarTidyDemoScene.remembersMenus)
        .settingsAnchor(.menuBarTidyRemembersMenus)
      } header: {
        InfoHeader("搜索", info: "启动器里打 App 的名字或它菜单里的项；面板里按 / 搜。中文按拼音、首字母都认。")
      }
      if !usesDividers { profilesSection }
      presentSection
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
        .demoHover(MenuBarTidyDemoScene.reset)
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

  // MARK: - 菜单栏上的图标

  // MARK: - 高级…（第 6 批：图标间距 D14、名单跟着同步 D15）

  @ViewBuilder private var advanced: some View {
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
      .demoHover(MenuBarTidyDemoScene.engine)
      .settingsAnchor(.menuBarTidyEngine)
      if !tidy.pendingSwitchReview.isEmpty {
        VStack(alignment: .leading, spacing: 8) {
          Text("请在「系统设置 › 菜单栏」里核对：\(MenuBarSystemSwitch.names(tidy.pendingSwitchReview))")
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
    "白名单：不要任何授权，Kitty 退出、崩了图标都自己回来；但收着时时钟、电池、Wi‑Fi 点了没反应，正在播放、专注模式、麦克风提示这些系统图标也跟着藏。系统开关：直接拨 系统设置 › 菜单栏「允许在菜单栏中显示」，没有这些副作用，Kitty 不在「应用程序」里也能收；要你选一次系统的那份偏好文件，Kitty 在收着时崩了，那几个 App 要等 Kitty 再打开才回来。只会打开 Kitty 自己关掉的，你在系统设置里关掉的不碰。"

  /// 「新出现的图标」那一行名字下面那句、缩略图下面的名字
  static func newAppsCaption(_ raw: String) -> LocalizedStringResource {
    switch MenuBarSections.NewApps(rawValue: raw) ?? .shown {
    case .shown: "新出现的图标放在 Kitty 图标右边，一直显示"
    case .hidden: "新出现的图标收进小箭头后面"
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

  /// 「快捷键打开的面板」那一行名字下面那句、缩略图下面的名字
  static func panelPlaceCaption(_ raw: String) -> LocalizedStringResource {
    switch MenuBarSections.PanelPlace(rawValue: raw) ?? .chevron {
    case .chevron: "快捷键、菜单和启动器打开的面板在小箭头下面"
    case .pointer: "快捷键、菜单和启动器打开的面板在指针旁边"
    case .top: "快捷键、菜单和启动器打开的面板在屏幕上方正中"
    }
  }

  static func panelPlaceName(_ place: MenuBarSections.PanelPlace) -> String {
    switch place {
    case .chevron: String(localized: "小箭头下面")
    case .pointer: String(localized: "指针旁边")
    case .top: String(localized: "屏幕上方")
    }
  }

  /// 页头演示里名单那几行演的：每个 App 在哪段、第一条「收着时也露出来」、演示时藏不藏、用不用辅助功能打开。
  /// ponytail: 在「⋯」里改了一个 App 的这几样不另外叫「演一遍」——停在那一行上时细节一变舞台自己从头演，不停着时不演；
  /// 「放进分组」只影响面板里的分组，舞台不画。要的话照 onChange(of: tidy.conditions) 比出是哪个 App 再 changed(.app(…))
  private var demoApps: [String: MenuBarTidyDemoApp] {
    let bundles = Set(tidy.apps.map(\.bundleID)).union(tidy.sections.keys)
    return Dictionary(
      uniqueKeysWithValues: bundles.map { bundle in
        (
          bundle,
          MenuBarTidyDemoApp(
            section: MenuBarSections.section(of: bundle, in: tidy.sections),
            condition: tidy.conditions[bundle]?.first, sensitive: tidy.sensitive.contains(bundle),
            accessibility: tidy.activation(for: bundle) == .accessibility)
        )
      })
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
        .demoHover(MenuBarTidyDemoScene.profiles)
      }
      Button("新建配置档…") { newProfile = "" }
        .demoHover(MenuBarTidyDemoScene.profiles)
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
        "没有日历的授权", detail: "在 系统设置 › 隐私与安全性 › 日历 里打开 Kitty Tools", tone: .warning,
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
      Toggle(
        isOn: Binding {
          tidy.isPresenting
        } set: { _ in
          tidy.togglePresenting()
        }
      ) {
        Text("演示模式")
        Text("要藏的 App 收起来，连面板、刘海岛、搜索里都不出，点也不出")
      }
      .gated(by: .menuBarTidy)
      .demoHover(MenuBarTidyDemoScene.present)
      .settingsAnchor(.menuBarTidyPresent)
      Toggle("Kitty 截图、录屏和投屏时自动打开", isOn: $presentAuto)
        .gated(by: .menuBarTidy)
        .demoHover(MenuBarTidyDemoScene.presentAuto)
        .settingsAnchor(.menuBarTidyPresentAuto)
      LabeledContent("要藏的 App") {
        if tidy.sensitive.isEmpty {
          Text("还没挑：在上面每个 App 的 ⋯ 里勾「演示时藏起来」").foregroundStyle(.secondary)
        } else {
          Text(
            verbatim: ListFormatter.localizedString(
              byJoining: tidy.sensitive.sorted().map(Self.installedName))
          )
          .foregroundStyle(.secondary)
        }
      }
      .demoHover(MenuBarTidyDemoScene.present)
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
      Toggle(isOn: $hover) {
        Text("悬停在菜单栏空白处时展开")
        Text("停一下就露出来，离开后照常收回")
      }
      .gated(by: .menuBarTidy)
      .demoHover(MenuBarTidyDemoScene.hover)
      .settingsAnchor(.menuBarTidyHover)
      // 档位同 MenuBarSections.hoverChoices
      Picker("悬停多久展开", selection: $hoverDelay) {
        Text("0.2 秒").tag(0.2)
        Text("0.4 秒").tag(0.4)
        Text("0.7 秒").tag(0.7)
        Text("1 秒").tag(1.0)
        Text("1.5 秒").tag(1.5)
      }
      .disabled(!hover)
      .gated(by: .menuBarTidy)
      .demoHover(MenuBarTidyDemoScene.hover)
      .settingsAnchor(.menuBarTidyHoverDelay)
      Toggle(isOn: $clickEmpty) {
        Text("点菜单栏空白处展开")
        Text(alwaysHidden ? "露着时再点连始终隐藏的一起露，全露着再点收起" : "露着时再点一下收起")
      }
      .gated(by: .menuBarTidy)
      .demoHover(MenuBarTidyDemoScene.clickEmpty)
      .settingsAnchor(.menuBarTidyClickEmpty)
      Toggle(isOn: $scroll) {
        Text("在菜单栏上滚动")
        Text("往下拉展开，往上推收起")
      }
      .gated(by: .menuBarTidy)
      .demoHover(MenuBarTidyDemoScene.scroll)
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
        .demoHover(MenuBarTidyDemoScene.systemRelease)
        .settingsAnchor(.menuBarTidySystemRelease)
      }
    } header: {
      InfoHeader("展开方式", info: "这几样都只是看着指针：点在空白处的那一下照样落到菜单栏上，不拦、也不替你发按键或点击。")
    }
  }

  private var appsSection: some View {
    Section {
      if usesDividers {
        dividerRows
      } else {
        appRows
      }
    } header: {
      if usesDividers {
        InfoHeader(
          "怎么收起",
          info:
            "Kitty 图标左边画着小箭头，再往左一条竖线（|）。收着时竖线撑开，把它左边的图标推出屏幕；点小箭头露出来。打开「始终隐藏」后竖线左边再多一条双线（‖），双线左边的 ⌥ 点才露出来。图标在哪段系统按位置记着，重启后照样。"
        )
      } else {
        InfoHeader(
          "菜单栏上的图标",
          info:
            "按住 ⌘ 把图标拖到 Kitty 图标左边就收起，拖到右边一直显示；也能在下面每个 App 一行里选。按 App 收：一个 App 有几个图标就一起收、一起出（系统只认 App），名单按 App 记，重启、换显示器后照样对得上。Wi‑Fi、电池、控制中心、时钟这些系统图标一直在；收着时系统还会连带藏起正在播放、专注模式的图标。"
        )
      }
    }
    .gated(by: .menuBarTidy)
    .settingsAnchor(.menuBarTidyApps)
  }

  /// 15–26：一句怎么拖，加上被刘海挡住的
  @ViewBuilder private var dividerRows: some View {
    VStack(alignment: .leading, spacing: 2) {
      Text("按住 ⌘ 把要收起的图标拖到 Kitty 图标左边那条竖线（|）的左边")
      Text(alwaysHidden ? "再往左拖过双线（‖）就是始终隐藏；拖回竖线右边就一直显示" : "拖回竖线右边就一直显示")
        .font(.subheadline).foregroundStyle(.secondary)
    }
    .demoHover(MenuBarTidyDemoScene.collapse)
    let covered = tidy.apps.filter {
      MenuBarSections.coveredByNotch($0.frames, notches: notches ?? MenuBarItems.notchesInAXSpace())
    }
    ForEach(tidy.apps) { app in
      LabeledContent {
        appMenu(bundle: app.bundleID)
      } label: {
        appLabel(
          name: Self.displayName(app), count: app.count, outside: false,
          icon: NSRunningApplication(processIdentifier: app.pid)?.icon, bundle: app.bundleID)
      }
      .demoHover(MenuBarTidyDemoScene.app(app.bundleID))
    }
    if !covered.isEmpty {
      VStack(alignment: .leading, spacing: 2) {
        Text("被刘海挡住的：\(covered.map(Self.displayName).formatted(.list(type: .and)))")
          .foregroundStyle(.orange)
        Text("把不常用的拖到竖线左边收起来，给它们腾出地方")
          .font(.subheadline).foregroundStyle(.secondary)
      }
    }
  }

  /// 27：在菜单栏上有图标的 App 一行一个
  @ViewBuilder private var appRows: some View {
    VStack(alignment: .leading, spacing: 2) {
      Text("按住 ⌘ 把图标拖到 Kitty 图标左边就收起")
      Text("拖到右边一直显示；拖的时候收起的图标都会露出来")
        .font(.subheadline).foregroundStyle(.secondary)
    }
    .demoHover(MenuBarTidyDemoScene.collapse)
    if tidy.apps.isEmpty {
      Text(tidy.isScanning ? "正在读菜单栏…" : "还没读到菜单栏上的图标")
        .foregroundStyle(.secondary)
    }
    ForEach(tidy.apps) { app in
      appRow(
        bundle: app.bundleID, name: Self.displayName(app), count: app.count,
        outside: app.outsideApplications,
        icon: NSRunningApplication(processIdentifier: app.pid)?.icon)
    }
    let absent = tidy.sections.keys.filter { bundle in
      !tidy.apps.contains { $0.bundleID == bundle }
    }
    .sorted()
    if !absent.isEmpty {
      DisclosureGroup {
        ForEach(absent, id: \.self) { bundle in
          appRow(
            bundle: bundle, name: Self.installedName(bundle), count: 0, outside: false,
            icon: Self.installedIcon(bundle))
        }
      } label: {
        // 没有辅助功能授权时一个都读不到：名单里的全在这里，不能说成「没在运行」
        if tidy.apps.isEmpty {
          Text("名单里的（\(absent.count)）")
        } else {
          Text("没在运行的（\(absent.count)）")
        }
      }
    }
  }

  private func appRow(bundle: String, name: String, count: Int, outside: Bool, icon: NSImage?)
    -> some View
  {
    LabeledContent {
      HStack(spacing: 6) {
        appMenu(bundle: bundle)
        sectionPicker(bundle: bundle, name: name)
      }
    } label: {
      appLabel(name: name, count: count, outside: outside, icon: icon, bundle: bundle)
    }
    .demoHover(MenuBarTidyDemoScene.app(bundle))
  }

  private func sectionPicker(bundle: String, name: String) -> some View {
    Picker(selection: binding(for: bundle)) {
      Text("常显").tag(MenuBarSections.Section.shown)
      Text(plain: Self.hiddenTitle).tag(MenuBarSections.Section.hidden)
      if alwaysHidden || tidy.sections[bundle] == .alwaysHidden {
        Text("始终隐藏").tag(MenuBarSections.Section.alwaysHidden)
      }
    } label: {
      Text(verbatim: name)
    }
    .labelsHidden()
    .fixedSize()
    // 右边对齐、宽度一样：左边的分组按钮每行落在同一列
    .frame(minWidth: 140, alignment: .trailing)
  }

  @ViewBuilder private func sectionActions(_ bundle: String, index: Int) -> some View {
    ForEach(MenuBarSections.Section.allCases, id: \.self) { section in
      Button {
        tidy.classify(section, bundle: bundle, index: index)
      } label: {
        Text(plain: MenuBarSections.moveTitle(section, always: alwaysHidden))
      }
    }
  }

  /// 每个 App 一行右边的「⋯」：面板里的分组、收着时也露出来的条件（第 5 批 D10）、演示时藏起来（D11）
  private func appMenu(bundle: String) -> some View {
    let groups = MenuBarSections.decodeGroups(groupsText)
    let current = groups[bundle]
    let names = Set(groups.values).sorted { $0.localizedStandardCompare($1) == .orderedAscending }
    let app = tidy.apps.first(where: { $0.bundleID == bundle })
    let count = app?.count ?? 1
    return Menu {
      if usesDividers && count > 1 {
        ForEach(0..<count, id: \.self) { index in
          if let extra = app?.extras[index] {
            Menu {
              sectionActions(bundle, index: index)
            } label: {
              Text(verbatim: extra.name)
            }
          } else {
            Menu("图标 \(index + 1)") { sectionActions(bundle, index: index) }
          }
        }
      } else {
        if count > 1 { Text("应用到这个 App 的所有图标") }
        sectionActions(bundle, index: 0)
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
        conditionToggle(.frontmost, bundle: bundle)
        Picker("电量低于", selection: batteryBinding(bundle)) {
          Text("不看").tag(0)
          ForEach(MenuBarSections.batteryChoices, id: \.self) { Text("\($0)%").tag($0) }
        }
        ForEach(Self.otherConditions, id: \.code) { conditionToggle($0, bundle: bundle) }
      }
      Toggle(isOn: sensitiveBinding(bundle)) { Text("演示时藏起来") }
      Divider()
      Toggle(
        "用辅助功能打开图标",
        isOn: Binding {
          tidy.activation(for: bundle) == .accessibility
        } set: {
          tidy.useAccessibility($0, for: bundle)
        })
    } label: {
      Image(systemName: "ellipsis.circle")
    }
    .menuStyle(.borderlessButton)
    .menuIndicator(.hidden)
    .fixedSize()
    .help(Text("移动图标、分组和显示条件"))
    .accessibilityLabel(Text("更多"))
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

  private func appLabel(
    name: String, count: Int, outside: Bool, icon: NSImage?, bundle: String? = nil
  ) -> some View {
    HStack(spacing: 8) {
      Group {
        if let icon {
          Image(nsImage: icon).resizable()
        } else {
          Image(systemName: "app.dashed").resizable().foregroundStyle(.secondary)
        }
      }
      .frame(width: 20, height: 20)
      VStack(alignment: .leading, spacing: 1) {
        Text(verbatim: name).lineLimit(1).truncationMode(.tail)
        if outside, !MenuBarSystemSwitch.isAvailable || engine != "systemSwitch" {
          Text("装在「应用程序」外面，收着时总是被藏").foregroundStyle(.orange)
        } else if count > 1 {
          if usesDividers {
            Text("\(count) 个图标，可分别移动")
          } else {
            Text("\(count) 个图标，一起收")
          }
        }
        if let bundle, let summary = summary(bundle) {
          Text(verbatim: summary)
        }
      }
    }
  }

  /// 一行下面的小字：收着时也露出来的条件、演示时藏、分组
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

  private func binding(for bundle: String) -> Binding<MenuBarSections.Section> {
    Binding {
      MenuBarSections.section(of: bundle, in: tidy.sections)
    } set: {
      tidy.setSection($0, for: bundle)
    }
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
    }
  }

  static func rehideTitle(_ seconds: Int) -> String {
    seconds == 0
      ? String(localized: "不自动收回")
      : String(
        localized: "menuBarTidy.seconds", defaultValue: "\(seconds) 秒", comment: "展开后几秒自动收回：10 秒")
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
