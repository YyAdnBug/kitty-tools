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
// **退出码 0 只有「点了第一个按钮」这一种**（用法、出错都不是 0）：脚本常写 `if kittytools ask …; then`，别的都不能走进去。
//
// 参数谁都能给，所以它不读文件、不打开网址、不运行任何东西，自己也没有任何授权；只把字转给包着它的那个 App，两头核对签名
// （LocalPeer）。App 没开着时不去打开它，当场算没有选择。报错是英文的：给写脚本的人看，不进界面。
// AskWire、LocalPeer 和 App 编的是同一个文件。

import Darwin
import Foundation

#if DEBUG
  let app = "com.yy.kitty-tools.native.dev"
#else
  let app = "com.yy.kitty-tools.native"
#endif

func quit(_ code: Int32, _ message: String) -> Never {
  FileHandle.standardError.write(Data((message + "\n").utf8))
  exit(code)
}

func none(_ refusal: AskWire.Refusal) -> Never { quit(3, refusal.rawValue) }

func wrong(_ problem: String) -> Never {
  quit(
    64,
    """
    kittytools: \(problem)
    usage: kittytools ask --title TEXT [--body TEXT|-] --button ID=TEXT [--button ID=TEXT …] [--timeout SECONDS]
    """)
}

// MARK: 参数

var arguments = CommandLine.arguments.dropFirst()
guard arguments.popFirst() == "ask" else { wrong("the only command is ask") }
var given: [String: String] = [:]
var buttons: [(id: String, text: String)] = []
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
    guard !buttons.contains(where: { $0.id == id }) else { wrong("two buttons have the same ID") }
    buttons.append((id, String(value[value.index(after: cut)...])))
  } else {
    guard given.updateValue(value, forKey: name) == nil else { wrong("\(name) is given twice") }
  }
}
guard let title = given["--title"] else { wrong("--title is missing") }
guard let timeout = Int(given["--timeout"] ?? "60") else { wrong("--timeout is not a number") }
var body = given["--body"]
if body == "-" {
  // 从标准输入读：不出现在进程列表里
  let data = (try? FileHandle.standardInput.read(upToCount: AskWire.maxMessage)) ?? Data()
  guard let text = String(data: data, encoding: .utf8) else { wrong("--body is not UTF-8") }
  body = text
}
// 结尾的换行（$(…)、管道带来的）、Windows 的换行、tab：样子不变，先收拾掉；别的看不见的字符整条不收
body = body?.replacingOccurrences(of: "\r\n", with: "\n").replacingOccurrences(of: "\t", with: " ")
  .trimmingCharacters(in: .newlines)
if body?.isEmpty == true { body = nil }
let wire = AskWire(title: title, body: body, buttons: buttons.map(\.text), timeout: timeout)
if let problem = wire.problem { wrong(problem) }
guard let message = wire.message else { wrong("the text is too large") }

// MARK: 问

// App 自己会按时回「timeout」；多等 1 秒兜着它卡住的时候，再晚来的回答一律不算
let deadline = ContinuousClock.now + .seconds(timeout) + .seconds(1)
// 等回答那一段自己看时间；连、核签名、发出去这几步卡在系统调用里时靠闹钟兜底，照样算没有选择
signal(SIGALRM) { _ in
  write(STDERR_FILENO, "timeout\n", 8)
  _exit(3)
}
alarm(UInt32(timeout + 2))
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
  let ready = poll(&waiting, 1, Int32(left.rounded(.up)))
  if ready < 0, errno == EINTR { continue }
  // 0 = 到点了，回到上面再看一眼时间
  if ready == 0 { continue }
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
if let index = buttons.indices.first(where: { AskWire.Answer.button($0).line == line }) {
  print(buttons[index].id)
  exit(index == 0 ? 0 : 1)
}
none(AskWire.Refusal(rawValue: line) ?? .unavailable)
