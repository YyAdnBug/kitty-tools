// 长截图拼接重写后的新增回归：用户手测的「网页模型清单」表格式页面——吸顶表头 + 斑马纹 + 亚像素滚动。
// 原来的「逐字节哈希投票 + 容差兜底」在这种内容上要么反复「对不上」，要么接错行让长图出现重复内容；
// 重写后靠「行签名 + 逐像素误差 + 视口位置跟踪」按每一帧真正滚过的位移接上，长图逐字节核对。

import CoreGraphics
import Foundation
import Testing

@testable import KittyTools

struct ScrollStitcherRewriteTests {
  private static let width = 160
  private static let height = 200
  private static let header = 24
  private static let scrollbar = 8

  /// 模型清单页：每 16 行一条「记录」——两条斑马底（浅灰 / 白交替）+ 一条分隔线 + 第 6 行一个随记录号变化的
  /// 「型号」墨点（位置和深浅都不同）。整页 4000 行。
  private static let page: [UInt8] = {
    var rng = SeededGenerator(state: 99)
    var bytes = [UInt8](repeating: 255, count: width * 4 * 4000)
    for y in 0..<4000 {
      let record = y / 16
      if y % 16 < 2 {  // 斑马纹浅灰底
        for x in 0..<width {
          bytes.replaceSubrange(
            (y * width + x) * 4..<(y * width + x) * 4 + 3, with: [244, 244, 244])
        }
      }
      if y % 16 == 0 {  // 分隔线
        for x in 4..<(width - scrollbar - 4) where x % 3 == 0 {
          bytes.replaceSubrange(
            (y * width + x) * 4..<(y * width + x) * 4 + 3, with: [210, 210, 210])
        }
      }
      if y % 16 >= 4 && y % 16 < 12 {  // 型号：8 行高的色块，位置和平均灰度随记录号变化
        // 每条记录一个不同的底色（40..200 一档），叠 ±20 的随机噪声：半像素重画时逐字节对不上（噪声 + 平均），
        // 但分区平均亮度还认得出来——正是兜底签名匹配要处理的「像文字、又不是逐字节相同」的内容
        let cx = 8 + (record * 37) % (width - scrollbar - 90)
        let base = 40 + (record * 53) % 160
        for x in cx..<(cx + 80) {
          let v = UInt8(clamping: base + Int(rng.next() % 41) - 20)
          bytes.replaceSubrange(
            (y * width + x) * 4..<(y * width + x) * 4 + 3, with: [v, v, v])
        }
      }
    }
    return bytes
  }()

  /// 滚到 offset（可带半像素）的一帧：半像素时每行是相邻两行的平均，像网页内核按小数位置重画；顶部盖吸顶表头。
  private static func frame(at offset: Double) -> CGImage {
    let rowBytes = width * 4
    let base = Int(offset)
    var bytes = Array(page[base * rowBytes..<(base + height) * rowBytes])
    if offset != Double(base) {
      for index in bytes.indices where index % 4 != 3 {
        bytes[index] = UInt8(
          (Int(bytes[index]) + Int(page[index + rowBytes + base * rowBytes])) / 2)
      }
    }
    for y in 0..<header {
      for x in 0..<width {
        bytes.replaceSubrange((y * width + x) * 4..<(y * width + x) * 4 + 3, with: [60, 60, 60])
      }
    }
    for y in 8..<14 {
      for x in 10..<60 where (x * 7 + y) % 5 == 0 {
        bytes.replaceSubrange((y * width + x) * 4..<(y * width + x) * 4 + 3, with: [230, 230, 230])
      }
    }
    return image(bytes)
  }

  private static func image(_ bytes: [UInt8]) -> CGImage {
    CGImage(
      width: width, height: height, bitsPerComponent: 8, bitsPerPixel: 32, bytesPerRow: width * 4,
      space: CGColorSpace(name: CGColorSpace.sRGB)!,
      bitmapInfo: CGBitmapInfo(
        rawValue: CGImageAlphaInfo.premultipliedFirst.rawValue
          | CGBitmapInfo.byteOrder32Little.rawValue),
      provider: CGDataProvider(data: Data(bytes) as CFData)!, decode: nil,
      shouldInterpolate: false, intent: .defaultIntent)!
  }

