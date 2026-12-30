// 触控板手势的边缘滑动（issue #59 E1，2026-11-30，PLAN §10「触控板手势」「边缘滑动」）：每条边做什么（EdgeEffect）、每步多远、
// 触感、细调（EdgeSlide，读偏好）、触感的节奏（HapticCadence）和真的去做（发媒体键、方向键、打触感，主线程）。
// 切换 App（E2）的那一轮和面板在 AppSwitcher.swift。
// 改写自 Trackpad Edges（https://github.com/Jiao77/trackpad-edges，Copyright (c) 2026 Jiao77，MIT 许可，许可全文随包在
// Resources/trackpad-gestures-LICENSE.txt）的 Settings.swift（SlideEffect、HapticStyle、SlideBinding 的默认值和 0.01…0.2 的范围）、
// Gesture.swift（HapticCadence，照搬）、main.swift（move、sendMediaKey、sendKey、videoBrowsers）、TrackpadDriver.swift（强触觉，
// 在 Shell/Touchpad.actuate）。
// - 偏好：四条边各五个键（FingerGesture.Edge.effectKey 等），都注册默认值（全关、每步 0 = 跟着动作的默认、触感「层次」、细调关、
//   切换 App 一排 9 个），
//   跟着导出、同步（同手势的绑定）。认不出的值（更新版本的动作、触感）当默认，存着的不动，改了那一项才换掉。
// - 发键：亮度 ± 是 NX 键 2 / 3、音量 ± 是 0 / 1，系统定义事件（子类型 8）按下 + 抬起各一条，发到 HID 层（他的 sendMediaKey）：
//   系统照它真的按了一下那样调、出自己的提示；刘海岛插件开着「音量和亮度」时 MediaKeys 在会话层接住、吞掉、自己调一格、岛上画——
//   一下只调一次（MediaKeysTests 的实机自检发的就是这样一条）。细调加 ⇧⌥：系统的四分之一格；MediaKeys 见到 ⇧ ⌥ 就交回系统，
//   这一格是系统自己的提示。要「辅助功能」授权（没有它系统不收合成的事件）。
// - 快进快退（E2）：一步一个 ← / →（键码 123 / 124，不带修饰键，他的 sendKey），发到 HID 层、落到前台 App；只在前台是浏览器、
//   视频播放器（seekApps）时开（GestureTracker 认这条边之前看前台，开了以后前台换了 App 就停；主线程发键前再看一眼）。
//   他另有一种「实时视频预览」要装他的浏览器扩展，不做（用户定）。
// ponytail: 发键、触感都在主线程（框架线程每走满一步才派一次回来，不是每帧）；主线程卡住时这几格晚一点到、不丢。真嫌慢再挪到拦截线程上发

import AppKit
import Carbon.HIToolbox

/// 一条边滑动时做什么（他的 SlideEffect，不含「实时视频预览」）；原始值写进偏好（和他的同名），别改
enum EdgeEffect: String, CaseIterable {
  case off, brightness, volume, switchApps, seek

  var title: LocalizedStringResource {
    switch self {
    case .off: "关"
    case .brightness: "亮度"
    case .volume: "音量"
    case .switchApps: "切换 App"
    case .seek: "快进快退"
    }
  }

  /// 没调过每步距离时走多远：亮度、音量 0.055、切换 App 0.12（他的默认）；快进快退 0.02（他没有：他下边默认是视频预览 0.017）——
  /// 顺着边走 2% 发一下方向键，横着滑过半个触控板约 25 下（网页播放器一下 5 秒，约两分钟）
  var defaultStep: Double {
    switch self {
    case .off, .brightness, .volume: 0.055
    case .switchApps: 0.12
    case .seek: 0.02
    }
  }

  /// 有系统的细调档（⇧⌥ 再按亮度、音量键 = 四分之一格）
  var hasFineAdjust: Bool { self == .brightness || self == .volume }

  /// 一步发哪个媒体键：往上、往右（steps 是正的）是加
  func key(up: Bool) -> MediaKeys.Key? {
    switch self {
    case .off, .switchApps, .seek: nil
    case .brightness: up ? .brightnessUp : .brightnessDown
    case .volume: up ? .volumeUp : .volumeDown
    }
  }

  /// 一步的按下、抬起两条（他的 move）：亮度、音量是媒体键，快进快退是 ← / →（往上、往右是快进）；切换 App 不发键（AppSwitcher）
  func events(up: Bool, fine: Bool) -> [CGEvent] {
    [true, false].compactMap { down in
      switch self {
      case .brightness, .volume: key(up: up).flatMap { Self.mediaKey($0, down: down, fine: fine) }
      case .seek: Self.arrow(forward: up, down: down)
      case .off, .switchApps: nil
      }
    }
  }

  /// 走 steps 步：一步一个按键
  func perform(steps: Int, fine: Bool) {
    guard steps != 0 else { return }
    // 快进快退的 ← / → 是按下：记一笔，不算成正在打字（第七轮体检 E9 评审）；亮度、音量是系统定义事件，记了也不碍事
    OwnKeys.sent()
    for _ in 0..<abs(steps) {
      for event in events(up: steps > 0, fine: fine) { event.post(tap: .cghidEventTap) }
    }
  }

