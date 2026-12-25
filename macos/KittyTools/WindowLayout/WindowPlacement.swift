// 窗口布局（插件，2026-12-19，PLAN §10「窗口布局」）的纯计算：按动作和窗口所在屏的可用区域（visibleFrame，避开菜单栏、程序坞）
// 算窗口该摆在哪；换屏时按比例换算；辅助功能和 Cocoa 两种坐标互换；几块屏排先后、窗口算在哪块屏上；设不进去的大小怎么对齐。
// 都是纯函数，单测 WindowLayoutTests。坐标除了 flipped 都是 Cocoa 的（原点在主屏左下、y 往上，同 NSScreen.frame）。
// 算法改写自 Rectangle（github.com/rxhanson/Rectangle，MIT，许可全文随包 Resources/rectangle-LICENSE.txt）的 WindowCalculation：
// 半屏和四分之一（HalfSplitFrameCalculation，比例固定一半）、三分之一和三分之二（竖着的屏换成上中下，OrientationAware）、
// 居中（CenterCalculation：比屏大的那一边铺满）、几乎最大化（AlmostMaximizeCalculation，固定 90%）、换屏（DisplayTransfer：
// 贴着屏幕边的照旧贴着，没贴的按中心点的比例，四边都贴 = 到那边也铺满）、屏幕排先后（ScreenDetection 的 yThenMinX：按上下分排、
// 每排从左到右）、设不进去的大小（EdgeAlignment：照贴着的边对齐）。
// 没搬：它的偏好、重复按切换尺寸 / 换屏（subsequent execution）、间隙、台前调度的避让（拍板 E3，YAGNI）。

import CoreGraphics

enum WindowPlacement {
  /// 目标框：action 是窗口布局的一个动作，visible 是窗口所在屏的可用区域，window 是窗口现在的框。
  /// 换屏、还原和别的动作不在这里算（nil）
  static func frame(for action: HotKeyAction, in visible: CGRect, window: CGRect) -> CGRect? {
    // 竖着的屏（比宽高）上三分之一是上中下（Rectangle 的 OrientationAware）
    let landscape = visible.width > visible.height
    switch action {
    case .layoutLeftHalf: return columns(visible, 1 / 2, right: false)
    case .layoutRightHalf: return columns(visible, 1 / 2, right: true)
    case .layoutTopHalf: return rows(visible, 1 / 2, top: true)
    case .layoutBottomHalf: return rows(visible, 1 / 2, top: false)
    case .layoutTopLeft: return corner(visible, right: false, top: true)
    case .layoutTopRight: return corner(visible, right: true, top: true)
    case .layoutBottomLeft: return corner(visible, right: false, top: false)
    case .layoutBottomRight: return corner(visible, right: true, top: false)
    case .layoutFirstThird:
      return landscape ? columns(visible, 1 / 3, right: false) : rows(visible, 1 / 3, top: true)
    case .layoutCenterThird: return centerThird(visible, landscape: landscape)
    case .layoutLastThird:
      return landscape ? columns(visible, 1 / 3, right: true) : rows(visible, 1 / 3, top: false)
    case .layoutFirstTwoThirds:
      return landscape ? columns(visible, 2 / 3, right: false) : rows(visible, 2 / 3, top: true)
    case .layoutLastTwoThirds:
      return landscape ? columns(visible, 2 / 3, right: true) : rows(visible, 2 / 3, top: false)
    case .layoutMaximize: return visible
    case .layoutAlmostMaximize: return almostMaximized(visible)
    case .layoutCenter: return centered(window, in: visible)
    default: return nil
    }
  }

  /// 往下取整前加一点（Rectangle 的 floorDimension）：别让浮点误差把正好一半的宽少算一点
  private static func floored(_ value: CGFloat) -> CGFloat { (value + 0.0001).rounded(.down) }

