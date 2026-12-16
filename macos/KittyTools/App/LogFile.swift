// 日志文件（2026-12-14 日志方案 B1、B2、E1）：~/Library/Logs/<产品名>/<日期>.log（正式版「Kitty Tools」、Dev 版
// 「Kitty Tools Dev」；系统「控制台」的「日志报告」里也看得到），一天一个，一行一条：
// 「2026-12-14 14:02:11.204<Tab>I<Tab>screenshot<Tab>选区确定 812×430 pt」（级别 I / W / E，第三列见 Log.Channel.area）。
// 留 7 天，整个目录超过 50 MB 先删日期比今天还晚的（系统时钟调到过未来时写的）、再删最旧的，今天的不删；
// 一天写到 20 MB 就停（多半是哪里在循环里记日志），停之前记一句。
// 写法：在调用方的线程上同步追加（一次 write，几微秒；闪退也不丢），录制回调这类后台线程也能调，状态放 Mutex 里。
// 只有正常启动的 App 才写（Main 里 start）：识字子进程、单测宿主不写——单测用自己的目录另建一个。

import Foundation
import Synchronization

/// 日志文件里的一行
nonisolated struct LogLine: Sendable, Equatable {
  enum Level: String, Sendable, CaseIterable {
    case info = "I"
    case warning = "W"
    case error = "E"
  }

  /// 本地时间「2026-12-14 14:02:11.204」，前 10 个字符就是那一天（文件名）
  let stamp: String
  let level: Level
  let area: String
  let message: String

  init(stamp: String, level: Level, area: String, message: String) {
    self.stamp = stamp
    self.level = level
    self.area = area
    // 一条只占一行：换行、Tab 换成空格（Tab 是列的分隔）
    self.message =
      message.contains(where: { $0.isNewline || $0 == "\t" })
      ? String(message.map { $0.isNewline || $0 == "\t" ? " " : $0 }) : message
  }

  init(date: Date, level: Level, area: String, message: String) {
    self.init(stamp: Self.stamp(date), level: level, area: area, message: message)
  }

  var day: Substring { stamp.prefix(10) }

  var text: String { "\(stamp)\t\(level.rawValue)\t\(area)\t\(message)" }

  /// 读回来（查看窗口、导出）；不是这个格式的行（手改过、写到一半）返回 nil
  init?(parsing line: Substring) {
    let parts = line.split(separator: "\t", maxSplits: 3, omittingEmptySubsequences: false)
    guard parts.count == 4, parts[0].count == 23, let level = Level(rawValue: String(parts[1]))
    else { return nil }
    self.init(
      stamp: String(parts[0]), level: level, area: String(parts[2]), message: String(parts[3]))
  }

  static func stamp(_ date: Date, timeZone: TimeZone = .current) -> String {
    date.formatted(
      Date.VerbatimFormatStyle(
        format:
          "\(year: .padded(4))-\(month: .twoDigits)-\(day: .twoDigits) \(hour: .twoDigits(clock: .twentyFourHour, hourCycle: .zeroBased)):\(minute: .twoDigits):\(second: .twoDigits).\(secondFraction: .fractional(3))",
        timeZone: timeZone, calendar: Calendar(identifier: .gregorian)))
  }
}

