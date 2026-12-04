// 截图翻译多场景测试集：覆盖水平过滤栏、带图标的侧边栏菜单、大标题+灰副标题列表、设置双栏与真实截图批测。
import CoreGraphics
import CoreText
import Foundation
import ImageIO
import Testing

@testable import KittyTools

struct ScreenshotLayoutBenchmarkTests {
  private func makeContext(width: Int, height: Int, background: (CGFloat, CGFloat, CGFloat))
    throws -> CGContext
  {
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    let ctx = try #require(
      CGContext(
        data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0, space: space,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    ctx.setFillColor(
      CGColor(srgbRed: background.0, green: background.1, blue: background.2, alpha: 1))
    ctx.fill(CGRect(x: 0, y: 0, width: width, height: height))
    return ctx
  }

  private func drawText(
    _ text: String, at point: CGPoint, size: CGFloat, bold: Bool = false,
    color: (CGFloat, CGFloat, CGFloat), in ctx: CGContext
  ) {
    let base =
      CTFontCreateUIFontForLanguage(.system, size, nil)
      ?? CTFontCreateWithName("Helvetica" as CFString, size, nil)
    let font =
      bold
      ? (CTFontCreateCopyWithSymbolicTraits(base, 0, nil, .traitBold, .traitBold) ?? base) : base
    let str = NSAttributedString(
      string: text,
      attributes: [
        NSAttributedString.Key(kCTFontAttributeName as String): font,
        NSAttributedString.Key(kCTForegroundColorAttributeName as String): CGColor(
          srgbRed: color.0, green: color.1, blue: color.2, alpha: 1),
      ])
    ctx.textPosition = point
    CTLineDraw(CTLineCreateWithAttributedString(str), ctx)
  }

  private func savePNG(_ image: CGImage, to url: URL) throws {
    let dest = try #require(
      CGImageDestinationCreateWithURL(url as CFURL, "public.png" as CFString, 1, nil))
    CGImageDestinationAddImage(dest, image, nil)
    #expect(CGImageDestinationFinalize(dest))
  }

  private func countPixels(
    in image: CGImage, rect: CGRect, matching: (UInt8, UInt8, UInt8) -> Bool
  ) -> Int {
    guard let space = CGColorSpace(name: CGColorSpace.sRGB),
      let ctx = CGContext(
        data: nil, width: image.width, height: image.height, bitsPerComponent: 8, bytesPerRow: 0,
        space: space, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue),
      let data = ctx.data
    else { return 0 }
    ctx.draw(image, in: CGRect(x: 0, y: 0, width: image.width, height: image.height))
    let ptr = data.assumingMemoryBound(to: UInt8.self)
    let x0 = max(0, Int(rect.minX))
    let x1 = min(image.width, Int(rect.maxX))
    let y0 = max(0, Int(rect.minY))
    let y1 = min(image.height, Int(rect.maxY))
    var count = 0
    for y in y0..<y1 {
      let row = (image.height - 1 - y) * ctx.bytesPerRow
      for x in x0..<x1 {
        let o = row + x * 4
        if matching(ptr[o], ptr[o + 1], ptr[o + 2]) { count += 1 }
      }
    }
    return count
  }

