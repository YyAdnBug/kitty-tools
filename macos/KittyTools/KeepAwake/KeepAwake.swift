// 保持唤醒（第一个插件，2026-11-12 拍板 B2，PLAN §10「保持唤醒」）的执行层：手动开的一段（无限期 / 到某一刻）和设置里的
// 定时，哪个在生效就让系统别睡。做法同状态屏的「电源」：ProcessInfo.beginActivity（StatusScreen.activityOptions，屏幕也不熄 =
// displayOn，否则只防系统闲置睡眠）——不起 caffeinate、不要授权，Kitty 退出时系统自动收回。合上盖子照样睡（系统规定）。
// - 手动的一段不跨重启（免得忘了一直亮着）；定时那一段开着就跟着时段走，手动开的优先（时段结束时手动的还没到点就接着）。
// - 没开、没在时段里时什么都不跑：只有一个等到「下一次要变」的 Task（手动那段到点、时段的下一个边界），醒来、改系统时间、
//   换时区、偏好变了（定时、屏幕熄不熄）重新算一遍。
// - 插件移除（功能开关关掉）= stop()：停掉、不再听。开始 / 结束在岛上说一声（announce，AppDelegate 接刘海岛）。
// - 手动开的那一段是刘海岛上的一个活动（2026-11-13，刘海岛扩展拍板 C3）：左耳杯子、右耳倒数（无限期不写数），点开有
//   「停止」；没刘海时是菜单栏那一项。定时那一段不上（每天自动开，天天挂着是噪音）。每次重新算完跟一次（syncIsland）。
// - 「这些 App 开着时」（第七轮体检 N7，对标那类工具的「App 开着时」触发器）：设置里一张 App 名单（bundle id，Prefs.keepAwakeApps，
//   跟着这台 Mac），任何一个开着就保持唤醒，都退出了照常。KVO 盯 NSWorkspace.runningApplications（一个观察者，主线程上变；
//   不轮询。不用 App 打开 / 退出的通知：后台 App、菜单栏 App（LSUIElement）不发它们，评审 4），启动、名单变了时看一遍正开着的；
//   名单空着时列表变了什么都不做。本 App 自己不算（它一直开着）。和手动、定时三样任何一个要开就开；状态那句手动 > 定时 > App 排（「「Xcode」
//   开着」），开始 / 结束在岛上说一声（同进出时段：手动开着、在时段里时不说；改名单引起的不说）。不上刘海的耳朵（同定时）。
// - 自动停（2026-12-17 全局优化 C1，照 KeepingYouAwake（MIT）的思路自己写，一行代码没拷）：锁屏（Prefs.keepAwakeStopOnLock，
//   默认关：0.12.0 默认开，升级后把锁着屏、接外接屏合盖用的弄坏了，2026-12-29 改）、开着低电量模式、没接电源且电量低于阈值
//   （Prefs.keepAwakeStopOnLowBattery 默认开、keepAwakeBatteryThreshold 默认 20%）
//   时停（paused，判断是纯函数 pause）：手动那一段直接停掉（不会自己回来），定时和 App 那两样这时先不保持唤醒、原因没了接着来。
//   2026-12-18 评审后：锁屏只在「屏幕也不熄」那一档算（屏幕照常熄的那一档熄屏就可能自己锁屏，一锁就停等于白开）；低电量模式
//   只在有电池、没接电源时算（同设置页那句「没接电源时」，台式机不因为它停）；电量有 2 个百分点的回差（停在低于阈值，回到
//   阈值 + 2 或接上电源才接着来，读数在阈值上下跳时不反复停开）；锁没锁除了锁屏 / 解锁的通知，每次重算都现读一次会话
//   （快速切换用户切回来时不一定发「解锁」），另听会话切走 / 切回。
//   停的那一刻岛上说为什么；锁着屏时岛看不见，等解锁再说。新开一段时正赶上电量低 / 低电量模式就不开、岛上说为什么。
//   电源走 IOKit 的电源通知（SystemNotices.PowerWatch，C 接口在那个文件），低电量模式听 NSProcessInfoPowerStateDidChange，
//   锁屏听 com.apple.screenIsLocked / Unlocked（DistributedObserver，立即送达）；都是有变化才来，不轮询。

