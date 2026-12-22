// 菜单栏收纳的面板（PLAN §10「菜单栏收纳」第 3 批）：收起的图标排在菜单栏下面的一块面板里，永远不会被刘海挡住。
// - 默认两行以内的紧凑横条，也可选带名字的五列网格。系统菜单用对应的符号，其余用 App 图标，不截屏。始终隐藏单列一页。
//   横条照 Ice 的那一条压到和菜单栏差不多高（2026-12-21 用户「高度太高了，ice 就是和 icon 的大小差不多」）：图标 20 pt、
//   格子 28 pt、一行 36 pt（原来 24 / 36 / 48）；没有收起的图标时也是一行横条（原来是 420 × 152 的一大块空状态）。
// - 点一格 = 它真的菜单（先放出那个 App、等画出来再按，MenuBarTidy.open）；右键 = 它的右键菜单；方向键挪、↩ / 空格打开、
//   按字母直达、Esc 收起。键盘在面板里一个不可见的 NSView 上收（同主界面 Home 的 KeyView）。
// - 面板是 Panel 皮肤的 OverlayPanel（mac-whisker），用时建、收起后放掉（TransientPanel），点外面收起。出来时只淡入（同别的面板）。

import AppKit
import Carbon.HIToolbox
import SwiftUI

@MainActor @Observable final class MenuBarPanelModel {
  /// 面板里的一个图标
  struct Item: Identifiable, Equatable {
    /// 「bundle id#序号」（MenuBarSections.iconKey）
    let id: String
    let bundleID: String
    /// 这个 App 的第几个图标（从左到右）
    let index: Int
    let name: String
    var hint: Character?
    var extra: MenuBarItems.Extra?
  }

  struct Group: Identifiable, Equatable {
    let id: String
    let title: String
    let items: [Item]
  }

  enum EmptyState { case loading, needsAccess, noItems }
  var emptyState = EmptyState.noItems
  var remembersMenus = true
  var groups: [Group] = []
  var selection: String?
  var scope = MenuBarSections.Scope.normal
  var canSwitch = false
  var compact = true
  var availableWidth: CGFloat = 640
  @ObservationIgnored var onSwitch: () -> Void = {}
  @ObservationIgnored var onManage: (Item, NSPoint) -> Void = { _, _ in }

  var strip: MenuBarPanelLayout.Strip {
    .init(
      count: groups.reduce(0) { $0 + $1.items.count }, switcher: canSwitch,
      available: availableWidth)
  }

  var size: CGSize {
    if query != nil {
      return CGSize(
        width: MenuBarPanelLayout.width,
        height: MenuBarPanelLayout.searchHeight(rows: results.count))
    }
    if compact && !groups.isEmpty { return strip.size }
    if compact { return MenuBarPanelLayout.Strip.emptySize }
    return CGSize(
      width: MenuBarPanelLayout.width,
      height: min(
        480,
        MenuBarPanelLayout.height(itemsPerGroup: groups.map(\.items.count))
          + (canSwitch && groups.isEmpty ? 32 : 0)))
  }

  /// 点了一格（showMenu = 右键）
  @ObservationIgnored var onOpen: (Item, Bool) -> Void = { _, _ in }
  @ObservationIgnored var onSettings: () -> Void = {}

  /// 键盘挪选中、打开都按这个先后
  var flat: [Item] { groups.flatMap(\.items) }

  /// 方向键按显示的行走，网格每组另起一行，横条各组排在一起。
  func move(_ direction: Home.Move) {
    let items = flat
    var rows: [[Int]] = compact ? strip.rows : []
    var start = 0
    for group in groups where !compact {
      let indices = Array(start..<start + group.items.count)
      start += group.items.count
      rows += stride(from: 0, to: indices.count, by: MenuBarPanelLayout.columns).map {
        Array(indices[$0..<min($0 + MenuBarPanelLayout.columns, indices.count)])
      }
    }
    let current = items.firstIndex { $0.id == selection }
    guard let next = Home.moved(current, direction, rows: rows) else { return }
    selection = items[next].id
  }

