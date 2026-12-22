// 状态屏告示上的动画表情（PLAN §10「状态屏」Z15a）：清单（id、中文名、顺序）、静止画面（第一帧，按 id 缓存）、
// 解出全部帧和每帧时长、把帧交给一个图层循环播，和两处共用的小视图——StatusEmojiView（告示上的那一个：静止画面垫着，
// 帧来了换成在播的图层）、StatusPresetIcon（列表里一个状态的小图标）。颜色很深的两个表情（开会、黑猫）当小图标用时，
// 深色外观下垫一块浅底（plated；设置的列表行 / 详情页页头 / 图标格子、启动器的状态行、菜单栏子菜单）。
// 素材是 Microsoft Fluent Emoji Animated（MIT）转成的 HEICS（HEVC 图像序列，带透明通道，256 × 256，33–73 帧，
// 每秒 24 帧，画质 0.65：每个 0.1–0.4 MB）。打进包里的只有自带三个状态、三条示例提醒用的和眼睛（bundled，平铺的
// status-emoji-<id>.heics，共约 1.3 MB；转换脚本 macos/status-emoji.swift）；格子里另外 22 个 2026-11-17 起和「动画表情」一样
// 第一次用到时下载（EmojiPack，原来全打进包里、占 5.7 MB），没下好时垫缩略图。出处和许可全文在 Resources/status-emoji-LICENSE.txt。
// 怎么播是实测定的（PLAN §10「表情怎么播」）：帧一次解完（主线程外），交给图层的 CAKeyframeAnimation 按帧换 contents，
// 0.02–1.2% CPU；边解边播（CGAnimateImageAtURLWithBlock）要 4%，TimelineView / 定时器逐帧换图更贵，都不用。
// 解好的帧一个表情 10–19 MB（帧数 × 256 KB；连图层那边的一份，PLAN 里实测是 18–38 MB）：这里不缓存帧，谁要播谁拿着、
// 不播了就放手（状态屏的会话 StatusScreen.frames、设置里那块预览 StatusPreview）。小图标一律用静止画面。
// 另有两个入口（2026-11-05）：「系统表情」挑的存那个字（isCustom），永远由系统的表情字体画、不动；「动画表情」挑的是 Fluent
// 动画表情包里的（EmojiPack：746 个，存「pack:编号」），第一次用到时下载、缓存，之后和自带的一样动，没下好时垫缩略图。

import AppKit
import SwiftUI

enum StatusEmoji {
  /// 可选的 28 个（设置里的图标格子按这个顺序；后 12 个是 2026-11-04 加的：吃饭、运动、通勤……这些场景）。
  /// id 只能往后加、不能改（存在状态和提醒里）
  nonisolated static let ids = [
    "raised-hand", "waving-hand", "glowing-star", "alarm-clock", "hourglass", "hot-beverage", "zzz",
    "sleeping-face", "shushing-face", "busts", "telephone", "rocket", "robot", "fire",
    "high-voltage",
    "black-cat", "cook", "person-running", "automobile", "health-worker", "droplet", "student",
    "lotus-position", "party-popper", "office-worker", "person-walking", "birthday-cake",
    "thumbs-up",
  ]
  /// id 和旁白读的名字（跟界面语言）
  nonisolated static var choices: [(id: String, name: String)] {
    ids.map { ($0, nameResource($0).map { String(localized: $0) } ?? $0) }
  }

