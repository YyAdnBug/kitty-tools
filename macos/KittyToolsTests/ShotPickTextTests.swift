import AppKit
import Carbon.HIToolbox
import Testing
import VisionKit

@testable import KittyTools

// 截图框选里的「在图上选字」和识字 / 翻译旁的 ▾（2026-12-16）：▾ 里两项都勾着现在的那种、点了照它做这一次并记住（临时偏好域），
// 翻译点的那一刻才看「盖回原图」；在图上选字用系统的实况文本认字（识别在系统服务里，测试宿主照样能用，同 PinTextTests），
// 认好了 ⌘A 全选、⌘C / ↩ 交回 .text、Esc 先清选中的字再退出选字，选字时方向键不挪选区、手柄藏起，换工具就退出；认不出字时
// 照旧识字并拷贝。选字层上的拖选、空白处按下、右键归谁是系统选字层和 AppKit 路由的事：屏外的合成事件不走那条路，
// 由按需的屏上探针 liveRouting() 走一遍（见它的说明），其余见 HANDTEST
@MainActor @Suite(.serialized)
struct ShotPickTextTests {
  typealias Harness = SelectionInteractionTests.Harness

  /// 选区 (300, 200, 400 × 300) 里白底黑字两行，别处白底（1200 × 800，1 倍）
  static let textDesktop: CGImage = {
    let size = CGSize(width: 1200, height: 800)
    let context = CGContext(
      data: nil, width: Int(size.width), height: Int(size.height), bitsPerComponent: 8,
      bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!,
      bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(cgContext: context, flipped: false)
    NSColor.white.setFill()
    CGRect(origin: .zero, size: size).fill()
    for (index, line) in ["Copy this line", "图上直接选字"].enumerated() {
      NSAttributedString(
        string: line,
        attributes: [.font: NSFont.systemFont(ofSize: 32), .foregroundColor: NSColor.black]
      ).draw(at: CGPoint(x: 330, y: 400 - CGFloat(index) * 70))
    }
    NSGraphicsContext.restoreGraphicsState()
    return context.makeImage()!
  }()

  /// 等到 condition 成立（最多 seconds 秒）
  private func wait(_ seconds: Double = 10, until condition: () -> Bool) async {
    let start = ContinuousClock.now
    while !condition(), ContinuousClock.now - start < .seconds(seconds) {
      try? await Task.sleep(for: .milliseconds(50))
    }
  }

  /// 接上会话的结果，跑 actions，等它异步交回（认字要一会儿）；10 秒没交回给一个占位，别把测试挂住
  private func outcome(_ h: Harness, of actions: () -> Void) async -> RegionSelector.Outcome? {
    await withCheckedContinuation { continuation in
      h.session.continuation = continuation
      actions()
      Task { @MainActor in
        try? await Task.sleep(for: .seconds(10))
        h.session.continuation?.resume(returning: .color("没交回结果"))
        h.session.continuation = nil
      }
    }
  }

  private func caret(_ h: Harness, _ item: EditorToolbar.Item) throws {
    try #require(h.toolbar?.button(for: item)).performClick(nil)
  }

  nonisolated private static let live =
    ProcessInfo.processInfo.environment["KITTY_LIVE_PICK_TEXT"] != nil

  /// 屏上探针（按需，**跑之前先问用户**）：TEST_RUNNER_KITTY_LIVE_PICK_TEXT=1 -only-testing:'KittyToolsTests/ShotPickTextTests/liveRouting()'。
  /// 真的遮罩窗口（遮罩的层级，缩成屏幕左下角 1000 × 500 的一块，约 5 秒），**当 key：这几秒里打的字会落到它上面，手离开键盘**；
  /// 不动真鼠标、不碰别的 App。事件用 NSApp.postEvent 排进本 App 自己的事件队列，按真的路径分发（hitTest、选字层的跟踪循环、
  /// NSApp.currentEvent）：字上拖动选中、选区里空白处按下归遮罩（选区不动、选中的清掉）、⌘A、字上右键 / ⌃ 点出选字的 HUD 菜单、
  /// 工具栏识字钮上右键照旧是改快捷键、Esc 两下退出选字。结果 grep「pick-text-live」
  @Test(.enabled(if: live)) func liveRouting() async throws {
    let screen = try #require(NSScreen.main)
    let size = CGSize(width: 1000, height: 500)
    let image = try #require(Self.liveImage(size: size))
    let session = SelectionSession(mode: .capture)
    session.snapshotWindow = { _ in nil }
    session.measureRadius = { _ in nil }
    let overlay = SelectionOverlay(shot: .init(screen: screen, image: image), session: session)
    let view = overlay.selectionView
    let suite = "kitty-test-live-pick-\(UUID().uuidString)"
    let styles = try #require(UserDefaults(suiteName: suite))
    defer {
      overlay.orderOut(nil)
      styles.removePersistentDomain(forName: suite)
    }
    styles.set(true, forKey: Prefs.screenshotPicksText)
    styles.set(0.0, forKey: Prefs.screenshotCornerRadius)
    view.styleDefaults = styles
    session.views = [view]
    let visible = screen.visibleFrame
    overlay.setFrame(
      CGRect(origin: CGPoint(x: visible.minX + 20, y: visible.minY + 20), size: size), display: true
    )
    overlay.orderFrontRegardless()
    overlay.makeKey()
    let selection = CGRect(x: 100, y: 200, width: 420, height: 180)
    view.select(selection)
    try await Task.sleep(for: .milliseconds(300))

    func post(_ events: [NSEvent]) async throws {
      for event in events { NSApp.postEvent(event, atStart: false) }
      try await Task.sleep(for: .milliseconds(400))
    }
    func mouse(_ type: NSEvent.EventType, _ point: CGPoint, _ flags: NSEvent.ModifierFlags = [])
      throws -> NSEvent
    {
      try #require(
        NSEvent.mouseEvent(
          with: type, location: point, modifierFlags: flags,
          timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: overlay.windowNumber,
          context: nil, eventNumber: 0, clickCount: 1,
          pressure: [.leftMouseUp, .rightMouseUp].contains(type) ? 0 : 1))
    }
    func key(_ code: Int, _ characters: String, _ flags: NSEvent.ModifierFlags = []) throws
      -> NSEvent
    {
      try #require(
        NSEvent.keyEvent(
          with: .keyDown, location: .zero, modifierFlags: flags,
          timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: overlay.windowNumber,
          context: nil, characters: characters, charactersIgnoringModifiers: characters,
          isARepeat: false, keyCode: UInt16(code)))
    }
    var menuLabel: String? {
      view.subviews.lazy.compactMap { $0 as? HUDMenu }.first?.accessibilityLabel()
    }

