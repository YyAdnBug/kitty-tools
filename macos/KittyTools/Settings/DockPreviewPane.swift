// 设置 › 程序坞预览在右边演示窗格里的画面（2026-12-18 右侧窗格推到全部页；骨架在 SettingsDemoPane.swift，共用小件在 PaneParts.swift）。
// 一小块写实的桌面，底下一条真的程序坞（访达、Safari、备忘录、终端、照片、邮件、系统设置的真图标，只读），按行换成几种场景：
// - 停在图标上（没停在哪一行时、弹出、停多久）：指针停在 Safari 上，上面弹出它两扇窗口的缩略图（网页、天气），顶上 App 图标和名字；
//   停多久停在行上循环演指针停上去、旁边一圈走满那么久、才弹出来；关着时那里一圈虚线
// - ⌘Tab：系统切换 App 的那一排（深色底、选中 Safari），开着「按 ⌘Tab 时也显示」时上方列出它的窗口
// - 点图标收起前台 App（收起方式、有多扇窗口时）：备忘录两扇窗口开着，点程序坞上它的图标，照设置隐藏 / 缩进程序坞 / 只收最前面那扇 / 不收
// - 切换窗口（快捷键、换掉 ⌘Tab，和「外观与窗口」子页的全部行）：屏幕中间的切换器，照子页的设置画——缩略图 / App 图标 / 标题列表、
//   大小、标题、角标、排序、列哪些窗口（别的桌面、别的屏幕、最小化的、没有窗口的 App；关着的、名单里的画成一格虚线），底下按着的键帽；
//   切换窗口停在行上一格格往后挑，出现前等多久、松开修饰键后停在行上循环演
// - 显示在：三块屏幕（左边鼠标在、中间有菜单栏、右边前台窗口），切换器出在选的那一块
// 一切是摆出来的：不读程序坞、不截窗口、不发键、不写偏好；窗口里的东西是写实的假内容。

import SwiftUI
import UniformTypeIdentifiers

