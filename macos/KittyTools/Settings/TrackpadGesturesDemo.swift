// 设置 › 触控板手势的演示（2026-12-09 拍板页 https://claude.ai/artifact/XLCHCdxqGgpdwTLaQzbaGZ「全部按推荐」，PLAN §10「触控板手势」）：
// 钉在页头下面一块 120 高的舞台（同刘海岛页的悬停预览，系统设置 › 触控板的左右两半）：左边缩小的触控板 + 手指圆点演怎么做，
// 下面一行「四指轻点 → 剪贴板历史」，右边一小块屏幕演会做什么。指针停在哪一行演哪一行（离开 0.3 s 回到静止帧），
// 改了一行的动作当场按新的演一遍；平时是「四指轻点」（新装唯一设了的）的静止帧。
// 照识别用的同一组数演（FingerGesture）：轻点碰 0.15 s 就抬、双击两下隔 0.17 s（上限 0.29）、长按的环走满 0.55 s，
// 角落先亮出最角上那一块。手指中性灰，起作用的那一下（点下去、环走满）换成强调色、外扩一圈。
// 结果按种类画：Kitty 的功能、启动器命令是一块小面板（它的色块）、发快捷键是键帽、系统动作是系统的样子；没设的屏幕不动，
// 屏幕上的指针一直不动（手势不挪指针）。
// 规矩同 SettingsPreview：只在设置窗在前面、这一页开着时演（.task 跟着，离开就取消，不另起定时器）；减弱动态效果时每种手势
// 一张静止图，停在行上直接换图；读屏整块藏起来；舞台里的一切是摆出来的——不读触控板、不发键、不写偏好。

import SwiftUI

/// 这一页停着、刚改了的是哪一行：进来马上换，出去 0.3 s 后才回到静止帧（行和行之间滑过不闪）
@Observable final class GestureDemoFocus {
  /// 改了一行的动作：不停在那一行上时也演一遍（token 每次 +1，同一行连改两次也重演）
  struct Request: Hashable {
    let gesture: TrackpadGesture
    let token: Int
  }

  private(set) var hovered: TrackpadGesture?
  private(set) var request: Request?
  @ObservationIgnored private var leaving: Task<Void, Never>?
  @ObservationIgnored private var tokens = 0

  func enter(_ gesture: TrackpadGesture) {
    leaving?.cancel()
    if hovered != gesture { hovered = gesture }
  }

  func leave(_ gesture: TrackpadGesture) {
    leaving?.cancel()
    leaving = Task { [weak self] in
      try? await Task.sleep(for: .milliseconds(300))
      guard !Task.isCancelled, let self, self.hovered == gesture else { return }
      self.hovered = nil
    }
  }

  func play(_ gesture: TrackpadGesture) {
    // 停在这一行上改的：舞台本来就在演它（换了动作从头演），不用再排一遍
    guard hovered != gesture else { return }
    tokens += 1
    request = Request(gesture: gesture, token: tokens)
  }

  /// 演完那一遍（换了新的就不管）
  func finished(_ token: Int) {
    if request?.token == token { request = nil }
  }
}

extension View {
  /// 这一行有演示：指针停上去时舞台演它
  func gestureDemo(_ gesture: TrackpadGesture) -> some View {
    modifier(GestureDemoHover(gesture: gesture))
  }
}

private struct GestureDemoHover: ViewModifier {
  let gesture: TrackpadGesture
  @Environment(GestureDemoFocus.self) private var focus: GestureDemoFocus?

  func body(content: Content) -> some View {
    content
      .onHover { inside in
        if inside { focus?.enter(gesture) } else { focus?.leave(gesture) }
      }
      .onDisappear { focus?.leave(gesture) }
  }
}

/// 舞台上此刻的样子：演的时候一步一步改它，静止帧和截图自检直接摆
struct GestureDemoFrame: Equatable {
  enum Fingers { case away, hovering, down, lifted }

