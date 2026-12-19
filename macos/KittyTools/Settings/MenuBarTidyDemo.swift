// 设置 › 菜单栏收纳「高级…」里行尾 ⓘ 弹出框的小舞台（2026-12-11 做的页头舞台，2026-12-17「设置的演示」第 6 批起「高级…」的行在 ⓘ 里
// 演同一段；2026-12-18 页面外面的行改成右边的演示窗格 MenuBarTidyPane.swift，这里只剩 ⓘ 那一种）。
// 一小块屏幕：整条菜单栏（苹果菜单和两个菜单、右端收起的三个、小箭头、常显的 Kitty、Wi‑Fi、控制中心、时钟），指针在上面点、悬停、滚动；
// 下面一行「怎么做 → 会怎样」。几段——点小箭头（在菜单栏上露出来或打开面板，照「点小箭头」，「有刘海时用面板」看这台有没有刘海，
// 同 MenuBarTidy.clickShowsPanel；露出来的过一会儿收回）、悬停 / 点空白处 / 滚动三种展开方式、麦克风（开会的窗口出来，收起的全部
// 露出来、菜单栏上出系统的麦克风提示，之后照常收回）；围着一个强调色的图标（「这一个」）的几段：切换 App 时收回、指针移到时钟上先放开
// （关着点了没反应）、记下菜单里的项（开两次菜单、再搜得到）、收起方式（白名单 / 系统开关拨系统设置里的开关）、刚打开的 App 先露 8 秒
// （一圈走满再收）、配置档（条件满足时换一套）、演示模式和截图录屏投屏时自动打开（要藏的那个露不出来）。
// 弹出框开着就一直轮着演这一段；关着的照样演、字是灰的「· 关着」。图标是摆出来的符号，不读真菜单栏、不碰白名单、不写偏好。

import SwiftUI

/// 演哪一段
enum MenuBarTidyDemoScene: Hashable {
  /// 点小箭头露出来（「点小箭头」「在菜单栏上显示小箭头」）
  case chevron
  /// 展开方式：悬停在空白处、点空白处、在菜单栏上滚动
  case hover, clickEmpty, scroll
  /// 麦克风开始用：全部露出来一次（15–26 没有这一行）
  case capture
  /// 切换 App 时收回
  case collapseOnSwitch
  /// 指针移到系统图标上时先放开（时钟点得动）
  case systemRelease
  /// 记下图标菜单里的项：开过两次的菜单搜得到
  case remembersMenus
  /// 收起方式：白名单 / 系统开关
  case engine
  /// 刚打开的 App 先露 8 秒
  case showNewApps
  /// 配置档：条件满足时换一套
  case profiles
  /// 演示模式；截图、录屏和投屏时自动打开
  case present, presentAuto
}

/// 舞台上此刻的样子
struct MenuBarTidyDemoFrame: Equatable {
  /// 指针在哪：下面一点、菜单栏空白处、小箭头上、时钟上、「这一个」图标上
  enum Spot { case away, empty, chevron, clock, star }

  /// 屏幕上出了什么：别的 App 的窗口到了前面、时钟的面板 / 点了没反应、图标的菜单、搜索、收起方式（系统设置的开关或白名单）、
  /// 右下角一个标记（条件、演示模式）、截图的框
  enum Event: Equatable {
    case none, window, clockPanel, blocked, menu, search, engine, capture
    case badge(String)
  }

  /// 收起的露出来了（点小箭头开面板时是面板开着）
  var open = false
  var pointer = Spot.away
  /// 按下去那一下（尖上一圈）
  var click = false
  /// 滚轮：1 往下拉、-1 往上推、0 没在滚
  var wheel = 0
  /// 自动收回的那一圈走了多少（0 … 1）
  var ring = 0.0
  /// 麦克风在用：开会的窗口出来了（露出来时菜单栏上还有系统的麦克风提示）
  var mic = false
  /// 「这一个」收着也露出来（刚打开）
  var peek = false
  /// 「这一个」不露（演示模式）
  var veil = false
  /// 「这一个」外面那一圈走了多少（刚打开的露 8 秒）
  var starRing = 0.0
  /// 配置档换到另一套了（「这一个」从常显换成收起）
  var alt = false
  var event = Event.none

  /// 减弱动态效果时的那一张（开着的样子；关着的由舞台照设置再改，MenuBarTidyDemo.rest）
  static func still(_ scene: MenuBarTidyDemoScene) -> Self {
    switch scene {
    case .chevron: Self(open: true, pointer: .chevron)
    case .hover, .clickEmpty: Self(open: true, pointer: .empty)
    case .scroll: Self(open: true, pointer: .empty, wheel: 1)
    case .capture: Self(open: true, mic: true)
    case .collapseOnSwitch: Self(event: .window)
    case .systemRelease: Self(open: true, pointer: .clock, event: .clockPanel)
    case .remembersMenus: Self(event: .search)
    case .engine: Self(event: .engine)
    case .showNewApps: Self(peek: true, starRing: 0.6, event: .window)
    case .profiles: Self(alt: true)
    case .present: Self(open: true, veil: true, event: .badge(MenuBarTidy.presentSymbol))
    case .presentAuto: Self(open: true, veil: true, event: .capture)
    }
  }
}

