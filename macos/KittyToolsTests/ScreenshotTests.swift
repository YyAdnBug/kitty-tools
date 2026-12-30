// 截图 / 截图翻译单测：选区（点）→ 冻结帧像素矩形的换算（各种缩放、y 翻转、夹边）、窗口快照（Z 序、坐标翻转、过滤）、
// 手柄调整与平移、上次区域落到哪块屏、放大镜取色（sRGB、y 方向）、快速保存不覆盖，以及 Vision 识别多语种
// （锁住 §11 #21：写死一组语言、或给语言提示时，混排图里日文假名、韩文、俄文会丢）；
// 钉住剪贴板里的图（第二轮体检 F1）：从剪贴板取图、解码、钉在哪（用临时的具名剪贴板，不碰系统剪贴板）；
// 截图拷贝为 PNG 文件（2026-11-06）：偏好、那份文件放哪叫什么、换日删哪些；
// 存出去的文件存成 JPG、Retina 屏按 1 倍（产品体检 C6，ScreenshotOutput.Format）。

import AppKit
import CoreImage.CIFilterBuiltins
import Foundation
import ImageIO
import Synchronization
import Testing
import UniformTypeIdentifiers

@testable import KittyTools

struct ScreenshotTests {
  private func pixels(_ rect: CGRect, view: CGSize, image: CGSize) -> CGRect {
    RegionSelector.pixelRect(rect, viewSize: view, imageSize: image)
  }

