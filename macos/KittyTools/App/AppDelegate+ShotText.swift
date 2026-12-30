// AppDelegate 里截图上的字（第五轮体检 H1 从 AppDelegate.swift 拆出）：截图翻译（翻译浮窗 / 逐段盖回截图上）、识字（框选、访达右键「拷贝图中文字」）。

import AppKit
import SwiftUI
import VisionKit

extension AppDelegate {
  /// 本机识别文字 → 原文记进剪贴板历史 → 现有的多服务翻译浮窗（钉图上的翻译走这里）。
  /// 总是按段送去翻（体检 A32：同一段的行接起来、段间空一行，不看「接起来」开关）
  /// frame：选区在屏幕上的位置（⌥S、截图工具栏的「翻译」知道；钉图上的翻译不知道）：浮窗上给「盖回原图」，钉回这里。
  /// 钉图归截图这个功能，截图关着时不给
  func translateInPanel(_ image: CGImage, frame: CGRect? = nil) async {
    guard case .text(_, let text) = await recognizeForTranslation(image) else { return }
    await untilCaptureEnds()
    coordinator.translate(text)
    // 画进新的位图再留着：⌥S 交来的是 cropping 的结果，会拖住整屏冻结帧（5K 屏几十 MB），浮窗开着就一直不放
    // （ponytail：每次 ⌥S 交给浮窗都拷一份选区，主线程上；整屏那么大的选区约几十毫秒，嫌慢再挪到 @concurrent）
    let size = CGSize(width: image.width, height: image.height)
    // 增量翻译接起来的不止这一张图，盖不回去，也不给
    if let frame, !coordinator.incremental, Feature.screenshot.isOn,
      let copy = Annotation.render(
        [], over: image, pixelRect: CGRect(origin: .zero, size: size), viewSize: size)
    {
      coordinator.overlayShot = .init(image: copy, frame: frame)
    }
    presentTranslate()
  }

  /// 翻译浮窗上的「盖回原图」（2026-12-08 可发现性 H1：#74 的人在浮窗里找不到这个）：用截图翻译交过来的那张图走盖回的
  /// 同一套（overlayTranslate），钉在框选的原处。岛上「以后都这样」才打开设置里的开关，不替人改设置
  func overlayInPlace(_ shot: TranslateCoordinator.OverlayShot) {
    // 浮窗开着时关掉了截图（钉图归它）：钉不上，别白翻一遍
    guard Feature.screenshot.isOn else { return NSSound.beep() }
    translatePanel.dismiss()
    Task {
      let pixelsPerPoint = CGFloat(shot.image.width) / max(shot.frame.width, 1)
      // 原文在浮窗那一次已经记过历史（开着「复制识别出的原文」时也写过剪贴板）：这次不再记、不再写
      let outcome = await island.showIfSlow("正在盖回原图…", symbol: "photo.on.rectangle.angled") {
        await overlayTranslate(
          .init(
            image: shot.image, pixelsPerPoint: pixelsPerPoint, target: Lang.fixedTarget),
          records: false)
      }
      // 合成要几秒：这期间又开始了截图，等框选收了再钉（同 translateInPanel）
      await untilCaptureEnds()
      // 识字、翻译、合成没成的原因 overlayTranslate 自己在岛上说过；它不说的只有「一段都放不下」
      guard let image = outcome.image else {
        if !outcome.leftovers.isEmpty {
          island.show(
            "没盖回去", detail: "\(outcome.leftovers.count) 段都放不下", tone: .warning)
        }
        return
      }
      pins.pin(image, frame: shot.frame)
      // 没翻成的、放不下的段（Outcome.leftovers）没盖上：截图页里列在译文卡片上，钉图没有那张卡，只说一声
      let detail: LocalizedStringResource =
        outcome.failed > 0
        ? "有 \(outcome.failed) 段没翻成，留着原文"
        : outcome.leftovers.isEmpty
          ? "钉在框选的原处" : "有 \(outcome.leftovers.count) 段放不下，没盖上"
      // 设置里已经是「盖回原图」（比如刚在「⋯」里勾上）就不再问
      let defaults = UserDefaults.standard
      let always = Island.Action("以后都这样") {
        defaults.set(true, forKey: Prefs.translateScreenshotOverlay)
      }
      let asks = !defaults.bool(forKey: Prefs.translateScreenshotOverlay)
      island.show("已盖回原图", detail: detail, actions: asks ? [always] : [])
    }
  }

