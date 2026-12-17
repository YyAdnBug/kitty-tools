// 设置 › 平滑滚动页头下面的演示（2026-12-09，「更多演示」拍板页 https://claude.ai/artifact/GRNL5yZVeeSVgzHZDJZ36R N1「全部按推荐」；
// 屏幕边上拨滚轮那一段原来是「屏幕边上的滚轮」那一组里单独的一块，issue #71，同日挪进来）。两段——
// 滚动：左边一只鼠标往下拨三格，右边一扇窗口里一列内容：先演系统原来（一格一跳），再演平滑之后（每一格滑出去、先快后慢）；
// 一格滚多远跟「滚动距离」（一行 40 点 × 百分比，ScrollSmoothing.Settings.pointsPerLine），滑多久跟「平滑程度」（3τ 滑完九成五），
// 往哪边翻跟系统的「自然滚动」和「鼠标上下反向」；平滑程度拉到最左时第二段也是一格一跳、字是灰的「· 关着」。
// 屏幕边：指针推到那条边上、边亮起来，滚轮往前拨几格，顶上的亮度 / 音量条一格一档地涨（同刘海岛上那一条）；关着的边灰字。
// 左右反向（2026-12-17「设置的演示」第 9 批）：鼠标往右拨三格，窗口里一排内容往右翻或往左翻（跟系统的「自然滚动」和这一项）。
// 停用的 App（同批）：名单里第一个 App 的窗口（右上角它的图标）里拨三格，一格一跳、不平滑；名单空着时字是灰的「· 还没设」。
// 打开这一页先演一遍（滚动，再演设了的几条边），之后停在滚动的静止帧；停在「平滑程度」「滚动距离」「鼠标上下反向」上演滚动，
// 停在哪条边那一行演哪条，改了演一遍（拖滑块时每变一格从头演）。舞台外框、小屏幕、指针、亮度条和「停在哪一行」是几块演示共用的
// （Settings/DemoStage.swift，规矩写在那里）。

import SwiftUI

/// 演哪一段：滚动本身，或者一条屏幕边上拨滚轮
enum SmoothScrollDemoScene: Hashable {
  case scroll
  case edge(FingerGesture.Edge)
  /// 鼠标左右反向
  case horizontal
  /// 在这些 App 里停用
  case excluded
}

typealias SmoothScrollDemoFocus = DemoFocus<SmoothScrollDemoScene>

/// 舞台上此刻的样子
struct SmoothScrollDemoFrame: Equatable {
  /// 滚轮拨了几格（滚动：内容跟着走几格；屏幕边：条涨几格）
  var notches = 0
  /// 滚动的第二段：平滑之后
  var smoothed = false
  /// 屏幕边：指针从屏幕中间挪到边上挪了多少（0 … 1）、那条边亮着、条出来了
  var travel = 0.0
  var glow = false
  var result = false

  /// 滚动拨几格、屏幕边拨几格
  static let scrollNotches = 3
  static let edgeNotches = 4

  /// 减弱动态效果时、没停在行上时的那一张：滚动拨完三格（平滑之后）；指针顶在边上、条涨上去
  static func still(_ scene: SmoothScrollDemoScene) -> Self {
    switch scene {
    case .scroll, .horizontal: Self(notches: scrollNotches, smoothed: true)
    case .excluded: Self(notches: scrollNotches)
    case .edge: Self(notches: edgeNotches, travel: 1, glow: true, result: true)
    }
  }
}

