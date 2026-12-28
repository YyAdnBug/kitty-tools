import AppKit
import Carbon.HIToolbox
import Testing

@testable import KittyTools

// 标注待在框里（2026-12-28 用户反馈「截图的工具会超出框选容器」）：屏上看见的标注和拷贝出来的一样，伸出选区的那截不画；
// 新画的框类、线类贴着选区边停住，画笔照手走只裁画面；已有的标注不因选区变小改样子，挪、改大小后还够得着；
// 长图 / 历史的标注窗口（ScrollCanvas）同一套，范围是整张图或裁剪框。
// 事件用 SelectionInteractionTests 的屏外窗口合成；画面照截图自检的办法渲真的图层（layer.render），
// 有标注和没标注各渲一遍、数哪些像素不一样。
@MainActor @Suite(.serialized)
struct AnnotationInSelectionTests {
  typealias Harness = SelectionInteractionTests.Harness

  static let area = CGRect(x: 200, y: 150, width: 600, height: 400)

  /// 斜条纹底（打码、荧光笔、聚光灯在纯色上看不出来）
  private static func stripes(_ width: Int, _ height: Int) -> CGImage {
    let context = CGContext(
      data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
      space: CGColorSpace(name: CGColorSpace.sRGB)!,
      bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
    context.setFillColor(CGColor(red: 0.75, green: 0.85, blue: 0.95, alpha: 1))
    context.fill(CGRect(x: 0, y: 0, width: width, height: height))
    context.setStrokeColor(CGColor(red: 0.2, green: 0.3, blue: 0.4, alpha: 1))
    context.setLineWidth(3)
    for x in stride(from: -height, to: width, by: 9) {
      context.move(to: CGPoint(x: x, y: 0))
      context.addLine(to: CGPoint(x: x + height, y: height))
    }
    context.strokePath()
    return context.makeImage()!
  }

  /// 保持原色：选区外没有压暗，漏出去的标注是原样的
  private func harness(_ tool: Annotation.Tool? = nil, selection: CGRect = area) -> Harness {
    let h = Harness(image: Self.stripes(1200, 800), keepsColors: true)
    h.view.selection = selection
    h.view.isAdjusting = true
    h.view.tool = tool
    h.view.style = Annotation.Style(color: .red, weight: .medium)
    return h
  }

  private func pixels(of view: NSView) throws -> [UInt32] {
    let window = try #require(view.window)
    window.orderFront(nil)  // 在屏外；不排进窗口列表图层不画
    defer { window.orderOut(nil) }
    window.displayIfNeeded()
    CATransaction.flush()
    let (width, height) = (Int(view.bounds.width), Int(view.bounds.height))
    var pixels = [UInt32](repeating: 0, count: width * height)
    try pixels.withUnsafeMutableBytes { buffer in
      let context = try #require(
        CGContext(
          data: buffer.baseAddress, width: width, height: height, bitsPerComponent: 8,
          bytesPerRow: width * 4, space: CGColorSpace(name: CGColorSpace.sRGB)!,
          bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
      try #require(view.layer).render(in: context)
    }
    return pixels
  }

  /// 标注的画面占了哪些像素（视图坐标）：有标注、没标注各渲一遍，不一样的那些；选中框、手柄不算（先取消选中）
  private func ink(_ h: Harness) throws -> [CGPoint] {
    let (kept, selected, tool) = (h.view.annotations, h.view.selectedAnnotation, h.view.tool)
    h.view.selectedAnnotation = nil
    h.view.tool = nil  // 样式托盘不出来
    let with = try pixels(of: h.view)
    h.view.annotations = []
    let without = try pixels(of: h.view)
    h.view.annotations = kept
    h.view.selectedAnnotation = selected
    h.view.tool = tool
    return Self.changed(with, without, in: h.view.bounds)
  }

  private static func changed(_ a: [UInt32], _ b: [UInt32], in bounds: CGRect) -> [CGPoint] {
    let (width, height) = (Int(bounds.width), Int(bounds.height))
    return a.indices.filter { a[$0] != b[$0] }.map {
      CGPoint(x: Double($0 % width) + 0.5, y: Double(height - 1 - $0 / width) + 0.5)
    }
  }

  // MARK: 画的时候

  /// 每种工具从框里拖到框外（左下角外面）：拖着时、松手后，框里有它、框外一个像素都没有
  @Test(arguments: [
    Annotation.Tool.rectangle, .ellipse, .arrow, .line, .pen, .highlighter, .mosaic, .spotlight,
  ])
  func drawingPastTheEdgeStaysInside(_ tool: Annotation.Tool) throws {
    let h = harness(tool)
    h.begin(CGPoint(x: 400, y: 300), to: CGPoint(x: 80, y: 40))
    let dragging = try pixels(of: h.view)
    let canvas = try #require(h.view.annotationCanvas)
    let drafts = canvas.annotations
    #expect(drafts.count == 1)
    canvas.annotations = []
    let empty = try pixels(of: h.view)
    canvas.annotations = drafts
    #expect(
      Self.changed(dragging, empty, in: h.view.bounds).allSatisfy(Self.area.contains))
    h.release(CGPoint(x: 80, y: 40))
    #expect(h.view.annotations.count == 1)
    let ink = try ink(h)
    #expect(ink.count > 200)
    #expect(ink.filter { !Self.area.contains($0) }.count == 0)
  }

  /// 矩形贴着边停住（线是整条的），⇧ 还是正方形、⌥ 以起点为中心两边一起停；箭头的 45° 线缩短、角度不变；画笔照手走
  @Test func drawnShapesStopAtTheEdge() throws {
    let start = CGPoint(x: 400, y: 300)
    let far = CGPoint(x: 80, y: 40)
    func drawn(_ tool: Annotation.Tool, _ flags: NSEvent.ModifierFlags = []) throws
      -> Annotation.Shape
    {
      let h = harness(tool)
      h.drag(start, far, flags: flags)
      return try #require(h.view.annotations.first).shape
    }
    // 线宽 4：让 2
    #expect(try drawn(.rectangle) == .rectangle(CGRect(x: 202, y: 152, width: 198, height: 148)))
    #expect(try drawn(.mosaic) == .mosaic(CGRect(x: 200, y: 150, width: 200, height: 150)))
    #expect(
      try drawn(.ellipse, .shift) == .ellipse(CGRect(x: 252, y: 152, width: 148, height: 148)))
    #expect(
      try drawn(.rectangle, .option) == .rectangle(CGRect(x: 202, y: 152, width: 396, height: 296)))
    #expect(try drawn(.line) == .line(from: start, to: CGPoint(x: 202, y: 152)))
    guard case .arrow(_, let tip, _) = try drawn(.arrow, .shift) else {
      Issue.record("不是箭头")
      return
    }
    #expect(abs(tip.y - 152) < 0.01 && abs(tip.x - 252) < 0.01)
    guard case .pen(let points) = try drawn(.pen) else {
      Issue.record("不是画笔")
      return
    }
    #expect(points.last == far)
  }

  /// 序号点在边上：整个圆挪进来
  @Test func counterNearTheEdgeIsWhole() throws {
    let h = harness(.counter)
    h.drag(CGPoint(x: 212, y: 538), CGPoint(x: 212, y: 538))
    let counter = try #require(h.view.annotations.first)
    #expect(Self.area.contains(counter.bounds))
    #expect(h.view.selectedAnnotation == counter.id)
  }

  // MARK: 已有的

  private var overhanging: [Annotation] {
    let style = Annotation.Style(color: .red, weight: .large)
    return [
      Annotation(shape: .rectangle(CGRect(x: 120, y: 200, width: 300, height: 100)), style: style),
      Annotation(
        shape: .text("伸到框外的一行长长的字", origin: CGPoint(x: 700, y: 400)), style: style),
      Annotation(shape: .counter(1, center: CGPoint(x: 500, y: 548)), style: style),
      Annotation(shape: .mosaic(CGRect(x: 600, y: 100, width: 90, height: 120)), style: style),
    ]
  }

  /// 伸出选区的那截不画；选区拖小了标注不改，拖回来画面一点不少（标注层没画过的那截补得出来）
  @Test func inkFollowsTheSelection() throws {
    let h = harness(selection: CGRect(x: 40, y: 40, width: 1100, height: 700))
    h.view.annotations = overhanging
    let whole = try ink(h)
    h.view.selection = Self.area
    h.view.annotations = []
    h.view.annotations = overhanging  // 在小选区里重新画的
    let list = h.view.annotations
    let small = try ink(h)
    #expect(small.count < whole.count && small.allSatisfy(Self.area.contains))
    h.view.selection = CGRect(x: 40, y: 40, width: 1100, height: 700)
    #expect(h.view.annotations == list)
    #expect(try ink(h).count == whole.count)
  }

  /// 拖选区、挪选区时标注层不重画（裁在外面的框上）：大块的重画在 5K 屏上一步几十毫秒
  @Test func draggingTheSelectionRedrawsNoInk() throws {
    let h = harness()
    h.view.annotations = overhanging
    _ = try pixels(of: h.view)
    let canvas = try #require(h.view.annotationCanvas)
    #expect(!canvas.needsDisplay)
    h.drag(CGPoint(x: 800, y: 350), CGPoint(x: 640, y: 350))
    h.drag(CGPoint(x: 560, y: 480), CGPoint(x: 500, y: 440))
    #expect(h.view.selection == CGRect(x: 140, y: 110, width: 440, height: 400))
    #expect(!canvas.needsDisplay)
  }

  /// 圆角的选区：角上那一点也裁掉，和拷贝出来的圆角图一样
  @Test func roundedCornersClipInk() throws {
    let h = harness()
    h.styles.set(40.0, forKey: Prefs.screenshotCornerRadius)
    h.view.annotations = [
      Annotation(
        shape: .rectangle(Self.area),
        style: Annotation.Style(color: .red, weight: .large, option: 1))
    ]
    h.view.refresh()
    let ink = try ink(h)
    #expect(ink.count > 200_000)
    let corner = CGRect(x: Self.area.minX, y: Self.area.minY, width: 6, height: 6)
    #expect(!ink.contains(where: corner.contains))
  }

  /// 框外看不见的标注不挡着在框外重新框；选中的那条伸在外面时抓得住手柄、拖得回来，一按住不会先跳
  @Test func hiddenInkDoesNotCatchTheMouse() throws {
    let box = CGRect(x: 120, y: 200, width: 300, height: 100)
    let style = Annotation.Style(color: .red, weight: .medium)
    var h = harness()
    h.view.annotations = [Annotation(shape: .rectangle(box), style: style)]
    h.drag(CGPoint(x: 120, y: 250), CGPoint(x: 60, y: 60))
    #expect(h.view.selection == CGRect(x: 60, y: 60, width: 60, height: 190))
    #expect(h.view.annotations.first?.shape == .rectangle(box))

    h = harness()
    h.view.annotations = [Annotation(shape: .rectangle(box), style: style)]
    h.view.selectedAnnotation = h.view.annotations[0].id
    h.begin(CGPoint(x: 120, y: 250), to: CGPoint(x: 124, y: 250))
    #expect(
      h.view.annotations.first?.shape
        == .rectangle(CGRect(x: 124, y: 200, width: 296, height: 100)))
    h.release(CGPoint(x: 124, y: 250))
    // 更往外拖不出去；往回拖进来
    h.drag(CGPoint(x: 124, y: 250), CGPoint(x: 20, y: 250))
    #expect(
      h.view.annotations.first?.shape
        == .rectangle(CGRect(x: 124, y: 200, width: 296, height: 100)))
    h.drag(CGPoint(x: 124, y: 250), CGPoint(x: 300, y: 250))
    #expect(
      h.view.annotations.first?.shape
        == .rectangle(CGRect(x: 300, y: 200, width: 120, height: 100)))
    #expect(h.view.selection == Self.area)
  }

  /// 挪、方向键、⌘D 都至少留一截在选区里；撤销回到原样
  @Test func movedInkStaysReachable() throws {
    let h = harness()
    let box = CGRect(x: 300, y: 300, width: 100, height: 60)
    let original = Annotation(
      shape: .rectangle(box), style: Annotation.Style(color: .red, weight: .medium))
    h.view.annotations = [original]
    h.drag(CGPoint(x: 300, y: 330), CGPoint(x: 5, y: 5))
    var moved = try #require(h.view.annotations.first)
    #expect(moved.shape == .rectangle(CGRect(x: 108, y: 98, width: 100, height: 60)))
    #expect(try ink(h).count > 0)
    h.key(kVK_LeftArrow, "\u{F702}", flags: .shift)
    #expect(h.view.annotations.first == moved)
    h.view.undo()
    #expect(h.view.annotations == [original])
    h.view.selectedAnnotation = original.id
    for _ in 0..<60 { h.view.duplicateSelected() }
    moved = try #require(h.view.annotations.last)
    #expect(moved.bounds.intersects(Self.area))
  }

  /// 拷贝出来的图和屏上看见的那一块一样（标注都伸在外面）
  @Test func outputMatchesTheScreen() async throws {
    let h = harness()
    h.view.annotations = overhanging
    let screen = Set(try ink(h).map { [Int($0.x), Int($0.y)] })
    let original = h.view.image
    let outcome = await h.outcome { h.view.output(.copy) }
    guard case .capture(let capture)? = outcome else {
      Issue.record("没出图")
      return
    }
    #expect(capture.image.width == 600 && capture.image.height == 400)
    let plain = try #require(
      original.cropping(to: CGRect(x: 200, y: 800 - 550, width: 600, height: 400)))
    func bytes(_ image: CGImage) throws -> [UInt32] {
      var pixels = [UInt32](repeating: 0, count: 600 * 400)
      try pixels.withUnsafeMutableBytes {
        try #require(
          CGContext(
            data: $0.baseAddress, width: 600, height: 400, bitsPerComponent: 8, bytesPerRow: 2400,
            space: CGColorSpace(name: CGColorSpace.sRGB)!,
            bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)
        ).draw(image, in: CGRect(x: 0, y: 0, width: 600, height: 400))
      }
      return pixels
    }
    let exported = Set(
      Self.changed(
        try bytes(capture.image), try bytes(plain), in: CGRect(x: 0, y: 0, width: 600, height: 400)
      ).map { [Int($0.x) + 200, Int($0.y) + 150] })
    // 阴影、抗锯齿的边差一点点不算
    #expect(screen.symmetricDifference(exported).count < exported.count / 50)
  }

  // MARK: 纯函数

  @Test func geometryHelpers() {
    let area = CGRect(x: 0, y: 0, width: 100, height: 80)
    let style = Annotation.Style(color: .red, weight: .medium)
    #expect(
      Annotation.room(for: .rectangle, style: style, in: area)
        == CGRect(x: 2, y: 2, width: 96, height: 76))
    #expect(Annotation.room(for: .pen, style: style, in: area) == area)
    // 太小让不出来：就是它自己
    let tiny = CGRect(x: 0, y: 0, width: 3, height: 80)
    #expect(Annotation.room(for: .line, style: style, in: tiny) == tiny)
    // ⇧ 水平线，起点正好在边上：不会缩成一个点
    guard
      case .line(let from, let to, _)? = Annotation.shape(
        for: .line, from: CGPoint(x: 90, y: 0), to: CGPoint(x: -50, y: -3), constrained: true,
        within: area)
    else { return #expect(Bool(false)) }
    #expect(from == CGPoint(x: 90, y: 0) && abs(to.x) < 0.01 && abs(to.y) < 0.01)
    // 本来就在里面的、够 8 点的不动
    let inside = Annotation(shape: .counter(1, center: CGPoint(x: 50, y: 40)), style: style)
    #expect(inside.kept(in: area) == inside)
    let line = Annotation(
      shape: .line(from: CGPoint(x: 150, y: 10), to: CGPoint(x: 150, y: 60)), style: style)
    #expect(
      line.kept(in: area).shape == .line(from: CGPoint(x: 92, y: 10), to: CGPoint(x: 92, y: 60)))
    // 没给范围时和原来一样
    let box = Annotation(
      shape: .rectangle(CGRect(x: 10, y: 10, width: 20, height: 20)), style: style)
    #expect(
      box.resized(.right, to: CGPoint(x: 500, y: 0), constrained: false).shape
        == .rectangle(CGRect(x: 10, y: 10, width: 490, height: 20)))
    #expect(
      box.resized(.right, to: CGPoint(x: 500, y: 0), constrained: false, within: area).shape
        == .rectangle(CGRect(x: 10, y: 10, width: 88, height: 20)))
  }

  // MARK: 长图 / 历史的标注窗口

  private func canvas() -> (ScrollCanvas, NSWindow) {
    // 画布放在一块比它大的视图里（窗口里图比框小时居中，四周有空地）
    let canvas = ScrollCanvas(image: Self.stripes(400, 300), scale: 1)
    let window = NSWindow(
      contentRect: CGRect(x: -20000, y: -20000, width: 600, height: 500), styleMask: [.borderless],
      backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    let content = NSView(frame: CGRect(x: 0, y: 0, width: 600, height: 500))
    content.wantsLayer = true
    window.contentView = content
    canvas.setFrameOrigin(CGPoint(x: 100, y: 100))
    content.addSubview(canvas)
    canvas.style = Annotation.Style(color: .red, weight: .medium)
    return (canvas, window)
  }

  private func drag(_ canvas: ScrollCanvas, _ from: CGPoint, _ to: CGPoint) throws {
    func event(_ type: NSEvent.EventType, _ point: CGPoint) throws -> NSEvent {
      try #require(
        NSEvent.mouseEvent(
          with: type, location: canvas.convert(point, to: nil), modifierFlags: [], timestamp: 0,
          windowNumber: 0, context: nil, eventNumber: 0, clickCount: 1, pressure: 1))
    }
    canvas.mouseDown(with: try event(.leftMouseDown, from))
    canvas.mouseDragged(with: try event(.leftMouseDragged, to))
    canvas.mouseUp(with: try event(.leftMouseUp, to))
  }

  /// 标注占了哪些像素（画布坐标）
  private func ink(_ canvas: ScrollCanvas) throws -> [CGPoint] {
    let content = try #require(canvas.superview)
    canvas.selectedAnnotation = nil
    let list = canvas.annotations
    let with = try pixels(of: content)
    canvas.annotations = []
    let without = try pixels(of: content)
    canvas.annotations = list
    return Self.changed(with, without, in: content.bounds).map { canvas.convert($0, from: content) }
  }

  /// 画出图外、伸在图外的：图外不画，新画的停在图边上
  @Test func editorKeepsInkOnTheImage() throws {
    let (canvas, window) = canvas()
    defer { window.close() }
    canvas.tool = .rectangle
    try drag(canvas, CGPoint(x: 200, y: 150), CGPoint(x: 480, y: 380))
    #expect(
      canvas.annotations.first?.shape
        == .rectangle(CGRect(x: 200, y: 150, width: 198, height: 148)))
    canvas.annotations.append(
      Annotation(
        shape: .line(from: CGPoint(x: -60, y: 50), to: CGPoint(x: 460, y: 90)), style: canvas.style)
    )
    let ink = try ink(canvas)
    #expect(ink.count > 200 && ink.allSatisfy(canvas.bounds.contains))
  }

  /// 裁剪框外面：不画、不起笔，伸出去的标注裁掉；取消裁剪又都在
  @Test func editorClipsInkToTheCrop() throws {
    let (canvas, window) = canvas()
    defer { window.close() }
    canvas.annotations = [
      Annotation(
        shape: .rectangle(CGRect(x: 20, y: 60, width: 300, height: 100)), style: canvas.style)
    ]
    let whole = try ink(canvas).count
    let crop = CGRect(x: 100, y: 40, width: 150, height: 200)
    canvas.toggleCropping()
    canvas.setCropForSnapshot(crop)
    canvas.finishCropping(apply: true)
    let ink = try ink(canvas)
    #expect(ink.count > 0 && ink.count < whole && ink.allSatisfy(crop.contains))
    canvas.tool = .arrow
    try drag(canvas, CGPoint(x: 350, y: 200), CGPoint(x: 150, y: 100))  // 从框外起笔
    #expect(canvas.annotations.count == 1)
    try drag(canvas, CGPoint(x: 200, y: 200), CGPoint(x: 390, y: 200))
    #expect(
      canvas.annotations.last?.shape
        == .arrow(from: CGPoint(x: 200, y: 200), to: CGPoint(x: 248, y: 200)))
  }
}
