// 拖着钉图、拖完之后还缩不缩放，拖边 / 拖角改大小的屏上探针（按需，约 30 秒；2026-12-24 用户反馈「鼠标移动钉图不能缩放」）。
// **跑之前先问用户、手离开鼠标**：真的钉图摆在主屏中间，发合成的鼠标按下 / 拖动 / 滚轮 / 抬起（真的光标会跟着走，跑完放回原处）。
// 要测试宿主有「辅助功能」授权。TEST_RUNNER_KITTY_LIVE_PIN_DRAG=1（或只跑哪几个场景）
// -only-testing:'KittyToolsTests/PinDragLiveTests/dragAndZoom()'，结果 grep「pin-drag」。
// 拖动由系统接管（performDrag），屏外、只喂 NSEvent 的单测走不到那一段，只能这样看。
// 边上的光标另有一条 cursorInBackground()：TEST_RUNNER_KITTY_LIVE_PIN_CURSOR=<目录>，约 6 秒，要「屏幕录制」授权；别的 App 在前台、
// 钉图没点过时，把指针依次停在右边、右下角、中间、图外，再停回边上关掉钉图，各拍一张只有钉图和光标的图（看完删）。
// 换光标靠窗口服务器的私有属性，每个 macOS 大版本跑一遍。
// 合成事件从单独的线程发：万一拖动把主线程卡在跟踪循环里，鼠标键照样会抬起来。

import AppKit
import ScreenCaptureKit
import Testing
import VisionKit

@testable import KittyTools

@MainActor @Suite(.serialized)
struct PinDragLiveTests {
  nonisolated private static let live =
    ProcessInfo.processInfo.environment["KITTY_LIVE_PIN_DRAG"] != nil

  /// 一步：做什么、做完等多久（毫秒）
  nonisolated enum Step: Sendable {
    case down, up
    /// 之后的鼠标事件都按着 ⌥
    case option
    /// 挪到离起点多远（屏幕点，y 向下）
    case move(CGFloat, CGFloat)
    /// 普通滚轮几行
    case wheel(Int32)
    /// 鼠标工具换出来的：带手势阶段的像素（阶段、像素）
    case phased(Int64, Int64)
    case wait(UInt32)
  }

  /// 在自己的线程上按顺序发；origin 是 CG 坐标（左上原点）
  nonisolated private static func post(_ steps: [Step], from origin: CGPoint) async {
    await withCheckedContinuation { (done: CheckedContinuation<Void, Never>) in
      let thread = Thread {
        var (point, held, option) = (origin, false, false)
        func mouse(_ type: CGEventType) {
          let event = CGEvent(
            mouseEventSource: CGEventSource(stateID: .hidSystemState), mouseType: type,
            mouseCursorPosition: point, mouseButton: .left)
          event?.setIntegerValueField(.mouseEventClickState, value: 1)
          // 不按着时也写明：带过 ⌥ 的事件会让系统一直当它按着，后面的场景（和用户自己的点按）都成了 ⌥ 点
          event?.flags = option ? .maskAlternate : []
          event?.post(tap: .cghidEventTap)
        }
        for step in steps {
          switch step {
          case .option: option = true
          case .down:
            held = true
            mouse(.leftMouseDown)
          case .up:
            held = false
            mouse(.leftMouseUp)
          case .move(let dx, let dy):
            point = CGPoint(x: origin.x + dx, y: origin.y + dy)
            mouse(held ? .leftMouseDragged : .mouseMoved)
          case .wheel(let lines):
            CGEvent(
              scrollWheelEvent2Source: nil, units: .line, wheelCount: 1, wheel1: lines, wheel2: 0,
              wheel3: 0)?.post(tap: .cghidEventTap)
          case .phased(let phase, let points):
            PinDragLiveTests.phased(phase, points: points)?.post(tap: .cgSessionEventTap)
          case .wait(let milliseconds):
            usleep(milliseconds * 1000)
          }
          usleep(16_000)
        }
        if held { mouse(.leftMouseUp) }
        if option {
          usleep(300_000)
          option = false
          mouse(.mouseMoved)
        }
        done.resume()
      }
      thread.start()
    }
  }

