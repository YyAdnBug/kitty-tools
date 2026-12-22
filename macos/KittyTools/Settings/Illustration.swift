// 设置里的探头猫（2026-12-09 设置焕新 A6）：和 App 图标是同一只，趴在界面上的东西的上沿往下看——空列表时趴在那块分组框上、
// 引导最后一屏趴在快捷键那张卡片的右上角（用户在对比页 cat-v3 选的；之前带圆底、不带底的整幅插图都像贴上去的一张图，作废）。
// 面板里「这里还没有东西」的空状态也是它，静静趴在底边（EmptyState，still：不冒头、不眨眼）。关于页放 App 图标本身，不放它。矢量资源由 macos/brand-icons.swift 分层出（KittyPeek…，同一块画布，叠起来正好对齐）。
// 会动（用户「要丝滑、主流的做法、看起来真实」）：弹簧 + 预备动作 + 跟随动作——
//   探头：出现时头从框沿后面冒上来（先沉一下再起），爪子晚一拍搭上框沿、落下时轻轻压一下；耳朵比头晚一拍晃一下再停
//   眨眼：闭得快（0.06 s）、睁得慢（0.12 s），间隔 2.8–5.5 s 随机，偶尔连眨两下、偶尔顺带抖一下耳朵
//   跟着看：指针在那块框里时瞳孔跟过去（跟手的弹簧），头也慢半拍偏过去一点
//   点一下：头先往下一缩（预备）、弹回来，耳朵抖一下，眨一下眼
//   点头（引导里每打上一个勾）：头往下点、回弹，耳朵跟着晃
// 开销：只动这几层图层的位移 / 缩放 / 旋转，不逐帧重画；几张小图加起来不到 1 MB。一直有的只有眨眼的计时，看不见（面板收起、
// 被挡住、锁屏）时停。减弱动态效果时全不动，停在静止的样子；截图自检（窗口不在前台）同。

import SwiftUI

/// 趴在框沿上的猫。调用方把它摆到框沿上：猫顶到框沿的高度是 edge(width:)，框沿以下那一小截是爪子
struct PeekingCat: View {
  enum Mood { case curious, happy }

  let width: CGFloat
  var mood = Mood.curious
  /// 指针在哪（相对猫的眼睛，−1…1；nil = 不在框里）：眼睛跟着看
  var gaze: CGPoint? = nil
  /// 每变一次点一下头（引导里打上一个勾）
  var nods = 0
  /// 只静静趴着，什么都不动（面板的空状态：干活的地方不抢眼）
  var still = false

  /// 画布 664 × 498（brand-icons.swift 的 peekBox），框沿在 460
  nonisolated static let canvas = CGSize(width: 664, height: 498)
  static let edgeLine: CGFloat = 460
  static func height(width: CGFloat) -> CGFloat { width * canvas.height / canvas.width }
  static func edge(width: CGFloat) -> CGFloat { width * edgeLine / canvas.width }

  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @Environment(\.colorScheme) private var colorScheme
  @State private var visible = true
  /// 头冒出来了没有、爪子搭上了没有
  @State private var risen = false
  @State private var gripped = false
  /// 点一下：头缩下去
  @State private var ducked = false
  /// 各自的触发次数（keyframeAnimator 的 trigger）
  @State private var blinks = 0
  @State private var twitches = 0

  private var scale: CGFloat { width / Self.canvas.width }
  private var height: CGFloat { Self.height(width: width) }
  /// 会动吗：减弱动态效果、截图自检（窗口不在前台）时停在静止的样子
  private var animates: Bool { !still && !reduceMotion && appearsActive }

  var body: some View {
    ZStack(alignment: .topLeading) {
      headGroup
      pawGroup
    }
    .frame(width: width, height: height)
    .contentShape(.rect)
    .onTapGesture(perform: poke)
    .background(WindowVisibility(visible: $visible))
    .onAppear(perform: peekIn)
    // 眨眼只在看得见、醒着、会动的时候排；眯着眼（开心）时不眨，只偶尔抖一下耳朵
    .task(id: animates && visible && ScreenWake.shared.isAwake) {
      guard animates, visible, ScreenWake.shared.isAwake else { return }
      while !Task.isCancelled {
        try? await Task.sleep(for: .milliseconds(Int.random(in: 2800...5500)))
        guard !Task.isCancelled else { return }
        guard mood == .curious else {
          if Double.random(in: 0..<1) < 0.4 { twitches += 1 }
          continue
        }
        blinks += 1
        if Double.random(in: 0..<1) < 0.2 {
          try? await Task.sleep(for: .milliseconds(260))
          blinks += 1
        }
        if Double.random(in: 0..<1) < 0.25 { twitches += 1 }
      }
    }
    .onChange(of: nods) { if animates { twitches += 1 } }
    .accessibilityHidden(true)
  }

  // MARK: 头

