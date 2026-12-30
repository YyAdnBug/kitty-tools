// 荧光笔贴着字行画（2026-12-30）：鼠标那一处附近的一条图，看哪几行像素上有字，给出这行字的上下中线和高度。
// 只看像素、不识字：鼠标每动一下都要问一次，识字一次几百毫秒。底色取这一条里最多的那种亮度，和它差得多的算墨；
// 一整列几乎都是墨的（卡片的边、分栏线、另一种底色）不算字。认不出（照片、花底、字太大）就是 nil，荧光笔照旧按三档的高画。

import AppKit

struct TextRow: Equatable {
  /// 这一行的中线（视图坐标，原点左下）
  var midY: CGFloat
  /// 荧光笔该多高：字的上下沿各留一点
  var height: CGFloat

  /// 左右各看多远、上下各看多远（点）
  private static let reach = CGSize(width: 110, height: 44)
  /// 一行字多高算数（点）
  private static let heights: ClosedRange<CGFloat> = 6...60

  /// point（视图坐标）那一处的字行；viewSize：image 铺满的视图多大
  /// ponytail: 只比亮度：和底色亮度一样、只有色相不同的字认不出；要认就按三个通道分别比
  static func at(_ point: CGPoint, in image: CGImage, viewSize: CGSize) -> TextRow? {
    guard viewSize.width > 0, viewSize.height > 0 else { return nil }
    let scale = CGFloat(image.height) / viewSize.height
    let across = CGFloat(image.width) / viewSize.width
    let center = CGPoint(x: point.x * across, y: (viewSize.height - point.y) * scale)
    let strip = CGRect(
      x: center.x - reach.width * across, y: center.y - reach.height * scale,
      width: 2 * reach.width * across, height: 2 * reach.height * scale
    ).integral.intersection(CGRect(x: 0, y: 0, width: image.width, height: image.height))
    guard strip.width >= 8, strip.height >= 8, strip.contains(center),
      let crop = image.cropping(to: strip)
    else { return nil }
    let (width, height) = (crop.width, crop.height)
    var gray = [UInt8](repeating: 0, count: width * height)
    let drawn = gray.withUnsafeMutableBytes { buffer -> Bool in
      guard
        let context = CGContext(
          data: buffer.baseAddress, width: width, height: height, bitsPerComponent: 8,
          bytesPerRow: width, space: CGColorSpaceCreateDeviceGray(),
          bitmapInfo: CGImageAlphaInfo.none.rawValue)
      else { return false }
      context.draw(crop, in: CGRect(x: 0, y: 0, width: width, height: height))
      return true
    }
    guard drawn,
      let run = run(
        in: gray, width: width, height: height, near: Int(center.y - strip.minY), scale: scale,
        openTop: strip.minY > 0, openBottom: strip.maxY < CGFloat(image.height))
    else { return nil }
    let middle = strip.minY + CGFloat(run.lowerBound + run.upperBound) / 2
    let tall = CGFloat(run.count) / scale
    return TextRow(midY: viewSize.height - middle / scale, height: (tall + 4).rounded())
  }

  /// 有墨的连续几行（从上往下数），离 row 最近的那一段；openTop / openBottom：这一条的上 / 下边不是图的边，
  /// 碰到它的那段没看全、不算
  private static func run(
    in gray: [UInt8], width: Int, height: Int, near row: Int, scale: CGFloat, openTop: Bool,
    openBottom: Bool
  ) -> Range<Int>? {
    var histogram = [Int](repeating: 0, count: 32)
    for value in gray { histogram[Int(value) >> 3] += 1 }
    let paper = histogram.indices.max { histogram[$0] < histogram[$1] }! * 8 + 4
    // 底色不到三成：花底、照片，认不准
    guard histogram[paper / 8] * 10 >= gray.count * 3 else { return nil }
    var columns = [Int](repeating: 0, count: width)
    for y in 0..<height {
      for x in 0..<width where abs(Int(gray[y * width + x]) - paper) > 48 { columns[x] += 1 }
    }
    let usable = columns.indices.filter { columns[$0] * 10 < height * 8 }
    let inked = (0..<height).map { y -> Bool in
      var count = 0
      for x in usable where abs(Int(gray[y * width + x]) - paper) > 48 {
        count += 1
        // 一行里墨占到九成是横线、色块的边，不当字；这里只要够两个像素就算有
        if count > 1 { return true }
      }
      return false
    }
    // 隔不到 1 点的缝（i 的点、横笔之间）连成一段
    let gap = Int(scale.rounded(.up))
    var runs: [Range<Int>] = []
    for y in inked.indices where inked[y] {
      if let last = runs.last, y - last.upperBound < gap {
        runs[runs.count - 1] = last.lowerBound..<(y + 1)
      } else {
        runs.append(y..<(y + 1))
      }
    }
    func distance(_ run: Range<Int>) -> Int {
      run.contains(row) ? 0 : min(abs(run.lowerBound - row), abs(run.upperBound - 1 - row))
    }
    guard let nearest = runs.min(by: { distance($0) < distance($1) }),
      CGFloat(distance(nearest)) <= 6 * scale, heights.contains(CGFloat(nearest.count) / scale),
      !(openTop && nearest.lowerBound == 0), !(openBottom && nearest.upperBound == height)
    else { return nil }
    return nearest
  }

  /// 从 start 拖到 end 的那条荧光笔：横着贴在这一行上，高度跟着字。拖得离开这一行太远（要斜着画、竖着画）是 nil，照旧画
  func mark(from start: CGPoint, to end: CGPoint, style: Annotation.Style, in area: CGRect)
    -> Annotation?
  {
    guard abs(end.y - midY) <= max(height, abs(end.x - start.x) / 2) else { return nil }
    let y = min(max(midY, area.minY), area.maxY)
    var style = style
    style.width = height
    return Annotation(
      shape: .highlighter(
        from: CGPoint(x: min(max(start.x, area.minX), area.maxX), y: y),
        to: CGPoint(x: min(max(end.x, area.minX), area.maxX), y: y)), style: style)
  }

  // MARK: 光标

  /// 荧光笔的光标：和这一笔一样高的竖条，落笔前就看得出会涂多高。只留最近一个（鼠标在同一行里动时不重画）
  private static var last: (height: CGFloat, color: NSColor, cursor: NSCursor)?

  static func cursor(height: CGFloat, color: NSColor) -> NSCursor {
    let height = min(max(height, 6), 120)
    if let last, last.height == height, last.color == color { return last.cursor }
    let size = CGSize(width: 9, height: height + 2)
    let image = NSImage(size: size, flipped: false) { rect in
      let bar = NSBezierPath(roundedRect: rect.insetBy(dx: 1.5, dy: 1), xRadius: 2, yRadius: 2)
      color.withAlphaComponent(0.7).setFill()
      bar.fill()
      NSColor.black.withAlphaComponent(0.55).setStroke()
      bar.lineWidth = 1
      bar.stroke()
      return true
    }
    let cursor = NSCursor(image: image, hotSpot: CGPoint(x: size.width / 2, y: size.height / 2))
    last = (height, color, cursor)
    return cursor
  }
}
