// 钉图：把截图钉在原位置当参考。不激活本 App、出现时不抢键盘（修旧版钉图抢焦点，§11 #48）；
// 拖动移动，双击或 Esc 关闭（Esc、按键要先点一下钉图）。缩放（2026-11-24 拍板，按系统手势规范）：触控板捏合、鼠标滚轮以鼠标为锚点；
// 触控板两指滑不缩放（系统里它是滚动），妙控鼠标没有捏合、滑动照旧缩放；按住 ⌘ 滚动 / 两指滑是调透明度（scrollUse）。
// 拖边、拖角也是缩放（2026-12-24 用户要的）：对边 / 对角不动、保持宽高比；自己做，不给窗口 .resizable——带上它，拖到屏幕顶上
// 松手系统的窗口平铺会把钉图撑满，带阴影的窗口截图的边也不在窗口的边上。
// 按 A 标注（2026-12-30）：在标注遮罩里打开这张，点「完成」换回钉图上；标注记在这张钉图上，再按 A 接着改，关掉就没了。
// 按键和截图出图一致（体检 C9 D17）：⌘C 拷贝、O 识字并拷贝、⌘S 存储到快速保存的文件夹、⇧⌘S 另存为…、⌘+ / ⌘- 放大 / 缩小（以钉图中心）、
// ⌘0 原始大小、⌘W 关闭；右键菜单：拷贝 / 标注… / 识字并拷贝 / 翻译 / 存储到「桌面」/ 另存为… / 共享…（产品体检 C5）｜ 透明度 / 放大 / 缩小 /
// 原始大小 / 隐藏边框和阴影 ｜ 关闭，
// VoiceOver 的自定义动作同一份（B45）。
// 右键「隐藏边框和阴影」（2026-12-29，issue #126）：只留图本身，管所有钉图、之后新钉的也照这样（Prefs.pinHidesFrame）；指针停在上面时
// 描一圈细边（白底图钉在白底窗口上才找得到边）。
// 透明度是 10–100% 的滑块（2026-10-03 用户要求，原来点一下换一档；对标 CleanShot 的钉图）：悬停圆钮点开、右键「透明度 ▸」里是同一行，
// 拖动实时生效。滑块放在菜单里：菜单是自己的窗口，钉图整个窗口按透明度变淡，滑块放进钉图里会跟着一起淡。
// 长截图时和选区相交的钉图让开（B40：不接鼠标、淡到 0.3，滚轮和自动滚动落到下面的窗口）。
// 隐藏 / 显示、关闭全部是两个全局动作（HotKeyAction.pinsToggle / pinsClose，默认不设键；菜单栏、启动器、主界面里有钉图时列）；关闭全部之后
// 岛上「撤销」原样放回（PinBoard.Closed）。
// 缩放也有同样的一行滑块（2026-12-31 用户要的，原来是缩小、放大两颗圆钮）：两头 − / + 各变一档，点百分比回原始大小。
// Whisker（mac-whisker §6 钉图）：圆角 10 + 系统阴影；钉上时窗口 1.04 → 1 弹簧回弹（超过半屏的只淡入）；悬停 0.3 s 后右上角淡入缩放 / 透明度 / 关闭三个
// 22 pt HUD 圆钮；缩放时中央 HUD 显示百分比、按着 ⌘ 滚动时显示「透明度 N%」，停手 0.7 s 淡出；关闭时缩到 0.92 并淡出 0.16 s。
// 不做点击穿透（穿透要全局抢一个热键才能再点回来）、不做钉图历史；钉图会出现在之后的截图里。
// 「钉住剪贴板里的图」（第二轮体检 F1）：从剪贴板取图（只读）、解码、找钉的位置在这里，AppDelegate.pinClipboard 串起来。
// 剪贴板里是文字时（issue #4，同贴图工具）把文字排成一张卡片图再钉（clipboardText / textCard），之后就是一张普通的钉图。
// 钉图上选字（2026-11-17 拍板 C1–C5，设置 › 截图「钉图上的字可以直接选」默认开）：鼠标第一次停上来时用系统的实况文本
// （VisionKit：识别在系统服务里跑，本进程只多十来 MB）认出图里的字，叠一层 ImageAnalysisOverlayView：字上拖动选字、双击选词，
// 空白处的拖动 / 双击 / 滚轮照旧给钉图（实测选字层不接），按住 ⌥ 在哪拖都是挪；⌘C 有选中的字时拷贝字、⌘A 全选，Esc 先清选区。
// 右键不用系统那份菜单（拷贝绕过 Paster、动作是私有方法），一律换成钉图自己的。

import AppKit
import Carbon.HIToolbox
import ImageIO
import Observation
import SwiftUI
import UniformTypeIdentifiers
import VisionKit

@Observable final class PinBoard {
  private(set) var panels: [PinPanel] = []
  /// 触控板捏合（Kitty 不在前台时系统的捏合到不了钉图，PinPinch 文件头）：指针停在哪张钉图上就跟哪张
  @ObservationIgnored let pinch = PinPinch()
  private(set) var isHidden = false
  /// 边框和阴影藏没藏记在哪（Prefs.pinHidesFrame）；单测换成临时的
  @ObservationIgnored var defaults = UserDefaults.standard
  /// 拷贝 / 快速保存 / 另存为 / 识字并拷贝 / 翻译（动作、图、像素 / 点；.pin 不会来），由 AppDelegate 接到截图的输出上
  @ObservationIgnored var output: @MainActor (RegionSelector.Action, CGImage, CGFloat) -> Void = {
    _, _, _ in
  }
  /// 右键「上传并拷贝链接」（2026-12-19，AppDelegate 接：编码好交给 ShotUpload.run）：图、像素 / 点
  @ObservationIgnored var upload: @MainActor (CGImage, CGFloat) -> Void = { _, _ in }
  /// 右键「标注…」/ A（2026-12-30，AppDelegate 接：标注遮罩里打开它的原图和标注，标完调 PinPanel.show(_:)）
  @ObservationIgnored var annotate: @MainActor (PinPanel) -> Void = { _ in }
  /// 钉图上选中的字拿去做什么（2026-11-17 拍板 C3）
  enum TextAction { case copy, translate, search }
  /// 选中的字的拷贝 / 翻译 / 搜索，由 AppDelegate 接（拷贝走 Paster.write(string:record: true) + 刘海岛、翻译开翻译浮窗、
  /// 搜索用启动器排第一的搜索引擎）；单测接住看，不碰真的剪贴板。查询（系统词典的小窗）钉图自己弹
  @ObservationIgnored var textOutput: @MainActor (TextAction, String) -> Void = { _, _ in }

  /// 选中的字能不能查询：一行、不超过 40 个字（词典查的就是词和短语；一大段交给它会画成伸出钉图的一长行、什么也查不到）
  nonisolated static func looksUp(_ text: String) -> Bool {
    !text.isEmpty && text.count <= 40 && !text.contains(where: \.isNewline)
  }

  /// frame：截图时选区的位置（点，全局坐标）。钉图不抢键盘、VoiceOver 的焦点不在它上面：主动播报
  /// window：透明圆角带阴影的窗口截图（第五轮体检 N1，截图交出来、历史里记着的标记，不按透明度猜）——钉上去不套圆角和描边、
  /// 不加系统阴影，悬停的圆钮放在窗口里、不悬在阴影的留边上
  func pin(_ image: CGImage, frame: CGRect, window: Bool = false) {
    // 钉图归截图这个功能（Feature）：关着时哪条路过来（剪贴板、角落的缩略图…）都不钉，入口那边也藏了
    guard Feature.screenshot.isOn else { return }
    if isHidden { toggleHidden() }
    let panel = PinPanel(image: image, frame: frame, board: self, window: window)
    panel.hidesFrame = defaults.bool(forKey: Prefs.pinHidesFrame)
    panels.append(panel)
    panel.popIn()
    Log.screenshot.info("钉图 \(image.width)×\(image.height) px · 共 \(panels.count) 张")
    Island.announce("已钉到屏幕")
  }

  /// 长截图开始（体检 B40）：和选区相交的钉图让开——不接鼠标（滚轮、自动滚动的合成滚轮落到下面的窗口，不再缩放钉图）、
  /// 淡到 0.3（还看得见）。长截图滤掉了本 App，长图里本来就没有钉图
  func suspend(covering region: CGRect) {
    for panel in panels where panel.frame.intersects(region) { panel.suspend() }
  }

  /// 长截图结束（拷贝、存储、取消、出错都走这里）：放回原来的透明度、重新接鼠标
  func resume() {
    for panel in panels { panel.resume() }
  }

  func close(_ panel: PinPanel) {
    panels.removeAll { $0 === panel }
    Log.screenshot.info("关掉一张钉图 · 剩 \(panels.count) 张")
    if panels.isEmpty { isHidden = false }
    panel.fadeOut()
  }

  /// 「关闭全部钉图」关掉的那一批：窗口原样留着，拿它能放回来（restore）。岛上「撤销」那个按钮拿着它，提示收了就放掉、
  /// 图跟着释放
  final class Closed {
    let panels: [PinPanel]
    init(_ panels: [PinPanel]) { self.panels = panels }
  }

  /// 还能撤销的那一批（弱引用，提示收了就是 nil）：连按两下快捷键时，第二下不把「撤销」顶掉
  @ObservationIgnored private(set) weak var closed: Closed?

  @discardableResult func closeAll() -> Closed {
    Log.screenshot.info("关掉全部钉图（\(panels.count) 张）")
    sortByStacking()
    let closed = Closed(panels)
    self.closed = closed
    for panel in panels { panel.fadeOut() }
    panels = []
    isHidden = false
    return closed
  }

  /// 撤销「关闭全部钉图」：还是原来那几扇窗口，位置、大小、透明度、认出来的字、谁压着谁都在。原来藏着的也露出来（不然看不出放回来了）
  func restore(_ closed: Closed) {
    guard Feature.screenshot.isOn else { return }  // 同 pin：功能刚关掉
    if isHidden { toggleHidden() }
    Log.screenshot.info("放回关掉的钉图（\(closed.panels.count) 张）")
    panels += closed.panels
    for panel in closed.panels {
      panel.hidesFrame = defaults.bool(forKey: Prefs.pinHidesFrame)  // 关着的时候可能换过
      panel.reappear()
    }
  }

  /// 右键「隐藏 / 显示边框和阴影」：记下来，开着的钉图一起变
  fileprivate func setHidesFrame(_ hides: Bool) {
    defaults.set(hides, forKey: Prefs.pinHidesFrame)
    Log.screenshot.info(hides ? "钉图的边框和阴影藏起" : "钉图的边框和阴影露出")
    for panel in panels { panel.hidesFrame = hides }
  }

  /// 没有钉图时不动（快捷键随时按得到；翻成「藏着」的话菜单里就写错了）
  func toggleHidden() {
    guard !panels.isEmpty else { return }
    sortByStacking()
    isHidden.toggle()
    Log.screenshot.info(isHidden ? "钉图藏起" : "钉图露出")
    for panel in panels {
      if isHidden { panel.hide() } else { panel.orderFrontRegardless() }
    }
  }

