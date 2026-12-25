// 状态屏的一次会话 + 给画面读的状态（PLAN §10「状态屏」）：进入（授权、拦截、每屏一张面板、保持唤醒、自动结束）、
// 退出判断（按住 esc 或按住退出提示两秒，ExitHold.swift）、挡下的触碰（计数、标题晃一下、退出提示浮出 3 秒）、
// 锁屏时让开（面板收掉、拦截暂停、屏幕常亮降成只防睡眠）、解锁 / 到时间 / 按住满了时退出。
// 定位是告示加防误触，不是安全措施。默认没有退出验证；设了退出密码（Passcode.swift，2026-10-11 用户要求）时按住满了
// 先浮出密码框，输对了才退出——到时间自动结束、解锁回来照旧直接结束（忘了密码就锁屏再解锁）。
// 入口：菜单栏、启动器直接 enter；全局快捷键默认先出选状态的面板（StatusPicker.swift），选了再 enter(_:from:)，
// 那块屏的画面从选中的卡片长到整屏。
// 两层一起用：拦截（InputBlock）吞掉键盘鼠标；面板当 key 是为了安全输入开着时（拦截看不到按键）按键落在自己的面板上——
// 两边喂给同一个 handle(_:)。退出之后拦截留到按着的键松开才作废（最多 2 秒），不然按住的 esc 连发会落进前台 App。
// 告示上的动画（第 5 批，Z15a–Z18a）：做不做在进入时定（设置里的总开关、系统的「减弱动态效果」）；要做的话进入后在
// 主线程外把这个状态的表情和「眼睛」的帧解好（进入不等它，解完之前画面显示静止画面），各块屏共用一份，锁屏、退出时放掉。
// 不遮屏样式（2026-11-28 issue #60，拍板页 B1–B9）：面板不盖屏，每块屏顶部正中一枚小胶囊（表情 + 标题 + 怎么退出），它就是当 key
// 的那块面板；进入时、挡下一次触碰时展开 3 秒，平时缩成只剩表情的小圆。不藏指针、不冒眼睛；「鼠标和触控板也拦」关着时拦截只收键盘，
// 鼠标挪动不展开胶囊、点一下胶囊才展开；在状态屏里菜单栏图标点开是菜单、只有一项「退出「X」」（requestExit）。
// 只拦键盘时别的窗口拿走 key 不抢回来，安全输入开着才抢（panelResignedKey）。退出照旧：按住 Esc 或按住胶囊两秒。

import AppKit
import Observation

@Observable final class StatusScreen {
  enum ExitReason: Equatable { case held, autoEnd, unlocked, revoked, quit }

  // MARK: 给画面读的

  /// 正在显示（或刚结束、还在淡出）的状态；nil = 没进过
  private(set) var preset: StatusPreset?
  private(set) var startedAt = Date.now
  /// 进入后过了几秒（每秒更新，小字精确到秒；没有那行小字的——熄屏、不遮屏、关了「显示时间」的——每分钟才更新一次）
  private(set) var elapsed = 0
  /// 防残影：告示那一列此刻挪开了多少（每分钟换一次，drift(minute:)）
  private(set) var drift = CGSize.zero
  /// 每挡下一次触碰 +1：标题据此晃一下
  private(set) var shakes = 0
  /// 退出提示浮着
  private(set) var showsHint = false
  /// 正在按住退出：进度环 2 秒走满；取消就缩回
  private(set) var isHolding = false
  /// 那双眼睛正从哪儿探出来（Z17a；nil = 没露）：隔一阵自己随机挑一处冒出来看一眼，有人碰键盘鼠标时也冒
  /// （和退出提示同起同落，提示被设置关掉时照冒）；熄屏样式、动画不做时不冒
  private(set) var peek: Peek?
  /// 这一次告示上的动画做不做（进入时定，animates(enabled:reduceMotion:)）：表情动、出场、表情甩一下、冒眼睛
  private(set) var animates = false
  /// 退出密码和输到哪了（进入时从钥匙串读一次；nil = 没设，按住满了直接退出）
  private(set) var passcode: Passcode?
  /// 密码框开着（设了密码、按住满了之后）：按键归它，退出提示和眼睛不出
  private(set) var isAsking = false
  /// 解好的表情帧，按表情 id：进入后在主线程外解，解完才有（之前画面显示静止画面）；各块屏的画面共用这一份
  private(set) var frames: [String: StatusEmoji.Frames] = [:]
  /// 截图自检摆「按住到一半」的进度环；正常使用是 0，环由画面自己做动画
  @ObservationIgnored let heldProgress: Double
  /// 出场（Z16a）摆在第几秒：截图自检摆中间帧，设置里的预览、选状态的卡片摆在播完（无穷大）；
  /// nil = 真的会话，画面出现时自己从头播
  @ObservationIgnored let entranceAt: Double?

  // MARK: AppDelegate 接上的

  @ObservationIgnored var island: Island?
  @ObservationIgnored var hotKeys: HotKeyCenter?
  /// 收起三块浮层
  @ObservationIgnored var hidePanels: () -> Void = {}
  /// 现在进不了的原因（正在录屏 / 录音：岛的标题和说明）；nil = 能进
  @ObservationIgnored var blocker: () -> (title: String, detail: String)? = { nil }
  /// 正在做一会儿就完的事（截图框选、读选中的文字）：不进、不提示
  @ObservationIgnored var isBusy: () -> Bool = { false }
  /// 退出之后（App 退出时不调）：在状态屏里时到点的提醒这会儿再看（2026-11-04 提醒 C11）
  @ObservationIgnored var onExit: () -> Void = {}
  /// 进入了（菜单栏图标挂角标）
  @ObservationIgnored var onEnter: () -> Void = {}