  func openSelected() {
    guard let item = flat.first(where: { $0.id == selection }) ?? flat.first else { return }
    onOpen(item, false)
  }

  // MARK: 搜索（第 4 批 D9）

  /// 搜的字：nil = 没在搜（按 / 或 ⌘F 进来，Esc 清空、再按退出）。键盘在面板的 KeyView 上，不经输入法：中文按拼音、首字母搜
  var query: String?
  var results: [LauncherItem] = []
  var resultSelection: String?
  @ObservationIgnored var search: (String) -> [LauncherItem] = { _ in [] }
  /// ↩ / 点了一行：它的目标（MenuBarSearch.target）
  @ObservationIgnored var onRun: (String) -> Void = { _ in }
  /// 进出搜索、结果条数变了：面板换高度
  @ObservationIgnored var onResize: () -> Void = {}
  /// 上一次在搜索里打字 / 删字的时刻（开机以来的秒数；进出搜索不算）
  @ObservationIgnored private var typedAt: TimeInterval = 0
  /// 刚打过字：结果条数变了时面板高度直接到位、不做动画（同启动器 LauncherModel.isTyping；2026-12-11）
  var isTyping: Bool { LauncherModel.isTyping(typedAt, now: ProcessInfo.processInfo.systemUptime) }

  func refreshSearch() {
    guard let query, !query.isEmpty else { return }
    results = search(query)
    if !results.contains(where: { $0.id == resultSelection }) {
      resultSelection = results.first?.id
    }
  }

  func startSearch() {
    guard emptyState != .needsAccess else { return }
    setQuery("")
  }

  func type(_ text: String) { setQuery((query ?? "") + text) }

  func deleteBackward() {
    guard let query, !query.isEmpty else { return }
    setQuery(String(query.dropLast()))
  }

  /// Esc：有字先清空，空着就退出搜索
  func cancelSearch() {
    if query?.isEmpty == false { return setQuery("") }
    query = nil
    results = []
    resultSelection = nil
    onResize()
  }

  func moveResult(_ step: Int) {
    guard !results.isEmpty else { return }
    let current = results.firstIndex { $0.id == resultSelection } ?? -step
    resultSelection = results[max(0, min(results.count - 1, current + step))].id
  }

  func runResult() {
    guard let row = results.first(where: { $0.id == resultSelection }) ?? results.first else {
      return
    }
    onRun(row.target)
  }

  private func setQuery(_ text: String) {
    let count = results.count
    let wasSearching = query != nil
    if wasSearching { typedAt = ProcessInfo.processInfo.systemUptime }
    query = text
    results = text.trimmingCharacters(in: .whitespaces).isEmpty ? [] : search(text)
    resultSelection = results.first?.id
    if !wasSearching || results.count != count { onResize() }
  }

  /// 按了一个字母：有这个字母的那一格就打开；true = 接住了
  func open(hint: Character) -> Bool {
    guard let item = flat.first(where: { $0.hint == hint }) else { return false }
    onOpen(item, false)
    return true
  }
}

/// 面板的尺寸（纯函数，单测锁住）
enum MenuBarPanelLayout {
  /// 列数、视口和键盘共用同一份行表。切换钮固定在末端，滚动时也能切回去。
  struct Strip {
    /// 格子（悬停、选中的底）、图标、格子之间、四周
    static let tile: CGFloat = 28
    static let icon: CGFloat = 20
    static let spacing: CGFloat = 2
    static let padding: CGFloat = 4
    static var pitch: CGFloat { tile + spacing }
    /// 没有收起的图标时那一行：一句话 + 去设置 + 切到始终隐藏，同一行高（英文最长那句放得下）
    static let emptySize = CGSize(width: 340, height: tile + 2 * padding)
    let rows: [[Int]]
    let size: CGSize

