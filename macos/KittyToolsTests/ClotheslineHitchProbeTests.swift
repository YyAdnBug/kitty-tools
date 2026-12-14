// 大图飞上晾衣绳时主线程卡多久的探针（按需，2026-12-09 用户手测：「图片过大截图后飞到晾衣绳的过程中会卡，不是次次都卡」）。
// TEST_RUNNER_KITTY_LIVE_CLOTHESLINE_HITCH=1 才跑：
//   TEST_RUNNER_KITTY_LIVE_CLOTHESLINE_HITCH=1 xcodebuild … test \
//     -only-testing:'KittyToolsTests/ClotheslineHitchProbeTests/measure()'
// 值换成 costs 只跑屏外那一半（costs()，几秒、不上屏、不用先问）：
//   TEST_RUNNER_KITTY_LIVE_CLOTHESLINE_HITCH=costs xcodebuild … test \
//     -only-testing:'KittyToolsTests/ClotheslineHitchProbeTests/costs()'
// **主屏菜单栏下面会出来一根真的晾衣绳约 25 秒，几张大图从屏幕中间飞上去**；不动鼠标键盘、不碰系统剪贴板（拷贝写在一块
// 自己起名的剪贴板上）和偏好（历史在临时目录、偏好用临时域）。跑之前先跟用户说一声，期间别把鼠标挪到屏幕顶上。
// Dev 版有「屏幕录制」授权时另在内存里截一张主屏（不存盘）飞一遍，并打印它和屏幕是不是同一个色彩空间。
// 前后对比：改前、改后各编一份（各用一个 -derivedDataPath，改前那份用改前的源码编），再各跑一遍；别的会话在跑测试时数不准。
// 2026-12-10 的数和结论在 PLAN §10「晾衣绳」「大图飞上去卡」。
// 照 AppDelegate.output(.copy) 的先后走一遍：起飞（slot、prepare、expect、FlyCard.fly）→ 主线程外编 PNG → 记历史 →
// 写剪贴板 → land → 等历史记好挂上（pegWhenRecorded）。期间挂一条显示链，记主线程每一拍回调的时刻：主线程被占着回调就晚，
// 间隔超过 1.5 拍算卡。costs() 屏外单独量几样主线程上的活（起飞时缩卡片图、有标注时合成、剪贴板读文件承诺时当场编码、
// 写剪贴板、从历史拷贝一条时解码再编 vs 原样读），和飞行卡片的第一帧：几种图（原图、重画成各色彩空间、半分辨率、缩略图）各摆一遍。
// 结果 grep「clothesline-hitch」。只看主线程这一侧；渲染服务那一侧（大图传上去、阴影离屏）这里看不到。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

nonisolated private let hitchProbe =
  ProcessInfo.processInfo.environment["KITTY_LIVE_CLOTHESLINE_HITCH"]

/// 显示链每拍记一次回调的时刻
@MainActor private final class Ticks: NSObject {
  private(set) var stamps: [CFTimeInterval] = []
  private var link: CADisplayLink?

  func start(on screen: NSScreen) {
    let link = screen.displayLink(target: self, selector: #selector(tick))
    link.add(to: .main, forMode: .common)
    self.link = link
  }

  func stop() { link?.invalidate() }

  @objc private func tick(_ link: CADisplayLink) { stamps.append(CACurrentMediaTime()) }

  /// from…to 之间的间隔（毫秒）和每个间隔结束的时刻
  func gaps(from: CFTimeInterval, to: CFTimeInterval) -> [(end: CFTimeInterval, ms: Double)] {
    let inside = stamps.filter { $0 >= from && $0 <= to }
    return zip(inside, inside.dropFirst()).map { ($1, ($1 - $0) * 1000) }
  }
}

/// 屏外摆一张飞行卡片（照 TossCardView：图 + shotCard，尺寸每帧给）
@Observable private final class FlightState {
  var size: CGSize = .zero
  var shown = false
}

private struct FlightCard: View {
  let image: CGImage
  let state: FlightState

