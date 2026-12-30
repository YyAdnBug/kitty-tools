// 截图翻译的「原位覆盖」：把 OCR 认出的一段段文字从图上去掉，再把译文按原来的位置、原来的字色排回去，出一张能直接复制的图。
// 坐标全程是「像素、原点左下」，和 Vision 的归一化行框同一个方向，不用翻；CoreText 在这个坐标系里画字正好是正的。
// 排版规则（2026-11-06 改，原来每段各自从自己的行高缩起、一路能缩到 6.5，同一张图里字号忽大忽小）：
// 正文段（行高和全图正文差不到两成）统一用一个基准字号，标题、小字这类明显不一样高的按自己的行高；
// 英文正文译成中文时用字体的大写高度和原文行距还原字号，按字面顶边对齐，先按可用高度自然换行；
// 其它语言、代码块沿用原文基线。确实放不下才缩，最多到基准的四分之三、且不小于 10 pt，
// 再用上这段周围的空白（右边到邻栏、上下到别的段），整块居中排；
// 到这一步还放不下的段，等别的段都排好了再排一轮：两行排紧、最小缩到 10 pt（2026-12-30 用户定：一半留着原文像漏翻）；
// 还放不下的图上留原文，原文和译文交给截图页的卡片（2026-11-08 拍板 A1 A2 B1：原来一路缩到 6.5 像素，
// Retina 屏上约 3 pt，小选区里看不清）。
// 观感对照微信的截图翻译（2026-11-06 用户给的对比图），并修掉微信也有的毛病：
// - 只去掉字的像素，底色、渐变、边框留着；字色取原文的（灰字还是灰字）；
// - 保留段落起点和行距；英文转中文按字面上沿对齐，其它段按原文基线（从像素里量，不信被代码块撑高的 Vision 行框）；
// - 行内代码块跟着词走：原来的底框连字一起去掉，译文里还留着的代码词（`total_comments_evaluated`）在新位置
//   按原来的样子（底色、描边、上下高度、字色，等宽字体）重画底框——微信是把底框留在原处，译文折行之后就错位了；
// - 列表项的记号单独画，正文和原文的正文列对齐。

import CoreGraphics
import CoreText
import Foundation

