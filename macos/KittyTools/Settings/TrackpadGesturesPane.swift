// 设置 › 触控板手势在右边演示窗格里的画面（2026-12-18 右侧窗格推到全部页；骨架在 SettingsDemoPane.swift，共用小件在 PaneParts.swift）。
// 上面一小块屏幕、下面一块触控板（同笔记本：屏幕在上、手在下）。手势本身是过程，停在行上循环演：手指悬着 → 落下（点一下外扩一圈、
// 点两下两圈、按住走满一圈环、边缘顺着边滑过去）→ 抬起，屏幕上出它做的事——Kitty 的功能、启动器命令是那块面板（剪贴板历史画成
// 真样子的几条，别的画它的色块和名字）、发快捷键是键帽、系统动作是系统的样子；边缘的亮度 / 音量在顶上涨一截、切换 App 一排真图标
// 里选中的往后走、快进快退进度往前走；没设的屏幕上一圈虚线「还没设」；只在某个 App 里的，屏幕上摆着那个 App 的窗口。
// 一组的标题（三指、四指、五指、角落、边缘滑动）演这一组的第一种；组里每一行（detail「g:<手势>」「edge:<边>」）演它自己。
// 手指落在哪、边缘从哪滑到哪的那组数在 points / ends；行上读屏的「怎么做」是 Shown.hint（设置页的行挂它）。
// 「高级…」里的行照旧在 ⓘ 里演（TrackpadEdgeDemos）。一切是摆出来的：不读触控板、不发键、不写偏好。

import SwiftUI

struct TrackpadGesturesPane: View {
  let item: SettingsItem?
  /// 组里的哪一行：「g:4.tap」「edge:left」
  let detail: String?
  /// 过程演到第几步（SettingsPaneCard 给）
  let step: Int
  @AppStorage(Prefs.trackpadGestureBindings) private var text = TrackpadGestureBindings.defaultText
  @AppStorage(FingerGesture.Edge.left.effectKey) private var leftEdge = EdgeEffect.off.rawValue
  @AppStorage(FingerGesture.Edge.right.effectKey) private var rightEdge = EdgeEffect.off.rawValue
  @AppStorage(FingerGesture.Edge.top.effectKey) private var topEdge = EdgeEffect.off.rawValue
  @AppStorage(FingerGesture.Edge.bottom.effectKey) private var bottomEdge = EdgeEffect.off.rawValue
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  enum Spot: Hashable { case pad, result }

  private static let size = SettingsPaneCard.picture
  /// 上面那块屏幕多高
  private static let screen: CGFloat = 104
  /// 触控板的框
  private static let pad = CGRect(x: 66, y: 111, width: 124, height: 66)

  /// 演的是哪一种
  enum Shown: Hashable {
    case gesture(TrackpadGesture)
    case edge(FingerGesture.Edge)
  }

  /// 组里一行的 detail
  static func detail(_ gesture: TrackpadGesture) -> String { "g:" + gesture.key }
  static func detail(_ edge: FingerGesture.Edge) -> String { "edge:" + edge.rawValue }

  /// 这一行演哪一种：组里的行演它自己，组的标题演这一组的第一种（边缘滑动是第一条开着的边，都关着演左边）
  static func shown(_ item: SettingsItem?, detail: String?, firstEdge: FingerGesture.Edge = .left)
    -> Shown?
  {
    if let detail, detail.hasPrefix("g:"), let gesture = TrackpadGesture(key: detail.dropFirst(2)) {
      return .gesture(gesture)
    }
    if let detail, detail.hasPrefix("edge:"),
      let edge = FingerGesture.Edge(rawValue: String(detail.dropFirst(5)))
    {
      return .edge(edge)
    }
    return switch item {
    case .trackpadThreeFingers?: .gesture(TrackpadGesture(fingers: 3, kind: .tap))
    case .trackpadFourFingers?: .gesture(TrackpadGesture(fingers: 4, kind: .tap))
    case .trackpadFiveFingers?: .gesture(TrackpadGesture(fingers: 5, kind: .tap))
    case .trackpadCorners?: .gesture(TrackpadGesture(corner: .topLeft, kind: .tap))
    case .trackpadEdges?: .edge(firstEdge)
    default: nil
    }
  }

  // MARK: 每一行怎么讲

