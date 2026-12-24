// 设置 › 菜单栏收纳 第一块：三排布局（2026-12-17 全局优化 A2，用户「我发现我不会操作」，「全部按推荐」；对标 Ice 的
// Menu Bar Layout、Thaw 的 Layout：一块三排、直接拖）。「一直显示 / 收起 / 始终隐藏」三排（「始终隐藏」关着时只有前两排），
// 每排是 App 图标（一律 App 图标，不截屏，2026-12-12 用户定的；15–26 上控制中心的几格用它们的符号，同面板），拖到哪排就在哪排：
// 落下时由 MenuBarTidyTab 调 MenuBarTidy.classify——27 改名单，15–26 在真菜单栏上替用户按住 ⌘ 拖（MenuBarMover）。
// 点一格、右键一格出它的菜单（内容由 MenuBarTidyTab 给，就是原来每行「⋯」里的那些）；点一下用 NSHostingMenu 弹在指针处
// （SwiftUI 的 contextMenu 叫不出来，Menu 又会吃掉拖动）。读屏：每格是一个按钮，名字是图标名，值是在哪排，
// 「移到…」是自定义动作（拖不了的人也能改）、默认动作弹菜单，收起 / 始终隐藏里另有「往前挪」「往后挪」。
// **拖动是自己画的**（2026-12-21 用户录屏「拖动的时候图标会卡顿，松手时也是」：系统拖动指针下没有图标跟着、松手也不落位）：
// 同启动台、便签墙——一个 DragGesture，按下挪过 3 pt 才算拖，原来那格透明着留在原处（手势挂在它上面，视图不能拿掉），
// 一份拷贝抬起来跟着指针走；指针所在那排在落点空出一格、别的格子滑开（glide），松手时拷贝飞进那一格（glide）再换成真的，
// 拖出这一块就飞回原处。三排得在一个坐标系里，所以整块是表单里的一行、排与排之间自己画分隔线。
// 「收起」「始终隐藏」两排里落在哪格就排在哪（2026-12-21 用户「做收起排序」），顺序存进 Prefs.menuBarTidyOrder，面板照它排
// （MenuBarSections.reordered / ordered）。只管 Kitty 自己画的：「一直显示」那排不排、照名字——27 上合成的 ⌘-拖成了调度中心
// （MenuBarMover），Kitty 挪不了真菜单栏；拖进这排落在末尾，在这排里拖松手回原处。

import SwiftUI

/// 布局里的一格（MenuBarTidyTab.layoutItems 拼好：名字、图标、悬停提示）
struct MenuBarLayoutItem: Identifiable {
  let tile: MenuBarSections.Tile
  let name: String
  /// 15–26 上系统菜单（控制中心）的一格：用它的符号
  let symbol: String?
  let image: NSImage?
  /// 悬停提示和菜单里名字下面的几行：装在「应用程序」外面、几个图标一起收、没在运行、挂了什么条件
  let notes: [String]
  /// 角上挂一个橙点（装在「应用程序」外面，收着时总被藏）
  let warns: Bool
  var id: String { tile.id }
}

struct MenuBarTidyLayout<Menu: View>: View {
  let items: [MenuBarLayoutItem]
  /// 「始终隐藏」开着：三排
  let always: Bool
  let move: (MenuBarSections.Tile, MenuBarSections.Section) -> Void
  /// 落在收起 / 始终隐藏那排的第几格：(拖的那格, 哪一排, 那一排现在的顺序, 第几格——那排去掉拖的那格之后数)
  let reorder: (MenuBarSections.Tile, MenuBarSections.Section, [String], Int) -> Void
  @ViewBuilder let menu: (MenuBarLayoutItem) -> Menu

  @State private var drag: TileDrag?
  /// 每排（名字 + 托盘）和托盘在 layoutSpace 里的位置：拖动时找落点
  @State private var blocks: [MenuBarSections.Section: CGRect] = [:]
  @State private var trays: [MenuBarSections.Section: CGRect] = [:]
  /// 手势还按着：被系统取消（视图没了、窗口被切走）时不走 onEnded，靠它把跟手的那份收掉
  @GestureState private var pressing = false
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  private var sections: [MenuBarSections.Section] {
    always ? MenuBarSections.Section.allCases : [.shown, .hidden]
  }

