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