import AppKit

@MainActor @Observable final class KeepAwake {
  /// 手动开的那一段到什么时候（.distantFuture = 无限期）；nil = 没开
  private(set) var sessionEnd: Date?
  /// 定时那一段此刻生效着
  private(set) var inSchedule = false
  /// 名单里正开着的那个 App 的名字（按名单的顺序取第一个，N7）；没有是 nil
  private(set) var byApp: String?

  /// 自动停着（锁屏、低电量模式、电量低，C1）：这时定时、App 那两样也不保持唤醒；nil = 没停
  private(set) var paused: Pause?

  /// 正在保持唤醒（手动的、定时的或因为某个 App 开着），而且没被自动停着
  var isActive: Bool { (sessionEnd != nil || inSchedule || byApp != nil) && paused == nil }
  /// 手动开的是无限期
  var isIndefinite: Bool { sessionEnd == .distantFuture }

  /// 岛上说一声（标题、说明；已经按界面语言取好的字）
  @ObservationIgnored var announce: (String, String?) -> Void = { _, _ in }
  /// 手动开的那一段挂在它上面（AppDelegate 接；单测里是 nil）
  @ObservationIgnored weak var island: Island?
  static let islandActivity = "keep-awake"

  @ObservationIgnored private let defaults: UserDefaults
  @ObservationIgnored private var activity: NSObjectProtocol?
  @ObservationIgnored private var activeDisplay: Bool?
  @ObservationIgnored private var wake: Task<Void, Never>?
  @ObservationIgnored private var observers: [(NotificationCenter, NSObjectProtocol)] = []
  /// 盯着正在运行的 App（N7）
  @ObservationIgnored private var appsObserver: NSKeyValueObservation?
  /// 锁着屏（锁屏 / 解锁的分布式通知；起的时候现读一次）
  @ObservationIgnored private var locked = false
  /// 手动那一段是因为锁屏停的：岛在锁屏时看不见，解锁时再说
  @ObservationIgnored private var stoppedByLock = false
  @ObservationIgnored private var lockObservers: [DistributedObserver] = []
  @ObservationIgnored private var power: PowerWatch?
  /// 内建电池上一次读到的（起的时候和电源通知来时读；偏好一变就重算一遍，不每次都问系统）
  @ObservationIgnored private var lastPower: (plugged: Bool, percent: Int)?
  /// 上次算的时候定时是什么样（定时被改了引起的进出时段不在岛上说：人正看着设置页）
  @ObservationIgnored private var lastSchedule: KeepAwakePlan.Schedule?
  /// 同上，App 名单
  @ObservationIgnored private var lastApps: [String]?
  @ObservationIgnored private(set) var isRunning = false

  init(defaults: UserDefaults = .standard) { self.defaults = defaults }

  var schedule: KeepAwakePlan.Schedule {
    .decode(defaults.string(forKey: Prefs.keepAwakeSchedule) ?? "")
  }

  /// 「这些 App 开着时」的名单（bundle id）
  var apps: [String] { defaults.stringArray(forKey: Prefs.keepAwakeApps) ?? [] }

  /// 屏幕也不熄（默认开：要的就是防息屏）
  var keepsDisplayOn: Bool { defaults.object(forKey: Prefs.keepAwakeDisplay) as? Bool ?? true }

  /// 「还剩 1 小时 12 分」「无限期」「定时 · 到 18:00」「「Xcode」开着」：菜单栏、启动器、设置页现在那一行
  func status(now: Date = .now, calendar: Calendar = .current) -> String {
    if let paused, inSchedule || byApp != nil {
      return String(localized: "暂停 · \(paused.reason)")
    }
    if let end = sessionEnd {
      return KeepAwakePlan.remaining(until: isIndefinite ? nil : end, now: now)
    }
    if !inSchedule, let byApp { return Self.appOpen(byApp) }
    guard inSchedule else { return String(localized: "没开") }
    let until = scheduleUntil(now: now, calendar: calendar)
    return String(localized: "定时 · \(until)")
  }

