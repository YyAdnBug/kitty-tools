// AppDelegate 里截图上的字（第五轮体检 H1 从 AppDelegate.swift 拆出）：截图翻译（翻译浮窗 / 逐段盖回截图上）、识字（框选、访达右键「拷贝图中文字」）。

import AppKit
import SwiftUI
import VisionKit

extension AppDelegate {
  /// 本机识别文字 → 原文记进剪贴板历史 → 现有的多服务翻译浮窗（钉图上的翻译走这里）。
  /// 总是按段送去翻（体检 A32：同一段的行接起来、段间空一行，不看「接起来」开关）
  func translateInPanel(_ image: CGImage) async {
    guard let recognized = await recognizeForTranslation(image) else { return }
    await untilCaptureEnds()
    coordinator.translate(recognized.text)
    presentTranslate()
  }

  /// 就地翻译（截图工具栏「翻译」用）：识别 + 逐段翻译 + 覆盖渲染，交回贴了译文的图和放不下的段。
  /// pixelsPerPoint 是选区图每点几个像素（字号下限按点算）。
  /// 失败时消息交回遮罩上的提示，岛上另外说一遍（收起遮罩后也能看到原因）
  func overlayTranslate(_ image: CGImage, pixelsPerPoint: CGFloat) async
    -> ScreenshotOverlay.Outcome
  {
    // 图标被认成的单字（首页的剪贴板图标认成「目」）不翻、不擦（拍板 F1）
    guard let recognized = await recognizeForTranslation(image, droppingIcons: true) else {
      return .init(message: String(localized: "识别失败"))
    }
    let segments = await ScreenshotOverlay.prepareSegments(of: recognized.lines, in: image)
    guard !segments.isEmpty else { return .init(message: String(localized: "没有识别到文字")) }
    do {
      let translations = try await translateSegments(segments, source: recognized.text)
      var composed = await ScreenshotOverlay.render(
        image, segments: segments, translations: translations, pixelsPerPoint: pixelsPerPoint)
      guard composed.image != nil || !composed.leftovers.isEmpty else {
        return .init(message: String(localized: "合成失败"))
      }
      // 卡片的「拷贝译文」拷全部段（纯符号段原样占位，不算）
      composed.translation = zip(segments, translations)
        .filter { ScreenshotOverlay.hasTranslatableContent($0.0.text) }
        .map { $0.1.trimmingCharacters(in: .whitespacesAndNewlines) }
        .joined(separator: "\n\n")
      return composed
    } catch {
      guard !Task.isCancelled, !(error is CancellationError) else {
        return .init(message: String(localized: "已取消"))
      }
      island.show("翻译失败", detail: "\(error.localizedDescription)", tone: .error)
      return .init(message: error.localizedDescription)
    }
  }

  /// 截图翻译和钉图的翻译共用的那一半：识别 + 原文记进剪贴板历史（设置 › 翻译 开着「截图翻译时复制识别出的原文」
  /// 时同时写进剪贴板）。返回 nil 时岛上已经说过原因
  private func recognizeForTranslation(_ image: CGImage, droppingIcons: Bool = false) async
    -> (lines: [OCR.Line], text: String)?
  {
    guard
      let lines = await recognizing({
        await OCR.recognizeLines(in: image, droppingIcons: droppingIcons)
      })
    else {
      island.show("文字识别失败", detail: "请重试", tone: .error)
      return nil
    }
    // 识别这段时间里会话可能已经被取消（用户按 Esc 收起截图）：这时不要再写剪贴板历史、也不往下翻
    guard !Task.isCancelled else { return nil }
    guard !lines.isEmpty else {
      island.show("没有识别到文字", detail: "可以把选区框大一些再试", tone: .warning)
      return nil
    }
    // 没有结果岛（接着翻译、开浮窗）：「识别中」「正在准备」出过就收掉
    island.dismiss(ifShowing: Self.recognizingTitle)
    island.dismiss(ifShowing: Self.preparingTitle)
    let text = OCR.text(lines, joined: true, separator: "\n\n")
    // 默认不写剪贴板、只记进历史（同一个入口：过敏感文本过滤、已有同文只挪到最前）；开了就当复制一次（写剪贴板 + 记历史）
    if UserDefaults.standard.bool(forKey: Prefs.translateCopyRecognized) {
      Paster.write(string: text, record: true)
    } else {
      Paster.recordText?(text)
    }
    return (lines, text)
  }

