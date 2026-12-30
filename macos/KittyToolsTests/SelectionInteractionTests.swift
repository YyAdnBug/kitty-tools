import AppKit
import Carbon.HIToolbox
import Testing

@testable import KittyTools

// 截图遮罩调整选区的交互复现：合成 mouseDown / mouseDragged / mouseUp（带修饰键）、按键、flagsChanged，看 view.selection。
// 不弹遮罩、不抢键盘：视图放进屏外 (-20000, -20000)、从不 orderFront 的无边框窗口——无边框窗口
// canBecomeKey 为 false，SelectionView.mouseDown 里的 window?.makeKey() 是空操作；isKeyWindow 假装是 true
// （⌘ + 键只在 key 窗口里处理），并不真的成为 key。也不走 window.sendEvent（避免 AppKit 的激活 / 按钮跟踪循环），
// 而是按 AppKit 的规则自己路由：按下时对 contentView 做 hitTest，命中 SelectionView（或尺寸胶囊）才发 mouseDown，
// 之后的拖动 / 松手都发给按下时的那个视图。
// 会话没有遮罩（没调 start）：hasSelection(besides:) 恒为 false、activate 空操作，和单屏时一样；要看交回的结果就直接
// 接上 session.continuation。
// 期望值按 CleanShot X / 系统 ⌘⇧5 的习惯写：整条边都能拖。
@MainActor @Suite(.serialized)
struct SelectionInteractionTests {
  /// 假装是 key 窗口，但从不 orderFront、不真的抢键盘
  final class KeyWindow: NSWindow {
    override var isKeyWindow: Bool { true }
  }

  /// 一块 1200 × 800 的「屏幕」
  final class Harness {
    let window: NSWindow
    let view: SelectionView
    let session: SelectionSession
    /// 托盘改样式会记住样式（Prefs.screenshotToolStyles）：记在临时偏好域里，不碰用户的真实偏好，用完删掉
    private let styleSuite = TestDefaults.name("kitty-test-styles")
    let styles: UserDefaults
    /// 按下时接住事件的视图（不是 SelectionView / 尺寸胶囊就不发 mouseDown，免得进 NSButton 的跟踪循环）
    private var target: NSView?
    private(set) var intercepted: NSView?

    /// image：冻结帧（默认 size 那么大的纯色；截图自检传一张假桌面）；hint：松手即确认模式的顶部提示；
    /// session / origin：多屏时几块「屏幕」共用一个会话，窗口摆在各自的位置（见 screens）；size：这块「屏幕」多大
    init(
      mode: SelectionView.Mode = .capture, windows: [CGRect] = [], owners: [[pid_t]] = [],
      windowIDs: [CGWindowID?] = [], findsElements: Bool = false, image: CGImage? = nil,
      hint: String = "",
      session: SelectionSession? = nil,
      origin: CGPoint = CGPoint(x: -20000, y: -20000), keepsColors: Bool = false,
      showsHint: Bool = true, loupe: Prefs.Loupe = .full,
      size: CGSize = CGSize(width: 1200, height: 800)
    ) {
      let context = CGContext(
        data: nil, width: Int(size.width), height: Int(size.height), bitsPerComponent: 8,
        bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
      context.setFillColor(CGColor(red: 0.2, green: 0.5, blue: 0.9, alpha: 1))
      context.fill(CGRect(origin: .zero, size: size))
      self.session = session ?? SelectionSession(mode: mode, hint: hint)
      if findsElements { self.session.findsElements = true }
      // 单击窗口出图时的单独截图（N1）：不问真的 ScreenCaptureKit
      self.session.snapshotWindow = { _ in nil }
      // 悬停、选中整扇窗口时量它的圆角：同样不问真的（量不出 = 按默认的画）
      self.session.measureRadius = { _ in nil }
      view = SelectionView(
        image: image ?? context.makeImage()!, windows: windows, owners: owners,
        windowIDs: windowIDs, session: self.session, keepsColors: keepsColors, showsHint: showsHint,
        loupe: loupe)
      styles = UserDefaults(suiteName: styleSuite)!
      // 截图圆角默认按直角测（注册域是整个进程共用的：别的测试注册过默认值 10 的话临时域也读得到）；测圆角的自己设
      styles.set(0.0, forKey: Prefs.screenshotCornerRadius)
      // 截图翻译按默认的「盖回原图」测，不看进程里注册过什么；测「在浮窗里看」的自己改
      styles.set(true, forKey: Prefs.translateScreenshotOverlay)
      // 识字按整段拷走来测；试图上选字的测试自己设 true（注册的默认值是 true，漏不漏进来看哪个测试先跑）
      styles.set(false, forKey: Prefs.screenshotPicksText)
      view.styleDefaults = styles
      window = KeyWindow(
        contentRect: NSRect(origin: origin, size: size),
        styleMask: [.borderless], backing: .buffered, defer: false)
      window.isReleasedWhenClosed = false
      window.contentView = view
      view.frame = CGRect(origin: .zero, size: size)
    }

    deinit {
      MainActor.assumeIsolated {
        NSCursor.arrow.set()
        TestDefaults.remove(styleSuite)
      }
    }

    /// 两块 1200 × 800 的「屏幕」左右挨着、共用一个会话（lastRegion 是全局坐标：右边那块从 x = -18800 起）
    static func screens(lastRegion: CGRect? = nil) -> (Harness, Harness) {
      let session = SelectionSession(mode: .capture, lastRegion: lastRegion)
      let left = Harness(session: session)
      let right = Harness(session: session, origin: CGPoint(x: -18800, y: -20000))
      session.views = [left.view, right.view]
      return (left, right)
    }

    func event(
      _ type: NSEvent.EventType, _ point: CGPoint, _ flags: NSEvent.ModifierFlags = [],
      clicks: Int = 1
    ) -> NSEvent {
      NSEvent.mouseEvent(
        with: type, location: point, modifierFlags: flags,
        timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: window.windowNumber,
        context: nil, eventNumber: 0, clickCount: clicks, pressure: type == .leftMouseUp ? 0 : 1)!
    }

    func down(_ point: CGPoint, flags: NSEvent.ModifierFlags = [], clicks: Int = 1) {
      let content = window.contentView!
      let hit = content.hitTest(content.superview?.convert(point, from: nil) ?? point)
      if let hit, hit === view || hit is SizeField {
        target = hit
        intercepted = nil
        hit.mouseDown(with: event(.leftMouseDown, point, flags, clicks: clicks))
      } else {
        target = nil
        intercepted = hit
      }
    }

    /// 按下 → 分 4 步拖到 end → 松手
    func drag(_ start: CGPoint, _ end: CGPoint, flags: NSEvent.ModifierFlags = []) {
      begin(start, to: end, flags: flags)
      release(end, flags: flags)
    }

    /// 按下 → 分 4 步拖到 end，不松手（看拖动中的状态）
    func begin(_ start: CGPoint, to end: CGPoint, flags: NSEvent.ModifierFlags = []) {
      down(start, flags: flags)
      for step in 1...4 {
        let t = CGFloat(step) / 4
        let point = CGPoint(x: start.x + (end.x - start.x) * t, y: start.y + (end.y - start.y) * t)
        target?.mouseDragged(with: event(.leftMouseDragged, point, flags))
      }
    }

    func release(_ end: CGPoint, flags: NSEvent.ModifierFlags = []) {
      target?.mouseUp(with: event(.leftMouseUp, end, flags))
      target = nil
    }

    /// 鼠标移到 point（不按下）
    func move(_ point: CGPoint) {
      view.mouseMoved(with: event(.mouseMoved, point))
    }

    /// 滚轮转一格：up 是物理上往上（合成的事件要是被系统按「自然滚动」标成反向，就把数值反过来，保证方向）
    func scroll(up: Bool) {
      let probe = NSEvent(
        cgEvent: CGEvent(
          scrollWheelEvent2Source: nil, units: .line, wheelCount: 1, wheel1: 1, wheel2: 0,
          wheel3: 0)!)!
      let sign: Int32 = (probe.isDirectionInvertedFromDevice ? -1 : 1) * (up ? 1 : -1)
      let event = NSEvent(
        cgEvent: CGEvent(
          scrollWheelEvent2Source: nil, units: .line, wheelCount: 1, wheel1: sign, wheel2: 0,
          wheel3: 0)!)!
      view.scrollWheel(with: event)
    }

    /// 认元素：假的 App（pid 4242）在这扇窗口里，问哪一点都答 chain（视图坐标，换成全局坐标再给），记下问了几次
    func fakeElements(_ chain: [CGRect], names: [String]? = nil, roles: [String]? = nil)
      -> () -> Int
    {
      session.findsElements = true
      let origin = window.frame.origin
      var asked = 0
      session.findElements = { pid, _ in
        asked += 1
        return .chain(
          chain.enumerated().map { index, frame in
            ElementFinder.Layer(
              frame: frame.offsetBy(dx: origin.x, dy: origin.y), name: names?[index] ?? "组",
              role: roles?[index])
          })
      }
      return { asked }
    }

    private func keyEvent(_ code: Int, _ characters: String, _ flags: NSEvent.ModifierFlags)
      -> NSEvent
    {
      NSEvent.keyEvent(
        with: .keyDown, location: .zero, modifierFlags: flags, timestamp: 0,
        windowNumber: window.windowNumber, context: nil, characters: characters,
        charactersIgnoringModifiers: characters, isARepeat: false, keyCode: UInt16(code))!
    }

    /// 按一下键（keyDown，⌥ 等修饰键可选）
    func key(_ code: Int, _ characters: String, flags: NSEvent.ModifierFlags = []) {
      view.keyDown(with: keyEvent(code, characters, flags))
    }

    /// 带 ⌘ 的键：AppKit 先走 performKeyEquivalent
    @discardableResult
    func keyEquivalent(_ code: Int, _ characters: String, flags: NSEvent.ModifierFlags) -> Bool {
      view.performKeyEquivalent(with: keyEvent(code, characters, flags))
    }

    /// 方向键：真实事件带 numericPad + function，字符是功能键私用区码位
    func arrow(_ code: Int, flags: NSEvent.ModifierFlags = []) {
      let scalar = [
        kVK_LeftArrow: NSLeftArrowFunctionKey, kVK_RightArrow: NSRightArrowFunctionKey,
        kVK_UpArrow: NSUpArrowFunctionKey, kVK_DownArrow: NSDownArrowFunctionKey,
      ][code]!
      let characters = String(Character(UnicodeScalar(UInt32(scalar))!))
      let flags = flags.union([.numericPad, .function])
      if flags.contains(.command) {
        keyEquivalent(code, characters, flags: flags)
      } else {
        key(code, characters, flags: flags)
      }
    }

    /// 按下 / 松开修饰键（拖动中也行）
    func modifiers(_ flags: NSEvent.ModifierFlags) {
      view.flagsChanged(
        with: NSEvent.keyEvent(
          with: .flagsChanged, location: .zero, modifierFlags: flags, timestamp: 0,
          windowNumber: window.windowNumber, context: nil, characters: "",
          charactersIgnoringModifiers: "", isARepeat: false, keyCode: 56)!)
    }

    func rightClick(_ point: CGPoint) {
      view.rightMouseDown(with: event(.rightMouseDown, point))
    }

    /// clicks：第几下（2 = 双击的第二下）
    func click(_ point: CGPoint, clicks: Int = 1) {
      down(point, clicks: clicks)
      target?.mouseUp(with: event(.leftMouseUp, point, clicks: clicks))
      target = nil
    }

    var styleBar: StyleBar? { view.subviews.lazy.compactMap { $0 as? StyleBar }.first }

    /// 接上会话的结果，跑 actions；actions 里没交回结果时交一个占位，别把测试挂住
    func outcome(of actions: () -> Void) async -> RegionSelector.Outcome? {
      await withCheckedContinuation { continuation in
        session.continuation = continuation
        actions()
        session.continuation?.resume(returning: .color("没交回结果"))
        session.continuation = nil
      }
    }

    /// 窗口里的输入框编辑器（尺寸胶囊输入时是它在收键）
    var fieldEditor: NSTextView? { window.firstResponder as? NSTextView }

    /// 拖出选区 (300, 200, 400 × 300) 并进入调整
    func makeSelection() {
      drag(CGPoint(x: 300, y: 200), CGPoint(x: 700, y: 500))
    }

    var toolbar: EditorToolbar? { view.subviews.lazy.compactMap { $0 as? EditorToolbar }.first }
    var recordBar: RecordBar? { view.subviews.lazy.compactMap { $0 as? RecordBar }.first }
    var menu: HUDMenu? { view.subviews.lazy.compactMap { $0 as? HUDMenu }.first }
    var card: TranslationCard? { view.subviews.lazy.compactMap { $0 as? TranslationCard }.first }
    var sizeField: SizeField? { view.subviews.lazy.compactMap { $0 as? SizeField }.first }

    /// 点尺寸胶囊：宽的数字 / 高的数字 / 比例按钮
    func clickSize(_ part: SizeField.Dimension?) {
      guard let field = sizeField else { return }
      let frame = field.frame
      let point =
        switch part {
        case .width?: CGPoint(x: frame.minX + 12, y: frame.midY)
        case .height?:
          CGPoint(x: field.convert(field.ratioFrame, to: view).minX - 14, y: frame.midY)
        case nil: CGPoint(x: field.convert(field.ratioFrame, to: view).midX, y: frame.midY)
        }
      click(point)
    }

    /// 点 HUD 菜单里的一项
    func pick(_ title: String) {
      let rows = menu?.effect.subviews ?? []
      _ = rows.first { $0.accessibilityLabel() == title }?.accessibilityPerformPress()
    }
  }

  static let initial = CGRect(x: 300, y: 200, width: 400, height: 300)

  // (a) 拖出选区，再拖右上角手柄
  @Test func a_cornerHandle() {
    let h = Harness()
    h.makeSelection()
    #expect(h.view.selection == Self.initial)
    #expect(h.view.isAdjusting)
    h.drag(CGPoint(x: 700, y: 500), CGPoint(x: 800, y: 600))
    #expect(h.view.selection == CGRect(x: 300, y: 200, width: 500, height: 400))
  }

  // (b) 正好按在上边中点手柄
  @Test func b_midEdgeHandle() {
    let h = Harness()
    h.makeSelection()
    h.drag(CGPoint(x: 500, y: 500), CGPoint(x: 500, y: 560))
    #expect(h.view.selection == CGRect(x: 300, y: 200, width: 400, height: 360))
  }

  // (c) 按在边上、离手柄远（1/4 处）：四条边各试一次
  @Test func c_edgeAwayFromHandle_top() {
    let h = Harness()
    h.makeSelection()
    h.drag(CGPoint(x: 400, y: 500), CGPoint(x: 400, y: 560))
    #expect(h.view.selection == CGRect(x: 300, y: 200, width: 400, height: 360))
    #expect(h.view.isAdjusting)
  }

  @Test func c_edgeAwayFromHandle_right() {
    let h = Harness()
    h.makeSelection()
    h.drag(CGPoint(x: 700, y: 275), CGPoint(x: 760, y: 275))
    #expect(h.view.selection == CGRect(x: 300, y: 200, width: 460, height: 300))
  }

  @Test func c_edgeAwayFromHandle_bottom() {
    let h = Harness()
    h.makeSelection()
    h.drag(CGPoint(x: 400, y: 200), CGPoint(x: 400, y: 150))
    #expect(h.view.selection == CGRect(x: 300, y: 150, width: 400, height: 350))
  }

  @Test func c_edgeAwayFromHandle_left() {
    let h = Harness()
    h.makeSelection()
    h.drag(CGPoint(x: 300, y: 275), CGPoint(x: 250, y: 275))
    #expect(h.view.selection == CGRect(x: 250, y: 200, width: 450, height: 300))
  }

  // (d) 从边外 4 pt 按下（上边 1/4 处）；以及边外 4 pt、正对中点手柄
  @Test func d_fourPointsOutsideEdge() {
    let h = Harness()
    h.makeSelection()
    h.drag(CGPoint(x: 400, y: 504), CGPoint(x: 400, y: 564))
    #expect(h.view.selection == CGRect(x: 300, y: 200, width: 400, height: 364))
  }

  @Test func d_fourPointsOutsideMidHandle() {
    let h = Harness()
    h.makeSelection()
    h.drag(CGPoint(x: 500, y: 504), CGPoint(x: 500, y: 564))
    #expect(h.view.selection == CGRect(x: 300, y: 200, width: 400, height: 364))
  }

  // (e) 选了标注工具（矩形）：拖角手柄；再拖下边 1/4 处
  @Test func e_cornerHandleWithTool() {
    let h = Harness()
    h.makeSelection()
    h.view.tool = .rectangle
    h.drag(CGPoint(x: 700, y: 500), CGPoint(x: 800, y: 600))
    #expect(h.view.selection == CGRect(x: 300, y: 200, width: 500, height: 400))
    #expect(h.view.annotations.isEmpty)
  }

  @Test func e_edgeWithTool() {
    let h = Harness()
    h.makeSelection()
    h.view.tool = .rectangle
    // 手拖边很少是正竖直的：横向偏 6 pt
    h.drag(CGPoint(x: 400, y: 200), CGPoint(x: 406, y: 150))
    #expect(h.view.selection == CGRect(x: 300, y: 150, width: 400, height: 350))
    #expect(h.view.annotations.isEmpty)
  }

  // 已有标注时拖上边：选区不该丢，标注也不该留在没有选区的屏上
  @Test func e_edgeDragKeepsSelectionWithAnnotations() {
    let h = Harness()
    h.makeSelection()
    h.view.tool = .rectangle
    h.drag(CGPoint(x: 350, y: 250), CGPoint(x: 450, y: 350))
    #expect(h.view.annotations.count == 1)
    h.drag(CGPoint(x: 400, y: 500), CGPoint(x: 400, y: 560))
    #expect(h.view.selection != nil)
    #expect(h.view.isAdjusting)
    #expect(h.view.selection != nil || h.view.annotations.isEmpty, "选区丢了但标注还留着")
  }

  // (f) 单击窗口得到选区后拖角；单击桌面截整屏后拖左上角
  @Test func f_windowClickThenCorner() {
    let h = Harness(windows: [CGRect(x: 100, y: 100, width: 600, height: 400)])
    h.click(CGPoint(x: 400, y: 300))
    #expect(h.view.selection == CGRect(x: 100, y: 100, width: 600, height: 400))
    #expect(h.view.isAdjusting)
    h.drag(CGPoint(x: 700, y: 100), CGPoint(x: 760, y: 60))
    #expect(h.view.selection == CGRect(x: 100, y: 60, width: 660, height: 440))
  }

  @Test func f_fullScreenClickThenCorner() {
    let h = Harness()
    h.click(CGPoint(x: 600, y: 400))
    #expect(h.view.selection == CGRect(x: 0, y: 0, width: 1200, height: 800))
    h.drag(CGPoint(x: 0, y: 800), CGPoint(x: 100, y: 700))
    #expect(h.view.selection == CGRect(x: 100, y: 0, width: 1100, height: 700))
  }

