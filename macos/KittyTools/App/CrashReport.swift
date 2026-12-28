// 闪退之后（2026-11-27 产品体检 P2）：启动后看 ~/Library/Logs/DiagnosticReports 里本 App 的新崩溃报告（.ips），有就由 AppDelegate
// 在岛上问一次「上次意外退出了」+「反馈」——点了打开「反馈问题」那个新建问题的页面，预填异常类型和崩溃线程的前几帧
// （AboutTab.feedbackURL），同时在访达里选中那份报告，附不附用户自己定；更新走 GitCode 的按钮换成「拷贝崩溃信息」（同一段写进
// 剪贴板，AboutTab.crashText），岛上挂着带按钮的提示时等它走了再问（第七轮体检 U5）。**不自动上传、不读别的 App 的报告**：只看名字是
// 「<本进程名>-….ips」的，再核报告头里的 bundle id（Release 和 Dev 进程名、bundle id 都不同，各认各的）、是不是崩溃（bug_type 309），
// 剪贴板后台识字的子进程（同一个可执行文件、父进程是本 App）闪退的不算「意外退出」；单测宿主（Dev 版带着 XCTest 跑）崩的也不算——
// 2026-12-28 一份诊断包里四条全是单测崩的，Dev 版跟着误报「上次意外退出了」。
// 「新」= 比上次看的时刻（Prefs.crashReportsCheckedAt，这台电脑自己的）晚；第一次只记时间不问。报告的头一行是一段 JSON（头），
// 后面是正文 JSON（exception、faultingThread、threads[].frames、usedImages）；解析是纯函数（parse），单测用裁剪过的样本。

import Foundation

enum CrashReport {
  /// 预填进反馈页的那几样：异常（类型 + 信号）、闪退的那一版、崩溃线程的前几帧（一帧一行：镜像名 + 符号或偏移）；
  /// time 是闪退的时刻（这台 Mac 的时间，和日志一个写法，对着日志看用；没有是空的），只写进诊断包
  struct Summary: Equatable {
    let exception: String
    let version: String
    let frames: [String]
    var time = ""
  }

  struct Found: Equatable {
    let url: URL
    let summary: Summary
  }

  /// 崩溃线程最多取几帧（反馈页的网址还会按长度再砍，AboutTab.feedbackURL）
  static let maxFrames = 10
  /// 一帧最多多少字（Swift 泛型特化的符号能有几百个字）
  static let maxFrameLength = 140
  /// 比这大的报告不读（一般几十到几百 KB）
  static let maxSize = 4 << 20

  static var folder: URL {
    URL.libraryDirectory.appending(path: "Logs/DiagnosticReports", directoryHint: .isDirectory)
  }

  /// 启动后调一次：记下这次看的时刻，返回上次看过之后本 App 最新的一份崩溃报告；第一次（没记过）只记不看
  static func lookForNew(
    defaults: UserDefaults = .standard, now: Date = .now,
    process: String = ProcessInfo.processInfo.processName,
    bundleID: String = Bundle.main.bundleIdentifier ?? ""
  ) -> Found? {
    let last = defaults.object(forKey: Prefs.crashReportsCheckedAt) as? Date
    defaults.set(now, forKey: Prefs.crashReportsCheckedAt)
    return newest(in: folder, process: process, bundleID: bundleID, after: last)
  }

  /// folder 里 last 之后（按改过的时刻）本 App 最新的那份崩溃报告；last 是 nil（第一次看）时不找。
  /// ponytail: 只列名字、按名字和时刻筛，最多读最新的 5 份（目录里几百份别的 App 的报告时也只是列一遍名字）；更早的不看
  static func newest(in folder: URL, process: String, bundleID: String, after last: Date?) -> Found?
  {
    guard let last else { return nil }
    return recent(in: folder, process: process, bundleID: bundleID, since: last, limit: 1).first
  }

