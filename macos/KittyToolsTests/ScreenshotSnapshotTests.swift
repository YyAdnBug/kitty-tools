import AppKit
import Carbon.HIToolbox
import SwiftUI
import Testing
import VisionKit

@testable import KittyTools

// 截图重设计（Whisker §6 截图，2026-09-26）的屏外截图自检（按需启用，同 SnapshotProbeTests）：遮罩待选 / 框选 / 调整、
// 工具栏上下、按工具的样式托盘、10 种标注与选中手柄、弯箭头和弯直线（选中 / 拖弯曲手柄 / 各种颜色粗细 / 弯到头）、尺寸输入、文字输入（三种样式）、比例和保存菜单、右键提示、截图翻译框选、常驻缩略图
// （飞行卡片落地后交接的同一张卡）、长截图面板与边框，按 2x 写成 PNG（带 -crop 的是局部，看线和图标对不对齐）。
// 录屏框选（待选提示、调整阶段的录制条、截图里按 R 切过去的录制条）和录制 HUD（倒数、录制中、放弃上膛）也在这里；
// 第 3 批补了常驻缩略图的视频卡（落地、悬停、矮卡、没有最后一帧的占位）；第 4 批补了录制条的三个开关（默认 = 混合、全开、
// 全关，全开 / 全关再按石墨、黄色强调色各一遍）和录制 HUD 的声音状态（两个都开、只开系统声音、麦克风断开变橙）；录音第 5 批补了
// 录音 HUD（录制中带电平、暂停、没听到声音、响到橙色的一根）和录音卡（波形 + 左上 waveform 标记 + 时长：落地、悬停、矮卡）；
// 录音第 6 批补了录系统声音的录音 HUD（⏸ 原位置灰、「两者」麦克风断开的橙字）。第 7 批：视频卡悬停多一枚「转成 GIF」胶囊，
// 补了 GIF 卡（落地、悬停）。手测反馈第 1 批：录屏的点按圈（InputOverlay：左键圆盘 / 右键空心环，各放在浅色、深色、
// 和强调色一样的底上，再按石墨、黄色强调色各一遍；另一张压在假桌面上）。手测反馈第 2 批：录制条第四个开关「显示按键」
// （原来带录制条的图都宽了一格）和按键胶囊（整屏：短的 ⌘C、带 ×n 的，下面是录制 HUD；选区：一长串溢出从左边丢、小选区、字缩小的窄选区）。手测反馈第 3 批：录音控制条的
// 待录态（[系统声音][麦克风] ｜ [✕][●]：只开麦克风、两者、只开系统声音、按了开始还没录起来的置灰）。
// 状态用 SelectionInteractionTests 的屏外窗口 + 合成事件摆（不弹遮罩、不抢键盘）；图层要在窗口里显示过才有内容，
// 所以把屏外 (-20000, -20000) 的无边框窗口（当不了 key）orderFront 一下再 layer.render(in:)。材质在屏外会发灰，只锁布局。
//   TEST_RUNNER_KITTY_SNAPSHOT_DIR=/tmp/shots xcodebuild -project macos/KittyTools.xcodeproj \
//     -scheme KittyTools test -only-testing:KittyToolsTests/ScreenshotSnapshotTests
@MainActor @Suite(.serialized)
struct ScreenshotSnapshotTests {
  typealias Harness = SelectionInteractionTests.Harness
  nonisolated private static let directory =
    ProcessInfo.processInfo.environment["KITTY_SNAPSHOT_DIR"]

  /// 假桌面上的两个窗口（视图坐标，从前到后）：前面是备忘录（文字），后面是表格（色块）
  static let windows = [
    CGRect(x: 140, y: 380, width: 460, height: 300),
    CGRect(x: 520, y: 120, width: 560, height: 420),
  ]

