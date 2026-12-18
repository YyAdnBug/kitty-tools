// 长截图拼接的逐行签名（纯逻辑，配单测）：把一行像素压成 16 个水平分区的亮度 / 色度，再纵向 [1,2,1]/4 平滑。
// 旧管线（逐行哈希、竖条、画布找回、容差投票）都对不上时的兜底匹配用：
// - 亚像素滚动（网页内核按小数位置重画字）时，逐字节没有一行相同，但平滑后的分区特征几乎不变；
// - 重复表格行、聊天同头像这类内容里，签名把「这一行长什么样」压成一个能比大小的向量，配合逐像素误差
//   更能分出真正对上的位移。

import Foundation

/// 一行签名的 16 个水平分区：每个分区横跨约 compared/16 列，取 8 个采样点聚合成亮度 / 色度。
/// 分区数固定 16（太密抗不动亚像素抖动，太疏分不出表格行里的字）。
nonisolated enum RowSignatures {
  static let partitions = 16
  /// 每分区采样点数（16 × 8 = 128 个横向采样点，跨整个比较区；密一点才看得到行号、短字这种窄区别）
  static let samplesPerPartition = 8

  /// 一帧所有行的签名。三块扁平数组（和 Frame.profile 同一个风格）：bands / chroma 按行 × 分区连着存，
  /// grad 每行一个。
  nonisolated struct Sigs: Sendable {
    let height: Int
    let bands: [Int32]  // 16 分区平滑亮度（约 0..1020）
    let chroma: [Int32]  // 16 分区平滑色度差（R + G - 2B，可负）
    let grad: [Int32]  // 整行水平梯度（相邻采样点亮度差之和的平均）

    /// 第 y 行第 b 分区
    @inline(__always) func band(_ y: Int, _ b: Int) -> Int32 {
      bands[y * RowSignatures.partitions + b]
    }
    @inline(__always) func chroma(_ y: Int, _ b: Int) -> Int32 {
      chroma[y * RowSignatures.partitions + b]
    }

    /// 两行（签名 a 的第 ay 行、签名 b 的第 by 行）在激活分区上的加权差。分区误差 = (|亮度差| + |色度差|)/3，
    /// Huber 截断到 48（一两个分区被悬浮按钮、光标这类局部东西改掉时不至于把整行差撑爆），
    /// 再除以激活分区数，加上行梯度差的一半（Huber 截断到 24）。值越小越像同一行。
    static func maskedDiff(
      _ a: Sigs, _ ay: Int, _ b: Sigs, _ by: Int, mask: UInt16, count: Int32
    ) -> Int32 {
      var sum: Int32 = 0
      for i in 0..<RowSignatures.partitions where mask & (1 << i) != 0 {
        let db = abs(a.band(ay, i) - b.band(by, i))
        let dc = abs(a.chroma(ay, i) - b.chroma(by, i))
        let bandErr = (db + dc) / 3
        sum += min(bandErr, 48)
      }
      let denom = max(1, count)
      let dg = min(abs(a.grad[ay] - b.grad[by]) >> 1, 24)
      return sum / denom + dg
    }

    /// 全分区、不截断的差（比 maskedDiff 更严，用于「这两行是不是一模一样」这类判断）
    static func fullDiff(_ a: Sigs, _ ay: Int, _ b: Sigs, _ by: Int) -> Int32 {
      maskedDiff(a, ay, b, by, mask: 0xFFFF, count: Int32(RowSignatures.partitions))
    }

    /// 一行里变化的分区数（用于「原地没动只闪了个光标」这类判断）
    static func changedPartitions(
      _ a: Sigs, _ ay: Int, _ b: Sigs, _ by: Int, threshold: Int32 = 10
    ) -> Int {
      var changed = 0
      for i in 0..<RowSignatures.partitions {
        let db = abs(a.band(ay, i) - b.band(by, i))
        let dc = abs(a.chroma(ay, i) - b.chroma(by, i))
        if db > threshold || dc > threshold { changed += 1 }
      }
      return changed
    }
  }

  /// 从一帧的 BGRA 像素算出逐行签名。pixels 是整帧（含 alpha 和滚动条那几列），compared 是参与比较的列数
  /// （右边滚动条不进签名）。第 0 行是图的顶行。
  static func build(pixels: [UInt8], width: Int, height: Int, compared: Int) -> Sigs {
    let x0 = min(4, max(1, compared / 16))
    let span = max(16, compared - x0)
    let samples = RowSignatures.partitions * RowSignatures.samplesPerPartition  // 128
    var sampleX = [Int](repeating: 0, count: samples)
    for i in 0..<samples {
      sampleX[i] = min(compared - 1, x0 + span * (i * 2 + 1) / (samples * 2))
    }

    var rawBands = [Int32](repeating: 0, count: height * RowSignatures.partitions)
    var rawChroma = [Int32](repeating: 0, count: height * RowSignatures.partitions)
    var rawGrad = [Int32](repeating: 0, count: height)
    let shift = RowSignatures.samplesPerPartition.trailingZeroBitCount  // 8 → 3

    pixels.withUnsafeBytes { buffer in
      let bytes = buffer.bindMemory(to: UInt8.self)
      for y in 0..<height {
        let rowBase = y * width * 4
        var gradSum: Int32 = 0
        var prevL: Int32 = -1
        for b in 0..<RowSignatures.partitions {
          var bSum: Int32 = 0
          var cSum: Int32 = 0
          let base = b * RowSignatures.samplesPerPartition
          for s in 0..<RowSignatures.samplesPerPartition {
            let offset = rowBase + sampleX[base + s] * 4
            let bl = Int32(bytes[offset])
            let g = Int32(bytes[offset + 1])
            let r = Int32(bytes[offset + 2])
            let l = r + (g << 1) + bl
            bSum += l
            cSum += (r - bl) + (g - bl)
            if prevL >= 0 { gradSum += abs(l - prevL) }
            prevL = l
          }
          let idx = y * RowSignatures.partitions + b
          rawBands[idx] = bSum >> shift
          rawChroma[idx] = cSum >> shift
        }
        rawGrad[y] = gradSum / Int32(samples - 1)
      }
    }

    var bands = [Int32](repeating: 0, count: height * RowSignatures.partitions)
    var chroma = [Int32](repeating: 0, count: height * RowSignatures.partitions)
    var grad = [Int32](repeating: 0, count: height)
    for y in 0..<height {
      let ym = max(0, y - 1)
      let yp = min(height - 1, y + 1)
      for b in 0..<RowSignatures.partitions {
        let i = y * RowSignatures.partitions + b
        bands[i] =
          (rawBands[ym * RowSignatures.partitions + b]
            + (rawBands[i] << 1) + rawBands[yp * RowSignatures.partitions + b]) >> 2
        chroma[i] =
          (rawChroma[ym * RowSignatures.partitions + b]
            + (rawChroma[i] << 1) + rawChroma[yp * RowSignatures.partitions + b]) >> 2
      }
      grad[y] = (rawGrad[ym] + (rawGrad[y] << 1) + rawGrad[yp]) >> 2
    }
    return Sigs(height: height, bands: bands, chroma: chroma, grad: grad)
  }

  /// 两帧之间真正在动的 16 个水平分区（自动排除左右固定侧栏、留白）：某分区里变了（亮度 / 色度差 > 9）的行
  /// 超过 minChanged 就算在动。一个都没有时（罕见）退成全分区。
  static func detectActiveBands(
    _ a: Sigs, _ b: Sigs, workTop: Int, workBottom: Int
  ) -> (mask: UInt16, count: Int32) {
    let spanH = max(1, workBottom - workTop)
    let minChanged = max(4, spanH * 4 / 100)
    var mask: UInt16 = 0
    var count: Int32 = 0
    for i in 0..<RowSignatures.partitions {
      var changedRows = 0
      for y in workTop..<workBottom {
        let db = abs(a.band(y, i) - b.band(y, i))
        let dc = abs(a.chroma(y, i) - b.chroma(y, i))
        if db > 9 || dc > 9 { changedRows += 1 }
      }
      if changedRows >= minChanged {
        mask |= 1 << i
        count += 1
      }
    }
    if count == 0 { return (0xFFFF, 16) }
    return (mask, count)
  }

  /// 检测首 / 尾连续不动行（吸顶栏、底栏）：返回严格「没动」的连续行数（允许光标闪烁这类单分区微动）。
  static func detectStaticMargins(
    _ a: Sigs, _ b: Sigs, height: Int
  ) -> (matchTop: Int, matchBottom: Int) {
    let limit = height * 30 / 100

    func scanEdge(fromBottom: Bool) -> Int {
      var span = 0
      for offset in 0..<limit {
        let y = fromBottom ? height - 1 - offset : offset
        let changed = Sigs.changedPartitions(a, y, b, y)
        // 完全没动，或只有一个分区微动（光标闪烁）的算「没动」；超过一个分区就停。
        // 光标是一条黑白竖线，行梯度差很大，fullDiff 会把光标行判成「变了」，所以这里阈值放宽
        guard changed == 0 || (changed == 1 && Sigs.fullDiff(a, y, b, y) <= 30) else { break }
        span = offset + 1
      }
      return span
    }

    return (scanEdge(fromBottom: false), scanEdge(fromBottom: true))
  }
}
