// 设置 › 触控板手势的演示（2026-12-09 拍板页 https://claude.ai/artifact/XLCHCdxqGgpdwTLaQzbaGZ「全部按推荐」，PLAN §10「触控板手势」）：
// 钉在页头下面一块 120 高的舞台（同刘海岛页的悬停预览，系统设置 › 触控板的左右两半）：左边缩小的触控板 + 手指圆点演怎么做，
// 下面一行「四指轻点 → 剪贴板历史」，右边一小块屏幕演会做什么。打开这一页先自动演一轮（四指轻点、三指双击、五指长按、
// 左上角轻点、左边滑动，15–19 s），演完停在「四指轻点」（新装唯一设了的）的静止帧，右下角「演示一遍」再看；指针停在哪一行
// 演哪一行（离开 0.3 s 回到静止帧），改了一行的动作当场按新的演一遍。介绍页（还没添加）放同一块，照一组例子一直轮着演。
// 照识别用的同一组数演（FingerGesture）：轻点碰 0.15 s 就抬、双击两下隔 0.17 s（上限 0.29）、长按的环走满 0.55 s，
// 角落先亮出最角上那一块，边缘先亮出那一条、手指顺着滑、每滑过一步边上亮一格刻度。手指中性灰，起作用的那一下
// （点下去、环走满）换成强调色、外扩一圈。结果按种类画：Kitty 的功能、启动器命令是一块小面板（它的色块）、发快捷键是键帽、
// 系统动作是系统的样子；边缘的亮度 / 音量在顶上涨、切换 App 一排图标里选中的往后走、快进快退进度往前走；没设的屏幕不动；
// 屏幕上的指针一直不动（手势不挪指针，边缘滑着时真的钉住）。
// 规矩同 SettingsPreview：只在设置窗在前面、这一页开着时演（.task 跟着，离开就取消，不另起定时器）；减弱动态效果时每种手势
// 一张静止图（轻点一圈、双击两圈、长按满环、滑动带箭头的轨迹），停在行上直接换图；读屏整块藏起来，行上另有「怎么做」的提示
// （hint）；舞台里的一切是摆出来的——不读触控板、不发键、不写偏好。

import SwiftUI

/// 演哪一种：手指和角落那 17 种，或者一条边的滑动
enum GestureDemoScene: Hashable {
  case gesture(TrackpadGesture)
  case edge(FingerGesture.Edge)

  /// 打开这一页先演的一轮：三类手指各一种、一个角、一条边
  static let tour: [Self] = [
    .gesture(TrackpadGesture(fingers: 4, kind: .tap)),
    .gesture(TrackpadGesture(fingers: 3, kind: .doubleTap)),
    .gesture(TrackpadGesture(fingers: 5, kind: .hold)),
    .gesture(TrackpadGesture(corner: .topLeft, kind: .tap)),
    .edge(.left),
  ]
  /// 平时那一张：新装唯一设了的四指轻点
  static let rest = tour[0]

  /// 读屏的提示：这一行的手势怎么做（舞台不进读屏）
  var hint: String {
    switch self {
    case .gesture(let gesture):
      switch gesture.source {
      case .fingers(let count):
        let fingers =
          switch count {
          case 3: String(localized: "三根手指")
          case 4: String(localized: "四根手指")
          default: String(localized: "五根手指")
          }
        return switch gesture.kind {
        case .tap: String(localized: "\(fingers)同时在触控板上轻点一下")
        case .doubleTap: String(localized: "\(fingers)同时在触控板上快速轻点两下")
        case .hold: String(localized: "\(fingers)同时按在触控板上不动，约半秒")
        }
      case .corner(let corner):
        let place =
          switch corner {
          case .topLeft:
            String(localized: "gestureHint.topLeft", defaultValue: "左上角", comment: "读屏提示里：触控板的左上角")
          case .topRight:
            String(localized: "gestureHint.topRight", defaultValue: "右上角", comment: "读屏提示里：触控板的右上角")
          case .bottomLeft:
            String(
              localized: "gestureHint.bottomLeft", defaultValue: "左下角", comment: "读屏提示里：触控板的左下角")
          case .bottomRight:
            String(
              localized: "gestureHint.bottomRight", defaultValue: "右下角", comment: "读屏提示里：触控板的右下角")
          }
        return gesture.kind == .doubleTap
          ? String(localized: "一根手指在触控板\(place)的最边上快速轻点两下")
          : String(localized: "一根手指在触控板\(place)的最边上轻点一下")
      }
    case .edge(.left): return String(localized: "一根手指落在触控板的左边上，顺着这条边上下滑")
    case .edge(.right): return String(localized: "一根手指落在触控板的右边上，顺着这条边上下滑")
    case .edge(.top): return String(localized: "一根手指落在触控板的上边上，顺着这条边左右滑")
    case .edge(.bottom): return String(localized: "一根手指落在触控板的下边上，顺着这条边左右滑")
    }
  }
}

