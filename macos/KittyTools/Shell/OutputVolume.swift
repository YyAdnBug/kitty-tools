// 系统输出音量（刘海岛播放卡片上的音量滑杆，2026-11-13 以 Alcove 为准的那一轮 B3）：默认输出设备的音量读写、它是哪类
// 设备（卡片右上角那个图标）。公开的 CoreAudio，不要授权、不拦按键——按音量键照旧是系统自己的提示。
// 不挂监听：只在滑杆开着时每秒读一次（跟上音量键），平时一行都不跑。调不了音量的设备（有的显示器、HDMI）读不到，
// 卡片上就不出那个图标。
// 音量键换成刘海岛上的提示时（MediaKeys，2026-11-14）也用它，而且是在拦截的那条线程上调：所以整个类型 nonisolated
// （只是几个 CoreAudio 的 C 调用，哪条线程都能调），另有静音的读写。
// ponytail: 静音着时拖卡片上的滑杆不解除静音（音量变了、还是没声）；按音量 + 键会解除（同系统）
// 文件末尾另有「别的 App 有没有在用麦克风」（InputDevice / InputWatch，第七轮体检 N6：正在开会）：只读 CoreAudio 进程对象的
// 属性，用得上时挂进程列表和各进程「开没开输入」的属性监听（主队列）——输出音量那一半照旧不挂监听。

import AudioToolbox
import CoreAudio

nonisolated enum OutputVolume {
  /// 现在的音量 0…1；没有输出设备、这个设备调不了音量是 nil
  static func read() -> Double? {
    guard let device = device() else { return nil }
    var address = volumeAddress
    guard AudioObjectHasProperty(device, &address) else { return nil }
    var level = Float32(0)
    var size = UInt32(MemoryLayout<Float32>.size)
    guard AudioObjectGetPropertyData(device, &address, 0, nil, &size, &level) == noErr,
      level.isFinite
    else { return nil }
    return Double(min(max(level, 0), 1))
  }

  /// 设音量（夹进 0…1）；这个设备不让设就什么都不做。返回写进去了没有（设备正在切换时会失败）
  @discardableResult static func set(_ value: Double) -> Bool {
    guard value.isFinite, let device = device() else { return false }
    var address = volumeAddress
    var settable = DarwinBoolean(false)
    guard AudioObjectIsPropertySettable(device, &address, &settable) == noErr, settable.boolValue
    else { return false }
    var level = Float32(min(max(value, 0), 1))
    return AudioObjectSetPropertyData(
      device, &address, 0, nil, UInt32(MemoryLayout<Float32>.size), &level) == noErr
  }

  /// 这个设备的音量设不设得了（设不了的——有的显示器、HDMI——音量键照旧交给系统）
  static var isSettable: Bool {
    guard let device = device() else { return false }
    var address = volumeAddress
    var settable = DarwinBoolean(false)
    return AudioObjectIsPropertySettable(device, &address, &settable) == noErr && settable.boolValue
  }

  /// 静音着没有；这个设备没有静音这一样是 nil
  static var isMuted: Bool? {
    guard let device = device() else { return nil }
    var address = muteAddress
    guard AudioObjectHasProperty(device, &address) else { return nil }
    var muted = UInt32(0)
    var size = UInt32(MemoryLayout<UInt32>.size)
    return AudioObjectGetPropertyData(device, &address, 0, nil, &size, &muted) == noErr
      ? muted != 0 : nil
  }

  /// 返回写进去了没有
  @discardableResult static func setMuted(_ muted: Bool) -> Bool {
    guard let device = device() else { return false }
    var address = muteAddress
    var value = UInt32(muted ? 1 : 0)
    return AudioObjectSetPropertyData(
      device, &address, 0, nil, UInt32(MemoryLayout<UInt32>.size), &value) == noErr
  }

  private static var muteAddress: AudioObjectPropertyAddress {
    AudioObjectPropertyAddress(
      mSelector: kAudioDevicePropertyMute, mScope: kAudioDevicePropertyScopeOutput,
      mElement: kAudioObjectPropertyElementMain)
  }

  /// 现在这个输出设备的图标
  static func symbol() -> String { symbol(transport: device().flatMap(transport(of:))) }

  /// 设备怎么连的 → 图标（纯函数）：蓝牙是耳机，隔空播放、显示器（HDMI / DisplayPort / 雷雳）、USB 各一个，
  /// 其余（内建的、认不出的）是扬声器
  static func symbol(transport: UInt32?) -> String {
    switch transport {
    case kAudioDeviceTransportTypeBluetooth, kAudioDeviceTransportTypeBluetoothLE: "headphones"
    case kAudioDeviceTransportTypeAirPlay: "airplayaudio"
    case kAudioDeviceTransportTypeHDMI, kAudioDeviceTransportTypeDisplayPort,
      kAudioDeviceTransportTypeThunderbolt:
      "display"
    case kAudioDeviceTransportTypeUSB: "hifispeaker.fill"
    default: "speaker.wave.2.fill"
    }
  }

  /// 「虚拟主音量」：系统音量条调的就是它（有的设备只有左右声道各一个音量，它替你合成一个）
  private static var volumeAddress: AudioObjectPropertyAddress {
    AudioObjectPropertyAddress(
      mSelector: kAudioHardwareServiceDeviceProperty_VirtualMainVolume,
      mScope: kAudioDevicePropertyScopeOutput, mElement: kAudioObjectPropertyElementMain)
  }

  private static func device() -> AudioObjectID? {
    var address = AudioObjectPropertyAddress(
      mSelector: kAudioHardwarePropertyDefaultOutputDevice,
      mScope: kAudioObjectPropertyScopeGlobal, mElement: kAudioObjectPropertyElementMain)
    var device = AudioObjectID(0)
    var size = UInt32(MemoryLayout<AudioObjectID>.size)
    let status = AudioObjectGetPropertyData(
      AudioObjectID(kAudioObjectSystemObject), &address, 0, nil, &size, &device)
    return status == noErr && device != kAudioObjectUnknown ? device : nil
  }

  private static func transport(of device: AudioObjectID) -> UInt32? {
    var address = AudioObjectPropertyAddress(
      mSelector: kAudioDevicePropertyTransportType, mScope: kAudioObjectPropertyScopeGlobal,
      mElement: kAudioObjectPropertyElementMain)
    var transport = UInt32(0)
    var size = UInt32(MemoryLayout<UInt32>.size)
    return AudioObjectGetPropertyData(device, &address, 0, nil, &size, &transport) == noErr
      ? transport : nil
  }
}

