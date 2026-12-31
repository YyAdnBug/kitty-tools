// 功能图标的生成脚本（2026-10-30 拍板 D1）：icons/feature/kitty.*.svg 是 mac 和 Windows 共用的唯一来源，
// 这里把每个图标里的填充、线条和虚线都描成面、合成一条路径，再出两边要的格式：
//   mac      → macos/KittyTools/Resources/Assets.xcassets/FeatureIcons/<名字>.symbolset（自定义符号模板，只放 Regular-M）
//   windows  → windows/KittyTools/Shell/FeatureIcons.cs（24 格坐标的路径数据）
//   ui       → icons/ui/*.svg + icons/finder/*.svg，照 icons/ui/codepoints.txt 的码点做成 Windows 的图标字体
//              （按钮、菜单、色块里别的那些；自己画的，和 mac 上的符号一一对应、大小和位置照它）
//              → windows/KittyTools/Resources/KittyIcons.ttf + windows/KittyTools/Shell/IconPaths.cs（不走字体的地方用的路径）
// 用法（仓库根目录）：swift icons/build-icons.swift mac | windows | ui（可以几个一起）
// （main 上的 windows/ 是旧快照，只在 windows-wip 上出 windows 那份）
// 只用 Foundation + CoreGraphics（路径的并集要 macOS 13）。自检：每个图标合成后的路径和逐个元素直接画的样子逐像素比，
// 再比非零 / 奇偶两种填充规则，差太多就报错退出。
// SVG 只认这套图标用到的：path（M L H V C Q A Z，大小写都认）、rect、circle、g；fill / stroke / stroke-width /
// stroke-linecap / stroke-linejoin / stroke-dasharray / fill-rule，写在 g 上也继承；transform 只认 rotate(a [cx cy])
// 和等比的 matrix(k 0 0 k x y)。白色（#fff）的一笔是从它下面的里挖掉。

import CoreGraphics
import CoreText
import Foundation

func fail(_ message: String) -> Never {
  FileHandle.standardError.write(Data("build-icons: \(message)\n".utf8))
  exit(1)
}

/// 一个元素怎么画（从外层 g 继承下来）
struct Paint {
  var fill = true  // SVG 默认填黑
  var stroke = false
  var width: CGFloat = 1
  var cap = CGLineCap.butt
  var join = CGLineJoin.miter
  var dash: [CGFloat] = []
  var evenOdd = false
  var cut = false  // 白色：挖掉
  var transform = CGAffineTransform.identity
}

struct Piece {
  let path: CGPath
  let paint: Paint
}

// MARK: 读 SVG

final class Reader: NSObject, XMLParserDelegate {
  private var stack = [Paint()]
  private var inTitle = false
  private(set) var pieces: [Piece] = []
  private(set) var title = ""

  func parser(
    _ parser: XMLParser, didStartElement name: String, namespaceURI: String?,
    qualifiedName: String?, attributes a: [String: String]
  ) {
    var paint = stack.last!
    apply(a, to: &paint)
    stack.append(paint)
    switch name {
    case "svg", "g": break
    case "title": inTitle = true
    case "path": add(SVGPath.parse(a["d"] ?? ""), paint)
    case "rect":
      let rect = CGRect(
        x: number(a["x"]), y: number(a["y"]), width: number(a["width"]),
        height: number(a["height"]))
      let radius = min(number(a["rx"] ?? a["ry"]), rect.width / 2, rect.height / 2)
      add(
        CGPath(roundedRect: rect, cornerWidth: radius, cornerHeight: radius, transform: nil), paint)
    case "circle":
      let r = number(a["r"])
      add(
        CGPath(
          ellipseIn: CGRect(x: number(a["cx"]) - r, y: number(a["cy"]) - r, width: r * 2, height: r * 2),
          transform: nil), paint)
    default: fail("不认识的元素 <\(name)>")
    }
  }

  func parser(
    _ parser: XMLParser, didEndElement name: String, namespaceURI: String?, qualifiedName: String?
  ) {
    stack.removeLast()
    if name == "title" { inTitle = false }
  }

  func parser(_ parser: XMLParser, foundCharacters string: String) {
    if inTitle { title += string }
  }

  private func add(_ path: CGPath, _ paint: Paint) {
    var transform = paint.transform
    var paint = paint
    paint.width *= sqrt(abs(transform.a * transform.d - transform.b * transform.c))
    pieces.append(Piece(path: path.copy(using: &transform) ?? path, paint: paint))
  }

  private func apply(_ a: [String: String], to paint: inout Paint) {
    if let v = a["fill"] { paint.fill = v != "none" }
    if a["fill"] != nil || a["stroke"] != nil { paint.cut = a["fill"] == "#fff" || a["stroke"] == "#fff" }
    if let v = a["stroke"] { paint.stroke = v != "none" }
    if let v = a["stroke-width"] { paint.width = number(v) }
    if let v = a["stroke-linecap"] { paint.cap = ["round": .round, "square": .square][v] ?? .butt }
    if let v = a["stroke-linejoin"] { paint.join = ["round": .round, "bevel": .bevel][v] ?? .miter }
    if let v = a["stroke-dasharray"] { paint.dash = numbers(v) }
    if let v = a["fill-rule"] { paint.evenOdd = v == "evenodd" }
    if let v = a["transform"] { paint.transform = transform(v).concatenating(paint.transform) }
  }