  /// 在状态屏里（退出的那一刻就不算了，面板可能还在淡出、拦截可能还在等按着的键松开）
  @ObservationIgnored private(set) var isActive = false
  @ObservationIgnored private var block: InputBlock?
  @ObservationIgnored private var panels: [StatusScreenPanel] = []
  @ObservationIgnored private var hold = ExitHold()
  @ObservationIgnored private var touches = 0
  @ObservationIgnored private var isLocked = false
  /// 锁屏之后确实看到过「会话不在用户手里」（轮询兜底只在看到过之后才认「回来了」）
  @ObservationIgnored private var sawAway = false
  /// 进入时全局热键是不是开着（设置里正在录快捷键时本来就停着）：退出时原来开着才恢复
  @ObservationIgnored private var hotKeysWereActive = false
  @ObservationIgnored private var activity: NSObjectProtocol?
  @ObservationIgnored private var tickTimer: Timer?
  @ObservationIgnored private var autoEndTimer: Timer?
  @ObservationIgnored private var holdTimer: Timer?
  @ObservationIgnored private var hintTimer: Timer?
  @ObservationIgnored private var promptTimer: Timer?
  /// 下一次自己冒眼睛
  @ObservationIgnored private var peekTimer: Timer?
  /// 上一次眼睛是从哪条边出来的（下一次换一条）
  @ObservationIgnored private var lastPeekEdge: Peek.Edge?
  @ObservationIgnored private var lingerTimer: Timer?
  @ObservationIgnored private var keyTimer: Timer?
  @ObservationIgnored private var awayTimer: Timer?
  /// 正在解表情的帧
  @ObservationIgnored private var decoding: Task<Void, Never>?
  @ObservationIgnored private lazy var watcher = Watcher(screen: self)
  /// 鼠标上一次在哪、什么时候，和这一阵累计挪了多远
  @ObservationIgnored private var lastMouse: (point: CGPoint, at: ContinuousClock.Instant)?
  @ObservationIgnored private var travelled: CGFloat = 0

  /// 退出提示浮出来留多久
  static let hintDwell: TimeInterval = 3
  /// 鼠标一阵里累计挪过这么远就浮出退出提示
  static let mouseTravel: CGFloat = 40
  /// 退出之后拦截最多再留多久
  static let lingerLimit: TimeInterval = 2
  /// 退出提示胶囊的大小、离屏幕底边多远（画面按它摆，鼠标按住的命中也按它算）。宽 148 是按中文「按住 Esc 退出」定的；
  /// 别的语言的两段字比中文宽多少，胶囊就宽多少（英文「Hold Esc to exit」放不下，中文照旧 148）
  static let hintSize: CGSize = {
    let font = NSFont.systemFont(ofSize: 13, weight: .medium)
    func width(_ text: String) -> CGFloat {
      (text as NSString).size(withAttributes: [.font: font]).width
    }
    let parts = [hintHold, hintExit]
    let extra =
      parts.map { width(String(localized: $0)) }.reduce(0, +)
      - parts.map { width($0.chinese) }.reduce(0, +)
    return CGSize(width: 148 + max(0, ceil(extra)), height: 40)
  }()
  /// 退出提示的两段字：「按住」[Esc]「退出」（英文 Hold [Esc] to exit；退出是退出状态屏，不是退出 App，显式 key）
  static let hintHold: LocalizedStringResource = "按住"
  static let hintExit = LocalizedStringResource(
    "statusScreen.hintExit", defaultValue: "退出",
    comment: "状态屏底部的提示「按住 [Esc] 退出」的后半句：退出状态屏（不是退出 App）")
  static let hintBottom: CGFloat = 56
  /// 眼睛那张图露出屏幕边几成。图上面空着四分之一：露八成时眼睛本身露出约八成
  static let eyesShown: CGFloat = 0.8
  /// 没人碰时眼睛隔多久自己冒一次（秒，每次在这个范围里随机）
  static let peekGap: ClosedRange<TimeInterval> = 15...45

  /// 眼睛从哪儿探出来：屏幕的哪条边、沿着边的哪儿（0–1：上下两条边从左往右，左右两条边从下往上；
  /// 0 和 1 是贴着角、整只还在这条边上，0.5 是正中）
  struct Peek: Equatable {
    enum Edge: CaseIterable {
      case top, bottom, left, right

      /// 图要转多少度：图的下边朝着那条边（从底边探出来是原样，从顶边是倒着的）
      var degrees: Double {
        switch self {
        case .bottom: 0
        case .left: 90
        case .top: 180
        case .right: -90
        }
      }

      /// 往屏幕外挪 distance 是画面坐标（y 向下）里的多少：缩回去时整个挪出那条边
      func outward(_ distance: CGFloat) -> CGSize {
        switch self {
        case .top: CGSize(width: 0, height: -distance)
        case .bottom: CGSize(width: 0, height: distance)
        case .left: CGSize(width: -distance, height: 0)
        case .right: CGSize(width: distance, height: 0)
        }
      }
    }

    let edge: Edge
    let along: CGFloat
  }

  init() {
    heldProgress = 0
    entranceAt = nil
  }

  /// 截图自检、设置里的预览、选状态的卡片直接摆出某个样子（不建窗口、不拦输入）；正常使用就是 `StatusScreen()`。
  /// animates + entrance 摆出场的某一刻（不给 entrance 是播完的样子；给 nil 是画面出现时真的播一遍，单测用）；
  /// frames 是预览里要动的表情的帧；asking 摆密码框开着、输到一半的样子；peek 摆眼睛从某一处探出来
  init(
    showing preset: StatusPreset, startedAt: Date, elapsed: Int, showsHint: Bool = false,
    held: Double = 0, peek: Peek? = nil, animates: Bool = false,
    entrance: Double? = .infinity, frames: [String: StatusEmoji.Frames] = [:],
    asking passcode: Passcode? = nil
  ) {
    self.preset = preset
    self.startedAt = startedAt
    self.elapsed = elapsed
    self.showsHint = showsHint
    self.peek = peek
    self.animates = animates
    self.frames = frames
    self.passcode = passcode
    isAsking = passcode != nil
    heldProgress = held
    entranceAt = entrance
  }

  // MARK: 纯函数

  /// 时长：「不到 1 分钟」「5 分钟」「1 小时」「1 小时 23 分」
  static func span(_ seconds: Int) -> String {
    let minutes = seconds / 60
    if minutes < 1 { return String(localized: "不到 1 分钟") }
    if minutes < 60 { return String(localized: "\(minutes) 分钟") }
    return minutes % 60 == 0
      ? String(localized: "\(minutes / 60) 小时")
      : String(
        localized: "statusScreen.hoursMinutes",
        defaultValue: "\(minutes / 60) 小时 \(minutes % 60) 分",
        comment: "时长：1 小时 23 分")
  }

