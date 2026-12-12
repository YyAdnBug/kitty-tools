// 系统专注模式（Shell/SystemFocus.swift）：读日志那几个纯函数、提醒怎么合起来算（ReminderFocus.effective）。
// 样本是本机 macOS 27.0 的 donotdisturbd 原样写的（每行在 1062 字处被截断，previousState 后半截没了）

import Foundation
import Testing

@testable import KittyTools

struct SystemFocusTests {
  /// 定时的勿扰 22:00 打开（系统自带的写英文名）
  static let dndOn =
    #"Did receive state update, will handle; stateUpdate=<DNDStateUpdate: 0x77d4fc8d80; reason: scheduled; source: local; options: <none>; state: <DNDState: 0x77d4e942c0; suppressionState: while UI locked; startDate: 2026-11-17 13:00:00 +0000; userVisibleTransitionDate: 2026-11-17 23:20:00 +0000; userVisibleTransitionLifetimeType: schedule; activeModeConfiguration: <DNDMutableModeConfiguration: 0x77d487a580; mode: <DNDMode: 0x77d4807160; name: Do Not Disturb; modeIdentifier: com.apple.donotdisturb.mode.default; symbolImageName: moon.fill; tintColorName: systemIndigoColor; symbolDescriptor: (null); semanticType: 0; visibility: 0; identifier: 43ABFA76-85A7-44D2-8E31-84EA5286EB85; isPlaceHolder: NO>; impactsAvailability: default; dimsLockScreen: default>; activeModeIdentifier: com.apple.donotdisturb.mode.default>; previousState: <DNDState: 0x77d4e94f80; suppressionState: inactive; startDate: 2026-11-15 22:40:00 +0000; userVisibleTransitionDate: 2026-11-18 04:00:00 +0000; userVisibleTransitionLifetimeType: schedule; activeModeConfiguration: (null); activeModeI"#

  /// 自己建的「午睡」13:30 结束：新状态是 (null)，之前那个在 previousState 里
  static let napOff =
    #"Did receive state update, will handle; stateUpdate=<DNDStateUpdate: 0x780a867ae0; reason: scheduled; source: local; options: <none>; state: <DNDState: 0x780a8bd880; suppressionState: inactive; startDate: 2026-11-17 04:30:00 +0000; userVisibleTransitionDate: 2026-11-18 04:00:00 +0000; userVisibleTransitionLifetimeType: schedule; activeModeConfiguration: (null); activeModeIdentifier: (null)>; previousState: <DNDState: 0x780a831640; suppressionState: while UI locked; startDate: 2026-11-17 04:00:00 +0000; userVisibleTransitionDate: 2026-11-17 04:30:00 +0000; userVisibleTransitionLifetimeType: schedule; activeModeConfiguration: <DNDMutableModeConfiguration: 0x780ae1b500; mode: <DNDMode: 0x780a8040f0; name: 午睡; modeIdentifier: com.apple.donotdisturb.mode.headphones; symbolImageName: headphones; tintColorName: systemIndigoColor; symbolDescriptor: (null); semanticType: -1; visibility: 0; identifier: E723E9B4-50CC-4911-8AA3-04918B3F41AC; isPlaceHolder: NO>; impactsAvailability: default; dimsLockScreen: default>; activeModeIdentifier: com.apple.donotdistur"#

  static let nap = SystemFocus.Mode(
    id: "com.apple.donotdisturb.mode.headphones", name: "午睡", symbol: "headphones",
    tint: "systemIndigoColor")

