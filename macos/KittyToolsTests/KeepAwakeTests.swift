// 保持唤醒（第一个插件，2026-11-12）的纯函数：定时的时段（工作日、跨午夜、全天、关着）、下一次要变的时刻、偏好里读写，
// 启动器「awake …」的解析和那几行，剩多久的说法；插件没添加时启动器里「添加…插件」那一行。执行层（断言、到点、醒来）不测。

import Foundation
import Testing

@testable import KittyTools

struct KeepAwakeTests {
  private let calendar: Calendar = {
    var calendar = Calendar(identifier: .gregorian)
    calendar.timeZone = TimeZone(identifier: "Asia/Shanghai")!
    return calendar
  }()

  /// 2026-11-16 是周一
  private func date(_ day: Int, _ hour: Int, _ minute: Int = 0) -> Date {
    calendar.date(
      from: DateComponents(year: 2026, month: 11, day: day, hour: hour, minute: minute))!
  }

  @Test func workdaysWindow() {
    let plan = KeepAwakePlan.Schedule(isOn: true)
    #expect(plan.contains(date(16, 10), calendar: calendar))
    #expect(!plan.contains(date(16, 8, 59), calendar: calendar))
    #expect(!plan.contains(date(16, 18), calendar: calendar))  // 结束那一刻已经出了时段
    #expect(!plan.contains(date(21, 10), calendar: calendar))  // 周六
    #expect(plan.nextChange(after: date(16, 8), calendar: calendar) == date(16, 9))
    #expect(plan.nextChange(after: date(16, 10), calendar: calendar) == date(16, 18))
    // 周五下班之后：下一次是下周一 9 点
    #expect(plan.nextChange(after: date(20, 19), calendar: calendar) == date(23, 9))
    #expect(plan.summary == "工作日 9:00–18:00")
  }

  /// 结束早于开始 = 跨午夜，算在开始那天：周五 22:00 管到周六 2:00，周四晚上不算
  @Test func overnightWindow() {
    let plan = KeepAwakePlan.Schedule(isOn: true, weekdays: [6], start: 22 * 60, end: 2 * 60)
    #expect(plan.contains(date(20, 23), calendar: calendar))
    #expect(plan.contains(date(21, 1), calendar: calendar))
    #expect(!plan.contains(date(21, 3), calendar: calendar))
    #expect(!plan.contains(date(19, 23), calendar: calendar))
    #expect(plan.nextChange(after: date(21, 1), calendar: calendar) == date(21, 2))
    #expect(plan.summary == "周五 22:00–次日 2:00")
  }

  /// 开始等于结束 = 那天整整 24 小时；定时关着的什么都不算
  @Test func allDayAndOff() {
    let allDay = KeepAwakePlan.Schedule(isOn: true, weekdays: Set(1...7), allDay: true)
    #expect(allDay.contains(date(22, 12), calendar: calendar))
    #expect(allDay.summary == "每天 全天")
    // 每天全天：一直在时段里，没有「下一次要变」（半夜的接缝不算）
    #expect(allDay.nextChange(after: date(22, 12), calendar: calendar) == nil)
    let sunday = KeepAwakePlan.Schedule(isOn: true, weekdays: [1], allDay: true)
    #expect(sunday.contains(date(22, 23, 59), calendar: calendar))
    #expect(!sunday.contains(date(23, 0, 30), calendar: calendar))
    // 工作日全天：周一到周五连成一段，下一次变是周六 0 点（不是每个半夜）
    let workdays = KeepAwakePlan.Schedule(isOn: true, allDay: true)
    #expect(workdays.nextChange(after: date(17, 12), calendar: calendar) == date(21, 0))
    // 开始等于结束（拨时间时两边短暂相等）不当全天：那天没有时段
    let blank = KeepAwakePlan.Schedule(isOn: true, start: 9 * 60, end: 9 * 60)
    #expect(!blank.contains(date(16, 9), calendar: calendar))
    let off = KeepAwakePlan.Schedule()
    #expect(!off.contains(date(16, 10), calendar: calendar))
    #expect(off.nextChange(after: date(16, 8), calendar: calendar) == nil)
    let noDays = KeepAwakePlan.Schedule(isOn: true, weekdays: [])
    #expect(noDays.nextChange(after: date(16, 8), calendar: calendar) == nil)
  }