  /// 收走之前照屏幕上的叠放从后到前排好：再出来时依次摆到最前，还是原来那样叠着
  private func sortByStacking() {
    // orderedIndex 不认 NSPanel，照窗口编号认。对不齐就不动：宁可叠放乱，不能少一张
    let front = (NSWindow.windowNumbers(options: .allSpaces) ?? []).compactMap { number in
      panels.first { $0.windowNumber == number.intValue }
    }
    if front.count == panels.count { panels = front.reversed() }
  }
}

// MARK: 钉住剪贴板里的图（第二轮体检 F1）

extension PinBoard {
  /// 剪贴板里要钉的图在哪
  nonisolated enum Source: Equatable, Sendable {
    /// 剪贴板上的图片数据（PNG、TIFF、JPEG、HEIC…，排在最前的那一种）
    case data(Data)
    /// 从访达复制的图片文件
    case file(URL)
  }

  /// 取出剪贴板里要钉的图（只读：不写剪贴板、不记历史；单测传临时的具名剪贴板）。有文件就只看文件，取第一个是图片的
  /// （按扩展名：png、jpg、heic、gif…）——访达复制文件时还会放一份文件图标的 TIFF，不能钉成图标，所以非图片文件就是没有；
  /// 没有文件才取第一种图片数据（网页「拷贝图像」常连着网址、HTML 一起放，带着文字也照样取图）。文字、色值、空 → nil
  static func clipboardImage(in pasteboard: NSPasteboard = .general) -> Source? {
    let options: [NSPasteboard.ReadingOptionKey: Any] = [.urlReadingFileURLsOnly: true]
    if let files = pasteboard.readObjects(forClasses: [NSURL.self], options: options) as? [URL],
      !files.isEmpty
    {
      let image = files.first {
        UTType(filenameExtension: $0.pathExtension)?.conforms(to: .image) == true
      }
      return image.map(Source.file)
    }
    let type = pasteboard.types?.first { UTType($0.rawValue)?.conforms(to: .image) == true }
    return type.flatMap { pasteboard.data(forType: $0) }.map(Source.data)
  }

  /// 剪贴板里要钉的文字（issue #4）：没有图片时才轮到它（AppDelegate 先问 clipboardImage）。有文件就不算（访达复制文件时
  /// 字符串是文件名）；密码管理器标了 ConcealedType 的不钉（不把密码明着摆在屏幕上，同剪贴板历史不记它）。
  /// 收拾同 pinnableText
  static func clipboardText(in pasteboard: NSPasteboard = .general) -> String? {
    let options: [NSPasteboard.ReadingOptionKey: Any] = [.urlReadingFileURLsOnly: true]
    if let files = pasteboard.readObjects(forClasses: [NSURL.self], options: options),
      !files.isEmpty
    {
      return nil
    }
    guard pasteboard.types?.contains(.init("org.nspasteboard.ConcealedType")) != true else {
      return nil
    }
    return pasteboard.string(forType: .string).flatMap(pinnableText)
  }

  /// 要钉的文字（纯函数；剪贴板、剪贴板历史里的文字条目共用）：首尾的空行去掉，行首的缩进留着；只有空白 → nil
  nonisolated static func pinnableText(_ raw: String) -> String? {
    let text = raw.trimmingCharacters(in: .newlines)
    return text.allSatisfy(\.isWhitespace) ? nil : text
  }

  /// 文字卡片最大多大（点）：宽 560、不超过可见区的六成；高到可见区的八成（clipboardFrame 超过八成才缩，卡片不会被缩小）
  static func textCardLimit(visible: CGRect) -> CGSize {
    CGSize(width: min(560, visible.width * 0.6), height: visible.height * 0.8)
  }

  /// 把文字排成一张卡片图（issue #4）：15 pt 系统字、行距 3.5（同翻译的阅读字号）、四周 12，底和字是系统的文本底色 / 文本色，
  /// 按 appearance 定深浅（钉的那一刻；之后换深浅色不跟，钉图本来就是一张图）。宽按最长的那行、超过 limit 折行；
  /// 高超过 limit 的截掉，最后一行末尾「…」。scale = 屏幕倍率（像素 ÷ 它 = 点，同钉图）。圆角由钉图自己裁。
  /// ponytail: 只排纯文字（不读 RTF / HTML 的格式、不认色值）；正文先截到 2 万字再排，几屏长的文字只钉得下开头
  static func textCard(
    _ text: String, scale: CGFloat, limit: CGSize, appearance: NSAppearance
  ) -> CGImage? {
    let padding: CGFloat = 12
    let font = NSFont.systemFont(ofSize: 15)
    let paragraph = NSMutableParagraphStyle()
    paragraph.lineSpacing = 3.5
    let string = NSAttributedString(
      string: String(text.prefix(20_000)),
      attributes: [.font: font, .paragraphStyle: paragraph, .foregroundColor: NSColor.textColor])
    let inner = CGSize(width: limit.width - padding * 2, height: limit.height - padding * 2)
    let options: NSString.DrawingOptions = [.usesLineFragmentOrigin, .usesFontLeading]
    let fitted = string.boundingRect(
      with: CGSize(width: inner.width, height: .greatestFiniteMagnitude), options: options)
    // 放不下就截到整行（行高 = 字体行高 + 行距），最后一行由 truncatesLastVisibleLine 补「…」
    let line = NSLayoutManager().defaultLineHeight(for: font) + paragraph.lineSpacing
    let height =
      fitted.height <= inner.height ? fitted.height : (inner.height / line).rounded(.down) * line
    let size = CGSize(
      width: ceil(min(fitted.width, inner.width)) + padding * 2, height: ceil(height) + padding * 2)
    let (width, pixelHeight) = (Int(size.width * scale), Int(size.height * scale))
    guard width > 0, pixelHeight > 0,
      let context = CGContext(
        data: nil, width: width, height: pixelHeight, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue
          | CGBitmapInfo.byteOrder32Little.rawValue)
    else { return nil }
    // 翻转成左上角原点，文字从上往下排
    context.translateBy(x: 0, y: CGFloat(pixelHeight))
    context.scaleBy(x: scale, y: -scale)
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(cgContext: context, flipped: true)
    appearance.performAsCurrentDrawingAppearance {
      NSColor.textBackgroundColor.setFill()
      CGRect(origin: .zero, size: size).fill()
      string.draw(
        with: CGRect(x: padding, y: padding, width: inner.width, height: ceil(height)),
        options: options.union(.truncatesLastVisibleLine))
    }
    NSGraphicsContext.restoreGraphicsState()
    return context.makeImage()
  }

  /// 解码（mac-native §3 @concurrent 第 1 类）：缩略图接口按原尺寸整张解码，顺带按 EXIF 方向转正；GIF 取第一帧。
  /// 解不出来（文件没了、ImageIO 不认的格式如 SVG）是 nil
  @concurrent nonisolated static func decode(_ source: Source) async -> CGImage? {
    let image =
      switch source {
      case .data(let data): CGImageSourceCreateWithData(data as CFData, nil)
      case .file(let url): CGImageSourceCreateWithURL(url as CFURL, nil)
      }
    guard let image,
      let properties = CGImageSourceCopyPropertiesAtIndex(image, 0, nil) as? [CFString: Any],
      let width = properties[kCGImagePropertyPixelWidth] as? Int,
      let height = properties[kCGImagePropertyPixelHeight] as? Int, width > 0, height > 0
    else { return nil }
    let options: [CFString: Any] = [
      kCGImageSourceCreateThumbnailFromImageAlways: true,
      kCGImageSourceCreateThumbnailWithTransform: true,
      kCGImageSourceThumbnailMaxPixelSize: decodedSide(width: width, height: height),
    ]
    return CGImageSourceCreateThumbnailAtIndex(image, 0, options as CFDictionary)
  }

  /// 解码出来的长边（纯函数）：超过 ImageStore.maxPixels（约 8K × 5K，剪贴板记图的上限）的等比缩到它以内——钉图本来就
  /// 缩在屏幕 80% 以内，上亿像素的全景图整张解码要几百 MB、钉着就一直占着。
  /// ponytail: 这样缩过的钉图拷贝 / 存储出来的也是缩过的那张，要原图就从文件拿
  nonisolated static func decodedSide(width: Int, height: Int) -> Int {
    let fit = min(1, (Double(ImageStore.maxPixels) / Double(width * height)).squareRoot())
    return Int(Double(max(width, height)) * fit)
  }

  /// 钉在哪（纯函数）：同剪贴板面板「钉到屏幕」（ClipboardPanelModel.pinFrame：可见区中央、超过 80% 等比缩小），
  /// 第几张取「从中央往右下数第一个空格」——已有钉图的中心落在那一格上（±1 点）就往下一格，连按几次依次错开 24 点。
  /// 不按钉图总数排：截图原地钉的、别的屏上的、拖走了的不占格，不该把新的一张挤离中央（按总数排的话钉图一多就一路错到
  /// 屏幕外）；关掉、挪走一张就让出它那一格
  static func clipboardFrame(
    pixels: CGSize, scale: CGFloat, visible: CGRect, pinned: [CGRect]
  ) -> CGRect {
    func slot(_ index: Int) -> CGRect {
      ClipboardPanelModel.pinFrame(pixels: pixels, scale: scale, visible: visible, index: index)
    }
    var index = 0
    while pinned.contains(where: {
      abs($0.midX - slot(index).midX) <= 1 && abs($0.midY - slot(index).midY) <= 1
    }) {
      index += 1
    }
    return slot(index)
  }

  /// 钉回当初框的那一块（纯函数）：大小按图的宽高比重算——选区宽，太高的等比缩到可见区高度的 90%，顶边对齐选区、
  /// 底边不出可见区。截图的图和选区同比例，照原样；长截图记的是选区（比图矮得多），直接拿它当窗口大小会被压扁。
  /// 常驻缩略图钉长截图、截图历史 / 晾衣绳钉回去都走它
  static func restoredFrame(pixels: CGSize, source: CGRect, visible: CGRect) -> CGRect {
    let aspect = pixels.height / max(pixels.width, 1)
    var size = CGSize(width: source.width, height: source.width * aspect)
    if size.height > visible.height * 0.9 {
      size = CGSize(width: visible.height * 0.9 / aspect, height: visible.height * 0.9)
    }
    return CGRect(
      x: source.minX, y: max(source.maxY - size.height, visible.minY), width: size.width,
      height: size.height)
  }

  /// 历史里的一条钉到哪（纯函数，第四轮体检 E3）：当初那一块还在某块屏上就钉回去（restoredFrame，按那块屏的可见区）；
  /// 没记位置（老条目）、或那块屏已经拔掉（和现在哪块屏都不相交）就钉在 fallback 可见区的中央（clipboardFrame）。
  /// screens：每块屏的 frame 和 visibleFrame
  static func historyFrame(
    pixels: CGSize, scale: CGFloat, source: CGRect?, screens: [(frame: CGRect, visible: CGRect)],
    fallback: CGRect, pinned: [CGRect]
  ) -> CGRect {
    guard let source, let screen = screens.first(where: { $0.frame.intersects(source) }) else {
      return clipboardFrame(pixels: pixels, scale: scale, visible: fallback, pinned: pinned)
    }
    return restoredFrame(pixels: pixels, source: source, visible: screen.visible)
  }
}