  /// 就地翻译（截图工具栏「翻译」用）：识别 + 逐段翻译 + 覆盖渲染，交回贴了译文的图和放不下的段。
  /// 打码盖住的地方（shot.covered）不识别、不发出去、不记进历史。
  /// 失败时消息交回遮罩上的提示，岛上另外说一遍（收起遮罩后也能看到原因）
  /// records：原文记不记进剪贴板历史（浮窗上的「盖回原图」传 false：浮窗那一次记过了）
  /// shot.looksUp：认出来只是一个词 / 词组时交回 prefersPanel、不翻（截图页里点「翻译」的；浮窗上点的「盖回原图」是人选的，照盖）
  /// show：翻好几段就先交出贴了这几段的图（截图页给；钉图要一次钉好，不给）
  /// shot.recognized：同一个选区换语言、换服务再翻，字不重新认（原文也不再记一次）
  func overlayTranslate(
    _ shot: ScreenshotOverlay.Shot, records: Bool = true,
    show: (@MainActor (CGImage) async -> Void)? = nil
  ) async
    -> ScreenshotOverlay.Outcome
  {
    let started = ContinuousClock.now
    func elapsed() -> Int { Int((ContinuousClock.now - started) / .milliseconds(1)) }
    let recognized: ScreenshotOverlay.Recognized
    if let known = shot.recognized {
      recognized = known
    } else {
      switch await recognizeForOverlay(shot, records: records) {
      case .success(let new): recognized = new
      case .failure(let outcome): return outcome
      }
    }
    let (segments, source) = (recognized.segments, recognized.source)
    let read = elapsed()
    var firstShown: Int?
    // 贴的时候用没涂过的原图：打码底下的像素原样留着，撤掉打码还是原来的字
    let compose = { (translations: [String]) in
      await ScreenshotOverlay.render(
        shot.image, segments: segments, translations: translations,
        pixelsPerPoint: shot.pixelsPerPoint, covered: shot.covered)
    }
    let preview = OverlayPreview(count: segments.count) { translations in
      guard let show, let image = await compose(translations).image, !Task.isCancelled else {
        return
      }
      await show(image)
      firstShown = firstShown ?? elapsed()
    }
    do {
      let (translations, failed, service) = try await translateSegments(
        segments, source: source, target: shot.target, preview: preview)
      await preview.finish()
      // 翻完时这次已经被停掉（选区动了、Esc）：不白合成（E6 评审）
      try Task.checkCancellation()
      let translated = elapsed()
      // 全是代码、网址，或者本来就是目标语言：没有发出去的，也没有可盖的（原来报成「合成失败」）
      guard translations.contains(where: { !$0.isEmpty }) else {
        Log.translate.info("盖回原图：\(segments.count) 段都不用翻")
        island.show(
          "没有要翻译的文字", detail: "认出来的是代码、网址，或者本来就是目标语言", tone: .warning)
        return .init(message: String(localized: "没有要翻译的文字"), recognized: recognized)
      }
      var composed = await compose(translations)
      Log.translate.info(
        "盖回原图：\(shot.recognized == nil ? "识字 \(read) ms" : "换语言或服务")，\(segments.count) 段（代码 \(segments.count { $0.isSourceCode })）· \(service.map { "\($0.kind)" } ?? "-") · 先贴 \(firstShown.map { "\($0) ms" } ?? "-") · 翻完 \(translated) ms · 贴完 \(elapsed()) ms · 没翻成 \(failed) 段，放不下 \(composed.leftovers.count) 段，打码 \(shot.covered.count) 处"
      )
      composed.failed = failed
      composed.service = service?.shortName
      composed.recognized = recognized
      guard composed.image != nil || !composed.leftovers.isEmpty else {
        island.show("合成失败", tone: .error)
        return .init(message: String(localized: "合成失败"))
      }
      // 卡片的「拷贝译文」拷全部翻了的段（纯符号、本来就是目标语言的段没翻，不算）
      composed.translation =
        translations
        .map { $0.trimmingCharacters(in: .whitespacesAndNewlines) }
        .filter { !$0.isEmpty }
        .joined(separator: "\n\n")
      return composed
    } catch {
      await preview.finish()
      guard !Task.isCancelled, !(error is CancellationError) else {
        Log.translate.info("盖回原图：停了 · \(elapsed()) ms")
        return .init(message: String(localized: "已取消"))
      }
      Log.translate.error("盖回原图：没成 \(Self.overlayReason(error)) · \(elapsed()) ms")
      island.show("翻译失败", detail: "\(error.localizedDescription)", tone: .error)
      return .init(message: error.localizedDescription, recognized: recognized)
    }
  }

  /// 盖回原图的前一半：涂掉打码盖住的地方、识字、分段。没有可翻的时交回现成的结果（原因岛上说过了）
  private func recognizeForOverlay(
    _ shot: ScreenshotOverlay.Shot, records: Bool
  ) async -> Recognition {
    guard let image = await ScreenshotOverlay.masked(shot.image, covered: shot.covered) else {
      Log.translate.error("盖回原图：打码的地方没盖住，没识别")
      return .failure(.init(message: String(localized: "识别失败")))
    }
    // 图标被认成的单字（首页的剪贴板图标认成「目」）不翻、不擦（拍板 F1）。
    // 没认出字和真出错分开说（第七轮体检 U9：原来没字时遮罩上写「识别失败」、岛上写「没有识别到文字」）
    let lines: [OCR.Line]
    let source: String
    switch await recognizeForTranslation(image, droppingIcons: true, records: records) {
    case .text(let recognized, let text): (lines, source) = (recognized, text)
    case .failed: return .failure(.init(message: String(localized: "识别失败")))
    case .empty: return .failure(.init(message: String(localized: "没有识别到文字")))
    case .cancelled: return .failure(.init(message: String(localized: "已取消")))
    }
    // 只认出一个词 / 词组：盖回去只是一个译词，浮窗里有词典释义、读音（拍板 1）。浮窗会再识一遍、再记一次原文
    // （同文只挪到最前，不多一条）
    if shot.looksUp, await Self.looksUp(source) { return .failure(.init(prefersPanel: true)) }
    let segments = await ScreenshotOverlay.prepareSegments(of: lines, in: image)
    guard !segments.isEmpty else {
      island.show("没有识别到文字", detail: "可以把选区框大一些再试", tone: .warning)
      return .failure(.init(message: String(localized: "没有识别到文字")))
    }
    return .success(.init(segments: segments, source: source))
  }

