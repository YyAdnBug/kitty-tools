// 设置 › 快捷键页头下面的演示（2026-12-17「设置的演示」第 6 批，mac-whisker/settings.md「设置的演示」）。
// 左边是手上的东西：键帽（按下去沉一下、起作用那一下亮强调色），鼠标按键那几行是一只鼠标（中键、两颗侧键，按的那颗亮）；
// 下面一行「怎么做 → 会怎样」；右边一小块屏幕演结果。几段——
// 全局快捷键（停在哪一行演哪一个：按它现在的键 → 打开它；再演右键那一行的「在主界面显示」：主界面里有没有这一格）；
// 截图时的标注工具（按矩形的键 → 工具栏上换到矩形、框里画一个）、出图和操作（按钉图的键 → 截好的那块浮起来钉在屏幕上）；
// 输密码时加按 ⌃（密码框拿着键盘时 ⌥C 没反应，开着时加按 ⌃ 照样打开；关着灰字）；面板里的按键（面板里按 ⌘K 弹出操作菜单）；
// 鼠标按键（按那颗键 → 设的动作；没设灰字）；在这些 App 里停用（名单里的 App 在前台时快捷键交给它；只停了几个的，别的照常）。
// 一切是摆出来的：不发键、不读真的鼠标、不写偏好。舞台外框、键帽、小屏幕见 DemoStage.swift / DemoPrimitives.swift。

import SwiftUI

enum HotkeysDemoScene: Hashable {
  /// 一个全局快捷键那一行
  case global(HotKeyAction)
  /// 截图时：标注工具、出图和操作
  case shotTools, shotOutput
  /// 输密码时加按 ⌃
  case secureInput
  /// 面板里的按键（速查表）
  case panels
  /// 鼠标按键：哪一颗
  case mouse(MouseButton)
  /// 在这些 App 里停用
  case blocked

  /// 这一页静着时摆的：第一节第一个快捷键
  static var rest: Self { .global(HotKeyAction.sections.first?.actions.first ?? .clipboard) }
}

typealias HotkeysDemoFocus = DemoFocus<HotkeysDemoScene>

/// 舞台此刻的样子
struct HotkeysDemoFrame: Equatable {
  /// 键帽 / 鼠标键按着
  var held = false
  /// 起作用了：键帽亮、屏幕上出结果
  var result = false
  /// 第二拍：全局那一段换成主界面（在主界面显示）、输密码那一段加按 ⌃、停用那一段按一个没停的键
  var second = false
  /// 截图自检直接给：键帽上的字（nil = 照偏好现读）、停用名单里有没有只停几个的（nil = 现读）
  var keys: [String]? = nil
  var partial: Bool? = nil

  static func still(_ scene: HotkeysDemoScene) -> Self { Self(held: true, result: true) }
}

struct HotkeysDemo: View {
  /// 截图自检：摆一段的某一样（不演）
  let staged: (scene: HotkeysDemoScene, frame: HotkeysDemoFrame)?
  @Environment(HotkeysDemoFocus.self) private var focus: HotkeysDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @AppStorage(Prefs.hotkeysSecureInputFallback) private var secureInputFallback = true
  @AppStorage(Prefs.mouseButtonBindings) private var mouseText = ""
  @AppStorage(Prefs.homeHidden) private var homeHidden = ""
  /// 截图时的两个键（存的是 HotKey 的 JSON；没存过 = 默认，存了空的 = 清除了，同 ShotKey.key）
  @AppStorage(ShotKey.rectangle.prefsKey) private var rectangleKey: Data?
  @AppStorage(ShotKey.pin.prefsKey) private var pinKey: Data?
  @State private var shown: HotkeysDemoScene
  @State private var frame: HotkeysDemoFrame
  /// 停用名单里有没有只停几个的（偏好是一组字，@AppStorage 存不了：演一段时现读）
  @State private var partialBlock = false

  init(staged: (scene: HotkeysDemoScene, frame: HotkeysDemoFrame)? = nil) {
    self.staged = staged
    _shown = State(initialValue: staged?.scene ?? .rest)
    _frame = State(initialValue: staged?.frame ?? .still(.rest))
  }