  /// 小字里的时长，精确到秒：「5 秒」「3 分 05 秒」「1 小时 23 分 05 秒」。前面有更大的单位时补成两位：
  /// 这行字每秒在变，宽度别跟着跳（配等宽数字）
  static func clock(_ seconds: Int) -> String {
    let (hours, minutes, rest) = (seconds / 3600, seconds / 60 % 60, seconds % 60)
    func padded(_ value: Int) -> String { value < 10 ? "0\(value)" : "\(value)" }
    if hours > 0 {
      return String(
        localized: "statusScreen.clockHours",
        defaultValue: "\(hours) 小时 \(padded(minutes)) 分 \(padded(rest)) 秒",
        comment: "状态屏小字里每秒在变的时长：1 小时 23 分 05 秒（分、秒补成两位）")
    }
    return minutes > 0
      ? String(
        localized: "statusScreen.clockMinutes", defaultValue: "\(minutes) 分 \(padded(rest)) 秒",
        comment: "状态屏小字里每秒在变的时长：3 分 05 秒（秒补成两位）")
      : String(
        localized: "statusScreen.clockSeconds", defaultValue: "\(rest) 秒",
        comment: "状态屏小字里每秒在变的时长：5 秒")
  }

  /// 小字里每秒在变的那个数：定了自动结束的是还剩几秒（倒数），没定的是已经过了几秒
  static func reading(elapsed: Int, autoEndMinutes: Int) -> Int {
    autoEndMinutes > 0 ? max(0, autoEndMinutes * 60 - elapsed) : elapsed
  }

  /// 定了自动结束的、按墙上的时间到点了没有：睡着时定时器不走，醒来那一下和每秒那一下都看它（对标排查 plugins-A1）
  static func isOver(elapsed: Int, autoEndMinutes: Int) -> Bool {
    autoEndMinutes > 0 && elapsed >= autoEndMinutes * 60
  }

  /// 画面上那行小字（started 是格式化好的时间）：「14:02 开始 · 已 1 小时 23 分 05 秒」；
  /// 定了自动结束的倒数：「14:02 开始 · 还剩 4 分 32 秒」
  static func footer(started: String, seconds: Int, autoEndMinutes: Int = 0) -> String {
    let reading = clock(reading(elapsed: seconds, autoEndMinutes: autoEndMinutes))
    return autoEndMinutes > 0
      ? String(
        localized: "statusScreen.footerLeft", defaultValue: "\(started) 开始 · 还剩 \(reading)",
        comment: "状态屏的小字：几点开始的 · 还剩多久（定了自动结束）")
      : String(
        localized: "statusScreen.footerElapsed", defaultValue: "\(started) 开始 · 已 \(reading)",
        comment: "状态屏的小字：几点开始的 · 已经过了多久")
  }

  /// 怎么退出的一句话（进入时的播报、整屏的无障碍名字）
  static func exitWording(passcode: Bool) -> String {
    passcode ? String(localized: "按住 Esc 两秒，再输入密码退出") : String(localized: "按住 Esc 两秒退出")
  }

  /// 结束时刘海岛的详情：「持续 1 小时 23 分 · 挡下 12 次触碰」；自动结束的写「到 5 分钟自动结束」；没有触碰就不写后半句
  static func summary(_ reason: ExitReason, seconds: Int, touches: Int, autoEndMinutes: Int)
    -> String
  {
    if reason == .revoked { return String(localized: "「辅助功能」授权被关掉了，键盘鼠标拦不住") }
    let duration = span(reason == .autoEnd ? autoEndMinutes * 60 : seconds)
    let lasted =
      reason == .autoEnd
      ? String(
        localized: "statusScreen.autoEnded", defaultValue: "到 \(duration)自动结束",
        comment: "状态屏结束时刘海岛的详情：到了定的时长自动结束（%@ 是「5 分钟」）")
      : seconds < 60
        ? String(
          localized: "statusScreen.lastedShort", defaultValue: "持续\(duration)",
          comment: "状态屏结束时刘海岛的详情：持续不到 1 分钟（中文这里不空格）")
        : String(
          localized: "statusScreen.lasted", defaultValue: "持续 \(duration)",
          comment: "状态屏结束时刘海岛的详情：持续 1 小时 23 分")
    return touches > 0
      ? String(
        localized: "statusScreen.touches", defaultValue: "\(lasted) · 挡下 \(touches) 次触碰",
        comment: "状态屏结束时刘海岛的详情：持续多久 · 拦下了几次触碰")
      : lasted
  }

  /// 防残影（纯函数）：第几分钟 → 告示那一列挪开多少。液晶屏长时间显示静止画面会留残影（Apple 的支持文档建议别让
  /// 静止画面一直停着），「屏幕常亮」的状态一挂就是几小时：每分钟挪几个点，横向 ±12、纵向 ±8 以内，
  /// 两个方向的周期不一样、轨迹不很快重复；第 0 分钟在正中。退出提示只出现 3 秒，不用挪
  static func drift(minute: Int) -> CGSize {
    CGSize(
      width: (12 * sin(Double(minute) * 0.9)).rounded(),
      height: (8 * sin(Double(minute) * 0.55)).rounded())
  }

  /// 退出提示在一块屏上的范围（全局坐标，原点左下）：底部居中
  static func hintFrame(in screen: CGRect) -> CGRect {
    CGRect(
      x: screen.midX - hintSize.width / 2, y: screen.minY + hintBottom, width: hintSize.width,
      height: hintSize.height)
  }

  /// 眼睛有多大：边长 = 那块屏的标题字号（比告示上的表情小一号）
  static func eyesSide(screenHeight: CGFloat) -> CGFloat {
    StatusScreenView.titleSize(screenHeight: screenHeight)
  }

  /// 眼睛探出来之后在一块屏上的范围（全局坐标，原点左下）：贴着那条边，两成在屏幕外；沿着边从这个角到那个角
  /// （along 0–1），整只都在这条边上
  static func eyesFrame(in screen: CGRect, at peek: Peek) -> CGRect {
    let side = eyesSide(screenHeight: screen.height)
    let outside = side * (1 - eyesShown)
    let x = screen.minX + (screen.width - side) * peek.along
    let y = screen.minY + (screen.height - side) * peek.along
    let origin =
      switch peek.edge {
      case .bottom: CGPoint(x: x, y: screen.minY - outside)
      case .top: CGPoint(x: x, y: screen.maxY - side + outside)
      case .left: CGPoint(x: screen.minX - outside, y: y)
      case .right: CGPoint(x: screen.maxX - side + outside, y: y)
      }
    return CGRect(origin: origin, size: CGSize(width: side, height: side))
  }

  /// 上下两条边正中有东西时让开的那一段（沿边的比例）：退出提示宽 148、刘海宽两百来点，加上眼睛自己的宽度，
  /// 一千点宽的屏上也够
  static let peekMiddle: ClosedRange<CGFloat> = 0.35...0.65

