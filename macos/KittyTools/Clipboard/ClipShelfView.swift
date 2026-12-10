// 剪贴板面板的卡片样式根视图（issue #88，2026-12-10；设置 › 剪贴板「面板样式」选「卡片」时用，AppDelegate.shelfPanel）：
// 鼠标所在屏底部横跨整块屏的一条（OverlayPanel bottomSpanning，从底边升起），顶栏 52 = 左边条数 / 提示 / 多选动词
// （ClipBarStatus，同列表的底栏左半）｜ 居中的搜索框（放大镜 + 粉色筛选标签 + 输入框，胶囊底）｜ 右边 粘贴 ↩ · 操作 ⌘K ｜
// 齿轮 图钉（ClipBarControls）；下面一排等宽的卡（ClipCard），从左到右按复制时间新→旧，置顶的在最前、和后面隔一道竖线。
// 只画可见区附近的卡（卡等宽，第 i 张就在 i × stride，不用前缀和）：滚动位置按卡宽分段，段变了才重画，前后各多画 2 张
// （同竖排的 ListWindow；不用 LazyHStack，理由同 mac-whisker §8）。竖着拨鼠标滚轮也横着走（ShelfScroll）。
// 状态和操作都在 ClipboardPanelModel（和列表同一个）。规格在 PLAN §10「剪贴板置顶和卡片样式」、
// research/clip-shelf-2026-11-24/SPEC.md。

import AppKit
import SwiftUI

struct ClipShelfView: View {
  @Bindable var model: ClipboardPanelModel
  @State private var trusted = Permissions.isAccessibilityTrusted
  /// 这次呼出的时刻：卡上「多久前」按它刷新（同列表）
  @State private var shownAt = Date.now
  @State private var heldKeys: EventModifiers = []
  /// 按住超过 150 ms 才算「按住」（同列表）：⌘ 亮出 ⌘1–9 键帽，⌘ / ⌥ 把左边换成对应的替代动作
  @State private var shownKeys: EventModifiers = []
  /// 多选「收藏夹…」按钮的左缘（面板坐标）
  @State private var groupsButtonX: CGFloat = 0
  /// 面板多宽（顶栏中间那一组按它分：搜索框多宽、几个收藏夹标签摆得下）
  @State private var panelWidth: CGFloat = 1454
  /// 顶栏左边（条数 / 提示 / 多选动词）、右边（粘贴 · 操作 · 齿轮 图钉）、中间那一组实际多宽：中间那组照两边剩下的分，
  /// 正中放不下时往空的那边挪（英文的多选动词比中文宽一倍）
  @State private var leftWidth: CGFloat = 120
  @State private var rightWidth: CGFloat = 260
  @State private var middleWidth: CGFloat = 0
  /// 搜索框的左缘（面板坐标）：Tab 筛选面板从它下面落下来
  @State private var searchX: CGFloat = 0
  /// 开着的对话框多高（连外边距）：面板往上长这么多。记着是哪个对话框量的：换了一个（高的换矮的）先按 0 算，
  /// 量出来再长，不先长到上一个的高再缩回
  @State private var dialogHeight: (id: String, height: CGFloat)?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  static let barHeight: CGFloat = 52
  /// 卡片那一排上下的空：选中圈（外扩 5）要露得出来
  static let stripPadding: CGFloat = 9
  /// 整块面板的高：顶栏 + 一排卡
  static let height: CGFloat = barHeight + ClipCard.height + stripPadding * 2
  /// 搜索框（胶囊）最窄 / 最宽：顶栏中间放不下时先收收藏夹标签，再让搜索框
  static let searchWidths: ClosedRange<CGFloat> = 260...440
  /// 中间那一组最窄多宽（最窄的搜索框 + 收成一个的标签按钮）：左边的状态最多让到给它留下这么多
  static let middleMin: CGFloat = 160 + 86
  /// 中间那一组和两边至少隔多远
  static let gutter: CGFloat = 16
  /// 「更多 ▾」那一格多宽、标签那一组的内边距、搜索框和标签之间的空
  static let moreWidth: CGFloat = 70
  static let segmentPadding: CGFloat = 6
  /// 标签之间的空
  static let tabSpacing: CGFloat = 2
  static let middleGap: CGFloat = 10
  nonisolated static let space = "clipShelf"