  private var play: HotkeysDemoFocus.Play {
    let values = [
      "\(secureInputFallback)", mouseText, homeHidden, rectangleKey?.base64EncodedString() ?? "-",
      pinKey?.base64EncodedString() ?? "-",
    ]
    if let staged {
      return .init(
        scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .rest, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.rest], loops: false, token: nil, values: values, animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      device
    } screen: {
      DemoDesk(window: 0) { size in screen(size) }
    }
    .task(id: play) {
      await HotkeysDemoFocus.run(
        play, focus: focus,
        still: { scene in
          partialBlock = HotKeyBlock.list(HotKeyBlock.stored).contains { $0.actions != nil }
          withTransaction(.instant) {
            shown = scene
            frame = staged?.frame ?? .still(scene)
          }
        },
        cycle: { scene in await cycle(scene) })
    }
  }

  // MARK: 键

  /// 这一段按的键（键帽上的字）；没设的是空的
  private var keys: [String] {
    if let keys = frame.keys { return keys }
    switch shown {
    case .global(let action): return KeyCombo.caps(action.hotKey?.display ?? "")
    case .shotTools: return KeyCombo.caps(Self.key(rectangleKey, .rectangle)?.display ?? "")
    case .shotOutput: return KeyCombo.caps(Self.key(pinKey, .pin)?.display ?? "")
    case .secureInput: return frame.second ? ["⌃", "⌥", "C"] : ["⌥", "C"]
    case .panels: return ["⌘", "K"]
    case .blocked:
      // 第二拍按启动器的默认键（⌥空格，键名跟着界面语言）
      return frame.second
        ? KeyCombo.caps(HotKeyAction.launcher.defaultHotKey?.display ?? "") : ["⌥", "C"]
    case .mouse: return []
    }
  }

  /// 截图时的键：没存过是默认的，存了空数据是清除了
  private static func key(_ data: Data?, _ key: ShotKey) -> HotKey? {
    guard let data else { return key.defaultKey }
    return try? JSONDecoder().decode(HotKey.self, from: data)
  }

  /// 这一颗鼠标键设的动作
  private func target(_ button: MouseButton) -> TrackpadGestureTarget? {
    MouseButtonBindings(text: mouseText)[button]
  }

  /// 主界面里有没有这一格（右键「在主界面显示」）
  private func onHome(_ action: HotKeyAction) -> Bool {
    !Home.unlisted.contains(action) && !Home.Layout.ids(homeHidden).contains(action.rawValue)
  }

  // MARK: 说明

  private var caption: Text {
    let pressed = keys.joined()
    switch shown {
    case .global(let action):
      if frame.second {
        return .demoCaption(
          String(localized: "右键这一行"),
          result: onHome(action) ? String(localized: "在主界面显示") : String(localized: "主界面里不显示"))
      }
      return keys.isEmpty
        ? .demoCaption(action.rowTitle, result: nil)
        : .demoCaption(pressed, result: action.rowTitle)
    case .shotTools:
      return keys.isEmpty
        ? .demoCaption(Annotation.Tool.rectangle.title, result: nil)
        : .demoCaption(
          String(localized: "截图时按 \(pressed)"), result: Annotation.Tool.rectangle.title)
    case .shotOutput:
      return keys.isEmpty
        ? .demoCaption(ShotKey.pin.title, result: nil)
        : .demoCaption(String(localized: "截图时按 \(pressed)"), result: ShotKey.pin.title)
    case .secureInput:
      return frame.second
        ? .demoCaption(
          String(localized: "再加按 ⌃"), result: secureInputFallback ? String(localized: "照样能用") : nil,
          unset: .off)
        : .demoCaption(String(localized: "输密码时按 ⌥C"), result: String(localized: "系统不交给 Kitty"))
    case .panels:
      return .demoCaption(String(localized: "面板里按 ⌘K"), result: String(localized: "弹出操作菜单"))
    case .mouse(let button):
      return .demoCaption(
        String(localized: "按\(button.display)"),
        result: target(button).map(TrackpadGesturesTab.name(of:)))
    case .blocked:
      if frame.second {
        return .demoCaption(String(localized: "按没停用的键"), result: String(localized: "照常打开"))
      }
      return .demoCaption(
        String(localized: "名单里的 App 在前台"), result: String(localized: "快捷键交给它"))
    }
  }