struct MenuBarTidyDemo: View {
  /// 演哪一段（一直轮着）
  let scene: MenuBarTidyDemoScene
  /// 截图自检：摆这一段的某一步（不演）
  let staged: MenuBarTidyDemoFrame?
  /// 这台 Mac 有没有刘海（「有刘海时用面板」照它）
  private let notch: Bool
  /// 演示模式此刻开没开（MenuBarTidy.isPresenting，不在偏好里）
  private let presenting: Bool
  /// 设了条件的配置档的第一个条件（nil = 都只手动换）
  private let profileTrigger: MenuBarSections.Condition?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @AppStorage(Prefs.menuBarTidyClick) private var click = MenuBarSections.Click.auto.rawValue
  @AppStorage(Prefs.menuBarTidyChevron) private var chevron = true
  @AppStorage(Prefs.menuBarTidyRehide) private var rehide = 10
  @AppStorage(Prefs.menuBarTidyHover) private var hover = false
  @AppStorage(Prefs.menuBarTidyHoverDelay) private var hoverDelay = 0.4
  @AppStorage(Prefs.menuBarTidyClickEmpty) private var clickEmpty = false
  @AppStorage(Prefs.menuBarTidyScroll) private var scroll = false
  @AppStorage(Prefs.menuBarTidyCaptureExpands) private var captureExpands = true
  @AppStorage(Prefs.menuBarTidyCollapseOnSwitch) private var collapseOnSwitch = false
  @AppStorage(Prefs.menuBarTidySystemRelease) private var systemRelease = true
  @AppStorage(Prefs.menuBarTidyRemembersMenus) private var remembersMenus = true
  @AppStorage(Prefs.menuBarTidyEngine) private var engine = "allowList"
  @AppStorage(Prefs.menuBarTidyShowNewApps) private var showNewApps = true
  @AppStorage(Prefs.menuBarTidyPresentAuto) private var presentAuto = true
  /// Kitty 自己的图标照 设置 › 通用 › 菜单栏「图标样式」画（单色剪影跟着字色）
  @AppStorage(Prefs.statusItemStyle) private var kittyStyle = StatusItem.IconStyle.template.rawValue
  @State private var frame: MenuBarTidyDemoFrame

  /// notch：nil = 看这台 Mac 的屏（截图自检给定）
  init(
    _ scene: MenuBarTidyDemoScene, staged: MenuBarTidyDemoFrame? = nil, notch: Bool? = nil,
    presenting: Bool = false, profileTrigger: MenuBarSections.Condition? = nil
  ) {
    self.scene = scene
    self.staged = staged
    // 同 MenuBarTidy.clickShowsPanel 找不到小箭头时看的那块屏
    self.notch = notch ?? NSScreen.main.map { Island.notchRect(of: $0) != nil } ?? false
    self.presenting = presenting
    self.profileTrigger = profileTrigger
    _frame = State(initialValue: staged ?? .still(scene))
  }

  /// 点小箭头开面板（同 MenuBarTidy.clickShowsPanel）
  private var opensPanel: Bool {
    switch MenuBarSections.Click(rawValue: click) ?? .auto {
    case .bar: false
    case .panel: true
    case .auto: notch
    }
  }

  /// 面板开着（点小箭头、点空白处、悬停、往下拉会开，名单那一行从面板里点）；别的露出来都在菜单栏上
  private var panelOpen: Bool { (frame.open && showsPanel) || frame.panel }
  private var barOpen: Bool { frame.open && !showsPanel }
  /// 这一幕的展开方式该用面板（点空白处、悬停、滚动都同点小箭头，MenuBarSections.emptyClick、MenuBarTidy.onExpand）
  private var showsPanel: Bool {
    [.chevron, .clickEmpty, .hover, .scroll].contains(scene) && opensPanel
  }
  /// 悬停、往下拉的结果
  private var revealResult: String { opensPanel ? String(localized: "打开面板") : Self.reveal }

  /// 照哪些设置演：任何一样变了都从头来（.task(id:) 的 id）
  private var values: [String] {
    [
      click, "\(chevron)", "\(rehide)", "\(hover)", "\(hoverDelay)", "\(clickEmpty)", "\(scroll)",
      "\(captureExpands)", "\(collapseOnSwitch)", "\(systemRelease)", "\(remembersMenus)", engine,
      "\(showNewApps)", "\(presentAuto)", "\(presenting)", profileTrigger?.code ?? "",
      "\(reduceMotion)",
    ]
  }

  /// 弹出框开着就一直演（它自己是一扇窗口，不看设置窗在不在前面）；截图自检、减弱动态效果时只摆一张
  var body: some View {
    stage.task(id: values) {
      guard staged == nil, !reduceMotion else {
        withTransaction(.instant) { frame = staged ?? rest(scene) }
        return
      }
      while !Task.isCancelled { await cycle(scene) }
    }
  }