struct DockPreviewPane: View {
  let item: SettingsItem?
  /// 过程类演到第几步（SettingsPaneCard 给；不是过程的行一直是 0）
  let step: Int
  @AppStorage(Prefs.dockPreviewDelay) private var delay = 400
  @AppStorage(Prefs.dockPreviewHover) private var hover = true
  @AppStorage(Prefs.dockPreviewCmdTab) private var cmdTab = true
  @AppStorage(Prefs.dockPreviewReplaceCmdTab) private var replaceCmdTab = false
  @AppStorage(Prefs.dockPreviewClickHide) private var clickHide = false
  @AppStorage(Prefs.dockPreviewClickStyle) private var clickStyle = DockClick.Style.hide.rawValue
  @AppStorage(Prefs.dockPreviewClickMultiple) private var clickMultiple = DockClick.Multiple.all
    .rawValue
  @AppStorage(Prefs.dockPreviewSwitcherLook) private var look = SwitcherOptions.Look.thumbnails
  @AppStorage(Prefs.dockPreviewSwitcherMerges) private var merges = false
  @AppStorage(Prefs.dockPreviewSwitcherTitles) private var showsTitles = true
  @AppStorage(Prefs.dockPreviewSwitcherBadges) private var showsBadges = true
  @AppStorage(Prefs.dockPreviewSwitcherPreview) private var preview = false
  @AppStorage(Prefs.dockPreviewSwitcherSize) private var size = SwitcherOptions.Size.auto
  @AppStorage(Prefs.dockPreviewSwitcherScreen) private var screen = SwitcherOptions.Screen.mouse
  @AppStorage(Prefs.dockPreviewSwitcherRelease) private var release = SwitcherOptions.Release.focus
  @AppStorage(Prefs.dockPreviewSwitcherOrder) private var order = SwitcherOptions.Order.recent
  @AppStorage(Prefs.dockPreviewSwitcherSpaces) private var otherSpaces = true
  @AppStorage(Prefs.dockPreviewSwitcherScreens) private var otherScreens = true
  @AppStorage(Prefs.dockPreviewSwitcherTucked) private var tucked = SwitcherOptions.Tucked.last
  @AppStorage(Prefs.dockPreviewSwitcherWindowless) private var windowless = false
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.colorScheme) private var colorScheme

  /// 画面里能被指的几块
  enum Spot: Hashable {
    case popover, wait, cmdTab, icon, windows, switcher, keys, cell, title, badge, preview, screen
  }

  private static let size = SettingsPaneCard.picture
  /// 切换器里各块：指着其中哪一块时，别的几块（标题、角标、那一格）不跟着淡
  static let switcherParts: [AnyHashable] = [
    Spot.switcher, Spot.cell, Spot.title, Spot.badge, Spot.keys, Spot.preview,
  ]

  // MARK: 每一行怎么讲

  static func point(_ item: SettingsItem?, detail: String?) -> PanePoint {
    switch item {
    case .dockPreviewHover?:
      PanePoint(spot: Spot.popover, tag: "它的窗口", note: "鼠标停在程序坞的图标上，上面弹出这个 App 的每一扇窗口；点一张切过去。")
    case .dockPreviewDelay?:
      PanePoint(
        spot: Spot.wait, tag: "停多久再弹出", note: "停够这么久才弹出，划过程序坞时不乱弹；弹出以后挪到别的图标上马上换。",
        beats: [700, max(Self.stored(Prefs.dockPreviewDelay, 400), 200), 2200])
    case .dockPreviewCmdTab?:
      PanePoint(spot: Spot.cmdTab, tag: "它的窗口", note: "按 ⌘Tab 切换 App 时，切换器上方列出选中那个 App 的窗口。")
    case .dockPreviewClickHide?:
      PanePoint(
        spot: Spot.icon, tag: "前台 App", note: "点已经在前台的 App 的图标，它的窗口收起来；再点一下回来。",
        beats: [900, 250, 2200])
    case .dockPreviewClickStyle?:
      PanePoint(
        spot: Spot.windows, tag: "收起方式", note: "隐藏是一下子没了，别的桌面上的也一起收；最小化缩进程序坞，只收当前桌面上的。",
        beats: [900, 250, 2200])
    case .dockPreviewClickMultiple?:
      PanePoint(
        spot: Spot.windows, tag: "有多扇窗口时", note: "这个 App 开着几扇窗口时收哪些：全部、只收最前面那扇，或者不收。",
        beats: [900, 250, 2200])
    case .dockPreviewSwitcher?:
      PanePoint(
        spot: Spot.switcher, tag: "切换窗口", note: "按住修饰键连按 Tab 挑一扇窗口，松开就切过去；所有 App 的窗口都在这里。",
        beats: [700, 700, 700, 1400])
    case .dockPreviewReplaceCmdTab?:
      PanePoint(spot: Spot.keys, tag: "⌘Tab", note: "打开后 ⌘Tab 也打开这个切换器；退出 Kitty Tools 时还给系统。")
    default: subpagePoint(item)
    }
  }

  /// 「外观与窗口」子页的行
  private static func subpagePoint(_ item: SettingsItem?) -> PanePoint {
    switch item {
    case .dockPreviewSwitcherLook?:
      PanePoint(spot: Spot.switcher, tag: "样式", note: "缩略图要屏幕录制授权；App 图标和标题列表不截图。")
    case .dockPreviewSwitcherMerges?:
      PanePoint(spot: Spot.cell, tag: "同一个 App", note: "一个 App 只占一格，右上角写有几扇；按 ` 或 ↓ 在它的窗口里挑。")
    case .dockPreviewSwitcherTitles?:
      PanePoint(spot: Spot.title, tag: "窗口标题", note: "每张缩略图下面写这扇窗口的标题；关掉只看图。")
    case .dockPreviewSwitcherBadges?:
      PanePoint(spot: Spot.badge, tag: "角标", note: "最小化的、隐藏的、在别的桌面上的，缩略图角上有个小标记。")
    case .dockPreviewSwitcherDelay?:
      PanePoint(
        spot: Spot.switcher, tag: "出现前等多久", note: "按住修饰键这么久切换器才出来；快速按一下就松开时直接切过去，面板不闪。",
        beats: [max(Self.stored(Prefs.dockPreviewSwitcherDelay, 0), 300), 2000])
    case .dockPreviewSwitcherPreview?:
      PanePoint(spot: Spot.preview, tag: "原来的位置", note: "选中的那扇在它原来的位置盖一层图，一眼看出是哪一扇。")
    case .dockPreviewSwitcherSize?:
      PanePoint(spot: Spot.switcher, tag: "大小", note: "自动是窗口多的时候缩小一点，一排放得下更多。")
    case .dockPreviewSwitcherScreen?:
      PanePoint(spot: Spot.screen, tag: "显示在", note: "接着几块屏幕时，切换器出在哪一块：鼠标所在、前台窗口所在，或者有菜单栏的那块。")
    case .dockPreviewSwitcherRelease?:
      PanePoint(
        spot: Spot.switcher, tag: "松开修饰键后", note: "松开就切到选中的窗口；或者面板留着，按 ↩ 或点一张再切。",
        beats: [1400, 2000])
    case .dockPreviewSwitcherOrder?:
      PanePoint(spot: Spot.switcher, tag: "排序", note: "最近用过的排在前面；或者同一个 App 的窗口挨在一起。")
    case .dockPreviewSwitcherSpaces?:
      PanePoint(spot: Spot.cell, tag: "别的桌面上的", note: "别的桌面上的窗口也列出来，选它就切到那个桌面。")
    case .dockPreviewSwitcherScreens?:
      PanePoint(spot: Spot.cell, tag: "别的屏幕上的", note: "别的屏幕上的窗口也列；关掉只列切换器所在那块屏幕上的。")
    case .dockPreviewSwitcherTucked?:
      PanePoint(spot: Spot.cell, tag: "最小化和隐藏的", note: "最小化和隐藏的窗口：和别的一样列、淡一点排在最后，或者不列。")
    case .dockPreviewSwitcherWindowless?:
      PanePoint(spot: Spot.cell, tag: "没有窗口的 App", note: "开着却没有窗口的 App 也占一格，选中就打开它。")
    case .dockPreviewSwitcherExcluded?:
      PanePoint(spot: Spot.cell, tag: "不列这些 App", note: "比如虚拟机、远程桌面：名单里的 App 的窗口不出现在切换器里。")
    default:
      PanePoint(title: "程序坞预览现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  /// 过程的拍子里用到的偏好（窗格那一句话按它定每一步停多久）
  private static func stored(_ key: String, _ fallback: Int) -> Int {
    UserDefaults.standard.object(forKey: key) as? Int ?? fallback
  }

  // MARK: 画面

  private enum Scene { case hover, cmdTab, click, switcher, screens }

  private var scene: Scene {
    switch item {
    case .dockPreviewCmdTab?: .cmdTab
    case .dockPreviewClickHide?, .dockPreviewClickStyle?, .dockPreviewClickMultiple?: .click
    case .dockPreviewSwitcherScreen?: .screens
    case .dockPreviewSwitcher?, .dockPreviewReplaceCmdTab?: .switcher
    case let item? where item.place == .subpage(.dockPreviewSwitcher): .switcher
    default: .hover
    }
  }

  /// 演到哪一步：不是过程的行画最后的样子
  private var phase: Int { Self.point(item, detail: nil).beats.isEmpty ? 9 : step }

  var body: some View {
    ZStack(alignment: .topLeading) {
      switch scene {
      case .hover: hoverScene
      case .cmdTab: cmdTabScene
      case .click: clickScene
      case .switcher: switcherScene
      case .screens: screensScene
      }
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    // 改了设置：从原来的样子过渡到新的样子；减弱动态效果时一下子换
    .animation(reduceMotion ? nil : Style.Motion.settle.curve, value: changes)
    .accessibilityHidden(true)
  }

  private var changes: [String] {
    [
      "\(hover)", "\(cmdTab)", "\(replaceCmdTab)", "\(clickHide)", clickStyle, clickMultiple,
      look.rawValue, "\(merges)", "\(showsTitles)", "\(showsBadges)", "\(preview)", size.rawValue,
      screen.rawValue, release.rawValue, order.rawValue, "\(otherSpaces)", "\(otherScreens)",
      tucked.rawValue, "\(windowless)",
    ]
  }

  // MARK: 程序坞

  /// 程序坞上的几个 App（系统自带的真图标）
  private static let dockApps: [(bundle: String, symbol: String, color: Color)] = [
    ("com.apple.finder", "face.smiling", .blue), ("com.apple.Safari", "safari", .blue),
    ("com.apple.Notes", "note.text", .yellow), ("com.apple.Terminal", "terminal", .gray),
    ("com.apple.Photos", "photo", .orange), ("com.apple.mail", "envelope.fill", .blue),
    ("com.apple.systempreferences", "gearshape.fill", .gray),
  ]
  private static let dockIcon: CGFloat = 17
  private static let dockSlot: CGFloat = 20
  private static let dockWidth = CGFloat(dockApps.count) * dockSlot + 4
  /// 切换器里第 index 个 App：程序坞上的那几个，7 是「不列这些 App」的例子（屏幕共享）
  private static func app(_ index: Int) -> (bundle: String, symbol: String, color: Color) {
    dockApps.indices.contains(index)
      ? dockApps[index] : ("com.apple.ScreenSharing", "rectangle.on.rectangle", .blue)
  }
  private static let dockY = size.height - 15

  /// 程序坞上第几个图标的中心横坐标
  private static func iconX(_ index: Int) -> CGFloat {
    (size.width - dockWidth) / 2 + 2 + dockSlot * (CGFloat(index) + 0.5)
  }

  /// 一条程序坞：pressed 那一格按下去暗一点；spotted 那一格能被指（点图标收起）
  private func dock(pressed: Int? = nil, spotsNotes: Bool = false) -> some View {
    HStack(spacing: Self.dockSlot - Self.dockIcon) {
      ForEach(Self.dockApps.indices, id: \.self) { index in
        let app = Self.dockApps[index]
        let icon = PaneAppIcon(bundle: app.bundle, symbol: app.symbol, color: app.color)
          .frame(width: Self.dockIcon, height: Self.dockIcon)
          .brightness(pressed == index ? -0.25 : 0)
          .scaleEffect(pressed == index ? 0.9 : 1)
          .overlay(alignment: .bottom) {
            Circle().fill(Color.primary.opacity(0.55)).frame(width: 2, height: 2).offset(y: 3)
          }
        if spotsNotes && index == 2 {
          icon.paneSpot(Spot.icon)
        } else {
          icon
        }
      }
    }
    .padding(.horizontal, 2)
    .padding(.top, 3)
    .padding(.bottom, 4)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 6, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 6, style: .continuous).hairlineBorder())
    .paneDim(in: [Spot.icon, Spot.popover, Spot.wait])
    .position(x: Self.size.width / 2, y: Self.dockY)
  }

  // MARK: 停在图标上

  /// 弹出那一块在不在：停多久演到最后一步才弹；关着「停在图标上时弹出」时不弹
  private var popped: Bool {
    guard hover else { return false }
    return item != .dockPreviewDelay || phase >= 2
  }

  private var hoverScene: some View {
    let safari = Self.iconX(1)
    return ZStack(alignment: .topLeading) {
      PaneDesk()
      DockPreviewPaneShot(kind: .notes, title: Text("下周三评审"))
        .frame(width: 112, height: 72)
        .offset(x: 128, y: 22)
        .paneDim(in: [])
      dock()
      Group {
        if popped {
          popover(app: 1, shots: [(.web, Text("Swift 6.2 新功能")), (.weather, Text("北京天气 15 天"))])
            .transition(.scale(scale: 0.9, anchor: .bottom).combined(with: .opacity))
        } else if !hover {
          PaneGhost(radius: 8).frame(width: 134, height: 78)
        }
      }
      .paneSpot(Spot.popover)
      .position(x: min(max(safari + 20, 72), Self.size.width - 72), y: Self.dockY - 58)
      // 停多久：指针旁边一圈，走满才弹
      if item == .dockPreviewDelay {
        Circle().trim(from: 0, to: phase >= 1 ? 1 : 0)
          .stroke(Style.brand, style: StrokeStyle(lineWidth: 2, lineCap: .round))
          .rotationEffect(.degrees(-90))
          .frame(width: 14, height: 14)
          .animation(.linear(duration: Double(delay) / 1000), value: phase)
          .paneSpot(Spot.wait)
          .position(x: safari, y: Self.dockY - 20)
      }
      DemoPointer().position(x: safari + 3, y: Self.dockY + 2)
    }
  }

  /// 图标上方那一块：顶上 App 图标和名字，下面一排窗口缩略图和标题（悬停的那张底色浅一点）
  private func popover(app: Int, shots: [(DockPreviewPaneShot.Kind, Text)]) -> some View {
    let info = Self.dockApps[app]
    return VStack(alignment: .leading, spacing: 4) {
      HStack(spacing: 4) {
        PaneAppIcon(bundle: info.bundle, symbol: info.symbol, color: info.color)
          .frame(width: 10, height: 10)
        Text(verbatim: AppIcons.name(for: info.bundle) ?? "Safari")
          .font(.system(size: 7, weight: .semibold)).lineLimit(1)
      }
      HStack(spacing: 4) {
        ForEach(shots.indices, id: \.self) { index in
          VStack(spacing: 2) {
            DockPreviewPaneShot(kind: shots[index].0, title: nil).frame(width: 58, height: 38)
            shots[index].1.font(.system(size: 5.5)).lineLimit(1).frame(width: 58)
          }
          .padding(2)
          .background(
            RoundedRectangle(cornerRadius: 4, style: .continuous)
              .fill(Color.primary.opacity(index == 0 ? 0.08 : 0)))
        }
      }
    }
    .padding(5)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 8, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 8, style: .continuous).hairlineBorder())
    .shadow(color: .black.opacity(0.22), radius: 5, y: 2)
  }

  // MARK: ⌘Tab

  private var cmdTabScene: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      dock()
      VStack(spacing: 5) {
        Group {
          if cmdTab {
            popover(app: 1, shots: [(.web, Text("Swift 6.2 新功能")), (.weather, Text("北京天气 15 天"))])
              .transition(.opacity)
          } else {
            PaneGhost(radius: 8).frame(width: 134, height: 66)
          }
        }
        .paneSpot(Spot.cmdTab)
        HStack(spacing: 3) {
          ForEach(0..<5, id: \.self) { index in
            let app = Self.dockApps[index]
            PaneAppIcon(bundle: app.bundle, symbol: app.symbol, color: app.color)
              .frame(width: 20, height: 20)
              .padding(2.5)
              .background(
                RoundedRectangle(cornerRadius: 5, style: .continuous)
                  .fill(.white.opacity(index == 1 ? 0.3 : 0)))
          }
        }
        .padding(4)
        .background(.black.opacity(0.6), in: RoundedRectangle(cornerRadius: 9, style: .continuous))
        .paneDim(in: [Spot.cmdTab])
        keys(modifier: "⌘")
      }
      .frame(width: Self.size.width)
      .offset(y: 16)
    }
  }

  /// 按着的两个键帽
  private func keys(modifier: String) -> some View {
    HStack(spacing: 3) {
      PaneKey(text: modifier, pressed: true)
      PaneKey(text: "Tab", primary: true)
    }
    .padding(3)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 5, style: .continuous))
  }

  // MARK: 点图标收起

  private var minimizes: Bool { DockClick.Style(rawValue: clickStyle) == .minimize }

  /// 有多扇窗口时（隐藏时「只收最前面的」按全部收起，同 DockPreviewTab）
  private var multiple: DockClick.Multiple {
    let value = DockClick.Multiple(rawValue: clickMultiple) ?? .all
    return value == .front && !minimizes ? .all : value
  }

  /// 第 index 扇（0 后面那扇、1 最前面那扇）收起来了没有
  private func isTucked(_ index: Int) -> Bool {
    guard clickHide, phase >= 2 else { return false }
    switch multiple {
    case .all: return true
    case .front: return index == 1
    case .ignore: return false
    }
  }

  private var clickScene: some View {
    let notes = Self.iconX(2)
    return ZStack(alignment: .topLeading) {
      PaneDesk()
      ForEach(0..<2, id: \.self) { index in
        let gone = isTucked(index)
        DockPreviewPaneShot(
          kind: .notes, title: index == 0 ? Text("购物清单") : Text("下周三评审")
        )
        .frame(width: 120, height: 78)
        .scaleEffect(gone && minimizes ? 0.12 : 1, anchor: .bottom)
        .opacity(gone ? 0 : 1)
        .offset(
          x: gone && minimizes ? notes - 60 : (index == 0 ? 22 : 92),
          y: gone && minimizes ? Self.dockY - 78 : (index == 0 ? 20 : 40))
      }
      .animation(minimizes ? Style.Motion.settle.curve : Style.Curve.fadeIn, value: phase)
      .animation(Style.Motion.settle.curve, value: changes)
      // 描圈落在两扇窗口原来的地方（收起来以后那里空着）
      Color.clear.frame(width: 190, height: 98).paneSpot(Spot.windows).offset(x: 22, y: 20)
      dock(pressed: phase == 1 ? 2 : nil, spotsNotes: true)
      DemoPointer().position(x: notes + 3, y: Self.dockY + 2)
    }
  }

  // MARK: 切换窗口

  /// 一格：哪个 App、哪一种窗口、窗口标题、怎么了
  struct Cell: Identifiable, Equatable {
    enum State: Hashable { case normal, minimized, otherSpace, otherScreen, windowless, excluded }
    let id: Int
    let app: Int
    let kind: DockPreviewPaneShot.Kind
    let title: LocalizedStringResource
    var state = State.normal

    static func == (lhs: Cell, rhs: Cell) -> Bool { lhs.id == rhs.id }
  }

  /// 切换器里的窗口：照「列哪些窗口」「排序」筛好排好；指着某一种而它不列时，那一格画成虚线
  private var cells: [Cell] {
    var cells = [
      Cell(id: 0, app: 1, kind: .web, title: "Swift 6.2 新功能"),
      Cell(id: 1, app: 2, kind: .notes, title: "下周三评审"),
      Cell(id: 2, app: 1, kind: .weather, title: "北京天气 15 天"),
      Cell(id: 3, app: 3, kind: .terminal, title: "kitty-tools — zsh", state: .otherSpace),
      Cell(id: 4, app: 4, kind: .photos, title: "图库", state: .minimized),
      Cell(id: 5, app: 0, kind: .finder, title: "下载", state: .otherScreen),
    ]
    if windowless || item == .dockPreviewSwitcherWindowless {
      cells.append(Cell(id: 6, app: 5, kind: .mail, title: "邮件", state: .windowless))
    }
    if item == .dockPreviewSwitcherExcluded {
      cells.append(Cell(id: 7, app: 7, kind: .finder, title: "屏幕共享", state: .excluded))
    }
    cells.removeAll { !listed($0) && $0.state != pointedState }
    if order == .app {
      let apps = cells.map(\.app).reduce(into: [Int]()) { if !$0.contains($1) { $0.append($1) } }
      cells = apps.flatMap { app in cells.filter { $0.app == app } }
    }
    if tucked == .last {
      cells = cells.filter { $0.state != .minimized } + cells.filter { $0.state == .minimized }
    }
    return cells
  }

  private func listed(_ cell: Cell) -> Bool {
    switch cell.state {
    case .normal: true
    case .otherSpace: otherSpaces
    case .otherScreen: otherScreens
    case .minimized: tucked != .hide
    case .windowless: windowless
    case .excluded: false
    }
  }

  /// 指着的这一行管的是哪一种窗口
  private var pointedState: Cell.State? {
    switch item {
    case .dockPreviewSwitcherSpaces?: .otherSpace
    case .dockPreviewSwitcherScreens?: .otherScreen
    case .dockPreviewSwitcherTucked?, .dockPreviewSwitcherBadges?: .minimized
    case .dockPreviewSwitcherWindowless?: .windowless
    case .dockPreviewSwitcherExcluded?: .excluded
    default: nil
    }
  }

  /// 这一行看的样式：合成一格只在 App 图标里有，标题只在缩略图里有
  private var shownLook: SwitcherOptions.Look {
    switch item {
    case .dockPreviewSwitcherMerges?: .icons
    case .dockPreviewSwitcherTitles?, .dockPreviewSwitcherBadges?: .thumbnails
    default: look
    }
  }

  /// 选中第几格：切换窗口停在行上一格格往后挑；松开修饰键后选中备忘录那扇
  private var selected: Int {
    item == .dockPreviewSwitcher ? min(phase, 3) : 1
  }

  /// 切换器在不在：出现前等多久第 0 步还没出来；松开修饰键后、选了「切过去」时最后一步收走
  private var switcherShown: Bool {
    switch item {
    case .dockPreviewSwitcherDelay?: phase >= 1
    case .dockPreviewSwitcherRelease?: !(phase >= 1 && release == .focus)
    default: true
    }
  }

  /// 修饰键还按着
  private var held: Bool { !(item == .dockPreviewSwitcherRelease && phase >= 1) }

  private var scale: CGFloat {
    switch size {
    case .small: 0.82
    case .large: 1.12
    case .medium, .auto: 1
    }
  }

  private var switcherScene: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      // 松开修饰键切过去：选中的那扇（备忘录）到了最前面
      if item == .dockPreviewSwitcherRelease, release == .focus, phase >= 1 {
        DockPreviewPaneShot(kind: .notes, title: Text("下周三评审"))
          .frame(width: 150, height: 96)
          .offset(x: 53, y: 26)
          .transition(.scale(scale: 0.92).combined(with: .opacity))
      }
      // 预览所选窗口：原来的位置盖一层图（关着时一圈虚线）
      if item == .dockPreviewSwitcherPreview {
        Group {
          if preview {
            DockPreviewPaneShot(kind: .notes, title: Text("下周三评审"))
              .overlay(
                RoundedRectangle(cornerRadius: 5, style: .continuous).strokeBorder(
                  Style.brand.opacity(0.7), lineWidth: 1.5))
          } else {
            PaneGhost(radius: 5)
          }
        }
        .frame(width: 118, height: 76)
        .paneSpot(Spot.preview)
        .offset(x: 128, y: 16)
      }
      dock().opacity(0.9)
      VStack(spacing: 6) {
        if switcherShown {
          switcher
            .scaleEffect(scale)
            .paneSpot(Spot.switcher, also: [Spot.cell, Spot.title, Spot.badge])
            .transition(.opacity.combined(with: .scale(scale: 0.96)))
        } else {
          // 还没出来 / 收走了：圈落在它会出来的地方
          Color.clear.frame(width: 190, height: 80).paneSpot(Spot.switcher)
        }
        keys(modifier: replaceCmdTab ? "⌘" : "⌥")
          .opacity(held ? 1 : 0.45)
          .paneSpot(Spot.keys, also: [Spot.switcher])
      }
      .frame(width: Self.size.width, height: Self.size.height - 20)
      .offset(y: 8)
    }
  }

  @ViewBuilder private var switcher: some View {
    let cells = cells
    let shape = RoundedRectangle(cornerRadius: 9, style: .continuous)
    Group {
      switch shownLook {
      case .thumbnails: thumbnails(cells)
      case .icons: icons(cells)
      case .titles: titles(cells)
      }
    }
    .padding(6)
    .background(.regularMaterial, in: shape)
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.25), radius: 7, y: 3)
  }

  /// 顶上一行：选中那扇的 App 图标和名字
  private func header(_ cell: Cell?) -> some View {
    HStack(spacing: 4) {
      if let cell {
        let app = Self.app(cell.app)
        PaneAppIcon(bundle: app.bundle, symbol: app.symbol, color: app.color)
          .frame(width: 10, height: 10)
        Text(verbatim: AppIcons.name(for: app.bundle) ?? "")
          .font(.system(size: 7, weight: .semibold)).lineLimit(1)
      }
    }
    .frame(height: 11)
  }

  private func thumbnails(_ cells: [Cell]) -> some View {
    let rows = stride(from: 0, to: cells.count, by: 4).map {
      Array(cells[$0..<min($0 + 4, cells.count)])
    }
    return VStack(alignment: .leading, spacing: 3) {
      header(cells.indices.contains(selected) ? cells[selected] : nil)
      ForEach(rows.indices, id: \.self) { row in
        HStack(spacing: 3) {
          ForEach(rows[row]) { cell in
            thumbnail(cell, selected: cells.firstIndex(of: cell) == selected)
          }
        }
      }
    }
  }

  private func thumbnail(_ cell: Cell, selected: Bool) -> some View {
    let ghost = !listed(cell)
    return VStack(spacing: 1.5) {
      ZStack(alignment: .bottomLeading) {
        if ghost {
          PaneGhost(radius: 3)
        } else {
          DockPreviewPaneShot(kind: cell.kind, title: nil)
        }
        if showsBadges, !ghost, let symbol = badge(cell.state) {
          Image(systemName: symbol)
            .font(.system(size: 4.5, weight: .bold))
            .foregroundStyle(.white)
            .frame(width: 8, height: 8)
            .background(.black.opacity(0.7), in: Circle())
            .padding(1.5)
            .paneSpot(Spot.badge, also: Self.switcherParts)
        }
      }
      .frame(width: 44, height: 28)
      .opacity(cell.state == .minimized && tucked == .last ? 0.55 : 1)
      if showsTitles {
        Text(plain: cell.title).font(.system(size: 4.8)).lineLimit(1).frame(width: 44)
          .modifier(TitleSpot(on: selected))
      }
    }
    .padding(2)
    .background(
      RoundedRectangle(cornerRadius: 4, style: .continuous).fill(
        selected ? Style.selectedFill : .clear)
    )
    .modifier(CellSpot(on: cell.state == pointedState && pointedState != nil))
  }

  /// 角上的小标记
  private func badge(_ state: Cell.State) -> String? {
    switch state {
    case .minimized: "minus"
    case .otherSpace: "rectangle.on.rectangle"
    case .otherScreen: "display"
    default: nil
    }
  }

  private func icons(_ cells: [Cell]) -> some View {
    // 合成一格：一个 App 一格，右上角写有几扇
    var shown: [Cell] = []
    var counts: [Int: Int] = [:]
    for cell in cells {
      counts[cell.app, default: 0] += 1
      if !merges || !shown.contains(where: { $0.app == cell.app }) { shown.append(cell) }
    }
    let chosen = shown.indices.contains(selected) ? shown[selected] : shown.first
    return VStack(spacing: 4) {
      header(chosen)
      HStack(spacing: 3) {
        ForEach(shown) { cell in
          let app = Self.app(cell.app)
          let count = merges ? counts[cell.app] ?? 1 : 1
          let ghost = !listed(cell)
          Group {
            if ghost {
              PaneGhost(radius: 5)
            } else {
              PaneAppIcon(bundle: app.bundle, symbol: app.symbol, color: app.color)
            }
          }
          .frame(width: 22, height: 22)
          .opacity(cell.state == .minimized || cell.state == .windowless ? 0.55 : 1)
          .overlay(alignment: .topTrailing) {
            if count > 1 {
              Text(verbatim: "\(count)")
                .font(.system(size: 5.5, weight: .bold)).foregroundStyle(.white)
                .frame(width: 8, height: 8).background(Style.brand, in: Circle())
                .offset(x: 2, y: -2)
            }
          }
          .padding(3)
          .background(
            RoundedRectangle(cornerRadius: 5, style: .continuous).fill(
              cell == chosen ? Style.selectedFill : .clear)
          )
          .modifier(
            CellSpot(
              on: (item == .dockPreviewSwitcherMerges && cell.app == 1)
                || (cell.state == pointedState && pointedState != nil)))
        }
      }
      if let chosen {
        Text(plain: chosen.title).font(.system(size: 6)).foregroundStyle(.secondary).lineLimit(1)
      }
    }
  }

  private func titles(_ cells: [Cell]) -> some View {
    VStack(alignment: .leading, spacing: 0) {
      ForEach(cells) { cell in
        let app = Self.app(cell.app)
        HStack(spacing: 4) {
          if listed(cell) {
            PaneAppIcon(bundle: app.bundle, symbol: app.symbol, color: app.color)
              .frame(width: 9, height: 9)
          } else {
            PaneGhost(radius: 2).frame(width: 9, height: 9)
          }
          Text(plain: cell.title).font(.system(size: 6)).lineLimit(1)
          Spacer(minLength: 4)
          Text(verbatim: AppIcons.name(for: app.bundle) ?? "")
            .font(.system(size: 5)).foregroundStyle(.secondary).lineLimit(1)
        }
        .padding(.horizontal, 3)
        .frame(width: 130, height: 11)
        .opacity(cell.state == .minimized ? 0.55 : 1)
        .background(
          RoundedRectangle(cornerRadius: 3, style: .continuous).fill(
            cells.firstIndex(of: cell) == selected ? Style.selectedFill : .clear)
        )
        .modifier(CellSpot(on: cell.state == pointedState && pointedState != nil))
      }
    }
  }

  // MARK: 显示在

  private var screensScene: some View {
    let chosen =
      switch screen {
      case .mouse: 0
      case .main: 1
      case .front: 2
      }
    return ZStack(alignment: .topLeading) {
      LinearGradient(
        colors: [Color.primary.opacity(0.04), Color.primary.opacity(0.1)], startPoint: .top,
        endPoint: .bottom)
      HStack(alignment: .bottom, spacing: 6) {
        ForEach(0..<3, id: \.self) { index in
          display(index, chosen: chosen == index)
        }
      }
      .frame(width: Self.size.width, height: Self.size.height)
    }
  }

  /// 一块屏幕：0 鼠标在这儿、1 有菜单栏（主屏幕）、2 前台窗口在这儿；选的那块中间出切换器
  private func display(_ index: Int, chosen: Bool) -> some View {
    let size = CGSize(width: 78, height: 54)
    return VStack(spacing: 3) {
      ZStack(alignment: .topLeading) {
        // 只有主屏幕有菜单栏
        if index == 1 {
          PaneDesk(size: size)
        } else {
          LinearGradient(
            colors: AppearanceThumbnail.wallpaper(dark: colorScheme == .dark), startPoint: .top,
            endPoint: .bottom)
        }
        if index == 2 {
          DockPreviewPaneShot(kind: .notes, title: nil).frame(width: 40, height: 26).offset(
            x: 30, y: 18)
        }
        if index == 0 {
          DemoPointer().scaleEffect(0.8).position(x: 60, y: 40)
        }
        if chosen {
          HStack(spacing: 2) {
            ForEach([DockPreviewPaneShot.Kind.web, .notes, .terminal], id: \.self) {
              DockPreviewPaneShot(kind: $0, title: nil).frame(width: 14, height: 10)
            }
          }
          .padding(3)
          .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 4, style: .continuous))
          .frame(width: size.width, height: size.height)
          .transition(.opacity)
        }
      }
      .frame(width: size.width, height: size.height)
      .clipShape(RoundedRectangle(cornerRadius: 3, style: .continuous))
      .overlay(
        RoundedRectangle(cornerRadius: 3, style: .continuous).strokeBorder(.black, lineWidth: 2)
      )
      .modifier(ScreenSpot(on: chosen))
      Group {
        switch index {
        case 0: Text("鼠标所在")
        case 1: Text("主屏幕")
        default: Text("前台窗口")
        }
      }
      .font(.system(size: 6.5, weight: chosen ? .semibold : .regular))
      .foregroundStyle(chosen ? .primary : .secondary)
    }
  }
}

