// 诊断包（2026-12-14 日志方案 D1、D2）：一个 zip 存到桌面、在访达里选中，不自动上传——用户自己拖进 GitHub 的问题里。
// 里面三样：logs/（最近 7 天的日志文件原样，LogFile）、environment.txt（AboutTab.environment 那几行 + 每块屏 + 三项授权 +
// 改过的设置：只有键名和开关 / 数字 / 短选项，自己写的文字记 <text>，AppDelegate.loggedValue）、crashes.txt（本 App 最近 7 天
// 最多 5 次闪退的摘要：异常、那一版、崩溃线程前几帧，同「反馈问题」预填的那份；不带 .ips 原文——asi 里可能有数据）。
// 拷日志、压缩交给 /usr/bin/ditto（进程外），主线程只写两个小文本。桌面写不进去时留在临时目录里，照样在访达里选中。
// 文件里的标题写英文：给开发者看的，不进多语言目录。

import AppKit

enum Diagnostics {
  /// 诊断包的名字（不带 .zip）：「Kitty Tools 诊断 2026-12-14 1530」
  static func baseName(_ date: Date) -> String {
    let stamp = date.formatted(
      Date.VerbatimFormatStyle(
        format:
          "\(year: .padded(4))-\(month: .twoDigits)-\(day: .twoDigits) \(hour: .twoDigits(clock: .twentyFourHour, hourCycle: .zeroBased))\(minute: .twoDigits)",
        timeZone: .current, calendar: Calendar(identifier: .gregorian)))
    return String(localized: "Kitty Tools 诊断 \(stamp)")
  }

  /// 改过的设置（纯函数）：本机存过的（persistent 域）里注册过默认值的那些，按键名排，一行「键 = 值」
  static func changedSettings(_ persistent: [String: Any], registered: Set<String>) -> [String] {
    persistent.keys.filter(registered.contains).sorted().map {
      "\($0) = \(AppDelegate.loggedValue(persistent[$0], option: AppDelegate.optionKeys.contains($0)))"
    }
  }

  /// environment.txt 的正文
  static func environmentText(
    environment: String = AboutTab.environment(), screens: [NSScreen] = NSScreen.screens,
    persistent: [String: Any] = UserDefaults.standard.persistentDomain(
      forName: Bundle.main.bundleIdentifier ?? "") ?? [:]
  ) -> String {
    let screenLines = screens.enumerated().map { index, screen in
      "#\(index)\(index == 0 ? " main" : "") \(Int(screen.frame.width))×\(Int(screen.frame.height)) @\(Int(screen.backingScaleFactor))x"
    }
    let permissions = [
      "accessibility: \(Permissions.isAccessibilityTrusted ? "yes" : Permissions.isLimitedToChosenApps ? "chosen apps only" : "no")",
      "screen recording: \(Permissions.isScreenRecordingAllowed ? "yes" : "no")",
      "microphone: \(AppDelegate.microphoneState(Permissions.microphoneStatus))",
    ]
    let settings = changedSettings(persistent, registered: Set(Prefs.defaults.keys))
    return [
      environment, "", "Screens:", screenLines.joined(separator: "\n"), "", "Permissions:",
      permissions.joined(separator: "\n"), "", "Changed settings (\(settings.count)):",
      settings.joined(separator: "\n"),
    ].joined(separator: "\n") + "\n"
  }

  /// crashes.txt 的正文：一次闪退一段（异常、那一版、时刻、前几帧）
  static func crashText(_ found: [CrashReport.Found]) -> String {
    guard !found.isEmpty else { return "No crashes in the last 7 days.\n" }
    return found.map { crash in
      ([
        [crash.summary.exception, crash.summary.version, crash.summary.time]
          .filter { !$0.isEmpty }.joined(separator: " · ")
      ] + crash.summary.frames).joined(separator: "\n")
    }.joined(separator: "\n\n") + "\n"
  }

  enum Failure: Error { case zip(Int32) }

  /// 打包：存到 folder（默认桌面；写不进去就留在临时目录），返回 zip 的位置
  static func export(to folder: URL = .desktopDirectory, now: Date = .now) async throws -> URL {
    let name = baseName(now)
    let work = URL.temporaryDirectory.appending(path: "kitty-diagnostics-\(UUID().uuidString)")
    let staging = work.appending(path: name, directoryHint: .isDirectory)
    try FileManager.default.createDirectory(at: staging, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: staging) }
    let crashes = CrashReport.recent(
      in: CrashReport.folder, process: ProcessInfo.processInfo.processName,
      bundleID: Bundle.main.bundleIdentifier ?? "",
      since: now.addingTimeInterval(-7 * 86_400))
    try Data(environmentText().utf8).write(to: staging.appending(path: "environment.txt"))
    try Data(crashText(crashes).utf8).write(to: staging.appending(path: "crashes.txt"))
    let logs = LogFile.shared.directory
    if FileManager.default.fileExists(atPath: logs.path) {
      _ = try await Subprocess.run(
        "/usr/bin/ditto", [logs.path, staging.appending(path: "logs").path], quality: .utility)
    }
    // 桌面上同名的（一分钟里导了两次）加个号
    var zip = folder.appending(path: name + ".zip")
    var copy = 2
    while FileManager.default.fileExists(atPath: zip.path) {
      zip = folder.appending(path: "\(name) \(copy).zip")
      copy += 1
    }
    for target in [zip, work.appending(path: name + ".zip")] {
      let result = try await Subprocess.run(
        "/usr/bin/ditto", ["-c", "-k", "--keepParent", staging.path, target.path],
        quality: .utility)
      if result.status == 0 {
        if target == zip { try? FileManager.default.removeItem(at: work) }
        return target
      }
      if target != zip { throw Failure.zip(result.status) }
    }
    throw Failure.zip(-1)
  }
}
