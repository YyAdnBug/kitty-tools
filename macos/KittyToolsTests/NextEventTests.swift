// 刘海岛上的「下一个日程」（2026-11-14）：挑哪一个、什么时候挂、会议链接认哪些、挂在岛上什么样。
// 只测纯函数：不碰 EventKit（碰了会弹「日历」授权框、读到用户真的日程）。

import Foundation
import Testing

@testable import KittyTools

@MainActor
struct NextEventTests {
  private let now = Date(timeIntervalSince1970: 1_000_000)

  private func entry(
    _ title: String, in minutes: Double, allDay: Bool = false, declined: Bool = false,
    location: String? = nil, url: URL? = nil, notes: String? = nil
  ) -> NextEvent.Entry {
    let start = now.addingTimeInterval(minutes * 60)
    return NextEvent.Entry(
      id: title, title: title, start: start, end: start.addingTimeInterval(1800),
      isAllDay: allDay, declined: declined, location: location, url: url, notes: notes)
  }

  /// 还没开始的里面最早的；全天的、拒绝 / 取消的、已经开始的不算
  @Test func picksEarliestUpcoming() {
    let picked = NextEvent.pick(
      [
        entry("下午的", in: 240), entry("周会", in: 25), entry("全天", in: 5, allDay: true),
        entry("拒绝了的", in: 10, declined: true), entry("正在开的", in: -5),
      ], now: now)
    #expect(picked?.title == "周会")
    #expect(NextEvent.pick([entry("正在开的", in: -5)], now: now) == nil)
    #expect(NextEvent.pick([], now: now) == nil)
    // 同一刻开始的按标题排（哪个在前都行，要的是每次挑出来同一个）
    #expect(NextEvent.pick([entry("b", in: 30), entry("a", in: 30)], now: now)?.title == "a")
    #expect(NextEvent.pick([entry("a", in: 30), entry("b", in: 30)], now: now)?.title == "a")
  }

  /// 开始前 10 分钟才挂；挂着时等到开始那一刻再看；还早就等到该挂的那一刻，最远 6 小时后再看一遍
  @Test func planShowsTenMinutesBefore() {
    let soon = entry("周会", in: 8)
    let shown = NextEvent.plan(soon, now: now)
    #expect(shown.shows && shown.next == soon.start)
    let edge = NextEvent.plan(entry("周会", in: 10), now: now)
    #expect(edge.shows)
    let later = entry("周会", in: 25)
    let waiting = NextEvent.plan(later, now: now)
    #expect(!waiting.shows && waiting.next == later.start.addingTimeInterval(-600))
    let far = NextEvent.plan(entry("明天的", in: 20 * 60), now: now)
    #expect(!far.shows && far.next == now.addingTimeInterval(NextEvent.recheck))
    let none = NextEvent.plan(nil, now: now)
    #expect(!none.shows && none.next == now.addingTimeInterval(NextEvent.recheck))
  }

