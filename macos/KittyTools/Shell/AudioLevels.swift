// 刘海岛跳动条听声音的那一头（2026-12-30，用户「音乐波形默认就开启，之前的动画就不要了」；设置 › 刘海岛 › 正在播放，默认开）。
// 用系统的 process tap（macOS 14.2 起的公开接口）只听正在放歌的那个 App，算出五根条的高低（AudioBands.swift）就扔：不存、不发、不进日志。
//
// 什么时候听：正在放（NowPlaying 给 source）、屏上真有条在画（IslandBarsView 自己登记；锁屏、熄屏、减弱动态效果、全屏藏着时没有）。
// 缺一样就停：**听着的时候系统在屏幕角上一直挂着录音标记**，去不掉，不能白挂着（用户知道，2026-12-30 定的默认开）。
//
// 踩过的、别家踩过的：
// - 授权框在建 IOProc 那一步弹，用户不点那一步不回来（2026-12-30 实测 3.5 秒）：开、关都不在主线程
// - 没授权时系统不报错，照样每秒回调 94 次、全是零，也没有公开的办法查给没给。放歌的 App 静着音也是这样，所以看这台 Mac 上
//   以前听没听到过（Prefs.islandBarsHeard）：听到过 = 给过授权，静着也接着听，一出声条就跳；从来没有的 5 秒就停手，换歌、暂停再放时
//   再试。这次打开以来一声都没听到的，设置里那一行橙字说明（hearsNothing）
// - 浏览器、Electron 出声的是它们的辅助进程，而且常常放起来才有（boring.notch #1526、Atoll 同样）：按「在这个 App 的包里」认，
//   连着音频的进程一变就重新对一遍
// - 聚合设备刚建好时可能还没就绪，马上开会一声不吭地听不到（Atoll #833）：先等它活着
// - 换了输出设备要重建（Sapphire #259 / #289）；别的让它哑掉的事（采样率变了）不一个个听，听到过又哑了就重建一次
// - 蓝牙耳机上听 Spotify 时，开着 tap 捏一下耳机会变成叫 Siri（Atoll #661，只有 Spotify 这样）：这时不听

import AppKit
import CoreAudio
import Synchronization

@Observable final class AudioLevels {
  static let shared = AudioLevels()

  /// 正在放歌的是谁、第几首（换一首算换了一个：上一首听不到的再试一次）
  nonisolated struct Source: Equatable, Sendable {
    /// 报上来的那个进程（Safari 的是 com.apple.WebKit.GPU）
    var bundleID: String
    /// 它属于哪个 App
    var parentBundleID: String?
    var track: Int

    var app: String { parentBundleID ?? bundleID }
  }

  /// 正在放歌的（NowPlaying 给）；没在放、设置里关着是 nil
  @ObservationIgnored var source: Source? {
    didSet {
      guard source != oldValue else { return }
      gaveUp = nil
      // 静着听了一阵的换歌时重建一份：可能是授权刚给上，在听的那一份还是哑的
      if isQuiet { isStale = true }
      sync()
    }
  }

  /// 听了又听全是零、这次打开 App 以来一声都没听到过：多半是没允许录系统声音
  private(set) var hearsNothing = false

  /// 一拍（条这么久换一次高低，中间由图层动画补）
  static let beat = Duration.milliseconds(50)

  /// 屏上的条（弱引用；看不见的那些不算，见 isOnScreen）
  @ObservationIgnored private let viewers = NSHashTable<IslandBarsView>.weakObjects()
  @ObservationIgnored private var session: Session?
  @ObservationIgnored private var ticking: Task<Void, Never>?
  @ObservationIgnored private var listeners: [AudioPropertyListener] = []
  /// 这几个进程听过了、没声音：同一首歌里不再试
  @ObservationIgnored private var gaveUp: [AudioObjectID]?
  @ObservationIgnored private var hasHeard = false
  /// 在听，可是一直没声音
  @ObservationIgnored private var isQuiet = false
  /// 在听的那一份不能用了（换了输出设备、听着听着哑了）
  @ObservationIgnored private var isStale = false
  @ObservationIgnored private var isSettling = false
  @ObservationIgnored private var needsSync = false
  /// 这一拍的高低；nil = 没在听、还没听到，条摆静止的样子
  @ObservationIgnored private(set) var levels: [CGFloat]?