  /// 自带的那 28 个的名字（旁白、图标预览下面那行字；函数直接 return switch：元组里的字只有第一个抽得进目录）
  nonisolated static func nameResource(_ id: String) -> LocalizedStringResource? {
    switch id {
    case "raised-hand": "举手"
    case "waving-hand": "挥手"
    case "glowing-star": "发光的星"
    case "alarm-clock": "闹钟"
    case "hourglass": "沙漏"
    case "hot-beverage": "热饮"
    case "zzz":
      LocalizedStringResource("statusEmoji.zzz", defaultValue: "Zzz", comment: "表情的名字：打呼噜的 Zzz")
    case "sleeping-face": "睡觉"
    case "shushing-face": "嘘"
    case "busts": "开会"
    case "telephone": "电话"
    case "rocket": "火箭"
    case "robot": "机器人"
    case "fire": "火"
    case "high-voltage": "闪电"
    case "black-cat": "黑猫"
    case "cook": "厨师"
    case "person-running": "跑步"
    case "automobile": "汽车"
    case "health-worker": "医护"
    case "droplet": "水滴"
    case "student": "学生"
    case "lotus-position": "打坐"
    case "party-popper": "礼花"
    case "office-worker": "上班"
    case "person-walking": "走路"
    case "birthday-cake": "生日蛋糕"
    case "thumbs-up": "点赞"
    default: nil
    }
  }
  /// 0.7.1 认得的那 16 个（前 16 个）：状态的 JSON 里只有它们放在 symbol 键，别的（新加的 12 个、动画表情包里的、系统表情）
  /// 放在 emoji 键——0.7.x 收拾 symbol 时会把认不得的置空再同步回来（StatusPreset.encode）
  nonisolated static let legacyIDs = Set(ids.prefix(16))
  /// 动画表情包里挑的（「动画表情」弹窗）：「pack:编号」
  nonisolated static let packPrefix = "pack:"
  /// 有人碰键盘鼠标时从屏幕底边冒出来的那双眼睛（Z17a）：不在可选的里面
  nonisolated static let eyes = "eyes"
  /// 动画文件打进包里的（另加眼睛）：自带的默认项用到的——三个状态（StatusPreset.builtIn）和三条示例提醒（Reminder.examples），
  /// 第一次用、没联网也会动。别的都在第一次用到时下载（downloadID）。要往这里加，同时把文件加回 status-emoji.swift 的表里、重新生成
  nonisolated static let bundled: Set<String> = [
    "raised-hand", "glowing-star", "alarm-clock", "hot-beverage", "sleeping-face", "waving-hand",
  ]
  /// 颜色很深、在黑底和 HUD 底板上几乎看不见的表情（「开会」的两个人影是深紫色的剪影）：告示上给它垫一团柔和的亮光
  /// （StatusEmojiView）。黑猫是亮一些的紫色，告示上那么大时看得清（截图自检 status-screen-sign-black-cat），不用垫
  nonisolated static let dim: Set<String> = ["busts"]
  /// 当小图标用（16–40 pt）时在深色外观下几乎看不见的表情：开会，加上黑猫（缩到这么小，深紫色的身子和深灰的底糊在一起）。
  /// 深色外观下给它们垫一块浅底，浅色外观不垫（needsPlate）。和 dim 是两回事：那是整屏告示上的亮光
  nonisolated static let plated: Set<String> = ["busts", "black-cat"]
  /// 浅底的灰度（和浅色外观下它们所在的底差不多亮）；圆角按色块公式 Style.Radius.tile，表情缩到底的 plateFill 那么大、
  /// 四边留一点底
  nonisolated static let plateWhite: CGFloat = 0.88
  nonisolated static let plateFill: CGFloat = 0.84

  /// 这个表情的小图标在这种外观下要不要垫浅底
  nonisolated static func needsPlate(_ id: String, dark: Bool) -> Bool {
    dark && plated.contains(id)
  }

  /// 旁白读的名字：自带的读中文名，动画表情包里的读对照表里的名字，系统表情读它本身（旁白认得表情）
  nonisolated static func name(_ id: String) -> String? {
    if let name = nameResource(id) { return String(localized: name) }
    if let pack = packID(id) { return EmojiPack.name(pack) }
    return isCustom(id) ? id : nil
  }

  /// 「pack:编号」里的编号（编号要在打进包里的对照表里）；别的是 nil
  nonisolated static func packID(_ symbol: String) -> String? {
    guard symbol.hasPrefix(packPrefix) else { return nil }
    let id = String(symbol.dropFirst(packPrefix.count))
    return EmojiPack.contains(id) ? id : nil
  }

