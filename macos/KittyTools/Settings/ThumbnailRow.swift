// 设置里「选项本身是图」的一行（2026-12-09 设置焕新 A5，拍板页 https://claude.ai/artifact/45ELLHvkYFYdjZkdW3a5xx）：
// 左边名字 + 一句随选项换的小字（现在选的是什么样），右边一排缩略图——和别的控件一样放在行的右边（同系统设置 › 外观、
// 通用 › 外观那排）。名字贴上沿、和缩略图的上边对齐；一行放不下（英文名字长）时整排换到下一行、仍靠右。
// 选中的样子同通用 › 外观：外面一圈强调色（隔 1.5 pt 缝、圆角同心），名字加粗；换选中只让描边淡入，不做别的动画。
// 2026-12-16「设置的演示」D3：每页 / 子页最要紧的一个主样式用 layout: .largeCards（整行铺开的大卡），其余多选一照旧小缩略图。
// 缩略图照系统设置 › 通知那几张的画法：桌面渐变（同外观缩略图、悬停预览的小桌面）+ 白色圆角块，图里不写字。
// 各个设置的缩略图画在这个文件后半（ShotPlacementThumbnail …）。

import SwiftUI

struct ThumbnailRow<Value: Hashable, Thumbnail: View>: View {
  /// 小缩略图放在行右边（默认）；大卡整行铺开（每页 / 子页最多一个主样式，D3）
  enum Layout { case compact, largeCards }

  let title: LocalizedStringResource
  /// 名字下面那句：现在选的这一项是什么样，跟着选项换
  let caption: LocalizedStringResource
  var info: LocalizedStringResource? = nil
  /// 名字后面挂「新」（WhatsNew，同 SettingRow 的 isNew；第 3 批截图翻译那一行改成缩略图时加）
  var isNew = false
  var layout: Layout = .compact
  let options: [Value]
  /// 缩略图下面的名字（已经本地化好的字）
  let name: (Value) -> String
  @Binding var selection: Value
  @ViewBuilder let thumbnail: (Value) -> Thumbnail
  @Environment(\.isEnabled) private var isEnabled
  @Environment(\.gateDimmed) private var gateDimmed

  /// 缩略图的大小（同一排一样大）
  static var size: CGSize { ThumbnailMetrics.size }
  /// 四周给选中圈留的位置：描边 2.5 + 缝 1.5
  static var ring: CGFloat { 4 }

  /// 禁用时整行（名字、小字、缩略图、选中圈）自己变淡：缩略图是自画样式的按钮，分组表单里 .disabled 不替它变淡；
  /// 外面 gated(by:) 已经整块淡过时不再淡一遍
  var body: some View {
    rows.opacity(isEnabled || gateDimmed ? 1 : Style.disabledOpacity)
  }

  @ViewBuilder private var rows: some View {
    switch layout {
    case .compact:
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
    case .largeCards:
      VStack(alignment: .leading, spacing: 8) {
        HStack(alignment: .top, spacing: 8) {
          labelText
          Spacer(minLength: 8)
          if let info { InfoButton(info, about: title) }
        }
        HStack(spacing: 10) {
          ForEach(options, id: \.self) { largeCell($0) }
        }
        // 左右选中圈往外露：首尾两张卡片的缩略图边线贴着行的左右边线
        .padding(.horizontal, -Self.ring)
        .accessibilityElement(children: .contain)
        .accessibilityLabel(Text(plain: title))
      }
    }
  }

  private var labelText: some View {
    VStack(alignment: .leading, spacing: 2) {
      HStack(spacing: 6) {
        Text(plain: title)
        if isNew { NewTag() }
      }
      Text(plain: caption)
        .font(.subheadline)
        .foregroundStyle(.secondary)
        .contentTransition(.opacity)
        .animation(Style.Curve.fadeIn, value: selection)
    }
  }

