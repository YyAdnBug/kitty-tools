import AppKit
import Testing

@testable import KittyTools

// 长图切段认（OCR「切段认」，2026-12-30）：怎么切、切口上的行怎么接（纯函数），和真的认一张长图、一张小字的整屏图
@Suite struct OCRBandTests {
  @Test func bandRows() {
    // 普通截图、横着的长条不切
    #expect(OCR.bandRows(width: 2880, height: 1800) == [0..<1800])
    #expect(OCR.bandRows(width: 6000, height: 3000) == [0..<3000])
    #expect(OCR.bandRows(width: 1400, height: 2560) == [0..<2560])
    for height in [2561, 3000, 12_000, 30_000] {
      let rows = OCR.bandRows(width: 1400, height: height)
      #expect(rows.first?.lowerBound == 0 && rows.last?.upperBound == height)
      #expect(rows.allSatisfy { $0.count <= OCR.bandHeight && $0.count > OCR.bandOverlap })
      for (above, below) in zip(rows, rows.dropFirst()) {
        #expect(above.upperBound - below.lowerBound == OCR.bandOverlap)
      }
    }
  }

  /// 归一化坐标按 1000 高算：叠着的那一截 [500, 600)
  @Test func stitching() {
    func line(_ text: String, y: CGFloat, height: CGFloat = 30, x: CGFloat = 0) -> OCR.Line {
      .init(text: text, box: CGRect(x: x, y: y / 1000, width: 0.4, height: height / 1000))
    }
    func stitch(_ above: [OCR.Line], _ below: [OCR.Line]) -> [String] {
      OCR.stitching([(0.5, above), (0, below)], overlap: 0.1).map(\.text)
    }
    // 两段都看全的只留一份；上一段切断的（贴着下沿）用下一段里完整的；下一段里切断的（贴着上沿）用上一段的
    #expect(
      stitch(
        [line("一", y: 700), line("二", y: 580), line("三", y: 540), line("半", y: 500, height: 12)],
        [line("二半", y: 580, height: 18), line("三", y: 541), line("四", y: 490), line("五", y: 300)])
        == ["一", "二", "三", "四", "五"])
    // 并排的另一栏不算同一行
    #expect(
      stitch([line("左", y: 540)], [line("左", y: 540), line("右", y: 540, x: 0.5)]) == ["左", "右"])
    // 比叠着的那一截还高的大字：两段都切断了，留上一段的，不能两头都丢
    #expect(stitch([line("大", y: 500, height: 200)], [line("大", y: 440, height: 160)]) == ["大"])
    // 最后一段的下沿是图的底边，不算切断
    #expect(stitch([], [line("底", y: 0)]) == ["底"])
  }

  /// 白底黑字，一行一个编号；replacing：从上往下第几行（0 起）换成别的字，空串就空着
  private static func page(
    width: Int, height: Int, replacing: [Int: String] = [:], blankBelow: Int = .max
  ) throws -> (image: CGImage, count: Int) {
    let context = try #require(
      CGContext(
        data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    context.setFillColor(.white)
    context.fill(CGRect(x: 0, y: 0, width: width, height: height))
    NSGraphicsContext.saveGraphicsState()
    defer { NSGraphicsContext.restoreGraphicsState() }
    NSGraphicsContext.current = NSGraphicsContext(cgContext: context, flipped: false)
    var count = 0
    for y in stride(from: height - 68, to: 45, by: -45) {
      count += 1
      guard count <= blankBelow else { break }
      NSAttributedString(
        string: replacing[count - 1] ?? "K\(1000 + count) 今天的会议改到下午三点，请大家提前准备材料",
        attributes: [.font: NSFont.systemFont(ofSize: 26), .foregroundColor: NSColor.black]
      ).draw(at: CGPoint(x: 40, y: y))
    }
    return (try #require(context.makeImage()), count)
  }

  private static func numbers(_ text: String) -> [Int] {
    text.matches(of: /K\s?(\d{4})/).compactMap { Int($0.1) }
  }

  /// 认得出来、不重复、上下顺序没乱、框在它画的地方：长图（整张交给 Vision 6000 高只认得出一成多），
  /// 和 2880 × 1800 的整屏（原来 0 行，切开以后有大半）。留着余地：认不认得出跟着系统的模型走
  @Test(arguments: [(1400, 6000, 0.95), (2880, 1800, 0.6)])
  func readsLines(width: Int, height: Int, share: Double) async throws {
    let (image, count) = try Self.page(width: width, height: height)
    let lines = try #require(await OCR.recognizeLines(in: image))
    let numbers = Self.numbers(lines.map(\.text).joined(separator: "\n"))
    #expect(numbers == Array(Set(numbers)).sorted())
    #expect(Double(numbers.count) >= share * Double(count), "\(numbers.count) / \(count)")
    for line in lines {
      let number = try #require(Self.numbers(line.text).first)
      let bottom = CGFloat(height - 68 - 45 * (number - 1001))
      #expect(abs(line.box.midY * CGFloat(height) - bottom - 16) < 12)
      #expect(line.words.allSatisfy { line.box.insetBy(dx: -0.01, dy: -0.01).contains($0.box) })
    }
  }

  /// 自动打码：私钥块跨在切口上（第一段到 1280、第二段从 1184 起）也一行不漏地盖住——BEGIN 在上一段里，
  /// 一段一段地找会漏掉切口下面的。私钥是编的
  @Test func redactsKeyAcrossTheCut() async throws {
    let body = [
      "MIIEowIBAAKCAQEA7Vb3kPqXz9TfYw2LmNc5RhJd8GsKu4Ee",
      "Qx6BvHn1ZtCr0WyPjMa3FgLkSd7UoIi9XeNb2VcTq5RhYw8G",
      "zKfJm4LpDs6HtAx1CvBn7QwErTy3UiOp9MgNk2ZbVcXa5SdF",
      "hGjKl8PqWe4RtYu6IoAs1DfGhJk3LzXcVb7NmQw9ErTy2UiO",
      "pLkJh5GfDs8AqWe1RtYu4IoPz7XcVb3NmKj6HgFd9SaQw2Er",
      "TyUi0OpAs5DfGh8JkLz1XcVb4NmQw7ErTy3UiOp6AsDf9GhJ",
      "kLzX2cVbN5mQwE8rTyU1iOpA4sDfG7hJkL3zXcV6bNmQ9wEr",
      "Ty2UiOp5AsDf8GhJk1LzXc4VbNm7QwEr3TyUi6OpAs9DfGhJ",
    ]
    let first = 23
    var rows = [first - 1: "-----BEGIN RSA PRIVATE KEY-----"]
    for (index, line) in body.enumerated() { rows[first + index] = line }
    rows[first + body.count] = "-----END RSA PRIVATE KEY-----"
    let height = 4000
    let (image, count) = try Self.page(width: 1400, height: height, replacing: rows)
    let boxes = try #require(await OCR.redactionBoxes(in: image))
    for row in 0..<count {
      let middle = CGFloat(height - 68 - 45 * row + 16) / CGFloat(height)
      let covered = boxes.filter { $0.minY < middle && $0.maxY > middle }.map(\.width).max() ?? 0
      if (first..<first + body.count).contains(row) {
        #expect(covered > 0.35, "第 \(row) 行没盖住")
      } else {
        #expect(covered == 0, "第 \(row) 行不该盖")
      }
    }
  }

  /// 从文件认的那条（剪贴板、截图历史的后台识字）也切段
  @Test func readsTallFile() async throws {
    let (image, count) = try Self.page(width: 1400, height: 3400)
    let url = URL.temporaryDirectory.appending(path: "\(UUID().uuidString).png")
    defer { try? FileManager.default.removeItem(at: url) }
    let png = try #require(
      NSBitmapImageRep(cgImage: image).representation(using: .png, properties: [:]))
    try png.write(to: url)
    let text = try #require(await OCR.recognizeText(in: url))
    let numbers = Self.numbers(text)
    #expect(numbers == Array(Set(numbers)).sorted())
    #expect(Double(numbers.count) >= 0.95 * Double(count), "\(numbers.count) / \(count)")
  }
}
