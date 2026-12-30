// 截图标注（值类型）：矩形、椭圆、箭头、直线（这两种拖中间的手柄弯成弧线）、画笔、荧光笔、文字、序号、马赛克、聚光灯
// （mac-whisker §6「工具」）。
// 坐标存整屏视图坐标（点，原点左下）：调整选区不丢标注（修旧版 #43）。屏幕显示（SelectionView 的标注层）和导出（render）
// 只走同一个 drawAll，所见即所得；马赛克从冻结帧取像素（涂黑直接填黑），所以导出、识字拿到的都是打码后的图（修旧版把原图拿去识字，#44）。
// 颜色是固定的 sRGB 值，不随深浅色变。除马赛克、聚光灯、荧光笔外都带 black 0.28 / blur 3 的阴影（白色标注在白底上也看得见）；
// 矩形、椭圆的阴影是垫在线下面的几圈描边（strokeHalo，样子一样，画起来不随大小变慢）。
// 每个工具记住自己上次的样式（Style.remembered / remember，存 Prefs.screenshotToolStyles）。

import AppKit
import CoreImage

/// Codable 是给截图历史用的（2026-10-26 拍板 A1：原图和标注分开存，才能回头接着改）：
/// 自动合成的格式拿 case 名和成员名当键，**这些名字进了磁盘，改名要连旧数据一起想清楚**（加 case、加带默认值的成员没问题）。
struct Annotation: Identifiable, Equatable, Codable, Sendable {
  /// 顺序即工具栏顺序和数字键（1–9、0）
  enum Tool: Int, CaseIterable {
    case rectangle = 1
    case ellipse, arrow, line, pen, highlighter, text, counter, mosaic, spotlight

    var title: String {
      switch self {
      case .rectangle: String(localized: "矩形")
      case .ellipse: String(localized: "椭圆")
      case .arrow: String(localized: "箭头")
      case .line: String(localized: "直线")
      case .pen: String(localized: "画笔")
      case .highlighter: String(localized: "荧光笔")
      case .text: String(localized: "文字")
      case .counter: String(localized: "序号")
      case .mosaic: String(localized: "打码")  // 2026-11-12 拍板 C1：马赛克和模糊合成一个工具（case 名进了磁盘，不改）
      case .spotlight: String(localized: "聚光灯")
      }
    }

    var symbol: String {
      switch self {
      case .rectangle: "rectangle"
      case .ellipse: "circle"
      case .arrow: "arrow.up.right"
      case .line: "line.diagonal"
      case .pen: "scribble.variable"
      case .highlighter: "highlighter"
      case .text: "t.square"  // textformat 在中文系统上画成「格式」两个字；带拉丁字母的不跟系统语言换字形
      case .counter: "1.circle"
      case .mosaic: "checkerboard.rectangle"
      case .spotlight: "circle.square.fill"
      }
    }

    /// 数字键：第 10 个是 0
    /// 马赛克、聚光灯没有颜色（托盘不出色点）
    var hasColor: Bool { self != .mosaic && self != .spotlight }

    /// 样式托盘的选项分段（Style.option 是下标，存进了磁盘，不能换顺序）；空 = 没有选项
    var optionTitles: [String] {
      switch self {
      // 不透明（2026-12-21 用户「加一档不透明」）：同色不透明的底 + 描边，当色块用；它是能挪开的标注，盖不住原图（要盖住用打码的涂黑）
      case .rectangle, .ellipse:
        [String(localized: "空心"), String(localized: "实心"), String(localized: "不透明")]
      case .arrow: [String(localized: "单头"), String(localized: "双头")]  // 2026-11-12 拍板 O4
      case .text: [String(localized: "无底"), String(localized: "描边"), String(localized: "底色")]
      // 涂黑（issue #105，2026-12-17 拍板）：不透明纯黑，导出、历史里那一块不留原图的像素
      case .mosaic: [String(localized: "像素"), String(localized: "模糊"), String(localized: "涂黑")]
      case .spotlight: [String(localized: "矩形"), String(localized: "椭圆")]  // 2026-12-30
      default: []
      }
    }

    /// 托盘上选项从左到右的顺序（optionTitles 的下标）：打码把模糊排前面（拍板 C1）、涂黑在最后，别的照下标
    var optionOrder: [Int] {
      self == .mosaic ? [1, 0, 2] : Array(optionTitles.indices)
    }

    /// 打码的「涂黑」（选项 2）：纯黑块，没有强弱——托盘上三档灰掉，滚轮不换档
    func blacksOut(_ style: Style) -> Bool { self == .mosaic && style.option == 2 }

    /// 能画成虚线的（2026-12-30；托盘末尾多一颗「虚线」）
    var hasDash: Bool { [.rectangle, .ellipse, .arrow, .line].contains(self) }

    /// 这个样式画成虚线看得出来：不透明的矩形、椭圆边和底同色，照实线画（托盘上「虚线」灰掉）
    func canDash(_ style: Style) -> Bool {
      hasDash && (self == .arrow || self == .line || style.option != 2)
    }

    /// 「更多样式」里粗细能调的范围（点；荧光笔是高）；不画线的 nil（文字有字号、序号拖角改大小）
    var widthRange: ClosedRange<CGFloat>? {
      switch self {
      case .rectangle, .ellipse, .arrow, .line, .pen: 1...20
      case .highlighter: 8...60
      default: nil
      }
    }

    var weightTitles: [String] {
      switch self {
      case .text: [String(localized: "小"), String(localized: "中"), String(localized: "大")]
      case .spotlight: [String(localized: "浅"), String(localized: "中"), String(localized: "深")]
      case .mosaic: [String(localized: "弱"), String(localized: "中"), String(localized: "强")]
      default: Weight.allCases.map(\.title)
      }
    }

    /// 拖出来的；文字、序号是单击放置
    var isDragDrawn: Bool { self != .text && self != .counter }
  }

  enum Shape: Equatable, Codable, Sendable {
    case rectangle(CGRect)
    case ellipse(CGRect)
    /// bend：弯箭头 / 弯直线的弧线中点（弯曲手柄）离弦中点的偏移，按弦记——dx 沿弦（from → to）、dy 在弦的左侧，单位是
    /// 弦长；.zero = 直的。存相对量：整条挪动、⌘D / ⌥ 复制、方向键、撤销都不用另算，拖两端时弯度跟着弦等比缩放、旋转
    case arrow(from: CGPoint, to: CGPoint, bend: CGVector = .zero)
    /// bend 同箭头
    case line(from: CGPoint, to: CGPoint, bend: CGVector = .zero)
    /// 画笔经过的点（调用方拖动时累点）
    case pen([CGPoint])
    case highlighter(from: CGPoint, to: CGPoint)
    /// origin：文字框左上角
    case text(String, origin: CGPoint)
    case counter(Int, center: CGPoint)
    case mosaic(CGRect)
    case spotlight(CGRect)
  }

  enum Palette: Int, CaseIterable, Codable, Sendable {
    case pink, red, orange, yellow, green, blue, black, white

    /// 颜色的名字（色点的旁白：「粉色」）
    var title: String {
      switch self {
      case .pink: String(localized: "粉色")
      case .red: String(localized: "红色")
      case .orange: String(localized: "橙色")
      case .yellow: String(localized: "黄色")
      case .green: String(localized: "绿色")
      case .blue: String(localized: "蓝色")
      case .black: String(localized: "黑色")
      case .white: String(localized: "白色")
      }
    }

    var color: NSColor {
      switch self {
      case .pink: AccentPalette.brandPink  // 品牌粉（标注颜色是内容色，不随强调色变）
      case .red: Self.srgb(0xFF3B30)
      case .orange: Self.srgb(0xFF9500)
      case .yellow: Self.srgb(0xFFCC00)
      case .green: Self.srgb(0x34C759)
      case .blue: Self.srgb(0x007AFF)
      case .black: Self.srgb(0x000000)
      case .white: Self.srgb(0xFFFFFF)
      }
    }

    static func srgb(_ rgb: Int) -> NSColor {
      NSColor(
        srgbRed: CGFloat(rgb >> 16 & 0xFF) / 255, green: CGFloat(rgb >> 8 & 0xFF) / 255,
        blue: CGFloat(rgb & 0xFF) / 255, alpha: 1)
    }

    /// 压在这个颜色上的字（底色文字、序号）：黄、白上用黑字，其余白字
    var ink: NSColor { self == .yellow || self == .white ? .black : .white }
  }

  enum Weight: Int, CaseIterable, Codable, Sendable {
    case small, medium, large

    var title: String {
      [String(localized: "细"), String(localized: "中"), String(localized: "粗")][rawValue]
    }
    var lineWidth: CGFloat { [2, 4, 6][rawValue] }
    var fontSize: CGFloat { [14, 20, 28][rawValue] }
    /// 马赛克每格的边长（点）
    var mosaicBlock: CGFloat { [6, 10, 16][rawValue] }
    /// 打码「模糊」的半径（点，高斯的 2σ；拍板 C3：弱档也要让 14 pt 的正文认不出）
    var blurRadius: CGFloat { [8, 12, 18][rawValue] }
    var counterDiameter: CGFloat { [20, 26, 34][rawValue] }
    var highlighterHeight: CGFloat { [12, 18, 26][rawValue] }
    /// 聚光灯外面压暗的程度
    var spotlightDim: CGFloat { [0.35, 0.5, 0.65][rawValue] }
  }

  /// 第一次用是红色中号（荧光笔黄色，打码是模糊）；option 是 Tool.optionTitles 的下标
  struct Style: Equatable, Codable, Sendable {
    var color = Palette.red
    var weight = Weight.medium
    var option = 0
    /// 文字的字号（pt，2026-11-12 拍板 A1）；nil = 按三档（weight.fontSize：14 / 20 / 28，之前存的文字标注、截图历史、
    /// 记住的样式都是这样）。可选的才能读旧数据：合成的 Codable 碰到缺的键只对可选成员不报错
    var fontSize: CGFloat?

    /// 吸管取的颜色（0xRRGGBB，sRGB；2026-11-12 拍板 O10）；nil = 用 color 那个预设色。可选的才能读旧数据（同 fontSize）
    var custom: Int?

    /// 虚线（矩形、椭圆、箭头、直线；2026-12-30）；nil = 实线。可选的才能读旧数据（同 fontSize）
    var dashed: Bool?

    /// 点线（2026-12-30，和虚线二选一）；nil = 不是。可选的才能读旧数据（同 fontSize）
    var dotted: Bool?

    /// 「更多样式」调的粗细（点：线宽、荧光笔的高；荧光笔贴着字行画时是那行字的高，2026-12-30）；nil = 按三档。
    /// 可选的才能读旧数据（同 fontSize）；点托盘上的三档会清掉它
    var width: CGFloat?

    /// 不透明度 0.1–1（2026-12-30）；nil = 不调：荧光笔 0.45，别的不透明。可选的才能读旧数据（同 fontSize）
    var opacity: Double?

    var lineWidth: CGFloat { width ?? weight.lineWidth }
    var highlighterHeight: CGFloat { width ?? weight.highlighterHeight }
    func alpha(for tool: Tool) -> CGFloat { opacity ?? (tool == .highlighter ? 0.45 : 1) }

    /// 回到三档里的一档：拖出来、调出来的大小都清掉
    mutating func pick(_ weight: Weight) {
      self.weight = weight
      diameter = nil
      width = nil
    }

    /// 点「虚线」/「点线」：再点一下回到实线
    mutating func toggleDash(dotted wantsDots: Bool) {
      let on = wantsDots ? dotted == true : dashed == true
      dashed = on || wantsDots ? nil : true
      dotted = on || !wantsDots ? nil : true
    }

    /// 改了选中的那条标注之后，记成这个工具的样式：这次没动粗细，就不把它自己的粗细带走
    /// （荧光笔贴着字行时那条的高是字给的，不是用户选的）
    func remembered(after old: Style, for tool: Tool, in defaults: UserDefaults = .standard)
      -> Style
    {
      guard width == old.width, width != nil else { return self }
      var kept = self
      kept.width = Self.remembered(for: tool, in: defaults).width
      return kept
    }

    /// 画出来的颜色：取过色就是取的那个，否则是预设色
    var paint: NSColor {
      custom.map { Palette.srgb($0) } ?? color.color
    }

    /// 压在这个颜色上的字（底色文字、序号）：预设色同 Palette.ink；取的颜色按亮度，亮的用黑字
    var ink: NSColor {
      custom.map { Self.luminance($0) > 0.6 ? .black : .white } ?? color.ink
    }

