// 命令行小工具 kittytools（issue #113 第二步，PLAN §10「外部的提问」），嵌在 App 的 Contents/Helpers/ 里：别的程序运行它、等着，
// 岛上出一张带按钮的卡片，你点了哪个，它就把那个按钮的编号打出来、退出。
//
//   kittytools ask --title "Run this?" --body "git push" --button allow="Allow" --button deny="Deny" --timeout 60
//
// 输出（**发布后只加不改**，别人的脚本写死了它）：
//   点了第一个按钮  标准输出是它的编号，退出码 0
//   点了别的按钮    标准输出是它的编号，退出码 1
//   没有选择        标准输出是空的，退出码 3，标准错误是一个词（AskWire.Refusal）
//   参数不对        标准输出是空的，退出码 64，标准错误说哪里不对
//
//   kittytools hook    Claude Code 的 PermissionRequest 钩子（设置里「更多例子」那段填的就是它）：从标准输入读它要跑哪条命令，岛上
//                      整条写出来问「允许 / 拒绝」，点了就按它的格式回一段 JSON；别的一律不出声、退出码 0 = 照旧在终端里问（见下面「钩子」）
// **退出码 0 只有「点了第一个按钮」这一种**（用法、出错都不是 0）：脚本常写 `if kittytools ask …; then`，别的都不能走进去。
//
// 参数谁都能给，所以它不打开网址、不运行任何东西（文件只有 hook 看一眼 Claude Code 自己的会话记录，读到什么都不往外说），自己也没有任何授权；只把字转给包着它的那个 App，两头核对签名
// （LocalPeer）。App 没开着时不去打开它，当场算没有选择。报错是英文的：给写脚本的人看，不进界面。
// AskWire、LocalPeer 和 App 编的是同一个文件。

import Darwin
import Foundation

#if DEBUG
  let app = "com.yy.kitty-tools.native.dev"
#else
  let app = "com.yy.kitty-tools.native"
#endif

let isHook = CommandLine.arguments.dropFirst() == ["hook"]

/// 钩子没有决定时一律退 0、标准输出空着：别的退出码会在它的会话里记一条「钩子出错」
func quit(_ code: Int32, _ message: String) -> Never {
  FileHandle.standardError.write(Data((message + "\n").utf8))
  exit(isHook ? 0 : code)
}

func none(_ refusal: AskWire.Refusal) -> Never { quit(3, refusal.rawValue) }

func wrong(_ problem: String) -> Never {
  quit(
    64,
    """
    kittytools: \(problem)
    usage: kittytools ask --title TEXT [--body TEXT|-] --button ID=TEXT [--button ID=TEXT …] [--timeout SECONDS]
           kittytools hook < the JSON Claude Code gives a PermissionRequest hook
    """)
}

/// 结尾的换行（$(…)、管道带来的）、Windows 的换行、tab：样子不变，先收拾掉；别的看不见的字符整条不收（AskWire.problem）。空的是 nil
func tidy(_ text: String) -> String? {
  let text = text.replacingOccurrences(of: "\r\n", with: "\n").replacingOccurrences(
    of: "\t", with: " "
  )
  .trimmingCharacters(in: .newlines)
  return text.isEmpty ? nil : text
}

// MARK: 钩子

/// Claude Code 从标准输入给的（https://code.claude.com/docs/en/hooks 的 PermissionRequest）。只认「要跑一条命令」：改文件、别的工具
/// 在卡片上写不全要做什么，照旧在终端里问
struct HookInput: Decodable {
  struct Tool: Decodable {
    let command: String
    /// 这一次不进沙盒跑：比平时多得多的权力，标题里要写出来
    let dangerouslyDisableSandbox: Bool?
  }
  let hookEventName: String
  let toolName: String
  let toolInput: Tool
  let cwd: String?
  let transcriptPath: String?

  /// 它的键是 hook_event_name 这种写法
  static var decoder: JSONDecoder {
    let decoder = JSONDecoder()
    decoder.keyDecodingStrategy = .convertFromSnakeCase
    return decoder
  }

