// 转文字的调度（插件「转文字」第 2 批，PLAN §10「转文字」）：各个入口都交到这里。一次只转一个，别的排队；进度挂在刘海岛上、
// 能取消（和转 GIF、压缩同一种岛）；转完写进录音旁边的同名 .md（写不进落到数据目录，TranscriptFiles）。
// - 打开一个文件：旁边已经有 Kitty 写的 .md 就直接打开（不重转，T7），没有就开窗口并开始转。一次给好几个（访达里多选）：
//   不开窗口，转过的跳过，排队一个个转完各自存好，最后岛上说一声；岛上的「取消」停掉这一整批。
// - 语言（T3）：设置里选的，没选跟翻译的第一语言；这种语言的模型没装时不替用户下载，窗口里问（R2），点了才下、岛上显示进度
//   （批量转时碰到要下载的，开那一个的窗口问）。
// - 取消：岛上的「取消」或窗口里的「停止」，不留半截；重新转时被取消的那次不动窗口，上次的文字稿留着。
// - 窗口关了、插件移除了：排着的不再转，下载停掉；正在转的照转完、存好。

import AVFoundation
import AppKit
import OSLog
import Observation

@MainActor @Observable final class TranscribeCenter {
  /// 开着窗口、在排队或在这一批里的文字稿（按文件）
  private(set) var documents: [URL: TranscriptDocument] = [:]
  /// 排队的（不含正在转的）
  private(set) var queue: [TranscriptDocument] = []
  /// 正在转的
  private(set) var running: TranscriptDocument?

  @ObservationIgnored var island: Island?
  /// 翻译服务列表（纠错、总结从里面挑大模型，TranscriptAI.services）
  @ObservationIgnored var translateServices: () -> [TranslateService] = { [] }
  @ObservationIgnored let dataDirectory: URL
  @ObservationIgnored private var task: Task<Void, Never>?
  @ObservationIgnored private var downloads: [URL: Task<Void, Never>] = [:]
  @ObservationIgnored private var windows: [URL: TranscriptWindow] = [:]
  /// 换语言 / 音轨时正在转的那一份：取消后由那次的收尾重新排进队
  @ObservationIgnored private var restart: TranscriptDocument?

  /// 不开窗口、一次转好几个：这一批有哪些、转好存在哪、几个没转成（最后一起说）
  struct Batch {
    var members: Set<URL> = []
    var saved: [URL] = []
    var failed = 0
  }
  @ObservationIgnored private var batch: Batch?

  static let progressTitle: LocalizedStringResource = "正在转文字…"
  static let symbol = "captions.bubble"

  init(dataDirectory: URL) {
    self.dataDirectory = dataDirectory
  }

  // MARK: - 入口

  /// 打开一个文件的文字稿：有现成的就打开，没有就开窗口开始转；已经开着就提到前面
  func open(_ media: URL) {
    let (document, isNew) = makeDocument(media)
    showWindow(for: document)
    guard isNew else { return }
    load(document)
  }

  /// 一次好几个：一个就开窗口；多个不开窗口，转过的跳过，排队转完各自存好，最后岛上说一声
  func open(_ media: [URL]) {
    let media = media.filter(Self.canOpen)
    guard media.count > 1 else {
      if let first = media.first { open(first) }
      return
    }
    if batch == nil { batch = Batch() }
    for url in media {
      let (document, isNew) = makeDocument(url)
      batch?.members.insert(document.media)
      if isNew { load(document) } else if document.state != .ready { enqueue(document) }
    }
  }

  /// 新开的文字稿：先看旁边有没有转过的（有就直接用），没有且还要（窗口开着或在这一批里、插件添加着）就排进队
  private func load(_ document: TranscriptDocument) {
    Task {
      if let (url, transcript) = await TranscriptFiles.existing(
        for: document.media, dataDirectory: dataDirectory)
      {
        document.adopt(transcript)
        document.saved = url
        document.savedModified = await TranscriptFiles.modified(url)
        document.locale = Locale(identifier: transcript.locale)
        document.state = .ready
        if batch?.members.contains(document.media) == true {
          batch?.saved.append(url)
          if windows[document.media] == nil { finishIfIdle() }
        }
      } else if wanted(document) {
        enqueue(document)
      }
      document.trackCount = await Transcriber.audioTrackCount(document.media)
      document.mediaDuration =
        (try? await AVURLAsset(url: document.media).load(.duration).seconds).flatMap {
          $0.isFinite ? $0 : nil
        } ?? 0
    }
  }