  /// ⓘ 弹出框（InfoDemoPopover 那块 104 高）：一小块屏幕（菜单栏按 popover 倍画）、指针画在上面，下面一行说明
  private var stage: some View {
    StagePlainCanvas(caption: caption) {
      DemoDesk(window: 0, menuBar: Self.bar * Self.popover) { size in
        screen(size, s: Self.popover)
      }
      .frame(width: 272, height: 66)
      .clipShape(RoundedRectangle(cornerRadius: 7, style: .continuous))
    }
  }

  /// 静止帧照这一页的设置摆：关着的那几段摆关着的样子
  private func rest(_ scene: MenuBarTidyDemoScene) -> MenuBarTidyDemoFrame {
    var frame = MenuBarTidyDemoFrame.still(scene)
    switch scene {
    case .collapseOnSwitch: frame.open = !collapseOnSwitch
    case .systemRelease where !systemRelease:
      frame.open = false
      frame.event = .blocked
    case .showNewApps where !showNewApps:
      frame.peek = false
      frame.starRing = 0
    case .profiles: frame.event = .badge(triggerSymbol)
    case .present where !presenting:
      frame.veil = false
      frame.event = .none
    case .presentAuto where !presentAuto: frame.veil = false
    default: break
    }
    return frame
  }

  // MARK: 说明

  /// 「点一下小箭头 → 在菜单栏上露出来」；关着的灰字
  private var caption: Text {
    switch scene {
    case .chevron:
      .demoCaption(
        String(localized: "点一下小箭头"),
        result: chevron
          ? (opensPanel ? String(localized: "打开面板") : String(localized: "在菜单栏上露出来")) : nil,
        unset: .off)
    case .hover:
      .demoCaption(String(localized: "悬停在空白处"), result: hover ? revealResult : nil, unset: .off)
    case .clickEmpty:
      .demoCaption(
        String(localized: "点空白处"),
        result: clickEmpty
          ? (opensPanel ? String(localized: "打开面板") : String(localized: "露出来，再点收回去")) : nil,
        unset: .off)
    case .scroll:
      frame.wheel < 0
        ? Text.demoCaption(
          String(localized: "往上推"), result: scroll ? String(localized: "收回去") : nil, unset: .off)
        : Text.demoCaption(
          String(localized: "往下拉"), result: scroll ? revealResult : nil, unset: .off)
    case .rehide:
      rehide == 0
        ? Text.demoCaption(String(localized: "露出来以后不收回"), result: String(localized: "再点一下小箭头"))
        : Text.demoCaption(
          String(localized: "露出 \(MenuBarTidyTab.rehideTitle(rehide))后"),
          result: String(localized: "自己收回去"))
    case .capture:
      .demoCaption(
        String(localized: "麦克风开始用"), result: captureExpands ? String(localized: "用着时一直露着") : nil,
        unset: .off)
    default: laterCaption
    }
  }

  /// 第 6 批加的那几段
  private var laterCaption: Text {
    switch scene {
    case .collapseOnSwitch:
      .demoCaption(
        String(localized: "切到别的 App"), result: collapseOnSwitch ? String(localized: "收回去") : nil,
        unset: .off)
    case .systemRelease:
      .demoCaption(
        String(localized: "指针移到时钟上"), result: systemRelease ? String(localized: "先放开，点得动") : nil,
        unset: .off)
    case .remembersMenus:
      .demoCaption(
        String(localized: "打开同一菜单两次"),
        result: remembersMenus ? String(localized: "搜得到里面的项") : nil, unset: .off)
    case .engine:
      engine == "systemSwitch"
        ? Text.demoCaption(String(localized: "系统开关"), result: String(localized: "拨系统设置里的开关"))
        : Text.demoCaption(String(localized: "白名单"), result: String(localized: "系统只显示没收起的"))
    case .showNewApps:
      .demoCaption(
        String(localized: "打开收起的 App"), result: showNewApps ? String(localized: "图标先露 8 秒") : nil,
        unset: .off)
    case .profiles:
      if let profileTrigger {
        .demoCaption(
          Self.sentenceStart(MenuBarTidyTab.conditionShort(profileTrigger)),
          result: String(localized: "换到那一套配置档"))
      } else {
        .demoCaption(String(localized: "换一套配置档"), result: String(localized: "收起的跟着换"))
      }
    case .present:
      .demoCaption(
        String(localized: "演示模式"), result: presenting ? String(localized: "要藏的 App 点也不出") : nil,
        unset: .off)
    case .presentAuto:
      .demoCaption(
        String(localized: "截图、录屏、投屏时"),
        result: presentAuto ? String(localized: "自动藏起要藏的 App") : nil,
        unset: .off)
    default: Text(verbatim: "")
    }
  }

  /// 条件的短说法是句子中间的写法（英文小写开头）：放在说明开头时首字母大写
  private static func sentenceStart(_ text: String) -> String {
    text.prefix(1).uppercased() + text.dropFirst()
  }

  private static var reveal: String { String(localized: "露出收起的图标") }

  // MARK: 菜单栏

