// 按住说话（转文字插件，2026-12-19 拍板页「全部按推荐」V1–V4，PLAN §10「按住说话」）：单独按住右边的 ⌘（能换）说话，松开就把
// 识别出的字粘进光标所在的输入框。和转文字一样只在 macOS 26 起有（识别器是 SpeechAnalyzer）；插件添加着、开关开着（默认关）才起。
// - 认键：修饰键走全局 + 本地的 flagsChanged 监听（同 App 快捷键的按住、连按两下：只听不拦，要辅助功能授权），交给
//   HoldToTalkGesture 分左右；录的组合走 HotKeyCenter.holdKey（Carbon 热键的按下 / 松开）。按着时另挂一个全局监听看按键、点按
//   （有就是组合键：作废、不出字、不打扰）；松开时再用 HotKeyCenter.quiet 补一遍被别的全局快捷键吃掉、监听收不到的键（录的组合
//   不补：按住时它自己的重复按下也算按键）。松开的事件漏了（换监听的那一下松开的）由看门狗兜：按着时每 0.25 s 看那个键还按不按着。
// - 什么时候不响应：Kitty 在忙（状态屏、录快捷键、截图框选）、前台 App 在「按 App 停用快捷键」里停了全部——都不出声；正在录屏 /
//   录音（录屏录音互斥那条：麦克风已经在录，岛上说先停止这一段）、安全输入开着（密码框：按键不经过全局监听，分不清按没按别的键）、
//   没有麦克风授权、语言模型没装——不开麦，按得够久、没按成组合键时松开那一刻岛上说为什么。
// - 开麦（V4）：按下那一刻开（MicrophoneCapture 只听不写文件：和录音同一个采集会话、同一个麦克风选单），松开或作废立刻关；
//   按得太短 / 作废的那段丢掉。识别器（LiveTranscriber，边录边转那一个，只开麦克风一路）同时开，开起来之前的样本在它的流里攒着、
//   不丢；语言模型用完让系统留一会儿（lingering），开着时先登记好语言（prepare）。
//   ponytail: 按下到真正开始收音之间丢的那一点开头没在开发机上量（不开用户的麦克风）：每次在日志里记「按下到第一块声音 N ms」
//   （第一块样本的时刻减按下的时刻，都是开机以来的主机时钟；类别 transcribe），手测时看。录音第 0 批量过 AVAudioRecorder 冷启动
//   41 ms，蓝牙耳机切通话模式会久得多；要一点不丢只能常开麦预录（拍板 V4 没选）。
// - 岛上（V3）：按够 0.3 秒才出「正在听…」，详情是实时的字（只露最后十几个字）；它不缩进耳朵（Island.Content.keepsOpen）。
//   松开后「正在出字…」等识别收尾，开着「让大模型改错字」就先改一遍（10 秒没回、出错都粘原文，岛上说一声），再粘、收岛。
// - 粘（V3）：同片段展开——先存下剪贴板，写进去（记进剪贴板历史，Paster.write(string:record: true)，找得回来），⌘V，300 ms 后
//   剪贴板没被别人动过就放回原来的；光标在本 App 自己的输入框里时直接粘进去（Paster.pasteTarget）；没有辅助功能授权时留在剪贴板
//   里、岛上说（mac-overlay-panel §5）。
// - App 快捷键默认也认按住 ⌘（不分左右）：按住说话正按着时它不弹（AppDelegate 给它的 isSuppressed 看 isHolding）。

import AVFoundation
import AppKit
import Carbon.HIToolbox
import OSLog
import Observation

final class HoldToTalk {
  static let symbol = "mic.fill"
  /// 岛上那几条（进行中的按标题认：progress、dismiss(ifShowing:)）
  static let listening: LocalizedStringResource = "正在听…"
  static let finishing: LocalizedStringResource = "正在出字…"
  static let correcting: LocalizedStringResource = "正在改错字…"
  /// 大模型改错字最多等多久，过了粘原文
  static let correctionTimeout: Duration = .seconds(10)