  /// 岛上问的那一句；字跟 App 的界面语言（没单独选过就是系统的）
  var wire: AskWire {
    let languages = CFPreferencesCopyAppValue("AppleLanguages" as CFString, app as CFString)
    let chinese = (languages as? [String])?.first?.hasPrefix("zh") == true
    var title = "Claude Code"
    if let cwd { title += " · " + URL(filePath: cwd).lastPathComponent }
    if toolInput.dangerouslyDisableSandbox == true {
      title += chinese ? "（不进沙盒）" : " (no sandbox)"
    }
    return AskWire(
      title: title, body: tidy(toolInput.command),
      buttons: chinese ? ["允许", "拒绝"] : ["Allow", "Deny"], timeout: 300)
  }
}

/// 在终端里先答了没有。终端里的选单和岛上的卡片是同时出来的：在那边点「不」，Claude Code 会结束这个进程；点「是」它不会，只在会话记录
/// 里立刻添一行 call-started（2.1.352 实测，文档没写），里面是那条命令——看到了就收，不然卡片一直挂着、还挡住下一条命令的
// ponytail: 认不出（换了格式、子代理的命令没有这一行）时卡片挂到你关掉或者到点；那时改成按 tool_use_id 找它的结果
struct Answered {
  let path: String
  let command: String
  private var seen: UInt64

  init?(_ input: HookInput) {
    guard let path = input.transcriptPath, let size = Self.size(path) else { return nil }
    self.path = path
    command = input.toolInput.command
    seen = size
  }

  private static func size(_ path: String) -> UInt64? {
    var info = stat()
    return stat(path, &info) == 0 && info.st_mode & S_IFMT == S_IFREG ? UInt64(info.st_size) : nil
  }

  /// 从问的那一刻起新添的整行里找
  mutating func check() -> Bool {
    guard let size = Self.size(path), size > seen, let file = FileHandle(forReadingAtPath: path),
      (try? file.seek(toOffset: seen)) != nil,
      let data = try? file.read(upToCount: 4 << 20),
      let end = data.lastIndex(of: UInt8(ascii: "\n"))
    else { return false }
    seen += UInt64(end + 1)
    struct Line: Decodable {
      struct Input: Decodable { let command: String? }
      let type: String
      let input: Input?
    }
    return data[..<end].split(separator: UInt8(ascii: "\n")).contains {
      guard let line = try? JSONDecoder().decode(Line.self, from: $0) else { return false }
      return line.type == "call-started" && line.input?.command == command
    }
  }
}

// MARK: 参数

let wire: AskWire
/// 按钮的编号，留在这边（App 只回第几个）；钩子的是 decision 里的 behavior
var ids: [String] = []
var answered: Answered?
if isHook {
  guard
    let input = try? HookInput.decoder.decode(
      HookInput.self, from: FileHandle.standardInput.readDataToEndOfFile()),
    input.hookEventName == "PermissionRequest", input.toolName == "Bash"
  else { wrong("not a PermissionRequest for Bash") }
  wire = input.wire
  // 没有命令的卡片点下去就是瞎批
  guard wire.body != nil else { wrong("the command is empty") }
  ids = ["allow", "deny"]
  answered = Answered(input)
} else {
  var arguments = CommandLine.arguments.dropFirst()
  guard arguments.popFirst() == "ask" else { wrong("the commands are ask and hook") }
  var given: [String: String] = [:]
  var buttons: [String] = []
  while let name = arguments.popFirst() {
    guard ["--title", "--body", "--button", "--timeout"].contains(name) else {
      wrong("unknown argument \(name)")
    }
    guard let value = arguments.popFirst() else { wrong("\(name) needs a value") }
    if name == "--button" {
      guard let cut = value.firstIndex(of: "=") else { wrong("--button is ID=TEXT") }
      let id = String(value[..<cut])
      guard (1...32).contains(id.utf8.count),
        id.utf8.allSatisfy({
          (UInt8(ascii: "a")...UInt8(ascii: "z")).contains($0)
            || (UInt8(ascii: "0")...UInt8(ascii: "9")).contains($0) || $0 == UInt8(ascii: "-")
            || $0 == UInt8(ascii: "_")
        })
      else { wrong("a button's ID is 1 to 32 of a-z 0-9 - _") }
      guard !ids.contains(id) else { wrong("two buttons have the same ID") }
      ids.append(id)
      buttons.append(String(value[value.index(after: cut)...]))
    } else {
      guard given.updateValue(value, forKey: name) == nil else { wrong("\(name) is given twice") }
    }
  }
  guard let title = given["--title"] else { wrong("--title is missing") }
  guard let timeout = Int(given["--timeout"] ?? "60") else { wrong("--timeout is not a number") }
  var body = given["--body"]
  if body == "-" {
    // 从标准输入读：不出现在进程列表里。多读一个字节：放不下的整条不收，不悄悄丢掉后半截——中间垫满换行时，剩下的开头去掉结尾的
    // 换行以后看着是完整的一条
    let data = (try? FileHandle.standardInput.read(upToCount: AskWire.maxMessage + 1)) ?? Data()
    guard data.count <= AskWire.maxMessage else {
      wrong("--body is longer than \(AskWire.bodyLimit)")
    }
    guard let text = String(data: data, encoding: .utf8) else { wrong("--body is not UTF-8") }
    body = text
  }
  wire = AskWire(title: title, body: body.flatMap(tidy), buttons: buttons, timeout: timeout)
}
if let problem = wire.problem { wrong(problem) }
guard let message = wire.message else { wrong("the text is too large") }

