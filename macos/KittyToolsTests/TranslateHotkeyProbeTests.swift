import AppKit
import SwiftUI
import Testing

@testable import KittyTools

// 快捷键叫出翻译浮窗各段要多久（issue #81，2026-12-09；按需开，平时不跑）。要单独跑：一个新进程里第一次的数才算数。
//   TEST_RUNNER_KITTY_TRANSLATE_HOTKEY_PROBE=1 xcodebuild … test SWIFT_OPTIMIZATION_LEVEL=-O \
//     -only-testing:'KittyToolsTests/TranslateHotkeyProbeTests/measure()'
// 另加 TEST_RUNNER_KITTY_TRANSLATE_HOTKEY_PREWARM=1：浮窗建好后先屏外预排（OverlayPanel.prewarm），闲 1 秒再量第一次呼出。
// 另加 TEST_RUNNER_KITTY_TRANSLATE_HOTKEY_ONSCREEN=1：面板摆在主屏右上角（透明度 0.05），系统真的画图层。
// 结果 grep「hotkey-probe」。量的都是主线程，面板默认摆在屏外、不当 key（不抢键盘）、不联网（服务的流换成假的）、偏好用临时域。
// 真 App 里第一次按快捷键之前，启动器、剪贴板面板已经预排过，SwiftUI 的一次性开销付过了：这里先摆一块热身面板。
// 另外两段：
//   - axRead()：AX 读当前前台 App 的选中文字要多久（只记时间和读没读到，不记字；要 Dev 版有辅助功能授权）
//   - copyWait()：⌘C 兜底在剪贴板一直不变时（没选中字、前台 App 不理 ⌘C）白等多久（不发 ⌘C，只跑那个等的循环）
struct TranslateHotkeyProbeTests {
  nonisolated static let enabled =
    ProcessInfo.processInfo.environment["KITTY_TRANSLATE_HOTKEY_PROBE"] != nil
  nonisolated static let prewarms =
    ProcessInfo.processInfo.environment["KITTY_TRANSLATE_HOTKEY_PREWARM"] != nil
  /// 屏上：面板摆在主屏右上角（透明度 0.05、不接鼠标、不当 key，同 MemoryProbeTests），系统真的画图层
  nonisolated static let onscreen =
    ProcessInfo.processInfo.environment["KITTY_TRANSLATE_HOTKEY_ONSCREEN"] == "1"

  nonisolated static func log(_ line: String) { print("hotkey-probe \(line)") }

  @Test(.enabled(if: enabled)) func measure() async throws {
    let failure: String? = await withCheckedContinuation { continuation in
      RunLoop.main.perform {
        MainActor.assumeIsolated {
          do {
            try autoreleasepool { try Probe().run() }
            continuation.resume(returning: nil)
          } catch {
            continuation.resume(returning: "\(error)")
          }
        }
      }
    }
    #expect(failure == nil)
  }

  @Test(.enabled(if: enabled)) func axRead() async {
    guard Permissions.isAccessibilityTrusted else { return Self.log("ax: 没有辅助功能授权，跳过") }
    var lines: [String] = []
    for _ in 0..<5 {
      let start = CACurrentMediaTime()
      let outcome = await SelectionReader.accessibilitySelection()
      let label =
        switch outcome {
        case .text: "读到"
        case .web: "网页里读到"
        case .empty: "输入框里没选中"
        case .unknown: "没读到"
        }
      lines.append(String(format: "%.1f ms（%@）", (CACurrentMediaTime() - start) * 1000, label))
    }
    let front = NSWorkspace.shared.frontmostApplication?.bundleIdentifier ?? "?"
    Self.log("ax: 前台 \(front)，AX 读选区 5 次：" + lines.joined(separator: " / "))
  }

  /// SelectionReader.copySelection 的等法照抄（剪贴板一直没变）：40 轮、每轮睡 12 ms
  @Test(.enabled(if: enabled)) func copyWait() async {
    var times: [Double] = []
    for _ in 0..<3 {
      let start = CACurrentMediaTime()
      for _ in 0..<40 { try? await Task.sleep(for: .milliseconds(12)) }
      times.append((CACurrentMediaTime() - start) * 1000)
    }
    Self.log(
      "copy: 剪贴板一直不变时白等 " + times.map { String(format: "%.0f ms", $0) }.joined(separator: " / "))
  }
}

@MainActor private final class Probe {
  private let suite = TestDefaults.name("kitty-hotkey-probe")

  private func spin(_ seconds: Double) {
    autoreleasepool { RunLoop.main.run(until: .now.addingTimeInterval(seconds)) }
  }

  private func ms(since start: CFTimeInterval) -> Double { (CACurrentMediaTime() - start) * 1000 }

  /// 摆到屏外、露出来（不当 key），排完画完提交：真 App present 之后到第一帧上屏、主线程回到跑环之前做的那些
  private func show(_ panel: OverlayPanel) -> Double {
    let start = CACurrentMediaTime()
    if TranslateHotkeyProbeTests.onscreen {
      let visible = NSScreen.main?.visibleFrame ?? .zero
      panel.alphaValue = 0.05
      panel.ignoresMouseEvents = true
      panel.setFrameTopLeftPoint(
        NSPoint(x: visible.maxX - panel.frame.width - 8, y: visible.maxY - 8))
      panel.orderFrontRegardless()
    } else {
      panel.setFrameOrigin(NSPoint(x: -20000, y: -20000))
      panel.present(makingKey: false, keepsPlace: true)
    }
    panel.contentView?.layoutSubtreeIfNeeded()
    panel.displayIfNeeded()
    CATransaction.flush()
    return ms(since: start)
  }

