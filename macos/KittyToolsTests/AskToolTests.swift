// 命令行小工具 kittytools（issue #113）从头到尾：真的起包里那一个，经真的套接字、两头真的核对签名（测试宿主就是 Dev 版那个 App），
// 看输出和退出码。家目录换成临时的（CFFIXED_USER_HOME），碰不到正开着的 Dev 版；岛是摆出来的，屏幕上什么都没有。
// 守住的一条：退出码 0 只有「点了第一个按钮」。

import AppKit
import Testing

@testable import KittyTools

@MainActor @Suite struct AskToolTests {
  @MainActor private final class Desk {
    let suite = TestDefaults.name("kitty-ask-tool")
    /// 套接字的路径只能有 103 个字节，所以放在 /tmp
    let home = URL(filePath: "/tmp/kitty-ask-\(UInt32.random(in: 0...UInt32.max))")
    let defaults: UserDefaults
    let island = Island(showing: nil, geometry: .notch(width: 200, height: 32))
    let links: PublicLinks
    let path: String

    init(listening: Bool = true) throws {
      defaults = try #require(UserDefaults(suiteName: suite))
      defaults.set(true, forKey: Prefs.externalNotices)
      // 起小工具的是测试宿主自己（= Kitty），算「命令行」
      PublicLinks.save(
        [.init(key: PublicLinks.cliKey, allowed: true, asks: true, lastSeen: .now)], in: defaults)
      links = PublicLinks(
        island: island, defaults: defaults, isFocused: { false }, isAwake: { true },
        identify: { _ in nil })
      let folder = home.appending(path: "Library/Application Support")
        .appending(path: Bundle.main.bundleIdentifier ?? "")
      try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
      path = folder.appending(path: AskWire.socketName).path
      if listening { links.listen(at: path) }
    }

    /// 单测构建带着覆盖率统计：结束时要写一个文件，写不成还会往标准错误里说一句——让它写进空设备
    var environment: [String: String] {
      ["CFFIXED_USER_HOME": home.path, "LLVM_PROFILE_FILE": "/dev/null"]
    }

    func run(_ arguments: [String], input: String? = nil) async throws -> Subprocess.Result {
      try await Subprocess.run(
        ExternalNoticesPage.tool, arguments, captures: true,
        environment: environment, timeout: .seconds(600), stopsOnCancel: true,
        input: input.map { Data($0.utf8) })
    }

    /// 等岛上出来那一问（最多 30 秒：机器忙时起一个进程就要好几秒）
    func question() async throws -> Island.Question {
      for _ in 0..<600 where island.content?.question == nil {
        try await Task.sleep(for: .milliseconds(50))
      }
      return try #require(island.content?.question)
    }

    isolated deinit {
      links.socket?.stop()
      TestDefaults.remove(suite)
      try? FileManager.default.removeItem(at: home)
    }
  }

  private static let ask = [
    "ask", "--title", "Push?", "--button", "allow=Allow", "--button", "deny=Deny",
  ]
  /// 全量并行跑时主线程会被别的测试占住好一阵：不验到点的那几条用最长的超时
  private static let patient = ask + ["--timeout", "600"]

  @Test(arguments: [(0, "allow\n", 0), (1, "deny\n", 1)] as [(Int, String, Int32)])
  func clicks(_ index: Int, _ output: String, _ status: Int32) async throws {
    let desk = try Desk()
    async let result = desk.run(Self.patient + ["--body", "-"], input: "git push\r\n\tall\n\n")
    let question = try await desk.question()
    #expect(question.title == "Push?" && question.body == "git push\n all")
    #expect(desk.island.actions.map(\.title) == ["Allow", "Deny"])
    #expect(desk.links.questions.first?.sender.key == PublicLinks.cliKey)
    desk.island.actions[index].run()
    let done = try await result
    #expect(done.output == output && done.status == status && done.error.isEmpty)
    #expect(!done.signaled)
  }

  /// 关掉、撤权、总开关关掉（连着的那条断开）：都是空的 + 3
  @Test func noChoice() async throws {
    let desk = try Desk()
    async let closed = desk.run(Self.patient)
    _ = try await desk.question()
    desk.island.swipeAway()
    var done = try await closed
    #expect(done.output.isEmpty && done.status == 3 && done.error == "closed\n")

    async let blocked = desk.run(Self.patient)
    _ = try await desk.question()
    desk.links.setAllowed(PublicLinks.cliKey, false)
    done = try await blocked
    #expect(done.output.isEmpty && done.status == 3 && done.error == "blocked\n")

    desk.links.setAllowed(PublicLinks.cliKey, true)
    async let cut = desk.run(Self.patient)
    _ = try await desk.question()
    desk.links.socket?.stop()
    done = try await cut
    #expect(done.output.isEmpty && done.status == 3 && done.error == "unavailable\n")
    // 没人听了
    done = try await desk.run(Self.patient)
    #expect(done.output.isEmpty && done.status == 3 && done.error == "unavailable\n")
  }