    init(count: Int, switcher: Bool, available: CGFloat) {
      let edge = 2 * Self.padding - Self.spacing
      let extra: CGFloat = switcher ? Self.pitch : 0
      let columns = max(1, min(count, Int((min(available, 640) - edge - extra) / Self.pitch)))
      rows = stride(from: 0, to: count, by: columns).map {
        Array($0..<min(count, $0 + columns))
      }
      size = CGSize(
        width: CGFloat(columns) * Self.pitch + edge + extra,
        height: CGFloat(min(2, max(1, rows.count))) * Self.pitch + edge)
    }
  }

  static let columns = 5
  static let width: CGFloat = 420
  static let tile = CGSize(width: 74, height: 64)
  static let gap: CGFloat = 6
  static let title: CGFloat = 22
  static let footer: CGFloat = 30
  static let inset: CGFloat = 12
  static let empty: CGFloat = 96
  static let field: CGFloat = 30
  static let row: CGFloat = 36

  /// 搜索时的高：搜索框 + 结果几行（至少留一行放提示）+ 底下一行
  static func searchHeight(rows: Int) -> CGFloat {
    inset * 2 + field + 6 + CGFloat(max(rows, 1)) * row + footer
  }

  /// 高：每组一个标题 + 几行格子，底下一行说明；没有图标时只一块空状态
  static func height(itemsPerGroup: [Int]) -> CGFloat {
    let groups = itemsPerGroup.filter { $0 > 0 }
    guard !groups.isEmpty else { return inset * 2 + empty }
    let rows = groups.map { ($0 + columns - 1) / columns }
    let tiles = rows.map { CGFloat($0) * tile.height + CGFloat(max(0, $0 - 1)) * gap }
    return inset * 2 + CGFloat(groups.count) * title + tiles.reduce(0, +)
      + CGFloat(groups.count - 1) * 8 + footer
  }
}

struct MenuBarPanelView: View {
  let model: MenuBarPanelModel

  var body: some View {
    Group {
      if model.compact && model.query == nil && !model.groups.isEmpty {
        compactStrip
      } else if model.compact && model.query == nil {
        compactEmpty
      } else {
        grid
      }
    }
    .frame(width: model.size.width, height: model.size.height)
    .background(MenuBarPanelKeys(model: model))
  }

  private var switcher: some View {
    let back = model.scope == .alwaysHidden
    let label = back ? Text("返回收起的图标") : Text("查看始终隐藏的图标")
    return Button(action: model.onSwitch) {
      Image(systemName: back ? "chevron.left" : "ellipsis")
        .font(.system(size: 13, weight: .semibold))
        .frame(width: 28, height: 28).contentShape(Rectangle())
    }
    .buttonStyle(.borderless)
    .help(label)
    .accessibilityLabel(label)
  }

  private var compactStrip: some View {
    let items = model.flat
    let starts = Set(model.groups.dropFirst().compactMap { $0.items.first?.id })
    let rows = model.strip.rows
    let spacing = MenuBarPanelLayout.Strip.spacing
    return HStack(spacing: spacing) {
      scrolling(rows.count > 2) {
        VStack(alignment: .leading, spacing: spacing) {
          ForEach(rows, id: \.self) { row in
            HStack(spacing: spacing) {
              ForEach(row, id: \.self) { index in
                let item = items[index]
                tile(item)
                  .overlay(alignment: .leading) {
                    if starts.contains(item.id) && index != row.first {
                      Rectangle().fill(Color(nsColor: .separatorColor)).frame(width: 1, height: 16)
                        .offset(x: -1.5).allowsHitTesting(false)
                    }
                  }
                  .id(item.id)
              }
            }
          }
        }
      }
      if model.canSwitch { switcher.frame(width: MenuBarPanelLayout.Strip.tile) }
    }
    .padding(MenuBarPanelLayout.Strip.padding)
  }