  // MARK: 左边

  @ViewBuilder private var device: some View {
    switch shown {
    case .mouse(let button):
      HStack(spacing: 10) {
        if button.modifiers != 0 {
          DemoKeyCombo(
            keys: KeyCombo.caps(HotKey.symbols(button.modifiers)), held: frame.held,
            lit: frame.result && target(button) != nil)
        }
        mouse(button)
      }
    default:
      if keys.isEmpty {
        // 没设键：一个空的键帽
        DemoKey {
          Image(systemName: "questionmark").font(.system(size: 12, weight: .medium))
            .foregroundStyle(.secondary)
            .frame(width: 28, height: 28)
        }
      } else {
        DemoKeyCombo(keys: keys, held: frame.held, lit: frame.result && litKeys)
      }
    }
  }

  /// 键帽这一下起不起作用（没交给 Kitty 的不亮）
  private var litKeys: Bool {
    switch shown {
    case .secureInput: frame.second && secureInputFallback
    case .blocked: frame.second
    // 第二拍是右键那一行，不是按键
    case .global: !frame.second
    default: true
    }
  }

  /// 一只鼠标：中键（滚轮）和左边两颗侧键，按的那颗按下去时强调色
  private func mouse(_ button: MouseButton) -> some View {
    let shape = RoundedRectangle(cornerRadius: 22, style: .circular)
    let lit = frame.held
    let line = Color(nsColor: .tertiaryLabelColor)
    func fill(_ number: Int) -> Color {
      lit && button.number == number ? Style.brand : DemoFinger.fill
    }
    return ZStack(alignment: .top) {
      shape.fill(Color.primary.opacity(0.04))
        .overlay(shape.strokeBorder(line, lineWidth: 1.5))
        .overlay(alignment: .top) { Rectangle().fill(line).frame(width: 1, height: 26) }
      Capsule(style: .circular)
        .fill(fill(3))
        .overlay(Capsule(style: .circular).strokeBorder(DemoFinger.line, lineWidth: 1))
        .frame(width: 7, height: 15)
        .padding(.top, 9)
      // 侧键：上面一颗是 5（前进）、下面一颗是 4（后退）；第 6 颗起画在下面
      VStack(spacing: 3) {
        ForEach([5, 4], id: \.self) { number in
          RoundedRectangle(cornerRadius: 2, style: .circular)
            .fill(fill(number))
            .overlay(
              RoundedRectangle(cornerRadius: 2, style: .circular).strokeBorder(
                DemoFinger.line, lineWidth: 1)
            )
            .frame(width: 5, height: 11)
        }
      }
      .offset(x: -24, y: 30)
      if button.number > 5 {
        Circle().fill(fill(button.number)).frame(width: 7, height: 7).offset(y: 52)
      }
    }
    .frame(width: 48, height: 76)
    .animation(Style.Motion.snap.curve, value: frame.held)
  }

  // MARK: 小屏幕

  @ViewBuilder private func screen(_ size: CGSize) -> some View {
    let center = CGPoint(x: size.width / 2, y: size.height / 2 + 6)
    Group {
      switch shown {
      case .global(let action):
        if frame.second {
          home(action).position(x: size.width * 0.62, y: 44)
        } else {
          Self.panel(symbol: action.symbol, color: action.color).position(center)
            .opacity(frame.result ? 1 : 0)
            .scaleEffect(frame.result ? 1 : 0.9)
        }
      case .shotTools, .shotOutput:
        capture(size)
      case .secureInput:
        password.position(x: size.width * 0.36, y: size.height * 0.56)
        Self.panel(symbol: HotKeyAction.clipboard.symbol, color: HotKeyAction.clipboard.color)
          .opacity(frame.result && litKeys ? 1 : 0)
          .scaleEffect(frame.result && litKeys ? 1 : 0.9)
          .position(x: size.width * 0.66, y: size.height * 0.5)
      case .panels:
        panels.position(center)
      case .mouse(let button):
        mouseResult(target(button)).position(center)
          .opacity(frame.result ? 1 : 0)
          .scaleEffect(frame.result ? 1 : 0.9)
      case .blocked:
        DemoAppBlocklist(blocked: !(frame.second && frame.result)).position(center)
      }
    }
    .animation(Style.Motion.pop.curve, value: frame)
  }