  /// 放歌的 App 装在哪（单测实机自检换成别的）
  @ObservationIgnored private let bundlePath: (String) -> String?
  @ObservationIgnored private let defaults: UserDefaults

  init(
    defaults: UserDefaults = .standard,
    bundlePath: @escaping (String) -> String? = {
      NSRunningApplication.runningApplications(withBundleIdentifier: $0).first?.bundleURL?
        .path(percentEncoded: false)
    }
  ) {
    self.defaults = defaults
    self.bundlePath = bundlePath
  }

  // MARK: 条

  func setViewer(_ view: IslandBarsView, wants: Bool) {
    guard viewers.contains(view) != wants else { return }
    if wants { viewers.add(view) } else { viewers.remove(view) }
    sync()
  }

  private func show(_ levels: [CGFloat]?) {
    self.levels = levels
    for view in viewers.allObjects { view.show(levels) }
  }

  // MARK: 开和关

  /// 该听的和在听的对一遍（谁变了谁调，可以多调）。开、关都要等，第一次开还会停在授权框上：一次只做一件，做的时候又变了就再对一遍
  func sync() {
    guard source != nil || session != nil || !listeners.isEmpty else { return }
    guard !isSettling else {
      needsSync = true
      return
    }
    isSettling = true
    Task {
      repeat {
        needsSync = false
        await settle()
      } while needsSync
      isSettling = false
    }
  }

  /// 正在放、屏上真有条在画
  private var isWanted: Bool {
    source != nil && viewers.allObjects.contains(where: \.isOnScreen)
  }

  private func settle() async {
    guard let source, isWanted else {
      // 耳朵换成卡片、岛换屏的那一下，旧的条先没了、新的才来：等一秒再关
      try? await Task.sleep(for: .seconds(1))
      // 只看现在该不该听：岛的副本跟着进度一秒叫好几次 sync，看 needsSync 的话一直关不掉、录音标记一直挂着
      guard !isWanted else {
        needsSync = true
        return
      }
      for listener in listeners { listener.stop() }
      listeners = []
      await close()
      return
    }
    listen()
    var targets = await Self.targets(of: source, bundle: bundlePath(source.app))
    if targets == gaveUp || (source.app == "com.spotify.client" && OutputVolume.isBluetooth) {
      targets = []
    }
    guard targets != session?.targets ?? [] || isStale else { return }
    isStale = false
    // 换一份接着听的那一下条停在原处，不先弹回静止的样子
    await close(resting: targets.isEmpty)
    guard !targets.isEmpty else { return }
    guard let opened = await Self.open(targets) else {
      gaveUp = targets
      show(nil)
      return
    }
    session = opened
    tick(opened)
  }

  private func close(resting: Bool = true) async {
    ticking?.cancel()
    ticking = nil
    isQuiet = false
    if resting { show(nil) }
    guard let session else { return }
    self.session = nil
    await Self.close(session)
    Log.island.info("跳动条不听了")
  }

  /// 连着音频的进程变了（浏览器放起来才起出声的那个）、换了输出设备
  private func listen() {
    guard listeners.isEmpty else { return }
    let system = AudioObjectID(kAudioObjectSystemObject)
    listeners = [
      AudioPropertyListener(system, InputDevice.processListAddress) { [weak self] in self?.sync() },
      AudioPropertyListener(system, OutputVolume.defaultDeviceAddress) { [weak self] in
        self?.isStale = true
        self?.gaveUp = nil
        self?.sync()
      },
    ].compactMap(\.self)
  }

