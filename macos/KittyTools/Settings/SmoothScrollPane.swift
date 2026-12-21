// 设置 › 平滑滚动在右边演示窗格里的画面（2026-12-18 右侧窗格推到全部页；骨架在 SettingsDemoPane.swift）。
// 左边一扇窗口里一页文章（标题、几段字、一张照片），右上角一只鼠标（滚轮、往哪边拨），右下角一张「滚动轨迹」：横着是时间、
// 竖着是滚了多远，灰的虚线是系统原来（一格一跳），强调色是平滑之后（每一格先快后慢地滑过去，滑多久跟「平滑程度」3τ）。
// 滚动这几行本身是过程，停在行上循环演拨三格：窗口里的文章一格一格往上（或往下）走，一格走「滚动距离」那么远（一行 40 点 ×
// 百分比，缩到小窗口里的比例），轨迹跟着描出来；停在哪一行描哪一块：
// - 平滑程度：轨迹；滚动距离：窗口边上量一格多远的那一截；鼠标上下反向：鼠标和翻的方向；鼠标左右反向：换成一排照片往左右翻
// - 在这些 App 里停用：名单里的 App（摆的例子：屏幕共享）的窗口，一格一跳、不平滑
// - 屏幕边上的滚轮：四条边设了什么（亮着的边、亮度 / 音量）；停在某一条边上循环演指针顶到那条边、拨几格，刘海上亮度 / 音量一格格涨
// 一切是摆出来的：不滚真的窗口、不发滚轮、不调亮度音量，不写偏好。

import SwiftUI

struct SmoothScrollPane: View {
  let item: SettingsItem?
  /// 屏幕边上的滚轮里的哪一条边（FingerGesture.Edge 的 rawValue）；「在这些 App 里停用」的名单本身是 list
  let detail: String?
  let step: Int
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
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  /// 画面里能被指的几块
  enum Spot: Hashable { case curve, ruler, mouse, window, edges, edge }

  /// 一轮拨几格
  private static let notches = 3

  // MARK: 每一行怎么讲