  var body: some View {
    let items = model.visibleItems
    let measured = dialogHeight.flatMap { $0.id == model.dialog?.id ? $0.height : nil } ?? 0
    let dialog = Self.dialogLayout(card: measured, limit: model.shelfHeightLimit)
    VStack(spacing: 0) {
      topBar(count: items.count)
      if items.isEmpty {
        ClipEmptyState(model: model)
          .frame(maxWidth: .infinity, maxHeight: .infinity)
      } else {
        ClipShelfStrip(
          model: model, items: items,
          topped: model.showsHistory ? items.prefix { $0.isTopped }.count : 0,
          showsShortcut: shownKeys.contains(.command), shownAt: shownAt
        )
        .equatable()
      }
    }
    .frame(height: Self.height)
    .overlay { menus }
    // 开对话框时面板往上长（#88 K2）：这一条贴底不动，长出来的那块在上面放对话框
    .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .bottom)
    .overlay(alignment: .bottom) {
      DialogOverlay(
        model: model, cardWidth: ClipboardPanelView.width, above: dialog.above,
        onCardHeight: { height in
          if let id = model.dialog?.id { dialogHeight = (id, height) }
        })
    }
    .onChange(of: Self.height + (model.dialog == nil ? 0 : dialog.room), initial: true) {
      _, height in model.resizeShelf(height)
    }
    .animation(
      Style.Motion.snap.animation(reduced: reduceMotion) ?? .easeOut(duration: Style.fadeIn),
      value: model.palette
    )
    .onModifierKeysChanged(mask: [.command, .option]) { _, keys in heldKeys = keys }
    .task(id: heldKeys) {
      shownKeys.formIntersection(heldKeys)
      try? await Task.sleep(for: .milliseconds(150))
      if !Task.isCancelled { shownKeys = heldKeys }
    }
    // 新条目进来（同列表）：没在浏览就回到第一张、按来源的筛选没了就清、勾选剪掉看不见的
    .onChange(
      of: ClipboardPanelView.FirstAndCount(
        id: model.store.items.first?.id, count: model.store.items.count)
    ) {
      model.itemsChanged()
    }
    .coordinateSpace(.named(Self.space))
    .onGeometryChange(for: CGFloat.self) {
      $0.size.width
    } action: {
      panelWidth = $0
    }
    .onReceive(NotificationCenter.default.publisher(for: NSWindow.didBecomeKeyNotification)) { _ in
      trusted = Permissions.isAccessibilityTrusted
      shownAt = .now
    }
  }

  /// 对话框怎么摆（纯函数，配单测）：card 是对话框的高，limit 是这一块最多能多高。放得下时面板往上长 card、
  /// 对话框贴着顶栏上沿；放不下（矮屏、高的对话框）长到 limit 为止，对话框往下压到卡上（above 变小）
  static func dialogLayout(card: CGFloat, limit: CGFloat) -> (room: CGFloat, above: CGFloat) {
    (min(card, max(0, limit - height)), min(height, max(0, limit - card)))
  }

  // MARK: 菜单

  /// Tab 筛选、⌘K、多选「收藏夹…」：从顶栏往下落在卡上（8.5 行放得下，不用长高），锚在各自的按钮下面
  @ViewBuilder private var menus: some View {
    let top = Self.barHeight - 6
    switch model.palette {
    case .filters:
      ActionMenu(
        items: model.filteredActions, selection: model.actionSelection,
        emptyText: "没有匹配的筛选", anchor: .topLeading, maxRows: 8.5,
        onHover: { model.actionSelection = $0 }, onRun: model.run
      )
      .padding(.leading, searchX)
      .padding(.top, top)
      .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
    case .actions:
      ActionMenu(
        items: model.filteredActions, selection: model.actionSelection,
        emptyText: ClipBar.actionsEmptyText(model), header: model.submenuTitle,
        onBack: model.leaveSubmenu,
        anchor: .topTrailing, maxRows: 8.5,
        onHover: { model.actionSelection = $0 }, onRun: model.run
      )
      // 右缘对着「操作 ⌘K」的键帽：右内边距 20 + 图钉 + 齿轮 + 竖线和间距
      .padding(.trailing, 86)
      .padding(.top, top)
      .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topTrailing)
    case .groups:
      ActionMenu(
        items: model.filteredActions, selection: model.actionSelection,
        emptyText: "没有匹配的收藏夹", anchor: .topLeading, maxRows: 8.5,
        onHover: { model.actionSelection = $0 }, onRun: model.run
      )
      .padding(.leading, max(groupsButtonX - 8, 12))
      .padding(.top, top)
      .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
    case nil:
      EmptyView()
    }
  }

  // MARK: 顶栏

  private func topBar(count: Int) -> some View {
    let state = ClipBar.state(model: model, count: count, shownKeys: shownKeys)
    let tabs = model.shelfTabs
    let middle = Self.middle(
      available: panelWidth - 40 - leftWidth - rightWidth - Self.gutter * 2,
      tabWidths: tabs.map { Self.tabWidth(model.title(of: $0), symbol: Self.symbol(of: $0)) },
      groups: Set(tabs.indices.filter { if case .group = tabs[$0] { true } else { false } }),
      current: tabs.firstIndex(of: model.shelfTab) ?? 0)
    return ZStack {
      HStack(spacing: 12) {
        HStack(spacing: 12) {
          Group {
            if trusted || state != "count" {
              ClipBarStatus(
                model: model, count: count, shownKeys: shownKeys, space: Self.space,
                groupsButtonX: $groupsButtonX)
            } else {
              permissionNote
            }
          }
          .transition(reduceMotion ? .opacity : AnyTransition(.blurReplace))
          .id(state)
          .disabled(model.dialog != nil && model.toast == nil)
          if state == "count" {
            UpdateBarHint { model.hidePanel() }.disabled(model.dialog != nil)
          }
        }
        .onGeometryChange(for: CGFloat.self) {
          $0.size.width
        } action: {
          leftWidth = $0
        }
        // 左边最多让到中间那一组剩最窄（再放不下先截「已选 N 条」）
        .frame(
          maxWidth: max(0, panelWidth - 40 - rightWidth - Self.gutter * 2 - Self.middleMin),
          alignment: .leading
        )
        .layoutPriority(1)
        Spacer(minLength: 0)
        HStack(spacing: 12) { ClipBarControls(model: model, count: count) }
          .onGeometryChange(for: CGFloat.self) {
            $0.size.width
          } action: {
            rightWidth = $0
          }
      }
      .animation(Style.Motion.settle.animation(reduced: reduceMotion), value: state)
      .font(.system(size: 12))
      .foregroundStyle(.secondary)
      .buttonStyle(.plain)
      .padding(.horizontal, 20)
      HStack(spacing: Self.middleGap) {
        searchField.frame(width: middle.search)
        if !tabs.isEmpty {
          segment(tabs, shown: middle.shown, more: middle.more)
        }
      }
      .onGeometryChange(for: CGFloat.self) {
        $0.size.width
      } action: {
        middleWidth = $0
      }
      .offset(
        x: Self.middleShift(
          panel: panelWidth, left: leftWidth, right: rightWidth, middle: middleWidth))
    }
    .frame(height: Self.barHeight)
  }

  /// 中间那一组往哪挪（纯函数，配单测）：放在正中；正中会压到左边 / 右边时挪到挨着它（两边各留 gutter），
  /// 两边都压到时贴左边
  static func middleShift(panel: CGFloat, left: CGFloat, right: CGFloat, middle: CGFloat)
    -> CGFloat
  {
    let centered = (panel - middle) / 2
    let minX = 20 + left + gutter
    let maxX = panel - 20 - right - gutter - middle
    return max(min(centered, maxX), minX) - centered
  }

  /// 顶栏中间那一组怎么分（纯函数，配单测；#88 S1）：标签先全摆，搜索框放不到最窄时从后往前把收藏夹收进「更多 ▾」；
  /// 收藏夹都收了还放不下（窄屏上多选时左边一排动词），整组收成一个写着当前标签的「全部 ▾」（shown 空、more true）；
  /// 剩下的给搜索框（最宽 440，最窄 160）。groups：哪几个标签是收藏夹（能单独收）
  /// current：整组收起时按钮上那个标签的宽（按钮上写它的名字）
  static func middle(
    available: CGFloat, tabWidths: [CGFloat], groups: Set<Int>, current: Int = 0
  ) -> (search: CGFloat, shown: [Int], more: Bool) {
    guard !tabWidths.isEmpty else {
      return (min(searchWidths.upperBound, max(160, available)), [], false)
    }
    var shown = Array(tabWidths.indices)
    var more = false
    func segment() -> CGFloat {
      // 整组收起时那个按钮写的是当前标签的名字，比「更多」宽（英文 Favorites、长的收藏夹名）
      let button = shown.isEmpty ? max(moreWidth, tabWidths[current]) : more ? moreWidth : 0
      let cells = shown.count + (more ? 1 : 0)
      return shown.reduce(segmentPadding) { $0 + tabWidths[$1] } + button
        + CGFloat(max(cells - 1, 0)) * tabSpacing + middleGap
    }
    while available - segment() < searchWidths.lowerBound,
      let drop = shown.last(where: groups.contains)
    {
      shown.removeAll { $0 == drop }
      more = true
    }
    if available - segment() < searchWidths.lowerBound {
      shown = []
      more = true
    }
    return (min(searchWidths.upperBound, max(160, available - segment())), shown, more)
  }

  /// 一个标签多宽：图标 13 + 间距 5 + 字（13 semibold，收藏夹名最多 120）+ 左右各 11
  static func tabWidth(_ title: String, symbol: String) -> CGFloat {
    let text = (title as NSString).size(
      withAttributes: [.font: NSFont.systemFont(ofSize: 13, weight: .semibold)]
    ).width
    return 13 + 5 + min(ceil(text), 120) + 22
  }

  static func symbol(of tab: ClipboardPanelModel.ShelfTab) -> String {
    switch tab {
    case .scope(let scope): scope.symbol
    case .group: "folder"
    }
  }

  /// 范围和收藏夹的标签（#88 S1，11-24 B4）：点一下或 ⌘← ⌘→ / ⇧Tab 换；选中那个品牌色底；放不下的收藏夹在「更多 ▾」里
  private func segment(
    _ tabs: [ClipboardPanelModel.ShelfTab], shown: [Int], more: Bool
  ) -> some View {
    let current = model.shelfTab
    let hidden = tabs.indices.filter { !shown.contains($0) }.map { tabs[$0] }
    // 整组收起来时按钮上写当前标签（「全部 ▾」），否则写「更多 ▾」
    let moreTitle = shown.isEmpty ? model.title(of: current) : String(localized: "更多")
    return HStack(spacing: Self.tabSpacing) {
      ForEach(shown.map { tabs[$0] }, id: \.self) { tab in
        tabButton(tab, on: tab == current)
      }
      if more {
        Menu {
          ForEach(hidden, id: \.self) { tab in
            Toggle(
              model.title(of: tab),
              isOn: Binding(get: { tab == current }, set: { _ in model.selectTab(tab) }))
          }
        } label: {
          // 箭头写在字里：菜单按钮的标签是图标 + 字的话图标被排到前面
          Text(verbatim: "\(moreTitle) ▾").lineLimit(1).frame(maxWidth: 140)
        }
        .menuStyle(.borderlessButton)
        .menuIndicator(.hidden)
        .fixedSize()
        .font(.system(size: 13, weight: hidden.contains(current) ? .semibold : .regular))
        .foregroundStyle(hidden.contains(current) ? Style.brandInk : Color.secondary)
        .padding(.horizontal, 9)
        .frame(height: 26)
        .background(
          Capsule().fill(hidden.contains(current) ? Style.brand.opacity(0.14) : .clear))
      }
    }
    .padding(Self.segmentPadding / 2)
    .background(Capsule().fill(Style.inputFill))
    .accessibilityElement(children: .contain)
    .accessibilityLabel("范围")
    .animation(Style.Motion.snap.animation(reduced: reduceMotion), value: current)
  }

  private func tabButton(_ tab: ClipboardPanelModel.ShelfTab, on: Bool) -> some View {
    Button {
      model.selectTab(tab)
    } label: {
      HStack(spacing: 5) {
        Image(systemName: Self.symbol(of: tab)).font(.system(size: 12))
        Text(model.title(of: tab))
          .font(.system(size: 13, weight: on ? .semibold : .regular))
          .lineLimit(1)
          .frame(maxWidth: 120)
          .fixedSize(horizontal: true, vertical: false)
      }
      .padding(.horizontal, 11)
      .frame(height: 26)
      .foregroundStyle(on ? Style.brandInk : Color.secondary)
      .background(Capsule().fill(on ? Style.brand.opacity(0.14) : .clear))
      .contentShape(.capsule)
    }
    .buttonStyle(.plain)
    .accessibilityAddTraits(on ? .isSelected : [])
  }

  /// 没授权辅助功能：只能写进剪贴板、粘不回原 App（列表是一条橙色横幅；货架高度固定，放在左边条数的位置）
  private var permissionNote: some View {
    HStack(spacing: 6) {
      Image(systemName: "lock.shield").foregroundStyle(Color(nsColor: .systemOrange))
      Text("授权「辅助功能」后才能直接粘贴").lineLimit(1)
      Button("去授权") { Permissions.grant(.accessibility) }
        .foregroundStyle(Style.brandInk)
        .pointerStyle(.link)
    }
  }

  /// 居中的搜索框：放大镜 + 筛选标签 + 输入框（同列表搜索线的那几样，胶囊底）
  private var searchField: some View {
    let tokens = model.tokens
    return HStack(spacing: 8) {
      Image(systemName: "magnifyingglass")
        .font(.system(size: 14, weight: .medium))
        .foregroundStyle(.tertiary)
        .accessibilityHidden(true)
      ForEach(tokens) { token in
        TokenChip(
          token: token, armed: model.armsLastToken && token.id == tokens.last?.id,
          open: { model.palette = .filters }, remove: { model.remove(token.kind) })
      }
      CommandTextField(
        text: model.palette != nil ? $model.actionQuery : $model.query,
        placeholder: String(localized: tokens.isEmpty ? "搜索剪贴板，Tab 筛选" : "搜索"),
        fontSize: 15, onCommand: model.handleCommand, onSpace: model.handleSpace
      )
      .frame(maxWidth: .infinity)
    }
    .padding(.horizontal, 12)
    .frame(height: 32)
    .background(Capsule().fill(Style.inputFill))
    .onGeometryChange(for: CGFloat.self) {
      $0.frame(in: .named(Self.space)).minX
    } action: {
      searchX = $0
    }
  }
}

