// 边录边转（插件「转文字」第 5 批，拍板 L1 / A2，PLAN §10「转文字」）：录屏、录音时把声音交给系统的识别器，录着就出字
// （字幕窗 LiveCaptionPanel：白字是定稿、灰字是还在变的草稿），录完就是文字稿——存成文件旁边的同名 .md，点「转文字」直接打开。
// - 两路各认各的（A2）：麦克风是「我」，系统声音是「对方」（线上会议抢话不再丢）；只录一路时不标。对方好几个人分不开（第二期）。
// - 声音从哪来：录屏、录系统声音走录屏管线的样本回调（RecordingEvents 的 listen）；只录麦克风时 AVAudioRecorder 拿不到样本，
//   另开一个 AVAudioEngine 听同一个输入（MicrophoneTap）。回调线程里换成识别器要的 16 kHz 单声道 Int16（LiveAudio，纯函数；
//   12-03 实测 bestAvailableAudioFormat 就是它），带上这一块的开始时刻（主机时钟）投进那一路的 AsyncStream，样本不带出回调
//   （mac-native §3：只投 Sendable 的 AnalyzerInput，回调这边不加状态、不加锁）。
// - 时间：识别器给的是主机时钟上的时刻；录制每段开始、暂停的时刻记在 LiveTimeline 里，换成文件里的时刻（暂停的时间不算）。
//   ponytail: 认为录屏管线的样本时刻是主机时钟（CoreMedia 采集的惯例，没在真机上核对过）；对不上的话字幕时间会整体偏，
//   换算后夹在 0…录制时长里。核对办法：RecordingProbeTests 里录一段，比第一块样本的时刻和 CMClockGetHostTimeClock 的当前值
// - 识别在系统服务里跑（12-03 实测平均 4% 个核、31–33 MB，本进程多 11 MB）；草稿 0.14 s 跟手，一段说完 1 s 左右定稿。
// - 语言：同转文字（设置 › 转文字的识别语言）；模型没装的不替用户下载，这次不出字（调用方岛上说一声）。

import AVFoundation
import OSLog
import Speech