  var island: Island?
  var hotKeys: HotKeyCenter?
  /// 翻译服务列表（改错字用第一个启用的大模型，同转文字的纠错）
  var translateServices: () -> [TranslateService] = { [] }
  /// Kitty 此刻在忙（状态屏、录快捷键、截图框选）：不响应、不出声
  var isBusy: () -> Bool = { false }
  /// 正在录屏 / 录音时岛上的标题（nil = 没在录）
  var recording: () -> String? = { nil }
  /// 「帮我关掉」被留着的安全输入（AppDelegate.releaseSecureInput）
  var releaseSecureInput: (HotKeyCenter.SecureInputBlock) -> Void = { _ in }

  /// 起着：插件添加着、开关开着、这台 Mac 支持
  private(set) var isRunning = false
  /// 正按着那个键（App 快捷键看它：按住说话按着时不弹）
  var isHolding: Bool { gesture.since != nil }
  private var key = HoldToTalkKey.rightCommand
  private var gesture = HoldToTalkGesture()
  private var flagsMonitors: [Any] = []
  /// 按着时看按键、点按（有就作废）
  private var breakMonitor: Any?
  /// 系统改辅助功能名单时重挂监听（没授权时挂上的全局监听收不到东西）
  private var trustObserver: DistributedObserver?
  /// 正按着的那一次
  private var take: Take?
  /// 登记过的语言（Locale.identifier）：换了语言再登记一次
  private var prepared: String?
  /// 借用剪贴板之前存下的原内容、写进去后的 changeCount、等着还原的那一下（同片段展开）
  private var pendingRestore: (items: [NSPasteboardItem], written: Int, task: Task<Void, Never>)?

  /// 按着那个键的一次
  private final class Take {
    /// 按下的时刻（开机以来的秒数）
    let since: TimeInterval
    /// 这次出不了字的原因（有它就没开麦，松开时岛上说）
    var problem: Problem?
    var capture: MicrophoneCapture?
    /// LiveTranscriber（macOS 26 的类型，存成 AnyObject：存储属性不能按系统版本标，同 LiveCaptions）
    var live: AnyObject?
    /// 开识别的那一步：松开时先等它，不然 finish 拿不到分析器
    var starting: Task<Void, Never>?
    /// 0.3 秒出岛、看门狗
    var watch: Task<Void, Never>?
    /// 第一块样本的时刻（日志里记按下到它多久）
    var firstSample: AsyncStream<Double>.Continuation?
    /// 「正在听…」出来了
    var islandShown = false
    /// 原因已经在岛上说过了（开识别没成、岛正出着时当场说）
    var reported = false

    init(since: TimeInterval) { self.since = since }

    /// 关麦（松开、作废时立刻）
    func closeMicrophone() {
      capture?.stop()
      capture = nil
      firstSample?.finish()
      firstSample = nil
    }
  }

  private enum Problem {
    /// 正在录屏 / 录音（标题）
    case recording(String)
    case secureInput
    case microphone
    /// 识别器开不起来（原因）
    case failed(String)
  }

  // MARK: - 存的键

  /// 存的组合（录的那个；没录、存的用不了是 nil）
  static func storedShortcut(_ defaults: UserDefaults = .standard) -> HotKey? {
    shortcut(from: defaults.string(forKey: Prefs.holdToTalkShortcut))
  }

  /// 偏好里那段 JSON → 组合（纯函数，配单测）：导入的文件写什么都可能，能当全局热键的才收
  static func shortcut(from text: String?) -> HotKey? {
    guard let data = text?.data(using: .utf8), !data.isEmpty,
      let key = try? JSONDecoder().decode(HotKey.self, from: data),
      key.isUsable, key.doubleTap == nil
    else { return nil }
    return key
  }

  static func setShortcut(_ key: HotKey?, _ defaults: UserDefaults = .standard) {
    let text = key.flatMap { try? JSONEncoder().encode($0) }.flatMap {
      String(data: $0, encoding: .utf8)
    }
    defaults.set(text ?? "", forKey: Prefs.holdToTalkShortcut)
  }

  /// 按住说话此刻占着的组合（别的录制框查重：按的是录的组合时才算）
  static func claimedShortcut(_ defaults: UserDefaults = .standard) -> HotKey? {
    HoldToTalkKey.stored(defaults.object(forKey: Prefs.holdToTalkKey)) == .shortcut
      ? storedShortcut(defaults) : nil
  }

  /// 速查表那一行的键：「右 ⌘」这样，录的组合写组合本身（没录写「设好的组合」）
  static var currentKeyLabel: String {
    let defaults = UserDefaults.standard
    let key = HoldToTalkKey.stored(defaults.object(forKey: Prefs.holdToTalkKey))
    guard key == .shortcut else { return key.title }
    return storedShortcut(defaults)?.display ?? String(localized: "设好的组合")
  }

