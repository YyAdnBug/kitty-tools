// 系统授权：辅助功能（粘贴回原 App 模拟 ⌘V、划词读 AX / 模拟 ⌘C）、屏幕录制（截图翻译截屏）、
// 文件和文件夹（启动器文件搜索：Spotlight 只给本 App 能访问的文件夹里的结果）、自动化（启动器系统命令让访达清倒
// 废纸篓、让 loginwindow 弹退出登录 / 重新启动 / 关机框；第一次用时系统自己弹框问，这里只负责被拒后打开系统设置）、
// 完全磁盘访问（启动器读 Safari 的书签和历史；没有请求授权的 API，只能打开系统设置让用户自己加）、
// 麦克风（录屏第 4 批：录制条打开麦克风时，按开始、遮罩收起后才问——遮罩开着时系统授权框会被压在它下面）、
// 摄像头（录屏叠加摄像头，2026-12-19：同麦克风的顺序，录制条上打开只记偏好）、
// 蓝牙（睡眠关蓝牙插件开关蓝牙要它；状态和弹框在 BluetoothSnooze，这里只有系统设置那一页）、
// 访达扩展（访达右键插件：不是隐私授权，是 系统设置 › 登录项与扩展 里要用户自己打开一次；插件页改版 C1 把它也当一项授权）、
// 控制访达（访达右键的工具栏按钮在 iCloud 云盘这类地方问访达选中了什么，2026-11-17；automation 看现在是哪样）。
// isGranted：插件的「要授权」现查（2026-11-17 插件页改版，Shell/Plugin.swift）。

import AVFoundation
import AppKit
import ApplicationServices
import FinderSync

enum Permissions {
  /// 提示里「去系统设置授权」按钮要打开的那一项
  enum Kind: CaseIterable {
    case accessibility, screenRecording, filesAndFolders, automation, fullDiskAccess, microphone
    case camera, calendar, bluetooth, finderExtension, inputMonitoring

    var settingsTitle: String { String(localized: settingsTitleResource) }

    var settingsTitleResource: LocalizedStringResource {
      switch self {
      case .accessibility: "打开辅助功能设置"
      case .screenRecording: "打开屏幕录制设置"
      case .filesAndFolders: "打开文件和文件夹设置"
      case .automation: "打开自动化设置"
      case .fullDiskAccess: "打开完全磁盘访问权限设置"
      case .microphone: "打开麦克风设置"
      case .camera: "打开摄像头设置"
      case .calendar: "打开日历设置"
      case .bluetooth: "打开蓝牙设置"
      case .finderExtension: "打开访达扩展设置"
      case .inputMonitoring: "打开输入监听设置"
      }
    }

    func openSettings() {
      let anchor: String
      switch self {
      case .accessibility: anchor = "Privacy_Accessibility"
      case .screenRecording: anchor = "Privacy_ScreenCapture"
      case .filesAndFolders: anchor = "Privacy_FilesAndFolders"
      case .automation: anchor = "Privacy_Automation"
      case .fullDiskAccess: anchor = "Privacy_AllFiles"
      case .microphone: anchor = "Privacy_Microphone"
      case .camera: anchor = "Privacy_Camera"
      case .calendar: anchor = "Privacy_Calendars"
      case .bluetooth: anchor = "Privacy_Bluetooth"
      case .inputMonitoring: anchor = "Privacy_ListenEvent"
      // 系统设置 › 登录项与扩展 里访达扩展那一页。15.0、15.1 的系统设置里没有这个入口（点了没反应）：
      // 访达右键页另给一条终端命令（FinderMenuTab.settingsHaveEntry）
      case .finderExtension: return FIFinderSyncController.showExtensionManagementInterface()
      }
      NSWorkspace.shared.open(
        URL(string: "x-apple.systempreferences:com.apple.preference.security?\(anchor)")!)
    }

    /// 这台 Mac 给没给（不弹框）；nil = 查不了（自动化按 App 各问各的、文件夹和完全磁盘访问没有总的状态）
    var isGranted: Bool? {
      switch self {
      case .accessibility: Permissions.isAccessibilityTrusted
      case .screenRecording: Permissions.isScreenRecordingAllowed
      case .microphone: Permissions.microphoneStatus == .authorized
      case .camera: Permissions.cameraStatus == .authorized
      case .calendar: NextEvent.isAuthorized
      case .bluetooth: BluetoothSnooze.isAuthorized
      case .finderExtension: FIFinderSyncController.isExtensionEnabled
      case .inputMonitoring: CGPreflightListenEventAccess()
      case .automation, .filesAndFolders, .fullDiskAccess: nil
      }
    }
  }