  /// 收起的那三个（摆出来的符号，不是谁家的 App）
  private static let hidden = ["cloud", "gauge.with.dots.needle.33percent", "music.note"]
  /// 原尺寸的菜单栏：多高、一个图标占多宽、小箭头、时钟、右边留白
  private static let bar: CGFloat = 24
  private static let slot: CGFloat = 19
  private static let chevronSlot: CGFloat = 14
  private static let clock: CGFloat = 32
  private static let pad: CGFloat = 6
  /// 面板一格多宽、格间距、四周留白（原尺寸）
  private static let tile: CGFloat = 22
  private static let tileGap: CGFloat = 3
  private static let panelPad: CGFloat = 5
  /// 弹出框里那一小块屏幕按原尺寸的几分之几画
  private static let popover: CGFloat = 0.8
  /// 自动收回那一圈、刚打开的 App 露着的那一圈走多久（真的是设的秒数、8 秒）
  private static let ringSeconds = 1.6

  /// 「这一个」在哪一段（nil = 这一段没有它）
  private enum Place { case shown, hidden }

  private var starPlace: Place? {
    switch scene {
    case .remembersMenus, .showNewApps, .present, .presentAuto: .hidden
    case .profiles: frame.alt ? .hidden : .shown
    default: nil
    }
  }

  /// 「这一个」此刻看不看得见
  private var starVisible: Bool {
    guard let place = starPlace, !frame.veil else { return false }
    switch place {
    case .shown: return true
    case .hidden: return barOpen || frame.peek
    }
  }

  private var starSymbol: String {
    switch scene {
    case .showNewApps: "sparkle"
    case .present, .presentAuto: "bubble.left.fill"
    case .remembersMenus: "list.bullet"
    default: "app.badge"
    }
  }

  /// 系统的麦克风提示露着
  private var pillShown: Bool { frame.mic && barOpen }

  /// 小箭头右边那一截多宽（常显的「这一个」、Kitty、Wi‑Fi、麦克风提示、控制中心、时钟、右边留白）
  private var rightWidth: CGFloat {
    Self.pad + Self.clock + 3 * Self.slot + (pillShown ? 24 : 0)
      + (starPlace == .shown && starVisible ? Self.slot : 0)
  }

  /// 小箭头的正中离右边多远
  private var chevronFromRight: CGFloat { rightWidth + Self.chevronSlot / 2 }

  /// 「这一个」的正中离右边多远（看不见时按它该在的地方算：面板、菜单从那里出来）
  private var starFromRight: CGFloat {
    switch starPlace {
    case .shown: rightWidth - Self.slot / 2
    case .hidden, nil: rightWidth + Self.chevronSlot + Self.slot / 2
    }
  }

  /// 面板里列「这一个」（它收着的时候）
  private var starInPanel: Bool {
    starPlace != nil && starPlace != .shown && !frame.veil
  }

  /// 菜单栏右端那一排和小箭头下面的面板、图标的菜单、时钟的面板、指针
  private func corner(_ size: CGSize, scale s: CGFloat) -> some View {
    ZStack(alignment: .topLeading) {
      items(s)
        .frame(width: size.width, height: Self.bar * s, alignment: .trailing)
      panel(s)
        .position(x: size.width - chevronFromRight * s, y: (Self.bar + 4 + 16) * s)
      dropdowns(size, s)
      pointerView(size, s)
    }
    .frame(width: size.width, height: size.height, alignment: .topLeading)
  }

  /// 左到右：收起的三个、（收起的「这一个」）、小箭头、（常显的「这一个」）、Kitty、Wi‑Fi、
  /// （系统的麦克风提示）、控制中心、时钟。收起的往小箭头那边缩没
  private func items(_ s: CGFloat) -> some View {
    let open = barOpen
    let pill = pillShown
    return HStack(spacing: 0) {
      ForEach(Self.hidden, id: \.self) { symbol in
        icon(symbol, s)
          .scaleEffect(open ? 1 : 0.4, anchor: .trailing)
          .opacity(open ? 1 : 0)
          .frame(width: open ? Self.slot * s : 0, alignment: .trailing)
      }
      if starPlace == .hidden { starIcon(s) }
      chevronView(s)
      if starPlace == .shown { starIcon(s) }
      Image(nsImage: StatusItem.IconStyle(pref: kittyStyle).image).resizable()
        .aspectRatio(contentMode: .fit).frame(height: 13 * s)
        .frame(width: Self.slot * s)
      icon("wifi", s)
      Image(systemName: "mic.fill")
        .font(.system(size: 8 * s, weight: .semibold))
        .foregroundStyle(.white)
        .frame(width: 20 * s, height: 13 * s)
        .background(Color.orange, in: Capsule())
        .scaleEffect(pill ? 1 : 0.4)
        .opacity(pill ? 1 : 0)
        .frame(width: pill ? 24 * s : 0)
      icon("switch.2", s)
      Text(verbatim: "9:41")
        .font(.system(size: 11 * s, weight: .medium))
        .monospacedDigit()
        .frame(width: Self.clock * s)
    }
    .foregroundStyle(.primary)
    .padding(.trailing, Self.pad * s)
    .animation(open ? Style.Motion.pop.curve : Style.Motion.retract.curve, value: open)
    .animation(
      starVisible ? Style.Motion.pop.curve : Style.Motion.retract.curve, value: starVisible)
  }

