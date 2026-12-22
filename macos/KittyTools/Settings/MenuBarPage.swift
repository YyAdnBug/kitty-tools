// 设置 › 通用 › 菜单栏（2026-11-28 issue #60，拍板页 https://claude.ai/artifact/FvRu14zBBJzBvuATUdknG4 A6；右键菜单瘦身页 S1
// 定的这个位置）：菜单栏图标显示不显示、单色还是彩色（原来在 通用 › 高级…）和主界面怎么排——按功能分组、最上面的「常用」一节
// （2026-12-22 界面做减法 B1：主界面最上面一排、刘海岛那一张、右键菜单读的都是它；最多 5 个，行尾图钉放进 / 移出）、其余的
// 分组列着（开关 = 显示不显示）。都能拖动排先后，右键和读屏上移 / 下移。藏 = 主界面上少一个，快捷键、菜单、启动器照旧；
// 功能关着、插件没添加的那几行灰着、行尾「打开…」去功能页 / 插件页，和藏分开（A8）。排法、藏法的纯函数在 Home（HomePanel.swift）。
// 第 3 批：放进来的启动器命令单独一节「命令」（分组时在功能之后、插件之前），开关关掉 = 拿掉；最下面「添加命令…」按命令表的
// 四组列出还没放的（同 设置 › 启动器 › 命令和别名 那张表的名字和组）。
// 「主界面」一组最上面「左键点图标」：打开主界面 / 弹出菜单（2026-12-19，用户要的「一键关闭」）。

import SwiftUI

struct MenuBarPage: View {
  @AppStorage(Prefs.statusItemVisible) private var statusItemVisible = true
  @AppStorage(Prefs.statusItemStyle) private var statusItemStyle = StatusItem.IconStyle.template
  @AppStorage(Prefs.homeFavorites) private var favoritesText =
    Home.Layout.text(favorites: Home.defaultFavorites)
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

  /// 推进行行尾、页头那一句：藏了几格（这一版认识的才算）
  static func value(hidden: String) -> LocalizedStringResource {
    let known = Set(catalog().map(\.id))
    let count = Home.Layout.ids(hidden).filter(known.contains).count
    if count == 0 { return "全部显示" }
    return "藏了 \(count) 个"
  }

  /// 这台系统上有的功能的全部动作（关着的也列）和放进来的命令
  private static func catalog(commands: [Home.Tile] = []) -> [Home.Tile] {
    Home.catalog(available: Set(Feature.allCases.filter(\.isAvailable)), commands: commands)
  }

  /// 命令表的全部行（名字、符号、组）
  private var commandRows: [LauncherCommandsSection.Row] {
    LauncherCommandsSection.rows(scripts: library?.scripts ?? [])
  }

  /// 放进来的命令（这台 Mac 上有的；先后是放的先后）
  private var commandTiles: [Home.Tile] {
    let rows = Dictionary(
      commandRows.map { ($0.id, $0) }, uniquingKeysWith: { first, _ in first })
    return Home.Layout.ids(commandsText).compactMap { id in
      rows[id].map {
        Home.Tile(
          target: .command(id), title: $0.title, symbol: $0.symbol, color: Style.Family.text,
          key: nil)
      }
    }
  }

  private var layout: Home.Layout {
    Home.Layout(
      favorites: favoritesText, order: orderText, hidden: hiddenText, grouped: grouped)
  }