  /// 第七轮体检 U3：开始后再挂 5 分钟（几个里取最晚开始的），下一个到了开始前 lead 就让给它；提前量能选，不是那几档的当 10 分钟
  @Test func startedEventsStayFiveMinutes() throws {
    let started = entry("周会", in: -2)
    #expect(NextEvent.pick([started], now: now) == started)
    #expect(
      NextEvent.pick([entry("早会", in: -6), started, entry("站会", in: -4)], now: now) == started)
    // 下一个还没到开始前 lead：照挂刚开始的；到了就换过去
    #expect(NextEvent.pick([started, entry("评审", in: 12)], now: now) == started)
    #expect(NextEvent.pick([started, entry("评审", in: 8)], now: now)?.title == "评审")
    #expect(NextEvent.pick([started, entry("评审", in: 8)], now: now, lead: 300) == started)
    // 挂到开始后 5 分钟再看
    let plan = NextEvent.plan(started, now: now)
    #expect(plan.shows && plan.next == started.start.addingTimeInterval(NextEvent.grace))
    // 挂着刚开始的时：下一个到了开始前 lead 的那一刻也要再看
    let schedule = NextEvent.schedule([started, entry("评审", in: 12)], now: now, lead: 600)
    #expect(schedule.shown == started && schedule.next == now.addingTimeInterval(120))
    let alone = NextEvent.schedule([started], now: now, lead: 600)
    #expect(alone.shown == started && alone.next == started.start.addingTimeInterval(300))
    // 提前量
    let soon = entry("周会", in: 3)
    #expect(!NextEvent.plan(soon, now: now, lead: 60).shows)
    #expect(NextEvent.plan(soon, now: now, lead: 300).shows)
    #expect(
      NextEvent.schedule([soon], now: now, lead: 60).next == soon.start.addingTimeInterval(-60))
    let suite = TestDefaults.name("next-event-tests")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    #expect(NextEvent.lead(defaults) == 600)
    defaults.set(5, forKey: Prefs.islandNextEventLead)
    #expect(NextEvent.lead(defaults) == 300)
    defaults.set(7, forKey: Prefs.islandNextEventLead)
    #expect(NextEvent.lead(defaults) == 600)
    // 不到 5 分钟就结束的：挂到结束、结束了不再挂（评审）
    let short = NextEvent.Entry(
      id: "短会", title: "短会", start: now.addingTimeInterval(-60), end: now.addingTimeInterval(60))
    #expect(NextEvent.plan(short, now: now).next == short.end)
    #expect(NextEvent.pick([short], now: now.addingTimeInterval(61)) == nil)
    // 零长的、结束写得比开始还早的：同样挂 5 分钟（对标排查 island-A4）
    for length in [0.0, -600] {
      let point = NextEvent.Entry(
        id: "吃药", title: "吃药", start: now, end: now.addingTimeInterval(length))
      #expect(NextEvent.pick([point], now: now.addingTimeInterval(1)) == point)
      #expect(NextEvent.plan(point, now: now).next == now.addingTimeInterval(NextEvent.grace))
      #expect(NextEvent.pick([point], now: now.addingTimeInterval(NextEvent.grace)) == nil)
    }
    // 导入的文件里不在几档的夹到最近的一档（一样近取小的）
    #expect(NextEvent.snappedLead(7) == 5 && NextEvent.snappedLead(8) == 10)
    #expect(NextEvent.snappedLead(0) == 1 && NextEvent.snappedLead(60) == 15)
    #expect(NextEvent.snappedLead(3) == 1)
    // 每天重复的日程各次共用一个编号：响没响按「编号@开始时刻」记，第二天那次照响（评审）
    let tomorrow = NextEvent.Entry(
      id: started.id, title: started.title, start: started.start.addingTimeInterval(86400),
      end: started.end.addingTimeInterval(86400))
    #expect(NextEvent.occurrence(started) != NextEvent.occurrence(tomorrow))
    #expect(NextEvent.occurrence(started) == NextEvent.occurrence(started))
    // 开始后：标题写「已开始」、右耳往上数
    let activity = NextEvent.activity(started, started: true, join: { _ in }, openCalendar: {})
    #expect(activity.title == "已开始：周会" && activity.trailing == .elapsed(since: started.start))
  }

  /// 会议链接：只认 https、主机是认得的那几家（含子域名）；先看日程自己的网址，再从地点、备注里找
  @Test func meetingLinks() throws {
    let zoom = try #require(URL(string: "https://us02web.zoom.us/j/123456?pwd=abc"))
    #expect(NextEvent.meetingURL(entry("会", in: 5, url: zoom)) == zoom)
    #expect(
      NextEvent.meetingURL(entry("会", in: 5, location: "https://meet.google.com/abc-defg-hij"))?
        .host() == "meet.google.com")
    #expect(
      NextEvent.meetingURL(
        entry("会", in: 5, notes: "议程见附件\n入会：https://meeting.tencent.com/dm/AbCd 密码 1234"))?
        .host() == "meeting.tencent.com")
    // 不带协议的、http 的：主机认得就换成 https 再开
    #expect(
      NextEvent.meetingURL(entry("会", in: 5, notes: "入会 zoom.us/j/123456"))?.absoluteString
        == "https://zoom.us/j/123456")
    #expect(
      NextEvent.meetingURL(entry("会", in: 5, location: "http://zoom.us/j/1"))?.scheme == "https")
    // 很长的邀请信：入会的那一段在信尾也找得到
    let letter = String(repeating: "客套话。", count: 3000) + "\nhttps://teams.microsoft.com/l/x"
    #expect(NextEvent.meetingURL(entry("会", in: 5, notes: letter))?.host() == "teams.microsoft.com")
    // 录像、帮助页、频道页排在前面：跳过，取进会的那条；只有这种时照旧给第一个
    let recap =
      "上次的录像 https://us02web.zoom.us/rec/share/abc 帮助 https://support.zoom.us/hc/x "
      + "入会 https://us02web.zoom.us/j/42"
    #expect(
      NextEvent.meetingURL(entry("会", in: 5, notes: recap))?.absoluteString
        == "https://us02web.zoom.us/j/42")
    #expect(
      NextEvent.meetingURL(entry("会", in: 5, notes: "https://zoom.us/rec/share/abc"))?.path()
        == "/rec/share/abc")
    // 不认得的主机、长得像的主机、带用户名骗人的、别的协议：不给「加入会议」
    for text in [
      "https://example.com/meeting", "https://notzoom.us/j/1", "https://zoom.us.evil.example/j/1",
      "https://zoom.us@evil.example/j/1", "zoommtg://zoom.us/join?confno=1", "三楼会议室",
    ] {
      #expect(NextEvent.meetingURL(entry("会", in: 5, location: text, notes: text)) == nil)
    }
    // 日程自己的网址不认得时，接着从地点里找
    let docs = try #require(URL(string: "https://docs.example.com/agenda"))
    #expect(
      NextEvent.meetingURL(
        entry("会", in: 5, location: "https://teams.microsoft.com/l/meetup-join/x", url: docs))?
        .host() == "teams.microsoft.com")
  }

  /// 挂在岛上：类别同提醒的倒数、倒数到开始；有会议链接时第一个按钮是「加入会议」（只能点按钮：点岛本身是「打开日历」，
  /// 第五轮体检 E4），没有就只有「打开日历」；
  /// 第二行是时间和地点（地点是网址的不写）；空标题、超长标题收拾过
  @Test func activityOnIsland() throws {
    let utc = try #require(TimeZone(identifier: "UTC"))
    var joined: URL?
    var opened = 0
    let meeting = entry(
      "周会", in: 8, location: "会议室 A\n三楼", url: URL(string: "https://zoom.us/j/1"))
    let activity = NextEvent.activity(meeting, join: { joined = $0 }, openCalendar: { opened += 1 })
    #expect(activity.id == NextEvent.activityID && activity.kind == .event)
    // 比保持唤醒、提醒的倒数要紧（它们一挂几个小时），让给录制
    #expect(Island.Activity.Kind.event > .awake && Island.Activity.Kind.event > .reminder)
    #expect(Island.Activity.Kind.event < .progress)
    #expect(activity.trailing == .countdown(to: meeting.start) && activity.symbol == "calendar")
    #expect(activity.actions.map(\.title) == ["加入会议", "打开日历"])
    #expect(activity.actions.map(\.opens) == [false, true])
    activity.actions[0].run()
    activity.actions[1].run()
    #expect(joined?.host() == "zoom.us" && opened == 1)
    // 1_000_000 秒 = 1970-01-12 13:46:40 UTC，8 分钟后 13:54 开始、开半小时
    let detail = NextEvent.detail(meeting, timeZone: utc)
    #expect(detail.hasSuffix(" · 会议室 A") && detail.contains("–"))
    let plain = NextEvent.activity(entry("  ", in: 8), join: { _ in }, openCalendar: {})
    #expect(plain.title == "日程" && plain.actions.map(\.title) == ["打开日历"])
    #expect(plain.actions[0].opens)
    #expect(!NextEvent.detail(entry("会", in: 8, location: "https://zoom.us/j/1")).contains("·"))
    let long = NextEvent.activity(
      entry(String(repeating: "长", count: 500), in: 8), join: { _ in }, openCalendar: {})
    #expect(long.title.count == 200)
  }

  /// 那一张上的月历：一周一行、从系统设的那一天起，头尾补满整周（借来的格子不算这个月的）；今天、周末标出来
  @Test func monthGrid() throws {
    var calendar = Calendar(identifier: .gregorian)
    calendar.timeZone = try #require(TimeZone(identifier: "UTC"))
    func day(_ year: Int, _ month: Int, _ day: Int) throws -> Date {
      try #require(calendar.date(from: DateComponents(year: year, month: month, day: day, hour: 9)))
    }
    // 2026 年 11 月 1 日是星期天：从星期天起正好 5 行，最后一行 29、30 后面是借来的 5 格
    calendar.firstWeekday = 1
    let november = MonthGrid.weeks(of: try day(2026, 11, 14), calendar: calendar)
    #expect(november.count == 5 && november.allSatisfy { $0.count == 7 })
    #expect(november[0].map(\.number) == [1, 2, 3, 4, 5, 6, 7] && november[0][0].inMonth)
    #expect(november[4].map(\.inMonth) == [true, true, false, false, false, false, false])
    #expect(november[1][6].isToday && november[1][6].number == 14)
    #expect(november.joined().filter(\.isToday).count == 1)
    #expect(november[0][0].isWeekend && november[0][6].isWeekend && !november[0][1].isWeekend)
    #expect(MonthGrid.header(calendar: calendar) == ["日", "一", "二", "三", "四", "五", "六"])
    #expect(MonthGrid.weekday(of: try day(2026, 11, 14), calendar: calendar) == "周六")
    // 从星期一起：1 号（星期天）排在第一行最后，一共 6 行
    calendar.firstWeekday = 2
    let monday = MonthGrid.weeks(of: try day(2026, 11, 14), calendar: calendar)
    #expect(
      monday.count == 6
        && monday[0].map(\.inMonth) == [false, false, false, false, false, false, true])
    #expect(monday[0][6].number == 1 && monday[5][0].number == 30 && monday[5][0].inMonth)
    #expect(MonthGrid.header(calendar: calendar) == ["一", "二", "三", "四", "五", "六", "日"])
    // 2026 年 2 月：28 天、1 号是星期天，从星期天起正好 4 行，一格都不借
    calendar.firstWeekday = 1
    let february = MonthGrid.weeks(of: try day(2026, 2, 3), calendar: calendar)
    #expect(february.count == 4 && february.joined().allSatisfy(\.inMonth))
    // 闰年 2 月有 29 号
    #expect(
      MonthGrid.weeks(of: try day(2028, 2, 29), calendar: calendar).joined().contains {
        $0.number == 29 && $0.inMonth && $0.isToday
      })
  }

  /// 月历旁边今天的日程：全天的在前、其余按开始时刻；结束了的、拒绝的不列；最多三条、另记还有几条
  @Test func todaysAgenda() throws {
    let utc = try #require(TimeZone(identifier: "UTC"))
    let agenda = NextEvent.today(
      [
        entry("晚上的", in: 300), entry("刚开完的", in: -60), entry("正在开的", in: -10),
        entry("拒绝的", in: 30, declined: true), entry("纪念日", in: -600, allDay: true),
        entry("  ", in: 60), entry("下午的", in: 120),
      ], now: now, timeZone: utc)
    #expect(agenda.items.map(\.title) == ["纪念日", "正在开的", "日程"])
    #expect(agenda.more == 2 && agenda.items[0].time == "全天")
    // 1_000_000 秒 = 13:46:40 UTC；10 分钟前开始的那个写的是它的开始时刻
    #expect(agenda.items[1].time.contains("36"))
    #expect(NextEvent.today([], now: now) == Island.Agenda(items: [], more: 0))
    // 每天重复、跨零点的日程：昨天那次和今天那次编号一样，列出来的两行各有各的 id
    var last = entry("睡眠", in: -300)
    last.id = "repeat"
    last.end = now.addingTimeInterval(60)
    var next = entry("睡眠", in: 500)
    next.id = "repeat"
    let nights = NextEvent.today([last, next], now: now)
    #expect(nights.items.count == 2 && Set(nights.items.map(\.id)).count == 2)
    let long = NextEvent.today([entry(String(repeating: "长", count: 300), in: 5)], now: now)
    #expect(long.items[0].title.count == 80)
  }

  /// 开始时怎么提醒（第七轮体检 N6）：照设置；专注模式、开会、录屏录音、状态屏、锁屏（quiet）一律照常；刘海上已经挂着提醒的卡时
  /// 边框那一档（要挂卡）不顶掉它、照常，全屏照出（评审 1、8）
  @Test func startAlertFollowsQuietAndPin() {
    for setting in NextEvent.StartAlert.allCases {
      #expect(NextEvent.startAlert(setting, quiet: false, pinnedByOther: false) == setting)
      #expect(NextEvent.startAlert(setting, quiet: true, pinnedByOther: false) == .normal)
    }
    #expect(NextEvent.startAlert(.glow, quiet: false, pinnedByOther: true) == .normal)
    #expect(NextEvent.startAlert(.full, quiet: false, pinnedByOther: true) == .full)
    // 卡上的标题同刘海上那一条：「已开始：周会」，空标题写「日程」；同一刻开始了几个：「… 等 N 个」
    #expect(NextEvent.startedTitle(entry("周会", in: -1)) == "已开始：周会")
    #expect(NextEvent.startedTitle(entry("  ", in: -1)) == "已开始：日程")
    #expect(NextEvent.startedTitle(entry("周会", in: -1), together: 3) == "已开始：周会 等 3 个")
  }

  /// 同一刻开始的几个会合成一张卡（评审 3）：开始的这一个在最前、其余按标题；不同时刻的、全天的、拒绝 / 取消的不算
  @Test func meetingsStartingTogether() {
    let first = entry("周会", in: 0)
    let group = NextEvent.startingTogether(
      first,
      in: [
        first, entry("B 评审", in: 0), entry("A 同步", in: 0), entry("晚一分钟", in: 1),
        entry("全天", in: 0, allDay: true), entry("拒绝了的", in: 0, declined: true),
      ])
    #expect(group.map(\.title) == ["周会", "A 同步", "B 评审"])
    #expect(NextEvent.startingTogether(first, in: []).map(\.title) == ["周会"])
  }

  /// 刘海上「挂着」的位置（评审 1）：日程先挂、提醒后挂 → 日程被顶掉（onDisplaced 一次），日程收卡收不掉提醒的；
  /// 提醒先挂着 → 日程的边框那一档不挂（startAlert 看 pinOwner），提醒照旧挂着
  @Test func pinOwnersDoNotCloseEachOther() {
    let island = Island(showing: nil, geometry: .notch(width: 212, height: 37.5))
    var displaced = 0
    island.pin(
      "已开始：周会", detail: nil, symbol: "calendar", actions: [], owner: NextEvent.pinOwner,
      onDisplaced: { displaced += 1 }, onClose: {})
    #expect(island.pinOwner == NextEvent.pinOwner)
    island.pin(
      "喝水", detail: nil, symbol: "alarm.fill", actions: [], owner: ReminderCenter.pinOwner,
      onClose: {})
    #expect(displaced == 1 && island.pinOwner == ReminderCenter.pinOwner)
    // 日程那边到点收卡：只收自己的，提醒的卡还在
    island.unpin(owner: NextEvent.pinOwner)
    #expect(island.pinOwner == ReminderCenter.pinOwner)
    // 提醒挂着时日程的边框照常（不再挂）
    let byOther = island.pinOwner.map { $0 != NextEvent.pinOwner } ?? false
    #expect(NextEvent.startAlert(.glow, quiet: false, pinnedByOther: byOther) == .normal)
    // 提醒自己换内容（几条合成一条）不算顶掉别人；处理完收得掉
    island.pin(
      "喝水 · 起来走走", detail: nil, symbol: "alarm.fill", actions: [],
      owner: ReminderCenter.pinOwner, onClose: {})
    #expect(displaced == 1)
    island.unpin(owner: ReminderCenter.pinOwner)
    #expect(island.pinOwner == nil)
  }
}
