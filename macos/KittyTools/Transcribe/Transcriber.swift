// 转文字的识别引擎（插件「转文字」，拍板 T1 / T2 / R2 / V1，PLAN §10「转文字」）：macOS 26 起的系统接口 SpeechAnalyzer +
// SpeechTranscriber，全在本机、不联网、不要「语音识别」授权（10-29、12-03 实测）。只在 macOS 26 起、硬件支持的 Mac 上有
// （`isAvailable`；Intel 和 Rosetta 下系统拿不到语言模型）。
// - 语言模型：系统里装着的（中英文一般都有）只登记到本 App 名下（0.1 秒内）；要下载的先抛 `needsDownload`，调用方问过用户再
//   `install`（刘海岛显示进度）。一个 App 最多同时登记 5 种，超了先放掉别的一种再登记。
// - 读声音：音频和视频文件都交给 AVAudioFile（读第一条音轨；mp3 / wav / flac / aac / m4a / opus / mp4 / mov 实测都行，mkv / webm
//   系统读不了）。要换第二条音轨或者几条混在一起时，先用系统的导出把那几条音轨另存成临时 m4a 再读，读完删。
// - 进度：每段结果覆盖到的时间 ÷ 总时长；取消：调用方取消任务，这里让分析器立刻收工，不留半截。
// - 系统的 async API 在主线程直接 await（识别在系统服务里做，本进程实测只多十几 MB），优先级 utility（实测机器空闲时不变慢）。

import AVFoundation
import Speech

enum Transcriber {
  enum Failure: Error, Equatable {
    /// 这台 Mac 不支持（macOS 15、Intel）
    case unavailable
    /// 这种语言没有本机识别
    case unsupportedLanguage
    /// 这种语言的模型还没下载（调用方问过用户再 install）
    case needsDownload
    /// 文件里没有声音（没有音轨的视频）
    case noAudio
    /// 打不开（mkv、webm 这类系统不认的格式，或者文件坏了）
    case unreadable
    /// 下载语言模型没成
    case downloadFailed
    case cancelled
    case failed(String)
  }

  /// 读哪条音轨：第一条（播放器默认放的那条）、第几条（从 0 数）、全部混在一起
  enum Track: Equatable, Hashable, Sendable {
    case first
    case number(Int)
    case all
  }

  /// 这台 Mac 能不能用：macOS 26 起、硬件支持（插件的 isAvailable 读它）
  /// 查一次存起来：功能开关、插件列表一刷新就要读它（同 Launchpad、BluetoothSnooze）
  nonisolated static let isAvailable: Bool = {
    #if arch(x86_64)
      return false
    #else
      guard #available(macOS 26, *) else { return false }
      return SpeechTranscriber.isAvailable
    #endif
  }()

  /// 文件里有几条音轨（打不开算 0）
  static func audioTrackCount(_ url: URL) async -> Int {
    (try? await AVURLAsset(url: url).loadTracks(withMediaType: .audio).count) ?? 0
  }
}

@available(macOS 26, *)
extension Transcriber {
  /// 能选的语言（系统支持本机识别的那些），装好了的排前面
  static func languages() async -> [Locale] {
    let installed = Set(await SpeechTranscriber.installedLocales.map(\.identifier))
    return await SpeechTranscriber.supportedLocales.sorted {
      (installed.contains($0.identifier) ? 0 : 1, $0.identifier) < (
        installed.contains($1.identifier) ? 0 : 1, $1.identifier
      )
    }
  }

  /// 装好了、能直接转的语言（「听起来是英文」只在这些里挑）
  static func installedLanguages() async -> [Locale] {
    await SpeechTranscriber.installedLocales
  }

  /// 某个语言（如翻译的第一语言 zh-Hans）对应的识别语言；没有本机识别是 nil
  static func locale(for preferred: Locale) async -> Locale? {
    await SpeechTranscriber.supportedLocale(equivalentTo: preferred)
  }

