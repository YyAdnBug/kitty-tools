// 录音会话（录音第 5 批，PLAN §10「录屏与录音」，拍板 A1-a「一键录，先麦克风」、A3-a、A4-a、A5-a、C6-a、C9-a）：
// 按一下开始、再按停止（start() / stop()）。手测反馈第 3 批（2026-10-01）起默认先「待录」：open() 只出录音控制条
// [系统声音][麦克风] ｜ [✕][●]、不录（不写「进行中」记录、不建文件、不问授权、没有停止项、不防睡眠、不装中断监听），点 ●
// 或再触发一次才 start()（来源这一刻才读，控制条原地换成录制态）；设置 › 录制「按快捷键后立即开始录音」开着时 AppDelegate
// 直接 start()，和以前一样。
// 只录麦克风走 MicrophoneCapture（AVCaptureSession + AVCaptureAudioFileOutput 写 m4a：AAC、48 kHz、单声道、128 kbps；第七轮体检
// N8 由 AVAudioRecorder 换过来，它只能录系统默认的输入）：用 设置 › 录制「麦克风」选的那个（录屏、录音共用），没选是系统默认的
// 输入，选的不在了这次用默认的、岛上说一声（同录屏 X18）；开始写了（didStartRecording）才出 HUD、计时，没人叫停它却停了（编码
// 出错、磁盘满、设备没了）按失败 / 麦克风断开收尾、保住已录的部分。录音 HUD 计时下面写这一次用的麦克风（「两者」是录屏管线开流
// 时定下的那个）。
// - 授权：开录前看麦克风授权，没问过就问（这里没有遮罩，直接问）；拒绝 / 受限不录，警告岛，之前就拒绝过的打开系统设置。
// - 文件：先写 ScreenRecorder.workFile（和快速保存目录同卷、系统不清理），停止后挪进快速保存目录「录音 <开录时刻>.m4a」，
//   挪不进留在原地、在访达里选中；「进行中」记在偏好里，闪退后下次启动由 ScreenRecorder.recover 接手（同录屏）。
// - 暂停 / 继续：pauseRecording / resumeRecording 续写同一个文件，计时不算暂停的时间；暂停时不防睡眠、系统睡眠不结束
//   （issue #48 拍板 Q2：暂停时什么都不录，回来接着录）。系统声音 / 两者交给 engine 分段（见下）。
// - 电平：20 Hz 读录制那条连接的 averagePowerLevel（MicrophoneCapture.power）；Levels 留最近 3 s 给 HUD、整段的包络（桶数有上限）给波形 poster。开头 5 s
//   一直低于 −70 dB（数字静音在 −120，安静房间的底噪约 −41 到 −51，第 0 批实测）时 HUD 出「没听到声音」，有声音就收起。
// - 中断（C6-a 录音的写法）：只录麦克风，锁屏、显示器睡眠照录；系统睡眠、开录时的输入设备断开、卷剩余不到 1 GB 停止并保存；
//   录着时防系统闲置睡眠（不禁显示器睡眠；暂停时放开）。
// - 界面：RecordingHUD 的录音形态（鼠标所在屏可见区底部居中）+ 刘海岛耳朵上的记号、耳朵不露时菜单栏「■」停止项（同录屏）；停止后电平包络画成波形
//   poster，AppDelegate 从 HUD 的位置按 S1 飞到右下角、交给常驻缩略图的录音卡。
// - 来源（录音第 6 批，拍板 A2-a，设置 › 录制「录音」）：麦克风走上面的 MicrophoneCapture；系统声音 / 两者复用录屏管线
//   （ScreenRecorder 的只录声音模式 engine：鼠标所在屏左上角 64 × 64 点、1 fps，写 mp4、录完无损导出成 m4a）。那两种
//   暂停时 engine 停流、继续时新开一段，停止时几段的音轨接成一个 m4a（issue #48；SCRecordingOutput 没有暂停）；
//   录着时锁屏、系统睡眠、显示器睡眠、被录的屏变了都停止并保存（同录屏，在 engine 里；暂停着时锁屏、睡眠不结束），
//   所以录着时同录屏连显示器闲置睡眠一起防（暂停时放开）；两者的麦克风授权、麦克风中途断开（不停、播报，HUD 计时后面出橙字
//   「麦克风断开了」，结果岛补一句）也照录屏；电平由 engine 在样本回调里算好投过来，「没听到声音」只看麦克风那一路（只录系统
//   声音时不提示）。HUD 出来之前叫停当取消（同只录麦克风）。录音 HUD、停止项、计时、防睡眠、磁盘检查、波形 poster 仍在这里。

import AVFoundation
import AppKit
import OSLog

final class AudioRecorder: NSObject {
  /// 录什么（设置 › 录制「录音」的来源，录音第 6 批）：麦克风锁屏照录；系统声音 / 两者走录屏管线——菜单栏有屏幕录制
  /// 指示、录着时锁屏会停，暂停是分段（issue #48）
  nonisolated enum Source: String, Sendable {
    case microphone, system, both

    /// 从偏好读；没存过、存的认不出按麦克风（同 Prefs.registerDefaults 给的默认）
    init(_ defaults: UserDefaults) {
      self =
        defaults.string(forKey: Prefs.audioRecordSource).flatMap(Self.init(rawValue:))
        ?? .microphone
    }

    var recordsSystem: Bool { self != .microphone }
    var recordsMicrophone: Bool { self != .system }

    /// 待录的控制条上点了一个开关之后的来源（system：点的是系统声音，否则是麦克风）。至少留一个：关掉唯一开着的那个时
    /// 自动把另一个打开
    func toggling(system: Bool) -> Source {
      switch (self, system) {
      case (.microphone, true), (.system, false): .both
      case (.system, true), (.both, true): .microphone
      case (.microphone, false), (.both, false): .system
      }
    }
  }

