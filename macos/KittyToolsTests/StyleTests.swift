// Style 的动态色要能在任意线程解析：SwiftUI 在显示链接线程异步渲染动画时会解析它们，
// 取色闭包绑定主线程的话会在后台触发执行器断言闪退（2026-09-27 真机崩溃）；发丝线宽跟着增强对比度走（Whisker §7）

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

struct StyleTests {
  @Test func dynamicColorsResolveOffMainThread() async {
    let colors = [
      Style.brand, Style.brandInk, Style.onBrand, Style.selectedFill, Style.hairline,
      Style.inputFill,
    ]
    .map(NSColor.init)
    for color in colors {
      #expect(await Self.resolveOffMain(color) != nil)
    }
  }

  /// 发丝线：平时 0.5 pt，增强对比度 1 pt（Hairline、hairlineBorder、输入框、录制框共用这一个判断）
  @Test func hairlineWidthFollowsContrast() {
    #expect(Style.hairlineWidth(.standard) == 0.5)
    #expect(Style.hairlineWidth(.increased) == 1)
  }

  /// 不对称符号的视觉居中（产品体检 V1–V3）：用到的那几个字号上挪多少，取到 0.5 点；对称的（暂停）、别的符号不挪
  @MainActor @Test func opticalOffsets() {
    #expect(Style.opticalOffset("play.fill", size: 9) == CGSize(width: 0.5, height: 0))
    #expect(Style.opticalOffset("play.fill", size: 12) == CGSize(width: 1, height: 0))
    #expect(Style.opticalOffset("play.fill", size: 15) == CGSize(width: 1, height: 0))
    #expect(Style.opticalOffset("play.fill", size: 26) == CGSize(width: 2, height: 0))
    #expect(Style.opticalOffset("forward.fill", size: 21) == CGSize(width: 1.5, height: 0))
    #expect(Style.opticalOffset("backward.fill", size: 21) == CGSize(width: -1.5, height: 0))
    #expect(Style.opticalOffset("speaker.wave.2.fill", size: 13) == CGSize(width: 0.5, height: 0))
    #expect(Style.opticalOffset("speaker.wave.2", size: 13) == .zero)
    #expect(
      Style.opticalOffset("square.and.arrow.down", size: 12) == CGSize(width: 0, height: -0.5))
    #expect(Style.opticalOffset("pause.fill", size: 26) == .zero)
    #expect(Style.opticalOffset("star", size: 13) == .zero)
  }

  /// 主按钮（BrandButtonStyle）常规档和旁边的系统带边框按钮一样高（2026-10-12 视觉对齐：原来 22，
  /// 剪贴板对话框、导入导出表单里比旁边的「取消」高 2 pt）
  @MainActor @Test func brandButtonIsAsTallAsSystemButton() {
    let brand = NSHostingView(rootView: Button("保存") {}.buttonStyle(BrandButtonStyle()))
    let system = NSHostingView(rootView: Button("取消") {})
    #expect(brand.fittingSize.height == system.fittingSize.height)
    // 26 起系统控件加高：常规档 15 上 20、27 上实测 24
    if #available(macOS 26, *) {
      #expect(brand.fittingSize.height == 24)
      // 按基线并排还是一样高 = 两边的字在同一条基线上（字往上让 1 pt 这一排就高到 25，27 上实测）；15 上那 2 pt
      // 是按像素量的，这一条没在 15 上跑过，只锁 26 起
      let row = NSHostingView(
        rootView: HStack(alignment: .firstTextBaseline) {
          Button("保存") {}.buttonStyle(BrandButtonStyle())
          Button("取消") {}
        })
      #expect(row.fittingSize.height == system.fittingSize.height)
    } else {
      #expect(brand.fittingSize.height == 20)
    }
  }

  /// 降低透明度时的 0.9 不透明底只给 15 的毛玻璃；macOS 26 的玻璃自己变实，不再垫（Whisker §7）
  @Test func opaqueUnderlayOnlyBeforeGlass() {
    #expect(!Style.opaqueUnderlay(reduceTransparency: false))
    if #available(macOS 26, *) {
      #expect(!Style.opaqueUnderlay(reduceTransparency: true))
    } else {
      #expect(Style.opaqueUnderlay(reduceTransparency: true))
    }
  }

  /// Panel 皮肤（Whisker §2）：15 是 .popover 毛玻璃 + maskImage 圆角，macOS 26 是 16 pt 圆角的液态玻璃；
  /// 两种都是内容（SwiftUI）和拖边放在同一个父视图里（拖边把滚轮转给它旁边的内容）
  @MainActor @Test func panelMaterialPerSystem() throws {
    let panel = OverlayPanel(
      size: NSSize(width: 300, height: 200), minSize: NSSize(width: 200, height: 100),
      autoHide: .resignKey, isPinned: { false }, content: Color.clear)
    let root = try #require(panel.contentView)
    let background: NSView
    if #available(macOS 26, *) {
      let glass = try #require(root as? NSGlassEffectView)
      #expect(glass.cornerRadius == Style.Radius.panel)
      background = try #require(glass.contentView)
    } else {
      let effect = try #require(root as? NSVisualEffectView)
      #expect(effect.material == .popover && effect.state == .active && effect.maskImage != nil)
      background = effect
    }
    // SwiftUI 内容（铺满）+ 左右两条拖边（毛玻璃自己也有子视图，按类型数）
    let names = background.subviews.map { String(describing: type(of: $0)) }
    #expect(names.filter { $0.hasPrefix("PanelHost") }.count == 1, "\(names)")
    #expect(names.filter { $0 == "ResizeEdge" }.count == 2, "\(names)")
  }

  /// 15 的面板毛玻璃在 1x 屏上的圆角（issue #106）：蒙版原来写死一张 2x 位图，1x 上被当成两倍大拉伸，圆角成了 32 pt，
  /// 四个角和 16 pt 的描边之间漏出背后。屏外摆在一扇自称 1x / 2x 的窗口里（毛玻璃按窗口的 backingScaleFactor 要蒙版），
  /// 背后垫纯红：16 pt 圆角以内、32 pt 圆角以外的那一点要和面板中间一样，不能是红的；圆角以外那一点是红的
  @MainActor @Test(arguments: [1.0, 2.0] as [CGFloat])
  func panelMaterialCornerFollowsScale(scale: CGFloat) throws {
    let size = NSSize(width: 216, height: 116)  // 面板 200 × 100，四周 8 pt
    let window = ScaledWindow(
      contentRect: NSRect(origin: NSPoint(x: -20000, y: -20000), size: size),
      styleMask: [.borderless], backing: .buffered, defer: false)
    window.scale = scale
    window.appearance = NSAppearance(named: .aqua)
    let container = NSView(frame: NSRect(origin: .zero, size: size))
    container.wantsLayer = true
    container.layer?.backgroundColor = NSColor(srgbRed: 1, green: 0, blue: 0, alpha: 1).cgColor
    let effect = OverlayPanel.material()
    effect.blendingMode = .withinWindow  // 屏外画不出背后的桌面
    effect.frame = NSRect(x: 8, y: 8, width: 200, height: 100)
    container.addSubview(effect)
    window.contentView = container
    window.orderFront(nil)
    defer { window.orderOut(nil) }
    for _ in 0..<3 { RunLoop.main.run(until: Date.now.addingTimeInterval(0.05)) }
    let rep = try #require(
      NSBitmapImageRep(
        bitmapDataPlanes: nil, pixelsWide: Int(size.width * scale),
        pixelsHigh: Int(size.height * scale), bitsPerSample: 8, samplesPerPixel: 4,
        hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0,
        bitsPerPixel: 0))
    rep.size = size
    container.cacheDisplay(in: container.bounds, to: rep)
    /// 面板左上角往右 x、往下 y 点处那个像素的红、绿
    func pixel(_ x: CGFloat, _ y: CGFloat) throws -> (red: CGFloat, green: CGFloat) {
      let color = try #require(
        rep.colorAt(x: Int((8 + x) * scale), y: Int((8 + y) * scale))?.usingColorSpace(.sRGB))
      return (color.redComponent, color.greenComponent)
    }
    let middle = try pixel(100, 50)
    #expect(middle.red - middle.green < 0.05, "面板中间该是灰的毛玻璃：\(middle)")
    // 往下 4.5 pt 那一行：16 pt 连续圆角的边在 x ≈ 4.4，32 pt 的在 x ≈ 15.2
    let corner = try pixel(10, 4)
    #expect(
      abs(corner.red - middle.red) < 0.05 && abs(corner.green - middle.green) < 0.05,
      "\(scale)x 上圆角里漏出背后：角上 \(corner)、中间 \(middle)")
    let outside = try pixel(1, 1)
    #expect(outside.red > 0.9 && outside.green < 0.1, "圆角外面该是背后的红：\(outside)")
  }

  /// 面板描边和卡片高光不能是整块位图（常驻内存，2026-10-07）：直接拿渐变描形状，SwiftUI 会把它栅格化成形状外接矩形
  /// 那么大的 PaintShapeLayer，P3 屏上每像素 8 字节——720 × 520 的面板一张 11.4 MB、收起后也不还，三块面板加翻译卡片
  /// 常驻约 55 MB。现在是纯色描边 + 渐变蒙版，两样都是不带位图的图层（mac-whisker §8）。
  /// 认的是 SwiftUI 现在怎么把这两个视图变成图层（macOS 15.7）：系统升级后这条挂了，先用内存探针的屏上模式
  /// （KITTY_MEMORY_PROBE_ONSCREEN）看面板显示后 CoreAnimation 涨了多少，再改这里
  @MainActor @Test func rimAndCardHighlightAreNotRasterized() throws {
    let panel = OverlayPanel(
      size: NSSize(width: 320, height: 240), autoHide: .resignKey, isPinned: { true },
      content: Color.clear.frame(width: 200, height: 120).cardSurface()
        .environment(\.colorScheme, .dark))
    panel.setFrameOrigin(NSPoint(x: -20000, y: -20000))
    panel.orderFront(nil)
    defer { panel.orderOut(nil) }
    RunLoop.main.run(until: .now.addingTimeInterval(0.2))
    var names: [String] = []
    var gradients = 0
    func collect(_ layer: CALayer) {
      names.append(String(describing: type(of: layer)))
      if layer is CAGradientLayer { gradients += 1 }
      layer.sublayers?.forEach(collect)
      if let mask = layer.mask { collect(mask) }
    }
    collect(try #require(panel.contentView?.layer))
    #expect(!names.contains { $0.contains("PaintShape") }, "\(names)")
    // 高光还在：卡片一层渐变蒙版，面板描边一层（macOS 26 的玻璃不画面板描边）
    if #available(macOS 26, *) {
      #expect(gradients == 1, "\(names)")
    } else {
      #expect(gradients == 2, "\(names)")
    }
  }

  /// 曲线都有名字（2026-12-09 设置焕新 B2）：Style.swift 以外不直接写时长、弹簧参数，要么 Style.Motion 的七条，要么
  /// Style.Curve 里起了名字的。原来同一个「淡出」有 0.07、0.10、0.15 好几种。注释里的不算；参数是算出来的（变量）不算
  /// 换目标接速度用的弹簧公式（设置焕新 B4）：拿 CASpringAnimation 的参数算，和 SwiftUI 同一条弹簧（perceptualDuration
  /// 和 Spring(duration:bounce:) 是同一套参数）的位置、速度对得上，带初速度的也对。只比 bounce ≥ 0（App 里的曲线都是）：
  /// 过阻尼的 SwiftUI Spring(mass:stiffness:damping:) 另有换算，不是同一条方程的解，那一支见下面的自洽检查
  @Test func springMathMatchesSwiftUI() {
    for (duration, bounce) in [(0.42, 0.22), (0.26, 0.0), (0.32, 0.25), (0.15, 0.14)] {
      let ca = CASpringAnimation(perceptualDuration: duration, bounce: bounce)
      let swiftUI = Spring(mass: ca.mass, stiffness: ca.stiffness, damping: ca.damping)
      for v0 in [0.0, 3.0, -2.0] {
        for t in stride(from: 0.0, through: 0.8, by: 0.05) {
          let ours = Style.spring(
            at: t, mass: ca.mass, stiffness: ca.stiffness, damping: ca.damping, initialVelocity: v0)
          let progress = swiftUI.value(target: 1.0, initialVelocity: v0, time: t)
          let velocity = swiftUI.velocity(target: 1.0, initialVelocity: v0, time: t)
          #expect(abs(ours.progress - progress) < 1e-6, "进度 \(duration)/\(bounce) v0 \(v0) t \(t)")
          #expect(abs(ours.velocity - velocity) < 1e-5, "速度 \(duration)/\(bounce) v0 \(v0) t \(t)")
        }
      }
    }
  }

  /// 过阻尼那一支：起点是 0、初速度原样，速度是位置的导数（中心差分），走久了停在 1
  @Test func overdampedSpringIsConsistent() {
    let (mass, stiffness, damping) = (1.0, 685.389, 74.8)
    for v0 in [0.0, -2.0, 4.0] {
      let start = Style.spring(
        at: 0, mass: mass, stiffness: stiffness, damping: damping, initialVelocity: v0)
      #expect(abs(start.progress) < 1e-12 && abs(start.velocity - v0) < 1e-9)
      for t in stride(from: 0.02, through: 0.6, by: 0.04) {
        let h = 1e-5
        let before = Style.spring(
          at: t - h, mass: mass, stiffness: stiffness, damping: damping, initialVelocity: v0)
        let after = Style.spring(
          at: t + h, mass: mass, stiffness: stiffness, damping: damping, initialVelocity: v0)
        let now = Style.spring(
          at: t, mass: mass, stiffness: stiffness, damping: damping, initialVelocity: v0)
        #expect(abs((after.progress - before.progress) / (2 * h) - now.velocity) < 1e-4)
      }
      let end = Style.spring(
        at: 5, mass: mass, stiffness: stiffness, damping: damping, initialVelocity: v0)
      #expect(abs(end.progress - 1) < 1e-6)
    }
  }

  /// 接速度时认的几种值：数、点、尺寸、矩形；变换、路径不认（拿不到速度，照旧从静止起步）
  @Test func springComponents() {
    #expect(Style.components(NSNumber(value: 2.5)) == [2.5])
    #expect(Style.components(NSValue(point: NSPoint(x: 1, y: 2))) == [1, 2])
    #expect(Style.components(NSValue(size: NSSize(width: 3, height: 4))) == [3, 4])
    #expect(
      Style.components(NSValue(rect: NSRect(x: 1, y: 2, width: 3, height: 4))) == [1, 2, 3, 4])
    #expect(Style.components(NSValue(caTransform3D: CATransform3DIdentity)) == nil)
    #expect(Style.components(nil) == nil)
  }

  @Test func curvesHaveNames() throws {
    let root = URL(filePath: #filePath).deletingLastPathComponent().deletingLastPathComponent()
      .appending(path: "KittyTools")
    let pattern = try Regex(
      #"\.(easeInOut|easeOut|easeIn|linear)\(duration: *[0-9]|\.spring\((duration: *[0-9]|response)|\.smooth\(duration: *[0-9]|\.(snappy|bouncy)\b|\.interactiveSpring|Animation\.default|\.animation\(\.default|\.duration = [^/]*[0-9]\.[0-9]|perceptualDuration: *[0-9]"#
    )
    let files = try #require(
      FileManager.default.enumerator(at: root, includingPropertiesForKeys: nil)
    )
    .compactMap { $0 as? URL }
    .filter { $0.pathExtension == "swift" && $0.lastPathComponent != "Style.swift" }
    #expect(files.count > 100)
    var found: [String] = []
    for file in files {
      let lines = try String(contentsOf: file, encoding: .utf8).split(
        separator: "\n", omittingEmptySubsequences: false)
      for (index, line) in lines.enumerated() {
        let code =
          line.split(separator: "//", maxSplits: 1, omittingEmptySubsequences: false).first ?? ""
        if code.contains(pattern) { found.append("\(file.lastPathComponent):\(index + 1)") }
      }
    }
    // Core Animation 那边（2026-12-09 设置焕新 B4）：`.duration = 0.3` 这类小数、手写的 CASpringAnimation 参数也算；
    // 零时长（`context.duration = 0`）不算
    #expect(found.isEmpty, "这些地方手写了曲线，换成 Style.Motion / Style.Curve / Style.Beat：\(found)")
  }

  /// 在并发线程池里解析（会调到动态色的取色闭包）
  @concurrent nonisolated private static func resolveOffMain(_ color: NSColor) async -> NSColor? {
    #expect(pthread_main_np() == 0)  // 确实不在主线程
    return color.usingColorSpace(.sRGB)
  }

  /// 界面里的字只有六档，都从 Style.FontSize 取，源码里不写数字（界面做减法 A6）。符号按各自的格子定，不算；
  /// 整个文件都不归它管的（刘海岛、截图工具栏和 HUD、启动台、缩略图……）列在 exempt，单独几处写在 allowed
  @Test func fontSizesComeFromTheScale() throws {
    let root = URL(filePath: #filePath).deletingLastPathComponent()
      .deletingLastPathComponent().appending(path: "KittyTools")
    let exempt = [
      "Shell/Island", "Screenshot/", "Launchpad/", "FinderMenu/", "Settings/ThumbnailRow",
      "Settings/MenuBarTidyThumbnails", "Settings/FinderMenuPreview",
      "Translate/ScreenshotOverlay", "Transcribe/LiveCaptions",
      "DockPreview/DockPreviewLayout",  // 量的是程序坞自己的名字提示
    ]
    let allowed = [
      "Notes/NoteStyles.swift": 1,  // Theme 的初值，用时都换成用户选的字号
      "Shell/Style.swift": 1,  // 键帽
      "MenuBarTidy/MenuBarPanel.swift": 1,  // 图标上的数字角标
      "Notes/NoteDeckLayout.swift": 1,  // 屏幕边缘的标签：跟着大小档走，最小 10
      "Notes/NoteDeckView.swift": 1,
      "Reminders/ReminderScreen.swift": 1,  // 全屏提醒：跟屏高走，最小 13
    ]
    let number = try Regex(
      #"(\.system\(\s*size:|ofSize:|fontSize:(?: CGFloat =)?)[^,)\n]*?\b[0-9]+(\.[0-9]+)?\b"#)
    let offScale = /\.font\(\.(system\(\.)?(caption2?|footnote|callout|title2?|largeTitle)\b/
    let view = try Regex(#"\b(Image|\w*Text\w*|Label|Button|Group|HStack|VStack|ZStack)\s*[({]"#)
    let files = try #require(
      FileManager.default.enumerator(at: root, includingPropertiesForKeys: nil))
    var checked = 0
    for case let file as URL in files where file.pathExtension == "swift" {
      let name = String(file.path.dropFirst(root.path.count + 1))
      let isHistory = name.hasPrefix("Screenshot/ShotHistory")
      if !isHistory, exempt.contains(where: name.hasPrefix) { continue }
      checked += 1
      // 参数名和数字被折成两行的先接上
      let lines = try String(contentsOf: file, encoding: .utf8)
        .replacing(/[sS]ize:\s*\n\s*/, with: { "\($0.output.prefix(5)) " })
        .components(separatedBy: "\n")
      var found: [String] = []
      for (index, line) in lines.enumerated() {
        guard !line.trimmingCharacters(in: .whitespaces).hasPrefix("//") else { continue }
        // 系统文本样式里 10、12、17、22、26 号的不在六档里（headline / body 13、subheadline 11、title3 15 可以）
        if line.contains(offScale) {
          found.append("\(name):\(index + 1) \(line.trimmingCharacters(in: .whitespaces))")
        }
        for match in line.matches(of: number) {
          // 从这里往回找最近的一个视图：是 Image 就是符号
          let above = lines[max(0, index - 6)..<index].joined(separator: "\n")
          let before = above + "\n" + line[..<match.range.lowerBound]
          if before.matches(of: view).last.map({ before[$0.range].hasPrefix("Image") }) == true {
            continue
          }
          if line[match.range].contains(/\* *0\.|side|cell/) { continue }  // 跟着格子大小算的
          found.append("\(name):\(index + 1) \(line.trimmingCharacters(in: .whitespaces))")
        }
      }
      #expect(found.count <= allowed[name] ?? 0, "字号写了数字：\(found)")
    }
    #expect(checked > 150)
  }

  /// 一个分组一种颜色（界面做减法 A1）：同组的页同色，六组互不相同、也不是通用的灰
  @MainActor @Test func oneColorPerGroup() {
    let colors = [
      Style.Family.text, Style.Family.capture, Style.Family.notes, Style.Family.desktop,
      Style.Family.input, Style.Family.display, Style.Family.general,
    ]
    #expect(Set(colors).count == 7)
    var pages: [String: Set<Color>] = [:]
    for page in SettingsPage.allCases {
      let group = page.section.map { "\($0)" } ?? page.feature?.pluginGroup.map { "\($0)" }
      if let group { pages[group, default: []].insert(page.color) }
    }
    #expect(pages.count == 6)
    #expect(pages.values.allSatisfy { $0.count == 1 })
    #expect(Set(pages.values).count == 6)
  }
}

/// 刘海岛详情里的摘录：第一行前 24 个字，后面还有就补「…」
/// 屏外假装在 1x / 2x 屏上：AppKit 给图层定倍率时问的是窗口的 backingScaleFactor（截图自检的 panelFallback 也用）
final class ScaledWindow: NSWindow {
  var scale: CGFloat = 2
  override var backingScaleFactor: CGFloat { scale }
}

struct IslandExcerptTests {
  @Test func excerpt() {
    #expect(Island.excerpt("  发布吧  ") == "发布吧")
    #expect(Island.excerpt("第一行\n第二行") == "第一行…")
    #expect(Island.excerpt("第一行\r\n第二行") == "第一行…")
    let long = String(repeating: "字", count: 30)
    #expect(Island.excerpt(long) == String(repeating: "字", count: 24) + "…")
    #expect(Island.excerpt(String(repeating: "字", count: 24)) == String(repeating: "字", count: 24))
  }

  /// 岛的前导符号（视觉对齐第 3 批）：自带实心底的才按两色画，别的由岛垫语气色圆——空心圆、裸符号不能算进前一种
  @MainActor @Test func plateSymbols() {
    for symbol in [
      "checkmark.circle.fill", "trash.circle.fill", "exclamationmark.triangle.fill",
      "xmark.octagon.fill",
    ] {
      #expect(Island.hasPlate(symbol), "\(symbol)")
    }
    for symbol in ["trash", "xmark.circle", "eject.fill", "keyboard", "clock.fill", "circle"] {
      #expect(!Island.hasPlate(symbol), "\(symbol)")
    }
  }

  /// 传给岛的符号在这台机器的系统上都有（最低支持 macOS 15；名字写错的话岛上那一格是空的，编译查不出来）：
  /// 各语气的默认符号、调用处换上的圆底变体、没有圆底变体照传的裸符号。新加 island.show(… symbol:) 时把名字补进来
  @MainActor @Test func symbolsExist() {
    let plated = [
      "checkmark.circle.fill", "info.circle.fill", "exclamationmark.triangle.fill",
      "exclamationmark.circle.fill", "ellipsis.circle.fill", "trash.circle.fill",
      "square.and.arrow.up.circle.fill", "xmark.octagon.fill", "stop.circle.fill",
      "eject.circle.fill", "xmark.circle.fill", "speaker.slash.circle.fill", "speaker.circle.fill",
      "speaker.wave.2.circle.fill", "minus.circle.fill", "play.circle.fill", "pause.circle.fill",
      "clock.circle.fill", "waveform.circle.fill", "video.circle.fill", "arrow.down.circle.fill",
      "arrow.triangle.2.circlepath.circle.fill", "arrow.uturn.backward.circle.fill",
      // 第四轮体检 U6：归档的岛
      NotesWindowModel.archivedSymbol,
      ShelfCard.gifIslandSymbol, ShelfCard.compressIslandSymbol,
      // 截图上传（2026-12-19）
      ShotUpload.islandSymbol,
      // 刘海岛的文件暂存：清空了
      "tray.circle.fill",
    ]
    let bare = [
      HotKeyAction.statusScreen.symbol, "square.and.arrow.down", "questionmark.folder",
      "clock.arrow.circlepath", "keyboard", "character.bubble", "character.bubble.fill",
      "pin.slash", ShotUpload.menuSymbol, "cloud.fill", "server.rack",
      "doc.on.doc", "qrcode", "sparkles", "text.badge.star", "pin.fill", "pin",
      "folder.badge.minus", "externaldrive.fill",
    ]
    for symbol in plated + bare {
      #expect(NSImage.symbol(symbol) != nil, "\(symbol)")
    }
    #expect(plated.allSatisfy(Island.hasPlate) && !bare.contains(where: Island.hasPlate))
  }

  /// 进行中的岛改详情（转 GIF、压缩的百分比，第二轮体检 R3）：只改详情；岛上不是这一条（标题不同、不是进行中）就不动
  @MainActor @Test func progressUpdatesDetailInPlace() {
    // 进行中那一条按 show 时给的 resource 认（Content.source）：progress 给同一句才改得到
    let content = { (title: LocalizedStringResource, tone: Island.Tone) in
      Island.Content(title: title, tone: tone, symbol: "circle", leading: .tone)
    }
    let island = Island(showing: content("正在压缩…", .progress))
    island.progress("正在压缩…", detail: "37%")
    #expect(island.content?.detail == "37%" && island.content?.title == "正在压缩…")
    island.progress("正在转成 GIF…", detail: "50%")
    #expect(island.content?.detail == "37%")
    let done = Island(showing: content("已压缩", .success))
    done.progress("已压缩", detail: "99%")
    #expect(done.content?.detail == nil)
    #expect(ShelfCard.progressDetail(37) == "37%")
    #expect(ShelfCard.progressDetail(37, note: "只转前 60 秒") == "只转前 60 秒 · 37%")
    #expect(ShelfCard.progressDetail(140) == "100%" && ShelfCard.progressDetail(-3) == "0%")
  }

  /// 能交互的岛（2026-10-26 拍板）：鼠标在岛上时来的新提示先排着、移开再换上（B5）；进行中的那条例外，结果原地换；
  /// 点了 × / 按钮（dismiss）时排着的直接换上
  @MainActor @Test func hoverQueuesNewNotices() {
    let content = { (title: String, tone: Island.Tone) in
      Island.Content(title: "\(title)", detail: nil, tone: tone, symbol: "circle", leading: .tone)
    }
    let island = Island(showing: content("已删除 3 条", .info), actions: [.init("撤销") {}])
    island.hover(true)
    #expect(island.isHovered && island.isExpanded)
    island.show("已复制")
    #expect(island.content?.title == "已删除 3 条" && island.actions.map(\.title) == ["撤销"])
    island.hover(false)
    #expect(island.content?.title == "已复制" && island.actions.isEmpty && !island.isExpanded)

    let closed = Island(showing: content("已删除 3 条", .info))
    closed.hover(true)
    closed.show("翻译失败", tone: .error)
    closed.dismiss()
    #expect(closed.content?.title == "翻译失败" && closed.isOpen)

    let working = Island(showing: content("翻译中…", .progress), actions: [.init("取消") {}])
    working.hover(true)
    working.show("已替换为译文")
    #expect(working.content?.title == "已替换为译文" && working.actions.isEmpty)
    // 进行中的离开就合上（它还要挂着）；别的离开后照旧展开着，到点再收
    let progress = Island(showing: content("正在压缩…", .progress))
    progress.hover(true)
    progress.hover(false)
    #expect(!progress.isExpanded && progress.content?.title == "正在压缩…")
  }

  /// 排着的进行中提示（评审 2）：调用方做完了按标题收时连排着的一起丢掉；排着时的百分比更新改的是排着的那条。
  /// 离开后照旧展开的卡片换成新的一条就合上（评审 3）
  @MainActor @Test func queuedProgressAndExpandedReset() {
    let content = { (title: String, tone: Island.Tone) in
      Island.Content(title: "\(title)", detail: nil, tone: tone, symbol: "circle", leading: .tone)
    }
    let island = Island(showing: content("已复制", .success))
    island.hover(true)
    island.show("识别中…", tone: .progress)
    island.progress("识别中…", detail: "42%")
    island.dismiss(ifShowing: "识别中…")
    island.hover(false)
    #expect(island.content?.title == "已复制")

    let saving = Island(showing: content("已复制", .success))
    saving.hover(true)
    saving.show("正在压缩…", tone: .progress)
    saving.progress("正在压缩…", detail: "37%", fraction: 0.37)
    saving.hover(false)
    #expect(saving.content?.title == "正在压缩…" && saving.content?.detail == "37%")
    #expect(saving.content?.fraction == 0.37)

    let left = Island(showing: content("翻译失败", .error), expanded: true)
    #expect(left.isExpanded)
    left.show("翻译中…", tone: .progress)
    #expect(!left.isExpanded && left.content?.title == "翻译中…")
  }

  /// 点了按钮时排着的那条让给按钮自己的结果（评审 6）：按钮出了新提示，排着的等它收起再出；没出就直接换上
  @MainActor @Test func performYieldsToActionResult() {
    let content = Island.Content(
      title: "已还原排列", detail: nil, tone: .success, symbol: "circle", leading: .tone)
    var island: Island?
    let undo = Island.Action("撤销") { island?.show("已撤销") }
    island = Island(showing: content, actions: [undo], expanded: true)
    island?.hover(true)
    island?.show("翻译失败", tone: .error)
    island?.perform(undo)
    #expect(island?.content?.title == "已撤销")
    island?.dismiss()
    #expect(island?.content?.title == "翻译失败")

    let quiet = Island(showing: content, actions: [.init("撤销") {}], expanded: true)
    quiet.hover(true)
    quiet.show("翻译失败", tone: .error)
    quiet.perform(quiet.actions[0])
    #expect(quiet.content?.title == "翻译失败")
  }

  /// 点岛本身只执行打开类的按钮（B3）：撤销这类只能点按钮；内容刚换过的那一下不算点击（B6）
  @MainActor @Test func tapRunsOnlyOpeningAction() {
    let content = Island.Content(
      title: "已保存", detail: "a.png", tone: .success, symbol: "circle", leading: .tone)
    var ran: [String] = []
    let undo = Island.Action("撤销") { ran.append("撤销") }
    let reveal = Island.Action("在访达中显示", opens: true) { ran.append("显示") }
    Island(showing: content, actions: [undo], expanded: true).tapped()
    #expect(ran.isEmpty)
    let island = Island(showing: content, actions: [undo, reveal], expanded: true)
    island.tapped()
    #expect(ran == ["显示"] && island.content == nil)

    let fresh = Island(showing: content)
    fresh.show("已保存", detail: "b.png", actions: [reveal])
    fresh.tapped()
    fresh.perform(reveal)
    #expect(ran == ["显示"] && fresh.content?.detail == "b.png")
  }

  /// 常用的几种按钮（C1）：打开系统设置、在访达中显示、存成的文件（在访达中显示 + 打开）都是打开类，点岛本身也执行
  @MainActor @Test func commonActions() {
    let url = URL(filePath: "/tmp/截屏.png")
    #expect(Island.Action.settings(for: .screenRecording).title == "打开系统设置")
    #expect(Island.Action.reveal(url).title == "在访达中显示")
    let file = [Island.Action].file(url)
    #expect(file.map(\.title) == ["在访达中显示", "打开"] && file.allSatisfy(\.opens))
    #expect(Island.Action.settings(for: .accessibility).opens)
  }

  /// 最近的提示（那一张里的列表）：最多 10 条、新的在前；进行中的不记；按钮只留打开类的（撤销过后再点会出事）
  @MainActor @Test func historyKeepsRecentNotices() {
    let island = Island(showing: nil)
    let url = URL(filePath: "/tmp/a.png")
    for index in 1...12 {
      island.show("第 \(index) 条", actions: [.init("撤销") {}, .reveal(url)])
    }
    island.show("翻译中…", tone: .progress)
    #expect(island.history.count == Island.historyLimit)
    #expect(island.history.first?.content.title == "第 12 条")
    #expect(island.history.last?.content.title == "第 3 条")
    #expect(island.history.allSatisfy { $0.actions.map(\.title) == ["在访达中显示"] })
  }

  /// 那一张（点刘海 / 快捷键叫出来）：开着时来的提示先排着、列表里当场就有；收起那一张时换上排着的那条
  @MainActor @Test func boardQueuesNotices() {
    let island = Island(showing: nil)
    island.boardActions = { [.init("截图", symbol: "camera.viewfinder") {}] }
    island.toggleBoard()
    #expect(island.isBoardOpen && island.isOpen && island.content == nil)
    #expect(island.quickActions.map(\.title) == ["截图"])
    island.show("已复制")
    #expect(island.isBoardOpen && island.content == nil)
    #expect(island.history.first?.content.title == "已复制")
    island.toggleBoard()
    #expect(!island.isBoardOpen && island.content?.title == "已复制")
    // 岛上正有提示时叫出那一张：换成那一张（那条已经在列表里）
    island.toggleBoard()
    #expect(island.isBoardOpen && island.content == nil && island.actions.isEmpty)
  }

  /// 认屏：刘海屏从刘海长下巴；没刘海的屏、系统自己有灵动岛的屏（2026-10 的 MacBook Pro PROLED XDR，挖孔）
  /// 都是菜单栏下方的胶囊——那一块归系统，不在上面画、不听点
  @Test func screenKinds() {
    // 开发机 M3 Air 实测：屏宽 1710、左右辅助区各 751、安全区顶 37.5（刘海 208 + 4）
    let left = CGRect(x: 0, y: 1074.5, width: 751, height: 37.5)
    let right = CGRect(x: 959, y: 1074.5, width: 751, height: 37.5)
    #expect(
      Island.geometry(
        width: 1710, left: left, right: right, safeTop: 37.5, menuBar: 37.5, systemIsland: false)
        == .notch(width: 212, height: 37.5))
    #expect(
      Island.geometry(
        width: 1710, left: left, right: right, safeTop: 37.5, menuBar: 37.5, systemIsland: true)
        == .capsule(menuBar: 37.5))
    #expect(
      Island.geometry(
        width: 1920, left: nil, right: nil, safeTop: 0, menuBar: 25, systemIsland: false)
        == .capsule(menuBar: 25))
    // 两块区都在但安全区是 0（全屏 App 这类）、只有一块区：都不算刘海
    #expect(
      Island.geometry(
        width: 1710, left: left, right: right, safeTop: 0, menuBar: 0, systemIsland: false)
        == .capsule(menuBar: 0))
    #expect(
      Island.geometry(
        width: 1710, left: left, right: nil, safeTop: 37.5, menuBar: 37.5, systemIsland: false)
        == .capsule(menuBar: 37.5))
  }

  /// 指针停在刘海上才算：只认刘海本身（鼓起那一圈不算），含屏幕最顶那一行、不往上越过顶边；没有刘海的屏都不算
  @Test func notchHitIsTheNotchOnly() {
    let notch = CGRect(x: 650, y: 1074, width: 200, height: 38)  // 屏幕坐标，屏顶 y = 1112
    #expect(Island.onNotch(CGPoint(x: 750, y: 1100), notches: [notch]))
    #expect(Island.onNotch(CGPoint(x: 750, y: 1112), notches: [notch]))  // 最顶那一行
    #expect(!Island.onNotch(CGPoint(x: 750, y: 1114), notches: [notch]))  // 上面那块屏的底边
    #expect(!Island.onNotch(CGPoint(x: 645, y: 1100), notches: [notch]))  // 鼓起那一圈
    #expect(!Island.onNotch(CGPoint(x: 750, y: 1071), notches: [notch]))
    #expect(!Island.onNotch(CGPoint(x: 750, y: 1100), notches: []))
  }

  /// 岛的家（2026-12-08，设置 › 刘海岛「显示在」）：有刘海的屏 = 第一块有硬件刘海的；主显示器（第一块）有刘海就用它，
  /// 没有就画一个和菜单栏一样高、180 宽的；系统灵动岛、菜单栏藏着、全屏时没有家
  @Test func homeFollowsDisplaySetting() {
    let notch = Island.Geometry.notch(width: 212, height: 37.5)
    let builtIn = Island.ScreenSpec(
      frame: CGRect(x: 2560, y: 0, width: 1710, height: 1112), geometry: notch)
    let external = Island.ScreenSpec(
      frame: CGRect(x: 0, y: 0, width: 2560, height: 1440), geometry: .capsule(menuBar: 24))
    let drawn = Island.Spot(index: 0, geometry: .notch(width: 180, height: 24), drawn: true)
    // 外接屏是主显示器、开着盖子
    #expect(
      Island.home(display: .notched, screens: [external, builtIn], fullScreens: [])
        == Island.Spot(index: 1, geometry: notch, drawn: false))
    #expect(Island.home(display: .main, screens: [external, builtIn], fullScreens: []) == drawn)
    // 带着 MacBook 出门：内建屏就是主显示器，两档一样
    #expect(
      Island.home(display: .main, screens: [builtIn, external], fullScreens: [])
        == Island.Spot(index: 0, geometry: notch, drawn: false))
    // 合盖只用外接屏 / Mac mini
    #expect(Island.home(display: .notched, screens: [external], fullScreens: []) == nil)
    #expect(Island.home(display: .main, screens: [external], fullScreens: []) == drawn)
    // 主显示器全屏（C2）、菜单栏自动隐藏（C3）、是系统灵动岛（C1）：没有家，活动回菜单栏那一项
    #expect(
      Island.home(display: .main, screens: [external, builtIn], fullScreens: [external.frame])
        == nil)
    var hidden = external
    hidden.geometry = .capsule(menuBar: 0)
    #expect(Island.home(display: .main, screens: [hidden], fullScreens: []) == nil)
    let systemIsland = Island.ScreenSpec(
      frame: builtIn.frame, geometry: .capsule(menuBar: 37.5), systemIsland: true)
    #expect(Island.home(display: .main, screens: [systemIsland, external], fullScreens: []) == nil)
    #expect(Island.home(display: .notched, screens: [systemIsland], fullScreens: []) == nil)
    // 全屏只在画出来的刘海上算：真刘海屏全屏时刘海那一条是黑边，耳朵照旧挂着
    #expect(
      Island.home(display: .main, screens: [builtIn], fullScreens: [builtIn.frame])
        == Island.Spot(index: 0, geometry: notch, drawn: false))
    #expect(Island.home(display: .main, screens: [], fullScreens: []) == nil)
    // 点、停认的那一块：顶边正中、刘海那么宽那么高
    #expect(
      Island.zone(drawn.geometry, on: external.frame)
        == CGRect(x: 1190, y: 1416, width: 180, height: 24))
    #expect(Island.zone(.capsule(menuBar: 24), on: external.frame) == nil)
  }

  /// issue #84 报告人的两块屏：外接屏是主显示器、在上面，内建刘海屏在正下方。家是内建屏，窗口贴着它的顶边正中——
  /// 报告人量的正常位置是窗口服务器坐标 X 684、Y 1080、600 × 544（左上原点 = 屏幕坐标 y −544）
  @Test func islandSitsOnTheNotchBelowAnExternalMain() {
    let notch = Island.Geometry.notch(width: 186, height: 32)
    let external = Island.ScreenSpec(
      frame: CGRect(x: 0, y: 0, width: 1920, height: 1080), geometry: .capsule(menuBar: 25))
    let builtIn = Island.ScreenSpec(
      frame: CGRect(x: 228, y: -982, width: 1512, height: 982), geometry: notch)
    #expect(
      Island.home(display: .notched, screens: [external, builtIn], fullScreens: [])
        == Island.Spot(index: 1, geometry: notch, drawn: false))
    #expect(
      Island.frame(
        notch, on: builtIn.frame, visible: CGRect(x: 228, y: -982, width: 1512, height: 950))
        == CGRect(x: 684, y: -544, width: 600, height: 544))
    // 拔掉外接屏时内建屏是唯一一块、原点回到 (0, 0)：照新坐标摆
    #expect(
      Island.frame(
        notch, on: CGRect(x: 0, y: 0, width: 1512, height: 982),
        visible: CGRect(x: 0, y: 0, width: 1512, height: 950))
        == CGRect(x: 456, y: 438, width: 600, height: 544))
    // 提示弹在外接屏上：胶囊在菜单栏下方 8 pt
    #expect(
      Island.frame(
        .capsule(menuBar: 25), on: external.frame,
        visible: CGRect(x: 0, y: 0, width: 1920, height: 1055)
      ).maxY == 1047)
  }

  /// issue #84：窗口服务器摆的位置和 AppKit 的 frame 对不上才重摆。报告人那边岛该在内建屏刘海上（CG 684, 1080），
  /// 却留在外接屏顶上、菜单栏下面；本机探针拔掉外接屏的那一拍 AppKit 记着 (435, 412)、窗口服务器在 (319, −1080)
  @Test func islandWindowServerDisplacement() {
    let home = CGRect(x: 684, y: -544, width: 600, height: 544)
    #expect(
      !IslandFullScreen.displaced(
        frame: home, server: CGRect(x: 684, y: 1080, width: 600, height: 544), mainTop: 1080))
    #expect(
      IslandFullScreen.displaced(
        frame: home, server: CGRect(x: 660, y: 25, width: 600, height: 544), mainTop: 1080))
    #expect(
      IslandFullScreen.displaced(
        frame: CGRect(x: 435, y: 412, width: 600, height: 544),
        server: CGRect(x: 319, y: -1080, width: 600, height: 544), mainTop: 956))
    // AppKit 改了高（刘海高度变了）、窗口服务器还没跟上的那一拍：左上角对得上就不算
    #expect(
      !IslandFullScreen.displaced(
        frame: CGRect(x: 555, y: 562, width: 600, height: 550),
        server: CGRect(x: 555, y: 0, width: 600, height: 544), mainTop: 1112))
  }

  /// 画出来的刘海后面没有硬件挡着：收起缩成顶边上的一条线（高 0），真刘海照旧缩进刘海里面
  @Test func drawnNotchTucksIntoTheTopEdge() {
    #expect(
      IslandGeometry.tucked(notchWidth: 180, notchHeight: 24, drawn: true)
        == CGSize(width: 164, height: 0))
    // 「空闲时也显示」：收成画出来的刘海那么大的一块黑；硬件刘海不受影响
    #expect(
      IslandGeometry.tucked(notchWidth: 180, notchHeight: 24, drawn: true, solid: true)
        == CGSize(width: 180, height: 24))
    #expect(
      IslandGeometry.tucked(notchWidth: 212, notchHeight: 37.5, solid: true)
        == CGSize(width: 196, height: 31.5))
    #expect(
      IslandGeometry.tucked(notchWidth: 212, notchHeight: 37.5)
        == CGSize(width: 196, height: 31.5))
  }

  /// 那一张开着时排着的提示（评审 1、6）：指针离开那一张不当场换；在进行中的提示上叫出那一张，进行中的留着、收起后回来
  @MainActor @Test func boardKeepsProgressAndWaitsOnLeave() {
    let island = Island(showing: nil)
    island.show("正在压缩…", tone: .progress)
    island.toggleBoard()
    island.progress("正在压缩…", detail: "40%", fraction: 0.4)
    island.hover(true)
    island.show("已复制")
    island.hover(false)
    #expect(island.isBoardOpen && island.content == nil)
    island.toggleBoard()
    #expect(!island.isBoardOpen && island.content?.title == "已复制")
  }

  /// 刘海屏收起的终点整个藏在真刘海里面（2026-10-26 用户录屏：收起最后一瞬间跳一下）：比刘海窄、比刘海矮、没有耳朵。
  /// Island.geometry 给的宽是真刘海 + 4
  @Test func tuckedShapeHidesBehindTheNotch() {
    let notch = CGSize(width: 200, height: 38)
    let tucked = IslandGeometry.tucked(notchWidth: notch.width + 4, notchHeight: notch.height)
    #expect(tucked.width < notch.width - 8 && tucked.height < notch.height - 4)
    #expect(tucked.width > 0 && tucked.height > 0)
  }

  /// 长成大面前先缩一下（照 Alcove，Island.anticipation）：露在刘海外面的耳朵、鼓起、一行才缩，缩在刘海里的、没刘海的
  /// 胶囊不缩；缩的时候中线、顶边不动，每侧缩 dip.width、底边上缩 dip.height，不缩进真刘海
  @Test func anticipationDipsOnlyVisibleShapes() {
    let floor = IslandGeometry.tucked(notchWidth: 204, notchHeight: 38)
    func shape(_ width: CGFloat, _ height: CGFloat, capsule: Bool = false) -> IslandGeometry {
      IslandGeometry(
        frame: CGRect(x: (600 - width) / 2, y: 0, width: width, height: height), ear: 10,
        bottom: 12,
        floor: floor, contentTop: 38, capsule: capsule)
    }
    let wings = shape(204 + 72, 38)
    #expect(Island.anticipates(from: wings))
    #expect(Island.anticipates(from: shape(204 + 16, 43)))
    #expect(!Island.anticipates(from: shape(floor.width, floor.height)))
    #expect(!Island.anticipates(from: shape(300, 36, capsule: true)))
    let dipped = wings.dipped(by: CGSize(width: 4, height: 3))
    #expect(dipped.frame.width == wings.frame.width - 8 && dipped.frame.height == 35)
    #expect(dipped.frame.midX == wings.frame.midX && dipped.frame.minY == 0)
    #expect(dipped.ear == wings.ear && dipped.bottom == wings.bottom)
    let tiny = shape(floor.width + 2, floor.height + 1).dipped(by: CGSize(width: 4, height: 3))
    #expect(tiny.frame.size == floor)
  }

  /// 快捷键叫出的那一张上 ←→ 选快捷动作（U9）：到头回绕，还没选中时从第一个起，没有快捷动作就没有选中
  @Test func boardSelectionWraps() {
    #expect(Island.moved(0, by: 1, count: 6) == 1)
    #expect(Island.moved(5, by: 1, count: 6) == 0)
    #expect(Island.moved(0, by: -1, count: 6) == 5)
    #expect(Island.moved(nil, by: -1, count: 6) == 0)
    #expect(Island.moved(2, by: 1, count: 0) == nil)
  }

  /// 按「打开刘海岛」时键盘先交给岛上带按钮的提示 / 卡片（第五轮体检 A2）：有按钮的提示、活动的卡片算；没按钮的、音量提示、
  /// 空着的不算（照旧开那一张）。卡片上主按钮在最右：← 往后一个、→ 往前一个，到头回绕
  @Test func buttonsTakeTheKeyboard() {
    let notch = Island.Geometry.notch(width: 212, height: 37.5)
    let deleted = Island.Content(
      title: "已删除 3 条", tone: .info, symbol: "trash.circle.fill", leading: .tone)
    let undo = Island.Action("撤销") {}
    #expect(Island(showing: deleted, geometry: notch, actions: [undo]).hasButtonsToFocus)
    #expect(!Island(showing: deleted, geometry: notch).hasButtonsToFocus)
    #expect(!Island(showing: nil, geometry: notch).hasButtonsToFocus)
    let level = Island(showing: nil, geometry: notch)
    level.showLevel(Island.Level(kind: .volume, fraction: 0.5))
    #expect(!level.hasButtonsToFocus)
    // 活动的卡片（录屏的「停止」）算；卡片收起回到耳朵就不算了
    let recording = Island.Activity(
      id: "rec", kind: .record, title: "录屏中", symbol: "record.circle.fill",
      actions: [Island.Action("停止") {}])
    let winged = Island(showing: nil, geometry: notch, activities: [recording])
    #expect(!winged.hasButtonsToFocus)
    winged.tapped()
    #expect(winged.hasButtonsToFocus)
    // 两个按钮排成「打开 · 在访达中显示 ×」：选中主按钮（0）按 ← 到 1，再按 ← 回绕到 0；→ 反过来
    #expect(Island.moved(0, by: Island.buttonStep(left: true), count: 2) == 1)
    #expect(Island.moved(1, by: Island.buttonStep(left: true), count: 2) == 0)
    #expect(Island.moved(0, by: Island.buttonStep(left: false), count: 2) == 1)
    // 按钮换了（挂着的提醒换按钮、活动原地更新）：选中的还在范围里不动，超出了夹到最后一个，没按钮了还键盘（nil）
    #expect(Island.reselected(1, count: 2) == 1 && Island.reselected(2, count: 2) == 1)
    #expect(Island.reselected(0, count: 0) == nil)
    // 摆出来的岛没有窗口：按键叫出照旧是那一张（不交键盘、不建窗口）
    let staged = Island(showing: deleted, geometry: notch, actions: [undo])
    staged.toggleBoard(byKeyboard: true)
    #expect(staged.isBoardOpen && staged.buttonSelection == nil)
  }

  /// 双指往上滑收起：按手指方向算，「自然滚动」开着时 scrollingDeltaY 和手指同向（往下为正）
  @Test func swipeUpFollowsFingers() {
    #expect(Island.fingersUp(deltaY: -10, inverted: true) == 10)
    #expect(Island.fingersUp(deltaY: 10, inverted: false) == 10)
    #expect(Island.fingersUp(deltaY: 10, inverted: true) == -10)
  }

  /// 慢活才出「进行中」（识字的「识别中」）：很快做完的不出这一下；过了时限还没做完才出，而且只出一次。
  /// 慢活不靠墙上时钟模拟：全量并行跑时主线程被别的测试占着，「睡 300 ms」和「30 ms 后提示」谁先恢复说不准
  /// （活先恢复就把提示取消了，这在产品里是对的，测试却会判错）。所以慢活 = 等提示出过才做完
  @MainActor @Test(.timeLimit(.minutes(10))) func slowNoticeOnlyWhenWorkIsSlow() async {
    var notices = 0
    let quick = await Island.whenSlow(
      after: .milliseconds(80), notice: { notices += 1 }, work: { 7 })
    try? await Task.sleep(for: .milliseconds(200))
    #expect(quick == 7 && notices == 0)
    let (shown, signal) = AsyncStream<Void>.makeStream()
    let slow = await Island.whenSlow(
      after: .milliseconds(30),
      notice: {
        notices += 1
        signal.yield()
      },
      work: {
        for await _ in shown { break }
        return 9
      })
    #expect(slow == 9 && notices == 1)
  }

  /// 岛的前导缩略图只留 26×18 两倍像素的小图，长截图取顶部一段（不把整张原图放进岛）
  @Test func thumbnailIsSmallTopCrop() throws {
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    let context = try #require(
      CGContext(
        data: nil, width: 100, height: 3000, bitsPerComponent: 8, bytesPerRow: 0, space: space,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    let image = try #require(context.makeImage())
    guard case .thumbnail(let thumb) = Island.thumbnail(of: image) else {
      Issue.record("不是缩略图")
      return
    }
    let pixels = try #require(thumb.cgImage(forProposedRect: nil, context: nil, hints: nil))
    #expect(pixels.width == 52)
    #expect(pixels.height == 36)
  }
}
