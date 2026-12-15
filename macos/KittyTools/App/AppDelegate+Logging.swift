// 外壳的日志（2026-12-14 日志方案第 2 批，mac-native §9）：启动时记一行环境、授权，之后睡眠 / 醒来、锁屏 / 解锁、
// 屏幕变化、设置改动各记一行。只有事件和数字：设置只记键名和开关 / 数字 / 短选项的值，自己写的文字记成 <text>。

import AVFoundation
import AppKit

extension AppDelegate {
  /// 启动接线完之后调一次
  func startShellLog() {
    let system = ProcessInfo.processInfo.operatingSystemVersion
    let build = Bundle.main.object(forInfoDictionaryKey: "CFBundleVersion") as? String ?? "-"
    Log.app.info(
      "启动 \(AboutTab.version)（\(build)，\(Bundle.main.bundleIdentifier == Updater.bundleID ? "Release" : "Dev")）· macOS \(system.majorVersion).\(system.minorVersion).\(system.patchVersion) · \(AboutTab.chip) · 界面 \(Bundle.main.preferredLocalizations.first ?? "-") · 功能 \(Feature.enabled.map(\.rawValue).sorted().joined(separator: ","))"
    )
    logScreens()
    Log.app.info(
      "授权：辅助功能 \(Permissions.isAccessibilityTrusted ? "有" : "没有") · 屏幕录制 \(Permissions.isScreenRecordingAllowed ? "有" : "没有") · 麦克风 \(Self.microphoneState(Permissions.microphoneStatus))"
    )
    loggedSettings = Self.settingValues()

    // 系统事件记通知的原名（willSleep、screenIsLocked……）
    let workspace = NSWorkspace.shared.notificationCenter
    for event in [
      NSWorkspace.willSleepNotification, NSWorkspace.didWakeNotification,
      NSWorkspace.screensDidSleepNotification, NSWorkspace.screensDidWakeNotification,
      NSWorkspace.sessionDidResignActiveNotification,
      NSWorkspace.sessionDidBecomeActiveNotification,
    ] {
      shellLogObservers.append(
        workspace.addObserver(forName: event, object: nil, queue: .main) { _ in
          Log.app.info("系统：\(event.rawValue)")
        })
    }
    shellLogObservers.append(
      NotificationCenter.default.addObserver(
        forName: NSApplication.didChangeScreenParametersNotification, object: nil, queue: .main
      ) { [weak self] _ in
        MainActor.assumeIsolated { self?.logScreens(changed: true) }
      })
    // 锁屏 / 解锁是分布式通知：要立即送达才对得上时刻（DistributedObserver）
    for event in ["com.apple.screenIsLocked", "com.apple.screenIsUnlocked"] {
      shellLogObservers.append(DistributedObserver(.init(event)) { Log.app.info("系统：\(event)") })
    }
  }

  /// 每块屏的大小和缩放、哪块是主屏（显示器的名字不记）
  func logScreens(changed: Bool = false) {
    let screens = NSScreen.screens.enumerated().map { index, screen in
      "#\(index)\(index == 0 ? " main" : "") \(Int(screen.frame.width))×\(Int(screen.frame.height)) @\(Int(screen.backingScaleFactor))x"
    }
    Log.app.info(
      "\(changed ? "屏幕变了" : "屏幕")：\(screens.count) 块 · \(screens.joined(separator: " · "))")
  }

  /// 偏好变了（UserDefaults.didChangeNotification）：注册过默认值的那些（= 用户的设置）有变化就逐个记下
  func logSettingChanges() {
    let now = Self.settingValues()
    for change in Self.settingChanges(from: loggedSettings, to: now) {
      Log.app.info("设置 \(change)")
    }
    loggedSettings = now
  }

  /// 注册过默认值的偏好此刻的值（写进日志的样子）
  /// ponytail: 每次偏好变都把三百来个键读一遍（几百微秒）；偏好变得很勤（拖滑块）时量出来慢了，再换成按键名记的 KVO
  static func settingValues(_ defaults: UserDefaults = .standard) -> [String: String] {
    Dictionary(
      uniqueKeysWithValues: settingKeys.map { ($0, loggedValue(defaults.object(forKey: $0))) })
  }

  private static let settingKeys = Array(Prefs.defaults.keys)

  /// 两份快照之间变了的设置，一个一行，按键名排（纯函数）
  static func settingChanges(from old: [String: String], to new: [String: String]) -> [String] {
    new.keys.sorted().compactMap { key in
      guard let value = new[key], old[key] != value else { return nil }
      return "\(key) = \(value)"
    }
  }

  /// 一个偏好值写进日志的样子：开关记 on / off、数字照写，短的选项（字母数字和 . _ -，最多 32 个）照写，别的（自己写的文字、
  /// 文件夹、列表、JSON）只记 <text> / <changed>（英文标识：在 Log 调用外面拼的词不进多语言目录）
  static func loggedValue(_ value: Any?) -> String {
    switch value {
    case nil: return "<default>"
    case let number as NSNumber:
      return CFGetTypeID(number) == CFBooleanGetTypeID()
        ? (number.boolValue ? "on" : "off") : number.stringValue
    case let text as String:
      return text.count <= 32
        && text.allSatisfy({ $0.isASCII && ($0.isLetter || $0.isNumber || "._-".contains($0)) })
        ? text : "<text>"
    default: return "<changed>"
    }
  }

  static func microphoneState(_ status: AVAuthorizationStatus) -> String {
    switch status {
    case .authorized: "yes"
    case .notDetermined: "not asked"
    default: "no"
    }
  }
}
