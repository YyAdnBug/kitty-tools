// 设置 › 平滑滚动「屏幕边上的滚轮」那一组最上面的演示（2026-12-09，触控板手势演示拍板页
// https://claude.ai/artifact/XLCHCdxqGgpdwTLaQzbaGZ 里推荐的「以后也做」之一，用户「把这个也做了」；issue #71）：
// 左边一只鼠标，右边小屏幕上指针推到那条边上、边亮起来，然后滚轮往前拨几格，顶上的亮度 / 音量条一格一档地涨（同刘海岛上那一条）。
// 这一组滚到看得见时先演一遍（设了的几条边，都没设就拿右边演），之后停在静止帧；停在哪一条边那一行演那一条，改了演一遍；
// 关着的边照样演，字是灰的「… · 关着」。不在页头钉一块：这一段只管这一组，钉在页头的话其余几组也得看着它。
// 舞台外框、小屏幕、指针、亮度条和「停在哪一行」是几块演示共用的（Settings/DemoStage.swift，规矩写在那里）。

import SwiftUI

typealias EdgeWheelDemoFocus = DemoFocus<FingerGesture.Edge>

/// 舞台上此刻的样子
struct EdgeWheelDemoFrame: Equatable {
  /// 指针从屏幕中间挪到边上挪了多少（0 … 1）
  var travel = 0.0
  /// 那条边亮着（指针顶到了）
  var glow = false
  /// 滚轮拨了几格
  var notches = 0
  var result = false

  /// 拨几格
  static let notchCount = 4

  /// 减弱动态效果时、没停在行上时的那一张：指针顶在边上，拨完几格，条涨上去
  static let still = Self(travel: 1, glow: true, notches: notchCount, result: true)
}

struct EdgeWheelDemo: View {
  /// 截图自检：摆一条边的某一步（不演）
  let staged: (edge: FingerGesture.Edge, frame: EdgeWheelDemoFrame)?
  @Environment(EdgeWheelDemoFocus.self) private var focus: EdgeWheelDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @AppStorage(FingerGesture.Edge.left.wheelEffectKey) private var leftEdge = EdgeEffect.off.rawValue
  @AppStorage(FingerGesture.Edge.right.wheelEffectKey) private var rightEdge = EdgeEffect.off
    .rawValue
  @AppStorage(FingerGesture.Edge.top.wheelEffectKey) private var topEdge = EdgeEffect.off.rawValue
  @AppStorage(FingerGesture.Edge.bottom.wheelEffectKey) private var bottomEdge = EdgeEffect.off
    .rawValue
  @State private var shown: FingerGesture.Edge
  @State private var frame: EdgeWheelDemoFrame

  init(staged: (edge: FingerGesture.Edge, frame: EdgeWheelDemoFrame)? = nil) {
    self.staged = staged
    _shown = State(initialValue: staged?.edge ?? .right)
    _frame = State(initialValue: staged?.frame ?? .still)
  }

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

  /// 设了的那几条边（都没设就拿右边演）：看得见时演一遍、平时摆第一条的静止帧
  static func edges(_ effect: (FingerGesture.Edge) -> EdgeEffect) -> [FingerGesture.Edge] {
    let on = FingerGesture.Edge.allCases.filter { effect($0) != .off }
    return on.isEmpty ? [.right] : on
  }

  private var play: EdgeWheelDemoFocus.Play {
    let values = FingerGesture.Edge.allCases.map { effect($0).rawValue }
    if let staged {
      return .init(scenes: [staged.edge], loops: false, token: nil, values: values, animates: false)
    }
    let rest = Self.edges(effect)[0]
    return focus?.now(rest: rest, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [rest], loops: false, token: nil, values: values, animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      mouse
    } screen: {
      screen
    }
    .task(id: play) {
      await EdgeWheelDemoFocus.run(
        play, focus: focus,
        still: { edge in
          shown = edge
          withTransaction(.instant) { frame = staged?.frame ?? .still }
        },
        cycle: { edge in
          shown = edge
          await cycle()
        })
    }
  }

