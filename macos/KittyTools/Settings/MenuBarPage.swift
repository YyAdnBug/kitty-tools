// 设置 › 通用 › 菜单栏（2026-11-28 issue #60，拍板页 https://claude.ai/artifact/FvRu14zBBJzBvuATUdknG4 A6；右键菜单瘦身页 S1
// 定的这个位置）：菜单栏图标显示不显示、单色还是彩色（原来在 通用 › 高级…）和主界面怎么排——按功能分组、主界面里的格子（开关 = 显示
// 不显示，拖动排先后，右键和读屏上移 / 下移，同刘海岛快捷动作那页）。藏 = 主界面上少一格，快捷键、菜单、启动器照旧；
// 功能关着、插件没添加的那几格灰着、行尾「打开…」去功能页 / 插件页，和藏分开（A8）。排法、藏法的纯函数在 Home（HomePanel.swift）。
// 第 3 批：放进来的启动器命令单独一节「命令」（分组时在功能之后、插件之前），开关关掉 = 拿掉；最下面「添加命令…」按命令表的
// 四组列出还没放的（同 设置 › 启动器 › 命令和别名 那张表的名字和组）。
// 「主界面」一组最上面「左键点图标」：打开主界面 / 弹出菜单（2026-12-19，用户要的「一键关闭」）。
// 页头下面钉着一块演示（2026-12-17「设置的演示」第 7 批，MenuBarHomeDemo）：左键点菜单栏图标打开主界面、按功能分组、停在哪一格
// 演哪一格在不在主界面上。

import SwiftUI

struct MenuBarPage: View {
  @AppStorage(Prefs.statusItemVisible) private var statusItemVisible = true
  @AppStorage(Prefs.statusItemStyle) private var statusItemStyle = StatusItem.IconStyle.template
  @AppStorage(Prefs.homeOrder) private var orderText = ""
  @AppStorage(Prefs.homeHidden) private var hiddenText = ""
  @AppStorage(Prefs.homeGrouped) private var grouped = true
  @AppStorage(Prefs.homeCommands) private var commandsText = ""
  @AppStorage(Prefs.homeOnLeftClick) private var opensHome = true
  /// 脚本库（「添加命令…」列脚本、放进来的脚本的名字）；截图自检、单测里没有：只列内置的
  var library: ScriptLibrary? = nil
  /// 此刻开着的功能（灰哪几格）：偏好变了跟着重算
  @State private var enabled = Feature.enabled
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?
  /// 页头下面那块演示（「设置的演示」第 7 批）
  @State private var demo = MenuBarHomeDemoFocus()

  /// 推进行行尾、页头那一句：藏了几格（这一版认识的才算）
  static func value(hidden: String) -> LocalizedStringResource {
    let known = Set(catalog.flatMap(\.tiles).map(\.id))
    let count = Home.Layout.ids(hidden).filter(known.contains).count
    if count == 0 { return "全部显示" }
    return "藏了 \(count) 格"
  }

  /// 这台系统上有的功能的全部格子（关着的也列）
  private static var catalog: [Home.Group] {
    Home.catalog(available: Set(Feature.allCases.filter(\.isAvailable)))
  }

  /// 命令表的全部行（名字、符号、组）
  private var commandRows: [LauncherCommandsSection.Row] {
    LauncherCommandsSection.rows(scripts: library?.scripts ?? [])
  }

  /// 放进来的命令的格子（这台 Mac 上有的；先后是放的先后）
  private var commandTiles: [Home.Tile] {
    let rows = Dictionary(
      commandRows.map { ($0.id, $0) }, uniquingKeysWith: { first, _ in first })
    return Home.Layout.ids(commandsText).compactMap { id in
      rows[id].map {
        Home.Tile(
          target: .command(id), title: $0.title, symbol: $0.symbol, color: Style.Family.command,
          key: nil)
      }
    }
  }