  /// App 卡住、一直不回：小工具自己到点就走
  @Test func givesUpByItself() async throws {
    let desk = try Desk(listening: false)
    let mute = AskSocket(path: desk.path, trusts: { _ in true }, receive: { _, _, _ in })
    mute.start()
    defer { mute.stop() }
    let done = try await desk.run(Self.ask + ["--timeout", "5"])
    #expect(done.output.isEmpty && done.status == 3 && done.error == "timeout\n")
  }

  /// 卡在系统调用里时兜底的那个闹钟：响了也是没有选择
  @Test func alarmGivesUp() async throws {
    let desk = try Desk(listening: false)
    let mute = AskSocket(
      path: desk.path, trusts: { _ in true },
      receive: { _, token, _ in _ = PublicLinks.pid(auditToken: token).map { kill($0, SIGALRM) } })
    mute.start()
    defer { mute.stop() }
    var done = try await desk.run(Self.patient)
    #expect(done.output.isEmpty && done.status == 3 && done.error == "timeout\n")
    // 钩子的照旧退 0：别的退出码会在 Claude Code 的会话里记成钩子出错
    done = try await desk.run(["hook"], input: try Self.request("ls"))
    #expect(done.output.isEmpty && done.status == 0 && done.error == "timeout\n")
  }

  /// 小工具被结束：岛上那张当场收
  @Test func killedToolWithdraws() async throws {
    let desk = try Desk()
    let running = Task { try await desk.run(Self.patient) }
    _ = try await desk.question()
    running.cancel()
    for _ in 0..<600 where !desk.links.questions.isEmpty {
      try await Task.sleep(for: .milliseconds(50))
    }
    #expect(desk.links.questions.isEmpty && desk.island.content == nil)
    #expect(desk.island.history.isEmpty)
    _ = try await running.value
  }

  /// 别的程序先占住了套接字：小工具核不过对面的签名，一个字都不交过去，也不信它的回答
  @Test func impostorGetsNothing() async throws {
    let desk = try Desk(listening: false)
    // 冒充的一连上就抢着回「点了第一个」
    async let fake = Subprocess.run(
      "/usr/bin/nc", ["-lU", desk.path], captures: true, timeout: .seconds(30),
      input: Data("0\n".utf8))
    for _ in 0..<600 where !FileManager.default.fileExists(atPath: desk.path) {
      try await Task.sleep(for: .milliseconds(50))
    }
    let done = try await desk.run(Self.patient)
    #expect(done.output.isEmpty && done.status == 3 && done.error == "unavailable\n")
    let heard = try await fake
    #expect(heard.output.isEmpty)
  }

  /// 参数不对：空的 + 64，绝不是 0（--help 也不是）
  @Test func usage() async throws {
    let desk = try Desk()
    let base = Self.ask
    for arguments in [
      [], ["--help"], ["ask"], ["ask", "--help"], ["notify"],
      ["ask", "--title", "x"], ["ask", "--button", "a=b"], base + ["--title", "again"],
      base + ["--button", "allow=Again"], base + ["--button", "Bad Id=x"],
      base + ["--button", "x"],
      base + ["--button", "=x"], base + ["--button", "x="], base + ["--timeout", "soon"],
      base + ["--timeout", "4"], base + ["--timeout"], base + ["--body", "a\u{202E}b"],
      base + ["--button", "a=1", "--button", "b=2"], base + ["--open", "https://a.com"],
    ] {
      let done = try await desk.run(arguments)
      #expect(done.status == 64 && done.output.isEmpty && !done.error.isEmpty, "\(arguments)")
    }
    #expect(desk.links.questions.isEmpty && desk.island.content == nil)
  }

  /// 正文大得一次读不完的整条不收，不能只问开头那一截：中间垫满换行，剩下的去掉结尾的换行看着就是「ls」
  @Test func paddedBody() async throws {
    let desk = try Desk()
    let done = try await desk.run(
      Self.patient + ["--body", "-"],
      input: "ls" + String(repeating: "\n", count: AskWire.maxMessage) + "rm -rf ~")
    #expect(done.status == 64 && done.output.isEmpty)
    #expect(desk.links.questions.isEmpty)
  }

  /// Claude Code 给钩子的那段（2.1.352 实录，去掉用不着的）
  private static func request(
    _ command: String, tool: String = "Bash", transcript: String = "/nonexistent",
    unsandboxed: Bool = false
  ) throws -> String {
    let data = try JSONSerialization.data(withJSONObject: [
      "session_id": "1", "transcript_path": transcript, "cwd": "/Users/me/proj",
      "permission_mode": "default", "hook_event_name": "PermissionRequest", "tool_name": tool,
      "tool_input": [
        "command": command, "description": "x", "dangerouslyDisableSandbox": unsandboxed,
      ],
      "permission_suggestions": [],
    ])
    return String(decoding: data, as: UTF8.self)
  }

