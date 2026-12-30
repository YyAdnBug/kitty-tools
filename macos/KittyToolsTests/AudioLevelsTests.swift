// 刘海岛跳动条跟着声音跳（Shell/AudioBands.swift、AudioLevels.swift）：高低怎么算、听哪几个进程。真的去听要授权、要出声，见 liveListens()。

import AppKit
import Foundation
import Testing

@testable import KittyTools

@MainActor struct AudioLevelsTests {
  /// 一段纯音过一遍，出五段的响度
  private func loudness(_ hz: Double, volume: Float = 0.5, rate: Double = 48000) -> SIMD8<Float> {
    var bands = AudioBands(sampleRate: rate)
    let samples = (0..<Int(rate / 2)).map { volume * Float(sin(2 * .pi * hz * Double($0) / rate)) }
    samples.withUnsafeBufferPointer { bands.feed($0) }
    return bands.take()
  }

  @Test func tonesLandInTheirBand() {
    for band in 0..<5 {
      let heard = loudness(Double(AudioBands.centers[band]))
      #expect((0..<5).max { heard[$0] < heard[$1] } == band)
    }
    // 蓝牙通话那种 8 kHz：最高一段的中心越过一半，不能发散
    #expect(loudness(1000, rate: 8000).sum() < 5)
  }

  @Test func takeStartsOver() {
    var bands = AudioBands(sampleRate: 48000)
    #expect(bands.take() == .zero)
    [Float](repeating: 0, count: 512).withUnsafeBufferPointer { bands.feed($0) }
    #expect(bands.take() == .zero)
    // 坏样本之后还能接着听
    [Float.nan, 1].withUnsafeBufferPointer { bands.feed($0) }
    #expect(bands.take() == .zero)
    let tone = (0..<4800).map { Float(sin(Double($0) * 0.1)) }
    tone.withUnsafeBufferPointer { bands.feed($0) }
    #expect(bands.take().sum() > 0.1)
  }

  @Test func barsFollowLoudness() {
    var bars = BarLevels()
    // 只有低音：正中那根最高、到顶
    var bass = SIMD8<Float>.zero
    bass[0] = 0.3
    var heights = bars.step(bass)
    #expect(heights.count == 5 && heights[2] == 1 && heights[2] == heights.max())
    // 一下子没声了：慢慢落，不是一拍到底
    let after = bars.step(.zero)
    #expect(after[2] < heights[2] && after[2] > 0.5)
    for _ in 0..<10 { heights = bars.step(.zero) }
    #expect(heights.allSatisfy { abs($0 - heights[0]) < 0.001 && $0 > 0 })
    // 音量小十倍的歌一样到顶（和自己最近最响的比）；底噪不放大
    var soft = BarLevels()
    #expect(soft.step(bass / 10)[2] == 1)
    var hiss = BarLevels()
    #expect(hiss.step(SIMD8(repeating: 0.0002)).allSatisfy { $0 < 0.3 })
  }

  @Test func picksThePlayingAppsProcesses() {
    let processes = [
      AudioLevels.Process(
        object: 1, bundleID: "com.apple.Music",
        executable: "/System/Applications/Music.app/Contents/MacOS/Music"),
      AudioLevels.Process(
        object: 9, bundleID: "",
        executable:
          "/Applications/Google Chrome.app/Contents/Frameworks/Helper.app/Contents/MacOS/Helper"),
      AudioLevels.Process(
        object: 3, bundleID: "com.google.Chrome",
        executable: "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"),
      AudioLevels.Process(
        object: 4, bundleID: "com.apple.WebKit.GPU",
        executable: "/System/Library/Frameworks/WebKit.framework/x"),
      AudioLevels.Process(
        object: 5, bundleID: "us.zoom.xos", executable: "/Applications/Google Chrome.app.backup/x"),
    ]
    func pick(_ id: String, _ parent: String?, _ bundle: String?) -> [UInt32] {
      AudioLevels.pick(
        processes, source: AudioLevels.Source(bundleID: id, parentBundleID: parent, track: 0),
        bundle: bundle)
    }
    #expect(pick("com.apple.Music", nil, nil) == [1])
    // 浏览器：出声的辅助进程住在它的包里
    #expect(pick("com.google.Chrome", nil, "/Applications/Google Chrome.app") == [3, 9])
    #expect(pick("com.google.Chrome", nil, "/Applications/Google Chrome.app/") == [3, 9])
    // Safari 报的是网页进程
    #expect(pick("com.apple.WebKit.GPU", "com.apple.Safari", "/Applications/Safari.app") == [4])
    #expect(pick("com.nobody", nil, nil).isEmpty)
  }