  /// 定时那一段管到哪：「到 18:00」；一直在时段里（每天全天）的是「一直开着」
  private func scheduleUntil(now: Date = .now, calendar: Calendar = .current) -> String {
    guard let until = schedule.nextChange(after: now, calendar: calendar) else {
      return String(localized: "一直开着")
    }
    return KeepAwakePlan.until(until, now: now, calendar: calendar)
  }

  /// 「「Xcode」开着」（N7）
  static func appOpen(_ name: String) -> String {
    String(localized: "「\(name)」开着")
  }

  /// 「定时还在，到 18:00」/「「Xcode」开着，接着保持唤醒」/「电脑会照常睡」：手动那段停了、到点了之后岛上的说明
  private func afterSession(now: Date = .now) -> String {
    if !inSchedule, let byApp { return String(localized: "「\(byApp)」开着，接着保持唤醒") }
    guard inSchedule else { return String(localized: "电脑会照常睡") }
    let until = scheduleUntil(now: now)
    return String(localized: "定时还在，\(until)")
  }

  // MARK: 自动停（C1）

  /// 为什么自动停
  enum Pause: Equatable {
    case locked
    case lowPowerMode
    /// 没接电源、电量低于这个百分比
    case battery(Int)

    /// 岛上、设置页、菜单里那句（「电量低于 20%」）
    var reason: String {
      switch self {
      case .locked: String(localized: "锁屏了")
      case .lowPowerMode: String(localized: "开着低电量模式")
      case .battery(let threshold): String(localized: "电量低于 \(threshold)%")
      }
    }
  }

  /// 阈值能选的几档（%）
  static let batteryThresholds = [10, 20, 30, 50]
  /// 因为电量低停了以后，要回到阈值 + 这么多个百分点（或接上电源）才接着来
  nonisolated static let batteryHysteresis = 2

  /// 该不该停、为什么（纯函数，单测）：锁着屏（开着「锁屏后停」、而且是「屏幕也不熄」那一档时）；没接电源时开着低电量模式或
  /// 电量低于阈值（开着「电量低时停」时；已经因为电量低停着的，要回到阈值 + batteryHysteresis 才不算）。
  /// power 是 nil = 没有电池（台式机）：电量、低电量模式都不算
  nonisolated static func pause(
    locked: Bool, lowPowerMode: Bool, power: (plugged: Bool, percent: Int)?, displayOn: Bool,
    stopOnLock: Bool, stopOnBattery: Bool, threshold: Int, pausedForBattery: Bool = false
  ) -> Pause? {
    if stopOnLock, displayOn, locked { return .locked }
    guard stopOnBattery, let power, !power.plugged else { return nil }
    if lowPowerMode { return .lowPowerMode }
    let line = pausedForBattery ? threshold + batteryHysteresis : threshold
    return power.percent < line ? .battery(threshold) : nil
  }

  /// 此刻该不该停（读偏好、系统的低电量模式、内建电池）
  private func currentPause() -> Pause? {
    // 导入的、手改的偏好不在那几档里时按默认的 20
    let stored = defaults.object(forKey: Prefs.keepAwakeBatteryThreshold) as? Int ?? 20
    let threshold = Self.batteryThresholds.contains(stored) ? stored : 20
    var pausedForBattery = false
    if case .battery = paused { pausedForBattery = true }
    return Self.pause(
      locked: locked, lowPowerMode: ProcessInfo.processInfo.isLowPowerModeEnabled,
      power: lastPower, displayOn: keepsDisplayOn,
      stopOnLock: defaults.bool(forKey: Prefs.keepAwakeStopOnLock),
      stopOnBattery: defaults.object(forKey: Prefs.keepAwakeStopOnLowBattery) as? Bool ?? true,
      threshold: threshold, pausedForBattery: pausedForBattery)
  }

  // MARK: 起停（插件添加 / 移除）

