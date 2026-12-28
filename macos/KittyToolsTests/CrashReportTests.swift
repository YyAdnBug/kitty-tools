// 闪退之后（产品体检 P2）和拷贝环境信息（P3）的纯函数：崩溃报告（.ips）的解析、按名字 / 时刻找本 App 的新报告（临时目录里的
// 裁剪样本，不读真的 ~/Library/Logs/DiagnosticReports）、环境信息、反馈页的网址（预填、长度上限）

import Foundation
import Testing

@testable import KittyTools

struct CrashReportTests {
  static let bundleID = "com.yy.kitty-tools.native"

  /// 一份裁剪过的 .ips：第一行是头，后面是正文（真的报告是缩进排版的多行 JSON；只留解析要用的键，镜像带着路径——不该出现在结果里）
  static func sample(
    bundleID: String = bundleID, bugType: String = "309", parent: String = "launchd",
    symbol: String = "objc_msgSend"
  ) -> Data {
    Data(
      """
      {"app_name":"Kitty Tools","app_version":"0.10.4","build_version":"1234","bundleID":"\(bundleID)","bug_type":"\(bugType)","name":"Kitty Tools"}
      {
        "procName" : "Kitty Tools",
        "parentProc" : "\(parent)",
        "exception" : {"codes":"0x1, 0x0","type":"EXC_BAD_ACCESS","signal":"SIGSEGV","subtype":"KERN_INVALID_ADDRESS at 0x0"},
        "faultingThread" : 1,
        "threads" : [
          {"id":1,"frames":[{"imageOffset":100,"imageIndex":1}]},
          {"triggered":true,"id":2,"frames":[
            {"imageOffset":2056,"symbol":"\(symbol)","symbolLocation":8,"imageIndex":0},
            {"imageOffset":696956,"imageIndex":1},
            {"imageOffset":12,"imageIndex":9}
          ]}
        ],
        "usedImages" : [
          {"name":"libobjc.A.dylib","path":"/usr/lib/libobjc.A.dylib"},
          {"name":"Kitty Tools","path":"/Users/someone/Applications/Kitty Tools.app/Contents/MacOS/Kitty Tools"}
        ]
      }
      """.utf8)
  }