  private func transform(_ text: String) -> CGAffineTransform {
    if text.hasPrefix("matrix(") {
      let v = numbers(String(text.dropFirst("matrix(".count).dropLast()))
      guard v.count == 6, v[0] == v[3], v[1] == 0, v[2] == 0 else { fail("matrix 只认等比缩放：\(text)") }
      return CGAffineTransform(a: v[0], b: 0, c: 0, d: v[3], tx: v[4], ty: v[5])
    }
    guard text.hasPrefix("rotate(") else { fail("transform 只认 rotate、matrix：\(text)") }
    let v = numbers(String(text.dropFirst("rotate(".count).dropLast()))
    let (cx, cy) = v.count == 3 ? (v[1], v[2]) : (0, 0)
    return CGAffineTransform(translationX: -cx, y: -cy)
      .concatenating(CGAffineTransform(rotationAngle: v[0] * .pi / 180))
      .concatenating(CGAffineTransform(translationX: cx, y: cy))
  }
}

func number(_ text: String?) -> CGFloat { CGFloat(Double(text ?? "0") ?? 0) }

func numbers(_ text: String) -> [CGFloat] {
  text.split(whereSeparator: { $0 == " " || $0 == "," }).map { number(String($0)) }
}

/// SVG 的路径语法 → CGPath（弧线换成三次贝塞尔）
enum SVGPath {
  enum Token { case command(Character), value(CGFloat) }

  static func tokens(_ d: String) -> [Token] {
    var out: [Token] = []
    var chars = Array(d)[...]
    while let c = chars.first {
      if "MmLlHhVvCcQqAaZz".contains(c) {
        out.append(.command(c))
        chars = chars.dropFirst()
      } else if c == "-" || c == "+" || c == "." || c.isNumber {
        var text = String(c)
        chars = chars.dropFirst()
        var seenDot = c == "."
        while let n = chars.first {
          if n.isNumber {
            text.append(n)
          } else if n == ".", !seenDot {
            seenDot = true
            text.append(n)
          } else if n == "e" || n == "E" {
            text.append(n)
            chars = chars.dropFirst()
            if let sign = chars.first, sign == "-" || sign == "+" { text.append(sign) } else { continue }
          } else {
            break
          }
          chars = chars.dropFirst()
        }
        guard let value = Double(text) else { fail("读不懂的数：\(text)") }
        out.append(.value(CGFloat(value)))
      } else if c == " " || c == "," || c == "\n" || c == "\t" {
        chars = chars.dropFirst()
      } else {
        fail("路径里不认识的字符：\(c)")
      }
    }
    return out
  }

  static func parse(_ d: String) -> CGPath {
    let tokens = tokens(d)
    let path = CGMutablePath()
    var index = 0
    var command: Character = " "
    var current = CGPoint.zero
    var start = CGPoint.zero

    func value() -> CGFloat {
      guard index < tokens.count, case .value(let v) = tokens[index] else { fail("路径少了数：\(d)") }
      index += 1
      return v
    }

    while index < tokens.count {
      if case .command(let c) = tokens[index] {
        command = c
        index += 1
      } else if command == "Z" || command == "z" || command == " " {
        fail("路径里多出来的数：\(d)")
      }
      let relative = command.isLowercase
      func point() -> CGPoint {
        let x = value()
        let y = value()
        return relative ? CGPoint(x: current.x + x, y: current.y + y) : CGPoint(x: x, y: y)
      }
      switch command.uppercased() {
      case "M":
        current = point()
        start = current
        path.move(to: current)
        command = relative ? "l" : "L"  // 后面跟着的数当直线
      case "L":
        current = point()
        path.addLine(to: current)
      case "H":
        let x = value()
        current.x = relative ? current.x + x : x
        path.addLine(to: current)
      case "V":
        let y = value()
        current.y = relative ? current.y + y : y
        path.addLine(to: current)
      case "C":
        let c1 = point()
        let c2 = point()
        let end = point()
        path.addCurve(to: end, control1: c1, control2: c2)
        current = end
      case "Q":
        let control = point()
        let end = point()
        path.addQuadCurve(to: end, control: control)
        current = end
      case "A":
        let rx = value()
        let ry = value()
        let degrees = value()
        let large = value() != 0
        let sweep = value() != 0
        let end = point()
        arc(path, from: current, to: end, rx: rx, ry: ry, degrees: degrees, large: large, sweep: sweep)
        current = end
      case "Z":
        path.closeSubpath()
        current = start
      default:
        fail("不认识的路径命令 \(command)")
      }
    }
    return path
  }