  var body: some View {
    let groups = Home.arranged(
      Self.catalog(commands: commandTiles), layout: layout, keepsHidden: true)
    let full = isFull
    SubpageForm(subpage: .generalMenuBar, status: Self.value(hidden: hiddenText)) {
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
        .settingsAnchor(.generalHomeClick)
        Toggle("按功能分组", isOn: $grouped)
          .settingsAnchor(.generalHomeGrouped)
      }
      ForEach(Array(groups.enumerated()), id: \.offset) { index, group in
        Section {
          List {
            ForEach(group.tiles) { tile in
              TileRow(
                tile: tile, active: isActive(tile), isShown: shows(tile.id),
                isFavorite: group.isFavorites, isFull: full,
                isFirst: tile.id == group.tiles.first?.id,
                isLast: tile.id == group.tiles.last?.id,
                open: { open(tile) }, setFavorite: { setFavorite(tile, $0) }
              ) { move(tile.id, in: groups, by: $0) }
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
          // 「常用」（没有常用时是第一节）的标题后面挂说明，同 InfoHeader 的样子
          if index == 0 {
            HStack(spacing: 6) {
              title(of: group)
              InfoButton(
                "常用是主界面最上面的一排，最多 5 个，刘海岛和右键菜单里也是它们。拖动调整先后，点图钉放进来或移出去。开关关掉的只是主界面上不显示，快捷键、菜单栏菜单和启动器里照旧有。",
                about: Home.favoritesTitle)
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            .revealsInfo()
            .settingsAnchor(.generalHomeTiles)
          } else {
            title(of: group)
          }
        }
      }
      Section {
        addCommandMenu
      }
    }
    .onReceive(NotificationCenter.default.publisher(for: UserDefaults.didChangeNotification)) { _ in
      let now = Feature.enabled
      if now != enabled { enabled = now }
    }
    // 0.10.5 的「新」（WhatsNew home-layout）：藏过、排过一个，换过分组就算看过（光打开这页不算）
    .onChange(of: [favoritesText, orderText, hiddenText, commandsText, String(grouped)]) {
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
      .settingsAnchor(.generalMenuBarIcon)
      // 图标藏着时这一行用不了：禁用的 ThumbnailRow 整行自己变淡
      ThumbnailRow(
        title: "图标样式",
        caption: statusItemStyle == .color ? "App 图标的样子，颜色不变" : "灰色剪影，跟着菜单栏深浅变色",
        options: StatusItem.IconStyle.allCases, name: \.title, selection: $statusItemStyle
      ) { StatusIconThumbnail(style: $0) }
      .disabled(!statusItemVisible)
      .settingsAnchor(.generalIconStyle)
    }
  }

  /// 一节的标题：常用、组名；不分组时是「其他」
  @ViewBuilder private func title(of group: Home.Section) -> some View {
    if group.isFavorites {
      Text(Home.favoritesTitle)
    } else if group.title.isEmpty {
      Text("其他")
    } else {
      Text(group.title)
    }
  }

  /// 常用满了：看得见的有 5 个（功能关着的不占位子，Home.favoriting）
  private var isFull: Bool {
    layout.favorites.filter { $0.feature.map(enabled.contains) ?? true }.count
      >= Home.maxFavorites
  }

  /// 图钉：放进 / 移出常用
  private func setFavorite(_ tile: Home.Tile, _ isOn: Bool) {
    guard case .action(let action) = tile.target else { return }
    Home.setFavorite(action, isOn)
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
  private func move(_ id: String, in groups: [Home.Section], by offset: Int) {
    var all = groups
    guard let section = all.firstIndex(where: { $0.tiles.contains { $0.id == id } }),
      let index = all[section].tiles.firstIndex(where: { $0.id == id }),
      all[section].tiles.indices.contains(index + offset)
    else { return }
    all[section].tiles.swapAt(index, index + offset)
    save(all[section])
  }

  /// 存先后（挪的是 changed 这一节）：常用存它自己的；不分组时就是整片的新先后；分组时只把这一组的几个按新先后填回不分组时
  /// 它们占的位置，别的不动（Home.merged：分组时挪一下不冲掉不分组时排好的跨组先后）。原来存着、这一版不认识的接在后面
  private func save(_ changed: Home.Section) {
    if changed.isFavorites {
      favoritesText = Home.Layout.text(
        favorites: changed.tiles.compactMap {
          if case .action(let action) = $0.target { action } else { nil }
        })
      return
    }
    let ids = changed.tiles.map(\.id)
    let order =
      grouped
      ? Home.merged(
        Home.ordered(
          Home.families(Self.catalog(commands: commandTiles)), order: layout.order, grouped: false)[
            0
          ].tiles.map(\.id),
        section: ids)
      : ids
    orderText = Home.Layout.text(order: order, keeping: layout.order)
  }
}

/// 一行：色块、名字（功能关着时下面一行说明）、图钉（放进 / 移出常用）、开关（常用里的没有：移出去再藏；关着的功能换成
/// 「打开…」、没添加的插件换成「添加…」）；右键和读屏能上移 / 下移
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
  /// 这一行在「常用」里
  let isFavorite: Bool
  /// 常用满了：别的行的图钉灰着
  let isFull: Bool
  let isFirst: Bool
  let isLast: Bool
  let open: () -> Void
  let setFavorite: (Bool) -> Void
  /// 上移（-1）/ 下移（+1）
  let move: (Int) -> Void

  var body: some View {
    HStack(spacing: 10) {
      KindTile(symbol: tile.symbol, color: tile.color)
        .opacity(active ? 1 : Style.disabledOpacity)
      VStack(alignment: .leading, spacing: 1) {
        Text(tile.title).font(.system(size: Style.FontSize.body))
        if !active, case .action(let action) = tile.target, let feature = action.feature {
          Text(feature.isPlugin ? "「\(feature.title)」插件没添加" : "「\(feature.title)」功能关着")
            .font(.system(size: Style.FontSize.caption))
            .foregroundStyle(.secondary)
        }
      }
      .lineLimit(1)
      .truncationMode(.tail)
      .accessibilityElement(children: .combine)
      Spacer(minLength: 8)
      if case .action(let action) = tile.target, Home.canFavorite(action), active || isFavorite {
        pin
      }
      if active, isFavorite {
        EmptyView()
      } else if active {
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
          .font(.system(size: Style.FontSize.body))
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

  /// 图钉：实心 = 在常用里，点了移出去；满了时别的行灰着，悬停说为什么
  private var pin: some View {
    Button {
      setFavorite(!isFavorite)
    } label: {
      Image(systemName: isFavorite ? "pin.fill" : "pin")
        .foregroundStyle(isFavorite ? AnyShapeStyle(Style.brandInk) : AnyShapeStyle(.secondary))
        .frame(width: 24, height: 24)
        .contentShape(.rect)
    }
    .buttonStyle(.plain)
    .disabled(!isFavorite && isFull)
    .help(Text(pinHelp))
    .accessibilityLabel(Text(pinSpoken))
  }

  // 别写成三元式：抽字会漏
  private var pinHelp: LocalizedStringResource {
    if isFavorite { return "移出常用" }
    if isFull { return "常用最多 5 个，先移出一个" }
    return "放进常用"
  }

  private var pinSpoken: LocalizedStringResource {
    if isFavorite { return "把「\(tile.title)」移出常用" }
    return "把「\(tile.title)」放进常用"
  }
}