  /// 这种语言现在能不能直接转：装好了（或系统里有、登记一下就行）是 true，要下载是 false
  static func isReady(_ locale: Locale) async -> Bool {
    let module = transcriber(locale)
    if await AssetInventory.status(forModules: [module]) == .installed { return true }
    return await SpeechTranscriber.installedLocales.contains { $0.identifier == locale.identifier }
  }

  /// 登记或下载语言模型；要下载时 progress 报 0–1。系统里已经有的只登记、不下载
  static func install(_ locale: Locale, progress: @escaping (Double) -> Void = { _ in })
    async throws
  {
    let module = transcriber(locale)
    if await AssetInventory.status(forModules: [module]) == .installed { return }
    do {
      try await request(module, progress: progress)
    } catch let error as SFSpeechError where error.code == .tooManyAssetLocalesAllocated {
      // 一个 App 最多登记 5 种：放掉别的一种再来一次。ponytail: 放的是列表里第一种不是这次要的，不按最久没用挑
      if let other = await AssetInventory.reservedLocales.first(where: {
        $0.identifier != locale.identifier
      }) {
        await AssetInventory.release(reservedLocale: other)
      }
      try await request(module, progress: progress)
    } catch is CancellationError {
      throw Failure.cancelled
    } catch {
      throw Failure.downloadFailed
    }
  }

  private static func request(_ module: SpeechTranscriber, progress: @escaping (Double) -> Void)
    async throws
  {
    guard let request = try await AssetInventory.assetInstallationRequest(supporting: [module])
    else { return }
    let watch = request.progress
    let ticker = Task {
      while !Task.isCancelled {
        progress(watch.fractionCompleted)
        try? await Task.sleep(for: .milliseconds(250))
      }
    }
    defer { ticker.cancel() }
    try await request.downloadAndInstall()
    progress(1)
  }

  /// 转一个文件。progress：0–1；segment：每出来一段就给一段（已清理、太长的已拆开）。取消：取消调用它的任务
  static func transcribe(
    _ url: URL, locale: Locale, track: Track = .first,
    progress: @escaping (Double) -> Void = { _ in },
    segment: @escaping (Transcript.Segment) -> Void = { _ in }
  ) async throws -> Transcript {
    guard isAvailable else { throw Failure.unavailable }
    // 用系统认的那个写法（zh-CN → zh_CN）：后面按 identifier 比装没装
    guard let locale = await self.locale(for: locale) else { throw Failure.unsupportedLanguage }
    guard await isReady(locale) else { throw Failure.needsDownload }
    try await install(locale)  // 系统里有的只登记
    let tracks = await audioTrackCount(url)
    if Task.isCancelled { throw Failure.cancelled }
    guard tracks > 0 else {
      throw (try? await AVURLAsset(url: url).load(.isReadable)) == true
        ? Failure.noAudio : Failure.unreadable
    }
    let (audio, cleanup) = try await audioFile(for: url, track: tracks > 1 ? track : .first)
    defer { cleanup() }
    // ponytail: 打开文件、读长度在主线程上（分析器只收 AVAudioFile，它不能跨线程传）；卡住的网络盘、要整个扫一遍才知道长度的
    // mp3 会卡一下界面。升级路径：macOS 27 起改用 AssetInputSequenceProvider（直接拿 AVAsset、可选音轨）
    let file: AVAudioFile
    do {
      file = try AVAudioFile(forReading: audio)
    } catch {
      // 'dta?'（1685348671）：没有声音数据
      throw (error as NSError).code == 1_685_348_671 ? Failure.noAudio : Failure.unreadable
    }
    let duration = Double(file.length) / file.fileFormat.sampleRate
    let module = transcriber(locale)
    let analyzer = SpeechAnalyzer(
      modules: [module], options: .init(priority: .utility, modelRetention: .whileInUse))
    let collect = Task {
      var segments: [Transcript.Segment] = []
      for try await result in module.results {
        // 取消之后分析器里已经出来的结果照样读得到：不再往外给（不然窗口又回到「正在转」、重转时混进旧的段）
        if Task.isCancelled { break }
        for piece in Transcript.split(Self.segment(from: result)) {
          segments.append(piece)
          segment(piece)
        }
        if duration > 0 { progress(min(1, result.range.end.seconds / duration)) }
      }
      return segments
    }
    do {
      try await withTaskCancellationHandler {
        if let last = try await analyzer.analyzeSequence(from: file) {
          try await analyzer.finalizeAndFinish(through: last)
        } else {
          await analyzer.cancelAndFinishNow()
        }
      } onCancel: {
        Task { await analyzer.cancelAndFinishNow() }
      }
    } catch {
      collect.cancel()
      if Task.isCancelled { throw Failure.cancelled }
      throw Failure.failed(error.localizedDescription)
    }
    if Task.isCancelled {
      collect.cancel()
      throw Failure.cancelled
    }
    let segments = try await collect.value
    progress(1)
    return Transcript(
      locale: locale.identifier, segments: segments, duration: duration, created: .now,
      summary: nil,
      media: url.lastPathComponent)
  }