struct SmoothScrollDemo: View {
  /// 截图自检：摆一段的某一步（不演）
  let staged: (scene: SmoothScrollDemoScene, frame: SmoothScrollDemoFrame)?
  /// 停用平滑滚动的 App（bundle id；偏好里是字符串数组，由页面传进来）
  let excluded: [String]
  @Environment(SmoothScrollDemoFocus.self) private var focus: SmoothScrollDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @AppStorage(Prefs.smoothScrollStrength) private var strength = 50
  @AppStorage(Prefs.smoothScrollSpeed) private var speed = 100
  @AppStorage(Prefs.smoothScrollReverseVertical) private var reverseVertical = false
  @AppStorage(Prefs.smoothScrollReverseHorizontal) private var reverseHorizontal = false
  @AppStorage(FingerGesture.Edge.left.wheelEffectKey) private var leftEdge = EdgeEffect.off.rawValue
  @AppStorage(FingerGesture.Edge.right.wheelEffectKey) private var rightEdge = EdgeEffect.off
    .rawValue
  @AppStorage(FingerGesture.Edge.top.wheelEffectKey) private var topEdge = EdgeEffect.off.rawValue
  @AppStorage(FingerGesture.Edge.bottom.wheelEffectKey) private var bottomEdge = EdgeEffect.off
    .rawValue
  @State private var shown: SmoothScrollDemoScene
  @State private var frame: SmoothScrollDemoFrame

  init(
    staged: (scene: SmoothScrollDemoScene, frame: SmoothScrollDemoFrame)? = nil,
    excluded: [String] = []
  ) {
    self.staged = staged
    self.excluded = excluded
    _shown = State(initialValue: staged?.scene ?? .scroll)
    _frame = State(initialValue: staged?.frame ?? .still(.scroll))
  }

  private var settings: ScrollSmoothing.Settings {
    ScrollSmoothing.Settings(strength: strength, speed: speed, reverseVertical: reverseVertical)
  }

  /// 往下拨，内容往上走（往下翻）：系统「自然滚动」开着时鼠标往下拨是往上翻，「鼠标上下反向」再反过来
  private var pagesDown: Bool { SmoothScroll.naturalScrolling == reverseVertical }

  /// 往右拨，内容往左走（往右翻）：同上，「鼠标左右反向」再反过来
  private var pagesRight: Bool { SmoothScroll.naturalScrolling == reverseHorizontal }

  /// 那条边设的什么（只认关 / 亮度 / 音量，同 SmoothScroll.wheelEffects）
  private func effect(_ edge: FingerGesture.Edge) -> EdgeEffect {
    let stored =
      switch edge {
      case .left: leftEdge
      case .right: rightEdge
      case .top: topEdge
      case .bottom: bottomEdge
      }
    let effect = EdgeEffect(rawValue: stored) ?? .off
    return SmoothScroll.wheelEffects.contains(effect) ? effect : .off
  }

  /// 打开这一页演的：滚动，再演设了的几条边
  static func tour(_ effect: (FingerGesture.Edge) -> EdgeEffect) -> [SmoothScrollDemoScene] {
    [.scroll] + FingerGesture.Edge.allCases.filter { effect($0) != .off }.map { .edge($0) }
  }

  private var play: SmoothScrollDemoFocus.Play {
    let values =
      ["\(strength)", "\(speed)", "\(pagesDown)", "\(pagesRight)", excluded.joined(separator: "|")]
      + FingerGesture.Edge.allCases.map { effect($0).rawValue }
    if let staged {
      return .init(
        scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .scroll, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.scroll], loops: false, token: nil, values: values, animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      mouse
    } screen: {
      screen
    }
    .task(id: play) {
      await SmoothScrollDemoFocus.run(
        play, focus: focus,
        still: { scene in
          shown = scene
          withTransaction(.instant) { frame = staged?.frame ?? .still(scene) }
        },
        cycle: { scene in
          shown = scene
          await cycle(scene)
        })
    }
  }