nonisolated final class LogFile: Sendable {
  static let keepDays = 7
  static let maxTotalBytes = 50 << 20
  /// ponytail: 一天 20 MB 之后整天不再记；真遇到正常用一天就写满的，改成按小时分文件
  static let dayLimit = 20 << 20

  /// 正式版 / Dev 版各自的那个目录
  static let shared = LogFile(
    directory: URL.libraryDirectory.appending(
      path:
        "Logs/\(Bundle.main.object(forInfoDictionaryKey: "CFBundleName") as? String ?? "Kitty Tools")",
      directoryHint: .isDirectory))

  let directory: URL
  let maxDayBytes: Int

  private struct State {
    var on = false
    var day = ""
    var handle: FileHandle?
    var bytes = 0
    var full = false
  }

  private let state = Mutex(State())

  init(directory: URL, maxDayBytes: Int = dayLimit) {
    self.directory = directory
    self.maxDayBytes = maxDayBytes
  }

  /// 开始写（Main 在启动 App 之前调）：之前的那几条只在系统日志里
  func start() { state.withLock { $0.on = true } }

  /// 关掉文件（单测收尾）；之后再写会重新打开
  func stop() {
    state.withLock {
      try? $0.handle?.close()
      $0 = State()
    }
  }

  func append(_ line: LogLine) {
    let data = Data((line.text + "\n").utf8)
    let day = String(line.day)
    state.withLock { state in
      guard state.on else { return }
      if state.day != day || state.handle == nil { open(day, &state) }
      guard let handle = state.handle, !state.full else { return }
      var chunk = data
      if state.bytes + data.count > maxDayBytes {
        state.full = true
        chunk = Data(
          (LogLine(
            stamp: line.stamp, level: .warning, area: "app",
            message: "log full (\(maxDayBytes >> 10) KB), the rest of today is dropped"
          ).text + "\n").utf8)
      }
      do {
        try handle.write(contentsOf: chunk)
        state.bytes += chunk.count
      } catch {
        // 写不进去（磁盘满、目录被删）：下一条重新打开再试
        try? handle.close()
        state.handle = nil
      }
    }
  }

  /// 换到那一天的文件，顺手清掉过期的（启动后第一条、每次换日）
  private func open(_ day: String, _ state: inout State) {
    try? state.handle?.close()
    state.handle = nil
    state.day = day
    state.full = false
    let manager = FileManager.default
    let file = directory.appending(path: "\(day).log")
    do {
      try manager.createDirectory(at: directory, withIntermediateDirectories: true)
      if !manager.fileExists(atPath: file.path) {
        manager.createFile(atPath: file.path, contents: nil)
      }
      let handle = try FileHandle(forWritingTo: file)
      state.bytes = Int(try handle.seekToEnd())
      state.full = state.bytes >= maxDayBytes
      state.handle = handle
    } catch {
      return
    }
    for name in Self.expired(files(), today: day) {
      try? manager.removeItem(at: directory.appending(path: name))
    }
  }

  /// 目录里的日志文件（名字、字节数），按名字排好 = 按日期
  func files() -> [(name: String, bytes: Int)] {
    let names = (try? FileManager.default.contentsOfDirectory(atPath: directory.path)) ?? []
    return names.filter { Self.day(of: $0) != nil }.sorted().map { name in
      let size = try? directory.appending(path: name).resourceValues(forKeys: [.fileSizeKey])
        .fileSize
      return (name, size ?? 0)
    }
  }

  /// 「2026-12-14.log」→「2026-12-14」；别的文件（用户自己放的、旧格式）一律不认、不删
  static func day(of name: String) -> String? {
    name.wholeMatch(of: /(\d{4}-\d{2}-\d{2})\.log/).map { String($0.1) }
  }

  /// 该删的（纯函数）：比 today 早 keepDays 天及以上的；剩下的加起来还超过 maxTotalBytes，先删日期比今天晚的、再删最旧的，
  /// 今天的不删。files 按名字排好
  static func expired(
    _ files: [(name: String, bytes: Int)], today: String, keepDays: Int = keepDays,
    maxTotalBytes: Int = maxTotalBytes
  ) -> [String] {
    let calendar = Calendar(identifier: .gregorian)
    let cutoff =
      calendar.date(
        byAdding: .day, value: 1 - keepDays,
        to: (try? Date(today + "T12:00:00Z", strategy: .iso8601)) ?? .now
      ).map { String(LogLine.stamp($0, timeZone: .gmt).prefix(10)) } ?? today
    let files = files.filter { day(of: $0.name) != nil }
    var doomed = files.filter { day(of: $0.name)! < cutoff }.map(\.name)
    var kept = files.filter { !doomed.contains($0.name) && $0.name != "\(today).log" }
    var total = files.filter { !doomed.contains($0.name) }.reduce(0) { $0 + $1.bytes }
    // 未来的先删（从最晚的开始），再删最旧的
    kept.sort { a, b in
      let (x, y) = (day(of: a.name)! > today, day(of: b.name)! > today)
      return x != y ? x : (x ? a.name > b.name : a.name < b.name)
    }
    for file in kept where total > maxTotalBytes {
      doomed.append(file.name)
      total -= file.bytes
    }
    return doomed
  }
}
