// 转文字的文字稿（插件「转文字」，2026-12-03 拍板页 https://claude.ai/artifact/7itoN6UcazacuMNuFNWify「全部按推荐」，PLAN §10「转文字」）：
// 识别器给的一段段（每段 8–20 秒、几句话，切在停顿处，带每个字 / 英文每个词的起止时间）→ 清理格式 → 太长的按句号拆开；
// 存成录音旁边的同名 .md（人读的样子，开头一行看不见的标记，读回来认时间），导出纯文本、SRT、VTT。全是纯函数，配单测 TranscriptTests。
// - 清理（T6 / 不用拍板的细节）：中文标点前多出来的空格、段首的标点去掉；数字写法照识别器原样。
// - 字幕（E1）：照 Netflix 字幕规范，一条最长 7 秒，中文最多两行、一行 16 个字，英文一行 42 个字符；优先在句号逗号处断，
//   不切开一个词（中文按系统分词的边界）；中文字幕末尾的逗号句号去掉。
// - 用户在别的编辑器里往 .md 加的行（笔记、参会人、把一段拆成两行）原样带着走：读的时候没被认走的行挂在前一段后面
//   （第一段之前的归开头），写的时候照写回去——原来读回来就没了，再点一次总结、纠错、翻译，盘上的也跟着没了
//   （2026-12-25，对标排查 dictation-A2）。窗口里不显示，导出 Markdown 带着。
// - 重新打开的 .md 没有逐字时间：导出字幕时一段里按字数均分时间。
//   ponytail: 均分会差一两秒；要准就重新转一遍（50 倍速），或者把逐字时间另存一份
// - 「听起来是英文」（T3）：转出来的前 30 秒交给系统的语言识别，像另一种装好的语言就提示换；只认得出「中文转了英文录音」
//   这个方向（实测：英文模型把中文转成拼音样的乱词，认不出），所以只提示、不自动换。

import Foundation
import NaturalLanguage

nonisolated struct Transcript: Equatable, Sendable {
  /// 一个字（中文）或一个词（英文）和它的起止时间（秒，从文件开头算）
  struct Word: Equatable, Sendable {
    var start: Double
    var end: Double
    var text: String
  }

  /// 一段：识别器给的一段，或者太长时按句号拆开的一截
  struct Segment: Equatable, Sendable {
    var start: Double
    var end: Double
    var text: String
    /// 逐字时间；从 .md 读回来的没有
    var words: [Word] = []
    /// 谁说的（边录边转时两路各认各的：「我」是麦克风、「对方」是系统声音，第 5 批 A2；只有一路、转文件时没有）。
    /// 存的是写进 .md 的那几个字（以后分说话人能改名）
    var speaker: String?
    /// 大模型纠错前的字（改过才有；第 4 批的「纠错」、第 5 批的边录边改）：.md 里那段后面一行看不见的注释，
    /// 重新打开时照样标出改过的字、能撤回
    var original: String?
    /// 译文（第 6 批「翻译」，X1）：窗口里每段下面对照，.md 里那段后面一行「> 译文」，能导出双语字幕
    var translation: String?
    /// 用户在别的编辑器里加在这一段后面的行（原样，可能好几行）：Kitty 不认识，存的时候照写回去
    var notes: String?
  }

  /// 识别用的语言（Locale.identifier，如 zh_CN）
  var locale: String
  var segments: [Segment]
  /// 录音 / 视频的时长（秒）
  var duration: Double
  /// 转完的时刻
  var created: Date
  /// 大模型写的总结（Markdown；没总结过是 nil）
  var summary: String?
  /// 转的是哪个文件（文件名）：录音旁边的 .md 认它，a.mp4 和 a.m4a 不会互相当成自己的；读回来没有这一项是空的
  var media = ""
  /// 用户改过的标题（和录音的名字不一样时才有）、加在第一段之前的行：同 Segment.notes，照写回去
  var heading: String?
  var notes: String?

  /// 全文（段与段空一行；分了说话人的段前面带「我：」），拷贝全文、纯文本导出用
  var plainText: String {
    segments.map { segment in
      segment.speaker.map { String(localized: "\($0)：") + segment.text } ?? segment.text
    }.joined(separator: "\n\n")
  }
}

// MARK: - 清理和分段