  /// 该不该起：插件添加着、这台 Mac 支持、开关开着
  static func wanted(_ defaults: UserDefaults = .standard) -> Bool {
    Feature.transcribe.isOn && Transcriber.isAvailable && defaults.bool(forKey: Prefs.holdToTalk)
  }

  // MARK: - 起停

  /// 照偏好起停（启动时、偏好一变就调）：没变不动
  func apply() {
    let defaults = UserDefaults.standard
    let wanted = Self.wanted(defaults)
    let key = HoldToTalkKey.stored(defaults.object(forKey: Prefs.holdToTalkKey))
    // 录的组合交给热键中心（换了才重新注册）
    let shortcut = wanted && key == .shortcut ? Self.storedShortcut(defaults) : nil
    if hotKeys?.holdKey?.hotKey != shortcut {
      hotKeys?.holdKey = shortcut.map { combo in
        HotKeyCenter.HoldKey(
          hotKey: combo,
          pressed: { [weak self] in self?.shortcutChanged(pressed: true, at: $0) },
          released: { [weak self] in self?.shortcutChanged(pressed: false, at: $0) })
      }
    }
    if wanted != isRunning || key != self.key {
      cancelTake()
      gesture = HoldToTalkGesture()
      self.key = key
      isRunning = wanted
      watchFlags(wanted && key != .shortcut)
      watchTrust(wanted)
      Log.transcribe.info("按住说话：\(wanted ? "开始看 \(key.rawValue)" : "停了")")
    }
    if wanted { prepare() }
  }

  /// 系统改辅助功能名单时重挂监听（等一下再读，立刻读可能还是旧的；同 App 快捷键）
  private func watchTrust(_ needed: Bool) {
    guard needed != (trustObserver != nil) else { return }
    trustObserver =
      needed
      ? DistributedObserver(Notification.Name("com.apple.accessibility.api")) { [weak self] in
        Task { @MainActor [weak self] in
          try? await Task.sleep(for: .milliseconds(500))
          guard let self, isRunning, key != .shortcut else { return }
          watchFlags(true)
        }
      } : nil
  }

  private func watchFlags(_ on: Bool) {
    flagsMonitors.forEach(NSEvent.removeMonitor)
    flagsMonitors = []
    guard on else { return }
    let global = NSEvent.addGlobalMonitorForEvents(matching: .flagsChanged) { [weak self] event in
      MainActor.assumeIsolated { self?.flagsChanged(event) }
    }
    // 本地那份：在本 App 的面板、设置窗里按 / 松开的也认（不然状态机漏掉一次松开）
    let local = NSEvent.addLocalMonitorForEvents(matching: .flagsChanged) { [weak self] event in
      MainActor.assumeIsolated { self?.flagsChanged(event) }
      return event
    }
    flagsMonitors = [global, local].compactMap { $0 }
  }

  /// 先把语言登记好（只登记、不下载；没装的这里什么都不做，按的时候再说），按下时少等一步
  private func prepare() {
    guard #available(macOS 26, *) else { return }
    let preferred = TranscribeCenter.defaultLocale()
    guard prepared != preferred.identifier else { return }
    prepared = preferred.identifier
    Task {
      guard let locale = await Transcriber.locale(for: preferred), await Transcriber.isReady(locale)
      else { return }
      try? await Transcriber.install(locale)
    }
  }

  // MARK: - 认键

  private func flagsChanged(_ event: NSEvent) {
    guard isRunning, key != .shortcut else { return }
    handle(gesture.flagsChanged(event.modifierFlags.rawValue, at: event.timestamp, key: key))
  }

  private func shortcutChanged(pressed: Bool, at time: TimeInterval) {
    guard isRunning, key == .shortcut else { return }
    handle(gesture.shortcut(pressed: pressed, at: time))
  }

  private func handle(_ event: HoldToTalkGesture.Event?) {
    switch event {
    case .began(let since): began(since)
    case .finished: finished()
    case .cancelled: cancelTake()
    case nil: break
    }
  }