  /// m4a：AAC、48 kHz、单声道、128 kbps（拍板 A3-a；第 0 批实测码率生效，128–133 kbps）
  static let settings: [String: Any] = [
    AVFormatIDKey: kAudioFormatMPEG4AAC, AVSampleRateKey: 48_000, AVNumberOfChannelsKey: 1,
    AVEncoderBitRateKey: 128_000,
  ]
  /// 「没听到声音」的门槛：开头 silenceWindow 里电平一直低于它（A4-a，按第 0 批实测改：安静房间的底噪中位约 −41、最低约
  /// −51 dB，用 −50 会误报；真正要抓的是数字静音 −120，通话占着麦克风、输入音量拉到底这类）
  nonisolated static let silenceThreshold: Float = -70
  nonisolated static let silenceWindow: Duration = .seconds(5)
  /// 波形 poster 的尺寸（点，16:10，和常见的整屏视频卡一样大）；按 2x 出图
  nonisolated static let posterSize = CGSize(width: 200, height: 125)
  /// 电平每秒采几次
  private static let meterRate = 20

  /// 电平历史（纯值类型，配单测）：HUD 要最近 3 s（24 根，每根 2.5 个样本 = 125 ms，取最大），波形 poster 要整段的包络
  /// （最多 envelopeLimit 个桶：满了两两合并、每桶的样本数加倍，录几个小时也不涨）
  nonisolated struct Levels: Equatable {
    static let bars = 24
    static let envelopeLimit = 256
    /// 最近几根（旧 → 新），最多 bars 根
    private(set) var recent: [Float] = []
    /// 整段的包络（旧 → 新），每桶取最大
    private(set) var envelope: [Float] = []
    /// 有没有哪一次到了「没听到声音」的门槛（看 listening 那一路）
    private(set) var heard = false
    private var samples = 0
    private var perBucket = 1
    private var lastBucketFill = 0

    /// power：这一格的电平（HUD 的竖条、波形 poster 画它）；listening：「没听到声音」看的那一路，默认就是 power
    /// （录音第 6 批「两者」：画两路里最响的，只看麦克风有没有声音）
    mutating func add(_ power: Float, listening: Float? = nil) {
      heard = heard || (listening ?? power) >= AudioRecorder.silenceThreshold
      // 第 n 个样本落在第 2n/5 根（每根 2.5 个样本：3、2、3、2…），和上一个样本不在同一根就开新的一根
      if samples == 0 || samples * 2 / 5 != (samples - 1) * 2 / 5 {
        recent.append(power)
        if recent.count > Self.bars { recent.removeFirst(recent.count - Self.bars) }
      } else {
        recent[recent.count - 1] = max(recent[recent.count - 1], power)
      }
      samples += 1
      if envelope.isEmpty || lastBucketFill == perBucket {
        if envelope.count == Self.envelopeLimit {
          envelope = stride(from: 0, to: envelope.count, by: 2).map {
            max(envelope[$0], envelope[min($0 + 1, envelope.count - 1)])
          }
          perBucket *= 2
        }
        envelope.append(power)
        lastBucketFill = 1
      } else {
        envelope[envelope.count - 1] = max(envelope[envelope.count - 1], power)
        lastBucketFill += 1
      }
    }
  }

