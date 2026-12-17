// 设置 › 程序坞预览页头下面的演示（2026-12-17「设置的演示」第 1 批，mac-whisker/settings.md「设置的演示」）。
// 左边是手上的东西：停在程序坞图标上、点图标的两段是放大的一截程序坞和指针（等多久那一圈走满才弹）；按键的两段是两个键帽。
// 右边一小块屏幕，底下一条程序坞——几段：停在图标上（等「停多久再弹出」那么久，图标上方弹出它的窗口，挪到下一个马上换；关着的不弹）；
// ⌘Tab（系统的切换 App 那一排上方列出选中那个 App 的窗口；关着只有那一排）；点前台 App 的图标（照「收起方式」「有多扇窗口时」：
// 隐藏一下子没了、最小化缩进程序坞、只收最前面那扇、两扇时不收；关着点了没反应）；切换窗口（⌥Tab，换掉 ⌘Tab 时是 ⌘Tab，
// 出切换器、一格格往后挑）。停在哪一行演哪一段，改了一行演一遍，打开这一页先演停在图标上和切换窗口。
// 一切是摆出来的：不读程序坞、不截窗口、不发键、不写偏好。舞台外框、键帽、小屏幕、指针见 DemoStage.swift。

import SwiftUI

enum DockPreviewDemoScene: Hashable {
  /// 停在图标上时弹出、停多久
  case hover
  /// 按 ⌘Tab 时也显示
  case cmdTab
  /// 点图标收起前台 App、收起方式、有多扇窗口时
  case click
  /// 切换窗口（快捷键、换掉 ⌘Tab）
  case switcher

  static let tour: [Self] = [.hover, .switcher]
}

typealias DockPreviewDemoFocus = DemoFocus<DockPreviewDemoScene>

/// 舞台此刻的样子
struct DockPreviewDemoFrame: Equatable {
  /// 指针停在第几个图标上（nil = 在屏幕上面一点）
  var pointer: Int?
  /// 等多久那一圈走了多少（0 … 1）
  var wait = 0.0
  /// 弹出的是第几个图标的窗口
  var popped: Int?
  /// 按下去那一下
  var press = false
  /// 前台 App 的两扇窗口：还在、藏起来了、缩进程序坞了
  var windows = [WindowState.shown, .shown]
  /// 键帽：修饰键按着、Tab 按下去
  var held = false
  var tab = false
  /// 切换器 / 系统的切换 App 那一排出来了，选中第几格
  var bar = false
  var selected = 0

  enum WindowState: Equatable { case shown, hidden, minimized }

  static func still(_ scene: DockPreviewDemoScene) -> Self {
    switch scene {
    case .hover: Self(pointer: 1, wait: 1, popped: 1)
    case .cmdTab: Self(held: true, bar: true, selected: 1)
    case .click: Self(pointer: 0)
    case .switcher: Self(held: true, bar: true, selected: 1)
    }
  }
}

struct DockPreviewDemo: View {
  /// 截图自检：摆一段的某一样（不演）
  let staged: (scene: DockPreviewDemoScene, frame: DockPreviewDemoFrame)?
  @Environment(DockPreviewDemoFocus.self) private var focus: DockPreviewDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @AppStorage(Prefs.dockPreviewDelay) private var delay = 400
  @AppStorage(Prefs.dockPreviewCmdTab) private var cmdTab = true
  @AppStorage(Prefs.dockPreviewHover) private var hover = true
  @AppStorage(Prefs.dockPreviewReplaceCmdTab) private var replaceCmdTab = false
  @AppStorage(Prefs.dockPreviewClickHide) private var clickHide = false
  @AppStorage(Prefs.dockPreviewClickStyle) private var clickStyle = DockClick.Style.hide.rawValue
  @AppStorage(Prefs.dockPreviewClickMultiple) private var clickMultiple = DockClick.Multiple.all
    .rawValue
  @AppStorage(Prefs.dockPreviewSwitcherLook) private var look = SwitcherOptions.Look.thumbnails
  @State private var shown: DockPreviewDemoScene
  @State private var frame: DockPreviewDemoFrame

  init(staged: (scene: DockPreviewDemoScene, frame: DockPreviewDemoFrame)? = nil) {
    self.staged = staged
    _shown = State(initialValue: staged?.scene ?? .hover)
    _frame = State(initialValue: staged?.frame ?? .still(.hover))
  }