  // 整屏选区：屏幕边上（上边 1/4 处）往里拖
  @Test func f_fullScreenEdge() {
    let h = Harness()
    h.click(CGPoint(x: 600, y: 400))
    h.drag(CGPoint(x: 300, y: 800), CGPoint(x: 300, y: 700))
    #expect(h.view.selection == CGRect(x: 0, y: 0, width: 1200, height: 700))
  }

  // 调整时在选区外差几点按下、竖直拖出一个太小的框：算误触，恢复原来的选区
  @Test func tinyDragOutsideRestoresSelection() {
    let h = Harness()
    h.makeSelection()
    h.drag(CGPoint(x: 400, y: 540), CGPoint(x: 400, y: 600))
    #expect(h.view.selection == Self.initial)
    #expect(h.view.isAdjusting)
  }

  // 选着工具时 Esc 先收起工具，不直接结束截图
  @Test func escapeDropsToolFirst() {
    let h = Harness()
    h.makeSelection()
    h.view.tool = .rectangle
    let esc = NSEvent.keyEvent(
      with: .keyDown, location: .zero, modifierFlags: [], timestamp: 0,
      windowNumber: h.window.windowNumber, context: nil, characters: "\u{1b}",
      charactersIgnoringModifiers: "\u{1b}", isARepeat: false, keyCode: 53)!
    h.view.keyDown(with: esc)
    #expect(h.view.tool == nil)
    #expect(h.view.selection == Self.initial)
  }

  // (g) 工具栏浮现后按右下角手柄（及手柄下方 7 pt，仍在容差内）
  @Test func g_cornerAfterToolbarAppears() throws {
    let h = Harness()
    h.makeSelection()
    RunLoop.main.run(until: Date.now.addingTimeInterval(0.2))
    let toolbar = try #require(h.toolbar)
    #expect(!toolbar.isHidden)
    h.drag(CGPoint(x: 700, y: 193), CGPoint(x: 760, y: 150))
    #expect(h.intercepted == nil, "被 \(String(describing: h.intercepted)) 截走，工具栏 \(toolbar.frame)")
    #expect(h.view.selection == CGRect(x: 300, y: 150, width: 460, height: 350))
  }

  // 工具栏：在选区下方 10 pt，默认右边线对齐选区右边线（设置 › 截图「工具栏位置」，2026-11-05）；选「居中」时水平居中；
  // 选区贴着屏幕底时翻到上方，对齐方式不变（D4）
  @Test func toolbarUnderSelectionFlipsAboveNearBottom() throws {
    let h = Harness()
    h.makeSelection()
    let toolbar = try #require(h.toolbar)
    #expect(toolbar.isShown)
    #expect(toolbar.frame.maxY == Self.initial.minY - 10)
    h.view.select(CGRect(x: 500, y: 200, width: 600, height: 300))
    #expect(toolbar.frame.maxX == 1100 && toolbar.frame.maxY == 190)
    h.view.select(CGRect(x: 500, y: 20, width: 600, height: 300))
    #expect(toolbar.frame.maxX == 1100 && toolbar.frame.minY == 330)

    let centered = Harness()
    centered.view.styleDefaults.set("center", forKey: Prefs.screenshotToolbarAlign)
    centered.makeSelection()
    let bar = try #require(centered.toolbar)
    #expect(abs(bar.frame.midX - Self.initial.midX) <= 0.5)
    #expect(bar.frame.maxY == Self.initial.minY - 10)
    centered.view.select(CGRect(x: 300, y: 20, width: 400, height: 300))
    #expect(abs(bar.frame.midX - 500) <= 0.5)
    #expect(bar.frame.minY == 330)
  }

  // 画标注时栏不动；只有拖动 / 缩放 / 平移选区时才淡出让位
  @Test func toolbarStaysVisibleWhileAnnotating() throws {
    let h = Harness()
    h.makeSelection()
    let toolbar = try #require(h.toolbar)
    h.view.tool = .rectangle
    h.begin(CGPoint(x: 350, y: 250), to: CGPoint(x: 450, y: 350))
    #expect(toolbar.isShown)
    h.release(CGPoint(x: 450, y: 350))
    #expect(toolbar.isShown)
    #expect(h.view.annotations.count == 1)
    h.view.tool = nil
    h.begin(CGPoint(x: 600, y: 450), to: CGPoint(x: 620, y: 460))
    #expect(!toolbar.isShown)
    h.release(CGPoint(x: 620, y: 460))
    #expect(toolbar.isShown)
    #expect(h.view.selection == Self.initial.offsetBy(dx: 20, dy: 10))
  }

  // 数字键 1–9、0 按栏里的顺序选工具，再按一次收起
  @Test func digitKeysChooseAndToggleTools() {
    let h = Harness()
    h.makeSelection()
    h.key(kVK_ANSI_5, "5")
    #expect(h.view.tool == .pen)
    h.key(kVK_ANSI_5, "5")
    #expect(h.view.tool == nil)
    h.key(kVK_ANSI_0, "0")
    #expect(h.view.tool == .spotlight)
  }

  // 保存 ▾ 弹 HUD 菜单（在栏下方）；Esc 先收菜单（工具还在），点外面也只收菜单
  @Test func saveCaretOpensHUDMenu() throws {
    let h = Harness()
    h.makeSelection()
    h.view.tool = .rectangle
    let toolbar = try #require(h.toolbar)
    try #require(toolbar.button(for: .saveMenu)).performClick(nil)
    let menu = try #require(h.menu)
    #expect(menu.frame.maxY <= toolbar.frame.minY)
    h.key(kVK_Escape, "\u{1b}")
    #expect(h.menu == nil)
    #expect(h.view.tool == .rectangle)
    try #require(toolbar.button(for: .saveMenu)).performClick(nil)
    #expect(h.menu != nil)
    h.click(CGPoint(x: 900, y: 700))
    #expect(h.menu == nil)
    #expect(h.view.selection == Self.initial)
    #expect(h.view.isAdjusting)
  }

  // 在选区里 / 边上按下还没拖开（比如点一下取消选中标注）：栏不闪；拖开了才淡出
  @Test func pressWithoutDragKeepsToolbar() throws {
    let h = Harness()
    h.makeSelection()
    let toolbar = try #require(h.toolbar)
    for point in [CGPoint(x: 500, y: 350), CGPoint(x: 700, y: 350)] {
      h.down(point)
      #expect(toolbar.isShown, "\(point)")
      h.release(point)
      #expect(toolbar.isShown)
    }
    #expect(h.view.selection == Self.initial)
  }

  /// 工具栏的把手（issue #65）在遮罩里的中心点
  private static func gripCenter(_ h: Harness) throws -> CGPoint {
    let toolbar = try #require(h.toolbar)
    func find(_ view: NSView) -> BarGrip? {
      view as? BarGrip ?? view.subviews.firstNonNil(find)
    }
    let grip = try #require(find(toolbar))
    return grip.convert(CGPoint(x: grip.bounds.midX, y: grip.bounds.midY), to: h.view)
  }

  /// 按在不接按下的子视图上（把手、栏的空隙）：同 AppKit，事件发给命中的视图，它顺着响应链交给遮罩
  private static func forwardDrag(
    _ h: Harness, from start: CGPoint, by delta: CGVector = .zero, clicks: Int = 1
  ) throws {
    let hit = try #require(h.window.contentView?.hitTest(start))
    #expect(!(hit is NSControl) && hit !== h.view, "命中了 \(hit)")
    hit.mouseDown(with: h.event(.leftMouseDown, start, clicks: clicks))
    let end = CGPoint(x: start.x + delta.dx, y: start.y + delta.dy)
    if delta != .zero {
      for step in 1...4 {
        let t = CGFloat(step) / 4
        hit.mouseDragged(
          with: h.event(
            .leftMouseDragged, CGPoint(x: start.x + delta.dx * t, y: start.y + delta.dy * t)))
      }
    }
    hit.mouseUp(with: h.event(.leftMouseUp, end, clicks: clicks))
  }

  // issue #65：按住把手（或按钮之间的空隙）拖，栏跟着走，选区、标注、工具都不动；之后挪选区栏留在原地；双击把手回到贴着
  // 选区的位置；重新选区域也回去
  @Test func toolbarDragsByGripAndResets() throws {
    let h = Harness()
    h.view.select(CGRect(x: 200, y: 200, width: 600, height: 400))
    h.view.tool = .rectangle
    let toolbar = try #require(h.toolbar)
    let auto = toolbar.frame.origin
    #expect(toolbar.isBlank(at: h.view.convert(try Self.gripCenter(h), to: toolbar)))
    let rectangle = try #require(toolbar.button(for: .tool(.rectangle)))
    #expect(!toolbar.isBlank(at: rectangle.convert(CGPoint(x: 16, y: 16), to: toolbar)))
    try Self.forwardDrag(h, from: try Self.gripCenter(h), by: CGVector(dx: 0, dy: 300))
    #expect(toolbar.frame.origin == CGPoint(x: auto.x, y: auto.y + 300))
    #expect(toolbar.isShown)
    #expect(h.view.selection == CGRect(x: 200, y: 200, width: 600, height: 400))
    #expect(h.view.annotations.isEmpty && h.view.tool == .rectangle)
    // 样式托盘跟着栏：栏挪到选区中线上面，托盘叠在栏上面
    let tray = try #require(h.styleBar)
    #expect(tray.frame.minY >= toolbar.frame.maxY)
    // 挪选区（不拿工具）：栏留在拖到的地方
    h.view.tool = nil
    h.drag(CGPoint(x: 300, y: 300), CGPoint(x: 320, y: 310))
    #expect(h.view.selection == CGRect(x: 220, y: 210, width: 600, height: 400))
    #expect(toolbar.frame.origin == CGPoint(x: auto.x, y: auto.y + 300))
    // 双击把手：回到贴着（挪过的）选区
    try Self.forwardDrag(h, from: try Self.gripCenter(h), clicks: 2)
    // 靠右、左边夹在屏内 10（栏比选区宽，挪之前就贴着那条 10）
    #expect(
      toolbar.frame.origin == CGPoint(x: max(10, 820 - toolbar.frame.width), y: auto.y + 10))
    // 拖出屏幕：夹回屏内 10
    try Self.forwardDrag(h, from: try Self.gripCenter(h), by: CGVector(dx: -2000, dy: -2000))
    #expect(toolbar.frame.origin == CGPoint(x: 10, y: 10))
    // 重新选区域（D、单击窗口都走 select）：回到贴着选区
    h.view.select(CGRect(x: 200, y: 200, width: 600, height: 400))
    #expect(toolbar.frame.origin == auto)
    // 按钮之间的空隙也能拖（撤销钮和重做钮之间的 2 pt）
    let undo = try #require(toolbar.button(for: .undo))
    let gap = undo.convert(CGPoint(x: undo.bounds.maxX + 1, y: undo.bounds.midY), to: h.view)
    try Self.forwardDrag(h, from: gap, by: CGVector(dx: 30, dy: 0))
    #expect(toolbar.frame.origin == CGPoint(x: auto.x + 30, y: auto.y))
    // 右键回到待选、重新框：回到贴着新选区
    h.view.rightMouseDown(with: h.event(.rightMouseDown, CGPoint(x: 100, y: 100)))
    h.drag(CGPoint(x: 200, y: 200), CGPoint(x: 800, y: 600))
    #expect(toolbar.frame.origin == auto)
  }

  // issue #65：H 藏起工具栏、样式托盘和尺寸胶囊，快捷键、画标注照常，再按一次回来（录屏不管 H：perform 里 annotates 挡着）
  @Test func hideKeyTogglesBars() throws {
    let h = Harness()
    h.makeSelection()
    h.view.tool = .rectangle
    let toolbar = try #require(h.toolbar)
    let tray = try #require(h.styleBar)
    let size = try #require(h.sizeField)
    #expect(toolbar.isShown && tray.isShown && !size.isHidden)
    h.key(kVK_ANSI_H, "h")
    #expect(!toolbar.isShown && !tray.isShown && size.isHidden)
    #expect(h.view.announcement?.contains("H") == true)
    h.key(kVK_ANSI_2, "2")
    #expect(h.view.tool == .ellipse)
    h.drag(CGPoint(x: 350, y: 250), CGPoint(x: 450, y: 350))
    #expect(h.view.annotations.count == 1)
    #expect(!toolbar.isShown && size.isHidden)
    h.key(kVK_ANSI_H, "h")
    #expect(toolbar.isShown && tray.isShown && !size.isHidden)
  }

  // 认元素（2026-11-08 拍板）：悬停停在最小那层，滚轮往上大一层、往下小一层（到窗口为止），单击选中停着的那层
  @Test func hoverPicksSmallestElementAndWheelChangesLayer() {
    let window = CGRect(x: 100, y: 100, width: 600, height: 500)
    let h = Harness(windows: [window], owners: [[4242]], findsElements: true)
    let row = CGRect(x: 120, y: 300, width: 300, height: 30)
    let list = CGRect(x: 110, y: 120, width: 320, height: 440)
    // 最里面在前：一个太小的图标、行、列表、窗口
    _ = h.fakeElements(
      [CGRect(x: 130, y: 305, width: 16, height: 16), row, list, window],
      names: ["图像", "行", "列表", "窗口"])
    h.move(CGPoint(x: 200, y: 312))
    #expect(h.view.accessibilityLabel() == "待选，行 300 × 30 像素")
    h.scroll(up: true)
    #expect(h.view.accessibilityLabel() == "待选，列表 320 × 440 像素")
    #expect(h.view.announcement == "列表 320 × 440")
    h.scroll(up: true)
    #expect(h.view.accessibilityLabel() == "待选，窗口 600 × 500 像素")
    h.scroll(up: true)  // 到头了：不动
    #expect(h.view.accessibilityLabel() == "待选，窗口 600 × 500 像素")
    h.scroll(up: false)
    #expect(h.view.accessibilityLabel() == "待选，列表 320 × 440 像素")
    // 换到大的那层之后，指针在那层里挪：停在那层
    h.move(CGPoint(x: 250, y: 200))
    #expect(h.view.accessibilityLabel() == "待选，列表 320 × 440 像素")
    h.down(CGPoint(x: 250, y: 200))
    h.release(CGPoint(x: 250, y: 200))
    #expect(h.view.selection == list)
    #expect(h.view.isAdjusting)
  }

  // 评审：换到大的那层之后移到桌面再回来，回到最小那层；单击时手抖出了那层（没到拖动的 3 点）也选按下时那层
  @Test func hoverResetsOffWindowAndClickKeepsPressedLayer() {
    let window = CGRect(x: 100, y: 100, width: 600, height: 500)
    let h = Harness(windows: [window], owners: [[4242]], findsElements: true)
    let list = CGRect(x: 110, y: 120, width: 320, height: 440)
    _ = h.fakeElements(
      [CGRect(x: 120, y: 300, width: 300, height: 30), list, window], names: ["行", "列表", "窗口"])
    h.move(CGPoint(x: 200, y: 312))
    h.scroll(up: true)
    #expect(h.view.accessibilityLabel() == "待选，列表 320 × 440 像素")
    h.move(CGPoint(x: 50, y: 50))
    h.move(CGPoint(x: 200, y: 312))
    #expect(h.view.accessibilityLabel() == "待选，行 300 × 30 像素")
    h.scroll(up: true)
    h.begin(CGPoint(x: 429, y: 200), to: CGPoint(x: 431, y: 200))
    h.release(CGPoint(x: 431, y: 200))
    #expect(h.view.selection == list)
  }

  // 停在一行里的字上先框整行；滚轮往下换成那行字，指针还在字里就停着，出了字回到整行；单击截下停着的那层
  @Test func hoverStartsAtTheWholeRow() {
    let window = CGRect(x: 100, y: 100, width: 600, height: 500)
    let text = CGRect(x: 130, y: 305, width: 120, height: 20)
    let row = CGRect(x: 120, y: 300, width: 300, height: 30)
    let list = CGRect(x: 110, y: 110, width: 320, height: 440)
    let h = Harness(windows: [window], owners: [[4242]], findsElements: true)
    _ = h.fakeElements(
      [text, row, list, window], names: ["文本", "行", "列表", "窗口"],
      roles: ["AXStaticText", "AXRow", "AXTable", "AXWindow"])
    h.move(CGPoint(x: 200, y: 312))
    #expect(h.view.accessibilityLabel() == "待选，行 300 × 30 像素")
    h.scroll(up: false)
    #expect(h.view.accessibilityLabel() == "待选，文本 120 × 20 像素")
    h.move(CGPoint(x: 220, y: 312))
    #expect(h.view.accessibilityLabel() == "待选，文本 120 × 20 像素")
    // 出了那行字：回到整行（假的 App 问哪都答同一串，字不包住这一点就滤掉了）
    h.move(CGPoint(x: 400, y: 312))
    #expect(h.view.accessibilityLabel() == "待选，行 300 × 30 像素")
    // 从整行往上是列表，往下回到整行
    h.move(CGPoint(x: 200, y: 312))
    h.scroll(up: true)
    #expect(h.view.accessibilityLabel() == "待选，列表 320 × 440 像素")
    h.scroll(up: false)
    #expect(h.view.accessibilityLabel() == "待选，行 300 × 30 像素")
    h.click(CGPoint(x: 200, y: 312))
    #expect(h.view.selection == row)
  }

  // 菜单栏那条依次问前台 App 和控制中心：前台 App 在右边只答得出整条菜单栏，就问下一个（时钟高 22 也算一层）
  @Test func menuBarAsksEachOwnerInTurn() {
    let bar = CGRect(x: 0, y: 762, width: 1200, height: 38)
    let h = Harness(windows: [bar], owners: [[100, 200]], findsElements: true)
    let origin = h.window.frame.origin
    var asked: [pid_t] = []
    h.session.findElements = { pid, point in
      asked.append(pid)
      // 前台 App 答得出左边自己的菜单，右边只答得出整条；控制中心答得出时钟
      let chain =
        pid == 100
        ? (point.x - origin.x < 300 ? [CGRect(x: 40, y: 762, width: 66, height: 38), bar] : [bar])
        : [CGRect(x: 1000, y: 770, width: 126, height: 22), bar]
      return .chain(
        chain.map {
          ElementFinder.Layer(frame: $0.offsetBy(dx: origin.x, dy: origin.y), name: "菜单栏项")
        })
    }
    h.move(CGPoint(x: 1050, y: 780))
    #expect(asked.prefix(2) == [100, 200])
    #expect(h.view.accessibilityLabel() == "待选，菜单栏项 126 × 22 像素")
    // 前台 App 答出来了就不再问控制中心
    asked = []
    h.move(CGPoint(x: 60, y: 780))
    #expect(asked == [100])
    #expect(h.view.accessibilityLabel() == "待选，菜单栏项 66 × 38 像素")
  }