  /// SVG 规范 F.6.5 的端点式 → 圆心式，按每段不超过 90° 切成三次贝塞尔
  static func arc(
    _ path: CGMutablePath, from p0: CGPoint, to p1: CGPoint, rx: CGFloat, ry: CGFloat,
    degrees: CGFloat, large: Bool, sweep: Bool
  ) {
    var rx = abs(rx)
    var ry = abs(ry)
    guard rx > 0, ry > 0, p0 != p1 else { return path.addLine(to: p1) }
    let phi = degrees * .pi / 180
    let cosPhi = cos(phi)
    let sinPhi = sin(phi)
    let dx = (p0.x - p1.x) / 2
    let dy = (p0.y - p1.y) / 2
    let x1 = cosPhi * dx + sinPhi * dy
    let y1 = -sinPhi * dx + cosPhi * dy
    let lambda = x1 * x1 / (rx * rx) + y1 * y1 / (ry * ry)
    if lambda > 1 {
      rx *= sqrt(lambda)
      ry *= sqrt(lambda)
    }
    let numerator = rx * rx * ry * ry - rx * rx * y1 * y1 - ry * ry * x1 * x1
    let denominator = rx * rx * y1 * y1 + ry * ry * x1 * x1
    var coefficient = sqrt(max(0, numerator / denominator))
    if large == sweep { coefficient = -coefficient }
    let cx1 = coefficient * rx * y1 / ry
    let cy1 = -coefficient * ry * x1 / rx
    let cx = cosPhi * cx1 - sinPhi * cy1 + (p0.x + p1.x) / 2
    let cy = sinPhi * cx1 + cosPhi * cy1 + (p0.y + p1.y) / 2
    func angle(_ ux: CGFloat, _ uy: CGFloat, _ vx: CGFloat, _ vy: CGFloat) -> CGFloat {
      atan2(ux * vy - uy * vx, ux * vx + uy * vy)
    }
    let theta = angle(1, 0, (x1 - cx1) / rx, (y1 - cy1) / ry)
    var delta = angle((x1 - cx1) / rx, (y1 - cy1) / ry, (-x1 - cx1) / rx, (-y1 - cy1) / ry)
    if !sweep, delta > 0 { delta -= 2 * .pi } else if sweep, delta < 0 { delta += 2 * .pi }
    let segments = max(1, Int(ceil(abs(delta) / (.pi / 2) - 1e-9)))
    let step = delta / CGFloat(segments)
    let k = 4 / 3 * tan(step / 4)
    func on(_ t: CGFloat) -> CGPoint {
      CGPoint(
        x: cx + rx * cos(t) * cosPhi - ry * sin(t) * sinPhi,
        y: cy + rx * cos(t) * sinPhi + ry * sin(t) * cosPhi)
    }
    func tangent(_ t: CGFloat) -> CGPoint {
      CGPoint(
        x: -rx * sin(t) * cosPhi - ry * cos(t) * sinPhi,
        y: -rx * sin(t) * sinPhi + ry * cos(t) * cosPhi)
    }
    var t = theta
    for segment in 0..<segments {
      let next = t + step
      let a = on(t)
      let b = segment == segments - 1 ? p1 : on(next)
      let da = tangent(t)
      let db = tangent(next)
      path.addCurve(
        to: b, control1: CGPoint(x: a.x + k * da.x, y: a.y + k * da.y),
        control2: CGPoint(x: b.x - k * db.x, y: b.y - k * db.y))
      t = next
    }
  }
}

// MARK: 合成和自检

/// 一块描成面：填充按它的规则规整，线条（含虚线）描边
func outlines(_ piece: Piece) -> [CGPath] {
  var out: [CGPath] = []
  let paint = piece.paint
  if paint.fill { out.append(piece.path.normalized(using: paint.evenOdd ? .evenOdd : .winding)) }
  if paint.stroke {
    let line =
      paint.dash.isEmpty ? piece.path : piece.path.copy(dashingWithPhase: 0, lengths: paint.dash)
    out.append(
      line.copy(
        strokingWithWidth: paint.width, lineCap: paint.cap, lineJoin: paint.join, miterLimit: 4
      ).normalized())
  }
  return out
}

func merge(_ pieces: [Piece]) -> CGPath {
  var merged: CGPath?
  for piece in pieces {
    for shape in outlines(piece) {
      guard let below = merged else {
        merged = shape
        continue
      }
      merged = piece.paint.cut ? below.subtracting(shape) : below.union(shape)
    }
  }
  guard let merged else { fail("空图标") }
  return merged
}

/// 画成 240 × 240 的图，返回每个像素有多少墨（0–255）
func coverage(_ draw: (CGContext) -> Void) -> [Int] {
  let side = 240
  let context = CGContext(
    data: nil, width: side, height: side, bitsPerComponent: 8, bytesPerRow: side,
    space: CGColorSpaceCreateDeviceGray(), bitmapInfo: CGImageAlphaInfo.none.rawValue)!
  context.setFillColor(gray: 1, alpha: 1)
  context.fill(CGRect(x: 0, y: 0, width: side, height: side))
  context.scaleBy(x: 10, y: 10)
  context.setFillColor(gray: 0, alpha: 1)
  context.setStrokeColor(gray: 0, alpha: 1)
  draw(context)
  let pixels = context.data!.assumingMemoryBound(to: UInt8.self)
  return (0..<side * side).map { 255 - Int(pixels[$0]) }
}

/// 两张图差了几成（按墨的多少算）
func mismatch(_ a: [Int], _ b: [Int]) -> Double {
  let ink = zip(a, b).reduce(0) { $0 + max($1.0, $1.1) }
  return ink == 0 ? 1 : Double(zip(a, b).reduce(0) { $0 + abs($1.0 - $1.1) }) / Double(ink)
}