  /// 动画表情包里一个编号存成什么：图标格子那 28 个之一就是格子里的 id，别的是「pack:编号」
  nonisolated static func symbol(forPack id: String) -> String {
    EmojiPack.choiceID(for: id) ?? packPrefix + id
  }

  /// 动画要从动画表情包下载的那个编号（纯函数）：格子里包里没带的（换成包里的编号）、「pack:编号」（这一版的对照表里有的）；
  /// 包里带着的（bundled、眼睛）、系统表情、空的、乱写的是 nil
  nonisolated static func downloadID(_ symbol: String) -> String? {
    guard bundledName(symbol) == nil else { return nil }
    let id = canonical(symbol)
    return ids.contains(id) ? EmojiPack.packID(forChoice: id) : packID(id)
  }

  /// 动画文件打进包里的那个名字（status-emoji-<名字>.heics）：bundled、眼睛，和动画包里与它们同一个的（「pack:eyes」）；别的 nil
  nonisolated private static func bundledName(_ symbol: String) -> String? {
    let id = canonical(symbol)
    let name = packID(id) ?? id
    return name == eyes || bundled.contains(name) ? name : nil
  }

  /// 系统表情（纯函数；「系统表情」那一格从系统表情面板挑的，存的就是那个字，永远按系统的样子画、不动）：正好一个字、是表情（数字、#、© 这类「也能当表情」的普通字要带表情变体或组合才算），
  /// 不长得离谱。存的值来自导入的文件、同步文件夹，按不可信输入认。这台系统的 Unicode 表还没收的字（别的 Mac 系统更新、
  /// 表情面板的字体比 Swift 的表新）落在表情的码段（U+1F000–1FAFF）里也算——不然系统旧的那台会把它当成不认识的置空、
  /// 再当本机改动同步出去，把别的 Mac 上挑的抹掉；最坏是画成一个方框
  nonisolated static func isCustom(_ symbol: String) -> Bool {
    guard symbol.count == 1, symbol.utf8.count <= 64, let first = symbol.unicodeScalars.first
    else { return false }
    let properties = first.properties
    if properties.generalCategory == .unassigned {
      return (0x1F000...0x1FAFF).contains(first.value)
    }
    guard properties.isEmoji else { return false }
    return properties.isEmojiPresentation || symbol.unicodeScalars.count > 1
  }

  /// 图标预览下面那行字（纯函数；2026-11-05 用户：系统表情和动画版要分清）：自带的、动画表情包里的写名字，系统表情写「系统表情」
  nonisolated static func caption(_ symbol: String) -> String {
    let id = canonical(symbol)
    if let name = nameResource(id) { return String(localized: name) }
    if let pack = packID(id) { return EmojiPack.name(pack) ?? String(localized: "动画表情") }
    return isCustom(id) ? String(localized: "系统表情") : ""
  }

  /// 存的值整理成一种写法（纯函数）：「pack:编号」正好是图标格子那 28 个之一的同一个动画（🚀、👥…）就换成格子里的 id——
  /// 那几个要垫浅底 / 亮光（plated、dim 按 id 认）、格子里亮的是那一格。系统表情（字）不换：用户要的就是系统的样子
  nonisolated static func canonical(_ symbol: String) -> String {
    guard let pack = packID(symbol), let choice = EmojiPack.choiceID(for: pack) else {
      return symbol
    }
    return choice
  }

  /// 能存的图标值：空（不要图标）、自带的动画表情、动画表情包里的（「pack:编号」）、系统表情。「pack:」后面只看写法
  /// （[a-z0-9-]，不超过 64 个）、不看这一版的对照表里有没有：更新版本的表情包多了编号，这里置空的话会当本机改动同步出去、
  /// 把别的 Mac 上挑的抹掉（同 isCustom 认没收进 Unicode 表的字）；画和下载只认这一版有的
  nonisolated static func isValid(_ symbol: String) -> Bool {
    symbol.isEmpty || ids.contains(symbol) || isPackSymbol(symbol) || isCustom(symbol)
  }

