// 在 Mac 上把 mac 版的应用图标打包成 Windows 用的 .ico：swift windows/tools/app-icon.swift
// 输入是 mac 的分层图标 AppIcon.icon（macos/brand-icons.swift 生成；改角色先跑那个脚本，再跑这个），用 Xcode 带的 ictool 渲默认外观——和 mac 程序坞里
// 看到的是同一张；输出 windows/KittyTools/Resources/AppIcon.ico，16 / 20 / 24 / 32 / 40 / 48 / 64 / 256 八档、每档存 PNG。
// 40 起照 mac 的图标格子留白、带阴影；32 及以下只要主体、占满（同 mac 菜单栏和侧栏「关于」的 ColorIcon），托盘「图标样式」选彩色时也用它；
// 16、20 的眼睛缩下来是一团灰，去掉那一层、照像素格重画。
// 录制、暂停记录这些角标 PLAN-v54 起在运行时画（Shell/MenuBitmaps.cs），原来的 AppIconRecording.ico、AppIconPaused.ico 删了；单色的托盘图标是 tray-icon.swift。
// 在只检出了 windows 分支的目录里跑时，mac 的图标在别的检出里：KITTY_MAC_ICON=<…/AppIcon.icon> swift windows/tools/app-icon.swift
// 另出安装程序（Inno Setup，PLAN-setup-inno §3）的两组透明底 PNG，放在 windows/installer/：右上角的小图 wizard-small-*.png，
// 完成页左边那条 wizard-large-<宽>x<高>.png（只放图标，深浅色外观都能用）；尺寸照 Inno 帮助里按 DPI 的表，它自己挑最接近的。
import AppKit