  private var label: some View {
    labelText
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

  /// 整行大卡的一格（D3）：等宽铺满、高 largeHeight，同心选中圈与小缩略图同一套
  private func largeCell(_ value: Value) -> some View {
    let selected = selection == value
    let shape = RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
    return Button {
      selection = value
    } label: {
      VStack(spacing: 5) {
        thumbnail(value)
          .frame(maxWidth: .infinity)
          .frame(height: ThumbnailMetrics.largeHeight)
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
          .minimumScaleFactor(0.85)
      }
      .frame(maxWidth: .infinity)
      .contentShape(.rect)
    }
    .buttonStyle(ThumbnailButtonStyle())
    .animation(Style.Curve.fadeIn, value: selected)
    .accessibilityLabel(Text(name(value)))
    .accessibilityAddTraits(selected ? .isSelected : [])
  }
}

extension EnvironmentValues {
  /// 外面已经整块乘过 Style.disabledOpacity（功能关着的 gated(by:)）：里面禁用的 ThumbnailRow 不再自己淡一遍
  @Entry var gateDimmed = false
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

/// 缩略图的大小（各个设置的缩略图都按它画）
enum ThumbnailMetrics {
  static let size = CGSize(width: 72, height: 46)
  /// 整行大卡（D3）的画面高度（不含四周选中圈与下方选项名）
  static let largeHeight: CGFloat = 74
}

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

/// 整行大卡（D3）的底：壁纸渐变 + 6 pt 菜单栏，内容居中铺开（不依赖 72 × 46 的写死坐标）
struct LargeCardDesk<Content: View>: View {
  @Environment(\.colorScheme) private var colorScheme
  @ViewBuilder let content: Content