/// 一排卡（横向）：滚动位置按卡宽分段，段变了才重画（同竖排的 ListWindow），前后各多画 2 张。
/// 只收值、按值比较：选中、键帽、搜索词由这里按 model 算给每张卡（↑↓ / ←→ 时只有新旧两张的值变了）
struct ClipShelfStrip: View, Equatable {
  let model: ClipboardPanelModel
  let items: [ClipItem]
  /// 开头几张是置顶的：和后面的卡隔一道竖线（#88 K3）
  let topped: Int
  let showsShortcut: Bool
  let shownAt: Date
  @State private var band = 0
  /// 这一排的可见宽度（第一次排版前先按 13 英寸的宽估，开头几张一次画出来）
  @State private var width: CGFloat = 1470
  @State private var position = ScrollPosition()
  /// 可见区的左边：滚动时只写这个盒子、不重画这一排（选中换了才读）
  @State private var viewport = Viewport()
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  final class Viewport {
    var offset: CGFloat = 0
  }

  /// 什么时候看一眼选中的卡露没露出来：换了选中、选中的那张挪了位置（置顶、取消置顶、新条目挤进来）、换了列表、
  /// 重新呼出（滚到右边后收起再开，选中还是第一张）
  struct RevealKey: Equatable {
    let id: UUID?
    let index: Int?
    let generation: Int
    let shownAt: Date
  }

