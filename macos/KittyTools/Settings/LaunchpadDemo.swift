// 设置 › 启动台页头下面的演示（2026-12-09，触控板手势演示拍板页 https://claude.ai/artifact/XLCHCdxqGgpdwTLaQzbaGZ 里推荐的
// 「以后也做」之一，用户「把这个也做了」）：怎么打开它。两段——
// 捏合：左边触控板上拇指和另外三根（五指捏合是四根）手指一起往中间捏，右边小屏幕上启动台跟着手指一点点浮出来；松手停一会儿，
// 再张开、启动台跟着收起。捏多深跟着「灵敏度」（越紧捏得越深）；手势关着时照样演，字是灰的「… · 关着」。
// 屏幕角：触控板上一根手指往那个角的方向滑，屏幕上的指针跟着推到角上，角亮一下、停 `LaunchpadCorner.dwell`（同真的）启动台打开；没设角时拿左上角演。
// 打开这一页先演一遍（捏合，设了角再演角），演完停在捏合的静止帧；停在「触控板手势」「灵敏度」那两行演捏合，停在「屏幕角」演角，
// 改了这几行当场演一遍。舞台外框、手指、小屏幕和「停在哪一行」是几块演示共用的（Settings/DemoStage.swift，规矩写在那里）。

import SwiftUI

/// 演哪一段
enum LaunchpadDemoScene: Hashable {
  case pinch, corner
}

typealias LaunchpadDemoFocus = DemoFocus<LaunchpadDemoScene>

/// 舞台上此刻的样子
struct LaunchpadDemoFrame: Equatable {
  var fingers = DemoFinger.Phase.away
  /// 捏合：手指往中间收了多少（0 张开 … 1 捏拢）
  var squeeze = 0.0
  /// 启动台开了多少（0 没开 … 1 开着）
  var open = 0.0
  /// 正在张开收起：字换成「张开 → 收起启动台」
  var closing = false
  /// 屏幕角：指针挪过去了多少（0 屏幕中间 … 1 到了角上）、角亮着
  var travel = 0.0
  var glow = false

  /// 减弱动态效果时、没停在行上时的那一张：捏拢 / 推到角上，启动台开着
  static func still(_ scene: LaunchpadDemoScene) -> Self {
    switch scene {
    case .pinch: Self(fingers: .down, squeeze: 1, open: 1)
    case .corner: Self(fingers: .down, open: 1, travel: 1, glow: true)
    }
  }
}

struct LaunchpadDemo: View {
  /// 截图自检：摆一段的某一步（不演）
  let staged: (scene: LaunchpadDemoScene, frame: LaunchpadDemoFrame)?
  @Environment(LaunchpadDemoFocus.self) private var focus: LaunchpadDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @AppStorage(Prefs.launchpadPinchGesture) private var gesture = PinchFingers.four.rawValue
  @AppStorage(Prefs.launchpadPinchSense) private var sense = PinchRecognizer.Sensitivity.standard
    .rawValue
  @AppStorage(Prefs.launchpadCorner) private var corner = LaunchpadCornerOption.off.rawValue
  @State private var shown: LaunchpadDemoScene
  @State private var frame: LaunchpadDemoFrame

  init(staged: (scene: LaunchpadDemoScene, frame: LaunchpadDemoFrame)? = nil) {
    self.staged = staged
    _shown = State(initialValue: staged?.scene ?? .pinch)
    _frame = State(initialValue: staged?.frame ?? .still(.pinch))
  }

  private var fingers: PinchFingers { PinchFingers(rawValue: gesture) ?? .four }
  private var cornerOption: LaunchpadCornerOption {
    LaunchpadCornerOption(rawValue: corner) ?? .off
  }

  /// 打开这一页演的：捏合，设了角再演角
  static func tour(corner: String) -> [LaunchpadDemoScene] {
    LaunchpadCornerOption(rawValue: corner) ?? .off == .off ? [.pinch] : [.pinch, .corner]
  }