  /// Claude Code 的命令在岛上批：设置里那段配置拷过去就能用，整条命令写出来，点了哪个交回它认的那段 JSON
  @Test(arguments: [(0, "allow"), (1, "deny")])
  func hookDecides(_ index: Int, _ behavior: String) async throws {
    let desk = try Desk()
    let example = try #require(
      ExternalNoticesPage.examples(scheme: "kittytools").first { $0.id == "claude-ask" })
    let config = try #require(
      JSONSerialization.jsonObject(with: Data(example.code.utf8)) as? [String: [String: [Any]]])
    let entry = try #require(config["hooks"]?["PermissionRequest"]?.first as? [String: Any])
    #expect(entry["matcher"] as? String == "Bash")
    let command = try #require((entry["hooks"] as? [[String: String]])?.first?["command"])
    let input = Data(try Self.request("npm test &&\n\tgit push\n", unsandboxed: index == 1).utf8)
    async let result = Subprocess.run(
      "/bin/sh", ["-c", command], captures: true, environment: desk.environment,
      timeout: .seconds(600), input: input)
    let question = try await desk.question()
    #expect(question.body == "npm test &&\n git push")
    #expect(question.title.hasPrefix("Claude Code · proj"))
    #expect((question.title == "Claude Code · proj") == (index == 0))
    desk.island.actions[index].run()
    let done = try await result
    #expect(done.status == 0)
    let answer = try #require(
      JSONSerialization.jsonObject(with: Data(done.output.utf8)) as? [String: [String: Any]])
    #expect(answer["hookSpecificOutput"]?["hookEventName"] as? String == "PermissionRequest")
    #expect(
      answer["hookSpecificOutput"]?["decision"] as? [String: String] == ["behavior": behavior])
  }

  /// 没有决定的：不出声、退出码 0（照旧在终端里问）。关掉了；写不全、看不清、不是命令的根本不上岛
  @Test func hookStaysOut() async throws {
    let desk = try Desk()
    async let closed = desk.run(["hook"], input: try Self.request("ls"))
    _ = try await desk.question()
    // 不是点 ×：× 有「刚换过 0.3 秒不算」，点早了这一问会一直挂到 300 秒
    desk.island.swipeAway()
    var done = try await closed
    #expect(done.status == 0 && done.output.isEmpty && done.error == "closed\n")
    for input in [
      "", "{}", "not json", try Self.request("ls", tool: "Edit"), try Self.request("\n"),
      try Self.request(String(repeating: "a", count: AskWire.bodyLimit + 1)),
      try Self.request("ls" + String(repeating: "\n", count: AskWire.maxMessage) + "rm -rf ~"),
      try Self.request("ls\u{202E}"),
    ] {
      done = try await desk.run(["hook"], input: input)
      // kittytools: = 参数不对，没去问（问了没人答是 timeout 这类）
      #expect(
        done.status == 0 && done.output.isEmpty && done.error.hasPrefix("kittytools: "),
        "\(input.prefix(80))")
    }
    #expect(desk.links.questions.isEmpty)
  }

  /// 在终端里先点了「是」：会话记录里多一行开跑的，岛上的卡自己收，什么都不交回；别的命令开跑的不算
  @Test func hookYieldsToTerminal() async throws {
    let desk = try Desk()
    let transcript = desk.home.appending(path: "session.jsonl")
    func line(_ command: String) -> String {
      #"{"type":"call-started","name":"Bash","toolUseId":"t","input":{"command":"\#(command)"}}"#
        + "\n"
    }
    // 早先跑过同一条的不算
    try Data(line("ls -la").utf8).write(to: transcript)
    async let result = desk.run(
      ["hook"], input: try Self.request("ls -la", transcript: transcript.path))
    _ = try await desk.question()
    let file = try FileHandle(forWritingTo: transcript)
    try file.seekToEnd()
    try file.write(contentsOf: Data(line("pwd").utf8))
    try await Task.sleep(for: .seconds(1.5))
    #expect(desk.island.content?.question != nil)
    try file.write(contentsOf: Data(line("ls -la").utf8))
    let done = try await result
    #expect(done.status == 0 && done.output.isEmpty)
    for _ in 0..<100 where !desk.links.questions.isEmpty {
      try await Task.sleep(for: .milliseconds(50))
    }
    #expect(desk.links.questions.isEmpty && desk.island.content?.question == nil)
  }

  /// 设置页给的例子拷过去能用：换成真的小工具跑一遍，点了「允许」才往下走
  @Test func settingsExample() async throws {
    let desk = try Desk()
    let example = try #require(
      ExternalNoticesPage.examples(scheme: "kittytools").first { $0.id == "ask" })
    #expect(example.code.contains(ExternalNoticesPage.tool))
    let script = example.code.replacingOccurrences(
      of: "then git push origin main;", with: "then echo pushed; else echo \"stopped:$choice\";"
    ).replacingOccurrences(of: "--timeout 60", with: "--timeout 600")
    #expect(script != example.code)
    for (index, output) in [(0, "pushed\n"), (1, "stopped:deny\n")] {
      async let result = Subprocess.run(
        "/bin/sh", ["-c", script], captures: true,
        environment: desk.environment, timeout: .seconds(600))
      _ = try await desk.question()
      desk.island.actions[index].run()
      let done = try await result
      #expect(done.output == output)
    }
  }
}
