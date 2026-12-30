// 一键打码（2026-11-12 拍板 C5）：打码工具托盘上的「自动」。识出选区里的字（OCR.boxes），在每一行里找手机号、邮箱、
// 银行卡号、身份证号，各加一块打码标注（普通标注，能挪、能删、能 ⌘Z）。这里是找哪几段、换成哪几块的纯函数，配单测；
// 识字在 OCR，什么时候跑、结果落进标注列表归 SelectionView / ScrollCanvas。
// 密钥（2026-12-30）：固定开头的（sk-、ghp_、AKIA、AIza、JWT…）、Bearer 后面的、「API Key:」这类标签后面的；还有要看上下几行
// 的三种（matches）——折到下一行的后半截、标签和值被识字分成左右两块的、私钥块的正文。规矩另写一份、不用 ClipboardFilter 那份：
// 识字会把 0 认成 O、l 认成 1，夹进 ø 和西里尔字母，还会少认一个字，按密钥的准确长度比会漏；那边认错了是丢掉一条剪贴板历史，
// 得严，这边只是多盖一块。
// 只认格式明确的几类，宁可漏也不乱打：卡号 15–19 位、按卡组织号段开头、过 Luhn，身份证号的地区码、出生日期、
// 校验位都对得上——单靠 Luhn / 校验位，时间戳、订单号、雪花 ID 一成上下会碰巧过（评审随机实测）。
// 认出来的几段互相重叠时合成一段（隐私功能，宁可多盖，不能丢掉一段把号码露出半截）。

import CoreGraphics
import Foundation

enum Redaction {
  /// 识字认出的一行：文字 + 行框（像素，原点左下）
  struct Row: Sendable {
    let text: String
    let box: CGRect
  }

  /// 整块图里每一行要打码的那几段（和 rows 一一对应）：一行里就认得出的（ranges），加上要看上下几行才认得出的密钥。
  /// 识字在主线程外跑，它跟着在那里调
  nonisolated static func matches(in rows: [Row]) -> [[Range<String.Index>]] {
    var found = rows.map { ranges(in: $0.text) }
    for index in rows.indices {
      let text = rows[index].text
      // 私钥块：从 BEGIN 那行往下，一行行都是密文就盖，到 END 或别的字为止。横线识字常吃掉几根，不数它
      if let begin = matches(privateKeyHeader, in: text).first {
        if begin.upperBound < text.endIndex {  // .env 里整块写成一行的
          found[index].append(begin.upperBound..<text.endIndex)
        }
        var current = index
        while let next = rowBelow(current, in: rows), isKeyBody(rows[next].text) {
          found[next].append(rows[next].text.startIndex..<rows[next].text.endIndex)
          current = next
        }
        continue
      }
      // 折行：密钥一直写到行尾，下一行又不比这行宽，接着的那一截也盖
      if secrets(in: text).last?.upperBound == text.endIndex {
        var current = index
        while let next = rowBelow(current, in: rows),
          rows[next].box.maxX <= rows[current].box.maxX + rows[current].box.height,
          let rest = wrappedSecret(in: rows[next].text)
        {
          found[next].append(rest)
          guard rest.upperBound == rows[next].text.endIndex else { break }
          current = next
        }
      }
      // 设置页、表格：标签和值隔得远，识字分成左右两块
      if !matches(secretLabel, in: text).isEmpty, let value = rowBeside(index, in: rows),
        !matches(secretValue, in: rows[value].text).isEmpty, hasLetterAndDigit(rows[value].text)
      {
        found[value].append(rows[value].text.startIndex..<rows[value].text.endIndex)
      }
    }
    return found.map(merged)
  }

  /// 一行字里要打码的那几段（按出现顺序，重叠的合成一段）
  nonisolated static func ranges(in text: String) -> [Range<String.Index>] {
    var found = secrets(in: text)
    func add(_ range: Range<String.Index>) { found.append(range) }
    for match in text.matches(of: email) where !isAssetName(match.output) { add(match.range) }
    for match in text.matches(of: idNumber)
    where startsClean(match.range, in: text, letters: true) && isIDNumber(String(match.output)) {
      add(match.range)
    }
    for match in text.matches(of: cardNumber) where startsClean(match.range, in: text) {
      if isCardNumber(match.output.compactMap(\.wholeNumberValue)) { add(match.range) }
    }
    for match in text.matches(of: mobile) where startsClean(match.range, in: text) {
      add(match.range)
    }
    return merged(found)
  }