// MARK: 别的 App 有没有在用麦克风（第七轮体检 N6「正在开会」）

/// 此刻有没有别的进程在用音频输入（开会、通话）：macOS 14 起的 CoreAudio 进程对象——系统对象的
/// kAudioHardwarePropertyProcessObjectList 列出连着音频的进程，每个看 kAudioProcessPropertyIsRunningInput（它开着输入没有）、
/// PID、BundleID。只读属性：不开麦克风、不读声音、不要授权。按进程看而不是按设备看（第七轮体检 N6 评审）：USB 耳麦、扩展坞、
/// 显示器这类输入输出合一的设备放音乐时设备也在跑，会议 App 用的不是默认麦克风时设备那条又漏掉。
nonisolated enum InputDevice {
  /// 一直开着输入、却不是在开会的系统进程（按 bundle id）：
  /// - com.apple.CoreSpeech：「嘿 Siri」打开时一直开着输入（2026-12-08 评审在本机实测）；
  /// - com.apple.accessibility.heard：辅助功能「声音识别」打开时一直在听（没实测，按它的用途排除）；
  /// - com.apple.replayd：系统录屏服务（没实测：本 App 用 ScreenCaptureKit 录屏开着麦克风时，开输入的可能是它而不是本 App）。
  /// 没有 bundle id 的进程（systemstats、PerfPowerServices 这类守护进程）也不算：开会的都是 App。2026-12-08 本机没开会时
  /// 31 个进程对象全是 0。ponytail: 别的常驻听写 / 语音控制工具开着输入会被当成一直在开会；碰到了往这里加
  static let ignored: Set<String> = [
    "com.apple.CoreSpeech", "com.apple.accessibility.heard", "com.apple.replayd",
  ]

  /// 一个开着输入的进程
  struct User: Equatable, Sendable {
    var pid: pid_t
    var bundleID: String
  }

  /// 算不算有别人在用（纯函数）：去掉本 App 自己（ownPID：录屏、录音、边录边转那是自己在用）和上面那几个。
  /// 没有 bundle id 的进程照算：FaceTime 这类系统通话开麦克风的可能是系统守护进程（没实测；本机平时没有任何进程开着输入，
  /// 没有理由一律排除它们）
  static func othersUsing(_ users: [User], ownPID: pid_t) -> Bool {
    users.contains { $0.pid != ownPID && !ignored.contains($0.bundleID) }
  }

  /// 此刻开着输入的进程
  static func users() -> [User] {
    processes().compactMap { process in
      guard uint32(process, kAudioProcessPropertyIsRunningInput) == 1 else { return nil }
      var pid = pid_t(0)
      var size = UInt32(MemoryLayout<pid_t>.size)
      var address = propertyAddress(kAudioProcessPropertyPID)
      guard AudioObjectGetPropertyData(process, &address, 0, nil, &size, &pid) == noErr else {
        return nil
      }
      return User(pid: pid, bundleID: string(process, kAudioProcessPropertyBundleID) ?? "")
    }
  }

  /// 连着音频的进程对象
  static func processes() -> [AudioObjectID] {
    var address = processListAddress
    let system = AudioObjectID(kAudioObjectSystemObject)
    var size = UInt32(0)
    guard AudioObjectGetPropertyDataSize(system, &address, 0, nil, &size) == noErr, size > 0 else {
      return []
    }
    var list = [AudioObjectID](
      repeating: 0, count: Int(size) / MemoryLayout<AudioObjectID>.size)
    guard AudioObjectGetPropertyData(system, &address, 0, nil, &size, &list) == noErr else {
      return []
    }
    return Array(list.prefix(Int(size) / MemoryLayout<AudioObjectID>.size))
  }

  static var processListAddress: AudioObjectPropertyAddress {
    propertyAddress(kAudioHardwarePropertyProcessObjectList)
  }

  static var runningInputAddress: AudioObjectPropertyAddress {
    propertyAddress(kAudioProcessPropertyIsRunningInput)
  }

  private static func propertyAddress(_ selector: AudioObjectPropertySelector)
    -> AudioObjectPropertyAddress
  {
    AudioObjectPropertyAddress(
      mSelector: selector, mScope: kAudioObjectPropertyScopeGlobal,
      mElement: kAudioObjectPropertyElementMain)
  }

  private static func uint32(_ object: AudioObjectID, _ selector: AudioObjectPropertySelector)
    -> UInt32?
  {
    var address = propertyAddress(selector)
    var value = UInt32(0)
    var size = UInt32(MemoryLayout<UInt32>.size)
    return AudioObjectGetPropertyData(object, &address, 0, nil, &size, &value) == noErr
      ? value : nil
  }

  private static func string(_ object: AudioObjectID, _ selector: AudioObjectPropertySelector)
    -> String?
  {
    var address = propertyAddress(selector)
    var value: Unmanaged<CFString>?
    var size = UInt32(MemoryLayout<Unmanaged<CFString>?>.size)
    guard AudioObjectGetPropertyData(object, &address, 0, nil, &size, &value) == noErr,
      let value
    else { return nil }
    return value.takeRetainedValue() as String
  }
}

