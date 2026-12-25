// 只录麦克风的录法（第七轮体检 N8「录音能选麦克风」，PLAN §10「第七轮体检新功能」；会话在 AudioRecorder）：
// AVCaptureSession + 这一次用的那个麦克风（AVCaptureDeviceInput）+ AVCaptureAudioFileOutput 直接写 m4a（AudioRecorder.settings：
// AAC、48 kHz、单声道、128 kbps）。原来的 AVAudioRecorder 只能录系统默认的输入，换成它是因为：
// - 设备按 AVCaptureDevice 的 uniqueID 挑，和录屏的 microphoneCaptureDeviceID、设置 › 录制的选单是同一种编号；AVAudioEngine
//   设输入设备要换成 CoreAudio 的设备号（C 接口），还得自己转码、混成单声道、写 AAC。
// - 暂停 / 继续续写同一个文件是它自带的（pauseRecording / resumeRecording，macOS 一直有），同 AVAudioRecorder。
// - 电平：录制那条连接上的 audioChannels.averagePowerLevel（dBFS），20 Hz 在主线程读，同原来的 updateMeters / averagePower。
// - 出错（磁盘满、设备没了、编码出错）它自己把文件收好、回调 didFinishRecording(error:)——原来靠电平定时器看 isRecording、
//   看不到原因（那条 ponytail 的升级路径）。
// 委托在别的线程回调（文档：不要假设在哪个线程）：CaptureEvents 是 nonisolated、无状态的类，只把 Sendable 的事件投进
// AsyncStream，主线程逐个消费（mac-native §3，同 RecordingEvents）。startRunning / stopRunning 会等设备开 / 关好，在主线程直接调
// （同原来 AVAudioRecorder.record() 在主线程，第 0 批实测冷启动 41 ms）。
// ponytail: startRunning 在主线程上等；蓝牙耳机切通话模式这类慢的设备会卡这一下。真卡得明显就把会话挪到它自己的串行队列上建、开、停
// （同启动器文件搜索的 Spotlight 查询，mac-native §3）。
// 边录边转（转文字第 5 批）：同一个会话另挂一个 AVCaptureAudioDataOutput（只在要边录边转时），按 audioSettings 要 Float32 的 PCM，
// 样本回调里交给 LiveHooks.listen（同录屏管线的样本）——原来另开一个 AVAudioEngine 听系统默认输入（MicrophoneTap），选了别的麦克风
// 时听的就是另一个了。这路样本回调 SDK 要一个串行队列、不收 nil：全仓库只在这里建这一个 DispatchQueue（mac-native §3 的例外）；
// 暂停时关掉那条连接（isEnabled），暂停的那一段不进字幕。样本的时刻按主机时钟算（同录屏管线的 ponytail，见 LiveTranscriber 文件头）。
// 只听、不写文件（转文字的按住说话，2026-12-19，`start(writingTo: nil)`）：会话里只接麦克风和样本那一路，同一个样本队列；
// stop 当场停会话、交「收好了」（没有文件要等）。

import AVFoundation
import OSLog

/// 文件输出的委托 + 边录边转那一路的样本委托：只把发生了什么投出去（无状态，回调在别的线程）
nonisolated final class CaptureEvents: NSObject, AVCaptureFileOutputRecordingDelegate,
  AVCaptureAudioDataOutputSampleBufferDelegate, Sendable
{
  let feed: AsyncStream<MicrophoneCapture.Event>.Continuation
  /// 边录边转：样本的每一块交给它（第二个参数：是麦克风那一路）
  let listen: (@Sendable (CMSampleBuffer, Bool) -> Void)?

  init(
    feed: AsyncStream<MicrophoneCapture.Event>.Continuation,
    listen: (@Sendable (CMSampleBuffer, Bool) -> Void)?
  ) {
    self.feed = feed
    self.listen = listen
  }

  func fileOutput(
    _ output: AVCaptureFileOutput, didStartRecordingTo fileURL: URL,
    from connections: [AVCaptureConnection]
  ) {
    feed.yield(.started)
  }

  /// 每一次 startRecording 都会来一次（叫停的、出错的都是它）。错误里标着「其实存好了」（磁盘满、到了大小上限）的不算错
  func fileOutput(
    _ output: AVCaptureFileOutput, didFinishRecordingTo outputFileURL: URL,
    from connections: [AVCaptureConnection], error: (any Error)?
  ) {
    let error = error as NSError?
    let fine = error?.userInfo[AVErrorRecordingSuccessfullyFinishedKey] as? Bool ?? false
    // 原话（可能带文件名）只给界面，日志里只记域和代码
    if let error, !fine { Log.record.error("录音停了：\(Log.reason(error))") }
    feed.yield(.finished(error: fine ? nil : error?.localizedDescription))
  }

  func captureOutput(
    _ output: AVCaptureOutput, didOutput sampleBuffer: CMSampleBuffer,
    from connection: AVCaptureConnection
  ) {
    listen?(sampleBuffer, true)
  }
}