func check(_ name: String, _ pieces: [Piece], _ merged: CGPath) {
  let reference = coverage { context in
    for piece in pieces {
      let paint = piece.paint
      context.setFillColor(gray: paint.cut ? 1 : 0, alpha: 1)
      context.setStrokeColor(gray: paint.cut ? 1 : 0, alpha: 1)
      if paint.fill {
        context.addPath(piece.path)
        context.fillPath(using: paint.evenOdd ? .evenOdd : .winding)
      }
      if paint.stroke {
        context.setLineWidth(paint.width)
        context.setLineCap(paint.cap)
        context.setLineJoin(paint.join)
        context.setMiterLimit(4)
        context.setLineDash(phase: 0, lengths: paint.dash)
        context.addPath(piece.path)
        context.strokePath()
      }
    }
  }
  let winding = coverage { $0.addPath(merged); $0.fillPath(using: .winding) }
  let evenOdd = coverage { $0.addPath(merged); $0.fillPath(using: .evenOdd) }
  let drift = mismatch(reference, winding)
  let rules = mismatch(winding, evenOdd)
  guard drift < 0.02, rules < 0.002 else {
    fail("\(name) 合成后不对：和直接画的差 \(drift)，两种填充规则差 \(rules)")
  }
}

// MARK: 输出

func format(_ value: CGFloat, digits: Int = 3) -> String {
  var text = String(format: "%.\(digits)f", Double(value))
  while text.contains("."), text.hasSuffix("0") { text.removeLast() }
  if text.hasSuffix(".") { text.removeLast() }
  return text == "-0" ? "0" : text
}

/// 路径 → SVG / XAML 都认的路径数据（M L Q C Z），每个点先过 map
func pathData(_ path: CGPath, digits: Int = 3, map: (CGPoint) -> CGPoint = { $0 }) -> String {
  var parts: [String] = []
  func p(_ point: CGPoint) -> String {
    let q = map(point)
    return "\(format(q.x, digits: digits)) \(format(q.y, digits: digits))"
  }
  path.applyWithBlock { element in
    let e = element.pointee
    switch e.type {
    case .moveToPoint: parts.append("M\(p(e.points[0]))")
    case .addLineToPoint: parts.append("L\(p(e.points[0]))")
    case .addQuadCurveToPoint: parts.append("Q\(p(e.points[0])) \(p(e.points[1]))")
    case .addCurveToPoint: parts.append("C\(p(e.points[0])) \(p(e.points[1])) \(p(e.points[2]))")
    case .closeSubpath: parts.append("Z")
    @unknown default: fail("不认识的路径元素")
    }
  }
  return parts.joined()
}

/// 自定义符号模板（Template v.3.0）：中号的基线在 1126、大写高 70.46；24 格放大 5 倍成 120 宽，
/// 格子中心对着大写高的中线（同 SF Symbols 的垂直居中）。左右边距就是格子两边，所有图标一样宽
func symbolTemplate(_ path: CGPath) -> String {
  let left = 1440.0
  let data = pathData(path) { CGPoint(x: $0.x * 5, y: $0.y * 5 - 95.23) }
  let guide = "style=\"fill:none;stroke:#27AAE1;opacity:1;stroke-width:0.5;\" x1=\"263\" x2=\"3036\""
  let margin = "style=\"fill:none;stroke:#00AEEF;stroke-width:0.5;opacity:1.0;\" y1=\"1030.79\" y2=\"1150.12\""
  return """
    <?xml version="1.0" encoding="UTF-8"?>
    <!DOCTYPE svg PUBLIC "-//W3C//DTD SVG 1.1//EN" "http://www.w3.org/Graphics/SVG/1.1/DTD/svg11.dtd">
    <!-- 生成的文件，别手改：源在仓库根的 icons/feature/，改完跑 swift icons/build-icons.swift mac -->
    <svg version="1.1" xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="3300" height="2200">
     <g id="Notes">
      <rect height="2200" id="artboard" style="fill:white;opacity:1" width="3300" x="0" y="0"/>
      <text id="template-version" style="stroke:none;fill:black;font-family:sans-serif;font-size:13;text-anchor:end;" transform="matrix(1 0 0 1 3036 1933)">Template v.3.0</text>
     </g>
     <g id="Guides">
      <line id="Baseline-S" \(guide) y1="696" y2="696"/>
      <line id="Capline-S" \(guide) y1="625.541" y2="625.541"/>
      <line id="Baseline-M" \(guide) y1="1126" y2="1126"/>
      <line id="Capline-M" \(guide) y1="1055.54" y2="1055.54"/>
      <line id="Baseline-L" \(guide) y1="1556" y2="1556"/>
      <line id="Capline-L" \(guide) y1="1485.54" y2="1485.54"/>
      <line id="left-margin-Regular-M" \(margin) x1="\(format(left))" x2="\(format(left))"/>
      <line id="right-margin-Regular-M" \(margin) x1="\(format(left + 120))" x2="\(format(left + 120))"/>
     </g>
     <g id="Symbols">
      <g id="Regular-M" transform="matrix(1 0 0 1 \(format(left)) 1126)">
       <path d="\(data)"/>
      </g>
     </g>
    </svg>

    """
}

let contentsInfo = "\"info\" : {\n    \"author\" : \"xcode\",\n    \"version\" : 1\n  }"