  static func point(_ item: SettingsItem?, detail: String?) -> PanePoint {
    guard let shown = shown(item, detail: detail) else {
      return PanePoint(
        title: "触控板手势现在的样子", note: "停在左边任意一行上，这里就演给你看那个手势怎么做、做什么。")
    }
    let group = detail == nil
    switch shown {
    case .gesture(let gesture):
      let beats =
        switch gesture.kind {
        case .tap: [700, 300, 2000]
        case .doubleTap: [700, 450, 2000]
        case .hold: [700, Int(FingerGesture.holdDuration * 1000) + 100, 2000]
        }
      if group {
        return PanePoint(
          spot: Spot.pad, tag: gesture.source.isCorner ? "角落" : groupTitle(gesture.fingers ?? 3),
          note: groupNote(gesture), beats: beats)
      }
      return PanePoint(
        title: gesture.fullTitle, spot: Spot.result, tag: gesture.fullTitle, note: hint(gesture),
        beats: beats)
    case .edge(let edge):
      return PanePoint(
        title: group ? nil : edge.title, spot: group ? Spot.pad : Spot.result,
        tag: group ? "边缘滑动" : edge.title,
        note: group ? "一根手指从触控板的一条边上落下、顺着边滑：往上、往右是加，往下、往左是减。" : hint(edge),
        beats: [700, 1500, 2000])
    }
  }

  private static func groupTitle(_ fingers: Int) -> LocalizedStringResource {
    switch fingers {
    case 3: "三指"
    case 4: "四指"
    default: "五指"
    }
  }

  private static func fingersName(_ fingers: Int) -> String {
    switch fingers {
    case 3: String(localized: "三根手指")
    case 4: String(localized: "四根手指")
    default: String(localized: "五根手指")
    }
  }

  private static func groupNote(_ gesture: TrackpadGesture) -> LocalizedStringResource {
    guard let fingers = gesture.fingers else {
      return "用一根手指在触控板最角上轻点或者轻点两下，四个角各能设一件事。"
    }
    let name = fingersName(fingers)
    return "\(name)同时轻点、轻点两下或者按住不动，各能设一件事。"
  }