  // Tab 在「认元素 / 只认窗口」之间切，顶部提示（旁白的帮助）跟着换
  @Test func tabTogglesWindowOnly() {
    let window = CGRect(x: 100, y: 100, width: 600, height: 500)
    let h = Harness(windows: [window], owners: [[4242]], findsElements: true)
    _ = h.fakeElements([CGRect(x: 120, y: 300, width: 300, height: 30), window])
    h.move(CGPoint(x: 200, y: 312))
    #expect(h.view.accessibilityHelp()?.contains("Tab 只认窗口") == true)
    #expect(h.view.accessibilityLabel() == "待选，组 300 × 30 像素")
    h.key(kVK_Tab, "\t")
    #expect(h.session.windowOnly)
    #expect(h.view.accessibilityLabel() == "待选，窗口 600 × 500 像素")
    #expect(h.view.accessibilityHelp()?.contains("Tab 认元素") == true)
    h.down(CGPoint(x: 200, y: 312))
    h.release(CGPoint(x: 200, y: 312))
    #expect(h.view.selection == window)
    h.view.reset()
    h.key(kVK_Tab, "\t")
    h.move(CGPoint(x: 201, y: 312))
    #expect(h.view.accessibilityLabel() == "待选，组 300 × 30 像素")
  }

  // ⌥S 盖回截图的截图翻译也认元素（2026-11-16 用户：悬停框出那一块、单击就翻它）：提示里有单击、滚轮、Tab；
  // 单击用停着的那层去翻（交给翻译的正是那一块），翻完图上贴了译文；不认元素时单击翻整扇窗口
  @Test func autoTranslateClickTranslatesHoveredElement() async throws {
    let window = CGRect(x: 100, y: 100, width: 600, height: 500)
    let row = CGRect(x: 120, y: 300, width: 300, height: 30)
    let context = try #require(
      CGContext(
        data: nil, width: 40, height: 30, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    context.fill(CGRect(x: 0, y: 0, width: 40, height: 30))
    let patch = try #require(context.makeImage())
    for elements in [true, false] {
      let session = SelectionSession(mode: .capture)
      session.autoTranslates = true
      let h = Harness(
        windows: [window], owners: [[4242]], findsElements: elements, session: session)
      if elements { _ = h.fakeElements([row, window], names: ["行", "窗口"]) }
      var asked: [CGSize] = []
      h.view.translateHandler = { shot, _ in
        let image = shot.image
        asked.append(CGSize(width: image.width, height: image.height))
        return .init(image: patch)
      }
      let original = h.view.image
      let parts = h.view.accessibilityHelp()?.components(separatedBy: Island.comma) ?? []
      #expect(
        parts
          == ["拖动框选要翻译的文字"]
          + (elements ? ["单击翻译", "滚轮 换大小", "Tab 只认窗口"] : ["单击翻译窗口"]) + ["Esc 取消"])
      h.move(CGPoint(x: 200, y: 312))
      h.click(CGPoint(x: 200, y: 312))
      let picked = elements ? row : window
      #expect(h.view.selection == picked)
      for _ in 0..<500 where h.view.image === original {
        try await Task.sleep(for: .milliseconds(10))
      }
      #expect(asked == [picked.size])
      #expect(h.view.image !== original)
    }
  }

  // 「长截图」的快捷键（2026-12-24）：框完松手、单击选中就转长截图，不用再按 S；太矮的留在调整里提示
  @Test func autoScrollStartsWhenTheRegionIsPicked() async {
    let window = CGRect(x: 100, y: 100, width: 600, height: 500)
    let session = SelectionSession(mode: .capture)
    session.autoScrolls = true
    var h = Harness(windows: [window], session: session)
    #expect(h.view.accessibilityHelp()?.contains("拖动框选要滚动截取的区域") == true)
    let outcome = await h.outcome { h.click(CGPoint(x: 200, y: 312)) }
    guard case .scroll(let region)? = outcome else {
      Issue.record("没有转长截图：\(String(describing: outcome))")
      return
    }
    #expect(region.size == window.size)

    let short = SelectionSession(mode: .capture)
    short.autoScrolls = true
    h = Harness(windows: [window], session: short)
    h.drag(CGPoint(x: 150, y: 200), CGPoint(x: 400, y: 220))
    #expect(h.view.selection?.height == 20 && h.view.isAdjusting)
  }

  // 问超时的 App 这次框选不再问、只认窗口；本 App 自己的窗口不问；不认元素时提示照旧
  @Test func silentAppsAndOwnWindowsStayWindowOnly() {
    let window = CGRect(x: 100, y: 100, width: 600, height: 500)
    var h = Harness(windows: [window], owners: [[4242]])
    h.session.findsElements = true
    var asked = 0
    h.session.findElements = { _, _ in
      asked += 1
      return .unresponsive
    }
    for x in [200, 260, 320] { h.move(CGPoint(x: x, y: 312)) }
    #expect(asked == 1)
    #expect(h.session.silentApps == [4242])
    #expect(h.view.accessibilityLabel() == "待选，窗口 600 × 500 像素")

    h = Harness(windows: [window], owners: [[getpid()]])
    let count = h.fakeElements([CGRect(x: 120, y: 300, width: 300, height: 30)])
    h.move(CGPoint(x: 200, y: 312))
    #expect(count() == 0)
    #expect(h.view.accessibilityLabel() == "待选，窗口 600 × 500 像素")

    h = Harness(windows: [window], owners: [[4242]])
    #expect(h.view.accessibilityHelp()?.contains("单击选中窗口") == true)
    #expect(h.view.accessibilityHelp()?.contains("Tab") == false)
  }

  // 第三轮 B1：刚叫醒的 App（也认网页里的元素）还只认到很粗的一块时，指针停着不动到 0.4 s 再问一次、变细；
  // 遮罩收了不问；本来就细的不重问；刚叫醒时问超时的不记成卡住。假的 App 没有缓存、每次悬停都会问，所以只看
  // 「停着不动的那段时间里有没有再问」
  @Test func wokenAppIsAskedAgainWhileCoarse() async throws {
    let window = CGRect(x: 100, y: 100, width: 600, height: 500)
    let row = CGRect(x: 120, y: 300, width: 300, height: 30)
    let point = CGPoint(x: 200, y: 312)
    let origin = CGPoint(x: -20000, y: -20000)
    /// ready：网页那棵树建好了没有（没建好只答整块）
    final class Fake {
      var asked = 0
      var ready = false
    }
    func woken(views: Bool, ready: Bool = false) -> (Harness, Fake) {
      let h = Harness(windows: [window], owners: [[4242]], findsElements: true)
      if views { h.session.views = [h.view] }
      h.session.hits.woken[4242] = .now
      let fake = Fake()
      fake.ready = ready
      h.session.findElements = { _, _ in
        fake.asked += 1
        return .chain(
          (fake.ready ? [row, window] : [window]).map {
            ElementFinder.Layer(frame: $0.offsetBy(dx: origin.x, dy: origin.y), name: "组")
          })
      }
      return (h, fake)
    }
    /// 等排好的那次重问跑完（到点时先把 pid 摘出 rechecking、同一拍里问完）。按轮数等，不按墙上时间：全量跑时主线程挤，
    /// 到点的那一拍可能排在几秒以后
    func settle(_ h: Harness) async throws {
      for _ in 0..<500 where !h.view.rechecking.isEmpty {
        try await Task.sleep(for: .milliseconds(10))
      }
      #expect(h.view.rechecking.isEmpty)
    }
    var (h, fake) = woken(views: true)
    h.move(point)
    #expect(h.view.accessibilityLabel() == "待选，窗口 600 × 500 像素")
    #expect(h.view.rechecking == [4242])
    var before = fake.asked
    fake.ready = true
    try await settle(h)
    #expect(fake.asked > before)
    #expect(h.view.accessibilityLabel() == "待选，组 300 × 30 像素")
    // 遮罩已经收了（finish 清掉 views）：到点不问
    (h, fake) = woken(views: false)
    h.move(point)
    #expect(h.view.rechecking == [4242])
    before = fake.asked
    try await settle(h)
    #expect(fake.asked == before)
    // 本来就认得细：不排
    (h, fake) = woken(views: true, ready: true)
    h.move(point)
    #expect(h.view.rechecking.isEmpty)
    // 刚叫醒时问超时：这次只给窗口，不记成卡住；叫醒很久以前的照旧记
    h = Harness(windows: [window], owners: [[4242]], findsElements: true)
    h.session.hits.woken[4242] = .now
    h.session.findElements = { _, _ in .unresponsive }
    h.move(point)
    #expect(h.session.silentApps.isEmpty)
    h = Harness(windows: [window], owners: [[4242]], findsElements: true)
    h.session.hits.woken[4242] = .now - .seconds(5)
    h.session.findElements = { _, _ in .unresponsive }
    h.move(point)
    #expect(h.session.silentApps == [4242])
  }

