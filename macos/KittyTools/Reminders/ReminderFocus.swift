// 提醒和专注模式（2026-11-17 拍板 B1–B8，2026-11-17 晚改成认任何专注模式：拍板 B2，PLAN §10「提醒」）。
// 两样合起来算「现在到点的提醒怎么出」：
// ① 系统现在开着哪个专注模式（Shell/SystemFocus.swift 读系统日志，不要授权）：开着任何一个就按设置 › 提醒「专注模式开着时」
//    （Prefs.remindersDuringFocus，默认只在刘海上挂图标）；
// ② 专注模式滤镜：用户在 系统设置 › 专注模式 › 某个模式 › 专注模式滤镜 里加了 Kitty Tools 的「提醒」、另选了的，那个模式
//    开着时以滤镜为准（想「只让某几个模式静音」：设置里选照常，给那几个模式加滤镜）。系统在模式开着时调 perform()，关掉时
//    再调一次、参数是声明的默认值（WWDC22「Meet Focus filters」）——所以默认值必须是「跟着 Kitty 的设置」（follow），它也就是
//    「这个模式没有另选」。加滤镜时系统列的推荐配置是「只在刘海上挂图标」（suggestedFocusFilters）。公开接口（AppIntents），
//    不要授权。
// 系统日志读不到时只剩 ②（SystemFocus.isReadable）。单条提醒的「专注模式时也照常提醒」（Reminder.duringFocus）照旧最优先，
// 在 ReminderCenter 里算。
// 没做 App Intents 扩展：App 没开着时系统会不会把它叫起来送 perform() 没实测，所以启动、醒来时都问一次 current（问不到 = 没另选）；
// current 回来之前先按偏好里记的上一次（Prefs.remindersFocus，这台电脑自己的：不注册默认值、不导出不同步），免得刚启动那一下
// 把专注期间错过的弹出来。
// ponytail: App 退出期间开关过的只靠启动时那次 current 补；要更准就加一个 App Intents 扩展（多一个 target）。
// ③ 开会、通话（第七轮体检 N6）：别的 App 开着音频输入时算「正在开会」（inCall；Shell/OutputVolume.swift 的 InputDevice /
//    InputWatch 读 CoreAudio 的进程对象：不开麦克风、不要授权；本 App 自己——录屏开着麦克风、录音、边录边转——按 pid 不算）。
//    - 设置 › 提醒「开会、通话时也算专注模式」（默认开，只管提醒）开着时，到点的提醒照「专注模式开着时」那一档出，和专注模式 /
//      滤镜叠在一起时取更安静的那一档（effective）；
//    - 整点报时、日程的提示音（Chime）和日程开始时的边框 / 全屏卡（NextEvent）在开会时一律不响 / 照常，不看这个开关（评审 8）。
//    - 用得上才盯（watchesCalls，评审 7：盯着就是常驻一个 CoreAudio 客户端，约 1.8 MB、两条线程）：开关开着且有开着的提醒、
//      整点报时开着、日程的提示音开着、日程开始时不是照常，有一样才盯。
//    - 变成「在开会」当场算，变回「没开会」要连着 25 秒都没人开输入才算（CallDebounce，评审 6：会议 App 静音时松开麦克风、换设备、
//      听写会来回翻，压着的提醒不该在通话中途弹出来响）。

import AppIntents
import Observation

/// 专注模式开着时，到点的提醒怎么出（滤镜里的选项；设置 › 提醒只有后三种）
nonisolated enum ReminderFocusStyle: String, AppEnum {
  /// 跟着 Kitty 的设置：滤镜的默认值（= 这个模式没另选；专注模式关掉时系统送来的也是它）
  case follow
  /// 照常
  case normal
  /// 只在刘海上挂一个图标：不弹出、不出声、不全屏、不催（B2 推荐）
  case light
  /// 什么都不显示，专注模式结束后再响
  case hold

  static let typeDisplayRepresentation: TypeDisplayRepresentation = "到点的提醒"
  static let caseDisplayRepresentations: [ReminderFocusStyle: DisplayRepresentation] = [
    .follow: "跟着 Kitty 的设置",
    .normal: "照常提醒",
    .light: "只在刘海上挂图标",
    .hold: "先不提醒，结束后再响",
  ]
}