func writeMac(_ icons: [(name: String, title: String, path: CGPath)]) throws {
  let folder = URL(fileURLWithPath: "macos/KittyTools/Resources/Assets.xcassets/FeatureIcons")
  // 整个重出：改名、删掉的不留旧的
  try? FileManager.default.removeItem(at: folder)
  try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
  try "{\n  \(contentsInfo)\n}\n".write(
    to: folder.appending(path: "Contents.json"), atomically: true, encoding: .utf8)
  for icon in icons {
    let set = folder.appending(path: "\(icon.name).symbolset")
    try FileManager.default.createDirectory(at: set, withIntermediateDirectories: true)
    try symbolTemplate(icon.path).write(
      to: set.appending(path: "\(icon.name).svg"), atomically: true, encoding: .utf8)
    let contents = """
      {
        \(contentsInfo),
        "symbols" : [
          {
            "filename" : "\(icon.name).svg",
            "idiom" : "universal"
          }
        ]
      }

      """
    try contents.write(to: set.appending(path: "Contents.json"), atomically: true, encoding: .utf8)
  }
  print("mac: \(icons.count) 个 → \(folder.path)")
}

/// kitty.translate.selection → TranslateSelection
func constantName(_ name: String) -> String {
  name.dropFirst("kitty.".count).split(separator: ".").map { $0.prefix(1).uppercased() + $0.dropFirst() }
    .joined()
}

func writeWindows(_ icons: [(name: String, title: String, path: CGPath)]) throws {
  let file = URL(fileURLWithPath: "windows/KittyTools/Shell/FeatureIcons.cs")
  guard FileManager.default.fileExists(atPath: file.deletingLastPathComponent().path) else {
    fail("没有 windows/KittyTools/Shell/（windows 那份在 windows-wip 上出）")
  }
  var lines = [
    "// 生成的文件，别手改：源在仓库根的 icons/feature/*.svg，改完在 Mac 上跑 swift icons/build-icons.swift windows。",
    "// 功能图标（2026-10-30 拍板）：mac 和 Windows 共用的那一套，24 × 24 格的路径数据（XAML 路径语法）。",
    "// 线条已经描成面、合成一条，非零和奇偶两种填充规则画出来一样。",
    "namespace KittyTools;",
    "",
    "internal static class FeatureIcons",
    "{",
  ]
  for (index, icon) in icons.enumerated() {
    if index > 0 { lines.append("") }
    lines.append("    /// <summary>\(icon.title)（\(icon.name)）。</summary>")
    lines.append("    public const string \(constantName(icon.name)) = \"F1 \(pathData(icon.path))\";")
  }
  lines.append("}")
  try (lines.joined(separator: "\n") + "\n").write(to: file, atomically: true, encoding: .utf8)
  print("windows: \(icons.count) 个 → \(file.path)")
}

// MARK: 图标字体（ui）

/// TrueType 的一个字：二次曲线的轮廓，坐标已经是字体单位
struct FontGlyph {
  let code: UInt16
  let advance: Int
  var contours: [[(x: Int, y: Int, on: Bool)]] = []
}

let unitsPerEm = 2048

/// 24 格 → 字体单位：格子正好是一个字身，基线在格子底边（同 Segoe 的图标字体）。画得比格子宽的，字宽跟着加宽、左右居中
func fontGlyph(_ code: UInt16, _ path: CGPath) -> FontGlyph {
  let unit = CGFloat(unitsPerEm) / 24
  let box = path.boundingBoxOfPath
  let extra = max(0, -box.minX, box.maxX - 24)
  var glyph = FontGlyph(code: code, advance: Int(((24 + extra * 2) * unit).rounded()))
  var contour: [(x: Int, y: Int, on: Bool)] = []
  var current = CGPoint.zero
  func add(_ p: CGPoint, _ on: Bool) {
    let point = (x: Int(((p.x + extra) * unit).rounded()), y: Int(((24 - p.y) * unit).rounded()), on: on)
    if on, let last = contour.last, last.on, last.x == point.x, last.y == point.y { return }
    contour.append(point)
  }
  func finish() {
    if contour.count > 1, let a = contour.first, let b = contour.last, a.on, b.on, a.x == b.x, a.y == b.y {
      contour.removeLast()
    }
    if contour.count > 2 { glyph.contours.append(contour) }
    contour = []
  }
  path.applyWithBlock { element in
    let e = element.pointee
    switch e.type {
    case .moveToPoint:
      finish()
      add(e.points[0], true)
      current = e.points[0]
    case .addLineToPoint:
      add(e.points[0], true)
      current = e.points[0]
    case .addQuadCurveToPoint:
      add(e.points[0], false)
      add(e.points[1], true)
      current = e.points[1]
    case .addCurveToPoint:
      // 三次 → 几段二次，差不超过 0.01 格（不到一个字体单位）
      let (p0, p1, p2, p3) = (current, e.points[0], e.points[1], e.points[2])
      let bend = hypot(p3.x - 3 * p2.x + 3 * p1.x - p0.x, p3.y - 3 * p2.y + 3 * p1.y - p0.y)
      let count = max(1, Int(ceil(cbrt(bend * sqrt(3) / 36 / 0.01))))
      func at(_ t: CGFloat) -> CGPoint {
        let m = 1 - t
        let (a, b, c, d) = (m * m * m, 3 * m * m * t, 3 * m * t * t, t * t * t)
        return CGPoint(
          x: a * p0.x + b * p1.x + c * p2.x + d * p3.x, y: a * p0.y + b * p1.y + c * p2.y + d * p3.y)
      }
      func slope(_ t: CGFloat) -> CGPoint {
        let m = 1 - t
        let (a, b, c) = (3 * m * m, 6 * m * t, 3 * t * t)
        return CGPoint(
          x: a * (p1.x - p0.x) + b * (p2.x - p1.x) + c * (p3.x - p2.x),
          y: a * (p1.y - p0.y) + b * (p2.y - p1.y) + c * (p3.y - p2.y))
      }
      let h = 1 / CGFloat(count)
      for i in 0..<count {
        let (t0, t1) = (CGFloat(i) * h, CGFloat(i + 1) * h)
        let (a, b, da, db) = (at(t0), at(t1), slope(t0), slope(t1))
        // 控制点：两头切线各推一次、取中间
        let control = CGPoint(
          x: (a.x + b.x) / 2 + h / 4 * (da.x - db.x), y: (a.y + b.y) / 2 + h / 4 * (da.y - db.y))
        add(control, false)
        add(i == count - 1 ? p3 : b, true)
      }
      current = p3
    case .closeSubpath: finish()
    @unknown default: fail("不认识的路径元素")
    }
  }
  finish()
  return glyph
}