/// 录制的声音样本 → 识别器的输入（16 kHz 单声道 Int16）。在录制的回调线程里调，纯函数
nonisolated enum LiveAudio {
  static let rate = 16_000.0

  /// 几个声道的 Float 样本混成单声道、重采样到 16 kHz、换成 Int16。降采样时每个输出点取它覆盖的那几个输入点的平均
  /// （粗的防混叠，对识别够用），升采样（8 kHz 的蓝牙麦克风）取最近的点。interleaved：声道交错放；不然一个声道放完放下一个
  static func resample(_ samples: [Float], channels: Int, interleaved: Bool, rate: Double)
    -> [Int16]
  {
    guard channels > 0, rate > 0 else { return [] }
    let frames = samples.count / channels
    guard frames > 0 else { return [] }
    func mono(_ i: Int) -> Float {
      var sum: Float = 0
      for c in 0..<channels {
        sum += interleaved ? samples[i * channels + c] : samples[c * frames + i]
      }
      return sum / Float(channels)
    }
    let step = rate / Self.rate
    let count = Int((Double(frames) / step).rounded(.down))
    var out = [Int16](repeating: 0, count: count)
    for k in 0..<count {
      let lo = min(frames - 1, Int(Double(k) * step))
      let hi = max(lo + 1, min(frames, Int(Double(k + 1) * step)))
      var sum: Float = 0
      for i in lo..<hi { sum += mono(i) }
      out[k] = Int16(max(-1, min(1, sum / Float(hi - lo))) * 32767)
    }
    return out
  }

  /// 一块录制样本（录屏管线的 .audio / .microphone）→ 换好的一块；不是 Float32 线性 PCM 的跳过
  static func chunk(_ buffer: CMSampleBuffer) -> LiveChunk? {
    guard let format = buffer.formatDescription?.audioStreamBasicDescription,
      let samples = RecordingEvents.floatSamples(buffer)
    else { return nil }
    let pcm = resample(
      samples, channels: Int(format.mChannelsPerFrame),
      interleaved: format.mFormatFlags & kAudioFormatFlagIsNonInterleaved == 0,
      rate: format.mSampleRate)
    let time = buffer.presentationTimeStamp
    return pcm.isEmpty ? nil : LiveChunk(samples: pcm, start: time.isNumeric ? time.seconds : nil)
  }

  /// 麦克风（AVAudioEngine 的 tap）的一块 → 换好的一块
  static func chunk(_ buffer: AVAudioPCMBuffer, at time: AVAudioTime) -> LiveChunk? {
    guard let data = buffer.floatChannelData else { return nil }
    let frames = Int(buffer.frameLength)
    let channels = Int(buffer.format.channelCount)
    let interleaved = buffer.format.isInterleaved
    var samples: [Float] = []
    samples.reserveCapacity(frames * channels)
    if interleaved {
      samples.append(contentsOf: UnsafeBufferPointer(start: data[0], count: frames * channels))
    } else {
      for c in 0..<channels {
        samples.append(contentsOf: UnsafeBufferPointer(start: data[c], count: frames))
      }
    }
    let pcm = resample(
      samples, channels: channels, interleaved: interleaved, rate: buffer.format.sampleRate)
    let start = time.isHostTimeValid ? AVAudioTime.seconds(forHostTime: time.hostTime) : nil
    return pcm.isEmpty ? nil : LiveChunk(samples: pcm, start: start)
  }

  /// 换好的样本 → 识别器的输入（开始时刻按 16 kHz 的采样点记）
  @available(macOS 26, *)
  static func input(_ pcm: [Int16], at sample: Int64) -> AnalyzerInput? {
    guard !pcm.isEmpty,
      let format = AVAudioFormat(
        commonFormat: .pcmFormatInt16, sampleRate: rate, channels: 1, interleaved: true),
      let buffer = AVAudioPCMBuffer(pcmFormat: format, frameCapacity: AVAudioFrameCount(pcm.count)),
      let channel = buffer.int16ChannelData?[0]
    else { return nil }
    buffer.frameLength = AVAudioFrameCount(pcm.count)
    pcm.withUnsafeBufferPointer { channel.update(from: $0.baseAddress!, count: pcm.count) }
    return AnalyzerInput(
      buffer: buffer, bufferStartTime: CMTime(value: sample, timescale: CMTimeScale(rate)))
  }

  /// 一块的开始放在第几个采样点（纯函数，配单测）：按时刻（离 origin 多少秒）算，但不早于上一块的结尾、不早于 0——
  /// 分析器碰到和上一块重叠、往回走的时刻会整个停掉（实测「Audio input timestamp overlaps or precedes prior audio input」，
  /// 换算的舍入、录屏管线的时刻抖动都会碰到）。没有时刻的接着上一块
  static func startSample(_ start: Double?, origin: Double, after previousEnd: Int64?) -> Int64 {
    let floor = max(0, previousEnd ?? 0)
    guard let start, start.isFinite else { return floor }
    let wanted = ((start - origin) * rate).rounded()
    guard wanted.isFinite, abs(wanted) < 1e15 else { return floor }
    return max(floor, Int64(wanted))
  }
}

/// 回调线程里换好的一块：16 kHz 单声道 Int16，和它的开始时刻（主机时钟，秒；没有就是 nil）
nonisolated struct LiveChunk: Sendable {
  var samples: [Int16]
  var start: Double?
}

/// 交给分析器的那一路输入：一块块按 LiveAudio.startSample 对齐到采样点、绝不和上一块重叠。状态在迭代器里
/// （分析器自己拉，不在主线程、不加锁）
@available(macOS 26, *)
nonisolated struct LiveInputs: AsyncSequence, Sendable {
  let chunks: AsyncStream<LiveChunk>
  /// 时刻从哪里算起（主机时钟，秒）：分析器的时间轴从 0 附近开始
  let origin: Double

  struct AsyncIterator: AsyncIteratorProtocol {
    var base: AsyncStream<LiveChunk>.Iterator
    let origin: Double
    var end: Int64?

    mutating func next() async -> AnalyzerInput? {
      while let chunk = await base.next(isolation: #isolation) {
        let start = LiveAudio.startSample(chunk.start, origin: origin, after: end)
        end = start + Int64(chunk.samples.count)
        if let input = LiveAudio.input(chunk.samples, at: start) { return input }
      }
      return nil
    }
  }

  func makeAsyncIterator() -> AsyncIterator {
    AsyncIterator(base: chunks.makeAsyncIterator(), origin: origin)
  }
}