/// 「提醒」这个专注模式滤镜
struct ReminderFocusFilter: SetFocusFilterIntent {
  static let title: LocalizedStringResource = "提醒"
  static let description: IntentDescription? = "这个专注模式开着时，Kitty Tools 到点的提醒怎么出"

  @Parameter(title: "到点的提醒", default: .follow)
  var style: ReminderFocusStyle

  var displayRepresentation: DisplayRepresentation {
    ReminderFocusStyle.caseDisplayRepresentations[style] ?? "跟着 Kitty 的设置"
  }

  static func suggestedFocusFilters(for context: FocusFilterSuggestionContext) async -> [Self] {
    let filter = Self()
    filter.style = .light
    return [filter]
  }

  func perform() async throws -> some IntentResult {
    await ReminderFocus.shared.set(style)
    return .result()
  }
}

/// 现在到点的提醒怎么出（滤镜 + 系统现在的专注模式 + 设置合起来，effective）：设置 › 提醒 读它写「现在：…」，
/// ReminderCenter 接 onChange
@Observable final class ReminderFocus {
  static let shared = ReminderFocus()
  /// 合起来的：照常 / 挂图标 / 先不提醒（不会是 follow）
  private(set) var style = ReminderFocusStyle.normal
  /// 滤镜现在说的（follow = 现在开着的模式没另选、或者没开专注模式）
  private(set) var filter: ReminderFocusStyle
  /// 系统现在开着的专注模式（SystemFocus 给；读不到日志时是 nil）
  private(set) var mode: SystemFocus.Mode?
  /// 正在开会（③）：别的 App 开着音频输入（去抖过的；没在盯时是 false）。不管提醒的开关，提醒那边另看 callsCount
  private(set) var inCall = false
  @ObservationIgnored var onChange: ((ReminderFocusStyle) -> Void)?
  /// 用得上时盯着谁在用麦克风（settingChanged 起停）
  @ObservationIgnored private var callWatch: InputWatch?
  @ObservationIgnored private var debounce = CallDebounce()
  /// 去抖到点再看一次
  @ObservationIgnored private var recheck: Task<Void, Never>?

  private init() {
    filter =
      UserDefaults.standard.string(forKey: Prefs.remindersFocus).flatMap(
        ReminderFocusStyle.init(rawValue:)) ?? .follow
    style = Self.effective(filter: filter, focused: false, setting: Self.setting)
  }

  /// 合起来怎么出（纯函数）：滤镜另选了的以滤镜为准；不然开着专注模式时按设置，没开时照常。
  /// inCall（③）：正在开会时另按设置那一档，和上面的取更安静的那一档（滤镜说「照常」的模式开着时开会，照样按设置降）
  nonisolated static func effective(
    filter: ReminderFocusStyle, focused: Bool, setting: ReminderFocusStyle, inCall: Bool = false
  ) -> ReminderFocusStyle {
    let tier = setting == .follow ? ReminderFocusStyle.light : setting
    let focus = filter != .follow ? filter : focused ? tier : .normal
    guard inCall else { return focus }
    return quietness(tier) > quietness(focus) ? tier : focus
  }

  /// 哪一档更安静：照常 < 挂图标 < 先不提醒
  nonisolated private static func quietness(_ style: ReminderFocusStyle) -> Int {
    switch style {
    case .normal, .follow: 0
    case .light: 1
    case .hold: 2
    }
  }

  /// 要不要盯着谁在用麦克风（纯函数，评审 7）：有一样用得上才盯——开会算专注模式的开关开着、而且有开着的提醒；整点报时开着；
  /// 日程的提示音开着；日程开始时不是照常（后三样都要刘海岛添加着、后两样要开着下一个日程）
  nonisolated static func watchesCalls(
    reminders: Bool, hourlyChime: Bool, eventChime: Bool, eventCard: Bool
  ) -> Bool {
    reminders || hourlyChime || eventChime || eventCard
  }

  /// 设置 › 提醒「开会、通话时也算专注模式」
  static var callsCount: Bool { UserDefaults.standard.bool(forKey: Prefs.remindersDuringCalls) }

  /// 设置 › 提醒「专注模式开着时」（读不出来是默认的挂图标）
  static var setting: ReminderFocusStyle {
    UserDefaults.standard.string(forKey: Prefs.remindersDuringFocus).flatMap(
      ReminderFocusStyle.init(rawValue:)) ?? .light
  }