  /// 这个手势怎么做（同页上读屏的提示）
  private static func hint(_ gesture: TrackpadGesture) -> LocalizedStringResource {
    switch gesture.source {
    case .fingers(let count):
      let fingers = fingersName(count)
      return switch gesture.kind {
      case .tap: "\(fingers)同时在触控板上轻点一下"
      case .doubleTap: "\(fingers)同时在触控板上快速轻点两下"
      case .hold: "\(fingers)同时按在触控板上不动，约半秒"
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
        ? "一根手指在触控板\(place)的最边上快速轻点两下" : "一根手指在触控板\(place)的最边上轻点一下"
    }
  }

  private static func hint(_ edge: FingerGesture.Edge) -> LocalizedStringResource {
    switch edge {
    case .left: "一根手指落在触控板的左边上，顺着这条边上下滑"
    case .right: "一根手指落在触控板的右边上，顺着这条边上下滑"
    case .top: "一根手指落在触控板的上边上，顺着这条边左右滑"
    case .bottom: "一根手指落在触控板的下边上，顺着这条边左右滑"
    }
  }

  // MARK: 画面

  private var bindings: TrackpadGestureBindings { TrackpadGestureBindings(text: text) }

  private func effect(_ edge: FingerGesture.Edge) -> EdgeEffect {
    let stored =
      switch edge {
      case .left: leftEdge
      case .right: rightEdge
      case .top: topEdge
      case .bottom: bottomEdge
      }
    return EdgeEffect(rawValue: stored) ?? .off
  }

  /// 第一条开着的边（都关着是左边）
  private var firstEdge: FingerGesture.Edge {
    FingerGesture.Edge.allCases.first { effect($0) != .off } ?? .left
  }

  /// 演的这一种（没停在哪一行时：四指轻点，新装唯一设了的）
  private var shown: Shown {
    Self.shown(item, detail: detail, firstEdge: firstEdge)
      ?? .gesture(TrackpadGesture(fingers: 4, kind: .tap))
  }

  /// 演到哪一步（没停在行上时画最后一步）
  private var phase: Int { Self.shown(item, detail: detail) == nil ? 2 : min(step, 2) }

  var body: some View {
    ZStack(alignment: .topLeading) {
      screen
      palmRest
      trackpad
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    .animation(reduceMotion ? nil : Style.Motion.settle.curve, value: changes)
    .accessibilityHidden(true)
  }

  private var changes: [String] { [text, leftEdge, rightEdge, topEdge, bottomEdge] }

  // MARK: 屏幕

  private var screen: some View {
    let size = CGSize(width: Self.size.width, height: Self.screen)
    return ZStack(alignment: .topLeading) {
      PaneDesk(size: size)
      appWindow
      Group {
        switch shown {
        case .gesture(let gesture): gestureResult(gesture)
        case .edge(let edge): edgeResult(effect(edge))
        }
      }
      .frame(width: size.width, height: size.height - PaneDesk<EmptyView>.menuBar)
      .offset(y: PaneDesk<EmptyView>.menuBar)
      // 指针一直不动：手势不挪指针，边缘滑着时也钉在原处
      DemoPointer().position(x: size.width * 0.86, y: size.height * 0.42)
    }
    .frame(width: size.width, height: size.height)
    .clipped()
  }

  /// 只在某个 App 里做的：摆着那个 App 的窗口（标题栏左边它的图标）
  @ViewBuilder private var appWindow: some View {
    if case .gesture(let gesture) = shown, let app = bindings.apps[gesture] {
      PaneWindow(
        title: Text(verbatim: AppIcons.name(for: app) ?? app), size: CGSize(width: 150, height: 74)
      ) {
        Color.clear
      }
      .overlay(alignment: .topLeading) {
        PaneAppIcon(bundle: app, symbol: "app", color: .gray).frame(width: 9, height: 9)
          .offset(x: 22, y: 2)
      }
      .offset(x: 18, y: 18)
      .paneDim(in: [])
    }
  }

  /// 手势做的事：抬手以后出来（长按在按着时就做了）
  @ViewBuilder private func gestureResult(_ gesture: TrackpadGesture) -> some View {
    let done = phase >= 2 || (gesture.kind == .hold && phase >= 1)
    let target = bindings[gesture]
    VStack(spacing: 4) {
      Group {
        if let target, done {
          result(target)
            .transition(.scale(scale: 0.9).combined(with: .opacity))
        } else if target == nil {
          Text("还没设").font(.system(size: 7)).foregroundStyle(.secondary)
            .frame(width: 110, height: 40)
            .overlay(PaneGhost(radius: 6))
        } else {
          Color.clear.frame(width: 110, height: 40)
        }
      }
      .paneSpot(Spot.result)
      if let app = bindings.apps[gesture], target != nil {
        Text("只在「\(AppIcons.name(for: app) ?? app)」里")
          .font(.system(size: 6)).foregroundStyle(.secondary)
          .padding(.horizontal, 5).frame(height: 11)
          .background(.regularMaterial, in: Capsule())
      }
    }
    .animation(Style.Motion.pop.curve, value: done)
    .frame(maxWidth: .infinity, maxHeight: .infinity)
  }

  @ViewBuilder private func result(_ target: TrackpadGestureTarget) -> some View {
    switch target {
    case .action(.clipboard):
      clipboardPanel
    case .action(let action):
      card(
        KindTile(symbol: action.symbol, color: action.color, size: 16),
        Text(verbatim: action.rowTitle))
    case .command(let id):
      card(
        KindTile(
          symbol: HotKeyAction.launcher.symbol, color: HotKeyAction.launcher.color, size: 16),
        Text(verbatim: LauncherModel.commandTitle(id)))
    case .keys(let key?):
      HStack(spacing: 2) {
        ForEach(Array(key.display.enumerated()), id: \.offset) {
          PaneKey(text: String($0.element), primary: true)
        }
      }
      .padding(7)
      .background(Self.hud, in: RoundedRectangle(cornerRadius: 8, style: .continuous))
    case .keys(nil):
      Text("还没录快捷键").font(.system(size: 7)).foregroundStyle(.secondary)
        .frame(width: 110, height: 40).overlay(PaneGhost(radius: 6))
    case .system(let action):
      VStack(spacing: 3) {
        Image(systemName: Self.symbol(of: action)).font(.system(size: 15, weight: .medium))
        Text(plain: action.title).font(.system(size: 5.5)).lineLimit(1)
      }
      .foregroundStyle(.white)
      .frame(width: 58, height: 44)
      .background(Self.hud, in: RoundedRectangle(cornerRadius: 9, style: .continuous))
    }
  }

  private static let hud = Color.black.opacity(0.72)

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

  /// 一块面板：它的色块和名字
  private func card(_ tile: some View, _ title: Text) -> some View {
    HStack(spacing: 5) {
      tile
      title.font(.system(size: 7.5, weight: .semibold)).lineLimit(1)
    }
    .padding(.horizontal, 8)
    .frame(height: 30)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 8, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 8, style: .continuous).hairlineBorder())
    .shadow(color: .black.opacity(0.2), radius: 5, y: 2)
  }

