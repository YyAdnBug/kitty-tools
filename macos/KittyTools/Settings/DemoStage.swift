// 设置里的手势演示共用的几件（2026-12-09，拍板页 https://claude.ai/artifact/XLCHCdxqGgpdwTLaQzbaGZ）：触控板手势
// （TrackpadGesturesDemo）、启动台的捏合和屏幕角（LaunchpadDemo）、平滑滚动的屏幕边上拨滚轮（EdgeWheelDemo）三块舞台都用；
// 后来的 App 快捷键、片段、键位映射、菜单栏收纳（左边是放大的菜单栏右端）也照它搭。
// 舞台 = 左边一样手上的东西（缩小的触控板 / 鼠标）+ 下面一行字，右边一小块屏幕（同系统设置 › 触控板的左右两半，不放视频）。
// 演哪一段跟着 DemoFocus：停着的行一直演（离开 0.3 s 回到静止帧），要演的一轮演完（打开这一页、改了一行、点「演示一遍」）。
// 规矩同 SettingsPreview：只在设置窗在前面、这一页开着时演（.task 跟着，离开就取消，不另起定时器）；减弱动态效果时只摆静止帧；
// 读屏整块藏起来（行上另有提示）；舞台里的一切是摆出来的——不读触控板、不发键、不写偏好。

import SwiftUI

/// 这一页停着、刚改了的是哪一行，和要演的一轮：进来马上换，出去 0.3 s 后才回到静止帧（行和行之间滑过不闪）
@Observable final class DemoFocus<Scene: Hashable> {
  /// 演一遍这几段；loops = 一直轮着（介绍页）。token 每次 +1，同一段再要也重演
  struct Request: Hashable {
    let scenes: [Scene]
    let loops: Bool
    let token: Int
  }

  /// 舞台此刻演什么、照哪些设置演：任何一样变了都从头来（.task(id:) 的 id）
  struct Play: Hashable {
    let scenes: [Scene]
    let loops: Bool
    let token: Int?
    let values: [String]
    let animates: Bool
  }

  private(set) var hovered: Scene?
  private(set) var request: Request?
  @ObservationIgnored private var leaving: Task<Void, Never>?
  @ObservationIgnored private var tokens = 0

  func enter(_ scene: Scene) {
    leaving?.cancel()
    if hovered != scene { hovered = scene }
    // 自己去停一行了：打开时那一轮不用再演完
    if request?.loops == false { request = nil }
  }

  func leave(_ scene: Scene) {
    leaving?.cancel()
    leaving = Task { [weak self] in
      try? await Task.sleep(for: .milliseconds(300))
      guard !Task.isCancelled, let self, self.hovered == scene else { return }
      self.hovered = nil
    }
  }

  /// 演一遍这几段（loops：一直轮着）
  func play(_ scenes: [Scene], loops: Bool = false) {
    tokens += 1
    request = Request(scenes: scenes, loops: loops, token: tokens)
  }

  /// 改了一行：不停在那一行上时也演一遍（停在上面改的，舞台本来就在演它、换了设置从头演）
  func changed(_ scene: Scene) {
    guard hovered != scene else { return }
    play([scene])
  }

  /// 演完那一遍（换了新的就不管）
  func finished(_ token: Int) {
    if request?.token == token { request = nil }
  }

  /// 现在该演什么：停着的行一直演，要演的那一轮，都没有就摆 rest 的静止帧
  func now(rest: Scene, values: [String], canAnimate: Bool) -> Play {
    if let hovered {
      return Play(scenes: [hovered], loops: true, token: nil, values: values, animates: canAnimate)
    }
    if let request {
      return Play(
        scenes: request.scenes, loops: request.loops, token: request.token, values: values,
        animates: canAnimate)
    }
    return Play(scenes: [rest], loops: false, token: nil, values: values, animates: false)
  }

  /// 演：能演就一段段演（停着的一直轮、一轮的演完报 finished），不能演就摆第一段的静止帧
  static func run(
    _ play: Play, focus: DemoFocus?, still: (Scene) -> Void, cycle: (Scene) async -> Void
  ) async {
    guard play.animates else {
      still(play.scenes[0])
      return
    }
    repeat {
      for scene in play.scenes {
        await cycle(scene)
        if Task.isCancelled { return }
      }
    } while play.loops
    if let token = play.token { focus?.finished(token) }
  }

