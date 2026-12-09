// 晾衣绳每帧主线程开销的探针（按需，TEST_RUNNER_KITTY_CLOTHESLINE_PROBE=1；2026-12-09 重做前量基线）：
// 屏外一块 ClotheslineView，挂 0 / 1 / 4 / 8 张，每帧照 Clothesline.publish 的样子换一份 hangs / ropes（位置、角度、
// 绳子的质点都挪一点），然后让宿主视图排版、画一遍，量这一帧主线程花了多久。结果 grep「clothesline-probe」。
// 屏外的窗口系统不画图层，量到的只是主线程那一半（SwiftUI 重算、排版、画进图层），渲染服务器那一半不在里面。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

struct ClotheslineProbeTests {
  nonisolated private static let enabled =
    ProcessInfo.processInfo.environment["KITTY_CLOTHESLINE_PROBE"] == "1"

  @Test(.enabled(if: enabled)) func measure() async throws {
    Prefs.registerDefaults()
    let root = FileManager.default.temporaryDirectory.appending(path: "kitty-clothesline-probe")
    try? FileManager.default.removeItem(at: root)
    defer {
      try? FileManager.default.removeItem(at: root)
      ShotThumbnails.shared.clear()
    }
    let history = try ShotHistory(
      db: Database(path: ":memory:"), directory: root.appending(path: "shots"))
    var items: [ShotHistory.Item] = []
    for index in 0..<8 {
      let id = UUID()
      let size = CGSize(width: 1600, height: 1000)
      let png = try #require(await ScreenshotOutput.png(Self.swatch(size: size), scale: 1))
      try png.write(to: history.thumbnailURL(for: id))
      items.append(
        ShotHistory.Item(
          id: id, kind: .shot, createdAt: Date.now.addingTimeInterval(-Double(index)),
          pixelSize: size, scale: 2, source: "Safari", bytes: png.count))
    }
    history.seed(items)
    for item in items { _ = await ShotThumbnails.shared.image(for: item, in: history) }

    let width: CGFloat = 1512
    let size = NSSize(width: width, height: ClotheslineLayout.panelHeight(width: width))
    let line = Clothesline(history: history)
    line.reducesMotion = { false }
    let model = line.model
    let host = NSHostingView(rootView: ClotheslineView(model: model))
    host.frame = CGRect(origin: .zero, size: size)
    let window = NSWindow(
      contentRect: CGRect(origin: CGPoint(x: -20000, y: -20000), size: size),
      styleMask: .borderless, backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    window.isOpaque = false
    window.backgroundColor = .clear
    window.contentView = host
    window.orderFrontRegardless()
    defer { window.close() }

    for count in [0, 1, 4, 8] {
      model.setPegged(items.prefix(count).map(\.id))
      line.layout(width: width, gap: ClotheslineLayout.gap(notch: nil))
      line.settleNow()
      let hangs = model.hangs
      let ropes = model.ropes
      // 先排一遍（第一帧要建视图，不算）
      host.layoutSubtreeIfNeeded()
      host.display()
      var still: [Double] = []
      var moving: [Double] = []
      let clock = ContinuousClock()
      for frame in 0..<240 {
        let wobble = sin(Double(frame) / 6)
        let animate = frame.isMultiple(of: 2)
        if animate {
          // 照 publish：每张卡挪一点、转一点，绳子的质点上下动一点
          model.hangs = hangs.map {
            var hang = $0
            hang.rect.origin.x += wobble * 3
            hang.rect.origin.y += wobble * 2
            hang.angle += wobble * 0.05
            return hang
          }
          model.ropes = ropes.map { points in
            points.enumerated().map { index, point in
              CGPoint(x: point.x, y: point.y + wobble * 4 * sin(Double(index) / 5))
            }
          }
        }
        let start = clock.now
        host.needsLayout = true
        host.layoutSubtreeIfNeeded()
        host.displayIfNeeded()
        CATransaction.flush()
        let ms = (clock.now - start) / .milliseconds(1)
        if animate { moving.append(ms) } else { still.append(ms) }
      }
      func summary(_ values: [Double]) -> String {
        let sorted = values.sorted()
        let median = sorted[sorted.count / 2]
        let p95 = sorted[Int(Double(sorted.count) * 0.95)]
        return String(format: "中位 %.2f ms，p95 %.2f ms，最大 %.2f ms", median, p95, sorted.last ?? 0)
      }
      print("clothesline-probe 挂 \(count) 张 每帧换位置：\(summary(moving))；不换：\(summary(still))")
    }
  }

  /// 一张纯色的图（缩略图要真有像素）
  private static func swatch(size: CGSize) -> CGImage {
    let width = Int(size.width / 4)
    let height = Int(size.height / 4)
    let context = CGContext(
      data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
      space: CGColorSpace(name: CGColorSpace.sRGB)!,
      bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue)!
    context.setFillColor(NSColor.systemBlue.cgColor)
    context.fill(CGRect(x: 0, y: 0, width: width, height: height))
    return context.makeImage()!
  }
}