  private enum Recognition {
    case success(ScreenshotOverlay.Recognized)
    case failure(ScreenshotOverlay.Outcome)
  }

  /// 截图页里就地翻的原文要不要改走浮窗（拍板 1）：浮窗里查词开着（系统词典或大模型按词典回答），且只认出一个词，
  /// 或 2–3 个词、系统词典里正好有这个词组（同 TranslateCoordinator.runAll 的查词判断）
  static func looksUp(_ text: String, defaults: UserDefaults = .standard) async -> Bool {
    guard
      defaults.bool(forKey: Prefs.translateSystemDictionary)
        || defaults.bool(forKey: Prefs.translateWordMode)
    else { return false }
    if WordLookup.isWord(text) { return true }
    guard WordLookup.isPhrase(text), let entry = await WordLookup.systemDictionary(text) else {
      return false
    }
    return WordLookup.sameHeadword(entry, text)
  }

  /// recognizeForTranslation 的结果：认出的行和接好的原文，或者为什么没有（识字出错、没有字、取消了）
  enum TranslationSource {
    case text([OCR.Line], String)
    case failed, empty, cancelled
  }

  /// 截图翻译和钉图的翻译共用的那一半：识别 + 原文记进剪贴板历史（设置 › 翻译 开着「截图翻译时复制识别出的原文」
  /// 时同时写进剪贴板）。出错、没有字时岛上已经说过原因（取消了不说）。
  /// records 是 false 时不记、不写（同一块图第二次识，浮窗上的「盖回原图」）
  private func recognizeForTranslation(
    _ image: CGImage, droppingIcons: Bool = false, records: Bool = true
  ) async
    -> TranslationSource
  {
    guard
      let lines = await recognizing({
        await OCR.recognizeLines(in: image, droppingIcons: droppingIcons)
      })
    else {
      guard !Task.isCancelled else { return .cancelled }
      island.show("文字识别失败", detail: "请重试", tone: .error)
      return .failed
    }
    // 识别这段时间里会话可能已经被取消（用户按 Esc 收起截图）：这时不要再写剪贴板历史、也不往下翻
    guard !Task.isCancelled else { return .cancelled }
    guard !lines.isEmpty else {
      island.show("没有识别到文字", detail: "可以把选区框大一些再试", tone: .warning)
      return .empty
    }
    // 没有结果岛（接着翻译、开浮窗）：「识别中」「正在准备」出过就收掉
    island.dismiss(ifShowing: Self.recognizingTitle)
    island.dismiss(ifShowing: Self.preparingTitle)
    let text = OCR.text(lines, joined: true, separator: "\n\n")
    // 默认不写剪贴板、只记进历史（同一个入口：过敏感文本过滤、已有同文只挪到最前）；开了就当复制一次（写剪贴板 + 记历史）
    if records {
      if UserDefaults.standard.bool(forKey: Prefs.translateCopyRecognized) {
        Paster.write(string: text, record: true)
      } else {
        Paster.recordText?(text)
      }
    }
    return .text(lines, text)
  }

  /// 截图翻译盖回时的进度岛：和划词翻译并替换那条「翻译中…」分开（同名的话进度会写到那条上）
  private static let overlayTitle: LocalizedStringResource = "截图翻译中…"

