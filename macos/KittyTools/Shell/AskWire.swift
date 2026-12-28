// 别的程序带按钮问你一句（issue #113 第二步，PLAN §10「外部的提问」）：App 和包里的命令行小工具（kittytools ask）之间的约定。
// **两个 target 编的是同一个文件**（工程里 KittyTools 文件夹的 membershipExceptions），不抄两份。只放纯函数，配单测 AskWireTests。
//
// 小工具连上 App 的套接字、各自核过对方的签名，发一行 JSON（AskWire），等一行回答：点了第几个按钮（"0"…），或者一个词
// （Refusal，没有选择）。按钮的编号留在小工具里，不交给 App。听着的那一头在 Shell/AskSocket.swift，问不问、排队、
// 上岛在 Shell/PublicLinks+Ask.swift。
//
// 字太长、有看不见的字符时**整条不收，不截短**（和 NotifyLink.clean 相反）：批准一条命令时，看不到的那一截可能正是要紧的。
// 小工具先查一遍（好告诉调用方哪里不对），App 收到后按不可信输入再查一遍。

import Foundation

nonisolated struct AskWire: Codable, Equatable, Sendable {
  var title: String
  var body: String?
  /// 按钮上的字，第一个是「同意」那一类（小工具只对它返回 0）
  var buttons: [String]
  /// 多少秒没点算没有选择（从发出时算，排队、第一次问你允不允许也算在里面）
  var timeout: Int

  /// 没有选择的几种。词发布后只加不改；认不出的词调用方一律当没有选择
  enum Refusal: String, CaseIterable, Sendable {
    /// 到点没点
    case timeout
    /// 你关掉了（×、上滑、Esc）
    case closed
    /// 这个来源没被允许，或者问着时被撤了
    case blocked
    /// 排满了、问得太频繁
    case busy
    /// Kitty 没开、连不上、专注模式、锁屏熄屏
    case unavailable
  }

  enum Answer: Equatable, Sendable {
    case button(Int)
    case none(Refusal)

    /// 发给小工具的那一行（不带换行）
    var line: String {
      switch self {
      case .button(let index): String(index)
      case .none(let refusal): refusal.rawValue
      }
    }
  }

  /// 一条消息（连结尾的换行）最多多少字节
  static let maxMessage = 8192
  static let titleLimit = 80
  static let bodyLimit = 300
  static let bodyLines = 6
  static let buttonCount = 1...3
  static let buttonLimit = 12
  static let timeouts = 5...600
  /// 套接字在数据目录里叫什么
  static let socketName = "ask.sock"

  /// 哪里不对（给写脚本的人看的英文，不进界面）；nil = 能收
  var problem: String? {
    if title.allSatisfy(\.isWhitespace) { return "--title is empty" }
    if title.count > Self.titleLimit { return "--title is longer than \(Self.titleLimit)" }
    if !Self.isPlain(title) { return "--title has a line break or an invisible character" }
    if let body {
      if body.count > Self.bodyLimit { return "--body is longer than \(Self.bodyLimit)" }
      if body.split(separator: "\n", omittingEmptySubsequences: false).count > Self.bodyLines {
        return "--body has more than \(Self.bodyLines) lines"
      }
      if !Self.isPlain(body, lines: true) { return "--body has an invisible character" }
    }
    if !Self.buttonCount.contains(buttons.count) { return "give 1 to 3 --button" }
    for text in buttons {
      if text.allSatisfy(\.isWhitespace) { return "a button has no text" }
      if text.count > Self.buttonLimit {
        return "a button's text is longer than \(Self.buttonLimit)"
      }
      if !Self.isPlain(text) { return "a button's text has an invisible character" }
    }
    if Set(buttons).count != buttons.count { return "two buttons have the same text" }
    if !Self.timeouts.contains(timeout) {
      return "--timeout is \(Self.timeouts.lowerBound) to \(Self.timeouts.upperBound) seconds"
    }
    return nil
  }

  /// 每个字都看得见：控制字符（换行按 lines）、格式字符（改文字方向的、零宽的）、行 / 段分隔符、系统不画的填充字符都不行；
  /// emoji 里连接用的 U+200D、变体选择符照收；一个字上最多叠 4 个附加符号（再多会画到上下几行上）
  static func isPlain(_ text: String, lines: Bool = false) -> Bool {
    text.allSatisfy { character in
      if character == "\n" { return lines }
      let scalars = Array(character.unicodeScalars)
      var marks = 0
      for (index, scalar) in scalars.enumerated() {
        let properties = scalar.properties
        switch properties.generalCategory {
        case .control, .lineSeparator, .paragraphSeparator: return false
        case .nonspacingMark, .enclosingMark: marks += 1
        default: break
        }
        if scalar == "\u{200D}" {
          guard index > 0, index + 1 < scalars.count, scalars[index + 1].properties.isEmoji else {
            return false
          }
        } else if scalar == "\u{FE0F}" || scalar == "\u{FE0E}" {
          guard scalars[0].properties.isEmoji else { return false }
        } else if properties.generalCategory == .format || properties.isDefaultIgnorableCodePoint {
          return false
        }
      }
      return marks <= 4
    }
  }

  /// 编成一行（结尾带换行）；太大是 nil
  var message: Data? {
    guard var data = try? JSONEncoder().encode(self) else { return nil }
    data.append(UInt8(ascii: "\n"))
    return data.count <= Self.maxMessage ? data : nil
  }

  /// 收到的一行（不带换行）；拆不开、有哪里不对都是 nil
  init?(message: Data) {
    guard message.count < Self.maxMessage,
      let wire = try? JSONDecoder().decode(Self.self, from: message), wire.problem == nil
    else { return nil }
    self = wire
  }

  init(title: String, body: String?, buttons: [String], timeout: Int) {
    self.title = title
    self.body = body
    self.buttons = buttons
    self.timeout = timeout
  }
}