/// 一张钉图。无边框窗口默认当不了 key（收不到 Esc / ⌘C），所以要子类化
final class PinPanel: NSPanel {
  /// 滚轮缩放用的增量（点，乘 0.01 再取 e 的幂）：触控板、妙控鼠标给的像素增量照用；滚轮给的是行，一行算 8 点。平滑滚动
  /// （Kitty 的插件或别的工具）把一格滚轮换成一串像素增量、一行约 40 点（ScrollSmoothing.Settings.pointsPerLine 的 100%），
  /// 这种没有手势阶段（触控板、妙控鼠标的总带着开始 / 变化 / 结束或惯性）：按一行 8 点折回来，不然一格放大约 50%（不开时约 8%，issue #37）
  static func zoomDelta(_ deltaY: CGFloat, precise: Bool, phased: Bool) -> CGFloat {
    guard precise else { return deltaY * 8 }
    return phased ? deltaY : deltaY * 8 / 40
  }

  /// 一下滚动拿来做什么（纯函数，2026-11-24 拍板）
  enum ScrollUse: Equatable {
    /// 缩放：zoomDelta 折算过的点（一行 8 点），乘 0.01 再取 e 的幂
    case zoom(CGFloat)
    /// 调透明度：加多少（一行 5%，同一个折算）
    case opacity(CGFloat)
    /// 不管
    case none
  }

  /// 按着 ⌘ = 调透明度（滚轮、触控板、妙控鼠标都算；惯性不调——甩一下就从 100% 掉到 10%）；触控板（带手势阶段、不是妙控鼠标）
  /// 不缩放——系统里两指滑是滚动，缩放交给捏合；滚轮、平滑滚动换出来的滚轮、妙控鼠标（没有捏合）缩放。
  /// command 由调用方按这一下手势开始时定（中途松开 ⌘ 不换用途）。phased、momentum 是手指滑出来的才算：鼠标工具给滚轮
  /// 加上的手势阶段由调用方按发送设备去掉（PinView.device(of:)），和没有阶段的平滑滚动走同一条
  static func scrollUse(
    _ deltaY: CGFloat, precise: Bool, phased: Bool, momentum: Bool, command: Bool,
    magicMouse: Bool
  ) -> ScrollUse {
    let delta = zoomDelta(deltaY, precise: precise, phased: phased)
    if command { return momentum ? .none : .opacity(delta * 0.05 / 8) }
    return phased && !magicMouse ? .none : .zoom(delta)
  }

  /// 指针按在哪条边（离边 6 点以内）、哪个角（两条边都在 12 点以内：圆角让角上空了一块，要大一点才抓得住），都不在是 nil
  /// = 挪动。很小的钉图各边最多占四分之一，中间一半总留给挪动（纯函数）
  static func resizeHandle(at point: CGPoint, in rect: CGRect) -> RegionSelector.Handle? {
    let most = min(rect.width, rect.height) / 4
    func handle(_ inner: CGFloat) -> RegionSelector.Handle? {
      RegionSelector.handle(at: point, in: rect, tolerance: 4, inner: min(inner, most))
    }
    if let near = handle(12), [.bottomLeft, .bottomRight, .topRight, .topLeft].contains(near) {
      return near
    }
    return handle(6)
  }

  /// 把 handle 那条边 / 那个角拖到 point：缩放几倍、哪一点不动（对边的中点 / 对角）。拖角取对角线上离指针最近的那一点；
  /// 拖过了头（越过不动的那一点）给很小的正数，由缩放夹到最小（纯函数）
  static func resize(_ handle: RegionSelector.Handle, of rect: CGRect, to point: CGPoint)
    -> (factor: CGFloat, anchor: CGPoint)
  {
    let held = handle.point(in: rect)
    let anchor = CGPoint(x: 2 * rect.midX - held.x, y: 2 * rect.midY - held.y)
    let (dx, dy) = (held.x - anchor.x, held.y - anchor.y)
    let along = (point.x - anchor.x) * dx + (point.y - anchor.y) * dy
    return (max(along / (dx * dx + dy * dy), 0.001), anchor)
  }

  /// 拖着时钉图此刻在哪（纯函数）：拖动是窗口服务器挪的窗口，这期间 window.frame 约 0.1 秒才跟上一次（2026-12-24 屏上探针），
  /// 照它缩放钉图会跳回老地方。grip = 指针离钉图左下角多远，nil = 没拖着、frame 就是准的
  static func dragged(_ frame: CGRect, grip: CGPoint?, mouse: CGPoint) -> CGRect {
    guard let grip else { return frame }
    return CGRect(
      origin: CGPoint(x: mouse.x - grip.x, y: mouse.y - grip.y), size: frame.size)
  }

  init(image: CGImage, frame: CGRect, board: PinBoard, window: Bool = false) {
    // styleMask 必须在 init 里一次写全：.nonactivatingPanel 初始化后再加不生效
    super.init(
      contentRect: frame, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered,
      defer: false)
    level = .floating
    collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
    hidesOnDeactivate = false
    isReleasedWhenClosed = false
    // 透明窗口 + 圆角内容：系统阴影按内容形状算（改尺寸后 invalidateShadow）。带阴影的窗口截图（第五轮体检 N1）不再加
    // 系统阴影：它的四周就是画好的阴影
    isOpaque = false
    backgroundColor = .clear
    hasShadow = !window
    animationBehavior = .none
    let view = PinView(image: image, size: frame.size, board: board, window: window)
    contentView = view
    initialFirstResponder = view
    setFrame(frame, display: false)
  }

  override var canBecomeKey: Bool { true }
  override var canBecomeMain: Bool { false }

  /// 标注用的（2026-12-30）：没画标注的原图和画在它上面的标注（点坐标）；scale：像素 / 点
  private(set) lazy var original = view.image
  private(set) var annotations: [Annotation] = []
  var scale: CGFloat { view.scale }
  private var view: PinView { contentView as! PinView }

  /// 标完了：钉着的换成画好标注的那张，左上角、缩放、透明度都不动。裁过的窗口截图四周不再是画好的阴影，当成普通的图
  func show(_ image: CGImage, original: CGImage, annotations: [Annotation], cropped: Bool) {
    finishPopIn()
    (self.original, self.annotations) = (original, annotations)
    view.replace(image, window: view.shaped && !cropped)
    hasShadow = !view.shaped && !hidesFrame
    invalidateShadow()
  }

  /// 藏起圆角、描边和系统阴影，只留图本身。带阴影的窗口截图本来就都没有。
  /// ponytail: 钉上、放回、右键切换时才设；导入、同步换了这个偏好，开着的钉图不跟着变，下一张起才照新的
  var hidesFrame = false {
    didSet {
      guard hidesFrame != oldValue, let view = contentView as? PinView, !view.shaped else { return }
      hasShadow = !hidesFrame
      view.needsDisplay = true
    }
  }

  /// 用户选的透明度（0.1–1，透明度滑块）：长截图让开时窗口临时淡到 0.3，结束后回到它
  var opacity: CGFloat = 1 {
    didSet { if !isSuspended { alphaValue = opacity } }
  }
  /// 长截图期间让开着（B40）
  private(set) var isSuspended = false

  func suspend() {
    guard !isSuspended else { return }
    finishPopIn()
    isSuspended = true
    ignoresMouseEvents = true
    fade(to: min(opacity, 0.3))
  }

  func resume() {
    guard isSuspended else { return }
    isSuspended = false
    ignoresMouseEvents = false
    fade(to: opacity)
  }

  /// 长截图开始 / 结束时淡到 30% / 淡回来（2026-12-09 设置焕新 5b C11；原来一下子变）
  private func fade(to alpha: CGFloat) {
    NSAnimationContext.runAnimationGroup { context in
      context.duration = Style.Beat.crossfade
      animator().alphaValue = alpha
    }
  }

  /// 钉上的回弹：终点（原位）、开始时间、逐帧驱动
  private var popping: (target: NSRect, began: CFTimeInterval)?
  private var popLink: CADisplayLink?
  /// 规则写的是 spring(0.35, 0.3)，§4 规定 bounce ≤ 0.25，按 pop 的上限取 0.25
  private static let popSpring = Spring(duration: 0.35, bounce: 0.25)

