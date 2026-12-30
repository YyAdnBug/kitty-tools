// 截图翻译「原位覆盖」的单测：分段（行框并集成段）、字号拟合（正文统一一个字号）、行距照原文、去字范围、不压到下一段、
// 邻栏只认整个在右边的、列表记号另画、代码词的匹配；去字（只换字的像素）、取原文字色、行内代码块跟着词走
// 用合成的小图看像素。真实截图的效果交给手测（HANDTEST）

import CoreGraphics
import Foundation
import Synchronization
import Testing

@testable import KittyTools

struct ScreenshotOverlayTests {
  /// 归一化行框（原点左下，和 Vision 一致）：top 是这一行的顶边
  private func line(
    _ text: String, top: CGFloat, width: CGFloat = 0.8, x: CGFloat = 0.1, height: CGFloat = 0.05
  ) -> OCR.Line {
    OCR.Line(text: text, box: CGRect(x: x, y: top - height, width: width, height: height))
  }

  private func segment(
    _ text: String, box: CGRect, lineHeight: CGFloat, lineCount: Int = 1
  ) -> ScreenshotOverlay.Segment {
    ScreenshotOverlay.Segment(box: box, text: text, lineHeight: lineHeight, lineCount: lineCount)
  }

  @Test func segmentsMergeLinesIntoParagraphs() {
    let lines = [
      line("The quick brown fox", top: 0.9),
      line("jumps over the dog", top: 0.83),
      line("A second paragraph", top: 0.6),
    ]
    let segments = ScreenshotOverlay.segments(
      of: lines, imageSize: CGSize(width: 1000, height: 500))
    #expect(segments.count == 2)
    #expect(segments[0].text == "The quick brown fox jumps over the dog")
    // 行框并集换成像素、原点左下（和 Vision 同方向，不翻）
    #expect(abs(segments[0].box.minX - 100) < 0.01)
    #expect(abs(segments[0].box.minY - 390) < 0.01)
    #expect(abs(segments[0].box.width - 800) < 0.01)
    #expect(abs(segments[0].box.height - 60) < 0.01)
    #expect(abs(segments[0].lineHeight - 25) < 0.01)
    #expect(segments[1].text == "A second paragraph")
  }

  @Test func segmentsJoinChineseWithoutSpaces() {
    let lines = [line("敏捷的棕色狐狸", top: 0.9), line("跳过了懒狗", top: 0.83)]
    let segments = ScreenshotOverlay.segments(
      of: lines, imageSize: CGSize(width: 100, height: 100))
    #expect(segments.map(\.text) == ["敏捷的棕色狐狸跳过了懒狗"])
  }

  @Test func shortTranslationKeepsTheOriginalSize() {
    let segment = segment(
      "原文", box: CGRect(x: 100, y: 400, width: 300, height: 30), lineHeight: 30)
    let spans = ScreenshotOverlay.layout(
      segments: [segment], translations: ["短译文"], imageSize: CGSize(width: 800, height: 600)
    ).spans
    #expect(spans.count == 1)
    let span = spans[0]
    // 塞得下就按基准（行高的 fontPerLineHeight 倍）排，不缩
    #expect(abs(span.fontSize - 30 * ScreenshotOverlay.fontPerLineHeight) < 0.01)
    // 文字从原文顶边往下排，抹掉的范围比原文大一圈（盖得住毛边）
    #expect(abs(span.frame.maxY - segment.box.maxY) < 0.01)
    #expect(span.erase.minY < segment.box.minY && span.erase.maxY > segment.box.maxY)
    // 图片底部没有别的东西：可以一直长到图片底边
    #expect(span.frame.minY == 0)
  }

  @Test func longTranslationShrinksInsteadOfOverflowing() {
    let segment = segment(
      "原文", box: CGRect(x: 100, y: 400, width: 300, height: 30), lineHeight: 30)
    let long = String(repeating: "这是一段很长的译文，得折成好几行才放得下。", count: 4)
    let spans = ScreenshotOverlay.layout(
      segments: [segment], translations: [long], imageSize: CGSize(width: 800, height: 600)
    ).spans
    #expect(spans.count == 1)
    let nominal = 30 * ScreenshotOverlay.fontPerLineHeight
    #expect(spans[0].fontSize < nominal)
    // 最多缩到基准的四分之三，再多就借下方的空白（下面没东西，空白够用）：不会一路缩到最小字号
    #expect(spans[0].fontSize >= nominal * 0.75 - 0.01)
    #expect(spans[0].frame.minY < segment.box.minY)
  }

  /// 正文段统一一个字号：行高差不到两成（Vision 的行框高低不齐，带行内代码块的行更高）的都按全图正文的行高；
  /// 明显高的（标题）按自己的
  @Test func bodyParagraphsShareOneFontSize() {
    let segments = [
      segment("A heading", box: CGRect(x: 40, y: 900, width: 400, height: 60), lineHeight: 60),
      segment(
        "First paragraph", box: CGRect(x: 40, y: 700, width: 900, height: 130), lineHeight: 36,
        lineCount: 3),
      segment(
        "Second paragraph", box: CGRect(x: 40, y: 500, width: 900, height: 140), lineHeight: 41,
        lineCount: 3),
      segment("Third", box: CGRect(x: 40, y: 400, width: 900, height: 39), lineHeight: 39),
    ]
    let spans = ScreenshotOverlay.layout(
      segments: segments, translations: ["标题", "第一段", "第二段", "第三段"],
      imageSize: CGSize(width: 1000, height: 1000)
    ).spans
    #expect(spans.count == 4)
    let body = Set(spans.dropFirst().map(\.fontSize))
    #expect(body.count == 1)
    #expect(spans[0].fontSize > (body.first ?? 0) * 1.3)
  }

  /// 2026-11-06 的「二十几像素宽的小字柱」：同一栏里下一段的段框左边界缩进一点、顶边又和本段的底边叠着，
  /// 以前被当成右边的邻栏，宽度截成 24 像素、字号缩到 6.5。只有整个在本段右边的才算邻栏
  @Test func indentedParagraphBelowIsNotANeighbourColumn() {
    let upper = segment(
      "• total_comments_addressed: The number of evaluated comments …",
      box: CGRect(x: 69, y: 364, width: 1160, height: 421), lineHeight: 39, lineCount: 8)
    let lower = segment(
      "max ), comment type (e.g., bug, security …",
      box: CGRect(x: 101, y: 206, width: 1113, height: 193), lineHeight: 40, lineCount: 4)
    let long = String(repeating: "开发者处理过的已评估评论数，", count: 12)
    let spans = ScreenshotOverlay.layout(
      segments: [upper, lower], translations: [long, "评论类型"],
      imageSize: CGSize(width: 1231, height: 1034)
    ).spans
    #expect(spans.count == 2)
    // 宽度只被图片右边界收一点（以前是 24 像素）
    #expect(spans[0].frame.width > upper.box.width * 0.95)
    #expect(spans[0].fontSize == spans[1].fontSize)
  }

  /// 非中日韩文的译文沿用原文行距和基线；英文转中文按字面上沿对齐，另由 ScreenshotReadingTests 覆盖。
  @Test func translationFollowsTheOriginalLinePitch() {
    let paragraph = segment(
      "Three lines of text", box: CGRect(x: 40, y: 600, width: 900, height: 142), lineHeight: 40,
      lineCount: 3)
    let single = segment(
      "One line", box: CGRect(x: 40, y: 400, width: 900, height: 40), lineHeight: 40)
    let spans = ScreenshotOverlay.layout(
      segments: [paragraph, single], translations: ["Three lines", "One line"],
      imageSize: CGSize(width: 1000, height: 1000)
    ).spans
    #expect(spans.count == 2)
    #expect(abs(spans[0].pitch - 51) < 0.01)
    #expect(abs(spans[1].pitch - 51) < 0.01)
    // 没从像素里量基线时按行框估：落在第一行行框里
    #expect(spans[0].baseline < 742 && spans[0].baseline > 742 - 40)
    // 量过的基线、行距优先
    var measured = paragraph
    measured.baseline = 710
    measured.pitch = 49
    let fromPixels = ScreenshotOverlay.layout(
      segments: [measured], translations: ["Three lines"],
      imageSize: CGSize(width: 1000, height: 1000)
    ).spans
    #expect(fromPixels.first?.baseline == 710 && fromPixels.first?.pitch == 49)
  }

