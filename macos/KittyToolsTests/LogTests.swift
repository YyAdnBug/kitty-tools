// 日志（2026-12-14 日志方案）：一行的格式能写能读回来、日志文件按天换和清理、源码里的日志不记内容（扫 KittyTools 下全部 .swift）。
// 写文件只用临时目录里另建的 LogFile，不碰 ~/Library/Logs。

import Foundation
import Testing

@testable import KittyTools

struct LogTests {
  @Test func lineRoundTrips() throws {
    let line = LogLine(
      stamp: "2026-12-14 14:02:11.204", level: .warning, area: "screenshot",
      message: "工具栏摆不下\n放进选区里\t(1180, 22)")
    #expect(line.message == "工具栏摆不下 放进选区里 (1180, 22)")
    #expect(line.text == "2026-12-14 14:02:11.204\tW\tscreenshot\t工具栏摆不下 放进选区里 (1180, 22)")
    #expect(LogLine(parsing: Substring(line.text)) == line)
    #expect(line.day == "2026-12-14")
    // 不是这个格式的（写到一半、手改过）读不回来
    #expect(LogLine(parsing: "2026-12-14 14:02\tI\tapp\t半截") == nil)
    #expect(LogLine(parsing: "2026-12-14 14:02:11.204\tX\tapp\t级别不对") == nil)
  }

