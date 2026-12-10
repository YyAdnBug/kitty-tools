// 设置 › 菜单栏收纳（插件，2026-12-09，PLAN §10「菜单栏收纳」）。页头由 SettingsRoot 画（家族色梅子紫）。几组（27 上；15–26 见下）：
// 收不起来时最上面一行橙字说为什么（不在「应用程序」里、另一个收纳工具在跑）；缺辅助功能时「权限」在最上面；
// 「菜单栏上的图标」——在菜单栏上有图标的 App 一行一个，各选常显 / 收起 / 始终隐藏（27 上系统按 App 收，D5），没在运行的
//   名单里那几个折在下面；「收起和展开」——新出现的图标归哪段、几秒收回、切 App 时收回、小箭头、麦克风摄像头；
// 「出了问题」——全部改回常显、打开 系统设置 › 菜单栏（要永久不显示的去那里关，D17）；最后「关于这个插件」。行为在 MenuBarTidy/。
// 15–26（第 2 批，两条分隔线）：没有按 App 的名单——第一组换成「怎么收起」一句（按住 ⌘ 拖到竖线左边）和被刘海挡住的图标；
// 「新出现的图标」「麦克风、摄像头」「全部改回常显」不出（分隔线不藏系统的提示，图标归哪段看位置）。

import SwiftUI

struct MenuBarTidyTab: View {
  let tidy: MenuBarTidy
  /// 截图自检传固定的；正常是 nil = 现问
  var trusted: Bool?
  /// 截图自检摆 15–26 的样子；nil = 看这台系统
  var legacy: Bool?
  /// 截图自检摆刘海（辅助功能的坐标）；nil = 读这台的屏幕
  var notches: [CGRect]?

  private var usesDividers: Bool { legacy ?? MenuBarTidy.usesDividers }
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
  @AppStorage(Prefs.menuBarTidyGroups) private var groupsText = ""
  @AppStorage(Prefs.menuBarTidyHover) private var hover = false
  @AppStorage(Prefs.menuBarTidyClickEmpty) private var clickEmpty = false
  @AppStorage(Prefs.menuBarTidyScroll) private var scroll = false
  @AppStorage(Prefs.menuBarTidySystemRelease) private var systemRelease = true
  @AppStorage(Prefs.menuBarTidyRemembersMenus) private var remembersMenus = true
  /// 「新建分组…」给哪个 App 起名（nil = 没在起）
  @State private var naming: String?
  @State private var newGroup = ""