/// 大端写字节
struct Bytes {
  var data = Data()
  mutating func u8(_ v: Int) { data.append(UInt8(truncatingIfNeeded: v)) }
  mutating func u16(_ v: Int) { u8(v >> 8); u8(v) }
  mutating func u32(_ v: Int) { u16(v >> 16); u16(v) }
  mutating func text(_ v: String) { data.append(contentsOf: v.utf8) }
  mutating func pad(_ size: Int) { while data.count % size != 0 { u8(0) } }
}

func checksum(_ data: Data) -> Int {
  var sum: UInt32 = 0
  for (i, byte) in data.enumerated() { sum &+= UInt32(byte) << UInt32(24 - i % 4 * 8) }
  return Int(sum)
}

/// 最小的 TrueType：DirectWrite 要的那十张表。glyphs 按码点从小到大
func trueType(family: String, _ glyphs: [FontGlyph]) -> Data {
  let postscript = family.replacingOccurrences(of: " ", with: "")
  let count = glyphs.count + 1  // 0 号是「没有这个字」，空的
  var glyf = Bytes()
  var loca = Bytes()
  var hmtx = Bytes()
  var (minX, minY, maxX, maxY, maxPoints, maxContours) = (Int.max, Int.max, Int.min, Int.min, 0, 0)
  loca.u32(0)
  loca.u32(0)
  hmtx.u16(unitsPerEm)
  hmtx.u16(0)
  for glyph in glyphs {
    let points = glyph.contours.flatMap { $0 }
    let (xs, ys) = (points.map(\.x), points.map(\.y))
    let (x0, y0, x1, y1) = (xs.min()!, ys.min()!, xs.max()!, ys.max()!)
    (minX, minY, maxX, maxY) = (min(minX, x0), min(minY, y0), max(maxX, x1), max(maxY, y1))
    (maxPoints, maxContours) = (max(maxPoints, points.count), max(maxContours, glyph.contours.count))
    hmtx.u16(glyph.advance)
    hmtx.u16(x0)
    glyf.u16(glyph.contours.count)
    for v in [x0, y0, x1, y1] { glyf.u16(v) }
    var end = -1
    for contour in glyph.contours {
      end += contour.count
      glyf.u16(end)
    }
    glyf.u16(0)  // 没有微调指令
    var (flags, xBytes, yBytes) = (Bytes(), Bytes(), Bytes())
    var (px, py) = (0, 0)
    for point in points {
      var flag = point.on ? 1 : 0
      func delta(_ d: Int, _ out: inout Bytes, short: Int, same: Int) {
        if d == 0 {
          flag |= same
        } else if abs(d) < 256 {
          flag |= short | (d > 0 ? same : 0)
          out.u8(abs(d))
        } else {
          out.u16(d)
        }
      }
      delta(point.x - px, &xBytes, short: 2, same: 16)
      delta(point.y - py, &yBytes, short: 4, same: 32)
      flags.u8(flag)
      (px, py) = (point.x, point.y)
    }
    glyf.data += flags.data + xBytes.data + yBytes.data
    glyf.pad(4)
    loca.u32(glyf.data.count)
  }

  // cmap 格式 4：连着的码点一段
  var runs: [(first: Int, last: Int, glyph: Int)] = []
  for (i, glyph) in glyphs.enumerated() {
    let code = Int(glyph.code)
    if let run = runs.last, run.last + 1 == code { runs[runs.count - 1].last = code } else { runs.append((code, code, i + 1)) }
  }
  runs.append((0xFFFF, 0xFFFF, 0))
  let segments = runs.count
  let power = Int(log2(Double(segments)))
  var cmap = Bytes()
  for v in [0, 2, 0, 3] { cmap.u16(v) }
  cmap.u32(20)
  for v in [3, 1] { cmap.u16(v) }
  cmap.u32(20)
  for v in [4, 16 + segments * 8, 0, segments * 2, 2 << power, power, segments * 2 - (2 << power)] { cmap.u16(v) }
  for run in runs { cmap.u16(run.last) }
  cmap.u16(0)
  for run in runs { cmap.u16(run.first) }
  for run in runs { cmap.u16(run.glyph == 0 ? 1 : run.glyph - run.first) }
  for _ in runs { cmap.u16(0) }

  var head = Bytes()
  for v in [0x10000, 0x10000, 0, 0x5F0F_3CF5] { head.u32(v) }
  head.u16(3)
  head.u16(unitsPerEm)
  for _ in 0..<2 { head.u32(0); head.u32(0xE300_0000) }  // 建 / 改的时刻写死：同样的图标出来的文件一个字节不差
  for v in [minX, minY, maxX, maxY, 0, 8, 2, 1, 0] { head.u16(v) }

  let widest = glyphs.map(\.advance).max()!
  var hhea = Bytes()
  hhea.u32(0x10000)
  for v in [unitsPerEm, 0, 0, widest, minX, 0, maxX, 1, 0, 0, 0, 0, 0, 0, 0, count] { hhea.u16(v) }

  var maxp = Bytes()
  maxp.u32(0x10000)
  for v in [count, maxPoints, maxContours, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0] { maxp.u16(v) }

  let names = [
    (0, "Copyright 2026 Kitty Tools"), (1, family), (2, "Regular"), (3, "\(postscript) 1.0"), (4, family), (5, "Version 1.0"), (6, postscript),
  ].map { ($0.0, Data($0.1.utf16.flatMap { [UInt8($0 >> 8), UInt8($0 & 255)] })) }
  var name = Bytes()
  for v in [0, names.count, 6 + names.count * 12] { name.u16(v) }
  var offset = 0
  for (id, text) in names {
    for v in [3, 1, 0x409, id, text.count, offset] { name.u16(v) }
    offset += text.count
  }
  for (_, text) in names { name.data += text }

  var os2 = Bytes()
  for v in [4, unitsPerEm, 400, 5, 0] { os2.u16(v) }
  for v in [1434, 1331, 0, 287, 1434, 1331, 0, 977, 102, 512, 0] { os2.u16(v) }  // 上下标、删除线：用不到，给常见的数
  for _ in 0..<10 { os2.u8(0) }
  for v in [0, 1 << 28, 0, 0] { os2.u32(v) }  // 自用区
  os2.text("KITY")
  for v in [0x40, Int(glyphs.first!.code), Int(glyphs.last!.code), unitsPerEm, 0, 0, unitsPerEm, 0] { os2.u16(v) }
  for v in [1, 0] { os2.u32(v) }
  for v in [1024, unitsPerEm, 0, 32, 0] { os2.u16(v) }

  var post = Bytes()
  for v in [0x30000, 0] { post.u32(v) }
  for v in [-205, 102] { post.u16(v) }
  for _ in 0..<5 { post.u32(0) }

  let tables: [(String, Data)] = [
    ("OS/2", os2.data), ("cmap", cmap.data), ("glyf", glyf.data), ("head", head.data), ("hhea", hhea.data),
    ("hmtx", hmtx.data), ("loca", loca.data), ("maxp", maxp.data), ("name", name.data), ("post", post.data),
  ]
  var font = Bytes()
  font.u32(0x10000)
  for v in [tables.count, 128, 3, tables.count * 16 - 128] { font.u16(v) }
  var at = 12 + tables.count * 16
  var headAt = 0
  for (tag, data) in tables {
    if tag == "head" { headAt = at }
    font.text(tag)
    for v in [checksum(data), at, data.count] { font.u32(v) }
    at += (data.count + 3) / 4 * 4
  }
  for (_, data) in tables {
    font.data += data
    font.pad(4)
  }
  var adjust = Bytes()
  adjust.u32((0xB1B0_AFBA - checksum(font.data)) & 0xFFFF_FFFF)
  font.data.replaceSubrange(headAt + 8..<headAt + 12, with: adjust.data)
  return font.data
}