/// 指着的那一格（列哪些窗口、名单里的、合成的那一格）描它；别的格子不单独淡（整个切换器是一块）
private struct CellSpot: ViewModifier {
  let on: Bool
  func body(content: Content) -> some View {
    if on {
      content.paneSpot(DockPreviewPane.Spot.cell, also: DockPreviewPane.switcherParts)
    } else {
      content
    }
  }
}

/// 选中那张的标题
private struct TitleSpot: ViewModifier {
  let on: Bool
  func body(content: Content) -> some View {
    if on {
      content.paneSpot(DockPreviewPane.Spot.title, also: DockPreviewPane.switcherParts)
    } else {
      content
    }
  }
}

private struct ScreenSpot: ViewModifier {
  let on: Bool
  func body(content: Content) -> some View {
    if on { content.paneSpot(DockPreviewPane.Spot.screen) } else { content }
  }
}

/// 一扇窗口的缩略图：标题栏（三个点，给了标题时居中写着）+ 写实的内容（网页、天气、备忘录、终端、访达、照片、邮件）
struct DockPreviewPaneShot: View {
  enum Kind: Hashable { case web, weather, notes, terminal, finder, photos, mail }
  let kind: Kind
  let title: Text?
  @Environment(\.colorScheme) private var colorScheme