  /// 快进快退发的 ← / →（他的 sendKey(123 / 124)）：不带修饰键，这时按着 ⇧ 也不会变成选字
  static func arrow(forward: Bool, down: Bool) -> CGEvent? {
    let key = CGKeyCode(forward ? kVK_RightArrow : kVK_LeftArrow)
    let event = CGEvent(keyboardEventSource: nil, virtualKey: key, keyDown: down)
    event?.flags = []
    return event
  }

  /// 快进快退只在这些 App 在前台时开（他只认四个浏览器）：启动器认的那些浏览器（Browsers.all）、另几个浏览器、常见的视频播放器
  /// （← / → 在里面是快退 / 快进，或者一帧一帧走）。
  /// ponytail: 写死的名单；有人要别的播放器、浏览器再往这里加，多到加不完再做成设置里的列表
  static let seekApps: Set<String> = Set(Browsers.all.map(\.bundleID)).union([
    "com.apple.SafariTechnologyPreview", "app.zen-browser.zen", "com.kagi.kagimacOS",
    "com.ardia.browser", "com.gstudios.nook",
    "com.apple.QuickTimePlayerX", "com.apple.TV", "org.videolan.vlc", "com.colliderli.iina",
    "io.mpv", "com.firecore.infuse", "com.movist.MovistPro",
  ])

  /// 前台是这个 App 时快进快退开不开
  static func seeks(_ bundleID: String?) -> Bool { bundleID.map(seekApps.contains) ?? false }

  /// 一条媒体键的系统定义事件（他的 sendMediaKey，原样）：data1 高 16 位是键、0xA00 按下 / 0xB00 抬起；修饰键那一栏照他的
  /// 也带上这两位，细调再加 ⇧⌥。单测拿它核对 MediaKeys 认得出、该接的接、该放的放
  static func mediaKey(_ key: MediaKeys.Key, down: Bool, fine: Bool) -> CGEvent? {
    let state = down ? 0x0A00 : 0x0B00
    let modifiers: NSEvent.ModifierFlags = fine ? [.shift, .option] : []
    return NSEvent.otherEvent(
      with: .systemDefined, location: .zero,
      modifierFlags: NSEvent.ModifierFlags(rawValue: UInt(state)).union(modifiers), timestamp: 0,
      windowNumber: 0, context: nil, subtype: 8, data1: key.rawValue << 16 | state, data2: -1)?
      .cgEvent
  }
}

/// 滑过一步时的触感（他的 HapticStyle）；原始值写进偏好，别改
nonisolated enum EdgeHaptics: String, CaseIterable, Sendable {
  case off, light, layered, strong

  var title: LocalizedStringResource {
    switch self {
    case .off: "关"
    case .light: "轻柔"
    case .layered: "层次"
    case .strong: "强劲"
    }
  }
}

/// 一条边的设置（他的 SlideBinding），从偏好读
struct EdgeSlide: Equatable {
  /// 每步距离能调的范围（归一化，按这条边的长度；他的 0.01…0.2）
  static let stepRange = 0.01...0.2
  /// 切换 App 的面板一排最多摆几个（他的「切换栏宽度」默认 9、只要大于 0；这里夹到 20：再多屏幕也摆不下，AppSwitcher 另按屏宽少摆）
  static let defaultSlots = 9
  static let slotRange = 1...20

  var effect: EdgeEffect
  /// 每步多远（已经按动作的默认补好、夹进范围）
  var step: Double
  var haptics: EdgeHaptics
  var fineAdjust: Bool
  /// 切换 App 一排最多几个（别的动作不看）
  var slots: Int

  init(
    effect: EdgeEffect = .off, step: Double? = nil, haptics: EdgeHaptics = .layered,
    fineAdjust: Bool = false, slots: Int = defaultSlots
  ) {
    self.effect = effect
    self.step = step ?? effect.defaultStep
    self.haptics = haptics
    self.fineAdjust = fineAdjust
    self.slots = slots
  }

  init(_ edge: FingerGesture.Edge, in defaults: UserDefaults) {
    let effect = EdgeEffect(rawValue: defaults.string(forKey: edge.effectKey) ?? "") ?? .off
    self.init(
      effect: effect,
      step: Self.step(stored: defaults.double(forKey: edge.stepKey), effect: effect),
      // 设置 › 通用「触控板触感」关着：每条边都不震（2026-12-30）；没注册默认值的域（单测）算开着
      haptics: defaults.object(forKey: Prefs.haptics) as? Bool == false
        ? .off : EdgeHaptics(rawValue: defaults.string(forKey: edge.hapticsKey) ?? "") ?? .layered,
      fineAdjust: defaults.bool(forKey: edge.fineKey),
      slots: Self.slots(stored: defaults.integer(forKey: edge.slotsKey)))
  }