  private func tick(_ session: Session) {
    ticking = Task {
      var bars = BarLevels()
      var silence = Silence()
      while true {
        // 静了一阵的慢点看：出声时晚四分之一秒看不出来
        try? await Task.sleep(for: isQuiet ? Self.beat * 5 : Self.beat)
        guard !Task.isCancelled else { return }
        let loudness = session.meter.take()
        let next = silence.step(
          isSilent: loudness.max() <= 1e-6, wasHeard: defaults.bool(forKey: Prefs.islandBarsHeard))
        if silence.beats == 0 {
          isQuiet = false
          if !hasHeard {
            hasHeard = true
            hearsNothing = false
            defaults.set(true, forKey: Prefs.islandBarsHeard)
          }
        }
        // 这次打开以来听到过的：现在的静是真的静，条落到底；还没听到过的摆静止的样子
        if hasHeard { show(bars.step(loudness)) }
        switch next {
        case .listen: continue
        case .wait:
          isQuiet = true
          hearsNothing = !hasHeard
          continue
        case .rebuild: isStale = true
        case .giveUp:
          Log.island.warning("跳动条听了一阵没有声音，先不听了")
          gaveUp = session.targets
          hearsNothing = !hasHeard
        }
        return sync()
      }
    }
  }

  /// 一直全是零时怎么办（纯逻辑）：一份 tap 从开到关用一个，一拍问一次
  nonisolated struct Silence {
    enum Next { case listen, rebuild, wait, giveUp }

    /// 连着这么多拍全是零才算静了（5 秒）
    static let patience = 100

    /// 连着静了几拍
    private(set) var beats = 0
    /// 这一份听到过声音
    private var heard = false

    /// wasHeard：这台 Mac 上以前听到过（给过授权）
    mutating func step(isSilent: Bool, wasHeard: Bool) -> Next {
      guard isSilent else {
        beats = 0
        heard = true
        return .listen
      }
      beats += 1
      guard beats == Self.patience else { return .listen }
      // 听着听着哑了：是真静了还是这一份坏了（采样率变了）分不出来，重建一次；重建了还是静的就等着
      return heard ? .rebuild : wasHeard ? .wait : .giveUp
    }
  }

  // MARK: CoreAudio（都不在主线程；数声音的那一下在系统的声音线程上）

  /// 正在听的一份：tap、装着它的私有聚合设备、回调、数出来的响度
  private nonisolated struct Session: Sendable {
    let targets: [AudioObjectID]
    let tap: AudioObjectID
    let device: AudioObjectID
    let proc: AudioDeviceIOProcID
    let meter: Meter
  }

  private nonisolated final class Meter: Sendable {
    private let bands: Mutex<AudioBands>

    init(sampleRate: Double) { bands = Mutex(AudioBands(sampleRate: sampleRate)) }

    /// 声音线程上：不分配、不等别的（锁只和主线程一拍一次的 take 抢，几纳秒）
    func feed(_ list: UnsafePointer<AudioBufferList>) {
      // 混成了单声道：只有一块
      guard list.pointee.mNumberBuffers > 0, let data = list.pointee.mBuffers.mData else { return }
      let samples = UnsafeBufferPointer(
        start: data.assumingMemoryBound(to: Float.self),
        count: Int(list.pointee.mBuffers.mDataByteSize) / MemoryLayout<Float>.size)
      bands.withLock { $0.feed(samples) }
    }

    func take() -> SIMD8<Float> { bands.withLock { $0.take() } }
  }