  static func point(_ item: SettingsItem?, detail: String?) -> PanePoint {
    /// 拨三格：先停一下，一格一格拨，拨完停着看清
    let roll = [700, 300, 300, 1800]
    switch item {
    case .smoothStrength?:
      return PanePoint(
        spot: Spot.curve, tag: "滑多久", note: "越往右，拨一格滑得越久、越顺；拉到最左就是系统原来的一格一跳。", beats: roll)
    case .smoothDistance?:
      return PanePoint(
        spot: Spot.ruler, tag: "一格多远", note: "拨一格滚多远；跟着系统设置里鼠标的「滚动速度」一起变。", beats: roll)
    case .smoothAcceleration?:
      return PanePoint(
        spot: Spot.ruler, tag: "拨得快", note: "拨得越快一格滚得越远；关掉后每一格一样远。", beats: roll)
    case .smoothHorizontal?:
      return PanePoint(
        spot: Spot.curve, tag: "左右", note: "横着的滚轮、按住 ⇧ 拨的也滑着走；关掉后左右照系统原样。", beats: roll)
    case .smoothOptionKey?, .smoothControlKey?:
      return PanePoint(
        spot: Spot.ruler, tag: "按住修饰键", note: "按住这个键拨滚轮：原样、滚快 4 倍，或者滚慢 4 倍。", beats: roll)
    case .smoothReverseVertical?:
      return PanePoint(
        spot: Spot.mouse, tag: "往哪边翻", note: "鼠标往下拨时页面往哪边翻；只管鼠标，触控板照系统的「自然滚动」。", beats: roll)
    case .smoothReverseHorizontal?:
      return PanePoint(
        spot: Spot.mouse, tag: "往哪边翻", note: "横向的滚轮、妙控鼠标左右划时往哪边翻；按住 ⇧ 拨的照上下那一项。", beats: roll)
    case .smoothExcluded?:
      return PanePoint(
        spot: Spot.window, tag: "名单里的 App", note: "这些 App 在前台时一格一跳、不平滑，反向照旧；虚拟机、远程桌面、游戏自动不平滑。",
        beats: roll)
    case .smoothEdges?:
      if let edge = detail.flatMap(FingerGesture.Edge.init(rawValue:)) {
        return PanePoint(
          title: edge.title, spot: Spot.edge, tag: "顶到这条边", note: "指针顶在这条边上拨滚轮，一格调一档亮度或音量，往前拨调高。",
          beats: [900, 400, 320, 320, 320, 1600])
      }
      return PanePoint(spot: Spot.edges, tag: "屏幕边", note: "指针顶在设了的那条边上拨滚轮调亮度、音量；几块屏时只认外沿。")
    default:
      return PanePoint(title: "平滑滚动现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  // MARK: 画面

  private static let size = SettingsPaneCard.picture

  private var settings: ScrollSmoothing.Settings {
    ScrollSmoothing.Settings(strength: strength, speed: speed, reverseVertical: reverseVertical)
  }

  /// 往下拨，内容往上走（往下翻）：系统「自然滚动」开着时鼠标往下拨是往上翻，「鼠标上下反向」再反过来
  private var pagesDown: Bool { SmoothScroll.naturalScrolling == reverseVertical }
  /// 往右拨，内容往左走（往右翻）：同上，「鼠标左右反向」再反过来
  private var pagesRight: Bool { SmoothScroll.naturalScrolling == reverseHorizontal }

  /// 拨了几格（过程类按步数，别的行画拨完的样子）
  private var rolled: Int {
    switch item {
    case .smoothStrength?, .smoothDistance?, .smoothReverseVertical?, .smoothReverseHorizontal?,
      .smoothExcluded?:
      min(step, Self.notches)
    default: Self.notches
    }
  }

  /// 这一行画不画平滑（停用的 App 里一格一跳）
  private var smooths: Bool { settings.smooths && item != .smoothExcluded }

  var body: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      if item == .smoothEdges {
        edgesScene
      } else {
        Group {
          if item == .smoothReverseHorizontal { gallery } else { article }
        }
        .offset(x: 10, y: 18)
        mouse.offset(x: 176, y: 20)
        curve.offset(x: 168, y: 96)
      }
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    .accessibilityHidden(true)
  }

  // MARK: 窗口

  /// 一格走多远（缩到小窗口里：真的一行 40 点 × 百分比 × 0.3）
  private var notchHeight: Double { settings.pointsPerLine * 0.3 }

  /// 一页文章：拨一格走「滚动距离」那么远，系统原来一下子跳过去，平滑之后滑过去；量一格多远的那一截贴在窗口右边
  private var article: some View {
    let excluded = item == .smoothExcluded
    let offset = Double(rolled) * notchHeight * (pagesDown ? -1 : 1)
    let size = CGSize(width: 152, height: 154)
    return PaneWindow(
      title: excluded ? Text("屏幕共享") : Text(verbatim: "Safari"), size: size
    ) {
      PaneArticle()
        // 往上翻时内容从中间开始，两边都有得走
        .offset(y: offset - (pagesDown ? 0 : 120))
        .animation(smooths ? Style.Curve.wheelGlide(tau: settings.tau) : nil, value: rolled)
        .frame(width: size.width, height: size.height - 14, alignment: .topLeading)
        .clipped()
    }
    .overlay(alignment: .topTrailing) {
      if excluded {
        // 停用的那个 App：标题栏右边它的图标、一个停用标（左边是红黄绿三个点、中间是标题）
        HStack(spacing: 2) {
          PaneAppIcon(bundle: "com.apple.ScreenSharing", symbol: "display", color: .blue)
            .frame(width: 10, height: 10)
          Image(systemName: "nosign").font(.system(size: 7, weight: .bold))
            .foregroundStyle(Color(nsColor: .systemOrange))
        }
        .offset(x: -6, y: 1.5)
      }
    }
    .overlay(alignment: .topTrailing) {
      // 一格多远：右边一截强调色的量尺
      VStack(spacing: 0) {
        Rectangle().fill(Style.brand).frame(width: 5, height: 1)
        Rectangle().fill(Style.brand).frame(width: 1, height: max(notchHeight - 2, 1))
        Rectangle().fill(Style.brand).frame(width: 5, height: 1)
      }
      .frame(width: 9, height: notchHeight)
      .paneSpot(Spot.ruler)
      .offset(x: -3, y: 40)
      .animation(reduceMotion ? nil : Style.Motion.settle.curve, value: speed)
    }
    .paneSpot(Spot.window, also: [Spot.ruler])
  }

  /// 一排照片：往右拨一格左右走「滚动距离」那么远，平滑之后滑过去（方向跟「鼠标左右反向」）
  private var gallery: some View {
    let offset = Double(rolled) * notchHeight * (pagesRight ? -1 : 1)
    let size = CGSize(width: 152, height: 154)
    let tints: [Color] = [.clear, .orange, .purple, .teal, .pink, .blue, .green, .indigo, .yellow]
    return PaneWindow(title: Text("照片"), size: size) {
      HStack(spacing: 6) {
        ForEach(tints.indices, id: \.self) { index in
          PanePhoto()
            .overlay { tints[index].opacity(0.22) }
            .frame(width: 58, height: 96)
            .clipShape(RoundedRectangle(cornerRadius: 4, style: .continuous))
        }
      }
      .padding(8)
      .offset(x: offset - (pagesRight ? 0 : 160))
      .animation(smooths ? Style.Curve.wheelGlide(tau: settings.tau) : nil, value: rolled)
      .frame(width: size.width, height: size.height - 14, alignment: .leading)
      .clipped()
    }
    .paneSpot(Spot.window)
  }

  // MARK: 鼠标

  /// 一只鼠标（滚轮的纹按拨了几格挪），旁边两个箭头：手指往哪拨、页面往哪翻
  private var mouse: some View {
    let sideways = item == .smoothReverseHorizontal
    let pages =
      sideways
      ? (pagesRight ? "arrow.right" : "arrow.left") : (pagesDown ? "arrow.down" : "arrow.up")
    let body = RoundedRectangle(cornerRadius: 13, style: .circular)
    return HStack(spacing: 6) {
      ZStack(alignment: .top) {
        body.fill(.regularMaterial)
          .overlay(body.strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 1))
          .overlay(alignment: .top) {
            Rectangle().fill(Color(nsColor: .tertiaryLabelColor)).frame(width: 1, height: 15)
          }
        Capsule(style: .circular).fill(Color.primary.opacity(0.18))
          .overlay {
            VStack(spacing: 1.5) {
              ForEach(0..<3, id: \.self) { _ in
                Capsule().fill(Color.primary.opacity(0.5)).frame(width: 2, height: 0.8)
              }
            }
            .offset(y: CGFloat(rolled % 2) * 1.2)
          }
          .frame(width: 5, height: 10)
          .padding(.top, 5)
        Image(systemName: sideways ? "chevron.right" : "chevron.down")
          .font(.system(size: 6, weight: .bold)).foregroundStyle(Style.brand)
          .offset(x: sideways ? 7 : 0, y: sideways ? 7 : 17)
      }
      .frame(width: 26, height: 42)
      VStack(spacing: 2) {
        Image(systemName: pages).font(.system(size: 11, weight: .semibold))
          .foregroundStyle(Style.brand)
        // 不用分层的前景色：摆在材质上会变成半透明的「活力」字，屏外截图里发白
        Text(direction(sideways: sideways))
          .font(.system(size: 6.5, weight: .medium)).lineLimit(1).fixedSize()
          .foregroundStyle(Color(nsColor: .labelColor))
      }
    }
    .padding(5)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 8, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 8, style: .continuous).hairlineBorder())
    .paneSpot(Spot.mouse)
  }

  /// 页面往哪边翻（别写成三元式：抽字会漏）
  private func direction(sideways: Bool) -> LocalizedStringResource {
    if sideways, pagesRight { return "往右翻" }
    if sideways { return "往左翻" }
    if pagesDown { return "往下翻" }
    return "往上翻"
  }

  // MARK: 滚动轨迹

  /// 横着是时间、竖着是滚了多远：灰的虚线是系统原来（一格一跳），强调色是这一行的样子（平滑之后滑过去；停用的 App 里一格一跳）；
  /// 拨到第几格描到第几格
  private var curve: some View {
    let width: CGFloat = 76
    let height: CGFloat = 60
    let tau = settings.tau
    let progress = SmoothScrollPaneTrack.progress(notches: rolled, tau: smooths ? tau : 0)
    return VStack(alignment: .leading, spacing: 3) {
      Text("滚动轨迹").font(.system(size: 6.5, weight: .semibold))
        .foregroundStyle(Color(nsColor: .secondaryLabelColor))
      ZStack {
        SmoothScrollPaneTrack(tau: 0)
          .stroke(Color.secondary.opacity(0.55), style: StrokeStyle(lineWidth: 0.8, dash: [2, 2]))
        SmoothScrollPaneTrack(tau: smooths ? tau : 0)
          .trim(from: 0, to: progress)
          .stroke(
            Style.brand, style: StrokeStyle(lineWidth: 1.4, lineCap: .round, lineJoin: .round)
          )
          .animation(
            smooths ? Style.Curve.wheelGlide(tau: tau) : nil, value: rolled)
      }
      .frame(width: width - 10, height: height - 20)
    }
    .padding(5)
    .frame(width: width, height: height, alignment: .topLeading)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 8, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 8, style: .continuous).hairlineBorder())
    .paneSpot(Spot.curve)
    .animation(reduceMotion ? nil : Style.Motion.settle.curve, value: strength)
  }

  // MARK: 屏幕边上的滚轮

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

  private var anyEdge: Bool { FingerGesture.Edge.allCases.contains { effect($0) != .off } }

  /// 四条边：设了的亮着、旁边写亮度 / 音量；停在某一条边上时指针顶过去、拨几格，刘海上那一条一格格涨
  private var edgesScene: some View {
    let pointed = detail.flatMap(FingerGesture.Edge.init(rawValue:))
    // 第 0 步指针挪过去，第 1 步边亮，之后一格一格拨
    let lit = pointed.map { step >= 1 && effect($0) != .off } ?? false
    let ticks = max(step - 1, 0)
    return ZStack(alignment: .topLeading) {
      ForEach(FingerGesture.Edge.allCases, id: \.self) { edge in
        let on = effect(edge) != .off
        let shown = pointed == nil ? on : (edge == pointed && lit)
        // 指着的那条没设、或者四条都没设：画一圈虚线
        let ghost = pointed == nil ? !anyEdge : (pointed == edge && !on)
        edgeStrip(
          edge, on: shown, ghost: ghost,
          spot: pointed == nil ? .edges : (pointed == edge ? .edge : nil))
      }
      if pointed == nil {
        ForEach(FingerGesture.Edge.allCases.filter { effect($0) != .off }, id: \.self) { edge in
          edgeLabel(effect(edge)).position(Self.labelSpot(edge))
        }
      }
      if let pointed {
        if effect(pointed) != .off, lit {
          SmoothScrollPaneLevel(
            effect: effect(pointed), fraction: 0.375 + 0.0625 * Double(ticks) * 2)
        }
        StageCursor().position(Self.pointer(pointed, at: step == 0 ? 0.6 : 1))
          .animation(Style.Curve.pointerTravel, value: step == 0)
      }
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
  }

  /// 一条边：亮着是一条强调色，指着却没设的画一圈虚线；spot：描圈时算哪一块（先挂再挪，圈才跟着挪过去）
  @ViewBuilder private func edgeStrip(
    _ edge: FingerGesture.Edge, on: Bool, ghost: Bool, spot: Spot?
  ) -> some View {
    let across: CGFloat = 4
    let top = PaneDesk<EmptyView>.menuBar
    let shape = RoundedRectangle(cornerRadius: 2, style: .continuous)
    let strip = Group {
      if ghost {
        PaneGhost(radius: 2)
      } else {
        shape.fill(Style.brand.opacity(on ? 0.85 : 0))
      }
    }
    .modifier(SmoothScrollPaneEdgeSpot(spot: spot))
    switch edge {
    case .left: strip.frame(width: across, height: Self.size.height - top).offset(y: top)
    case .right:
      strip.frame(width: across, height: Self.size.height - top)
        .offset(x: Self.size.width - across, y: top)
    case .top: strip.frame(width: Self.size.width, height: across)
    case .bottom:
      strip.frame(width: Self.size.width, height: across).offset(y: Self.size.height - across)
    }
  }

  /// 一条边旁边的小签：亮度（太阳）/ 音量（喇叭）
  private func edgeLabel(_ effect: EdgeEffect) -> some View {
    HStack(spacing: 3) {
      Image(systemName: effect == .brightness ? "sun.max.fill" : "speaker.wave.2.fill")
        .font(.system(size: 7, weight: .semibold))
      Text(effect.title).font(.system(size: 7, weight: .medium)).lineLimit(1).fixedSize()
    }
    .foregroundStyle(Style.onBrand)
    .padding(.horizontal, 5)
    .frame(height: 13)
    .background(Style.brand, in: Capsule())
  }

  private static func labelSpot(_ edge: FingerGesture.Edge) -> CGPoint {
    switch edge {
    case .left: CGPoint(x: 30, y: size.height / 2)
    case .right: CGPoint(x: size.width - 30, y: size.height / 2)
    case .top: CGPoint(x: size.width * 0.8, y: 22)
    case .bottom: CGPoint(x: size.width / 2, y: size.height - 16)
    }
  }

  /// 指针（箭头的尖）在哪（travel：从屏幕中间挪到那条边上挪了多少）；上边避开刘海那一截，右边、下边让出箭头自己的大小
  private static func pointer(_ edge: FingerGesture.Edge, at travel: Double) -> CGPoint {
    let target: CGPoint =
      switch edge {
      case .left: CGPoint(x: 2, y: size.height * 0.6)
      case .right: CGPoint(x: size.width - 12, y: size.height * 0.6)
      case .top: CGPoint(x: size.width * 0.84, y: 2)
      case .bottom: CGPoint(x: size.width * 0.62, y: size.height - 16)
      }
    let start = CGPoint(x: size.width * 0.55, y: size.height * 0.6)
    return CGPoint(
      x: start.x + (target.x - start.x) * travel + 5, y: start.y + (target.y - start.y) * travel + 7
    )
  }
}