  func start() {
    guard !isRunning else { return }
    isRunning = true
    lastPower = SystemNotices.readPower()
    observe()
    evaluate(announcing: false)
  }

  func stop() {
    guard isRunning else { return }
    // 手动开着一段时移除插件（卡片、设置页、同步来的）：说一声，不悄悄停
    if sessionEnd != nil {
      announce(String(localized: "已停止保持唤醒"), String(localized: "插件移除了，电脑会照常睡"))
    }
    isRunning = false
    lastSchedule = nil
    lastApps = nil
    for (center, token) in observers { center.removeObserver(token) }
    observers = []
    appsObserver?.invalidate()
    appsObserver = nil
    lockObservers = []
    power?.cancel()
    power = nil
    stoppedByLock = false
    sessionEnd = nil
    inSchedule = false
    byApp = nil
    paused = nil
    wake?.cancel()
    wake = nil
    apply(false)
    syncIsland()
  }

  /// 上次挂到岛上的样子（nil = 没挂）：偏好一变就重新算一遍，样子没变就不重挂——不然每次都让岛重画、读数的秒拍重来
  @ObservationIgnored private var hung: Hung?

  struct Hung: Equatable {
    var end: Date
    var display: Bool
  }

  /// 岛上的活动跟上：手动那一段开着就挂（再挂一次 = 原地换读数），没开就收。force：岛那边可能把它丢了
  /// （刘海岛插件刚添加：没添加时岛不收活动），照现在的样子重挂一次（AppDelegate.applyFeatures 调）
  func syncIsland(force: Bool = false) {
    let wanted = sessionEnd.map { Hung(end: $0, display: keepsDisplayOn) }
    guard force || wanted != hung else { return }
    hung = wanted
    guard let end = sessionEnd else {
      island?.endActivity(Self.islandActivity)
      return
    }
    island?.setActivity(
      Self.activity(until: isIndefinite ? nil : end, display: keepsDisplayOn) { [weak self] in
        self?.end()
      })
  }

  /// 手动那一段在岛上的样子（纯函数）：until 是 nil = 无限期，右耳不写数；卡片上一个「停止」
  static func activity(until: Date?, display: Bool, stop: @escaping () -> Void) -> Island.Activity {
    Island.Activity(
      id: islandActivity, kind: .awake, title: String(localized: "保持唤醒"),
      detail: display ? String(localized: "屏幕也不熄") : String(localized: "屏幕照常熄"),
      symbol: "cup.and.saucer.fill", trailing: until.map { .countdown(to: $0) } ?? .none,
      actions: [Island.Action("停止", run: stop)])
  }

  // MARK: 手动的一段

  /// 开一段：until 是结束的时刻，nil = 无限期；已经开着的换成这一段
  func begin(until: Date?, label: String) {
    guard isRunning else { return }
    // 电量低、开着低电量模式时不开：开了也会马上停（C1），说清为什么、去哪里改。锁没锁现读一次（通知万一漏了也不卡住）
    locked = InputBlock.isSessionAway
    if let pause = currentPause() {
      Log.keepAwake.info("没开始：自动停着（\(Log.caseName(pause))）")
      announce(
        String(localized: "没有开始保持唤醒"),
        String(localized: "\(pause.reason) · 在保持唤醒设置里能改"))
      return
    }
    Log.keepAwake.info(until.map { "开始：到 \(Int($0.timeIntervalSinceNow / 60)) 分钟后" } ?? "开始：无限期")
    sessionEnd = until ?? .distantFuture
    evaluate(announcing: false)
    let screen = keepsDisplayOn ? String(localized: "屏幕也不熄") : String(localized: "屏幕照常熄")
    announce(
      String(localized: "保持唤醒 · \(label)"),
      until == nil ? String(localized: "直到你停止 · \(screen)") : screen)
  }

  /// 停掉手动的那一段（定时的时段里照样保持唤醒，岛上说清楚）
  func end() {
    guard sessionEnd != nil else { return }
    Log.keepAwake.info("停止")
    sessionEnd = nil
    evaluate(announcing: false)
    announce(String(localized: "已停止保持唤醒"), afterSession())
  }