  /// 列表项：原文的记号会跟着被去掉，所以另画一个——译文里有就用译文的，服务丢了就用原文的；
  /// 正文从原文的正文列起（第二行起的左边界），不和记号挤在一起
  @Test func listItemKeepsItsMarker() {
    var item = segment(
      "• total_comments_evaluated: The number", box: CGRect(x: 69, y: 400, width: 900, height: 91),
      lineHeight: 40, lineCount: 2)
    item.inset = 32
    let size = CGSize(width: 1000, height: 600)
    let dropped = ScreenshotOverlay.layout(
      segments: [item], translations: ["评论数"], imageSize: size
    ).spans
    #expect(dropped.first?.marker == "•")
    #expect(dropped.first?.text == "评论数")
    #expect(dropped.first?.frame.minX == 101)
    let tight = ScreenshotOverlay.layout(
      segments: [item], translations: ["•评论数"], imageSize: size
    ).spans
    #expect(tight.first?.marker == "•")
    #expect(tight.first?.text == "评论数")
    // 分段时从第二行起的左边界量出正文列
    let segments = ScreenshotOverlay.segments(
      of: [
        line("• first item", top: 0.9, width: 0.8, x: 0.069),
        line("continues here", top: 0.84, width: 0.7, x: 0.101),
      ], imageSize: CGSize(width: 1000, height: 1000))
    #expect(segments.count == 1)
    #expect(abs(segments[0].inset - 32) < 0.01)
  }

  /// 代码串：前后不连着字母数字下划线才算（`max` 不认进 `maximum`、`max_size`）；重叠的留长的；
  /// 一个代码块里的几个词整串出现才算（单独的 `Copilot` 不算）；不分大小写、换回原文的写法
  @Test func codeSpansMatchWholePhrases() {
    let text = "maximum 和 max、max_size 以及 Total_count：total，授予 View Copilot Metrics 权限的 Copilot"
    let result = ScreenshotOverlay.codeSpans(
      in: text, phrases: [["max"], ["total_count"], ["total"], ["View", "Copilot", "Metrics"]])
    let found = result.ranges.map { (result.text as NSString).substring(with: $0) }
    // 一个代码块里的词之间换成不断行空格（别在行尾折成两截）
    #expect(found == ["max", "total_count", "total", "View\u{00A0}Copilot\u{00A0}Metrics"])
    // 句首被服务改成大写的代码词换回原文的写法，别的字不动
    #expect(result.text.contains("total_count：total") && !result.text.contains("Total_count"))
    #expect(result.text.hasSuffix("权限的 Copilot"))
    // 词之间隔着 `.` `-` 也认（Vision 把 `repos-1-day` 读成 `repos` `1-day`）
    let joined = ScreenshotOverlay.codeSpans(
      in: "每行 repos-1-day 报告", phrases: [["repos", "1-day"]])
    #expect(joined.ranges.map { (joined.text as NSString).substring(with: $0) } == ["repos-1-day"])
  }

  /// 没认出代码块的段（比如整段在一块有颜色的面板上）只去字：底色、底框都留着；
  /// 去字只换字的像素：深色页里行内代码块的底 (22,27,34)、描边都留着，代码块里的白字换成代码块的底色；
  /// 隔着空白的另一条线不动。译文用原文正文的字色（页面底上的灰字），不是一律白字
  @Test func inpaintingKeepsInlineCodeAndTakesTheTextColour() async throws {
    let width = 420
    let height = 200
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    let context = try #require(
      CGContext(
        data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0, space: space,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    func fill(_ rect: CGRect, _ rgb: (CGFloat, CGFloat, CGFloat)) {
      context.setFillColor(
        CGColor(srgbRed: rgb.0 / 255, green: rgb.1 / 255, blue: rgb.2 / 255, alpha: 1))
      context.fill(rect)
    }
    fill(CGRect(x: 0, y: 0, width: width, height: height), (1, 4, 9))
    // 代码块：比文字框上面高出 10 像素，顶上一条 2 像素的浅描边；块里几笔白字
    fill(CGRect(x: 40, y: 90, width: 260, height: 40), (22, 27, 34))
    fill(CGRect(x: 40, y: 128, width: 260, height: 2), (33, 38, 45))
    for x in stride(from: CGFloat(200), to: 290, by: 12) {
      fill(CGRect(x: x, y: 100, width: 4, height: 18), (230, 237, 243))
    }
    // 代码块右边、页面底上的几笔灰字（正文）
    for x in stride(from: CGFloat(320), to: 400, by: 10) {
      fill(CGRect(x: x, y: 100, width: 4, height: 18), (139, 148, 158))
    }
    // 文字框上方隔着空白的一条线：不能被动
    fill(CGRect(x: 40, y: 170, width: 260, height: 2), (120, 120, 120))
    let image = try #require(context.makeImage())
    let box = CGRect(x: 50, y: 95, width: 360, height: 25)
    let composed = try #require(
      await ScreenshotOverlay.render(
        image, segments: [segment("inline code and text", box: box, lineHeight: 25)],
        translations: ["译"]
      ).image)
    let pixels = try Self.pixels(composed)
    func near(_ color: (Int, Int, Int), _ rgb: (Int, Int, Int)) -> Bool {
      abs(color.0 - rgb.0) <= 4 && abs(color.1 - rgb.1) <= 4 && abs(color.2 - rgb.2) <= 4
    }
    // 白字的地方补成代码块的底，代码块本身、描边都还在（避开左边画译文的地方）
    for (x, y) in [(202, 110), (250, 105), (150, 125), (150, 92)] {
      #expect(near(pixels(x, y), (22, 27, 34)), "(\(x), \(y)) 是 \(pixels(x, y))")
    }
    #expect(near(pixels(150, 129), (33, 38, 45)))
    // 灰字的地方补成页面底；隔着空白的线没动
    #expect(near(pixels(322, 110), (1, 4, 9)), "\(pixels(322, 110))")
    #expect(pixels(150, 171).0 > 100)
    // 译文的字色是原文正文的灰，不是白：译文那几个像素里最亮的也不超过灰字
    var brightest = 0
    for y in 90..<125 { for x in 50..<90 { brightest = max(brightest, pixels(x, y).0) } }
    #expect(brightest > 100 && brightest <= 150, "最亮 \(brightest)")
  }

  /// 色块里的字（选中的按钮、标签；2026-11-08 复查：设置页选中的「单色」按钮）：底色按原文框贴身那一圈取。
  /// 放不下的不往色块外面排（以前第二行排到了按钮下面的灰底上），交给卡片；放得下的字色照原文的白字，不取成色块的粉
  /// 两种按钮：比字框上下各高 6 像素（框外那一圈出了按钮）；只比字框下边多 1 像素（1x 截图里的「单色」，
  /// 框外那一圈一大截在按钮外，要看框里贴边那一圈）
  @Test(arguments: [
    CGRect(x: 100, y: 86, width: 100, height: 32), CGRect(x: 100, y: 91, width: 100, height: 22),
  ])
  func textInsideAChipStaysInTheChip(button: CGRect) async throws {
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    let context = try #require(
      CGContext(
        data: nil, width: 420, height: 200, bitsPerComponent: 8, bytesPerRow: 0, space: space,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    func fill(_ rect: CGRect, _ rgb: (CGFloat, CGFloat, CGFloat)) {
      context.setFillColor(
        CGColor(srgbRed: rgb.0 / 255, green: rgb.1 / 255, blue: rgb.2 / 255, alpha: 1))
      context.fill(rect)
    }
    fill(CGRect(x: 0, y: 0, width: 420, height: 200), (236, 236, 236))
    fill(button, (255, 77, 126))
    for x in stride(from: CGFloat(125), to: 175, by: 8) {
      fill(CGRect(x: x, y: 95, width: 3, height: 15), (255, 255, 255))
    }
    let image = try #require(context.makeImage())
    let chip = [segment("单色", box: CGRect(x: 122, y: 92, width: 56, height: 20), lineHeight: 20)]
    let long = await ScreenshotOverlay.render(
      image, segments: chip, translations: ["Hide the icon from the menu bar for a while"])
    #expect(long.image == nil && long.leftovers.count == 1)
    let short = try #require(
      await ScreenshotOverlay.render(image, segments: chip, translations: ["One"]).image)
    let pixels = try Self.pixels(short)
    var white = 0
    var dark = 0
    for y in Int(button.minY)..<Int(button.maxY) {
      for x in Int(button.minX)..<Int(button.maxX) {
        let (r, g, b) = pixels(x, y)
        if min(r, g, b) > 230 { white += 1 }
        if max(r, g, b) < 120 { dark += 1 }
      }
    }
    #expect(white > 10 && dark == 0, "白 \(white)、深 \(dark)")
    // 按钮外面一个像素都没动
    for (x, y) in [(150, Int(button.minY) - 3), (150, Int(button.maxY) + 2), (96, 100), (204, 100)]
    {
      #expect(pixels(x, y) == (236, 236, 236), "(\(x), \(y)) 是 \(pixels(x, y))")
    }
  }