    /// 「描边」文字的外描边用黑的（白字、很亮的取色）；别的用白的
    var outlinesDark: Bool {
      custom.map { Self.luminance($0) > 0.85 } ?? (color == .white)
    }

    private static func luminance(_ rgb: Int) -> CGFloat {
      (0.299 * CGFloat(rgb >> 16 & 0xFF) + 0.587 * CGFloat(rgb >> 8 & 0xFF)
        + 0.114 * CGFloat(rgb & 0xFF)) / 255
    }

    /// 文字托盘里的字号档位（A− / A+ 走相邻的，数字弹出的菜单列这些）
    static let fontSizes: [CGFloat] = [12, 14, 16, 20, 24, 32, 40, 56, 72]

    /// 文字实际用的字号
    var textSize: CGFloat { fontSize ?? weight.fontSize }

    /// 拖角改过的序号直径（点，2026-11-12 用户要的：序号像矩形一样能拖着改大小）；nil = 按三档（weight.counterDiameter
    /// 20 / 26 / 34）。可选的才能读旧数据（同 fontSize）；点托盘上的三档会清掉它
    var diameter: CGFloat?

    /// 序号拖角能改到的大小
    static let diameterRange: ClosedRange<CGFloat> = 14...160

    /// 序号实际的直径
    var counterDiameter: CGFloat { diameter ?? weight.counterDiameter }

    /// 往大（step > 0）/ 往小换一档：文字换字号（不在档位上的旧字号先落到相邻的那档），别的工具换三档（到头不动）。
    /// A− / A+、⌘+ / ⌘−、滚轮都走这里（拍板 A2、O1）
    func stepped(_ step: Int, for tool: Tool) -> Style {
      guard !tool.blacksOut(self) else { return self }
      var next = self
      if tool == .text {
        let sizes = Self.fontSizes
        let size = textSize
        next.fontSize =
          step > 0
          ? sizes.first { $0 > size } ?? sizes.last! : sizes.last { $0 < size } ?? sizes.first!
      } else if tool == .counter, let diameter {
        // 拖角改过大小的序号：滚轮按 1.25 倍一档放大缩小（三档不管用了）
        next.diameter = min(
          max(
            (diameter * pow(1.25, CGFloat(step.signum()))).rounded(), Self.diameterRange.lowerBound),
          Self.diameterRange.upperBound)
      } else if let width, let range = tool.widthRange {
        // 调过粗细的：同序号，按 1.25 倍一档，至少动半点
        let scaled = width * pow(1.25, CGFloat(step.signum()))
        next.width = min(max((scaled * 2).rounded() / 2, range.lowerBound), range.upperBound)
      } else {
        next.weight = Weight(rawValue: min(max(weight.rawValue + step.signum(), 0), 2))!
      }
      return next
    }

    /// 这个工具上次用的样式
    static func remembered(for tool: Tool, in defaults: UserDefaults = .standard) -> Style {
      saved(in: defaults)[String(tool.rawValue)]
        ?? (tool == .highlighter
          ? Style(color: .yellow) : tool == .mosaic ? Style(option: 1) : Style())
    }

    static func remember(_ style: Style, for tool: Tool, in defaults: UserDefaults = .standard) {
      var styles = saved(in: defaults)
      styles[String(tool.rawValue)] = style
      if let data = try? JSONEncoder().encode(styles) {
        defaults.set(data, forKey: Prefs.screenshotToolStyles)
      }
    }

    private static func saved(in defaults: UserDefaults) -> [String: Style] {
      defaults.data(forKey: Prefs.screenshotToolStyles)
        .flatMap { try? JSONDecoder().decode([String: Style].self, from: $0) } ?? [:]
    }
  }

  /// 选中标注的调整手柄：矩形类四角 + 四条边的中点，线类两端，箭头、直线还有弧线中点（bend，拖它弯曲）
  enum Handle {
    case start, end, bend, topLeft, topRight, bottomLeft, bottomRight, top, bottom, left, right

    /// 矩形类的手柄对应选区的哪个手柄（改大小复用选区那套几何）；线类的 nil
    var box: RegionSelector.Handle? {
      switch self {
      case .topLeft: .topLeft
      case .topRight: .topRight
      case .bottomLeft: .bottomLeft
      case .bottomRight: .bottomRight
      case .top: .top
      case .bottom: .bottom
      case .left: .left
      case .right: .right
      case .start, .end, .bend: nil
      }
    }
  }

  /// 边短于它时不给那条边的中点手柄（和两头的角挤在一起，点不准）
  static let edgeHandleMinimum: CGFloat = 24

  var id = UUID()
  var shape: Shape
  var style = Style()

  var tool: Tool {
    switch shape {
    case .rectangle: .rectangle
    case .ellipse: .ellipse
    case .arrow: .arrow
    case .line: .line
    case .pen: .pen
    case .highlighter: .highlighter
    case .text: .text
    case .counter: .counter
    case .mosaic: .mosaic
    case .spotlight: .spotlight
    }
  }

  // MARK: 几何

  /// 画出来占的范围（含线宽、箭头，不含阴影），用来画选中框、点中文字和马赛克
  var bounds: CGRect {
    let width = style.lineWidth
    switch shape {
    case .rectangle(let rect), .ellipse(let rect):
      return rect.insetBy(dx: -width / 2, dy: -width / 2)
    case .arrow(let from, let to, let bend):
      // 弯的：弧线会鼓出两端围成的框，按弧线的外框算
      let pad = max(Self.arrowWing(from: from, to: to, width: width, bend: bend), width)
      return Self.curveBox(from, to, bend).insetBy(dx: -pad, dy: -pad)
    case .line(let from, let to, let bend):
      return Self.curveBox(from, to, bend).insetBy(dx: -width / 2, dy: -width / 2)
    case .highlighter(let from, let to):
      let half = style.highlighterHeight / 2
      return Self.box(from, to).insetBy(dx: -half, dy: -half)
    case .pen(let points):
      let xs = points.map(\.x)
      let ys = points.map(\.y)
      guard let minX = xs.min(), let maxX = xs.max(), let minY = ys.min(), let maxY = ys.max()
      else { return .null }
      return CGRect(x: minX, y: minY, width: maxX - minX, height: maxY - minY)
        .insetBy(dx: -width / 2, dy: -width / 2)
    case .text(let string, let origin):
      // 有的字形（泰文声调、斜体）会画出文字框：按字号留边（至少盖住底色块），局部重画不留残影、不被裁掉
      let pad = max(style.textSize / 3, Self.platePadding.width)
      return Self.textFrame(string, origin: origin, size: style.textSize).insetBy(
        dx: -pad, dy: -pad)
    case .counter(_, let center):
      let radius = style.counterDiameter / 2 + 1  // 白描边一半在圆外
      return CGRect(
        x: center.x - radius, y: center.y - radius, width: radius * 2, height: radius * 2)
    case .mosaic(let rect), .spotlight(let rect):
      return rect
    }
  }

  /// 连阴影一起占的范围：局部重画按它来，不然挪走后留下一圈阴影残影。聚光灯是它的洞：洞外的压暗铺满压暗范围（选区）、
  /// 只随压暗的档（见 dimLevel）和压暗范围（见 dimChange）变，挪洞、改洞只重画洞（屏幕上压暗在标注层下面的图层里，
  /// 重画的只是洞里垫底的标注补的那层压暗）
  var drawBounds: CGRect {
    switch tool {
    case .mosaic, .highlighter, .spotlight: bounds
    default: bounds.insetBy(dx: -Self.shadowReach, dy: -Self.shadowReach)
    }
  }

  /// 画笔拖动中往后接了点（previous 的点是现在的开头）时要重画的那一截：penPath 只有收尾变了（原来最后一段直线换成
  /// 曲线 + 新的收尾直线），都在倒数第三个旧点起的这些点围成的范围里（含线宽、阴影）。不是接着画的 = nil，按整条重画。
  /// 整条笔迹的外框在 5K 屏上可能是大半屏，每动一下都重画太慢
  func penGrowth(from previous: Annotation) -> CGRect? {
    guard case .pen(let points) = shape, case .pen(let old) = previous.shape,
      style == previous.style, old.count >= 2, points.count > old.count, points.starts(with: old)
    else { return nil }
    let tail = points[(old.count - 2)...]
    let xs = tail.map(\.x)
    let ys = tail.map(\.y)
    guard let minX = xs.min(), let maxX = xs.max(), let minY = ys.min(), let maxY = ys.max()
    else { return nil }
    let pad = style.lineWidth / 2 + Self.shadowReach
    return CGRect(x: minX, y: minY, width: maxX - minX, height: maxY - minY)
      .insetBy(dx: -pad, dy: -pad)
  }

  /// 聚光灯压暗的档（最后一个聚光灯的；没有 = nil）。它变了，局部重画的调用方要整块重画
  static func dimLevel(of annotations: [Annotation]) -> Weight? {
    annotations.last { $0.tool == .spotlight }?.style.weight
  }

  /// 压暗范围（选区）从 old 变到 new 时要重画的几条：每条边新旧位置之间、横跨两个选区的并集（盖住两者不重合的部分；
  /// 拖边、平移时每次只有几点宽）
  static func dimChange(from old: CGRect, to new: CGRect) -> [CGRect] {
    let union = old.union(new)
    let columns = [(old.minX, new.minX), (old.maxX, new.maxX)].filter { $0 != $1 }.map {
      CGRect(x: min($0, $1), y: union.minY, width: abs($0 - $1), height: union.height)
    }
    let rows = [(old.minY, new.minY), (old.maxY, new.maxY)].filter { $0 != $1 }.map {
      CGRect(x: union.minX, y: min($0, $1), width: union.width, height: abs($0 - $1))
    }
    return columns + rows
  }

  /// 画的层次（drawAll 的顺序）：马赛克 → 聚光灯 → 其余 → 序号
  private var layer: Int {
    switch tool {
    case .mosaic: 0
    case .spotlight: 1
    case .counter: 3
    default: 2
    }
  }

  /// 点中的最上面那条：按画的层次倒着找（序号压在后画的标注上面，马赛克、聚光灯垫在最下面），同一层后画的在上
  static func topmost(in annotations: [Annotation], at point: CGPoint) -> Annotation? {
    annotations.reversed().filter { $0.contains(point) }.max { $0.layer < $1.layer }
  }

  // MARK: 待在框里（2026-12-28 用户「截图的工具会超出框选容器」：看见的和出图的一样，框外不画）

  /// 形状本身占的范围，不含线宽、箭头留的边
  private var core: CGRect {
    switch shape {
    case .rectangle(let rect), .ellipse(let rect), .mosaic(let rect), .spotlight(let rect): rect
    case .arrow(let from, let to, let bend), .line(let from, let to, let bend):
      Self.curveBox(from, to, bend)
    case .highlighter(let from, let to): Self.box(from, to)
    case .pen, .text, .counter: bounds
    }
  }

  /// 在 area（选区、裁剪框或整张图）里能画到哪：矩形、椭圆、箭头、直线往里让半个线宽（贴着边停住时线是整条的），序号让出
  /// 半径；别的就是 area。area 太小让不出来时不让
  static func room(for tool: Tool, style: Style, in area: CGRect) -> CGRect {
    let inset: CGFloat =
      switch tool {
      case .rectangle, .ellipse, .arrow, .line: style.lineWidth / 2
      case .counter: style.counterDiameter / 2 + 1  // 白描边一半在圆外
      default: 0
      }
    let room = area.insetBy(dx: inset, dy: inset)
    return room.isNull || room.isEmpty ? area : room
  }

  static func limited(_ point: CGPoint, to room: CGRect) -> CGPoint {
    CGPoint(
      x: min(max(point.x, room.minX), room.maxX), y: min(max(point.y, room.minY), room.maxY))
  }

  /// 方向不变，缩短到终点落在 room 里（start 要在 room 里；⇧ 的 45° 线贴边时角度不能变）
  private static func shortened(_ start: CGPoint, _ end: CGPoint, in room: CGRect) -> CGPoint {
    // 差不到 0.01 点的不算出去：水平线的 sin 不是整 0，起点又正好在边上时会被缩成一个点
    func fraction(_ from: CGFloat, _ to: CGFloat, _ low: CGFloat, _ high: CGFloat) -> CGFloat {
      to > high + 0.01
        ? (high - from) / (to - from) : to < low - 0.01 ? (low - from) / (to - from) : 1
    }
    let t = max(
      0,
      min(
        fraction(start.x, end.x, room.minX, room.maxX),
        fraction(start.y, end.y, room.minY, room.maxY)))
    return CGPoint(x: start.x + (end.x - start.x) * t, y: start.y + (end.y - start.y) * t)
  }

