// 转文字的按需实录自检（插件「转文字」第 1 批，2026-12-03）：拿一个真的录音 / 视频文件走一遍产品里的识别引擎
// （Transcriber），报告用时、段数、字数、倍速，存一份 .md 和 .srt 到同一个临时目录看样子；再验取消：开转 1 秒后取消，
// 要抛 cancelled、不留半截。要 macOS 26 起的 Apple 芯片 Mac；语言模型没装就跳过（不替你下载）。文件写绝对路径：
//   TEST_RUNNER_KITTY_LIVE_TRANSCRIBE=/path/to/录音.m4a xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
//     test -only-testing:KittyToolsTests/TranscribeLiveTests
// 另加 TEST_RUNNER_KITTY_LIVE_TRANSCRIBE_LOCALE=en-US 换语言（默认 zh-CN）。不碰偏好、不登记别的语言。
// 第 5 批另验边录边转的整条路（liveCaptionsPipeline）：把文件切成 1024 帧一块（录屏管线的块大小：换成 16 kHz 带零头，
// 12-07 曾因此隔几块空一个点、只出单字），当成麦克风采集的样本喂进 LiveTranscriber（16 kHz 换算、分析器、定稿、时间换算），
// 中间假装暂停 100 s，查换回文件时间后首尾对得上、不重叠、没被切成零碎的单字。

import AVFoundation
import Foundation
import Testing

@testable import KittyTools

nonisolated private let livePath = ProcessInfo.processInfo.environment["KITTY_LIVE_TRANSCRIBE"]
nonisolated private let liveLocale =
  ProcessInfo.processInfo.environment["KITTY_LIVE_TRANSCRIBE_LOCALE"] ?? "zh-CN"

@Suite(.enabled(if: livePath != nil), .serialized)
struct TranscribeLiveTests {
  @Test func transcribeFile() async throws {
    guard #available(macOS 26, *), Transcriber.isAvailable else {
      print("transcribe-live: 这台 Mac 不支持，跳过")
      return
    }
    let url = URL(fileURLWithPath: try #require(livePath))
    let locale = try #require(await Transcriber.locale(for: Locale(identifier: liveLocale)))
    guard await Transcriber.isReady(locale) else {
      print("transcribe-live: \(locale.identifier) 的语言模型没装，跳过（不替你下载）")
      return
    }
    let started = Date()
    var first: Double?
    var updates = 0
    let transcript = try await Transcriber.transcribe(
      url, locale: locale,
      progress: { _ in updates += 1 },
      segment: { _ in if first == nil { first = Date().timeIntervalSince(started) } })
    let wall = Date().timeIntervalSince(started)
    let chars = transcript.segments.reduce(0) { $0 + $1.text.count }
    print(
      "transcribe-live: \(url.lastPathComponent) 时长 \(Int(transcript.duration)) s，用时 \(String(format: "%.1f", wall)) s"
        + "（\(Int(transcript.duration / max(wall, 0.01))) 倍速），第一段 \(String(format: "%.2f", first ?? -1)) s，"
        + "\(transcript.segments.count) 段 \(chars) 字，进度回调 \(updates) 次")
    #expect(!transcript.segments.isEmpty)
    #expect(transcript.duration > 0)
    #expect(transcript.segments.allSatisfy { $0.end >= $0.start && $0.start >= 0 })
    #expect(transcript.segments.contains { !$0.words.isEmpty })
    let out = URL.temporaryDirectory.appending(path: "kitty-transcribe-live")
    try FileManager.default.createDirectory(at: out, withIntermediateDirectories: true)
    let name = url.deletingPathExtension().lastPathComponent
    try transcript.markdown(title: name, language: locale.identifier).write(
      to: out.appending(path: "\(name).md"), atomically: true, encoding: .utf8)
    try transcript.srt().write(
      to: out.appending(path: "\(name).srt"), atomically: true, encoding: .utf8)
    print("transcribe-live: 样子在 \(out.path)")
  }

