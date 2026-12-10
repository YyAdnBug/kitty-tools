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
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  static let barHeight: CGFloat = 52
  /// 卡片那一排上下的空：选中圈（外扩 5）要露得出来
  static let stripPadding: CGFloat = 9
  /// 整块面板的高：顶栏 + 一排卡
  static let height: CGFloat = barHeight + ClipCard.height + stripPadding * 2
  /// 搜索框（胶囊）宽
  static let searchWidth: CGFloat = 440
  nonisolated static let space = "clipShelf"

  var body: some View {
    let items = model.visibleItems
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
    .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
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
    .onReceive(NotificationCenter.default.publisher(for: NSWindow.didBecomeKeyNotification)) { _ in
      trusted = Permissions.isAccessibilityTrusted
      shownAt = .now
    }
  }

  // MARK: 顶栏

  private func topBar(count: Int) -> some View {
    let state = ClipBar.state(model: model, count: count, shownKeys: shownKeys)
    return ZStack {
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
        Spacer(minLength: Self.searchWidth + 24)
        ClipBarControls(model: model, count: count)
      }
      .animation(Style.Motion.settle.animation(reduced: reduceMotion), value: state)
      .font(.system(size: 12))
      .foregroundStyle(.secondary)
      .buttonStyle(.plain)
      .padding(.horizontal, 20)
      searchField
    }
    .frame(height: Self.barHeight)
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
    .frame(width: Self.searchWidth, height: 32)
    .background(Capsule().fill(Style.inputFill))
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
    .background(ShelfScroll())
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
