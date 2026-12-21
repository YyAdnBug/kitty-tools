// 设置 › 菜单栏收纳 第一块：三排布局（2026-12-17 全局优化 A2，用户「我发现我不会操作」，「全部按推荐」；对标 Ice 的
// Menu Bar Layout、Thaw 的 Layout：一块三排、直接拖）。「一直显示 / 收起 / 始终隐藏」三排（「始终隐藏」关着时只有前两排），
// 每排是 App 图标（一律 App 图标，不截屏，2026-12-12 用户定的；15–26 上控制中心的几格用它们的符号，同面板），拖到哪排就在哪排：
// 落下时由 MenuBarTidyTab 调 MenuBarTidy.classify——27 改名单，15–26 在真菜单栏上替用户按住 ⌘ 拖（MenuBarMover）。
// 点一格、右键一格出它的菜单（内容由 MenuBarTidyTab 给，就是原来每行「⋯」里的那些）；点一下用 NSHostingMenu 弹在指针处
// （SwiftUI 的 contextMenu 叫不出来，Menu 又会吃掉拖动）。读屏：每格是一个按钮，名字是图标名，值是在哪排，
// 「移到…」是自定义动作（拖不了的人也能改）、默认动作弹菜单。拖动只用 SwiftUI 的 draggable / dropDestination，内容是格子的
// iconKey 字符串，落下时只认这一块里有的格子（从别处拖进来的字不算）；拖回自己那一排不动、但算接住（不让拖着的图滑回去）。
// 「收起」「始终隐藏」两排里拖到一格上 = 占它的位置（2026-12-21 用户「做收起排序」）：每格自己接放下、描一圈强调色，
// 顺序存进 Prefs.menuBarTidyOrder，面板照它排（MenuBarSections.reordered / ordered）。只管 Kitty 自己画的：「一直显示」那排
// 不排、照名字——27 上合成的 ⌘-拖成了调度中心（MenuBarMover），Kitty 挪不了真菜单栏。读屏多「往前挪」「往后挪」。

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
  /// 拖到收起 / 始终隐藏那排的一格上：(拖的那格, 落在哪一格上, 那一排现在的顺序)
  let reorder: (MenuBarSections.Tile, MenuBarSections.Tile, [String]) -> Void
  @ViewBuilder let menu: (MenuBarLayoutItem) -> Menu

  var body: some View {
    ForEach(always ? MenuBarSections.Section.allCases : [.shown, .hidden], id: \.self) { section in
      MenuBarLayoutRow(
        section: section, always: always, items: items, move: move, reorder: reorder, menu: menu)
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
}

/// 一排：名字 + 一块托盘，托盘里一格一格的图标；拖进来时托盘描一圈强调色
private struct MenuBarLayoutRow<Menu: View>: View {
  let section: MenuBarSections.Section
  let always: Bool
  /// 全部格子（落下时按 id 找拖进来的是哪一格）
  let items: [MenuBarLayoutItem]
  let move: (MenuBarSections.Tile, MenuBarSections.Section) -> Void
  let reorder: (MenuBarSections.Tile, MenuBarSections.Tile, [String]) -> Void
  let menu: (MenuBarLayoutItem) -> Menu
  @State private var targeted = false
  /// 拖着停在这一格上（收起 / 始终隐藏那两排）
  @State private var targetedTile: String?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  private static var cell: CGFloat { 30 }

  var body: some View {
    let mine = items.filter { $0.tile.section == section }
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    VStack(alignment: .leading, spacing: 6) {
      Text(plain: MenuBarTidyLayout<Menu>.title(section))
        .accessibilityAddTraits(.isHeader)
      LazyVGrid(
        columns: [GridItem(.adaptive(minimum: Self.cell, maximum: Self.cell), spacing: 4)],
        alignment: .leading, spacing: 4
      ) {
        ForEach(mine) { tile($0, row: mine) }
      }
      .padding(5)
      .frame(maxWidth: .infinity, minHeight: Self.cell + 10, alignment: .topLeading)
      .overlay {
        if mine.isEmpty {
          Text("拖到这里").font(.subheadline).foregroundStyle(.tertiary)
        }
      }
      .background(Style.controlFill, in: shape)
      .overlay {
        shape.strokeBorder(Style.brand, lineWidth: 2).opacity(targeted ? 1 : 0)
          .allowsHitTesting(false)
      }
    }
    .padding(.vertical, 2)
    .dropDestination(for: String.self) { ids, _ in
      guard let id = ids.first, let item = items.first(where: { $0.id == id }), !item.tile.fixed
      else { return false }
      // 拖回自己这一排也算接住、什么都不动：返回 false 的话系统让拖着的图慢慢滑回原处，松手时看着像卡了一下（2026-12-21 用户）
      if item.tile.section != section { move(item.tile, section) }
      return true
    } isTargeted: {
      targeted = $0
    }
  }

  /// 27 的系统图标（fixed）收不了：不能拖、读屏没有「移到…」
  @ViewBuilder private func tile(_ item: MenuBarLayoutItem, row: [MenuBarLayoutItem]) -> some View {
    if item.tile.fixed {
      decorated(MenuBarLayoutTile(item: item, size: Self.cell), item, row: row)
    } else if section == .shown {
      decorated(
        MenuBarLayoutTile(item: item, size: Self.cell).draggable(item.id) {
          MenuBarLayoutTile(item: item, size: Self.cell)
        }, item, row: row)
    } else {
      decorated(
        MenuBarLayoutTile(item: item, size: Self.cell, targeted: targetedTile == item.id)
          .draggable(item.id) {
            MenuBarLayoutTile(item: item, size: Self.cell)
          }
          .dropDestination(for: String.self) { ids, _ in
            guard let id = ids.first, let dragged = items.first(where: { $0.id == id }),
              !dragged.tile.fixed
            else { return false }
            place(dragged.tile, onto: item.tile, row: row)
            return true
          } isTargeted: { inside in
            if inside {
              targetedTile = item.id
            } else if targetedTile == item.id {
              targetedTile = nil
            }
          },
        item, row: row)
    }
  }

  /// 落在 target 上：换排的先换排，再占它的位置；其余格子挪开走 glide（同指针驱动的位移）
  private func place(
    _ tile: MenuBarSections.Tile, onto target: MenuBarSections.Tile, row: [MenuBarLayoutItem]
  ) {
    withAnimation(Style.Motion.glide.animation(reduced: reduceMotion)) {
      reorder(tile, target, row.map(\.id))
    }
  }

  private func decorated(
    _ content: some View, _ item: MenuBarLayoutItem, row: [MenuBarLayoutItem]
  ) -> some View {
    let position = row.firstIndex { $0.id == item.id }
    return
      content
      .onTapGesture { popUp(item) }
      .contextMenu { menu(item) }
      .help(Text(verbatim: ([item.name] + item.notes).joined(separator: "\n")))
      .accessibilityElement(children: .ignore)
      .accessibilityLabel(Text(verbatim: item.name))
      .accessibilityValue(Text(plain: MenuBarTidyLayout<Menu>.title(section)))
      .accessibilityHint(Text(verbatim: item.notes.joined(separator: "，")))
      .accessibilityAddTraits(.isButton)
      .accessibilityAction { popUp(item) }
      // 读屏的「移到…」：另外两排（「始终隐藏」关着时那一项是「开启并移到始终隐藏」，同面板和菜单）
      .accessibilityActions {
        ForEach(
          MenuBarSections.Section.allCases.filter { !item.tile.fixed && $0 != item.tile.section },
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
            Button("往前挪") { place(item.tile, onto: row[position - 1].tile, row: row) }
          }
          if position < row.count - 1 {
            Button("往后挪") { place(item.tile, onto: row[position + 1].tile, row: row) }
          }
        }
      }
  }

  /// 点一下：在指针处弹出和右键同一份菜单
  private func popUp(_ item: MenuBarLayoutItem) {
    NSHostingMenu(rootView: Group { menu(item) })
      .popUp(positioning: nil, at: NSEvent.mouseLocation, in: nil)
  }
}

/// 一格：App 图标（系统菜单是符号），悬停时一块底；名单里没在运行的半透明，装在「应用程序」外面的角上一个橙点
private struct MenuBarLayoutTile: View {
  let item: MenuBarLayoutItem
  let size: CGFloat
  /// 拖着停在它上面：松手会占它的位置
  var targeted = false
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
    .overlay {
      RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
        .strokeBorder(Style.brand, lineWidth: 2).opacity(targeted ? 1 : 0)
        .allowsHitTesting(false)
    }
    .overlay(alignment: .topTrailing) {
      if item.warns {
        Circle().fill(.orange).frame(width: 7, height: 7).offset(x: -2, y: 2)
      }
    }
    .contentShape(Rectangle())
    .onHover { hovered = $0 }
  }
}