  /// 截图翻译盖回时的进度岛：和划词翻译并替换那条「翻译中…」分开（同名的话进度会写到那条上）
  private static let overlayTitle: LocalizedStringResource = "截图翻译中…"

  /// 逐段翻译（原位覆盖用）：整段原文检测一次语种，各段用同一个方向；同时最多 3 段一起请求（inParallel），
  /// 每段按顺序试启用的服务（没折叠的在前）。
  /// 不走 coordinator.translate：那条路按服务写翻译历史，一块图拆成十几段会往历史里塞十几条碎片
  private func translateSegments(
    _ segments: [ScreenshotOverlay.Segment], source: String
  ) async throws -> [String] {
    // 没折叠的服务先试（浮窗里折叠 = 不自动翻译，排第一的贵模型折叠了也不先用它）
    let services = coordinator.orderedServices
    guard !services.isEmpty else {
      throw TranslateError(message: String(localized: "没有启用的翻译服务，先在设置 › 翻译里开一个"))
    }
    // 截图原位覆盖始终译成第一语言（或用户显式指定的目标语言），避免图中混有少量第一语言文字
    // （或误认的汉字）导致整张图反向自动翻成第二语言（例如整图翻成全英文）。
    let defaults = UserDefaults.standard
    let fixedSource = defaults.string(forKey: Prefs.translateSource).flatMap(Lang.init(rawValue:))
    let chosenTarget = defaults.string(forKey: Prefs.translateTarget).flatMap(Lang.init(rawValue:))
    let targetLang = chosenTarget ?? Lang.preferredPair.first
    let (first, second) = Lang.preferredPair
    // 纯符号/纯数字段不发请求（例如角标数字 `3`、`19`）；本身已经是纯目标语言（例如纯中文）的段也跳过、原样保留在图上
    var results = Array(repeating: "", count: segments.count)
    let pending = segments.indices.filter { index in
      let text = segments[index].text
      guard text.unicodeScalars.contains(where: { CharacterSet.letters.contains($0) }) else {
        return false
      }
      let detected = Lang.detect(text, preferring: [first, second])
      if detected?.isSameLanguage(as: targetLang) == true {
        // 如果目标语言是中文且该段不含连续拉丁词（纯中文），留原文不动；中英混排照常翻译
        let hasForeignWord = text.contains(/[A-Za-z]{2,}/)
        if !hasForeignWord { return false }
      }
      return true
    }
    guard !pending.isEmpty else { return results }

    // 优先合并为多批按行分隔的并发批量翻译请求：大幅提速并避免免费接口限流。
    // 若某一小批偶发返回行数不一致，只对那几段回退逐段兜底。
    let tryBatch: @Sendable ([Int]) async -> (lines: [String], service: TranslateService)? = {
      indices in
      guard indices.count > 1 else { return nil }
      let joined = indices.map {
        segments[$0].text.replacingOccurrences(of: "\n", with: " ")
      }.joined(separator: "\n")
      guard joined.utf8.count <= 4096,
        let batch = try? await Self.translateSegment(
          TranslateRequest(text: joined, from: fixedSource, to: targetLang), services: services)
      else { return nil }
      let lines = batch.text
        .components(separatedBy: .newlines)
        .map { $0.trimmingCharacters(in: .whitespaces) }
        .filter { !$0.isEmpty }
      return lines.count == indices.count ? (lines, batch.service) : nil
    }

    var used: TranslateService?
    var unresolved = pending
    if pending.count > 1 {
      island.show(
        Self.overlayTitle, detail: "共 \(pending.count) 段", tone: .progress,
        symbol: "translate")
      defer { island.dismiss(ifShowing: Self.overlayTitle) }
      // 适当并发分批（每批最多 6 段，最多 4 批同时发出）：
      // 既避免单批 20+ 段偶发拆行把整批带崩，又把 1 次长等待变成多路并行 1 个 RTT（~150ms），
      // 就算其中某一小批行数不对齐，也只需对那几段兜底。
      let chunkSize = 6
      let chunks = stride(from: 0, to: pending.count, by: chunkSize).map {
        Array(pending[$0..<min($0 + chunkSize, pending.count)])
      }
      let batchConcurrency = min(4, chunks.count)
      let chunkResults = try await Self.inParallel(
        chunks.count, limit: batchConcurrency,
        work: { ci in await tryBatch(chunks[ci]) })
      var remaining: [Int] = []
      for (chunk, res) in zip(chunks, chunkResults) {
        if let res {
          for (index, line) in zip(chunk, res.lines) { results[index] = line }
          if used == nil { used = res.service }
        } else {
          remaining.append(contentsOf: chunk)
        }
      }
      unresolved = remaining
    }

    if !unresolved.isEmpty {
      // 逐段兜底并发（仅针对未能批量对齐的极少数段）
      let requests = unresolved.map {
        TranslateRequest(text: segments[$0].text, from: fixedSource, to: targetLang)
      }
      let showsProgress = requests.count > Self.overlayConcurrency
      if showsProgress {
        island.show(
          Self.overlayTitle, detail: "0/\(requests.count)", tone: .progress, symbol: "translate")
      }
      defer { if showsProgress { island.dismiss(ifShowing: Self.overlayTitle) } }
      let outputs = try await Self.inParallel(
        requests.count, limit: max(Self.overlayConcurrency, 5),
        finished: { [island] done in
          if showsProgress {
            island.progress(Self.overlayTitle, detail: "\(done)/\(requests.count)")
          }
        },
        work: { index in try await Self.translateSegment(requests[index], services: services) })
      for (index, output) in zip(unresolved, outputs) { results[index] = output.text }
      if used == nil { used = outputs.first?.service }
    }
    // 和浮窗那条一样记一份翻译历史（整段原文 + 整段译文），不然截图翻译在翻译历史里会凭空消失
    if let used, UserDefaults.standard.bool(forKey: Prefs.translateHistoryEnabled) {
      coordinator.history.add(
        source: source, target: targetLang,
        result: results.filter { !$0.isEmpty }.joined(separator: "\n\n"),
        service: used.name,
        limit: UserDefaults.standard.integer(forKey: Prefs.translateHistoryLimit))
    }
    return results
  }