  var body: some View {
    let shape = RoundedRectangle(
      cornerRadius: state.shown ? Style.Radius.card : 0, style: .continuous)
    Image(decorative: image, scale: 1)
      .resizable()
      .aspectRatio(contentMode: .fill)
      .frame(width: state.size.width, height: state.size.height)
      .shotCard(shape, shown: state.shown)
      .position(x: 40 + state.size.width / 2, y: 40 + state.size.height / 2)
      .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
  }
}

@MainActor
struct ClotheslineHitchProbeTests {
  struct Scenario {
    let name: String
    let pixels: CGSize
    var annotated = false
    /// 不是屏幕的色彩空间（Display P3）：第一帧提交时 Core Animation 要在主线程上逐像素换色
    var foreign = false
  }

  /// 像截屏的一张图：BGRA、默认是屏幕的色彩空间（同 ScreenCaptureKit 截下来的），满屏文字和色块，再按选区裁一下
  /// （同框选出图的 cropping）——PNG 编码的耗时和大小、第一帧提交才像真的
  static func screenshot(_ pixels: CGSize, space: CGColorSpace) -> CGImage {
    let width = Int(pixels.width) + 40
    let height = Int(pixels.height) + 40
    let context = CGContext(
      data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0, space: space,
      bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue
        | CGBitmapInfo.byteOrder32Little.rawValue)!
    context.setFillColor(CGColor(gray: 0.97, alpha: 1))
    context.fill(CGRect(x: 0, y: 0, width: width, height: height))
    var seed: UInt64 = 42
    func next() -> Double {
      seed = seed &* 6_364_136_223_846_793_005 &+ 1_442_695_040_888_963_407
      return Double(seed >> 33) / Double(1 << 31)
    }
    for _ in 0..<(width * height / 40_000) {
      context.setFillColor(
        CGColor(red: next(), green: next(), blue: next(), alpha: 0.25 + next() * 0.5))
      context.fill(
        CGRect(
          x: next() * Double(width), y: next() * Double(height), width: 40 + next() * 600,
          height: 20 + next() * 300))
    }
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(cgContext: context, flipped: false)
    let font = NSFont.systemFont(ofSize: 22)
    let words = "晾衣绳 Kitty Tools screenshot 截图 飞行卡片 hitch probe 1234567890 —— "
    var y = 20.0
    while y < Double(height) {
      let line = String(repeating: words, count: width / 600 + 1)
      NSAttributedString(
        string: line,
        attributes: [.font: font, .foregroundColor: NSColor(white: next() * 0.4, alpha: 1)]
      ).draw(at: CGPoint(x: 10 - next() * 200, y: y))
      y += 30
    }
    NSGraphicsContext.restoreGraphicsState()
    return context.makeImage()!.cropping(
      to: CGRect(x: 20, y: 20, width: pixels.width, height: pixels.height))!
  }

  /// 几种图：小图、整屏、5K、5K 带标注、长截图（都在屏幕的色彩空间，同真截屏），和一张 P3 的 5K（和屏幕不同）
  static func cases(on screen: NSScreen) -> (scenarios: [Scenario], images: [CGImage]) {
    let scale = screen.backingScaleFactor
    let native = CGSize(width: screen.frame.width * scale, height: screen.frame.height * scale)
    let scenarios = [
      Scenario(name: "小图 800×500", pixels: CGSize(width: 800, height: 500)),
      Scenario(name: "整屏 \(Int(native.width))×\(Int(native.height))", pixels: native),
      Scenario(name: "5K 5120×2880", pixels: CGSize(width: 5120, height: 2880)),
      Scenario(name: "5K 带标注", pixels: CGSize(width: 5120, height: 2880), annotated: true),
      Scenario(name: "长截图 2400×16000", pixels: CGSize(width: 2400, height: 16000)),
      Scenario(
        name: "5K（P3，和屏幕不同）", pixels: CGSize(width: 5120, height: 2880), foreign: true),
    ]
    let images = scenarios.map {
      screenshot(
        $0.pixels,
        space: $0.foreign
          ? CGColorSpace(name: CGColorSpace.displayP3)!
          : screen.colorSpace?.cgColorSpace ?? CGColorSpace(name: CGColorSpace.sRGB)!)
    }
    return (scenarios, images)
  }

