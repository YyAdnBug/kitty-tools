// 荧光笔贴着字行（TextRow，2026-12-30）：浅底深底都认得出那一行的中线和高度；行间空白、照片底、太远的不贴；
// 斜着拖照旧随手画。样式里新加的粗细、不透明度、点线：旧数据照样读、换档、记成工具样式的规则

import AppKit
import Testing

@testable import KittyTools

@MainActor struct TextRowTests {
  /// 三行字（24 px、行距 60 px）；一张图 800 × 240 像素，按 2 倍屏显示成 400 × 120
  private static let size = CGSize(width: 400, height: 120)

  private static func page(ink: NSColor, paper: NSColor, card: Bool = false) throws -> CGImage {
    let context = try #require(
      CGContext(
        data: nil, width: 800, height: 240, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpaceCreateDeviceRGB(),
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    context.setFillColor(paper.cgColor)
    context.fill(CGRect(x: 0, y: 0, width: 800, height: 240))
    if card {  // 左边一条竖的分栏线
      context.setFillColor(ink.cgColor)
      context.fill(CGRect(x: 30, y: 0, width: 4, height: 240))
    }
    NSGraphicsContext.saveGraphicsState()
    defer { NSGraphicsContext.restoreGraphicsState() }
    NSGraphicsContext.current = NSGraphicsContext(cgContext: context, flipped: false)
    for (index, line) in ["Hello, highlight 第一行", "第二行 quick brown fox", "Third line 第三行"]
      .enumerated()
    {
      NSAttributedString(
        string: line, attributes: [.font: NSFont.systemFont(ofSize: 24), .foregroundColor: ink]
      ).draw(at: CGPoint(x: 60, y: 180 - CGFloat(index) * 60))
    }
    return try #require(context.makeImage())
  }

  @Test(arguments: [false, true]) func findsTheRow(dark: Bool) throws {
    let image = try Self.page(
      ink: dark ? .white : .black, paper: dark ? .init(white: 0.12, alpha: 1) : .white, card: true)
    // 三行：每行中间、偏上、偏下几点都认成同一行
    let rows = try [105.0, 75, 45].map { y in
      try #require(TextRow.at(CGPoint(x: 90, y: y), in: image, viewSize: Self.size), "\(y)")
    }
    #expect(rows[0].midY > rows[1].midY && rows[1].midY > rows[2].midY)
    #expect(abs(rows[0].midY - rows[1].midY - 30) < 2 && abs(rows[1].midY - rows[2].midY - 30) < 2)
    #expect(rows.allSatisfy { (12...22).contains($0.height) }, "\(rows)")
    let near = TextRow.at(
      CGPoint(x: 140, y: rows[1].midY + 5), in: image, viewSize: Self.size)
    #expect(near?.midY == rows[1].midY)
  }

  @Test func leavesOtherPlacesAlone() throws {
    let image = try Self.page(ink: .black, paper: .white)
    // 右边一大片空白、图外
    #expect(TextRow.at(CGPoint(x: 395, y: 60), in: image, viewSize: Self.size) == nil)
    #expect(TextRow.at(CGPoint(x: 500, y: 60), in: image, viewSize: Self.size) == nil)
    // 照片一样的底
    var seed: UInt64 = 7
    let noise = (0..<(400 * 200)).map { _ -> UInt8 in
      seed = seed &* 6_364_136_223_846_793_005 &+ 1
      return UInt8(truncatingIfNeeded: seed >> 33)
    }
    let provider = try #require(CGDataProvider(data: Data(noise) as CFData))
    let photo = try #require(
      CGImage(
        width: 400, height: 200, bitsPerComponent: 8, bitsPerPixel: 8, bytesPerRow: 400,
        space: CGColorSpaceCreateDeviceGray(), bitmapInfo: CGBitmapInfo(rawValue: 0),
        provider: provider, decode: nil,
        shouldInterpolate: false, intent: .defaultIntent))
    #expect(
      TextRow.at(
        CGPoint(x: 100, y: 50), in: photo, viewSize: CGSize(width: 200, height: 100)) == nil)
  }

  @Test func marksAlongTheRow() throws {
    let row = TextRow(midY: 60, height: 18)
    let area = CGRect(x: 10, y: 0, width: 300, height: 120)
    let mark = try #require(
      row.mark(
        from: CGPoint(x: 40, y: 55), to: CGPoint(x: 400, y: 70), style: .init(weight: .large),
        in: area))
    #expect(
      mark.shape
        == .highlighter(from: CGPoint(x: 40, y: 60), to: CGPoint(x: 310, y: 60)))
    #expect(mark.style.highlighterHeight == 18 && mark.style.weight == .large)
    // 往下拖得比往右多：不是在划这一行
    #expect(
      row.mark(
        from: CGPoint(x: 40, y: 55), to: CGPoint(x: 60, y: 10), style: .init(), in: area) == nil)
  }

  /// 鼠标每动一下都问一次：整屏那么大的图也得在一毫秒左右（Debug 放宽）
  @Test func isQuick() throws {
    let image = try Self.page(ink: .black, paper: .white)
    let took =
      ContinuousClock().measure {
        for step in 0..<50 {
          _ = TextRow.at(CGPoint(x: 90 + step, y: 75), in: image, viewSize: Self.size)
        }
      } / 50
    print("text-row", took)
    #expect(took < .milliseconds(30))
  }

  @Test func finerStyles() throws {
    let old = Data(#"{"color":1,"weight":2,"option":0}"#.utf8)
    var style = try JSONDecoder().decode(Annotation.Style.self, from: old)
    #expect(style.lineWidth == 6 && style.highlighterHeight == 26)
    #expect(style.alpha(for: .pen) == 1 && style.alpha(for: .highlighter) == 0.45)
    style.width = 10
    style.opacity = 0.5
    style.dotted = true
    #expect(
      try JSONDecoder().decode(Annotation.Style.self, from: JSONEncoder().encode(style)) == style)
    // 滚轮：调过粗细的按倍数走、到头停住；没调过的照旧三档
    #expect(style.stepped(1, for: .pen).width == 12.5 && style.stepped(-1, for: .pen).width == 8)
    style.width = 20
    #expect(style.stepped(1, for: .pen).width == 20)
    #expect(Annotation.Style().stepped(1, for: .pen).weight == .large)
    // 点三档清掉；虚线、点线二选一
    style.pick(.small)
    #expect(style.width == nil && style.lineWidth == 2)
    style.toggleDash(dotted: false)
    #expect(style.dashed == true && style.dotted == nil)
    style.toggleDash(dotted: true)
    #expect(style.dashed == nil && style.dotted == true)
    style.toggleDash(dotted: true)
    #expect(style.dashed == nil && style.dotted == nil)
  }

  /// 换了一条贴着字行的荧光笔的颜色：颜色记住，那行字的高不记；自己调的粗细照记
  @Test func rowHeightIsNotRemembered() throws {
    let name = TestDefaults.name("text-row")
    let defaults = try #require(UserDefaults(suiteName: name))
    defer { TestDefaults.remove(name) }
    var snapped = Annotation.Style(color: .yellow)
    snapped.width = 19
    var recolored = snapped
    recolored.color = .green
    let kept = recolored.remembered(after: snapped, for: .highlighter, in: defaults)
    #expect(kept.color == .green && kept.width == nil)
    recolored.width = 30
    #expect(
      recolored.remembered(after: snapped, for: .highlighter, in: defaults).width == 30)
  }

  /// 「更多样式」：拖着只改样子，松手才算；收起来的那一下当成松手
  @Test func panelReportsDragAndRelease() throws {
    var style = Annotation.Style(color: .blue)
    var calls: [Bool] = []
    let panel = StylePanel(tool: .rectangle, style: style) { live, change in
      calls.append(live)
      change(&style)
    }
    let host = NSView(frame: CGRect(x: 0, y: 0, width: 600, height: 400))
    panel.present(in: host, anchor: CGRect(x: 200, y: 300, width: 26, height: 26))
    func sliders(_ view: NSView) -> [HUDSlider] {
      view.subviews.flatMap { ($0 as? HUDSlider).map { [$0] } ?? sliders($0) }
    }
    let all = sliders(panel)
    #expect(all.count == 5)
    all[4].set(0.5, live: true)
    #expect(calls == [true] && style.width == 10.5)
    all[3].set(0, live: false)
    #expect(style.opacity == 0.1)
    all[0].set(1.0 / 3, live: true)
    let green = try #require(style.custom)
    #expect(green >> 8 & 0xFF > green & 0xFF, "色相转到绿")
    panel.dismiss()
    #expect(calls == [true, false, true, false, false], "两条还拖着的都收了尾")
    #expect(panel.superview == nil)
    #expect(
      sliders(StylePanel(tool: .text, style: .init()) { _, _ in }).count == 4, "文字没有粗细")
  }
}