  // 进场时光标就在窗口上：洞和粉框从光标处的零尺寸占位长出来，不从屏幕左下角 (0, 0) 飞过来
  @Test func hoverMorphStartsAtCursor() {
    let h = Harness(windows: [CGRect(x: 100, y: 100, width: 400, height: 300)])
    let cursor = CGPoint(x: 300, y: 250)
    h.view.mouse = cursor
    let starts = h.view.subviews.compactMap(\.layer).flatMap { $0.sublayers ?? [] }
      .compactMap { $0.animation(forKey: "morph") as? CABasicAnimation }
      .map { ($0.fromValue as! CGPath).boundingBoxOfPath }
    if Style.reduceMotion { return #expect(starts.isEmpty) }
    #expect(starts.count == 2)
    #expect(starts.contains(CGRect(origin: cursor, size: .zero)), "\(starts)")
    #expect(!starts.contains(.zero), "\(starts)")
  }

  // 悬停在边上：那条边（角）是「热」的，对应手柄放大、边加粗
  @Test func hoveringEdgeMarksHandleHot() {
    let h = Harness()
    h.makeSelection()
    h.move(CGPoint(x: 400, y: 502))
    #expect(h.view.hotHandle == .top)
    h.move(CGPoint(x: 703, y: 198))
    #expect(h.view.hotHandle == .bottomRight)
    h.move(CGPoint(x: 500, y: 350))
    #expect(h.view.hotHandle == nil)
  }

  // 拖左边翻过右边：加粗的边、放大的手柄换到右边（光标那一侧），松手后选区在原右边的右侧
  @Test func hotEdgeFollowsWhenDraggedAcrossOppositeEdge() {
    let h = Harness()
    h.makeSelection()
    h.begin(CGPoint(x: 300, y: 350), to: CGPoint(x: 800, y: 350))
    #expect(h.view.selection == CGRect(x: 700, y: 200, width: 100, height: 300))
    #expect(h.view.hotHandle == .right)
    h.release(CGPoint(x: 800, y: 350))
    #expect(h.view.selection == CGRect(x: 700, y: 200, width: 100, height: 300))
  }

  // 空格只平移这一次拖出来的新框：拖之前就按着空格，从选区外拖是框新选区（不是平移旧的）；拖动中按下空格才平移
  @Test func spaceHeldBeforeDragStillDrawsNewSelection() {
    let h = Harness()
    h.makeSelection()
    h.key(kVK_Space, " ")
    h.drag(CGPoint(x: 800, y: 550), CGPoint(x: 1000, y: 700))
    #expect(h.view.selection == CGRect(x: 800, y: 550, width: 200, height: 150))
    #expect(h.view.isAdjusting)
    // 拖动中按下空格：整块平移，锚点跟着走
    let fresh = Harness()
    fresh.begin(CGPoint(x: 100, y: 100), to: CGPoint(x: 300, y: 200))
    fresh.key(kVK_Space, " ")
    fresh.view.mouseDragged(with: fresh.event(.leftMouseDragged, CGPoint(x: 350, y: 220)))
    #expect(fresh.view.selection == CGRect(x: 150, y: 120, width: 200, height: 100))
    fresh.release(CGPoint(x: 350, y: 220))
  }

  // ⇧ 框选：正方形；拖动中按下 / 松开 ⇧ 立刻重算
  @Test func shiftDrawsSquareAndReactsMidDrag() {
    let h = Harness()
    h.drag(CGPoint(x: 300, y: 200), CGPoint(x: 500, y: 260), flags: .shift)
    #expect(h.view.selection == CGRect(x: 300, y: 200, width: 200, height: 200))
    let other = Harness()
    other.begin(CGPoint(x: 300, y: 200), to: CGPoint(x: 500, y: 260))
    #expect(other.view.selection == CGRect(x: 300, y: 200, width: 200, height: 60))
    other.modifiers(.shift)
    #expect(other.view.selection == CGRect(x: 300, y: 200, width: 200, height: 200))
    other.modifiers([])
    #expect(other.view.selection == CGRect(x: 300, y: 200, width: 200, height: 60))
    other.release(CGPoint(x: 500, y: 260))
    #expect(other.view.isAdjusting)
  }

  // ⌥ 框选：按下的点是中心
  @Test func optionDrawsFromCenter() {
    let h = Harness()
    h.drag(CGPoint(x: 500, y: 400), CGPoint(x: 600, y: 450), flags: .option)
    #expect(h.view.selection == CGRect(x: 400, y: 350, width: 200, height: 100))
  }

  // 6 pt 内吸到冻结时的窗口边（拖动时画参考线、松手清掉）；⌃ 暂停吸附；拖边也吸屏幕边
  @Test func snapsToWindowEdgesUnlessControl() {
    let windows = [CGRect(x: 100, y: 100, width: 600, height: 400)]
    let h = Harness(windows: windows)
    h.begin(CGPoint(x: 150, y: 150), to: CGPoint(x: 704, y: 450))
    #expect(h.view.selection == CGRect(x: 150, y: 150, width: 550, height: 300))
    #expect(h.view.guides.x == 700)
    #expect(h.view.guides.y == nil)
    h.release(CGPoint(x: 704, y: 450))
    #expect(h.view.guides.x == nil)
    #expect(h.view.selection == CGRect(x: 150, y: 150, width: 550, height: 300))
    // 上边拖到离屏幕顶 4 pt：吸到顶
    h.begin(CGPoint(x: 400, y: 450), to: CGPoint(x: 400, y: 796))
    #expect(h.view.guides.y == 800)
    h.release(CGPoint(x: 400, y: 796))
    #expect(h.view.selection == CGRect(x: 150, y: 150, width: 550, height: 650))

    let free = Harness(windows: windows)
    free.begin(CGPoint(x: 150, y: 150), to: CGPoint(x: 704, y: 450), flags: .control)
    #expect(free.view.guides.x == nil)
    free.release(CGPoint(x: 704, y: 450), flags: .control)
    #expect(free.view.selection == CGRect(x: 150, y: 150, width: 554, height: 300))
  }

  // ⌘ + 方向键推外、⌥ + 方向键收里（↑ 是上边），⇧ 10 点；普通方向键仍是平移
  @Test func commandAndOptionArrowsPushAndPullEdges() {
    let h = Harness()
    h.makeSelection()
    h.arrow(kVK_RightArrow, flags: .command)
    #expect(h.view.selection == CGRect(x: 300, y: 200, width: 401, height: 300))
    h.arrow(kVK_LeftArrow, flags: .option)
    #expect(h.view.selection == CGRect(x: 301, y: 200, width: 400, height: 300))
    h.arrow(kVK_UpArrow, flags: .command)
    #expect(h.view.selection == CGRect(x: 301, y: 200, width: 400, height: 301))
    h.arrow(kVK_RightArrow, flags: [.command, .shift])
    #expect(h.view.selection == CGRect(x: 301, y: 200, width: 410, height: 301))
    h.arrow(kVK_DownArrow, flags: .option)
    #expect(h.view.selection == CGRect(x: 301, y: 201, width: 410, height: 300))
    h.arrow(kVK_RightArrow)
    #expect(h.view.selection == CGRect(x: 302, y: 201, width: 410, height: 300))
  }

  // 点一下边 / 角、再按方向键，只动它（issue #126）；Esc、按别处、选中标注、拖开都取消，方向键又回到挪整个选区
  @Test func arrowsMoveTheClickedEdge() async {
    let h = Harness()
    h.makeSelection()
    h.click(CGPoint(x: 700, y: 350))
    #expect(h.view.activeHandle == .right)
    h.arrow(kVK_RightArrow)
    #expect(h.view.selection == CGRect(x: 300, y: 200, width: 401, height: 300))
    h.arrow(kVK_LeftArrow, flags: .shift)
    #expect(h.view.selection == CGRect(x: 300, y: 200, width: 391, height: 300))
    h.arrow(kVK_UpArrow)
    #expect(h.view.selection == CGRect(x: 300, y: 200, width: 391, height: 300), "和边平行的不动")
    // 角：横竖都动；鼠标挪开了也还是它
    h.click(CGPoint(x: 691, y: 200))
    #expect(h.view.activeHandle == .bottomRight)
    h.move(CGPoint(x: 450, y: 350))
    h.arrow(kVK_DownArrow)
    h.arrow(kVK_RightArrow)
    #expect(h.view.selection == CGRect(x: 300, y: 199, width: 392, height: 301))
    // Esc 只取消它，不退出截图；再按方向键挪整个选区
    let outcome = await h.outcome {
      h.key(kVK_Escape, "\u{1B}")
      #expect(h.view.activeHandle == nil && h.view.selection != nil)
      h.arrow(kVK_RightArrow)
      #expect(h.view.selection == CGRect(x: 301, y: 199, width: 392, height: 301))
    }
    if case .color? = outcome {} else { Issue.record("Esc 把截图退掉了") }
    // 点选区里面：取消
    h.click(CGPoint(x: 301, y: 350))
    #expect(h.view.activeHandle == .left)
    h.click(CGPoint(x: 450, y: 350))
    #expect(h.view.activeHandle == nil)
    // 点选区外面：选区照旧，之后的方向键不只动那条边
    h.click(CGPoint(x: 301, y: 350))
    h.click(CGPoint(x: 1100, y: 700))
    #expect(h.view.activeHandle == nil)
    // 拖开了是拖边，不算点；拖开 2 点以内（手抖）算
    h.drag(CGPoint(x: 693, y: 350), CGPoint(x: 720, y: 350))
    #expect(h.view.activeHandle == nil)
    h.drag(CGPoint(x: 720, y: 350), CGPoint(x: 722, y: 350))
    #expect(h.view.activeHandle == .right)
  }

  // 选中标注和点过的边只有一个：点边放下标注，选中标注放下边
  @Test func clickedEdgeAndSelectedAnnotationExclude() throws {
    let h = Harness()
    h.makeSelection()
    h.view.tool = .rectangle
    h.drag(CGPoint(x: 400, y: 300), CGPoint(x: 500, y: 400))
    #expect(h.view.selectedAnnotation != nil)
    h.click(CGPoint(x: 700, y: 350))
    #expect(h.view.activeHandle == .right && h.view.selectedAnnotation == nil)
    let drawn = h.view.annotations
    h.arrow(kVK_RightArrow)
    #expect(h.view.selection?.width == 401 && h.view.annotations == drawn, "标注不动")
    h.view.selectedAnnotation = drawn.first?.id
    #expect(h.view.activeHandle == nil)
    h.arrow(kVK_RightArrow)
    #expect(h.view.selection?.width == 401 && h.view.annotations != drawn)
    // 工具拿着时 Esc 先取消边，再按才收起工具
    h.click(CGPoint(x: 701, y: 350))
    h.key(kVK_Escape, "\u{1B}")
    #expect(h.view.activeHandle == nil && h.view.tool == .rectangle)
  }

  // 视网膜屏（一点两个像素）：方向键一下是一个像素，⇧ 是十个；⌘ / ⌥ 推边、点过的边同样。录屏也是
  @Test(arguments: [SelectionView.Mode.capture, .record]) func arrowsStepByPixels(
    mode: SelectionView.Mode
  ) throws {
    let context = try #require(
      CGContext(
        data: nil, width: 2400, height: 1600, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    let h = Harness(mode: mode, image: try #require(context.makeImage()))
    h.makeSelection()
    h.arrow(kVK_RightArrow)
    #expect(h.view.selection == CGRect(x: 300.5, y: 200, width: 400, height: 300))
    h.arrow(kVK_LeftArrow, flags: .shift)
    #expect(h.view.selection == CGRect(x: 295.5, y: 200, width: 400, height: 300))
    h.arrow(kVK_RightArrow, flags: .command)
    h.arrow(kVK_DownArrow, flags: .option)
    #expect(h.view.selection == CGRect(x: 295.5, y: 200.5, width: 400.5, height: 299.5))
    h.click(CGPoint(x: 696, y: 350))
    h.arrow(kVK_RightArrow)
    #expect(h.view.selection == CGRect(x: 295.5, y: 200.5, width: 401, height: 299.5))
  }

  // 尺寸胶囊：点宽 → 输入像素、Tab 到高、↩ 生效；左上角不动，键盘还给遮罩
  @Test func sizeFieldAppliesTypedPixelsKeepingTopLeft() throws {
    let h = Harness()
    h.makeSelection()
    let field = try #require(h.sizeField)
    #expect(field.isInteractive)
    h.clickSize(.width)
    #expect(field.isEditing)
    let editor = try #require(h.fieldEditor)
    editor.selectAll(nil)
    editor.insertText("640", replacementRange: NSRange(location: NSNotFound, length: 0))
    editor.doCommand(by: #selector(NSResponder.insertTab(_:)))
    let height = try #require(h.fieldEditor)
    height.selectAll(nil)
    height.insertText("480", replacementRange: NSRange(location: NSNotFound, length: 0))
    height.doCommand(by: #selector(NSResponder.insertNewline(_:)))
    #expect(!field.isEditing)
    #expect(h.window.firstResponder === h.view)
    #expect(h.view.selection == CGRect(x: 300, y: 20, width: 640, height: 480))
    // 再点高、改完点别处：也提交
    h.clickSize(.height)
    let again = try #require(h.fieldEditor)
    again.selectAll(nil)
    again.insertText("400", replacementRange: NSRange(location: NSNotFound, length: 0))
    h.click(CGPoint(x: 1100, y: 700))
    #expect(!field.isEditing)
    #expect(h.window.firstResponder === h.view)
    #expect(h.view.selection == CGRect(x: 300, y: 100, width: 640, height: 400))
  }

  // 比例菜单选 16:9：立刻套用（顶边、水平中心不动）并锁住，之后拖角保持 16:9；选区一动开着的菜单就收起
  @Test func lockedRatioAppliesAndConstrainsResize() throws {
    let h = Harness()
    h.makeSelection()
    h.clickSize(nil)
    #expect(h.menu != nil)
    h.arrow(kVK_RightArrow)
    #expect(h.menu == nil, "方向键挪了选区，菜单该收起")
    h.arrow(kVK_LeftArrow)
    h.clickSize(nil)
    h.pick("16:9")
    #expect(h.menu == nil)
    #expect(h.session.lockedRatio == 16.0 / 9)
    #expect(h.view.selection == CGRect(x: 300, y: 275, width: 400, height: 225))
    h.drag(CGPoint(x: 700, y: 500), CGPoint(x: 800, y: 600))
    let selection = try #require(h.view.selection)
    #expect(selection.origin == CGPoint(x: 300, y: 275))
    #expect(abs(selection.width / selection.height - 16.0 / 9) < 1e-6)
    #expect(selection.height == 325)
    // 自由：解锁
    h.clickSize(nil)
    h.pick("自由")
    #expect(h.session.lockedRatio == nil)
  }

  // 右键：有标注时不清空（选区、标注都在）；没有标注时回到待选
  @Test func rightClickKeepsAnnotations() {
    let h = Harness()
    h.makeSelection()
    h.view.tool = .rectangle
    h.drag(CGPoint(x: 350, y: 250), CGPoint(x: 450, y: 350))
    #expect(h.view.annotations.count == 1)
    h.rightClick(CGPoint(x: 500, y: 350))
    #expect(h.view.annotations.count == 1)
    #expect(h.view.selection == Self.initial)
    #expect(h.view.isAdjusting)
    let empty = Harness()
    empty.makeSelection()
    empty.rightClick(CGPoint(x: 500, y: 350))
    #expect(empty.view.selection == nil)
    #expect(!empty.view.isAdjusting)
  }

  // 就地翻译的译文只属于翻的那个选区（2026-11-06 用户：翻完再框别处，上次的译文还留在「屏幕」上）：翻完冻结帧换成贴了
  // 译文的那张；选区一动（方向键挪一下）就换回原图。再框一块也一样（右键回到待选）
  @Test func translationStaysWithItsSelection() async throws {
    let h = Harness()
    let original = h.view.image
    let context = try #require(
      CGContext(
        data: nil, width: 40, height: 30, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    context.setFillColor(CGColor(red: 1, green: 0, blue: 0, alpha: 1))
    context.fill(CGRect(x: 0, y: 0, width: 40, height: 30))
    let patch = try #require(context.makeImage())
    h.view.translateHandler = { _, _ in .init(image: patch) }
    h.makeSelection()
    try #require(h.toolbar).onClick(.output(.translate))
    for _ in 0..<500 where h.view.image === original {
      try await Task.sleep(for: .milliseconds(10))
    }
    #expect(h.view.image !== original)
    h.arrow(kVK_RightArrow)
    #expect(h.view.image === original)

    // 再翻一次、然后右键回到待选：也换回原图
    try #require(h.toolbar).onClick(.output(.translate))
    for _ in 0..<500 where h.view.image === original {
      try await Task.sleep(for: .milliseconds(10))
    }
    #expect(h.view.image !== original)
    h.rightClick(CGPoint(x: 1000, y: 700))
    #expect(h.view.selection == nil)
    #expect(h.view.image === original)
  }

  // 边翻边贴（2026-12-30）：半截图先贴上、不出卡片；整个没翻成换回原文；停掉的那一次晚到的半截不贴；打码的地方交给识字
  @Test func translationShowsAsItArrives() async throws {
    let h = Harness()
    let original = h.view.image
    let context = try #require(
      CGContext(
        data: nil, width: 40, height: 30, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    context.setFillColor(CGColor(red: 1, green: 0, blue: 0, alpha: 1))
    context.fill(CGRect(x: 0, y: 0, width: 40, height: 30))
    let patch = try #require(context.makeImage())
    var shown: [Bool] = []
    var covered: [CGRect] = []
    var show: ((CGImage) async -> Void)?
    var fails = true
    h.view.translateHandler = { shot, partial in
      covered = shot.covered
      show = partial
      await partial(patch)
      shown.append(h.view.image !== original && h.card == nil && h.view.translating)
      return fails ? .init(message: "翻译失败") : .init(image: patch, failed: 2, translation: "译文")
    }
    func translate() async throws {
      let before = shown.count
      try #require(h.toolbar).onClick(.output(.translate))
      for _ in 0..<500 where shown.count == before || h.view.translating {
        try await Task.sleep(for: .milliseconds(10))
      }
    }
    h.makeSelection()
    h.view.annotations = [
      Annotation(shape: .mosaic(CGRect(x: 350, y: 250, width: 50, height: 20))),
      Annotation(shape: .rectangle(CGRect(x: 500, y: 300, width: 50, height: 50))),
    ]
    try await translate()
    #expect(shown == [true])
    #expect(h.view.image === original)
    #expect(h.view.untranslated == nil)
    let scale = CGFloat(original.width) / h.view.bounds.width
    #expect(
      covered == [CGRect(x: 50 * scale, y: 50 * scale, width: 50 * scale, height: 20 * scale)])
    fails = false
    try await translate()
    let translated = h.view.image
    #expect(translated !== original)
    #expect(h.card != nil)
    // 已经有译文时再翻：不先换成半截的
    h.view.translateHandler = { _, partial in
      await partial(patch)
      shown.append(h.view.image === translated)
      return .init(message: "翻译失败")
    }
    try await translate()
    #expect(shown == [true, true, true])
    #expect(h.view.image === translated)
    h.arrow(kVK_RightArrow)
    #expect(h.view.image === original)
    await show?(patch)
    #expect(h.view.image === original)
    #expect(SelectionView.translatedHints(leftovers: 1, failed: 2, drewAny: true).count == 2)
  }

  // 点翻好的一段（2026-12-30）：卡片换成这一段的原文和译文；又点它、Esc 回到平常的卡片；关了卡片还能点；
  // 按住拖照旧是挪选区；选了工具时归工具
  @Test func clickingASegmentShowsItsSource() async throws {
    let h = Harness()
    let scale = CGFloat(h.view.image.width) / h.view.bounds.width
    h.view.translateHandler = { _, _ in
      .init(
        leftovers: [.init(source: "长句子", translation: "A long one")],
        translation: "First\n\nA long one",
        blocks: [
          .init(
            area: CGRect(x: 20 * scale, y: 20 * scale, width: 100 * scale, height: 20 * scale),
            source: "第一段", translation: "First"),
          .init(
            area: CGRect(x: 20 * scale, y: 60 * scale, width: 100 * scale, height: 20 * scale),
            source: "长句子", translation: "A long one"),
        ], service: "DeepL")
    }
    h.makeSelection()
    try #require(h.toolbar).onClick(.output(.translate))
    for _ in 0..<500 where h.card == nil { try await Task.sleep(for: .milliseconds(10)) }
    let first = CGPoint(x: Self.initial.minX + 60, y: Self.initial.minY + 30)
    h.click(first)
    #expect(h.view.shownBlock == 0)
    #expect(h.card?.leftovers == [.init(source: "第一段", translation: "First")])
    #expect(h.card?.translation == "First")
    #expect(h.view.blockOutline.path != nil)
    #expect(h.view.selection == Self.initial)
    h.click(first)
    #expect(h.view.shownBlock == nil)
    #expect(h.view.blockOutline.path == nil)
    #expect(h.card?.translation == "First\n\nA long one")
    h.click(first)
    h.key(kVK_Escape, "\u{1b}")
    #expect(h.view.shownBlock == nil)
    #expect(h.card?.leftovers == [.init(source: "长句子", translation: "A long one")])
    // 段外面点一下什么都不变；关了卡片还能点开
    h.click(CGPoint(x: Self.initial.maxX - 30, y: Self.initial.maxY - 30))
    #expect(h.view.shownBlock == nil)
    h.card?.onClose()
    #expect(h.card == nil)
    h.click(first)
    #expect(h.card?.translation == "First")
    h.view.tool = .rectangle
    h.click(CGPoint(x: first.x, y: first.y + 40))
    #expect(h.view.shownBlock == 0)
    h.view.tool = nil
    h.drag(first, CGPoint(x: first.x + 30, y: first.y))
    #expect(h.view.selection == Self.initial.offsetBy(dx: 30, dy: 0))
    #expect(h.card == nil && h.view.shownBlock == nil)
    #expect(h.view.block(at: first) == nil)
    h.view.reset()
  }

  // 翻过的选区动了，停下自动重翻（2026-12-30）；换语言、换服务不重认字；没翻过的、另框一个新的不翻
  @Test func retranslatesOnceTheSelectionRests() async throws {
    let h = Harness()
    var shots: [ScreenshotOverlay.Shot] = []
    let read = ScreenshotOverlay.Recognized(segments: [], source: "原文")
    h.view.translateHandler = { shot, _ in
      shots.append(shot)
      return .init(
        leftovers: [.init(source: "原文", translation: "Text")], translation: "Text",
        recognized: shot.recognized ?? read)
    }
    func wait(for count: Int) async throws {
      for _ in 0..<300 where shots.count < count || h.view.translating {
        try await Task.sleep(for: .milliseconds(10))
      }
      #expect(shots.count == count)
    }
    h.session.translateTarget = nil
    h.session.translateServices = {
      [.init(id: "a", kind: .zhipu, name: "A"), .init(id: "b", kind: .deepl, name: "B")]
    }
    h.makeSelection()
    h.arrow(kVK_RightArrow)
    #expect(h.view.retranslation == nil)
    try #require(h.toolbar).onClick(.output(.translate))
    try await wait(for: 1)
    #expect(shots[0].looksUp && shots[0].recognized == nil)
    // 连着动两下只翻一次，按新的选区重认
    h.arrow(kVK_RightArrow)
    h.arrow(kVK_RightArrow)
    #expect(h.view.retranslation != nil)
    try await wait(for: 2)
    #expect(!shots[1].looksUp && shots[1].recognized == nil)
    #expect(h.card != nil)
    // 卡片上换语言、换服务：马上翻，字用上一次认出来的
    h.card?.onOptions(try #require(h.card))
    h.pick("译成：自动…")
    h.pick("日语")
    try await wait(for: 3)
    #expect(shots[2].target == .ja && shots[2].recognized?.source == "原文")
    try #require(h.toolbar).onClick(.translateMenu)
    h.pick("服务：按设置里的顺序…")
    h.pick("B")
    try await wait(for: 4)
    #expect(h.styles.string(forKey: Prefs.translateOverlayService) == "b")
    // 另框一个新的：不自动翻
    h.drag(CGPoint(x: 100, y: 550), CGPoint(x: 250, y: 650))
    #expect(h.view.selection == CGRect(x: 100, y: 550, width: 150, height: 100))
    #expect(h.view.retranslation == nil)
    #expect(shots.count == 4)
  }

  // 翻到一半盖上打码：停掉这次、撤下半截，按新盖的重来；一键打码还在识字时不翻、等它落下；切到录屏就都停了
  @Test func translationFollowsTheCovers() async throws {
    let h = Harness()
    let original = h.view.image
    var shots: [ScreenshotOverlay.Shot] = []
    var stalls = true
    h.view.translateHandler = { shot, partial in
      shots.append(shot)
      await partial(shot.image)
      while stalls, !Task.isCancelled { try? await Task.sleep(for: .milliseconds(10)) }
      return .init(
        image: shot.image, translation: "Text",
        blocks: [.init(area: CGRect(x: 0, y: 0, width: 50, height: 50), source: "一", translation: "A")])
    }
    func wait(for count: Int) async throws {
      for _ in 0..<300 where shots.count < count || h.view.translating != stalls {
        try await Task.sleep(for: .milliseconds(10))
      }
      #expect(shots.count == count)
    }
    h.makeSelection()
    try #require(h.toolbar).onClick(.output(.translate))
    try await wait(for: 1)
    for _ in 0..<100 where h.view.image === original { try await Task.sleep(for: .milliseconds(10)) }
    #expect(h.view.image !== original)
    let selection = try #require(h.view.selection)
    let cover = CGRect(x: selection.minX + 10, y: selection.minY + 10, width: 40, height: 20)
    // 不盖住字的标注不打断
    h.view.commit([Annotation(shape: .rectangle(cover))])
    #expect(h.view.translating && h.view.retranslation == nil)
    h.view.commit([Annotation(shape: .mosaic(cover))])
    #expect(!h.view.translating && h.view.image === original && h.view.untranslated == nil)
    stalls = false
    try await wait(for: 2)
    #expect(shots[0].covered.isEmpty && shots[1].covered.count == 1)
    #expect(h.view.translation?.blocks.count == 1)
    // 不透明的矩形算盖住，「更多样式」里调成半透明的不算
    var plate = Annotation.Style(option: 2)
    #expect(Annotation(shape: .rectangle(cover), style: plate).cover == cover)
    plate.opacity = 0.5
    #expect(Annotation(shape: .rectangle(cover), style: plate).cover == nil)
    // 段数变少以后，旧的下标不越界
    h.view.showBlock(3)
    #expect(h.view.shownBlock == nil)

    h.view.redacting = true
    h.view.translateInPlace()
    try await Task.sleep(for: .milliseconds(600))
    #expect(shots.count == 2 && h.view.retranslation != nil)
    h.view.redacting = false
    try await wait(for: 3)

    h.view.commit([])
    h.view.switchToRecording()
    #expect(h.view.image === original && h.view.translation == nil && h.view.retranslation == nil)
    h.view.translateInPlace()
    #expect(!h.view.translating && shots.count == 3)
  }

  @Test func languageMenuListsCommonOnes() {
    #expect(
      SelectionView.languages(current: .th, preferred: (.zhHans, .en))
        == [.zhHans, .en, .ja, .ko, .fr, .de, .es, .ru, .th])
    #expect(SelectionView.languages(current: nil, preferred: (.it, .ja)).prefix(2) == [.it, .ja])
  }

  // 还没翻完就动了选区（第七轮体检 E6）：停掉这次——原来翻的时候新选区不翻、旧的结果回来选区对不上又被扔掉；
  // 停了马上能翻新的选区
  @Test func movingSelectionStopsTranslation() async throws {
    let h = Harness()
    var calls = 0
    var cancelled = false
    h.view.translateHandler = { _, _ in
      calls += 1
      guard calls == 1 else { return .init(message: "第二次") }
      try? await Task.sleep(for: .seconds(30))
      cancelled = Task.isCancelled
      return .init(message: "第一次")
    }
    h.makeSelection()
    try #require(h.toolbar).onClick(.output(.translate))
    #expect(h.view.translating)
    h.arrow(kVK_RightArrow)
    #expect(!h.view.translating)
    for _ in 0..<500 where !cancelled {
      try await Task.sleep(for: .milliseconds(10))
    }
    #expect(cancelled)
    try #require(h.toolbar).onClick(.output(.translate))
    for _ in 0..<500 where calls < 2 {
      try await Task.sleep(for: .milliseconds(10))
    }
    #expect(calls == 2)
  }

  // ⌥S 翻着的时候选区外误拖了一下、太小又退回原来的选区（E6 评审）：接着翻这个选区，不就此停下
  @Test func tinyDragBackToTranslatingSelectionResumes() async throws {
    let session = SelectionSession(mode: .capture)
    session.autoTranslates = true
    let h = Harness(session: session)
    var calls = 0
    h.view.translateHandler = { _, _ in
      calls += 1
      guard calls == 1 else { return .init(message: "第二次") }
      try? await Task.sleep(for: .seconds(30))
      return .init(message: "第一次")
    }
    h.makeSelection()
    #expect(h.view.translating)
    let translating = h.view.selection
    h.drag(CGPoint(x: 400, y: 540), CGPoint(x: 400, y: 600))
    #expect(h.view.selection == translating)
    #expect(h.view.translating)
    for _ in 0..<500 where calls < 2 {
      try await Task.sleep(for: .milliseconds(10))
    }
    #expect(calls == 2)
  }

  // 到字号下限也放不下的段（2026-11-08 拍板 B1–B4）：图不换，选区外出译文卡片（工具栏在下面就挂上面）；
  // 卡片里的字拿着焦点时按的键交还给遮罩；Esc 先收卡片、截图页还在；选区一动卡片也收
  @Test func leftoversGoToTheCard() async throws {
    let h = Harness()
    let original = h.view.image
    let leftover = ScreenshotOverlay.Leftover(source: "识别元素", translation: "Recognize elements")
    h.view.translateHandler = { _, _ in .init(leftovers: [leftover]) }
    h.makeSelection()
    try #require(h.toolbar).onClick(.output(.translate))
    for _ in 0..<500 where h.card == nil { try await Task.sleep(for: .milliseconds(10)) }
    let card = try #require(h.card)
    #expect(h.view.image === original)
    #expect(card.leftovers == [leftover])
    #expect(card.frame.minY >= Self.initial.maxY)
    #expect(abs(card.frame.minX - Self.initial.minX) < 1)
    // 焦点在卡片的字上时按 Esc：交还给遮罩，收卡片，焦点回到遮罩；截图页还在
    func texts(in view: NSView) -> [NSTextView] {
      view.subviews.flatMap { ($0 as? NSTextView).map { [$0] } ?? texts(in: $0) }
    }
    let text = try #require(texts(in: card).first)
    #expect(text.string == "Recognize elements")
    h.window.makeFirstResponder(text)
    let escape = try #require(
      NSEvent.keyEvent(
        with: .keyDown, location: .zero, modifierFlags: [], timestamp: 0,
        windowNumber: h.window.windowNumber, context: nil, characters: "\u{1b}",
        charactersIgnoringModifiers: "\u{1b}", isARepeat: false, keyCode: UInt16(kVK_Escape)))
    // 方向键（带不带 ⌘ ⇧）在字里挪选中范围：不挪选区、卡片还在
    func arrow(_ code: Int, _ scalar: Int, _ flags: NSEvent.ModifierFlags) throws -> NSEvent {
      let characters = String(Character(UnicodeScalar(UInt32(scalar))!))
      return try #require(
        NSEvent.keyEvent(
          with: .keyDown, location: .zero, modifierFlags: flags.union([.numericPad, .function]),
          timestamp: 0, windowNumber: h.window.windowNumber, context: nil,
          characters: characters, charactersIgnoringModifiers: characters, isARepeat: false,
          keyCode: UInt16(code)))
    }
    text.setSelectedRange(NSRange(location: 0, length: 3))
    text.keyDown(with: try arrow(kVK_RightArrow, NSRightArrowFunctionKey, .shift))
    #expect(
      !h.view.performKeyEquivalent(
        with: try arrow(kVK_RightArrow, NSRightArrowFunctionKey, .command)))
    #expect(h.card === card)
    #expect(h.view.selection == Self.initial)
    #expect(text.selectedRange().length == 4)
    // 卡片的空白处按下、松手：不重新框、卡片还在
    let blank = card.convert(CGPoint(x: 4, y: card.bounds.midY), to: h.view)
    let hit = try #require(h.view.hitTest(blank))
    #expect(hit !== h.view)
    hit.mouseDown(with: h.event(.leftMouseDown, blank))
    h.view.mouseUp(with: h.event(.leftMouseUp, blank))
    #expect(h.view.selection == Self.initial)
    #expect(h.card === card)
    h.window.makeFirstResponder(text)
    text.keyDown(with: escape)
    #expect(h.card == nil)
    #expect(h.window.firstResponder === h.view)
    #expect(h.view.selection == Self.initial)
    // 再翻一次，焦点在字上时点 ✕：卡片收起、焦点回到遮罩
    try #require(h.toolbar).onClick(.output(.translate))
    for _ in 0..<500 where h.card == nil { try await Task.sleep(for: .milliseconds(10)) }
    let again = try #require(h.card)
    let field = try #require(texts(in: again).first)
    h.window.makeFirstResponder(field)
    func buttons(in view: NSView) -> [NSButton] {
      view.subviews.flatMap { ($0 as? NSButton).map { [$0] } ?? buttons(in: $0) }
    }
    try #require(buttons(in: again).first { $0.accessibilityLabel() == "关闭" }).performClick(nil)
    #expect(h.card == nil)
    #expect(h.window.firstResponder === h.view)
    // 再翻一次，挪一下选区：卡片收起
    try #require(h.toolbar).onClick(.output(.translate))
    for _ in 0..<500 where h.card == nil { try await Task.sleep(for: .milliseconds(10)) }
    #expect(h.card != nil)
    h.arrow(kVK_RightArrow)
    #expect(h.card == nil)
  }

  // 全部排得下时翻完也挂一条窄栏（第二轮 E1）：「看原文」点一下图上换回原文、再点换回译文，不重新请求；
  // 看原文时挪选区 / 关掉窄栏都回到正常；重翻一律从原图截（不翻译文）；重翻失败时原来的卡片和图照旧；窄栏不拦 Esc
  @Test func barTogglesTheOriginal() async throws {
    let h = Harness()
    let original = h.view.image
    let context = try #require(
      CGContext(
        data: nil, width: 40, height: 30, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    context.setFillColor(CGColor(red: 1, green: 0, blue: 0, alpha: 1))
    context.fill(CGRect(x: 0, y: 0, width: 40, height: 30))
    let patch = try #require(context.makeImage())
    // 交给翻译的那块是不是红的（红 = 贴过译文的图；原图是蓝底）
    func isRed(_ image: CGImage) -> Bool {
      var pixel = [UInt8](repeating: 0, count: 4)
      let probe = CGContext(
        data: &pixel, width: 1, height: 1, bitsPerComponent: 8, bytesPerRow: 4,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)
      probe?.draw(image, in: CGRect(x: 0, y: 0, width: 1, height: 1))
      return pixel[0] > 200 && pixel[2] < 100
    }
    var inputs: [Bool] = []
    var failNext = false
    h.view.translateHandler = { shot, _ in
      inputs.append(isRed(shot.image))
      if failNext { return .init(message: "翻译失败") }
      return .init(image: patch, translation: "Translated text")
    }
    func buttons(in view: NSView) -> [NSButton] {
      view.subviews.flatMap { ($0 as? NSButton).map { [$0] } ?? buttons(in: $0) }
    }
    func translate() async throws {
      let before = inputs.count
      try #require(h.toolbar).onClick(.output(.translate))
      for _ in 0..<500 where inputs.count == before { try await Task.sleep(for: .milliseconds(10)) }
      // 结果回到主线程、合成贴回要几轮
      for _ in 0..<20 { try await Task.sleep(for: .milliseconds(10)) }
    }
    let canvas = try #require(h.view.annotationCanvas)
    h.makeSelection()
    try await translate()
    let card = try #require(h.card)
    #expect(card.leftovers.isEmpty)
    #expect(card.translation == "Translated text")
    let translated = h.view.image
    #expect(translated !== original)
    let toggle = try #require(buttons(in: card).first { $0.accessibilityLabel() == "看原文" })
    toggle.performClick(nil)
    #expect(h.view.image === original)
    #expect(canvas.image === h.view.image)
    #expect(toggle.accessibilityLabel() == "看译文")
    toggle.performClick(nil)
    #expect(h.view.image === translated)
    #expect(canvas.image === translated)
    #expect(inputs == [false])
    // 看着原文时挪选区：卡片收起、图是原图
    toggle.performClick(nil)
    h.arrow(kVK_RightArrow)
    #expect(h.card == nil)
    #expect(h.view.image === original)
    // 再翻、看原文、关掉窄栏：图换回译文
    try await translate()
    let again = try #require(h.card)
    let second = h.view.image
    try #require(buttons(in: again).first { $0.accessibilityLabel() == "看原文" }).performClick(nil)
    try #require(buttons(in: again).first { $0.accessibilityLabel() == "关闭" }).performClick(nil)
    #expect(h.card == nil)
    #expect(h.view.image === second)
    // 看着译文再翻同一个选区：交给翻译的是原图那块，不是译文
    try await translate()
    #expect(inputs == [false, false, false])
    let third = h.view.image
    let card3 = try #require(h.card)
    // 这次失败：原来的卡片和图照旧
    failNext = true
    try await translate()
    #expect(h.card === card3)
    #expect(h.view.image === third)
    // 窄栏不拦 Esc：直接退出截图
    let outcome = await h.outcome { h.key(kVK_Escape, "\u{1b}") }
    #expect(outcome == nil)
  }

  /// 译文卡片放哪（拍板 B3）：工具栏的另一侧；那一侧放不下挂到栏外面（让出样式托盘 6 + 34）；整屏放进选区左下角，
  /// 压到栏就挪到栏和托盘上面
  @Test func translationCardPlacement() {
    let bounds = CGRect(x: 0, y: 0, width: 1000, height: 800)
    let size = CGSize(width: 400, height: 80)
    let selection = CGRect(x: 300, y: 300, width: 400, height: 100)
    func place(_ selection: CGRect, _ toolbar: CGRect?) -> (CGPoint, PopView.Edge) {
      let result = SelectionView.cardPlacement(
        size: size, selection: selection, toolbar: toolbar, in: bounds)
      return (result.origin, result.edge)
    }
    let barBelow = CGRect(x: 300, y: 250, width: 400, height: 40)
    #expect(place(selection, barBelow) == (CGPoint(x: 300, y: 410), .bottom))
    let barAbove = CGRect(x: 300, y: 410, width: 400, height: 40)
    #expect(place(selection, barAbove) == (CGPoint(x: 300, y: 210), .top))
    // 选区贴着屏幕顶：上面放不下，挂到栏（和托盘）外面
    let top = CGRect(x: 300, y: 700, width: 400, height: 100)
    #expect(
      place(top, CGRect(x: 300, y: 650, width: 400, height: 40))
        == (CGPoint(x: 300, y: 650 - 40 - 6 - 80), .top))
    // 上面、栏外面都放不下：放进选区左下角；栏在选区下面时托盘在栏下面，左下角压不到它
    #expect(
      place(
        CGRect(x: 100, y: 60, width: 800, height: 650),
        CGRect(x: 100, y: 10, width: 400, height: 40)) == (CGPoint(x: 108, y: 68), .bottom))
    // 整屏：选区里左下角离边 8；栏在选区里靠下，压到了就挪到栏和托盘上面
    #expect(place(bounds, nil) == (CGPoint(x: 10, y: 10), .bottom))
    #expect(
      place(bounds, CGRect(x: 0, y: 10, width: 600, height: 40))
        == (CGPoint(x: 10, y: 50 + 40 + 6), .bottom))
    // 贴着屏幕右边的窄竖条：卡片比选区宽，夹回屏内（✕ 和拷贝在右上角，不能跑出屏幕）
    let narrow = SelectionView.cardPlacement(
      size: CGSize(width: 240, height: 80),
      selection: CGRect(x: 850, y: 5, width: 150, height: 790),
      toolbar: nil, in: bounds)
    #expect(narrow.origin == CGPoint(x: 750, y: 13))
  }

  // 工具栏按钮上右键改快捷键（2026-11-06）：右键钉图钮出「改「钉到屏幕」的快捷键…」，不回到待选；选了就等新的键，截图里重复的
  // 键不收、接着等、也不当成选工具；Esc 只取消改键、不退出截图，之后按键照常。收下那一步会写用户偏好，这里不测（存法归 ShotKeysTests）
  @Test func rightClickToolbarButtonOffersRebind() throws {
    let h = Harness()
    h.makeSelection()
    let toolbar = try #require(h.toolbar)
    let pin = try #require(toolbar.button(for: .output(.pin)))
    let center = pin.convert(CGPoint(x: pin.bounds.midX, y: pin.bounds.midY), to: nil)
    toolbar.rightMouseDown(with: h.event(.rightMouseDown, center))
    #expect(h.view.selection == Self.initial)
    let menu = try #require(h.menu)
    #expect(menu.accessibilityLabel() == "快捷键")
    func buttons(in view: NSView) -> [NSView] {
      view.subviews.flatMap { $0.accessibilityRole() == .button ? [$0] : buttons(in: $0) }
    }
    let change = try #require(buttons(in: menu).first)
    #expect(change.accessibilityPerformPress())
    #expect(h.view.announcement == "按下新的键给「钉到屏幕」")
    h.key(kVK_ANSI_1, "1")
    #expect(h.view.announcement == "和截图里的「矩形」重复")
    #expect(h.view.tool == nil)
    h.key(kVK_Escape, "\u{1b}")
    #expect(h.view.isAdjusting)
    h.key(kVK_ANSI_1, "1")
    #expect(h.view.tool == .rectangle)
    // 翻译、取消这类没有快捷键的钮右键照旧交给遮罩（回到待选）
    let cancel = try #require(toolbar.button(for: .cancel))
    let away = cancel.convert(CGPoint(x: cancel.bounds.midX, y: cancel.bounds.midY), to: nil)
    toolbar.rightMouseDown(with: h.event(.rightMouseDown, away))
    #expect(h.menu?.accessibilityLabel() != "快捷键")
  }

  // Esc 依次：HUD 菜单 → 尺寸输入（放弃输入的数）→ 选中的标注 → 工具 → 取消截图（画过标注时这一下要按两次，E8）
  @Test func escapeOrder() async throws {
    let h = Harness()
    h.makeSelection()
    h.view.tool = .rectangle
    h.drag(CGPoint(x: 350, y: 250), CGPoint(x: 450, y: 350))
    let annotation = try #require(h.view.annotations.first)
    h.view.selectedAnnotation = annotation.id
    h.clickSize(nil)
    #expect(h.menu != nil)
    h.key(kVK_Escape, "\u{1b}")
    #expect(h.menu == nil)
    #expect(h.view.selectedAnnotation == annotation.id)
    h.clickSize(.width)
    let editor = try #require(h.fieldEditor)
    editor.selectAll(nil)
    editor.insertText("999", replacementRange: NSRange(location: NSNotFound, length: 0))
    editor.doCommand(by: #selector(NSResponder.cancelOperation(_:)))
    #expect(h.sizeField?.isEditing == false)
    #expect(h.window.firstResponder === h.view)
    #expect(h.view.selection == Self.initial)
    #expect(h.view.selectedAnnotation == annotation.id)
    h.key(kVK_Escape, "\u{1b}")
    #expect(h.view.selectedAnnotation == nil)
    #expect(h.view.tool == .rectangle)
    h.key(kVK_Escape, "\u{1b}")
    #expect(h.view.tool == nil)
    #expect(h.view.annotations.count == 1)
    // 第五轮体检 E8：画过标注，最后这一下先上膛（顶上提示 + 播报），约 2 秒内再按才放弃
    let armed = await h.outcome { h.key(kVK_Escape, "\u{1b}") }
    guard case .color("没交回结果")? = armed else {
      Issue.record("第一下 Esc 就退出了")
      return
    }
    #expect(h.view.announcement == "再按一次放弃这些标注" && h.view.hintShowing)
    #expect(h.view.annotations.count == 1)
    let outcome = await h.outcome { h.key(kVK_Escape, "\u{1b}") }
    #expect(outcome == nil)
  }

  // E8 评审 12：上膛记在几块屏共用的会话上——在一块屏上按了第一下，到另一块屏再按一下就放弃（不是三下）
  @Test func discardArmIsSharedAcrossScreens() async {
    let (left, right) = Harness.screens()
    left.makeSelection()
    left.view.tool = .rectangle
    left.drag(CGPoint(x: 350, y: 250), CGPoint(x: 450, y: 350))
    left.view.selectedAnnotation = nil
    left.view.tool = nil
    let armed = await left.outcome { left.key(kVK_Escape, "\u{1b}") }
    guard case .color("没交回结果")? = armed else {
      Issue.record("第一下 Esc 就退出了")
      return
    }
    #expect(await right.outcome { right.key(kVK_Escape, "\u{1b}") } == nil)
  }

  // E8：工具栏 ✕ 同 Esc——画过标注时第一下只上膛，再点才放弃；没画标注时一下就退出
  @Test func cancelButtonArmsWithAnnotations() async throws {
    let h = Harness()
    h.makeSelection()
    let cancel = try #require(h.toolbar?.button(for: .cancel))
    h.view.tool = .rectangle
    h.drag(CGPoint(x: 350, y: 250), CGPoint(x: 450, y: 350))
    let armed = await h.outcome { cancel.performClick(nil) }
    guard case .color("没交回结果")? = armed else {
      Issue.record("第一下 ✕ 就退出了")
      return
    }
    #expect(h.view.announcement == "再按一次放弃这些标注")
    #expect(await h.outcome { cancel.performClick(nil) } == nil)

    let clean = Harness()
    clean.makeSelection()
    let close = try #require(clean.toolbar?.button(for: .cancel))
    #expect(await clean.outcome { close.performClick(nil) } == nil)
  }

  // 顶部提示排成几行（第五轮体检 U3）：一段不拆开，超了在段与段之间折行（一段本身就超的自己占一行），行数定了再排匀
  @Test func hintRowsWrapBetweenParts() {
    #expect(SelectionView.hintRows([100, 100, 100], separator: 20, limit: 400) == [3])
    #expect(SelectionView.hintRows([100, 100, 100], separator: 20, limit: 300) == [2, 1])
    #expect(SelectionView.hintRows([100, 100, 100], separator: 20, limit: 219) == [1, 1, 1])
    #expect(SelectionView.hintRows([500, 50, 50], separator: 20, limit: 300) == [1, 2])
    #expect(SelectionView.hintRows([], separator: 20, limit: 300) == [])
    // 行数定了再排匀：不剩一段孤零零挂在第二行
    #expect(SelectionView.hintRows([80, 80, 80, 80, 80, 60], separator: 10, limit: 470) == [3, 3])
    // 宽度上限：所在屏的可见宽度（程序坞在侧边时更窄）减两边各 32，不窄于 240
    #expect(SelectionView.hintWidthLimit(screen: 1512, visible: nil) == 1448)
    #expect(SelectionView.hintWidthLimit(screen: 1512, visible: 1430) == 1366)
    #expect(SelectionView.hintWidthLimit(screen: 200, visible: nil) == 240)
    // 窄屏上提示条不超出屏幕（折成两行以上），各段一个字都不少
    let h = Harness(findsElements: true, size: CGSize(width: 480, height: 600))
    h.move(CGPoint(x: 320, y: 300))
    let hint = h.view.hintLayout
    #expect(hint.frame.minX >= 32 && hint.frame.maxX <= 480 - 32)
    #expect(hint.text.contains("\n") && hint.text.hasSuffix("Esc 取消"))
    #expect(hint.text.replacingOccurrences(of: "\n", with: " · ").contains("双击直接拷贝 · Esc 取消"))
    // 宽屏上照旧一行
    let wide = Harness(findsElements: true)
    wide.move(CGPoint(x: 320, y: 300))
    #expect(!wide.view.hintLayout.text.contains("\n"))
  }

  // 设置 › 截图「框选时显示操作提示」（2026-11-17 拍板 A1）：关掉只关开场那条，被挡下时临时说的一句照出
  @Test func hintSwitchOnlyHidesTheOpeningHint() throws {
    #expect(Harness().view.hintShowing)
    let h = Harness(showsHint: false)
    h.move(CGPoint(x: 300, y: 300))
    #expect(!h.view.hintShowing)
    h.drag(CGPoint(x: 300, y: 200), CGPoint(x: 700, y: 240))  // 40 点高：太矮，长截图不开始
    #expect(!h.view.hintShowing)
    h.key(kVK_ANSI_S, "s")
    #expect(h.view.hintShowing)
    #expect(h.view.announcement == "选区太矮，拉高一点再长截图")
  }

  // 设置 › 截图「框选时的放大镜」（拍板 B1–B3）：色值卡和格子分开；不显示色值时 C 不取色、不结束截图；
  // 不显示放大镜时按住 ⌘ 的十字准线照样有；吸管取色时放大镜和色值照常出来，取完回到设置的样子
  @Test func loupeSettingSplitsMagnifierAndColor() async throws {
    let full = Harness()
    full.move(CGPoint(x: 300, y: 300))
    #expect(full.view.magnifierHeight > SelectionView.loupeSide)
    let copied = await full.outcome { full.key(kVK_ANSI_C, "c") }
    guard case .color(let hex)? = copied, hex.hasPrefix("#") else {
      Issue.record("放大镜和色值时 C 要拷色值：\(String(describing: copied))")
      return
    }

    let loupe = Harness(loupe: .loupe)
    loupe.move(CGPoint(x: 300, y: 300))
    #expect(loupe.view.showsMagnifier && loupe.view.magnifierHeight == SelectionView.loupeSide)
    let ignored = await loupe.outcome { loupe.key(kVK_ANSI_C, "c") }
    guard case .color("没交回结果")? = ignored else {
      Issue.record("不显示色值时 C 不该结束截图：\(String(describing: ignored))")
      return
    }

    let off = Harness(loupe: .off)
    off.move(CGPoint(x: 300, y: 300))
    #expect(!off.view.showsMagnifier && !off.view.showsCrosshair)
    off.modifiers(.command)
    #expect(off.view.showsCrosshair)
    off.modifiers([])
    let none = await off.outcome { off.key(kVK_ANSI_C, "c") }
    guard case .color("没交回结果")? = none else {
      Issue.record("不显示放大镜时 C 不该结束截图：\(String(describing: none))")
      return
    }

    for h in [loupe, off] {
      h.makeSelection()
      h.view.tool = .rectangle
      let styleBar = try #require(h.styleBar)
      styleBar.onEyedropper()
      h.move(CGPoint(x: 500, y: 450))
      #expect(h.view.showsMagnifier && h.view.magnifierHeight > SelectionView.loupeSide)
      h.click(CGPoint(x: 500, y: 450))
      #expect(h.view.style.custom != nil)
      #expect(h.view.magnifierHeight == SelectionView.loupeSide)
    }
  }

  // 截图里按 R 切到录屏（评审）：吸管不取了、放大镜不再挂着截图的色值卡
  @Test func switchingToRecordDropsColorCard() throws {
    let h = Harness()
    h.makeSelection()
    h.view.tool = .rectangle
    try #require(h.styleBar).onEyedropper()
    h.move(CGPoint(x: 500, y: 450))
    #expect(h.view.magnifierHeight > SelectionView.loupeSide)
    h.key(kVK_ANSI_R, "r")
    #expect(h.recordBar != nil)
    #expect(h.view.magnifierHeight == SelectionView.loupeSide && !h.view.showsMagnifier)
  }

  // 第五轮体检 N1：单击选中整扇窗口、开着「窗口截图带阴影」时出图带上窗口号（WindowShot 换成单独截的那张）；
  // 选区动过、设置关着、识字、单击的是窗口里的元素 / 没有窗口号的（菜单栏那条）都不带
  @Test func clickedWindowGoesToWindowShot() async throws {
    let frame = CGRect(x: 200, y: 150, width: 500, height: 400)
    let h = Harness(
      windows: [frame, CGRect(x: 0, y: 770, width: 1200, height: 30)], windowIDs: [42, nil])
    h.styles.set(true, forKey: Prefs.screenshotWindowShadow)
    h.click(CGPoint(x: 400, y: 300))
    #expect(h.view.selection == frame)
    func shot(_ action: RegionSelector.Action) async -> Bool? {
      guard case .capture(let capture)? = await h.outcome(of: { h.view.output(action) }) else {
        return nil
      }
      return capture.window != nil
    }
    #expect(await shot(.copy) == true)
    #expect(await shot(.pin) == true)
    #expect(await shot(.recognize) == false)
    h.styles.set(false, forKey: Prefs.screenshotWindowShadow)
    #expect(await shot(.copy) == false)
    h.styles.set(true, forKey: Prefs.screenshotWindowShadow)
    // 方向键挪了一点：选区和单击时的窗口对不上了，照旧按矩形裁
    h.arrow(kVK_RightArrow)
    #expect(h.view.selection != frame)
    #expect(await shot(.copy) == false)
    // 菜单栏那一条没有窗口号
    let bar = Harness(
      windows: [CGRect(x: 0, y: 770, width: 1200, height: 30)], windowIDs: [nil])
    bar.styles.set(true, forKey: Prefs.screenshotWindowShadow)
    bar.click(CGPoint(x: 600, y: 785))
    #expect(bar.view.clickedWindow == nil)
  }

  // 2026-12-30：按住 ⌘ 点几扇窗口、松开一起截：点一下选上、再点去掉；松开合成一块选区，出图带着这几扇（从后到前）。
  // 只剩一扇同平常单击；合好后动过选区就按矩形；点在桌面上不当成截整屏；⌥S 不给选
  @Test func commandClickPicksSeveralWindows() async throws {
    let front = CGRect(x: 200, y: 150, width: 300, height: 200)
    let back = CGRect(x: 700, y: 400, width: 300, height: 200)
    let h = Harness(windows: [front, back], windowIDs: [42, 43])
    func release() {
      h.view.flagsChanged(
        with: NSEvent.keyEvent(
          with: .flagsChanged, location: .zero, modifierFlags: [], timestamp: 0,
          windowNumber: h.window.windowNumber, context: nil, characters: "",
          charactersIgnoringModifiers: "", isARepeat: false, keyCode: 55)!)
    }
    func click(_ x: CGFloat, _ y: CGFloat) {
      let point = CGPoint(x: x, y: y)
      h.down(point, flags: .command)
      h.release(point, flags: .command)
    }
    click(300, 200)
    #expect(h.view.windowGroup == [0] && h.view.selection == nil)
    click(800, 500)
    click(600, 700)  // 桌面
    #expect(h.view.windowGroup == [0, 1] && h.view.selection == nil)
    release()
    #expect(h.view.selection == CGRect(x: 200, y: 150, width: 800, height: 450))
    #expect(h.view.shownGroup == [0, 1] && h.view.windowGroup.isEmpty)
    guard case .capture(let capture)? = await h.outcome(of: { h.view.output(.copy) }) else {
      Issue.record("没出图")
      return
    }
    let parts = try #require(capture.window?.group)
    #expect(parts.map(\.frame.origin) == [CGPoint(x: 500, y: 250), .zero])
    h.arrow(kVK_RightArrow)
    #expect(h.view.shownGroup == nil)

    let one = Harness(windows: [front, back], windowIDs: [42, 43])
    for x in [300.0, 800, 800] {
      let point = CGPoint(x: x, y: x == 300 ? 200 : 500)
      one.down(point, flags: .command)
      one.release(point, flags: .command)
    }
    #expect(one.view.windowGroup == [0])
    one.view.finishGroup()
    #expect(one.view.selection == front && one.view.clickedWindow?.id == 42)
    #expect(one.view.shownGroup == nil)
  }

  // 2026-11-20 用户：悬停时是圆角、单击选中后变直角。框的形状就是出图的形状：开着「窗口截图带阴影」时整扇窗口悬停和
  // 选中都按量出来的圆角（先按默认的画，量完换上），挪过一点就按「截图圆角」（这里是 0，直角）；没有窗口号的（菜单栏那条）、
  // 关着开关时同样按它，录屏一律直角
  @Test func windowFrameFollowsOutputShape() async throws {
    let frame = CGRect(x: 200, y: 150, width: 500, height: 400)
    let bar = CGRect(x: 0, y: 770, width: 1200, height: 30)
    let h = Harness(windows: [frame, bar], windowIDs: [42, nil])
    h.session.measureRadius = { _ in 12 }
    h.styles.set(true, forKey: Prefs.screenshotWindowShadow)
    #expect(h.view.cornerRadius(of: frame) == WindowShot.defaultRadius)
    for _ in 0..<20 where h.view.cornerRadius(of: frame) != 12 { await Task.yield() }
    #expect(h.view.cornerRadius(of: frame) == 12)
    #expect(h.view.cornerRadius(of: bar) == 0)
    // 悬停：洞和粉框都是圆角（窗口左上角那一点在洞外）
    let corner = CGPoint(x: frame.minX + 1, y: frame.maxY - 1)
    h.move(CGPoint(x: 400, y: 300))
    #expect(h.view.shade.path?.contains(corner, using: .evenOdd) == true)
    #expect(h.view.highlight.path?.contains(CGPoint(x: frame.minX + 2, y: frame.maxY - 2)) == false)
    // 单击选中：洞、边框还是那个圆角
    h.click(CGPoint(x: 400, y: 300))
    #expect(h.view.selection == frame)
    #expect(h.view.selectionRadius == 12)
    #expect(h.view.shade.path?.contains(corner, using: .evenOdd) == true)
    #expect(h.view.outline.path?.contains(CGPoint(x: frame.minX, y: frame.maxY)) == false)
    // 挪了一点：出图成了矩形裁切，框也成了直角
    h.arrow(kVK_RightArrow)
    #expect(h.view.selectionRadius == 0)
    let moved = try #require(h.view.selection)
    #expect(
      h.view.shade.path?.contains(CGPoint(x: moved.minX + 1, y: moved.maxY - 1), using: .evenOdd)
        == false)
    // 关着开关：悬停也是直角
    h.styles.set(false, forKey: Prefs.screenshotWindowShadow)
    #expect(h.view.cornerRadius(of: frame) == 0)
    // 录屏录的是矩形
    let record = Harness(mode: .record, windows: [frame], windowIDs: [42])
    record.styles.set(true, forKey: Prefs.screenshotWindowShadow)
    #expect(record.view.cornerRadius(of: frame) == 0)
  }

  // 设置 › 截图「截图圆角」（2026-11-20 用户：要圆角、图也要圆角、能调）：悬停菜单栏那条、拖出来的选区按它画，
  // 拷贝 / 钉图出去的图四角裁透明（历史的原图也是），识字不裁；单击的整扇窗口按窗口自己的，挪过就回到设置的；录屏直角
  @Test func cornerRadiusSettingRoundsFrameAndImage() async throws {
    let frame = CGRect(x: 200, y: 150, width: 500, height: 400)
    let bar = CGRect(x: 0, y: 770, width: 1200, height: 30)
    let h = Harness(windows: [frame, bar], windowIDs: [42, nil])
    h.session.measureRadius = { _ in 16 }
    h.styles.set(12.0, forKey: Prefs.screenshotCornerRadius)
    h.styles.set(true, forKey: Prefs.screenshotWindowShadow)
    #expect(h.view.cornerRadius(of: bar) == 12)
    h.drag(CGPoint(x: 100, y: 100), CGPoint(x: 400, y: 300))
    let drawn = try #require(h.view.selection)
    #expect(h.view.selectionRadius == 12)
    #expect(
      h.view.shade.path?.contains(CGPoint(x: drawn.minX + 1, y: drawn.maxY - 1), using: .evenOdd)
        == true)
    func image(_ action: RegionSelector.Action) async -> RegionSelector.Capture? {
      guard case .capture(let capture)? = await h.outcome(of: { h.view.output(action) }) else {
        return nil
      }
      return capture
    }
    let copied = try #require(await image(.copy))
    let pixels = copied.image
    #expect(WindowShotTests.pixel(pixels, 0, 0)[3] == 0)
    #expect(WindowShotTests.pixel(pixels, pixels.width - 1, pixels.height - 1)[3] == 0)
    #expect(WindowShotTests.pixel(pixels, pixels.width / 2, 0)[3] == 255)
    #expect(copied.original.map { WindowShotTests.pixel($0, 0, 0)[3] } == 0)
    let read = try #require(await image(.recognize))
    #expect(WindowShotTests.pixel(read.image, 0, 0)[3] == 255)
    // 0 = 直角，出图不裁
    h.styles.set(0.0, forKey: Prefs.screenshotCornerRadius)
    #expect(h.view.selectionRadius == 0)
    let square = try #require(await image(.copy))
    #expect(WindowShotTests.pixel(square.image, 0, 0)[3] == 255)
    // 单击整扇窗口：按窗口自己的圆角；方向键挪一点回到设置的
    h.styles.set(12.0, forKey: Prefs.screenshotCornerRadius)
    let w = Harness(windows: [frame], windowIDs: [42])
    w.session.measureRadius = { _ in 16 }
    w.styles.set(12.0, forKey: Prefs.screenshotCornerRadius)
    w.styles.set(true, forKey: Prefs.screenshotWindowShadow)
    _ = w.view.cornerRadius(of: frame)
    for _ in 0..<20 where w.view.cornerRadius(of: frame) != 16 { await Task.yield() }
    w.click(CGPoint(x: 400, y: 300))
    #expect(w.view.selectionRadius == 16)
    w.arrow(kVK_RightArrow)
    #expect(w.view.selectionRadius == 12)
    // 录屏录的是矩形
    let record = Harness(mode: .record, windows: [bar], windowIDs: [nil])
    record.styles.set(12.0, forKey: Prefs.screenshotCornerRadius)
    #expect(record.view.cornerRadius(of: bar) == 0)
  }