  /// 挪、复制之后至少留 8 点在 area 里：框外不画，整个挪出去的话取消选中就看不见、也点不中了。够的原样返回。
  /// ponytail: 按外框算，斜线、椭圆只剩外框的角在里面时还是看不见（⌘Z 能退回来）；要准就按画出来的线算
  func kept(in area: CGRect) -> Annotation {
    let box = core
    func shift(_ low: CGFloat, _ high: CGFloat, _ from: CGFloat, _ to: CGFloat) -> CGFloat {
      let keep = min(8, (to - from) / 2)
      return max(from + keep - high, 0) + min(to - keep - low, 0)
    }
    let delta = CGSize(
      width: shift(box.minX, box.maxX, area.minX, area.maxX),
      height: shift(box.minY, box.maxY, area.minY, area.maxY))
    return delta == .zero ? self : offset(by: delta)
  }

  /// 选中框画多大（不含外扩的 3 点）：有手柄的是整个外框（手柄在哪、框就到哪，伸到框外的照样抓得住、拖得回来）；
  /// 文字、画笔没有手柄，只框看得见的那一块，整个在外面时才画全
  func outline(in area: CGRect) -> CGRect {
    let visible = bounds.intersection(area)
    return handles.isEmpty && !visible.isEmpty ? visible : bounds
  }

  /// 点中了哪条（截图遮罩、标注窗口共用）：area 里是最上面那条；area 外什么都没画，只认选中的那条画着选中框的地方——
  /// 别的看不见，不能挡着在框外重新框
  static func hit(
    in annotations: [Annotation], at point: CGPoint, area: CGRect, selected: UUID?
  ) -> Annotation? {
    guard !area.contains(point) else { return topmost(in: annotations, at: point) }
    return annotations.first { $0.id == selected }.flatMap {
      $0.outline(in: area).insetBy(dx: -4, dy: -4).contains(point) && $0.contains(point) ? $0 : nil
    }
  }

  /// 点中它没有：空心矩形 / 椭圆和聚光灯只认边线（里面点不中，免得挡住下面的标注、聚光灯里还要接着画），
  /// 线类认线（箭头连箭头），实心形状、文字、序号、马赛克认整块
  func contains(_ point: CGPoint, tolerance: CGFloat = 4) -> Bool {
    let width = style.lineWidth
    let filled = style.option != 0  // 只有矩形、椭圆用：实心、不透明都认整块
    switch shape {
    case .rectangle(let rect) where filled:
      return rect.insetBy(dx: -width / 2 - tolerance, dy: -width / 2 - tolerance).contains(point)
    case .rectangle(let rect):
      return Self.onEdge(point, of: rect, reach: width / 2 + tolerance)
    case .spotlight(let rect):
      return Self.onEdge(point, of: rect, reach: tolerance + 2)
    case .ellipse(let rect):
      let rx = max(rect.width / 2, 0.5)
      let ry = max(rect.height / 2, 0.5)
      let k = hypot((point.x - rect.midX) / rx, (point.y - rect.midY) / ry)
      // 到椭圆线的距离按短半轴近似（长轴两端偏宽容）
      let distance = (k - 1) * min(rx, ry)
      return filled ? distance <= width / 2 + tolerance : abs(distance) <= width / 2 + tolerance
    case .arrow(let from, let to, let bend), .line(let from, let to, let bend):
      // 先按外框（盖住线和箭头，见 bounds）排除：每次鼠标移动都要问一遍所有标注，弯的逐段量距离、建轮廓要几十微秒
      guard bounds.insetBy(dx: -tolerance, dy: -tolerance).contains(point) else { return false }
      // 弯的认弧线（按 curvePoints 的折线算，直的就是那一段），箭头再认箭头
      let line = Self.curvePoints(from, to, bend)
      return zip(line, line.dropFirst()).contains {
        Self.distance(from: point, toSegment: $0, $1) <= width / 2 + tolerance
      }
        || tool == .arrow
          && (style.option == 1
            ? Self.doubleArrowContains(point, from: from, to: to, width: width, bend: bend)
            : Self.arrowPath(from: from, to: to, width: width, bend: bend)?.contains(point) == true)
    case .highlighter(let from, let to):
      return Self.distance(from: point, toSegment: from, to)
        <= style.highlighterHeight / 2 + tolerance
    case .pen(let points):
      let reach = width / 2 + tolerance
      guard let first = points.first else { return false }
      return hypot(point.x - first.x, point.y - first.y) <= reach
        || zip(points, points.dropFirst()).contains {
          Self.distance(from: point, toSegment: $0, $1) <= reach
        }
    case .counter(_, let center):
      return hypot(point.x - center.x, point.y - center.y)
        <= style.counterDiameter / 2 + tolerance
    case .text, .mosaic:
      return bounds.insetBy(dx: -tolerance, dy: -tolerance).contains(point)
    }
  }

  /// 小到看不出来的（误点）不留
  var isMeaningful: Bool {
    switch shape {
    case .rectangle(let rect), .ellipse(let rect), .mosaic(let rect), .spotlight(let rect):
      rect.width >= 3 && rect.height >= 3
    case .arrow(let from, let to, _), .line(let from, let to, _), .highlighter(let from, let to):
      hypot(to.x - from.x, to.y - from.y) >= 6
    case .pen(let points):
      points.count >= 2 && max(bounds.width, bounds.height) - style.lineWidth >= 3
    case .text(let string, _): !string.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
    case .counter: true
    }
  }

  func offset(by delta: CGSize) -> Annotation {
    let shift = { (point: CGPoint) in
      CGPoint(x: point.x + delta.width, y: point.y + delta.height)
    }
    var moved = self
    switch shape {
    case .rectangle(let rect), .ellipse(let rect), .mosaic(let rect), .spotlight(let rect):
      moved.shape = Self.boxed(tool, rect.offsetBy(dx: delta.width, dy: delta.height))
    case .arrow(let from, let to, _), .line(let from, let to, _), .highlighter(let from, let to):
      moved.shape = Self.segment(tool, from: shift(from), to: shift(to), bend: bend)
    case .pen(let points): moved.shape = .pen(points.map(shift))
    case .text(let string, let origin): moved.shape = .text(string, origin: shift(origin))
    case .counter(let number, let center): moved.shape = .counter(number, center: shift(center))
    }
    return moved
  }

  /// 复制一份（新 id）：⌘D 往右下偏 12，⌥ 拖动传 .zero。序号的编号不变，要不要换由调用方决定
  func duplicated(offset delta: CGSize = CGSize(width: 12, height: -12)) -> Annotation {
    var copy = offset(by: delta)
    copy.id = UUID()
    return copy
  }

  /// 选中时的调整手柄：矩形类四角 + 边中点（边短于 edgeHandleMinimum 的不给，2026-11-12 拍板 B1），序号四角，线类两端；箭头、直线还有弧线中点（弯曲手柄，直的在弦中点：CleanShot 也是直的就给，
  /// 看得见才知道能弯），弦短于 32 点的不给（直的中点离两端不到 16 点，和端点手柄挤在一起）。只看弦、不看弧线中点离两端
  /// 多远：拖着弯曲手柄往一端靠时它不会在光标下消失；荧光笔不弯；文字、画笔只能拖动（空）
  var handles: [(Handle, CGPoint)] { handles(zoom: 1) }

  /// 同 handles；zoom：屏幕上每点画多大（长图缩小着看时边中点按屏幕上的边长判断给不给，不然和角挤成一团）
  func handles(zoom: CGFloat) -> [(Handle, CGPoint)] {
    switch shape {
    case .rectangle(let rect), .ellipse(let rect), .mosaic(let rect), .spotlight(let rect):
      let minimum = Self.edgeHandleMinimum / max(zoom, 0.01)
      let wide = rect.width >= minimum
      let tall = rect.height >= minimum
      return [
        (.topLeft, CGPoint(x: rect.minX, y: rect.maxY)),
        (.topRight, CGPoint(x: rect.maxX, y: rect.maxY)),
        (.bottomLeft, CGPoint(x: rect.minX, y: rect.minY)),
        (.bottomRight, CGPoint(x: rect.maxX, y: rect.minY)),
      ]
        + (wide
          ? [
            (.top, CGPoint(x: rect.midX, y: rect.maxY)),
            (.bottom, CGPoint(x: rect.midX, y: rect.minY)),
          ]
          : [])
        + (tall
          ? [
            (.left, CGPoint(x: rect.minX, y: rect.midY)),
            (.right, CGPoint(x: rect.maxX, y: rect.midY)),
          ]
          : [])
    case .arrow(let from, let to, let bend), .line(let from, let to, let bend):
      let roomy = hypot(to.x - from.x, to.y - from.y) >= 32
      return [(.start, from), (.end, to)]
        + (roomy ? [(.bend, Self.curveMidpoint(from: from, to: to, bend: bend))] : [])
    case .highlighter(let from, let to):
      return [(.start, from), (.end, to)]
    case .counter(_, let center):
      // 外切正方形的四个角：拖哪个角都是以圆心为准改直径（同矩形的角手柄、光标）
      let radius = style.counterDiameter / 2
      return [
        (.topLeft, CGPoint(x: center.x - radius, y: center.y + radius)),
        (.topRight, CGPoint(x: center.x + radius, y: center.y + radius)),
        (.bottomLeft, CGPoint(x: center.x - radius, y: center.y - radius)),
        (.bottomRight, CGPoint(x: center.x + radius, y: center.y - radius)),
      ]
    case .pen, .text: return []
    }
  }

  /// 拖手柄改大小：矩形类同选区的手柄（RegionSelector.resized）——角改宽高、边中点只改那条边，对边不动（拖过头会翻过去）；
  /// ⇧ 拖角保持原来的长宽比（拖边时不管 ⇧），⌥（fromCenter）中心不动、对边反向一起动（2026-11-12 拍板 B2 B3）。
  /// 线类另一端不动、⇧ 吸 45°（箭头、直线的弯度跟着弦等比变）；弯曲手柄见 curveBend（⇧ 对称的弧）。不认的手柄原样返回。
  /// 拖不出 area（同画的时候，见 room）；本来就伸在外面的（选区变小了）只是不能更出去，不会一按住就跳回边上
  func resized(
    _ handle: Handle, to point: CGPoint, constrained: Bool, fromCenter: Bool = false,
    within area: CGRect = .infinite
  ) -> Annotation {
    var next = self
    let limit = Self.room(for: tool, style: style, in: area).union(core)
    let target = Self.limited(point, to: limit)
    switch (shape, handle) {
    case (.rectangle(let rect), _), (.ellipse(let rect), _), (.mosaic(let rect), _),
      (.spotlight(let rect), _):
      guard let box = handle.box else { return self }
      let corner = (box.movesMinX || box.movesMaxX) && (box.movesMinY || box.movesMaxY)
      let ratio = constrained && corner && rect.height > 0 ? rect.width / rect.height : nil
      next.shape = Self.boxed(
        tool,
        RegionSelector.resized(
          rect, box, to: target, within: limit, ratio: ratio, fromCenter: fromCenter))
    case (.arrow(let from, let to, _), .bend), (.line(let from, let to, _), .bend):
      next.shape = Self.segment(
        tool, from: from, to: to,
        bend: Self.curveBend(from: from, to: to, through: target, constrained: constrained))
    case (.counter(_, let center), .topLeft), (.counter(_, let center), .topRight),
      (.counter(_, let center), .bottomLeft), (.counter(_, let center), .bottomRight):
      // 圆心不动，直径 = 拖到的点离圆心横竖较远的那个 × 2（角跟着光标走），夹在 diameterRange 里；伸出 area 的只裁画面
      let reach = max(abs(point.x - center.x), abs(point.y - center.y))
      next.style.diameter = min(
        max((reach * 2).rounded(), Style.diameterRange.lowerBound), Style.diameterRange.upperBound)
    case (.arrow(_, let to, _), .start), (.line(_, let to, _), .start),
      (.highlighter(_, let to), .start):
      next.shape = Self.segment(
        tool, from: constrained ? Self.shortened(to, Self.snapped(to, point), in: limit) : target,
        to: to, bend: bend)
    case (.arrow(let from, _, _), .end), (.line(let from, _, _), .end),
      (.highlighter(let from, _), .end):
      next.shape = Self.segment(
        tool, from: from,
        to: constrained ? Self.shortened(from, Self.snapped(from, point), in: limit) : target,
        bend: bend)
    default:
      return self
    }
    return next
  }

