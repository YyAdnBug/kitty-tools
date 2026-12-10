// 启动器算时区和日期（第七轮体检 N3；对标那类启动器计算器里的时区、日期）：纯函数，配单测（TimeQueryTests）。
// 结果和计算器是同一行（Calculator.result 在算式之后问这里），↩ 粘贴、⌘C 复制、记进剪贴板历史都照计算器。
// 认的说法（中英都认，中文口语为主；城市的中文名、说法里的词是解析输入用的，不进目录）：
//   时区：「东京时间」「东京几点」「time in Tokyo」「Tokyo time」→ 那边现在几点（和本机不是同一天时写「明天」「昨天」，
//        右边小字是那边的日期和星期）；「伦敦 3pm 是北京几点」「伦敦下午3点 北京」「3pm London in Beijing」「3pm London to Tokyo」
//        → 换算（那边今天的那个钟点；「明天」「昨天」相对那边的今天）；没写目标城市时换算成本机时间。
//   日期：「今天 + 30 天」「30 天后」「today + 30 days」「in 30 days」（也认 -、前、ago，周、个月、年）→ 那一天（带星期）；
//        「2027-01-01 还有几天」「距离 2027-01-01」「days until 2027-01-01」→ 天数（过去了的写「已过去 N 天」）；
//        「12月25日 星期几」「2026-12-25 是星期几」「what day is Dec 25」→ 星期几。
//   不写年份的日期取今天或以后最近的那一个（今年的已经过了就是明年的）：问星期几、还有几天多半是为了往后安排，
//   右边小字带着年份，看得出是哪一年。
// 不做天气、航班（拍板）。只在说法对得上时出一行：认出来的城市、钟点、日期和几个虚词之外不能剩别的字（「罗马尼亚」不是罗马、
// 「chrome」不是 Rome）；启动器每打一个字都问，没数字、也没有「时间 / 几点 / time」的直接 nil。
// ponytail: 钟点只认阿拉伯数字（「三点」不认），不写年份的「12/25」不认（月 / 日的先后各地不一样）；城市是一张几十个的表，
// 缺了往表里加一行

import Foundation

