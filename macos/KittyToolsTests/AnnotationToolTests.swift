// 截图标注模型单测（Whisker §6「工具」）：10 个工具的元数据（图标不随系统语言换字形）、拖出的形状与 ⇧ 约束、点中判断（按画的层次）、手柄与改大小、复制、
// 序号编号、每个工具记住的样式，以及 drawAll 的像素：聚光灯只压暗选区里的洞外、重叠的洞不再压暗、挪洞 / 挪选区 / 画笔累点只需重画变了的几块、
// 序号压在后画的标注上面、模糊马赛克和像素马赛克不同且都认不出字、荧光笔正片叠底在屏幕（透明标注层）和导出上一样、文字底色块；
// 弯箭头 / 弯直线（两种走同一套断言）：弯曲手柄 ↔ 弯度 / 控制点、沿弦停在 ¼ / ¾、吸回直的、拖两端等比、拉直、外框和点中跟着
// 弧线（远处先按外框排除）、沿弧线画；箭头颈部不折、拖短了照样沿弧线画且都在外框里，直箭头的七边形、直线的像素都不变。

import AppKit
import CoreImage
import Foundation
import Testing

@testable import KittyTools

struct AnnotationToolTests {
  private let view = CGSize(width: 100, height: 100)

  // MARK: 元数据