  /// 耳朵、头、眼睛一组：冒上来、缩下去、偏过去、点头都一起动；框沿以下藏起来（在框后面）
  private var headGroup: some View {
    let look = animates ? (gaze ?? .zero) : .zero
    return ZStack(alignment: .topLeading) {
      if colorScheme == .dark { layer("KittyPeekRimHead") }
      ear(left: true)
      ear(left: false)
      layer("KittyPeekHead")
      eyes(look: look)
    }
    // 头慢半拍偏向指针：横移 6、转 2°（眼睛先到、头后到，看着像在看）
    .offset(x: look.x * 6 * scale)
    .rotationEffect(.degrees(look.x * 2), anchor: Self.neck)
    .animation(Style.Curve.catLook, value: look)
    .keyframeAnimator(initialValue: 0.0, trigger: nods) { content, angle in
      content.rotationEffect(.degrees(angle), anchor: Self.neck)
    } keyframes: { _ in
      // 点头：往下点、回弹一点、停稳
      KeyframeTrack {
        CubicKeyframe(7, duration: 0.14)
        SpringKeyframe(-2.5, duration: 0.18)
        SpringKeyframe(0, duration: 0.26)
      }
    }
    .offset(y: risen ? (ducked ? Self.duck * scale : 0) : height)
    .mask(alignment: .top) {
      // 只裁框沿以下（头在框后面）；上面多留一截，耳朵转起来、点头时耳尖不被裁
      Rectangle().frame(width: width * 1.4, height: Self.edge(width: width) + height)
        .offset(y: -height)
    }
  }

  /// 一只耳朵：眨眼时偶尔、点一下、点头时抖一下，比头晚一拍（跟随动作）
  private func ear(left: Bool) -> some View {
    layer(left ? "KittyPeekEarLeft" : "KittyPeekEarRight")
      .keyframeAnimator(initialValue: 0.0, trigger: twitches) { content, angle in
        content.rotationEffect(
          .degrees(left ? -angle : angle), anchor: left ? Self.leftEarBase : Self.rightEarBase)
      } keyframes: { _ in
        KeyframeTrack {
          LinearKeyframe(0, duration: left ? 0 : 0.04)
          CubicKeyframe(-11, duration: 0.07)
          SpringKeyframe(5, duration: 0.12)
          SpringKeyframe(0, duration: 0.22)
        }
      }
  }

  /// 眼睛：好奇时眼白 + 瞳孔（瞳孔跟着指针，眨眼时上下合上）；开心时眯成两道弯
  @ViewBuilder private func eyes(look: CGPoint) -> some View {
    if mood == .happy {
      layer("KittyPeekHappy")
    } else {
      ZStack(alignment: .topLeading) {
        layer("KittyPeekEyes")
        layer("KittyPeekPupils")
          // 瞳孔在眼白里挪：横 12、竖 8（画布单位），跟手的弹簧
          .offset(x: look.x * 12 * scale, y: look.y * 8 * scale)
          .animation(Style.Motion.track.animation(reduced: !animates), value: look)
      }
      .keyframeAnimator(initialValue: 1.0, trigger: blinks) { content, lid in
        content.scaleEffect(x: 1, y: lid, anchor: Self.eyeLine)
      } keyframes: { _ in
        // 眨眼：闭得快、睁得慢（真猫、真人都是这样）
        KeyframeTrack {
          CubicKeyframe(0.08, duration: 0.06)
          LinearKeyframe(0.08, duration: 0.04)
          CubicKeyframe(1, duration: 0.12)
        }
      }
    }
  }

  // MARK: 爪子

  /// 爪子一组：头冒上来之后晚一拍搭上框沿，落下时轻轻压一下（底边不动）
  private var pawGroup: some View {
    ZStack(alignment: .topLeading) {
      if colorScheme == .dark { layer("KittyPeekRimPaws") }
      layer("KittyPeekPaws")
    }
    .scaleEffect(x: 1, y: gripped ? 1 : 0.85, anchor: .bottom)
    .offset(y: gripped ? 0 : Self.reach * scale)
    .opacity(gripped ? 1 : 0)
  }

  // MARK: 动

  /// 出现：先沉一下再冒上来（预备动作），爪子晚一拍搭上。窗口不在前台、减弱动态效果时直接是趴着的样子
  private func peekIn() {
    guard animates, !risen else {
      risen = true
      gripped = true
      return
    }
    Task {
      try? await Task.sleep(for: .milliseconds(120))
      withAnimation(Style.Curve.catRise) { risen = true }
      try? await Task.sleep(for: .milliseconds(170))
      withAnimation(Style.Curve.catGrip) { gripped = true }
      try? await Task.sleep(for: .milliseconds(120))
      twitches += 1
    }
  }

  /// 点一下：头往下一缩（预备）、弹回来，耳朵抖一下，眨一下眼
  private func poke() {
    guard animates, risen else { return }
    withAnimation(Style.Motion.snap.curve) { ducked = true }
    Task {
      try? await Task.sleep(for: .milliseconds(110))
      withAnimation(Style.Curve.catRise) { ducked = false }
      twitches += 1
      try? await Task.sleep(for: .milliseconds(140))
      blinks += 1
    }
  }

  // MARK: 几何（画布里的点，换成锚点：0…1）

  private func layer(_ name: String) -> some View {
    Image(name).resizable().interpolation(.high).frame(width: width, height: height)
  }

