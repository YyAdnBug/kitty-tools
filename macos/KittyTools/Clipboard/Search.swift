// 剪贴板搜索（纯函数，配单测）：空白分词，每个词都要命中（AND）；不区分大小写、全半角、变音符号。
// 只过滤、不排序（体检 A6）：结果保持复制时间新→旧，和没有搜索词时同一顺序、同样按天分组。
// 搜的字段：备注、片段的关键词、正文、图片文字、文件路径、来源 App（通用剪贴板过来的，存的字和显示的字都认）。
// 命中摘录（excerpt）：行标题和透镜正文从第一个命中处截取，调用方只对屏上可见的行算。
// 性能：每条先折叠成 UTF-8 字节（Key，由调用方缓存），之后每次搜索只做 memmem 字节查找。
// 直接用 range(of:options:) 做不区分大小写 / 全半角的比较，5000 条要 1 秒（M2 实测）。

import Foundation

nonisolated enum Search {
  struct Key: Sendable {
    /// 备注、关键词、正文、图片文字、文件路径、来源 App 折叠后用换行连起来（分词不含空白，不会跨字段命中）
    let bytes: [UInt8]
  }

  /// ponytail: 正文只索引前 2 万字，超长文本后面的内容搜不到；真有需要再改成分段索引
  static let maxIndexedCharacters = 20_000

  /// 搜索和预览高亮共用的比较口径
  static let options: String.CompareOptions = [
    .caseInsensitive, .diacriticInsensitive, .widthInsensitive,
  ]

  static func fold(_ text: String) -> [UInt8] {
    Array(
      text.precomposedStringWithCanonicalMapping.folding(options: options, locale: nil).utf8)
  }

  static func key(for item: ClipItem) -> Key {
    let fields =
      [
        item.note, item.keyword, item.text.map { String($0.prefix(maxIndexedCharacters)) },
        item.ocrText,
      ]
      + (item.filePaths ?? []).map(Optional.some)
      // 通用剪贴板过来的：存的是中文「其他设备」，英文界面里显示的那个也认
      + [item.sourceName, item.sourceTitle == item.sourceName ? nil : item.sourceTitle]
    return Key(bytes: fold(fields.compactMap { $0 }.joined(separator: "\n")))
  }

  /// 每个词都命中的条目，顺序不变。key 传缓存查找函数；不传则现算（单测用）
  static func filter(
    _ items: [ClipItem], query: String, key: (ClipItem) -> Key = Search.key(for:)
  ) -> [ClipItem] {
    let tokens = query.split(whereSeparator: \.isWhitespace).map { fold(String($0)) }
    guard !tokens.isEmpty else { return items }
    return items.filter { item in
      let bytes = key(item).bytes
      return tokens.allSatisfy { contains(bytes, $0) }
    }
  }

  static func tokens(_ query: String) -> [String] {
    query.split(whereSeparator: \.isWhitespace).map(String.init)
  }

  /// 各词第一次命中里最靠前的那个（比较口径同搜索）
  static func firstHit(in text: String, query: String) -> Range<String.Index>? {
    tokens(query).compactMap { text.range(of: $0, options: options) }
      .min { $0.lowerBound < $1.lowerBound }
  }

  /// 命中摘录：命中前留 before 个字、命中后留 after 个字，截掉的那头补「…」。
  /// 没有搜索词、没有命中，或命中就在开头 before 个字以内（照常从头显示就能看到）时返回 nil
  static func excerpt(of text: String, query: String, before: Int = 40, after: Int = 40)
    -> String?
  {
    guard let hit = firstHit(in: text, query: query),
      let start = text.index(hit.lowerBound, offsetBy: -before, limitedBy: text.startIndex),
      start > text.startIndex
    else { return nil }
    let end =
      text.index(hit.upperBound, offsetBy: after, limitedBy: text.endIndex) ?? text.endIndex
    return "…" + text[start..<end] + (end < text.endIndex ? "…" : "")
  }

  /// UTF-8 自同步：完整字符的字节序列只会在字符边界上匹配，字节查找等价于字符查找
  static func contains(_ haystack: [UInt8], _ needle: [UInt8]) -> Bool {
    firstOffset(of: needle, in: haystack) != nil
  }

  /// needle 在 haystack[from...] 里第一次出现的字节偏移（memmem；敏感文本过滤也用它找密钥前缀）
  static func firstOffset(of needle: [UInt8], in haystack: [UInt8], from: Int = 0) -> Int? {
    guard !needle.isEmpty, from >= 0, haystack.count - from >= needle.count else { return nil }
    return haystack.withUnsafeBytes { hay in
      needle.withUnsafeBytes { pattern in
        let base = hay.baseAddress! + from
        return memmem(base, hay.count - from, pattern.baseAddress, pattern.count).map {
          hay.baseAddress!.distance(to: UnsafeRawPointer($0))
        }
      }
    }
  }
}
