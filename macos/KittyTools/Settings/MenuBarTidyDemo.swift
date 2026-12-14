// 设置 › 菜单栏收纳页头下面和它的介绍页上的演示（2026-12-11，0.11.0 发版前用户「做演示再发」：这一版里只有它没有演示）。
// 左边是放大的菜单栏右端（收起的三个、小箭头、常显的 Kitty、Wi‑Fi、控制中心、时钟），指针在上面点、悬停、滚动；下面一行「怎么做 → 会怎样」；
// 右边一小块屏幕是整条菜单栏（左边苹果菜单，有刘海的 Mac 上画刘海），点小箭头开的面板、开会的窗口出在这里。几段——
// 收起：不常用的三个收进小箭头后面（小箭头 › 换成 ‹）；点小箭头：在菜单栏上露出来或打开面板（照「点小箭头」，「有刘海时用面板」看这台
// 有没有刘海，同 MenuBarTidy.clickShowsPanel），露出来的过一会儿收回；悬停 / 点空白处 / 滚动：三种展开方式；自动收回：小箭头外面
// 一圈走满再收（真的要等「展开后自动收回」那么多秒，这里缩成 1.6 s；选了「不自动收回」的，指针去点一下小箭头）；麦克风：开会的窗口出来，
// 收起的全部露出来、菜单栏上出系统的麦克风提示，之后照常收回（提示跟着藏，同真的：收着时系统把它也藏了，15–26 没有这一段）。
// 打开这一页演一遍（收起、点小箭头、开着的几种展开方式、麦克风），停在哪一行演哪一段，改了一行演一遍；关着的照样演、字是灰的「· 关着」。
// 舞台外框、小屏幕、指针和「停在哪一行」是几块演示共用的（Settings/DemoStage.swift，规矩写在那里）；图标是摆出来的符号，
// 不读真菜单栏、不碰白名单、不写偏好。

import SwiftUI

/// 演哪一段
enum MenuBarTidyDemoScene: Hashable {
  /// 不常用的几个收进小箭头后面（名单那一组）
  case collapse
  /// 点小箭头露出来（「点小箭头」「在菜单栏上显示小箭头」）
  case chevron
  /// 展开方式：悬停在空白处、点空白处、在菜单栏上滚动
  case hover, clickEmpty, scroll
  /// 露出来以后过一会儿自己收回（「展开后自动收回」）
  case rehide
  /// 麦克风开始用：全部露出来一次（15–26 没有这一行）
  case capture

  /// 打开这一页演的：收起、点小箭头、开着的几种展开方式、麦克风（开着、不是 15–26 时）
  static func tour(hover: Bool, clickEmpty: Bool, scroll: Bool, capture: Bool) -> [Self] {
    [.collapse, .chevron] + (hover ? [.hover] : []) + (clickEmpty ? [.clickEmpty] : [])
      + (scroll ? [.scroll] : []) + (capture ? [.capture] : [])
  }

  /// 介绍页一直轮着的
  static func sample(capture: Bool) -> [Self] {
    [.collapse, .chevron, .rehide] + (capture ? [.capture] : [])
  }
}

typealias MenuBarTidyDemoFocus = DemoFocus<MenuBarTidyDemoScene>

/// 舞台上此刻的样子
struct MenuBarTidyDemoFrame: Equatable {
  /// 指针在哪：下面一点、菜单栏空白处、小箭头上
  enum Spot { case away, empty, chevron }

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

  /// 减弱动态效果时、没停在行上时的那一张
  static func still(_ scene: MenuBarTidyDemoScene) -> Self {
    switch scene {
    case .collapse: Self()
    case .chevron: Self(open: true, pointer: .chevron)
    case .hover, .clickEmpty: Self(open: true, pointer: .empty)
    case .scroll: Self(open: true, pointer: .empty, wheel: 1)
    case .rehide: Self(open: true, ring: 0.6)
    case .capture: Self(open: true, mic: true)
    }
  }
}