  /// 场景 1：GitHub PR 列表（水平下拉栏 + 绿色图标 + 白色标题 + 灰色副标题 + 分隔线）
  @Test func githubPRListSeparatesToolbarTitlesMetaAndProtectsIcons() async throws {
    let ctx = try makeContext(width: 1024, height: 320, background: (13 / 255, 17 / 255, 23 / 255))
    // 顶栏过滤项（带小三角）
    let filters = [("Author", 540.0), ("Label", 650.0), ("Projects", 755.0), ("Milestones", 885.0)]
    for (title, x) in filters {
      drawText(
        title, at: CGPoint(x: x, y: 288), size: 16, color: (139 / 255, 148 / 255, 158 / 255),
        in: ctx)
      // 下拉三角
      ctx.setFillColor(CGColor(srgbRed: 139 / 255, green: 148 / 255, blue: 158 / 255, alpha: 1))
      ctx.move(to: CGPoint(x: x + CGFloat(title.count) * 9.5 + 14, y: 297))
      ctx.addLine(to: CGPoint(x: x + CGFloat(title.count) * 9.5 + 22, y: 297))
      ctx.addLine(to: CGPoint(x: x + CGFloat(title.count) * 9.5 + 18, y: 292))
      ctx.fillPath()
    }
    // 三条 PR（左侧绿色图标 + 白色大标题 + 灰色小副标题 + 分隔线）
    let items: [(CGFloat, String, String)] = [
      (
        232, "FIX: Coalesce startup pruning across sessions",
        "#86 · sleepinginsummer opened 17 hours ago"
      ),
      (
        156, "fix: inherit the file's line endings in insert and replace",
        "#85 · mystery4f opened yesterday"
      ),
      (
        80, "FIX: Refresh codemode tool definitions on input, before the system prompt is built",
        "#84 · chrisgoddard opened 4 days ago"
      ),
    ]
    let iconRects: [CGRect] = items.map { CGRect(x: 56, y: $0.0 - 2, width: 16, height: 18) }
    for (y, title, meta) in items {
      // 分隔线
      ctx.setFillColor(CGColor(srgbRed: 48 / 255, green: 54 / 255, blue: 61 / 255, alpha: 1))
      ctx.fill(CGRect(x: 36, y: y + 34, width: 960, height: 1))
      // 绿色 PR 图标
      ctx.setStrokeColor(CGColor(srgbRed: 63 / 255, green: 185 / 255, blue: 80 / 255, alpha: 1))
      ctx.setLineWidth(2.2)
      ctx.strokeEllipse(in: CGRect(x: 58, y: y + 8, width: 5, height: 5))
      ctx.strokeEllipse(in: CGRect(x: 66, y: y, width: 5, height: 5))
      ctx.move(to: CGPoint(x: 60.5, y: y + 8))
      ctx.addLine(to: CGPoint(x: 60.5, y: y - 1))
      ctx.strokePath()
      drawText(
        title, at: CGPoint(x: 84, y: y), size: 18, bold: true,
        color: (230 / 255, 237 / 255, 243 / 255), in: ctx)
      drawText(
        meta, at: CGPoint(x: 84, y: y - 24), size: 13, color: (139 / 255, 148 / 255, 158 / 255),
        in: ctx)
    }
    let source = try #require(ctx.makeImage())
    let lines = try #require(await OCR.recognizeLines(in: source, droppingIcons: true))
    let segments = await ScreenshotOverlay.prepareSegments(of: lines, in: source)
    // 4 个过滤项 + 3 个标题 + 3 个副标题 = 至少 10 段（标题绝不能吞掉副标题，过滤项绝不能粘成一段）
    #expect(segments.count >= 10)
    #expect(!segments.contains { $0.text.contains("Author") && $0.text.contains("Label") })
    #expect(!segments.contains { $0.text.contains("Refresh codemode") && $0.text.contains("#84") })

    let translations = segments.map { seg -> String in
      switch seg.text {
      case let s where s.contains("Author"): return "作者"
      case let s where s.contains("Label"): return "标签"
      case let s where s.contains("Projects"): return "项目"
      case let s where s.contains("Milestones"): return "里程碑"
      case let s where s.contains("Coalesce"): return "修复：跨会话合并启动修剪"
      case let s where s.contains("#86"): return "#86 · sleepinginsummer 17小时前创建"
      case let s where s.contains("inherit"): return "修复：在插入和替换中继承文件的行尾符"
      case let s where s.contains("#85"): return "#85 · mystery4f 昨天创建"
      case let s where s.contains("Refresh"): return "修复：在系统提示构建之前，刷新 codemode 工具定义"
      case let s where s.contains("#84"): return "#84 · chrisgoddard 4天前打开"
      default: return seg.text
      }
    }
    let outcome = await ScreenshotOverlay.render(
      source, segments: segments, translations: translations, pixelsPerPoint: 2)
    let rendered = try #require(outcome.image)
    // 三个绿色 PR 图标必须保留绿色像素（没有被抹掉）
    for rect in iconRects {
      let greenBefore = countPixels(in: source, rect: rect) { r, g, b in
        g > 120 && g > r + 40 && g > b + 30
      }
      let greenAfter = countPixels(in: rendered, rect: rect) { r, g, b in
        g > 120 && g > r + 40 && g > b + 30
      }
      #expect(greenAfter >= greenBefore * 7 / 10)
    }
  }

