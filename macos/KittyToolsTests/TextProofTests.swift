import AppKit
import SwiftUI
import Testing

@testable import KittyTools

// 识字核对窗口（TextProofWindow）和表格还原（OCRTable），2026-12-30
@MainActor @Suite struct TextProofTests {
  private func line(_ text: String, x: CGFloat, y: CGFloat, width: CGFloat = 0.15) -> OCR.Line {
    .init(text: text, box: CGRect(x: x, y: y, width: width, height: 0.04))
  }

  @Test func rowsFromPositions() {
    let size = CGSize(width: 1000, height: 1000)
    let table = [
      line("名称", x: 0.1, y: 0.8), line("数量", x: 0.4, y: 0.801), line("价格", x: 0.7, y: 0.799),
      line("苹果", x: 0.1, y: 0.7), line("12", x: 0.42, y: 0.7, width: 0.03),
      line("梨", x: 0.1, y: 0.6), line("8.50", x: 0.72, y: 0.6, width: 0.08),
    ]
    #expect(
      OCRTable.rows(table.reversed(), size: size) == [
        ["名称", "数量", "价格"], ["苹果", "12", ""], ["梨", "", "8.50"],
      ])
    // 一段普通的字、只有一行分开的字，都不是表格
    #expect(
      OCRTable.rows(
        (0..<4).map { line("一行字", x: 0.1, y: 0.8 - 0.1 * CGFloat($0), width: 0.8) }, size: size)
        == nil)
    #expect(
      OCRTable.rows([line("左", x: 0.1, y: 0.5), line("右", x: 0.6, y: 0.5)], size: size) == nil)
    #expect(OCRTable.rows([], size: size) == nil)
  }

  @Test func tableFormats() {
    let rows = [["名称", "a<b"], ["x|y", "1\t2"], []]
    #expect(OCRTable.tsv(rows) == "名称\ta<b\nx|y\t1 2\n")
    #expect(OCRTable.parse("名称\ta\nb") == [["名称", "a"], ["b"]])
    #expect(
      OCRTable.html([["a<b", "&"]])
        == "<meta charset=\"utf-8\"><table><tr><td>a&lt;b</td><td>&amp;</td></tr></table>")
    #expect(
      OCRTable.markdown([["名称", "数"], ["x|y"], [""]]) == "| 名称 | 数 |\n| --- | --- |\n| x\\|y |  |")
    #expect(OCRTable.markdown([[""]]) == "")
  }

  /// 改过的字换排版不丢；光标在哪一行就标哪一行，加减过行就不标
  @Test func editsSurviveLayoutChanges() async throws {
    let image = try #require(Self.sample(table: false))
    let lines = [
      line("第一行字很长很长很长", x: 0.1, y: 0.8, width: 0.8),
      line("第二行", x: 0.1, y: 0.74, width: 0.3),
      line("另起一段", x: 0.1, y: 0.4, width: 0.3),
    ]
    let model = TextProofModel(image: image, lines: lines, joined: false)
    #expect(model.text == "第一行字很长很长很长\n第二行\n另起一段")
    model.caretLine = 1
    #expect(model.highlighted == [lines[1].box])
    model.pick(CGPoint(x: 0.2, y: 0.42))
    #expect(model.jump?.line == 2 && model.caretLine == 2)

    model.edit("第一行字很长很长很长\n第二行改\n另起一段")
    #expect(model.hasUncopiedEdits)
    await model.choose(.paragraphs)
    #expect(model.text.contains("第二行改") && model.text.hasSuffix("另起一段"))
    model.edit(model.text + "\n\n加的")
    #expect(model.highlighted.isEmpty)
    await model.choose(.lines)
    #expect(model.text == "第一行字很长很长很长\n第二行改\n另起一段")
    await model.choose(.paragraphs)
    #expect(model.text.hasSuffix("加的"))
  }

  /// 真的认一张画出来的表格（26 起系统认，15 上按位置排），再走一遍核对窗口的「表格」
  @Test func recognizesTable() async throws {
    let image = try #require(Self.sample(table: true))
    let lines = try #require(await OCR.recognizeLines(in: image))
    let expected = [
      ["名称", "数量", "单价"], ["苹果", "12", "3.50"], ["香蕉", "8", "2.80"], ["牛奶", "24", "6.00"],
    ]
    #expect(
      OCRTable.rows(lines, size: CGSize(width: image.width, height: image.height)) == expected)
    let model = TextProofModel(image: image, lines: lines, joined: false)
    await model.choose(.table)
    #expect(model.layout == .table && model.text == OCRTable.tsv(expected))
  }

  /// 图里没有表格：说一声，排版不变
  @Test func saysWhenThereIsNoTable() async throws {
    let image = try #require(Self.sample(table: false))
    let lines = try #require(await OCR.recognizeLines(in: image))
    let model = TextProofModel(image: image, lines: lines, joined: false)
    await model.choose(.table)
    #expect(model.hasNoTable && model.layout == .lines)
  }

  /// 一张表 / 两段字（2 倍图）
  static func sample(table: Bool) -> CGImage? {
    let size = CGSize(width: 1200, height: 720)
    guard
      let context = CGContext(
        data: nil, width: Int(size.width), height: Int(size.height), bitsPerComponent: 8,
        bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)
    else { return nil }
    context.setFillColor(CGColor(gray: 1, alpha: 1))
    context.fill(CGRect(origin: .zero, size: size))
    NSGraphicsContext.saveGraphicsState()
    defer { NSGraphicsContext.restoreGraphicsState() }
    NSGraphicsContext.current = NSGraphicsContext(cgContext: context, flipped: false)
    let ink: [NSAttributedString.Key: Any] = [
      .font: NSFont.systemFont(ofSize: 34), .foregroundColor: NSColor.black,
    ]
    if table {
      let rows = [
        ["名称", "数量", "单价"], ["苹果", "12", "3.50"], ["香蕉", "8", "2.80"], ["牛奶", "24", "6.00"],
      ]
      context.setStrokeColor(CGColor(gray: 0.6, alpha: 1))
      context.setLineWidth(2)
      for (y, row) in rows.enumerated() {
        for (x, text) in row.enumerated() {
          let cell = CGRect(x: 90 + x * 340, y: 540 - y * 130, width: 340, height: 130)
          context.stroke(cell)
          (text as NSString).draw(
            at: NSPoint(x: cell.minX + 30, y: cell.minY + 42), withAttributes: ink)
        }
      }
    } else {
      let lines = [
        "周末去山里走了一圈，路上的树叶已经全黄了，风一吹", "落得满地都是。中午在半山腰的茶馆歇脚。", "",
        "下山的时候天色暗得很快，手电筒刚好派上用场，回到", "家里已经快七点了。",
      ]
      for (index, text) in lines.enumerated() {
        (text as NSString).draw(at: NSPoint(x: 120, y: 560 - index * 60), withAttributes: ink)
      }
    }
    return context.makeImage()
  }
}