final class MicrophoneCapture {
  nonisolated enum Event: Sendable {
    /// 开始写文件：计时零点
    case started
    /// 文件收好了（叫停的、出错停的都是它）；error：出错的原因，文件里已经有的照样能用
    case finished(error: String?)
  }

  /// 边录边转那一路要的格式：Float32 交错的线性 PCM（LiveAudio.chunk 只认它），采样率、声道照设备的（LiveAudio 自己换）
  static let listenSettings: [String: Any] = [
    AVFormatIDKey: kAudioFormatLinearPCM, AVLinearPCMBitDepthKey: 32, AVLinearPCMIsFloatKey: true,
    AVLinearPCMIsBigEndianKey: false, AVLinearPCMIsNonInterleaved: false,
  ]

  /// 这一次用的麦克风
  let device: AVCaptureDevice
  /// 边录边转那一路挂上了
  private(set) var isListening = false
  private let session = AVCaptureSession()
  private let output = AVCaptureAudioFileOutput()
  private let events: CaptureEvents
  private let onEvent: (Event) -> Void
  /// 边录边转那一路（不要时 nil；它的样本队列由它自己留着）
  private var samples: AVCaptureAudioDataOutput?
  private var finishDeadline: Task<Void, Never>?
  private var began = false
  private var finished = false
  /// 在写文件（只听的那种是 false）
  private var writes = false

  /// listen：边录边转（LiveHooks.listen；不要是 nil）；onEvent：开始写了、文件收好了（主线程）
  init(
    device: AVCaptureDevice, listen: (@Sendable (CMSampleBuffer, Bool) -> Void)?,
    onEvent: @escaping (Event) -> Void
  ) {
    self.device = device
    self.onEvent = onEvent
    let (stream, feed) = AsyncStream<Event>.makeStream()
    events = CaptureEvents(feed: feed, listen: listen)
    Task { [weak self] in
      for await event in stream { self?.received(event) }
    }
  }

  /// 开会话、开始写 url（不能已经有这个文件；nil = 只听，样本交给 listen、不写文件，要给 listen）。开不起来（设备被占、没了、
  /// 格式不支持）false，什么都没留下（事件流也收掉，init 里等它的那个 Task 跟着结束）；开起来之后「开始写了」「收好了」经 onEvent 来
  /// （只听的那种只有「收好了」，stop 时当场来）
  func start(writingTo url: URL?) -> Bool {
    if open(writingTo: url) { return true }
    events.feed.finish()
    return false
  }