nonisolated extension Transcript {
  /// 中文标点（和全角括号引号）前面的空格、段首的标点去掉，连续空白并成一个
  static func clean(_ text: String) -> String {
    var s = text.replacing(/\s+/, with: " ")
    s = s.replacing(/\s+([，。？！、；：）」』”])/) { $0.output.1 }
    s = s.replacing(/^[\s，。？！、；：,.;:]+/, with: "")
    return s.trimmingCharacters(in: .whitespaces)
  }

  /// 识别器的一段太长（超过 maxSeconds 秒或 maxCharacters 个字）就在句末（。？！.?!）拆开，时间取那个字的；没有逐字时间、
  /// 没有句末的不拆
  static func split(_ segment: Segment, maxSeconds: Double = 20, maxCharacters: Int = 150)
    -> [Segment]
  {
    guard segment.end - segment.start > maxSeconds || segment.text.count > maxCharacters,
      !segment.words.isEmpty
    else { return [segment] }
    var out: [Segment] = []
    var current: [Word] = []
    for word in segment.words {
      current.append(word)
      let text = current.map(\.text).joined()
      let ended = word.text.last.map { "。？！.?!".contains($0) } ?? false
      if ended, text.count >= 20 || word.end - (current.first?.start ?? word.end) >= 5 {
        out.append(
          Segment(
            start: current[0].start, end: word.end, text: clean(text), words: current,
            speaker: segment.speaker))
        current = []
      }
    }
    if !current.isEmpty {
      out.append(
        Segment(
          start: current[0].start, end: current.last!.end,
          text: clean(current.map(\.text).joined()), words: current, speaker: segment.speaker))
    }
    return out.filter { !$0.text.isEmpty }
  }
}

// MARK: - 时间的写法

nonisolated extension Transcript {
  /// 「0:09」「12:05」「1:02:03」（文字稿里每段前的时间）
  static func stamp(_ seconds: Double) -> String {
    let total = seconds.isFinite ? Int(min(max(0, seconds), 1e9)) : 0
    let h = total / 3600
    let m = total / 60 % 60
    let s = total % 60
    return h > 0
      ? "\(h):\(String(format: "%02d", m)):\(String(format: "%02d", s))"
      : "\(m):\(String(format: "%02d", s))"
  }

  /// 读回「0:09」「1:02:03」
  static func seconds(fromStamp stamp: Substring) -> Double? {
    // 文件是不可信的：每节最多 6 位数，免得乘出溢出
    let pieces = stamp.split(separator: ":", omittingEmptySubsequences: false)
    guard pieces.allSatisfy({ (1...6).contains($0.count) }) else { return nil }
    let parts = pieces.map { Int($0) }
    guard parts.count == 2 || parts.count == 3, parts.allSatisfy({ $0 != nil }) else { return nil }
    return Double(parts.compactMap { $0 }.reduce(0) { $0 * 60 + $1 })
  }
}

// MARK: - .md（存在录音旁边的那份）

