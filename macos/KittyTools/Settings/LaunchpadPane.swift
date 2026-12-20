// 设置 › 启动台在右边演示窗格里的画面（2026-12-18 右侧窗格推到全部页；骨架在 SettingsDemoPane.swift，共用小件在 PaneParts.swift）。
// 一小块桌面上盖着全屏的启动台：顶上搜索框，照「一页几列 / 几行」排的真图标和名字（系统自带 App 的，只读；名字照系统的叫法），
// 一个「实用工具」文件夹，底下翻页点；开着「顶上一排常用的 App」时最上面一排常用的、下面一条细线。停在哪一行描哪一块：
// - 一页几列 / 几行、常用那一排：描网格 / 那一排（关着时一圈虚线）；改了图标滑到新位置（Style.Curve.reflow）
// - 过程类停在行上循环演：启动台图标（程序坞上点它打开）、滚轮平滑翻页（滑过去 / 一下跳过去）、按键（→ 挪选中）、
//   隐藏的 App（标上、拿掉、后面的补上来）、屏幕角（指针推到角上、角亮、启动台打开）、导入（空格子里排上原来的页和文件夹）、
//   恢复默认（打乱的排回去）、触控板手势（右下角的触控板上几根手指一捏、启动台浮出来）
// 一切是摆出来的：不读启动台的排法、不扫 App 目录、不碰程序坞，不写偏好。

import SwiftUI

