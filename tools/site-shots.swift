// 官网和 README 的截图：把 tools/WebsiteShotsTests.swift（怎么跑见它的文件头）出的 PNG 转成网页用的格式，写进 docs/assets/ 和 docs/images/。
// 用法（仓库根目录）：swift tools/site-shots.swift <探针的出图目录> [en]
//   带 en：英文那一套（探针加 -testLanguage en -testRegion US 跑的），写进 shots/en/，壁纸不动（中英共用一份）
//   <名字>-light.png / -dark.png：
//     带透明角的面板（@2x）→ shots/<名字>-light.avif、-dark.avif（原尺寸），另出 shots/<名字>-light.png（@1x）
//     不透明的整幅场景 → shots/<名字>-light.avif、-dark.avif（最宽 2000），另出 shots/<名字>-light.jpg（最宽 1600）
//     （.png / .jpg 那一张是给不认 AVIF 的旧浏览器的）
//   island*.png（纯黑带透明，很小）→ shots/ 原样拷贝
//   其余 <名字>.png（不分浅深的整幅场景）→ shots/<名字>.jpg（最宽 1600）
//   wallpaper-light.png / -dark.png → wallpaper-light.avif、-dark.avif（最宽 1600，面板背后的底）
//   README 用的（下面的 readme 名单，都取浅色那张）→ docs/images/<名字>.png（最宽 1600）
// 只用 ImageIO / CoreGraphics。网页里 <img> 的 width / height 只管加载前占位，图换了比例也不会变形。
import CoreGraphics
import Foundation
import ImageIO
import UniformTypeIdentifiers

let avif = UTType("public.avif")!

let input = URL(filePath: CommandLine.arguments.count > 1 ? CommandLine.arguments[1] : ".")
let assets = URL(filePath: #filePath).deletingLastPathComponent().appending(path: "../docs/assets").standardized
let language = CommandLine.arguments.count > 2 ? CommandLine.arguments[2] : nil
let shots = assets.appending(path: language.map { "shots/\($0)" } ?? "shots")
try FileManager.default.createDirectory(at: shots, withIntermediateDirectories: true)

func load(_ url: URL) -> CGImage {
  let source = CGImageSourceCreateWithURL(url as CFURL, nil)!
  return CGImageSourceCreateImageAtIndex(source, 0, nil)!
}

func scaled(_ image: CGImage, maxWidth: Int) -> CGImage {
  guard image.width > maxWidth else { return image }
  let width = maxWidth
  let height = Int((Double(image.height) * Double(width) / Double(image.width)).rounded())
  let context = CGContext(
    data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
    space: CGColorSpace(name: CGColorSpace.sRGB)!,
    bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
  context.interpolationQuality = .high
  context.draw(image, in: CGRect(x: 0, y: 0, width: width, height: height))
  return context.makeImage()!
}

/// 左上角透明 = 带圆角的面板；不透明 = 整幅场景
func transparentCorner(_ image: CGImage) -> Bool {
  var pixel: [UInt8] = [0, 0, 0, 0]
  let context = CGContext(
    data: &pixel, width: 1, height: 1, bitsPerComponent: 8, bytesPerRow: 4,
    space: CGColorSpace(name: CGColorSpace.sRGB)!,
    bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
  context.draw(image, in: CGRect(x: 0, y: 1 - image.height, width: image.width, height: image.height))
  return pixel[3] < 255
}

func write(_ image: CGImage, to url: URL, type: UTType, quality: Double? = nil) {
  let destination = CGImageDestinationCreateWithURL(url as CFURL, type.identifier as CFString, 1, nil)!
  var options: [CFString: Any] = [:]
  if let quality { options[kCGImageDestinationLossyCompressionQuality] = quality }
  CGImageDestinationAddImage(destination, image, options as CFDictionary)
  guard CGImageDestinationFinalize(destination) else { fatalError("写不出 \(url.path)") }
  let size = (try? url.resourceValues(forKeys: [.fileSizeKey]).fileSize) ?? 0
  print("\(url.lastPathComponent)\t\(image.width)×\(image.height)\t\(size / 1024) KB")
}

/// README 里带圆角的面板、窗口（要 @2x 的 PNG，取浅色那张）。整幅场景和刘海岛 README 直接用 docs/assets/shots/ 里的
let readme: Set = [
  "welcome", "home", "clipboard", "clipboard-code", "clipboard-cards", "snippets", "launcher-calc",
  "launcher-files", "launcher-kill", "launcher-time", "launcher-scripts", "translate",
  "translate-word", "shot-history", "settings",
  "plugins", "sync", "shortcuts", "notes-wall", "notes-capture", "reminders", "transcribe",
  "dock-preview", "window-switcher", "finder-menu", "menubar-tidy",
  "menubar-panel", "keep-awake", "smooth-scroll", "app-shortcuts", "key-remapping",
  "trackpad-gestures", "bluetooth-snooze",
]
let images = assets.appending(path: "../images").standardized
  .appending(path: language ?? "")

let names = try FileManager.default.contentsOfDirectory(atPath: input.path).filter { $0.hasSuffix(".png") }.sorted()
for name in names {
  let base = String(name.dropLast(4))
  let image = load(input.appending(path: name))
  let target = base.replacing("-light", with: "")
  if readme.contains(target) {
    write(scaled(image, maxWidth: 1600), to: images.appending(path: target + ".png"), type: .png)
  }
  if base.hasPrefix("wallpaper-") {
    guard language == nil else { continue }
    write(scaled(image, maxWidth: 1600), to: assets.appending(path: base + ".avif"), type: avif, quality: 0.7)
  } else if base.hasPrefix("island") {
    try? FileManager.default.removeItem(at: shots.appending(path: name))
    try FileManager.default.copyItem(at: input.appending(path: name), to: shots.appending(path: name))
    print("\(name)\t\(image.width)×\(image.height)\t拷贝")
  } else if base.hasSuffix("-light") || base.hasSuffix("-dark") {
    let panel = transparentCorner(image)
    write(panel ? image : scaled(image, maxWidth: 2000), to: shots.appending(path: base + ".avif"), type: avif, quality: 0.72)
    if base.hasSuffix("-light") {
      if panel {
        write(scaled(image, maxWidth: image.width / 2), to: shots.appending(path: name), type: .png)
      } else {
        write(scaled(image, maxWidth: 1600), to: shots.appending(path: base + ".jpg"), type: .jpeg, quality: 0.84)
      }
    }
  } else {
    write(scaled(image, maxWidth: 1600), to: shots.appending(path: base + ".jpg"), type: .jpeg, quality: 0.84)
  }
}