  /// 按着时看按键、点按：有就是组合键，作废（被别的全局快捷键吃掉的键这里收不到，松开时 quiet 补）
  private func watchBreaks() {
    unwatchBreaks()
    breakMonitor = NSEvent.addGlobalMonitorForEvents(
      matching: [.keyDown, .leftMouseDown, .rightMouseDown, .otherMouseDown]
    ) { [weak self] _ in
      MainActor.assumeIsolated {
        guard let self else { return }
        self.handle(self.gesture.interrupted())
      }
    }
  }

  private func unwatchBreaks() {
    if let breakMonitor { NSEvent.removeMonitor(breakMonitor) }
    breakMonitor = nil
  }

  /// 那个键此刻还按着没有（看门狗）：修饰键看此刻的修饰键状态，录的组合看它的键
  private var keyIsDown: Bool {
    if let flag = key.flag { return NSEvent.modifierFlags.contains(flag) }
    guard let combo = hotKeys?.holdKey?.hotKey else { return false }
    return CGEventSource.keyState(.combinedSessionState, key: CGKeyCode(combo.keyCode))
  }

  // MARK: - 一次

  private func began(_ since: TimeInterval) {
    cancelTake()
    let front = NSWorkspace.shared.frontmostApplication?.bundleIdentifier
    guard !isBusy(), HotKeyBlock.rule(for: front, in: HotKeyBlock.stored)?.blocksCommands != true
    else { return }
    let take = Take(since: since)
    self.take = take
    watchBreaks()
    take.watch = Task { [weak self] in await self?.watch(take) }
    if let title = recording() {
      take.problem = .recording(title)
    } else if IsSecureEventInputEnabled() {
      take.problem = .secureInput
    } else if Permissions.microphoneStatus != .authorized {
      take.problem = .microphone
    } else {
      open(take)
    }
  }

  /// 开麦、开识别（按下那一刻）
  private func open(_ take: Take) {
    guard #available(macOS 26, *) else { return }
    guard let device = ScreenRecorder.microphoneInUse(.standard).device else {
      take.problem = .failed(String(localized: "找不到麦克风"))
      return
    }
    let live = LiveTranscriber(sources: [.microphone], lingers: true)
    let base = live.hooks.listen
    let (first, feed) = AsyncStream<Double>.makeStream(bufferingPolicy: .bufferingNewest(1))
    let listen: @Sendable (CMSampleBuffer, Bool) -> Void = { buffer, microphone in
      let time = buffer.presentationTimeStamp
      if time.isNumeric { feed.yield(time.seconds) }
      base(buffer, microphone)
    }
    let capture = MicrophoneCapture(device: device, listen: listen) { _ in }
    guard capture.start(writingTo: nil) else {
      feed.finish()
      take.problem = .failed(String(localized: "麦克风打不开"))
      return
    }
    take.capture = capture
    take.live = live
    take.firstSample = feed
    let since = take.since
    Task {
      for await time in first {
        Log.transcribe.info("按住说话：按下到第一块声音 \(Int((time - since) * 1000)) ms")
        break
      }
    }
    take.starting = Task { [weak self, weak take] in
      do {
        try await live.start(locale: TranscribeCenter.defaultLocale())
      } catch {
        let failure = error as? Transcriber.Failure ?? .failed(error.localizedDescription)
        self?.startFailed(take, reason: LiveCaptions.reason(failure))
      }
    }
    follow(live, take: take)
  }

  /// 开识别没成（语言模型没装……）：关麦；「正在听…」已经出着就当场说，不然松开时说
  private func startFailed(_ take: Take?, reason: String) {
    guard let take else { return }
    take.closeMicrophone()
    if #available(macOS 26, *), let live = take.live as? LiveTranscriber { live.cancel() }
    take.problem = .failed(reason)
    guard take === self.take, take.islandShown else { return }
    take.reported = true
    report(.failed(reason))
  }