  /// 「右边拨滚轮 → 音量」；关着的灰字「右边拨滚轮 · 关着」
  private var caption: Text {
    let title =
      switch shown {
      case .left: String(localized: "左边拨滚轮")
      case .right: String(localized: "右边拨滚轮")
      case .top: String(localized: "上边拨滚轮")
      case .bottom: String(localized: "下边拨滚轮")
      }
    let effect = effect(shown)
    return .demoCaption(
      title, result: effect == .off ? nil : String(localized: effect.title), unset: .off)
  }

  // MARK: 鼠标

  /// 一只鼠标：滚轮上的纹一格格往上走，拨着的时候上面一个强调色的箭头
  private var mouse: some View {
    // 圆弧圆角：Capsule 默认是连续圆角，竖着描边时上下两端会多出一截横线（屏外截图里看得到）
    let body = RoundedRectangle(cornerRadius: 22, style: .circular)
    let rolling = frame.notches > 0 && frame.result
    return ZStack(alignment: .top) {
      body.fill(Color.primary.opacity(0.04))
        .overlay(body.strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 1.5))
        .overlay(alignment: .top) {
          // 左右两键之间的缝
          Rectangle().fill(Color(nsColor: .tertiaryLabelColor)).frame(width: 1, height: 26)
        }
      // 滚轮：三道纹按拨了几格往上挪
      Capsule(style: .circular)
        .fill(DemoFinger.fill)
        .overlay(Capsule(style: .circular).strokeBorder(DemoFinger.line, lineWidth: 1))
        .overlay {
          VStack(spacing: 2.5) {
            ForEach(0..<3, id: \.self) { _ in
              Capsule().fill(DemoFinger.line.opacity(0.7)).frame(width: 3, height: 1)
            }
          }
          .offset(y: CGFloat(frame.notches % 2) * -1.75)
          .animation(Style.Motion.snap.curve, value: frame.notches)
        }
        .frame(width: 7, height: 15)
        .padding(.top, 9)
      Image(systemName: "chevron.up")
        .font(.system(size: 9, weight: .bold))
        .foregroundStyle(Style.brand)
        .offset(y: -12)
        .opacity(rolling ? 1 : 0)
        .animation(Style.Curve.fadeIn, value: rolling)
    }
    .frame(width: 48, height: 76)
  }

  // MARK: 小屏幕

  private var screen: some View {
    DemoDesk { size in
      // 那条边亮一下
      glowBar(size)
        .opacity(frame.glow ? 1 : 0)
        .animation(Style.Curve.fadeIn, value: frame.glow)
      if effect(shown) != .off {
        DemoLevel(effect: effect(shown), level: 0.35 + 0.12 * Double(frame.notches))
          .animation(Style.Motion.settle.curve, value: frame.notches)
          .scaleEffect(frame.result ? 1 : 0.9)
          .opacity(frame.result ? 1 : 0)
          .animation(
            frame.result ? Style.Motion.pop.curve : Style.Motion.retract.curve, value: frame.result
          )
          .position(x: size.width / 2, y: 20)
      }
      let target = Self.target(shown)
      DemoPointer()
        .position(
          x: size.width * (0.6 + (target.x - 0.6) * frame.travel),
          y: size.height * (0.6 + (target.y - 0.6) * frame.travel)
        )
        .animation(Style.Curve.pointerTravel, value: frame.travel)
    }
  }

  @ViewBuilder private func glowBar(_ size: CGSize) -> some View {
    let tint = Style.brand.opacity(0.7)
    let across: CGFloat = 3
    switch shown {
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

  /// 一轮：指针挪到边上 → 边亮 → 滚轮往前拨几格、条一格一档地涨 → 停一会儿收掉
  private func cycle() async {
    let pause = EdgeWheelDemoFocus.pause
    withTransaction(.instant) { frame = EdgeWheelDemoFrame() }
    guard await pause(300) else { return }
    frame.travel = 1
    guard await pause(800) else { return }
    frame.glow = true
    guard await pause(250) else { return }
    for notch in 1...EdgeWheelDemoFrame.notchCount {
      frame.notches = notch
      frame.result = true
      guard await pause(320) else { return }
    }
    guard await pause(1400) else { return }
    frame.result = false
    frame.glow = false
    _ = await pause(600)
  }
}