  static func ms(_ seconds: Double) -> String { String(format: "%.1f", seconds * 1000) }
  static func ms(_ duration: Duration) -> String {
    ms(Double(duration.components.seconds) + Double(duration.components.attoseconds) / 1e18) + " ms"
  }

  /// 单独量主线程上的几样（屏外、不上屏，几秒；值给 costs）
  @Test(.enabled(if: hitchProbe == "costs")) func costs() async throws {
    Prefs.registerDefaults()
    let board = NSPasteboard(name: .init("kitty-clothesline-hitch-\(UUID().uuidString)"))
    defer { board.releaseGlobally() }
    let screen = try #require(NSScreen.main)
    let scale = screen.backingScaleFactor
    let (scenarios, images) = Self.cases(on: screen)

    // 1. 单独量的几样（屏外、不上屏）
    var lines: [String] = []
    for (scenario, image) in zip(scenarios, images) {
      let frame = CGRect(
        x: 0, y: 0, width: min(scenario.pixels.width / scale, screen.frame.width * 0.8),
        height: min(scenario.pixels.height / scale, screen.frame.height * 0.8))
      let clock = ContinuousClock()
      let card = clock.measure {
        _ = FlyCard.cardImage(
          of: image, frame: frame, size: CGSize(width: 180, height: 120), backingScale: scale)
      }
      var png: Data?
      let encode = clock.measure { png = ScreenshotOutput.encode(image, scale: scale) }
      let size = png?.count ?? 0
      let paste = clock.measure {
        board.clearContents()
        board.setData(png, forType: .png)
      }
      let compose = clock.measure {
        _ = ShotHistory.compose(
          image,
          annotations: [
            Annotation(shape: .rectangle(CGRect(x: 40, y: 40, width: 300, height: 200)))
          ],
          scale: scale)
      }
      // 从截图历史拷贝一条没画标注的（晾衣绳单击）：原来读盘解码再编一遍 PNG，2026-12-11 起原图的 PNG 原样读
      let file = FileManager.default.temporaryDirectory.appending(
        path: "kitty-clothesline-hitch-\(UUID().uuidString).png")
      try png?.write(to: file)
      defer { try? FileManager.default.removeItem(at: file) }
      let reencode = clock.measure {
        let source = CGImageSourceCreateWithURL(file as CFURL, nil)
        let decoded = source.flatMap {
          CGImageSourceCreateImageAtIndex(
            $0, 0, [kCGImageSourceShouldCacheImmediately: true] as CFDictionary)
        }
        _ = decoded.flatMap { ScreenshotOutput.encode($0, scale: scale) }
      }
      let raw = clock.measure { _ = try? Data(contentsOf: file) }
      lines.append(
        "\(scenario.name)：起飞缩卡片图 \(Self.ms(card))、当场编 PNG（文件承诺被读）\(Self.ms(encode))"
          + "（\(size / 1024) KB）、写剪贴板 \(Self.ms(paste))、合成一个标注 \(Self.ms(compose))、"
          + "从历史拷贝：解码再编 \(Self.ms(reencode)) / 原样读 \(Self.ms(raw))")
    }
    for line in lines { print("clothesline-hitch 单项 \(line)") }

    // 飞行卡片每帧（屏外，照 FlyCard 的 TossCardView 摆：图 + shotCard，每帧换尺寸，33 帧从选区缩到落地那么大）：
    // 第一帧要把图交给图层（整张原图时要拷几十 MB），之后每帧排版、提交。原图和落地尺寸的缩略图各一遍
    for (scenario, image) in zip(scenarios, images) where !scenario.annotated {
      let points = CGSize(
        width: min(scenario.pixels.width / scale, screen.frame.width * 0.8),
        height: min(scenario.pixels.height / scale, screen.frame.height * 0.8))
      let frame = CGRect(origin: .zero, size: points)
      let full = FlyCard.visiblePart(of: image, frame: frame)
      let small = FlyCard.cardImage(
        of: image, frame: frame, size: CGSize(width: 180, height: 120), backingScale: scale)
      let clock = ContinuousClock()
      func redrawn(_ space: CGColorSpace, shrink: CGFloat = 1) -> (CGImage, Double) {
        let start = clock.now
        let width = Int(CGFloat(full.width) / shrink)
        let height = Int(CGFloat(full.height) / shrink)
        let context = CGContext(
          data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
          space: space,
          bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue
            | CGBitmapInfo.byteOrder32Little.rawValue)!
        context.interpolationQuality = .high
        context.draw(full, in: CGRect(x: 0, y: 0, width: width, height: height))
        let made = context.makeImage()!
        return (made, (clock.now - start) / .milliseconds(1))
      }
      let screenSpace = screen.colorSpace?.cgColorSpace ?? CGColorSpace(name: CGColorSpace.sRGB)!
      let (same, sameMs) = redrawn(full.colorSpace!)
      let (native, nativeMs) = redrawn(screenSpace)
      let (srgb, srgbMs) = redrawn(CGColorSpace(name: CGColorSpace.sRGB)!)
      let (half, halfMs) = redrawn(full.colorSpace!, shrink: 2)
      // 同真截屏：整屏是屏幕的色彩空间（ScreenCaptureKit 默认），框选出来的是它的一块 cropping
      let wide = CGContext(
        data: nil, width: full.width + 40, height: full.height + 40, bitsPerComponent: 8,
        bytesPerRow: 0, space: screenSpace,
        bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue
          | CGBitmapInfo.byteOrder32Little.rawValue)!
      wide.draw(native, in: CGRect(x: 20, y: 20, width: full.width, height: full.height))
      let cropped = wide.makeImage()!.cropping(
        to: CGRect(x: 20, y: 20, width: full.width, height: full.height))!
      print(
        String(
          format: "clothesline-hitch 重画一份 %@：同色彩空间 %.1f ms、屏幕的 %.1f ms、sRGB %.1f ms、半分辨率 %.1f ms",
          scenario.name, sameMs, nativeMs, srgbMs, halfMs))
      var parts: [String] = []
      for (label, shown) in [
        ("原图", full), ("重画同色彩空间", same),
        ("重画成屏幕色彩空间", native), ("屏幕色彩空间裁出来的", cropped), ("重画 sRGB", srgb),
        ("半分辨率", half), ("缩略图", small),
      ] {
        let state = FlightState()
        state.size = points
        let host = NSHostingView(rootView: FlightCard(image: shown, state: state))
        let size = CGSize(width: points.width + 80, height: points.height + 80)
        host.frame = CGRect(origin: .zero, size: size)
        let window = NSWindow(
          contentRect: CGRect(origin: CGPoint(x: -20000, y: -20000), size: size),
          styleMask: .borderless, backing: .buffered, defer: false)
        window.isReleasedWhenClosed = false
        window.isOpaque = false
        window.backgroundColor = .clear
        window.contentView = host
        window.orderFrontRegardless()
        var times: [Double] = []
        for index in 0...33 {
          let grown = 1 - pow(1 - Double(index) / 33, 3)
          state.size = CGSize(
            width: points.width + (180 - points.width) * grown,
            height: points.height + (120 - points.height) * grown)
          state.shown = index > 0
          let start = clock.now
          host.needsLayout = true
          host.layoutSubtreeIfNeeded()
          host.displayIfNeeded()
          CATransaction.flush()
          times.append((clock.now - start) / .milliseconds(1))
        }
        window.close()
        let rest = times.dropFirst().sorted()
        parts.append(
          String(
            format: "%@ 第一帧 %.1f ms、之后中位 %.2f ms、最大 %.1f ms", label, times[0],
            rest[rest.count / 2], rest.last ?? 0))
      }
      print("clothesline-hitch 飞行卡片 \(scenario.name)：\(parts.joined(separator: "；"))")
    }

  }