  /// 剪贴板历史：搜索框和几条真样子的记录
  private var clipboardPanel: some View {
    let rows: [(String, Text)] = [
      ("com.apple.Notes", Text("下周三上午 10 点评审会议")),
      ("com.apple.Safari", Text(verbatim: "https://developer.apple.com/swift")),
      ("com.apple.Terminal", Text(verbatim: "swift build -c release")),
    ]
    return VStack(alignment: .leading, spacing: 2) {
      HStack(spacing: 3) {
        Image(systemName: "magnifyingglass").font(.system(size: 6))
        Text("搜索剪贴板").font(.system(size: 6))
      }
      .foregroundStyle(.tertiary)
      .padding(.horizontal, 4)
      .frame(maxWidth: .infinity, minHeight: 11, alignment: .leading)
      .background(Style.inputFill, in: RoundedRectangle(cornerRadius: 3, style: .continuous))
      ForEach(rows.indices, id: \.self) { index in
        HStack(spacing: 3) {
          PaneAppIcon(bundle: rows[index].0, symbol: "doc", color: .gray).frame(width: 8, height: 8)
          rows[index].1.font(.system(size: 6)).lineLimit(1)
          Spacer(minLength: 0)
        }
        .padding(.horizontal, 3)
        .frame(height: 11)
        .background(
          RoundedRectangle(cornerRadius: 3, style: .continuous).fill(
            index == 0 ? Style.selectedFill : .clear))
      }
    }
    .padding(5)
    .frame(width: 132)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 8, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 8, style: .continuous).hairlineBorder())
    .shadow(color: .black.opacity(0.22), radius: 6, y: 2)
  }

  /// 边缘滑动做的：跟着手指滑过去走一截
  @ViewBuilder private func edgeResult(_ effect: EdgeEffect) -> some View {
    let slid = phase >= 1
    Group {
      switch effect {
      case .brightness, .volume:
        DemoLevel(effect: effect, level: slid ? 0.8 : 0.35)
          .scaleEffect(0.8)
          .frame(width: 124, height: 20)
      case .switchApps:
        switchApps(chosen: slid ? 3 : 0)
      case .seek:
        seek(progress: slid ? 0.7 : 0.3)
      case .off:
        Text("关着").font(.system(size: 7)).foregroundStyle(.secondary)
          .frame(width: 110, height: 40).overlay(PaneGhost(radius: 6))
      }
    }
    .animation(Style.Curve.edgeSlide, value: slid)
    .paneSpot(Spot.result)
    // 亮度、音量那一条在顶上（同刘海岛上的）
    .padding(.top, effect == .brightness || effect == .volume ? 6 : 0)
    .frame(
      maxWidth: .infinity, maxHeight: .infinity,
      alignment: effect == .brightness || effect == .volume ? .top : .center)
  }

  private func switchApps(chosen: Int) -> some View {
    let bundles = [
      "com.apple.finder", "com.apple.Safari", "com.apple.Notes", "com.apple.mail",
      "com.apple.Music",
    ]
    return HStack(spacing: 4) {
      ForEach(bundles.indices, id: \.self) { index in
        PaneAppIcon(bundle: bundles[index], symbol: "app", color: .gray)
          .frame(width: 18, height: 18)
          .padding(2.5)
          .background(
            RoundedRectangle(cornerRadius: 5, style: .continuous).fill(
              .white.opacity(index == chosen ? 0.3 : 0)))
      }
    }
    .padding(4)
    .background(Self.hud, in: RoundedRectangle(cornerRadius: 9, style: .continuous))
  }

  private func seek(progress: Double) -> some View {
    ZStack(alignment: .bottom) {
      PanePhoto().opacity(0.8)
      Image(systemName: "play.fill").font(.system(size: 14)).foregroundStyle(.white.opacity(0.85))
        .frame(maxHeight: .infinity)
      GeometryReader { bar in
        Capsule().fill(.white.opacity(0.3))
          .overlay(alignment: .leading) {
            Capsule().fill(.white).frame(width: bar.size.width * progress)
          }
      }
      .frame(height: 2.5)
      .padding(.horizontal, 8)
      .padding(.bottom, 6)
    }
    .frame(width: 130, height: 70)
    .background(.black)
    .clipShape(RoundedRectangle(cornerRadius: 5, style: .continuous))
  }

  // MARK: 触控板

  /// 笔记本的手托：屏幕下面一块浅色台面
  private var palmRest: some View {
    LinearGradient(
      colors: [Color(nsColor: .windowBackgroundColor), Color.primary.opacity(0.08)],
      startPoint: .top, endPoint: .bottom
    )
    .frame(width: Self.size.width, height: Self.size.height - Self.screen)
    .overlay(alignment: .top) { Rectangle().fill(Color.primary.opacity(0.15)).frame(height: 0.5) }
    .offset(y: Self.screen)
  }

  private var trackpad: some View {
    let pad = Self.pad
    let shape = RoundedRectangle(cornerRadius: 7, style: .continuous)
    return ZStack(alignment: .topLeading) {
      shape.fill(Color.primary.opacity(0.04))
      zone(pad.size)
      fingers(pad.size)
    }
    .frame(width: pad.width, height: pad.height)
    .clipShape(shape)
    .overlay(shape.strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 1.2))
    .paneSpot(Spot.pad)
    .offset(x: pad.minX, y: pad.minY)
  }

  /// 认得到的那一块：角落最角上一小块、边缘顺着边一条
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
      let across: CGFloat = 11
      switch edge {
      case .left: tint.frame(width: across, height: size.height)
      case .right: tint.frame(width: across, height: size.height).offset(x: size.width - across)
      case .top: tint.frame(width: size.width, height: across)
      case .bottom: tint.frame(width: size.width, height: across).offset(y: size.height - across)
      }
    }
  }

  /// 手指：悬着淡、落下变强调色（点一下外扩一圈，点两下两圈，按住走一圈环）、抬起淡回去；边缘那一根顺着边滑过去，后面一道轨迹
  @ViewBuilder private func fingers(_ size: CGSize) -> some View {
    let down = phase == 1
    let slide = phase >= 1 ? 1.0 : 0
    if case .edge(let edge) = shown {
      let (start, end) = Self.ends(edge)
      Path { path in
        path.move(to: CGPoint(x: start.x * size.width, y: start.y * size.height))
        path.addLine(to: CGPoint(x: end.x * size.width, y: end.y * size.height))
      }
      .trim(from: 0, to: slide)
      .stroke(Style.brand.opacity(0.45), style: StrokeStyle(lineWidth: 6, lineCap: .round))
      .animation(Style.Curve.edgeSlide, value: slide)
    }
    ForEach(Array(Self.points(shown, slide: slide).enumerated()), id: \.offset) {
      _, point in
      finger(down: down)
        .position(x: point.x * size.width, y: point.y * size.height)
        .animation(Style.Curve.edgeSlide, value: slide)
    }
  }

  private func finger(down: Bool) -> some View {
    let kind: TrackpadGesture.Kind? =
      if case .gesture(let gesture) = shown { gesture.kind } else { nil }
    let diameter: CGFloat = 9
    return ZStack {
      // 点下去外扩的圈：点一下一圈、点两下两圈（抬起以后还留着淡淡的）
      if phase >= 1, kind == .tap || kind == .doubleTap {
        ForEach(kind == .doubleTap ? [0.35, 0.8] : [0.6], id: \.self) { spread in
          Circle().strokeBorder(Style.brand, lineWidth: 1.2)
            .frame(width: diameter, height: diameter)
            .scaleEffect(1 + 1.2 * spread)
            .opacity((1 - spread * 0.6) * (down ? 0.9 : 0.4))
        }
      }
      if kind == .hold {
        Circle().trim(from: 0, to: phase >= 1 ? 1 : 0)
          .stroke(Style.brand, style: StrokeStyle(lineWidth: 1.4, lineCap: .round))
          .rotationEffect(.degrees(-90))
          .frame(width: diameter + 7, height: diameter + 7)
          .opacity(phase >= 1 ? 1 : 0)
          .animation(Style.Curve.holdRing, value: phase)
      }
      Circle()
        .fill(down ? Style.brand : DemoFinger.fill)
        .overlay(Circle().strokeBorder(down ? .white : DemoFinger.line, lineWidth: 1))
        .frame(width: diameter, height: diameter)
        .opacity(phase == 0 ? 0.4 : phase >= 2 ? 0.55 : 1)
        .scaleEffect(down ? 1 : 1.1)
    }
  }

  /// 手指落在哪（归一化，y 往下）：三到五指排成一道弧（五指的拇指在左下），角落那一根在最角上，边缘那一根顺着边走到 slide
  static func points(_ shown: Shown, slide: Double = 0) -> [CGPoint] {
    switch shown {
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
}

extension TrackpadGesturesPane.Shown {
  /// 读屏的提示：这一行的手势怎么做（窗格不进读屏）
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