  /// 场景 2：GitHub 侧边栏（选中高亮贴右边缘 + 连续等宽带图标菜单项 + 分隔线）
  @Test func githubSidebarKeepsEveryMenuItemSeparateAndProtectsIcons() async throws {
    let ctx = try makeContext(width: 352, height: 620, background: (13 / 255, 17 / 255, 23 / 255))
    // 顶项选中高亮条贴右边
    ctx.setFillColor(CGColor(srgbRed: 31 / 255, green: 36 / 255, blue: 44 / 255, alpha: 1))
    ctx.fill(CGRect(x: 18, y: 544, width: 334, height: 56))
    let items: [(CGFloat, String)] = [
      (562, "Pull requests"),
      (498, "Authored by me"),
      (434, "Assigned to me"),
      (370, "Involves me"),
      (306, "Review requests"),
      (178, "Milestones"),
      (114, "Labels"),
      (50, "Stacks"),
    ]
    // 中间分隔线
    ctx.setFillColor(CGColor(srgbRed: 48 / 255, green: 54 / 255, blue: 61 / 255, alpha: 1))
    ctx.fill(CGRect(x: 0, y: 248, width: 352, height: 2))
    let iconRects: [CGRect] = items.map { CGRect(x: 34, y: $0.0 - 2, width: 28, height: 28) }
    for (y, title) in items {
      // 左侧灰色图标
      ctx.setStrokeColor(CGColor(srgbRed: 139 / 255, green: 148 / 255, blue: 158 / 255, alpha: 1))
      ctx.setLineWidth(2.5)
      ctx.stroke(CGRect(x: 38, y: y + 2, width: 20, height: 18))
      drawText(
        title, at: CGPoint(x: 82, y: y), size: 24, color: (230 / 255, 237 / 255, 243 / 255), in: ctx
      )
    }
    let source = try #require(ctx.makeImage())
    let lines = try #require(await OCR.recognizeLines(in: source, droppingIcons: true))
    let segments = await ScreenshotOverlay.prepareSegments(of: lines, in: source)
    // 8 个菜单项必须全部分开，绝不能把前 4 个合并成一段
    #expect(segments.count == 8)
    #expect(
      !segments.contains { $0.text.contains("Pull requests") && $0.text.contains("Authored") })

