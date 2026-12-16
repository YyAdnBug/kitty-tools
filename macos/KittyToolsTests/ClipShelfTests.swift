// 剪贴板卡片样式（issue #88）的纯函数：面板摆在屏幕底部横跨、一排卡的位置和要画哪几张、色带的颜色（压低饱和度后
// 字照样看得清）。界面本身看 SnapshotProbeTests/clipboardShelf()。

import AppKit
import Testing

@testable import KittyTools

struct ClipShelfTests {
  /// 摆在可见区底部、左右下各留 8；比可见区还高时夹进去（13 英寸 1470 × 919、外接屏原点不在 0 的也一样）
  @Test func panelSpansTheBottomOfTheVisibleArea() {
    let visible = NSRect(x: 0, y: 70, width: 1470, height: 849)
    let frame = OverlayPanel.frame(spanningBottomOf: visible, height: ClipShelfView.height)
    #expect(frame == NSRect(x: 8, y: 78, width: 1454, height: ClipShelfView.height))
    let side = NSRect(x: -1920, y: 0, width: 1920, height: 1050)
    #expect(OverlayPanel.frame(spanningBottomOf: side, height: 318).minX == -1912)
    let tiny = NSRect(x: 0, y: 0, width: 800, height: 200)
    #expect(OverlayPanel.frame(spanningBottomOf: tiny, height: 318).height == 184)
  }

  /// 第 i 张在 inset + i × stride；置顶的那几张之后多空一段（竖线）；整排的宽到最后一张右边再加 inset
  @Test func cardPositions() {
    let stride = ClipShelfStrip.stride
    #expect(ClipShelfStrip.x(of: 0, topped: 0) == ClipShelfStrip.inset)
    #expect(ClipShelfStrip.x(of: 3, topped: 0) == ClipShelfStrip.inset + 3 * stride)
    #expect(ClipShelfStrip.x(of: 1, topped: 2) == ClipShelfStrip.inset + stride)
    #expect(
      ClipShelfStrip.x(of: 2, topped: 2) == ClipShelfStrip.inset + 2 * stride
        + ClipShelfStrip.divider)
    #expect(
      ClipShelfStrip.contentWidth(count: 3, topped: 0)
        == ClipShelfStrip.inset * 2 + 2 * stride + ClipCard.width)
    #expect(ClipShelfStrip.contentWidth(count: 0, topped: 0) == 0)
  }

  /// 只画可见区附近的：前后各多画 2 张，不越界；第一次排版前（宽 0）也至少画出开头几张
  @Test func drawnRange() {
    let width: CGFloat = 1454
    #expect(ClipShelfStrip.range(band: 0, width: width, count: 5000) == 0..<9)
    #expect(ClipShelfStrip.range(band: 40, width: width, count: 5000) == 38..<49)
    #expect(ClipShelfStrip.range(band: 4998, width: width, count: 5000) == 4996..<5000)
    #expect(ClipShelfStrip.range(band: 0, width: width, count: 3) == 0..<3)
    #expect(ClipShelfStrip.range(band: 0, width: 0, count: 50) == 0..<3)
    #expect(ClipShelfStrip.range(band: 9, width: width, count: 0) == 0..<0)
  }

  /// 色带（#88 S2）：比 ⌘Y 大卡页眉的颜色淡（饱和度低），白字时对比度照样到 4.5 : 1，太亮的换黑字
  @Test func bandIsSofterAndReadable() throws {
    func luminance(_ c: NSColor) -> CGFloat {
      func linear(_ v: CGFloat) -> CGFloat {
        v <= 0.03928 ? v / 12.92 : pow((v + 0.055) / 1.055, 2.4)
      }
      return 0.2126 * linear(c.redComponent) + 0.7152 * linear(c.greenComponent) + 0.0722
        * linear(c.blueComponent)
    }
    let tints = [
      NSColor(srgbRed: 0.12, green: 0.45, blue: 0.9, alpha: 1),  // 蓝
      NSColor(srgbRed: 0.1, green: 0.75, blue: 0.3, alpha: 1),  // 绿
      NSColor(srgbRed: 0.96, green: 0.77, blue: 0, alpha: 1),  // 黄
      NSColor(srgbRed: 0.9, green: 0.2, blue: 0.3, alpha: 1),  // 红
      NSColor(white: 0.5, alpha: 1),
    ]
    for tint in tints {
      let (band, darkText) = ClipCard.band(for: tint)
      let color = try #require(band.usingColorSpace(.sRGB))
      if darkText {
        #expect(luminance(color) >= 0.3)
      } else {
        #expect(1.05 / (luminance(color) + 0.05) >= 4.5)
      }
      let header = try #require(
        PreviewView.headerStyle(for: tint).background.usingColorSpace(.sRGB))
      #expect(color.saturationComponent <= header.saturationComponent + 0.001)
    }
  }
}

