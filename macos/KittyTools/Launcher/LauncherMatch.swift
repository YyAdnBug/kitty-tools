// 启动器的匹配与排序（纯函数，配单测）。查询按空白分词，每个词都要命中某个名字（AND），各词取最好的一档、
// 整体取最差的那个词：完全相同 100 > 名字开头 80 > 词首 60 > 首字母缩写开头 50 > 子串 40。
// 缩写让 vsc 能搜到 Visual Studio Code；中文名另有拼音全拼和首字母。
// 最终分 = 匹配分 ×（1 + 0.5·f/(f+3) + a/(a+0.5)），f / a 是全局 / 同查询的使用分（两项都饱和：用得再多，加成最多 ×2.5）。
// 同查询那项 2026-11-10 从 a/(a+2) 改成 a/(a+0.5)：在同一个输入下选过一次（a = 1 → +0.67）就压过别的 App 平时用得再多
// （全局最多 +0.5）；原来要选三四次（论坛反馈「输 s 回车开了 Safari」，对标 Alfred 选过就绑定）。
// 同分时先按 priority，再按系统记的使用（LauncherItem.systemUse：刚装上、还没在本 App 里用过时也大致排对），再标题短的在前。

import Foundation

nonisolated enum LauncherMatch {
  /// 先合成再折叠：韩文、日文假名有「合成」「拆开」两种写法，字一样、字节不一样（对标排查 launcher-A5；Search.fold 同样）
  static func fold(_ text: String) -> String {
    text.precomposedStringWithCanonicalMapping.folding(options: Search.options, locale: nil)
  }

  /// 折叠过的字里有没有这一段：按 UTF-8 字节找（memmem）。两边都过同一个 fold，字一样字节就一样，结果和 Foundation 的
  /// StringProtocol.contains 相同（空串同它，算没有）；它逐个字素比、走 range(of:)，每打一个字要比几千次——2026-12-20
  /// sample 里占启动器搜索的 37%，独立小程序 2000 次 2.3 ms → 0.08 ms。只给折叠过的字用（没折叠的大小写、变音符号照字节比）
  static func contains(_ text: some StringProtocol, _ part: some StringProtocol) -> Bool {
    guard !part.isEmpty else { return false }
    let found = text.utf8.withContiguousStorageIfAvailable { haystack in
      part.utf8.withContiguousStorageIfAvailable { needle in
        memmem(haystack.baseAddress, haystack.count, needle.baseAddress, needle.count) != nil
      }
    }
    if let found = found ?? nil { return found }
    return text.utf8.firstRange(of: part.utf8) != nil
  }

  /// 首字母缩写：按空格 / 标点 / 驼峰分词取首字母（AppCleaner → ac，Visual Studio Code → vsc）
  static func initials(_ name: String) -> String {
    var result = ""
    var previous: Character?
    for character in name {
      let isWordChar = character.isLetter || character.isNumber
      let startsWord =
        isWordChar
        && (previous.map { !($0.isLetter || $0.isNumber) } ?? true
          || (character.isUppercase && previous?.isLowercase == true))
      if startsWord { result.append(character) }
      previous = character
    }
    return fold(result)
  }

  /// 查询切成词（和 score 同一种切法）：粗筛用
  static func tokens(_ query: String) -> [Substring] {
    fold(query.trimmingCharacters(in: .whitespaces)).split(whereSeparator: \.isWhitespace)
  }

  /// 粗筛：score > 0 的必要条件——每个词都是某个名字的子串，或者（≥ 2 个字时）某个首字母缩写的开头（整句的那次比较
  /// 命中时每个词也都是那个名字的子串）。不切词，比完整打分便宜得多：几千个书签 / 浏览历史先过一遍再排
  static func mayMatch(_ tokens: [Substring], _ item: LauncherItem) -> Bool {
    tokens.allSatisfy { token in
      item.names.contains { contains($0, token) }
        || (token.count >= 2 && item.initials.contains { $0.hasPrefix(token) })
    }
  }

  /// 书签、浏览历史、兜底搜索够不够长：至少 2 个字（1 个字母命中太多）；含中文（非 ASCII）时 1 个字就够
  /// （第四轮体检 U8，同文件搜索的 isTooShort）
  static func isLongEnough(_ query: String) -> Bool {
    let text = query.trimmingCharacters(in: .whitespaces)
    return text.count >= 2 || text.unicodeScalars.contains { !$0.isASCII }
  }

  /// 关键词提示行（open / find / quit… / kill / port / fy / 汇率）对上了没有。整个是关键词 = exact（排在最前面）；
  /// 关键词、中文叫法或它的全拼的开头 = partial（排在本地结果后面、兜底搜索前面）。英文至少 2 个字母，有汉字时 1 个字就算
  /// （isLongEnough）。中文叫法只算 partial：「退出」「翻译」也是本地结果（退出登录、输入翻译）要排的词，提示不抢第一行。
  /// 用户 2026-11-04：打「curr」「端口」就该提示（对标 Raycast 按命令标题匹配、Alfred 关键词打一半就出）。
  /// keywords / aliases 都写小写、不带空格
  enum PromptMatch { case exact, partial }

  static func promptMatch(_ query: String, keywords: [String], aliases: [String] = [])
    -> PromptMatch?
  {
    let text = fold(query).filter { !$0.isWhitespace }
    guard !text.isEmpty else { return nil }
    if keywords.contains(text) { return .exact }
    guard isLongEnough(text), (keywords + aliases).contains(where: { $0.hasPrefix(text) }) else {
      return nil
    }
    return .partial
  }

  /// 0 表示不匹配
  static func score(_ query: String, item: LauncherItem) -> Double {
    score(query, names: item.names, initials: item.initials)
  }

  /// 同上，只给名字和缩写（文件搜索在主线程外先挑一遍时还没有 LauncherItem，FileSearch.shortlist）
  static func score(_ query: String, names: [String], initials: [String]) -> Double {
    score(Query(query), names: names, initials: initials)
  }

  /// 折叠、切好的查询：对几百项各打一次分时（rank、设置项搜索）只做一次
  struct Query {
    let whole: String
    let tokens: [String]

    init(_ query: String) {
      whole = LauncherMatch.fold(query.trimmingCharacters(in: .whitespaces))
      tokens = whole.split(whereSeparator: \.isWhitespace).map(String.init)
    }
  }

  static func score(_ query: Query, names: [String], initials: [String]) -> Double {
    guard !query.whole.isEmpty else { return 0 }
    // 带空格的整句（「visual studio」）先整体比一次，再逐词比，取好的那个
    let perToken = query.tokens.map { tier($0, names, initials) }.min() ?? 0
    return query.tokens.count > 1 ? max(tier(query.whole, names, initials), perToken) : perToken
  }

  private static func tier(_ token: String, _ names: [String], _ initials: [String]) -> Double {
    var best: Double = 0
    for name in names {
      if name == token { return 100 }
      if name.hasPrefix(token) {
        best = max(best, 80)
      } else if best < 60, contains(name, token) {
        // 某个词以它开头 = 名字里一定有它：先看有没有再切词（每打一个字几百项、每项几个名字，原来每个都切一遍；2026-12-11
        // 用户说 0.11.0 启动器打字卡，sample 里这里占设置项搜索的大半）。已经有 60 分的不用再看
        let wordStart = name.split(whereSeparator: { !($0.isLetter || $0.isNumber) })
          .contains(where: { $0.hasPrefix(token) })
        best = max(best, wordStart ? 60 : 40)
      }
    }
    if best < 50, token.count >= 2, initials.contains(where: { $0.hasPrefix(token) }) {
      best = 50
    }
    return best
  }

  /// 同分时的先后（体检 B36）：系统命令最后。它的中文标题只有两三个字、英文名又在 names 里，只比标题长短的话
  /// 「sl」会把没用过的 Slack 排到「睡眠」后面，↩ 下去电脑就睡了。内置动作「退出 Kitty Tools」（MenuExtra.quit）
  /// 同理：↩ 不确认，「退出」「qu」同分时要排在「全部退出」、QuickTime Player 后面。状态屏的各个状态也一样：
  /// ↩ 下去键盘鼠标就被拦住了（它们的英文名首字母 ss 还和 System Settings 撞）
  /// 脚本命令同理（2026-11-07 拍板 C1）：↩ 就跑，同分时排在 App、内置动作后面
  static func priority(_ item: LauncherItem) -> Int {
    item.kind == .system || item.kind == .script || (item.kind == .action && item.target == "quit")
      || item.isStatusPreset ? 1 : 0
  }

  /// 匹配分乘上使用加成（启动器、启动台、文件搜索同一个公式）
  static func weighted(_ match: Double, global f: Double, query a: Double) -> Double {
    match * (1 + 0.5 * f / (f + 3) + a / (a + 0.5))
  }

  /// 匹配、加使用加成、排序；同分先按 priority（系统命令、退出本 App 最后），再按系统记的使用多的在前，再标题短的在前，再按原顺序
  static func rank(
    _ items: [LauncherItem], query: String, boost: (LauncherItem) -> (global: Double, query: Double)
  ) -> [LauncherItem] {
    let prepared = Query(query)
    return items.enumerated().compactMap { index, item -> (LauncherItem, Double, Int)? in
      let match = score(prepared, names: item.names, initials: item.initials)
      guard match > 0 else { return nil }
      let (f, a) = boost(item)
      return (item, weighted(match, global: f, query: a), index)
    }
    .sorted {
      if $0.1 != $1.1 { return $0.1 > $1.1 }
      let (a, b) = (priority($0.0), priority($1.0))
      if a != b { return a < b }
      if $0.0.systemUse != $1.0.systemUse { return $0.0.systemUse > $1.0.systemUse }
      if $0.0.title.count != $1.0.title.count { return $0.0.title.count < $1.0.title.count }
      return $0.2 < $1.2
    }
    .map(\.0)
  }
}