func writeUI() throws {
  let family = "Kitty Icons"
  let shell = URL(fileURLWithPath: "windows/KittyTools/Shell")
  guard FileManager.default.fileExists(atPath: shell.path) else { fail("没有 windows/KittyTools/Shell/") }
  let table = try String(contentsOf: URL(fileURLWithPath: "icons/ui/codepoints.txt"), encoding: .utf8)
    .split(separator: "\n").filter { !$0.hasPrefix("#") }.map { line -> (code: UInt16, name: String) in
      let parts = line.split(separator: " ")
      guard parts.count == 2, let code = UInt16(parts[0], radix: 16) else { fail("codepoints.txt 读不懂：\(line)") }
      return (code, String(parts[1]))
    }.sorted { $0.code < $1.code }
  guard Set(table.map(\.code)).count == table.count else { fail("codepoints.txt 里有重复的码点") }
  let paths = Dictionary(
    uniqueKeysWithValues: Set(table.map(\.name)).map { name in
      let folder = name.hasPrefix("kitty.finder.") ? "finder" : "ui"
      return (name, read(URL(fileURLWithPath: "icons/\(folder)/\(name).svg")).path)
    })
  let glyphs = table.map { fontGlyph($0.code, paths[$0.name]!) }
  let data = trueType(family: family, glyphs)

  // 自检：用系统的字体引擎把每个字画出来，和原来的路径逐像素比
  guard let descriptor = CTFontManagerCreateFontDescriptorFromData(data as CFData) else { fail("做出来的字体系统读不了") }
  let font = CTFontCreateWithFontDescriptor(descriptor, 24, nil)
  guard CTFontCopyFamilyName(font) as String == family else { fail("字体的名字不对") }
  for (entry, glyph) in zip(table, glyphs) {
    var (code, index) = (entry.code, CGGlyph(0))
    guard CTFontGetGlyphsForCharacters(font, &code, &index, 1), index != 0 else { fail("\(entry.name)：字体里找不到") }
    let extra = (CGFloat(glyph.advance) / CGFloat(unitsPerEm) * 24 - 24) / 2
    var flip = CGAffineTransform(a: 1, b: 0, c: 0, d: -1, tx: -extra, ty: 24)
    guard let drawn = CTFontCreatePathForGlyph(font, index, &flip) else { fail("\(entry.name)：是空的") }
    let path = paths[entry.name]!
    let drift = mismatch(
      coverage { $0.addPath(path); $0.fillPath(using: .winding) },
      coverage { $0.addPath(drawn); $0.fillPath(using: .winding) })
    guard drift < 0.02 else { fail("\(entry.name)：字体里的样子差 \(drift)") }
    let box = path.boundingBoxOfPath
    guard box.minY > -0.6, box.maxY < 24.6 else { fail("\(entry.name)：上下出格 \(box)") }
  }
  try data.write(to: URL(fileURLWithPath: "windows/KittyTools/Resources/KittyIcons.ttf"))

  var lines = [
    "// 生成的文件，别手改：源在仓库根的 icons/ui/，改完在 Mac 上跑 swift icons/build-icons.swift ui。",
    "// 图标字体（Resources/KittyIcons.ttf）里每个字的路径，24 × 24 格：托盘菜单、资源管理器右键、晾衣绳这些自己画、不走 XAML 字体的地方用。",
    "// 画得比格子宽的缩到格子里。",
    "namespace KittyTools;",
    "",
    "internal static class IconPaths",
    "{",
    "    /// <summary>这个字的路径；图标字体里没有的给 null。</summary>",
    "    public static string? Of(string glyph) => glyph switch",
    "    {",
  ]
  for entry in table {
    let path = paths[entry.name]!
    let box = path.boundingBoxOfPath
    let k = min(1, 12 / max(12 - box.minX, box.maxX - 12))
    let data = pathData(path, digits: 2) { CGPoint(x: 12 + ($0.x - 12) * k, y: 12 + ($0.y - 12) * k) }
    lines.append("        // \(entry.name)")
    lines.append(String(format: "        \"\\u%04X\" => \"F1 %@\",", Int(entry.code), data))
  }
  lines += ["        _ => null,", "    };", "}"]
  try (lines.joined(separator: "\n") + "\n").write(
    to: shell.appending(path: "IconPaths.cs"), atomically: true, encoding: .utf8)
  print("ui: \(table.count) 个字、\(paths.count) 个图标 → KittyIcons.ttf（\(data.count / 1024) KB）+ IconPaths.cs")
}