  nonisolated private static func merged(
    _ found: [Range<String.Index>]
  ) -> [Range<String.Index>] {
    var merged: [Range<String.Index>] = []
    for range in found.sorted(by: { $0.lowerBound < $1.lowerBound }) {
      if let last = merged.last, last.overlaps(range) {
        merged[merged.count - 1] = last.lowerBound..<max(last.upperBound, range.upperBound)
      } else {
        merged.append(range)
      }
    }
    return merged
  }

  /// 一行里的密钥（按出现顺序）：固定开头的、Bearer 和标签后面的。都要有数字，免得盖掉连字符英文
  nonisolated private static func secrets(in text: String) -> [Range<String.Index>] {
    let known = matches(knownSecret, in: text).filter {
      startsClean($0, in: text, letters: true) && text[$0].contains(where: \.isNumber)
    }
    let labeled = matches(labeledSecret, in: text, group: 1).filter { hasLetterAndDigit(text[$0]) }
    return merged(known + labeled)
  }

  /// 折到下一行的那一截：行首一整串（后面是行尾、空格或引号），字母数字都有、或者大写跟在小写后面（最后剩的几个字常常没有
  /// 数字）。「PORT=8080」「README.md」「Copied」都不像
  nonisolated private static func wrappedSecret(in text: String) -> Range<String.Index>? {
    guard let range = matches(secretTail, in: text, group: 1).first else { return nil }
    let tail = text[range]
    let camel = zip(tail, tail.dropFirst()).contains { $0.isLowercase && $1.isUppercase }
    return camel || hasLetterAndDigit(tail) ? range : nil
  }

  /// 私钥块的正文：去掉空格、引号、「\n」以后 8 个字以上，全是字母、数字、+ / =
  nonisolated private static func isKeyBody(_ text: String) -> Bool {
    let body = text.filter { !$0.isWhitespace && !"\"'\\,".contains($0) }
    return body.count >= 8
      && body.unicodeScalars.allSatisfy {
        $0.value < 0x530
          && ($0.properties.isAlphabetic || "0123456789+/=".unicodeScalars.contains($0))
      }
  }

  nonisolated private static func hasLetterAndDigit(_ text: some StringProtocol) -> Bool {
    text.contains(where: \.isLetter) && text.contains(where: \.isNumber)
  }

  /// 正下面那一行：左右有重叠，上下最多隔一行高
  nonisolated private static func rowBelow(_ index: Int, in rows: [Row]) -> Int? {
    let box = rows[index].box
    return rows.indices.filter {
      let other = rows[$0].box
      return other.midY < box.minY && box.minY - other.maxY <= box.height
        && other.minX < box.maxX && other.maxX > box.minX
    }.max { rows[$0].box.midY < rows[$1].box.midY }
  }

  /// 同一行右边最近的那一块
  nonisolated private static func rowBeside(_ index: Int, in rows: [Row]) -> Int? {
    let box = rows[index].box
    return rows.indices.filter {
      let other = rows[$0].box
      return other.minX >= box.maxX && abs(other.midY - box.midY) <= 0.5 * box.height
    }.min { rows[$0].box.minX < rows[$1].box.minX }
  }

  /// 银行卡号：15–19 位，开头是卡组织的号段（3 开头的运通 / JCB / 大来、4 Visa、5 万事达、6 银联 / 发现，2221–2720 的
  /// 万事达新号段），过 Luhn。2 开头的日期式订单号、1 开头的时间戳都不认
  nonisolated static func isCardNumber(_ digits: [Int]) -> Bool {
    guard (15...19).contains(digits.count), let first = digits.first else { return false }
    let prefix = digits.prefix(4).reduce(0) { $0 * 10 + $1 }
    guard (3...6).contains(first) || (2221...2720).contains(prefix) else { return false }
    return passesLuhn(digits)
  }

  /// 图片资源名（icon@2x.png、AppIcon@3x.png）长得像邮箱：@ 后面是「数字 + x」的不算
  nonisolated private static func isAssetName(_ text: Substring) -> Bool {
    guard let at = text.firstIndex(of: "@") else { return false }
    let domain = text[text.index(after: at)...].prefix { $0 != "." }
    return domain.count >= 2 && domain.last == "x" && domain.dropLast().allSatisfy(\.isNumber)
  }