  private var layout: Home.Layout {
    Home.Layout(order: orderText, hidden: hiddenText, grouped: grouped)
  }

  var body: some View {
    let groups = Home.ordered(
      Home.catalog(
        available: Set(Feature.allCases.filter(\.isAvailable)), commands: commandTiles),
      order: layout.order, grouped: grouped)
    SubpageForm(
      subpage: .generalMenuBar, status: Self.value(hidden: hiddenText),
      stage: AnyView(MenuBarHomeDemo(enabled: enabled))
    ) {
      statusItemSection
      Section("主界面") {
        // 2026-12-19 用户把格子一个个全关了、左键还开出空面板，问要「一键关闭」：两种结果做成两项的选单（mac-native §1「让已有的
        // 功能找得到」②）；关掉的是左键这个入口，格子怎么排照旧（快捷键、启动器还开得出主界面）。图标藏着时左键无从点起
        ThumbnailRow(
          title: "左键点图标",
          caption: opensHome ? "右键弹菜单" : "和右键一样，主界面用快捷键打开",
          info:
            "选「弹出菜单」后，左键和右键一样弹菜单；主界面还能用快捷键「打开主界面」、在启动器里或再打开一次 Kitty Tools 打开。主界面里一格都没有时，左键也弹菜单。",
          options: [true, false],
          name: { $0 ? String(localized: "打开主界面") : String(localized: "弹出菜单") },
          selection: $opensHome
        ) { LeftClickThumbnail(opensHome: $0) }
        .disabled(!statusItemVisible)
        .demoHover(MenuBarHomeDemoScene.open)
        .settingsAnchor(.generalHomeClick)
        Toggle("按功能分组", isOn: $grouped)
          .demoHover(MenuBarHomeDemoScene.grouped)
          .settingsAnchor(.generalHomeGrouped)
      }
      ForEach(Array(groups.enumerated()), id: \.offset) { index, group in
        Section {
          List {
            ForEach(group.tiles) { tile in
              TileRow(
                tile: tile, active: isActive(tile), isShown: shows(tile.id),
                isFirst: tile.id == group.tiles.first?.id,
                isLast: tile.id == group.tiles.last?.id,
                open: { open(tile) }
              ) { move(tile.id, in: groups, by: $0) }
              .demoHover(MenuBarHomeDemoScene.tile(tile.id))
            }
            .onMove { from, to in
              var all = groups
              all[index].tiles.move(fromOffsets: from, toOffset: to)
              save(all[index])
            }
          }
          .listStyle(.plain)
          .scrollContentBackground(.hidden)
          .orderedListFrame(rows: group.tiles.count)
        } header: {
          // 第一节的标题后面挂说明（同 InfoHeader 的样子）；分组时标题就是那一节的名字，不分组时是「主界面里的格子」
          if index == 0 {
            HStack(spacing: 6) {
              if grouped { Text(group.title) } else { Text("主界面里的格子") }
              InfoButton(
                "关掉的只是主界面上不显示，快捷键、菜单栏菜单和启动器里照旧有。拖动调整先后；不分组时整片一起排。",
                about: "主界面里的格子")
            }
            .demoHover(MenuBarHomeDemoScene.tile(group.tiles.first?.id ?? ""))
            .settingsAnchor(.generalHomeTiles)
          } else {
            Text(group.title)
          }
        }
      }
      Section {
        addCommandMenu
      }
    }
    .environment(demo)
    .onReceive(NotificationCenter.default.publisher(for: UserDefaults.didChangeNotification)) { _ in
      let now = Feature.enabled
      if now != enabled { enabled = now }
    }
    // 改了一行：不停在那一行上时也演一遍（藏 / 显示了哪一格演哪一格）
    .onChange(of: grouped) { demo.changed(.grouped) }
    .onChange(of: [String(statusItemVisible), statusItemStyle.rawValue, String(opensHome)]) {
      demo.changed(.open)
    }
    .onChange(of: hiddenText) { old, new in
      let flipped = Set(Home.Layout.ids(old)).symmetricDifference(Home.Layout.ids(new))
      if let id = flipped.first { demo.changed(.tile(id)) }
    }
    // 0.10.5 的「新」（WhatsNew home-layout）：藏过、排过一格，换过分组就算看过（光打开这页不算）
    .onChange(of: [orderText, hiddenText, commandsText, String(grouped)]) {
      WhatsNew.touch(section: SettingsSubpage.generalMenuBar.title, of: .general)
    }
  }

