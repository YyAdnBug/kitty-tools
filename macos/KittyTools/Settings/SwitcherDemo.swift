// 设置 › 程序坞预览 › 切换窗口 ›「外观与窗口」页头下面的演示，和这一页的大卡、缩略图（2026-12-17「设置的演示」第 1 批，
// mac-whisker/settings.md「设置的演示」）。左边两个键帽（⌥、Tab）按下去，右边一小块屏幕上出切换器——几段：
// 样子（样式、大小、标题、角标、合成一格照设置画，连按 Tab 选中一格格往后挪）；预览所选窗口（开着时选到的那扇在桌面上亮出来、
// 别的变淡）；松开修饰键后（切过去 / 切换器留着）；显示在（两块屏，指针挪到右边那块，切换器出在照设置的那块）；排序（最近用过 →
// 按 App 分组时同一个 App 的挨到一起）；列哪些窗口（别的桌面、别的屏幕、最小化的、没有窗口的 App 那一格闪一下，照设置列 / 不列 /
// 排最后）；不列这些 App（名单里的那个 App 盖上停用、从切换器里拿掉）；出现前等多久（快按一下就松开时闪不闪，按住多久才出来）。
// 停在哪一行演哪一段，改了一行演一遍；打开这一页先演一遍样子和松开后。切换器是摆出来的格子（SwitcherSketch），
// 大卡和缩略图也用它；不读真的窗口、不发键、不写偏好。舞台外框、键帽、小屏幕、「停在哪一行」见 DemoStage.swift。

import SwiftUI

/// 摆出来的切换器：三种样式、按大小缩放、选中那格中性高亮（同真的 Style.selectedFill）
struct SwitcherSketch: View {
  struct Cell: Identifiable, Hashable {
    enum Kind: Hashable { case normal, minimized, otherSpace, otherScreen, windowless }
    let id: Int
    let app: Int
    var kind = Kind.normal
  }

  let look: SwitcherOptions.Look
  var scale: CGFloat = 1
  let cells: [Cell]
  var selected: Int? = nil
  var titles = true
  var badges = true
  var merges = false
  /// 闪一下的那格（列哪些窗口、不列这些 App 的演示）
  var marked: Int? = nil
  /// 盖上停用的那格（不列这些 App）
  var blocked: Int? = nil

  static let colors: [Color] = [
    Color(nsColor: .systemBlue), Color(nsColor: .systemGreen), Color(nsColor: .systemOrange),
    Color(nsColor: .systemPurple), Color(nsColor: .systemPink), Color(nsColor: .systemTeal),
  ]

  /// 摆出来的窗口：0 甲 1 乙 2 甲的第二扇 3 别的桌面上的 4 最小化的（乙）5 别的屏幕上的 6 没有窗口的 App；7 名单里的 App
  static let sample = [
    Cell(id: 0, app: 0), Cell(id: 1, app: 1), Cell(id: 2, app: 0), Cell(id: 3, app: 2),
  ]

  /// 这一组窗口按设置排好、筛好（列哪些窗口、排序）
  static func listed(
    order: SwitcherOptions.Order, spaces: Bool, screens: Bool, tucked: SwitcherOptions.Tucked,
    windowless: Bool
  ) -> [Cell] {
    var cells = [
      Cell(id: 0, app: 0), Cell(id: 1, app: 1), Cell(id: 2, app: 0),
      Cell(id: 3, app: 2, kind: .otherSpace), Cell(id: 4, app: 1, kind: .minimized),
      Cell(id: 5, app: 3, kind: .otherScreen),
    ]
    if windowless { cells.append(Cell(id: 6, app: 4, kind: .windowless)) }
    cells.removeAll {
      ($0.kind == .otherSpace && !spaces) || ($0.kind == .otherScreen && !screens)
        || ($0.kind == .minimized && tucked == .hide)
    }
    if order == .app {
      let apps = cells.map(\.app).reduce(into: [Int]()) { if !$0.contains($1) { $0.append($1) } }
      cells = apps.flatMap { app in cells.filter { $0.app == app } }
    }
    if tucked == .last {
      cells = cells.filter { $0.kind != .minimized } + cells.filter { $0.kind == .minimized }
    }
    return cells
  }