extension ClipShelfTests {
  /// 竖着拨的那一格整个挪到横轴：行、像素、定点三种距离都挪过去，竖轴清零（写的顺序不对时系统会把后两个按行数重算）
  @Test func verticalWheelTurnsHorizontal() throws {
    let event = try #require(
      CGEvent(
        scrollWheelEvent2Source: nil, units: .line, wheelCount: 1, wheel1: -3, wheel2: 0, wheel3: 0)
    )
    let before = (
      event.getIntegerValueField(.scrollWheelEventDeltaAxis1),
      event.getIntegerValueField(.scrollWheelEventPointDeltaAxis1),
      event.getDoubleValueField(.scrollWheelEventFixedPtDeltaAxis1)
    )
    #expect(before.0 == -3 && before.1 != 0)
    ShelfScroll.turn(event)
    #expect(event.getIntegerValueField(.scrollWheelEventDeltaAxis2) == before.0)
    #expect(event.getIntegerValueField(.scrollWheelEventPointDeltaAxis2) == before.1)
    #expect(event.getDoubleValueField(.scrollWheelEventFixedPtDeltaAxis2) == before.2)
    #expect(event.getIntegerValueField(.scrollWheelEventDeltaAxis1) == 0)
    #expect(event.getIntegerValueField(.scrollWheelEventPointDeltaAxis1) == 0)
    #expect(event.getDoubleValueField(.scrollWheelEventFixedPtDeltaAxis1) == 0)
  }
}

// MARK: 键盘、标签、顶栏、跟着选中滚（第 3 批）