struct MenuBarTidyDemo: View {
  /// 截图自检：摆一段的某一步（不演）
  let staged: (scene: MenuBarTidyDemoScene, frame: MenuBarTidyDemoFrame)?
  /// 这台 Mac 有没有刘海（「有刘海时用面板」照它，小屏幕上画不画刘海）
  private let notch: Bool
  @Environment(MenuBarTidyDemoFocus.self) private var focus: MenuBarTidyDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @AppStorage(Prefs.menuBarTidyClick) private var click = MenuBarSections.Click.auto.rawValue
  @AppStorage(Prefs.menuBarTidyChevron) private var chevron = true
  @AppStorage(Prefs.menuBarTidyRehide) private var rehide = 10
  @AppStorage(Prefs.menuBarTidyHover) private var hover = false
  @AppStorage(Prefs.menuBarTidyClickEmpty) private var clickEmpty = false
  @AppStorage(Prefs.menuBarTidyScroll) private var scroll = false
  @AppStorage(Prefs.menuBarTidyCaptureExpands) private var captureExpands = true
  /// Kitty 自己的图标照 设置 › 通用 › 菜单栏「图标样式」画（单色剪影跟着字色）
  @AppStorage(Prefs.statusItemStyle) private var kittyStyle = StatusItem.IconStyle.template.rawValue
  @State private var shown: MenuBarTidyDemoScene
  @State private var frame: MenuBarTidyDemoFrame

  /// notch：nil = 看这台 Mac 的屏（截图自检给定）
  init(
    staged: (scene: MenuBarTidyDemoScene, frame: MenuBarTidyDemoFrame)? = nil, notch: Bool? = nil
  ) {
    self.staged = staged
    // 同 MenuBarTidy.clickShowsPanel 找不到小箭头时看的那块屏
    self.notch = notch ?? NSScreen.main.map { Island.notchRect(of: $0) != nil } ?? false
    _shown = State(initialValue: staged?.scene ?? .chevron)
    _frame = State(initialValue: staged?.frame ?? .still(.chevron))
  }

  /// 点小箭头开面板（同 MenuBarTidy.clickShowsPanel）
  private var opensPanel: Bool {
    switch MenuBarSections.Click(rawValue: click) ?? .auto {
    case .bar: false
    case .panel: true
    case .auto: notch
    }
  }

  /// 面板开着（只有点小箭头会开）；别的露出来都在菜单栏上
  private var panelOpen: Bool { frame.open && shown == .chevron && opensPanel }
  private var barOpen: Bool { frame.open && !(shown == .chevron && opensPanel) }