    let map = ["拉取请求", "由我创建", "分配给我", "涉及我", "审查请求", "里程碑", "标签", "堆栈"]
    let translations = segments.enumerated().map {
      $0.offset < map.count ? map[$0.offset] : $0.element.text
    }
    let layout = ScreenshotOverlay.layout(
      segments: segments, translations: translations,
      imageSize: CGSize(width: source.width, height: source.height), pixelsPerPoint: 2)
    #expect(layout.leftovers.isEmpty)
    #expect(layout.spans.count == 8)
    // 字号应克制在合理范围内（原 24px 英文，中文字号约 17~27px，不再暴涨到 40px）
    for span in layout.spans {
      #expect(span.fontSize >= 17)
      #expect(span.fontSize <= 29)
    }
    let outcome = await ScreenshotOverlay.render(
      source, segments: segments, translations: translations, pixelsPerPoint: 2)
    let rendered = try #require(outcome.image)
    for rect in iconRects {
      let before = countPixels(in: source, rect: rect) { r, g, b in r > 80 && g > 80 && b > 80 }
      let after = countPixels(in: rendered, rect: rect) { r, g, b in r > 80 && g > 80 && b > 80 }
      #expect(after >= before * 7 / 10)
    }
  }

  /// 场景 3：正文里的数字和短词不能当图标、角标剥掉（PR #69 修正：原来「instead of 3」「macOS 15」的数字、
  /// 「40% faster」的 40%、左对齐那列里「We will」的 We 都被剥了，原文少字、译文跟着少）；有胶囊底的角标照旧剥出来留在图上
  @Test func numbersAndShortWordsStayInTheText() async throws {
    let ctx = try makeContext(width: 760, height: 360, background: (1, 1, 1))
    let ink: (CGFloat, CGFloat, CGFloat) = (0.1, 0.1, 0.1)
    let rows = [
      "Upgrade to macOS 15", "Send renewal reminders 7 days ahead instead of 3",
      "We will release the redesigned flow next week.", "40% faster setup for new users.",
    ]
    for (index, row) in rows.enumerated() {
      drawText(row, at: CGPoint(x: 40, y: 310 - CGFloat(index) * 52), size: 26, color: ink, in: ctx)
    }
    // 计数胶囊：灰底圆角里一个 0
    drawText("Needs your review", at: CGPoint(x: 40, y: 82), size: 26, color: ink, in: ctx)
    ctx.setFillColor(CGColor(srgbRed: 0.84, green: 0.86, blue: 0.88, alpha: 1))
    ctx.addPath(
      CGPath(
        roundedRect: CGRect(x: 300, y: 74, width: 40, height: 34), cornerWidth: 17,
        cornerHeight: 17, transform: nil))
    ctx.fillPath()
    drawText("0", at: CGPoint(x: 312, y: 82), size: 26, color: ink, in: ctx)
    let source = try #require(ctx.makeImage())
    let lines = try #require(await OCR.recognizeLines(in: source, droppingIcons: true))
    let texts = await ScreenshotOverlay.prepareSegments(of: lines, in: source).map(\.text)
    let joined = texts.joined(separator: " | ")
    for kept in ["macOS 15", "instead of 3", "We will", "40%"] {
      #expect(joined.contains(kept), "\(kept) 不该被剥掉：\(joined)")
    }
    #expect(texts.contains { $0.hasSuffix("Needs your review") }, "胶囊里的 0 该剥出来：\(joined)")
  }

  /// 真实图片批测入口（按需）：xcodebuild 加 TEST_RUNNER_KITTY_BENCHMARK_OUT=<输出目录>
  /// TEST_RUNNER_KITTY_BENCHMARK_INPUTS=<a.png:b.png>，对真实截图跑一遍 OCR + 分段 + 渲染并输出对照图
  @Test func realScreenshotsBenchmarkWhenRequested() async throws {
    guard let outPath = ProcessInfo.processInfo.environment["KITTY_BENCHMARK_OUT"],
      let inputsRaw = ProcessInfo.processInfo.environment["KITTY_BENCHMARK_INPUTS"]
    else { return }
    let outDir = URL(fileURLWithPath: outPath, isDirectory: true)
    try FileManager.default.createDirectory(at: outDir, withIntermediateDirectories: true)
    let paths = inputsRaw.split(separator: ":").map(String.init)
    var report = ""
    for path in paths {
      let url = URL(fileURLWithPath: path)
      guard let src = CGImageSourceCreateWithURL(url as CFURL, nil),
        let image = CGImageSourceCreateImageAtIndex(src, 0, nil)
      else { continue }
      let lines = try #require(await OCR.recognizeLines(in: image, droppingIcons: true))
      let segments = await ScreenshotOverlay.prepareSegments(of: lines, in: image)
      let translations = segments.map { mockChineseTranslation($0.text) }
      let layout = ScreenshotOverlay.layout(
        segments: segments, translations: translations,
        imageSize: CGSize(width: image.width, height: image.height), pixelsPerPoint: 2)
      let outcome = await ScreenshotOverlay.render(
        image, segments: segments, translations: translations, pixelsPerPoint: 2)
      report += "=== \(url.lastPathComponent) (\(image.width)x\(image.height)) ===\n"
      report +=
        "lines=\(lines.count) segments=\(segments.count) spans=\(layout.spans.count) leftovers=\(layout.leftovers.count)\n"
      for (i, seg) in segments.enumerated() {
        let span = layout.spans.first { $0.source == seg.box }
        let fs = span.map { String(format: "%.1f", $0.fontSize) } ?? "LEFT"
        report += String(
          format: "  [%02d] (x=%.0f..%.0f y=%.0f..%.0f h=%.1f inkH=%@) fs=%@ \"%@\" -> \"%@\"\n",
          i, seg.box.minX, seg.box.maxX, seg.box.minY, seg.box.maxY, seg.lineHeight,
          seg.inkHeight.map { String(format: "%.1f", $0) } ?? "-", fs, seg.text, translations[i])
      }
      if let rendered = outcome.image {
        let stem = url.deletingPathExtension().lastPathComponent
        try savePNG(rendered, to: outDir.appendingPathComponent("\(stem)_translated.png"))
      }
    }
    try report.write(
      to: outDir.appendingPathComponent("report.txt"), atomically: true, encoding: .utf8)
  }

  private func mockChineseTranslation(_ source: String) -> String {
    let exact: [String: String] = [
      "Open": "开放",
      "Closed": "关闭",
      "Closed 19": "关闭 19",
      "Author": "作者",
      "Label": "标签",
      "Projects": "项目",
      "Milestones": "里程碑",
      "Reviews": "评审",
      "Assignees": "分配者",
      "Pull requests": "拉取请求",
      "Authored by me": "由我创建",
      "Assigned to me": "分配给我",
      "Involves me": "涉及我",
      "Review requests": "审查请求",
      "Labels": "标签",
      "Stacks": "堆栈",
    ]
    if let hit = exact[source] { return hit }
    if source.contains("Coalesce startup") { return "修复：跨会话合并启动修剪" }
    if source.contains("#86") { return "#86 · sleepinginsummer 17小时前创建" }
    if source.contains("line endings") { return "修复：在插入和替换中继承文件的行尾符" }
    if source.contains("#85") { return "#85 · mystery4f 昨天创建" }
    if source.contains("Refresh codemode") { return "修复：在系统提示构建之前，刷新 codemode 工具定义" }
    if source.contains("#84") { return "#84 · chrisgoddard 4天前打开" }
    // 通用英文兜底：按词数生成等长感中文，便于仓库英文界面截图做排版压力测试
    let words = source.split(whereSeparator: \.isWhitespace).count
    if words <= 2 { return "测试项" }
    return String(repeating: "界面译文测试内容", count: max(1, (words + 2) / 3))
  }
}
