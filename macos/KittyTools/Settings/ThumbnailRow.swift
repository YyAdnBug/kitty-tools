// 设置里「选项本身是图」的一行（2026-12-09 设置焕新 A5，拍板页 https://claude.ai/artifact/45ELLHvkYFYdjZkdW3a5xx）：
// 左边名字 + 一句随选项换的小字（现在选的是什么样），右边一排缩略图——和别的控件一样放在行的右边（同系统设置 › 外观、
// 通用 › 外观那排）。名字贴上沿、和缩略图的上边对齐；一行放不下（英文名字长）时整排换到下一行、仍靠右。
// 选中的样子同通用 › 外观：外面一圈强调色（隔 1.5 pt 缝、圆角同心），名字加粗；换选中只让描边淡入，不做别的动画。
// 缩略图照系统设置 › 通知那几张的画法：桌面渐变（同外观缩略图、悬停预览的小桌面）+ 白色圆角块，图里不写字。
// 各个设置的缩略图画在这个文件后半（ShotPlacementThumbnail …）。

import SwiftUI

struct ThumbnailRow<Value: Hashable, Thumbnail: View>: View {
  let title: LocalizedStringResource
  /// 名字下面那句：现在选的这一项是什么样，跟着选项换
  let caption: LocalizedStringResource
  var info: LocalizedStringResource? = nil
  let options: [Value]
  /// 缩略图下面的名字（已经本地化好的字）
  let name: (Value) -> String
  @Binding var selection: Value
  @ViewBuilder let thumbnail: (Value) -> Thumbnail

  /// 缩略图的大小（同一排一样大）
  static var size: CGSize { CGSize(width: 72, height: 46) }
  /// 四周给选中圈留的位置：描边 2.5 + 缝 1.5
  static var ring: CGFloat { 4 }

  var body: some View {
    ViewThatFits(in: .horizontal) {
      HStack(alignment: .top, spacing: 8) {
        label
        Spacer(minLength: 8)
        infoButton
        picker
      }
      VStack(alignment: .leading, spacing: 6) {
        label
        HStack(alignment: .top, spacing: 8) {
          Spacer(minLength: 0)
          infoButton
          picker
        }
      }
    }
  }

  private var label: some View {
    VStack(alignment: .leading, spacing: 2) {
      Text(plain: title)
      Text(plain: caption)
        .font(.subheadline)
        .foregroundStyle(.secondary)
        .contentTransition(.opacity)
        .animation(Style.Curve.fadeIn, value: selection)
    }
    // 名字的上沿对齐缩略图的上边（缩略图外面有一圈留给选中圈的位置）
    .padding(.top, Self.ring)
  }

  /// ⓘ 和别的行一样放在控件的左边（SettingRow），和缩略图上边对齐
  @ViewBuilder private var infoButton: some View {
    if let info { InfoButton(info, about: title).padding(.top, Self.ring) }
  }

  private var picker: some View {
    HStack(spacing: 6) {
      ForEach(options, id: \.self) { cell($0) }
    }
    // 选中圈往外露：最右一张缩略图自己的右边贴着别的行的控件右边线
    .padding(.trailing, -Self.ring)
    .accessibilityElement(children: .contain)
    .accessibilityLabel(Text(plain: title))
  }

  private func cell(_ value: Value) -> some View {
    let selected = selection == value
    let shape = RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
    return Button {
      selection = value
    } label: {
      VStack(spacing: 4) {
        thumbnail(value)
          .frame(width: Self.size.width, height: Self.size.height)
          .clipShape(shape)
          .overlay(shape.hairlineBorder())
          .padding(Self.ring)
          .overlay {
            if selected {
              RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
                .strokeBorder(Style.brand, lineWidth: 2.5)
                .transition(.opacity)
            }
          }
        Text(name(value))
          .font(.system(size: 12, weight: selected ? .semibold : .regular))
          .foregroundStyle(selected ? .primary : .secondary)
          .lineLimit(1)
          .fixedSize()
      }
      .contentShape(.rect)
    }
    .buttonStyle(ThumbnailButtonStyle())
    .animation(Style.Curve.fadeIn, value: selected)
    .accessibilityLabel(Text(name(value)))
    .accessibilityAddTraits(selected ? .isSelected : [])
  }
}

/// 按下时略暗一点（同系统设置里的缩略图），不缩放
private struct ThumbnailButtonStyle: ButtonStyle {
  func makeBody(configuration: Configuration) -> some View {
    configuration.label
      .opacity(configuration.isPressed ? 0.75 : 1)
      .animation(Style.Curve.hover, value: configuration.isPressed)
  }
}

// MARK: 缩略图的画法

/// 缩略图的底：一小块桌面（壁纸渐变 + 顶上一条菜单栏），内容摆在上面（坐标按 ThumbnailRow.size 72 × 46）
struct ThumbnailDesk<Content: View>: View {
  @Environment(\.colorScheme) private var colorScheme
  @ViewBuilder let content: Content

  var body: some View {
    ZStack(alignment: .topLeading) {
      LinearGradient(
        colors: AppearanceThumbnail.wallpaper(dark: colorScheme == .dark), startPoint: .top,
        endPoint: .bottom)
      Color(white: colorScheme == .dark ? 0 : 1, opacity: 0.35).frame(height: 4)
      content
    }
  }
}

/// 缩略图里的一块（一扇窗、一张卡片）：白色圆角、淡淡的影子；深色外观里略灰一点
struct ThumbnailBlock: View {
  var radius: CGFloat = 2
  @Environment(\.colorScheme) private var colorScheme

  var body: some View {
    RoundedRectangle(cornerRadius: radius, style: .continuous)
      .fill(Color(white: colorScheme == .dark ? 0.86 : 1))
      .shadow(color: .black.opacity(0.18), radius: 1, y: 0.5)
  }
}

/// 截完图放哪：角落留一张 / 挂到屏幕顶上的绳子上 / 只在右下角闪一下
struct ShotPlacementThumbnail: View {
  let placement: Prefs.ShotPlacement

  var body: some View {
    ThumbnailDesk {
      ThumbnailBlock().frame(width: 32, height: 21).offset(x: 8, y: 10)
      switch placement {
      case .corner:
        ThumbnailBlock(radius: 1.5).frame(width: 17, height: 11).offset(x: 49, y: 30)
      case .clothesline:
        Path { path in
          path.move(to: CGPoint(x: 36, y: 7))
          path.addQuadCurve(to: CGPoint(x: 70, y: 7), control: CGPoint(x: 53, y: 12))
        }
        .stroke(Color.white.opacity(0.95), lineWidth: 0.8)
        ThumbnailBlock(radius: 1).frame(width: 11, height: 8).rotationEffect(.degrees(-4))
          .offset(x: 42, y: 9)
        ThumbnailBlock(radius: 1).frame(width: 11, height: 8).rotationEffect(.degrees(3))
          .offset(x: 56, y: 9)
      case .none:
        // 闪一下就没了：只留一个虚线框
        RoundedRectangle(cornerRadius: 1.5, style: .continuous)
          .strokeBorder(
            Color.white.opacity(0.9), style: StrokeStyle(lineWidth: 0.8, dash: [2, 1.5])
          )
          .frame(width: 17, height: 11).offset(x: 49, y: 30)
      }
    }
  }
}