/// 识别器时间轴上的时刻（离这次开始多少秒）→ 录下的文件里的时刻：录着的几段首尾相接，暂停的时间不算（纯函数，配单测）
nonisolated struct LiveTimeline: Equatable, Sendable {
  struct Span: Equatable, Sendable {
    var start: Double
    /// 还在录的那段是 nil
    var end: Double?
  }
  private(set) var spans: [Span] = []

  /// 开始写了（开录、继续）
  mutating func began(at time: Double) {
    guard spans.last.map({ $0.end != nil }) ?? true else { return }
    spans.append(Span(start: time))
  }

  /// 暂停了（这一段写完）
  mutating func paused(at time: Double) {
    guard let last = spans.last, last.end == nil else { return }
    spans[spans.count - 1].end = max(last.start, time)
  }

  /// 换成文件里的时刻：落在暂停里的算下一段的开头，开录之前的算 0
  func fileTime(_ host: Double) -> Double {
    var before = 0.0
    for span in spans {
      if host < span.start { return before }
      let end = span.end ?? .infinity
      if host <= end { return before + host - span.start }
      before += end - span.start
    }
    return before
  }

  /// 一段文字稿（连同逐字时间）换到文件的时间上
  func mapped(_ segment: Transcript.Segment) -> Transcript.Segment {
    var out = segment
    out.start = fileTime(segment.start)
    out.end = max(out.start, fileTime(segment.end))
    out.words = segment.words.map {
      var word = $0
      word.start = fileTime($0.start)
      word.end = max(word.start, fileTime($0.end))
      return word
    }
    return out
  }

  /// 现在（主机时钟，秒）
  static var now: Double { CMClockGetTime(CMClockGetHostTimeClock()).seconds }
}

/// 外放开会时麦克风把对方的声音又录了一遍（录屏管线、AVAudioEngine 给的都是没做回声消除的原始输入）：「我」那一路的一句和
/// 「对方」那一路时间上挨着的一句差不多一样，就当是回声，留「对方」那句（纯函数，配单测）。
/// ponytail: 两路切句的地方不一样时（一句被切成两截）对不上、照样留着；戴耳机就没有这个问题
nonisolated enum LiveEcho {
  /// 两句的时间隔得不超过这么多秒才比
  static let slack = 1.5

  static func isEcho(_ mine: Transcript.Segment, of theirs: Transcript.Segment) -> Bool {
    guard mine.start <= theirs.end + slack, theirs.start <= mine.end + slack else { return false }
    // 比识别出来的原样（改过的那句改之前的字）：两边被大模型改过的地方不一样，比改过的会对不上
    let a = Array((mine.original ?? mine.text).filter { !$0.isPunctuation && !$0.isWhitespace })
    let b = Array((theirs.original ?? theirs.text).filter { !$0.isPunctuation && !$0.isWhitespace })
    guard a.count >= 4, b.count >= 4 else { return false }
    // 两句共有的字（最长公共子序列）占长的那句七成以上：长短差得多的不算（短句在长句里凑得出来）
    let common = a.count - b.difference(from: a).removals.count
    return Double(common) >= 0.7 * Double(max(a.count, b.count))
  }
}

/// 边录边转接进录制的口子（录屏的 ScreenRecorder、录音的 AudioRecorder 用；这几样 macOS 15 上也有，录制那边不用判断系统版本）
struct LiveHooks {
  /// 录屏管线的一块声音样本（任意线程；第二个参数：是不是麦克风那一路）
  let listen: @Sendable (CMSampleBuffer, Bool) -> Void
  /// 只录麦克风时 AVAudioEngine 的一块（音频线程）
  let tap: @Sendable (AVAudioPCMBuffer, AVAudioTime) -> Void
  /// 开始写了 / 暂停了（主线程）
  let span: (Bool) -> Void
  /// 开流之前定下来真录哪几路（麦克风开着但没拿到授权时没有那一路；主线程）：麦克风、系统声音
  let lanes: (Bool, Bool) -> Void
}

