// 菜单栏图标的间距（PLAN §10「菜单栏收纳」D14，第 6 批，设置 › 菜单栏收纳 › 高级…）：系统全局偏好里这台机器的两个键
// NSStatusItemSpacing / NSStatusItemSelectionPadding（默认各 16；`defaults -currentHost write -globalDomain …` 那两个），
// 公开的 CFPreferences 接口读写。AppKit 只在建状态栏项的那一刻读它们（27.0.1 仍是这样）：改完要各 App 重新打开才变——
// 设置里写清，由用户点「重新打开它们」（relaunch：礼貌地退出、等它退了再打开，不强退；有没存的文稿、10 秒没退的跳过并说出来）。
// 系统自己的图标（时钟、控制中心）要重新登录才变；Kitty 自己的图标下次打开 Kitty 时变。默认（标准）= 两个键都删掉。
// 改的是这台 Mac 的系统偏好、跟着这台走：不存在 Kitty 的偏好里，不导出、不同步。单测只测纯函数，不碰全局偏好。

import AppKit

enum MenuBarSpacing {
  enum Level: String, CaseIterable, Sendable {
    case standard, compact, tighter, tightest

    /// 图标之间的空、选中时高亮多出来的边（标准 = 不写，系统默认 16 / 16）
    var values: (spacing: Int, padding: Int)? {
      switch self {
      case .standard: nil
      case .compact: (10, 12)
      case .tighter: (6, 8)
      case .tightest: (2, 4)
      }
    }

    /// 读到的两个数是哪一档（不是这几档的算「自己改过的」，nil）
    init?(spacing: Int?, padding: Int?) {
      if spacing == nil, padding == nil {
        self = .standard
        return
      }
      guard
        let level = Self.allCases.first(where: {
          $0.values.map { $0.spacing == spacing && $0.padding == padding } == true
        })
      else { return nil }
      self = level
    }
  }

  private static let spacingKey = "NSStatusItemSpacing" as CFString
  private static let paddingKey = "NSStatusItemSelectionPadding" as CFString

  /// 此刻系统里是哪一档（nil = 别处改成了别的数）。网上常见的写法 `defaults write -g` 写的是所有机器那一层（不带
  /// currentHost）：那一层有值也算「别处改过的」（评审：不然显示「标准」、实际生效的是那个数）
  static func current() -> Level? {
    if read(spacingKey, host: kCFPreferencesAnyHost) != nil
      || read(paddingKey, host: kCFPreferencesAnyHost) != nil
    {
      return nil
    }
    return Level(spacing: read(spacingKey), padding: read(paddingKey))
  }

  /// 写进这台机器的全局偏好（标准 = 删掉两个键；所有机器那一层的也删掉，不然它照样生效）
  static func set(_ level: Level) {
    for key in [spacingKey, paddingKey] {
      CFPreferencesSetValue(
        key, nil, kCFPreferencesAnyApplication, kCFPreferencesCurrentUser, kCFPreferencesAnyHost)
    }
    CFPreferencesSynchronize(
      kCFPreferencesAnyApplication, kCFPreferencesCurrentUser, kCFPreferencesAnyHost)
    let values = level.values
    CFPreferencesSetValue(
      spacingKey, values.map { $0.spacing as CFNumber }, kCFPreferencesAnyApplication,
      kCFPreferencesCurrentUser, kCFPreferencesCurrentHost)
    CFPreferencesSetValue(
      paddingKey, values.map { $0.padding as CFNumber }, kCFPreferencesAnyApplication,
      kCFPreferencesCurrentUser, kCFPreferencesCurrentHost)
    CFPreferencesSynchronize(
      kCFPreferencesAnyApplication, kCFPreferencesCurrentUser, kCFPreferencesCurrentHost)
  }

  private static func read(_ key: CFString, host: CFString = kCFPreferencesCurrentHost) -> Int? {
    (CFPreferencesCopyValue(key, kCFPreferencesAnyApplication, kCFPreferencesCurrentUser, host)
      as? NSNumber)?.intValue
  }

  /// 能重新打开的：菜单栏上有图标、在跑的第三方 App（不含 Kitty 自己的两个版本和系统的）
  static func relaunchable(_ pids: [pid_t]) -> [NSRunningApplication] {
    pids.compactMap { NSRunningApplication(processIdentifier: $0) }.filter {
      guard let bundle = $0.bundleIdentifier else { return false }
      return !bundle.hasPrefix("com.yy.kitty-tools") && !bundle.hasPrefix("com.apple.")
    }
  }

  /// 重新打开这些 App（间距只在它们建图标时读）：一个个礼貌地退出（同在程序坞里选「退出」），等它退了再在后台打开；
  /// 10 秒没退的（有没存的文稿在问）不管它。返回没重新打开的 App 的名字
  static func relaunch(_ apps: [NSRunningApplication]) async -> [String] {
    var skipped: [String] = []
    for app in apps {
      let name = app.localizedName ?? app.bundleIdentifier ?? ""
      guard let url = app.bundleURL, app.terminate() else {
        skipped.append(name)
        continue
      }
      var quit = false
      for _ in 0..<50 {
        try? await Task.sleep(for: .milliseconds(200))
        if app.isTerminated {
          quit = true
          break
        }
      }
      guard quit else {
        skipped.append(name)
        continue
      }
      let configuration = NSWorkspace.OpenConfiguration()
      configuration.activates = false
      configuration.addsToRecentItems = false
      if (try? await NSWorkspace.shared.openApplication(at: url, configuration: configuration))
        == nil
      {
        skipped.append(name)
      }
    }
    return skipped
  }
}