nonisolated enum ScreenshotOverlay {
  /// 一段：行框并集（像素、原点左下）、接好的原文、段内的中位行高、有几行；出图时再从像素里量出基线、行距、代码块
  struct Segment: Equatable, Sendable {
    var box: CGRect
    var text: String
    var lineHeight: CGFloat
    /// 原文占几行：译文排得比它多才缩字号（比高度稳：译文的行高跟字体走，和原文对不上）
    var lineCount = 1
    /// 列表项的正文列离段框左边多远（第二行起的左边界，记号在它左边）；不是列表项、或者只有一行量不出来时是 0
    var inset: CGFloat = 0
    /// 段里拉丁字母 / 数字组成的词和它们的框（像素）：认哪些词在行内代码块里
    var words: [OCR.Word] = []
    /// 从像素里量出来的第一行基线、行距（基线到基线）；没量（纯几何的单测）时按行框估
    var baseline: CGFloat?
    var pitch: CGFloat?
    /// 从像素里量出来的真实单行墨迹高度（不含 Vision 行框余量；多行段取最高的一行）和单行段的垂直中心
    var inkHeight: CGFloat?
    var inkMidY: CGFloat?
    /// 段里的行内代码块：哪些词、长什么样；没有就 nil
    var code: Code?
    /// 近似纯色背景的闭合容器（像素）；没有可靠边界时 nil，仍走原来的文章排版。
    var container: CGRect?
    /// 已在翻译前分析过容器；nil 也是分析结果，出图时不再重复扫描整张图。
    var isAnalyzed = false
    /// 同一容器中，多行正文上方、左边对齐的单行标题。
    var isHeading = false
    /// 几行像代码（OCR.isCodeLine），和这一段是不是代码（markSourceCode）：是的话不翻，图上原样留着
    var codeLines = 0
    var isSourceCode = false

    var isControl: Bool {
      guard let container else { return false }
      return lineCount == 1 && container.height <= lineHeight * 3
        && container.width <= lineHeight * 16
    }
  }

  /// 行内代码块的样子，从原图量出来；译文里原样留着的代码词按它重画底框
  struct Code: Equatable, Sendable {
    /// 每个代码块里的词（按原文顺序）：一个代码块常常不止一个词（`View Copilot Metrics`、
    /// `pull_requests.total_copilot_applied_suggestions` 被 Vision 读成两个词），译文里整串出现才画
    var phrases: [[String]]
    var fill: RGB
    /// 描边（代码块边上和底色不一样的那一圈）和它多宽；没有描边时 nil
    var border: RGB?
    var borderWidth: CGFloat
    /// 代码块里字的颜色（常常比正文亮）；取不到 nil，用正文的
    var text: RGB?
    /// 底框比字左右各宽出多少、顶边在基线上方多少、底边在基线下方多少（像素）
    var padding: CGFloat
    var above: CGFloat
    var below: CGFloat
  }

  /// 一段排好之后要画的东西
  struct Span: Equatable, Sendable {
    /// 正文（列表记号拿出来另画）
    var text: String
    /// 列表记号：画在原文段框的左边、第一行的基线上
    var marker: String?
    /// 原文的段框
    var source: CGRect
    /// 要去字的范围：里面只换掉字的像素（有代码块的段连代码块的底框一起换），底色留着
    var erase: CGRect
    /// 用周围空白排的段（拍板 A2），译文那块另外去字（和原文不一定挨着，不并进 erase 的外接框）
    var cover: CGRect? = nil
    /// 译文实际占的地方（字、列表记号、重画的代码块）：段与段之间、和别的段的原文都不相交
    var area: CGRect = .zero
    /// 正文排在哪：左边界和宽度（画的时候按这个宽度折行）；底边是最多往下长到哪（下一段之前）
    var frame: CGRect
    /// 第一行的基线、行距（基线到基线）：一般和原文第一行的基线齐平、行距照原文；
    /// 用周围空白居中排的段（拍板 A2）是整块居中后的基线、字号的 1.25 倍
    var baseline: CGFloat
    var pitch: CGFloat
    var fontSize: CGFloat
    /// 字号缩了多少（拟合后 / 基准）：重画的代码块底框跟着缩
    var scale: CGFloat
    /// 原文的行高：去字时按它切小块、定毛边扩多少
    var lineHeight: CGFloat
    var code: Code?
    /// 容器内排版的字形和去字范围都受同一个内部边界约束。
    var clip: CGRect?
    var bold = false
  }

  /// 到字号下限也放不下的一段：图上留原文，原文和译文交给截图页的卡片
  struct Leftover: Equatable, Sendable {
    var source: String
    var translation: String
  }

  /// 翻好的一段在选区图里的位置（像素、原点左下；原文和译文占的地方合在一起）：截图页里点它看原文
  struct Block: Equatable, Sendable {
    var area: CGRect
    var source: String
    var translation: String
  }

  /// 认出来、分好段的字：同一个选区换语言、换服务再翻时交回来，不再识一遍
  struct Recognized: Sendable {
    var segments: [Segment]
    var source: String
  }

  /// 交给就地翻译的一块：图、图里每点几个像素（字号下限按点算）、被盖住的地方（打码；像素、原点左下）、
  /// 译成什么语言（nil = 自动）、上一次认出来的字、只认出一个词时要不要改去浮窗查（拍板 1；自动重翻的不去）
  struct Shot: Sendable {
    var image: CGImage
    var pixelsPerPoint: CGFloat = 1
    var covered: [CGRect] = []
    var target: Lang?
    var recognized: Recognized?
    var looksUp = false
  }

  /// 截图页的「翻译」：第二个参数给翻到一半的图（翻好几段先贴几段），返回最后的结果
  typealias Translate =
    @MainActor (Shot, @escaping @MainActor (CGImage) async -> Void) async ->
    Outcome

  /// 截图页就地翻译交回的结果：贴了译文的选区图（一段都没画时 nil）、放不下的段、全部段的译文（段间空一行，
  /// 卡片的「拷贝译文」拷它）、失败时的原因；prefersPanel：只认出一个词 / 词组，这一次改走翻译浮窗（看词典释义，
  /// 2026-12-16 拍板 1）；failed：几段没翻成（图上留着原文）
  struct Outcome: Sendable {
    var image: CGImage?
    var leftovers: [Leftover] = []
    var failed = 0
    var translation = ""
    var message: String?
    var prefersPanel = false
    /// 翻好的每一段在哪（放不下的也在里面）、哪家翻的（按段的顺序第一个用上的，短名）、认出来的字
    var blocks: [Block] = []
    var service: String?
    var recognized: Recognized?
  }

  struct RGB: Equatable, Hashable, Sendable {
    var red: CGFloat
    var green: CGFloat
    var blue: CGFloat

    /// 相对亮度（Rec. 601）：深底配白字、浅底配黑字
    var luminance: CGFloat { 0.299 * red + 0.587 * green + 0.114 * blue }

    /// 两个颜色差多少：三个通道里差得最大的那个（0–1）
    func distance(to other: RGB) -> CGFloat {
      max(abs(red - other.red), abs(green - other.green), abs(blue - other.blue))
    }

    /// 有多「彩」：最大通道减最小通道（灰、黑、白都接近 0）
    var chroma: CGFloat { max(red, green, blue) - min(red, green, blue) }

    static let light = RGB(red: 1, green: 1, blue: 1)
  }

  /// 字号下限（点，乘上图里每点几个像素才是像素）：系统界面的最小字号
  private static let minimumPoints: CGFloat = 10
  /// 用周围空白排时的行距（字号的倍数）：这时排法和原文对不上了，不再照原文的行距
  private static let blankLeading: CGFloat = 1.25
  /// 再排一轮（排紧）时上一行字的下沿到下一行字的上沿留多少（字号的倍数）
  private static let tightGap: CGFloat = 0.14
  /// 字号和 OCR 行高之比：Vision 的行框从上伸部到下伸部；0.9 时汉字的字面和原文的大写字母、上伸部差不多高（对照微信）
  static let fontPerLineHeight: CGFloat = 0.9
  /// 量不到基线时（纯几何的单测）按行框估：基线在行框顶边往下多少（行高的倍数）
  private static let baselineDrop: CGFloat = 0.72
  /// 代码词用等宽字体，比正文小一点（GitHub 的行内代码是正文的 85%）
  private static let codeScale: CGFloat = 0.88
  /// 行高和全图正文差不到这么多就算正文、用统一的基准字号
  private static let bodyTolerance: CGFloat = 0.2
  /// 译文太长时字号最多缩到基准的这么多（也不小于 minimumPoints），再长就借空白
  private static let shrinkFloor: CGFloat = 0.75
  /// 去字的范围在段框外再扩多少（行高的倍数）：盖住抗锯齿的毛边和 Vision 略紧的边缘，
  /// 但不能扩太大把紧邻的图标抹掉；行内代码块的底框由 code.padding / above / below 单独扩展
  private static let erasePad: CGFloat = 0.14
  /// 和所在那一小块的底色差过这么多才算字（0–1）：GitHub 深色页里行内代码块的底 (22,27,34) 和页面底 (1,4,9)
  /// 只差 25 / 255、描边差 32 / 255，都不算字；字和底色一般差一半以上
  private static let inkThreshold: CGFloat = 0.16
  /// 和底色差过这么多算「不是底色」（代码块的底、描边）：截图无损，没有压缩噪点
  private static let fillThreshold: CGFloat = 0.03

  // MARK: 分段

  /// OCR 的行 → 按段分好的块（切段规则同 OCR.paragraphs）。纯函数，配单测
  static func segments(of lines: [OCR.Line], imageSize: CGSize) -> [Segment] {
    guard imageSize.width > 0, imageSize.height > 0 else { return [] }
    func pixels(_ box: CGRect) -> CGRect {
      CGRect(
        x: box.minX * imageSize.width, y: box.minY * imageSize.height,
        width: box.width * imageSize.width, height: box.height * imageSize.height)
    }
    return OCR.groups(lines).compactMap { group in
      let text = OCR.joinLine(group.map(\.text))
      guard !text.isEmpty else { return nil }
      var box = CGRect.null
      for line in group { box = box.union(line.box) }
      guard !box.isNull else { return nil }
      let heights = group.map { $0.box.height * imageSize.height }.sorted()
      let lineHeight = heights[heights.count / 2]
      // 列表项的正文列：第二行起的左边界（第一行左边是记号）
      var inset: CGFloat = 0
      if group.count > 1, OCR.listMarker(group[0].text) != nil,
        let column = group.dropFirst().map(\.box.minX).min()
      {
        let measured = (column - box.minX) * imageSize.width
        if measured > 0, measured < 4 * lineHeight { inset = measured }
      }
      return Segment(
        box: pixels(box), text: text, lineHeight: lineHeight, lineCount: group.count, inset: inset,
        words: group.flatMap(\.words).map { OCR.Word(text: $0.text, box: pixels($0.box)) },
        codeLines: group.count { OCR.isCodeLine($0.text) })
    }
  }

  /// 翻译前先剥离粘在行首的误认图标，再结合容器、字色、底色、分隔线和左侧图标来切段：
  /// 标签不能混进正文，白色标题不能吞掉灰色副标题，带图标的菜单项不能合并成一大段。
  /// 只读图像，放在后台做；识别与翻译仍使用同一份 Segment，不改原文或让服务猜布局。
  @concurrent static func prepareSegments(of lines: [OCR.Line], in image: CGImage) async
    -> [Segment]
  {
    let size = CGSize(width: image.width, height: image.height)
    guard let context = canvas(like: image), let data = context.data else {
      return segments(of: lines, imageSize: size)
    }
    context.draw(image, in: CGRect(origin: .zero, size: size))
    let original = Pixels(
      data: data.assumingMemoryBound(to: UInt8.self), width: context.width,
      height: context.height, bytesPerRow: context.bytesPerRow
    ).snapshot()
    // 先剥离粘在行首的误认图标前缀、保护行尾的数字角标（如 `Needs your review 0` 里的圆形 `0`），再用原图像素
    // 对齐有字的行的左右边界（PR #69）。纯符号的行（图标被单独认成 `→`）照旧留着当段：不翻、不擦，别的段去字时
    // 也绕开它（render 的 protecting）
    // ponytail: 这几步和下面切段的门槛（字色 0.18 / 0.24、底色 0.045、分隔线、图标列、字号跳变 1.32 / 1.25）只在
    // GitHub 深色页和官网的应用截图上调过；换了版面切错、擦错时拿那张截图回来调，样本多了再建一套带标注的截图集跑回归
    let cleaned = alignPixelBounds(
      stripTrailingBadges(
        stripLeadingIcons(lines, imageSize: size, in: original), imageSize: size, in: original),
      imageSize: size, in: original)
    var detector = ScreenshotRegions(width: image.width, height: image.height)
    var result: [Segment] = []
    var run: [OCR.Line] = []
    var previousBox: CGRect?
    var previousHeight: CGFloat = 0
    var previousInkHeight: CGFloat?
    var previousContainer: CGRect?
    var previousInk: RGB?
    var previousBackground: RGB?
    var previousHasIcon = false
    func flush() {
      for var segment in segments(of: run, imageSize: size) {
        segment = measure(segment, in: original)
        segment.container = previousContainer
        segment.isAnalyzed = true
        result.append(segment)
      }
      run.removeAll(keepingCapacity: true)
    }
    for line in cleaned {
      guard let single = segments(of: [line], imageSize: size).first else { continue }
      let background = original.background(of: single.box, erasing: single.box)
      let container = detector.container(
        around: single.box, lineHeight: single.lineHeight, background: background,
        color: original.color)
      let ink = original.foreground(in: single.box, background: background)
      let currentInkHeight = original.inkMetrics(in: single.box, background: background)?.height
      let hasIcon = original.hasLeadingIcon(
        leftOf: single.box, lineHeight: single.lineHeight, background: background)
      let inkThresholdForSplit: CGFloat = container != nil ? 0.18 : 0.24
      let changedInk =
        previousInk.flatMap { old in ink.map { old.distance(to: $0) > inkThresholdForSplit } }
        ?? false
      let changedBackground =
        previousBackground.map { $0.distance(to: background) > 0.045 } ?? false
      let separatedByRule: Bool =
        if let prev = previousBox {
          original.hasHorizontalSeparator(
            between: prev, and: single.box, background: background)
        } else { false }
      let iconMenuRows: Bool =
        if let prev = previousBox, previousHasIcon, hasIcon {
          abs(prev.minX - single.box.minX) <= max(previousHeight, single.lineHeight) * 0.6
        } else { false }
      // 标题和小号说明文字（如 `Views` vs `No saved views`）：仅当大字在上方、小字在下方（且非小写开头的段落尾行），
      // 并且行高与实测墨迹高度同时明显跳变时断开，避免长文章中无降部行被误切。
      var sizeJump = false
      if previousHeight > 0, let pInk = previousInkHeight, let cInk = currentInkHeight, pInk > 0,
        cInk > 0
      {
        let prevShort =
          run.last.map { $0.text.split(whereSeparator: \.isWhitespace).count <= 4 } ?? false
        let startsLower = line.text.first?.isLowercase == true
        let upperBigger = previousHeight > single.lineHeight && pInk > cInk
        sizeJump =
          prevShort && upperBigger && !startsLower
          && previousHeight > 1.32 * single.lineHeight
          && pInk > 1.25 * cInk
      }
      if !run.isEmpty,
        previousContainer != container || changedInk || changedBackground || separatedByRule
          || iconMenuRows || sizeJump
      {
        flush()
      }
      run.append(line)
      previousBox = single.box
      previousHeight = single.lineHeight
      previousInkHeight = currentInkHeight
      previousContainer = container
      previousInk = ink
      previousBackground = background
      previousHasIcon = hasIcon
    }
    flush()
    // 同一个闭合容器里如果包含多个水平并排的段（例如整条导航栏/过滤栏），
    // 不能把里面的每个标签当成单独居中按钮（否则会被画到整个顶栏的正中间）。
    var containerCounts: [CGRect: Int] = [:]
    for seg in result {
      if let c = seg.container { containerCounts[c, default: 0] += 1 }
    }
    for index in result.indices {
      if let c = result[index].container, (containerCounts[c] ?? 0) > 1,
        result[index].lineCount == 1, c.height <= result[index].lineHeight * 3.5
      {
        result[index].container = nil
      }
    }
    markHeadings(&result)
    markSourceCode(&result)
    return result
  }

  /// 剥离被 Vision 粘在行首的误认图标（如绿色 PR 图标被认成 `"I "`、人像被认成 `"& "`、胶囊边被认成 `") "`）。
  /// 前缀里没有字母、数字的（`&`、`)`、`→`）直接剥；有字母或数字的（`We`、`40%`、`1)`）只在和正文颜色明显不同时才剥
  /// ——同色的多半是真字，宁可留一个怪字也不丢字（PR #69 修正：原来按左对齐列判断，把 `We will…` 的 We、
  /// `40% faster` 的 40% 剥掉了）。同色的列表记号留给列表排版。
  private static func stripLeadingIcons(
    _ lines: [OCR.Line], imageSize: CGSize, in original: Snapshot
  ) -> [OCR.Line] {
    guard imageSize.width > 0, imageSize.height > 0 else { return lines }
    return lines.map { line in
      guard let space = line.text.firstIndex(where: \.isWhitespace) else { return line }
      let prefix = String(line.text[..<space])
      let rest = String(line.text[space...]).trimmingCharacters(in: .whitespaces)
      guard !prefix.isEmpty, prefix.count <= 3, !rest.isEmpty,
        hasTranslatableContent(rest), !prefix.hasPrefix("#")
      else { return line }
      let isListMarker = OCR.listMarker(line.text) != nil

      let pxBox = CGRect(
        x: line.box.minX * imageSize.width, y: line.box.minY * imageSize.height,
        width: line.box.width * imageSize.width, height: line.box.height * imageSize.height)
      let h = max(1, pxBox.height)
      // 找剩余正文的起点：优先用 words 里在 prefix 之后的第一个词的 minX
      let firstRestWord = rest.matches(of: /[A-Za-z0-9_]+/).first.map { String($0.output) }
      let matchedWord = line.words.first { word in
        let wx = word.box.minX * imageSize.width
        guard wx > pxBox.minX + h * 0.35 else { return false }
        return firstRestWord.map { word.text.caseInsensitiveCompare($0) == .orderedSame } ?? true
      }
      let nextPxX =
        matchedWord.map { $0.box.minX * imageSize.width }
        ?? (pxBox.minX + min(pxBox.width * 0.35, h * CGFloat(prefix.count) * 0.75))
      guard nextPxX > pxBox.minX + 2, nextPxX < pxBox.maxX - 4 else { return line }

      let prefixRect = CGRect(
        x: pxBox.minX, y: pxBox.minY, width: max(2, nextPxX - pxBox.minX), height: pxBox.height)
      let restRect = CGRect(
        x: nextPxX, y: pxBox.minY, width: max(2, pxBox.maxX - nextPxX), height: pxBox.height)
      let bg = original.background(of: restRect, erasing: restRect)
      let prefixInk = original.foreground(in: prefixRect, background: bg)
      let restInk = original.foreground(in: restRect, background: bg)

      // 前缀与正文的像素前景色差明显（如绿色 PR 图标被认成 `"I "` 或 `"1) "` vs 白色标题）：还得彩度也差得多——
      // 小字的抗锯齿让同一种黑字量出深浅不同的灰（1 倍图上「Top 10」的 Top 被当成异色剥掉过）
      let colorMismatch =
        prefixInk.flatMap { p in
          restInk.map { p.distance(to: $0) > 0.22 && abs(p.chroma - $0.chroma) > 0.15 }
        } ?? false
      // 同色的合法列表记号（`•`、`- `、`1.`）保留给列表排版逻辑；异色的则是彩色图标误认
      if isListMarker, !colorMismatch { return line }
      let hasLetterOrDigit = prefix.unicodeScalars.contains {
        CharacterSet.letters.contains($0) || CharacterSet.decimalDigits.contains($0)
      }
      guard colorMismatch || !hasLetterOrDigit else { return line }
      // 剥离行首图标（如 `>`、`›`、`•`、绿色 PR 图标）后，用原图像素跳过第一个图标像素团与空白间隙，
      // 精准定位到正文首字母的真实左边界，避免信 Vision 的估算词框把 `>` 箭头擦掉。
      let pixelRestX = original.skipLeadingGlyph(
        in: pxBox, startingAfter: pxBox.minX, background: bg)
      let finalMinPxX = pixelRestX ?? nextPxX
      let newMinX = min(line.box.maxX - 0.002, finalMinPxX / imageSize.width)
      let newBox = CGRect(
        x: newMinX, y: line.box.minY, width: max(0.001, line.box.maxX - newMinX),
        height: line.box.height)
      let newWords = line.words.filter { $0.box.midX >= newMinX - 0.002 }
      return OCR.Line(text: rest, box: newBox, words: newWords)
    }
  }

  /// 保护行尾的独立数字角标/胶囊（如 GitHub 的 `Needs your review 0`、`Waiting for review or checks 1`）：
  /// Vision 常把右边的圆形 `0` 认成尾随 `o` 或 `0` 并吞进文字框，翻译时又把 `o`/`1` 丢掉导致角标被擦空。
  /// 当末尾是单个 `o`/`O`、或者外面有一圈胶囊底的短数字，且在原图像素里与正文之间隔着明显的空白时，把它从文本和
  /// 行框里剥离出来，让原图的角标留着。光秃秃的数字（`macOS 15`、`Chapter 3`、`instead of 3`）是正文，不剥
  /// （PR #69 修正：原来只看空隙，把这些数字从原文里剥掉、译文跟着少了）。
  private static func stripTrailingBadges(
    _ lines: [OCR.Line], imageSize: CGSize, in original: Snapshot
  ) -> [OCR.Line] {
    guard imageSize.width > 0, imageSize.height > 0 else { return lines }
    return lines.map { line in
      guard let match = line.text.firstMatch(of: /\s+([0-9]{1,3}|[oO])$/) else { return line }
      let head = String(line.text[..<match.range.lowerBound]).trimmingCharacters(in: .whitespaces)
      guard head.count >= 3, hasTranslatableContent(head) else { return line }
      let pxBox = CGRect(
        x: line.box.minX * imageSize.width, y: line.box.minY * imageSize.height,
        width: line.box.width * imageSize.width, height: line.box.height * imageSize.height)
      let bg = original.background(of: pxBox, erasing: pxBox)
      // 英文句子几乎不会以孤立的 `o`/`O` 结尾（多半是圆形 `0` 角标被 Vision 认错），门槛放宽到 0.18h；
      // 数字角标（如 `Waiting for review or checks 1`）门槛用 0.25h，避开正常句内空格
      let suffix = String(match.output.1)
      let isLetterO = suffix == "o" || suffix == "O"
      let minGap = pxBox.height * (isLetterO ? 0.18 : 0.25)
      // 从右往左跳过末尾胶囊像素团，找到前面正文真正的像素右边界
      guard
        let (textEndX, badge) = original.trimTrailingCluster(
          in: pxBox, background: bg, minGap: minGap),
        textEndX > pxBox.minX + pxBox.height
      else { return line }
      // 数字要有胶囊底（isCapsule）：光秃秃的数字是正文
      // ponytail: 描边不填色的胶囊会被当成正文、角标数字跟着翻；真遇到再加「四周一圈都是描边色」那种判断
      guard isLetterO || original.isCapsule(columns: badge, in: pxBox, background: bg)
      else { return line }
      let newMaxX = textEndX / imageSize.width
      let newBox = CGRect(
        x: line.box.minX, y: line.box.minY, width: max(0.002, newMaxX - line.box.minX),
        height: line.box.height)
      let newWords = line.words.filter { $0.box.midX <= newMaxX + 0.002 }
      return OCR.Line(text: head, box: newBox, words: newWords)
    }
  }

  /// 用原图像素精准校准每一行的左右边界：
  /// ① 若右边界恰好切在最后一个单词中间（如 `Awaiting approval` 漏出 `roval`），沿同色墨迹向右补齐到空白列；
  /// ② 若左边界把左侧紧邻的独立图标/箭头（与正文隔着一段纯底色间隙，且宽度像图标）误包进来，自动收紧到正文起点。
  private static func alignPixelBounds(
    _ lines: [OCR.Line], imageSize: CGSize, in original: Snapshot
  ) -> [OCR.Line] {
    guard imageSize.width > 0, imageSize.height > 0 else { return lines }
    return lines.map { line in
      guard hasTranslatableContent(line.text) else { return line }
      let pxBox = CGRect(
        x: line.box.minX * imageSize.width, y: line.box.minY * imageSize.height,
        width: line.box.width * imageSize.width, height: line.box.height * imageSize.height)
      let bg = original.background(of: pxBox, erasing: pxBox)
      guard let ink = original.foreground(in: pxBox, background: bg) else { return line }
      var minPx = pxBox.minX
      var maxPx = pxBox.maxX
      // 过滤掉无意包进左边缘的异色图标（如绿色 PR 图标被检测框左扩吃进白色标题框）
      if let trimmedLeft = original.trimLeadingForeignColor(
        in: pxBox, background: bg, ink: ink)
      {
        minPx = max(minPx, trimmedLeft)
      }
      // 若右边界切在同色文字墨迹上，向右延伸到连续空白列（最多 1.6 倍行高）
      maxPx = original.extendRightThroughText(
        from: maxPx, yRange: pxBox.minY...pxBox.maxY, maxStep: pxBox.height * 1.6,
        background: bg, ink: ink)
      // 若左边界切在同色文字墨迹上，向左补齐首字母（最多 0.5 倍行高）
      minPx = original.extendLeftThroughText(
        from: minPx, yRange: pxBox.minY...pxBox.maxY, maxStep: pxBox.height * 0.5,
        background: bg, ink: ink)
      let newBox = CGRect(
        x: minPx / imageSize.width, y: line.box.minY,
        width: max(0.002, (maxPx - minPx) / imageSize.width), height: line.box.height)
      return OCR.Line(text: line.text, box: newBox, words: line.words)
    }
  }

  private static func markHeadings(_ segments: inout [Segment]) {
    for index in segments.indices {
      let segment = segments[index]
      guard let container = segment.container, !segment.isControl, segment.lineCount == 1 else {
        continue
      }
      segments[index].isHeading = segments.contains {
        $0.container == container && $0.lineCount > 1 && $0.box.maxY < segment.box.minY
          && abs($0.box.minX - segment.box.minX) < segment.lineHeight * 0.5
      }
    }
  }

  /// 哪几段是代码（2026-12-30：代码送去翻会把关键字译成中文、标点换成全角）：整张图里像代码的行至少 3 行时，过半的行
  /// 像代码的段；「$ 命令」一行就算。注释（多半换了颜色、自成一段）、代码外面的正文照翻。纯函数，配单测。
  /// ponytail: 只有一两行、又没有提示符的代码照旧送去翻（和「2 file(s)」这种界面文字分不开）；和代码同色、
  /// 切在同一段里的注释也跟着留原文
  static func markSourceCode(_ segments: inout [Segment]) {
    let total = segments.reduce(0) { $0 + $1.codeLines }
    for index in segments.indices {
      let segment = segments[index]
      segments[index].isSourceCode =
        total >= 3
        ? segment.codeLines * 2 > segment.lineCount
        : segment.lineCount == 1 && OCR.isCommand(segment.text)
    }
  }

  /// 这段有没有值得翻译的内容：字母、数字、汉字都算；纯标点、分隔线、装饰符不算。
  /// OCR 常把一条分割线认成 `———`、把项目符号认成 `•`，这种送去有道网页版会直接回错误码 40，
  /// 一段失败就拖垮整张图（分段翻译是串行的）
  static func hasTranslatableContent(_ text: String) -> Bool {
    text.unicodeScalars.contains {
      CharacterSet.letters.contains($0) || CharacterSet.decimalDigits.contains($0)
    }
  }

  // MARK: 排版

  /// 每段用多大字号、画在哪：只算几何，不碰像素（基线、代码块在 render 里先量好放进 Segment）。
  /// pixelsPerPoint 是图里每点几个像素（Retina 屏 2），字号下限按点算。到下限也放不下的段不画、不去字，
  /// 下标放进 leftovers（图上留原文，截图页把译文放进卡片）。
  /// isBlank(区域, 除去的框, 原文的框)：原图里这块（除去原文那块）是不是空的——往外借的地方要先问它（render 按像素答，
  /// 底色按原文的框贴身那一圈取；纯几何的单测不给，当处处都空）。
  /// covered：被打码盖住的地方，译文不排进去（会被盖得看不清）；原文本身跨着打码的段也交给卡片。纯函数，配单测
  static func layout(
    segments: [Segment], translations: [String], imageSize: CGSize, pixelsPerPoint: CGFloat = 1,
    covered: [CGRect] = [],
    isBlank: (CGRect, CGRect, CGRect) -> Bool = { _, _, _ in true }
  ) -> (spans: [Span], leftovers: [Int]) {
    let body = bodyLineHeight(segments)
    let bodyInkHeight = bodyInkHeight(segments, body: body)
    let bodyPitch = bodyPitch(segments, body: body)
    let bounds = CGRect(origin: .zero, size: imageSize)
    var spans: [Span] = []
    var leftovers: [Int] = []
    // 放不下的排到队尾、再来一轮（squeezes）：等别的段都按平常的排法排好了才缩、才排紧，不抢它们的地方
    var queue = segments.indices.map { (index: $0, squeezes: false) }
    var next = 0
    while next < queue.count {
      let (index, squeezes) = queue[next]
      next += 1
      guard index < translations.count else { continue }
      let segment = segments[index]
      let (marker, translated) = listItem(
        translations[index].trimmingCharacters(in: .whitespacesAndNewlines), source: segment.text)
      // 代码词换回原文的写法（服务常把句首的 `total_…` 改成 `Total_…`）
      let text =
        segment.code.map { codeSpans(in: translated, phrases: $0.phrases).text } ?? translated
      // 纯符号的段（分隔线、装饰符，OCR 常认成 `———`）不覆盖：里面没有可翻译的内容，
      // 送去服务那边还会直接回错误码（有道网页版是 40）
      guard !text.isEmpty, Self.hasTranslatableContent(segment.text) else { continue }
      // 打码压着这段的字（只蹭到行框边上一点的不算）：留原文，译文进卡片
      let core = segment.box.insetBy(
        dx: min(segment.lineHeight * 0.2, segment.box.width / 4), dy: segment.lineHeight * 0.2)
      if covered.contains(where: { $0.intersects(core) }) {
        leftovers.append(index)
        continue
      }
      let hidden = covered.filter { !$0.intersects(segment.box) }
      if segment.container != nil, segment.code == nil, marker == nil {
        if let span = containerSpan(
          segment, text: text,
          others: segments.filter { $0.box != segment.box }.map(\.box) + spans.map(\.area) + hidden,
          pixelsPerPoint: pixelsPerPoint, squeezes: squeezes, isBlank: isBlank)
        {
          spans.append(span)
          continue
        }
        // 单行小控件按钮（如 50 字硬塞进小按钮）放不下时不能穿破按钮边框；
        // 其余容器正文段（如弹窗多行说明）放不下时回退到下面的原位紧缩排法，不轻易放弃留英文。
        if segment.isControl {
          if squeezes { leftovers.append(index) } else { queue.append((index, true)) }
          continue
        }
      }
      let box = segment.box
      let others = segments.indices.filter { $0 != index }.map { segments[$0].box } + hidden
      let gap = max(2, segment.lineHeight * 0.3)
      let margin = max(2, segment.lineHeight * 0.2)

      // 正文统一一个基准：行高和全图正文差不到两成的都按正文的行高定字号、行距
      let isBody = abs(segment.lineHeight - body) <= body * bodyTolerance
      let lineHeight = isBody ? body : segment.lineHeight
      let effectiveInkHeight = isBody ? bodyInkHeight : segment.inkHeight
      // 英文正文译成中文时，用实际源字形高度（正文统一参考串，非正文用自身字形和实测墨迹高度）还原字号，
      // 避免把带降部的行高当成大写高度导致中文字号被过度放大。
      let calibrated = readingFontSize(
        source: segment.text, referenceSample: isBody ? "Agyp" : segment.text, translation: text,
        lineHeight: lineHeight, inkHeight: effectiveInkHeight,
        pitch: isBody ? bodyPitch : segment.pitch ?? estimatedPitch(segment), code: segment.code)
      let nominal = calibrated ?? lineHeight * fontPerLineHeight
      // 行距至少容得下放大后的中文字面，避免密集的原文行距把两行译文压在一起。
      let pitch = max(
        calibrated.map { $0 * 1.2 } ?? 0,
        min(
          max(
            segment.pitch ?? estimatedPitch(segment) ?? (isBody ? bodyPitch : nil) ?? lineHeight
              * 1.3,
            lineHeight * 0.9),
          lineHeight * 2.5))

      // 右边**整个在本段右边**、高度上有重叠的那一栏：放宽译文时要让出它的位置。只看左边界在不在本段右边界之外——
      // 原来是「左边界比本段的靠右」就算，段框是几行的并集、又高又宽，同一栏里下一段的段框（或者被拆开的半行）
      // 左边界只要缩进一点就被当成邻栏，宽度被截成二十几像素，字号一路缩到最小（2026-11-06）。
      // 已经排好的段按它的译文实际占的地方算（它可能借了空白、排到了这段旁边；2026-11-08 评审复现过两栏叠字）
      let placed = spans.map(\.area)
      let obstacles = others + placed
      let column = obstacles.filter {
        $0.minX >= box.maxX - 0.5 && overlaps($0, box, vertically: true)
      }
      .map(\.minX).min()
      let rightRoom = (column ?? imageSize.width) - margin - box.minX
      let width = max(8, min(box.width * 1.25, rightRoom))
      // 列表项：记号画在段框左边，正文从原文的正文列起；量不出正文列时让出「记号 + 空格」的宽度
      let inset =
        segment.inset > 0
        ? segment.inset : marker.map { textWidth($0 + " ", fontSize: nominal) } ?? 0
      let columnWidth = max(8, width - inset)
      let left = box.minX + inset

      // 去字的范围：段框四边各往外扩一点，但不超过和那一边最近的另一段之间空隙的一半，别动到人家
      func pad(_ room: CGFloat?) -> CGFloat {
        max(1, min(segment.lineHeight * erasePad, (room ?? .infinity) / 2))
      }
      let leftGap = others.filter {
        $0.maxX <= box.minX + 0.5 && overlaps($0, box, vertically: true)
      }
      .map { box.minX - $0.maxX }.min()
      let above = others.filter {
        $0.minY >= box.maxY - 0.5 && overlaps($0, box, vertically: false)
      }
      .map { $0.minY - box.maxY }.min()
      let under = others.filter {
        $0.maxY <= box.minY + 0.5 && overlaps($0, box, vertically: false)
      }
      .map { box.minY - $0.maxY }.min()
      let eraseMinX = box.minX - pad(leftGap)
      let padRight = box.maxX + pad(column.map { $0 - box.maxX })

      // 往下能长到哪：**这一整条**（比原文宽）下面、横向有重叠的段里最高的那个顶边，再留一点空；
      // 下面没东西就到图片底边。横向范围要用放宽后的宽度，不然放宽的部分会压到下面那列的字
      let below = obstacles.filter {
        $0.maxY < box.maxY - 0.5 && $0.maxX > eraseMinX && $0.minX < box.minX + width
      }
      .map(\.maxY).max()
      let bottom: CGFloat = if let below { max(0, min(box.minY, below + gap)) } else { 0 }

      // 英文转中文时：单行段按字形视觉中心对齐原文字中线（和旁边图标齐平），多行段按字面顶边对齐原文；
      // 其它语言和代码块沿用原文基线。
      let originalBaseline: CGFloat
      if calibrated != nil {
        if segment.lineCount == 1 {
          let targetMidY = segment.inkMidY ?? box.midY
          originalBaseline = targetMidY - glyphMidY(text, fontSize: nominal)
        } else {
          originalBaseline = box.maxY - glyphTop(text, fontSize: nominal)
        }
      } else {
        originalBaseline = segment.baseline ?? box.maxY - segment.lineHeight * baselineDrop
      }
      let floorSize = smallestFontSize(nominal: nominal, pixelsPerPoint: pixelsPerPoint)
      // 译文实际占的地方（字、列表记号、重画的代码块）：照原文基线排的，顶边就是原文的顶边（字号按原文的行高定，
      // 字面落在原文那一行里；不往上多算，挨得很紧的上一段、贴着图片顶边的段才不会被当成放不下）
      func area(_ used: CGFloat, top: CGFloat? = nil, bottom: CGFloat) -> CGRect {
        let x0 = marker == nil ? left : min(left, box.minX)
        let top = top ?? box.maxY
        return CGRect(x: x0, y: bottom, width: left + used - x0, height: top - bottom)
      }
      // 一个排法能不能用：译文占的地方不碰别的段的原文、不碰已经排好的段的译文（每个都查相交，不按方向筛——
      // 跨过本段边的那种按方向筛会漏掉，2026-11-08 独立复查 3000 个随机版面里叠了 14 次）；伸出原文那块的地方，
      // 原图里得是空的（只有底色、顶多一两条细线）：图标、色点、开关这些不是字，识字框看不见它们，排过去去字会把
      // 它们擦掉、译文也压在上面（2026-11-08 真截图探针：首页的应用图标被抹花）
      let own = box.insetBy(dx: -segment.lineHeight * erasePad, dy: -segment.lineHeight * erasePad)
      func usable(_ rect: CGRect) -> Bool {
        let probe = rect.insetBy(dx: 0.5, dy: 0.5)
        return bounds.insetBy(dx: -0.5, dy: -0.5).contains(rect)
          && !obstacles.contains { $0.intersects(probe) } && isBlank(rect, own, box)
      }

      // 先照原文的基线排（缩到下限、往下借空白）；不行就用上这段周围的空白（拍板 A2）；还不行图上留原文（B1）
      typealias Placement = (
        fitted: (fontSize: CGFloat, pitch: CGFloat, textBottom: CGFloat), baseline: CGFloat,
        frame: CGRect, area: CGRect, aligned: Bool
      )
      // 照原文的基线、原文那一栏（放宽到 1.25 倍）排，最小缩到 floor；borrows 是 false 时不往下借空白
      func alignedPlacement(floor: CGFloat, borrows: Bool = true) -> Placement? {
        guard
          let aligned = fit(
            text, width: columnWidth, nominal: nominal, floor: floor, pitch: pitch,
            lineCount: segment.lineCount, baseline: originalBaseline, bottom: bottom,
            code: segment.code, borrows: borrows),
          case let taken = area(
            extent(text, width: columnWidth, fontSize: aligned.fontSize, code: segment.code),
            bottom: aligned.textBottom),
          usable(taken)
        else { return nil }
        return (
          aligned, originalBaseline,
          CGRect(
            x: left, y: bottom, width: columnWidth, height: max(box.height, box.maxY - bottom)),
          taken, true
        )
      }
      // 用上这段周围的空白（拍板 A2）：右边到邻栏（或图片右边），上下到这一整条横向范围里最近的别的段、已经排好的段
      // （没有就到图片边）；这段自己的框总是用得上（邻段挨得比 gap 还近时不扣成比自己还矮）。左边界不动（和原文的
      // 正文列对齐）。这里只是先划个范围，用不用得上最后还要过 usable
      let right = (column ?? imageSize.width) - margin
      let across = obstacles.filter { $0.maxX > left && $0.minX < right }
      let roof = across.filter { $0.minY >= box.maxY - 0.5 }.map(\.minY).min()
      let soil = across.filter { $0.maxY <= box.minY + 0.5 }.map(\.maxY).max()
      let ceiling = max(box.maxY, roof.map { $0 - gap } ?? imageSize.height - margin)
      let ground = min(box.minY, soil.map { $0 + gap } ?? margin)
      let room = right - left
      let frame = CGRect(x: left, y: ground, width: room, height: ceiling - ground)
      // 在原文的基线上用满右边的空白（行距照原文，同样缩到下限、往下借），基线还对得上
      func widePlacement(floor: CGFloat, borrows: Bool = true) -> Placement? {
        guard
          let wide = fit(
            text, width: room, nominal: nominal, floor: floor, pitch: pitch,
            lineCount: segment.lineCount, baseline: originalBaseline, bottom: ground,
            code: segment.code, borrows: borrows),
          case let taken = area(
            extent(text, width: room, fontSize: wide.fontSize, code: segment.code),
            bottom: wide.textBottom),
          usable(taken)
        else { return nil }
        return (wide, originalBaseline, frame, taken, false)
      }
      // 整块居中、用上下的空白
      func blankPlacement() -> Placement? {
        guard
          let blank = fitInBlank(
            text, width: room, nominal: nominal, floor: floorSize, top: ceiling, bottom: ground,
            center: box.midY, code: segment.code),
          case let taken = area(blank.block.width, top: blank.block.maxY, bottom: blank.block.minY),
          usable(taken)
        else { return nil }
        return (
          (blank.fontSize, blank.pitch, blank.block.minY), blank.baseline, frame, taken, false
        )
      }
      // 一行的段（标题、标签、一句话）：原字号、还是一行，往右边的空白排得下就这么排，不先在原文那一栏里缩——
      // 不然只长一点的「使用步骤 → Usage steps」缩成 0.85 倍，旁边长得多、直接用了右边空白的列表项反而是原字号，
      // 同样大的字翻出来大小不一（2026-11-10 用户的有序列表截图）。一行放不下的照旧：先在原文那一栏里缩、往下借，
      // 再用满右边，再用上下的空白。多行的段不往右撑：整段撑出原文的栏不好看
      let sameSize =
        segment.lineCount == 1
        ? alignedPlacement(floor: nominal, borrows: false)
          ?? widePlacement(floor: nominal, borrows: false) : nil
      // 正文先按可用高度自然换行，允许比原文多行；确实放不下时再缩字。
      let readable = calibrated != nil ? alignedPlacement(floor: nominal) : nil
      // 兜底原位紧缩（英译中优先塞回原框内，PR #69）：
      // ① 先在原文自身宽度内缩字折行并过 usable；
      // ② 若仍被 isBlank 误杀（例如原框边缘有细线/色点），则在原文自身 box 范围内缩字塞进 box 内部：
      //    原文自己本来就长在 box 里，完全落进 box 内部绝不会压到任何外部图标、边框或其他文字。
      // 字号同样不低于 floorSize（拍板 A1：3/4、不小于 10 pt）：再放不下就留原文、交给译文卡片（B1）
      func compactInPlace() -> Placement? {
        guard calibrated != nil else { return nil }
        let tightFloor = floorSize
        let strictWidth = max(8, min(columnWidth, box.width - inset))
        if let fitted = fit(
          text, width: strictWidth, nominal: nominal, floor: tightFloor, pitch: pitch,
          lineCount: segment.lineCount, baseline: originalBaseline, bottom: bottom,
          code: segment.code, borrows: true)
        {
          let taken = area(
            extent(text, width: strictWidth, fontSize: fitted.fontSize, code: segment.code),
            bottom: fitted.textBottom)
          if usable(taken) {
            let compactFrame = CGRect(
              x: left, y: bottom, width: strictWidth, height: max(box.height, box.maxY - bottom))
            return (fitted, originalBaseline, compactFrame, taken, true)
          }
        }
        if let blank = fitInBlank(
          text, width: strictWidth, nominal: nominal, floor: tightFloor,
          top: ceiling, bottom: ground, center: box.midY, code: segment.code)
        {
          let taken = area(blank.block.width, top: blank.block.maxY, bottom: blank.block.minY)
          if usable(taken) {
            let compactFrame = CGRect(
              x: left, y: ground, width: strictWidth, height: ceiling - ground)
            return (
              (blank.fontSize, blank.pitch, blank.block.minY), blank.baseline, compactFrame, taken,
              false
            )
          }
        }
        // 最终原位保底：严格在原框 box 内（免除外部 isBlank 误杀，并放宽长英文词/URL 的 splitsWord），
        // 只避开原本不与 box 重叠的其他段，确保正常英译中 100% 塞进原位、不弹「放不下的译文」。
        let boxWidth = max(8, box.width - inset)
        let boxFloor = tightFloor
        let availableBottom = min(box.minY, bottom)
        let externalObstacles = obstacles.filter { !$0.intersects(box) }
        func fitStrict(allowSplit: Bool) -> Placement? {
          var size = nominal
          let top = box.maxY
          let availH = max(box.height, top - availableBottom)
          while true {
            let p = size * blankLeading
            let laid = lines(
              of: text, width: boxWidth, fontSize: size, color: nil, code: segment.code)
            let ascent = max(
              CTFontGetAscent(font(size: size)), (segment.code?.above ?? 0) * size / max(1, nominal)
            )
            let below = descent(size, nominal, segment.code)
            let h = ascent + CGFloat(max(0, laid.count - 1)) * p + below
            if !laid.isEmpty, h <= availH + 1, allowSplit || !splitsWord(text, laid) {
              let blockTop = min(top, max(availableBottom + h, box.midY + h / 2))
              let usedW = min(boxWidth, extent(of: laid))
              let taken = area(usedW, top: blockTop, bottom: blockTop - h)
              let probe = taken.insetBy(dx: 0.5, dy: 0.5)
              if bounds.insetBy(dx: -0.5, dy: -0.5).contains(taken),
                !externalObstacles.contains(where: { $0.intersects(probe) })
              {
                let compactFrame = CGRect(
                  x: left, y: availableBottom, width: boxWidth, height: availH)
                return (
                  (size, p, blockTop - h), blockTop - ascent, compactFrame, taken, true
                )
              }
            }
            if size <= boxFloor { return nil }
            size = max(boxFloor, size * 0.9)
          }
        }
        return fitStrict(allowSplit: false) ?? fitStrict(allowSplit: true)
      }
      // 第二轮：行挨着行、最小缩到 10 pt。先用满右边、上下至少用到和邻段正中间，
      // 那里有图标、开关就只用原文那块
      func squeezedPlacement() -> Placement? {
        let floor = min(nominal, minimumPoints * pixelsPerPoint)
        let wide = (
          max(ceiling, roof.map { (box.maxY + $0) / 2 } ?? ceiling),
          min(ground, soil.map { (box.minY + $0) / 2 } ?? ground)
        )
        for width in [room, max(8, box.width - inset)] {
          for (top, bottom) in [wide, (box.maxY, box.minY)] {
            guard
              let tight = fitInBlank(
                text, width: width, nominal: nominal, floor: floor, top: top, bottom: bottom,
                center: box.midY, code: segment.code, tight: true),
              case let taken = area(
                tight.block.width, top: tight.block.maxY, bottom: tight.block.minY),
              usable(taken)
            else { continue }
            return (
              (tight.fontSize, tight.pitch, tight.block.minY), tight.baseline,
              CGRect(x: left, y: bottom, width: width, height: top - bottom), taken, false
            )
          }
        }
        return nil
      }
      let found =
        squeezes
        ? squeezedPlacement()
        : sameSize ?? readable ?? alignedPlacement(floor: floorSize)
          ?? widePlacement(floor: floorSize) ?? blankPlacement() ?? compactInPlace()
      guard let placement = found else {
        if squeezes { leftovers.append(index) } else { queue.append((index, true)) }
        continue
      }

      // 去字的范围（原文那块）：段框四边各扩一点。有代码块的段至少盖到量出来的代码块那么高、那么宽（第一行代码块的
      // 顶边、最后一行的底边、左右留白）：只靠段框往外扩一点不够，两段挨得近时扩出去的量按空隙的一半算，代码块的顶边会
      // 留下一条细线（2026-11-06）
      var top = box.maxY + pad(above)
      var floor = box.minY - pad(under)
      var minX = eraseMinX
      var maxX = padRight
      if let code = segment.code {
        // 原文代码块的位置按原文的基线、行距算（去的是原文的底框）
        let last = originalBaseline - CGFloat(max(0, segment.lineCount - 1)) * pitch
        top = max(top, originalBaseline + code.above + 1)
        floor = min(floor, last - code.below - 1)
        minX = min(minX, box.minX - code.padding - 2)
        maxX = max(maxX, box.maxX + code.padding + 2)
      }
      var erase = CGRect(x: minX, y: floor, width: maxX - minX, height: top - floor)
      // 照原文基线排的：译文伸出原文的那截（多出来的行、放宽的那截）和原文连成一块，一起去字——那里可能压着别的笔画
      // （比如分隔线），不去掉会和译文叠在一起。用周围空白排的：译文那块和原文不一定挨着，另外去字（cover），
      // 不并成一个外接框（外接框的角上可能压着别的东西）
      var cover: CGRect?
      let reach = placement.area.insetBy(dx: -margin / 2, dy: -margin / 2)
      if placement.aligned {
        erase = erase.union(reach)
      } else {
        cover = reach.intersection(bounds)
      }
      erase = erase.intersection(bounds)
      guard erase.width > 1, erase.height > 1 else { continue }
      spans.append(
        Span(
          text: text, marker: marker, source: box, erase: erase, cover: cover,
          area: placement.area, frame: placement.frame, baseline: placement.baseline,
          pitch: placement.fitted.pitch, fontSize: placement.fitted.fontSize,
          scale: placement.fitted.fontSize / max(1, nominal), lineHeight: segment.lineHeight,
          code: segment.code))
    }
    return (spans, leftovers.sorted())
  }

  /// 闭合容器内的排版：按钮/标签居中且不换行，正文保留左上起点；只在容器内部缩字和借空白。
  /// 字号以实际源字形高度估算，不把带下伸部的英文统一当成大写字母，避免标题和按钮被额外放大。
  private static func containerSpan(
    _ segment: Segment, text: String, others: [CGRect], pixelsPerPoint: CGFloat, squeezes: Bool,
    isBlank: (CGRect, CGRect, CGRect) -> Bool
  ) -> Span? {
    guard let container = segment.container else { return nil }
    let border = max(1, pixelsPerPoint)
    let safe = container.insetBy(dx: border, dy: border)
    let leftRoom = max(0, segment.box.minX - safe.minX)
    let rightRoom = max(0, safe.maxX - segment.box.maxX)
    let padding =
      segment.isControl
      ? max(border * 2, min(leftRoom, rightRoom) * 0.75)
      : max(border * 3, leftRoom)
    var frame: CGRect
    if segment.isControl {
      frame = safe.insetBy(dx: padding, dy: max(border, segment.lineHeight * 0.12))
    } else {
      let right =
        others.filter {
          $0.minX >= segment.box.maxX && overlaps($0, segment.box, vertically: true)
        }.map(\.minX).min() ?? safe.maxX
      let maxX = min(safe.maxX - padding, right - border * 2)
      let bottom =
        others.filter {
          $0.maxY <= segment.box.minY && $0.maxX > segment.box.minX && $0.minX < maxX
        }.map(\.maxY).max().map { $0 + max(2, segment.lineHeight * 0.15) } ?? safe.minY
      frame = CGRect(
        x: segment.box.minX, y: max(safe.minY, bottom), width: maxX - segment.box.minX,
        height: segment.box.maxY - max(safe.minY, bottom))
    }
    guard frame.width > 1, frame.height > 1 else { return nil }
    // 容器内按钮/弹窗同样优先使用原图实测墨迹高度（避免行框留白把按钮字号撑大），并按源文本字形高度还原字号
    let sample = segment.text
    guard
      let reference = attributed(
        sample, fontSize: 100, color: nil, code: nil, bold: segment.isHeading)
    else { return nil }
    let referenceLine = CTLineCreateWithAttributedString(reference)
    let referenceHeight = max(
      CTFontGetCapHeight(font(size: 100)),
      CTLineGetBoundsWithOptions(referenceLine, [.useGlyphPathBounds]).height)
    guard referenceHeight > 0 else { return nil }
    let measured = segment.inkHeight ?? (segment.lineHeight * 0.92)
    let nominal = measured * 100 / referenceHeight
    // 缩字的下限同正文（拍板 A1；第二轮缩到 10 pt、行挨着行），放不下交给译文卡片
    let floor =
      squeezes
      ? min(nominal, minimumPoints * pixelsPerPoint)
      : smallestFontSize(nominal: nominal, pixelsPerPoint: pixelsPerPoint)
    var size = nominal
    while true {
      let laid = lines(
        of: text, width: frame.width, fontSize: size, color: nil, code: nil,
        bold: segment.isHeading)
      if let first = laid.first, !splitsWord(text, laid), !segment.isControl || laid.count == 1 {
        let ink = CTLineGetBoundsWithOptions(first.line, [.useGlyphPathBounds])
        let pitch =
          squeezes
          ? glyphBounds(text, fontSize: size).height + size * tightGap
          : max(segment.pitch ?? estimatedPitch(segment) ?? size * 1.3, size * 1.2)
        let baseline = segment.isControl ? frame.midY - ink.midY : frame.maxY - ink.maxY
        let x = segment.isControl ? frame.midX - ink.midX : frame.minX
        var area = CGRect.null
        for (index, item) in laid.enumerated() {
          let glyphs = CTLineGetBoundsWithOptions(item.line, [.useGlyphPathBounds])
          area = area.union(glyphs.offsetBy(dx: x + item.x, dy: baseline - CGFloat(index) * pitch))
        }
        let own = segment.box.insetBy(dx: -border, dy: -border)
        if frame.insetBy(dx: -0.1, dy: -0.1).contains(area),
          !others.contains(where: { $0.intersects(area.insetBy(dx: 0.5, dy: 0.5)) }),
          own.contains(area) || isBlank(area, own, segment.box)
        {
          // drawText 按相同字体、同一宽度再次排版；控件只有一行，平移 x 仍不会改变折行。
          let drawFrame = CGRect(x: x, y: frame.minY, width: frame.width, height: frame.height)
          return Span(
            text: text, source: segment.box,
            erase: segment.box.insetBy(dx: -border, dy: -border).intersection(safe),
            cover: area.insetBy(dx: -border, dy: -border).intersection(safe), area: area,
            frame: drawFrame, baseline: baseline, pitch: pitch, fontSize: size,
            scale: size / nominal, lineHeight: segment.lineHeight, code: nil, clip: safe,
            bold: segment.isHeading)
        }
      }
      if size <= floor { return nil }
      size = max(floor, size * 0.95)
    }
  }

  /// 英文译成中日韩文时还原字号：用源文本在系统字体下的实际字形高度（含/不含降部），
  /// 结合实测像素墨迹高度（无像素时扣除 Vision 行框约 5% 余量）估算原文真实字号，并保证行间至少留两成空隙
  /// （PR #69；不再乘 0.92：13 pt 的界面正文会翻成 11.7 pt，比系统自己的中文界面小一号）。代码块沿用原量好的底框和基线。
  private static func readingFontSize(
    source: String, referenceSample: String, translation: String, lineHeight: CGFloat,
    inkHeight: CGFloat?, pitch: CGFloat?, code: Code?
  ) -> CGFloat? {
    func hasCJK(_ value: String) -> Bool {
      value.unicodeScalars.contains {
        (0x3400...0x9FFF).contains($0.value) || (0x3040...0x30FF).contains($0.value)
          || (0xAC00...0xD7AF).contains($0.value)
      }
    }
    guard code == nil, !hasCJK(source), hasCJK(translation),
      source.unicodeScalars.contains(where: {
        (65...90).contains($0.value) || (97...122).contains($0.value)
      })
    else { return nil }
    let measured = inkHeight ?? (lineHeight * 0.95)
    let referenceHeight: CGFloat =
      if let refStr = attributed(referenceSample, fontSize: 100, color: nil, code: nil) {
        max(
          CTFontGetCapHeight(font(size: 100)),
          CTLineGetBoundsWithOptions(
            CTLineCreateWithAttributedString(refStr), [.useGlyphPathBounds]
          )
          .height)
      } else {
        CTFontGetCapHeight(font(size: 100))
      }
    let estimatedSource = measured * 100 / max(1, referenceHeight)
    // 有实测墨迹高度时不再用偏胖的 lineHeight * 0.88 把字号强行抬高
    let minFloor = inkHeight != nil ? measured * 0.85 : lineHeight * 0.88
    let balanced = max(minFloor, estimatedSource)
    return pitch.map { min(balanced, $0 / 1.2) } ?? balanced
  }

  /// CoreText 会为中文选取后备字体。按实际字形的上沿对齐，而不是套西文字体的 ascent。
  private static func glyphTop(_ text: String, fontSize: CGFloat) -> CGFloat {
    glyphBounds(text, fontSize: fontSize).maxY
  }

  /// 这些字实际画出来最高、最低到哪（相对基线）；量不出来时按一个字号高算
  private static func glyphBounds(_ text: String, fontSize: CGFloat) -> CGRect {
    guard let string = attributed(text, fontSize: fontSize, color: nil, code: nil) else {
      return CGRect(x: 0, y: 0, width: 0, height: fontSize)
    }
    return CTLineGetBoundsWithOptions(
      CTLineCreateWithAttributedString(string), [.useGlyphPathBounds])
  }

  /// 实际字形的垂直中心（相对基线的偏移）：单行段居中对齐原文字中线用。
  private static func glyphMidY(_ text: String, fontSize: CGFloat) -> CGFloat {
    guard let string = attributed(text, fontSize: fontSize, color: nil, code: nil) else {
      return fontSize * 0.35
    }
    let line = CTLineCreateWithAttributedString(string)
    return CTLineGetBoundsWithOptions(line, [.useGlyphPathBounds]).midY
  }

  /// 字号最多缩到多小（拍板 A1）：基准的四分之三，但不小于 10 pt；基准本来就不到 10 pt 的不缩（和原文一样大）
  private static func smallestFontSize(nominal: CGFloat, pixelsPerPoint: CGFloat) -> CGFloat {
    let minimum = minimumPoints * pixelsPerPoint
    return nominal <= minimum ? nominal : max(minimum, nominal * shrinkFloor)
  }

  /// 多行的段按行框估的行距（第一行顶到最后一行底，减一个行高，均分）
  private static func estimatedPitch(_ segment: Segment) -> CGFloat? {
    guard segment.lineCount > 1 else { return nil }
    return (segment.box.height - segment.lineHeight) / CGFloat(segment.lineCount - 1)
  }

  /// 全图正文的行高：各段行高按行数加权的中位数（正文行多，标题、小字的段行少，拉不动它）。纯符号的段不算
  private static func bodyLineHeight(_ segments: [Segment]) -> CGFloat {
    let heights = segments.filter { hasTranslatableContent($0.text) }
      .flatMap { Array(repeating: $0.lineHeight, count: max(1, $0.lineCount)) }
      .sorted()
    return heights.isEmpty ? 0 : heights[heights.count / 2]
  }

  /// 全图正文实测的像素墨迹高度（取 75% 分位，代表含完整升部/降部的行，避免被无降部短词拉低）
  private static func bodyInkHeight(_ segments: [Segment], body: CGFloat) -> CGFloat? {
    let inks = segments.filter {
      hasTranslatableContent($0.text) && abs($0.lineHeight - body) <= body * bodyTolerance
    }
    .compactMap(\.inkHeight)
    .sorted()
    guard !inks.isEmpty else { return nil }
    return inks[(inks.count - 1) * 3 / 4]
  }

  /// 全图正文的行距：正文里多行的段各自的行距（量出来的优先）取中位数；没有多行的正文段时 nil
  private static func bodyPitch(_ segments: [Segment], body: CGFloat) -> CGFloat? {
    let pitches = segments.filter {
      $0.lineCount > 1 && hasTranslatableContent($0.text)
        && abs($0.lineHeight - body) <= body * bodyTolerance
    }
    .compactMap { $0.pitch ?? estimatedPitch($0) }
    .sorted()
    return pitches.isEmpty ? nil : pitches[pitches.count / 2]
  }

  /// 两个框在一个方向上有没有重叠（vertically: 看纵向，否则看横向）
  private static func overlaps(_ a: CGRect, _ b: CGRect, vertically: Bool) -> Bool {
    vertically ? a.minY < b.maxY && a.maxY > b.minY : a.minX < b.maxX && a.maxX > b.minX
  }

  /// 列表项拆成记号和正文：原文的记号会跟着被去掉，所以要另画一个——译文里有就用译文的，服务弄丢了就用原文的
  private static func listItem(_ text: String, source: String) -> (marker: String?, text: String) {
    if let marker = OCR.listMarker(text) {
      return (
        marker.trimmingCharacters(in: .whitespaces),
        String(text[marker.endIndex...]).trimmingCharacters(in: .whitespaces)
      )
    }
    return (OCR.listMarker(source).map { $0.trimmingCharacters(in: .whitespaces) }, text)
  }

  /// 照原文的基线排：从基准字号起，① 译文行数不多于原文、也没超出可用的高度，就用它；不然一档档缩，缩到 floor 为止；
  /// ② 到 floor 还多出行来，就用 floor 借下方的空白（行距不变，接着原文的行往下排）。
  /// 返回字号、行距和最后一行字的底边（去字的范围要盖到那里）；借完还放不下 nil；borrows 是 false 时不借，直接 nil。
  /// 折行把一个英文词拆成两截（窄栏里一个词都放不下）也算这个字号放不下
  private static func fit(
    _ text: String, width: CGFloat, nominal: CGFloat, floor: CGFloat, pitch: CGFloat,
    lineCount: Int, baseline: CGFloat, bottom: CGFloat, code: Code?, borrows: Bool = true
  ) -> (fontSize: CGFloat, pitch: CGFloat, textBottom: CGFloat)? {
    func textBottom(_ size: CGFloat) -> (lines: Int, bottom: CGFloat, splits: Bool) {
      let laid = lines(of: text, width: width, fontSize: size, color: nil, code: code)
      let bottom = baseline - CGFloat(max(0, laid.count - 1)) * pitch - descent(size, nominal, code)
      return (laid.count, bottom, splitsWord(text, laid))
    }
    var size = nominal
    while true {
      let measured = textBottom(size)
      if measured.lines <= max(1, lineCount), measured.bottom >= bottom, !measured.splits {
        return (size, pitch, measured.bottom)
      }
      if size <= floor { break }
      size = max(floor, size * 0.92)
    }
    guard borrows else { return nil }
    let borrowed = textBottom(size)
    return borrowed.bottom >= bottom && !borrowed.splits ? (size, pitch, borrowed.bottom) : nil
  }

  /// 用周围的空白排（拍板 A2）：宽度给满，从基准字号起一档档缩到 floor，整块译文高度放得进 top…bottom 就用；
  /// 整块以原文的竖直中线为准居中，挤到边上就贴着边。行距按字号的 blankLeading 倍。
  /// tight：上下按字实际画出来的高度算、行挨着行（第二轮用），同样高的地方字能大一两成。
  /// 返回字号、行距、第一行基线和字实际占的那一块（x 从 0 起，宽是最长那行）；到 floor 也放不下 nil
  private static func fitInBlank(
    _ text: String, width: CGFloat, nominal: CGFloat, floor: CGFloat, top: CGFloat,
    bottom: CGFloat, center: CGFloat, code: Code?, tight: Bool = false
  ) -> (fontSize: CGFloat, pitch: CGFloat, baseline: CGFloat, block: CGRect)? {
    guard width > 0, top > bottom else { return nil }
    var size = nominal
    while true {
      let laid = lines(of: text, width: width, fontSize: size, color: nil, code: code)
      // 字的上沿：字体的上伸部，重画的代码块底框更高时按底框
      let ink = tight ? glyphBounds(text, fontSize: size) : nil
      let ascent = max(
        ink?.maxY ?? CTFontGetAscent(font(size: size)), (code?.above ?? 0) * size / nominal)
      let below =
        ink.map { max(-$0.minY, (code?.below ?? 0) * size / nominal) }
        ?? descent(size, nominal, code)
      let pitch = tight ? ascent + below + size * tightGap : size * blankLeading
      let height = ascent + CGFloat(max(0, laid.count - 1)) * pitch + below
      if !laid.isEmpty, height <= top - bottom, !splitsWord(text, laid) {
        let blockTop = min(top, max(bottom + height, center + height / 2))
        let used = extent(of: laid)
        return (
          size, pitch, blockTop - ascent,
          CGRect(x: 0, y: blockTop - height, width: min(width, used), height: height)
        )
      }
      if size <= floor { return nil }
      size = max(floor, size * 0.92)
    }
  }

  /// 折行有没有把一个词拆成两截：一行的最后一个字和下一行的第一个字都是拉丁、希腊、西里尔字母或数字。
  /// 有词断行时 CoreText 只在一个词比整行还宽时才按字母断（「Eleme / nt.」），这种排法读不了；
  /// 中日韩的字按字断行是正常的，不算
  static func splitsWord(_ text: String, _ laid: [(line: CTLine, x: CGFloat)]) -> Bool {
    let string = text as NSString
    func isWordCharacter(_ unit: unichar) -> Bool {
      guard let scalar = Unicode.Scalar(unit), scalar.value < 0x2E80 else { return false }
      return CharacterSet.alphanumerics.contains(scalar)
    }
    return laid.dropLast().contains { item in
      let range = CTLineGetStringRange(item.line)
      let end = range.location + range.length
      return end > 0 && end < string.length && isWordCharacter(string.character(at: end - 1))
        && isWordCharacter(string.character(at: end))
    }
  }

  /// 最后一行字在基线下伸出多少：汉字在基线下一成多，拉丁字母的下伸部两成多；重画的代码块底框还要再往下一点
  /// （代码块是在基准字号下量的，跟着字号缩）
  private static func descent(_ size: CGFloat, _ nominal: CGFloat, _ code: Code?) -> CGFloat {
    max(size * 0.25, (code?.below ?? 0) * size / max(1, nominal))
  }

  /// 折好行之后最长那行有多宽（译文占的那一块的右边界）
  private static func extent(
    _ text: String, width: CGFloat, fontSize: CGFloat, code: Code?
  ) -> CGFloat {
    extent(of: lines(of: text, width: width, fontSize: fontSize, color: nil, code: code))
  }

  private static func extent(of laid: [(line: CTLine, x: CGFloat)]) -> CGFloat {
    laid.map { $0.x + CGFloat(CTLineGetTypographicBounds($0.line, nil, nil, nil)) }.max() ?? 0
  }

  /// 一段字的宽度（列表记号让出多宽）
  private static func textWidth(_ text: String, fontSize: CGFloat) -> CGFloat {
    guard let string = attributed(text, fontSize: fontSize, color: nil, code: nil) else { return 0 }
    return CGFloat(
      CTLineGetTypographicBounds(CTLineCreateWithAttributedString(string), nil, nil, nil))
  }

  /// 按宽度折好的一行行，带每行在框里的横向偏移（量和画共用，折法一致）
  private static func lines(
    of text: String, width: CGFloat, fontSize: CGFloat, color: CGColor?, code: Code?,
    codeColor: CGColor? = nil, bold: Bool = false
  ) -> [(line: CTLine, x: CGFloat)] {
    guard
      let string = attributed(
        text, fontSize: fontSize, color: color, code: code, codeColor: codeColor, bold: bold)
    else { return [] }
    let framesetter = CTFramesetterCreateWithAttributedString(string)
    let path = CGPath(
      rect: CGRect(x: 0, y: 0, width: width, height: 1_000_000), transform: nil)
    let frame = CTFramesetterCreateFrame(framesetter, CFRange(), path, nil)
    guard let lines = CTFrameGetLines(frame) as? [CTLine] else { return [] }
    var origins = [CGPoint](repeating: .zero, count: lines.count)
    CTFrameGetLineOrigins(frame, CFRange(), &origins)
    return zip(lines, origins).map { ($0, $1.x) }
  }

  /// 量和画共用的一份带格式文字：正文用系统字体；代码词用等宽字体（和颜色）
  private static func attributed(
    _ text: String, fontSize: CGFloat, color: CGColor?, code: Code?, codeColor: CGColor? = nil,
    bold: Bool = false
  ) -> CFAttributedString? {
    guard let string = CFAttributedStringCreateMutable(nil, 0) else { return nil }
    CFAttributedStringReplaceString(string, CFRange(location: 0, length: 0), text as CFString)
    let base = font(size: fontSize)
    let face =
      bold
      ? CTFontCreateCopyWithSymbolicTraits(base, 0, nil, .traitBold, .traitBold) ?? base : base
    var attributes: [CFString: Any] = [kCTFontAttributeName: face]
    if let color { attributes[kCTForegroundColorAttributeName] = color }
    let whole = CFRange(location: 0, length: CFAttributedStringGetLength(string))
    CFAttributedStringSetAttributes(string, whole, attributes as CFDictionary, true)
    if let code {
      let mono = monospacedFont(size: fontSize * codeScale)
      // 代码串前一个字后面、代码串最后一个字后面各加一个留白的宽度：底框的留白不压到旁边的字
      // （中文译文里代码词前后没有空格，`：pull_requests` 的冒号、`high、medium` 两个底框会挤在一起）
      let room = code.padding as CFNumber
      for range in codeSpans(in: text, phrases: code.phrases).ranges {
        let cfRange = CFRange(location: range.location, length: range.length)
        CFAttributedStringSetAttribute(string, cfRange, kCTFontAttributeName, mono)
        if range.location > 0 {
          CFAttributedStringSetAttribute(
            string, CFRange(location: range.location - 1, length: 1), kCTKernAttributeName, room)
        }
        CFAttributedStringSetAttribute(
          string, CFRange(location: range.upperBound - 1, length: 1), kCTKernAttributeName, room)
        if let codeColor {
          CFAttributedStringSetAttribute(
            string, cfRange, kCTForegroundColorAttributeName, codeColor)
        }
      }
    }
    return string
  }

  /// 译文里的代码串：一个代码块里的词按原文顺序、中间隔着不超过三个空格或标点（`.` `-` `/` `:` `,`），
  /// 前后不连着字母、数字、下划线（`max` 不认进 `maximum`、`max_size`）。不分大小写——服务常把句首的 `total_…`
  /// 改成 `Total_…`——找到后换回原文的写法（只改大小写、空格换成不断行空格，长度不变，位置不动）。
  /// 互相重叠的只留先出现、更长的那个。
  /// 返回换好写法的译文和代码串的位置（UTF-16）
  static func codeSpans(in text: String, phrases: [[String]]) -> (text: String, ranges: [NSRange]) {
    let string = text as NSString
    var found: [(range: NSRange, replacement: String)] = []
    for words in phrases where !words.isEmpty {
      let pattern =
        "(?<![A-Za-z0-9_])"
        + words.map { "(" + NSRegularExpression.escapedPattern(for: $0) + ")" }
        .joined(separator: "([\\s.,:/\\-]{0,3})") + "(?![A-Za-z0-9_])"
      guard let regex = try? NSRegularExpression(pattern: pattern, options: [.caseInsensitive])
      else { continue }
      for match in regex.matches(in: text, range: NSRange(location: 0, length: string.length)) {
        var replacement = ""
        for (index, word) in words.enumerated() {
          replacement += word
          if index < words.count - 1 {
            // 词之间的空白换成不断行空格：一个代码块别在行尾被折成两截
            replacement += string.substring(with: match.range(at: 2 * index + 2))
              .replacingOccurrences(of: " ", with: "\u{00A0}")
          }
        }
        found.append((match.range, replacement))
      }
    }
    var kept: [(range: NSRange, replacement: String)] = []
    for item in found.sorted(by: {
      $0.range.location == $1.range.location
        ? $0.range.length > $1.range.length : $0.range.location < $1.range.location
    }) where kept.last.map({ $0.range.upperBound <= item.range.location }) ?? true {
      kept.append(item)
    }
    let result = NSMutableString(string: string)
    for item in kept where (item.replacement as NSString).length == item.range.length {
      result.replaceCharacters(in: item.range, with: item.replacement)
    }
    return (result as String, kept.map(\.range))
  }

  // MARK: 出图

  /// 合成：先从原图量出每段的基线、行距和行内代码块，再排版；然后把原文的字从图上去掉（只换字的像素，
  /// 有代码块的段连底框一起换掉），按原文的字色把译文画上去，代码词在新位置重画底框。
  /// 到字号下限也放不下的段不动，交回 leftovers；一段都没画时 image 是 nil。
  /// covered（打码盖住的地方）一个像素都不动：撤掉打码还是原来的字
  @concurrent static func render(
    _ image: CGImage, segments: [Segment], translations: [String], pixelsPerPoint: CGFloat = 1,
    covered: [CGRect] = []
  ) async -> Outcome {
    guard let context = canvas(like: image), let space = context.colorSpace,
      let data = context.data
    else { return Outcome() }
    context.draw(image, in: CGRect(x: 0, y: 0, width: image.width, height: image.height))
    // 直接在画布的像素上改（画布自己的色彩空间，不来回换算）；判断用原图那份，改过的段不影响后面的段
    let pixels = Pixels(
      data: data.assumingMemoryBound(to: UInt8.self), width: context.width,
      height: context.height, bytesPerRow: context.bytesPerRow)
    let original = pixels.snapshot()
    var measured = segments.map { $0.isAnalyzed ? $0 : measure($0, in: original) }
    if measured.contains(where: { !$0.isAnalyzed }) {
      var detector = ScreenshotRegions(width: image.width, height: image.height)
      for index in measured.indices where !measured[index].isAnalyzed {
        let segment = measured[index]
        measured[index].container = detector.container(
          around: segment.box, lineHeight: segment.lineHeight,
          background: original.background(of: segment.box, erasing: segment.box),
          color: original.color)
      }
    }
    markHeadings(&measured)
    let size = CGSize(width: image.width, height: image.height)
    let (spans, skipped) = layout(
      segments: measured, translations: translations, imageSize: size,
      pixelsPerPoint: pixelsPerPoint, covered: covered
    ) { area, own, box in
      original.isBlank(
        area, except: own, background: original.background(of: box, erasing: own),
        tile: max(4, Int(8 * pixelsPerPoint)))
    }
    let leftovers = skipped.map {
      Leftover(
        source: segments[$0].text,
        translation: translations[$0].trimmingCharacters(in: .whitespacesAndNewlines))
    }
    let blocks = measured.indices.filter {
      !translations[$0].allSatisfy(\.isWhitespace)
    }.map { index in
      let box = measured[index].box
      return Block(
        area: spans.first { $0.source == box }.map { box.union($0.area) } ?? box,
        source: segments[index].text,
        translation: translations[index].trimmingCharacters(in: .whitespacesAndNewlines))
    }
    guard !spans.isEmpty else { return Outcome(leftovers: leftovers, blocks: blocks) }
    // 图上留原文的段（放不下的、纯符号的）一个像素都不动：别的段去字的范围扩出去的边、放宽的那截可能压到它们
    // （2026-11-08 独立复查：以前每段都会重画，擦掉一点看不出来；现在它们留着原文，擦掉一条就看得见）
    let kept =
      measured.map(\.box).filter { box in !spans.contains { $0.source == box } }
      .map { $0.insetBy(dx: -1, dy: -1) } + covered
    var colors: [RGB] = []
    for span in spans {
      let background = original.background(of: span.source, erasing: span.erase)
      let outside = original.ring(around: span.erase)
      let ink = pixels.inpaint(
        span.erase, from: original, lineHeight: span.lineHeight, background: background,
        outside: outside, sampling: span.source, protecting: kept, clearFills: span.code != nil)
      if let cover = span.cover {
        _ = pixels.inpaint(
          cover, from: original, lineHeight: span.lineHeight, background: background,
          outside: outside, sampling: .null, protecting: kept, clearFills: false)
      }
      colors.append(textColor(ink: ink, background: background))
    }
    context.setShouldAntialias(true)
    func cgColor(_ color: RGB) -> CGColor? {
      CGColor(colorSpace: space, components: [color.red, color.green, color.blue, 1])
    }
    for (span, color) in zip(spans, colors) {
      guard let body = cgColor(color) else { continue }
      drawText(span, color: body, code: span.code?.text.flatMap(cgColor) ?? body, in: context) {
        cgColor($0)
      }
    }
    // 出不了图算合成失败（不报成「放不下」）
    guard let composed = context.makeImage() else { return Outcome() }
    return Outcome(image: composed, leftovers: leftovers, blocks: blocks)
  }

  /// 从原图量一段：每行的基线（第一行的、行距）、真实墨迹高度与单行中线，哪些词在行内代码块里、代码块长什么样
  private static func measure(_ segment: Segment, in original: Snapshot) -> Segment {
    guard hasTranslatableContent(segment.text) else { return segment }
    var result = segment
    let rows = original.textRows(in: segment.box, lineHeight: segment.lineHeight)
    let baselines = rows.map(\.baseline)
    result.baseline = baselines.first
    if baselines.count > 1 {
      let steps = zip(baselines, baselines.dropFirst()).map { $0 - $1 }.sorted()
      result.pitch = steps[steps.count / 2]
    }
    let background = original.ring(around: segment.box) ?? .light
    if segment.lineCount == 1,
      let metrics = original.inkMetrics(in: segment.box, background: background)
    {
      result.inkHeight = metrics.height
      result.inkMidY = metrics.midY
    } else if segment.lineCount > 1, rows.count == segment.lineCount {
      // 多行段也按像素量：macOS 27.3 的 Vision 给同一段 16 pt 正文的行框高 14–21 pt（2026-12-16），
      // 退回「行框的 95%」时译文会大一两成、段与段字号不一。取最高的一行：没有降部的行（`customers.`）矮一截，
      // 和整段原文的字形高度（readingFontSize 的参照）对得上的是上伸、降部都有的那行。每行都量到才用
      // （行距紧、上下行的字连在一起时行数对不上，退回行框）
      result.inkHeight = rows.map(\.height).max()
    }
    result.code = original.code(
      words: segment.words, in: segment.box, baselines: baselines, lineHeight: segment.lineHeight,
      background: background)
    return result
  }

  /// 识字用的那一张：打码盖住的地方涂成周围的底色，Vision 根本看不到底下的字。不拿打过码的图去认——弱的模糊、
  /// 马赛克底下的字还认得出来（flameshot #121、#3289）；也不涂黑，黑块会被当成和黑字连在一起的笔画
  @concurrent static func masked(_ image: CGImage, covered: [CGRect]) async -> CGImage? {
    guard !covered.isEmpty else { return image }
    guard let context = canvas(like: image), let space = context.colorSpace,
      let data = context.data
    else { return nil }
    context.draw(image, in: CGRect(x: 0, y: 0, width: image.width, height: image.height))
    let original = Pixels(
      data: data.assumingMemoryBound(to: UInt8.self), width: context.width,
      height: context.height, bytesPerRow: context.bytesPerRow
    ).snapshot()
    context.setShouldAntialias(false)
    context.setBlendMode(.copy)
    for rect in covered.map(\.integral) {
      let color = original.ring(around: rect) ?? .light
      guard
        let fill = CGColor(
          colorSpace: space, components: [color.red, color.green, color.blue, 1])
      else { return nil }
      context.setFillColor(fill)
      context.fill(rect)
    }
    return context.makeImage()
  }

  /// 把译文图贴回整屏冻结帧的选区位置（截图页里就地翻译）。pixels 是图里的像素矩形（原点左上），冻结帧尺寸不变
  @concurrent static func paste(_ patch: CGImage, into frame: CGImage, at pixels: CGRect) async
    -> CGImage?
  {
    guard let context = canvas(like: frame) else { return nil }
    context.draw(frame, in: CGRect(x: 0, y: 0, width: frame.width, height: frame.height))
    // CGContext 原点在左下，pixels 的原点在左上：翻一下 y
    context.draw(
      patch,
      in: CGRect(
        x: pixels.minX, y: CGFloat(frame.height) - pixels.maxY, width: pixels.width,
        height: pixels.height))
    return context.makeImage()
  }

  /// 和原图同尺寸、同色彩空间的画布：冻结帧是屏幕的色彩空间（多半是 Display P3），换成 sRGB 画一遍
  /// 选区里饱和的颜色会被压掉；原图的色彩空间建不了位图时才退回 sRGB
  private static func canvas(like image: CGImage) -> CGContext? {
    guard image.width > 0, image.height > 0 else { return nil }
    let make = { (space: CGColorSpace) in
      CGContext(
        data: nil, width: image.width, height: image.height, bitsPerComponent: 8, bytesPerRow: 0,
        space: space, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)
    }
    return image.colorSpace.flatMap(make)
      ?? CGColorSpace(name: CGColorSpace.sRGB).flatMap(make)
  }

  /// 字色：原文的字色（灰字还是灰字、白标题还是白的）；取不到、或者和底色太接近（看不清）时按底色深浅用近黑 / 近白
  private static func textColor(ink: RGB?, background: RGB) -> RGB {
    if let ink, abs(ink.luminance - background.luminance) >= 0.3 { return ink }
    return background.luminance > 0.55
      ? RGB(red: 0.08, green: 0.08, blue: 0.09) : RGB(red: 0.97, green: 0.97, blue: 0.97)
  }

  /// 一行行画在原文的行上：第一行的基线和原文第一行齐平，往下每行隔一个原文的行距。
  /// 先把这一段所有代码词的底框画完再画字：底框比行高，后画的底框会压住上一行字的下伸部
  private static func drawText(
    _ span: Span, color: CGColor, code codeColor: CGColor, in context: CGContext,
    _ cgColor: (RGB) -> CGColor?
  ) {
    context.saveGState()
    context.textMatrix = .identity
    if let clip = span.clip { context.clip(to: clip) }
    let lines = lines(
      of: span.text, width: span.frame.width, fontSize: span.fontSize, color: color,
      code: span.code, codeColor: codeColor, bold: span.bold)
    if let code = span.code, let fill = cgColor(code.fill) {
      let ranges = codeSpans(in: span.text, phrases: code.phrases).ranges
      for (index, item) in lines.enumerated() {
        let baseline = span.baseline - CGFloat(index) * span.pitch
        let lineRange = CTLineGetStringRange(item.line)
        for range in ranges {
          let start = max(range.location, lineRange.location)
          let end = min(range.upperBound, lineRange.location + lineRange.length)
          guard end > start else { continue }
          let x0 = span.frame.minX + item.x + CTLineGetOffsetForStringIndex(item.line, start, nil)
          // 代码串最后一个字后面加过一个留白的宽度（见 attributed），量到的右边要扣回来
          let x1 =
            span.frame.minX + item.x + CTLineGetOffsetForStringIndex(item.line, end, nil)
            - (end == range.upperBound ? code.padding : 0)
          let padding = code.padding
          let rect = CGRect(
            x: x0 - padding, y: baseline - code.below * span.scale,
            width: x1 - x0 + 2 * padding, height: (code.above + code.below) * span.scale)
          let radius = min(rect.height / 2, rect.height * 0.24)
          context.addPath(
            CGPath(roundedRect: rect, cornerWidth: radius, cornerHeight: radius, transform: nil))
          context.setFillColor(fill)
          context.fillPath()
          if let border = code.border.flatMap(cgColor), code.borderWidth > 0 {
            let inset = rect.insetBy(dx: code.borderWidth / 2, dy: code.borderWidth / 2)
            context.addPath(
              CGPath(
                roundedRect: inset, cornerWidth: max(0, radius - code.borderWidth / 2),
                cornerHeight: max(0, radius - code.borderWidth / 2), transform: nil))
            context.setStrokeColor(border)
            context.setLineWidth(code.borderWidth)
            context.strokePath()
          }
        }
      }
    }
    if let marker = span.marker,
      let string = attributed(marker, fontSize: span.fontSize, color: color, code: nil)
    {
      context.textPosition = CGPoint(x: span.source.minX, y: span.baseline)
      CTLineDraw(CTLineCreateWithAttributedString(string), context)
    }
    for (index, item) in lines.enumerated() {
      context.textPosition = CGPoint(
        x: span.frame.minX + item.x, y: span.baseline - CGFloat(index) * span.pitch)
      CTLineDraw(item.line, context)
    }
    context.restoreGState()
  }

  /// 系统 UI 字体（中文系统上是苹方、西文是 SF）：译文可能是任何语言，不挑字体，系统字体覆盖最广
  private static func font(size: CGFloat) -> CTFont {
    CTFontCreateUIFontForLanguage(.system, size, nil)
      ?? CTFontCreateWithName("Helvetica" as CFString, size, nil)
  }

  /// 代码词的等宽字体（SF Mono / Menlo）
  private static func monospacedFont(size: CGFloat) -> CTFont {
    CTFontCreateUIFontForLanguage(.userFixedPitch, size, nil)
      ?? CTFontCreateWithName("Menlo" as CFString, size, nil)
  }

  /// 字色：够浓的字像素里出现最多的颜色。抗锯齿的边缘是字色和底色的混合，散在各处、凑不成多数；
  /// 门槛只取最浓那个的一半：最浓的常常是混进来的行内代码块里的白字，门槛按它定高了，正文的灰字会被筛掉
  private static func dominant(_ samples: [(distance: CGFloat, color: RGB)]) -> RGB? {
    guard let strongest = samples.map(\.distance).max() else { return nil }
    var counts: [Int: (count: Int, red: CGFloat, green: CGFloat, blue: CGFloat)] = [:]
    for sample in samples where sample.distance >= max(inkThreshold, strongest * 0.5) {
      let c = sample.color
      let key = Int(c.red * 15) << 8 | Int(c.green * 15) << 4 | Int(c.blue * 15)
      let old = counts[key] ?? (0, 0, 0, 0)
      counts[key] = (old.count + 1, old.red + c.red, old.green + c.green, old.blue + c.blue)
    }
    guard let best = counts.values.max(by: { $0.count < $1.count }) else { return nil }
    let n = CGFloat(best.count)
    return RGB(red: best.red / n, green: best.green / n, blue: best.blue / n)
  }

  // MARK: 像素

  /// 画布的像素（RGBA 各 8 位、预乘、画布自己的色彩空间）。行 0 是图像的顶部，坐标按左下原点换算
  private struct Pixels {
    let data: UnsafeMutablePointer<UInt8>
    let width: Int
    let height: Int
    let bytesPerRow: Int

    /// 改之前的一份拷贝：判断哪些是字、取底色都看它
    func snapshot() -> Snapshot {
      Snapshot(
        bytes: Array(UnsafeBufferPointer(start: data, count: bytesPerRow * height)),
        width: width, height: height, bytesPerRow: bytesPerRow)
    }

    /// 把范围里原文的字去掉，返回原文的字色（取不到 nil）。做法：
    /// ① 每一小块（边长约一个行高）出现最多的颜色当这一块的底色（行内代码块里的块是代码块的底，外面的是页面底）；
    /// ② 和所在小块的底色差过 inkThreshold 的像素算字（clearFills 时和页面底色有一点不一样的也算：代码块的底框
    ///    要连字一起去掉，在新位置重画），再往外扩一两像素盖住抗锯齿的毛边；
    /// ③ 字的像素用同一行左右、同一列上下最近的非字像素插值补上——底色、渐变、边框都接得上，不会整块抹平。
    /// 字色取页面底上（不在代码块里）、原文那块里（sampling）的字：浓的那些像素里出现最多的颜色。
    /// protecting 里的（图上留原文的段）一个像素都不动
    func inpaint(
      _ rect: CGRect, from original: Snapshot, lineHeight: CGFloat, background: RGB,
      outside: RGB? = nil, sampling source: CGRect, protecting kept: [CGRect],
      clearFills: Bool
    ) -> RGB? {
      let x0 = max(0, Int(rect.minX.rounded(.down)))
      let x1 = min(width, Int(rect.maxX.rounded(.up)))
      let y0 = max(0, Int(rect.minY.rounded(.down)))
      let y1 = min(height, Int(rect.maxY.rounded(.up)))
      let w = x1 - x0
      let h = y1 - y0
      guard w > 0, h > 0 else { return nil }
      let modes = original.tileModes(x0: x0, x1: x1, y0: y0, y1: y1, lineHeight: lineHeight)
      // 对于深底暗灰小字（如左侧栏次要说明 `Views` / `No saved views`），字与底的色差可能低于默认的 0.16；
      // 先看原文框内最浓的像素色差，若偏低则自适应下调本段去字门槛，避免擦不干净留重影
      var maxSourceDist: CGFloat = 0
      if !source.isNull {
        let sx0 = max(x0, Int(source.minX.rounded(.down)))
        let sx1 = min(x1, Int(source.maxX.rounded(.up)))
        let sy0 = max(y0, Int(source.minY.rounded(.down)))
        let sy1 = min(y1, Int(source.maxY.rounded(.up)))
        for y in stride(from: sy0, to: sy1, by: 2) {
          for x in stride(from: sx0, to: sx1, by: 2) {
            let d = original.color(x: x, y: y).distance(to: modes.at(x, y))
            if d > maxSourceDist { maxSourceDist = d }
          }
        }
      }
      let effectiveInkThreshold: CGFloat =
        maxSourceDist > 0.08 && maxSourceDist < 0.30
        ? max(0.075, min(inkThreshold, maxSourceDist * 0.45)) : inkThreshold
      // ② 哪些是字；顺手收页面底上的字色
      var ink = [Bool](repeating: false, count: w * h)
      var samples: [(distance: CGFloat, color: RGB)] = []
      for y in y0..<y1 {
        for x in x0..<x1 {
          let color = original.color(x: x, y: y)
          let local = modes.at(x, y)
          let distance = color.distance(to: local)
          if distance > effectiveInkThreshold {
            ink[(y - y0) * w + (x - x0)] = true
            // 字色只在原文那块里取：去字的范围可能伸到旁边的图标、色点上，取到它们的颜色译文就成了紫的、粉的
            if local.distance(to: background) < 0.06, source.contains(CGPoint(x: x, y: y)) {
              samples.append((distance, color))
            }
          } else if clearFills, color.distance(to: background) > fillThreshold {
            ink[(y - y0) * w + (x - x0)] = true
          }
        }
      }
      let radius = max(1, Int((lineHeight * 0.04).rounded()))
      var mask = Self.dilate(ink, width: w, height: h, radius: radius)
      // 字在一块色块里（底色和段外面的不一样：选中的按钮）时，原文框外面和段外底色一样的像素不是字：去字的范围扩出了
      // 色块，色块边上那几小块出现最多的是色块的颜色，外面的灰底就被当成字补成了粉的（1x 截图里「单色」周围晕开一圈）
      if let outside, outside.distance(to: background) > 0.12 {
        for y in y0..<y1 {
          for x in x0..<x1 where !source.contains(CGPoint(x: x, y: y)) {
            if original.color(x: x, y: y).distance(to: outside) < inkThreshold {
              mask[(y - y0) * w + (x - x0)] = false
            }
          }
        }
      }
      // 留原文的段一个像素都不动（扩毛边扩进去的也撤掉）
      for rect in kept {
        let kx0 = max(x0, Int(rect.minX.rounded(.down)))
        let kx1 = min(x1, Int(rect.maxX.rounded(.up)))
        let ky0 = max(y0, Int(rect.minY.rounded(.down)))
        let ky1 = min(y1, Int(rect.maxY.rounded(.up)))
        guard kx1 > kx0, ky1 > ky0 else { continue }
        for y in ky0..<ky1 {
          for x in kx0..<kx1 { mask[(y - y0) * w + (x - x0)] = false }
        }
      }
      // ③ 插值补上：横着、竖着各补一遍，取平均
      var fills = [RGB?](repeating: nil, count: w * h)
      for y in 0..<h {
        var x = 0
        while x < w {
          guard mask[y * w + x] else {
            x += 1
            continue
          }
          var end = x
          while end < w, mask[y * w + end] { end += 1 }
          let left = x > 0 ? original.color(x: x0 + x - 1, y: y0 + y) : nil
          let right = end < w ? original.color(x: x0 + end, y: y0 + y) : nil
          for i in x..<end {
            fills[y * w + i] = Self.blend(
              left, right, at: CGFloat(i - x + 1) / CGFloat(end - x + 1))
          }
          x = end
        }
      }
      for x in 0..<w {
        var y = 0
        while y < h {
          guard mask[y * w + x] else {
            y += 1
            continue
          }
          var end = y
          while end < h, mask[end * w + x] { end += 1 }
          let low = y > 0 ? original.color(x: x0 + x, y: y0 + y - 1) : nil
          let high = end < h ? original.color(x: x0 + x, y: y0 + end) : nil
          for i in y..<end {
            let vertical = Self.blend(low, high, at: CGFloat(i - y + 1) / CGFloat(end - y + 1))
            let horizontal = fills[i * w + x]
            let color =
              switch (horizontal, vertical) {
              case (let a?, let b?): Self.blend(a, b, at: 0.5) ?? a
              case (let a?, nil): a
              case (nil, let b?): b
              case (nil, nil): clearFills ? background : modes.at(x0 + x, y0 + i)
              }
            write(color, x: x0 + x, y: y0 + i)
          }
          y = end
        }
      }
      return ScreenshotOverlay.dominant(samples)
    }

    /// 两头的颜色按比例插值；只有一头就用那一头
    private static func blend(_ a: RGB?, _ b: RGB?, at t: CGFloat) -> RGB? {
      switch (a, b) {
      case (let a?, let b?):
        RGB(
          red: a.red + (b.red - a.red) * t, green: a.green + (b.green - a.green) * t,
          blue: a.blue + (b.blue - a.blue) * t)
      case (let a?, nil): a
      case (nil, let b?): b
      case (nil, nil): nil
      }
    }

    /// 掩码往外扩 radius 像素（先横后竖，方形）
    private static func dilate(_ mask: [Bool], width: Int, height: Int, radius: Int) -> [Bool] {
      var rows = [Bool](repeating: false, count: mask.count)
      for y in 0..<height {
        for x in 0..<width where mask[y * width + x] {
          for i in max(0, x - radius)...min(width - 1, x + radius) { rows[y * width + i] = true }
        }
      }
      var result = [Bool](repeating: false, count: mask.count)
      for y in 0..<height {
        for x in 0..<width where rows[y * width + x] {
          for j in max(0, y - radius)...min(height - 1, y + radius) { result[j * width + x] = true }
        }
      }
      return result
    }

    private func write(_ color: RGB, x: Int, y: Int) {
      let offset = (height - 1 - y) * bytesPerRow + x * 4
      // 截图不透明：按不透明写（预乘下 alpha = 255 时就是原值）
      data[offset] = UInt8((color.red * 255).rounded())
      data[offset + 1] = UInt8((color.green * 255).rounded())
      data[offset + 2] = UInt8((color.blue * 255).rounded())
      data[offset + 3] = 255
    }
  }

  /// 每一小块（边长约一个行高）出现最多的颜色：这一块的底色
  private struct TileModes {
    let x0: Int
    let y0: Int
    let tile: Int
    let columns: Int
    let modes: [RGB]

    func at(_ x: Int, _ y: Int) -> RGB { modes[((y - y0) / tile) * columns + (x - x0) / tile] }
  }

  /// 原图像素的拷贝：只读
  private struct Snapshot {
    let bytes: [UInt8]
    let width: Int
    let height: Int
    let bytesPerRow: Int

    /// y 按左下原点（和框一致）：数据里第 0 行是图像顶部。预乘的除回去；全透明按白算（截图很少有透明）
    func raw(x: Int, y: Int) -> (Int, Int, Int) {
      let offset = (height - 1 - y) * bytesPerRow + x * 4
      let alpha = Int(bytes[offset + 3])
      guard alpha > 4 else { return (255, 255, 255) }
      guard alpha < 255 else {
        return (Int(bytes[offset]), Int(bytes[offset + 1]), Int(bytes[offset + 2]))
      }
      return (
        min(255, Int(bytes[offset]) * 255 / alpha), min(255, Int(bytes[offset + 1]) * 255 / alpha),
        min(255, Int(bytes[offset + 2]) * 255 / alpha)
      )
    }

    func color(x: Int, y: Int) -> RGB {
      let (r, g, b) = raw(x: x, y: y)
      return RGB(red: CGFloat(r) / 255, green: CGFloat(g) / 255, blue: CGFloat(b) / 255)
    }

    /// 字框内非背景像素中最常见的字色；只用于容器内分段，抗锯齿像素按 5 位颜色聚类。
    func foreground(in box: CGRect, background: RGB) -> RGB? {
      let x0 = max(0, Int(box.minX.rounded(.down)))
      let x1 = min(width, Int(box.maxX.rounded(.up)))
      let y0 = max(0, Int(box.minY.rounded(.down)))
      let y1 = min(height, Int(box.maxY.rounded(.up)))
      guard x1 > x0, y1 > y0 else { return nil }
      var counts: [Int: (count: Int, color: RGB)] = [:]
      for y in stride(from: y0, to: y1, by: 2) {
        for x in stride(from: x0, to: x1, by: 2) {
          let pixel = color(x: x, y: y)
          guard pixel.distance(to: background) > inkThreshold else { continue }
          let (r, g, b) = raw(x: x, y: y)
          let key = (r >> 3) << 10 | (g >> 3) << 5 | (b >> 3)
          counts[key] = ((counts[key]?.count ?? 0) + 1, pixel)
        }
      }
      return counts.values.max(by: { $0.count < $1.count })?.color
    }

    /// 测量单行字框内实际墨迹像素的垂直范围（高度和垂直中心），不含 Vision 行框的上下余量。
    func inkMetrics(in box: CGRect, background: RGB) -> (height: CGFloat, midY: CGFloat)? {
      let x0 = max(0, Int(box.minX.rounded(.down)))
      let x1 = min(width, Int(box.maxX.rounded(.up)))
      let y0 = max(0, Int(box.minY.rounded(.down)))
      let y1 = min(height, Int(box.maxY.rounded(.up)))
      guard x1 > x0, y1 > y0 else { return nil }
      var minY = y1
      var maxY = y0 - 1
      let stepX = max(1, (x1 - x0) / 80)
      for y in y0..<y1 {
        var rowInk = 0
        for x in stride(from: x0, to: x1, by: stepX) {
          if color(x: x, y: y).distance(to: background) > inkThreshold {
            rowInk += 1
          }
        }
        if rowInk > 0 {
          if y < minY { minY = y }
          if y > maxY { maxY = y }
        }
      }
      guard maxY >= minY else { return nil }
      let h = CGFloat(maxY - minY + 1)
      guard h >= box.height * 0.35 else { return nil }
      return (h, CGFloat(minY + maxY) / 2 + 0.5)
    }

    /// 检查字框左侧是否存在紧邻的独立图标像素团（如侧边栏菜单项左侧的图标），用于识别图标列表行。
    /// 若该区域上下方同样连续存在竖直边框像素（如弹窗/卡片左边框线），则不是图标。
    func hasLeadingIcon(leftOf box: CGRect, lineHeight: CGFloat, background: RGB) -> Bool {
      let x0 = max(0, Int((box.minX - lineHeight * 2.2).rounded(.down)))
      let x1 = min(width, Int((box.minX - max(2, lineHeight * 0.15)).rounded(.up)))
      let y0 = max(0, Int((box.minY - lineHeight * 0.15).rounded(.down)))
      let y1 = min(height, Int((box.maxY + lineHeight * 0.15).rounded(.up)))
      guard x1 - x0 >= 4, y1 - y0 >= 4 else { return false }
      var total = 0
      var inked = 0
      var hasIsolatedIcon = false
      let probeAbove = min(height - 1, y1 + max(3, Int(lineHeight * 0.25)))
      let probeBelow = max(0, y0 - max(3, Int(lineHeight * 0.25)))
      for x in stride(from: x0, to: x1, by: 2) {
        var colInked = 0
        for y in stride(from: y0, to: y1, by: 2) {
          total += 1
          if color(x: x, y: y).distance(to: background) > 0.10 {
            inked += 1
            colInked += 1
          }
        }
        // 真正的图标（包括 `>` 折叠箭头）上下外部应是底色；弹窗/卡片的竖直边框会上下贯穿延伸出去
        if colInked > 0 {
          let aboveNonBg = color(x: x, y: probeAbove).distance(to: background) > 0.06
          let belowNonBg = color(x: x, y: probeBelow).distance(to: background) > 0.06
          if !(aboveNonBg && belowNonBg) { hasIsolatedIcon = true }
        }
      }
      return hasIsolatedIcon && inked >= 4 && total > 0 && inked * 1000 >= total * 12
        && inked * 100 <= total * 80
    }

    /// 剥离行首图标后，从左往右跳过第一个非背景像素团（图标 `>` / `•` 等）和其后的纯底色空隙，
    /// 返回正文首字母的真实像素左边缘（留 1px 余量）；找不到清晰分隔时返回 nil。
    func skipLeadingGlyph(in box: CGRect, startingAfter startX: CGFloat, background: RGB)
      -> CGFloat?
    {
      let x0 = max(0, Int(startX.rounded(.down)))
      let x1 = min(width, Int(box.maxX.rounded(.up)))
      let y0 = max(0, Int(box.minY.rounded(.down)))
      let y1 = min(height, Int(box.maxY.rounded(.up)))
      guard x1 - x0 >= 8, y1 > y0 else { return nil }
      let maxSearch = min(x1, x0 + Int((box.height * 2.5).rounded()))
      func colHasNonBg(_ x: Int) -> Bool {
        for y in stride(from: y0, to: y1, by: 2) {
          if color(x: x, y: y).distance(to: background) > 0.10 { return true }
        }
        return false
      }
      var x = x0
      // 1) 跳过起始空白
      while x < maxSearch, !colHasNonBg(x) { x += 1 }
      guard x < maxSearch else { return nil }
      // 2) 跳过第一个图标像素团
      while x < maxSearch, colHasNonBg(x) { x += 1 }
      let gapStart = x
      // 3) 跳过图标与正文之间的纯底色空白列
      while x < maxSearch, !colHasNonBg(x) { x += 1 }
      guard x < maxSearch, x - gapStart >= max(2, Int(box.height * 0.12)) else { return nil }
      return CGFloat(max(gapStart + 1, x - 1))
    }

    /// 若框左边缘无意包进了左侧独立图标/按钮（如绿色 PR 图标、灰色 `⌄` 折叠按钮、`>` 箭头粘在白色标题左边），
    /// 按水平空白间隙将左侧像素切成独立像素团：若首个像素团宽度像图标、与后续正文团隔着明显纯底色间隙、
    /// 且该团几乎不含正文主色 `ink`（避免误切 `I am` 等同色首字母，也避免把正文边缘 1px 抗锯齿灰边误认成图标），
    /// 则精准切到正文首字母的左边缘。
    func trimLeadingForeignColor(in box: CGRect, background: RGB, ink: RGB) -> CGFloat? {
      let x0 = max(0, Int(box.minX.rounded(.down)))
      let x1 = min(width, Int(box.maxX.rounded(.up)))
      let y0 = max(0, Int(box.minY.rounded(.down)))
      let y1 = min(height, Int(box.maxY.rounded(.up)))
      guard x1 - x0 >= 12, y1 > y0 else { return nil }
      let maxSearch = min(x1, x0 + Int((box.height * 2.6).rounded()))
      let clusterBridge = max(2, Int((box.height * 0.08).rounded()))
      let minGap = max(4, Int((box.height * 0.16).rounded()))
      let maxIconWidth = Int((box.height * 1.8).rounded())

      struct Cluster {
        var start: Int
        var end: Int
        var nonBgPixels: Int
        var inkPixels: Int
      }
      var clusters: [Cluster] = []
      var current: Cluster?
      var emptyRun = 0

      for x in x0..<maxSearch {
        var nonBg = 0
        var sameInk = 0
        for y in stride(from: y0, to: y1, by: 2) {
          let c = color(x: x, y: y)
          guard c.distance(to: background) > 0.08 else { continue }
          nonBg += 1
          if c.distance(to: ink) <= 0.28 {
            sameInk += 1
          }
        }
        if nonBg > 0 {
          emptyRun = 0
          if var cur = current {
            cur.end = x
            cur.nonBgPixels += nonBg
            cur.inkPixels += sameInk
            current = cur
          } else {
            current = Cluster(start: x, end: x, nonBgPixels: nonBg, inkPixels: sameInk)
          }
        } else if let cur = current {
          emptyRun += 1
          if emptyRun > clusterBridge {
            clusters.append(cur)
            current = nil
            if clusters.count >= 2 { break }
          }
        }
      }
      if let cur = current { clusters.append(cur) }
      guard clusters.count >= 2 else { return nil }

      let first = clusters[0]
      let second = clusters[1]
      let gap = second.start - first.end - 1
      guard gap >= minGap,
        first.end - first.start + 1 <= maxIconWidth,
        first.nonBgPixels > 0,
        first.inkPixels * 100 < first.nonBgPixels * 25,
        second.inkPixels > 0
      else { return nil }
      return CGFloat(max(first.end + 2, second.start - 1))
    }

    /// 从右往左跳过行尾独立的数字胶囊像素团（例如 `Needs your review (0)`），
    /// 若其左侧存在宽度 >= minGap 的纯底色空隙，则返回正文最后一个字母的真实右边界；否则 nil。
    /// 交回正文的右边界和末尾那一团的列范围
    func trimTrailingCluster(in box: CGRect, background: RGB, minGap: CGFloat) -> (
      CGFloat, ClosedRange<Int>
    )? {
      let x0 = max(0, Int(box.minX.rounded(.down)))
      let x1 = min(width, Int(box.maxX.rounded(.up)))
      let y0 = max(0, Int(box.minY.rounded(.down)))
      let y1 = min(height, Int(box.maxY.rounded(.up)))
      guard x1 - x0 >= 12, y1 > y0 else { return nil }
      let minSearch = max(x0, x1 - Int((box.height * 3.5).rounded()))
      func colHasNonBg(_ x: Int) -> Bool {
        for y in stride(from: y0, to: y1, by: 2) {
          if color(x: x, y: y).distance(to: background) > 0.05 { return true }
        }
        return false
      }
      var x = x1 - 1
      // 1) 跳过右端空白
      while x > minSearch, !colHasNonBg(x) { x -= 1 }
      guard x > minSearch else { return nil }
      let badgeRight = x
      // 2) 跳过末尾胶囊像素团（允许胶囊内部有 1~2px 细空隙）
      var emptyRun = 0
      let badgeBreak = max(3, Int(minGap.rounded()))
      var badgeLeft = x
      while x > minSearch {
        if colHasNonBg(x) {
          emptyRun = 0
          badgeLeft = x
        } else {
          emptyRun += 1
          if emptyRun >= badgeBreak { break }
        }
        x -= 1
      }
      guard emptyRun >= badgeBreak else { return nil }
      // 3) 继续往左找到正文最后一个真实笔画列
      while x > x0, !colHasNonBg(x) { x -= 1 }
      guard x > x0, CGFloat(badgeLeft - x) >= minGap else { return nil }
      return (CGFloat(min(badgeLeft - 2, x + 2)), badgeLeft...badgeRight)
    }

    /// 这几列是不是一个填了色的胶囊 / 圆点（行尾的计数角标）：不比高窄多少，非底色那几行的上四分之一、正中、下四分之一
    /// 三条横线都几乎填满。光秃秃的数字过不去——「1」太窄，「10」「15」「3」中间那几条横线上有空（字怀、字间）；
    /// 只看非底色的像素占多少分不开：1 倍小字的抗锯齿边会把整个字框都染上
    func isCapsule(columns: ClosedRange<Int>, in box: CGRect, background: RGB) -> Bool {
      let x0 = max(0, columns.lowerBound)
      let x1 = min(width - 1, columns.upperBound)
      let y0 = max(0, Int(box.minY.rounded(.down)))
      let y1 = min(height, Int(box.maxY.rounded(.up)))
      guard x1 >= x0, y1 > y0 else { return false }
      func filled(_ x: Int, _ y: Int) -> Bool { color(x: x, y: y).distance(to: background) > 0.05 }
      let rows = (y0..<y1).filter { y in (x0...x1).contains { filled($0, y) } }
      guard let top = rows.first, let bottom = rows.last, bottom > top else { return false }
      guard CGFloat(x1 - x0 + 1) >= 0.8 * CGFloat(bottom - top + 1) else { return false }
      return [0.25, 0.5, 0.75].allSatisfy { fraction in
        let y = top + Int((CGFloat(bottom - top) * fraction).rounded())
        let hits = (x0...x1).filter { filled($0, y) }.count
        return CGFloat(hits) >= 0.85 * CGFloat(x1 - x0 + 1)
      }
    }

    /// 若右边界恰好切在同色文字笔画上（如 `Awaiting approval` 漏出 `roval`），顺着同色文字向右补齐到纯底色空隙。
    func extendRightThroughText(
      from rightX: CGFloat, yRange: ClosedRange<CGFloat>, maxStep: CGFloat,
      background: RGB, ink: RGB
    ) -> CGFloat {
      let start = min(width - 1, max(0, Int(rightX.rounded())))
      let limit = min(width - 1, start + Int(maxStep.rounded()))
      let y0 = max(0, Int(yRange.lowerBound.rounded(.down)))
      let y1 = min(height, Int(yRange.upperBound.rounded(.up)))
      guard limit > start, y1 > y0 else { return rightX }
      func colHasSameInk(_ x: Int) -> Bool {
        for y in stride(from: y0, to: y1, by: 2) {
          let c = color(x: x, y: y)
          if c.distance(to: background) > 0.12, c.distance(to: ink) < 0.28 { return true }
        }
        return false
      }
      // 只有边缘确实压在同色笔画上才延伸，避免无故往右扩撞到右侧图标
      guard colHasSameInk(start) || (start + 1 <= limit && colHasSameInk(start + 1)) else {
        return rightX
      }
      let wordBreak = max(4, Int(((yRange.upperBound - yRange.lowerBound) * 0.22).rounded()))
      var x = start
      var lastInk = start
      var emptyRun = 0
      while x <= limit {
        if colHasSameInk(x) {
          lastInk = x
          emptyRun = 0
        } else {
          emptyRun += 1
          if emptyRun >= wordBreak { break }
        }
        x += 1
      }
      return CGFloat(min(width, lastInk + 2))
    }

    /// 若左边界恰好切在同色文字笔画上（如首字母 `N`/`R` 被切半），顺着同色文字向左补齐到纯底色空隙。
    func extendLeftThroughText(
      from leftX: CGFloat, yRange: ClosedRange<CGFloat>, maxStep: CGFloat,
      background: RGB, ink: RGB
    ) -> CGFloat {
      let start = min(width - 1, max(0, Int(leftX.rounded())))
      let limit = max(0, start - Int(maxStep.rounded()))
      let y0 = max(0, Int(yRange.lowerBound.rounded(.down)))
      let y1 = min(height, Int(yRange.upperBound.rounded(.up)))
      guard start > limit, y1 > y0 else { return leftX }
      func colHasSameInk(_ x: Int) -> Bool {
        for y in stride(from: y0, to: y1, by: 2) {
          let c = color(x: x, y: y)
          if c.distance(to: background) > 0.12, c.distance(to: ink) < 0.28 { return true }
        }
        return false
      }
      guard colHasSameInk(start) || (start > limit && colHasSameInk(start - 1)) else {
        return leftX
      }
      var x = start
      var firstInk = start
      var emptyRun = 0
      while x >= limit {
        if colHasSameInk(x) {
          firstInk = x
          emptyRun = 0
        } else {
          emptyRun += 1
          if emptyRun >= 3 { break }
        }
        x -= 1
      }
      return CGFloat(max(0, firstInk - 2))
    }

    /// 检查上下两行之间的间隙里是否存在贯穿宽度的水平分隔线（如列表项分割线）。
    func hasHorizontalSeparator(between upper: CGRect, and lower: CGRect, background: RGB) -> Bool {
      let gapTop = Int(upper.minY.rounded(.down))
      let gapBottom = Int(lower.maxY.rounded(.up))
      guard gapTop - gapBottom >= 2 else { return false }
      let x0 = max(0, Int(min(upper.minX, lower.minX).rounded(.down)))
      let x1 = min(width, Int(max(upper.maxX, lower.maxX).rounded(.up)))
      guard x1 - x0 >= 20 else { return false }
      let stepX = max(1, (x1 - x0) / 40)
      for y in gapBottom..<gapTop {
        var total = 0
        var nonBg = 0
        for x in stride(from: x0, to: x1, by: stepX) {
          total += 1
          if color(x: x, y: y).distance(to: background) > 0.035 { nonBg += 1 }
        }
        if total > 0, nonBg * 100 >= total * 70 { return true }
      }
      return false
    }

    func contains(_ x: Int, _ y: Int) -> Bool { x >= 0 && x < width && y >= 0 && y < height }

    /// 一块像素里出现最多的颜色（按 5 位量化分桶，桶里取平均）
    func mode(x0: Int, x1: Int, y0: Int, y1: Int) -> RGB? {
      var counts: [Int: (count: Int, red: Int, green: Int, blue: Int)] = [:]
      for y in max(0, y0)..<min(height, y1) {
        for x in max(0, x0)..<min(width, x1) {
          let (r, g, b) = raw(x: x, y: y)
          let key = (r >> 3) << 10 | (g >> 3) << 5 | (b >> 3)
          let old = counts[key] ?? (0, 0, 0, 0)
          counts[key] = (old.count + 1, old.red + r, old.green + g, old.blue + b)
        }
      }
      guard let best = counts.values.max(by: { $0.count < $1.count }) else { return nil }
      let n = CGFloat(best.count) * 255
      return RGB(
        red: CGFloat(best.red) / n, green: CGFloat(best.green) / n, blue: CGFloat(best.blue) / n)
    }

    func tileModes(x0: Int, x1: Int, y0: Int, y1: Int, lineHeight: CGFloat) -> TileModes {
      let tile = max(6, Int(lineHeight.rounded()))
      let columns = (x1 - x0 + tile - 1) / tile
      let rows = (y1 - y0 + tile - 1) / tile
      var modes: [RGB] = []
      modes.reserveCapacity(columns * rows)
      for ty in 0..<rows {
        for tx in 0..<columns {
          modes.append(
            mode(
              x0: x0 + tx * tile, x1: min(x1, x0 + (tx + 1) * tile), y0: y0 + ty * tile,
              y1: min(y1, y0 + (ty + 1) * tile)) ?? .light)
        }
      }
      return TileModes(x0: x0, y0: y0, tile: tile, columns: columns, modes: modes)
    }

    /// 段里每一行字的基线和墨迹高度（像素、原点左下，从上往下）：每一排像素数一数有多少字的像素，按空白的排切成一行行，
    /// 每行里字最密的那一截（x 高度那一带）的下沿就是基线，这一行有字的排数就是墨迹高度。Vision 的行框量不准：带行内代码块的行，框会被代码块撑高
    func textRows(in box: CGRect, lineHeight: CGFloat) -> [(baseline: CGFloat, height: CGFloat)] {
      let x0 = max(0, Int(box.minX.rounded(.down)))
      let x1 = min(width, Int(box.maxX.rounded(.up)))
      let y0 = max(0, Int(box.minY.rounded(.down)))
      let y1 = min(height, Int(box.maxY.rounded(.up)))
      guard x1 > x0, y1 > y0 else { return [] }
      let modes = tileModes(x0: x0, x1: x1, y0: y0, y1: y1, lineHeight: lineHeight)
      var counts = [Int](repeating: 0, count: y1 - y0)
      for y in y0..<y1 {
        for x in x0..<x1 where color(x: x, y: y).distance(to: modes.at(x, y)) > inkThreshold {
          counts[y - y0] += 1
        }
      }
      guard let peak = counts.max(), peak > 0 else { return [] }
      // 从上往下扫：字的像素不到峰值 1% 的排算空白，把一行行隔开
      var rows: [ClosedRange<Int>] = []
      var top: Int?
      for y in stride(from: y1 - 1, through: y0 - 1, by: -1) {
        let busy = y >= y0 && counts[y - y0] * 100 > peak
        if busy, top == nil { top = y }
        if !busy, let start = top {
          rows.append((y + 1)...start)
          top = nil
        }
      }
      return rows.compactMap { row -> (CGFloat, CGFloat)? in
        // 太矮的一条（一排下划线、一串点）不算一行
        guard CGFloat(row.count) >= lineHeight * 0.25 else { return nil }
        let densest = row.map { counts[$0 - y0] }.max() ?? 0
        // 最密那一带的下沿：从下往上第一排过了峰值一半的
        guard let bottom = row.first(where: { counts[$0 - y0] * 2 >= densest }) else { return nil }
        return (CGFloat(bottom), CGFloat(row.count))
      }
    }

    /// 段里哪些词在行内代码块里、代码块长什么样（取第一个量到的）：词框中间那一半出现最多的颜色和页面底不一样，
    /// 而且从词中间往两边走、穿过字和这块底色能在段框附近走到页面底（被页面底围住的一块，不是整片面板）的，就是代码块。
    /// 一个代码块常常不止一个词（`View Copilot Metrics`）：落在已经量过的代码块里的词归进那一块，整串一起认。
    /// Vision 给的词框常常比代码块宽一点（`total_comments_addressed` 的框是 95…552、代码块是 103…547），
    /// 所以不从词框边上往外找，留白也按代码块边到第一笔字量
    func code(
      words: [OCR.Word], in segment: CGRect, baselines: [CGFloat], lineHeight: CGFloat,
      background: RGB
    ) -> Code? {
      var chips: [(left: Int, right: Int, bottom: Int, top: Int, words: [String])] = []
      var style: Code?
      let reach = Int(lineHeight.rounded())
      let leftLimit = Int(segment.minX.rounded()) - reach
      let rightLimit = Int(segment.maxX.rounded()) + reach
      func isFill(_ x: Int, _ y: Int) -> Bool {
        contains(x, y) && color(x: x, y: y).distance(to: background) > fillThreshold
      }
      for word in words {
        let bx0 = Int(word.box.minX.rounded())
        let bx1 = Int(word.box.maxX.rounded())
        let by0 = Int(word.box.minY.rounded())
        let by1 = Int(word.box.maxY.rounded())
        let middle = (by0 + by1) / 2
        let center = (bx0 + bx1) / 2
        if let index = chips.firstIndex(where: {
          center >= $0.left && center < $0.right && middle >= $0.bottom && middle <= $0.top
        }) {
          chips[index].words.append(word.text)
          continue
        }
        let quarter = (bx1 - bx0) / 4
        guard bx1 - bx0 >= 4, by1 - by0 >= 2,
          let fill = mode(x0: bx0 + quarter, x1: bx1 - quarter, y0: by0, y1: by1),
          fill.distance(to: background) > fillThreshold, fill.distance(to: background) < 0.5
        else { continue }
        var left = center
        while left > leftLimit, isFill(left - 1, middle) { left -= 1 }
        var right = center
        while right < rightLimit, isFill(right, middle) { right += 1 }
        // 走到了段框外一个行高还没碰到页面底：是一整片面板，不是代码块
        guard left > leftLimit, right < rightLimit, right - left >= (bx1 - bx0) / 2 else {
          continue
        }
        // 字在代码块里从哪一列到哪一列（列里有和代码块底色差得多的像素）
        func hasInk(_ x: Int) -> Bool {
          (max(0, by0)..<min(height, by1)).contains {
            color(x: x, y: $0).distance(to: fill) > inkThreshold
          }
        }
        var firstInk = left
        while firstInk < right, !hasInk(firstInk) { firstInk += 1 }
        var lastInk = right - 1
        while lastInk > firstInk, !hasInk(lastInk) { lastInk -= 1 }
        // 在字左边（或右边）的留白里竖着量上下沿：那一列没有字
        let probe = firstInk - left >= 2 ? (left + firstInk) / 2 : (lastInk + 1 + right) / 2
        // 先走代码块的底色，再走描边（最多 4 像素）就停：上下两行的代码块常常挨着、共用一条描边
        // （GitHub 列表里一行行都以代码块开头时），不停的话会一路穿进别的行的代码块
        func edge(_ step: Int) -> Int {
          var y = middle
          while abs(y + step - middle) <= reach * 2, isFill(probe, y + step),
            color(x: probe, y: y + step).distance(to: fill) <= 0.02
          {
            y += step
          }
          var rim = 0
          while rim < 4, isFill(probe, y + step),
            color(x: probe, y: y + step).distance(to: fill) > 0.02
          {
            y += step
            rim += 1
          }
          return y
        }
        let top = edge(1)
        let bottom = edge(-1)
        chips.append((left, right, bottom, top, [word.text]))
        guard style == nil else { continue }
        let baseline =
          baselines.first { $0 > CGFloat(bottom) && $0 <= CGFloat(top + 1) }
          ?? word.box.maxY - word.box.height * baselineDrop
        // 描边：最上面一排和底色不一样就是描边，往下数几排一样的就是多宽
        let rim = color(x: probe, y: top)
        var border: RGB?
        var borderWidth: CGFloat = 0
        if rim.distance(to: fill) > 0.02 {
          border = rim
          var y = top
          while y > bottom, color(x: probe, y: y).distance(to: rim) <= 0.03, borderWidth < 4 {
            borderWidth += 1
            y -= 1
          }
        }
        // 代码块里的字色
        var samples: [(distance: CGFloat, color: RGB)] = []
        for y in max(0, by0)..<min(height, by1) {
          for x in firstInk...max(firstInk, lastInk) {
            let c = color(x: x, y: y)
            let distance = c.distance(to: fill)
            if distance > inkThreshold { samples.append((distance, c)) }
          }
        }
        style = Code(
          phrases: [], fill: fill, border: border, borderWidth: borderWidth,
          text: ScreenshotOverlay.dominant(samples),
          padding: CGFloat(max(0, firstInk - left) + max(0, right - 1 - lastInk)) / 2,
          above: CGFloat(top + 1) - baseline, below: baseline - CGFloat(bottom))
      }
      guard !chips.isEmpty, var style else { return nil }
      style.phrases = chips.map(\.words)
      return style
    }

    /// 原图里这块（除去 except）是不是空的：和底色差过 0.12 的像素不到 3%，且不跨过连续的竖直边框线
    /// （弹窗/卡片/按钮的 1px 细边框占面积不到 3%，单看占比会漏，必须拦住防止译文穿出容器边界）。
    /// 另按 tile × tile 的小格看，有一格三成以上不是底色也不算空：大块里的一个小图标占整块不到 3%，
    /// 译文会盖上去（2026-12-30 单测抓到）；一条 1 pt 的细线在 8 pt 的格子里不到三成，照旧放过。
    /// ponytail: 格子不错开，正好跨在四格当中的 8 pt 小圆点还是会漏；真遇到再按半格错开多看一遍
    func isBlank(_ area: CGRect, except: CGRect, background: RGB, tile: Int) -> Bool {
      let x0 = max(0, Int(area.minX.rounded(.down)))
      let x1 = min(width, Int(area.maxX.rounded(.up)))
      let y0 = max(0, Int(area.minY.rounded(.down)))
      let y1 = min(height, Int(area.maxY.rounded(.up)))
      guard x1 > x0, y1 > y0 else { return true }
      var total = 0
      var inked = 0
      let columns = (x1 - x0 - 1) / tile + 1
      var tiles = [(total: Int, inked: Int)](
        repeating: (0, 0), count: columns * ((y1 - y0 - 1) / tile + 1))
      let colSamples = max(1, (y1 - y0 + 1) / 2)
      // 竖线每一列都查（1 px 的边框落在奇数列也拦得住）；占比照旧隔一个像素取一个
      for x in x0..<x1 {
        let counts = (x - x0) % 2 == 0
        var colBorder = 0
        var colChecked = 0
        for y in stride(from: y0, to: y1, by: 2) where !except.contains(CGPoint(x: x, y: y)) {
          colChecked += 1
          let d = color(x: x, y: y).distance(to: background)
          if counts {
            let index = (y - y0) / tile * columns + (x - x0) / tile
            total += 1
            tiles[index].total += 1
            if d > 0.12 {
              inked += 1
              tiles[index].inked += 1
            }
          }
          if d > 0.055 { colBorder += 1 }
        }
        // 某一列（在 except 之外）有超过 75% 的高度都不是底色 -> 撞到了弹窗/卡片/按钮的竖直边框
        if colChecked >= max(4, colSamples / 2), colBorder * 100 >= colChecked * 75 {
          return false
        }
      }
      // 大半落在原文那块（except）里的格子剩不下几个像素，不看
      let enough = tile * tile / 8
      return inked * 100 <= total * 3
        && !tiles.contains { $0.total >= enough && $0.inked * 100 > $0.total * 30 }
    }

    /// 一段原文的底色：原文框贴身那一圈八成以上是同一种颜色时就是它——字整个包在一块色块里（按钮、标签）：
    /// 去字的范围往外扩、扩出了色块，那一圈是色块外面的灰白，拿它当底色的话色块外面也算「空」、译文的第二行排到
    /// 色块外面去，色块里的白字也取不到、字色取成色块的颜色（2026-11-08 复查：设置页选中的「单色」按钮）。
    /// 框外那一圈出了色块（1x 截图里色块只比字框大一两个像素：设置页的「单色」，框底边离按钮底边 1 像素，粉色只占
    /// 68%）时再看框里面贴边那一圈（往里缩 1 像素，98% 是粉的）。两圈都不够八成（段落一部分压在代码块、面板上）
    /// 还按去字范围外面那一圈
    func background(of box: CGRect, erasing erase: CGRect) -> RGB {
      ring(around: box, minimumShare: 0.8) ?? ring(around: box, inside: true, minimumShare: 0.8)
        ?? ring(around: erase) ?? .light
    }

    /// 框外一圈的采样，出现最多的那种颜色：原文的底色。不用亮度中位数——列表第一行常常整行都是行内代码块，
    /// 框外那一圈有一大半落在代码块的灰底上，中位数会取成代码块的颜色（2026-11-06 对照微信时撞上的）。
    /// minimumShare：这种颜色占不到这么多就当没取到；inside：改采框里面贴边的那一圈（往里缩 1 像素）
    func ring(around box: CGRect, inside: Bool = false, minimumShare: CGFloat = 0) -> RGB? {
      let outset = inside ? -1 : max(3, box.height * 0.12)
      let outer = box.insetBy(dx: -outset, dy: -outset)
      let x0 = Int(outer.minX.rounded(.down))
      let x1 = Int(outer.maxX.rounded(.up))
      let y0 = Int(outer.minY.rounded(.down))
      let y1 = Int(outer.maxY.rounded(.up))
      guard x1 > x0, y1 > y0 else { return nil }
      let stepX = max(1, (x1 - x0) / 40)
      let stepY = max(1, (y1 - y0) / 40)
      var counts: [Int: (count: Int, red: Int, green: Int, blue: Int)] = [:]
      func collect(_ x: Int, _ y: Int) {
        // 框里是原文，不能采（只采框里贴边那一圈时除外）；图外也没有
        guard inside || !box.contains(CGPoint(x: x, y: y)), contains(x, y) else { return }
        let (r, g, b) = raw(x: x, y: y)
        let key = (r >> 3) << 10 | (g >> 3) << 5 | (b >> 3)
        let old = counts[key] ?? (0, 0, 0, 0)
        counts[key] = (old.count + 1, old.red + r, old.green + g, old.blue + b)
      }
      for x in stride(from: x0, to: x1, by: stepX) {
        collect(x, y0)
        collect(x, y1 - 1)
      }
      for y in stride(from: y0, to: y1, by: stepY) {
        collect(x0, y)
        collect(x1 - 1, y)
      }
      guard let best = counts.values.max(by: { $0.count < $1.count }),
        CGFloat(best.count) >= minimumShare * CGFloat(counts.values.reduce(0) { $0 + $1.count })
      else { return nil }
      let n = CGFloat(best.count) * 255
      return RGB(
        red: CGFloat(best.red) / n, green: CGFloat(best.green) / n, blue: CGFloat(best.blue) / n)
    }
  }
}