  /// 截图翻译盖回时同时最多请求几段（第二轮 G1）
  private static let overlayConcurrency = 3

  /// 最多 limit 个一起跑、一个完成补下一个，结果按下标放回（第二轮 G1）；任何一个抛错就整个抛（其余的取消）。
  /// finished(完成了几个) 每完成一个调一次（在调用方这边，可以直接动界面）。纯调度，配单测
  static func inParallel<T: Sendable>(
    _ count: Int, limit: Int, finished: (Int) -> Void = { _ in },
    work: @escaping @Sendable (Int) async throws -> T
  ) async throws -> [T] {
    var results = [T?](repeating: nil, count: count)
    try await withThrowingTaskGroup(of: (Int, T).self) { group in
      var next = 0
      var done = 0
      func launch() {
        guard next < count else { return }
        let index = next
        next += 1
        group.addTask { (index, try await work(index)) }
      }
      for _ in 0..<max(1, limit) { launch() }
      while let (index, value) = try await group.next() {
        results[index] = value
        done += 1
        finished(done)
        launch()
      }
    }
    // 没抛错就每个位置都有值；真少了一个是这里写错了，别让它悄悄变短、对应的段留成原文
    assert(!results.contains { $0 == nil }, "inParallel 有位置没填上")
    return results.compactMap { $0 }
  }