  /// 存着的一排几个：不是正数（类型不对读成 0）的用默认，多了夹到上限
  static func slots(stored: Int) -> Int {
    stored > 0 ? min(stored, slotRange.upperBound) : defaultSlots
  }

  /// 存着的每步距离：0（没调过）、不是有限数的用动作的默认；别的夹进范围（他是超出范围就整份设置作废，这里只夹这一项）
  static func step(stored: Double, effect: EdgeEffect) -> Double {
    guard stored.isFinite, stored > 0 else { return effect.defaultStep }
    return min(max(stored, stepRange.lowerBound), stepRange.upperBound)
  }

  /// 四条边的设置
  static func all(in defaults: UserDefaults) -> [FingerGesture.Edge: EdgeSlide] {
    Dictionary(
      uniqueKeysWithValues: FingerGesture.Edge.allCases.map { ($0, EdgeSlide($0, in: defaults)) })
  }

  /// 设了动作的边和每步多远（识别器开滑动看它）；一条都没有是空的
  static func steps(_ slides: [FingerGesture.Edge: EdgeSlide]) -> [FingerGesture.Edge: Double] {
    slides.filter { $0.value.effect != .off }.mapValues(\.step)
  }

  /// 有没有哪条边设了动作（插件要不要「辅助功能」授权，Plugin.swift）
  static func anyOn(in defaults: UserDefaults) -> Bool {
    FingerGesture.Edge.allCases.contains {
      (EdgeEffect(rawValue: defaults.string(forKey: $0.effectKey) ?? "") ?? .off) != .off
    }
  }

  /// 注册的默认值（Prefs.defaults 并进去）：全关、每步 0 = 跟着动作、触感层次、细调关、一排 9 个
  static var defaults: [String: Any] {
    Dictionary(
      uniqueKeysWithValues: FingerGesture.Edge.allCases.flatMap { edge -> [(String, Any)] in
        [
          (edge.effectKey, EdgeEffect.off.rawValue), (edge.stepKey, 0.0),
          (edge.hapticsKey, EdgeHaptics.layered.rawValue), (edge.fineKey, false),
          (edge.slotsKey, defaultSlots),
        ]
      })
  }
}

extension FingerGesture.Edge {
  /// 偏好键：「trackpadEdgeLeft」（做什么）、「…Step」「…Haptics」「…Fine」「…Slots」（Prefs.trackpadEdge）
  nonisolated var effectKey: String {
    Prefs.trackpadEdge + rawValue.prefix(1).uppercased() + rawValue.dropFirst()
  }
  nonisolated var stepKey: String { effectKey + "Step" }
  nonisolated var hapticsKey: String { effectKey + "Haptics" }
  nonisolated var fineKey: String { effectKey + "Fine" }
  nonisolated var slotsKey: String { effectKey + "Slots" }

  var title: LocalizedStringResource {
    switch self {
    case .left: "左边"
    case .right: "右边"
    case .top: "上边"
    case .bottom: "下边"
    }
  }
}

/// 滑过一步时打不打触感、打哪一种（他的 HapticCadence，照搬）：两下之间至少隔 35 ms（强劲 54 ms）；「层次」每四步（或者要强调的
/// 那一步：切换 App 的每一步）重一下；帧派回来已经晚过 55 ms 的只调设置、不打触感（触感只跟着手指现在的位置）。纯的，时间从外面给
nonisolated struct HapticCadence {
  enum Pulse: Equatable, Sendable { case tick, accent, strong }

  private var lastPulse = -Double.infinity
  private var detents = 0
  private var accentDue = false

  /// 走了 count 步：sampledAt 是那一帧到的时刻、now 是现在（开机以来的秒数）
  mutating func step(
    _ style: EdgeHaptics, count: Int, emphasis: Bool, sampledAt: Double, now: Double
  ) -> Pulse? {
    guard style != .off else { return nil }
    let interval = style == .strong ? 0.054 : 0.035
    detents += count
    if detents >= 4 || emphasis {
      accentDue = true
      detents %= 4
    }
    guard now - sampledAt <= 0.055, now - lastPulse >= interval else { return nil }
    lastPulse = now
    defer { accentDue = false }
    switch style {
    case .light: return .tick
    case .layered: return accentDue ? .accent : .tick
    case .strong: return .strong
    case .off: return nil
    }
  }

  /// 一段滑动停了：攒着的步数清零
  mutating func endStroke() {
    detents = 0
    accentDue = false
  }
}

extension HapticCadence.Pulse {
  /// 在这个触控板上打一下（主线程）：轻的、重的是系统的触感；强劲是触控板自己的执行器（Touchpad.actuate），打不了退回系统重的那种
  func play(on device: UInt) {
    let performer = NSHapticFeedbackManager.defaultPerformer
    switch self {
    case .tick: performer.perform(.alignment, performanceTime: .now)
    case .accent: performer.perform(.levelChange, performanceTime: .now)
    case .strong:
      if !Touchpad.shared.actuate(device: device) {
        performer.perform(.levelChange, performanceTime: .now)
      }
    }
  }
}