  @Test func parsesExceptionAndCrashedThread() throws {
    let summary = try #require(CrashReport.parse(Self.sample(), bundleID: Self.bundleID))
    #expect(summary.exception == "EXC_BAD_ACCESS (SIGSEGV)")
    #expect(summary.version == "0.10.4 (1234)")
    // faultingThread 那一条线程；没符号的写偏移；镜像号越界的写 ???；只有镜像名、不带路径
    #expect(
      summary.frames == [
        "0  libobjc.A.dylib  objc_msgSend + 8", "1  Kitty Tools  0xaa27c", "2  ???  0xc",
      ])
    #expect(!summary.frames.joined().contains("/"))
  }

  /// 别的 App（Dev 版是另一个 bundle id）、不是崩溃（bug_type 不是 309）、识字子进程（父进程是本 App）、不是报告：都不认
  @Test func ignoresOthers() {
    #expect(CrashReport.parse(Self.sample(), bundleID: "com.yy.kitty-tools.native.dev") == nil)
    #expect(CrashReport.parse(Self.sample(bugType: "288"), bundleID: Self.bundleID) == nil)
    #expect(CrashReport.parse(Self.sample(parent: "Kitty Tools"), bundleID: Self.bundleID) == nil)
    #expect(CrashReport.parse(Data("not json\n{}".utf8), bundleID: Self.bundleID) == nil)
    #expect(CrashReport.parse(Data(), bundleID: Self.bundleID) == nil)
  }

  /// 单测宿主崩的（同一个 bundle id、多载了 XCTest）不认：2026-12-28 诊断包里四条全是它，Dev 版跟着误报「上次意外退出了」
  @Test func ignoresTestHost() throws {
    let text = try #require(String(data: Self.sample(), encoding: .utf8))
    let host = text.replacingOccurrences(
      of: "\"usedImages\" : [", with: "\"usedImages\" : [{\"name\":\"XCTestCore\"},")
    #expect(host != text)
    #expect(CrashReport.parse(Data(host.utf8), bundleID: Self.bundleID) == nil)
  }

  /// 前 10 帧全是系统的：往下第一处本 App 的帧（Debug 版在 .debug.dylib 里）带着原来的序号补在后面；前 10 帧里已经有就不补。
  /// 时刻到秒，没有这一项时是空的
  @Test func deepStackKeepsFirstOwnFrame() throws {
    func summary(ownAt own: [Int], image: String) throws -> CrashReport.Summary {
      let frames = (0..<40).map { index -> [String: Any] in
        [
          "imageIndex": own.contains(index) ? 1 : 0, "symbol": "f\(index)", "symbolLocation": 4,
        ]
      }
      let body: [String: Any] = [
        "procName": "Kitty Tools", "parentProc": "launchd", "faultingThread": 0,
        "captureTime": "2026-12-28 12:56:35.0482 +0900",
        "exception": ["type": "EXC_BREAKPOINT", "signal": "SIGTRAP"],
        "threads": [["frames": frames]], "usedImages": [["name": "AppKit"], ["name": image]],
      ]
      let header = #"{"app_version":"0.12.1","bundleID":"\#(Self.bundleID)","bug_type":"309"}"#
      let data = Data((header + "\n").utf8) + (try JSONSerialization.data(withJSONObject: body))
      return try #require(CrashReport.parse(data, bundleID: Self.bundleID))
    }
    let deep = try summary(ownAt: [25, 39], image: "Kitty Tools.debug.dylib")
    #expect(deep.frames.count == CrashReport.maxFrames + 1)
    #expect(deep.frames[9] == "9  AppKit  f9 + 4")
    #expect(deep.frames.last == "25  Kitty Tools.debug.dylib  f25 + 4")
    #expect(deep.time == "2026-12-28 12:56:35")
    #expect(
      try summary(ownAt: [3, 39], image: "Kitty Tools").frames.count == CrashReport.maxFrames)
    #expect(try summary(ownAt: [], image: "Kitty Tools").frames.count == CrashReport.maxFrames)
    #expect(try #require(CrashReport.parse(Self.sample(), bundleID: Self.bundleID)).time.isEmpty)
  }

  /// 很长的符号（Swift 泛型特化）截到 maxFrameLength
  @Test func longSymbolsAreCut() throws {
    let long = String(repeating: "Generic<", count: 80)
    let summary = try #require(
      CrashReport.parse(Self.sample(symbol: long), bundleID: Self.bundleID))
    #expect(summary.frames[0].count == CrashReport.maxFrameLength)
    #expect(summary.frames[0].hasSuffix("…"))
  }

  /// 只认「本进程名-….ips」、比上次看的时刻新的、bundle id 对得上的那份，取最新；第一次看（last 是 nil）一份都不认
  @Test func findsNewestOwnReport() throws {
    let folder = FileManager.default.temporaryDirectory.appending(
      path: "kitty-crash-\(UUID().uuidString)")
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: folder) }
    let last = Date(timeIntervalSince1970: 1_000_000)
    func write(_ name: String, _ data: Data, minutes: Double) throws {
      let url = folder.appending(path: name)
      try data.write(to: url)
      try FileManager.default.setAttributes(
        [.modificationDate: last.addingTimeInterval(minutes * 60)], ofItemAtPath: url.path)
    }
    try write("Kitty Tools-2026-11-29-090000.ips", Self.sample(), minutes: -5)  // 上次看之前的
    try write("Kitty Tools-2026-11-30-100000.ips", Self.sample(), minutes: 5)
    try write("Kitty Tools-2026-11-30-100000.0002.ips", Self.sample(bugType: "288"), minutes: 9)
    try write("Kitty Tools Dev-2026-11-30-110000.ips", Self.sample(), minutes: 20)  // Dev 版
    try write("Finder-2026-11-30-110000.ips", Self.sample(), minutes: 30)  // 别的 App
    try write("Kitty Tools-2026-11-30-120000.diag", Self.sample(), minutes: 40)
    let found = CrashReport.newest(
      in: folder, process: "Kitty Tools", bundleID: Self.bundleID, after: last)
    #expect(found?.url.lastPathComponent == "Kitty Tools-2026-11-30-100000.ips")
    #expect(found?.summary.exception == "EXC_BAD_ACCESS (SIGSEGV)")
    #expect(
      CrashReport.newest(in: folder, process: "Kitty Tools", bundleID: Self.bundleID, after: nil)
        == nil)
    #expect(
      CrashReport.newest(
        in: folder, process: "Kitty Tools", bundleID: Self.bundleID,
        after: last.addingTimeInterval(600)) == nil)
    // 文件夹不在
    #expect(
      CrashReport.newest(
        in: folder.appending(path: "missing"), process: "Kitty Tools", bundleID: Self.bundleID,
        after: last) == nil)
  }

  /// 环境信息：版本带构建号和 Release / Dev、芯片、系统、语言，功能和插件分开、按侧栏顺序写 id；没有路径
  @Test func environmentListsOnlyVersionsAndFeatures() {
    let text = AboutTab.environment(
      version: "0.10.5", build: "1234", channel: "Release",
      system: OperatingSystemVersion(majorVersion: 27, minorVersion: 0, patchVersion: 1),
      chip: "Apple silicon", language: "zh-Hans",
      features: [.translate, .clipboard, .island, .notes])
    let lines = text.split(separator: "\n").map(String.init)
    #expect(lines.count == 6)
    #expect(
      lines[0].contains("0.10.5") && lines[0].contains("1234") && lines[0].contains("Release"))
    #expect(lines[1].contains("Apple silicon") && lines[2].contains("macOS 27.0.1"))
    #expect(lines[3].contains("zh-Hans"))
    #expect(lines[4].hasSuffix("clipboard, translate") && lines[5].hasSuffix("notes, island"))
    #expect(!text.contains("/"))
    // 一个插件都没添加
    #expect(
      AboutTab.environment(features: [.clipboard]).split(separator: "\n").last?.hasSuffix("-")
        == true)
  }

  /// 闪退后的「反馈」：标题带异常，正文是环境信息 + 异常和那一版 + 帧（「+」编码成 %2B，GitHub 不当空格）；
  /// 帧多到网址超长时从后往前砍；没闪退时和「反馈问题」一样
  @Test func feedbackCarriesCrash() throws {
    func items(_ url: URL) throws -> [String: String] {
      let components = try #require(URLComponents(url: url, resolvingAgainstBaseURL: false))
      #expect(components.host == "github.com")
      #expect(components.path == "/YyAdnBug/kitty-tools/issues/new")
      return Dictionary(
        uniqueKeysWithValues: (components.queryItems ?? []).map { ($0.name, $0.value ?? "") })
    }
    let summary = try #require(CrashReport.parse(Self.sample(), bundleID: Self.bundleID))
    let url = AboutTab.feedbackURL(version: "0.10.5", environment: "ENV", crash: summary)
    #expect(!url.absoluteString.contains("+"))
    let crash = try items(url)
    #expect(crash["title"] == "[macOS 0.10.5] EXC_BAD_ACCESS (SIGSEGV)")
    let body = try #require(crash["body"])
    #expect(body.hasPrefix("ENV\n\n"))
    #expect(body.contains("0.10.4 (1234)") && body.contains("objc_msgSend + 8"))
    #expect(body.contains("0xaa27c"))
    // 帧很长很多：砍到上限以内，至少还剩一帧
    let long = CrashReport.Summary(
      exception: "EXC_BREAKPOINT (SIGTRAP)", version: "0.10.4",
      frames: (0..<CrashReport.maxFrames).map {
        "\($0)  Kitty Tools  " + String(repeating: "泛型<", count: 40)
      })
    let cut = AboutTab.feedbackURL(version: "0.10.5", environment: "ENV", crash: long)
    #expect(cut.absoluteString.count <= AboutTab.maxURLLength)
    let kept = try #require(try items(cut)["body"])
    #expect(kept.contains("0  Kitty Tools") && !kept.contains("9  Kitty Tools"))
    // 没闪退
    let plain = try items(AboutTab.feedbackURL(version: "0.10.5", environment: "ENV"))
    #expect(plain["title"] == "[macOS 0.10.5] ")
    #expect(plain["body"]?.hasPrefix("ENV\n\n") == true)
    // 第七轮体检 U5：「拷贝崩溃信息」是同样的标题和正文，帧一帧不砍
    let copied = AboutTab.crashText(environment: "ENV", crash: long)
    #expect(copied.hasPrefix("[macOS \(AboutTab.version)] EXC_BREAKPOINT (SIGTRAP)\n\nENV\n\n"))
    #expect(copied.contains("9  Kitty Tools"))
  }
}