  /// 这次录什么：start() 那一刻从偏好读（待录时可能在控制条上、设置里改过）；之前是建会话时偏好里的值
  private(set) var source: Source
  /// 开始了没有（start() 过了 allowsStart 之后：等授权框、开流、录制中、收尾都算）。false = 还没开始，open() 过就是待录——
  /// AppDelegate 据此分「再触发一次是开始还是停止」，待录不算在录
  private(set) var isStarted = false
  /// 真正开始那一刻问能不能开始（AppDelegate 给：录系统声音要的屏幕录制授权、正在装更新；这时才挡更新）。来源可能在控制条
  /// 上改过，所以到这时才问；不允许就按取消收尾（控制条收掉）
  var allowsStart: (Source) -> Bool = { _ in true }
  /// 边录边转（转文字第 5 批）：真正开始那一刻按来源要一个口子（AppDelegate 建 LiveCaptions；不要就是 nil）
  var makeLive: (Source) -> LiveHooks? = { _ in nil }
  private var live: LiveHooks?
  private let directory: URL
  /// 只录麦克风时写的文件；系统声音 / 两者的文件在 engine 里（这里只拿它查磁盘剩余，同一个卷）。用到才定（workFile 会建
  /// 目录，待录时不碰磁盘）
  private lazy var temp = ScreenRecorder.workFile(for: directory, medium: .audio)
  /// 「进行中」记在哪（单测 / 实录自检换成临时偏好域）
  private let defaults: UserDefaults
  private let onFinish: (ScreenRecorder.Result) -> Void
  /// 麦克风授权此刻的状态、没问过时怎么问（单测换掉：不读真状态、不真弹框）
  var microphoneStatus = { Permissions.microphoneStatus }
  var requestMicrophone = Permissions.requestMicrophone
  /// 两者被拒麦克风授权时的警告岛、导出时的「正在存储录音…」（engine 用；单测 / 实录自检里是 nil）
  private weak var island: Island?
  /// 待录时临时注册 Esc（第五轮体检 A3，同录屏倒数：控制条不当 key，只用键盘的人原来关不掉它）；单测里是 nil
  private weak var hotKeys: HotKeyCenter?
  /// 待录时挂的 Esc 的标识（开始录、收掉、前台换了 App 时注销；只注销自己这一个，第七轮体检 E14）；nil = 没挂
  private var escape: Int?
  private var escapes: Bool { escape != nil }
  /// 待录条打开时的前台 App 和看着前台切换的那个观察者：换到别的 App 去干活了就注销 Esc（评审 3：待录条可能开很久，
  /// 挂着时别的 App 都收不到 Esc）。切到本 App 自己不算（Esc 交给本 App 的窗口）
  private var escapeFront: pid_t?
  private var escapeWatch: NSObjectProtocol?
  /// 正在看剩余空间（主线程外，第五轮体检 P2；同 ScreenRecorder）：上一次还没回来就不再起
  private var diskCheck: Task<Void, Never>?
  /// 只录麦克风（第七轮体检 N8）：会话开起来到文件收好之间是它
  private var capture: MicrophoneCapture?
  /// 只录麦克风开了会话、5 s 还没开始写：当没开起来
  private var startDeadline: Task<Void, Never>?
  /// 系统声音 / 两者：录屏管线的只录声音模式（麦克风授权、开流、中断、导出 m4a、挪文件、「进行中」记录都在它那里）
  private var engine: ScreenRecorder?
  /// engine 送来的电平（dB）：这一格（50 ms）里系统声音、麦克风各自最响的一块
  private var pending: (system: Float, microphone: Float) = (-120, -120)
  /// 「没听到声音」看不看：录着麦克风才看（只录系统声音时没在放东西是正常的；两者被拒了麦克风同样不看）
  private var listens = true
  /// 飞入的起点：收 HUD 那一刻记下（engine 的收尾要等文件写完、导出，那时 HUD 早收了）
  private var region: CGRect = .zero
  private(set) var isPaused = false
  /// 开始写过了（capture / engine）：之后叫停是停止并保存；之前叫停当取消。不看 resumedAt：暂停时它是 nil
  private var began = false
  /// 要停了（第一个原因为准；收尾在下一轮）
  private var stopping: ScreenRecorder.Reason?
  /// 还没开始录就要停（等授权框时再按了一次快捷键、退出）：开始前当取消
  private var stoppedEarly = false
  /// 电平历史（实录自检读它看电平来过没有）
  private(set) var levels = Levels()
  /// 暂停之前录了多久、这一段从什么时候开始（计时不算暂停的时间）
  private var recordedBefore: Duration = .zero
  private var resumedAt: ContinuousClock.Instant?
  private var shownSeconds = -1
  private var silenceShown = false
  private var ticks = 0
  private var hud: RecordingHUD?
  private var stopItem: NSStatusItem?
  private var timer: Timer?
  private var activity: NSObjectProtocol?
  private var observers: [(NotificationCenter, NSObjectProtocol)] = []
  /// 这次录的麦克风（AVCaptureDevice.uniqueID；选的那个，没选是默认输入）：它断开了就停
  private var microphoneID: String?

  /// directory：快速保存目录（进行中的文件在和它同一个卷的 workFile）；defaults：来源从这里读、「进行中」记在这里；
  /// island：交给 engine（系统声音 / 两者）；hotKeys：待录时临时注册 Esc
  init(
    directory: URL, defaults: UserDefaults = .standard, island: Island? = nil,
    hotKeys: HotKeyCenter? = nil, onFinish: @escaping (ScreenRecorder.Result) -> Void
  ) {
    self.directory = directory
    source = Source(defaults)
    self.island = island
    self.hotKeys = hotKeys
    self.defaults = defaults
    self.onFinish = onFinish
    super.init()
  }

  /// 待录（手测反馈第 3 批）：只出录音控制条（鼠标所在屏可见区底部居中，从底边长出来），不录——这时不写「进行中」记录、
  /// 不建文件、不问授权、没有停止项、不防睡眠、不装中断监听。之后 start()（控制条的 ●、AppDelegate 再收到一次录音）开始，
  /// stop()（✕）关掉、按取消收尾。
  /// ponytail: 待录时没有电平预览，开录前看不到麦克风有没有声音（开头 5 s 的「没听到声音」要录起来才有）。升级路径：
  /// MicrophoneCapture 先开会话、不开始写，只读电平（第七轮体检 N8 起）；会让菜单栏的麦克风指示在开录前就亮
  func open() {
    guard hud == nil, !isStarted else { return }
    // 开着时挂一个不带修饰键的 Esc（= ✕ 关掉；挂着时别的 App 收不到 Esc，开始录、收掉就注销；本 App 自己的面板拿着键盘时
    // 这一下交给它，HotKeyCenter.escapePressed）
    escape = hotKeys?.registerEscape(toWindows: true) { [weak self] in self?.stop(.cancelled) }
    if escapes {
      escapeFront = NSWorkspace.shared.frontmostApplication?.processIdentifier
      escapeWatch = NSWorkspace.shared.notificationCenter.addObserver(
        forName: NSWorkspace.didActivateApplicationNotification, object: nil, queue: .main
      ) { [weak self] note in
        let pid = (note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication)?
          .processIdentifier
        MainActor.assumeIsolated { self?.frontChanged(to: pid) }
      }
    }
    Log.record.info("录音：控制条（待录）")
    presentHUD(.ready)
    Island.announce("\(Self.readyAnnouncement(key: HotKeyAction.audioRecord.hotKey?.display))")
  }