/// 指着某一条边时只描它（别的边不挂）；指着「屏幕边上的滚轮」那一行时四条都挂
private struct SmoothScrollPaneEdgeSpot: ViewModifier {
  let spot: SmoothScrollPane.Spot?

  func body(content: Content) -> some View {
    if let spot { content.paneSpot(spot) } else { content }
  }
}

/// 一页文章（写实的假内容：标题、几段字、一张照片，后面再来一遍，滚得动）
private struct PaneArticle: View {
  var body: some View {
    VStack(alignment: .leading, spacing: 5) {
      ForEach(0..<2, id: \.self) { _ in
        Text("星空摄影入门").font(.system(size: 9, weight: .bold))
        paragraph("找一个没有光污染的地方，月亮越小越好。")
        PanePhoto().frame(height: 52).clipShape(
          RoundedRectangle(cornerRadius: 3, style: .continuous))
        paragraph("光圈开到最大，快门 15 到 25 秒，ISO 从 1600 试起。")
        paragraph("对焦用手动，把最亮的那颗星放大到最小的一个点。")
      }
    }
    .padding(.horizontal, 9)
    .padding(.vertical, 8)
  }

  private func paragraph(_ text: LocalizedStringResource) -> some View {
    Text(text).font(.system(size: 6.5)).foregroundStyle(.secondary)
      .fixedSize(horizontal: false, vertical: true)
  }
}