  /// 竖着切：左边或右边占 fraction，高度铺满
  private static func columns(_ visible: CGRect, _ fraction: CGFloat, right: Bool) -> CGRect {
    var rect = visible
    rect.size.width = floored(visible.width * fraction)
    if right { rect.origin.x = visible.maxX - rect.width }
    return rect
  }

  /// 横着切：上边或下边占 fraction，宽度铺满（y 往上：上边贴着 maxY）
  private static func rows(_ visible: CGRect, _ fraction: CGFloat, top: Bool) -> CGRect {
    var rect = visible
    rect.size.height = floored(visible.height * fraction)
    if top { rect.origin.y = visible.maxY - rect.height }
    return rect
  }

  /// 四分之一：左右取一半、上下取一半
  private static func corner(_ visible: CGRect, right: Bool, top: Bool) -> CGRect {
    let column = columns(visible, 1 / 2, right: right)
    let row = rows(visible, 1 / 2, top: top)
    return CGRect(x: column.minX, y: row.minY, width: column.width, height: row.height)
  }

  /// 中间三分之一：两边各让出一个取整的三分之一，余下的都给中间（宽不是 3 的倍数时中间那份多一两点）
  private static func centerThird(_ visible: CGRect, landscape: Bool) -> CGRect {
    var rect = visible
    if landscape {
      let third = floored(visible.width / 3)
      rect.origin.x = visible.minX + third
      rect.size.width = visible.width - third * 2
    } else {
      let third = floored(visible.height / 3)
      rect.origin.y = visible.minY + third
      rect.size.height = visible.height - third * 2
    }
    return rect
  }

  /// 几乎最大化：宽高各 90%，居中
  private static func almostMaximized(_ visible: CGRect) -> CGRect {
    let width = (visible.width * 0.9).rounded()
    let height = (visible.height * 0.9).rounded()
    return CGRect(
      x: ((visible.width - width) / 2).rounded() + visible.minX,
      y: ((visible.height - height) / 2).rounded() + visible.minY, width: width, height: height)
  }

  /// 居中、大小不变；哪一边比屏大就那一边铺满，两边都比屏大 = 最大化
  static func centered(_ window: CGRect, in visible: CGRect) -> CGRect {
    if window.width > visible.width, window.height > visible.height { return visible }
    var rect = window
    if window.height > visible.height {
      rect.size.height = visible.height
      rect.origin.y = visible.minY
    } else {
      rect.origin.y = ((visible.height - window.height) / 2).rounded() + visible.minY
    }
    if window.width > visible.width {
      rect.size.width = visible.width
      rect.origin.x = visible.minX
    } else {
      rect.origin.x = ((visible.width - window.width) / 2).rounded() + visible.minX
    }
    return rect
  }

  // MARK: 换屏

  /// 离屏幕边多近还算贴着（点）：辅助功能会取整、App 也会按自己的格子取整，很少正好贴边
  static let edgeTolerance: CGFloat = 4

  /// 窗口从 source（那块屏的可用区域）换到 destination：每一个方向上，贴着屏幕边的到那边照旧贴着（两边都贴 = 跟着拉满，
  /// 原来离边几点的照留），没贴的按中心点在屏上的比例放、太长的截到屏那么长；四边都贴（铺满了的）到那边也铺满。
  /// 横屏换竖屏（或反过来）时，贴着三条边的那扇：铺满的那个方向改成原来的长度居中（别把半屏的窗口拉成一条）
  static func transferred(_ window: CGRect, from source: CGRect, to destination: CGRect) -> CGRect {
    guard source.width > 0, source.height > 0, destination.width > 0, destination.height > 0
    else { return window }
    var horizontal = transfer(
      Span(window.minX, window.width), source: Span(source.minX, source.width),
      destination: Span(destination.minX, destination.width))
    var vertical = transfer(
      Span(window.minY, window.height), source: Span(source.minY, source.height),
      destination: Span(destination.minY, destination.height))
    if horizontal.contact == .both, vertical.contact == .both { return destination }
    let turned =
      (source.width > source.height && destination.height > destination.width)
      || (source.height > source.width && destination.width > destination.height)
    if turned {
      if horizontal.contact == .both, vertical.contact.isOneEdge {
        horizontal.span = centered(
          window.width, on: horizontal.span, destination: Span(destination.minX, destination.width))
      } else if vertical.contact == .both, horizontal.contact.isOneEdge {
        vertical.span = centered(
          window.height, on: vertical.span, destination: Span(destination.minY, destination.height))
      }
    }
    return CGRect(
      x: horizontal.span.origin, y: vertical.span.origin, width: horizontal.span.length,
      height: vertical.span.length)
  }

