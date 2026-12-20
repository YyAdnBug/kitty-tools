// 设置 › 启动台页头下面的演示（2026-12-09，触控板手势演示拍板页 https://claude.ai/artifact/XLCHCdxqGgpdwTLaQzbaGZ 里推荐的
// 「以后也做」之一，用户「把这个也做了」）：怎么打开它。两段——
// 捏合：左边触控板上拇指和另外三根（五指捏合是四根）手指一起往中间捏，右边小屏幕上启动台跟着手指一点点浮出来；松手停一会儿，
// 再张开、启动台跟着收起。捏多深跟着「灵敏度」（越紧捏得越深）；手势关着时照样演，字是灰的「… · 关着」。
// 屏幕角：触控板上一根手指往那个角的方向滑，屏幕上的指针跟着推到角上，角亮一下、停 `LaunchpadCorner.dwell`（同真的）启动台打开；没设角时拿左上角演。
// 打开这一页先演一遍（捏合，设了角再演角），演完停在捏合的静止帧；停在「触控板手势」「灵敏度」那两行演捏合，停在「屏幕角」演角，
// 改了这几行当场演一遍。舞台外框、手指、小屏幕和「停在哪一行」是几块演示共用的（Settings/DemoStage.swift，规矩写在那里）。
// 2026-12-17「设置的演示」第 8 批补上这一页别的行（左边换成那一行手上的东西）：启动台图标（程序坞里多一个图标、点它打开）、
// 滚轮平滑翻页（拨一格滑过去 / 直接跳过去）、按键（方向键挪选中）、一页几列几行（网格照设的数重排）、顶上一排常用的 App、
// 隐藏的 App（标上、拿掉，别的补上来）、从系统启动台导入（空格子里排上原来的页和文件夹）、恢复默认排列（打乱的排回去）。
// 小屏幕上的启动台（LaunchpadSketch）照设的列数、行数、常用那一排画；插件介绍页也放这块舞台，轮着演几段。

import SwiftUI

/// 演哪一段
enum LaunchpadDemoScene: Hashable {
  case pinch, corner
  /// 第 8 批补的那几行
  case dock, smoothPaging, keys, grid, frequent, hidden, importSystem, reset

  /// 插件介绍页轮着演的几段
  static let sample: [Self] = [.pinch, .grid, .frequent, .dock]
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
  /// 第 8 批那几段的一拍：0 起始，1 手上那一下，2 结果，3 后续（程序坞里点了图标）
  var beat = 2
  /// 翻到第几页（0 … 1，平滑翻页）
  var page = 0.0