  /// 偏好里读写：往返不变；读不出的回到默认；越界的夹回来
  @Test func scheduleStorage() {
    let plan = KeepAwakePlan.Schedule(isOn: true, weekdays: [1, 7], start: 60, end: 120)
    #expect(KeepAwakePlan.Schedule.decode(plan.encoded) == plan)
    #expect(KeepAwakePlan.Schedule.decode("") == KeepAwakePlan.Schedule())
    #expect(KeepAwakePlan.Schedule.decode("不是 JSON") == KeepAwakePlan.Schedule())
    let wild = KeepAwakePlan.Schedule.decode(
      #"{"isOn":true,"weekdays":[0,2,9],"start":-5,"end":99999}"#)
    #expect(wild.weekdays == [2] && wild.start == 0 && wild.end == 24 * 60 - 1)
    #expect(plan.summary == "周末 1:00–2:00")
  }

  /// 启动器「awake」后面那截：多久之后、到几点、无限期；时间以外只许剩连接词
  @Test func parsePhrases() {
    let now = date(16, 10)
    #expect(KeepAwakePlan.parse("", now: now, calendar: calendar) == .empty)
    #expect(KeepAwakePlan.parse("无限期", now: now, calendar: calendar) == .indefinitely)
    #expect(
      KeepAwakePlan.parse("2小时", now: now, calendar: calendar)
        == .until(now.addingTimeInterval(7200), label: "2 小时"))
    #expect(
      KeepAwakePlan.parse("90m", now: now, calendar: calendar)
        == .until(now.addingTimeInterval(5400), label: "1 小时 30 分钟"))
    #expect(
      KeepAwakePlan.parse("到18点", now: now, calendar: calendar)
        == .until(date(16, 18), label: "到 18:00"))
    #expect(
      KeepAwakePlan.parse("until 18:30", now: now, calendar: calendar)
        == .until(date(16, 18, 30), label: "到 18:30"))
    #expect(KeepAwakePlan.parse("喝水", now: now, calendar: calendar) == .invalid)
    #expect(KeepAwakePlan.parse("2小时 下载", now: now, calendar: calendar) == .invalid)
  }

  /// 英文（多语言第 10 批）：更新日志、设置页小字里的「awake 2h」「awake until 18:00」；多久之后借提醒的解析（2 hours、30 min、
  /// half an hour、for…），几点认 18:00、6pm、6:30 pm、tomorrow 8:00 / 9am，过了的钟点是明天；英文的「无限期」
  @Test func parseEnglish() {
    let now = date(16, 10)
    func parse(_ typed: String) -> KeepAwakePlan.Parsed {
      KeepAwakePlan.parse(KeepAwakePlan.query(typed) ?? typed, now: now, calendar: calendar)
    }
    func ends(_ typed: String) -> Date? {
      if case .until(let end, _) = parse(typed) { return end }
      return nil
    }
    #expect(ends("awake 2h") == now.addingTimeInterval(7200))
    #expect(ends("awake 2 hours") == now.addingTimeInterval(7200))
    #expect(ends("awake for 2 hours") == now.addingTimeInterval(7200))
    #expect(ends("awake 30 min") == now.addingTimeInterval(1800))
    #expect(ends("awake half an hour") == now.addingTimeInterval(1800))
    #expect(ends("awake 1.5 hours") == now.addingTimeInterval(5400))
    #expect(ends("awake until 18:00") == date(16, 18))
    #expect(ends("Awake till 18:30") == date(16, 18, 30))
    #expect(ends("awake until 6pm") == date(16, 18))
    #expect(ends("awake until 6:30 PM") == date(16, 18, 30))
    #expect(ends("awake until 12am") == date(17, 0))
    // 过了的钟点是明天；tomorrow 不带 am / pm 的照 24 小时制
    #expect(ends("awake until 9am") == date(17, 9))
    #expect(ends("awake until tomorrow 8:00") == date(17, 8))
    #expect(ends("awake until tomorrow at 9am") == date(17, 9))
    #expect(parse("awake indefinitely") == .indefinitely && parse("awake forever") == .indefinitely)
    // 认不出的不猜：英文的别的字、13pm、只写一个数
    #expect(parse("awake until lunch") == .invalid)
    #expect(parse("awake 13pm") == .invalid && parse("awake 6") == .invalid)
    #expect(parse("awake 2 hours download") == .invalid)
  }

  @Test func wording() {
    let now = date(16, 10)
    #expect(KeepAwakePlan.remaining(until: nil, now: now) == "无限期")
    #expect(
      KeepAwakePlan.remaining(until: now.addingTimeInterval(72 * 60), now: now) == "还剩 1 小时 12 分")
    #expect(KeepAwakePlan.remaining(until: now.addingTimeInterval(7200), now: now) == "还剩 2 小时")
    #expect(KeepAwakePlan.remaining(until: now.addingTimeInterval(42 * 60), now: now) == "还剩 42 分")
    #expect(KeepAwakePlan.remaining(until: now.addingTimeInterval(30), now: now) == "还剩不到 1 分钟")
    #expect(KeepAwakePlan.moment(date(16, 18, 5), now: now, calendar: calendar) == "18:05")
    #expect(KeepAwakePlan.moment(date(17, 8), now: now, calendar: calendar) == "明天 8:00")
    #expect(KeepAwakePlan.query("awake 2h") == "2h")
    #expect(KeepAwakePlan.query("Awake 到18点") == "到18点")
    #expect(KeepAwakePlan.query("awake") == nil && KeepAwakePlan.query("awakening") == nil)
    // 中文关键词后面不打空格也认；只打关键词本身不算
    #expect(KeepAwakePlan.query("保持唤醒2小时") == "2小时" && KeepAwakePlan.query("保持唤醒") == nil)
  }

  /// 「awake …」那几行：什么都没写列五档（编号各不相同）；开着时第一行是停止；认不出给提示
  @Test func launcherRows() {
    let now = date(16, 10)
    let presets = LauncherModel.keepAwakeItems("", status: nil, now: now, calendar: calendar)
    #expect(
      presets.map(\.title) == ["保持唤醒 30 分钟", "保持唤醒 1 小时", "保持唤醒 2 小时", "保持唤醒 5 小时", "保持唤醒 无限期"])
    #expect(Set(presets.map(\.id)).count == presets.count)
    #expect(presets[1].subtitle == "到 11:00" && presets[4].subtitle == "直到你停止")
    let running = LauncherModel.keepAwakeItems(
      "2小时", status: "还剩 42 分", now: now, calendar: calendar)
    #expect(running.map(\.title) == ["停止保持唤醒", "保持唤醒 2 小时"])
    #expect(running[0].subtitle == "保持唤醒中 · 还剩 42 分" && running[1].payload == "2小时")
    let bad = LauncherModel.keepAwakeItems("喝水", status: nil, now: now, calendar: calendar)
    #expect(bad.map(\.target) == [LauncherModel.awakePrefix + "hint"])
  }

  /// 没添加的插件：打全了名字或关键词（后面还能接别的）、英文打了 4 个字母以上、中文 2 个字以上才出那一行；添加了就不出
  @Test func pluginOffers() {
    func offered(_ typed: String, added: Set<Feature> = []) -> [String] {
      LauncherModel.pluginOffers(for: typed, added: added).map(\.title)
    }
    #expect(offered("awake") == ["添加「保持唤醒」插件"])
    #expect(offered("awake 2小时") == ["添加「保持唤醒」插件"])
    #expect(offered("awak") == ["添加「保持唤醒」插件"])
    #expect(offered("保持") == ["添加「保持唤醒」插件"])
    #expect(offered("保持唤醒2小时") == ["添加「保持唤醒」插件"])
    #expect(offered("ca").isEmpty && offered("aw").isEmpty && offered("safari").isEmpty)
    #expect(offered("awake", added: [.keepAwake]).isEmpty)
    // 2026-11-13 转过来的插件：打名字、关键词同样出（没添加提醒时打「remind 10分钟 喝水」也出）
    #expect(offered("便签") == ["添加「便签」插件"] && offered("note") == ["添加「便签」插件"])
    #expect(offered("remind 10分钟 喝水") == ["添加「提醒」插件"])
    #expect(offered("刘海") == ["添加「刘海岛」插件"] && offered("dock") == ["添加「程序坞预览」插件"])
    #expect(offered("便签", added: [.notes]).isEmpty)
    // 英文的词后面紧跟字母、数字的不算（评审 6）；后面是空格、汉字的照算
    #expect(
      offered("docker").isEmpty && offered("notebook").isEmpty && offered("statusbar").isEmpty)
    #expect(offered("dock 预览") == ["添加「程序坞预览」插件"])
    let row = LauncherModel.pluginOffers(for: "防息屏", added: [])
    #expect(row.first?.target == LauncherModel.pluginPrefix + Feature.keepAwake.rawValue)
  }

  /// 「这些 App 开着时」（第七轮体检 N7）：名单里正开着的按名单的顺序取第一个；bundle id 不分大小写；没开着、名单空着是 nil
  @Test func appTrigger() {
    let running = [
      (id: "com.apple.Safari", name: "Safari"), (id: "com.apple.dt.Xcode", name: "Xcode"),
      (id: "com.apple.dt.Xcode", name: "Xcode 2"),
    ]
    #expect(KeepAwakePlan.trigger(["com.apple.dt.Xcode"], running: running) == "Xcode")
    #expect(
      KeepAwakePlan.trigger(
        ["com.example.none", "com.apple.safari", "com.apple.dt.Xcode"], running: running)
        == "Safari")
    #expect(KeepAwakePlan.trigger(["com.example.none"], running: running) == nil)
    #expect(KeepAwakePlan.trigger([], running: running) == nil)
    #expect(KeepAwakePlan.trigger(["com.apple.Safari"], running: []) == nil)
    // 本 App 自己（一直开着）不算
    let own = [(id: "com.yy.kitty-tools.native", name: "Kitty Tools")]
    #expect(
      KeepAwakePlan.trigger(
        ["com.yy.kitty-tools.native"], running: own, own: "com.yy.kitty-tools.native")
        == nil)
  }

  /// 手动那一段在刘海岛上（刘海岛扩展 C3）：类别是保持唤醒，到点的写倒数、无限期不写数，卡片上一个「停止」
  @Test @MainActor func islandActivity() {
    var stopped = 0
    let end = Date(timeIntervalSince1970: 5000)
    let timed = KeepAwake.activity(until: end, display: true) { stopped += 1 }
    #expect(timed.id == KeepAwake.islandActivity && timed.kind == .awake)
    #expect(timed.trailing == .countdown(to: end) && timed.detail == "屏幕也不熄")
    #expect(
      Island.Activity.reading(timed.trailing, now: end.addingTimeInterval(-3600)) == "1:00:00")
    // 耳朵上写整点的小时（36 pt 放不下「1:00:00」）
    #expect(
      Island.Activity.wingReading(timed.trailing, now: end.addingTimeInterval(-7199)) == "1小时")
    #expect(timed.actions.map(\.title) == ["停止"])
    timed.actions.first?.run()
    #expect(stopped == 1)
    let forever = KeepAwake.activity(until: nil, display: false) {}
    #expect(forever.trailing == .none && forever.detail == "屏幕照常熄")
  }

  /// 接线：开一段 → 岛上有这个活动；换成到点的一段 → 原地换读数；只是偏好变了、样子没变 → 不重挂；
  /// 停 → 收掉；移除插件（stop）→ 收掉。岛是摆出来的（不建窗口），偏好用临时域
  @Test @MainActor func islandFollowsSession() throws {
    let suite = TestDefaults.name("keep-awake-island")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    let island = Island(showing: nil, geometry: .notch(width: 212, height: 37.5))
    let keepAwake = KeepAwake(defaults: defaults)
    keepAwake.island = island
    keepAwake.start()
    defer { keepAwake.stop() }
    func hung() -> Island.Activity? {
      island.activities.first { $0.id == KeepAwake.islandActivity }
    }
    #expect(hung() == nil)
    keepAwake.begin(until: nil, label: "无限期")
    #expect(hung()?.trailing == Island.Activity.Trailing.none && island.isShowingWings)
    let end = Date.now.addingTimeInterval(1800)
    keepAwake.begin(until: end, label: "30 分钟")
    #expect(hung()?.trailing == .countdown(to: end))
    // 样子没变不重挂：岛那边把活动丢了（刘海岛插件移除）之后，普通的一次跟上不会补，force 才补
    island.endActivity(KeepAwake.islandActivity)
    keepAwake.syncIsland()
    #expect(hung() == nil)
    keepAwake.syncIsland(force: true)
    #expect(hung() != nil)
    keepAwake.end()
    #expect(hung() == nil && !island.isShowingWings)
    keepAwake.begin(until: nil, label: "无限期")
    keepAwake.stop()
    #expect(hung() == nil)
  }

  /// 自动停（C1，12-18 评审后）：锁屏只在开着「锁屏后停」、而且是「屏幕也不熄」那一档时算（屏幕照常熄时熄屏就可能锁屏）；
  /// 低电量模式、电量低只在开着「电量低时停」、有电池又没接电源时算（台式机、接着电源都不算），锁屏排最前；
  /// 电量低停了以后要回到阈值 + 2 才不算（读数在阈值上下跳时不反复停开）
  @Test func pauseReasons() {
    func pause(
      locked: Bool = false, lowPower: Bool = false, power: (plugged: Bool, percent: Int)? = nil,
      display: Bool = true, lock: Bool = true, battery: Bool = true, threshold: Int = 20,
      paused: Bool = false
    ) -> KeepAwake.Pause? {
      KeepAwake.pause(
        locked: locked, lowPowerMode: lowPower, power: power, displayOn: display,
        stopOnLock: lock, stopOnBattery: battery, threshold: threshold, pausedForBattery: paused)
    }
    #expect(pause() == nil)
    #expect(pause(locked: true) == .locked)
    #expect(pause(locked: true, lock: false) == nil)
    #expect(pause(locked: true, display: false) == nil)
    #expect(pause(locked: true, lowPower: true, power: (false, 50)) == .locked)
    // 低电量模式：只在有电池、没接电源时
    #expect(pause(lowPower: true, power: (false, 80)) == .lowPowerMode)
    #expect(pause(lowPower: true, power: (true, 80)) == nil)
    #expect(pause(lowPower: true) == nil)
    #expect(pause(lowPower: true, power: (false, 80), battery: false) == nil)
    // 电量低
    #expect(pause(power: (false, 19)) == .battery(20))
    #expect(pause(power: (false, 20)) == nil)
    #expect(pause(power: (true, 5)) == nil)
    #expect(pause(power: (false, 40), threshold: 50) == .battery(50))
    #expect(pause(power: (false, 5), battery: false) == nil)
    // 回差：停着时 20、21 还算低，22 才接着来；接上电源马上接着来
    #expect(pause(power: (false, 20), paused: true) == .battery(20))
    #expect(pause(power: (false, 21), paused: true) == .battery(20))
    #expect(pause(power: (false, 22), paused: true) == nil)
    #expect(pause(power: (true, 20), paused: true) == nil)
    #expect(KeepAwake.Pause.battery(20).reason == "电量低于 20%")
    #expect(KeepAwake.batteryThresholds.contains(20))
  }

  /// 接线（C1）：开着低电量模式 / 电量低时手动开一段不开；临时偏好域里关掉「电量低时停」、「锁屏后停」后照常开。
  /// 本机此刻的电源和低电量模式读不准，所以只验「两个开关都关掉时一定开得了」
  @Test @MainActor func beginIgnoresPauseWhenSwitchedOff() throws {
    let suite = "keep-awake-pause-\(UUID().uuidString)"
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { defaults.removePersistentDomain(forName: suite) }
    defaults.set(false, forKey: Prefs.keepAwakeStopOnLock)
    defaults.set(false, forKey: Prefs.keepAwakeStopOnLowBattery)
    let keepAwake = KeepAwake(defaults: defaults)
    keepAwake.start()
    defer { keepAwake.stop() }
    keepAwake.begin(until: nil, label: "无限期")
    #expect(keepAwake.sessionEnd != nil && keepAwake.paused == nil && keepAwake.isActive)
  }

  /// 用户反馈（2026-12-29，0.12.0，插着电合盖）：「屏幕也不熄」、手动开着一段时锁屏。没碰过「锁屏后停」（nil）和关着的照旧
  /// 醒着，解锁后也在；自己打开的（true）才停、解锁不回来。电量那一半在这里关掉，免得照本机此刻的电量走
  @Test(arguments: [nil, false, true]) @MainActor func lockWhileSessionRuns(stopOnLock: Bool?)
    throws
  {
    #expect(Prefs.defaults[Prefs.keepAwakeStopOnLock] as? Bool == false)
    let suite = TestDefaults.name("keep-awake-lock")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    if let stopOnLock { defaults.set(stopOnLock, forKey: Prefs.keepAwakeStopOnLock) }
    defaults.set(false, forKey: Prefs.keepAwakeStopOnLowBattery)
    let keepAwake = KeepAwake(defaults: defaults)
    keepAwake.start()
    defer { keepAwake.stop() }
    keepAwake.begin(until: nil, label: "无限期")
    #expect(keepAwake.isActive && keepAwake.keepsDisplayOn)
    let stays = stopOnLock != true
    keepAwake.evaluate(announcing: true, lockedNow: true)
    #expect(keepAwake.isActive == stays)
    keepAwake.evaluate(announcing: true, lockedNow: false)
    #expect(keepAwake.isActive == stays && (keepAwake.sessionEnd != nil) == stays)
  }

  /// 同一个反馈：接着电源时，低电量模式、电量低都不停，只有锁屏会
  @Test func pluggedInOnlyLockPauses() {
    func pause(locked: Bool, stopOnLock: Bool = true) -> KeepAwake.Pause? {
      KeepAwake.pause(
        locked: locked, lowPowerMode: true, power: (true, 5), displayOn: true,
        stopOnLock: stopOnLock, stopOnBattery: true, threshold: 50, pausedForBattery: true)
    }
    #expect(pause(locked: false) == nil)
    #expect(pause(locked: true) == .locked)
    #expect(pause(locked: true, stopOnLock: false) == nil)
  }
}
