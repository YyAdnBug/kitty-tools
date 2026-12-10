// 晾衣绳动作的屏上实录自检（2026-12-09 重做第 4 批；按需：TEST_RUNNER_KITTY_LIVE_CLOTHESLINE=<目录> 才跑，要「屏幕录制」授权）。
// **真的晾衣绳会在主屏菜单栏下面出来约 15 秒，两张卡从绳子下面飞上去**——跑之前先跟用户说一声，期间别把鼠标挪到屏幕顶上
// （停到卡片上会拿键盘、离开会收起）。不动鼠标键盘、不碰剪贴板和偏好（历史在临时目录、偏好用临时域）。
// 为什么要它：交接、摆、绳子起伏都是每帧算的，屏外截图只看得到静止的样子；SwiftUI 的隐式动画和每帧的位置打架、飞行窗口和
// 绳子面板交接时空一帧 / 叠两张，只有屏上逐帧录才看得出来。
// 录：ScreenCaptureKit 的录屏流（每秒 60 帧，画面不变就不出帧；只录本 App 的窗口），录屏幕顶上
// 那一块；角度另用显示链接每帧从模型里采（录屏流的帧和模型对不上那几毫秒）。几段：空绳掉下来、飞上去接住第一张、第二张、
// 一张张挂满 8 张、拷贝时晃一下、取下一张别的滑过去补位、静下来、收回菜单栏后面。每帧一张半尺寸的 PNG + report.md。
// 量拍板页第 4 批的数：交接那一帧位置差 ≤ 0.5 点、角度差 ≤ 0.5°；接住后摆幅至少 8°、1.5 秒内停；静下来以后表停了、
// 不再出新帧。**交接差和摆幅量的是模型**（真的表、真的飞行卡片、真的时间下）：交接的 x 和角度按构造就相等，真正查的是 y；
// 画面上有没有空一帧 / 叠两张、隐式动画和每帧的位置打不打架，看 PNG（断言不管）。屏外的 ClotheslineMotion 单测管弹簧本身。
//   TEST_RUNNER_KITTY_LIVE_CLOTHESLINE=/tmp/kitty-clothesline-live xcodebuild … test \
//     -only-testing:'KittyToolsTests/ClotheslineLiveTests/recordMotion()'

import AppKit
import ImageIO
import ScreenCaptureKit
import Synchronization
import Testing
import UniformTypeIdentifiers
import VideoToolbox

@testable import KittyTools

nonisolated private let liveDirectory = ProcessInfo.processInfo.environment[
  "KITTY_LIVE_CLOTHESLINE"]

/// 一帧缩成很小存着比差（0…1：RGBA 每个分量的平均差；面板外面是透明的，也算）
nonisolated private struct Frame: Sendable {
  let width: Int
  let height: Int
  let pixels: [UInt8]

  init(_ image: CGImage) {
    width = max(image.width / 4, 1)
    height = max(image.height / 4, 1)
    var pixels = [UInt8](repeating: 0, count: width * height * 4)
    let (width, height) = (width, height)
    pixels.withUnsafeMutableBytes { bytes in
      CGContext(
        data: bytes.baseAddress, width: width, height: height, bitsPerComponent: 8,
        bytesPerRow: width * 4, space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)?
        .draw(image, in: CGRect(x: 0, y: 0, width: width, height: height))
    }
    self.pixels = pixels
  }

  func difference(_ other: Frame) -> Double {
    guard other.width == width, other.height == height else { return 1 }
    var sum = 0
    for index in pixels.indices { sum += abs(Int(pixels[index]) - Int(other.pixels[index])) }
    return Double(sum) / Double(pixels.count) / 255
  }
}