  /// 不缩放时多宽（舞台放不下时整个再缩一点）
  static func width(_ look: SwitcherOptions.Look, count: Int) -> CGFloat {
    switch look {
    case .thumbnails: CGFloat(count) * 38 + 10
    case .icons: CGFloat(count) * 23 + 10
    case .titles: 120
    }
  }

  var body: some View {
    Group {
      switch look {
      case .thumbnails:
        HStack(spacing: 3 * scale) { ForEach(cells) { thumbnail($0) } }
      case .icons:
        HStack(spacing: 3 * scale) {
          ForEach(iconCells, id: \.cell.id) { icon($0.cell, count: $0.count) }
        }
      case .titles:
        VStack(alignment: .leading, spacing: 1.5 * scale) { ForEach(cells) { titleRow($0) } }
      }
    }
    .padding(5 * scale)
    .background(
      RoundedRectangle(cornerRadius: 8 * scale, style: .continuous)
        .fill(.regularMaterial)
        .shadow(color: .black.opacity(0.22), radius: 4 * scale, y: 1.5 * scale)
    )
  }

  /// 合成一格时，选中的那扇所在的 App（它那一格算选中）
  private var selectedApp: Int? {
    guard merges, let selected else { return nil }
    return cells.first { $0.id == selected }?.app
  }

  /// 合成一格时一个 App 一格（记着几扇）
  private var iconCells: [(cell: Cell, count: Int)] {
    guard merges else { return cells.map { ($0, 1) } }
    var seen: [Int: Int] = [:]
    var result: [(cell: Cell, count: Int)] = []
    for cell in cells {
      if let index = seen[cell.app] {
        result[index].count += 1
      } else {
        seen[cell.app] = result.count
        result.append((cell, 1))
      }
    }
    return result
  }

  private func color(_ cell: Cell) -> Color { Self.colors[cell.app % Self.colors.count] }

  private func thumbnail(_ cell: Cell) -> some View {
    VStack(spacing: 2 * scale) {
      Group {
        if cell.kind == .windowless {
          RoundedRectangle(cornerRadius: 2 * scale, style: .continuous)
            .strokeBorder(color(cell), style: StrokeStyle(lineWidth: 1, dash: [2, 1.5]))
        } else {
          ThumbnailBlock(radius: 2 * scale)
            .overlay(alignment: .top) {
              color(cell).frame(height: 3.5 * scale)
                .clipShape(.rect(topLeadingRadius: 2 * scale, topTrailingRadius: 2 * scale))
            }
        }
      }
      .frame(width: 28 * scale, height: 18 * scale)
      .overlay(alignment: .bottomTrailing) { badge(cell) }
      HStack(spacing: 2 * scale) {
        RoundedRectangle(cornerRadius: 1.5 * scale).fill(color(cell))
          .frame(width: 6 * scale, height: 6 * scale)
        if titles {
          Capsule().fill(Color.primary.opacity(0.3)).frame(width: 15 * scale, height: 2 * scale)
        }
      }
    }
    .padding(2.5 * scale)
    .modifier(
      SketchCellState(
        cell: cell, selected: selected, marked: marked, blocked: blocked, scale: scale))
  }

  private func icon(_ cell: Cell, count: Int) -> some View {
    RoundedRectangle(cornerRadius: 4 * scale, style: .continuous)
      .fill(color(cell))
      .frame(width: 16 * scale, height: 16 * scale)
      .overlay(alignment: .topTrailing) {
        if count > 1 {
          Text(verbatim: "\(count)")
            .font(.system(size: 6 * scale, weight: .bold))
            .foregroundStyle(.white)
            .frame(width: 8 * scale, height: 8 * scale)
            .background(Circle().fill(Color(nsColor: .systemRed)))
            .offset(x: 3 * scale, y: -3 * scale)
        }
      }
      .overlay(alignment: .bottomTrailing) { badge(cell) }
      .padding(2.5 * scale)
      .modifier(
        SketchCellState(
          cell: cell, selected: selectedApp == cell.app ? cell.id : selected, marked: marked,
          blocked: blocked, scale: scale))
  }