  private var play: MenuBarTidyDemoFocus.Play {
    let values = [
      click, "\(chevron)", "\(rehide)", "\(hover)", "\(clickEmpty)", "\(scroll)",
      "\(captureExpands)",
    ]
    if let staged {
      return .init(
        scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .chevron, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.chevron], loops: false, token: nil, values: values, animates: false)
  }

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: 9, style: .continuous)
    DemoStage(caption: caption) {
      DemoDesk(window: 0, menuBar: Self.bar) { size in corner(size, scale: 1, pointer: true) }
        .frame(width: 204, height: 80)
        .clipShape(shape)
        .overlay(shape.strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 1))
    } screen: {
      DemoDesk(menuBar: Self.bar * Self.small) { size in screen(size) }
    }
    .task(id: play) {
      await MenuBarTidyDemoFocus.run(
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

  /// 「点一下小箭头 → 在菜单栏上露出来」；关着的灰字
  private var caption: Text {
    switch shown {
    case .collapse:
      .demoCaption(String(localized: "不常用的图标"), result: String(localized: "收进小箭头后面"))
    case .chevron:
      .demoCaption(
        String(localized: "点一下小箭头"),
        result: chevron
          ? (opensPanel ? String(localized: "打开面板") : String(localized: "在菜单栏上露出来")) : nil,
        unset: .off)
    case .hover:
      .demoCaption(String(localized: "悬停在空白处"), result: hover ? Self.reveal : nil, unset: .off)
    case .clickEmpty:
      .demoCaption(
        String(localized: "点空白处"), result: clickEmpty ? String(localized: "露出来，再点收回去") : nil,
        unset: .off)
    case .scroll:
      frame.wheel < 0
        ? Text.demoCaption(
          String(localized: "往上推"), result: scroll ? String(localized: "收回去") : nil, unset: .off)
        : Text.demoCaption(
          String(localized: "往下拉"), result: scroll ? Self.reveal : nil, unset: .off)
    case .rehide:
      rehide == 0
        ? Text.demoCaption(String(localized: "露出来以后不收回"), result: String(localized: "再点一下小箭头"))
        : Text.demoCaption(
          String(localized: "露出 \(MenuBarTidyTab.rehideTitle(rehide))后"),
          result: String(localized: "自己收回去"))
    case .capture:
      .demoCaption(
        String(localized: "麦克风开始用"), result: captureExpands ? String(localized: "全部露出来一次") : nil,
        unset: .off)
    }
  }

  private static var reveal: String { String(localized: "露出收起的图标") }

  // MARK: 菜单栏

  /// 收起的那三个（摆出来的符号，不是谁家的 App）
  private static let hidden = ["cloud", "gauge.with.dots.needle.33percent", "music.note"]
  /// 放大的那条上：菜单栏多高、一个图标占多宽、小箭头、时钟、右边留白；小箭头的正中离右边多远（没有麦克风提示时）
  private static let bar: CGFloat = 24
  private static let slot: CGFloat = 19
  private static let chevronSlot: CGFloat = 14
  private static let clock: CGFloat = 32
  private static let pad: CGFloat = 6
  private static let chevronX = pad + clock + 3 * slot + chevronSlot / 2
  /// 右边小屏幕按放大那条的几分之几画
  private static let small: CGFloat = 0.65
  /// 自动收回那一圈走多久（真的是设的那么多秒）
  private static let ringSeconds = 1.6

  /// 菜单栏右端那一排和小箭头下面的面板；pointer：放大的那条上画指针
  private func corner(_ size: CGSize, scale s: CGFloat, pointer: Bool) -> some View {
    ZStack(alignment: .topLeading) {
      items(s)
        .frame(width: size.width, height: Self.bar * s, alignment: .trailing)
      panel(s)
        .position(x: size.width - Self.chevronX * s, y: (Self.bar + 4 + 16) * s)
      if pointer { pointerView(size) }
    }
    .frame(width: size.width, height: size.height, alignment: .topLeading)
  }

  /// 左到右：收起的三个、小箭头、常显的 Kitty、Wi‑Fi、（系统的麦克风提示）、控制中心、时钟。收起的往小箭头那边缩没
  private func items(_ s: CGFloat) -> some View {
    let open = barOpen
    let pill = frame.mic && open
    return HStack(spacing: 0) {
      ForEach(Self.hidden, id: \.self) { symbol in
        icon(symbol, s)
          .scaleEffect(open ? 1 : 0.4, anchor: .trailing)
          .opacity(open ? 1 : 0)
          .frame(width: open ? Self.slot * s : 0, alignment: .trailing)
      }
      chevronView(s)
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
  }

  private func icon(_ symbol: String, _ s: CGFloat) -> some View {
    Image(systemName: symbol)
      .font(.system(size: 12 * s))
      .frame(width: Self.slot * s)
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
  }

  /// 点小箭头开的面板：收起的三个一格一个
  private func panel(_ s: CGFloat) -> some View {
    HStack(spacing: 3 * s) {
      ForEach(Self.hidden, id: \.self) { symbol in
        Image(systemName: symbol)
          .font(.system(size: 11 * s))
          .foregroundStyle(Color.black.opacity(0.7))
          .frame(width: 22 * s, height: 22 * s)
          .background(
            Color.black.opacity(0.06),
            in: RoundedRectangle(cornerRadius: 5 * s, style: .continuous))
      }
    }
    .padding(5 * s)
    .background(ThumbnailBlock(radius: 7 * s))
    .scaleEffect(panelOpen ? 1 : 0.94, anchor: .top)
    .opacity(panelOpen ? 1 : 0)
    .animation(panelOpen ? Style.Motion.pop.curve : Style.Motion.retract.curve, value: panelOpen)
  }

  /// 指针（尖在那一点上）、按下去那一圈、滚轮往哪拨的箭头
  private func pointerView(_ size: CGSize) -> some View {
    let tip =
      switch frame.pointer {
      case .away: CGPoint(x: size.width * 0.34, y: size.height * 0.7)
      case .empty: CGPoint(x: 14, y: Self.bar / 2)
      case .chevron: CGPoint(x: size.width - Self.chevronX, y: Self.bar / 2)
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

  /// 整条菜单栏（苹果菜单和几个菜单、刘海、右端那一排）和开会的窗口
  private func screen(_ size: CGSize) -> some View {
    let s = Self.small
    return ZStack(alignment: .topLeading) {
      HStack(spacing: 7 * s) {
        Image(systemName: "apple.logo").font(.system(size: 10 * s))
        ForEach([22.0, 30, 26, 34], id: \.self) { width in
          Capsule().fill(Color.primary.opacity(0.35)).frame(width: width * s, height: 4 * s)
        }
      }
      .frame(height: Self.bar * s)
      .padding(.leading, 9 * s)
      if notch {
        UnevenRoundedRectangle(
          bottomLeadingRadius: 5 * s, bottomTrailingRadius: 5 * s, style: .continuous
        )
        .fill(.black)
        .frame(width: 50, height: Self.bar * s)
        .position(x: size.width / 2, y: Self.bar * s / 2)
      }
      ThumbnailBlock(radius: 5)
        .overlay {
          Image(systemName: "waveform")
            .font(.system(size: 16, weight: .medium))
            .foregroundStyle(Color.black.opacity(0.4))
        }
        .frame(width: 92, height: 50)
        .scaleEffect(frame.mic ? 1 : 0.94)
        .opacity(frame.mic ? 1 : 0)
        .animation(
          frame.mic ? Style.Motion.pop.curve : Style.Motion.retract.curve, value: frame.mic
        )
        .position(x: size.width * 0.56, y: size.height * 0.62)
      corner(size, scale: s, pointer: false)
    }
    .frame(width: size.width, height: size.height, alignment: .topLeading)
  }

  // MARK: 演

  /// 一轮（每段从收着开始；收起、自动收回两段从露着开始）
  private func cycle(_ scene: MenuBarTidyDemoScene) async {
    let pause = MenuBarTidyDemoFocus.pause
    withTransaction(.instant) {
      shown = scene
      frame = MenuBarTidyDemoFrame(open: scene == .collapse || scene == .rehide)
    }
    guard await pause(600) else { return }
    switch scene {
    case .collapse:
      frame.open = false
      guard await pause(1600) else { return }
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
      // 走过去、停一下才露出来；离开后照常收回
      guard await move(to: .empty), await pause(500) else { return }
      frame.open = true
      guard await pause(1300) else { return }
      frame.pointer = .away
      guard await pause(500), await hideAgain() else { return }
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
    case .rehide:
      guard await hideAgain() else { return }
    case .capture:
      frame.mic = true
      guard await pause(500) else { return }
      frame.open = true
      guard await pause(1800) else { return }
      frame.open = false
    }
    _ = await pause(1000)
  }

  /// 指针走过去（同 pointerTravel 0.8 s）
  private func move(to spot: MenuBarTidyDemoFrame.Spot) async -> Bool {
    frame.pointer = spot
    return await MenuBarTidyDemoFocus.pause(1000)
  }

  /// 按一下：尖上一圈，按下去那一刻就起作用
  private func press(_ change: () -> Void) async -> Bool {
    frame.click = true
    change()
    guard await MenuBarTidyDemoFocus.pause(220) else { return false }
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
    guard await MenuBarTidyDemoFocus.pause(Int(Self.ringSeconds * 1000)) else { return false }
    frame.open = false
    withTransaction(.instant) { frame.ring = 0 }
    return true
  }
}