  /// 停一会儿；被取消了（离开这一行、换了设置）返回 false，调用方别再动画面（不然可能盖掉新任务摆好的）
  static func pause(_ milliseconds: Int) async -> Bool {
    try? await Task.sleep(for: .milliseconds(milliseconds))
    return !Task.isCancelled
  }
}

extension Transaction {
  /// 一下子摆好、不动画（连 .animation(_:value:) 也不动）：静止帧、每一轮开头
  static var instant: Transaction {
    var transaction = Transaction()
    transaction.disablesAnimations = true
    return transaction
  }
}

extension View {
  /// 这一行有演示：指针停上去时舞台演它（同一页的舞台读同一个 DemoFocus）
  func demoHover<Scene: Hashable>(_ scene: Scene) -> some View {
    modifier(DemoHover(scene: scene))
  }
}

private struct DemoHover<Scene: Hashable>: ViewModifier {
  let scene: Scene
  @Environment(DemoFocus<Scene>.self) private var focus: DemoFocus<Scene>?

  func body(content: Content) -> some View {
    content
      .onHover { inside in
        if inside { focus?.enter(scene) } else { focus?.leave(scene) }
      }
      // 停着时行被推走不会补一个 onHover(false)：消失也算离开
      .onDisappear { focus?.leave(scene) }
  }
}

/// 舞台的外框：左边手上的东西 + 下面一行字，右边一小块屏幕；120 高（同悬停预览），读屏整块藏起来
struct DemoStage<Device: View, Screen: View>: View {
  let caption: Text
  @ViewBuilder let device: Device
  @ViewBuilder let screen: Screen

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    HStack(spacing: 0) {
      VStack(spacing: 6) {
        device.frame(height: Demo.pad.height)
        caption
          .font(.caption)
          .lineLimit(1)
          .minimumScaleFactor(0.85)
          .truncationMode(.middle)
          .fixedSize(horizontal: false, vertical: true)
          .padding(.horizontal, 6)
      }
      .frame(width: 220)
      screen
        .clipShape(RoundedRectangle(cornerRadius: 7, style: .continuous))
        .padding([.vertical, .trailing], 8)
    }
    .frame(maxWidth: .infinity)
    .frame(height: PreviewStage.height)
    .background(Color(nsColor: .controlBackgroundColor))
    .clipShape(shape)
    .overlay(shape.hairlineBorder())
    .allowsHitTesting(false)
    .accessibilityHidden(true)
  }
}

/// 一句「手势 → 做什么」；没设的写成灰字「手势 · 还没设 / 关着」
extension Text {
  static func demoCaption(_ title: String, result: String?, unset: DemoUnset = .notSet) -> Text {
    if let result { return Text("\(title) → \(result)").foregroundStyle(.primary) }
    return switch unset {
    case .notSet: Text("\(title) · 还没设").foregroundStyle(.secondary)
    case .off: Text("\(title) · 关着").foregroundStyle(.secondary)
    }
  }
}

/// 没设的那一行字怎么说：手势「还没设」，有开关的（边、角、捏合）「关着」
enum DemoUnset { case notSet, off }

/// 几块舞台共用的尺寸
enum Demo {
  /// 缩小的触控板（比例同 MacBook 的，约 1.6 : 1）
  static let pad = CGSize(width: 140, height: 88)
}

/// 缩小的触控板；内容按左上原点摆
struct DemoTrackpad<Content: View>: View {
  @ViewBuilder let content: (CGSize) -> Content
  @Environment(\.colorScheme) private var colorScheme

  var body: some View {
    let size = Demo.pad
    let shape = RoundedRectangle(cornerRadius: 9, style: .continuous)
    ZStack(alignment: .topLeading) {
      shape.fill(Color.primary.opacity(colorScheme == .dark ? 0.05 : 0.025))
      content(size)
    }
    .frame(width: size.width, height: size.height)
    .clipShape(shape)
    .overlay(shape.strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 1.5))
  }
}

/// 一根手指：圆点，悬着淡、碰到实，起作用的那一下（hot）换成强调色
struct DemoFinger: View {
  enum Phase { case away, hovering, down, lifted }

  let phase: Phase
  var hot = false

  static let diameter: CGFloat = 11