  var body: some View {
    GeometryReader { proxy in
      let height = proxy.size.height
      // 字跟着窗口大小走：缩略图里看得出是字就行
      let font = max(3, height * 0.075)
      VStack(spacing: 0) {
        HStack(spacing: max(1.5, height * 0.025)) {
          ForEach([Color.red, .yellow, .green], id: \.self) {
            Circle().fill($0.opacity(0.8)).frame(width: height * 0.05, height: height * 0.05)
          }
          Spacer(minLength: 0)
        }
        .padding(.horizontal, height * 0.05)
        .frame(height: height * 0.12)
        .overlay {
          title?.font(.system(size: font * 1.05, weight: .semibold)).foregroundStyle(.secondary)
            .lineLimit(1).padding(.horizontal, height * 0.3)
        }
        content(font: font)
          .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
          .clipped()
      }
    }
    .background(Color(nsColor: .windowBackgroundColor))
    .clipShape(RoundedRectangle(cornerRadius: 3, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 3, style: .continuous).hairlineBorder())
    .shadow(color: .black.opacity(0.18), radius: 2, y: 1)
  }

  @ViewBuilder private func content(font: CGFloat) -> some View {
    switch kind {
    case .web:
      VStack(alignment: .leading, spacing: font * 0.4) {
        Text(verbatim: "developer.apple.com").font(.system(size: font * 0.85))
          .foregroundStyle(.secondary).lineLimit(1)
          .padding(.horizontal, font).frame(maxWidth: .infinity)
          .background(Style.inputFill, in: Capsule())
        PaneWebHero().frame(maxWidth: .infinity).frame(height: font * 4.2)
          .clipShape(RoundedRectangle(cornerRadius: 1.5))
        Text("Swift 6.2 新功能").font(.system(size: font * 1.2, weight: .bold)).lineLimit(1)
        Text("更快的编译、更安全的并发").font(.system(size: font)).foregroundStyle(.secondary)
          .lineLimit(1)
      }
      .padding(font * 0.7)
    case .weather:
      ZStack(alignment: .topLeading) {
        LinearGradient(
          colors: [
            Color(red: 0.3, green: 0.55, blue: 0.9), Color(red: 0.55, green: 0.75, blue: 0.95),
          ],
          startPoint: .top, endPoint: .bottom)
        VStack(alignment: .leading, spacing: font * 0.3) {
          Text("北京").font(.system(size: font * 1.2, weight: .semibold))
          Text(verbatim: "12°").font(.system(size: font * 3.2, weight: .light))
          HStack(spacing: font * 0.6) {
            ForEach(
              ["sun.max.fill", "cloud.sun.fill", "cloud.fill", "cloud.rain.fill"], id: \.self
            ) {
              Image(systemName: $0).font(.system(size: font * 1.3))
            }
          }
          .symbolRenderingMode(.multicolor)
        }
        .foregroundStyle(.white)
        .padding(font)
      }
    case .notes:
      HStack(spacing: 0) {
        VStack(alignment: .leading, spacing: font * 0.5) {
          Text("下周三评审").font(.system(size: font * 0.9, weight: .semibold)).lineLimit(1)
            .padding(.horizontal, font * 0.3)
            .background(Color.yellow.opacity(0.45), in: RoundedRectangle(cornerRadius: 1))
          Text("购物清单").font(.system(size: font * 0.9)).lineLimit(1)
        }
        .padding(font * 0.6)
        .frame(maxHeight: .infinity, alignment: .top)
        .frame(width: font * 9)
        .background(Color.primary.opacity(0.05))
        VStack(alignment: .leading, spacing: font * 0.45) {
          Text("下周三评审").font(.system(size: font * 1.3, weight: .bold)).lineLimit(1)
          Text("· 定 0.12 的范围").font(.system(size: font)).lineLimit(1)
          Text("· 演示右边的窗格").font(.system(size: font)).lineLimit(1)
          Text("· 上午 10 点，三楼").font(.system(size: font)).lineLimit(1)
        }
        .padding(font * 0.7)
      }
    case .terminal:
      VStack(alignment: .leading, spacing: font * 0.35) {
        Text(verbatim: "~/kitty-tools % swift build")
        Text(verbatim: "Compiling KittyTools (312 sources)")
        Text(verbatim: "Build complete! (41.6s)").foregroundStyle(.green)
        Text(verbatim: "~/kitty-tools % ▌")
      }
      .font(.system(size: font, design: .monospaced))
      .foregroundStyle(.white.opacity(0.85))
      .lineLimit(1)
      .padding(font * 0.7)
      .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
      .background(Color(white: 0.1))
    case .finder:
      HStack(spacing: 0) {
        VStack(alignment: .leading, spacing: font * 0.5) {
          Text("桌面")
          Text("文稿")
          Text("下载")
        }
        .font(.system(size: font * 0.9))
        .padding(font * 0.6)
        .frame(maxHeight: .infinity, alignment: .top)
        .frame(width: font * 7, alignment: .leading)
        .background(Color.primary.opacity(0.05))
        HStack(alignment: .top, spacing: font * 0.8) {
          ForEach([UTType.folder, .pdf, .png], id: \.self) {
            PaneFileIcon(type: $0).frame(width: font * 4, height: font * 4)
          }
        }
        .padding(font)
      }
    case .photos:
      LazyVGrid(
        columns: Array(repeating: GridItem(.flexible(), spacing: 1), count: 3), spacing: 1
      ) {
        ForEach(0..<6, id: \.self) { index in
          PanePhoto().hueRotation(.degrees(Double(index) * 40)).aspectRatio(1.3, contentMode: .fill)
        }
      }
      .padding(font * 0.5)
    case .mail:
      VStack(alignment: .leading, spacing: font * 0.5) {
        ForEach(0..<3, id: \.self) { index in
          VStack(alignment: .leading, spacing: 0) {
            Text(verbatim: ["Apple Developer", "GitHub", "WWDC"][index])
              .font(.system(size: font, weight: .semibold))
            Text("下周三评审").font(.system(size: font * 0.9)).foregroundStyle(.secondary)
          }
          .lineLimit(1)
        }
      }
      .padding(font * 0.7)
    }
  }
}
