// 录屏会话（录屏第 1 批，PLAN §10「录屏与录音」；框选是 RegionSelector.record / SelectionView 的 .record 模式）：
// 系统录制管线 SCRecordingOutput 直接写 mp4（H.264 / HEVC、原始 / 标准清晰度、30 / 60 fps、光标可关、sRGB，设置 › 录制「录屏」；
// 它没有码率开关，文件大小只能靠编码和分辨率调：第二轮体检 R1，见 Sharpness / Codec），先写到和快速保存目录
// 同一个卷、系统不清理的地方（workFile：Application Support 或保存目录里的隐藏文件），写完挪进快速保存目录（同卷只是改名）。
// 选区按相交面积最大的屏录；整屏不设 sourceRect。
// 开录前先倒数（录屏第 2 批，拍板 R9-a，设置里可选 0 / 3 / 5 秒）：数完才开流、倒数不进文件；倒数期间边框走蚂蚁线、
// 录制 HUD（RecordingHUD）数秒，Esc 走临时热键（HUD 不当 key），✕ / Esc / 再按录屏快捷键取消，点数字马上开始。
// 本 App 的窗口（R4-a）：过滤器排除整个本 App，只把几类面板（剪贴板、启动器、翻译、⌘Y、钉图、设置窗）列进例外
// （ScreenCapture.recordedOwnWindows；2026-12-11 起还有本 App 的菜单），外加点按圈的窗口（InputOverlay，见下）；录制中每秒
// 比一次它们的窗口号（本 App 的菜单开着时每 0.1 s，watchMenus），变了（第一次呼出的面板、新钉图、菜单）就换过滤器。
// 录制中：选区外一圈静止的强调色边框（整屏不画）+ 录制 HUD（红点、计时、放弃、停止）+ 刘海岛耳朵上的录制记号，
// 耳朵不露时菜单栏另起一个「■」停止项（左键即停；计时只在 HUD 上，2026-12-08）；期间不让系统闲置睡眠。放弃（HUD 的 ✕ 点两下）= 停流、删文件、不挪。
// 锁屏、睡眠、显示器睡眠、被录的屏变了、磁盘剩余不到 1 GB、系统停止流：和用户停止走同一条收尾（停流 → 等文件写完 →
// 挪文件 → 回调），保存已录的部分，原因写进结果岛。开录时把临时文件路径记进偏好，闪退后下次启动由 recover 接手
// （第 0 批实测：文件由系统进程 replayd 写，本 App 被 kill -9 后它自己收尾、文件能播）。
// 委托和样本输出在后台线程回调（第 0 批实测）：RecordingEvents 是 nonisolated、无状态的类，只把 Sendable 的事件投进
// AsyncStream，会话在主线程逐个消费（mac-native §3）。停流不等 stopCapture 回来，收尾只看事件和超时。
// 挪进快速保存目录后取最后一帧当 poster（录屏第 3 批，拍板 R11-a）：AppDelegate 拿它从选区飞到右下角、交给常驻缩略图的视频卡。
// 声音和点按（录屏第 4 批）：录制条的开关（系统声音、麦克风、显示点按，偏好记住上次；第四个显示按键见下）开录时读一次，按它配流、录什么
// 挂什么空输出；两种声音系统混成一条 AAC 音轨（第 0 批实测）。麦克风授权在遮罩收起后、倒数前问（C1-a：遮罩开着时系统框会被
// 压住，等框时要停就当取消），拒绝 / 受限照样开录、不带麦克风，警告岛、开关弹回，拒绝过的收尾时再打开系统设置（开录前打开
// 会盖住选区、录进画面）。录制中改不了（updateConfiguration 会停录），HUD 上的声音状态只读；开录时的输入设备断开了录屏不停，
// HUD 麦克风变橙、结果岛补「后半段没有麦克风声音」。
// 显示点按（手测反馈第 1 批，2026-10-01）不用系统的 showMouseClicks（圈又小又淡，还要 BGRA、文件不带色彩标记）：开着时
// 开流前在被录区域上盖一块 InputOverlay 自己画圈，它的窗口号并进过滤器的例外才录得进画面（exceptedOwnWindows）；
// 停止 / 放弃 / 取消那一刻和边框、HUD 一起收。
// 显示按键（手测反馈第 2 批，2026-10-01；录制条的第四个开关）：按下的键显示在同一块 InputOverlay 底部的胶囊里（两个开关
// 任一开着就建这块窗口）。全局键盘监听要辅助功能授权：遮罩开着时点开关只记偏好，开录时（倒数前）发现没授权这次不显示、
// 警告岛、开关弹回，录屏照常；收尾时才打开系统设置的辅助功能页（Result.keysDenied，同麦克风：开录前打开会盖住选区、录进画面）。
// 麦克风和辅助功能这次都没有授权：警告岛并成一条，收尾时系统设置只开麦克风页（AppDelegate.recorded）。
// 本 App 自己的全局快捷键被 Carbon 热键吃掉、监听收不到，由 AppDelegate 在热键触发时补给 InputOverlay。
// 只录声音（录音第 6 批，拍板 A2-a「复用录屏管线」；会话在 AudioRecorder）：录音的来源是系统声音 / 两者时，AudioRecorder 用这里的
// 只录声音模式（audioOnly）——鼠标所在屏左上角 64 × 64 点、1 fps、输出 128 × 128 像素，过滤器排除整个本 App（没有例外）；不倒数、
// 不画边框、不出录屏 HUD 和停止项、不防睡眠（这些归 AudioRecorder：录音 HUD，防睡眠同录屏连显示器一起防——这里显示器睡眠
// 就停），开始 / 停下 / 每块声音样本的电平 / 两者的麦克风断开交给它（onStarted / onHalted / onLevel / onMicrophoneLost）。麦克风授权（两者）、开流、中断、写完后把音轨无损导出成 m4a（extractAudio）、挪文件、「进行中」
// 记录都照录屏走这里，medium 是 .audio（录音的偏好键、「录音 <开录时刻>.m4a」）。
// 暂停 / 继续（issue #48，拍板页 VTDuHoPgFhX3Q4sCqrgaCH「全部按推荐」，PLAN §10「录制暂停」）：SCRecordingOutput 没有暂停，
// 暂停 = 停流、这一段写完落盘（不录屏幕、不占麦克风、不防睡眠，菜单栏的录制指示灭），继续 = 写到新的工作文件、新开一条流
// （同一条流停了不能再开，实录 -3812；新建到开始录 0.09 s），不倒数。暂停中锁屏、睡眠、显示器睡眠不结束（回来接着录），
// 被录的屏变了、再按快捷键、放弃照常收尾。计时和时长不算暂停的时间。停止时几段由 RecordingJoin 拼成一个 mp4（只录声音的
// 直接导出成一个 m4a），超过 1 s 出「正在存储…」岛；拼不成各段分开存、结果岛说一声。「进行中」另记所有段（partsKey），
// 闪退后下次启动同样先拼。从没暂停过的录制只有一段，走原来的路。
// 摄像头（2026-12-19 拍板 R1–R2，PLAN §10「录屏叠加摄像头」）：屏幕上的圆形小窗（RecordCamera，框选时就出来了）录屏照常录进去
// ——它的窗口号并进过滤器的例外（exceptedOwnWindows），不另外合成。授权同麦克风：遮罩收起后、倒数前问（camera 那一步，麦克风
// 之后、显示按键之前），被拒照样开录、不带摄像头，警告岛和麦克风 / 辅助功能的并成一条（deniedNotice），拒绝过的收尾时打开
// 系统设置（Result.cameraDenied，麦克风页优先）。录制中 HUD 上那颗开 / 关小窗，每秒比一次的换过滤器跟上；暂停时小窗留着
// （暂停中锁屏 / 睡眠才停摄像头，继续或解锁回来再开）；停的那一刻边框、HUD 先收，小窗等文件写完（tearDown）才收——不然视频
// 最后几帧没有它（GIF 每一圈结尾闪一下）。默认位置让开录制 HUD 和按键胶囊（cameraAvoid）。

import AVFoundation
import AppKit
import OSLog
import ScreenCaptureKit

/// 录制委托 + 空样本输出：只把发生了什么投进会话的事件流。录什么就挂什么空输出（第 0 批实测：不挂时系统日志每帧一条
/// 「stream output NOT found. Dropping frame」，挂了 0 条）：画面一路 .screen，开了系统声音 / 麦克风再挂 .audio /
/// .microphone（ScreenRecorder.configure 给出挂哪几路），样本都直接丢；只录声音时（meters，录音第 6 批）声音那两路的每一块
/// 在回调线程里算个电平，只把 dB 投出去（CMSampleBuffer 不带出回调）
nonisolated final class RecordingEvents: NSObject, SCRecordingOutputDelegate, SCStreamDelegate,
  SCStreamOutput, Sendable
{
  enum Event: Sendable {
    /// 开始写文件：计时零点
    case started
    /// 文件写完
    case finished
    /// 写入失败（文件里可能已经有一部分）
    case failed(String)
    /// 流停了（控制中心「停止共享」、系统中止……）
    case stopped(domain: String, code: Int, text: String)
    /// 会话自己投的：要停（点停止、中断、放弃、倒数中取消）、开始 / 写完超时
    case stop(ScreenRecorder.Reason)
    case startTimedOut, finishTimedOut
    /// 倒数：过了一秒、点了数字马上开始
    case tick, startNow
    /// 暂停 / 继续（录制中才认，暂停中、继续到一半的再点不算）
    case togglePause
    /// 只录声音：一块声音样本的电平（dBFS）、是不是麦克风那一路
    case level(Float, microphone: Bool)
  }

  let feed: AsyncStream<Event>.Continuation
  /// 算不算电平（只录声音时；录屏不算，样本照旧直接丢）
  let meters: Bool
  /// 边录边转（转文字第 5 批，LiveHooks.listen）：声音的每一块交给它（它在这个线程里换好格式、只投 Sendable 的输入）；
  /// 第二个参数是不是麦克风那一路
  let listen: (@Sendable (CMSampleBuffer, Bool) -> Void)?

  init(
    feed: AsyncStream<Event>.Continuation, meters: Bool = false,
    listen: (@Sendable (CMSampleBuffer, Bool) -> Void)? = nil
  ) {
    self.feed = feed
    self.meters = meters
    self.listen = listen
  }

  func recordingOutputDidStartRecording(_ recordingOutput: SCRecordingOutput) {
    feed.yield(.started)
  }

  func recordingOutputDidFinishRecording(_ recordingOutput: SCRecordingOutput) {
    feed.yield(.finished)
  }

  func recordingOutput(_ recordingOutput: SCRecordingOutput, didFailWithError error: any Error) {
    // 原话（可能带文件名）只给界面，日志里只记域和代码
    Log.record.error("录屏写入失败：\(Log.reason(error))")
    feed.yield(.failed(error.localizedDescription))
  }

  func stream(_ stream: SCStream, didStopWithError error: any Error) {
    let error = error as NSError
    feed.yield(.stopped(domain: error.domain, code: error.code, text: error.localizedDescription))
  }

  /// 空输出：样本直接丢（录制管线自己写文件）；只录声音时声音的每一块算完电平就投（录音 HUD 的电平条、「没听到声音」）；
  /// 边录边转时声音的每一块另交给 listen
  func stream(
    _ stream: SCStream, didOutputSampleBuffer sampleBuffer: CMSampleBuffer,
    of type: SCStreamOutputType
  ) {
    guard type != .screen else { return }
    listen?(sampleBuffer, type == .microphone)
    guard meters, let samples = Self.floatSamples(sampleBuffer) else { return }
    feed.yield(.level(AudioRecorder.power(samples), microphone: type == .microphone))
  }

  /// 一块声音样本读成数组：只认 Float32 线性 PCM（各声道放在一起算，交错 / 不交错都行）。系统声音、麦克风实测都是 Float32
  /// （录音第 6 批实录，RecordingProbeTests.audioRecorderSystemTake）。
  /// ponytail: 别的格式（整数 PCM、压缩的）整块跳过、不算电平：只录系统声音时只是电平竖条不动；「两者」时麦克风那一路一直是
  /// −120，5 s 后会误报「没听到声音」（文件里其实有人声）。真遇到了按 ASBD 的 mBitsPerChannel / kAudioFormatFlagIsSignedInteger
  /// 把 Int16 / Int32 换算成 Float 再算 power，或者投一个「这一路测不了」让 AudioRecorder 不看「没听到声音」
  static func floatSamples(_ buffer: CMSampleBuffer) -> [Float]? {
    guard let format = buffer.formatDescription?.audioStreamBasicDescription,
      format.mFormatID == kAudioFormatLinearPCM, format.mFormatFlags & kAudioFormatFlagIsFloat != 0,
      format.mBitsPerChannel == 32, let bytes = try? buffer.dataBuffer?.dataBytes()
    else { return nil }
    return bytes.withUnsafeBytes { Array($0.bindMemory(to: Float.self)) }
  }
}

final class ScreenRecorder: NSObject {
  /// 选区短边至少这么多点（13 条默认细节：太小的录出来看不清）
  static let minimumSide: CGFloat = 64
  /// 清晰度（第二轮体检 R1）：系统的录制输出没有码率 / 画质开关，码率跟着「编码 × 分辨率」走，文件嫌大只能从这两样下手
  /// （调研实测，同一段内容比原始 + H.264：标准小 55%，HEVC 小 37%，标准 + HEVC 小 68%；降帧率只小 5%）
  nonisolated enum Sharpness: String, Sendable {
    /// 屏幕的像素（Retina 屏每点 2 像素）
    case original
    /// 按 1x 点尺寸录：Retina 屏上宽高各减半；1x 的屏上和原始一样
    case standard
  }

  /// 编码。宽或高超过 maxSide 就等比缩：硬件编码卡边长（M3 实测：H.264 4096 × 2880、2560 × 4096 是硬件，4224 宽就退软件
  /// 编码、跟不上实时；HEVC 8192 × 4320 硬件能编）。ponytail: HEVC 的上限只用 VideoToolbox 探过硬件能不能编，
  /// 没有 5K / 6K 屏整屏实录过；真录不了就把它也降到 4096
  nonisolated enum Codec: String, Sendable {
    case h264, hevc

    var type: AVVideoCodecType { self == .hevc ? .hevc : .h264 }
    var maxSide: Int { self == .hevc ? 8192 : 4096 }

    /// 这次真用哪个：选了 HEVC 但这台机器的录制输出不支持（和芯片有关）就退回 H.264
    static func effective(_ wanted: Codec, available: [AVVideoCodecType]) -> Codec {
      wanted == .hevc && !available.contains(.hevc) ? .h264 : wanted
    }
  }
  /// 临时文件所在卷剩余不到这么多就停
  nonisolated static let minimumFreeBytes: Int64 = 1_000_000_000

  /// 录的是什么（录音第 5 批起，录屏和录音共用收尾挪文件、闪退恢复、结果岛、菜单栏停止项）：叫法、文件扩展名、
  /// 「进行中」记在哪个偏好键
  enum Medium {
    case screen, audio

    /// 界面上的叫法（名词：读屏「录屏，1 分 5 秒」、截图历史里一条的种类、设置 › 录制的分节名）。动作「录屏」英文是
    /// Record Screen，这里是 Screen Recording：显式 key。句子里要提到的写成两句整句，不插它
    var nounResource: LocalizedStringResource {
      self == .screen
        ? LocalizedStringResource("record.noun.screen", defaultValue: "录屏", comment: "名词：一段录屏")
        : LocalizedStringResource("record.noun.audio", defaultValue: "录音", comment: "名词：一段录音")
    }
    var noun: String { String(localized: nounResource) }
    /// 存盘文件名的前缀（「录屏 <开录时刻>.mp4」）：跟起名那一刻的界面语言，起好之后不再比对
    var fileNoun: String {
      self == .screen
        ? String(
          localized: "record.fileName.screen", defaultValue: "录屏",
          comment: "录屏的默认文件名前缀：「录屏 2026-09-24 22.46.10.mp4」")
        : String(
          localized: "record.fileName.audio", defaultValue: "录音",
          comment: "录音的默认文件名前缀：「录音 2026-09-24 22.46.10.m4a」")
    }
    /// 进行中的临时文件名的前缀（workFile）：不翻——只按偏好里记的路径认，换了语言也照样是这个名字
    var workNoun: String { self == .screen ? "录屏" : "录音" }
    var ext: String { self == .screen ? "mp4" : "m4a" }
    var inProgressKey: String {
      self == .screen ? Prefs.screenRecordingInProgress : Prefs.audioRecordingInProgress
    }
    /// 暂停过的录制：所有段的路径（按顺序，第一段就是 inProgressKey 那个）
    var partsKey: String {
      self == .screen ? Prefs.screenRecordingParts : Prefs.audioRecordingParts
    }
  }