  /// 横条模式下什么都没有：一行，和有图标时一样高（正在读、要授权、没有收起的图标三种）
  private var compactEmpty: some View {
    HStack(spacing: 8) {
      switch model.emptyState {
      case .loading:
        ProgressView().controlSize(.mini)
        Text("正在读菜单栏…").foregroundStyle(.secondary)
      case .needsAccess:
        Text("授权辅助功能后再试").foregroundStyle(.secondary)
        link("打开辅助功能设置")
      case .noItems:
        Text(model.scope == .alwaysHidden ? "没有始终隐藏的图标" : "没有收起的图标")
          .foregroundStyle(.secondary)
        link("在设置里挑要收起的 App…")
      }
      Spacer(minLength: 0)
      if model.canSwitch { switcher }
    }
    .font(.system(size: Style.FontSize.caption))
    .lineLimit(1)
    .truncationMode(.tail)
    .padding(.leading, 10)
    .padding(.trailing, MenuBarPanelLayout.Strip.padding)
  }

  /// 文字按钮：不用 .buttonStyle(.link)（系统链接蓝、不跟强调色），mac-whisker §3「颜色」
  private func link(_ title: LocalizedStringResource) -> some View {
    Button {
      model.onSettings()
    } label: {
      Text(title)
    }
    .buttonStyle(.plain)
    .foregroundStyle(Style.brandInk)
    .pointerStyle(.link)
  }

  @ViewBuilder private func scrolling<Content: View>(
    _ enabled: Bool, @ViewBuilder content: @escaping () -> Content
  ) -> some View {
    if enabled {
      ScrollViewReader { proxy in
        ScrollView { content().frame(maxWidth: .infinity, alignment: .leading) }
          .scrollIndicators(.hidden)
          .onChange(of: model.selection) { _, id in
            if let id { proxy.scrollTo(id) }
          }
      }
    } else {
      content()
    }
  }

  private func tile(_ item: MenuBarPanelModel.Item) -> some View {
    MenuBarPanelTile(
      item: item, selected: model.selection == item.id, compact: model.compact,
      hints: !model.compact || model.selection != nil, open: { model.onOpen(item, $0) },
      manage: { model.onManage(item, $0) })
  }

  private var grid: some View {
    VStack(alignment: .leading, spacing: 0) {
      if let query = model.query {
        searching(query)
      } else if model.groups.isEmpty {
        empty
      } else {
        scrolling(model.size.height >= 480) {
          VStack(alignment: .leading, spacing: 8) {
            ForEach(model.groups) { group in
              VStack(alignment: .leading, spacing: 0) {
                Text(verbatim: group.title)
                  .lineLimit(1).truncationMode(.tail)
                  .help(Text(verbatim: group.title))
                  .font(.system(size: Style.FontSize.caption, weight: .semibold))
                  .foregroundStyle(.secondary)
                  .frame(height: MenuBarPanelLayout.title, alignment: .leading)
                LazyVGrid(
                  columns: Array(
                    repeating: GridItem(
                      .fixed(MenuBarPanelLayout.tile.width), spacing: MenuBarPanelLayout.gap),
                    count: MenuBarPanelLayout.columns),
                  alignment: .leading, spacing: MenuBarPanelLayout.gap
                ) {
                  ForEach(group.items) { item in
                    tile(item).id(item.id)
                  }
                }
              }
            }
          }
        }
      }
      if model.query == nil, model.groups.isEmpty, model.canSwitch {
        HStack {
          Spacer()
          switcher
        }
      }
      Spacer(minLength: 0)
      // 空着时没什么可点，不说
      if model.query != nil {
        Text("↩ 打开，Esc 退出搜索")
          .font(.system(size: Style.FontSize.caption))
          .foregroundStyle(.tertiary)
          .lineLimit(1)
          .truncationMode(.tail)
          .frame(height: MenuBarPanelLayout.footer, alignment: .bottom)
      } else if !model.groups.isEmpty {
        HStack(spacing: 4) {
          Text("点一个是它真的菜单，右键是它的右键菜单；按字母直达，/ 搜索")
            .font(.system(size: Style.FontSize.caption))
            .foregroundStyle(.tertiary)
            .lineLimit(1)
            .truncationMode(.tail)
          Spacer(minLength: 0)
          if model.canSwitch { switcher }
        }
        .frame(height: MenuBarPanelLayout.footer)
      }
    }
    .padding(MenuBarPanelLayout.inset)
    .frame(width: MenuBarPanelLayout.width)
  }

