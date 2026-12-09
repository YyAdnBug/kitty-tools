// 录音第 5 批（AudioRecorder）的纯函数与不真录的流程：电平历史（HUD 的最近 3 s = 24 根、每根 2.5 个样本取最大；整段包络有上限、
// 满了两两合并）、「没听到声音」的门槛（−70 dB、开头 5 s）、电平竖条高度的映射（−50 dB → 2 pt、0 dB → 20 pt）、包络按条数重新
// 分组、飞入起点（HUD 处和 poster 同比例的小框）、波形 poster 的尺寸和画法、结果岛的录音说法、闪退恢复（录音的偏好键）、
// 授权（拒绝过 / 刚点了不允许 / 等授权框时停止——授权状态和系统框都是注入的，不真弹框、不真录音）。
// 第 6 批（来源：系统声音 / 两者走录屏管线）补：一块样本的电平（dBFS 均方根）、「两者」只看麦克风那一路、来源的偏好、
// 屏幕录制授权和麦克风授权的两种岛、存成 mp4（没能导出 m4a）的说法、音轨导出失败留着 mp4、「两者」等麦克风授权框时停止 =
// 取消且来源弹回系统声音（不碰录制条的开关）。
// 手测反馈第 3 批（先出控制条、待录）补：来源开关「至少留一个」、「立即开始」的默认、待录时旁白说的话、待录阶段不出窗口也测得到的
// 部分（没开始就 stop / close、allowsStart 不允许、开始那一刻才读来源、开始后 isStarted）。open() 会真把控制条摆到屏幕上，
// 放在按需实录 audioRecorderReadyTake(_:)。
// 真录在按需实录自检 RecordingProbeTests.audioRecorderTake / audioRecorderSystemTake；录音 HUD 在 RecordingHUDTests，录音卡在 VideoCardTests。

import AVFoundation
import AppKit
import Testing

@testable import KittyTools

struct AudioRecorderTests {
  /// HUD 的电平：20 Hz 采样，每 2.5 个样本一根（3、2、3、2…，取最大），只留最近 24 根（3 s）
  @Test func recentLevelsGroupAndCap() {
    var levels = AudioRecorder.Levels()
    for value in [-60, -40, -50, -30, -35] as [Float] { levels.add(value) }
    // 第 0–2 个样本一根（最大 −40），第 3–4 个一根（最大 −30）
    #expect(levels.recent == [-40, -30])
    for _ in 0..<200 { levels.add(-20) }
    #expect(levels.recent.count == AudioRecorder.Levels.bars)
    #expect(levels.recent.allSatisfy { $0 == -20 })
    // 3 s（60 个样本）正好 24 根
    var three = AudioRecorder.Levels()
    for index in 0..<60 { three.add(Float(-index)) }
    #expect(three.recent.count == 24 && three.recent.first == 0 && three.recent.last == -58)
  }

  /// 整段的包络：桶数到上限就两两合并（取最大）、每桶样本数加倍——长录音不无限涨，最响的那一下不丢
  @Test func envelopeStaysBounded() {
    var levels = AudioRecorder.Levels()
    let limit = AudioRecorder.Levels.envelopeLimit
    for index in 0..<limit { levels.add(index == 7 ? -3 : -40) }
    #expect(levels.envelope.count == limit)
    levels.add(-40)  // 满了：合并成一半再接一个新桶
    #expect(levels.envelope.count == limit / 2 + 1)
    #expect(levels.envelope[3] == -3)  // 第 7 个样本在合并后的第 3 桶
    for _ in 0..<(20 * 60 * 60) { levels.add(-45) }  // 再录一小时
    #expect(levels.envelope.count <= limit)
    #expect(levels.envelope.max() == -3)
  }