  /// 开录（异步：问过授权、开起来之后才出 HUD 和停止项；待录的控制条已经在了就原地换成录制态），结束时回调 onFinish。
  /// 从这里到真正录起来之间（等授权框、流约 0.15 s 开起来）控制条上的开关和 ● 置灰，✕ 还能点（= 还没开始就叫停，当取消）
  func start() {
    guard !isStarted, stopping == nil else { return }
    dropEscape()
    source = Source(defaults)
    Log.record.info("录音：开始 · 来源 \(source)")
    guard allowsStart(source) else { return stop(.cancelled) }
    live = makeLive(source)
    isStarted = true
    hud?.setStarting()
    if source != .microphone { return startEngine() }
    defaults.set(temp.path, forKey: ScreenRecorder.Medium.audio.inProgressKey)
    defaults.removeObject(forKey: ScreenRecorder.Medium.audio.partsKey)  // 同 ScreenRecorder.start
    Task { await begin() }
  }

  /// 停止并保存（再按快捷键、HUD 的 ■、停止项、中断）；放弃是 .discarded。待录时（还没 start）没有东西可停：关掉控制条、
  /// 按取消收尾（不出岛、不留文件）。还没开始录（等授权框）时记下、开始前当取消，待录时就在的控制条这一刻先收起。
  /// 收尾在下一轮：可能是 HUD 自己的按钮在调（收尾会拿掉 HUD）。系统声音 / 两者交给 engine：还没开始（等授权框、
  /// 流还在开）同样当取消——不然 engine 等开起来再停，存下几乎 0 秒的文件、卡片从 (0, 0) 飞出来；它停流那一刻（下一轮）经
  /// onHalted 收 HUD 和停止项
  func stop(_ reason: ScreenRecorder.Reason = .user) {
    guard isStarted else {
      guard stopping == nil else { return }
      stopping = .cancelled
      Task {
        tearDown()
        onFinish(.init(file: nil, moved: false, duration: .zero, reason: .cancelled))
      }
      return
    }
    if let engine {
      guard stopping == nil else { return }
      stopping = reason
      if !began { hud?.panel.orderOut(nil) }
      return engine.stop(began ? reason : .cancelled)
    }
    guard let capture else {
      stoppedEarly = true
      hud?.panel.orderOut(nil)
      return
    }
    // 只录麦克风（N8）：同 engine——还没开始写当取消；HUD、停止项这一刻（下一轮）就收，文件收好了（captured(.finished)）再交回
    guard stopping == nil else { return }
    stopping = began ? reason : .cancelled
    recordedBefore = recorded
    resumedAt = nil
    if began { Task { tearDown() } } else { hud?.panel.orderOut(nil) }
    capture.stop()
  }

  /// 待录时当场收掉控制条、不回调 onFinish（AppDelegate：要录屏了、退出 App——没有东西要收尾，不等下一轮）。
  /// 开始之后不管（要停走 stop()）
  func close() {
    guard !isStarted else { return }
    stopping = .cancelled
    tearDown()
  }

  /// 暂停 / 继续（HUD 的 ⏸ / ▶、刘海岛、全局快捷键「暂停 / 继续录制」）：只录麦克风时续写同一个文件；系统声音 / 两者交给
  /// engine 分段（停流、继续时新开一段，issue #48），它停好 / 开起来了经 onPaused 回来换样子（继续要零点几秒）
  func togglePause() {
    guard stopping == nil else { return }
    if let engine { return engine.togglePause() }
    guard let capture, began else { return }
    Log.record.info(isPaused ? "录音：继续" : "录音：暂停")
    // 继续不成（设备没了这类）会话自己收尾、经 captured(.finished) 回来，这里不等
    if isPaused {
      capture.resume()
    } else {
      capture.pause()
    }
    if capture.isListening { live?.span(isPaused) }
    showPaused(!isPaused)
  }

  /// 暂停了 / 继续录起来了：计时停在暂停那一刻 / 接着走，防睡眠放开 / 再拿（拍板 Q2：暂停时什么都不录，系统睡眠不结束），
  /// HUD、刘海岛换样子，旁白播报
  private func showPaused(_ paused: Bool) {
    guard paused != isPaused, stopping == nil else { return }
    if paused {
      recordedBefore = recorded
      resumedAt = nil
      endActivity()
    } else {
      resumedAt = .now
      beginActivity()
    }
    isPaused = paused
    hud?.setPaused(paused)
    ScreenRecorder.showClock(Int(recorded.components.seconds), on: stopItem, paused: paused)
    island?.setActivity(islandState())
    Island.announce(paused ? "已暂停" : "已继续")
  }

  /// 刘海岛上录音那个活动的编号（录屏的是 ScreenRecorder.islandActivity）
  static let islandActivity = "audio-record"

  /// 刘海岛耳朵上的录音（刘海岛扩展 C1）：只有左边红色的麦克风（暂停时换成暂停记号），不走秒——计时只在 HUD 上
  /// （2026-12-08 用户：三处计时太重复）；暂停时按钮换成「继续」
  private func islandState() -> Island.Activity {
    // 暂停后的「继续」（Resume）和欢迎引导的「继续」（Continue）英文不同：显式 key
    let resume = LocalizedStringResource(
      "record.resume", defaultValue: "继续", comment: "录音暂停后接着录")
    let actions = [
      Island.Action("停止") { [weak self] in self?.stop() },
      Island.Action(isPaused ? resume : "暂停") { [weak self] in self?.togglePause() },
    ]
    return Island.Activity(
      id: Self.islandActivity, kind: .record,
      title: isPaused ? String(localized: "录音已暂停") : String(localized: "录音中"),
      symbol: isPaused ? "pause.circle.fill" : "mic.circle.fill", tone: .error, actions: actions)
  }