  /// 搜索：一行搜的字，下面对上的图标和记下来的菜单项（同启动器的行：App 图标、标题、上级菜单）
  private func searching(_ query: String) -> some View {
    VStack(alignment: .leading, spacing: 6) {
      HStack(spacing: 6) {
        Image(systemName: "magnifyingglass").foregroundStyle(.secondary)
        if query.isEmpty {
          Text(model.remembersMenus ? "搜索图标和打开过的菜单项" : "搜索菜单栏图标").foregroundStyle(.tertiary)
        } else {
          Text(verbatim: query).lineLimit(1).truncationMode(.head)
        }
        Spacer(minLength: 0)
      }
      .font(.system(size: Style.FontSize.body))
      .padding(.horizontal, 8)
      .frame(height: MenuBarPanelLayout.field)
      .background(
        RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
          .fill(Style.controlFill))
      if model.results.isEmpty {
        Text(query.isEmpty ? "拼音、首字母都认" : "没有匹配的结果")
          .font(.system(size: Style.FontSize.caption))
          .foregroundStyle(.secondary)
          .frame(height: MenuBarPanelLayout.row)
      } else {
        VStack(spacing: 0) {
          ForEach(model.results, id: \.id) { row in
            let symbol = model.flat.first { $0.id == row.target }?.extra?.symbol
            MenuBarPanelResult(row: row, symbol: symbol, selected: model.resultSelection == row.id)
            {
              model.onRun(row.target)
            }
          }
        }
      }
    }
  }

  private var empty: some View {
    VStack(spacing: 8) {
      switch model.emptyState {
      case .loading:
        ProgressView().controlSize(.small)
        Text("正在读菜单栏…").font(.system(size: Style.FontSize.body, weight: .medium))
      case .needsAccess:
        Image(systemName: "accessibility").font(.system(size: 22, weight: .medium)).foregroundStyle(
          .secondary)
        Text("授权辅助功能后再试").font(.system(size: Style.FontSize.body, weight: .medium))
        // 文字按钮：不用 .buttonStyle(.link)（系统链接蓝、不跟强调色），mac-whisker §3「颜色」
        Button("打开辅助功能设置") { model.onSettings() }
          .buttonStyle(.plain)
          .foregroundStyle(Style.brandInk)
          .pointerStyle(.link)
          .font(.system(size: Style.FontSize.body))
      case .noItems:
        Image(systemName: MenuBarTidy.symbol).font(.system(size: 22)).foregroundStyle(.secondary)
        Text(model.scope == .alwaysHidden ? "没有始终隐藏的图标" : "没有收起的图标")
          .font(.system(size: Style.FontSize.body, weight: .medium))
        Button("在设置里挑要收起的 App…") { model.onSettings() }
          .buttonStyle(.plain)
          .foregroundStyle(Style.brandInk)
          .pointerStyle(.link)
          .font(.system(size: Style.FontSize.body))
      }
    }
    .frame(maxWidth: .infinity)
    .frame(height: MenuBarPanelLayout.empty)
  }
}

/// 搜索结果的一行：App 图标、标题、副标题（「菜单栏图标」或「App › 上级菜单」）
private struct MenuBarPanelResult: View {
  let row: LauncherItem
  let symbol: String?
  let selected: Bool
  let run: () -> Void
  @State private var hovered = false