enum TimeQuery {
  /// 城市（和只有一个时区的几个国家）：中文名、英文名（各自第一个是显示的名字）→ 时区
  private static let places: [(zh: [String], en: [String], zone: String)] = [
    (
      ["北京", "中国", "上海", "广州", "深圳"], ["Beijing", "China", "Shanghai", "Guangzhou", "Shenzhen"],
      "Asia/Shanghai"
    ),
    (["香港"], ["Hong Kong"], "Asia/Hong_Kong"),
    (["台北", "台湾"], ["Taipei", "Taiwan"], "Asia/Taipei"),
    (["东京", "日本", "大阪"], ["Tokyo", "Japan", "Osaka"], "Asia/Tokyo"),
    (["首尔", "韩国"], ["Seoul", "Korea"], "Asia/Seoul"),
    (["新加坡"], ["Singapore"], "Asia/Singapore"),
    (["吉隆坡", "马来西亚"], ["Kuala Lumpur", "Malaysia"], "Asia/Kuala_Lumpur"),
    (["曼谷", "泰国"], ["Bangkok", "Thailand"], "Asia/Bangkok"),
    (["河内", "胡志明市", "越南"], ["Hanoi", "Ho Chi Minh City", "Vietnam"], "Asia/Ho_Chi_Minh"),
    (["雅加达"], ["Jakarta"], "Asia/Jakarta"),
    (["马尼拉", "菲律宾"], ["Manila", "Philippines"], "Asia/Manila"),
    (["孟买", "新德里", "印度"], ["Mumbai", "New Delhi", "India"], "Asia/Kolkata"),
    (["迪拜", "阿联酋"], ["Dubai", "UAE"], "Asia/Dubai"),
    (["莫斯科"], ["Moscow"], "Europe/Moscow"),
    (["伊斯坦布尔", "土耳其"], ["Istanbul", "Turkey"], "Europe/Istanbul"),
    (["伦敦", "英国"], ["London", "UK"], "Europe/London"),
    (["巴黎", "法国"], ["Paris", "France"], "Europe/Paris"),
    (["柏林", "德国"], ["Berlin", "Germany"], "Europe/Berlin"),
    (["罗马", "意大利"], ["Rome", "Italy"], "Europe/Rome"),
    (["马德里", "西班牙"], ["Madrid", "Spain"], "Europe/Madrid"),
    (["阿姆斯特丹", "荷兰"], ["Amsterdam", "Netherlands"], "Europe/Amsterdam"),
    (["苏黎世", "瑞士"], ["Zurich", "Switzerland"], "Europe/Zurich"),
    (["开罗", "埃及"], ["Cairo", "Egypt"], "Africa/Cairo"),
    (["约翰内斯堡", "南非"], ["Johannesburg", "South Africa"], "Africa/Johannesburg"),
    (["纽约", "华盛顿", "波士顿"], ["New York", "NYC", "Washington", "Boston"], "America/New_York"),
    (["芝加哥"], ["Chicago"], "America/Chicago"),
    (["丹佛"], ["Denver"], "America/Denver"),
    (["洛杉矶"], ["Los Angeles"], "America/Los_Angeles"),
    (["旧金山", "硅谷"], ["San Francisco", "Silicon Valley"], "America/Los_Angeles"),
    (["西雅图"], ["Seattle"], "America/Los_Angeles"),
    (["多伦多"], ["Toronto"], "America/Toronto"),
    (["温哥华"], ["Vancouver"], "America/Vancouver"),
    (["墨西哥城"], ["Mexico City"], "America/Mexico_City"),
    (["圣保罗", "巴西"], ["São Paulo", "Sao Paulo", "Brazil"], "America/Sao_Paulo"),
    (["悉尼"], ["Sydney"], "Australia/Sydney"),
    (["墨尔本"], ["Melbourne"], "Australia/Melbourne"),
    (["奥克兰", "新西兰"], ["Auckland", "New Zealand"], "Pacific/Auckland"),
    (["檀香山", "夏威夷"], ["Honolulu", "Hawaii"], "Pacific/Honolulu"),
    (["UTC", "协调世界时"], ["UTC"], "UTC"),
    (["GMT", "格林尼治时间"], ["GMT"], "GMT"),
  ]

  /// 认城市用的名字（小写；shown 是表里的写法，右边小字写用户打的那个名字），长的在前：同一处先认「胡志明市」不认别的短名
  private static let names: [(name: String, shown: String, place: Int)] = places.enumerated()
    .flatMap { index, place in
      (place.zh + place.en).map { (name: $0.lowercased(), shown: $0, place: index) }
    }.sorted { $0.name.count > $1.name.count }

  /// 认出城市、钟点之后还可以剩下的字（中文按子串去掉，长的在前；英文按词）
  private static let chineseFillers = [
    "转换成", "换算成", "现在是", "几点钟", "几点了", "现在", "几点", "时间", "时区", "转成", "换成", "对应", "等于", "当地",
    "那边", "多少", "的", "是", "在", "转", "到", "钟",
  ]
  private static let englishFillers: Set<String> = [
    "what", "what's", "what’s", "whats", "time", "is", "it", "in", "to", "at", "now", "the",
    "current",
    "convert", "local",
  ]