  /// 这一次用的麦克风的名字（录音 HUD 计时下面那行，第七轮体检 N8）：只录麦克风是会话里那个设备；「两者」是录屏管线开流时
  /// 定下的那个（没拿到授权、只录系统声音时 nil）
  private var microphoneName: String? {
    if let capture { return capture.device.localizedName }
    guard let engine, engine.capturesMicrophone else { return nil }
    return engine.microphoneID.flatMap { AVCaptureDevice(uniqueID: $0)?.localizedName }
  }

  /// 录了多久（不算暂停的时间）
  private var recorded: Duration {
    recordedBefore + (resumedAt.map { .now - $0 } ?? .zero)
  }

  // MARK: 开录

  /// 授权 → 开录 → HUD、停止项、计时。没问过授权这时才问（没有遮罩，系统框不会被压住）；拒绝 / 受限不录（之前就拒绝过的
  /// 收尾时 AppDelegate 打开系统设置，刚在系统框里点了不允许的不打开，同录屏第 4 批）
  private func begin() async {
    switch ScreenRecorder.microphoneAccess(wanted: true, status: microphoneStatus()) {
    case .granted, .unused: break
    case .ask:
      let allowed = await requestMicrophone()
      if stoppedEarly { return finish(.cancelled) }
      if !allowed { return finish(.noMicrophoneAccess) }
    case .denied: return finish(.noMicrophoneAccess, microphoneDenied: true)
    }
    if stoppedEarly { return finish(.cancelled) }
    // 用哪个麦克风（第七轮体检 N8）：设置 › 录制「麦克风」选的那个，不在了这次用系统默认的、岛上说一声（同录屏 makeStream）。
    // 列设备第一次约 70 ms（第 4 批实测），选过才列
    let (device, missing) = ScreenRecorder.microphoneInUse(defaults)
    guard let device else { return finish(.failed(String(localized: "找不到麦克风"))) }
    if missing {
      island?.show(
        "选的麦克风不在", detail: "这次用系统默认的输入；设置 › 录制 里能换", tone: .warning,
        symbol: "mic.badge.xmark")
    }
    // 边录边转：同一个会话里另一路样本（不再另开一个 AVAudioEngine 听默认输入）；开始写之前就在出，文字稿的时间不偏早
    let capture = MicrophoneCapture(device: device, listen: live?.listen) { [weak self] in
      self?.captured($0)
    }
    guard capture.start(writingTo: temp) else {
      return finish(.failed(String(localized: "没能开始录音")))
    }
    if live != nil, !capture.isListening {
      island?.show(
        "这次没能边录边出字", detail: "麦克风的输入开不起来", tone: .warning, symbol: TranscribeCenter.symbol)
    }
    self.capture = capture
    microphoneID = device.uniqueID
    // 开始写（didStartRecording）平常几十毫秒；5 s 还没来当没开起来：收掉、不留文件
    startDeadline = Task { [weak self] in
      // 按醒着的时间算（.suspending）：开的那一下合了盖，醒来不该马上当成「没能开始」
      try? await Task.sleep(for: .seconds(5), clock: .suspending)
      guard !Task.isCancelled, let self, !self.began, self.stopping == nil else { return }
      Log.record.error("录音：开了会话 5 s 还没开始写")
      self.stopping = .failed(String(localized: "没能开始录音"))
      self.hud?.panel.orderOut(nil)
      capture.stop()
    }
  }

  /// 只录麦克风的会话：开始写了 → 计时从这时起、出 HUD 和停止项（开始写之前就叫停了的不出）；文件收好了 → 收尾。没人叫停
  /// 它却收了（编码出错、磁盘满、设备没了）：设备不在了按麦克风断开，别的按「录音意外停止」，已录的部分照样存
  private func captured(_ event: MicrophoneCapture.Event) {
    startDeadline?.cancel()
    switch event {
    case .started:
      guard stopping == nil, !began, let capture else { return }
      began = true
      resumedAt = .now
      if capture.isListening { live?.span(true) }
      showChrome()
    case .finished:
      if stopping == nil {
        stopping =
          !began
          ? .failed(String(localized: "没能开始录音"))
          : capture?.device.isConnected == false
            ? .microphoneLost : .failed(String(localized: "录音意外停止"))
      }
      finish(stopping ?? .user)
    }
  }

  /// 系统声音 / 两者（拍板 A2-a「复用录屏管线」）：鼠标所在屏左上角那一小块只为声音，开起来了（onStarted）才出 HUD 和停止项
  private func startEngine() {
    // 「两者」的麦克风同样用设置里选的那个（第七轮体检 N8）：开流那一刻录屏管线核对，不在了用默认的、岛上说一声
    var options = ScreenRecorder.Options(systemAudio: true, microphone: source == .both)
    options.chosenMicrophone = defaults.string(forKey: Prefs.screenRecordMicrophoneDevice)
    guard
      let screen = NSScreen.underMouse,
      let engine = ScreenRecorder(
        region: ScreenRecorder.audioOnlyRegion(screen.frame), directory: directory,
        defaults: defaults, island: island, audioOnly: options, live: live,
        onFinish: { [weak self] in self?.engineFinished($0) })
    else { return finish(.failed(String(localized: "找不到要录的屏幕"))) }
    engine.microphoneStatus = microphoneStatus
    engine.requestMicrophone = requestMicrophone
    engine.onStarted = { [weak self] in self?.engineStarted() }
    engine.onHalted = { [weak self] in self?.tearDown() }
    engine.onLevel = { [weak self] in self?.metered($0, microphone: $1) }
    engine.onMicrophoneLost = { [weak self] in self?.microphoneLost() }
    engine.onPaused = { [weak self] in self?.showPaused($0) }
    self.engine = engine
    engine.start()
  }