  /// 一段：按启用顺序试服务，第一个出了非空译文的就用；都失败抛最后一个错误，取消照样往外抛
  private nonisolated static func translateSegment(
    _ request: TranslateRequest, services: [TranslateService]
  ) async throws -> (text: String, service: TranslateService) {
    var failure: Error = TranslateError(message: String(localized: "翻译失败"))
    for service in services {
      try Task.checkCancellation()
      do {
        var latest = ""
        for try await partial in service.translate(request) { latest = partial }
        try Task.checkCancellation()
        guard !latest.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else {
          throw TranslateError.emptyResult
        }
        return (latest, service)
      } catch {
        if error is CancellationError || Task.isCancelled { throw error }
        failure = error
      }
    }
    throw failure
  }

  /// 识字慢的时候先出「识别中」（第二轮体检 R3）：常见选区 0.04–0.13 s，不出；整屏密集文字约 0.9 s，过了 0.3 s 还没出结果
  /// 刘海岛先说一声，结果出来原地换掉（识字、截图翻译、钉图上的识字 / 翻译都走这里）
  private static let recognizingTitle: LocalizedStringResource = "识别中…"
  /// 新装、系统更新后第一次识字：系统要先现场编译识字模型（OCR.prepare，冷的约一分钟）。岛一直挂着、每秒报等了多久，
  /// 不然看着像卡死了
  private static let preparingTitle: LocalizedStringResource = "正在准备识字模型…"

  /// since：岛上「已等 N 秒」从哪一刻数（拷贝图中文字先扫码 / 实况文本、再走 Vision，两段接着数，不跳回去）
  private func recognizing<T>(
    since started: ContinuousClock.Instant = .now, _ work: () async -> T
  ) async -> T {
    // 进程内识过字，模型就留在内存里：这一路不一定开关面板（⌥O 识字、钉图上识字），自己记得回头放掉
    defer { idleReclaim.schedule() }
    let warmup = OCR.foreground.beginUse()
    await prepareRecognition()
    return await island.showIfSlow(Self.recognizingTitle) {
      await warmup?.value
      return await explainingRebuild(since: started, work)
    }
  }

  /// 识字过了这么久还没好、磁盘又快满了：多半是系统清掉了编好的模型、正在现场重编（2026-11-26，mac-clipboard §1
  /// 「磁盘快满时系统会清掉编好的模型」：清掉后第一次 23–44 s；没清时整屏密集文字也就 0.9 s）
  static let rebuildHintDelay = Duration.seconds(5)
  /// 磁盘可用空间不到这么多算「快满了」。ponytail: 本机（460 GB 盘）实测系统按约 15 GB 的目标紧急清理，留了余量；
  /// 别的盘大小目标可能不同，看到说明出得不对再按盘大小算
  static let lowDiskBytes = 20_000_000_000

  /// 磁盘快满（看缓存所在的卷，编好的模型在那里）
  static func isLowOnDisk(free: Int? = AppDelegate.freeBytes()) -> Bool {
    free.map { $0 < lowDiskBytes } ?? false
  }

  static func freeBytes() -> Int? {
    (try? URL.cachesDirectory.resourceValues(forKeys: [.volumeAvailableCapacityKey]))?
      .volumeAvailableCapacity
  }