/// 录屏流的接收方：在流自己的线程上回调（mac-native §3），只记每帧上屏的时刻、和上一帧的差，PNG 当场写掉（半尺寸）。
/// **时刻用帧自带的上屏时刻（displayTime），不用回调的那一刻**：帧在队列里排着、每帧还要写 PNG，回调要晚一两百毫秒，
/// 拿回调的时刻去和模型对，画面像是落后模型一截（第一次录就这样看错过）。哪一段也按上屏时刻分
nonisolated private final class Recorder: NSObject, SCStreamOutput, Sendable {
  struct Row: Sendable {
    let label: String
    let index: Int
    let at: CFTimeInterval
    let change: Double
    /// 回调比上屏晚多少秒（排队 + 写 PNG）
    let lag: CFTimeInterval
  }

  struct State {
    var steps: [(label: String, began: CFTimeInterval)] = []
    var counts: [String: Int] = [:]
    var last: Frame?
    var rows: [Row] = []
  }

  let directory: String
  let state = Mutex(State())

  init(directory: String) {
    self.directory = directory
  }

  /// 从这一刻起上屏的帧记在 label 名下（空 = 不再记）
  func begin(_ label: String) {
    let now = CACurrentMediaTime()
    state.withLock { $0.steps.append((label, now)) }
  }

  var rows: [Row] { state.withLock { $0.rows } }

  /// mach 时间 → 秒（和 CACurrentMediaTime 同一个钟）
  private static func seconds(_ time: UInt64) -> CFTimeInterval {
    var base = mach_timebase_info_data_t()
    mach_timebase_info(&base)
    return Double(time) * Double(base.numer) / Double(base.denom) / 1_000_000_000
  }

  func stream(
    _ stream: SCStream, didOutputSampleBuffer buffer: CMSampleBuffer, of type: SCStreamOutputType
  ) {
    guard type == .screen, buffer.isValid,
      let attachments = CMSampleBufferGetSampleAttachmentsArray(buffer, createIfNecessary: false)
        as? [[SCStreamFrameInfo: Any]],
      let info = attachments.first,
      let raw = info[.status] as? Int, SCFrameStatus(rawValue: raw) == .complete,
      let pixels = buffer.imageBuffer
    else { return }
    let at = (info[.displayTime] as? UInt64).map(Self.seconds) ?? CACurrentMediaTime()
    var made: CGImage?
    VTCreateCGImageFromCVPixelBuffer(pixels, options: nil, imageOut: &made)
    guard let image = made else { return }
    let frame = Frame(image)
    let lag = CACurrentMediaTime() - at
    let name: String? = state.withLock { state in
      guard let step = state.steps.last(where: { $0.began <= at }), !step.label.isEmpty else {
        return nil
      }
      let index = state.counts[step.label, default: 0]
      state.counts[step.label] = index + 1
      let change = state.last.map { frame.difference($0) } ?? 0
      state.rows.append(Row(label: step.label, index: index, at: at, change: change, lag: lag))
      state.last = frame
      let ms = Int((at - step.began) * 1000)
      return "\(step.label)-\(String(format: "%03d", index))-\(ms)ms.png"
    }
    guard let name,
      let target = CGImageDestinationCreateWithURL(
        URL(filePath: "\(directory)/\(name)") as CFURL, UTType.png.identifier as CFString, 1, nil)
    else { return }
    CGImageDestinationAddImage(target, image, nil)
    CGImageDestinationFinalize(target)
  }
}

/// 每帧从模型里采正看着的那张卡偏离静止角度多少（度）：跟着显示链接走，主线程
private final class Sampler: NSObject {
  var probe: () -> Double? = { nil }
  private(set) var samples: [(at: CFTimeInterval, degrees: Double)] = []

  @objc func tick(_ link: CADisplayLink) {
    if let degrees = probe() { samples.append((CACurrentMediaTime(), degrees)) }
  }
}

@MainActor
struct ClotheslineLiveTests {
  /// 拍板页第 4 批的验收数
  static let handoffDistance = 0.5
  static let handoffDegrees = 0.5
  static let minimumSwingDegrees = 8.0
  static let settleSeconds = 1.5
  /// 摆到离静止角度不到这么多就算停了
  static let stillDegrees = 0.5

  private let pixels = CGSize(width: 1600, height: 1000)

  private static func swatch(_ index: Int) -> CGImage {
    let context = CGContext(
      data: nil, width: 400, height: 250, bitsPerComponent: 8, bytesPerRow: 0,
      space: CGColorSpace(name: CGColorSpace.sRGB)!,
      bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue)!
    context.setFillColor(
      NSColor(hue: Double(index) / 8, saturation: 0.6, brightness: 0.9, alpha: 1).cgColor)
    context.fill(CGRect(x: 0, y: 0, width: 400, height: 250))
    context.setFillColor(NSColor.white.withAlphaComponent(0.7).cgColor)
    for row in 0..<4 { context.fill(CGRect(x: 40, y: 40 + row * 40, width: 300, height: 12)) }
    return context.makeImage()!
  }

