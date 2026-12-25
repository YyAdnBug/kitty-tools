// 转文字的调度（插件「转文字」第 2 批，PLAN §10「转文字」）：各个入口都交到这里。一次只转一个，别的排队；进度挂在刘海岛上、
// 能取消（和转 GIF、压缩同一种岛）；转完写进录音旁边的同名 .md（写不进落到数据目录，TranscriptFiles）。
// - 打开一个文件：旁边已经有 Kitty 写的 .md 就直接打开（不重转，T7），没有就开窗口并开始转。一次给好几个（访达里多选）：
//   不开窗口，转过的跳过，排队一个个转完各自存好，最后岛上说一声；岛上的「取消」停掉这一整批。
// - 语言（T3）：设置里选的，没选跟翻译的第一语言；这种语言的模型没装时不替用户下载，窗口里问（R2），点了才下、岛上显示进度
//   （批量转时碰到要下载的，只开第一个的窗口问；下好了这一批里等同一种语言的都接着转，那扇窗口关了 = 这次不下，第七轮体检 E5）。
//   设置 › 转文字里也能下（不绑文字稿，第七轮体检 U8：边录边出字选的语言没装时原来没地方下）。
// - 取消：岛上的「取消」或窗口里的「停止」，不留半截；重新转时被取消的那次不动窗口，上次的文字稿留着。
// - 重新转（重新转、换语言、换音轨）会丢掉总结、译文、纠错改过的字、在别处对 .md 的改动时先问一句（第七轮体检 E3）。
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
  /// 设置里「下载」正在下的语言模型（第七轮体检 U8；同一时间只下一个）
  private(set) var installing: Locale?
  @ObservationIgnored private var installTask: Task<Void, Never>?
  /// 下好一种语言模型就 +1（窗口里、设置里下的都算）：设置页靠它刷新「要下载」那一行
  private(set) var installedGeneration = 0

  /// 不开窗口、一次转好几个：这一批有哪些、转好存在哪、几个没转成（最后一起说）
  struct Batch {
    var members: Set<URL> = []
    var saved: [URL] = []
    var failed = 0
    /// 开了窗口问要不要下载语言模型的那一个（第七轮体检 E5：一批里只问一次，别的等它的回答）
    var asking: URL?
    /// 这次不下的语言（问的那扇关了、那一份不等了）：这一批里再碰到要下它的直接算没转成，不再开窗口问
    var declined: Set<String> = []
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

  /// 岛上的「重新转」（边录边转中途断了，文字稿只有前半份）：开窗口、读好现有的那份，再照窗口里的「重新转」走（会丢东西先问）
  func openAndRetranscribe(_ media: URL) {
    let (document, isNew) = makeDocument(media)
    showWindow(for: document)
    let loading = isNew ? load(document) : nil
    Task {
      await loading?.value
      if document.state == .ready { confirmRetranscribe(document) }
    }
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
  @discardableResult private func load(_ document: TranscriptDocument) -> Task<Void, Never> {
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

  /// 窗口里的「重新转」、换语言、换音轨、「用 X 重新转」（第七轮体检 E3）：新稿子没有总结、译文、纠错前的原文，原来直接覆盖。
  /// 会丢掉这些、或者那份 .md 在别处改过时，先在那扇窗口上问一句、写明丢什么；没有这些的照旧直接重转
  func confirmRetranscribe(
    _ document: TranscriptDocument, locale: Locale? = nil, track: Transcriber.Track? = nil
  ) {
    Task {
      var modified: Date?
      if let saved = document.saved { modified = await TranscriptFiles.modified(saved) }
      // 每个 await 之后再看窗口还在、插件还添加着：await 期间关了窗口时别跳过确认直接重转（第七轮体检评审）
      guard let window = windows[document.media]?.window, Feature.transcribe.isOn else { return }
      let losses = Self.losses(document, modified: modified)
      if !losses.isEmpty {
        let alert = NSAlert()
        alert.alertStyle = .warning
        alert.messageText = String(localized: "重新转「\(document.title)」？")
        alert.informativeText = String(
          localized: "新转出来的文字稿会换掉现在这份，\(losses.joinedAsList())会丢掉。")
        // 第一个按钮是默认的（回车）：取消，同访达右键的「彻底删除」——丢掉的撤不回，回车不该直接丢
        alert.addButton(withTitle: String(localized: "取消"))
        alert.addButton(withTitle: String(localized: "重新转")).hasDestructiveAction = true
        guard await alert.beginSheetModal(for: window) == .alertSecondButtonReturn,
          windows[document.media] != nil, Feature.transcribe.isOn
        else { return }
      }
      retranscribe(document, locale: locale, track: track)
    }
  }

  /// 重新转会丢掉的（纯函数一样只看文字稿，配单测）：总结、译文、纠错改过的字、在别处对那份 .md 的改动（modified：它现在的修改时间）
  static func losses(_ document: TranscriptDocument, modified: Date?) -> [String] {
    var losses: [String] = []
    if document.transcript?.summary?.isEmpty == false {
      losses.append(String(localized: "transcribe.loss.summary", defaultValue: "总结"))
    }
    if document.hasTranslations {
      losses.append(String(localized: "transcribe.loss.translations", defaultValue: "译文"))
    }
    if !document.originals.isEmpty {
      losses.append(String(localized: "transcribe.loss.corrections", defaultValue: "纠错改过的字"))
    }
    if document.saved != nil, let modified, modified != document.savedModified {
      losses.append(String(localized: "transcribe.loss.edits", defaultValue: "在别处对 .md 的改动"))
    }
    return losses
  }

  /// 用户点了「下载」：下载语言模型（岛上进度），下完接着转；窗口关了、插件移除了就停。
  /// ponytail: 设置里正在下同一种语言时这里照样再开一个请求（系统多半合成一个，没实测）；真撞上了再让窗口这边等设置那边的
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
        try await Transcriber.install(locale) { fraction in
          // 窗口关了、取消了之后进度还会来几下（报进度的是另一个任务）：别把已经记成没转成的改回「正在下载」
          guard case .downloading = document.state,
            self.downloads[document.media]?.isCancelled == false
          else { return }
          document.state = .downloading(fraction)
          self.island?.progress(
            title, detail: "\(name) · \(Int(fraction * 100))%", fraction: fraction)
        }
        island?.dismiss(ifShowing: title)
        installedGeneration += 1
        if wanted(document) { enqueue(document, force: true) }
        resumeWaiting(locale)
      } catch Transcriber.Failure.cancelled {
        // 一批里问下载的那扇关掉时已经记成没转成（closed），别再换回「要下载」
        if case .downloading = document.state { document.state = .needsDownload(locale) }
        island?.dismiss(ifShowing: title)
      } catch {
        document.state = .failed(.downloadFailed)
        island?.show("没能下载语言模型", detail: "\(name)", tone: .error)
      }
    }
  }

  /// 设置里的「下载」（第七轮体检 U8：边录边出字选的语言没装时原来没地方下）：不绑文字稿，岛上进度、能取消；同一时间只下一个。
  /// 下好了在等这种语言的文字稿接着转
  func installLanguage(_ locale: Locale) {
    guard #available(macOS 26, *), installing == nil, !isDownloading(locale) else { return }
    let title: LocalizedStringResource = "正在下载语言模型…"
    let name = Self.languageName(locale)
    installing = locale
    island?.show(
      title, detail: "\(name)", tone: .progress, symbol: Self.symbol,
      actions: [Island.Action("取消") { [weak self] in self?.installTask?.cancel() }])
    installTask = Task {
      defer {
        installing = nil
        installTask = nil
      }
      do {
        try await Transcriber.install(locale) { fraction in
          guard self.installTask?.isCancelled == false else { return }  // 取消之后还会来几下
          self.island?.progress(
            title, detail: "\(name) · \(Int(fraction * 100))%", fraction: fraction)
        }
        island?.dismiss(ifShowing: title)
        installedGeneration += 1
        resumeWaiting(locale)
      } catch Transcriber.Failure.cancelled {
        island?.dismiss(ifShowing: title)
      } catch {
        island?.show("没能下载语言模型", detail: "\(name)", tone: .error)
      }
    }
  }

  /// 这种语言此刻有没有在下（设置里的、文字稿窗口里的）：设置页的「下载」据此变灰、不再重复开
  func isDownloading(_ locale: Locale) -> Bool {
    installing?.identifier == locale.identifier
      || documents.values.contains { document in
        guard case .downloading = document.state else { return false }
        return document.locale?.identifier == locale.identifier
      }
  }

  /// 这种语言的模型下好了：在等它的（一批里没开窗口的那几个、别的窗口里问着的）都接着转（第七轮体检 E5：原来只接着转点了下载的那一个）
  private func resumeWaiting(_ locale: Locale) {
    for document in documents.values {
      if case .needsDownload(let waiting) = document.state,
        waiting.identifier == locale.identifier, wanted(document)
      {
        enqueue(document)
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
      // 拿掉的那几份记录一起放掉（没开窗口、不在转的；正在转的由 run 收尾时放）。第七轮体检 E4：留着的话之后再单独打开其中
      // 一个，open 当它不是新的、不再 load，窗口一直停在「排在第 N 个」
      for url in members where windows[url] == nil && running?.media != url { documents[url] = nil }
    }
    cancelCurrent()
  }

  /// 插件移除了：停掉正在转的、排着的和下载，关掉窗口
  func closeAll() {
    queue.removeAll()
    batch = nil
    restart = nil
    for download in downloads.values { download.cancel() }
    installTask?.cancel()
    cancelCurrent()
    for window in windows.values { window.window.close() }
    // 开着窗口的由 closed 放掉；剩下没窗口、不在转的（排过队、一批里的）也放掉（第七轮体检 E4，同 cancelFromIsland）
    documents = documents.filter { windows[$0.key] != nil || $0.value === running }
  }

  /// 窗口关掉：排着的不再转、下载停掉、文字稿放掉（正在转的照转完、存好）
  func closed(_ document: TranscriptDocument) {
    windows[document.media] = nil
    document.close()
    downloads[document.media]?.cancel()
    // 在转时换了语言又马上关窗：收尾时别再没窗口地转一遍（第七轮体检评审）
    if restart === document { restart = nil }
    if batch?.members.contains(document.media) != true {
      queue.removeAll { $0 === document }
      refreshQueued()
      if running !== document { documents[document.media] = nil }
    } else if batch?.asking == document.media {
      // 一批里问下载的那扇关了 = 这次不下（第七轮体检 E5）：它和这一批里别的等模型的都算没转成，这一批收尾
      declineWaiting()
      finishIfIdle()
    }
  }

  /// 这一批这次不下语言模型（第七轮体检 E5：问的那扇关了，或者那一份不等了）：没开窗口、还在等模型的都记成没转成，
  /// 记下这几种语言（这一批里再碰到直接算没转成，不再开窗口问）
  private func declineWaiting() {
    batch?.asking = nil
    for url in batch?.members ?? [] where windows[url] == nil {
      guard let waiting = documents[url], Self.waitsForModel(waiting.state) else { continue }
      if let locale = waiting.locale { batch?.declined.insert(locale.identifier) }
      waiting.state = .failed(.needsDownload)
      batch?.failed += 1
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
      // 批量转时：开这一个的窗口问要不要下载（不替用户下）。一批里只问一次（第七轮体检 E5：原来一个文件一扇）——开批之前就
      // 开着窗口的那一份也算问过，别的等它的回答；这一批已经说了不下的语言直接算没转成
      if batch?.members.contains(document.media) == true {
        if batch?.declined.contains(locale.identifier) == true {
          fail(document, .needsDownload)
        } else if batch?.asking == nil {
          batch?.asking = document.media
          showWindow(for: document)
        }
      } else if windows[document.media] == nil {
        showWindow(for: document)
      }
      return
    }
    document.partial = []
    Log.transcribe.info(
      "开始转：\(locale.identifier)\(batch != nil ? " · 批量" : "") · 排着 \(queue.count) 个")
    let name = document.title
    island?.show(
      Self.progressTitle, detail: "\(Self.progressDetail(0, name: name, waiting: queue.count))",
      tone: .progress, symbol: Self.symbol, fraction: 0,
      actions: [Island.Action("取消") { [weak self] in self?.cancelFromIsland() }])
    do {
      var transcript = try await Transcriber.transcribe(
        document.media, locale: locale, track: document.track,
        progress: { [weak self] fraction in
          document.state = .running(fraction)
          self?.island?.progress(
            Self.progressTitle,
            detail: "\(Self.progressDetail(fraction, name: name, waiting: self?.queue.count ?? 0))",
            fraction: fraction)
        },
        segment: { document.partial.append($0) })
      // 用户加的行接过来：先看盘上那份（窗口开着时在编辑器里刚加的，内存里没有），读不出来用内存里的
      var old = previous
      if let saved = document.saved,
        let onDisk = await TranscriptFiles.reload(saved, for: document.media)
      {
        old = onDisk
      }
      if let old { transcript.keepNotes(of: old) }
      document.transcript = transcript
      document.originals = [:]
      document.partial = []
      document.state = .ready
      document.suggestion = Transcript.suggestedLocale(
        for: transcript.segments, current: locale,
        candidates: await Transcriber.installedLanguages())
      let told = await save(document)
      if batch?.members.contains(document.media) == true, let saved = document.saved {
        batch?.saved.append(saved)
      } else if batch == nil, !told {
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
    Log.transcribe.warning("没转成：\(Log.caseName(failure))")
    document.partial = []
    document.state = .failed(failure)
    if batch?.members.contains(document.media) == true {
      batch?.failed += 1
    } else {
      island?.show("没能转成文字", detail: "\(Self.reason(failure))", tone: .error)
    }
  }

  /// 存进录音旁边的 .md（重新转、纠错、加了总结时原地覆盖上次那份）。同一份文字稿的几次存一个接一个（先开始的先写完：
  /// 纠错刚存完马上撤回，不能让前一次后落盘）；写的语言名按文字稿自己的（换语言没转成时 document.locale 是新的那种）。
  /// 返回岛上说过话没有（没存上、原来那份在别处改过）：别的提示别马上盖掉它
  @discardableResult func save(_ document: TranscriptDocument) async -> Bool {
    let previous = document.saving
    let task = Task {
      _ = await previous?.value
      return await write(document)
    }
    document.saving = task
    return await task.value
  }

  private func write(_ document: TranscriptDocument) async -> Bool {
    guard let transcript = document.transcriptToSave else { return false }
    let language = Self.languageName(Locale(identifier: transcript.locale))
    let previous = document.saved
    // 上次读写之后别处又存过、没来得及读回来的那份：不盖掉（对标排查 dictation-A2）
    var (trashed, avoiding): (Bool, URL?) = (false, nil)
    if let previous,
      TranscriptFiles.editedElsewhere(
        modified: await TranscriptFiles.modified(previous), known: document.savedModified)
    {
      let moved = await TranscriptFiles.setAside(previous, for: document.media)
      trashed = moved == true
      if moved == false { avoiding = previous }
    }
    do {
      let url = try await TranscriptFiles.write(
        transcript.markdown(title: document.title, language: language), for: document.media,
        dataDirectory: dataDirectory, replacing: previous, avoiding: avoiding)
      document.saved = url
      document.savedModified = await TranscriptFiles.modified(url)
      if trashed {
        island?.show(
          "文字稿在别处改过", detail: "改过的那份移到了废纸篓，这里存的是新的", tone: .info,
          symbol: Self.symbol, actions: [.reveal(url)])
      } else if let previous, url != previous {
        island?.show(
          "原来那份文字稿没有动", detail: "它在别处改过或者写不进，新的另存了一份", tone: .info,
          symbol: Self.symbol, actions: [.reveal(url)])
      } else {
        return false
      }
    } catch {
      Log.transcribe.error("文字稿没存上：\(Log.reason(error))")
      island?.show("文字稿没存上", detail: "\(error.localizedDescription)", tone: .warning)
    }
    return true
  }

  /// 一批都转完了（没在转、没排着这一批的）：岛上说一声，「在访达中显示」选中存好的那几份；没开窗口的放掉
  private func finishIfIdle() {
    guard let current = batch, running == nil,
      !queue.contains(where: { current.members.contains($0.media) }),
      !current.members.contains(where: { documents[$0]?.state == .loading })
    else { return }
    if let asking = current.asking {
      // 问下载的那一份还在等模型：等用户在那扇窗口里决定（第七轮体检 E5）
      if documents[asking].map({ Self.waitsForModel($0.state) }) == true { return }
      // 它不等了（下好转完了、换成装好的语言转了、因为别的没转成）：剩下等模型的这次不下，不然这一批永远收不了尾
      declineWaiting()
    }
    guard let batch else { return }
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

  /// 在等语言模型：没下载、正在下载、下载没成（第七轮体检 E5）
  private static func waitsForModel(_ state: TranscriptDocument.State) -> Bool {
    switch state {
    case .needsDownload, .downloading, .failed(.downloadFailed): true
    default: false
    }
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