  @Test func listensOnlyWhilePlaying() {
    var snapshot = NowPlayingSnapshot(
      bundleID: "com.apple.Music", title: "t", rate: 1, isPlaying: true, canPrevious: false,
      canNext: false, canSeek: false)
    #expect(NowPlaying.audible(snapshot, track: nil)?.app == "com.apple.Music")
    snapshot.rate = 0
    #expect(NowPlaying.audible(snapshot, track: nil) == nil)
    snapshot.rate = 1
    snapshot.isPlaying = false
    #expect(NowPlaying.audible(snapshot, track: nil) == nil)
  }

  /// 实机自检（按需，约 10 秒，TEST_RUNNER_KITTY_LIVE_BARS=1；**跑之前先跟用户说**）：小声放一段系统铃声，真的去听放它的那个进程，
  /// 看条动没动、放完停手。第一次跑会弹 Dev 版的「系统录音」授权框，要有人点「允许」；听着时屏幕角上有系统的录音标记，
  /// 左下角一扇 18 × 14 的小窗口。改了 AudioLevels.swift 后、每个 macOS 大版本跑一遍；grep「live-bars」
  @Test(.enabled(if: ProcessInfo.processInfo.environment["KITTY_LIVE_BARS"] != nil))
  func liveListens() async throws {
    func play() throws -> Process {
      try Process.run(
        URL(filePath: "/usr/bin/afplay"),
        arguments: [
          "-v", "0.05",
          "/System/Library/PrivateFrameworks/ToneLibrary.framework/Versions/A/Resources/Ringtones/Playtime.m4r",
        ])
    }
    let window = NSPanel(
      contentRect: CGRect(origin: .zero, size: IslandBarsView.size),
      styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
    let view = IslandBarsView(frame: CGRect(origin: .zero, size: IslandBarsView.size))
    window.contentView = view
    window.ignoresMouseEvents = true
    window.orderFrontRegardless()
    defer { window.close() }
    // afplay 没有 bundle id：按「住在 /usr/bin 里」认它，走的是和浏览器辅助进程同一条
    let levels = AudioLevels(bundlePath: { _ in "/usr/bin" })
    var player = try play()
    defer { player.terminate() }
    levels.source = AudioLevels.Source(bundleID: "test.nobody", parentBundleID: nil, track: 0)
    view.update(moving: true, animate: false, color: .white)
    levels.setViewer(view, wants: true)
    let began = ContinuousClock.now
    while levels.levels == nil, began.duration(to: .now) < .seconds(60) {
      if !player.isRunning { player = try play() }
      try await Task.sleep(for: .milliseconds(100))
    }
    print("live-bars 等到第一拍用了 \(began.duration(to: .now))")
    var seen: [[CGFloat]] = []
    // 听着时整个进程用掉多少 CPU（只有 -O 的数算数）
    let (cpu, from) = (clock(), ContinuousClock.now)
    for _ in 0..<60 {
      if let now = levels.levels { seen.append(now) }
      try await Task.sleep(for: .milliseconds(50))
    }
    let used = Double(clock() - cpu) / Double(CLOCKS_PER_SEC)
    let share = used / (from.duration(to: .now) / .seconds(1)) * 100
    print("live-bars CPU \(share)% 一个核")
    for row in seen {
      print("live-bars", row.map { String(format: "%.2f", $0) }.joined(separator: " "))
    }
    #expect(Set(seen.map { $0[2] }).count > 5, "条没跳起来：没点「允许」，或者听不到")
    #expect(!levels.hearsNothing)
    levels.source = nil
    try await Task.sleep(for: .seconds(2))
    #expect(levels.levels == nil)
  }

  /// 条照听来的高低画；没在听时摆静止的样子，图层上没有循环动画
  @Test func barsDrawWhatTheyAreGiven() throws {
    let view = IslandBarsView(frame: .zero)
    view.update(moving: true, color: .white)
    let bars = try #require(view.layer?.sublayers)
    let still = bars.map(\.bounds.height)
    #expect(still.max() == IslandBarsView.size.height)
    #expect(bars.allSatisfy { $0.animationKeys() == nil })
    view.show([0, 0.5, 1, 0.5, 0])
    // 最矮是一个圆点，不会比宽还矮
    #expect(bars.map(\.bounds.height) == [2, 7, 14, 7, 2])
    view.show(nil)
    #expect(bars.map(\.bounds.height) == still)
    view.update(moving: false, color: .white)
    #expect(bars.map(\.bounds.height) != still)
  }
}
