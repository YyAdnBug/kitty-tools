// 增量翻译的纯规则（2026-12-28 用户要的，规则和 Windows 的 Core/TranslateAppend.cs 一套）：浮窗原文那一排点亮「增量翻译」后，再划词、复制、
// 截图带来的新文字另起一段接在原文后面，每家服务只翻还没翻的那一截、接在自己那张卡后面。单测 TranslateAppendTests。
// 一张卡记两样（TranslateCoordinator.Card）：settled（翻好的译文）和 covered（翻到原文的第几个字）；还没翻的就是原文从 covered 往后的
// 那一截——翻着的时候又接上来几段，翻完手头这一截再把剩下的一起翻；某一截没翻成，前面翻好的留着，重试只从断的地方接着翻。
// ponytail: 新的一截单独翻，前面几段的上下文不带给服务（省额度、快）；要前后用词一致按 ⌘R 整篇重翻。

import Foundation

nonisolated enum TranslateAppend {
  /// 新带来的一段怎么办
  enum Step: String {
    /// 接上，只翻新的
    case append
    /// 接上，但整篇重新翻：原文框还空着（这是第一段）、原文改过还没翻、或者前面那次是查词 / 讲解（出的不是译文）
    case restart
    /// 就是刚接上的那一段（同一段连着划了两次）：不再接
    case repeats
    /// 接上就超过一次能翻的上限了：不接，前面的不动
    case tooLong
  }

  /// 段和段之间空一行（同识字的分段）
  static let separator = "\n\n"

  /// 两段接起来；哪边空着就是另一边
  static func join(_ head: String, _ tail: String) -> String {
    head.isEmpty ? tail : tail.isEmpty ? head : head + separator + tail
  }

  /// 换行统一成 \n、去首尾空白：比较、接起来都按它
  private static func clean(_ text: String) -> String {
    text.replacing("\r\n", with: "\n").replacing("\r", with: "\n")
      .trimmingCharacters(in: .whitespacesAndNewlines)
  }

  /// 接上以后的原文
  static func source(_ source: String, adding piece: String) -> String {
    join(clean(source), clean(piece))
  }

  /// 原文的最后一段就是它
  static func repeats(_ source: String, _ piece: String) -> Bool {
    let added = clean(piece)
    let text = clean(source)
    return !added.isEmpty && (text == added || text.hasSuffix(separator + added))
  }

  /// translated：最近一次翻译的原文（没翻过是 nil）；continues：前面那次翻的能接着用（不是查词、讲解，也不是「原文太长」这类没翻的）
  static func step(
    _ source: String, adding piece: String, translated: String?, continues: Bool, maxBytes: Int
  ) -> Step {
    if repeats(source, piece) { return .repeats }
    if clean(source).isEmpty { return .restart }
    if Self.source(source, adding: piece).utf8.count > maxBytes { return .tooLong }
    let edited = clean(source) != translated.map(clean)
    return continues && !edited ? .append : .restart
  }

  /// 还没翻的那一截（covered：翻到第几个字）；都翻完了是空串。段间的空行不算进去
  static func pending(_ text: String, covered: Int) -> String {
    covered <= 0 ? text : text.dropFirst(covered).trimmingCharacters(in: .newlines)
  }

  /// 点「重试 / 重新翻译」时从头翻还是从断的地方接着翻：翻完了的（要一份新的）从头，没翻完的（出错、中断、还在翻）接着、前面翻好的不动
  static func retriesWhole(_ text: String, covered: Int) -> Bool { covered >= text.count }
}