  var body: some View {
    VStack(alignment: .leading, spacing: 0) {
      ForEach(Array(sections.enumerated()), id: \.element) { offset, section in
        if offset > 0 { Divider().padding(.vertical, 10) }
        row(section)
      }
    }
    .coordinateSpace(.named(layoutSpace))
    .overlay(alignment: .topLeading) { floating }
    .onChange(of: pressing) { _, now in
      // 取消了：等这一轮 onEnded 先走（它会把 landing 设上），还没落就收掉
      guard !now else { return }
      Task { @MainActor in
        if drag?.landing == false { drag = nil }
      }
    }
  }

  /// 一排的名字（读屏的值也用它）
  static func title(_ section: MenuBarSections.Section) -> LocalizedStringResource {
    switch section {
    // 刘海岛上问新图标时的按钮也叫「一直显示」（英文 Keep Shown），这里是一排的名字：显式 key 分开
    case .shown:
      LocalizedStringResource(
        "menuBarTidy.section.shown", defaultValue: "一直显示", comment: "菜单栏收纳设置页布局的一排：一直在菜单栏上的图标")
    case .hidden: MenuBarTidyTab.hiddenTitle
    case .alwaysHidden: "始终隐藏"
    }
  }

  // MARK: - 一排

  /// 名字 + 一块托盘，托盘里一格一格的图标；拖着要落进这排时托盘描一圈强调色
  private func row(_ section: MenuBarSections.Section) -> some View {
    let mine = items.filter { $0.tile.section == section }
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    let gap = gap(section)
    return VStack(alignment: .leading, spacing: 6) {
      Text(plain: Self.title(section))
        .accessibilityAddTraits(.isHeader)
      TileFlow(gap: gap) {
        ForEach(mine) { tile($0, row: mine) }
      }
      .animation(Style.Motion.glide.animation(reduced: reduceMotion), value: gap)
      .padding(MenuBarLayoutGrid.padding)
      .frame(
        maxWidth: .infinity, minHeight: MenuBarLayoutGrid.cell + 2 * MenuBarLayoutGrid.padding,
        alignment: .topLeading
      )
      .overlay {
        if mine.isEmpty && gap == nil {
          Text("拖到这里").font(.subheadline).foregroundStyle(.tertiary)
        }
      }
      .background(Style.controlFill, in: shape)
      .overlay {
        shape.strokeBorder(Style.brand, lineWidth: 2).opacity(accepts(section) ? 1 : 0)
          .allowsHitTesting(false)
      }
      .onGeometryChange(for: CGRect.self) {
        $0.frame(in: .named(layoutSpace))
      } action: {
        trays[section] = $0
      }
    }
    .padding(.vertical, 2)
    .onGeometryChange(for: CGRect.self) {
      $0.frame(in: .named(layoutSpace))
    } action: {
      blocks[section] = $0
    }
  }

  /// 系统定死的（fixed）收不了：不能拖、悬停出小锁、读屏没有「移到…」；别的格子点一下（没挪开就松手）弹菜单、挪开了就是拖
  @ViewBuilder private func tile(_ item: MenuBarLayoutItem, row: [MenuBarLayoutItem]) -> some View {
    let dragged = drag?.tile.id == item.id
    if item.tile.fixed {
      decorated(MenuBarLayoutTile(item: item, size: MenuBarLayoutGrid.cell), item, row: row)
        .onTapGesture { popUp(item) }
    } else {
      decorated(MenuBarLayoutTile(item: item, size: MenuBarLayoutGrid.cell), item, row: row)
        // 托盘让位带着 glide：原来那格当场透明（不淡出，拷贝正盖在它上面）
        .opacity(dragged ? 0 : 1)
        .transaction(value: dragged) { $0.animation = nil }
        .layoutValue(key: TileFlow.Lifted.self, value: dragged)
        .gesture(gesture(item, row: row))
    }
  }

  // MARK: - 拖动

  /// 拖着的那一格：按下时离那格左上角多远（跟手时那格不跳到指针下），原来在那排第几格，指针在哪，要落在哪
  private struct TileDrag {
    let item: MenuBarLayoutItem
    let grab: CGSize
    let from: Int
    var point: CGPoint
    var target: Target?
    /// 松手了、正飞向落点：不再跟手
    var landing = false
    var tile: MenuBarSections.Tile { item.tile }
  }

  private struct Target: Equatable {
    let section: MenuBarSections.Section
    /// 那排去掉拖的那格之后的第几格
    let index: Int
  }

