// 麦克风、摄像头此刻有没有人在用（菜单栏收纳 D6，PLAN §10「菜单栏收纳」）：27 的白名单开着时系统那个「谁在用麦克风 / 摄像头」的
// 胶囊也被藏，这是隐私提示，不能悄悄没了——一开始用，收纳就全部展开一次让它露出来。
// - 麦克风按进程问（CoreAudio 的进程对象 kAudioProcessPropertyIsRunningInput，14.2 起）：只放歌的耳机不算，还知道是谁在用；
//   摄像头只能按设备问（CoreMediaIO kCMIODevicePropertyDeviceIsRunningSomewhere），不知道是谁。都不要授权、不用私有接口。
// - ponytail: 白名单开着时每秒问一遍（几十个进程对象，不到 1 ms），不挂 C 监听；要更省就换成属性监听（进程来去还得重新挂）

import AppKit
import CoreAudio
import CoreMediaIO

@MainActor enum CaptureActivity {
  /// 此刻在用麦克风的进程（自己除外），按 pid 排好；空 = 没人在用
  static func microphoneUsers() -> [pid_t] {
    let system = AudioObjectID(kAudioObjectSystemObject)
    var address = AudioObjectPropertyAddress(
      mSelector: kAudioHardwarePropertyProcessObjectList,
      mScope: kAudioObjectPropertyScopeGlobal, mElement: kAudioObjectPropertyElementMain)
    var size: UInt32 = 0
    guard AudioObjectGetPropertyDataSize(system, &address, 0, nil, &size) == noErr, size > 0 else {
      return []
    }
    var objects = [AudioObjectID](repeating: 0, count: Int(size) / MemoryLayout<AudioObjectID>.size)
    guard AudioObjectGetPropertyData(system, &address, 0, nil, &size, &objects) == noErr else {
      return []
    }
    let own = ProcessInfo.processInfo.processIdentifier
    var users: [pid_t] = []
    for object in objects {
      guard value(UInt32.self, of: object, kAudioProcessPropertyIsRunningInput) == 1,
        let pid = value(pid_t.self, of: object, kAudioProcessPropertyPID), pid != own
      else { continue }
      users.append(pid)
    }
    return users.sorted()
  }

  /// 有摄像头正开着（哪个 App 开的系统不说）
  static func cameraInUse() -> Bool {
    let system = CMIOObjectID(kCMIOObjectSystemObject)
    var address = CMIOObjectPropertyAddress(
      mSelector: CMIOObjectPropertySelector(kCMIOHardwarePropertyDevices),
      mScope: CMIOObjectPropertyScope(kCMIOObjectPropertyScopeGlobal),
      mElement: CMIOObjectPropertyElement(kCMIOObjectPropertyElementMain))
    var size: UInt32 = 0
    guard CMIOObjectGetPropertyDataSize(system, &address, 0, nil, &size) == noErr, size > 0 else {
      return false
    }
    var devices = [CMIOObjectID](repeating: 0, count: Int(size) / MemoryLayout<CMIOObjectID>.size)
    var used: UInt32 = 0
    guard CMIOObjectGetPropertyData(system, &address, 0, nil, size, &used, &devices) == noErr else {
      return false
    }
    var running = CMIOObjectPropertyAddress(
      mSelector: CMIOObjectPropertySelector(kCMIODevicePropertyDeviceIsRunningSomewhere),
      mScope: CMIOObjectPropertyScope(kCMIOObjectPropertyScopeGlobal),
      mElement: CMIOObjectPropertyElement(kCMIOObjectPropertyElementMain))
    for device in devices {
      var on: UInt32 = 0
      var got: UInt32 = 0
      if CMIOObjectGetPropertyData(
        device, &running, 0, nil, UInt32(MemoryLayout<UInt32>.size), &got, &on) == noErr, on != 0
      {
        return true
      }
    }
    return false
  }

  /// 一个 CoreAudio 对象的定长属性；读不到 nil
  private static func value<T>(
    _: T.Type, of object: AudioObjectID, _ selector: AudioObjectPropertySelector
  )
    -> T?
  {
    var address = AudioObjectPropertyAddress(
      mSelector: selector, mScope: kAudioObjectPropertyScopeGlobal,
      mElement: kAudioObjectPropertyElementMain)
    var size = UInt32(MemoryLayout<T>.size)
    let pointer = UnsafeMutablePointer<T>.allocate(capacity: 1)
    defer { pointer.deallocate() }
    guard AudioObjectGetPropertyData(object, &address, 0, nil, &size, pointer) == noErr else {
      return nil
    }
    return pointer.pointee
  }
}