nonisolated extension Transcript {
  /// 第一行看不见的标记：读回来靠它认出是 Kitty 写的文字稿、拿到语言和时长（标题、小节名会翻译，不拿来认）
  static let marker = "<!-- kitty-transcript v1"
  private static let originalPrefix = "<!-- kitty-original "
  /// 这一段精确的起止（毫秒）：看得见的时间只到秒，按它导字幕会有一闪都不闪的（对标排查 dictation-A3）
  private static let timePrefix = "<!-- kitty-time "
  private static let summaryStart = "<!-- kitty-summary -->"
  private static let summaryEnd = "<!-- /kitty-summary -->"
  /// Kitty 自己写的小节名（中英都认：换了界面语言再读，旧的那行不能当成用户加的）
  private static let summaryTitles: Set<String> = {
    let title: LocalizedStringResource = "## 总结"
    return [title.chinese, title.english]
  }()
  private static let transcriptTitles: Set<String> = {
    let title: LocalizedStringResource = "## 文字稿"
    return [title.chinese, title.english]
  }()

  /// 标记里的文件名：百分号编码（空格、中文都编掉，标记一行里按空格分字段）
  static func encode(_ name: String) -> String {
    name.addingPercentEncoding(
      withAllowedCharacters: .alphanumerics.union(.init(charactersIn: "-._")))
      ?? ""
  }

  /// title：录音的文件名（不带扩展名）；language：语言的显示名（「中文（普通话）」）
  func markdown(title: String, language: String) -> String {
    var lines = [
      "\(Self.marker) locale=\(locale) duration=\(String(format: "%.1f", duration)) "
        + "created=\(Int(created.timeIntervalSince1970)) "
        + "translated=\(segments.contains { $0.translation?.isEmpty == false } ? 1 : 0) "
        + "media=\(Self.encode(media)) -->",
      "# \(heading ?? title)",
      "",
      String(localized: "> 转文字：\(language) · 本机识别 · \(Self.stamp(duration))"),
      "",
    ]
    if let notes { lines += [notes, ""] }
    if let summary, !summary.isEmpty {
      lines += [
        String(localized: "## 总结"), Self.summaryStart, summary, Self.summaryEnd, "",
      ]
    }
    lines += [String(localized: "## 文字稿"), ""]
    for segment in segments {
      let speaker =
        segment.speaker.map(Self.cleanSpeaker).flatMap { $0.isEmpty ? nil : " " + $0 } ?? ""
      lines.append("**[\(Self.stamp(segment.start))]\(speaker)** \(segment.text)")
      if let original = segment.original {
        lines.append("\(Self.originalPrefix)\(Self.encode(original)) -->")
      }
      if let translation = segment.translation?.replacing(/\s*\n\s*/, with: " "),
        !translation.isEmpty
      {
        lines.append("> \(translation)")
      }
      // 写在这一段的最后：0.11 读到不认识的行，就不再认它后面的「纠错前」「译文」
      lines.append("\(Self.timePrefix)\(Self.exact(segment)) -->")
      lines.append("")
      if let notes = segment.notes { lines += [notes, ""] }
    }
    return lines.joined(separator: "\n")
  }

  /// 「20120 23040」：起止各多少毫秒
  private static func exact(_ segment: Segment) -> String {
    [segment.start, segment.end].map {
      String($0.isFinite ? Int((min(max(0, $0), 1e9) * 1000).rounded()) : 0)
    }.joined(separator: " ")
  }

  /// 读回 exact；和看得见的时间对不上的（用户手改过时间）不要
  private static func exact(_ line: String, near start: Double) -> (start: Double, end: Double)? {
    let numbers = line.dropFirst(timePrefix.count).dropLast(4).split(separator: " ").map {
      $0.count <= 12 ? Int($0) : nil
    }
    guard numbers.count == 2, let from = numbers[0], let to = numbers[1], from >= 0, to >= from,
      abs((Double(from) / 1000).rounded(.down) - start) <= 1
    else { return nil }
    return (Double(from) / 1000, Double(to) / 1000)
  }

  /// 说话人写进粗体里：去掉会把格式弄断的 * 和换行，最多 40 个字
  static func cleanSpeaker(_ name: String) -> String {
    String(
      name.filter { $0 != "*" && !$0.isNewline }.trimmingCharacters(in: .whitespaces).prefix(40))
  }

  /// 读回 markdown(title:language:) 写的 .md；不是 Kitty 写的（第一行没有标记）返回 nil。段的起止读 kitty-time 那一行，
  /// 没有的（0.11 及以前写的）结束时间取下一段的开始
  init?(markdown text: String) {
    // 别的编辑器存过的可能是 \r\n（一个字符）：按换行拆
    let lines = text.split(omittingEmptySubsequences: false, whereSeparator: \.isNewline).map(
      String.init)
    guard let first = lines.first, first.hasPrefix(Self.marker) else { return nil }
    func field(_ name: String) -> String? {
      first.firstMatch(of: try! Regex("\(name)=(\\S+)"))?.output[1].substring.map(String.init)
    }
    // 文件是不可信的：数字只收有限、范围合理的（inf、nan、1e300 后面换算时会崩）
    func number(_ name: String, in range: ClosedRange<Double>) -> Double {
      field(name).flatMap(Double.init).flatMap { $0.isFinite && range.contains($0) ? $0 : nil } ?? 0
    }
    locale = field("locale") ?? "zh_CN"
    duration = number("duration", in: 0...10_000_000)
    created = Date(timeIntervalSince1970: number("created", in: 0...4_000_000_000))
    media = field("media").flatMap { $0.removingPercentEncoding } ?? ""
    var summaryLines = 0..<0
    if let a = lines.firstIndex(of: Self.summaryStart),
      let b = lines.firstIndex(of: Self.summaryEnd),
      a < b
    {
      summary = lines[(a + 1)..<b].joined(separator: "\n")
      summaryLines = a..<(b + 1)
    }
    var segments: [Segment] = []
    // 没被认走的行：攒着，碰到下一段（或者到头了）挂到前一段后面；还没有段的归开头
    var loose: [String] = []
    var opening: String?
    func keepLoose() {
      let text = loose.joined(separator: "\n").trimmingCharacters(in: .newlines)
      loose = []
      guard text.contains(where: { !$0.isWhitespace }) else { return }
      if segments.isEmpty { opening = text } else { segments[segments.count - 1].notes = text }
    }
    // 标题、「> 转文字：…」、「## 文字稿」各只有一行，都在第一段之前
    var (titleRead, infoRead, sectionRead) = (false, false, false)
    // 没翻译过的稿子里，段下面的「> …」是用户写的批注，不是译文（写的时候在标记里记着；0.11 及以前写的没记，照旧当译文）
    let hasTranslations = field("translated") != "0"
    // 是不是还在刚读出来的段那几行里（空行之前）：「纠错前」「> 译文」只认这里的，别处的不挂到不相干的段上
    var afterSegment = false
    var hasExactEnd = false
    for (i, line) in lines.enumerated().dropFirst() where !summaryLines.contains(i) {
      if afterSegment, line.hasPrefix(Self.originalPrefix), line.hasSuffix(" -->") {
        let encoded = line.dropFirst(Self.originalPrefix.count).dropLast(4)
        segments[segments.count - 1].original = String(encoded).removingPercentEncoding
        continue
      }
      if afterSegment, hasTranslations, line.hasPrefix("> "),
        segments[segments.count - 1].translation == nil
      {
        segments[segments.count - 1].translation = String(line.dropFirst(2))
        continue
      }
      if line.hasPrefix(Self.timePrefix), line.hasSuffix(" -->") {
        if afterSegment, let time = Self.exact(line, near: segments[segments.count - 1].start) {
          segments[segments.count - 1].start = time.start
          segments[segments.count - 1].end = time.end
          hasExactEnd = true
        }
        continue
      }
      guard let match = line.firstMatch(of: /^\*\*\[([0-9:]+)\](?: ([^*]{1,40}))?\*\* (.*)$/),
        let start = Self.seconds(fromStamp: match.output.1)
      else {
        if line.isEmpty { afterSegment = false }
        // Kitty 自己的行（标题、说明、小节名、落了单的看不见的标记）不算用户加的：除了标记都只认第一段之前的那一处，
        // 「## 总结」还得下面就是总结——用户自己也会写「## 总结」。空行只留在加的几行中间
        if line == Self.summaryStart || line == Self.summaryEnd
          || line.hasPrefix(Self.originalPrefix)
          || (Self.summaryTitles.contains(line) && summaryLines.contains(i + 1))
        {
          continue
        } else if segments.isEmpty, !sectionRead, Self.transcriptTitles.contains(line) {
          sectionRead = true
        } else if segments.isEmpty, !titleRead, line.hasPrefix("# ") {
          titleRead = true
          let title = String(line.dropFirst(2))
          if !media.isEmpty, title != (media as NSString).deletingPathExtension { heading = title }
        } else if segments.isEmpty, !infoRead, line.wholeMatch(of: /> .+ · [0-9:]+/) != nil {
          infoRead = true
        } else if !loose.isEmpty || !line.isEmpty {
          loose.append(line)
        }
        continue
      }
      keepLoose()
      if !segments.isEmpty, !hasExactEnd {
        segments[segments.count - 1].end = max(segments[segments.count - 1].start, start)
      }
      hasExactEnd = false
      segments.append(
        Segment(
          start: start, end: start, text: String(match.output.3),
          speaker: match.output.2.map(String.init)))
      afterSegment = true
    }
    keepLoose()
    if !segments.isEmpty, !hasExactEnd {
      segments[segments.count - 1].end = max(segments.last!.start, duration)
    }
    self.segments = segments
    notes = opening
  }

  /// 重新转之后把上一份里用户加的行接过来：各段后面的按时刻挂到新稿子里那时候的一段后面，标题、开头的照旧
  mutating func keepNotes(of old: Transcript) {
    heading = old.heading
    var opening = [old.notes]
    for segment in old.segments {
      guard let added = segment.notes else { continue }
      if let i = segments.lastIndex(where: { $0.start <= segment.start + 0.5 }) {
        segments[i].notes = [segments[i].notes, added].compactMap { $0 }.joined(separator: "\n\n")
      } else {
        opening.append(added)
      }
    }
    let kept = opening.compactMap { $0 }
    notes = kept.isEmpty ? nil : kept.joined(separator: "\n\n")
  }
}