  static let gap: CGFloat = 12
  static let inset: CGFloat = 18
  static let stride: CGFloat = ClipCard.width + gap
  /// 置顶那几张后面多空出来的（中间一道竖线）
  static let divider: CGFloat = 16

  static func == (lhs: Self, rhs: Self) -> Bool {
    lhs.model === rhs.model && lhs.items == rhs.items && lhs.topped == rhs.topped
      && lhs.showsShortcut == rhs.showsShortcut && lhs.shownAt == rhs.shownAt
  }

  /// 第 index 张卡的左边（纯函数，配单测）：置顶的那几张之后多一段竖线的空
  static func x(of index: Int, topped: Int) -> CGFloat {
    inset + CGFloat(index) * stride + (topped > 0 && index >= topped ? divider : 0)
  }

  /// 整排多宽
  static func contentWidth(count: Int, topped: Int) -> CGFloat {
    guard count > 0 else { return 0 }
    return x(of: count - 1, topped: topped) + ClipCard.width + inset
  }

  /// 要画哪几张（纯函数，配单测）：可见区左边落在第几段（每段一张卡宽）、可见区多宽 → 前后各多画 2 张
  static func range(band: Int, width: CGFloat, count: Int) -> Range<Int> {
    let visible = Int((width / stride).rounded(.up)) + 1
    let lower = min(max(0, band - 2), count)
    return lower..<min(count, max(lower, band + visible + 2))
  }