  private var play: LaunchpadDemoFocus.Play {
    let values = [gesture, sense, corner]
    if let staged {
      return .init(
        scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .pinch, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.pinch], loops: false, token: nil, values: values, animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      DemoTrackpad { size in trackpad(size) }
    } screen: {
      screen
    }
    .task(id: play) {
      await LaunchpadDemoFocus.run(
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

  // MARK: 触控板

  @ViewBuilder private func trackpad(_ size: CGSize) -> some View {
    let points = shown == .pinch ? pinchPoints : [cornerFinger]
    ForEach(Array(points.enumerated()), id: \.offset) { _, point in
      DemoFinger(phase: frame.fingers)
        .animation(DemoFinger.curve(frame.fingers), value: frame.fingers)
        .position(x: point.x * size.width, y: point.y * size.height)
        .animation(Style.Curve.pinchFollow, value: frame.squeeze)
        .animation(Style.Curve.pointerTravel, value: frame.travel)
    }
  }

  /// 捏合时几根手指在哪：拇指在左下、别的排成一道弧，按 squeeze 往它们的中心收；收多深跟着灵敏度（越紧越深）
  private var pinchPoints: [CGPoint] {
    let spread: [CGPoint] =
      fingers == .five
      ? [
        CGPoint(x: 0.27, y: 0.78), CGPoint(x: 0.38, y: 0.33), CGPoint(x: 0.51, y: 0.25),
        CGPoint(x: 0.64, y: 0.25), CGPoint(x: 0.77, y: 0.34),
      ]
      : [
        CGPoint(x: 0.3, y: 0.76), CGPoint(x: 0.42, y: 0.3), CGPoint(x: 0.57, y: 0.24),
        CGPoint(x: 0.72, y: 0.32),
      ]
    let center = CGPoint(
      x: spread.map(\.x).reduce(0, +) / CGFloat(spread.count),
      y: spread.map(\.y).reduce(0, +) / CGFloat(spread.count))
    let level = PinchRecognizer.Sensitivity(rawValue: sense) ?? .standard
    // 捏到比识别要的比例（真的捏到 pinchRatio 就算走完）再深一截，看得出在捏：标准捏到原来的 45%，紧 35%、松 55%
    let depth = (1 - (level.pinchRatio - 0.27)) * frame.squeeze
    return spread.map {
      CGPoint(x: $0.x + (center.x - $0.x) * depth, y: $0.y + (center.y - $0.y) * depth)
    }
  }

  /// 屏幕角：一根手指从中间往那个角的方向滑（指针跟着走）
  private var cornerFinger: CGPoint {
    let (dx, dy) = Self.direction(cornerOption)
    return CGPoint(x: 0.5 + dx * 0.28 * frame.travel, y: 0.55 + dy * 0.3 * frame.travel)
  }

  /// 那个角在哪个方向（左上 = (−1, −1)）；没设角时拿左上角演
  private static func direction(_ corner: LaunchpadCornerOption) -> (CGFloat, CGFloat) {
    switch corner {
    case .off, .topLeft: (-1, -1)
    case .topRight: (1, -1)
    case .bottomLeft: (-1, 1)
    case .bottomRight: (1, 1)
    }
  }

  /// 「四指捏合 → 打开启动台」「张开 → 收起启动台」「推到左上角 → 打开启动台」；关着的灰字「… · 关着」
  private var caption: Text {
    let open = String(localized: "打开启动台")
    switch shown {
    case .pinch:
      let off = fingers == .off
      let title = off ? PinchFingers.four.title : fingers.title
      if frame.closing {
        return .demoCaption(
          String(localized: "张开"), result: off ? nil : String(localized: "收起启动台"), unset: .off)
      }
      return .demoCaption(title, result: off ? nil : open, unset: .off)
    case .corner:
      if cornerOption == .off {
        return .demoCaption(String(localized: "屏幕角"), result: nil, unset: .off)
      }
      return .demoCaption(String(localized: "推到\(cornerOption.title)"), result: open)
    }
  }

  // MARK: 小屏幕

  private var screen: some View {
    ZStack {
      // 启动台盖上来时摆着的窗口让开（同真的）
      DemoDesk(window: 1 - frame.open) { size in
        // 角亮一下：同那个角上感应的那一小块，画大一点看得清
        if shown == .corner {
          let (dx, dy) = Self.direction(cornerOption)
          RadialGradient(
            colors: [Style.brand.opacity(0.55), Style.brand.opacity(0)], center: .center,
            startRadius: 0, endRadius: 22
          )
          .frame(width: 44, height: 44)
          .position(x: dx < 0 ? 0 : size.width, y: dy < 0 ? 0 : size.height)
          .opacity(frame.glow ? 1 : 0)
          .animation(Style.Curve.fadeIn, value: frame.glow)
        }
      }
      // 启动台盖上来时背后虚化、压暗（同真的）
      .blur(radius: 3 * frame.open)
      .overlay(Color.black.opacity(0.22 * frame.open))
      .animation(Self.openCurve(shown), value: frame.open)
      LaunchpadSketch()
        .scaleEffect(1.1 - 0.1 * frame.open)
        .opacity(frame.open)
        .animation(Self.openCurve(shown), value: frame.open)
      GeometryReader { proxy in
        let size = proxy.size
        let (dx, dy) = Self.direction(cornerOption)
        let travel = shown == .corner ? frame.travel : 0
        DemoPointer()
          .position(
            x: size.width * (0.6 + (dx < 0 ? -0.56 : 0.36) * travel) + 4,
            y: size.height * (0.55 + (dy < 0 ? -0.5 : 0.4) * travel) + 6
          )
          .animation(Style.Curve.pointerTravel, value: frame.travel)
      }
    }
  }

  /// 捏合时启动台跟着手指走（同一条曲线）；屏幕角是到点打开
  private static func openCurve(_ scene: LaunchpadDemoScene) -> Animation {
    scene == .pinch ? Style.Curve.pinchFollow : Style.Motion.settle.curve
  }

  // MARK: 演

  /// 一轮：捏合（落下 → 往中间捏、启动台跟着出来 → 抬起 → 再落下张开、启动台收起），或者屏幕角（手指一滑、指针推到角上 → 角亮、
  /// 停一下 → 启动台打开 → 收起）。曲线挂在各部件上，这里只改值
  private func cycle(_ scene: LaunchpadDemoScene) async {
    let pause = LaunchpadDemoFocus.pause
    withTransaction(.instant) { frame = LaunchpadDemoFrame() }
    frame.fingers = .hovering
    guard await pause(400) else { return }
    frame.fingers = .down
    guard await pause(150) else { return }
    switch scene {
    case .pinch:
      frame.squeeze = 1
      frame.open = 1
      guard await pause(800) else { return }
      frame.fingers = .lifted
      guard await pause(1200) else { return }
      frame.closing = true
      frame.fingers = .hovering
      guard await pause(300) else { return }
      frame.fingers = .down
      guard await pause(150) else { return }
      frame.squeeze = 0
      frame.open = 0
      guard await pause(800) else { return }
      frame.fingers = .lifted
    case .corner:
      frame.travel = 1
      guard await pause(800) else { return }
      frame.fingers = .lifted
      frame.glow = true
      // 停够了打开，和真的同一个数
      try? await Task.sleep(for: LaunchpadCorner.dwell)
      guard !Task.isCancelled else { return }
      frame.open = 1
      guard await pause(1600) else { return }
      frame.open = 0
      frame.glow = false
    }
    _ = await pause(700)
  }
}

/// 缩小的启动台：顶上一条搜索框，几排 App 图标（色块），底下两个翻页点
private struct LaunchpadSketch: View {
  private static let colors: [Color] = [
    .blue, .green, .orange, .pink, .purple, .teal, .red, .yellow, .indigo, .mint, .cyan, .brown,
  ]

  var body: some View {
    VStack(spacing: 8) {
      Capsule().fill(.white.opacity(0.35)).frame(width: 60, height: 7)
      VStack(spacing: 8) {
        ForEach(0..<3, id: \.self) { row in
          HStack(spacing: 10) {
            ForEach(0..<7, id: \.self) { column in
              RoundedRectangle(cornerRadius: 3.5, style: .continuous)
                .fill(Self.colors[(row * 7 + column) % Self.colors.count].gradient)
                .frame(width: 14, height: 14)
            }
          }
        }
      }
      HStack(spacing: 4) {
        Circle().fill(.white).frame(width: 3.5, height: 3.5)
        Circle().fill(.white.opacity(0.4)).frame(width: 3.5, height: 3.5)
      }
    }
  }
}