// MARK: - 字幕

nonisolated extension Transcript {
  /// 一条字幕
  struct Cue: Equatable, Sendable {
    var start: Double
    var end: Double
    /// 已经按行折好（中文两行时中间一个换行）
    var text: String
  }

  static let cueMaxSeconds = 7.0
  static let cueLineCJK = 16
  static let cueLineLatin = 42

  /// 字幕里放什么（第 6 批）：原文、只要译文、原文下面跟着译文。没有译文的段照原文
  enum SubtitleText: Sendable {
    case original, translation, both
  }

  func cues(_ text: SubtitleText) -> [Cue] {
    spread.flatMap { segment -> [Cue] in
      let cues = Self.cues(for: segment)
      guard text != .original, let translation = segment.translation, !translation.isEmpty else {
        return cues
      }
      if text == .translation {
        // 译文没有逐字时间：按字数均分这段的时长（同重新打开的 .md）
        return Self.cues(
          for: Segment(start: segment.start, end: segment.end, text: translation))
      }
      // 双语：译文按原文每条的字数分到各条下面（不切开一个词）
      let pieces = Self.distribute(translation, over: cues.map { $0.text.count })
      return zip(cues, pieces).map { cue, piece in
        var cue = cue
        if !piece.isEmpty { cue.text += "\n" + piece }
        return cue
      }
    }
  }

  /// 把一段字按权重分成几截（纯函数）：按系统分词的边界，每个词放进它中点落在的那一截；可能有空的截
  static func distribute(_ text: String, over weights: [Int]) -> [String] {
    guard weights.count > 1 else { return weights.isEmpty ? [] : [clean(text)] }
    let tokens = words(of: Segment(start: 0, end: 1, text: text)).map(\.text)
    let total = Double(max(1, tokens.reduce(0) { $0 + $1.count }))
    let weightTotal = Double(max(1, weights.reduce(0, +)))
    var bounds: [Double] = []
    var sum = 0
    for weight in weights {
      sum += weight
      bounds.append(Double(sum) / weightTotal)
    }
    var out = [String](repeating: "", count: weights.count)
    var position = 0
    for token in tokens {
      let middle = (Double(position) + Double(token.count) / 2) / total
      out[bounds.firstIndex { middle <= $0 } ?? weights.count - 1] += token
      position += token.count
    }
    return out.map(clean)
  }

  /// 切字幕：每段先拿到一串「词」（有逐字时间就把相邻的字按系统分词并成词，没有就按字数均分这段的时间），
  /// 攒到放不下（两行）、超过 7 秒、碰到句末、停顿超过 0.6 秒，或者攒够半条又碰到逗号就出一条
  func cues() -> [Cue] {
    spread.flatMap { Self.cues(for: $0) }
  }

  /// 导字幕用的段：没有精确起止的老文字稿里，同一秒开始的几段前面的都没有时长——按字数分到下一个不同的时刻为止
  /// （每段至少半秒；对标排查 dictation-A3）
  private var spread: [Segment] {
    var out = segments
    var i = 0
    while i < out.count {
      let start = out[i].start
      guard out[i].end <= start else {
        i += 1
        continue
      }
      var last = i
      while last + 1 < out.count, out[last].end <= start, out[last + 1].start == start { last += 1 }
      let length = max(out[last].end - start, 0.5 * Double(last - i + 1))
      let total = Double(max(1, out[i...last].reduce(0) { $0 + $1.text.count }))
      var from = start
      for k in i...last {
        out[k].start = from
        from += length * Double(max(1, out[k].text.count)) / max(total, Double(last - i + 1))
        out[k].end = from
        out[k].words = []
      }
      i = last + 1
    }
    return out
  }

  static func cues(for segment: Segment) -> [Cue] {
    let words = Self.words(of: segment)
    guard !words.isEmpty else { return [] }
    let cjk = words.contains { isCJK($0.text) }
    let capacity = (cjk ? cueLineCJK : cueLineLatin) * 2
    var cues: [Cue] = []
    var current: [Word] = []
    func flush() {
      guard let first = current.first, let last = current.last else { return }
      let text = clean(current.map(\.text).joined())
      current = []
      guard !text.isEmpty else { return }
      // 重新打开的 .md 一段的结束取下一段的开始，停顿也摊进了字里：一条最长 7 秒
      cues.append(
        Cue(
          start: first.start, end: min(last.end, first.start + cueMaxSeconds),
          text: wrap(trimEnd(text, cjk: cjk), cjk: cjk)))
    }
    for word in words {
      if let first = current.first, let last = current.last {
        let joined = current.map(\.text).joined() + word.text
        if !fits(clean(joined), cjk: cjk) || word.end - first.start > cueMaxSeconds
          || word.start - last.end > 0.6
        {
          flush()
        }
      }
      current.append(word)
      let tail = word.text.trimmingCharacters(in: .whitespaces).last
      if let tail, "。？！.?!".contains(tail) {
        flush()
      } else if let tail, "，,；;".contains(tail),
        width(current.map(\.text).joined(), cjk: cjk) >= capacity / 4
      {
        flush()
      }
    }
    flush()
    return cues
  }

  /// 一段的「词」：逐字时间按系统分词的边界并起来（不在词中间断）；没有逐字时间就按词把这段的时长按字数均分
  static func words(of segment: Segment) -> [Word] {
    let text = segment.words.isEmpty ? segment.text : segment.words.map(\.text).joined()
    let tokenizer = NLTokenizer(unit: .word)
    tokenizer.string = text
    // 每个词的结束位置（字符偏移）；标点、空格不是词，跟着前面的词走
    var ends = Set<Int>()
    tokenizer.enumerateTokens(in: text.startIndex..<text.endIndex) { range, _ in
      ends.insert(text.distance(from: text.startIndex, to: range.upperBound))
      return true
    }
    // offset 处能不能断：后面是标点就不断（标点贴在前面那个词上）；后面是空格、前面是标点或空格就断；否则看分词
    func isBoundary(_ offset: Int, previous: Character?, next: Character?) -> Bool {
      guard let next else { return true }
      if next.isWhitespace { return true }
      if next.isPunctuation { return false }
      if let previous, previous.isPunctuation || previous.isWhitespace { return true }
      return ends.contains(offset)
    }
    if segment.words.isEmpty {
      let chars = Array(text)
      guard !chars.isEmpty else { return [] }
      let per = (segment.end - segment.start) / Double(chars.count)
      var out: [Word] = []
      var start = 0
      for i in chars.indices
      where isBoundary(i + 1, previous: chars[i], next: i + 1 < chars.count ? chars[i + 1] : nil) {
        out.append(
          Word(
            start: segment.start + per * Double(start), end: segment.start + per * Double(i + 1),
            text: String(chars[start...i])))
        start = i + 1
      }
      return out
    }
    var out: [Word] = []
    var pending: Word?
    var offset = 0
    for (k, word) in segment.words.enumerated() {
      offset += word.text.count
      pending =
        pending.map { Word(start: $0.start, end: word.end, text: $0.text + word.text) } ?? word
      let next = k + 1 < segment.words.count ? segment.words[k + 1].text.first : nil
      if isBoundary(offset, previous: word.text.last, next: next), let p = pending {
        out.append(p)
        pending = nil
      }
    }
    if let pending { out.append(pending) }
    return out
  }

  /// 折成两行以内、每行都放得下
  static func fits(_ text: String, cjk: Bool) -> Bool {
    let limit = cjk ? cueLineCJK : cueLineLatin
    let lines = wrap(trimEnd(text, cjk: cjk), cjk: cjk).split(separator: "\n")
    return lines.count <= 2 && lines.allSatisfy { width(String($0), cjk: cjk) <= limit }
  }

  static func isCJK(_ text: String) -> Bool {
    text.unicodeScalars.contains {
      (0x4E00...0x9FFF).contains($0.value) || (0x3040...0x30FF).contains($0.value)
    }
  }

  /// 字幕里占几格：中文按汉字数（英文字母算半个），英文按字符数
  static func width(_ text: String, cjk: Bool) -> Int {
    guard cjk else { return text.count }
    let han = text.unicodeScalars.filter {
      (0x3000...0x9FFF).contains($0.value) || (0xFF00...0xFFEF).contains($0.value)
    }.count
    return han + (text.count - han + 1) / 2
  }

  /// 中文字幕末尾的逗号句号去掉（字幕规范：中文字幕不用这两个，换成空格或换行）
  static func trimEnd(_ text: String, cjk: Bool) -> String {
    guard cjk else { return text }
    var s = text
    while let last = s.last, "，。、".contains(last) { s.removeLast() }
    return s
  }

  /// 放不下一行就折成两行：中文在中间附近的标点或词边界处折，英文在中间附近的空格处折
  static func wrap(_ text: String, cjk: Bool) -> String {
    let limit = cjk ? cueLineCJK : cueLineLatin
    guard width(text, cjk: cjk) > limit else { return text }
    let chars = Array(text)
    // 能折的位置：空格、中文标点后面，中文另加分词的边界（不在词中间折）
    var cuts = Set(
      chars.indices.filter { i in
        i > 0 && (chars[i] == " " || (cjk && "，、；：".contains(chars[i - 1])))
      })
    if cjk {
      let tokenizer = NLTokenizer(unit: .word)
      tokenizer.string = text
      tokenizer.enumerateTokens(in: text.startIndex..<text.endIndex) { range, _ in
        cuts.insert(text.distance(from: text.startIndex, to: range.upperBound))
        return true
      }
    }
    cuts = cuts.filter { $0 > 0 && $0 < chars.count }
    func lines(_ cut: Int) -> (String, String) {
      (
        String(chars[..<cut]).trimmingCharacters(in: .whitespaces),
        String(chars[cut...]).trimmingCharacters(in: .whitespaces)
      )
    }
    // 挑两行里较长那行最短的位置；一样长时标点后面的优先
    let cut =
      cuts.min { a, b in
        let (a1, a2) = lines(a)
        let (b1, b2) = lines(b)
        let wa = max(width(a1, cjk: cjk), width(a2, cjk: cjk))
        let wb = max(width(b1, cjk: cjk), width(b2, cjk: cjk))
        if wa != wb { return wa < wb }
        return "，、；：".contains(chars[a - 1]) && !"，、；：".contains(chars[b - 1])
      } ?? chars.count / 2
    let (first, second) = lines(cut)
    return first + "\n" + second
  }

  /// SRT：序号、「00:00:01,234 --> 00:00:03,000」、文字、空行
  func srt(_ text: SubtitleText = .original) -> String {
    cues(text).enumerated().map { i, cue in
      "\(i + 1)\n\(Self.cueTime(cue.start, comma: true)) --> \(Self.cueTime(cue.end, comma: true))\n\(cue.text)\n"
    }.joined(separator: "\n")
  }

  /// VTT：开头「WEBVTT」，时间用句点
  func vtt(_ text: SubtitleText = .original) -> String {
    "WEBVTT\n\n"
      + cues(text).map { cue in
        "\(Self.cueTime(cue.start, comma: false)) --> \(Self.cueTime(cue.end, comma: false))\n\(cue.text)\n"
      }.joined(separator: "\n")
  }

  static func cueTime(_ seconds: Double, comma: Bool) -> String {
    let ms = seconds.isFinite ? Int((min(max(0, seconds), 1e9) * 1000).rounded()) : 0
    let h = ms / 3_600_000
    let m = ms / 60_000 % 60
    let s = ms / 1000 % 60
    return String(format: "%02d:%02d:%02d%@%03d", h, m, s, comma ? "," : ".", ms % 1000)
  }
}

// MARK: - 「听起来是英文」

nonisolated extension Transcript {
  /// 前 30 秒转出来的字像另一种语言（系统语言识别有九成把握）、而且那种语言在 candidates 里（支持、装好了）时，给出它；
  /// 否则 nil。candidates 按偏好排（同一种语言有几个地区时取第一个）
  static func suggestedLocale(
    for segments: [Segment], current: Locale, candidates: [Locale], within seconds: Double = 30
  ) -> Locale? {
    let head = segments.filter { $0.start < seconds }.map(\.text).joined(separator: " ")
    guard head.count >= 12 else { return nil }
    let recognizer = NLLanguageRecognizer()
    recognizer.processString(head)
    guard let (language, confidence) = recognizer.languageHypotheses(withMaximum: 1).first,
      confidence >= 0.9
    else { return nil }
    let code = language.rawValue.split(separator: "-").first.map(String.init) ?? language.rawValue
    guard code != current.language.languageCode?.identifier else { return nil }
    return candidates.first { $0.language.languageCode?.identifier == code }
  }
}