  /// 一个方向上的一段：起点和长度
  private struct Span {
    var origin: CGFloat
    var length: CGFloat

    init(_ origin: CGFloat, _ length: CGFloat) {
      self.origin = origin
      self.length = length
    }
  }

  /// 这个方向上窗口贴着屏幕的哪一头
  private enum Contact {
    case neither, start, end, both

    var isOneEdge: Bool { self == .start || self == .end }
  }

  private static func transfer(_ window: Span, source: Span, destination: Span) -> (
    span: Span, contact: Contact
  ) {
    // 伸出屏幕外的那一头 inset 是负的，也算贴着（换过去顺手拉回屏里）
    let startInset = window.origin - source.origin
    let endInset = source.origin + source.length - (window.origin + window.length)
    let atStart = startInset <= edgeTolerance
    let atEnd = endInset <= edgeTolerance
    if atStart, atEnd {
      let start = clamp(startInset, 0, destination.length / 2)
      let end = clamp(endInset, 0, destination.length / 2)
      return (Span(destination.origin + start, destination.length - start - end), .both)
    }
    let length = min(window.length, destination.length)
    let slack = destination.length - length
    if atStart { return (Span(destination.origin + clamp(startInset, 0, slack), length), .start) }
    if atEnd {
      return (
        Span(destination.origin + destination.length - length - clamp(endInset, 0, slack), length),
        .end
      )
    }
    let center = (window.origin + window.length / 2 - source.origin) / source.length
    let origin = destination.origin + center * destination.length - length / 2
    return (Span(clamp(origin, destination.origin, destination.origin + slack), length), .neither)
  }

  /// 原来的长度比拉满的短就照原来的长度居中，否则照拉满的
  private static func centered(_ length: CGFloat, on spanned: Span, destination: Span) -> Span {
    guard length < spanned.length else { return spanned }
    return Span(destination.origin + (destination.length - length) / 2, length)
  }

  private static func clamp(_ value: CGFloat, _ lower: CGFloat, _ upper: CGFloat) -> CGFloat {
    min(max(value, lower), upper)
  }

  // MARK: 几块屏

  /// 窗口算在哪块屏上（frames 是各屏的整块 frame）：整个装得下的那块；跨着几块的看标题栏在哪块（Rectangle #2005：上下摆的
  /// 两块屏，标题栏在上面那块、身子大半在下面那块时，人觉得它在上面），标题栏哪块都不在才看盖住窗口面积最多的那块；
  /// 一块都不沾是 nil
  static func screen(containing window: CGRect, in frames: [CGRect]) -> Int? {
    if let whole = frames.firstIndex(where: { $0.contains(window) }) { return whole }
    return largestShare(of: titleStrip(window), in: frames) ?? largestShare(of: window, in: frames)
  }

  /// 盖住 rect 面积最多的那块屏；一块都不沾是 nil
  private static func largestShare(of rect: CGRect, in frames: [CGRect]) -> Int? {
    let shares = frames.map { frame in
      let shared = frame.intersection(rect)
      return shared.isNull ? 0 : shared.width * shared.height
    }
    guard let best = shares.indices.max(by: { shares[$0] < shares[$1] }), shares[best] > 0 else {
      return nil
    }
    return best
  }

  /// 窗口最上面那一条，当标题栏用（系统的标题栏 28 点高；没有标题栏、工具栏更高的窗口也按这么高看）
  private static func titleStrip(_ window: CGRect) -> CGRect {
    let height = min(28, window.height)
    return CGRect(x: window.minX, y: window.maxY - height, width: window.width, height: height)
  }