  /// 快捷键、主界面、启动器那一项：开着就停，没开就开无限期
  func toggle() {
    if sessionEnd != nil {
      end()
    } else {
      begin(until: nil, label: KeepAwakePlan.title(minutes: nil))
    }
  }

  // MARK: 重新算

  /// 看手动那段到点了没、在不在时段里，让断言跟上；排下一次要变的时刻。announcing：这次进出时段要不要在岛上说——
  /// 定时被改了引起的不说（人正看着设置页），开始时那一下不说；手动那段到点总要说（不是人点的），和进出时段同时发生的并成一句
  /// lockedNow：锁屏 / 解锁的通知来的那一下直接给；别的时候现读会话（快速切换用户切回来时不一定发「解锁」）。
  /// 不标 private：单测直接给 lockedNow，不能真的发系统的锁屏通知（别的 App 也会收到）
  func evaluate(announcing: Bool, now: Date = .now, lockedNow: Bool? = nil) {
    guard isRunning else { return }
    locked = lockedNow ?? InputBlock.isSessionAway
    let calendar = Calendar.current
    let plan = schedule
    let edited = lastSchedule.map { $0 != plan } ?? true
    lastSchedule = plan
    let inside = plan.contains(now, calendar: calendar)
    let enteredOrLeft = inside != inSchedule
    // 变了才写（@Observable 一写设置页、菜单就跟着重画；偏好每变一次都来）
    if enteredOrLeft { inSchedule = inside }
    let list = apps
    let appsEdited = lastApps.map { $0 != list } ?? true
    lastApps = list
    let app = Self.runningApp(in: list)
    let appCameOrWent = (app != nil) != (byApp != nil)
    let previousApp = byApp
    if app != byApp { byApp = app }
    var expired = false
    if let end = sessionEnd, end <= now {
      sessionEnd = nil
      expired = true
    }
    // 自动停（C1）：锁屏、低电量模式、电量低。手动那段直接停掉；定时、App 那两样先不保持唤醒，原因没了接着来
    let pause = currentPause()
    let wasActive = (sessionEnd != nil || inSchedule || byApp != nil) && paused == nil
    let newlyPaused = pause != nil && pause != paused
    if pause != paused { paused = pause }
    if stoppedByLock, !locked {
      // 锁屏时停了手动那一段：岛在锁屏时看不见，解锁时说
      stoppedByLock = false
      announce(String(localized: "锁屏时停了保持唤醒"), String(localized: "要接着保持唤醒就再开一次"))
    }
    if let pause, newlyPaused {
      let hadSession = sessionEnd != nil
      sessionEnd = nil
      Log.keepAwake.info("自动停：\(Log.caseName(pause))\(hadSession ? "，停掉手动那一段" : "")")
      if pause == .locked {
        if hadSession { stoppedByLock = true }
      } else if announcing, wasActive || expired {
        announce(String(localized: "已停止保持唤醒"), pause.reason)
      }
    } else if expired {
      announce(String(localized: "保持唤醒到点了"), afterSession(now: now))
    } else if pause != nil {
      // 停着：进出时段、App 开关都不说（没在保持唤醒）
    } else if announcing, enteredOrLeft, !edited, sessionEnd == nil, app == nil {
      announce(
        inside ? String(localized: "按时段保持唤醒") : String(localized: "时段结束，不再保持唤醒"),
        inside ? plan.summary : String(localized: "电脑会照常睡"))
    } else if announcing, appCameOrWent, !appsEdited, sessionEnd == nil, !inside,
      let name = app ?? previousApp
    {
      // 因为某个 App 开着才保持唤醒的开始 / 结束（N7）；手动开着、在时段里时本来就醒着，不说
      announce(
        app != nil
          ? String(localized: "保持唤醒 · \(Self.appOpen(name))")
          : String(localized: "「\(name)」退出了，不再保持唤醒"),
        app != nil ? String(localized: "退出它之后电脑照常睡") : String(localized: "电脑会照常睡"))
    }
    apply(isActive)
    syncIsland()
    wake?.cancel()
    let next = [
      sessionEnd == .distantFuture ? nil : sessionEnd,
      plan.nextChange(after: now, calendar: calendar),
    ]
    .compactMap { $0 }.min()
    guard let next else {
      wake = nil
      return
    }
    // 连续时钟：合盖睡着时也在走，醒来就到点（另有醒来的通知兜底）
    wake = Task { [weak self] in
      try? await Task.sleep(
        for: .seconds(max(next.timeIntervalSinceNow, 0) + 0.05), tolerance: .seconds(1))
      guard !Task.isCancelled else { return }
      self?.evaluate(announcing: true)
    }
  }

