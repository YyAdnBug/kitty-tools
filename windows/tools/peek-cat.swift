// 在 Mac 上把 mac 版设置里「探头猫」的 9 层矢量图渲成 Windows 用的透明底 PNG：swift windows/tools/peek-cat.swift
// 输入是 mac 的 Assets.xcassets 里 KittyPeek<名字>.imageset/*.pdf（macos/brand-icons.swift 分层出的，同一块 664 × 498 的画布，
// 叠起来正好对齐）；输出 windows/KittyTools/Resources/PeekCat/<名字>.png，宽 336 px、高按比例 252 px，整块画布原样渲、不裁边、
// 不各自居中——Settings/PeekingCat.cs 把 9 张同样大小叠在一起。
// mac 的资源在别的检出里时：KITTY_MAC_ASSETS=<…/Assets.xcassets> swift windows/tools/peek-cat.swift
// 改了 mac 那边的猫（先跑 brand-icons.swift）再跑这个；只用 AppKit / CoreGraphics / ImageIO。
import AppKit

let root = URL(fileURLWithPath: #filePath).deletingLastPathComponent().appendingPathComponent("../..").standardized
let assets = ProcessInfo.processInfo.environment["KITTY_MAC_ASSETS"].map { URL(fileURLWithPath: $0) }
  ?? URL(fileURLWithPath:
    "/Users/yy/Desktop/yy/Codes/Tauri/kitty-tools-v0110/macos/KittyTools/Resources/Assets.xcassets")
let output = root.appendingPathComponent("windows/KittyTools/Resources/PeekCat")
let layers = ["RimHead", "RimPaws", "EarLeft", "EarRight", "Head", "Eyes", "Pupils", "Happy", "Paws"]
let canvas = CGSize(width: 664, height: 498)
let width = 336
let height = Int((CGFloat(width) * canvas.height / canvas.width).rounded())

func pdf(_ name: String) -> CGPDFPage {
  let folder = assets.appendingPathComponent("KittyPeek\(name).imageset")
  let file = try! FileManager.default.contentsOfDirectory(at: folder, includingPropertiesForKeys: nil)
    .first { $0.pathExtension.lowercased() == "pdf" }!
  return CGPDFDocument(file as CFURL)!.page(at: 1)!
}

func render(_ page: CGPDFPage) -> CGImage {
  let box = page.getBoxRect(.mediaBox)
  precondition(abs(box.width - canvas.width) < 0.5 && abs(box.height - canvas.height) < 0.5, "画布不是 664 × 498：\(box)")
  let ctx = CGContext(
    data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
    space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
  ctx.interpolationQuality = .high
  ctx.setShouldAntialias(true)
  // 整块画布缩放到输出尺寸（不用 getDrawingTransform：它按每页各自居中、适配）
  ctx.scaleBy(x: CGFloat(width) / box.width, y: CGFloat(height) / box.height)
  ctx.translateBy(x: -box.minX, y: -box.minY)
  ctx.drawPDFPage(page)
  return ctx.makeImage()!
}

func png(_ image: CGImage) -> Data {
  let data = NSMutableData()
  let dest = CGImageDestinationCreateWithData(data, "public.png" as CFString, 1, nil)!
  CGImageDestinationAddImage(dest, image, nil)
  CGImageDestinationFinalize(dest)
  return data as Data
}

try FileManager.default.createDirectory(at: output, withIntermediateDirectories: true)
for name in layers {
  let data = png(render(pdf(name)))
  try data.write(to: output.appendingPathComponent("\(name).png"))
  print("\(name).png：\(width) × \(height)，\(data.count) 字节")
}