  /// 随机挑一处探头（纯函数，随机数是传进来的）：四条边里挑一条，不连着两次同一条；沿着边的位置整条边都可能——
  /// 正中、贴着角都行（2026-10-12 用户要求）。只有两种时候让开正中那一段、挪到两边去：底边正中这会儿是退出提示
  /// （clearOfHint：有人碰了键盘鼠标、提示正要浮出来的那一次）；顶边正中是刘海（clearOfNotch：有带刘海的屏，
  /// 探出来也被摄像头那一块挡着）
  static func randomPeek(
    after last: Peek.Edge?, clearOfHint: Bool, clearOfNotch: Bool,
    using generator: inout some RandomNumberGenerator
  ) -> Peek {
    let edge = Peek.Edge.allCases.filter { $0 != last }.randomElement(using: &generator) ?? .bottom
    var along = CGFloat.random(in: 0...1, using: &generator)
    let isBlocked = (edge == .bottom && clearOfHint) || (edge == .top && clearOfNotch)
    if isBlocked, peekMiddle.contains(along) {
      // 正中那一段对半挪到左右两头，仍然是均匀的
      let width = peekMiddle.upperBound - peekMiddle.lowerBound
      along += along < 0.5 ? -width : width
    }
    return Peek(edge: edge, along: along)
  }

  /// 告示上的动画现在做不做（纯函数）：设置里的总开关开着，而且系统没开「减弱动态效果」
  static func animates(enabled: Bool, reduceMotion: Bool) -> Bool { enabled && !reduceMotion }

  /// 冒不冒眼睛（纯函数；隔一阵自己冒、有人碰键盘鼠标时冒都看它）：动画做着才冒，熄屏样式不冒（要保持纯黑）
  static func peeks(_ style: StatusPreset.Look, animates: Bool) -> Bool {
    animates && style != .blackout && style != .clear
  }

  /// 不遮屏的胶囊最大多大：宽按最长的标题留够（字超出就截），高同退出提示
  static let clearSize = CGSize(width: 420, height: 40)
  /// 胶囊离菜单栏（刘海）下沿多远
  static let clearGap: CGFloat = 8
  /// 面板比胶囊四周多出来的透明余量：放得下玻璃的边光、阴影和被碰时左右晃的那几点（透明处点穿）
  static let clearMargin: CGFloat = 16

  /// 不遮屏的面板放在哪（纯函数）：胶囊在屏幕顶部正中、菜单栏和刘海下面 clearGap，面板四周再多 clearMargin。
  /// visibleTop = 那块屏 visibleFrame 的上沿；菜单栏自动隐藏时它是屏幕顶，有刘海的屏再按 safeTop（刘海那一截）兜一道
  static func clearFrame(screen: CGRect, visibleTop: CGFloat, safeTop: CGFloat = 0) -> CGRect {
    let top = min(visibleTop, screen.maxY - safeTop, screen.maxY)
    return CGRect(
      x: screen.midX - clearSize.width / 2,
      y: top - clearGap - clearSize.height,
      width: clearSize.width, height: clearSize.height
    ).insetBy(dx: -clearMargin, dy: -clearMargin)
  }

  /// 按住胶囊退出时认的那一块（纯函数）：面板正中、看得见的胶囊——收着时是表情那个小圆，展开时是整条（面板里透明的余量不算）
  static func clearHit(panel: CGRect, expanded: Bool) -> CGRect {
    let width = expanded ? clearSize.width : clearSize.height
    return CGRect(
      x: panel.midX - width / 2, y: panel.midY - clearSize.height / 2, width: width,
      height: clearSize.height)
  }

  /// 菜单栏里的「退出「X」」：在状态屏里就只给它（平时只有不遮屏、鼠标没拦着时点得到菜单栏；拦截被系统短暂停用、
  /// 读屏「显示菜单」时也别冒出截图这些用不了键盘的动作）
  var exitableTitle: String? {
    guard isActive, let preset else { return nil }
    return preset.displayTitle
  }

  /// 菜单栏「退出「X」」：没设退出密码直接退出，设了的同按住满了——浮出密码框
  func requestExit() {
    guard isActive, !isLocked else { return }
    holdCompleted()
  }

  /// 进入时要解哪些表情的帧（纯函数）：这个状态自己的（选了才有）和眼睛；熄屏样式什么都不显示、动画不做时一个都不解
  static func emojiToDecode(_ preset: StatusPreset, animates: Bool) -> [String] {
    let own = preset.symbol.isEmpty ? [] : [preset.symbol]
    // 不遮屏的胶囊上只有自己的表情、不冒眼睛
    if preset.style == .clear { return animates ? own : [] }
    guard peeks(preset.style, animates: animates) else { return [] }
    return own + [StatusEmoji.eyes]
  }

  /// 哪块屏的面板当 key：鼠标所在的那块，都不在就第一块
  static func keyIndex(mouse: CGPoint, screens: [CGRect]) -> Int {
    NSScreen.index(containing: mouse, in: screens) ?? 0
  }

  /// 从卡片长到整屏的是哪块屏的面板：卡片（它的中心）所在的那块，都不在就第一块
  static func growingIndex(card: CGRect, screens: [CGRect]) -> Int {
    keyIndex(mouse: CGPoint(x: card.midX, y: card.midY), screens: screens)
  }

  var footer: String {
    Self.footer(
      started: startedAt.formatted(date: .omitted, time: .shortened), seconds: elapsed,
      autoEndMinutes: preset?.autoEndMinutes ?? 0)
  }

  // MARK: 进入

