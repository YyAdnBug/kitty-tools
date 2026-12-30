// 截图翻译盖回原图时不翻的字（2026-12-30）：网址、邮箱、@账号。整段只有它们的不发请求、图上留原文；夹在句子里的先照常翻，
// 译文里原样还在就行，少了、被改了的才把它们拆出来、只翻中间的字再拼回去（AppDelegate.translateBatch）。
// 不往原文里塞占位符：每家服务对占位符的处理都不一样（加空格、换成全角、翻掉），拆开翻不看服务的脸色。
// ponytail: 只认英文字母的 @账号（「@张三你好」分不出名字到哪为止）；网址被识字拆出空格的那种只认得出空格前面那半截
import Foundation

nonisolated enum KeptText {
  /// 一段字按「要原样留着的」和别的切开，按顺序接起来就是原文
  struct Piece: Equatable {
    let text: String
    let isKept: Bool
  }

  static func pieces(of text: String) -> [Piece] {
    var pieces: [Piece] = []
    var start = text.startIndex
    func add(_ range: Range<String.Index>, kept: Bool) {
      if !range.isEmpty { pieces.append(Piece(text: String(text[range]), isKept: kept)) }
    }
    for match in pattern.matches(in: text, range: NSRange(text.startIndex..., in: text)) {
      guard var range = Range(match.range, in: text) else { continue }
      // 句末的标点、括号不算网址的
      while let last = text[range].last, ".,;:!?)]}'*".contains(last) {
        range = range.lowerBound..<text.index(before: range.upperBound)
      }
      add(start..<range.lowerBound, kept: false)
      add(range, kept: true)
      start = range.upperBound
    }
    add(start..<text.endIndex, kept: false)
    return pieces
  }

  /// 译文里每个要留的都还在：换回原文的大小写交回；少了哪个是 nil（同一个出现两次就得有两处）
  static func restored(_ pieces: [Piece], in translation: String) -> String? {
    var result = translation
    // 译文的语序会变，长的先找（短的可能是长的一截）；找过的位置不能再算一次，所以换成记号再一起换回来
    let kept = pieces.filter(\.isKept).map(\.text).sorted { $0.count > $1.count }
    for (index, text) in kept.enumerated() {
      guard let range = result.range(of: text, options: .caseInsensitive) else { return nil }
      result.replaceSubrange(range, with: "\u{E000}\(index)\u{E001}")
    }
    for (index, text) in kept.enumerated() {
      result = result.replacingOccurrences(of: "\u{E000}\(index)\u{E001}", with: text)
    }
    return result
  }

  /// 网址（带 http 的，或者常见后缀的域名）、邮箱、@账号（含 @types/node 这样的包名）
  /// 前面紧挨着字母数字的是一个词的后半截，不算
  private static let pattern = try! NSRegularExpression(
    pattern: #"(?<![A-Za-z0-9_@.\-])(?:"#
      + [
        #"https?://[!#-;=?-~]+"#, #"[A-Za-z0-9._%+\-]+@(?:[A-Za-z0-9\-]+\.)+[A-Za-z]{2,}"#,
        #"@[A-Za-z0-9_][A-Za-z0-9_.\-]*(?:/[A-Za-z0-9_.\-]+)?"#,
        #"(?:[A-Za-z0-9\-]+\.)+(?:com|cn|net|org|io|dev|app|ai|co|me|gov|edu|info|xyz|tv|cc|jp|uk|de)(?![A-Za-z0-9])(?:[/?#][!#-;=?-~]*)?"#,
      ].joined(separator: "|") + ")")
}