  /// 按下就开始跟（minimumDistance 0，同启动台）：挪过 3 pt 才算拖；没挪开就松手 = 点了一下，弹菜单
  private func gesture(_ item: MenuBarLayoutItem, row: [MenuBarLayoutItem]) -> some Gesture {
    DragGesture(minimumDistance: 0, coordinateSpace: .named(layoutSpace))
      .updating($pressing) { _, state, _ in state = true }
      .onChanged { value in
        if drag == nil {
          guard hypot(value.translation.width, value.translation.height) >= 3,
            let from = row.firstIndex(where: { $0.id == item.id }),
            let origin = slotOrigin(item.tile.section, from)
          else { return }
          drag = TileDrag(
            item: item,
            grab: CGSize(
              width: value.startLocation.x - origin.x, height: value.startLocation.y - origin.y),
            from: from, point: value.location)
        }
        guard var current = drag, current.tile.id == item.id, !current.landing else { return }
        current.point = value.location
        current.target = target(for: current)
        drag = current
      }
      .onEnded { value in
        guard var current = drag, current.tile.id == item.id else {
          if drag == nil, hypot(value.translation.width, value.translation.height) < 3 {
            popUp(item)
          }
          return
        }
        guard !current.landing else { return }
        // 拖出这一块：回原处
        let target = current.target ?? Target(section: current.tile.section, index: current.from)
        guard let origin = slotOrigin(target.section, target.index) else {
          drag = nil
          return
        }
        current.target = target
        current.landing = true
        drag = current
        withAnimation(Style.Motion.glide.animation(reduced: reduceMotion)) {
          drag?.point = CGPoint(x: origin.x + current.grab.width, y: origin.y + current.grab.height)
        } completion: {
          land(current)
        }
      }
  }

  /// 拷贝落进那一格了：换成真的（不带动画，不然真的那格会再淡入一次）
  private func land(_ landed: TileDrag) {
    var transaction = Transaction()
    transaction.disablesAnimations = true
    withTransaction(transaction) {
      if let target = landed.target {
        let tile = landed.tile
        if target.section == .shown {
          if tile.section != .shown { move(tile, .shown) }
        } else if target.section != tile.section || target.index != landed.from {
          reorder(tile, target.section, ids(target.section), target.index)
        }
      }
      drag = nil
    }
  }

  /// 指针（拖着那格的中心）在哪排、落在第几格；不在任何一排上是 nil（松手回原处）。「一直显示」不排：
  /// 从别排拖进来落在末尾，自己那排里拖着停在原处
  private func target(for drag: TileDrag) -> Target? {
    let half = MenuBarLayoutGrid.cell / 2
    let center = CGPoint(
      x: drag.point.x - drag.grab.width + half, y: drag.point.y - drag.grab.height + half)
    guard
      let section = sections.first(where: {
        blocks[$0]?.insetBy(dx: 0, dy: -10).contains(center) == true
      }),
      let tray = trays[section]
    else { return nil }
    let count = items.count { $0.tile.section == section && $0.id != drag.tile.id }
    if section == .shown {
      return Target(section: .shown, index: drag.tile.section == .shown ? drag.from : count)
    }
    let pad = MenuBarLayoutGrid.padding
    return Target(
      section: section,
      index: MenuBarLayoutGrid.slot(
        at: CGPoint(x: center.x - tray.minX - pad, y: center.y - tray.minY - pad),
        columns: MenuBarLayoutGrid.columns(width: tray.width - 2 * pad), count: count))
  }

  /// 那排第 slot 格的左上角（layoutSpace 里）
  private func slotOrigin(_ section: MenuBarSections.Section, _ slot: Int) -> CGPoint? {
    guard let tray = trays[section] else { return nil }
    let pad = MenuBarLayoutGrid.padding
    let offset = MenuBarLayoutGrid.origin(
      slot, columns: MenuBarLayoutGrid.columns(width: tray.width - 2 * pad))
    return CGPoint(x: tray.minX + pad + offset.x, y: tray.minY + pad + offset.y)
  }

  /// 这排空出哪一格：拖着要落进来的那格；拖出了这一块，原来那排空着原处（松手飞回去）
  private func gap(_ section: MenuBarSections.Section) -> Int? {
    guard let drag else { return nil }
    guard let target = drag.target else { return drag.tile.section == section ? drag.from : nil }
    return target.section == section ? target.index : nil
  }