  /// 进入一个状态。没有辅助功能授权、已经在状态屏里、正在截图框选或录快捷键、正在录屏 / 录音、拦截建不起来时不进入。
  /// card：从选状态的面板进来时选中的那张卡片在屏幕上的位置（Z14a）——那块屏的画面从它长到整屏；只是画面的事，
  /// 下面各步的顺序和不带它时一样
  func enter(_ preset: StatusPreset, from card: CGRect? = nil) {
    guard !isActive else { return }
    guard Permissions.isAccessibilityTrusted else {
      Log.statusScreen.warning("进不去：没有辅助功能授权")
      Permissions.requestAccessibility()
      island?.show(
        "状态屏需要「辅助功能」授权",
        detail: Permissions.isLimitedToChosenApps ? Permissions.limitedHint : nil, tone: .warning,
        actions: [.settings(for: .accessibility)])
      return
    }
    // 框选遮罩要键盘；设置里正在录快捷键时热键停着、录制框等着按键：都不进（一会儿就完，不出提示）
    guard !isBusy(), !OverlayPanel.isSelectingRegion(in: NSApp.windows), hotKeys?.recording == nil
    else { return NSSound.beep() }
    // 录屏 / 录音中：控制条和停止项会被盖住、热键停着，退出前停不了；长截图的自动滚动还会被拦截吞掉（同录屏录音互斥的提示）
    if let blocker = blocker() {
      island?.show("\(blocker.title)", detail: "\(blocker.detail)", tone: .warning)
      return
    }
    // 上一次退出后还在等按键松开的拦截：先作废，不叠两个
    endLinger()
    // 退出密码趁键盘鼠标还没被拦先读好（钥匙串万一要弹确认框，这时还点得了）。读不到就当没设：
    // 宁可少一道验证，也不把人关在里面
    let passcode = Passcode.load()
    guard
      let block = InputBlock(
        pointer: preset.stopsPointer, onEvent: { [weak self] in self?.handle($0) })
    else {
      island?.show("没能进入状态屏", detail: "键盘鼠标的拦截没建起来", tone: .error)
      return
    }
    self.block = block
    // 先把状态摆好再动别的：isActive 还是 false 时进来的事件走「已退出、等按键松开」那条路，会把刚建的拦截作废
    isActive = true
    isLocked = false
    sawAway = false
    hold = ExitHold()
    touches = 0
    lastMouse = nil
    travelled = 0
    showsHint = false
    peek = nil
    lastPeekEdge = nil
    isHolding = false
    isAsking = false
    self.passcode = passcode
    startedAt = .now
    elapsed = 0
    drift = .zero
    animates = Self.animates(
      enabled: UserDefaults.standard.bool(forKey: Prefs.statusScreenAnimations),
      reduceMotion: Style.reduceMotion)
    self.preset = preset
    hidePanels()
    hotKeysWereActive = hotKeys?.isActive ?? false
    hotKeys?.suspend()
    // 不遮屏的面板是顶上一枚小胶囊：不从卡片长出来；一进来先展开一会儿，说清楚怎么退出
    arrangePanels(growingFrom: preset.style == .clear ? nil : card)
    setActivity(preset.power)
    hideCursor()
    if preset.style == .clear { revealHint() }
    // 菜单跟踪、模态期间也要走：定时器都挂 common 模式。小字精确到秒，每秒走一下；没有小字的（熄屏什么都不显示、
    // 不遮屏的胶囊、关了「显示时间」的告示）每分钟一下就够（防残影挪位、确认拦截还开着）
    let beat: TimeInterval = preset.showsClock ? 1 : 60
    tickTimer = schedule(
      Timer(fire: startedAt + beat, interval: beat, repeats: true) { [weak self] _ in
        MainActor.assumeIsolated { self?.tick() }
      })
    if preset.autoEndMinutes > 0 {
      let end = startedAt + TimeInterval(preset.autoEndMinutes * 60)
      autoEndTimer = schedule(
        Timer(fire: end, interval: 0, repeats: false) { [weak self] _ in
          MainActor.assumeIsolated {
            guard let self else { return }
            // 锁着屏到点：结束留给解锁（锁着时结束，「状态屏已结束」没人看到），但别再拦着电脑睡觉
            if self.isLocked { self.setActivity(.normal) } else { self.exit(.autoEnd) }
          }
        })
    }
    scheduleIdlePeek()
    watcher.start()
    Island.announce("状态屏：\(preset.displayTitle)。\(Self.exitWording(passcode: passcode != nil))")
    // 真进来了才记：选状态的面板下次默认选中它（菜单栏、启动器进的也算）
    UserDefaults.standard.set(preset.id, forKey: Prefs.statusScreenLastPreset)
    decodeFrames(for: preset)
    onEnter()
  }

  /// 在主线程外把要动的表情解好（先这个状态自己的，再眼睛；各约 0.2–0.4 s），解完一个画面上那个就动起来。
  /// 进入不等它；期间锁屏、退出了就不要了
  private func decodeFrames(for preset: StatusPreset) {
    releaseFrames()
    let ids = Self.emojiToDecode(preset, animates: animates)
    guard !ids.isEmpty else { return }
    decoding = Task { [weak self] in
      // 先把解得出的都解了（自带的、下好了的、眼睛），自己挑的系统表情还没下好的再去下：眼睛不等下载
      for id in ids {
        let decoded = await StatusEmoji.decode(id)
        guard !Task.isCancelled, let self else { return }
        self.frames[id] = decoded
      }
      for id in ids where self?.frames[id] == nil {
        let decoded = await StatusEmoji.load(id)
        guard !Task.isCancelled, let self else { return }
        self.frames[id] = decoded
      }
    }
  }

  /// 帧放掉（一个表情十几到几十 MB，只在告示显示着的时候占）：还在解的不要了，解好的放手——画面跟着换回静止画面、
  /// 图层上的动画拿掉。退出时面板也收掉了；锁屏时面板只是收着，但解锁就结束，不会再露出来
  private func releaseFrames() {
    decoding?.cancel()
    decoding = nil
    frames = [:]
  }

  /// 保持唤醒换成 power 那一档（先起新的再还旧的，中间不留空档）
  private func setActivity(_ power: StatusPreset.Power) {
    let next = Self.activityOptions(power).map {
      ProcessInfo.processInfo.beginActivity(options: $0, reason: "状态屏")
    }
    if let activity { ProcessInfo.processInfo.endActivity(activity) }
    activity = next
  }

  /// 鼠标指针藏到下一次挪动（进入时、退出提示收起时）。本 App 不在前台，系统不一定理会：藏不掉也不碍事。
  /// 不遮屏不藏：屏幕上的东西还要看、要点
  private func hideCursor() {
    guard preset?.style != .clear else { return }
    NSCursor.setHiddenUntilMouseMoves(true)
  }

  /// 电源：照常不拦；不睡眠只防系统闲置睡眠；屏幕常亮连显示器闲置熄灭一起防（同录屏）
  static func activityOptions(_ power: StatusPreset.Power) -> ProcessInfo.ActivityOptions? {
    switch power {
    case .normal: nil
    case .awake: [.idleSystemSleepDisabled, .userInitiated]
    case .displayOn: [.idleSystemSleepDisabled, .idleDisplaySleepDisabled, .userInitiated]
    }
  }