  /// 逐段翻译（原位覆盖用）：每段定方向（overlayRequests），同方向相邻的几段合成一批按行请求（PR #69），
  /// 同时最多 3 个请求（批和对不上时逐段补的都算，inParallel），每个请求按顺序试启用的服务（没折叠的在前）。
  /// 一批没成只是那几段留原文（failed 是一共几段），一段都没翻成才抛错；翻好的随时交给 preview 先贴上。
  /// 不走 coordinator.translate：那条路按服务写翻译历史，一块图拆成十几段会往历史里塞十几条碎片
  private func translateSegments(
    _ segments: [ScreenshotOverlay.Segment], source: String, target: Lang?, preview: OverlayPreview
  ) async throws -> (texts: [String], failed: Int, service: TranslateService?) {
    let defaults = UserDefaults.standard
    // 没折叠的服务先试（浮窗里折叠 = 不自动翻译，排第一的贵模型折叠了也不先用它），截图页里选过的那家排最前
    let services = Self.overlayServices(
      coordinator.orderedServices, preferred: defaults.string(forKey: Prefs.translateOverlayService)
    )
    guard !services.isEmpty else {
      throw TranslateError(message: String(localized: "没有启用的翻译服务，先在设置 › 翻译里开一个"))
    }
    let (first, second) = Lang.preferredPair
    let requests = Self.overlayRequests(
      segments.map { $0.isSourceCode ? "" : $0.text },
      source: defaults.string(forKey: Prefs.translateSource).flatMap(Lang.init(rawValue:)),
      target: target, first: first, second: second)
    // 不翻的段（代码、纯符号、本来就是目标语言）交回空串：覆盖那一步跳过它、图上留原文
    var results = Array(repeating: "", count: segments.count)
    let batches = Self.overlayBatches(requests)
    guard !batches.isEmpty else { return (results, 0, nil) }
    preview.expected = requests.count { $0 != nil }
    // 要翻好几轮（批数多过同时请求的数）才出进度岛：一轮就翻完的不弹，免得一闪而过；翻完、失败、取消都收掉
    let showsProgress = batches.count > Self.overlayConcurrency
    if showsProgress {
      island.show(
        Self.overlayTitle, detail: "0/\(batches.count)", tone: .progress, symbol: "translate")
    }
    defer { if showsProgress { island.dismiss(ifShowing: Self.overlayTitle) } }
    let outputs = try await Self.toleratingFailures(
      batches.count, limit: Self.overlayConcurrency,
      finished: { [island] done in
        if showsProgress { island.progress(Self.overlayTitle, detail: "\(done)/\(batches.count)") }
      },
      work: { index in
        let batch = batches[index]
        return try await Self.translateBatch(
          batch.compactMap { requests[$0] }, services: services
        ) { lines in
          preview.arrived(Dictionary(uniqueKeysWithValues: lines.map { (batch[$0.key], $0.value) }))
        }
      })
    for (batch, output) in zip(batches, outputs) {
      for (index, text) in zip(batch, output?.texts ?? []) { results[index] = text }
    }
    guard outputs.contains(where: { $0?.service != nil }) else { throw TranslateError.refused }
    let failed = requests.indices.filter { requests[$0] != nil && results[$0].isEmpty }.count
    // 有几段没翻成时，历史里只记翻成了的那几段的原文：整篇原文配半篇译文，回头看像是漏翻了
    let source =
      failed == 0
      ? source
      : zip(segments, results).filter { !$1.isEmpty }.map(\.0.text).joined(separator: "\n\n")
    // 历史里记的服务和方向：按段的顺序第一个用上的那个（同原来串行时）
    let used = outputs.firstNonNil { $0?.service }
    if let used,
      let target = batches.first.flatMap({ requests[$0[0]] }),
      defaults.bool(forKey: Prefs.translateHistoryEnabled)
    {
      // 和浮窗那条一样记一份翻译历史（整段原文 + 整段译文），不然截图翻译在翻译历史里会凭空消失
      coordinator.history.add(
        source: source, target: target.to,
        result: results.filter { !$0.isEmpty }.joined(separator: "\n\n"),
        service: used.name, limit: defaults.integer(forKey: Prefs.translateHistoryLimit))
    }
    return (results, failed, used)
  }

  /// 盖回原图按什么顺序试服务：截图页里选过的那家（Prefs.translateOverlayService）在前，它没翻成时别的照列表接着试；
  /// 停用了、删掉了就当没选过。纯函数，配单测
  static func overlayServices(_ ordered: [TranslateService], preferred: String?)
    -> [TranslateService]
  {
    ordered.filter { $0.id == preferred } + ordered.filter { $0.id != preferred }
  }

  /// 日志里的原因：翻译服务的错只记哪一类和状态码
  private nonisolated static func overlayReason(_ error: Error) -> String {
    guard let error = error as? TranslateError else { return Log.reason(error) }
    return "\(error.kind) \(error.status.map { "\($0)" } ?? "-")"
  }

  /// 截图翻译盖回时同时最多几个请求（第二轮 G1；PR #69 合批后批和逐段补的一起算）
  private static let overlayConcurrency = 3
  /// 一批最多几段、原文最多多少字节（PR #69）。ponytail: 1500 字节是照智谱 max_tokens 1024 留的——中文译文大约
  /// 原文字节数的一半个 token；服务按行翻对不上（大模型把两行并成一行）时整批改成逐段，费一倍请求
  private static let batchSegments = 6
  private static let batchBytes = 1500