  /// 滤镜送来的（perform、启动时的 current）
  func set(_ next: ReminderFocusStyle) {
    guard next != filter else { return }
    filter = next
    UserDefaults.standard.set(next == .follow ? nil : next.rawValue, forKey: Prefs.remindersFocus)
    update()
  }

  /// 系统的专注模式变了（SystemFocus.onChange）
  func set(mode next: SystemFocus.Mode?) {
    guard next != mode else { return }
    mode = next
    update()
  }

  /// 偏好变了（AppDelegate；启动时也调一次）：设置里换了「专注模式开着时」、开关了「开会、通话时也算专注模式」、
  /// 提醒 / 整点报时 / 日程那几样变了、插件添加移除了
  func settingChanged() {
    let defaults = UserDefaults.standard
    let island = Feature.island.isOn
    let nextEvent = island && defaults.bool(forKey: Prefs.islandNextEvent)
    let hourlyChime = island && defaults.bool(forKey: Prefs.islandHourlyChime)
    let eventChime = nextEvent && defaults.bool(forKey: Prefs.islandEventChime)
    let eventCard = nextEvent && NextEvent.StartAlert(defaults) != .normal
    // 提醒列表要解一遍：别的已经要盯时不解（偏好每变一次都来）
    let reminders =
      !(hourlyChime || eventChime || eventCard) && Feature.reminders.isOn && Self.callsCount
      && Reminder.decode(defaults.data(forKey: Prefs.reminders)).contains(where: \.isOn)
    let watching = Self.watchesCalls(
      reminders: reminders, hourlyChime: hourlyChime, eventChime: eventChime, eventCard: eventCard)
    if watching, callWatch == nil {
      callWatch = InputWatch { [weak self] in self?.refreshCall() }
    } else if !watching, let callWatch {
      callWatch.stop()
      self.callWatch = nil
      recheck?.cancel()
      debounce = CallDebounce()
    } else {
      // 偏好每变一次都来：盯没盯着没变时不去读 CoreAudio（变了由 InputWatch 报）
      return update()
    }
    refreshCall()
  }

  /// 现读一次谁在用麦克风（进程开 / 关了输入、进程列表变了、去抖到点）
  func refreshCall() {
    recheck?.cancel()
    recheck = nil
    let using =
      callWatch != nil
      && InputDevice.othersUsing(
        InputDevice.users(), ownPID: ProcessInfo.processInfo.processIdentifier)
    if let at = debounce.update(raw: using, now: .now) {
      recheck = Task { [weak self] in
        try? await Task.sleep(for: .seconds(max(at.timeIntervalSinceNow, 0) + 0.05))
        guard !Task.isCancelled else { return }
        self?.refreshCall()
      }
    }
    // 一样就不写（@Observable 一写就让设置页重画）
    if debounce.inCall != inCall { inCall = debounce.inCall }
    update()
  }

  private func update() {
    let next = Self.effective(
      filter: filter, focused: mode != nil, setting: Self.setting,
      inCall: inCall && Self.callsCount)
    guard next != style else { return }
    style = next
    onChange?(next)
  }

  /// 问一次系统现在的滤镜（启动、醒来时）。问不到的当没另选：记着的「安静」不能一直卡着（评审：滤镜在 App 退出期间被删了、
  /// 专注模式结束了，current 抛错时原来就一直压着、设置里还写着「开着」）
  func refresh() async {
    set((try? await ReminderFocusFilter.current)?.style ?? .follow)
  }
}

/// 开会状态的去抖（评审 6，单测锁住）：读到有人开着输入当场算在开会；变回没人开要连着 hold 秒都没人开才算没开会
nonisolated struct CallDebounce {
  static let hold: TimeInterval = 25
  private(set) var inCall = false
  /// 这一段「没人开」从哪一刻起
  private var quietSince: Date?

  /// 读到一次（raw：此刻有没有别人开着输入）；返回什么时候要再读一次（还在等那 25 秒时），不用再读是 nil
  mutating func update(raw: Bool, now: Date) -> Date? {
    if raw {
      inCall = true
      quietSince = nil
      return nil
    }
    guard inCall else { return nil }
    let since = quietSince ?? now
    quietSince = since
    guard now.timeIntervalSince(since) < Self.hold else {
      inCall = false
      quietSince = nil
      return nil
    }
    return since.addingTimeInterval(Self.hold)
  }
}