  private func icon(_ symbol: String, _ s: CGFloat) -> some View {
    Image(systemName: symbol)
      .font(.system(size: 12 * s))
      .frame(width: Self.slot * s)
  }

  /// 「这一个」：强调色；刚打开的 App 外面一圈强调色走满（8 秒缩成 1.6 s）
  private func starIcon(_ s: CGFloat) -> some View {
    let visible = starVisible
    return Image(systemName: starSymbol)
      .font(.system(size: 11 * s, weight: .semibold))
      .foregroundStyle(Style.brand)
      .frame(width: Self.slot * s)
      .overlay {
        Circle()
          .trim(from: 0, to: frame.starRing)
          .stroke(Style.brand, style: StrokeStyle(lineWidth: 1.5 * s, lineCap: .round))
          .rotationEffect(.degrees(-90))
          .frame(width: 18 * s, height: 18 * s)
          .animation(
            frame.starRing > 0 ? Style.Curve.keyHold(seconds: Self.ringSeconds) : nil,
            value: frame.starRing)
      }
      .scaleEffect(visible ? 1 : 0.4, anchor: .trailing)
      .opacity(visible ? 1 : 0)
      .frame(width: visible ? Self.slot * s : 0, alignment: .trailing)
  }

  /// 小箭头：收着 ‹、露出来 ›（同真的）；自动收回时外面一圈强调色走满；关着「在菜单栏上显示小箭头」时淡
  private func chevronView(_ s: CGFloat) -> some View {
    Image(systemName: barOpen ? "chevron.right" : "chevron.left")
      .font(.system(size: 10 * s, weight: .semibold))
      .frame(width: Self.chevronSlot * s, height: Self.bar * s)
      .overlay {
        Circle()
          // 「不自动收回」时没有这一圈（静止帧也不画）
          .trim(from: 0, to: rehide > 0 ? frame.ring : 0)
          .stroke(Style.brand, style: StrokeStyle(lineWidth: 1.5 * s, lineCap: .round))
          .rotationEffect(.degrees(-90))
          .frame(width: 18 * s, height: 18 * s)
          // 走满那一段是匀速的（同 App 快捷键按住的那一圈）
          .animation(
            frame.ring > 0 ? Style.Curve.keyHold(seconds: Self.ringSeconds) : nil,
            value: frame.ring)
      }
      .opacity(chevron ? 1 : 0.3)
      .frame(width: Self.chevronSlot * s)
  }

  /// 点小箭头开的面板：收起的三个一格一个（「这一个」收着时排在最后一格）
  private func panel(_ s: CGFloat) -> some View {
    let open = panelOpen
    return HStack(spacing: Self.tileGap * s) {
      ForEach(Self.hidden, id: \.self) { symbol in
        tile(Image(systemName: symbol), color: Color.black.opacity(0.7), s)
      }
      if starInPanel {
        tile(Image(systemName: starSymbol), color: Style.brand, s)
      }
    }
    .padding(Self.panelPad * s)
    .background(ThumbnailBlock(radius: 7 * s))
    .scaleEffect(open ? 1 : 0.94, anchor: .top)
    .opacity(open ? 1 : 0)
    .animation(open ? Style.Motion.pop.curve : Style.Motion.retract.curve, value: open)
  }

  private func tile(_ image: Image, color: Color, _ s: CGFloat) -> some View {
    image
      .font(.system(size: 11 * s))
      .foregroundStyle(color)
      .frame(width: Self.tile * s, height: Self.tile * s)
      .background(
        Color.black.opacity(0.06), in: RoundedRectangle(cornerRadius: 5 * s, style: .continuous))
  }

  /// 菜单栏下面掉下来的：图标的菜单（第二项是记下来、搜得到的那一项）、时钟的面板、点了时钟没反应
  private func dropdowns(_ size: CGSize, _ s: CGFloat) -> some View {
    let event = frame.event
    let clockX = size.width - (Self.pad + Self.clock / 2) * s
    return ZStack(alignment: .topLeading) {
      if event == .menu {
        VStack(alignment: .leading, spacing: 4 * s) {
          ForEach([26.0, 32, 22], id: \.self) { width in
            Capsule()
              .fill(width == 32 ? Style.brand : Color.black.opacity(0.35))
              .frame(width: width * s, height: 3 * s)
          }
        }
        .padding(6 * s)
        .background(ThumbnailBlock(radius: 5 * s))
        .transition(.opacity.combined(with: .scale(scale: 0.94, anchor: .top)))
        .position(x: size.width - starFromRight * s, y: (Self.bar + 17) * s)
      }
      if event == .clockPanel {
        VStack(spacing: 4 * s) {
          ThumbnailBlock(radius: 4 * s).frame(width: 48 * s, height: 16 * s)
          ThumbnailBlock(radius: 4 * s).frame(width: 48 * s, height: 16 * s)
        }
        .padding(5 * s)
        .background(Color.black.opacity(0.12), in: RoundedRectangle(cornerRadius: 7 * s))
        .transition(.opacity.combined(with: .scale(scale: 0.94, anchor: .topTrailing)))
        .position(x: size.width - (Self.pad + 29) * s, y: (Self.bar + 24) * s)
      }
      if event == .blocked {
        Image(systemName: "xmark.circle.fill")
          .font(.system(size: 13 * s, weight: .semibold))
          .foregroundStyle(Color(nsColor: .systemOrange))
          .transition(.opacity.combined(with: .scale(scale: 0.6)))
          .position(x: clockX, y: (Self.bar + 11) * s)
      }
    }
    .frame(width: size.width, height: size.height, alignment: .topLeading)
    .animation(Style.Motion.pop.curve, value: event)
  }