  /// 截图盖回时每段的方向（PR #69 拍板第 4 条，纯函数配单测）：nil = 这段不翻（纯符号；只有网址、邮箱、@账号；本来就是目标
  /// 语言的）。
  /// 目标自动：不是第一语言的段译成第一语言、第一语言的段留原文；整张都是第一语言时照旧译第二语言——
  /// 整张原文只定一次方向的话，英文界面里夹几个汉字会整张翻成英文。浮窗顶部固定了目标的：已经是那种语言的段留原文，
  /// 别的译成它。方向都经 Lang.resolve（源语言固定、简繁转换的规矩同浮窗）
  static func overlayRequests(
    _ texts: [String], source: Lang?, target: Lang?, first: Lang, second: Lang
  ) -> [TranslateRequest?] {
    // 纯符号、纯数字（Lang.detect 是 nil）不发请求：有道这类接口会回错误码，一段失败整张图就白翻了
    // 只有网址、邮箱、@账号的同样不发；夹在句子里的不拿去定语言（一长串网址会把中文句子认成英文）
    let detected = texts.map { text -> Lang? in
      let pieces = KeptText.pieces(of: text)
      let prose = pieces.filter { !$0.isKept }.map(\.text).joined(separator: " ")
      let hasWords =
        pieces.contains(where: \.isKept)
        ? prose.contains(where: \.isLetter) : ScreenshotOverlay.hasTranslatableContent(text)
      return hasWords ? Lang.detect(prose, preferring: [first, second]) : nil
    }
    let allFirst = detected.compactMap { $0 }.allSatisfy { $0.isSameLanguage(as: first) }
    return zip(texts, detected).map { text, detected -> TranslateRequest? in
      guard let detected else { return nil }
      if let target {
        if source == nil, detected.isSameLanguage(as: target) { return nil }
      } else if !allFirst, detected.isSameLanguage(as: first) {
        return nil
      }
      let plan = Lang.resolve(
        source: source, target: target, detected: detected, first: first, second: second)
      return TranslateRequest(text: text, from: plan.from, to: plan.to)
    }
  }

  /// 把要翻的段按原顺序分批（下标）：同方向、相邻、每批不超过 batchSegments 段 / batchBytes 字节
  static func overlayBatches(_ requests: [TranslateRequest?]) -> [[Int]] {
    var batches: [[Int]] = []
    var bytes = 0
    for (index, request) in requests.enumerated() {
      guard let request else { continue }
      let size = request.text.utf8.count
      if let last = batches.last, let head = requests[last[0]], head.from == request.from,
        head.to == request.to, last.count < batchSegments, bytes + size <= batchBytes
      {
        batches[batches.count - 1].append(index)
        bytes += size
      } else {
        batches.append([index])
        bytes = size
      }
    }
    return batches
  }

  /// 一批：几段按行拼成一个请求，交回的行数对得上就按行分回去；对不上（或这批只有一段）就在这一批里逐段翻，
  /// 不另开并发。请求本身出错直接往外抛（retriesSegments）；取消照样往外抛。逐段翻时被服务的审核拦下的那一段交回空串
  /// （图上留原文），别的段照翻；一段都没翻成时 service 是 nil。网址、邮箱、@账号在译文里少了、被改了的那一段拆开重翻
  /// （KeptText）；重翻没成就用原来那份译文。
  /// arrived：流式的服务每出完一行、逐段翻时每翻完一段就交一次（下标是这一批里的第几段），先贴到图上；
  /// 少了网址这类的行不交，等拆开重翻的那份
  nonisolated static func translateBatch(
    _ requests: [TranslateRequest], services: [TranslateService],
    arrived: @escaping @MainActor ([Int: String]) -> Void = { _ in }
  ) async throws -> (texts: [String], service: TranslateService?) {
    let kept = requests.map { KeptText.pieces(of: $0.text) }
    let output = try await translateLines(requests, services: services) { lines in
      var ready: [Int: String] = [:]
      for (index, text) in lines {
        ready[index] =
          kept[index].contains(where: \.isKept)
          ? KeptText.restored(kept[index], in: text) : text
      }
      arrived(ready)
    }
    var texts = output.texts
    for (index, request) in requests.enumerated() where !texts[index].isEmpty {
      let pieces = kept[index]
      guard pieces.contains(where: \.isKept) else { continue }
      if let restored = KeptText.restored(pieces, in: texts[index]) {
        texts[index] = restored
      } else if let apart = try? await translateAround(pieces, of: request, services: services) {
        texts[index] = apart
      }
      try Task.checkCancellation()
    }
    await arrived(Dictionary(uniqueKeysWithValues: texts.enumerated().map { ($0, $1) }))
    return (texts, output.service)
  }

  /// 只翻要留的那些字中间的部分，再按原来的顺序拼回去（两头的空格照原文）
  private nonisolated static func translateAround(
    _ pieces: [KeptText.Piece], of request: TranslateRequest, services: [TranslateService]
  ) async throws -> String {
    var result = ""
    for piece in pieces {
      guard !piece.isKept, piece.text.contains(where: \.isLetter) else {
        result += piece.text
        continue
      }
      let words = piece.text.trimmingCharacters(in: .whitespacesAndNewlines)
      let output = try await translateSegment(
        TranslateRequest(text: words, from: request.from, to: request.to), services: services)
      result += piece.text.replacingOccurrences(
        of: words, with: output.text.trimmingCharacters(in: .whitespacesAndNewlines))
    }
    return result
  }