  /// 钉上：窗口从 1.04 倍（以中心为准）弹簧回到原位，同时 0.12 s 淡入。窗口帧动画只支持贝塞尔、实测冲不过头
  /// 也不认时长（同 OverlayPanel.squeezeIn），所以跟着显示器刷新逐帧按 SwiftUI Spring 算帧；不给内容图层放大
  /// （会被窗口边裁掉圆角）。减弱动态效果时只淡入；超过半屏的钉图也只淡入：几乎整屏的透明窗口逐帧改尺寸，窗口服务器
  /// 每帧都要重新分配几十 MB 的缓冲、按透明度重算阴影（ponytail: 大钉图没有回弹，要的话改成窗口定在 1.04 倍、只缩内容图层）
  func popIn() {
    let target = frame
    alphaValue = 0
    orderFrontRegardless()
    let reduced = Style.reduceMotion
    NSAnimationContext.runAnimationGroup { context in
      // 减弱动态效果时 pop 退成 0.2 s easeInOut 淡入（§7）
      context.duration = reduced ? Style.Beat.reduced : Style.fadeIn
      context.timingFunction = CAMediaTimingFunction(name: reduced ? .easeInEaseOut : .easeOut)
      animator().alphaValue = opacity
    }
    let area = (self.screen ?? NSScreen.main)?.frame.size ?? .zero
    guard !reduced, target.width * target.height <= area.width * area.height / 2,
      let link = contentView?.displayLink(target: self, selector: #selector(stepPop))
    else { return }
    popping = (target, CACurrentMediaTime())
    setFrame(Self.scaled(target, by: 1.04), display: true)
    // 逐帧改窗口尺寸同 OverlayPanel.squeezeIn，一样最高 60 Hz（120 Hz 屏上 8.3 ms 一帧跟不上）
    link.preferredFrameRateRange = CAFrameRateRange(minimum: 30, maximum: 60, preferred: 60)
    link.add(to: .main, forMode: .common)
    popLink = link
  }

  @objc private func stepPop(_ link: CADisplayLink) {
    guard let popping else { return finishPopIn() }
    let time = CACurrentMediaTime() - popping.began
    guard time < Self.popSpring.settlingDuration(target: 1.0, epsilon: 0.002) else {
      return finishPopIn()
    }
    let progress = Self.popSpring.value(target: 1.0, time: time)
    setFrame(Self.scaled(popping.target, by: 1.04 - 0.04 * progress), display: true)
  }

  /// 回弹停在原位：放完、用户开始拖动 / 缩放、关闭时都走这里（不然下一帧又把窗口按回去）
  func finishPopIn() {
    popLink?.invalidate()
    popLink = nil
    guard let target = popping?.target else { return }
    popping = nil
    setFrame(target, display: true)
    invalidateShadow()
  }

  /// 以中心为准缩放
  private static func scaled(_ rect: NSRect, by scale: CGFloat) -> NSRect {
    rect.insetBy(dx: rect.width * (1 - scale) / 2, dy: rect.height * (1 - scale) / 2)
  }

  /// 认出钉图里的字、挂上选字层（鼠标第一次停上来时它自己做；单测直接等它）
  func prepareText() async { await (contentView as? PinView)?.startText()?.value }

  /// 选中的字（没选中是 nil；单测读）
  var selectedText: String? { (contentView as? PinView)?.selectedText }

  /// 隐藏全部钉图
  func hide() {
    (contentView as? PinView)?.endHover()
    orderOut(nil)
  }

  /// 正在关（淡出中）：放回来以后，那次淡出收尾不再收窗口
  fileprivate private(set) var isClosing = false

  /// 关掉以后又放回来（PinBoard.restore）：收拾掉关闭动画、长截图让开的样子，淡入
  func reappear() {
    isClosing = false
    contentView?.layer?.removeAnimation(forKey: "close")
    (contentView as? PinView)?.endHover()
    isSuspended = false
    ignoresMouseEvents = false
    orderFrontRegardless()
    fade(to: opacity)
  }

  /// 关闭：内容缩到 0.92（以中心为准）并淡出 0.16 s，完了再收窗口
  func fadeOut() {
    isClosing = true
    finishPopIn()
    (contentView as? PinView)?.willClose()
    if !Style.reduceMotion, let layer = contentView?.layer {
      let size = layer.bounds.size
      let shrink = CABasicAnimation(keyPath: "transform")
      shrink.fromValue = CATransform3DIdentity
      shrink.toValue = CATransform3DConcat(
        CATransform3DConcat(
          CATransform3DMakeTranslation(-size.width / 2, -size.height / 2, 0),
          CATransform3DMakeScale(0.92, 0.92, 1)),
        CATransform3DMakeTranslation(size.width / 2, size.height / 2, 0))
      shrink.duration = Style.Beat.pinClose
      shrink.timingFunction = CAMediaTimingFunction(name: .easeIn)
      shrink.fillMode = .forwards
      shrink.isRemovedOnCompletion = false
      layer.add(shrink, forKey: "close")
    }
    NSAnimationContext.runAnimationGroup { context in
      context.duration = Style.Beat.pinClose
      context.timingFunction = CAMediaTimingFunction(name: .easeIn)
      animator().alphaValue = 0
    } completionHandler: { [weak self] in
      MainActor.assumeIsolated {
        guard let self, self.isClosing else { return }
        self.orderOut(nil)
      }
    }
  }

  /// 截图可能盖到菜单栏：原位置出现，别被挪下来
  override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect {
    frameRect
  }
}

private final class PinView: NSView {
  private(set) var image: CGImage
  /// 带阴影的窗口截图（N1，PinBoard.pin 的 window）：不裁圆角、不描边，圆钮放进窗口里
  private(set) var shaped: Bool
  /// 钉上时的大小（点）：缩放的基准
  private var originalSize: CGSize
  /// 截图圆角（设置 › 截图，钉上时读；点）：截出来的图四角已经裁成透明，钉图的圆角不能比它小（不然透明的角露在描边里），
  /// 跟着缩放。ponytail: 按现在的设置猜，历史里按更大的圆角截的图钉出来角上会露一点透明，要准就把圆角记进历史
  private let shotRadius = CGFloat(
    UserDefaults.standard.double(forKey: Prefs.screenshotCornerRadius))
  /// 不持有：单测里 board 先放掉、钉图窗口还在时，鼠标划过（mouseEntered）不能碰野指针（2026-12-14 测试进程崩过）
  private weak var board: PinBoard?

  /// 悬停后右上角的圆钮（缩放、透明度、关闭）：15 就是按钮栈，macOS 26 是包着它的玻璃容器（两块相邻的玻璃共用取样）
  private let controls: NSView
  private let buttonStack = NSStackView()
  /// 缩放那颗：钉图窄到放不下三颗时藏起来，只留透明度、关闭（placeControls）
  private var zoomButton: NSView?
  /// 三颗圆钮放得下的最窄宽度：3 × 22 + 2 × 6 的按钮栏，两边各让 6
  private static let allButtonsWidth: CGFloat = 3 * 22 + 2 * 6 + 12
  /// 缩放时中央的百分比
  private let zoomHUD = HUDBar(radius: Style.Radius.control, height: 26)
  private let zoomLabel = NSTextField(labelWithString: "")
  private var hovering = false
  /// 每次缩放加一；停手 0.7 s 后只有最后一次负责收起百分比
  private var zoomGeneration = 0
  /// 选字层（系统的实况文本）：认出字以后才挂上，压在圆钮和缩放百分比下面
  private var textLayer: ImageAnalysisOverlayView?
  /// 认字（一张钉图只认一次，关钉图时取消）
  private var analyzing: Task<Void, Never>?