  private func titleRow(_ cell: Cell) -> some View {
    HStack(spacing: 3 * scale) {
      RoundedRectangle(cornerRadius: 1.5 * scale).fill(color(cell))
        .frame(width: 7 * scale, height: 7 * scale)
      Capsule().fill(Color.primary.opacity(0.35)).frame(width: 58 * scale, height: 2.5 * scale)
      Spacer(minLength: 0)
      Capsule().fill(Color.primary.opacity(0.18)).frame(width: 18 * scale, height: 2 * scale)
    }
    .frame(width: 106 * scale)
    .padding(.horizontal, 3 * scale)
    .padding(.vertical, 2 * scale)
    .modifier(
      SketchCellState(
        cell: cell, selected: selected, marked: marked, blocked: blocked, scale: scale))
  }

  /// 已最小化、在别的桌面、在别的屏幕：右下角一个小灰点（显示角标时）
  @ViewBuilder private func badge(_ cell: Cell) -> some View {
    if badges, cell.kind != .normal, cell.kind != .windowless {
      Circle()
        .fill(Color(nsColor: .secondaryLabelColor))
        .overlay(Circle().strokeBorder(.white, lineWidth: 0.6 * scale))
        .frame(width: 5.5 * scale, height: 5.5 * scale)
        .offset(x: 2 * scale, y: 2 * scale)
    }
  }
}

/// 一格的选中高亮、闪一下、停用、最小化变淡
private struct SketchCellState: ViewModifier {
  let cell: SwitcherSketch.Cell
  let selected: Int?
  let marked: Int?
  let blocked: Int?
  let scale: CGFloat

  func body(content: Content) -> some View {
    let shape = RoundedRectangle(cornerRadius: 4 * scale, style: .continuous)
    content
      .opacity(cell.kind == .minimized ? 0.5 : 1)
      .background(shape.fill(selected == cell.id ? Style.selectedFill : .clear))
      .overlay(shape.strokeBorder(Style.brand, lineWidth: 1.5).opacity(marked == cell.id ? 1 : 0))
      .overlay {
        if blocked == cell.id {
          Image(systemName: "nosign")
            .font(.system(size: 11 * scale, weight: .semibold))
            .foregroundStyle(Color(nsColor: .systemOrange))
            .transition(.scale.combined(with: .opacity))
        }
      }
  }
}

// MARK: 舞台

enum SwitcherDemoScene: Hashable {
  /// 列哪些窗口：哪一行
  enum Filter: Hashable { case spaces, screens, tucked, windowless }

  /// 样子：样式、大小、标题、角标、合成一格
  case look
  case preview, release, screen, order, excluded, delay
  case filter(Filter)

  /// 打开这一页演的
  static let tour: [Self] = [.look, .release]
}

typealias SwitcherDemoFocus = DemoFocus<SwitcherDemoScene>

/// 舞台此刻的样子
struct SwitcherDemoFrame: Equatable {
  var shown = true
  var selected = 1
  /// ⌥ 按着、Tab 按下去那一下
  var held = false
  var tab = false
  /// 切过去之后到最前面的那扇（桌面上描一圈）
  var front: Int?
  /// 排序：还是最近用过的样子（演到一半换成按设置排）
  var recentOrder = false
  /// 显示在：指针挪到右边那块屏了
  var pointerRight = false
  /// 闪一下的那格、盖上停用的那格、名单里那个 App 还在不在
  var marked: Int?
  var blocked: Int?
  var excludedShown = false

  static func still(_ scene: SwitcherDemoScene) -> Self {
    switch scene {
    case .release: Self(shown: true, selected: 2)
    case .screen: Self(shown: true, pointerRight: true)
    case .excluded: Self(excludedShown: false)
    default: Self()
    }
  }
}