  /// 拉直（双击弯曲手柄）：两端不动；别的工具原样返回
  var straightened: Annotation {
    var next = self
    switch shape {
    case .arrow(let from, let to, _), .line(let from, let to, _):
      next.shape = Self.segment(tool, from: from, to: to)
    default: break
    }
    return next
  }

  /// 箭头、直线的弯度（别的工具 .zero）
  private var bend: CGVector {
    switch shape {
    case .arrow(_, _, let bend), .line(_, _, let bend): bend
    default: .zero
    }
  }

  /// 拖动画出的形状（文字、序号是单击放置，返回 nil；画笔先给起止两点，由调用方累点）。
  /// constrained（按住 ⇧）：矩形类变正方形 / 正圆，线类吸附到 45° 的倍数；fromCenter（按住 ⌥）：矩形类以起点为中心
  /// （同选区，RegionSelector.drawn），线类不管它。room（见 room(for:style:in:)）：画到边上就停住，⇧ 时整个等比缩；画笔照手走
  static func shape(
    for tool: Tool, from start: CGPoint, to end: CGPoint, constrained: Bool,
    fromCenter: Bool = false, within room: CGRect = .infinite
  ) -> Shape? {
    let anchor = limited(start, to: room)
    switch tool {
    case .rectangle, .ellipse, .mosaic, .spotlight:
      return boxed(
        tool,
        RegionSelector.drawn(
          from: anchor, to: end, ratio: constrained ? 1 : nil, fromCenter: fromCenter,
          within: room))
    case .arrow, .line, .highlighter:
      return segment(
        tool, from: anchor,
        to: constrained
          ? shortened(anchor, snapped(anchor, end), in: room) : limited(end, to: room))
    case .pen: return .pen([start, end])
    case .text, .counter: return nil
    }
  }

  /// 单击放下的序号，编号接着现有最大的；贴着 area 的边点时往里挪到整个圆都在里面
  static func counter(
    at point: CGPoint, style: Style, in annotations: [Annotation], area: CGRect
  ) -> Annotation {
    Annotation(
      shape: .counter(
        nextCounter(in: annotations),
        center: limited(point, to: room(for: .counter, style: style, in: area))), style: style)
  }

  /// 序号换成 number（选中序号时托盘上的 − / +，拍板 O2；1–99）；别的工具原样返回
  func renumbered(_ number: Int) -> Annotation {
    guard case .counter(_, let center) = shape else { return self }
    var next = self
    next.shape = .counter(min(max(number, 1), 99), center: center)
    return next
  }

  /// 下一个序号：现有最大的 + 1
  static func nextCounter(in annotations: [Annotation]) -> Int {
    let numbers = annotations.compactMap { annotation -> Int? in
      if case .counter(let number, _) = annotation.shape { number } else { nil }
    }
    return (numbers.max() ?? 0) + 1
  }

  private static func box(_ a: CGPoint, _ b: CGPoint) -> CGRect {
    CGRect(x: min(a.x, b.x), y: min(a.y, b.y), width: abs(b.x - a.x), height: abs(b.y - a.y))
  }

  /// 矩形类工具的形状（别的工具不会走到这里）
  private static func boxed(_ tool: Tool, _ rect: CGRect) -> Shape {
    switch tool {
    case .ellipse: .ellipse(rect)
    case .mosaic: .mosaic(rect)
    case .spotlight: .spotlight(rect)
    default: .rectangle(rect)
    }
  }

  /// 线类工具的形状（别的工具不会走到这里；bend 只有箭头、直线用，荧光笔不弯）
  private static func segment(_ tool: Tool, from: CGPoint, to: CGPoint, bend: CGVector = .zero)
    -> Shape
  {
    switch tool {
    case .line: .line(from: from, to: to, bend: bend)
    case .highlighter: .highlighter(from: from, to: to)
    default: .arrow(from: from, to: to, bend: bend)
    }
  }

  /// end 绕 start 吸到 45° 的倍数，长度不变
  private static func snapped(_ start: CGPoint, _ end: CGPoint) -> CGPoint {
    let angle = (atan2(end.y - start.y, end.x - start.x) / (.pi / 4)).rounded() * (.pi / 4)
    let length = hypot(end.x - start.x, end.y - start.y)
    return CGPoint(x: start.x + cos(angle) * length, y: start.y + sin(angle) * length)
  }

  private static func onEdge(_ point: CGPoint, of rect: CGRect, reach: CGFloat) -> Bool {
    let inner = rect.insetBy(dx: reach, dy: reach)
    return rect.insetBy(dx: -reach, dy: -reach).contains(point)
      && (inner.isNull || inner.isEmpty || !inner.contains(point))
  }

  // MARK: 文字

  /// SF Pro Rounded semibold（中文回退到苹方，没有圆体）
  static func font(size: CGFloat) -> NSFont {
    rounded(size: size, weight: .semibold)
  }

  /// SF Pro Rounded（文字标注、录屏的按键胶囊 InputOverlay 共用）
  static func rounded(size: CGFloat, weight: NSFont.Weight) -> NSFont {
    let font = NSFont.systemFont(ofSize: size, weight: weight)
    return font.fontDescriptor.withDesign(.rounded).flatMap { NSFont(descriptor: $0, size: size) }
      ?? font
  }

  /// 文字框（origin 是左上角）。空串和末尾换行也留出一行的高度（输入框里光标要有地方）
  static func textFrame(_ string: String, origin: CGPoint, size fontSize: CGFloat) -> CGRect {
    let measured = string.isEmpty || string.hasSuffix("\n") ? string + " " : string
    let size = NSAttributedString(string: measured, attributes: [.font: font(size: fontSize)])
      .boundingRect(
        with: CGSize(width: CGFloat.greatestFiniteMagnitude, height: .greatestFiniteMagnitude),
        options: [.usesLineFragmentOrigin, .usesFontLeading]
      ).size
    return CGRect(
      x: origin.x, y: origin.y - ceil(size.height), width: ceil(size.width),
      height: ceil(size.height))
  }

  /// 「描边」样式的外描边：字宽 1/7（一半压在字里，随后填上的字把它盖住），白色（白字用黑）。输入框所见即所得也用它
  static func outlineAttributes(_ style: Style) -> [NSAttributedString.Key: Any] {
    [
      .font: font(size: style.textSize), .strokeWidth: 100.0 / 7,
      .strokeColor: style.outlinesDark ? NSColor.black : NSColor.white,
    ]
  }

  /// 「底色」样式的色块：文字框左右各留 6、上下各留 2，圆角 6（输入框所见即所得也用它）
  static let platePadding = CGSize(width: 6, height: 2)
  static func textPlate(_ frame: CGRect) -> CGRect {
    frame.insetBy(dx: -platePadding.width, dy: -platePadding.height)
  }

  // MARK: 绘制

  /// 阴影模糊半径（点）和它最远能画到的地方（高斯拖尾，留足了才不会在局部重画时留残影）
  private static let shadowBlur: CGFloat = 3
  private static let shadowReach: CGFloat = 8
  private static let shadowColor = NSColor.black.withAlphaComponent(0.28)

  /// 文字输入框用的同一个阴影（所见即所得）
  static var textShadow: NSShadow {
    let shadow = NSShadow()
    shadow.shadowBlurRadius = shadowBlur
    shadow.shadowColor = shadowColor
    return shadow
  }

  /// 画一组标注（视图坐标的上下文；导出时由 render 把上下文变换成视图坐标）。屏幕上的标注层和导出都只调它。
  /// 顺序固定：荧光笔垫底（见 drawBackdrop）→ 马赛克 → 合成一层的聚光灯 → 其余按列表顺序 → 序号永远最上。
  /// dirty：局部重画的范围，只画碰到它的（聚光灯压暗铺满整个压暗范围，有就总会画）。
  /// spotlightBounds：聚光灯压暗的范围。屏幕上传选区（选区外已经有遮罩的暗色蒙层，不再叠一层）；
  /// nil = 整个视图（导出的位图本来就只有选区那么大）。
  /// dimsUnderlaysOnly：屏幕上压暗由标注层下面的图层画（SelectionView，拖选区时只换路径，不重画这一层），这里只给画在
  /// 这一层里、本该压在暗色下面的（荧光笔垫的底、马赛克）补上同样的压暗，合起来和导出一样。
  /// shadowScale：Quartz 的阴影参数不跟 CTM 走——视图 / 图层的上下文按点算（系统设了基础变换），
  /// 自建位图按像素算，所以 render 要传每点几像素，屏幕上传 1
  static func drawAll(
    _ annotations: [Annotation], in context: CGContext, image: CGImage, viewSize: CGSize,
    shadowScale: CGFloat, dirty: CGRect? = nil, spotlightBounds: CGRect? = nil,
    dimsUnderlaysOnly: Bool = false
  ) {
    let shown =
      dirty.map { dirty in annotations.filter { $0.drawBounds.intersects(dirty) } } ?? annotations
    for annotation in shown where annotation.tool == .highlighter {
      annotation.banded(in: context) {
        annotation.drawBackdrop(in: context, image: image, viewSize: viewSize)
      }
    }
    for annotation in shown where annotation.layer == 0 {
      annotation.draw(in: context, image: image, viewSize: viewSize, shadowScale: shadowScale)
    }
    let spotlights = annotations.filter { $0.layer == 1 }
    let dimBounds = spotlightBounds ?? CGRect(origin: .zero, size: viewSize)
    if !dimsUnderlaysOnly {
      drawSpotlights(spotlights, in: context, bounds: dimBounds)
    } else if !spotlights.isEmpty {
      // 垫底的几块合成一个区域再压暗一次（马赛克压着荧光笔时重叠处不压两遍）
      let underlays = shown.compactMap(\.underlayRegion)
      if let first = underlays.first {
        context.saveGState()
        context.addPath(underlays.dropFirst().reduce(first) { $0.union($1) })
        context.clip()
        drawSpotlights(spotlights, in: context, bounds: dimBounds)
        context.restoreGState()
      }
    }
    for layer in 2...3 {
      for annotation in shown where annotation.layer == layer {
        annotation.draw(in: context, image: image, viewSize: viewSize, shadowScale: shadowScale)
      }
    }
  }

  /// 画在标注层里、本该压在聚光灯暗色下面的那块：马赛克的范围、荧光笔垫的底（笔迹）。其余 nil
  private var underlayRegion: CGPath? {
    switch shape {
    case .mosaic(let rect): CGPath(rect: rect, transform: nil)
    case .highlighter(let from, let to):
      Self.segmentPath(from, to).copy(
        strokingWithWidth: style.highlighterHeight, lineCap: .butt, lineJoin: .miter,
        miterLimit: 10)
    default: nil
    }
  }

  /// 这条标注把底下的字整个盖住的地方（打码、不透明的矩形和椭圆）：截图翻译不认、不发出去、不往里排译文
  var cover: CGRect? {
    switch shape {
    case .mosaic(let rect): rect
    // 「更多样式」里调成半透明的，底下的字还看得见，不算盖住
    case .rectangle(let rect), .ellipse(let rect):
      style.option == 2 && style.alpha(for: tool) >= 1 ? rect : nil
    default: nil
    }
  }

  private func draw(in context: CGContext, image: CGImage, viewSize: CGSize, shadowScale: CGFloat) {
    // 调过不透明度的整条先合成一层再半透地盖上去（2026-12-30）：线和底、线和阴影叠着的地方不会更深。荧光笔本来就是
    // 半透着正片叠底（drawInk 自己用这个值），打码、聚光灯没有这一项
    let opacity = tool == .highlighter || !tool.hasColor ? 1 : style.alpha(for: tool)
    if opacity < 1 {
      context.saveGState()
      context.setAlpha(opacity)
      context.beginTransparencyLayer(in: drawBounds, auxiliaryInfo: nil)
    }
    defer {
      if opacity < 1 {
        context.endTransparencyLayer()
        context.restoreGState()
      }
    }
    // 实心矩形 / 椭圆：先铺 0.28 的底（不透明那档铺满色；不带阴影，免得底下透出一片灰；铺满整块，不切条），再描带阴影的边
    if style.option != 0, let path = boxPath {
      context.setFillColor(style.paint.withAlphaComponent(style.option == 2 ? 1 : 0.28).cgColor)
      context.addPath(path)
      context.fillPath()
    }
    // 箭头、弯直线的轮廓只建一次：切条时每条都画一遍，弯箭头要沿弧线采样几百个点、弯直线要描一遍整条曲线
    // （长弧切出近百条，每条重建拖着就掉帧）
    let width = style.lineWidth
    let dashes = isDashed ? dashedInk : nil
    let ink: CGPath? =
      switch shape {
      case _ where dashes != nil: dashes
      case .arrow(let from, let to, let bend):
        Self.arrowInk(from: from, to: to, width: width, bend: bend, double: style.option == 1)
      case .line(let from, let to, let bend) where bend != .zero:
        Self.curvedLinePath(from: from, to: to, width: width, bend: bend)
      default: nil
      }
    banded(in: context) {
      drawInk(in: context, image: image, viewSize: viewSize, shadowScale: shadowScale, ink: ink)
    }
  }