  nonisolated static func isPackSymbol(_ symbol: String) -> Bool {
    guard symbol.hasPrefix(packPrefix) else { return false }
    let id = symbol.dropFirst(packPrefix.count)
    return (1...64).contains(id.count)
      && id.allSatisfy { "abcdefghijklmnopqrstuvwxyz0123456789-".contains($0) }
  }

  /// 动画文件：包里带着的（bundled、眼睛）是包里的那个；别的是下好了的缓存（EmojiPack）；系统表情、空的、乱写的、还没下好的是 nil
  nonisolated static func url(_ id: String) -> URL? {
    if let name = bundledName(id) {
      return Bundle.main.url(forResource: "status-emoji-" + name, withExtension: "heics")
    }
    return downloadID(id).flatMap(EmojiPack.cachedURL)
  }

  /// 要放了：解得出（包里带着的、已经下好的）就直接解；还没下好的先下（开关开着时）再解
  static func load(_ id: String) async -> Frames? {
    if let frames = await decode(id) { return frames }
    guard await EmojiPack.shared.fetch(id) else { return nil }
    return await decode(id)
  }

  // MARK: 静止画面

  /// 静止画面：第一帧，按 id 缓存（自己挑的系统表情按那个字；下好之前是 nil、不进缓存）；没选（空）、不认识的 id 是 nil。一张 256 KB，29 个都用过约 4.4 MB，内存吃紧时
  /// 系统自己清（NSCache）。第一次要现解（约 5 ms 一张）
  static func still(_ id: String) -> CGImage? {
    if let cached = stills.object(forKey: id as NSString) { return cached }
    guard let image = firstFrame(id) else { return nil }
    stills.setObject(image, forKey: id as NSString)
    return image
  }

  /// 菜单项用的小图（16 pt）。要垫浅底的那两个是一张现画的图：垫不垫看画的那一刻的外观（菜单跟的是系统外观，或
  /// 设置 › 通用里选的），不在这里定死
  static func menuImage(_ symbol: String) -> NSImage? {
    let id = canonical(symbol)
    guard let still = still(id) ?? thumbnail(id) else {
      return isCustom(id) ? customImage(id, side: 16) : nil
    }
    let size = NSSize(width: 16, height: 16)
    return plated.contains(id)
      ? platedImage(still, size: size) : NSImage(cgImage: still, size: size)
  }

  /// 深色外观下垫着浅底的小图，浅色外观下就是表情本身。nonisolated：这个画图的闭包系统可能在任何线程上调
  /// （NSImage.h 写明的；mac-native §3），它只读传进来的图和「正在画的外观」
  nonisolated private static func platedImage(_ still: CGImage, size: NSSize) -> NSImage {
    NSImage(size: size, flipped: false) { rect in
      let dark = NSAppearance.currentDrawing().bestMatch(from: [.darkAqua, .aqua]) == .darkAqua
      var frame = rect
      if dark {
        let radius = rect.width * 0.225  // 色块公式（Style.Radius.tile；Style 绑在主线程上，这里不调它）
        NSColor(white: plateWhite, alpha: 1).setFill()
        NSBezierPath(roundedRect: rect, xRadius: radius, yRadius: radius).fill()
        let inset = rect.width * (1 - plateFill) / 2
        frame = rect.insetBy(dx: inset, dy: inset)
      }
      NSGraphicsContext.current?.imageInterpolation = .high
      NSGraphicsContext.current?.cgContext.draw(still, in: frame)
      return true
    }
  }

