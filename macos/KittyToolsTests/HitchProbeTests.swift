// 卡顿实录（按需，2026-12-09 设置焕新 B5）：按苹果 Tech Talk 10855 的口径量——每秒卡住多少毫秒（hitch time ratio），
// < 5 好、5–10 要查、> 10 立即修。TEST_RUNNER_KITTY_LIVE_HITCH=<目录> 才跑：
//   TEST_RUNNER_KITTY_LIVE_HITCH=/tmp/kitty-hitch xcodebuild … test -only-testing:'KittyToolsTests/HitchProbeTests/record()'
// **屏幕右下角会依次出现启动器、翻译浮窗、一块放大预览、一张钉图、设置窗，有刘海时刘海那里长出岛，约 40 秒**；不动鼠标键盘、
// 不抢键盘焦点（面板不当 key，设置窗也不当 key——所以设置换页的淡入不演，量的是换页本身），跑之前先跟用户说一声，期间别用电脑。
// 用 xctrace 的 Animation Hitches 模板挂到本进程（测试宿主就是 Dev 版）录，外加 os_signpost：每一段打一个 signpost 区间，
// 导出后按区间算每段的卡顿比。不要额外授权（实测挂自己这个用户的进程就行）。报告 <目录>/report.md，trace 留在目录里，
// 用 Instruments 打开能看每一次卡在哪。截图飞入、便签那叠、启动台翻页没放进来（前两样要真截图 / 便签库，启动台有自己的
// LaunchpadAnimationLiveTests）。偏好用临时域，不碰用户的。

import AppKit
import SwiftUI
import Synchronization
import Testing
import os

@testable import KittyTools

nonisolated private let hitchDirectory = ProcessInfo.processInfo.environment["KITTY_LIVE_HITCH"]

@MainActor
struct HitchProbeTests {
  static let subsystem = "com.yy.kitty-tools.hitch-probe"

  /// 一段：名字、在 trace 里的起止（纳秒，从录制开始算）
  struct Scene {
    let name: String
    let start: Double
    let duration: Double
  }