  /// 「没听到声音」（A4-a）：门槛 −70 dB（安静房间底噪约 −41 到 −51 不算、数字静音 −120 算），开头 5 s 一直没到才出，
  /// 听到过就收起
  @Test func silenceNeedsFiveQuietSeconds() {
    #expect(AudioRecorder.silenceThreshold == -70)
    var quiet = AudioRecorder.Levels()
    for _ in 0..<100 { quiet.add(-120) }
    #expect(!quiet.heard)
    #expect(!AudioRecorder.showsSilence(heard: quiet.heard, recorded: .seconds(4.9)))
    #expect(AudioRecorder.showsSilence(heard: quiet.heard, recorded: .seconds(5)))
    var room = AudioRecorder.Levels()
    room.add(-51)  // 安静房间最低的底噪
    #expect(room.heard)
    #expect(!AudioRecorder.showsSilence(heard: room.heard, recorded: .seconds(30)))
    var edge = AudioRecorder.Levels()
    edge.add(-70.5)
    #expect(!edge.heard)
    edge.add(-70)
    #expect(edge.heard)
  }

  /// 竖条高度：−50 dB 及以下 2 pt、0 dB 到最高（HUD 20 pt），中间按 dB 线性
  @Test func meterHeightMapsDecibels() {
    #expect(AudioRecorder.meterHeight(-120) == 2)
    #expect(AudioRecorder.meterHeight(-50) == 2)
    #expect(AudioRecorder.meterHeight(-25) == 11)
    #expect(AudioRecorder.meterHeight(0) == 20)
    #expect(AudioRecorder.meterHeight(6) == 20)
    #expect(AudioRecorder.meterHeight(0, tallest: 70) == 70)
  }

  /// 包络按条数重新分组：每条取那一段的最大；比条数少时按比例重复；空的没有条
  @Test func resampleKeepsPeaks() {
    #expect(AudioRecorder.resample([-10, -20, -30, -40], to: 2) == [-10, -30])
    #expect(AudioRecorder.resample([-10, -20, -3, -40, -50, -60], to: 3) == [-10, -3, -50])
    #expect(AudioRecorder.resample([-10, -20], to: 4) == [-10, -10, -20, -20])
    #expect(AudioRecorder.resample([], to: 4).isEmpty)
  }