  /// 指针（尖在那一点上）、按下去那一圈、滚轮往哪拨的箭头；s 同 corner
  private func pointerView(_ size: CGSize, _ s: CGFloat) -> some View {
    let tip =
      switch frame.pointer {
      case .away: CGPoint(x: size.width * 0.34, y: size.height * 0.7)
      // 空白在几个菜单和右端那一排之间
      case .empty: CGPoint(x: size.width * 0.42, y: Self.bar * s / 2)
      case .chevron: CGPoint(x: size.width - chevronFromRight * s, y: Self.bar * s / 2)
      case .clock: CGPoint(x: size.width - (Self.pad + Self.clock / 2) * s, y: Self.bar * s / 2)
      case .star: CGPoint(x: size.width - starFromRight * s, y: Self.bar * s / 2)
      }
    return ZStack {
      Circle()
        .strokeBorder(Style.brand, lineWidth: 1.5)
        .frame(width: 16, height: 16)
        .scaleEffect(frame.click ? 1 : 0.4)
        .opacity(frame.click ? 1 : 0)
        .animation(frame.click ? Style.Motion.pop.curve : Style.Curve.fadeIn, value: frame.click)
        .position(tip)
      Image(systemName: frame.wheel < 0 ? "chevron.up" : "chevron.down")
        .font(.system(size: 8, weight: .bold))
        .foregroundStyle(Style.brand)
        .opacity(frame.wheel == 0 ? 0 : 1)
        .animation(Style.Curve.fadeIn, value: frame.wheel)
        .position(x: tip.x + 14, y: tip.y + 13)
      DemoPointer().position(x: tip.x + 4, y: tip.y + 6)
    }
    .animation(Style.Curve.pointerTravel, value: frame.pointer)
  }

  // MARK: 小屏幕

  /// 整条菜单栏（苹果菜单和两个菜单、右端那一排；屏幕窄，不画刘海）、开会的窗口和这一段在屏幕上出的东西、指针；
  /// s：菜单栏按真的几分之几画
  private func screen(_ size: CGSize, s: CGFloat) -> some View {
    ZStack(alignment: .topLeading) {
      HStack(spacing: 7 * s) {
        Image(systemName: "apple.logo").font(.system(size: 10 * s))
        ForEach([22.0, 30], id: \.self) { width in
          Capsule().fill(Color.primary.opacity(0.35)).frame(width: width * s, height: 4 * s)
        }
      }
      .frame(height: Self.bar * s)
      .padding(.leading, 9 * s)
      ThumbnailBlock(radius: 5)
        .overlay {
          Image(systemName: "waveform")
            .font(.system(size: 16, weight: .medium))
            .foregroundStyle(Color.black.opacity(0.4))
        }
        .frame(width: 92, height: 44)
        .scaleEffect(frame.mic ? 1 : 0.94)
        .opacity(frame.mic ? 1 : 0)
        .animation(
          frame.mic ? Style.Motion.pop.curve : Style.Motion.retract.curve, value: frame.mic
        )
        .position(x: size.width * 0.56, y: eventY(size, s))
      events(size, s)
      corner(size, scale: s)
    }
    .frame(width: size.width, height: size.height, alignment: .topLeading)
  }

  /// 屏幕矮：屏上出的东西一律摆在菜单栏下面那块的正中
  private func eventY(_ size: CGSize, _ s: CGFloat) -> CGFloat {
    (Self.bar * s + size.height) / 2
  }

  /// 这一段在屏幕上出的东西（同一时刻只有一样）
  private func events(_ size: CGSize, _ s: CGFloat) -> some View {
    let event = frame.event
    let y = eventY(size, s)
    return ZStack(alignment: .topLeading) {
      switch event {
      case .window:
        VStack(spacing: 0) {
          Style.brand.opacity(0.45).frame(height: 8)
          Spacer(minLength: 0)
        }
        .frame(width: 110, height: 44)
        .background(ThumbnailBlock(radius: 5))
        .clipShape(RoundedRectangle(cornerRadius: 5, style: .continuous))
        .transition(.opacity.combined(with: .scale(scale: 0.94)))
        .position(x: size.width * 0.42, y: y)
      case .search:
        search.transition(.opacity.combined(with: .scale(scale: 0.94)))
          .position(x: size.width * 0.45, y: y)
      case .engine:
        engineView.transition(.opacity.combined(with: .scale(scale: 0.94)))
          .position(x: size.width * 0.4, y: y)
      case .capture:
        ZStack(alignment: .topLeading) {
          RoundedRectangle(cornerRadius: 2, style: .continuous)
            .strokeBorder(.white, style: StrokeStyle(lineWidth: 1, dash: [4, 3]))
          Circle().fill(Color(nsColor: .systemRed)).frame(width: 6, height: 6).offset(x: 5, y: 5)
        }
        .frame(width: 120, height: 44)
        .transition(.opacity)
        .position(x: size.width * 0.45, y: y)
      case .badge(let symbol):
        Image(systemName: symbol)
          .font(.system(size: 12, weight: .semibold))
          .foregroundStyle(Style.onBrand)
          .frame(width: 26, height: 26)
          .background(Style.brand, in: Circle())
          .transition(.opacity.combined(with: .scale(scale: 0.6)))
          .position(x: size.width - 22, y: size.height - 22)
      case .none, .clockPanel, .blocked, .menu:
        EmptyView()
      }
    }
    .frame(width: size.width, height: size.height, alignment: .topLeading)
    .animation(Style.Motion.pop.curve, value: event)
  }