    try await post([key(kVK_ANSI_O, "o")])
    let start = ContinuousClock.now
    while view.textLayer == nil, view.pickingText, ContinuousClock.now - start < .seconds(10) {
      try await Task.sleep(for: .milliseconds(50))
    }
    let layer = try #require(view.textLayer, "O 之后没认出字")
    // 选字层上哪些点有字（左上原点），换成窗口坐标（遮罩的视图铺满窗口、原点左下）
    var texts: [CGPoint] = []
    var blanks: [CGPoint] = []
    for y in stride(from: 4.0, to: layer.bounds.height - 4, by: 4) {
      for x in stride(from: 4.0, to: layer.bounds.width - 4, by: 4) {
        let point = CGPoint(x: layer.frame.minX + x, y: layer.frame.maxY - y)
        if layer.hasText(at: CGPoint(x: x, y: y)) {
          texts.append(point)
        } else {
          blanks.append(point)
        }
      }
    }
    let first = try #require(texts.first, "选字层上没有字")
    let line = texts.filter { abs($0.y - first.y) < 1 }
    let last = try #require(line.last)
    let blank = try #require(blanks.last)
    print("pick-text-live 认出：\(layer.text.debugDescription) 字的点 \(texts.count) 个")

    try await post([
      mouse(.leftMouseDown, first),
      mouse(.leftMouseDragged, CGPoint(x: (first.x + last.x) / 2, y: first.y)),
      mouse(.leftMouseDragged, last), mouse(.leftMouseUp, last),
    ])
    let dragged = layer.hasActiveTextSelection
    print(
      "pick-text-live 字上拖动：选中 \(dragged)「\(layer.selectedText)」 选区不动 \(view.selection == selection)"
    )
    #expect(dragged)
    #expect(view.selection == selection)

    try await post([
      mouse(.leftMouseDown, blank),
      mouse(.leftMouseDragged, CGPoint(x: blank.x - 30, y: blank.y + 20)),
      mouse(.leftMouseUp, CGPoint(x: blank.x - 30, y: blank.y + 20)),
    ])
    print(
      "pick-text-live 空白处拖：选中的清掉 \(!layer.hasActiveTextSelection) 选区不动 \(view.selection == selection)"
    )
    #expect(!layer.hasActiveTextSelection)
    #expect(view.selection == selection)