/// 这一页停着、刚改了的是哪一行，和打开时那一轮：进来马上换，出去 0.3 s 后才回到静止帧（行和行之间滑过不闪）
@Observable final class GestureDemoFocus {
  /// 演一遍这几种（改了一行的动作、打开这一页、点「演示一遍」）；loops = 一直轮着（介绍页）。token 每次 +1，同一个再要也重演
  struct Request: Hashable {
    let scenes: [GestureDemoScene]
    let loops: Bool
    let token: Int
  }

  private(set) var hovered: GestureDemoScene?
  private(set) var request: Request?
  @ObservationIgnored private var leaving: Task<Void, Never>?
  @ObservationIgnored private var tokens = 0

  func enter(_ scene: GestureDemoScene) {
    leaving?.cancel()
    if hovered != scene { hovered = scene }
    // 自己去停一行了：打开时那一轮不用再演完
    if request?.loops == false { request = nil }
  }

  func leave(_ scene: GestureDemoScene) {
    leaving?.cancel()
    leaving = Task { [weak self] in
      try? await Task.sleep(for: .milliseconds(300))
      guard !Task.isCancelled, let self, self.hovered == scene else { return }
      self.hovered = nil
    }
  }

  /// 改了一行的动作：不停在那一行上时也演一遍（停在上面改的，舞台本来就在演它、换了动作从头演）
  func play(_ scene: GestureDemoScene) {
    guard hovered != scene else { return }
    ask([scene], loops: false)
  }

  /// 把那一轮演一遍（loops：一直轮着）
  func tour(loops: Bool = false) { ask(GestureDemoScene.tour, loops: loops) }

  private func ask(_ scenes: [GestureDemoScene], loops: Bool) {
    tokens += 1
    request = Request(scenes: scenes, loops: loops, token: tokens)
  }

  /// 演完那一遍（换了新的就不管）
  func finished(_ token: Int) {
    if request?.token == token { request = nil }
  }
}

extension View {
  /// 这一行有演示：指针停上去时舞台演它
  func gestureDemo(_ scene: GestureDemoScene) -> some View {
    modifier(GestureDemoHover(scene: scene))
  }
}

private struct GestureDemoHover: ViewModifier {
  let scene: GestureDemoScene
  @Environment(GestureDemoFocus.self) private var focus: GestureDemoFocus?

