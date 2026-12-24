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
  /// 「型号」墨点（位置和深浅都不同）。整页 4000 行。`blockWidth` 是型号色块的宽度：80 是原用例，
  /// 16 是维护者报告的窄色块——大片共同白底会把逐像素吻合率抬过九成、在错误位移上误接。
  ///
  /// 两块数据都要留着：
  /// - `makeNoisyPage` 是 5853b195 的旧数据（每行独立随机噪声），80px 的 0 → 113.5 只有它靠 `sig` 接到；
  /// - `makePage` 是新数据（同一色块的各行共用列值、纵向连续），更像文字，旧管线会先接上。
  private static func makePage(blockWidth: Int) -> [UInt8] {
    var bytes = [UInt8](repeating: 255, count: width * 4 * 4000)
    let span = width - scrollbar - blockWidth - 10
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
        // 每条记录一个不同的底色（40..200 一档），叠 ±20 的横向随机噪声（每一行同一列一样，纵向连续：
        // 半像素滚动时块内逐字节还对得上，只有上下边界那两行会混色——像文字那样纵向连续、不是逐行随机的花纹）
        let cx = 8 + (record * 37) % span
        let base = 40 + (record * 53) % 160
        var rng = SeededGenerator(state: UInt64(record) &* 7919 &+ 99)
        for x in cx..<(cx + blockWidth) {
          let v = UInt8(clamping: base + Int(rng.next() % 41) - 20)
          for row in 4..<12 {
            let yy = record * 16 + row
            bytes.replaceSubrange(
              (yy * width + x) * 4..<(yy * width + x) * 4 + 3, with: [v, v, v])
          }
        }
      }
    }
    return bytes
  }

  /// 旧数据（5853b195）：每行独立随机噪声，半像素重画时逐字节对不上，要靠 `sig` 的逐像素容差接。
  private static func makeNoisyPage(blockWidth: Int) -> [UInt8] {
    var rng = SeededGenerator(state: 99)
    var bytes = [UInt8](repeating: 255, count: width * 4 * 4000)
    for y in 0..<4000 {
      let record = y / 16
      if y % 16 < 2 {
        for x in 0..<width {
          bytes.replaceSubrange(
            (y * width + x) * 4..<(y * width + x) * 4 + 3, with: [244, 244, 244])
        }
      }
      if y % 16 == 0 {
        for x in 4..<(width - scrollbar - 4) where x % 3 == 0 {
          bytes.replaceSubrange(
            (y * width + x) * 4..<(y * width + x) * 4 + 3, with: [210, 210, 210])
        }
      }
      if y % 16 >= 4 && y % 16 < 12 {
        let cx = 8 + (record * 37) % (width - scrollbar - 90)
        let base = 40 + (record * 53) % 160
        for x in cx..<(cx + blockWidth) {
          let v = UInt8(clamping: base + Int(rng.next() % 41) - 20)
          bytes.replaceSubrange(
            (y * width + x) * 4..<(y * width + x) * 4 + 3, with: [v, v, v])
        }
      }
    }
    return bytes
  }

  /// 把正文纯白像素换成 #F9F9F9（浅灰底）：大片平坦的浅灰背景同样不能当证据
  private static func grayBackground(_ page: [UInt8]) -> [UInt8] {
    var copy = page
    for i in copy.indices where i % 4 != 3 && copy[i] == 255 {
      copy[i] = 249
    }
    return copy
  }

  private static let page = makePage(blockWidth: 80)
  private static let narrowPage = makePage(blockWidth: 16)
  private static let noisyPage = makeNoisyPage(blockWidth: 80)
  private static let grayNarrowPage = grayBackground(makePage(blockWidth: 16))

  private static func frame(at offset: Double) -> CGImage { frame(at: offset, from: page) }

  private static func narrowFrame(at offset: Double) -> CGImage {
    frame(at: offset, from: narrowPage)
  }

  private static func noisyFrame(at offset: Double) -> CGImage {
    frame(at: offset, from: noisyPage)
  }

  private static func grayNarrowFrame(at offset: Double) -> CGImage {
    frame(at: offset, from: grayNarrowPage)
  }

  /// 滚到 offset（可带半像素）的一帧：半像素时每行是相邻两行的平均，像网页内核按小数位置重画；顶部盖吸顶表头。
  private static func frame(at offset: Double, from page: [UInt8]) -> CGImage {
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

  private static func image(
    _ bytes: [UInt8], width: Int = ScrollStitcherRewriteTests.width,
    height: Int = ScrollStitcherRewriteTests.height
  )
    -> CGImage
  {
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

  /// 旧数据（每行独立噪声，5853b195）的 0 → 113.5：必须由 `sig` 接到 +113 / +114
  /// （新数据会被旧管线先接上，验证不到兜底；这个旧正例专门锁住 `sig` 还在）
  @Test func noisyZebraTableAcrossHalfRecordUsesSignature() async throws {
    var stitcher = try #require(
      ScrollStitcher(
        first: Self.noisyFrame(at: 0), scrollbarWidth: Self.scrollbar, maxHeight: 100_000))
    let step = await stitcher.prepare(Self.noisyFrame(at: 113.5), heading: 0)
    #expect(stitcher.outputHeight == Self.height)
    guard case .moved = stitcher.apply(step) else {
      Issue.record("0 → 113.5 没对上：\(stitcher.attempts)")
      return
    }
    #expect((113...114).contains(stitcher.lastShift), "dy=\(stitcher.lastShift)")
    #expect(stitcher.attempts.last?.step == "sig", "走的是 \(stitcher.attempts.last?.step ?? "-")")
  }

  /// 自动滚动时签名兜底不接和滚动方向相反的位移，方向对的、手动滚的照接。
  /// 重叠里有一个像素不一样（像光标闪了一下）：半像素那一步要整段对上，轮不到它
  @Test(arguments: [-1, 0, 1])
  func signatureRefusesShiftAgainstHeading(heading: Int) throws {
    var bytes = Self.pixels(Self.noisyFrame(at: 113.5))
    let pixel = (50 * Self.width + 80) * 4
    for i in pixel..<pixel + 3 { bytes[i] ^= 0x80 }
    var stitcher = try #require(
      ScrollStitcher(
        first: Self.noisyFrame(at: 0), scrollbarWidth: Self.scrollbar, maxHeight: 100_000))
    let outcome = stitcher.add(Self.image(bytes), heading: heading)
    let attempt = try #require(stitcher.attempts.last)
    #expect(attempt.step == "sig" && (113...114).contains(attempt.dy), "\(stitcher.attempts)")
    if heading == -1 {
      #expect(outcome == .lost)
      #expect(stitcher.outputHeight == Self.height)
    } else {
      #expect(outcome == .moved(grown: attempt.dy))
    }
  }

  /// 滚轮真是反的：半像素那一步逐字节对得上，照接，自动滚动靠它把滚轮方向翻过来
  @Test func exactHalfPixelStillCorrectsHeading() throws {
    var stitcher = try #require(
      ScrollStitcher(
        first: Self.noisyFrame(at: 0), scrollbarWidth: Self.scrollbar, maxHeight: 5000))
    #expect(stitcher.add(Self.noisyFrame(at: 113.5), heading: -1) == .moved(grown: 113))
    #expect(stitcher.attempts.last?.step == "half")
  }

  /// 正文 176 行，跳过 136 行只剩约 40 行重叠，进不了签名匹配的四分之一屏。
  /// 覆盖两个滚动方向，以及混色在前帧或后帧的四种组合。
  @Test(arguments: [false, true], [false, true])
  func shortHalfPixelOverlap(up: Bool, mixedFirst: Bool) throws {
    let from = Double(up ? 136 : 0) + (mixedFirst ? 0.5 : 0)
    let to = Double(up ? 0 : 136) + (mixedFirst ? 0 : 0.5)
    var stitcher = try #require(
      ScrollStitcher(
        first: Self.noisyFrame(at: from), scrollbarWidth: Self.scrollbar, maxHeight: 5000))
    #expect(stitcher.add(Self.noisyFrame(at: to)) == .moved(grown: 136))
    #expect(stitcher.lastShift == (up ? -136 : 136))
    #expect(stitcher.attempts.last?.step == "half")
  }

  /// Chrome 实测：前一帧停在 5688.5，最后一帧到底是 5856。正文还重叠约 632 行，
  /// 分段和签名都认不出重复的笔画，半像素核对也不能把重叠长的候选排除。
  @Test func halfPixelAtBottomOfTable() throws {
    let width = Self.width
    let height = 880
    func table(_ offset: Int, mixed: Bool) -> CGImage {
      let stride = width * 4
      var bytes = [UInt8](repeating: 255, count: (height + 1) * stride)
      for y in 80...height {
        let row = offset + y - 80
        let line = row % 64
        guard (16..<48).contains(line) else { continue }
        for x in 0..<width {
          // 只有左边的行号随记录变化。
          let number = x < 32 ? row / 64 : 0
          let ink = (x * 11 + line * 3 + number * 7) % 23 < 9
          let value = UInt8(ink ? 30 + line % 16 : 250)
          for c in 0..<3 { bytes[y * stride + x * 4 + c] = value }
        }
      }
      if mixed {
        for i in (80 * stride)..<(height * stride) {
          bytes[i] = UInt8((Int(bytes[i]) + Int(bytes[i + stride])) / 2)
        }
      }
      return Self.image(bytes, height: height)
    }

    let upper = table(5688, mixed: true)
    let lower = table(5856, mixed: false)
    for (first, next, shift) in [(upper, lower, 168), (lower, upper, -168)] {
      var stitcher = try #require(
        ScrollStitcher(first: first, scrollbarWidth: Self.scrollbar, maxHeight: 5000))
      #expect(stitcher.add(next) == .moved(grown: 168))
      #expect(stitcher.lastShift == shift)
      #expect(stitcher.attempts.last?.step == "half")
    }
  }

  /// 在重叠区的另一端只改一个像素，不允许靠大量共同背景掩盖矛盾。
  @Test func rejectsInconsistentHalfPixelOverlap() throws {
    let next = Self.noisyFrame(at: 136.5)
    var bytes = Self.pixels(next)
    bytes[((Self.header + 34) * Self.width + Self.width - Self.scrollbar - 1) * 4] ^= 128
    var stitcher = try #require(
      ScrollStitcher(first: Self.noisyFrame(at: 0), scrollbarWidth: Self.scrollbar, maxHeight: 5000)
    )
    #expect(stitcher.add(Self.image(bytes)) == .lost)
    #expect(stitcher.outputHeight == Self.height)
    #expect(stitcher.add(next) == .moved(grown: 136))
  }

  // MARK: 窄色块（16px）：大片共同白底不算证据

  /// 窄色块半像素滚动：每一帧都要接上，长图长度差不出一两行
  @Test func stitchesNarrowZebraTableAtHalfPixels() throws {
    var stitcher = try #require(
      ScrollStitcher(
        first: Self.narrowFrame(at: 0), scrollbarWidth: Self.scrollbar, maxHeight: 100_000)
    )
    let offsets: [Double] = [41.5, 83, 124.5, 166, 207.5, 249, 290.5, 332, 373.5]
    for offset in offsets {
      guard case .moved(let grown) = stitcher.add(Self.narrowFrame(at: offset)) else {
        Issue.record("滚到 \(offset) 没对上")
        return
      }
      #expect(grown > 0)
    }
    let span = Int(offsets.last!)
    #expect(abs(stitcher.outputHeight - (span + Self.height)) <= 3)
  }

  /// 窄色块、两帧没有重叠时，签名兜底不能误接（维护者报告：大片共同白底把逐像素吻合率抬过九成）。
  /// 直接测签名匹配这一层：`verify2D` 的九成判据就在这一层，专属它的回归不受旧管线接不接的影响。
  /// 997.5 / 1009.5 / 2780.5 是原报告的最小复现
  @Test(arguments: [764.5, 997.5, 1009.5, 1828.5, 2780.5])
  func narrowSignatureRejectsDisjointFrames(offset: Double) throws {
    let a = try #require(Self.sigFrame(at: 0, from: Self.narrowPage))
    let b = try #require(Self.sigFrame(at: offset, from: Self.narrowPage))
    let result = ScrollOverlap.matchDisplacement(
      anchorPixels: a.pixels, currPixels: b.pixels, anchor: a.sigs, curr: b.sigs,
      width: Self.width, compared: Self.width - Self.scrollbar, height: Self.height)
    #expect(result == nil, "offset=\(offset), 误接成 dy=\(result?.dy ?? 0)")
  }

  /// 浅灰底（#F9F9F9）的窄色块、无重叠帧：大片相同的浅灰背景同样不能当证据。
  /// 1733.5 / 1735.5 是维护者的反例（249 当纯白以外时 `sig` 会误接 −11 / −9）
  @Test(arguments: [1733.5, 1735.5])
  func grayNarrowSignatureRejectsDisjointFrames(offset: Double) throws {
    let a = try #require(Self.sigFrame(at: 0, from: Self.grayNarrowPage))
    let b = try #require(Self.sigFrame(at: offset, from: Self.grayNarrowPage))
    let result = ScrollOverlap.matchDisplacement(
      anchorPixels: a.pixels, currPixels: b.pixels, anchor: a.sigs, curr: b.sigs,
      width: Self.width, compared: Self.width - Self.scrollbar, height: Self.height)
    #expect(result == nil, "offset=\(offset), 误接成 dy=\(result?.dy ?? 0)")
  }

  /// 浅灰底窄色块：端到端（走完整拼接器）也不能误接
  @Test(arguments: [1733.5, 1735.5])
  func grayNarrowRejectsDisjointFrames(offset: Double) throws {
    var stitcher = try #require(
      ScrollStitcher(
        first: Self.grayNarrowFrame(at: 0), scrollbarWidth: Self.scrollbar, maxHeight: 100_000))
    let outcome = stitcher.add(Self.grayNarrowFrame(at: offset))
    #expect(outcome == .lost, "offset=\(offset), dy=\(stitcher.lastShift), \(stitcher.attempts)")
    #expect(stitcher.outputHeight == Self.height)
  }

  /// 窄色块、一整段没有重叠的位移挨个扫一遍：签名兜底一帧都不能误接（丢失可以，误接会让长图出现重复内容）
  @Test func narrowSignatureSweepRejectsDisjointFrames() throws {
    let a = try #require(Self.sigFrame(at: 0, from: Self.narrowPage))
    var falseMatches: [(Double, Int)] = []
    var offset = 220.5
    while offset < 3600 {
      let b = try #require(Self.sigFrame(at: offset, from: Self.narrowPage))
      if let result = ScrollOverlap.matchDisplacement(
        anchorPixels: a.pixels, currPixels: b.pixels, anchor: a.sigs, curr: b.sigs,
        width: Self.width, compared: Self.width - Self.scrollbar, height: Self.height)
      {
        falseMatches.append((offset, result.dy))
      }
      offset += 40
    }
    #expect(falseMatches.isEmpty, "误接：\(falseMatches)")
  }

  /// 窄列斑马纹恰好错开整条记录，容差投票的第一名超过第二名两倍，笔画仍然对不上。
  @Test(arguments: [272.5, 2544.5, 2576.5])
  func rejectsFalseFuzzyLead(offset: Double) throws {
    var stitcher = try #require(
      ScrollStitcher(
        first: Self.narrowFrame(at: 0), scrollbarWidth: Self.scrollbar, maxHeight: 5000))
    #expect(stitcher.add(Self.narrowFrame(at: offset)) == .lost)
    #expect(stitcher.outputHeight == Self.height)
  }

  /// Chrome 单色块表格：每条记录的文字和底色都相同，只有一个连续 10 行、宽 4 像素的色块不同。
  /// 色块超过整行投票的重复上限，按整条记录滚动时文字还会留在原处。
  private static func chipFrame(_ offset: Int, periodic: Bool = false) -> CGImage {
    let colors = [
      1, 2, 3, 4, 5, 1, 6, 7, 0, 3, 2, 3, 4, 1, 2, 2, 4, 2, 7, 0, 6, 2, 4, 5, 6, 3, 0, 4, 7, 7, 2,
      6,
    ]
    var bytes = [UInt8](repeating: 255, count: width * height * 4)
    for y in header..<height {
      let row = y - header + offset
      let index = periodic ? (row / 16) % 3 : colors[row / 16]
      if row % 16 < 10 {
        for x in 8..<12 {
          bytes[(y * width + x) * 4] = UInt8(20 + 30 * index)
        }
      } else {
        for x in 24..<140 where (x * 7 + row % 16) % 13 < 4 {
          for c in 0..<3 { bytes[(y * width + x) * 4 + c] = 36 }
        }
      }
    }
    return image(bytes)
  }

  @Test func stitchesSingleChipRows() throws {
    var stitcher = try #require(
      ScrollStitcher(first: Self.chipFrame(0), scrollbarWidth: Self.scrollbar, maxHeight: 5000))
    #expect(stitcher.add(Self.chipFrame(259)) == .lost)
    #expect(stitcher.outputHeight == Self.height)
    var previous = 0
    // 0 → 80 恰好首尾各有一条记录同色，去掉后正文里只剩四块重叠。
    for offset in [80, 0, 37, 69, 37, 0, 80] {
      let result = stitcher.add(Self.chipFrame(offset))
      guard case .moved = result else {
        Issue.record("单色块表格从 \(previous) 滚到 \(offset) 没对上，\(stitcher.attempts)")
        return
      }
      #expect(stitcher.lastShift == offset - previous)
      previous = offset
    }
    let image = try #require(stitcher.makeImage())
    let expected =
      Self.pixels(Self.chipFrame(0)) + Self.pixels(Self.chipFrame(80)).suffix(80 * Self.width * 4)
    #expect(Self.pixels(image).elementsEqual(expected))
  }

  @Test func rejectsAmbiguousChipPattern() throws {
    var stitcher = try #require(
      ScrollStitcher(
        first: Self.chipFrame(0, periodic: true), scrollbarWidth: Self.scrollbar, maxHeight: 5000))
    #expect(stitcher.add(Self.chipFrame(11, periodic: true), heading: 1) == .lost)
    #expect(stitcher.outputHeight == Self.height)
  }

  /// 在同一 16 像素段里把笔画横移，亮度和不变。旧分段复核的六个位移全是零误差，
  /// 会把 +9 错认成 −31。拒接后还要能从原来的锚点继续拼。
  @Test func rejectsDifferentGlyphsWithIdenticalBrightness() throws {
    let width = 640
    func frame(_ offset: Int, changed: Bool) -> CGImage {
      var pixels = [UInt8](repeating: 255, count: Self.height * width * 4)
      let glyph = changed ? 0..<6 : 8..<14
      for y in 0..<Self.height {
        let row = (y + offset) % 40
        guard row < 16 else { continue }
        for x in 0..<width {
          let ink = x < 24 ? glyph.contains(x) : (x * 7 + row * 3) % 41 < 12
          guard ink else { continue }
          for c in 0..<3 { pixels[(y * width + x) * 4 + c] = 42 }
        }
      }
      return Self.image(pixels, width: width)
    }
    var stitcher = try #require(
      ScrollStitcher(first: frame(0, changed: false), scrollbarWidth: 0, maxHeight: 5000))
    #expect(stitcher.add(frame(9, changed: true)) == .lost)
    #expect(stitcher.outputHeight == Self.height)
    #expect(stitcher.lastShift == 0)
    #expect(stitcher.add(frame(9, changed: false), heading: 1) == .moved(grown: 9))
  }

  /// 宽表里大部分文字完全重复，只有一列里的几个像素能区分记录。把那一列分别放在
  /// 左边和第 800 像素以外，验证共同的笔画不能稀释差异，取样也不会漏掉最右列。
  @Test(arguments: [32, 901])
  func checksNarrowColumnAcrossWideTable(column: Int) throws {
    let width = 1024
    let height = Self.height
    func table(_ offset: Int, changed: Bool, half: Bool) -> [UInt8] {
      var pixels = [UInt8](repeating: 255, count: (height + 1) * width * 4)
      for y in 0...height {
        let row = y + offset
        guard (4..<14).contains(row % 20) else { continue }
        for x in 0..<width {
          let mark = (column..<(column + 6)).contains(x)
          let ink = mark ? changed : (x * 7 + row / 20 * 3) % 13 < 4
          guard ink else { continue }
          let i = (y * width + x) * 4
          for c in 0..<3 { pixels[i + c] = 42 }
        }
      }
      if half {
        for i in 0..<(height * width * 4) {
          pixels[i] = UInt8((Int(pixels[i]) + Int(pixels[i + width * 4])) / 2)
        }
      }
      pixels.removeLast(width * 4)
      return pixels
    }
    let a = table(0, changed: false, half: false)
    let sigs = RowSignatures.build(pixels: a, width: width, height: height, compared: width)
    for changed in [false, true] {
      let b = table(41, changed: changed, half: true)
      let other = RowSignatures.build(pixels: b, width: width, height: height, compared: width)
      // 回到整像素时混色在上一帧，倒过来还得认出同一个重叠区。
      let forward = ScrollOverlap.matchDisplacement(
        anchorPixels: a, currPixels: b, anchor: sigs, curr: other, width: width, compared: width,
        height: height)
      let backward = ScrollOverlap.matchDisplacement(
        anchorPixels: b, currPixels: a, anchor: other, curr: sigs, width: width, compared: width,
        height: height)
      if changed {
        #expect(forward == nil)
        #expect(backward == nil)
      } else {
        #expect((41...42).contains(forward?.dy ?? 0))
        #expect((-42 ... -41).contains(backward?.dy ?? 0))
      }
    }
  }

  /// 造一帧签名匹配这一层能用的 Frame
  private static func sigFrame(at offset: Double, from page: [UInt8]) -> ScrollStitcher.Frame? {
    ScrollStitcher.Frame(
      frame(at: offset, from: page),
      layout: ScrollStitcher.Layout(
        width: width, height: height, compared: width - scrollbar,
        space: CGColorSpace(name: CGColorSpace.sRGB)!))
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