  static func transcriber(_ locale: Locale) -> SpeechTranscriber {
    SpeechTranscriber(
      locale: locale, transcriptionOptions: [], reportingOptions: [],
      attributeOptions: [.audioTimeRange])
  }

  /// 识别器的一段 → 文字稿的一段：文字清理过，逐字时间取每个片段带的时间
  static func segment(from result: SpeechTranscriber.Result) -> Transcript.Segment {
    var words: [Transcript.Word] = []
    for run in result.text.runs {
      let text = String(result.text[run.range].characters)
      guard let range = run.audioTimeRange else {
        // 没带时间的片段（没见过）接在前一个字上，别丢字
        if words.isEmpty {
          words.append(
            Transcript.Word(
              start: result.range.start.seconds, end: result.range.start.seconds, text: text))
        } else {
          words[words.count - 1].text += text
        }
        continue
      }
      words.append(Transcript.Word(start: range.start.seconds, end: range.end.seconds, text: text))
    }
    return Transcript.Segment(
      start: result.range.start.seconds, end: result.range.end.seconds,
      text: Transcript.clean(String(result.text.characters)), words: words)
  }

  /// 要读的声音文件：第一条音轨就是原文件；别的先把那几条音轨（全部 = 都放进去，导出时系统混成一条）另存成临时 m4a
  private static func audioFile(for url: URL, track: Track) async throws -> (URL, () -> Void) {
    guard track != .first else { return (url, {}) }
    let asset = AVURLAsset(url: url)
    let tracks: [AVAssetTrack]
    let duration: CMTime
    do {
      tracks = try await asset.loadTracks(withMediaType: .audio)
      duration = try await asset.load(.duration)
    } catch {
      throw Task.isCancelled ? Failure.cancelled : Failure.unreadable
    }
    let chosen: [AVAssetTrack]
    switch track {
    case .first: chosen = Array(tracks.prefix(1))
    case .number(let n): chosen = tracks.indices.contains(n) ? [tracks[n]] : Array(tracks.prefix(1))
    case .all: chosen = tracks
    }
    let composition = AVMutableComposition()
    for source in chosen {
      let target = composition.addMutableTrack(
        withMediaType: .audio, preferredTrackID: kCMPersistentTrackID_Invalid)
      do {
        try target?.insertTimeRange(
          CMTimeRange(start: .zero, duration: duration), of: source, at: .zero)
      } catch {
        throw Failure.unreadable
      }
    }
    let out = URL.temporaryDirectory.appending(path: "kitty-transcribe-\(UUID().uuidString).m4a")
    guard
      let export = AVAssetExportSession(asset: composition, presetName: AVAssetExportPresetAppleM4A)
    else {
      throw Failure.unreadable
    }
    do {
      try await export.export(to: out, as: .m4a)
    } catch {
      try? FileManager.default.removeItem(at: out)  // 导到一半的不留
      throw Task.isCancelled ? Failure.cancelled : Failure.unreadable
    }
    return (out, { try? FileManager.default.removeItem(at: out) })
  }
}