  /// engine 开始写了：计时从这时起，出 HUD（⏸ 置灰）和停止项。开起来之前就叫停了（等流开起来时又按了一次）不出
  private func engineStarted() {
    guard stopping == nil, let engine else { return }
    listens = engine.capturesMicrophone
    began = true
    resumedAt = .now
    showChrome()
  }

  /// engine 的一块声音样本的电平：记下这一格里各路最响的，20 Hz 的 tick 取走
  private func metered(_ power: Float, microphone: Bool) {
    if microphone {
      pending.microphone = max(pending.microphone, power)
    } else {
      pending.system = max(pending.system, power)
    }
  }

  /// 两者录制中开录时的麦克风断开（engine 不停、已播报，结果岛补一句）：HUD 计时后面换成「麦克风断开了」，之后不再看
  /// 「没听到声音」（后面本来就没有麦克风声音）
  private func microphoneLost() {
    listens = false
    silenceShown = false
    hud?.microphoneLost()
  }

  /// engine 收尾了（文件写完、导出成 m4a、挪好）：HUD 在停的那一刻已收，补上飞入起点和波形 poster 交给 AppDelegate
  private func engineFinished(_ finished: ScreenRecorder.Result) {
    tearDown()
    engine = nil
    var result = finished
    result.region = region
    if result.moved { result.poster = Self.waveform(levels.envelope) }
    onFinish(result)
  }

  /// 出录音控制条：鼠标所在屏可见区底部居中，从底边长出来（待录、直接开始的录制态共用）
  private func presentHUD(_ state: RecordingHUD.State, microphone: String? = nil) {
    let hud = RecordingHUD(
      state: state, stopKey: HotKeyAction.audioRecord.hotKey?.display, escapes: escapes,
      medium: .audio, defaults: defaults)
    hud.setMicrophone(microphone)
    hud.onClick = { [weak self] in self?.clicked($0) }
    if let screen = NSScreen.underMouse {
      hud.present(region: screen.frame, on: screen, isFullScreen: true)
    }
    self.hud = hud
  }