  @Test func readsModeTurningOn() {
    let update = SystemFocus.update(fromMessage: Self.dndOn)
    #expect(
      update?.mode
        == SystemFocus.Mode(
          id: "com.apple.donotdisturb.mode.default", name: "Do Not Disturb", symbol: "moon.fill",
          tint: "systemIndigoColor"))
    // 之前什么都没开（previousState 里 activeModeConfiguration 是 (null)）
    #expect(update?.previous == nil)
  }

  @Test func readsModeTurningOffWithPrevious() {
    let update = SystemFocus.update(fromMessage: Self.napOff)
    #expect(update != nil)
    #expect(update?.mode == nil)
    #expect(update?.previous == Self.nap)
  }

  @Test func readsNDJSONLine() throws {
    let data = try JSONSerialization.data(withJSONObject: [
      "timestamp": "2026-11-17 22:00:03.021", "eventMessage": Self.dndOn,
    ])
    let line = String(decoding: data, as: UTF8.self)
    #expect(
      SystemFocus.update(fromJSONLine: line)?.mode?.id == "com.apple.donotdisturb.mode.default")
    // 别的用户（快速切换用户）的不算
    let other = try JSONSerialization.data(withJSONObject: [
      "userID": 502, "eventMessage": Self.dndOn,
    ])
    #expect(
      SystemFocus.update(fromJSONLine: String(decoding: other, as: UTF8.self), user: 501) == nil)
    let mine = try JSONSerialization.data(withJSONObject: [
      "userID": 501, "eventMessage": Self.dndOn,
    ])
    #expect(
      SystemFocus.update(fromJSONLine: String(decoding: mine, as: UTF8.self), user: 501) != nil)
    // log stream 开头那句说明、别的行
    #expect(
      SystemFocus.update(fromJSONLine: #"Filtering the log data using "subsystem == …""#) == nil)
    #expect(
      SystemFocus.update(fromJSONLine: #"{"eventMessage":"Delivering state update: pid=766"}"#)
        == nil)
  }

  // MARK: issue #79：关掉了刘海上还一直挂着、重开也还在

  /// 本机 2026-12-01 22:00 定时勿扰打开（系统排好 12-01 23:20 UTC 结束）。2026-12-09 往回查时它还在，
  /// 第二天 08:20 那条「关」已经没了（系统只给这一行留 2 天，再早的东一段西一段删）
  static let dndOnDec1 =
    #"Did receive state update, will handle; stateUpdate=<DNDStateUpdate: 0x75eafb70f0; reason: scheduled; source: local; options: <none>; state: <DNDState: 0x75ea59ce80; suppressionState: while UI locked; startDate: 2026-12-01 13:00:00 +0000; userVisibleTransitionDate: 2026-12-01 23:20:00 +0000; userVisibleTransitionLifetimeType: schedule; activeModeConfiguration: <DNDMutableModeConfiguration: 0x75ea5a0900; mode: <DNDMode: 0x75eb2dbed0; name: Do Not Disturb; modeIdentifier: com.apple.donotdisturb.mode.default; symbolImageName: moon.fill; tintColorName: systemIndigoColor; symbolDescriptor: (null); semanticType: 0; visibility: 0; identifier: 43ABFA76-85A7-44D2-8E31-84EA5286EB85; isPlaceHolder: NO>; impactsAvailability: default; dimsLockScreen: default>; activeModeIdentifier: com.apple.donotdisturb.mode.default>; previousState: <DNDState: 0x75ea5139c0; suppressionState: inactive; startDate: 2026-12-01 04:30:00 +0000; userVisibleTransitionDate: 2026-12-02 04:00:00 +0000; userVisibleTransitionLifetimeType: schedule; activeModeConfiguration: (null); activeModeI"#

  /// 本机 2026-12-02 13:30 午睡结束（它 13:00 打开的那条、同一天 08:20 勿扰结束的那条都已经没了）
  static let napOffDec2 =
    #"Did receive state update, will handle; stateUpdate=<DNDStateUpdate: 0x75ea5bccc0; reason: scheduled; source: local; options: <none>; state: <DNDState: 0x75eaf1f280; suppressionState: inactive; startDate: 2026-12-02 04:30:00 +0000; userVisibleTransitionDate: 2026-12-03 04:00:00 +0000; userVisibleTransitionLifetimeType: schedule; activeModeConfiguration: (null); activeModeIdentifier: (null)>; previousState: <DNDState: 0x75eaea8400; suppressionState: while UI locked; startDate: 2026-12-02 04:00:00 +0000; userVisibleTransitionDate: 2026-12-02 04:30:00 +0000; userVisibleTransitionLifetimeType: schedule; activeModeConfiguration: <DNDMutableModeConfiguration: 0x75ea548c80; mode: <DNDMode: 0x75eb466260; name: 午睡; modeIdentifier: com.apple.donotdisturb.mode.headphones; symbolImageName: headphones; tintColorName: systemIndigoColor; symbolDescriptor: (null); semanticType: -1; visibility: 0; identifier: E723E9B4-50CC-4911-8AA3-04918B3F41AC; isPlaceHolder: NO>; impactsAvailability: default; dimsLockScreen: default>; activeModeIdentifier: com.apple.donotdistur"#

  /// 「直到关闭」的勿扰：系统没排结束时刻（同 dndOnDec1，只换了这一项）
  static let dndOnUntilOff = dndOnDec1.replacingOccurrences(
    of: "userVisibleTransitionDate: 2026-12-01 23:20:00 +0000",
    with: "userVisibleTransitionDate: (null)")

  static func utc(_ text: String) -> Date {
    SystemFocus.date(fromDescription: text + " +0000")!
  }

  static func ndjson(_ message: String, user: Int = 501) -> String {
    let data = try! JSONSerialization.data(withJSONObject: [
      "userID": user, "eventMessage": message,
    ])
    return String(decoding: data, as: UTF8.self)
  }

  static let dnd = SystemFocus.Mode(
    id: "com.apple.donotdisturb.mode.default", name: "Do Not Disturb", symbol: "moon.fill",
    tint: "systemIndigoColor")

  @Test func readsPlannedEndOfMode() {
    #expect(
      SystemFocus.update(fromMessage: Self.dndOnDec1)?.until == Self.utc("2026-12-01 23:20:00"))
    #expect(SystemFocus.update(fromMessage: Self.dndOn)?.until == Self.utc("2026-11-17 23:20:00"))
    // 「直到关闭」：没有结束时刻；关着的那一行的时刻是下一次定时打开，不要
    #expect(SystemFocus.update(fromMessage: Self.dndOnUntilOff)?.until == nil)
    #expect(SystemFocus.update(fromMessage: Self.dndOnUntilOff)?.mode == Self.dnd)
    #expect(SystemFocus.update(fromMessage: Self.napOffDec2)?.until == nil)
    // 时刻的写法：一律 UTC；别的写法读不出来就当没排（不会误判成过期）
    #expect(SystemFocus.date(fromDescription: "2026-12-01 23:20:00 +0000") != nil)
    #expect(SystemFocus.date(fromDescription: "(null)") == nil)
    #expect(SystemFocus.date(fromDescription: "2026-12-01 23:20:00 +0900") == nil)
    #expect(
      Self.utc("2026-12-02 00:00:00").timeIntervalSince(Self.utc("2026-12-01 23:20:00")) == 2400)
  }

  /// 起来时往回查：日志里只剩一条早就结束了的「开」（说它关了的那一行被系统删了）→ 算关着；原来拿它当「现在」，一直挂着
  @Test func lookBackIgnoresModeWhoseEndHasPassed() {
    let output = ["Filtering the log data using …", Self.ndjson(Self.dndOnDec1)].joined(
      separator: "\n")
    let found = SystemFocus.latest(in: output, user: 501)
    #expect(found == .found(.init(mode: Self.dnd, until: Self.utc("2026-12-01 23:20:00"))))
    let now = Self.utc("2026-12-09 03:00:00")
    #expect(SystemFocus.resolve(found, remembered: Self.dnd, until: nil, now: now) == (nil, nil))
    // 还没到结束时刻（当晚 22:30 重开）→ 开着
    let evening = Self.utc("2026-12-01 13:30:00")
    let open = SystemFocus.resolve(found, remembered: nil, until: nil, now: evening)
    #expect(open.mode == Self.dnd && open.until == Self.utc("2026-12-01 23:20:00"))
    // 最后一条是「关」：关着，不管偏好里记着什么
    let both = [Self.ndjson(Self.dndOnDec1), Self.ndjson(Self.napOffDec2)].joined(separator: "\n")
    #expect(
      SystemFocus.resolve(
        SystemFocus.latest(in: both, user: 501), remembered: Self.dnd, until: nil, now: evening)
        == (nil, nil))
    // 「直到关闭」的没有结束时刻：查到它就算开着（2 天里没别的切换）
    let manual = SystemFocus.latest(in: Self.ndjson(Self.dndOnUntilOff), user: 501)
    #expect(SystemFocus.resolve(manual, remembered: nil, until: nil, now: now).mode == Self.dnd)
    // 别的用户的不算
    #expect(SystemFocus.latest(in: Self.ndjson(Self.dndOnDec1, user: 502), user: 501) == .nothing)
  }

  /// 往回查不成（机器忙、一分钟没查完）、2 天里没切换过：按偏好里记着的，但过了结束时刻的不算——原来重开 Kitty 会把它又挂出来
  @Test func rememberedModeExpiresAtPlannedEnd() {
    let end = Self.utc("2026-12-01 23:20:00")
    for found in [SystemFocus.LookBack.failed, .nothing] {
      // 到点后一分钟内还算开着（donotdisturbd 到点几秒内才写那一行，醒来时补的也晚几秒）
      let justAfter = SystemFocus.resolve(
        found, remembered: Self.dnd, until: end, now: end.addingTimeInterval(30))
      #expect(justAfter.mode == Self.dnd && justAfter.until == end)
      #expect(
        SystemFocus.resolve(
          found, remembered: Self.dnd, until: end,
          now: end.addingTimeInterval(SystemFocus.grace + 1)) == (nil, nil))
      // 「直到关闭」：记着就一直算开着（勿扰开了一周多也对，评审）
      #expect(
        SystemFocus.resolve(found, remembered: Self.dnd, until: nil, now: .distantFuture).mode
          == Self.dnd)
      #expect(SystemFocus.resolve(found, remembered: nil, until: end, now: end) == (nil, nil))
    }
  }

  /// 开着时直接换成另一个（没有「全关了」那一条）：认最后一条，结束时刻跟着换
  @Test func switchingModesWithoutOffKeepsLatest() {
    let napOn = Self.dndOnDec1
      .replacingOccurrences(of: "name: Do Not Disturb", with: "name: 午睡")
      .replacingOccurrences(of: "com.apple.donotdisturb.mode.default", with: Self.nap.id)
      .replacingOccurrences(of: "symbolImageName: moon.fill", with: "symbolImageName: headphones")
      .replacingOccurrences(of: "2026-12-01 23:20:00 +0000", with: "2026-12-02 04:30:00 +0000")
    let output = [Self.ndjson(Self.dndOnDec1), Self.ndjson(napOn)].joined(separator: "\n")
    let found = SystemFocus.latest(in: output, user: 501)
    let now = Self.utc("2026-12-02 04:00:00")
    let state = SystemFocus.resolve(found, remembered: Self.dnd, until: nil, now: now)
    #expect(state.mode == Self.nap && state.until == Self.utc("2026-12-02 04:30:00"))
  }

  @Test func ignoresTruncatedOrForeignMessages() {
    // 截断在新状态的模式编号之前：读不出来就不算（不能当成关了）
    let cut = String(Self.dndOn.prefix(300))
    #expect(SystemFocus.update(fromMessage: cut) == nil)
    #expect(SystemFocus.update(fromMessage: "Delivering active mode update: pid=7399") == nil)
  }

  @Test func modeWithoutReadableDetailsStillCounts() {
    // 新状态里模式那一截写法变了（只剩编号）：照样算开着，名字空着、图标月亮
    let message =
      "Did receive state update, will handle; stateUpdate=<DNDStateUpdate: 0x1; state: <DNDState: 0x2; activeModeConfiguration: <X>; activeModeIdentifier: com.example.focus>; previousState: <DNDState: 0x3>"
    let mode = SystemFocus.update(fromMessage: message)?.mode
    #expect(mode?.id == "com.example.focus")
    #expect(mode?.symbol == "moon.fill")
    #expect(mode?.displayName == "专注模式")
  }

  @Test func builtInNamesAreTranslatedCustomKept() {
    #expect(
      SystemFocus.builtInName(id: "com.apple.donotdisturb.mode.default", name: "Do Not Disturb")
        == "勿扰模式")
    #expect(SystemFocus.builtInName(id: "com.apple.focus.work", name: "Work") == "工作")
    #expect(SystemFocus.builtInName(id: "com.apple.sleep.sleep-mode", name: "Sleep") == "睡眠")
    #expect(Self.nap.displayName == "午睡")
    #expect(SystemFocus.Mode(id: "x", name: "Sleep", symbol: "bed.double.fill", tint: "").isSleep)
    #expect(!Self.nap.isSleep)
  }

  @MainActor @Test func wingFitsNameWithinBounds() {
    #expect(SystemFocus.wing(for: "午睡") == Island.levelWing)
    let long = SystemFocus.wing(for: "Reduce Interruptions and More")
    #expect(long == 160)
    let mid = SystemFocus.wing(for: "Do Not Disturb")
    #expect(mid > Island.levelWing && mid < 160)
    // 系统里没有的符号换成月亮
    #expect(SystemFocus.symbol("no.such.symbol.kitty") == "moon.fill")
    #expect(SystemFocus.symbol("headphones") == "headphones")
    #expect(
      SystemFocus.symbol("person.lanyardcard.fill", id: "com.apple.focus.work") == "briefcase.fill")
  }

  @Test func readsOnlyWhenSomethingNeedsIt() {
    #expect(
      SystemFocus.wanted(island: true, islandFocus: true, reminders: false, reminderStyle: "normal")
    )
    #expect(
      !SystemFocus.wanted(
        island: false, islandFocus: true, reminders: false, reminderStyle: "light"))
    #expect(
      SystemFocus.wanted(island: false, islandFocus: false, reminders: true, reminderStyle: "light")
    )
    #expect(
      !SystemFocus.wanted(
        island: true, islandFocus: false, reminders: true, reminderStyle: "normal"))
    // 整点报时 / 日程开始时响一声开着：要知道专注模式开没开（开着时不响）
    #expect(
      SystemFocus.wanted(
        island: true, islandFocus: false, reminders: false, reminderStyle: "normal", chimes: true))
  }

  @Test func filterOverridesSettingWhileFocused() {
    // 没开专注模式、滤镜没另选：照常
    #expect(ReminderFocus.effective(filter: .follow, focused: false, setting: .light) == .normal)
    // 开着任何模式：按设置
    #expect(ReminderFocus.effective(filter: .follow, focused: true, setting: .light) == .light)
    #expect(ReminderFocus.effective(filter: .follow, focused: true, setting: .hold) == .hold)
    #expect(ReminderFocus.effective(filter: .follow, focused: true, setting: .normal) == .normal)
    // 滤镜另选了的以滤镜为准（设置照常、只给某个模式加滤镜；读不到日志时滤镜照样管用）
    #expect(ReminderFocus.effective(filter: .light, focused: true, setting: .normal) == .light)
    #expect(ReminderFocus.effective(filter: .light, focused: false, setting: .normal) == .light)
    #expect(ReminderFocus.effective(filter: .normal, focused: true, setting: .hold) == .normal)
  }

  /// 开会、通话时（第七轮体检 N6）：没开专注模式也按「专注模式开着时」那一档；和专注模式、滤镜叠在一起取更安静的；
  /// 设置是「照常」时开会也照常
  @Test func callsCountAsFocus() {
    #expect(
      ReminderFocus.effective(filter: .follow, focused: false, setting: .light, inCall: true)
        == .light)
    #expect(
      ReminderFocus.effective(filter: .follow, focused: false, setting: .hold, inCall: true)
        == .hold)
    #expect(
      ReminderFocus.effective(filter: .follow, focused: false, setting: .normal, inCall: true)
        == .normal)
    // 滤镜说「照常」的模式开着时开会：照样按设置降
    #expect(
      ReminderFocus.effective(filter: .normal, focused: true, setting: .light, inCall: true)
        == .light)
    // 滤镜说「先不提醒」比设置的「挂图标」更安静：留着先不提醒
    #expect(
      ReminderFocus.effective(filter: .hold, focused: true, setting: .light, inCall: true) == .hold)
    #expect(
      ReminderFocus.effective(filter: .follow, focused: true, setting: .light, inCall: true)
        == .light)
    // 设置读出来是 follow（不会有，兜底）同挂图标
    #expect(
      ReminderFocus.effective(filter: .follow, focused: false, setting: .follow, inCall: true)
        == .light)
  }

  /// 算不算开会：开关开着、麦克风有进程在用、不是本 App 自己在录才算
  @Test func callNeedsSomeoneElseOnTheMicrophone() {
    let own: pid_t = 100
    func user(_ pid: pid_t, _ id: String) -> InputDevice.User { .init(pid: pid, bundleID: id) }
    #expect(InputDevice.othersUsing([user(200, "us.zoom.xos")], ownPID: own))
    // 本 App 自己在录、「嘿 Siri」、没有 bundle id 的守护进程、系统录屏服务都不算
    #expect(!InputDevice.othersUsing([user(own, "com.yy.kitty-tools.native")], ownPID: own))
    #expect(!InputDevice.othersUsing([user(300, "com.apple.CoreSpeech")], ownPID: own))
    #expect(InputDevice.othersUsing([user(301, "")], ownPID: own))  // 系统守护进程（FaceTime 通话）照算
    #expect(!InputDevice.othersUsing([user(302, "com.apple.replayd")], ownPID: own))
    #expect(!InputDevice.othersUsing([], ownPID: own))
    // 自己在录的时候来了电话：照样认得出
    #expect(
      InputDevice.othersUsing(
        [user(own, "com.yy.kitty-tools.native"), user(400, "com.tencent.xinWeChat")], ownPID: own))
  }

  /// 菜单栏收纳的麦克风展开（D6）认的人（2026-12-12 实测）：replayd 是别的 App 用 ScreenCaptureKit 录麦克风的唯一迹象，只在本 App
  /// 自己录着时不算；「嘿 Siri」照旧不算。（扬声器一出声 corespeechd 挂的 AudioTap 在 InputDevice.users 里就去掉了：设备列表是空的）
  @Test func microphoneUsersSkipOwnScreenCapture() {
    let own: pid_t = 100
    func user(_ pid: pid_t, _ id: String) -> InputDevice.User { .init(pid: pid, bundleID: id) }
    let siri = user(866, "com.apple.CoreSpeech")
    let replayd = user(500, "com.apple.replayd")
    let zoom = user(200, "us.zoom.xos")
    #expect(InputDevice.others([siri], ownPID: own, countsScreenCapture: true).isEmpty)
    #expect(InputDevice.others([replayd], ownPID: own, countsScreenCapture: true) == [replayd])
    #expect(InputDevice.others([replayd], ownPID: own, countsScreenCapture: false).isEmpty)
    #expect(InputDevice.others([user(301, "")], ownPID: own, countsScreenCapture: true).count == 1)
    // 自己在录屏的时候真开着会：照样认得出
    #expect(
      InputDevice.others(
        [user(own, "com.yy.kitty-tools.native"), siri, zoom, replayd], ownPID: own,
        countsScreenCapture: false) == [zoom])
  }

  /// 开会状态去抖（评审 6）：有人开输入当场算；没人开要连着 25 秒才算没开会，中途又开了从头数；没在开会时读到没人开什么都不排
  @Test func callDebounce() {
    var state = CallDebounce()
    let t0 = Date(timeIntervalSince1970: 1000)
    #expect(state.update(raw: false, now: t0) == nil && !state.inCall)
    #expect(state.update(raw: true, now: t0) == nil && state.inCall)
    // 松开麦克风：还算在开会，25 秒后再看
    #expect(state.update(raw: false, now: t0 + 5) == t0 + 30 && state.inCall)
    #expect(state.update(raw: false, now: t0 + 20) == t0 + 30 && state.inCall)
    // 又开了：从头数
    #expect(state.update(raw: true, now: t0 + 22) == nil && state.inCall)
    #expect(state.update(raw: false, now: t0 + 40) == t0 + 65 && state.inCall)
    #expect(state.update(raw: false, now: t0 + 65) == nil && !state.inCall)
  }

  /// 用得上才盯麦克风（评审 7）：四样里有一样就盯，都没有不盯
  @Test func watchesCallsOnlyWhenNeeded() {
    #expect(
      !ReminderFocus.watchesCalls(
        reminders: false, hourlyChime: false, eventChime: false, eventCard: false))
    #expect(
      ReminderFocus.watchesCalls(
        reminders: true, hourlyChime: false, eventChime: false, eventCard: false))
    #expect(
      ReminderFocus.watchesCalls(
        reminders: false, hourlyChime: false, eventChime: false, eventCard: true))
  }

  /// 一直跑着的子进程按行交出来（SystemFocus 的 log stream 走它）：分几次写的行拼得起来，最后没换行的半行读完了也交，再交退出码
  @MainActor @Test func subprocessLinesStreamsUntilExit() async {
    var got: [Subprocess.Line] = []
    for await line in Subprocess.lines(
      "/bin/sh", ["-c", "printf 'a\\nb'; sleep 0.2; printf 'c\\n{\\n'; printf 'tail'; exit 3"]
    ).lines {
      got.append(line)
    }
    #expect(got == [.output("a"), .output("bc"), .output("{"), .output("tail"), .exited(3)])
    // 当场停掉：流随之结束、交出被信号结束的退出码
    let (lines, stop) = Subprocess.lines("/bin/sleep", ["30"])
    stop()
    var ended: [Subprocess.Line] = []
    for await line in lines { ended.append(line) }
    #expect(ended == [.exited(SIGTERM)])
  }

  /// 退出前写了一大段：进程退出的通知和管道的读回调各在各的线程上，没有先后。退出那边先到时管道里还剩几十 KB 没读，
  /// 要读完、交出没换行的半行，才交退出码（2026-11-20 负载高时全量单测少收过最后几行；没修时这里 10 轮每轮都丢一万来行）
  @MainActor @Test func subprocessLinesDrainsPipeBeforeExit() async {
    let count = 20_000
    for _ in 0..<10 {
      var numbers = 0
      var last = ""
      var rest: [Subprocess.Line] = []
      for await line in Subprocess.lines(
        "/bin/sh", ["-c", "/usr/bin/seq 1 \(count); printf tail; exit 3"]
      ).lines {
        if case .output(let text) = line, Int(text) != nil, rest.isEmpty {
          numbers += 1
          last = text
        } else {
          rest.append(line)
        }
      }
      #expect(numbers == count)
      #expect(last == "\(count)")
      #expect(rest == [.output("tail"), .exited(3)])
    }
  }

  /// 一直挂着的那个活动：最不要紧（放歌时让给正在播放）；没刘海的屏上不进菜单栏（系统自己有专注模式的图标）
  @MainActor @Test func pinnedActivityYieldsAndStaysOutOfMenuBar() {
    let focus = SystemFocus.activity(Self.nap)
    #expect(focus.kind < .media)
    #expect(focus.color != nil && focus.title == "午睡")
    #expect(IslandMenuItem.pick([focus], wings: false) == nil)
  }
}