  /// 松手会改东西的那排描圈：「一直显示」里拖回原处不描
  private func accepts(_ section: MenuBarSections.Section) -> Bool {
    guard let drag, drag.target?.section == section else { return false }
    return !(section == .shown && drag.tile.section == .shown)
  }

  private func ids(_ section: MenuBarSections.Section) -> [String] {
    items.filter { $0.tile.section == section }.map(\.id)
  }

  /// 跟着指针的那份：抬起来一点、带影子，落下时缩回去
  @ViewBuilder private var floating: some View {
    if let drag {
      MenuBarLayoutTile(item: drag.item, size: MenuBarLayoutGrid.cell)
        .scaleEffect(drag.landing || reduceMotion ? 1 : 1.12)
        .shadow(color: .black.opacity(drag.landing ? 0 : 0.25), radius: 6, y: 3)
        .offset(x: drag.point.x - drag.grab.width, y: drag.point.y - drag.grab.height)
        .allowsHitTesting(false)
        .accessibilityHidden(true)
    }
  }

  // MARK: - 每格的菜单和读屏

  private func decorated(
    _ content: some View, _ item: MenuBarLayoutItem, row: [MenuBarLayoutItem]
  ) -> some View {
    let position = row.firstIndex { $0.id == item.id }
    let section = item.tile.section
    return
      content
      .contextMenu { menu(item) }
      .help(Text(verbatim: ([item.name] + item.notes).joined(separator: "\n")))
      .accessibilityElement(children: .ignore)
      .accessibilityLabel(Text(verbatim: item.name))
      .accessibilityValue(Text(plain: Self.title(section)))
      .accessibilityHint(Text(verbatim: item.notes.joined(separator: "，")))
      .accessibilityAddTraits(.isButton)
      .accessibilityAction { popUp(item) }
      // 读屏的「移到…」：另外两排（「始终隐藏」关着时那一项是「开启并移到始终隐藏」，同面板和菜单）
      .accessibilityActions {
        ForEach(
          MenuBarSections.Section.allCases.filter { !item.tile.fixed && $0 != section },
          id: \.self
        ) {
          target in
          Button {
            move(item.tile, target)
          } label: {
            Text(plain: MenuBarSections.moveTitle(target, always: always))
          }
        }
        // 收起 / 始终隐藏那两排里排顺序（拖不了的人也能排）
        if section != .shown, let position {
          if position > 0 {
            Button("往前挪") { shift(item.tile, to: position - 1, row: row) }
          }
          if position < row.count - 1 {
            Button("往后挪") { shift(item.tile, to: position + 1, row: row) }
          }
        }
      }
  }

  /// 读屏的「往前挪」「往后挪」：别的格子滑开（glide）
  private func shift(_ tile: MenuBarSections.Tile, to index: Int, row: [MenuBarLayoutItem]) {
    withAnimation(Style.Motion.glide.animation(reduced: reduceMotion)) {
      reorder(tile, tile.section, row.map(\.id), index)
    }
  }

  /// 点一下：在指针处弹出和右键同一份菜单
  private func popUp(_ item: MenuBarLayoutItem) {
    NSHostingMenu(rootView: Group { menu(item) })
      .popUp(positioning: nil, at: NSEvent.mouseLocation, in: nil)
  }
}

/// 布局托盘里的格子怎么排（纯算术：托盘的 TileFlow 和拖动时找落点用同一份）：一格 30 pt、间隔 4 pt，托盘四周留 5 pt
nonisolated enum MenuBarLayoutGrid {
  static let cell: CGFloat = 30
  static let spacing: CGFloat = 4
  static let padding: CGFloat = 5
  static var step: CGFloat { cell + spacing }

  /// 这么宽（托盘去掉四周留白）一行放几格
  static func columns(width: CGFloat) -> Int {
    max(1, Int(((width + spacing) / step).rounded(.down)))
  }

  /// 第 slot 格的左上角（相对托盘去掉留白的那块）
  static func origin(_ slot: Int, columns: Int) -> CGPoint {
    CGPoint(x: CGFloat(slot % columns) * step, y: CGFloat(slot / columns) * step)
  }

  /// count 格排成几行有多高（空的按一行）
  static func height(_ count: Int, columns: Int) -> CGFloat {
    CGFloat(max(1, (count + columns - 1) / columns)) * step - spacing
  }

  /// 拖着那格的中心在 point（相对托盘去掉留白的那块）时落在第几格（0...count）：按离它最近的格缝算，
  /// 只看位置、不看现在空着哪格——空格挪过去以后指针还在同一处，不会在两格之间来回跳
  static func slot(at point: CGPoint, columns: Int, count: Int) -> Int {
    let line = max(0, Int((point.y / step).rounded(.down)))
    let column = min(max(Int((point.x / step).rounded()), 0), columns)
    return min(line * columns + column, count)
  }
}