struct SwitcherDemo: View {
  /// 截图自检：摆一段的某一样（不演）
  let staged: (scene: SwitcherDemoScene, frame: SwitcherDemoFrame)?
  @Environment(SwitcherDemoFocus.self) private var focus: SwitcherDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @AppStorage(Prefs.dockPreviewSwitcherLook) private var look = SwitcherOptions.Look.thumbnails
  @AppStorage(Prefs.dockPreviewSwitcherMerges) private var merges = false
  @AppStorage(Prefs.dockPreviewSwitcherTitles) private var titles = true
  @AppStorage(Prefs.dockPreviewSwitcherBadges) private var badges = true
  @AppStorage(Prefs.dockPreviewSwitcherDelay) private var delay = 0
  @AppStorage(Prefs.dockPreviewSwitcherPreview) private var preview = false
  @AppStorage(Prefs.dockPreviewSwitcherSize) private var size = SwitcherOptions.Size.auto
  @AppStorage(Prefs.dockPreviewSwitcherScreen) private var screen = SwitcherOptions.Screen.mouse
  @AppStorage(Prefs.dockPreviewSwitcherRelease) private var release = SwitcherOptions.Release.focus
  @AppStorage(Prefs.dockPreviewSwitcherOrder) private var order = SwitcherOptions.Order.recent
  @AppStorage(Prefs.dockPreviewSwitcherSpaces) private var spaces = true
  @AppStorage(Prefs.dockPreviewSwitcherScreens) private var screens = true
  @AppStorage(Prefs.dockPreviewSwitcherTucked) private var tucked = SwitcherOptions.Tucked.last
  @AppStorage(Prefs.dockPreviewSwitcherWindowless) private var windowless = false
  @State private var shown: SwitcherDemoScene
  @State private var frame: SwitcherDemoFrame

  init(staged: (scene: SwitcherDemoScene, frame: SwitcherDemoFrame)? = nil) {
    self.staged = staged
    _shown = State(initialValue: staged?.scene ?? .look)
    _frame = State(initialValue: staged?.frame ?? .still(.look))
  }

  private var play: SwitcherDemoFocus.Play {
    let values = [
      look.rawValue, "\(merges)", "\(titles)", "\(badges)", "\(delay)", "\(preview)", size.rawValue,
      screen.rawValue, release.rawValue, order.rawValue, "\(spaces)", "\(screens)", tucked.rawValue,
      "\(windowless)",
    ]
    if let staged {
      return .init(
        scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .look, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.look], loops: false, token: nil, values: values, animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      HStack(spacing: 8) {
        DemoKey(held: frame.held) {
          Text(verbatim: "⌥").font(.system(size: 15, weight: .medium)).frame(width: 36, height: 30)
        }
        DemoKey(held: frame.tab, lit: frame.tab) {
          Text(verbatim: "Tab").font(.system(size: 12, weight: .medium)).frame(
            width: 56, height: 30)
        }
      }
    } screen: {
      if shown == .screen {
        twoScreens
      } else {
        DemoDesk(window: 0) { size in desk(size) }
      }
    }
    .task(id: play) {
      await SwitcherDemoFocus.run(
        play, focus: focus,
        still: { scene in
          withTransaction(.instant) {
            shown = scene
            frame = staged?.frame ?? .still(scene)
          }
        },
        cycle: { scene in await cycle(scene) })
    }
  }

  // MARK: 画面

  /// 照设置排好的格子（排序那一段先摆最近用过的；不列这些 App 那一段多一个名单里的 App）
  private var cells: [SwitcherSketch.Cell] {
    switch shown {
    case .filter, .order:
      var cells = SwitcherSketch.listed(
        order: frame.recentOrder ? .recent : order, spaces: spaces, screens: screens,
        tucked: tucked, windowless: windowless)
      // 排序那一段不看列哪些窗口：只留桌面上那三扇和最小化的那扇，看得清谁挨着谁
      if shown == .order { cells.removeAll { $0.kind != .normal && $0.kind != .minimized } }
      return cells
    case .excluded:
      return SwitcherSketch.sample + (frame.excludedShown ? [.init(id: 7, app: 5)] : [])
    default:
      return SwitcherSketch.sample
    }
  }

  /// 桌面上摆着的三扇窗口（x、y、宽、高按屏幕的比例）
  private static let windows: [(id: Int, rect: CGRect)] = [
    (0, CGRect(x: 0.06, y: 0.16, width: 0.34, height: 0.5)),
    (1, CGRect(x: 0.32, y: 0.3, width: 0.34, height: 0.52)),
    (2, CGRect(x: 0.58, y: 0.14, width: 0.34, height: 0.48)),
  ]