  private func makePanel(_ coordinator: TranslateCoordinator, prefs: UserDefaults) -> OverlayPanel {
    weak var created: OverlayPanel?
    let panel = OverlayPanel(
      size: NSSize(width: TranslatePanelView.defaultWidth, height: 560),
      minSize: NSSize(width: 360, height: 200), autoHide: .resignKey, isPinned: { true },
      content: TranslatePanelView(
        coordinator: coordinator, speaker: Speaker(),
        resize: { height, mustFit in
          let height = TranslatePanelView.panelHeight(height, mustFit: mustFit, visible: 900)
          created?.setContentHeight(height, animated: false)
        }
      ).defaultAppStorage(prefs))
    created = panel
    return panel
  }

  func run() throws {
    guard let prefs = UserDefaults(suiteName: suite) else { throw CocoaError(.featureUnsupported) }
    defer { TestDefaults.remove(suite) }
    let log = TranslateHotkeyProbeTests.log
    log(
      "\n## \(Date.now.formatted(date: .numeric, time: .standard))（\(TranslateHotkeyProbeTests.onscreen ? "屏上" : "屏外")"
        + "\(TranslateHotkeyProbeTests.prewarms ? "，预排" : "")）")

    // 热身：真 App 里启动器、剪贴板面板已经预排过
    let warm = OverlayPanel(
      size: NSSize(width: 400, height: 300), autoHide: .clickOutside, isPinned: { true },
      content: Text("热身").frame(maxWidth: .infinity, maxHeight: .infinity))
    log(String(format: "热身面板：建 + 首帧 %.1f ms", show(warm)))
    warm.hide()
    spin(0.3)

    // 语言检测（划词、复制即译在浮窗出来之前同步做）：进程里第一次 vs 之后
    let english = "The quick brown fox jumps over the lazy dog near the river bank."
    var start = CACurrentMediaTime()
    _ = Lang.detect(english, preferring: [.zhHans, .en])
    let detectCold = ms(since: start)
    start = CACurrentMediaTime()
    _ = Lang.detect("今天天气不错，我们出去走走吧。", preferring: [.zhHans, .en])
    let detectWarm = ms(since: start)
    log(String(format: "Lang.detect：第一次 %.1f ms，之后 %.2f ms", detectCold, detectWarm))

    var list = [TranslateService.zhipu, .builtin(.google), .builtin(.deepl)]
    for index in list.indices { list[index].isEnabled = true }
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: list),
      history: try HistoryStore(db: Database(path: ":memory:")))
    coordinator.collapsed = { [] }
    // 不联网：每个服务的流挂着不出字（浮窗出来时卡片都在等）
    coordinator.stream = { _, _ in AsyncThrowingStream { _ in } }

    // 输入翻译第一次（⌥T）：浮窗是空的
    start = CACurrentMediaTime()
    let panel = makePanel(coordinator, prefs: prefs)
    let build = ms(since: start)
    var prewarm = 0.0
    if TranslateHotkeyProbeTests.prewarms {
      let before = PolishProbe.footprint()
      start = CACurrentMediaTime()
      panel.prewarm()
      prewarm = ms(since: start)
      spin(1)
      log(
        String(
          format: "预排 %.1f ms，phys_footprint +%.1f MB", prewarm, PolishProbe.footprint() - before))
    }
    start = CACurrentMediaTime()
    coordinator.resumeInput()
    let first = show(panel)
    let firstTotal = (TranslateHotkeyProbeTests.prewarms ? 0 : build) + first
    log(
      String(
        format: "输入翻译第一次：建面板 %.1f ms + 露出来到首帧 %.1f ms = 按下到首帧 %.1f ms", build, first, firstTotal))
    spin(0.5)
    panel.hide()
    spin(0.5)

    var again: [Double] = []
    for _ in 0..<5 {
      coordinator.resumeInput()
      again.append(show(panel))
      spin(0.3)
      panel.hide()
      spin(0.3)
    }
    log("输入翻译再呼出 5 次（首帧）：" + PolishProbe.list(again) + " ms")

    // 空闲回收之后（Memory.relieve：分配器把空页还给系统）
    Memory.relieve()
    spin(1)
    coordinator.resumeInput()
    log(String(format: "空闲回收之后再呼出：%.1f ms", show(panel)))
    spin(0.3)
    panel.hide()
    spin(0.3)

    // 划词翻译：取到字之后 coordinator.translate（语言检测、定方向、开三张卡）+ 露出来到首帧
    var selection: [String] = []
    for text in [
      "Accessibility lets apps read the selected text without touching the clipboard.",
      "这个面板的出场动画大概要多久？",
      "hello",
    ] {
      start = CACurrentMediaTime()
      coordinator.translate(text, selectedIn: nil)
      let plan = ms(since: start)
      let frame = show(panel)
      selection.append(String(format: "translate %.1f + 首帧 %.1f ms", plan, frame))
      spin(0.3)
      panel.hide()
      spin(0.3)
    }
    log("划词翻译（取到字之后）：" + selection.joined(separator: "；"))
  }
}