  /// 鼠标工具「模拟触控板」时发的滚动：从空事件一个个字段写出来的，没有发送设备（字段 87 是 0）
  nonisolated static func phased(_ phase: Int64, points: Int64) -> CGEvent? {
    let event = CGEvent(source: nil)
    event?.type = .scrollWheel
    event?.setIntegerValueField(.scrollWheelEventIsContinuous, value: 1)
    event?.setIntegerValueField(.scrollWheelEventDeltaAxis1, value: points / 10)
    event?.setIntegerValueField(.scrollWheelEventPointDeltaAxis1, value: points)
    event?.setDoubleValueField(.scrollWheelEventFixedPtDeltaAxis1, value: Double(points) / 10)
    event?.setIntegerValueField(.scrollWheelEventScrollPhase, value: phase)
    return event
  }

  // 放在 dragAndZoom 前面：那一条会点钉图，点过之后本 App 就不算后台了
  nonisolated private static let cursorShots =
    ProcessInfo.processInfo.environment["KITTY_LIVE_PIN_CURSOR"]

  @Test(.enabled(if: cursorShots != nil)) func cursorInBackground() async throws {
    try #require(Permissions.isAccessibilityTrusted, "测试宿主没有「辅助功能」授权")
    try #require(Permissions.isScreenRecordingAllowed, "测试宿主没有「屏幕录制」授权")
    let folder = URL(filePath: try #require(Self.cursorShots))
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    let screen = try #require(NSScreen.screens.first)
    let home = NSEvent.mouseLocation
    func flip(_ point: CGPoint) -> CGPoint { CGPoint(x: point.x, y: screen.frame.maxY - point.y) }
    defer { CGWarpMouseCursorPosition(flip(home)) }

    let start = CGRect(
      x: screen.visibleFrame.midX - 210, y: screen.visibleFrame.midY - 60, width: 420, height: 120)
    let board = PinBoard()
    board.pin(PinTextTests.image, frame: start)
    defer { board.closeAll() }
    let panel = try #require(board.panels.first)
    let center = flip(CGPoint(x: start.midX + 40, y: start.midY))
    let edge = CGPoint(x: 166, y: 0)

    func shoot(_ name: String) async throws {
      let content = try await SCShareableContent.excludingDesktopWindows(
        true, onScreenWindowsOnly: true)
      let display = try #require(content.displays.first { $0.displayID == CGMainDisplayID() })
      let configuration = SCStreamConfiguration()
      let area = start.insetBy(dx: -40, dy: -10)
      configuration.sourceRect = CGRect(
        origin: flip(CGPoint(x: area.minX, y: area.maxY)), size: area.size)
      (configuration.width, configuration.height) = (Int(area.width) * 2, Int(area.height) * 2)
      configuration.showsCursor = true
      let shot = try await SCScreenshotManager.captureImage(
        contentFilter: SCContentFilter(
          display: display,
          including: content.windows.filter { $0.windowID == CGWindowID(panel.windowNumber) }),
        configuration: configuration)
      try NSBitmapImageRep(cgImage: shot).representation(using: .png, properties: [:])?.write(
        to: folder.appending(path: "\(name).png"))
      print("pin-cursor \(name) key=\(panel.isKeyWindow) active=\(NSApp.isActive)")
    }
    /// 从中间走过去停住
    func rest(at spot: CGPoint) async {
      await Self.post(
        (0...10).map { .move(spot.x * CGFloat($0) / 10, spot.y * CGFloat($0) / 10) }
          + [.wait(300)], from: center)
    }
    await rest(at: .zero)
    try await Task.sleep(for: .milliseconds(500))
    await rest(at: edge)
    try await shoot("1-右边")
    await rest(at: CGPoint(x: 162, y: 54))
    try await shoot("2-右下角")
    await rest(at: .zero)
    try await shoot("3-回到中间")
    await rest(at: CGPoint(x: 195, y: 0))
    try await shoot("4-移到图外")
    await rest(at: edge)
    board.closeAll()
    try await Task.sleep(for: .milliseconds(400))
    try await shoot("5-停在边上时关掉")
  }

  @Test(.enabled(if: live)) func dragAndZoom() async throws {
    try #require(Permissions.isAccessibilityTrusted, "测试宿主没有「辅助功能」授权")
    let screen = try #require(NSScreen.screens.first)
    let home = NSEvent.mouseLocation
    func flip(_ point: CGPoint) -> CGPoint { CGPoint(x: point.x, y: screen.frame.maxY - point.y) }
    defer { CGWarpMouseCursorPosition(flip(home)) }

    let context = try #require(
      CGContext(
        data: nil, width: 600, height: 400, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
    context.setFillColor(CGColor(red: 0.95, green: 0.75, blue: 0.8, alpha: 1))
    context.fill(CGRect(x: 0, y: 0, width: 600, height: 400))
    let image = try #require(context.makeImage())
    let start = CGRect(
      x: screen.visibleFrame.midX - 150, y: screen.visibleFrame.midY - 100, width: 300, height: 200)

    let began = CACurrentMediaTime()
    func log(_ text: String) {
      print("pin-drag \(String(format: "%6.3f", CACurrentMediaTime() - began)) \(text)")
    }
    func text(_ rect: CGRect) -> String {
      "(\(Int(rect.minX)), \(Int(rect.minY)), \(Int(rect.width)) × \(Int(rect.height)))"
    }

    // 测试宿主不走 AppDelegate 的启动：「钉图上的字可以直接选」的默认值自己注册（只写注册域，不落盘）
    Prefs.registerDefaults()
    let words = CGRect(
      x: screen.visibleFrame.midX - 210, y: screen.visibleFrame.midY - 60, width: 420, height: 120)

    // 值给几个场景名里的字（逗号隔开）就只跑这几个，1 = 全跑
    let only = (ProcessInfo.processInfo.environment["KITTY_LIVE_PIN_DRAG"] ?? "1")
      .split(separator: ",").map(String.init).filter { $0 != "1" }
    func scenario(
      _ name: String, _ steps: [Step], from offset: CGPoint = .zero, text hasText: Bool = false,
      shadowed: Bool = false
    ) async throws {
      guard only.isEmpty || only.contains(where: name.contains) else { return }
      let board = PinBoard()
      let start = hasText ? words : start
      board.pin(hasText ? PinTextTests.image : image, frame: start, window: shadowed)
      defer { board.closeAll() }
      let panel = try #require(board.panels.first)
      let view = try #require(panel.contentView)
      let controls = try #require(view.subviews.first { !($0 is HUDBar) })
      log("== \(name)")
      let monitor = NSEvent.addLocalMonitorForEvents(
        matching: [
          .leftMouseDown, .leftMouseUp, .leftMouseDragged, .scrollWheel, .mouseEntered,
          .mouseExited,
        ]
      ) { event in
        MainActor.assumeIsolated {
          var line = "\(event.type.rawValue)"
          switch event.type {
          case .leftMouseDown: line = "down"
          case .leftMouseUp: line = "up"
          case .leftMouseDragged: line = "dragged"
          case .mouseEntered: line = "entered"
          case .mouseExited: line = "exited"
          case .scrollWheel:
            let sender =
              ScrollTap.senderField.flatMap { event.cgEvent?.getIntegerValueField($0) } ?? -1
            line =
              "scroll dy=\(event.scrollingDeltaY) phase=\(event.phase.rawValue) sender=\(sender)"
          default: break
          }
          log(
            "  \(line) win=\(event.windowNumber == panel.windowNumber) frame=\(text(panel.frame))")
        }
        return event
      }
      defer { monitor.map(NSEvent.removeMonitor) }
      func state(_ label: String) {
        let mouse = NSEvent.mouseLocation
        let server =
          (CGWindowListCopyWindowInfo(.optionIncludingWindow, CGWindowID(panel.windowNumber))
          as? [[String: Any]])?.first?[kCGWindowBounds as String] ?? "?"
        log(
          "  [\(label)] frame=\(text(panel.frame)) 指针离左上 (\(Int(mouse.x - panel.frame.minX)), \(Int(panel.frame.maxY - mouse.y))) 圆钮=\(!controls.isHidden) key=\(panel.isKeyWindow) server=\(server)"
            .replacingOccurrences(of: "\n", with: ""))
      }
      let origin = flip(CGPoint(x: start.midX + offset.x, y: start.midY + offset.y))
      await Self.post(
        [.move(-2, 0), .wait(50), .move(-1, 0), .wait(50), .move(0, 0), .wait(600)], from: origin)
      if hasText {
        // 停上来才认字，认完选字层才挂上
        for _ in 0..<40 where !view.subviews.contains(where: { $0 is ImageAnalysisOverlayView }) {
          try await Task.sleep(for: .milliseconds(100))
        }
        log("  选字层=\(view.subviews.contains { $0 is ImageAnalysisOverlayView })")
      }
      state("停上来")
      await Self.post(steps, from: origin)
      state("刚做完")
      try await Task.sleep(for: .milliseconds(300))
      state("0.3 秒后")
    }

    let drag = (1...12).map { Step.move(CGFloat($0) * 10, CGFloat($0) * 5) }
    let wheel = [Step](repeating: .wheel(1), count: 3)
    let blank = CGPoint(x: 150, y: 0)
    try await scenario("只拨滚轮", wheel)
    try await scenario("拖完抬起，再拨滚轮", [.down] + drag + [.up, .wait(200)] + wheel)
    try await scenario("甩一下抬起，不动鼠标就拨", [.down, .move(150, 60), .move(300, 120), .up] + wheel)
    try await scenario(
      "按着不动拨滚轮，再接着拖",
      [.down] + drag + [.wait(100)] + wheel + [.wait(200)]
        + (13...20).map { .move(CGFloat($0) * 10, CGFloat($0) * 5) } + [.up])
    try await scenario(
      "边拖边拨", [.down] + drag.flatMap { [$0, .wheel(1)] } + [.up])
    try await scenario(
      "拖过屏幕顶上再拨",
      [.down] + (1...12).map { .move(0, CGFloat($0) * -screen.frame.height / 24) } + [.wait(200)]
        + wheel + [.wait(200), .up], from: CGPoint(x: 0, y: -40))
    try await scenario("按住不拖就拨滚轮", [.down, .wait(100)] + wheel + [.up])
    try await scenario(
      "带阶段的滚轮", [.phased(1, 20), .phased(2, 40), .phased(2, 40), .phased(4, 0)])
    try await scenario("改大小：拖右边", [.down] + drag + [.up], from: CGPoint(x: 147, y: 0))
    try await scenario("改大小：拖右下角", [.down] + drag + [.up], from: CGPoint(x: 145, y: -95))
    try await scenario(
      "改大小：左上角往里拖过头（停在最小），再拖出来",
      [.down] + (1...20).map { .move(CGFloat($0) * 20, CGFloat($0) * 14) } + [.wait(100)]
        + (1...10).map { .move(400 - CGFloat($0) * 45, 280 - CGFloat($0) * 31) } + [.up],
      from: CGPoint(x: -145, y: 95))
    try await scenario(
      "改大小：拖着右边拨滚轮", [.down] + drag.flatMap { [$0, .wheel(1)] } + [.up],
      from: CGPoint(x: 147, y: 0))
    try await scenario(
      "改大小：带阴影的窗口截图，拖图的右边", [.down] + drag + [.up], from: CGPoint(x: 100, y: 17),
      shadowed: true)
    try await scenario(
      "改大小：有字的钉图，拖右边", [.down] + drag + [.up], from: CGPoint(x: 207, y: 0), text: true)
    try await scenario(
      "有字的钉图，空白处边拖边拨，抬起再拨",
      [.down] + drag.flatMap { [$0, .wheel(1)] } + [.up, .wait(200)] + wheel,
      from: blank, text: true)
    try await scenario(
      "有字的钉图，空白处按住不拖就拨", [.down, .wait(100)] + wheel + [.up], from: blank, text: true)
    try await scenario(
      "有字的钉图，字上拖（选字，不挪）", [.down] + drag + [.up], from: CGPoint(x: -150, y: 24), text: true)
    try await scenario(
      "有字的钉图，按着 ⌥ 在字上拖（挪）", [.option, .down] + drag + [.up], from: CGPoint(x: -150, y: 24),
      text: true)
    try await scenario(
      "改大小：按着 ⌥ 从边上拖（挪）", [.option, .down] + drag + [.up], from: CGPoint(x: 147, y: 0))
  }
}