  /// 一块小面板：功能的色块 + 两行字（触控板手势页的舞台也用它）
  static func panel(symbol: String, color: Color) -> some View {
    let line = Color.black.opacity(0.14)
    return VStack(alignment: .leading, spacing: 7) {
      Capsule().fill(Color.black.opacity(0.06)).frame(height: 9)
      HStack(spacing: 7) {
        KindTile(symbol: symbol, color: color, size: 20)
        VStack(alignment: .leading, spacing: 4) {
          Capsule().fill(line).frame(width: 54, height: 4)
          Capsule().fill(line).frame(width: 38, height: 4)
        }
      }
    }
    .padding(8)
    .frame(width: 124, alignment: .leading)
    .background(ThumbnailBlock(radius: 7))
  }

  /// 主界面：从菜单栏垂下来的一块格子，这一个动作那一格描一圈；藏掉的那一格是一圈虚线
  private func home(_ action: HotKeyAction) -> some View {
    let others: [Color] = [
      Style.Family.clipboard, Style.Family.translate, Style.Family.screenshot, Style.Family.notes,
      Style.Family.command,
    ]
    let shown = onHome(action)
    return LazyVGrid(
      columns: Array(repeating: GridItem(.fixed(18), spacing: 5), count: 3), spacing: 5
    ) {
      ForEach(others.indices, id: \.self) { index in
        RoundedRectangle(cornerRadius: 4, style: .continuous).fill(others[index].opacity(0.75))
          .frame(width: 18, height: 18)
      }
      ZStack {
        if shown {
          KindTile(symbol: action.symbol, color: action.color, size: 18)
            .overlay(
              RoundedRectangle(cornerRadius: 6, style: .continuous).strokeBorder(
                Style.brand, lineWidth: 1.5
              )
              .padding(-2.5))
        } else {
          RoundedRectangle(cornerRadius: 4, style: .continuous)
            .strokeBorder(
              Color.black.opacity(0.4), style: StrokeStyle(lineWidth: 1, dash: [2.5, 2]))
        }
      }
      .frame(width: 18, height: 18)
    }
    .padding(8)
    .frame(width: 86)
    .background(ThumbnailBlock(radius: 7))
  }

  /// 截图：一块框选（四角白点），下面一排工具；标注工具那一段矩形亮、框里画一个；出图那一段截好的那块浮起来钉住
  private func capture(_ size: CGSize) -> some View {
    let tools = Annotation.Tool.allCases.prefix(5)
    let pinned = shown == .shotOutput && frame.result
    let drawn = shown == .shotTools && frame.result
    return ZStack {
      ZStack {
        Color.white.opacity(0.18)
        RoundedRectangle(cornerRadius: 1.5, style: .continuous)
          .strokeBorder(drawn ? Style.brand : .clear, lineWidth: 1.5)
          .frame(width: 44, height: 22)
      }
      .frame(width: 96, height: 46)
      .overlay(Rectangle().strokeBorder(.white, lineWidth: 1))
      .shotCard(RoundedRectangle(cornerRadius: pinned ? 4 : 0, style: .continuous), shown: pinned)
      .overlay(alignment: .topTrailing) {
        if pinned {
          Image(systemName: "pin.fill").font(.system(size: 8, weight: .semibold))
            .foregroundStyle(Style.brand).offset(x: 3, y: -4)
        }
      }
      .scaleEffect(pinned ? 0.9 : 1)
      .offset(x: pinned ? 30 : 0, y: pinned ? -6 : 0)
      .position(x: size.width * 0.42, y: size.height * 0.46)
      HStack(spacing: 3) {
        ForEach(Array(tools), id: \.self) { tool in
          Image(systemName: tool.symbol)
            .font(.system(size: 8, weight: .medium))
            .foregroundStyle(drawn && tool == .rectangle ? Style.onBrand : Color.black.opacity(0.6))
            .frame(width: 15, height: 13)
            .background(
              drawn && tool == .rectangle ? Style.brand : .clear,
              in: RoundedRectangle(cornerRadius: 3, style: .continuous))
        }
      }
      .padding(3)
      .background(ThumbnailBlock(radius: 5))
      .opacity(pinned ? 0 : 1)
      .position(x: size.width * 0.42, y: size.height * 0.46 + 38)
    }
  }