  /// 还要不要转它：插件添加着，而且窗口开着或在这一批里
  private func wanted(_ document: TranscriptDocument) -> Bool {
    Feature.transcribe.isOn
      && (windows[document.media] != nil || batch?.members.contains(document.media) == true)
  }

  /// 重新转：换语言、换音轨，或者上次没成。正在转的先停掉，那次收尾时再排进来
  func retranscribe(
    _ document: TranscriptDocument, locale: Locale? = nil, track: Transcriber.Track? = nil
  ) {
    if let locale { document.locale = locale }
    if let track { document.track = track }
    document.suggestion = nil
    if running === document {
      restart = document
      cancelCurrent()
    } else {
      enqueue(document, force: true)
    }
  }

  /// 用户点了「下载」：下载语言模型（岛上进度），下完接着转；窗口关了、插件移除了就停
  func download(_ locale: Locale, for document: TranscriptDocument) {
    guard #available(macOS 26, *), downloads[document.media] == nil else { return }
    let title: LocalizedStringResource = "正在下载语言模型…"
    let name = Self.languageName(locale)
    document.state = .downloading(0)
    island?.show(
      title, detail: "\(name)", tone: .progress, symbol: Self.symbol,
      actions: [Island.Action("取消") { [weak self] in self?.downloads[document.media]?.cancel() }])
    downloads[document.media] = Task {
      defer { downloads[document.media] = nil }
      do {
        try await Transcriber.install(locale) { [weak self] fraction in
          document.state = .downloading(fraction)
          self?.island?.progress(
            title, detail: "\(name) · \(Int(fraction * 100))%", fraction: fraction)
        }
        island?.dismiss(ifShowing: title)
        if wanted(document) { enqueue(document, force: true) }
      } catch Transcriber.Failure.cancelled {
        document.state = .needsDownload(locale)
        island?.dismiss(ifShowing: title)
      } catch {
        document.state = .failed(.downloadFailed)
        island?.show("没能下载语言模型", detail: "\(name)", tone: .error)
      }
    }
  }

  /// 停掉正在转的（不留半截）
  func cancelCurrent() {
    task?.cancel()
  }

  /// 岛上的「取消」：一批的时候整批停（排着的这一批都不转了），否则只停这一个
  private func cancelFromIsland() {
    if let members = batch?.members {
      queue.removeAll { members.contains($0.media) && windows[$0.media] == nil }
      refreshQueued()
      batch = nil
    }
    cancelCurrent()
  }

  /// 插件移除了：停掉正在转的、排着的和下载，关掉窗口
  func closeAll() {
    queue.removeAll()
    batch = nil
    restart = nil
    for download in downloads.values { download.cancel() }
    cancelCurrent()
    for window in windows.values { window.window.close() }
  }

  /// 窗口关掉：排着的不再转、下载停掉、文字稿放掉（正在转的照转完、存好）
  func closed(_ document: TranscriptDocument) {
    windows[document.media] = nil
    document.close()
    downloads[document.media]?.cancel()
    if batch?.members.contains(document.media) != true {
      queue.removeAll { $0 === document }
      refreshQueued()
      if running !== document { documents[document.media] = nil }
    }
  }

  // MARK: - 排队和转

  private func makeDocument(_ media: URL) -> (TranscriptDocument, isNew: Bool) {
    let key = media.standardizedFileURL
    if let existing = documents[key] { return (existing, false) }
    let document = TranscriptDocument(media: key)
    documents[key] = document
    return (document, true)
  }

  /// force：重新转时（已经转过、上次没成也排）；不然正在转的、已经排着的不再排一遍
  private func enqueue(_ document: TranscriptDocument, force: Bool = false) {
    guard force || (running !== document && !queue.contains { $0 === document }) else { return }
    // 重新转时停掉正在做的纠错 / 总结：做完的结果是按这一份文字稿的段算的，换了稿子对不上
    document.aiTask?.cancel()
    queue.removeAll { $0 === document }
    queue.append(document)
    refreshQueued()
    if running == nil { runNext() }
  }