  // 下面几个锚点在关键帧动画的内容闭包（@Sendable）里读：都是常量，nonisolated
  private nonisolated static func anchor(_ x: CGFloat, _ y: CGFloat) -> UnitPoint {
    // 画布原点在设计坐标的 (180, 170)
    UnitPoint(x: (x - 180) / canvas.width, y: (y - 170) / canvas.height)
  }
  /// 脖子：头点头、偏头绕着它转（框沿正中）
  private nonisolated static let neck = anchor(512, 630)
  /// 眨眼时眼皮合到的那条线（眼睛中线）
  private nonisolated static let eyeLine = anchor(512, 505)
  /// 点一下时头缩下去多少、爪子搭上来之前低多少（画布单位）
  private static let duck: CGFloat = 30
  private static let reach: CGFloat = 18
  /// 耳根：耳朵绕着它抖
  private nonisolated static let leftEarBase = anchor(400, 380)
  private nonisolated static let rightEarBase = anchor(624, 380)
}

/// 整个列表空着：一句标题 + 一句小字 + 正中一颗淡粉按钮（action 可以是菜单）。猫不在这里画——分组框把框里的内容裁在框边以内，
/// 画不出框外那一截（2026-12-09 屏外截图实测：只剩爪子）——挂在这一组的组标题上（`catOnBox`），这里只把框里的指针位置报出去
struct EmptyIllustration<Action: View>: View {
  let title: LocalizedStringResource
  let detail: LocalizedStringResource
  /// 框里的指针位置，换成相对猫眼睛的 −1…1：组标题上那只猫的眼睛跟着看
  var gaze: Binding<CGPoint?>? = nil
  @ViewBuilder let action: Action
  @State private var size = CGSize.zero

  var body: some View {
    VStack(spacing: 6) {
      Text(plain: title).font(.system(size: Style.FontSize.title, weight: .semibold))
      Text(plain: detail)
        .font(.system(size: Style.FontSize.body))
        .foregroundStyle(.secondary)
        .multilineTextAlignment(.center)
        .fixedSize(horizontal: false, vertical: true)
      action
        .buttonStyle(TintButtonStyle())
        .padding(.top, 6)
    }
    .frame(maxWidth: .infinity)
    // 顶上让出爪子搭在框沿上的那一截
    .padding(.top, CatOnBox.pawDepth + 4)
    .padding(.bottom, 14)
    .contentShape(.rect)
    .onGeometryChange(for: CGSize.self) {
      $0.size
    } action: {
      size = $0
    }
    .onContinuousHover { phase in
      guard let gaze else { return }
      switch phase {
      case .active(let point):
        // 猫的眼睛在这块的正中、顶上再往上一点
        let dx = (point.x - size.width / 2) / max(size.width / 2, 1)
        let dy = (point.y + 30) / max(size.height, 1)
        gaze.wrappedValue = CGPoint(x: min(max(dx, -1), 1), y: min(max(dy, -1), 1))
      case .ended:
        gaze.wrappedValue = nil
      }
    }
  }
}

extension View {
  /// 列表整个空着时，猫趴在下面那块分组框的上沿往下看：挂在那一组的组标题上（组标题不在框里、不被裁），爪子伸下去搭在框沿上
  func catOnBox(_ shown: Bool, gaze: CGPoint? = nil) -> some View {
    modifier(CatOnBox(shown: shown, gaze: gaze))
  }
}

struct CatOnBox: ViewModifier {
  let shown: Bool
  let gaze: CGPoint?

  static let width: CGFloat = 84
  /// 组标题底边到分组框上沿的距离（分组表单自己排的，截图量的）
  static let gap: CGFloat = 10
  /// 爪子搭在框沿以下的那一截
  static var pawDepth: CGFloat { PeekingCat.height(width: width) - PeekingCat.edge(width: width) }

  func body(content: Content) -> some View {
    let edge = PeekingCat.edge(width: Self.width)
    content
      .frame(maxWidth: .infinity, alignment: .leading)
      .overlay(alignment: .bottom) {
        if shown {
          PeekingCat(width: Self.width, gaze: gaze)
            .offset(y: Self.gap + Self.pawDepth)
        }
      }
      // 猫在组标题上面冒出来的那一截让出位置，不压到上面的东西
      .padding(.top, shown ? max(0, edge - Self.gap - 14) : 0)
  }
}

/// 淡粉底、粉字的按钮（强调色 14% 的底 + brandInk 字）：比实心的主按钮轻，空列表里那一颗用
struct TintButtonStyle: ButtonStyle {
  @Environment(\.isEnabled) private var isEnabled

  func makeBody(configuration: Configuration) -> some View {
    configuration.label
      .font(.system(size: Style.FontSize.body, weight: .medium))
      .foregroundStyle(Style.brandInk)
      .padding(.horizontal, 14)
      .frame(minHeight: 26)
      .background(
        Style.brand.opacity(configuration.isPressed ? 0.24 : 0.14),
        in: RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
      )
      .contentShape(.rect)
      .opacity(isEnabled ? 1 : Style.disabledOpacity)
  }
}