  @Test(.enabled(if: hitchDirectory != nil)) func record() async throws {
    let directory = URL(filePath: try #require(hitchDirectory))
    try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
    let trace = directory.appending(path: "hitches.trace")
    try? FileManager.default.removeItem(at: trace)
    Prefs.registerDefaults()
    let name = "kitty-hitch-probe-\(UUID().uuidString)"
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { prefs.removePersistentDomain(forName: name) }

    // 1. 挂上 xctrace，等它说开始录了
    let recorder = Process()
    recorder.executableURL = URL(filePath: "/usr/bin/xcrun")
    recorder.arguments = [
      "xctrace", "record", "--template", "Animation Hitches", "--instrument", "os_signpost",
      "--attach", "\(ProcessInfo.processInfo.processIdentifier)", "--output", trace.path,
      "--no-prompt",
    ]
    let output = Pipe()
    recorder.standardOutput = output
    recorder.standardError = output
    let log = Log()
    output.fileHandleForReading.readabilityHandler = { handle in
      log.append(String(decoding: handle.availableData, as: UTF8.self))
    }
    try recorder.run()
    for _ in 0..<100 where !log.text.contains("Ctrl-C") {
      try await Task.sleep(for: .milliseconds(200))
    }
    try #require(log.text.contains("Ctrl-C"), "xctrace 没开始录：\(log.text)")
    try await Task.sleep(for: .seconds(1))

    // 2. 依次演
    let signposter = OSSignposter(subsystem: Self.subsystem, category: .pointsOfInterest)
    func scene(_ name: String, seconds: Double, _ action: () async throws -> Void) async throws {
      let state = signposter.beginInterval("scene", id: signposter.makeSignpostID(), "\(name)")
      try await action()
      try await Task.sleep(for: .seconds(seconds))
      signposter.endInterval("scene", state)
      try await Task.sleep(for: .milliseconds(300))
    }
    let visible = NSScreen.main?.visibleFrame ?? NSRect(x: 0, y: 0, width: 1440, height: 900)
    func corner(_ window: NSWindow) {
      window.setFrameOrigin(
        NSPoint(x: visible.maxX - window.frame.width - 16, y: visible.minY + 16))
    }

    // 启动器：出现、连着打字（结果条数一直在变，面板变高变矮）、收起
    let launcher = LauncherModel(
      usage: try LauncherUsage(db: Database(path: ":memory:")), apps: AppCatalog.scan())
    launcher.prepareForShow()
    let launcherPanel = OverlayPanel(
      size: NSSize(width: 720, height: LauncherPanelView.height(for: launcher)),
      topAnchored: true, autoHide: .clickOutside, isPinned: { true },
      content: LauncherPanelView(model: launcher).defaultAppStorage(prefs))
    launcher.resize = { [weak launcherPanel] in launcherPanel?.setContentHeight($0, animated: true)
    }
    corner(launcherPanel)
    try await scene("启动器出现", seconds: 0.8) {
      launcherPanel.present(makingKey: false, keepsPlace: true)
    }
    try await scene("启动器连着打字", seconds: 0.8) {
      for query in ["s", "sa", "saf", "safa", "safar", "safari", "safar", "saf", "sa", "s", ""] {
        launcher.query = query
        try await Task.sleep(for: .milliseconds(90))
      }
    }
    try await scene("启动器收起", seconds: 0.6) { launcherPanel.dismiss() }

    // 翻译浮窗：三张出完字的卡片
    let services = TranslateServiceStore(services: [.zhipu, .builtin(.google), .builtin(.deepl)])
    let coordinator = TranslateCoordinator(
      services: services, history: try HistoryStore(db: Database(path: ":memory:")))
    coordinator.beginInput()
    coordinator.sourceText = "The quick brown fox jumps over the lazy dog."
    coordinator.translatedSource = coordinator.sourceText
    coordinator.detected = .en
    coordinator.target = .zhHans
    coordinator.cards = services.services.map {
      .init(service: $0, state: .done("敏捷的棕色狐狸跳过了那只懒狗。"))
    }
    let translatePanel = OverlayPanel(
      size: NSSize(width: 420, height: 480), autoHide: .resignKey, isPinned: { true },
      content: TranslatePanelView(coordinator: coordinator, speaker: Speaker(), resize: { _, _ in })
        .defaultAppStorage(prefs))
    corner(translatePanel)
    try await scene("翻译浮窗出现", seconds: 0.8) {
      translatePanel.present(makingKey: false, keepsPlace: true)
    }
    try await scene("翻译浮窗收起", seconds: 0.5) { translatePanel.dismiss() }

    // ⌘Y 放大预览：从一条的位置长出来、缩回去（窗口帧走岛长开那条弹簧）
    let zoomPanel = OverlayPanel(
      size: NSSize(width: 520, height: 360), autoHide: .clickOutside, isPinned: { true },
      content: Color.gray.opacity(0.4).overlay(Text("放大预览")))
    let source = NSRect(x: visible.maxX - 380, y: visible.minY + 40, width: 360, height: 40)
    let target = NSRect(x: visible.maxX - 560, y: visible.minY + 40, width: 540, height: 380)
    try await scene("放大预览长出来", seconds: 0.9) {
      zoomPanel.zoom(from: source, to: target)
    }
    try await scene("放大预览缩回去", seconds: 0.6) { zoomPanel.unzoom(to: source) }

    // 钉图：钉上、关掉
    let board = PinBoard()
    let image = try #require(Self.sampleImage())
    try await scene("钉图钉上", seconds: 0.7) {
      board.pin(
        image, frame: CGRect(x: visible.maxX - 340, y: visible.minY + 40, width: 320, height: 200))
    }
    try await scene("钉图关掉", seconds: 0.5) { board.closeAll() }

    // 刘海岛：有刘海时长出一行提示、收起
    if Island.notchScreen != nil {
      let island = Island()
      try await scene("刘海岛长出", seconds: 0.9) {
        island.show("已拷贝", detail: "https://example.com/kitty-tools")
      }
      try await scene("刘海岛收起", seconds: 0.9) { island.dismiss() }
    }

    // 设置窗：换几页、推进一个子页
    let navigation = SettingsNavigation(defaults: nil)
    let settings = NSWindow(
      contentRect: NSRect(x: 0, y: 0, width: 780, height: 600),
      styleMask: [.titled, .fullSizeContentView], backing: .buffered, defer: false)
    settings.isReleasedWhenClosed = false
    settings.contentView = NSHostingView(
      rootView: SettingsRoot(navigation: navigation) { page in
        page == .general ? AnyView(GeneralTab().defaultAppStorage(prefs)) : AnyView(EmptyView())
      } onboarding: {
        AnyView(EmptyView())
      }.defaultAppStorage(prefs))
    corner(settings)
    settings.orderFrontRegardless()
    try await Task.sleep(for: .seconds(1))
    for page in [SettingsPage.clipboard, .screenshot, .translate, .general] {
      try await scene("设置换到\(page.rawValue)", seconds: 0.5) { navigation.page = page }
    }
    try await scene("设置推进子页", seconds: 0.6) {
      navigation.path = [SettingsSubpage.generalPermissions.route]
    }
    settings.orderOut(nil)

    // 3. 停下 xctrace、导出、按段算
    try await Task.sleep(for: .seconds(0.5))
    recorder.interrupt()
    for _ in 0..<300 where recorder.isRunning { try await Task.sleep(for: .milliseconds(200)) }
    output.fileHandleForReading.readabilityHandler = nil
    let scenes = try Self.scenes(in: trace)
    let hitches = try Self.hitches(in: trace, pid: ProcessInfo.processInfo.processIdentifier)
    var report = """
      # 卡顿实录 \(Date.now.formatted(.iso8601))

      口径：每秒卡住的毫秒数（苹果 Tech Talk 10855）：< 5 好、5–10 要查、> 10 立即修。trace：`hitches.trace`。

      | 一段 | 时长 | 卡了几次 | 卡住共 | 每秒卡住 | 判断 |
      |---|---|---|---|---|---|

      """
    for scene in scenes {
      let inside = hitches.filter {
        $0.start >= scene.start && $0.start <= scene.start + scene.duration
      }
      let total = inside.reduce(0) { $0 + $1.duration } / 1e6
      let seconds = scene.duration / 1e9
      let ratio = seconds > 0 ? total / seconds : 0
      let verdict = ratio < 5 ? "好" : ratio <= 10 ? "要查" : "立即修"
      report += String(
        format: "| %@ | %.2f s | %d | %.1f ms | %.1f ms/s | %@ |\n", scene.name, seconds,
        inside.count,
        total, ratio, verdict)
      print(String(format: "hitch-probe %@ %.1f ms/s（%d 次）", scene.name, ratio, inside.count))
    }
    try report.write(to: directory.appending(path: "report.md"), atomically: true, encoding: .utf8)
    #expect(!scenes.isEmpty, "trace 里没找到打的 signpost 区间")
  }

  /// 一张 320 × 200 的示意图（钉图用）
  private static func sampleImage() -> CGImage? {
    let context = CGContext(
      data: nil, width: 640, height: 400, bitsPerComponent: 8, bytesPerRow: 0,
      space: CGColorSpace(name: CGColorSpace.sRGB)!,
      bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)
    context?.setFillColor(CGColor(srgbRed: 0.6, green: 0.7, blue: 0.95, alpha: 1))
    context?.fill(CGRect(x: 0, y: 0, width: 640, height: 400))
    return context?.makeImage()
  }

  // MARK: 读 trace

  /// 打的 signpost 区间（只要本测试的 subsystem）
  static func scenes(in trace: URL) throws -> [Scene] {
    try rows(in: trace, schema: "OSSignpostIntervals").compactMap { row in
      guard row["subsystem"]?.text == subsystem, let start = row["start"]?.number,
        let duration = row["duration"]?.number
      else { return nil }
      // 段名取 fmt（排好的整句）：重复的格式串在导出里是引用，正文只剩参数
      return Scene(name: row["start-message"]?.format ?? "?", start: start, duration: duration)
    }
    .sorted { $0.start < $1.start }
  }

  /// 本进程的卡顿：起点、时长（纳秒）
  static func hitches(in trace: URL, pid: Int32) throws -> [(start: Double, duration: Double)] {
    try rows(in: trace, schema: "hitches").compactMap { row in
      guard row["process"]?.format.contains("(\(pid))") == true, let start = row["start"]?.number,
        let duration = row["duration"]?.number
      else { return nil }
      return (start, duration)
    }
  }

  struct Cell {
    let text: String
    let format: String
    var number: Double? { Double(text.trimmingCharacters(in: .whitespacesAndNewlines)) }
  }

  /// 导出一张表：每行按列名取格子（xctrace 的导出里重复的值写成 ref，这里换回原来那一格）
  static func rows(in trace: URL, schema: String) throws -> [[String: Cell]] {
    let export = Process()
    export.executableURL = URL(filePath: "/usr/bin/xcrun")
    export.arguments = [
      "xctrace", "export", "--input", trace.path, "--xpath",
      "/trace-toc/run[@number=\"1\"]/data/table[@schema=\"\(schema)\"]",
    ]
    let pipe = Pipe()
    export.standardOutput = pipe
    try export.run()
    let data = pipe.fileHandleForReading.readDataToEndOfFile()
    export.waitUntilExit()
    let document = try XMLDocument(data: data)
    let columns = try document.nodes(forXPath: "//schema/col/mnemonic").compactMap(\.stringValue)
    var byID: [String: XMLElement] = [:]
    for case let element as XMLElement in try document.nodes(forXPath: "//*[@id]") {
      if let id = element.attribute(forName: "id")?.stringValue { byID[id] = element }
    }
    return try document.nodes(forXPath: "//row").compactMap { node in
      guard let row = node as? XMLElement else { return nil }
      var cells: [String: Cell] = [:]
      for (index, child) in (row.children ?? []).compactMap({ $0 as? XMLElement }).enumerated()
      where index < columns.count {
        let element = child.attribute(forName: "ref")?.stringValue.flatMap { byID[$0] } ?? child
        cells[columns[index]] = Cell(
          text: element.stringValue ?? "",
          format: element.attribute(forName: "fmt")?.stringValue ?? "")
      }
      return cells
    }
  }
}

/// xctrace 的输出（读的回调在别的线程）
nonisolated private final class Log: Sendable {
  private let storage = Mutex("")
  var text: String { storage.withLock { $0 } }
  func append(_ more: String) { storage.withLock { $0 += more } }
}