  // 截图翻译 / 识字：待选和框选时有放大镜、尺寸只读，⇧ 照样正方形，松手即确认（交回裁好的图）
  @Test func quickModeMagnifierAndReleaseConfirms() async throws {
    let h = Harness(mode: .quick)
    h.move(CGPoint(x: 300, y: 300))
    #expect(h.view.showsMagnifier)
    // 只有放大镜本身，没有色值那张信息卡（2026-10-26：这两种模式下色值是噪音，
    // 卡上的「C」也按不动）；截图那边照旧有，所以放大镜整块更高
    #expect(h.view.magnifierHeight == SelectionView.loupeSide)
    let shot = Harness()
    shot.move(CGPoint(x: 300, y: 300))
    #expect(shot.view.magnifierHeight > SelectionView.loupeSide)
    let outcome = await h.outcome {
      h.begin(CGPoint(x: 300, y: 200), to: CGPoint(x: 500, y: 260), flags: .shift)
      #expect(h.view.showsMagnifier)
      #expect(h.view.selection == CGRect(x: 300, y: 200, width: 200, height: 200))
      #expect(h.sizeField?.isHidden == false)
      #expect(h.sizeField?.isInteractive == false)
      h.release(CGPoint(x: 500, y: 260), flags: .shift)
    }
    guard case .capture(let capture)? = outcome else {
      Issue.record("松手没有交回截图：\(String(describing: outcome))")
      return
    }
    #expect(capture.image.width == 200)
    #expect(capture.image.height == 200)
    #expect(!h.view.isAdjusting)
  }

