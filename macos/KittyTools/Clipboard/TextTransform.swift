// 剪贴板 ⌘K「转换 ▸」（第七轮体检 N1；对标那类工具通用动作里的大小写转换、改写）：一条文字能换成的几种样子——
// 大小写、空白、繁简、URL、Base64、JSON。纯函数，配单测（TextTransformTests）；面板只列给出来的那几项，选了把结果当新文字粘贴。
// 只给这一条用得上的：解不出来的（不是合法 Base64、解出来不是文字、不是 JSON、URL 解码没变化）、换完和原文一样的都不给。
// 「转换 ›」那一行出不出现不用真转（Base64 编码对任何非空的字都成立，`offers`），子列表真进去了才算（评审：250 KB 的中文
// 转一遍要 65 ms，不能每次开 ⌘K、每画一行右键菜单都算）。不做自定义转换、正则（拍板）。

import Foundation

nonisolated enum TextTransform: CaseIterable, Sendable {
  case uppercase, lowercase, capitalized
  case tidy, oneLine
  case simplified, traditional
  case urlEncode, urlDecode
  case base64Encode, base64Decode
  case prettyJSON, compactJSON

  /// ponytail: 超过 64 KB 的文字不给转换——进子列表时要把每一项都真转一遍（主线程，结果按条目缓存；64 KB 的中文繁简两遍
  /// 约 18 ms）。要放开就改成只判断便宜的几项、选了再转
  static let maxBytes = 64 * 1024

  /// 「转换 ›」那一行给不给：不是空的、不太长就给（至少有「Base64 编码」），不用真转
  static func offers(_ text: String) -> Bool { !text.isEmpty && text.utf8.count <= maxBytes }

  var title: LocalizedStringResource {
    switch self {
    case .uppercase: "大写"
    case .lowercase: "小写"
    case .capitalized: "首字母大写"
    case .tidy: "去掉首尾空白和空行"
    case .oneLine: "合成一行"
    case .simplified: "繁体转简体"
    case .traditional: "简体转繁体"
    case .urlEncode: "URL 编码"
    case .urlDecode: "URL 解码"
    case .base64Encode: "Base64 编码"
    case .base64Decode: "Base64 解码"
    case .prettyJSON: "JSON 排版"
    case .compactJSON: "JSON 压成一行"
    }
  }

  var symbol: String {
    switch self {
    // 不用 textformat 那一族：它们跟着系统语言画成「大」「小」「格式」，和别的行的图标对不齐
    case .uppercase: "capslock.fill"
    case .lowercase: "capslock"
    case .capitalized: "shift"
    case .tidy: "eraser.line.dashed"
    case .oneLine: "arrow.right.to.line"
    case .simplified, .traditional: "character.zh"
    case .urlEncode: "percent"
    case .urlDecode: "link"
    case .base64Encode: "number"
    case .base64Decode: "doc.plaintext"
    case .prettyJSON: "curlybraces"
    case .compactJSON: "rectangle.compress.vertical"
    }
  }

  /// 子列表里的分节（中间画发丝线）：大小写 | 空白 | 繁简 | URL | Base64 | JSON
  var section: Int {
    switch self {
    case .uppercase, .lowercase, .capitalized: 0
    case .tidy, .oneLine: 1
    case .simplified, .traditional: 2
    case .urlEncode, .urlDecode: 3
    case .base64Encode, .base64Decode: 4
    case .prettyJSON, .compactJSON: 5
    }
  }

  /// 这段文字用得上的几项和换出来的字，按 allCases 的顺序
  static func results(for text: String) -> [(transform: TextTransform, text: String)] {
    guard offers(text) else { return [] }
    return allCases.compactMap { transform in transform.apply(to: text).map { (transform, $0) } }
  }

  /// 换出来的字；用不上（解不出来，或者和原文一样）是 nil
  func apply(to text: String) -> String? {
    let result: String? =
      switch self {
      case .uppercase: text.uppercased()
      case .lowercase: text.lowercased()
      case .capitalized: text.capitalized
      case .tidy: Self.tidied(text)
      case .oneLine: Self.oneLine(text)
      case .simplified:
        Self.hasHan(text) ? text.applyingTransform(.init("Hant-Hans"), reverse: false) : nil
      case .traditional:
        Self.hasHan(text) ? text.applyingTransform(.init("Hans-Hant"), reverse: false) : nil
      case .urlEncode: text.addingPercentEncoding(withAllowedCharacters: Self.unreserved)
      case .urlDecode: text.removingPercentEncoding
      case .base64Encode: Data(text.utf8).base64EncodedString()
      case .base64Decode: Self.base64Decoded(text)
      case .prettyJSON: Self.json(text, pretty: true)
      case .compactJSON: Self.json(text, pretty: false)
      }
    // 按字节比：String 的 == 按 Unicode 等价，组合字符换了写法也算「一样」
    guard let result, !result.utf8.elementsEqual(text.utf8) else { return nil }
    return result
  }

  /// 每行去掉首尾空白、去掉空行（缩进也去掉：要留缩进的代码别用它）
  static func tidied(_ text: String) -> String {
    text.split(whereSeparator: \.isNewline).map { $0.trimmingCharacters(in: .whitespaces) }
      .filter { !$0.isEmpty }.joined(separator: "\n")
  }

  /// 几行接成一行：和识字、翻译的「接行」同一个规则（OCR.joinLine：中日文之间直接连、别的加空格、断开的单词接回去）；
  /// 本来就只有一行（空行不算）的不给
  static func oneLine(_ text: String) -> String? {
    let lines = text.split(whereSeparator: \.isNewline)
    return lines.count > 1 ? OCR.joinLine(lines) : nil
  }

  /// 有没有汉字：没有的不跑繁简转换（ICU 的转写不便宜）
  private static func hasHan(_ text: String) -> Bool {
    text.unicodeScalars.contains {
      switch $0.value {
      case 0x3400...0x4DBF, 0x4E00...0x9FFF, 0xF900...0xFAFF, 0x20000...0x3134F: true
      default: false
      }
    }
  }

  /// URL 编码只留 RFC 3986 的不保留字符（同 encodeURIComponent，整个网址也会编成一段）
  private static let unreserved = CharacterSet(
    charactersIn: "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~")

  /// Base64 解出来的文字：认换行折开的、网址安全的（- _）、没补 = 的；中间有空格、解出来不是 UTF-8、
  /// 带换行和制表以外的控制字符的都不算。普通的词和数字很多也是「合法的 Base64」（评审拿词典试：acme、academy 这类 1330 个词、
  /// 0–99999 里 1040 个数），所以还要：没补 = 的至少 8 个字、大小写混着，解出来的每个字都像人写的（isReadable）
  static func base64Decoded(_ text: String) -> String? {
    // 先扫一遍字节：有字母表和空白以外的就不是（大段普通文字当场返回，不拼不解）
    guard text.utf8.allSatisfy(isBase64Byte) else { return nil }
    var code = text.trimmingCharacters(in: .whitespacesAndNewlines).filter { !$0.isNewline }
    // 没补 = 的要至少 8 个字，而且第一个字后面有大写字母：真的 Base64 几乎总是大小写混着的，英文词、数字不是
    // （词典里的词解出来的乱码有的全是能打出来的字，光看解出来的样子拦不住）
    let padded = code.hasSuffix("=")
    guard
      padded ? code.count >= 4 : code.count >= 8 && code.dropFirst().contains(where: \.isUppercase),
      code.count % 4 != 1
    else { return nil }
    code = code.replacing("-", with: "+").replacing("_", with: "/")
    code += String(repeating: "=", count: (4 - code.count % 4) % 4)
    guard let data = Data(base64Encoded: code), let decoded = String(data: data, encoding: .utf8),
      decoded.unicodeScalars.allSatisfy(isReadable)
    else { return nil }
    return decoded
  }

  /// 解出来像人写的字：ASCII 能打出来的字和换行制表、西欧文字的带音标字母、中日韩的字和标点、常用标点（JSON、JWT 的载荷
  /// 也算）。别的一个都不收（控制字符、阿拉伯文、希伯来文、国际音标……）：拿词典试，词解出来的乱码几乎都夹着它们
  /// （「acerbity」→「iǫn+r」）。ponytail: 俄文、希腊文的 Base64 也认不出来，要认就把它们的区段加进来、再拿词典试一遍误认
  private static func isReadable(_ scalar: Unicode.Scalar) -> Bool {
    switch scalar.value {
    case 0x09, 0x0A, 0x0D, 0x20...0x7E, 0xA0...0x17F, 0x2000...0x206F, 0x20AC, 0x3000...0x30FF,
      0x3400...0x4DBF, 0x4E00...0x9FFF, 0xAC00...0xD7AF, 0xF900...0xFAFF, 0xFF00...0xFFEF:
      true
    default: false
    }
  }

  private static func isBase64Byte(_ byte: UInt8) -> Bool {
    switch byte {
    case UInt8(ascii: "A")...UInt8(ascii: "Z"), UInt8(ascii: "a")...UInt8(ascii: "z"),
      UInt8(ascii: "0")...UInt8(ascii: "9"):
      true
    default: "+/-_= \t\n\r".utf8.contains(byte)
    }
  }

  /// JSON 排版 / 压成一行：顶层要是对象或数组。不经 JSONSerialization 写回去（评审：它把 0.1 写成 0.10000000000000001、
  /// 1e3 写成 1000，重复的键只留一个，键的顺序也丢了——粘出去的值被悄悄改了）：只让它验一遍是合法的 JSON，再按原文的字节
  /// 重排——字符串（连转义）、数字、true / false / null 原样照抄，只换结构符号 {}[],: 旁边的空白；排版缩进两格、冒号后一个空格，
  /// 空的 {} [] 不拆开。和原文一样（已经排好 / 已经是一行）的照常不给
  static func json(_ text: String, pretty: Bool) -> String? {
    guard let first = text.first(where: { !$0.isWhitespace }), first == "{" || first == "[",
      (try? JSONSerialization.jsonObject(with: Data(text.utf8))) != nil
    else { return nil }
    let bytes = Array(text.utf8)
    let isSpace = { (byte: UInt8) in " \t\n\r".utf8.contains(byte) }
    var out: [UInt8] = []
    out.reserveCapacity(bytes.count * 2)
    var depth = 0
    func newline() {
      guard pretty else { return }
      out.append(UInt8(ascii: "\n"))
      out.append(contentsOf: repeatElement(UInt8(ascii: " "), count: depth * 2))
    }
    var index = 0
    var inString = false
    var escaped = false
    while index < bytes.count {
      let byte = bytes[index]
      index += 1
      if inString {
        out.append(byte)
        if escaped {
          escaped = false
        } else if byte == UInt8(ascii: "\\") {
          escaped = true
        } else if byte == UInt8(ascii: "\"") {
          inString = false
        }
        continue
      }
      if isSpace(byte) { continue }
      out.append(byte)
      switch byte {
      case UInt8(ascii: "\""): inString = true
      case UInt8(ascii: "{"), UInt8(ascii: "["):
        var next = index
        while next < bytes.count, isSpace(bytes[next]) { next += 1 }
        // 空的：} 和 ] 正好比 { [ 大 2
        if next < bytes.count, bytes[next] == byte + 2 {
          out.append(bytes[next])
          index = next + 1
        } else {
          depth += 1
          newline()
        }
      case UInt8(ascii: "}"), UInt8(ascii: "]"):
        out.removeLast()
        depth -= 1
        newline()
        out.append(byte)
      case UInt8(ascii: ","): newline()
      case UInt8(ascii: ":") where pretty: out.append(UInt8(ascii: " "))
      default: break
      }
    }
    return String(decoding: out, as: UTF8.self)
  }
}