  /// 要下载的那些（downloadID：图标格子里包里没带的、「pack:编号」）的小缩略图（release 上的缩略图包里的，96 × 96，
  /// EmojiPack.thumbnail；包还没下好时是系统表情的字；还没下好动画时垫它，选择弹窗的格子也用它）。按编号缓存，
  /// 包里带着动画的、系统表情是 nil
  static func thumbnail(_ symbol: String) -> CGImage? {
    downloadID(symbol).flatMap(EmojiPack.thumbnail)
  }

  /// 系统表情画成一张小图（菜单项）。nonisolated：同上，画图的闭包可能在任何线程上调
  nonisolated private static func customImage(_ emoji: String, side: CGFloat) -> NSImage {
    NSImage(size: NSSize(width: side, height: side), flipped: false) { rect in
      let text = NSAttributedString(
        string: emoji, attributes: [.font: NSFont.systemFont(ofSize: side * 0.8)])
      let size = text.size()
      text.draw(at: NSPoint(x: rect.midX - size.width / 2, y: rect.midY - size.height / 2))
      return true
    }
  }

  /// 把图标格子的 28 张先在主线程外解好（格子一次要画 28 张，在主线程上现解要七八十毫秒）：解得出的（包里带着的、下好了的）
  /// 解静止画面，还没下好的解缩略图
  static func warmStills() async {
    for id in ids where stills.object(forKey: id as NSString) == nil {
      if let image = await decodeFirstFrame(id) {
        stills.setObject(image, forKey: id as NSString)
      } else if let pack = downloadID(id) {
        _ = await EmojiPack.loadThumbnail(pack)
      }
    }
  }

  private static let stills = NSCache<NSString, CGImage>()

  nonisolated private static func firstFrame(_ id: String) -> CGImage? {
    url(id).flatMap { CGImageSourceCreateWithURL($0 as CFURL, nil) }.flatMap { bitmap($0, 0) }
  }

  @concurrent nonisolated private static func decodeFirstFrame(_ id: String) async -> CGImage? {
    firstFrame(id)
  }

  // MARK: 全部帧

  /// 解好的全部帧和每帧显示多久（秒）
  nonisolated struct Frames: Sendable {
    let images: [CGImage]
    let delays: [Double]

    /// 播一遍多久
    var duration: Double { delays.reduce(0, +) }
    var keyTimes: [Double] { StatusEmoji.keyTimes(delays) }
  }

  /// 每帧时长 → CAKeyframeAnimation 离散模式的 keyTimes（纯函数）：比帧数多一个，从 0 到 1，
  /// 第 i 帧从 keyTimes[i] 显示到 keyTimes[i + 1]
  nonisolated static func keyTimes(_ delays: [Double]) -> [Double] {
    let total = delays.reduce(0, +)
    guard total > 0 else { return [] }
    var elapsed = 0.0
    return [0]
      + delays.map { delay in
        elapsed += delay
        return elapsed / total
      }
  }

  /// 解出一个表情的全部帧（mac-native §3 @concurrent 第 1 类：图片解码；73 帧约 0.3 s）。不到两帧、文件不在是 nil；
  /// 中途被取消（退出了、换了表情）也是 nil，不解完
  @concurrent nonisolated static func decode(_ id: String) async -> Frames? {
    guard let url = url(id), let source = CGImageSourceCreateWithURL(url as CFURL, nil) else {
      return nil
    }
    var images: [CGImage] = []
    var delays: [Double] = []
    for index in 0..<CGImageSourceGetCount(source) {
      guard !Task.isCancelled else { return nil }
      guard let image = bitmap(source, index) else { continue }
      images.append(image)
      delays.append(delay(source, index))
    }
    return images.count > 1 ? Frames(images: images, delays: delays) : nil
  }

