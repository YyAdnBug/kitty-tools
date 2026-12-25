// 转文字（插件，2026-12-03）的纯函数：清理格式、长段拆开、时间写法、.md 存了再读回来、字幕切法（7 秒、两行、
// 不切开词、句末断、中文末尾不留逗号句号）、没有逐字时间时按字数均分、SRT / VTT 的写法、「听起来是英文」、存哪；
// 第 4 批的大模型那几步（TranscriptAI）：挑服务、词表、纠错的分组 / 编号 / 对回去 / 收不收 / 标哪几个字、总结发多少和示例；
// 第 5 批边录边转：样本换成 16 kHz 单声道、主机时刻换成文件时刻（暂停不算）、说话人写进 .md 再读回来。
// 识别引擎本身另有按需的实录自检 TranscribeLiveTests。

import AVFoundation
import Foundation
import Speech
import Testing

@testable import KittyTools

struct TranscriptTests {
  /// 一段带逐字时间的中文：每个字 0.25 秒
  private func chinese(_ text: String, from start: Double = 0) -> Transcript.Segment {
    let words = Array(text).enumerated().map { i, c in
      Transcript.Word(
        start: start + Double(i) * 0.25, end: start + Double(i + 1) * 0.25, text: String(c))
    }
    return Transcript.Segment(start: start, end: words.last?.end ?? start, text: text, words: words)
  }

  @Test func cleansSpacesBeforePunctuation() {
    #expect(Transcript.clean("冬天 ，大北风 。 ") == "冬天，大北风。")
    #expect(Transcript.clean(" ，然后呢") == "然后呢")
    #expect(Transcript.clean("此次 Librevox录音  由公众所有") == "此次 Librevox录音 由公众所有")
    #expect(Transcript.clean("Hello , world.") == "Hello , world.")  // 英文的逗号不管
  }

  @Test func splitsLongSegmentsAtSentenceEnds() {
    let text = String(repeating: "我们今天讨论一下这个问题。", count: 8)  // 104 个字、26 秒
    let parts = Transcript.split(chinese(text))
    #expect(parts.count > 1)
    #expect(parts.allSatisfy { $0.text.hasSuffix("。") })
    #expect(parts.map(\.text).joined() == text)
    #expect(parts.first?.start == 0)
    #expect(parts.last?.end == 26)
    // 短的不拆
    #expect(Transcript.split(chinese("短的一句。")).count == 1)
  }

  @Test func stamps() {
    #expect(Transcript.stamp(9.6) == "0:09")
    #expect(Transcript.stamp(725) == "12:05")
    #expect(Transcript.stamp(3723) == "1:02:03")
    #expect(Transcript.seconds(fromStamp: "1:02:03") == 3723)
    #expect(Transcript.seconds(fromStamp: "0:09") == 9)
    #expect(Transcript.seconds(fromStamp: "x") == nil)
  }

  @Test func markdownRoundTrip() throws {
    var t = Transcript(
      locale: "zh_CN",
      segments: [chinese("大家好，我们开始。"), chinese("第二段在这里。", from: 21)],
      duration: 166, created: Date(timeIntervalSince1970: 1_764_700_000), summary: nil)
    let md = t.markdown(title: "录音 2026-12-03 10.21.07", language: "中文（普通话）")
    #expect(md.hasPrefix(Transcript.marker))
    #expect(md.contains("**[0:21]** 第二段在这里。"))
    var back = try #require(Transcript(markdown: md))
    #expect(back.locale == "zh_CN")
    #expect(back.duration == 166)
    #expect(back.created == t.created)
    #expect(back.summary == nil)
    #expect(back.segments.map(\.text) == t.segments.map(\.text))
    #expect(back.segments.map(\.start) == [0, 21])
    #expect(back.segments.map(\.end) == t.segments.map(\.end))  // 起止精确到毫秒，跟着存（dictation-A3）
    // 加了总结再存一遍，总结原样读回来
    t.summary = "**一句话**\n\n要点：\n- 第一条"
    back = try #require(Transcript(markdown: t.markdown(title: "x", language: "y")))
    #expect(back.summary == t.summary)
    // 不是 Kitty 写的不认
    #expect(Transcript(markdown: "# 随便一个笔记\n\n**[0:01]** 不算") == nil)
  }

  @Test func cuesStayWithinLimits() {
    let text = "我从乡下跑到京城里一转眼已经六年了期间耳闻目睹的所谓国家大事算起来也很不少但在我心里都不留什么痕迹"
    let cues = Transcript.cues(for: chinese(text))
    #expect(cues.count > 1)
    for cue in cues {
      #expect(cue.end - cue.start <= Transcript.cueMaxSeconds + 0.001)
      let lines = cue.text.split(separator: "\n")
      #expect(lines.count <= 2)
      #expect(lines.allSatisfy { $0.count <= Transcript.cueLineCJK + 2 })
    }
    #expect(cues.map { $0.text.replacingOccurrences(of: "\n", with: "") }.joined() == text)
  }

  @Test func cuesDoNotSplitWords() {
    // 「国家大事」「京城」这类词不该被切开：每条的开头和结尾都落在系统分词的边界上
    let text = "我从乡下跑到京城里一转眼已经六年了期间耳闻目睹的所谓国家大事算起来也很不少但在我心里都不留什么痕迹"
    let words = Transcript.words(of: chinese(text)).map(\.text)
    #expect(words.joined() == text)
    #expect(words.contains("京城") || words.contains("京城里"))
    let cues = Transcript.cues(for: chinese(text)).map {
      $0.text.replacingOccurrences(of: "\n", with: "")
    }
    var offset = 0
    var boundaries = Set<Int>([0])
    for w in words {
      offset += w.count
      boundaries.insert(offset)
    }
    offset = 0
    for cue in cues {
      offset += cue.count
      #expect(boundaries.contains(offset), "字幕在词中间断开了：\(cue)")
    }
  }

  @Test func cuesBreakAtSentenceEndsAndTrimChinesePunctuation() {
    let cues = Transcript.cues(for: chinese("今天天气很好。我们出去走走吧，好不好？"))
    #expect(cues.first?.text == "今天天气很好")  // 句末断开，末尾句号去掉
    #expect(cues.last?.text.hasSuffix("？") == true)  // 问号留着
  }

  @Test func cuesBreakOnLongPauses() {
    var a = chinese("第一句话")
    let b = chinese("隔了一秒的第二句", from: a.end + 1.0)
    a.words += b.words
    a.end = b.end
    a.text += b.text
    let cues = Transcript.cues(for: a)
    #expect(cues.map(\.text) == ["第一句话", "隔了一秒的第二句"])
  }

  @Test func cuesWithoutWordTimesShareTheSegment() {
    // 从 .md 读回来没有逐字时间：按字数均分
    let segment = Transcript.Segment(start: 10, end: 20, text: "前一半的字。后一半的字。")
    let cues = Transcript.cues(for: segment)
    #expect(cues.count == 2)
    #expect(cues[0].start == 10)
    #expect(abs(cues[0].end - 15) < 0.01)
    #expect(cues[1].end == 20)
  }