  var fingers = Fingers.away
  /// 起作用的那一下：手指换成强调色
  var hot = false
  /// 第几下点下去：每 +1 外扩一圈（演的时候；只增不减，换成新的一圈）
  var taps = 0
  var rippling = false
  /// 画死的几圈（0…1 散开了多少）：静止帧、截图自检
  var rings: [Double] = []
  /// 长按的环走了多少（nil = 不画）
  var ring: Double?
  /// 角落亮出最角上那一块
  var zone = false
  var result = false

  /// 减弱动态效果时、没停在行上时的那一张：手指按着，轻点一圈、双击两圈、长按满环，结果在屏幕上
  static func still(_ kind: TrackpadGesture.Kind) -> Self {
    var frame = Self(fingers: .down, hot: true, zone: true, result: true)
    switch kind {
    case .tap: frame.rings = [0.45]
    case .doubleTap: frame.rings = [0.3, 0.72]
    case .hold: frame.ring = 1
    }
    return frame
  }
}

/// 舞台：左边触控板 + 一行字，右边一小块屏幕
struct TrackpadGesturesDemo: View {
  /// 截图自检：摆一种手势的某一步（不演）
  let staged: (gesture: TrackpadGesture, frame: GestureDemoFrame)?
  @Environment(GestureDemoFocus.self) private var focus: GestureDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  /// 设置窗关了（只是收起来）、退到后台时不演
  @Environment(\.appearsActive) private var appearsActive
  @Environment(\.colorScheme) private var colorScheme
  @AppStorage(Prefs.trackpadGestureBindings) private var text = TrackpadGestureBindings.defaultText
  /// 正在画的那一种和它这一步
  @State private var shown: TrackpadGesture
  @State private var frame: GestureDemoFrame

  init(staged: (gesture: TrackpadGesture, frame: GestureDemoFrame)? = nil) {
    self.staged = staged
    _shown = State(initialValue: staged?.gesture ?? Self.rest)
    _frame = State(initialValue: staged?.frame ?? .still(Self.rest.kind))
  }

  static let height: CGFloat = 120
  /// 没停在行上时画它：新装唯一设了的
  static let rest = TrackpadGesture(fingers: 4, kind: .tap)
  /// 缩小的触控板（比例同 MacBook 的，约 1.6 : 1）
  static let pad = CGSize(width: 140, height: 88)

  /// 该画哪一种：停着的行、刚改了的行，都没有就是 rest
  private var subject: TrackpadGesture {
    staged?.gesture ?? focus?.hovered ?? focus?.request?.gesture ?? Self.rest
  }

  /// 换了哪一行、换了动作、能不能演变了，都从头来
  private struct Play: Hashable {
    let gesture: TrackpadGesture
    let token: Int?
    let bindings: String
    let animates: Bool
  }