  /// 选中的卡露出来要滚到哪（纯函数，配单测；同竖排的 ListReveal）：在可见区里就不滚（nil），挡在左边就让它贴左边、
  /// 挡在右边就让它贴右边，两头各留 inset
  static func revealTarget(index: Int, topped: Int, offset: CGFloat, width: CGFloat) -> CGFloat? {
    let left = x(of: index, topped: topped)
    let right = left + ClipCard.width
    if left - inset < offset { return max(0, left - inset) }
    if right + inset > offset + width { return right + inset - width }
    return nil
  }

  var body: some View {
    let selected = model.selectedItem(in: items)
    let drawn = Self.range(band: band, width: width, count: items.count)
    ScrollView(.horizontal) {
      ZStack(alignment: .topLeading) {
        if topped > 0, topped < items.count {
          Hairline(vertical: true)
            .frame(height: ClipCard.height - 40)
            .offset(x: Self.x(of: topped, topped: topped) - Self.gap / 2 - Self.divider / 2, y: 20)
        }
        ForEach(drawn, id: \.self) { index in
          let item = items[index]
          ClipCard(
            item: item, form: model.contentForm(of: item), query: model.query,
            isSelected: item.id == selected?.id,
            isChecked: model.multiSelection.isEmpty ? nil : model.multiSelection.contains(item.id),
            shortcut: showsShortcut && index < 9 ? index + 1 : nil, shownAt: shownAt, model: model
          )
          .equatable()
          .background {
            if item.id == selected?.id { SelectedCardFrame(id: item.id, model: model) }
          }
          .offset(x: Self.x(of: index, topped: topped))
          .id(item.id)
        }
      }
      .frame(
        width: max(Self.contentWidth(count: items.count, topped: topped), width),
        height: ClipCard.height, alignment: .topLeading
      )
      .padding(.vertical, ClipShelfView.stripPadding)
    }
    .scrollIndicators(.never)
    .scrollPosition($position)
    .background(ShelfScroll())
    // 选中换了（键盘、点选、搜索换列表回到第一张）：出了可见区才滚，键盘 snap、连发和换列表瞬间、点选 glide
    .onChange(
      of: RevealKey(
        id: selected?.id, index: items.firstIndex { $0.id == selected?.id },
        generation: model.listGeneration, shownAt: shownAt)
    ) { _, key in
      guard let index = key.index,
        let target = Self.revealTarget(
          index: index, topped: topped, offset: viewport.offset, width: width)
      else { return }
      withAnimation(model.selectionMotion.animation(reduced: reduceMotion)) {
        position.scrollTo(x: target)
      }
    }
    .onScrollGeometryChange(for: CGFloat.self) {
      $0.contentOffset.x
    } action: { _, x in
      viewport.offset = x
    }
    .onScrollGeometryChange(for: Int.self) { geometry in
      max(0, Int((geometry.contentOffset.x - Self.inset) / Self.stride))
    } action: { _, new in
      band = new
    }
    .onGeometryChange(for: CGFloat.self) {
      $0.size.width
    } action: {
      width = $0
    }
  }
}