    try await post([key(kVK_ANSI_A, "a", .command)])
    print("pick-text-live ⌘A：全选 \(layer.hasActiveTextSelection)")
    #expect(layer.hasActiveTextSelection)

    try await post([mouse(.rightMouseDown, first), mouse(.rightMouseUp, first)])
    let rightMenu = menuLabel
    try await post([key(kVK_Escape, "\u{1b}")])
    try await post([mouse(.leftMouseDown, first, .control), mouse(.leftMouseUp, first, .control)])
    let controlMenu = menuLabel
    try await post([key(kVK_Escape, "\u{1b}")])
    print(
      "pick-text-live 字上右键：\(rightMenu ?? "没有菜单") ⌃ 点：\(controlMenu ?? "没有菜单") 选区不动 \(view.selection == selection)"
    )
    #expect(rightMenu == "选字")
    #expect(controlMenu == "选字")
    #expect(view.selection == selection)

    let recognize = try #require(view.toolbar?.button(for: .output(.recognize)))
    let button = recognize.convert(
      CGPoint(x: recognize.bounds.midX, y: recognize.bounds.midY), to: nil)
    try await post([mouse(.rightMouseDown, button), mouse(.rightMouseUp, button)])
    let rebind = menuLabel
    try await post([key(kVK_Escape, "\u{1b}")])
    print("pick-text-live 识字钮上右键：\(rebind ?? "没有菜单")")
    #expect(rebind == "快捷键")

