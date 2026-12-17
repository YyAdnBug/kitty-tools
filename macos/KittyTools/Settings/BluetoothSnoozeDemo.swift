// 设置 › 睡眠关蓝牙页头下面的演示（2026-12-17「设置的演示」第 9 批，mac-whisker/settings.md「设置的演示」）。
// 左边一台侧着看的笔记本（盖子合上、打开），睡着时屏幕上一个月亮；右边一小块屏幕正中一个蓝牙标记，连着一只鼠标、一副耳机
// （开着是强调色、连线是实的；关了变灰、画一道斜杠、连线断开）。两段：
// - 只在合上盖子时关：先合上盖子睡 → 蓝牙关；再打开、醒来；再开着盖子睡 → 开着这一项时蓝牙照旧，关着时也关掉；
// - 醒来时重新打开蓝牙：合着盖子睡着、蓝牙关着 → 打开盖子醒来，开着这一项时蓝牙打开，关着时还关着。
// 打开这一页先演一遍两段，停在哪一行演哪一段，改了演一遍。一切是摆出来的：不碰蓝牙、不读盖子、不写偏好。
// 舞台外框、小屏幕和「停在哪一行」是几块演示共用的（Settings/DemoStage.swift）。

import SwiftUI

enum BluetoothSnoozeDemoScene: Hashable {
  case lidOnly, reopen

  static let tour: [Self] = [.lidOnly, .reopen]
}

typealias BluetoothSnoozeDemoFocus = DemoFocus<BluetoothSnoozeDemoScene>

/// 舞台此刻的样子
struct BluetoothSnoozeDemoFrame: Equatable {
  /// 盖子合着
  var closed = false
  /// 睡着了
  var asleep = false
  /// 蓝牙开着
  var bluetooth = true
  /// 演到第几拍（说明跟着换）：只在合盖时关那一段 0 合上睡、1 醒来、2 开着盖子睡；醒来那一段 0 睡着、1 醒来
  var beat = 0

  static func still(_ scene: BluetoothSnoozeDemoScene, lidOnly: Bool, reopen: Bool) -> Self {
    switch scene {
    case .lidOnly: Self(asleep: true, bluetooth: lidOnly, beat: 2)
    case .reopen: Self(bluetooth: reopen, beat: 1)
    }
  }
}

struct BluetoothSnoozeDemo: View {
  /// 截图自检：摆一段的某一步（不演）
  let staged: (scene: BluetoothSnoozeDemoScene, frame: BluetoothSnoozeDemoFrame)?
  @Environment(BluetoothSnoozeDemoFocus.self) private var focus: BluetoothSnoozeDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @AppStorage(Prefs.bluetoothSnoozeLidOnly) private var lidOnly = true
  @AppStorage(Prefs.bluetoothSnoozeReopen) private var reopen = true
  @State private var shown: BluetoothSnoozeDemoScene
  @State private var frame: BluetoothSnoozeDemoFrame

  init(staged: (scene: BluetoothSnoozeDemoScene, frame: BluetoothSnoozeDemoFrame)? = nil) {
    self.staged = staged
    _shown = State(initialValue: staged?.scene ?? .lidOnly)
    _frame = State(initialValue: staged?.frame ?? .still(.lidOnly, lidOnly: true, reopen: true))
  }

  private var play: BluetoothSnoozeDemoFocus.Play {
    let values = ["\(lidOnly)", "\(reopen)"]
    if let staged {
      return .init(
        scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .lidOnly, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.lidOnly], loops: false, token: nil, values: values, animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      laptop
    } screen: {
      DemoDesk(window: 0) { size in desk(size) }
    }
    .task(id: play) {
      await BluetoothSnoozeDemoFocus.run(
        play, focus: focus,
        still: { scene in
          withTransaction(.instant) {
            shown = scene
            frame = staged?.frame ?? .still(scene, lidOnly: lidOnly, reopen: reopen)
          }
        },
        cycle: { scene in await cycle(scene) })
    }
  }

  // MARK: 一行字

  private var caption: Text {
    let on = frame.bluetooth
    switch (shown, frame.beat) {
    case (.lidOnly, 0):
      return .demoCaption(String(localized: "合上盖子睡着"), result: String(localized: "蓝牙关掉"))
    case (.lidOnly, 1):
      return .demoCaption(String(localized: "打开盖子"), result: String(localized: "醒来"))
    case (.lidOnly, _):
      return .demoCaption(
        String(localized: "开着盖子睡着"),
        result: on ? String(localized: "蓝牙照旧") : String(localized: "蓝牙也关掉"))
    case (.reopen, 0):
      return .demoCaption(String(localized: "睡着时"), result: String(localized: "蓝牙关着"))
    case (.reopen, _):
      return .demoCaption(
        String(localized: "醒来"),
        result: on ? String(localized: "蓝牙重新打开") : String(localized: "蓝牙还关着"))
    }
  }

  // MARK: 左边

