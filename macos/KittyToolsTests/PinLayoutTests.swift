// 钉图在 1x 屏上的布局（issue #6：1x 外接屏上点「钉到屏幕」必闪退）。AppKit 布局时把带 autoresizing 约束的子视图吸到像素格上
// （2x 是半点、1x 是整点）；钉图原来在 layout() 里把缩放百分比摆到正中，窗口宽或高是奇数时正中落在半点上——1x 上被吸到整点、
// layout() 又摆回半点、约束又失效，显示周期反复「更新约束 → 布局」超过窗口里的视图数，AppKit 抛异常退出。
// 本机只有 2x 屏：把钉图的内容视图挪进一个 backingScaleFactor 报 1 的窗口（实测吸附跟着它走，修之前这里抛的就是崩溃报告里那个
// NSGenericException，测试宿主直接退出）。钉图摆在屏外、从不 makeKey，不读写偏好。
// 另有带阴影的窗口截图按键缩放（走弹簧）之后圆钮还在窗口本体右上角（2026-12-10）。

import AppKit
import Carbon.HIToolbox
import Testing

@testable import KittyTools

/// 假装在 1x 屏上
private final class OneXWindow: NSWindow {
  override var backingScaleFactor: CGFloat { 1 }
}

@MainActor @Suite(.serialized)
struct PinLayoutTests {
  private static let image: CGImage = {
    let context = CGContext(
      data: nil, width: 400, height: 200, bitsPerComponent: 8, bytesPerRow: 0,
      space: CGColorSpace(name: CGColorSpace.sRGB)!,
      bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
    return context.makeImage()!
  }()

  // 回弹、滚轮缩放、原始大小都不卡在布局里，圆钮一直贴右上角、百分比居中（1x 上差不过半个点）
  @Test func pinLaysOutOnOneXScreens() throws {
    let board = PinBoard()
    // 报告里那种带小数的选区：窗口取整成 605 × 285，宽高都是奇数
    board.pin(
      Self.image,
      frame: CGRect(x: -20000.11, y: -20000.17, width: 604.80859375, height: 285.21875))
    defer { board.closeAll() }
    let panel = try #require(board.panels.first)
    panel.finishPopIn()  // 屏外的窗口 display link 不走，直接落到原位
    let view = try #require(panel.contentView)
    panel.contentView = NSView()
    let window = OneXWindow(
      contentRect: panel.frame, styleMask: .borderless, backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    window.contentView = view
    window.orderFrontRegardless()
    defer { window.orderOut(nil) }
    let hud = try #require(view.subviews.first { $0 is HUDBar })
    let controls = try #require(view.subviews.first { !($0 is HUDBar) })

    /// 转一下 run loop：崩溃是显示周期（NSDisplayCycleFlush → 窗口 layoutIfNeeded）里抛的，光 layoutSubtreeIfNeeded 走不到
    func settle() {
      view.needsLayout = true
      RunLoop.main.run(until: .now + 0.05)
    }

    func expectPlaced(_ step: String, hudShown: Bool = false) {
      settle()
      let bounds = view.bounds
      #expect(abs(bounds.maxX - controls.frame.maxX - 6) <= 0.5, "\(step)：圆钮离右边 6")
      #expect(abs(bounds.maxY - controls.frame.maxY - 6) <= 0.5, "\(step)：圆钮离顶边 6")
      guard hudShown else { return }
      #expect(!hud.isHidden, "\(step)：百分比出来了")
      #expect(abs(hud.frame.midX - bounds.midX) <= 0.5, "\(step)：百分比横向居中")
      #expect(abs(hud.frame.midY - bounds.midY) <= 0.5, "\(step)：百分比竖向居中")
    }

    expectPlaced("钉上")
    // 回弹：窗口从 1.04 倍逐帧缩回原位
    let target = window.frame
    for scale in [1.04, 1.027, 1.013, 1.0] {
      window.setFrame(
        target.insetBy(dx: target.width * (1 - scale) / 2, dy: target.height * (1 - scale) / 2),
        display: true)
      expectPlaced("回弹 \(scale)")
    }

    let scroll = try #require(
      CGEvent(
        scrollWheelEvent2Source: nil, units: .pixel, wheelCount: 1, wheel1: 30, wheel2: 0,
        wheel3: 0))
    scroll.setIntegerValueField(.scrollWheelEventIsContinuous, value: 1)
    view.scrollWheel(with: try #require(NSEvent(cgEvent: scroll)))
    #expect(window.frame.size != target.size, "滚轮缩放了")
    expectPlaced("滚轮缩放", hudShown: true)

    let event = try #require(
      NSEvent.mouseEvent(
        with: .rightMouseDown, location: .zero, modifierFlags: [], timestamp: 0, windowNumber: 0,
        context: nil, eventNumber: 0, clickCount: 1, pressure: 1))
    let actual = try #require(view.menu(for: event)?.items.first { $0.title == "原始大小" })
    // 用鼠标点的菜单：当前事件不是按键。「原始大小」看当前事件定走不走弹簧（keyAnimates），别的测试会把按键留成当前事件
    // （同组的 ⌘=、启动器的 ⌃O），全量跑时谁先跑就决定这里挂不挂
    let click = try #require(
      NSEvent.otherEvent(
        with: .applicationDefined, location: .zero, modifierFlags: [], timestamp: 0,
        windowNumber: 0, context: nil, subtype: 0, data1: 0x5049, data2: 0))
    try makeCurrent(click) { $0.type == .applicationDefined && $0.data1 == 0x5049 }
    NSApp.sendAction(try #require(actual.action), to: actual.target, from: actual)
    #expect(window.frame.size == target.size, "回到原始大小")
    expectPlaced("原始大小", hudShown: true)
  }

  /// 双击关掉：第二下松手、没拖开才算（对标排查 screenshot-A2：触控板「轻点两下拖移」挪钉图，按下时就是连击的第二下）
  @Test func doubleClickClosesOnlyWithoutADrag() throws {
    let board = PinBoard()
    board.pin(Self.image, frame: CGRect(x: -20000, y: -20000, width: 400, height: 200))
    defer { board.closeAll() }
    let view = try #require(board.panels.first?.contentView)
    // 按得久一点再松手，松手那一下的连击数是 0：看按下时的
    func send(_ type: NSEvent.EventType, _ x: CGFloat) throws {
      let event = try #require(
        NSEvent.mouseEvent(
          with: type, location: CGPoint(x: x, y: 50), modifierFlags: [], timestamp: 0,
          windowNumber: 0, context: nil, eventNumber: 0, clickCount: type == .leftMouseUp ? 0 : 2,
          pressure: 1))
      switch type {
      case .leftMouseDown: view.mouseDown(with: event)
      case .leftMouseDragged: view.mouseDragged(with: event)
      default: view.mouseUp(with: event)
      }
    }
    try send(.leftMouseDown, 50)
    #expect(board.panels.count == 1, "按下还不关")
    try send(.leftMouseDragged, 70)  // 拖开了：交给系统挪（屏外、没有真的按着，不会动）
    try send(.leftMouseUp, 70)
    #expect(board.panels.count == 1, "拖开了不算双击")
    try send(.leftMouseDown, 50)
    try send(.leftMouseDragged, 51)
    try send(.leftMouseUp, 51)
    #expect(board.panels.isEmpty, "没拖开：关掉")
  }