let root = URL(fileURLWithPath: #filePath).deletingLastPathComponent().appendingPathComponent("../..").standardized
let mac = ProcessInfo.processInfo.environment["KITTY_MAC_ICON"].map { URL(fileURLWithPath: $0) }
  ?? root.appendingPathComponent("macos/KittyTools/Resources/AppIcon.icon")
let resources = root.appendingPathComponent("windows/KittyTools/Resources")
let sizes = [16, 20, 24, 32, 40, 48, 64, 256]
let work = FileManager.default.temporaryDirectory.appendingPathComponent("kitty-app-icon-\(UUID().uuidString)")
try FileManager.default.createDirectory(at: work, withIntermediateDirectories: true)
defer { try? FileManager.default.removeItem(at: work) }

/// 去掉眼睛那一层的同一个图标
let blind = work.appendingPathComponent("Blind.icon")
try FileManager.default.copyItem(at: mac, to: blind)
let document = blind.appendingPathComponent("icon.json")
var json = try JSONSerialization.jsonObject(with: Data(contentsOf: document)) as! [String: Any]
json["groups"] = (json["groups"] as! [[String: Any]]).map { group in
  group.merging(["layers": (group["layers"] as! [[String: Any]]).filter { $0["name"] as? String != "eyes" }]) { $1 }
}
try JSONSerialization.data(withJSONObject: json).write(to: document)

/// 主体：没有留白，side 像素见方
func body(_ side: Int, of icon: URL = mac) -> CGImage {
  let file = work.appendingPathComponent("\(UUID().uuidString).png")
  let ictool = Process()
  ictool.executableURL = URL(
    fileURLWithPath: "/Applications/Xcode.app/Contents/Applications/Icon Composer.app/Contents/Executables/ictool")
  ictool.arguments = [
    icon.path, "--export-image", "--output-file", file.path, "--platform", "macOS", "--rendition", "Default",
    "--width", "\(side)", "--height", "\(side)", "--scale", "1",
  ]
  ictool.standardOutput = FileHandle.nullDevice
  try! ictool.run()
  ictool.waitUntilExit()
  return CGImageSourceCreateImageAtIndex(CGImageSourceCreateWithURL(file as CFURL, nil)!, 0, nil)!
}

func canvas(_ size: Int) -> CGContext {
  let ctx = CGContext(
    data: nil, width: size, height: size, bitsPerComponent: 8, bytesPerRow: 0,
    space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
  ctx.interpolationQuality = .high
  return ctx
}

/// mac 图标格子：主体 824 / 1024，下面一道淡阴影
func framed(_ size: Int) -> CGImage {
  let ctx = canvas(size)
  let unit = CGFloat(size) / 1024
  // 两边留的一样宽、落在整像素上，不然整张是糊的
  let margin = Int((100 * unit).rounded())
  let (side, origin) = (size - 2 * margin, CGFloat(margin))
  ctx.setShadow(offset: CGSize(width: 0, height: -10 * unit), blur: 24 * unit, color: CGColor(gray: 0, alpha: 0.3))
  ctx.draw(body(side), in: CGRect(x: origin, y: origin, width: CGFloat(side), height: CGFloat(side)))
  return ctx.makeImage()!
}

/// 眼睛：w 白、p 眼珠、g 眼珠只占一角的灰；row、left、right 是左上角（从上往下数）
let eyes: [Int: (rows: [String], row: Int, left: Int, right: Int)] = [
  16: (["ww", "wg"], 7, 5, 9),
  20: (["www", "wpw", "gww"], 8, 6, 11),
]

func small(_ size: Int) -> CGImage {
  guard let eye = eyes[size] else { return body(size) }
  let ctx = canvas(size)
  ctx.draw(body(size, of: blind), in: CGRect(x: 0, y: 0, width: size, height: size))
  for (row, line) in eye.rows.enumerated() {
    // 眼珠往中间看：右眼左右反过来
    for (x, text) in [(eye.left, line), (eye.right, String(line.reversed()))] {
      for (column, kind) in text.enumerated() {
        // 眼珠的深色，压上几成白
        let white: CGFloat = kind == "w" ? 1 : kind == "g" ? 0.55 : 0
        ctx.setFillColor(CGColor(srgbRed: 0.23 + 0.77 * white, green: 0.14 + 0.86 * white, blue: 0.19 + 0.81 * white, alpha: 1))
        ctx.fill(CGRect(x: x + column, y: size - 1 - eye.row - row, width: 1, height: 1))
      }
    }
  }
  return ctx.makeImage()!
}

func png(_ image: CGImage) -> Data {
  let data = NSMutableData()
  let dest = CGImageDestinationCreateWithData(data, "public.png" as CFString, 1, nil)!
  CGImageDestinationAddImage(dest, image, nil)
  CGImageDestinationFinalize(dest)
  return data as Data
}

/// ICO：6 字节头 + 每档 16 字节目录项 + 各档 PNG 数据（256 在目录项里写 0）
func ico(_ images: [Data]) -> Data {
  var out = Data()
  func u16(_ v: Int) { out.append(contentsOf: [UInt8(v & 0xFF), UInt8(v >> 8 & 0xFF)]) }
  func u32(_ v: Int) { u16(v & 0xFFFF); u16(v >> 16) }
  u16(0); u16(1); u16(sizes.count)
  var offset = 6 + 16 * sizes.count
  for (size, data) in zip(sizes, images) {
    out.append(UInt8(size >= 256 ? 0 : size)); out.append(UInt8(size >= 256 ? 0 : size))
    out.append(0); out.append(0); u16(1); u16(32); u32(data.count); u32(offset)
    offset += data.count
  }
  images.forEach { out.append($0) }
  return out
}

let icon = ico(sizes.map { png($0 <= 32 ? small($0) : framed($0)) })
try icon.write(to: resources.appendingPathComponent("AppIcon.ico"))
print("AppIcon.ico：\(sizes.count) 档，\(icon.count) 字节")

let installer = root.appendingPathComponent("windows/installer")
try FileManager.default.createDirectory(at: installer, withIntermediateDirectories: true)
for size in [58, 77, 97, 116, 124, 143, 159] {
  try png(framed(size)).write(to: installer.appendingPathComponent("wizard-small-\(size).png"))
}
for (width, height) in [(202, 386), (269, 515), (336, 643), (403, 772), (430, 824), (498, 953), (534, 1022)] {
  let ctx = CGContext(
    data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
    space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
  ctx.interpolationQuality = .high
  // 图标宽占六成、中心在离顶边四成的地方（CG 坐标原点在左下）
  let side = (CGFloat(width) * 0.6).rounded()
  ctx.draw(framed(Int(side)), in: CGRect(x: (CGFloat(width) - side) / 2, y: CGFloat(height) * 0.6 - side / 2, width: side, height: side))
  try png(ctx.makeImage()!).write(to: installer.appendingPathComponent("wizard-large-\(width)x\(height).png"))
}
print("installer：7 张小图、7 张品牌图")
