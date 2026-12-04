// 一个录音 / 视频的文字稿（插件「转文字」第 2 批，拍板 T5 / T6 / E1）：文字稿窗口看的就是它——转到哪了、文字稿、
// 播放到哪段、查找、导出。转文字本身由 TranscribeCenter 排队做（一次一个），做完把结果放回这里。
// 播放用 AVPlayer（音频、视频都只放声音；看画面去 QuickTime Player），每 0.25 秒更新当前时刻、亮当前那段（T6）。

import AVFoundation
import AppKit
import Observation

@MainActor @Observable final class TranscriptDocument: Identifiable {
  enum State: Equatable {
    /// 刚打开、正在看旁边有没有转过的那份
    case loading
    /// 排着队（前面还有几个）
    case queued(Int)
    /// 正在转（0–1）
    case running(Double)
    /// 正在下载语言模型（0–1）
    case downloading(Double)
    /// 这种语言的模型没装：等用户点「下载」
    case needsDownload(Locale)
    case ready
    case failed(Transcriber.Failure)
  }

  let media: URL
  var id: URL { media }
  var state: State = .loading
  /// 转好的（或转到一半已经出来的段）
  var transcript: Transcript?
  /// 转到一半时已经出来的段（转完换成 transcript）
  var partial: [Transcript.Segment] = []
  /// 存在哪（旁边的 .md，或数据目录里那份）
  var saved: URL?
  /// 那份 .md 上次读进来 / 写出去时的修改时间：大模型那几步开始前比一下，别处改过就先读回来（不拿旧的盖掉）
  @ObservationIgnored var savedModified: Date?
  /// 正在存的那一次（几次存一个接一个）
  @ObservationIgnored var saving: Task<Void, Never>?
  /// 识别用的语言
  var locale: Locale?
  /// 文件里有几条音轨、这次读哪条
  var trackCount = 1
  var track: Transcriber.Track = .first
  /// 「听起来是英文」：转完前 30 秒像另一种装好的语言时给出它，用户关掉或重转后清掉
  var suggestion: Locale?
  /// 查找框里的字（空 = 不在找）
  var query = ""
  /// 正在播放到的时刻、在不在放
  var now: Double = 0
  var isPlaying = false

  // MARK: 大模型那几步（第 4 批，TranscriptAI）

  enum Page: Hashable { case transcript, summary }
  /// 窗口里看的是文字稿还是总结
  var page = Page.transcript

  enum Step: Equatable { case correct, summarize, translate }
  enum AIWork: Equatable {
    /// 纠错：几组里做完了几组
    case correcting(done: Int, total: Int)
    case summarizing
    /// 翻译：几组里做完了几组
    case translating(done: Int, total: Int)
    /// 撤回纠错后正在存
    case saving
  }
  /// 正在跑的大模型那一步
  var aiWork: AIWork?
  /// 上一次没成的那一步和原因（窗口里一条，能重试）
  var aiFailure: (step: Step, message: String)?
  /// 纠错前的那几段（下标 → 原样，带逐字时间）：标出改过的字、撤回；窗口关掉就不记了（.md 里只存改好的）
  var originals: [Int: Transcript.Segment] = [:]
  /// 正在出的总结
  var summaryDraft: String?
  /// 这次总结的附注：太长只总结到哪（秒）、输出到上限被截断了
  var summaryUntil: Double?
  var summaryTruncated = false
  /// 窗口里临时换的大模型服务（id）；nil = 第一个
  var serviceID: String?
  @ObservationIgnored var aiTask: Task<Void, Never>?

  @ObservationIgnored private var player: AVPlayer?
  @ObservationIgnored private var observer: Any?
  @ObservationIgnored private var end: (any NSObjectProtocol)?

  init(media: URL) {
    self.media = media
  }

  var title: String { media.deletingPathExtension().lastPathComponent }

  /// 换上从 .md 读进来的文字稿：带「纠错前」的那几段记进 originals（标出改过的字、能撤回），文字稿里的那一项去掉
  /// （存盘时 TranscribeCenter 再按 originals 写回去）
  func adopt(_ transcript: Transcript) {
    var transcript = transcript
    var originals: [Int: Transcript.Segment] = [:]
    for i in transcript.segments.indices {
      guard let original = transcript.segments[i].original else { continue }
      var before = transcript.segments[i]
      before.text = original
      before.original = nil
      before.words = []
      originals[i] = before
      transcript.segments[i].original = nil
    }
    self.transcript = transcript
    self.originals = originals
  }

  /// 存进 .md 的样子：originals 里的原文写进各段的 original
  var transcriptToSave: Transcript? {
    guard var transcript else { return nil }
    for (i, before) in originals where transcript.segments.indices.contains(i) {
      transcript.segments[i].original = before.text
    }
    return transcript
  }