  @Test func toolMetadata() {
    #expect(
      Annotation.Tool.allCases.map { ShotKey($0).defaultKey.display } == [
        "1", "2", "3", "4", "5", "6", "7", "8", "9", "0",
      ])
    #expect(
      Annotation.Tool.allCases.first == .rectangle && Annotation.Tool.allCases.last == .spotlight)
    for tool in Annotation.Tool.allCases {
      #expect(
        NSImage(systemSymbolName: tool.symbol, accessibilityDescription: nil) != nil, "\(tool)")
      #expect(tool.weightTitles.count == Annotation.Weight.allCases.count)
    }
    #expect(Annotation.Tool.allCases.filter { !$0.hasColor } == [.mosaic, .spotlight])
    #expect(Annotation.Tool.allCases.filter { !$0.isDragDrawn } == [.text, .counter])
    #expect(Annotation.Tool.text.optionTitles == ["无底", "描边", "底色"])
    #expect(Annotation.Tool.mosaic.optionTitles == ["像素", "模糊", "涂黑"])
    #expect(
      Annotation.Tool.rectangle.optionTitles == ["空心", "实心", "不透明"]
        && Annotation.Tool.ellipse.optionTitles == Annotation.Tool.rectangle.optionTitles)
    #expect(
      Annotation.Tool.mosaic.optionOrder == [1, 0, 2]
        && Annotation.Tool.text.optionOrder == [0, 1, 2])
    // 涂黑只认打码的选项 2（矩形的选项 1「实心」不算）
    #expect(Annotation.Tool.mosaic.blacksOut(.init(option: 2)))
    #expect(!Annotation.Tool.mosaic.blacksOut(.init(option: 1)))
    #expect(!Annotation.Tool.rectangle.blacksOut(.init(option: 2)))
    #expect(
      Annotation.Tool.mosaic.title == "打码"
        && Annotation.Tool.mosaic.weightTitles == ["弱", "中", "强"])
    #expect(Annotation.Tool.arrow.optionTitles == ["单头", "双头"])
    #expect(Annotation.Tool.line.optionTitles.isEmpty)
    #expect(Annotation.Palette.allCases.first == .pink && Annotation.Palette.allCases.count == 8)
  }

  @Test func toolSymbolsDoNotFollowSystemLanguage() throws {
    // textformat 在中文系统上画成「格式」：工具栏图标在中文、英文下要画得一模一样
    let png = Self.symbolPNG
    #expect(try png("textformat", "en") != png("textformat", "zh-Hans"), "这台机器上验证不出本地化字形")
    for tool in Annotation.Tool.allCases {
      #expect(try png(tool.symbol, "en") == png(tool.symbol, "zh-Hans"), "\(tool)")
    }
  }

  /// 按某种语言画一个 SF 符号（会本地化的符号在中文下换字形，比两种语言的图就知道；访达右键菜单的符号也用它查）
  static func symbolPNG(_ name: String, _ locale: String) throws -> Data? {
    let image = try #require(
      NSImage(systemSymbolName: name, accessibilityDescription: nil)?
        .withSymbolConfiguration(.init(pointSize: 30, weight: .medium))?
        .withLocale(Locale(identifier: locale)))
    let rep = try #require(
      NSBitmapImageRep(
        bitmapDataPlanes: nil, pixelsWide: 48, pixelsHigh: 48, bitsPerSample: 8,
        samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB,
        bytesPerRow: 0, bitsPerPixel: 0))
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
    image.draw(in: NSRect(x: 4, y: 4, width: 40, height: 40))
    NSGraphicsContext.restoreGraphicsState()
    return rep.representation(using: .png, properties: [:])
  }

  // MARK: 几何

  @Test func shapesForEveryDragTool() {
    let start = CGPoint(x: 10, y: 10)
    let end = CGPoint(x: 40, y: -5)
    for tool in Annotation.Tool.allCases {
      let shape = Annotation.shape(for: tool, from: start, to: end, constrained: false)
      if tool.isDragDrawn {
        #expect(shape.map { Annotation(shape: $0).tool } == tool, "\(tool)")
      } else {
        #expect(shape == nil, "\(tool)")
      }
    }
    let square = CGRect(x: 10, y: -20, width: 30, height: 30)
    #expect(
      Annotation.shape(for: .ellipse, from: start, to: end, constrained: true) == .ellipse(square))
    #expect(
      Annotation.shape(for: .spotlight, from: start, to: end, constrained: true)
        == .spotlight(square))
    #expect(
      Annotation.shape(for: .mosaic, from: start, to: end, constrained: false)
        == .mosaic(CGRect(x: 10, y: -5, width: 30, height: 15)))
    #expect(
      Annotation.shape(for: .pen, from: start, to: end, constrained: true) == .pen([start, end]))
    // ⌥：矩形类以起点为中心（拍板 B3），线类不管它
    #expect(
      Annotation.shape(for: .ellipse, from: start, to: end, constrained: false, fromCenter: true)
        == .ellipse(CGRect(x: -20, y: -5, width: 60, height: 30)))
    #expect(
      Annotation.shape(for: .rectangle, from: start, to: end, constrained: true, fromCenter: true)
        == .rectangle(CGRect(x: -20, y: -20, width: 60, height: 60)))
    #expect(
      Annotation.shape(for: .arrow, from: start, to: end, constrained: false, fromCenter: true)
        == Annotation.shape(for: .arrow, from: start, to: end, constrained: false))
    // 线类 ⇧ 吸 45°，长度不变
    for tool in [Annotation.Tool.line, .highlighter] {
      guard
        let shape = Annotation.shape(
          for: tool, from: .zero, to: CGPoint(x: 100, y: 90), constrained: true),
        case (.start, _) = Annotation(shape: shape).handles[0],
        case (.end, let tip) = Annotation(shape: shape).handles[1]
      else { return #expect(Bool(false), "\(tool)") }
      #expect(abs(tip.x - tip.y) < 0.001 && abs(hypot(tip.x, tip.y) - hypot(100, 90)) < 0.001)
    }
  }

  @Test func hitTestingPerTool() {
    let rect = CGRect(x: 100, y: 100, width: 200, height: 100)
    var filled = Annotation.Style()
    filled.option = 1
    // 空心矩形 / 椭圆只认线，实心认整块
    let hollowRect = Annotation(shape: .rectangle(rect))
    #expect(
      hollowRect.contains(CGPoint(x: 101, y: 150)) && !hollowRect.contains(CGPoint(x: 200, y: 150)))
    #expect(Annotation(shape: .rectangle(rect), style: filled).contains(CGPoint(x: 200, y: 150)))
    let hollowEllipse = Annotation(shape: .ellipse(rect))
    #expect(hollowEllipse.contains(CGPoint(x: 200, y: 199)))  // 上边的弧
    #expect(!hollowEllipse.contains(CGPoint(x: 200, y: 150)))
    #expect(!hollowEllipse.contains(CGPoint(x: 104, y: 196)))  // 外接矩形的角上不算
    #expect(Annotation(shape: .ellipse(rect), style: filled).contains(CGPoint(x: 200, y: 150)))
    // 不透明同实心，认整块
    let opaque = Annotation.Style(option: 2)
    #expect(Annotation(shape: .rectangle(rect), style: opaque).contains(CGPoint(x: 200, y: 150)))
    #expect(Annotation(shape: .ellipse(rect), style: opaque).contains(CGPoint(x: 200, y: 150)))
    // 聚光灯只认边（里面还要接着画别的标注），马赛克认整块
    let spotlight = Annotation(shape: .spotlight(rect))
    #expect(
      spotlight.contains(CGPoint(x: 299, y: 150)) && !spotlight.contains(CGPoint(x: 200, y: 150)))
    #expect(Annotation(shape: .mosaic(rect)).contains(CGPoint(x: 200, y: 150)))
    // 线类
    let line = Annotation(shape: .line(from: .zero, to: CGPoint(x: 100, y: 0)))
    #expect(line.contains(CGPoint(x: 50, y: 5)) && !line.contains(CGPoint(x: 50, y: 8)))
    let highlighter = Annotation(shape: .highlighter(from: .zero, to: CGPoint(x: 100, y: 0)))
    #expect(
      highlighter.contains(CGPoint(x: 50, y: 12)) && !highlighter.contains(CGPoint(x: 50, y: 15)))
    let pen = Annotation(shape: .pen([.zero, CGPoint(x: 50, y: 0), CGPoint(x: 50, y: 50)]))
    #expect(pen.contains(CGPoint(x: 53, y: 30)) && !pen.contains(CGPoint(x: 20, y: 30)))
    // 序号认整个圆（中号直径 26）
    let counter = Annotation(shape: .counter(1, center: CGPoint(x: 50, y: 50)))
    #expect(counter.contains(CGPoint(x: 50, y: 65)) && !counter.contains(CGPoint(x: 50, y: 68)))
    #expect(counter.bounds.width >= 26)
    #expect(Annotation(shape: .counter(1, center: .zero)).isMeaningful)
    #expect(!Annotation(shape: .pen([.zero, CGPoint(x: 1, y: 1)])).isMeaningful)
    #expect(!Annotation(shape: .line(from: .zero, to: CGPoint(x: 3, y: 3))).isMeaningful)
  }

  // 字号（2026-11-12 拍板 A1–A3）：档位、换档、旧数据没有字号时按三档；别的工具滚轮换三档（O1）
  @Test func fontSizesAndSteps() throws {
    var style = Annotation.Style()
    #expect(style.textSize == 20 && Annotation.Style(weight: .large).textSize == 28)
    #expect(style.stepped(1, for: .text).fontSize == 24)
    #expect(style.stepped(-1, for: .text).fontSize == 16)
    // 旧的「大」28 不在档位上：往上 32、往下 24
    let old = Annotation.Style(weight: .large)
    #expect(old.stepped(1, for: .text).fontSize == 32 && old.stepped(-1, for: .text).fontSize == 24)
    style.fontSize = 72
    #expect(style.stepped(1, for: .text).fontSize == 72)
    style.fontSize = 12
    #expect(style.stepped(-1, for: .text).fontSize == 12)
    #expect(Annotation.Style().stepped(1, for: .rectangle).weight == .large)
    #expect(Annotation.Style(weight: .large).stepped(3, for: .mosaic).weight == .large)
    // 涂黑没有强弱：滚轮不换档（样式原样，不记撤销）
    let blackOut = Annotation.Style(weight: .small, option: 2)
    #expect(blackOut.stepped(1, for: .mosaic) == blackOut)
    #expect(Annotation.Style(weight: .small).stepped(-1, for: .spotlight).weight == .small)
    #expect(Annotation.Style().stepped(1, for: .rectangle).fontSize == nil)
    // 截图历史、记住的样式里没有 fontSize 的旧 JSON 照常读；字号跟着标注存
    let legacy = try JSONDecoder().decode(
      Annotation.Style.self, from: Data(#"{"color":2,"weight":2,"option":1}"#.utf8))
    #expect(legacy == Annotation.Style(color: .orange, weight: .large, option: 1))
    let sized = Annotation(
      shape: .text("字", origin: .zero), style: Annotation.Style(fontSize: 40))
    #expect(try JSONDecoder().decode(Annotation.self, from: JSONEncoder().encode(sized)) == sized)
    #expect(
      sized.bounds.height > Annotation(shape: .text("字", origin: .zero)).bounds.height + 15)
  }

  // 虚线（2026-12-30）：按总长凑整数段——线两头都落在一段上，绕一圈接得上；太短的照实线
  @Test func dashFits() throws {
    for total in [24, 37.5, 200, 1234.5] as [CGFloat] {
      let open = try #require(Annotation.dashLengths(total, width: 4, closed: false))
      let count = ((total - open[0]) / (open[0] + open[1])).rounded()
      #expect(abs(count * (open[0] + open[1]) + open[0] - total) < 0.001, "\(total)")
      guard total >= 40 else { continue }
      let ring = try #require(Annotation.dashLengths(total, width: 4, closed: true))
      let turns = total / (ring[0] + ring[1])
      #expect(abs(turns - turns.rounded()) < 0.001 && turns >= 2, "\(total)")
      #expect(ring[1] > 4 * 1.5, "圆头盖掉一份线宽以后还看得见空")
    }
    #expect(Annotation.dashLengths(23, width: 4, closed: false) == nil)
    #expect(Annotation.dashLengths(39, width: 4, closed: true) == nil)
  }

  /// 虚线画出来真的断开：线两头有墨、中间有空；箭头是整个的；不透明的矩形照实线画；旧数据没有这个键照样读
  @Test func dashedInk() throws {
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    let size = CGSize(width: 300, height: 220)
    /// 一条标注画在透明底上，给出某一点上的红色多浓（0…255；阴影是黑的，不算）
    func draw(_ shape: Annotation.Shape, option: Int = 0, dashed: Bool? = true) throws
      -> (CGPoint) -> Int
    {
      let context = try #require(
        CGContext(
          data: nil, width: 300, height: 220, bitsPerComponent: 8, bytesPerRow: 1200,
          space: space, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
      let base = try #require(context.makeImage())
      var style = Annotation.Style(option: option)
      style.dashed = dashed
      Annotation.drawAll(
        [Annotation(shape: shape, style: style)], in: context, image: base, viewSize: size,
        shadowScale: 1)
      let data = Array(
        UnsafeBufferPointer(
          start: context.data!.bindMemory(to: UInt8.self, capacity: 1200 * 220), count: 1200 * 220))
      return { Int(data[(219 - Int($0.y)) * 1200 + Int($0.x) * 4]) }
    }
    let from = CGPoint(x: 20, y: 100)
    let to = CGPoint(x: 280, y: 100)
    /// from → to 之间（离两头各 margin）一条横线上断开了几次
    func gaps(_ red: (CGPoint) -> Int, margin: CGFloat = 0) -> Int {
      let inked = stride(from: from.x + margin, to: to.x - margin, by: 1).map {
        red(CGPoint(x: $0, y: 100)) > 128
      }
      return zip(inked, inked.dropFirst()).filter { $0 && !$1 }.count
    }
    let bend = CGVector(dx: 0, dy: 0.2)
    let line = try draw(.line(from: from, to: to))
    #expect(line(from) > 200 && line(CGPoint(x: 279, y: 100)) > 200 && gaps(line) == 13)
    #expect(try gaps(draw(.line(from: from, to: to), dashed: nil)) == 0)
    // 弯的：弧线中点附近断开过
    let arc = try draw(.line(from: from, to: to, bend: bend))
    let along = stride(from: 0.3, to: 0.7, by: 0.005).map { t in
      let c = Annotation.curveControl(from: from, to: to, bend: bend)
      return arc(
        CGPoint(
          x: (1 - t) * (1 - t) * from.x + 2 * t * (1 - t) * c.x + t * t * to.x,
          y: (1 - t) * (1 - t) * from.y + 2 * t * (1 - t) * c.y + t * t * to.y)) > 128
    }
    #expect(zip(along, along.dropFirst()).filter { $0 != $1 }.count > 6)
    // 箭头整个的，连着最后一段
    let arrow = try draw(.arrow(from: from, to: to))
    #expect((262...276).allSatisfy { arrow(CGPoint(x: $0, y: 100)) > 200 } && gaps(arrow) > 8)
    #expect(arrow(CGPoint(x: 265, y: 104)) > 200, "箭头的翅膀在")
    let double = try draw(.arrow(from: from, to: to), option: 1)
    #expect((24...38).allSatisfy { double(CGPoint(x: $0, y: 100)) > 200 } && gaps(double) > 8)
    // 矩形的底边、椭圆
    let box = CGRect(x: 20, y: 100, width: 260, height: 80)
    #expect(try gaps(draw(.rectangle(box)), margin: 5) > 8)
    #expect(try gaps(draw(.rectangle(box), option: 2), margin: 5) == 0)
    // 太短：照实线画
    let short = try draw(.line(from: from, to: CGPoint(x: 40, y: 100)))
    #expect((20...40).allSatisfy { short(CGPoint(x: $0, y: 100)) > 200 })

    let old = Data(#"{"color":1,"weight":1,"option":0}"#.utf8)
    #expect(try JSONDecoder().decode(Annotation.Style.self, from: old).dashed == nil)
    let kept = try JSONDecoder().decode(
      Annotation.Style.self, from: JSONEncoder().encode(Annotation.Style(dashed: true)))
    #expect(kept.dashed == true)
    #expect(
      Annotation.Tool.allCases.filter(\.hasDash) == [.rectangle, .ellipse, .arrow, .line])
  }

  /// 屏幕那么长的弯箭头也画得动（拖着的时候每动一下建一次）
  @Test func dashedArrowIsQuick() {
    let shape = Annotation.Shape.arrow(
      from: .zero, to: CGPoint(x: 2400, y: 1300), bend: CGVector(dx: 0, dy: 0.2))
    let annotation = Annotation(shape: shape, style: .init(weight: .small, option: 1, dashed: true))
    var ink: CGPath?
    let took = ContinuousClock().measure { for _ in 0..<20 { ink = annotation.dashedInk } } / 20
    print("dashed-ink", took)
    #expect(ink != nil && took < .milliseconds(25))
  }

  // 双头箭头（拍板 O4）：两头都有箭头、杆一样粗；直的、弯的都是。单头的尾巴那头只有细杆
  @Test func doubleArrows() throws {
    let from = CGPoint(x: 10, y: 50)
    let to = CGPoint(x: 90, y: 50)
    let nearTail = CGPoint(x: 22, y: 54)  // 尾端往里 12、往上 4 点：单头的杆只有 0.3 × 线宽，双头那里是箭头
    let single = try #require(Annotation.arrowInk(from: from, to: to, width: 4, double: false))
    let double = try #require(Annotation.arrowInk(from: from, to: to, width: 4, double: true))
    #expect(!single.contains(nearTail) && double.contains(nearTail))
    #expect(double.contains(CGPoint(x: 78, y: 54)))  // 尖端那头照样是箭头
    #expect(double.contains(CGPoint(x: 50, y: 52)))  // 中间的杆不收细：1.2 × 线宽，半宽 2.4
    // 两头的尖是尖的：杆停在底边，不从尖上露出来（评审抓到的平头）
    #expect(
      !double.contains(CGPoint(x: 10.5, y: 51.5)) && !double.contains(CGPoint(x: 89.5, y: 51.5)))
    // 很短的（12 点、线宽 4）：两头各占一半，合成菱形，中间最宽（不是中间细成一点的蝴蝶结）
    let short = try #require(
      Annotation.arrowInk(from: .zero, to: CGPoint(x: 12, y: 0), width: 4, double: true))
    #expect(short.contains(CGPoint(x: 6, y: 2.5)))
    let bend = CGVector(dx: 0, dy: 0.3)
    let curved = try #require(
      Annotation.arrowInk(from: from, to: to, width: 4, bend: bend, double: true))
    let mid = Annotation.curveMidpoint(from: from, to: to, bend: bend)
    #expect(curved.contains(mid))
    // 点中：按两半各问
    var style = Annotation.Style()
    style.option = 1
    let arrow = Annotation(shape: .arrow(from: from, to: to), style: style)
    #expect(arrow.contains(nearTail, tolerance: 0))
    #expect(!Annotation(shape: .arrow(from: from, to: to)).contains(nearTail, tolerance: 0))
  }

  // 吸管取的颜色（拍板 O10）：画出来就是它，底色上的字按亮度，旧数据没有它照常读
  @Test func customColors() throws {
    var style = Annotation.Style(color: .blue)
    #expect(style.paint == Annotation.Palette.blue.color && style.custom == nil)
    style.custom = 0x112233
    #expect(style.paint == Annotation.Palette.srgb(0x112233))
    #expect(style.ink == .white && !style.outlinesDark)
    style.custom = 0xF0F0E0
    #expect(style.ink == .black && style.outlinesDark)
    #expect(
      Annotation.Style(color: .white).outlinesDark && Annotation.Style(color: .yellow).ink == .black
    )
    let roundTrip = try JSONDecoder().decode(
      Annotation.Style.self, from: JSONEncoder().encode(style))
    #expect(roundTrip == style)
    // 实心矩形的底色是取的颜色
    let white = try ScreenshotTests.image(size: 100) { context in
      context.setFillColor(CGColor(gray: 1, alpha: 1))
      context.fill(CGRect(x: 0, y: 0, width: 100, height: 100))
    }
    let box = Annotation(
      shape: .rectangle(CGRect(x: 20, y: 20, width: 60, height: 60)),
      style: .init(weight: .large, custom: 0x00C000))
    let pixel = try draw([box], over: white)
    let edge = pixel(20, 50)
    #expect(edge[1] > 150 && edge[0] < 40 && edge[2] < 40, "\(edge)")
  }

  // 序号拖角改大小（2026-11-12 用户反馈）：圆心不动、直径跟着角走、夹在 14–160；滚轮按 1.25 倍；点三档清掉
  @Test func counterResizesByCorners() throws {
    let counter = Annotation(shape: .counter(3, center: CGPoint(x: 100, y: 100)))
    let corners = Dictionary(uniqueKeysWithValues: counter.handles.map { ($0.0, $0.1) })
    #expect(corners[.topRight] == CGPoint(x: 113, y: 113))  // 中号直径 26
    let grown = counter.resized(.topRight, to: CGPoint(x: 130, y: 120), constrained: false)
    #expect(grown.style.diameter == 60 && grown.shape == counter.shape && grown.id == counter.id)
    #expect(grown.bounds.width == 62)  // 白描边一半在圆外
    #expect(grown.contains(CGPoint(x: 100, y: 128)))
    #expect(
      counter.resized(.bottomLeft, to: CGPoint(x: 99, y: 99), constrained: false).style.diameter
        == 14)
    #expect(
      counter.resized(.topLeft, to: CGPoint(x: -500, y: 100), constrained: false).style.diameter
        == 160)
    #expect(counter.resized(.top, to: .zero, constrained: false) == counter)  // 没有边中点
    #expect(grown.style.stepped(1, for: .counter).diameter == 75)
    #expect(Annotation.Style().stepped(1, for: .counter).diameter == nil)  // 没改过的照旧换三档
    let legacy = try JSONDecoder().decode(
      Annotation.Style.self, from: Data(#"{"color":0,"weight":1,"option":0}"#.utf8))
    #expect(legacy.diameter == nil && legacy.counterDiameter == 26)
  }

  // 序号改编号（拍板 O2）：1–99，别的工具不动
  @Test func counterRenumber() {
    let counter = Annotation(shape: .counter(3, center: .zero))
    #expect(counter.renumbered(5).shape == .counter(5, center: .zero))
    #expect(counter.renumbered(5).id == counter.id)
    #expect(counter.renumbered(0).shape == .counter(1, center: .zero))
    #expect(counter.renumbered(120).shape == .counter(99, center: .zero))
    let box = Annotation(shape: .rectangle(CGRect(x: 0, y: 0, width: 9, height: 9)))
    #expect(box.renumbered(4) == box)
  }

  @Test func handlesAndResize() {
    let rect = CGRect(x: 10, y: 20, width: 40, height: 30)
    let box = Annotation(shape: .rectangle(rect))
    let corners = Dictionary(uniqueKeysWithValues: box.handles.map { ($0.0, $0.1) })
    #expect(
      corners[.topLeft] == CGPoint(x: 10, y: 50) && corners[.bottomRight] == CGPoint(x: 50, y: 20))
    // 四角 + 四条边的中点（2026-11-12 拍板 B1）
    #expect(corners.count == 8)
    #expect(corners[.top] == CGPoint(x: 30, y: 50) && corners[.right] == CGPoint(x: 50, y: 35))
    // 拖左上角：右下角不动；拖过头翻过去；⇧ 保持原来的长宽比（B2：40 × 30 拉到宽 60 → 高 45）
    let grown = box.resized(.topLeft, to: CGPoint(x: 0, y: 60), constrained: false)
    #expect(
      grown.id == box.id && grown.shape == .rectangle(CGRect(x: 0, y: 20, width: 50, height: 40)))
    #expect(
      box.resized(.topLeft, to: CGPoint(x: 60, y: 10), constrained: false).shape
        == .rectangle(CGRect(x: 50, y: 10, width: 10, height: 10)))
    #expect(
      box.resized(.bottomRight, to: CGPoint(x: 70, y: 40), constrained: true).shape
        == .rectangle(CGRect(x: 10, y: 5, width: 60, height: 45)))
    // 边中点只动那条边，⇧ 不管；拖过对边翻过去
    #expect(
      box.resized(.right, to: CGPoint(x: 90, y: 999), constrained: true).shape
        == .rectangle(CGRect(x: 10, y: 20, width: 80, height: 30)))
    #expect(
      box.resized(.top, to: CGPoint(x: -5, y: 0), constrained: false).shape
        == .rectangle(CGRect(x: 10, y: 0, width: 40, height: 20)))
    // ⌥：中心不动，对边反向一起动（B3）
    #expect(
      box.resized(.right, to: CGPoint(x: 60, y: 35), constrained: false, fromCenter: true).shape
        == .rectangle(CGRect(x: 0, y: 20, width: 60, height: 30)))
    #expect(
      box.resized(.topRight, to: CGPoint(x: 70, y: 35), constrained: true, fromCenter: true).shape
        == .rectangle(CGRect(x: -10, y: 5, width: 80, height: 60)))
    // 边短于 24 的不给那条边的中点；聚光灯、马赛克同矩形
    let thin = Annotation(shape: .ellipse(CGRect(x: 0, y: 0, width: 100, height: 20))).handles
    #expect(thin.map(\.0).contains(.top) && !thin.map(\.0).contains(.left))
    #expect(Annotation(shape: .mosaic(rect)).handles.count == 8)
    // 长图缩小着看（0.5 倍）：按屏幕上的边长算，40 × 30 只剩四角
    #expect(box.handles(zoom: 0.5).count == 4)
    #expect(
      Annotation(shape: .spotlight(rect)).resized(
        .bottom, to: CGPoint(x: 0, y: 0), constrained: false
      )
      .shape == .spotlight(CGRect(x: 10, y: 0, width: 40, height: 50)))
    #expect(box.resized(.start, to: .zero, constrained: false) == box)
    // 线类两端：另一端不动，⇧ 吸 45°；箭头、直线还有弧线中点的弯曲手柄（直的在弦中点），荧光笔没有
    let arrow = Annotation(shape: .arrow(from: .zero, to: CGPoint(x: 100, y: 0)))
    #expect(arrow.handles.map(\.0) == [.start, .end, .bend])
    #expect(arrow.handles.map(\.1) == [.zero, CGPoint(x: 100, y: 0), CGPoint(x: 50, y: 0)])
    let line = Annotation(shape: .line(from: .zero, to: CGPoint(x: 100, y: 0)))
    #expect(line.handles.map(\.0) == [.start, .end, .bend])
    #expect(line.handles.map(\.1) == arrow.handles.map(\.1))
    #expect(
      Annotation(shape: .highlighter(from: .zero, to: CGPoint(x: 100, y: 0))).handles.map(\.0)
        == [.start, .end])
    #expect(
      arrow.resized(.start, to: CGPoint(x: 10, y: 10), constrained: false).shape
        == .arrow(from: CGPoint(x: 10, y: 10), to: CGPoint(x: 100, y: 0)))
    guard
      case .arrow(let from, let to, _) = arrow.resized(
        .end, to: CGPoint(x: 80, y: 70), constrained: true
      ).shape
    else { return #expect(Bool(false)) }
    #expect(from == .zero && abs(to.x - to.y) < 0.001)
    #expect(box.resized(.bend, to: .zero, constrained: false) == box)
    // 文字、序号、画笔只能拖动
    #expect(Annotation(shape: .text("字", origin: .zero)).handles.isEmpty)
    #expect(Annotation(shape: .counter(1, center: .zero)).handles.count == 4)
    #expect(Annotation(shape: .pen([.zero, CGPoint(x: 9, y: 9)])).handles.isEmpty)
  }

  // MARK: 弯箭头 / 弯直线

  private func near(_ a: CGPoint, _ b: CGPoint) -> Bool { hypot(a.x - b.x, a.y - b.y) < 1e-9 }

  @Test(arguments: [Annotation.Tool.arrow, .line])
  func curveBendFollowsTheMidpointHandle(_ tool: Annotation.Tool) {
    let (from, to) = (CGPoint.zero, CGPoint(x: 100, y: 0))
    // 弯曲手柄拖到 (50, 25)：弧线中点就在那儿，二次贝塞尔的控制点 = 2 · 中点 − 弦中点
    let bend = Annotation.curveBend(
      from: from, to: to, through: CGPoint(x: 50, y: 25), constrained: false)
    #expect(bend == CGVector(dx: 0, dy: 0.25))
    #expect(Annotation.curveMidpoint(from: from, to: to, bend: bend) == CGPoint(x: 50, y: 25))
    #expect(Annotation.curveControl(from: from, to: to, bend: bend) == CGPoint(x: 50, y: 50))
    // 斜的弦、偏向一端地拖：中点照样落在手柄上
    let (a, b) = (CGPoint(x: 10, y: 20), CGPoint(x: 70, y: 100))
    let skewed = Annotation.curveBend(
      from: a, to: b, through: CGPoint(x: 20, y: 80), constrained: false)
    #expect(skewed.dx != 0)
    #expect(near(Annotation.curveMidpoint(from: a, to: b, bend: skewed), CGPoint(x: 20, y: 80)))
    // ⇧：只留垂直弦的那份，弯成对称的弧
    #expect(
      Annotation.curveBend(from: from, to: to, through: CGPoint(x: 80, y: -50), constrained: true)
        == CGVector(dx: 0, dy: -0.5))
    // 离弦不到 4 点吸回直的（弦的延长线上也是）；弦长为 0 是直的
    for point in [CGPoint(x: 70, y: 3.9), CGPoint(x: 70, y: -3.9), CGPoint(x: 160, y: 0)] {
      #expect(
        Annotation.curveBend(from: from, to: to, through: point, constrained: false) == .zero)
    }
    #expect(
      Annotation.curveBend(from: from, to: to, through: CGPoint(x: 50, y: 4), constrained: false)
        != .zero)
    #expect(
      Annotation.curveBend(from: from, to: from, through: CGPoint(x: 5, y: 50), constrained: false)
        == .zero)
    // 拖弯曲手柄：两端不动，弧线中点跟到手柄上（沿弦停在 ¾ 处、⇧ 对称、离弦 4 点内拉直同上）；原来的默认是直的
    let straight = Annotation(shape: .bendable(tool, from: from, to: to))
    #expect(Annotation.shape(for: tool, from: from, to: to, constrained: false) == straight.shape)
    #expect(straight.shape.curve?.bend == .zero)
    let bent = straight.resized(.bend, to: CGPoint(x: 30, y: -40), constrained: false)
    #expect(bent.id == straight.id && bent.tool == tool)
    guard let (start, end, dragged) = bent.shape.curve else { return #expect(Bool(false)) }
    #expect(start == from && end == to)
    #expect(
      near(Annotation.curveMidpoint(from: from, to: to, bend: dragged), CGPoint(x: 30, y: -40)))
    #expect(bent.handles.last.map { $0.0 == .bend && near($0.1, CGPoint(x: 30, y: -40)) } == true)
    #expect(
      straight.resized(.bend, to: CGPoint(x: 400, y: 20), constrained: false).shape.curve?.bend
        == CGVector(dx: 0.25, dy: 0.2))
    #expect(
      straight.resized(.bend, to: CGPoint(x: 80, y: -50), constrained: true).shape
        == .bendable(tool, from: from, to: to, bend: CGVector(dx: 0, dy: -0.5)))
    #expect(bent.resized(.bend, to: CGPoint(x: 20, y: 3), constrained: false) == straight)
    // 拉直：两端不动、弯度清零，id 和样式不变；不能弯的原样
    #expect(bent.straightened == straight)
    let box = Annotation(shape: .rectangle(CGRect(x: 0, y: 0, width: 9, height: 9)))
    #expect(box.straightened == box)
    // 弦短于 32 的短的不给弯曲手柄；只看弦：弧线中点被拖到离尖端不到 16（弦 40、中点在 ¾ 处离弦 4）也还在，
    // 拖着它的时候不会从光标下消失
    #expect(
      Annotation(shape: .bendable(tool, from: from, to: CGPoint(x: 30, y: 0))).handles.count == 2)
    #expect(
      Annotation(shape: .bendable(tool, from: from, to: CGPoint(x: 32, y: 0))).handles.count == 3)
    let short = Annotation(
      shape: .bendable(
        tool, from: from, to: CGPoint(x: 40, y: 0), bend: CGVector(dx: 0.25, dy: 0.1))
    )
    let grip = short.handles.first { $0.0 == .bend }?.1
    #expect(grip.map { near($0, CGPoint(x: 30, y: 4)) && hypot(40 - $0.x, $0.y) < 16 } == true)
  }

  @Test func bendHandleStopsAtAQuarterOfTheChord() {
    // 手柄沿弦拖过尖端 / 尾端：弧线中点停在弦的 ¾ / ¼ 处（离弦的那份照旧跟手），控制点落在那一端的垂线上，弧线在弦上的
    // 投影从头到尾单调、不出两端（以前拖过尖端弧线拐过去再折回来，杆叠成两层、箭头朝反方向）
    let (from, to) = (CGPoint(x: 40, y: 150), CGPoint(x: 200, y: 150))
    for (handle, along) in [(CGPoint(x: 330, y: 156), 0.25), (CGPoint(x: -90, y: 144), -0.25)] {
      let bend = Annotation.curveBend(from: from, to: to, through: handle, constrained: false)
      #expect(bend.dx == along && abs(bend.dy - (handle.y - 150) / 160) < 1e-12)
      let control = Annotation.curveControl(from: from, to: to, bend: bend)
      #expect(abs(control.x - (along > 0 ? to.x : from.x)) < 1e-9)
      let xs = (0...1000).map { step -> CGFloat in
        let t = CGFloat(step) / 1000
        return (1 - t) * (1 - t) * from.x + 2 * t * (1 - t) * control.x + t * t * to.x
      }
      #expect(zip(xs, xs.dropFirst()).allSatisfy { $0 <= $1 + 1e-9 })
      #expect(xs.min()! >= from.x - 1e-9 && xs.max()! <= to.x + 1e-9)
    }
  }

  @Test func curvedArrowHeadMeetsTheShaftWithoutAKink() throws {
    // 手柄拖到弦的 ¾ 处、离弦 12：弧线贴着尖端拐个钩，底边中点到尖端的弦和杆在颈部差 20° 多。箭头底边垂直于杆（颈部不折），
    // 尖端还在终点上
    let (from, to) = (CGPoint.zero, CGPoint(x: 160, y: 0))
    let bend = Annotation.curveBend(
      from: from, to: to, through: CGPoint(x: 120, y: 12), constrained: false)
    #expect(bend.dx == 0.25)
    /// 两个方向的夹角（度）
    func angle(_ a: CGVector, _ b: CGVector) -> CGFloat {
      abs(atan2(a.dx * b.dy - a.dy * b.dx, a.dx * b.dx + a.dy * b.dy)) * 180 / .pi
    }
    /// 左右一对偏移点（左减右）转回前进方向
    func heading(_ left: CGPoint, _ right: CGPoint) -> CGVector {
      CGVector(dx: left.y - right.y, dy: right.x - left.x)
    }
    for width: CGFloat in [4, 6] {
      let path = try #require(Annotation.arrowPath(from: from, to: to, width: width, bend: bend))
      var points: [CGPoint] = []
      path.applyWithBlock { element in
        if element.pointee.type != .closeSubpath { points.append(element.pointee.points[0]) }
      }
      // 轮廓：左侧杆 … 颈、翼、尖端、翼、颈 … 右侧杆
      let tip = try #require(points.firstIndex(of: to))
      let shaft = heading(points[tip - 3], points[tip + 3])  // 杆最后一个采样点的走向
      let across = heading(points[tip - 1], points[tip + 1])  // 箭头底边的法向
      let neck = CGPoint(
        x: (points[tip - 2].x + points[tip + 2].x) / 2,
        y: (points[tip - 2].y + points[tip + 2].y) / 2)
      #expect(angle(CGVector(dx: to.x - neck.x, dy: to.y - neck.y), shaft) > 15)
      #expect(angle(across, shaft) < 3)
    }
  }

  @Test func curvedArrowIsAlwaysDrawnInsideItsBounds() throws {
    // 弯过的粗箭头被拖短（弦 10、弧线鼓出 18）：整条弧都离尖端不到一个头长，箭头缩短照样沿弧线画，不退回画直的，
    // 和外框、点中对得上
    let degenerate = Annotation(
      shape: .arrow(
        from: CGPoint(x: 100, y: 100), to: CGPoint(x: 110, y: 100), bend: CGVector(dx: 0, dy: 1.8)),
      style: .init(weight: .large))
    let path = try #require(
      Annotation.arrowPath(
        from: CGPoint(x: 100, y: 100), to: CGPoint(x: 110, y: 100), width: 6,
        bend: CGVector(dx: 0, dy: 1.8)))
    #expect(path.boundingBoxOfPath.maxY > 112)  // 直的短箭头只到 y ≈ 105
    #expect(degenerate.contains(CGPoint(x: 105, y: 118)))
    #expect(path.contains(CGPoint(x: 104, y: 115)))
    #expect(degenerate.handles.count == 2)  // 弦太短，不给弯曲手柄
    // 各种弯法、粗细：画出来的都在外框里（点中先按外框排除，不能排掉画出来的部分）
    for weight in Annotation.Weight.allCases {
      for length: CGFloat in [10, 32, 80, 400] {
        for bend in [
          CGVector(dx: 0, dy: 0.03), CGVector(dx: 0.25, dy: 0.05), CGVector(dx: -0.25, dy: -0.2),
          CGVector(dx: 0.1, dy: 0.6), CGVector(dx: 0.25, dy: 1.5), CGVector(dx: 0, dy: -3),
        ] {
          let (from, to) = (
            CGPoint(x: 20, y: 30), CGPoint(x: 20 + length * 0.6, y: 30 + length * 0.8)
          )
          let arrow = Annotation(
            shape: .arrow(from: from, to: to, bend: bend), style: .init(weight: weight))
          let drawn = try #require(
            Annotation.arrowPath(from: from, to: to, width: weight.lineWidth, bend: bend))
          #expect(arrow.bounds.insetBy(dx: -1e-6, dy: -1e-6).contains(drawn.boundingBoxOfPath))
        }
      }
    }
  }

  @Test(arguments: [Annotation.Tool.arrow, .line])
  func hitTestingSkipsCurvesFarFromThePointer(_ tool: Annotation.Tool) {
    // 每次鼠标移动都要问一遍所有标注：光标离弯的很远时先按外框排除，不逐段量距离、不建轮廓（没排除时 Debug 下一次
    // 几百微秒，2000 次要一秒上下）
    let arrow = Annotation(
      shape: .bendable(
        tool, from: CGPoint(x: 100, y: 100), to: CGPoint(x: 1500, y: 900),
        bend: CGVector(dx: 0.1, dy: 0.4)),
      style: .init(weight: .large))
    let start = ContinuousClock.now
    let hits = (0..<2000).filter { arrow.contains(CGPoint(x: 3000 + $0, y: 50)) }
    #expect(ContinuousClock.now - start < .milliseconds(250))
    #expect(hits.isEmpty)
  }

  @Test(arguments: [Annotation.Tool.arrow, .line])
  func endsKeepTheBendProportional(_ tool: Annotation.Tool) throws {
    // 弦从 (0,0)→(100,0) 拖成 (0,0)→(0,200)：放大 2 倍、逆时针转 90°，弧线中点 (50, 25) 跟着变到 (−50, 100)
    let arrow = Annotation(
      shape: .bendable(
        tool, from: .zero, to: CGPoint(x: 100, y: 0), bend: CGVector(dx: 0, dy: 0.25)))
    let resized = arrow.resized(.end, to: CGPoint(x: 0, y: 200), constrained: false)
    #expect(resized.tool == tool)
    guard let (from, to, bend) = resized.shape.curve else { return #expect(Bool(false)) }
    #expect(from == .zero && to == CGPoint(x: 0, y: 200) && bend == CGVector(dx: 0, dy: 0.25))
    let mid = try #require(resized.handles.first { $0.0 == .bend }?.1)
    #expect(near(mid, CGPoint(x: -50, y: 100)))
    // 拖起点同样；挪动、复制、⌘D 偏移都带着弯度
    #expect(
      arrow.resized(.start, to: CGPoint(x: -30, y: 7), constrained: true).shape.curve?.bend
        == CGVector(dx: 0, dy: 0.25))
    #expect(
      arrow.offset(by: CGSize(width: 5, height: -3)).shape
        == .bendable(
          tool, from: CGPoint(x: 5, y: -3), to: CGPoint(x: 105, y: -3),
          bend: CGVector(dx: 0, dy: 0.25)))
    #expect(
      arrow.duplicated().shape
        == .bendable(
          tool, from: CGPoint(x: 12, y: -12), to: CGPoint(x: 112, y: -12),
          bend: CGVector(dx: 0, dy: 0.25)))
  }

  @Test(arguments: [Annotation.Tool.arrow, .line])
  func curvedBoundsAndHitTestingFollowTheCurve(_ tool: Annotation.Tool) {
    // 弦 (0,0)→(100,0)，弧线顶点 (50, 25)：外框、点中都认鼓出来的那截，弦上（离弧线 25 点）点不中
    let arrow = Annotation(
      shape: .bendable(
        tool, from: .zero, to: CGPoint(x: 100, y: 0), bend: CGVector(dx: 0, dy: 0.25)))
    let straight = Annotation(shape: .bendable(tool, from: .zero, to: CGPoint(x: 100, y: 0)))
    // 直的外框 = 两端的框外扩：箭头 max(箭头半宽, 线宽)，直线半个线宽
    let pad = straight.bounds.maxY
    #expect(tool == .arrow || pad == 2)
    #expect(abs(arrow.bounds.maxY - (25 + pad)) < 1e-9)
    #expect(arrow.bounds.minX == straight.bounds.minX && arrow.bounds.minY == straight.bounds.minY)
    #expect(arrow.drawBounds.contains(arrow.bounds))
    // 往下鼓、偏向一端的也一样：y 的极值在 t = 0.5（控制点 y 的一半），控制点偏到弦的右端外面、弧线鼓出右端
    // （x 的极值在 t ≈ 0.92，逐点找最右）
    let skewed = Annotation(
      shape: .bendable(
        tool, from: .zero, to: CGPoint(x: 100, y: 0), bend: CGVector(dx: 0.3, dy: -0.4)))
    let control = Annotation.curveControl(
      from: .zero, to: CGPoint(x: 100, y: 0), bend: CGVector(dx: 0.3, dy: -0.4))
    #expect(abs(skewed.bounds.minY - (control.y / 2 - pad)) < 1e-9)
    var rightmost: CGFloat = 0
    for step in 0...1000 {
      let t = CGFloat(step) / 1000
      rightmost = max(rightmost, 2 * t * (1 - t) * control.x + t * t * 100)
    }
    #expect(rightmost > 100 && abs(skewed.bounds.maxX - (rightmost + pad)) < 0.01)
    // 点中：弧线顶点、离顶点 5 点（半宽 2 + 容差 4）算，8 点、弦中点不算
    #expect(arrow.contains(CGPoint(x: 50, y: 25)) && arrow.contains(CGPoint(x: 50, y: 30)))
    #expect(!arrow.contains(CGPoint(x: 50, y: 33)) && !arrow.contains(CGPoint(x: 50, y: 0)))
    #expect(Annotation.topmost(in: [arrow], at: CGPoint(x: 50, y: 24))?.id == arrow.id)
    #expect(Annotation.topmost(in: [arrow], at: CGPoint(x: 50, y: 2)) == nil)
  }

  @Test func straightArrowGeometryIsUnchanged() throws {
    // 直箭头还是原来那个七边形（尾部半宽 0.15 × 线宽、颈 0.6 × 线宽、头长 4 × 线宽、半角 28°），一个点都不变
    for (from, to, width) in [
      (CGPoint(x: 20, y: 20), CGPoint(x: 180, y: 150), CGFloat(4)),
      (CGPoint(x: 170.3, y: 30.7), CGPoint(x: 40.2, y: 60.9), 6),
      (CGPoint(x: 100, y: 100), CGPoint(x: 108, y: 104), 2),
    ] {
      let length = hypot(to.x - from.x, to.y - from.y)
      let head = min(length, width * 4)
      let wing = head * tan(28 * .pi / 180)
      let unit = CGPoint(x: (to.x - from.x) / length, y: (to.y - from.y) / length)
      let base = CGPoint(x: to.x - unit.x * head, y: to.y - unit.y * head)
      let beside = { (point: CGPoint, side: CGFloat) in
        CGPoint(x: point.x - unit.y * side, y: point.y + unit.x * side)
      }
      let (tail, neck) = (width * 0.15, min(width * 0.6, wing))
      let reference = CGMutablePath()
      reference.addLines(between: [
        beside(from, tail), beside(base, neck), beside(base, wing), to, beside(base, -wing),
        beside(base, -neck), beside(from, -tail),
      ])
      reference.closeSubpath()
      #expect(Annotation.arrowPath(from: from, to: to, width: width) == reference)
      #expect(Annotation.arrowPath(from: from, to: to, width: width, bend: .zero) == reference)
    }
  }

  @Test func curvedArrowDrawsAlongTheCurve() throws {
    let white = try Self.solid(gray: 1)
    let (from, to) = (CGPoint(x: 10, y: 20), CGPoint(x: 90, y: 20))
    // 几乎直的弯箭头（弯度远小于一个像素）和直箭头画出来一样：弯的轮廓在直的时候退化成同一个七边形，接缝处没有折角、错位
    let straight = try draw([Annotation(shape: .arrow(from: from, to: to))], over: white)
    let almost = try draw(
      [Annotation(shape: .arrow(from: from, to: to, bend: CGVector(dx: 0, dy: 1e-7)))], over: white)
    #expect(zip(straight.data, almost.data).allSatisfy { abs(Int($0) - Int($1)) <= 2 })
    // 手柄拖到 (50, 60)：弧线顶点上是红色的，弦中点上是白底；箭头沿弧线末端的走向（朝右下 63°）
    let bend = Annotation.curveBend(
      from: from, to: to, through: CGPoint(x: 50, y: 60), constrained: false)
    let curved = try draw([Annotation(shape: .arrow(from: from, to: to, bend: bend))], over: white)
    #expect(Array(curved(50, 59)[0..<3]) == [255, 59, 48])
    #expect(curved(50, 20)[1] > 240)
    #expect(Array(curved(87, 25)[0..<3]) == [255, 59, 48])  // 尖端往回沿切线 6 点：箭头里
    #expect(curved(83, 20)[1] > 150)  // 顺着弦往回 6 点：直箭头的箭头在这里，弯的不在
  }

  @Test func straightLineIsDrawnAsBefore() throws {
    // 直线还是原来那样描一段（圆头、线宽、同样的阴影），一个像素都不变；几乎直的弯直线（弯度远小于一个像素）看不出差别
    let white = try Self.solid(gray: 1)
    for (from, to, weight) in [
      (CGPoint(x: 20.3, y: 20.7), CGPoint(x: 80.2, y: 70.4), Annotation.Weight.small),
      (CGPoint(x: 10, y: 50), CGPoint(x: 90, y: 50), .medium),
      (CGPoint(x: 70.5, y: 15), CGPoint(x: 30, y: 85.25), .large),
    ] {
      let style = Annotation.Style(color: .blue, weight: weight)
      let drawn = try draw(
        [Annotation(shape: .line(from: from, to: to), style: style)], over: white)
      let reference = try Self.context()
      reference.draw(white, in: CGRect(origin: .zero, size: view))
      reference.setShadow(
        offset: .zero, blur: 3, color: NSColor.black.withAlphaComponent(0.28).cgColor)
      reference.setStrokeColor(Annotation.Palette.blue.color.cgColor)
      reference.setLineWidth(weight.lineWidth)
      reference.setLineCap(.round)
      reference.strokeLineSegments(between: [from, to])
      #expect(drawn.data == (try Pixels(try #require(reference.makeImage()))).data, "\(weight)")
      let almost = try draw(
        [
          Annotation(
            shape: .line(from: from, to: to, bend: CGVector(dx: 0, dy: 1e-7)), style: style)
        ],
        over: white)
      #expect(zip(drawn.data, almost.data).allSatisfy { abs(Int($0) - Int($1)) <= 2 }, "\(weight)")
    }
  }

  @Test func curvedLineDrawsAlongTheCurveInsideItsBounds() throws {
    // 手柄拖到 (50, 60)：弧线顶点上是红色的（线宽 4），弦中点上是白底；圆头的终点在弧线末端，顺着弦往回 6 点是白底
    let white = try Self.solid(gray: 1)
    let (from, to) = (CGPoint(x: 10, y: 20), CGPoint(x: 90, y: 20))
    let bend = Annotation.curveBend(
      from: from, to: to, through: CGPoint(x: 50, y: 60), constrained: false)
    let curved = try draw([Annotation(shape: .line(from: from, to: to, bend: bend))], over: white)
    #expect(Array(curved(50, 59)[0..<3]) == [255, 59, 48])
    #expect(curved(50, 20)[1] > 240)
    #expect(Array(curved(87, 25)[0..<3]) == [255, 59, 48])
    #expect(curved(83, 20)[1] > 150)
    // 各种弯法、粗细真画出来：墨迹（不透明度过半）都在外框里、连阴影都在 drawBounds 里（点中先按外框排除，局部重画按
    // drawBounds；外框多留 1 点给抗锯齿）
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    for weight in Annotation.Weight.allCases {
      for length: CGFloat in [10, 32, 80] {
        for bend in [
          CGVector(dx: 0, dy: 0.03), CGVector(dx: 0.25, dy: 0.05), CGVector(dx: -0.25, dy: -0.2),
          CGVector(dx: 0.1, dy: 0.6), CGVector(dx: 0.25, dy: 1.5), CGVector(dx: 0, dy: -3),
        ] {
          let (from, to) = (
            CGPoint(x: 20.3, y: 30.6), CGPoint(x: 20.3 + length * 0.6, y: 30.6 + length * 0.8)
          )
          let line = Annotation(
            shape: .line(from: from, to: to, bend: bend), style: .init(weight: weight))
          let frame = line.drawBounds.insetBy(dx: -10, dy: -10).integral
          let context = try #require(
            CGContext(
              data: nil, width: Int(frame.width), height: Int(frame.height), bitsPerComponent: 8,
              bytesPerRow: 0, space: space, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)
          )
          context.translateBy(x: -frame.minX, y: -frame.minY)
          Annotation.drawAll([line], in: context, image: white, viewSize: view, shadowScale: 1)
          let image = try #require(context.makeImage())
          let data = try Pixels(image).data
          let (ink, reach) = (
            line.bounds.insetBy(dx: -1, dy: -1), line.drawBounds.insetBy(dx: -1, dy: -1)
          )
          var stray = 0
          for row in 0..<image.height {
            for column in 0..<image.width {
              let alpha = data[row * image.bytesPerRow + column * 4 + 3]
              let center = CGPoint(
                x: frame.minX + CGFloat(column) + 0.5, y: frame.maxY - CGFloat(row) - 0.5)
              if alpha > 0 && !reach.contains(center) || alpha > 128 && !ink.contains(center) {
                stray += 1
              }
            }
          }
          #expect(stray == 0, "\(weight) \(length) \(bend)")
        }
      }
    }
  }

  @Test func curvedLineHookAtTheEndIsFullyDrawn() throws {
    // 手柄拖过终点 100 点、离弦 4.5 点松手：沿弦夹在 ¼，终点处是个很短的钩。2x 下画终点附近 40 × 40 点，理想描边（弧线 ±
    // 半个线宽）里离边缘半点以上的像素都要画满。整条交给 CG 描二次曲线时圆头下面挖掉一块；按 t 等分 8 段描时弦 2400 以上
    // 还挖得出来。弦 300 的是弦 1200 那条弯好后把终点拖近（相对弯度不变，钩跟着缩到四分之一）
    let white = try Self.solid(gray: 1)
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    let dragged = { (chord: CGFloat) in
      Annotation.curveBend(
        from: .zero, to: CGPoint(x: chord, y: 0), through: CGPoint(x: chord + 100, y: 4.5),
        constrained: false)
    }
    for weight in [Annotation.Weight.medium, .large] {
      for (chord, bend) in [
        (CGFloat(1200), dragged(1200)), (3000, dragged(3000)), (300, dragged(1200)),
      ] {
        #expect(bend.dx == Annotation.maxAlong)
        let (from, to) = (CGPoint(x: 50, y: 100), CGPoint(x: 50 + chord, y: 100))
        let line = Annotation(
          shape: .line(from: from, to: to, bend: bend), style: .init(weight: weight))
        let frame = CGRect(x: to.x - 20, y: to.y - 20, width: 40, height: 40)
        let context = try #require(
          CGContext(
            data: nil, width: 80, height: 80, bitsPerComponent: 8, bytesPerRow: 0, space: space,
            bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
        context.scaleBy(x: 2, y: 2)
        context.translateBy(x: -frame.minX, y: -frame.minY)
        Annotation.drawAll([line], in: context, image: white, viewSize: view, shadowScale: 2)
        let image = try #require(context.makeImage())
        let data = try Pixels(image).data
        let control = Annotation.curveControl(from: from, to: to, bend: bend)
        // 弧线上的点（采得粗只会把距离算大、少查几个像素，不会误报）
        let samples = (0...4000).map { step -> CGPoint in
          let t = CGFloat(step) / 4000
          let (a, b, c): (CGFloat, CGFloat, CGFloat) = ((1 - t) * (1 - t), 2 * (1 - t) * t, t * t)
          return CGPoint(
            x: a * from.x + b * control.x + c * to.x, y: a * from.y + b * control.y + c * to.y)
        }.filter { frame.insetBy(dx: -10, dy: -10).contains($0) }
        let half = weight.lineWidth / 2
        var missing = 0
        for row in 0..<image.height {
          for column in 0..<image.width {
            let center = CGPoint(
              x: frame.minX + (CGFloat(column) + 0.5) / 2, y: frame.maxY - (CGFloat(row) + 0.5) / 2)
            let distance =
              samples.lazy.map { hypot($0.x - center.x, $0.y - center.y) }.min() ?? .infinity
            if distance < half - 0.5 && data[row * image.bytesPerRow + column * 4 + 3] < 250 {
              missing += 1
            }
          }
        }
        #expect(missing == 0, "\(weight) \(chord)")
      }
    }
  }

  @Test func duplicateAndCounterNumbers() {
    let counter = Annotation(shape: .counter(3, center: CGPoint(x: 20, y: 20)))
    let copy = counter.duplicated()
    #expect(copy.id != counter.id && copy.style == counter.style)
    #expect(copy.shape == .counter(3, center: CGPoint(x: 32, y: 8)))  // 往右下偏 12（原点左下）
    #expect(counter.duplicated(offset: .zero).shape == counter.shape)
    #expect(Annotation.nextCounter(in: []) == 1)
    #expect(
      Annotation.nextCounter(in: [
        counter, Annotation(shape: .counter(1, center: .zero)),
        Annotation(shape: .rectangle(.zero)),
      ]) == 4)
  }

  @Test func stylesAreRememberedPerTool() throws {
    let suite = TestDefaults.name("AnnotationToolTests")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    let style = Annotation.Style(color: .blue, weight: .large, option: 2)
    let decoded = try JSONDecoder().decode(
      Annotation.Style.self, from: JSONEncoder().encode(style))
    #expect(decoded == style)
    // 第一次：红色中号、荧光笔黄色
    #expect(Annotation.Style.remembered(for: .arrow, in: defaults) == Annotation.Style())
    #expect(Annotation.Style().color == .red && Annotation.Style().weight == .medium)
    #expect(Annotation.Style.remembered(for: .highlighter, in: defaults).color == .yellow)
    Annotation.Style.remember(style, for: .text, in: defaults)
    Annotation.Style.remember(Annotation.Style(color: .green), for: .arrow, in: defaults)
    #expect(Annotation.Style.remembered(for: .text, in: defaults) == style)
    #expect(Annotation.Style.remembered(for: .arrow, in: defaults).color == .green)
    #expect(Annotation.Style.remembered(for: .rectangle, in: defaults) == Annotation.Style())
    // 存的是以 rawValue 字符串为键的 JSON 字典
    let data = try #require(defaults.data(forKey: Prefs.screenshotToolStyles))
    let saved = try JSONDecoder().decode([String: Annotation.Style].self, from: data)
    #expect(Set(saved.keys) == ["3", "7"])
    // 打码选过涂黑，下次就是涂黑（自动打码用托盘上这个样式，跟着它）
    Annotation.Style.remember(Annotation.Style(option: 2), for: .mosaic, in: defaults)
    #expect(Annotation.Style.remembered(for: .mosaic, in: defaults).option == 2)
  }

  // MARK: 绘制

  @Test func spotlightDimsOutsideItsHoleOnly() throws {
    let white = try Self.solid(gray: 1)
    let spot = Annotation(shape: .spotlight(CGRect(x: 20, y: 20, width: 40, height: 40)))
    let pixel = try draw([spot], over: white)
    #expect(pixel(40, 40)[0] == 255)  // 洞里不动
    #expect((120...135).contains(pixel(5, 5)[0]))  // 洞外压暗 0.5
    #expect((120...135).contains(pixel(90, 90)[0]))
    // 两个重叠的洞：重叠处仍是亮的（偶奇规则不能把它又压暗）；压暗程度取最后一个的档
    var deep = Annotation(shape: .spotlight(CGRect(x: 40, y: 40, width: 40, height: 40)))
    deep.style.weight = .large
    let both = try draw([spot, deep], over: white)
    #expect(both(50, 50)[0] == 255 && both(30, 30)[0] == 255 && both(70, 70)[0] == 255)
    #expect((80...95).contains(both(5, 5)[0]))  // 1 - 0.65
  }

  @Test func movingASpotlightOnlyRedrawsItsHoles() throws {
    // 标注层的局部重画：压暗的档没变时只重画新旧两个洞，结果和整块重画一样
    let white = try Self.solid(gray: 1)
    let old = Annotation(shape: .spotlight(CGRect(x: 10, y: 10, width: 30, height: 30)))
    var moved = old
    moved.shape = .spotlight(CGRect(x: 50, y: 40, width: 30, height: 30))
    #expect(Annotation.dimLevel(of: [old]) == Annotation.dimLevel(of: [moved]))
    #expect(Annotation.dimLevel(of: []) == nil)
    let context = try Self.context()
    Annotation.drawAll([old], in: context, image: white, viewSize: view, shadowScale: 1)
    for rect in [old.drawBounds, moved.drawBounds] {
      context.saveGState()
      context.clip(to: rect)
      context.clear(rect)
      Annotation.drawAll(
        [moved], in: context, image: white, viewSize: view, shadowScale: 1, dirty: rect)
      context.restoreGState()
    }
    let partial = try Pixels(try #require(context.makeImage()))
    #expect(partial.data == (try draw([moved], over: white, transparent: true)).data)
  }

  @Test func growingAPenOnlyRedrawsItsTail() throws {
    // 画笔边画边累点：只重画 penGrowth 给的那一截，结果和整条重画一样；不是接着画的（挪动、改样式、变短）给 nil
    let white = try Self.solid(gray: 1)
    let points = [
      CGPoint(x: 10, y: 10), CGPoint(x: 30, y: 70), CGPoint(x: 50, y: 20), CGPoint(x: 70, y: 60),
    ]
    let old = Annotation(shape: .pen(points))
    var grown = old
    grown.shape = .pen(points + [CGPoint(x: 80, y: 50)])
    let tail = try #require(grown.penGrowth(from: old))
    #expect(tail.minX > grown.drawBounds.minX + 30)
    let context = try Self.context()
    Annotation.drawAll([old], in: context, image: white, viewSize: view, shadowScale: 1)
    context.saveGState()
    context.clip(to: tail)
    context.clear(tail)
    Annotation.drawAll(
      [grown], in: context, image: white, viewSize: view, shadowScale: 1, dirty: tail)
    context.restoreGState()
    let partial = try Pixels(try #require(context.makeImage()))
    // 带阴影的整条重画和局部重画之间有 1/255 的舍入差（阴影按不同大小的缓冲模糊），看不出来
    let full = try draw([grown], over: white, transparent: true)
    #expect(zip(partial.data, full.data).allSatisfy { abs(Int($0) - Int($1)) <= 1 })
    var restyled = grown
    restyled.style.color = .blue
    #expect(restyled.penGrowth(from: old) == nil)
    #expect(grown.offset(by: CGSize(width: 1, height: 0)).penGrowth(from: old) == nil)
    #expect(old.penGrowth(from: grown) == nil)
  }

  @Test func spotlightDimsOnlyInsideTheSelection() throws {
    // 屏幕上压暗只在选区里（选区外有遮罩的蒙层）；洞伸出选区的那截不能反过来把选区外压暗
    let white = try Self.solid(gray: 1)
    let spot = Annotation(shape: .spotlight(CGRect(x: 40, y: 40, width: 50, height: 50)))
    let selection = CGRect(x: 10, y: 10, width: 60, height: 60)
    let render = { (selection: CGRect) throws -> CGContext in
      let context = try Self.context()
      Annotation.drawAll(
        [spot], in: context, image: white, viewSize: self.view, shadowScale: 1,
        spotlightBounds: selection)
      return context
    }
    let pixel = try Pixels(try #require(try render(selection).makeImage()))
    #expect(pixel(20, 20)[3] > 120)  // 选区里、洞外：压暗
    #expect(pixel(50, 50)[3] == 0 && pixel(5, 5)[3] == 0 && pixel(80, 80)[3] == 0)
    // 平移选区：只重画 dimChange 给的几条，和整块重画一样
    let moved = selection.offsetBy(dx: 7, dy: -4)
    let strips = Annotation.dimChange(from: selection, to: moved)
    #expect(strips.count == 4 && strips.allSatisfy { min($0.width, $0.height) <= 7 })
    let context = try render(selection)
    for strip in strips.map({ $0.insetBy(dx: -2, dy: -2) }) {
      context.saveGState()
      context.clip(to: strip)
      context.clear(strip)
      Annotation.drawAll(
        [spot], in: context, image: white, viewSize: view, shadowScale: 1, dirty: strip,
        spotlightBounds: moved)
      context.restoreGState()
    }
    let partial = try Pixels(try #require(context.makeImage()))
    #expect(partial.data == (try Pixels(try #require(try render(moved).makeImage()))).data)
    #expect(Annotation.dimChange(from: selection, to: selection).isEmpty)
  }

  @Test func onScreenSpotlightLayerMatchesExport() throws {
    // 屏幕上：冻结帧 → 标注层下面的压暗图层（spotlightDim 的偶奇路径）→ 标注层（只给垫底的马赛克、荧光笔补同样的压暗）；
    // 导出：冻结帧上一次 drawAll。叠出来要一样（拖选区时只换压暗图层的路径，不重画标注层）
    let base = try ScreenshotTests.image(size: 100) { context in
      for index in 0..<10 {
        context.setFillColor(
          CGColor(
            red: CGFloat(index) / 10, green: 1 - CGFloat(index) / 10, blue: 0.6, alpha: 1))
        context.fill(CGRect(x: 0, y: index * 10, width: 100, height: 10))
      }
    }
    let selection = CGRect(x: 5, y: 5, width: 90, height: 90)
    let annotations = [
      Annotation(shape: .mosaic(CGRect(x: 10, y: 10, width: 40, height: 30))),
      Annotation(
        shape: .highlighter(from: CGPoint(x: 10, y: 75), to: CGPoint(x: 90, y: 75)),
        style: .init(color: .yellow)),
      Annotation(shape: .rectangle(CGRect(x: 58, y: 15, width: 30, height: 30))),
      Annotation(shape: .spotlight(CGRect(x: 30, y: 30, width: 40, height: 30))),
    ]
    let export = try Self.context()
    export.draw(base, in: CGRect(origin: .zero, size: view))
    Annotation.drawAll(
      annotations, in: export, image: base, viewSize: view, shadowScale: 1,
      spotlightBounds: selection)
    let exported = try Pixels(try #require(export.makeImage()))

    let screen = try Self.context()
    screen.draw(base, in: CGRect(origin: .zero, size: view))
    let dim = try #require(
      Annotation.spotlightDim(annotations.filter { $0.tool == .spotlight }, bounds: selection))
    screen.setFillColor(CGColor(gray: 0, alpha: dim.alpha))
    screen.addPath(dim.path)
    screen.fillPath(using: .evenOdd)
    let layer = try Self.context()
    Annotation.drawAll(
      annotations, in: layer, image: base, viewSize: view, shadowScale: 1,
      spotlightBounds: selection, dimsUnderlaysOnly: true)
    screen.draw(try #require(layer.makeImage()), in: CGRect(origin: .zero, size: view))
    let onScreen = try Pixels(try #require(screen.makeImage()))
    // 马赛克里（洞外、洞里）、荧光笔上、矩形边上、洞里、洞外、选区外
    for (x, y) in [(15, 15), (40, 35), (20, 75), (60, 75), (58, 30), (50, 45), (80, 55), (2, 2)] {
      let delta = zip(onScreen(x, y), exported(x, y)).map { abs(Int($0) - Int($1)) }.max() ?? 0
      #expect(delta <= 2, "(\(x), \(y))")
    }
    // 整张：只有垫底标注的抗锯齿边上差一点
    let deltas = zip(onScreen.data, exported.data).map { abs(Int($0) - Int($1)) }
    #expect(deltas.filter { $0 > 2 }.count < 200, "\(deltas.max() ?? 0)")
  }

  @Test func haloMatchesShadow() throws {
    // 矩形、椭圆的阴影是垫在线下面的几圈描边（Annotation.strokeHalo，屏幕上不随图形大小变慢），样子要和别的工具用的
    // black 0.28 / blur 3 阴影一样：2x 位图里和真阴影逐像素比，最多差十几级（圆角处）
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    let render = { (body: (CGContext) -> Void) -> [UInt8] in
      let context = CGContext(
        data: nil, width: 600, height: 440, bitsPerComponent: 8, bytesPerRow: 600 * 4,
        space: space, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
      context.scaleBy(x: 2, y: 2)
      body(context)
      return Array(
        UnsafeBufferPointer(
          start: context.data!.bindMemory(to: UInt8.self, capacity: 600 * 440 * 4),
          count: 600 * 440 * 4))
    }
    let base = try #require(
      CGContext(
        data: nil, width: 8, height: 8, bitsPerComponent: 8, bytesPerRow: 0, space: space,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)?.makeImage())
    let box = CGRect(x: 40.3, y: 40.7, width: 200, height: 130)
    let rounded = CGPath(roundedRect: box, cornerWidth: 3, cornerHeight: 3, transform: nil)
    let oval = CGPath(ellipseIn: box, transform: nil)
    let cases: [(Annotation.Shape, CGPath, Annotation.Weight)] = [
      (.rectangle(box), rounded, .medium), (.ellipse(box), oval, .small),
      (.ellipse(box), oval, .large),
    ]
    for (shape, path, weight) in cases {
      let style = Annotation.Style(weight: weight)
      let drawn = render { context in
        Annotation.drawAll(
          [Annotation(shape: shape, style: style)], in: context, image: base,
          viewSize: CGSize(width: 300, height: 220), shadowScale: 2)
      }
      let shadowed = render { context in
        context.setShadow(
          offset: .zero, blur: 6, color: NSColor.black.withAlphaComponent(0.28).cgColor)
        context.setStrokeColor(style.color.color.cgColor)
        context.setLineWidth(weight.lineWidth)
        context.addPath(path)
        context.strokePath()
      }
      let worst = zip(drawn, shadowed).map { abs(Int($0) - Int($1)) }.max() ?? 0
      #expect(worst <= 20, "\(shape) \(weight)：差 \(worst)")
      // 阴影确实画了：线外半点处不是透明的
      let row = 440 - 1 - Int((box.maxY + weight.lineWidth / 2 + 0.5) * 2)
      let outside = row * 600 + Int(box.midX * 2)
      #expect(drawn[outside * 4 + 3] > 10, "\(shape) \(weight)")
    }
  }

  @Test func bandedDrawingMatchesWholeDraw() throws {
    // 大的箭头、直线、荧光笔切成不重叠的细条各画一遍（Annotation.bands），和整块画一样：斜线 CG 按裁剪区大小栅格化本来就
    // 差零点几像素（局部重画也一样），只比墨迹总量——切条漏了一截的话总量会少一大块。矩形、椭圆不切条（见 haloMatchesShadow）
    let size = CGSize(width: 1200, height: 800)
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    let bitmap = {
      CGContext(
        data: nil, width: 1200, height: 800, bitsPerComponent: 8, bytesPerRow: 1200 * 4,
        space: space, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)
    }
    let base = try #require(bitmap()?.makeImage())
    let cases: [(Annotation, exact: Bool)] = [
      (
        Annotation(
          shape: .arrow(from: CGPoint(x: 100, y: 100), to: CGPoint(x: 1100, y: 700)),
          style: .init(weight: .large)), false
      ),
      (
        // 弯箭头鼓出两端围成的框：切条要沿着弧线切，漏了鼓出来的那截墨迹总量会少一大块
        Annotation(
          shape: .arrow(
            from: CGPoint(x: 100, y: 150), to: CGPoint(x: 1100, y: 250),
            bend: CGVector(dx: 0.1, dy: 0.4)),
          style: .init(weight: .large)), false
      ),
      (
        Annotation(shape: .line(from: CGPoint(x: 100, y: 700), to: CGPoint(x: 1100, y: 100))), false
      ),
      (
        // 弯直线同弯箭头：沿着弧线切
        Annotation(
          shape: .line(
            from: CGPoint(x: 100, y: 150), to: CGPoint(x: 1100, y: 250),
            bend: CGVector(dx: -0.1, dy: 0.4)),
          style: .init(color: .blue, weight: .large)), false
      ),
      (
        Annotation(
          shape: .highlighter(from: CGPoint(x: 100, y: 100), to: CGPoint(x: 1100, y: 700)),
          style: .init(color: .yellow)), false
      ),
    ]
    let saved = Annotation.bandingArea
    defer { Annotation.bandingArea = saved }
    for (annotation, exact) in cases {
      var renders: [CGContext] = []
      for area in [CGFloat.infinity, 250_000] {
        Annotation.bandingArea = area
        let context = try #require(bitmap())
        Annotation.drawAll(
          [annotation], in: context, image: base, viewSize: size, shadowScale: 1)
        renders.append(context)
      }
      let count = 1200 * 800 * 4
      let whole = try #require(renders[0].data).bindMemory(to: UInt8.self, capacity: count)
      let banded = try #require(renders[1].data).bindMemory(to: UInt8.self, capacity: count)
      var (maxDelta, wholeMass, bandedMass) = (0, 0, 0)
      for index in 0..<count {
        let (a, b) = (Int(whole[index]), Int(banded[index]))
        maxDelta = max(maxDelta, abs(a - b))
        wholeMass += a
        bandedMass += b
      }
      if exact { #expect(maxDelta <= 1, "\(annotation.tool)") }
      #expect(abs(wholeMass - bandedMass) * 200 < wholeMass, "\(annotation.tool)")
    }
  }

  @Test func hitTestingFollowsPaintOrder() {
    // 后加的马赛克画在矩形下面：点矩形的边拿到矩形；序号压在后画的矩形上面：点序号拿到序号
    let rectangle = Annotation(shape: .rectangle(CGRect(x: 50, y: 10, width: 40, height: 80)))
    let mosaic = Annotation(shape: .mosaic(CGRect(x: 0, y: 0, width: 100, height: 100)))
    let counter = Annotation(shape: .counter(1, center: CGPoint(x: 50, y: 50)))
    #expect(
      Annotation.topmost(in: [rectangle, mosaic], at: CGPoint(x: 50, y: 30))?.id == rectangle.id)
    #expect(
      Annotation.topmost(in: [rectangle, mosaic], at: CGPoint(x: 20, y: 30))?.id == mosaic.id)
    #expect(
      Annotation.topmost(in: [counter, rectangle, mosaic], at: CGPoint(x: 50, y: 50))?.id
        == counter.id)
    // 同一层后画的在上
    let later = Annotation(shape: .rectangle(CGRect(x: 50, y: 20, width: 10, height: 10)))
    #expect(Annotation.topmost(in: [rectangle, later], at: CGPoint(x: 50, y: 25))?.id == later.id)
    #expect(Annotation.topmost(in: [rectangle], at: CGPoint(x: 70, y: 50)) == nil)
  }

  @Test func countersAreDrawnOnTop() throws {
    let white = try Self.solid(gray: 1)
    let counter = Annotation(
      shape: .counter(1, center: CGPoint(x: 50, y: 50)),
      style: .init(color: .red, weight: .large))
    // 后画的黑色粗矩形左边线穿过序号圆
    let rectangle = Annotation(
      shape: .rectangle(CGRect(x: 50, y: 10, width: 40, height: 80)),
      style: .init(color: .black, weight: .large))
    let pixel = try draw([counter, rectangle], over: white)
    #expect(Array(pixel(50, 62)[0..<3]) == [255, 59, 48])  // 圆里、数字外：还是序号的红
    #expect(pixel(50, 20)[0] < 30)  // 圆外是矩形的黑边
  }

  @Test func blurMosaicDiffersFromPixelMosaic() async throws {
    let image = try ScreenshotTests.render(["Secret password 12345"])
    let viewSize = CGSize(width: 600, height: 60)
    let full = CGRect(x: 0, y: 0, width: image.width, height: image.height)
    var blur = Annotation.Style()
    blur.option = 1
    let pixelated = try #require(
      Annotation.render(
        [Annotation(shape: .mosaic(CGRect(origin: .zero, size: viewSize)))], over: image,
        pixelRect: full, viewSize: viewSize))
    let blurred = try #require(
      Annotation.render(
        [Annotation(shape: .mosaic(CGRect(origin: .zero, size: viewSize)), style: blur)],
        over: image, pixelRect: full, viewSize: viewSize))
    let pixelData = try #require(pixelated.dataProvider?.data as Data?)
    let blurData = try #require(blurred.dataProvider?.data as Data?)
    #expect(pixelData != blurData)
    // 模糊是平滑的（2026-11-12 拍板 C2：先缩小再高斯）：同一行相邻像素不会有像素块那样的硬台阶
    func steepest(_ image: CGImage, _ data: Data) -> Int {
      let row = image.height / 2 * image.bytesPerRow
      return (0..<(image.width - 1)).map { x in
        abs(Int(data[row + x * 4 + 1]) - Int(data[row + (x + 1) * 4 + 1]))
      }.max() ?? 0
    }
    #expect(steepest(blurred, blurData) < 24 && steepest(pixelated, pixelData) > 40)
    // 三档模糊都得认不出原来的字（打码的本意；弱档也要，拍板 C3）
    for weight in Annotation.Weight.allCases {
      blur.weight = weight
      let masked = try #require(
        Annotation.render(
          [Annotation(shape: .mosaic(CGRect(origin: .zero, size: viewSize)), style: blur)],
          over: image, pixelRect: full, viewSize: viewSize))
      let text = await OCR.recognizeLines(in: masked).map { OCR.text($0, joined: false) } ?? ""
      #expect(!text.contains("Secret") && !text.contains("12345"), "\(weight)：\(text)")
      // 反锐化 + 提对比度之后也认不出（评审的还原手法：格子太细时 28 pt 的字弱档能认回大半）
      let input = CIImage(cgImage: masked)
      let sharpened = input.clampedToExtent()
        .applyingFilter(
          "CIUnsharpMask",
          parameters: ["inputRadius": weight.blurRadius, "inputIntensity": 3.0]
        )
        .cropped(to: input.extent)
        .applyingFilter("CIColorControls", parameters: ["inputContrast": 2.5])
      let attacked = try #require(CIContext().createCGImage(sharpened, from: input.extent))
      let recovered =
        await OCR.recognizeLines(in: attacked).map { OCR.text($0, joined: false) } ?? ""
      #expect(
        !recovered.contains("Secret") && !recovered.contains("12345"), "锐化 \(weight)：\(recovered)")
    }
    #expect(
      Annotation.Style.remembered(for: .mosaic, in: UserDefaults(suiteName: "never-written")!)
        .option == 1)
  }

  /// 矩形 / 椭圆的「不透明」（2026-12-21）：里面一点也透不出底下的图——黑底、白底上画出来逐像素一样；「实心」照旧透
  @Test func opaqueBoxesHideWhatIsUnder() throws {
    let box = CGRect(x: 20, y: 30, width: 60, height: 40)
    let inner = CGRect(x: 40, y: 45, width: 20, height: 10)  // 椭圆里面、离描边远的一块
    let bases = [try Self.solid(gray: 0), try Self.solid(gray: 1)]
    for shape in [Annotation.Shape.rectangle(box), .ellipse(box)] {
      for option in [1, 2] {
        let outputs = try bases.map { base in
          try Pixels(
            try #require(
              Annotation.render(
                [Annotation(shape: shape, style: .init(color: .blue, option: option))], over: base,
                pixelRect: CGRect(x: 0, y: 0, width: 100, height: 100),
                viewSize: CGSize(width: 100, height: 100))))
        }
        var same = true
        for y in Int(inner.minY)..<Int(inner.maxY) {
          for x in Int(inner.minX)..<Int(inner.maxX) where outputs[0](x, y) != outputs[1](x, y) {
            same = false
          }
        }
        #expect(same == (option == 2), "\(shape) option \(option)")
      }
    }
  }

  /// 涂黑（issue #105）：导出的图里那一块每个像素都是纯黑，不留一个原图的像素；小数坐标的框（自动打码的框就是）往外取整盖满，
  /// 2x、1.5x（外接屏）都一样；框外的像素一个不动
  @Test func blackOutCoversEveryPixelOfTheBox() throws {
    let viewSize = CGSize(width: 80, height: 50)
    let box = CGRect(x: 10.3, y: 7.7, width: 41.45, height: 19.2)
    for scale in [2.0, 1.5] {
      let base = try Self.noise(
        width: Int(viewSize.width * scale), height: Int(viewSize.height * scale))
      let output = try Pixels(
        try #require(
          Annotation.render(
            [Annotation(shape: .mosaic(box), style: .init(weight: .small, option: 2))], over: base,
            pixelRect: CGRect(x: 0, y: 0, width: base.width, height: base.height),
            viewSize: viewSize)))
      let original = try Pixels(base)
      let covered = CGRect(
        x: box.minX * scale, y: box.minY * scale, width: box.width * scale,
        height: box.height * scale
      ).integral
      var black = 0
      var leaks: [String] = []
      for y in 0..<base.height {
        for x in 0..<base.width {
          let inside = covered.contains(CGPoint(x: Double(x) + 0.5, y: Double(y) + 0.5))
          if inside { black += 1 }
          if output(x, y) != (inside ? [0, 0, 0, 255] : original(x, y)) {
            leaks.append("(\(x), \(y))")
          }
        }
      }
      #expect(black == Int(covered.width * covered.height) && black > 0)
      #expect(leaks.isEmpty, "\(scale)x：\(leaks.prefix(8))")
    }
  }

  /// 涂黑同样打进截图历史存下的原图、不进标注（同模糊、像素，第四轮体检 E6）：回头编辑也挪不开
  @Test func blackOutIsBakedIntoTheStoredOriginal() throws {
    let original = try Self.noise(width: 80, height: 80)
    let blackOut = Annotation(
      shape: .mosaic(CGRect(x: 5, y: 5, width: 10, height: 10)), style: .init(option: 2))
    let box = Annotation(shape: .rectangle(CGRect(x: 20, y: 20, width: 10, height: 10)))
    let baked = ShotHistory.bakingMosaics(original, annotations: [blackOut, box], scale: 2)
    #expect(baked.annotations == [box])
    let pixels = try Pixels(baked.image)
    #expect(pixels(10, 10) == [0, 0, 0, 255] && pixels(29, 29) == [0, 0, 0, 255])
    #expect(pixels(30, 30) == (try Pixels(original))(30, 30))
  }

  /// 没有一个纯黑像素的底图（sRGB，每个通道 40–239）：原图的像素漏出来就看得出
  private static func noise(width: Int, height: Int) throws -> CGImage {
    let context = try #require(
      CGContext(
        data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue
          | CGBitmapInfo.byteOrder32Little.rawValue))
    for y in 0..<height {
      for x in 0..<width {
        context.setFillColor(
          red: CGFloat((x * 37 + y * 11) % 200 + 40) / 255,
          green: CGFloat((x * 13 + y * 53) % 200 + 40) / 255,
          blue: CGFloat((x * 7 + y * 29) % 200 + 40) / 255, alpha: 1)
        context.fill(CGRect(x: x, y: y, width: 1, height: 1))
      }
    }
    return try #require(context.makeImage())
  }

  @Test func highlighterLooksTheSameOnScreenAndInExport() throws {
    // 左半黑、右半白；黄色荧光笔横穿。导出直接画在底图上，屏幕上画在透明的标注层、再叠到冻结帧上
    let base = try ScreenshotTests.image(size: 100) { context in
      context.setFillColor(CGColor(gray: 1, alpha: 1))
      context.fill(CGRect(x: 0, y: 0, width: 100, height: 100))
      context.setFillColor(CGColor(gray: 0, alpha: 1))
      context.fill(CGRect(x: 0, y: 0, width: 50, height: 100))
    }
    let marker = Annotation(
      shape: .highlighter(from: CGPoint(x: 10, y: 50), to: CGPoint(x: 90, y: 50)),
      style: .init(color: .yellow))
    let exported = try draw([marker], over: base)
    #expect(exported(25, 50)[0] < 10)  // 黑字上还是黑的（正片叠底）
    #expect(exported(75, 50)[2] < 180 && exported(75, 50)[0] > 240)  // 白底变黄
    let layer = try draw([marker], over: base, transparent: true)
    let onScreen = try Self.composite(layer.image, over: base)
    for x in [25, 75] {
      let delta = zip(onScreen(x, 50), exported(x, 50)).map { abs(Int($0) - Int($1)) }.max() ?? 0
      #expect(delta <= 2, "x = \(x)")
    }
  }

  @Test func textOptionsDrawOutlineAndPlate() throws {
    let white = try Self.solid(gray: 1)
    let origin = CGPoint(x: 20, y: 60)
    let frame = Annotation.textFrame("字", origin: origin, size: 20)
    var plate = Annotation.Style(color: .blue)
    plate.option = 2
    let plated = try draw(
      [Annotation(shape: .text("字", origin: origin), style: plate)], over: white)
    // 色块在文字框左边留的 6 点里；无底的那里还是白的
    #expect(Array(plated(Int(frame.minX) - 5, Int(frame.midY))[0..<3]) == [0, 122, 255])
    let plain = try draw([Annotation(shape: .text("字", origin: origin))], over: white)
    #expect(plain(Int(frame.minX) - 5, Int(frame.midY))[2] > 240)
    #expect(
      Annotation(shape: .text("字", origin: origin), style: plate).bounds.contains(
        Annotation.textPlate(frame)))
  }

  // MARK: 工具

  /// 100×100 点、1x 的 sRGB 位图：先铺底图（transparent 时不铺，模拟屏幕上透明的标注层），再 drawAll。
  /// 返回按视图坐标（原点左下）取 RGBA 的函数，image 是画完的图
  private func draw(_ annotations: [Annotation], over base: CGImage, transparent: Bool = false)
    throws -> Pixels
  {
    let context = try Self.context()
    if !transparent { context.draw(base, in: CGRect(origin: .zero, size: view)) }
    Annotation.drawAll(annotations, in: context, image: base, viewSize: view, shadowScale: 1)
    return try Pixels(try #require(context.makeImage()))
  }

  struct Pixels {
    let image: CGImage
    let data: Data

    init(_ image: CGImage) throws {
      self.image = image
      data = try #require(image.dataProvider?.data as Data?)
    }

    func callAsFunction(_ x: Int, _ y: Int) -> [UInt8] {
      let offset = (image.height - 1 - y) * image.bytesPerRow + x * 4
      return Array(data[offset..<offset + 4])
    }
  }

  private static func context() throws -> CGContext {
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    return try #require(
      CGContext(
        data: nil, width: 100, height: 100, bitsPerComponent: 8, bytesPerRow: 0, space: space,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
  }

  private static func solid(gray: CGFloat) throws -> CGImage {
    try ScreenshotTests.image(size: 100) { context in
      context.setFillColor(CGColor(gray: gray, alpha: 1))
      context.fill(CGRect(x: 0, y: 0, width: 100, height: 100))
    }
  }

  private static func composite(_ layer: CGImage, over base: CGImage) throws -> Pixels {
    let context = try context()
    context.draw(base, in: CGRect(x: 0, y: 0, width: 100, height: 100))
    context.draw(layer, in: CGRect(x: 0, y: 0, width: 100, height: 100))
    return try Pixels(try #require(context.makeImage()))
  }
}

/// 能弯的两种（箭头、直线）走同一套断言（AnnotationEditingTests 也用）
extension Annotation.Shape {
  static func bendable(
    _ tool: Annotation.Tool, from: CGPoint, to: CGPoint, bend: CGVector = .zero
  ) -> Self {
    tool == .line ? .line(from: from, to: to, bend: bend) : .arrow(from: from, to: to, bend: bend)
  }

  /// 两端和弯度；不能弯的是 nil
  var curve: (from: CGPoint, to: CGPoint, bend: CGVector)? {
    switch self {
    case .arrow(let from, let to, let bend), .line(let from, let to, let bend): (from, to, bend)
    default: nil
    }
  }
}