  /// 按够 0.3 秒出「正在听…」（有原因的不出，松开时说）；之后每 0.25 s 看那个键还按不按着，松开的事件漏了就当松开
  private func watch(_ take: Take) async {
    let due = take.since + HoldToTalkGesture.minHold - ProcessInfo.processInfo.systemUptime
    if due > 0 { try? await Task.sleep(for: .seconds(due)) }
    guard !Task.isCancelled, take === self.take else { return }
    if take.problem == nil {
      take.islandShown = true
      var content = Island.Content(
        title: Self.listening, detail: liveText(take).map { "\($0)" }, tone: .progress,
        symbol: Self.symbol, leading: .tone)
      content.keepsOpen = true
      island?.show(content)
    }
    while !Task.isCancelled, take === self.take {
      try? await Task.sleep(for: .milliseconds(250))
      guard !Task.isCancelled, take === self.take, !keyIsDown else { continue }
      Log.transcribe.info("按住说话：没收到松开，按松开算")
      let now = ProcessInfo.processInfo.systemUptime
      handle(
        key == .shortcut
          ? gesture.shortcut(pressed: false, at: now) : gesture.flagsChanged(0, at: now, key: key))
    }
  }

  /// 实时的字（定稿 + 草稿，只露尾巴）；还没有字是 nil
  private func liveText(_ take: Take) -> String? {
    guard #available(macOS 26, *), let live = take.live as? LiveTranscriber else { return nil }
    let text = HoldToTalkGesture.join(
      live.finals.map(\.text) + [live.drafts[.microphone] ?? ""])
    return text.isEmpty ? nil : HoldToTalkGesture.tail(text)
  }

  /// 识别出字了：岛上那一行跟着换（不重新出场、不播报）
  @available(macOS 26, *)
  private func follow(_ live: LiveTranscriber, take: Take) {
    withObservationTracking {
      _ = live.finals
      _ = live.drafts
    } onChange: { [weak self, weak take] in
      Task { @MainActor [weak self, weak take] in
        guard let self, let take, take === self.take else { return }
        if take.islandShown, let text = liveText(take) {
          island?.progress(Self.listening, detail: "\(text)")
        }
        follow(live, take: take)
      }
    }
  }

  /// 作废（按得太短、按成了组合键、关掉了）：关麦、停识别、收岛，什么都不出
  private func cancelTake() {
    unwatchBreaks()
    guard let take else { return }
    self.take = nil
    take.watch?.cancel()
    take.closeMicrophone()
    take.starting?.cancel()
    if #available(macOS 26, *), let live = take.live as? LiveTranscriber { live.cancel() }
    if take.islandShown, !take.reported { island?.dismiss(ifShowing: Self.listening) }
  }

  /// 按够了、松开了：关麦；没按成组合键就出字
  private func finished() {
    unwatchBreaks()
    guard let take else { return }
    // 被别的全局快捷键吃掉的键（监听收不到）再看一遍；录的组合不看（按住时它自己的重复按下也算按键）
    let clean =
      key == .shortcut
      || HotKeyCenter.quiet(since: take.since, now: ProcessInfo.processInfo.systemUptime)
    guard clean, take.problem == nil else {
      let problem = take.problem
      cancelTake()
      if clean, let problem, !take.reported { report(problem) }
      return
    }
    self.take = nil
    take.watch?.cancel()
    take.closeMicrophone()
    Task { await deliver(take) }
  }

  /// 等识别收尾 → 改错字（开着的话）→ 粘
  private func deliver(_ take: Take) async {
    guard #available(macOS 26, *), let live = take.live as? LiveTranscriber else { return }
    if take.islandShown {
      island?.show(
        Self.finishing, detail: liveText(take).map { "\($0)" }, tone: .progress,
        symbol: Self.symbol)
    }
    await take.starting?.value
    // 松开之后才知道开识别没成
    if case .failed(let reason) = take.problem {
      if !take.reported { report(.failed(reason)) }
      return
    }
    let heard = HoldToTalkGesture.join(await live.finish().map(\.text))
    guard isRunning else { return }
    guard !heard.isEmpty else {
      island?.show("没听清", detail: "按住键说话，说完再松开", tone: .info, symbol: Self.symbol)
      return
    }
    var text = heard
    var failure: String?
    if UserDefaults.standard.bool(forKey: Prefs.transcribeLiveCorrect) {
      island?.show(
        Self.correcting, detail: "\(HoldToTalkGesture.tail(heard))", tone: .progress,
        symbol: Self.symbol)
      (text, failure) = await corrected(heard)
      guard isRunning else { return }
    }
    paste(text)
    if let failure {
      island?.show("没能改错字，粘的是原文", detail: "\(failure)", tone: .warning, symbol: Self.symbol)
    } else {
      island?.dismiss(ifShowing: Self.finishing)
      island?.dismiss(ifShowing: Self.correcting)
    }
  }