  /// 「添加命令…」：命令表的四组（我的脚本、自带脚本、关键词命令、系统命令），已经放了的不列；选了接在「命令」那一节最后
  private var addCommandMenu: some View {
    let pinned = Set(Home.Layout.ids(commandsText))
    let rows = commandRows.filter { !pinned.contains($0.id) }
    return Menu("添加命令…") {
      ForEach(LauncherCommandsSection.Row.Group.allCases, id: \.self) { group in
        let members = rows.filter { $0.group == group }
        if !members.isEmpty {
          Section(String(localized: group.title)) {
            ForEach(members) { row in
              Button(row.title) { Home.setPinned(row.id, true) }
            }
          }
        }
      }
    }
    .menuStyle(.button)
    .fixedSize()
    .disabled(rows.isEmpty)
  }

  /// 菜单栏图标：显示 / 隐藏、单色 / 彩色（原来在 通用 › 高级…；单色那一档 2026-12-08 删过、没发布，12-12 恢复成默认）
  @ViewBuilder private var statusItemSection: some View {
    Section("菜单栏图标") {
      SettingRow(
        title: "在菜单栏显示图标", subtitle: "隐藏后快捷键照常能用",
        info: "隐藏后，再打开一次 Kitty Tools（在启动器或访达里）会打开主界面。"
      ) {
        Toggle("在菜单栏显示图标", isOn: $statusItemVisible)
          .toggleStyle(.accentSwitch)
      }
      .demoHover(MenuBarHomeDemoScene.open)
      .settingsAnchor(.generalMenuBarIcon)
      // 图标藏着时这一行用不了：禁用的 ThumbnailRow 整行自己变淡
      ThumbnailRow(
        title: "图标样式",
        caption: statusItemStyle == .color ? "App 图标的样子，颜色不变" : "灰色剪影，跟着菜单栏深浅变色",
        options: StatusItem.IconStyle.allCases, name: \.title, selection: $statusItemStyle
      ) { StatusIconThumbnail(style: $0) }
      .disabled(!statusItemVisible)
      .demoHover(MenuBarHomeDemoScene.open)
      .settingsAnchor(.generalIconStyle)
    }
  }

  /// 这一格的功能开着（插件添加着）
  private func isActive(_ tile: Home.Tile) -> Bool {
    guard case .action(let action) = tile.target, let feature = action.feature else { return true }
    return enabled.contains(feature)
  }

  /// 主界面上显示不显示这一格（放进来的命令：关掉 = 拿掉）
  private func shows(_ id: String) -> Binding<Bool> {
    if Home.Layout.ids(commandsText).contains(id) {
      return Binding {
        true
      } set: { isOn in
        if !isOn { Home.setPinned(id, false) }
      }
    }
    return Binding {
      !layout.hidden.contains(id)
    } set: { isOn in
      hiddenText = Home.Layout.text(hidden: layout.hiding(id, !isOn))
    }
  }

  /// 功能关着的那一格「打开…」去 通用 › 功能，插件没添加的「添加…」去插件页
  private func open(_ tile: Home.Tile) {
    guard case .action(let action) = tile.target, let feature = action.feature else { return }
    if feature.isPlugin {
      navigation?.page = .plugins
    } else {
      navigation?.path = [FeaturesPage.route]
    }
  }