  /// 「往下拨三格 → 平滑之后」「右边拨滚轮 → 音量」；关着的灰字
  private var caption: Text {
    switch shown {
    case .scroll:
      let title = String(localized: "往下拨三格")
      if frame.smoothed {
        return .demoCaption(
          title, result: settings.smooths ? String(localized: "平滑之后") : nil, unset: .off)
      }
      return .demoCaption(title, result: String(localized: "系统原来"))
    case .horizontal:
      return .demoCaption(
        String(localized: "往右拨三格"),
        result: pagesRight ? String(localized: "往右翻") : String(localized: "往左翻"))
    case .excluded:
      guard let first = excluded.first else {
        return .demoCaption(String(localized: "在这些 App 里停用"), result: nil)
      }
      return .demoCaption(
        String(localized: "「\(AppIcons.name(for: first) ?? first)」在前台"),
        result: String(localized: "一格一跳，不平滑"))
    case .edge(let edge):
      let title =
        switch edge {
        case .left: String(localized: "左边拨滚轮")
        case .right: String(localized: "右边拨滚轮")
        case .top: String(localized: "上边拨滚轮")
        case .bottom: String(localized: "下边拨滚轮")
        }
      let effect = effect(edge)
      return .demoCaption(
        title, result: effect == .off ? nil : String(localized: effect.title), unset: .off)
    }
  }

  // MARK: 鼠标