  /// 每块屏一张面板，按现在的屏幕摆（进入时、屏幕参数变了时）；没有哪张是 key 就让鼠标所在屏的那张当。
  /// card：进入时选中的卡片在屏幕上的位置——它所在的那块屏的面板从它长到整屏，其余的照常淡入；减弱动态效果时都不长
  fileprivate func arrangePanels(growingFrom card: CGRect? = nil) {
    // 锁着屏时面板收着，不重排：解锁就结束了
    guard isActive, !isLocked else { return }
    let clear = preset?.style == .clear
    let screens = NSScreen.screens.map {
      clear
        ? Self.clearFrame(
          screen: $0.frame, visibleTop: $0.visibleFrame.maxY, safeTop: $0.safeAreaInsets.top)
        : $0.frame
    }
    let growing =
      Style.reduceMotion ? nil : card.map { Self.growingIndex(card: $0, screens: screens) }
    while panels.count > screens.count { panels.removeLast().dismiss(fading: false) }
    for (index, frame) in screens.enumerated() {
      if index < panels.count {
        panels[index].setFrame(frame, display: true)
      } else {
        let panel = StatusScreenPanel(frame: frame, session: self)
        panel.onKey = { [weak self] in self?.handle($0) }
        panel.onMouseMoved = { [weak self] in self?.mouseMoved() }
        panel.onResignKey = { [weak self] in self?.panelResignedKey() }
        panels.append(panel)
        panel.present(
          fading: !Style.reduceMotion, growingFrom: index == growing ? card : nil)
      }
    }
    takeKey()
  }

  /// 安全输入开着时按键靠 key 面板接：key 被别的窗口拿走了就拿回来（只 makeKey，永远不激活本 App）
  private func takeKey() {
    guard isActive, !isLocked, !panels.contains(where: \.isKeyWindow) else { return }
    // 不遮屏的面板只是顶上一枚胶囊：按鼠标在哪块屏挑（面板和屏幕同序）
    let frames =
      preset?.style == .clear ? NSScreen.screens.map(\.frame) : panels.map(\.frame)
    let index = Self.keyIndex(mouse: NSEvent.mouseLocation, screens: frames)
    if panels.indices.contains(index) { panels[index].makeKey() }
  }

  /// key 面板丢了 key（前台 App 弹了窗、别的窗口抢走）：稍后拿回来。安全输入开着时拦截看不到键盘，不能等「下一次触碰」。
  /// 隔 0.3 秒、一次只排一个：碰上一直抢 key 的窗口也不会转圈
  private func panelResignedKey() {
    guard isActive, !isLocked, keyTimer == nil else { return }
    keyTimer = schedule(
      Timer(timeInterval: 0.3, repeats: false) { [weak self] _ in
        MainActor.assumeIsolated {
          guard let self else { return }
          self.keyTimer = nil
          // 只拦键盘的不遮屏：鼠标能用，点了别的窗口是正常在用。普通按键拦截吞得到，只有安全输入开着（拦截看不到按键）时
          // 才抢回 key；别的时候隔 0.3 秒再看一眼、不抢（不然别的 App 刚点开的弹出面板马上失焦收起、输入框光标一直闪没）。
          // ponytail: 点进别的 App 的密码框到这里看到安全输入之间最多 0.3 秒，这期间打的字会进那个框
          if self.preset?.stopsPointer == false, !self.panels.contains(where: \.isKeyWindow),
            HotKeyCenter.SecureInputBlock.current() == nil
          {
            return self.panelResignedKey()
          }
          self.takeKey()
        }
      })
  }

  // MARK: 事件

  /// 拦截和 key 面板的按键都喂到这里
  func handle(_ event: InputBlock.Event) {
    let now = ContinuousClock.now
    guard isActive else {
      // 已经退出、拦截还留着：只等按着的键松开
      _ = hold.handle(event, at: now)
      if !hold.isAnythingDown(at: now) { endLinger() }
      return
    }
    // 锁着屏：拦截暂停、面板收着，不该有事件；有也不理
    guard !isLocked else { return }
    guard !isAsking else { return typePasscode(event, at: now) }
    // 不遮屏：胶囊一直在（收着时是小圆），按住它就是按住退出提示
    let hints =
      preset?.style == .clear
      ? panels.map { Self.clearHit(panel: $0.frame, expanded: showsHint || isHolding) }
      : showsHint ? panels.map { Self.hintFrame(in: $0.frame).insetBy(dx: -8, dy: -8) } : []
    let touched = hold.handle(event, at: now, hints: hints)
    syncHold()
    guard touched else { return }
    touches += 1
    shakes += 1
    revealHint()
    takeKey()
  }

  /// 面板报鼠标挪了：一阵里（中间停不超过 1 秒）累计超过 mouseTravel 就浮出退出提示。按位置算距离，同一下挪动报两次不重复算
  private func mouseMoved() {
    // 鼠标没拦着（不遮屏、只拦键盘）：挪鼠标是正常在用，不算碰、不展开胶囊
    guard isActive, !isLocked, preset?.stopsPointer != false else { return }
    let (point, now) = (NSEvent.mouseLocation, ContinuousClock.now)
    if let lastMouse, now - lastMouse.at < .seconds(1) {
      travelled += hypot(point.x - lastMouse.point.x, point.y - lastMouse.point.y)
    } else {
      travelled = 0
    }
    lastMouse = (point, now)
    guard travelled > Self.mouseTravel else { return }
    travelled = 0
    revealHint()
    takeKey()
  }

  /// 退出判断变了（开始按住 / 取消）：进度环跟上，起 / 撤到点的定时器
  private func syncHold() {
    let holding = hold.holding != nil
    guard holding != isHolding else { return }
    isHolding = holding
    holdTimer?.invalidate()
    holdTimer = nil
    if holding { scheduleHoldEnd(after: ExitHold.duration) }
    // 开始：提示（开着的话）连同进度环一起出来；取消：再留一会儿，看得见环缩回去
    revealHint()
  }

  private func scheduleHoldEnd(after rest: Duration) {
    let seconds = Double(rest.components.seconds) + Double(rest.components.attoseconds) / 1e18
    holdTimer = schedule(
      Timer(timeInterval: max(0, seconds), repeats: false) { [weak self] _ in
        MainActor.assumeIsolated {
          guard let self, self.isActive, let rest = self.hold.remaining(at: .now) else { return }
          if rest <= .zero { self.holdCompleted() } else { self.scheduleHoldEnd(after: rest) }
        }
      })
  }

  // MARK: 退出密码