  var body: some View {
    form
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
      Section {
        if !usesDividers {
          SettingRow(
            title: "新出现的图标", info: "第一次添加这个插件时菜单栏上已有的 App 一律常显；以后新出现的照这里放。选「问我」时刘海岛上问一句，没答之前算常显。"
          ) {
            Picker("新出现的图标", selection: $newApps) {
              Text("常显").tag(MenuBarSections.NewApps.shown.rawValue)
              Text(plain: Self.hiddenTitle).tag(MenuBarSections.NewApps.hidden.rawValue)
              Text("问我").tag(MenuBarSections.NewApps.ask.rawValue)
            }
          }
          .gated(by: .menuBarTidy)
          .settingsAnchor(.menuBarTidyNewApps)
        }
        SettingRow(
          title: "点小箭头", subtitle: "面板在菜单栏下面，不会被刘海挡住",
          info: "「有刘海时用面板」：小箭头在有刘海的屏上时打开面板，别的屏在菜单栏上露出来。⌥ 点小箭头一律在菜单栏上全部露出来。"
        ) {
          Picker("点小箭头", selection: $click) {
            Text("有刘海时用面板").tag(MenuBarSections.Click.auto.rawValue)
            Text("打开面板").tag(MenuBarSections.Click.panel.rawValue)
            Text("在菜单栏上露出来").tag(MenuBarSections.Click.bar.rawValue)
          }
        }
        .gated(by: .menuBarTidy)
        .settingsAnchor(.menuBarTidyClick)
        SettingRow(title: "快捷键打开的面板", subtitle: "快捷键、菜单和启动器打开时放在哪") {
          Picker("快捷键打开的面板", selection: $panelPlace) {
            Text("小箭头下面").tag(MenuBarSections.PanelPlace.chevron.rawValue)
            Text("指针旁边").tag(MenuBarSections.PanelPlace.pointer.rawValue)
            Text("屏幕上方").tag(MenuBarSections.PanelPlace.top.rawValue)
          }
        }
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
        .settingsAnchor(.menuBarTidyRehide)
        Toggle("切换 App 时收回", isOn: $collapseOnSwitch)
          .gated(by: .menuBarTidy)
          .settingsAnchor(.menuBarTidyCollapseOnSwitch)
        Toggle(isOn: $chevron) {
          Text("在菜单栏上显示小箭头")
          Text("关掉后用快捷键、主界面或菜单展开")
        }
        .gated(by: .menuBarTidy)
        .settingsAnchor(.menuBarTidyChevron)
        if !usesDividers {
          SettingRow(
            title: "麦克风、摄像头开始用时展开", subtitle: "让系统的提示露出来",
            info: "收着时系统会把「谁在用麦克风、摄像头」的提示也一起藏起来。开始用的那一刻全部展开一次，之后照常收回；屏幕角上的小圆点一直都在。"
          ) {
            Toggle("麦克风、摄像头开始用时展开", isOn: $captureExpands).toggleStyle(.switch)
          }
          .gated(by: .menuBarTidy)
          .settingsAnchor(.menuBarTidyCaptureExpands)
        }
      } header: {
        InfoHeader(
          "收起和展开",
          info:
            "点菜单栏上的小箭头露出收起的图标，再点一下收起；⌥ 点连始终隐藏的一起露出来，右键是菜单。快捷键默认没设，到 设置 › 快捷键 里设。"
        )
      }
      revealSection
      Section {
        SettingRow(
          title: "记下图标菜单里的项", subtitle: "从面板、启动器打开过的菜单，里面的项以后直接搜得到",
          info: "图标的菜单是点开时才有的，所以只认打开过的。只记菜单项的标题，太长的（剪贴板内容这类）不记；只存在这台 Mac 上，不导出、不同步。关掉就全部忘掉。"
        ) {
          Toggle("记下图标菜单里的项", isOn: $remembersMenus).toggleStyle(.switch)
        }
        .gated(by: .menuBarTidy)
        .settingsAnchor(.menuBarTidyRemembersMenus)
      } header: {
        InfoHeader("搜索", info: "启动器里打 App 的名字或它菜单里的项；面板里按 / 搜。中文按拼音、首字母都认。")
      }
      Section {
        LabeledContent {
          HStack(spacing: 8) {
            if !usesDividers {
              Button("全部改回常显") { tidy.showEverything() }
                .disabled(!tidy.sections.values.contains { $0 != .shown })
            }
            Button("打开系统设置") { Self.openSystemSettings() }
          }
        } label: {
          Text("出了问题")
          Text("要某个图标永远不出现，去 系统设置 › 菜单栏 里关掉它")
        }
        .gated(by: .menuBarTidy)
        .settingsAnchor(.menuBarTidyReset)
      }
      permissions(at: .bottom)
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
    }
  }

  private func commitGroup() {
    guard let bundle = naming, let name = MenuBarSections.groupName(newGroup) else { return }
    setGroup(name, for: bundle)
    naming = nil
  }

  // MARK: - 菜单栏上的图标

  /// 展开方式（第 4 批）：悬停、点空白处、滚动，27 上系统图标那一段（D5）
  private var revealSection: some View {
    Section {
      Toggle(isOn: $hover) {
        Text("悬停在菜单栏空白处时展开")
        Text("停一下就露出来，离开后照常收回")
      }
      .gated(by: .menuBarTidy)
      .settingsAnchor(.menuBarTidyHover)
      Toggle("点菜单栏空白处展开、收起", isOn: $clickEmpty)
        .gated(by: .menuBarTidy)
        .settingsAnchor(.menuBarTidyClickEmpty)
      Toggle(isOn: $scroll) {
        Text("在菜单栏上滚动")
        Text("往下拉展开，往上推收起")
      }
      .gated(by: .menuBarTidy)
      .settingsAnchor(.menuBarTidyScroll)
      if !usesDividers {
        SettingRow(
          title: "指针移到系统图标上时先放开", subtitle: "让时钟、电池、Wi‑Fi 点得动",
          info:
            "收着时系统不理时钟、电池、Wi‑Fi 这些图标的点击。指针移过去时先全部放开（收起的图标会露一下），移开、它们的面板关了再收回。按 🌐 N 打开通知中心这个办法帮不上，收着时还是打不开。"
        ) {
          Toggle("指针移到系统图标上时先放开", isOn: $systemRelease).toggleStyle(.switch)
        }
        .gated(by: .menuBarTidy)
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
            "小箭头左边有一条竖线（|），再往左一条双线（‖）。收着时竖线撑开，把它左边的图标推出屏幕；点小箭头露出来，双线左边的照旧藏着，⌥ 点才全部露出来。图标在哪段系统按位置记着，重启后照样。"
        )
      } else {
        InfoHeader(
          "菜单栏上的图标",
          info:
            "按 App 收：一个 App 有几个图标就一起收、一起出（系统只认 App）。名单按 App 记，不按位置，重启、换显示器后照样对得上。Wi‑Fi、电池、控制中心、时钟这些系统图标一直在；收着时系统还会连带藏起正在播放、专注模式的图标。"
        )
      }
    }
    .gated(by: .menuBarTidy)
    .settingsAnchor(.menuBarTidyApps)
  }

  /// 15–26：一句怎么拖，加上被刘海挡住的
  @ViewBuilder private var dividerRows: some View {
    VStack(alignment: .leading, spacing: 2) {
      Text("按住 ⌘ 把要收起的图标拖到小箭头左边的竖线（|）左边")
      Text("再往左拖过双线（‖）就是始终隐藏；拖回小箭头右边就一直显示")
        .font(.subheadline).foregroundStyle(.secondary)
    }
    let covered = tidy.apps.filter {
      MenuBarSections.coveredByNotch($0.frames, notches: notches ?? MenuBarItems.notchesInAXSpace())
    }
    ForEach(tidy.apps) { app in
      LabeledContent {
        groupMenu(bundle: app.bundleID)
      } label: {
        appLabel(
          name: Self.displayName(app), count: app.count, outside: false,
          icon: NSRunningApplication(processIdentifier: app.pid)?.icon)
      }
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
        groupMenu(bundle: bundle)
        sectionPicker(bundle: bundle, name: name)
      }
    } label: {
      appLabel(name: name, count: count, outside: outside, icon: icon)
    }
  }

  private func sectionPicker(bundle: String, name: String) -> some View {
    Picker(selection: binding(for: bundle)) {
      Text("常显").tag(MenuBarSections.Section.shown)
      Text(plain: Self.hiddenTitle).tag(MenuBarSections.Section.hidden)
      Text("始终隐藏").tag(MenuBarSections.Section.alwaysHidden)
    } label: {
      Text(verbatim: name)
    }
    .labelsHidden()
    .fixedSize()
    // 右边对齐、宽度一样：左边的分组按钮每行落在同一列
    .frame(minWidth: 140, alignment: .trailing)
  }

  /// 面板里放进哪个分组（自己起的名字；不分组的按段排在「收起」「始终隐藏」里）
  private func groupMenu(bundle: String) -> some View {
    let groups = MenuBarSections.decodeGroups(groupsText)
    let current = groups[bundle]
    let names = Set(groups.values).sorted { $0.localizedStandardCompare($1) == .orderedAscending }
    return Menu {
      Button {
        setGroup(nil, for: bundle)
      } label: {
        if current == nil { Label("不分组", systemImage: "checkmark") } else { Text("不分组") }
      }
      if !names.isEmpty { Divider() }
      ForEach(names, id: \.self) { name in
        Button {
          setGroup(name, for: bundle)
        } label: {
          if current == name {
            Label {
              Text(verbatim: name)
            } icon: {
              Image(systemName: "checkmark")
            }
          } else {
            Text(verbatim: name)
          }
        }
      }
      Divider()
      Button("新建分组…") {
        newGroup = ""
        naming = bundle
      }
    } label: {
      if let current {
        Text(verbatim: current)
      } else {
        Image(systemName: "folder")
      }
    }
    .menuStyle(.borderlessButton)
    .menuIndicator(.hidden)
    .fixedSize()
    .help(Text("面板里放进哪个分组"))
    .accessibilityLabel(Text("面板里的分组"))
  }

  private func setGroup(_ name: String?, for bundle: String) {
    var groups = MenuBarSections.decodeGroups(groupsText)
    groups[bundle] = name.flatMap(MenuBarSections.groupName)
    groupsText = MenuBarSections.encodeGroups(groups)
  }

  private func appLabel(name: String, count: Int, outside: Bool, icon: NSImage?) -> some View {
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
        if outside {
          Text("装在「应用程序」外面，收着时总是被藏").foregroundStyle(.orange)
        } else if count > 1 {
          Text("\(count) 个图标，一起收")
        }
      }
    }
  }

  private func binding(for bundle: String) -> Binding<MenuBarSections.Section> {
    Binding {
      MenuBarSections.section(of: bundle, in: tidy.sections)
    } set: {
      tidy.setSection($0, for: bundle)
    }
  }

  // MARK: - 字

  /// 段名「收起」：别处的「收起」是动词（Collapse），这里是一段的名字，显式 key 分开
  static let hiddenTitle = LocalizedStringResource(
    "menuBarTidy.section.hidden", defaultValue: "收起", comment: "菜单栏收纳的一段：点小箭头才露出来的图标")

  static func blockWording(_ block: MenuBarTidy.Block) -> LocalizedStringResource {
    switch block {
    case .unavailable: "这台 Mac 上收不了菜单栏图标"
    case .outsideApplications: "把 Kitty Tools 挪进「应用程序」文件夹才能收起：放在别处时系统会把它自己的图标也一起藏掉"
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