  /// 「预览所选窗口」开着时选中那扇在桌面上亮出来
  private var highlighted: Int? {
    guard shown == .preview || shown == .look || shown == .release, preview, frame.shown else {
      return nil
    }
    return frame.selected
  }

  private func desk(_ size: CGSize) -> some View {
    ZStack(alignment: .topLeading) {
      ForEach(Self.windows, id: \.id) { window in
        let lit = highlighted == window.id || frame.front == window.id
        ThumbnailBlock(radius: 3)
          .overlay(alignment: .top) {
            SwitcherSketch.colors[window.id == 2 ? 0 : window.id].frame(height: 5)
              .clipShape(.rect(topLeadingRadius: 3, topTrailingRadius: 3))
          }
          .overlay(
            RoundedRectangle(cornerRadius: 3, style: .continuous)
              .strokeBorder(Style.brand, lineWidth: 1.5).opacity(lit ? 1 : 0)
          )
          .frame(width: size.width * window.rect.width, height: size.height * window.rect.height)
          .offset(x: size.width * window.rect.minX, y: size.height * window.rect.minY)
          .opacity(highlighted != nil && highlighted != window.id ? 0.35 : 1)
          .zIndex(lit ? 2 : Double(window.id) / 10)
      }
      switcher(in: size)
        .position(x: size.width / 2, y: size.height * 0.56)
        .zIndex(3)
    }
    .animation(Style.Motion.settle.curve, value: highlighted)
    .animation(Style.Motion.settle.curve, value: frame.front)
  }

  /// 照设置的样子和大小画切换器；屏幕放不下时整个再缩一点
  private func switcher(in size: CGSize) -> some View {
    let cells = cells
    let fit = (size.width - 14) / SwitcherSketch.width(look, count: cells.count)
    return SwitcherSketch(
      look: look, scale: min(sizeScale(count: cells.count), fit), cells: cells,
      selected: frame.selected, titles: titles, badges: badges, merges: merges && shown != .order,
      marked: frame.marked, blocked: frame.blocked
    )
    .opacity(frame.shown ? 1 : 0)
    .scaleEffect(frame.shown ? 1 : 0.94)
    .animation(Style.Motion.snap.curve, value: cells)
  }

  /// 大小：自动 = 窗口多时变小
  private func sizeScale(count: Int) -> CGFloat {
    switch size {
    case .small: 0.8
    case .medium: 1
    case .large: 1.2
    case .auto: count > 5 ? 0.85 : 1.05
    }
  }

  /// 显示在：两块屏，左边是主屏幕（有菜单栏），前台窗口在左边；指针从左边挪到右边
  private var twoScreens: some View {
    GeometryReader { proxy in
      let width = (proxy.size.width - 6) / 2
      let onRight = screen == .mouse
      HStack(spacing: 6) {
        ForEach(0..<2, id: \.self) { index in
          ZStack {
            DemoDesk(window: index == 0 ? 1 : 0, menuBar: index == 0 ? 7 : 0) { _ in EmptyView() }
              .overlay(alignment: .topLeading) {
                if index == 0 {
                  RoundedRectangle(cornerRadius: 4, style: .continuous)
                    .strokeBorder(Style.brand, lineWidth: 1.5)
                    .frame(width: 150, height: 58)
                    .offset(x: 16, y: 18)
                    .opacity(screen == .front ? 1 : 0)
                }
              }
            if (index == 1) == onRight {
              SwitcherSketch(
                look: look, scale: min(0.7, (width - 12) / SwitcherSketch.width(look, count: 4)),
                cells: SwitcherSketch.sample, selected: 1, titles: titles, badges: badges,
                merges: merges
              )
              .opacity(frame.shown ? 1 : 0)
              .scaleEffect(frame.shown ? 1 : 0.94)
            }
          }
          .frame(width: width)
          .clipShape(RoundedRectangle(cornerRadius: 5, style: .continuous))
        }
      }
      .overlay(alignment: .topLeading) {
        DemoPointer()
          .offset(x: frame.pointerRight ? width * 1.55 : width * 0.55, y: proxy.size.height * 0.7)
          .animation(Style.Motion.settle.curve, value: frame.pointerRight)
      }
    }
  }