/// 竖着拨鼠标滚轮也让这一排横着走（普通鼠标没有左右滚；11-24 D5）：给所在的横向滚动视图挂一个转向的滚轮监听。
/// 触控板左右划、⇧ + 滚轮本来就横着走，不碰；只有竖向分量大于横向的那一格换成横向
struct ShelfScroll: NSViewRepresentable {
  func makeNSView(context: Context) -> Finder { Finder() }

  /// 把竖轴的三种距离（行、像素、定点）挪到横轴、竖轴清零：先全读出来，再按 行 → 像素 → 定点 写（写行数时系统会按新的
  /// 行数重算后两个，同 ScrollTap.negate）。纯函数，单测锁住
  static func turn(_ event: CGEvent) {
    let values = (
      event.getIntegerValueField(.scrollWheelEventDeltaAxis1),
      event.getIntegerValueField(.scrollWheelEventPointDeltaAxis1),
      event.getDoubleValueField(.scrollWheelEventFixedPtDeltaAxis1)
    )
    event.setIntegerValueField(.scrollWheelEventDeltaAxis2, value: values.0)
    event.setIntegerValueField(.scrollWheelEventPointDeltaAxis2, value: values.1)
    event.setDoubleValueField(.scrollWheelEventFixedPtDeltaAxis2, value: values.2)
    event.setIntegerValueField(.scrollWheelEventDeltaAxis1, value: 0)
    event.setIntegerValueField(.scrollWheelEventPointDeltaAxis1, value: 0)
    event.setDoubleValueField(.scrollWheelEventFixedPtDeltaAxis1, value: 0)
  }
  func updateNSView(_ view: Finder, context: Context) {}

