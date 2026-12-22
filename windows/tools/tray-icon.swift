// 在 Mac 上把单色托盘图标（mac 的菜单栏剪影 StatusIcon）算成一段路径数据：swift windows/tools/tray-icon.swift
// 几何照 macos/brand-icons.swift 的 statusIcon(scale:) 抄（22 × 16 pt：两只耳朵、头、挖空的眼睛、卡片边和爪子、爪子周围一圈缝），
// 那边改了角色这里跟着改。mac 是画的时候用清除模式挖，这里用 CGPath 的并 / 减（macOS 13 起）合成一条路径，放进 22 × 22 的方格正中
// （Windows 的托盘图标是方的），输出一行 "F1 M…"：贴进 windows/KittyTools/Shell/TrayGlyph.cs。只出 M L C Z、坐标两位小数（Core PathData 认的）。
// 加一个参数给出 PNG 的路径时另画一张放大的预览（16 / 20 / 24 / 32 像素各放大，浅底深底各一排）。
import AppKit

func ellipse(_ cx: CGFloat, _ cy: CGFloat, _ rx: CGFloat, _ ry: CGFloat) -> CGPath {
  CGPath(ellipseIn: CGRect(x: cx - rx, y: cy - ry, width: rx * 2, height: ry * 2), transform: nil)
}

/// 圆角三角形：填充 + 1 pt 圆角描边（brand-icons 的 triangle(round: 1)）
func ear(_ points: [CGPoint]) -> CGPath {
  let path = CGMutablePath()
  path.addLines(between: points)
  path.closeSubpath()
  return path.union(path.copy(strokingWithWidth: 1, lineCap: .round, lineJoin: .round, miterLimit: 10))
}

let left = [CGPoint(x: 4.4, y: 7.4), CGPoint(x: 5, y: 1), CGPoint(x: 9, y: 3.9)]
let right = left.map { CGPoint(x: 22 - $0.x, y: $0.y) }
let aboveCard = CGPath(rect: CGRect(x: 0, y: 0, width: 22, height: 11), transform: nil)
var shape = ear(left).union(ear(right)).union(ellipse(11, 8.3, 7.4, 6.2).intersection(aboveCard))
for cx: CGFloat in [7, 15] { shape = shape.subtracting(ellipse(cx, 12.9, 3, 2.3)) }
shape = shape.union(
  CGPath(roundedRect: CGRect(x: 0.5, y: 14, width: 21, height: 2), cornerWidth: 1, cornerHeight: 1, transform: nil))
for cx: CGFloat in [7, 15] { shape = shape.union(ellipse(cx, 12.9, 2.3, 1.8)) }
for cx: CGFloat in [8, 14] { shape = shape.subtracting(ellipse(cx, 7, 1.35, 1.45)) }
// 22 × 16 摆到 22 × 22 的正中
var center = CGAffineTransform(translationX: 0, y: 3)
let glyph = shape.copy(using: &center)!

func number(_ value: CGFloat) -> String {
  var text = String(format: "%.2f", Double(value))
  while text.hasSuffix("0") { text.removeLast() }
  if text.hasSuffix(".") { text.removeLast() }
  return text == "-0" ? "0" : text
}

var data = "F1 "
glyph.applyWithBlock { element in
  let points = element.pointee.points
  func pair(_ index: Int) -> String { number(points[index].x) + "," + number(points[index].y) }
  switch element.pointee.type {
  case .moveToPoint: data += "M" + pair(0)
  case .addLineToPoint: data += "L" + pair(0)
  case .addQuadCurveToPoint: data += "Q" + pair(0) + " " + pair(1)
  case .addCurveToPoint: data += "C" + pair(0) + " " + pair(1) + " " + pair(2)
  case .closeSubpath: data += "Z"
  @unknown default: fatalError("没见过的路径元素")
  }
}
print(data)

if CommandLine.arguments.count > 1 {
  let sizes = [16, 20, 24, 32]
  let factor = 8
  let width = sizes.reduce(0, +) * factor + (sizes.count + 1) * 16
  let height = 2 * (32 * factor + 32)
  let ctx = CGContext(
    data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
    space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
  ctx.interpolationQuality = .none
  for (row, dark) in [false, true].enumerated() {
    let y = row * (32 * factor + 32)
    ctx.setFillColor(gray: dark ? 0.12 : 0.93, alpha: 1)
    ctx.fill(CGRect(x: 0, y: y, width: width, height: 32 * factor + 32))
    var x = 16
    for size in sizes {
      let small = CGContext(
        data: nil, width: size, height: size, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
      small.translateBy(x: 0, y: CGFloat(size))
      small.scaleBy(x: CGFloat(size) / 22, y: -CGFloat(size) / 22)
      small.addPath(glyph)
      small.setFillColor(gray: dark ? 1 : 0, alpha: 1)
      small.fillPath()
      ctx.draw(small.makeImage()!, in: CGRect(x: x, y: y + 16, width: size * factor, height: size * factor))
      x += size * factor + 16
    }
  }
  let url = URL(fileURLWithPath: CommandLine.arguments[1])
  let destination = CGImageDestinationCreateWithURL(url as CFURL, "public.png" as CFString, 1, nil)!
  CGImageDestinationAddImage(destination, ctx.makeImage()!, nil)
  CGImageDestinationFinalize(destination)
}