  /// 按住满了：没设密码直接退出；设了的浮出密码框，输对了才退出。按住到此为止（进度环缩回、退出提示让位），
  /// 之后再按 esc 是「不输了」
  private func holdCompleted() {
    guard passcode != nil else { return exit(.held) }
    isAsking = true
    passcode?.begin()
    hold.cancel()
    syncHold()
    hintTimer?.invalidate()
    showsHint = false
    peek = nil
    restartPromptTimer()
    Island.announce("输入密码退出，按 Esc 取消")
  }

  /// 密码框开着时的事件：数字、⌫、esc 归它，别的不理（不算触碰、不晃）。退出判断只跟着记哪些键还按着
  /// （输对退出之后拦截要等它们松开），不让它开始新的一次按住
  private func typePasscode(_ event: InputBlock.Event, at now: ContinuousClock.Instant) {
    _ = hold.handle(event, at: now)
    hold.cancel()
    guard let outcome = passcode?.handle(event, at: now), outcome != .ignored else { return }
    takeKey()
    switch outcome {
    case .matched: exit(.held)
    case .cancelled, .gaveUp: closePrompt()
    case .wrong:
      Island.announce("密码不对")
      restartPromptTimer()
    case .edited, .ignored: restartPromptTimer()
    }
  }

  /// 一阵没按键就收起密码框（每按一下重新计）
  private func restartPromptTimer() {
    promptTimer?.invalidate()
    promptTimer = schedule(
      Timer(timeInterval: Passcode.idle, repeats: false) { [weak self] _ in
        MainActor.assumeIsolated { self?.closePrompt() }
      })
  }

  /// 收起密码框（按了 esc、连错太多次、一阵没按键、锁屏）：回到告示，要退出得重新按住
  private func closePrompt() {
    promptTimer?.invalidate()
    promptTimer = nil
    guard isAsking else { return }
    isAsking = false
    hideCursor()
  }

  /// 退出提示浮出 hintDwell 秒（设置里关了就永远不出现，只剩按住 esc）；按住期间到点不收。
  /// 眼睛也探出来、和它同起同落（Z17a）；提示被设置关掉时眼睛照冒。密码框开着时都不出
  private func revealHint() {
    guard !isAsking else { return }
    // 不遮屏的胶囊就是提示：设置里关了提示也照样展开（不然屏幕上什么都看不出来）
    let hint =
      preset?.style == .clear || UserDefaults.standard.bool(forKey: Prefs.statusScreenExitHint)
    let eyes = preset.map { Self.peeks($0.style, animates: animates) } ?? false
    guard hint || eyes else { return }
    showsHint = hint
    if eyes { peekOut(clearOfHint: hint) }
    startDwell()
  }

  /// 退出提示和眼睛露 hintDwell 秒再收（每次重新计；按住期间到点不收）
  private func startDwell() {
    hintTimer?.invalidate()
    hintTimer = schedule(
      Timer(timeInterval: Self.hintDwell, repeats: false) { [weak self] _ in
        MainActor.assumeIsolated {
          guard let self, !self.isHolding else { return }
          self.showsHint = false
          self.peek = nil
          self.hideCursor()
        }
      })
  }

  /// 眼睛探出来：随机挑一处（和上一次不同边）。已经露着就不换地方——换了会从这头滑到那头。
  /// clearOfHint：这一次退出提示也要浮出来，底边正中留给它
  private func peekOut(clearOfHint: Bool) {
    guard peek == nil else { return }
    var generator = SystemRandomNumberGenerator()
    let next = Self.randomPeek(
      after: lastPeekEdge, clearOfHint: clearOfHint,
      clearOfNotch: NSScreen.screens.contains { $0.safeAreaInsets.top > 0 }, using: &generator)
    lastPeekEdge = next.edge
    peek = next
  }

  /// 没人碰的时候眼睛隔一阵自己冒出来看一眼（2026-10-12 用户要求：不要等有人碰了才出现）：每次随机等 peekGap 秒，
  /// 一次性的定时器、到点再排下一次。到点时正忙着（提示浮着、眼睛已经露着、密码框开着、锁着屏）就跳过这一次。
  /// 熄屏样式、动画不做时不排
  private func scheduleIdlePeek() {
    peekTimer?.invalidate()
    peekTimer = nil
    guard isActive, let preset, Self.peeks(preset.style, animates: animates) else { return }
    peekTimer = schedule(
      Timer(timeInterval: .random(in: Self.peekGap), repeats: false) { [weak self] _ in
        MainActor.assumeIsolated {
          guard let self else { return }
          self.scheduleIdlePeek()
          guard !self.isLocked, !self.isAsking, !self.showsHint, self.peek == nil else { return }
          self.peekOut(clearOfHint: false)
          self.startDwell()
        }
      })
  }

  /// 每秒（没有那行小字的每分钟）：更新「已经多久」；跨了分钟时告示挪个位置（防残影），顺手确认拦截还开着
  /// （系统停用它的通知万一没来）。定时器到点可能早到一丝，四舍五入到整秒
  private func tick() {
    let seconds = Int(Date.now.timeIntervalSince(startedAt).rounded())
    if let preset, Self.isOver(elapsed: seconds, autoEndMinutes: preset.autoEndMinutes) {
      return exit(.autoEnd)
    }
    let minuteChanged = seconds / 60 != elapsed / 60
    elapsed = seconds
    guard minuteChanged else { return }
    drift = Self.drift(minute: seconds / 60)
    block?.ensureEnabled()
  }

  /// 电脑醒了：睡过了点就结束。醒来是锁着的不管（锁屏那条通知可能还没到），解锁就结束
  fileprivate func woke() {
    guard isActive, !isLocked, !InputBlock.isSessionAway else { return }
    tick()
  }

  /// 系统设置里改了辅助功能的名单：这一刻读授权可能还是旧的，隔一秒看一次、看三次。被关掉了马上退出、当场作废拦截——系统不要
  /// 它交回的事件了，键盘鼠标可能整个没反应（对标排查 plugins-B1；能吞事件的拦截都听这个通知，原来只有状态屏没听）
  fileprivate func accessibilityChanged() {
    Task {
      for _ in 0..<3 {
        try? await Task.sleep(for: .seconds(1))
        guard isActive else { return }
        if !Permissions.isAccessibilityTrusted { return exit(.revoked) }
      }
    }
  }

  private func schedule(_ timer: Timer) -> Timer {
    RunLoop.main.add(timer, forMode: .common)
    return timer
  }

  // MARK: 锁屏