  /// 挂到窗口上后盯着本窗口的滚轮：落在那个横向滚动视图上、竖向分量大的那一格换成横向
  final class Finder: NSView {
    private var monitor: Any?

    override func viewDidMoveToWindow() {
      if let monitor { NSEvent.removeMonitor(monitor) }
      monitor = nil
      guard window != nil else { return }
      monitor = NSEvent.addLocalMonitorForEvents(matching: .scrollWheel) { [weak self] event in
        guard let self, let window = self.window, event.window === window,
          abs(event.scrollingDeltaY) > abs(event.scrollingDeltaX),
          let scroll = self.scrollView(),
          scroll.bounds.contains(scroll.convert(event.locationInWindow, from: nil)),
          let flipped = Self.horizontal(event)
        else { return event }
        return flipped
      }
    }

    override func hitTest(_ point: NSPoint) -> NSView? { nil }

    /// 垫在滚动视图后面、不在它里面：往上找祖先，在它下面找盖住自己的那个 NSScrollView
    private func scrollView() -> NSScrollView? {
      let mine = convert(bounds, to: nil)
      let center = NSPoint(x: mine.midX, y: mine.midY)
      func search(_ view: NSView) -> NSScrollView? {
        if let scroll = view as? NSScrollView,
          scroll.convert(scroll.bounds, to: nil).contains(center)
        {
          return scroll
        }
        return view.subviews.firstNonNil(search)
      }
      var node = superview
      while let current = node {
        if let found = search(current) { return found }
        node = current.superview
      }
      return nil
    }

    /// 竖向那一格换成横向（往下拨 = 往右走）
    private static func horizontal(_ event: NSEvent) -> NSEvent? {
      guard let cg = event.cgEvent?.copy() else { return nil }
      ShelfScroll.turn(cg)
      return NSEvent(cgEvent: cg)
    }
  }
}

/// 选中的卡在面板里的位置（⌘Y 大卡从它长出来、收回它，同列表的透镜报 cardFrame）：滚出可见区的部分不算，
/// 整张看不见时报 nil（大卡退回从面板长出）
private struct SelectedCardFrame: View {
  let id: UUID
  let model: ClipboardPanelModel

  var body: some View {
    Color.clear
      .onGeometryChange(for: CGRect.self) { proxy in
        let global = proxy.frame(in: .global)
        let visible = CGRect(origin: .zero, size: proxy.size)
          .intersection(proxy.bounds(of: .scrollView) ?? .infinite)
        return visible.isEmpty ? .null : visible.offsetBy(dx: global.minX, dy: global.minY)
      } action: { rect in
        model.cardFrame = rect.isNull ? nil : (id, rect)
      }
      .onDisappear { if model.cardFrame?.id == id { model.cardFrame = nil } }
  }
}
