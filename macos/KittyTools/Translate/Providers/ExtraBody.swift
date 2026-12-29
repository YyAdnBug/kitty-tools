// 自建 AI 服务的「附加请求参数」（2026-12-28，规则和 Windows 的 Core/ExtraBody.cs 一套，两边的导出文件能互相读）：用户自己写的
// 一段 JSON 对象，逐项并进请求体最外层，比如 {"temperature": 0.3}。纯函数，单测 ExtraBodyTests。
// - 只管请求体，不管请求头（头里常有密钥，得另外加密存）。
// - 和程序自己写的撞了听用户的：写了思考参数就不发关思考的档位，写了 max_tokens 就不发我们的上限（AIService.chat）；
//   只有 model、messages、stream、system 不让写。
// - 写错的不存：设置页沿用上一次写对的，说错在第几行第几个字。JSON 按标准来（不许注释、末尾逗号、重复的字段）——系统的
//   JSONSerialization 收末尾逗号、把重复的字段悄悄吞掉一个，所以自己扫一遍。
// - 发出去的是用户写的原文，不经过解析再编：0.3 解开再编会变成 0.29999999999999999。
// - 明文存在设置里，不进同步（TranslateServiceSync）；日志只记有几个字段。
// ponytail: 只并最外层，不逐层合（写了 thinking 就整个换成用户的）；真有人要改嵌套里的一项再说。

import Foundation