  // 锁着比例时 ⇧ 也按锁着的比例：框选不变正方形，拖角不按原选区的比例
  @Test func lockedRatioWinsOverShift() throws {
    let h = Harness()
    h.session.lockedRatio = 16.0 / 9
    h.drag(CGPoint(x: 100, y: 100), CGPoint(x: 420, y: 150), flags: .shift)
    #expect(h.view.selection == CGRect(x: 100, y: 100, width: 320, height: 180))
    let free = Harness()
    free.makeSelection()
    free.session.lockedRatio = 16.0 / 9
    free.drag(CGPoint(x: 700, y: 500), CGPoint(x: 800, y: 520), flags: .shift)
    let resized = try #require(free.view.selection)
    #expect(abs(resized.width / resized.height - 16.0 / 9) < 1e-6, "\(resized)")
  }

  // 正在输入、还没收下的文字也算标注：右键不清空，输入框还在
  @Test func rightClickKeepsTypedText() throws {
    let h = Harness()
    h.makeSelection()
    h.view.beginEditing(at: CGPoint(x: 400, y: 400))
    let field = try #require(h.fieldEditor)
    field.insertText("hi", replacementRange: NSRange(location: NSNotFound, length: 0))
    h.rightClick(CGPoint(x: 500, y: 350))
    #expect(h.view.selection == Self.initial)
    #expect(h.window.firstResponder === field)
  }

  // 很小的选区（菜单栏图标、程序坞图标）：尺寸胶囊放不进里面，挪到旁边，不盖角、边和中间（拖角改大小、拖中间平移照样行）
  @Test func sizeFieldStaysOffSmallSelection() throws {
    let icon = CGRect(x: 500, y: 770, width: 60, height: 24)
    let h = Harness()
    h.view.select(icon)
    let field = try #require(h.sizeField)
    #expect(!field.frame.intersects(icon.insetBy(dx: -8, dy: -8)), "\(field.frame)")
    #expect(field.isInteractive)
    h.drag(CGPoint(x: 560, y: 770), CGPoint(x: 600, y: 740))
    #expect(h.view.selection == CGRect(x: 500, y: 740, width: 100, height: 54))
    // 贴着屏幕底：工具栏翻到上方，左上角外面被栏占着
    let dock = Harness()
    dock.view.select(CGRect(x: 500, y: 5, width: 60, height: 60))
    dock.drag(CGPoint(x: 530, y: 40), CGPoint(x: 560, y: 60))
    #expect(dock.sizeField?.isEditing == false)
    #expect(dock.view.selection == CGRect(x: 530, y: 25, width: 60, height: 60))
  }