  @Test func stampIsLocalTimeWithMilliseconds() {
    let date = Date(timeIntervalSince1970: 1_797_250_000.25)
    #expect(
      LogLine.stamp(date, timeZone: TimeZone(identifier: "Asia/Shanghai")!)
        == "2026-12-14 20:06:40.250")
    #expect(LogLine.stamp(date, timeZone: .gmt) == "2026-12-14 12:06:40.250")
  }

  @Test func fileAppendsPerDayAndStopsAtLimit() throws {
    let folder = URL.temporaryDirectory.appending(path: "kitty-log-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: folder) }
    let file = LogFile(directory: folder, maxDayBytes: 400)
    let line = { (stamp: String, text: String) in
      LogLine(stamp: stamp, level: .info, area: "app", message: text)
    }
    // 没 start 之前什么都不写
    file.append(line("2026-12-13 23:59:59.000", "没开始"))
    #expect(!FileManager.default.fileExists(atPath: folder.path))
    file.start()
    file.append(line("2026-12-13 23:59:59.500", "昨天"))
    file.append(line("2026-12-14 00:00:00.100", "今天第一条"))
    for index in 0..<20 { file.append(line("2026-12-14 08:00:00.000", "第 \(index) 条")) }
    file.stop()
    #expect(file.files().map(\.name) == ["2026-12-13.log", "2026-12-14.log"])
    let today = try String(contentsOf: folder.appending(path: "2026-12-14.log"), encoding: .utf8)
    let lines = today.split(separator: "\n").compactMap(LogLine.init(parsing:))
    #expect(lines.first?.message == "今天第一条")
    // 写满之后只多一句「后面的不记了」，再往后的都不写
    #expect(lines.last?.level == .warning)
    #expect(lines.last?.message.contains("log full") == true)
    #expect(today.utf8.count < 400 + 200)
    #expect(lines.count < 22)
  }

  @Test func expiredKeepsSevenDaysAndTrimsBySize() {
    let mb = 1 << 20
    let files = [
      ("2026-12-06.log", mb), ("2026-12-07.log", mb), ("2026-12-08.log", mb),
      ("2026-12-13.log", mb), ("2026-12-14.log", mb), ("2027-03-01.log", mb),
      ("notes.txt", 100 * mb),
    ].map { (name: $0.0, bytes: $0.1) }
    // 7 天 = 12-08 到 12-14；别的名字不认、不删
    #expect(LogFile.expired(files, today: "2026-12-14") == ["2026-12-06.log", "2026-12-07.log"])
    // 超了大小：先删未来的，再删最旧的，今天的永远不删
    #expect(
      LogFile.expired(files, today: "2026-12-14", maxTotalBytes: 2 * mb)
        == ["2026-12-06.log", "2026-12-07.log", "2027-03-01.log", "2026-12-08.log"])
    #expect(
      LogFile.expired(files, today: "2026-12-14", maxTotalBytes: 0).contains("2026-12-14.log")
        == false)
    // 跨月、跨年的 7 天
    #expect(
      LogFile.expired(
        [(name: "2025-12-26.log", bytes: 1), (name: "2025-12-27.log", bytes: 1)],
        today: "2026-01-02") == ["2025-12-26.log"])
  }

  @Test func reasonHasNoDescription() {
    let error = NSError(
      domain: NSCocoaErrorDomain, code: 4,
      userInfo: [NSFilePathErrorKey: "/Users/someone/Desktop/秘密.txt"])
    #expect(Log.reason(error) == "NSCocoaErrorDomain 4")
    #expect(Log.reason(Database.Failure(description: "database is locked")) == "database is locked")
  }

  /// 设置改动只记键名和开关 / 数字 / 短选项；自己写的文字、列表不记值
  @MainActor @Test func settingChangesHideText() {
    #expect(AppDelegate.loggedValue(true) == "on")
    #expect(AppDelegate.loggedValue(NSNumber(value: false)) == "off")
    #expect(AppDelegate.loggedValue(7) == "7")
    #expect(AppDelegate.loggedValue(0.25) == "0.25")
    #expect(AppDelegate.loggedValue("top") == "top")
    // 默认空串的键（自己填的名字、关键词）：短的英文也不照写
    #expect(AppDelegate.loggedValue("yyandbug", option: false) == "<text>")
    #expect(AppDelegate.loggedValue("com.apple.Safari") == "com.apple.Safari")
    #expect(AppDelegate.loggedValue("我的片段") == "<text>")
    #expect(AppDelegate.loggedValue("/Users/someone/Pictures") == "<text>")
    #expect(AppDelegate.loggedValue(String(repeating: "a", count: 33)) == "<text>")
    #expect(AppDelegate.loggedValue(["a", "b"]) == "<changed>")
    #expect(AppDelegate.loggedValue(nil) == "<default>")
    #expect(
      AppDelegate.settingChanges(
        from: ["b": "on", "a": "off", "c": "3"], to: ["b": "on", "a": "on", "c": "4"])
        == ["a = on", "c = 4"])
  }

  /// 诊断包：改过的设置只列注册过的键、值照日志的写法；闪退摘要一段一次；包名带日期和时分
  @MainActor @Test func diagnosticsText() {
    #expect(
      Diagnostics.changedSettings(
        ["b": true, "a": "我的文件夹", "unregistered": 1, "c": 3], registered: ["a", "b", "c"])
        == ["a = <text>", "b = on", "c = 3"])
    #expect(Diagnostics.crashText([]).contains("No crashes"))
    let crash = CrashReport.Found(
      url: URL(filePath: "/tmp/x.ips"),
      summary: .init(exception: "EXC_BAD_ACCESS", version: "0.10.5", frames: ["KittyTools  foo"]))
    #expect(
      Diagnostics.crashText([crash, crash])
        == "EXC_BAD_ACCESS · 0.10.5\nKittyTools  foo\n\nEXC_BAD_ACCESS · 0.10.5\nKittyTools  foo\n")
    // 带时刻的（对着日志看）
    let timed = CrashReport.Found(
      url: crash.url,
      summary: .init(exception: "E", version: "1", frames: [], time: "2026-12-28 12:56:35"))
    #expect(Diagnostics.crashText([timed]) == "E · 1 · 2026-12-28 12:56:35\n")
    var calendar = Calendar(identifier: .gregorian)
    calendar.timeZone = .current
    let date = calendar.date(
      from: DateComponents(year: 2026, month: 12, day: 14, hour: 9, minute: 5))!
    #expect(Diagnostics.baseName(date).hasSuffix("2026-12-14 0905"))
  }

  /// 诊断包里访达扩展登记了几份：一份、两份、没有、认不出的；结果里没有用户名和完整路径
  @MainActor @Test func finderRegistrations() {
    let id = "com.yy.kitty-tools.native.finder"
    let app = "/Applications/Kitty Tools.app"
    func line(_ mark: String, _ version: String, _ folder: String) -> String {
      "\(mark)    \(id)(\(version))\tB09BFEB7-53F6-438D-A97C-92BE716B8715\t2026-12-31 07:02:29 +0000\t"
        + "\(folder)/Contents/PlugIns/KittyToolsFinder.appex\n"
    }
    func parse(_ output: String) -> [String]? {
      Diagnostics.registrationLines(output, id: id, app: app, home: "/Users/someone")
    }
    #expect(
      parse(line("+", "0.12.1", app) + " (1 plug-in)\n")
        == ["registered: 1", "  [+] 0.12.1 · /Applications · this app"])
    let two = parse(
      line("+", "0.12.1", app)
        + line(" ", "0.12.0", "/Users/someone/Downloads/我的文件夹/Kitty Tools.app") + " (2 plug-ins)\n")
    #expect(
      two == [
        "registered: 2", "  [+] 0.12.1 · /Applications · this app", "  [ ] 0.12.0 · elsewhere",
      ])
    #expect(two?.contains { $0.contains("someone") || $0.contains("Kitty Tools.app") } == false)
    #expect(parse("  (no matches)\n") == ["registered: 0"])
    #expect(parse("") == nil)
    #expect(parse("/Users/someone/x: something else\n (1 plug-in)\n") == nil)
    #expect(parse(line("+", "0.12.1", app).replacing(id, with: "com.other.finder")) == nil)
  }

  /// 在哪一类地方：废纸篓（外接盘上的叫 .Trashes）、系统临时目录（从 DMG 直接打开时挪到的那里）、两个「应用程序」、别的盘
  @MainActor @Test func finderExtensionPlaces() {
    let expected = [
      "/Applications/Kitty Tools.app/x": "/Applications · this app",
      "/Applications/.Kitty Tools.app.before-update/x": "/Applications",
      "/Users/someone/Applications/Kitty Tools.app/x": "~/Applications",
      "/Volumes/Kitty Tools/Kitty Tools.app/x": "/Volumes",
      "/Volumes/Disk/.Trashes/501/Kitty Tools.app/x": "Trash",
      "/Users/someone/.Trash/Kitty Tools.app/x": "Trash",
      "/private/var/folders/ab/T/AppTranslocation/1/d/Kitty Tools.app/x": "temporary folder",
      "/Users/someone/Library/Caches/Kitty Tools.app/x": "temporary folder",
      "/Users/someone/Desktop/Kitty Tools.app/x": "elsewhere",
    ]
    for (path, place) in expected {
      #expect(
        Diagnostics.place(path, app: "/Applications/Kitty Tools.app", home: "/Users/someone")
          == place)
    }
  }

  /// 诊断包里的扩展进程：两个、没有、访达没开；认不出本 App 那一行的不算数
  @MainActor @Test func finderProcesses() {
    let app = "/Applications/Kitty Tools.app"
    let tail = "Contents/PlugIns/KittyToolsFinder.appex/Contents/MacOS/KittyToolsFinder"
    let own = "62326 Thu Dec 31 16:02:29 2026     \(app)/Contents/MacOS/Kitty Tools\n"
    let finder =
      "  742 Fri Jan  1 12:53:46 2027     /System/Library/CoreServices/Finder.app/Contents/MacOS/Finder\n"
    func parse(_ output: String) -> [String]? {
      Diagnostics.processLines(output, pid: 62326, app: app, home: "/Users/someone")
    }
    #expect(
      parse(
        finder + own + "    9 Thu Dec 31 16:02:30 2026     \(app)/\(tail)\n"
          + "   10 Thu Dec 31 09:00:00 2026     /Users/someone/Desktop/Kitty Tools.app/\(tail)\n")
        == [
          "processes: 2", "  /Applications · this app · started Thu Dec 31 16:02:30 2026",
          "  elsewhere · started Thu Dec 31 09:00:00 2026",
          "Finder started: Fri Jan  1 12:53:46 2027", "this app started: Thu Dec 31 16:02:29 2026",
        ])
    #expect(
      parse(own) == [
        "processes: 0", "Finder started: not running", "this app started: Thu Dec 31 16:02:29 2026",
      ])
    #expect(parse(finder) == nil)
    #expect(parse("62326 四 12月/31 16:02:29 2026   \(app)/Contents/MacOS/Kitty Tools\n") == nil)
  }

  /// 系统工具没跑成、报错、超时、认不出来：都是一行 unknown，不抛错；插件关着时整节不写
  @MainActor @Test func finderExtensionUnknown() async {
    func run(_ tool: String, _ arguments: [String] = []) async -> [String] {
      await Diagnostics.lines("registered", tool, arguments, timeout: .milliseconds(200)) { _ in
        nil
      }.lines
    }
    #expect(await run("/usr/bin/false") == ["registered: unknown (exit 1)"])
    #expect(await run("/usr/bin/true") == ["registered: unknown (unrecognized output)"])
    #expect(await run("/bin/sleep", ["5"]) == ["registered: unknown (timed out)"])
    let missing = await run("/no/such/someone")
    #expect(missing.count == 1 && missing[0].hasPrefix("registered: unknown (NSCocoaErrorDomain"))
    let text = {
      Diagnostics.environmentText(
        environment: "", screens: [], persistent: [:], finderExtension: $0)
    }
    #expect(!text([]).contains("Finder extension"))
    #expect(
      text(["registered: 1"]).contains("\n\nFinder extension:\nregistered: 1\n\nChanged settings"))
  }

  /// 真的问一遍这台 Mac（只读）：两个系统工具的输出认得出来，没有带出路径
  @MainActor @Test func finderExtensionOnThisMac() async {
    let lines = await Diagnostics.finderExtensionLines()
    #expect(lines.first?.hasPrefix("enabled in System Settings: ") == true)
    #expect(lines.contains { $0.wholeMatch(of: /registered: \d+/) != nil })
    #expect(lines.contains { $0.hasPrefix("this app started: ") })
    #expect(!lines.contains { $0.contains("/Users/") || $0.contains(NSHomeDirectory()) })
  }

  /// 日志窗口的筛选：功能、只看问题、搜索（不分大小写，查话和功能）
  @MainActor @Test func viewerFilters() {
    let entries = [
      ("I", "app", "启动 0.11.0"), ("W", "screenshot", "工具栏 → inside"),
      ("E", "update", "安装没成"), ("I", "screenshot", "选区确定 812×430 pt"),
    ].enumerated().map { index, row in
      LogViewerModel.Entry(
        id: index,
        line: LogLine(
          stamp: "2026-12-14 14:02:11.204", level: LogLine.Level(rawValue: row.0)!, area: row.1,
          message: row.2))
    }
    let ids = { (area: String, problems: Bool, query: String) in
      LogViewerModel.filter(entries, area: area, problemsOnly: problems, query: query).map(\.id)
    }
    #expect(ids("", false, "") == [0, 1, 2, 3])
    #expect(ids("screenshot", false, "") == [1, 3])
    #expect(ids("", true, "") == [1, 2])
    #expect(ids("", false, "INSIDE") == [1])
    #expect(ids("", false, "update") == [2])
    #expect(ids("screenshot", true, "选区") == [])
  }

  // MARK: 源码里的日志不记内容

  private static let sources = URL(filePath: #filePath).deletingLastPathComponent()
    .deletingLastPathComponent().appending(path: "KittyTools")

  /// 插值里出现这些字眼就要说明为什么可以记（同一行或上一行写「日志可记：…」）：多半是内容、文件名、路径、设备或人的名字
  static let suspicious = /(?i)text|query|url|path|title|body|content|string|name|description/

  /// 一个日志调用：起始行号、整段代码
  static func calls(in source: String) -> [(line: Int, code: String)] {
    var found: [(Int, String)] = []
    for match in source.matches(of: /\bLog\.\w+\.(info|warning|error)\(/) {
      var depth = 1
      var end = match.range.upperBound
      while depth > 0, end < source.endIndex {
        let character = source[end]
        if character == "(" { depth += 1 }
        if character == ")" { depth -= 1 }
        end = source.index(after: end)
      }
      let line = source[..<match.range.lowerBound].count(where: { $0 == "\n" }) + 1
      found.append((line, String(source[match.range.lowerBound..<end])))
    }
    return found
  }

  /// 一段代码里插值的内容（\( 到配对的 )）
  static func interpolations(in code: String) -> [String] {
    var found: [String] = []
    var rest = code[...]
    while let start = rest.firstRange(of: "\\(") {
      var depth = 1
      var end = start.upperBound
      while depth > 0, end < rest.endIndex {
        if rest[end] == "(" { depth += 1 }
        if rest[end] == ")" { depth -= 1 }
        end = rest.index(after: end)
      }
      found.append(String(rest[start.upperBound..<rest.index(before: end)]))
      rest = rest[end...]
    }
    return found
  }

  static func problems(in source: String, file: String) -> [String] {
    let lines = source.split(separator: "\n", omittingEmptySubsequences: false)
    return calls(in: source).compactMap { call in
      let nearby = lines[max(0, call.line - 2)..<min(lines.count, call.line)].joined()
      guard !nearby.contains("日志可记") else { return nil }
      let bad = interpolations(in: call.code).filter { part in
        part == "error"
          || (part.contains(suspicious) && !part.hasPrefix("Log.reason(")
            && !part.hasPrefix("Log.caseName(")
            && !part.hasSuffix(".count"))
      }
      return bad.isEmpty ? nil : "\(file):\(call.line) \(bad.joined(separator: "、"))"
    }
  }

  @Test func scannerFindsContent() {
    let source = #"""
      Log.clipboard.info("记下一条：\(item.text)")
      Log.app.error("没成：\(error)")
      Log.app.error("没成：\(Log.reason(error))，\(count) 个")
      // 日志可记：显示器的型号名
      Log.island.info(
        "\(screen.localizedName)：\(kind)")
      Log.translate.info("\(service.id) \(ms(elapsed)) ms，\(names.count) 个")
      """#
    #expect(
      Self.problems(in: source, file: "x")
        == ["x:1 item.text", "x:2 error"])
  }

  @Test func sourceLogsCarryNoContent() throws {
    let manager = FileManager.default
    let files = try #require(manager.enumerator(at: Self.sources, includingPropertiesForKeys: nil))
      .compactMap { $0 as? URL }.filter { $0.pathExtension == "swift" }
    #expect(files.count > 300)
    var problems: [String] = []
    for file in files {
      let source = try String(contentsOf: file, encoding: .utf8)
      problems += Self.problems(in: source, file: file.lastPathComponent)
    }
    #expect(
      problems.isEmpty,
      "日志里可能记了内容（换成数字、种类、bundle id、Log.reason(error)；确实可以记的在同一行或上一行写「日志可记：理由」）：\n\(problems.joined(separator: "\n"))"
    )
  }
}
