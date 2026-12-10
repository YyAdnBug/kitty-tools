// 设置 › 插件 › 键位映射页头下面的演示（2026-12-09，用户手测 0.11.0「键位映射不是做了动画演示吗」；「更多演示」拍板页
// https://claude.ai/artifact/GRNL5yZVeeSVgzHZDJZ36R N6 原定「以后再说」，照那一项的小样补上）：左边两个键帽「源键 → 目标键」，
// 源键按下去、目标键亮一下（强调色）；右边小屏幕上出 Mac 收到的那个键——亮度 ± / 音量 ± 出刘海岛那条亮度音量条、涨或跌一格，
// 别的键在屏幕下沿出一个按键胶囊（同录屏「显示按键」）。跟着这一页选的键盘：有规则就一条条演（字「按 X → 当成 Y」），没选键盘、
// 没有规则时演一个摆出来的例子 Caps Lock → Esc（灰字「· 还没设」）；选好了还没添加的那一对也照它演、灰字。打开这一页、换键盘演一遍，
// 停在一条规则上一直演它，选好源键和目标键、添加或更新了演那一对。舞台外框、小屏幕和「停在哪一行」是几块演示共用的
// （Settings/DemoStage.swift，规矩写在那里）；例子是摆出来的，不碰系统里的键位映射（不调 HIDKeyMapping）。

import SwiftUI

/// 演哪一对：源键 → 目标键（HID 用法编号，同 RemapRule）
struct KeyRemappingDemoScene: Hashable {
  let source: UInt64
  let target: UInt64

  /// 没有规则时摆的例子：Caps Lock → Esc
  static let example = Self(source: 0x7_0000_0039, target: 0x7_0000_0029)

  /// 这几条规则轮着演；没有规则演例子
  static func scenes(_ rules: [RemapRule]) -> [Self] {
    rules.isEmpty ? [example] : rules.map { Self(source: $0.source, target: $0.target) }
  }
}

typealias KeyRemappingDemoFocus = DemoFocus<KeyRemappingDemoScene>

/// 舞台上此刻的样子
struct KeyRemappingDemoFrame: Equatable {
  /// 源键按着
  var pressed = false
  /// 目标键亮着
  var lit = false
  /// 屏幕上那条 / 那个胶囊出来了
  var shown = false
  /// 亮度音量条涨（跌）了那一格
  var stepped = false

  /// 减弱动态效果时、没停在行上时的那一张：按着、亮着、屏幕上出了
  static let still = Self(pressed: true, lit: true, shown: true, stepped: true)
}

struct KeyRemappingDemo: View {
  /// 这一页选的键盘存着的规则（没选键盘时空着）
  let rules: [RemapRule]
  /// 截图自检：摆某一步（不演）
  let staged: KeyRemappingDemoFrame?
  @Environment(KeyRemappingDemoFocus.self) private var focus: KeyRemappingDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @State private var frame: KeyRemappingDemoFrame
  /// 舞台上正演的那一对（轮着演几条规则时一条条换）
  @State private var scene: KeyRemappingDemoScene

  init(rules: [RemapRule], staged: KeyRemappingDemoFrame? = nil) {
    self.rules = rules
    self.staged = staged
    _frame = State(initialValue: staged ?? .still)
    _scene = State(initialValue: KeyRemappingDemoScene.scenes(rules)[0])
  }

  private var play: KeyRemappingDemoFocus.Play {
    let rest = KeyRemappingDemoScene.scenes(rules)[0]
    if staged != nil {
      return .init(scenes: [rest], loops: false, token: nil, values: [], animates: false)
    }
    return focus?.now(rest: rest, values: [], canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [rest], loops: false, token: nil, values: [], animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      HStack(spacing: 8) {
        key(scene.source, held: frame.pressed)
        Image(systemName: "arrow.right")
          .font(.system(size: 10, weight: .semibold))
          .foregroundStyle(.secondary)
        key(scene.target, lit: frame.lit)
      }
    } screen: {
      DemoDesk { size in effect(size) }
    }
    .task(id: play) {
      await KeyRemappingDemoFocus.run(
        play, focus: focus,
        still: { scene in
          withTransaction(.instant) {
            self.scene = scene
            frame = staged ?? .still
          }
        },
        cycle: { scene in await cycle(scene) })
    }
  }