    // 选过字之后焦点可能在选字层里：Esc 照样归遮罩（先清选中、再退出选字）
    try await post([key(kVK_ANSI_A, "a", .command), key(kVK_Escape, "\u{1b}")])
    let cleared = !layer.hasActiveTextSelection && view.pickingText
    try await post([key(kVK_Escape, "\u{1b}")])
    print(
      "pick-text-live Esc：先清选中 \(cleared) 再退出选字 \(!view.pickingText) 选区还在 \(view.selection == selection)"
    )
    #expect(cleared)
    #expect(!view.pickingText && view.textLayer == nil)
    #expect(view.selection == selection)
  }

  /// 屏上探针的冻结帧：size 那么大的白底（2 倍像素），(120, 300)、(120, 250) 两行 24 pt 的字
  private static func liveImage(size: CGSize) -> CGImage? {
    let context = CGContext(
      data: nil, width: Int(size.width * 2), height: Int(size.height * 2), bitsPerComponent: 8,
      bytesPerRow: 0, space: CGColorSpace(name: CGColorSpace.sRGB)!,
      bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)
    guard let context else { return nil }
    context.scaleBy(x: 2, y: 2)
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(cgContext: context, flipped: false)
    NSColor.white.setFill()
    CGRect(origin: .zero, size: size).fill()
    for (line, y) in [("Copy this line from the mask", 300.0), ("截图里直接拖选文字", 250.0)] {
      NSAttributedString(
        string: line,
        attributes: [.font: NSFont.systemFont(ofSize: 24), .foregroundColor: NSColor.black]
      ).draw(at: CGPoint(x: 120, y: y))
    }
    NSGraphicsContext.restoreGraphicsState()
    return context.makeImage()
  }

  @Test func buttonsFollowModes() throws {
    let h = Harness()
    h.makeSelection()
    let toolbar = try #require(h.toolbar)
    let recognize = try #require(toolbar.button(for: .output(.recognize)))
    #expect((toolbar.button(for: .recognizeMenu) != nil) == LiveText.isSupported)
    #expect((toolbar.button(for: .translateMenu) != nil) == Feature.translate.isOn)
    guard LiveText.isSupported else { return }
    h.view.refreshModes()  // 工具栏是夹具换上临时偏好之前建的
    #expect(recognize.accessibilityLabel() == "识字并拷贝")
    #expect(recognize.toolTip?.hasPrefix("识字并拷贝") == true)
    h.styles.set(true, forKey: Prefs.screenshotPicksText)
    h.view.refreshModes()
    #expect(recognize.accessibilityLabel() == "在图上选字")
    #expect(recognize.toolTip?.hasPrefix("在图上选字") == true)
    // 长图标注里的识字没有 ▾，照旧拷全部
    let longShot = EditorToolbar(mode: .longShot)
    #expect(longShot.button(for: .recognizeMenu) == nil)
    #expect(longShot.button(for: .translateMenu) == nil)
  }

  /// 翻译默认就地翻；▾ 里的「在浮窗里看」只管这一次，交给翻译浮窗。特意选过「在浮窗里看」的（存过 false）一直交给浮窗
  @Test(.enabled(if: Feature.translate.isOn)) func translateStaysInPlaceUnlessAsked() async throws {
    let h = Harness()
    h.view.translateHandler = { _, _ in .init(message: "测试") }
    h.makeSelection()
    try caret(h, .translateMenu)
    #expect(h.menu?.accessibilityLabel() == "翻译的方式")
    let outcome = await h.outcome { h.pick("在浮窗里看") }
    guard case .capture(let capture)? = outcome else {
      Issue.record("没交回截图：\(String(describing: outcome))")
      return
    }
    #expect(capture.action == .translate)

    let again = Harness()
    again.view.translateHandler = { _, _ in .init(message: "测试") }
    again.makeSelection()
    try #require(again.toolbar).onClick(.output(.translate))
    #expect(again.view.translating)
    again.view.cancelTranslation()

    let panel = Harness()
    panel.styles.set(false, forKey: Prefs.translateScreenshotOverlay)
    panel.view.translateHandler = { _, _ in .init(message: "测试") }
    panel.makeSelection()
    let toolbar = try #require(panel.toolbar)
    let handed = await panel.outcome { toolbar.onClick(.output(.translate)) }
    guard case .capture(let shot)? = handed else {
      Issue.record("没交给浮窗：\(String(describing: handed))")
      return
    }
    #expect(shot.action == .translate)
  }

  /// 识字 ▾ 选「拷贝全部文字」：照旧交出识字并拷贝，只管这一次（默认在图上选字）
  @Test(.enabled(if: ImageAnalyzer.isSupported)) func recognizeMenuCopiesAll() async throws {
    let h = Harness()
    h.styles.set(true, forKey: Prefs.screenshotPicksText)
    h.makeSelection()
    try caret(h, .recognizeMenu)
    #expect(h.menu?.accessibilityLabel() == "识字的方式")
    let outcome = await h.outcome { h.pick("拷贝全部文字") }
    guard case .capture(let capture)? = outcome else {
      Issue.record("没交回截图：\(String(describing: outcome))")
      return
    }
    #expect(capture.action == .recognize)
    #expect(h.styles.bool(forKey: Prefs.screenshotPicksText))
    #expect(Prefs.defaults[Prefs.screenshotPicksText] as? Bool == true)

    // 选过「拷贝全部文字」的人：▾ 里是「在图上选字」，也只管这一次
    let all = Harness()
    all.styles.set(false, forKey: Prefs.screenshotPicksText)
    all.makeSelection()
    try caret(all, .recognizeMenu)
    all.pick("在图上选字")
    #expect(all.view.pickingText)
    #expect(!all.styles.bool(forKey: Prefs.screenshotPicksText))
    // 选着字时再按 O 是退出来，不是整段拷走
    all.key(kVK_ANSI_O, "o")
    #expect(!all.view.pickingText)
  }

  /// 认不出字（纯色的选区）：照旧识字并拷贝（扫码、Vision 兜底、岛上说结果）
  @Test(.enabled(if: ImageAnalyzer.isSupported)) func noTextFallsBackToCopyAll() async {
    let h = Harness()
    h.styles.set(true, forKey: Prefs.screenshotPicksText)
    h.makeSelection()
    let result = await outcome(h) {
      h.key(kVK_ANSI_O, "o")
      #expect(h.view.pickingText)
    }
    guard case .capture(let capture)? = result else {
      Issue.record("没交回截图：\(String(describing: result))")
      return
    }
    #expect(capture.action == .recognize)
    #expect(!h.view.pickingText)
  }

  @Test(
    .enabled(if: ImageAnalyzer.isSupported),
    .enabled("系统实况文本认得出样图") { await PinTextTests.liveTextReads() })
  func pickSelectsAndCopies() async throws {
    let h = Harness(image: Self.textDesktop)
    h.styles.set(true, forKey: Prefs.screenshotPicksText)
    h.makeSelection()
    let selection = try #require(h.view.selection)
    h.key(kVK_ANSI_O, "o")
    #expect(h.view.pickingText)
    await wait { h.view.textLayer != nil || !h.view.pickingText }
    let layer = try #require(h.view.textLayer)
    #expect(layer.frame == h.view.pixelAligned(selection))
    #expect(layer.text.contains("Copy"))
    // 选字时手柄藏起、识字钮染强调色、方向键不挪选区
    let handlesHidden = h.view.handleLayers.values.allSatisfy { $0.isHidden }
    #expect(handlesHidden)
    #expect(h.toolbar?.button(for: .output(.recognize))?.contentTintColor == Style.Shot.accent)
    h.arrow(kVK_LeftArrow)
    h.arrow(kVK_RightArrow, flags: .command)
    #expect(h.view.selection == selection)
    // 选区里空白处的按下（字上的归选字层；空白处系统交回遮罩）：只清选中的字，不挪选区
    h.keyEquivalent(kVK_ANSI_A, "a", flags: .command)
    #expect(layer.hasActiveTextSelection)
    let blank = CGPoint(x: 650, y: 230)
    h.view.mouseDown(with: h.event(.leftMouseDown, blank))
    h.view.mouseDragged(with: h.event(.leftMouseDragged, CGPoint(x: 680, y: 260)))
    h.view.mouseUp(with: h.event(.leftMouseUp, CGPoint(x: 680, y: 260)))
    #expect(h.view.selection == selection)
    #expect(!layer.hasActiveTextSelection)
    // 右键：选字的 HUD 菜单，不回到待选
    h.rightClick(CGPoint(x: 500, y: 350))
    #expect(h.menu?.accessibilityLabel() == "选字")
    #expect(h.view.selection == selection)
    h.key(kVK_Escape, "\u{1b}")
    #expect(h.menu == nil)
    // Esc：先清选中的字，再退出选字（手柄回来）
    h.keyEquivalent(kVK_ANSI_A, "a", flags: .command)
    h.key(kVK_Escape, "\u{1b}")
    #expect(h.view.pickingText && !layer.hasActiveTextSelection)
    h.key(kVK_Escape, "\u{1b}")
    #expect(!h.view.pickingText && h.view.textLayer == nil)
    #expect(h.view.selection == selection)
    let handlesBack = h.view.handleLayers.values.contains { !$0.isHidden }
    #expect(handlesBack)
    // 换工具也退出
    h.key(kVK_ANSI_O, "o")
    #expect(h.view.pickingText)
    h.key(kVK_ANSI_1, "1")
    #expect(!h.view.pickingText && h.view.tool == .rectangle)
    h.key(kVK_ANSI_1, "1")

    // 选了一段 ⌘C：交回选中的那段；没选 ↩：交回全部
    h.key(kVK_ANSI_O, "o")
    await wait { h.view.textLayer != nil || !h.view.pickingText }
    let again = try #require(h.view.textLayer)
    let text = again.text
    let copy = try #require(text.range(of: "Copy"))
    again.selectedRanges = [copy]
    let picked = await outcome(h) { h.keyEquivalent(kVK_ANSI_C, "c", flags: .command) }
    guard case .text(let copied, let frame)? = picked else {
      Issue.record("没交回字：\(String(describing: picked))")
      return
    }
    #expect(copied == "Copy")
    #expect(frame.size == selection.size)

    let other = Harness(image: Self.textDesktop)
    other.styles.set(true, forKey: Prefs.screenshotPicksText)
    other.makeSelection()
    other.key(kVK_ANSI_O, "o")
    await wait { other.view.textLayer != nil || !other.view.pickingText }
    let all = await outcome(other) { other.key(kVK_Return, "\r") }
    guard case .text(let whole, _)? = all else {
      Issue.record("没交回字：\(String(describing: all))")
      return
    }
    #expect(whole.contains("Copy this line"))

    // 选字时按 R 切到录屏：选字层收掉（录屏没有它）
    guard Feature.record.isOn else { return }
    let recorder = Harness(image: Self.textDesktop)
    recorder.styles.set(true, forKey: Prefs.screenshotPicksText)
    recorder.makeSelection()
    recorder.key(kVK_ANSI_O, "o")
    await wait { recorder.view.textLayer != nil || !recorder.view.pickingText }
    recorder.key(kVK_ANSI_R, "r")
    #expect(recorder.view.mode == .record)
    #expect(!recorder.view.pickingText && recorder.view.textLayer == nil)
  }
}