  // MARK: 一行字

  private var caption: Text {
    switch shown {
    case .look:
      .demoCaption(String(localized: "按住 ⌥ 连按 Tab"), result: String(localized: "一格格往后挑"))
    case .preview:
      .demoCaption(
        String(localized: "选到一扇"), result: preview ? String(localized: "它在原来的位置亮出来") : nil,
        unset: .off)
    case .release:
      .demoCaption(
        String(localized: "松开 ⌥"),
        result: release == .focus
          ? String(localized: "切到选中的那扇") : String(localized: "切换器留着"))
    case .screen:
      .demoCaption(String(localized: "指针挪到右边"), result: screenResult)
    case .order:
      .demoCaption(
        String(localized: "排序"),
        result: order == .app
          ? String(localized: "同一个 App 的挨着") : String(localized: "最近用过的在前"))
    case .filter(let filter):
      filterCaption(filter)
    case .excluded:
      .demoCaption(String(localized: "名单里的 App"), result: String(localized: "不出现在切换器里"))
    case .delay:
      delay == 0
        ? Text.demoCaption(String(localized: "很快按一下就松开"), result: String(localized: "面板会闪一下"))
        : Text.demoCaption(String(localized: "很快按一下就松开"), result: String(localized: "面板不闪出来"))
    }
  }

  private var screenResult: String {
    switch screen {
    case .mouse: String(localized: "跟着指针")
    case .front: String(localized: "跟着前台窗口")
    case .main: String(localized: "出在主屏幕")
    }
  }

  private var tuckedResult: String {
    switch tucked {
    case .show: String(localized: "照常列出来")
    case .last: String(localized: "排在最后")
    case .hide: String(localized: "不列")
    }
  }

  private func filterCaption(_ filter: SwitcherDemoScene.Filter) -> Text {
    switch filter {
    case .spaces:
      .demoCaption(
        String(localized: "别的桌面上的窗口"),
        result: spaces ? String(localized: "也列出来") : String(localized: "不列"))
    case .screens:
      .demoCaption(
        String(localized: "别的屏幕上的窗口"),
        result: screens ? String(localized: "也列出来") : String(localized: "只列这块屏上的"))
    case .tucked:
      .demoCaption(String(localized: "最小化的窗口"), result: tuckedResult)
    case .windowless:
      .demoCaption(
        String(localized: "没有窗口的 App"),
        result: windowless ? String(localized: "也列出来") : String(localized: "不列"))
    }
  }

  // MARK: 一段段演