  @Test(.enabled(if: hitchProbe == "1")) func measure() async throws {
    Prefs.registerDefaults()
    let root = FileManager.default.temporaryDirectory.appending(
      path: "kitty-clothesline-hitch-\(UUID().uuidString)")
    let suite = "kitty-test-\(UUID().uuidString)"
    let defaults = try #require(UserDefaults(suiteName: suite))
    let board = NSPasteboard(name: .init("kitty-clothesline-hitch-\(UUID().uuidString)"))
    defer {
      try? FileManager.default.removeItem(at: root)
      defaults.removePersistentDomain(forName: suite)
      board.releaseGlobally()
      ShotThumbnails.shared.clear()
    }
    defaults.set(true, forKey: Prefs.shotHistory)
    let history = try ShotHistory(
      db: Database(path: ":memory:"), directory: root.appending(path: "shots"))
    history.defaults = defaults
    try #require(history.isOn, "Dev 版的截图功能关着（设置 › 通用 › 功能），绳子不接截图")
    let screen = try #require(NSScreen.main)
    let scale = screen.backingScaleFactor
    var (scenarios, images) = Self.cases(on: screen)
    // 真截屏一张（只在内存里，飞完就丢；要 Dev 版有「屏幕录制」授权）：真的色彩空间决定第一帧要不要换色
    if Permissions.isScreenRecordingAllowed,
      let shot = try? await ScreenCapture.freeze().first(where: { $0.screen == screen })
    {
      let real = shot.image
      let crop = try #require(
        real.cropping(
          to: CGRect(
            x: real.width / 10, y: real.height / 10, width: real.width * 8 / 10,
            height: real.height * 8 / 10)))
      let screenSpace = screen.colorSpace?.cgColorSpace
      print(
        "clothesline-hitch 真截屏的色彩空间 \(real.colorSpace?.name as String? ?? "?")，"
          + "屏幕的 \(screenSpace?.name as String? ?? "?")，"
          + "相同 \(real.colorSpace.map { space in screenSpace.map { CFEqual(space, $0) } ?? false } ?? false)"
      )
      scenarios.append(
        Scenario(name: "真截屏（整屏的八成）", pixels: CGSize(width: crop.width, height: crop.height)))
      images.append(crop)
    }