@available(macOS 26, *)
@MainActor @Observable final class LiveTranscriber {
  nonisolated enum Source: Hashable, Sendable {
    case microphone, system
  }

  /// 字幕窗的一行：定稿或者那一路正在出的草稿
  struct Line: Identifiable, Equatable {
    var id: String
    var speaker: String?
    var text: String
    var isDraft: Bool
  }

  /// 定稿（主机时钟的时刻，按开始时刻排）
  private(set) var finals: [Transcript.Segment] = []
  /// 每一路正在出的草稿（截图自检直接写）
  var drafts: [Source: String] = [:]
  /// 识别用的语言（开始之后才有）
  private(set) var locale: Locale?
  /// 两路都录时每句标「我」「对方」
  private(set) var labels: Bool
  @ObservationIgnored var timeline = LiveTimeline()
  @ObservationIgnored let hooks: LiveHooks

  private typealias Pipe = (
    stream: AsyncStream<LiveChunk>, continuation: AsyncStream<LiveChunk>.Continuation
  )
  @ObservationIgnored private var pipes: [Source: Pipe]
  /// 这次的时间从哪里算起（主机时钟，秒）：识别器的时间轴、LiveTimeline 都是离它多少秒
  @ObservationIgnored let origin = LiveTimeline.now
  @ObservationIgnored private var analyzers: [SpeechAnalyzer] = []
  @ObservationIgnored private var readers: [Task<Void, Never>] = []
  @ObservationIgnored private var cancelled = false

  init(sources: Set<Source>) {
    var pipes: [Source: Pipe] = [:]
    for source in sources {
      // 分析器开起来之前（登记语言要零点几秒）来的样本先攒着；约 40 s 还没开起来就只留最新的
      pipes[source] = AsyncStream.makeStream(
        of: LiveChunk.self, bufferingPolicy: .bufferingNewest(2_000))
    }
    self.pipes = pipes
    labels = sources.count > 1
    let feeds = pipes.mapValues(\.continuation)
    var timelineHook: (Bool) -> Void = { _ in }
    var lanesHook: (Bool, Bool) -> Void = { _, _ in }
    hooks = LiveHooks(
      listen: { buffer, microphone in
        guard let feed = feeds[microphone ? .microphone : .system],
          let chunk = LiveAudio.chunk(buffer)
        else { return }
        feed.yield(chunk)
      },
      tap: { buffer, time in
        guard let feed = feeds[.microphone], let chunk = LiveAudio.chunk(buffer, at: time) else {
          return
        }
        feed.yield(chunk)
      },
      span: { timelineHook($0) },
      lanes: { lanesHook($0, $1) })
    timelineHook = { [weak self] recording in
      guard let self else { return }
      let now = LiveTimeline.now - origin
      if recording { timeline.began(at: now) } else { timeline.paused(at: now) }
    }
    lanesHook = { [weak self] microphone, system in
      self?.keep(microphone: microphone, system: system)
    }
  }

  /// 还有没有要认的那一路
  var hasLanes: Bool { !pipes.isEmpty }

  /// 真录的只有这几路：别的那一路收掉（不空开一个分析器），标不标「我」「对方」按剩下的
  func keep(microphone: Bool, system: Bool) {
    for (source, pipe) in pipes where source == .microphone ? !microphone : !system {
      pipe.continuation.finish()
      pipes[source] = nil
    }
    labels = pipes.count > 1
  }

  static func speaker(_ source: Source) -> String {
    source == .microphone ? String(localized: "我") : String(localized: "对方")
  }