  /// 为什么停（第一个为准）
  nonisolated enum Reason: Equatable, Sendable {
    /// 点停止项、再按快捷键、菜单栏 / 启动器、退出 App、控制中心「停止共享」
    case user
    /// 倒数中取消（✕、Esc、再按录屏快捷键）：没开流、没有文件，不出岛
    case cancelled
    /// 录制中点了两下放弃：停流、删文件，不挪、不留闪退记录
    case discarded
    case locked, sleep, displaySleep, screenChanged, lowDisk
    /// 录成 GIF 的录满 1 分钟（issue #73，VideoExport.maxSeconds：再长转的时候也只转前 1 分钟）
    case gifLimit
    /// 录音：开录时的输入设备断开了（录音第 5 批；录屏的麦克风断开不停，见 Result.microphoneLost）
    case microphoneLost
    /// 流被系统停了（「停止共享」以外）
    case system(code: Int, text: String)
    /// 没开起来（授权以外）、写入失败、没按时写完
    case failed(String)
    /// startCapture 报 -3801 / -3802：屏幕录制授权问题（录屏、录系统声音）
    case denied
    /// 录音（只录麦克风）没有麦克风授权：不录（录音第 5 批；第 6 批和屏幕录制的 denied 分开，录系统声音也走录屏管线）
    case noMicrophoneAccess

    /// 日志里的原因：只有种类和代码（失败的原话可能带文件名，不记）。用英文标识：在 Log 调用外面拼的词不进多语言目录
    var logLabel: String {
      switch self {
      case .system(let code, _): "system \(code)"
      case .failed: "failed"
      default: "\(self)"
      }
    }

    /// 岛的详情里的原因（简短）；正常停止 nil
    var note: String? {
      switch self {
      case .user, .cancelled, .discarded: nil
      case .locked: String(localized: "锁屏时已自动停止")
      case .sleep: String(localized: "睡眠前已自动停止")
      case .displaySleep: String(localized: "显示器睡眠时已自动停止")
      case .screenChanged: String(localized: "屏幕有变化，已自动停止")
      case .lowDisk: String(localized: "磁盘剩余不到 1 GB，已自动停止")
      case .gifLimit: String(localized: "GIF 最长 1 分钟，已自动停止")
      case .microphoneLost: String(localized: "麦克风断开了，已自动停止")
      // 社区观测多半和磁盘空间有关（PLAN §10 C6）
      case .system(code: SCStreamError.Code.systemStoppedStream.rawValue, _):
        String(localized: "系统停止了录制，看看磁盘空间")
      // -3820：麦克风采集出错（设备被占用、驱动出错……），流随之停了（第 4 批）
      case .system(code: SCStreamError.Code.failedToStartMicrophoneCapture.rawValue, _):
        String(localized: "麦克风出了问题，已自动停止")
      case .system(let code, _): String(localized: "系统停止了录制（错误 \(String(code))）")
      case .failed(let text): text
      case .denied: String(localized: "没有屏幕录制授权")
      case .noMicrophoneAccess: String(localized: "没有麦克风授权")
      }
    }
  }

  struct Result {
    /// 录下的文件：挪进快速保存目录的那份；挪不过去时是留在 workFile 那里的那份（moved 为 false）；nil = 没有录下东西
    var file: URL?
    var moved: Bool
    /// 挪不进去是因为没有写权限（文件夹授权被拒、只读的文件夹）：岛上给「去授权」「更改保存位置」（第四轮体检 U7）
    var moveDenied = false
    var duration: Duration
    var reason: Reason
    /// 录的区域（点，全局坐标；整屏就是那块屏）：飞入的起点
    var region: CGRect = .zero
    /// 最后一帧（挪进快速保存目录了才取；文件太短、取不到是 nil）
    var poster: CGImage?
    /// 录制中开录时的麦克风断开了（录屏没停，后半段没有麦克风声音；第 4 批）
    var microphoneLost = false
    /// 开着麦克风、但之前就拒绝过授权（不是这次刚在系统框里点的）：AppDelegate 收尾时打开系统设置的麦克风页
    var microphoneDenied = false
    /// 开着摄像头、但之前就拒绝过授权（这段没有摄像头小窗）：AppDelegate 收尾时打开系统设置的摄像头页
    /// （microphoneDenied 也在时只开麦克风页）
    var cameraDenied = false
    /// 开着显示按键、但没有辅助功能授权（这段没显示按键）：AppDelegate 收尾时打开系统设置的辅助功能页
    /// （microphoneDenied / cameraDenied 也在时只开那一页）
    var keysDenied = false
    /// 存成了几个文件：暂停过的几段没能拼成一个时各段分开存、有打不开的段时它单独存（file 是第一个），平常是 1
    var pieces = 1
    /// 录成 GIF（issue #73）：file 是还没挪的那段录像（暂停过的已拼好，「进行中」还记着它），AppDelegate 转成 GIF；
    /// 转不成再挪进快速保存目录。中断、失败、拼不成一个的不算，照常存成录屏
    var gif = false
  }

  /// 录制条的四个开关（第 4 批，偏好记住上次；显示按键是手测反馈第 2 批加的）：录不录系统声音、麦克风，画不画点按圈、
  /// 显不显示按下的键（都在 InputOverlay）
  nonisolated struct Options: Equatable, Sendable {
    var systemAudio = true
    var microphone = false
    var showsClicks = false
    var showsKeys = false
    /// 录成 GIF（issue #73）：不录声音、1 分钟自动停，停下后由 AppDelegate 转成 GIF
    var gif = false
    /// 设置里选的麦克风（X18，设置 › 录制；第七轮体检 N8 起录音「两者」也用，AudioRecorder 填）：设备的 uniqueID；
    /// nil = 跟随系统输入
    var chosenMicrophone: String?
    /// 这次真用的：开流那一刻（倒数完）resolveMicrophone 才定——工具栏读开关时也建 Options，不在那里列设备
    var microphoneDevice: String?
    /// 选了一个麦克风、开流时却不在（拔了、关了）：这次跟随系统输入，说一声
    var microphoneMissing = false

    mutating func resolveMicrophone(connected: [String]) {
      microphoneDevice = ScreenRecorder.microphone(chosen: chosenMicrophone, connected: connected)
      microphoneMissing = chosenMicrophone != nil && microphoneDevice == nil
    }

    init(
      systemAudio: Bool = true, microphone: Bool = false, showsClicks: Bool = false,
      showsKeys: Bool = false
    ) {
      self.systemAudio = systemAudio
      self.microphone = microphone
      self.showsClicks = showsClicks
      self.showsKeys = showsKeys
    }

    /// 从偏好读；没存过的按默认（系统声音开，麦克风、显示点按、显示按键、GIF 关，同 Prefs.registerDefaults；临时偏好域里
    /// 没有注册域）。GIF 开着时这次不录声音（两个声音开关自己记的值不动，录制条上照原样画、变灰）
    init(_ defaults: UserDefaults) {
      gif = defaults.bool(forKey: Prefs.screenRecordGIF)
      systemAudio = !gif && defaults.object(forKey: Prefs.screenRecordSystemAudio) as? Bool ?? true
      microphone = !gif && defaults.bool(forKey: Prefs.screenRecordMicrophone)
      showsClicks = defaults.bool(forKey: Prefs.screenRecordShowsClicks)
      showsKeys = defaults.bool(forKey: Prefs.screenRecordShowsKeys)
      chosenMicrophone = defaults.string(forKey: Prefs.screenRecordMicrophoneDevice)
    }
  }

  /// 这台 Mac 现在接着的麦克风（设置 › 录制的选单、开录时核对选的还在不在）：内建的和外接的（USB、蓝牙、虚拟声卡）
  nonisolated static func microphones() -> [(id: String, name: String)] {
    AVCaptureDevice.DiscoverySession(
      deviceTypes: [.microphone, .external], mediaType: .audio, position: .unspecified
    ).devices.map { ($0.uniqueID, $0.localizedName) }
  }

  /// 选的麦克风还接着就用它，不在了跟随系统（纯函数，配单测）
  nonisolated static func microphone(chosen: String?, connected: [String]) -> String? {
    chosen.flatMap { connected.contains($0) ? $0 : nil }
  }

  /// 这一次用哪个麦克风（纯函数，配单测；第七轮体检 N8 录屏录音共用）：选的那个接着就用它，没选、选的不在了是系统默认的输入
  /// （systemDefault；一个输入都没有时 nil）；missing：选了却不在（开录时岛上说一声）
  nonisolated static func microphone(
    chosen: String?, connected: [String], systemDefault: String?
  ) -> (id: String?, missing: Bool) {
    let picked = microphone(chosen: chosen, connected: connected)
    return (picked ?? systemDefault, chosen != nil && picked == nil)
  }

  /// 按偏好（设置 › 录制「麦克风」）这一次用的设备：录音开录、录制条 / 录音控制条麦克风开关的提示用（第七轮体检 N8）。
  /// 选过才列设备（DiscoverySession，进程里第一次约 70 ms），开录、提示要显示时才调
  static func microphoneInUse(_ defaults: UserDefaults) -> (
    device: AVCaptureDevice?, missing: Bool
  ) {
    let chosen = defaults.string(forKey: Prefs.screenRecordMicrophoneDevice)
    let system = AVCaptureDevice.default(for: .audio)
    let pick = microphone(
      chosen: chosen, connected: chosen == nil ? [] : microphones().map(\.id),
      systemDefault: system?.uniqueID)
    let device = pick.id.flatMap { $0 == system?.uniqueID ? system : AVCaptureDevice(uniqueID: $0) }
    return (device, pick.missing)
  }

  /// 开录前麦克风这一步怎么走（纯函数，配单测）
  nonisolated enum MicrophoneAccess: Equatable {
    /// 开关关着：不录、不问
    case unused
    /// 已允许：录
    case granted
    /// 没问过：这时才问（遮罩已收起），倒数等它返回
    case ask
    /// 拒绝过 / 受限：不再问，照样开录、不带麦克风，警告岛、开关弹回，收尾时打开系统设置
    case denied
  }

  /// 开录前显示按键这一步怎么走（纯函数，配单测）
  nonisolated enum KeysAccess: Equatable {
    /// 开关关着：不显示、不看授权
    case unused
    /// 有辅助功能授权：显示
    case granted
    /// 没有：照样开录、不显示按键，警告岛、开关弹回，收尾时打开系统设置
    case denied
  }

  /// poster 长边最多这么多像素：够飞行卡片起飞时铺满选区、落地后缩成卡片，不解整张 5K
  nonisolated static let posterMaxSide: CGFloat = 1600
  /// 只录声音时录的那一小块（点，屏内左上角）和输出的像素边长（A2-a，第 0 批实测：64 × 64 点、1 fps 的文件 3 s 才 19 KB）
  nonisolated static let audioOnlySide: CGFloat = 64
  nonisolated static let audioOnlyPixels = 128

  /// 录屏还是只录声音（audioOnly，录音第 6 批）：「进行中」记在哪个键、存成什么名字
  private let medium: Medium
  /// 选区（点，全局坐标，对齐到像素，夹在那块屏里）
  private let region: CGRect
  /// ScreenCaptureKit 的 sourceRect（屏内、点、原点左上）；整屏时不设
  private let source: CGRect
  private let isFullScreen: Bool
  /// 拖过的录制条的右下角（全局坐标）：录制 HUD 接在那里
  private let barCorner: CGPoint?
  /// 被录的屏：编号、开录时的 frame 和每点像素（变了就停）
  private let displayID: CGDirectDisplayID
  private let screenFrame: CGRect
  private let scale: CGFloat
  /// 设置 › 录制「录屏」（开录时读一次）：帧率 30 / 60、开录前倒数几秒、画不画光标、清晰度、编码、按键里只显示快捷键
  private let frameRate: Int
  private let countdown: Int
  private let showsCursor: Bool
  private let sharpness: Sharpness
  private let codec: Codec
  private let shortcutsOnly: Bool
  /// 正在倒数（还没开录）：这几秒里便签屏幕边缘的药丸不响应鼠标（AppDelegate.canFanNotes）
  private(set) var isCountingDown = false
  /// 录制条的四个开关（开录时读一次）；microphone 在问过授权后改成这次真录不录，showsKeys 在看过辅助功能授权后
  /// 改成这次真显不显示
  private var options: Options
  /// 麦克风被拒时的警告岛（单测 / 实录自检里是 nil）
  private weak var island: Island?
  /// 开录时录的那个麦克风（AVCaptureDevice.uniqueID；选的那个，没选是默认输入）：它断开了算「麦克风断开」；录音「两者」
  /// 拿它在录音 HUD 上写设备名（第七轮体检 N8）
  private(set) var microphoneID: String?
  private var microphoneLost = false
  private var microphoneDenied = false
  /// 选的麦克风不在的提示说过了（继续时 makeStream 会再核一遍，不每次继续都弹）
  private var warnedMicrophoneMissing = false
  /// 正在等麦克风 / 摄像头授权框（屏幕上还没有边框和 HUD）；这期间要停就记下，框返回后当取消
  private var askingPermission = false
  private var stoppedWhileAsking = false
  /// 麦克风授权此刻的状态、没问过时怎么问（单测换掉：不读真状态、不真弹框）
  var microphoneStatus = { Permissions.microphoneStatus }
  var requestMicrophone = Permissions.requestMicrophone
  /// 摄像头小窗（录屏才有：框选时就跟着选区出来了，开录后归这里管；单测里是 nil）
  private let camera: RecordCamera?
  /// 开着摄像头、但之前就拒绝过授权：收尾时打开系统设置的摄像头页
  private(set) var cameraDenied = false
  /// 摄像头授权此刻的状态、没问过时怎么问（单测换掉）
  var cameraStatus = { Permissions.cameraStatus }
  var requestCamera = Permissions.requestCamera
  /// 开着显示按键却没有辅助功能授权（这段不显示）；授权此刻的状态（单测换掉）
  private(set) var keysDenied = false
  var accessibilityTrusted = { Permissions.isAccessibilityTrusted }
  /// 只录声音时交给 AudioRecorder 的：开始写了（出录音 HUD、计时从这时起）、停了（HUD 那一刻就收）、一块声音样本的电平
  /// （dB、是不是麦克风那一路）、录制中开录时的麦克风断开了（录音 HUD 出橙字）
  var onStarted: () -> Void = {}
  var onHalted: () -> Void = {}
  var onLevel: (Float, Bool) -> Void = { _, _ in }
  var onMicrophoneLost: () -> Void = {}
  /// 只录声音时暂停了 / 继续录起来了（录音 HUD、计时、防睡眠归 AudioRecorder）
  var onPaused: (Bool) -> Void = { _ in }
  /// 这次真录不录麦克风（开关开着且有授权；开始写了之后才定）
  var capturesMicrophone: Bool { options.microphone }
  /// 倒数期间临时注册 Esc 用（单测 / 实录自检里是 nil：没有 Esc，只能点 ✕）
  private weak var hotKeys: HotKeyCenter?
  /// 快速保存目录；进行中的文件在和它同一个卷的 workFile
  private let directory: URL
  /// 第一段写到的工作文件（「进行中」记的就是它）
  private let temp: URL
  /// 所有段（按顺序，最后一个是正在写 / 最后写的那段；没暂停过就只有 temp）
  private var parts: [URL]
  /// 暂停中（从点暂停到继续的那一段真开始写；继续到一半还算暂停，HUD 不提前说在录）
  private(set) var isPaused = false
  /// 暂停之前录了多久、这一段从什么时候开始写（计时不算暂停的时间）
  private var recordedBefore: Duration = .zero
  private var resumedAt: ContinuousClock.Instant?
  /// 正在看剩余空间（主线程外，第五轮体检 P2）：上一次还没回来（网络盘卡住）就不再起，免得一次次堆着占线程
  private var diskCheck: Task<Void, Never>?
  /// 「进行中」记在哪（单测换成临时偏好域）
  private let defaults: UserDefaults
  private let onFinish: (Result) -> Void
  private let events: AsyncStream<RecordingEvents.Event>
  private let delegate: RecordingEvents
  private var stream: SCStream?
  private var output: SCRecordingOutput?
  /// 第一段开始写的那一刻（开始过没有）和停止的那一刻
  private var startedAt: ContinuousClock.Instant?
  private var endedAt: ContinuousClock.Instant?
  private var startDeadline: Task<Void, Never>?
  private var finishDeadline: Task<Void, Never>?
  /// 用户放弃 / 取消了（第一个为准）：之后不管怎么收尾（写完超时、没开起来、流先停了），结果都按它——删文件、不出失败岛
  private var abandoned: Reason?
  private var border: NSPanel?
  private var hud: RecordingHUD?
  /// 点按圈和按键提示（显示点按 / 显示按键任一开着的录屏才有；只录声音没有）：开流前建、停的那一刻收
  private(set) var inputOverlay: InputOverlay?
  /// 在画面上画（第一次点才建，之后留到录完：窗口号不变，过滤器不用再换）和画的时候临时注册的 Esc
  private var pen: RecordPen?
  private var penEscape: Int?
  private var stopItem: NSStatusItem?
  private var timer: Timer?
  /// 本 App 的菜单开着时每 0.1 s 比一次例外（watchMenus）
  private var menuTimer: Timer?
  private var ticks = 0
  private var activity: NSObjectProtocol?
  private var observers: [(NotificationCenter, NSObjectProtocol)] = []
  /// 当前过滤器里列进例外的窗口号（每秒和此刻的比，变了换过滤器）
  private var exceptedWindows: Set<CGWindowID> = []
  /// 边录边转（转文字第 5 批）：样本交给它，每段开始写、暂停时告诉它
  private let live: LiveHooks?
  private var isRefreshingFilter = false
  /// 录制中重取窗口表、换过滤器的次数（实录探针看）
  private(set) var filterRefreshes = 0