  private static func pixels(_ image: CGImage) -> [UInt8] {
    var bytes = [UInt8](repeating: 0, count: image.width * image.height * 4)
    bytes.withUnsafeMutableBytes { buffer in
      let context = CGContext(
        data: buffer.baseAddress, width: image.width, height: image.height, bitsPerComponent: 8,
        bytesPerRow: image.width * 4, space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue
          | CGBitmapInfo.byteOrder32Little.rawValue)!
      context.draw(image, in: CGRect(x: 0, y: 0, width: image.width, height: image.height))
    }
    return bytes
  }

  /// 整像素滚动的斑马表逐字节核对：最上面是吸顶表头，往下是页面正文，逐字节对得上说明没接错行
  @Test func stitchesZebraTableExactly() throws {
    var stitcher = try #require(
      ScrollStitcher(first: Self.frame(at: 0), scrollbarWidth: Self.scrollbar, maxHeight: 100_000))
    let offsets = [32, 64, 96, 128, 160, 192]
    for offset in offsets {
      guard case .moved = stitcher.add(Self.frame(at: Double(offset))) else {
        Issue.record("滚到 \(offset) 没对上")
        return
      }
    }
    let result = try #require(stitcher.makeImage())
    let got = Self.pixels(result)
    let rowBytes = Self.width * 4
    let compared = (Self.width - Self.scrollbar) * 4
    var firstBad = -1
    for y in Self.header..<result.height {
      let a = got[y * rowBytes..<y * rowBytes + compared]
      let b = Self.page[y * rowBytes..<y * rowBytes + compared]
      if a != b {
        firstBad = y
        break
      }
    }
    #expect(firstBad < 0, "第一处不一致在第 \(firstBad) 行")
  }

  /// 半像素滚动的斑马表（旧管线在这种稀疏内容上对不上，靠签名兜底）：每一帧都要接上，
  /// 长图长度差不出一两行（接错行会多 / 少一条记录）
  @Test func stitchesZebraTableAtHalfPixels() throws {
    var stitcher = try #require(
      ScrollStitcher(first: Self.frame(at: 0), scrollbarWidth: Self.scrollbar, maxHeight: 100_000))
    let offsets: [Double] = [41.5, 83, 124.5, 166, 207.5, 249, 290.5, 332, 373.5]
    for offset in offsets {
      guard case .moved(let grown) = stitcher.add(Self.frame(at: offset)) else {
        Issue.record("滚到 \(offset) 没对上")
        return
      }
      #expect(grown > 0)
    }
    let span = Int(offsets.last!)
    #expect(abs(stitcher.outputHeight - (span + Self.height)) <= 3)
  }

  /// 两帧正文完全没有重叠（滚太快）时不能接：反向接错会让整张长图的顺序乱掉，宁可报对不上
  @Test(arguments: [764.5, 1828.5])
  func rejectsDisjointZebraFrames(offset: Double) throws {
    var stitcher = try #require(
      ScrollStitcher(first: Self.frame(at: 0), scrollbarWidth: Self.scrollbar, maxHeight: 100_000))
    let outcome = stitcher.add(Self.frame(at: offset))
    #expect(outcome == .lost, "offset=\(offset), dy=\(stitcher.lastShift), \(stitcher.attempts)")
    #expect(stitcher.outputHeight == Self.height)
  }

  /// 0 → 113.5：正文只差 113.5 行，要接上，位移在 113–114 之间（收紧误接判据时也要保住这个）
  @Test func stitchesZebraTableAcrossHalfRecord() throws {
    var stitcher = try #require(
      ScrollStitcher(first: Self.frame(at: 0), scrollbarWidth: Self.scrollbar, maxHeight: 100_000))
    guard case .moved = stitcher.add(Self.frame(at: 113.5)) else {
      Issue.record("0 → 113.5 没对上：\(stitcher.attempts)")
      return
    }
    #expect((113...114).contains(stitcher.lastShift), "dy=\(stitcher.lastShift)")
  }
}

/// 固定种子的 SplitMix64（同 ScrollStitcherTests）
private struct SeededGenerator: RandomNumberGenerator {
  var state: UInt64
  mutating func next() -> UInt64 {
    state &+= 0x9E37_79B9_7F4A_7C15
    var z = state
    z = (z ^ (z >> 30)) &* 0xBF58_476D_1CE4_E5B9
    z = (z ^ (z >> 27)) &* 0x94D0_49BB_1331_11EB
    return z ^ (z >> 31)
  }
}