  /// 右键菜单和读屏的上移（-1）/ 下移（+1）：只在这一节里挪；到头了什么都不做
  private func move(_ id: String, in groups: [Home.Group], by offset: Int) {
    var all = groups
    guard let section = all.firstIndex(where: { $0.tiles.contains { $0.id == id } }),
      let index = all[section].tiles.firstIndex(where: { $0.id == id }),
      all[section].tiles.indices.contains(index + offset)
    else { return }
    all[section].tiles.swapAt(index, index + offset)
    save(all[section])
  }

  /// 存先后（挪的是 changed 这一节）：不分组时就是整片的新先后；分组时只把这一节的几格按新先后填回不分组时它们占的位置，
  /// 别的格子不动（Home.merged：分组时挪一下不冲掉不分组时排好的跨节先后）。原来存着、这一版不认识的接在后面
  private func save(_ changed: Home.Group) {
    let ids = changed.tiles.map(\.id)
    let order =
      grouped
      ? Home.merged(
        Home.ordered(
          Home.catalog(
            available: Set(Feature.allCases.filter(\.isAvailable)), commands: commandTiles),
          order: layout.order, grouped: false)[0].tiles.map(\.id),
        section: ids)
      : ids
    orderText = Home.Layout.text(order: order, keeping: layout.order)
  }
}

/// 一行：色块、名字（功能关着时下面一行说明）、开关（关着的功能换成「打开…」、没添加的插件换成「添加…」）；右键和读屏能上移 / 下移
private struct TileRow: View {
  /// 关着的那一格行尾的按钮（别写成三元式：抽字会漏）
  static func turnOn(_ feature: Feature) -> LocalizedStringResource {
    if feature.isPlugin { return "添加…" }
    return "打开…"
  }

  static func turnOnSpoken(_ feature: Feature) -> LocalizedStringResource {
    if feature.isPlugin { return "添加「\(feature.title)」插件" }
    return "打开「\(feature.title)」功能"
  }

  let tile: Home.Tile
  let active: Bool
  @Binding var isShown: Bool
  let isFirst: Bool
  let isLast: Bool
  let open: () -> Void
  /// 上移（-1）/ 下移（+1）
  let move: (Int) -> Void

  var body: some View {
    HStack(spacing: 10) {
      KindTile(symbol: tile.symbol, color: tile.color)
        .opacity(active ? 1 : Style.disabledOpacity)
      VStack(alignment: .leading, spacing: 1) {
        Text(tile.title).font(.system(size: 13))
        if !active, case .action(let action) = tile.target, let feature = action.feature {
          Text(feature.isPlugin ? "「\(feature.title)」插件没添加" : "「\(feature.title)」功能关着")
            .font(.system(size: 11))
            .foregroundStyle(.secondary)
        }
      }
      .lineLimit(1)
      .truncationMode(.tail)
      .accessibilityElement(children: .combine)
      Spacer(minLength: 8)
      if active {
        Toggle("在主界面显示「\(tile.title)」", isOn: $isShown)
          .labelsHidden()
          .toggleStyle(.accentSwitch)
          .controlSize(.mini)
      } else if case .action(let action) = tile.target, let feature = action.feature {
        // 功能叫「打开」，插件叫「添加」（同插件页的说法）；读屏带上是哪一个
        Button(action: open) { Text(Self.turnOn(feature)) }
          .accessibilityLabel(Text(Self.turnOnSpoken(feature)))
          .buttonStyle(.plain)
          .foregroundStyle(Style.brandInk)
          .pointerStyle(.link)
          .font(.system(size: 12))
      }
    }
    .frame(height: OrderedList.rowHeight - 8)
    .contextMenu {
      Button("上移") { move(-1) }.disabled(isFirst)
      Button("下移") { move(1) }.disabled(isLast)
    }
    .accessibilityAction(named: "上移") { move(-1) }
    .accessibilityAction(named: "下移") { move(1) }
  }
}