// MARK: 问

// App 自己会按时回「timeout」；多等 1 秒兜着它卡住的时候，再晚来的回答一律不算
let deadline = ContinuousClock.now + .seconds(wire.timeout) + .seconds(1)
// 等回答那一段自己看时间；连、核签名、发出去这几步卡在系统调用里时靠闹钟兜底，照样算没有选择
signal(SIGALRM) { _ in
  write(STDERR_FILENO, "timeout\n", 8)
  _exit(isHook ? 0 : 3)
}
alarm(UInt32(wire.timeout + 2))
let path = URL.applicationSupportDirectory
  .appending(path: app).appending(path: AskWire.socketName).path
let link = socket(AF_UNIX, SOCK_STREAM, 0)
var on: Int32 = 1
setsockopt(link, SOL_SOCKET, SO_NOSIGPIPE, &on, socklen_t(MemoryLayout<Int32>.size))
guard link >= 0, let address = LocalPeer.address(path),
  LocalPeer.with(address, { connect(link, $0, $1) }) == 0,
  // 对面真的是 Kitty Tools 才把问题交过去、才信它的回答
  let token = LocalPeer.token(of: link), LocalPeer.signed(auditToken: token, as: app)
else { none(.unavailable) }
var rest = message
while !rest.isEmpty {
  let sent = rest.withUnsafeBytes { send(link, $0.baseAddress!, $0.count, 0) }
  if sent < 0, errno == EINTR { continue }
  guard sent > 0 else { none(.unavailable) }
  rest = rest.dropFirst(sent)
}
var answer: [UInt8] = []
while answer.last != UInt8(ascii: "\n") {
  let left = (deadline - .now) / .milliseconds(1)
  guard left > 0 else { none(.timeout) }
  var waiting = pollfd(fd: link, events: Int16(POLLIN), revents: 0)
  // 钩子每半秒看一眼终端里答了没有
  let ready = poll(&waiting, 1, Int32((answered == nil ? left : min(left, 500)).rounded(.up)))
  if ready < 0, errno == EINTR { continue }
  // 0 = 到点了，回到上面再看一眼时间
  if ready == 0 {
    if answered?.check() == true { none(.closed) }
    continue
  }
  guard ready > 0 else { none(.unavailable) }
  var bytes = [UInt8](repeating: 0, count: 64)
  let count = recv(link, &bytes, bytes.count, 0)
  if count < 0, errno == EINTR { continue }
  // 没说完就断了：App 退出、关了总开关
  guard count > 0, answer.count < 64 else { none(.unavailable) }
  answer += bytes.prefix(count)
}
guard ContinuousClock.now < deadline else { none(.timeout) }
let line = String(decoding: answer.dropLast(), as: UTF8.self)
if let index = ids.indices.first(where: { AskWire.Answer.button($0).line == line }) {
  guard isHook else {
    print(ids[index])
    exit(index == 0 ? 0 : 1)
  }
  print(
    """
    {"hookSpecificOutput":{"hookEventName":"PermissionRequest","decision":{"behavior":"\(ids[index])"}}}
    """)
  exit(0)
}
none(AskWire.Refusal(rawValue: line) ?? .unavailable)