  @Test(.enabled(if: liveDirectory != nil)) func recordMotion() async throws {
    let out = try #require(liveDirectory)
    // 只清自己上次写的（PNG 和报告），不整个删用户给的目录
    let files = FileManager.default
    try files.createDirectory(atPath: out, withIntermediateDirectories: true)
    for name in (try? files.contentsOfDirectory(atPath: out)) ?? []
    where name.hasSuffix(".png") || name == "report.md" {
      try? files.removeItem(atPath: "\(out)/\(name)")
    }
    Prefs.registerDefaults()
    let root = FileManager.default.temporaryDirectory.appending(
      path: "kitty-clothesline-live-\(UUID().uuidString)")
    let suite = "kitty-test-\(UUID().uuidString)"
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer {
      try? FileManager.default.removeItem(at: root)
      defaults.removePersistentDomain(forName: suite)
      ShotThumbnails.shared.clear()
    }
    defaults.set(true, forKey: Prefs.shotHistory)
    let history = try ShotHistory(
      db: Database(path: ":memory:"), directory: root.appending(path: "shots"))
    history.defaults = defaults
    // 截图功能关着（读的是 Dev 版自己的偏好，只读）时绳子不接截图：开录之前就停下说清楚
    try #require(history.isOn, "Dev 版的截图功能关着（设置 › 通用 › 功能），绳子不接截图")
    var items: [ShotHistory.Item] = []
    for index in 0..<8 {
      let id = UUID()
      let png = try #require(await ScreenshotOutput.png(Self.swatch(index), scale: 1))
      try png.write(to: history.thumbnailURL(for: id))
      items.append(
        ShotHistory.Item(
          id: id, kind: .shot, createdAt: Date.now.addingTimeInterval(Double(index)),
          pixelSize: pixels, scale: 2, source: "Safari", bytes: png.count))
    }
    history.seed(items)
    for item in items { _ = await ShotThumbnails.shared.image(for: item, in: history) }

    let screen = try #require(NSScreen.main)
    let line = Clothesline(history: history)
    line.placement = { .clothesline }
    line.reducesMotion = { false }
    line.start()
    defer { line.stop() }

    // 录屏幕顶上那一块：菜单栏、绳子面板、再往下够飞行卡片起飞的地方
    let panel = Clothesline.panelFrame(for: screen)
    let start = CGRect(x: screen.frame.midX - 180, y: panel.minY - 300, width: 360, height: 225)
    let region = CGRect(
      x: 0, y: 0, width: screen.frame.width, height: screen.frame.maxY - start.minY + 10)
    // 只录本 App 的窗口。本 App 没窗口时不在可录的 App 列表里，所以先把绳子的面板建出来、收起，再取列表。
    // **不用「排除别的 App」**：同一个 bundle id 的 Dev 版另开着时（别的工作树编的），排除它会把自己也排除掉，
    // 录出来一片空（2026-12-09 两次「掉下来 / 收起没有中间帧」就是这样，那时另一个 Dev 版正开着）
    line.prepare(on: screen)
    try? await Task.sleep(for: .milliseconds(300))
    line.hide(animated: false)
    let shareable = try await SCShareableContent.excludingDesktopWindows(
      false, onScreenWindowsOnly: false)
    let number = try #require(
      screen.deviceDescription[NSDeviceDescriptionKey("NSScreenNumber")] as? NSNumber)
    let display = try #require(
      shareable.displays.first { $0.displayID == CGDirectDisplayID(number.uint32Value) })
    let me = ProcessInfo.processInfo.processIdentifier
    let app = try #require(
      shareable.applications.first { $0.processID == me }, "本 App 不在可录的 App 列表里")
    let twins = shareable.applications.filter {
      $0.bundleIdentifier == app.bundleIdentifier && $0.processID != me
    }
    let filter = SCContentFilter(display: display, including: [app], exceptingWindows: [])
    let config = SCStreamConfiguration()
    config.sourceRect = region
    config.width = Int(region.width / 2)
    config.height = Int(region.height / 2)
    config.minimumFrameInterval = CMTime(value: 1, timescale: 60)
    config.queueDepth = 8
    config.showsCursor = false
    let recorder = Recorder(directory: out)
    let stream = SCStream(filter: filter, configuration: config, delegate: nil)
    try stream.addStreamOutput(recorder, type: .screen, sampleHandlerQueue: nil)
    try await stream.startCapture()

    let sampler = Sampler()
    var watching: UUID?
    sampler.probe = {
      guard let id = watching, let hang = line.model.hangs.first(where: { $0.id == id }) else {
        return nil
      }
      return (hang.angle - ClotheslineLayout.tilt(for: id)) * 180 / .pi
    }
    let link = screen.displayLink(target: sampler, selector: #selector(Sampler.tick))
    link.add(to: .main, forMode: .common)
    defer { link.invalidate() }

    var steps: [(label: String, at: CFTimeInterval)] = []
    func step(_ label: String, wait ms: Int) async {
      steps.append((label, CACurrentMediaTime()))
      recorder.begin(label)
      try? await Task.sleep(for: .milliseconds(ms))
    }

    // 交接：飞行卡片最后一帧的上沿中点（屏幕坐标）和绳子上那张第一帧的挂点比，角度和 0（飞行卡片是正的）比
    var handoffs: [(distance: Double, degrees: Double)] = []
    var caughtAt: [UUID: CFTimeInterval] = [:]
    // 开录之后不抛错（抛了录屏流停不下来）：出了问题记一笔、接着走完
    func toss(_ item: ShotHistory.Item, shift: CGFloat) {
      // 和 AppDelegate.shotLanding 同一个先后：先要落点、绳子先掉下来、起飞时 expect、出图后 peg
      guard let slot = line.slot(for: pixels, id: item.id, on: screen) else {
        Issue.record("绳子没给 \(item.id) 落点")
        return handoffs.append((.infinity, .infinity))
      }
      line.prepare(on: screen)
      let caught = line.expect(item.id, pixels: pixels, on: screen)
      let watched = FlyCard.Catch(offset: caught.offset) { image, top, velocity, landing in
        caught.onCatch(image, top, velocity, landing)
        caughtAt[item.id] = CACurrentMediaTime()
        guard let hang = line.model.hangs.first(where: { $0.id == item.id }) else {
          return handoffs.append((.infinity, .infinity))
        }
        // 掉下来早就到底了（飞 0.55 秒，掉约 0.35 秒），整块没有往上提
        let frame = Clothesline.panelFrame(for: screen)
        let pin = CGPoint(x: frame.minX + hang.rect.midX, y: frame.maxY - hang.rect.minY)
        handoffs.append((hypot(pin.x - top.x, pin.y - top.y), hang.angle * 180 / .pi))
      }
      _ = FlyCard.fly(
        Self.swatch(items.firstIndex(of: item) ?? 0), from: start.offsetBy(dx: shift, dy: 0),
        to: slot, toss: watched)
      line.peg(item.id, on: screen)
      watching = item.id
    }

    /// 接住之后：最大偏离多少度、过多久以后一直在 stillDegrees 以内（秒；一直没停是 nil）
    func swing(of id: UUID) -> (peak: Double, settled: Double?) {
      guard let caught = caughtAt[id] else { return (0, nil) }
      let later = sampler.samples.filter { $0.at >= caught }
      let peak = later.map { abs($0.degrees) }.max() ?? 0
      // 采的样本要盖得住「1.5 秒 + 半个周期」：短了的话最后那几下摆看不见，会当成停了
      guard let last = later.last,
        last.at - caught >= Self.settleSeconds + ClotheslineMotion.swingPeriod / 2
      else { return (peak, nil) }
      let moving = later.last { abs($0.degrees) > Self.stillDegrees }
      guard let moving else { return (peak, 0) }
      return (peak, moving.at < last.at ? moving.at - caught : nil)
    }

    try? await Task.sleep(for: .milliseconds(300))
    line.prepare(on: screen)
    await step("1-fall", wait: 900)
    toss(items[0], shift: 260)
    await step("2-catch-one", wait: 2600)
    let swingOne = swing(of: items[0].id)
    toss(items[1], shift: -320)
    await step("3-catch-two", wait: 2800)
    let swingTwo = swing(of: items[1].id)
    watching = nil
    steps.append(("4-fill-eight", CACurrentMediaTime()))
    recorder.begin("4-fill-eight")
    for item in items.dropFirst(2) {
      line.peg(item.id, on: screen)
      try? await Task.sleep(for: .milliseconds(150))
    }
    try? await Task.sleep(for: .milliseconds(1300))
    watching = items[3].id
    line.perform(.copy, on: items[3])
    await step("5-copy", wait: 1200)
    watching = items[4].id
    line.unpeg(items[2].id)
    // 绳子平常停够了、鼠标不在顶上就收：续上「刚挂上先亮着」（已经露着时不会再掉一次，只起一下表、静的话第一帧就停）
    line.prepare(on: screen)
    await step("6-unpeg", wait: 1400)
    // 静下来：表停了以后画面不再变（Whisker §8 不许有常驻的动画）
    var waited = 0
    while line.isTicking, waited < 40 {
      try? await Task.sleep(for: .milliseconds(100))
      waited += 1
    }
    let ticking = line.isTicking
    line.prepare(on: screen)
    await step("7-rest", wait: 800)
    let shownUntilHide = line.isShown
    line.hide(animated: true)
    await step("8-hide", wait: 500)
    recorder.begin("")
    // 排着队的帧还在往这边送：等一下再停
    try? await Task.sleep(for: .milliseconds(400))
    try? await stream.stopCapture()

    let rows = recorder.rows
    func frames(_ label: String) -> [Recorder.Row] { rows.filter { $0.label == label } }
    /// 这一段里画面在变的帧（第一帧和上一段的最后一帧比，不算）
    func moving(_ label: String) -> Int {
      frames(label).dropFirst().filter { $0.change > 0.00002 }.count
    }
    var report = [
      "# 晾衣绳屏上实录", "", "## 验收", "", "| 项 | 量到 | 要求 |", "|---|---|---|",
      "| 交接位置差 | "
        + handoffs.map { String(format: "%.2f 点", $0.distance) }.joined(separator: " / ")
        + " | ≤ \(Self.handoffDistance) 点 |",
      "| 交接角度差 | "
        + handoffs.map { String(format: "%.2f°", $0.degrees) }.joined(separator: " / ")
        + " | ≤ \(Self.handoffDegrees)° |",
      "| 接住后摆幅 | "
        + String(format: "%.1f° / %.1f°", swingOne.peak, swingTwo.peak)
        + " | ≥ \(Self.minimumSwingDegrees)° |",
      "| 摆停用时 | "
        + [swingOne.settled, swingTwo.settled].map {
          $0.map { String(format: "%.2f s", $0) } ?? "没停"
        }.joined(separator: " / ") + " | ≤ \(Self.settleSeconds) s |",
      "| 静下来后表在走 | \(ticking ? "是" : "否") | 否 |",
      "| 静下来后画面在变的帧 | \(moving("7-rest")) | 0 |",
      "| 掉下来 / 收起画面在变的帧 | \(moving("1-fall")) / \(moving("8-hide")) | 都 ≥ 3 |", "",
      "帧回调比上屏晚 "
        + String(
          format: "%.0f–%.0f ms", (rows.map(\.lag).min() ?? 0) * 1000,
          (rows.map(\.lag).max() ?? 0) * 1000),
      twins.isEmpty
        ? "" : "同一个 bundle id 另开着的进程：\(twins.map(\.processID))（它们的窗口也可能录进来）", "",
    ]
    for (label, began) in steps {
      report += [
        "## \(label)", "", "| 帧 | 时刻 | 和上一帧的差 | 看着的那张偏离静止角度 |", "|---|---|---|---|",
      ]
      for row in frames(label) {
        let angle = sampler.samples.last { $0.at <= row.at }.map {
          String(format: "%.2f°", $0.degrees)
        }
        report.append(
          "| \(row.index) | \(Int((row.at - began) * 1000)) ms | "
            + "\(String(format: "%.5f", row.change)) | \(angle ?? "—") |")
      }
      report.append("")
    }
    try report.joined(separator: "\n").write(
      toFile: "\(out)/report.md", atomically: true, encoding: .utf8)

    #expect(handoffs.count == 2)
    for handoff in handoffs {
      #expect(handoff.distance <= Self.handoffDistance, "交接位置差 \(handoff.distance) 点")
      #expect(abs(handoff.degrees) <= Self.handoffDegrees, "交接角度差 \(handoff.degrees)°")
    }
    for result in [swingOne, swingTwo] {
      #expect(result.peak >= Self.minimumSwingDegrees, "接住后只摆了 \(result.peak)°")
      #expect(
        (result.settled ?? .infinity) <= Self.settleSeconds,
        "摆到 \(String(describing: result.settled)) 秒才停")
    }
    #expect(shownUntilHide, "绳子在收起之前自己收了，后面几段量的不是要量的")
    #expect(!ticking, "静下来 4 秒后表还在走")
    #expect(moving("7-rest") == 0, "静下来以后画面还在变")
    #expect(moving("1-fall") >= 3 && moving("8-hide") >= 3, "掉下来 / 收起没有中间帧")
  }
}