  private func cycle(_ scene: SwitcherDemoScene) async {
    withTransaction(.instant) {
      shown = scene
      frame = SwitcherDemoFrame(shown: false, selected: 0)
    }
    switch scene {
    case .look, .preview:
      frame.held = true
      for index in 0..<4 {
        await tap()
        withAnimation(Style.Motion.snap.curve) {
          frame.shown = true
          frame.selected = index
        }
        guard await DemoFocus<SwitcherDemoScene>.pause(700) else { return }
      }
      frame.held = false
      withAnimation(Style.Motion.settle.curve) { frame.shown = false }
      _ = await DemoFocus<SwitcherDemoScene>.pause(500)
    case .release:
      frame.held = true
      for index in 1...2 {
        await tap()
        withAnimation(Style.Motion.snap.curve) {
          frame.shown = true
          frame.selected = index
        }
        guard await DemoFocus<SwitcherDemoScene>.pause(600) else { return }
      }
      frame.held = false
      if release == .focus {
        withAnimation(Style.Motion.settle.curve) {
          frame.shown = false
          frame.front = 2
        }
      }
      guard await DemoFocus<SwitcherDemoScene>.pause(1600) else { return }
      withAnimation(Style.Motion.settle.curve) { frame.front = nil }
      _ = await DemoFocus<SwitcherDemoScene>.pause(300)
    case .screen:
      guard await DemoFocus<SwitcherDemoScene>.pause(400) else { return }
      frame.pointerRight = true
      guard await DemoFocus<SwitcherDemoScene>.pause(700) else { return }
      frame.held = true
      await tap()
      withAnimation(Style.Motion.pop.curve) { frame.shown = true }
      guard await DemoFocus<SwitcherDemoScene>.pause(1500) else { return }
      frame.held = false
      withAnimation(Style.Motion.settle.curve) { frame.shown = false }
      _ = await DemoFocus<SwitcherDemoScene>.pause(400)
    case .order:
      withTransaction(.instant) {
        frame.recentOrder = true
        frame.shown = true
        frame.selected = -1
      }
      guard await DemoFocus<SwitcherDemoScene>.pause(1000) else { return }
      withAnimation(Style.Motion.settle.curve) { frame.recentOrder = false }
      _ = await DemoFocus<SwitcherDemoScene>.pause(1600)
    case .filter(let filter):
      let id =
        switch filter {
        case .spaces: 3
        case .screens: 5
        case .tucked: 4
        case .windowless: 6
        }
      withAnimation(Style.Motion.snap.curve) {
        frame.shown = true
        frame.selected = -1
      }
      for _ in 0..<2 {
        guard await DemoFocus<SwitcherDemoScene>.pause(450) else { return }
        withAnimation(Style.Curve.fadeIn) { frame.marked = id }
        guard await DemoFocus<SwitcherDemoScene>.pause(550) else { return }
        withAnimation(Style.Curve.fadeIn) { frame.marked = nil }
      }
      _ = await DemoFocus<SwitcherDemoScene>.pause(500)
    case .excluded:
      withAnimation(Style.Motion.snap.curve) {
        frame.shown = true
        frame.selected = -1
        frame.excludedShown = true
      }
      guard await DemoFocus<SwitcherDemoScene>.pause(800) else { return }
      withAnimation(Style.Motion.pop.curve) { frame.blocked = 7 }
      guard await DemoFocus<SwitcherDemoScene>.pause(700) else { return }
      withAnimation(Style.Motion.settle.curve) {
        frame.blocked = nil
        frame.excludedShown = false
      }
      _ = await DemoFocus<SwitcherDemoScene>.pause(1300)
    case .delay:
      // 很快按一下就松开
      frame.held = true
      await tap()
      if delay == 0 { withAnimation(Style.Motion.snap.curve) { frame.shown = true } }
      guard await DemoFocus<SwitcherDemoScene>.pause(220) else { return }
      frame.held = false
      withAnimation(Style.Motion.settle.curve) { frame.shown = false }
      guard await DemoFocus<SwitcherDemoScene>.pause(900) else { return }
      // 按住：等那么久才出来
      frame.held = true
      await tap()
      guard await DemoFocus<SwitcherDemoScene>.pause(max(delay, 120)) else { return }
      withAnimation(Style.Motion.pop.curve) {
        frame.shown = true
        frame.selected = 1
      }
      guard await DemoFocus<SwitcherDemoScene>.pause(1300) else { return }
      frame.held = false
      withAnimation(Style.Motion.settle.curve) { frame.shown = false }
      _ = await DemoFocus<SwitcherDemoScene>.pause(500)
    }
  }

  /// Tab 按下去再抬起来
  private func tap() async {
    frame.tab = true
    _ = await DemoFocus<SwitcherDemoScene>.pause(130)
    frame.tab = false
  }
}

// MARK: 这一页的大卡和缩略图

/// 样式的大卡：小桌面上一个摆出来的切换器
struct SwitcherLookCard: View {
  let look: SwitcherOptions.Look

  var body: some View {
    LargeCardDesk {
      SwitcherSketch(
        look: look, scale: look == .titles ? 0.62 : 0.78, cells: SwitcherSketch.sample, selected: 1)
    }
  }
}

/// 大小：小 / 中 / 大一档档变大；自动是中间那档外面一圈虚线
struct SwitcherSizeThumbnail: View {
  let size: SwitcherOptions.Size