  /// 有没有翻译过（哪怕只有一段有译文）
  var hasTranslations: Bool { transcript?.segments.contains { $0.translation != nil } == true }

  /// 窗口里列的段：转完用文字稿的，转到一半用已经出来的
  var segments: [Transcript.Segment] { transcript?.segments ?? partial }

  /// 文件的时长（打开时先读出来；转好以后用文字稿记的）
  var mediaDuration: Double = 0
  var duration: Double { transcript?.duration ?? mediaDuration }

  /// 现在播到的那一段（亮它）
  var currentIndex: Int? {
    guard isPlaying || now > 0 else { return nil }
    return segments.lastIndex { $0.start <= now + 0.05 }
  }

  /// 查找：每段里有没有这几个字（不分大小写）；空查询返回 nil
  var matches: [Int]? {
    let q = query.trimmingCharacters(in: .whitespaces)
    guard !q.isEmpty else { return nil }
    return segments.indices.filter { segments[$0].text.localizedCaseInsensitiveContains(q) }
  }

  // MARK: - 播放

  func playOrPause() {
    let player = ensurePlayer()
    if isPlaying {
      player.pause()
    } else {
      // 放完了再按：从头放（AVPlayer 停在结尾不会自己倒回去）
      if let item = player.currentItem, item.duration.isNumeric,
        item.currentTime() >= item.duration - CMTime(seconds: 0.1, preferredTimescale: 600)
      {
        player.seek(to: .zero)
        now = 0
      }
      player.play()
    }
    isPlaying.toggle()
  }

  /// 点一段前面的时间：从那里开始放
  func play(from seconds: Double) {
    let player = ensurePlayer()
    player.seek(
      to: CMTime(seconds: seconds, preferredTimescale: 600), toleranceBefore: .zero,
      toleranceAfter: .zero)
    now = seconds
    player.play()
    isPlaying = true
  }

  func stopPlaying() {
    player?.pause()
    isPlaying = false
  }

  private func ensurePlayer() -> AVPlayer {
    if let player { return player }
    let player = AVPlayer(url: media)
    observer = player.addPeriodicTimeObserver(
      forInterval: CMTime(seconds: 0.25, preferredTimescale: 600), queue: .main
    ) { [weak self] time in
      MainActor.assumeIsolated {
        guard let self else { return }
        self.now = time.seconds
        if let item = self.player?.currentItem, item.duration.isNumeric, time >= item.duration {
          self.isPlaying = false
        }
      }
    }
    // 放到结尾：按钮回到「播放」
    end = NotificationCenter.default.addObserver(
      forName: AVPlayerItem.didPlayToEndTimeNotification, object: player.currentItem, queue: .main
    ) { [weak self] _ in
      MainActor.assumeIsolated { self?.isPlaying = false }
    }
    self.player = player
    return player
  }

  /// 窗口关掉：停掉播放、放掉播放器，停掉大模型那一步（纠错已经改好的照样存）
  func close() {
    aiTask?.cancel()
    if let observer { player?.removeTimeObserver(observer) }
    if let end { NotificationCenter.default.removeObserver(end) }
    player?.pause()
    player = nil
    observer = nil
    end = nil
    isPlaying = false
  }

  // MARK: - 导出

  enum Format: CaseIterable {
    case text, markdown, srt, vtt
    /// 有译文时（第 6 批）：原文下面跟着译文的字幕、只要译文的字幕
    case bilingualSRT, translatedSRT

    /// 只在翻译过时出现在「导出」菜单里
    var needsTranslation: Bool { self == .bilingualSRT || self == .translatedSRT }

    var fileExtension: String {
      switch self {
      case .text: "txt"
      case .markdown: "md"
      case .srt, .bilingualSRT, .translatedSRT: "srt"
      case .vtt: "vtt"
      }
    }

    var title: LocalizedStringResource {
      switch self {
      case .text: "纯文本（.txt）"
      case .markdown: "Markdown（.md）"
      case .srt: "字幕（.srt）"
      case .vtt: "网页字幕（.vtt）"
      case .bilingualSRT: "双语字幕（.srt）"
      case .translatedSRT: "只要译文的字幕（.srt）"
      }
    }
  }

  /// 导出的内容（纯函数一样只看 transcript）
  func exported(_ format: Format, language: String) -> String? {
    guard let transcript else { return nil }
    switch format {
    case .text: return transcript.plainText
    case .markdown: return transcript.markdown(title: title, language: language)
    case .srt: return transcript.srt()
    case .vtt: return transcript.vtt()
    case .bilingualSRT: return transcript.srt(.both)
    case .translatedSRT: return transcript.srt(.translation)
    }
  }
}