  /// 矩形（圆角 3）/ 椭圆的路径；别的工具 nil
  private var boxPath: CGPath? {
    switch shape {
    case .rectangle(let rect):
      CGPath(
        roundedRect: rect, cornerWidth: min(3, rect.width / 2),
        cornerHeight: min(3, rect.height / 2), transform: nil)
    case .ellipse(let rect): CGPath(ellipseIn: rect, transform: nil)
    default: nil
    }
  }

  // MARK: 切条画

  /// 线条外框（连阴影）和裁剪区重叠超过这么大（点²）就切条画。单测改大它，对比切条前后逐像素相同
  static var bandingArea: CGFloat = 250_000

  /// 大的箭头、直线、荧光笔沿着骨架切成不重叠的细条、各自裁剪后画：位图上下文里 CG 画阴影时按「图形外框 ∩ 裁剪区」
  /// 开一整块透明层再模糊，细条只模糊线条附近那一圈（阴影按裁剪区外扩模糊半径取内容，条和条之间接得上，结果逐像素相同）。
  /// 小的、没有骨架的直接画。矩形、椭圆原来也切，2026-10-13 起不切：屏幕上的标注层里每条都要模糊整个外框，
  /// 条越多越慢（见 strokeHalo）；箭头、直线在那里切不切差不多（1400 × 900 的斜线一步几毫秒到十毫秒）
  private func banded(in context: CGContext, _ body: () -> Void) {
    let clip = context.boundingBoxOfClipPath
    let overlap = drawBounds.intersection(clip)
    guard let (lines, reach) = skeleton, !overlap.isNull,
      overlap.width * overlap.height > Self.bandingArea
    else { return body() }
    for band in Self.bands(along: lines, reach: reach, in: clip) {
      context.saveGState()
      context.clip(to: band)
      body()
      context.restoreGState()
    }
  }

  /// 线条的骨架（折线）和画出来的东西（连阴影）离骨架最远多少；文字、序号（小）、马赛克、聚光灯（整块都要画）、画笔没有
  private var skeleton: (lines: [[CGPoint]], reach: CGFloat)? {
    let width = style.lineWidth
    switch shape {
    case .arrow(let from, let to, let bend), .line(let from, let to, let bend):
      // 弯的：沿弧线的折线，再放宽折线离弧线最远的那点（直的是 0）；箭头按箭头的半宽放
      let line = Self.curvePoints(from, to, bend)
      let control = Self.curveControl(from: from, to: to, bend: bend)
      let sag =
        bend == .zero
        ? 0
        : hypot(from.x - 2 * control.x + to.x, from.y - 2 * control.y + to.y)
          / (4 * CGFloat((line.count - 1) * (line.count - 1)))
      let half =
        tool == .arrow
        ? max(Self.arrowWing(from: from, to: to, width: width, bend: bend), width) : width / 2
      return ([line], half + Self.shadowReach + sag)
    case .highlighter(let from, let to):
      return ([[from, to]], style.highlighterHeight / 2 + 1)
    // ponytail: 画笔不切条（笔迹来回拐，一大条要切几百条，每条都要挑一遍附近的线段，反而更慢）；很长的笔迹整条挪动时
    // 还是按外框模糊，要快就给线段按横条分桶再切
    // 矩形、椭圆不切条：它们的阴影是垫的描边（strokeHalo），本来就只沿着线画
    case .rectangle, .ellipse, .pen, .text, .counter, .mosaic, .spotlight: return nil
    }
  }

  /// 把 area 里骨架 ± reach 碰到的地方切成不重叠的整点矩形：横条高 16，每条里只留骨架碰到的 x 区间（重叠的合并）。
  /// 边界是整点：屏幕、导出的缩放都是整数倍，条和条的接缝落在整像素上，不会重复画半个像素
  private static func bands(along lines: [[CGPoint]], reach: CGFloat, in area: CGRect) -> [CGRect] {
    let height: CGFloat = 16
    var rows: [Int: [(low: CGFloat, high: CGFloat)]] = [:]
    for line in lines {
      let segments = line.count == 1 ? [(line[0], line[0])] : Array(zip(line, line.dropFirst()))
      for (a, b) in segments {
        let first = Int(((min(a.y, b.y) - reach) / height).rounded(.down))
        let last = Int(((max(a.y, b.y) + reach) / height).rounded(.down))
        for row in first...last {
          // 这一段落在「本条 ± reach」高度里的那截，左右再各放 reach
          let bottom = CGFloat(row) * height - reach
          let top = CGFloat(row + 1) * height + reach
          var low = min(a.x, b.x)
          var high = max(a.x, b.x)
          if a.y != b.y {
            let t0 = (bottom - a.y) / (b.y - a.y)
            let t1 = (top - a.y) / (b.y - a.y)
            let from = max(0, min(t0, t1))
            let to = min(1, max(t0, t1))
            guard from <= to else { continue }
            low = min(a.x + (b.x - a.x) * from, a.x + (b.x - a.x) * to)
            high = max(a.x + (b.x - a.x) * from, a.x + (b.x - a.x) * to)
          }
          rows[row, default: []].append(
            ((low - reach).rounded(.down), (high + reach).rounded(.up)))
        }
      }
    }
    var bands: [CGRect] = []
    for (row, spans) in rows {
      let y = CGFloat(row) * height
      guard y < area.maxY, y + height > area.minY else { continue }
      var merged: [(low: CGFloat, high: CGFloat)] = []
      for span in spans.sorted(by: { $0.low < $1.low }) {
        if let last = merged.last, span.low <= last.high {
          merged[merged.count - 1].high = max(last.high, span.high)
        } else {
          merged.append(span)
        }
      }
      for span in merged {
        let band = CGRect(x: span.low, y: y, width: span.high - span.low, height: height)
        if band.intersects(area) { bands.append(band) }
      }
    }
    return bands
  }

  /// 折线最长的一段
  private static func longestSegment(_ points: [CGPoint]) -> CGFloat {
    zip(points, points.dropFirst()).map { hypot($1.x - $0.x, $1.y - $0.y) }.max() ?? 0
  }

  /// 一个标注本身的线条（实心的底色在 draw 里先铺好了）：切条时每条各画一遍；ink 是 draw 建好的箭头 / 弯直线轮廓
  private func drawInk(
    in context: CGContext, image: CGImage, viewSize: CGSize, shadowScale: CGFloat, ink: CGPath?
  ) {
    let color = style.paint
    let width = style.lineWidth
    context.saveGState()
    defer { context.restoreGState() }
    let shadow = {
      context.setShadow(
        offset: .zero, blur: Self.shadowBlur * shadowScale, color: Self.shadowColor.cgColor)
    }
    let noShadow = { context.setShadow(offset: .zero, blur: 0, color: nil) }
    switch shape {
    case .rectangle, .ellipse:
      guard var path = boxPath else { return }
      if isDashed,
        let lengths = Self.dashLengths(
          boxPerimeter, width: width, closed: true, dotted: style.dotted == true)
      {
        path = path.copy(dashingWithPhase: 0, lengths: lengths)
        context.setLineCap(.round)
      }
      Self.strokeHalo(path, width: width, in: context)
      context.setStrokeColor(color.cgColor)
      context.setLineWidth(width)
      context.addPath(path)
      context.strokePath()
    // 箭头、弯直线：填 draw 建好的轮廓
    case .arrow,
      .line where ink != nil:
      guard let path = ink else { return }
      shadow()
      context.setFillColor(color.cgColor)
      context.addPath(path)
      context.fillPath()
    case .line(let from, let to, _):
      shadow()
      context.setStrokeColor(color.cgColor)
      context.setLineWidth(width)
      context.setLineCap(.round)
      context.strokeLineSegments(between: [from, to])  // 直的照旧（一个像素都不变）
    case .pen(let points):
      shadow()
      context.setStrokeColor(color.cgColor)
      context.setLineWidth(width)
      context.setLineCap(.round)
      context.setLineJoin(.round)
      context.addPath(
        Self.penPath(
          points, near: context.boundingBoxOfClipPath, reach: width / 2 + Self.shadowReach))
      context.strokePath()
    case .highlighter(let from, let to):
      // 半透明 + 正片叠底：底下的字不被盖浅；没有阴影
      context.setBlendMode(.multiply)
      context.setStrokeColor(color.withAlphaComponent(style.alpha(for: tool)).cgColor)
      context.setLineWidth(style.highlighterHeight)
      context.setLineCap(.butt)
      context.strokeLineSegments(between: [from, to])
    case .text(let string, let origin):
      let frame = Self.textFrame(string, origin: origin, size: style.textSize)
      let font = Self.font(size: style.textSize)
      var ink = color
      NSGraphicsContext.saveGraphicsState()
      defer { NSGraphicsContext.restoreGraphicsState() }
      NSGraphicsContext.current = NSGraphicsContext(cgContext: context, flipped: false)
      shadow()
      switch style.option {
      case 1:
        // 描边：先画带阴影的外描边（字宽 1/7，一半压在字里），再不带阴影地把字填上去
        context.setLineJoin(.round)
        NSAttributedString(string: string, attributes: Self.outlineAttributes(style))
          .draw(in: frame)
        noShadow()
      case 2:
        // 底色：带阴影的圆角色块 + 白字（黄 / 白底黑字）
        let plate = Self.textPlate(frame)
        context.setFillColor(color.cgColor)
        context.addPath(CGPath(roundedRect: plate, cornerWidth: 6, cornerHeight: 6, transform: nil))
        context.fillPath()
        noShadow()
        ink = style.ink
      default:
        break
      }
      NSAttributedString(string: string, attributes: [.font: font, .foregroundColor: ink])
        .draw(in: frame)
    case .counter(let number, let center):
      let diameter = style.counterDiameter
      let circle = CGRect(
        x: center.x - diameter / 2, y: center.y - diameter / 2, width: diameter, height: diameter)
      shadow()
      context.setFillColor(color.cgColor)
      context.fillEllipse(in: circle)
      noShadow()
      context.setStrokeColor(NSColor.white.cgColor)
      context.setLineWidth(1.5)
      context.strokeEllipse(in: circle)
      Self.drawNumber(
        number, centeredAt: center, diameter: diameter, color: style.ink, in: context)
    case .mosaic(let rect):
      drawMosaic(rect, in: context, image: image, viewSize: viewSize)
    case .spotlight:
      break  // 合成一层画，见 drawSpotlights
    }
  }

  /// 矩形 / 椭圆的阴影，不用 CG 的阴影画：在线下面垫几圈越来越宽、越来越淡的黑描边，每圈往外 0.5 pt，叠出来就是
  /// black 0.28 / blur 3 的阴影在线外的衰减（位图上下文里实测的值，2x 下一个像素一档；和真阴影最多差十几级，在圆角处）。
  /// 屏幕上的标注层画带阴影的路径时，系统要把整个图形的外框模糊一遍（和线有多长无关，只看外框多大），裁剪也不省：
  /// 1400 × 900 的空心矩形拖一步十几毫秒，按线切成细条各画一遍反而要近 300 毫秒（每条都模糊整个外框），越大越卡。
  /// 描边不模糊，多大都不到 1 毫秒
  private static let haloFalloff: [CGFloat] = [0.122, 0.082, 0.055, 0.031, 0.016, 0.004]

  private static func strokeHalo(_ path: CGPath, width: CGFloat, in context: CGContext) {
    var outer: CGFloat = 0
    for (index, target) in haloFalloff.enumerated().reversed() {
      // 外面几圈已经叠到 outer，这一圈叠上去要到 target
      context.setStrokeColor(gray: 0, alpha: 1 - (1 - target) / (1 - outer))
      outer = target
      context.setLineWidth(width + CGFloat(index + 1))
      context.addPath(path)
      context.strokePath()
    }
  }

