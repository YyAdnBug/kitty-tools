// 启动器算时区和日期（第七轮体检 N3）：TimeQuery 认的说法（中英）、换算出来的钟点和日期、「明天」「昨天」、
// 不写年份的日期取以后最近的，和对不上的不出一行（不和计算器、单位换算、普通搜索抢）。现在、本机时区、语言都是注入的。

import Foundation
import Testing

@testable import KittyTools

struct TimeQueryTests {
  /// 2026-12-07（星期一）23:30 北京时间：东京已经是 12 月 8 日，伦敦是 12 月 7 日 15:30
  let now = try! Date("2026-12-07T15:30:00Z", strategy: .iso8601)
  let zone = TimeZone(identifier: "Asia/Shanghai")!
  let locale = Locale(identifier: "zh_CN")

  private func result(_ query: String, english: Bool = false) -> Calculator.Result? {
    TimeQuery.result(
      for: query, now: now, zone: zone, locale: english ? Locale(identifier: "en_US") : locale,
      english: english)
  }

  private func expect(
    _ queries: [String], display: String, note: String,
    sourceLocation: SourceLocation = #_sourceLocation
  ) {
    for query in queries {
      let result = result(query)
      let got = "\(query) → \(result?.display ?? "nil") | \(result?.note ?? "nil")"
      #expect(result?.display == display, "\(got)", sourceLocation: sourceLocation)
      #expect(result?.payload == display, "\(got)", sourceLocation: sourceLocation)
      #expect(result?.note == note, "\(got)", sourceLocation: sourceLocation)
    }
  }

  @Test func timeThere() {
    expect(["东京时间", "东京几点", "东京现在几点"], display: "明天 00:30", note: "东京 · 12月8日 星期二")
    // 右边小字写用户打的那个名字（表里的写法），不换成标准名
    expect(["日本时间"], display: "明天 00:30", note: "日本 · 12月8日 星期二")
    expect(
      ["time in Tokyo", "Tokyo time", "what time is it in Tokyo?"], display: "明天 00:30",
      note: "Tokyo · 12月8日 星期二")
    expect(["北京时间", "北京时间现在几点"], display: "23:30", note: "北京 · 12月7日 星期一")
    expect(["上海时间"], display: "23:30", note: "上海 · 12月7日 星期一")
    expect(["UTC 时间", "utc time"], display: "15:30", note: "UTC · 12月7日 星期一")
    // 英文界面：城市写英文，钟点、日期跟着语言
    let english = result("Tokyo time", english: true)
    // 12:30 和 AM 之间是系统给的窄空格
    #expect(english?.display.contains("12:30") == true && english?.display.hasSuffix("AM") == true)
    #expect(english?.note == "Tokyo · Tuesday, Dec 8")
  }

  @Test func conversions() {
    expect(
      [
        "伦敦 3pm 是北京几点", "伦敦下午3点 北京", "伦敦 15:00 转北京", "伦敦 下午3点钟 是北京几点",
      ],
      display: "23:00", note: "北京 · 12月7日 星期一")
    expect(
      ["3pm London in Beijing", "3 PM London to Beijing"], display: "23:00",
      note: "Beijing · 12月7日 星期一")
    // 换过去是那边的第二天
    expect(["伦敦下午3点是东京几点"], display: "明天 00:00", note: "东京 · 12月8日 星期二")
    expect(["3pm London to Tokyo"], display: "明天 00:00", note: "Tokyo · 12月8日 星期二")
    // 没写目标城市：换成本机时间
    expect(["伦敦 3pm", "3pm london", "伦敦 下午3点"], display: "23:00", note: "北京 · 12月7日 星期一")
    expect(["纽约 9:30"], display: "22:30", note: "北京 · 12月7日 星期一")
    // 「那边今天」：东京已经是 8 日，东京 3 点半是本机 8 日凌晨
    expect(["东京 3点半"], display: "02:30", note: "北京 · 12月8日 星期二")
    expect(["东京晚上8点15分是伦敦几点"], display: "11:15", note: "伦敦 · 12月8日 星期二")
    // 换到前一天
    expect(["东京 早上8点 是 纽约 几点"], display: "昨天 18:00", note: "纽约 · 12月7日 星期一")
    // 「晚上12点」是半夜、「中午12点」是中午；「3点钟」；结尾的点被去掉了的「9 a.m.」
    expect(["伦敦 晚上12点", "伦敦 凌晨12点", "伦敦 0:00"], display: "08:00", note: "北京 · 12月7日 星期一")
    expect(["伦敦 中午12点", "伦敦 12pm"], display: "20:00", note: "北京 · 12月7日 星期一")
    expect(["伦敦 3点钟"], display: "11:00", note: "北京 · 12月7日 星期一")
    expect(["东京 9 a.m.", "东京 9am"], display: "08:00", note: "北京 · 12月8日 星期二")
  }