  /// 「按 Caps Lock → 当成 Esc」；不是这把键盘存着的（例子、还没添加的那一对）灰字「· 还没设」
  private var caption: Text {
    let source = HIDKey.title(scene.source)
    let target = HIDKey.title(scene.target)
    if rules.contains(where: { $0.source == scene.source && $0.target == scene.target }) {
      return Text("按 \(source) → 当成 \(target)").foregroundStyle(.primary)
    }
    return Text("按 \(source) → 当成 \(target) · 还没设").foregroundStyle(.secondary)
  }

  /// 键帽上写键的名字（英文键帽名，同选单；太长的缩一点）
  private func key(_ id: UInt64, held: Bool = false, lit: Bool = false) -> some View {
    DemoKey(held: held, lit: lit) {
      Text(verbatim: HIDKey.title(id))
        .font(.system(size: 11, weight: .medium))
        .lineLimit(1)
        .minimumScaleFactor(0.6)
        .padding(.horizontal, 7)
        .frame(minWidth: 40, maxWidth: 92)
        .frame(height: 28)
    }
  }

  // MARK: 屏幕

  /// 亮度 ± / 音量 ±（HIDKey.media 里那四个）出亮度音量条：哪一种、按之前和按之后的格
  private var level: (effect: EdgeEffect, from: Double, to: Double)? {
    switch scene.target {
    case 0xC_0000_006F: (.brightness, 0.4, 0.52)
    case 0xC_0000_0070: (.brightness, 0.52, 0.4)
    case 0xC_0000_00E9: (.volume, 0.4, 0.52)
    case 0xC_0000_00EA: (.volume, 0.52, 0.4)
    default: nil
    }
  }

  /// Mac 收到的那个键：亮度音量条挂在上沿（同刘海岛），别的键一个胶囊在下沿（同录屏显示按键）
  private func effect(_ size: CGSize) -> some View {
    Group {
      if let level {
        DemoLevel(effect: level.effect, level: frame.stepped ? level.to : level.from)
          .animation(Style.Motion.settle.curve, value: frame.stepped)
          .position(x: size.width / 2, y: 20)
      } else {
        Text(verbatim: HIDKey.title(scene.target))
          .font(.system(size: 11, weight: .semibold))
          .lineLimit(1)
          .foregroundStyle(.white)
          .padding(.horizontal, 11)
          .frame(height: 20)
          .background(.black.opacity(0.75), in: Capsule())
          // 窗口下沿和屏幕下沿正中间（不压窗口）
          .position(x: size.width / 2, y: size.height - 14)
      }
    }
    .scaleEffect(frame.shown ? 1 : 0.9)
    .opacity(frame.shown ? 1 : 0)
    .animation(
      frame.shown ? Style.Motion.pop.curve : Style.Motion.retract.curve, value: frame.shown)
  }

  // MARK: 演

  /// 一轮：源键按下去 → 目标键亮、屏幕上出它（亮度音量条再走一格）→ 松手、目标键暗下去 → 屏幕上那个过一会儿收起
  private func cycle(_ scene: KeyRemappingDemoScene) async {
    let pause = KeyRemappingDemoFocus.pause
    withTransaction(.instant) {
      self.scene = scene
      frame = KeyRemappingDemoFrame()
    }
    guard await pause(500) else { return }
    frame.pressed = true
    guard await pause(120) else { return }
    frame.lit = true
    frame.shown = true
    guard await pause(180) else { return }
    frame.stepped = true
    guard await pause(700) else { return }
    frame.pressed = false
    frame.lit = false
    guard await pause(900) else { return }
    frame.shown = false
    _ = await pause(900)
  }
}