  /// 识字给的框（归一化、原点左下，相对识字的那块图）换成视图里的打码框：铺到 area（那块图在视图里的位置）上，
  /// 四周各放 3 点（框贴着字，留点边才盖得严），再夹回 area 里；已经被某块打码整个盖住的不要（连按两下不叠两层）。
  /// ponytail: 只按「整个盖住」去重，和已有打码只部分重叠的照样加一块；要合并就按并集重算
  static func areas(
    _ boxes: [CGRect], in area: CGRect, existing: [Annotation]
  ) -> [CGRect] {
    let covered = existing.compactMap { annotation -> CGRect? in
      if case .mosaic(let rect) = annotation.shape { rect } else { nil }
    }
    var result: [CGRect] = []
    for box in boxes {
      let text = CGRect(
        x: area.minX + box.minX * area.width, y: area.minY + box.minY * area.height,
        width: box.width * area.width, height: box.height * area.height)
      // 字框本身不到 2 点的是识错的碎渣；放了边、夹回区域后太窄的（字压在区域边上）也不要
      guard text.width >= 2, text.height >= 2 else { continue }
      let rect = text.insetBy(dx: -3, dy: -3).intersection(area)
      guard !rect.isNull, rect.width >= 3, rect.height >= 3,
        !(covered + result).contains(where: { $0.contains(rect) })
      else { continue }
      result.append(rect)
    }
    return result
  }

  /// 前面不紧挨着数字（letters：也不挨着字母）：Swift 的正则不支持往回看，匹配完再查前一个字
  nonisolated private static func startsClean(
    _ range: Range<String.Index>, in text: String, letters: Bool = false
  ) -> Bool {
    guard range.lowerBound > text.startIndex else { return true }
    let previous = text[text.index(before: range.lowerBound)]
    return !(previous.isASCII && (previous.isNumber || letters && previous.isLetter))
  }

  /// Luhn 校验（银行卡号）：从右往左每隔一位乘 2，各位相加能被 10 整除
  nonisolated static func passesLuhn(_ digits: [Int]) -> Bool {
    var sum = 0
    for (index, digit) in digits.reversed().enumerated() {
      let value = index.isMultiple(of: 2) ? digit : digit * 2
      sum += value > 9 ? value - 9 : value
    }
    return !digits.isEmpty && sum.isMultiple(of: 10)
  }

  /// 18 位身份证号（GB 11643）：地区码首位 1–8，第 7–14 位是 1900 年到今年之间真有的日子，
  /// 校验位对（前 17 位乘权重求和模 11，对应 1 0 X 9 8 7 6 5 4 3 2）
  nonisolated static func isIDNumber(_ text: String) -> Bool {
    let characters = Array(text.uppercased())
    guard characters.count == 18, let region = characters[0].wholeNumberValue,
      (1...8).contains(region), isBirthday(String(characters[6..<14]))
    else { return false }
    let weights = [7, 9, 10, 5, 8, 4, 2, 1, 6, 3, 7, 9, 10, 5, 8, 4, 2]
    var sum = 0
    for (character, weight) in zip(characters.prefix(17), weights) {
      guard let digit = character.wholeNumberValue else { return false }
      sum += digit * weight
    }
    return Array("10X98765432")[sum % 11] == characters[17]
  }

  /// yyyyMMdd 是不是 1900 年到今年之间真有的一天（按公历，不管时区）
  nonisolated private static func isBirthday(_ text: String) -> Bool {
    guard let value = Int(text) else { return false }
    let (year, month, day) = (value / 10000, value / 100 % 100, value % 100)
    var calendar = Calendar(identifier: .gregorian)
    calendar.timeZone = TimeZone(identifier: "UTC")!
    let thisYear = calendar.component(.year, from: .now)
    guard (1900...thisYear).contains(year),
      let date = calendar.date(from: DateComponents(year: year, month: month, day: day))
    else { return false }
    let back = calendar.dateComponents([.year, .month, .day], from: date)
    return back.year == year && back.month == month && back.day == day
  }

  // Regex 不是 Sendable，存成静态常量过不了 Swift 6 的并发检查，每次现做一个（同 OCR.wordPattern）