  /// work 过了 rebuildHintDelay 还没好、磁盘又快满时，岛上换成「正在准备识字模型…」并说明原因、按秒报已等多久（从 started
  /// 数，最多数到 OCR.prepareTimeout：实况文本没有超时，服务不回时别让岛一直续着挂），带「打开储存空间」。结果出来调用方的
  /// 结果岛原地换掉它（截图翻译那一路自己收 preparingTitle）；中途取消（盖回截图的就地翻译按 Esc）当场收掉
  private func explainingRebuild<T>(since started: ContinuousClock.Instant, _ work: () async -> T)
    async -> T
  {
    let hint = Task { [island] in
      guard (try? await Task.sleep(for: Self.rebuildHintDelay)) != nil, Self.isLowOnDisk() else {
        return
      }
      let note = String(localized: "磁盘快满了，系统清掉了编好的识字模型，正在重新准备，要等半分钟左右；腾出磁盘空间后就不用等")
      island.show(
        Self.preparingTitle, detail: "\(note)", tone: .progress, symbol: "text.viewfinder",
        actions: [
          Island.Action("打开储存空间", opens: true) {
            if let url = URL(string: "x-apple.systempreferences:com.apple.settings.Storage") {
              NSWorkspace.shared.open(url)
            }
          }
        ])
      // sleep 被取消时出错退出：取消之后不再多报一次（和 prepareRecognition 共用标题，多报一次会把它那句换掉）
      while (try? await Task.sleep(for: .seconds(1))) != nil,
        ContinuousClock.now - started < OCR.prepareTimeout
      {
        let seconds = (ContinuousClock.now - started).components.seconds
        island.progress(Self.preparingTitle, detail: "\(note) · 已等 \(seconds) 秒")
      }
    }
    // 没有结果岛来换掉它们：识字本身（现场编模型时）不一定因为取消提前返回，所以取消那一刻就收，不等 work
    let dismiss = { @MainActor [island] in
      hint.cancel()
      island.dismiss(ifShowing: Self.preparingTitle)
      island.dismiss(ifShowing: Self.recognizingTitle)
    }
    defer {
      hint.cancel()
      if Task.isCancelled { dismiss() }
    }
    return await withTaskCancellationHandler {
      await work()
    } onCancel: {
      Task { @MainActor in dismiss() }
    }
  }

  /// 识字模型还没加载：刘海岛上说一声、按秒报已等多久，等它加载好（第一次要一分钟左右）
  private func prepareRecognition(showingProgress: Bool = true) async {
    guard !OCR.isPrepared() else { return }
    var ticker: Task<Void, Never>?
    if showingProgress {
      let note = String(localized: "第一次识字要等一分钟左右，以后就快了")
      island.show(
        Self.preparingTitle, detail: "\(note)", tone: .progress, symbol: "text.viewfinder")
      let started = ContinuousClock.now
      ticker = Task { [island] in
        while (try? await Task.sleep(for: .seconds(1))) != nil {
          let seconds = (ContinuousClock.now - started).components.seconds
          island.progress(Self.preparingTitle, detail: "\(note) · 已等 \(seconds) 秒")
        }
      }
    }
    if await OCR.prepare() { ocrMarkerWatcher?.preparationSucceeded() }
    ticker?.cancel()
  }

  enum CopyResult: Equatable {
    case codes(String)
    case text(String)
    case unreadable
    case cancelled
  }

  /// 拷贝图中文字用不用实况文本（PR #45）：它的 transcript 自己就按段接好了（同一段的折行接起来，标题、标签各占一行；
  /// 实测分段比按行框接的好、字也认得准），所以「接起来」开着时用它；关着要一行一行原样，只有 Vision 给得出，
  /// 除非 Vision 还没准备好（新装、系统更新后、缓存刚被清的那一分钟）——先用实况文本，不让人干等
  static func usesLiveText(joined: Bool, visionPrepared: Bool) -> Bool {
    joined || !visionPrepared
  }