/// 滚动轨迹：拨三格，横着是时间、竖着是滚了多远（往下画）；tau 是 0 = 一格一跳，不是 0 = 每一格照 1 − e^(−t/τ) 滑过去
nonisolated struct SmoothScrollPaneTrack: Shape {
  let tau: Double

  /// 拨一格隔多久（秒），画多长的时间
  static let interval = 0.26
  static let span = 1.5

  func path(in rect: CGRect) -> Path {
    var path = Path()
    let samples = 90
    for index in 0...samples {
      let time = Self.span * Double(index) / Double(samples)
      let point = CGPoint(
        x: rect.minX + rect.width * time / Self.span,
        y: rect.minY + rect.height * Self.position(at: time, tau: tau))
      if index == 0 { path.move(to: point) } else { path.addLine(to: point) }
    }
    return path
  }

  /// 这一刻滚了多远（0 … 1，拨满三格是 1）
  static func position(at time: Double, tau: Double) -> Double {
    (0..<3).reduce(0) { sum, notch in
      let since = time - interval * Double(notch)
      guard since >= 0 else { return sum }
      return sum + (tau > 0 ? 1 - exp(-since / tau) : 1) / 3
    }
  }

  /// 拨了几格时描到哪（路径长短的大致比例：按时间算，拨完一格再留 3τ 滑完）
  static func progress(notches: Int, tau: Double) -> Double {
    guard notches > 0 else { return 0 }
    if notches >= 3 { return 1 }
    return min((interval * Double(notches - 1) + max(3 * tau, 0.02)) / span, 1)
  }
}

/// 刘海上亮度 / 音量那一条（摆出来的岛，同刘海岛页）：拨一格涨一档，在同一座岛上换
private struct SmoothScrollPaneLevel: View {
  let effect: EdgeEffect
  let fraction: Double
  @State private var island = Island(
    showing: nil, geometry: IslandPane.geometry, drawnNotch: true, idleNotch: true)

  var body: some View {
    IslandPaneMount(island: island)
      .onAppear { show() }
      .onChange(of: fraction) { show() }
  }

  private func show() {
    island.showLevel(
      Island.Level(
        kind: effect == .brightness ? .brightness : .volume, fraction: min(fraction, 1),
        stay: .seconds(3600)))
  }
}