  var body: some View {
    Button(action: run) {
      HStack(spacing: 8) {
        if let symbol {
          MenuBarSymbol(name: symbol, size: 14).frame(width: 20, height: 20)
        } else if let path = row.payload, let icon = LauncherIcons.icon(for: path) {
          Image(nsImage: icon).resizable().frame(width: 20, height: 20)
        } else {
          Image(systemName: MenuBarTidy.symbol).frame(width: 20, height: 20)
        }
        VStack(alignment: .leading, spacing: 1) {
          Text(verbatim: row.title).font(.system(size: Style.FontSize.body)).lineLimit(1)
          Text(verbatim: row.subtitle).font(.system(size: Style.FontSize.caption)).foregroundStyle(
            .secondary
          )
          .lineLimit(1).truncationMode(.middle)
        }
        Spacer(minLength: 0)
      }
      .padding(.horizontal, 8)
      .frame(height: MenuBarPanelLayout.row)
      .background(
        RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
          .fill(selected || hovered ? Style.selectedFill : .clear)
      )
      .contentShape(Rectangle())
    }
    .buttonStyle(.plain)
    .onHover { hovered = $0 }
  }
}

/// 一格：App 图标（直接画，不再垫一块底——那块底是给原来截的菜单栏图用的，2026-12-12 用户「外面两层容器」），名字，
/// 右上角的字母；选中、悬停时整格一块底
private struct MenuBarPanelTile: View {
  let item: MenuBarPanelModel.Item
  let selected: Bool
  let compact: Bool
  let hints: Bool
  let open: (Bool) -> Void
  let manage: (NSPoint) -> Void
  @State private var hovered = false

  var body: some View {
    VStack(spacing: 4) {
      MenuBarItemIcon(
        bundleID: item.bundleID, extra: item.extra,
        size: compact ? MenuBarPanelLayout.Strip.icon : 32
      )
      .overlay(alignment: .topTrailing) {
        if hints, let hint = item.hint {
          // 横条的格子挨得近（间距 2）：角标小一号、往里收，不压到旁边那格
          Text(verbatim: String(hint))
            .font(.system(size: compact ? 8 : 9, weight: .bold, design: .rounded))
            .foregroundStyle(Color(nsColor: .windowBackgroundColor))
            .padding(.horizontal, compact ? 2 : 3)
            .background(Capsule().fill(.primary.opacity(0.75)))
            .offset(x: compact ? 3 : 6, y: compact ? -3 : -5)
        }
      }
      if !compact {
        Text(verbatim: item.name)
          .font(.system(size: Style.FontSize.caption))
          .lineLimit(1)
          .truncationMode(.tail)
      }
    }
    .frame(
      width: compact ? MenuBarPanelLayout.Strip.tile : MenuBarPanelLayout.tile.width,
      height: compact ? MenuBarPanelLayout.Strip.tile : MenuBarPanelLayout.tile.height
    )
    .background(
      RoundedRectangle(
        cornerRadius: compact ? Style.Radius.control : Style.Radius.card, style: .continuous
      )
      .fill(selected || hovered ? Style.selectedFill : .clear)
    )
    .contentShape(Rectangle())
    .overlay(TileClicks(id: item.id, name: item.name, open: open, manage: manage))
    .onHover { hovered = $0 }
    .accessibilityElement(children: .ignore)
    .accessibilityLabel(Text(verbatim: item.name))
    .accessibilityAddTraits(.isButton)
    .accessibilityAction { open(false) }
    .accessibilityAction(named: Text("显示菜单")) { open(true) }
    .accessibilityAction(named: Text("管理图标")) { manage(NSEvent.mouseLocation) }
  }

  static func appIcon(_ bundle: String) -> NSImage? {
    if let running = NSRunningApplication.runningApplications(withBundleIdentifier: bundle).first?
      .icon
    {
      return running
    }
    return NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundle).map {
      NSWorkspace.shared.icon(forFile: $0.path)
    }
  }
}