  /// 第 index 帧解成一张现成的位图（预乘透明度的 BGRA，图层直接能用）。ImageIO 给的图是「用到再解」的，HEICS 的帧还每画
  /// 一次重解一次（实测：73 帧第一遍画 0.31 s，再画一遍还是 0.31 s，带 ShouldCacheImmediately 也一样）——所以当场画进
  /// 位图，播的时候只是换一张现成的图
  nonisolated static func bitmap(_ source: CGImageSource, _ index: Int) -> CGImage? {
    guard let image = CGImageSourceCreateImageAtIndex(source, index, nil),
      let context = CGContext(
        data: nil, width: image.width, height: image.height, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB) ?? CGColorSpaceCreateDeviceRGB(),
        bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue
          | CGBitmapInfo.byteOrder32Little.rawValue)
    else { return nil }
    context.draw(image, in: CGRect(x: 0, y: 0, width: image.width, height: image.height))
    return context.makeImage()
  }

  /// 这一帧显示多久：文件里写着的（转换脚本原样留下的，都是 0.041 s）；没写就按每秒 24 帧
  nonisolated private static func delay(_ source: CGImageSource, _ index: Int) -> Double {
    let properties = CGImageSourceCopyPropertiesAtIndex(source, index, nil) as? [CFString: Any]
    let heics = properties?[kCGImagePropertyHEICSDictionary] as? [CFString: Any]
    let seconds =
      heics?[kCGImagePropertyHEICSUnclampedDelayTime] as? Double
      ?? heics?[kCGImagePropertyHEICSDelayTime] as? Double ?? 0
    return seconds > 0 ? seconds : 1.0 / 24
  }

  // MARK: 播

  static let animationKey = "statusEmoji"

  /// 让图层从第一帧起循环播这些帧：按帧换 contents 的离散关键帧动画，图层自己的 contents 不动（动画一拿掉就什么都
  /// 不显示）。已经在播同一份就不动，不从头来
  static func play(_ frames: Frames, on layer: CALayer) {
    let playing = layer.animation(forKey: animationKey) as? CAKeyframeAnimation
    guard playing?.values?.first as AnyObject? !== frames.images.first else { return }
    let animation = CAKeyframeAnimation(keyPath: "contents")
    animation.values = frames.images
    animation.keyTimes = frames.keyTimes.map { NSNumber(value: $0) }
    animation.calculationMode = .discrete
    animation.duration = frames.duration
    animation.repeatCount = .infinity
    layer.add(animation, forKey: animationKey)
  }
}

/// 告示上的一个表情（大小由用的地方定）：静止画面垫着——帧还没解好、动画关着、屏外截图里看到的就是它；帧来了换成在播的
/// 图层，从第一帧开始，和静止画面是同一张，接得上。在播时静止画面藏起来：不藏的话帧的透明处会透出下面的第一帧
struct StatusEmojiView: View {
  let symbol: String
  var frames: StatusEmoji.Frames?

  init(id: String, frames: StatusEmoji.Frames? = nil) {
    symbol = id
    self.frames = frames
  }

  var body: some View {
    let _ = EmojiPack.shared.generation  // 动画表情下好了跟着重画
    let id = StatusEmoji.canonical(symbol)
    ZStack {
      if let still = StatusEmoji.still(id) ?? StatusEmoji.thumbnail(id) {
        // 动画表情包里还没下好的先垫包里带的小缩略图（同一个样子，糊一点）
        Image(decorative: still, scale: 1)
          .resizable()
          .interpolation(.high)
          .opacity(frames == nil ? 1 : 0)
      } else if StatusEmoji.isCustom(id) {
        // 系统表情：系统表情字体画、不动，按给的大小（这么大时略软，可以接受）
        GeometryReader { proxy in
          Text(id)
            .font(.system(size: min(proxy.size.width, proxy.size.height) * 0.82))
            .frame(width: proxy.size.width, height: proxy.size.height)
        }
        .accessibilityHidden(true)
      }
      if let frames { EmojiPlayer(frames: frames) }
    }
    .task(id: symbol) { await EmojiPack.shared.fetch(symbol) }  // 显示到的就是选上的：下它
    .background {
      // 深色的表情垫一团亮光才看得见（只画一次的小渐变，比表情大一圈）
      if StatusEmoji.dim.contains(id) {
        GeometryReader { proxy in
          let side = min(proxy.size.width, proxy.size.height)
          RadialGradient(
            colors: [.white.opacity(0.3), .white.opacity(0)], center: .center, startRadius: 0,
            endRadius: side * 0.7
          )
          .frame(width: side * 1.5, height: side * 1.5)
          .position(x: proxy.size.width / 2, y: proxy.size.height / 2)
        }
      }
    }
  }
}