  /// 画笔：相邻点的中点之间用二次曲线连（控制点是原来的点），笔迹不起棱角
  static func penPath(_ points: [CGPoint]) -> CGPath {
    let path = CGMutablePath()
    guard let first = points.first, let last = points.last else { return path }
    path.move(to: first)
    for (point, next) in zip(points.dropFirst(), points.dropFirst(2)) {
      path.addQuadCurve(
        to: CGPoint(x: (point.x + next.x) / 2, y: (point.y + next.y) / 2), control: point)
    }
    path.addLine(to: last)  // 只有一个点时是零长度线段，圆头画成一个点
    return path
  }

  /// 画笔只画 rect 附近的那几截（局部重画时整条笔迹上千个点，每次都描整条、再裁掉，越画越慢）：离 rect 不到
  /// reach 的线段连同前后各两段连成一截，各截照 penPath 画。截头截尾和整条笔迹不一样的只有最外面两段附近，离 rect 都远于
  /// reach，裁剪区里逐像素相同。二次曲线离折线最多半段长，远近按线段外框再放宽最长一段的一半
  static func penPath(_ points: [CGPoint], near rect: CGRect, reach: CGFloat) -> CGPath {
    guard points.count > 2 else { return penPath(points) }
    let pad = reach + longestSegment(points) / 2
    let (left, right) = (rect.minX - pad, rect.maxX + pad)
    let (bottom, top) = (rect.minY - pad, rect.maxY + pad)
    var ranges: [ClosedRange<Int>] = []
    for index in 0..<(points.count - 1) {
      let a = points[index]
      let b = points[index + 1]
      guard max(a.x, b.x) >= left, min(a.x, b.x) <= right, max(a.y, b.y) >= bottom,
        min(a.y, b.y) <= top
      else { continue }
      let range = max(0, index - 2)...min(points.count - 1, index + 3)
      if let last = ranges.last, range.lowerBound <= last.upperBound {
        ranges[ranges.count - 1] = last.lowerBound...range.upperBound
      } else {
        ranges.append(range)
      }
    }
    if ranges == [0...(points.count - 1)] { return penPath(points) }
    let path = CGMutablePath()
    for range in ranges { path.addPath(penPath(Array(points[range]))) }
    return path
  }

  /// 序号数字：SF Pro Rounded bold，按字形本身的外框居中（数字没有下伸部，按行框居中会偏上）；
  /// 两位以上缩到圆的 0.78 宽以内
  private static func drawNumber(
    _ number: Int, centeredAt center: CGPoint, diameter: CGFloat, color: NSColor,
    in context: CGContext
  ) {
    func line(_ size: CGFloat) -> CTLine {
      CTLineCreateWithAttributedString(
        NSAttributedString(
          string: String(number),
          attributes: [
            .font: rounded(size: size, weight: .bold),
            NSAttributedString.Key(kCTForegroundColorAttributeName as String): color.cgColor,
          ]))
    }
    var size = diameter * 0.575
    var text = line(size)
    let width = CTLineGetBoundsWithOptions(text, .useGlyphPathBounds).width
    if width > diameter * 0.78 {
      size *= diameter * 0.78 / width
      text = line(size)
    }
    let glyphs = CTLineGetBoundsWithOptions(text, .useGlyphPathBounds)
    context.textMatrix = .identity
    context.textPosition = CGPoint(x: center.x - glyphs.midX, y: center.y - glyphs.midY)
    CTLineDraw(text, context)
  }

  /// 聚光灯合成一层的压暗（偶奇填充）：压暗范围 + 所有聚光灯的圆角 8 洞（选「椭圆」的是椭圆；先合并，重叠的洞按偶奇规则不会又被压暗；
  /// 再裁进范围，伸出范围的那截按偶奇规则会反过来压暗范围外），压暗程度取最后一个聚光灯的档。没有聚光灯是 nil。
  /// 导出、屏幕上垫底的（drawSpotlights）和屏幕上标注层下面的压暗图层（SelectionView）共用
  static func spotlightDim(_ spotlights: [Annotation], bounds: CGRect) -> (
    path: CGPath, alpha: CGFloat
  )? {
    let holes = spotlights.compactMap { annotation -> CGPath? in
      guard case .spotlight(let rect) = annotation.shape else { return nil }
      if annotation.style.option == 1 { return CGPath(ellipseIn: rect, transform: nil) }
      let radius = min(8, rect.width / 2, rect.height / 2)
      return CGPath(roundedRect: rect, cornerWidth: radius, cornerHeight: radius, transform: nil)
    }
    guard let first = holes.first, let last = spotlights.last, !bounds.isEmpty else { return nil }
    let path = CGMutablePath()
    path.addRect(bounds)
    path.addPath(
      holes.dropFirst().reduce(first) { $0.union($1) }.intersection(
        CGPath(rect: bounds, transform: nil)))
    return (path, last.style.weight.spotlightDim)
  }

  private static func drawSpotlights(
    _ spotlights: [Annotation], in context: CGContext, bounds: CGRect
  ) {
    guard let (path, alpha) = spotlightDim(spotlights, bounds: bounds) else { return }
    context.saveGState()
    context.setFillColor(CGColor(gray: 0, alpha: alpha))
    context.addPath(path)
    context.fillPath(using: .evenOdd)
    context.restoreGState()
  }

  /// 一条线段的路径
  private static func segmentPath(_ from: CGPoint, _ to: CGPoint) -> CGPath {
    let path = CGMutablePath()
    path.addLines(between: [from, to])
    return path
  }

  /// 荧光笔垫底：在笔迹范围里先铺一遍冻结帧，正片叠底才有东西可叠——屏幕上的标注层是透明的（冻结帧在下面的图层里），
  /// 不垫的话叠在透明上等于普通半透明，和导出不一样；导出时这一步画的就是底图本身，看不出来。
  /// 在马赛克、聚光灯之前画，不会把它们盖掉
  private func drawBackdrop(in context: CGContext, image: CGImage, viewSize: CGSize) {
    guard case .highlighter(let from, let to) = shape,
      case (let crop, let frame)? = Self.frozen(bounds, image: image, viewSize: viewSize)
    else { return }
    context.saveGState()
    defer { context.restoreGState() }
    context.setLineWidth(style.highlighterHeight)
    context.setLineCap(.butt)
    context.addLines(between: [from, to])
    context.replacePathWithStrokedPath()
    context.clip()
    context.draw(crop, in: frame)
  }

  /// 打码：冻结帧这一块缩小到每格一个像素，再放大回去。像素 = 不插值放大；
  /// 模糊（option 1，2026-11-12 拍板 C2）= 缩到每格「半径 / 2」、在这张小图上做高斯模糊（σ 1 格 = 半径的一半），
  /// 再平滑插值放大：看起来就是高斯模糊，格子比高斯能留住的最细笔画还粗，信息在缩小时已经丢掉。格子再细（半径 / 3）
  /// 就和直接高斯差不多了：评审实测 28 pt 的字弱档反锐化一下就认出大半张卡号（直接对原图高斯模糊也一样能这样还原）
  /// 涂黑（选项 2，issue #105）不取冻结帧：四边按设备像素往外取整、不抗锯齿地填纯黑，屏幕上和导出的图里那一块每个像素都是黑的，
  /// 边上不留半透的原图像素
  private func drawMosaic(_ rect: CGRect, in context: CGContext, image: CGImage, viewSize: CGSize) {
    if tool.blacksOut(style) {
      context.setShouldAntialias(false)
      context.setFillColor(CGColor(gray: 0, alpha: 1))
      context.fill(context.convertToUserSpace(context.convertToDeviceSpace(rect).integral))
      return
    }
    let blurred = style.option == 1
    guard let (blocks, frame) = mosaicBlocks(rect, image: image, viewSize: viewSize) else { return }
    context.clip(to: rect)
    context.interpolationQuality = blurred ? .high : .none
    context.draw(blocks, in: frame)
  }

  /// 最近画过的马赛克缩小图（按 id、范围、粗细、像素 / 模糊和冻结帧本身认：截图翻译换上贴了译文的图、看原文换回原图时，
  /// 同一块马赛克要按新图重算，2026-11-08）：在它上面画箭头、
  /// 写字时局部重画不用每次都从冻结帧重新裁一大块、重新缩小（2000 × 1100 的一次 5–7 ms）。
  /// ponytail: 只留 8 张；拖着马赛克本身改范围时每下还是要重算，要更快就拖动中用图层预览
  private static var mosaicCache: [(key: MosaicKey, blocks: CGImage, frame: CGRect)] = []

  private struct MosaicKey: Equatable {
    let id: UUID
    let image: ObjectIdentifier
    let rect: CGRect
    let weight: Weight
    let option: Int
  }

  /// 冻结帧里这块缩小到每格一个像素的图，和它放回去的位置（视图坐标）
  private func mosaicBlocks(_ rect: CGRect, image: CGImage, viewSize: CGSize) -> (
    CGImage, CGRect
  )? {
    let key = MosaicKey(
      id: id, image: ObjectIdentifier(image), rect: rect, weight: style.weight,
      option: style.option)
    if let hit = Self.mosaicCache.first(where: { $0.key == key }) { return (hit.blocks, hit.frame) }
    guard case (let crop, let frame)? = Self.frozen(rect, image: image, viewSize: viewSize) else {
      return nil
    }
    let blurred = style.option == 1
    let cell =
      (blurred ? style.weight.blurRadius / 2 : style.weight.mosaicBlock) * CGFloat(image.width)
      / viewSize.width
    let columns = max(1, Int((CGFloat(crop.width) / cell).rounded(.up)))
    let rows = max(1, Int((CGFloat(crop.height) / cell).rounded(.up)))
    guard
      let small = CGContext(
        data: nil, width: columns, height: rows, bitsPerComponent: 8, bytesPerRow: 0,
        space: crop.colorSpace ?? CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue
          | CGBitmapInfo.byteOrder32Little.rawValue)
    else { return nil }
    small.interpolationQuality = blurred ? .high : .medium
    small.draw(crop, in: CGRect(x: 0, y: 0, width: columns, height: rows))
    guard let shrunk = small.makeImage() else { return nil }
    // 模糊不成（Core Image 出错）就用缩小的块图平滑放大：宁可不那么柔和，也不能什么都不画、把字露出来
    let blocks = blurred ? Self.gaussian(shrunk) ?? shrunk : shrunk
    Self.mosaicCache.append((key, blocks, frame))
    if Self.mosaicCache.count > 8 { Self.mosaicCache.removeFirst() }
    return (blocks, frame)
  }

  /// 小图上的高斯模糊（σ 1 像素）：边缘先往外延（clampedToExtent，只延这块自己的像素），不然四边会被透明的外面拖淡；
  /// 照原图的色彩空间出图（P3 屏截的鲜艳颜色不被截进 sRGB）
  private static func gaussian(_ image: CGImage) -> CGImage? {
    let input = CIImage(cgImage: image)
    let output = input.clampedToExtent().applyingGaussianBlur(sigma: 1).cropped(to: input.extent)
    if blurContext == nil { blurContext = CIContext(options: [.cacheIntermediates: false]) }
    return blurContext?.createCGImage(
      output, from: input.extent, format: .BGRA8,
      colorSpace: image.colorSpace ?? CGColorSpace(name: CGColorSpace.sRGB))
  }

  /// 打码模糊用的 Core Image 上下文：用到时才建、闲下来放掉（releaseCaches）。建一个热的约 4 ms、冷的 30–60 ms，
  /// 拖着改打码的范围时每下都要模糊一遍，不能每次新建；常驻着又要攥住约 45 MB（评审独立小程序实测）
  private static var blurContext: CIContext?

  /// 闲下来放掉打码的缓存和 Core Image 上下文（AppDelegate.reclaimIdleMemory：面板都收起两分钟后）
  static func releaseCaches() {
    mosaicCache = []
    blurContext = nil
  }

  /// 冻结帧里 rect（视图坐标）那块像素，和这块像素换回视图坐标的位置（取整后可能比 rect 大一点，调用方自己 clip）
  private static func frozen(_ rect: CGRect, image: CGImage, viewSize: CGSize) -> (
    CGImage, CGRect
  )? {
    let imageSize = CGSize(width: image.width, height: image.height)
    let pixels = RegionSelector.pixelRect(rect, viewSize: viewSize, imageSize: imageSize)
    guard pixels.width >= 1, pixels.height >= 1, let crop = image.cropping(to: pixels) else {
      return nil
    }
    let scaleX = imageSize.width / viewSize.width
    let scaleY = imageSize.height / viewSize.height
    return (
      crop,
      CGRect(
        x: pixels.minX / scaleX, y: (imageSize.height - pixels.maxY) / scaleY,
        width: pixels.width / scaleX, height: pixels.height / scaleY)
    )
  }

