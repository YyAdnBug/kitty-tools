// 按住说话（转文字插件，2026-12-19 拍板页「全部按推荐」V1–V4，PLAN §10「按住说话」）：单独按住右边的 ⌘（能换）说话，松开就把
// 识别出的字粘进光标所在的输入框。和转文字一样只在 macOS 26 起有（识别器是 SpeechAnalyzer）；插件添加着、开关开着（默认关）才起。
// - 认键：修饰键走全局 + 本地的 flagsChanged 监听（同 App 快捷键的按住、连按两下：只听不拦，要辅助功能授权），交给
//   HoldToTalkGesture 分左右；录的组合走 HotKeyCenter.holdKey（Carbon 热键的按下 / 松开）。按着时另挂全局 + 本地监听看按键、
//   点按、滚轮（有就是组合键 / 在拖、在滚：作废、不出字、不打扰；本 App 自己发的 ⌘V 不算）；修饰键模式下开麦、出岛、之后每 0.25 s
//   和松开时再用 HotKeyCenter.quiet 补一遍被系统 / 全局热键吃掉、监听收不到的键（录的组合不补：按住时它自己的重复按下也算按键）。
//   按下时、开麦前、出岛前、松开时鼠标键都得没按着；出岛前指针挪远了（⌘ 悬停、⌘ 拖）也作废，出岛之后挪鼠标照常。
//   松开的事件漏了（换监听、热键重新注册的那一下松开的）由看门狗兜：按着时每 0.25 s 看那个键还按不按着（HotKeyCenter.heldFlags）。
// - 什么时候不响应：Kitty 在忙（状态屏、录快捷键、截图框选）、前台 App 在「按 App 停用快捷键」里停了全部——都不出声；正在录屏 /
//   录音（录屏录音互斥那条：麦克风已经在录，岛上说先停止这一段）、安全输入开着（密码框：按键不经过全局监听，分不清按没按别的键）、
//   没有麦克风授权、语言模型没装——不开麦，按得够久、没按成组合键时松开那一刻岛上说为什么。
//   睡眠、显示器睡、切走用户、锁屏：当场作废（关麦、不粘）。按住超过 maxHold：作废、岛上说一声（键卡住、忘了松开）。
// - 开麦（V4「按下才开麦」）：按下后先等 micDelay 再开（这段里按了别的键、点了鼠标、动了滚轮、按了别的修饰键就作废，麦克风根本
//   不开——右手按 ⌘C 这类组合键不碰麦克风）；开的是 MicrophoneCapture 只听不写文件（和录音同一个采集会话、同一个麦克风选单），
//   松开或作废立刻关，按得太短 / 作废的那段丢掉。识别器（LiveTranscriber，边录边转那一个，只开麦克风一路）满 0.3 秒才起
//   （之前来的样本在它的流里攒着、不丢），语言模型用完让系统留一会儿（lingering），开着时先登记好语言（prepare）。
//   ponytail: micDelay 0.12 s 是估的：组合键按 ⌘ 到按字母多在 0.1 s 以内，再长就多丢一截开头。按下到真正开始收音一共丢多少没在
//   开发机上量（不开用户的麦克风）：每次在日志里记「按下到第一块声音 N ms」（第一块样本的时刻减按下的时刻，都是开机以来的主机时钟；
//   类别 transcribe），手测时看着调；录音第 0 批量过 AVAudioRecorder 冷启动 41 ms，蓝牙耳机切通话模式会久得多。要一点不丢只能
//   常开麦预录（拍板 V4 没选）。开 / 关会话（startRunning / stopRunning）在主线程上等，同 MicrophoneCapture 文件头的 ponytail：
//   AirPods 这类切通话模式慢的会卡一下，真卡得明显再挪到它自己的串行队列上。
// - 岛上（V3）：按够 0.3 秒才出「正在听…」，详情是实时的字（只露最后十几个字）；它不缩进耳朵（Island.Content.keepsOpen）。
//   松开后「正在出字…」等识别收尾，开着「让大模型改错字」就先改一遍（10 秒没回、出错都粘原文，岛上说一声），再粘、收岛。
// - 粘（V3）：松开那一刻记下往哪粘（前台 App、本 App 当 key 的那扇窗口），粘之前对不上（中途切走了）就只复制、岛上说回去 ⌘V；
//   输入法正在组字时同样只复制。粘法同片段展开——先存下剪贴板，写进去（记进剪贴板历史，Paster.write(string:record: true)，
//   找得回来），⌘V，1 秒后剪贴板没被别人动过就放回原来的；光标在本 App 自己的输入框里时直接粘进去、当场放回原来的剪贴板
//   （Paster.pasteTarget）；没有辅助功能授权时留在剪贴板里、岛上说（mac-overlay-panel §5）。
// - App 快捷键默认也认按住 ⌘（不分左右）：按住说话正按着时它不弹（AppDelegate 给它的 isSuppressed 看 isHolding）。
// - 碰系统的几样（开麦、读按键和指针、往哪粘、粘）是可以换掉的闭包：单测换成假的，锁住「作废的不粘、每条路都关麦」（HoldToTalkTests）。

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
  /// 按下后等这么久才开麦（见文件头 ponytail）
  static let micDelay: TimeInterval = 0.12
  /// 按住最长多久：过了作废、岛上说。ponytail: 90 s 是拍的，一口气说一分半钟的人少；要长段口述用边录边转
  static let maxHold: TimeInterval = 90

  var island: Island?
  var hotKeys: HotKeyCenter?
  /// 翻译服务列表（改错字用第一个启用的大模型，同转文字的纠错）
  var translateServices: () -> [TranslateService] = { [] }
  /// 此刻不响应、不出声（AppDelegate 给：状态屏、录快捷键、截图框选、前台 App 停用了全部快捷键）
  var isBusy: () -> Bool = { false }
  /// 正在录屏 / 录音时岛上的标题（nil = 没在录）
  var recording: () -> String? = { nil }
  /// 「帮我关掉」被留着的安全输入（AppDelegate.releaseSecureInput）
  var releaseSecureInput: (HotKeyCenter.SecureInputBlock) -> Void = { _ in }

  // 碰系统的几样（单测换成假的）
  /// 开麦和识别（按下 micDelay 后）；nil = 麦克风打不开。第一个参数是按下的时刻（日志用），第二个是「字变了」
  var open: (TimeInterval, @escaping @MainActor @Sendable () -> Void) -> Listening? = {
    since, onText in
    HoldToTalk.openMicrophone(since: since, onText: onText)
  }
  /// 从这一刻（开机以来的秒数）起没按过键盘、鼠标键、滚轮（本 App 自己发的键不算）。第二个参数：触控板的惯性还在滚，滚轮不看
  var quiet: (TimeInterval, Bool) -> Bool = { since, coasting in
    HotKeyCenter.quiet(
      since: since, now: ProcessInfo.processInfo.systemUptime,
      types: HoldToTalk.breaking.filter { !coasting || $0 != .scrollWheel }, ignoringOwnKeys: true)
  }
  /// 此刻按着的修饰键（带分左右的设备位）：看门狗
  var heldFlags: () -> UInt = { HotKeyCenter.heldFlags }
  /// 指针在哪、按着几个鼠标键
  var pointer: () -> (location: NSPoint, buttons: Int) = {
    (NSEvent.mouseLocation, NSEvent.pressedMouseButtons)
  }
  /// 开不了麦的原因（安全输入、没麦克风授权；录屏录音另看 recording）
  var blocker: () -> Problem? = {
    if IsSecureEventInputEnabled() { return .secureInput }
    return Permissions.microphoneStatus == .authorized ? nil : .microphone
  }
  /// 往哪粘：前台 App 和本 App 当 key 的窗口
  var target: () -> PasteTarget = {
    PasteTarget(
      app: NSWorkspace.shared.frontmostApplication?.processIdentifier,
      window: NSApp.keyWindow?.windowNumber)
  }
  /// 按住最长多久（maxHold；单测在忙的机器上跑，主线程排队久，给得长）
  var holdLimit = HoldToTalk.maxHold
  /// 开着「说完让大模型改错字」
  var correctsErrors: () -> Bool = {
    UserDefaults.standard.bool(forKey: Prefs.transcribeLiveCorrect)
  }
  /// 单测接住要粘的字（第二个参数：还是松开时那个地方）；nil = 真的粘
  var pasteHook: ((String, Bool) -> Void)?

  /// 起着：插件添加着、开关开着、这台 Mac 支持
  private(set) var isRunning = false
  /// 正按着那个键（App 快捷键看它：按住说话按着时不弹）
  var isHolding: Bool { gesture.since != nil }
  private var key = HoldToTalkKey.rightCommand
  private var gesture = HoldToTalkGesture()
  private var flagsMonitors: [Any] = []
  /// 按着时看按键、点按、滚轮（有就作废）：全局一个、本地一个
  private var breakMonitors: [Any] = []
  /// 挂真的事件监听（apply 起的才挂；单测直接 run，不挂——不然用户此刻真按的键会把测试里的那一段作废）
  private var watchesEvents = false
  /// 系统改辅助功能名单时重挂监听（没授权时挂上的全局监听收不到东西）
  private var trustObserver: DistributedObserver?
  /// 睡眠、显示器睡、切走用户、锁屏
  private var interruptions: [(NotificationCenter, Any)] = []
  /// 正按着的那一次
  private var take: Take?
  /// 岛归哪一句：最后出「正在听…」的那一次，到它粘完为止。上一句还没出完字时，它进行中的、「没听清」不再出岛（不然把这一句的
  /// 实时字盖掉），要紧的（字在哪）放进 waiting、等这一句收尾再出（对标排查 dictation-A6）
  private var front: Take?
  private var waiting: (() -> Void)?
  /// 上一句的出字：粘要按说的先后来，改错字慢的那句先说也先粘（对标排查 recording-A6）
  private var delivering: Task<Void, Never>?
  /// 登记过的语言（Locale.identifier）：换了语言再登记一次
  private var prepared: String?

  /// 作废那一下看哪几种事件（按键、鼠标键、滚轮）
  static let breaking: [CGEventType] = [
    .keyDown, .leftMouseDown, .rightMouseDown, .otherMouseDown, .scrollWheel,
  ]

  /// 开着的麦克风和识别（真的是 MicrophoneCapture + LiveTranscriber，openMicrophone；单测换成假的）
  struct Listening {
    /// 关麦（松开、作废时立刻）
    var close: () -> Void
    /// 开识别（满 0.3 秒时）：开不起来抛 Transcriber.Failure
    var start: () async throws -> Void
    /// 收尾：送进去的都定稿，交回识别出的几段
    var finish: () async -> [String]
    /// 放弃：不等定稿
    var cancel: () -> Void
    /// 此刻的字（定稿 + 草稿，拼好的）
    var text: () -> String
    /// 来过声音没有（蓝牙耳机切到通话模式要一两秒，松开得早一块都还没来）
    var hasSound: () -> Bool = { true }
    /// 收尾之后：识别中途断了的原因（字可能不全）
    var failure: () -> String? = { nil }
  }

  /// 往哪粘：松开时记下，粘之前再看一遍
  struct PasteTarget: Equatable {
    var app: pid_t?
    var window: Int?
  }

  enum Problem: Equatable {
    /// 正在录屏 / 录音（标题）
    case recording(String)
    case secureInput
    case microphone
    /// 麦克风、识别器开不起来（原因）
    case failed(String)
  }

  /// 按着那个键的一次
  private final class Take {
    /// 按下的时刻（开机以来的秒数）
    let since: TimeInterval
    /// 按下时指针在哪（出岛前挪远了 = 在 ⌘ 悬停 / 拖，作废）
    let mouse: NSPoint
    /// 这次出不了字的原因（有它就不开麦，松开时岛上说）
    var problem: Problem?
    var listening: Listening?
    /// 开识别的那一步：松开时先等它，不然收尾拿不到分析器
    var starting: Task<Void, Never>?
    /// 开麦、出岛、看门狗
    var watch: Task<Void, Never>?
    /// 「正在听…」出来了
    var islandShown = false
    /// 原因已经在岛上说过了（开识别没成、岛正出着时当场说）
    var reported = false
    /// 按着时收到过触控板的惯性滚动（手指早离开了）
    var coasting = false
    private var closed = false

    init(since: TimeInterval, mouse: NSPoint) {
      self.since = since
      self.mouse = mouse
    }

    /// 关麦（松开、作废时立刻；只关一次）
    func closeMicrophone() {
      guard let listening, !closed else { return }
      closed = true
      listening.close()
    }
  }

  // MARK: - 存的键

  /// 存的组合（录的那个；没录、存的用不了是 nil）
  static func storedShortcut(_ defaults: UserDefaults = .standard) -> HotKey? {
    shortcut(from: defaults.string(forKey: Prefs.holdToTalkShortcut))
  }

  /// 偏好里那段 JSON → 组合（纯函数，配单测）：导入的文件写什么都可能，能当全局热键的才收（系统切 App 的 ⌘Tab 也不收）
  static func shortcut(from text: String?) -> HotKey? {
    guard let data = text?.data(using: .utf8), !data.isEmpty,
      let key = try? JSONDecoder().decode(HotKey.self, from: data),
      key.isUsable, key.doubleTap == nil, !key.isSystemSwitcherKey
    else { return nil }
    return key
  }

  static func setShortcut(_ key: HotKey?, _ defaults: UserDefaults = .standard) {
    let text = key.flatMap { try? JSONEncoder().encode($0) }.flatMap {
      String(data: $0, encoding: .utf8)
    }
    defaults.set(text ?? "", forKey: Prefs.holdToTalkShortcut)
  }

  /// 按住说话此刻占着的组合（别的录制框查重：开着、按的是录的组合时才算）
  static func claimedShortcut(_ defaults: UserDefaults = .standard) -> HotKey? {
    wanted(defaults)
      && HoldToTalkKey.stored(defaults.object(forKey: Prefs.holdToTalkKey)) == .shortcut
      ? storedShortcut(defaults) : nil
  }

  /// 速查表那一行的键：「右边的 ⌘」这样，录的组合写组合本身（没录写「设好的组合」）
  static func currentKeyLabel(_ defaults: UserDefaults = .standard) -> String {
    let key = HoldToTalkKey.stored(defaults.object(forKey: Prefs.holdToTalkKey))
    guard key == .shortcut else { return key.title }
    return storedShortcut(defaults)?.display ?? String(localized: "设好的组合")
  }

  /// 该不该起：插件添加着、这台 Mac 支持、开关开着（都从 defaults 读，单测给临时的域）
  static func wanted(_ defaults: UserDefaults = .standard) -> Bool {
    Feature.transcribe.isAvailable && Transcriber.isAvailable
      && (defaults.object(forKey: Feature.transcribe.prefsKey) as? Bool
        ?? Feature.transcribe.defaultOn)
      && defaults.bool(forKey: Prefs.holdToTalk)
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
      run(wanted ? key : nil)
      watchesEvents = wanted
      watchFlags(wanted && key != .shortcut)
      watchTrust(wanted)
      watchInterruptions(wanted)
      Log.transcribe.info("按住说话：\(wanted ? "开始看 \(key.rawValue)" : "停了")")
    }
    if wanted { prepare() }
  }

  /// 换成看这个键（nil = 停）：手上的这一次作废。不挂监听（apply 挂；单测直接调它）
  func run(_ key: HoldToTalkKey?) {
    cancelTake()
    gesture = HoldToTalkGesture()
    if let key { self.key = key }
    isRunning = key != nil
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
      MainActor.assumeIsolated {
        self?.flagsChanged(event.modifierFlags.rawValue, at: event.timestamp)
      }
    }
    // 本地那份：在本 App 的面板、设置窗里按 / 松开的也认（不然状态机漏掉一次松开）
    let local = NSEvent.addLocalMonitorForEvents(matching: .flagsChanged) { [weak self] event in
      MainActor.assumeIsolated {
        self?.flagsChanged(event.modifierFlags.rawValue, at: event.timestamp)
      }
      return event
    }
    flagsMonitors = [global, local].compactMap { $0 }
  }

  /// 睡眠、显示器睡、切走用户、锁屏：手上的这一次当场作废（照录屏的 observeInterruptions；锁屏是分布式通知，要立即送达）
  private func watchInterruptions(_ on: Bool) {
    for (center, token) in interruptions { center.removeObserver(token) }
    interruptions = []
    guard on else { return }
    let workspace = NSWorkspace.shared.notificationCenter
    for name in [
      NSWorkspace.willSleepNotification, NSWorkspace.screensDidSleepNotification,
      NSWorkspace.sessionDidResignActiveNotification,
    ] {
      let token = workspace.addObserver(forName: name, object: nil, queue: .main) { [weak self] _ in
        MainActor.assumeIsolated {
          Log.transcribe.info("按住说话：睡眠或切走了用户")
          self?.interrupted()
        }
      }
      interruptions.append((workspace, token))
    }
    let locked = DistributedObserver(.init("com.apple.screenIsLocked")) { [weak self] in
      Log.transcribe.info("按住说话：锁屏了")
      self?.interrupted()
    }
    interruptions.append((DistributedNotificationCenter.default(), locked))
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

  /// 修饰键变了一次（raw：带分左右的设备位，NSEvent.modifierFlags.rawValue）
  func flagsChanged(_ raw: UInt, at time: TimeInterval) {
    guard isRunning, key != .shortcut else { return }
    handle(gesture.flagsChanged(raw, at: time, key: key))
  }

  private func shortcutChanged(pressed: Bool, at time: TimeInterval) {
    guard isRunning, key == .shortcut else { return }
    handle(gesture.shortcut(pressed: pressed, at: time))
  }

  /// 按着时按了别的键、点了鼠标、动了滚轮：这一次作废
  func brokeIn() {
    handle(gesture.interrupted())
  }

  /// 睡眠、锁屏、切走用户：这一次作废（关麦、不粘）
  func interrupted() {
    guard take != nil else { return }
    Log.transcribe.info("按住说话：这一段不要了")
    brokeIn()
  }

  private func handle(_ event: HoldToTalkGesture.Event?) {
    switch event {
    case .began(let since): began(since)
    case .finished: finished()
    case .cancelled: cancelTake()
    case nil: break
    }
  }

  /// 按着时看按键、点按、滚轮：全局（别的 App）+ 本地（本 App 的窗口、面板），只听不拦。本 App 自己发的键（上一段粘贴的 ⌘V）不算。
  /// 被系统、全局热键吃掉的键两个都收不到，修饰键模式下由 quiet 补
  private func watchBreaks() {
    unwatchBreaks()
    guard watchesEvents else { return }
    let mask: NSEvent.EventTypeMask = [
      .keyDown, .leftMouseDown, .rightMouseDown, .otherMouseDown, .scrollWheel,
    ]
    let global = NSEvent.addGlobalMonitorForEvents(matching: mask) { [weak self] event in
      MainActor.assumeIsolated { self?.broke(event) }
    }
    let local = NSEvent.addLocalMonitorForEvents(matching: mask) { [weak self] event in
      MainActor.assumeIsolated { self?.broke(event) }
      return event
    }
    breakMonitors = [global, local].compactMap { $0 }
  }

  func broke(_ event: NSEvent) {
    if event.type == .keyDown, Self.isOwnKey(at: event.timestamp) { return }
    // 甩了一下网页、手指离开后惯性还在滚：不是此刻的动作。手指重新滑的头一个事件带 phase、惯性是空的，照样作废（对标排查
    // dictation-A5）
    if event.type == .scrollWheel, !event.momentumPhase.isEmpty {
      take?.coasting = true
      return
    }
    brokeIn()
  }

  /// 这一下按键是不是本 App 自己刚发的（粘贴的 ⌘V；同触控板手势认 OwnKeys 的口径）
  static func isOwnKey(at time: TimeInterval, lastSent: Double = OwnKeys.lastSent) -> Bool {
    abs(time - lastSent) < TrackpadGestures.ownKeySlack
  }

  private func unwatchBreaks() {
    breakMonitors.forEach(NSEvent.removeMonitor)
    breakMonitors = []
  }

  /// 这一次还干净：鼠标键没按着、修饰键模式下没按过别的键 / 鼠标 / 滚轮；drift：出岛前，指针也没挪远
  private func intact(_ take: Take, drift: Bool) -> Bool {
    let pointer = pointer()
    return pointer.buttons == 0
      && !(drift && AppShortcuts.drifted(from: take.mouse, to: pointer.location))
      && (key == .shortcut || quiet(take.since, take.coasting))
  }

  // MARK: - 一次

  private func began(_ since: TimeInterval) {
    cancelTake()
    guard !isBusy() else { return }
    let pointer = pointer()
    // 按着鼠标键时按的（拖东西、⌘ 点选）：不算，松开之前不再认
    guard pointer.buttons == 0 else { return brokeIn() }
    let take = Take(since: since, mouse: pointer.location)
    self.take = take
    watchBreaks()
    take.problem = recording().map(Problem.recording) ?? blocker()
    take.watch = Task { [weak self] in await self?.watch(take) }
  }

  /// 按下之后：micDelay 开麦，满 0.3 秒开识别、出岛，之后每 0.25 s 看还干不干净、键还按不按着、按了多久
  private func watch(_ take: Take) async {
    await sleep(until: take.since + Self.micDelay)
    guard !Task.isCancelled, take === self.take else { return }
    guard intact(take, drift: true) else { return brokeIn() }
    if take.problem == nil { open(take) }
    await sleep(until: take.since + HoldToTalkGesture.minHold)
    guard !Task.isCancelled, take === self.take else { return }
    guard intact(take, drift: true) else { return brokeIn() }
    if take.problem == nil, let listening = take.listening {
      take.starting = Task { [weak self, weak take] in
        do {
          try await listening.start()
        } catch {
          let failure = error as? Transcriber.Failure ?? .failed(error.localizedDescription)
          self?.startFailed(take, reason: LiveCaptions.reason(failure))
        }
      }
      take.islandShown = true
      front = take
      var content = Island.Content(
        title: Self.listening, detail: liveText(take).map { "\($0)" }, tone: .progress,
        symbol: Self.symbol, leading: .tone)
      content.keepsOpen = true
      island?.show(content)
    }
    while !Task.isCancelled, take === self.take {
      try? await Task.sleep(for: .milliseconds(250))
      guard !Task.isCancelled, take === self.take else { return }
      let now = ProcessInfo.processInfo.systemUptime
      if now - take.since > holdLimit {
        Log.transcribe.info("按住说话：按得太久，这一段不要了")
        brokeIn()
        island?.show(
          "按得太久，这一段没要", detail: "一次最多按住 \(Int(Self.maxHold)) 秒", tone: .warning,
          symbol: Self.symbol)
        return
      }
      guard
        HoldToTalkGesture.stillHeld(
          heldFlags(), key: key, shortcutModifiers: hotKeys?.holdKey?.hotKey.modifiers)
      else {
        Log.transcribe.info("按住说话：没收到松开，按松开算")
        handle(
          key == .shortcut
            ? gesture.shortcut(pressed: false, at: now) : gesture.flagsChanged(0, at: now, key: key)
        )
        return
      }
      guard intact(take, drift: false) else { return brokeIn() }
    }
  }

  private func sleep(until time: TimeInterval) async {
    let left = time - ProcessInfo.processInfo.systemUptime
    if left > 0 { try? await Task.sleep(for: .seconds(left)) }
  }

  /// 开麦（按下 micDelay 后）：识别器跟着建好、先不开，样本在它的流里攒着
  private func open(_ take: Take) {
    guard
      let listening = open(take.since, { [weak self, weak take] in self?.textChanged(take) })
    else {
      take.problem = .failed(String(localized: "麦克风打不开"))
      return
    }
    take.listening = listening
  }

  /// 识别出字了：岛上那一行跟着换（不重新出场、不播报）
  private func textChanged(_ take: Take?) {
    guard let take, take === self.take, take.islandShown, let text = liveText(take) else { return }
    island?.progress(Self.listening, detail: "\(text)")
  }

  /// 实时的字（只露尾巴）；还没有字是 nil
  private func liveText(_ take: Take) -> String? {
    let text = take.listening?.text() ?? ""
    return text.isEmpty ? nil : HoldToTalkGesture.tail(text)
  }

  /// 开识别没成（语言模型没装……）：关麦；「正在听…」已经出着就当场说，不然松开时说
  private func startFailed(_ take: Take?, reason: String) {
    guard let take else { return }
    take.closeMicrophone()
    take.listening?.cancel()
    take.problem = .failed(reason)
    guard take === self.take, take.islandShown else { return }
    take.reported = true
    report(.failed(reason))
  }

  /// 作废（按得太短、按成了组合键、睡眠锁屏、关掉了）：关麦、停识别、收岛，什么都不出
  private func cancelTake() {
    unwatchBreaks()
    guard let take else { return }
    self.take = nil
    take.watch?.cancel()
    take.closeMicrophone()
    take.starting?.cancel()
    take.listening?.cancel()
    if take.islandShown, !take.reported { island?.dismiss(ifShowing: Self.listening) }
    settle(take)
  }

  /// 这一句说完了（粘了、作废了）：岛还给上一句，它压着的那条要紧的这时说
  private func settle(_ take: Take) {
    guard front === take else { return }
    front = nil
    waiting?()
    waiting = nil
  }

  /// 出字这一段的岛：岛归后面那句时，不要紧的不出、要紧的等它收尾。
  /// ponytail: 只留一条，这一句自己也有要紧的话就不要上一句的了；两句的字都在剪贴板历史里
  private func say(_ take: Take, important: Bool = false, _ show: @escaping () -> Void) {
    if let front, front !== take {
      if important { waiting = show }
      return
    }
    if important { waiting = nil }
    show()
  }

  /// 按够了、松开了：关麦；还干净（没按成组合键、鼠标键没按着）就出字，往松开这一刻的地方粘
  private func finished() {
    unwatchBreaks()
    guard let take else { return }
    let clean = intact(take, drift: false)
    guard clean, take.problem == nil else {
      let problem = clean ? take.problem : nil
      cancelTake()
      if let problem, !take.reported { report(problem) }
      return
    }
    let target = target()
    self.take = nil
    take.watch?.cancel()
    take.closeMicrophone()
    let previous = delivering
    delivering = Task {
      await deliver(take, to: target, after: previous)
      await previous?.value  // 这一句没字、出错先回来了：后面那句照样要等前面那句粘完
      settle(take)
    }
  }

  /// 等识别收尾 → 改错字（开着的话）→ 等上一句粘完 → 粘
  private func deliver(_ take: Take, to target: PasteTarget, after previous: Task<Void, Never>?)
    async
  {
    guard let listening = take.listening else { return }
    if take.islandShown {
      say(take) { [self] in
        island?.show(
          Self.finishing, detail: liveText(take).map { "\($0)" }, tone: .progress,
          symbol: Self.symbol)
      }
    }
    if let starting = take.starting {
      await starting.value
    } else {
      // 满 0.3 秒正好松开、开识别那一步还没轮到：这里开（攒着的样本都在）
      do {
        try await listening.start()
      } catch {
        let failure = error as? Transcriber.Failure ?? .failed(error.localizedDescription)
        listening.cancel()
        take.problem = .failed(LiveCaptions.reason(failure))
      }
    }
    // 松开之后才知道开识别没成
    if case .failed(let reason) = take.problem {
      if !take.reported { say(take, important: true) { [self] in report(.failed(reason)) } }
      return
    }
    let heard = HoldToTalkGesture.join(await listening.finish())
    guard isRunning else { return dismissProgress(take) }
    let broken = listening.failure()
    guard !heard.isEmpty else {
      if let broken {
        say(take, important: true) { [self] in report(.failed(broken)) }
      } else if listening.hasSound() {
        say(take) { [self] in
          island?.show("没听清", detail: "按住键说话，说完再松开", tone: .info, symbol: Self.symbol)
        }
      } else {
        say(take) { [self] in
          island?.show("麦克风还没准备好", detail: "再按住说一次", tone: .info, symbol: Self.symbol)
        }
      }
      return
    }
    var text = heard
    var failure: String?
    if correctsErrors() {
      say(take) { [self] in
        island?.show(
          Self.correcting, detail: "\(HoldToTalkGesture.tail(heard))", tone: .progress,
          symbol: Self.symbol)
      }
      let defaults = UserDefaults.standard
      let service = TranscriptAI.services(translateServices())[0]
      let glossary = TranscriptAI.glossary(defaults.string(forKey: Prefs.transcribeGlossary) ?? "")
      (text, failure) = await Self.correct(heard, timeout: Self.correctionTimeout) {
        TranscriptAI.chat(
          system: TranscriptAI.correctionPrompt(glossary: glossary),
          conversation: [["role": "user", "content": TranscriptAI.correctionInput([heard])]],
          service: service)
      }
    }
    await previous?.value
    guard isRunning else { return dismissProgress(take) }
    let same = self.target() == target
    if let pasteHook { return pasteHook(text, same) }
    let sent = paste(text, take: take, sameTarget: same, failure: failure, broken: broken)
    // ⌘V 发出去了、那个 App 还没读剪贴板：后面那句紧跟着写的话，它读到的是后面那句（粘两遍、这一句丢了）。等它读完再算这句完
    if sent { try? await Task.sleep(for: PasteQueue.readDelay) }
  }

  /// 粘好了、出字途中关掉了：进行中的那两条收掉（岛已经归后面那句时别动，那是它的）
  private func dismissProgress(_ take: Take) {
    guard front == nil || front === take else { return }
    island?.dismiss(ifShowing: Self.finishing)
    island?.dismiss(ifShowing: Self.correcting)
  }

  /// 交给大模型改一遍（同转文字的纠错：一段一行、只认改得不多的）。返回改好的（没改、不收时是原文）和出错的原因；
  /// timeout 没回完就是原文 +「没回」——取消了消费流的任务，for-await 会正常结束、交回半截，所以结束后要再看一眼取消（同
  /// LiveTranscriber.finish 里等纠错那段）。chat 单测换成慢的流
  static func correct(
    _ text: String, timeout: Duration,
    chat: @escaping () -> AsyncThrowingStream<String, Error>
  ) async -> (String, String?) {
    let request = Task { () throws -> String in
      var reply = ""
      for try await chunk in chat() { reply = chunk }
      try Task.checkCancellation()
      return reply
    }
    let timer = Task {
      try? await Task.sleep(for: timeout)
      request.cancel()
    }
    defer { timer.cancel() }
    do {
      let reply = try await request.value
      guard let fixed = TranscriptAI.corrections(reply, count: 1)[0],
        TranscriptAI.accepts(text, fixed)
      else { return (text, nil) }
      return (fixed, nil)
    } catch {
      Log.transcribe.error("按住说话：改错字没成：\(Log.reason(error))")
      let seconds = Int(timeout.components.seconds)
      return (
        text,
        request.isCancelled
          ? String(localized: "大模型 \(seconds) 秒没回") : error.localizedDescription
      )
    }
  }

  /// 粘进光标所在的地方（同片段展开的借剪贴板）。sameTarget：还是松开时那个地方，不是就只复制；failure：改错字没成的原因；
  /// broken：识别中途断了的原因。返回发没发 ⌘V
  private func paste(
    _ text: String, take: Take, sameTarget: Bool, failure: String?, broken: String?
  ) -> Bool {
    guard sameTarget else {
      Paster.write(string: text, record: true)
      say(take, important: true) { [self] in
        island?.show(
          "已复制，回到原处按 ⌘V 粘贴", detail: "松开之后换了地方", tone: .warning, symbol: Self.symbol)
      }
      return false
    }
    /// 粘好了：有要说的说，没有就把进行中的收掉
    func pasted() {
      if let broken {
        say(take, important: true) { [self] in
          island?.show(
            "识别中途断了，粘的字可能不全", detail: "\(broken)", tone: .warning, symbol: Self.symbol)
        }
      } else if let failure {
        say(take, important: true) { [self] in
          island?.show(
            "没能改错字，粘的是原文", detail: "\(failure)", tone: .warning, symbol: Self.symbol)
        }
      } else {
        dismissProgress(take)
      }
    }
    // 光标在本 App 自己的输入框里（便签、启动器、设置）：直接粘进去，不发合成按键，粘完当场放回原来的剪贴板
    if let view = Paster.pasteTarget(in: NSApp.keyWindow) {
      let original = Paster.borrow()
      Paster.paste(into: view) { Paster.write(string: text, record: true) }
      Paster.restore(original)
      pasted()
      return false
    }
    guard Permissions.canControlFrontmost else {
      Paster.write(string: text, record: true)
      say(take, important: true) { [self] in
        island?.show(
          "已复制到剪贴板", detail: Permissions.lacking("授权辅助功能后才能直接粘贴"), tone: .warning,
          actions: [.settings(for: .accessibility)])
      }
      return false
    }
    // 输入法正在组字：⌘V 会和没打完的拼音搅在一起，只复制
    if let pid = NSWorkspace.shared.frontmostApplication?.processIdentifier,
      SnippetExpander.isComposing(pid: pid)
    {
      Paster.write(string: text, record: true)
      say(take, important: true) { [self] in
        island?.show(
          "输入法正在打字，已复制", detail: "打完那几个字再按 ⌘V 粘贴", tone: .info, symbol: Self.symbol)
      }
      return false
    }
    let original = Paster.borrow()
    Paster.write(string: text, record: true)
    defer { pasted() }
    guard Paster.pasteToFrontmost() else { return false }
    Log.transcribe.info(
      "按住说话：粘进 \(NSWorkspace.shared.frontmostApplication?.bundleIdentifier ?? "-")")
    Paster.restoreLater(original)
    return true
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

// MARK: - 真的麦克风和识别

extension HoldToTalk {
  /// 开麦（MicrophoneCapture 只听不写文件）、建好识别器（LiveTranscriber，先不开）。麦克风照 设置 › 录制 的选单；打不开是 nil
  static func openMicrophone(
    since: TimeInterval, onText: @escaping @MainActor @Sendable () -> Void
  ) -> Listening? {
    guard #available(macOS 26, *), let device = ScreenRecorder.microphoneInUse(.standard).device
    else { return nil }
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
      return nil
    }
    let sound = Sound()
    Task {
      for await time in first {
        sound.came = true
        Log.transcribe.info("按住说话：按下到第一块声音 \(Int((time - since) * 1000)) ms")
        break
      }
    }
    follow(live, onChange: onText)
    return Listening(
      close: {
        capture.stop()
        feed.finish()
      },
      start: { try await live.start(locale: TranscribeCenter.defaultLocale()) },
      finish: { await live.finish().map(\.text) },
      cancel: { live.cancel() },
      text: { [weak live] in
        guard let live else { return "" }
        return HoldToTalkGesture.join(live.finals.map(\.text) + [live.drafts[.microphone] ?? ""])
      },
      hasSound: { sound.came }, failure: { live.failure })
  }

  /// 来过声音没有（openMicrophone 的两个闭包共用）
  private final class Sound { var came = false }

  /// 识别出字了就调 onChange（一直跟到 live 放掉）。只弱引用 live：观察登记在它自己身上，强引用就成了环——cancel 不改
  /// finals / drafts，环断不了，每按一次漏一个识别器（审查复现过）
  @available(macOS 26, *)
  static func follow(
    _ live: LiveTranscriber, onChange: @escaping @MainActor @Sendable () -> Void
  ) {
    withObservationTracking {
      _ = live.finals
      _ = live.drafts
    } onChange: { [weak live] in
      Task { @MainActor [weak live] in
        guard let live else { return }
        onChange()
        follow(live, onChange: onChange)
      }
    }
  }
}