  /// 搜索：上面一条输入框，下面那一行是记下来的菜单项（关着「记下」的搜不到，空着）
  private var search: some View {
    VStack(spacing: 4) {
      HStack(spacing: 5) {
        Image(systemName: "magnifyingglass").font(.system(size: 9, weight: .semibold))
          .foregroundStyle(Color.black.opacity(0.5))
        Capsule().fill(Color.black.opacity(0.3)).frame(width: 30, height: 3)
        Spacer(minLength: 0)
      }
      .padding(.horizontal, 7)
      .frame(width: 140, height: 18)
      .background(ThumbnailBlock(radius: 5))
      HStack(spacing: 5) {
        if remembersMenus {
          Image(systemName: starSymbol).font(.system(size: 8, weight: .semibold))
            .foregroundStyle(Style.brand)
          Capsule().fill(Style.brand).frame(width: 40, height: 3)
        } else {
          Capsule().fill(Color.black.opacity(0.12)).frame(width: 24, height: 3)
        }
        Spacer(minLength: 0)
      }
      .padding(.horizontal, 7)
      .frame(width: 140, height: 16)
      .background(
        remembersMenus ? Style.brand.opacity(0.18) : Color.clear,
        in: RoundedRectangle(cornerRadius: 4, style: .continuous)
      )
      .background(ThumbnailBlock(radius: 4))
    }
  }

  /// 收起方式：系统开关 = 一小扇系统设置，收起的两个 App 的开关跟着关；白名单 = 一张勾着几行的单子
  @ViewBuilder private var engineView: some View {
    if engine == "systemSwitch" {
      VStack(alignment: .leading, spacing: 5) {
        ForEach(0..<3, id: \.self) { row in
          HStack(spacing: 5) {
            Circle().fill(Color.black.opacity(0.25)).frame(width: 7, height: 7)
            Capsule().fill(Color.black.opacity(0.25)).frame(width: 30, height: 3)
            Spacer(minLength: 0)
            DemoToggleIndicator(isOn: row == 2 || barOpen).scaleEffect(0.6).frame(
              width: 16, height: 10)
          }
        }
      }
      .padding(8)
      .frame(width: 100, alignment: .top)
      .background(ThumbnailBlock(radius: 5))
    } else {
      VStack(alignment: .leading, spacing: 5) {
        ForEach(0..<3, id: \.self) { row in
          HStack(spacing: 5) {
            Image(systemName: row == 2 || barOpen ? "checkmark.circle.fill" : "circle")
              .font(.system(size: 8, weight: .semibold))
              .foregroundStyle(row == 2 || barOpen ? Style.brand : Color.black.opacity(0.3))
            Capsule().fill(Color.black.opacity(0.25)).frame(width: 34, height: 3)
          }
        }
      }
      .padding(8)
      .frame(width: 70, height: 50, alignment: .topLeading)
      .background(ThumbnailBlock(radius: 5))
    }
  }

  /// 配置档的条件在右下角画成什么
  private var triggerSymbol: String {
    profileTrigger.map(Self.symbol) ?? "arrow.2.squarepath"
  }

  /// 条件在屏幕右下角的标记（在前台另画一扇窗口到前面）
  static func symbol(_ condition: MenuBarSections.Condition) -> String {
    switch condition {
    case .frontmost: "macwindow"
    case .batteryBelow: "battery.25percent"
    case .charging: "battery.100percent.bolt"
    case .offline: "wifi.slash"
    case .focus: "moon.fill"
    case .meeting: "video.fill"
    case .externalDisplay: "display.2"
    }
  }

  // MARK: 演

