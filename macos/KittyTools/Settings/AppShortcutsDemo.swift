// 设置 › App 快捷键页头下面的演示（2026-12-09，「更多演示」拍板页 https://claude.ai/artifact/GRNL5yZVeeSVgzHZDJZ36R N2「全部按推荐」）：
// 左边一排修饰键（⇧ ⌃ ⌥ ⌘），设的那个键按下去、外面一圈走满「按住多久」（0.6 / 1 / 2 秒，同 AppShortcuts.delay），右边摆着的那扇窗口上
// 浮出它的菜单快捷键面板（按菜单分组的几行，名字画成灰条、键照写）；停一会儿松手，面板收起。关着「按住一个键叫出来」时照样演，
// 字是灰的「· 关着」。打开这一页先演一遍，停在那三行上一直演，改了演一遍。舞台外框、小屏幕和「停在哪一行」是几块演示共用的
// （Settings/DemoStage.swift，规矩写在那里）。

import SwiftUI

/// 只有一段：按住那个键
enum AppShortcutsDemoScene: Hashable {
  case hold
}

typealias AppShortcutsDemoFocus = DemoFocus<AppShortcutsDemoScene>

/// 舞台上此刻的样子
struct AppShortcutsDemoFrame: Equatable {
  /// 那个键按着
  var pressed = false
  /// 那一圈走了多少（0 … 1）
  var ring = 0.0
  /// 面板出来了
  var panel = false

  /// 减弱动态效果时、没停在行上时的那一张：键按着、圈走满、面板在
  static let still = Self(pressed: true, ring: 1, panel: true)
}

struct AppShortcutsDemo: View {
  /// 截图自检：摆某一步（不演）
  let staged: AppShortcutsDemoFrame?
  @Environment(AppShortcutsDemoFocus.self) private var focus: AppShortcutsDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @AppStorage(Prefs.appShortcutsHold) private var hold = true
  @AppStorage(Prefs.appShortcutsDelay) private var delay = 1000
  @AppStorage(Prefs.appShortcutsHoldKey) private var holdKey = ModifierTaps.Key.command.rawValue
  @State private var frame: AppShortcutsDemoFrame

  init(staged: AppShortcutsDemoFrame? = nil) {
    self.staged = staged
    _frame = State(initialValue: staged ?? .still)
  }

  private var key: ModifierTaps.Key { AppShortcuts.holdKey(holdKey) }
  private var milliseconds: Int { AppShortcuts.delay(delay) }

  private var play: AppShortcutsDemoFocus.Play {
    let values = ["\(hold)", "\(milliseconds)", key.rawValue]
    if staged != nil {
      return .init(scenes: [.hold], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .hold, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.hold], loops: false, token: nil, values: values, animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      keys
    } screen: {
      DemoDesk { size in
        panel
          .scaleEffect(frame.panel ? 1 : 0.94)
          .opacity(frame.panel ? 1 : 0)
          .animation(
            frame.panel ? Style.Motion.pop.curve : Style.Motion.retract.curve, value: frame.panel
          )
          .position(x: size.width / 2 + 10, y: size.height / 2 + 4)
      }
    }
    .task(id: play) {
      await AppShortcutsDemoFocus.run(
        play, focus: focus,
        still: { _ in withTransaction(.instant) { frame = staged ?? .still } },
        cycle: { _ in await cycle() })
    }
  }

  /// 「按住 ⌘ 1 秒 → 这个 App 的快捷键」；关着的灰字
  private var caption: Text {
    .demoCaption(
      String(localized: "按住 \(key.symbol) \(DockPreviewTab.title(milliseconds))"),
      result: hold ? String(localized: "这个 App 的快捷键") : nil, unset: .off)
  }

  // MARK: 键

  /// 一排修饰键：设的那个按下去（沉一点、变暗），外面一圈强调色走满「按住多久」
  private var keys: some View {
    HStack(spacing: 6) {
      ForEach([ModifierTaps.Key.shift, .control, .option, .command], id: \.self) { each in
        let held = each == key && frame.pressed
        Text(verbatim: each.symbol)
          .font(.system(size: 15))
          .frame(width: 30, height: 28)
          .background(
            RoundedRectangle(cornerRadius: 6, style: .continuous)
              .fill(
                Color(nsColor: held ? .unemphasizedSelectedContentBackgroundColor : .controlColor)
              )
              .shadow(color: .black.opacity(held ? 0 : 0.25), radius: 0, y: 1.5)
          )
          .overlay(
            RoundedRectangle(cornerRadius: 6, style: .continuous)
              .strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 0.5)
          )
          .offset(y: held ? 1.5 : 0)
          .animation(Style.Motion.snap.curve, value: held)
          .overlay {
            if each == key {
              RoundedRectangle(cornerRadius: 9, style: .continuous)
                .trim(from: 0, to: frame.ring)
                .stroke(Style.brand, style: StrokeStyle(lineWidth: 2, lineCap: .round))
                .padding(-4)
                .animation(
                  frame.ring > 0
                    ? Style.Curve.keyHold(seconds: Double(milliseconds) / 1000) : nil,
                  value: frame.ring)
            }
          }
      }
    }
  }

  // MARK: 面板

  /// 快捷键面板：按菜单分两组，每行一个灰条（名字）+ 照写的键
  private var panel: some View {
    let groups: [[String]] = [["⌘T", "⇧⌘W"], ["⌘F", "⌘G"]]
    let line = Color.black.opacity(0.14)
    return VStack(alignment: .leading, spacing: 4) {
      ForEach(groups.indices, id: \.self) { group in
        Capsule().fill(Color.black.opacity(0.25)).frame(width: 26, height: 4)
        ForEach(groups[group], id: \.self) { combo in
          HStack {
            Capsule().fill(line).frame(width: [62, 48, 56][combo.count % 3], height: 4)
            Spacer(minLength: 8)
            Text(verbatim: combo)
              .font(.system(size: 8, weight: .medium))
              .foregroundStyle(Color.black.opacity(0.6))
          }
        }
      }
    }
    .padding(8)
    .frame(width: 136, alignment: .leading)
    .background(ThumbnailBlock(radius: 7))
  }

  // MARK: 演

  /// 一轮：键按下、圈走满「按住多久」→ 面板浮出来 → 停一会儿松手、面板收起
  private func cycle() async {
    let pause = AppShortcutsDemoFocus.pause
    withTransaction(.instant) { frame = AppShortcutsDemoFrame() }
    guard await pause(500) else { return }
    frame.pressed = true
    frame.ring = 1
    guard await pause(milliseconds) else { return }
    frame.panel = true
    guard await pause(1600) else { return }
    frame.pressed = false
    frame.panel = false
    withTransaction(.instant) { frame.ring = 0 }
    _ = await pause(800)
  }
}