  /// 交给大模型改一遍（同转文字的纠错：一段一行、只认改得不多的）。返回改好的（没改、不收时是原文）和出错的原因
  private func corrected(_ text: String) async -> (String, String?) {
    let defaults = UserDefaults.standard
    let service = TranscriptAI.services(translateServices())[0]
    let glossary = TranscriptAI.glossary(defaults.string(forKey: Prefs.transcribeGlossary) ?? "")
    let request = Task { () throws -> String in
      var reply = ""
      for try await chunk in TranscriptAI.chat(
        system: TranscriptAI.correctionPrompt(glossary: glossary),
        conversation: [["role": "user", "content": TranscriptAI.correctionInput([text])]],
        service: service)
      {
        reply = chunk
      }
      return reply
    }
    let timeout = Task {
      try? await Task.sleep(for: Self.correctionTimeout)
      request.cancel()
    }
    defer { timeout.cancel() }
    do {
      let reply = try await request.value
      guard let fixed = TranscriptAI.corrections(reply, count: 1)[0],
        TranscriptAI.accepts(text, fixed)
      else { return (text, nil) }
      return (fixed, nil)
    } catch {
      Log.transcribe.error("按住说话：改错字没成：\(Log.reason(error))")
      return (
        text,
        request.isCancelled ? String(localized: "大模型 10 秒没回") : error.localizedDescription
      )
    }
  }

  /// 粘进光标所在的地方（同片段展开的借剪贴板）
  private func paste(_ text: String) {
    // 光标在本 App 自己的输入框里（便签、启动器、设置）：直接粘进去，不发合成按键
    if let view = Paster.pasteTarget(in: NSApp.keyWindow) {
      Paster.paste(into: view) { Paster.write(string: text, record: true) }
      return
    }
    guard Permissions.isAccessibilityTrusted else {
      Paster.write(string: text, record: true)
      island?.show(
        "已复制到剪贴板", detail: "授权辅助功能后才能直接粘贴", tone: .warning,
        actions: [.settings(for: .accessibility)])
      return
    }
    // 300 ms 里又粘一次、剪贴板还是上一次写的：用头一次存下的那份
    let reusing = pendingRestore.flatMap {
      NSPasteboard.general.changeCount == $0.written ? $0.items : nil
    }
    let original = reusing ?? Paster.snapshot()
    pendingRestore?.task.cancel()
    pendingRestore = nil
    Paster.write(string: text, record: true)
    let written = NSPasteboard.general.changeCount
    guard Paster.pasteToFrontmost() else { return }
    Log.transcribe.info(
      "按住说话：粘进 \(NSWorkspace.shared.frontmostApplication?.bundleIdentifier ?? "-")")
    let task = Task { [weak self] in
      try? await Task.sleep(for: .milliseconds(300))
      guard !Task.isCancelled else { return }
      // 这 300 ms 里有人写过剪贴板：留着他们的，不还原
      if NSPasteboard.general.changeCount == written { Paster.restore(original) }
      self?.pendingRestore = nil
    }
    pendingRestore = (original, written, task)
  }

  /// 出不了字的原因说出来
  private func report(_ problem: Problem) {
    switch problem {
    case .recording(let title):
      island?.show("\(title)", detail: "录完再按住说话", tone: .warning, symbol: Self.symbol)
    case .secureInput:
      let block = HotKeyCenter.SecureInputBlock.current()
      island?.show(
        "安全输入开着，按住说话用不了", detail: block.map { "\($0.advice)" }, tone: .warning,
        symbol: "lock.fill",
        actions: block.flatMap { block in
          SecureInputRelease.available(block)
            ? [Island.Action("帮我关掉") { [weak self] in self?.releaseSecureInput(block) }] : nil
        } ?? [])
    case .microphone:
      let undetermined = Permissions.microphoneStatus == .notDetermined
      island?.show(
        "按住说话要麦克风授权", detail: "只在按着键的时候听", tone: .warning, symbol: "mic.slash.fill",
        actions: [
          undetermined
            ? Island.Action("去授权") { Task { _ = await Permissions.requestMicrophone() } }
            : .settings(for: .microphone)
        ])
    case .failed(let reason):
      island?.show("按住说话没能出字", detail: "\(reason)", tone: .warning, symbol: Self.symbol)
    }
  }
}
