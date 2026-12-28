// 按下 / 悬停的底要还原（用户 2026-12-27：设置 › 快捷键的分段里，选中的蓝块旁边一整块深灰）：
// - 分段选择器按着的那一段系统画成深灰（macOS 27.3 实测），放开后等这一轮重画才换成强调色；`Binding.nextFrame` 让选中的那段
//   先画出来、内容下一帧再换；
// - `HoverTracker` 在窗口收起时补一个「移出」。
// 都在屏幕外的窗口里，事件直接交给那扇窗口，不碰系统的鼠标。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

struct SegmentedPressTests {
  // 要 async：同步的测试占着主队列，`nextFrame` 里的 Task 跑不起来
  /// 内容换掉的那一刻，控件的图层（= 屏上看到的）已经不是按着的样子了
  @Test func selectionIsDrawnBeforeTheContentChanges() async throws {
    let model = Model()
    let window = Self.window(Tabs(model: model))
    defer { window.orderOut(nil) }
    let control = try #require(Self.laidOut(NSSegmentedControl.self, in: window))
    let idle = try #require(try Self.settled(control))
    let frame = control.convert(control.bounds, to: nil)
    let last = NSPoint(x: frame.maxX - frame.width / 8, y: frame.midY)

    // 按着、看样子、松开之间不 await：按着时别的测试发的按下可能不算数（见 send）
    try Self.send(.leftMouseDown, at: last, to: window)
    let pressed = try #require(try Self.settled(control, after: idle), "按下去样子没变")

    var atChange: Data?
    model.changed = { atChange = try? Self.pixels(control) }
    try Self.send(.leftMouseUp, at: last, to: window)
    #expect(control.selectedSegment == 3)
    for _ in 0..<200 where atChange == nil { try await Task.sleep(for: .milliseconds(10)) }
    #expect(model.kind == 3)
    #expect(try #require(atChange) != pressed)
  }

  /// orderOut 不发「移出」：窗口收起时自己补一个，再露出来不替它报「移入」
  @Test func hoverEndsWhenTheWindowHides() throws {
    var reports: [Bool] = []
    let window = Self.window(Color.clear.background { HoverTracker { reports.append($0) } })
    defer { window.orderOut(nil) }
    let tracker = try #require(Self.laidOut(HoverTracker.TrackingView.self, in: window))
    tracker.mouseEntered(with: try Self.event(.mouseMoved, at: .zero, in: window))
    #expect(reports == [true])
    window.orderOut(nil)
    // 屏幕外的窗口本来就算「看不见」，系统不发这一声：替它发
    let changed = NSWindow.didChangeOcclusionStateNotification
    NotificationCenter.default.post(name: changed, object: window)
    #expect(reports.last == false)
    let count = reports.count
    window.orderFront(nil)
    NotificationCenter.default.post(name: changed, object: window)
    #expect(reports.count == count)
  }

  // MARK: - 屏幕外的窗口

  @Observable final class Model {
    var kind = 0 { didSet { changed() } }
    @ObservationIgnored var changed: () -> Void = {}
  }

  private struct Tabs: View {
    @Bindable var model: Model

    var body: some View {
      VStack {
        Picker(selection: $model.kind.nextFrame) {
          ForEach(0..<4, id: \.self) { Text(verbatim: "Tab \($0)").tag($0) }
        } label: {
          Text(verbatim: "Tabs")
        }
        .accentSegmented()
        .labelsHidden()
        Text(verbatim: "\(model.kind)")
      }
      .padding()
    }
  }

  /// 控件画成前台的样子（自称 key），不激活、不抢键盘
  private final class KeyLookingWindow: NSWindow {
    override var isKeyWindow: Bool { true }
    override var isMainWindow: Bool { true }
  }

  private static func window(_ view: some View) -> NSWindow {
    let window = KeyLookingWindow(
      contentRect: NSRect(x: -20000, y: -20000, width: 400, height: 100),
      styleMask: [.borderless], backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    window.contentView = NSHostingView(rootView: view.frame(width: 400, height: 100))
    window.orderFront(nil)
    return window
  }

  private static func first<Found: NSView>(_ type: Found.Type, in view: NSView) -> Found? {
    if let found = view as? Found { return found }
    return view.subviews.firstNonNil { first(type, in: $0) }
  }

  // 下面两个转事件循环等，不 await（别的测试插不进来）；上限按轮数算，一轮至少 10 ms：机器忙时一轮能很久，按钟点会误判

  /// 等到那个视图排好版
  private static func laidOut<Found: NSView>(_ type: Found.Type, in window: NSWindow) -> Found? {
    for _ in 0..<500 {
      if let found = window.contentView.flatMap({ first(type, in: $0) }), !found.bounds.isEmpty {
        return found
      }
      RunLoop.main.run(until: .now + 0.01)
    }
    return nil
  }

  /// 等到画出来的样子和 `old` 不一样、并且连着 10 轮没再变（动画走完了）；一直没有给 nil
  private static func settled(_ view: NSView, after old: Data? = nil) throws -> Data? {
    var last = try pixels(view)
    var steady = 0
    for _ in 0..<500 {
      RunLoop.main.run(until: .now + 0.01)
      let now = try pixels(view)
      steady = now == last ? steady + 1 : 0
      last = now
      if steady >= 10, now != old, now.contains(where: { $0 != 0 }) { return now }
    }
    return nil
  }

  private static func event(_ type: NSEvent.EventType, at point: NSPoint, in window: NSWindow)
    throws -> NSEvent
  {
    try #require(
      NSEvent.mouseEvent(
        with: type, location: point, modifierFlags: [],
        timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: window.windowNumber,
        context: nil, eventNumber: 1, clickCount: 1, pressure: 1))
  }

  /// 先变成 `NSApp.currentEvent` 再投，同 RowPressTests：本进程别的窗口上有一下按着没松时，直接投的按下整个不算数
  /// （27.3 实测，取过一次事件就又算数）——全量里别的测试按着时会让出主线程，这边正好插进去
  private static func send(_ type: NSEvent.EventType, at point: NSPoint, to window: NSWindow) throws
  {
    let event = try event(type, at: point, in: window)
    try makeCurrent(event) { $0.type == type && $0.windowNumber == window.windowNumber }
    window.sendEvent(event)
  }

  /// 图层里已经提交的样子：不触发重画
  private static func pixels(_ view: NSView) throws -> Data {
    let (width, height) = (Int(view.bounds.width), Int(view.bounds.height))
    let space = try #require(CGColorSpace(name: CGColorSpace.sRGB))
    let context = try #require(
      CGContext(
        data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: width * 4,
        space: space, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    try #require(view.layer).render(in: context)
    return Data(bytes: try #require(context.data), count: width * 4 * height)
  }
}