  var body: some View {
    let (opacity, scale): (Double, CGFloat) =
      switch phase {
      case .away: (0, 1.15)
      case .hovering: (0.35, 1.15)
      case .down: (1, 1)
      case .lifted: (0, 1.08)
      }
    Circle()
      .fill(hot ? Style.brand : Self.fill)
      .overlay(Circle().strokeBorder(hot ? .white : Self.line, lineWidth: 1))
      .animation(Style.Curve.fadeIn, value: hot)
      .frame(width: Self.diameter, height: Self.diameter)
      .scaleEffect(scale)
      .opacity(opacity)
  }

  static let fill = Style.dynamic(
    light: NSColor(red: 0.83, green: 0.84, blue: 0.86, alpha: 1),
    dark: NSColor(red: 0.55, green: 0.56, blue: 0.60, alpha: 1))
  static let line = Style.dynamic(
    light: NSColor(red: 0.55, green: 0.57, blue: 0.61, alpha: 1),
    dark: NSColor(red: 0.77, green: 0.78, blue: 0.81, alpha: 1))

  /// 落下弹一下，悬着、抬起平平地淡（挂在手指外面那一层）
  static func curve(_ phase: Phase) -> Animation {
    phase == .down ? Style.Motion.pop.curve : Style.Motion.settle.curve
  }
}

/// 一小块屏幕：壁纸、菜单栏、一扇摆着的窗口；内容按这块屏幕的大小摆
struct DemoDesk<Content: View>: View {
  /// 摆着的那扇窗口（调度中心铺开、启动台盖住时淡掉）
  var window: Double = 1
  /// 那扇窗口是哪个 App 的（标题栏左边画它的图标；nil = 不画）
  var windowIcon: NSImage? = nil
  /// 菜单栏多高（菜单栏收纳的演示画得下图标）
  var menuBar: CGFloat = 7
  @ViewBuilder let content: (CGSize) -> Content
  @Environment(\.colorScheme) private var colorScheme

  var body: some View {
    ZStack(alignment: .topLeading) {
      LinearGradient(
        colors: AppearanceThumbnail.wallpaper(dark: colorScheme == .dark), startPoint: .top,
        endPoint: .bottom)
      Color(white: colorScheme == .dark ? 0 : 1, opacity: 0.35).frame(height: menuBar)
      ThumbnailBlock(radius: 4).frame(width: 150, height: 58)
        .overlay(alignment: .topLeading) {
          if let windowIcon {
            Image(nsImage: windowIcon).resizable().frame(width: 14, height: 14).padding(4)
          }
        }
        .offset(x: 16, y: 18)
        .opacity(window)
      GeometryReader { proxy in content(proxy.size) }
    }
  }
}

/// 一个键帽（App 快捷键的修饰键、键位映射的源键和目标键）：按下去沉一点、变暗；lit = 起作用的那一下填强调色。
/// 字和大小由 label 自己定（键帽的底、边、沉下去在这里）
struct DemoKey<Label: View>: View {
  var held = false
  var lit = false
  @ViewBuilder let label: Label

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: 6, style: .continuous)
    label
      .foregroundStyle(lit ? Style.onBrand : .primary)
      .background(
        shape
          .fill(
            lit
              ? Style.brand
              : Color(nsColor: held ? .unemphasizedSelectedContentBackgroundColor : .controlColor)
          )
          .shadow(color: .black.opacity(held ? 0 : 0.25), radius: 0, y: 1.5)
      )
      .overlay(shape.strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 0.5))
      .offset(y: held ? 1.5 : 0)
      .animation(Style.Motion.snap.curve, value: held)
      .animation(Style.Curve.fadeIn, value: lit)
  }
}

/// 屏幕上的指针（系统的箭头）
struct DemoPointer: View {
  var body: some View {
    Image(systemName: "cursorarrow")
      .font(.system(size: 11))
      .foregroundStyle(.black)
      .shadow(color: .white, radius: 0.5)
  }
}

/// 亮度 / 音量那一条（同刘海岛上的）：黑底胶囊，左边符号、右边一格格涨的条
struct DemoLevel: View {
  let effect: EdgeEffect
  let level: Double

  var body: some View {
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
    }
    .foregroundStyle(.white)
    .padding(.horizontal, 10)
    .frame(width: 150, height: 22)
    .background(.black, in: Capsule())
  }
}