  var body: some View {
    ZStack(alignment: .top) {
      LinearGradient(
        colors: AppearanceThumbnail.wallpaper(dark: colorScheme == .dark), startPoint: .top,
        endPoint: .bottom)
      Color(white: colorScheme == .dark ? 0 : 1, opacity: 0.35).frame(height: 6)
      content
        .padding(.top, 6)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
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

/// 缩略图里的鼠标指针（黑底白边，6 × 9）
struct ThumbnailCursor: View {
  var body: some View {
    Path { path in
      path.addLines([
        CGPoint(x: 0, y: 0), CGPoint(x: 0, y: 8), CGPoint(x: 2.2, y: 6.2), CGPoint(x: 3.6, y: 9),
        CGPoint(x: 4.8, y: 8.4), CGPoint(x: 3.5, y: 5.7), CGPoint(x: 6, y: 5.6),
      ])
      path.closeSubpath()
    }
    .fill(.black)
    .overlay(
      Path { path in
        path.addLines([
          CGPoint(x: 0, y: 0), CGPoint(x: 0, y: 8), CGPoint(x: 2.2, y: 6.2), CGPoint(x: 3.6, y: 9),
          CGPoint(x: 4.8, y: 8.4), CGPoint(x: 3.5, y: 5.7), CGPoint(x: 6, y: 5.6),
        ])
        path.closeSubpath()
      }
      .stroke(.white, lineWidth: 0.6)
    )
    .frame(width: 6, height: 9)
  }
}

/// 缩略图里一圈虚线框：原来在哪、闪一下就没的那一张
struct ThumbnailGhost: View {
  var body: some View {
    RoundedRectangle(cornerRadius: 1.5, style: .continuous)
      .strokeBorder(Color.white.opacity(0.9), style: StrokeStyle(lineWidth: 0.8, dash: [2, 1.5]))
  }
}

/// 菜单栏图标的样子（设置 › 通用 › 菜单栏「图标样式」）：放大的菜单栏右端，图标 1:1 摆在两个示意的图标前面
struct StatusIconThumbnail: View {
  let style: StatusItem.IconStyle
  @Environment(\.colorScheme) private var colorScheme

  var body: some View {
    let dark = colorScheme == .dark
    ZStack(alignment: .top) {
      LinearGradient(
        colors: AppearanceThumbnail.wallpaper(dark: dark), startPoint: .top, endPoint: .bottom)
      HStack(spacing: 7) {
        Image(nsImage: style.image)
        ForEach(0..<2, id: \.self) { _ in
          RoundedRectangle(cornerRadius: 2, style: .continuous).frame(width: 11, height: 11)
            .opacity(0.55)
        }
      }
      .foregroundStyle(dark ? Color.white : Color.black)
      .frame(maxWidth: .infinity, alignment: .trailing)
      .padding(.trailing, 6)
      .frame(height: 22)
      .background(Color(white: dark ? 0 : 1, opacity: 0.45))
    }
  }
}

/// 左键点菜单栏图标（2026-12-19）：图标下面垂着主界面（一片色块格子）/ 菜单（几道字）
struct LeftClickThumbnail: View {
  let opensHome: Bool
  @AppStorage(Prefs.statusItemStyle) private var iconStyle = StatusItem.IconStyle.template
  @Environment(\.colorScheme) private var colorScheme

  private static let colors = [
    Style.Family.clipboard, Style.Family.command, Style.Family.translate, Style.Family.screenshot,
    Style.Family.keyboard, Style.Family.url, Style.Family.search, Style.Family.notes,
  ]

  var body: some View {
    let dark = colorScheme == .dark
    ZStack(alignment: .topLeading) {
      LinearGradient(
        colors: AppearanceThumbnail.wallpaper(dark: dark), startPoint: .top, endPoint: .bottom)
      Color(white: dark ? 0 : 1, opacity: 0.45).frame(height: 11)
      // 图标点开着：垫一块浅底
      Image(nsImage: iconStyle.image).resizable().scaledToFit().frame(width: 11, height: 8)
        .padding(.horizontal, 1.5)
        .padding(.vertical, 1)
        .background(
          RoundedRectangle(cornerRadius: 2, style: .continuous).fill(Color.primary.opacity(0.16))
        )
        .foregroundStyle(dark ? Color.white : Color.black)
        .offset(x: 44, y: 0.5)
      if opensHome {
        VStack(spacing: 2) {
          ForEach([0, 4], id: \.self) { start in
            HStack(spacing: 2) {
              ForEach(start..<start + 4, id: \.self) { index in
                RoundedRectangle(cornerRadius: 1, style: .continuous).fill(Self.colors[index])
                  .frame(width: 5, height: 5)
              }
            }
          }
        }
        .padding(3)
        .background(ThumbnailBlock(radius: 3))
        .offset(x: 32, y: 14)
      } else {
        VStack(alignment: .leading, spacing: 3.5) {
          ForEach([14.0, 10, 15, 9], id: \.self) { width in
            Capsule().fill(Color.black.opacity(0.28)).frame(width: width, height: 2)
          }
        }
        .padding(.horizontal, 4)
        .padding(.vertical, 4)
        .frame(width: 24, alignment: .leading)
        .background(ThumbnailBlock(radius: 3))
        .offset(x: 39, y: 14)
      }
    }
  }
}

/// 剪贴板 / 启动器的面板、翻译浮窗出现在哪（三处同一组选项，偏好值 top / mouse / last）
struct PanelPositionRow: View {
  let title: LocalizedStringResource
  let info: LocalizedStringResource
  @Binding var position: String

  var body: some View {
    ThumbnailRow(
      title: title, caption: Self.caption(position), info: info, options: ["top", "mouse", "last"],
      name: Self.name, selection: $position
    ) { PanelPositionThumbnail(position: $0) }
  }

  static func name(_ position: String) -> String {
    switch position {
    case "mouse": return String(localized: "跟随鼠标")
    case "last": return String(localized: "上次位置")
    default: return String(localized: "屏幕上方")
    }
  }

  static func caption(_ position: String) -> LocalizedStringResource {
    switch position {
    case "mouse": return "出现在指针旁边"
    case "last": return "拖到哪，下次还在哪"
    default: return "每次都在屏幕上方正中"
    }
  }
}

/// 剪贴板面板的样子（issue #88，偏好值 list / cards）：贴在屏幕上方的列表 / 屏幕底部一排卡片
struct PanelStyleRow: View {
  let title: LocalizedStringResource
  @Binding var style: String

  var body: some View {
    ThumbnailRow(
      title: title, caption: style == "cards" ? "屏幕底部一排卡片" : "屏幕上方的列表",
      info: "卡片样式固定在屏幕底部、横跨整块屏幕，「面板位置」「面板大小」只管列表。",
      options: ["list", "cards"], name: Self.name, selection: $style
    ) { PanelStyleThumbnail(style: $0) }
  }

  static func name(_ style: String) -> String {
    style == "cards" ? String(localized: "卡片") : String(localized: "列表")
  }
}

/// 列表：屏幕上方一块，里面几道横线 / 卡片：贴着底边一排小卡，各带一条色带
struct PanelStyleThumbnail: View {
  let style: String

  var body: some View {
    ThumbnailDesk {
      if style == "cards" {
        ThumbnailBlock(radius: 2.5).frame(width: 64, height: 17).offset(x: 4, y: 26)
        HStack(spacing: 2) {
          ForEach(Array(Self.bands.enumerated()), id: \.offset) { _, band in
            VStack(spacing: 0) {
              band.frame(height: 3)
              Color(white: 0.92)
            }
            .frame(width: 13, height: 11)
            .clipShape(RoundedRectangle(cornerRadius: 1, style: .continuous))
          }
        }
        .offset(x: 7, y: 29)
      } else {
        ThumbnailBlock().frame(width: 30, height: 22).offset(x: 21, y: 8)
        VStack(alignment: .leading, spacing: 3) {
          ForEach(0..<4, id: \.self) { index in
            Capsule().fill(Color(white: 0.75)).frame(width: index == 0 ? 20 : 16, height: 1.5)
          }
        }
        .offset(x: 25, y: 12)
      }
    }
  }

  /// 几张卡的色带（来源 App 的颜色，示意）
  private static let bands: [Color] = [.blue, .green, .orange, .purple]
}

/// 面板位置：屏幕上方正中 / 指针旁边 / 拖过去的地方（虚线是原来的位置）
struct PanelPositionThumbnail: View {
  let position: String

  var body: some View {
    ThumbnailDesk {
      switch position {
      case "mouse":
        ThumbnailBlock().frame(width: 26, height: 17).offset(x: 38, y: 21)
        ThumbnailCursor().offset(x: 33, y: 15)
      case "last":
        ThumbnailGhost().frame(width: 26, height: 17).offset(x: 23, y: 8)
        ThumbnailBlock().frame(width: 26, height: 17).offset(x: 8, y: 23)
      default:
        ThumbnailBlock().frame(width: 26, height: 17).offset(x: 23, y: 8)
      }
    }
  }
}

/// 录音来源：麦克风 / 电脑里放出来的声音 / 两者（白色圆片上的系统符号，不写字）
struct AudioSourceThumbnail: View {
  let source: AudioRecorder.Source

  var body: some View {
    ThumbnailDesk {
      HStack(spacing: 4) {
        if source != .system { badge("mic.fill") }
        if source != .microphone { badge("speaker.wave.2.fill") }
      }
      .frame(width: ThumbnailMetrics.size.width, height: 42)
      .offset(y: 4)
    }
  }

  private func badge(_ symbol: String) -> some View {
    Image(systemName: symbol)
      .font(.system(size: 9, weight: .semibold))
      .foregroundStyle(Color(white: 0.25))
      .frame(width: 20, height: 20)
      .background(Circle().fill(.white).shadow(color: .black.opacity(0.18), radius: 1, y: 0.5))
  }
}

/// 截图工具栏：贴着选区右边 / 在选区正下方
struct ToolbarAlignThumbnail: View {
  /// 偏好值 right / center
  let align: String

  var body: some View {
    ThumbnailDesk {
      Rectangle().fill(.white.opacity(0.25))
        .overlay(Rectangle().strokeBorder(.white, lineWidth: 0.8))
        .frame(width: 40, height: 22).offset(x: 14, y: 10)
      Capsule().fill(Color(white: 0.18)).frame(width: 22, height: 5)
        .offset(x: align == "center" ? 23 : 32, y: 36)
    }
  }
}

/// 框选时的放大镜：放大镜加色值 / 只有放大镜 / 都不显示（只剩十字）
struct LoupeThumbnail: View {
  let loupe: Prefs.Loupe

  var body: some View {
    ThumbnailDesk {
      ThumbnailBlock().frame(width: 30, height: 20).offset(x: 8, y: 12)
      // 十字
      Path { path in
        path.move(to: CGPoint(x: 30, y: 24))
        path.addLine(to: CGPoint(x: 38, y: 24))
        path.move(to: CGPoint(x: 34, y: 20))
        path.addLine(to: CGPoint(x: 34, y: 28))
      }
      .stroke(Color(white: 0.2), lineWidth: 0.8)
      if loupe != .off {
        Circle().fill(.white)
          .overlay(Circle().strokeBorder(Color(white: 0.2), lineWidth: 1))
          .overlay(Rectangle().fill(Style.brand).frame(width: 3, height: 3))
          .frame(width: 18, height: 18).offset(x: 42, y: 6)
      }
      if loupe == .full {
        Capsule().fill(Color(white: 0.18)).frame(width: 20, height: 5).offset(x: 41, y: 28)
      }
    }
  }
}

/// 便签那叠：贴在哪边 / 标签什么样 / 多大（几张小标签贴在屏幕边上，纸色是内容的颜色）
struct NoteDeckThumbnail: View {
  var edge = NoteDeckOptions.Edge.right
  var style = NoteDeckOptions.TabStyle.tabs
  var size = NoteDeckOptions.Size.standard

  /// 几张标签的纸色（柠檬、玫瑰、天蓝；便签大小的缩略图也用）
  static let papers: [Color] = [
    Color(red: 1, green: 0.86, blue: 0.42), Color(red: 1, green: 0.72, blue: 0.78),
    Color(red: 0.66, green: 0.83, blue: 1),
  ]

  var body: some View {
    let scale: CGFloat =
      switch size {
      case .small: 0.8
      case .standard: 1
      case .large: 1.25
      }
    let width = (style == .tabs ? 15 : 7) * scale
    let height = 6 * scale
    ThumbnailDesk {
      VStack(alignment: edge == .right ? .trailing : .leading, spacing: 3 * scale) {
        ForEach(Self.papers.indices, id: \.self) { index in
          RoundedRectangle(cornerRadius: 1.5, style: .continuous)
            .fill(Self.papers[index])
            .overlay(alignment: .leading) {
              if style == .tabs {
                Capsule().fill(.black.opacity(0.35)).frame(width: width * 0.5, height: 1.2)
                  .padding(.leading, 2.5)
              }
            }
            .frame(width: width, height: height)
            .shadow(color: .black.opacity(0.15), radius: 0.8, y: 0.4)
        }
      }
      .frame(
        width: ThumbnailMetrics.size.width,
        height: ThumbnailMetrics.size.height,
        alignment: edge == .right ? .trailing : .leading
      )
      .offset(y: 2)
    }
  }
}

/// 便签大小：屏幕边上一列小标签，旁边打开的那张便签小 / 中 / 大 / 特大（贴在哪边照「位置」）
struct NoteSizeThumbnail: View {
  let size: NoteDeckOptions.NoteSize
  var edge = NoteDeckOptions.Edge.right

  var body: some View {
    let note: CGSize =
      switch size {
      case .small: CGSize(width: 20, height: 15)
      case .medium: CGSize(width: 25, height: 19)
      case .large: CGSize(width: 31, height: 24)
      case .extraLarge: CGSize(width: 38, height: 30)
      }
    ThumbnailDesk {
      HStack(spacing: 2) {
        if edge == .right {
          Spacer(minLength: 0)
          paper(note)
          tabs
        } else {
          tabs
          paper(note)
          Spacer(minLength: 0)
        }
      }
      .padding(.horizontal, 2)
      .frame(width: ThumbnailMetrics.size.width, height: ThumbnailMetrics.size.height)
      .offset(y: 2)
    }
  }

  private var tabs: some View {
    VStack(spacing: 2) {
      ForEach(0..<3, id: \.self) { index in
        RoundedRectangle(cornerRadius: 1, style: .continuous)
          .fill(NoteDeckThumbnail.papers[index])
          .frame(width: 9, height: 4)
      }
    }
  }

  private func paper(_ note: CGSize) -> some View {
    VStack(alignment: .leading, spacing: 2) {
      Capsule().fill(.black.opacity(0.35)).frame(width: note.width * 0.5, height: 1.2)
      Capsule().fill(.black.opacity(0.18)).frame(width: note.width * 0.65, height: 1.2)
    }
    .padding(3)
    .frame(width: note.width, height: note.height, alignment: .topLeading)
    .background(
      NoteDeckThumbnail.papers[0], in: RoundedRectangle(cornerRadius: 2, style: .continuous)
    )
    .shadow(color: .black.opacity(0.18), radius: 1, y: 0.5)
  }
}
