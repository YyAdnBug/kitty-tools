// 设置 › 键位映射在右边演示窗格里的画面（2026-12-18 右侧窗格推到全部页；骨架在 SettingsDemoPane.swift，共用小件在 PaneParts.swift）。
// 一把写实的键盘（功能键一排、数字、字母、修饰键、方向键，键帽上照印的写），换掉的那个键（源键）填强调色、上面一个小气泡写
// 「→ 目标键」，目标键要是也在这把键盘上就描一圈虚线；上面一小块屏幕，屏幕下沿是 Mac 收到的那个键（同录屏的显示按键）、亮度音量
// 是刘海上那一条。停在一条规则上（detail「源-目标」，HID 用法编号）画那一条；还没选键盘、没有规则时画一个例子 Caps Lock → Esc。
// 一切是摆出来的：不碰系统里的键位映射、不读键盘、不写偏好。

import SwiftUI

struct KeyRemappingPane: View {
  let item: SettingsItem?
  /// 停在哪一条规则上：「源-目标」（十进制的 HID 用法编号）
  let detail: String?
  @Environment(\.colorScheme) private var colorScheme
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  enum Spot: Hashable { case source, screen }

  private static let size = SettingsPaneCard.picture
  /// 没有规则时的例子：Caps Lock → Esc
  private static let example = (source: UInt64(0x7_0000_0039), target: UInt64(0x7_0000_0029))

  static func detail(source: UInt64, target: UInt64) -> String { "\(source)-\(target)" }

  /// detail 里的那一对（认不出就是例子）
  private static func pair(_ detail: String?) -> (source: UInt64, target: UInt64)? {
    guard let parts = detail?.split(separator: "-"), parts.count == 2,
      let source = UInt64(parts[0]), let target = UInt64(parts[1])
    else { return nil }
    return (source, target)
  }

  static func point(_ item: SettingsItem?, detail: String?) -> PanePoint {
    if let pair = pair(detail) {
      return PanePoint(
        title: "\(HIDKey.title(pair.source)) → \(HIDKey.title(pair.target))", spot: Spot.source,
        tag: "按 \(HIDKey.title(pair.source))",
        note: "按这个键时，Mac 收到的是 \(HIDKey.title(pair.target))；只改这一把键盘。")
    }
    if item == .keyRemappingKeyboard {
      return PanePoint(
        spot: Spot.source, tag: "例子", note: "选一把键盘，给它加几条：按源键时 Mac 收到的是目标键。下面是一个例子：Caps Lock 当成 Esc。"
      )
    }
    return PanePoint(title: "键位映射现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
  }

  private var pair: (source: UInt64, target: UInt64) { Self.pair(detail) ?? Self.example }

  var body: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk(size: CGSize(width: Self.size.width, height: 64))
      received
      keyboard
        .offset(x: 6, y: 70)
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .background(Color(nsColor: .windowBackgroundColor))
    .clipped()
    .animation(reduceMotion ? nil : Style.Motion.settle.curve, value: detail)
    .accessibilityHidden(true)
  }

  // MARK: Mac 收到的

  /// 亮度 ± / 音量 ± 是刘海上那一条，别的键在屏幕下沿一个胶囊
  private var received: some View {
    let level: (EdgeEffect, Double)? =
      switch pair.target {
      case 0xC_0000_006F: (.brightness, 0.6)
      case 0xC_0000_0070: (.brightness, 0.4)
      case 0xC_0000_00E9: (.volume, 0.6)
      case 0xC_0000_00EA: (.volume, 0.4)
      default: nil
      }
    return Group {
      if let level {
        DemoLevel(effect: level.0, level: level.1).scaleEffect(0.75)
      } else {
        Text(verbatim: HIDKey.title(pair.target))
          .font(.system(size: 8, weight: .semibold)).lineLimit(1)
          .foregroundStyle(.white)
          .padding(.horizontal, 9)
          .frame(height: 17)
          .background(.black.opacity(0.75), in: Capsule())
      }
    }
    .paneSpot(Spot.screen, also: [Spot.source])
    .frame(width: Self.size.width, height: 64)
    .offset(y: 4)
  }

  // MARK: 键盘

  /// 一个键：印的字、多宽（一格的几倍）、HID 用法编号（没有就不认）
  private struct Key {
    let label: String
    var width: CGFloat = 1
    var usage: UInt64? = nil
  }

  private static func k(_ label: String, _ usage: UInt64, _ width: CGFloat = 1) -> Key {
    Key(label: label, width: width, usage: 0x7_0000_0000 | usage)
  }