  /// 标题栏至少露出这么宽才算够得着（点）。系统自己也留 40：往屏外写位置时它把窗口拦在边上，只露 40 点（27.3 实测）
  private static let reachableWidth: CGFloat = 40

  /// 「还原」该摆到哪：before 是摆之前的框。它的标题栏在现在的哪块屏上够得着，就原样回去；够不着（那块屏拔掉了、屏的摆法
  /// 换了）就大小照旧、在 visible（窗口现在所在屏的可用区域）里居中——照旧坐标写的话，窗口会被拦在屏幕边上只露一条
  static func restored(_ before: CGRect, in frames: [CGRect], visible: CGRect) -> CGRect {
    let strip = titleStrip(before)
    let reachable = frames.contains { frame in
      let shared = frame.intersection(strip)
      return shared.height > 0 && shared.width >= min(reachableWidth, strip.width)
    }
    return reachable ? before : centered(before, in: visible)
  }

  /// 「上一块 / 下一块屏」的先后：按上下分成几排（竖直方向上有重叠的算一排），上面那排在前，每排从左到右
  /// （Rectangle 的 yThenMinX：错落摆的几块屏也排得出确定的先后）。交回下标
  static func ordered(_ frames: [CGRect]) -> [Int] {
    let byTop = frames.indices.sorted { lhs, rhs in
      let (a, b) = (frames[lhs], frames[rhs])
      if a.maxY != b.maxY { return a.maxY > b.maxY }
      if a.minX != b.minX { return a.minX < b.minX }
      return a.minY > b.minY
    }
    var bands: [[Int]] = []
    var bandBottom = CGFloat.greatestFiniteMagnitude
    for index in byTop {
      if !bands.isEmpty, frames[index].maxY > bandBottom {
        bands[bands.count - 1].append(index)
        bandBottom = min(bandBottom, frames[index].minY)
      } else {
        bands.append([index])
        bandBottom = frames[index].minY
      }
    }
    return bands.flatMap { band in
      band.sorted { lhs, rhs in
        frames[lhs].minX != frames[rhs].minX
          ? frames[lhs].minX < frames[rhs].minX : frames[lhs].minY > frames[rhs].minY
      }
    }
  }

  /// 排在 index 后面（next）或前面的那块屏，头尾相接；只有一块屏是 nil
  static func neighbor(of index: Int, in frames: [CGRect], next: Bool) -> Int? {
    let order = ordered(frames)
    guard order.count > 1, let at = order.firstIndex(of: index) else { return nil }
    return order[(at + (next ? 1 : order.count - 1)) % order.count]
  }

  // MARK: 坐标和对齐

  /// 辅助功能的坐标（原点在主屏左上、y 往下）和 Cocoa 的（原点在主屏左下、y 往上）互换，同一个式子来回都对。
  /// primaryHeight：主屏（NSScreen.screens[0]，原点就在它左下角）的高
  static func flipped(_ rect: CGRect, primaryHeight: CGFloat) -> CGRect {
    CGRect(x: rect.minX, y: primaryHeight - rect.maxY, width: rect.width, height: rect.height)
  }

  /// 大小差多少算没设上（点）：系统会把贴着程序坞那边的大小少给一点
  static let sizeTolerance: CGFloat = 1

  static func sizeMatches(_ actual: CGRect, _ wanted: CGRect) -> Bool {
    abs(actual.width - wanted.width) <= sizeTolerance
      && abs(actual.height - wanted.height) <= sizeTolerance
  }