  private var play: Play {
    Play(
      gesture: subject, token: focus?.hovered == nil ? focus?.request?.token : nil, bindings: text,
      animates: staged == nil && !reduceMotion && appearsActive
        && (focus?.hovered != nil || focus?.request != nil))
  }

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    let target = TrackpadGestureBindings(text: text)[shown]
    HStack(spacing: 0) {
      VStack(spacing: 6) {
        trackpad
        caption(target)
      }
      .frame(width: 220)
      desk(target)
        .clipShape(RoundedRectangle(cornerRadius: 7, style: .continuous))
        .padding([.vertical, .trailing], 8)
    }
    .frame(maxWidth: .infinity)
    .frame(height: Self.height)
    .background(Color(nsColor: .controlBackgroundColor))
    .clipShape(shape)
    .overlay(shape.hairlineBorder())
    .allowsHitTesting(false)
    .accessibilityHidden(true)
    .task(id: play) { await run() }
  }

  // MARK: 触控板

  private var trackpad: some View {
    let size = Self.pad
    let shape = RoundedRectangle(cornerRadius: 9, style: .continuous)
    return ZStack(alignment: .topLeading) {
      shape.fill(Color.primary.opacity(colorScheme == .dark ? 0.05 : 0.025))
      if case .corner(let corner) = shown.source {
        let zone = CGSize(width: 18, height: 15)
        Rectangle().fill(Style.brand.opacity(0.16))
          .frame(width: zone.width, height: zone.height)
          .offset(
            x: corner == .topLeft || corner == .bottomLeft ? 0 : size.width - zone.width,
            y: corner == .topLeft || corner == .topRight ? 0 : size.height - zone.height
          )
          .opacity(frame.zone ? 1 : 0)
          .animation(Style.Curve.fadeIn, value: frame.zone)
      }
      ForEach(Array(Self.points(shown).enumerated()), id: \.offset) { _, point in
        finger.position(x: point.x * size.width, y: point.y * size.height)
      }
    }
    .frame(width: size.width, height: size.height)
    .clipShape(shape)
    .overlay(shape.strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 1.5))
  }

  /// 一根手指：圆点，外面画死的几圈 / 散开的一圈 / 长按的环
  private var finger: some View {
    let diameter: CGFloat = 11
    let (opacity, scale): (Double, CGFloat) =
      switch frame.fingers {
      case .away: (0, 1.15)
      case .hovering: (0.35, 1.15)
      case .down: (1, 1)
      case .lifted: (0, 1.08)
      }
    return ZStack {
      ForEach(Array(frame.rings.enumerated()), id: \.offset) { _, spread in
        Ripple(diameter: diameter, progress: spread)
      }
      if frame.rippling, frame.taps > 0 {
        Ripple(diameter: diameter, progress: nil).id(frame.taps)
      }
      // 环一直在（悬着时看不见），按下去才从 0 走起：落下那一刻才插进来的话没有起点
      if let ring = frame.ring {
        let size = diameter + 7
        ZStack {
          Circle().stroke(Color(nsColor: .tertiaryLabelColor), lineWidth: 1.6)
          Circle().trim(from: 0, to: ring)
            .stroke(Style.brand, style: StrokeStyle(lineWidth: 1.6, lineCap: .round))
            .rotationEffect(.degrees(-90))
            .animation(Style.Curve.holdRing, value: ring)
        }
        .frame(width: size, height: size)
        .opacity(frame.fingers == .down ? 1 : 0)
      }
      Circle()
        .fill(frame.hot ? Style.brand : Self.dotFill)
        .overlay(Circle().strokeBorder(frame.hot ? .white : Self.dotLine, lineWidth: 1))
        .animation(Style.Curve.fadeIn, value: frame.hot)
        .frame(width: diameter, height: diameter)
        .scaleEffect(scale)
        .opacity(opacity)
    }
    // 落下弹一下，悬着、抬起平平地淡
    .animation(
      frame.fingers == .down ? Style.Motion.pop.curve : Style.Motion.settle.curve,
      value: frame.fingers)
  }

  private static let dotFill = Style.dynamic(
    light: NSColor(red: 0.83, green: 0.84, blue: 0.86, alpha: 1),
    dark: NSColor(red: 0.55, green: 0.56, blue: 0.60, alpha: 1))
  private static let dotLine = Style.dynamic(
    light: NSColor(red: 0.55, green: 0.57, blue: 0.61, alpha: 1),
    dark: NSColor(red: 0.77, green: 0.78, blue: 0.81, alpha: 1))

  /// 手指落在哪（归一化，y 往下）：三到五指排成一道弧（五指的拇指在左下），角落那一根在最角上
  static func points(_ gesture: TrackpadGesture) -> [CGPoint] {
    switch gesture.source {
    case .fingers(3): [.init(x: 0.36, y: 0.48), .init(x: 0.5, y: 0.4), .init(x: 0.64, y: 0.48)]
    case .fingers(4):
      [
        .init(x: 0.29, y: 0.52), .init(x: 0.43, y: 0.42), .init(x: 0.57, y: 0.42),
        .init(x: 0.71, y: 0.52),
      ]
    case .fingers:
      [
        .init(x: 0.31, y: 0.47), .init(x: 0.45, y: 0.38), .init(x: 0.59, y: 0.38),
        .init(x: 0.73, y: 0.47), .init(x: 0.2, y: 0.77),
      ]
    case .corner(let corner):
      [
        CGPoint(
          x: corner == .topLeft || corner == .bottomLeft ? 0.08 : 0.92,
          y: corner == .topLeft || corner == .topRight ? 0.12 : 0.88)
      ]
    }
  }

  /// 「四指轻点 → 剪贴板历史」；没设的灰字「四指轻点 · 还没设」
  private func caption(_ target: TrackpadGestureTarget?) -> some View {
    let title = String(localized: shown.fullTitle)
    return Group {
      if let name = target.flatMap(Self.resultName) {
        Text("\(title) → \(name)").foregroundStyle(.primary)
      } else {
        Text("\(title) · 还没设").foregroundStyle(.secondary)
      }
    }
    .font(.caption)
    .lineLimit(1)
    .truncationMode(.middle)
  }

  /// 行尾那一句：发快捷键写键（还没录的算没设）
  private static func resultName(_ target: TrackpadGestureTarget) -> String? {
    if case .keys(let key) = target { return key?.display }
    return TrackpadGesturesTab.name(of: target)
  }

  // MARK: 小屏幕

  private func desk(_ target: TrackpadGestureTarget?) -> some View {
    ZStack(alignment: .topLeading) {
      LinearGradient(
        colors: AppearanceThumbnail.wallpaper(dark: colorScheme == .dark), startPoint: .top,
        endPoint: .bottom)
      Color(white: colorScheme == .dark ? 0 : 1, opacity: 0.35).frame(height: 7)
      // 一扇摆着的窗口（调度中心铺开时它也是铺开的那几扇之一）
      ThumbnailBlock(radius: 4).frame(width: 150, height: 58).offset(x: 16, y: 18)
        .opacity(frame.result && target == .system(.missionControl) ? 0 : 1)
        .animation(Style.Motion.settle.curve, value: frame.result)
      GeometryReader { proxy in
        let size = proxy.size
        result(target)
          .scaleEffect(frame.result ? 1 : 0.9)
          .opacity(frame.result ? 1 : 0)
          .animation(
            frame.result ? Style.Motion.pop.curve : Style.Motion.retract.curve, value: frame.result
          )
          .position(x: size.width / 2 + 16, y: size.height / 2 + 6)
        // 指针一直不动：手势不挪指针
        Image(systemName: "cursorarrow")
          .font(.system(size: 11))
          .foregroundStyle(.black)
          .shadow(color: .white, radius: 0.5)
          .position(x: size.width * 0.82, y: size.height * 0.8)
      }
    }
  }

  /// 会做什么：Kitty 的功能、启动器命令一块小面板，发快捷键键帽，系统动作系统的样子；没设什么都不画
  @ViewBuilder private func result(_ target: TrackpadGestureTarget?) -> some View {
    switch target {
    case .action(let action)?: panel(symbol: action.symbol, color: action.color)
    case .command?: panel(symbol: HotKeyAction.launcher.symbol, color: HotKeyAction.launcher.color)
    case .keys(let key?)?:
      // 同系统音量那种深色小方块，键帽照深色画（浅色外观里也一样）
      KeyCombo(key.display)
        .environment(\.colorScheme, .dark)
        .padding(9)
        .background(Self.hud, in: RoundedRectangle(cornerRadius: 10, style: .continuous))
    case .system(.missionControl)?:
      // 调度中心：几扇窗口缩小铺开
      HStack(spacing: 10) {
        ThumbnailBlock(radius: 3).frame(width: 52, height: 32)
        ThumbnailBlock(radius: 3).frame(width: 52, height: 32)
        ThumbnailBlock(radius: 3).frame(width: 52, height: 32)
      }
    case .system(let action)?:
      Image(systemName: Self.symbol(of: action))
        .font(.system(size: 20, weight: .medium))
        .foregroundStyle(.white)
        .frame(width: 46, height: 46)
        .background(Self.hud, in: RoundedRectangle(cornerRadius: 10, style: .continuous))
    default: EmptyView()
    }
  }

  private static let hud = Color.black.opacity(0.72)

  /// 一块小面板：搜索框、它的色块、两行字（ThumbnailBlock 深色外观里也是浅的，线照浅底画）
  private func panel(symbol: String, color: Color) -> some View {
    let line = Color.black.opacity(0.14)
    return VStack(alignment: .leading, spacing: 7) {
      Capsule().fill(Color.black.opacity(0.06)).frame(height: 9)
      HStack(spacing: 7) {
        KindTile(symbol: symbol, color: color, size: 20)
        VStack(alignment: .leading, spacing: 4) {
          Capsule().fill(line).frame(width: 54, height: 4)
          Capsule().fill(line).frame(width: 38, height: 4)
        }
      }
    }
    .padding(8)
    .frame(width: 124, alignment: .leading)
    .background(ThumbnailBlock(radius: 7))
  }

  private static func symbol(of action: TrackpadSystemAction) -> String {
    switch action {
    case .mute: "speaker.slash.fill"
    case .captureSelection: "rectangle.dashed"
    case .captureScreen: "display"
    case .captureToolbar: "camera.viewfinder"
    case .fullscreen: "arrow.up.left.and.arrow.down.right"
    case .missionControl: "rectangle.3.group"
    }
  }

  // MARK: 演

  /// 停着一行就一轮一轮地演，刚改了的那一行演一遍；都不是（或减弱动态效果、截图自检、设置窗不在前面）就摆静止帧。
  /// 曲线挂在各部件上（.animation(_:value:)）：同一刻改几样时各按各的走，这里只改值
  private func run() async {
    let play = play
    shown = play.gesture
    guard play.animates else {
      place(staged?.frame ?? .still(play.gesture.kind))
      return
    }
    repeat {
      await cycle(play.gesture)
    } while !Task.isCancelled && play.token == nil
    if let token = play.token, !Task.isCancelled { focus?.finished(token) }
  }

  /// 一下子摆好（不动画）：静止帧、每一轮开头
  private func place(_ next: GestureDemoFrame) {
    var instant = Transaction()
    instant.disablesAnimations = true
    withTransaction(instant) { frame = next }
  }

  /// 一轮（约 3.5 s）：手指悬着 → 点 / 双击 / 按住 → 抬起，屏幕上出结果、停一会儿收掉
  private func cycle(_ gesture: TrackpadGesture) async {
    place(GestureDemoFrame(taps: frame.taps, ring: gesture.kind == .hold ? 0 : nil))
    frame.zone = true
    frame.fingers = .hovering
    guard await pause(400) else { return }
    switch gesture.kind {
    case .tap:
      guard await tap() else { return }
    case .doubleTap:
      guard await tap(), await pause(170), await tap() else { return }
    case .hold:
      frame.fingers = .down
      frame.ring = 1
      guard await pause(Int(FingerGesture.holdDuration * 1000)) else { return }
      // 长按在手指还按着时就做了
      fire()
      frame.result = true
      guard await pause(500) else { return }
    }
    frame.fingers = .lifted
    frame.hot = false
    frame.result = true
    guard await pause(1800) else { return }
    frame.result = false
    frame.zone = false
    _ = await pause(600)
  }

  /// 点一下：落下（变强调色、外扩一圈）、0.15 s 后抬起回到悬着
  private func tap() async -> Bool {
    frame.fingers = .down
    fire()
    guard await pause(150) else { return false }
    frame.fingers = .hovering
    frame.hot = false
    return true
  }

  /// 起作用的那一下
  private func fire() {
    frame.hot = true
    frame.rippling = true
    frame.taps += 1
  }

  /// 停一会儿；被取消了（离开这一行、换了设置）返回 false，别再动 frame（不然可能盖掉新任务摆好的）
  private func pause(_ milliseconds: Int) async -> Bool {
    try? await Task.sleep(for: .milliseconds(milliseconds))
    return !Task.isCancelled
  }
}

/// 外扩的一圈：progress 给了就画死在那儿，nil 就出现时从 0 散到 1
private struct Ripple: View {
  let diameter: CGFloat
  let progress: Double?
  @State private var spread = 0.0

  var body: some View {
    let spread = progress ?? self.spread
    Circle()
      .strokeBorder(Style.brand, lineWidth: 1.4)
      .frame(width: diameter, height: diameter)
      .scaleEffect(1 + 1.3 * spread)
      .opacity((1 - spread) * 0.85)
      .onAppear {
        if progress == nil { withAnimation(Style.Curve.tapRipple) { self.spread = 1 } }
      }
  }
}
