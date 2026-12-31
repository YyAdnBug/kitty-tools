// 诊断包（2026-12-14 日志方案 D1、D2）：一个 zip 存到桌面、在访达里选中，不自动上传——用户自己拖进 GitHub 的问题里。
// 里面三样：logs/（最近 7 天的日志文件原样，LogFile）、environment.txt（AboutTab.environment 那几行 + 每块屏 + 三项授权 +
// 访达右键开着时扩展的情况（只写份数、版本、在哪一类地方和启动时刻，不写路径）+ 改过的设置：只有键名和开关 / 数字 / 短选项，
// 自己写的文字记 <text>，AppDelegate.loggedValue）、crashes.txt（本 App 最近 7 天最多 5 次闪退的摘要：异常、那一版、
// 崩溃线程前几帧，同「反馈问题」预填的那份；不带 .ips 原文——asi 里可能有数据）。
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
      forName: Bundle.main.bundleIdentifier ?? "") ?? [:],
    finderExtension: [String] = []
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
    var lines = [
      environment, "", "Screens:", screenLines.joined(separator: "\n"), "", "Permissions:",
      permissions.joined(separator: "\n"), "",
    ]
    if !finderExtension.isEmpty { lines += ["Finder extension:"] + finderExtension + [""] }
    lines += ["Changed settings (\(settings.count)):", settings.joined(separator: "\n")]
    return lines.joined(separator: "\n") + "\n"
  }

  // MARK: 访达扩展（issue #130：右键里整组项出现两遍，要看系统登记了几份、几个进程在跑）

  /// 「Finder extension」一节：系统设置里开没开、登记了几份、几个扩展进程、访达和本 App 什么时候启动的。
  /// 查不到的那一项写 unknown 和原因，别的照写
  static func finderExtensionLines() async -> [String] {
    let id = FinderMenuTab.extensionID
    let (registered, timedOut) = await lines(
      "registered", "/usr/bin/pluginkit", ["-mADv", "-i", id]
    ) { registrationLines($0, id: id) }
    // 开没开问的也是 pluginkit 那个系统服务，不能取消：它刚才没答就不问了，免得诊断包一直导不出来。
    // 另建一个读的（不用共用的那个）：设置页那次读可能正等着卡住的访达
    var enabled = "unknown (timed out)"
    if !timedOut {
      let status = await FinderSystemReader().read(
        enabled: nil, automation: .notAsked, inICloud: false)
      enabled = status.map { $0.enabled ? "yes" : "no" } ?? "unknown"
    }
    // 进程用 ps 看：NSRunningApplication 同一个 id 的几个进程都列得出来（27.3 上拿网页内核的 3 个进程试过），
    // 但扩展和访达的 launchDate 是空的（同日实测），看不出哪个是旧的
    let (processes, _) = await lines("processes", "/bin/ps", ["-xo", "pid=,lstart=,comm="]) {
      processLines($0, pid: ProcessInfo.processInfo.processIdentifier)
    }
    return ["enabled in System Settings: \(enabled)"] + registered + processes
  }

  /// 跑一个系统工具、把输出交给 parse；没跑成、超时、认不出来都是一行「<title>: unknown (原因)」
  static func lines(
    _ title: String, _ tool: String, _ arguments: [String], timeout: Duration = .seconds(5),
    parse: (String) -> [String]?
  ) async -> (lines: [String], timedOut: Bool) {
    let problem: String
    do {
      let result = try await Subprocess.run(
        tool, arguments, captures: true, environment: ["LC_ALL": "C"], timeout: timeout)
      if result.signaled { return (["\(title): unknown (timed out)"], true) }
      if result.status == 0, let lines = parse(result.output) { return (lines, false) }
      problem = result.status == 0 ? "unrecognized output" : "exit \(result.status)"
    } catch {
      problem = Log.reason(error)
    }
    return (["\(title): unknown (\(problem))"], false)
  }

  /// `pluginkit -mADv -i <id>` 的输出（纯函数）：一份一行「标记 id(版本)⇥UUID⇥登记时刻⇥路径」，末尾「(2 plug-ins)」或
  /// 「(no matches)」。方括号里是它的标记：+ 用户打开了、- 关掉了、= 被另一份顶掉了。有认不出的行就整个不认，原文不带出去
  static func registrationLines(
    _ output: String, id: String, app: String = Bundle.main.bundlePath,
    home: String = NSHomeDirectory()
  ) -> [String]? {
    var found: [String] = []
    var counted = false
    for line in output.split(separator: "\n") {
      if line.wholeMatch(of: /\s*\((no matches|\d+ plug-ins?)\)\s*/) != nil {
        counted = true
        continue
      }
      let fields = line.split(separator: "\t")
      guard fields.count == 4,
        let head = fields[0].wholeMatch(of: /([+\-!=?]?)\s+(\S+)\(([\w.]{1,20})\)/), head.2 == id
      else { return nil }
      let mark = head.1.isEmpty ? " " : head.1
      found.append("  [\(mark)] \(head.3) · \(place(String(fields[3]), app: app, home: home))")
    }
    guard counted || !found.isEmpty else { return nil }
    return ["registered: \(found.count)"] + found
  }

  /// `ps -xo pid=,lstart=,comm=` 的输出（LC_ALL=C，纯函数）：这个用户的扩展进程各在哪、什么时候起的，访达和本 App（pid）
  /// 什么时候起的。更新后没换掉的旧扩展路径和新的一样，看启动时刻认。没找到本 App 自己那一行 = 输出认不出来。
  /// 开着「打开」「存储」面板时多一个扩展进程是正常的
  static func processLines(
    _ output: String, pid: Int32, app: String = Bundle.main.bundlePath,
    home: String = NSHomeDirectory()
  ) -> [String]? {
    var extensions: [String] = []
    var finder = "not running"
    var own: Substring?
    for line in output.split(separator: "\n") {
      guard
        let match = line.wholeMatch(
          of: /\s*(\d+)\s+(\w{3} \w{3} [ \d]\d \d\d:\d\d:\d\d \d{4})\s+(\/.*)/)
      else { continue }
      if Int32(match.1) == pid { own = match.2 }
      if match.3.hasSuffix("/Finder.app/Contents/MacOS/Finder") { finder = String(match.2) }
      if match.3.hasSuffix("/KittyToolsFinder.appex/Contents/MacOS/KittyToolsFinder") {
        extensions.append(
          "  \(place(String(match.3), app: app, home: home)) · started \(match.2)")
      }
    }
    guard let own else { return nil }
    return ["processes: \(extensions.count)"] + extensions
      + ["Finder started: \(finder)", "this app started: \(own)"]
  }

  /// 在哪一类地方（纯函数）：不写路径，路径里有用户名。「this app」= 正在运行的这个 App 包里的那一份
  static func place(_ path: String, app: String, home: String) -> String {
    let real = path.hasPrefix("/private/") ? String(path.dropFirst("/private".count)) : path
    let kind =
      if real.contains("/.Trash") {
        "Trash"
      } else if ["/var/folders/", "/tmp/", "/var/tmp/"].contains(where: real.hasPrefix)
        || real.contains("/Library/Caches/")
      {
        "temporary folder"
      } else if real.hasPrefix("/Volumes/") {
        "/Volumes"
      } else if real.hasPrefix("/Applications/") {
        "/Applications"
      } else if real.hasPrefix("\(home)/Applications/") {
        "~/Applications"
      } else {
        "elsewhere"
      }
    return path.hasPrefix("\(app)/") ? "\(kind) · this app" : kind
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
    let finderExtension = Feature.finderMenu.isOn ? await finderExtensionLines() : []
    try Data(environmentText(finderExtension: finderExtension).utf8).write(
      to: staging.appending(path: "environment.txt"))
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