  /// 窗口没按要的大小摆上（有最小尺寸、固定大小）：哪个方向差了，目标贴着屏幕哪一头就照那一头对齐，两头都贴或都不贴的在目标里
  /// 居中（左半屏放不下就靠左、右半屏靠右、居中的照样居中）；再整个挪回可用区域——放不下时让左边和上边留在屏上（标题栏够得着）
  static func settled(_ actual: CGRect, target: CGRect, visible: CGRect) -> CGRect {
    let near = { (a: CGFloat, b: CGFloat) in abs(a - b) <= sizeTolerance }
    var rect = actual
    if !near(actual.width, target.width) {
      let left = near(target.minX, visible.minX)
      let right = near(target.maxX, visible.maxX)
      rect.origin.x =
        left && !right
        ? target.minX
        : right && !left
          ? target.maxX - actual.width : ((target.width - actual.width) / 2).rounded() + target.minX
    }
    if !near(actual.height, target.height) {
      let top = near(target.maxY, visible.maxY)
      let bottom = near(target.minY, visible.minY)
      rect.origin.y =
        top && !bottom
        ? target.maxY - actual.height
        : bottom && !top
          ? target.minY : ((target.height - actual.height) / 2).rounded() + target.minY
    }
    rect.origin.x = max(min(rect.minX, visible.maxX - rect.width), visible.minX)
    rect.origin.y = min(max(rect.minY, visible.minY), visible.maxY - rect.height)
    return rect
  }
}

/// 「还原窗口」的记账（纯的，单测；Window 正式用辅助功能对象、单测用数字）：每扇窗口记摆之前的框和上次摆完读回来的框，
/// 都是辅助功能坐标。左半屏再右半屏、中间没动过：还原回到两次之前；手动挪过（现在的框 ≠ 上次摆完的）就从现在重记；
/// 还原成了就忘掉（没成的留着，能再按一次）；App 退了的扔掉；最多 limit 扇，多了扔最早摆的
struct WindowRestores<Window: Equatable> {
  struct Entry {
    let window: Window
    /// 哪个进程的窗口（App 退了就扔）
    let owner: Int32
    let before: CGRect
    let placed: CGRect
    /// 上次要的大小（placed 是真给的）
    let asked: CGSize
  }

  /// 按摆的先后，最近的在后面
  private(set) var entries: [Entry] = []
  static var limit: Int { 64 }

  /// 这次摆之前：「还原」该回到哪（上次摆完没动过就接着用最早那一次之前的框）
  func before(_ window: Window, current: CGRect) -> CGRect {
    guard let entry = entries.last(where: { $0.window == window }), entry.placed == current else {
      return current
    }
    return entry.before
  }

  /// 这次用不用写大小（同一块屏里）：已经是这么大就不写；上次要的也是这么大、系统只差一点没给足的（贴着程序坞那边少给
  /// 1 点）也不写。差的不止一点（最小尺寸、App 当时太忙）照写，再按一次能补上；不能光看「差不多大」：
  /// 中间三分之一比两边宽一点，不写就留一条缝
  func needsResize(_ window: Window, current: CGRect, wanted: CGRect) -> Bool {
    guard current.size != wanted.size else { return false }
    return !entries.contains {
      $0.window == window && $0.placed == current && $0.asked == wanted.size
        && WindowPlacement.sizeMatches(current, wanted)
    }
  }

  /// 摆完：记下（挪到最后），超过上限扔最早的
  mutating func record(
    _ window: Window, owner: Int32, before: CGRect, placed: CGRect, asked: CGSize
  ) {
    entries.removeAll { $0.window == window }
    entries.append(
      Entry(window: window, owner: owner, before: before, placed: placed, asked: asked))
    if entries.count > Self.limit { entries.removeFirst(entries.count - Self.limit) }
  }

  /// 「还原」要的摆之前的框；没摆过是 nil。只看不忘：写成了再 forget
  func saved(_ window: Window) -> CGRect? {
    entries.last { $0.window == window }?.before
  }

  /// 还原成了，忘掉这扇
  mutating func forget(_ window: Window) { entries.removeAll { $0.window == window } }

  /// 扔掉已经退出的 App 的
  mutating func forget(where gone: (Int32) -> Bool) {
    entries.removeAll { gone($0.owner) }
  }

  mutating func forgetAll() { entries = [] }
}
