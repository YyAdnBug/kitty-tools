// 设置 › 睡眠关蓝牙在右边演示窗格里的画面（2026-12-18 右侧窗格推到全部页；骨架在 SettingsDemoPane.swift）。
// 左边一台正面看的笔记本（屏幕里一小块桌面，菜单栏上一个蓝牙图标；合上时屏幕往下扣成一条，睡着时屏幕暗下去、一个月亮），
// 右边连着蓝牙的三样：AirPods、妙控鼠标、妙控键盘，中间一个蓝牙标记（开着强调色、连线实的；关了变灰、一道斜杠、连线断开）。
// 两行都是过程，停在行上循环演：
// - 只在合上盖子时关：醒着 → 开着盖子睡着（开着这一项蓝牙照旧，关着也关掉）
// - 醒来时重新打开蓝牙：合着盖子睡着、蓝牙关着 → 打开盖子醒来（开着这一项蓝牙打开，关着还关着）
// 一切是摆出来的：不碰蓝牙、不读盖子、不写偏好。

import SwiftUI

struct BluetoothSnoozePane: View {
  let item: SettingsItem?
  let step: Int
  @AppStorage(Prefs.bluetoothSnoozeLidOnly) private var lidOnly = true
  @AppStorage(Prefs.bluetoothSnoozeReopen) private var reopen = true
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  /// 画面里能被指的几块：蓝牙和连着的那几样、笔记本
  enum Spot: Hashable { case bluetooth, laptop }

  // MARK: 每一行怎么讲

  static func point(_ item: SettingsItem?) -> PanePoint {
    switch item {
    case .bluetoothLidOnly?:
      PanePoint(
        spot: Spot.bluetooth, tag: "开着盖子睡着时",
        note: "合上盖子睡着时都关；开着盖子睡着时不关，蓝牙键盘鼠标照样能叫醒电脑。", beats: [1300, 2600])
    case .bluetoothReopen?:
      PanePoint(
        spot: Spot.bluetooth, tag: "醒来时", note: "醒来时把睡前关掉的蓝牙打开；本来就关着的不会被打开。",
        beats: [1300, 2600])
    default:
      PanePoint(title: "睡眠关蓝牙现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  // MARK: 画面

  private static let size = SettingsPaneCard.picture

  /// 此刻：盖子合着、睡着了、蓝牙开着
  private var state: (closed: Bool, asleep: Bool, bluetooth: Bool) {
    switch item {
    case .bluetoothLidOnly?: (false, step >= 1, step == 0 || lidOnly)
    case .bluetoothReopen?: (step == 0, step == 0, step >= 1 && reopen)
    default: (false, false, true)
    }
  }

  var body: some View {
    let state = state
    ZStack(alignment: .topLeading) {
      LinearGradient(
        colors: [Color(white: 0.5, opacity: 0.1), Color(white: 0.5, opacity: 0.22)],
        startPoint: .top, endPoint: .bottom)
      laptop(closed: state.closed, asleep: state.asleep, bluetooth: state.bluetooth)
        // 笔记本是那一幕本身（合没合、睡没睡）：指着蓝牙时也不淡
        .paneSpot(Spot.laptop, also: [Spot.bluetooth])
        .offset(x: 10, y: 34)
      devices(on: state.bluetooth)
        .paneSpot(Spot.bluetooth)
        .offset(x: 160, y: 24)
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    .animation(reduceMotion ? nil : Style.Motion.settle.curve, value: [lidOnly, reopen])
    .accessibilityHidden(true)
  }

  /// 正面看的笔记本：屏幕（一小块桌面，菜单栏上蓝牙图标）+ 底座；合上时屏幕往下扣成一条，睡着时暗下去、一个月亮
  private func laptop(closed: Bool, asleep: Bool, bluetooth: Bool) -> some View {
    let screen = CGSize(width: 126, height: 82)
    return VStack(spacing: 0) {
      ZStack {
        PaneDesk(size: screen) {
          PaneBluetoothGlyph(on: bluetooth).frame(width: 5, height: 7)
        }
        Color.black.opacity(asleep ? 0.85 : 0)
        Image(systemName: "moon.zzz.fill").font(.system(size: 18))
          .foregroundStyle(.white.opacity(0.85))
          .opacity(asleep && !closed ? 1 : 0)
      }
      .frame(width: screen.width, height: screen.height)
      .clipShape(RoundedRectangle(cornerRadius: 3, style: .continuous))
      .padding(3)
      .background(Color(white: 0.12), in: RoundedRectangle(cornerRadius: 5, style: .continuous))
      // 合上：屏幕往底座上扣，只剩一条盖子的边
      .scaleEffect(y: closed ? 0.06 : 1, anchor: .bottom)
      .frame(height: screen.height + 6, alignment: .bottom)
      UnevenRoundedRectangle(bottomLeadingRadius: 3, bottomTrailingRadius: 3, style: .continuous)
        .fill(Color(white: 0.62))
        .frame(width: screen.width + 26, height: 6)
    }
    .frame(width: screen.width + 26)
  }

  /// 连着蓝牙的三样，中间一个蓝牙标记：开着连线是实的，关了断开、淡下去
  private func devices(on: Bool) -> some View {
    let center = CGPoint(x: 40, y: 64)
    let ends = [CGPoint(x: 14, y: 14), CGPoint(x: 66, y: 14), CGPoint(x: 40, y: 122)]
    let symbols = ["airpodspro", "magicmouse.fill", "keyboard.fill"]
    return ZStack(alignment: .topLeading) {
      ForEach(ends.indices, id: \.self) { index in
        Path { path in
          path.move(to: center)
          path.addLine(to: ends[index])
        }
        .stroke(
          on ? Style.brand.opacity(0.7) : Color.secondary.opacity(0.35),
          style: StrokeStyle(lineWidth: 1.2, dash: on ? [] : [2.5, 3]))
      }
      ForEach(ends.indices, id: \.self) { index in
        Image(systemName: symbols[index])
          .font(.system(size: 13))
          .foregroundStyle(Color.primary.opacity(0.7))
          .frame(width: 28, height: 28)
          .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 7, style: .continuous))
          .overlay(RoundedRectangle(cornerRadius: 7, style: .continuous).hairlineBorder())
          .opacity(on ? 1 : 0.5)
          .position(ends[index])
      }
      ZStack {
        Circle().fill(on ? Style.brand : Color.gray.opacity(0.55))
        BluetoothRune()
          .stroke(.white, style: StrokeStyle(lineWidth: 1.8, lineCap: .round, lineJoin: .round))
          .frame(width: 10, height: 18)
        if !on {
          Capsule().fill(.white).frame(width: 2, height: 30).rotationEffect(.degrees(-45))
        }
      }
      .frame(width: 30, height: 30)
      .position(center)
    }
    .frame(width: 80, height: 140)
  }
}

/// 菜单栏上的蓝牙图标（关着时淡下去）
private struct PaneBluetoothGlyph: View {
  let on: Bool

  var body: some View {
    BluetoothRune()
      .stroke(.primary, style: StrokeStyle(lineWidth: 0.9, lineCap: .round, lineJoin: .round))
      .opacity(on ? 0.85 : 0.3)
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