/// 菜单栏上一个图标画成什么（面板的格子、搜索结果、刘海岛那一排、设置里的 App 行共用）。2026-12-19 用户：系统菜单几格
/// 都是一样的灰网格分不清——SystemUIServer、输入法这些系统进程包里没有自己的图标，系统给的是通用 App 图标。所以：
/// 认得的系统菜单画对应的符号（MenuBarItems.Extra）；输入法画当前输入法自己的菜单栏图标；没有自己图标的系统进程、
/// 后台助手画菜单栏符号；其余画 App 图标；找不到 App 的画虚线占位。不截菜单栏（2026-12-12 定的）
struct MenuBarItemIcon: View {
  let bundleID: String
  var extra: MenuBarItems.Extra?
  let size: CGFloat

  var body: some View {
    Group {
      if let symbol = extra?.symbol {
        glyph(symbol)
      } else if bundleID == "com.apple.TextInputMenuAgent" {
        if let image = MenuBarItems.InputSourceIcon.shared.image {
          Image(nsImage: image).renderingMode(.template).resizable().scaledToFit()
            .padding(size * 0.15)
        } else {
          glyph("keyboard")
        }
      } else if let url = Self.bundleURL(bundleID) {
        if Self.hasOwnIcon(url) {
          Image(nsImage: NSWorkspace.shared.icon(forFile: url.path)).resizable()
        } else {
          glyph("menubar.rectangle")
        }
      } else {
        glyph("app.dashed").foregroundStyle(.secondary)
      }
    }
    .frame(width: size, height: size)
    .accessibilityHidden(true)  // 旁边总有名字；符号自带的读法（「键盘」）会和名字对不上
  }

  private func glyph(_ symbol: String) -> some View {
    MenuBarSymbol(name: symbol, size: (size * 0.7).rounded())
  }

  private static func bundleURL(_ bundle: String) -> URL? {
    NSRunningApplication.runningApplications(withBundleIdentifier: bundle).first?.bundleURL
      ?? NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundle)
  }

  /// 包里写了自己的图标（Info.plist）；没写的系统给通用的网格图标
  private static func hasOwnIcon(_ url: URL) -> Bool {
    let info = Bundle(url: url)?.infoDictionary ?? [:]
    return ["CFBundleIconFile", "CFBundleIconName", "CFBundleIcons"].contains { info[$0] != nil }
  }
}

/// 系统菜单的符号（面板、搜索结果、刘海岛那一排、设置页三排共用）：公开的照 Image(systemName:) 画，蓝牙这几个系统私有的
/// 从系统的符号包里取、按同样的字号画（MenuBarItems.systemGlyph），取不到画公开的替身
struct MenuBarSymbol: View {
  let name: String
  let size: CGFloat

  var body: some View {
    if let image = MenuBarItems.systemGlyph(name, pointSize: size) {
      Image(nsImage: image).renderingMode(.template)
    } else {
      Image(systemName: MenuBarItems.publicSymbol(name))
        .symbolRenderingMode(.hierarchical)
        .font(.system(size: size, weight: .medium))
    }
  }
}

/// 一格上的左键、右键（SwiftUI 的点按不分左右键）
private struct TileClicks: NSViewRepresentable {
  let id: String
  let name: String
  let open: (Bool) -> Void
  let manage: (NSPoint) -> Void

  func makeNSView(context: Context) -> ClickView { ClickView() }
  func updateNSView(_ view: ClickView, context: Context) {
    if view.id != id || view.toolTip != name { view.start = nil }
    view.id = id
    view.toolTip = name
    view.open = open
    view.manage = manage
  }

