// 启动器里一句话建提醒（PLAN §10「提醒」D2、D3）：「提醒 10分钟 喝水」「tx 明天9点 交周报」「提醒 下午3点半 开会」。
// 纯函数，单测锁住（ReminderTests）。关键词「提醒」「tx」「remind」后面要有空格（「提醒事项」这类 App 名照常搜得到；
// 这三个词也不能再当网页搜索的关键词，WebSearch.reservedKeywords）。
// 认的写法：
// - 多久之后：10分钟 / 10分 / 10m / 半小时 / 一刻钟 / 1小时 / 1.5小时 / 1个半小时 / 1小时20分 / 2h，后面可带「后 / 以后 / 之后」；
// - 哪天：今天 / 明天 / 后天 / 大后天、今晚 / 明晚 / 今早 / 明早、周五 / 星期五 / 礼拜五（今天就是周五而时间还没过就是今天，
//   否则下一个）、下周一、12月25日（过了就是明年）；
// - 几点：9点 / 9点半 / 9点15 / 9点5分 / 9:30，前面可带 早上 / 上午 / 中午 / 下午 / 傍晚 / 晚上 / 凌晨；「点」和分钟之间不许
//   有空格、不带「分」时分钟要两位（「明天9点 3号会议室」是 9:00，不是 9:03）；
//   只写「9点」没说上午下午时取最近的那个将来时刻（现在 10:00 输「9点」= 今晚 21:00，拍板 D3；只有 1–11 点两可，0 点、12 点不）；
//   只写哪天没写几点 = 那天 9:00，写了「中午 / 下午 / 晚上」没写几点 = 12 / 15 / 20 点。
// - 一句话里既有「多久之后」又有「哪天几点」时，按先出现的那个（「周五下午3点 开会1小时」是周五 15:00）。
// 不认：年份、农历、汉字数字（「十分钟」）。全角数字和冒号先换成半角。
// 时间去掉之后剩下的就是标题，没剩下就是「时间到了」（按建的那一刻的界面语言写）。
// 英文（2026-11-15 多语言第 8 批）：remind 后面可带 me（「remind me in 10 min to stretch」）；
// 10 min / 10 minutes / 2 h / 1.5 hours / half an hour / an hour，前面可带 in、后面可带 later / from now，标题开头的 to 去掉。
// 英文的「哪天几点」（产品体检 C4，2026-11-27）：today / tonight / tomorrow、monday…sunday（mon tue wed thu fri 也认）、
// next monday，几点是 at 3、3pm、9:30、10:30am（12 小时制：12am = 0 点、12pm = 12 点）；没写哪天也没写 am / pm 的 1–11 点同中文
// 取最近的将来时刻，没写几点 = 9:00（tonight 20:00），「tonight 8」= 20:00。光写一个数（「tomorrow 3 things」）不算几点，
// 没写哪天时要带 at、am / pm 或分钟才算。和中文那条分开认（englishMoment），同一句里两套都认出来时取先出现的、同一处取长的。
// ponytail: sat / sun 是常用词，不当星期的缩写（要写 saturday / sunday）；标题里带着 today 这类词时先出现的那个算时间。
// 重复的（产品体检 C4）：「每天 / 每晚 / 工作日 / 周末 / 每周五 / 每周一三五 / 每月1号 / 每隔45分钟 / 每小时」「every day / daily /
// weekdays / every monday / weekly / monthly / every 30 min / hourly」认成详情页的一份草稿（repeating），启动器带着它推进
// 设置 › 提醒 的详情页、用户点「添加」才存（认出来不等于对）；认不出是哪种重复的（「每隔一天」「every other day」）照旧提示
// 去设置里建（isRepeating）。

import Foundation