  nonisolated private static var email: Regex<Substring> {
    /[A-Za-z0-9._%+\-]+@[A-Za-z0-9\-]+(?:\.[A-Za-z0-9\-]+)*\.[A-Za-z]{2,}/
  }

  /// 中国大陆手机号：1 开头 11 位，可带 +86，可按 3-4-4 用空格或横线隔开；前后不能紧挨别的数字（前面见 startsClean）
  nonisolated private static var mobile: Regex<Substring> {
    /(?:\+?86[ \-]?)?1[3-9][0-9](?:[ \-]?[0-9]{4}){2}(?![0-9])/
  }

  nonisolated private static var idNumber: Regex<Substring> {
    /[0-9]{17}[0-9Xx](?![0-9A-Za-z])/
  }

  /// 卡号的写法：连着写 15–19 位，或四位一组用空格 / 横线隔开（最后一组 1–4 位）；后面不能紧挨数字（前面见 startsClean）。
  /// 不许任意两位之间都能断开：不然一行里按空格分组的两个手机号会被连成一串「卡号」
  nonisolated private static var cardNumber: Regex<Substring> {
    /(?:[0-9]{15,19}|[0-9]{4}(?:[ \-][0-9]{4}){2,3}(?:[ \-][0-9]{1,4})?)(?![0-9])/
  }

  // 找密钥的几条。用 NSRegularExpression、编一次留着：一屏几百行、每行好几条，Swift 的 Regex 要多花零点几秒

  nonisolated private static func matches(
    _ pattern: NSRegularExpression, in text: String, group: Int = 0
  ) -> [Range<String.Index>] {
    pattern.matches(in: text, range: NSRange(text.startIndex..., in: text))
      .compactMap { Range($0.range(at: group), in: text) }
  }

  /// 密钥里的字：识字会夹进带变音的拉丁字母和西里尔字母（ø、у），也算；汉字不算
  nonisolated private static let letters = #"A-Za-z0-9_\-.\u00C0-\u024F\u0370-\u052F"#

  /// 固定开头的密钥：OpenAI / Anthropic、Stripe、GitHub、Slack、GitLab、npm、Hugging Face、Google、JWT，AWS 的 Access Key ID
  nonisolated private static let knownSecret = try! NSRegularExpression(
    pattern: "(?:sk-|[sr]k_(?:live|test)_|gh[a-z]_|github_pat_|xox[a-z]-|glpat-|npm_|hf_|AIza|eyJ)["
      + letters + "]{16,}|A[KS]IA[A-Z0-9]{12,}")

  /// 说明是密钥的标签：API Key、access_token、AWS_SECRET_ACCESS_KEY…（「API Ke」是识字吃掉了最后一个字）
  nonisolated private static let label =
    #"(?i:(?:api|access|secret|private|client|auth|app|signing|encryption)[ _\-]?(?:access[ _\-]?)?(?:key?|token|secret)|token|secret)"#
  nonisolated private static let value = "[" + letters + "+/=~]{16,}"

  /// 标签（后面有冒号、等号，或者隔着空格）和 Bearer 后面的那一串（第 1 组）
  nonisolated private static let labeledSecret = try! NSRegularExpression(
    pattern: "(?:" + label + #"["'”’]?(?:\s*[:=：]\s*["'“‘]?|\s+)|(?i:bearer)\s+)("# + value + ")")

  /// 整行只有标签（行首可以有别的字）
  nonisolated private static let secretLabel = try! NSRegularExpression(
    pattern: label + #"["'”’]?\s*[:=：]?\s*$"#)

  /// 整行只有一串值
  nonisolated private static let secretValue = try! NSRegularExpression(
    pattern: #"^["'“‘]?"# + value + #"["'”’]?,?$"#)

  /// 行首的一整串（第 1 组），后面是行尾、空格或引号
  nonisolated private static let secretTail = try! NSRegularExpression(
    pattern: #"^\s*(["# + letters + #"+/~]{6,}={0,2})(?=$|[\s"'”’,])"#)

  nonisolated private static let privateKeyHeader = try! NSRegularExpression(
    pattern: #"BEGIN (?:[A-Z]+ ){0,2}PRIVATE KEY[\s\-\u2010-\u2015]*"#)
}