  init(image: CGImage, size: CGSize, board: PinBoard, window: Bool = false) {
    self.image = image
    shaped = window
    originalSize = size
    self.board = board
    let buttons = buttonStack
    if #available(macOS 26, *) {
      let container = NSGlassEffectContainerView()  // spacing 0：不融合
      container.contentView = buttons
      buttons.autoresizingMask = [.width, .height]
      controls = container
    } else {
      controls = buttons
    }
    super.init(frame: CGRect(origin: .zero, size: size))
    wantsLayer = true
    let side = 22 - 2 * HUDBar.materialInset
    let opacity = circle(
      barButton(
        NSImage(
          systemSymbolName: "circle.lefthalf.filled",
          accessibilityDescription: String(localized: "透明度"))!,
        tip: String(localized: "透明度"), action: #selector(showOpacity(_:)),
        size: CGSize(width: side, height: side)))
    let close = circle(
      barButton(
        NSImage(systemSymbolName: "xmark", accessibilityDescription: String(localized: "关闭"))!,
        tip: String(localized: "关闭"),
        action: #selector(close), size: CGSize(width: side, height: side)))
    let zoom = circle(
      barButton(
        NSImage(
          systemSymbolName: "plus.magnifyingglass",
          accessibilityDescription: String(localized: "缩放"))!,
        tip: String(localized: "缩放"), action: #selector(showZoomSlider(_:)),
        size: CGSize(width: side, height: side)))
    zoomButton = zoom
    buttons.spacing = 6
    buttons.setViews([zoom, opacity, close], in: .trailing)
    // 圆钮贴右上角、各让 6，百分比在 showZoom 里居中；之后窗口改尺寸（回弹、缩放、原始大小）都靠掩码跟着走。
    // 别挪进 layout() 里摆（issue #6）：布局阶段改带 autoresizing 约束的子视图 frame 会让约束失效（layout() 的文档不许）；
    // super.layout() 又把它们吸到像素格上，居中落在半点时 1x 屏上吸到整点、再摆回半点，来回到 AppKit 抛异常闪退
    controls.frame.size = buttons.fittingSize
    placeControls()
    controls.autoresizingMask = [.minXMargin, .minYMargin]
    controls.alphaValue = 0
    controls.isHidden = true  // 看不见时也不能点到（点击不看透明度）
    addSubview(controls)
    // 和尺寸胶囊同一种小标签：SF Mono 12 semibold，字离两边一样远（量出来约 13）。内边距写 12 而不是尺寸胶囊的 8：
    // 那个 8 是到数字框的边，数字框里到字还有约 4.5；这里的标签框贴着字（写 8 的话字离边只有 9，比尺寸胶囊紧一截）
    zoomLabel.font = SizeField.font
    zoomLabel.textColor = Style.HUD.text
    zoomHUD.stack.edgeInsets = NSEdgeInsets(top: 0, left: 12, bottom: 0, right: 12)
    zoomHUD.install([zoomLabel])
    zoomHUD.autoresizingMask = [.minXMargin, .maxXMargin, .minYMargin, .maxYMargin]
    zoomHUD.isHidden = true
    addSubview(zoomHUD)
    addTrackingArea(
      NSTrackingArea(
        rect: .zero, options: [.mouseEnteredAndExited, .mouseMoved, .activeAlways, .inVisibleRect],
        owner: self))
  }

  /// 22 pt HUD 圆钮（按钮边长 22 − 2 × HUDBar.materialInset：15 的材质内缩 0.5 → 21，26 的玻璃铺满 → 22）
  private func circle(_ button: NSButton) -> HUDBar {
    button.symbolConfiguration = .init(pointSize: 10, weight: .bold)
    button.contentTintColor = Style.HUD.text
    button.layer?.cornerRadius = 11 - HUDBar.materialInset  // 悬停底和圆钮同心
    let bar = HUDBar(radius: 11, height: 22)
    bar.stack.edgeInsets = NSEdgeInsets()
    bar.install([button])
    bar.widthAnchor.constraint(equalToConstant: 22).isActive = true
    bar.heightAnchor.constraint(equalToConstant: 22).isActive = true
    return bar
  }

  override func mouseEntered(with event: NSEvent) {
    hovering = true
    showResizeCursor(resizeHandle(at: event.locationInWindow, event.modifierFlags))
    board?.pinch.hover(self) { [weak self] factor in self?.touchpadPinch(factor) }
    Task { [weak self] in
      try? await Task.sleep(for: .seconds(0.3))
      guard let self, self.hovering else { return }
      self.startText()
      self.needsDisplay = true  // 藏了边框的描上边（updateLayer）
      // 钉图太小时不放按钮（会盖住图）
      guard self.bounds.width >= 64, self.bounds.height >= 34 else { return }
      self.controls.isHidden = false
      self.fade(self.controls, in: true)
    }
  }

  override func mouseExited(with event: NSEvent) {
    // 窗口在指针底下变大小（点放大、捏合）时 AppKit 偶尔报一下离开，指针其实还在这张钉图上、不动鼠标也不会再报进入——
    // 当真了圆钮就收了，要重新移进来（2026-12-12 用户：点两下放大圆钮就没了）。指针下面最上层还是它就不算离开
    if let window, window.frame.contains(NSEvent.mouseLocation),
      NSWindow.windowNumber(at: NSEvent.mouseLocation, belowWindowWithWindowNumber: 0)
        == window.windowNumber
    {
      return
    }
    pointerLeft()
  }

  private func pointerLeft() {
    hovering = false
    needsDisplay = true
    if pull == nil { showResizeCursor(nil) }
    board?.pinch.leave(self)
    fade(controls, in: false)
    Task { [weak self] in
      try? await Task.sleep(for: .seconds(Style.fadeOut))
      guard let self, !self.hovering else { return }
      self.controls.isHidden = true
    }
  }

  /// 当成鼠标离开了：窗口收走时系统不一定报离开（按快捷键时指针可能正停在上面），不退订的话触控板捏合还在缩放一张看不见的钉图
  func endHover() {
    hovering = false
    needsDisplay = true
    showResizeCursor(nil)
    board?.pinch.leave(self)
    controls.alphaValue = 0
    controls.isHidden = true
  }

  /// 要关了（圆钮留着，跟着整张一起淡）
  func willClose() {
    stopText()
    showResizeCursor(nil)
    board?.pinch.leave(self)
  }

  private func fade(_ view: NSView, in show: Bool) {
    NSAnimationContext.runAnimationGroup { context in
      context.duration = show ? Style.fadeIn : Style.fadeOut
      view.animator().alphaValue = show ? 1 : 0
    }
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  override var wantsUpdateLayer: Bool { true }

  override func updateLayer() {
    layer?.contents = image
    // 自带形状的图（带阴影的窗口截图）不裁圆角、不描边：四周是透明的阴影，套上框反而多一圈线
    let zoom = originalSize.width > 0 ? bounds.width / originalSize.width : 1
    // 藏了边框的：一点不裁（图里自己裁掉的角照旧是透明的）、不描边；指针停在上面时描上边——白底图钉在白底窗口上，不然找不到它的边
    layer?.cornerRadius = shaped || hidesFrame ? 0 : max(Style.Radius.card, shotRadius * zoom)
    // 图里裁的是圆弧角：同样的半径下连续曲率的角在对角线上更贴角，会露出一丝透明
    layer?.cornerCurve = shotRadius > 0 ? .circular : .continuous
    layer?.masksToBounds = !shaped
    layer?.borderWidth = shaped || (hidesFrame && !hovering) ? 0 : Style.HUD.strokeWidth
    // 没有阴影衬着，分隔线那点淡色看不见（深色外观下是白的，描在白底图上等于没有）：用中灰，白底黑底都看得出
    layer?.borderColor = (hidesFrame ? NSColor.systemGray : .separatorColor).cgColor
  }

  override var acceptsFirstResponder: Bool { true }
  override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

  private var panel: PinPanel? { window as? PinPanel }
  private var hidesFrame: Bool { panel?.hidesFrame == true }
  var scale: CGFloat { CGFloat(image.width) / originalSize.width }

  /// 换一张图（标注，2026-12-30）：左上角和放大了几倍不变；图里的字重新认
  func replace(_ next: CGImage, window shaped: Bool) {
    guard let window else { return }
    let (scale, frame) = (scale, exactFrame(of: window))
    let zoom = frame.width / originalSize.width
    image = next
    self.shaped = shaped
    originalSize = CGSize(width: CGFloat(next.width) / scale, height: CGFloat(next.height) / scale)
    stopText()
    textLayer?.removeFromSuperview()
    textLayer = nil
    window.makeFirstResponder(self)
    let size = CGSize(width: originalSize.width * zoom, height: originalSize.height * zoom)
    resize(
      window,
      to: CGRect(origin: CGPoint(x: frame.minX, y: frame.maxY - size.height), size: size),
      animated: false)
    zoomFrame = nil
    needsDisplay = true
    if hovering { startText() }
  }

  override func mouseDown(with event: NSEvent) {
    second = event.clickCount == 2 ? event.locationInWindow : nil
    // 按下的那一点（全局）：不读 NSEvent.mouseLocation——那是此刻的指针，有选字层时按下送到得晚，指针已经走了一截，
    // 拖出来的边就一直差这一截（屏上探针 2026-12-25）
    let pressed = window?.convertPoint(toScreen: event.locationInWindow)
    panel?.finishPopIn()
    window?.makeKey()  // 点过之后 Esc、⌘C 才归它
    (press, grip, pull) = (nil, nil, nil)
    if let window, let pressed,
      let handle = resizeHandle(at: window.convertPoint(fromScreen: pressed), event.modifierFlags)
    {
      let held = handle.point(in: body(in: exactFrame(of: window)))
      pull = (handle, CGSize(width: held.x - pressed.x, height: held.y - pressed.y))
      return
    }
    press = window.map { (event, $0.frame) }
    grip = event.locationInWindow
  }

  /// 正拖着哪条边 / 哪个角，和按下时它离指针多远（按在边里面几点，拖起来不跳）
  private var pull: (handle: RegionSelector.Handle, offset: CGSize)?

  /// 图自己那一块（rect 是整扇窗口）：带阴影的窗口截图要去掉四周的阴影
  private func body(in rect: CGRect) -> CGRect {
    guard shaped else { return rect }
    let (margins, zoom) = (WindowShot.margins, rect.width / originalSize.width)
    return CGRect(
      x: rect.minX + margins.left * zoom, y: rect.minY + margins.bottom * zoom,
      width: rect.width - (margins.left + margins.right) * zoom,
      height: rect.height - (margins.top + margins.bottom) * zoom)
  }

  /// 这一点（窗口坐标）按下是改大小吗：圆钮上不是；按住 ⌥ 在哪拖都是挪
  private func resizeHandle(at point: CGPoint, _ modifiers: NSEvent.ModifierFlags)
    -> RegionSelector.Handle?
  {
    guard !modifiers.contains(.option), controls.isHidden || !controls.frame.contains(point) else {
      return nil
    }
    return PinPanel.resizeHandle(at: point, in: body(in: bounds))
  }

  override func mouseMoved(with event: NSEvent) {
    guard panel?.isClosing != true else { return }  // 淡出的那一会儿不再换：窗口收走时不一定报离开，光标没人还
    showResizeCursor(resizeHandle(at: event.locationInWindow, event.modifierFlags))
  }

  /// 边上、角上换成改大小的光标；离开时只还自己换过的（字上的归选字层）。钉图多半没点过、别的 App 在前台，这时系统不理
  /// 后台 App 换光标：指针在边上的这一会儿让它算数（2026-12-25 用户同意用私有接口）
  private func showResizeCursor(_ handle: RegionSelector.Handle?) {
    if let handle {
      // 每次都设：挨着的两张钉图，后一张先报进入、前一张才报离开（那时关掉了）
      WindowServer.setsCursorInBackground(true)
      NSCursor.frameResize(position: SelectionView.position(of: handle), directions: .all).set()
    } else if resizeCursorShown {
      NSCursor.arrow.set()
      WindowServer.setsCursorInBackground(false)
    }
    resizeCursorShown = handle != nil
  }
  private var resizeCursorShown = false

  /// 按下还没动的那一下和当时的帧：动了才交给系统拖——按下就交的话，按着不动拨滚轮缩放过的钉图一松手就跳回按下时的位置
  /// （窗口服务器按按下那一刻的偏移摆，2026-12-24 屏上探针）
  private var press: (event: NSEvent, frame: CGRect)?
  /// 按着时指针离钉图左下角多远（PinPanel.dragged）
  private var grip: CGPoint?

  /// 双击关掉：等松手、没拖开 3 点才算，这里记着第二下按在哪——触控板的拖移样式选了「轻点两下、第二下按住拖」时，拖的那一下
  /// 按下就是连击的第二下，按下就当双击的话钉图一挪、一拖边就关了（2026-12-25，对标排查 screenshot-A2）。
  /// 看按下时是第几下：按得久一点再松手，系统给松手那一下的连击数是 0
  private var second: CGPoint?

  override func mouseDragged(with event: NSEvent) {
    if let start = second {
      let point = event.locationInWindow
      guard hypot(point.x - start.x, point.y - start.y) >= 3 else { return }
      second = nil
    }
    if let pull, let window {
      let mouse = NSEvent.mouseLocation
      let (factor, anchor) = PinPanel.resize(
        pull.handle, of: body(in: exactFrame(of: window)),
        to: CGPoint(x: mouse.x + pull.offset.width, y: mouse.y + pull.offset.height))
      return zoom(by: factor, at: anchor)
    }
    guard let window, let press else { return }
    self.press = nil
    // 没缩放过就从按下的那一点拖（先动的那几点也跟上）；缩放过的从现在这一点
    window.performDrag(with: window.frame == press.frame ? press.event : event)
  }

  override func mouseUp(with event: NSEvent) {
    let clicked = second != nil
    (press, grip, pull, second) = (nil, nil, nil, nil)
    if !hovering { showResizeCursor(nil) }  // 拖着时已经离开了：那时没还（mouseExited），这里补上
    if clicked { close() }
  }

  /// 这一下手势开始时按没按 ⌘：同一下的变化和惯性都照它（妙控鼠标按着 ⌘ 滑完马上松开，惯性不会接着缩放）
  private var gestureCommand = false

  override func scrollWheel(with event: NSEvent) {
    let momentum = !event.momentumPhase.isEmpty
    let phased = !event.phase.isEmpty || momentum
    let device = phased ? Self.device(of: event) : .wheelMouse
    let fingers = device != .wheelMouse
    var command = event.modifierFlags.contains(.command)
    if phased {
      if !event.phase.isDisjoint(with: [.mayBegin, .began]) {
        gestureCommand = command
      } else {
        command = gestureCommand
      }
    }
    switch PinPanel.scrollUse(
      event.scrollingDeltaY, precise: event.hasPreciseScrollingDeltas, phased: fingers,
      momentum: fingers && momentum, command: command, magicMouse: device == .magicMouse)
    {
    case .zoom(let delta): zoom(by: exp(delta * 0.01))
    case .opacity(let delta): changeOpacity(by: delta)
    case .none: break
    }
  }

  /// 发送设备的编号 → 哪种设备（同一台只查一次 IOKit；认不出的记 nil；重连换编号，多一条）
  private static var devices: [Int64: ScrollTap.Device?] = [:]

  /// 带手势阶段的滚动是谁发的（同 ScrollTap：没公开的字段 87 + IOKit）。没有设备（0）的是鼠标工具拿滚轮换出来的：它们「模拟
  /// 触控板」时给滚轮加上开始 / 变化 / 结束和惯性（有的默认就开着），真的触控板、妙控鼠标都带着设备编号——算滚轮，照样缩放
  /// （2026-12-24 用户反馈；0.10.4 起当成触控板，滚轮怎么拨都不动）。
  /// ponytail: 远程控制软件、别的 App 转发过来的触控板滑动也没有设备编号，会缩放；建一块虚拟触控板来发滚动的工具认成触控板、
  /// 不缩放（要它另开设置），有人报再看事件上的记号
  private static func device(of event: NSEvent) -> ScrollTap.Device? {
    guard let field = ScrollTap.senderField, let cgEvent = event.cgEvent else { return nil }
    let sender = cgEvent.getIntegerValueField(field)
    guard sender != 0 else { return .wheelMouse }
    if let known = devices[sender] { return known }
    let found = ScrollTap.device(sender: sender)
    devices.updateValue(found, forKey: sender)
    return found
  }

  /// 最近一次收到系统的捏合：Kitty 在前台时系统的捏合也到得了，那 0.3 s 里触控板认出来的不再缩一次（PinPinch）
  private var systemPinchAt = Date.distantPast

  override func magnify(with event: NSEvent) {
    systemPinchAt = .now
    zoom(by: 1 + event.magnification)
  }

  /// 触控板认出来的捏合（PinPinch，主线程）：系统的捏合正在到就听系统的
  private func touchpadPinch(_ factor: CGFloat) {
    guard Date.now.timeIntervalSince(systemPinchAt) > 0.3 else { return }
    zoom(by: factor)
  }

  /// 按着 ⌘ 滚动调透明度：同滑块的 10–100%，中央 HUD 显示「透明度 N%」（没有增量的——手指刚搭上、松开、横着滑——不闪）。
  /// ponytail: HUD 在钉图窗口里，跟着整张一起淡，调到一二成时看不太清；要清楚就把它挪进自己的小窗口
  private func changeOpacity(by delta: CGFloat) {
    guard let panel, delta.isFinite, delta != 0 else { return }
    panel.opacity = min(max(panel.opacity + delta, 0.1), 1)
    let percent = Int((panel.opacity * 100).rounded())
    showBadge(String(localized: "透明度 \(percent)%"))
  }

  /// 换钉图的大小：animated 走 settle，否则一下子到。都走 animator——直接 setFrame 盖不掉还在走的弹簧（按 ⌘+ 后马上滚轮）
  private func resize(_ window: NSWindow, to frame: CGRect, animated: Bool) {
    window.animateFrame(
      frame, with: animated && !Style.reduceMotion ? Style.Motion.settle.curve : nil
    ) { [weak window] in window?.invalidateShadow() }
    window.invalidateShadow()
  }

  /// 能缩放到原大的几倍：最小 10%、且宽高都不小于 24 点（原图本来更小就是原大），最大 5 倍
  private var zoomRange: ClosedRange<CGFloat> {
    max(min(1, max(0.1, 24 / originalSize.width)), min(1, 24 / originalSize.height))...5
  }

  /// 缩放，保持宽高比，夹在 zoomRange 里。
  /// 锚点（全局坐标）默认是鼠标（滚轮、捏合）；⌘+ / ⌘- 和菜单传钉图中心。
  /// 捏合、滚动经过 100% 不卡（2026-12-10 用户：0.11.0 手感 G1 加的卡位去掉，回到 0.10.6 的连续缩放——钉图的大小带小数、
  /// 窗口取整后比例不是正好 1，刚钉上往里捏第一下就被卡住，小幅度捏怎么都不动）
  private func zoom(by factor: CGFloat, at anchor: CGPoint? = nil, animated: Bool = false) {
    guard let window, factor.isFinite, factor > 0 else { return }
    panel?.finishPopIn()
    let frame = exactFrame(of: window)
    let range = zoomRange
    let scale = min(
      max(frame.width / originalSize.width * factor, range.lowerBound), range.upperBound)
    let ratio = originalSize.width * scale / frame.width
    let anchor = anchor ?? NSEvent.mouseLocation
    let target = CGRect(
      x: anchor.x - (anchor.x - frame.minX) * ratio,
      y: anchor.y - (anchor.y - frame.minY) * ratio,
      width: originalSize.width * scale, height: originalSize.height * scale)
    resize(window, to: target, animated: animated)
    // 走动画的这时窗口还在半路，下一次从窗口的帧算
    zoomFrame = animated ? nil : (target, window.frame)
    if grip != nil {
      let mouse = NSEvent.mouseLocation
      grip = CGPoint(x: mouse.x - target.minX, y: mouse.y - target.minY)
    }
    textLayer?.setContentsRectNeedsUpdate()
    needsDisplay = true  // 圆角跟着缩放（updateLayer）
    showZoom(scale)
  }

  /// 上一次缩放算出来的帧（没取整的）和窗口落下的帧：窗口的帧只落在整点上、原点往下取整，连续缩放时从落下的帧接着算的话
  /// 每一步都往左下漂一点——触控板捏合一帧一小步，捏几下钉图就慢慢往下偏（2026-12-12 用户）。窗口还是落下的那个就从没取整的
  /// 接着算；拖动过、回弹、按键动画、别处改过帧（对不上）就从窗口的帧重新算
  private var zoomFrame: (exact: CGRect, landed: CGRect)?

  private func exactFrame(of window: NSWindow) -> CGRect {
    // 抬起没送到这里（选字层接走了）也算松开了
    if NSEvent.pressedMouseButtons & 1 == 0 { grip = nil }
    let frame = zoomFrame.flatMap { $0.landed == window.frame ? $0.exact : nil } ?? window.frame
    return PinPanel.dragged(frame, grip: grip, mouse: NSEvent.mouseLocation)
  }

  /// 圆钮贴右上角、各让 6；带阴影的窗口截图再往里让出阴影的留边（按 zoom 缩放），落在窗口本体上（N1）。
  /// zoom：这次缩放要到的倍数（不给 = 按现在的大小）。按键缩放走 settle（5b C12），调到这里时窗口还是原来的大小，
  /// 按现在的倍数算留边的话，弹簧走完圆钮离右上角差一截：落进阴影里，或缩进图里（2026-12-10）。之后窗口改尺寸靠掩码
  /// 跟着走、离右上角的距离不变。建的时候和每次缩放完调（别挪进 layout()，见 init 里 issue #6 那段）
  private func placeControls(zoom: CGFloat? = nil) {
    let zoom = zoom ?? (originalSize.width > 0 ? bounds.width / originalSize.width : 1)
    // 放不下三颗时只留透明度、关闭（按这次要到的宽度看；藏起来的不占位置：NSStackView 默认把藏起来的摘出排版）
    let roomy = originalSize.width * zoom >= Self.allButtonsWidth
    if let zoomButton, zoomButton.isHidden == roomy {
      zoomButton.isHidden = !roomy
      controls.frame.size = buttonStack.fittingSize
    }
    let inset = shaped ? WindowShot.margins : NSEdgeInsets()
    controls.frame.origin = CGPoint(
      x: bounds.maxX - inset.right * zoom - controls.frame.width - 6,
      y: bounds.maxY - inset.top * zoom - controls.frame.height - 6)
  }

  /// 中央 HUD 显示当前倍数，停手 0.7 s 后淡出
  private func showZoom(_ scale: CGFloat) {
    placeControls(zoom: scale)
    showBadge("\(Int((scale * 100).rounded()))%")
  }

  /// 中央 HUD 显示一行字（缩放的百分比、透明度），停手 0.7 s 后淡出
  private func showBadge(_ text: String) {
    zoomLabel.stringValue = text
    zoomHUD.fit()
    zoomHUD.frame.origin = CGPoint(
      x: (bounds.width - zoomHUD.frame.width) / 2, y: (bounds.height - zoomHUD.frame.height) / 2)
    zoomHUD.isHidden = false
    zoomHUD.alphaValue = 1
    zoomGeneration += 1
    let generation = zoomGeneration
    Task { [weak self] in
      try? await Task.sleep(for: .seconds(0.7))
      guard let self, self.zoomGeneration == generation else { return }
      self.fade(self.zoomHUD, in: false)
    }
  }

  override func keyDown(with event: NSEvent) {
    if Int(event.keyCode) == kVK_Escape {
      // 先清选中的字，再按才关
      if let textLayer, textLayer.hasActiveTextSelection { return textLayer.resetSelection() }
      return close()
    }
    if !nudge(event), !perform(event) { super.keyDown(with: event) }
  }

  /// 方向键微调位置（2026-12-30）：一下 1 点，按住 ⇧ 10 点，按住不放接着走。正拖着时不动；会从屏幕上整个挪出去的那一下不动
  private func nudge(_ event: NSEvent) -> Bool {
    let flags = event.modifierFlags.intersection([.command, .control, .option, .shift])
    guard flags.subtracting(.shift).isEmpty, let window,
      let delta = Self.arrowSteps[Int(event.keyCode)]
    else { return false }
    guard grip == nil || NSEvent.pressedMouseButtons & 1 == 0 else { return true }
    panel?.finishPopIn()
    let step: CGFloat = flags.contains(.shift) ? 10 : 1
    let next = window.frame.offsetBy(dx: delta.width * step, dy: delta.height * step)
    // 已经在屏幕外的（那块屏拔了）照样能挪回来
    let shows = { (frame: CGRect) in
      NSScreen.screens.contains { $0.frame.insetBy(dx: 12, dy: 12).intersects(frame) }
    }
    guard shows(next) || !shows(window.frame) else {
      NSSound.beep()
      return true
    }
    resize(window, to: next, animated: false)
    return true
  }

  private static let arrowSteps: [Int: CGSize] = [
    kVK_LeftArrow: CGSize(width: -1, height: 0), kVK_RightArrow: CGSize(width: 1, height: 0),
    kVK_UpArrow: CGSize(width: 0, height: 1), kVK_DownArrow: CGSize(width: 0, height: -1),
  ]

  /// 钉图是 key 时 ⌘ 组合键先到这里（体检 C9：⌘S 快速保存、⇧⌘S 另存为，同截图出图）
  override func performKeyEquivalent(with event: NSEvent) -> Bool {
    guard window?.isKeyWindow == true, event.isStrayCopy || perform(event) else {
      return super.performKeyEquivalent(with: event)
    }
    return true
  }

  /// 按键和右键菜单、VoiceOver 动作查同一张 commands 表（单测经 keyDown 锁住）：修饰键只比 ⌘⌃⌥⇧、不看大写锁定；
  /// 按住不放不反复执行（O 不反复识别、⌘S 不连存几张）
  private func perform(_ event: NSEvent) -> Bool {
    var flags = event.modifierFlags.intersection([.command, .control, .option, .shift])
    var code = event.typedKeyCode
    // ⌘+：⌘=、⌘⇧=、小键盘 + 都算；⌘-：小键盘 - 也算（同标注遮罩）
    switch code {
    case kVK_ANSI_KeypadPlus: code = kVK_ANSI_Equal
    case kVK_ANSI_KeypadMinus: code = kVK_ANSI_Minus
    case kVK_ANSI_Equal: flags.remove(.shift)
    default: break
    }
    guard
      let command = commands.first(where: {
        $0.available && $0.keyCode == code && $0.modifiers == flags
      })
    else { return false }
    if !event.isARepeat { NSApp.sendAction(command.action, to: self, from: nil) }
    return true
  }

  /// 一条命令：按键、右键菜单和 VoiceOver 自定义动作共用（透明度只在菜单里）
  private struct Command {
    let title: String
    /// 菜单上显示的键；keyCode 是实际认的键（按打出来的字认，NSEvent.typedKeyCode，E2；nil = 没有按键）
    let key: String
    let keyCode: Int?
    let modifiers: NSEvent.ModifierFlags
    let action: Selector
    /// 菜单里的第几组（组之间一条分隔线；透明度插在第 2 组最前面）
    var group = 1
    /// 这会儿用得上：选中的字那两项只在认出字 / 选中了字时有，翻译功能关着时没有翻译。用不上的不进菜单和读屏，按键也不认
    var available = true
  }

  /// 选中了字时的拷贝 / 翻译「…」/ 用 X 搜索 / 查询「…」/ 全选文字 ｜ 拷贝 / 标注… / 识字并拷贝 / 翻译 / 存储到「桌面」/ 另存为… / 共享… /
  /// 上传并拷贝链接 ｜
  /// 放大 / 缩小 / 原始大小 / 隐藏边框和阴影 ｜ 关闭（体检 B41 C9 D17：截图家族同名同键）。选中了字时 ⌘C 拷贝字，拷贝整张图改叫「拷贝图像」、不带键
  private var commands: [Command] {
    let text = selectedText ?? ""
    let selected = !text.isEmpty
    // 翻译、查询的标题带上选中的字的开头（同系统菜单），和下面翻译整张图的那项分得开
    let excerpt = selected ? Self.excerpt(text) : ""
    // 搜索引擎在设置 › 启动器里：启动器关着时没有这一项（mac-native §1 功能开关）
    let engine = selected && Feature.launcher.isOn ? WebSearch.primary() : nil
    return [
      Command(
        title: String(localized: "拷贝"), key: "c", keyCode: kVK_ANSI_C, modifiers: .command,
        action: #selector(copySelectedText), group: 0, available: selected),
      Command(
        title: String(localized: "翻译「\(excerpt)」"), key: "", keyCode: nil, modifiers: [],
        action: #selector(translateSelectedText), group: 0,
        available: selected && Feature.translate.isOn),
      Command(
        title: String(localized: "用 \(engine?.displayName ?? "") 搜索"), key: "", keyCode: nil,
        modifiers: [], action: #selector(searchSelectedText), group: 0, available: engine != nil),
      Command(
        title: String(localized: "查询「\(excerpt)」"), key: "", keyCode: nil, modifiers: [],
        action: #selector(lookUpSelectedText(_:)), group: 0, available: PinBoard.looksUp(text)),
      Command(
        title: String(localized: "全选文字"), key: "a", keyCode: kVK_ANSI_A, modifiers: .command,
        action: #selector(selectAllText), group: 0,
        available: Self.selectsText && textLayer.map { !$0.text.isEmpty } ?? false),
      Command(
        title: selected ? String(localized: "拷贝图像") : String(localized: "拷贝"),
        key: selected ? "" : "c", keyCode: kVK_ANSI_C, modifiers: .command,
        action: #selector(copyImage)),
      Command(
        title: String(localized: "标注…"), key: "a", keyCode: kVK_ANSI_A, modifiers: [],
        action: #selector(annotateImage), available: Feature.screenshot.isOn),
      Command(
        title: String(localized: "识字并拷贝"), key: "o", keyCode: kVK_ANSI_O, modifiers: [],
        action: #selector(recognizeText)),
      Command(
        title: String(localized: "翻译"), key: "", keyCode: nil, modifiers: [],
        action: #selector(translateImage), available: Feature.translate.isOn),
      Command(
        title: ScreenshotOutput.saveTitle, key: "s", keyCode: kVK_ANSI_S, modifiers: .command,
        action: #selector(saveImage)),
      Command(
        title: String(localized: "另存为…"), key: "s", keyCode: kVK_ANSI_S,
        modifiers: [.command, .shift],
        action: #selector(saveImageAs)),
      Command(
        title: ShelfCard.Command.share.title, key: "", keyCode: nil, modifiers: [],
        action: #selector(shareImage)),
      Command(
        title: ShelfCard.Command.upload.title, key: "", keyCode: nil, modifiers: [],
        action: #selector(uploadImage), available: Feature.screenshot.isOn),
      Command(
        title: String(localized: "放大"), key: "+", keyCode: kVK_ANSI_Equal, modifiers: .command,
        action: #selector(zoomIn), group: 2),
      Command(
        title: String(localized: "缩小"), key: "-", keyCode: kVK_ANSI_Minus, modifiers: .command,
        action: #selector(zoomOut), group: 2),
      Command(
        title: String(localized: "原始大小"), key: "0", keyCode: kVK_ANSI_0, modifiers: .command,
        action: #selector(actualSize), group: 2),
      Command(
        title: hidesFrame ? String(localized: "显示边框和阴影") : String(localized: "隐藏边框和阴影"),
        key: "", keyCode: nil, modifiers: [], action: #selector(toggleFrame), group: 2,
        available: !shaped),
      Command(
        title: String(localized: "关闭"), key: "w", keyCode: kVK_ANSI_W, modifiers: .command,
        action: #selector(close), group: 3),
    ]
  }

  override func menu(for event: NSEvent) -> NSMenu? {
    let menu = NSMenu()
    var group: Int?
    for command in commands where command.available {
      if let group, group != command.group { menu.addItem(.separator()) }
      if command.group == 2, group != 2 {
        let opacity = NSMenuItem(title: String(localized: "透明度"), action: nil, keyEquivalent: "")
        opacity.submenu = opacityMenu()
        menu.addItem(opacity)
      }
      group = command.group
      let item = NSMenuItem(
        title: command.title, action: command.action, keyEquivalent: command.key)
      item.keyEquivalentModifierMask = command.modifiers
      item.target = self
      if command.action == #selector(lookUpSelectedText(_:)) {  // 词典小窗挂在这次右键按下的地方
        item.representedObject = NSValue(point: convert(event.locationInWindow, from: nil))
      }
      menu.addItem(item)
    }
    return menu
  }

  // MARK: 无障碍（mac-whisker §7，体检 B45）：钉图平时没有看得见的按钮，整张图是一个元素，操作都在自定义动作里

  override func isAccessibilityElement() -> Bool { true }
  override func accessibilityRole() -> NSAccessibility.Role? { .image }
  override func accessibilityLabel() -> String? {
    String(localized: "shot.pin.name", defaultValue: "钉图", comment: "名词：钉在屏幕上的一张截图（旁白）")
  }

  override func accessibilityValue() -> Any? {
    let size = window?.frame.size ?? bounds.size
    let percent = Int(((panel?.opacity ?? 1) * 100).rounded())
    let (width, height) = (String(Int(size.width.rounded())), String(Int(size.height.rounded())))
    return String(localized: "\(width) × \(height) 点，透明度 \(percent)%")
  }

  override func accessibilityCustomActions() -> [NSAccessibilityCustomAction]? {
    commands.filter(\.available).map { command in
      let action = command.action
      return NSAccessibilityCustomAction(name: command.title) { [weak self] in
        MainActor.assumeIsolated { NSApp.sendAction(action, to: self, from: nil) }
      }
    }
  }

  @objc private func copyImage() { board?.output(.copy, image, scale) }

  @objc private func copySelectedText() {
    guard let text = selectedText, !text.isEmpty else { return }
    board?.textOutput(.copy, text)
  }

  @objc private func translateSelectedText() {
    guard let text = selectedText, !text.isEmpty else { return }
    board?.textOutput(.translate, text)
  }

  @objc private func searchSelectedText() {
    guard let text = selectedText, !text.isEmpty else { return }
    board?.textOutput(.search, text)
  }

  /// 系统词典的小窗，挂在右键按下的地方（读屏的自定义动作没有位置：钉图正中）
  @objc private func lookUpSelectedText(_ sender: Any?) {
    guard let text = selectedText, PinBoard.looksUp(text) else { return }
    window?.makeKey()
    let point =
      ((sender as? NSMenuItem)?.representedObject as? NSValue)?.pointValue
      ?? CGPoint(x: bounds.midX, y: bounds.midY)
    showDefinition(
      for: NSAttributedString(string: text, attributes: [.font: NSFont.systemFont(ofSize: 15)]),
      at: point)
  }

  /// 菜单标题里选中的字的开头：换行并成空格，超过 12 个字截断加「…」
  static func excerpt(_ text: String) -> String {
    let line = text.split(whereSeparator: \.isNewline).joined(separator: " ")
    return line.count > 12 ? line.prefix(12) + "…" : line
  }

  @objc private func selectAllText() {
    guard let textLayer else { return }
    let text = textLayer.text
    textLayer.selectedRanges = [text.startIndex..<text.endIndex]
  }
  @objc private func saveImage() { board?.output(.save, image, scale) }
  @objc private func saveImageAs() { board?.output(.saveAs, image, scale) }

  /// 共享…（产品体检 C5）：钉图没有文件，先按设置的格式（C6）写一份进拖出目录，再弹系统的共享面板（在点的地方）
  @objc private func shareImage() {
    let point = NSEvent.mouseLocation
    let (image, scale) = (image, scale)
    let format = ScreenshotOutput.Format.current()
    let url = ScreenshotOutput.copyFileURL(name: nil, format: format)
    Task {
      guard let data = await ScreenshotOutput.encoded(image, scale: scale, as: format),
        await ShotHistory.write(data, to: url)
      else { return }
      SharePicker.show([url], at: point)
    }
  }
  @objc private func annotateImage() { if let panel { board?.annotate(panel) } }
  @objc private func recognizeText() { board?.output(.recognize, image, scale) }
  @objc private func uploadImage() { board?.upload(image, scale) }
  @objc private func translateImage() { board?.output(.translate, image, scale) }

  /// 只有一行滑块的菜单
  private func menu(_ row: PinSlider) -> NSMenu {
    let menu = NSMenu()
    let item = NSMenuItem()
    item.view = row
    menu.addItem(item)
    return menu
  }

  /// 透明度那一行：右键「透明度 ▸」的子菜单、圆钮弹出的都是它。最低 10%：到 0 钉图就看不见了，却还挡着下面的鼠标、
  /// 悬停圆钮也跟着看不见，只能靠「关闭全部钉图」关掉
  private func opacityMenu() -> NSMenu {
    menu(
      PinSlider(
        title: String(localized: "透明度"), range: 0.1...1,
        value: { [weak self] in self?.panel?.opacity ?? 1 },
        set: { [weak self] in self?.panel?.opacity = $0 }))
  }

  /// 缩放那一行：刻度按倍数排（每倍一样长），两头 − / + 各变一档（同 ⌘- / ⌘+），点百分比回原始大小
  @objc private func zoomMenu() -> NSMenu {
    panel?.finishPopIn()  // 回弹没走完时量到的不是 100%
    return
      menu(
        PinSlider(
          title: String(localized: "缩放"), range: zoomRange, step: AnnotateOverlay.zoomStep,
          value: { [weak self] in self?.zoomScale ?? 1 },
          set: { [weak self] in self?.zoomAroundCorner(to: $0) }))
  }

  /// 圆钮：在它下面弹出那一行滑块（同下拉菜单，左边对齐）；菜单开着时按钮保持按下的样子
  @objc private func showOpacity(_ sender: NSButton) { pop(opacityMenu(), under: sender) }
  @objc private func showZoomSlider(_ sender: NSButton) { pop(zoomMenu(), under: sender) }

  private func pop(_ menu: NSMenu, under button: NSButton) {
    let anchor = convert(button.bounds, from: button)
    menu.popUp(positioning: nil, at: CGPoint(x: anchor.minX, y: anchor.minY - 4), in: self)
    // 菜单开着时鼠标归它，拖滑块拖出了钉图、或者钉图缩小了，不一定补报离开
    if let window, hovering, !window.frame.contains(NSEvent.mouseLocation) { pointerLeft() }
  }

  /// ⌘+ / ⌘-：一下 1.25 倍（同标注遮罩），以钉图中心（按键时鼠标不一定在钉图上）
  @objc private func zoomIn() { zoomAroundCenter(by: AnnotateOverlay.zoomStep) }
  @objc private func zoomOut() { zoomAroundCenter(by: 1 / AnnotateOverlay.zoomStep) }

  /// 按键改大小走 settle（2026-12-09 设置焕新 5b C12）：只在这一下真是按键、又不是按住连发时；菜单、点按、滚轮、捏合照旧
  /// 一下子到。先看是不是按键再问 isARepeat：别的事件问它会抛 NSInternalInconsistencyException（单测里崩过）
  private var keyAnimates: Bool {
    guard let event = NSApp.currentEvent, event.type == .keyDown else { return false }
    return !event.isARepeat
  }

  /// 现在是原大的几倍
  private var zoomScale: CGFloat {
    (window.map(exactFrame(of:))?.width ?? originalSize.width) / originalSize.width
  }

  /// 滑块上的缩放：以钉图右上角为锚点（圆钮不动，弹出的那一行也就一直在它下面），一下子到——点按不走动画（同 5b C12 的
  /// 菜单、点按）：2026-12-12 用户报走 settle 时点减号边框在抖（动画中途每一帧的帧都取整，右上角差一个像素来回跳）
  private func zoomAroundCorner(to scale: CGFloat) {
    guard let frame = window.map(exactFrame(of:)) else { return }
    zoom(by: scale / zoomScale, at: CGPoint(x: frame.maxX, y: frame.maxY))
    // 百分比就在滑块右边，中央不再出一块
    zoomGeneration += 1
    zoomHUD.isHidden = true
  }

  private func zoomAroundCenter(by factor: CGFloat) {
    guard let frame = window.map(exactFrame(of:)) else { return }
    zoom(by: factor, at: CGPoint(x: frame.midX, y: frame.midY), animated: keyAnimates)
  }

  /// 回到钉上时的大小，左上角不动
  @objc private func actualSize() {
    guard let window else { return }
    panel?.finishPopIn()
    let frame = window.frame
    resize(
      window,
      to: CGRect(
        x: frame.minX, y: frame.maxY - originalSize.height, width: originalSize.width,
        height: originalSize.height), animated: keyAnimates)
    textLayer?.setContentsRectNeedsUpdate()
    showZoom(1)
  }

  @objc private func toggleFrame() { board?.setHidesFrame(!hidesFrame) }

  @objc private func close() {
    if let panel { board?.close(panel) }
  }
}

// MARK: 选字（2026-11-17 拍板 C1–C5）

extension PinView: ImageAnalysisOverlayViewDelegate {
  /// 设置 › 截图「钉图上的字可以直接选」开着、这台 Mac 支持实况文本
  private static var selectsText: Bool {
    UserDefaults.standard.bool(forKey: Prefs.pinSelectsText) && LiveText.isSupported
  }

  /// 选中的字（没选中是 nil）
  var selectedText: String? {
    guard let textLayer, textLayer.hasActiveTextSelection else { return nil }
    return textLayer.selectedText
  }

  /// 鼠标停上来 0.3 秒后认字，认出字才挂选字层。成功后即使没字也不再认；出错则下次重试。
  /// 设置关掉后再停上来：摘掉选字层，下次打开再认。
  @discardableResult func startText() -> Task<Void, Never>? {
    guard Self.selectsText else {
      stopText()
      if let textLayer, let responder = window?.firstResponder as? NSView,
        responder.isDescendant(of: textLayer)
      {
        window?.makeFirstResponder(self)  // 选过字时按键归选字层里的视图：摘掉之前还给钉图（Esc、O）
      }
      textLayer?.removeFromSuperview()
      textLayer = nil
      return nil
    }
    // 正在关（悬停那 0.3 s 里双击 / Esc 关掉的）：不再认
    guard let panel, board?.panels.contains(where: { $0 === panel }) == true else { return nil }
    if let analyzing { return analyzing }
    guard textLayer == nil else { return nil }  // 关掉又放回来的：选字层还在
    let image = image
    let task = Task { [weak self] in
      do {
        guard let analysis = try await LiveText.analysis(of: image),
          !Task.isCancelled, analysis.hasResults(for: .text)
        else { return }
        self?.attach(analysis)
      } catch {
        // 出错（系统服务刚起来、偶尔不答）：下次停上来再认；认出来没字的不再认
        if !Task.isCancelled { self?.analyzing = nil }
      }
    }
    analyzing = task
    return task
  }

  /// 关钉图、关掉设置时：没认完的不认了
  func stopText() {
    analyzing?.cancel()
    analyzing = nil
  }

  private func attach(_ analysis: ImageAnalysis) {
    let layer = ImageAnalysisOverlayView()
    layer.frame = bounds
    layer.autoresizingMask = [.width, .height]
    layer.delegate = self
    layer.preferredInteractionTypes = .textSelection
    layer.isSupplementaryInterfaceHidden = true  // 系统角上那颗「实况文本」钮不要
    layer.analysis = analysis
    addSubview(layer, positioned: .below, relativeTo: controls)
    textLayer = layer
  }

  /// 按在字上才归选字层；按住 ⌥ 是挪钉图，按在边上、角上是改大小。空白处的拖动、双击、滚轮选字层本来就不接（实测），照旧落到 mouseDown 这些里
  func overlayView(
    _ overlayView: ImageAnalysisOverlayView, shouldBeginAt point: CGPoint,
    forAnalysisType analysisType: ImageAnalysisOverlayView.InteractionTypes
  ) -> Bool {
    let modifiers = NSApp.currentEvent?.modifierFlags ?? []
    // 设置刚关掉、还没停上来摘掉选字层的这一会儿也不选
    guard Self.selectsText, overlayView.hasText(at: point), !modifiers.contains(.option),
      resizeHandle(at: convert(point, from: overlayView), modifiers) == nil
    else { return false }
    panel?.finishPopIn()
    window?.makeKey()  // 选完 ⌘C、Esc 才归它
    return true
  }

  /// 按键一律归钉图（⌘C、⌘A、Esc 看有没有选中的字，见 keyDown / perform）
  func overlayView(
    _ overlayView: ImageAnalysisOverlayView, shouldHandleKeyDownEvent event: NSEvent
  ) -> Bool { false }

  /// 右键换成钉图自己的菜单
  func overlayView(
    _ overlayView: ImageAnalysisOverlayView, updatedMenuFor menu: NSMenu, for event: NSEvent,
    at point: CGPoint
  ) -> NSMenu { self.menu(for: event) ?? menu }
}

/// 菜单里的一行滑块（透明度、缩放共用）：滑块 + 右边的百分比，拖动时钉图跟着变，按整数百分比设。
/// step 给了（缩放）：刻度按倍数排，两头多 − / + 各变一档，百分比能点、回到 100%
private final class PinSlider: NSView {
  private let range: ClosedRange<CGFloat>
  private let step: CGFloat?
  private let value: () -> CGFloat
  private let set: (CGFloat) -> Void
  private let slider: NSSlider
  private let percent: NSControl

  init(
    title: String, range: ClosedRange<CGFloat>, step: CGFloat? = nil,
    value: @escaping () -> CGFloat, set: @escaping (CGFloat) -> Void
  ) {
    (self.range, self.step, self.value, self.set) = (range, step, value, set)
    // 这个构造出来是横的、连续的（拖动中一直发 action，钉图跟着手变）。缩放的刻度是倍数的对数
    let ends = [range.lowerBound, range.upperBound].map { step == nil ? $0 * 100 : log($0) }
    slider = NSSlider(
      value: ends[1], minValue: ends[0], maxValue: ends[1], target: nil, action: nil)
    percent = step == nil ? NSTextField(labelWithString: "") : NSButton()
    super.init(frame: CGRect(x: 0, y: 0, width: step == nil ? 224 : 286, height: 30))
    slider.target = self
    slider.action = #selector(changed)
    // 跟随系统时系统自己取 AccentColor（品牌粉），选了 8 色之一时 AppKit 控件不跟，填充色单独给（mac-whisker §3「颜色」）
    slider.trackFillColor = NSColor(Style.brand)
    slider.setAccessibilityLabel(title)
    percent.font = .monospacedDigitSystemFont(ofSize: 13, weight: .regular)
    (percent as? NSTextField)?.textColor = .secondaryLabelColor
    percent.alignment = .right
    var views: [NSView] = [slider, percent]
    if let button = percent as? NSButton {
      button.isBordered = false
      button.lineBreakMode = .byClipping  // 不设的话放不下时折成两行
      button.contentTintColor = .secondaryLabelColor
      button.toolTip = String(localized: "原始大小")
      button.setAccessibilityLabel(String(localized: "原始大小"))  // 几成由滑块读
      button.target = self
      button.action = #selector(reset)
      views = [
        end("minus", String(localized: "缩小"), #selector(stepDown)), slider,
        end("plus", String(localized: "放大"), #selector(stepUp)), percent,
      ]
    }
    let row = NSStackView(views: views)
    row.spacing = 8
    row.translatesAutoresizingMaskIntoConstraints = false
    addSubview(row)
    // 左右各 14：和菜单项的文字对齐
    NSLayoutConstraint.activate([
      row.leadingAnchor.constraint(equalTo: leadingAnchor, constant: 14),
      row.trailingAnchor.constraint(equalTo: trailingAnchor, constant: -14),
      row.centerYAnchor.constraint(equalTo: centerYAnchor),
      percent.widthAnchor.constraint(equalToConstant: step == nil ? 36 : 42),
    ])
    refresh()
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  /// 滑块两头的 − / +
  private func end(_ symbol: String, _ title: String, _ action: Selector) -> NSButton {
    let button = NSButton(
      image: NSImage(systemSymbolName: symbol, accessibilityDescription: title)!, target: self,
      action: action)
    button.isBordered = false
    button.symbolConfiguration = .init(pointSize: 12, weight: .medium)
    button.contentTintColor = .secondaryLabelColor
    button.toolTip = title
    button.widthAnchor.constraint(equalToConstant: 18).isActive = true
    button.heightAnchor.constraint(equalToConstant: 22).isActive = true
    return button
  }

  /// 拖着时只改百分比，不把滑块挪到整数百分比上（小倍数那头差一点就看得出跳）
  @objc private func changed() {
    let new = step == nil ? slider.doubleValue / 100 : exp(slider.doubleValue)
    apply((new * 100).rounded() / 100)
    showPercent()
  }

  @objc private func stepUp() { move(to: value() * (step ?? 1)) }
  @objc private func stepDown() { move(to: value() / (step ?? 1)) }
  @objc private func reset() { move(to: 1) }

  private func move(to new: CGFloat) {
    apply(new)
    refresh()
  }

  private func apply(_ new: CGFloat) { set(min(max(new, range.lowerBound), range.upperBound)) }

  private func refresh() {
    slider.doubleValue = step == nil ? (value() * 100).rounded() : log(value())
    showPercent()
  }

  private func showPercent() {
    let text = "\(Int((value() * 100).rounded()))%"
    if let button = percent as? NSButton { button.title = text } else { percent.stringValue = text }
    slider.setAccessibilityValueDescription(text)
  }
}