  /// region：选区（点，AppKit 全局坐标）；directory：快速保存目录；defaults：录屏设置从这里读、「进行中」记在这里；
  /// hotKeys：倒数时临时注册 Esc；island：没有麦克风授权时的警告岛（只录声音时还有「正在存储录音…」）；audioOnly：给了就是
  /// 录音的只录声音模式（region 用 audioOnlyRegion，声音开关按它、不读录制条的偏好）；live：边录边转（转文字第 5 批）的
  /// 口子，声音样本交给它、每段开始写和暂停时告诉它；barCorner：拖过的录制条的右下角（全局坐标），录制 HUD 接在那里；
  /// camera：摄像头小窗（录屏才用，录制条上开着摄像头时开录前接手）。选区不在任何屏上时 nil
  init?(
    region: CGRect, directory: URL, defaults: UserDefaults = .standard,
    hotKeys: HotKeyCenter? = nil, island: Island? = nil, audioOnly: Options? = nil,
    live: LiveHooks? = nil, barCorner: CGPoint? = nil, camera: RecordCamera? = nil,
    onFinish: @escaping (Result) -> Void
  ) {
    self.barCorner = barCorner
    self.camera = audioOnly == nil ? camera : nil
    let screens = NSScreen.screens
    guard let (index, _) = RegionSelector.placement(of: region, in: screens.map(\.frame)),
      let displayID = screens[index].displayID
    else { return nil }
    let screen = screens[index]
    let rect = RegionSelector.captureRect(
      region, in: screen.frame, scale: screen.backingScaleFactor)
    self.region = rect.region
    source = rect.source
    isFullScreen = rect.region == screen.frame
    self.displayID = displayID
    screenFrame = screen.frame
    scale = screen.backingScaleFactor
    medium = audioOnly == nil ? .screen : .audio
    if let audioOnly {
      // 只录声音：1 fps、不倒数、不画光标；写的仍是 mp4（录完导出成 m4a），名字「录音 <UUID>.mp4」
      frameRate = 1
      countdown = 0
      showsCursor = false
      sharpness = .original
      codec = .h264
      shortcutsOnly = false
      options = audioOnly
      temp = Self.workFile(for: directory, medium: .audio).deletingPathExtension()
        .appendingPathExtension("mp4")
    } else {
      frameRate = defaults.integer(forKey: Prefs.screenRecordFrameRate) == 60 ? 60 : 30
      countdown = Self.countdownSeconds(defaults.integer(forKey: Prefs.screenRecordCountdown))
      showsCursor = defaults.object(forKey: Prefs.screenRecordShowsCursor) as? Bool ?? true
      sharpness =
        defaults.string(forKey: Prefs.screenRecordSharpness).flatMap(Sharpness.init) ?? .original
      // 选了 HEVC 但录制输出不支持（和芯片有关）：退回 H.264。这里就定下来，输出尺寸的上限跟着真用的编码走
      codec = Codec.effective(
        defaults.string(forKey: Prefs.screenRecordCodec).flatMap(Codec.init) ?? .h264,
        available: SCRecordingOutputConfiguration().availableVideoCodecTypes)
      shortcutsOnly = defaults.bool(forKey: Prefs.screenRecordKeysShortcutsOnly)
      options = Options(defaults)
      temp = Self.workFile(for: directory)
    }
    parts = [temp]
    self.hotKeys = hotKeys
    self.island = island
    self.directory = directory
    self.defaults = defaults
    self.onFinish = onFinish
    let (events, feed) = AsyncStream<RecordingEvents.Event>.makeStream()
    self.events = events
    delegate = RecordingEvents(feed: feed, meters: audioOnly != nil, listen: live?.listen)
    self.live = live
    super.init()
  }

  /// 开录（异步：开起来之后才出边框和停止项），结束时回调 onFinish
  func start() {
    defaults.set(temp.path, forKey: medium.inProgressKey)
    // 各段的记录只属于暂停过的这一条：别留着上一条的（第七轮体检 E12 评审：recover 认它要第一段对得上「进行中」）
    defaults.removeObject(forKey: medium.partsKey)
    Task {
      let reason = await record()
      tearDown()
      var result = await finalize(Self.outcome(reason, abandoned: abandoned))
      result.microphoneLost = microphoneLost
      result.microphoneDenied = microphoneDenied
      result.cameraDenied = cameraDenied
      result.keysDenied = keysDenied
      Log.record.info(
        "\(medium == .screen ? "录屏" : "录音")结束：\(result.reason.logLabel) · \(result.duration.components.seconds) 秒 · \(result.file == nil ? "没有文件" : "\(result.pieces) 个文件，\(result.moved ? "挪进了保存目录" : "留在原地")")"
      )
      // 只录声音的没有画面可取：波形 poster 由 AudioRecorder 画
      if medium == .screen, result.moved || result.gif, let file = result.file {
        let size = Self.outputSize(
          points: region.size, scale: scale, sharpness: sharpness, codec: codec)
        result.poster = await Self.poster(
          of: file, pixels: CGSize(width: size.width, height: size.height))
      }
      onFinish(result)
    }
  }

  /// 停止并保存（点停止项、再按快捷键、中断）。倒数中是取消；开流了还没开始时等开始了再停；已经在停了就不管
  func stop(_ reason: Reason = .user) {
    // 在等麦克风 / 摄像头授权框：流还没开、倒数还没开始，只记下，框返回后直接取消（不进倒数、不开流、不存几乎空的文件）
    if askingPermission {
      stoppedWhileAsking = true
      return
    }
    delegate.feed.yield(.stop(reason))
  }

  /// 暂停 / 继续（HUD 的 ⏸ / ▶、刘海岛、全局快捷键）：录制中才认，倒数、停到一半、暂停或继续到一半时不算
  func togglePause() {
    delegate.feed.yield(.togglePause)
  }

  // MARK: 录制

  /// 录制循环走到哪了（暂停、继续都要等流的回调，期间再来的事件按这个分）
  private enum Phase {
    /// 第一段：开了流，等开始写
    case starting
    case recording
    /// 停了流，等这一段写完
    case pausing
    case paused
    /// 新开了流，等新的一段开始写
    case resuming
  }

  /// 倒数 → 开流 → 等开始 → 等停止（中间可以暂停、继续几次）→ 停流、等文件写完；返回停的原因（第一个为准）
  /// ponytail: 取窗口表和 startCapture 的 await 不罩超时（5 s 开始超时从它们返回后算）：SCK 这两个调用都会返回或抛错、
  /// 没见过卡住；要罩住得把开流挪进子任务、处理超时后才开起来的流，真遇到了再做
  private func record() async -> Reason {
    // 倒数前就听：倒数中锁屏、睡眠、屏幕变了直接取消（不在锁屏界面上开流、不带着旧的屏幕参数开录）
    observeInterruptions()
    watchMenus()
    // 麦克风授权：遮罩已经收起（系统框不会被压住），倒数之前问、等它返回；这期间要停（再按快捷键、锁屏、睡眠、退出）
    // 当取消，同倒数中取消
    let wantsMicrophone = options.microphone
    options.microphone = await microphoneAllowed()
    if stoppedWhileAsking { return .cancelled }
    if options.microphone { watchMicrophone() }
    // 边录边转：麦克风开着但没拿到授权时没有那一路（不空开分析器、不标「我」「对方」）
    live?.lanes(options.microphone, options.systemAudio)
    // 摄像头：框选时小窗已经出来了（有授权的话摄像头也开着），没问过的这时才问；没授权就这次不带（警告岛、开关弹回）
    let withoutMicrophone = wantsMicrophone && !options.microphone
    let wantsCamera = camera != nil && RecordCamera.isOn(defaults)
    let cameraStep = await cameraAllowed(withoutMicrophone: withoutMicrophone)
    let cameraOn = cameraStep.on
    if stoppedWhileAsking { return .cancelled }
    // 显示按键：没有辅助功能授权就这次不显示（警告岛、开关弹回），录屏照常；麦克风、摄像头刚才也没拿到的话并成一条岛
    options.showsKeys = keysAllowed(
      withoutMicrophone: withoutMicrophone, withoutCamera: cameraStep.refused)
    Log.record.info(
      "\(medium == .screen ? "录屏" : "录音")准备：\(Int(region.width))×\(Int(region.height)) pt · 系统声音 \(options.systemAudio ? "开" : "关") · 麦克风 \(options.microphone ? "开" : wantsMicrophone ? "没授权" : "关") · 点按 \(options.showsClicks ? "开" : "关") · 按键 \(options.showsKeys ? "开" : "关") · 摄像头 \(cameraOn ? "开" : wantsCamera ? "没开成" : "关")\(options.gif ? " · GIF" : "") · 倒数 \(countdown) 秒"
    )
    if countdown > 0 {
      guard await countDown() else { return .cancelled }
      // 数完：蚂蚁线停成实线，HUD 换成录制态（红点 pop 后呼吸），开流
      border?.contentView = ScrollBorderView(animates: false)
      hud?.update(.recording(0))
    }
    var stream: SCStream
    do {
      stream = try await openStream()
    } catch {
      return Self.reason(startFailed: error)
    }
    defer {
      startDeadline?.cancel()
      finishDeadline?.cancel()
    }
    var phase = Phase.starting
    var reason: Reason?
    /// 还没开始写就要停（启动途中、继续到一半点了停止）：开始了再停
    var pending: Reason?
    /// 没人要停文件就写完了 = 流自己停了；流停止的原因（另一个后台回调）可能还在路上
    var finished = false
    /// 暂停到一半（等这一段写完）时又点了继续：写完马上继续
    var resumesWhenPaused = false
    /// 继续到一半时锁屏、睡眠了：新的一段一开始写就再停（回到暂停，不录锁屏界面）
    var pausesWhenStarted = false
    for await event in events {
      switch event {
      case .started:
        guard phase == .starting || phase == .resuming else { continue }
        startDeadline?.cancel()
        resumedAt = .now
        live?.span(true)
        if phase == .starting {
          Log.record.info("开始写")
          startedAt = .now
          showChrome()
        } else if pending == nil, pausesWhenStarted {
          pausesWhenStarted = false
          phase = .pausing
          pause(stream)
          continue
        } else {
          showPaused(false)
        }
        phase = .recording
        if let pending {
          reason = pending
          halt(stream)
        }
      case .togglePause:
        switch phase {
        case .recording where reason == nil && !finished:
          phase = .pausing
          pause(stream)
        case .paused:
          phase = .resuming
          camera?.resume()
          do {
            stream = try await resume()
          } catch {
            Log.record.error("录制继续不了：\(Log.reason(error))")
            return .failed(String(localized: "没能继续录制"))
          }
        // 暂停到一半又点了继续（HUD 已经是暂停的样子）：写完这一段再继续；再点一下就是不继续了
        case .pausing:
          resumesWhenPaused.toggle()
        default:
          continue
        }
      case .stop(let why):
        // 放弃 / 取消（倒数刚结束才到的）：结果按它（outcome），不留闪退记录（文件写完就删，这期间闪退也不该被 recover 捡回来）
        if why == .discarded || why == .cancelled {
          abandoned = abandoned ?? why
          defaults.removeObject(forKey: medium.inProgressKey)
          defaults.removeObject(forKey: medium.partsKey)
        }
        switch phase {
        // 继续到一半锁屏、睡眠：还是暂停（新的一段一开始就停），别的原因开始了再停
        case .resuming where Self.keepsPaused(why):
          pausesWhenStarted = true
          camera?.suspend()
        case .starting, .resuming:
          pending = pending ?? why
        case .recording:
          if reason == nil, !finished {
            reason = why
            halt(stream)
          }
        case .pausing, .paused:
          // 暂停中什么都不录：锁屏、睡眠、显示器睡眠不结束，回来接着录（拍板 Q2）；摄像头也停（隐私：没人在看时不亮着），
          // 小窗画占位，继续或解锁回来再开
          if Self.keepsPaused(why) { camera?.suspend() }
          guard !Self.keepsPaused(why), reason == nil else { continue }
          reason = why
          endedAt = endedAt ?? .now
          hideChrome()
          // 暂停中的流已经停了、这一段已经写完；停到一半的等它写完（.finished / 超时）
          if phase == .paused { return why }
        }
      case .startTimedOut:
        guard phase == .starting || phase == .resuming else { continue }
        stopCapture(stream)
        return .failed(
          phase == .starting ? String(localized: "没能开始录制") : String(localized: "没能继续录制"))
      case .stopped(let domain, let code, let text):
        let why = Self.reason(streamStopped: domain, code: code, text: text)
        Log.record.warning("录屏的流停了：\(domain) \(code)")
        switch phase {
        // 暂停时是我们自己停的流，它这时报的停不算
        case .pausing, .paused: continue
        case .starting: return why
        // 继续时新开的那条：停掉它再收尾（万一是迟到的旧事件，新流别在收尾后还开着）
        case .resuming:
          stopCapture(stream)
          return why
        case .recording:
          guard !finished else { return why }
          if reason == nil {
            reason = why
            halt(stream, running: false)
          }
        }
      case .failed(let text):
        if reason == nil, !finished, phase != .pausing, phase != .paused { halt(stream) }
        return Self.reason(writeFailed: text, stopping: reason)
      case .finished:
        if phase == .pausing {
          // 这一段写完了：暂停中（停到一半时叫停的，现在收尾）；暂停到一半点过继续的，接着继续
          if let reason { return reason }
          finishDeadline?.cancel()
          phase = .paused
          if resumesWhenPaused {
            resumesWhenPaused = false
            delegate.feed.yield(.togglePause)
          }
          continue
        }
        // 已暂停、继续到一半时不该有（这一段早写完了 / 新的一段还没开始）：迟到的、重复的不认
        guard phase == .starting || phase == .recording else { continue }
        if let reason { return reason }
        // 等一小会儿流停止的原因（控制中心「停止共享」算正常停），没等到才算意外结束
        finished = true
        halt(stream, running: false, wait: .milliseconds(500))
      case .finishTimedOut:
        guard phase != .paused else { continue }
        return .failed(
          finished ? String(localized: "录制意外结束") : String(localized: "文件没有按时写完"))
      case .level(let power, let microphone):
        onLevel(power, microphone)
      case .tick, .startNow:
        continue
      }
    }
    return reason ?? .user
  }