struct LaunchpadPane: View {
  let item: SettingsItem?
  /// 过程类演到第几步（SettingsPaneCard 给；不是过程的行一直是 0）
  let step: Int
  @AppStorage(Prefs.launchpadColumns) private var columns = 7
  @AppStorage(Prefs.launchpadRows) private var rows = 5
  @AppStorage(Prefs.launchpadFrequentRow) private var frequentRow = false
  @AppStorage(Prefs.launchpadSmoothPaging) private var smoothPaging = false
  @AppStorage(Prefs.launchpadCorner) private var corner = LaunchpadCornerOption.off.rawValue
  @AppStorage(Prefs.launchpadPinchGesture) private var gesture = PinchFingers.four.rawValue
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.colorScheme) private var colorScheme

  enum Spot: Hashable { case grid, frequent, dockIcon, pages, selected, hidden, corner, trackpad }

  private static let size = SettingsPaneCard.picture

  // MARK: 每一行怎么讲

  static func point(_ item: SettingsItem?) -> PanePoint {
    switch item {
    case .launchpadDock?:
      PanePoint(
        spot: Spot.dockIcon, tag: "启动台图标", note: "程序坞上多一个启动台的图标，点一下打开、再点收起；藏了 Kitty Tools 的图标也能用。",
        beats: [900, 300, 2000])
    case .launchpadSmoothPaging?:
      PanePoint(
        spot: Spot.pages, tag: "翻页", note: "鼠标拨一格滚轮翻一页：打开后平滑滑过去，关着时一下跳过去。",
        beats: [1000, 1800])
    case .launchpadKeys?:
      PanePoint(
        spot: Spot.selected, tag: "选中", note: "方向键挪选中、到边翻页，↩ 打开；打字直接搜，Esc 收起。点右边的按钮看全部按键。",
        beats: [600, 450, 450, 450, 1200])
    case .launchpadColumns?:
      PanePoint(spot: Spot.grid, tag: "一页几列", note: "改少了，每页挤不下的顺到下一页开头；页的分界不动。")
    case .launchpadRows?:
      PanePoint(spot: Spot.grid, tag: "一页几行", note: "大屏幕可以多放几行；改少了挤不下的顺到下一页。")
    case .launchpadFrequent?:
      PanePoint(spot: Spot.frequent, tag: "常用", note: "最上面一排是这段时间用得多的 App，网格往下让一排。")
    case .launchpadHidden?:
      PanePoint(
        spot: Spot.hidden, tag: "隐藏的 App", note: "放进来的 App 启动台里不显示，后面的往前补；搜索也搜不到。",
        beats: [900, 1000, 1800])
    case .launchpadCorner?:
      PanePoint(
        spot: Spot.corner, tag: "屏幕角", note: "鼠标推到选的那个屏幕角上停一下，启动台就打开。",
        beats: [800, Self.dwell, 2000])
    case .launchpadImport?:
      PanePoint(
        spot: Spot.grid, tag: "从系统启动台导入", note: "照系统旧启动台的页、文件夹和顺序排一遍；已经卸掉的跳过。",
        beats: [900, 2000])
    case .launchpadReset?:
      PanePoint(
        spot: Spot.grid, tag: "恢复默认排列", note: "系统 App 排在前面，别的按名字排；换掉之前的排法能撤销一次。",
        beats: [1100, 2000])
    case .launchpadPinch?:
      PanePoint(
        spot: Spot.trackpad, tag: "触控板手势", note: "拇指和另外几根手指在触控板上往中间一捏打开启动台，张开收起。",
        beats: [700, 900, 2000])
    default:
      PanePoint(title: "启动台现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  /// 推到角上停多久（毫秒，同 LaunchpadCorner.dwell）
  private static var dwell: Int {
    let parts = LaunchpadCorner.dwell.components
    return Int(parts.seconds) * 1000 + Int(parts.attoseconds / 1_000_000_000_000_000)
  }

  /// 演到哪一步：不是过程的行画最后的样子
  private var phase: Int { Self.point(item).beats.isEmpty ? 9 : step }

  // MARK: 摆出来的 App

  /// 启动台里的 App：系统自带的（恢复默认那样排：系统 App 在前）
  private static let apps: [(bundle: String, symbol: String, color: Color)] = [
    ("com.apple.AppStore", "bag.fill", .blue), ("com.apple.Safari", "safari", .blue),
    ("com.apple.mail", "envelope.fill", .blue), ("com.apple.MobileSMS", "message.fill", .green),
    ("com.apple.Maps", "map.fill", .green), ("com.apple.Photos", "photo", .orange),
    ("com.apple.FaceTime", "video.fill", .green), ("com.apple.iCal", "calendar", .red),
    ("com.apple.AddressBook", "person.crop.circle", .brown),
    ("com.apple.reminders", "checklist", .orange), ("com.apple.Notes", "note.text", .yellow),
    ("com.apple.freeform", "scribble", .blue), ("com.apple.Music", "music.note", .pink),
    ("com.apple.podcasts", "mic.fill", .purple), ("com.apple.TV", "tv.fill", .gray),
    ("com.apple.iBooksX", "book.fill", .orange), ("com.apple.weather", "cloud.sun.fill", .blue),
    ("com.apple.clock", "clock.fill", .gray),
    ("com.apple.calculator", "plus.forwardslash.minus", .gray),
    ("com.apple.Preview", "eye", .blue), ("com.apple.TextEdit", "doc.text", .gray),
    ("com.apple.shortcuts", "square.stack.3d.up.fill", .pink),
    ("com.apple.VoiceMemos", "waveform", .red), ("com.apple.Home", "house.fill", .orange),
    ("com.apple.stocks", "chart.line.uptrend.xyaxis", .gray),
    ("com.apple.findmy", "location.fill", .green),
    ("com.apple.Passwords", "key.fill", .blue),
    ("com.apple.Chess", "checkerboard.rectangle", .gray),
    ("com.apple.Stickies", "note", .yellow), ("com.apple.QuickTimePlayerX", "play.fill", .gray),
    ("com.apple.PhotoBooth", "camera.fill", .red), ("com.apple.FontBook", "textformat.size", .gray),
    ("com.apple.systempreferences", "gearshape.fill", .gray),
    ("com.apple.ScreenSharing", "rectangle.on.rectangle", .blue),
    ("com.apple.DigitalColorMeter", "eyedropper", .gray),
    ("com.apple.Image_Capture", "camera", .gray),
    ("com.apple.Console", "exclamationmark.triangle", .gray),
    ("com.apple.DiskUtility", "internaldrive", .gray),
    ("com.apple.ActivityMonitor", "waveform.path.ecg", .gray),
    ("com.apple.Terminal", "terminal", .gray), ("com.apple.ScriptEditor2", "applescript", .gray),
    ("com.apple.SystemProfiler", "info.circle", .gray),
  ]
  /// 文件夹「实用工具」里那几个（apps 里最后几个），文件夹本身排在第 folderSlot 格
  private static let folderSlot = 8
  private static let folderApps = 36..<apps.count
  /// 隐藏那一段标上、拿掉的那一个（国际象棋），排在第几格
  private static let hiddenIndex = 27
  /// 常用那一排
  private static let frequent = [1, 10, 39, 2, 12, 7, 5, 17, 19, 21, 0, 3]

  /// 网格上一格一格的东西：一个 App，或者文件夹
  private enum Tile: Hashable {
    case app(Int)
    case folder
  }

  /// 这一刻排在网格上的（按顺序一页页排）
  private var tiles: [Tile] {
    var tiles = Self.apps.indices.filter { !Self.folderApps.contains($0) }.map(Tile.app)
    tiles.insert(.folder, at: Self.folderSlot)
    if item == .launchpadHidden, phase >= 2 { tiles.removeAll { $0 == .app(Self.hiddenIndex) } }
    // 恢复默认之前：打乱的（纯函数，每次一样）
    if item == .launchpadReset, phase < 1 {
      tiles = tiles.enumerated().sorted { Self.shuffled($0.offset) < Self.shuffled($1.offset) }
        .map(\.element)
    }
    return tiles
  }

  private static func shuffled(_ index: Int) -> Int { (index * 7 + 3) % 11 * 100 + index }

  // MARK: 画面

  private enum Scene { case open, dock, corner, pinch }

  private var scene: Scene {
    switch item {
    case .launchpadDock?: .dock
    case .launchpadCorner?: .corner
    case .launchpadPinch?: .pinch
    default: .open
    }
  }

  /// 启动台开着没有：程序坞那段点了才开，屏幕角到角上停够了才开，捏合捏下去就浮出来（手势关着时不开）
  private var openness: Double {
    switch scene {
    case .open: 1
    case .dock, .corner: phase >= 2 ? 1 : 0
    case .pinch:
      PinchFingers(rawValue: gesture) == .off ? 0 : (phase >= 2 ? 1 : phase == 1 ? 0.6 : 0)
    }
  }

  var body: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      DockPreviewPaneShot(kind: .finder, title: Text("下载"))
        .frame(width: 140, height: 90)
        .offset(x: 24, y: 24)
        .opacity(1 - openness)
      if scene == .dock { dock }
      launchpad
        .scaleEffect(1.08 - 0.08 * openness)
        .opacity(openness)
      if scene == .corner { cornerMarks }
      if scene == .pinch { trackpad }
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    .animation(reduceMotion ? nil : Style.Motion.settle.curve, value: openness)
    .animation(reduceMotion ? nil : Style.Curve.reflow, value: changes)
    .accessibilityHidden(true)
  }

  private var changes: [String] {
    ["\(columns)", "\(rows)", "\(frequentRow)", "\(smoothPaging)", corner, gesture]
  }

  // MARK: 启动台

  private static let top: CGFloat = 24
  private static let bottom: CGFloat = 14
  private static let side: CGFloat = 12

  /// 网格怎么排：几列、几排、一格多大、图标多大、从哪儿开始
  private struct Grid {
    let columns: Int
    let rows: Int
    let cellW: CGFloat
    let cellH: CGFloat
    let icon: CGFloat
    let top: CGFloat
    var capacity: Int { columns * rows }
  }

  private var frequentShown: Bool { frequentRow || item == .launchpadFrequent }

  private var grid: Grid {
    let columns = max(3, min(columns, 12))
    let rows = max(2, min(rows, 9))
    let cellW = (Self.size.width - Self.side * 2) / CGFloat(columns)
    let cellH = (Self.size.height - Self.top - Self.bottom) / CGFloat(rows)
    return Grid(
      columns: columns, rows: frequentShown ? rows - 1 : rows, cellW: cellW, cellH: cellH,
      icon: min(cellW * 0.56, cellH * 0.58, 19), top: Self.top + (frequentShown ? cellH : 0))
  }

  /// 翻到第几页（平滑翻页那一段翻到第二页）
  private var page: Double { item == .launchpadSmoothPaging && phase >= 1 ? 1 : 0 }

  /// 第 index 格的中心（一页排满接着下一页，按 page 横着挪）
  private func center(_ index: Int, in grid: Grid) -> CGPoint {
    let spot = index % grid.capacity
    return CGPoint(
      x: Self.side + (CGFloat(spot % grid.columns) + 0.5) * grid.cellW
        + (CGFloat(index / grid.capacity) - page) * Self.size.width,
      y: grid.top + (CGFloat(spot / grid.columns) + 0.5) * grid.cellH)
  }

  private var launchpad: some View {
    let grid = grid
    let pages = (tiles.count + grid.capacity - 1) / grid.capacity
    return ZStack(alignment: .topLeading) {
      // 盖上来时背后压暗（屏外截图画不出虚化，只压暗）
      Color.black.opacity(colorScheme == .dark ? 0.45 : 0.3)
      searchField
      if frequentShown { frequentRow(grid) }
      Group {
        // 导入之前是空格子
        if item == .launchpadImport, phase < 1 {
          placeholders(grid)
        } else {
          icons(grid)
        }
      }
      .frame(width: Self.size.width, height: Self.size.height)
      .clipped()
      .paneSpot(Spot.grid, also: [Spot.pages, Spot.selected, Spot.hidden])
      HStack(spacing: 4) {
        ForEach(0..<min(max(pages, 1), 4), id: \.self) { index in
          Circle().fill(.white.opacity(Double(index) == page ? 0.95 : 0.4))
            .frame(width: 3.5, height: 3.5)
        }
      }
      .animation(smoothPaging ? Style.Curve.launchpadWheel : nil, value: page)
      .frame(width: Self.size.width)
      .offset(y: Self.size.height - 9)
      .paneDim(in: [Spot.grid, Spot.pages])
      if item == .launchpadSmoothPaging {
        wheel
        // 翻页：描圈圈住网格和翻页点
        Color.clear.frame(width: Self.size.width - 8, height: Self.size.height - Self.top)
          .paneSpot(Spot.pages)
          .offset(x: 4, y: Self.top - 4)
      }
    }
    .frame(width: Self.size.width, height: Self.size.height)
  }

  private func icons(_ grid: Grid) -> some View {
    ZStack(alignment: .topLeading) {
      ForEach(Array(tiles.enumerated()), id: \.element) { index, tile in
        cell(tile, grid: grid).position(center(index, in: grid))
      }
      if item == .launchpadKeys {
        RoundedRectangle(cornerRadius: grid.icon * 0.3, style: .continuous)
          .strokeBorder(.white, lineWidth: 1.5)
          .frame(width: grid.icon + 5, height: grid.icon + 5)
          .paneSpot(Spot.selected)
          .position(shifted(center(min(phase, 4), in: grid)))
          .animation(Style.Motion.snap.curve, value: phase)
      }
      // 隐藏的那一个拿掉以后，描圈落在它原来那一格（后面的补上来了）
      if item == .launchpadHidden, phase >= 2,
        let slot = tilesBefore.firstIndex(of: .app(Self.hiddenIndex))
      {
        Color.clear.frame(width: grid.icon + 4, height: grid.icon + 4)
          .paneSpot(Spot.hidden)
          .position(shifted(center(slot, in: grid)))
      }
    }
    .animation(smoothPaging ? Style.Curve.launchpadWheel : nil, value: page)
  }

  /// 拿掉之前的排法（隐藏那一段找原来那一格）
  private var tilesBefore: [Tile] {
    var tiles = Self.apps.indices.filter { !Self.folderApps.contains($0) }.map(Tile.app)
    tiles.insert(.folder, at: Self.folderSlot)
    return tiles
  }

  /// 一格的中心往上挪到图标上（名字在图标下面）
  private func shifted(_ point: CGPoint) -> CGPoint { CGPoint(x: point.x, y: point.y - 2.5) }

  private var searchField: some View {
    HStack(spacing: 3) {
      Image(systemName: "magnifyingglass").font(.system(size: 6))
      Text("搜索").font(.system(size: 6.5))
    }
    .foregroundStyle(.white.opacity(0.75))
    .frame(width: 70, height: 12)
    .background(.white.opacity(0.18), in: Capsule())
    .overlay(Capsule().strokeBorder(.white.opacity(0.25), lineWidth: 0.5))
    .frame(width: Self.size.width)
    .offset(y: 8)
  }

  /// 一格：图标 + 名字（白字，同启动台）；文件夹是半透明的方块里四个小图标
  @ViewBuilder private func cell(_ tile: Tile, grid: Grid) -> some View {
    let marked = item == .launchpadHidden && phase >= 1 && tile == .app(Self.hiddenIndex)
    let name = max(3.8, grid.icon * 0.24)
    let view = VStack(spacing: 1.5) {
      switch tile {
      case .app(let index):
        let app = Self.apps[index]
        PaneAppIcon(bundle: app.bundle, symbol: app.symbol, color: app.color)
          .frame(width: grid.icon, height: grid.icon)
          .opacity(marked ? 0.4 : 1)
          .overlay(alignment: .topTrailing) {
            if marked {
              Image(systemName: "eye.slash.fill")
                .font(.system(size: 5, weight: .bold)).foregroundStyle(Style.onBrand)
                .frame(width: 9, height: 9).background(Style.brand, in: Circle())
                .offset(x: 3, y: -3)
                .transition(.scale.combined(with: .opacity))
            }
          }
        Text(verbatim: AppIcons.name(for: app.bundle) ?? "")
          .font(.system(size: name)).foregroundStyle(.white).lineLimit(1)
          .frame(width: grid.cellW - 2)
      case .folder:
        folder(icon: grid.icon)
        Text("实用工具")
          .font(.system(size: name)).foregroundStyle(.white).lineLimit(1)
          .frame(width: grid.cellW - 2)
      }
    }
    .shadow(color: .black.opacity(0.25), radius: 1, y: 0.5)
    .transition(.scale(scale: 0.3).combined(with: .opacity))
    if item == .launchpadHidden, tile == .app(Self.hiddenIndex) {
      view.paneSpot(Spot.hidden)
    } else {
      view
    }
  }

  private func folder(icon: CGFloat) -> some View {
    RoundedRectangle(cornerRadius: icon * 0.26, style: .continuous)
      .fill(.white.opacity(0.32))
      .frame(width: icon, height: icon)
      .overlay {
        LazyVGrid(
          columns: Array(repeating: GridItem(.fixed(icon * 0.34), spacing: icon * 0.08), count: 2),
          spacing: icon * 0.08
        ) {
          ForEach(Array(Self.folderApps.prefix(4)), id: \.self) { index in
            let app = Self.apps[index]
            PaneAppIcon(bundle: app.bundle, symbol: app.symbol, color: app.color)
              .frame(width: icon * 0.34, height: icon * 0.34)
          }
        }
      }
  }

  private func placeholders(_ grid: Grid) -> some View {
    ZStack(alignment: .topLeading) {
      ForEach(0..<grid.capacity, id: \.self) { index in
        RoundedRectangle(cornerRadius: grid.icon * 0.26, style: .continuous)
          .strokeBorder(.white.opacity(0.5), style: StrokeStyle(lineWidth: 0.8, dash: [2, 2]))
          .frame(width: grid.icon, height: grid.icon)
          .position(shifted(center(index, in: grid)))
      }
    }
  }

  /// 顶上一排常用的（下面一条细线）；关着时（指着这一行）一圈虚线
  private func frequentRow(_ grid: Grid) -> some View {
    Group {
      if frequentRow {
        HStack(spacing: 0) {
          ForEach(Self.frequent.prefix(grid.columns), id: \.self) { index in
            let app = Self.apps[index]
            PaneAppIcon(bundle: app.bundle, symbol: app.symbol, color: app.color)
              .frame(width: grid.icon, height: grid.icon)
              .frame(width: grid.cellW)
          }
        }
        .overlay(alignment: .bottom) {
          Capsule().fill(.white.opacity(0.35)).frame(height: 0.8).offset(y: grid.cellH * 0.38)
        }
        .transition(.opacity)
      } else {
        PaneGhost(radius: 5)
          .frame(width: grid.cellW * CGFloat(grid.columns) - 4, height: grid.cellH - 6)
      }
    }
    .frame(height: grid.cellH)
    .paneSpot(Spot.frequent, also: [Spot.grid])
    .offset(x: Self.side, y: Self.top)
  }

  /// 滚轮平滑翻页：右下角一只鼠标，拨着时滚轮那一下亮
  private var wheel: some View {
    Image(systemName: "computermouse.fill")
      .font(.system(size: 13))
      .foregroundStyle(.white)
      .overlay(alignment: .top) {
        Capsule().fill(phase == 0 ? Color.white : Style.brand)
          .frame(width: 2, height: 4).offset(y: 2.5)
      }
      .padding(4)
      .background(.black.opacity(0.35), in: RoundedRectangle(cornerRadius: 5, style: .continuous))
      .offset(x: Self.size.width - 30, y: Self.top + 2)
  }

  // MARK: 启动台图标

  /// 程序坞：最左边是启动台的图标，接着几个真图标；点了它启动台打开
  private var dock: some View {
    let bundles = ["com.apple.finder", "com.apple.Safari", "com.apple.mail", "com.apple.Notes"]
    let pressed = phase == 1
    return HStack(spacing: 3) {
      KindTile(symbol: SettingsPage.launchpad.symbol, color: Style.Family.launchpad, size: 17)
        .brightness(pressed ? -0.25 : 0)
        .scaleEffect(pressed ? 0.9 : 1)
        .paneSpot(Spot.dockIcon)
      ForEach(bundles, id: \.self) {
        PaneAppIcon(bundle: $0, symbol: "app", color: .gray).frame(width: 17, height: 17)
      }
    }
    .padding(3)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 6, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 6, style: .continuous).hairlineBorder())
    .overlay(alignment: .topLeading) {
      DemoPointer().offset(x: 12, y: 12)
    }
    .frame(width: Self.size.width)
    .offset(y: Self.size.height - 28)
  }

  // MARK: 屏幕角

  private var cornerOption: LaunchpadCornerOption {
    let option = LaunchpadCornerOption(rawValue: corner) ?? .off
    return option == .off ? .topLeft : option
  }

  /// 那个角亮一下、指针推过去（没设角时拿左上角演）
  private var cornerMarks: some View {
    let left = cornerOption == .topLeft || cornerOption == .bottomLeft
    let top = cornerOption == .topLeft || cornerOption == .topRight
    let arrived = phase >= 1
    return ZStack(alignment: .topLeading) {
      RadialGradient(
        colors: [Style.brand.opacity(0.6), Style.brand.opacity(0)], center: .center,
        startRadius: 0, endRadius: 26
      )
      .frame(width: 52, height: 52)
      .opacity(arrived ? 1 : 0)
      .position(x: left ? 0 : Self.size.width, y: top ? 0 : Self.size.height)
      Color.clear.frame(width: 26, height: 26)
        .paneSpot(Spot.corner)
        .position(x: left ? 13 : Self.size.width - 13, y: top ? 13 : Self.size.height - 13)
      DemoPointer()
        .position(
          x: arrived ? (left ? 6 : Self.size.width - 4) : Self.size.width * 0.55,
          y: arrived ? (top ? 8 : Self.size.height - 4) : Self.size.height * 0.55
        )
        .animation(Style.Curve.pointerTravel, value: arrived)
    }
  }

  // MARK: 触控板手势

  /// 右下角一块触控板：拇指和另外三根（五指是四根）往中间捏；手势关着时手指淡着、启动台不出来
  private var trackpad: some View {
    let fingers = PinchFingers(rawValue: gesture) ?? .four
    let pad = CGSize(width: 74, height: 46)
    let spread: [CGPoint] =
      fingers == .five
      ? [
        .init(x: 0.25, y: 0.78), .init(x: 0.38, y: 0.32), .init(x: 0.51, y: 0.24),
        .init(x: 0.64, y: 0.24), .init(x: 0.77, y: 0.34),
      ]
      : [
        .init(x: 0.3, y: 0.76), .init(x: 0.42, y: 0.3), .init(x: 0.57, y: 0.24),
        .init(x: 0.72, y: 0.32),
      ]
    let middle = CGPoint(
      x: spread.map(\.x).reduce(0, +) / CGFloat(spread.count),
      y: spread.map(\.y).reduce(0, +) / CGFloat(spread.count))
    let squeeze: CGFloat = phase >= 1 ? 0.55 : 0
    return ZStack(alignment: .topLeading) {
      RoundedRectangle(cornerRadius: 6, style: .continuous)
        .fill(.regularMaterial)
        .overlay(
          RoundedRectangle(cornerRadius: 6, style: .continuous)
            .strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 1))
      ForEach(spread.indices, id: \.self) { index in
        let point = spread[index]
        Circle()
          .fill(phase >= 1 && fingers != .off ? Style.brand : DemoFinger.fill)
          .overlay(Circle().strokeBorder(.white.opacity(0.8), lineWidth: 0.8))
          .frame(width: 7, height: 7)
          .opacity(fingers == .off ? 0.45 : 1)
          .position(
            x: (point.x + (middle.x - point.x) * squeeze) * pad.width,
            y: (point.y + (middle.y - point.y) * squeeze) * pad.height)
      }
      .animation(Style.Curve.pinchFollow, value: squeeze)
    }
    .frame(width: pad.width, height: pad.height)
    .paneSpot(Spot.trackpad)
    .offset(x: Self.size.width - pad.width - 8, y: Self.size.height - pad.height - 8)
  }
}
