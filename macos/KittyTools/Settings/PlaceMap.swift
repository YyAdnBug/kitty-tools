// 设置里「选哪条边、哪个角」直接在图上选（2026-12-30 用图代替说明文字）：画一块触控板 / 屏幕，四条边各挨着一个弹出菜单，
// 设了的那条边亮起来、画上做什么和哪头是加（EdgeMap：触控板手势「边缘滑动」、平滑滚动「屏幕边上的滚轮」）；四个角点得到
// （CornerMap：启动台的屏幕角，再点一下关掉；触控板手势的「角落」，下面只列点中的那个角）。静态的图，不跟指针、不循环
// （mac-whisker/settings.md「设置里不做演示」）。

import SwiftUI

/// 四条边各一个弹出菜单，围着一块触控板 / 屏幕。菜单还是系统的，键盘、旁白照旧；图只是给眼睛看的
struct EdgeMap: View {
  enum Surface { case trackpad, screen }

  let surface: Surface
  let effects: [EdgeEffect]
  let selection: (FingerGesture.Edge) -> Binding<EdgeEffect>
  /// 读屏的提示：这一条边怎么用
  let hint: (FingerGesture.Edge) -> String

  /// 图的大小（触控板约 8 : 5）
  static let size = CGSize(width: 184, height: 114)
  @Environment(\.isEnabled) private var isEnabled
  @Environment(\.gateDimmed) private var gateDimmed

  var body: some View {
    VStack(spacing: 6) {
      menu(.top)
      HStack(spacing: 8) {
        // 左右两列一样宽：图才在正中
        menu(.left).frame(maxWidth: .infinity, alignment: .trailing)
        picture
        menu(.right).frame(maxWidth: .infinity, alignment: .leading)
      }
      menu(.bottom)
    }
    .frame(maxWidth: .infinity)
    .padding(.vertical, 4)
  }

  private func menu(_ edge: FingerGesture.Edge) -> some View {
    Picker(selection: selection(edge)) {
      ForEach(effects, id: \.self) { Text(plain: $0.title).tag($0) }
    } label: {
      Text(plain: edge.title)
    }
    .labelsHidden()
    .fixedSize()
    .accessibilityHint(Text(hint(edge)))
  }

  private var picture: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    return ZStack {
      MapSurface(surface: surface)
      ForEach(FingerGesture.Edge.allCases, id: \.self) { edge in
        strip(edge).frame(maxWidth: .infinity, maxHeight: .infinity, alignment: edge.alignment)
      }
      .padding(5)
    }
    .frame(width: Self.size.width, height: Self.size.height)
    .clipShape(shape)
    .overlay(shape.hairlineBorder())
    .opacity(isEnabled || gateDimmed ? 1 : Style.disabledOpacity)
    .accessibilityHidden(true)
  }

  /// 一条边：关着是一道淡的，设了是强调色的一条，中间画做什么，两头画哪头加、哪头减
  private func strip(_ edge: FingerGesture.Edge) -> some View {
    let effect = selection(edge).wrappedValue
    let on = effect != .off
    let marks = on ? effect.marks : nil
    return Capsule()
      .fill(on ? Style.brand : surface.off)
      .frame(
        width: edge.isVertical ? (on ? 18 : 5) : 104, height: edge.isVertical ? 72 : (on ? 18 : 5)
      )
      .overlay {
        if let marks {
          let layout =
            edge.isVertical
            ? AnyLayout(VStackLayout(spacing: 0)) : AnyLayout(HStackLayout(spacing: 0))
          layout {
            Image(systemName: edge.isVertical ? marks.more : marks.less)
            Spacer(minLength: 0)
            Image(systemName: marks.symbol).font(.system(size: 10, weight: .semibold))
            Spacer(minLength: 0)
            Image(systemName: edge.isVertical ? marks.less : marks.more)
          }
          .font(.system(size: 7, weight: .bold))
          .foregroundStyle(Style.onBrand)
          .padding(edge.isVertical ? .vertical : .horizontal, 6)
        }
      }
  }
}

extension EdgeEffect {
  /// 图上画的：做什么、往上 / 往右那头、往下 / 往左那头
  fileprivate var marks: (symbol: String, more: String, less: String)? {
    switch self {
    case .off: nil
    case .brightness: ("sun.max.fill", "plus", "minus")
    case .volume: ("speaker.wave.2.fill", "plus", "minus")
    case .switchApps: ("square.on.square", "chevron.compact.right", "chevron.compact.left")
    case .seek: ("playpause.fill", "forward.fill", "backward.fill")
    }
  }
}