  /// 飞入起点：HUD 的中心、HUD 那么高、poster 的宽高比（16:10）——从小卡长到 200 × 125 的录音卡
  @Test func flightStartsSmallAtTheHUD() throws {
    let hud = CGRect(x: 600, y: 94, width: 300, height: 40)
    let start = AudioRecorder.flightStart(hud: hud)
    #expect(start == CGRect(x: 718, y: 94, width: 64, height: 40))
    #expect(
      start.width / start.height == AudioRecorder.posterSize.width / AudioRecorder.posterSize.height
    )
    // 落地是 poster 的尺寸（不按起点的小框算）
    let screen = try #require(NSScreen.screens.first)
    let from = CGRect(
      x: screen.frame.midX - 32, y: screen.frame.minY + 100, width: 64, height: 40)
    #expect(
      FlyCard.landingRect(for: from, size: AudioRecorder.posterSize)?.size
        == CGSize(width: 200, height: 125))
    #expect(FlyCard.landingRect(for: from)?.size == from.size)
  }

  /// 波形 poster：2x、和视频卡同比例；响的那段竖条高、安静的那段只有 2 pt，底色是 HUD 底色
  @Test func waveformPoster() throws {
    let loud = Array(repeating: Float(0), count: 20) + Array(repeating: Float(-120), count: 20)
    let poster = try #require(AudioRecorder.waveform(loud))
    #expect(poster.width == 400 && poster.height == 250)
    // 左半（响）中线往上 60 px 处是竖条，右半（静）那里是底色
    let data = try #require(poster.dataProvider?.data as Data?)
    let row = poster.bytesPerRow
    func brightness(x: Int, y: Int) -> Int { Int(data[y * row + x * 4 + 1]) }  // BGRA 的 G
    let upper = 125 - 60
    let loudColumn = (0..<200).map { brightness(x: $0, y: upper) }.max() ?? 0
    let quietColumn = (200..<400).map { brightness(x: $0, y: upper) }.max() ?? 0
    #expect(loudColumn > 180 && quietColumn < 60, "响 \(loudColumn)，静 \(quietColumn)")
    // 底色不透明（它是卡片上的图，半透明会透出卡片下面桌面的字）
    #expect(data[3] == 255 && data[row * 125 + 399 * 4 + 3] == 255)
    #expect(AudioRecorder.waveform([]) != nil)  // 不到一个样本也有图（全是最矮的竖条）
  }

  /// 结果岛把「录屏」换成「录音」；拒绝授权是「需要麦克风授权」；闪退恢复读录音自己的偏好键、名字「录音 ….m4a」
  @Test func summaryAndRecoverSpeakAudio() async throws {
    let saved = URL(filePath: "/tmp/录音 2026-09-30 10.00.00.m4a")
    func summary(_ file: URL?, moved: Bool = true, _ reason: ScreenRecorder.Reason) -> [String] {
      let result = ScreenRecorder.Result(
        file: file, moved: moved, duration: .seconds(65), reason: reason)
      guard let text = ScreenRecorder.summary(result, folder: "桌面", medium: .audio) else {
        return []
      }
      return [text.title, text.detail, "\(text.tone)"]
    }
    #expect(summary(saved, .user) == ["已保存录音", "录音 2026-09-30 10.00.00.m4a · 1:05", "success"])
    #expect(summary(saved, .sleep) == ["已保存已录的部分", "睡眠前已自动停止 · 1:05", "warning"])
    #expect(summary(saved, .microphoneLost) == ["已保存已录的部分", "麦克风断开了，已自动停止 · 1:05", "warning"])
    #expect(summary(saved, moved: false, .user) == ["录音没能存进「桌面」", "已在访达中显示 · 1:05", "warning"])
    #expect(summary(nil, .failed("没能开始录音")) == ["录音失败", "没能开始录音", "error"])
    #expect(summary(nil, .discarded) == ["已放弃录音", "没有保存", "info"])
    #expect(summary(nil, .noMicrophoneAccess) == ["需要麦克风授权", "到 系统设置 › 麦克风 里打开", "warning"])
    // 第 6 批：录系统声音走录屏管线，开录报授权问题是屏幕录制
    #expect(summary(nil, .denied) == ["需要「屏幕录制」授权", "录系统声音要用", "warning"])
    // 音轨没能导出成 m4a：存的是 mp4，正常停也是警告（卡片上有文件，省掉文件名）
    let mp4 = URL(filePath: "/tmp/录音 2026-09-30 10.00.00.mp4")
    #expect(summary(mp4, .user) == ["已保存录音", "没能转成 m4a，存的是 mp4 · 1:05", "warning"])
    #expect(summary(mp4, .locked) == ["已保存已录的部分", "锁屏时已自动停止 · 没能转成 m4a，存的是 mp4 · 1:05", "warning"])
    #expect(summary(nil, .cancelled) == [])

    let suite = "kitty-test-audio-recover-\(UUID().uuidString)"
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { defaults.removePersistentDomain(forName: suite) }
    let folder = FileManager.default.temporaryDirectory.appending(path: "kitty-audio-\(UUID())")
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: folder) }
    let broken = folder.appending(path: "录音 \(UUID()).m4a")
    try Data().write(to: broken)
    defaults.set(broken.path, forKey: Prefs.audioRecordingInProgress)
    // 录屏的键上没东西：录屏那一次不管它
    #expect(await ScreenRecorder.recover(into: folder, defaults: defaults) == nil)
    let found = try #require(
      await ScreenRecorder.recover(into: folder, defaults: defaults, medium: .audio))
    #expect(found.title == "上次录音没有正常结束，文件打不开")
    #expect(defaults.string(forKey: Prefs.audioRecordingInProgress) == nil)
    let start = Date(timeIntervalSinceNow: -86_400)
    try FileManager.default.setAttributes([.creationDate: start], ofItemAtPath: broken.path)
    #expect(
      ScreenRecorder.savedURL(for: broken, in: folder, medium: .audio)
        == ScreenshotOutput.availableURL(in: folder, date: start, prefix: "录音", ext: "m4a"))
    #expect(
      ScreenRecorder.workFile(for: folder, medium: .audio).lastPathComponent.hasPrefix("录音 "))
  }

  /// 授权（注入，不真弹框、不真录音）：拒绝过 = 不录、岛「需要麦克风授权」、收尾时打开系统设置（microphoneDenied）；
  /// 没问过、刚点了不允许 = 不录、不打开系统设置；等授权框时再按了一次（stop）= 框返回后当取消、不出岛。都不留文件和「进行中」记录
  @Test func permissionOutcomes() async throws {
    let suite = "kitty-test-audio-\(UUID().uuidString)"
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { defaults.removePersistentDomain(forName: suite) }
    let folder = FileManager.default.temporaryDirectory.appending(path: "kitty-audio-\(UUID())")
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: folder) }

    func run(
      _ status: AVAuthorizationStatus, answer: Bool = false, stopsWhileAsking: Bool = false
    ) async throws -> ScreenRecorder.Result {
      var finished: ScreenRecorder.Result?
      let recorder = AudioRecorder(directory: folder, defaults: defaults) { finished = $0 }
      var pending: CheckedContinuation<Bool, Never>?
      recorder.microphoneStatus = { status }
      recorder.requestMicrophone = { await withCheckedContinuation { pending = $0 } }
      recorder.start()
      #expect(defaults.string(forKey: Prefs.audioRecordingInProgress) != nil)
      if status == .notDetermined {
        for _ in 0..<100 where pending == nil { try await Task.sleep(for: .milliseconds(10)) }
        if stopsWhileAsking { recorder.stop() }
        try #require(pending).resume(returning: answer)
      }
      for _ in 0..<100 where finished == nil { try await Task.sleep(for: .milliseconds(10)) }
      let result = try #require(finished, "没收尾")
      #expect(result.file == nil && result.duration == .zero && result.poster == nil)
      #expect(defaults.string(forKey: Prefs.audioRecordingInProgress) == nil)
      return result
    }

    let denied = try await run(.denied)
    #expect(denied.reason == .noMicrophoneAccess && denied.microphoneDenied)
    let restricted = try await run(.restricted)
    #expect(restricted.reason == .noMicrophoneAccess && restricted.microphoneDenied)
    let refused = try await run(.notDetermined, answer: false)
    #expect(refused.reason == .noMicrophoneAccess && !refused.microphoneDenied)
    let cancelled = try await run(.notDetermined, answer: true, stopsWhileAsking: true)
    #expect(cancelled.reason == .cancelled)
    #expect(ScreenRecorder.summary(cancelled, folder: "桌面", medium: .audio) == nil)
    #expect(try FileManager.default.contentsOfDirectory(atPath: folder.path).isEmpty)
  }

  /// 一块样本的电平（第 6 批，录屏管线的样本没有 metering）：dBFS 均方根，同 averagePower 的口径；空的、全 0 是 −120
  @Test func powerOfSamples() {
    #expect(AudioRecorder.power([]) == -120)
    #expect(AudioRecorder.power([Float](repeating: 0, count: 1024)) == -120)
    #expect(AudioRecorder.power([1, -1, 1, -1]) == 0)
    #expect(abs(AudioRecorder.power([Float](repeating: 0.5, count: 512)) - -6.02) < 0.01)
    // 满幅正弦的均方根是 1/√2，约 −3 dB；0.001 的底噪 −60 dB
    let sine = (0..<4800).map { Float(sin(Double($0) * 2 * .pi * 440 / 48_000)) }
    #expect(abs(AudioRecorder.power(sine) - -3.01) < 0.02)
    #expect(abs(AudioRecorder.power([Float](repeating: 0.001, count: 64)) - -60) < 0.01)
  }

  /// 「两者」：画两路里最响的，「没听到声音」只看麦克风那一路（系统声音响、麦克风数字静音也要提示）
  @Test func silenceListensToMicrophoneOnly() {
    var both = AudioRecorder.Levels()
    for _ in 0..<100 { both.add(-10, listening: -120) }
    #expect(both.recent.last == -10 && !both.heard)
    #expect(AudioRecorder.showsSilence(heard: both.heard, recorded: .seconds(5)))
    both.add(-10, listening: -51)  // 麦克风的安静房间底噪
    #expect(both.heard)
  }

  /// 来源（设置 › 录制「录音」）：默认麦克风（注册域，不落盘），临时偏好域里存什么读什么，认不出的按麦克风
  @Test func sourceFromDefaults() throws {
    Prefs.registerDefaults()
    let registered = UserDefaults.standard.volatileDomain(forName: UserDefaults.registrationDomain)
    #expect(registered[Prefs.audioRecordSource] as? String == "microphone")
    let suite = "kitty-test-source-\(UUID().uuidString)"
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { defaults.removePersistentDomain(forName: suite) }
    #expect(AudioRecorder.Source(defaults) == .microphone)
    for source in [AudioRecorder.Source.system, .both, .microphone] {
      defaults.set(source.rawValue, forKey: Prefs.audioRecordSource)
      #expect(AudioRecorder.Source(defaults) == source)
      #expect(
        AudioRecorder(directory: FileManager.default.temporaryDirectory, defaults: defaults) { _ in
        }.source == source)
    }
    defaults.set("speaker", forKey: Prefs.audioRecordSource)
    #expect(AudioRecorder.Source(defaults) == .microphone)
  }

  /// 待录控制条上的两个来源开关（手测反馈第 3 批）：至少留一个——关掉唯一开着的那个时自动把另一个打开
  @Test func sourceTogglesKeepOneOn() {
    typealias Source = AudioRecorder.Source
    #expect(Source.microphone.recordsMicrophone && !Source.microphone.recordsSystem)
    #expect(Source.system.recordsSystem && !Source.system.recordsMicrophone)
    #expect(Source.both.recordsSystem && Source.both.recordsMicrophone)
    // 打开另一个
    #expect(Source.microphone.toggling(system: true) == .both)
    #expect(Source.system.toggling(system: false) == .both)
    // 两个都开着时关一个
    #expect(Source.both.toggling(system: true) == .microphone)
    #expect(Source.both.toggling(system: false) == .system)
    // 关掉唯一开着的那个：另一个自动打开
    #expect(Source.microphone.toggling(system: false) == .system)
    #expect(Source.system.toggling(system: true) == .microphone)
    for source in [Source.microphone, .system, .both] {
      for system in [true, false] {
        let next = source.toggling(system: system)
        #expect(next.recordsSystem || next.recordsMicrophone)
        #expect(next != source)
      }
    }
  }

  /// 「按快捷键后立即开始录音」默认关（注册域，不落盘）；待录的控制条出来时旁白说怎么开始（设了快捷键才提再按一次）
  @Test func startsImmediatelyDefaultsOffAndReadyAnnounces() {
    Prefs.registerDefaults()
    let registered = UserDefaults.standard.volatileDomain(forName: UserDefaults.registrationDomain)
    #expect(registered[Prefs.audioRecordStartsImmediately] as? Bool == false)
    #expect(AudioRecorder.readyAnnouncement(key: "⌃⌥V") == "录音控制条已打开，再按一次 ⌃⌥V 或点「开始录音」开始")
    #expect(AudioRecorder.readyAnnouncement(key: nil) == "录音控制条已打开，点「开始录音」开始")
  }

  /// 待录阶段（手测反馈第 3 批；不出窗口、不真录，授权是注入的）：还没开始就 stop() = 按取消收尾（下一轮回调，不写「进行中」
  /// 记录、不留文件），之后 start() 不再开始；close() 当场收掉、不回调；真正开始那一刻才读来源、才问 allowsStart，不允许
  /// 同样按取消收尾、不问麦克风授权；允许了才算开始（isStarted）
  @Test func readyPhaseCancelsWithoutTraces() async throws {
    let suite = "kitty-test-audio-ready-\(UUID().uuidString)"
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { defaults.removePersistentDomain(forName: suite) }
    let folder = FileManager.default.temporaryDirectory.appending(path: "kitty-audio-\(UUID())")
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: folder) }
    var results: [ScreenRecorder.Result] = []
    var asked = 0
    func make() -> AudioRecorder {
      let recorder = AudioRecorder(directory: folder, defaults: defaults) { results.append($0) }
      recorder.microphoneStatus = {
        asked += 1
        return .denied
      }
      return recorder
    }
    func settle() async throws {
      for _ in 0..<100 where results.isEmpty { try await Task.sleep(for: .milliseconds(10)) }
    }

    // 没开始就停：取消，回调在下一轮；之后再 start() 不开始
    let stopped = make()
    #expect(!stopped.isStarted)
    stopped.stop()
    #expect(results.isEmpty)
    stopped.start()
    try await settle()
    #expect(results.map(\.reason) == [.cancelled] && results[0].file == nil && !stopped.isStarted)
    #expect(ScreenRecorder.summary(results[0], folder: "桌面", medium: .audio) == nil)

    // close()：当场收掉，不回调
    results = []
    let closed = make()
    closed.close()
    closed.start()
    try await Task.sleep(for: .milliseconds(50))
    #expect(results.isEmpty && !closed.isStarted)

    // 开始那一刻才读来源、才问能不能开始；不允许 = 取消（不问麦克风授权）
    var offered: [AudioRecorder.Source] = []
    let refused = make()
    refused.allowsStart = {
      offered.append($0)
      return false
    }
    defaults.set(AudioRecorder.Source.system.rawValue, forKey: Prefs.audioRecordSource)
    #expect(refused.source == .microphone)  // 建会话时偏好里的值
    refused.start()
    #expect(offered == [.system] && refused.source == .system && !refused.isStarted)
    try await settle()
    #expect(results.map(\.reason) == [.cancelled])
    #expect(asked == 0)
    #expect(defaults.string(forKey: Prefs.audioRecordingInProgress) == nil)

    // 允许：开始了（这里麦克风授权是「拒绝过」，按原来的路径收尾）；开始之后 close() 不管用、start() 不重来
    results = []
    defaults.set(AudioRecorder.Source.microphone.rawValue, forKey: Prefs.audioRecordSource)
    let allowed = make()
    allowed.allowsStart = {
      offered.append($0)
      return true
    }
    allowed.start()
    #expect(allowed.isStarted && offered == [.system, .microphone])
    allowed.close()
    allowed.start()
    try await settle()
    #expect(results.map(\.reason) == [.noMicrophoneAccess] && results[0].microphoneDenied)
    #expect(asked == 1 && offered.count == 2)
    #expect(defaults.string(forKey: Prefs.audioRecordingInProgress) == nil)
    #expect(try FileManager.default.contentsOfDirectory(atPath: folder.path).isEmpty)
  }

  /// 待录条的临时 Esc（第五轮体检 A3 评审 3）：前台换到别的 App（不是打开时那个、也不是本 App）就注销
  @Test func readyEscapeDropsWhenAnotherAppComesForward() {
    #expect(AudioRecorder.dropsEscape(activated: 300, front: 200, own: 100))
    #expect(!AudioRecorder.dropsEscape(activated: 200, front: 200, own: 100))
    #expect(!AudioRecorder.dropsEscape(activated: 100, front: 200, own: 100))
    #expect(AudioRecorder.dropsEscape(activated: 300, front: nil, own: 100))
  }

  /// 临时 Esc 叠成一摞（第七轮体检 E14）：延时截图倒数中开了录音条，Esc 先给录音条；倒数结束只拿掉倒数自己那一个，
  /// 录音条的还在。反过来先开录音条再倒数：倒数在上面先收，数完回到录音条。拿掉不在摞里的（早拿掉过的）什么都不动
  @MainActor @Test func escapeStackOnlyDropsItsOwn() {
    var pressed: [String] = []
    var stack = HotKeyCenter.EscapeStack()
    let countdown = stack.push(toWindows: false) { pressed.append("倒数") }
    let audio = stack.push(toWindows: true) { pressed.append("录音条") }
    stack.top?.handler()
    stack.remove(countdown)
    stack.top?.handler()
    #expect(pressed == ["录音条", "录音条"])
    #expect(stack.top?.toWindows == true)
    stack.remove(countdown)
    stack.remove(audio)
    #expect(stack.top == nil)

    let again = stack.push(toWindows: true) { pressed.append("录音条") }
    let later = stack.push(toWindows: false) { pressed.append("倒数") }
    #expect(again != later && again != audio)
    stack.top?.handler()
    stack.remove(later)
    stack.top?.handler()
    #expect(pressed.suffix(2) == ["倒数", "录音条"])
  }

  /// 音轨导出（第 6 批）：读不出音轨（坏文件）返回 nil、mp4 原样留着；闪退恢复遇到打不开的 mp4 照旧留在原地说路径。
  /// 存盘名的扩展名跟着文件走（没能导出时是「录音 ….mp4」）
  @Test func extractAudioKeepsBrokenMP4() async throws {
    let folder = FileManager.default.temporaryDirectory.appending(path: "kitty-audio-\(UUID())")
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: folder) }
    let broken = folder.appending(path: "录音 \(UUID()).mp4")
    try Data("not a movie".utf8).write(to: broken)
    #expect(await ScreenRecorder.extractAudio(from: [broken]) == nil)
    #expect(FileManager.default.fileExists(atPath: broken.path))
    #expect(
      !FileManager.default.fileExists(
        atPath: broken.deletingPathExtension().appendingPathExtension("m4a").path))
    #expect(ScreenRecorder.savedURL(for: broken, in: folder, medium: .audio).pathExtension == "mp4")

    let suite = "kitty-test-audio-mp4-\(UUID().uuidString)"
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { defaults.removePersistentDomain(forName: suite) }
    defaults.set(broken.path, forKey: Prefs.audioRecordingInProgress)
    let found = try #require(
      await ScreenRecorder.recover(into: folder, defaults: defaults, medium: .audio))
    #expect(found.title == "上次录音没有正常结束，文件打不开")
    #expect(FileManager.default.fileExists(atPath: broken.path))
  }

  /// 「两者」（录屏管线只录声音）：麦克风授权没问过时开录前问（没有遮罩）；等框时再按一次 = 取消（不开流、不出岛、不留文件和
  /// 「进行中」记录），点了不允许的来源弹回「系统声音」、不碰录制条的麦克风开关。授权状态和系统框都是注入的
  @Test func bothStopWhileAskingCancels() async throws {
    let suite = "kitty-test-audio-both-\(UUID().uuidString)"
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { defaults.removePersistentDomain(forName: suite) }
    defaults.set(AudioRecorder.Source.both.rawValue, forKey: Prefs.audioRecordSource)
    let folder = FileManager.default.temporaryDirectory.appending(path: "kitty-audio-\(UUID())")
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: folder) }
    var finished: ScreenRecorder.Result?
    let recorder = AudioRecorder(directory: folder, defaults: defaults) { finished = $0 }
    #expect(recorder.source == .both)
    var answer: CheckedContinuation<Bool, Never>?
    recorder.microphoneStatus = { .notDetermined }
    recorder.requestMicrophone = { await withCheckedContinuation { answer = $0 } }
    recorder.start()
    // 进行中的是录屏管线写的 mp4，记在录音的键上
    let working = try #require(defaults.string(forKey: Prefs.audioRecordingInProgress))
    #expect(working.hasSuffix(".mp4"))
    for _ in 0..<100 where answer == nil { try await Task.sleep(for: .milliseconds(10)) }
    recorder.stop()
    try #require(answer).resume(returning: false)
    for _ in 0..<100 where finished == nil { try await Task.sleep(for: .milliseconds(10)) }
    let result = try #require(finished, "没收尾")
    #expect(result.reason == .cancelled && result.file == nil && result.poster == nil)
    #expect(ScreenRecorder.summary(result, folder: "桌面", medium: .audio) == nil)
    #expect(defaults.string(forKey: Prefs.audioRecordingInProgress) == nil)
    #expect(AudioRecorder.Source(defaults) == .system)
    // 只看这个临时域自己存的（别的测试调过 Prefs.registerDefaults 的话注册域里有默认值）
    #expect(defaults.persistentDomain(forName: suite)?[Prefs.screenRecordMicrophone] == nil)
    #expect(!FileManager.default.fileExists(atPath: working))
    #expect(try FileManager.default.contentsOfDirectory(atPath: folder.path).isEmpty)
  }

  /// 用哪个麦克风（第七轮体检 N8，录屏录音共用）：选的那个接着就用它；没选是系统默认的输入；选的不在了退回系统默认的、标出来
  /// （开录时岛上说一声）；一个输入都没有时没得用（录音按「找不到麦克风」收尾）
  @Test func microphoneChoiceFallsBackToSystemDefault() {
    let connected = ["built-in", "usb"]
    let chosen = ScreenRecorder.microphone(
      chosen: "usb", connected: connected, systemDefault: "built-in")
    #expect(chosen.id == "usb" && !chosen.missing)
    let following = ScreenRecorder.microphone(
      chosen: nil, connected: connected, systemDefault: "built-in")
    #expect(following.id == "built-in" && !following.missing)
    let gone = ScreenRecorder.microphone(
      chosen: "gone", connected: connected, systemDefault: "built-in")
    #expect(gone.id == "built-in" && gone.missing)
    let none = ScreenRecorder.microphone(chosen: "gone", connected: [], systemDefault: nil)
    #expect(none.id == nil && none.missing)
    let nothing = ScreenRecorder.microphone(chosen: nil, connected: [], systemDefault: nil)
    #expect(nothing.id == nil && !nothing.missing)
  }

  /// 只录麦克风的电平（N8：录制连接上各声道的 averagePowerLevel）：取最响的一个声道；没有声道、不是有限数、比 −120 还低的
  /// 都算 −120（同 AudioRecorder.power 的底）
  @Test func capturePowerTakesLoudestChannel() {
    #expect(MicrophoneCapture.loudest([]) == -120)
    #expect(MicrophoneCapture.loudest([-40, -12.5]) == -12.5)
    #expect(MicrophoneCapture.loudest([-.infinity, .nan]) == -120)
    #expect(MicrophoneCapture.loudest([-200, .nan, -60]) == -60)
    #expect(MicrophoneCapture.loudest([-200]) == -120)
  }

  /// 新录法的两种输出收得下设置（不开麦克风、不建会话，只建输出对象设 audioSettings——设不进去当场抛 ObjC 异常）：文件输出
  /// 照旧 AAC、48 kHz、单声道、128 kbps；边录边转那一路要 Float32 交错的线性 PCM（LiveAudio.chunk 只认它）。
  /// 两种输出的 audioSettings 读回来都不是交进去的那份（2026-12-09 本机 macOS 27 实测：文件输出是 nil，数据输出只剩
  /// AVFormatIDKey，设之前、加进会话之后都一样），所以只查设了不抛、查交给它们的那两份；真录出来是不是这个格式、
  /// 边录边转拿不拿得到 Float32 看手测（HANDTEST 第七轮体检第 7 批 99、104）
  @Test func captureOutputsTakeTheSettings() throws {
    let file = AVCaptureAudioFileOutput()
    file.audioSettings = AudioRecorder.settings
    let written = AudioRecorder.settings
    #expect((written[AVFormatIDKey] as? NSNumber)?.uint32Value == kAudioFormatMPEG4AAC)
    #expect((written[AVSampleRateKey] as? NSNumber)?.intValue == 48_000)
    #expect((written[AVNumberOfChannelsKey] as? NSNumber)?.intValue == 1)
    #expect(AVCaptureAudioFileOutput.availableOutputFileTypes().contains(.m4a))
    let data = AVCaptureAudioDataOutput()
    data.audioSettings = MicrophoneCapture.listenSettings
    let listen = MicrophoneCapture.listenSettings
    #expect((listen[AVFormatIDKey] as? NSNumber)?.uint32Value == kAudioFormatLinearPCM)
    #expect((listen[AVLinearPCMIsFloatKey] as? NSNumber)?.boolValue == true)
    #expect((listen[AVLinearPCMBitDepthKey] as? NSNumber)?.intValue == 32)
    #expect((listen[AVLinearPCMIsNonInterleaved] as? NSNumber)?.boolValue == false)
  }
}