  /// translateBatch 的第一步：合批翻，对不上再逐段翻。逐段翻时一段出错交回空串、接着翻下一段（断网除外：后面的也一样）；
  /// 一段都没翻成才抛错
  private nonisolated static func translateLines(
    _ requests: [TranslateRequest], services: [TranslateService],
    arrived: @escaping @MainActor ([Int: String]) -> Void
  ) async throws -> (texts: [String], service: TranslateService?) {
    if requests.count > 1, let first = requests.first {
      let joined = requests.map { $0.text.replacingOccurrences(of: "\n", with: " ") }
        .joined(separator: "\n")
      // 每个服务各报了什么错（translateSegment 只往外抛最后一个）：有一家截断过就逐段补（retriesSegments）
      var failures: [Error] = []
      do {
        var shown = 0
        let batch = try await translateSegment(
          TranslateRequest(text: joined, from: first.from, to: first.to), services: services,
          failed: {
            failures.append($0)
            shown = 0  // 换一个服务从头翻
          },
          partial: { text in
            // ponytail: 出到一半时只能当「第几行就是第几段」；大模型把两行并成一行时先贴错位，整批翻完对不上会逐段重翻换掉
            let lines = finishedLines(text, of: requests.count)
            guard lines.count > shown else { return }
            shown = lines.count
            await arrived(Dictionary(uniqueKeysWithValues: lines.enumerated().map { ($0, $1) }))
          })
        if let lines = splitBatch(batch.text, count: requests.count) {
          return (lines, batch.service)
        }
      } catch {
        if error is CancellationError || Task.isCancelled { throw error }
        guard retriesSegments(after: failures) else { throw error }
      }
    }
    var texts = Array(repeating: "", count: requests.count)
    var used: TranslateService?
    var failure: Error?
    for (index, request) in requests.enumerated() {
      do {
        let output = try await translateSegment(request, services: services)
        texts[index] = output.text
        used = used ?? output.service
        await arrived([index: output.text])
      } catch {
        if error is CancellationError || Task.isCancelled { throw error }
        let known = error as? TranslateError
        if known?.isRefusal != true { failure = error }
        if known?.kind == .network { break }
      }
    }
    if used == nil, let failure { throw failure }
    return (texts, used)
  }

  /// 流出到一半时已经出完的几行（最后一行可能还没完，不算）；比段数还多就是对不上，一行都不算。纯函数，配单测
  nonisolated static func finishedLines(_ text: String, of count: Int) -> [String] {
    let lines = text.components(separatedBy: .newlines).dropLast()
      .map { $0.trimmingCharacters(in: .whitespaces) }
      .filter { !$0.isEmpty }
    return lines.count <= count ? lines : []
  }

  /// 合批请求出错后要不要逐段再请求一遍（第七轮体检 E18，纯函数配单测）：failures 是这一批试过的每个服务各自的错，
  /// 有一家是被截断（.truncated：批太长，逐段更短、补得回来）或者被审核拦下（多半只是其中一段）就逐段补——按顺序试服务时
  /// 截断的那家不一定是最后一家。
  /// 别的错（断网、密钥不对、服务报错、没有译文）逐段再来一遍也一样错，原来要白等两倍时间才报
  nonisolated static func retriesSegments(after failures: [Error]) -> Bool {
    failures.contains { ($0 as? TranslateError).map { $0 == .truncated || $0.isRefusal } ?? false }
  }

  /// 合批的译文按行分回去：去掉空行和首尾空白后正好 count 行才算对得上
  nonisolated static func splitBatch(_ text: String, count: Int) -> [String]? {
    let lines = text.components(separatedBy: .newlines)
      .map { $0.trimmingCharacters(in: .whitespaces) }
      .filter { !$0.isEmpty }
    return lines.count == count ? lines : nil
  }

  /// 同 inParallel，但一个没成只是那个位置空着，别的照跑；还一个都没成、已经有 limit 个没成就不往下试了（断网、密钥不对：
  /// 剩下的一个个等超时也一样），连同一个都没成的抛最后一个错。取消照样往外抛
  static func toleratingFailures<T: Sendable>(
    _ count: Int, limit: Int, finished: (Int) -> Void = { _ in },
    work: @escaping @Sendable (Int) async throws -> T
  ) async throws -> [T?] {
    var failure: Error?
    var failures = 0
    let results = try await inParallel(
      count, limit: limit,
      finished: { done, result in
        if case .failure(let error) = result {
          failure = error
          failures += 1
          Log.translate.warning("盖回原图：一批没成 \(overlayReason(error))")
          if failures == done, done >= limit { throw error }
        }
        finished(done)
      },
      work: { index -> Result<T, Error> in
        do { return .success(try await work(index)) } catch {
          if error is CancellationError || Task.isCancelled { throw error }
          return .failure(error)
        }
      })
    if let failure, failures == count { throw failure }
    return results.map { try? $0.get() }
  }