  /// 一轮（每段从收着开始；切换 App 时收回、记下菜单项从露着开始）
  private func cycle(_ scene: MenuBarTidyDemoScene) async {
    let pause = Demo.pause
    withTransaction(.instant) {
      frame = MenuBarTidyDemoFrame(open: [.collapseOnSwitch, .remembersMenus].contains(scene))
    }
    guard await pause(600) else { return }
    switch scene {
    case .chevron:
      guard await move(to: .chevron), await press({ frame.open = true }) else { return }
      guard await pause(1600) else { return }
      // 面板：挑了一格、点了外面就收起；菜单栏上露出来的照「展开后自动收回」
      if opensPanel {
        frame.open = false
      } else {
        guard await hideAgain() else { return }
      }
    case .hover:
      // 走过去、停「悬停多久展开」那么久才露出来；离开后照常收回
      guard await move(to: .empty), await pause(Int(hoverDelay * 1000)) else { return }
      frame.open = true
      guard await pause(1300) else { return }
      frame.pointer = .away
      // 面板：指针离开 1 秒就收（MenuBarTidy.closePanelWhenLeft）
      if opensPanel {
        guard await pause(1000) else { return }
        frame.open = false
      } else {
        guard await pause(500), await hideAgain() else { return }
      }
    case .clickEmpty:
      guard await move(to: .empty), await press({ frame.open = true }) else { return }
      guard await pause(1400), await press({ frame.open = false }) else { return }
    case .scroll:
      guard await move(to: .empty) else { return }
      frame.wheel = 1
      guard await pause(250) else { return }
      frame.open = true
      guard await pause(1400) else { return }
      frame.wheel = -1
      guard await pause(250) else { return }
      frame.open = false
      guard await pause(800) else { return }
      frame.wheel = 0
    case .capture:
      frame.mic = true
      guard await pause(500) else { return }
      frame.open = true
      guard await pause(1800) else { return }
      frame.open = false
    default:
      guard await playLater(scene) else { return }
    }
    _ = await pause(1000)
  }

  /// 第 6 批加的那几段
  private func playLater(_ scene: MenuBarTidyDemoScene) async -> Bool {
    let pause = Demo.pause
    switch scene {
    case .collapseOnSwitch:
      frame.event = .window
      guard await pause(600) else { return false }
      if collapseOnSwitch { frame.open = false }
      return await pause(1400)
    case .systemRelease:
      guard await move(to: .clock) else { return false }
      if systemRelease { frame.open = true }
      guard await pause(300) else { return false }
      guard await press({ frame.event = systemRelease ? .clockPanel : .blocked }) else {
        return false
      }
      guard await pause(1500) else { return false }
      frame.event = .none
      frame.pointer = .away
      guard await pause(600) else { return false }
      frame.open = false
      return true
    case .remembersMenus:
      // 开两次同一个菜单，再到搜索里打它菜单里的项
      guard await move(to: .star) else { return false }
      for _ in 0..<2 {
        guard await press({ frame.event = .menu }), await pause(800) else { return false }
        frame.event = .none
        guard await pause(400) else { return false }
      }
      frame.pointer = .away
      frame.open = false
      guard await pause(500) else { return false }
      frame.event = .search
      return await pause(1800)
    case .engine:
      // 先露着；收起来时系统开关那几个开关跟着关，白名单那几行勾掉
      frame.open = true
      frame.event = .engine
      guard await pause(900) else { return false }
      frame.open = false
      return await pause(1600)
    case .showNewApps:
      frame.event = .window
      guard await pause(400) else { return false }
      guard showNewApps else { return await pause(1600) }
      frame.peek = true
      frame.starRing = 1
      guard await pause(Int(Self.ringSeconds * 1000)) else { return false }
      frame.peek = false
      withTransaction(.instant) { frame.starRing = 0 }
      return await pause(400)
    case .profiles:
      frame.event = .badge(triggerSymbol)
      guard await pause(500) else { return false }
      frame.alt = true
      return await pause(1600)
    case .present, .presentAuto:
      return await playPresent(scene)
    default:
      return true
    }
  }

  /// 演示模式：开着时要藏的那个露不出来（手动开 / 截图时自动开）
  private func playPresent(_ scene: MenuBarTidyDemoScene) async -> Bool {
    let pause = Demo.pause
    if scene == .present {
      if presenting {
        frame.event = .badge(MenuBarTidy.presentSymbol)
        frame.veil = true
      }
      guard await pause(400), await move(to: .chevron), await press({ frame.open = true }) else {
        return false
      }
      guard await pause(1500) else { return false }
      return await press { frame.open = false }
    }
    frame.open = true
    guard await pause(500) else { return false }
    frame.event = .capture
    if presentAuto { frame.veil = true }
    guard await pause(1700) else { return false }
    frame.event = .none
    frame.veil = false
    return await pause(400)
  }

  /// 指针走过去（同 pointerTravel 0.8 s）
  private func move(to spot: MenuBarTidyDemoFrame.Spot) async -> Bool {
    frame.pointer = spot
    return await Demo.pause(1000)
  }

  /// 按一下：尖上一圈，按下去那一刻就起作用
  private func press(_ change: () -> Void) async -> Bool {
    frame.click = true
    change()
    guard await Demo.pause(220) else { return false }
    frame.click = false
    return true
  }

  /// 收回去：设了几秒的，小箭头外面一圈走满再收；「不自动收回」的，指针去点一下小箭头
  private func hideAgain() async -> Bool {
    guard rehide > 0 else {
      guard await move(to: .chevron) else { return false }
      return await press { frame.open = false }
    }
    frame.ring = 1
    guard await Demo.pause(Int(Self.ringSeconds * 1000)) else { return false }
    frame.open = false
    withTransaction(.instant) { frame.ring = 0 }
    return true
  }
}