  /// 选区的最终图：冻结帧裁出 pixelRect，再用同一个 drawAll 画上标注。导出、钉图、识字都用它；
  /// 画进新的位图，不再引用整屏冻结帧（cropping 的结果会拖住整帧几十 MB）。纯函数，配单测
  static func render(
    _ annotations: [Annotation], over image: CGImage, pixelRect: CGRect, viewSize: CGSize
  ) -> CGImage? {
    guard pixelRect.width >= 1, pixelRect.height >= 1, let crop = image.cropping(to: pixelRect),
      let context = CGContext(
        data: nil, width: Int(pixelRect.width), height: Int(pixelRect.height), bitsPerComponent: 8,
        bytesPerRow: 0, space: image.colorSpace ?? CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue
          | CGBitmapInfo.byteOrder32Little.rawValue)
    else { return nil }
    context.draw(crop, in: CGRect(x: 0, y: 0, width: pixelRect.width, height: pixelRect.height))
    // 视图坐标 → 这张图：先按像素 / 点缩放，再把像素矩形的左下角挪到原点（图的行从上往下，上下文原点在左下）
    let scaleX = CGFloat(image.width) / viewSize.width
    let scaleY = CGFloat(image.height) / viewSize.height
    context.scaleBy(x: scaleX, y: scaleY)
    context.translateBy(
      x: -pixelRect.minX / scaleX, y: -(CGFloat(image.height) - pixelRect.maxY) / scaleY)
    drawAll(annotations, in: context, image: image, viewSize: viewSize, shadowScale: scaleX)
    return context.makeImage()
  }

  /// 箭头画出来的样子：单头见 arrowPath；双头（option 1，拍板 O4）= 从弧线中点分成两半，各画一支从中点朝外、
  /// 杆不收细的箭头再合起来：两头的尖都是尖的（杆停在各自的底边），很短时两头箭头各占一半、合成菱形而不是蝴蝶结。
  /// 零长度返回 nil
  static func arrowInk(
    from: CGPoint, to: CGPoint, width: CGFloat, bend: CGVector = .zero, double: Bool
  ) -> CGPath? {
    guard double else { return arrowPath(from: from, to: to, width: width, bend: bend) }
    guard let pair = doubleArrowHalves(from: from, to: to, width: width, bend: bend) else {
      return nil
    }
    return pair.forward.union(pair.backward)
  }

  /// 点中双头箭头：两半各问一次（比先合成一个轮廓省，鼠标每动一下都要问）
  static func doubleArrowContains(
    _ point: CGPoint, from: CGPoint, to: CGPoint, width: CGFloat, bend: CGVector
  ) -> Bool {
    guard let pair = doubleArrowHalves(from: from, to: to, width: width, bend: bend) else {
      return false
    }
    return pair.forward.contains(point) || pair.backward.contains(point)
  }

  /// 双头箭头的两半：弧线在 t = 0.5 处切开（de Casteljau），两段各是一条二次曲线，从中点出发各画一支杆不收细的箭头。
  /// 两段在中点切线相同、杆一样粗，接得上
  private static func doubleArrowHalves(
    from: CGPoint, to: CGPoint, width: CGFloat, bend: CGVector
  ) -> (forward: CGPath, backward: CGPath)? {
    let control = curveControl(from: from, to: to, bend: bend)
    let middle = quad(from, control, to, 0.5)
    func half(_ end: CGPoint, _ inner: CGPoint) -> CGPath? {
      arrowPath(
        from: middle, to: end, width: width,
        bend: bend == .zero ? .zero : bendThrough(from: middle, control: inner, to: end),
        tapered: false)
    }
    guard
      let forward = half(to, CGPoint(x: (control.x + to.x) / 2, y: (control.y + to.y) / 2)),
      let backward = half(from, CGPoint(x: (control.x + from.x) / 2, y: (control.y + from.y) / 2))
    else { return nil }
    return (forward, backward)
  }

  /// 控制点是 control 的那条二次曲线换成弯度（curveMidpoint 的反算：弧线中点离弦中点的偏移按弦分解）
  private static func bendThrough(from: CGPoint, control: CGPoint, to: CGPoint) -> CGVector {
    let d = CGVector(dx: to.x - from.x, dy: to.y - from.y)
    let lengthSquared = d.dx * d.dx + d.dy * d.dy
    guard lengthSquared > 0 else { return .zero }
    let mid = quad(from, control, to, 0.5)
    let v = CGVector(dx: mid.x - (from.x + to.x) / 2, dy: mid.y - (from.y + to.y) / 2)
    return CGVector(
      dx: (v.dx * d.dx + v.dy * d.dy) / lengthSquared,
      dy: (v.dy * d.dx - v.dx * d.dy) / lengthSquared)
  }

  /// 锥形实心箭头：一个填充多边形，杆从尾部 0.3 × 线宽渐粗到箭头处 1.2 × 线宽；箭头长 4 × 线宽、半角 28°
  /// （比这还短的箭头只剩箭头）。弯的见 curvedArrowPath（直的还是这个多边形，一个像素都不变）。零长度返回 nil。
  /// tapered = false：杆从头到尾都是 1.2 × 线宽（双头箭头用）
  static func arrowPath(
    from: CGPoint, to: CGPoint, width: CGFloat, bend: CGVector = .zero, tapered: Bool = true
  ) -> CGPath? {
    if bend != .zero {
      return curvedArrowPath(from: from, to: to, width: width, bend: bend, tapered: tapered)
    }
    let length = hypot(to.x - from.x, to.y - from.y)
    guard length > 0 else { return nil }
    let head = min(length, width * 4)
    let wing = arrowWing(from: from, to: to, width: width)
    let unit = CGPoint(x: (to.x - from.x) / length, y: (to.y - from.y) / length)
    let base = CGPoint(x: to.x - unit.x * head, y: to.y - unit.y * head)
    /// 沿法向偏出 side 点（正数在箭头方向的左边）
    func beside(_ point: CGPoint, _ side: CGFloat) -> CGPoint {
      CGPoint(x: point.x - unit.y * side, y: point.y + unit.x * side)
    }
    let neck = min(width * 0.6, wing)
    let tail = tapered ? width * 0.15 : neck
    let path = CGMutablePath()
    path.addLines(between: [
      beside(from, tail), beside(base, neck), beside(base, wing), to, beside(base, -wing),
      beside(base, -neck), beside(from, -tail),
    ])
    path.closeSubpath()
    return path
  }

  /// 箭头底边的半宽：头长 × tan 28°（弯的头长按 4 × 线宽算，外框、切条宁大勿小）
  private static func arrowWing(
    from: CGPoint, to: CGPoint, width: CGFloat, bend: CGVector = .zero
  ) -> CGFloat {
    let head = bend == .zero ? min(hypot(to.x - from.x, to.y - from.y), width * 4) : width * 4
    return head * tan(28 * .pi / 180)
  }

  // MARK: 虚线

  private var isDashed: Bool {
    (style.dashed == true || style.dotted == true) && tool.canDash(style)
  }

  /// 一段和一段空各多长：圆头，看起来画 3 份线宽、空 2 份。按总长凑成整数段——线、箭头两头都落在一段上，矩形、椭圆绕一圈
  /// 接得上。太短、画不出两段的 nil（照实线画）
  /// 点线（dotted）：圆头的零长一段就是一个圆点，圆心隔两份线宽多一点
  static func dashLengths(_ total: CGFloat, width: CGFloat, closed: Bool, dotted: Bool = false)
    -> [CGFloat]?
  {
    guard total >= width * (closed ? 10 : 6) else { return nil }
    if dotted {
      let count = max(1, (total / (2.2 * width)).rounded())
      // 开口的线最后一个点落在末端：浮点差一丝就少画它，段长收一点点
      return [0.001, total / count - 0.001 - (closed ? 0 : 0.002)]
    }
    let count = max(1, ((total - (closed ? 0 : 2 * width)) / (5 * width)).rounded())
    let unit = total / (count * 5 + (closed ? 0 : 2))
    return [unit * 2, unit * 3]
  }

  /// 矩形（圆角 3，同 boxPath）、椭圆（Ramanujan 近似，差不到半点）一圈多长
  private var boxPerimeter: CGFloat {
    switch shape {
    case .rectangle(let rect):
      return 2 * (rect.width + rect.height)
        - (8 - 2 * .pi) * min(3, rect.width / 2, rect.height / 2)
    case .ellipse(let rect):
      let (a, b) = (rect.width / 2, rect.height / 2)
      return .pi * (3 * (a + b) - ((3 * a + b) * (a + 3 * b)).squareRoot())
    default: return 0
    }
  }

  /// 箭头、直线的虚线轮廓（弯的沿弧线）：线断开，箭头是整个的、杆不收细。太短的 nil
  var dashedInk: CGPath? {
    let width = style.lineWidth
    guard case (var line, let heads)? = dashSpine else { return nil }
    var tips: [CGPath] = []
    for _ in 0..<heads {
      // 从尾巴上截掉箭头那么长，下一个箭头（双头）换另一头
      guard let end = line.last, let base = Self.trim(&line, by: width * 4),
        let tip = Self.arrowPath(from: base, to: end, width: width)
      else { return nil }
      tips.append(tip)
      line.reverse()
    }
    guard
      let lengths = Self.dashLengths(
        Self.length(line), width: width, closed: false, dotted: style.dotted == true)
    else { return nil }
    let spine = CGMutablePath()
    spine.addLines(between: line)
    let dashes = spine.copy(dashingWithPhase: 0, lengths: lengths).copy(
      strokingWithWidth: width, lineCap: .round, lineJoin: .round, miterLimit: 10)
    return tips.reduce(dashes) { $0.union($1) }
  }

  /// 虚线沿着走的折线，和它有几个箭头
  private var dashSpine: (line: [CGPoint], heads: Int)? {
    switch shape {
    case .arrow(let from, let to, let bend):
      (Self.curvePoints(from, to, bend), style.option == 1 ? 2 : 1)
    case .line(let from, let to, let bend): (Self.curvePoints(from, to, bend), 0)
    default: nil
    }
  }

  private static func length(_ line: [CGPoint]) -> CGFloat {
    zip(line, line.dropFirst()).reduce(0) { $0 + hypot($1.1.x - $1.0.x, $1.1.y - $1.0.y) }
  }

  /// 从折线的末尾截掉 distance 那么长，给出新的末端；整条都不够长是 nil
  private static func trim(_ line: inout [CGPoint], by distance: CGFloat) -> CGPoint? {
    var left = distance
    while line.count >= 2 {
      let end = line.removeLast()
      let previous = line[line.count - 1]
      let step = hypot(end.x - previous.x, end.y - previous.y)
      if step > left {
        let t = left / step
        let cut = CGPoint(
          x: end.x + (previous.x - end.x) * t, y: end.y + (previous.y - end.y) * t)
        line.append(cut)
        return cut
      }
      left -= step
    }
    return nil
  }

  // MARK: 弯曲（箭头、直线）

  /// 弧线中点（弯曲手柄）：弦中点 + bend.dx · d + bend.dy · d⊥（d = to − from，d⊥ 是它逆时针转 90°，即弦的左侧）
  static func curveMidpoint(from: CGPoint, to: CGPoint, bend: CGVector) -> CGPoint {
    let d = CGVector(dx: to.x - from.x, dy: to.y - from.y)
    return CGPoint(
      x: (from.x + to.x) / 2 + bend.dx * d.dx - bend.dy * d.dy,
      y: (from.y + to.y) / 2 + bend.dx * d.dy + bend.dy * d.dx)
  }

  /// 二次贝塞尔的控制点：t = 0.5 处是 ¼ 起点 + ½ 控制点 + ¼ 终点，要它落在弧线中点上，控制点 = 2 · 中点 − 弦中点
  static func curveControl(from: CGPoint, to: CGPoint, bend: CGVector) -> CGPoint {
    let mid = curveMidpoint(from: from, to: to, bend: bend)
    return CGPoint(x: 2 * mid.x - (from.x + to.x) / 2, y: 2 * mid.y - (from.y + to.y) / 2)
  }