  @Test func dateOffsets() {
    expect(
      ["今天 + 30 天", "今天+30天", "30 天后", "30天以后", "today + 30 days", "in 30 days", "30 days later"],
      display: "2027年1月6日 星期三", note: "日期")
    expect(["30 days ago", "今天 - 30 天", "30天前"], display: "2026年11月7日 星期六", note: "日期")
    expect(["2 周后", "in 2 weeks", "2个星期后"], display: "2026年12月21日 星期一", note: "日期")
    expect(["3个月后", "today + 3 months"], display: "2027年3月7日 星期日", note: "日期")
    expect(["1 年后"], display: "2027年12月7日 星期二", note: "日期")
    #expect(result("今天 + 999999 年") == nil)
  }

  @Test func daysUntil() {
    expect(
      [
        "2027-01-01 还有几天", "距离 2027-01-01", "距2027/1/1还有多少天", "days until 2027-01-01",
        "2027年1月1日还有几天",
        "how many days until Jan 1, 2027",
      ],
      display: "还有 25 天", note: "2027年1月1日 星期五")
    expect(["距离 2026-12-01", "days since 2026-12-01"], display: "已过去 6 天", note: "2026年12月1日 星期二")
    expect(["2026-12-07 还有几天"], display: "今天", note: "2026年12月7日 星期一")
    // 不写年份：今年的已经过了就是明年的
    expect(["距离 12月1日"], display: "还有 359 天", note: "2027年12月1日 星期三")
  }

  @Test func weekdays() {
    expect(
      [
        "12月25日 星期几", "2026-12-25 是星期几", "12月25号周几", "what day is Dec 25",
        "what day of the week is 25 December 2026",
      ],
      display: "星期五", note: "2026年12月25日")
    // 今天的还是今年；已经过了的取明年
    expect(["12月7日 星期几"], display: "星期一", note: "2026年12月7日")
    expect(["12月1日星期几"], display: "星期三", note: "2027年12月1日")
    #expect(result("2月30日 星期几") == nil)
    // 不写年份的 2 月 29 日：往后找到下一个闰年
    expect(["2月29日 星期几"], display: "星期二", note: "2028年2月29日")
    #expect(result("2027-13-01 是星期几") == nil)
  }

  /// 对不上的不出一行：光有城市、光有钟点、城市名是别的词的一截、多出别的字、普通的搜索和算式
  @Test func ignoresOthers() {
    for query in [
      "东京", "时间", "3pm", "东京塔", "东京 北京 时间", "15 伦敦", "伦敦 25:00", "罗马尼亚时间", "chrome time",
      "times square", "iphone 15", "2024-01-01", "12*3", "10 km to mi", "today", "东京时间表", "距离",
      "30 天",
    ] {
      #expect(result(query) == nil, "\(query)")
    }
  }

  /// 走计算器那一行时同样出得来（不被算式、单位换算、汇率抢走），算式照旧是算式
  @Test func throughCalculator() {
    for query in [
      "东京时间", "伦敦 3pm 是北京几点", "3pm London to Tokyo", "今天 + 30 天", "today + 30 days", "in 30 days",
      "2027-01-01 还有几天", "days until 2027-01-01", "what day is Dec 25",
    ] {
      let calculated = Calculator.result(for: query, now: now, zone: zone)
      #expect(calculated != nil, "\(query)")
      #expect(
        calculated?.display == TimeQuery.result(for: query, now: now, zone: zone)?.display,
        "\(query)")
    }
    #expect(Calculator.result(for: "12*3", now: now, zone: zone)?.display == "36")
    // Tab 不写回：写回去「明天 00:30」这一行就没了；算式照旧写回接着算
    #expect(Calculator.item(for: "东京时间", now: now, zone: zone)?.completion == nil)
    #expect(Calculator.item(for: "12*3", now: now, zone: zone)?.completion == "36")
  }

  /// ↩ / ⌘C 时按那一刻再算：列出来以后过了一个小时，粘出去的是新的钟点；算式、汇率的原样
  @Test func refreshesWhenUsed() throws {
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    let item = try #require(Calculator.item(for: "东京时间", now: now, zone: zone))
    let later = now.addingTimeInterval(3600)
    model.clock = { (later, zone) }
    // 钟点的写法跟着宿主的语言和地区，不写死字面量
    #expect(model.refreshed(item).payload != item.payload)
    #expect(
      model.refreshed(item).payload
        == Calculator.result(for: "东京时间", now: later, zone: zone)?.payload)
    let math = try #require(Calculator.item(for: "12*3", now: now, zone: zone))
    #expect(model.refreshed(math).payload == "36")
  }
}