  // 贴着屏幕顶、上面放不下尺寸胶囊（2026-12-11 用户拍板「先下面再里面」）：一律贴着选区左边那条线——先去左下角外面
  // （2026-11-09 用户：外面放得下就别进选区挡字），下面被工具栏占着才进选区左上角，整屏同样进选区；不跳到选区右侧
  @Test func sizeFieldPrefersOutsideSelection() throws {
    let h = Harness()
    h.view.select(CGRect(x: 100, y: 690, width: 1000, height: 100))
    let field = try #require(h.sizeField)
    let toolbar = try #require(h.toolbar)
    #expect(field.frame.origin == CGPoint(x: 100, y: 682 - field.frame.height), "\(field.frame)")
    #expect(!field.frame.intersects(toolbar.frame), "\(toolbar.frame)")
    #expect(field.isInteractive)
    // 选区窄、工具栏把左下角占了：进选区左上角（离左边、上边各 8）
    let narrow = Harness()
    narrow.view.select(CGRect(x: 100, y: 690, width: 300, height: 100))
    let inside = try #require(narrow.sizeField)
    #expect(inside.frame.origin == CGPoint(x: 108, y: 782 - inside.frame.height), "\(inside.frame)")
    #expect(inside.isInteractive)
    let full = Harness()
    full.view.select(CGRect(x: 0, y: 0, width: 1200, height: 800))
    let whole = try #require(full.sizeField)
    #expect(whole.frame.origin == CGPoint(x: 8, y: 800 - 8 - whole.frame.height))
  }

  // 尺寸胶囊和工具栏一样拖得动（2026-12-11 用户「这些面板都和工具面板一样加个拖动」）：按住拖开 3 pt 才算拖，没拖开
  // 照样是点数字；夹在屏内 10、挪选区不跟着跳；重新选区域回到贴着选区
  @Test func sizeFieldDrags() throws {
    let h = Harness()
    let selection = CGRect(x: 300, y: 200, width: 400, height: 300)
    h.view.select(selection)
    let field = try #require(h.sizeField)
    let auto = field.frame.origin
    let start = CGPoint(x: field.frame.midX, y: field.frame.midY)
    h.drag(start, CGPoint(x: start.x + 100, y: start.y + 50))
    #expect(field.frame.origin == CGPoint(x: auto.x + 100, y: auto.y + 50))
    #expect(!field.isEditing)
    #expect(h.view.selection == selection)
    // 挪选区：胶囊留在拖到的地方
    h.drag(CGPoint(x: 400, y: 300), CGPoint(x: 420, y: 310))
    #expect(h.view.selection == selection.offsetBy(dx: 20, dy: 10))
    #expect(field.frame.origin == CGPoint(x: auto.x + 100, y: auto.y + 50))
    // 拖出屏幕：夹回屏内 10
    h.drag(CGPoint(x: field.frame.midX, y: field.frame.midY), CGPoint(x: -2000, y: -2000))
    #expect(field.frame.origin == CGPoint(x: 10, y: 10))
    // 只挪了 2 pt：算点，开始改宽
    let number = CGPoint(x: field.frame.minX + 12, y: field.frame.midY)
    h.drag(number, CGPoint(x: number.x + 2, y: number.y))
    #expect(field.isEditing)
    h.view.finishSizeEditing(commit: false)
    // 重新选区域：回到贴着选区
    h.view.select(selection)
    #expect(field.frame.origin == auto)
  }

  // 录制条同工具栏（共用拖到的位置）：按住没按钮的地方拖，双击回到贴着选区；按钮上不算空白
  @Test func recordBarDrags() async throws {
    let h = Harness(mode: .record)
    h.makeSelection()
    let bar = try #require(h.recordBar)
    let auto = bar.frame.origin
    let blank = CGPoint(x: bar.frame.minX + 2, y: bar.frame.midY)
    #expect(bar.isBlank(at: h.view.convert(blank, to: bar)))
    let start = try #require(bar.button(for: .start))
    #expect(!bar.isBlank(at: start.convert(CGPoint(x: 14, y: 14), to: bar)))
    try Self.forwardDrag(h, from: blank, by: CGVector(dx: -100, dy: 200))
    #expect(bar.frame.origin == CGPoint(x: auto.x - 100, y: auto.y + 200))
    #expect(h.view.selection == Self.initial)
    try Self.forwardDrag(h, from: CGPoint(x: bar.frame.minX + 2, y: bar.frame.midY), clicks: 2)
    #expect(bar.frame.origin == auto)
    // 没拖过就开录：不带录制条的位置，录制 HUD 照常摆
    let plain = await h.outcome { h.key(kVK_Return, "\r") }
    guard case .record(_, let none)? = plain else {
      Issue.record("↩ 没有交回录屏选区：\(String(describing: plain))")
      return
    }
    #expect(none == nil)
    // 拖过再开录：交出录制条的右下角（全局坐标），录制 HUD 接在那里
    let dragged = Harness(mode: .record)
    dragged.makeSelection()
    let moved = try #require(dragged.recordBar)
    try Self.forwardDrag(
      dragged, from: CGPoint(x: moved.frame.minX + 2, y: moved.frame.midY),
      by: CGVector(dx: -100, dy: 200))
    let started = await dragged.outcome { dragged.key(kVK_Return, "\r") }
    guard case .record(_, let corner)? = started else {
      Issue.record("↩ 没有交回录屏选区：\(String(describing: started))")
      return
    }
    let offset = dragged.window.frame.origin
    #expect(corner == CGPoint(x: moved.frame.maxX + offset.x, y: moved.frame.minY + offset.y))
  }

  // 译文卡片按住标题（只读标签）、边距拖开，选区不动、卡片不收；双击回到贴着选区
  @Test func translationCardDrags() throws {
    let h = Harness()
    h.makeSelection()
    h.view.showTranslationCard([], translation: "Translated text", toggles: true)
    let card = try #require(h.card)
    let auto = card.frame.origin
    try Self.forwardDrag(
      h, from: CGPoint(x: card.frame.minX + 16, y: card.frame.midY), by: CGVector(dx: 50, dy: -30))
    #expect(card.frame.origin == CGPoint(x: auto.x + 50, y: auto.y - 30))
    #expect(h.view.selection == Self.initial)
    #expect(h.card === card)
    try Self.forwardDrag(h, from: CGPoint(x: card.frame.minX + 2, y: card.frame.midY), clicks: 2)
    #expect(card.frame.origin == auto)
  }

  // 选区底边离屏幕底不到一个工具栏加托盘：工具栏不放下面（托盘会翻进选区、压住下边），下边照样拖得动
  @Test func styleTrayStaysOffSelectionEdges() throws {
    let selection = CGRect(x: 100, y: 70, width: 1000, height: 650)
    let h = Harness()
    h.view.select(selection)
    h.key(kVK_ANSI_1, "1")
    let tray = try #require(h.styleBar)
    #expect(tray.isShown)
    #expect(selection.insetBy(dx: 8, dy: 8).contains(tray.frame), "\(tray.frame)")
    h.drag(CGPoint(x: tray.frame.midX, y: 70), CGPoint(x: tray.frame.midX, y: 40))
    #expect(h.view.selection == CGRect(x: 100, y: 40, width: 1000, height: 680))
  }

  // 待选时单击桌面选中整屏，栏长在按下的地方：紧跟的第二下（双击）照样拷贝，不落到栏上
  @Test func idleDoubleClickCopiesThroughFreshToolbar() async throws {
    let h = Harness()
    let point = CGPoint(x: 600, y: 30)
    h.click(point)
    #expect(h.view.selection == CGRect(x: 0, y: 0, width: 1200, height: 800))
    #expect(try #require(h.toolbar).frame.contains(point))
    let outcome = await h.outcome { h.click(point, clicks: 2) }
    guard case .capture(let capture)? = outcome else {
      Issue.record("双击没有拷贝：\(String(describing: outcome))")
      return
    }
    #expect(capture.action == .copy)
  }

  // 触控板「轻点两下拖移」（对标排查 screenshot-A2）：每次拖按下时就是连击的第二下。待选时轻点先选中了整屏，第二下拖开是从
  // 那里重新框；有选区时是挪选区、拖边；没拖开（手抖不到 3 点）松手才算双击
  @Test func doubleTapDragMovesInsteadOfConfirming() async throws {
    let h = Harness()
    let start = CGPoint(x: 300, y: 200)
    func tapDrag(_ from: CGPoint, _ to: CGPoint) {
      h.click(from)
      h.down(from, clicks: 2)
      h.view.mouseDragged(with: h.event(.leftMouseDragged, to))
      h.release(to)
    }
    let outcome = await h.outcome {
      tapDrag(start, CGPoint(x: 700, y: 500))
      #expect(h.view.selection == Self.initial && h.view.isAdjusting)
      tapDrag(CGPoint(x: 500, y: 350), CGPoint(x: 550, y: 380))
      #expect(h.view.selection == Self.initial.offsetBy(dx: 50, dy: 30))
      tapDrag(CGPoint(x: 750, y: 530), CGPoint(x: 800, y: 600))  // 右上角
      #expect(h.view.selection == CGRect(x: 350, y: 230, width: 450, height: 370))
    }
    guard case .color("没交回结果")? = outcome else {
      Issue.record("拖着就出图了：\(String(describing: outcome))")
      return
    }
    // 工具栏的空白处同样：拖开是挪它
    let toolbar = try #require(h.toolbar)
    let origin = toolbar.frame.origin
    try Self.forwardDrag(
      h, from: try Self.gripCenter(h), by: CGVector(dx: 40, dy: -30), clicks: 2)
    #expect(h.view.toolbarOrigin == CGPoint(x: origin.x + 40, y: origin.y - 30))
    // 没拖开的照旧是双击：拷贝
    let copied = await h.outcome {
      h.click(CGPoint(x: 500, y: 350))
      h.down(CGPoint(x: 500, y: 350), clicks: 2)
      h.view.mouseDragged(with: h.event(.leftMouseDragged, CGPoint(x: 501, y: 351)))
      h.release(CGPoint(x: 501, y: 351))
    }
    guard case .capture(let capture)? = copied else {
      Issue.record("双击没有拷贝：\(String(describing: copied))")
      return
    }
    #expect(capture.action == .copy)
  }

  // 划词软件拖完就替用户发的 ⌘C（对标排查 screenshot-A1）：别的进程四分之一秒内的不理；真键盘（来源 0）只挡 0.15 秒；自己发的不算
  @Test func strayCopiesAreTheOnesRightAfterRelease() async {
    func stray(_ after: TimeInterval, _ source: pid_t) -> Bool {
      NSEvent.isStrayCopy(after: after, source: source, own: 7)
    }
    #expect(stray(0.104, 4242) && stray(0.24, 4242) && !stray(0.3, 4242))
    #expect(stray(0.1, 0) && !stray(0.2, 0))
    #expect(!stray(0.05, 7) && !stray(-1, 4242))
    // 普通的 ⌘C 照旧拷贝（合成事件的时刻是 0，离松手是负的）
    let h = Harness()
    h.makeSelection()
    let outcome = await h.outcome { h.keyEquivalent(kVK_ANSI_C, "c", flags: .command) }
    guard case .capture(let capture)? = outcome else {
      Issue.record("⌘C 没有拷贝：\(String(describing: outcome))")
      return
    }
    #expect(capture.action == .copy)
  }

  // 输入文字时 ⌘Z / ⇧⌘Z 撤的是框里打的字（第三轮体检：原来发 undo: / redo: 动作，窗口接走、字不变），
  // 输入框还开着、之前画的标注不动
  @Test func typingUndoStaysInTheField() throws {
    let h = Harness()
    h.makeSelection()
    h.view.tool = .rectangle
    h.drag(CGPoint(x: 350, y: 250), CGPoint(x: 450, y: 350))
    let drawn = h.view.annotations.count
    h.view.beginEditing(at: CGPoint(x: 400, y: 450))
    let field = try #require(h.fieldEditor)
    field.insertText("hi", replacementRange: NSRange(location: NSNotFound, length: 0))
    RunLoop.main.run(until: .now.addingTimeInterval(0.05))  // 让撤销的分组收口
    #expect(h.keyEquivalent(kVK_ANSI_Z, "z", flags: .command))
    #expect(field.string.isEmpty, "⌘Z 没撤掉框里打的字")
    #expect(h.window.firstResponder === field)
    #expect(h.view.annotations.count == drawn)
    #expect(h.keyEquivalent(kVK_ANSI_Z, "Z", flags: [.command, .shift]))
    #expect(field.string == "hi")
  }