  /// 有码拷码；nil = 走 Vision（不用实况文本、机器不支持、它报错）。实况文本成功但没字就到此为止，不再跑 Vision
  static func fastTextForCopy(
    codes: [String], liveText: Bool, transcript: () async throws -> String?
  ) async -> CopyResult? {
    guard !Task.isCancelled else { return .cancelled }
    if !codes.isEmpty { return .codes(codes.joined(separator: "\n")) }
    guard liveText else { return nil }
    do {
      let text = try await transcript()
      guard !Task.isCancelled else { return .cancelled }
      return text.map { .text($0.trimmingCharacters(in: .whitespacesAndNewlines)) }
    } catch {
      return error is CancellationError || Task.isCancelled ? .cancelled : nil
    }
  }

  /// 每张图只走一次。有整批进度时不弹单张的岛；单张先结束查码 / 实况文本的慢提示，再进入 Vision 的准备提示。
  private func recognizeForCopy(
    _ image: CGImage, joined: Bool, liveText: Bool, prepareBatchVision: (() async -> Void)? = nil
  ) async -> CopyResult {
    func fastRead() async -> CopyResult? {
      guard !Task.isCancelled else { return .cancelled }
      let codes = await OCR.barcodes(in: image)
      return await Self.fastTextForCopy(codes: codes, liveText: liveText) {
        try await LiveText.analysis(of: image)?.transcript
      }
    }

    func readLines() async -> [OCR.Line]? {
      guard !Task.isCancelled else { return nil }
      return await OCR.recognizeLines(in: image)
    }

    let lines: [OCR.Line]?
    if let prepareBatchVision {
      if let result = await fastRead() { return result }
      guard !Task.isCancelled else { return .cancelled }
      await prepareBatchVision()
      lines = await readLines()
    } else {
      // 实况文本的系统服务那份模型同样会被清掉（冷的 54 s），也给说明；转到 Vision 时「已等」接着数
      let started = ContinuousClock.now
      let fast = await island.showIfSlow(Self.recognizingTitle) {
        await explainingRebuild(since: started, fastRead)
      }
      if let result = Task.isCancelled ? .cancelled : fast {
        idleReclaim.schedule()  // 查码也会留下模型；下面的 Vision 分支由 recognizing 安排回收
        return result
      }
      lines = await recognizing(since: started, readLines)
    }
    guard !Task.isCancelled else { return .cancelled }
    guard let lines else { return .unreadable }
    return .text(OCR.text(lines, joined: joined))
  }

  /// 有二维码 / 条码就复制它的内容，否则复制识别出的文字（设置里开了就把换行合成一段）；记进剪贴板历史
  func copyRecognizedText(in image: CGImage) async {
    let joined = UserDefaults.standard.bool(forKey: Prefs.ocrJoinLines)
    let result = await recognizeForCopy(
      image, joined: joined,
      liveText: Self.usesLiveText(joined: joined, visionPrepared: OCR.isPrepared()))
    let text: String
    let isCode: Bool
    switch Task.isCancelled ? .cancelled : result {
    case .codes(let codes): (text, isCode) = (codes, true)
    case .text(let transcript): (text, isCode) = (transcript, false)
    case .unreadable: return island.show("文字识别失败", detail: "请重试", tone: .error)
    case .cancelled:
      return
    }
    guard !text.isEmpty else {
      return island.show("没有识别到文字", tone: .warning)
    }
    Paster.write(string: text, record: true)
    island.show(
      isCode ? "已复制二维码" : "已复制",
      detail: "\(Island.excerpt(text))",
      symbol: isCode ? "qrcode" : nil)
  }