  /// 行内代码块跟着词走（2026-11-06 用户：底框有的偏移了，微信也没做好）：原来的底框连字一起去掉，
  /// 译文里还留着的代码词在新位置按原来的样子（底色、描边、上下高度）重画底框
  @Test func codeChipFollowsTheWord() async throws {
    let width = 420
    let height = 200
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    let context = try #require(
      CGContext(
        data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0, space: space,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    func fill(_ rect: CGRect, _ rgb: (CGFloat, CGFloat, CGFloat)) {
      context.setFillColor(
        CGColor(srgbRed: rgb.0 / 255, green: rgb.1 / 255, blue: rgb.2 / 255, alpha: 1))
      context.fill(rect)
    }
    fill(CGRect(x: 0, y: 0, width: width, height: height), (1, 4, 9))
    // 原来的代码块在右边：底 (22,27,34)，顶上 2 像素的描边，里面几笔白字
    fill(CGRect(x: 250, y: 92, width: 150, height: 38), (22, 27, 34))
    fill(CGRect(x: 250, y: 128, width: 150, height: 2), (33, 38, 45))
    for x in stride(from: CGFloat(262), to: 388, by: 12) {
      fill(CGRect(x: x, y: 100, width: 4, height: 18), (230, 237, 243))
    }
    let image = try #require(context.makeImage())
    var segment = segment(
      "foo_bar here", box: CGRect(x: 20, y: 95, width: 380, height: 30), lineHeight: 25)
    segment.words = [OCR.Word(text: "foo_bar", box: CGRect(x: 260, y: 98, width: 130, height: 26))]
    // 译文里代码词跑到了最前面
    let composed = try #require(
      await ScreenshotOverlay.render(image, segments: [segment], translations: ["foo_bar 在左边"])
        .image)
    let pixels = try Self.pixels(composed)
    func near(_ color: (Int, Int, Int), _ rgb: (Int, Int, Int)) -> Bool {
      abs(color.0 - rgb.0) <= 4 && abs(color.1 - rgb.1) <= 4 && abs(color.2 - rgb.2) <= 4
    }
    // 原来的位置：底框和描边都没了，是页面底
    for (x, y) in [(395, 110), (395, 129), (255, 95)] {
      #expect(near(pixels(x, y), (1, 4, 9)), "(\(x), \(y)) 是 \(pixels(x, y))")
    }
    // 新位置（译文最前面，左边留出原来那么宽的边）：代码块的底色
    #expect(near(pixels(14, 120), (22, 27, 34)), "\(pixels(14, 120))")
    // 底框上下和原来一样高：基线（100）下 8 像素到基线上 30 像素
    #expect(near(pixels(16, 97), (22, 27, 34)), "\(pixels(16, 97))")
    #expect(near(pixels(14, 86), (1, 4, 9)))
    #expect(near(pixels(14, 134), (1, 4, 9)))
  }

  /// 读出图里一颗像素的 sRGB 值（0–255），坐标原点左下（和覆盖层的几何一致）
  private static func pixels(_ image: CGImage) throws -> (Int, Int) -> (Int, Int, Int) {
    let width = image.width
    let height = image.height
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    var bytes = [UInt8](repeating: 0, count: width * height * 4)
    let drawn = bytes.withUnsafeMutableBytes { raw -> Bool in
      guard
        let context = CGContext(
          data: raw.baseAddress, width: width, height: height, bitsPerComponent: 8,
          bytesPerRow: width * 4, space: space,
          bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)
      else { return false }
      context.draw(image, in: CGRect(x: 0, y: 0, width: width, height: height))
      return true
    }
    try #require(drawn)
    return { x, y in
      let offset = ((height - 1 - y) * width + x) * 4
      return (Int(bytes[offset]), Int(bytes[offset + 1]), Int(bytes[offset + 2]))
    }
  }

  @Test func frameStopsBeforeTheNextParagraph() {
    let upper = segment(
      "上面的原文", box: CGRect(x: 100, y: 500, width: 300, height: 30), lineHeight: 30)
    let lower = segment(
      "下面的原文", box: CGRect(x: 100, y: 400, width: 300, height: 30), lineHeight: 30)
    let long = String(repeating: "这一段译文很长，会想往下长。", count: 4)
    let spans = ScreenshotOverlay.layout(
      segments: [upper, lower], translations: [long, "下面那段"],
      imageSize: CGSize(width: 800, height: 600)
    ).spans
    #expect(spans.count == 2)
    // 上面那段的排字矩形不会伸进下面那段（留出间隙）
    #expect(spans[0].frame.minY >= lower.box.maxY)
    #expect(spans[0].frame.minY > lower.box.maxY)
  }

  @Test func widenedTranslationStopsBeforeTheNextColumn() {
    // 两列并排、间距很窄：左列放宽译文时不能压到右列，也不该把右列的原文抹掉
    let left = segment(
      "Left column text", box: CGRect(x: 40, y: 300, width: 200, height: 30), lineHeight: 30)
    let right = segment(
      "Right column text", box: CGRect(x: 260, y: 300, width: 200, height: 30), lineHeight: 30)
    let long = String(repeating: "左列这句译文很长，会想往右边放宽。", count: 3)
    let spans = ScreenshotOverlay.layout(
      segments: [left, right], translations: [long, "右边那列"],
      imageSize: CGSize(width: 600, height: 600)
    ).spans
    #expect(spans.count == 2)
    // 左列抹掉的范围整个留在右列原文的左边
    #expect(spans[0].erase.maxX <= right.box.minX)
    #expect(spans[0].frame.maxX <= right.box.minX)
    // 右列自己不受影响
    #expect(abs(spans[1].frame.minX - right.box.minX) < 0.01)
  }

  @Test func eraseCoversTheTranslationWhenItGrowsPastTheParagraph() {
    // 译文比原文多出几行：抹除框要跟着长，不能只盖原文那块（否则白字落到浅底上就看不见了）
    let only = segment(
      "One line", box: CGRect(x: 100, y: 400, width: 300, height: 28), lineHeight: 28)
    let long = String(repeating: "译文比原文长很多，得多占几行。", count: 3)
    let spans = ScreenshotOverlay.layout(
      segments: [only], translations: [long], imageSize: CGSize(width: 800, height: 600)
    ).spans
    #expect(spans.count == 1)
    #expect(spans[0].erase.height > only.box.height + 2)
    // 抹除从原文顶边（含 pad）往下，不能比原文还矮
    #expect(spans[0].erase.maxY >= only.box.maxY)
    #expect(spans[0].erase.minY < only.box.minY)
  }

  @Test func symbolOnlyParagraphsAreNotTranslated() {
    // OCR 会把分隔线认成一行符号：这种段没有可翻的内容，有道网页版会直接回错误码 40
    #expect(!ScreenshotOverlay.hasTranslatableContent("——— ... !!!"))
    #expect(!ScreenshotOverlay.hasTranslatableContent("• • •"))
    #expect(!ScreenshotOverlay.hasTranslatableContent("   "))
    #expect(ScreenshotOverlay.hasTranslatableContent("Order shipped"))
    #expect(ScreenshotOverlay.hasTranslatableContent("订单已发货"))
    #expect(ScreenshotOverlay.hasTranslatableContent("第 12 条"))
  }

  @Test func frameStaysInsideTheImage() {
    let segment = segment(
      "右边贴边的一段", box: CGRect(x: 700, y: 400, width: 90, height: 30), lineHeight: 30)
    let spans = ScreenshotOverlay.layout(
      segments: [segment], translations: ["贴在右边"], imageSize: CGSize(width: 800, height: 600)
    ).spans
    #expect(spans.count == 1)
    #expect(spans[0].frame.maxX <= 800)
    #expect(spans[0].erase.maxX <= 800)
    #expect(spans[0].erase.minY >= 0)
  }