  /// 系统设置里放这些授权的那一栏，提示里写路径用：macOS 27 起改叫「隐私与安全」（扩展的 InfoPlist.loctable）
  nonisolated static let privacyPane =
    if #available(macOS 27, *) { String(localized: "隐私与安全") } else { String(localized: "隐私与安全性") }

  /// 「辅助功能」授权在系统设置里的路径（「系统设置 › 」后面那截）：27.3 起那一栏改了名（扩展的 Localizable.loctable，ACCESSIBILITY）
  nonisolated static let accessibilityPath =
    if #available(macOS 27.3, *) {
      "\(privacyPane) › \(String(localized: "系统与App保护覆盖"))"
    } else {
      "\(privacyPane) › \(String(localized: "辅助功能"))"
    }

  static var isAccessibilityTrusted: Bool { AXIsProcessTrusted() }

  /// 未授权时弹系统授权框。系统只弹一次，之后要去系统设置里手动打开（记下「请求过」，「去授权」据此不再弹框，U10）
  static func requestAccessibility() {
    let asked = UserDefaults.standard.bool(forKey: Prefs.accessibilityRequested)
    UserDefaults.standard.set(true, forKey: Prefs.accessibilityRequested)
    // 用字面量而不是 kAXTrustedCheckOptionPrompt：后者是全局 var，Swift 6 下不算并发安全
    guard !AXIsProcessTrustedWithOptions(["AXTrustedCheckOptionPrompt": true] as CFDictionary)
    else { return }
    // 27.3 起系统可能不弹这个框、列表里也不多一行（几个同类工具 2026-12 的记录）：过一秒没见到它，就直接打开那一页。
    // 只在第一次：没授权时每粘贴一次都走到这里，不能每次都弹出系统设置（以后点「去授权」才开，见 grant）
    guard #available(macOS 27.3, *), !asked else { return }
    Task {
      try? await Task.sleep(for: .seconds(1))
      // 看它的窗口，不看进程：不弹框时那个进程照样起来、一直留着（27.3 本机只读核对）
      let prompt = NSRunningApplication.runningApplications(
        withBundleIdentifier: "com.apple.accessibility.universalAccessAuthWarn")
      if MenuBarItems.windows(of: Set(prompt.map(\.processIdentifier))).isEmpty,
        !isAccessibilityTrusted
      {
        openAccessibilitySettings()
      }
    }
  }

  static func openAccessibilitySettings() { Kind.accessibility.openSettings() }

  /// 只检查、不弹框
  static var isScreenRecordingAllowed: Bool { CGPreflightScreenCaptureAccess() }

  /// 未授权时弹系统授权框（同样只弹一次）。截屏前先经这里，免得每块屏幕各弹一个框
  static func requestScreenRecording() {
    UserDefaults.standard.set(true, forKey: Prefs.screenRecordingRequested)
    CGRequestScreenCaptureAccess()
  }

  /// 「请求过」的标记是哪一版加的（第四轮体检 U10，0.7.1）
  static let requestFlagsSince = "0.7.1"

  /// 从这之前的版本升上来的（lastSeen 是上次看过的版本）：系统的授权框多半早弹过、标记却是空的，第一次点「去授权」会什么都
  /// 不出——两个标记没写过就记成请求过。新装的（看过的就是有标记的版本）不动：它们还没请求过，第一次点该弹系统框
  static func adoptRequestFlags(upgradingFrom lastSeen: String, defaults: UserDefaults) {
    guard Updater.isNewer(requestFlagsSince, than: lastSeen) else { return }
    for key in [Prefs.accessibilityRequested, Prefs.screenRecordingRequested]
    where defaults.object(forKey: key) == nil {
      defaults.set(true, forKey: key)
    }
  }

  /// 「去授权」（设置 › 通用、欢迎引导第二屏、设置 › 程序坞预览、程序坞预览面板底下那行；第四轮体检 U10）：没请求过时只弹
  /// 系统授权框（框上有「打开系统设置」）；请求过了（系统不会再弹）才直接打开系统设置那一页。原来两样一起来，系统框和
  /// 系统设置叠着出两个窗。别的授权一律打开系统设置
  static func grant(_ kind: Kind) {
    let defaults = UserDefaults.standard
    Log.app.info("要授权：\(kind)")
    switch kind {
    case .accessibility where !defaults.bool(forKey: Prefs.accessibilityRequested):
      requestAccessibility()
    case .screenRecording where !defaults.bool(forKey: Prefs.screenRecordingRequested):
      requestScreenRecording()
    default:
      kind.openSettings()
    }
  }

  /// 麦克风授权：没问过 / 拒绝 / 受限 / 允许（只检查、不弹框）
  static var microphoneStatus: AVAuthorizationStatus {
    AVCaptureDevice.authorizationStatus(for: .audio)
  }

  /// 没问过时弹系统授权框，等用户点完返回允许没有（问过的直接返回系统记住的答复，不再弹）。主线程直接 await
  static func requestMicrophone() async -> Bool { await AVCaptureDevice.requestAccess(for: .audio) }

  /// 摄像头授权（录屏叠加摄像头）：同麦克风，只检查、不弹框
  static var cameraStatus: AVAuthorizationStatus {
    AVCaptureDevice.authorizationStatus(for: .video)
  }

  /// 没问过时弹系统授权框，等用户点完返回允许没有（同麦克风）
  static func requestCamera() async -> Bool { await AVCaptureDevice.requestAccess(for: .video) }

  /// 文件搜索要读的受保护文件夹（显示名, 相对主目录的路径）。实测 Spotlight 按调用方的授权过滤结果：
  /// 没授权时文稿、下载、iCloud 云盘里的文件一条都搜不到，也不会因此弹框
  static let protectedFolders = [
    (String(localized: "桌面"), "Desktop"), (String(localized: "文稿"), "Documents"),
    (String(localized: "下载"), "Downloads"),
    (String(localized: "iCloud 云盘"), "Library/Mobile Documents/com~apple~CloudDocs"),
  ]

  /// 没问过返回 nil（读一下目录就会弹框，所以问之前不碰）；问过之后返回被拒绝的文件夹（系统记住了答复，
  /// 再读不会弹框）
  static func deniedFolders() -> [String]? {
    guard UserDefaults.standard.bool(forKey: Prefs.folderAccessRequested) else { return nil }
    return protectedFolders.filter { !canOpen($0.1) }.map(\.0)
  }

  /// 逐个读目录，让系统依次弹「访问桌面 / 文稿 / 下载 / iCloud 云盘」授权框，返回被拒绝的。
  /// 每个框都要等用户点完才返回（主线程会停住）：只在用户点了「允许访问」时调用
  static func requestFolderAccess() -> [String] {
    UserDefaults.standard.set(true, forKey: Prefs.folderAccessRequested)
    return deniedFolders() ?? []
  }

  /// 能不能给某个 App 发 Apple 事件（自动化授权），**从不弹框**：只有允许过才 true；没问过（−1744）、拒绝过（−1743）、
  /// 它没在运行（−600）都是 false。正在播放的退路读「音乐」的进度时先看它（2026-11-13，刘海岛扩展第 2-3 批：
  /// 不在放歌时凭空弹「想控制“音乐”」的框；要授权只在用户点了播放控制时由 osascript 弹）
  static func canAutomate(_ bundleID: String) -> Bool { automation(bundleID) == .granted }

  /// 自动化授权的三种样子（设置页那一行按它画：允许了绿勾、没问过「授权…」、拒绝过「去打开…」）
  nonisolated enum AutomationState: Sendable { case granted, notAsked, denied }

  /// 给某个 App 发 Apple 事件的授权现在是哪样，**从不弹框**。它没在运行（−600）、查不了的算没问过
  nonisolated static func automation(_ bundleID: String) -> AutomationState {
    // aeDesc 指向 descriptor 里面（内部指针）：descriptor 得活到调用完（临时的那个可能在 guard 之后就放掉了，评审 2）
    let descriptor = NSAppleEventDescriptor(bundleIdentifier: bundleID)
    return withExtendedLifetime(descriptor) {
      guard let target = descriptor.aeDesc else { return .notAsked }
      switch AEDeterminePermissionToAutomateTarget(target, typeWildCard, typeWildCard, false) {
      case noErr: return .granted
      case OSStatus(errAEEventNotPermitted): return .denied
      default: return .notAsked
      }
    }
  }

  /// 目录不存在（没开 iCloud 云盘）不算被拒
  private static func canOpen(_ relativePath: String) -> Bool {
    guard let directory = opendir(NSHomeDirectory() + "/" + relativePath) else {
      return errno == ENOENT
    }
    closedir(directory)
    return true
  }
}