  private func open(writingTo url: URL?) -> Bool {
    guard let input = try? AVCaptureDeviceInput(device: device), session.canAddInput(input) else {
      Log.record.error("录音：麦克风接不进会话")
      return false
    }
    session.beginConfiguration()
    session.addInput(input)
    if url != nil {
      guard session.canAddOutput(output) else {
        session.commitConfiguration()
        Log.record.error("录音：文件输出接不上")
        return false
      }
      session.addOutput(output)
      // 格式要在接进会话之后设：之前设的，macOS 27 上接进会话时被丢掉，录出来是默认格式（2026-12-09 N8 评审实测）
      output.audioSettings = AudioRecorder.settings
      writes = true
    }
    // 边录边转那一路：接不上只是这次没有字幕，录音照录
    if events.listen != nil {
      let data = AVCaptureAudioDataOutput()
      data.audioSettings = Self.listenSettings
      if session.canAddOutput(data) {
        let queue = DispatchQueue(label: "kitty.record.listen", qos: .userInitiated)
        data.setSampleBufferDelegate(events, queue: queue)
        session.addOutput(data)
        samples = data
        isListening = true
      }
    }
    session.commitConfiguration()
    guard let url else {
      // 只听：样本那一路接不上就什么都没有
      guard isListening else { return false }
      session.startRunning()
      return session.isRunning
    }
    let kept = output.audioSettings
    if (kept?[AVFormatIDKey] as? NSNumber)?.uint32Value != kAudioFormatMPEG4AAC
      || (kept?[AVSampleRateKey] as? NSNumber)?.intValue != 48_000
      || (kept?[AVNumberOfChannelsKey] as? NSNumber)?.intValue != 1
    {
      // 手测时看日志认格式有没有设上（录出来的文件另用 afinfo 看）
      Log.record.error("录音：文件输出的格式没设上，按默认格式录")
    }
    session.startRunning()
    guard session.isRunning else {
      Log.record.error("录音：会话开不起来")
      return false
    }
    output.startRecording(to: url, outputFileType: .m4a, recordingDelegate: events)
    return true
  }

  /// 暂停 / 继续写同一个文件；边录边转那一路跟着关 / 开（暂停的那一段不进字幕）
  func pause() {
    output.pauseRecording()
    samples?.connection(with: .audio)?.isEnabled = false
  }

  func resume() {
    samples?.connection(with: .audio)?.isEnabled = true
    output.resumeRecording()
  }

  /// 这一刻的电平（dBFS，各声道里最响的）
  var power: Float {
    Self.loudest(output.connection(with: .audio)?.audioChannels.map(\.averagePowerLevel) ?? [])
  }

  /// 各声道的电平合成一个（纯函数，配单测）：取最响的；没有声道、读到的不是有限数算 −120（同 AudioRecorder.power 的底）
  nonisolated static func loudest(_ channels: [Float]) -> Float {
    max(-120, channels.filter(\.isFinite).max() ?? -120)
  }

  /// 停止写（收好了经 onEvent(.finished)；每次 startRecording 都会有一次）。还没开始写时连会话一起停（这一刻的 stopRecording
  /// 可能落空、之后照样开始写）；10 s 还没收好（设备卡住）就停掉会话、当收好了（文件可能打不开，recover 那边同样认）
  func stop() {
    guard !finished else { return }
    // 只听：没有文件要等，当场停会话、交「收好了」
    guard writes else { return received(.finished(error: nil)) }
    output.stopRecording()
    if !began { session.stopRunning() }
    finishDeadline = Task { [weak self] in
      // 按醒着的时间算（.suspending）：停的那一下合了盖，醒来不该马上当成「没按时存好」
      try? await Task.sleep(for: .seconds(10), clock: .suspending)
      // 取消了也会马上醒（try? 吞了取消）：收好了的不再补
      guard !Task.isCancelled, let self, !self.finished else { return }
      Log.record.error("录音：停了 10 s 还没收好")
      self.received(.finished(error: String(localized: "录音没能按时存好")))
    }
  }

  /// 主线程上逐个处理：收好了就停会话（放开麦克风，菜单栏的麦克风指示灭）、只交一次
  private func received(_ event: Event) {
    guard !finished else { return }
    if case .started = event { began = true }
    if case .finished = event {
      finished = true
      finishDeadline?.cancel()
      events.feed.finish()
      // 先停会话、再摘委托：反过来的话，已经采到、还在路上的那一块就丢了，按住说话少最后 0.1 秒（对标排查 recording-B1，
      // 合成音实测 5 句里 2 句丢末字）
      session.stopRunning()
      samples?.setSampleBufferDelegate(nil, queue: nil)
    }
    onEvent(event)
  }
}