/// 在播的那一层：一个只有图层的视图。视图一拆动画就拿掉，帧跟着放手
private struct EmojiPlayer: NSViewRepresentable {
  let frames: StatusEmoji.Frames

  func makeNSView(context: Context) -> NSView {
    let view = NSView()
    view.wantsLayer = true
    view.layer?.contentsGravity = .resizeAspect
    return view
  }

  func updateNSView(_ view: NSView, context: Context) {
    if let layer = view.layer { StatusEmoji.play(frames, on: layer) }
  }

  static func dismantleNSView(_ view: NSView, coordinator: ()) {
    view.layer?.removeAnimation(forKey: StatusEmoji.animationKey)
  }
}

/// 列表里一个状态的小图标（设置的列表行和详情页页头、启动器的状态行）：选了表情的是表情的静止画面，没选的是家族色块里
/// 「只有几行字」的符号。深色外观下颜色很深的那两个表情垫一块浅底（StatusEmoji.plated），不然看不见
struct StatusPresetIcon: View {
  /// StatusPreset.symbol：表情 id 或自己挑的系统表情，空 = 没选
  let stored: String
  var size: CGFloat = 24
  /// 没选表情时家族色块里的符号和颜色（提醒用自己的，ReminderIcon）
  var plainSymbol = StatusPreset.plainSymbol
  var plainColor = Style.Family.statusScreen
  @Environment(\.colorScheme) private var scheme

  init(
    symbol: String, size: CGFloat = 24, plainSymbol: String = StatusPreset.plainSymbol,
    plainColor: Color = Style.Family.statusScreen
  ) {
    stored = symbol
    self.size = size
    self.plainSymbol = plainSymbol
    self.plainColor = plainColor
  }

  /// 动画表情包里和自带的是同一个动画的按自带的画（要垫浅底的那两个才垫得上）
  private var symbol: String { StatusEmoji.canonical(stored) }

  var body: some View {
    let _ = EmojiPack.shared.generation  // 动画表情下好了换成它的静止画面
    icon.task(id: stored) { await EmojiPack.shared.fetch(stored) }
  }

  @ViewBuilder private var icon: some View {
    if StatusEmoji.packID(symbol) != nil,
      let still = StatusEmoji.still(symbol) ?? StatusEmoji.thumbnail(symbol)
    {
      Image(decorative: still, scale: 1)
        .resizable()
        .interpolation(.high)
        .frame(width: size, height: size)
    } else if StatusEmoji.isCustom(symbol) {
      Text(symbol)
        .font(.system(size: size * 0.82))
        .frame(width: size, height: size)
        .accessibilityHidden(true)
    } else if let still = StatusEmoji.still(symbol) ?? StatusEmoji.thumbnail(symbol) {
      // 格子里的表情：还没下好的先垫缩略图（同一个样子，糊一点）
      let plated = StatusEmoji.needsPlate(symbol, dark: scheme == .dark)
      Image(decorative: still, scale: 1)
        .resizable()
        .interpolation(.high)
        .frame(width: size, height: size)
        .scaleEffect(plated ? StatusEmoji.plateFill : 1)
        .background {
          if plated {
            RoundedRectangle(cornerRadius: Style.Radius.tile(size), style: .continuous)
              .fill(Color(white: StatusEmoji.plateWhite))
          }
        }
    } else {
      KindTile(symbol: plainSymbol, color: plainColor, size: size)
    }
  }
}