extension FingerGesture.Edge {
  fileprivate var isVertical: Bool { self == .left || self == .right }

  fileprivate var alignment: Alignment {
    switch self {
    case .left: .leading
    case .right: .trailing
    case .top: .top
    case .bottom: .bottom
    }
  }
}

/// 图的底：触控板是一块浅灰，屏幕是桌面渐变（同缩略图的底）
private struct MapSurface: View {
  let surface: EdgeMap.Surface
  @Environment(\.colorScheme) private var colorScheme

  var body: some View {
    switch surface {
    case .trackpad: Color.primary.opacity(0.05)
    case .screen:
      LinearGradient(
        colors: AppearanceThumbnail.wallpaper(dark: colorScheme == .dark), startPoint: .top,
        endPoint: .bottom)
    }
  }
}

extension EdgeMap.Surface {
  /// 没设的边、角
  fileprivate var off: Color {
    switch self {
    case .trackpad: .primary.opacity(0.12)
    case .screen: .white.opacity(0.4)
    }
  }
}

/// 一块触控板 / 屏幕，四个角各一个钮，点得到的是四分之一块：选中的是强调色，设了东西的（lit）淡一档
struct CornerMap: View {
  var surface = EdgeMap.Surface.screen
  var size = CGSize(width: 96, height: 60)
  let title: LocalizedStringResource
  let selected: FingerGesture.Corner?
  var lit: Set<FingerGesture.Corner> = []
  /// 选中的再点一下是关掉（调用方做，这里只换悬停的提示）
  var clears = false
  let pick: (FingerGesture.Corner) -> Void
  @Environment(\.isEnabled) private var isEnabled
  @Environment(\.gateDimmed) private var gateDimmed

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: radius, style: .continuous)
    ZStack {
      MapSurface(surface: surface).clipShape(shape).accessibilityHidden(true)
      ForEach(FingerGesture.Corner.allCases, id: \.self) { corner in
        button(corner)
          .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: corner.alignment)
      }
    }
    .frame(width: size.width, height: size.height)
    .overlay(shape.hairlineBorder())
    .opacity(isEnabled || gateDimmed ? 1 : Style.disabledOpacity)
    .accessibilityElement(children: .contain)
    .accessibilityLabel(Text(plain: title))
  }

  private var radius: CGFloat {
    size.height < EdgeMap.size.height ? Style.Radius.control : Style.Radius.card
  }

  private func button(_ corner: FingerGesture.Corner) -> some View {
    let isSelected = selected == corner
    let side: CGFloat = isSelected ? 20 : 14
    return Button {
      pick(corner)
    } label: {
      UnevenRoundedRectangle(
        cornerRadii: corner.radii(outer: radius, inner: side * 0.6), style: .continuous
      )
      .fill(fill(corner, isSelected: isSelected))
      .frame(width: side, height: side)
      .frame(width: size.width / 2, height: size.height / 2, alignment: corner.alignment)
      .contentShape(.rect)
    }
    .buttonStyle(.plain)
    .animation(Style.Curve.fadeIn, value: isSelected)
    .help(isSelected && clears ? String(localized: "再点一下关掉") : corner.title)
    .accessibilityLabel(Text(corner.title))
    .accessibilityAddTraits(isSelected ? .isSelected : [])
  }

  private func fill(_ corner: FingerGesture.Corner, isSelected: Bool) -> Color {
    if isSelected { return Style.brand }
    if lit.contains(corner) { return Style.brand.opacity(0.45) }
    return surface.off
  }
}

extension FingerGesture.Corner {
  /// 四个角的名字启动台的屏幕角已经有了（原始值一样）
  fileprivate var title: String { LaunchpadCornerOption(rawValue: rawValue)?.title ?? rawValue }

  fileprivate var alignment: Alignment {
    switch self {
    case .topLeft: .topLeading
    case .topRight: .topTrailing
    case .bottomLeft: .bottomLeading
    case .bottomRight: .bottomTrailing
    }
  }

  /// 外角贴着图的圆角，朝中间的那个角也是圆的
  fileprivate func radii(outer: CGFloat, inner: CGFloat) -> RectangleCornerRadii {
    switch self {
    case .topLeft: .init(topLeading: outer, bottomTrailing: inner)
    case .topRight: .init(bottomLeading: inner, topTrailing: outer)
    case .bottomLeft: .init(bottomLeading: outer, topTrailing: inner)
    case .bottomRight: .init(topLeading: inner, bottomTrailing: outer)
    }
  }
}