extension ClipShelfTests {
  /// texts[0] 是最新的一条（第一张）
  private func makeModel(_ texts: [String]) throws -> ClipboardPanelModel {
    let directory = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)
    try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
    let store = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: directory))
    for (index, text) in texts.enumerated().reversed() {
      var item = ClipItem(kind: .text, copiedAt: Date.now.addingTimeInterval(-Double(index + 1)))
      item.text = text
      store.record(item)
    }
    let model = ClipboardPanelModel(store: store)
    model.writeClipboard = { _ in }
    model.cardsLayout = true
    return model
  }

  /// 卡片样式（11-24 D1 D2）：←→ 换卡、到头不绕，↑↓ 吞掉不动，⌘↑ ⌘↓ 第一张 / 最后一张，⇧→ 扩展多选；列表的键位照旧
  @Test func cardKeys() throws {
    let model = try makeModel(["a", "b", "c"])
    func selected() -> String? { model.selectedItem?.text }
    #expect(model.handleCommand(#selector(NSResponder.moveRight(_:))) && selected() == "b")
    #expect(model.handleCommand(#selector(NSResponder.moveDown(_:))) && selected() == "b")
    #expect(model.handleCommand(#selector(NSResponder.moveUp(_:))) && selected() == "b")
    #expect(
      model.handleCommand(#selector(NSResponder.moveToEndOfDocument(_:))) && selected() == "c")
    #expect(model.handleCommand(#selector(NSResponder.moveRight(_:))) && selected() == "c")
    #expect(
      model.handleCommand(#selector(NSResponder.moveToBeginningOfDocument(_:))) && selected() == "a"
    )
    // 第一张上按 ←：不动，勾着的也别清
    model.multiSelection = Set(model.visibleItems.prefix(2).map(\.id))
    #expect(model.handleCommand(#selector(NSResponder.moveLeft(_:))) && selected() == "a")
    #expect(model.multiSelection.count == 2)
    model.multiSelection = []
    #expect(model.handleCommand(#selector(NSResponder.moveRightAndModifySelection(_:))))
    #expect(model.targets.compactMap(\.text) == ["a", "b"].reversed())
    // 列表：↓ 往下走、到头绕回，⌘↓ 不归面板（交给搜索框挪光标）
    model.reset()
    model.cardsLayout = false
    #expect(model.handleCommand(#selector(NSResponder.moveUp(_:))) && selected() == "c")
    #expect(!model.handleCommand(#selector(NSResponder.moveToEndOfDocument(_:))))
    #expect(!model.handleCommand(#selector(NSResponder.moveToEndOfLine(_:))))
    // 列表开着范围标签时 ⌘→ 换标签（同卡片样式）
    model.listTabs = true
    #expect(model.handleCommand(#selector(NSResponder.moveToEndOfLine(_:))))
    #expect(model.shelfTab == .scope(.favorites))
  }

  /// 顶栏的标签（#88 S1）：全部 · 收藏 · 各个收藏夹 · 片段；⇧Tab、⌘← ⌘→ 换；范围、收藏夹不出筛选标签，Tab 筛选里也不列；
  /// 片段关着没有「片段」，只剩片段时一个都不摆
  @Test func shelfTabs() throws {
    let model = try makeModel(["a", "b"])
    let group = try #require(model.store.createGroup(named: "工作"))
    model.store.assign([try #require(model.store.items.last).id], to: group.id)
    #expect(
      model.shelfTabs == [.scope(.all), .scope(.favorites), .group(group.id), .scope(.snippets)])
    #expect(model.shelfTab == .scope(.all))
    #expect(model.handleCommand(#selector(NSResponder.insertBacktab(_:))))
    #expect(model.shelfTab == .scope(.favorites))
    #expect(model.handleCommand(#selector(NSResponder.moveToEndOfLine(_:))))
    #expect(model.shelfTab == .group(group.id) && model.visibleItems.compactMap(\.text) == ["b"])
    #expect(model.tokens.isEmpty)
    #expect(model.handleCommand(#selector(NSResponder.moveToRightEndOfLine(_:))))
    #expect(model.shelfTab == .scope(.snippets) && model.groupFilter == .all)
    #expect(model.handleCommand(#selector(NSResponder.moveToBeginningOfLine(_:))))
    #expect(model.shelfTab == .group(group.id))
    let ids = model.filterItems.map(\.id)
    #expect(!ids.contains("scope.favorites") && !ids.contains("group.\(group.id)"))
    #expect(ids.contains("manage"))
    // 收藏夹被删了（别的电脑同步删的）、筛选还指着它：标签回到「全部」
    model.store.deleteGroup(group.id)
    #expect(model.shelfTab == .scope(.all))
    let kept = try #require(model.store.createGroup(named: "生活"))
    model.selectTab(.group(kept.id))
    model.showsSnippets = false
    #expect(model.shelfTabs.last == .group(kept.id))
    model.showsHistory = false
    #expect(model.shelfTabs.isEmpty)
    // 列表：照旧出范围、收藏夹的标签
    model.showsHistory = true
    model.cardsLayout = false
    model.selectTab(.group(kept.id))
    #expect(model.tokens.map(\.kind) == [.group])
    #expect(model.filterItems.contains { $0.title == "生活" })
    // 列表开着「搜索框右边显示收藏和收藏夹」（2026-12-16，默认关）：同卡片样式，不出范围、收藏夹的标签，筛选里也不列
    model.listTabs = true
    #expect(model.tokens.isEmpty)
    #expect(!model.filterItems.contains { $0.title == "生活" })
    model.listTabs = false
  }

  /// 顶栏中间那一组（#88 S1）：宽的全摆、搜索框 440；窄的从后往前把收藏夹收进「更多」，全部 / 收藏 / 片段一直在，
  /// 搜索框最窄 160；没有标签（只剩片段）时只有搜索框
  @Test func topBarMiddle() {
    let widths: [CGFloat] = [70, 70, 90, 90, 70]
    let wide = ClipShelfView.middle(available: 1000, tabWidths: widths, groups: [2, 3])
    #expect(wide.search == 440 && wide.shown == [0, 1, 2, 3, 4] && !wide.more)
    let narrow = ClipShelfView.middle(available: 600, tabWidths: widths, groups: [2, 3])
    // 标签之间各 2 pt 也算进去：6 + 70 + 70 + 70 + 70（更多）+ 3 × 2 + 10 = 302
    #expect(narrow.shown == [0, 1, 4] && narrow.more && narrow.search == 298)
    // 收藏夹都收了还放不下（窄屏上多选）：整组收成一个按钮
    let tiny = ClipShelfView.middle(available: 300, tabWidths: widths, groups: [2, 3])
    #expect(tiny.shown.isEmpty && tiny.more && tiny.search == 214)
    // 收起时按钮上写当前标签的名字，按它的宽算（比「更多」宽的收藏夹名）
    let named = ClipShelfView.middle(available: 300, tabWidths: widths, groups: [2, 3], current: 2)
    #expect(named.shown.isEmpty && named.search == 194)
    #expect(ClipShelfView.middle(available: 100, tabWidths: widths, groups: [2, 3]).search == 160)
    let none = ClipShelfView.middle(available: 600, tabWidths: [], groups: [])
    #expect(none.search == 440 && none.shown.isEmpty && !none.more)
  }

  /// 顶栏中间那一组：两边都让得开就在正中；左边一排多选动词（英文）压过来时挪到挨着它；两边都压到时贴左边
  @Test func middleShift() {
    #expect(ClipShelfView.middleShift(panel: 1454, left: 60, right: 260, middle: 700) == 0)
    #expect(ClipShelfView.middleShift(panel: 1264, left: 600, right: 200, middle: 300) == 154)
    #expect(ClipShelfView.middleShift(panel: 1264, left: 60, right: 600, middle: 300) == -154)
    #expect(ClipShelfView.middleShift(panel: 1264, left: 600, right: 600, middle: 300) == 154)
  }

  /// 对话框（#88 K2）：放得下时面板往上长对话框那么高、对话框贴着顶栏上沿；矮屏长到顶为止，对话框往下压到卡上
  @Test func dialogLayout() {
    #expect(ClipShelfView.dialogLayout(card: 300, limit: .infinity) == (300, 318))
    #expect(ClipShelfView.dialogLayout(card: 450, limit: 700) == (382, 250))
    #expect(ClipShelfView.dialogLayout(card: 450, limit: 200) == (0, 0))
  }

  /// 选中的卡露出来（同竖排的 ListReveal）：看得见不滚；挡在右边贴右边、挡在左边贴左边，两头留 inset
  @Test func revealTarget() {
    #expect(ClipShelfStrip.revealTarget(index: 1, topped: 0, offset: 0, width: 1454) == nil)
    #expect(ClipShelfStrip.revealTarget(index: 8, topped: 0, offset: 0, width: 1454) == 802)
    #expect(ClipShelfStrip.revealTarget(index: 2, topped: 0, offset: 2000, width: 1454) == 496)
    #expect(ClipShelfStrip.revealTarget(index: 0, topped: 0, offset: 300, width: 1454) == 0)
  }
}