nonisolated enum ReminderPhrase {
  /// 启动器的关键词（不分大小写；后面要有空格）
  static let keywords = ["提醒", "tx", "remind"]

  /// 「提醒 …」后面的部分；只输关键词（没空格）、不是这几个关键词开头的给 nil
  static func query(_ text: String) -> String? {
    let lower = text.lowercased()
    for keyword in keywords where lower.hasPrefix(keyword + " ") {
      let rest = String(text.dropFirst(keyword.count)).trimmingCharacters(in: .whitespaces)
      // 「remind me …」：me 不算内容
      guard keyword == "remind", let me = rest.firstMatch(of: /^(?i)me(?:\s+|$)/) else {
        return rest
      }
      return String(rest[me.range.upperBound...])
    }
    return nil
  }

  /// 只输了关键词（「提醒」「tx」「remind」）：出补全提示
  static func isKeyword(_ text: String) -> Bool {
    keywords.contains(text.trimmingCharacters(in: .whitespaces).lowercased())
  }

  /// 写的是重复的提醒（「每天9点 吃药」「每隔一小时」「每45分钟」）：启动器不直接建——认得出的（repeating）推进详情页，
  /// 认不出的提示去设置里建。「每」后面要跟着时间单位才算（「检查每一项」「把每一份合同签了」不算，产品体检 C4 评审）；
  /// 天天、工作日只在开头算（「工作日报」不算）；英文的 daily / weekly / weekdays… 只在开头、或紧挨着钟点时算
  /// （「send the weekly report」「in 30 min weekly sync」不算）
  static func isRepeating(_ text: String) -> Bool {
    text.contains(
      /每\s*(?:隔\s*)?(?:个\s*)?(?:[0-9]+(?:\.[0-9]+)?|半|一|两|几)?\s*(?:个\s*)?(?:分钟|分(?!钱)|小时|钟头|刻钟|天|日|周|星期|礼拜|月|晚|早|工作日)/
    )
      || text.contains(/^\s*(?:天天|工作日)/)
      || text.contains(
        /(?i)\bevery\s+(?:day|week|month|hour|half|morning|evening|night|weekday|weekend|other|mon|tue|wed|thu|fri|sat|sun|[0-9])/
      )
      || standaloneRepeat.firstMatch(in: text, range: NSRange(text.startIndex..., in: text)) != nil
  }

  /// 英文的 daily / weekly / weekdays… 当重复：在开头，或者紧挨着一个钟点（「weekdays at 6pm」「6pm weekdays」）
  private static let standaloneRepeat: NSRegularExpression = {
    let words = "(?:daily|hourly|everyday|weekdays|weekends|weekly|monthly)"
    let clock = #"(?:[0-9]{1,2}(?::[0-9]{2})?\s*[ap]\.?m\.?|[0-9]{1,2}:[0-9]{2})"#
    return try! NSRegularExpression(
      pattern: #"^\s*"# + words + #"\b|\b"# + words + #"\s+(?:at\s+)?"# + clock + #"(?![a-z0-9])|"#
        + clock + #"\s+(?:on\s+)?"# + words + #"\b"#, options: [.caseInsensitive])
  }()

  struct Parsed: Equatable {
    var date: Date
    var title: String
  }

  /// 没写内容时的标题（存进去就是用户的，按建的那一刻的语言写）
  static var defaultTitle: String { String(localized: "时间到了") }

  /// 解析一句话（关键词后面的部分）：认不出时间、写的是重复的给 nil。算出来的时刻可能已经过了（「今天上午8点」在 10 点说），
  /// 调用方自己看
  static func parse(_ raw: String, now: Date = .now, calendar: Calendar = .current) -> Parsed? {
    let text = halfWidth(raw)
    guard !isRepeating(text) else { return nil }
    let span = duration(in: text)
    let point = moment(in: text, now: now, calendar: calendar)
    // 两样都有时按先出现的那个
    if let span, point == nil || span.1.lowerBound < point!.1.lowerBound {
      return Parsed(date: now.addingTimeInterval(span.0 * 60), title: title(text, removing: span.1))
    }
    if let point {
      return Parsed(date: point.0, title: title(text, removing: point.1))
    }
    return nil
  }

  /// 全角数字和冒号换成半角（别的全角标点不动：标题里的「，」照旧）
  static func halfWidth(_ text: String) -> String {
    String(
      String.UnicodeScalarView(
        text.unicodeScalars.map { scalar in
          switch scalar.value {
          case 0xFF10...0xFF19: Unicode.Scalar(scalar.value - 0xFF10 + 0x30) ?? scalar
          case 0xFF1A: ":"
          default: scalar
          }
        }))
  }

  // MARK: 多久之后

  /// 汉字写的几个常用的；「一个半小时」排在「半小时」前面（不然先认成 30 分钟）。英文的不分大小写
  private static let fixedSpans: [(String, Double)] = [
    ("一个半小时", 90), ("一个半钟头", 90), ("半个小时", 30), ("半小时", 30), ("一刻钟", 15), ("一个小时", 60),
    ("一小时", 60), ("half an hour", 30), ("half hour", 30), ("an hour", 60),
  ]

  /// 「1个半小时」：数字后面的「半」算半小时
  private static let hoursPattern = try! NSRegularExpression(
    pattern:
      #"(?:\bin\s+)?([0-9]+(?:\.[0-9]+)?)\s*(?:个\s*)?(半\s*)?(?:小时|钟头|(?:hours?|hrs?|h)(?![a-z]))(?:\s*([0-9]+)\s*(?:分钟|分|minutes?|mins?|m)(?![a-z]))?(?:\s*(?:以后|之后|后)|\s+later\b|\s+from\s+now\b)?"#,
    options: [.caseInsensitive])
  /// 前面紧挨着「点」的不算（「3点15分」是钟点，不是 15 分钟后）
  private static let minutesPattern = try! NSRegularExpression(
    pattern:
      #"(?<![0-9.点])(?<!点\s)(?:\bin\s+)?([0-9]+)\s*(?:分钟|分|minutes?|mins?|m)(?![a-z])(?:\s*(?:以后|之后|后)|\s+later\b|\s+from\s+now\b)?"#,
    options: [.caseInsensitive])

  /// 「多久之后」有几分钟、在原文的哪一段（夹在 1 分钟…7 天）
  static func duration(in text: String) -> (Double, Range<String.Index>)? {
    let ns = text as NSString
    let all = NSRange(location: 0, length: ns.length)
    var found: [(Double, Range<String.Index>)] = []
    if let match = hoursPattern.firstMatch(in: text, range: all),
      let hours = Double(ns.substring(with: match.range(at: 1))),
      let range = Range(match.range, in: text)
    {
      let half = match.range(at: 2).location == NSNotFound ? 0 : 30.0
      let extra =
        match.range(at: 3).location == NSNotFound
        ? 0 : Double(ns.substring(with: match.range(at: 3))) ?? 0
      if let minutes = clamp(hours * 60 + half + extra) { found.append((minutes, range)) }
    }
    for (word, minutes) in fixedSpans {
      if let range = wordRange(of: word, in: text) {
        found.append(
          (
            minutes,
            prefix(before: range.lowerBound, in: text)..<suffix(after: range.upperBound, in: text)
          ))
        break
      }
    }
    if let match = minutesPattern.firstMatch(in: text, range: all),
      let minutes = Double(ns.substring(with: match.range(at: 1))),
      let range = Range(match.range, in: text), let clamped = clamp(minutes)
    {
      found.append((clamped, range))
    }
    // 几样都认出来时（「1个半小时」里也有「半小时」）：最先出现的、同一处的取最长的
    return found.min {
      $0.1.lowerBound != $1.1.lowerBound
        ? $0.1.lowerBound < $1.1.lowerBound : $0.1.upperBound > $1.1.upperBound
    }
  }

  /// 「半小时后」的「后」也算进时间那一段
  private static func suffix(after index: String.Index, in text: String) -> String.Index {
    for word in ["以后", "之后", "后"] where text[index...].hasPrefix(word) {
      return text.index(index, offsetBy: word.count)
    }
    // 「half an hour later」「an hour from now」
    if let match = text[index...].prefixMatch(of: /(?i)\s+(?:later|from\s+now)\b/) {
      return match.range.upperBound
    }
    return index
  }

  /// 「in an hour」的 in 也算进时间那一段
  private static func prefix(before index: String.Index, in text: String) -> String.Index {
    guard let match = text[..<index].firstMatch(of: /(?i)\bin\s+$/) else { return index }
    return match.range.lowerBound
  }

  private static func clamp(_ minutes: Double) -> Double? {
    minutes >= 1 && minutes <= 7 * 24 * 60 ? minutes : nil
  }

  // MARK: 哪天几点

  // 组：1 今天…明早  2 下  3 星期几  4 月  5 日  6 早上…凌晨  7–8 时:分  9 点  10 半  11 N分  12 两位分钟
  private static let momentPattern = try! NSRegularExpression(
    pattern:
      #"(?:(大后天|后天|明天|今天|今晚|明晚|今早|明早)|(下\s*)?(?:周|星期|礼拜)([一二三四五六日天1-7])|([0-9]{1,2})\s*月\s*([0-9]{1,2})\s*[日号])?\s*(早上|上午|中午|下午|傍晚|晚上|凌晨)?\s*(?:([0-9]{1,2})\s*:\s*([0-9]{2})|([0-9]{1,2})\s*点(?:(半)|([0-9]{1,2})分|([0-9]{2})(?![0-9]))?)?"#
  )

  private static let weekdays: [Character: Int] = [
    "日": 1, "天": 1, "一": 2, "二": 3, "三": 4, "四": 5, "五": 6, "六": 7,
    "1": 2, "2": 3, "3": 4, "4": 5, "5": 6, "6": 7, "7": 1,
  ]

  /// 今天 / 明天 / 今晚 / 明早…：差几天、自带哪段时间
  private static let relativeDays: [String: (days: Int, period: String?)] = [
    "今天": (0, nil), "明天": (1, nil), "后天": (2, nil), "大后天": (3, nil),
    "今晚": (0, "晚上"), "明晚": (1, "晚上"), "今早": (0, "早上"), "明早": (1, "早上"),
  ]

  /// 写了哪段时间、没写几点：几点
  private static let periodHours = [
    "早上": 8, "上午": 9, "中午": 12, "下午": 15, "傍晚": 18, "晚上": 20, "凌晨": 1,
  ]

  /// 一个固定的时长词在哪：英文的前后不能紧挨着英文字母（「plan hour-long」「clean hourglass」里的 an hour 不算），中文的照原样找
  private static func wordRange(of word: String, in text: String) -> Range<String.Index>? {
    let latin = word.unicodeScalars.allSatisfy(\.isASCII)
    let isLetter = { (character: Character?) in
      character?.isASCII == true && character?.isLetter == true
    }
    var start = text.startIndex
    while let range = text.range(of: word, options: .caseInsensitive, range: start..<text.endIndex)
    {
      let before =
        range.lowerBound > text.startIndex ? text[text.index(before: range.lowerBound)] : nil
      let after = range.upperBound < text.endIndex ? text[range.upperBound] : nil
      if !latin || (!isLetter(before) && !isLetter(after)) { return range }
      start = text.index(after: range.lowerBound)
    }
    return nil
  }

  /// 「哪天几点」认出来的几样（中文、英文各一套写法，算成哪一刻都走 date(of:)）
  private struct Moment {
    var range: Range<String.Index>
    /// 今天 0、明天 1…
    var offset: Int?
    var nextWeek = false
    /// Calendar 的 weekday（1 = 周日）
    var weekday: Int?
    var month: Int?
    var dayOfMonth: Int?
    /// 早上…凌晨（英文的 am / pm 记成上午 / 下午、tonight 记成晚上）
    var period: String?
    /// 写了的钟点（原样，没按上午下午换算）
    var hour: Int?
    var minute = 0

    var hasDay: Bool { offset != nil || weekday != nil || month != nil }
  }

  /// 「哪天几点」是哪一刻、在原文的哪一段；没写哪天也没写几点、写错了（25 点、2 月 30 号）给 nil。
  /// 中文、英文的写法各认一遍，都认出来时取先出现的、同一处取长的
  static func moment(in text: String, now: Date, calendar: Calendar) -> (Date, Range<String.Index>)?
  {
    guard let found = earliest([chineseMoment(in: text), englishMoment(in: text)]) else {
      return nil
    }
    return date(of: found, now: now, calendar: calendar).map { ($0, found.range) }
  }

  private static func earliest(_ moments: [Moment?]) -> Moment? {
    moments.compactMap { $0 }.min {
      $0.range.lowerBound != $1.range.lowerBound
        ? $0.range.lowerBound < $1.range.lowerBound : $0.range.upperBound > $1.range.upperBound
    }
  }

  /// 认出来的几样算成哪一刻：写了哪段时间没写几点取那段的钟点（没写是 9 点）；没说上午下午的 1–11 点两可（0 点、12 点不）
  private static func date(of moment: Moment, now: Date, calendar: Calendar) -> Date? {
    var hour = moment.period.flatMap { periodHours[$0] } ?? 9
    if let written = moment.hour { hour = adjusted(written, period: moment.period) }
    guard (0...23).contains(hour), (0...59).contains(moment.minute) else { return nil }
    let ambiguous = moment.hour != nil && moment.period == nil && (1...11).contains(hour)
    return resolveDay(
      offset: moment.offset, nextWeek: moment.nextWeek, weekday: moment.weekday,
      month: moment.month, dayOfMonth: moment.dayOfMonth, hour: hour, minute: moment.minute,
      ambiguous: ambiguous, now: now, calendar: calendar)
  }

  /// 中文的「哪天几点」：第一处写了哪天或几点的（只有「下午」这类词的不算）
  private static func chineseMoment(in text: String) -> Moment? {
    let ns = text as NSString
    var location = 0
    while location < ns.length {
      guard
        let match = momentPattern.firstMatch(
          in: text, range: NSRange(location: location, length: ns.length - location))
      else { return nil }
      // 空匹配（这个位置什么都没有）：往后挪一个字再找
      guard match.range.length > 0 else {
        location = match.range.location + 1
        continue
      }
      let group = { (index: Int) -> String? in
        let range = match.range(at: index)
        return range.location == NSNotFound ? nil : ns.substring(with: range)
      }
      let relative = group(1).flatMap { relativeDays[$0] }
      let hasDay = relative != nil || group(3) != nil || group(4) != nil
      let hasTime = group(7) != nil || group(9) != nil
      // 只有「下午」这类词、没有日期也没有钟点：不算
      guard hasDay || hasTime, let range = Range(match.range, in: text) else {
        location = match.range.location + match.range.length
        continue
      }
      var moment = Moment(
        range: range, offset: relative?.days, nextWeek: group(2) != nil,
        weekday: group(3).flatMap { $0.first }.flatMap { weekdays[$0] },
        month: group(4).flatMap { Int($0) }, dayOfMonth: group(5).flatMap { Int($0) },
        period: group(6) ?? relative?.period)
      if let h = group(7), let m = group(8) {
        (moment.hour, moment.minute) = (Int(h) ?? -1, Int(m) ?? -1)
      } else if let h = group(9) {
        moment.hour = Int(h) ?? -1
        moment.minute = group(10) != nil ? 30 : (group(11) ?? group(12)).flatMap { Int($0) } ?? 0
      }
      return moment
    }
    return nil
  }

  // 组：1 today / tonight / tomorrow  2 next  3 星期几  4 at  5 时  6 分  7 a / p
  private static let englishPattern = try! NSRegularExpression(
    pattern:
      #"(?<![a-z0-9])(?:(today|tonight|tomorrow|tmrw|tmr)|(next\s+)?(monday|tuesday|wednesday|thursday|friday|saturday|sunday|mon|tues|tue|wed|thurs|thur|thu|fri))?(?:\s*(?:(at|@)\s*)?([0-9]{1,2})(?::([0-9]{2}))?(?:\s*([ap])\.?m\.?)?)?(?![a-z0-9])"#,
    options: [.caseInsensitive])

  /// 英文的「哪天几点」（产品体检 C4）：第一处写了哪天、或者带 at / am pm / 分钟写了几点的。写了哪天、后面跟着光一个数的，
  /// 只有 tonight 后面的算几点（「tonight 8」），别的那个数留在标题里
  private static func englishMoment(in text: String) -> Moment? {
    let ns = text as NSString
    var location = 0
    while location < ns.length {
      guard
        let match = englishPattern.firstMatch(
          in: text, range: NSRange(location: location, length: ns.length - location))
      else { return nil }
      guard match.range.length > 0 else {
        location = match.range.location + 1
        continue
      }
      let group = { (index: Int) -> String? in
        let range = match.range(at: index)
        return range.location == NSNotFound ? nil : ns.substring(with: range).lowercased()
      }
      let day = group(1)
      let hasDay = day != nil || group(3) != nil
      let marked = group(4) != nil || group(6) != nil || group(7) != nil
      let bare = group(5) != nil && !marked
      guard hasDay || (group(5) != nil && marked) else {
        location = match.range.location + match.range.length
        continue
      }
      // 「tomorrow 3 things」：那个数不算几点，时间那一段只到 tomorrow
      let keepsNumber = bare && day != "tonight"
      let dayEnd = [match.range(at: 1), match.range(at: 3)].filter { $0.location != NSNotFound }
        .map { $0.location + $0.length }.max()
      let end = keepsNumber ? dayEnd ?? match.range.upperBound : match.range.upperBound
      guard
        let range = Range(
          NSRange(location: match.range.location, length: end - match.range.location), in: text)
      else { return nil }
      var moment = Moment(range: range, nextWeek: group(2) != nil)
      switch day {
      case "today": moment.offset = 0
      case "tonight": (moment.offset, moment.period) = (0, "晚上")
      case .some: moment.offset = 1
      case nil: break
      }
      moment.weekday = group(3).flatMap { englishWeekdays[String($0.prefix(3))] }
      if !keepsNumber, let hour = group(5).flatMap({ Int($0) }) {
        moment.hour = hour
        moment.minute = group(6).flatMap { Int($0) } ?? 0
        if let half = group(7) {
          // 12 小时制：1–12 才对（「13pm」写错了；记成 99，按下午换算也出不了 0–23）
          moment.hour = (1...12).contains(hour) ? hour : 99
          moment.period = half == "a" ? "上午" : "下午"
        }
      }
      return moment
    }
    return nil
  }

  private static let englishWeekdays = [
    "sun": 1, "mon": 2, "tue": 3, "wed": 4, "thu": 5, "fri": 6, "sat": 7,
  ]

  /// 按「下午 / 晚上」改成 24 小时制：下午 3 点 = 15 点；中午 1 点 = 13 点；晚上 / 凌晨 / 早上 12 点 = 0 点
  private static func adjusted(_ hour: Int, period: String?) -> Int {
    switch period {
    case "下午", "傍晚": hour < 12 ? hour + 12 : hour
    case "晚上": hour == 12 ? 0 : hour < 12 ? hour + 12 : hour
    case "中午": hour < 11 ? hour + 12 : hour
    case "凌晨", "早上", "上午": hour == 12 ? 0 : hour
    default: hour
    }
  }

  private static func resolveDay(
    offset: Int?, nextWeek: Bool, weekday: Int?, month: Int?, dayOfMonth: Int?,
    hour: Int, minute: Int, ambiguous: Bool, now: Date, calendar: Calendar
  ) -> Date? {
    let today = calendar.startOfDay(for: now)
    func at(_ day: Date, _ hour: Int) -> Date? {
      calendar.date(bySettingHour: hour, minute: minute, second: 0, of: day)
    }
    func plus(_ days: Int) -> Date? { calendar.date(byAdding: .day, value: days, to: today) }
    if let offset {
      return plus(offset).flatMap { at($0, hour) }
    }
    if let target = weekday {
      let current = calendar.component(.weekday, from: today)
      if nextWeek {
        // 下周 = 从下周一起的那一周（周一算一周的开始）
        let toMonday = (9 - current) % 7 == 0 ? 7 : (9 - current) % 7
        let fromMonday = (target + 5) % 7
        return plus(toMonday + fromMonday).flatMap { at($0, hour) }
      }
      var offset = (target - current + 7) % 7
      if offset == 0, let todayAt = at(today, hour), todayAt <= now { offset = 7 }
      return plus(offset).flatMap { at($0, hour) }
    }
    if let month, let dayOfMonth {
      let year = calendar.component(.year, from: now)
      for candidate in [year, year + 1] {
        var parts = DateComponents(year: candidate, month: month, day: dayOfMonth)
        parts.hour = hour
        parts.minute = minute
        guard let date = calendar.date(from: parts),
          calendar.component(.day, from: date) == dayOfMonth,
          calendar.component(.month, from: date) == month
        else { return nil }
        if date > now { return date }
      }
      return nil
    }
    // 没写哪天：今天里最近的那个将来时刻（只写「9点」时 9 点、21 点都算），都过了就是明天
    let hours = ambiguous ? [hour, hour + 12] : [hour]
    if let soonest = hours.compactMap({ at(today, $0) }).filter({ $0 > now }).min() {
      return soonest
    }
    return plus(1).flatMap { at($0, hour) }
  }

  // MARK: 重复的（产品体检 C4）

  /// 重复的那句认出来的样子：详情页的一份草稿（时间规则 + 标题）
  struct Repeating: Equatable {
    var schedule: Reminder.Schedule
    var title: String
  }

  /// 写的是重复的提醒时认出来的部分（纯函数）：哪种重复、哪几天、几点、标题。几点没写的 9:00（「每晚」20:00、「每早」8:00），
  /// 写了的不按「最近的将来」挑上午下午（「每天9点」是早上 9 点）；间隔的时段用详情页的默认（9:00–18:00）、间隔取详情页
  /// 有的那几档里最近的；「每周」没写星期几的是今天那一天、「每月」没写几号的是今天这个号。认不出是哪种的给 nil
  static func repeating(_ raw: String, now: Date = .now, calendar: Calendar = .current)
    -> Repeating?
  {
    let text = halfWidth(raw)
    guard isRepeating(text), let rule = repeatRule(in: text, now: now, calendar: calendar) else {
      return nil
    }
    var rest = text
    rest.removeSubrange(rule.range)
    var schedule = rule.schedule
    if schedule.kind != .interval {
      // 只认几点：认出来的只有哪天的（「每周五 明天」）不算
      var clock = earliest([chineseMoment(in: rest), englishMoment(in: rest)])
      if clock?.hour == nil, clock?.period == nil { clock = nil }
      var period = clock?.period ?? rule.period
      // 只写了哪段时间、没写几点（「每周五下午 开会」）：那段的钟点，同一次性的（periodHours）；时段词不留在标题里
      if clock == nil, let word = rest.firstMatch(of: /早上|上午|中午|下午|傍晚|晚上|凌晨/) {
        period = String(word.output)
        rest.removeSubrange(word.range)
      }
      if let clock {
        var hour = period.flatMap { periodHours[$0] } ?? 9
        if let written = clock.hour { hour = adjusted(written, period: period) }
        guard (0...23).contains(hour), (0...59).contains(clock.minute) else { return nil }
        schedule.time = hour * 60 + clock.minute
        rest.removeSubrange(clock.range)
      } else if let hour = period.flatMap({ periodHours[$0] }) {
        schedule.time = hour * 60
      }
    }
    return Repeating(schedule: schedule, title: title(rest))
  }

  /// 哪种重复、在原文的哪一段，自带哪段时间（「每晚」= 晚上）
  private static func repeatRule(in text: String, now: Date, calendar: Calendar) -> (
    schedule: Reminder.Schedule, range: Range<String.Index>, period: String?
  )? {
    typealias Schedule = Reminder.Schedule
    // 每隔 45 分钟 / 每半小时 / every 30 min：「每 / every」后面紧跟着一段「多久」
    for match in text.matches(of: /每\s*隔?\s*|(?i)\bevery\s+/) {
      let after = String(text[match.range.upperBound...])
      guard let span = duration(in: after), span.1.lowerBound == after.startIndex else { continue }
      let end = text.index(
        match.range.upperBound,
        offsetBy: after.distance(from: after.startIndex, to: span.1.upperBound))
      return (interval(span.0), match.range.lowerBound..<end, nil)
    }
    if let match = text.firstMatch(of: /每\s*[个一]?\s*小时|(?i)\bhourly\b|\bevery\s+hour\b/) {
      return (interval(60), match.range, nil)
    }
    if let match = text.firstMatch(of: /(?:每\s*个?\s*)?工作日|(?i)\bevery\s+weekday\b|\bweekdays\b/) {
      return (Schedule(kind: .weekly, days: Schedule.workdays), match.range, nil)
    }
    if let match = text.firstMatch(of: /每\s*个?\s*周末|(?i)\bevery\s+weekend\b|\bweekends\b/) {
      return (Schedule(kind: .weekly, days: [1, 7]), match.range, nil)
    }
    let today = calendar.component(.weekday, from: now)
    if let match = text.firstMatch(
      of: /每\s*个?\s*(?:周|星期|礼拜)((?:\s*[、,，和及]?\s*[一二三四五六日天])*)/)
    {
      let days = Set(match.output.1.compactMap { weekdays[$0] }).sorted()
      return (Schedule(kind: .weekly, days: days.isEmpty ? [today] : days), match.range, nil)
    }
    if let match = text.firstMatch(
      of:
        /(?i)\bevery\s+(monday|tuesday|wednesday|thursday|friday|saturday|sunday|mon|tues|tue|wed|thurs|thur|thu|fri)s?\b/
    ) {
      let day = englishWeekdays[String(match.output.1.lowercased().prefix(3))] ?? today
      return (Schedule(kind: .weekly, days: [day]), match.range, nil)
    }
    if let match = text.firstMatch(
      of:
        /每\s*(?:天|日)|天天|每\s*(晚|早)上?|(?i)\bevery\s*day\b|\bdaily\b|\bevery\s+(morning|evening|night)\b/
    ) {
      let word = match.output.1.map(String.init) ?? match.output.2.map { $0.lowercased() }
      let period: String? =
        switch word {
        case "晚", "evening", "night": "晚上"
        case "早", "morning": "早上"
        default: nil
        }
      return (Schedule(kind: .weekly, days: Schedule.allDays), match.range, period)
    }
    if let match = text.firstMatch(
      of:
        /每\s*个?\s*月\s*(?:([0-9]{1,2})\s*[号日])?|(?i)\b(?:monthly|every\s+month)\b(?:\s+on\s+the\s+([0-9]{1,2})(?:st|nd|rd|th)?\b)?/
    ) {
      let day = (match.output.1 ?? match.output.2).flatMap { Int($0) }
      guard (1...31).contains(day ?? 1) else { return nil }
      return (
        Schedule(kind: .monthly, day: day ?? calendar.component(.day, from: now)), match.range, nil
      )
    }
    if let match = text.firstMatch(of: /(?i)\b(?:weekly|every\s+week)\b/) {
      return (Schedule(kind: .weekly, days: [today]), match.range, nil)
    }
    return nil
  }

  /// 间隔几分钟：详情页「每隔」那几档里最近的一档
  private static func interval(_ minutes: Double) -> Reminder.Schedule {
    let every = Reminder.Schedule.everyChoices.min {
      abs(Double($0) - minutes) < abs(Double($1) - minutes)
    }
    return Reminder.Schedule(kind: .interval, every: every ?? 60)
  }

  // MARK: 标题

  /// 去掉时间那一段，剩下的收拾一下当标题；没剩下就是「时间到了」
  private static func title(_ text: String, removing range: Range<String.Index>) -> String {
    var rest = text
    rest.removeSubrange(range)
    return title(rest)
  }

  private static func title(_ rest: String) -> String {
    var trimmed = rest.trimmingCharacters(
      in: .whitespacesAndNewlines.union(.init(charactersIn: "，,、。:：")))
    // 「remind me in 10 min to stretch」：开头的 to 不算标题
    if let to = trimmed.prefixMatch(of: /(?i)to\s+/) {
      trimmed = String(trimmed[to.range.upperBound...])
    }
    let title = Reminder.oneLine(trimmed)
    return title.isEmpty ? defaultTitle : String(title.prefix(Reminder.maxTitle))
  }
}