/// 盯着「有没有进程开着输入」（ReminderFocus 起停，用得上时才建）：系统对象的进程列表变了、列表里哪个进程开 / 关了输入，都回调。
/// 监听都投在主队列（回调就在主线程，同 SystemNotices 的默认输出设备）；进程列表一变，旧的那些进程上的监听摘干净、按新列表
/// 重挂（同一个 block 挂在每个进程上）。空闲时 0 CPU，不轮询。用完要 stop()
@MainActor final class InputWatch {
  private let changed: () -> Void
  private var listListener: AudioObjectPropertyListenerBlock?
  private var processListener: AudioObjectPropertyListenerBlock?
  /// processListener 现在挂在哪几个进程对象上
  private var watched: [AudioObjectID] = []

  init(changed: @escaping () -> Void) {
    self.changed = changed
    processListener = { [weak self] _, _ in
      // 投在主队列上：回调就在主线程
      MainActor.assumeIsolated { self?.changed() }
    }
    let listener: AudioObjectPropertyListenerBlock = { [weak self] _, _ in
      MainActor.assumeIsolated {
        self?.follow()
        self?.changed()
      }
    }
    var address = InputDevice.processListAddress
    if AudioObjectAddPropertyListenerBlock(
      AudioObjectID(kAudioObjectSystemObject), &address, .main, listener) == noErr
    {
      listListener = listener
    }
    follow()
  }

  func stop() {
    if let listListener {
      var address = InputDevice.processListAddress
      AudioObjectRemovePropertyListenerBlock(
        AudioObjectID(kAudioObjectSystemObject), &address, .main, listListener)
    }
    listListener = nil
    detach()
    processListener = nil
  }

  /// 按现在的进程列表重挂
  private func follow() {
    detach()
    guard let processListener else { return }
    for process in InputDevice.processes() {
      var address = InputDevice.runningInputAddress
      if AudioObjectAddPropertyListenerBlock(process, &address, .main, processListener) == noErr {
        watched.append(process)
      }
    }
  }

  private func detach() {
    if let processListener {
      for process in watched {
        var address = InputDevice.runningInputAddress
        AudioObjectRemovePropertyListenerBlock(process, &address, .main, processListener)
      }
    }
    watched = []
  }
}