  private func refreshQueued() {
    for (i, document) in queue.enumerated() { document.state = .queued(i + 1) }
  }

  private func runNext() {
    guard running == nil else { return }
    guard !queue.isEmpty else {
      finishIfIdle()
      return
    }
    let document = queue.removeFirst()
    refreshQueued()
    running = document
    document.state = .running(0)
    task = Task { await run(document) }
  }

  private func run(_ document: TranscriptDocument) async {
    defer {
      running = nil
      task = nil
      if restart === document {
        restart = nil
        enqueue(document, force: true)
      } else if windows[document.media] == nil, batch?.members.contains(document.media) != true {
        documents[document.media] = nil
      }
      runNext()
    }
    // 重新转被取消时窗口里留着上次的
    let previous = document.transcript
    guard #available(macOS 26, *), Transcriber.isAvailable else {
      fail(document, .unavailable)
      return
    }
    let preferred = document.locale ?? Self.defaultLocale()
    guard let locale = await Transcriber.locale(for: preferred) else {
      fail(document, .unsupportedLanguage)
      return
    }
    document.locale = locale
    guard await Transcriber.isReady(locale) else {
      document.state = .needsDownload(locale)
      // 批量转时：开这一个的窗口问要不要下载（不替用户下）
      if windows[document.media] == nil { showWindow(for: document) }
      return
    }
    document.partial = []
    let name = document.title
    island?.show(
      Self.progressTitle, detail: "\(Self.progressDetail(0, name: name, waiting: queue.count))",
      tone: .progress, symbol: Self.symbol, fraction: 0,
      actions: [Island.Action("取消") { [weak self] in self?.cancelFromIsland() }])
    do {
      let transcript = try await Transcriber.transcribe(
        document.media, locale: locale, track: document.track,
        progress: { [weak self] fraction in
          document.state = .running(fraction)
          self?.island?.progress(
            Self.progressTitle,
            detail: "\(Self.progressDetail(fraction, name: name, waiting: self?.queue.count ?? 0))",
            fraction: fraction)
        },
        segment: { document.partial.append($0) })
      document.transcript = transcript
      document.originals = [:]
      document.partial = []
      document.state = .ready
      document.suggestion = Transcript.suggestedLocale(
        for: transcript.segments, current: locale,
        candidates: await Transcriber.installedLanguages())
      await save(document)
      if batch?.members.contains(document.media) == true, let saved = document.saved {
        batch?.saved.append(saved)
      } else if batch == nil {
        island?.show(
          "已转成文字", detail: "\(name)", symbol: Self.symbol,
          actions: windows[document.media] == nil
            ? [Island.Action("打开", opens: true) { [weak self] in self?.open(document.media) }] : [])
      }
    } catch Transcriber.Failure.cancelled {
      document.partial = []
      island?.dismiss(ifShowing: Self.progressTitle)
      guard restart !== document else { return }  // 换语言重转：收尾时重新排队
      document.transcript = previous
      if let previous { document.locale = Locale(identifier: previous.locale) }
      document.state = previous == nil ? .failed(.cancelled) : .ready
    } catch let failure as Transcriber.Failure {
      fail(document, failure)
    } catch {
      fail(document, .failed(error.localizedDescription))
    }
  }

  /// 没转成：窗口里说原因；一批里的记一笔、最后一起说，单个的岛上说
  private func fail(_ document: TranscriptDocument, _ failure: Transcriber.Failure) {
    document.partial = []
    document.state = .failed(failure)
    if batch?.members.contains(document.media) == true {
      batch?.failed += 1
    } else {
      island?.show("没能转成文字", detail: "\(Self.reason(failure))", tone: .error)
    }
  }

  /// 存进录音旁边的 .md（重新转、纠错、加了总结时原地覆盖上次那份）。同一份文字稿的几次存一个接一个（先开始的先写完：
  /// 纠错刚存完马上撤回，不能让前一次后落盘）；写的语言名按文字稿自己的（换语言没转成时 document.locale 是新的那种）
  func save(_ document: TranscriptDocument) async {
    let previous = document.saving
    let task = Task {
      await previous?.value
      await write(document)
    }
    document.saving = task
    await task.value
  }

  private func write(_ document: TranscriptDocument) async {
    guard let transcript = document.transcriptToSave else { return }
    let language = Self.languageName(Locale(identifier: transcript.locale))
    do {
      let url = try await TranscriptFiles.write(
        transcript.markdown(title: document.title, language: language), for: document.media,
        dataDirectory: dataDirectory, replacing: document.saved)
      document.saved = url
      document.savedModified = await TranscriptFiles.modified(url)
    } catch {
      Log.storage.error("文字稿没存上：\(error.localizedDescription, privacy: .public)")
      island?.show("文字稿没存上", detail: "\(error.localizedDescription)", tone: .warning)
    }
  }

  /// 一批都转完了（没在转、没排着这一批的）：岛上说一声，「在访达中显示」选中存好的那几份；没开窗口的放掉
  private func finishIfIdle() {
    guard let batch, running == nil,
      !queue.contains(where: { batch.members.contains($0.media) }),
      !batch.members.contains(where: { documents[$0]?.state == .loading })
    else { return }
    self.batch = nil
    island?.dismiss(ifShowing: Self.progressTitle)
    let saved = batch.saved
    if !saved.isEmpty || batch.failed > 0 {
      let title: LocalizedStringResource =
        batch.failed == 0
        ? "已转好 \(saved.count) 个" : "已转好 \(saved.count) 个，\(batch.failed) 个没转成"
      island?.show(
        title, tone: batch.failed == 0 ? .success : .warning, symbol: Self.symbol,
        actions: saved.isEmpty
          ? []
          : [
            Island.Action("在访达中显示", opens: true) {
              NSWorkspace.shared.activateFileViewerSelecting(saved)
            }
          ])
    }
    for url in batch.members where windows[url] == nil { documents[url] = nil }
  }

  // MARK: - 窗口

  private func showWindow(for document: TranscriptDocument) {
    if let window = windows[document.media] {
      window.show()
      return
    }
    let window = TranscriptWindow(document: document, center: self)
    window.onClose = { [weak self] in self?.closed(document) }
    windows[document.media] = window
    window.show()
  }

  // MARK: - 说法

  /// 默认的识别语言：设置里选的，没选跟翻译的第一语言
  static func defaultLocale(_ defaults: UserDefaults = .standard) -> Locale {
    let chosen = defaults.string(forKey: Prefs.transcribeLanguage) ?? ""
    if !chosen.isEmpty { return Locale(identifier: chosen) }
    return Locale(identifier: defaults.string(forKey: Prefs.translateFirst) ?? Lang.zhHans.rawValue)
  }

  /// 「中文（中国大陆）」这类，跟界面语言
  static func languageName(_ locale: Locale) -> String {
    Locale.current.localizedString(forIdentifier: locale.identifier) ?? locale.identifier
  }

  /// 岛上进度的详情：「37% · 录音 2026-12-03」，排着队时加「还有 2 个」
  static func progressDetail(_ fraction: Double, name: String, waiting: Int) -> String {
    let percent = "\(Int((fraction * 100).rounded()))% · \(name)"
    return waiting > 0 ? percent + " · " + String(localized: "还有 \(waiting) 个") : percent
  }

  /// 没转成的原因（岛和窗口里说）
  static func reason(_ failure: Transcriber.Failure) -> String {
    switch failure {
    case .unavailable: String(localized: "这台 Mac 不支持本机转文字（要 macOS 26 起的 Apple 芯片 Mac）")
    case .unsupportedLanguage: String(localized: "这种语言没有本机识别，换一种语言再转")
    case .needsDownload: String(localized: "这种语言的模型还没下载")
    case .noAudio: String(localized: "这个文件里没有声音")
    case .unreadable: String(localized: "这种格式打不开")
    case .downloadFailed: String(localized: "没能下载语言模型，检查网络后再试")
    case .cancelled: String(localized: "已取消")
    case .failed(let text): text
    }
  }
}
