// 「关闭全部钉图」之后岛上「撤销」原样放回、「隐藏 / 显示全部钉图」（2026-12-24 用户：一键快捷键取消所有钉图），
// 右键「隐藏边框和阴影」（2026-12-29 issue #126），A 标注完换成标好的那张（2026-12-30）。
// 钉图摆在屏外、从不 makeKey，偏好写在临时域里，不起真的热键。

import AppKit
import Testing

@testable import KittyTools

@MainActor @Suite(.serialized)
struct PinCloseTests {
  private static let image: CGImage = {
    let context = CGContext(
      data: nil, width: 400, height: 200, bitsPerComponent: 8, bytesPerRow: 0,
      space: CGColorSpace(name: CGColorSpace.sRGB)!,
      bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
    return context.makeImage()!
  }()

  /// 屏外并排叠着的几张
  private func pinned(_ count: Int) -> PinBoard {
    let board = PinBoard()
    for index in 0..<count {
      board.pin(
        Self.image,
        frame: CGRect(x: -20000 + 30 * index, y: -20000, width: 200 + 20 * index, height: 100))
    }
    for panel in board.panels { panel.finishPopIn() }  // 屏外的窗口 display link 不走
    return board
  }

  /// 等淡入淡出走到 done：按轮数等，不按墙钟（全量测试时主线程排得很满，一轮就能过去一分钟）
  private func settle(_ done: () -> Bool = { false }, rounds: Int = 500) async throws {
    for _ in 0..<rounds where !done() { try await Task.sleep(for: .milliseconds(20)) }
  }

  private func shown(_ panel: PinPanel) -> Bool { abs(panel.alphaValue - panel.opacity) < 0.01 }

  /// 关完再撤销：还是那几扇窗口，位置、大小、透明度、谁压着谁都照旧，圆钮收着、长截图让开的样子去掉了
  @Test func undoBringsBackTheSamePins() async throws {
    let board = pinned(3)
    defer { board.closeAll() }
    let panels = board.panels
    let frames = panels.map(\.frame)
    panels[1].opacity = 0.4
    // 点过最早那张：它到了最上面
    panels[0].orderFrontRegardless()
    let closed = board.closeAll()
    #expect(board.panels.isEmpty && !board.isHidden)
    #expect(board.closed === closed && closed.panels.count == 3)
    try await settle { panels.allSatisfy { !$0.isVisible } }
    #expect(panels.allSatisfy { !$0.isVisible })

    board.restore(closed)
    try await settle { panels.allSatisfy(shown) }
    #expect(board.panels == [panels[1], panels[2], panels[0]], "从后到前")
    #expect(panels.map(\.frame) == frames)
    #expect(panels.allSatisfy { $0.isVisible && !$0.ignoresMouseEvents })
    #expect(panels.allSatisfy(shown) && panels.map(\.opacity) == [1, 0.4, 1])
    let front = try #require(NSWindow.windowNumbers(options: .allSpaces)).map(\.intValue)
    let ours = front.filter { number in panels.contains { $0.windowNumber == number } }
    #expect(ours == [panels[0], panels[2], panels[1]].map(\.windowNumber), "从前到后")
    for panel in panels {
      let view = try #require(panel.contentView)
      #expect(view.layer?.animation(forKey: "close") == nil)
      let shown = view.subviews.filter { !($0 is HUDBar) && !$0.isHidden }
      #expect(shown.isEmpty)
    }
  }

  /// 淡出还没走完就按了撤销：那次淡出收尾时不把刚放回的又收掉
  @Test func undoWhileStillFading() async throws {
    let board = pinned(1)
    defer { board.closeAll() }
    let panel = board.panels[0]
    board.restore(board.closeAll())
    try await settle { shown(panel) }
    try await settle(rounds: 25)  // 那次淡出的收尾可能晚一点到
    #expect(panel.isVisible && shown(panel) && board.panels == [panel])
  }

  /// 藏着时关掉、长截图让开时关掉：撤销都露出来、照原来的透明度、接鼠标；这时又钉了别的也留着
  @Test func undoFromHiddenOrSuspended() async throws {
    let board = pinned(2)
    defer { board.closeAll() }
    let panels = board.panels
    panels[0].suspend()
    board.toggleHidden()
    #expect(board.isHidden && panels.allSatisfy { !$0.isVisible })
    let closed = board.closeAll()
    #expect(!board.isHidden && closed.panels.count == 2)
    board.pin(Self.image, frame: CGRect(x: -20000, y: -19000, width: 200, height: 100))
    board.restore(closed)
    try await settle { panels.allSatisfy(shown) }
    #expect(board.panels.count == 3 && board.panels.allSatisfy(\.isVisible))
    #expect(!panels[0].isSuspended && !panels[0].ignoresMouseEvents)
    #expect(panels.allSatisfy(shown))
  }

  /// 按 A 标注：标好的换到这张钉图上，左上角、缩放、阴影不变，原图和标注留着能接着改；裁过的按新的大小
  @Test func annotatingSwapsTheImage() throws {
    let board = pinned(1)
    defer { board.closeAll() }
    let panel = board.panels[0]
    var opened: [PinPanel] = []
    board.annotate = { opened.append($0) }
    let view = try #require(panel.contentView)
    let event = try #require(
      NSEvent.keyEvent(
        with: .keyDown, location: .zero, modifierFlags: [], timestamp: 0, windowNumber: 0,
        context: nil, characters: "a", charactersIgnoringModifiers: "a", isARepeat: false,
        keyCode: 0))
    view.keyDown(with: event)
    #expect(opened == [panel] && panel.annotations.isEmpty && panel.scale == 2)
    #expect(panel.original === Self.image)

    // 放大到两倍再换
    panel.setFrame(CGRect(x: -20000, y: -20000, width: 400, height: 200), display: false)
    let mark = Annotation(
      shape: .rectangle(CGRect(x: 10, y: 10, width: 40, height: 20)),
      style: Annotation.Style())
    let marked = try #require(Self.image.copy())
    panel.show(marked, original: Self.image, annotations: [mark], cropped: false)
    #expect(panel.frame == CGRect(x: -20000, y: -20000, width: 400, height: 200))
    #expect(panel.hasShadow && panel.annotations == [mark] && panel.original === Self.image)
    view.updateLayer()
    #expect((view.layer?.contents as AnyObject?) === marked)

    // 裁掉右半边：左上角不动，还是两倍
    let half = try #require(Self.image.cropping(to: CGRect(x: 0, y: 0, width: 200, height: 100)))
    panel.show(half, original: half, annotations: [], cropped: true)
    #expect(panel.frame == CGRect(x: -20000, y: -19900, width: 200, height: 100))
    #expect(panel.scale == 2)
  }