  /// 锁屏、会话切走：不拦输入（登录窗口要能用），正在进行的按住取消，面板收掉（层级很高，别盖住锁屏界面；锁着屏告示
  /// 本来也看不到）。保持唤醒照旧，只是「屏幕常亮」降成只防睡眠：不然锁屏界面会一直亮着
  fileprivate func locked() {
    guard isActive, !isLocked else { return }
    isLocked = true
    block?.pause()
    hold.reset()
    syncHold()
    hintTimer?.invalidate()
    showsHint = false
    peek = nil
    // 解锁就结束了，不用再排
    peekTimer?.invalidate()
    peekTimer = nil
    // 每秒那一下（小字的时间、防残影挪位）也停：面板收掉了、看不见，解锁就退出（2026-12-09 设置焕新 5b E4）。
    // 到点自动结束的那个留着：锁着时到点只放掉防睡眠，结束留给解锁
    tickTimer?.invalidate()
    tickTimer = nil
    closePrompt()
    lastMouse = nil
    travelled = 0
    for panel in panels { panel.orderOut(nil) }
    releaseFrames()
    if preset?.power == .displayOn { setActivity(.awake) }
    // 解锁的通知万一没到（面板收着，没有别的路能退出）：每 2 秒看一眼会话状态。只在确实看到过「不在用户手里」之后
    // 才认「回来了」——读不到状态的系统上就只靠通知
    sawAway = InputBlock.isSessionAway
    awayTimer?.invalidate()
    awayTimer = schedule(
      Timer(timeInterval: 2, repeats: true) { [weak self] _ in
        MainActor.assumeIsolated {
          guard let self, self.isActive, self.isLocked else { return }
          if InputBlock.isSessionAway {
            self.sawAway = true
          } else if self.sawAway {
            self.exit(.unlocked)
          }
        }
      })
  }

  /// 解锁回来：自动结束（Z9）
  fileprivate func unlocked() { exit(.unlocked) }

  // MARK: 退出

  func exit(_ reason: ExitReason) {
    guard isActive, let preset else { return }
    isActive = false
    let seconds = Int(Date.now.timeIntervalSince(startedAt))
    Log.statusScreen.info("退出：\(Log.caseName(reason)) · 盖了 \(seconds) 秒")
    for timer in [
      tickTimer, autoEndTimer, holdTimer, hintTimer, promptTimer, peekTimer, keyTimer, awayTimer,
    ] {
      timer?.invalidate()
    }
    (tickTimer, autoEndTimer, holdTimer, hintTimer, promptTimer, peekTimer, keyTimer, awayTimer) =
      (nil, nil, nil, nil, nil, nil, nil, nil)
    isAsking = false
    passcode = nil
    watcher.stop()
    setActivity(.normal)
    for panel in panels { panel.dismiss(fading: reason != .quit && !Style.reduceMotion) }
    panels = []
    releaseFrames()
    hotKeys?.resume(wasActive: hotKeysWereActive)
    // 按着的键（按住退出的 esc / 左键）还没松：拦截留到松开，最多 lingerLimit 秒；App 要退出、没有键按着就当场作废
    // 鼠标没拦着时用鼠标按住胶囊退出的：面板收掉了、拦截又不收鼠标，那一下松开谁都收不到，不等它
    if preset.stopsPointer == false { _ = hold.handle(.leftUp, at: .now) }
    if reason == .quit || reason == .revoked || !hold.isAnythingDown(at: .now) {
      endLinger()
    } else {
      lingerTimer = schedule(
        Timer(timeInterval: Self.lingerLimit, repeats: false) { [weak self] _ in
          MainActor.assumeIsolated { self?.endLinger() }
        })
    }
    guard reason != .quit else { return }
    defer { onExit() }
    let summary = Self.summary(
      reason, seconds: seconds, touches: touches, autoEndMinutes: preset.autoEndMinutes)
    island?.show(
      "状态屏已结束", detail: "\(summary)",
      tone: reason == .revoked ? .warning : .info, symbol: HotKeyAction.statusScreen.symbol)
  }

  /// 作废拦截（退出后等到按键松开、等满了、App 退出、又要进入时）
  private func endLinger() {
    lingerTimer?.invalidate()
    lingerTimer = nil
    block?.invalidate()
    block = nil
  }
}

/// 锁屏 / 解锁 / 醒来 / 改了辅助功能授权 / 屏幕参数变化的通知接收者（selector 形式，同 HotKeyCenter 的 MenuTracking：@objc 方法
/// 按默认的 MainActor 隔离）。锁屏、授权那几条是分布式通知：本 App 从不激活，AppKit 会把不要求立即送达的分布式通知攒着，
/// 所以注册成 deliverImmediately
private final class Watcher: NSObject {
  weak var screen: StatusScreen?

  init(screen: StatusScreen) { self.screen = screen }

  func start() {
    let distributed = DistributedNotificationCenter.default()
    distributed.addObserver(
      self, selector: #selector(locked), name: .init("com.apple.screenIsLocked"), object: nil,
      suspensionBehavior: .deliverImmediately)
    distributed.addObserver(
      self, selector: #selector(unlocked), name: .init("com.apple.screenIsUnlocked"), object: nil,
      suspensionBehavior: .deliverImmediately)
    distributed.addObserver(
      self, selector: #selector(accessibilityChanged), name: .init("com.apple.accessibility.api"),
      object: nil, suspensionBehavior: .deliverImmediately)
    let workspace = NSWorkspace.shared.notificationCenter
    workspace.addObserver(
      self, selector: #selector(woke), name: NSWorkspace.didWakeNotification, object: nil)
    workspace.addObserver(
      self, selector: #selector(locked), name: NSWorkspace.sessionDidResignActiveNotification,
      object: nil)
    workspace.addObserver(
      self, selector: #selector(unlocked), name: NSWorkspace.sessionDidBecomeActiveNotification,
      object: nil)
    NotificationCenter.default.addObserver(
      self, selector: #selector(screensChanged),
      name: NSApplication.didChangeScreenParametersNotification, object: nil)
  }

  func stop() {
    DistributedNotificationCenter.default().removeObserver(self)
    NSWorkspace.shared.notificationCenter.removeObserver(self)
    NotificationCenter.default.removeObserver(self)
  }

  @objc private func locked(_ note: Notification) { screen?.locked() }
  @objc private func unlocked(_ note: Notification) { screen?.unlocked() }
  @objc private func woke(_ note: Notification) { screen?.woke() }
  @objc private func accessibilityChanged(_ note: Notification) { screen?.accessibilityChanged() }
  @objc private func screensChanged(_ note: Notification) { screen?.arrangePanels() }
}