  /// 最多 limit 个一起跑、一个完成补下一个，结果按下标放回（第二轮 G1）；任何一个抛错就整个抛（其余的取消）。
  /// finished(完成了几个, 这一个的结果) 每完成一个调一次（在调用方这边，可以直接动界面；抛错就整个停）。纯调度，配单测
  static func inParallel<T: Sendable>(
    _ count: Int, limit: Int, finished: (Int, T) throws -> Void = { _, _ in },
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
        try finished(done, value)
        launch()
      }
    }
    // 没抛错就每个位置都有值；真少了一个是这里写错了，别让它悄悄变短、对应的段留成原文
    assert(!results.contains { $0 == nil }, "inParallel 有位置没填上")
    return results.compactMap { $0 }
  }

  /// 一段：按启用顺序试服务，第一个出了非空译文的就用；都失败抛最后一个错误，取消照样往外抛。
  /// failed：每个服务失败时各报一次（合批那条路要知道有没有哪家截断过，第七轮体检 E18）；partial：流式的每来一截给一次（到现在的全文）
  private nonisolated static func translateSegment(
    _ request: TranslateRequest, services: [TranslateService], failed: (Error) -> Void = { _ in },
    partial: (String) async -> Void = { _ in }
  ) async throws -> (text: String, service: TranslateService) {
    var failure: Error = TranslateError(message: String(localized: "翻译失败"))
    for service in services {
      try Task.checkCancellation()
      do {
        var latest = ""
        for try await text in service.translate(request) {
          latest = text
          await partial(text)
        }
        try Task.checkCancellation()
        guard !latest.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else {
          throw TranslateError.emptyResult
        }
        return (latest, service)
      } catch {
        if error is CancellationError || Task.isCancelled { throw error }
        failed(error)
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

  /// 有码拷码；nil = 走 Vision（不用实况文本、机器不支持、它报错、它说没有字而 Vision 已经准备好、它认出来的像代码而 Vision
  /// 已经准备好——它把几行代码接成一行，缩进要行框才补得回来，OCR.codeText）。
  /// 实况文本没认出字、Vision 已经准备好（visionPrepared）时再用 Vision 认一遍（第七轮体检 E7）：系统的实况文本服务坏了的
  /// 时候对任何图都几十毫秒交回空（本机实测，Vision 照样认得出同一张图），原来就直接说「没有识别到文字」；真没字的图多花
  /// 约 0.2 s（模型已经在了）。Vision 还没准备好时照旧算没字：没字的图不该干等一分钟现编模型
  static func fastTextForCopy(
    codes: [String], liveText: Bool, visionPrepared: Bool,
    transcript: () async throws -> String?
  ) async -> CopyResult? {
    guard !Task.isCancelled else { return .cancelled }
    if !codes.isEmpty { return .codes(codes.joined(separator: "\n")) }
    guard liveText else { return nil }
    do {
      let text = try await transcript()
      guard !Task.isCancelled else { return .cancelled }
      guard let text else { return nil }
      let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
      let needsLines =
        trimmed.isEmpty || OCR.looksLikeCode(trimmed.components(separatedBy: .newlines))
      return needsLines && visionPrepared ? nil : .text(trimmed)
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
      return await Self.fastTextForCopy(
        codes: codes, liveText: liveText, visionPrepared: OCR.isPrepared()
      ) {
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
    return .text(OCR.codeText(lines) ?? OCR.text(lines, joined: joined))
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
    Log.screenshot.info("识字拷贝：\(isCode ? "码" : "文字") \(text.count) 个字")
    island.show(
      isCode ? "已复制二维码" : "已复制",
      detail: "\(Island.excerpt(text))",
      symbol: isCode ? "qrcode" : nil,
      actions: isCode
        ? []
        : [
          .init("对照着改") { [unowned self] in Task { await proofread(image) } }
        ])
  }

  /// 对照原图改字（TextProofWindow）：识字工具旁 ▾ 里的「对照原图改字…」，和识字拷贝完岛上的「对照着改」。
  /// 只认行、不拷贝，窗口里改好了再拷
  func proofread(_ image: CGImage) async {
    // 画进新的位图再留着（同 translateInPanel）：交来的常是裁出来的一块，会拖住整屏冻结帧，窗口开着就一直不放
    let size = CGSize(width: image.width, height: image.height)
    let copy = Annotation.render(
      [], over: image, pixelRect: CGRect(origin: .zero, size: size), viewSize: size)
    guard let copy, let lines = await recognizing({ await OCR.recognizeLines(in: copy) }) else {
      return island.show("文字识别失败", detail: "请重试", tone: .error)
    }
    guard !lines.isEmpty else { return island.show("没有识别到文字", tone: .warning) }
    await untilCaptureEnds()
    Log.screenshot.info("识字核对：打开，\(lines.count) 行")
    let model = TextProofModel(
      image: copy, lines: lines, joined: UserDefaults.standard.bool(forKey: Prefs.ocrJoinLines))
    TextProofWindow.show(
      model,
      translate: Feature.translate.isOn
        ? { [unowned self] text in
          coordinator.translate(text)
          presentTranslate()
        } : nil,
      copied: { [unowned self] in island.show("已复制", detail: "\(Island.excerpt(model.text))") })
  }

  /// 截图框选里「在图上选字」拷走的字（SelectionView+PickText）：本 App 生成的新文字，写剪贴板并记进历史（mac-native §5），
  /// 岛上说一声（同识字并拷贝）
  func copyPickedText(_ text: String) {
    Paster.write(string: text, record: true)
    island.show("已复制", detail: "\(Island.excerpt(text))")
  }

  /// 访达右键「翻译图中文字」（2026-12-09「访达右键下一版」E1）：同钉图上的「翻译」（translateInPanel）——认出图里的字、
  /// 原文记进剪贴板历史，在翻译浮窗里出译文。扩展只在选中一张图时出这一项；工具栏按钮在 iCloud 里看不到选中了几张，交过来
  /// 几张也只翻第一张（FinderLink）。还没从 iCloud 下载的不读（一读就整个下载，同拷贝图中文字）
  func translateText(inImage url: URL) {
    Task {
      guard !Self.notDownloaded(url), let image = await OCR.image(at: url) else {
        return island.show("没能读这张图", detail: "读不了，或者还没从 iCloud 下载", tone: .warning)
      }
      await translateInPanel(image)
    }
  }

  /// 在 iCloud 里、还没下载到这台 Mac 上（访达右键读图前先看：一读就整个下载、主线程等着）
  static func notDownloaded(_ url: URL) -> Bool {
    let cloud = try? url.resourceValues(forKeys: [
      .isUbiquitousItemKey, .ubiquitousItemDownloadingStatusKey,
    ])
    return cloud?.isUbiquitousItem == true
      && cloud?.ubiquitousItemDownloadingStatus == .notDownloaded
  }

  /// 访达右键「拷贝图中文字」（2026-11-17 拍板 C1）：一张张认，每张同截图识字（有二维码 / 条码拷它的内容，没有就识字、
  /// 按设置接不接行），几张之间空一行；拷进剪贴板、记进历史，刘海岛说一声。排进访达右键那条队（FileMoves.enqueue）：
  /// 超过 1 秒挂进度条「3/20」和「停止」，停了什么都不拷。一次最多 maxImageFiles 张；还没从 iCloud 下载下来的不读
  /// （一读就要整个下载，同解压不预读没下载的包）。
  /// onlyCodes 是「识别二维码」（issue #109，2026-12-24）：只认码、不识字，一个码一行；正好认出一个网址时岛上多一个
  /// 「打开 <域名>」，只有点了按钮才打开（码是别人给的，不自动开，点岛本身也不开）
  func copyRecognizedText(inFiles files: [URL], onlyCodes: Bool = false) {
    let urls = Array(files.prefix(Self.maxImageFiles))
    let joined = UserDefaults.standard.bool(forKey: Prefs.ocrJoinLines)
    let progress: LocalizedStringResource
    let nothing: LocalizedStringResource
    if onlyCodes {
      progress = "正在识别二维码…"
      nothing = "没有识别到二维码"
    } else {
      progress = "正在识别图里的文字…"
      nothing = "没有识别到文字"
    }
    FileMoves.enqueue(progress, detail: "0/\(urls.count)", island: island) {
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
        if onlyCodes {
          var codes = await OCR.barcodes(in: image)
          if codes.isEmpty, let flat = await OCR.onWhite(image) {
            codes = await OCR.barcodes(in: flat)
          }
          texts += codes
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
      let count = result.texts.count
      if onlyCodes { Log.finderMenu.info("识别二维码：\(urls.count) 张图 · \(count) 个码") }
      let text = result.texts.joined(separator: onlyCodes ? "\n" : "\n\n")
      guard !text.isEmpty else {
        let title: LocalizedStringResource =
          result.unreadable < urls.count
          ? nothing : urls.count == 1 ? "没能读这张图" : "这几张图都没能读"
        return island.show(title, tone: .warning)
      }
      Paster.write(string: text, record: true)
      let title: LocalizedStringResource =
        if onlyCodes && count > 1 {
          "已复制 \(count) 个二维码"
        } else if result.codesOnly {
          "已复制二维码"
        } else if count > 1 {
          "已复制 \(count) 张图里的文字"
        } else {
          "已复制"
        }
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
        symbol: result.codesOnly ? "qrcode" : nil,
        actions: onlyCodes ? Self.openLink(in: result.texts) : [])
    }
  }

  /// 「识别二维码」认出来的正好只有一个网址时，岛上那个「打开 <域名>」
  private static func openLink(in codes: [String]) -> [Island.Action] {
    guard let url = onlyWebLink(in: codes) else { return [] }
    return [Island.Action("打开 \(hostLabel(url))") { NSWorkspace.shared.open(url) }]
  }

  /// 码里唯一的那个网址：整个码就是一个 http / https 网址才算；几个不同的网址不知道开哪个，不给。域名里有「/」、看不见的
  /// 字符这类的不算（写成 %2F、%E2%80%AE 混进来的，按钮上看着像别家）
  static func onlyWebLink(in codes: [String]) -> URL? {
    let links = codes.compactMap { code -> URL? in
      let code = code.trimmingCharacters(in: .whitespacesAndNewlines)
      guard !code.contains(where: \.isWhitespace), let url = URL(string: code),
        ["http", "https"].contains(url.scheme?.lowercased()),
        url.host(percentEncoded: false)?.wholeMatch(of: /[A-Za-z0-9._:\-]+/) != nil
      else { return nil }
      return url
    }
    return Set(links).count == 1 ? links.first : nil
  }

  /// 按钮上的域名：国际化域名写成 xn-- 那种（认得出长得像的假域名；percentEncoded 给 true 得到的是 %E4…，不是它）；
  /// 太长时留后半截——真正是谁家的在最后面
  static func hostLabel(_ url: URL) -> String {
    let host = url.host(percentEncoded: false) ?? ""
    return host.count > 30 ? "…" + host.suffix(29) : host
  }

  /// 访达右键「拷贝图中文字」「识别二维码」一次最多认几张（一张 0.2–0.5 s，再多就让人分几次）
  private static let maxImageFiles = 50
}