  @Test(.enabled(if: directory != nil)) func renderOverlay() throws {
    let desktop = try Self.desktop()
    let capture = { Harness(windows: Self.windows, image: desktop) }
    let top = CGRect(x: 0, y: 560, width: 1200, height: 240)

    // 待选：悬停窗口（洞 + 粉框 + 窗口像素尺寸）+ 放大镜 + 顶部提示；桌面上（整屏轻暗）；按住 ⌘ 的十字准线
    var h = capture()
    h.move(CGPoint(x: 330, y: 520))
    try shoot(h.window, "idle-window", crop: CGRect(x: 100, y: 340, width: 620, height: 460))
    // 认窗口里的元素（2026-11-08）：悬停停在指针下最小的那层（备忘录的第三行），滚轮往上大一层（正文区），尺寸胶囊跟着换
    let element = {
      let h = Harness(
        windows: Self.windows, owners: [[4242], [4243]], findsElements: true, image: desktop)
      _ = h.fakeElements([
        CGRect(x: 150, y: 536, width: 420, height: 32),
        CGRect(x: 140, y: 380, width: 460, height: 272), Self.windows[0],
      ])
      h.move(CGPoint(x: 330, y: 552))
      return h
    }
    try shoot(
      element().window, "idle-element", crop: CGRect(x: 100, y: 340, width: 620, height: 460))
    h = element()
    h.scroll(up: true)
    try shoot(
      h.window, "idle-element-parent", crop: CGRect(x: 100, y: 340, width: 620, height: 460))
    h = element()
    try shoot(h.window, "idle-element-hint", crop: top)
    // 窄屏（第五轮体检 U3：13 寸「更大字体」、随航的 iPad）：提示条按屏宽在段与段之间折行，不撑出屏幕，「Esc 取消」在
    h = Harness(findsElements: true, size: CGSize(width: 480, height: 480))
    h.move(CGPoint(x: 240, y: 60))
    try shoot(h.window, "idle-hint-narrow", crop: CGRect(x: 0, y: 300, width: 480, height: 180))
    h = capture()
    h.move(CGPoint(x: 1000, y: 700))
    try shoot(h.window, "idle-desktop", crop: top)
    // 设置 › 截图「框选时保持屏幕原色」（2026-11-06）：不压暗、悬停的窗口只描边、放大镜的十字带只描边；框好之后洞外也不压
    h = Harness(windows: Self.windows, image: desktop, keepsColors: true)
    h.move(CGPoint(x: 330, y: 520))
    try shoot(
      h.window, "idle-window-original-colors", crop: CGRect(x: 100, y: 340, width: 620, height: 460)
    )
    // 设置 › 截图「框选时的放大镜」（2026-11-17）：只显示放大镜（没有色值卡）、不显示（按住 ⌘ 的十字准线照样有）；
    // 「框选时显示操作提示」关着时顶上没有那条
    h = Harness(windows: Self.windows, image: desktop, loupe: .loupe)
    h.move(CGPoint(x: 330, y: 520))
    try shoot(
      h.window, "idle-window-loupe-only", crop: CGRect(x: 100, y: 340, width: 620, height: 460))
    h = Harness(windows: Self.windows, image: desktop, showsHint: false, loupe: .off)
    h.move(CGPoint(x: 330, y: 520))
    h.modifiers(.command)
    try shoot(
      h.window, "idle-window-no-loupe-no-hint",
      crop: CGRect(x: 0, y: 340, width: 1200, height: 460))
    h = Harness(windows: Self.windows, image: desktop, keepsColors: true)
    h.drag(CGPoint(x: 300.3, y: 260.7), CGPoint(x: 800.4, y: 560.2))
    try shoot(
      h.window, "adjust-original-colors", crop: CGRect(x: 40, y: 190, width: 1010, height: 420))
    h = capture()
    h.move(CGPoint(x: 300.4, y: 300.6))
    h.modifiers(.command)
    try shoot(h.window, "idle-crosshair", crop: CGRect(x: 200, y: 100, width: 300, height: 300))

    // 框选中：⇧ 正方形，右边吸到后面窗口的左边（整屏粉色虚线参考线），放大镜、尺寸胶囊
    h = capture()
    h.begin(CGPoint(x: 200, y: 150), to: CGPoint(x: 517, y: 260), flags: .shift)
    try shoot(h.window, "draw-shift-snap", crop: CGRect(x: 150, y: 80, width: 600, height: 480))

    // 调整：手柄、悬停右边（加粗 + 手柄放大）、下方工具栏（默认靠右：右边线对齐选区右边线，栏比选区宽、往左伸出去）、
    // 左上尺寸胶囊（可点、比例按钮），深浅色
    let adjust = {
      let h = capture()
      // 鼠标给的是小数点（触控板）：边框、手柄要落在整像素上
      h.drag(CGPoint(x: 300.3, y: 260.7), CGPoint(x: 800.4, y: 560.2))
      h.move(CGPoint(x: 801, y: 420))
      return h
    }
    for dark in [false, true] {
      try shoot(
        adjust().window, "adjust", dark: dark, crop: CGRect(x: 40, y: 190, width: 1010, height: 420)
      )
    }
    // 设置 › 截图「工具栏位置」选居中（0.7.1 及之前的样子）
    h = capture()
    h.view.styleDefaults.set("center", forKey: Prefs.screenshotToolbarAlign)
    h.drag(CGPoint(x: 300.3, y: 260.7), CGPoint(x: 800.4, y: 560.2))
    h.move(CGPoint(x: 801, y: 420))
    try shoot(h.window, "adjust-center", crop: CGRect(x: 40, y: 190, width: 1010, height: 420))
    // 工具栏放不下选区下方 → 上方（托盘在栏上方）；整屏选区 → 栏放进选区底部、尺寸胶囊放进左上角
    h = capture()
    h.drag(CGPoint(x: 250, y: 30), CGPoint(x: 850, y: 330))
    h.view.tool = .arrow
    try shoot(h.window, "toolbar-above", crop: CGRect(x: 90, y: 0, width: 960, height: 460))
    h = capture()
    h.view.select(CGRect(x: 0, y: 0, width: 1200, height: 800))
    try shoot(h.window, "toolbar-inside")
    // issue #65：上下占满、旁边放得下 → 栏和托盘放到选区旁边（托盘不伸进选区）；整屏选区里拖开的栏（托盘跟着、叠在离选区
    // 中线远的一侧），另裁一张看栏最左头的把手。深浅色
    for dark in [false, true] {
      h = capture()
      h.view.select(CGRect(x: 0, y: 0, width: 400, height: 800))
      h.view.tool = .rectangle
      try shoot(h.window, "toolbar-beside", dark: dark)
      h = capture()
      h.view.select(CGRect(x: 0, y: 0, width: 1200, height: 800))
      h.view.tool = .arrow
      h.view.toolbarOrigin = CGPoint(x: 220, y: 520)
      try shoot(h.window, "toolbar-dragged", dark: dark)
      try shoot(
        h.window, "toolbar-grip", dark: dark, crop: CGRect(x: 200, y: 500, width: 260, height: 80))
    }

    // 样式托盘：矩形（色点 + 三档 + 空心 / 实心 / 不透明）、文字（三个选项）、马赛克（没有色点）、聚光灯（浅 / 中 / 深）
    let trays: [(String, Annotation.Tool, Annotation.Style)] = [
      ("tray-rectangle", .rectangle, .init(color: .pink, weight: .medium, option: 1)),
      ("tray-rectangle-opaque", .rectangle, .init(color: .pink, weight: .medium, option: 2)),
      ("tray-text", .text, .init(color: .red, weight: .large, option: 2)),
      ("tray-mosaic", .mosaic, .init(weight: .small, option: 1)),
      // 涂黑（issue #105）：三档灰掉、不藏，托盘和模糊时一样宽
      ("tray-mosaic-blackout", .mosaic, .init(weight: .small, option: 2)),
      ("tray-spotlight", .spotlight, .init(weight: .large)),
      // 吸管取过色：预设色后面多一个取的颜色（亮着），最后是吸管
      ("tray-custom", .rectangle, .init(color: .pink, custom: 0x7A5CFA)),
      ("tray-arrow", .arrow, .init(color: .blue, option: 1)),
    ]
    for (name, tool, style) in trays {
      let h = adjust()
      h.move(CGPoint(x: 550, y: 400))
      h.view.style = style
      h.view.tool = tool
      try shoot(h.window, name, crop: barsFrame(h))
      try shootContent(
        try #require(h.view.subviews.lazy.compactMap { $0 as? StyleBar }.first), name)
    }

    // 10 种标注（有 / 没有聚光灯各一张）
    let selection = CGRect(x: 120, y: 150, width: 960, height: 580)
    for (name, spotlight) in [("annotations", true), ("annotations-nospot", false)] {
      let h = capture()
      h.view.select(selection)
      h.view.annotations = Self.allAnnotations(spotlight: spotlight)
      h.move(CGPoint(x: 1150, y: 760))
      try shoot(h.window, name)
    }
    // 打码三种（从上到下模糊、像素、涂黑，盖在右边表格的数字上；issue #105），选中涂黑那块：托盘跟着它、三档灰掉。深浅色
    for dark in [false, true] {
      let h = adjust()
      let blackOut = Annotation(
        shape: .mosaic(CGRect(x: 600, y: 400, width: 160, height: 28)), style: .init(option: 2))
      h.view.annotations = [
        Annotation(
          shape: .mosaic(CGRect(x: 600, y: 476, width: 160, height: 28)), style: .init(option: 1)),
        Annotation(shape: .mosaic(CGRect(x: 600, y: 438, width: 160, height: 28))),
        blackOut,
      ]
      h.view.tool = .mosaic
      h.view.selectedAnnotation = blackOut.id
      h.move(CGPoint(x: 1150, y: 760))
      try shoot(
        h.window, "redact-kinds", dark: dark, crop: CGRect(x: 40, y: 150, width: 1010, height: 460))
    }

    // 选中的矩形（虚线框 + 四角和边中点手柄）、选中的箭头（两端手柄，托盘显示它的颜色）
    for (name, shape, style) in [
      (
        "selected-rectangle",
        Annotation.Shape.rectangle(CGRect(x: 360, y: 330, width: 220, height: 120)),
        Annotation.Style(color: .pink)
      ),
      (
        "selected-arrow", .arrow(from: CGPoint(x: 700, y: 330), to: CGPoint(x: 480, y: 470)),
        .init(color: .blue, weight: .large)
      ),
    ] {
      let h = adjust()
      let annotation = Annotation(shape: shape, style: style)
      h.view.annotations = [annotation]
      h.view.tool = annotation.tool
      h.view.selectedAnnotation = annotation.id
      h.move(CGPoint(x: 1150, y: 760))
      try shoot(h.window, name, crop: CGRect(x: 40, y: 150, width: 1010, height: 460))
    }
    // 弯箭头、弯直线各一套（同样的摆法）
    for (tool, noun) in [(Annotation.Tool.arrow, "arrow"), (.line, "line")] {
      // 选中的：两端手柄 + 弧线中点小一号的弯曲手柄；拖着弯曲手柄（跟手、放大镜不出）
      let curved = Annotation(
        shape: .bendable(
          tool, from: CGPoint(x: 400, y: 330), to: CGPoint(x: 720, y: 380),
          bend: CGVector(dx: 0, dy: 0.3)), style: .init(color: .pink))
      for (name, dragging) in [("selected-curved-\(noun)", false), ("bending-\(noun)", true)] {
        let h = adjust()
        h.view.annotations = [curved]
        h.view.tool = tool
        h.view.selectedAnnotation = curved.id
        if dragging {
          let handle = try #require(curved.handles.first { $0.0 == .bend }?.1)
          h.begin(handle, to: CGPoint(x: 600, y: 280))
        } else {
          h.move(CGPoint(x: 1150, y: 760))
        }
        try shoot(h.window, name, crop: CGRect(x: 360, y: 250, width: 400, height: 220))
      }
      // 各种颜色、粗细：往两边弯、偏向一端、弯成 U 形，各配一条同样式的直的对照
      h = capture()
      h.view.select(selection)
      h.view.annotations = Self.curved(tool)
      h.move(CGPoint(x: 1150, y: 760))
      try shoot(h.window, "curved-\(noun)s", crop: CGRect(x: 120, y: 150, width: 480, height: 300))
      if tool == .arrow {
        // 双头（拍板 O4）：同一组摆法全换成双头
        h = capture()
        h.view.select(selection)
        h.view.annotations = Self.curved(tool).map {
          var double = $0
          double.style.option = 1
          return double
        }
        h.move(CGPoint(x: 1150, y: 760))
        try shoot(h.window, "double-arrows", crop: CGRect(x: 120, y: 150, width: 480, height: 300))
        h = capture()
        h.view.select(selection)
        h.view.annotations = Self.extreme(tool).map {
          var double = $0
          double.style.option = 1
          return double
        }
        h.move(CGPoint(x: 1150, y: 760))
        try shoot(h.window, "double-arrows-extreme", crop: selection)
      }
      // 弯到头的：手柄拖过尖端 / 尾端（沿弦停在 ¾ / ¼ 处）、贴着尖端的钩（箭头颈部不折）、弦很短的深 U、弯过后被拖短的
      h = capture()
      h.view.select(selection)
      h.view.annotations = Self.extreme(tool)
      h.move(CGPoint(x: 1150, y: 760))
      try shoot(h.window, "curved-\(noun)s-extreme", crop: selection)
    }

    // 尺寸胶囊：输入中（宽拿到键盘，粉色焦点环）；比例菜单开着；保存 ▾ 菜单开着
    h = adjust()
    h.clickSize(.width)
    let field = try #require(h.sizeField)
    try shoot(h.window, "size-editing", crop: field.frame.insetBy(dx: -40, dy: -30))
    // 文字输入中：焦点环（1 pt 粉 0.55 + 粉色外发光，底色时圆角同色块）、粉色光标；无底 / 描边 / 底色
    for (name, style) in [
      ("text-editing", Annotation.Style(color: .red, weight: .medium, option: 0)),
      ("text-editing-outline", .init(color: .white, weight: .medium, option: 1)),
      ("text-editing-plate", .init(color: .yellow, weight: .medium, option: 2)),
    ] {
      h = adjust()
      h.view.style = style
      h.view.tool = .text
      h.view.beginEditing(at: CGPoint(x: 420, y: 470))
      h.fieldEditor?.insertText(
        "输入中 Typing", replacementRange: NSRange(location: NSNotFound, length: 0))
      try shoot(h.window, name, crop: CGRect(x: 380, y: 400, width: 320, height: 110))
    }

    h = adjust()
    h.clickSize(nil)
    let menu = try #require(h.menu)
    try shoot(
      h.window, "ratio-menu",
      crop: menu.frame.union(try #require(h.sizeField).frame).insetBy(dx: -40, dy: -30))
    // 文字托盘的字号菜单（2026-11-12 拍板 A1），选中序号时托盘多一段编号（O2）
    h = adjust()
    h.move(CGPoint(x: 550, y: 400))
    h.view.style = .init(color: .red, fontSize: 32)
    h.view.tool = .text
    let fontBar = try #require(h.view.subviews.lazy.compactMap { $0 as? StyleBar }.first)
    let sizeButton = try #require(
      Self.descendants(of: fontBar).compactMap { $0 as? NSButton }.first {
        $0.accessibilityLabel() == String(localized: "字号")  // 英文截图里是 Font size
      })
    sizeButton.sendAction(sizeButton.action, to: sizeButton.target)
    try shoot(
      h.window, "font-menu",
      crop: try #require(h.menu).frame.union(fontBar.frame).insetBy(dx: -30, dy: -30))
    try shootContent(fontBar, "tray-text")
    try shootContent(try #require(h.menu), "font-menu")
    h = adjust()
    let counter = Annotation(
      shape: .counter(7, center: CGPoint(x: 500, y: 400)), style: .init(color: .blue))
    h.view.annotations = [counter]
    h.view.selectedAnnotation = counter.id
    h.move(CGPoint(x: 1150, y: 760))
    try shoot(h.window, "tray-counter-selected", crop: barsFrame(h))
    try shootContent(
      try #require(h.view.subviews.lazy.compactMap { $0 as? StyleBar }.first),
      "tray-counter-selected")
    h = adjust()
    let caret = try #require(h.toolbar?.button(for: .saveMenu))
    caret.sendAction(caret.action, to: caret.target)
    try shoot(
      h.window, "save-menu",
      crop: try #require(h.menu).frame.union(try #require(h.toolbar).frame).insetBy(
        dx: -30, dy: -30))
    // 工具栏按钮上右键改快捷键（2026-11-06）：钉图钮的菜单（右边写现在的键），选了之后顶部提示等新的键
    h = adjust()
    let toolbar = try #require(h.toolbar)
    let pin = try #require(toolbar.button(for: .output(.pin)))
    toolbar.rightMouseDown(
      with: h.event(
        .rightMouseDown, pin.convert(CGPoint(x: pin.bounds.midX, y: pin.bounds.midY), to: nil)))
    let rebindMenu = try #require(h.menu)
    try shoot(
      h.window, "rebind-menu", crop: rebindMenu.frame.union(toolbar.frame).insetBy(dx: -30, dy: -30)
    )
    func buttons(in view: NSView) -> [NSView] {
      view.subviews.flatMap { $0.accessibilityRole() == .button ? [$0] : buttons(in: $0) }
    }
    _ = try #require(buttons(in: rebindMenu).first).accessibilityPerformPress()
    // 等着时：钉图钮一圈粉、提示挂在它下面（2026-11-06 用户：放在屏幕顶上不够明显）
    try shoot(
      h.window, "rebind-waiting", crop: toolbar.frame.insetBy(dx: -40, dy: -70))
    // 左段的工具（用户截图里等的是「椭圆」）：圈画在那段栏的内容层里，同当前工具的底块
    h = adjust()
    let tools = try #require(h.toolbar)
    let ellipse = try #require(tools.button(for: .tool(.ellipse)))
    tools.rightMouseDown(
      with: h.event(
        .rightMouseDown,
        ellipse.convert(CGPoint(x: ellipse.bounds.midX, y: ellipse.bounds.midY), to: nil)))
    let toolMenu = try #require(h.menu)
    _ = try #require(buttons(in: toolMenu).first).accessibilityPerformPress()
    try shoot(
      h.window, "rebind-waiting-tool", crop: tools.frame.insetBy(dx: -40, dy: -70))

    // 有标注时右键：不清空，顶部提示怎么退出
    h = adjust()
    h.view.annotations = [
      Annotation(shape: .rectangle(CGRect(x: 360, y: 330, width: 200, height: 100)))
    ]
    h.rightClick(CGPoint(x: 1000, y: 700))
    try shoot(h.window, "right-click-hint", crop: top)
    // 有标注时 Esc 退到头 / 点 ✕（第五轮体检 E8）：先上膛，顶部提示「再按一次放弃这些标注」
    h = adjust()
    h.view.annotations = [
      Annotation(shape: .rectangle(CGRect(x: 360, y: 330, width: 200, height: 100)))
    ]
    h.key(kVK_Escape, "\u{1b}")
    try shoot(h.window, "discard-armed-hint", crop: top)

    // 截图翻译 / 识字（quick）：待选（提示 + 放大镜）、框选中（粉线、只读尺寸、放大镜、吸附参考线）
    let quick = {
      Harness(
        mode: .quick, windows: Self.windows, image: desktop, hint: "拖动框选要翻译的文字 · Esc 取消")
    }
    h = quick()
    h.move(CGPoint(x: 330, y: 520))
    try shoot(h.window, "quick-idle", crop: CGRect(x: 100, y: 340, width: 700, height: 460))
    h = quick()
    h.begin(CGPoint(x: 150, y: 560), to: CGPoint(x: 460, y: 638))
    try shoot(h.window, "quick-draw", crop: CGRect(x: 100, y: 340, width: 700, height: 460))

    // 录屏（录屏第 1 批）：待选的顶部提示；调整阶段同截图（手柄、尺寸胶囊），选区下方是录制条 [取消][● 开始录制]
    // （HUD 永远深色，不出深色版）；-bar 是录制条的局部
    let record = { Harness(mode: .record, windows: Self.windows, image: desktop) }
    h = record()
    h.move(CGPoint(x: 1000, y: 700))
    try shoot(h.window, "record-idle", crop: top)
    h = record()
    h.drag(CGPoint(x: 300.3, y: 260.7), CGPoint(x: 800.4, y: 560.2))
    h.move(CGPoint(x: 801, y: 420))
    try shoot(h.window, "record-adjust", crop: CGRect(x: 150, y: 190, width: 900, height: 420))
    let bar = try #require(h.recordBar)
    try shoot(h.window, "record-adjust-bar", crop: bar.frame.insetBy(dx: -24, dy: -24))
    // 录制条的四个开关（录屏第 4 批；第四个显示按键是手测反馈第 2 批）：上面那张是默认（系统声音开，麦克风、显示点按、
    // 显示按键关）；全开、全关（偏好在 Harness 的临时域）。
    // 再换石墨（强调色比主文字色还暗）、黄色（最亮）各拍一遍：开和关要靠形状分得清。只换内存里的强调色，拍完换回
    let savedAccent = Accent.shared.choice
    defer { Accent.shared.select(savedAccent, persists: false) }
    for (accent, suffix) in [
      (AccentChoice?.none, ""), (.graphite, "-graphite"), (.yellow, "-yellow"),
    ] {
      if let accent { Accent.shared.select(accent, persists: false) }
      for (name, on) in [("record-bar-on", true), ("record-bar-off", false)] {
        h = record()
        let prefs = h.view.styleDefaults
        for key in [
          Prefs.screenRecordSystemAudio, Prefs.screenRecordMicrophone,
          Prefs.screenRecordShowsClicks, Prefs.screenRecordShowsKeys,
        ] {
          prefs.set(on, forKey: key)
        }
        h.drag(CGPoint(x: 300.3, y: 260.7), CGPoint(x: 800.4, y: 560.2))
        let toggled = try #require(h.recordBar)
        try shoot(h.window, name + suffix, crop: toggled.frame.insetBy(dx: -24, dy: -24))
      }
    }
    Accent.shared.select(savedAccent, persists: false)
    // 录成 GIF（issue #73）：最前面的 GIF 开着，系统声音（记着开）、麦克风（记着关）照原样画、变灰
    h = record()
    h.view.styleDefaults.set(true, forKey: Prefs.screenRecordGIF)
    h.drag(CGPoint(x: 300.3, y: 260.7), CGPoint(x: 800.4, y: 560.2))
    let gifBar = try #require(h.recordBar)
    try shoot(h.window, "record-bar-gif", crop: gifBar.frame.insetBy(dx: -24, dy: -24))
    // 26 起 HUD 的玻璃屏外画成一块白：GIF 关 / 开另各拍一张只有内容的
    try shootContent(gifBar, "record-bar-gif")
    h = record()
    h.drag(CGPoint(x: 300.3, y: 260.7), CGPoint(x: 800.4, y: 560.2))
    let defaultBar = try #require(h.recordBar)
    try shoot(h.window, "record-bar-default", crop: defaultBar.frame.insetBy(dx: -24, dy: -24))
    try shootContent(defaultBar, "record-bar-default")
    // 截图调整时按 R（录屏第 2 批）：工具栏原地换成录制条，选区、尺寸胶囊不变
    h = adjust()
    h.key(kVK_ANSI_R, "r")
    let switched = try #require(h.recordBar)
    let chosen = try #require(h.view.selection)
    try shoot(
      h.window, "record-switched", crop: switched.frame.union(chosen).insetBy(dx: -24, dy: -24))
  }

  // 尺寸胶囊放哪（2026-12-11 用户拍板「先下面再里面」，ShotChromeTests.sizeFieldOrigin）：一律贴着选区左边那条线，
  // 平常左上角外；贴顶去左下角外，下面被工具栏占着进选区左上角；整屏进选区；又高又窄才去右侧（和上边对齐）
  /// 标注伸出选区（2026-12-28 用户「超出框选容器」）：框外只剩选中的那条的虚线框和手柄，画面都裁在选区里。
  /// 只出 shot-annot-edge- 开头的几张：-only-testing:'KittyToolsTests/ScreenshotSnapshotTests/renderAnnotationsAtTheEdge()'
  /// 点过一下的右边 / 右下角（issue #126）：和鼠标指着时一样加粗、手柄放大，鼠标挪开了也留着；另有没点时的对照
  @Test(.enabled(if: directory != nil)) func renderActiveEdge() throws {
    let desktop = try Self.desktop()
    let crop = CGRect(x: 260, y: 140, width: 520, height: 400)
    for (name, point) in [
      ("none", nil), ("right", CGPoint(x: 700, y: 350)), ("corner", CGPoint(x: 700, y: 200)),
    ] as [(String, CGPoint?)] {
      let h = Harness(windows: Self.windows, image: desktop)
      h.makeSelection()
      if let point { h.click(point) }
      h.move(CGPoint(x: 450, y: 330))
      try shoot(h.window, "active-edge-\(name)", crop: crop)
    }
  }

  @Test(.enabled(if: directory != nil)) func renderAnnotationsAtTheEdge() throws {
    let desktop = try Self.desktop()
    let selection = CGRect(x: 300, y: 260, width: 500, height: 300)
    let red = Annotation.Style(color: .red, weight: .medium)
    let box = Annotation(
      shape: .rectangle(CGRect(x: 230, y: 400, width: 220, height: 90)), style: red)
    let others = [
      Annotation(
        shape: .pen([
          CGPoint(x: 640, y: 300), CGPoint(x: 760, y: 280), CGPoint(x: 860, y: 330),
          CGPoint(x: 850, y: 420), CGPoint(x: 740, y: 440),
        ]), style: Annotation.Style(color: .blue, weight: .large)),
      Annotation(shape: .text("打字打到了框外面", origin: CGPoint(x: 660, y: 520)), style: red),
      Annotation(
        shape: .highlighter(from: CGPoint(x: 480, y: 270), to: CGPoint(x: 600, y: 240)),
        style: Annotation.Style(color: .yellow, weight: .medium)),
      Annotation(shape: .counter(1, center: CGPoint(x: 520, y: 556)), style: red),
    ]
    func scene(keepsColors: Bool = false, radius: Double = 0, selected: Annotation?) -> Harness {
      let h = Harness(windows: Self.windows, image: desktop, keepsColors: keepsColors)
      h.styles.set(radius, forKey: Prefs.screenshotCornerRadius)
      h.view.select(selection)
      h.view.annotations = [box] + others
      h.view.selectedAnnotation = selected?.id
      return h
    }
    let crop = CGRect(x: 180, y: 180, width: 740, height: 440)
    for dark in [false, true] {
      try shoot(scene(selected: box).window, "annot-edge-box", dark: dark, crop: crop)
    }
    try shoot(scene(selected: others[0]).window, "annot-edge-pen", crop: crop)
    try shoot(scene(selected: others[1]).window, "annot-edge-text", crop: crop)
    try shoot(
      scene(keepsColors: true, selected: nil).window, "annot-edge-original-colors", crop: crop)
    try shoot(scene(radius: 24, selected: nil).window, "annot-edge-rounded", crop: crop)
    // 从框里往外拖出来的：矩形、箭头贴着边停住
    for tool in [Annotation.Tool.rectangle, .arrow, .spotlight] {
      let h = Harness(windows: Self.windows, image: desktop)
      h.view.select(selection)
      h.view.tool = tool
      h.view.style = red
      h.drag(CGPoint(x: 560, y: 420), CGPoint(x: 200, y: 200))
      try shoot(h.window, "annot-edge-drawn-\(tool)", crop: crop)
    }
  }

  @Test(.enabled(if: directory != nil)) func renderSizeFieldPlacement() throws {
    let desktop = try Self.desktop()
    let cases: [(String, CGRect)] = [
      ("middle", CGRect(x: 300, y: 300, width: 400, height: 200)),
      ("top", CGRect(x: 200, y: 608, width: 736, height: 192)),
      ("top-narrow", CGRect(x: 100, y: 690, width: 300, height: 100)),
      ("bottom", CGRect(x: 300, y: 0, width: 400, height: 100)),
      ("left", CGRect(x: 0, y: 300, width: 400, height: 200)),
      ("right", CGRect(x: 900, y: 300, width: 300, height: 200)),
      ("full", CGRect(x: 0, y: 0, width: 1200, height: 800)),
      ("tall", CGRect(x: 500, y: 0, width: 100, height: 800)),
      ("small", CGRect(x: 500, y: 400, width: 20, height: 20)),
    ]
    for (name, selection) in cases {
      let h = Harness(windows: Self.windows, image: desktop)
      h.view.select(selection)
      try shoot(h.window, "size-field-\(name)")
    }
    // 挂着译文卡片（上面卡片、下面工具栏）：去选区左侧、和上边齐，不进选区挡译文
    let h = Harness(windows: Self.windows, image: desktop)
    h.view.select(CGRect(x: 300, y: 300, width: 400, height: 200))
    h.view.showTranslationCard([], translation: "Translated text", toggles: true)
    try shoot(h.window, "size-field-card")
  }

  @Test(.enabled(if: directory != nil)) func renderPeripherals() throws {
    let out = try #require(Self.directory)
    let desktop = try Self.desktop()
    // 常驻缩略图：飞行卡片落地后原地交接的同一张卡（同样的圆角、阴影、描边、右上角粉色角标），悬停时的 HUD 操作
    let shot = try #require(desktop.cropping(to: CGRect(x: 280, y: 240, width: 920, height: 600)))
    let card = CGSize(width: 200, height: 130)
    // 真的桌面目录：角标写访达里的名字（中文系统是「桌面」）
    let desktopFolder = try #require(
      FileManager.default.urls(for: .desktopDirectory, in: .userDomainMask).first)
    let saved = FlyCard.Badge.saved(desktopFolder.appending(path: "a.png"))
    for (name, badge, hovered) in [
      ("shot-flycard-landed", FlyCard.Badge.copied, false), ("shot-flycard-saved", saved, false),
      ("shot-shelf-hover", saved, true),
    ] {
      let shelf = ShelfCard(
        image: shot, scale: 2, source: CGRect(origin: .zero, size: card),
        rect: CGRect(origin: .zero, size: card), badge: badge, screen: nil, panel: NSPanel(),
        shelf: ShotShelf())
      shelf.isHovered = hovered
      for dark in [false, true] {
        try snapshot(
          ShelfCardView(card: shelf), over: desktop,
          size: NSSize(
            width: card.width + ShotShelf.margin * 2, height: card.height + ShotShelf.margin * 2),
          dark: dark, to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }

    // 矮卡（体检 B46）：悬停的「拷贝」「存储」胶囊只剩图标（名字靠 accessibilityLabel），四角圆钮不画
    let compact = CGSize(width: 110, height: 70)
    let small = ShelfCard(
      image: shot, scale: 2, source: CGRect(origin: .zero, size: compact),
      rect: CGRect(origin: .zero, size: compact), badge: .copied, screen: nil, panel: NSPanel(),
      shelf: ShotShelf())
    small.isHovered = true
    for dark in [false, true] {
      try snapshot(
        ShelfCardView(card: small), over: desktop,
        size: NSSize(
          width: compact.width + ShotShelf.margin * 2, height: compact.height + ShotShelf.margin * 2
        ),
        dark: dark, to: "\(out)/shot-shelf-compact-hover\(dark ? "-dark" : "").png")
    }

    // 录屏的视频卡（第 3 批）：飞行卡片落地后交接的同一张卡（最后一帧 + 播放符号 + 左下角时长 + 文件夹角标）、悬停（「拷贝」
    // 「转成 GIF」+ 关闭 / 在访达中显示，第二轮体检 R1 起右下角多一个「压缩」圆钮）、矮卡（播放符号缩小；悬停胶囊只剩图标、
    // 没有四角圆钮）、没取到最后一帧的占位；压缩出来的那张悬停时右下角没有「压缩」
    for (name, size, poster, hovered, compressed) in [
      ("shot-video-landed", card, true, false, false),
      ("shot-video-hover", card, true, true, false),
      ("shot-video-compact", compact, true, false, false),
      ("shot-video-compact-hover", compact, true, true, false),
      ("shot-video-placeholder", card, false, false, false),
      ("shot-video-compressed-hover", card, true, true, true),
    ] {
      let video = ShelfCard(
        file: .video(desktopFolder.appending(path: "录屏 2026-09-30 10.00.00.mp4"), seconds: 83),
        poster: poster ? shot : nil, source: CGRect(origin: .zero, size: size),
        rect: CGRect(origin: .zero, size: size), screen: nil, panel: NSPanel(), shelf: ShotShelf(),
        isCompressed: compressed)
      video.isHovered = hovered
      for dark in [false, true] {
        try snapshot(
          ShelfCardView(card: video), over: desktop,
          size: NSSize(
            width: size.width + ShotShelf.margin * 2, height: size.height + ShotShelf.margin * 2),
          dark: dark, to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }

    // 录屏转成的 GIF 卡（第 7 批）：第一帧 + 左下「GIF」胶囊（没有播放符号）+ 文件夹角标；悬停只有「拷贝」+ 关闭 / 在访达中显示
    // （视频卡悬停的「拷贝」「转成 GIF」两枚胶囊在上面的 shot-video-hover / -compact-hover）
    for (name, hovered) in [("shot-gif-landed", false), ("shot-gif-hover", true)] {
      let gif = ShelfCard(
        file: .gif(desktopFolder.appending(path: "录屏 2026-09-30 10.00.00.gif")), poster: shot,
        source: CGRect(origin: .zero, size: card), rect: CGRect(origin: .zero, size: card),
        screen: nil, panel: NSPanel(), shelf: ShotShelf())
      gif.isHovered = hovered
      for dark in [false, true] {
        try snapshot(
          ShelfCardView(card: gif), over: desktop,
          size: NSSize(
            width: card.width + ShotShelf.margin * 2, height: card.height + ShotShelf.margin * 2),
          dark: dark, to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }

    // 录音卡（录音第 5 批）：波形 poster（HUD 底色 + 竖条）+ 左上角 waveform 标记 + 左下时长；落地、悬停（只有「拷贝」+ 关闭 /
    // 在访达中显示）、矮卡（实际落地总是 poster 的 200 × 125，矮卡只为看标记在小卡上挤不挤）
    let envelope = (0..<160).map { index -> Float in
      let x = Float(index)
      return index % 37 < 5 ? -58 : -30 + 16 * sin(x * 0.45) * sin(x * 0.07)
    }
    let wave = try #require(AudioRecorder.waveform(envelope))
    for (name, size, hovered) in [
      ("shot-audio-landed", AudioRecorder.posterSize, false),
      ("shot-audio-hover", AudioRecorder.posterSize, true),
      ("shot-audio-compact", CGSize(width: 112, height: 70), false),
    ] {
      let audio = ShelfCard(
        recording: desktopFolder.appending(path: "录音 2026-09-30 10.00.00.m4a"), seconds: 65,
        audio: true, poster: wave, source: CGRect(origin: .zero, size: size),
        rect: CGRect(origin: .zero, size: size), screen: nil, panel: NSPanel(), shelf: ShotShelf())
      audio.isHovered = hovered
      for dark in [false, true] {
        try snapshot(
          ShelfCardView(card: audio), over: desktop,
          size: NSSize(
            width: size.width + ShotShelf.margin * 2, height: size.height + ShotShelf.margin * 2),
          dark: dark, to: "\(out)/\(name)\(dark ? "-dark" : "").png")
      }
    }

    // 长截图：选区外的粉色边框（呼吸 / 自动滚动时的蚂蚁线）+ 贴在右边的 HUD 面板（预览、高度读数、粉色自动滚动钮和拷贝钮）
    let page = try ScreenshotTests.render([
      "The quick brown fox jumps over the lazy dog", "敏捷的棕色狐狸跳过了懒狗", "日本語のテキスト",
      "한국어 텍스트", "Привет мир", "Hello World", "第七行", "第八行",
    ])
    let first = try #require(page.cropping(to: CGRect(x: 0, y: 0, width: 1200, height: 480)))
    let second = try #require(page.cropping(to: CGRect(x: 0, y: 360, width: 1200, height: 480)))
    var stitcher = try #require(
      ScrollStitcher(first: first, scrollbarWidth: 32, maxHeight: 30_000))
    _ = stitcher.add(second)
    let region = CGRect(x: 160, y: 200, width: 600, height: 420)
    for (name, auto) in [("scroll", false), ("scroll-auto", true)] {
      let root = NSView(frame: CGRect(x: 0, y: 0, width: 1200, height: 800))
      root.wantsLayer = true
      root.layer?.contents = desktop
      let border = ScrollBorderView()
      border.frame = region.insetBy(dx: -ScrollBorderView.margin, dy: -ScrollBorderView.margin)
      border.update(lost: false, marching: auto)
      root.addSubview(border)
      let hud = ScrollCaptureHUD()
      hud.frame = CGRect(
        x: region.maxX + 10, y: region.minY, width: ScrollCaptureHUD.width,
        height: region.height)
      hud.isAutoScrolling = auto
      root.addSubview(hud)
      let window = offscreen(root)
      try shoot(window, name, crop: region.insetBy(dx: -30, dy: -30).union(hud.frame)) {
        hud.show(
          ScrollCapture.status(notice: nil, isFull: false, isLost: false, isAutoScrolling: auto)
            .text, width: stitcher.width, height: stitcher.outputHeight)
        hud.updatePreview(stitcher: stitcher, scale: 2)
      }
    }
  }

  /// 录制 HUD（录屏第 2 批）：倒数（边框走蚂蚁线、HUD「3 秒后开始」）、录制中 0:12（边框静止、红点、计时、✕、■）、
  /// 放弃上膛（✕ 变红）、整屏（没有边框，可见区底部居中）。HUD 永远深色，不出深色版；-crop 是 HUD 的局部。
  /// 2026-10-12 视觉对齐：选区录制的 HUD 右边线对着录制条的右边线（各张 -crop 右边都留 24 pt：✕、主圆钮离右边一样远）；
  /// record-hud-align / audio-hud-align 把各种形态按真实的摆位上下叠在一张图里，看右边线、✕、主圆钮是不是各在一条竖线上
  /// 从截图历史改标注时的工具栏（第五轮体检 U7）：✕ 左边多一颗「完成」（存回历史、不出图），浅色、深色；
  /// 压在标注遮罩那样的暗底上（假桌面 + HUD.scrim）
  @Test(.enabled(if: directory != nil)) func renderHistoryToolbar() throws {
    let bar = EditorToolbar(mode: .longShot, done: true)
    bar.update(tool: nil, canUndo: true, canRedo: false)
    let size = CGSize(width: bar.frame.width + 48, height: bar.frame.height + 48)
    let container = NSView(frame: CGRect(origin: .zero, size: size))
    container.wantsLayer = true
    container.layer?.contents = try Self.desktop()
    container.layer?.contentsGravity = .resizeAspectFill
    let scrim = CALayer()
    scrim.frame = container.bounds
    scrim.backgroundColor = Style.HUD.scrim.cgColor
    container.layer?.addSublayer(scrim)
    bar.frame.origin = CGPoint(x: 24, y: 24)
    container.addSubview(bar)
    let window = NSWindow(
      contentRect: CGRect(origin: CGPoint(x: -20000, y: -20000), size: size),
      styleMask: [.borderless], backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    window.contentView = container
    defer { window.orderOut(nil) }
    for dark in [false, true] { try shoot(window, "annotate-toolbar-done", dark: dark) }
  }

  /// 第五轮体检第 8 批：延时截图的倒数（录制 HUD 的倒数态，整屏的摆法：可见区底部居中，10 秒、Esc 注册上了）；
  /// 单击窗口截下的样子（WindowShot，图以 shot-window-shadow 开头）：左边是原来的矩形裁切（四角是壁纸），右边是透明圆角 +
  /// 阴影，垫在浅 / 深两种底上看阴影；后面那扇表格窗口被备忘录（另一个 App）挡着一角，那一角换成了窗口自己的画面（-occluded）；
  /// 另存一张原样的透明 PNG（-raw）
  @Test(.enabled(if: directory != nil)) func renderBatch8() throws {
    let out = try #require(Self.directory)
    let desktop = try Self.desktop()
    let bounds = CGRect(x: 0, y: 0, width: 1200, height: 800)
    let visible = bounds.insetBy(dx: 0, dy: 24).offsetBy(dx: 0, dy: -12)
    for dark in [false, true] {
      let root = NSView(frame: bounds)
      root.wantsLayer = true
      root.layer?.contents = desktop
      let hud = RecordingHUD(state: .countdown(10), stopKey: nil, escapes: true)
      hud.removeFromSuperview()
      hud.frame.origin = RecordingHUD.origin(
        size: hud.frame.size, region: bounds, screen: bounds, visible: visible, isFullScreen: true,
        dragged: nil)
      root.addSubview(hud)
      try shoot(
        offscreen(root), "delay-countdown", dark: dark, crop: hud.frame.insetBy(dx: -40, dy: -24)
      ) {
        hud.update(.countdown(7))
      }
      // 26 起 HUD 的玻璃在屏外画成一块白：另存一张只画内容、垫深底的（同工具栏）
      if !dark { try shootContent(hud, "delay-countdown") }
    }
    for (index, name) in [(0, "window-shadow"), (1, "window-shadow-occluded")] {
      let frame = Self.windows[index]
      let pixels = CGRect(
        x: frame.minX * 2, y: (800 - frame.maxY) * 2, width: frame.width * 2,
        height: frame.height * 2)
      let frozen = try #require(desktop.cropping(to: pixels))
      let live = try #require(try Self.desktop(only: index).cropping(to: pixels))
      let capture = RegionSelector.Capture(
        image: frozen, frame: frame, action: .copy, original: frozen)
      // 两扇窗口算两个 App：后面那扇被备忘录挡住的一角换成它自己的画面
      let covered = WindowShot.covered(index, windows: Self.windows, owners: [[1], [2]])
      let shot = try #require(WindowShot.compose(capture, window: live, covered: covered))
      if index == 0 { try write(shot.image, to: "\(out)/shot-\(name)-raw.png") }
      for dark in [false, true] {
        let gap = 60
        let width = frozen.width + shot.image.width + gap * 3
        let height = shot.image.height + gap * 2
        let context = try #require(
          CGContext(
            data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
            space: CGColorSpace(name: CGColorSpace.sRGB)!,
            bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
        context.setFillColor(gray: dark ? 0.16 : 0.93, alpha: 1)
        context.fill(CGRect(x: 0, y: 0, width: width, height: height))
        context.draw(
          frozen,
          in: CGRect(
            x: gap, y: (height - frozen.height) / 2, width: frozen.width, height: frozen.height))
        context.draw(
          shot.image,
          in: CGRect(
            x: gap * 2 + frozen.width, y: gap, width: shot.image.width,
            height: shot.image.height))
        try write(
          try #require(context.makeImage()),
          to: "\(out)/shot-\(name)\(dark ? "-dark" : "").png")
      }
    }
  }

  @Test(.enabled(if: directory != nil)) func renderRecordingHUD() throws {
    let desktop = try Self.desktop()
    let region = CGRect(x: 160, y: 260, width: 640, height: 400)
    let bounds = CGRect(x: 0, y: 0, width: 1200, height: 800)
    let visible = bounds.insetBy(dx: 0, dy: 24).offsetBy(dx: 0, dy: -12)
    // 录制条的开关、录音待录的来源开关读临时偏好域
    let suite = TestDefaults.name("kitty-snapshot")
    let prefs = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    // 第 4 批：声音状态（-sound 两个都开、-system 只开系统声音、-mic-lost 麦克风断开变橙）；原来那四张不录声音，和以前一样
    for (name, state, counting, armed) in [
      ("record-hud-countdown", RecordingHUD.State.countdown(3), true, false),
      ("record-hud", .recording(12), false, false),
      ("record-hud-armed", .recording(12), false, true),
      ("record-hud-full", .recording(12), false, false),
      ("record-hud-sound", .recording(12), false, false),
      ("record-hud-system", .recording(12), false, false),
      ("record-hud-mic-lost", .recording(12), false, false),
      ("record-hud-paused", .recording(12), false, false),
      ("record-hud-gif", .recording(12), false, false),
      ("record-hud-draw", .recording(12), false, false),
      // 最后 10 秒：计时变橙、带上上限（2026-12-30）
      ("record-hud-gif-closing", .recording(52), false, false),
    ] {
      let full = name.hasSuffix("full")
      let root = NSView(frame: bounds)
      root.wantsLayer = true
      root.layer?.contents = desktop
      if !full {
        let border = ScrollBorderView(animates: counting)
        border.frame = region.insetBy(dx: -ScrollBorderView.margin, dy: -ScrollBorderView.margin)
        if counting { border.update(lost: false, marching: true) }
        // issue #48：暂停时边框灰、静止的虚线，HUD 红点换成暂停符号、计时变灰
        if name == "record-hud-paused" { border.setPaused(true) }
        root.addSubview(border)
      }
      let sound = ["record-hud-sound", "record-hud-system", "record-hud-mic-lost"].contains(name)
      let hud = RecordingHUD(
        state: state, stopKey: "⌥R", systemAudio: sound,
        microphone: sound && name != "record-hud-system", gif: name.hasPrefix("record-hud-gif"))
      if armed { try #require(hud.button(for: .discard)).performClick(nil) }
      if name == "record-hud-mic-lost" { hud.microphoneLost(animated: false) }
      if name == "record-hud-paused" { hud.setPaused(true) }
      // 录屏时在画面上画（2026-12-30）：三样工具都露出来，画面上各画了一笔
      if name == "record-hud-draw" {
        hud.setDrawing(.arrow)
        let ink = NSView(frame: region)
        ink.wantsLayer = true
        for (index, tool) in RecordPen.tools.enumerated() {
          let left = CGFloat(40 + index * 200)
          let points = (0..<24).map { step in
            CGPoint(
              x: left + CGFloat(step) * 6, y: 90 + CGFloat(step) * 3 + 22 * sin(CGFloat(step) / 3))
          }
          let mark = RecordPen.mark(tool, style: .init(), scale: 2)
          for layer in mark.layers {
            layer.path = RecordPen.path(tool, through: points, style: .init(), constrained: false)
          }
          ink.layer?.addSublayer(mark.layer)
        }
        root.addSubview(ink)
      }
      hud.removeFromSuperview()  // 从它自己的窗口里拿出来，摆到假桌面上
      hud.frame.origin = RecordingHUD.origin(
        size: hud.frame.size, region: full ? bounds : region, screen: bounds, visible: visible,
        isFullScreen: full, dragged: nil, trailing: hud.trailing)
      root.addSubview(hud)
      // 暂停的那张连选区右下角一起拍（看边框）
      let corner = CGRect(x: region.maxX - 160, y: region.minY - 16, width: 176, height: 120)
      try shoot(
        offscreen(root), name,
        crop: (name == "record-hud-paused"
          ? hud.frame.union(corner)
          : name == "record-hud-draw" ? hud.frame.union(region) : hud.frame)
          .insetBy(dx: -24, dy: -24))
      // 26 起 HUD 的玻璃屏外画成一块白：录制态、暂停态（issue #48 加了 ⏸）另拍一张只有内容的
      if ["record-hud", "record-hud-paused", "record-hud-sound", "record-hud-draw"].contains(name)
        || name.hasPrefix("record-hud-gif")
      {
        try shootContent(hud, name)
      }
    }

    // 右边线对齐：从上到下是录制条（toolbarPlacement）、倒数（栏收在 ✕ 后面，比右边线短一个圆钮）、录制态（不带 / 带声音
    // 图标）、录了一小时多的（计时多三位），HUD 各按 origin 算 x，再往下错开摆：✕ 在同一列
    do {
      let root = NSView(frame: bounds)
      root.wantsLayer = true
      root.layer?.contents = desktop
      let bar = RecordBar(defaults: prefs)
      bar.frame.origin =
        SelectionView.toolbarPlacement(
          size: bar.frame.size, selection: region, in: bounds, tray: 0
        ).origin
      root.addSubview(bar)
      var frames = [bar.frame]
      let rows: [(RecordingHUD.State, Bool)] = [
        (.countdown(3), true), (.recording(12), false), (.recording(12), true),
        (.recording(3725), true),
      ]
      for (index, (state, sound)) in rows.enumerated() {
        let hud = RecordingHUD(state: state, stopKey: "⌥R", systemAudio: sound, microphone: sound)
        hud.removeFromSuperview()
        hud.frame.origin = RecordingHUD.origin(
          size: hud.frame.size, region: region, screen: bounds, visible: visible,
          isFullScreen: false, dragged: nil, trailing: hud.trailing)
        hud.frame.origin.y -= CGFloat(index + 1) * 48
        root.addSubview(hud)
        frames.append(hud.frame)
      }
      try shoot(
        offscreen(root), "record-hud-align",
        crop: frames.dropFirst().reduce(frames[0]) { $0.union($1) }.insetBy(dx: -24, dy: -24))
    }

    // 录音 HUD（录音第 5 批）：整屏的摆法（可见区底部居中、离底 24），[● 0:42][电平] ｜ [⏸] ｜ [✕][■]；
    // 录制中（说话的电平）、暂停（暂停符号、计时和电平变灰）、没听到声音（橙字）、最新一根超过 −1 dB（橙）；
    // 录音第 6 批：「两者」录着时麦克风断开（橙字「麦克风断开了」）。录系统声音那张（⏸ 原位置灰）issue #48 起去掉：三种来源都能暂停
    let speech = (0..<24).map { index -> Float in -38 + 16 * sin(Float(index) * 0.9) }
    for (name, levels, paused, silent) in [
      ("audio-hud", speech, false, false), ("audio-hud-paused", speech, true, false),
      ("audio-hud-silent", [Float](repeating: -120, count: 24), false, true),
      ("audio-hud-loud", speech.dropLast() + [-0.4], false, false),
      ("audio-hud-mic-lost", speech, false, false),
    ] {
      let root = NSView(frame: bounds)
      root.wantsLayer = true
      root.layer?.contents = desktop
      let hud = RecordingHUD(state: .recording(42), stopKey: nil, medium: .audio)
      hud.updateMeter(levels)
      if paused { hud.setPaused(true) }
      if silent { hud.setSilent(true) }
      if name == "audio-hud-mic-lost" { hud.microphoneLost(animated: false) }
      hud.removeFromSuperview()
      hud.frame.origin = RecordingHUD.origin(
        size: hud.frame.size, region: bounds, screen: bounds, visible: visible,
        isFullScreen: true, dragged: nil)
      root.addSubview(hud)
      try shoot(offscreen(root), name, crop: hud.frame.insetBy(dx: -24, dy: -24))
    }

    // 录音控制条的待录态（手测反馈第 3 批）：[系统声音][麦克风] ｜ [✕][●]，同一个位置；来源读临时偏好域——只开麦克风
    // （默认）、两者、只开系统声音；-starting 是按了开始、还没录起来（开关和 ● 置灰，✕ 不灰）
    for (name, source, starting) in [
      ("audio-hud-ready", AudioRecorder.Source.microphone, false),
      ("audio-hud-ready-both", .both, false), ("audio-hud-ready-system", .system, false),
      ("audio-hud-ready-starting", .both, true),
    ] {
      prefs.set(source.rawValue, forKey: Prefs.audioRecordSource)
      let root = NSView(frame: bounds)
      root.wantsLayer = true
      root.layer?.contents = desktop
      let hud = RecordingHUD(state: .ready, stopKey: nil, medium: .audio, defaults: prefs)
      if starting { hud.setStarting() }
      hud.removeFromSuperview()
      hud.frame.origin = RecordingHUD.origin(
        size: hud.frame.size, region: bounds, screen: bounds, visible: visible,
        isFullScreen: true, dragged: nil)
      root.addSubview(hud)
      try shoot(offscreen(root), name, crop: hud.frame.insetBy(dx: -24, dy: -24))
      hud.close()
    }

    // 录音的右边线对齐：最下面是待录（可见区底部居中），往上是从它原地换成的录制态、出了「没听到声音」的、录了一小时多的
    // ——右边线不动（RecordingHUD.x），条往左长
    do {
      prefs.set(AudioRecorder.Source.microphone.rawValue, forKey: Prefs.audioRecordSource)
      let root = NSView(frame: bounds)
      root.wantsLayer = true
      root.layer?.contents = desktop
      let ready = RecordingHUD(state: .ready, stopKey: nil, medium: .audio, defaults: prefs)
      ready.removeFromSuperview()
      ready.frame.origin = RecordingHUD.origin(
        size: ready.frame.size, region: bounds, screen: bounds, visible: visible,
        isFullScreen: true, dragged: nil)
      root.addSubview(ready)
      var frames = [ready.frame]
      for (index, (seconds, silent)) in [(42, false), (3, true), (3725, false)].enumerated() {
        let hud = RecordingHUD(state: .recording(seconds), stopKey: nil, medium: .audio)
        hud.updateMeter(silent ? [Float](repeating: -120, count: 24) : speech)
        if silent { hud.setSilent(true) }
        hud.removeFromSuperview()
        hud.frame.origin = CGPoint(
          x: RecordingHUD.x(width: hud.frame.width, maxX: ready.frame.maxX, in: visible),
          y: ready.frame.minY + CGFloat(index + 1) * 48)
        root.addSubview(hud)
        frames.append(hud.frame)
      }
      try shoot(
        offscreen(root), "audio-hud-align",
        crop: frames.dropFirst().reduce(frames[0]) { $0.union($1) }.insetBy(dx: -24, dy: -24))
      ready.close()
    }
  }

  /// 录屏叠加摄像头（2026-12-19，RecordCamera）：框选调整时录制条（摄像头关 / 开）和跟着选区右下角的小窗（占位：不开摄像头）、
  /// 小窗三档、悬停时下面的控件（[小][中][大] ｜ [✕]，当前中号染强调色）、录制 HUD 带摄像头开关（关 / 开）。
  /// 只出 shot-record-camera- 开头的几张：-only-testing:'KittyToolsTests/ScreenshotSnapshotTests/renderRecordCamera()'
  @Test(.enabled(if: directory != nil)) func renderRecordCamera() throws {
    let desktop = try Self.desktop()
    let bounds = CGRect(x: 0, y: 0, width: 1200, height: 800)
    let visible = bounds.insetBy(dx: 0, dy: 24).offsetBy(dx: 0, dy: -12)
    let region = CGRect(x: 160, y: 260, width: 640, height: 400)
    let suite = TestDefaults.name("kitty-snapshot-camera")
    let prefs = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    func desk() -> NSView {
      let root = NSView(frame: bounds)
      root.wantsLayer = true
      root.layer?.contents = desktop
      return root
    }
    func bubble(_ frame: CGRect) -> CameraBubble {
      let view = CameraBubble(frame: frame)
      view.layoutSubtreeIfNeeded()
      return view
    }
    // 框选调整：选区边框（录制中那种静止的）+ 录制条，开着摄像头时选区右下角一个中号小窗
    for (name, on) in [("record-camera-bar-off", false), ("record-camera-bar-on", true)] {
      prefs.set(on, forKey: Prefs.screenRecordCamera)
      let root = desk()
      let border = ScrollBorderView(animates: false)
      border.frame = region.insetBy(dx: -ScrollBorderView.margin, dy: -ScrollBorderView.margin)
      root.addSubview(border)
      let bar = RecordBar(defaults: prefs)
      bar.frame.origin =
        SelectionView.toolbarPlacement(
          size: bar.frame.size, selection: region, in: bounds, tray: 0
        ).origin
      root.addSubview(bar)
      var crop = region.union(bar.frame)
      if on {
        let frame = RecordCamera.defaultFrame(
          diameter: RecordCamera.Size.medium.diameter, region: region, visible: visible)
        root.addSubview(bubble(frame))
        crop = crop.union(frame)
      }
      try shoot(offscreen(root), name, crop: crop.insetBy(dx: -24, dy: -24))
      try shootContent(bar, name)
    }
    // 整屏框选、程序坞藏着：录制条进了屏幕底部右边，小窗抬到录制条上面（avoid）
    do {
      prefs.set(true, forKey: Prefs.screenRecordCamera)
      let root = desk()
      let bar = RecordBar(defaults: prefs)
      bar.frame.origin =
        SelectionView.toolbarPlacement(
          size: bar.frame.size, selection: bounds, in: bounds, tray: 0, alignRight: true
        ).origin
      root.addSubview(bar)
      let frame = RecordCamera.defaultFrame(
        diameter: RecordCamera.Size.medium.diameter, region: bounds,
        visible: bounds.insetBy(dx: 0, dy: 12).offsetBy(dx: 0, dy: -12), avoid: [bar.frame])
      root.addSubview(bubble(frame))
      try shoot(
        offscreen(root), "record-camera-bar-fullscreen",
        crop: frame.union(bar.frame).insetBy(dx: -24, dy: -24))
    }
    // 三档并排（小、中、大），最右边那个下面挂着悬停控件
    do {
      let root = desk()
      var x: CGFloat = 120
      var frames: [CGRect] = []
      for size in RecordCamera.Size.allCases {
        let frame = CGRect(x: x, y: 300, width: size.diameter, height: size.diameter)
        root.addSubview(bubble(frame))
        frames.append(frame)
        x = frame.maxX + 60
      }
      let controls = CameraControls()
      controls.select(.medium)
      let large = frames[2]
      controls.frame.origin = RecordCamera.controlsOrigin(
        size: controls.frame.size, bubble: large, screen: bounds)
      root.addSubview(controls)
      frames.append(controls.frame)
      try shoot(
        offscreen(root), "record-camera-sizes",
        crop: frames.dropFirst().reduce(frames[0]) { $0.union($1) }.insetBy(dx: -24, dy: -24))
      try shootContent(controls, "record-camera-controls")
    }
    // 录制 HUD：⏸ 前面的摄像头开关（关 / 开），带声音图标
    for (name, on) in [("record-camera-hud-off", false), ("record-camera-hud-on", true)] {
      let root = desk()
      let hud = RecordingHUD(
        state: .recording(12), stopKey: "⌥R", systemAudio: true, microphone: true, camera: on)
      hud.removeFromSuperview()
      hud.frame.origin = RecordingHUD.origin(
        size: hud.frame.size, region: region, screen: bounds, visible: visible,
        isFullScreen: false, dragged: nil, trailing: hud.trailing)
      root.addSubview(hud)
      try shoot(offscreen(root), name, crop: hud.frame.insetBy(dx: -24, dy: -24))
      try shootContent(hud, name)
    }
  }

  /// 第七轮体检 N8：录音 HUD 计时下面写这一次用的麦克风（假设备名）——录制中、名字很长（尾部截断）、暂停、没听到声音、
  /// 「两者」麦克风断开、只录系统声音（没有那一行）；-align 是待录条（名字只在麦克风钮的悬停提示里）原地换成带名字的录制态，
  /// 右边线不动。图名 shot-record-mic-…（26 起玻璃屏外画成一块白，另有一张 -content 只画内容）
  @Test(.enabled(if: directory != nil)) func renderMicrophoneName() throws {
    let desktop = try Self.desktop()
    let bounds = CGRect(x: 0, y: 0, width: 1200, height: 800)
    let visible = bounds.insetBy(dx: 0, dy: 24).offsetBy(dx: 0, dy: -12)
    let speech = (0..<24).map { index -> Float in -38 + 16 * sin(Float(index) * 0.9) }
    let suite = TestDefaults.name("kitty-snapshot")
    let prefs = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    // (图名, 麦克风, 暂停, 没听到声音, 「两者」麦克风断开)
    let cases: [(String, String?, Bool, Bool, Bool)] = [
      ("record-mic-hud", "MacBook Pro 麦克风", false, false, false),
      ("record-mic-hud-usb", "Blue Yeti Stereo Microphone (USB Audio CODEC)", false, false, false),
      ("record-mic-hud-paused", "MacBook Pro 麦克风", true, false, false),
      ("record-mic-hud-silent", "AirPods Pro", false, true, false),
      ("record-mic-hud-lost", "外置麦克风", false, false, true),
      ("record-mic-hud-system", nil, false, false, false),
    ]
    for (name, microphone, paused, silent, lost) in cases {
      let root = NSView(frame: bounds)
      root.wantsLayer = true
      root.layer?.contents = desktop
      let hud = RecordingHUD(state: .recording(42), stopKey: nil, medium: .audio)
      hud.setMicrophone(microphone)
      hud.updateMeter(silent ? [Float](repeating: -120, count: 24) : speech)
      if paused { hud.setPaused(true) }
      if silent { hud.setSilent(true) }
      if lost { hud.microphoneLost(animated: false) }
      hud.removeFromSuperview()
      hud.frame.origin = RecordingHUD.origin(
        size: hud.frame.size, region: bounds, screen: bounds, visible: visible,
        isFullScreen: true, dragged: nil)
      root.addSubview(hud)
      try shoot(offscreen(root), name, crop: hud.frame.insetBy(dx: -24, dy: -24))
      try shootContent(hud, name)
    }
    // 待录 → 录制（带名字）：右边线不动、往左长
    prefs.set(AudioRecorder.Source.microphone.rawValue, forKey: Prefs.audioRecordSource)
    let root = NSView(frame: bounds)
    root.wantsLayer = true
    root.layer?.contents = desktop
    let ready = RecordingHUD(state: .ready, stopKey: nil, medium: .audio, defaults: prefs)
    ready.removeFromSuperview()
    ready.frame.origin = RecordingHUD.origin(
      size: ready.frame.size, region: bounds, screen: bounds, visible: visible,
      isFullScreen: true, dragged: nil)
    root.addSubview(ready)
    let recording = RecordingHUD(state: .recording(3), stopKey: nil, medium: .audio)
    recording.setMicrophone("MacBook Pro 麦克风")
    recording.updateMeter(speech)
    recording.removeFromSuperview()
    recording.frame.origin = CGPoint(
      x: RecordingHUD.x(width: recording.frame.width, maxX: ready.frame.maxX, in: visible),
      y: ready.frame.minY + 48)
    root.addSubview(recording)
    try shoot(
      offscreen(root), "record-mic-align",
      crop: ready.frame.union(recording.frame).insetBy(dx: -24, dy: -24))
    try shootContent(ready, "record-mic-ready")
    try shootContent(recording, "record-mic-align-recording")
    ready.close()
  }

  /// 录屏的点按圈（手测反馈第 1 批，InputOverlay）：上排左键按下（实心圆盘）、下排右键按下（空心环），三栏底色是白、
  /// 近黑、强调色本身（最不利：圈的强调色融进底里，只剩白描边和阴影）；默认强调色、石墨（最暗）、黄色（最亮）各一张。
  /// -desktop 是压在假桌面上的样子：左键点在备忘录的字上、右键点在壁纸上、再一个左键点在表格的粉色柱子上。
  /// 都用不带动画的入口摆到按住的终态（render(in:) 画的也是模型值，拍不到过渡的半截）
  @Test(.enabled(if: directory != nil)) func renderInputOverlay() throws {
    /// 覆盖层的内容视图从它自己的窗口里拿出来（窗口不显示），摆到 frame 上；frame 也是它的窗口位置，全局坐标就是 root 的坐标
    func overlay(on root: NSView, frame: CGRect) throws -> InputOverlay {
      let overlay = InputOverlay(frame: frame)
      let view = try #require(overlay.panel.contentView)
      overlay.panel.contentView = nil
      view.frame = frame
      root.addSubview(view)
      return overlay
    }
    let savedAccent = Accent.shared.choice
    defer { Accent.shared.select(savedAccent, persists: false) }
    for (accent, suffix) in [
      (AccentChoice?.none, ""), (.graphite, "-graphite"), (.yellow, "-yellow"),
    ] {
      if let accent { Accent.shared.select(accent, persists: false) }
      let root = NSView(frame: CGRect(x: 0, y: 0, width: 600, height: 240))
      root.wantsLayer = true
      let grounds = [NSColor.white, NSColor(white: 0.11, alpha: 1), Style.Shot.accent]
      var overlays: [InputOverlay] = []
      for (index, color) in grounds.enumerated() {
        let column = CGRect(x: CGFloat(index) * 200, y: 0, width: 200, height: 240)
        let ground = NSView(frame: column)
        ground.wantsLayer = true
        ground.layer?.backgroundColor = color.cgColor
        root.addSubview(ground)
        let made = try overlay(on: root, frame: column)
        made.press(0, at: CGPoint(x: column.midX, y: 180), animated: false)
        made.press(1, at: CGPoint(x: column.midX, y: 60), animated: false)
        overlays.append(made)
      }
      try shoot(offscreen(root), "record-clicks" + suffix)
      for overlay in overlays { overlay.close() }
    }
    Accent.shared.select(savedAccent, persists: false)

    let bounds = CGRect(x: 0, y: 0, width: 1200, height: 800)
    let root = NSView(frame: bounds)
    root.wantsLayer = true
    root.layer?.contents = try Self.desktop()
    let made = try overlay(on: root, frame: bounds)
    made.press(0, at: CGPoint(x: 300, y: 620), animated: false)
    made.press(1, at: CGPoint(x: 700, y: 640), animated: false)
    // 同一个键同时只有一个圈：第二个左键用另一块覆盖层摆
    let second = try overlay(on: root, frame: bounds)
    second.press(0, at: CGPoint(x: 905, y: 225), animated: false)
    try shoot(
      offscreen(root), "record-clicks-desktop",
      crop: CGRect(x: 140, y: 120, width: 960, height: 580)
    )
    made.close()
    second.close()
  }

  /// 录屏的按键胶囊（手测反馈第 2 批，InputOverlay）：
  /// - keys-full：整屏录制，胶囊在可见区底边上方 88 pt，下面是录制 HUD（HUD 不进画面，在屏幕上不能和胶囊叠着）；短的 ⌘C；
  /// - keys-repeat：录备忘录那个窗口，几个记号 + 按住不放的 ×n（次要文字色、小一号）；压在字上（底不透明，不透字）；
  /// - keys-overflow：选区录制，敲了一长串：放不下的从左边丢，胶囊不超过选区宽减两边各 16，离选区底边 32；
  /// - keys-small：小选区（200 × 64，录屏的下限）：胶囊夹进选区里；
  /// - keys-narrow：很窄的选区（64 宽）：一个记号就比胶囊放得下的宽，字等比缩小、留在胶囊里。
  /// 都走不带动画的入口（终态）；-crop 是胶囊附近的局部
  @Test(.enabled(if: directory != nil)) func renderKeys() throws {
    let bounds = CGRect(x: 0, y: 0, width: 1200, height: 800)
    let visible = bounds.insetBy(dx: 0, dy: 24).offsetBy(dx: 0, dy: -12)
    let desktop = try Self.desktop()
    /// 假桌面 + 被录区域的边框（整屏没有）+ 录制 HUD + 开着显示按键的覆盖层（内容视图拿出来摆到 region 上）
    func stage(_ region: CGRect, full: Bool) throws -> (NSView, InputOverlay, RecordingHUD) {
      let root = NSView(frame: bounds)
      root.wantsLayer = true
      root.layer?.contents = desktop
      if !full {
        let border = ScrollBorderView(animates: false)
        border.frame = region.insetBy(dx: -ScrollBorderView.margin, dy: -ScrollBorderView.margin)
        root.addSubview(border)
      }
      let hud = RecordingHUD(state: .recording(12), stopKey: "⌥R", systemAudio: true)
      hud.removeFromSuperview()
      hud.frame.origin = RecordingHUD.origin(
        size: hud.frame.size, region: region, screen: bounds, visible: visible, isFullScreen: full,
        dragged: nil)
      root.addSubview(hud)
      let overlay = InputOverlay(
        frame: region,
        keysBottom: InputOverlay.keysBottom(
          region: region, screen: bounds, visible: visible, isFullScreen: full))
      let view = try #require(overlay.panel.contentView)
      overlay.panel.contentView = nil
      view.frame = region
      root.addSubview(view)
      return (root, overlay, hud)
    }
    /// 胶囊（视图坐标）连同 HUD 的外框，外扩一圈
    func around(_ overlay: InputOverlay, _ region: CGRect, _ hud: RecordingHUD) throws -> CGRect {
      try #require(overlay.keysBarFrame).offsetBy(dx: region.minX, dy: region.minY)
        .union(hud.frame).insetBy(dx: -60, dy: -30)
    }

    var (root, overlay, hud) = try stage(bounds, full: true)
    overlay.showKey("⌘C", animated: false)
    try shoot(offscreen(root), "record-keys-full", crop: try around(overlay, bounds, hud))
    overlay.close()

    // 录备忘录那个窗口：胶囊压在最下面两行字上
    (root, overlay, hud) = try stage(Self.windows[0], full: false)
    for name in ["⌘A", "⌘C", "⇧A", "空格", "↩"] { overlay.showKey(name, animated: false) }
    overlay.showKey("⌫", animated: false)
    for _ in 0..<11 { overlay.showKey("⌫", isRepeat: true, animated: false) }
    try shoot(
      offscreen(root), "record-keys-repeat", crop: try around(overlay, Self.windows[0], hud))
    overlay.close()

    let region = CGRect(x: 160, y: 260, width: 480, height: 400)
    (root, overlay, hud) = try stage(region, full: false)
    for letter in "THE QUICK BROWN FOX JUMPS OVER" {
      overlay.showKey(letter == " " ? "空格" : String(letter), animated: false)
    }
    overlay.showKey("⌘S", animated: false)
    try shoot(
      offscreen(root), "record-keys-overflow",
      crop: region.union(hud.frame).insetBy(dx: -30, dy: -30))
    overlay.close()

    let small = CGRect(x: 700, y: 560, width: 200, height: 64)
    (root, overlay, hud) = try stage(small, full: false)
    for name in ["⌃⌥⇧⌘K", "⌘V", "⌘V"] { overlay.showKey(name, animated: false) }
    try shoot(
      offscreen(root), "record-keys-small", crop: small.union(hud.frame).insetBy(dx: -40, dy: -30))
    overlay.close()

    let narrow = CGRect(x: 760, y: 500, width: 64, height: 160)
    (root, overlay, hud) = try stage(narrow, full: false)
    overlay.showKey("⇧A", animated: false)
    try shoot(
      offscreen(root), "record-keys-narrow",
      crop: narrow.union(hud.frame).insetBy(dx: -40, dy: -30))
    overlay.close()
  }

  // MARK: 摆状态

  /// 10 种标注摆在假桌面上：荧光笔压在第一行字上、马赛克像素 / 模糊各压一段表格、文字三种样式、三个序号、聚光灯照着色块
  private static func allAnnotations(spotlight: Bool) -> [Annotation] {
    var list = [
      Annotation(
        shape: .highlighter(from: CGPoint(x: 160, y: 621), to: CGPoint(x: 430, y: 621)),
        style: .init(color: .yellow)),
      Annotation(shape: .rectangle(CGRect(x: 152, y: 530, width: 262, height: 34))),
      Annotation(
        shape: .rectangle(CGRect(x: 160, y: 400, width: 150, height: 50)),
        style: .init(color: .pink, option: 1)),
      Annotation(
        shape: .ellipse(CGRect(x: 610, y: 400, width: 170, height: 70)),
        style: .init(color: .green, weight: .small)),
      Annotation(
        shape: .arrow(from: CGPoint(x: 470, y: 250), to: CGPoint(x: 600, y: 360)),
        style: .init(color: .blue, weight: .large)),
      Annotation(
        shape: .line(from: CGPoint(x: 160, y: 300), to: CGPoint(x: 420, y: 300)),
        style: .init(color: .orange)),
      Annotation(
        shape: .pen(
          stride(from: 0.0, through: 1, by: 0.05).map {
            CGPoint(x: 170 + 240 * $0, y: 230 + 26 * sin($0 * .pi * 4))
          }), style: .init(color: .black, weight: .small)),
      Annotation(shape: .mosaic(CGRect(x: 540, y: 300, width: 250, height: 56))),
      Annotation(
        shape: .mosaic(CGRect(x: 540, y: 200, width: 250, height: 56)), style: .init(option: 1)),
      Annotation(shape: .text("看这里", origin: CGPoint(x: 640, y: 716))),
      Annotation(
        shape: .text("描边文字", origin: CGPoint(x: 820, y: 716)),
        style: .init(color: .white, weight: .medium, option: 1)),
      Annotation(
        shape: .text("底色 Plate", origin: CGPoint(x: 150, y: 716)),
        style: .init(color: .yellow, weight: .medium, option: 2)),
    ]
    for (index, weight) in Annotation.Weight.allCases.enumerated() {
      let center = CGPoint(x: 460 + CGFloat(index) * 50, y: 650)
      list.append(
        Annotation(
          shape: .counter(index + 1, center: center), style: .init(color: .pink, weight: weight)))
    }
    if spotlight {
      list.append(Annotation(shape: .spotlight(CGRect(x: 850, y: 190, width: 200, height: 170))))
    }
    return list
  }

  /// 弯箭头 / 弯直线一组（选区 (120, 150, 960 × 580) 里）：左列细 / 中 / 粗各一条弯的 + 一条同样式直的，右边偏向一端、
  /// U 形、压在表格上的白色和黄色
  private static func curved(_ tool: Annotation.Tool) -> [Annotation] {
    func item(_ from: CGPoint, _ to: CGPoint, _ bend: CGVector, _ style: Annotation.Style)
      -> Annotation
    {
      Annotation(shape: .bendable(tool, from: from, to: to, bend: bend), style: style)
    }
    return [
      item(
        CGPoint(x: 160, y: 180), CGPoint(x: 380, y: 190), CGVector(dx: 0, dy: 0.15),
        .init(color: .pink, weight: .small)),
      item(
        CGPoint(x: 160, y: 300), CGPoint(x: 380, y: 300), CGVector(dx: 0, dy: -0.2),
        .init(color: .red, weight: .medium)),
      item(CGPoint(x: 160, y: 350), CGPoint(x: 380, y: 350), .zero, .init(color: .red)),
      item(
        CGPoint(x: 420, y: 170), CGPoint(x: 470, y: 420), CGVector(dx: 0, dy: 0.25),
        .init(color: .blue, weight: .large)),
      item(
        CGPoint(x: 520, y: 170), CGPoint(x: 570, y: 420), .zero,
        .init(color: .blue, weight: .large)),
      item(
        CGPoint(x: 160, y: 560), CGPoint(x: 420, y: 700), CGVector(dx: 0.25, dy: -0.25),
        .init(color: .green, weight: .medium)),
      item(
        CGPoint(x: 640, y: 660), CGPoint(x: 540, y: 660), CGVector(dx: 0, dy: 1.1),
        .init(color: .orange, weight: .large)),
      item(
        CGPoint(x: 760, y: 300), CGPoint(x: 1040, y: 480), CGVector(dx: -0.15, dy: -0.3),
        .init(color: .white, weight: .large)),
      item(
        CGPoint(x: 1050, y: 680), CGPoint(x: 780, y: 600), CGVector(dx: 0, dy: 0.45),
        .init(color: .yellow, weight: .medium)),
      item(
        CGPoint(x: 660, y: 720), CGPoint(x: 900, y: 725), CGVector(dx: 0, dy: -0.2),
        .init(color: .black, weight: .small)),
    ]
  }

  /// 弯到头的箭头 / 直线（选区 (120, 150, 960 × 580) 里）：左列三档粗细的手柄拖过尖端、离弦不远（尖端带钩）+ 拖过尾端；
  /// 右边拖过尖端很远（J 形，一白一橙）、斜弦上的钩、弦 30 的深 U、弯过后被拖到弦 10 的粗 / 细（箭头头缩短）；
  /// 横贯选区的一条弦 900、手柄拖过尖端 20 点、离弦 4.5 点（长弦上很短的钩）
  private static func extreme(_ tool: Annotation.Tool) -> [Annotation] {
    func stored(_ from: CGPoint, _ to: CGPoint, _ bend: CGVector, _ style: Annotation.Style)
      -> Annotation
    {
      Annotation(shape: .bendable(tool, from: from, to: to, bend: bend), style: style)
    }
    func dragged(_ from: CGPoint, _ to: CGPoint, _ handle: CGPoint, _ style: Annotation.Style)
      -> Annotation
    {
      stored(
        from, to, Annotation.curveBend(from: from, to: to, through: handle, constrained: false),
        style)
    }
    return [
      dragged(
        CGPoint(x: 160, y: 700), CGPoint(x: 400, y: 700), CGPoint(x: 420, y: 712),
        .init(color: .pink, weight: .small)),
      dragged(
        CGPoint(x: 160, y: 620), CGPoint(x: 400, y: 620), CGPoint(x: 420, y: 638),
        .init(color: .red, weight: .medium)),
      dragged(
        CGPoint(x: 160, y: 530), CGPoint(x: 400, y: 530), CGPoint(x: 420, y: 555),
        .init(color: .blue, weight: .large)),
      dragged(
        CGPoint(x: 160, y: 420), CGPoint(x: 400, y: 420), CGPoint(x: 60, y: 410),
        .init(color: .green, weight: .medium)),
      dragged(
        CGPoint(x: 480, y: 520), CGPoint(x: 720, y: 520), CGPoint(x: 820, y: 660),
        .init(color: .orange, weight: .large)),
      dragged(
        CGPoint(x: 720, y: 330), CGPoint(x: 480, y: 330), CGPoint(x: 400, y: 250),
        .init(color: .white, weight: .large)),
      dragged(
        CGPoint(x: 800, y: 700), CGPoint(x: 1040, y: 600), CGPoint(x: 1080, y: 600),
        .init(color: .green, weight: .large)),
      stored(
        CGPoint(x: 820, y: 250), CGPoint(x: 850, y: 250), CGVector(dx: 0, dy: 5),
        .init(color: .yellow, weight: .medium)),
      stored(
        CGPoint(x: 950, y: 300), CGPoint(x: 960, y: 300), CGVector(dx: 0, dy: 1.8),
        .init(color: .red, weight: .large)),
      stored(
        CGPoint(x: 1010, y: 300), CGPoint(x: 1020, y: 300), CGVector(dx: 0, dy: 2),
        .init(color: .black, weight: .small)),
      dragged(
        CGPoint(x: 140, y: 175), CGPoint(x: 1040, y: 175), CGPoint(x: 1060, y: 179.5),
        .init(color: .red, weight: .large)),
    ]
  }

  /// view 底下所有的子视图（深度优先）
  static func descendants(of view: NSView) -> [NSView] {
    view.subviews.flatMap { [$0] + descendants(of: $0) }
  }

  /// 工具栏 + 样式托盘（+ 开着的菜单）外扩 24
  private func barsFrame(_ h: Harness) -> CGRect {
    let bars = h.view.subviews.filter {
      ($0 is EditorToolbar || $0 is StyleBar || $0 is HUDMenu) && !$0.isHidden
    }
    return bars.map(\.frame).reduce(CGRect.null) { $0.union($1) }.insetBy(dx: -24, dy: -24)
  }

  /// 假桌面（1200 × 800 点 @2x）：渐变壁纸、菜单栏，后面一个表格窗口（行、色块），前面一个备忘录窗口（多语种文字）。
  /// only：只画这一扇窗口（透明底、不带阴影，当「单独截的那扇窗口」用，第五轮体检 N1）
  static func desktop(only: Int? = nil) throws -> CGImage {
    let bitmap = try #require(
      NSBitmapImageRep(
        bitmapDataPlanes: nil, pixelsWide: 2400, pixelsHigh: 1600, bitsPerSample: 8,
        samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB,
        bytesPerRow: 0, bitsPerPixel: 0))
    bitmap.size = NSSize(width: 1200, height: 800)  // 按点画，像素是 2 倍
    NSGraphicsContext.saveGraphicsState()
    defer { NSGraphicsContext.restoreGraphicsState() }
    NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: bitmap)
    func text(_ string: String, _ x: CGFloat, _ y: CGFloat, size: CGFloat, color: NSColor = .black)
    {
      NSAttributedString(
        string: string,
        attributes: [.font: NSFont.systemFont(ofSize: size), .foregroundColor: color]
      ).draw(at: NSPoint(x: x, y: y))
    }
    if only != nil {
      NSColor.clear.set()
      NSRect(x: 0, y: 0, width: 1200, height: 800).fill(using: .copy)
    } else {
      NSGradient(
        starting: NSColor(srgbRed: 0.24, green: 0.19, blue: 0.50, alpha: 1),
        ending: NSColor(srgbRed: 0.10, green: 0.56, blue: 0.58, alpha: 1))?
        .draw(in: NSRect(x: 0, y: 0, width: 1200, height: 800), angle: -30)
      NSColor.white.withAlphaComponent(0.8).setFill()
      NSRect(x: 0, y: 776, width: 1200, height: 24).fill()
      text("Finder    文件    编辑    显示    前往    窗口", 16, 780, size: 13)
    }
    for (index, frame) in windows.enumerated().reversed() where only == nil || only == index {
      let shadow = NSShadow()
      shadow.shadowColor = .black.withAlphaComponent(only == nil ? 0.35 : 0)
      shadow.shadowBlurRadius = 20
      shadow.shadowOffset = NSSize(width: 0, height: -8)
      NSGraphicsContext.saveGraphicsState()
      shadow.set()
      NSColor(white: index == 0 ? 1 : 0.97, alpha: 1).setFill()
      NSBezierPath(roundedRect: frame, xRadius: 10, yRadius: 10).fill()
      NSGraphicsContext.restoreGraphicsState()
      NSColor(white: 0.93, alpha: 1).setFill()
      NSRect(x: frame.minX, y: frame.maxY - 28, width: frame.width, height: 18).fill()
      NSBezierPath(
        roundedRect: NSRect(x: frame.minX, y: frame.maxY - 28, width: frame.width, height: 28),
        xRadius: 10, yRadius: 10
      ).fill()
      for (dot, color) in [NSColor.systemRed, .systemYellow, .systemGreen].enumerated() {
        color.setFill()
        NSBezierPath(
          ovalIn: NSRect(
            x: frame.minX + 12 + CGFloat(dot) * 20, y: frame.maxY - 20, width: 12, height: 12)
        ).fill()
      }
      text(index == 0 ? "备忘录" : "季度数据.numbers", frame.midX - 30, frame.maxY - 22, size: 13)
    }
    // 前面的备忘录：一行一种文字
    let notes = [
      "The quick brown fox jumps over", "敏捷的棕色狐狸跳过了懒狗", "Hello World  #FF4D7E", "日本語のテキスト",
      "Привет мир", "한국어 텍스트", "第七行：截图自检",
    ]
    for (index, line) in notes.enumerated() where only == nil || only == 0 {
      text(line, 160, 610 - CGFloat(index) * 34, size: 18)
    }
    // 后面的表格：斑马纹行（前面的窗口盖住左上角）+ 一组色块
    let table = windows[1]
    for row in 0..<9 where only == nil || only == 1 {
      let y = table.maxY - 60 - CGFloat(row) * 38
      if row % 2 == 0 {
        NSColor(white: 0.92, alpha: 1).setFill()
        NSRect(x: table.minX + 90, y: y - 8, width: 280, height: 34).fill()
      }
      text("Q\(row % 4 + 1)   ¥\(1200 + row * 317)   +\(row * 3)%", table.minX + 100, y, size: 16)
    }
    for (index, color) in [NSColor.systemPink, .systemOrange, .systemTeal, .systemIndigo]
      .enumerated() where only == nil || only == 1
    {
      color.setFill()
      let height = CGFloat([150, 90, 200, 120][index])
      NSBezierPath(
        roundedRect: NSRect(
          x: table.maxX - 190 + CGFloat(index) * 42, y: table.minY + 30, width: 30, height: height),
        xRadius: 4, yRadius: 4
      ).fill()
    }
    return try #require(bitmap.cgImage)
  }

  // MARK: 渲染

  private func offscreen(_ view: NSView) -> NSWindow {
    let window = NSWindow(
      contentRect: NSRect(origin: NSPoint(x: -20000, y: -20000), size: view.frame.size),
      styleMask: [.borderless], backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    view.wantsLayer = true
    window.contentView = view
    return window
  }

  /// 只画栏里的内容（按钮、字），垫一块 HUD 深底：macOS 26 起样式托盘、HUD 菜单单独的玻璃在屏外画成一块白，
  /// 看不到里面排成什么样（工具栏两段在玻璃容器里，不受影响）。要在 shoot 之后调（窗口显示过，图层才有内容）
  private func shootContent(_ bar: HUDBar, _ name: String) throws {
    let out = try #require(Self.directory)
    let size = bar.bounds.size
    let scale: CGFloat = 2
    let bitmap = try #require(
      NSBitmapImageRep(
        bitmapDataPlanes: nil, pixelsWide: Int(size.width * scale),
        pixelsHigh: Int(size.height * scale), bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true,
        isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0))
    let context = try #require(NSGraphicsContext(bitmapImageRep: bitmap)).cgContext
    context.scaleBy(x: scale, y: scale)
    context.setFillColor(gray: 0.12, alpha: 1)
    context.fill(CGRect(origin: .zero, size: size))
    let origin = bar.effect.convert(CGPoint.zero, to: bar)
    context.translateBy(x: origin.x, y: origin.y)
    try #require(bar.effect.layer).render(in: context)
    try write(try #require(bitmap.cgImage), to: "\(out)/shot-\(name)-content.png")
  }

  /// 同 SnapshotProbeTests.renderLayers：屏外窗口显示一下、跑几轮 RunLoop，再按 2x 渲染内容视图的图层
  /// （cacheDisplay 画不出直接加的子图层）。prepare 在布局之后跑；crop（点，视图坐标）另存一张局部

  private func shoot(
    _ window: NSWindow, _ name: String, dark: Bool = false, crop: CGRect? = nil,
    prepare: () -> Void = {}
  ) throws {
    let out = try #require(Self.directory)
    let view = try #require(window.contentView)
    window.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
    window.orderFront(nil)
    window.layoutIfNeeded()
    prepare()
    for _ in 0..<5 { RunLoop.main.run(until: Date.now.addingTimeInterval(0.1)) }
    let scale: CGFloat = 2
    let size = view.bounds.size
    let bitmap = try #require(
      NSBitmapImageRep(
        bitmapDataPlanes: nil, pixelsWide: Int(size.width * scale),
        pixelsHigh: Int(size.height * scale), bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true,
        isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0))
    let context = try #require(NSGraphicsContext(bitmapImageRep: bitmap)).cgContext
    context.scaleBy(x: scale, y: scale)
    try #require(view.layer).render(in: context)
    window.orderOut(nil)
    let image = try #require(bitmap.cgImage)
    let stem = "\(out)/shot-\(name)\(dark ? "-dark" : "")"
    try write(image, to: "\(stem).png")
    guard let crop = crop?.intersection(view.bounds), !crop.isEmpty else { return }
    // 图像行从上往下：y 翻过来
    let pixels = CGRect(
      x: crop.minX * scale, y: (size.height - crop.maxY) * scale, width: crop.width * scale,
      height: crop.height * scale
    ).integral
    try write(try #require(image.cropping(to: pixels)), to: "\(stem)-crop.png")
  }

  /// 盖回原图翻完以后（2026-12-30）：窄栏带着服务名、点开的一段（图上描边 + 原文和译文都全的卡片）、卡片上的「语言和服务」、
  /// 语言那一级、「翻译」▾ 里多出来的两项。只出 shot-overlay- 开头的几张：
  ///   -only-testing:'KittyToolsTests/ScreenshotSnapshotTests/renderTranslationOptions()'
  @Test(.enabled(if: directory != nil)) func renderTranslationOptions() async throws {
    let desktop = try Self.desktop()
    let make = { () -> Harness in
      let h = Harness(windows: Self.windows, image: desktop)
      h.view.translateHandler = { _, _ in .init(message: "") }
      h.session.translateTarget = nil
      h.session.translateServices = {
        [
          .init(id: "zhipu", kind: .zhipu, name: TranslateService.Kind.zhipu.defaultName),
          .init(id: "bilibili", kind: .bilibili, name: TranslateService.Kind.bilibili.defaultName),
          .init(id: "deepl", kind: .deepl, name: TranslateService.Kind.deepl.defaultName),
        ]
      }
      let selection = CGRect(x: 300, y: 300, width: 400, height: 200)
      h.view.select(selection)
      h.view.showTranslationCard(
        [], translation: "Translated text", toggles: true,
        service: TranslateService(id: "zhipu", kind: .zhipu, name: "").kind.shortNameResource.key,
        blocks: [
          .init(
            area: CGRect(x: selection.minX + 24, y: selection.minY + 110, width: 300, height: 44),
            source:
              "Pages that load slowly lose visitors, so the first screen has to appear within a second.",
            translation: "加载慢的页面会流失访客，所以第一屏必须在一秒内出现。")
        ])
      return h
    }
    var h = make()
    try shoot(h.window, "overlay-bar")
    h.view.showBlock(0)
    try shoot(h.window, "overlay-block")
    try shootContent(try #require(h.card), "overlay-block")
    h = make()
    let card = try #require(h.card)
    card.onOptions(card)
    try shoot(h.window, "overlay-options")
    try shootContent(try #require(h.menu), "overlay-options")
    _ = h.menu?.effect.subviews.first?.accessibilityPerformPress()  // 按位置点：英文界面也走到语言那一级
    try shoot(h.window, "overlay-languages")
    try shootContent(try #require(h.menu), "overlay-languages")
    try #require(h.toolbar).onClick(.translateMenu)
    try shoot(h.window, "overlay-menu")
    try shootContent(try #require(h.menu), "overlay-menu")
  }

  /// 识字 / 翻译旁的 ▾ 和在图上选字（2026-12-16）：两颗 ▾ 的工具栏、两个两项的菜单、选「在图上选字」后识字钮换图标，
  /// 按 O 认出字后字标出来（系统的选字层画的）、⌘A 全选、右键的 HUD 菜单。只出 shot-pick- 开头的几张：
  ///   -only-testing:'KittyToolsTests/ScreenshotSnapshotTests/renderPickText()'
  @Test(.enabled(if: directory != nil)) func renderPickText() async throws {
    let make = { (picks: Bool) -> Harness in
      let h = Harness(image: ShotPickTextTests.textDesktop)
      h.styles.set(picks, forKey: Prefs.screenshotPicksText)
      h.view.translateHandler = { _, _ in .init(message: "") }  // 截图框选总给（AppDelegate）
      h.makeSelection()
      h.view.refreshModes()
      h.move(CGPoint(x: 1150, y: 760))
      return h
    }
    var h = make(false)
    try shoot(h.window, "pick-toolbar", crop: barsFrame(h))
    for (item, name) in [
      (EditorToolbar.Item.recognizeMenu, "pick-recognize-menu"),
      (.translateMenu, "pick-translate-menu"), (.pasteMenu, "pick-paste-menu"),
    ] {
      h = make(true)
      guard let caret = h.toolbar?.button(for: item) else { continue }
      caret.sendAction(caret.action, to: caret.target)
      try shoot(h.window, name, crop: barsFrame(h))
      try shootContent(try #require(h.menu), name)  // 菜单的材质在屏外画成白的：字单独出一张
    }
    // 贴过的 App：钮换成它的图标
    h = make(false)
    if let app = ShotPaste.targets(owners: [], in: h.styles).first?.bundleIdentifier {
      ShotPaste.remember(app, in: h.styles)
      h.view.refreshModes()
      try shoot(h.window, "pick-toolbar-paste", crop: barsFrame(h))
    }
    h = make(true)
    try shoot(h.window, "pick-toolbar-select", crop: barsFrame(h))
    guard ImageAnalyzer.isSupported else { return }
    h.key(kVK_ANSI_O, "o")
    try shoot(h.window, "pick-reading", crop: barsFrame(h).union(h.view.selection ?? .zero))
    let start = ContinuousClock.now
    while h.view.textLayer == nil, h.view.pickingText, ContinuousClock.now - start < .seconds(10) {
      try await Task.sleep(for: .milliseconds(50))
    }
    guard h.view.textLayer != nil else { return }
    let area = barsFrame(h).union(h.view.selection ?? .zero).insetBy(dx: -10, dy: -10)
    try shoot(h.window, "pick-text", crop: area)
    h.keyEquivalent(kVK_ANSI_A, "a", flags: .command)
    try await Task.sleep(for: .milliseconds(300))  // 选区高亮画上
    try shoot(h.window, "pick-text-all", crop: area)
    h.rightClick(CGPoint(x: 480, y: 420))
    try shoot(h.window, "pick-text-menu", crop: area.union(h.menu?.frame ?? .zero))
    try shootContent(try #require(h.menu), "pick-text-menu")
  }

  /// 钉图上选字（2026-11-17）：认出字、⌘A 全选之后的样子（选区高亮是系统的选字层画的）
  @Test(.enabled(if: directory != nil)) func renderPinTextSelection() async throws {
    let out = try #require(Self.directory)
    Prefs.registerDefaults()  // 「钉图上的字可以直接选」的默认值（只写注册域）
    let board = PinBoard()
    board.pin(PinTextTests.image, frame: CGRect(x: -20000, y: -20000, width: 700, height: 200))
    defer { board.closeAll() }
    let panel = try #require(board.panels.first)
    panel.finishPopIn()
    panel.orderFront(nil)
    await panel.prepareText()
    let pin = try #require(panel.contentView)
    pin.keyDown(
      with: try #require(
        NSEvent.keyEvent(
          with: .keyDown, location: .zero, modifierFlags: .command, timestamp: 0, windowNumber: 0,
          context: nil, characters: "a", charactersIgnoringModifiers: "a", isARepeat: false,
          keyCode: UInt16(kVK_ANSI_A))))
    try await Task.sleep(for: .milliseconds(300))  // 选区高亮画上
    let size = pin.bounds.size
    let bitmap = try #require(
      NSBitmapImageRep(
        bitmapDataPlanes: nil, pixelsWide: Int(size.width * 2), pixelsHigh: Int(size.height * 2),
        bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
        colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0))
    let context = try #require(NSGraphicsContext(bitmapImageRep: bitmap)).cgContext
    context.scaleBy(x: 2, y: 2)
    try #require(pin.layer).render(in: context)
    try write(try #require(bitmap.cgImage), to: "\(out)/shot-pin-text-selected.png")
  }

  // 钉图的透明度滑块（2026-10-03）：右键「透明度 ▸」、悬停圆钮弹出的那一行（60%、最低 10%，浅 / 深色），垫在菜单材质上看对齐
  @Test(.enabled(if: directory != nil)) func renderPinOpacity() throws {
    let out = try #require(Self.directory)
    let board = PinBoard()
    let image = try #require(
      try Self.desktop().cropping(to: CGRect(x: 0, y: 0, width: 400, height: 200)))
    board.pin(image, frame: CGRect(x: -20000, y: -20000, width: 200, height: 100))
    defer { board.closeAll() }
    let panel = try #require(board.panels.first)
    let pin = try #require(panel.contentView)
    let event = try #require(
      NSEvent.mouseEvent(
        with: .rightMouseDown, location: .zero, modifierFlags: [], timestamp: 0, windowNumber: 0,
        context: nil, eventNumber: 0, clickCount: 1, pressure: 1))
    // 缩放那一行（2026-12-31）同样垫着看：原大、放大两档
    for (name, percent, dark) in [
      ("opacity", 60, false), ("opacity", 60, true), ("opacity", 10, false),
      ("zoom", 100, false), ("zoom", 100, true), ("zoom", 156, false),
    ] {
      let menu: NSMenu?
      if name == "zoom" {
        if percent > 100 {
          for _ in 0..<2 { pin.perform(NSSelectorFromString("zoomIn")) }
        }
        menu = pin.perform(NSSelectorFromString("zoomMenu"))?.takeUnretainedValue() as? NSMenu
      } else {
        panel.opacity = CGFloat(percent) / 100
        menu =
          pin.menu(for: event)?.items.first { $0.title == String(localized: "透明度") }?.submenu
      }
      let row = try #require(menu?.items.first?.view)
      // 菜单上下各有约 5 pt 的内边距
      let size = NSSize(width: row.frame.width, height: row.frame.height + 10)
      let window = NSWindow(
        contentRect: NSRect(origin: NSPoint(x: -20000, y: -20000), size: size),
        styleMask: [.borderless], backing: .buffered, defer: false)
      window.isReleasedWhenClosed = false
      window.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
      let material = NSVisualEffectView(frame: NSRect(origin: .zero, size: size))
      material.material = .menu
      material.state = .active
      row.frame.origin = CGPoint(x: 0, y: 5)
      material.addSubview(row)
      window.contentView = material
      window.orderFront(nil)
      for _ in 0..<3 { RunLoop.main.run(until: Date.now.addingTimeInterval(0.1)) }
      let bitmap = try #require(material.bitmapImageRepForCachingDisplay(in: material.bounds))
      material.cacheDisplay(in: material.bounds, to: bitmap)
      try #require(bitmap.representation(using: .png, properties: [:]))
        .write(to: URL(filePath: "\(out)/shot-pin-\(name)-\(percent)\(dark ? "-dark" : "").png"))
      window.orderOut(nil)
    }

    // 缩放时钉图中央的百分比（和尺寸胶囊同一种小标签：高 26、圆角 6、SF Mono 12 semibold、字离两边约 13）：合成一下滚轮让它
    // 出来（钉图在屏外，跟着放大到 122%）；它 0.7 s 后自己淡出，所以只转两轮就出图
    panel.opacity = 1
    pin.perform(NSSelectorFromString("actualSize"))
    let scroll = try #require(
      CGEvent(
        scrollWheelEvent2Source: nil, units: .pixel, wheelCount: 1, wheel1: 20, wheel2: 0,
        wheel3: 0
      ).flatMap(NSEvent.init(cgEvent:)))
    pin.scrollWheel(with: scroll)
    pin.layoutSubtreeIfNeeded()
    for _ in 0..<2 { RunLoop.main.run(until: Date.now.addingTimeInterval(0.1)) }
    let size = pin.bounds.size
    let bitmap = try #require(
      NSBitmapImageRep(
        bitmapDataPlanes: nil, pixelsWide: Int(size.width * 2), pixelsHigh: Int(size.height * 2),
        bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
        colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0))
    let context = try #require(NSGraphicsContext(bitmapImageRep: bitmap)).cgContext
    context.scaleBy(x: 2, y: 2)
    try #require(pin.layer).render(in: context)
    try write(try #require(bitmap.cgImage), to: "\(out)/shot-pin-zoom.png")

    // 悬停后右上角的三颗圆钮（缩放、透明度、关闭）：0.3 s 后淡入
    let entered = try #require(
      NSEvent.enterExitEvent(
        with: .mouseEntered, location: .zero, modifierFlags: [], timestamp: 0, windowNumber: 0,
        context: nil, eventNumber: 0, trackingNumber: 0, userData: nil))
    pin.mouseEntered(with: entered)
    for _ in 0..<8 { RunLoop.main.run(until: Date.now.addingTimeInterval(0.1)) }
    let hovered = try #require(pin.bitmapImageRepForCachingDisplay(in: pin.bounds))
    pin.cacheDisplay(in: pin.bounds, to: hovered)
    try write(try #require(hovered.cgImage), to: "\(out)/shot-pin-controls.png")
    // 移开：悬停后 0.3 s 的那个任务要是还没跑，看到已经移开就不再碰钉图板（测试结束时它就放掉了）
    let exited = try #require(
      NSEvent.enterExitEvent(
        with: .mouseExited, location: .zero, modifierFlags: [], timestamp: 0, windowNumber: 0,
        context: nil, eventNumber: 0, trackingNumber: 0, userData: nil))
    pin.mouseExited(with: exited)
  }

  /// 右键「隐藏边框和阴影」（issue #126）：白底图、深底图、带阴影的窗口截图各有框 / 没框 / 没框但指针停在上面，垫在浅灰和
  /// 白底上。系统阴影屏外拍不到：panel.hasShadow 是真的才按它的样子画一个（示意）
  @Test(.enabled(if: directory != nil)) func renderPinFrame() async throws {
    let out = try #require(Self.directory)
    let suite = TestDefaults.name("kitty-shot-pins")
    defer { TestDefaults.remove(suite) }
    let board = PinBoard()
    board.defaults = try #require(UserDefaults(suiteName: suite))
    defer { board.closeAll() }
    let desktop = try Self.desktop()
    func window(_ rect: CGRect) throws -> CGImage { try #require(desktop.cropping(to: rect)) }
    let light = try window(CGRect(x: 300, y: 300, width: 480, height: 280))
    // 自带透明边和阴影的一张，同「窗口截图带阴影」出的图
    let shaped = CGContext(
      data: nil, width: 480, height: 280, bitsPerComponent: 8, bytesPerRow: 0,
      space: CGColorSpace(name: CGColorSpace.sRGB)!,
      bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
    shaped.setShadow(
      offset: CGSize(width: 0, height: -10), blur: 24, color: CGColor(gray: 0, alpha: 0.45))
    shaped.beginTransparencyLayer(auxiliaryInfo: nil)
    shaped.addPath(
      CGPath(
        roundedRect: CGRect(x: 40, y: 44, width: 400, height: 200), cornerWidth: 20,
        cornerHeight: 20, transform: nil))
    shaped.clip()
    shaped.draw(light, in: CGRect(x: 0, y: 0, width: 480, height: 280))
    shaped.endTransparencyLayer()
    let images = [
      ("light", light, false),
      ("dark", try window(CGRect(x: 1500, y: 60, width: 480, height: 280)), false),
      ("window", try #require(shaped.makeImage()), true),
    ]
    for (name, image, isWindow) in images {
      board.pin(
        image, frame: CGRect(x: -20000, y: -20000, width: 240, height: 140), window: isWindow)
      let panel = try #require(board.panels.last)
      panel.finishPopIn()
      panel.appearance = NSAppearance(named: .aqua)
      let pin = try #require(panel.contentView)
      for state in ["on", "off", "hover"] {
        panel.hidesFrame = state != "on"
        if state == "hover" {
          pin.mouseEntered(
            with: try #require(
              NSEvent.enterExitEvent(
                with: .mouseEntered, location: .zero, modifierFlags: [], timestamp: 0,
                windowNumber: 0, context: nil, eventNumber: 0, trackingNumber: 0, userData: nil)))
        }
        // 描边、圆钮在 0.3 秒后的任务里出来：得让出主线程，嵌套跑事件循环等不到它
        try await Task.sleep(for: .seconds(state == "hover" ? 0.8 : 0.2))
        let canvas = CGRect(x: 0, y: 0, width: 640, height: 200)
        let bitmap = try #require(
          NSBitmapImageRep(
            bitmapDataPlanes: nil, pixelsWide: 1280, pixelsHigh: 400, bitsPerSample: 8,
            samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB,
            bytesPerRow: 0, bitsPerPixel: 0))
        let context = try #require(NSGraphicsContext(bitmapImageRep: bitmap)).cgContext
        context.scaleBy(x: 2, y: 2)
        context.setFillColor(CGColor(gray: 0.86, alpha: 1))
        context.fill(canvas)
        context.setFillColor(CGColor(gray: 1, alpha: 1))
        context.fill(CGRect(x: 320, y: 0, width: 320, height: 200))
        for x in [40, 360] as [CGFloat] {
          context.saveGState()
          context.translateBy(x: x, y: 30)
          if panel.hasShadow {
            context.setShadow(
              offset: CGSize(width: 0, height: -14), blur: 36, color: CGColor(gray: 0, alpha: 0.4))
          }
          context.beginTransparencyLayer(auxiliaryInfo: nil)
          try #require(pin.layer).render(in: context)
          context.endTransparencyLayer()
          context.restoreGState()
        }
        try write(try #require(bitmap.cgImage), to: "\(out)/shot-pin-frame-\(name)-\(state).png")
      }
      pin.mouseExited(
        with: try #require(
          NSEvent.enterExitEvent(
            with: .mouseExited, location: .zero, modifierFlags: [], timestamp: 0, windowNumber: 0,
            context: nil, eventNumber: 0, trackingNumber: 0, userData: nil)))
    }
  }

  // issue #4：剪贴板里的文字钉成卡片——一行、带缩进的几行代码、超过上限截掉的长段（浅 / 深色，2x）
  @Test(.enabled(if: directory != nil)) func renderPinText() throws {
    let out = try #require(Self.directory)
    let limit = PinBoard.textCardLimit(visible: CGRect(x: 0, y: 0, width: 1440, height: 400))
    for dark in [false, true] {
      let appearance = try #require(NSAppearance(named: dark ? .darkAqua : .aqua))
      for (name, text) in [
        ("short", "会议室 3F-07，密码 kitty2026"),
        ("code", "func pin(_ text: String) {\n    // 钉到屏幕上\n    board.pin(card(text))\n}"),
        (
          "long",
          String(repeating: "剪贴板里是文字时，把文字排成一张卡片钉在屏幕上。Long English words wrap too. ", count: 30)
        ),
      ] {
        let card = try #require(
          PinBoard.textCard(text, scale: 2, limit: limit, appearance: appearance))
        try write(card, to: "\(out)/shot-pin-text-\(name)\(dark ? "-dark" : "").png")
      }
    }
  }

  private func write(_ image: CGImage, to path: String) throws {
    let data = try #require(
      NSBitmapImageRep(cgImage: image).representation(using: .png, properties: [:]))
    try data.write(to: URL(filePath: path))
  }

  /// SwiftUI 视图放在假桌面的一角上渲染（常驻缩略图是透明窗口，看它压在画面上的样子）
  private func snapshot(
    _ view: some View, over desktop: CGImage, size: NSSize, dark: Bool, to path: String
  ) throws {
    let window = NSWindow(
      contentRect: NSRect(origin: NSPoint(x: -20000, y: -20000), size: size),
      styleMask: [.borderless], backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    window.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
    let background = NSImageView(frame: NSRect(origin: .zero, size: size))
    background.imageScaling = .scaleAxesIndependently
    background.image = NSImage(
      cgImage: try #require(
        desktop.cropping(
          to: CGRect(x: 1400, y: 900, width: size.width * 2, height: size.height * 2))),
      size: size)
    let host = NSHostingView(rootView: view.frame(width: size.width, height: size.height))
    host.frame = background.bounds
    background.addSubview(host)
    window.contentView = background
    window.orderFront(nil)
    for _ in 0..<5 { RunLoop.main.run(until: Date.now.addingTimeInterval(0.1)) }
    let bitmap = try #require(background.bitmapImageRepForCachingDisplay(in: background.bounds))
    background.cacheDisplay(in: background.bounds, to: bitmap)
    try #require(bitmap.representation(using: .png, properties: [:])).write(to: URL(filePath: path))
    window.orderOut(nil)
  }
}
