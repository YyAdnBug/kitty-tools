// 增量翻译的纯规则（2026-12-28 用户要的，规则和 Windows 的 Core/TranslateAppend.cs 一套）：浮窗原文那一排点亮「增量翻译」后，再划词、复制、
// 截图带来的新文字另起一段接在原文后面，整篇重新翻一遍（2026-12-30 用户改定；原来只翻新加的那段，译文看不到前后文）。
// 接长原文以后走的就是平常那条 TranslateCoordinator.start，没有第二套流程；每张卡只多记一个 earlier（上一次的译文），翻好以前先摆着它。
// 单测 TranslateAppendTests。
// ponytail: 整篇超过服务单次输出上限时 LongText 照旧切开分别翻，块和块之间看不到前后文；要改和 Windows 一起改（切块时带上前一块当上下文）。

import Foundation

nonisolated enum TranslateAppend {
  /// 新带来的一段怎么办
  enum Step: String {
    /// 接上，整篇重新翻
    case append
    /// 就是刚接上的那一段（同一段连着划了两次）：不再接
    case repeats
    /// 接上就超过一次能翻的上限了：不接，前面的不动
    case tooLong
  }

  /// 段和段之间空一行（同识字的分段）
  static let separator = "\n\n"

  /// 换行统一成 \n、去首尾空白：比较、接起来都按它
  private static func clean(_ text: String) -> String {
    text.replacing("\r\n", with: "\n").replacing("\r", with: "\n")
      .trimmingCharacters(in: .whitespacesAndNewlines)
  }

  /// 接上以后的原文；哪边空着就是另一边
  static func source(_ source: String, adding piece: String) -> String {
    [clean(source), clean(piece)].filter { !$0.isEmpty }.joined(separator: separator)
  }

  /// 原文的最后一段就是它
  static func repeats(_ source: String, _ piece: String) -> Bool {
    let added = clean(piece)
    let text = clean(source)
    return !added.isEmpty && (text == added || text.hasSuffix(separator + added))
  }

  /// 原文框空着时总是接（第一段自己太长由开会话那边说）
  static func step(_ source: String, adding piece: String, maxBytes: Int) -> Step {
    if repeats(source, piece) { return .repeats }
    if clean(source).isEmpty { return .append }
    return Self.source(source, adding: piece).utf8.count > maxBytes ? .tooLong : .append
  }

  /// 整篇重翻时卡片上摆哪一份：新的译文还没有上一次的长就先摆上一次的，不回到骨架、不变短；一样长了再换上，看着是接着往下出
  static func shown(_ earlier: String, _ latest: String) -> String {
    latest.utf16.count < earlier.utf16.count ? earlier : latest
  }
}