// MARK: 主流程

func read(_ file: URL) -> (title: String, path: CGPath) {
  let name = file.deletingPathExtension().lastPathComponent
  let reader = Reader()
  guard let parser = XMLParser(contentsOf: file) else { fail("找不到 \(file.relativePath)") }
  parser.delegate = reader
  guard parser.parse() else { fail("\(name)：SVG 读不了 \(parser.parserError.map { "\($0)" } ?? "")") }
  let merged = merge(reader.pieces)
  check(name, reader.pieces, merged)
  return (reader.title.trimmingCharacters(in: .whitespacesAndNewlines), merged)
}

let targets = Set(CommandLine.arguments.dropFirst())
guard !targets.isEmpty, targets.isSubset(of: ["mac", "windows", "ui"]) else {
  fail("用法：swift icons/build-icons.swift mac | windows | ui（可以几个一起；在仓库根目录跑）")
}
if targets.contains("ui") { try writeUI() }
if targets == ["ui"] { exit(0) }
let source = URL(fileURLWithPath: "icons/feature")
guard
  let files = try? FileManager.default.contentsOfDirectory(at: source, includingPropertiesForKeys: nil)
    .filter({ $0.pathExtension == "svg" }).sorted(by: { $0.lastPathComponent < $1.lastPathComponent }),
  !files.isEmpty
else { fail("找不到 icons/feature/*.svg（要在仓库根目录跑）") }

let icons = files.map { file -> (name: String, title: String, path: CGPath) in
  let name = file.deletingPathExtension().lastPathComponent
  guard name.hasPrefix("kitty.") else { fail("\(name)：文件名要以 kitty. 开头") }
  let icon = read(file)
  return (name, icon.title, icon.path)
}
if targets.contains("mac") { try writeMac(icons) }
if targets.contains("windows") { try writeWindows(icons) }