  /// ponytail: 授权框开着、用户一直不点时占着协作线程池的一条线程（一共和核数一样多，只有第一次会这样）
  @concurrent private nonisolated static func open(_ targets: [AudioObjectID]) async -> Session? {
    let description = CATapDescription(monoMixdownOfProcesses: targets)
    description.name = "Kitty Tools"
    description.isPrivate = true
    description.muteBehavior = .unmuted
    var tap = AudioObjectID(kAudioObjectUnknown)
    guard AudioHardwareCreateProcessTap(description, &tap) == noErr else { return failed("tap") }

    var format = AudioStreamBasicDescription()
    var size = UInt32(MemoryLayout<AudioStreamBasicDescription>.size)
    var address = property(kAudioTapPropertyFormat)
    var device = AudioObjectID(kAudioObjectUnknown)
    let settings: [String: Any] = [
      kAudioAggregateDeviceNameKey: "Kitty Tools", kAudioAggregateDeviceUIDKey: UUID().uuidString,
      kAudioAggregateDeviceIsPrivateKey: true, kAudioAggregateDeviceTapAutoStartKey: false,
      kAudioAggregateDeviceTapListKey: [[kAudioSubTapUIDKey: description.uuid.uuidString]],
    ]
    guard AudioObjectGetPropertyData(tap, &address, 0, nil, &size, &format) == noErr,
      format.mFormatFlags & kAudioFormatFlagIsFloat != 0, format.mSampleRate > 0,
      AudioHardwareCreateAggregateDevice(settings as CFDictionary, &device) == noErr
    else {
      AudioHardwareDestroyProcessTap(tap)
      return failed("device")
    }
    for _ in 0..<50 where !isAlive(device) { try? await Task.sleep(for: .milliseconds(20)) }

    let meter = Meter(sampleRate: format.mSampleRate)
    var proc: AudioDeviceIOProcID?
    let made = AudioDeviceCreateIOProcIDWithBlock(&proc, device, nil) { _, input, _, _, _ in
      meter.feed(input)
    }
    guard made == noErr, let proc, AudioDeviceStart(device, proc) == noErr else {
      if let proc { AudioDeviceDestroyIOProcID(device, proc) }
      AudioHardwareDestroyAggregateDevice(device)
      AudioHardwareDestroyProcessTap(tap)
      return failed("start")
    }
    Log.island.info("跳动条开始听，\(targets.count) 个进程，\(Int(format.mSampleRate)) Hz")
    return Session(targets: targets, tap: tap, device: device, proc: proc, meter: meter)
  }

  private nonisolated static func failed(_ step: String) -> Session? {
    Log.island.error("跳动条听不了：\(step)")
    return nil
  }

  @concurrent private nonisolated static func close(_ session: Session) async {
    AudioDeviceStop(session.device, session.proc)
    AudioDeviceDestroyIOProcID(session.device, session.proc)
    AudioHardwareDestroyAggregateDevice(session.device)
    AudioHardwareDestroyProcessTap(session.tap)
  }

  private nonisolated static func isAlive(_ device: AudioObjectID) -> Bool {
    var address = property(kAudioDevicePropertyDeviceIsAlive)
    var alive = UInt32(0)
    var size = UInt32(MemoryLayout<UInt32>.size)
    return AudioObjectGetPropertyData(device, &address, 0, nil, &size, &alive) == noErr
      && alive != 0
  }

  private nonisolated static func property(_ selector: AudioObjectPropertySelector)
    -> AudioObjectPropertyAddress
  {
    AudioObjectPropertyAddress(
      mSelector: selector, mScope: kAudioObjectPropertyScopeGlobal,
      mElement: kAudioObjectPropertyElementMain)
  }

  // MARK: 听哪几个进程

  /// 一个连着音频的进程
  nonisolated struct Process: Equatable, Sendable {
    var object: AudioObjectID
    var bundleID: String
    var executable: String
  }

  @concurrent private nonisolated static func targets(of source: Source, bundle: String?) async
    -> [AudioObjectID]
  {
    pick(
      InputDevice.processes().map { object in
        Process(
          object: object, bundleID: InputDevice.bundleID(of: object) ?? "",
          executable: InputDevice.pid(of: object).flatMap(ScrollTap.executablePath(pid:)) ?? "")
      }, source: source, bundle: bundle)
  }

  /// 放歌的那个 App 的几个（纯函数）：报上来的那个进程、App 自己、和住在它包里的辅助进程（浏览器、Electron 出声的是它们）。
  /// ponytail: Safari 和别的用网页视图的 App 出声的都是 com.apple.WebKit.GPU，分不出是谁的，一起听；真碰上混在一起再按上级进程分
  nonisolated static func pick(_ processes: [Process], source: Source, bundle: String?)
    -> [AudioObjectID]
  {
    let inside = bundle.map { $0.hasSuffix("/") ? $0 : $0 + "/" }
    return processes.filter { process in
      process.bundleID == source.bundleID || process.bundleID == source.app
        || inside.map(process.executable.hasPrefix) ?? false
    }.map(\.object).sorted()
  }
}