  /// 开始识别：没有本机识别、模型要下载时抛 Transcriber.Failure（这次不出字）。中途被 cancel 了就不开、直接回来
  /// （第七轮体检 E17：开录后马上移除插件、放弃录制时，原来照样建分析器和读结果的任务——输入已经收掉、finish 又不再收尾，
  /// 它们一直挂到退出。所以每个 await 之后都看一眼）
  func start(locale preferred: Locale) async throws {
    let resolved = await Transcriber.locale(for: preferred)
    guard !cancelled else { return }
    guard let locale = resolved else { throw Transcriber.Failure.unsupportedLanguage }
    let ready = await Transcriber.isReady(locale)
    guard !cancelled else { return }
    guard ready else { throw Transcriber.Failure.needsDownload }
    try await Transcriber.install(locale)  // 系统里有的只登记
    guard !cancelled else { return }
    self.locale = locale
    for (source, pipe) in pipes {
      let module = SpeechTranscriber(
        locale: locale, transcriptionOptions: [],
        reportingOptions: [.volatileResults, .fastResults],
        attributeOptions: [.audioTimeRange])
      // 回调里按 16 kHz 单声道 Int16 换好：识别器要的格式不是它就不开（实测是它，以后的系统变了才会走到这里）
      guard let format = await SpeechAnalyzer.bestAvailableAudioFormat(compatibleWith: [module]),
        format.sampleRate == LiveAudio.rate, format.channelCount == 1,
        format.commonFormat == .pcmFormatInt16
      else { throw Transcriber.Failure.failed(String(localized: "识别器要的声音格式变了")) }
      guard !cancelled else { return }
      let analyzer = SpeechAnalyzer(
        modules: [module], options: .init(priority: .userInitiated, modelRetention: .whileInUse))
      try await analyzer.start(inputSequence: LiveInputs(chunks: pipe.stream, origin: origin))
      // 开分析器的这一下里被 cancel 了：cancel 那时它还不在 analyzers 里，这里自己停掉
      guard !cancelled else { return await analyzer.cancelAndFinishNow() }
      analyzers.append(analyzer)
      let speaker = labels ? Self.speaker(source) : nil
      readers.append(
        Task { [weak self] in
          do {
            for try await result in module.results {
              guard let self else { return }
              if result.isFinal {
                var segment = Transcriber.segment(from: result)
                segment.speaker = speaker
                if !segment.text.isEmpty {
                  for piece in Transcript.split(segment) { insert(piece, from: source) }
                }
                drafts[source] = nil
              } else {
                let text = Transcript.clean(String(result.text.characters))
                drafts[source] = text.isEmpty ? nil : text
              }
            }
          } catch {
            Log.record.error("边录边转出错：\(error.localizedDescription, privacy: .public)")
          }
        })
    }
  }

  /// 定稿按开始时刻插进去（两路交错着来；截图自检也用它）。两路都录时去掉回声：「我」那句像「对方」的就不要
  func insert(_ segment: Transcript.Segment, from source: Source? = nil) {
    guard !cancelled else { return }
    if labels, let source {
      let me = Self.speaker(.microphone)
      let them = Self.speaker(.system)
      if source == .microphone,
        finals.contains(where: { $0.speaker == them && LiveEcho.isEcho(segment, of: $0) })
      {
        return
      }
      if source == .system {
        finals.removeAll { $0.speaker == me && LiveEcho.isEcho($0, of: segment) }
      }
    }
    let index = finals.lastIndex { $0.start <= segment.start }.map { $0 + 1 } ?? 0
    finals.insert(segment, at: index)
    enqueueCorrection(segment)
  }

  /// 字幕窗显示的：最后几条定稿 + 每一路正在出的草稿
  func lines(last count: Int) -> [Line] {
    let tail = finals.indices.suffix(count).map { i in
      Line(id: "final-\(i)", speaker: finals[i].speaker, text: finals[i].text, isDraft: false)
    }
    let pending = [Source.microphone, .system].compactMap { source in
      drafts[source].map {
        Line(
          id: "draft-\(source)", speaker: labels ? Self.speaker(source) : nil, text: $0,
          isDraft: true)
      }
    }
    return Array((tail + pending).suffix(count))
  }