  /// MacBook 那样的排法（每排 15 格宽）
  private static let rows: [[Key]] = [
    [k("esc", 0x29, 1.5)] + (1...12).map { k("F\($0)", UInt64(0x39 + $0), 1.125) },
    [k("`", 0x35)] + zip("1234567890", 0x1E...0x27).map { k(String($0), UInt64($1)) }
      + [k("-", 0x2D), k("=", 0x2E), k("⌫", 0x2A, 1.5)],
    [k("⇥", 0x2B, 1.5)]
      + zip("QWERTYUIOP", [0x14, 0x1A, 0x08, 0x15, 0x17, 0x1C, 0x18, 0x0C, 0x12, 0x13]).map {
        k(String($0), UInt64($1))
      } + [k("[", 0x2F), k("]", 0x30), k("\\", 0x31)],
    [k("⇪", 0x39, 1.75)]
      + zip("ASDFGHJKL", [0x04, 0x16, 0x07, 0x09, 0x0A, 0x0B, 0x0D, 0x0E, 0x0F]).map {
        k(String($0), UInt64($1))
      } + [k(";", 0x33), k("'", 0x34), k("↩", 0x28, 1.75)],
    [k("⇧", 0xE1, 2.25)]
      + zip("ZXCVBNM", [0x1D, 0x1B, 0x06, 0x19, 0x05, 0x11, 0x10]).map {
        k(String($0), UInt64($1))
      } + [k(",", 0x36), k(".", 0x37), k("/", 0x38), k("⇧", 0xE5, 2.25)],
    [
      Key(label: "fn", usage: 0xFF_0000_0003), k("⌃", 0xE0), k("⌥", 0xE2), k("⌘", 0xE3, 1.25),
      k("", 0x2C, 5), k("⌘", 0xE7, 1.25), k("⌥", 0xE6), k("←", 0x50), k("↑↓", 0x52), k("→", 0x4F),
    ],
  ]

  private static let unit: CGFloat = 244 / 15
  private static let keyHeight: CGFloat = 15

  private var keyboard: some View {
    let dark = colorScheme == .dark
    return VStack(alignment: .leading, spacing: 2) {
      ForEach(Self.rows.indices, id: \.self) { row in
        HStack(spacing: 2) {
          ForEach(Self.rows[row].indices, id: \.self) { index in
            key(Self.rows[row][index], short: row == 0)
          }
        }
      }
    }
    .padding(3)
    .background(
      RoundedRectangle(cornerRadius: 6, style: .continuous).fill(
        dark ? Color(white: 0.22) : Color(white: 0.82))
    )
    .overlay(alignment: .topLeading) { bubble }
  }

  /// 源键填强调色；目标键在这把键盘上时描一圈虚线
  @ViewBuilder private func key(_ key: Key, short: Bool) -> some View {
    let source = key.usage == pair.source
    let target = key.usage == pair.target
    let width = Self.unit * key.width - 2
    let shape = RoundedRectangle(cornerRadius: 2.5, style: .continuous)
    let cap = Text(verbatim: key.label)
      .font(.system(size: key.label.count > 2 ? 4.5 : 6, weight: .medium))
      .lineLimit(1)
      .foregroundStyle(source ? Style.onBrand : .primary)
      .frame(width: width, height: short ? 10 : Self.keyHeight)
      .background(
        shape.fill(
          source ? AnyShapeStyle(Style.brand) : AnyShapeStyle(Color(nsColor: .controlColor))
        )
        .shadow(color: .black.opacity(0.2), radius: 0, y: 0.8)
      )
      .overlay {
        if target, !source {
          shape.strokeBorder(Style.brand, style: StrokeStyle(lineWidth: 1, dash: [2, 1.5]))
        }
      }
    if source {
      cap.paneSpot(Spot.source)
    } else {
      cap.paneDim(in: [Spot.screen])
    }
  }

  /// 源键上面的小气泡「→ 目标键」：源键不在这把键盘上（媒体键、小键盘）时摆在键盘左上角
  private var bubble: some View {
    let position = Self.position(of: pair.source) ?? CGPoint(x: 30, y: 0)
    return Text(verbatim: "→ \(HIDKey.title(pair.target))")
      .font(.system(size: 6.5, weight: .semibold)).lineLimit(1)
      .foregroundStyle(Style.onBrand)
      .padding(.horizontal, 4)
      .frame(height: 11)
      .background(Style.brand, in: Capsule())
      .fixedSize()
      .position(x: min(max(position.x, 30), 214), y: max(position.y - 12, 6))
  }

  /// 一个键在键盘里的中心（键盘的坐标）
  private static func position(of usage: UInt64) -> CGPoint? {
    var y: CGFloat = 3
    for (row, keys) in rows.enumerated() {
      let height = row == 0 ? 10 : keyHeight
      var x: CGFloat = 3
      for key in keys {
        let width = unit * key.width
        if key.usage == usage { return CGPoint(x: x + width / 2 - 1, y: y + height / 2) }
        x += width
      }
      y += height + 2
    }
    return nil
  }
}