  // 正则都存成静态的：字面量每次调用都要重新编译（评审量的一个 150–180 µs，启动器每打一个字都问）。
  // 这个类型跟着整个 App 默认在主线程上，静态存储不用 Sendable
  // 只认阿拉伯数字（全角的先换成半角）：Swift 正则的 \d 和 isNumber 把「京」「万」这类有数值的汉字也算进去，
  // 「东京 3pm」的钟点会先认到「京」上
  private static let todayOffset =
    /(?:今天|今日|today|now)\s*([+-])\s*([0-9]{1,6})\s*(天|日|周|个?星期|个?礼拜|个?月|年|days?|weeks?|months?|years?)/
  private static let laterOffset =
    /([0-9]{1,6})\s*(天|日|周|个?星期|个?礼拜|个?月|年)\s*(后|以后|之后|前|以前|之前)/
  private static let inOffset = /in\s+([0-9]{1,6})\s*(days?|weeks?|months?|years?)/
  private static let agoOffset =
    /([0-9]{1,6})\s*(days?|weeks?|months?|years?)\s+(ago|later|from\s+now|from\s+today)/
  private static let isoDate = /([0-9]{4})\s*[-\/.]\s*([0-9]{1,2})\s*[-\/.]\s*([0-9]{1,2})/
  private static let chineseDate = /(?:([0-9]{4})\s*年\s*)?([0-9]{1,2})\s*月\s*([0-9]{1,2})\s*[日号]?/
  private static let dayFirstDate =
    /([0-9]{1,2})(?:st|nd|rd|th)?\s+(jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*\.?(?:\s*,?\s*([0-9]{4}))?/
  private static let monthFirstDate =
    /(jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*\.?\s*([0-9]{1,2})(?![0-9])(?:st|nd|rd|th)?(?:\s*,?\s*([0-9]{4}))?/
  /// 日期换成 # 以后：问还有几天的、问星期几的
  private static let asksDays = [
    /(?:距离?|离)\s*#\s*(?:还有|还剩)?\s*(?:多少天|几天)?/, /#\s*(?:还有|还剩|距今)?\s*(?:多少天|几天)/,
    /(?:how\s+many\s+)?days?\s+(?:until|till|to|before|since|from)\s+#/,
  ]
  private static let asksWeekday = [
    /#\s*(?:是)?\s*(?:星期几|周几|礼拜几)/, /what\s+day(?:\s+of\s+the\s+week)?\s+is\s+#/,
    /#\s+is\s+what\s+day/,
  ]
  /// 钟点；结尾的「.」被去掉了的「9 a.m」也认
  private static let clockPattern =
    /(凌晨|早上|早晨|上午|中午|下午|傍晚|晚上)?\s*([0-9]{1,2})(?:\s*(:|点|时)\s*(半|[0-9]{1,2})?\s*分?)?\s*(am|pm|a\.m\.?|p\.m\.?)?/
  private static let timeWord = /\btime\b/

  /// now、zone（本机时区）、locale 是注入的（单测、截图自检固定）；english：城市名显示英文的
  static func result(
    for query: String, now: Date = .now, zone: TimeZone = .current, locale: Locale = .current,
    english: Bool = InterfaceLanguage.isEnglish
  ) -> Calculator.Result? {
    var text = query.folding(options: [.widthInsensitive, .caseInsensitive], locale: nil)
      .trimmingCharacters(in: .whitespaces)
    while let last = text.last, "?？。.".contains(last) { text.removeLast() }
    let digits = text.utf8.contains { (UInt8(ascii: "0")...UInt8(ascii: "9")).contains($0) }
    // 启动器每打一个字都问：没数字、也没问时间的直接走
    guard digits || text.contains("时间") || text.contains("几点") || text.contains("time") else {
      return nil
    }
    let context = Context(now: now, zone: zone, locale: locale, english: english)
    if digits, let result = dateResult(text, context) { return result }
    return zoneResult(text, context)
  }

  private struct Context {
    let now: Date
    let zone: TimeZone
    let locale: Locale
    let english: Bool

    func calendar(_ zone: TimeZone) -> Calendar {
      var calendar = Calendar(identifier: .gregorian)
      calendar.timeZone = zone
      calendar.locale = locale
      return calendar
    }

    /// 日期、钟点的显示跟着界面语言（Locale.current，mac-native §4），按那个时区
    func style(_ zone: TimeZone) -> Date.FormatStyle {
      Date.FormatStyle(locale: locale, calendar: calendar(zone), timeZone: zone)
    }

    var today: Date { calendar(zone).startOfDay(for: now) }
  }

  // MARK: 日期

  private static func dateResult(_ text: String, _ context: Context) -> Calculator.Result? {
    if let (amount, unit) = offset(text) {
      guard
        let date = context.calendar(context.zone).date(
          byAdding: unit, value: amount, to: context.today),
        isSane(date, context)
      else { return nil }
      let shown = date.formatted(context.style(context.zone).year().month().day().weekday(.wide))
      return Calculator.Result(
        display: shown, payload: shown, note: String(localized: "日期"), writesBack: false)
    }
    guard let (found, range) = findDate(text) else { return nil }
    var rest = text
    rest.replaceSubrange(range, with: "#")
    let asksDays = Self.asksDays.contains { rest.wholeMatch(of: $0) != nil }
    let asksWeekday = Self.asksWeekday.contains { rest.wholeMatch(of: $0) != nil }
    guard asksDays || asksWeekday, let date = resolve(found, context) else { return nil }
    let style = context.style(context.zone)
    if asksWeekday {
      let weekday = date.formatted(style.weekday(.wide))
      return Calculator.Result(
        display: weekday, payload: weekday, note: date.formatted(style.year().month().day()),
        writesBack: false)
    }
    let days =
      context.calendar(context.zone).dateComponents([.day], from: context.today, to: date).day ?? 0
    let shown =
      days > 0
      ? String(localized: "还有 \(days) 天")
      : days < 0 ? String(localized: "已过去 \(-days) 天") : String(localized: "今天")
    return Calculator.Result(
      display: shown, payload: shown,
      note: date.formatted(style.year().month().day().weekday(.wide)), writesBack: false)
  }

  /// 「今天 + 30 天」「30 天后」「in 30 days」「3 weeks ago」：（几个，哪种单位）；往前是负的
  private static func offset(_ text: String) -> (Int, Calendar.Component)? {
    let parsed: (sign: Int, count: Substring, unit: Substring)? =
      if let match = text.wholeMatch(of: todayOffset) {
        (match.1 == "-" ? -1 : 1, match.2, match.3)
      } else if let match = text.wholeMatch(of: laterOffset) {
        (match.3.hasSuffix("前") ? -1 : 1, match.1, match.2)
      } else if let match = text.wholeMatch(of: inOffset) {
        (1, match.1, match.2)
      } else if let match = text.wholeMatch(of: agoOffset) {
        (match.3 == "ago" ? -1 : 1, match.1, match.2)
      } else { nil }
    guard let parsed, let count = Int(parsed.count) else { return nil }
    let unit = parsed.unit
    if ["周", "星期", "礼拜", "week"].contains(where: unit.contains) {
      return (parsed.sign * count * 7, .day)
    }
    if unit.hasSuffix("月") || unit.hasPrefix("month") { return (parsed.sign * count, .month) }
    if unit == "年" || unit.hasPrefix("year") { return (parsed.sign * count, .year) }
    return (parsed.sign * count, .day)
  }

  private static let months = [
    "jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec",
  ]

  /// 文字里的一个日期：「2027-01-01」「2027/1/1」「2027年1月1日」「12月25日」「Dec 25」「25 December 2026」；
  /// 年份没写是 nil
  private static func findDate(_ text: String) -> (
    (year: Int?, month: Int, day: Int), Range<String.Index>
  )? {
    if let match = text.firstMatch(of: isoDate), let year = Int(match.1), let month = Int(match.2),
      let day = Int(match.3)
    {
      return ((year, month, day), match.range)
    }
    if let match = text.firstMatch(of: chineseDate), let month = Int(match.2),
      let day = Int(match.3)
    {
      return ((match.1.flatMap { Int($0) }, month, day), match.range)
    }
    // 先认日在前的（「25 December 2026」）：月在前的那条会把它认成「December 20」
    if let match = text.firstMatch(of: dayFirstDate),
      let month = months.firstIndex(of: String(match.2)), let day = Int(match.1)
    {
      return ((match.3.flatMap { Int($0) }, month + 1, day), match.range)
    }
    if let match = text.firstMatch(of: monthFirstDate),
      let month = months.firstIndex(of: String(match.1)), let day = Int(match.2)
    {
      return ((match.3.flatMap { Int($0) }, month + 1, day), match.range)
    }
    return nil
  }

  /// 年月日 → 那一天的零点（本机时区）；2 月 30 日这类不存在的是 nil。没写年份的取今天或以后最近的那一个
  /// （「2月29日」往后找到下一个闰年）
  private static func resolve(_ found: (year: Int?, month: Int, day: Int), _ context: Context)
    -> Date?
  {
    let calendar = context.calendar(context.zone)
    func date(_ year: Int) -> Date? {
      guard
        let date = calendar.date(
          from: DateComponents(year: year, month: found.month, day: found.day)),
        calendar.component(.month, from: date) == found.month,
        calendar.component(.day, from: date) == found.day
      else { return nil }
      return date
    }
    if let year = found.year {
      guard (1...9999).contains(year) else { return nil }
      return date(year)
    }
    let year = calendar.component(.year, from: context.now)
    return (year...year + 8).firstNonNil { year in
      date(year).flatMap { $0 < context.today ? nil : $0 }
    }
  }

  /// 加出来的日期还在 1–9999 年（「今天 + 999999 年」不出一行）
  private static func isSane(_ date: Date, _ context: Context) -> Bool {
    (1...9999).contains(context.calendar(context.zone).component(.year, from: date))
  }

  // MARK: 时区

  private static func zoneResult(_ text: String, _ context: Context) -> Calculator.Result? {
    var rest = text
    var clock: (hour: Int, minute: Int)?
    if let match = rest.firstMatch(of: clockPattern),
      let parsed = Self.clock(
        period: match.1, hour: match.2, separator: match.3, minute: match.4, meridiem: match.5)
    {
      clock = parsed
      rest.replaceSubrange(match.range, with: " ")
    }
    // 城市从左往右最多两个：第一个是那边（换算时是从哪边），第二个是换成哪边
    var found: [(place: Int, name: String)] = []
    while found.count < 2, let (range, place, name) = firstPlace(in: rest) {
      found.append((place, name))
      rest.replaceSubrange(range, with: " ")
    }
    guard let first = found.first, onlyFillers(rest),
      let source = TimeZone(identifier: places[first.place].zone)
    else { return nil }
    guard let clock else {
      // 那边现在几点：只认一个城市，而且得问的是时间（「东京」两个字不出一行）
      guard found.count == 1,
        text.contains("时间") || text.contains("几点") || text.contains(timeWord)
      else { return nil }
      return show(
        context.now, in: source, named: first.name, from: context.now,
        in: context.zone,
        context)
    }
    // 那边今天的那个钟点，换成第二个城市（没写就是本机）的
    let calendar = context.calendar(source)
    var parts = calendar.dateComponents([.year, .month, .day], from: context.now)
    parts.hour = clock.hour
    parts.minute = clock.minute
    guard let instant = calendar.date(from: parts) else { return nil }
    if found.count > 1 {
      guard let target = TimeZone(identifier: places[found[1].place].zone) else { return nil }
      return show(instant, in: target, named: found[1].name, from: instant, in: source, context)
    }
    // 没写目标城市：本机时区在表里就写表里的名字（按界面语言），不在就写系统给的时区名
    let local =
      places.firstIndex { $0.zone == context.zone.identifier }.map {
        context.english ? places[$0].en[0] : places[$0].zh[0]
      }
      ?? context.zone.localizedName(for: .shortGeneric, locale: context.locale)
      ?? context.zone.identifier
    return show(instant, in: context.zone, named: local, from: instant, in: source, context)
  }

  /// 大字是那边的钟点（和参照的那天不是同一天时前面写「明天」「昨天」），右边小字「城市 · 日期 星期」
  private static func show(
    _ instant: Date, in zone: TimeZone, named name: String, from reference: Date,
    in referenceZone: TimeZone, _ context: Context
  ) -> Calculator.Result {
    let style = context.style(zone)
    let time = instant.formatted(style.hour().minute())
    let shown =
      switch dayNumber(instant, in: zone) - dayNumber(reference, in: referenceZone) {
      case 1: String(localized: "launcher.time.tomorrow", defaultValue: "明天 \(time)")
      case -1: String(localized: "launcher.time.yesterday", defaultValue: "昨天 \(time)")
      default: time
      }
    return Calculator.Result(
      display: shown, payload: shown,
      note: "\(name) · \(instant.formatted(style.month().day().weekday(.wide)))", writesBack: false)
  }

  /// 那个时区里的第几天（从 1970-01-01 数），比两边是不是同一天用
  private static func dayNumber(_ date: Date, in zone: TimeZone) -> Int {
    var calendar = Calendar(identifier: .gregorian)
    calendar.timeZone = zone
    let parts = calendar.dateComponents([.year, .month, .day], from: date)
    calendar.timeZone = .gmt
    let start = calendar.date(from: parts) ?? date
    return Int((start.timeIntervalSince1970 / 86_400).rounded(.down))
  }

  /// 钟点：「3pm」「3:30 pm」「15:00」「下午3点」「3点半」「晚上8点15分」；光一个数（「15」）不算
  private static func clock(
    period: Substring?, hour: Substring, separator: Substring?, minute: Substring?,
    meridiem: Substring?
  ) -> (hour: Int, minute: Int)? {
    guard var h = Int(hour), period != nil || separator != nil || meridiem != nil,
      separator != ":" || (minute != nil && minute != "半")
    else { return nil }
    let m = minute == "半" ? 30 : minute.flatMap { Int($0) } ?? 0
    guard (0...59).contains(m) else { return nil }
    if let meridiem {
      guard (1...12).contains(h) else { return nil }
      h = h % 12 + (meridiem.hasPrefix("p") ? 12 : 0)
    } else if let period {
      switch period {
      case "下午": if h < 12 { h += 12 }
      // 「晚上12点」是半夜，不是中午
      case "傍晚", "晚上": h = h == 12 ? 0 : h < 12 ? h + 12 : h
      case "中午": if (1...10).contains(h) { h += 12 }
      case "凌晨": if h == 12 { h = 0 }
      default: break
      }
    }
    guard (0...23).contains(h) else { return nil }
    return (h, m)
  }

  /// 最靠前的城市名（同一处取最长的）：在文字里的位置、哪个城市、表里的写法。头一个字都不在文字里的名字不去找
  /// （一百多个名字挨个 range(of:) 是这里最贵的一步）
  private static func firstPlace(in text: String) -> (Range<String.Index>, Int, String)? {
    let present = Set(text)
    var best: (range: Range<String.Index>, place: Int, shown: String)?
    for (name, shown, place) in names {
      guard let head = name.first, present.contains(head), let range = text.range(of: name) else {
        continue
      }
      if best.map({ range.lowerBound < $0.range.lowerBound }) ?? true {
        best = (range, place, shown)
      }
    }
    return best.map { ($0.range, $0.place, $0.shown) }
  }

  private static func onlyFillers(_ text: String) -> Bool {
    var rest = text
    for word in chineseFillers { rest = rest.replacing(word, with: " ") }
    return rest.split(whereSeparator: { $0.isWhitespace || ",，=→>-".contains($0) })
      .allSatisfy { englishFillers.contains(String($0)) }
  }
}