  @Test func englishCues() {
    let words =
      "So it's the distance. Actually I did not consider about the distance problem when I faced this problem of choosing universities but my parents preferred Hong Kong."
      .split(separator: " ").enumerated().map { i, w in
        Transcript.Word(
          start: Double(i) * 0.3, end: Double(i + 1) * 0.3, text: (i == 0 ? "" : " ") + w)
      }
    let segment = Transcript.Segment(
      start: 0, end: words.last!.end, text: words.map(\.text).joined(), words: words)
    let cues = Transcript.cues(for: segment)
    #expect(cues.first?.text == "So it's the distance.")
    for cue in cues {
      #expect(cue.text.split(separator: "\n").allSatisfy { $0.count <= Transcript.cueLineLatin })
      #expect(cue.end - cue.start <= Transcript.cueMaxSeconds + 0.001)
    }
  }

  @Test func srtAndVtt() {
    let t = Transcript(
      locale: "zh_CN", segments: [chinese("你好。", from: 1.5)], duration: 3, created: .now,
      summary: nil)
    #expect(t.srt() == "1\n00:00:01,500 --> 00:00:02,250\n你好\n")
    #expect(t.vtt() == "WEBVTT\n\n00:00:01.500 --> 00:00:02.250\n你好\n")
    #expect(Transcript.cueTime(3723.4567, comma: true) == "01:02:03,457")
  }