  /// 带阴影的窗口截图（N1）按 ⌘+ / ⌘0 缩放走 settle（5b C12）：弹簧走完圆钮还在窗口本体的右上角（让出按新倍数缩放的
  /// 阴影留边、再让 6）。原来按缩放前的倍数算留边：放大后落进阴影里，缩回原大时缩进图里（2026-12-10）。
  /// 按键才走弹簧（keyAnimates 看 NSApp.currentEvent）：往本 App 自己的队列里放一个 ⌘= 再取出来，不分发给任何窗口
  @Test func shadowedPinKeepsItsControlsOnTheWindowAfterKeyZoom() throws {
    guard !Style.reduceMotion else { return }  // 减弱动态效果时按键缩放也一下子到
    let board = PinBoard()
    board.pin(
      Self.image, frame: CGRect(x: -20000, y: -20000, width: 400, height: 200), window: true)
    defer { board.closeAll() }
    let panel = try #require(board.panels.first)
    panel.finishPopIn()
    let view = try #require(panel.contentView)
    let controls = try #require(view.subviews.first { !($0 is HUDBar) })
    let start = panel.frame
    func press(_ action: String) throws {
      let key = try #require(
        NSEvent.keyEvent(
          with: .keyDown, location: .zero, modifierFlags: .command,
          timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: 0, context: nil,
          characters: "=", charactersIgnoringModifiers: "=", isARepeat: false, keyCode: 24))
      NSApp.postEvent(key, atStart: true)
      _ = NSApp.nextEvent(matching: .keyDown, until: .now + 1, inMode: .default, dequeue: true)
      try #require(NSApp.currentEvent?.type == .keyDown)
      let before = panel.frame
      view.perform(NSSelectorFromString(action))
      #expect(panel.frame == before, "\(action)：走弹簧（这一刻窗口还没变）")
      RunLoop.main.run(until: .now + 0.8)
    }
    func expectOnWindow(_ step: String) {
      let zoom = panel.frame.width / start.width
      let inset = WindowShot.margins
      let right = view.bounds.maxX - controls.frame.maxX
      let top = view.bounds.maxY - controls.frame.maxY
      #expect(abs(right - (inset.right * zoom + 6)) <= 0.5, "\(step)：离右边 \(right)")
      #expect(abs(top - (inset.top * zoom + 6)) <= 0.5, "\(step)：离顶边 \(top)")
    }
    expectOnWindow("钉上")
    try press("zoomIn")
    #expect(panel.frame.width > start.width * 1.2, "放大了")
    expectOnWindow("⌘+")
    try press("actualSize")
    #expect(abs(panel.frame.width - start.width) <= 0.5, "回到原始大小")
    expectOnWindow("⌘0")
  }

  private static func all<T: NSView>(_ type: T.Type, in view: NSView) -> [T] {
    (view as? T).map { [$0] } ?? view.subviews.flatMap { all(type, in: $0) }
  }

  private static func press(_ control: NSControl) throws {
    NSApp.sendAction(try #require(control.action), to: control.target, from: control)
  }

  /// 缩放那一行滑块。圆钮的 popUp 会卡住测试，直接取它弹的那份菜单
  private static func zoomRow(of view: NSView) throws -> NSView {
    let menu = view.perform(NSSelectorFromString("zoomMenu"))?.takeUnretainedValue() as? NSMenu
    return try #require(menu?.items.first?.view)
  }

  /// 悬停圆钮（2026-12-31 缩小、放大两颗合成一颗缩放）：放得下三颗时缩放、透明度、关闭，太窄时只留透明度、关闭；
  /// 圆钮栏跟着变窄、照旧贴右上角
  @Test func pinZoomButtonFoldsWhenNarrow() throws {
    for (width, expected) in [
      (400.0, ["缩放", "透明度", "关闭"]), (100, ["缩放", "透明度", "关闭"]), (80, ["透明度", "关闭"]),
    ] {
      let board = PinBoard()
      board.pin(Self.image, frame: CGRect(x: -20000, y: -20000, width: width, height: 100))
      defer { board.closeAll() }
      let panel = try #require(board.panels.first)
      panel.finishPopIn()
      let view = try #require(panel.contentView)
      let controls = try #require(view.subviews.first { !($0 is HUDBar) && $0.subviews.count > 0 })
      let buttons = try #require(Self.all(NSStackView.self, in: controls).first)
        .arrangedSubviews.filter { !$0.isHidden }
      let names = buttons.compactMap { Self.all(NSButton.self, in: $0).first?.accessibilityLabel() }
      #expect(names == expected, "宽 \(width)：\(names)")
      #expect(abs(view.bounds.maxX - controls.frame.maxX - 6) <= 0.5, "宽 \(width)：贴右边")
    }
  }

  /// 缩放滑块（2026-12-31 用户要的，和透明度同一种）：10%–500%、每倍一样长；− / + 各变一档、点百分比回原始大小；
  /// 怎么缩右上角都不动（弹出的那一行才一直在圆钮下面），到头了再点不动；一下子到（2026-12-12 用户：走 settle 时边框在抖）
  @Test func pinZoomSlider() throws {
    let board = PinBoard()
    board.pin(Self.image, frame: CGRect(x: -20000, y: -20000, width: 400, height: 300))
    defer { board.closeAll() }
    let panel = try #require(board.panels.first)
    panel.finishPopIn()
    let view = try #require(panel.contentView)
    let start = panel.frame
    let row = try Self.zoomRow(of: view)
    let slider = try #require(Self.all(NSSlider.self, in: row).first)
    let buttons = Self.all(NSButton.self, in: row)
    #expect(buttons.map { $0.accessibilityLabel() ?? "" } == ["缩小", "放大", "原始大小"])
    let (zoomOut, zoomIn, percent) = (buttons[0], buttons[1], buttons[2])
    func expect(_ scale: CGFloat, _ step: String) {
      #expect(abs(panel.frame.width - start.width * scale) <= 1, "\(step)：宽 \(panel.frame.width)")
      #expect(
        abs(panel.frame.maxX - start.maxX) <= 1 && abs(panel.frame.maxY - start.maxY) <= 1,
        "\(step)：右上角 \(start) → \(panel.frame)")
      #expect(percent.title == "\(Int((scale * 100).rounded()))%", "\(step)：\(percent.title)")
      #expect(slider.accessibilityValueDescription() == percent.title)
    }
    func drag(to fraction: Double) throws {
      slider.doubleValue = slider.minValue + (slider.maxValue - slider.minValue) * fraction
      try Self.press(slider)
    }
    expect(1, "刚打开")
    #expect(abs(exp(slider.doubleValue) - 1) < 0.001 && slider.accessibilityLabel() == "缩放")
    // 正中间是两头的几何平均：√(0.1 × 5) ≈ 0.71
    try drag(to: 0.5)
    expect(0.71, "拖到正中间")
    try drag(to: 0)
    expect(0.1, "拖到最左")
    try Self.press(zoomOut)
    expect(0.1, "到最小了再点缩小")
    try drag(to: 1)
    expect(5, "拖到最右")
    #expect(percent.intrinsicContentSize.width <= 42 && percent.intrinsicContentSize.height < 24)
    try Self.press(zoomIn)
    expect(5, "到最大了再点放大")
    try Self.press(percent)
    expect(1, "点百分比")
    #expect(abs(exp(slider.doubleValue) - 1) < 0.01, "滑块跟着回到 100%")
    for _ in 0..<3 { try Self.press(zoomIn) }
    expect(pow(AnnotateOverlay.zoomStep, 3), "放大三下")
    for _ in 0..<3 { try Self.press(zoomOut) }
    expect(1, "再缩小三下")
    #expect(panel.frame == start, "来回一趟不漂")
    // 别处缩放过再打开，停在当前倍数
    view.perform(NSSelectorFromString("zoomOut"))
    let again = try #require(Self.all(NSSlider.self, in: try Self.zoomRow(of: view)).first)
    #expect(again.accessibilityValueDescription() == "80%")
  }

  /// 方向键微调（2026-12-30）：一下 1 点、按住 ⇧ 10 点，按住不放接着走，大小不变；带 ⌘ / ⌥ 的不管
  @Test func arrowKeysNudge() throws {
    let board = PinBoard()
    board.pin(Self.image, frame: CGRect(x: -20000, y: -20000, width: 200, height: 100))
    defer { board.closeAll() }
    let panel = try #require(board.panels.first)
    panel.finishPopIn()
    let view = try #require(panel.contentView)
    let start = panel.frame
    // 字符要和真键盘的一样：不归钉图管的（⌥←）往上交给窗口，系统的菜单读第一个字符，空串会越界抛异常
    let characters = [
      kVK_LeftArrow: NSLeftArrowFunctionKey, kVK_RightArrow: NSRightArrowFunctionKey,
      kVK_UpArrow: NSUpArrowFunctionKey, kVK_DownArrow: NSDownArrowFunctionKey,
    ].mapValues { String(UnicodeScalar(UInt16($0))!) }
    func press(_ code: Int, _ flags: NSEvent.ModifierFlags = [], held: Bool = false) throws {
      let characters = try #require(characters[code])
      view.keyDown(
        with: try #require(
          NSEvent.keyEvent(
            with: .keyDown, location: .zero, modifierFlags: flags.union([.numericPad, .function]),
            timestamp: 0, windowNumber: 0, context: nil, characters: characters,
            charactersIgnoringModifiers: characters, isARepeat: held, keyCode: UInt16(code))))
    }
    try press(kVK_RightArrow)
    try press(kVK_RightArrow, held: true)
    try press(kVK_UpArrow, .shift)
    #expect(panel.frame == start.offsetBy(dx: 2, dy: 10))
    try press(kVK_LeftArrow, .shift)
    try press(kVK_DownArrow)
    try press(kVK_LeftArrow, .option)
    #expect(panel.frame == start.offsetBy(dx: -8, dy: 9))
  }
}