  /// 减弱动态效果时、没停在行上时的那一张：捏拢 / 推到角上，启动台开着；别的几段是结果那一拍
  static func still(_ scene: LaunchpadDemoScene) -> Self {
    switch scene {
    case .pinch: Self(fingers: .down, squeeze: 1, open: 1)
    case .corner: Self(fingers: .down, open: 1, travel: 1, glow: true)
    case .dock: Self(beat: 2)
    case .smoothPaging: Self(open: 1, beat: 2, page: 1)
    // 隐藏：摆标上的那一拍（拿掉以后看不出少了谁）
    case .hidden: Self(open: 1, beat: 1)
    default: Self(open: 1, beat: 2)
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
  @AppStorage(Prefs.launchpadColumns) private var columns = 7
  @AppStorage(Prefs.launchpadRows) private var rows = 5
  @AppStorage(Prefs.launchpadFrequentRow) private var frequentRow = false
  @AppStorage(Prefs.launchpadSmoothPaging) private var smoothPaging = false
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
    let values = [
      gesture, sense, corner, "\(columns)", "\(rows)", "\(frequentRow)", "\(smoothPaging)",
    ]
    if let staged {
      return .init(
        scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .pinch, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.pinch], loops: false, token: nil, values: values, animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      device
        .animation(Style.Motion.pop.curve, value: frame.beat)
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

  // MARK: 左边

  @ViewBuilder private var device: some View {
    switch shown {
    case .pinch, .corner: DemoTrackpad { size in trackpad(size) }
    case .dock:
      ZStack(alignment: .bottomTrailing) {
        KindTile(symbol: SettingsPage.launchpad.symbol, color: Style.Family.launchpad, size: 44)
        Image(systemName: "plus.circle.fill")
          .font(.system(size: 18, weight: .semibold))
          .foregroundStyle(frame.beat >= 1 ? Style.brand : .secondary)
          .background(Circle().fill(Color(nsColor: .controlBackgroundColor)).padding(1))
          .scaleEffect(frame.beat == 1 ? 1.2 : 1)
          .offset(x: 7, y: 7)
      }
    case .smoothPaging: LaunchpadDemoMouse(rolling: frame.beat == 1)
    case .keys: DemoKeyCombo(keys: ["→"], held: frame.beat % 2 == 1, lit: frame.beat % 2 == 1)
    case .grid:
      let shownGrid = grid
      HStack(spacing: 6) {
        Image(systemName: "square.grid.3x3.fill")
          .font(.system(size: 22))
          .foregroundStyle(Style.Family.launchpad)
        LaunchpadDemoNumber(value: shownGrid.columns)
        Image(systemName: "multiply").font(.system(size: 9, weight: .bold)).foregroundStyle(
          .secondary)
        LaunchpadDemoNumber(value: shownGrid.rows)
      }
    case .frequent:
      HStack(spacing: 10) {
        Image(systemName: "clock.arrow.circlepath")
          .font(.system(size: 24, weight: .medium))
          .foregroundStyle(frequentRow ? Style.brand : .secondary)
        DemoToggleIndicator(isOn: frequentRow)
      }
    case .hidden:
      Image(systemName: "eye.slash.fill")
        .font(.system(size: 18, weight: .semibold))
        .foregroundStyle(frame.beat >= 1 ? Style.onBrand : .secondary)
        .frame(width: 40, height: 40)
        .background(Circle().fill(frame.beat >= 1 ? Style.brand : Color.primary.opacity(0.08)))
    case .importSystem:
      HStack(spacing: 8) {
        KindTile(symbol: "square.grid.3x3.fill", color: Color(nsColor: .systemGray), size: 32)
        Image(systemName: "arrow.right")
          .font(.system(size: 12, weight: .bold))
          .foregroundStyle(frame.beat >= 1 ? Style.brand : .secondary)
        KindTile(symbol: SettingsPage.launchpad.symbol, color: Style.Family.launchpad, size: 32)
      }
    case .reset:
      DemoKey(held: frame.beat == 1, lit: frame.beat == 1) {
        Image(systemName: "arrow.counterclockwise")
          .font(.system(size: 16, weight: .semibold))
          .frame(width: 44, height: 34)
      }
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
    case .dock:
      return .demoCaption(String(localized: "添加到程序坞"), result: String(localized: "点图标打开启动台"))
    case .smoothPaging:
      return .demoCaption(
        String(localized: "拨一格滚轮"),
        result: smoothPaging ? String(localized: "平滑翻到下一页") : String(localized: "直接跳到下一页"))
    case .keys:
      return .demoCaption(String(localized: "按方向键"), result: String(localized: "挪选中，到边翻页"))
    case .grid:
      return .demoCaption(
        String(localized: "改成一页 \(columns) 列 \(rows) 行"), result: String(localized: "图标跟着重排"))
    case .frequent:
      return .demoCaption(
        String(localized: "顶上一排常用的 App"),
        result: frequentRow ? String(localized: "用得多的排在最上面") : nil, unset: .off)
    case .hidden:
      return .demoCaption(String(localized: "放进隐藏的 App"), result: String(localized: "启动台里不显示"))
    case .importSystem:
      return .demoCaption(
        String(
          localized: "launchpad.demo.import", defaultValue: "从系统启动台导入",
          comment: "短说法：设置 › 启动台演示里那句说明的前一半（从系统启动台导入）"), result: String(localized: "页和文件夹照旧"))
    case .reset:
      return .demoCaption(
        String(
          localized: "launchpad.demo.reset", defaultValue: "恢复默认排列",
          comment: "短说法：设置 › 启动台演示里那句说明的前一半（恢复默认排列）"), result: String(localized: "系统 App 排在前面"))
    }
  }

  // MARK: 启动台怎么排

  /// 这一刻画几列几行：一页几列几行那一段先摆改之前的（多一列，到头了少一列），再换成设的
  private var grid: (columns: Int, rows: Int) {
    guard shown == .grid, frame.beat == 0 else { return (columns, rows) }
    let choices = Prefs.launchpadColumnChoices
    return (columns < choices.upperBound ? columns + 1 : columns - 1, rows)
  }

  /// 小屏幕上的启动台：照这一段、这一拍摆
  private var sketch: LaunchpadSketch {
    let shownGrid = grid
    var model = LaunchpadSketch(columns: shownGrid.columns, rows: shownGrid.rows)
    model.frequent = frequentRow && !(shown == .frequent && frame.beat == 0)
    model.page = frame.page
    model.pageCurve = smoothPaging ? Style.Curve.launchpadWheel : nil
    var apps = Array(0..<model.count)
    switch shown {
    case .keys: model.selected = (frame.beat + 1) / 2
    case .hidden:
      if frame.beat >= 1 { model.marked = LaunchpadSketch.hiddenSample }
      if frame.beat >= 2 { apps.removeAll { $0 == LaunchpadSketch.hiddenSample } }
    case .importSystem:
      model.folder = LaunchpadSketch.folderSample
      model.placeholders = frame.beat == 0
    case .reset:
      model.systemApps = model.columns
      if frame.beat < 2 { apps = LaunchpadSketch.scrambled(apps) }
    default: break
    }
    model.apps = apps
    return model
  }

  // MARK: 小屏幕

  private var screen: some View {
    ZStack {
      // 启动台盖上来时摆着的窗口让开（同真的）
      DemoDesk(window: 1 - frame.open) { size in
        if shown == .dock { dock(size) }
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
      sketch
        .scaleEffect(1.1 - 0.1 * frame.open)
        .opacity(frame.open)
        .animation(Self.openCurve(shown), value: frame.open)
      GeometryReader { proxy in
        let size = proxy.size
        let (dx, dy) = Self.direction(cornerOption)
        let travel = shown == .corner ? frame.travel : 0
        if shown == .dock {
          // 程序坞那一段：指针挪到新添的图标上点它
          DemoPointer()
            .position(
              x: frame.beat >= 2 ? Self.dockStart(size) + 4 : size.width * 0.6 + 4,
              y: frame.beat >= 2 ? size.height - 9 : size.height * 0.55 + 6
            )
            .animation(Style.Curve.pointerTravel, value: frame.beat)
            .opacity(frame.open < 1 ? 1 : 0)
        } else if shown == .pinch || shown == .corner {
          DemoPointer()
            .position(
              x: size.width * (0.6 + (dx < 0 ? -0.56 : 0.36) * travel) + 4,
              y: size.height * (0.55 + (dy < 0 ? -0.5 : 0.4) * travel) + 6
            )
            .animation(Style.Curve.pointerTravel, value: frame.travel)
        }
      }
    }
  }

  /// 程序坞：几个 App 的色块，添加了以后最左边多一个启动台的图标
  @ViewBuilder private func dock(_ size: CGSize) -> some View {
    let added = frame.beat >= 1
    HStack(spacing: 4) {
      if added {
        KindTile(symbol: SettingsPage.launchpad.symbol, color: Style.Family.launchpad, size: 14)
          .transition(.scale(scale: 0.3).combined(with: .opacity))
      }
      ForEach(0..<5, id: \.self) { index in
        RoundedRectangle(cornerRadius: 3.5, style: .continuous)
          .fill(LaunchpadSketch.colors[(index * 3 + 1) % LaunchpadSketch.colors.count].gradient)
          .frame(width: 14, height: 14)
      }
    }
    .padding(.horizontal, 5)
    .frame(height: 20)
    .background(.white.opacity(0.35), in: RoundedRectangle(cornerRadius: 6, style: .continuous))
    .animation(Style.Motion.pop.curve, value: added)
    // 启动台盖上来时程序坞让开（同真的）
    .opacity(1 - frame.open)
    .position(x: size.width / 2, y: size.height - 12)
  }

  /// 程序坞最左边那一格的中心（指针去点它）
  private static func dockStart(_ size: CGSize) -> CGFloat {
    // 6 格 14 宽、间距 4、左右各 5：整条 118 宽，居中
    size.width / 2 - 59 + 5 + 7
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
    guard scene == .pinch || scene == .corner else { return await beats(scene) }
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
    default:
      break
    }
    _ = await pause(700)
  }

  /// 第 8 批那几段：启动台开着（程序坞那段先关着），一拍一拍往下走
  private func beats(_ scene: LaunchpadDemoScene) async {
    let pause = LaunchpadDemoFocus.pause
    withTransaction(.instant) {
      frame = LaunchpadDemoFrame(open: scene == .dock ? 0 : 1, beat: 0)
    }
    guard await pause(600) else { return }
    switch scene {
    case .dock:
      frame.beat = 1
      guard await pause(900) else { return }
      frame.beat = 2
      guard await pause(1100) else { return }
      frame.beat = 3
      frame.open = 1
      guard await pause(1800) else { return }
    case .smoothPaging:
      frame.beat = 1
      if smoothPaging {
        frame.page = 1
      } else {
        withTransaction(.instant) { frame.page = 1 }
      }
      guard await pause(500) else { return }
      frame.beat = 2
      guard await pause(1800) else { return }
    case .keys:
      // 按两下 →：每下按下去（单数拍）选中往右挪一格
      for beat in 1...4 {
        frame.beat = beat
        guard await pause(beat % 2 == 1 ? 250 : 650) else { return }
      }
      guard await pause(800) else { return }
    case .grid, .frequent, .importSystem, .reset:
      frame.beat = 1
      guard await pause(scene == .reset || scene == .importSystem ? 500 : 300) else { return }
      frame.beat = 2
      guard await pause(2200) else { return }
    case .hidden:
      frame.beat = 1
      guard await pause(1100) else { return }
      frame.beat = 2
      guard await pause(2000) else { return }
    case .pinch, .corner:
      break
    }
    _ = await pause(500)
  }
}

/// 缩小的启动台：顶上一条搜索框，照设的列数、行数排的 App 图标（色块，一页排满接着下一页），底下翻页点。开着常用那一排时最上面一排是
/// 常用的（下面一条细线），网格往下让一排。图标按编号认：拿掉、换顺序、改列数时滑到新位置（同真的让位，Style.Curve.reflow）
struct LaunchpadSketch: View {
  static let colors: [Color] = [
    .blue, .green, .orange, .pink, .purple, .teal, .red, .yellow, .indigo, .mint, .cyan, .brown,
  ]
  /// 隐藏那一段标上、拿掉的那一个；导入那一段画成文件夹的那一个
  static let hiddenSample = 9
  static let folderSample = 3

  var columns: Int
  var rows: Int
  var frequent = false
  /// 排着的 App（编号，按顺序一页页排）
  var apps: [Int] = []
  /// 翻到第几页（0 … 1）和翻过去用的曲线（nil = 一下跳过去）
  var page = 0.0
  var pageCurve: Animation? = nil
  /// 键盘选中第几个（第一页）
  var selected: Int? = nil
  /// 标上要隐藏的那一个
  var marked: Int? = nil
  /// 画成文件夹的那一个
  var folder: Int? = nil
  /// 只画空格子（导入之前）
  var placeholders = false
  /// 编号小于它的是系统 App（浅灰底的图标，恢复默认那一段排回最前面）
  var systemApps = 0

  init(columns: Int, rows: Int) {
    self.columns = max(1, columns)
    self.rows = max(2, rows)
    apps = Array(0..<count)
  }

  /// 一页放几个（常用那一排占掉一排）
  var capacity: Int { columns * (frequent ? rows - 1 : rows) }
  /// 摆几个：一页多两排（翻页看得出有下一页）；不跟着常用那一排变，编号才对得上
  var count: Int { columns * (rows + 2) }

  /// 打乱的顺序（恢复默认那一段的起点；纯函数，每次一样）
  static func scrambled(_ apps: [Int]) -> [Int] {
    apps.sorted {
      ($0 * 7 + 3) % 11 == ($1 * 7 + 3) % 11 ? $0 < $1 : ($0 * 7 + 3) % 11 < ($1 * 7 + 3) % 11
    }
  }

  var body: some View {
    GeometryReader { proxy in
      let width = proxy.size.width
      let top: CGFloat = 18
      let cellH = (proxy.size.height - 12 - top) / CGFloat(rows)
      let gridWidth = min(width * 0.8, CGFloat(columns) * 30)
      let cellW = gridWidth / CGFloat(columns)
      let left = (width - gridWidth) / 2
      let tile = min(14, cellW * 0.62, cellH * 0.78)
      let gridTop = top + (frequent ? cellH : 0)
      let capacity = max(1, capacity)
      let pages = max(1, (apps.count + capacity - 1) / capacity)
      let center = { (index: Int) -> CGPoint in
        let spot = index % capacity
        return CGPoint(
          x: left + (CGFloat(spot % columns) + 0.5) * cellW
            + (CGFloat(index / capacity) - page) * width,
          y: gridTop + (CGFloat(spot / columns) + 0.5) * cellH)
      }
      ZStack(alignment: .topLeading) {
        Capsule().fill(.white.opacity(0.35)).frame(width: 60, height: 7)
          .position(x: width / 2, y: 9)
        if frequent {
          ForEach(0..<columns, id: \.self) { column in
            RoundedRectangle(cornerRadius: tile * 0.25, style: .continuous)
              .fill(Self.colors[(column * 5 + 2) % Self.colors.count].gradient)
              .frame(width: tile, height: tile)
              .position(x: left + (CGFloat(column) + 0.5) * cellW, y: top + cellH / 2)
          }
          .transition(.opacity)
          Capsule().fill(.white.opacity(0.35)).frame(width: gridWidth, height: 1)
            .position(x: width / 2, y: top + cellH)
            .transition(.opacity)
        }
        if placeholders {
          ForEach(0..<min(capacity, apps.count), id: \.self) { index in
            RoundedRectangle(cornerRadius: tile * 0.25, style: .continuous)
              .strokeBorder(.white.opacity(0.55), style: StrokeStyle(lineWidth: 1, dash: [2, 2]))
              .frame(width: tile, height: tile)
              .position(center(index))
          }
          .transition(.opacity)
        }
        ForEach(Array(apps.enumerated()), id: \.element) { index, app in
          icon(app, tile: tile)
            .opacity(placeholders ? 0 : 1)
            .scaleEffect(placeholders ? 0.4 : 1)
            .position(center(index))
            .transition(.scale(scale: 0.3).combined(with: .opacity))
        }
        if let selected {
          RoundedRectangle(cornerRadius: tile * 0.35, style: .continuous)
            .strokeBorder(Style.brand, lineWidth: 2)
            .frame(width: tile + 6, height: tile + 6)
            .position(center(selected))
            .animation(Style.Motion.snap.curve, value: selected)
        }
        HStack(spacing: 4) {
          ForEach(0..<min(pages, 5), id: \.self) { index in
            Circle().fill(.white.opacity(index == Int(page.rounded()) ? 1 : 0.4))
              .frame(width: 3.5, height: 3.5)
          }
        }
        .position(x: width / 2, y: proxy.size.height - 6)
      }
      .animation(pageCurve, value: page)
      .animation(Style.Curve.reflow, value: apps)
      .animation(Style.Curve.reflow, value: columns)
      .animation(Style.Curve.reflow, value: rows)
      .animation(Style.Curve.reflow, value: frequent)
      .animation(Style.Motion.pop.curve, value: placeholders)
      .animation(Style.Curve.fadeIn, value: marked)
    }
  }

  /// 一个图标：色块；文件夹是半透明的方块里四个小色块；标上要隐藏的那个淡下去、角上一个强调色的眼睛
  @ViewBuilder private func icon(_ app: Int, tile: CGFloat) -> some View {
    let shape = RoundedRectangle(cornerRadius: tile * 0.25, style: .continuous)
    if app == folder {
      shape.fill(.white.opacity(0.4))
        .frame(width: tile, height: tile)
        .overlay {
          LazyVGrid(
            columns: Array(repeating: GridItem(.fixed(tile * 0.3), spacing: tile * 0.1), count: 2),
            spacing: tile * 0.1
          ) {
            ForEach(0..<4, id: \.self) { index in
              RoundedRectangle(cornerRadius: tile * 0.08, style: .continuous)
                .fill(Self.colors[(index * 4 + 1) % Self.colors.count])
                .frame(width: tile * 0.3, height: tile * 0.3)
            }
          }
        }
    } else {
      shape
        .fill(
          app < systemApps
            ? Color(white: 0.94).gradient : Self.colors[app % Self.colors.count].gradient
        )
        .overlay {
          if app < systemApps {
            Circle().fill(Self.colors[app % Self.colors.count])
              .frame(width: tile * 0.45, height: tile * 0.45)
          }
        }
        .frame(width: tile, height: tile)
        .opacity(app == marked ? 0.45 : 1)
        .overlay(alignment: .topTrailing) {
          if app == marked {
            Image(systemName: "eye.slash.fill")
              .font(.system(size: max(6, tile * 0.5), weight: .bold))
              .foregroundStyle(Style.onBrand)
              .padding(2)
              .background(Circle().fill(Style.brand))
              .offset(x: tile * 0.35, y: -tile * 0.35)
              .transition(.scale.combined(with: .opacity))
          }
        }
    }
  }
}

/// 一只鼠标（滚轮平滑翻页那一段）：滚轮上的纹拨一格，拨着时下面一个强调色的箭头
private struct LaunchpadDemoMouse: View {
  let rolling: Bool

  var body: some View {
    // 圆弧圆角：Capsule 默认是连续圆角，竖着描边时上下两端会多出一截横线
    let body = RoundedRectangle(cornerRadius: 22, style: .circular)
    ZStack(alignment: .top) {
      body.fill(Color.primary.opacity(0.04))
        .overlay(body.strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 1.5))
        .overlay(alignment: .top) {
          Rectangle().fill(Color(nsColor: .tertiaryLabelColor)).frame(width: 1, height: 26)
        }
      Capsule(style: .circular)
        .fill(rolling ? Style.brand : DemoFinger.fill)
        .overlay(Capsule(style: .circular).strokeBorder(DemoFinger.line, lineWidth: 1))
        .frame(width: 7, height: 15)
        .offset(y: rolling ? 2 : 0)
        .padding(.top, 9)
      Image(systemName: "chevron.down")
        .font(.system(size: 9, weight: .bold))
        .foregroundStyle(Style.brand)
        .offset(y: 28)
        .opacity(rolling ? 1 : 0)
    }
    .frame(width: 48, height: 76)
    .animation(Style.Motion.snap.curve, value: rolling)
  }
}

/// 一页几列 / 几行那一段左边的数（同设置里那一格的样子：数字 + 上下两个小箭头）
private struct LaunchpadDemoNumber: View {
  let value: Int

  var body: some View {
    HStack(spacing: 4) {
      Text(verbatim: "\(value)")
        .font(.system(size: 15, weight: .semibold, design: .rounded).monospacedDigit())
        .contentTransition(.opacity)  // 不用 numericText：演示循环播，字形缓存只涨不回（Whisker §8）
      VStack(spacing: 1) {
        Image(systemName: "chevron.up")
        Image(systemName: "chevron.down")
      }
      .font(.system(size: 6, weight: .bold))
      .foregroundStyle(.secondary)
    }
    .padding(.horizontal, 7)
    .frame(height: 28)
    .background(
      RoundedRectangle(cornerRadius: 6, style: .continuous).fill(Color(nsColor: .controlColor))
    )
    .overlay(
      RoundedRectangle(cornerRadius: 6, style: .continuous)
        .strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 0.5)
    )
    .animation(Style.Motion.snap.curve, value: value)
  }
}