  /// 「隐藏边框和阴影」：所有钉图一起变、记进偏好、新钉的也照这样；藏起全部再露出、关闭后撤销，阴影不自己冒回来；
  /// 指针停在上面时描一圈细边；带阴影的窗口截图没有这一项
  @Test func hidingTheFrame() async throws {
    let suite = TestDefaults.name("kitty-test-pins")
    defer { TestDefaults.remove(suite) }
    let defaults = try #require(UserDefaults(suiteName: suite))
    let board = PinBoard()
    board.defaults = defaults
    defer { board.closeAll() }
    func pin(_ index: Int, window: Bool = false) -> PinPanel {
      board.pin(
        Self.image, frame: CGRect(x: -20000 + 30 * index, y: -20000, width: 200, height: 100),
        window: window)
      board.panels.last?.finishPopIn()
      return board.panels.last!
    }
    func item(_ panel: PinPanel) throws -> NSMenuItem? {
      let event = try #require(
        NSEvent.mouseEvent(
          with: .rightMouseDown, location: .zero, modifierFlags: [], timestamp: 0, windowNumber: 0,
          context: nil, eventNumber: 0, clickCount: 1, pressure: 1))
      return panel.contentView?.menu(for: event)?.items.first { $0.title.hasSuffix("边框和阴影") }
    }
    func toggle(_ panel: PinPanel) throws {
      let item = try #require(try item(panel))
      NSApp.sendAction(try #require(item.action), to: item.target, from: item)
    }
    /// 有没有描边
    func framed(_ panel: PinPanel) -> Bool {
      panel.contentView?.updateLayer()
      return (panel.contentView?.layer?.borderWidth ?? 0) > 0
    }

    let (first, second, shaped) = (pin(0), pin(1), pin(2, window: true))
    #expect(first.hasShadow && framed(first) && !shaped.hasShadow)
    #expect(try item(first)?.title == "隐藏边框和阴影" && item(shaped) == nil)

    try toggle(first)
    #expect(defaults.bool(forKey: Prefs.pinHidesFrame))
    #expect(!first.hasShadow && !second.hasShadow && !framed(first) && !framed(second))
    #expect(try item(second)?.title == "显示边框和阴影")
    let third = pin(3)
    #expect(!third.hasShadow && !framed(third), "新钉的也没有")

    // 藏起全部再露出、关闭后撤销：还是没有
    board.toggleHidden()
    board.toggleHidden()
    #expect(!first.hasShadow && !framed(first))
    board.restore(board.closeAll())
    try await settle { shown(first) }
    #expect(!first.hasShadow && !framed(first))

    // 指针停在上面描上边，移开又没有
    let entered = try #require(
      NSEvent.enterExitEvent(
        with: .mouseEntered, location: .zero, modifierFlags: [], timestamp: 0, windowNumber: 0,
        context: nil, eventNumber: 0, trackingNumber: 0, userData: nil))
    first.contentView?.mouseEntered(with: entered)
    #expect(framed(first) && !first.hasShadow)
    let exited = try #require(
      NSEvent.enterExitEvent(
        with: .mouseExited, location: .zero, modifierFlags: [], timestamp: 0, windowNumber: 0,
        context: nil, eventNumber: 0, trackingNumber: 0, userData: nil))
    first.contentView?.mouseExited(with: exited)
    #expect(!framed(first))

    // 关着的时候换回来了：撤销放回的也跟着
    let closed = board.closeAll()
    defaults.set(false, forKey: Prefs.pinHidesFrame)
    board.restore(closed)
    try await settle { shown(first) }
    #expect(first.hasShadow && framed(first) && !shaped.hasShadow)
  }

  /// 没有钉图时按隐藏不会记成「藏着」；岛上的按钮放掉之后，关掉的那一批跟着放掉
  @Test func emptyBoardAndRelease() async throws {
    let board = PinBoard()
    board.toggleHidden()
    #expect(!board.isHidden)
    var closed: PinBoard.Closed? = board.closeAll()
    #expect(closed != nil && board.closed === closed)
    closed = nil
    #expect(board.closed == nil)
  }
}