  /// folder 里 since 之后（按改过的时刻）本 App 的崩溃报告，最新的在前、最多 limit 份（诊断包带最近 7 天的，Diagnostics）。
  /// 同样最多读最新的 5 份文件
  static func recent(
    in folder: URL, process: String, bundleID: String, since last: Date, limit: Int = 5
  ) -> [Found] {
    guard !process.isEmpty, !bundleID.isEmpty else { return [] }
    let keys: Set<URLResourceKey> = [.contentModificationDateKey, .fileSizeKey, .isRegularFileKey]
    let files =
      (try? FileManager.default.contentsOfDirectory(
        at: folder, includingPropertiesForKeys: Array(keys), options: .skipsHiddenFiles)) ?? []
    let candidates = files.compactMap { url -> (URL, Date, Int)? in
      let name = url.lastPathComponent
      guard name.hasPrefix(process + "-"), name.hasSuffix(".ips"),
        let values = try? url.resourceValues(forKeys: keys), values.isRegularFile == true,
        let date = values.contentModificationDate, date > last
      else { return nil }
      return (url, date, values.fileSize ?? 0)
    }
    var found: [Found] = []
    for (url, _, size) in candidates.sorted(by: { $0.1 > $1.1 }).prefix(5) where size <= maxSize {
      if let data = try? Data(contentsOf: url), let summary = parse(data, bundleID: bundleID) {
        found.append(Found(url: url, summary: summary))
        if found.count >= limit { break }
      }
    }
    return found
  }

  /// 一份 .ips → 摘要；不是 bundleID 的、不是崩溃（bug_type 309）、是识字子进程的、是单测宿主的、解不开的都是 nil
  static func parse(_ data: Data, bundleID: String) -> Summary? {
    guard let newline = data.firstIndex(of: UInt8(ascii: "\n")),
      let header = try? JSONSerialization.jsonObject(with: data[..<newline]) as? [String: Any],
      header["bug_type"] as? String == "309", header["bundleID"] as? String == bundleID,
      let body = try? JSONSerialization.jsonObject(with: data[data.index(after: newline)...])
        as? [String: Any]
    else { return nil }
    // 识字子进程（OCR.launch）：同一个可执行文件，父进程是本 App
    if let parent = body["parentProc"] as? String, parent == body["procName"] as? String {
      return nil
    }
    // 单测宿主：同一个 App、同一个 bundle id，多载了 XCTest
    let images = body["usedImages"] as? [[String: Any]] ?? []
    if images.contains(where: { $0["name"] as? String == "XCTestCore" }) { return nil }
    let exception = body["exception"] as? [String: Any]
    let type = exception?["type"] as? String
    let signal = exception?["signal"] as? String
    let name =
      switch (type, signal) {
      case (let type?, let signal?): "\(type) (\(signal))"
      case (let type?, nil): type
      case (nil, let signal?): signal
      case (nil, nil):
        (body["termination"] as? [String: Any])?["indicator"] as? String ?? "?"
      }
    var version = header["app_version"] as? String ?? "?"
    if let build = header["build_version"] as? String, !build.isEmpty { version += " (\(build))" }
    // 「2026-12-28 12:56:35.0482 +0900」→ 到秒
    let time = (body["captureTime"] as? String ?? "").prefix(19)
    return Summary(
      exception: name, version: version, frames: frames(of: body, images: images),
      time: String(time))
  }

  /// 崩溃线程（faultingThread，没有就找 triggered 的）的前 maxFrames 帧：「序号  镜像名  符号 + 偏移」，没符号的写镜像里的偏移。
  /// 只用镜像的名字，不用路径。前几帧全是系统的（递归、系统回调里崩的），再补上往下第一处本 App 的帧：是谁走到那里的
  private static func frames(of body: [String: Any], images: [[String: Any]]) -> [String] {
    let threads = body["threads"] as? [[String: Any]] ?? []
    let index =
      (body["faultingThread"] as? Int).flatMap { threads.indices.contains($0) ? $0 : nil }
      ?? threads.firstIndex { $0["triggered"] as? Bool == true }
    guard let index, let frames = threads[index]["frames"] as? [[String: Any]] else { return [] }
    func image(of frame: [String: Any]) -> String? {
      (frame["imageIndex"] as? Int).flatMap {
        images.indices.contains($0) ? images[$0]["name"] as? String : nil
      }
    }
    // 本 App 的镜像：可执行文件（Debug 的代码在「<名字>.debug.dylib」里）
    let process = body["procName"] as? String ?? ""
    let own = frames.firstIndex {
      !process.isEmpty && image(of: $0)?.hasPrefix(process) == true
    }
    var shown = Array(frames.enumerated().prefix(maxFrames))
    if let own, own >= maxFrames { shown.append((own, frames[own])) }
    return shown.map { number, frame in
      let image = image(of: frame)
      let place: String
      if let symbol = frame["symbol"] as? String {
        place = symbol + ((frame["symbolLocation"] as? Int).map { " + \($0)" } ?? "")
      } else {
        place = "0x" + String(frame["imageOffset"] as? Int ?? 0, radix: 16)
      }
      let line = "\(number)  \(image ?? "???")  \(place)"
      return line.count > maxFrameLength ? String(line.prefix(maxFrameLength - 1)) + "…" : line
    }
  }
}
