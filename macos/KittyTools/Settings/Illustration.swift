// 设置里的探头猫插图（2026-12-09 设置焕新 A6）：和 App 图标是同一只，矢量资源由 macos/brand-icons.swift 出
// （KittyEmpty / KittyStretch / KittyPeek），只放三处——整个列表空着时、引导最后一屏、关于页；不往行里、权限、同步状态上放。
// 垫一块图标同款的粉色渐变圆底（12-09 先定了不垫底，在设置里看到后用户改口「还是带背景好看」）。空列表里正中一颗淡粉底粉字的
// 按钮（用户 12-09 嫌实心粉突兀、放左下角更难看），列表下面的「+ −」藏起来。

import SwiftUI

enum Illustration: String {
  /// 空空的：卡片上一圈虚线框（整个列表空着时）
  case empty = "KittyEmpty"
  /// 伸懒腰：眯眼 + 两颗闪光（引导最后一屏）
  case stretch = "KittyStretch"
  /// 探头：就是图标那一只（关于页）
  case peek = "KittyPeek"

  /// 取景框 888 × 888，正方形（brand-icons.swift 的 illustrationBox）
  static let aspect: CGFloat = 1

  /// 宽 width 的一张；装饰，读屏不读
  func image(width: CGFloat) -> some View {
    Image(rawValue)
      .resizable()
      .interpolation(.high)
      .frame(width: width, height: width / Self.aspect)
      .accessibilityHidden(true)
  }
}

/// 整个列表空着：猫 + 一句标题 + 一句小字 + 正中一颗淡粉按钮（action 可以是菜单）
struct EmptyIllustration<Action: View>: View {
  let title: LocalizedStringResource
  let detail: LocalizedStringResource
  @ViewBuilder let action: Action

  var body: some View {
    VStack(spacing: 6) {
      Illustration.empty.image(width: 104)
        .padding(.bottom, 4)
      Text(plain: title).font(.system(size: 14, weight: .semibold))
      Text(plain: detail)
        .font(.system(size: 12))
        .foregroundStyle(.secondary)
        .multilineTextAlignment(.center)
        .fixedSize(horizontal: false, vertical: true)
      action
        .buttonStyle(TintButtonStyle())
        .padding(.top, 6)
    }
    .frame(maxWidth: .infinity)
    .padding(.vertical, 14)
  }
}

/// 淡粉底、粉字的按钮（强调色 14% 的底 + brandInk 字）：比实心的主按钮轻，空列表里那一颗用
struct TintButtonStyle: ButtonStyle {
  @Environment(\.isEnabled) private var isEnabled

  func makeBody(configuration: Configuration) -> some View {
    configuration.label
      .font(.system(size: 13, weight: .medium))
      .foregroundStyle(Style.brandInk)
      .padding(.horizontal, 14)
      .frame(minHeight: 26)
      .background(
        Style.brand.opacity(configuration.isPressed ? 0.24 : 0.14),
        in: RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
      )
      .contentShape(.rect)
      .opacity(isEnabled ? 1 : Style.disabledOpacity)
  }
}