  // 输入文字时重做钮灰掉（点了只会收下文字、清空重做）
  @Test func redoDisabledWhileTyping() throws {
    let h = Harness()
    h.makeSelection()
    h.view.tool = .rectangle
    h.drag(CGPoint(x: 350, y: 250), CGPoint(x: 450, y: 350))
    h.keyEquivalent(kVK_ANSI_Z, "z", flags: .command)
    let redo = try #require(h.toolbar?.button(for: .redo))
    #expect(redo.isEnabled)
    h.view.beginEditing(at: CGPoint(x: 400, y: 450))
    try #require(h.fieldEditor).insertText(
      "hi", replacementRange: NSRange(location: NSNotFound, length: 0))
    #expect(!redo.isEnabled)
  }

  // 开着比例菜单点保存 ▾（或反过来）：直接换成另一个菜单；再点同一个才收起。点托盘也先收菜单
  @Test func hudMenusSwitchAndTrayClosesThem() throws {
    let h = Harness()
    h.makeSelection()
    let caret = try #require(h.toolbar?.button(for: .saveMenu))
    h.clickSize(nil)
    #expect(h.menu?.accessibilityLabel() == "比例")
    caret.performClick(nil)
    #expect(h.menu?.accessibilityLabel() == "存储选项")
    h.clickSize(nil)
    #expect(h.menu?.accessibilityLabel() == "比例")
    h.clickSize(nil)
    #expect(h.menu == nil)
    h.key(kVK_ANSI_1, "1")
    caret.performClick(nil)
    #expect(h.menu != nil)
    try #require(h.styleBar).onColor(.blue)
    #expect(h.menu == nil)
    #expect(h.view.style.color == .blue)
  }

  // 两块屏：在另一块屏上一点误拖（短边 < 8）不把这边的选区弄丢；拖得够大才换过去
  @Test func tinyDragOnOtherScreenKeepsSelection() {
    let (left, right) = Harness.screens()
    left.makeSelection()
    right.drag(CGPoint(x: 600, y: 400), CGPoint(x: 605, y: 403))
    #expect(left.view.selection == Self.initial)
    #expect(left.view.isAdjusting)
    #expect(right.view.selection == nil)
    right.drag(CGPoint(x: 600, y: 400), CGPoint(x: 700, y: 500))
    #expect(left.view.selection == nil)
    #expect(right.view.selection == CGRect(x: 600, y: 400, width: 100, height: 100))
    #expect(right.view.isAdjusting)
  }

  // 两块屏：这边画了标注，到另一块屏框选、按 D 跳到那块屏上的上次区域都不清空；正在输入的文字到另一块屏右键也不清空
  @Test func otherScreenNeverWipesAnnotations() throws {
    let region = CGRect(x: -18700, y: -19900, width: 200, height: 100)
    let (left, right) = Harness.screens(lastRegion: region)
    left.makeSelection()
    left.view.tool = .rectangle
    left.drag(CGPoint(x: 350, y: 250), CGPoint(x: 450, y: 350))
    #expect(left.view.annotations.count == 1)
    right.drag(CGPoint(x: 600, y: 400), CGPoint(x: 800, y: 600))
    left.key(kVK_ANSI_D, "d")
    #expect(left.view.annotations.count == 1)
    #expect(left.view.selection == Self.initial)
    #expect(right.view.selection == nil)
    // 没有标注时 D 照样跳过去
    left.keyEquivalent(kVK_ANSI_Z, "z", flags: .command)
    left.key(kVK_ANSI_D, "d")
    #expect(left.view.selection == nil)
    #expect(right.view.selection == CGRect(x: 100, y: 100, width: 200, height: 100))

    let (typing, other) = Harness.screens()
    typing.makeSelection()
    typing.view.beginEditing(at: CGPoint(x: 400, y: 400))
    let field = try #require(typing.fieldEditor)
    field.insertText("hello", replacementRange: NSRange(location: NSNotFound, length: 0))
    other.rightClick(CGPoint(x: 600, y: 400))
    #expect(typing.view.selection == Self.initial)
    #expect(typing.window.firstResponder === field)
  }

  // 尺寸输入框里右键不弹文本菜单（菜单层级比遮罩低，会压在下面）
  @Test func sizeFieldEditorHasNoContextMenu() throws {
    let h = Harness()
    h.makeSelection()
    h.clickSize(.width)
    let editor = try #require(h.fieldEditor)
    let point = editor.convert(CGPoint(x: editor.bounds.midX, y: editor.bounds.midY), to: nil)
    #expect(editor.menu(for: h.event(.rightMouseDown, point)) == nil)
  }

  // MARK: 录屏（录屏第 1 批）

  /// 单击窗口选中它的区域、进入调整：选区下方是录制条（截图工具栏的位置），没有截图工具栏；↩ 交回 .record(窗口矩形，全局坐标)
  @Test func recordWindowClickThenReturn() async throws {
    let window = CGRect(x: 100, y: 100, width: 600, height: 400)
    let h = Harness(mode: .record, windows: [window])
    h.click(CGPoint(x: 400, y: 300))
    #expect(h.view.selection == window && h.view.isAdjusting)
    #expect(h.toolbar == nil && h.styleBar == nil)
    let bar = try #require(h.recordBar)
    // 默认靠右：录制条的右边线对齐选区右边线（同截图工具栏）
    #expect(bar.isShown && bar.frame.maxX == window.maxX)
    #expect(bar.frame.maxY == window.minY - 10)
    let outcome = await h.outcome { h.key(kVK_Return, "\r") }
    guard case .record(let region, _)? = outcome else {
      Issue.record("↩ 没有交回录屏选区：\(String(describing: outcome))")
      return
    }
    #expect(region == window.offsetBy(dx: h.window.frame.minX, dy: h.window.frame.minY))
  }

  /// 双击选区、点录制条的 ● 同样开始；单击桌面是整屏
  @Test func recordDoubleClickAndStartButton() async throws {
    let h = Harness(mode: .record)
    h.makeSelection()
    let doubled = await h.outcome { h.click(CGPoint(x: 500, y: 350), clicks: 2) }
    guard case .record(let region, _)? = doubled else {
      Issue.record("双击没有交回录屏选区：\(String(describing: doubled))")
      return
    }
    #expect(region.size == Self.initial.size)
    let full = Harness(mode: .record)
    full.click(CGPoint(x: 600, y: 400))
    #expect(full.view.selection == CGRect(x: 0, y: 0, width: 1200, height: 800))
    let start = try #require(full.recordBar?.button(for: .start))
    #expect(start.accessibilityLabel() == "开始录制")
    let started = await full.outcome { start.performClick(nil) }
    guard case .record(let screen, _)? = started else {
      Issue.record("点 ● 没有交回录屏选区：\(String(describing: started))")
      return
    }
    #expect(screen == full.window.frame)
  }

  /// 选区短边不到 64 pt：↩ 只提示（提示音 + 顶部提示 + 播报），不开始；T / S / O / 数字键 / ⌘C 都不是录屏的键
  @Test func recordRejectsSmallSelectionAndScreenshotKeys() async throws {
    let h = Harness(mode: .record)
    h.drag(CGPoint(x: 300, y: 200), CGPoint(x: 700, y: 250))
    #expect(h.view.isAdjusting && h.view.selection?.height == 50)
    let small = await h.outcome { h.key(kVK_Return, "\r") }
    guard case .color("没交回结果")? = small else {
      Issue.record("小选区不该开始：\(String(describing: small))")
      return
    }
    #expect(h.view.announcement == "选区太小，拉大一点再录")
    let keys = await h.outcome {
      h.key(kVK_ANSI_T, "t")
      h.key(kVK_ANSI_S, "s")
      h.key(kVK_ANSI_O, "o")
      h.key(kVK_ANSI_1, "1")
      #expect(!h.keyEquivalent(kVK_ANSI_C, "c", flags: .command))
    }
    guard case .color("没交回结果")? = keys else {
      Issue.record("截图的键在录屏里生效了：\(String(describing: keys))")
      return
    }
    #expect(h.view.tool == nil && h.view.annotations.isEmpty)
    // 调整照常：⌘ + 方向键推边、右键回到待选
    h.arrow(kVK_UpArrow, flags: .command)
    #expect(h.view.selection == CGRect(x: 300, y: 200, width: 400, height: 51))
    h.rightClick(CGPoint(x: 900, y: 600))
    #expect(h.view.selection == nil && !h.view.isAdjusting)
  }

  /// 开关的图标（按钮里那个图像视图）：染什么色、是不是某个符号
  private func toggleIcon(_ button: NSButton?) -> NSImageView? {
    button?.subviews.lazy.compactMap { $0 as? NSImageView }.first
  }

  /// 录制条的四个开关（录屏第 4 批；显示按键是手测反馈第 2 批，排在显示点按后面）：在 [取消][●] 前面，默认系统声音开，
  /// 麦克风、显示点按、显示按键关（开 = 强调色）；点了写偏好（Harness 的临时偏好域），下一次框选的录制条照着它（记住上次）；
  /// 开关不交回结果、不关遮罩
  @Test func recordBarTogglesRememberChoices() async throws {
    let h = Harness(mode: .record)
    h.makeSelection()
    let bar = try #require(h.recordBar)
    let toggles = try [RecordBar.Item.systemAudio, .microphone, .clicks, .keys].map {
      try #require(bar.button(for: $0) as? ToggleButton)
    }
    let cancel = try #require(bar.button(for: .cancel))
    #expect(toggles.allSatisfy { $0.frame.maxX < cancel.frame.minX })
    #expect(zip(toggles, toggles.dropFirst()).allSatisfy { $0.frame.maxX <= $1.frame.minX })
    #expect(toggles[0].accessibilityLabel() == "系统声音：开")
    #expect(toggles[1].accessibilityLabel()?.hasPrefix("麦克风：关") == true)
    #expect(toggles[2].accessibilityLabel() == "显示点按：关")
    #expect(toggles[3].accessibilityLabel() == "显示按键：关")
    let outcome = await h.outcome {
      for toggle in toggles { toggle.performClick(nil) }
    }
    guard case .color("没交回结果")? = outcome else {
      Issue.record("点开关不该结束框选：\(String(describing: outcome))")
      return
    }
    #expect(toggles[0].accessibilityLabel() == "系统声音：关")
    #expect(toggles[1].accessibilityLabel()?.hasPrefix("麦克风：开") == true)
    #expect(toggles[2].accessibilityLabel() == "显示点按：开")
    // 显示按键开着时第二行提醒：按下的键都会进画面
    #expect(toggles[3].accessibilityLabel() == "显示按键：开\n按下的键会录进画面，要输密码先关掉")
    // 提示是系统的懒提示：要弹出时才问（不在悬停出底的路径上查输入设备）
    let tip = { (button: ToggleButton) in
      button.view(button, stringForToolTip: 0, point: .zero, userData: nil)
    }
    #expect(tip(toggles[0]) == "系统声音：关" && tip(toggles[2]) == "显示点按：开")
    #expect(tip(toggles[3]) == RecordBar.keysTip(on: true))
    #expect(toggles.allSatisfy { $0.toolTip == nil })
    let options = ScreenRecorder.Options(h.view.styleDefaults)
    #expect(
      options == .init(systemAudio: false, microphone: true, showsClicks: true, showsKeys: true))
    // 同一个偏好域里下一次框选：录制条照上次的
    let next = Harness(mode: .record)
    next.view.styleDefaults = h.view.styleDefaults
    let again = try #require(next.recordBar?.button(for: .microphone))
    #expect(again.accessibilityLabel()?.hasPrefix("麦克风：开") == true)
  }

  /// 显示点按、显示按键开关两态换形状（点按：关 = cursorarrow、开 = cursorarrow.click.2；按键：关 = 空心的 keyboard、
  /// 开 = 实心的 keyboard.fill），不只靠颜色：强调色选石墨时强调色比主文字色还暗
  @Test func clicksAndKeysTogglesChangeShape() throws {
    let h = Harness(mode: .record)
    h.makeSelection()
    for item in [RecordBar.Item.clicks, .keys] {
      let toggle = try #require(h.recordBar?.button(for: item))
      let off = try #require(toggleIcon(toggle)?.image)
      #expect(toggleIcon(toggle)?.contentTintColor == Style.HUD.text)
      toggle.performClick(nil)
      let on = try #require(toggleIcon(toggle)?.image)
      #expect(toggleIcon(toggle)?.contentTintColor == Style.Shot.accent)
      #expect(off.tiffRepresentation != on.tiffRepresentation)
    }
    // 两个符号在这台系统上都有（没有的话开关是空的）
    for name in ["keyboard", "keyboard.fill"] {
      #expect(NSImage(systemSymbolName: name, accessibilityDescription: nil) != nil)
    }
    #expect(RecordBar.keysTip(on: false) == "显示按键：关")
  }

  /// 录制条最前面的「GIF」开关（issue #73）：在声音那几颗前面，默认关；打开后系统声音、麦克风变灰（禁用），提示「GIF 没有
  /// 声音」，它们自己记的值不动、照原样画；显示点按照常能点。开关两态换形状（空心框 / 实心块），开 = 强调色；关掉 GIF 都回来
  @Test func gifToggleDimsSound() throws {
    let h = Harness(mode: .record)
    h.makeSelection()
    let bar = try #require(h.recordBar)
    let gif = try #require(bar.button(for: .gif) as? ToggleButton)
    let sound = try [RecordBar.Item.systemAudio, .microphone].map {
      try #require(bar.button(for: $0) as? ToggleButton)
    }
    #expect(gif.frame.maxX < sound[0].frame.minX)
    #expect(gif.accessibilityLabel() == "录成 GIF：关")
    #expect(toggleIcon(gif)?.contentTintColor == Style.HUD.text)
    #expect(sound.allSatisfy { $0.isEnabled })
    let off = try #require(toggleIcon(gif)?.image)
    gif.performClick(nil)
    #expect(gif.accessibilityLabel() == "录成 GIF：开\n不带声音，最长 1 分钟")
    #expect(toggleIcon(gif)?.contentTintColor == Style.Shot.accent)
    let on = try #require(toggleIcon(gif)?.image)
    #expect(off.tiffRepresentation != on.tiffRepresentation)
    #expect(sound.allSatisfy { !$0.isEnabled && $0.accessibilityLabel() == "GIF 没有声音" })
    let clicks = try #require(bar.button(for: .clicks))
    #expect(clicks.isEnabled)
    let prefs = h.view.styleDefaults
    #expect(prefs.bool(forKey: Prefs.screenRecordGIF))
    // 系统声音记着开（默认）：照原样画成开着（强调色），只是变灰；这次不录
    #expect(prefs.object(forKey: Prefs.screenRecordSystemAudio) as? Bool ?? true)
    #expect(toggleIcon(sound[0])?.contentTintColor == Style.Shot.accent)
    #expect(!ScreenRecorder.Options(prefs).systemAudio && ScreenRecorder.Options(prefs).gif)
    gif.performClick(nil)
    #expect(sound.allSatisfy { $0.isEnabled })
    #expect(sound[0].accessibilityLabel() == "系统声音：开")
    #expect(ScreenRecorder.Options(prefs).systemAudio)
  }

  /// 设置里选了「只显示快捷键」（第二轮体检 R2）：录制条上显示按键开着时的提示换成说明显示什么，不再提醒输密码
  /// （打字本来就不进画面）；关着时照旧
  @Test func keysTipFollowsShortcutsOnly() throws {
    #expect(RecordBar.keysTip(on: true, shortcutsOnly: true) == "显示按键：开\n只显示快捷键，打字不进画面")
    #expect(RecordBar.keysTip(on: false, shortcutsOnly: true) == "显示按键：关")
    let h = Harness(mode: .record)
    h.view.styleDefaults.set(true, forKey: Prefs.screenRecordShowsKeys)
    h.view.styleDefaults.set(true, forKey: Prefs.screenRecordKeysShortcutsOnly)
    h.makeSelection()
    let toggle = try #require(h.recordBar?.button(for: .keys) as? ToggleButton)
    #expect(toggle.accessibilityLabel() == "显示按键：开\n只显示快捷键，打字不进画面")
  }

  /// 多屏：每块屏的遮罩各有一根录制条（共用同一个偏好域）。在一块屏上点了开关，另一块屏上长出来的录制条要按偏好重画，
  /// 不能停在建栏时的样子
  @Test func recordBarRedrawsTogglesWhenShown() throws {
    let a = Harness(mode: .record)
    let b = Harness(mode: .record)
    b.view.styleDefaults = a.view.styleDefaults
    let audio = try #require(b.recordBar?.button(for: .systemAudio))
    #expect(toggleIcon(audio)?.contentTintColor == Style.Shot.accent)
    a.makeSelection()
    try #require(a.recordBar?.button(for: .systemAudio)).performClick(nil)
    b.makeSelection()
    #expect(toggleIcon(audio)?.contentTintColor == Style.HUD.text)
    #expect(audio.accessibilityLabel() == "系统声音：关")
  }

  /// 点开关同点栏上别的钮：先收起 HUD 菜单（比例菜单开着时）
  @Test func recordToggleClosesHUDMenu() throws {
    let h = Harness(mode: .record)
    h.makeSelection()
    h.clickSize(nil)
    #expect(h.menu?.accessibilityLabel() == "比例")
    try #require(h.recordBar?.button(for: .clicks)).performClick(nil)
    #expect(h.menu == nil)
    #expect(h.view.isAdjusting)
  }

  /// 麦克风开关的提示：开时带设备名，当前输入是蓝牙（transportType 'blue' / 'blea'）时开关两态都加一句通话音质
  @Test func microphoneTipAndBluetooth() {
    #expect(
      RecordBar.microphoneTip(on: true, device: "MacBook Air 麦克风", bluetooth: false)
        == "麦克风：开（MacBook Air 麦克风）")
    #expect(RecordBar.microphoneTip(on: true, device: nil, bluetooth: false) == "麦克风：开")
    #expect(RecordBar.microphoneTip(on: false, device: "AirPods", bluetooth: false) == "麦克风：关")
    #expect(
      RecordBar.microphoneTip(on: true, device: "AirPods", bluetooth: true)
        == "麦克风：开（AirPods）\n蓝牙耳机麦克风会变成通话音质")
    #expect(
      RecordBar.microphoneTip(on: false, device: "AirPods", bluetooth: true)
        == "麦克风：关\n蓝牙耳机麦克风会变成通话音质")
    #expect(RecordBar.isBluetooth(0x626C_7565) && RecordBar.isBluetooth(0x626C_6561))
    #expect(!RecordBar.isBluetooth(0x626C_746E))  // 'bltn' 内置
    #expect(!RecordBar.isBluetooth(0x7573_6220))  // 'usb '
  }

  // MARK: 截图切录屏（录屏第 2 批，拍板 R2-a）

  /// 截图调整时按 R：会话切成录屏，工具栏原地换成录制条（工具收起）、选区不变，之后 ↩ 交回 .record(选区)；
  /// 回到待选时顶部提示是录屏的
  @Test func screenshotPressRSwitchesToRecording() async throws {
    let h = Harness()
    h.makeSelection()
    h.key(kVK_ANSI_1, "1")
    #expect(h.view.tool == .rectangle && h.toolbar != nil)
    h.key(kVK_ANSI_R, "r")
    #expect(h.session.mode == .record)
    #expect(h.toolbar == nil && h.styleBar == nil && h.view.tool == nil)
    let bar = try #require(h.recordBar)
    #expect(bar.isShown && h.view.selection == Self.initial && h.view.isAdjusting)
    #expect(bar.frame.maxY == Self.initial.minY - 10)
    #expect(h.view.announcement == "已切到录屏，↩ 开始录制")
    // 截图的键不再生效（R 再按也没事）
    h.key(kVK_ANSI_R, "r")
    h.key(kVK_ANSI_1, "1")
    #expect(h.view.tool == nil && h.recordBar === bar)
    let outcome = await h.outcome { h.key(kVK_Return, "\r") }
    guard case .record(let region, _)? = outcome else {
      Issue.record("切到录屏后 ↩ 没有交回录屏选区：\(String(describing: outcome))")
      return
    }
    #expect(region == Self.initial.offsetBy(dx: h.window.frame.minX, dy: h.window.frame.minY))
  }

  /// 点工具栏的「录屏」同 R；右键回到待选后提示是录屏的那句
  @Test func toolbarRecordButtonSwitches() throws {
    let h = Harness()
    h.makeSelection()
    let button = try #require(h.toolbar?.button(for: .record))
    #expect(button.accessibilityLabel() == "录屏" && button.toolTip == "录屏（R）")
    button.performClick(nil)
    #expect(h.session.mode == .record && h.recordBar?.isShown == true)
    h.rightClick(CGPoint(x: 900, y: 600))
    #expect(h.view.accessibilityHelp()?.hasPrefix("拖动框选要录的区域") == true)
  }

  /// 画了标注、或正在输入文字时不切：提示音 + 顶部提示 + 播报，工具栏和标注都还在；撤销掉标注再按 R 就切
  @Test func switchingRefusedWithAnnotations() throws {
    let h = Harness()
    h.makeSelection()
    h.view.tool = .rectangle
    h.drag(CGPoint(x: 350, y: 250), CGPoint(x: 450, y: 350))
    #expect(h.view.annotations.count == 1)
    h.key(kVK_ANSI_R, "r")
    #expect(h.session.mode == .capture && h.toolbar != nil && h.recordBar == nil)
    #expect(h.view.announcement == "录屏不带标注，先撤销或 Esc 退出")
    #expect(h.view.annotations.count == 1)
    h.keyEquivalent(kVK_ANSI_Z, "z", flags: .command)
    #expect(h.view.annotations.isEmpty)
    h.key(kVK_ANSI_R, "r")
    #expect(h.session.mode == .record && h.recordBar != nil)

    let typing = Harness()
    typing.makeSelection()
    typing.view.beginEditing(at: CGPoint(x: 400, y: 400))
    let field = try #require(typing.fieldEditor)
    field.insertText("hi", replacementRange: NSRange(location: NSNotFound, length: 0))
    try #require(typing.toolbar?.button(for: .record)).performClick(nil)
    #expect(typing.session.mode == .capture && typing.recordBar == nil)
    #expect(typing.window.firstResponder === field)
  }

  /// 正在录音（录音第 5 批，C9-a）/ 已经在录屏 / 正在装更新：按 R、点「录屏」那一刻就拒，停在截图里（工具栏、选区都在），
  /// 顶部提示 + 播报；那一段停了再按 R 就切
  @Test func switchingRefusedWhileRecording() throws {
    let h = Harness()
    var busy = true
    h.session.recordingBlocker = { busy ? ("正在录音", "先停止这一段再录") : nil }
    h.makeSelection()
    h.key(kVK_ANSI_R, "r")
    try #require(h.toolbar?.button(for: .record)).performClick(nil)
    #expect(h.session.mode == .capture && h.toolbar != nil && h.recordBar == nil)
    #expect(h.view.selection == Self.initial && h.view.isAdjusting)
    #expect(h.view.announcement == "正在录音，先停止这一段再录")
    busy = false
    h.key(kVK_ANSI_R, "r")
    #expect(h.session.mode == .record && h.recordBar != nil)
  }

  /// 拖很大的矩形 / 椭圆，标注层每重画一次都要快（2026-10-13 用户反馈「越大越卡」：原来按线切成细条各画一遍阴影，屏幕上的
  /// 图层里每条都要把整个外框模糊一遍，1100 × 700 拖一步上百毫秒；现在阴影是垫的描边，几毫秒）。要在真的图层里量——
  /// 位图上下文里切条反而快，量不出来；阈值留了几倍余量
  @Test(arguments: [Annotation.Tool.rectangle, .ellipse])
  func draggingAHugeBoxStaysCheap(_ tool: Annotation.Tool) throws {
    let h = Harness()
    h.window.orderFront(nil)  // 在屏外；不排进窗口列表图层不画
    defer { h.window.orderOut(nil) }
    h.view.selection = h.view.bounds.insetBy(dx: 10, dy: 10)
    h.view.isAdjusting = true
    let box = CGRect(x: 40, y: 40, width: 1100, height: 700)
    let annotation = Annotation(shape: tool == .ellipse ? .ellipse(box) : .rectangle(box))
    h.view.annotations = [annotation]
    h.view.selectedAnnotation = annotation.id
    h.window.displayIfNeeded()
    CATransaction.flush()
    let grab = CGPoint(x: box.minX, y: box.midY)
    h.down(grab)
    let steps = 8
    let took = ContinuousClock().measure {
      for step in 1...steps {
        h.view.mouseDragged(
          with: h.event(.leftMouseDragged, CGPoint(x: grab.x + CGFloat(step), y: grab.y)))
        h.window.displayIfNeeded()
        CATransaction.flush()
      }
    }
    h.release(CGPoint(x: grab.x + CGFloat(steps), y: grab.y))
    #expect((h.view.annotations.first?.bounds.minX ?? 0) > box.minX)  // 真的拖动了
    #expect(took < .milliseconds(30 * steps), "\(took / steps) 一步")
  }
}