    // 2. 屏上走一遍
    let line = Clothesline(history: history)
    line.placement = { .clothesline }
    line.reducesMotion = { false }
    line.start()
    defer { line.stop() }
    let ticks = Ticks()
    ticks.start(on: screen)
    defer { ticks.stop() }
    line.prepare(on: screen)
    try? await Task.sleep(for: .milliseconds(1200))

    var report: [String] = []
    for (scenario, image) in zip(scenarios, images) {
      var events: [(String, CFTimeInterval)] = []
      let id = UUID()
      let pixels = scenario.pixels
      // 选区：屏幕中间，点尺寸照像素 ÷ 倍率、不超过屏幕的八成（长截图只露开头那一屏，同 FlyCard.visiblePart）
      let points = CGSize(
        width: min(pixels.width / scale, screen.frame.width * 0.8),
        height: min(pixels.height / scale, screen.frame.height * 0.8))
      let frame = CGRect(
        x: screen.frame.midX - points.width / 2, y: screen.frame.minY + 120,
        width: points.width, height: points.height)
      let annotations =
        scenario.annotated
        ? [Annotation(shape: .rectangle(CGRect(x: 40, y: 40, width: 300, height: 200)))] : []
      let composed =
        scenario.annotated
        ? ShotHistory.compose(image, annotations: annotations, scale: scale) : image
      try? await Task.sleep(for: .milliseconds(300))

      let begin = CACurrentMediaTime()
      // 同 AppDelegate.captured：先要落点、绳子先下来、起飞时 expect、FlyCard.fly
      guard let slot = line.slot(for: pixels, id: id, on: screen) else {
        Issue.record("\(scenario.name)：绳子没给落点")
        continue
      }
      line.prepare(on: screen)
      let expected = line.expect(id, pixels: pixels, on: screen)
      var caughtAt: CFTimeInterval?
      let toss = FlyCard.Catch(offset: expected.offset) { image, top, velocity, landing in
        let at = CACurrentMediaTime()
        expected.onCatch(image, top, velocity, landing)
        caughtAt = at
        events.append(("接住（catchCard \(Self.ms(CACurrentMediaTime() - at)) ms）", at))
      }
      let flight = FlyCard.fly(composed, from: frame, to: slot, toss: toss)
      events.append(("起飞（同步 \(Self.ms(CACurrentMediaTime() - begin)) ms）", begin))

      // 同 output(.copy)：主线程外编 PNG → 记历史（并行）→ 写剪贴板 → land → 等历史记好挂上
      guard let png = await ScreenshotOutput.png(composed, scale: scale) else {
        Issue.record("\(scenario.name)：编码失败")
        continue
      }
      events.append(("编好 PNG", CACurrentMediaTime()))
      let remembered = Task {
        await history.record(
          image, png: scenario.annotated ? nil : png, composed: composed, scale: scale,
          annotations: annotations, source: "Probe", frame: frame, id: id)
      }
      Task {
        _ = await remembered.value
        events.append(("历史记好", CACurrentMediaTime()))
      }
      let pasteAt = CACurrentMediaTime()
      board.clearContents()
      board.setData(png, forType: .png)
      events.append(("写剪贴板（\(Self.ms(CACurrentMediaTime() - pasteAt)) ms）", pasteAt))
      // 剪贴板历史存图（ImageStore.save，主线程外写一份 PNG）
      _ = await ShotHistory.write(png, to: root.appending(path: "clip-\(id.uuidString).png"))
      flight.land(.copied, announces: false)
      let peg = Clothesline.pegWhenRecorded(
        remembered, warm: { await line.warm($0) },
        peg: { id in
          let at = CACurrentMediaTime()
          line.peg(id, on: screen)
          events.append(("换掉占位（peg \(Self.ms(CACurrentMediaTime() - at)) ms）", at))
        })
      peg()
      try? await Task.sleep(for: .milliseconds(2600))

      let caught = caughtAt ?? begin + FlyCard.Toss.duration
      let all = ticks.gaps(from: begin - 0.05, to: CACurrentMediaTime())
      let typical = all.map(\.ms).sorted()[all.count / 2]
      let flying = all.filter { $0.end <= caught + 0.02 }
      let swinging = all.filter { $0.end > caught + 0.02 }
      let stalls = all.filter { $0.ms > typical * 1.5 }
      func worst(_ gaps: [(end: CFTimeInterval, ms: Double)]) -> String {
        String(format: "%.1f", gaps.map(\.ms).max() ?? 0)
      }
      let timeline = events.sorted { $0.1 < $1.1 }
        .map { "\($0.0) @\(Self.ms($0.1 - begin))" }.joined(separator: "，")
      let stuck = stalls.map { String(format: "%.0f ms @%.0f", $0.ms, ($0.end - begin) * 1000) }
        .joined(separator: "，")
      report.append(
        "\(scenario.name)：一拍 \(String(format: "%.1f", typical)) ms；飞行中最长 \(worst(flying)) ms、"
          + "接住后最长 \(worst(swinging)) ms；卡了 \(stalls.count) 拍（\(stuck)）；时间线：\(timeline)")
      line.unpeg(id)
      try? await Task.sleep(for: .milliseconds(500))
    }
    for line in report { print("clothesline-hitch 屏上 \(line)") }
  }
}