  var body: some View {
    let scale: CGFloat =
      switch size {
      case .small: 0.3
      case .medium, .auto: 0.4
      case .large: 0.5
      }
    ThumbnailDesk {
      SwitcherSketch(
        look: .thumbnails, scale: scale, cells: Array(SwitcherSketch.sample.prefix(3)), selected: 1
      )
      .overlay {
        if size == .auto {
          RoundedRectangle(cornerRadius: 4, style: .continuous)
            .strokeBorder(.white, style: StrokeStyle(lineWidth: 0.8, dash: [2, 1.5]))
            .padding(-3)
        }
      }
      .frame(width: ThumbnailMetrics.size.width, height: ThumbnailMetrics.size.height)
    }
  }
}

/// 显示在：两块屏（左边有菜单栏是主屏幕），切换器出在哪一块；鼠标的那张右边画指针，前台窗口的那张描一扇窗
struct SwitcherScreenThumbnail: View {
  let screen: SwitcherOptions.Screen
  @Environment(\.colorScheme) private var colorScheme

  var body: some View {
    HStack(spacing: 2) {
      ForEach(0..<2, id: \.self) { index in
        ZStack {
          LinearGradient(
            colors: AppearanceThumbnail.wallpaper(dark: colorScheme == .dark), startPoint: .top,
            endPoint: .bottom)
          // 只有主屏幕（左边）有菜单栏
          if index == 0 {
            Color(white: colorScheme == .dark ? 0 : 1, opacity: 0.35).frame(height: 4)
              .frame(maxHeight: .infinity, alignment: .top)
          }
          if index == 1, screen == .front {
            ThumbnailBlock(radius: 1.5).frame(width: 22, height: 15)
              .overlay(RoundedRectangle(cornerRadius: 1.5).strokeBorder(Style.brand, lineWidth: 1))
              .offset(y: -6)
          }
          if (index == 1) == (screen != .main) {
            RoundedRectangle(cornerRadius: 2, style: .continuous).fill(.regularMaterial)
              .frame(width: 22, height: 9)
              .shadow(color: .black.opacity(0.2), radius: 1)
              .offset(y: 6)
          }
          if index == 1, screen == .mouse {
            Image(systemName: "cursorarrow").font(.system(size: 7)).foregroundStyle(.black)
              .offset(x: 10, y: 14)
          }
        }
        .frame(width: (ThumbnailMetrics.size.width - 2) / 2, height: ThumbnailMetrics.size.height)
        .clipped()
      }
    }
  }
}

/// 松开修饰键后：切过去（选中那扇描一圈到最前面）/ 保持开着（切换器还在）
struct SwitcherReleaseThumbnail: View {
  let release: SwitcherOptions.Release

  var body: some View {
    ThumbnailDesk {
      ThumbnailBlock(radius: 2).frame(width: 30, height: 20).offset(x: 8, y: 9)
      ThumbnailBlock(radius: 2).frame(width: 30, height: 20)
        .overlay(
          RoundedRectangle(cornerRadius: 2).strokeBorder(Style.brand, lineWidth: 1.2)
            .opacity(release == .focus ? 1 : 0)
        )
        .offset(x: 32, y: 15)
      if release == .stay {
        SwitcherSketch(
          look: .thumbnails, scale: 0.36, cells: Array(SwitcherSketch.sample.prefix(3)), selected: 1
        )
        .frame(width: ThumbnailMetrics.size.width, height: ThumbnailMetrics.size.height)
        .offset(y: 4)
      }
    }
  }
}

/// 最小化和隐藏的：一排格子，淡的那格在中间 / 在最后 / 没有
struct SwitcherTuckedThumbnail: View {
  let tucked: SwitcherOptions.Tucked

  var body: some View {
    let cells: [SwitcherSketch.Cell] =
      switch tucked {
      case .show:
        [.init(id: 0, app: 0), .init(id: 4, app: 1, kind: .minimized), .init(id: 1, app: 2)]
      case .last:
        [.init(id: 0, app: 0), .init(id: 1, app: 2), .init(id: 4, app: 1, kind: .minimized)]
      case .hide: [.init(id: 0, app: 0), .init(id: 1, app: 2)]
      }
    ThumbnailDesk {
      SwitcherSketch(look: .thumbnails, scale: 0.42, cells: cells, selected: 0)
        .frame(width: ThumbnailMetrics.size.width, height: ThumbnailMetrics.size.height)
    }
  }
}