  /// 离弦（所在的直线）不到这么远就拉直：弯曲手柄拖回弦上时吸回直的
  static let straightSnap: CGFloat = 4

  /// 弯曲手柄拖到 point 时的弯度（弧线中点就在 point 上）：离弦不到 straightSnap 拉直；constrained（⇧）只留垂直弦的那份，
  /// 弯成左右对称的弧。沿弦的那份夹在 ±maxAlong（手柄拖过两端也停在弦的 ¼ / ¾ 处）。弦长为 0 时是直的
  static func curveBend(from: CGPoint, to: CGPoint, through point: CGPoint, constrained: Bool)
    -> CGVector
  {
    let d = CGVector(dx: to.x - from.x, dy: to.y - from.y)
    let lengthSquared = d.dx * d.dx + d.dy * d.dy
    let v = CGVector(dx: point.x - (from.x + to.x) / 2, dy: point.y - (from.y + to.y) / 2)
    let side = v.dy * d.dx - v.dx * d.dy  // v · d⊥ = 离弦的距离 × 弦长
    guard lengthSquared > 0, abs(side) >= straightSnap * lengthSquared.squareRoot() else {
      return .zero
    }
    let along = constrained ? 0 : (v.dx * d.dx + v.dy * d.dy) / lengthSquared
    return CGVector(dx: min(max(along, -maxAlong), maxAlong), dy: side / lengthSquared)
  }

  /// 弧线中点沿弦最多偏离弦中点多少（弦长为单位）：¼ 时控制点（2 · 中点 − 弦中点）正好落在一端的垂线上，弧线在弦上的
  /// 投影从头到尾单调，不会拐过端点再折回来（拖过尖端时线会叠成两层、箭头朝反方向）
  static let maxAlong: CGFloat = 0.25

  /// 箭头、直线的骨架折线：直的是两端，弯的是弧线上的采样点（curve）
  private static func curvePoints(_ from: CGPoint, _ to: CGPoint, _ bend: CGVector) -> [CGPoint] {
    bend == .zero ? [from, to] : curve(from, curveControl(from: from, to: to, bend: bend), to)
  }

  /// 弧线的外框：两端 + 每个轴上的极值点（导数为 0 的 t）。直的就是两端围成的框
  private static func curveBox(_ from: CGPoint, _ to: CGPoint, _ bend: CGVector) -> CGRect {
    guard bend != .zero else { return box(from, to) }
    let control = curveControl(from: from, to: to, bend: bend)
    /// 这一轴上 (1−t)²a + 2t(1−t)b + t²c 的极值点
    func extremum(_ a: CGFloat, _ b: CGFloat, _ c: CGFloat) -> CGFloat? {
      let denominator = a - 2 * b + c
      guard denominator != 0 else { return nil }
      let t = (a - b) / denominator
      return t > 0 && t < 1 ? t : nil
    }
    let turns = [extremum(from.x, control.x, to.x), extremum(from.y, control.y, to.y)]
      .compactMap { $0 }.map { quad(from, control, to, $0) }
    return turns.reduce(box(from, to)) { $0.union(CGRect(origin: $1, size: .zero)) }
  }

  /// 二次贝塞尔上 t 处的点
  private static func quad(_ start: CGPoint, _ control: CGPoint, _ end: CGPoint, _ t: CGFloat)
    -> CGPoint
  {
    let u = 1 - t
    return CGPoint(
      x: u * u * start.x + 2 * u * t * control.x + t * t * end.x,
      y: u * u * start.y + 2 * u * t * control.y + t * t * end.y)
  }

  /// 二次贝塞尔上按 t 均分的点（含两端）：按控制折线长每 3 点一段、16–400 段（在 2x 屏上看不出折角）
  private static func curve(_ start: CGPoint, _ control: CGPoint, _ end: CGPoint) -> [CGPoint] {
    let length =
      hypot(control.x - start.x, control.y - start.y) + hypot(end.x - control.x, end.y - control.y)
    let segments = min(400, max(16, Int(length / 3)))
    return (0...segments).map { quad(start, control, end, CGFloat($0) / CGFloat(segments)) }
  }

  /// 弯直线描好的轮廓（圆头、圆接头，draw 建一次、各条切条只填充）：二次贝塞尔按切线每转 15° 切一段再描。整条交给 CG 描时，
  /// 端点处拐得急（手柄拖过端点、离弦只有几点：沿弦夹在 ¼ / ¾，控制点落在端点的垂线上，端点处是个很短的钩）CG 会把钩那里的
  /// 偏移算错，圆头下面挖掉一块、旁边多个小尖；按 t 等分成 8 段弦长两三千点时还挖得出来，按转角切的每段都转得不急才描得对
  private static func curvedLinePath(
    from: CGPoint, to: CGPoint, width: CGFloat, bend: CGVector
  ) -> CGPath {
    let control = curveControl(from: from, to: to, bend: bend)
    // 切线 B'(t) ∝ (1 − t) · head + t · tail，在 head 到 tail 这条线段上：转过 k / n 的方向和它交在哪个 t 就在哪切
    let head = CGVector(dx: control.x - from.x, dy: control.y - from.y)
    let tail = CGVector(dx: to.x - control.x, dy: to.y - control.y)
    let cross = { (a: CGVector, b: CGVector) in a.dx * b.dy - a.dy * b.dx }
    let turn = atan2(cross(head, tail), head.dx * tail.dx + head.dy * tail.dy)
    let pieces = max(1, Int((abs(turn) / (.pi / 12)).rounded(.up)))
    let cuts =
      (1..<pieces).map { index -> CGFloat in
        let angle = atan2(head.dy, head.dx) + turn * CGFloat(index) / CGFloat(pieces)
        let direction = CGVector(dx: cos(angle), dy: sin(angle))
        let (a, b) = (cross(head, direction), cross(tail, direction))
        return a / (a - b)
      } + [1]
    let path = CGMutablePath()
    path.move(to: from)
    var low: CGFloat = 0
    for high in cuts {
      // [low, high] 这段子曲线的控制点（de Casteljau）
      let (a, b, c) = ((1 - low) * (1 - high), (1 - low) * high + low * (1 - high), low * high)
      path.addQuadCurve(
        to: quad(from, control, to, high),
        control: CGPoint(
          x: a * from.x + b * control.x + c * to.x, y: a * from.y + b * control.y + c * to.y))
      low = high
    }
    return path.copy(strokingWithWidth: width, lineCap: .round, lineJoin: .round, miterLimit: 10)
  }

  /// 弯箭头：同直箭头的锥形实心多边形，沿二次贝塞尔（curveControl）弯过去。尖端是弧线的终点，箭头底边的中点落在弧线上
  /// 离尖端一个头长（4 × 线宽）处，箭头盖住弧线最后一截；杆是弧线到底边中点的那一段（de Casteljau 截出来，和弧线重合，
  /// 弯曲手柄就在杆上），沿弧长从尾部半宽 0.15 × 线宽渐粗到颈 0.6 × 线宽，按每个采样点的法向往两侧偏出；半角、颈宽同直箭头。
  /// 底边垂直于杆在颈部的走向，不垂直于底边中点到尖端的弦：弧线贴着尖端拐得急（沿弦拖到 ¼ / ¾ 附近、离弦不远时尖端带个钩）
  /// 时弦和杆差出二三十度，按弦摆的箭头会在颈部折一下；按杆摆，杆顺着接进箭头，箭头成略歪的三角、尖端还在终点上。
  /// 偏角最多 30°，再歪就成一根刺（只有头比杆还长的短箭头会碰到，剩下的那点折角盖在箭头里）。
  /// 整条弧都离尖端不到一个头长（弯过的箭头被拖短）时头缩到最远那点，同直箭头「比头还短只剩箭头」：弯的总画得出来，
  /// 和外框、点中、弯曲手柄（都按弧线算）对得上。零长度 nil。
  /// ponytail: 按法向偏移的轮廓在弧线半径小于杆的半宽（最粗 3.6 点）处内侧自交，那一小块可能描不满。沿弦夹在 maxAlong
  /// 以内后弧线不会拐过端点折回来，剩下只有弦很短、弯得很深的 U 形顶点会这么尖（顶点半径 = 弦² / (8 × 深度)，
  /// 弦 32、深 40 才 3.2 点）；真碰到再改成逐段取并集
  private static func curvedArrowPath(
    from: CGPoint, to: CGPoint, width: CGFloat, bend: CGVector, tapered: Bool = true
  ) -> CGPath? {
    let control = curveControl(from: from, to: to, bend: bend)
    let samples = curve(from, control, to)
    let head = min(width * 4, samples.map { hypot(to.x - $0.x, to.y - $0.y) }.max() ?? 0)
    let far = { (point: CGPoint) in hypot(to.x - point.x, to.y - point.y) >= head }
    guard head > 0, let index = samples.lastIndex(where: far) else { return nil }
    // 最后一个够远的采样点和下一个（不够远：最后一个采样点就是尖端）之间二分出底边中点
    let step = 1 / CGFloat(samples.count - 1)
    var (low, high) = (CGFloat(index) * step, CGFloat(index + 1) * step)
    for _ in 0..<24 {
      let middle = (low + high) / 2
      if far(quad(from, control, to, middle)) { low = middle } else { high = middle }
    }
    let base = quad(from, control, to, low)
    let length = hypot(to.x - base.x, to.y - base.y)
    guard length > 0 else { return nil }
    let axis = CGVector(dx: (to.x - base.x) / length, dy: (to.y - base.y) / length)
    // 杆：[0, low] 那段弧的控制点是 from → control 的 low 处；它在颈部的走向是 base − bodyControl
    let bodyControl = CGPoint(
      x: from.x + (control.x - from.x) * low, y: from.y + (control.y - from.y) * low)
    let end = CGVector(dx: base.x - bodyControl.x, dy: base.y - bodyControl.y)
    let skew = min(
      max(
        atan2(axis.dx * end.dy - axis.dy * end.dx, axis.dx * end.dx + axis.dy * end.dy), -.pi / 6),
      .pi / 6)
    let across = CGVector(
      dx: axis.dx * cos(skew) - axis.dy * sin(skew), dy: axis.dx * sin(skew) + axis.dy * cos(skew))
    /// 沿法向偏出 side 点（正数在前进方向的左边）
    func beside(_ point: CGPoint, _ direction: CGVector, _ side: CGFloat) -> CGPoint {
      CGPoint(x: point.x - direction.dy * side, y: point.y + direction.dx * side)
    }
    let body = curve(from, bodyControl, base)
    var run: [CGFloat] = [0]
    for (a, b) in zip(body, body.dropFirst()) {
      run.append(run.last! + hypot(b.x - a.x, b.y - a.y))
    }
    let total = max(run.last ?? 0, .ulpOfOne)
    let wing = head * tan(28 * .pi / 180)
    let neck = min(width * 0.6, wing)
    let tail = tapered ? width * 0.15 : neck
    var left: [CGPoint] = []
    var right: [CGPoint] = []
    for (index, point) in body.enumerated().dropLast() {
      // 切线：B'(s) ∝ (1 − s)(c − a) + s(b − c)；退化成 0 时用底边的朝向
      let s = CGFloat(index) / CGFloat(body.count - 1)
      let tangent = CGVector(
        dx: (1 - s) * (bodyControl.x - from.x) + s * (base.x - bodyControl.x),
        dy: (1 - s) * (bodyControl.y - from.y) + s * (base.y - bodyControl.y))
      let size = hypot(tangent.dx, tangent.dy)
      let direction =
        size > 0 ? CGVector(dx: tangent.dx / size, dy: tangent.dy / size) : across
      let half = tail + (neck - tail) * run[index] / total
      left.append(beside(point, direction, half))
      right.append(beside(point, direction, -half))
    }
    let path = CGMutablePath()
    path.addLines(
      between: left + [
        beside(base, across, neck), beside(base, across, wing), to, beside(base, across, -wing),
        beside(base, across, -neck),
      ] + right.reversed())
    path.closeSubpath()
    return path
  }

  private static func distance(from point: CGPoint, toSegment a: CGPoint, _ b: CGPoint) -> CGFloat {
    let dx = b.x - a.x
    let dy = b.y - a.y
    let lengthSquared = dx * dx + dy * dy
    guard lengthSquared > 0 else { return hypot(point.x - a.x, point.y - a.y) }
    let t = max(0, min(1, ((point.x - a.x) * dx + (point.y - a.y) * dy) / lengthSquared))
    return hypot(point.x - (a.x + t * dx), point.y - (a.y + t * dy))
  }
}