  @Test func pixelRectScalesAndFlips() {
    let view = CGSize(width: 1512, height: 982)
    // 2x：原点左下 → 左上，尺寸翻倍
    #expect(
      pixels(
        CGRect(x: 10, y: 20, width: 100, height: 50), view: view,
        image: CGSize(width: 3024, height: 1964))
        == CGRect(x: 20, y: 1824, width: 200, height: 100))
    // 1x
    #expect(
      pixels(CGRect(x: 0, y: 0, width: 10, height: 10), view: view, image: view)
        == CGRect(x: 0, y: 972, width: 10, height: 10))
    // 非整数缩放（外接屏 1.5x）：向外取整，不丢边上的像素
    #expect(
      pixels(
        CGRect(x: 1, y: 1, width: 3, height: 3), view: CGSize(width: 100, height: 100),
        image: CGSize(width: 150, height: 150))
        == CGRect(x: 1, y: 144, width: 5, height: 5))
  }

  @Test func pixelRectClampsToImage() {
    let size = CGSize(width: 100, height: 100)
    #expect(
      pixels(CGRect(x: 90, y: -5, width: 20, height: 20), view: size, image: size)
        == CGRect(x: 90, y: 85, width: 10, height: 15))
  }

  @Test func windowFramesKeepZOrder() {
    let own: pid_t = 42
    func window(
      _ rect: CGRect, layer: Int = 0, pid: Int32 = 7, id: Int = 1, alpha: Double = 1
    ) -> [String: Any] {
      [
        kCGWindowBounds as String: rect.dictionaryRepresentation, kCGWindowLayer as String: layer,
        kCGWindowOwnerPID as String: pid, kCGWindowNumber as String: id,
        kCGWindowAlpha as String: alpha,
      ]
    }
    let info = [
      window(CGRect(x: 100, y: 100, width: 200, height: 100)),  // 前面的小窗
      window(CGRect(x: 0, y: 0, width: 800, height: 600)),  // 后面的大窗
      window(CGRect(x: 0, y: 0, width: 1512, height: 24), layer: 25),  // 菜单栏图标层：不要
      window(CGRect(x: 0, y: 0, width: 300, height: 300), alpha: 0),  // 全透明：不要
      window(CGRect(x: 0, y: 0, width: 10, height: 300)),  // 太窄：不要
      // 不在留用名单里的自家窗口（刚收起 / 淡出中的浮层）：不要
      window(CGRect(x: 0, y: 0, width: 300, height: 300), pid: own, id: 9),
      // 留用名单里的自家窗口（开着的浮层、设置窗、钉图）：要，Z 序照旧
      window(CGRect(x: 500, y: 500, width: 100, height: 100), pid: own, id: 5),
      window(CGRect(x: 10, y: 10, width: 120, height: 200), layer: 101),  // 展开的菜单：要
    ]
    let windows = ScreenCapture.windowFrames(info, ownPID: own, keeping: [5], primaryHeight: 1000)
    let frames = windows.map(\.frame)
    // 每扇窗口记着归哪个进程（悬停时问它窗口里的元素）
    #expect(windows.map(\.pids) == [[7], [7], [own], [7]])
    // CG 原点在左上、y 向下 → AppKit 原点在左下
    #expect(
      frames == [
        CGRect(x: 100, y: 800, width: 200, height: 100),
        CGRect(x: 0, y: 400, width: 800, height: 600),
        CGRect(x: 500, y: 400, width: 100, height: 100),
        CGRect(x: 10, y: 790, width: 120, height: 200),
      ])
    // 命中按 Z 序：点在两个窗口里取前面的小窗（旧版按面积排会选中被挡住的，§11 #41）
    #expect(frames.first { $0.contains(CGPoint(x: 150, y: 850)) } == frames[0])
  }

  /// 遮罩抬到别家最高的窗口之上：光标、全透明的、自家的不算（对标排查 screenshot-A6）
  @Test func coverGoesAboveHighestWindow() {
    func window(_ layer: Int, pid: Int32 = 7, alpha: Double = 1, owner: String = "App")
      -> [String: Any]
    {
      [
        kCGWindowLayer as String: layer, kCGWindowOwnerPID as String: pid,
        kCGWindowAlpha as String: alpha, kCGWindowOwnerName as String: owner,
      ]
    }
    let cursor = Int(CGWindowLevelForKey(.cursorWindow))
    let ordinary = [
      window(0), window(25), window(cursor, owner: "Window Server"),
      window(5000, owner: "Window Server"), window(3000, alpha: 0), window(4000, pid: 42),
    ]
    #expect(ScreenCapture.coverLevel(ordinary, ownPID: 42) == 102)
    #expect(ScreenCapture.coverLevel(ordinary + [window(99999)], ownPID: 42) == 100_000)
    #expect(ScreenCapture.coverLevel([window(cursor - 1)], ownPID: 42) == cursor - 2)
  }

  /// 铺满整块屏的别家窗口才单独截一小张认是不是透明的（对标排查 screenshot-A5）
  @Test func onlyScreenCoversAreChecked() {
    let screen = CGRect(x: 0, y: 0, width: 1512, height: 982)
    let windows = [
      ScreenCapture.Window(frame: screen, pids: [7], id: 1),
      ScreenCapture.Window(frame: screen.insetBy(dx: 0, dy: 20), pids: [7], id: 2),
      ScreenCapture.Window(frame: screen, pids: [42], id: 3),
      ScreenCapture.Window(frame: screen.insetBy(dx: -5, dy: -5), pids: [8], id: 4),
      ScreenCapture.Window(frame: screen, pids: [9]),
    ]
    #expect(ScreenCapture.screenCovers(windows, screens: [screen], ownPID: 42) == [1, 4])
  }

  // 2026-11-08 用户：程序坞和菜单栏截不到。菜单栏那条（主菜单层级）进悬停列表、问前台 App 和控制中心；程序坞那一条
  // 插在比它层级低的第一扇窗口前面
  @Test func hoverWindowsAddMenuBarAndDock() {
    func window(_ rect: CGRect, layer: Int, pid: Int32, owner: String = "App") -> [String: Any] {
      [
        kCGWindowBounds as String: rect.dictionaryRepresentation, kCGWindowLayer as String: layer,
        kCGWindowOwnerPID as String: pid, kCGWindowNumber as String: 1,
        kCGWindowAlpha as String: 1.0, kCGWindowOwnerName as String: owner,
      ]
    }
    let info = [
      window(CGRect(x: 100, y: 40, width: 200, height: 300), layer: 101, pid: 7),  // 展开的菜单
      window(
        CGRect(x: 0, y: 0, width: 1710, height: 38), layer: 24, pid: 395, owner: "Window Server"),
      // 别的 App 放在主菜单层级的窗口：不收（只认 WindowServer 的那一条）
      window(CGRect(x: 0, y: 0, width: 1710, height: 1112), layer: 24, pid: 77),
      window(CGRect(x: 0, y: 0, width: 1710, height: 1112), layer: 20, pid: 648),  // 程序坞：盖满整屏，不收
      window(CGRect(x: 300, y: 200, width: 800, height: 600), layer: 0, pid: 9),
    ]
    let windows = ScreenCapture.windowFrames(info, ownPID: 42, keeping: [], primaryHeight: 1112)
    #expect(windows.map(\.layer) == [101, 24, 0])
    #expect(windows[1].frame == CGRect(x: 0, y: 1074, width: 1710, height: 38))
    let dock = ScreenCapture.Window(
      frame: CGRect(x: 528, y: 10, width: 654, height: 77), pids: [648], layer: 20)
    let hover = ScreenCapture.hoverWindows(windows, menuBar: [500, 649], dock: dock)
    #expect(hover.map(\.layer) == [101, 24, 20, 0])
    #expect(hover.map(\.pids) == [[7], [500, 649], [648], [9]])
    #expect(
      ScreenCapture.hoverWindows(windows, menuBar: [], dock: nil).map(\.pids) == [[7], [], [9]])
  }

  // 截图认元素（2026-11-08）：原始的一串（最里面在前）→ 指针下能选的几层，从小到大
  @Test func elementLayersClipFilterAndMerge() {
    typealias Layer = ElementFinder.Layer
    let window = CGRect(x: 0, y: 0, width: 800, height: 600)
    let point = CGPoint(x: 100, y: 400)
    let chain = [
      Layer(frame: CGRect(x: 90, y: 395, width: 12, height: 12), name: "图像"),  // 太小：不要
      Layer(frame: CGRect(x: 20, y: 390, width: 200, height: 28), name: "行"),
      Layer(frame: CGRect(x: 19, y: 389, width: 202, height: 30), name: "单元格外框"),  // 和行差不到 4 点：并成一层，留外面的
      // 滚动内容报得比看得见的大：裁进下面的滚动区
      Layer(frame: CGRect(x: 10, y: -300, width: 220, height: 1200), name: "列表"),
      Layer(frame: CGRect(x: 10, y: 50, width: 220, height: 500), name: "滚动区"),
      Layer(frame: CGRect(x: 600, y: 0, width: 100, height: 100), name: "不包住指针"),
      Layer(frame: CGRect(x: 1, y: 1, width: 798, height: 598), name: "和窗口差不多"),  // 窗口那层调用方接
      Layer(frame: window, name: "窗口"),
    ]
    let layers = ElementFinder.layers(chain, at: point, in: window)
    #expect(
      layers == [
        Layer(frame: CGRect(x: 19, y: 389, width: 202, height: 30), name: "单元格外框"),
        // 列表裁进滚动区之后和滚动区一样大：并成一层
        Layer(frame: CGRect(x: 10, y: 50, width: 220, height: 500), name: "滚动区"),
      ])
    // 窗口外的部分也裁掉；什么都没有时空的
    #expect(
      ElementFinder.layers(
        [Layer(frame: CGRect(x: -50, y: 380, width: 300, height: 40), name: nil)], at: point,
        in: window) == [Layer(frame: CGRect(x: 0, y: 380, width: 250, height: 40), name: nil)])
    #expect(ElementFinder.layers([], at: point, in: window).isEmpty)
  }

  // 第三轮（2026-11-15）：短边到 16 点、长边到 20 点才算一层——文件名框（122×18）、开关（36×16）算，16×16 的图标、
  // 再窄的不算
  @Test func elementLayersKeepSixteenPointControls() {
    typealias Layer = ElementFinder.Layer
    let window = CGRect(x: 0, y: 0, width: 800, height: 600)
    let point = CGPoint(x: 100, y: 400)
    let chain = [
      Layer(frame: CGRect(x: 95, y: 392, width: 15, height: 15), name: "小图"),
      Layer(frame: CGRect(x: 92, y: 392, width: 16, height: 16), name: "图标"),
      Layer(frame: CGRect(x: 85, y: 392, width: 36, height: 16), name: "开关"),
      Layer(frame: CGRect(x: 60, y: 391, width: 122, height: 18), name: "文本框"),
      Layer(frame: CGRect(x: 20, y: 390, width: 347, height: 20), name: "单元格"),
    ]
    #expect(
      ElementFinder.layers(chain, at: point, in: window).map(\.name) == ["开关", "文本框", "单元格"])
  }

  // 第五轮（2026-12-30）：悬停先停在整颗按钮、整行、整段字上
  @Test func elementHomePicksTheWholeThing() {
    typealias Layer = ElementFinder.Layer
    let window = CGRect(x: 0, y: 0, width: 800, height: 600)
    /// 从小到大、每层比里面那层大一圈的几层
    func home(_ roles: String?..., step: CGFloat = 20) -> Int {
      let layers = roles.enumerated().map { index, role in
        Layer(
          frame: CGRect(x: 0, y: 0, width: 40 + CGFloat(index) * step, height: 20), role: role)
      }
      return ElementFinder.home(of: layers, in: window)
    }
    // 按钮里的字 → 按钮；侧栏的字 → 格 → 行；行里的按钮就停在按钮
    #expect(home("AXStaticText", "AXButton", "AXRow") == 1)
    #expect(home("AXStaticText", "AXCell", "AXRow", "AXOutline") == 2)
    #expect(home("AXImage", "AXGroup", "AXLink") == 2)
    #expect(home("AXButton", "AXRow") == 0)
    // 段落里的字 → 整段；段落在一行里 → 那一行；没有行的格子 → 格子
    #expect(home("AXStaticText", ElementFinder.paragraphRole, "AXGroup") == 1)
    #expect(home("AXStaticText", "AXHeading", "AXCell", "AXRow") == 3)
    #expect(home("AXStaticText", "AXCell", "AXGroup") == 1)
    // 大容器里的东西不属于容器外面的那一行；什么都不是的停最小那层
    #expect(home("AXStaticText", "AXScrollArea", "AXRow") == 0)
    #expect(home("AXStaticText", "AXTextArea", "AXCell") == 0)
    #expect(home("AXGroup", nil, "AXWebArea") == 0)
    #expect(home() == 0)
    // 占了窗口一半以上的一「行」（拿表格排版的网页）不算
    let page = [
      Layer(frame: CGRect(x: 0, y: 0, width: 200, height: 20), role: "AXStaticText"),
      Layer(frame: CGRect(x: 0, y: 0, width: 780, height: 400), role: "AXRow"),
    ]
    #expect(ElementFinder.home(of: page, in: window) == 0)
  }

  // 几层一样大并成一层：框留外面的，种类和名字留更具体的；字和滚动区一样大时当滚动区（不能漏出去找外面的行）
  @Test func elementLayersKeepTheSpecificRole() {
    typealias Layer = ElementFinder.Layer
    let window = CGRect(x: 0, y: 0, width: 800, height: 600)
    let inner = CGRect(x: 100, y: 100, width: 80, height: 30)
    func merged(_ first: String, _ second: String) -> Layer? {
      let layers = ElementFinder.layers(
        [
          Layer(frame: inner, name: "里", role: first),
          Layer(frame: inner.insetBy(dx: -2, dy: -2), name: "外", role: second),
        ], at: CGPoint(x: 120, y: 110), in: window)
      return layers.count == 1 ? layers[0] : nil
    }
    let frame = inner.insetBy(dx: -2, dy: -2)
    #expect(merged("AXButton", "AXGroup") == Layer(frame: frame, name: "里", role: "AXButton"))
    #expect(merged("AXCell", "AXRow") == Layer(frame: frame, name: "外", role: "AXRow"))
    #expect(
      merged("AXGroup", "AXScrollArea") == Layer(frame: frame, name: "外", role: "AXScrollArea"))
  }

  // 一段字被链接、粗体拆成几截：合起来的框才是一段；上下、左右空得多的不是一段（数是真的网页上量的）
  @Test func elementParagraphJoinsItsRuns() {
    typealias Layer = ElementFinder.Layer
    func text(_ x: CGFloat, _ y: CGFloat, _ width: CGFloat, _ height: CGFloat) -> Layer {
      Layer(frame: CGRect(x: x, y: y, width: width, height: height), role: "AXStaticText")
    }
    let bold = Layer(frame: CGRect(x: 541, y: 200, width: 93, height: 17), role: "AXGroup")
    #expect(
      ElementFinder.paragraph([bold, text(541, 179, 667, 38)])
        == CGRect(x: 541, y: 179, width: 667, height: 38))
    // 行距大的正文：两截上下差 10 点
    #expect(
      ElementFinder.paragraph([text(0, 28, 300, 18), text(0, 0, 200, 18)])
        == CGRect(x: 0, y: 0, width: 300, height: 46))
    #expect(ElementFinder.paragraph([text(0, 60, 300, 18), text(0, 0, 200, 18)]) == nil)
    #expect(ElementFinder.paragraph([text(0, 0, 60, 18), text(500, 0, 60, 18)]) == nil)
    // 只有一截、没有直接的字（一排图标、几个链接）：不是一段
    #expect(ElementFinder.paragraph([text(0, 0, 60, 18)]) == nil)
    #expect(ElementFinder.paragraph([bold, bold]) == nil)
    #expect(ElementFinder.paragraph([]) == nil)
  }

  // 第三轮：缓存什么时候还能用——指针还在钻到的那块里、没进它的子元素、没进工具栏（children）
  @Test func elementCacheEntryHolds() {
    let hit = AXUIElementCreateApplication(getpid())
    let row = CGRect(x: 0, y: 0, width: 100, height: 100)
    let text = CGRect(x: 10, y: 10, width: 20, height: 20)
    let drilled = ElementFinder.Cache.Entry(
      hit: hit, answer: .chain([]), within: row, children: [text])
    #expect(drilled.holds(CGPoint(x: 50, y: 50)))
    // 进了里面那行字：要钻得更深
    #expect(!drilled.holds(CGPoint(x: 15, y: 15)))
    // 出了钻到的那块
    #expect(!drilled.holds(CGPoint(x: 150, y: 50)))
    // 没钻下去（命中的元素自己）：只看子元素；工具栏（内容铺在它底下，命中测试还给同一个元素）同样记在 children
    let toolbar = CGRect(x: 0, y: 500, width: 800, height: 52)
    let flat = ElementFinder.Cache.Entry(
      hit: hit, answer: .chain([]), within: nil, children: [text, toolbar])
    #expect(flat.holds(CGPoint(x: 50, y: 50)))
    #expect(!flat.holds(CGPoint(x: 15, y: 15)))
    #expect(!flat.holds(CGPoint(x: 100, y: 520)))
  }

  // 第三轮：指针在工具栏那一条里，命中的是铺在玻璃工具栏底下的内容（伸出工具栏的滚动区、侧栏）或窗口本身时换成工具栏；
  // 整个在那一条里的（窗口标题那行字）不换
  @Test func elementToolbarUnderneath() {
    let toolbar = CGRect(x: 0, y: 548, width: 800, height: 52)
    #expect(ElementFinder.underneath(CGRect(x: 0, y: 0, width: 763, height: 590), toolbar))
    #expect(ElementFinder.underneath(nil, toolbar))
    #expect(ElementFinder.underneath(.null, toolbar))
    #expect(!ElementFinder.underneath(CGRect(x: 300, y: 548, width: 411, height: 52), toolbar))
    // 差不到 4 点的不算伸出
    #expect(!ElementFinder.underneath(CGRect(x: 0, y: 546, width: 802, height: 56), toolbar))
  }

  // 第三轮 B1：叫醒浏览器内核后，指针停着不动时到 0.4 s、1.2 s、2.5 s、5 s 各再问一次；都过了就不再排
  @Test func elementRecheckAfterWaking() {
    let woken = ContinuousClock.now
    #expect(
      ElementFinder.recheckDelay(wokenAt: woken, now: woken + .milliseconds(100))
        == .milliseconds(300))
    #expect(
      ElementFinder.recheckDelay(wokenAt: woken, now: woken + .milliseconds(400))
        == .milliseconds(800))
    #expect(
      ElementFinder.recheckDelay(wokenAt: woken, now: woken + .milliseconds(1200))
        == .milliseconds(1300))
    #expect(ElementFinder.recheckDelay(wokenAt: woken, now: woken + .seconds(5)) == nil)
  }

  @Test func elementLayerPositionAndScrollSteps() {
    let frames = [
      CGRect(x: 10, y: 10, width: 50, height: 30), CGRect(x: 0, y: 0, width: 200, height: 100),
      CGRect(x: 0, y: 0, width: 800, height: 600),
    ]
    #expect(ElementFinder.position(of: CGRect(x: 1, y: 1, width: 198, height: 99), in: frames) == 1)
    #expect(
      ElementFinder.position(of: CGRect(x: 20, y: 20, width: 60, height: 40), in: frames) == 1)
    #expect(
      ElementFinder.position(of: CGRect(x: 0, y: 0, width: 900, height: 900), in: frames) == 2)
    // 滚轮一格一层；触控板攒够 24 点一层，剩下的清零
    let step = { (deltaY: CGFloat, inverted: Bool, precise: Bool, pending: CGFloat) in
      ElementFinder.step(deltaY: deltaY, inverted: inverted, precise: precise, pending: pending)
    }
    #expect(step(1, false, false, 0) == (1, 0))
    #expect(step(-3, false, false, 5) == (-1, 0))
    #expect(step(10, false, true, 0) == (0, 10))
    #expect(step(15, false, true, 10) == (1, 0))
    #expect(step(-30, false, true, 10) == (0, -20))
    // 「自然滚动」开着：事件的数是反的，按物理方向算——手指往上推（事件给负数）照样是大一层
    #expect(step(-1, true, false, 0) == (1, 0))
    #expect(step(-30, true, true, 0) == (1, 0))
    #expect(step(5, true, true, -10) == (0, -15))
  }

  /// 用户 2026-09-26：截图要能截到本 App 开着的窗口（能悬停、单击选中），截图自己的装饰和收起中的窗口不截
  @Test func keptOwnWindowsAreOpenOrdinaryWindows() {
    func window(
      _ id: CGWindowID, _ className: String, level: NSWindow.Level = .floating,
      visible: Bool = true, alpha: CGFloat = 1
    ) -> ScreenCapture.OwnWindow {
      ScreenCapture.OwnWindow(
        id: id, className: className, level: level.rawValue, isVisible: visible, alpha: alpha)
    }
    let windows = [
      window(1, "OverlayPanel"),  // 剪贴板面板 / 翻译浮窗 / 启动器 / ⌘Y 放大预览
      window(2, "NSWindow", level: .normal),  // 设置窗、引导
      window(3, "PinPanel", alpha: 0.6),  // 调过透明度的钉图
      window(4, "NSStatusBarWindow", level: .statusBar),  // 菜单栏图标
      window(5, "_NSPopoverWindow"),  // 面板上开着的弹出框：也是开着的窗口
      window(10, "OverlayPanel", visible: false),  // 刚 orderOut
      window(9, "PanelStandIn", alpha: 0.5),  // 面板退场淡出中的替身（OverlayPanel.fadeOutStandIn）
      window(11, "OverlayPanel", alpha: 0),  // 淡入前 / 缩回后
      window(12, "NSPanel", level: .statusBar),  // 刘海岛、飞行卡片、常驻缩略图、长截图边框、录屏边框
      window(6, "NSStatusBarWindow", level: .statusBar),  // 录屏时菜单栏的停止项：同菜单栏图标，留
      window(
        13, "SelectionOverlay",
        level: NSWindow.Level(rawValue: NSWindow.Level.popUpMenu.rawValue + 1)),
      window(14, "ScrollCapturePanel"),  // 长截图面板（浮动层级，只能按类名认）
      window(15, "NSMenuWindowManagerWindow", level: .popUpMenu),  // 正在淡出的菜单
      window(16, "NSToolTipPanel", level: .normal),  // 设置窗上的工具提示：看得见就留（2026-12-21）
      window(17, "NSToolTipPanel", level: NSWindow.Level(rawValue: 26)),  // 挂在状态栏层级装饰上的
      window(18, "NSPanel", level: .screenSaver),
      window(22, "_NSGlassEffectWindow", level: .popUpMenu),  // 27.3 的菜单：没开着时是淡出的那份
      window(23, "OverlayPanel", level: OverlayPanel.windowLevel),  // 抬到程序坞之上的浮层
    ]
    #expect(ScreenCapture.keptOwnWindows(windows) == [1, 2, 3, 4, 5, 6, 16, 23])
    // 本 App 的菜单正开着（热键在菜单开着时按的，2026-12-11）：菜单的窗口留下，看不见的、别的层级的照旧不留；
    // 27.3 起菜单画在玻璃窗口里，类名不带 Menu，照样留（2026-12-21）
    let menus =
      windows + [
        window(19, "NSPopupMenuWindow", level: .popUpMenu),  // 子菜单
        window(20, "NSPopupMenuWindow", level: .popUpMenu, visible: false),
        window(21, "NSMenuWindowManagerWindow", level: .normal),
      ]
    #expect(
      ScreenCapture.keptOwnWindows(menus, menus: true) == [1, 2, 3, 4, 5, 6, 15, 16, 19, 22, 23])
  }

  /// 悬停列表里不看层级也收的自家窗口（2026-12-21）：留下的、状态栏以下的（抬到程序坞之上的浮层）和打了记号的启动台、
  /// 程序坞预览；刘海岛、菜单栏图标、没留下的不收
  @Test func raisedOwnWindowsAreKeptPanelsAndMarkedOnes() {
    func window(
      _ id: CGWindowID, _ className: String, level: NSWindow.Level, marked: Bool = false
    ) -> ScreenCapture.OwnWindow {
      ScreenCapture.OwnWindow(
        id: id, className: className, level: level.rawValue, isVisible: true, alpha: 1,
        inCaptures: marked)
    }
    let windows = [
      window(1, "OverlayPanel", level: OverlayPanel.windowLevel),
      window(2, "NSWindow", level: .normal),
      window(3, "LaunchpadPanel", level: .statusBar, marked: true),
      window(4, "IslandPanel", level: .statusBar, marked: true),
      window(5, "NSStatusBarWindow", level: .statusBar),
      window(6, "OverlayPanel", level: OverlayPanel.windowLevel),  // 收起着、没留下
    ]
    #expect(
      ScreenCapture.raisedOwnWindows(windows, kept: [1, 2, 3, 4, 5]) == [1, 2, 3])
  }

  /// macOS 27 上菜单栏图标窗口的 windowNumber 是 2³²：转窗口号不能崩（0.4.0 截图、录屏一开始就闪退）
  @Test func windowIDRejectsOutOfRangeNumbers() {
    #expect(ScreenCapture.windowID(42) == 42)
    #expect(ScreenCapture.windowID(Int(UInt32.max)) == UInt32.max)
    #expect(ScreenCapture.windowID(1 << 32) == nil)
    #expect(ScreenCapture.windowID(0) == nil)
    #expect(ScreenCapture.windowID(-1) == nil)
  }

  /// 录屏时本 App 录进去的窗口（R4-a 白名单）：剪贴板 / 启动器 / 翻译 / ⌘Y（OverlayPanel）、钉图、设置窗和它的 sheet、
  /// 选文件夹 / 另存为，挂在它们上面的确认框、弹出框（一层套一层也跟着）；收起着的、全透明的也列（开录后露出来照样录）；
  /// 本 App 的菜单（弹出菜单层级，2026-12-11）同别的 App 的菜单一样录；装饰窗口、状态栏层级的、没在白名单里的类（和挂在它们
  /// 上面的）、工具提示一律不列
  @Test func recordedOwnWindowsAreWhitelistedPanels() {
    func window(
      _ id: CGWindowID, _ className: String, level: NSWindow.Level = .floating,
      visible: Bool = true, alpha: CGFloat = 1, parent: CGWindowID? = nil
    ) -> ScreenCapture.OwnWindow {
      ScreenCapture.OwnWindow(
        id: id, className: className, level: level.rawValue, isVisible: visible, alpha: alpha,
        parent: parent)
    }
    let recorded = ScreenCapture.recordedOwnWindows([
      window(1, "OverlayPanel"),
      window(2, "OverlayPanel", visible: false),  // 开过又收起的剪贴板面板
      window(3, "OverlayPanel", alpha: 0),
      window(4, "PinPanel", visible: false),  // 隐藏着的钉图
      window(5, "NSWindow", level: .normal, visible: false),  // 关着的设置窗
      window(6, "SheetPresentationWindow", level: .normal),  // 设置窗上的引导 / 速查表
      window(10, "NSPanel", level: .statusBar),  // 刘海岛、飞行卡片、常驻缩略图、录屏边框
      window(11, "NSStatusBarWindow", level: .statusBar),  // 菜单栏图标、停止项
      window(
        12, "SelectionOverlay",
        level: NSWindow.Level(rawValue: NSWindow.Level.popUpMenu.rawValue + 1)),
      window(13, "ScrollCapturePanel"),
      window(14, "NSMenuWindowManagerWindow", level: .popUpMenu),
      window(15, "NSToolTipPanel", level: .normal),
      window(16, "_NSPopoverWindow"),
      window(17, "NSPanel"),  // 以后新加的普通面板默认不进画面
      window(18, "OverlayPanel", level: .statusBar),
      window(20, "_NSAlertPanel", level: .normal, parent: 5),  // 设置窗里「清空所有普通历史？」
      window(21, "_NSAlertPanel", level: .floating, parent: 1),  // 翻译浮窗里「清空翻译历史？」
      window(22, "_NSPopoverWindow", level: .normal, parent: 5),
      window(23, "_NSAlertPanel", level: .normal, parent: 6),  // 引导 sheet 上再弹的确认框
      window(24, "_NSAlertPanel", level: .normal, parent: 23),  // 再套一层
      window(25, "NSOpenPanel", level: .modalPanel),  // 设置 › 截图「更改…」
      window(26, "NSSavePanel", level: .modalPanel),  // 截图另存为
      window(30, "_NSPopoverWindow", parent: 17),  // 挂在不录的面板上：不录
      window(31, "_NSAlertPanel", level: .statusBar, parent: 5),
      window(32, "NSToolTipPanel", level: .normal, parent: 5),
      window(33, "NSMenuWindowManagerWindow", level: .normal, parent: 5),
      window(34, "_NSGlassEffectWindow", level: .popUpMenu),  // 27.3 的菜单（2026-12-21）
      window(35, "OverlayPanel", level: OverlayPanel.windowLevel),  // 抬到程序坞之上的浮层
    ])
    #expect(recorded == [1, 2, 3, 4, 5, 6, 14, 20, 21, 22, 23, 24, 25, 26, 34, 35])
  }

  /// 长截图照拍的自家窗口（2026-11-20：以前整个本 App 都滤掉，长截图拍不到设置窗）：设置窗、全部便签、截图历史这类普通窗口、
  /// 它们的 sheet、选文件 / 另存为框，和挂在上面的确认框、弹出框照拍；浮层（连同挂在它上面的）、钉图、浮动便签、那叠、
  /// 长截图自己的面板和边框、状态栏层级的都不拍
  /// 2026-12-14 用户：截图、录屏要拍得到刘海岛。打了记号的状态栏层级窗口（刘海岛、启动台、程序坞预览）截图留、录屏录，
  /// 长截图不拍；岛的「截图、录屏时藏起来」开着时 ownWindows 不给记号（inCaptures 是 false），照旧不留不录
  @Test func markedStatusWindowsAreInCaptures() {
    func window(
      _ id: CGWindowID, _ className: String, marked: Bool, visible: Bool = true, alpha: CGFloat = 1
    ) -> ScreenCapture.OwnWindow {
      ScreenCapture.OwnWindow(
        id: id, className: className, level: NSWindow.Level.statusBar.rawValue, isVisible: visible,
        alpha: alpha, inCaptures: marked)
    }
    let windows = [
      window(1, "IslandPanel", marked: true),
      window(2, "LaunchpadPanel", marked: true),
      window(3, "NSPanel", marked: true),  // 程序坞预览
      window(4, "NSPanel", marked: false),  // 飞行卡片、常驻缩略图、边框：照旧不进
      window(5, "IslandPanel", marked: false),  // 「截图、录屏时藏起来」开着
      window(6, "LaunchpadPanel", marked: true, visible: false),  // 收起着
      window(7, "NSPanel", marked: true, alpha: 0),  // 全屏时藏起来的岛（全透明）
    ]
    #expect(ScreenCapture.keptOwnWindows(windows) == [1, 2, 3])
    // 录屏不看可见不可见（开录后露出来照样录）
    #expect(ScreenCapture.recordedOwnWindows(windows) == [1, 2, 3, 6, 7])
    #expect(ScreenCapture.scrolledOwnWindows(windows).isEmpty)
  }

  /// 拍进冻结帧的启动台（状态栏层级、盖满整屏）进悬停列表、排在最前，盖住后面的窗口；没列进 raised 的同层自家窗口照旧不收
  @Test func raisedOwnWindowsJoinHoverList() {
    func window(_ rect: CGRect, layer: Int, pid: Int32, id: Int) -> [String: Any] {
      [
        kCGWindowBounds as String: rect.dictionaryRepresentation, kCGWindowLayer as String: layer,
        kCGWindowOwnerPID as String: pid, kCGWindowNumber as String: id,
      ]
    }
    let info = [
      window(CGRect(x: 0, y: 0, width: 1512, height: 982), layer: 25, pid: 42, id: 8),  // 启动台
      window(CGRect(x: 600, y: 0, width: 300, height: 40), layer: 25, pid: 42, id: 9),  // 刘海岛
      window(CGRect(x: 100, y: 100, width: 400, height: 300), layer: 0, pid: 7, id: 3),
    ]
    let windows = ScreenCapture.windowFrames(
      info, ownPID: 42, keeping: [8, 9], primaryHeight: 982, raised: [8])
    #expect(windows.map(\.id) == [8, 3])
    #expect(windows.first?.frame == CGRect(x: 0, y: 0, width: 1512, height: 982))
    // 别的 App 的状态栏层级窗口不因为窗口号撞上而进来
    #expect(
      ScreenCapture.windowFrames(info, ownPID: 1, keeping: [], primaryHeight: 982, raised: [8])
        .map(\.id) == [3])
  }

  @Test func scrolledOwnWindowsAreOrdinaryWindows() {
    func window(
      _ id: CGWindowID, _ className: String, level: NSWindow.Level = .normal,
      parent: CGWindowID? = nil
    ) -> ScreenCapture.OwnWindow {
      ScreenCapture.OwnWindow(
        id: id, className: className, level: level.rawValue, isVisible: true, alpha: 1,
        parent: parent)
    }
    let kept = ScreenCapture.scrolledOwnWindows([
      window(1, "NSWindow"),  // 设置窗 / 全部便签 / 截图历史
      window(2, "SheetPresentationWindow"),  // 设置窗上的引导、速查表
      window(3, "_NSAlertPanel", parent: 1),  // 设置窗里的确认框
      window(4, "_NSPopoverWindow", parent: 2),
      window(5, "NSSavePanel", level: .modalPanel),
      window(10, "OverlayPanel", level: .floating),  // 固定着的剪贴板面板
      window(11, "_NSAlertPanel", level: .floating, parent: 10),
      window(12, "PinPanel", level: .floating),  // 压在选区上时淡到 0.3 让开
      window(13, "NoteFloatPanel", level: .floating),
      window(14, "NoteDeckPanel", level: .floating),
      window(15, "ScrollCapturePanel", level: .floating),
      window(16, "NSPanel", level: .statusBar),  // 选区边框
      window(17, "NSStatusBarWindow", level: .statusBar),
    ])
    #expect(kept == [1, 2, 3, 4, 5])
  }

  /// 截图遮罩开着时浮层不因失焦 / 点击收起；遮罩收起（orderOut）后照常。
  /// 遮罩放在屏外 (-20000, -20000) 只 orderFront、不 makeKey：不遮屏、不抢键盘
  @Test func selectionOverlayKeepsPanelsOpen() throws {
    let screen = try #require(NSScreen.screens.first)
    let context = try #require(
      CGContext(
        data: nil, width: 4, height: 4, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    let overlay = SelectionOverlay(
      shot: ScreenCapture.Shot(screen: screen, image: try #require(context.makeImage())),
      session: SelectionSession(mode: .capture))
    overlay.setFrame(NSRect(x: -20000, y: -20000, width: 40, height: 40), display: false)
    let other = NSWindow()
    #expect(!OverlayPanel.isSelectingRegion(in: [overlay, other]))
    overlay.orderFrontRegardless()
    #expect(OverlayPanel.isSelectingRegion(in: [other, overlay]))
    #expect(!OverlayPanel.isSelectingRegion(in: [other]))
    overlay.orderOut(nil)
    #expect(!OverlayPanel.isSelectingRegion(in: [overlay, other]))
  }

  @Test func handlesResizeAndMove() {
    let bounds = CGRect(x: 0, y: 0, width: 500, height: 400)
    let rect = CGRect(x: 100, y: 100, width: 200, height: 100)
    #expect(RegionSelector.handle(at: CGPoint(x: 302, y: 199), in: rect) == .topRight)
    #expect(RegionSelector.handle(at: CGPoint(x: 200, y: 100), in: rect) == .bottom)
    #expect(RegionSelector.handle(at: CGPoint(x: 200, y: 150), in: rect) == nil)
    // 整条边都能拖：离手柄远的边上、边外 8 点内都算；再远就不算
    #expect(RegionSelector.handle(at: CGPoint(x: 140, y: 200), in: rect) == .top)
    #expect(RegionSelector.handle(at: CGPoint(x: 140, y: 207), in: rect) == .top)
    #expect(RegionSelector.handle(at: CGPoint(x: 140, y: 209), in: rect) == nil)
    #expect(RegionSelector.handle(at: CGPoint(x: 96, y: 130), in: rect) == .left)
    // 边内的带可以收窄（小选区中间留给平移）
    #expect(RegionSelector.handle(at: CGPoint(x: 140, y: 195), in: rect, inner: 3) == nil)
    // 右边拖过左边：翻过去；只动这条边
    #expect(
      RegionSelector.resized(rect, .right, to: CGPoint(x: 50, y: 999), within: bounds)
        == CGRect(x: 50, y: 100, width: 50, height: 100))
    // 角：两条边一起动，点先夹进屏内
    #expect(
      RegionSelector.resized(rect, .topLeft, to: CGPoint(x: -20, y: 450), within: bounds)
        == CGRect(x: 0, y: 100, width: 300, height: 300))
    // 拖到和对边重合：至少 1 点
    #expect(
      RegionSelector.resized(rect, .top, to: CGPoint(x: 0, y: 100), within: bounds).height == 1)
    // 选区贴着屏幕上边，把下边拖到最上沿：补出的 1 点留在屏内（越界的选区裁不出图，↩ 会静默取消）
    let top = CGRect(x: 0, y: 300, width: 500, height: 100)
    #expect(
      RegionSelector.resized(top, .bottom, to: CGPoint(x: 0, y: 400), within: bounds)
        == CGRect(x: 0, y: 399, width: 500, height: 1))
    // 平移（方向键、拖动）整块留在屏内
    #expect(
      RegionSelector.moved(rect, by: CGSize(width: 1000, height: -1000), within: bounds)
        == CGRect(x: 300, y: 0, width: 200, height: 100))
  }

  /// 放大镜让开正在拖的选区（2026-12-30）：平时右下、靠屏幕边翻面；会压住选区时换到第一个压不到的角
  @Test func magnifierKeepsOffTheSelection() {
    let bounds = CGRect(x: 0, y: 0, width: 1000, height: 800)
    let size = CGSize(width: 120, height: 160)
    func side(_ x: CGFloat, _ y: CGFloat, _ selection: CGRect? = nil) -> [Bool] {
      let side = SelectionView.magnifierSide(
        mouse: CGPoint(x: x, y: y), size: size, bounds: bounds, avoiding: selection)
      return [side.left, side.above]
    }
    #expect(side(500, 400) == [false, false])
    #expect(side(950, 50) == [true, true])
    let box = CGRect(x: 300, y: 300, width: 400, height: 200)
    #expect(side(700, 300, box) == [false, false])  // 往右下拖：本来就在外面
    #expect(side(300, 500, box) == [true, false])  // 往左上拖：翻到左边
    #expect(side(500, 500, box) == [false, true])  // 拖上边：翻到上面
    #expect(side(300, 400, box) == [true, false])  // 拖左边
    // 左边放不下（选区贴着屏幕左边）：上面放得下就去上面；四个角都不行（快占满屏）照旧只看屏幕边
    #expect(side(0, 500, CGRect(x: 0, y: 300, width: 400, height: 200)) == [false, true])
    #expect(side(0, 800, bounds) == [false, false])
  }

  @Test func lastRegionPlacement() {
    let screens = [
      CGRect(x: 0, y: 0, width: 1512, height: 982),
      CGRect(x: 1512, y: 0, width: 1920, height: 1080),
    ]
    // 大部分在外接屏：放到外接屏，夹掉越界的部分，换成屏内坐标
    let placed = RegionSelector.placement(
      of: CGRect(x: 1400, y: 100, width: 400, height: 200), in: screens)
    #expect(placed?.index == 1)
    #expect(placed?.rect == CGRect(x: 0, y: 100, width: 288, height: 200))
    // 外接屏拔掉后落在屏外
    #expect(
      RegionSelector.placement(of: CGRect(x: 5000, y: 0, width: 10, height: 10), in: screens) == nil
    )
  }

  @Test func freezingOnlyThePointerScreen() {
    // 只冻结鼠标所在的屏幕（2026-12-20）：默认关；冻鼠标那块（含上边），截取上次区域时冻上次区域那块，都对不上时 nil = 每块屏
    #expect(Prefs.defaults[Prefs.captureFreezesPointerScreen] as? Bool == false)
    let screens = [
      CGRect(x: 0, y: 0, width: 1512, height: 982),
      CGRect(x: 1512, y: 0, width: 1920, height: 1080),
    ]
    #expect(
      ScreenCapture.frozenScreen(mouse: CGPoint(x: 100, y: 100), region: nil, in: screens) == 0)
    #expect(
      ScreenCapture.frozenScreen(mouse: CGPoint(x: 2000, y: 1080), region: nil, in: screens) == 1)
    #expect(
      ScreenCapture.frozenScreen(
        mouse: CGPoint(x: 100, y: 100), region: CGRect(x: 1400, y: 100, width: 400, height: 200),
        in: screens) == 1)
    // 上次区域已经不在任何屏上：按鼠标
    #expect(
      ScreenCapture.frozenScreen(
        mouse: CGPoint(x: 100, y: 100), region: CGRect(x: 5000, y: 0, width: 10, height: 10),
        in: screens) == 0)
    #expect(
      ScreenCapture.frozenScreen(mouse: CGPoint(x: 9000, y: 0), region: nil, in: screens) == nil)
  }

  @Test func magnifierSamplesSRGB() throws {
    // 上半红、下半蓝（sRGB）：按左上原点取像素，色值按 sRGB 原样读出；靠边时超出图的部分补黑、中心仍是该像素
    let image = try Self.image(size: 20) { context in
      context.setFillColor(
        CGColor(srgbRed: 0x34 / 255, green: 0x78 / 255, blue: 0xF6 / 255, alpha: 1))
      context.fill(CGRect(x: 0, y: 0, width: 20, height: 10))
      context.setFillColor(CGColor(srgbRed: 1, green: 0, blue: 0, alpha: 1))
      context.fill(CGRect(x: 0, y: 10, width: 20, height: 10))
    }
    #expect(SelectionView.sample(image, x: 10, y: 15, size: 15)?.hex == "#3478F6")
    let corner = try #require(SelectionView.sample(image, x: 0, y: 2, size: 15))
    #expect(corner.hex == "#FF0000")
    #expect(corner.image.width == 15 && corner.image.height == 15)
    // 放大的图也是正的：顶上 5 行、左边 7 列在图外（黑），其余是红
    let pixels = try #require(corner.image.dataProvider?.data as Data?)
    let red = { (row: Int, column: Int) in pixels[row * corner.image.bytesPerRow + column * 4] }
    #expect(red(0, 10) == 0 && red(4, 10) == 0 && red(5, 10) == 255)
    #expect(red(10, 6) == 0 && red(10, 7) == 255)
  }

  // 文件名规则：中英写法都认；不能当文件名的字符换掉、不变成隐藏文件、不超长；认不出的花括号留着；空的用默认；
  // App 名里带花括号也不会再换一遍
  @Test func fileNameRules() throws {
    let date = try #require(
      Calendar.current.date(
        from: DateComponents(year: 2026, month: 9, day: 4, hour: 8, minute: 5, second: 3)))
    func name(_ rule: String, app: String? = "备忘录") -> String {
      ShotFileName.name(rule: rule, date: date, app: app)
    }
    #expect(name("") == "截图 2026-09-04 08.05.03")
    #expect(name(ShotFileName.standard) == name(""))
    #expect(name("{App} {date}") == "备忘录 2026-09-04")
    #expect(name("{年}{month}{日}-{Hour}{分}{second}") == "20260904-080503")
    #expect(name("{App} {日期}", app: nil) == "2026-09-04")
    #expect(name("a/b:c|d\n{谁}") == "a-b-c-d-{谁}")
    #expect(name("../../x") == "-..-x")
    #expect(name(" .. ") == name("") && name("{App}", app: nil) == name(""))
    #expect(name("{App}", app: "{日期}") == "{日期}")
    #expect(name(String(repeating: "长", count: 200)).utf8.count == 198)
    for token in ShotFileName.Token.allCases {
      #expect(!name("{\(token.title.chinese)}").contains("{"))
      #expect(!name("{\(token.title.english)}").contains("{"))
    }
  }

  @Test func quickSaveNamesNeverOverwrite() throws {
    let directory = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)
    try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: directory) }
    let date = try #require(
      Calendar.current.date(
        from: DateComponents(year: 2026, month: 9, day: 4, hour: 8, minute: 5, second: 3)))
    let first = ScreenshotOutput.availableURL(in: directory, date: date)
    #expect(first.lastPathComponent == "截图 2026-09-04 08.05.03.png")
    try Data().write(to: first)
    // 同一秒再存一张：追加序号（旧版会覆盖前一张，§11 #46）
    #expect(
      ScreenshotOutput.availableURL(in: directory, date: date).lastPathComponent
        == "截图 2026-09-04 08.05.03 2.png")
    // 录屏存进同一个目录：前缀、扩展名换掉，重名同样追加序号
    let video = ScreenshotOutput.availableURL(in: directory, date: date, prefix: "录屏", ext: "mp4")
    #expect(video.lastPathComponent == "录屏 2026-09-04 08.05.03.mp4")
    try Data().write(to: video)
    #expect(
      ScreenshotOutput.availableURL(in: directory, date: date, prefix: "录屏", ext: "mp4")
        .lastPathComponent == "录屏 2026-09-04 08.05.03 2.mp4")
  }

  // 截图拷贝为 PNG 文件（2026-11-06 拍板）：默认图像，没存过、认不出来都按图像；拷成文件的那份放在拖出目录的新子文件夹里，
  // 名字照快速保存或用给的；剪贴板里先承诺、读的时候才写；换日时只删一天以前的（钟往回调过、时间比现在还晚的不删）
  @Test func copyAsFile() async throws {
    #expect(Prefs.defaults[Prefs.screenshotCopyAs] as? String == "image")
    let suite = TestDefaults.name("kitty-test-copy-as")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    #expect(!Prefs.copiesShotAsFile(defaults))
    defaults.set("file", forKey: Prefs.screenshotCopyAs)
    #expect(Prefs.copiesShotAsFile(defaults))
    defaults.set("什么", forKey: Prefs.screenshotCopyAs)
    #expect(!Prefs.copiesShotAsFile(defaults))

    // 拷成文件那一份放哪：拖出目录里每次一个新子文件夹（拖进废纸篓许可那一条认得它），名字照快速保存或用给的
    let named = ScreenshotOutput.copyFileURL(name: "截图 2026-11-06 14.03.22.png")
    let fresh = ScreenshotOutput.copyFileURL(name: nil, format: .init())
    defer {
      for url in [named, fresh] {
        try? FileManager.default.removeItem(at: url.deletingLastPathComponent())
      }
    }
    #expect(named.lastPathComponent == "截图 2026-11-06 14.03.22.png")
    #expect(fresh.lastPathComponent.hasPrefix("截图 ") && fresh.pathExtension == "png")
    #expect(named.deletingLastPathComponent() != fresh.deletingLastPathComponent())
    #expect(ShotHistory.isDisposable(named) && ShotHistory.isDisposable(fresh))
    #expect(ScreenshotOutput.Copied.file(named).detail == "截图 2026-11-06 14.03.22.png")
    #expect(ScreenshotOutput.Copied.image.detail == nil)

    // 按下拷贝时剪贴板里只承诺一个文件：没人读就不写盘；有人读了当场编码写好、给 URL；后台编好的那份晚到就不再写
    // （临时的具名剪贴板，不碰系统剪贴板）
    let context = try #require(
      CGContext(
        data: nil, width: 4, height: 4, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpaceCreateDeviceRGB(),
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    context.setFillColor(red: 1, green: 0, blue: 0, alpha: 1)
    context.fill(CGRect(x: 0, y: 0, width: 4, height: 4))
    let image = try #require(context.makeImage())
    let pasteboard = NSPasteboard(name: .init("kitty-test-offer-\(UUID().uuidString)"))
    defer { pasteboard.releaseGlobally() }
    let offer = ScreenshotOutput.FileOffer(
      url: named, source: .image(image, scale: 2), format: .init())
    let item = NSPasteboardItem()
    item.setDataProvider(offer, forTypes: [.fileURL])
    pasteboard.clearContents()
    pasteboard.writeObjects([item])
    #expect(!FileManager.default.fileExists(atPath: named.path))
    #expect(pasteboard.string(forType: .fileURL) == named.absoluteString)
    let written = try Data(contentsOf: named)
    let source = try #require(CGImageSourceCreateWithData(written as CFData, nil))
    #expect(CGImageSourceGetType(source) as String? == UTType.png.identifier)
    #expect(await offer.fulfill(Data([1, 2, 3])))  // 已经写好：不再写
    #expect(try Data(contentsOf: named) == written)
    // 后台先编好：写的就是这一份
    let png = Data([0x89, 0x50, 0x4E, 0x47])
    let early = ScreenshotOutput.FileOffer(url: fresh, source: .png(png), format: .init())
    #expect(await early.fulfill(png))
    #expect(try Data(contentsOf: fresh) == png)

    let now = Date(timeIntervalSinceReferenceDate: 800_000_000)
    let old = URL(filePath: "/tmp/old")
    let recent = URL(filePath: "/tmp/recent")
    let future = URL(filePath: "/tmp/future")
    let stale = ShotShelf.stale(
      [
        (old, now.addingTimeInterval(-25 * 3600)), (recent, now.addingTimeInterval(-23 * 3600)),
        (future, now.addingTimeInterval(3600)),
      ], now: now)
    #expect(stale == [old])
  }

  /// 甩走的缩略图一定会交回去（手感 F2 评审 1）：整扇窗口出了屏 display link 就不回调，靠 1.5 s 的兜底；
  /// 这里的窗口根本没摆上屏（也就是回调不来的情形），照样在 2.5 s 内交回去
  @MainActor @Test func flungCardAlwaysFinishes() async {
    let panel = NSPanel(
      contentRect: CGRect(x: -40000, y: -40000, width: 120, height: 80), styleMask: [.borderless],
      backing: .buffered, defer: true)
    panel.contentView = NSView()
    let mover = ShelfMover(panel: panel)
    mover.place(at: panel.frame.origin)
    let finished = FlingFlag()
    mover.fling(velocity: 1000, past: 10_000) { finished.on = true }
    for _ in 0..<50 where !finished.on { try? await Task.sleep(for: .milliseconds(50)) }
    #expect(finished.on)
    mover.stop()
  }

  /// 钉图的触控板捏合（PinPinch，2026-12-12）：两指张开 / 收拢跟着间距缩放，开始那一帧交回落指以来的全部变化；两指一起滑时
  /// 间距抖一下不算；三根手指、换了手指从头认。框架线程上攒着的倍数只投一次回主线程，取走的是连乘
  @Test func pinPinchFromTouchpadFingers() {
    func frame(_ points: [(Int32, Double, Double)]) -> TouchFrame {
      TouchFrame(time: 0, touches: points.map { TouchPoint(id: $0.0, x: $0.1, y: $0.2, state: 4) })
    }
    // 张开：间距 0.20 → 0.30，每帧 +0.01，第 1 帧（+5%）开始
    func spread(_ step: Int) -> TouchFrame {
      let half = (0.20 + Double(step) * 0.01) / 2
      return frame([(1, 0.5 - half, 0.5), (2, 0.5 + half, 0.5)])
    }
    var recognizer = PinPinchRecognizer()
    var total = 1.0
    var first: Int?
    for step in 0...10 {
      guard let factor = recognizer.feed(spread(step)) else { continue }
      total *= factor
      first = first ?? step
    }
    #expect(first == 1)
    #expect(abs(total - 1.5) < 0.0001)
    // 收拢：0.40 → 0.36
    var pinch = PinPinchRecognizer()
    #expect(pinch.feed(frame([(1, 0.3, 0.5), (2, 0.7, 0.5)])) == nil)
    #expect(
      pinch.feed(frame([(1, 0.32, 0.5), (2, 0.68, 0.5)])).map { abs($0 - 0.9) < 0.0001 } == true)
    // 换了手指：从头认
    #expect(pinch.feed(frame([(3, 0.32, 0.5), (4, 0.68, 0.5)])) == nil)
    // 两指一起往上滑，间距在 0.20 / 0.21 之间抖（变了 5%，但中点挪得更远）：不缩放
    var scroll = PinPinchRecognizer()
    for step in 0...20 {
      let y = 0.2 + Double(step) * 0.02
      let half = (step % 2 == 0 ? 0.20 : 0.21) / 2
      #expect(scroll.feed(frame([(1, 0.5 - half, y), (2, 0.5 + half, y)])) == nil, "第 \(step) 帧")
    }
    // 三根手指：不认
    var three = PinPinchRecognizer()
    for step in 0...5 {
      let half = (0.20 + Double(step) * 0.02) / 2
      #expect(
        three.feed(frame([(1, 0.5 - half, 0.5), (2, 0.5 + half, 0.5), (3, 0.5, 0.7)])) == nil)
    }

    let posts = Mutex(0)
    let tracker = PinPinchTracker(post: { posts.withLock { $0 += 1 } })
    for step in 0...10 { tracker.feed(device: 7, frame: spread(step)) }
    #expect(posts.withLock { $0 } == 1)
    #expect(abs(tracker.take() - 1.5) < 0.0001)
    #expect(tracker.take() == 1)
    tracker.feed(device: 7, frame: spread(11))
    #expect(posts.withLock { $0 } == 2, "取走以后再来的又投一次")
  }

  /// 角落缩略图横扫（手感 F2）：往右 1:1、往左越拉越沉不超过 50；手速按最近 80 ms 算、停住再松手是 0；
  /// 拖过 50 点、或过 16 点且手速到 500 点/秒算甩走，轻轻一碰不算
  @Test func shelfSwipe() {
    #expect(ShelfMover.followed(30) == 30)
    #expect(ShelfMover.followed(0) == 0)
    let pulled = ShelfMover.followed(-100)
    #expect(pulled < -20 && pulled > -30)
    #expect(ShelfMover.followed(-10_000) > -ShelfMover.leftReach)
    // 弹回半路接着扫：反过来算回手指的距离
    for swipe: CGFloat in [-80, -20, 0, 35] {
      #expect(abs(ShelfMover.unfollowed(ShelfMover.followed(swipe)) - swipe) < 0.001)
    }

    typealias Sample = ShelfMover.Sample
    let moving = [Sample(time: 1.00, distance: 10), Sample(time: 1.04, distance: 30)]
    #expect(abs(ShelfMover.velocity(of: moving, at: 1.04) - 500) < 0.01)
    // 停了 0.1 s 再松手：这 80 ms 里只有松手那一下
    let held = moving + [Sample(time: 1.14, distance: 30)]
    #expect(ShelfMover.velocity(of: held, at: 1.14) == 0)
    #expect(ShelfMover.velocity(of: [], at: 1) == 0)

    #expect(ShelfMover.flings(51, velocity: 0))
    #expect(ShelfMover.flings(20, velocity: 600))
    #expect(!ShelfMover.flings(20, velocity: 300))
    #expect(!ShelfMover.flings(10, velocity: 2000))
    #expect(!ShelfMover.flings(-60, velocity: 0))
  }

  /// 存出去的文件（产品体检 C6）：默认原样给回那份 PNG；1 倍长宽按倍率缩、DPI 写 72；JPG 是 JPEG、透明处铺白、DPI 照倍率；
  /// 文件名换扩展名；两项默认关；读偏好用临时偏好域
  @Test func outputFormat() throws {
    // 16 × 8 像素、倍率 2：左半红、右半透明
    let context = try #require(
      CGContext(
        data: nil, width: 16, height: 8, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    context.setFillColor(CGColor(srgbRed: 1, green: 0, blue: 0, alpha: 1))
    context.fill(CGRect(x: 0, y: 0, width: 8, height: 8))
    let image = try #require(context.makeImage())
    let png = try #require(ScreenshotOutput.encode(image, scale: 2))
    #expect(ScreenshotOutput.exported(png, as: .init()) == png)

    func read(_ data: Data) throws -> (type: String?, image: CGImage, dpi: Double?) {
      let source = try #require(CGImageSourceCreateWithData(data as CFData, nil))
      let properties = CGImageSourceCopyPropertiesAtIndex(source, 0, nil) as? [CFString: Any]
      return (
        CGImageSourceGetType(source) as String?,
        try #require(CGImageSourceCreateImageAtIndex(source, 0, nil)),
        properties?[kCGImagePropertyDPIWidth] as? Double
      )
    }
    // 1 倍：8 × 4、72 DPI，照旧是 PNG、透明的还透明
    let small = try read(try #require(ScreenshotOutput.exported(png, as: .init(oneX: true))))
    #expect(small.type == UTType.png.identifier)
    #expect(small.image.width == 8 && small.image.height == 4 && small.dpi == 72)
    #expect(small.image.alphaInfo != .none && small.image.alphaInfo != .noneSkipLast)
    // JPG：原大小、144 DPI；右半透明处是白的（不是黑的）、左半还是红的
    let jpeg = try read(
      try #require(ScreenshotOutput.encode(image, scale: 2, as: .init(jpeg: true))))
    #expect(jpeg.type == UTType.jpeg.identifier)
    #expect(jpeg.image.width == 16 && jpeg.image.height == 8 && jpeg.dpi == 144)
    let rgba = try #require(
      CGContext(
        data: nil, width: 16, height: 8, bitsPerComponent: 8, bytesPerRow: 64,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    rgba.draw(jpeg.image, in: CGRect(x: 0, y: 0, width: 16, height: 8))
    let bytes = try #require(rgba.data).assumingMemoryBound(to: UInt8.self)
    let right = (0..<3).map { Int(bytes[4 * 64 + 15 * 4 + $0]) }  // 第 4 行最右一格
    let left = (0..<3).map { Int(bytes[4 * 64 + 1 * 4 + $0]) }  // 第 4 行左起第 2 格
    #expect(right.allSatisfy { $0 > 240 }, "透明处铺白：\(right)")
    #expect(left[0] > 200 && left[1] < 60 && left[2] < 60, "左半是红的：\(left)")
    // 1 倍 + JPG 一起
    let both = try read(
      try #require(ScreenshotOutput.exported(png, as: .init(jpeg: true, oneX: true))))
    #expect(both.type == UTType.jpeg.identifier && both.image.width == 8 && both.dpi == 72)
    // 1 倍对 1 倍屏的图不缩
    let plain = try read(
      try #require(ScreenshotOutput.encode(image, scale: 1, as: .init(oneX: true))))
    #expect(plain.image.width == 16)

    #expect(
      ScreenshotOutput.Format(jpeg: true).named("截图 2026-11-27 10.00.00.png")
        == "截图 2026-11-27 10.00.00.jpg")
    #expect(ScreenshotOutput.Format().named("截图.jpg") == "截图.png")
    #expect(
      ScreenshotOutput.Format(jpeg: true).type == .jpeg && ScreenshotOutput.Format().ext == "png")
    // 拷贝成图像只跟 1 倍
    #expect(ScreenshotOutput.Format(jpeg: true, oneX: true).forClipboard == .init(oneX: true))
    #expect(Prefs.defaults[Prefs.screenshotSavesJPEG] as? Bool == false)
    #expect(Prefs.defaults[Prefs.screenshotSavesOneX] as? Bool == false)
    let suite = TestDefaults.name("kitty-test")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    #expect(ScreenshotOutput.Format.current(defaults) == .init())
    defaults.set(true, forKey: Prefs.screenshotSavesJPEG)
    #expect(ScreenshotOutput.Format.current(defaults) == .init(jpeg: true))
    // 拷成文件那一份的名字跟格式
    let named = ScreenshotOutput.copyFileURL(name: nil, format: .init(jpeg: true))
    #expect(named.pathExtension == "jpg")
  }

  @Test func keepingColorsDropsTheShade() {
    // 框选时保持屏幕原色（2026-11-06）：平常待选 0.18、有洞 0.45；打开后都不压。默认关
    #expect(SelectionView.shadeAlpha(hasHole: false, keepsColors: false) == 0.18)
    #expect(SelectionView.shadeAlpha(hasHole: true, keepsColors: false) == 0.45)
    #expect(SelectionView.shadeAlpha(hasHole: false, keepsColors: true) == 0)
    #expect(SelectionView.shadeAlpha(hasHole: true, keepsColors: true) == 0)
    #expect(Prefs.defaults[Prefs.screenshotKeepsColors] as? Bool == false)
    // 悬停时识别窗口里的元素：同样默认关（2026-11-08 用户：两个都默认不打开）
    #expect(Prefs.defaults[Prefs.screenshotFindsElements] as? Bool == false)
    // 也认网页里的元素（2026-11-15 第三轮 B1）：会让别的 App 打开辅助功能，子开关默认关
    #expect(Prefs.defaults[Prefs.screenshotFindsWebElements] as? Bool == false)
  }

  @Test func annotationHitTesting() {
    let rectangle = Annotation(shape: .rectangle(CGRect(x: 100, y: 100, width: 200, height: 100)))
    #expect(rectangle.contains(CGPoint(x: 101, y: 150)))  // 左边线上
    #expect(!rectangle.contains(CGPoint(x: 200, y: 150)))  // 空心框里面点不中，免得挡住下面的标注
    #expect(!rectangle.contains(CGPoint(x: 90, y: 150)))
    let arrow = Annotation(shape: .arrow(from: CGPoint(x: 0, y: 0), to: CGPoint(x: 100, y: 100)))
    #expect(arrow.contains(CGPoint(x: 52, y: 48)))
    #expect(!arrow.contains(CGPoint(x: 60, y: 40)))
    let mosaic = Annotation(shape: .mosaic(CGRect(x: 0, y: 0, width: 50, height: 50)))
    #expect(mosaic.contains(CGPoint(x: 25, y: 25)))
    // 文字框从左上角往下长；占的范围再按字号留边（泰文声调等会画出框外）
    let frame = Annotation.textFrame("标注", origin: CGPoint(x: 10, y: 100), size: 20)
    #expect(frame.maxY == 100 && frame.minX == 10 && frame.height > 10)
    let text = Annotation(shape: .text("标注", origin: CGPoint(x: 10, y: 100)))
    #expect(text.bounds.contains(frame) && text.bounds.maxY > 100)
    #expect(text.contains(CGPoint(x: 15, y: 95)))
    #expect(!Annotation(shape: .rectangle(CGRect(x: 0, y: 0, width: 2, height: 40))).isMeaningful)
    #expect(!Annotation(shape: .text(" \n", origin: .zero)).isMeaningful)
  }

  @Test func shiftConstrainsShapes() {
    // ⇧：矩形变正方形（跟着拖的方向），箭头吸附到 45°
    #expect(
      Annotation.shape(
        for: .rectangle, from: CGPoint(x: 10, y: 10), to: CGPoint(x: 40, y: -5), constrained: true)
        == .rectangle(CGRect(x: 10, y: -20, width: 30, height: 30)))
    guard
      case .arrow(_, let end, _)? = Annotation.shape(
        for: .arrow, from: .zero, to: CGPoint(x: 100, y: 10), constrained: true)
    else { return #expect(Bool(false)) }
    #expect(abs(end.y) < 0.001 && abs(end.x - hypot(100, 10)) < 0.001)
    #expect(Annotation.shape(for: .text, from: .zero, to: .zero, constrained: false) == nil)
  }

  @Test func renderDrawsAnnotationsIntoTheSelection() throws {
    // 2x 白底图（视图 100×50 点）；选区是右半边，矩形左边线在 x = 60 点 → 选区图里 x = 20 像素
    let image = try Self.image(size: 200) { context in
      context.setFillColor(CGColor(gray: 1, alpha: 1))
      context.fill(CGRect(x: 0, y: 0, width: 200, height: 200))
    }
    let viewSize = CGSize(width: 100, height: 100)
    let rectangle = Annotation(
      shape: .rectangle(CGRect(x: 60, y: 20, width: 30, height: 60)),
      style: .init(color: .red, weight: .medium))
    let result = try #require(
      Annotation.render(
        [rectangle], over: image, pixelRect: CGRect(x: 100, y: 0, width: 100, height: 200),
        viewSize: viewSize))
    #expect(result.width == 100 && result.height == 200)
    let pixels = try #require(result.dataProvider?.data as Data?)
    // BGRA（premultipliedFirst + little endian）；第 100 行是图的正中
    let pixel = { (x: Int, y: Int) -> (red: UInt8, green: UInt8) in
      let offset = y * result.bytesPerRow + x * 4
      return (pixels[offset + 2], pixels[offset + 1])
    }
    #expect(pixel(20, 100) == (255, 59))  // 边线：#FF3B30
    #expect(pixel(50, 100) == (255, 255))  // 框里面还是白的
    #expect(pixel(5, 100) == (255, 255))
  }

  @Test func exportedShadowIsMeasuredInPoints() throws {
    // Quartz 在自建位图里按像素算阴影、不跟 CTM 走：render 不乘每点几像素的话，2x 导出的阴影只有屏幕上的一半。
    // 黑色矩形左边线外缘在 38 点，取 36–37 点那一列：1x、2x 一样深，而且确实有阴影
    func shadow(scale: Int) throws -> Int {
      let side = 100 * scale
      let image = try Self.image(size: side) { context in
        context.setFillColor(CGColor(gray: 1, alpha: 1))
        context.fill(CGRect(x: 0, y: 0, width: side, height: side))
      }
      let rectangle = Annotation(
        shape: .rectangle(CGRect(x: 40, y: 20, width: 40, height: 60)),
        style: .init(color: .black, weight: .medium))
      let result = try #require(
        Annotation.render(
          [rectangle], over: image, pixelRect: CGRect(x: 0, y: 0, width: side, height: side),
          viewSize: CGSize(width: 100, height: 100)))
      let pixels = try #require(result.dataProvider?.data as Data?)
      let row = 50 * scale  // 视图 y = 50 点
      let columns = (36 * scale)..<(37 * scale)
      return columns.map { Int(pixels[row * result.bytesPerRow + $0 * 4 + 1]) }.reduce(0, +)
        / columns.count
    }
    let one = try shadow(scale: 1)
    let two = try shadow(scale: 2)
    #expect(one < 250 && abs(one - two) <= 4, "1x \(one) / 2x \(two)")
  }

  @Test func mosaicHidesTextFromRecognition() async throws {
    // 打码后的合成图识别不出原来的字（修旧版把未打码的原图拿去识字，§11 #44）
    let image = try Self.render(["Secret password 12345"])
    let viewSize = CGSize(width: 600, height: 60)
    let full = CGRect(x: 0, y: 0, width: image.width, height: image.height)
    let plain = try #require(
      Annotation.render([], over: image, pixelRect: full, viewSize: viewSize))
    #expect(
      await OCR.recognizeLines(in: plain).map { OCR.text($0, joined: false) }?.contains("Secret")
        == true)
    let masked = try #require(
      Annotation.render(
        [Annotation(shape: .mosaic(CGRect(origin: .zero, size: viewSize)))], over: image,
        pixelRect: full, viewSize: viewSize))
    #expect(
      await OCR.recognizeLines(in: masked).map { OCR.text($0, joined: false) }?.contains("Secret")
        == false)
  }

  @Test func recognizesQRCode() async throws {
    let filter = CIFilter.qrCodeGenerator()
    filter.message = Data("https://example.com/kitty".utf8)
    let output = try #require(filter.outputImage?.transformed(by: .init(scaleX: 8, y: 8)))
    let image = try #require(CIContext().createCGImage(output, from: output.extent))
    #expect(await OCR.barcodes(in: image) == ["https://example.com/kitty"])
    #expect(await OCR.barcodes(in: try Self.render(["no code here"])).isEmpty)
  }

  /// 透明底的二维码（黑块、背景透明）垫了白底认得出；不透明的图不用垫（issue #109）
  @Test func recognizesQRCodeOnTransparentBackground() async throws {
    let filter = CIFilter.qrCodeGenerator()
    filter.message = Data("https://example.com/kitty".utf8)
    let mask = CIFilter.maskToAlpha()
    // 白的留下、黑的变透明：先反色，留下的是码块；再染成黑的
    mask.inputImage = filter.outputImage?.applyingFilter("CIColorInvert")
    let black = try #require(
      mask.outputImage?.applyingFilter(
        "CIColorMatrix",
        parameters: [
          "inputRVector": CIVector(x: 0, y: 0, z: 0, w: 0),
          "inputGVector": CIVector(x: 0, y: 0, z: 0, w: 0),
          "inputBVector": CIVector(x: 0, y: 0, z: 0, w: 0),
        ]
      ).transformed(by: .init(scaleX: 8, y: 8)))
    let image = try #require(CIContext().createCGImage(black, from: black.extent))
    let flat = try #require(await OCR.onWhite(image))
    #expect(await OCR.barcodes(in: flat) == ["https://example.com/kitty"])
    #expect(await OCR.onWhite(flat) == nil)
  }

  /// 访达右键「识别二维码」（issue #109）：正好一个网址才给「打开」按钮；按钮上的域名认得出真正去哪
  @Test func scannedCodesOfferOnlyOneWebLink() {
    func link(_ codes: String...) -> String? { AppDelegate.onlyWebLink(in: codes)?.absoluteString }
    #expect(link("https://example.com/a") == "https://example.com/a")
    #expect(link(" HTTP://EXAMPLE.COM/A\n") == "HTTP://EXAMPLE.COM/A")
    #expect(link("https://example.com/a", "WIFI:S:home;;") == "https://example.com/a")
    #expect(link("https://example.com/a", "https://example.com/a") == "https://example.com/a")
    #expect(link("https://example.com/a", "https://example.com/b") == nil)
    for code in [
      "", "6901234567892", "example.com", "https://", "看 https://example.com", "file:///etc/hosts",
      "javascript:alert(1)", "weixin://dl/pay", "tel:10086",
      "https://bank.example%2F.evil.test/", "https://a%E2%80%AEmoc.evil.test/",
      "https://a%0Ab.test/",
    ] {
      #expect(link(code) == nil, "\(code)")
    }
    func host(_ text: String) -> String? { URL(string: text).map(AppDelegate.hostLabel) }
    #expect(host("https://example.com/a") == "example.com")
    #expect(host("https://bank.example@evil.test/a") == "evil.test")
    #expect(host("https://例子.com/") == "xn--fsqu00a.com")
    let long = host("https://www.bank.example.\(String(repeating: "a", count: 60)).evil.test/")
    #expect(
      long?.count == 30 && long?.hasPrefix("…") == true && long?.hasSuffix(".evil.test") == true)
  }

  @MainActor @Test(arguments: [false, true])
  func copyPrefersBarcodesToText(liveText: Bool) async {
    let result = await AppDelegate.fastTextForCopy(
      codes: ["https://example.com/kitty", "12345"], liveText: liveText, visionPrepared: true
    ) {
      Issue.record("有条码就不用分析旁边的文字")
      return "caption"
    }
    guard case .codes(let text)? = result else {
      Issue.record("有条码应直接拷码，不该要求准备 Vision 文字模型")
      return
    }
    #expect(text == "https://example.com/kitty\n12345")
  }

  @MainActor @Test func successfulTranscriptDoesNotRequireVision() async {
    let result = await AppDelegate.fastTextForCopy(codes: [], liveText: true, visionPrepared: true)
    {
      " first line\nsecond line\n"
    }
    guard case .text(let text)? = result else {
      Issue.record("实况文本认出了字就不该再走 Vision")
      return
    }
    #expect(text == "first line\nsecond line")
  }

  /// 实况文本没认出字（空的、只有空白）也再用 Vision 认一遍（第七轮体检 E7：系统的实况文本服务坏了时对任何图都交回空）；
  /// 识字模型还没准备好时不退（没字的图别为它干等一分钟准备模型），照旧算没字
  @MainActor @Test(arguments: ["", " \t\n"])
  func emptyTranscriptFallsBackToVision(transcript: String) async {
    #expect(
      await AppDelegate.fastTextForCopy(codes: [], liveText: true, visionPrepared: true) {
        transcript
      } == nil)
    #expect(
      await AppDelegate.fastTextForCopy(codes: [], liveText: true, visionPrepared: false) {
        transcript
      } == .text(""))
  }

  @MainActor @Test func visionCopySkipsTranscript() async {
    let result = await AppDelegate.fastTextForCopy(codes: [], liveText: false, visionPrepared: true)
    {
      Issue.record("一行一行原样拷只有 Vision 给得出，不用实况文本")
      return "joined paragraphs"
    }
    #expect(result == nil)
  }

  /// 接起来开着用实况文本（它自己按段接好）；关着一行一行原样走 Vision，Vision 还没准备好时也先用实况文本（PR #45）
  @Test func liveTextOnlyWhenJoinedOrVisionNotPrepared() {
    #expect(AppDelegate.usesLiveText(joined: true, visionPrepared: true))
    #expect(AppDelegate.usesLiveText(joined: true, visionPrepared: false))
    #expect(AppDelegate.usesLiveText(joined: false, visionPrepared: false))
    #expect(!AppDelegate.usesLiveText(joined: false, visionPrepared: true))
  }

  /// 识字认出代码：一行一行、缩进和空行补回来。框照真的识字结果写（Menlo 26 pt，像素，左边界和行高都会歪一点；Vision 认不出
  /// 单独一个「}」，最后一行把 { 认成了 f）
  @Test func codeKeepsLinesAndIndentation() {
    func line(_ x: CGFloat, _ width: CGFloat, _ y: CGFloat, _ height: CGFloat, _ text: String)
      -> OCR.Line
    {
      OCR.Line(
        text: text,
        box: CGRect(
          x: x / 690, y: 1 - (y + height) / 568, width: width / 690, height: height / 568))
    }
    let swift = [
      line(38, 276, 46, 26, "import Foundation"), line(40, 256, 122, 24, "struct Counter {"),
      line(72, 210, 162, 22, "var value = 0"),
      line(70, 580, 236, 30, "mutating func add(_ n: Int) > Int f"),
      line(104, 291, 271, 31, "guard n > 0 else {"), line(134, 196, 314, 22, "return value"),
      line(104, 162, 390, 22, "value += n"), line(104, 194, 426, 24, "return value"),
    ]
    #expect(
      OCR.codeText(swift) == """
        import Foundation

        struct Counter {
          var value = 0

          mutating func add(_ n: Int) > Int f
            guard n > 0 else {
              return value

            value += n
            return value
        """)
    // 4 个空格一级，字之间多认出空格（load (path）时照样对得上
    let python = [
      line(38, 375, 44, 30, "def load (path, retries=3):"),
      line(98, 345, 78, 26, "for i in range (retries):"), line(153, 59, 115, 23, "try:"),
      line(211, 304, 144, 30, "with open (path) as f:"),
      line(272, 272, 180, 24, "return json. load (f)"),
      line(154, 290, 212, 27, "except OSError as e:"),
      line(214, 286, 246, 32, "print (\"retry\", i, e)"), line(98, 160, 282, 22, "return None"),
    ]
    #expect(
      OCR.codeText(python) == """
        def load (path, retries=3):
            for i in range (retries):
                try:
                    with open (path) as f:
                        return json. load (f)
                except OSError as e:
                    print ("retry", i, e)
            return None
        """)
    // 左右两块：只保住换行
    let split = swift.prefix(3) + [line(420, 100, 162, 22, "// 计数")]
    #expect(OCR.codeText(Array(split))?.contains("  ") == false)
  }

  /// 截图翻译哪几行算代码（2026-12-30）：注释不算（人话，要翻）；只有行尾分号的长句子不算
  @Test func codeLinesForTranslation() {
    for code in [
      "let total = items.count", "return value;", "$ git status", "user@mac ~ % ls -la",
      "<li>One</li>",
      "}", "foo.bar(baz);",
    ] { #expect(OCR.isCodeLine(code), "\(code)") }
    for prose in [
      "// reset the counter before the next run", "# install the dependencies",
      "<!-- shown only on phones -->", "* returns the number of items",
      "The seller shall deliver the goods within thirty days;", "甲方应于三十日内付款；",
      "% of users who came back", "Open Settings and choose General", "",
    ] { #expect(!OCR.isCodeLine(prose), "\(prose)") }
  }

  /// 字小才放大再认（纯函数）：1 倍屏上 11 像素的西文要，14 像素的不要；汉字 11 像素不要、8 像素要；图太大不要
  @Test func smallTextIsReadEnlarged() {
    let size = CGSize(width: 800, height: 400)
    func line(_ text: String, em: CGFloat) -> OCR.Line {
      // 宽按估字宽的那套反推：x 是 0.53，汉字是 1
      let units = text.unicodeScalars.reduce(CGFloat(0)) { $0 + ($1.value >= 0x2E80 ? 1 : 0.53) }
      return .init(
        text: text, box: CGRect(x: 0, y: 0, width: units * em / size.width, height: 0.04))
    }
    let latin = String(repeating: "x", count: 30)
    let han = String(repeating: "字", count: 20)
    func enlarges(_ lines: [OCR.Line], _ size: CGSize = size) -> Bool {
      OCR.readsBetterEnlarged(lines, imageSize: size)
    }
    #expect(enlarges([line(latin, em: 11)]))
    #expect(!enlarges([line(latin, em: 14)]))
    #expect(!enlarges([line(han, em: 11)]))
    #expect(enlarges([line(han, em: 8)]))
    #expect(enlarges([line(latin, em: 11), line(latin, em: 11), line(latin, em: 20)]))
    #expect(!enlarges([line(latin, em: 11), line(latin, em: 20)]))
    #expect(enlarges([]))
    #expect(!enlarges([], CGSize(width: 2880, height: 1800)))
  }

  /// 真的认一遍 11 像素的英文小字：原样认会错三成，放大再认一个字不差
  @Test func readsElevenPixelText() async throws {
    let text = [
      "Sign in to continue editing your shared documents",
      "Your changes will be saved automatically",
      "Choose a plan that works best for your whole team",
      "This action cannot be undone afterwards",
    ]
    let image = try Self.render(text, pitch: 22, size: 11, width: 420)
    let read = try #require(await OCR.recognizeLines(in: image)?.map(\.text))
    #expect(read == text)
  }

  @Test func recognizesCodeButNotProse() {
    #expect(OCR.looksLikeCode(["$ git status", "On branch main", "nothing to commit"]))
    #expect(
      OCR.looksLikeCode(["\"name\": \"kitty\",", "\"version\": \"1.2.3\",", "\"scripts\": 1"]))
    #expect(OCR.looksLikeCode(["<ul>", "<li>One</li>", "</ul>"]))
    #expect(OCR.looksLikeCode(["PORT=8080", "LOG_LEVEL=debug", "HOST=localhost"]))
    for prose in [
      ["The quick brown fox jumps", "over the lazy dog. It then", "returns home (again)."],
      ["会议时间：周三下午 3 点", "地点：三楼会议室", "议题：下一版的安排"],
      ["If you want to continue:", "1. Open Settings", "2. Choose General", "3. Turn it on"],
      ["$100 off today", "Free shipping on all orders", "Ends Sunday"],
      ["Name", "Date Modified", "Size", "Kind"], [],
    ] { #expect(!OCR.looksLikeCode(prose), "\(prose)") }
    #expect(OCR.codeText([]) == nil)
    // 只有一行命令：没有行距可算，照原样给（0.12.1 合并前会越界闪退）
    let box = CGRect(x: 0.1, y: 0.4, width: 0.5, height: 0.2)
    #expect(OCR.codeText([.init(text: "$ npm install", box: box)]) == "$ npm install")
  }

  /// 实况文本认出来像代码、Vision 又准备好了：交给 Vision（要行框）；没准备好照用实况文本的
  @Test func codeGoesToVision() async {
    for prepared in [true, false] {
      let result = await AppDelegate.fastTextForCopy(
        codes: [], liveText: true, visionPrepared: prepared
      ) { "$ git status\nOn branch main" }
      if prepared {
        #expect(result == nil)
      } else {
        #expect(result == .text("$ git status\nOn branch main"))
      }
    }
  }

  /// 识字慢时岛上说明「系统清掉了模型」只在磁盘快满时出（2026-11-26）；读不到可用空间不出
  @Test func rebuildHintOnlyWhenLowOnDisk() {
    #expect(AppDelegate.isLowOnDisk(free: 9_300_000_000))
    #expect(!AppDelegate.isLowOnDisk(free: AppDelegate.lowDiskBytes))
    #expect(!AppDelegate.isLowOnDisk(free: 117_000_000_000))
    #expect(!AppDelegate.isLowOnDisk(free: nil))
  }

  @MainActor @Test(arguments: [false, true])
  func unavailableOrFailedTranscriptRequestsVision(failed: Bool) async {
    let result = await AppDelegate.fastTextForCopy(codes: [], liveText: true, visionPrepared: true)
    {
      if failed { throw CocoaError(.featureUnsupported) }
      return nil
    }
    #expect(result == nil)
  }

  @MainActor @Test(arguments: [false, true])
  func cancelledAnalysisNeverRequestsFallbackOrCopiesLateText(throwsCancellation: Bool) async {
    let cancelled = await Task { @MainActor in
      let result = await AppDelegate.fastTextForCopy(
        codes: [], liveText: true, visionPrepared: true
      ) {
        if throwsCancellation { throw CancellationError() }
        withUnsafeCurrentTask { $0?.cancel() }
        return "late transcript"
      }
      if case .cancelled? = result { return true }
      return false
    }.value
    #expect(cancelled)
  }

  @Test func joiningLinesKeepsCJKTight() {
    #expect(OCR.joiningLines("第一行文字\n接着第二行") == "第一行文字接着第二行")
    #expect(OCR.joiningLines("hello\nworld") == "hello world")
    // Windows 换行的空行也分段（对标排查 translate-A7）
    #expect(OCR.joiningLines("a\r\n\r\nb", paragraphSeparator: "\n\n") == "a\n\nb")
    #expect(OCR.joiningLines("a\r\rb") == "a\nb")
    #expect(OCR.joiningLines("an exam-\nple") == "an example")
    #expect(OCR.joiningLines("中文\nEnglish") == "中文English")
    #expect(OCR.joiningLines("한국어\n텍스트") == "한국어 텍스트")
    // 空行是段落分隔（体检 A32）：段内接起来，段间保留（翻译送出时是一个空行）
    #expect(OCR.joiningLines("第一行\r\n  second line \n\n第三行") == "第一行second line\n第三行")
    #expect(
      OCR.joiningLines("Hello\nworld\n\nfoo\nbar", paragraphSeparator: "\n\n")
        == "Hello world\n\nfoo bar")
    // 中文三行直接连、不插空格；中英混排；连字符后是大写的复合词留着连字符、不加空格
    #expect(OCR.joiningLines("提供了\n声明 App\n界面") == "提供了声明 App界面")
    #expect(OCR.joiningLines("State-\nOf-the-art") == "State-Of-the-art")
    #expect(OCR.joiningLines("price -\nfive") == "price - five")  // 前面是空格的是破折号
  }

  /// 按行框切段（体检 A32）：间距大于 1.2 倍中位行高、或上一行是句末短行时断段；往回跳（换栏）也断；
  /// 段内按 joinLine 接，识字段间 \n、截图翻译段间 \n\n
  @Test func paragraphsFromLineBoxes() {
    func line(_ text: String, top: CGFloat, width: CGFloat = 0.8, x: CGFloat = 0.1) -> OCR.Line {
      OCR.Line(text: text, box: CGRect(x: x, y: top - 0.05, width: width, height: 0.05))
    }
    // 两段英文：行距 0.02，段间空一行（0.08 > 1.2 × 0.05）
    let twoParagraphs = [
      line("The quick brown fox", top: 0.9), line("jumps over the dog", top: 0.83),
      line("A second paragraph", top: 0.68), line("starts here", top: 0.61),
    ]
    #expect(
      OCR.paragraphs(twoParagraphs) == [
        ["The quick brown fox", "jumps over the dog"], ["A second paragraph", "starts here"],
      ])
    #expect(
      OCR.text(twoParagraphs, joined: true, separator: "\n\n")
        == "The quick brown fox jumps over the dog\n\nA second paragraph starts here")
    #expect(OCR.text(twoParagraphs, joined: false).split(separator: "\n").count == 4)
    // 单段中文、一行一行挨着：接成一行、不插空格
    let chinese = [line("敏捷的棕色狐狸", top: 0.9), line("跳过了懒狗", top: 0.83)]
    #expect(OCR.text(chinese, joined: true) == "敏捷的棕色狐狸跳过了懒狗")
    // 行距一样，但上一行以句号结尾且明显短（段落最后一行）：断段
    let shortLast = [
      line("This is a long line of text", top: 0.9), line("that ends here.", top: 0.83, width: 0.3),
      line("Next paragraph line", top: 0.76), line("continues on", top: 0.69),
    ]
    #expect(OCR.paragraphs(shortLast).count == 2)
    // 以句号结尾但不短（满行）：不断
    let fullLine = [line("A sentence that fills the line.", top: 0.9), line("And more", top: 0.83)]
    #expect(OCR.paragraphs(fullLine).count == 1)
    // 英文连字符接回；换栏（下一行跑到上面去了）断开
    let columns = [
      line("an exam-", top: 0.5, x: 0.05), line("ple of text", top: 0.43, x: 0.05),
      line("right column", top: 0.9, x: 0.55),
    ]
    #expect(OCR.text(columns, joined: true) == "an example of text\nright column")
    #expect(OCR.paragraphs([]).isEmpty)
  }

  /// Vision 在行内代码块、单独的项目符号处把一行拆成几块（2026-11-06 截图翻译排版问题，坐标取自那张 GitHub 文档截图）：
  /// 挨着的同一行碎块接回一行；隔得远的（并排的另一栏）、下一行的不接
  @Test func fragmentsOfOneRowMergeBack() {
    let size = CGSize(width: 1231, height: 1034)
    // 像素、原点左上 → Vision 的归一化、原点左下
    func line(_ text: String, x: ClosedRange<CGFloat>, y: ClosedRange<CGFloat>) -> OCR.Line {
      OCR.Line(
        text: text,
        box: CGRect(
          x: x.lowerBound / size.width, y: (size.height - y.upperBound) / size.height,
          width: (x.upperBound - x.lowerBound) / size.width,
          height: (y.upperBound - y.lowerBound) / size.height))
    }
    let merged = OCR.mergingRows(
      [
        line("•", x: 69...93, y: 129...153),
        line("total_comments_evaluated : The number of", x: 114...1229, y: 123...165),
        line("checked to see whether", x: 101...889, y: 173...208),
        line("(e.g., high, medium", x: 99...405, y: 635...670),
        line("low ), review tier (e.g., lite ,", x: 443...883, y: 629...671),
        line("balanced,", x: 875...1051, y: 631...668),
        line("max ),", x: 1059...1154, y: 635...668),
      ], imageSize: size)
    #expect(
      merged.map(\.text) == [
        "• total_comments_evaluated : The number of", "checked to see whether",
        "(e.g., high, medium low ), review tier (e.g., lite , balanced, max ),",
      ])
    // 框是并集
    #expect(abs(merged[2].box.minX * size.width - 99) < 0.5)
    #expect(abs(merged[2].box.maxX * size.width - 1154) < 0.5)
    // Vision 先给字、后给左边的记号：照样按左右顺序接
    let reversed = OCR.mergingRows(
      [line("item text", x: 114...600, y: 123...165), line("•", x: 69...93, y: 129...153)],
      imageSize: size)
    #expect(reversed.map(\.text) == ["• item text"])
    // 并排两栏（栏间距三倍行高）：不接
    let columns = OCR.mergingRows(
      [
        line("left column", x: 20...500, y: 100...140),
        line("right column", x: 620...1200, y: 100...140),
      ], imageSize: size)
    #expect(columns.count == 2)
  }

  /// 列表项另起一段（间距不到 1.2 倍行高也断）；记号要像记号：`-5` 这种负数、`3.14` 不算
  @Test func listItemsStartNewParagraphs() {
    func line(_ text: String, top: CGFloat) -> OCR.Line {
      OCR.Line(text: text, box: CGRect(x: 0.1, y: top - 0.05, width: 0.8, height: 0.05))
    }
    let items = [
      line("• first item that wraps", top: 0.9), line("onto a second line", top: 0.84),
      line("• second item", top: 0.78), line("1. numbered", top: 0.72), line("2、第二条", top: 0.66),
    ]
    #expect(
      OCR.paragraphs(items) == [
        ["• first item that wraps", "onto a second line"], ["• second item"], ["1. numbered"],
        ["2、第二条"],
      ])
    #expect(OCR.listMarker("• foo") == "• ")
    #expect(OCR.listMarker("•foo") == "•")
    #expect(OCR.listMarker("- item") == "- ")
    #expect(OCR.listMarker("12) item") == "12) ")
    #expect(OCR.listMarker("① 第一") == "① ")
    #expect(OCR.listMarker("-5 degrees") == nil)
    #expect(OCR.listMarker("3.14 is pi") == nil)
    #expect(OCR.listMarker("plain text") == nil)
    // 「1.」后面没有空格（Vision 在中文里常丢掉它，2026-11-10 用户报的）也算；紧跟着数字、点的不算
    #expect(OCR.listMarker("1.Alt+Shift+A截图") == "1.")
    #expect(OCR.listMarker("2.等待该区域变成翻译之后的内容") == "2.")
    #expect(OCR.listMarker("3)ESC") == "3)")
    #expect(OCR.listMarker("1.5倍行距") == nil)
    #expect(OCR.listMarker("192.168.1.1 是网关") == nil)
    #expect(OCR.listMarker("1...") == nil)
  }

  /// 用户 2026-11-10 的截图（行框是 Vision 在那张图上实际给的）：「使用步骤」、三条有序列表（记号后面没空格）、
  /// 列表后面往左缩回去的一段正文，以前五行并成一段、翻出来挤成一行。列表项各成一段，后面那段正文也单独一段；
  /// 列表项折行接着往下写（缩进到正文列）的不断
  @Test func orderedListWithoutSpacesSplits() {
    func line(_ text: String, x: CGFloat, y: CGFloat, width: CGFloat, height: CGFloat) -> OCR.Line {
      OCR.Line(text: text, box: CGRect(x: x, y: y, width: width, height: height))
    }
    let shot = [
      line("使用步骤", x: 0.0218, y: 0.8313, width: 0.0963, height: 0.1039),
      line("1.Alt+Shift+A截图", x: 0.0538, y: 0.5860, width: 0.1986, height: 0.1145),
      line("2.等待该区域变成翻译之后的内容", x: 0.0523, y: 0.4363, width: 0.3560, height: 0.1264),
      line("3.ESC关闭翻译", x: 0.0521, y: 0.2919, width: 0.1698, height: 0.1222),
      line(
        "这些步骤是直接在原地显示翻译之后的内容，不是单独显示一个框显示翻译之后的内容。", x: 0.0233, y: 0.0479,
        width: 0.9009, height: 0.1198),
    ]
    #expect(OCR.paragraphs(shot).count == 5)
    let wrapped = [
      line("1.第一条写得很长很长很长很长很长", x: 0.05, y: 0.8, width: 0.4, height: 0.05),
      line("接着往下写的折行", x: 0.075, y: 0.74, width: 0.2, height: 0.05),
      line("2.第二条", x: 0.05, y: 0.68, width: 0.1, height: 0.05),
    ]
    #expect(OCR.paragraphs(wrapped) == [["1.第一条写得很长很长很长很长很长", "接着往下写的折行"], ["2.第二条"]])
  }

  /// 句末短行后面跟着一个放不进这一行剩下地方的长词：是长词挤出来的折行，不是段落结尾，不断段（2026-11-06）
  @Test func shortLineBeforeALongWordIsAWrap() {
    func line(_ text: String, top: CGFloat, width: CGFloat, firstWord: CGFloat? = nil) -> OCR.Line {
      let box = CGRect(x: 0.1, y: top - 0.05, width: width, height: 0.05)
      let words =
        firstWord.map {
          [OCR.Word(text: "word", box: CGRect(x: 0.1, y: box.minY, width: $0, height: 0.05))]
        } ?? []
      return OCR.Line(text: text, box: box, words: words)
    }
    let wrapped = [
      line(
        "Bot pull requests: Copilot usually does not evaluate comments on pull", top: 0.9,
        width: 0.85),
      line("requests opened by bots, such as Copilot cloud agent.", top: 0.84, width: 0.6),
      line(
        "total_merged_no_human_change_request_after_review still includes", top: 0.78, width: 0.84,
        firstWord: 0.7),
      line("those pull requests.", top: 0.72, width: 0.2),
    ]
    #expect(OCR.paragraphs(wrapped).count == 1)
    // 下一行的第一个词放得下（真的段落结尾）：照旧断开
    var ended = wrapped
    ended[2] = line(
      "Next paragraph starts here and goes on", top: 0.78, width: 0.84, firstWord: 0.08)
    #expect(OCR.paragraphs(ended).count == 2)
  }

  /// 图标被认成字（2026-11-08 拍板 F1）：整行一个字、方的、比正文高出三成以上（首页的剪贴板图标认成「目」）去掉；
  /// 正文大小的单字、单个大写字母（表格列标、选项字母，Vision 给的字框也近乎方的）、窄的字都留着
  @Test func iconLinesAreDropped() {
    let size = CGSize(width: 1000, height: 500)
    func line(_ text: String, x: CGFloat, width: CGFloat, height: CGFloat) -> OCR.Line {
      OCR.Line(
        text: text,
        box: CGRect(
          x: x / size.width, y: 0.5, width: width / size.width, height: height / size.height))
    }
    let kept = OCR.droppingIconLines(
      [
        line("剪贴板与启动器", x: 10, width: 78, height: 12), line("目", x: 10, width: 18, height: 18),
        line("启动器", x: 100, width: 33, height: 13), line("剪", x: 200, width: 12, height: 12),
        line("M", x: 300, width: 13, height: 13), line("I", x: 320, width: 5, height: 18),
        line("翻译", x: 400, width: 24, height: 12),
      ], imageSize: size)
    #expect(kept.map(\.text) == ["剪贴板与启动器", "启动器", "剪", "M", "I", "翻译"])
  }

  /// 一列短标签各成一段（2026-11-08 拍板 F2，设置窗的侧栏）：三行以上、都短、对齐（至多四分之一的行例外）、宽窄差得多。
  /// 窄栏里折行的一段话（每行几乎一样宽，行距再宽也一样）、小写开头接着往下说的、逗号结尾的不拆。
  /// 估出来的字号差三成以上断开（F3：标题和下面的小字；只比同一种字的两行）；Vision 的行框高低不齐（同一字号差到 1.5 倍）、
  /// 最后一行只有一个字的不拆（评审在便签墙截图上实测过这两种）
  @Test func labelColumnsAndHeadingsSplit() throws {
    func line(
      _ text: String, top: CGFloat, height: CGFloat = 0.03, x: CGFloat = 0.05, width: CGFloat
    ) -> OCR.Line {
      OCR.Line(text: text, box: CGRect(x: x, y: top - height, width: width, height: height))
    }
    // 侧栏：行高 0.03、行距 0.06（空一个行高）、左对齐、宽窄不一；一个字宽 0.026
    let sidebar = [
      line("通用", top: 0.9, width: 0.052), line("剪贴板", top: 0.84, width: 0.078),
      line("程序坞预览", top: 0.78, width: 0.13), line("启动器", top: 0.72, width: 0.078),
    ]
    #expect(OCR.paragraphs(sidebar) == [["通用"], ["剪贴板"], ["程序坞预览"], ["启动器"]])
    // 第一行前面粘着一个被认成字的图标（深色设置窗认成「涼通用」）：左边界歪了，其余对齐照样拆；
    // 歪出去的那个字去掉、框收回对齐的那条边（截图翻译不擦图标）
    var icon = sidebar
    icon[0] = line("涼通用", top: 0.9, x: 0.02, width: 0.082)
    #expect(OCR.paragraphs(icon) == [["通用"], ["剪贴板"], ["程序坞预览"], ["启动器"]])
    let trimmed = try #require(OCR.groups(icon).first?.first)
    #expect(abs(trimmed.box.minX - 0.05) < 0.0001 && abs(trimmed.box.maxX - 0.102) < 0.0001)
    // 最后一行前面粘着图标字、宽出一截（2 倍图上的「8关于」：按字数估的字号大了四成，框也高一点）：不当标题切开，照样拆、去掉图标字
    let poked =
      Array(sidebar.prefix(3)) + [line("8启动器", top: 0.72, height: 0.033, x: 0, width: 0.128)]
    #expect(OCR.paragraphs(poked) == [["通用"], ["剪贴板"], ["程序坞预览"], ["启动器"]])
    // 八行里两行带图标前缀（2 倍图上认成「合状态屏」「0程序坞预览」）：四分之一以内的行歪了照样拆
    let names = ["通用", "剪贴板", "启动器", "翻译", "截图", "状态屏", "程序坞预览", "关于"]
    let long = names.enumerated().map { index, name in
      let prefixed = index == 5 || index == 6
      return line(
        prefixed ? "合" + name : name, top: 0.95 - CGFloat(index) * 0.06,
        x: prefixed ? 0.02 : 0.05, width: CGFloat(name.count + (prefixed ? 1 : 0)) * 0.026)
    }
    #expect(OCR.paragraphs(long) == names.map { [$0] })
    // 窄栏里折行的一段话：每行十个字、一样宽，行距宽（空 0.75 个行高）
    let narrow = [
      line("窄栏里的一段话折成了", top: 0.9, width: 0.26), line("好几行每一行都一样宽", top: 0.8475, width: 0.26),
      line("行距也比较宽松一点儿", top: 0.795, width: 0.26), line("最后一行短", top: 0.7425, width: 0.13),
    ]
    #expect(OCR.paragraphs(narrow).count == 1)
    // 英文窄栏：宽窄参差，但下一行小写开头（接着往下说）
    let wrapped = [
      line("Short lines", top: 0.9, width: 0.11), line("wrap in a very", top: 0.84, width: 0.14),
      line("narrow column", top: 0.78, width: 0.13), line("of text.", top: 0.72, width: 0.08),
    ]
    #expect(OCR.paragraphs(wrapped).count == 1)
    // 上一行逗号结尾：接着往下说，不拆
    let continued = [
      line("如果打开，", top: 0.9, width: 0.13), line("就会这样", top: 0.84, width: 0.104),
      line("挺好的", top: 0.78, width: 0.078),
    ]
    #expect(OCR.paragraphs(continued).count == 1)
    // 标题（一个字宽 0.03）和下面一行小字（0.02）：断开
    let heading = [
      line("通用", top: 0.9, height: 0.045, width: 0.06),
      line("外观、菜单栏图标、登录时打开、权限、设置的导出与导入", top: 0.85, width: 0.52),
    ]
    #expect(OCR.paragraphs(heading).count == 2)
    // 英文标题和下面的小字（一个字宽 0.03 对 0.02）：同样断开
    let english = [
      line("General", top: 0.9, height: 0.045, width: 0.101),
      line("Appearance and login items", top: 0.85, width: 0.248),
    ]
    #expect(OCR.paragraphs(english).count == 2)
    // 中文行接一行 i、l、t 多的英文（同一字号，中文的框还高一点）：中西文不比字号，不断
    let mixed = [
      line("设置里打开这个开关之后", top: 0.9, height: 0.032, width: 0.286),
      line("little utility list", top: 0.86, width: 0.166),
    ]
    #expect(OCR.paragraphs(mixed).count == 1)
    // 同一字号、行框高低差 1.5 倍（「《小王子》…用眼睛 / 是看不见的。」）；最后一行一个字（「…下期封 / 面」）：不断
    let uneven = [
      line("《小王子》：真正重要的东西用眼睛", top: 0.9, height: 0.06, width: 0.32),
      line("是看不见的。适合做下期封", top: 0.835, height: 0.04, width: 0.24),
      line("面", top: 0.79, height: 0.02, width: 0.02),
    ]
    #expect(OCR.paragraphs(uneven).count == 1)
    // 带行内代码块的行（框高两成）和普通行：不断
    let chips = [
      line(
        "total_comments_evaluated : The number of comments", top: 0.9, height: 0.036, width: 0.8),
      line("checked to see whether they were addressed", top: 0.86, width: 0.68),
    ]
    #expect(OCR.paragraphs(chips).count == 1)
  }

  @Test func recognizesMixedScripts() async throws {
    let image = try Self.render(["中文识别测试", "日本語のテキストです", "한국어 텍스트", "Привет мир", "Hello World"])
    let text = try #require(await OCR.recognizeLines(in: image).map { OCR.text($0, joined: false) })
    for expected in ["中文识别", "日本語のテキスト", "한국어", "Привет", "Hello"] {
      #expect(text.contains(expected), "没识别出「\(expected)」：\(text)")
    }
  }

  @Test func blankImageHasNoText() async throws {
    let text = await OCR.recognizeLines(in: try Self.render([])).map { OCR.text($0, joined: false) }
    #expect(text == "")
  }

  /// 空闲回收放掉识字模型（常驻内存，2026-10-07）：识过之后放得掉，放掉之后再识照常出字。
  /// 放的是 Vision 的私有接口（VNSession.globalSession.releaseCachedResources）。系统升级后这条挂了 = 接口没了或改了，
  /// 进程内识过字之后模型又会一直留着（约 50 MB）：先跑内存探针的识字一节看放掉后回落多少，再定是换接口还是去掉这一步。
  /// 别的测试也在进程内识字，正有人在识时不放（返回 false），所以等它们识完再试几次
  @Test(.timeLimit(.minutes(10))) func modelReleasesWhenIdleAndReloads() async throws {
    let image = try Self.render(["Release me 2026"])
    #expect(await OCR.recognizeLines(in: image)?.isEmpty == false)
    var released = false
    for _ in 0..<100 where !released {
      released = await OCR.releaseModel()
      if !released { try await Task.sleep(for: .milliseconds(100)) }
    }
    #expect(released)
    let again = try #require(await OCR.recognizeLines(in: image))
    #expect(OCR.text(again, joined: false).contains("Release"))
  }

  /// 两个子进程入口和输出约定：--prepare-ocr 不接路径，--ocr 只接一个图片路径；参数不对报用法，不当成正常启动。
  /// 路径带空格、中文原样；输出是一行头 + 文字，头或字节数对不上就不认；给子进程的环境变量不带测试注入那些
  @Test func helperProtocol() {
    #expect(OCR.launch(["/Applications/Kitty Tools.app/Contents/MacOS/Kitty Tools"]) == nil)
    #expect(OCR.launch(["app", "-NSDocumentRevisionsDebugMode", "YES"]) == nil)
    #expect(OCR.launch(["app", "--prepare-ocr"]) == .prepare)
    #expect(OCR.launch(["app", "--prepare-ocr", "/tmp/image.png"]) == .usage)
    #expect(
      OCR.launch(["app", "--ocr", "/tmp/a b/图 1.png"])
        == .recognize(URL(filePath: "/tmp/a b/图 1.png")))
    #expect(OCR.launch(["app", "--ocr"]) == .usage)
    #expect(OCR.launch(["app", "--ocr", ""]) == .usage)
    #expect(OCR.launch(["app", "--ocr", "/a.png", "extra"]) == .usage)
    for text in ["", "Hello", "第一行\n第二行\n", "kitty-ocr 3\nabc"] {
      #expect(OCR.decode(OCR.encode(text)) == text)
    }
    #expect(OCR.encode("中文") == "kitty-ocr 6\n中文")
    // 头前面有别的行（Vision 自己写的诊断）照样认
    #expect(OCR.decode("VTEST: error: x\nkitty-ocr 6\n中文") == "中文")
    let broken = [
      "", "中文", "kitty-ocr 6", "kitty-ocr 6\n中", "kitty-ocr x\n中文", "ocr 6\n中文",
      "kitty-ocr 6\n中文\n", "x kitty-ocr 6\n中文",
    ]
    for output in broken { #expect(OCR.decode(output) == nil, "\(output)") }
    let environment = OCR.helperEnvironment([
      "HOME": "/Users/x", "TMPDIR": "/tmp/", "DYLD_INSERT_LIBRARIES": "x",
      "XCTestConfigurationFilePath": "y",
    ])
    #expect(environment == ["HOME": "/Users/x", "TMPDIR": "/tmp/"])
  }

  /// 模拟 App 自己的缓存根目录；测试可以整棵删掉，不碰宿主的缓存或偏好。
  private func modelCacheRoot() -> URL {
    FileManager.default.temporaryDirectory.appending(path: "kitty-ocr-cache-\(UUID())")
  }

  @MainActor @Test func preparesModelOnce() async throws {
    let root = modelCacheRoot()
    defer { try? FileManager.default.removeItem(at: root) }
    let marker = root.appending(path: "ocr-prepared")
    var attempts = 0
    let compile: @MainActor () async -> Bool = {
      attempts += 1
      return true
    }

    let version = try #require(OCR.systemVersion)
    #expect(!OCR.isPrepared(marker: marker))
    #expect(await OCR.prepare(marker: marker, compile: compile))
    #expect(try Data(contentsOf: marker) == Data(version.utf8))
    #expect(OCR.isPrepared(marker: marker))
    #expect(await OCR.prepare(marker: marker, compile: compile))
    #expect(attempts == 1)

    // 没开监听，模拟退出期间整棵缓存被清理。下次准备不应记着刚才那次成功。
    try FileManager.default.removeItem(at: root)
    #expect(!OCR.isPrepared(marker: marker))
    #expect(await OCR.prepare(marker: marker, compile: compile))
    #expect(try Data(contentsOf: marker) == Data(version.utf8))
    #expect(attempts == 2)
  }

  @MainActor @Test func replacesOldModelMarkerOnlyAfterSuccess() async throws {
    let root = modelCacheRoot()
    defer { try? FileManager.default.removeItem(at: root) }
    let marker = root.appending(path: "ocr-prepared")
    try FileManager.default.createDirectory(at: root, withIntermediateDirectories: true)
    try Data("14.0.0 (23A344)".utf8).write(to: marker)
    #expect(!OCR.isPrepared(marker: marker))
    let failed = await OCR.prepare(marker: marker) { false }
    #expect(!failed)
    #expect(!OCR.isPrepared(marker: marker))
    let retried = await OCR.prepare(marker: marker) { true }
    #expect(retried)
    let version = try #require(OCR.systemVersion)
    #expect(try Data(contentsOf: marker) == Data(version.utf8))
  }

  @MainActor @Test func doesNotStampDirectoryReplacedDuringPreparation() async throws {
    let fm = FileManager.default
    let root = modelCacheRoot()
    let retired = root.appendingPathExtension("old")
    defer {
      try? fm.removeItem(at: root)
      try? fm.removeItem(at: retired)
    }
    let marker = root.appending(path: "ocr-prepared")
    try fm.createDirectory(at: root, withIntermediateDirectories: true)
    let ready = await OCR.prepare(marker: marker) {
      do {
        // 模型编在旧目录里；返回时同一路径已经是个空目录，不能给它写「准备好了」。
        try fm.moveItem(at: root, to: retired)
        try fm.createDirectory(at: root, withIntermediateDirectories: false)
        return true
      } catch {
        Issue.record(error)
        return false
      }
    }
    #expect(!ready)
    #expect(!OCR.isPrepared(marker: marker))
  }

  @MainActor @Test func concurrentPreparesShareOneCompilation() async throws {
    let root = modelCacheRoot()
    defer { try? FileManager.default.removeItem(at: root) }
    let marker = root.appending(path: "ocr-prepared")
    var second: Task<Bool, Never>?
    let first = await OCR.prepare(marker: marker) {
      // 第一份还没有标记时，让第二个调用者进来；都在 MainActor，先等它挂起再放行。
      await withCheckedContinuation { (entered: CheckedContinuation<Void, Never>) in
        second = Task { @MainActor in
          entered.resume()
          let ready = await OCR.prepare(marker: marker) {
            Issue.record("同一份准备不应再起一次子进程")
            return false
          }
          return ready && OCR.isPrepared(marker: marker)
        }
      }
      #expect(!OCR.isPrepared(marker: marker))
      return true
    }
    #expect(first)
    let joined = try #require(second)
    #expect(await joined.value)
  }

  /// 时限给 10 分钟，同别的主线程测试：全量并行跑时主线程排着别的测试，这一条开头那次 prepare 就要等一分多钟（2026-11-22 实测，
  /// 给 1 分钟时三次全量都超时被杀；单跑 1 s）。时限从开跑算、排队的时间也算：2026-12-06 测试到 2834 条时 3 分钟也不够了，
  /// 四遍里三遍超时——超时不是这一条失败，是 Xcode 杀掉整个测试进程重启、后面两千多条都不跑（第七轮体检 H1）。时限只防真死锁
  @MainActor @Test(.timeLimit(.minutes(10))) func rearmedWatcherRepairsRepeatedCacheDeletion()
    async throws
  {
    let root = modelCacheRoot()
    defer { try? FileManager.default.removeItem(at: root) }
    let marker = root.appending(path: "ocr-prepared")
    let prepared = await OCR.prepare(marker: marker) { true }
    try #require(prepared)
    var repairs = 0
    let (completions, signal) = AsyncStream<Bool>.makeStream()
    defer { signal.finish() }
    let watcher = OCRPreparationMarkerWatcher(marker: marker) {
      let ready = await OCR.prepare(marker: marker) {
        repairs += 1
        return true
      }
      signal.yield(ready)
      return ready
    }
    watcher.start()
    defer { watcher.stop() }
    var completion = completions.makeAsyncIterator()
    for pass in 1...2 {
      // 不重启监听，也不从测试里主动 prepare。第二次删除的是新建目录里的新标记。
      try FileManager.default.removeItem(at: root)
      let restored = await completion.next()
      try #require(restored == true, "第 \(pass) 次删除后没有修复")
      #expect(OCR.isPrepared(marker: marker))
      #expect(repairs == pass)
    }
  }

  /// 预热的合成图走真正的两条识别路径；不靠真实偏好或另一个测试留下的全局会话。
  @MainActor @Test func warmsForegroundSessionOnce() async throws {
    let session = OCR.ForegroundSession()
    var attempts = 0
    session.warmIfUnused {
      attempts += 1
      #expect(await OCR.warmForegroundModels())
    }
    session.warmIfUnused { attempts += 1 }
    let pending = try #require(session.beginUse())
    await pending.value
    #expect(session.beginUse() == nil)
    session.warmIfUnused { attempts += 1 }
    #expect(session.beginUse() == nil)
    #expect(attempts == 1)

    let userFirst = OCR.ForegroundSession()
    #expect(userFirst.beginUse() == nil)
    userFirst.warmIfUnused { Issue.record("真实请求先到，不应补跑合成图") }
    #expect(userFirst.beginUse() == nil)
  }

  /// 真的起子进程识字（单测宿主的可执行文件带 --ocr；图在临时目录，子进程只读图、写标准输出，不碰用户数据）。
  /// 平时就跑（几秒，和别的测试并行）：入口分流、环境变量、输出约定、退出码这几样只有真起一次才验得到
  @Test func helperRecognizesInSubprocess() async throws {
    let directory = FileManager.default.temporaryDirectory.appending(
      path: "kitty ocr 测试-\(UUID().uuidString)")
    try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: directory) }
    func write(_ lines: [String], to name: String) throws -> URL {
      let url = directory.appending(path: name)
      let image = try Self.render(lines)
      try #require(
        NSBitmapImageRep(cgImage: image).representation(using: .png, properties: [:])
      ).write(to: url)
      return url
    }
    func helper(_ url: URL) async throws -> Subprocess.Result {
      try await Subprocess.run(
        try #require(Bundle.main.executablePath), [OCR.helperFlag, url.path], captures: true,
        environment: OCR.helperEnvironment(ProcessInfo.processInfo.environment),
        timeout: OCR.helperTimeout, quality: .utility)
    }
    // 有字的图（路径带空格和中文）：退出码 0，输出按约定解得开
    let worded = try write(["Helper Process", "子进程识字"], to: "图 1.png")
    let result = try await helper(worded)
    #expect(result.status == 0, "\(result.error)")
    let text = try #require(OCR.decode(result.output), "\(result.output)")
    #expect(text.contains("Helper Process") && text.contains("子进程识字"), "\(text)")
    #expect(await OCR.recognizeTextInHelper(in: worded) == text)
    // 没有字的图：成功、文字为空——和识别失败分得开
    let blank = try await helper(try write([], to: "空白.png"))
    #expect(blank.status == 0 && OCR.decode(blank.output) == "")
    // 坏图：子进程退出码 1、没有输出；整条路（子进程不成 → 退回进程内）最后也是识别失败
    let corrupt = directory.appending(path: "坏的.png")
    try Data("不是图片".utf8).write(to: corrupt)
    let failed = try await helper(corrupt)
    #expect(failed.status == 1 && OCR.decode(failed.output) == nil)
    #expect(await OCR.recognizeTextInHelper(in: corrupt) == nil)
    // 图片文件不在：识别失败，不起子进程
    #expect(await OCR.recognizeTextInHelper(in: directory.appending(path: "没有.png")) == nil)
    // 别处的图（/tmp 不是当前用户的临时目录）：子进程不识，退出码 2、标准输出什么都没有；临时目录里指向它的软链也一样。
    // 整条路上子进程不肯识就退回进程内，功能还在
    let outside = URL(filePath: "/private/tmp/kitty-ocr-\(UUID().uuidString)")
    try FileManager.default.createDirectory(at: outside, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: outside) }
    let foreign = outside.appending(path: "图.png")
    try FileManager.default.copyItem(at: worded, to: foreign)
    let link = directory.appending(path: "软链.png")
    try FileManager.default.createSymbolicLink(at: link, withDestinationURL: foreign)
    for url in [foreign, link] {
      let refused = try await helper(url)
      #expect(refused.status == 2 && refused.output.isEmpty, "\(url.path)：\(refused.status)")
    }
    #expect(await OCR.recognizeTextInHelper(in: foreign)?.contains("Helper Process") == true)
    // 子进程不成（换成只会失败的程序、起不来的路径）：退回进程内识，结果照样有
    for executable in ["/usr/bin/false", "/nonexistent/kitty", nil] {
      let fallback = await OCR.recognizeTextInHelper(in: worded, executable: executable)
      #expect(fallback?.contains("Helper Process") == true, "\(executable ?? "nil")")
    }
    // 截图历史补字（fallback: false，第七轮体检 N2 评审）：子进程不成就算识不成，不退回主进程里识
    #expect(
      await OCR.recognizeTextInHelper(in: worded, executable: "/usr/bin/false", fallback: false)
        == nil)
  }

  /// 子进程模式只识本 App 数据目录的 images 和临时目录里的文件（参数是信任边界：别的进程能拿本 App 的可执行文件去读它
  /// 自己读不到的图）。按真实路径判断：别处的文件、指向别处的符号链接（文件的、目录的）、用 .. 绕出去的都不认，
  /// 连 images 自己被换成指向别处的软链也不认。「别处」用临时目录里另一个文件夹和 /usr/bin 里的文件代替，不去碰真的文稿目录
  @Test func helperOnlyReadsOwnDirectories() throws {
    let base = FileManager.default.temporaryDirectory.appending(
      path: "kitty-roots-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: base) }
    let images = base.appending(path: "data/images")
    let documents = base.appending(path: "Documents")
    for directory in [images, documents] {
      try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
    }
    let inside = images.appending(path: "a.png")
    let secret = documents.appending(path: "x.png")
    for file in [inside, secret] { try Data("x".utf8).write(to: file) }
    let roots = [try #require(OCR.helperRoot(anchor: base, ["data", "images"]))]
    #expect(OCR.helperPath(inside, roots: roots)?.hasSuffix("/data/images/a.png") == true)
    #expect(OCR.helperPath(secret, roots: roots) == nil)
    #expect(OCR.helperPath(images.appending(path: "没有.png"), roots: roots) == nil)
    #expect(OCR.helperPath(images.appending(path: "../../Documents/x.png"), roots: roots) == nil)
    let link = images.appending(path: "link.png")
    try FileManager.default.createSymbolicLink(at: link, withDestinationURL: secret)
    #expect(OCR.helperPath(link, roots: roots) == nil)
    let folder = images.appending(path: "folder")
    try FileManager.default.createSymbolicLink(at: folder, withDestinationURL: documents)
    #expect(OCR.helperPath(folder.appending(path: "x.png"), roots: roots) == nil)
    // images 自己被换成指向别处的软链：照着 images 的路径去读别处的文件，不认
    try FileManager.default.removeItem(at: images)
    try FileManager.default.createSymbolicLink(at: images, withDestinationURL: documents)
    #expect(OCR.helperPath(images.appending(path: "x.png"), roots: roots) == nil)
    // 真的那三处：数据目录（按 bundle id 算，Debug / Release 各自的）的 images 和 shots（截图历史，第七轮体检 N2）、临时目录；
    // 临时目录里的文件认，别处的不认
    let real = OCR.helperRoots
    let identifier = try #require(Bundle.main.bundleIdentifier)
    #expect(real.count == 3)
    #expect(real.first?.hasSuffix("/Library/Application Support/\(identifier)/images") == true)
    #expect(
      real.dropFirst().first?.hasSuffix("/Library/Application Support/\(identifier)/shots") == true)
    #expect(OCR.helperPath(secret, roots: real) != nil)
    #expect(OCR.helperPath(URL(filePath: "/usr/bin/true"), roots: real) == nil)
  }

  /// Subprocess 的超时：到点杀掉、拿到非零状态（子进程识字卡住时靠它兜住，之后退回进程内识）。
  /// 只验「杀得掉」，不验多快：杀它的任务在主线程上，全量单测时主线程常被别的测试占着，会晚到——2026-10-24 全量里晚到过
  /// 130 秒（sleep 120 先自己睡完、正常退出，就成了「没杀掉」），所以睡 600 秒：杀它的总是先到
  @Test func subprocessTimeout() async throws {
    let result = try await Subprocess.run("/bin/sleep", ["600"], timeout: .milliseconds(200))
    #expect(result.status != 0)
  }

  /// 钉住剪贴板里的图（第二轮体检 F1）从剪贴板取图：PNG、TIFF 取数据（带着网址文字也取图）；有文件只看文件、取第一个
  /// 图片文件（扩展名不分大小写；访达同时放的文件图标 TIFF 不算）；文字、色值、非图片文件、空都是没有。
  /// 剪贴板是临时的具名剪贴板（不碰系统剪贴板），只有这里往它上面写
  @Test func clipboardImageSource() throws {
    let board = NSPasteboard.withUniqueName()
    defer { board.releaseGlobally() }
    let image = try Self.image(size: 4) { $0.fill(CGRect(x: 0, y: 0, width: 4, height: 4)) }
    let (png, tiff) = try (Self.encode(image, as: .png), Self.encode(image, as: .tiff))
    func source(_ write: () -> Void) -> PinBoard.Source? {
      board.clearContents()
      write()
      return PinBoard.clipboardImage(in: board)
    }
    #expect(source {} == nil)
    #expect(source { board.setData(png, forType: .png) } == .data(png))
    #expect(source { board.setData(tiff, forType: .tiff) } == .data(tiff))
    #expect(
      source {
        board.setString("https://example.com/a.png", forType: .string)
        board.setData(png, forType: .png)
      } == .data(png))
    #expect(source { board.setString("你好", forType: .string) } == nil)
    #expect(source { board.setString("#FF4D7E", forType: .string) } == nil)
    #expect(source { board.writeObjects([NSColor.systemPink]) } == nil)
    // 访达复制文件：一个文件一项 public.file-url，第一项另带一份文件图标的 TIFF
    // 只看扩展名、不读文件：这几个文件不用真的建出来
    let folder = FileManager.default.temporaryDirectory
    let (shot, photo, notes) = (
      folder.appending(path: "shot.png"), folder.appending(path: "photo.JPG"),
      folder.appending(path: "notes.txt")
    )
    let finder = { (files: [URL]) in
      source {
        let items = files.map { file in
          let item = NSPasteboardItem()
          item.setString(file.absoluteString, forType: .fileURL)
          return item
        }
        items.first?.setData(tiff, forType: .tiff)
        board.writeObjects(items)
      }
    }
    #expect(finder([shot]) == .file(shot))
    #expect(finder([notes]) == nil)
    #expect(finder([notes, photo, shot]) == .file(photo))
  }

  /// issue #4：剪贴板里是文字时钉文字。去掉首尾空行、留行首缩进；只有空白、有文件（访达复制文件时字符串是文件名）、
  /// 标了 ConcealedType（密码管理器）的都不算
  @Test func clipboardTextSource() throws {
    let board = NSPasteboard.withUniqueName()
    defer { board.releaseGlobally() }
    func text(_ write: () -> Void) -> String? {
      board.clearContents()
      write()
      return PinBoard.clipboardText(in: board)
    }
    #expect(text {} == nil)
    #expect(
      text { board.setString("\n  if x {\n    y()\n  }\n\n", forType: .string) }
        == "  if x {\n    y()\n  }")
    #expect(text { board.setString(" \n\t ", forType: .string) } == nil)
    let file = FileManager.default.temporaryDirectory.appending(path: "notes.txt")
    #expect(
      text {
        let item = NSPasteboardItem()
        item.setString(file.absoluteString, forType: .fileURL)
        item.setString("notes.txt", forType: .string)
        board.writeObjects([item])
      } == nil)
    #expect(
      text {
        board.declareTypes([.string, .init("org.nspasteboard.ConcealedType")], owner: nil)
        board.setString("hunter2", forType: .string)
      } == nil)
  }

  /// issue #4：文字卡片的大小——短的一行按字宽、四周各 12；按屏幕倍率出像素；超过上限的宽折行、高截到整行（不超过上限）
  @Test func textCardSize() throws {
    let aqua = try #require(NSAppearance(named: .aqua))
    let short = try #require(
      PinBoard.textCard("你好", scale: 2, limit: CGSize(width: 560, height: 600), appearance: aqua))
    #expect(short.width < 200 && short.width % 2 == 0 && short.height > 2 * 24)
    let limit = CGSize(width: 300, height: 200)
    let long = try #require(
      PinBoard.textCard(
        String(repeating: "很长的一段文字，", count: 200), scale: 1, limit: limit,
        appearance: aqua))
    #expect(long.width <= 300 && long.width > 270 && long.height <= 200 && long.height > 150)
    #expect(
      PinBoard.textCardLimit(visible: CGRect(x: 0, y: 0, width: 800, height: 500))
        == CGSize(width: 480, height: 400))
  }

  /// 解码：PNG 数据按原尺寸；JPEG 文件按 EXIF 方向转正（方向 6：存的是 40×20，转正后 20×40）；读不出、文件没了是 nil。
  /// 超过 ImageStore.maxPixels 的等比缩到它以内（只验算式，不真解一张几千万像素的图）
  @Test func clipboardImageDecodes() async throws {
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    let context = try #require(
      CGContext(
        data: nil, width: 40, height: 20, bitsPerComponent: 8, bytesPerRow: 0, space: space,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    context.fill(CGRect(x: 0, y: 0, width: 20, height: 20))
    let wide = try #require(context.makeImage())
    let fromData = try #require(await PinBoard.decode(.data(Self.encode(wide, as: .png))))
    #expect(fromData.width == 40 && fromData.height == 20)
    let folder = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: folder) }
    let photo = folder.appending(path: "photo.jpg")
    try Self.encode(wide, as: .jpeg, properties: [kCGImagePropertyOrientation: 6]).write(to: photo)
    let fromFile = try #require(await PinBoard.decode(.file(photo)))
    #expect(fromFile.width == 20 && fromFile.height == 40)
    #expect(await PinBoard.decode(.data(Data("你好".utf8))) == nil)
    #expect(await PinBoard.decode(.file(folder.appending(path: "gone.png"))) == nil)
    #expect(PinBoard.decodedSide(width: 3420, height: 2224) == 3420)
    #expect(PinBoard.decodedSide(width: 8000, height: 5000) == 8000)  // 正好 4000 万像素
    let side = PinBoard.decodedSide(width: 16000, height: 4000)
    #expect(side < 16000 && side * (side / 4) <= ImageStore.maxPixels)
  }

  /// 钉在哪：同剪贴板面板「钉到屏幕」（pinFrame，可见区中央），连按几次依次往右下错开 24 点；不按钉图总数排——
  /// 中央那张挪走了新的回到中央，截图原地钉的（不在中央）不占格；按中心认格：尺寸不同、正在弹入（按中心放大 1.04 倍）的也算
  @Test func clipboardPinStaggers() {
    let visible = CGRect(x: 0, y: 40, width: 1440, height: 860)
    let pixels = CGSize(width: 800, height: 400)
    let frame = { (pinned: [CGRect]) in
      PinBoard.clipboardFrame(pixels: pixels, scale: 2, visible: visible, pinned: pinned)
    }
    let first = frame([])
    #expect(
      first == ClipboardPanelModel.pinFrame(pixels: pixels, scale: 2, visible: visible, index: 0))
    let second = frame([first])
    #expect(second.origin == CGPoint(x: first.minX + 24, y: first.minY - 24))
    #expect(second.size == first.size)
    let third = frame([first, second])
    #expect(third.origin == CGPoint(x: first.minX + 48, y: first.minY - 48))
    #expect(frame([second]) == first)
    #expect(frame([CGRect(x: 30, y: 600, width: 300, height: 200)]) == first)
    let square = ClipboardPanelModel.pinFrame(
      pixels: CGSize(width: 301, height: 301), scale: 2, visible: visible, index: 0)
    #expect(frame([square]) == second)
    #expect(frame([first.insetBy(dx: -first.width * 0.02, dy: -first.height * 0.02)]) == second)
  }

  /// 冻结帧最多等多久（第四轮体检 E22）：先到的算——按时回来照常给结果、抛错照常抛；系统服务不返回时到点给 nil
  /// （晚到的结果丢掉），不一直卡着 isCapturing
  @Test func freezeGivesUpWhenCaptureHangs() async throws {
    #expect(try await ScreenCapture.within(.seconds(2)) { 42 } == 42)
    // 不按耗时断言：并行跑的别的套件占着主线程时，到点的那一下也要排队（实测满载时排了十几秒）
    let hung = try await ScreenCapture.within(.milliseconds(50)) { () async throws -> Int in
      try? await Task.sleep(for: .seconds(30))
      return 1
    }
    #expect(hung == nil)
    await #expect(throws: CocoaError.self) {
      _ = try await ScreenCapture.within(.seconds(2)) { () async throws -> Int in
        throw CocoaError(.featureUnsupported)
      }
    }
  }

  /// 截图存盘（第四轮体检 F4 / U7）：不覆盖的写法撞上同名文件报 fileWriteFileExists（快速保存靠它重新起名）；
  /// 没有写权限的错误认得出来（岛上给「去授权」「更改保存位置」），别的错误不算
  @Test func saveErrorsAreRecognized() async throws {
    let folder = FileManager.default.temporaryDirectory.appending(path: "kitty-save-\(UUID())")
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    defer {
      try? FileManager.default.setAttributes([.posixPermissions: 0o755], ofItemAtPath: folder.path)
      try? FileManager.default.removeItem(at: folder)
    }
    let file = folder.appending(path: "截图.png")
    try await ScreenshotOutput.write(Data([1]), to: file, options: .withoutOverwriting)
    do {
      try await ScreenshotOutput.write(Data([2]), to: file, options: .withoutOverwriting)
      Issue.record("同名文件被覆盖了")
    } catch {
      #expect((error as? CocoaError)?.code == .fileWriteFileExists)
      #expect(!ScreenshotOutput.isPermissionDenied(error))
    }
    #expect(try Data(contentsOf: file) == Data([1]))
    try FileManager.default.setAttributes([.posixPermissions: 0o555], ofItemAtPath: folder.path)
    do {
      try await ScreenshotOutput.write(Data([3]), to: folder.appending(path: "b.png"), options: [])
      Issue.record("只读的文件夹也写进去了")
    } catch {
      #expect(ScreenshotOutput.isPermissionDenied(error))
    }
    #expect(ScreenshotOutput.isPermissionDenied(CocoaError(.fileWriteNoPermission)))
    #expect(
      ScreenshotOutput.isPermissionDenied(NSError(domain: NSPOSIXErrorDomain, code: Int(EPERM))))
    #expect(!ScreenshotOutput.isPermissionDenied(CocoaError(.fileWriteOutOfSpace)))
  }

  /// 从历史 / 晾衣绳钉回去（第四轮体检 E3）：截图照原来那一块；长截图记的是选区，按图的比例重算（选区宽、最高可见区
  /// 90%、顶边对齐）不被压扁；那块屏拔掉了（和现在哪块屏都不相交）、没记位置的钉在可见区中央
  @Test func historyPinKeepsAspectAndStaysOnScreen() {
    let main = (
      frame: CGRect(x: 0, y: 0, width: 1440, height: 900),
      visible: CGRect(x: 0, y: 40, width: 1440, height: 835)
    )
    let pin = { (pixels: CGSize, source: CGRect?) in
      PinBoard.historyFrame(
        pixels: pixels, scale: 2, source: source, screens: [main], fallback: main.visible,
        pinned: [])
    }
    // 截图：图和选区同比例，原样钉回
    let shot = CGRect(x: 100, y: 300, width: 400, height: 200)
    #expect(pin(CGSize(width: 800, height: 400), shot) == shot)
    // 长截图：选区 400 × 200，图 800 × 1200（拼出来高得多）→ 宽 400、高 600，顶边对齐选区
    let tall = pin(CGSize(width: 800, height: 1200), shot)
    #expect(tall.size == CGSize(width: 400, height: 600))
    #expect(tall.minY == main.visible.minY)  // 顶边对齐的话底边会出可见区：贴着可见区底边
    let high = pin(
      CGSize(width: 800, height: 1200), CGRect(x: 100, y: 700, width: 400, height: 150))
    #expect(high.size == CGSize(width: 400, height: 600) && high.maxY == 850)
    // 很长：等比缩到可见区高的 90%，底边不出可见区
    let long = pin(
      CGSize(width: 800, height: 16000), CGRect(x: 100, y: 700, width: 400, height: 150))
    #expect(abs(long.height - main.visible.height * 0.9) < 0.001)
    #expect(abs(long.height / long.width - 20) < 0.001)
    #expect(long.minY >= main.visible.minY)
    // 外接屏拔掉了：当初那块在现在的屏外面 → 可见区中央（同钉住剪贴板里的图）
    let gone = CGRect(x: 2000, y: 300, width: 400, height: 200)
    let center = PinBoard.clipboardFrame(
      pixels: CGSize(width: 800, height: 400), scale: 2, visible: main.visible, pinned: [])
    #expect(pin(CGSize(width: 800, height: 400), gone) == center)
    #expect(pin(CGSize(width: 800, height: 400), nil) == center)
    #expect(main.visible.contains(center))
  }

  /// 把图编码成 type（properties：JPEG 的 EXIF 方向这类）
  static func encode(_ image: CGImage, as type: UTType, properties: [CFString: Any] = [:]) throws
    -> Data
  {
    let data = NSMutableData()
    let destination = try #require(
      CGImageDestinationCreateWithData(data, type.identifier as CFString, 1, nil))
    CGImageDestinationAddImage(destination, image, properties as CFDictionary)
    try #require(CGImageDestinationFinalize(destination))
    return data as Data
  }

  /// size×size 的 sRGB 图，fill 在原点左下的上下文里画
  static func image(size: Int, _ fill: (CGContext) -> Void) throws -> CGImage {
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    let context = try #require(
      CGContext(
        data: nil, width: size, height: size, bitsPerComponent: 8, bytesPerRow: 0, space: space,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    fill(context)
    return try #require(context.makeImage())
  }

  /// 白底黑字，一行一段，2x 像素
  static func render(
    _ lines: [String], pitch: Int = 120, size: CGFloat = 56, width: Int = 1200
  ) throws -> CGImage {
    let bitmap = try #require(
      NSBitmapImageRep(
        bitmapDataPlanes: nil, pixelsWide: width, pixelsHigh: pitch * max(lines.count, 1),
        bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
        colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0))
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: bitmap)
    NSColor.white.setFill()
    NSRect(x: 0, y: 0, width: bitmap.pixelsWide, height: bitmap.pixelsHigh).fill()
    for (index, line) in lines.enumerated() {
      NSAttributedString(
        string: line,
        attributes: [.font: NSFont.systemFont(ofSize: size), .foregroundColor: NSColor.black]
      ).draw(at: NSPoint(x: 30, y: bitmap.pixelsHigh - pitch + pitch / 6 - index * pitch))
    }
    NSGraphicsContext.restoreGraphicsState()
    return try #require(bitmap.cgImage)
  }
}

/// flungCardAlwaysFinishes 的回调记一笔（回调是 @Sendable，不能直接改局部变量）
@MainActor private final class FlingFlag {
  var on = false
}