  /// 访达右键「拷贝图中文字」（2026-11-17 拍板 C1）：一张张认，每张同截图识字（有二维码 / 条码拷它的内容，没有就识字、
  /// 按设置接不接行），几张之间空一行；拷进剪贴板、记进历史，刘海岛说一声。排进访达右键那条队（FileMoves.enqueue）：
  /// 超过 1 秒挂进度条「3/20」和「停止」，停了什么都不拷。一次最多 maxImageFiles 张；还没从 iCloud 下载下来的不读
  /// （一读就要整个下载，同解压不预读没下载的包）
  func copyRecognizedText(inFiles files: [URL]) {
    let urls = Array(files.prefix(Self.maxImageFiles))
    let joined = UserDefaults.standard.bool(forKey: Prefs.ocrJoinLines)
    FileMoves.enqueue("正在识别图里的文字…", detail: "0/\(urls.count)", island: island) {
      [unowned self] report in
      defer { idleReclaim.schedule() }
      // 整批按开始时定的走（中途 Vision 在后台准备好了也不换，一批的格式一样）
      let liveText = Self.usesLiveText(joined: joined, visionPrepared: OCR.isPrepared())
      // 真有一张图要走 Vision 才准备；整批只等一次（准备没成也不为下一张图重来一遍）。
      var startedVision = false
      @MainActor func prepareBatchVision() async {
        guard !startedVision else { return }
        startedVision = true
        let warmup = OCR.foreground.beginUse()
        await prepareRecognition(showingProgress: false)
        if !Task.isCancelled { await warmup?.value }
      }
      var texts: [String] = []
      var codesOnly = true
      var unreadable = 0
      for (index, url) in urls.enumerated() where !Task.isCancelled {
        report(Double(index) / Double(urls.count), "\(index)/\(urls.count)")
        let cloud = try? url.resourceValues(forKeys: [
          .isUbiquitousItemKey, .ubiquitousItemDownloadingStatusKey,
        ])
        guard
          !(cloud?.isUbiquitousItem == true
            && cloud?.ubiquitousItemDownloadingStatus == .notDownloaded),
          let image = await OCR.image(at: url)
        else {
          unreadable += 1
          continue
        }
        switch await recognizeForCopy(
          image, joined: joined, liveText: liveText, prepareBatchVision: prepareBatchVision)
        {
        case .codes(let codes): texts.append(codes)
        case .text(let text):
          codesOnly = false
          if !text.isEmpty { texts.append(text) }
        case .unreadable:
          codesOnly = false
          unreadable += 1
        case .cancelled:
          return (texts: [String](), codesOnly: false, unreadable: unreadable, stopped: true)
        }
      }
      return (
        texts: texts, codesOnly: codesOnly, unreadable: unreadable, stopped: Task.isCancelled
      )
    } finish: { [unowned self] result in
      guard !result.stopped, !Task.isCancelled else {
        return island.show("已停止识别", detail: "什么都没拷", tone: .info)
      }
      let text = result.texts.joined(separator: "\n\n")
      guard !text.isEmpty else {
        let title: LocalizedStringResource =
          result.unreadable < urls.count
          ? "没有识别到文字" : urls.count == 1 ? "没能读这张图" : "这几张图都没能读"
        return island.show(title, tone: .warning)
      }
      Paster.write(string: text, record: true)
      let title: LocalizedStringResource =
        result.codesOnly
        ? "已复制二维码" : result.texts.count > 1 ? "已复制 \(result.texts.count) 张图里的文字" : "已复制"
      // 有没读成的、超过上限没认的：照实说（不然以为全拷上了）
      let unread = result.unreadable
      let capped = files.count > urls.count
      let detail: LocalizedStringResource =
        if unread > 0 && capped {
          "有 \(unread) 张没能读；一次最多认 \(Self.maxImageFiles) 张，后面的没认"
        } else if unread > 0 {
          "有 \(unread) 张没能读（读不了，或者还没从 iCloud 下载）"
        } else if capped {
          "一次最多认 \(Self.maxImageFiles) 张，后面的没认"
        } else {
          "\(Island.excerpt(text))"
        }
      island.show(
        title, detail: detail, tone: unread > 0 || capped ? .warning : .success,
        symbol: result.codesOnly ? "qrcode" : nil)
    }
  }

  /// 访达右键「拷贝图中文字」一次最多认几张（一张 0.2–0.5 s，再多就让人分几次）
  private static let maxImageFiles = 50
}