  func body(content: Content) -> some View {
    content
      .onHover { inside in
        if inside { focus?.enter(scene) } else { focus?.leave(scene) }
      }
      .onDisappear { focus?.leave(scene) }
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
  /// 角落亮出最角上那一块、边缘亮出那一条
  var zone = false
  /// 边缘：手指顺着边滑了多远（0…1）、滑过了几步（亮几格刻度）、终点画不画箭头（静止帧）
  var slide = 0.0
  var steps = 0
  var arrow = false
  var result = false

  /// 一条边滑多少步（刻度几格）
  static let edgeSteps = 5

  /// 减弱动态效果时、没停在行上时的那一张：手指按着，轻点一圈、双击两圈、长按满环、滑动带箭头的轨迹，结果在屏幕上
  static func still(_ scene: GestureDemoScene) -> Self {
    guard case .gesture(let gesture) = scene else {
      return Self(fingers: .down, zone: true, slide: 1, steps: edgeSteps, arrow: true, result: true)
    }
    var frame = Self(fingers: .down, hot: true, zone: true, result: true)
    switch gesture.kind {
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
  let staged: (scene: GestureDemoScene, frame: GestureDemoFrame)?
  /// 介绍页：还没添加，照 sampleBindings、左边亮度这组例子演，不读偏好
  let sample: Bool
  @Environment(GestureDemoFocus.self) private var focus: GestureDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  /// 设置窗关了（只是收起来）、退到后台时不演
  @Environment(\.appearsActive) private var appearsActive
  @Environment(\.colorScheme) private var colorScheme
  @AppStorage(Prefs.trackpadGestureBindings) private var text = TrackpadGestureBindings.defaultText
  @AppStorage(FingerGesture.Edge.left.effectKey) private var leftEdge = EdgeEffect.off.rawValue
  @AppStorage(FingerGesture.Edge.right.effectKey) private var rightEdge = EdgeEffect.off.rawValue
  @AppStorage(FingerGesture.Edge.top.effectKey) private var topEdge = EdgeEffect.off.rawValue
  @AppStorage(FingerGesture.Edge.bottom.effectKey) private var bottomEdge = EdgeEffect.off.rawValue
  /// 正在画的那一种和它这一步
  @State private var shown: GestureDemoScene
  @State private var frame: GestureDemoFrame

  init(staged: (scene: GestureDemoScene, frame: GestureDemoFrame)? = nil, sample: Bool = false) {
    self.staged = staged
    self.sample = sample
    _shown = State(initialValue: staged?.scene ?? GestureDemoScene.rest)
    _frame = State(initialValue: staged?.frame ?? .still(GestureDemoScene.rest))
  }

  static let height: CGFloat = 120
  /// 缩小的触控板（比例同 MacBook 的，约 1.6 : 1）
  static let pad = CGSize(width: 140, height: 88)
  /// 介绍页的例子：新装就有的四指轻点，加上几种常用的（边缘另有左边亮度）
  static let sampleBindings =
    "4.tap=action:clipboard\n3.doubleTap=action:launcher\n5.hold=system:missionControl\n"
    + "topLeft.tap=action:screenshot"

  private var bindings: TrackpadGestureBindings {
    TrackpadGestureBindings(text: sample ? Self.sampleBindings : text)
  }

  /// 那条边设的什么（认不出的——更新版本加的——当关）
  private func effect(_ edge: FingerGesture.Edge) -> EdgeEffect {
    if sample { return edge == .left ? .brightness : .off }
    let stored =
      switch edge {
      case .left: leftEdge
      case .right: rightEdge
      case .top: topEdge
      case .bottom: bottomEdge
      }
    return EdgeEffect(rawValue: stored) ?? .off
  }

  /// 演哪几种、怎么演：停着的行一直演，要演的那一轮演完（或一直轮着），都没有就摆静止帧。任何一样变了都从头来
  private struct Play: Hashable {
    let scenes: [GestureDemoScene]
    let loops: Bool
    let token: Int?
    let values: [String]
    let animates: Bool
  }

  private var play: Play {
    let values =
      [sample ? Self.sampleBindings : text]
      + FingerGesture.Edge.allCases.map { effect($0).rawValue }
    let canAnimate = staged == nil && !reduceMotion && appearsActive
    if let staged {
      return Play(scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    if let hovered = focus?.hovered {
      return Play(scenes: [hovered], loops: true, token: nil, values: values, animates: canAnimate)
    }
    if let request = focus?.request {
      return Play(
        scenes: request.scenes, loops: request.loops, token: request.token, values: values,
        animates: canAnimate)
    }
    return Play(
      scenes: [GestureDemoScene.rest], loops: false, token: nil, values: values, animates: false)
  }

  /// 「演示一遍」：没在演、能演的时候才露出来（介绍页一直在轮，不放）
  private var showsReplay: Bool {
    !sample && staged == nil && !reduceMotion && focus != nil && focus?.hovered == nil
      && focus?.request == nil
  }

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    HStack(spacing: 0) {
      VStack(spacing: 6) {
        trackpad
        caption
      }
      .frame(width: 220)
      desk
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
    .overlay(alignment: .bottomTrailing) {
      if showsReplay {
        Button {
          focus?.tour()
        } label: {
          Label("演示一遍", systemImage: "play.fill")
            .font(.caption)
            .padding(.horizontal, 8)
            .padding(.vertical, 3)
            .background(.regularMaterial, in: Capsule())
        }
        .buttonStyle(.plain)
        .padding(14)
        // 演示本身不进读屏，「再演一遍」对读屏没有用
        .accessibilityHidden(true)
      }
    }
    .task(id: play) { await run() }
  }

  // MARK: 触控板

  private var trackpad: some View {
    let size = Self.pad
    let shape = RoundedRectangle(cornerRadius: 9, style: .continuous)
    return ZStack(alignment: .topLeading) {
      shape.fill(Color.primary.opacity(colorScheme == .dark ? 0.05 : 0.025))
      zone(size)
        .opacity(frame.zone ? 1 : 0)
        .animation(Style.Curve.fadeIn, value: frame.zone)
      if case .edge(let edge) = shown { slideMarks(edge, size: size) }
      ForEach(Array(Self.points(shown, slide: frame.slide).enumerated()), id: \.offset) {
        _, point in
        finger
          .position(x: point.x * size.width, y: point.y * size.height)
          .animation(Style.Curve.edgeSlide, value: frame.slide)
      }
    }
    .frame(width: size.width, height: size.height)
    .clipShape(shape)
    .overlay(shape.strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 1.5))
  }

  /// 认得到的那一块：角落最角上一小块、边缘顺着边一条（比真的范围画大一点，看得清）
  @ViewBuilder private func zone(_ size: CGSize) -> some View {
    let tint = Style.brand.opacity(0.16)
    switch shown {
    case .gesture(let gesture):
      if case .corner(let corner) = gesture.source {
        let zone = CGSize(width: 18, height: 15)
        tint.frame(width: zone.width, height: zone.height)
          .offset(
            x: corner == .topLeft || corner == .bottomLeft ? 0 : size.width - zone.width,
            y: corner == .topLeft || corner == .topRight ? 0 : size.height - zone.height)
      }
    case .edge(let edge):
      let across: CGFloat = 12
      switch edge {
      case .left: tint.frame(width: across, height: size.height)
      case .right: tint.frame(width: across, height: size.height).offset(x: size.width - across)
      case .top: tint.frame(width: size.width, height: across)
      case .bottom: tint.frame(width: size.width, height: across).offset(y: size.height - across)
      }
    }
  }

  /// 边缘：起点到手指的一道轨迹、沿边的几格刻度（滑过的亮成强调色）、静止帧终点的箭头
  private func slideMarks(_ edge: FingerGesture.Edge, size: CGSize) -> some View {
    let (start, end) = Self.ends(edge)
    let point = { (unit: CGPoint) in CGPoint(x: unit.x * size.width, y: unit.y * size.height) }
    let from = point(start)
    let to = point(end)
    let now = CGPoint(
      x: from.x + (to.x - from.x) * frame.slide, y: from.y + (to.y - from.y) * frame.slide)
    let vertical = edge == .left || edge == .right
    let width: CGFloat = 11
    return ZStack(alignment: .topLeading) {
      // 轨迹：一根和手指一样粗的淡条，从起点跟到手指
      Capsule()
        .fill(Self.dotFill.opacity(0.6))
        .frame(
          width: vertical ? width : abs(now.x - from.x) + width,
          height: vertical ? abs(now.y - from.y) + width : width
        )
        .position(x: (from.x + now.x) / 2, y: (from.y + now.y) / 2)
        .opacity(frame.fingers == .away || frame.fingers == .lifted ? 0 : 1)
        .animation(Style.Curve.edgeSlide, value: frame.slide)
        .animation(Style.Motion.settle.curve, value: frame.fingers)
      ForEach(1...GestureDemoFrame.edgeSteps, id: \.self) { step in
        let fraction = CGFloat(step) / CGFloat(GestureDemoFrame.edgeSteps)
        let at = CGPoint(
          x: from.x + (to.x - from.x) * fraction, y: from.y + (to.y - from.y) * fraction)
        Capsule()
          .fill(step <= frame.steps ? Style.brand : Color(nsColor: .tertiaryLabelColor))
          .frame(width: vertical ? 4 : 1.5, height: vertical ? 1.5 : 4)
          .position(
            x: vertical ? (edge == .left ? 2.5 : size.width - 2.5) : at.x,
            y: vertical ? at.y : (edge == .top ? 2.5 : size.height - 2.5)
          )
          .animation(Style.Curve.fadeIn, value: frame.steps)
      }
      if frame.arrow {
        Image(systemName: "arrowtriangle.up.fill")
          .font(.system(size: 7))
          .foregroundStyle(Style.brand)
          .rotationEffect(.degrees(vertical ? 0 : 90))
          .position(x: to.x + (vertical ? 0 : 11), y: to.y - (vertical ? 11 : 0))
      }
    }
    .frame(width: size.width, height: size.height)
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

  /// 手指落在哪（归一化，y 往下）：三到五指排成一道弧（五指的拇指在左下），角落那一根在最角上，边缘那一根顺着边走到 slide
  static func points(_ scene: GestureDemoScene, slide: Double = 0) -> [CGPoint] {
    switch scene {
    case .gesture(let gesture):
      return switch gesture.source {
      case .fingers(3): [CGPoint(x: 0.36, y: 0.48), .init(x: 0.5, y: 0.4), .init(x: 0.64, y: 0.48)]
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
    case .edge(let edge):
      let (start, end) = ends(edge)
      return [
        CGPoint(x: start.x + (end.x - start.x) * slide, y: start.y + (end.y - start.y) * slide)
      ]
    }
  }

  /// 边缘滑动的起点、终点：左右两条边往上滑，上下两条边往右滑（都是「加」的方向）
  static func ends(_ edge: FingerGesture.Edge) -> (CGPoint, CGPoint) {
    switch edge {
    case .left: (CGPoint(x: 0.06, y: 0.8), CGPoint(x: 0.06, y: 0.22))
    case .right: (CGPoint(x: 0.94, y: 0.8), CGPoint(x: 0.94, y: 0.22))
    case .top: (CGPoint(x: 0.22, y: 0.09), CGPoint(x: 0.78, y: 0.09))
    case .bottom: (CGPoint(x: 0.22, y: 0.91), CGPoint(x: 0.78, y: 0.91))
    }
  }

  /// 「四指轻点 → 剪贴板历史」「左边往上滑 → 亮度」；没设的灰字「四指轻点 · 还没设」「上边往右滑 · 关着」
  private var caption: some View {
    let (title, result): (String, String?) =
      switch shown {
      case .gesture(let gesture):
        (String(localized: gesture.fullTitle), bindings[gesture].flatMap(Self.resultName))
      case .edge(let edge):
        (Self.slideTitle(edge), effect(edge) == .off ? nil : String(localized: effect(edge).title))
      }
    return Group {
      if let result {
        Text("\(title) → \(result)").foregroundStyle(.primary)
      } else if case .edge = shown {
        Text("\(title) · 关着").foregroundStyle(.secondary)
      } else {
        Text("\(title) · 还没设").foregroundStyle(.secondary)
      }
    }
    .font(.caption)
    .lineLimit(1)
    .truncationMode(.middle)
  }

  private static func slideTitle(_ edge: FingerGesture.Edge) -> String {
    switch edge {
    case .left: String(localized: "左边往上滑")
    case .right: String(localized: "右边往上滑")
    case .top: String(localized: "上边往右滑")
    case .bottom: String(localized: "下边往右滑")
    }
  }

  /// 行尾那一句：发快捷键写键（还没录的算没设）
  private static func resultName(_ target: TrackpadGestureTarget) -> String? {
    if case .keys(let key) = target { return key?.display }
    return TrackpadGesturesTab.name(of: target)
  }

  // MARK: 小屏幕

  private var desk: some View {
    let missionControl: Bool =
      if case .gesture(let gesture) = shown { bindings[gesture] == .system(.missionControl) } else {
        false
      }
    return ZStack(alignment: .topLeading) {
      LinearGradient(
        colors: AppearanceThumbnail.wallpaper(dark: colorScheme == .dark), startPoint: .top,
        endPoint: .bottom)
      Color(white: colorScheme == .dark ? 0 : 1, opacity: 0.35).frame(height: 7)
      // 一扇摆着的窗口（调度中心铺开时它也是铺开的那几扇之一）
      ThumbnailBlock(radius: 4).frame(width: 150, height: 58).offset(x: 16, y: 18)
        .opacity(frame.result && missionControl ? 0 : 1)
        .animation(Style.Motion.settle.curve, value: frame.result)
      GeometryReader { proxy in
        let size = proxy.size
        Group {
          switch shown {
          case .gesture(let gesture):
            result(bindings[gesture])
              .position(x: size.width / 2 + 16, y: size.height / 2 + 6)
          case .edge(let edge):
            effectView(effect(edge), size: size)
          }
        }
        .scaleEffect(frame.result ? 1 : 0.9)
        .opacity(frame.result ? 1 : 0)
        .animation(
          frame.result ? Style.Motion.pop.curve : Style.Motion.retract.curve, value: frame.result)
        // 指针一直不动：手势不挪指针，边缘滑着时也钉在原处
        Image(systemName: "cursorarrow")
          .font(.system(size: 11))
          .foregroundStyle(.black)
          .shadow(color: .white, radius: 0.5)
          // 右边中间：让开结果和右下角的「演示一遍」
          .position(x: size.width * 0.88, y: size.height * 0.42)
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

  /// 边缘滑动做的：亮度 / 音量在顶上（同刘海岛上那一条）一格格涨，切换 App 一排图标里选中的往后走，快进快退进度往前走
  @ViewBuilder private func effectView(_ effect: EdgeEffect, size: CGSize) -> some View {
    switch effect {
    case .brightness, .volume:
      let level = 0.35 + 0.12 * Double(frame.steps)
      HStack(spacing: 7) {
        Image(systemName: effect == .brightness ? "sun.max.fill" : "speaker.wave.2.fill")
          .font(.system(size: 9, weight: .semibold))
          .frame(width: 14)
        GeometryReader { bar in
          Capsule().fill(.white.opacity(0.25))
            .overlay(alignment: .leading) {
              Capsule().fill(.white).frame(width: bar.size.width * min(1, level))
            }
        }
        .frame(height: 4)
        .animation(Style.Motion.settle.curve, value: frame.steps)
      }
      .foregroundStyle(.white)
      .padding(.horizontal, 10)
      .frame(width: 150, height: 22)
      .background(.black, in: Capsule())
      .position(x: size.width / 2, y: 20)
    case .switchApps:
      let colors: [Color] = [.blue, .green, .orange, .pink, .purple]
      HStack(spacing: 6) {
        ForEach(colors.indices, id: \.self) { index in
          RoundedRectangle(cornerRadius: 4.5, style: .continuous).fill(colors[index].gradient)
            .frame(width: 18, height: 18)
            .padding(3)
            .overlay {
              if index == min(colors.count - 1, frame.steps) {
                RoundedRectangle(cornerRadius: 6, style: .continuous)
                  .strokeBorder(.white, lineWidth: 1.5)
              }
            }
        }
      }
      .animation(Style.Motion.snap.curve, value: frame.steps)
      .padding(6)
      .background(Self.hud, in: RoundedRectangle(cornerRadius: 10, style: .continuous))
      .position(x: size.width / 2 + 16, y: size.height / 2 + 6)
    case .seek:
      let progress = 0.25 + 0.1 * Double(frame.steps)
      ZStack(alignment: .bottom) {
        RoundedRectangle(cornerRadius: 5, style: .continuous).fill(Color(white: 0.08))
        Image(systemName: "play.fill")
          .font(.system(size: 16))
          .foregroundStyle(.white.opacity(0.75))
          .frame(maxHeight: .infinity)
        GeometryReader { bar in
          Capsule().fill(.white.opacity(0.25))
            .overlay(alignment: .leading) {
              Capsule().fill(.white).frame(width: bar.size.width * progress)
            }
        }
        .frame(height: 3)
        .padding(.horizontal, 8)
        .padding(.bottom, 8)
        .animation(Style.Motion.settle.curve, value: frame.steps)
      }
      .frame(width: 140, height: 72)
      .position(x: size.width / 2 + 16, y: size.height / 2 + 6)
    case .off:
      EmptyView()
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

  /// 停着的行一轮一轮地演，要演的那一轮演完（介绍页一直轮着）；都不是（或减弱动态效果、截图自检、设置窗不在前面）就摆静止帧。
  /// 曲线挂在各部件上（.animation(_:value:)）：同一刻改几样时各按各的走，这里只改值
  private func run() async {
    let play = play
    guard play.animates else {
      shown = play.scenes[0]
      place(staged?.frame ?? .still(play.scenes[0]))
      return
    }
    repeat {
      for scene in play.scenes {
        shown = scene
        await cycle(scene)
        if Task.isCancelled { return }
      }
    } while play.loops
    if let token = play.token { focus?.finished(token) }
  }

  /// 一下子摆好（不动画）：静止帧、每一轮开头
  private func place(_ next: GestureDemoFrame) {
    var instant = Transaction()
    instant.disablesAnimations = true
    withTransaction(instant) { frame = next }
  }

  /// 一轮（约 3.5 s）：手指悬着 → 点 / 双击 / 按住 / 顺着边滑 → 抬起，屏幕上出结果、停一会儿收掉
  private func cycle(_ scene: GestureDemoScene) async {
    let kind: TrackpadGesture.Kind? =
      if case .gesture(let gesture) = scene { gesture.kind } else { nil }
    place(GestureDemoFrame(taps: frame.taps, ring: kind == .hold ? 0 : nil))
    frame.zone = true
    frame.fingers = .hovering
    guard await pause(400) else { return }
    switch kind {
    case .tap?:
      guard await tap() else { return }
    case .doubleTap?:
      guard await tap(), await pause(170), await tap() else { return }
    case .hold?:
      frame.fingers = .down
      frame.ring = 1
      guard await pause(Int(FingerGesture.holdDuration * 1000)) else { return }
      // 长按在手指还按着时就做了
      fire()
      frame.result = true
      guard await pause(500) else { return }
    case nil:
      // 边缘：落下、顺着边滑过去，每滑过一步亮一格刻度、屏幕上跟着走一格
      frame.fingers = .down
      guard await pause(150) else { return }
      frame.slide = 1
      for step in 1...GestureDemoFrame.edgeSteps {
        guard await pause(Self.stepMilliseconds) else { return }
        frame.steps = step
        frame.result = true
      }
      guard await pause(150) else { return }
    }
    frame.fingers = .lifted
    frame.hot = false
    frame.result = true
    // 没设的屏幕上什么都没有，不用停那么久
    guard await pause(hasResult(scene) ? 1800 : 700) else { return }
    frame.result = false
    frame.zone = false
    _ = await pause(600)
  }

  /// 屏幕上有没有东西演（没设的手势、关着的边没有；发快捷键还没录的也没有）
  private func hasResult(_ scene: GestureDemoScene) -> Bool {
    switch scene {
    case .gesture(let gesture): bindings[gesture].flatMap(Self.resultName) != nil
    case .edge(let edge): effect(edge) != .off
    }
  }

  /// 边缘每一步多久（同 Style.Curve.edgeSlide：滑完正好走完那几格）
  static let stepMilliseconds = 280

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
