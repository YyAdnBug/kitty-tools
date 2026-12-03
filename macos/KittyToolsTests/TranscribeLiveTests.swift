// 转文字的按需实录自检（插件「转文字」第 1 批，2026-12-03）：拿一个真的录音 / 视频文件走一遍产品里的识别引擎
// （Transcriber），报告用时、段数、字数、倍速，存一份 .md 和 .srt 到同一个临时目录看样子；再验取消：开转 1 秒后取消，
// 要抛 cancelled、不留半截。要 macOS 26 起的 Apple 芯片 Mac；语言模型没装就跳过（不替你下载）。文件写绝对路径：
//   TEST_RUNNER_KITTY_LIVE_TRANSCRIBE=/path/to/录音.m4a xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
//     test -only-testing:KittyToolsTests/TranscribeLiveTests
// 另加 TEST_RUNNER_KITTY_LIVE_TRANSCRIBE_LOCALE=en-US 换语言（默认 zh-CN）。不碰偏好、不登记别的语言。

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
}