  /// 程序坞上几个 App 的颜色（摆出来的，不是谁家的）
  private static let apps: [Color] = Array(SwitcherSketch.colors.prefix(5))

  private var minimizes: Bool { DockClick.Style(rawValue: clickStyle) == .minimize }

  /// 有多扇窗口时（隐藏时「只收最前面的」按全部收起，同 DockPreviewTab）
  private var multiple: DockClick.Multiple {
    let value = DockClick.Multiple(rawValue: clickMultiple) ?? .all
    return value == .front && !minimizes ? .all : value
  }

  private var play: DockPreviewDemoFocus.Play {
    let values = [
      "\(delay)", "\(cmdTab)", "\(hover)", "\(replaceCmdTab)", "\(clickHide)", clickStyle,
      clickMultiple, look.rawValue,
    ]
    if let staged {
      return .init(
        scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .hover, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.hover], loops: false, token: nil, values: values, animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      switch shown {
      case .hover, .click: magnifiedDock
      case .cmdTab, .switcher: keys
      }
    } screen: {
      DemoDesk(window: 0) { size in desk(size) }
    }
    .task(id: play) {
      await DockPreviewDemoFocus.run(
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

  // MARK: 左边

  /// 放大的一截程序坞：三个图标，指针停在上面时外面一圈走满（停多久再弹出）
  private var magnifiedDock: some View {
    HStack(spacing: 10) {
      ForEach(0..<3, id: \.self) { index in
        RoundedRectangle(cornerRadius: 8, style: .continuous)
          .fill(Self.apps[index])
          .frame(width: 34, height: 34)
          .overlay {
            if frame.pointer == index {
              Circle().trim(from: 0, to: frame.wait)
                .stroke(Style.brand, style: StrokeStyle(lineWidth: 2, lineCap: .round))
                .rotationEffect(.degrees(-90))
                .frame(width: 16, height: 16)
                .offset(x: 13, y: 13)
            }
          }
          .overlay(alignment: .bottom) {
            // 开着的 App 底下一个小点
            Circle().fill(Color.primary.opacity(0.5)).frame(width: 3, height: 3).offset(y: 6)
          }
          .scaleEffect(frame.press && frame.pointer == index ? 0.9 : 1)
      }
    }
    .padding(.horizontal, 12)
    .padding(.vertical, 9)
    .background(
      RoundedRectangle(cornerRadius: 14, style: .continuous).fill(.regularMaterial)
        .overlay(
          RoundedRectangle(cornerRadius: 14, style: .continuous)
            .strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 0.5))
    )
    .overlay(alignment: .topLeading) {
      DemoPointer()
        .offset(x: 12 + CGFloat(frame.pointer ?? 1) * 44 + 20, y: frame.pointer == nil ? -14 : 24)
        .animation(Style.Motion.settle.curve, value: frame.pointer)
    }
    .animation(Style.Motion.snap.curve, value: frame.press)
  }

  private var keys: some View {
    HStack(spacing: 8) {
      DemoKey(held: frame.held) {
        Text(verbatim: shown == .cmdTab || replaceCmdTab ? "⌘" : "⌥")
          .font(.system(size: 15, weight: .medium)).frame(width: 36, height: 30)
      }
      DemoKey(held: frame.tab, lit: frame.tab) {
        Text(verbatim: "Tab").font(.system(size: 12, weight: .medium)).frame(width: 56, height: 30)
      }
    }
  }

  // MARK: 右边

  private func desk(_ size: CGSize) -> some View {
    let dockY = size.height - 9
    let slot: CGFloat = 16
    let dockWidth = CGFloat(Self.apps.count) * slot + 8
    let iconX = { (index: Int) in size.width / 2 - dockWidth / 2 + 4 + slot * (CGFloat(index) + 0.5)
    }
    return ZStack(alignment: .topLeading) {
      // 前台 App（第一个）的两扇窗口
      ForEach(0..<2, id: \.self) { index in
        let state = frame.windows[index]
        ThumbnailBlock(radius: 3)
          .overlay(alignment: .top) {
            Self.apps[0].frame(height: 5).clipShape(
              .rect(topLeadingRadius: 3, topTrailingRadius: 3))
          }
          .frame(width: size.width * 0.36, height: size.height * 0.46)
          .scaleEffect(state == .minimized ? 0.08 : 1, anchor: .bottom)
          .opacity(state == .shown ? 1 : 0)
          .offset(
            x: state == .minimized
              ? iconX(0) - size.width * 0.18 : size.width * (index == 0 ? 0.1 : 0.3),
            y: state == .minimized
              ? dockY - size.height * 0.46 : size.height * (index == 0 ? 0.12 : 0.22))
      }
      .animation(minimizes ? Style.Motion.settle.curve : Style.Curve.fadeIn, value: frame.windows)
      // 程序坞
      HStack(spacing: 0) {
        ForEach(Self.apps.indices, id: \.self) { index in
          RoundedRectangle(cornerRadius: 3, style: .continuous).fill(Self.apps[index])
            .frame(width: 12, height: 12)
            .frame(width: slot)
            .scaleEffect(frame.press && frame.pointer == index ? 0.85 : 1)
        }
      }
      .padding(.horizontal, 4)
      .padding(.vertical, 2)
      .background(RoundedRectangle(cornerRadius: 5, style: .continuous).fill(.regularMaterial))
      .position(x: size.width / 2, y: dockY)
      // 图标上方弹出的窗口
      if let popped = frame.popped {
        popover(app: popped, count: popped == 1 ? 2 : 1)
          .position(x: iconX(popped), y: dockY - 28)
          .transition(.scale(scale: 0.9, anchor: .bottom).combined(with: .opacity))
      }
      if let pointer = frame.pointer, shown != .cmdTab, shown != .switcher {
        DemoPointer().position(x: iconX(pointer) + 3, y: dockY + 3)
          .animation(Style.Motion.settle.curve, value: frame.pointer)
      }
      // 系统的切换 App 那一排 / 切换器
      if frame.bar {
        Group {
          if shown == .cmdTab {
            appBar
          } else {
            SwitcherSketch(
              look: look, scale: min(1, (size.width - 14) / SwitcherSketch.width(look, count: 4)),
              cells: SwitcherSketch.sample, selected: frame.selected)
          }
        }
        .position(x: size.width / 2, y: size.height * 0.48)
        .transition(.opacity.combined(with: .scale(scale: 0.95)))
      }
    }
    .animation(Style.Motion.pop.curve, value: frame.popped)
    .animation(Style.Motion.snap.curve, value: frame.bar)
  }

  /// 图标上方那块预览：一两扇窗口的缩略图
  private func popover(app: Int, count: Int) -> some View {
    HStack(spacing: 4) {
      ForEach(0..<count, id: \.self) { _ in
        ThumbnailBlock(radius: 2)
          .overlay(alignment: .top) {
            Self.apps[app].frame(height: 3).clipShape(
              .rect(topLeadingRadius: 2, topTrailingRadius: 2))
          }
          .frame(width: 30, height: 20)
      }
    }
    .padding(5)
    .background(
      RoundedRectangle(cornerRadius: 7, style: .continuous).fill(.regularMaterial)
        .shadow(color: .black.opacity(0.22), radius: 4, y: 1.5))
  }

  /// 系统的切换 App 那一排；开着「按 ⌘Tab 时也显示」时上方列出选中那个 App 的窗口
  private var appBar: some View {
    VStack(spacing: 5) {
      if cmdTab { popover(app: frame.selected, count: 2) }
      HStack(spacing: 4) {
        ForEach(0..<4, id: \.self) { index in
          RoundedRectangle(cornerRadius: 5, style: .continuous).fill(Self.apps[index])
            .frame(width: 22, height: 22)
            .padding(3)
            .background(
              RoundedRectangle(cornerRadius: 7, style: .continuous)
                .fill(index == frame.selected ? Color.white.opacity(0.28) : .clear))
        }
      }
      .padding(5)
      .background(
        RoundedRectangle(cornerRadius: 10, style: .continuous).fill(Color.black.opacity(0.55)))
    }
  }

  // MARK: 一行字

  private var caption: Text {
    switch shown {
    case .hover:
      .demoCaption(
        String(localized: "停在图标上 \(DockPreviewTab.title(delay))"),
        result: hover ? String(localized: "弹出它的窗口") : nil, unset: .off)
    case .cmdTab:
      .demoCaption(
        String(localized: "按 ⌘Tab"),
        result: cmdTab ? String(localized: "上方列出它的窗口") : nil, unset: .off)
    case .click:
      clickCaption
    case .switcher:
      .demoCaption(
        replaceCmdTab ? String(localized: "按 ⌘Tab") : String(localized: "按 ⌥Tab"),
        result: String(localized: "挑一扇窗口"))
    }
  }

  private var clickCaption: Text {
    let title = String(localized: "点前台 App")
    guard clickHide else { return .demoCaption(title, result: nil, unset: .off) }
    return switch multiple {
    case .ignore: .demoCaption(title, result: String(localized: "两扇窗口，不收"))
    case .front: .demoCaption(title, result: String(localized: "最前面那扇缩进程序坞"))
    case .all:
      .demoCaption(
        title, result: minimizes ? String(localized: "窗口缩进程序坞") : String(localized: "整个 App 藏起来"))
    }
  }

  // MARK: 一段段演

  private func cycle(_ scene: DockPreviewDemoScene) async {
    withTransaction(.instant) {
      shown = scene
      frame = DockPreviewDemoFrame()
    }
    switch scene {
    case .hover:
      guard await DemoFocus<DockPreviewDemoScene>.pause(300) else { return }
      frame.pointer = 1
      guard await DemoFocus<DockPreviewDemoScene>.pause(350) else { return }
      // 等那一圈走满才弹（真的要等「停多久再弹出」那么久）
      withAnimation(.linear(duration: Double(delay) / 1000)) { frame.wait = 1 }
      guard await DemoFocus<DockPreviewDemoScene>.pause(delay) else { return }
      if hover { frame.popped = 1 }
      guard await DemoFocus<DockPreviewDemoScene>.pause(1200) else { return }
      // 挪到下一个马上换
      withTransaction(.instant) { frame.wait = 0 }
      frame.pointer = 2
      guard await DemoFocus<DockPreviewDemoScene>.pause(250) else { return }
      if hover {
        frame.popped = 2
        frame.wait = 1
      }
      guard await DemoFocus<DockPreviewDemoScene>.pause(1200) else { return }
      frame.popped = nil
      frame.pointer = nil
      _ = await DemoFocus<DockPreviewDemoScene>.pause(500)
    case .cmdTab:
      frame.held = true
      for index in 0..<3 {
        await tap()
        frame.bar = true
        frame.selected = index
        guard await DemoFocus<DockPreviewDemoScene>.pause(800) else { return }
      }
      frame.held = false
      frame.bar = false
      _ = await DemoFocus<DockPreviewDemoScene>.pause(500)
    case .click:
      frame.pointer = 0
      guard await DemoFocus<DockPreviewDemoScene>.pause(600) else { return }
      await press()
      if clickHide {
        let gone: DockPreviewDemoFrame.WindowState = minimizes ? .minimized : .hidden
        switch multiple {
        case .all: frame.windows = [gone, gone]
        case .front: frame.windows = [.shown, gone]
        case .ignore: break
        }
      }
      guard await DemoFocus<DockPreviewDemoScene>.pause(1300) else { return }
      // 再点一下回来
      await press()
      frame.windows = [.shown, .shown]
      _ = await DemoFocus<DockPreviewDemoScene>.pause(1000)
    case .switcher:
      frame.held = true
      for index in 0..<4 {
        await tap()
        frame.bar = true
        frame.selected = index
        guard await DemoFocus<DockPreviewDemoScene>.pause(650) else { return }
      }
      frame.held = false
      frame.bar = false
      _ = await DemoFocus<DockPreviewDemoScene>.pause(500)
    }
  }

  private func tap() async {
    frame.tab = true
    _ = await DemoFocus<DockPreviewDemoScene>.pause(130)
    frame.tab = false
  }

  private func press() async {
    frame.press = true
    _ = await DemoFocus<DockPreviewDemoScene>.pause(140)
    frame.press = false
  }
}

/// 收起方式的缩略图：隐藏（窗口一下子没了，只剩虚线框）/ 最小化（缩成一小块落进程序坞）
struct DockClickStyleThumbnail: View {
  let style: DockClick.Style

  var body: some View {
    ThumbnailDesk {
      switch style {
      case .hide:
        RoundedRectangle(cornerRadius: 2, style: .continuous)
          .strokeBorder(
            Color.white.opacity(0.9), style: StrokeStyle(lineWidth: 0.8, dash: [2, 1.5])
          )
          .frame(width: 34, height: 22).offset(x: 19, y: 8)
      case .minimize:
        ThumbnailBlock(radius: 1).frame(width: 9, height: 6).offset(x: 31, y: 33)
      }
      // 程序坞
      RoundedRectangle(cornerRadius: 2, style: .continuous).fill(Color.white.opacity(0.75))
        .frame(width: 40, height: 5).offset(x: 16, y: 39)
    }
  }
}