  /// 别的 App 的密码框（锁 + 几个圆点）拿着键盘
  private var password: some View {
    HStack(spacing: 5) {
      Image(systemName: "lock.fill").font(.system(size: 9, weight: .semibold))
        .foregroundStyle(Color.black.opacity(0.5))
      HStack(spacing: 3) {
        ForEach(0..<5, id: \.self) { _ in Circle().fill(Color.black.opacity(0.6)).frame(width: 4) }
      }
      .padding(.horizontal, 6)
      .frame(width: 54, height: 14, alignment: .leading)
      .background(
        RoundedRectangle(cornerRadius: 3, style: .continuous).strokeBorder(
          Style.brand.opacity(0.7), lineWidth: 1))
    }
    .padding(8)
    .background(ThumbnailBlock(radius: 6))
    .overlay(alignment: .topTrailing) {
      // 第一下没交给 Kitty：一个橙色的叉
      Image(systemName: "xmark.circle.fill").font(.system(size: 11, weight: .semibold))
        .foregroundStyle(Color(nsColor: .systemOrange))
        .opacity(frame.result && !frame.second ? 1 : 0)
        .offset(x: 5, y: -5)
    }
  }

  /// 面板（几行）右边弹出操作菜单
  private var panels: some View {
    let line = Color.black.opacity(0.16)
    return HStack(alignment: .top, spacing: 4) {
      VStack(alignment: .leading, spacing: 5) {
        ForEach(0..<4, id: \.self) { index in
          Capsule().fill(index == 1 ? Style.brand.opacity(0.6) : line).frame(
            width: index == 1 ? 60 : 50, height: 4)
        }
      }
      .padding(8)
      .frame(width: 84, height: 54, alignment: .topLeading)
      .background(ThumbnailBlock(radius: 6))
      VStack(alignment: .leading, spacing: 5) {
        ForEach(0..<3, id: \.self) { _ in Capsule().fill(line).frame(width: 34, height: 3.5) }
      }
      .padding(7)
      .background(ThumbnailBlock(radius: 6))
      .floatingShadow()
      .opacity(frame.result ? 1 : 0)
      .scaleEffect(frame.result ? 1 : 0.9, anchor: .topLeading)
      .offset(y: 12)
    }
  }

  /// 鼠标键设的动作：Kitty 的功能、启动器命令一块小面板（鼠标键只收这两种，MouseButtonBindings.accepts）
  @ViewBuilder private func mouseResult(_ target: TrackpadGestureTarget?) -> some View {
    switch target {
    case .action(let action)?: Self.panel(symbol: action.symbol, color: action.color)
    case .command?:
      Self.panel(symbol: HotKeyAction.launcher.symbol, color: HotKeyAction.launcher.color)
    default: EmptyView()
    }
  }

  // MARK: 演

  private func cycle(_ scene: HotkeysDemoScene) async {
    let pause = HotkeysDemoFocus.pause
    partialBlock = HotKeyBlock.list(HotKeyBlock.stored).contains { $0.actions != nil }
    withTransaction(.instant) {
      shown = scene
      frame = HotkeysDemoFrame()
    }
    guard await pause(500), await tap() else { return }
    guard await pause(1400) else { return }
    // 第二拍：全局的看主界面（主界面里列的才有）、输密码的加按 ⌃、停用名单里只停了几个的按一个没停的
    let second: Bool =
      switch scene {
      case .global(let action): !Home.unlisted.contains(action)
      case .secureInput: true
      case .blocked: frame.partial ?? partialBlock
      default: false
      }
    if second {
      withTransaction(.instant) { frame = HotkeysDemoFrame(second: true) }
      guard await pause(400) else { return }
      if case .global = scene {
        frame.result = true
      } else {
        guard await tap() else { return }
      }
      guard await pause(1600) else { return }
    }
    frame.result = false
    _ = await pause(700)
  }

  /// 按一下：按下去、亮起来、松开（结果留着）
  private func tap() async -> Bool {
    frame.held = true
    guard await HotkeysDemoFocus.pause(180) else { return false }
    frame.result = true
    guard await HotkeysDemoFocus.pause(220) else { return false }
    frame.held = false
    return true
  }
}