nonisolated struct ExtraBody: Equatable, Sendable {
  /// 用户写的那个对象，去掉了首尾空白（一定是 { … }，至少一个字段）
  let text: String
  /// 最外层的字段名
  let names: Set<String>

  /// 最多多少个字（按 UTF-16 数，同 Windows）
  static let maxLength = 4000
  /// 不让写的：换了就不是翻译了（模型在上面那一格填），或者读不了回来的内容（stream）
  static let reserved: Set = ["model", "messages", "stream", "system"]
  /// 各家管思考的字段：写了任何一个，程序就不发自己的关思考档位
  static let thinking: Set = [
    "thinking", "reasoning", "reasoning_effort", "enable_thinking", "thinking_budget",
    "chat_template_kwargs",
  ]
  /// 长文按用户写的上限切段时最少按这么多算：写得很小时按它切会切成几百段，宁可让卡片标「只翻了前一部分」
  static let minOutputTokens = 512

  enum Problem: Error, Equatable {
    /// 不是标准的 JSON：第几行、这一行第几个字附近（都从 1 数）
    case syntax(line: Int, column: Int)
    /// 是 JSON，但不是一个对象
    case notObject
    /// 写了程序自己填的字段
    case reserved(String)
    /// 同一层里同一个字段写了两遍：各家认第一个还是最后一个不一样
    case duplicate(String)
    case tooLong

    /// 设置页框下那一句
    var message: String {
      switch self {
      case .syntax(let line, let column):
        String(localized: "第 \(String(line)) 行第 \(String(column)) 个字附近写错了，不是正确的 JSON。")
      case .notObject: String(localized: "要写成花括号括起来的一个 JSON 对象。")
      case .reserved(let name): String(localized: "「\(name)」由程序填，不能写在这里。")
      case .duplicate(let name): String(localized: "「\(name)」写了两遍。")
      case .tooLong: String(localized: "太长了，最多 \(ExtraBody.maxLength) 个字。")
      }
    }
  }

  /// 读一段：空着、只写了 {} 是 nil（没有要加的），写错了抛哪里错
  static func read(_ raw: String?) throws(Problem) -> ExtraBody? {
    // 分两步换：Swift 里 \r\n 是一个字，正则 /\r\n?/ 按字比、匹配不到它
    let raw = (raw ?? "").replacing("\r\n", with: "\n").replacing("\r", with: "\n")
    let text = raw.trimmingCharacters(in: .whitespacesAndNewlines)
    guard !text.isEmpty else { return nil }
    guard raw.utf16.count <= maxLength else { throw .tooLong }
    var scan = Scan(bytes: Array(raw.utf8))
    do {
      try scan.document()
    } catch {
      let before = scan.bytes[..<min(error.at, scan.bytes.count)]
      let start = before.lastIndex(of: UInt8(ascii: "\n")).map { $0 + 1 } ?? 0
      throw .syntax(
        line: before.count { $0 == UInt8(ascii: "\n") } + 1,
        column: String(decoding: before[start...], as: UTF8.self).count + 1)
    }
    guard scan.isObject else { throw .notObject }
    if let name = scan.names.first(where: reserved.contains) { throw .reserved(name) }
    if let name = scan.duplicate { throw .duplicate(name) }
    return scan.names.isEmpty ? nil : ExtraBody(text: text, names: Set(scan.names))
  }

  /// 存进设置、导入的文件里真要用的：写对了的那一段；空着、写错了、只写了 {} 都是 nil
  static func cleaned(_ raw: String?) -> String? { (try? read(raw))?.text }

  /// 用户自己管思考
  var ownsThinking: Bool { !names.isDisjoint(with: Self.thinking) }

  /// 用户自己定输出上限（OpenAI 的推理模型只认 max_completion_tokens，和 max_tokens 一起带会被拒）。
  /// Anthropic 协议的 max_tokens 必填：只有写了它本身才算
  func ownsOutputLimit(_ aiProtocol: TranslateService.AIProtocol) -> Bool {
    names.contains("max_tokens")
      || aiProtocol != .anthropic && names.contains("max_completion_tokens")
  }

  /// 长文按多少 token 切段：用户写了上限就照他的，没写、写的不是正整数就照程序的
  func outputTokens(_ aiProtocol: TranslateService.AIProtocol, standard: Int?) -> Int? {
    guard ownsOutputLimit(aiProtocol) else { return standard }
    let fields = (try? JSONSerialization.jsonObject(with: Data(text.utf8))) as? [String: Any]
    let written = ["max_tokens", "max_completion_tokens"].firstNonNil { name in
      (fields?[name] as? Int).flatMap { $0 > 0 ? $0 : nil }
    }
    return written.map { max($0, Self.minOutputTokens) } ?? standard
  }

  /// 并进请求体最外层：同名的去掉我们的，用户写的原文接在后面
  func merged(into body: [String: Any]) -> Data? {
    let ours = body.filter { !names.contains($0.key) }
    guard !ours.isEmpty, let data = try? JSONSerialization.data(withJSONObject: ours) else {
      return nil
    }
    return data.dropLast() + Data(",".utf8) + Data(text.dropFirst().utf8)
  }

  /// 照 RFC 8259 扫一遍：错在第几个字节、最外层有哪些字段、有没有重复的
  private struct Scan {
    struct Stop: Error { let at: Int }

    let bytes: [UInt8]
    var isObject = false
    /// 最外层的字段，按写的先后
    var names: [String] = []
    var duplicate: String?
    private var index = 0

    init(bytes: [UInt8]) { self.bytes = bytes }

    private var next: UInt8? { index < bytes.count ? bytes[index] : nil }

    private mutating func take(_ character: Character) -> Bool {
      guard next == character.asciiValue else { return false }
      index += 1
      return true
    }

    private mutating func skipSpace() {
      while let next, [0x20, 0x09, 0x0A, 0x0D].contains(next) { index += 1 }
    }

    mutating func document() throws(Stop) {
      skipSpace()
      isObject = next == UInt8(ascii: "{")
      try value(depth: 1)
      skipSpace()
      guard next == nil else { throw Stop(at: index) }
    }

    private mutating func value(depth: Int) throws(Stop) {
      guard depth <= 64 else { throw Stop(at: index) }
      switch next.map({ Character(UnicodeScalar($0)) }) {
      case "{":
        index += 1
        try object(depth: depth)
      case "[":
        index += 1
        skipSpace()
        if take("]") { return }
        while true {
          try value(depth: depth + 1)
          skipSpace()
          if take("]") { return }
          guard take(",") else { throw Stop(at: index) }
          skipSpace()
        }
      case "\"": _ = try string()
      case "t": try word("true")
      case "f": try word("false")
      case "n": try word("null")
      default: try number()
      }
    }

    private mutating func object(depth: Int) throws(Stop) {
      var seen: Set<String> = []
      skipSpace()
      if take("}") { return }
      while true {
        guard next == UInt8(ascii: "\"") else { throw Stop(at: index) }
        let name = try string()
        if !seen.insert(name).inserted { duplicate = duplicate ?? name }
        if depth == 1 { names.append(name) }
        skipSpace()
        guard take(":") else { throw Stop(at: index) }
        skipSpace()
        try value(depth: depth + 1)
        skipSpace()
        if take("}") { return }
        guard take(",") else { throw Stop(at: index) }
        skipSpace()
      }
    }

    /// 停在开头的引号上。转义交给系统解（认得出「\ud800」这种半个字，停在这一段的开头）
    private mutating func string() throws(Stop) -> String {
      let start = index
      index += 1
      while let byte = next, byte != UInt8(ascii: "\"") {
        guard byte >= 0x20 else { throw Stop(at: index) }
        if byte == UInt8(ascii: "\\") {
          index += 1
          guard let escaped = next, "\"\\/bfnrtu".utf8.contains(escaped) else {
            throw Stop(at: index)
          }
        }
        index += 1
      }
      guard take("\"") else { throw Stop(at: index) }
      guard
        let text = try? JSONSerialization.jsonObject(
          with: Data(bytes[start..<index]), options: .fragmentsAllowed) as? String
      else { throw Stop(at: start) }
      return text
    }

    private mutating func word(_ word: String) throws(Stop) {
      for byte in word.utf8 {
        guard next == byte else { throw Stop(at: index) }
        index += 1
      }
    }

    private mutating func number() throws(Stop) {
      _ = take("-")
      if !take("0") { try digits() }
      if take(".") { try digits() }
      if take("e") || take("E") {
        if !take("+") { _ = take("-") }
        try digits()
      }
    }

    private mutating func digits() throws(Stop) {
      let start = index
      while let byte = next, (UInt8(ascii: "0")...UInt8(ascii: "9")).contains(byte) { index += 1 }
      guard index > start else { throw Stop(at: index) }
    }
  }
}