  /// 开流写 parts 的最后一段：点按圈 / 按键提示的窗口要赶在 makeStream 取窗口表之前建好、露出来，才列得进过滤器的例外
  /// （开流时才建：倒数不进文件，倒数时不用画；万一这次的窗口表里还没有它，每秒比一次的 refreshFilterIfNeeded 会补上；
  /// 没开起来的由 tearDown 收）。开起来了从这时起算 5 s 开始超时
  private func openStream() async throws -> SCStream {
    presentOverlay()
    let stream = try await makeStream()
    try await stream.startCapture()
    self.stream = stream
    let feed = delegate.feed
    startDeadline?.cancel()
    startDeadline = Task {
      // 钟用睡着不走的：这几秒里合了盖，醒来不该马上算超时（对标排查 recording-A5；下面等写完那一处同样）
      try? await Task.sleep(for: .seconds(5), clock: .suspending)
      // 取消了也会马上醒（try? 吞了取消）：别把取消当成超时投出去
      guard !Task.isCancelled else { return }
      feed.yield(.startTimedOut)
    }
    return stream
  }

  /// 暂停：计时停住、停流（这一段写完，等 .finished；10 s 没写完按失败收尾，已录的照样保住），换成暂停的样子
  private func pause(_ stream: SCStream) {
    Log.record.info("暂停")
    live?.span(false)
    recordedBefore = recorded(until: .now)
    resumedAt = nil
    self.stream = nil
    armFinishDeadline(.seconds(10))
    stopCapture(stream)
    showPaused(true)
  }

  /// 继续：新的一段写到新的工作文件（先记进「进行中」：开到一半闪退也找得回前面几段），新开一条流（同一条停了的流不能再
  /// startCapture，实录 -3812）。开起来了等 .started 再算在录
  private func resume() async throws -> SCStream {
    Log.record.info("继续")
    let part =
      medium == .audio
      ? Self.workFile(for: directory, medium: .audio).deletingPathExtension()
        .appendingPathExtension("mp4")
      : Self.workFile(for: directory)
    parts.append(part)
    defaults.set(parts.map(\.path), forKey: medium.partsKey)
    return try await openStream()
  }

  /// 暂停中这些原因不结束录制：什么都不录，回来接着录（纯函数，配单测）
  nonisolated static func keepsPaused(_ reason: Reason) -> Bool {
    [.locked, .sleep, .displaySleep].contains(reason)
  }

  /// 录了多久（不算暂停的时间）：暂停前的几段 + 这一段从开始写到 end
  private func recorded(until end: ContinuousClock.Instant) -> Duration {
    recordedBefore + (resumedAt.map { end - $0 } ?? .zero)
  }

  /// 点按圈 / 按键提示（显示点按 / 显示按键任一开着的录屏才有；只录声音没有）：开流前建、停或暂停的那一刻收
  private func presentOverlay() {
    guard medium == .screen, inputOverlay == nil, options.showsClicks || options.showsKeys else {
      return
    }
    let visible =
      NSScreen.screens.first { $0.displayID == displayID }?.visibleFrame ?? screenFrame
    let overlay = InputOverlay(
      frame: region, clicks: options.showsClicks,
      keysBottom: options.showsKeys
        ? InputOverlay.keysBottom(
          region: region, screen: screenFrame, visible: visible, isFullScreen: isFullScreen)
        : nil, shortcutsOnly: shortcutsOnly)
    overlay.present()
    inputOverlay = overlay
  }

  /// 倒数（拍板 R9-a）：数完才开流（倒数不进文件）。选区边框走蚂蚁线（整屏没有）、HUD 数秒；点数字马上开始，✕ / Esc /
  /// 再按录屏快捷键取消。Esc 是这几秒里临时注册的全局热键（HUD 不当 key，收不到按键），数完 / 取消 / 开录立刻注销；
  /// 注册不上只能用快捷键和 ✕（HotKeyCenter 记日志，播报和 ✕ 的提示不提 Esc）。本 App 自己的面板拿着键盘时这一下 Esc
  /// 交给它（HotKeyCenter.fire）。菜单栏停止项这时还没有。返回 false = 取消了
  private func countDown() async -> Bool {
    isCountingDown = true
    defer { isCountingDown = false }
    let escape = hotKeys?.registerEscape { [weak self] in self?.stop(.cancelled) }
    defer { hotKeys?.unregisterEscape(escape) }
    let escapes = escape != nil
    showFrame(counting: true, escapes: escapes)
    Island.announce("\(Self.countdownAnnouncement(countdown, escapes: escapes))")
    // 菜单开着（.eventTracking）时也要数
    let feed = delegate.feed
    let ticker = Timer(timeInterval: 1, repeats: true) { _ in feed.yield(.tick) }
    RunLoop.main.add(ticker, forMode: .common)
    defer { ticker.invalidate() }
    var left = countdown
    for await event in events {
      switch event {
      case .tick:
        left -= 1
        guard left > 0 else { return true }
        hud?.update(.countdown(left))
      case .startNow:
        return true
      case .stop:
        return false
      default:
        continue
      }
    }
    return false
  }

  /// 过滤器、配置、录制输出、空样本输出
  private func makeStream() async throws -> SCStream {
    let content = try await SCShareableContent.excludingDesktopWindows(
      false, onScreenWindowsOnly: false)
    guard let display = content.displays.first(where: { $0.displayID == displayID }) else {
      throw NoDisplay()
    }
    let (filter, excepted) = makeFilter(display: display, content: content)
    exceptedWindows = excepted
    let configuration = SCStreamConfiguration()
    let area = Self.evenSource(
      source, scale: CGFloat(filter.pointPixelScale), sharpness: sharpness)
    // 只录声音：画面只是那一小块，按 1x / 2x 屏都出 128 × 128
    let size =
      medium == .audio
      ? (width: Self.audioOnlyPixels, height: Self.audioOnlyPixels)
      : Self.outputSize(
        points: isFullScreen ? filter.contentRect.size : area.size,
        scale: CGFloat(filter.pointPixelScale), sharpness: sharpness, codec: codec)
    configuration.width = size.width
    configuration.height = size.height
    if !isFullScreen { configuration.sourceRect = medium == .audio ? source : area }
    configuration.minimumFrameInterval = CMTime(value: 1, timescale: CMTimeScale(frameRate))
    configuration.showsCursor = showsCursor
    // 第 0 批实测：不设时 P3 屏色相明显偏；设 sRGB 色相对，中间调仍偏亮约 4%（itur_709 更差）
    configuration.colorSpaceName = CGColorSpace.sRGB
    // 第 0 批实测：排除本 App 时它自己的声音本来就录不进去，照设作保险
    configuration.excludesCurrentProcessAudio = true
    // 选的麦克风（X18）开流这一刻才核对（倒数中拔掉的也算）；不在了这次跟随系统输入，说一声（只是提示，录屏照常）
    if options.microphone, options.chosenMicrophone != nil {
      options.resolveMicrophone(connected: Self.microphones().map(\.id))
      if options.microphoneMissing, !warnedMicrophoneMissing {
        warnedMicrophoneMissing = true
        island?.show(
          "选的麦克风不在", detail: "这次用系统默认的输入；设置 › 录制 里能换", tone: .warning,
          symbol: "mic.badge.xmark")
      }
    }
    let outputs = Self.configure(configuration, options)
    // 断开要比对的是开录这一刻录的那个设备：选了的那个（X18），没选就是此刻的默认输入
    microphoneID =
      options.microphone
      ? options.microphoneDevice ?? AVCaptureDevice.default(for: .audio)?.uniqueID : nil
    let recording = SCRecordingOutputConfiguration()
    // 写到最后一段（第一段是 temp，继续时 resume 先加一段新的工作文件）
    recording.outputURL = parts.last ?? temp
    recording.videoCodecType = codec.type
    recording.outputFileType = .mp4
    let output = SCRecordingOutput(configuration: recording, delegate: delegate)
    let stream = SCStream(filter: filter, configuration: configuration, delegate: delegate)
    for type in outputs {
      try stream.addStreamOutput(delegate, type: type, sampleHandlerQueue: nil)
    }
    try stream.addRecordingOutput(output)
    self.output = output
    return stream
  }

  private struct NoDisplay: LocalizedError {
    var errorDescription: String? { String(localized: "找不到选区所在的屏幕") }
  }

  /// 要列进过滤器例外的本 App 窗口号（makeFilter 和 refreshFilterIfNeeded 同一个取法）：白名单里的面板，外加点按圈 /
  /// 按键提示的窗口
  /// ——它的层级在状态栏以上，recordedOwnWindows 按规矩不列（那里层级到状态栏及以上的一律不列），所以在这里并进来。
  /// 只录声音时没有例外
  func exceptedOwnWindows() -> Set<CGWindowID> {
    guard medium == .screen else { return [] }
    var ids = ScreenCapture.recordedOwnWindows(ScreenCapture.ownWindows())
    if let overlay = inputOverlay?.windowID { ids.insert(overlay) }
    if let pen = pen?.windowID { ids.insert(pen) }
    // 摄像头小窗（同点按圈：层级在状态栏以上）；它的悬停控件是另一扇窗口，不列，不进画面
    if let bubble = camera?.windowID { ids.insert(bubble) }
    if hidesDesktopIcons { ids.formUnion(Self.finderWindows()) }
    return ids
  }

  /// 录屏时隐藏桌面图标（X9，设置 › 截图）：访达整个排除、它别的窗口列进例外（访达的普通窗口照录，只少了桌面图标那扇）
  private var hidesDesktopIcons: Bool {
    medium == .screen && UserDefaults.standard.bool(forKey: Prefs.captureHideDesktopIcons)
  }