  final class ClickView: NSView {
    var id: String?
    var start: NSPoint?
    var open: (Bool) -> Void = { _ in }
    var manage: (NSPoint) -> Void = { _ in }
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
    override func mouseDown(with event: NSEvent) { start = event.locationInWindow }
    override func rightMouseDown(with event: NSEvent) { start = event.locationInWindow }
    override func mouseDragged(with event: NSEvent) {
      guard let start else { return }
      let p = event.locationInWindow
      if hypot(start.x - p.x, start.y - p.y) > 4 { self.start = nil }
    }
    override func rightMouseDragged(with event: NSEvent) { mouseDragged(with: event) }
    override func rightMouseUp(with event: NSEvent) { mouseUp(with: event) }
    override func mouseUp(with event: NSEvent) {
      defer { start = nil }
      guard start != nil, bounds.contains(convert(event.locationInWindow, from: nil)) else {
        return
      }
      let right = event.type == .rightMouseUp || event.modifierFlags.contains(.control)
      if right && event.modifierFlags.contains(.option) {
        manage(NSEvent.mouseLocation)
      } else {
        open(right)
      }
    }
  }
}

/// 面板的键盘（同主界面的 KeyView：拿着第一响应者，不接鼠标）
private struct MenuBarPanelKeys: NSViewRepresentable {
  let model: MenuBarPanelModel

  func makeNSView(context: Context) -> KeyView { KeyView() }
  func updateNSView(_ view: KeyView, context: Context) { view.model = model }

  final class KeyView: NSView {
    var model: MenuBarPanelModel?

    override var acceptsFirstResponder: Bool { true }
    override func hitTest(_ point: NSPoint) -> NSView? { nil }

    override func viewDidMoveToWindow() {
      super.viewDidMoveToWindow()
      window?.initialFirstResponder = self
      window?.makeFirstResponder(self)
    }

    override func keyDown(with event: NSEvent) {
      guard let model else { return super.keyDown(with: event) }
      let modifiers = event.modifierFlags.intersection([.command, .control, .option])
      // 搜索时（第 4 批）：打的字进搜索框，空格也是字
      if model.query != nil {
        switch Int(event.keyCode) {
        case kVK_Escape: return model.cancelSearch()
        case kVK_Delete: return model.deleteBackward()
        case kVK_Return, kVK_ANSI_KeypadEnter: return model.runResult()
        case kVK_UpArrow: return model.moveResult(-1)
        case kVK_DownArrow: return model.moveResult(1)
        default:
          if modifiers.isEmpty, let text = event.characters, Self.isTyped(text) {
            return model.type(text)
          }
          return super.keyDown(with: event)
        }
      }
      // / 或 ⌘F 进搜索（按键码经 ASCII 布局认：中文标点模式下这个键打的是「、」）
      let key = HotKey.character(for: event.keyCode)?.lowercased()
      let shifted = event.modifierFlags.contains(.shift)
      if (modifiers.isEmpty && !shifted && key == "/") || (modifiers == .command && key == "f") {
        return model.startSearch()
      }
      switch Home.key(code: Int(event.keyCode), modifiers: event.modifierFlags) {
      case .cancel?: window?.cancelOperation(nil)
      case .run?: model.openSelected()
      case .move(let direction)?: model.move(direction)
      case nil:
        // 按键码经 ASCII 布局翻出字母：俄文、希腊文这类布局下也认（中文输入法本来就不经过这里）
        if let typed = Home.typed(
          HotKey.character(for: event.keyCode), modifiers: event.modifierFlags),
          let letter = typed.uppercased().first, model.open(hint: letter) == true
        {
          return
        }
        super.keyDown(with: event)
      }
    }

    /// 能打进搜索框的字：不是控制字符、方向键这类私用区
    static func isTyped(_ text: String) -> Bool {
      !text.isEmpty
        && text.unicodeScalars.allSatisfy {
          $0.value >= 0x20 && $0.value != 0x7F && !(0xF700...0xF8FF).contains($0.value)
        }
    }
  }
}