  /// HUD、菜单栏停止项、20 Hz 的电平 / 计时、防睡眠、中断监听（只录麦克风时；系统声音 / 两者的中断在 engine 里，同录屏）。
  /// 待录的控制条已经在了：同一个 HUD 原地换成录制态（右边线不动、往左长，红点 pop），不先收再出
  private func showChrome() {
    // 计时下面写这一次用的麦克风（第七轮体检 N8；只录系统声音、「两者」没拿到麦克风授权时不写）
    let microphone = microphoneName
    if let hud {
      hud.setMicrophone(microphone)
      hud.update(.recording(0))
    } else {
      presentHUD(.recording(0), microphone: microphone)
    }
    // 先挂上耳朵再建停止项：耳朵露着时停止项一出来就藏着（ScreenRecorder.followWings）
    island?.setActivity(islandState())
    stopItem = ScreenRecorder.makeStopItem(
      label: String(localized: "停止录音"), target: self, action: #selector(stopClicked))
    ScreenRecorder.followWings(stopItem, island: island)
    // 菜单开着（.eventTracking）时电平和计时也要走
    let timer = Timer(timeInterval: 1 / Double(Self.meterRate), repeats: true) { [weak self] _ in
      MainActor.assumeIsolated { self?.tick() }
    }
    RunLoop.main.add(timer, forMode: .common)
    self.timer = timer
    updateClock()
    beginActivity()
    if source == .microphone { observeInterruptions() }
    // 播报「录音开始了」和按钮「开始录音」（Start Recording）英文不同：显式 key
    Island.announce(
      LocalizedStringResource(
        "record.audioStarted", defaultValue: "开始录音", comment: "读屏播报：录音已经开始了"))
  }

  /// 录着时防睡眠（暂停时放开）。麦克风：只防系统闲置睡眠（只录声音，显示器照常熄、照录）。系统声音 / 两者同录屏连显示器
  /// 闲置睡眠一起防：engine 监听显示器睡眠就停，不防的话没人碰键鼠的长录音（听播客、网课）会在「关闭显示器」的时间被截断
  private func beginActivity() {
    guard activity == nil else { return }
    var options: ProcessInfo.ActivityOptions = [.idleSystemSleepDisabled, .userInitiated]
    if source != .microphone { options.insert(.idleDisplaySleepDisabled) }
    activity = ProcessInfo.processInfo.beginActivity(options: options, reason: "录音")
  }

  private func endActivity() {
    if let activity { ProcessInfo.processInfo.endActivity(activity) }
    activity = nil
  }

  private func clicked(_ item: RecordingHUD.Item) {
    switch item {
    case .pause: togglePause()
    case .discard: stop(.discarded)
    case .stop: stop()
    // 待录：● 开始，✕ 关闭（开始了还没录起来时的 ✕ 也到这里：当取消）
    case .start: start()
    case .cancel: stop(.cancelled)
    case .startNow, .systemAudio, .microphone, .camera, .draw: break
    }
  }

  @objc private func stopClicked() { stop() }

  // MARK: 录制中

  /// 20 Hz：没暂停时每 5 s 查剩余空间（主线程外，P2）、读电平（HUD 电平、「没听到声音」）、走计时
  private func tick() {
    ticks += 1
    guard stopping == nil else { return }
    if ticks % (5 * Self.meterRate) == 0, diskCheck == nil, !isPaused {
      diskCheck = Task { [weak self, temp] in
        let low = await ScreenRecorder.isLowOnDisk(temp)
        self?.diskCheck = nil
        if low, self?.stopping == nil { self?.stop(.lowDisk) }
      }
    }
    // 耳朵露没露（换屏、合盖、移除刘海岛插件）：停止项跟上（读的是存着的标记，20 Hz 也不花什么；暂停着也跟）
    ScreenRecorder.followWings(stopItem, island: island)
    guard !isPaused else { return }
    if let capture {
      // 没人叫停它却不录了（编码出错、磁盘满、设备没了）不在这里看：会话自己收好文件、经 captured(.finished) 回来（N8）
      levels.add(capture.power)
    } else {
      // engine：这一格里两路最响的画电平，「没听到声音」只看麦克风那一路
      levels.add(max(pending.system, pending.microphone), listening: pending.microphone)
      pending = (-120, -120)
    }
    // 屏幕锁着、熄着时不画电平（每秒 20 次，没人看；设置焕新 B6）；录音和「没听到声音」的判断照旧
    if ScreenWake.shared.isAwake { hud?.updateMeter(levels.recent) }
    let silent = listens && Self.showsSilence(heard: levels.heard, recorded: recorded)
    if silent != silenceShown {
      silenceShown = silent
      hud?.setSilent(silent)
      if silent { Island.announce("没听到声音") }
    }
    updateClock()
  }

  /// 菜单栏停止项和 HUD 同一个时钟（整秒变了才换）
  private func updateClock() {
    let seconds = Int(recorded.components.seconds)
    guard seconds != shownSeconds else { return }
    shownSeconds = seconds
    hud?.update(.recording(seconds))
    ScreenRecorder.showClock(seconds, on: stopItem, paused: isPaused)
  }

  /// 只录麦克风（C6-a）：锁屏、显示器睡眠照录；系统睡眠停止并保存（暂停着时不结束，issue #48 拍板 Q2）；开录时的输入设备
  /// 断开（拔了 USB 麦克风、蓝牙耳机走远了）停止并保存
  private func observeInterruptions() {
    let sleep = NSWorkspace.shared.notificationCenter.addObserver(
      forName: NSWorkspace.willSleepNotification, object: nil, queue: .main
    ) { [weak self] _ in
      MainActor.assumeIsolated {
        guard let self, !self.isPaused else { return }
        self.stop(.sleep)
      }
    }
    let unplugged = NotificationCenter.default.addObserver(
      forName: AVCaptureDevice.wasDisconnectedNotification, object: nil, queue: .main
    ) { [weak self] note in
      let id = (note.object as? AVCaptureDevice)?.uniqueID
      MainActor.assumeIsolated {
        guard let self, let id, id == self.microphoneID else { return }
        self.stop(.microphoneLost)
      }
    }
    observers = [
      (NSWorkspace.shared.notificationCenter, sleep), (NotificationCenter.default, unplugged),
    ]
  }

  // MARK: 收尾

  /// 文件收好之后（只录麦克风是 MicrophoneCapture 的 finished；没拿到授权、没开起来时没有文件）：HUD 和停止项收掉、挪文件、
  /// 画波形 poster；飞入的起点是 HUD 的位置
  private func finish(_ reason: ScreenRecorder.Reason, microphoneDenied: Bool = false) {
    let duration = recorded
    Log.record.info("录音结束：\(reason.logLabel) · \(duration.components.seconds) 秒")
    let started = began
    startDeadline?.cancel()
    capture = nil
    tearDown()
    // 挪文件在主线程外（保存目录可能在卡住的网络盘上，P2）：挪好了再删「进行中」记录（挪到一半退出 / 闪退的，下次启动
    // 照样由 recover 接手）、交回
    Task {
      let (file, moved, denied) = await ScreenRecorder.settle(
        temp, into: directory, medium: .audio,
        keeps: started && reason != .discarded && reason != .cancelled)
      defaults.removeObject(forKey: ScreenRecorder.Medium.audio.inProgressKey)
      defaults.removeObject(forKey: ScreenRecorder.Medium.audio.partsKey)
      var result = ScreenRecorder.Result(
        file: file, moved: moved, moveDenied: denied, duration: duration, reason: reason,
        region: region)
      result.microphoneDenied = microphoneDenied
      if moved { result.poster = Self.waveform(levels.envelope) }
      onFinish(result)
    }
  }

  /// 待录时挂的 Esc 注销（只注销自己挂的：别的会话这时可能挂着它的）
  private func dropEscape() {
    if let escapeWatch { NSWorkspace.shared.notificationCenter.removeObserver(escapeWatch) }
    escapeWatch = nil
    guard let escape else { return }
    self.escape = nil
    hotKeys?.unregisterEscape(escape)
    hud?.setEscapes(false)
  }

  /// 待录时前台换了：换到别的 App（不是打开时那个、也不是本 App）= 去别处干活了，注销 Esc；条照旧开着（点 ✕ 或再按快捷键）
  private func frontChanged(to pid: pid_t?) {
    guard let pid, Self.dropsEscape(activated: pid, front: escapeFront, own: getpid()) else {
      return
    }
    dropEscape()
  }

  /// 待录条开着时换到这个 App 要不要注销 Esc（纯函数，配单测）
  nonisolated static func dropsEscape(activated: pid_t, front: pid_t?, own: pid_t) -> Bool {
    activated != own && activated != front
  }

  /// HUD、停止项、计时、防睡眠、中断监听收掉（收 HUD 前记下飞入的起点）；可以重复调
  private func tearDown() {
    dropEscape()
    if let hud { region = Self.flightStart(hud: hud.screenFrame) }
    timer?.invalidate()
    timer = nil
    hud?.close()
    hud = nil
    if let stopItem { NSStatusBar.system.removeStatusItem(stopItem) }
    stopItem = nil
    island?.endActivity(Self.islandActivity)
    endActivity()
    for (center, token) in observers { center.removeObserver(token) }
    observers = []
  }

  // MARK: 纯函数（配单测）

  /// 待录的控制条出来时旁白说的：设了录音快捷键就带上「再按一次」
  nonisolated static func readyAnnouncement(key: String?) -> String {
    key.map { String(localized: "录音控制条已打开，再按一次 \($0) 或点「开始录音」开始") }
      ?? String(localized: "录音控制条已打开，点「开始录音」开始")
  }

  /// 开头 silenceWindow 里一次都没到门槛：HUD 出「没听到声音」；听到过就收起（之后再安静也不再出）
  nonisolated static func showsSilence(heard: Bool, recorded: Duration) -> Bool {
    !heard && recorded >= silenceWindow
  }

  /// 一块声音样本的电平（dBFS，按均方根，同 AVAudioRecorder.averagePower 的口径；录音第 6 批：录屏管线给的系统声音 /
  /// 麦克风样本没有现成的 metering，在 RecordingEvents 的样本回调里算）。没有样本、全是 0（数字静音）算 −120
  nonisolated static func power(_ samples: [Float]) -> Float {
    guard !samples.isEmpty else { return -120 }
    let meanSquare = samples.reduce(0) { $0 + $1 * $1 } / Float(samples.count)
    return max(-120, 10 * log10(meanSquare))
  }

  /// 电平竖条的高度（HUD 的电平、波形 poster 共用）：−50 dB 及以下 2 pt，0 dB 到 tallest，中间按 dB 线性
  nonisolated static func meterHeight(_ decibels: Float, tallest: CGFloat = 20) -> CGFloat {
    let fraction = CGFloat((min(max(decibels, -50), 0) + 50) / 50)
    return 2 + (tallest - 2) * fraction
  }

  /// 包络按条数重新分组（每条取那一段的最大）；比条数少时按比例重复
  nonisolated static func resample(_ values: [Float], to count: Int) -> [Float] {
    guard !values.isEmpty, count > 0 else { return [] }
    return (0..<count).map { index in
      let from = index * values.count / count
      let to = max(from + 1, (index + 1) * values.count / count)
      return values[from..<to].max() ?? values[from]
    }
  }

  /// 飞入的起点（录音没有选区）：HUD 的中心、HUD 那么高、poster 的宽高比——从小卡长到常驻缩略图那么大（S1 录音版）
  nonisolated static func flightStart(hud: CGRect) -> CGRect {
    let width = (hud.height * posterSize.width / posterSize.height).rounded()
    return CGRect(
      x: (hud.midX - width / 2).rounded(), y: hud.minY, width: width, height: hud.height)
  }

  /// 波形 poster（A5-a）：HUD 底色（不透明的 solidFill）上一排 HUD 主文字色的竖条（宽 3、间隔 2、左右各留 14，竖直居中、最高 poster 高的 56%），
  /// 按 2x 出图，和视频卡同尺寸比例；飞入、录音卡、减弱动态效果时岛的小图都用它
  static func waveform(_ envelope: [Float]) -> CGImage? {
    let size = posterSize
    let scale: CGFloat = 2
    guard let space = CGColorSpace(name: CGColorSpace.sRGB),
      let context = CGContext(
        data: nil, width: Int(size.width * scale), height: Int(size.height * scale),
        bitsPerComponent: 8, bytesPerRow: 0, space: space,
        bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue
          | CGBitmapInfo.byteOrder32Little.rawValue)
    else { return nil }
    context.scaleBy(x: scale, y: scale)
    context.setFillColor(Style.HUD.solidFill.cgColor)
    context.fill(CGRect(origin: .zero, size: size))
    let (bar, gap, margin) = (CGFloat(3), CGFloat(2), CGFloat(14))
    let count = Int((size.width - 2 * margin + gap) / (bar + gap))
    let left = (size.width - CGFloat(count) * (bar + gap) + gap) / 2
    let levels = resample(envelope.isEmpty ? [-120] : envelope, to: count)
    for (index, level) in levels.enumerated() {
      let height = meterHeight(level, tallest: (size.height * 0.56).rounded())
      let rect = CGRect(
        x: left + CGFloat(index) * (bar + gap), y: (size.height - height) / 2, width: bar,
        height: height)
      context.addPath(
        CGPath(
          roundedRect: rect, cornerWidth: bar / 2, cornerHeight: min(bar, height) / 2,
          transform: nil))
    }
    context.setFillColor(Style.HUD.text.cgColor)
    context.fillPath()
    return context.makeImage()
  }
}
