// 长截图拼接的位移搜索与逐像素核对（纯逻辑，配单测）：不再靠「哈希投票」，而是按逐行签名粗筛候选位移、
// 再对候选做 ±1 像素容差的逐像素误差核对，用重叠区的平均差（而不是票数）判断哪个位移真的对上。

import Foundation

nonisolated enum ScrollOverlap {
  struct MatchResult {
    let dy: Int
    let margins: (matchTop: Int, matchBottom: Int)
    /// 重叠区逐像素核对的平均误差（每通道 0–255，取 85% 截断均值），越小越像
    let exactError: Double
    /// 逐行签名加权差，越小越像
    let score: Double
    /// 当前帧里和锚点有对应行的范围
    let overlap: Range<Int>
    /// 重叠区里真正对上的第一行、最后一行（吸顶栏 / 页脚没对上，落在 first / last 之外）
    let first: Int
    let last: Int
  }

  /// 在锚点帧和当前帧之间找纵向位移 dy：curr 第 y 行 ≈ anchor 第 y + dy 行（dy > 0 = 往下滚）。
  /// 旧管线都对不上时的兜底；候选分不清就返回 nil——不靠预测、不按 |dy| 挑，宁可报对不上也不误接（mac-overlay-panel §10）。
  static func matchDisplacement(
    anchorPixels: [UInt8], currPixels: [UInt8],
    anchor: RowSignatures.Sigs, curr: RowSignatures.Sigs,
    width: Int, compared: Int, height: Int
  ) -> MatchResult? {
    let margins = RowSignatures.detectStaticMargins(anchor, curr, height: height)
    // 工作区：去掉固定栏和首尾不动的行（最多各去掉 32%），剩下的才是真正在滚的内容
    let workTop = min(height * 32 / 100, margins.matchTop)
    let workBottom = height - min(height * 32 / 100, margins.matchBottom)
    let workH = workBottom - workTop
    guard workH >= 32 else { return nil }

    // 重叠区至少要占帧高这么大：两帧正文完全没重叠（滚太快）时，周期性的斑马纹 / 网格会在错误位移处
    // 也「像对上」，接错会让长图顺序乱掉。宁可报对不上（mac-overlay-panel §10）
    let minOverlap = max(20, height * 25 / 100)
    let maxDy = workH - minOverlap
    guard maxDy >= 2 else { return nil }

    let active = RowSignatures.detectActiveBands(
      anchor, curr, workTop: workTop, workBottom: workBottom)
    let activeMask = active.mask
    let activeCount = active.count

    // 逐行签名加权差：有文字 / 有边的行权重 4，空白行 0.18——留白多的页面上空白对空白处处低差，不能当证据
    func score1D(at dy: Int, rowStep: Int) -> Double {
      let ovS = max(workTop, workTop - dy)
      let ovE = min(workBottom, workBottom - dy)
      if ovE - ovS < minOverlap { return .greatestFiniteMagnitude }
      var wDiff = 0.0
      var wSum = 0.0
      var textured = 0
      var cy = ovS
      while cy < ovE {
        let ay = cy + dy
        // 帧首尾两行：纵向平滑在那里夹到自身（见 RowSignatures.build），和正文差一行，跳过免得误伤小位移
        if cy > 0, cy < height - 1, ay > 0, ay < height - 1 {
          let d = Double(
            RowSignatures.Sigs.maskedDiff(
              anchor, ay, curr, cy, mask: activeMask, count: activeCount))
          let isTex = anchor.grad[ay] >= 3 || curr.grad[cy] >= 3
          let wgt = isTex ? 4.0 : 0.18
          if isTex { textured += 1 }
          wDiff += d * wgt
          wSum += wgt
        }
        cy += rowStep
      }
      guard wSum > 0, textured >= (rowStep >= 3 ? 2 : 3) else { return .greatestFiniteMagnitude }
      return (wDiff / wSum) * (1.0 + Double(abs(dy)) / Double(workH * 10))
    }

    // 粗扫：小图隔 3 行比一次，大图把每个位移的采样控制在约 100 行，保留前 8 个彼此相隔 ≥ 8 的候选波谷
    var coarse: [(dy: Int, sc: Double)] = []
    var cDy = -maxDy
    while cDy <= maxDy {
      // 取奇数步长，避免只采到隔行底色或恰好每次都跳过同一段文字。
      let step = max(3, (workH - abs(cDy)) / 96)
      let sc = score1D(at: cDy, rowStep: step | 1)
      if sc < .greatestFiniteMagnitude { coarse.append((cDy, sc)) }
      cDy += 1
    }
    coarse.sort { a, b in a.sc != b.sc ? a.sc < b.sc : abs(a.dy) < abs(b.dy) }
    var topCands: [(dy: Int, sc: Double)] = []
    for cand in coarse where !topCands.contains(where: { abs($0.dy - cand.dy) < 8 }) {
      topCands.append(cand)
      if topCands.count == 8 { break }
    }

    // 围绕候选逐行精扫，保留误差足够小的
    var fineCands: [(dy: Int, sc: Double)] = []
    for cand in topCands {
      var localBestDy = cand.dy
      var localBestSc = Double.greatestFiniteMagnitude
      for dy in max(-maxDy, cand.dy - 3)...min(maxDy, cand.dy + 3) {
        let sc = score1D(at: dy, rowStep: 1)
        if sc < localBestSc {
          localBestSc = sc
          localBestDy = dy
        }
      }
      if localBestSc <= 20.0, !fineCands.contains(where: { abs($0.dy - localBestDy) <= 2 }) {
        fineCands.append((localBestDy, localBestSc))
      }
    }
    fineCands.sort { a, b in a.sc != b.sc ? a.sc < b.sc : abs(a.dy) < abs(b.dy) }
    guard !fineCands.isEmpty else { return nil }

    // 逐像素核对候选（含 ±1 像素），收集每个位移的精确误差（同一个 dy 只留最小的）
    var scored: [Int: (exact: Double, score: Double)] = [:]
    for cand in fineCands {
      for dy in max(-maxDy, cand.dy - 1)...min(maxDy, cand.dy + 1) {
        guard
          !conflicts(
            anchorPixels, currPixels, width: width, compared: compared,
            band: workTop..<workBottom, dy: dy)
        else { continue }
        // 半像素混色可能发生在任一帧。新帧是清晰的那张时，用它的相邻行去解释上一帧。
        let forward = verify2D(
          anchorPixels: anchorPixels, currPixels: currPixels, width: width, compared: compared,
          height: height, anchor: anchor, curr: curr, workTop: workTop, workBottom: workBottom,
          dy: dy, activeMask: activeMask)
        guard
          let exact = forward
            ?? verify2D(
              anchorPixels: currPixels, currPixels: anchorPixels, width: width, compared: compared,
              height: height, anchor: curr, curr: anchor, workTop: workTop, workBottom: workBottom,
              dy: -dy, activeMask: activeMask)
        else { continue }
        if let existing = scored[dy], existing.exact <= exact { continue }
        scored[dy] = (exact, score1D(at: dy, rowStep: 1))
      }
    }
    // 相邻两个像素的截断误差可能同为零，按签名误差细分，避免字典遍历顺序影响接缝。
    guard
      let best = scored.min(by: {
        ($0.value.exact, $0.value.score, $0.key) < ($1.value.exact, $1.value.score, $1.key)
      })
    else { return nil }
    // 逐像素误差太大就是没对上（zero-fraction 已在 verify2D 里卡过，这里再兜一道）
    guard best.value.exact <= 14 else { return nil }
    // 别的候选（隔开 ≥ 3 行）和最好的差不多 → 分不清，报对不上。不靠预测、不按 |dy| 挑：
    // 换方向、一甩变速时那样会挑错，后面一串跟着错（mac-overlay-panel §10 定过）。
    if let second = scored.filter({ abs($0.key - best.key) > 2 }).min(by: {
      $0.value.exact < $1.value.exact
    }),
      second.value.exact <= best.value.exact + 1.5
    {
      return nil
    }

    return finish(
      dy: best.key, exact: best.value.exact, score: best.value.score, margins: margins,
      anchor: anchor, curr: curr, activeMask: activeMask, activeCount: activeCount, height: height)
  }

  /// 由位移 dy 拼出 MatchResult：重叠区取满框，first / last 是其中真正对上的首末行（吸顶栏 / 页脚对不上，落在外面）
  private static func finish(
    dy: Int, exact: Double, score: Double,
    margins: (matchTop: Int, matchBottom: Int),
    anchor: RowSignatures.Sigs, curr: RowSignatures.Sigs,
    activeMask: UInt16, activeCount: Int32, height: Int
  ) -> MatchResult {
    let overlap = max(0, -dy)..<min(height, height - dy)
    var first = overlap.lowerBound
    var last = overlap.upperBound - 1
    var any = false
    for y in overlap {
      let ay = y + dy
      if RowSignatures.Sigs.maskedDiff(anchor, ay, curr, y, mask: activeMask, count: activeCount)
        <= 12
      {
        if !any {
          first = y
          any = true
        }
        last = y
      }
    }
    return MatchResult(
      dy: dy, margins: margins, exactError: exact, score: score, overlap: overlap, first: first,
      last: last)
  }

  /// 逐像素核对某个位移：采样重叠区里的纹理行和活跃分区，每个点取 ±1 像素（亚像素）内的最小误差，
  /// 丢最差的 15% 再平均。返回平均每通道误差（0–255），证据不足返回 nil。
  private static func verify2D(
    anchorPixels: [UInt8], currPixels: [UInt8],
    width: Int, compared: Int, height: Int,
    anchor: RowSignatures.Sigs, curr: RowSignatures.Sigs,
    workTop: Int, workBottom: Int, dy: Int, activeMask: UInt16
  ) -> Double? {
    let startY = max(workTop, workTop - dy)
    let endY = min(workBottom, workBottom - dy)
    guard endY - startY >= 16 else { return nil }
    let x0 = min(4, max(1, compared / 16))
    let span = max(16, compared - x0)
    var xs: [Int] = []
    // 在动的分区里每 2 个像素采一个点：稀疏的笔画、行号这种很窄的区别，采样稀了会整段漏掉，
    // 错误位移也算成 0 误差（维护者反馈电子表格行号看不到）。兜底才跑，密一点也不影响平时。
    for b in 0..<RowSignatures.partitions where activeMask & (1 << b) != 0 {
      let lo = x0 + span * b / 16
      let hi = min(compared, x0 + span * (b + 1) / 16)
      var x = lo
      while x < hi {
        xs.append(x)
        x += 2
      }
    }
    if xs.isEmpty { xs = [compared * 30 / 100, compared * 50 / 100, compared * 70 / 100] }

    // 采样纹理行（有字 / 有边的行）——只比这些行：留白多的页面空白对空白会蒙混过关，
    // 复制的稀疏笔画在错误位移处也会碰巧对上，得看真正有内容的地方
    var ys: [Int] = []
    for y in startY..<endY where anchor.grad[y + dy] >= 2 || curr.grad[y] >= 2 { ys.append(y) }
    guard !ys.isEmpty else { return nil }
    if ys.count > 52 {
      let step = Double(ys.count) / 52.0
      ys = (0..<52).map { ys[Int(Double($0) * step)] }
    }

    var errors: [Int] = []
    var distinctive = 0  // 落在笔画 / 色块边缘上的像素：平坦背景在哪个位移都相同，不算证据
    var distinctiveZero = 0
    for y in ys {
      let ay = y + dy
      let ayPrev = max(0, ay - 1)
      let ayNext = min(height - 1, ay + 1)
      for x in xs {
        let pc = rgb(currPixels, x, y, width)
        let pa = rgb(anchorPixels, x, ay, width)
        let e0 = dist(pa, pc)
        let err: Int
        if e0 <= 2 {
          err = e0
        } else {
          let ePrev = dist(rgb(anchorPixels, x, ayPrev, width), pc) + 3
          let eNext = dist(rgb(anchorPixels, x, ayNext, width), pc) + 3
          let p0 = pa
          let pn = rgb(anchorPixels, x, ayNext, width)
          let mid = ((p0.0 + pn.0) >> 1, (p0.1 + pn.1) >> 1, (p0.2 + pn.2) >> 1)
          let eMid = dist(mid, pc) + 2
          err = min(min(e0, eMid), min(ePrev, eNext))
        }
        errors.append(min(255, err / 3))
        if Self.isStroke(anchorPixels, x, ay, width, compared)
          || Self.isStroke(currPixels, x, y, width, compared)
        {
          distinctive += 1
          // 和上面的 errors 同口径：err < 3 记成零（中点的 ±1 像素容差带 +2，坏像素远不止 2）
          if err < 3 { distinctiveZero += 1 }
        }
      }
    }
    guard !errors.isEmpty else { return nil }
    // 逐分区包络判据（同旧 fuzzyMatch 的 within）：纹理行每个在动分区的亮度要落在 anchor 相邻两行
    // 同一分区的亮度之间（±容差）。稀疏内容（一屏几笔笔画、其余留白）在错误位移处笔画落在别的分区、
    // 在那儿和空白对不上，逐分区看才拦得住（只看总亮度会被「每行笔画数差不多」骗过）
    let activeBands = (0..<RowSignatures.partitions).filter { activeMask & (1 << $0) != 0 }
    let tol = Int32(activeBands.count * 6)
    var envChecked = 0
    var envPassed = 0
    for y in startY..<endY where anchor.grad[y + dy] >= 2 || curr.grad[y] >= 2 {
      let ay = y + dy
      guard ay >= 1, ay + 1 < height else { continue }
      envChecked += 1
      var violation: Int32 = 0
      for b in activeBands {
        let v = curr.bands[y * RowSignatures.partitions + b]
        let above = anchor.bands[(ay - 1) * RowSignatures.partitions + b]
        let mid = anchor.bands[ay * RowSignatures.partitions + b]
        let below = anchor.bands[(ay + 1) * RowSignatures.partitions + b]
        let lo = min(above, min(mid, below))
        let hi = max(above, max(mid, below))
        violation += max(lo - v, v - hi, 0)
        if violation > tol { break }
      }
      if violation <= tol { envPassed += 1 }
    }
    guard envChecked >= 3, envPassed * 3 >= envChecked * 2 else { return nil }
    // 有区分度的像素（落在笔画 / 色块边缘上的）至少九成要逐字节吻合（±1px 容差算 0）：真重叠时内容
    // 逐像素相同；无重叠的帧靠周期斑马纹「像对上」，型号色块只差一两级灰度，零误差到不了九成。
    // 只看有区分度的像素：大片平坦背景（纯白、#F9F9F9 浅灰、深色底都一样）在哪个位移都相同，
    // 算进分母会把吻合率抬高、把错误位移放过（窄色块 16px 时尤其明显）。证据太少（有区分度的点
    // 不足 8 个）就判不清，对不上（mac-overlay-panel §10）
    guard distinctive >= 8, distinctiveZero * 10 >= distinctive * 9 else { return nil }
    return trimmedMean(errors, keepPercent: 85)
  }

  /// 一列行号的差异会淹没在整页重复的文字里。排除原地不动的侧栏，在全宽找位移解释不了的笔画。
  /// 跳过重叠区首尾一行（平滑会混入表头），至少两处相隔较远的冲突才否决，容许局部光标闪烁。
  static func conflicts(
    _ a: [UInt8], _ b: [UInt8], width: Int, compared: Int, band: Range<Int>, dy: Int
  ) -> Bool {
    let start = max(band.lowerBound, band.lowerBound - dy) + 1
    let end = min(band.upperBound, band.upperBound - dy) - 1
    guard end > start else { return false }
    let gap = max(8, (end - start) / 5)
    // RGB 三通道合计允许 24 级的抗锯齿差异。同一行至少两点有差异才算一次冲突。
    // 选区可能多框进一小块桌面，浮动滚动条就落在比较区里。只在发现冲突时核对那一列，
    // 和 fuzzyMatch 一样，原地变过的行超过二十分之一才算正文，滑块只挪几行不算。
    var moving: [Int: Bool] = [:]
    func moves(_ x: Int) -> Bool {
      if let known = moving[x] { return known }
      var changes = 0
      for y in band where rgb(a, x, y, width) != rgb(b, x, y, width) {
        changes += 1
        if changes > band.count / 20 {
          moving[x] = true
          return true
        }
      }
      moving[x] = false
      return false
    }
    var first: Int?
    for y in start..<end {
      if let first, y - first < gap { continue }
      let ay = y + dy
      var different = 0
      for x in 0..<compared {
        let pa = rgb(a, x, ay, width)
        let pb = rgb(b, x, y, width)
        guard dist(pa, pb) > 24 else { continue }
        if pa == rgb(b, x, ay, width), pb == rgb(a, x, y, width) { continue }
        // 两帧都有可能停在半像素上。允许混入相邻行的颜色。
        if matchesMidpoint(pb, pa, rgb(a, x, ay - 1, width))
          || matchesMidpoint(pb, pa, rgb(a, x, ay + 1, width))
          || matchesMidpoint(pa, pb, rgb(b, x, y - 1, width))
          || matchesMidpoint(pa, pb, rgb(b, x, y + 1, width))
        {
          continue
        }
        guard moves(x) else { continue }
        different += 1
        if different >= 2 {
          if first != nil { return true }
          first = y
          break
        }
      }
    }
    return false
  }

  private static func matchesMidpoint(
    _ p: (Int, Int, Int), _ a: (Int, Int, Int), _ b: (Int, Int, Int)
  ) -> Bool {
    dist(p, ((a.0 + b.0) / 2, (a.1 + b.1) / 2, (a.2 + b.2) / 2)) <= 24
  }

  @inline(__always) private static func rgb(_ pixels: [UInt8], _ x: Int, _ y: Int, _ width: Int)
    -> (Int, Int, Int)
  {
    let i = (y * width + x) * 4
    return (Int(pixels[i + 2]), Int(pixels[i + 1]), Int(pixels[i]))
  }

  @inline(__always) private static func dist(_ a: (Int, Int, Int), _ b: (Int, Int, Int)) -> Int {
    abs(a.0 - b.0) + abs(a.1 - b.1) + abs(a.2 - b.2)
  }

  /// 像素在不在笔画 / 色块的边缘上：横向和左右邻居差得够多（每通道约 8 级）。不看绝对颜色——
  /// 纯白、浅灰、深色底一样：大片平坦背景在哪个位移都相同，不算区分记录的证据。
  @inline(__always) private static func isStroke(
    _ pixels: [UInt8], _ x: Int, _ y: Int, _ width: Int, _ compared: Int
  ) -> Bool {
    let p = rgb(pixels, x, y, width)
    let l = p.0 + p.1 + p.2
    let pl = rgb(pixels, max(0, x - 1), y, width)
    if abs(l - (pl.0 + pl.1 + pl.2)) > 24 { return true }
    let pr = rgb(pixels, min(compared - 1, x + 1), y, width)
    return abs(l - (pr.0 + pr.1 + pr.2)) > 24
  }

  /// 丢掉最大的 (100 - keepPercent)% 再平均（吸收光标闪烁、悬浮按钮这些局部差异）
  private static func trimmedMean(_ values: [Int], keepPercent: Int) -> Double {
    let keep = max(1, values.count * keepPercent / 100)
    let sorted = values.sorted()
    var sum = 0
    for i in 0..<keep { sum += sorted[i] }
    return Double(sum) / Double(keep)
  }
}