  @Test func suggestsEnglishWhenChineseModelHeardEnglish() {
    let heard = [
      Transcript.Segment(
        start: 0, end: 8, text: "doing homemorks and un unimitated exams so it's the distance"),
      Transcript.Segment(
        start: 9, end: 20,
        text: "actually I did not consider about the distance problem when I face this problem"),
    ]
    let zh = Locale(identifier: "zh_CN")
    let candidates = [
      Locale(identifier: "zh_CN"), Locale(identifier: "en_US"), Locale(identifier: "en_GB"),
    ]
    #expect(
      Transcript.suggestedLocale(for: heard, current: zh, candidates: candidates)?.identifier
        == "en_US")
    // 中文里夹几个英文词：不提示
    let mixed = [
      Transcript.Segment(start: 0, end: 8, text: "你的 consent，然后就是说你同不同意我们去 collect 你的这些 data。")
    ]
    #expect(Transcript.suggestedLocale(for: mixed, current: zh, candidates: candidates) == nil)
    // 那种语言没装：不提示
    #expect(Transcript.suggestedLocale(for: heard, current: zh, candidates: [zh]) == nil)
    // 30 秒以后的不看
    let late = heard.map {
      Transcript.Segment(start: $0.start + 40, end: $0.end + 40, text: $0.text)
    }
    #expect(Transcript.suggestedLocale(for: late, current: zh, candidates: candidates) == nil)
  }

  @Test func whereTranscriptsGo() {
    let media = URL(fileURLWithPath: "/Users/x/Movies/录屏 2026-12-03 10.21.07.mp4")
    #expect(TranscriptFiles.sidecar(for: media).path == "/Users/x/Movies/录屏 2026-12-03 10.21.07.md")
    let data = URL(fileURLWithPath: "/tmp/kitty-data")
    let a = TranscriptFiles.fallback(for: media, in: data)
    #expect(a.deletingLastPathComponent().path == "/tmp/kitty-data/transcripts")
    #expect(a.lastPathComponent.hasPrefix("录屏 2026-12-03 10.21.07-"))
    #expect(a.pathExtension == "md")
    // 不同文件夹里的同名文件不撞
    let other = URL(fileURLWithPath: "/Volumes/U盘/录屏 2026-12-03 10.21.07.mp4")
    #expect(TranscriptFiles.fallback(for: other, in: data) != a)
  }

  @Test func writesBesideOrFallsBack() async throws {
    let root = URL.temporaryDirectory.appending(path: "transcript-files-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: root) }
    let folder = root.appending(path: "media")
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    let media = folder.appending(path: "录音.m4a")
    try Data().write(to: media)  // 录音本身得在：不在了不写（录音移到废纸篓之后）
    let data = root.appending(path: "data")
    let md = Transcript(
      locale: "zh_CN", segments: [chinese("你好。")], duration: 1, created: .now, summary: nil
    ).markdown(title: "录音", language: "中文")
    let url = try await TranscriptFiles.write(md, for: media, dataDirectory: data)
    #expect(url == TranscriptFiles.sidecar(for: media))
    #expect(await TranscriptFiles.existing(for: media, dataDirectory: data)?.0 == url)
    // 文件夹写不进：落到数据目录
    try FileManager.default.removeItem(at: url)
    try FileManager.default.setAttributes([.posixPermissions: 0o555], ofItemAtPath: folder.path)
    defer {
      try? FileManager.default.setAttributes([.posixPermissions: 0o755], ofItemAtPath: folder.path)
    }
    let fallback = try await TranscriptFiles.write(md, for: media, dataDirectory: data)
    #expect(fallback == TranscriptFiles.fallback(for: media, in: data))
    #expect(await TranscriptFiles.existing(for: media, dataDirectory: data)?.0 == fallback)
    // 录音不在了：不写
    try FileManager.default.removeItem(at: fallback)
    let gone = root.appending(path: "data/不在了.m4a")
    await #expect(throws: (any Error).self) {
      try await TranscriptFiles.write(md, for: gone, dataDirectory: data)
    }
    #expect(!FileManager.default.fileExists(atPath: TranscriptFiles.sidecar(for: gone).path))
  }
  // MARK: - 评审补的（第 1 批）

  @Test func summaryTimestampsAreNotSegments() throws {
    var t = Transcript(
      locale: "zh_CN", segments: [chinese("正文第一段。", from: 2)], duration: 60, created: .now,
      summary: "**[0:05]** 开场\n**[0:40]** 结尾", media: "a.m4a")
    let back = try #require(Transcript(markdown: t.markdown(title: "a", language: "中文")))
    #expect(back.segments.map(\.text) == ["正文第一段。"])
    #expect(back.summary == t.summary)
    #expect(back.media == "a.m4a")
    t.media = "录音 2026-12-03 10.21.07.m4a"  // 空格、中文都认得回来
    #expect(Transcript(markdown: t.markdown(title: "a", language: "中文"))?.media == t.media)
  }

  @Test func readsWindowsLineEndings() throws {
    let t = Transcript(
      locale: "zh_CN", segments: [chinese("第一段。"), chinese("第二段。", from: 9)], duration: 20,
      created: .now, summary: "要点", media: "a.m4a")
    let crlf = t.markdown(title: "a", language: "中文").replacingOccurrences(of: "\n", with: "\r\n")
    let back = try #require(Transcript(markdown: crlf))
    #expect(back.segments.map(\.text) == ["第一段。", "第二段。"])
    #expect(back.summary == "要点")
  }

  /// 精确的起止存在看不见的一行里：重新打开后导字幕不走样；手改过时间的、别处拷来的不认（对标排查 dictation-A3）
  @Test func exactTimesSurviveReopening() throws {
    var t = Transcript(
      locale: "zh_CN",
      segments: [
        .init(
          start: 10.2, end: 18, text: "那我们下周三再对一次进度。", original: "那我们下周三再对一次进度",
          translation: "Next Wed"),
        .init(start: 12.4, end: 12.9, text: "嗯嗯", speaker: "对方"),
        .init(start: 12.95, end: 13.5, text: "好的。"),
      ], duration: 20, created: .now, summary: nil, media: "a.m4a")
    let md = t.markdown(title: "a", language: "中文")
    let back = try #require(Transcript(markdown: md))
    #expect(back.segments == t.segments)
    #expect(back.markdown(title: "a", language: "中文") == md)
    #expect(back.cues().allSatisfy { $0.end > $0.start })
    // 看不见的那行写在译文后面：0.11 照样认得译文和纠错前的字
    let lines = md.split(separator: "\n").map(String.init)
    let time = try #require(lines.firstIndex { $0.hasPrefix("<!-- kitty-time 10200 18000 ") })
    #expect(lines[time - 1] == "> Next Wed")
    // 手改过看得见的时间：按看得见的
    let edited = try #require(Transcript(markdown: md.replacing("[0:10]", with: "[0:05]")))
    #expect(edited.segments[0].start == 5 && edited.segments[0].end == 12)
    // 落了单的那一行不当成用户加的
    let stray = md.replacing("嗯嗯", with: "嗯嗯\n\n")
    #expect(try #require(Transcript(markdown: stray)).segments.allSatisfy { $0.notes == nil })
    t.segments = []
    #expect(t.cues().isEmpty)
  }

  /// 没有精确起止的老文字稿：同一秒开始的几段按字数分到下一个时刻，每条至少有半秒
  @Test func oldFilesHaveNoZeroLengthCues() throws {
    let old = """
      <!-- kitty-transcript v1 locale=zh_CN duration=30.0 created=0 media=a.m4a -->
      **[0:20]** 那我们下周三再对一次

      **[0:20]** 嗯嗯

      **[0:30]** 好

      """
    let cues = try #require(Transcript(markdown: old)).cues()
    // 第一段分到 8 秒多，一条字幕最长 7 秒，切成两条
    #expect(cues.map(\.text) == ["那我们下周三再对", "一次", "嗯嗯", "好"])
    #expect(cues.allSatisfy { $0.end - $0.start >= 0.49 })
    #expect(zip(cues, cues.dropFirst()).allSatisfy { $0.end <= $1.start + 0.001 })
  }

  @Test func untrustedNumbersDoNotCrash() throws {
    let bad = """
      <!-- kitty-transcript v1 locale=zh_CN duration=inf created=1e300 media=x -->
      **[999999999999999999:0]** 不认
      **[0:05]** 认
      """
    let t = try #require(Transcript(markdown: bad))
    #expect(t.duration == 0)
    #expect(t.created == Date(timeIntervalSince1970: 0))
    #expect(t.segments.map(\.text) == ["认"])
    _ = t.markdown(title: "x", language: "y")
    _ = t.srt()
    #expect(Transcript.stamp(.infinity) == "0:00")
    #expect(Transcript.cueTime(.nan, comma: true) == "00:00:00,000")
  }

  @Test func reopenedCuesStayUnderSevenSeconds() {
    // .md 读回来：「好的。」从 0:01 到下一段 1:30
    let segment = Transcript.Segment(start: 1, end: 90, text: "好的。")
    let cues = Transcript.cues(for: segment)
    #expect(!cues.isEmpty)
    #expect(cues.allSatisfy { $0.end - $0.start <= Transcript.cueMaxSeconds + 0.001 })
  }

  @Test func neverOverwritesSomeoneElsesMarkdown() async throws {
    let root = URL.temporaryDirectory.appending(path: "transcript-own-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: root) }
    try FileManager.default.createDirectory(at: root, withIntermediateDirectories: true)
    let data = root.appending(path: "data")
    // 用户自己的同名笔记
    let notes = root.appending(path: "会议.md")
    try "我自己的笔记".write(to: notes, atomically: true, encoding: .utf8)
    let audio = root.appending(path: "会议.m4a")
    for name in ["会议.m4a", "a.mp4", "a.m4a"] { try Data().write(to: root.appending(path: name)) }
    let md = Transcript(
      locale: "zh_CN", segments: [chinese("你好。")], duration: 1, created: .now, summary: nil,
      media: audio.lastPathComponent
    ).markdown(title: "会议", language: "中文")
    let saved = try await TranscriptFiles.write(md, for: audio, dataDirectory: data)
    #expect(saved == TranscriptFiles.fallback(for: audio, in: data))
    #expect(try String(contentsOf: notes, encoding: .utf8) == "我自己的笔记")
    #expect(await TranscriptFiles.existing(for: audio, dataDirectory: data)?.0 == saved)
    // a.mp4 的文字稿占着 a.md：a.m4a 的不覆盖它、也不把它当成自己的
    let video = root.appending(path: "a.mp4")
    let videoMd = Transcript(
      locale: "zh_CN", segments: [chinese("视频。")], duration: 1, created: .now, summary: nil,
      media: "a.mp4"
    ).markdown(title: "a", language: "中文")
    #expect(
      try await TranscriptFiles.write(videoMd, for: video, dataDirectory: data)
        == root.appending(path: "a.md"))
    let other = root.appending(path: "a.m4a")
    #expect(await TranscriptFiles.existing(for: other, dataDirectory: data) == nil)
    let otherMd = Transcript(
      locale: "zh_CN", segments: [chinese("录音。")], duration: 1, created: .now, summary: nil,
      media: "a.m4a"
    ).markdown(title: "a", language: "中文")
    #expect(
      try await TranscriptFiles.write(otherMd, for: other, dataDirectory: data)
        != root.appending(path: "a.md"))
    #expect(
      await TranscriptFiles.existing(for: video, dataDirectory: data)?.1.segments.first?.text
        == "视频。")
  }

  // MARK: - 第 2 批：调度和窗口的纯部分

  @Test func centerWording() {
    #expect(TranscribeCenter.progressDetail(0.374, name: "录音", waiting: 0) == "37% · 录音")
    #expect(TranscribeCenter.progressDetail(1, name: "录音", waiting: 2).hasPrefix("100% · 录音 · "))
    #expect(TranscribeCenter.canOpen(URL(fileURLWithPath: "/a/b.m4a")))
    #expect(TranscribeCenter.canOpen(URL(fileURLWithPath: "/a/b.mov")))
    #expect(TranscribeCenter.canOpen(URL(fileURLWithPath: "/a/b.mp3")))
    #expect(!TranscribeCenter.canOpen(URL(fileURLWithPath: "/a/b.txt")))
    #expect(!TranscribeCenter.canOpen(URL(string: "https://example.com/a.mp4")!))
    for failure in [
      Transcriber.Failure.unavailable, .noAudio, .unreadable, .cancelled, .failed("x"),
    ] {
      #expect(!TranscribeCenter.reason(failure).isEmpty)
    }
  }

  /// 重新转之前问不问（第七轮体检 E3）：有总结、译文、纠错改过的字，或者 .md 在别处改过才问，写明丢什么
  @Test func retranscribeAsksBeforeLosingWork() {
    let doc = TranscriptDocument(media: URL(fileURLWithPath: "/tmp/a.m4a"))
    doc.transcript = Transcript(
      locale: "zh_CN", segments: [chinese("第一段。")], duration: 3, created: .now, summary: nil)
    let written = Date(timeIntervalSince1970: 1_000)
    #expect(TranscribeCenter.losses(doc, modified: written).isEmpty)  // 还没存过
    doc.saved = URL(fileURLWithPath: "/tmp/a.md")
    doc.savedModified = written
    #expect(TranscribeCenter.losses(doc, modified: written).isEmpty)
    #expect(TranscribeCenter.losses(doc, modified: nil).isEmpty)  // .md 不在了：没什么可丢
    #expect(TranscribeCenter.losses(doc, modified: written + 5) == ["在别处对 .md 的改动"])
    doc.transcript?.summary = "一句话"
    doc.transcript?.segments[0].translation = "First."
    doc.originals = [0: chinese("第一断。")]
    #expect(TranscribeCenter.losses(doc, modified: written) == ["总结", "译文", "纠错改过的字"])
    doc.transcript?.summary = ""
    #expect(TranscribeCenter.losses(doc, modified: written) == ["译文", "纠错改过的字"])
  }

  @Test func defaultLanguageFollowsTranslation() throws {
    let name = TestDefaults.name("kitty-transcribe")
    let defaults = try #require(UserDefaults(suiteName: name))
    defer { TestDefaults.remove(name) }
    defaults.set("en", forKey: Prefs.translateFirst)
    #expect(TranscribeCenter.defaultLocale(defaults).identifier == "en")
    defaults.set("ja_JP", forKey: Prefs.transcribeLanguage)
    #expect(TranscribeCenter.defaultLocale(defaults).identifier == "ja_JP")
  }

  @Test func documentHighlightsAndFinds() {
    let doc = TranscriptDocument(media: URL(fileURLWithPath: "/tmp/a.m4a"))
    doc.transcript = Transcript(
      locale: "zh_CN",
      segments: [chinese("第一段坏脾气。"), chinese("第二段。", from: 9), chinese("第三段坏脾气。", from: 20)],
      duration: 30, created: .now, summary: nil)
    #expect(doc.currentIndex == nil)  // 没放过不亮
    doc.now = 12
    #expect(doc.currentIndex == 1)
    #expect(doc.matches == nil)
    doc.query = "坏脾气"
    #expect(doc.matches == [0, 2])
    doc.query = "  "
    #expect(doc.matches == nil)
    #expect(doc.exported(.text, language: "中文") == "第一段坏脾气。\n\n第二段。\n\n第三段坏脾气。")
    #expect(doc.exported(.srt, language: "中文")?.hasPrefix("1\n00:00:00,000 --> ") == true)
  }

  // MARK: - 大模型那几步（第 4 批）

  @Test func picksTheFirstEnabledModel() {
    var deepl = TranslateService.builtin(.deepl)
    deepl.isEnabled = true
    #expect(TranscriptAI.services([]).map(\.id) == ["zhipu"])
    #expect(TranscriptAI.services([deepl]).map(\.id) == ["zhipu"])  // 没有大模型：内置智谱兜底
    var ai = TranslateService.newAI()
    ai.isEnabled = true
    var zhipu = TranslateService.zhipu
    zhipu.isEnabled = false
    #expect(TranscriptAI.services([deepl, zhipu, ai]).map(\.id) == [ai.id])
    zhipu.isEnabled = true
    #expect(TranscriptAI.services([ai, deepl, zhipu]).map(\.id) == [ai.id, "zhipu"])  // 按列表顺序
    #expect(TranscriptAI.outputTokens(zhipu) == 1024)
  }

  @Test func glossaryTerms() {
    #expect(
      TranscriptAI.glossary(" SwiftUI\n张伟，李雷、SwiftUI\n\n  ; Kitty Tools ")
        == ["SwiftUI", "张伟", "李雷", "Kitty Tools"])
    #expect(TranscriptAI.glossary("") == [])
    #expect(TranscriptAI.correctionPrompt(glossary: []).contains("照这个写法") == false)
    #expect(TranscriptAI.correctionPrompt(glossary: ["SwiftUI", "张伟"]).contains("SwiftUI、张伟"))
  }

  @Test func correctionGroupsAndNumbering() {
    let segments = (0..<5).map { chinese(String(repeating: "字", count: 10), from: Double($0) * 5) }
    // 每段 10 + 2（编号）= 12：预算 30 一组两段
    #expect(TranscriptAI.groups(segments, budget: 30) == [0..<2, 2..<4, 4..<5])
    #expect(TranscriptAI.groups(segments, budget: 5) == [0..<1, 1..<2, 2..<3, 3..<4, 4..<5])
    #expect(TranscriptAI.groups([], budget: 30) == [])
    #expect(
      TranscriptAI.correctionInput(["训格儿来了。", "第二\n段"])
        == "<文字稿>\n[1] 训格儿来了。\n[2] 第二 段\n</文字稿>")
    let reply = "好的：\n[1] 迅哥儿来了。\n随便说的\n[2]  第二段 。\n[9] 越界\n[1] 重复的\n[3]   "
    #expect(TranscriptAI.corrections(reply, count: 2) == [0: "迅哥儿来了。", 1: "第二段。"])
  }

  @Test func acceptsSmallFixesOnly() {
    #expect(TranscriptAI.accepts("训格儿来了。", "迅哥儿来了。"))
    #expect(TranscriptAI.accepts("I give my concent.", "I give my consent."))
    #expect(!TranscriptAI.accepts("我从乡下跑到京城里，一转眼已经六年了。", "好的，这段话讲的是作者进城六年的经历。"))
    // 把下一段并进来、在后面补说明：加的字太多，不收
    #expect(!TranscriptAI.accepts("那我们开始吧", "那我们开始吧，今天主要说一下新版本上线的事"))
    #expect(!TranscriptAI.accepts("今天天气不错。", "今天天气不错。（注：原文可能是在说下午的安排）"))
    #expect(TranscriptAI.stripTags("<文字稿>**一句话**\n好</文字稿>") == "**一句话**\n好")
    #expect(TranscriptAI.inserted(from: "训格儿来了。", to: "迅哥儿来了。") == [0..<2])
    // I 留着，只有 U 是新的
    #expect(TranscriptAI.inserted(from: "SwiftIX 很好", to: "SwiftUI 很好") == [5..<6])
    #expect(TranscriptAI.inserted(from: "一样", to: "一样") == [])
    // 只补的标点不标
    #expect(TranscriptAI.inserted(from: "不一会北风小了", to: "不一会，北风小了。") == [])
    #expect(TranscriptAI.inserted(from: "大北风刮得阵猛", to: "大北风刮得正猛，") == [5..<6])
  }

  @Test func summaryInputAndPrompt() {
    let segments = (0..<4).map {
      chinese(String(repeating: "字", count: 100), from: Double($0) * 30)
    }
    let all = TranscriptAI.summaryInput(segments)
    #expect(all.until == nil && all.text.split(separator: "\n").count == 4)
    let clipped = TranscriptAI.summaryInput(segments, limit: 250)
    #expect(clipped.text.split(separator: "\n").count == 2)
    #expect(clipped.until == segments[1].end)
    let zh = TranscriptAI.summaryConversation("正文", language: .zhHans, glossary: [])
    #expect(zh.conversation.count == 3)
    #expect(zh.conversation.last?["content"] == "<文字稿>正文</文字稿>")
    #expect(zh.conversation[1]["content"]?.hasPrefix("**一句话**") == true)
    let en = TranscriptAI.summaryConversation("text", language: .en, glossary: ["Kitty"])
    #expect(en.conversation[1]["content"]?.hasPrefix("**In one sentence**") == true)
    #expect(en.system.contains("三个小标题也换成") && en.system.contains("Kitty"))
    // 待办那一节只写了「无」：整节去掉；有事的留着
    let none = "**一句话**\n讲了一件小事。\n\n**要点**\n- 车夫扶起老人\n\n**待办**\n- 无\n"
    #expect(TranscriptAI.tidySummary(none) == "**一句话**\n讲了一件小事。\n\n**要点**\n- 车夫扶起老人")
    let todo = "**要点**\n- 上线\n\n**待办**\n- 小王：查白屏"
    #expect(TranscriptAI.tidySummary(todo) == todo)
    #expect(TranscriptAI.tidySummary("只有一段") == "只有一段")
  }

  // MARK: - 边录边转（第 5 批）

  @Test func resamplesToSixteenKilohertzMono() {
    // 48 kHz 立体声交错：左 0.5、右 0.3 → 单声道 0.4，三个点并一个
    let interleaved = [Float](Array(repeating: [Float(0.5), Float(0.3)], count: 960).joined())
    let out = LiveAudio.resample(interleaved, channels: 2, interleaved: true, rate: 48_000)
    #expect(out.count == 320)
    #expect(out.allSatisfy { abs(Int($0) - Int(0.4 * 32767)) <= 1 })
    // 不交错：左声道放完放右声道
    let planar =
      Array(repeating: Float(0.5), count: 960) + Array(repeating: Float(-0.5), count: 960)
    #expect(
      LiveAudio.resample(planar, channels: 2, interleaved: false, rate: 48_000).allSatisfy {
        $0 == 0
      })
    // 8 kHz（蓝牙麦克风）升到 16 kHz：点数翻倍；超出 ±1 的夹住
    let low = LiveAudio.resample(
      [Float](repeating: 2, count: 80), channels: 1, interleaved: true, rate: 8_000)
    #expect(low.count == 160 && low.allSatisfy { $0 == 32767 })
    #expect(LiveAudio.resample([], channels: 2, interleaved: true, rate: 48_000).isEmpty)
    #expect(LiveAudio.resample([1], channels: 0, interleaved: true, rate: 48_000).isEmpty)
  }

  @Test func liveChunksNeverOverlap() {
    // 按时刻放：离 origin 1 s = 第 16000 个采样点
    #expect(LiveAudio.startSample(101, origin: 100, after: nil) == 16_000)
    // 比上一块的结尾早（舍入、抖动）：接在结尾
    #expect(LiveAudio.startSample(100.999_99, origin: 100, after: 16_000) == 16_000)
    // 中间有空：照时刻放（空着的那段分析器当没声音）
    #expect(LiveAudio.startSample(102, origin: 100, after: 16_000) == 32_000)
    // 开始之前来的、没有时刻的、时刻是 nan 的：不早于 0、接着上一块
    #expect(LiveAudio.startSample(99, origin: 100, after: nil) == 0)
    #expect(LiveAudio.startSample(nil, origin: 100, after: 480) == 480)
    #expect(LiveAudio.startSample(.nan, origin: 100, after: 480) == 480)
    #expect(LiveAudio.startSample(1e300, origin: 100, after: 480) == 480)
  }

  @Test func liveChunksLeaveNoSmallGaps() {
    // 录屏管线一块 1024 帧（48 kHz）换成 341 个点、实长 341.33：按时刻摆隔几块空一个点（分析器在缝上断句，只出单字），
    // 补上之后块块接着、结尾跟着时刻走不漂
    let origin = 1000.0
    var end: Int64?
    var filled = 0
    for n in 0..<3_000 {
      var start = LiveAudio.startSample(
        origin + Double(n * 1024) / 48_000, origin: origin, after: end)
      let fill = LiveAudio.fill(before: start, after: end)
      filled += fill
      start -= Int64(fill)
      if let end { #expect(start == end) }
      end = start + 341 + Int64(fill)
    }
    #expect(filled > 0)
    #expect(abs(Double(end ?? 0) - 3_000 * 1024 / 3) <= 1)
    // 暂停、丢了一大段（超过 0.5 s）：留着缝
    #expect(LiveAudio.fill(before: 48_000, after: 16_000) == 0)
    #expect(LiveAudio.fill(before: 16_001, after: 16_000) == 1)
    #expect(LiveAudio.fill(before: 16_000, after: 16_000) == 0)
    #expect(LiveAudio.fill(before: 100, after: nil) == 0)
  }

  @Test func liveTimelineSkipsPauses() {
    var timeline = LiveTimeline()
    #expect(timeline.fileTime(500) == 0)  // 还没开始
    timeline.began(at: 100)
    timeline.paused(at: 110)
    timeline.began(at: 200)
    timeline.began(at: 300)  // 没暂停又说开始：不算
    #expect(timeline.spans.count == 2)
    #expect(timeline.fileTime(50) == 0)
    #expect(timeline.fileTime(105) == 5)
    #expect(timeline.fileTime(150) == 10)  // 暂停里的算下一段开头
    #expect(timeline.fileTime(205) == 15)
    #expect(timeline.fileTime(1_000) == 810)  // 最后一段还在录
    let segment = Transcript.Segment(
      start: 108, end: 203, text: "你好",
      words: [
        Transcript.Word(start: 108, end: 109, text: "你"), .init(start: 202, end: 203, text: "好"),
      ])
    let mapped = timeline.mapped(segment)
    #expect(mapped.start == 8 && mapped.end == 13)
    #expect(mapped.words.map(\.start) == [8, 12] && mapped.words.map(\.end) == [9, 13])
  }

  @Test func speakersRoundTrip() throws {
    var me = chinese("我先说两句。")
    me.speaker = "我"
    var them = chinese("好的你说。", from: 5)
    them.speaker = "对*方\n"  // 会弄断粗体的字去掉
    let plain = chinese("没有标的。", from: 9)
    let t = Transcript(
      locale: "zh_CN", segments: [me, them, plain], duration: 12, created: .now, summary: nil)
    let md = t.markdown(title: "会议", language: "中文")
    #expect(md.contains("**[0:00] 我** 我先说两句。"))
    #expect(md.contains("**[0:05] 对方** 好的你说。"))
    #expect(md.contains("**[0:09]** 没有标的。"))
    let back = try #require(Transcript(markdown: md))
    #expect(back.segments.map(\.speaker) == ["我", "对方", nil])
    #expect(back.segments.map(\.text) == ["我先说两句。", "好的你说。", "没有标的。"])
    #expect(t.plainText.hasPrefix("我：我先说两句。"))
    #expect(Transcript.cleanSpeaker("**") == "")
  }

  // MARK: - 第 5 批评审补的、边录边改

  @Test func splitKeepsTheSpeaker() {
    var long = chinese(String(repeating: "我们今天讨论一下这个问题。", count: 8))
    long.speaker = "对方"
    let parts = Transcript.split(long)
    #expect(parts.count > 1 && parts.allSatisfy { $0.speaker == "对方" })
  }

  @Test func originalsSurviveTheMarkdown() throws {
    var fixed = chinese("迅哥儿来了。")
    fixed.original = "训格儿来了。 -->"  // 注释的结尾也编掉
    let t = Transcript(
      locale: "zh_CN", segments: [fixed, chinese("第二段。", from: 5)], duration: 9, created: .now,
      summary: nil)
    let md = t.markdown(title: "a", language: "中文")
    #expect(!md.contains("训格儿"))  // 看不见的注释里是编过的
    let back = try #require(Transcript(markdown: md))
    #expect(back.segments.map(\.text) == ["迅哥儿来了。", "第二段。"])
    #expect(back.segments.map(\.original) == ["训格儿来了。 -->", nil])
    // 窗口换上它：原文记进 originals、文字稿里不留；存的时候写回去
    let doc = TranscriptDocument(media: URL(fileURLWithPath: "/tmp/a.m4a"))
    doc.adopt(back)
    #expect(doc.originals[0]?.text == "训格儿来了。 -->" && doc.originals[1] == nil)
    #expect(doc.transcript?.segments.allSatisfy { $0.original == nil } == true)
    #expect(doc.transcriptToSave?.segments.map(\.original) == ["训格儿来了。 -->", nil])
    doc.originals = [:]
    #expect(doc.transcriptToSave?.segments.allSatisfy { $0.original == nil } == true)
    // 「纠错前」只认紧跟在段后面的：中间隔着别的行（段被删了、时间改坏了）就不挂到上一段
    let stray = md.replacingOccurrences(of: "**[0:00]** 迅哥儿来了。\n", with: "**[x]** 迅哥儿来了。\n")
    #expect(Transcript(markdown: stray)?.segments.allSatisfy { $0.original == nil } == true)
  }

  @Test func echoesAreDropped() {
    func line(_ text: String, _ start: Double, _ end: Double) -> Transcript.Segment {
      Transcript.Segment(start: start, end: end, text: text)
    }
    let theirs = line("好的，我这边已经整理好了，马上发到群里。", 10, 14)
    // 外放被麦克风又录了一遍：时间挨着、字差不多
    #expect(LiveEcho.isEcho(line("好的我这边已经整理好了马上发到群里", 10.3, 14.2), of: theirs))
    #expect(LiveEcho.isEcho(line("好的，我这边已经整好了，马上发到裙里。", 10.1, 14), of: theirs))
    // 自己说的另一句、隔得远的、太短的都不算
    #expect(!LiveEcho.isEcho(line("那我们先从留存率开始说吧。", 10.5, 13), of: theirs))
    #expect(!LiveEcho.isEcho(line("好的我这边已经整理好了马上发到群里", 30, 34), of: theirs))
    #expect(!LiveEcho.isEcho(line("好的", 10, 11), of: line("好的", 10, 11)))
    // 短句在长句里凑得出来的不算（长短差得多）
    #expect(!LiveEcho.isEcho(line("整理好了", 11, 12), of: theirs))
  }

  @Test func liveLanesAndBackgroundTap() async throws {
    guard #available(macOS 26, *) else { return }
    let live = LiveTranscriber(sources: [.microphone, .system])
    #expect(live.labels && live.hasLanes)
    // 麦克风没拿到授权：只剩系统声音一路，不标「我」「对方」
    live.hooks.lanes(false, true)
    #expect(!live.labels && live.hasLanes)
    live.hooks.lanes(false, false)
    #expect(!live.hasLanes)
    // 回声只在两路都录时去：一路时照收
    var mine = Transcript.Segment(start: 0, end: 2, text: "好的我这边整理好了")
    mine.speaker = nil
    live.insert(mine, from: .microphone)
    #expect(live.finals.count == 1)
    // listen 在采集线程上调（录屏管线、只录麦克风的采集会话，都不是主线程）：不能带主线程隔离，不然一调就闪退
    let listen = live.hooks.listen
    await withTaskGroup(of: Bool.self) { group in
      group.addTask {
        let format = AVAudioFormat(standardFormatWithSampleRate: 48_000, channels: 1)!
        let buffer = AVAudioPCMBuffer(pcmFormat: format, frameCapacity: 4_800)!
        buffer.frameLength = 4_800
        let seconds = AVAudioTime.seconds(forHostTime: mach_absolute_time())
        listen(Self.sampleBuffer(buffer, at: seconds)!, true)
        return pthread_main_np() != 0
      }
      for await onMain in group { #expect(!onMain) }
    }
  }

  /// 采集样本换好格式（第七轮体检 N8 起只录麦克风也走 CMSampleBuffer）：Float32 不交错的两个声道 48 kHz → 16 kHz 单声道
  /// （两个声道取平均），
  /// 开始时刻是样本的时刻（主机时钟，秒）；不是 Float32 的不认
  @Test func liveChunkFromSampleBuffer() throws {
    let format = try #require(AVAudioFormat(standardFormatWithSampleRate: 48_000, channels: 2))
    let pcm = try #require(AVAudioPCMBuffer(pcmFormat: format, frameCapacity: 4_800))
    pcm.frameLength = 4_800
    for channel in 0..<2 {
      for i in 0..<4_800 { pcm.floatChannelData![channel][i] = channel == 0 ? 0.25 : 0.75 }
    }
    let sample = try #require(Self.sampleBuffer(pcm, at: 12.5))
    let chunk = try #require(LiveAudio.chunk(sample))
    #expect(chunk.samples.count == 1_600)
    #expect(chunk.samples.allSatisfy { $0 == Int16(0.5 * 32767) })
    #expect(abs((chunk.start ?? 0) - 12.5) < 0.000_1)
    let int16 = try #require(
      AVAudioFormat(
        commonFormat: .pcmFormatInt16, sampleRate: 48_000, channels: 1, interleaved: true))
    let integer = try #require(AVAudioPCMBuffer(pcmFormat: int16, frameCapacity: 480))
    integer.frameLength = 480
    let integerSample = try #require(Self.sampleBuffer(integer, at: 1))
    #expect(LiveAudio.chunk(integerSample) == nil)
  }

  /// 一块 PCM 包成带时刻（秒）的 CMSampleBuffer：边录边转的单测、按需实录喂 LiveHooks.listen 用（同采集回调交过来的样子）
  nonisolated static func sampleBuffer(_ pcm: AVAudioPCMBuffer, at seconds: Double)
    -> CMSampleBuffer?
  {
    var description: CMAudioFormatDescription?
    guard
      CMAudioFormatDescriptionCreate(
        allocator: nil, asbd: pcm.format.streamDescription, layoutSize: 0, layout: nil,
        magicCookieSize: 0, magicCookie: nil, extensions: nil, formatDescriptionOut: &description)
        == noErr, let description
    else { return nil }
    var timing = CMSampleTimingInfo(
      duration: CMTime(value: 1, timescale: CMTimeScale(pcm.format.sampleRate)),
      presentationTimeStamp: CMTime(seconds: seconds, preferredTimescale: 1_000_000_000),
      decodeTimeStamp: .invalid)
    var sample: CMSampleBuffer?
    guard
      CMSampleBufferCreate(
        allocator: nil, dataBuffer: nil, dataReady: false, makeDataReadyCallback: nil,
        refcon: nil, formatDescription: description, sampleCount: CMItemCount(pcm.frameLength),
        sampleTimingEntryCount: 1, sampleTimingArray: &timing, sampleSizeEntryCount: 0,
        sampleSizeArray: nil, sampleBufferOut: &sample) == noErr, let sample,
      CMSampleBufferSetDataBufferFromAudioBufferList(
        sample, blockBufferAllocator: nil, blockBufferMemoryAllocator: nil, flags: 0,
        bufferList: pcm.audioBufferList) == noErr
    else { return nil }
    return sample
  }

  /// 一块声音都没来过就收尾：补一块静音（什么都不喂的话系统识别器的结果流永远不结束，收尾一直等，对标排查 dictation-A1）；
  /// 来过的不补
  @Test func silenceStandsInWhenNothingCame() async {
    guard #available(macOS 26, *) else { return }
    func lengths(_ chunks: [LiveChunk]) async -> [UInt32] {
      let (stream, feed) = AsyncStream.makeStream(of: LiveChunk.self)
      for chunk in chunks { feed.yield(chunk) }
      feed.finish()
      var out: [UInt32] = []
      for await input in LiveInputs(chunks: stream, origin: 0) {
        out.append(input.buffer.frameLength)
      }
      return out
    }
    #expect(await lengths([]) == [160])
    #expect(await lengths([LiveChunk(samples: .init(repeating: 1, count: 300), start: 0)]) == [300])
  }

  // MARK: - 用户在 .md 里加的行（对标排查 dictation-A2）

  /// 笔记、参会人、改过的标题、拆成两行的段：读回来再存（总结、纠错、翻译都走这一趟）一行不少，存几遍都一样
  @Test func linesAddedElsewhereSurvive() throws {
    var first = chinese("第一段。")
    first.original = "第一断。"
    first.translation = "First."
    let t = Transcript(
      locale: "zh_CN", segments: [first, chinese("第二段。", from: 5)], duration: 9, created: .now,
      summary: "要点", media: "会议.m4a")
    let clean = t.markdown(title: "会议", language: "中文（普通话）")
    #expect(try #require(Transcript(markdown: clean)).notes == nil)
    #expect(try #require(Transcript(markdown: clean)).segments.allSatisfy { $0.notes == nil })
    var edited = clean.replacing("# 会议\n", with: "# 周会（改过的标题）\n\n参会：张三、李四\n")
    edited = edited.replacing("> First.\n", with: "> First.\n\n补充：预算下周定\n\n- [ ] 找王五\n")
    edited = edited.replacing("第二段。", with: "第二\n段。")
    edited += "\n### 我的笔记\n> 引用一句\n"
    var back = try #require(Transcript(markdown: edited))
    #expect(back.heading == "周会（改过的标题）" && back.notes == "参会：张三、李四")
    #expect(back.segments.map(\.text) == ["第一段。", "第二"])
    #expect(back.segments[0].notes == "补充：预算下周定\n\n- [ ] 找王五")
    #expect(back.segments[1].notes == "段。\n\n### 我的笔记\n> 引用一句")
    #expect(back.segments[0].original == "第一断。" && back.segments[0].translation == "First.")
    back.summary = "换过的总结"
    let saved = back.markdown(title: "会议", language: "English")  // 换了界面语言再存
    for line in ["参会：张三、李四", "补充：预算下周定", "- [ ] 找王五", "### 我的笔记", "> 引用一句", "# 周会（改过的标题）"] {
      #expect(saved.contains(line), "\(line)")
    }
    let again = try #require(Transcript(markdown: saved))
    #expect(again == back)
    // 英文界面写的小节名、说明在中文界面里读，不当成用户加的
    let english = clean.replacing("## 总结", with: "## Summary")
      .replacing("## 文字稿", with: "## Transcript")
      .replacing(
        "> 转文字：中文（普通话） · 本机识别 · 0:09", with: "> Transcribed: Chinese · On this Mac · 0:09")
    #expect(english != clean && Transcript(markdown: english)?.notes == nil)
    // 窗口换上它、存出去，也带着
    let doc = TranscriptDocument(media: URL(fileURLWithPath: "/tmp/会议.m4a"))
    doc.adopt(back)
    #expect(doc.transcriptToSave == back)
  }

  /// 长得像 Kitty 自己写的行（对标排查 dictation-A2 评审）：自己写的「## 总结」、插在段和看不见的「纠错前」之间的字、
  /// 没翻译过时段下面的「> 批注」
  @Test func addedLinesThatLookLikeOurs() throws {
    var first = chinese("第一段。")
    first.original = "第一断。"
    var t = Transcript(
      locale: "zh_CN", segments: [first, chinese("第二段。", from: 5)], duration: 9, created: .now,
      summary: "要点", media: "会议.m4a")
    func read(_ text: String) throws -> Transcript { try #require(Transcript(markdown: text)) }
    let md = t.markdown(title: "会议", language: "中文")
    var back = try read(
      md.replacing("第二段。\n", with: "第二段。\n> 这句要核实\n") + "\n## 总结\n- 我的结论\n\n## Summary\n")
    #expect(back.segments[1].translation == nil)
    #expect(back.segments[1].notes == "> 这句要核实\n\n## 总结\n- 我的结论\n\n## Summary")
    #expect(back.summary == "要点" && back.notes == nil)
    #expect(try read(back.markdown(title: "会议", language: "中文")) == back)
    back = try read(md.replacing("第一段。\n", with: "第一\n段。\n"))
    #expect(back.segments[0].text == "第一" && back.segments[0].notes == "段。")
    #expect(back.segments[0].original == "第一断。")  // 还能撤回纠错
    // 没用过 AI 总结、在文字稿前面写自己的「## 总结」
    t.summary = nil
    back = try read(
      t.markdown(title: "会议", language: "中文").replacing("## 文字稿", with: "## 总结\n- 甲\n\n## 文字稿"))
    #expect(back.notes == "## 总结\n- 甲" && back.summary == nil)
    // 0.11 及以前写的没有记翻没翻译过：段下面的「> …」照旧当译文
    t.segments[1].translation = "Second."
    let old = t.markdown(title: "会议", language: "中文").replacing("translated=1 ", with: "")
    #expect(try read(old).segments[1].translation == "Second.")
  }

  /// 旁边那份和数据目录里那份都在：取改得更晚的（旁边的移不走、写不进时，新的在数据目录里）
  @Test func existingPicksTheNewerCopy() async throws {
    let root = URL.temporaryDirectory.appending(path: "transcript-newer-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: root) }
    try FileManager.default.createDirectory(at: root, withIntermediateDirectories: true)
    let (data, media) = (root.appending(path: "data"), root.appending(path: "a.m4a"))
    try Data().write(to: media)
    let md = Transcript(
      locale: "zh_CN", segments: [chinese("你好。")], duration: 1, created: .now, summary: nil,
      media: "a.m4a"
    ).markdown(title: "a", language: "中文")
    let beside = try await TranscriptFiles.write(md, for: media, dataDirectory: data)
    let stored = try await TranscriptFiles.write(
      md, for: media, dataDirectory: data, avoiding: beside)
    func age(_ url: URL, _ seconds: TimeInterval) throws {
      try FileManager.default.setAttributes(
        [.modificationDate: Date(timeIntervalSince1970: 1_000 + seconds)], ofItemAtPath: url.path)
    }
    for (older, newer) in [(beside, stored), (stored, beside)] {
      try age(older, 0)
      try age(newer, 60)
      #expect(await TranscriptFiles.existing(for: media, dataDirectory: data)?.0 == newer)
    }
  }

  /// 重新转：段都换了，加的行按时刻挂到那时候的一段后面，没有那么早的段就归开头
  @Test func retranscribingKeepsAddedLines() {
    var old = Transcript(
      locale: "zh_CN",
      segments: [chinese("一。", from: 2), chinese("二。", from: 9), chinese("三。", from: 30)],
      duration: 40, created: .now, summary: nil)
    old.heading = "周会"
    old.notes = "参会：张三"
    old.segments[0].notes = "甲"
    old.segments[1].notes = "乙"
    old.segments[2].notes = "丙"
    var new = Transcript(
      locale: "zh_CN", segments: [chinese("新一。", from: 8.8), chinese("新二。", from: 33)],
      duration: 40, created: .now, summary: nil)
    new.keepNotes(of: old)
    #expect(new.heading == "周会" && new.notes == "参会：张三\n\n甲")
    #expect(new.segments.map(\.notes) == ["乙\n\n丙", nil])
  }

  /// 标记被删了（认不出是自己的）：另写一份，不盖用户那份
  @Test func neverOverwritesAFileWithoutTheMarker() async throws {
    let root = URL.temporaryDirectory.appending(path: "transcript-marker-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: root) }
    try FileManager.default.createDirectory(at: root, withIntermediateDirectories: true)
    let (data, media) = (root.appending(path: "data"), root.appending(path: "a.m4a"))
    try Data().write(to: media)
    let md = Transcript(
      locale: "zh_CN", segments: [chinese("你好。")], duration: 1, created: .now, summary: nil,
      media: "a.m4a"
    ).markdown(title: "a", language: "中文")
    let first = try await TranscriptFiles.write(md, for: media, dataDirectory: data)
    // 一直是自己的：原地覆盖
    #expect(
      try await TranscriptFiles.write(md, for: media, dataDirectory: data, replacing: first)
        == first)
    try "我重写过的一整篇".write(to: first, atomically: true, encoding: .utf8)
    #expect(await TranscriptFiles.setAside(first, for: media) == nil)  // 认不出是自己的：不动它
    let second = try await TranscriptFiles.write(
      md, for: media, dataDirectory: data, replacing: first)
    #expect(second == TranscriptFiles.fallback(for: media, in: data))
    #expect(try String(contentsOf: first, encoding: .utf8) == "我重写过的一整篇")
    // 移不进废纸篓的那一处不写
    try md.write(to: first, atomically: true, encoding: .utf8)
    #expect(
      try await TranscriptFiles.write(
        md, for: media, dataDirectory: data, replacing: first, avoiding: first) == second)
  }

  @Test func editedElsewhereNeedsARealGap() {
    let known = Date(timeIntervalSince1970: 1_000)
    #expect(!TranscriptFiles.editedElsewhere(modified: nil, known: known))
    #expect(!TranscriptFiles.editedElsewhere(modified: known, known: known))
    #expect(!TranscriptFiles.editedElsewhere(modified: known + 1.9, known: known))  // 盘上取整
    #expect(TranscriptFiles.editedElsewhere(modified: known + 60, known: known))
    #expect(TranscriptFiles.editedElsewhere(modified: known, known: nil))
  }

  // MARK: - 翻译（第 6 批）

  @Test func translationTargetsTheOtherLanguage() {
    #expect(TranscriptAI.translationTarget(locale: "en_US", first: .zhHans, second: .en) == .zhHans)
    #expect(TranscriptAI.translationTarget(locale: "zh_CN", first: .zhHans, second: .en) == .en)
    #expect(TranscriptAI.translationTarget(locale: "zh_TW", first: .zhHans, second: .en) == .en)
    #expect(TranscriptAI.translationTarget(locale: "ja_JP", first: .en, second: .zhHans) == .en)
    #expect(TranscriptAI.translationPrompt(to: .en, glossary: []).contains("翻译成英语"))
  }

  @Test func translationsSurviveTheMarkdown() throws {
    var first = chinese("迅哥儿来了。")
    first.original = "训格儿来了。"
    first.translation = "Brother Xun\nis here."  // 换行并成空格，一行写下
    var second = chinese("第二段。", from: 5)
    second.translation = "Paragraph two."
    let t = Transcript(
      locale: "zh_CN", segments: [first, second, chinese("第三段。", from: 9)], duration: 12,
      created: .now, summary: "要点")
    let md = t.markdown(title: "a", language: "中文")
    #expect(md.contains("> Brother Xun is here."))
    let back = try #require(Transcript(markdown: md))
    #expect(back.segments.map(\.translation) == ["Brother Xun is here.", "Paragraph two.", nil])
    #expect(back.segments.map(\.original) == ["训格儿来了。", nil, nil])
    #expect(back.segments.map(\.text) == ["迅哥儿来了。", "第二段。", "第三段。"])
    // 开头那行「> 转文字：…」不是哪段的译文
    #expect(back.summary == "要点")
  }

  @Test func bilingualSubtitles() {
    #expect(
      Transcript.distribute("one two three four", over: [1, 1]) == ["one two", "three four"])
    #expect(Transcript.distribute("短", over: [5, 5, 5]).filter { !$0.isEmpty } == ["短"])
    #expect(Transcript.distribute("whole", over: [3]) == ["whole"])
    #expect(Transcript.distribute("x", over: []) == [])
    var segment = chinese(String(repeating: "我们今天讨论一下这个问题，", count: 3))
    segment.translation = "Today we discuss this problem, today we discuss this problem, and again."
    let t = Transcript(
      locale: "zh_CN", segments: [segment, chinese("没有译文。", from: 20)], duration: 25,
      created: .now, summary: nil)
    let original = t.cues(.original)
    let both = t.cues(.both)
    #expect(both.count == original.count)
    #expect(zip(both, original).allSatisfy { $0.text.hasPrefix($1.text) && $0.start == $1.start })
    #expect(both.contains { $0.text.contains("Today") })
    #expect(both.last?.text == original.last?.text)  // 没有译文的段照原文
    let translated = t.cues(.translation)
    #expect(translated.first?.text.contains("Today") == true)
    #expect(translated.allSatisfy { $0.end - $0.start <= Transcript.cueMaxSeconds + 0.001 })
    #expect(t.srt(.both).hasPrefix("1\n00:00:00,000 --> "))
  }
}
