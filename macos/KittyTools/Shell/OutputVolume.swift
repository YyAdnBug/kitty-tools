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

  /// 现在这个输出设备的图标：耳机按型号画（AirPods 就是 AirPods），别的照怎么连的
  static func symbol() -> String {
    headphones() ?? symbol(transport: device().flatMap(transport(of:)))
  }

  /// 现在的输出是耳机时它的图标；扬声器、音箱、显示器是 nil。看的是输出流自己报的类型，蓝牙音箱不会认成耳机
  static func headphones() -> String? {
    guard let device = device(), terminal(of: device) == kAudioStreamTerminalTypeHeadphones else {
      return nil
    }
    return Headphones.symbol(
      named: string(of: device, kAudioObjectPropertyName),
      model: string(of: device, kAudioDevicePropertyModelUID))
  }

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

  /// 现在这个输出设备是不是蓝牙的
  static var isBluetooth: Bool {
    switch device().flatMap(transport(of:)) {
    case kAudioDeviceTransportTypeBluetooth, kAudioDeviceTransportTypeBluetoothLE: true
    default: false
    }
  }

  static var defaultDeviceAddress: AudioObjectPropertyAddress {
    AudioObjectPropertyAddress(
      mSelector: kAudioHardwarePropertyDefaultOutputDevice,
      mScope: kAudioObjectPropertyScopeGlobal, mElement: kAudioObjectPropertyElementMain)
  }

  private static func device() -> AudioObjectID? {
    var address = defaultDeviceAddress
    var device = AudioObjectID(0)
    var size = UInt32(MemoryLayout<AudioObjectID>.size)
    let status = AudioObjectGetPropertyData(
      AudioObjectID(kAudioObjectSystemObject), &address, 0, nil, &size, &device)
    return status == noErr && device != kAudioObjectUnknown ? device : nil
  }

  /// 第一条输出流接着什么（耳机、扬声器……）
  private static func terminal(of device: AudioObjectID) -> UInt32? {
    var address = AudioObjectPropertyAddress(
      mSelector: kAudioDevicePropertyStreams, mScope: kAudioDevicePropertyScopeOutput,
      mElement: kAudioObjectPropertyElementMain)
    var stream = AudioObjectID(0)
    var size = UInt32(MemoryLayout<AudioObjectID>.size)
    guard AudioObjectGetPropertyData(device, &address, 0, nil, &size, &stream) == noErr, stream != 0
    else { return nil }
    address = AudioObjectPropertyAddress(
      mSelector: kAudioStreamPropertyTerminalType, mScope: kAudioObjectPropertyScopeGlobal,
      mElement: kAudioObjectPropertyElementMain)
    var type = UInt32(0)
    size = UInt32(MemoryLayout<UInt32>.size)
    return AudioObjectGetPropertyData(stream, &address, 0, nil, &size, &type) == noErr ? type : nil
  }

  /// 设备的一样文字（名字、编号、型号）
  static func string(of device: AudioObjectID, _ selector: AudioObjectPropertySelector) -> String? {
    var address = AudioObjectPropertyAddress(
      mSelector: selector, mScope: kAudioObjectPropertyScopeGlobal,
      mElement: kAudioObjectPropertyElementMain)
    var text: Unmanaged<CFString>?
    var size = UInt32(MemoryLayout<Unmanaged<CFString>?>.size)
    let status = withUnsafeMutablePointer(to: &text) {
      AudioObjectGetPropertyData(device, &address, 0, nil, &size, $0)
    }
    guard status == noErr else { return nil }
    return text?.takeRetainedValue() as String?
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
  /// 开着麦克风、却不是有人在用的系统进程（按 bundle id）：
  /// - com.apple.CoreSpeech：「嘿 Siri」打开时一直开着输入（2026-12-08 评审在本机实测）；
  /// - com.apple.accessibility.heard：辅助功能「声音识别」打开时一直在听（没实测，按它的用途排除）。
  /// 挂在输出上的 AudioTap 不用列在这里，users 就不算（见那里）。2026-12-08 本机没开会时 31 个进程对象全是 0。
  /// ponytail: 别的常驻听写 / 语音控制工具开着输入会被当成一直有人在用；碰到了往这里加
  static let ignored: Set<String> = ["com.apple.CoreSpeech", "com.apple.accessibility.heard"]

  /// 系统录屏服务：**用 ScreenCaptureKit 录屏开着麦克风时，CoreAudio 报开着麦克风的是它**，不是开录的那个 App（2026-12-12 测试宿主
  /// 实测；AVCaptureSession 开麦克风报的是开的进程自己）。别的 App 这样录时它是唯一的迹象
  static let screenCapture = "com.apple.replayd"

  /// 一个开着输入的进程
  struct User: Equatable, Sendable {
    var pid: pid_t
    var bundleID: String
  }

  /// 别人开着的那几个（纯函数）：去掉本 App 自己（ownPID：录音、边录边转那是自己在用）和 ignored 里的；countsScreenCapture
  /// 是 false 时 replayd 也去掉（本 App 正在用 ScreenCaptureKit 录屏、录音时，它开着的麦克风是本 App 的）。
  /// 没有 bundle id 的进程照算：FaceTime 这类系统通话开麦克风的可能是系统守护进程（没实测；本机平时没有任何进程开着输入，
  /// 没有理由一律排除它们）
  static func others(_ users: [User], ownPID: pid_t, countsScreenCapture: Bool) -> [User] {
    users.filter {
      $0.pid != ownPID && !ignored.contains($0.bundleID)
        && (countsScreenCapture || $0.bundleID != screenCapture)
    }
  }

  /// 算不算有别人在开会（纯函数）：同 others，replayd 一律不算（别的 App 录屏不是开会；本 App 录屏开着麦克风时开输入的也是它）
  static func othersUsing(_ users: [User], ownPID: pid_t) -> Bool {
    !others(users, ownPID: ownPID, countsScreenCapture: false).isEmpty
  }

  /// 此刻开着麦克风的进程：只算真在一台输入设备上跑的（kAudioProcessPropertyDevices 的输入那一边有设备）。系统挂在输出上的
  /// AudioTap 也报开着输入，设备列表却是空的——**扬声器一出声 corespeechd 就挂一个**（系统日志「Started Input {AudioTap-…}」，
  /// 声音停了约 2.4 s 才关；原来一截图，快门声就让菜单栏收纳说「一个 App」在用麦克风），replayd 替 ScreenCaptureKit 录系统声音时
  /// 也是。真开麦克风的，自己开的、replayd 替 ScreenCaptureKit 开的，列表里都有那台麦克风（2026-12-12 本机实测）
  static func users() -> [User] {
    processes().compactMap { process in
      guard uint32(process, kAudioProcessPropertyIsRunningInput) == 1, hasInputDevice(process)
      else { return nil }
      guard let pid = pid(of: process) else { return nil }
      return User(pid: pid, bundleID: bundleID(of: process) ?? "")
    }
  }

  static func pid(of process: AudioObjectID) -> pid_t? {
    var pid = pid_t(0)
    var size = UInt32(MemoryLayout<pid_t>.size)
    var address = propertyAddress(kAudioProcessPropertyPID)
    return AudioObjectGetPropertyData(process, &address, 0, nil, &size, &pid) == noErr ? pid : nil
  }

  static func bundleID(of process: AudioObjectID) -> String? {
    string(process, kAudioProcessPropertyBundleID)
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

  /// 进程此刻有没有在用输入设备
  private static func hasInputDevice(_ process: AudioObjectID) -> Bool {
    var address = AudioObjectPropertyAddress(
      mSelector: kAudioProcessPropertyDevices, mScope: kAudioObjectPropertyScopeInput,
      mElement: kAudioObjectPropertyElementMain)
    var size = UInt32(0)
    return AudioObjectGetPropertyDataSize(process, &address, 0, nil, &size) == noErr && size > 0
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

/// CoreAudio 的一条属性监听，回调在主线程。用 C 函数那一组：闭包那一组（AudioObjectAddPropertyListenerBlock）从 Swift 摘不掉——
/// 每次传进去都包成新的 block，系统对不上，返回成功、监听还在（2026-12-24 实测），进程列表每变一次就多挂一轮。系统在自己的线程上叫，
/// 只带一个编号过去，回主线程再找：摘掉以后才到的那一下找不到人，不会碰到放掉的东西
@MainActor final class AudioPropertyListener {
  private static var live: [Int: () -> Void] = [:]
  private static var last = 0
  private nonisolated static let proc: AudioObjectPropertyListenerProc = { _, _, _, client in
    let id = Int(bitPattern: client)
    Task { @MainActor in live[id]?() }
    return noErr
  }

  private let id: Int
  private let object: AudioObjectID
  private var address: AudioObjectPropertyAddress

  init?(
    _ object: AudioObjectID, _ address: AudioObjectPropertyAddress, changed: @escaping () -> Void
  ) {
    Self.last += 1
    id = Self.last
    self.object = object
    self.address = address
    guard
      AudioObjectAddPropertyListener(
        object, &self.address, Self.proc, UnsafeMutableRawPointer(bitPattern: id)) == noErr
    else { return nil }
    Self.live[id] = changed
  }

  func stop() {
    Self.live[id] = nil
    AudioObjectRemovePropertyListener(
      object, &address, Self.proc, UnsafeMutableRawPointer(bitPattern: id))
  }
}

/// 盯着「有没有进程开着输入」（ReminderFocus 起停，用得上时才建）：系统对象的进程列表变了、列表里哪个进程开 / 关了输入，都回调。
/// 进程列表一变，旧的那些进程上的监听摘干净、按新列表重挂。空闲时 0 CPU，不轮询。用完要 stop()
@MainActor final class InputWatch {
  private let changed: () -> Void
  private var list: AudioPropertyListener?
  /// 现在挂着的每个进程一条
  private var watched: [AudioPropertyListener] = []

  init(changed: @escaping () -> Void) {
    self.changed = changed
    list = AudioPropertyListener(
      AudioObjectID(kAudioObjectSystemObject), InputDevice.processListAddress
    ) { [weak self] in
      self?.follow()
      self?.changed()
    }
    follow()
  }

  func stop() {
    list?.stop()
    list = nil
    detach()
  }

  /// 按现在的进程列表重挂
  private func follow() {
    detach()
    watched = InputDevice.processes().compactMap {
      AudioPropertyListener($0, InputDevice.runningInputAddress) { [weak self] in self?.changed() }
    }
  }

  private func detach() {
    for listener in watched { listener.stop() }
    watched = []
  }
}