  @Test func cancelLeavesNothing() async throws {
    guard #available(macOS 26, *), Transcriber.isAvailable else { return }
    let url = URL(fileURLWithPath: try #require(livePath))
    let locale = try #require(await Transcriber.locale(for: Locale(identifier: liveLocale)))
    guard await Transcriber.isReady(locale) else { return }
    let task = Task { try await Transcriber.transcribe(url, locale: locale) }
    try await Task.sleep(for: .seconds(1))
    task.cancel()
    do {
      _ = try await task.value
      Issue.record("取消后还是转完了（文件太短？）")
    } catch let failure as Transcriber.Failure {
      #expect(failure == .cancelled)
    }
  }

  @Test func liveCaptionsPipeline() async throws {
    guard #available(macOS 26, *), Transcriber.isAvailable else { return }
    let url = URL(fileURLWithPath: try #require(livePath))
    let locale = try #require(await Transcriber.locale(for: Locale(identifier: liveLocale)))
    guard await Transcriber.isReady(locale) else { return }
    let file = try AVAudioFile(forReading: url)
    let format = file.processingFormat
    let duration = Double(file.length) / format.sampleRate
    let live = LiveTranscriber(sources: [.microphone])
    let started = Date()
    try await live.start(locale: locale)
    // 主机时钟：从现在起；读到 pauseAt 秒时假装暂停 100 s
    let base = AVAudioTime.seconds(forHostTime: mach_absolute_time())
    let pauseAt = min(20, duration / 2)
    var offset = 0.0
    live.timeline.began(at: base - live.origin)
    let chunk: AVAudioFrameCount = 1024
    var read = 0.0
    while file.framePosition < file.length {
      let buffer = try #require(AVAudioPCMBuffer(pcmFormat: format, frameCapacity: chunk))
      try file.read(into: buffer, frameCount: chunk)
      if read >= pauseAt, offset == 0 {
        live.timeline.paused(at: base + read - live.origin)
        offset = 100
        live.timeline.began(at: base + read + offset - live.origin)
      }
      // 同只录麦克风的采集会话交过来的样子（第七轮体检 N8 起不再有 AVAudioEngine 的 tap）
      live.hooks.listen(
        try #require(TranscriptTests.sampleBuffer(buffer, at: base + read + offset)), true)
      read += Double(buffer.frameLength) / format.sampleRate
    }
    let segments = await live.finish()
    let wall = Date().timeIntervalSince(started)
    print(
      "transcribe-live: 边录边转 \(segments.count) 段 \(segments.reduce(0) { $0 + $1.text.count }) 字，"
        + "时长 \(Int(duration)) s，用时 \(String(format: "%.1f", wall)) s，最后一段到 "
        + "\(String(format: "%.1f", segments.last?.end ?? -1)) s")
    for segment in segments.prefix(3) {
      print("transcribe-live:   [\(Transcript.stamp(segment.start))] \(segment.text)")
    }
    #expect(!segments.isEmpty)
    #expect(segments.allSatisfy { $0.start >= 0 && $0.end >= $0.start && $0.end <= duration + 1 })
    #expect(zip(segments, segments.dropFirst()).allSatisfy { $0.start <= $1.start })
    #expect((segments.last?.end ?? 0) > duration - 15)
    // 每段平均至少 4 个字：块和块之间留了缝时一句被切成几十毫秒一截，出来的全是单字
    #expect(segments.reduce(0) { $0 + $1.text.count } >= segments.count * 4)
  }

  /// 一块声音都没来、两路里有一路没来：收尾都要马上回来（对标排查 dictation-A1：原来永远不回来）。不开麦、不读文件
  @Test func finishReturnsWithoutSound() async throws {
    guard #available(macOS 26, *), Transcriber.isAvailable else { return }
    let locale = try #require(await Transcriber.locale(for: Locale(identifier: liveLocale)))
    guard await Transcriber.isReady(locale) else { return }
    let format = try #require(AVAudioFormat(standardFormatWithSampleRate: 48_000, channels: 1))
    for (sources, feeds) in [([.microphone], false), ([.microphone, .system], true)]
      as [(Set<LiveTranscriber.Source>, Bool)]
    {
      let live = LiveTranscriber(sources: sources)
      try await live.start(locale: locale)
      if feeds {
        let buffer = try #require(AVAudioPCMBuffer(pcmFormat: format, frameCapacity: 1024))
        buffer.frameLength = 1024
        live.hooks.listen(
          try #require(TranscriptTests.sampleBuffer(buffer, at: LiveTimeline.now)), true)
      }
      let started = ContinuousClock.now
      _ = await live.finish()
      let took = ContinuousClock.now - started
      print("transcribe-live: \(sources.count) 路、没来声音，收尾用了 \(took)")
      #expect(took < .seconds(5))
    }
  }
}