  @Test func emptyTranslationIsSkipped() {
    let segment = segment(
      "原文", box: CGRect(x: 100, y: 400, width: 300, height: 30), lineHeight: 30)
    #expect(
      ScreenshotOverlay.layout(
        segments: [segment], translations: ["   "], imageSize: CGSize(width: 800, height: 600)
      ).spans.isEmpty)
  }

  // MARK: 小选区（2026-11-08 用户报：贴回去的译文特别小、看不清；拍板 A1 A2 B1）

  private let chinese = "识别元素的默认值改为关闭，保留原色以便验证"
  private let english =
    "Change the default value of the recognition element to off, and keep the original color for verification."

  /// 用户的例子：一行中文翻成长英文，照原文的基线排不下；选区上下还有空白（约三行高）——用上空白居中排，
  /// 不交给卡片。以前一路缩到 6.5 像素（Retina 上 3 pt 多）
  @Test func shortSelectionUsesTheBlankAroundTheLine() throws {
    // Retina：图 1200 × 124 像素（600 × 62 点），一行字行高 40 像素（20 点），在选区竖直中间
    let line = segment(chinese, box: CGRect(x: 40, y: 42, width: 760, height: 40), lineHeight: 40)
    let result = ScreenshotOverlay.layout(
      segments: [line], translations: [english], imageSize: CGSize(width: 1200, height: 124),
      pixelsPerPoint: 2)
    #expect(result.leftovers.isEmpty)
    let span = try #require(result.spans.first)
    // 不小于基准的四分之三（这里也就不小于 10 pt）
    #expect(span.fontSize >= 40 * ScreenshotOverlay.fontPerLineHeight * 0.75 - 0.01)
    #expect(span.fontSize >= 20)
    // 第一行的上沿不出图片顶边；去字的范围盖住原文
    #expect(span.baseline + span.fontSize * 0.95 <= 124)
    #expect(span.erase.contains(line.box))
    // 同样的几何在 1x 屏上（每个数都是一半）：按点算一样大
    let oneX = ScreenshotOverlay.layout(
      segments: [
        segment(chinese, box: CGRect(x: 20, y: 21, width: 380, height: 20), lineHeight: 20)
      ], translations: [english], imageSize: CGSize(width: 600, height: 62))
    let small = try #require(oneX.spans.first)
    #expect(abs(span.fontSize - small.fontSize * 2) < 0.5)
  }

  /// 选区紧贴着一行字：四分之三放不下，再缩一轮放得下就贴上（用户 2026-12-30，原来直接留原文）；
  /// 到 10 pt 也放不下的不再缩成看不清的小字——不画、不去字，交给截图页的卡片
  @Test func tightSelectionLeavesTheParagraphToTheCard() throws {
    func layout(_ text: String, scale: CGFloat) -> (
      spans: [ScreenshotOverlay.Span], leftovers: [Int]
    ) {
      ScreenshotOverlay.layout(
        segments: [
          segment(
            chinese,
            box: CGRect(x: 20 * scale, y: 2 * scale, width: 380 * scale, height: 20 * scale),
            lineHeight: 20 * scale)
        ], translations: [text], imageSize: CGSize(width: 600 * scale, height: 24 * scale),
        pixelsPerPoint: scale)
    }
    for scale: CGFloat in [1, 2] {
      let squeezed = layout(english, scale: scale)
      #expect(squeezed.leftovers.isEmpty)
      let span = try #require(squeezed.spans.first)
      #expect(span.fontSize >= 10 * scale - 0.01)
      #expect(span.scale < 0.75)
      let long = layout(Array(repeating: english, count: 3).joined(separator: " "), scale: scale)
      #expect(long.spans.isEmpty)
      #expect(long.leftovers == [0])
    }
  }

  /// 用户 2026-12-30 的截图：几乎占满一行的中文列表译成英文，上下两条挨得近，原来一半留着中文。
  /// 放不下的再缩一轮、两行排紧，都贴得上；本来就放得下的那条和没有这一轮时一模一样
  @Test func fullWidthListItemsAreSqueezedInsteadOfLeftInTheOriginal() throws {
    let items = [
      ("启动台：在图标上点右键，把它拖进程序坞；默认是关的，要先在设置里打开。", 1300),
      ("菜单栏收纳：可以选新图标放在哪。", 820),
      ("刘海岛：在岛上批准命令、显示歌词、两边同时显示两件事、暂存的文件压缩。", 1300),
    ].enumerated().map { index, item in
      segment(
        item.0, box: CGRect(x: 90, y: 120 - index * 50, width: item.1, height: 38), lineHeight: 38)
    }
    let translations = [
      "Launchpad: Right-click an icon to drag the app into the Dock; opening Launchpad with F4 is off by default and must be enabled in Settings first.",
      "Menu Bar Organizer: You can choose where new icons are placed.",
      "Notch Island: Approve Claude Code commands on the island, show lyrics, display two things on both sides at once, and compress stashed files right there.",
    ]
    let size = CGSize(width: 1500, height: 180)
    let result = ScreenshotOverlay.layout(
      segments: items, translations: translations, imageSize: size, pixelsPerPoint: 2)
    #expect(result.leftovers.isEmpty)
    Self.checkInvariants(result, items, size)
    for span in result.spans { #expect(span.fontSize >= 20 - 0.01) }
    let easy = try #require(result.spans.first { $0.source == items[1].box })
    #expect(
      easy
        == ScreenshotOverlay.layout(
          segments: items, translations: ["", translations[1], ""], imageSize: size,
          pixelsPerPoint: 2
        ).spans.first)
    // 旁边有图标（原图里不空）：只在原文那块里排，不往外伸
    let boxed = ScreenshotOverlay.layout(
      segments: items, translations: translations, imageSize: size, pixelsPerPoint: 2,
      isBlank: { area, own, _ in own.contains(area) })
    for span in boxed.spans where span.source == items[0].box {
      #expect(items[0].box.insetBy(dx: -6, dy: -6).contains(span.area))
    }
  }

  /// 卡片、气泡这类闭合容器里放不下的同样再缩一轮，不出容器
  @Test func containerTextIsSqueezedToo() throws {
    var line = segment(
      chinese, box: CGRect(x: 40, y: 110, width: 760, height: 40), lineHeight: 40)
    let container = CGRect(x: 20, y: 90, width: 1120, height: 80)
    line.container = container
    let result = ScreenshotOverlay.layout(
      segments: [line], translations: [english + " Then restart the app."],
      imageSize: CGSize(width: 1300, height: 260), pixelsPerPoint: 2,
      isBlank: { area, _, _ in container.contains(area) })
    #expect(result.leftovers.isEmpty)
    let span = try #require(result.spans.first)
    #expect(span.fontSize >= 20 - 0.01)
    #expect(container.contains(span.area))
  }

  /// 原文本来就不到 10 pt：不往下缩（和原文一样大），放不下就借空白
  @Test func smallOriginalIsNotShrunk() throws {
    // Retina 上行高 18 像素：基准 16.2 像素 ≈ 8 pt
    let line = segment("小字", box: CGRect(x: 40, y: 400, width: 200, height: 18), lineHeight: 18)
    let result = ScreenshotOverlay.layout(
      segments: [line], translations: [english], imageSize: CGSize(width: 800, height: 600),
      pixelsPerPoint: 2)
    let span = try #require(result.spans.first)
    #expect(abs(span.fontSize - 18 * ScreenshotOverlay.fontPerLineHeight) < 0.01)
  }

  /// 用周围空白排的段不压到别的段：上面那段已经往下借了空白，下面那段往上找空白时按借过之后的范围让
  @Test func blankLayoutNeverOverlapsAnotherParagraph() {
    let upper = segment(
      "上面一段", box: CGRect(x: 40, y: 200, width: 700, height: 30), lineHeight: 30)
    let lower = segment(
      "贴着图片底边的一段", box: CGRect(x: 40, y: 10, width: 700, height: 30), lineHeight: 30)
    let result = ScreenshotOverlay.layout(
      segments: [upper, lower],
      translations: [
        String(repeating: "上面那段的译文比原文长，", count: 8),
        String(repeating: "下面那段的译文长得多，下方又没有地方可借，", count: 7),
      ], imageSize: CGSize(width: 800, height: 300))
    // 上面那段往下借了三行；下面那段要是只看上面那段的原文框（不看它借过之后的范围），会排到它借的那几行里
    #expect(result.leftovers.isEmpty)
    #expect(result.spans.count == 2)
    Self.checkInvariants(result, [upper, lower], CGSize(width: 800, height: 300))
  }

  /// 两栏错开（右栏在左栏的右上方）：左栏用满右边的空白时不能压到右栏借下来的译文，右栏往下借时也不能压到左栏用过的空白；
  /// 两种排的顺序都一样（评审时独立小程序复现过：以前块会排过栏缝、和右栏的译文叠在一起）
  @Test func blankLayoutDoesNotCrossIntoAnotherColumn() {
    let left = segment(
      "左栏一行原文", box: CGRect(x: 40, y: 200, width: 400, height: 30), lineHeight: 30)
    let leftBelow = segment(
      "左栏下面一行", box: CGRect(x: 40, y: 150, width: 400, height: 30), lineHeight: 30)
    let right = segment(
      "右栏一行原文", box: CGRect(x: 520, y: 250, width: 400, height: 30), lineHeight: 30)
    let leftText =
      "The quick brown fox jumps over the lazy dog and keeps running far beyond the column edge"
    let rightText = String(repeating: "右栏的译文很长，得往下借好几行，", count: 4)
    for order in [[left, leftBelow, right], [right, left, leftBelow]] {
      let translations = order.map {
        $0 == left ? leftText : $0 == right ? rightText : "短译文"
      }
      let result = ScreenshotOverlay.layout(
        segments: order, translations: translations, imageSize: CGSize(width: 1000, height: 400))
      #expect(result.leftovers.isEmpty)
      Self.checkInvariants(result, order, CGSize(width: 1000, height: 400))
    }
  }

  /// 列表项挨得很近（比留空还近）：照原文的基线、用满右边的空白一行就放得下，不该进卡片（评审时复现过）
  @Test func closeParagraphsStillUseTheRoomOnTheRight() throws {
    let items = [200, 152, 104].map {
      segment("列表项", box: CGRect(x: 40, y: CGFloat($0), width: 600, height: 40), lineHeight: 40)
    }
    let result = ScreenshotOverlay.layout(
      segments: items,
      translations: [
        "First item", "The middle item is translated into a sentence of about seventy letters",
        "Last",
      ], imageSize: CGSize(width: 1400, height: 300), pixelsPerPoint: 2)
    #expect(result.leftovers.isEmpty)
    let middle = try #require(result.spans.first { $0.source == items[1].box })
    // 基线还压在原文上（量不到基线时按行框估：顶边往下 0.72 个行高）
    #expect(abs(middle.baseline - (192 - 40 * 0.72)) < 0.01)
    #expect(middle.frame.width > 600 * 1.25)
  }

  /// 一行的段：原字号还是一行、往右边的空白排得下就这么排，不先在原文那一栏里缩（2026-11-10 用户的有序列表截图：
  /// 「使用步骤 → Usage steps」缩成 0.85 倍，旁边的列表项却是原字号）。多行的段照旧在原文那一栏里缩
  @Test func singleLineKeepsItsSizeWhenTheRightIsBlank() throws {
    let heading = segment(
      "使用步骤", box: CGRect(x: 30, y: 400, width: 132, height: 40), lineHeight: 40)
    let nominal = 40 * ScreenshotOverlay.fontPerLineHeight
    let one = ScreenshotOverlay.layout(
      segments: [heading], translations: ["Usage steps and more"],
      imageSize: CGSize(width: 1000, height: 600))
    let span = try #require(one.spans.first)
    #expect(abs(span.fontSize - nominal) < 0.01)
    #expect(span.area.width > 132 * 1.25)
    let paragraph = segment(
      "两行的一段", box: CGRect(x: 30, y: 360, width: 300, height: 90), lineHeight: 40, lineCount: 2)
    let two = ScreenshotOverlay.layout(
      segments: [paragraph],
      translations: [
        "A paragraph of two lines whose translation is a little longer than the original"
      ],
      imageSize: CGSize(width: 1000, height: 600))
    let wrapped = try #require(two.spans.first)
    #expect(wrapped.area.maxX <= 30 + 300 * 1.25 + 0.5)
  }

  /// 字号下限 10 pt 压过「四分之三」：基准 22 像素（Retina 11 pt），四分之三是 16.5 像素，不能小于 20 像素
  @Test func floorOfTenPointsWinsOverThreeQuarters() throws {
    let line = segment(
      "原文",
      box: CGRect(x: 40, y: 400, width: 300, height: 22 / ScreenshotOverlay.fontPerLineHeight),
      lineHeight: 22 / ScreenshotOverlay.fontPerLineHeight)
    let result = ScreenshotOverlay.layout(
      segments: [line], translations: [String(repeating: "这是一段很长的译文，得折成好几行才放得下。", count: 4)],
      imageSize: CGSize(width: 800, height: 600), pixelsPerPoint: 2)
    let span = try #require(result.spans.first)
    #expect(abs(span.fontSize - 20) < 0.01)
  }

  /// 合成：一段都画不下时不出图，放不下的段带着原文和译文交回去（截图页放进卡片）
  @Test func renderHandsBackTheLeftovers() async throws {
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    let context = try #require(
      CGContext(
        data: nil, width: 600, height: 24, bitsPerComponent: 8, bytesPerRow: 0, space: space,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    context.setFillColor(CGColor(srgbRed: 1, green: 1, blue: 1, alpha: 1))
    context.fill(CGRect(x: 0, y: 0, width: 600, height: 24))
    let image = try #require(context.makeImage())
    let long = Array(repeating: english, count: 3).joined(separator: " ")
    let outcome = await ScreenshotOverlay.render(
      image,
      segments: [
        segment(chinese, box: CGRect(x: 20, y: 2, width: 380, height: 20), lineHeight: 20)
      ], translations: ["  \(long)\n"])
    #expect(outcome.image == nil)
    #expect(outcome.leftovers == [.init(source: chinese, translation: long)])
    // 放不下的也能点（截图页里点一段看原文）
    #expect(
      outcome.blocks == [
        .init(
          area: CGRect(x: 20, y: 2, width: 380, height: 20), source: chinese, translation: long)
      ])
  }

  /// 哪几段是代码（2026-12-30）：整张图至少三行代码时过半的段才算，注释和正文照翻；命令一行就算；
  /// 界面上零星一个像代码的（「2 file(s)」）照翻
  @Test func sourceCodeIsLeftAlone() {
    func marked(_ groups: [[String]]) -> [Bool] {
      var segments = groups.map { lines in
        var segment = segment(
          lines.joined(separator: "\n"), box: CGRect(x: 0, y: 0, width: 100, height: 20),
          lineHeight: 20, lineCount: lines.count)
        segment.codeLines = lines.count { OCR.isCodeLine($0) }
        return segment
      }
      ScreenshotOverlay.markSourceCode(&segments)
      return segments.map(\.isSourceCode)
    }
    #expect(
      marked([
        ["Add this to your config"], ["// how long to wait"],
        ["let timeout = 30", "let retries = 3", "start(timeout, retries)"],
      ]) == [false, false, true])
    #expect(marked([["Run this command"], ["$ brew install wget"]]) == [false, true])
    #expect(marked([["2 file(s)"], ["Copied to the clipboard"]]) == [false, false])
  }

  /// 截图页里选过的服务排最前，别的照旧跟着；停用了、删掉了就当没选过
  @Test func chosenServiceGoesFirst() {
    let services = [
      TranslateService(id: "a", kind: .zhipu, name: "A"),
      TranslateService(id: "b", kind: .bilibili, name: "B"),
      TranslateService(id: "c", kind: .deepl, name: "C"),
    ]
    func order(_ preferred: String?) -> [String] {
      AppDelegate.overlayServices(services, preferred: preferred).map(\.id)
    }
    #expect(order("b") == ["b", "a", "c"])
    #expect(order(nil) == ["a", "b", "c"])
    #expect(order("gone") == ["a", "b", "c"])
  }

  /// 窄栏里一个英文词都放不下：不按字母把词拆成两截（「Eleme / nt.」读不了），放不下就交给卡片
  @Test func wordsAreNotSplitAcrossLines() {
    let label = segment(
      "验证", box: CGRect(x: 740, y: 400, width: 50, height: 30), lineHeight: 30)
    let result = ScreenshotOverlay.layout(
      segments: [label], translations: ["Verification"], imageSize: CGSize(width: 800, height: 600))
    #expect(result.spans.isEmpty)
    #expect(result.leftovers == [0])
  }

  /// 往外借的地方压着图标（识字框看不见它）：不排过去、不去字，图标原样留着；绕开它排不下的交给卡片
  /// （2026-11-08 真截图探针：首页的应用图标被抹花、色点被擦掉）
  @Test func renderLeavesIconsBesideTheTextAlone() async throws {
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    let context = try #require(
      CGContext(
        data: nil, width: 600, height: 64, bitsPerComponent: 8, bytesPerRow: 0, space: space,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    context.setFillColor(CGColor(srgbRed: 1, green: 1, blue: 1, alpha: 1))
    context.fill(CGRect(x: 0, y: 0, width: 600, height: 64))
    // 原文右边紧挨着的一个图标（落在译文放宽的那一截里）
    context.setFillColor(CGColor(srgbRed: 0.2, green: 0.4, blue: 0.9, alpha: 1))
    context.fill(CGRect(x: 230, y: 38, width: 30, height: 24))
    let image = try #require(context.makeImage())
    let outcome = await ScreenshotOverlay.render(
      image,
      segments: [
        segment("一行原文", box: CGRect(x: 20, y: 40, width: 200, height: 20), lineHeight: 20)
      ],
      translations: ["The translated line is much longer than the original and wants more room"])
    #expect(outcome.leftovers.isEmpty)
    let squeezed = try Self.pixels(#require(outcome.image))
    let source = try Self.pixels(image)
    for x in 228..<262 {
      for y in stride(from: 36, to: 64, by: 3) { #expect(squeezed(x, y) == source(x, y)) }
    }
    let long = await ScreenshotOverlay.render(
      image,
      segments: [
        segment("一行原文", box: CGRect(x: 20, y: 40, width: 200, height: 20), lineHeight: 20)
      ], translations: [Array(repeating: english, count: 4).joined(separator: " ")])
    #expect(long.image == nil)
    #expect(long.leftovers.count == 1)
    // 用排得下的短译文再合成一次：图标那块原样
    let short = try #require(
      await ScreenshotOverlay.render(
        image,
        segments: [
          segment("一行原文", box: CGRect(x: 20, y: 40, width: 200, height: 20), lineHeight: 20)
        ],
        translations: ["Short line"]
      ).image)
    let pixels = try Self.pixels(short)
    #expect(pixels(245, 50) == (51, 102, 230), "\(pixels(245, 50))")
  }

  // MARK: 同时翻几段（第二轮 G1）

  /// 一次最多跑 3 个、一个完成补下一个；结果按下标放回（先完成的不会排到前面）；每完成一个回调一次。
  /// 按条件等、不按时间等：全量跑时主线程忙，「睡 100 ms 就该起了」不成立（2026-11-08 全量里挂过一次）
  @Test func segmentsTranslateThreeAtATime() async throws {
    actor Gauge {
      var current = 0
      var peak = 0
      var started = 0
      func enter() {
        current += 1
        started += 1
        peak = max(peak, current)
      }
      func leave() { current -= 1 }
      /// 凑满 3 个同时在跑再往下走（最后剩不到 3 个时不等）：上限写错成更多时 peak 会超过 3
      func full(of total: Int) -> Bool { current >= 3 || started == total }
    }
    let gauge = Gauge()
    var finished: [Int] = []
    let results = try await AppDelegate.inParallel(
      8, limit: 3, finished: { done, _ in finished.append(done) },
      work: { index in
        await gauge.enter()
        while await !gauge.full(of: 8) { await Task.yield() }
        // 前面的跑得久：完成的顺序和下标不一样
        try await Task.sleep(for: .milliseconds(8 - index))
        await gauge.leave()
        return index * 10
      })
    #expect(results == [0, 10, 20, 30, 40, 50, 60, 70])
    #expect(await gauge.peak == 3)
    #expect(finished == Array(1...8))
    // 外面取消（截图页 Esc、选区变了）：已经起的那几个跟着停，后面的不再起
    actor Calls {
      var count = 0
      func add() { count += 1 }
    }
    let calls = Calls()
    let task = Task {
      try await AppDelegate.inParallel(10, limit: 3) { (index: Int) -> Int in
        await calls.add()
        try await Task.sleep(for: .seconds(30))
        return index
      }
    }
    while await calls.count < 3 { await Task.yield() }
    task.cancel()
    await #expect(throws: CancellationError.self) { _ = try await task.value }
    #expect(await calls.count == 3)
    // 有一个失败：整个抛出来
    struct Failure: Error {}
    await #expect(throws: Failure.self) {
      _ = try await AppDelegate.inParallel(5, limit: 3) { (index: Int) -> Int in
        if index == 2 { throw Failure() }
        return index
      }
    }
  }

  /// 截图页里就地翻只认出一个词时改走浮窗（2026-12-16 拍板 1）：浮窗里查词关着时不改；句子照盖。
  /// 只测不碰系统词典的几种（2–3 个词要查词典，单测不碰）
  @Test func singleWordsGoToThePanel() async throws {
    let name = "kitty-test-\(UUID().uuidString)"
    let defaults = try #require(UserDefaults(suiteName: name))
    defer { defaults.removePersistentDomain(forName: name) }
    defaults.set(true, forKey: Prefs.translateSystemDictionary)
    #expect(await AppDelegate.looksUp("serendipity", defaults: defaults))
    #expect(await AppDelegate.looksUp("翻译", defaults: defaults))
    let sentence = "Open the settings to choose a service."
    #expect(!(await AppDelegate.looksUp(sentence, defaults: defaults)))
    defaults.set(false, forKey: Prefs.translateSystemDictionary)
    defaults.set(false, forKey: Prefs.translateWordMode)
    #expect(!(await AppDelegate.looksUp("serendipity", defaults: defaults)))
  }

  /// 截图盖回每段的方向（PR #69 拍板第 4 条）：目标自动时不是第一语言的段译成第一语言、第一语言的段留原文；
  /// 整张都是第一语言照旧译第二语言；纯符号不翻；浮窗里固定了目标的，已经是那种语言的段留原文
  @Test func overlayRequestsPickDirectionPerSegment() {
    func plan(_ texts: [String], source: Lang? = nil, target: Lang? = nil) -> [String] {
      AppDelegate.overlayRequests(
        texts, source: source, target: target, first: .zhHans, second: .en
      )
      .map { $0.map { "\($0.from?.rawValue ?? "auto")→\($0.to.rawValue)" } ?? "-" }
    }
    let zh = Lang.zhHans.rawValue
    let en = Lang.en.rawValue
    // 英文界面里夹着一段中文：中文那段不动，英文的译成中文（原来整张定一次方向，会整张翻成英文）
    #expect(
      plan(["Pull requests", "设置", "Open in Finder", "—", "42"])
        == ["auto→\(zh)", "-", "auto→\(zh)", "-", "-"])
    // 整张都是中文：照旧译成英文
    #expect(plan(["设置", "通用", "—"]) == ["auto→\(en)", "auto→\(en)", "-"])
    // 中文里夹英文词（CJK 字多）算中文：留原文
    #expect(plan(["请帮我 review 一下这个 PR", "Settings"]) == ["-", "auto→\(zh)"])
    // 浮窗里固定了目标英语：已经是英语的段不动，别的译成英语
    #expect(plan(["Settings", "设置"], target: .en) == ["-", "auto→\(en)"])
    // 源语言也固定了：照用户选的，一段不跳
    #expect(
      plan(["Settings", "设置"], source: .zhHans, target: .en) == ["\(zh)→\(en)", "\(zh)→\(en)"])
  }

  /// 网址、邮箱、@账号不翻（2026-12-30）：整段只有它们的不发请求；夹在句子里的不影响认语言
  @Test func keptTextIsNotTranslated() {
    func kept(_ text: String) -> [String] {
      let pieces = KeptText.pieces(of: text)
      #expect(pieces.map(\.text).joined() == text)
      return pieces.filter(\.isKept).map(\.text)
    }
    #expect(kept("See https://example.com/a?b=1&c=2.") == ["https://example.com/a?b=1&c=2"])
    #expect(kept("看（https://example.com/路径）") == ["https://example.com/"])
    #expect(
      kept("Mail help@kitty-tools.app, or @kitty_tools!") == [
        "help@kitty-tools.app", "@kitty_tools",
      ])
    #expect(kept("去 kitty-tools.app/zh 下载") == ["kitty-tools.app/zh"])
    #expect(kept("npm i @types/node") == ["@types/node"])
    #expect(kept("Node.js 22.1, README.md, e.g. this. Me too").isEmpty)
    #expect(kept("3 for $5 @ the store").isEmpty)

    func plan(_ texts: [String]) -> [Bool] {
      AppDelegate.overlayRequests(texts, source: nil, target: nil, first: .zhHans, second: .en)
        .map { $0 != nil }
    }
    #expect(
      plan([
        "Sign in", "https://example.com", "@jack · 3", "help@example.com", "Mail help@example.com",
      ])
        == [true, false, false, false, true])
    // 中文句子里一长串网址：还是中文，留原文
    #expect(
      plan(["详情请看 https://example.com/very/long/path/to/some/article", "Settings"]) == [
        false, true,
      ])
  }

  /// 译文里还在的换回原文的写法，少了、被翻掉的是 nil（那时拆开翻）
  @Test func keptTextIsRestoredInTranslation() {
    let pieces = KeptText.pieces(of: "Ask @Jack or mail help@Example.com")
    #expect(
      KeptText.restored(pieces, in: "请发邮件到 Help@example.com 或询问 @jack")
        == "请发邮件到 help@Example.com 或询问 @Jack")
    #expect(KeptText.restored(pieces, in: "请询问 @杰克 或发邮件到 help@example.com") == nil)
    // 短的是长的一截：各要有各的
    let twice = KeptText.pieces(of: "example.com and example.com/zh")
    #expect(KeptText.restored(twice, in: "example.com/zh") == nil)
    #expect(
      KeptText.restored(twice, in: "example.com/zh 和 Example.com") == "example.com/zh 和 example.com"
    )
  }

  /// 合批：同方向、相邻的段按原顺序拼，每批不超过 6 段 / 1500 字节；按行分回去时行数对不上就算失败
  @Test func overlayBatchesGroupNeighboursWithSameDirection() {
    func request(_ text: String, to: Lang = .zhHans) -> TranslateRequest {
      TranslateRequest(text: text, from: nil, to: to)
    }
    let eight = (0..<8).map { Optional(request("Item \($0)")) }
    #expect(AppDelegate.overlayBatches(eight) == [Array(0..<6), [6, 7]])
    // 不翻的段跳过；换了方向另起一批
    let mixed: [TranslateRequest?] = [
      request("a"), nil, request("b"), request("c", to: .en), request("d"),
    ]
    #expect(AppDelegate.overlayBatches(mixed) == [[0, 2], [3], [4]])
    // 字节数到上限另起一批
    let long = String(repeating: "word ", count: 200)  // 1000 字节
    #expect(AppDelegate.overlayBatches([request(long), request(long)]) == [[0], [1]])
    #expect(AppDelegate.splitBatch("译文一\n\n  译文二 \n", count: 2) == ["译文一", "译文二"])
    #expect(AppDelegate.splitBatch("译文一 译文二", count: 2) == nil)
  }

  /// 合批请求出错（第七轮体检 E18）：试过的服务里有一家被截断才逐段再请求一遍（逐段更短，补得回来；截断的不一定是最后
  /// 一家）；都是断网、密钥、服务报错就直接报，不白等两倍时间
  @Test func batchErrorsRetrySegmentsOnlyWhenTruncated() {
    #expect(AppDelegate.retriesSegments(after: [TranslateError.truncated]))
    #expect(AppDelegate.retriesSegments(after: [TranslateError.truncated, TranslateError.offline]))
    #expect(AppDelegate.retriesSegments(after: [URLError(.timedOut), TranslateError.truncated]))
    // 被审核拦下的多半只是其中一段
    #expect(AppDelegate.retriesSegments(after: [TranslateError.stopped]))
    #expect(AppDelegate.retriesSegments(after: [TranslateError.offline, TranslateError.refused]))
    #expect(!AppDelegate.retriesSegments(after: []))
    #expect(!AppDelegate.retriesSegments(after: [TranslateError.offline]))
    #expect(
      !AppDelegate.retriesSegments(after: [
        TranslateError.emptyResult, TranslateError.config("缺密钥"), URLError(.timedOut),
      ]))
  }

  /// 一批没成别的照留；一个都没成才报错，而且连着 limit 个没成就不往下试（断网时不一个个等）；取消照样往外抛
  @Test func oneFailedBatchKeepsTheRest() async throws {
    var done: [Int] = []
    let mixed = try await AppDelegate.toleratingFailures(4, limit: 2, finished: { done.append($0) })
    {
      index in
      if index == 1 { throw TranslateError.offline }
      return index
    }
    #expect(mixed == [0, nil, 2, 3])
    #expect(done == [1, 2, 3, 4])
    let tried = Mutex(0)
    await #expect(throws: TranslateError.self) {
      _ = try await AppDelegate.toleratingFailures(50, limit: 3) { _ -> Int in
        tried.withLock { $0 += 1 }
        throw TranslateError.offline
      }
    }
    #expect(tried.withLock { $0 } < 10)
    await #expect(throws: CancellationError.self) {
      _ = try await AppDelegate.toleratingFailures(2, limit: 2) { _ -> Int in
        throw CancellationError()
      }
    }
  }

  /// 流到一半：最后一行可能还没出完，不算；行数比段数多就是对不上，一行都不贴
  @Test func finishedLinesLeaveOutTheOneStillComing() {
    #expect(AppDelegate.finishedLines("第一段", of: 3).isEmpty)
    #expect(AppDelegate.finishedLines("第一段\n第二", of: 3) == ["第一段"])
    #expect(AppDelegate.finishedLines("第一段\n\n 第二段 \n", of: 3) == ["第一段", "第二段"])
    #expect(AppDelegate.finishedLines("一\n二\n三\n", of: 2).isEmpty)
  }

  /// 走一遍假网关（不联网）：行数对不上逐段翻时，一段报错只空着那一段，翻好的随时交出来
  @Test func oneFailedSegmentStaysAlone() async throws {
    let host = "s\(UUID().uuidString.prefix(8).lowercased()).kitty-gateway.test"
    FakeGateway.serve(
      host,
      [
        (200, #"{"data":"并成了一行"}"#), (200, #"{"data":"你好"}"#),
        (401, #"{"message":"bad key"}"#), (200, #"{"data":"再见"}"#),
      ])
    defer { FakeGateway.serve(host, nil) }
    var service = TranslateService.builtin(.deepl)
    service.usesDeepLX = true
    service.baseURL = "https://\(host)/translate"
    var arrived: [[Int: String]] = []
    let output = try await AppDelegate.translateBatch(
      ["Hello there", "Middle part", "Goodbye now"].map {
        TranslateRequest(text: $0, from: .en, to: .zhHans)
      }, services: [service]
    ) { arrived.append($0) }
    #expect(output.texts == ["你好", "", "再见"])
    #expect(output.service != nil)
    #expect(arrived.prefix(2) == [[0: "你好"], [2: "再见"]])
  }

  /// 边翻边贴：贴的时候又到了几段只再贴一遍，都到齐了不贴（最后那张马上来），finish 之后不再贴
  @Test func previewDrawsOneAtATime() async {
    var drawn: [[String]] = []
    let preview = OverlayPreview(count: 3) { texts in
      drawn.append(texts)
      try? await Task.sleep(for: .milliseconds(20))
    }
    preview.expected = 3
    preview.arrived([0: "一"])
    while drawn.isEmpty { await Task.yield() }
    preview.arrived([0: "一", 2: ""])  // 没有新的
    preview.arrived([1: "二"])
    preview.arrived([1: "贰"])
    try? await Task.sleep(for: .milliseconds(80))
    #expect(drawn == [["一", "", ""], ["一", "贰", ""]])
    preview.arrived([2: "三"])
    await preview.finish()
    #expect(drawn.count == 2)
  }

  // MARK: 打码（2026-12-30）

  /// 打码盖住的地方：识字用的那张里一个字的笔画都没有、别处一个像素不变；译文不排进去，原文跨着打码的段进卡片
  @Test func coveredTextIsNeitherReadNorDrawnOver() async throws {
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    let context = try #require(
      CGContext(
        data: nil, width: 600, height: 200, bitsPerComponent: 8, bytesPerRow: 0, space: space,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    context.setFillColor(CGColor(srgbRed: 1, green: 1, blue: 1, alpha: 1))
    context.fill(CGRect(x: 0, y: 0, width: 600, height: 200))
    context.setFillColor(CGColor(srgbRed: 0, green: 0, blue: 0, alpha: 1))
    context.fill(CGRect(x: 110, y: 90, width: 80, height: 10))
    context.fill(CGRect(x: 400, y: 90, width: 80, height: 10))
    let image = try #require(context.makeImage())
    let cover = CGRect(x: 100.5, y: 80.5, width: 100, height: 30)
    let masked = try Self.pixels(
      try #require(await ScreenshotOverlay.masked(image, covered: [cover])))
    for x in stride(from: 100, to: 201, by: 5) { #expect(masked(x, 95) == (255, 255, 255)) }
    #expect(masked(440, 95) == (0, 0, 0))
    #expect(await ScreenshotOverlay.masked(image, covered: []) === image)

    let size = CGSize(width: 600, height: 400)
    let short = segment(
      "短", box: CGRect(x: 20, y: 300, width: 60, height: 20), lineHeight: 20)
    let redacted = segment(
      "Name:", box: CGRect(x: 20, y: 200, width: 300, height: 20), lineHeight: 20)
    let below = CGRect(x: 100, y: 190, width: 200, height: 40)
    let right = CGRect(x: 200, y: 240, width: 390, height: 150)
    let result = ScreenshotOverlay.layout(
      segments: [short, redacted], translations: [english, "名字："], imageSize: size,
      covered: [below, right])
    #expect(result.leftovers.contains(1))
    for span in result.spans {
      #expect(!span.area.intersects(below) && !span.area.intersects(right))
    }
    // 只蹭到行框边上一两个像素的照常画
    let grazed = ScreenshotOverlay.layout(
      segments: [redacted], translations: ["名字："], imageSize: size,
      covered: [CGRect(x: 0, y: 218, width: 400, height: 30)])
    #expect(grazed.spans.count == 1)
  }

  /// 视图里的打码框 → 截下来那块图的像素（原点左下）；不在选区里的不给，跨出去的截到图里
  @Test func coversMapIntoTheCrop() {
    let view = CGSize(width: 1000, height: 800)
    let image = CGSize(width: 2000, height: 1600)
    let pixels = RegionSelector.pixelRect(
      CGRect(x: 300, y: 200, width: 400, height: 300), viewSize: view, imageSize: image)
    let map = {
      RegionSelector.cropRect($0, in: pixels, viewSize: view, imageSize: image)
    }
    #expect(
      map(CGRect(x: 350, y: 250, width: 50, height: 20))
        == CGRect(x: 100, y: 100, width: 100, height: 40))
    #expect(
      map(CGRect(x: 200, y: 100, width: 150, height: 150))
        == CGRect(x: 0, y: 0, width: 100, height: 100))
    #expect(map(CGRect(x: 0, y: 0, width: 50, height: 50)) == nil)
    // 倒过来：图里的一段在视图的哪儿
    #expect(
      RegionSelector.viewRect(
        CGRect(x: 100, y: 100, width: 100, height: 40), in: pixels, viewSize: view,
        imageSize: image) == CGRect(x: 350, y: 250, width: 50, height: 20))
  }

  // MARK: 不变式（2026-11-08 独立复查：按方向筛障碍会漏掉跨过本段边的，随机版面里两段译文叠过 14 次）

  /// 排出来的每段：译文占的地方在图里、互不相交、不碰别的段的原文；每段不是画了就是进了卡片
  private static func checkInvariants(
    _ result: (spans: [ScreenshotOverlay.Span], leftovers: [Int]),
    _ segments: [ScreenshotOverlay.Segment], _ size: CGSize,
    sourceLocation: SourceLocation = #_sourceLocation
  ) {
    let bounds = CGRect(origin: .zero, size: size).insetBy(dx: -0.5, dy: -0.5)
    for (i, span) in result.spans.enumerated() {
      #expect(bounds.contains(span.area), "\(span.area) 出了图", sourceLocation: sourceLocation)
      let probe = span.area.insetBy(dx: 0.5, dy: 0.5)
      for other in segments where other.box != span.source {
        #expect(
          !other.box.intersects(probe), "\(span.area) 压到了 \(other.box)",
          sourceLocation: sourceLocation)
      }
      for later in result.spans.dropFirst(i + 1) {
        #expect(
          !later.area.intersects(probe), "\(span.area) 和 \(later.area) 叠在一起",
          sourceLocation: sourceLocation)
      }
    }
    #expect(
      result.spans.count + result.leftovers.count == segments.count, sourceLocation: sourceLocation)
  }

  /// 独立复查复现过的两种叠字：栏缝只有 8 像素的两栏（右栏先排、往下借）；错开的阶梯（上一段用空白排、跨过了右下那段的顶边）
  @Test func reviewerOverlapCasesStayApart() {
    let long =
      "Change the default value of the recognition element to off, and keep the original color for verification."
    let narrow = [
      segment("右栏", box: CGRect(x: 600, y: 250, width: 200, height: 30), lineHeight: 30),
      segment("左栏", box: CGRect(x: 100, y: 150, width: 492, height: 30), lineHeight: 30),
    ]
    Self.checkInvariants(
      ScreenshotOverlay.layout(
        segments: narrow, translations: [long, long], imageSize: CGSize(width: 1000, height: 400),
        pixelsPerPoint: 2), narrow, CGSize(width: 1000, height: 400))
    let stairs = [
      segment("上面一段", box: CGRect(x: 40, y: 200, width: 300, height: 30), lineHeight: 30),
      segment("右下", box: CGRect(x: 360, y: 174, width: 120, height: 24), lineHeight: 24),
      segment(
        "再右边", box: CGRect(x: 490, y: 150, width: 300, height: 48), lineHeight: 24, lineCount: 2),
      segment("下面", box: CGRect(x: 360, y: 120, width: 120, height: 24), lineHeight: 24),
    ]
    Self.checkInvariants(
      ScreenshotOverlay.layout(
        segments: stairs, translations: Array(repeating: long, count: 4),
        imageSize: CGSize(width: 800, height: 260), pixelsPerPoint: 2), stairs,
      CGSize(width: 800, height: 260))
  }

  /// 两组固定随机版面：中文译英文沿用原路径，英文译中文验证校准字号后的边界；覆盖 1x 和 Retina。
  @Test(arguments: [false, true]) func randomLayoutsKeepTheInvariants(chinese: Bool) {
    var random = SplitMix(seed: 2026_1108)
    let words = "the quick brown fox jumps over lazy dog recognition element default value color"
      .split(separator: " ").map(String.init)
    for _ in 0..<400 {
      let size = CGSize(
        width: CGFloat(Int.random(in: 300...1400, using: &random)),
        height: CGFloat(Int.random(in: 60...500, using: &random)))
      var segments: [ScreenshotOverlay.Segment] = []
      for _ in 0..<Int.random(in: 1...6, using: &random) {
        let lineHeight = CGFloat(Int.random(in: 14...44, using: &random))
        let lines = Int.random(in: 1...3, using: &random)
        let height = lineHeight * CGFloat(lines)
        let width = CGFloat(Int.random(in: 30...500, using: &random))
        guard size.width > width + 2, size.height > height + 2 else { continue }
        let box = CGRect(
          x: CGFloat(Int.random(in: 1...Int(size.width - width - 1), using: &random)),
          y: CGFloat(Int.random(in: 1...Int(size.height - height - 1), using: &random)),
          width: width, height: height)
        guard !segments.contains(where: { $0.box.insetBy(dx: -2, dy: -2).intersects(box) }) else {
          continue
        }
        segments.append(
          segment(
            chinese ? "A source paragraph" : "一段原文", box: box, lineHeight: lineHeight,
            lineCount: lines))
      }
      let translations = segments.map { _ in
        if chinese {
          return String(
            repeating: "这是一段用于检查译文边界的文字。", count: Int.random(in: 1...12, using: &random))
        }
        return (0..<Int.random(in: 1...24, using: &random)).map { _ in
          words[Int.random(in: 0..<words.count, using: &random)]
        }.joined(separator: " ")
      }
      let pixelsPerPoint: CGFloat = Bool.random(using: &random) ? 2 : 1
      let result = ScreenshotOverlay.layout(
        segments: segments, translations: translations, imageSize: size,
        pixelsPerPoint: pixelsPerPoint)
      Self.checkInvariants(result, segments, size)
      for span in result.spans {
        // 字号：不小于 10 pt，除非原文本来就更小（基准不缩）
        #expect(span.fontSize >= 10 * pixelsPerPoint - 0.01 || span.scale >= 0.999)
      }
    }
  }

  /// 图上留原文的段（这里是纯符号段）一个像素都不动：右上方贴着的一条，正好在左边那段放宽的译文上方、去字的边扩得到的地方
  @Test func renderLeavesKeptParagraphsUntouched() async throws {
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    let context = try #require(
      CGContext(
        data: nil, width: 400, height: 80, bitsPerComponent: 8, bytesPerRow: 0, space: space,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    context.setFillColor(CGColor(srgbRed: 1, green: 1, blue: 1, alpha: 1))
    context.fill(CGRect(x: 0, y: 0, width: 400, height: 80))
    context.setFillColor(CGColor(srgbRed: 0.1, green: 0.1, blue: 0.1, alpha: 1))
    context.fill(CGRect(x: 230, y: 62, width: 40, height: 10))
    let image = try #require(context.makeImage())
    let outcome = await ScreenshotOverlay.render(
      image,
      segments: [
        segment("一行原文", box: CGRect(x: 20, y: 40, width: 200, height: 20), lineHeight: 20),
        segment("★★★", box: CGRect(x: 230, y: 62, width: 40, height: 10), lineHeight: 10),
      ], translations: ["The translated line is longer and wraps onto a second", "★★★"])
    let composed = try #require(outcome.image)
    let pixels = try Self.pixels(composed)
    for (x, y) in [(232, 62), (250, 63), (268, 64), (250, 70)] {
      #expect(pixels(x, y) == (26, 26, 26), "(\(x), \(y)) 是 \(pixels(x, y))")
    }
  }
}

/// 单测用的可重放随机数（SplitMix64）：同一个种子每次出同样的版面
private struct SplitMix: RandomNumberGenerator {
  var state: UInt64
  init(seed: UInt64) { state = seed }
  mutating func next() -> UInt64 {
    state &+= 0x9E37_79B9_7F4A_7C15
    var z = state
    z = (z ^ (z >> 30)) &* 0xBF58_476D_1CE4_E5B9
    z = (z ^ (z >> 27)) &* 0x94D0_49BB_1331_11EB
    return z ^ (z >> 31)
  }
}