/// 托盘：一格一格排、排满换行；gap 处空一格（拖着的那格要落在这）；拖着的那格本身（Lifted）不占格——它透明着留在
/// 托盘里（放在空格上），拖动手势挂在它上面，视图拿掉手势就断了
private struct TileFlow: Layout {
  var gap: Int?

  struct Lifted: LayoutValueKey {
    static let defaultValue = false
  }

  func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
    let slots = slots(subviews)
    let width =
      proposal.width ?? CGFloat(max(slots, 1)) * MenuBarLayoutGrid.step - MenuBarLayoutGrid.spacing
    return CGSize(
      width: width,
      height: MenuBarLayoutGrid.height(slots, columns: MenuBarLayoutGrid.columns(width: width)))
  }

  func placeSubviews(
    in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()
  ) {
    let columns = MenuBarLayoutGrid.columns(width: bounds.width)
    let size = ProposedViewSize(width: MenuBarLayoutGrid.cell, height: MenuBarLayoutGrid.cell)
    var slot = 0
    for subview in subviews {
      if subview[Lifted.self] {
        // 透明着，放在空出来的那格（刚拿起时就是它原来那格，不挪）
        let origin = MenuBarLayoutGrid.origin(gap ?? 0, columns: columns)
        subview.place(
          at: CGPoint(x: bounds.minX + origin.x, y: bounds.minY + origin.y), proposal: size)
        continue
      }
      if slot == gap { slot += 1 }
      let origin = MenuBarLayoutGrid.origin(slot, columns: columns)
      subview.place(
        at: CGPoint(x: bounds.minX + origin.x, y: bounds.minY + origin.y), proposal: size)
      slot += 1
    }
  }

  /// 占几格：不算拖着的那格，算上空出来的那格
  private func slots(_ subviews: Subviews) -> Int {
    subviews.count { !$0[Lifted.self] } + (gap == nil ? 0 : 1)
  }
}

nonisolated private let layoutSpace = "menuBarTidyLayout"

/// 一格：App 图标（系统菜单是符号），悬停时一块底、系统定死的角上再出一把小锁（2026-12-24 用户「系统禁用拖动的话我们也要禁用，
/// hover 的时候应该有个标识」）；名单里没在运行的半透明，装在「应用程序」外面的角上一个橙点
private struct MenuBarLayoutTile: View {
  let item: MenuBarLayoutItem
  let size: CGFloat
  @State private var hovered = false

  var body: some View {
    Group {
      if let symbol = item.symbol {
        MenuBarSymbol(name: symbol, size: 15)
      } else if let image = item.image {
        // 输入法的图标是模板图（跟着深浅色走、缩一圈和旁边的系统符号一样大），App 图标原样
        Image(nsImage: image).renderingMode(image.isTemplate ? .template : .original).resizable()
          .scaledToFit().padding(image.isTemplate ? 3 : 0)
      } else {
        Image(systemName: "app.dashed").font(.system(size: 18)).foregroundStyle(.secondary)
      }
    }
    .frame(width: 22, height: 22)
    .opacity(item.tile.absent ? 0.45 : 1)
    .frame(width: size, height: size)
    .background(
      RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
        .fill(hovered ? Style.hoverFill : .clear)
    )
    .overlay(alignment: .topTrailing) {
      if item.warns {
        Circle().fill(.orange).frame(width: 7, height: 7).offset(x: -2, y: 2)
      }
    }
    .overlay(alignment: .bottomTrailing) {
      if item.tile.fixed && hovered {
        Image(systemName: "lock.fill").font(.system(size: 8, weight: .semibold))
          .foregroundStyle(.secondary).padding(1)
      }
    }
    .contentShape(Rectangle())
    .onHover { hovered = $0 }
  }
}