  /// 侧着看的笔记本：底座一条，盖子绕铰链转（开着往后仰一点，合上平躺在底座上）；睡着时盖子上一个月亮
  private var laptop: some View {
    let lid = RoundedRectangle(cornerRadius: 2, style: .continuous)
    return ZStack(alignment: .bottomLeading) {
      RoundedRectangle(cornerRadius: 2.5, style: .continuous)
        .fill(Color.secondary.opacity(0.55))
        .frame(width: 96, height: 6)
      lid.fill(Color.secondary.opacity(0.4))
        .overlay(lid.strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 1))
        .frame(width: 5, height: 80)
        // 铰链在左下角：开着往后仰 14°，合上转到平躺在底座上
        .rotationEffect(.degrees(frame.closed ? 90 : -14), anchor: .bottom)
        .offset(x: 1.5, y: -5)
      Image(systemName: "moon.zzz.fill")
        .font(.system(size: 14))
        .foregroundStyle(Style.brand)
        .offset(x: 44, y: -40)
        .opacity(frame.asleep ? 1 : 0)
    }
    .frame(width: 110, height: 84, alignment: .bottomLeading)
    .animation(Style.Motion.settle.curve, value: frame.closed)
    .animation(Style.Curve.fadeIn, value: frame.asleep)
  }

  // MARK: 右边

  private func desk(_ size: CGSize) -> some View {
    let center = CGPoint(x: size.width / 2, y: size.height / 2 + 4)
    let mouse = CGPoint(x: center.x - 70, y: center.y + 4)
    let headphones = CGPoint(x: center.x + 70, y: center.y + 4)
    let on = frame.bluetooth
    return ZStack(alignment: .topLeading) {
      // 睡着时屏幕暗下去（垫在下面：蓝牙那几样照样看得清开没开）
      Color.black.opacity(frame.asleep ? 0.55 : 0)
      ForEach([mouse, headphones], id: \.x) { end in
        Path { path in
          path.move(to: center)
          path.addLine(to: end)
        }
        .stroke(
          on ? Style.brand.opacity(0.7) : Color.secondary.opacity(0.35),
          style: StrokeStyle(lineWidth: 1.5, dash: on ? [] : [3, 4]))
      }
      gadget("computermouse.fill").position(mouse)
      gadget("headphones").position(headphones)
      ZStack {
        Circle().fill(on ? Style.brand : Color.gray.opacity(0.55))
        BluetoothRune()
          .stroke(.white, style: StrokeStyle(lineWidth: 2, lineCap: .round, lineJoin: .round))
          .frame(width: 13, height: 22)
        if !on {
          Capsule().fill(.white).frame(width: 2.5, height: 40).rotationEffect(.degrees(-45))
        }
      }
      .frame(width: 38, height: 38)
      .scaleEffect(on ? 1 : 0.92)
      .position(center)
    }
    .frame(width: size.width, height: size.height)
    .animation(Style.Motion.pop.curve, value: frame.bluetooth)
    .animation(Style.Motion.settle.curve, value: frame.asleep)
  }

  /// 连着蓝牙的一样东西：一块白底上它的符号，蓝牙关着时淡下去
  private func gadget(_ symbol: String) -> some View {
    Image(systemName: symbol)
      .font(.system(size: 15))
      .foregroundStyle(Color.black.opacity(0.6))
      .frame(width: 30, height: 30)
      .background(ThumbnailBlock(radius: 7))
      .opacity(frame.bluetooth ? 1 : 0.5)
  }

  // MARK: 演

  private func cycle(_ scene: BluetoothSnoozeDemoScene) async {
    let pause = BluetoothSnoozeDemoFocus.pause
    withTransaction(.instant) {
      shown = scene
      frame = BluetoothSnoozeDemoFrame(
        closed: scene == .reopen, asleep: scene == .reopen,
        bluetooth: scene != .reopen)
    }
    guard await pause(600) else { return }
    switch scene {
    case .lidOnly:
      // 合上盖子睡着：蓝牙关掉
      frame.closed = true
      guard await pause(400) else { return }
      frame.asleep = true
      guard await pause(300) else { return }
      frame.bluetooth = false
      guard await pause(1300) else { return }
      // 打开盖子醒来（这一段先当醒来会打开蓝牙）
      frame.beat = 1
      frame.closed = false
      frame.asleep = false
      guard await pause(400) else { return }
      frame.bluetooth = true
      guard await pause(1100) else { return }
      // 开着盖子睡着：开着这一项时蓝牙照旧
      frame.beat = 2
      frame.asleep = true
      guard await pause(400) else { return }
      if !lidOnly { frame.bluetooth = false }
      guard await pause(1600) else { return }
    case .reopen:
      guard await pause(700) else { return }
      frame.beat = 1
      frame.closed = false
      guard await pause(400) else { return }
      frame.asleep = false
      guard await pause(300) else { return }
      if reopen { frame.bluetooth = true }
      guard await pause(1700) else { return }
    }
    _ = await pause(400)
  }
}

/// 蓝牙的标记（ᛒ）：一竖、右边上下两个尖、左边两撇；按框的比例画
nonisolated struct BluetoothRune: Shape {
  func path(in rect: CGRect) -> Path {
    func point(_ x: CGFloat, _ y: CGFloat) -> CGPoint {
      CGPoint(x: rect.minX + rect.width * x, y: rect.minY + rect.height * y)
    }
    var path = Path()
    path.move(to: point(0, 0.27))
    path.addLine(to: point(1, 0.73))
    path.addLine(to: point(0.5, 1))
    path.addLine(to: point(0.5, 0))
    path.addLine(to: point(1, 0.27))
    path.addLine(to: point(0, 0.73))
    return path
  }
}