  /// 断言跟上：要开、开着的屏幕档位不对就换（先起新的再还旧的，中间不留空档）；不要了就还掉
  private func apply(_ on: Bool) {
    let display = keepsDisplayOn
    guard on else {
      if let activity { ProcessInfo.processInfo.endActivity(activity) }
      activity = nil
      activeDisplay = nil
      return
    }
    guard activeDisplay != display,
      let options = StatusScreen.activityOptions(display ? .displayOn : .awake)
    else { return }
    let next = ProcessInfo.processInfo.beginActivity(options: options, reason: "保持唤醒")
    if let activity { ProcessInfo.processInfo.endActivity(activity) }
    activity = next
    activeDisplay = display
  }

  /// 名单里正开着的第一个 App 的名字（名单空着时不读正在运行的 App）
  private static func runningApp(in list: [String]) -> String? {
    guard !list.isEmpty else { return nil }
    let running = NSWorkspace.shared.runningApplications.compactMap {
      app -> (id: String, name: String)? in
      guard !app.isTerminated, let id = app.bundleIdentifier else { return nil }
      return (id, app.localizedName ?? id)
    }
    return KeepAwakePlan.trigger(list, running: running, own: Bundle.main.bundleIdentifier)
  }

  // MARK: 系统事件

  private func observe() {
    let workspace = NSWorkspace.shared.notificationCenter
    let local = NotificationCenter.default
    for (center, name) in [
      // 会话切走 / 切回（快速切换用户，C1 评审）：锁没锁在 evaluate 里现读
      (workspace, NSWorkspace.sessionDidResignActiveNotification),
      (workspace, NSWorkspace.sessionDidBecomeActiveNotification),
      (workspace, NSWorkspace.didWakeNotification), (local, .NSSystemClockDidChange),
      (local, .NSSystemTimeZoneDidChange), (local, UserDefaults.didChangeNotification),
      // 低电量模式开关（C1）：系统在哪条线程上发没说，交给主队列
      (local, .NSProcessInfoPowerStateDidChange),
    ] {
      let token = center.addObserver(forName: name, object: nil, queue: .main) { [weak self] _ in
        MainActor.assumeIsolated {
          self?.evaluate(announcing: true)
        }
      }
      observers.append((center, token))
    }
    // 锁屏 / 解锁（C1）：分布式通知要立即送达
    lockObservers = [true, false].map { isLocked in
      DistributedObserver(
        .init(isLocked ? "com.apple.screenIsLocked" : "com.apple.screenIsUnlocked")
      ) {
        [weak self] in
        self?.evaluate(announcing: true, lockedNow: isLocked)
      }
    }
    // 接上 / 拔掉电源、电量变了（C1）
    power = PowerWatch { [weak self] in
      guard let self else { return }
      self.lastPower = SystemNotices.readPower()
      self.evaluate(announcing: true)
    }
    // 正在运行的 App 变了（N7）：名单空着、也没因为 App 醒着时不算。runningApplications 只在主线程的 run loop 里变
    // （文档），KVO 的回调就在主线程
    appsObserver = NSWorkspace.shared.observe(\.runningApplications) { [weak self] _, _ in
      MainActor.assumeIsolated {
        guard let self, !self.apps.isEmpty || self.byApp != nil else { return }
        self.evaluate(announcing: true)
      }
    }
  }
}