  /// 访达此刻在屏上的窗口（桌面图标那扇除外）。每秒比一次（refreshFilterIfNeeded），新开的访达窗口变了就换过滤器。
  /// ponytail: 只看在屏上的，录的中途访达新开 / 从程序坞还原的窗口和一闪而过的（右键菜单、拖动的图像、快速查看、
  /// 提示条）最多晚 1 s 进画面（设置页的说明写着）；要跟上得改成只排除桌面图标那扇——那就要逐个列本 App 的窗口，
  /// 新开的自家面板会漏进画面
  private static func finderWindows() -> Set<CGWindowID> {
    guard
      let finder = NSRunningApplication.runningApplications(
        withBundleIdentifier: "com.apple.finder"
      ).first?.processIdentifier
    else { return [] }
    let list =
      CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID) as? [[String: Any]] ?? []
    return Set(
      list.compactMap { info -> CGWindowID? in
        guard (info[kCGWindowOwnerPID as String] as? pid_t) == finder,
          let id = info[kCGWindowNumber as String] as? CGWindowID,
          !ScreenCapture.isDesktopIcons(
            bundleID: "com.apple.finder", layer: info[kCGWindowLayer as String] as? Int ?? 0)
        else { return nil }
        return id
      })
  }

  /// 排除整个本 App，白名单里的面板和点按圈的窗口列进例外（不看可见不可见；只录声音时没有例外）。返回过滤器和真正列进
  /// 例外的窗口号（这次窗口表里找到的）
  private func makeFilter(display: SCDisplay, content: SCShareableContent) -> (
    SCContentFilter, Set<CGWindowID>
  ) {
    let ids = exceptedOwnWindows()
    let excepted = content.windows.filter { ids.contains($0.windowID) }
    let found = Set(excepted.map(\.windowID))
    if let me = content.applications.first(where: { $0.processID == getpid() }) {
      // 隐藏桌面图标（X9）：访达也整个排除，它别的窗口已经在例外里
      let finder =
        hidesDesktopIcons
        ? content.applications.filter { $0.bundleIdentifier == "com.apple.finder" } : []
      return (
        SCContentFilter(
          display: display, excludingApplications: [me] + finder, exceptingWindows: excepted),
        found
      )
    }
    // 找不到本 App 的 SCRunningApplication：退回按窗口排除本 App 此刻不在白名单里的窗口。macOS 27 上菜单栏图标不算本 App 的
    // 窗口，本 App 一扇建出来的窗口都没有时就会走到这里（长截图因此一直对不上，ScrollCapture.init）；录屏默认倒数 3 秒，
    // 边框和 HUD 开流前就建好了，倒数设成 0、又没有便签的药丸、开 App 后没用过面板时才会落到这里。
    // ponytail: 这时之后才建的装饰窗口（边框、HUD、第一次弹的岛、飞行卡片）会进画面；真遇到了就照长截图先把边框建出来再开流
    let excluded =
      content.windows.filter {
        $0.owningApplication?.processID == getpid() && !ids.contains($0.windowID)
      } + (hidesDesktopIcons ? ScreenCapture.desktopIconWindows(in: content.windows) : [])
    return (SCContentFilter(display: display, excludingWindows: excluded), found)
  }

  /// 例外里的窗口号变了（第一次呼出的面板：OverlayPanel 是 defer 建的，没显示过没有窗口号；新钉图；第一次打开的设置窗；
  /// 开流那次的窗口表里还没有的点按圈窗口）：
  /// 重取窗口表、换过滤器（第 0 批实测换过滤器不停录，新窗口马上录进去）。换成功了才记下真正列进去的窗口号：失败、或新窗口
  /// 这次还没出现在窗口表里时，下一秒接着试。失败只记日志。
  /// ponytail: 跟着每秒的计时比，新露出来的面板最多晚 1 s 进画面；要更快就让面板 present 时通知这里。白名单里的窗口
  /// 一直不在窗口表里时每秒重取一次窗口表（没见过）
  private func refreshFilterIfNeeded() {
    let ids = exceptedOwnWindows()
    guard ids != exceptedWindows, !isRefreshingFilter, let stream else { return }
    isRefreshingFilter = true
    filterRefreshes += 1
    Task {
      defer { isRefreshingFilter = false }
      do {
        let content = try await SCShareableContent.excludingDesktopWindows(
          false, onScreenWindowsOnly: false)
        guard self.stream === stream,
          let display = content.displays.first(where: { $0.displayID == displayID })
        else { return }
        let (filter, excepted) = makeFilter(display: display, content: content)
        try await stream.updateContentFilter(filter)
        exceptedWindows = excepted
      } catch {
        Log.record.error("录屏换过滤器失败：\(Log.reason(error))")
      }
    }
  }

  /// 停：边框、HUD 和停止项立刻收掉、停流（流自己停了就不用），最多等 wait 文件写完（超时按失败，文件照样保留）
  private func halt(_ stream: SCStream, running: Bool = true, wait: Duration = .seconds(10)) {
    endedAt = endedAt ?? .now
    hideChrome()
    self.stream = nil
    armFinishDeadline(wait)
    if running { stopCapture(stream) }
  }

  /// 等这一段写完的超时（停止、暂停共用）：到点投 .finishTimedOut
  private func armFinishDeadline(_ wait: Duration) {
    let feed = delegate.feed
    finishDeadline?.cancel()
    finishDeadline = Task {
      try? await Task.sleep(for: wait, clock: .suspending)
      // 取消了也会马上醒（try? 吞了取消）：别把取消当成超时投出去（暂停时这一段写完就取消它）
      guard !Task.isCancelled else { return }
      feed.yield(.finishTimedOut)
    }
  }

  /// 停流不等它回来：被录的屏正被拔掉时它可能迟迟不回，收尾交给事件和上面的超时，别让会话卡在这里（再按快捷键停不了、
  /// 更新一直置灰）
  private func stopCapture(_ stream: SCStream) {
    Task {
      do { try await stream.stopCapture() } catch {
        Log.record.error("录屏停流失败：\(Log.reason(error))")
      }
    }
  }

  // MARK: 录制中

  /// 边框（整屏不画）和录制 HUD：倒数时（counting）边框走蚂蚁线、HUD 数秒；不倒数时开始录了才出，边框静止、HUD 直接是录制态。
  /// escapes：倒数的 Esc 注册上了（✕ 的提示写不写 Esc）
  private func showFrame(counting: Bool, escapes: Bool = false) {
    if !isFullScreen {
      let view = ScrollBorderView(animates: counting)
      if counting { view.update(lost: false, marching: true) }
      let border = ScrollCapture.makeBorder(around: region, view: view)
      // 录的是整块屏的一部分：切到别的桌面、全屏 App 上也要看得到在录哪
      border.collectionBehavior.insert(.canJoinAllSpaces)
      border.orderFrontRegardless()
      self.border = border
    }
    let hud = RecordingHUD(
      state: counting ? .countdown(countdown) : .recording(0),
      stopKey: HotKeyAction.screenRecord.hotKey?.display, escapes: escapes,
      systemAudio: options.systemAudio, microphone: options.microphone, gif: options.gif,
      camera: camera.map(\.isShown))
    hud.onClick = { [weak self] in self?.clicked($0) }
    if let screen = NSScreen.screens.first(where: { $0.displayID == displayID }) {
      hud.present(region: region, on: screen, isFullScreen: isFullScreen, barCorner: barCorner)
    }
    self.hud = hud
  }

  private func clicked(_ item: RecordingHUD.Item) {
    switch item {
    case .startNow: delegate.feed.yield(.startNow)
    case .cancel: stop(.cancelled)
    case .discard: stop(.discarded)
    case .stop: stop()
    case .pause: togglePause()
    case .camera: toggleCamera()
    case .draw(let tool): toggleDrawing(tool)
    // 待录的开始钮和来源开关只有录音的 HUD 有
    case .start, .systemAudio, .microphone: break
    }
  }

  /// 开始了：边框和 HUD（倒数过就已经有了）、菜单栏停止项、每秒的计时、防睡眠（中断监听在 record 一开头就装了）。
  /// 只录声音时这些都归 AudioRecorder（录音 HUD、停止项、电平与计时、只防系统闲置睡眠、磁盘检查），这里只告诉它开始了；
  /// 也不用每秒换过滤器（没有例外窗口）
  private func showChrome() {
    guard medium == .screen else { return onStarted() }
    if hud == nil { showFrame(counting: false) }
    // 刘海岛的耳朵：左边红色的录制记号（不走秒：计时只在 HUD 上，2026-12-08 用户「三处计时太重复」）；岛不进录屏，挂在那里
    // 录不进去。先挂上耳朵再建停止项：耳朵露着时停止项一出来就藏着（followWings）
    island?.setActivity(islandState())
    stopItem = Self.makeStopItem(
      label: String(localized: "停止录屏"), target: self, action: #selector(stopClicked))
    // 菜单开着（.eventTracking）时计时也要走
    let timer = Timer(timeInterval: 1, repeats: true) { [weak self] _ in
      MainActor.assumeIsolated { self?.tick() }
    }
    RunLoop.main.add(timer, forMode: .common)
    self.timer = timer
    updateClock()
    beginActivity()
    Island.announce("开始录屏")
  }

  /// 录制中不让系统闲置睡眠、显示器闲置熄屏（暂停时放开）
  private func beginActivity() {
    guard activity == nil else { return }
    activity = ProcessInfo.processInfo.beginActivity(
      options: [.idleSystemSleepDisabled, .idleDisplaySleepDisabled, .userInitiated],
      reason: "录屏")
  }

  /// 暂停 / 继续录起来了（issue #48）：计时停住 / 接着走（HUD、停止项、刘海岛同一个时钟），防睡眠放开 / 再拿，
  /// 点按圈和按键提示收起（继续时开流之前已经重建），刘海岛换「录屏已暂停」和「继续」，旁白播报。
  /// 只录声音时这些归 AudioRecorder（onPaused）
  private func showPaused(_ paused: Bool) {
    isPaused = paused
    guard medium == .screen else { return onPaused(paused) }
    if paused {
      if let activity { ProcessInfo.processInfo.endActivity(activity) }
      activity = nil
      inputOverlay?.close()
      inputOverlay = nil
      stopDrawing()
    } else {
      beginActivity()
    }
    hud?.setPaused(paused)
    (border?.contentView as? ScrollBorderView)?.setPaused(paused)
    island?.setActivity(islandState())
    updateClock()
    Island.announce(paused ? "已暂停" : "已继续")
  }

  /// 刘海岛耳朵上的录屏：只有左边红色的录制记号（暂停时换成暂停记号），不走秒——计时只在 HUD 上（2026-12-08 用户：HUD、
  /// 耳朵、菜单栏三处计时太重复）；点开的卡片按钮「停止」「暂停 / 继续」（同录音的 AudioRecorder.islandState）
  private func islandState() -> Island.Activity {
    // 暂停后的「继续」（Resume）和欢迎引导的「继续」（Continue）英文不同：显式 key（和录音同一条）
    let resume = LocalizedStringResource(
      "record.resume", defaultValue: "继续", comment: "录音暂停后接着录")
    return Island.Activity(
      id: Self.islandActivity, kind: .record,
      title: isPaused ? String(localized: "录屏已暂停") : String(localized: "录屏中"),
      symbol: isPaused ? "pause.circle.fill" : "record.circle.fill", tone: .error,
      actions: [
        Island.Action("停止") { [weak self] in self?.stop() },
        Island.Action(isPaused ? resume : "暂停") { [weak self] in self?.togglePause() },
      ])
  }

  /// 刘海岛上录屏那个活动的编号（录音的是 AudioRecorder.islandActivity）
  static let islandActivity = "screen-record"

  /// 边框、HUD、点按圈、停止项、计时立刻收掉（停的那一刻；文件还在写）；只录声音时让 AudioRecorder 收它的录音 HUD 和停止项
  func hideChrome() {
    onHalted()
    island?.endActivity(Self.islandActivity)
    border?.orderOut(nil)
    border = nil
    stopDrawing()
    pen?.close()
    pen = nil
    hud?.close()
    hud = nil
    inputOverlay?.close()
    inputOverlay = nil
    // 摄像头小窗不在这里收：流还在写最后几帧，先收的话视频结尾没有它（tearDown 等文件写完再收）；HUD 没了，开关不用跟
    camera?.onChange = { _ in }
    camera?.onLost = {}
    camera?.hideControls()
    if let stopItem { NSStatusBar.system.removeStatusItem(stopItem) }
    stopItem = nil
    timer?.invalidate()
    timer = nil
    menuTimer?.invalidate()
    menuTimer = nil
  }

  @objc private func stopClicked() { stop() }

  private func tick() {
    ticks += 1
    updateClock()
    // 录成 GIF：录满 1 分钟自动停（暂停的时间不算）
    if options.gif, recorded(until: .now) >= .seconds(VideoExport.maxSeconds) { stop(.gifLimit) }
    refreshFilterIfNeeded()
    // 每 5 s 看一次临时文件所在卷还剩多少（主线程外：临时文件可能在网络盘上的保存目录里，P2）；暂停中不写，不看
    if ticks % 5 == 0, diskCheck == nil, !isPaused {
      diskCheck = Task { [weak self, temp] in
        let low = await ScreenRecorder.isLowOnDisk(temp)
        self?.diskCheck = nil
        if low { self?.stop(.lowDisk) }
      }
    }
  }

  /// HUD 的计时和停止项的读屏值同一个时钟（不算暂停的时间）；每秒（暂停着也走）让停止项跟上耳朵
  private func updateClock() {
    guard stopItem != nil, startedAt != nil else { return }
    let seconds = Int(recorded(until: .now).components.seconds)
    hud?.update(.recording(seconds))
    Self.showClock(seconds, on: stopItem, paused: isPaused)
    Self.followWings(stopItem, island: island)
  }

  /// 菜单栏另起的停止项「■」（录屏、录音共用）：stop.fill 模板图，左键即停，主图标不动；不写计时（计时只在 HUD 上，
  /// 2026-12-08 用户：三处计时太重复），读屏值照旧是「已录 12 秒」。label 是读屏名字（「停止录屏」/「停止录音」）
  static func makeStopItem(label: String, target: AnyObject, action: Selector) -> NSStatusItem {
    let item = MenuBarTidy.rightmostItem(named: "kitty.stop")
    if let button = item.button {
      let image = NSImage(systemSymbolName: "stop.fill", accessibilityDescription: nil)?
        .withSymbolConfiguration(.init(pointSize: 10, weight: .semibold))
      image?.isTemplate = true
      button.image = image
      button.imagePosition = .imageOnly
      button.target = target
      button.action = action
      button.setAccessibilityLabel(label)
    }
    return item
  }

  /// 停止项的读屏值「已录 12 秒」；暂停中「已暂停，已录 12 秒」（同录音 HUD 的读屏值）
  static func showClock(_ seconds: Int, on item: NSStatusItem?, paused: Bool = false) {
    guard let button = item?.button else { return }
    button.setAccessibilityValue(
      paused
        ? String(localized: "已暂停，已录 \(spoken(seconds))")
        : String(localized: "已录 \(spoken(seconds))"))
  }

  /// 停止项只在刘海岛的耳朵看不见时挂：耳朵上已经有录制的记号（点开能停），菜单栏不再重复一个（2026-12-08）。没刘海屏、
  /// 刘海岛插件没添加、刘海屏上全屏 App 把岛藏了时耳朵看不见，停止项露出来；录着时换屏、合盖、移除插件、进出全屏，耳朵会
  /// 出没，所以跟着时钟看（wingsVisible 只读几个存着的值，不花什么）
  static func followWings(_ item: NSStatusItem?, island: Island?) {
    let wanted = !(island?.wingsVisible ?? false)
    guard let item, item.isVisible != wanted else { return }
    // 藏起来时系统会把它记的位置一起删掉
    if wanted { MenuBarTidy.seatRightmost(item.autosaveName) }
    item.isVisible = wanted
  }

  /// file 所在卷剩余不到 1 GB（录制中每 5 s 查一次，录屏、录音共用）。主线程外（第五轮体检 P2：快速保存目录和 App 的数据
  /// 不在同一个卷时临时文件就在保存目录里，可能是卡住的网络盘，mac-native §3）
  @concurrent nonisolated static func isLowOnDisk(_ file: URL) async -> Bool {
    guard
      let values = try? file.deletingLastPathComponent().resourceValues(forKeys: [
        .volumeAvailableCapacityForImportantUsageKey, .volumeAvailableCapacityKey,
      ])
    else { return false }
    return isLowOnDisk(
      important: values.volumeAvailableCapacityForImportantUsage,
      plain: values.volumeAvailableCapacity.map(Int64.init))
  }

  /// 两种剩余空间取大的（纯函数，配单测）：important（算上系统能腾出来的）只有启动盘给得出数，外接盘、网络盘、磁盘映像一律
  /// 报 0——原来只看它，存到外接盘的一录 5 秒就说磁盘快满、自己停了（2026-12-25 实测，对标排查 recording-A1）。两个都是 0
  /// 当不知道（有的网络盘两个都不报）：真满了写入会出错，录制自己会停
  nonisolated static func isLowOnDisk(important: Int64?, plain: Int64?) -> Bool {
    let free = max(important ?? 0, plain ?? 0)
    return free > 0 && free < minimumFreeBytes
  }

  /// 锁屏、睡眠、显示器睡眠、被录的屏变了：停止并保存（不自动续录）；倒数中就是取消
  private func observeInterruptions() {
    let workspace = NSWorkspace.shared.notificationCenter
    observe(workspace, NSWorkspace.willSleepNotification, .sleep)
    observe(workspace, NSWorkspace.screensDidSleepNotification, .displaySleep)
    // 锁屏是分布式通知：要立即送达，闭包版的在本 App 不在前台时被系统攒着（锁着照样录）
    let locked = DistributedObserver(.init("com.apple.screenIsLocked")) { [weak self] in
      self?.stop(.locked)
    }
    observers.append((DistributedNotificationCenter.default(), locked))
    // 暂停中锁屏停了的摄像头：解锁回来再开（还在暂停才管；继续时另外开）
    if camera != nil {
      let unlocked = DistributedObserver(.init("com.apple.screenIsUnlocked")) { [weak self] in
        guard let self, self.isPaused else { return }
        self.camera?.resume()
      }
      observers.append((DistributedNotificationCenter.default(), unlocked))
    }
    let token = NotificationCenter.default.addObserver(
      forName: NSApplication.didChangeScreenParametersNotification, object: nil, queue: .main
    ) { [weak self] _ in
      MainActor.assumeIsolated { self?.checkScreen() }
    }
    observers.append((NotificationCenter.default, token))
  }

  /// 本 App 的菜单录进画面（recordedOwnWindows 列着它们，2026-12-11）：菜单一闪而过、子菜单也是新窗口，跟着每秒的计时换
  /// 过滤器常常整个漏掉，所以菜单开着时每 0.1 s 比一次例外（不变就什么都不做）。只录声音没有例外，不用听
  private func watchMenus() {
    guard medium == .screen else { return }
    let center = NotificationCenter.default
    for (name, open) in [
      (NSMenu.didBeginTrackingNotification, true), (NSMenu.didEndTrackingNotification, false),
    ] {
      let token = center.addObserver(forName: name, object: nil, queue: .main) { [weak self] _ in
        MainActor.assumeIsolated { self?.followMenu(open: open) }
      }
      observers.append((center, token))
    }
  }

  private func followMenu(open: Bool) {
    menuTimer?.invalidate()
    menuTimer = nil
    refreshFilterIfNeeded()
    guard open else { return }
    // 菜单跟踪时（.eventTracking）也要走
    let timer = Timer(timeInterval: 0.1, repeats: true) { [weak self] _ in
      MainActor.assumeIsolated { self?.refreshFilterIfNeeded() }
    }
    RunLoop.main.add(timer, forMode: .common)
    menuTimer = timer
  }

  private func observe(_ center: NotificationCenter, _ name: Notification.Name, _ reason: Reason) {
    let token = center.addObserver(forName: name, object: nil, queue: .main) { [weak self] _ in
      MainActor.assumeIsolated { self?.stop(reason) }
    }
    observers.append((center, token))
  }

  /// 被录的屏不在了、或它的 frame / 缩放变了才停；别的屏变化不管
  private func checkScreen() {
    let screen = NSScreen.screens.first { $0.displayID == displayID }
    if screen?.frame != screenFrame || screen?.backingScaleFactor != scale {
      stop(.screenChanged)
    }
  }

  // MARK: 麦克风

  /// 这次录不录麦克风：开关关着不录；有授权录；没问过这时才问（录制条上打开时遮罩还开着，系统框会被压在遮罩下面，
  /// 所以那时只记偏好）。没有授权（刚在系统框里点了不允许、拒绝过、受限）照样开录、不带麦克风：警告岛，开关弹回（下次录制条上
  /// 是关的，用户自己再打开才再提示）；拒绝过的收尾时打开系统设置的麦克风页（microphoneDenied：开录前打开会盖住选区、抢走焦点、
  /// 录进画面），刚点了不允许的不打开
  private func microphoneAllowed() async -> Bool {
    switch Self.microphoneAccess(wanted: options.microphone, status: microphoneStatus()) {
    case .unused: return false
    case .granted: return true
    case .ask:
      askingPermission = true
      let allowed = await requestMicrophone()
      askingPermission = false
      if allowed { return true }
    case .denied: microphoneDenied = true
    }
    // 开关弹回：录屏是录制条的麦克风开关；只录声音（录音「两者」）是录音的来源，弹回「系统声音」
    if medium == .screen {
      defaults.set(false, forKey: Prefs.screenRecordMicrophone)
    } else {
      defaults.set(AudioRecorder.Source.system.rawValue, forKey: Prefs.audioRecordSource)
    }
    // 等框时已经取消了：没有「这段录屏 / 录音」
    if !stoppedWhileAsking {
      let detail: LocalizedStringResource =
        medium == .screen ? "这段录屏不带麦克风" : "这段录音不带麦克风"
      island?.show(
        "没有麦克风授权", detail: detail, tone: .warning,
        actions: [.settings(for: .microphone)])
    }
    return false
  }

  /// 这次显不显示按键：开关关着不显示；有辅助功能授权才显示（全局键盘监听要它；录制条上打开时只记偏好）。没授权照样开录、
  /// 不显示按键：警告岛，开关弹回（下次录制条上是关的），收尾时打开系统设置的辅助功能页（keysDenied：开录前打开会盖住
  /// 选区、抢走焦点、录进画面）。withoutMicrophone / withoutCamera：这次开着麦克风 / 摄像头却没拿到授权（前面刚出过警告岛，
  /// 并成一条）。只录声音不管
  func keysAllowed(withoutMicrophone: Bool, withoutCamera: Bool = false) -> Bool {
    guard medium == .screen else { return false }
    switch Self.keysAccess(wanted: options.showsKeys, trusted: accessibilityTrusted()) {
    case .unused: return false
    case .granted: return true
    case .denied:
      keysDenied = true
      defaults.set(false, forKey: Prefs.screenRecordShowsKeys)
      if let notice = Self.deniedNotice(
        microphone: withoutMicrophone, camera: withoutCamera, keys: true)
      {
        island?.show(
          "\(notice.title)", detail: "\(notice.detail)", tone: .warning,
          actions: [.settings(for: .accessibility)])
      }
      return false
    }
  }

  // MARK: 摄像头

  /// 这次带不带摄像头小窗（on），没带是不是因为授权没拿到（refused：并警告岛用）：录制条上关着不带（框选时出过的收掉）；
  /// 有授权就开摄像头、摆到被录区域的右下角（拖过的留在原地）；没问过这时才问（同麦克风：遮罩开着时系统框会被压住），等框时点了
  /// 小窗的 ✕ 就不再开回来。没授权（刚点了不允许、拒绝过、受限）照样开录、不带摄像头：小窗收掉、开关弹回，警告岛（麦克风也没拿到
  /// 授权的话并成一条）；拒绝过的收尾时打开系统设置的摄像头页（cameraDenied）。没有摄像头同样收掉、弹回；有摄像头但这会儿开不了
  /// （被占着、出错）收掉、开关不动
  func cameraAllowed(withoutMicrophone: Bool) async -> (on: Bool, refused: Bool) {
    guard let camera else { return (false, false) }
    guard RecordCamera.isOn(defaults) else {
      camera.close()
      return (false, false)
    }
    var allowed = false
    switch Self.microphoneAccess(wanted: true, status: cameraStatus()) {
    case .granted: allowed = true
    case .ask:
      askingPermission = true
      allowed = await requestCamera()
      askingPermission = false
      // 等框时已经取消了（没有「这段录屏」）、点了小窗的 ✕（不要了）：收掉，不开回来
      guard !stoppedWhileAsking, RecordCamera.isOn(defaults) else {
        camera.close()
        return (false, false)
      }
    case .denied, .unused: cameraDenied = true
    }
    guard allowed else {
      defaults.set(false, forKey: Prefs.screenRecordCamera)
      camera.close()
      if let notice = Self.deniedNotice(microphone: withoutMicrophone, camera: true, keys: false) {
        island?.show(
          "\(notice.title)", detail: "\(notice.detail)", tone: .warning,
          actions: [.settings(for: .camera)])
      }
      return (false, true)
    }
    let started = showCamera()
    guard started != .live else { return (true, false) }
    camera.close()
    if started == .noCamera {
      defaults.set(false, forKey: Prefs.screenRecordCamera)
      island?.show(
        "找不到摄像头", detail: "这段录屏不带摄像头", tone: .warning, symbol: "video.slash.fill")
    } else {
      island?.show(
        "摄像头这会儿开不了", detail: "可能被别的 App 占着，这段录屏不带摄像头", tone: .warning,
        symbol: "video.slash.fill")
    }
    return (false, false)
  }

  /// 先开摄像头，开起来了再把小窗摆到被录区域的右下角（框选时已经出来、拖过的不动；让开 HUD 和按键胶囊）——开不起来的不露小窗、
  /// 不闪占位。HUD 的开关、断开的提示接到这里
  private func showCamera() -> RecordCamera.Start {
    guard let camera else { return .unavailable }
    let started = camera.start()
    guard started == .live else { return started }
    camera.onChange = { [weak self] in self?.hud?.setCamera($0) }
    camera.onLost = { [weak self] in self?.cameraLost() }
    camera.follow(region: region, visible: displayVisible, avoid: cameraAvoid())
    return .live
  }

  /// 被录的屏的可见区（摆小窗、按键胶囊用）
  private var displayVisible: CGRect {
    NSScreen.screens.first { $0.displayID == displayID }?.visibleFrame ?? screenFrame
  }

  /// 摄像头小窗的默认位置要让开的（全局坐标）：录制 HUD 待的那一块——按录制条的宽估（HUD 接在录制条的位置、右边线对齐、不比它
  /// 宽；拖过录制条就是拖到的地方；整屏是可见区底部正中），和开着显示按键时按键胶囊最宽时的那一条（胶囊从正中往两边长）。
  /// 显示按键这时还没看授权（在摄像头之后），按想要的算
  /// ponytail: HUD 这次运行里被拖到别处（RecordingHUD 按屏记的位置）不算，按默认的位置让
  private func cameraAvoid() -> [CGRect] {
    let visible = displayVisible
    let bar = CGSize(width: RecordBar.width, height: 40)
    var avoid = [
      CGRect(
        origin: RecordingHUD.origin(
          size: bar, region: region, screen: screenFrame, visible: visible,
          isFullScreen: isFullScreen, dragged: barCorner,
          alignRight: Prefs.toolbarAlignsRight(defaults)), size: bar)
    ]
    if options.showsKeys {
      let bottom = InputOverlay.keysBottom(
        region: region, screen: screenFrame, visible: visible, isFullScreen: isFullScreen)
      avoid.append(
        InputOverlay.keysFrame(width: .greatestFiniteMagnitude, bottom: bottom, in: region))
    }
    return avoid
  }

  /// 录制中摄像头断开 / 出错（小窗已收，HUD 的开关跟着变了）：录屏不停，同麦克风断开那样出岛（岛自己播报）
  private func cameraLost() {
    guard hud != nil else { return }
    island?.show(
      "摄像头断开了", detail: "后面的画面里没有摄像头小窗", tone: .warning, symbol: "video.slash.fill")
  }

  /// 点了 HUD 上的画笔 / 箭头 / 矩形：开始画、换一样，再点亮着的那样就不画了
  private func toggleDrawing(_ tool: Annotation.Tool) {
    if let pen, pen.isOn, pen.tool == tool { return stopDrawing() }
    let pen = pen ?? RecordPen(frame: region)
    if !pen.isOn {
      pen.present()
      penEscape = hotKeys?.registerEscape { [weak self] in self?.stopDrawing() }
      Island.announce("在画面上拖动来画，按 Esc 退出")
    }
    pen.tool = tool
    pen.isOn = true
    self.pen = pen
    hud?.setDrawing(tool)
    refreshFilterIfNeeded()
    Log.record.info("录屏时画：\(tool)")
  }

  private func stopDrawing() {
    guard let pen, pen.isOn else { return }
    pen.isOn = false
    hotKeys?.unregisterEscape(penEscape)
    penEscape = nil
    hud?.setDrawing(nil)
    Log.record.info("录屏时画：不画了")
  }

  /// 录制中点了 HUD 上的摄像头：开着就关（同点小窗的 ✕）；关着就开——有授权直接开，没问过当场问（遮罩早收了，系统框不会被
  /// 压住；框会录进画面，用户自己点的，可以接受），拒绝过的岛上给「打开系统设置」（不自己打开：会录进画面）。窗口号由每秒的
  /// 换过滤器并进例外，这里先催一次
  private func toggleCamera() {
    guard let camera else { return }
    if camera.isShown { return camera.dismiss() }
    let turnOn = { [weak self] in
      // 授权框开着时录制已经收尾了（停了、失败了：HUD 已收）：不再开回来
      guard let self, self.hud != nil else { return }
      switch self.showCamera() {
      case .live:
        self.defaults.set(true, forKey: Prefs.screenRecordCamera)
        Island.announce("摄像头：开")
        self.refreshFilterIfNeeded()
      case .noCamera:
        camera.close()
        self.island?.show(
          "找不到摄像头", detail: "接上摄像头再试", tone: .warning, symbol: "video.slash.fill")
      case .noAccess, .unavailable:
        camera.close()
        self.island?.show(
          "摄像头这会儿开不了", detail: "可能被别的 App 占着，等一下再试", tone: .warning,
          symbol: "video.slash.fill")
      }
    }
    switch Self.microphoneAccess(wanted: true, status: cameraStatus()) {
    case .granted: turnOn()
    case .ask:
      let request = requestCamera
      Task { [weak self] in
        guard await request() else {
          guard self?.hud != nil else { return }
          self?.island?.show("没有摄像头授权", detail: "这段录屏不带摄像头", tone: .warning)
          return
        }
        turnOn()
      }
    case .denied, .unused:
      island?.show(
        "没有摄像头授权", detail: "在系统设置里允许后再打开", tone: .warning,
        actions: [.settings(for: .camera)])
    }
  }

  /// 开录时的输入设备断开（拔了 USB 麦克风、蓝牙耳机走远了）：录屏不停（13 条默认细节）
  private func watchMicrophone() {
    let token = NotificationCenter.default.addObserver(
      forName: AVCaptureDevice.wasDisconnectedNotification, object: nil, queue: .main
    ) { [weak self] note in
      let id = (note.object as? AVCaptureDevice)?.uniqueID
      MainActor.assumeIsolated { self?.microphoneDisconnected(id) }
    }
    observers.append((NotificationCenter.default, token))
  }

  /// 录制中（开始了、还没停）断开的是开录时那个设备：HUD 的麦克风变橙（只录声音时是录音 HUD 的橙字，onMicrophoneLost）、
  /// 播报，结果岛补一句（只算一次）
  private func microphoneDisconnected(_ id: String?) {
    // 暂停中不录麦克风：断开的不算（继续时新开的流按那时的设备录）
    guard let id, id == microphoneID, startedAt != nil, endedAt == nil, !isPaused, !microphoneLost
    else {
      return
    }
    microphoneLost = true
    hud?.microphoneLost()
    onMicrophoneLost()
    Island.announce("麦克风断开了，后面没有麦克风声音")
  }

  // MARK: 收尾

  func tearDown() {
    delegate.feed.finish()
    hideChrome()
    // 文件写完了（或没开成）：摄像头小窗这时才收、停摄像头（主线程等设备关好，不卡停的那一刻）
    camera?.close()
    stream = nil
    output = nil
    if let activity { ProcessInfo.processInfo.endActivity(activity) }
    activity = nil
    for (center, token) in observers { center.removeObserver(token) }
    observers = []
  }

  /// 挪文件（settle）：开始过、文件在就挪进快速保存目录，挪不过去的留在原地；放弃的（倒数刚结束时按到的取消也算）删掉所有段。
  /// 暂停过的几段先拼成一个（joined：录屏 RecordingJoin，只录声音直接导出成一个 m4a），拼不成各段分开挪（Result.pieces）；
  /// 只录声音的单段也先把音轨导出成 m4a，导出不了就存 mp4（结果岛说一声）。要拼 / 导出时（录音 HUD、录制 HUD 在停的那一刻
  /// 已收起）超过 1 s 出岛「正在存储…」（减弱动态效果时照出）。挪完都删「进行中」记录：这次是正常收尾，下次启动不该说
  /// 「没有正常结束」
  private func finalize(_ reason: Reason) async -> Result {
    let duration = startedAt == nil ? .zero : recorded(until: endedAt ?? .now)
    let keeps = startedAt != nil && reason != .discarded && reason != .cancelled
    var files = parts.filter { FileManager.default.fileExists(atPath: $0.path) }
    /// 暂停过、却有打不开的段（继续时没开起来、停止时最后一段没按时写完）：不拼它（读不出来会整个拼不成），单独存，
    /// 结果里算一个文件；空文件（什么都没写进去）直接删
    var unplayable: [URL] = []
    if keeps, files.count > 1 {
      var playable: [URL] = []
      for file in files {
        if (try? await AVURLAsset(url: file).load(.isPlayable)) ?? false {
          playable.append(file)
        } else if Self.isEmpty(file) {
          await RecordingJoin.remove([file])
        } else {
          unplayable.append(file)
        }
      }
      files = playable
    }
    if keeps, !files.isEmpty, files.count > 1 || medium == .audio {
      let island = self.island
      let saving: LocalizedStringResource = medium == .screen ? "正在存储录屏…" : "正在存储录音…"
      let symbol = medium == .screen ? "video.circle.fill" : "waveform.circle.fill"
      let progress = Task {
        try? await Task.sleep(for: .seconds(1))
        guard !Task.isCancelled else { return false }
        island?.show(saving, tone: .progress, symbol: symbol)
        return true
      }
      if let joined = await Self.joined(
        files, medium: medium, directory: directory, defaults: defaults)
      {
        // 拼成了：「进行中」改记它（挪到一半退出的话下次启动挪的是它），再删各段
        defaults.set(joined.path, forKey: medium.inProgressKey)
        defaults.removeObject(forKey: medium.partsKey)
        await RecordingJoin.remove(files)
        files = [joined]
      }
      progress.cancel()
      // 结果岛（出的话）随后由 AppDelegate 弹；飞了卡片的正常停只播报，进度岛得自己收
      if await progress.value { island?.dismiss(ifShowing: saving) }
    }
    // 录成 GIF：正常停（或录满 1 分钟）、是一个能播的文件就先不挪，交给 AppDelegate 转；「进行中」留着它，转到一半退出的
    // 下次启动照常找回成录屏
    if keeps, Self.holdsForGIF(options.gif, reason: reason, files: files.count + unplayable.count) {
      defaults.removeObject(forKey: medium.partsKey)
      var result = Result(
        file: files[0], moved: false, duration: duration, reason: reason, region: region)
      result.gif = true
      return result
    }
    var saved: [URL] = []
    var moved = true
    var denied = false
    for file in keeps ? files + unplayable : parts {
      let settled = await Self.settle(file, into: directory, medium: medium, keeps: keeps)
      if let file = settled.file { saved.append(file) }
      moved = moved && settled.moved
      denied = denied || settled.denied
    }
    // 挪完才删「进行中」记录（第五轮体检 P2 评审 5）：挪到一半退出 / 闪退的，下次启动照样由 recover 接手
    defaults.removeObject(forKey: medium.inProgressKey)
    defaults.removeObject(forKey: medium.partsKey)
    var result = Result(
      file: saved.first, moved: !saved.isEmpty && moved, moveDenied: denied, duration: duration,
      reason: reason, region: region)
    result.pieces = max(1, saved.count)
    return result
  }

  /// 几段拼成一个文件（issue #48）：录屏由 RecordingJoin 写到和各段同一个文件夹的新工作文件；只录声音的音轨导出成第一段
  /// 旁边的 m4a（单段也走这里）。成功返回它，各段留给调用方删（先改「进行中」记录再删）；不成 nil。
  /// 拼的时候把成品记进「正在写的临时文件」（VideoExport.noteCompressing）：拼到一半退出（退出只等 5 s）的半截下次启动删掉，
  /// 各段还在、「进行中」还记着，recover 重新拼
  static func joined(
    _ parts: [URL], medium: Medium, directory: URL, defaults: UserDefaults
  ) async -> URL? {
    let target =
      medium == .audio
      ? parts[0].deletingPathExtension().appendingPathExtension(Medium.audio.ext)
      : workFile(for: directory)
    VideoExport.noteCompressing(target.path, true, in: defaults)
    defer { VideoExport.noteCompressing(target.path, false, in: defaults) }
    if medium == .audio { return await extractAudio(from: parts) }
    return await RecordingJoin.join(parts, to: target) ? target : nil
  }

  /// 文件是空的（继续时开流失败留下的）；读不到大小的不算空
  private static func isEmpty(_ file: URL) -> Bool {
    (try? file.resourceValues(forKeys: [.fileSizeKey]))?.fileSize == 0
  }

  /// 收尾挪文件（录屏、录音共用）：不留的（放弃、取消、没开始录）和不在的删掉；否则挪进快速保存目录（「录屏 / 录音 <开录时刻>」，
  /// 重名追加序号），挪不过去（如桌面的文件夹授权被拒）的留在原地（系统不清理）、改成同样的名字，AppDelegate 在访达里选中它；
  /// denied：挪不过去是因为没有写权限。挪在主线程外（第五轮体检 P2：保存目录可能在卡住的网络盘上，跨卷时 moveItem 是整份拷贝）
  static func settle(_ temp: URL, into directory: URL, medium: Medium, keeps: Bool) async -> (
    file: URL?, moved: Bool, denied: Bool
  ) {
    await move(temp, into: directory, prefix: medium.fileNoun, noun: medium.noun, keeps: keeps)
  }

  /// 录成 GIF 的那段录像收完尾了（转好删掉了，或者转不成挪进了快速保存目录）：「进行中」还记着它就划掉（这期间又开录了的话
  /// 记的是新的那段，不动）
  static func forget(_ video: URL, defaults: UserDefaults = .standard) {
    guard defaults.string(forKey: Medium.screen.inProgressKey) == video.path else { return }
    defaults.removeObject(forKey: Medium.screen.inProgressKey)
  }

  @concurrent nonisolated private static func move(
    _ temp: URL, into directory: URL, prefix: String, noun: String, keeps: Bool
  ) async -> (file: URL?, moved: Bool, denied: Bool) {
    let manager = FileManager.default
    guard keeps, manager.fileExists(atPath: temp.path) else {
      try? manager.removeItem(at: temp)
      return (nil, false, false)
    }
    let target = savedURL(for: temp, in: directory, prefix: prefix)
    do {
      try manager.moveItem(at: temp, to: target)
      return (target, true, false)
    } catch {
      Log.record.error("\(noun)挪不进快速保存目录：\(Log.reason(error))")
      let renamed = savedURL(for: temp, in: temp.deletingLastPathComponent(), prefix: prefix)
      return (
        (try? manager.moveItem(at: temp, to: renamed)) != nil ? renamed : temp, false,
        ScreenshotOutput.isPermissionDenied(error)
      )
    }
  }

  /// 最后一帧（R11-a 飞入用；不用框选时的冻结帧，录了几分钟画面早变了）：取在视频轨结束前一点点（正好在结束点上常取不到），
  /// 先要那一刻的那一帧，取不到再放宽容差（可能退到更早的关键帧）；按 pixels（选区像素）限长边 1600。
  /// 按视频轨、不按整个文件的时长：录了声音、画面后来不动时，视频轨停在最后一次画面变化，音轨接着到停止（第 4 批实录：
  /// 视频 1.28 s、音频 2.12 s）；按文件时长取落在视频轨外面，精确取不到、放宽后退到开头的关键帧（实测拿到的是第一帧）。
  /// 系统的 async API，主线程直接 await。文件太短、取不到返回 nil（AppDelegate 只出岛、卡片用播放符号占位）
  static func poster(of file: URL, pixels: CGSize) async -> CGImage? {
    let asset = AVURLAsset(url: file)
    guard let track = try? await asset.loadTracks(withMediaType: .video).first,
      let range = try? await track.load(.timeRange), range.end.seconds > 0
    else { return nil }
    let generator = AVAssetImageGenerator(asset: asset)
    generator.maximumSize = posterLimit(pixels)
    generator.requestedTimeToleranceAfter = .zero
    let time = CMTime(seconds: posterTime(range.end.seconds), preferredTimescale: 600)
    for before in [CMTime.zero, .positiveInfinity] {
      generator.requestedTimeToleranceBefore = before
      if let image = try? await generator.image(at: time).image { return image }
    }
    Log.record.warning("录屏取不到最后一帧")
    return nil
  }

  /// 进行中的文件放哪（C7）：不放系统临时目录——开机 / 登录时系统会清空 TemporaryItems，断电或闪退后再开机就找不到了。
  /// 快速保存目录和 Application Support 同卷（常见：都在启动盘）时放 Application Support/<bundle id>/Recording/（系统不清理，
  /// 也不受桌面 / 下载的文件夹授权影响）；不同卷（移动硬盘、NAS）时放快速保存目录里的隐藏文件。都和保存目录同卷，
  /// 写完 moveItem 只是改名。文件名带 UUID：打不开留在原地的旧文件不会被下一次覆盖。录音（第 5 批）同一个地方，名字「录音 <UUID>.m4a」
  /// ponytail: 在主线程上读保存目录所在的卷、建目录（开录那一下），保存目录在卡住的网络盘上时会卡住开录；升级路径：开录本来就
  /// 是异步的，挪进一个 @concurrent 的函数里先定好（第五轮体检 P2 只挪了收尾挪文件和剩余空间）
  static func workFile(for directory: URL, medium: Medium = .screen) -> URL {
    let name = "\(medium.workNoun) \(UUID().uuidString).\(medium.ext)"
    let volume = { (url: URL) in
      (try? url.resourceValues(forKeys: [.volumeIdentifierKey]))?.volumeIdentifier
    }
    let support = URL.applicationSupportDirectory
    guard let here = volume(support), let there = volume(directory), here.isEqual(there) else {
      return directory.appending(path: "." + name)
    }
    let folder = support.appending(
      path: "\(Bundle.main.bundleIdentifier ?? "com.yy.kitty-tools.native")/Recording")
    try? FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    return folder.appending(path: name)
  }

  /// 挪进快速保存目录用的名字：「录屏 <开录的时刻>.mp4」（录音「录音 ….m4a」）——取文件的创建时间（系统开录时建文件），
  /// 不按挪的时刻：录 30 分钟的、闪退后隔几天才恢复的，名字都还是开录那一刻（C8）。扩展名跟着文件走：只录声音的音轨没能
  /// 导出成 m4a 时存的是「录音 ….mp4」（录音第 6 批）。ext：另给扩展名（录屏转成的 GIF「录屏 <开录时刻>.gif」，第 7 批）
  static func savedURL(
    for file: URL, in directory: URL, medium: Medium = .screen, ext: String? = nil
  ) -> URL {
    savedURL(for: file, in: directory, prefix: medium.fileNoun, ext: ext)
  }

  /// 同上，前缀现成（主线程外挪文件时用：Medium 的叫法在主线程上取好）
  nonisolated static func savedURL(
    for file: URL, in directory: URL, prefix: String, ext: String? = nil
  ) -> URL {
    let created = (try? file.resourceValues(forKeys: [.creationDateKey]))?.creationDate
    return ScreenshotOutput.availableURL(
      in: directory, date: created ?? .now, prefix: prefix, ext: ext ?? file.pathExtension)
  }

  /// 上次没正常收尾的那一份（第七轮体检 E12 评审）：「进行中」和它的各段——各段记录的第一段对得上「进行中」才算它的
  /// （别的录制留下的过期记录不认，当成只有一段）。启动时 AppDelegate 在第一个 await 之前同步读好交给 recover：
  /// 恢复前要先等删临时文件，开机后马上开录的那一段这时已经写进「进行中」，不能被当成「上次没正常结束」
  static func pending(_ medium: Medium, in defaults: UserDefaults = .standard) -> [String]? {
    guard let path = defaults.string(forKey: medium.inProgressKey) else { return nil }
    let parts = defaults.stringArray(forKey: medium.partsKey) ?? []
    return parts.first == path ? parts : [path]
  }

  /// 启动时（AppDelegate，单测宿主不跑；录屏、录音各查一次）：偏好里还记着进行中的文件 = 上次没正常收尾（闪退、断电）。
  /// snapshot 是 pending 读好的那一份（不给就现读）。
  /// 文件不在了只删记录；能播（常见：本 App 被 kill -9 后 replayd 自己收尾）就挪进快速保存目录——只录声音的（录音第 6 批，
  /// 进行中的是 mp4）先把音轨导出成 m4a，导出不了就原样挪 mp4 并说明；打不开（系统崩溃 / 断电）留在原地、说路径和大小。
  /// 暂停过的（issue #48，记录里不止一段）照正常停止（finalize）：能播的几段先拼成一个再挪（只录声音的只剩一段能播也先导出
  /// 成 m4a），拼不成各段分开挪；打不开的段也挪进保存目录、岛上标出来，空的段删掉（第七轮体检 E12：原来打不开的那段一直
  /// 留在数据目录里，也不说）。记录等拼好、挪完才删（同 E12：原来先删再拼，拼的这几秒里退出就再也接不上了），每落下一步
  /// 记录跟着改成「还剩什么」——拼成了改记成品和打不开的段（同 finalize），挪走的不在原地了：中途退出，下次启动接着做、
  /// 不重复（挪到一半只剩一段打不开的，也照暂停过的挪进保存目录）。拼到一半的成品记在「正在写的临时文件」里，启动时先删
  /// （AppDelegate 先 VideoExport.removePartials 再调这里）。都做完删记录（只提示一次）；返回要弹的岛。
  /// ponytail: 读 / 拼某个坏文件让本 App 闪退的话，记录还在、每次启动都会再撞一次（原来先删记录只撞一次）；真碰上了在记录里
  /// 加一个「试过几次」，到 2 次就只说路径不再碰它
  static func recover(
    _ snapshot: [String]? = nil, into directory: URL, defaults: UserDefaults = .standard,
    medium: Medium = .screen
  ) async -> (title: String, detail: String, tone: Island.Tone)? {
    guard let paths = snapshot ?? pending(medium, in: defaults), let path = paths.first else {
      return nil
    }
    let key = medium.inProgressKey
    // 记录里「进行中」是谁：还是这次恢复的这份才改 / 删（开机后、恢复的这几秒里又开录了一段的话，记录归新的那段，别动）
    var owned = path
    func rewrite(_ files: [URL]) {
      guard defaults.string(forKey: key) == owned else { return }
      guard let head = files.first else {
        defaults.removeObject(forKey: key)
        defaults.removeObject(forKey: medium.partsKey)
        return
      }
      owned = head.path
      defaults.set(head.path, forKey: key)
      defaults.set(files.map(\.path), forKey: medium.partsKey)
    }
    defer { rewrite([]) }
    let manager = FileManager.default
    let found = paths.map { URL(filePath: $0) }.filter { manager.fileExists(atPath: $0.path) }
    let paused = paths.count > 1
    guard let first = found.first else { return nil }
    var playable: [URL] = []
    var unplayable: [URL] = []
    for file in found {
      if (try? await AVURLAsset(url: file).load(.isPlayable)) ?? false {
        playable.append(file)
      } else if paused, isEmpty(file) {
        await RecordingJoin.remove([file])  // 同 finalize：继续时开流失败留下的空段
      } else {
        unplayable.append(file)
      }
    }
    guard paused else {
      return await recoverOne(first, playable: !playable.isEmpty, into: directory, medium: medium)
    }
    var files = playable
    // 同 finalize：几段先拼成一个；只录声音的只剩一段能播（还是 mp4）也先导出成 m4a
    if playable.count > 1
      || (medium == .audio && playable.count == 1 && playable[0].pathExtension != medium.ext),
      let joined = await joined(playable, medium: medium, directory: directory, defaults: defaults)
    {
      // 拼成了：记录改成成品 + 打不开的段（下次启动从这里接着挪、不再拼一遍），再删各段
      rewrite([joined] + unplayable)
      await RecordingJoin.remove(playable)
      files = [joined]
    }
    let all = files + unplayable
    // 只剩一个能播的：同单段
    if all.count == 1, unplayable.isEmpty {
      return await recoverOne(all[0], playable: true, into: directory, medium: medium)
    }
    // 分开挪进保存目录（打不开的也挪，名字后面标出来）；挪不过去的留在原地（改成存盘的名字），说路径
    var saved: [(name: String, broken: Bool)] = []
    for file in all {
      let settled = await settle(file, into: directory, medium: medium, keeps: true)
      guard let landed = settled.file else { continue }
      saved.append(
        (
          settled.moved
            ? landed.lastPathComponent : (landed.path as NSString).abbreviatingWithTildeInPath,
          unplayable.contains(file)
        ))
    }
    if saved.count == 1 {
      // 只剩一段（挪到一半闪退后剩下的那段打不开的）
      let title =
        switch (medium, saved[0].broken) {
        case (.screen, true): String(localized: "上次录屏没有正常结束，文件打不开")
        case (.screen, false): String(localized: "上次录屏没有正常结束，已保存")
        case (.audio, true): String(localized: "上次录音没有正常结束，文件打不开")
        case (.audio, false): String(localized: "上次录音没有正常结束，已保存")
        }
      return (title, saved[0].name, .warning)
    }
    guard !saved.isEmpty else { return nil }
    return (
      medium == .screen
        ? String(localized: "上次录屏没有正常结束，分成了 \(saved.count) 段保存")
        : String(localized: "上次录音没有正常结束，分成了 \(saved.count) 段保存"),
      saved.map { $0.broken ? String(localized: "\($0.name)（打不开）") : $0.name }
        .joined(separator: " · "), .warning
    )
  }

  /// 恢复一个文件（recover）：能播就挪进快速保存目录（只录声音的 mp4 先导出成 m4a；挪在主线程外，settle），挪不了的留在原地
  /// （settle 改成存盘的名字）、打不开的不挪，都说路径和大小
  private static func recoverOne(
    _ found: URL, playable: Bool, into directory: URL, medium: Medium
  ) async -> (title: String, detail: String, tone: Island.Tone) {
    let manager = FileManager.default
    var file = found
    if playable {
      if medium == .audio, file.pathExtension == "mp4", let audio = await extractAudio(from: [file])
      {
        try? manager.removeItem(at: file)
        file = audio
      }
      let settled = await settle(file, into: directory, medium: medium, keeps: true)
      if let target = settled.file, settled.moved {
        let title =
          medium == .screen
          ? String(localized: "上次录屏没有正常结束，已保存")
          : String(localized: "上次录音没有正常结束，已保存")
        return target.pathExtension == medium.ext
          ? (title, target.lastPathComponent, .info)
          : (
            title, String(localized: "没能转成 \(medium.ext)，存的是 mp4 · \(target.lastPathComponent)"),
            .warning
          )
      }
      file = settled.file ?? file
    }
    let bytes =
      ((try? manager.attributesOfItem(atPath: file.path))?[.size] as? NSNumber)?.int64Value ?? 0
    let title =
      switch (medium, playable) {
      case (.screen, true): String(localized: "上次录屏没有正常结束")
      case (.screen, false): String(localized: "上次录屏没有正常结束，文件打不开")
      case (.audio, true): String(localized: "上次录音没有正常结束")
      case (.audio, false): String(localized: "上次录音没有正常结束，文件打不开")
      }
    return (
      title,
      "\((file.path as NSString).abbreviatingWithTildeInPath) · \(bytes.formatted(.byteCount(style: .file)))",
      .warning
    )
  }

  /// 只录声音的 mp4（1 fps 的小方块视频轨 + 一条 AAC 音轨，录音第 6 批；暂停过的是几段，issue #48）→ 第一段旁边同名的 .m4a：
  /// 几段的音轨首尾相接排进一个只含音轨的 composition，先 Passthrough（不重新编码，第 0 批实测 3 s 的 31 ms；每段开头的 AAC
  /// 预热靠编辑表），不行再 AppleM4A（重新编码）。成功返回 m4a（创建时间改成第一段的：存盘名按开录时刻，savedURL），各段留给
  /// 调用方删；读不出音轨、两种都失败返回 nil。系统的 async API，主线程直接 await
  static func extractAudio(from parts: [URL]) async -> URL? {
    guard let first = parts.first else { return nil }
    let target = first.deletingPathExtension().appendingPathExtension(Medium.audio.ext)
    // 留住 asset 到导出完：音轨对它是弱引用（AVAssetTrack.asset），asset 一放掉音轨就读不出来、插不进 composition
    // （实录踩到过：写成临时的 AVURLAsset(url:).loadTracks 时两种导出都失败）
    let assets = parts.map { AVURLAsset(url: $0) }
    defer { withExtendedLifetime(assets) {} }
    let composition = AVMutableComposition()
    guard
      let track = composition.addMutableTrack(
        withMediaType: .audio, preferredTrackID: kCMPersistentTrackID_Invalid)
    else { return nil }
    var cursor = CMTime.zero
    for asset in assets {
      guard let source = try? await asset.loadTracks(withMediaType: .audio).first,
        let range = try? await source.load(.timeRange),
        (try? track.insertTimeRange(range, of: source, at: cursor)) != nil
      else {
        Log.record.error("录音的音轨读不出来")
        return nil
      }
      cursor = cursor + range.duration
    }
    let manager = FileManager.default
    for preset in [AVAssetExportPresetPassthrough, AVAssetExportPresetAppleM4A] {
      try? manager.removeItem(at: target)
      guard let session = AVAssetExportSession(asset: composition, presetName: preset) else {
        continue
      }
      do {
        try await session.export(to: target, as: .m4a)
      } catch {
        Log.record.error("录音导出 m4a 失败（\(preset)）：\(Log.reason(error))")
        continue
      }
      if let created = (try? first.resourceValues(forKeys: [.creationDateKey]))?.creationDate {
        try? manager.setAttributes([.creationDate: created], ofItemAtPath: target.path)
      }
      return target
    }
    try? manager.removeItem(at: target)
    return nil
  }

  // MARK: 纯函数（配单测）

  /// 输出像素：点 × 每点像素（标准清晰度按每点 1 像素）；宽或高超过这种编码的硬编上限（H.264 4096、HEVC 8192）时等比缩到
  /// 都不超过；宽高取偶数、至少 2
  nonisolated static func outputSize(
    points: CGSize, scale: CGFloat, sharpness: Sharpness = .original, codec: Codec = .h264
  ) -> (width: Int, height: Int) {
    let scale = sharpness == .standard ? 1 : scale
    var width = points.width * scale
    var height = points.height * scale
    let longest = max(width, height)
    if longest > CGFloat(codec.maxSide) {
      width *= CGFloat(codec.maxSide) / longest
      height *= CGFloat(codec.maxSide) / longest
    }
    let even = { (value: CGFloat) in max(2, Int(value.rounded()) / 2 * 2) }
    return (even(width), even(height))
  }

  /// 录的那一块的右边、下边裁到输出像素的偶数（左上角不动）：输出只能是偶数，源多出来的那一个像素会让整个画面重新采样、
  /// 字边发虚（对标排查 recording-A3）
  nonisolated static func evenSource(_ source: CGRect, scale: CGFloat, sharpness: Sharpness)
    -> CGRect
  {
    let scale = sharpness == .standard ? 1 : scale
    let even = { (points: CGFloat) -> CGFloat in
      let pixels = (points * scale).rounded()
      return pixels > 2 && Int(pixels) % 2 == 1 ? (pixels - 1) / scale : points
    }
    return CGRect(
      x: source.minX, y: source.minY, width: even(source.width), height: even(source.height))
  }

  /// 只录声音时录的那一小块（点，AppKit 全局坐标）：那块屏左上角 64 × 64（sourceRect 是屏内的 (0, 0, 64, 64)）
  nonisolated static func audioOnlyRegion(_ screen: CGRect) -> CGRect {
    CGRect(
      x: screen.minX, y: screen.maxY - audioOnlySide, width: audioOnlySide, height: audioOnlySide)
  }

  /// poster 取帧的时刻（秒）：视频轨结束前 0.1 s，不到 0.1 s 的取开头
  nonisolated static func posterTime(_ duration: Double) -> Double {
    max(0, duration - 0.1)
  }

  /// poster 的尺寸上限（AVAssetImageGenerator.maximumSize，等比缩进去）：选区像素，长边不超过 posterMaxSide
  nonisolated static func posterLimit(_ pixels: CGSize) -> CGSize {
    let fit = min(1, posterMaxSide / max(pixels.width, pixels.height, 1))
    return CGSize(width: (pixels.width * fit).rounded(), height: (pixels.height * fit).rounded())
  }

  /// 按录制条的开关配流（第 4 批），返回要挂的空输出（录什么挂什么，第 0 批实测不挂会每帧刷日志）：
  /// 系统声音 48 kHz 立体声；麦克风是设置里选的那个（没选、不在了不设设备 ID = 跟随系统输入）。显示点按、显示按键不在这里配（手测反馈第 1、2 批）：
  /// 圈和按键胶囊是 InputOverlay 自己画的窗口，系统的 showMouseClicks 不开（免得叠两层），像素格式也就不用为它换成
  /// BGRA、文件照常带色彩标记。
  /// options.microphone 是开关开着且有授权
  nonisolated static func configure(
    _ configuration: SCStreamConfiguration, _ options: Options
  ) -> [SCStreamOutputType] {
    var outputs: [SCStreamOutputType] = [.screen]
    if options.systemAudio {
      configuration.capturesAudio = true
      configuration.sampleRate = 48_000
      configuration.channelCount = 2
      outputs.append(.audio)
    }
    if options.microphone {
      configuration.captureMicrophone = true
      // 设置里选的那个（X18）；nil = 跟随系统输入
      configuration.microphoneCaptureDeviceID = options.microphoneDevice
      outputs.append(.microphone)
    }
    return outputs
  }

  /// 麦克风这一步（C1-a）：开关关着不管授权；允许就录；没问过才问；拒绝过、受限（家长控制 / 描述文件）不再问。
  /// 摄像头（2026-12-19）是同一套，也走它
  nonisolated static func microphoneAccess(wanted: Bool, status: AVAuthorizationStatus)
    -> MicrophoneAccess
  {
    guard wanted else { return .unused }
    switch status {
    case .authorized: return .granted
    case .notDetermined: return .ask
    default: return .denied
    }
  }

  /// 显示按键这一步（手测反馈第 2 批，同麦克风的写法）：开关关着不管授权；有辅助功能授权就显示；没有就这次不显示
  /// （辅助功能没有「没问过就当场问」这一档：系统框只弹一次，而且要到系统设置里手动勾）
  nonisolated static func keysAccess(wanted: Bool, trusted: Bool) -> KeysAccess {
    guard wanted else { return .unused }
    return trusted ? .granted : .denied
  }

  /// 开录前授权不够时的警告岛（纯函数，配单测）：麦克风、摄像头、辅助功能（显示按键）这次谁没拿到就并进一条——岛开着时
  /// 再 show 是原地替换内容，各说各的话前一条一帧都看不到，用户不知道这段录屏少了什么。三样都拿到了 nil。
  /// 麦克风单独的那条由 microphoneAllowed 自己出（录音也用，说法不同），这里也给出同样的字
  nonisolated static func deniedNotice(microphone: Bool, camera: Bool, keys: Bool) -> (
    title: String, detail: String
  )? {
    switch (microphone, camera, keys) {
    case (false, false, false): nil
    case (true, false, false): (String(localized: "没有麦克风授权"), String(localized: "这段录屏不带麦克风"))
    case (false, true, false): (String(localized: "没有摄像头授权"), String(localized: "这段录屏不带摄像头"))
    case (false, false, true): (String(localized: "没有辅助功能授权"), String(localized: "这段录屏不显示按键"))
    case (true, true, false):
      (String(localized: "没有麦克风和摄像头授权"), String(localized: "这段录屏不带麦克风和摄像头"))
    case (true, false, true):
      (String(localized: "没有麦克风和辅助功能授权"), String(localized: "这段录屏不带麦克风、不显示按键"))
    case (false, true, true):
      (String(localized: "没有摄像头和辅助功能授权"), String(localized: "这段录屏不带摄像头、不显示按键"))
    case (true, true, true):
      (
        String(localized: "没有麦克风、摄像头和辅助功能授权"),
        String(localized: "这段录屏不带麦克风和摄像头、不显示按键")
      )
    }
  }

  /// 开录前倒数几秒：设置里只给 0 / 3 / 5，存的值在 0…5 之间照用（实录自检用 1 s），出了这个范围按默认 3
  nonisolated static func countdownSeconds(_ stored: Int) -> Int {
    (0...(Prefs.screenRecordCountdownChoices.max() ?? 5)).contains(stored) ? stored : 3
  }

  /// 倒数开始时的播报（按实际秒数）；Esc 没注册上就不提它
  nonisolated static func countdownAnnouncement(_ seconds: Int, escapes: Bool) -> String {
    escapes
      ? String(localized: "\(seconds) 秒后开始录屏，按 Esc 取消") : String(localized: "\(seconds) 秒后开始录屏")
  }

  /// 收尾按什么说：用户放弃 / 取消过就按它（放弃后写完超时、取消挂着时没开起来，都不能说成「已保存已录的部分」/「录屏失败」、
  /// 把文件挪进保存目录），否则按 record 返回的
  nonisolated static func outcome(_ returned: Reason, abandoned: Reason?) -> Reason {
    abandoned ?? returned
  }

  /// 停下后先不挪、交给 AppDelegate 转成 GIF 吗（纯函数，配单测）：录成 GIF、正常停或录满 1 分钟、要存的正好一个文件。
  /// 中断、失败、暂停过的几段没拼成一个的照常存成录屏（岛说原因，视频卡上还能「转成 GIF」）
  nonisolated static func holdsForGIF(_ gif: Bool, reason: Reason, files: Int) -> Bool {
    gif && (reason == .user || reason == .gifLimit) && files == 1
  }

  /// 计时：「0:12」，一小时起「1:02:03」（菜单栏停止项和录制 HUD 共用）
  nonisolated static func clock(_ seconds: Int) -> String {
    let (hours, minutes, rest) = (seconds / 3600, seconds / 60 % 60, seconds % 60)
    return hours > 0
      ? String(format: "%d:%02d:%02d", hours, minutes, rest)
      : String(format: "%d:%02d", seconds / 60, rest)
  }

  /// 旁白读的时长：「12 秒」「1 分 5 秒」「1 小时 2 分 3 秒」
  nonisolated static func spoken(_ seconds: Int) -> String {
    let (hours, minutes, rest) = (seconds / 3600, seconds / 60 % 60, seconds % 60)
    // 每一段各自走单复数（英文「1 minute 5 seconds」），段间空格（中文原来就有）
    let parts = [
      hours > 0 ? String(localized: "duration.hours", defaultValue: "\(hours) 小时") : nil,
      hours > 0 || minutes > 0
        ? String(localized: "duration.minutes", defaultValue: "\(minutes) 分") : nil,
      String(localized: "duration.seconds", defaultValue: "\(rest) 秒"),
    ]
    return parts.compactMap { $0 }.joined(separator: " ")
  }

  /// 流停了：控制中心「停止共享」（-3817）当用户停的，其余是系统中止
  nonisolated static func reason(streamStopped domain: String, code: Int, text: String) -> Reason {
    domain == SCStreamError.errorDomain && code == SCStreamError.Code.userStopped.rawValue
      ? .user : .system(code: code, text: text)
  }

  /// 写入失败时按什么说（停止原因第一个为准）：已经因为中断在停（锁屏、磁盘满时系统停流……）按那个原因说；
  /// 用户停的、还没停的按写入失败说（用户停的不能说成「已保存录屏」）
  nonisolated static func reason(writeFailed text: String, stopping: Reason?) -> Reason {
    if let stopping, stopping != .user { return stopping }
    return .failed(String(localized: "写入失败：\(text)"))
  }

  /// startCapture 抛错：-3801（用户拒绝）/ -3802（没开起来，多半是授权）按屏幕录制授权问题，-3820 是麦克风开不起来，
  /// 其余照错误说
  nonisolated static func reason(startFailed error: any Error) -> Reason {
    let error = error as NSError
    guard error.domain == SCStreamError.errorDomain else {
      return .failed(String(localized: "没能开始录制：\(error.localizedDescription)"))
    }
    switch error.code {
    case SCStreamError.Code.userDeclined.rawValue, SCStreamError.Code.failedToStart.rawValue:
      return .denied
    case SCStreamError.Code.failedToStartMicrophoneCapture.rawValue:
      return .failed(String(localized: "没能开始录制：麦克风出了问题"))
    default:
      return .failed(String(localized: "没能开始录制：\(error.localizedDescription)"))
    }
  }

  /// 结果岛：正常停 = 已保存 + 文件名 · 时长；中断 / 失败但文件在 = 警告「已保存已录的部分」+ 原因 · 时长；
  /// 挪不进快速保存目录 = 警告「已在访达中显示」（AppDelegate 在访达里选中它；岛不接鼠标、2 s 就走，长路径没用）；
  /// 什么也没录下 = 错误；放弃 = 信息「已放弃录屏」。倒数中取消是用户自己点的，不出岛（nil，AppDelegate 只播报）。
  /// 麦克风中途断开（第 4 批）：详情补「后半段没有麦克风声音」，正常停也变成警告（岛照样出来，用户要知道）。
  /// folder 是快速保存目录的访达显示名；medium 是录音时（第 5 批）同样的说法把「录屏」换成「录音」；授权问题分屏幕录制
  /// （录屏、录系统声音）和麦克风（只录麦克风）。只录声音的音轨没能导出成 m4a（第 6 批，存的是 mp4）：详情补一句，正常停也是警告
  static func summary(_ result: Result, folder: String, medium: Medium = .screen) -> (
    title: String, detail: String, tone: Island.Tone
  )? {
    let screen = medium == .screen
    switch result.reason {
    case .cancelled: return nil
    case .discarded:
      return (
        screen ? String(localized: "已放弃录屏") : String(localized: "已放弃录音"),
        String(localized: "没有保存"), .info
      )
    case .denied:
      return (
        String(localized: "需要「屏幕录制」授权"),
        screen ? String(localized: "录屏要用") : String(localized: "录系统声音要用"),
        .warning
      )
    case .noMicrophoneAccess:
      return (String(localized: "需要麦克风授权"), String(localized: "到 系统设置 › 麦克风 里打开"), .warning)
    default: break
    }
    guard let file = result.file else {
      return (
        screen ? String(localized: "录屏失败") : String(localized: "录音失败"),
        result.reason.note ?? String(localized: "没有录下内容"), .error
      )
    }
    let length = clock(Int(result.duration.components.seconds))
    var notes = result.microphoneLost ? [String(localized: "后半段没有麦克风声音")] : []
    if result.pieces > 1 {
      notes.append(String(localized: "存成了 \(result.pieces) 个文件"))
    }
    if file.pathExtension != medium.ext {
      notes.append(String(localized: "没能转成 \(medium.ext)，存的是 mp4"))
    }
    let detail = { (first: String) in ([first] + notes + [length]).joined(separator: " · ") }
    guard result.moved else {
      return (
        screen
          ? String(localized: "录屏没能存进「\(folder)」") : String(localized: "录音没能存进「\(folder)」"),
        detail(String(localized: "已在访达中显示")), .warning
      )
    }
    let saved = screen ? String(localized: "已保存录屏") : String(localized: "已保存录音")
    guard let note = result.reason.note else {
      // 断了麦克风、存成了 mp4：卡片上就有文件，岛里省掉文件名、把这句放前面
      return notes.isEmpty
        ? (saved, detail(file.lastPathComponent), .success)
        : (saved, (notes + [length]).joined(separator: " · "), .warning)
    }
    return (String(localized: "已保存已录的部分"), detail(note), .warning)
  }
}