  /// 录完：送进去的都定稿（等识别器收工，零点几秒），返回换到文件时间上的文字稿段。没开起来的直接是已有的（空的）
  func finish() async -> [Transcript.Segment] {
    guard !cancelled else { return [] }
    for pipe in pipes.values { pipe.continuation.finish() }
    for analyzer in analyzers {
      do {
        try await analyzer.finalizeAndFinishThroughEndOfInput()
      } catch {
        Log.record.error("边录边转收尾出错：\(error.localizedDescription, privacy: .public)")
      }
    }
    for reader in readers { await reader.value }
    drafts = [:]
    // 边录边改还没改完的：最多再等 15 s（一句一般一两秒），到点停掉，没改的照原样存
    if let correcting {
      let timeout = Task {
        try? await Task.sleep(for: .seconds(15))
        correcting.cancel()
      }
      await correcting.value
      timeout.cancel()
    }
    return finals.map(timeline.mapped)
  }

  // MARK: - 录着时让大模型跟着改（A1）

  /// 打开了「录着时让大模型跟着改」：用哪个服务、词表（开始时定下）
  struct Correction {
    var service: TranslateService
    var glossary: [String]
  }
  @ObservationIgnored var correction: Correction?
  /// 改错出了错（第一次岛上说，之后这次录制不再发）
  @ObservationIgnored var onCorrectionFailed: (String) -> Void = { _ in }
  @ObservationIgnored private var queue: [Transcript.Segment] = []
  @ObservationIgnored private var correcting: Task<Void, Never>?

  /// 一句定稿排进去改：前面两句做上下文，只认它自己那一行
  private func enqueueCorrection(_ segment: Transcript.Segment) {
    guard correction != nil else { return }
    queue.append(segment)
    if correcting == nil { correcting = Task { await drainCorrections() } }
  }

  private func drainCorrections() async {
    while let correction, !queue.isEmpty, !Task.isCancelled {
      let target = queue.removeFirst()
      guard
        let index = finals.firstIndex(where: { $0.start == target.start && $0.text == target.text })
      else { continue }
      let context = finals[max(0, index - 2)..<index].map(\.text)
      let input = TranscriptAI.correctionInput(context + [target.text])
      var reply = ""
      do {
        for try await text in TranscriptAI.chat(
          system: TranscriptAI.correctionPrompt(glossary: correction.glossary),
          conversation: [["role": "user", "content": input]], service: correction.service)
        {
          reply = text
        }
      } catch let error as TranslateError where error == .truncated {
        continue
      } catch {
        self.correction = nil
        queue = []
        onCorrectionFailed(error.localizedDescription)
        break
      }
      guard !Task.isCancelled,
        let fixed = TranscriptAI.corrections(reply, count: context.count + 1)[context.count],
        let i = finals.firstIndex(where: { $0.start == target.start && $0.text == target.text }),
        fixed != target.text, TranscriptAI.accepts(target.text, fixed)
      else { continue }
      finals[i].original = target.text
      finals[i].text = fixed
      finals[i].words = []
    }
    correcting = nil
  }

  /// 放弃（录制取消、放弃了、开识别没成）：马上停，不等定稿；之后 finish 什么都不给
  func cancel() {
    cancelled = true
    correction = nil
    correcting?.cancel()
    queue = []
    for pipe in pipes.values { pipe.continuation.finish() }
    for analyzer in analyzers { Task { await analyzer.cancelAndFinishNow() } }
    for reader in readers { reader.cancel() }
  }
}

/// 只录麦克风时另开一个 AVAudioEngine 听同一个输入（AVAudioRecorder 拿不到样本）：tap 在音频线程回调，直接交给
/// LiveHooks.tap（@Sendable、不带主线程隔离）。
/// 录着时换了输入设备（插拔耳机、系统设置里换了输入）：系统把引擎停掉、发 AVAudioEngineConfigurationChange（第七轮体检 E17：
/// 原来不管它，字幕静默断掉）。旧引擎的输入节点还记着第一次装 tap 时的格式，按它重装、采样率对不上（48k 内置麦 → 16k / 24k
/// 蓝牙耳机、44.1k USB 麦）时 installTap 抛 ObjC 异常闪退，所以扔掉旧引擎、新建一个按新设备的格式装 tap 接着开（暂停着的只装、
/// 继续时再开）。新设备的格式一时还没好（采样率 0）时等下一次通知，约 3 秒还不行、或者 10 秒里来回换了 5 次以上（别让主线程
/// 一直重启引擎），就调 onLost
final class MicrophoneTap {
  private var engine = AVAudioEngine()
  private var tap: (@Sendable (AVAudioPCMBuffer, AVAudioTime) -> Void)?
  private var observer: (any NSObjectProtocol)?
  private var paused = false
  private var lost = false
  /// 最近几次重接的时刻（10 秒里超过 5 次就不接了）
  private var reconnects: [ContinuousClock.Instant] = []
  /// 新设备的格式还没好、开始等的时刻
  private var waitingSince: ContinuousClock.Instant?
  /// 换了设备接不回去、继续时开不起来（主线程，只调一次）：这次后面没有字幕了，录音照录
  var onLost: () -> Void = {}

