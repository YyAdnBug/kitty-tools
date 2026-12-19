// 设置 › 窗口布局页头下面的演示（2026-12-19，mac-whisker/settings.md「设置的演示」）：左边是这一下按的键帽（照现在设的键，没设是
// 一个问号键帽），下面一行「⌃⌥← → 左半屏」；右边一小块屏幕上，按下去先淡淡描出要去的那块，再把窗口弹过去。一轮依次演居中、左半屏、
// 右半屏、左上四分之一、左三分之一、最大化、还原（回到一开始的样子，接着下一轮不跳）；位置用插件自己的算法（WindowPlacement）在一块
// 虚拟的屏上算。打开这一页先演一遍，停在「快捷键」那一行一直轮着演，介绍页上同样一直轮着。一切是摆出来的：不发键、不动真的窗口、
// 不写偏好。舞台外框、键帽、小屏幕见 DemoStage.swift / DemoPrimitives.swift。

import SwiftUI

/// 只有一段：轮着摆几样
enum WindowLayoutDemoScene: Hashable {
  case tour
}

typealias WindowLayoutDemoFocus = DemoFocus<WindowLayoutDemoScene>

/// 舞台此刻的样子：窗口和要去的那块都在虚拟屏（screen）上，Cocoa 坐标（原点左下）
struct WindowLayoutDemoFrame: Equatable {
  /// 这一拍演的动作（键帽、说明）
  var action: HotKeyAction = .layoutLeftHalf
  var window = WindowLayoutDemoFrame.home
  /// 要去的那块：按下去时描出来，窗口到了就淡掉
  var zone: CGRect?
  /// 键帽按着
  var held = false
  /// 截图自检直接给键帽上的字（nil = 照偏好现读）
  var keys: [String]?

  /// 虚拟屏的可用区域（宽高比同小屏幕里菜单栏下面那块）
  static let screen = CGRect(x: 0, y: 0, width: 300, height: 165)
  /// 一开始那扇窗口
  static let home = CGRect(x: 30, y: 40, width: 140, height: 90)

  /// 一轮演哪几样、每样摆到哪（居中先演：之后的「还原」回到 home，下一轮接得上）
  static let tour: [(action: HotKeyAction, window: CGRect)] = {
    var window = home
    let actions: [HotKeyAction] = [
      .layoutCenter, .layoutLeftHalf, .layoutRightHalf, .layoutTopLeft, .layoutFirstThird,
      .layoutMaximize, .layoutRestore,
    ]
    return actions.map { action in
      window = WindowPlacement.frame(for: action, in: screen, window: window) ?? home
      return (action, window)
    }
  }()

  /// 减弱动态效果时、没在演时的那一张：左半屏摆好了、键帽按着
  static let still = Self(
    action: .layoutLeftHalf,
    window: WindowPlacement.frame(for: .layoutLeftHalf, in: screen, window: home) ?? home,
    held: true)
}

struct WindowLayoutDemo: View {
  /// 截图自检：摆某一拍（不演）
  let staged: WindowLayoutDemoFrame?
  @Environment(WindowLayoutDemoFocus.self) private var focus: WindowLayoutDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @State private var frame: WindowLayoutDemoFrame

  init(staged: WindowLayoutDemoFrame? = nil) {
    self.staged = staged
    _frame = State(initialValue: staged ?? .still)
  }

  private var play: WindowLayoutDemoFocus.Play {
    if staged != nil {
      return .init(scenes: [.tour], loops: false, token: nil, values: [], animates: false)
    }
    return focus?.now(rest: .tour, values: [], canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.tour], loops: false, token: nil, values: [], animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      if keys.isEmpty {
        DemoKey {
          Image(systemName: "questionmark").font(.system(size: 12, weight: .medium))
            .foregroundStyle(.secondary)
            .frame(width: 28, height: 28)
        }
      } else {
        DemoKeyCombo(keys: keys, held: frame.held, lit: frame.held)
      }
    } screen: {
      DemoDesk(window: 0) { size in desk(size) }
    }
    .task(id: play) {
      await WindowLayoutDemoFocus.run(
        play, focus: focus,
        still: { _ in withTransaction(.instant) { frame = staged ?? .still } },
        cycle: { _ in await cycle() })
    }
  }

  /// 键帽上的字：这个动作现在的键（没设是空的）
  private var keys: [String] {
    frame.keys ?? KeyCombo.caps(frame.action.hotKey?.display ?? "")
  }

  /// 「⌃⌥← → 左半屏」；没设键的灰字「几乎最大化 · 还没设」
  private var caption: Text {
    keys.isEmpty
      ? .demoCaption(frame.action.title, result: nil)
      : .demoCaption(keys.joined(), result: frame.action.title)
  }

  // MARK: 小屏幕

  /// 菜单栏（7 高）下面留一圈边当可用区域，虚拟屏按它缩放
  private func desk(_ size: CGSize) -> some View {
    let area = CGRect(x: 5, y: 12, width: size.width - 10, height: size.height - 17)
    let screen = WindowLayoutDemoFrame.screen
    func place(_ rect: CGRect) -> CGRect {
      CGRect(
        x: area.minX + rect.minX / screen.width * area.width,
        y: area.minY + (screen.maxY - rect.maxY) / screen.height * area.height,
        width: rect.width / screen.width * area.width,
        height: rect.height / screen.height * area.height)
    }
    let window = place(frame.window)
    let zone = frame.zone.map(place)
    return ZStack(alignment: .topLeading) {
      RoundedRectangle(cornerRadius: 4, style: .continuous)
        .fill(Style.brand.opacity(0.18))
        .overlay(
          RoundedRectangle(cornerRadius: 4, style: .continuous)
            .strokeBorder(Style.brand, style: StrokeStyle(lineWidth: 1.5, dash: [4, 3]))
        )
        .frame(width: zone?.width ?? window.width, height: zone?.height ?? window.height)
        .offset(x: zone?.minX ?? window.minX, y: zone?.minY ?? window.minY)
        .opacity(zone == nil ? 0 : 1)
        .animation(Style.Curve.fadeIn, value: frame.zone)
      ThumbnailBlock(radius: 4)
        .overlay(alignment: .topLeading) { titleBar }
        .frame(width: window.width, height: window.height)
        .offset(x: window.minX, y: window.minY)
        .animation(Style.Motion.pop.curve, value: frame.window)
    }
  }

  /// 窗口左上角的三个小圆点（看得出是一扇窗口）
  private var titleBar: some View {
    HStack(spacing: 2.5) {
      ForEach(0..<3, id: \.self) { _ in
        Circle().fill(Color.black.opacity(0.2)).frame(width: 4, height: 4)
      }
    }
    .padding(4)
  }

  // MARK: 演

  /// 一轮：每一样按下键帽、描出要去的那块 → 窗口弹过去、那块淡掉 → 停一会儿
  private func cycle() async {
    let pause = WindowLayoutDemoFocus.pause
    withTransaction(.instant) { frame = WindowLayoutDemoFrame(action: .layoutCenter) }
    guard await pause(400) else { return }
    for step in WindowLayoutDemoFrame.tour {
      withTransaction(.instant) { frame.action = step.action }
      frame.held = true
      frame.zone = step.window
      guard await pause(320) else { return }
      frame.window = step.window
      frame.held = false
      guard await pause(260) else { return }
      frame.zone = nil
      guard await pause(800) else { return }
    }
  }
}