  /// 一只鼠标：滚轮上的纹一格格走，拨着的时候一个强调色的箭头指着拨的方向（滚动往下拨，屏幕边往前拨）
  private var mouse: some View {
    // 圆弧圆角：Capsule 默认是连续圆角，竖着描边时上下两端会多出一截横线（屏外截图里看得到）
    let body = RoundedRectangle(cornerRadius: 22, style: .circular)
    let down = shown == .scroll || shown == .excluded
    let sideways = shown == .horizontal
    let rolling = frame.notches > 0 && (frame.result || down || sideways)
    return ZStack(alignment: .top) {
      body.fill(Color.primary.opacity(0.04))
        .overlay(body.strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 1.5))
        .overlay(alignment: .top) {
          // 左右两键之间的缝
          Rectangle().fill(Color(nsColor: .tertiaryLabelColor)).frame(width: 1, height: 26)
        }
      // 滚轮：三道纹按拨了几格挪
      Capsule(style: .circular)
        .fill(DemoFinger.fill)
        .overlay(Capsule(style: .circular).strokeBorder(DemoFinger.line, lineWidth: 1))
        .overlay {
          VStack(spacing: 2.5) {
            ForEach(0..<3, id: \.self) { _ in
              Capsule().fill(DemoFinger.line.opacity(0.7)).frame(width: 3, height: 1)
            }
          }
          .offset(y: CGFloat(frame.notches % 2) * (down ? 1.75 : -1.75))
          .animation(Style.Motion.snap.curve, value: frame.notches)
        }
        .frame(width: 7, height: 15)
        .padding(.top, 9)
      Image(systemName: sideways ? "chevron.right" : (down ? "chevron.down" : "chevron.up"))
        .font(.system(size: 9, weight: .bold))
        .foregroundStyle(Style.brand)
        .offset(x: sideways ? 12 : 0, y: sideways ? 12 : (down ? 28 : -12))
        .opacity(rolling ? 1 : 0)
        .animation(Style.Curve.fadeIn, value: rolling)
    }
    .frame(width: 48, height: 76)
  }

  // MARK: 小屏幕

  @ViewBuilder private var screen: some View {
    switch shown {
    case .scroll:
      DemoDesk(window: 0) { size in
        scrollWindow(size, smooth: frame.smoothed && settings.smooths)
        DemoPointer().position(x: size.width * 0.5, y: size.height * 0.58)
      }
    case .horizontal:
      DemoDesk(window: 0) { size in
        sidewaysWindow(size)
        DemoPointer().position(x: size.width * 0.5, y: size.height * 0.58)
      }
    case .excluded:
      // 名单里那个 App 的窗口：一格一跳（不平滑）
      DemoDesk(window: 0) { size in
        scrollWindow(size, smooth: false, app: excluded.first)
        DemoPointer().position(x: size.width * 0.5, y: size.height * 0.58)
      }
    case .edge(let edge):
      DemoDesk { size in edgeScreen(edge, size: size) }
    }
  }

  /// 一扇窗口里一列内容：拨一格走「滚动距离」那么远（缩到小窗口里的比例），系统原来一下子跳过去，平滑之后滑过去
  private func scrollWindow(_ size: CGSize, smooth: Bool, app: String? = nil) -> some View {
    let step = settings.pointsPerLine * Self.scale
    let offset = Double(frame.notches) * step * (pagesDown ? -1 : 1)
    let shape = RoundedRectangle(cornerRadius: 5, style: .continuous)
    return VStack(alignment: .leading, spacing: 6) {
      ForEach(0..<Self.rows, id: \.self) { row in
        Capsule()
          .fill(Color.black.opacity(row % 5 == 0 ? 0.22 : 0.12))
          .frame(width: [150, 120, 160, 100, 140][row % 5], height: 6)
      }
    }
    .padding(10)
    // 往上翻时内容从中间开始，两边都有得走
    .offset(y: offset - Double(Self.rows) * 6)
    .animation(
      smooth ? Style.Curve.wheelGlide(tau: settings.tau) : nil, value: frame.notches
    )
    .frame(width: size.width * 0.72, height: size.height - 26, alignment: .topLeading)
    .background(ThumbnailBlock(radius: 5))
    .clipShape(shape)
    .overlay(alignment: .topTrailing) {
      // 停用的那个 App：右上角它的图标、一个停用标
      if let app {
        HStack(spacing: 3) {
          if let icon = AppIcons.icon(for: app) {
            Image(nsImage: icon).resizable().frame(width: 14, height: 14)
          }
          Image(systemName: "nosign")
            .font(.system(size: 10, weight: .semibold))
            .foregroundStyle(Color(nsColor: .systemOrange))
        }
        .padding(4)
      }
    }
    .position(x: size.width / 2, y: size.height / 2 + 6)
  }

  /// 一扇窗口里一排内容：往右拨一格左右走「滚动距离」那么远，平滑之后滑过去（方向跟「鼠标左右反向」）
  private func sidewaysWindow(_ size: CGSize) -> some View {
    let step = settings.pointsPerLine * Self.scale
    let offset = Double(frame.notches) * step * (pagesRight ? -1 : 1)
    let smooth = frame.smoothed && settings.smooths
    let shape = RoundedRectangle(cornerRadius: 5, style: .continuous)
    return HStack(alignment: .top, spacing: 8) {
      ForEach(0..<Self.rows, id: \.self) { column in
        RoundedRectangle(cornerRadius: 2, style: .continuous)
          .fill(Color.black.opacity(column % 5 == 0 ? 0.22 : 0.12))
          .frame(width: 14, height: [40, 30, 46, 24, 36][column % 5])
      }
    }
    .padding(10)
    // 从中间开始，两边都有得走
    .offset(x: offset - Double(Self.rows) * 11)
    .animation(smooth ? Style.Curve.wheelGlide(tau: settings.tau) : nil, value: frame.notches)
    .frame(width: size.width * 0.72, height: size.height - 26, alignment: .topLeading)
    .background(ThumbnailBlock(radius: 5))
    .clipShape(shape)
    .position(x: size.width / 2, y: size.height / 2 + 6)
  }

  /// 内容画多少行（最远一格 300% × 三格也滚不到头）
  private static let rows = 36
  /// 真的一行 40 点，缩到小窗口里按这个比例
  private static let scale = 0.3

  private func edgeScreen(_ edge: FingerGesture.Edge, size: CGSize) -> some View {
    ZStack(alignment: .topLeading) {
      // 那条边亮一下
      glowBar(edge, size: size)
        .opacity(frame.glow ? 1 : 0)
        .animation(Style.Curve.fadeIn, value: frame.glow)
      if effect(edge) != .off {
        DemoLevel(effect: effect(edge), level: 0.35 + 0.12 * Double(frame.notches))
          .animation(Style.Motion.settle.curve, value: frame.notches)
          .scaleEffect(frame.result ? 1 : 0.9)
          .opacity(frame.result ? 1 : 0)
          .animation(
            frame.result ? Style.Motion.pop.curve : Style.Motion.retract.curve, value: frame.result
          )
          .position(x: size.width / 2, y: 20)
      }
      let target = Self.target(edge)
      DemoPointer()
        .position(
          x: size.width * (0.6 + (target.x - 0.6) * frame.travel),
          y: size.height * (0.6 + (target.y - 0.6) * frame.travel)
        )
        .animation(Style.Curve.pointerTravel, value: frame.travel)
    }
    .frame(width: size.width, height: size.height)
  }

  @ViewBuilder private func glowBar(_ edge: FingerGesture.Edge, size: CGSize) -> some View {
    let tint = Style.brand.opacity(0.7)
    let across: CGFloat = 3
    switch edge {
    case .left:
      tint.frame(width: across, height: size.height).position(x: across / 2, y: size.height / 2)
    case .right:
      tint.frame(width: across, height: size.height)
        .position(x: size.width - across / 2, y: size.height / 2)
    case .top:
      // 菜单栏那一条
      tint.frame(width: size.width, height: across).position(x: size.width / 2, y: across / 2)
    case .bottom:
      tint.frame(width: size.width, height: across)
        .position(x: size.width / 2, y: size.height - across / 2)
    }
  }

  /// 指针顶到那条边上的位置（归一化；箭头的尖在图的左上，往里让一点）；上边避开顶上那一条
  private static func target(_ edge: FingerGesture.Edge) -> CGPoint {
    switch edge {
    case .left: CGPoint(x: 0.02, y: 0.62)
    case .right: CGPoint(x: 0.985, y: 0.62)
    case .top: CGPoint(x: 0.84, y: 0.06)
    case .bottom: CGPoint(x: 0.62, y: 0.95)
    }
  }

  // MARK: 演

  /// 一轮。滚动：系统原来一格一跳拨三格 → 停一下、回到顶 → 平滑之后再拨三格 → 停一会儿。
  /// 屏幕边：指针挪到边上 → 边亮 → 滚轮往前拨几格、条一格一档地涨 → 停一会儿收掉
  private func cycle(_ scene: SmoothScrollDemoScene) async {
    let pause = SmoothScrollDemoFocus.pause
    withTransaction(.instant) { frame = SmoothScrollDemoFrame() }
    guard await pause(300) else { return }
    switch scene {
    case .horizontal, .excluded:
      // 一趟：左右反向照平滑之后的拨，停用的 App 里一格一跳
      withTransaction(.instant) {
        frame = SmoothScrollDemoFrame(smoothed: scene == .horizontal)
      }
      guard await pause(400) else { return }
      for notch in 1...SmoothScrollDemoFrame.scrollNotches {
        frame.notches = notch
        guard await pause(Self.notchMilliseconds) else { return }
      }
      guard await pause(1400) else { return }
    case .scroll:
      for smoothed in [false, true] {
        withTransaction(.instant) { frame = SmoothScrollDemoFrame(smoothed: smoothed) }
        guard await pause(400) else { return }
        for notch in 1...SmoothScrollDemoFrame.scrollNotches {
          frame.notches = notch
          guard await pause(Self.notchMilliseconds) else { return }
        }
        guard await pause(1200) else { return }
      }
    case .edge:
      frame.travel = 1
      guard await pause(800) else { return }
      frame.glow = true
      guard await pause(250) else { return }
      for notch in 1...SmoothScrollDemoFrame.edgeNotches {
        frame.notches = notch
        frame.result = true
        guard await pause(320) else { return }
      }
      guard await pause(1400) else { return }
      frame.result = false
      frame.glow = false
    }
    _ = await pause(600)
  }

  /// 拨一格隔多久（手指一下一下拨的节奏）
  static let notchMilliseconds = 260
}