  /// 开始听；输入设备不可用时 false
  func start(_ tap: @escaping @Sendable (AVAudioPCMBuffer, AVAudioTime) -> Void) -> Bool {
    self.tap = tap
    guard installTap() else { return false }
    do {
      try engine.start()
    } catch {
      engine.inputNode.removeTap(onBus: 0)
      Log.record.error("边录边转开不了麦克风：\(error.localizedDescription, privacy: .public)")
      return false
    }
    // 引擎会换（rebuild），不按 object 订：回调里认是不是现在这个。在哪条线程发没写明：投到主队列再处理（mac-native §3）
    observer = NotificationCenter.default.addObserver(
      forName: .AVAudioEngineConfigurationChange, object: nil, queue: .main
    ) { [weak self] note in
      let source = note.object.map { ObjectIdentifier($0 as AnyObject) }
      MainActor.assumeIsolated {
        guard let self, source == ObjectIdentifier(self.engine) else { return }
        self.reconnect()
      }
    }
    return true
  }

  /// 按输入现在的格式装 tap；没有可用的输入（格式还没好）时 false
  private func installTap() -> Bool {
    guard let tap else { return false }
    let input = engine.inputNode
    let format = input.outputFormat(forBus: 0)
    guard format.sampleRate > 0, format.channelCount > 0 else { return false }
    input.installTap(onBus: 0, bufferSize: 4_096, format: format, block: tap)
    return true
  }

  /// 输入设备换了：10 秒里第 6 次就不接了，不然换一个新引擎
  private func reconnect() {
    guard !lost, tap != nil else { return }
    let now = ContinuousClock.now
    reconnects = reconnects.filter { now - $0 < .seconds(10) } + [now]
    guard reconnects.count <= 5 else { return lose() }
    rebuild()
  }

  /// 扔掉旧引擎、新建一个按现在的输入格式装 tap，没暂停就开。格式还没好时等（下一次通知，或 3 秒后自己再看一次），
  /// 等了 3 秒还不行算接不回去
  private func rebuild() {
    engine.inputNode.removeTap(onBus: 0)
    engine.stop()
    engine = AVAudioEngine()
    guard installTap() else {
      guard let since = waitingSince else {
        waitingSince = .now
        Task { [weak self] in
          try? await Task.sleep(for: .seconds(3))
          guard let self, self.waitingSince != nil, !self.lost, self.tap != nil else { return }
          self.rebuild()
        }
        return
      }
      if ContinuousClock.now - since >= .seconds(3) { lose() }
      return
    }
    waitingSince = nil
    guard !paused else { return }
    do {
      try engine.start()
    } catch {
      lose()
    }
  }

  private func lose() {
    lost = true
    waitingSince = nil
    engine.inputNode.removeTap(onBus: 0)
    engine.stop()
    Log.record.error("边录边转：换了麦克风，接不回去")
    onLost()
  }

  func pause() {
    paused = true
    engine.pause()
  }

  func resume() {
    paused = false
    // 还在等新设备的格式：等到了 rebuild 自己开
    guard !lost, waitingSince == nil else { return }
    do {
      try engine.start()
    } catch {
      lose()
    }
  }

  func stop() {
    if let observer { NotificationCenter.default.removeObserver(observer) }
    observer = nil
    tap = nil
    waitingSince = nil
    engine.inputNode.removeTap(onBus: 0)
    engine.stop()
  }
}
