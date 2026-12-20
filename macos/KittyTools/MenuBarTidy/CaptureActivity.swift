// 麦克风、摄像头此刻有没有人在用（菜单栏收纳 D6，PLAN §10「菜单栏收纳」）：27 的白名单开着时系统那个「谁在用麦克风 / 摄像头」的
// 胶囊也被藏，这是隐私提示，不能悄悄没了——一开始用，收纳就全部展开一次让它露出来。
// - 麦克风按进程问（CoreAudio 的进程对象，同「正在开会」：Shell/OutputVolume.swift 的 InputDevice）：只放歌的耳机不算，还知道是谁在用；
//   摄像头只能按设备问（CoreMediaIO kCMIODevicePropertyDeviceIsRunningSomewhere），不知道是谁。都不要授权、不用私有接口。
// - 不算的（InputDevice.users / others）：挂在输出上的 AudioTap——扬声器一出声 corespeechd 就挂一个，CoreAudio 报成开着输入，原来
//   一截图（快门声）岛上就说「一个 App」在用麦克风（2026-12-12 实测），别人只录系统声音时的 replayd 也是；本 App 自己；本 App 正在
//   录屏 / 录音时的 replayd（ScreenCaptureKit 录麦克风时开麦克风的是它）。别的 App 用 ScreenCaptureKit 录麦克风时照样算 replayd，
//   名字取不到就说「一个 App」。
// - 菜单栏收纳每秒看一次，开着输入的进程那一份由它按 InputWatch（属性监听）缓存着：原来每秒全读一遍，几十个进程对象实测约 10 ms
//   （2026-12-20 正式版 sample，空闲时主线程最大的一块）。

import AppKit
import CoreMediaIO

@MainActor enum CaptureActivity {
  /// 此刻在用麦克风的进程（自己除外），按 pid 排好；空 = 没人在用。users：开着输入的进程（InputDevice.users()）；
  /// ownCapture：本 App 正在录屏 / 录音（replayd 那份算自己的）
  static func microphoneUsers(_ users: [InputDevice.User], ownCapture: Bool) -> [pid_t] {
    InputDevice.others(
      users, ownPID: ProcessInfo.processInfo.processIdentifier,
      countsScreenCapture: !ownCapture
    ).map(\.pid).sorted()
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
}
