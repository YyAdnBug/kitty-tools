// 设置里「选项本身是图」的一行（2026-12-09 设置焕新 A5，拍板页 https://claude.ai/artifact/45ELLHvkYFYdjZkdW3a5xx）：
// 左边名字 + 一句随选项换的小字（现在选的是什么样），右边一排缩略图——和别的控件一样放在行的右边（同系统设置 › 外观、
// 通用 › 外观那排）。名字贴上沿、和缩略图的上边对齐；一行放不下（英文名字长）时整排换到下一行、仍靠右。
// 选中的样子同通用 › 外观：外面一圈强调色（隔 1.5 pt 缝、圆角同心），名字加粗；换选中只让描边淡入，不做别的动画。
// 2026-12-16「设置的演示」D3：每页 / 子页最要紧的一个主样式用 layout: .largeCards（整行铺开的大卡），其余多选一照旧小缩略图。
// 缩略图照系统设置 › 通知那几张的画法：桌面渐变（同外观缩略图、悬停预览的小桌面）+ 白色圆角块，图里不写字。
// 各个设置的缩略图画在这个文件后半（ShotPlacementThumbnail …）；状态屏、提醒的缩略图借缩小的告示（StatusNoticeSketch），
// 切换窗口那一页的几张借摆出来的切换器（SwitcherSketch）。

import SwiftUI

struct ThumbnailRow<Value: Hashable, Thumbnail: View>: View {
  /// 小缩略图放在行右边（默认）；大卡整行铺开（每页 / 子页最多一个主样式，D3）
  enum Layout { case compact, largeCards }

  let title: LocalizedStringResource
  /// 名字下面那句：图上看不出来的才写（贴哪边、大小、样子都是图说的），跟着选项换；没有就不占地方（2026-12-30）。
  /// 别在调用处写三元式：可选的参数只抽得到第一句，写成 static func 里的 if / switch
  var caption: LocalizedStringResource? = nil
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
    rows.revealsInfo().opacity(isEnabled || gateDimmed ? 1 : Style.disabledOpacity)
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
      if let caption {
        Text(plain: caption)
          .font(.subheadline)
          .foregroundStyle(.secondary)
          .contentTransition(.opacity)
          .animation(Style.Curve.fadeIn, value: selection)
      }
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
      title: title, info: info, options: ["top", "mouse", "last"],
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
}

/// 剪贴板面板的样子（issue #88，偏好值 list / cards）：贴在屏幕上方的列表 / 屏幕底部一排卡片
struct PanelStyleRow: View {
  let title: LocalizedStringResource
  @Binding var style: String

  var body: some View {
    ThumbnailRow(
      title: title,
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

// MARK: 从各页的演示文件挪来的（2026-12-21 设置删演示第 2 批）

/// 截图翻译：在浮窗里看（截图旁边一扇小浮窗）/ 盖回原图（截图上的字换成品牌色的译文）
struct TranslateOverlayThumbnail: View {
  let overlay: Bool

  var body: some View {
    ThumbnailDesk {
      if overlay {
        shot(width: 46, height: 28, covered: true).offset(x: 13, y: 11)
      } else {
        shot(width: 34, height: 24, covered: false).offset(x: 5, y: 13)
        VStack(spacing: 2) {
          ForEach(0..<2, id: \.self) { index in
            RoundedRectangle(cornerRadius: 1.5, style: .continuous)
              .fill(index == 0 ? Style.brand.opacity(0.35) : Color.primary.opacity(0.12))
              .frame(height: 9)
          }
        }
        .padding(2.5)
        .frame(width: 26, height: 28, alignment: .top)
        .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 3, style: .continuous))
        .offset(x: 42, y: 9)
      }
    }
  }

  /// 一块截图：三行字（盖回的是品牌色），外面一圈品牌粉的框
  private func shot(width: CGFloat, height: CGFloat, covered: Bool) -> some View {
    VStack(alignment: .leading, spacing: 4) {
      ForEach([0.75, 0.55, 0.68], id: \.self) { fraction in
        Capsule().fill(covered ? Style.brand.opacity(0.8) : Color.black.opacity(0.5))
          .frame(width: (width - 10) * fraction, height: 2)
      }
    }
    .padding(.leading, 5)
    .frame(width: width, height: height, alignment: .leading)
    .background(ThumbnailBlock(radius: 1.5))
    .overlay(Rectangle().strokeBorder(Style.brand, lineWidth: 0.8).padding(-2))
  }
}

/// 识字：拷贝全部文字（整段都选上）/ 在图上选字（只选中一句，指针拖着）
struct PicksTextThumbnail: View {
  let picks: Bool
  private static let widths: [CGFloat] = [30, 36, 22]

  var body: some View {
    ThumbnailDesk {
      ThumbnailBlock().frame(width: 46, height: 30).offset(x: 13, y: 10)
      VStack(alignment: .leading, spacing: 4) {
        ForEach(Self.widths.indices, id: \.self) { index in
          let lit = !picks || index == 1
          Capsule().fill(Color(white: 0.3)).frame(width: Self.widths[index], height: 2.5)
            .padding(.horizontal, 1.5)
            .padding(.vertical, 1)
            .background(
              RoundedRectangle(cornerRadius: 1, style: .continuous)
                .fill(Style.brand.opacity(lit ? 0.4 : 0)))
        }
      }
      .offset(x: 17, y: 14)
      if picks {
        ThumbnailCursor().offset(x: 54, y: 24)
      }
    }
  }
}

/// 窗口截图带阴影：截出来的图（虚线）比窗口大一圈、带阴影和透明边 / 和窗口一样大、直角裁下
struct WindowShadowThumbnail: View {
  let shadow: Bool

  var body: some View {
    ThumbnailDesk {
      ThumbnailBlock(radius: shadow ? 4 : 1)
        .shadow(color: .black.opacity(shadow ? 0.45 : 0), radius: 4, y: 2)
        .frame(width: 36, height: 22)
        .offset(x: 18, y: 13)
      RoundedRectangle(cornerRadius: 1.5, style: .continuous)
        .strokeBorder(
          Color.white.opacity(0.95), style: StrokeStyle(lineWidth: 0.8, dash: [2, 1.5])
        )
        .frame(width: shadow ? 52 : 38, height: shadow ? 36 : 24)
        .offset(x: shadow ? 10 : 17, y: shadow ? 7 : 12)
    }
  }
}

/// 刘海岛「显示在」：左边一台带刘海的笔记本、右边一台外接显示器，岛（一小块黑）挂在选的那块屏的正中；没选的那块淡一点
struct IslandDisplayThumbnail: View {
  /// 主显示器（外接的那台）
  let main: Bool

  var body: some View {
    ThumbnailDesk {
      // 笔记本：屏幕 + 底座，屏幕顶上一块刘海
      ThumbnailBlock(radius: 1.5).frame(width: 28, height: 18).offset(x: 6, y: 19)
        .opacity(main ? 0.6 : 1)
      Capsule().fill(Color(white: 0.55)).frame(width: 36, height: 2).offset(x: 2, y: 38)
      UnevenRoundedRectangle(
        bottomLeadingRadius: 1.2, bottomTrailingRadius: 1.2, style: .continuous
      )
      .fill(.black)
      .frame(width: main ? 5 : 15, height: main ? 2 : 3).offset(x: main ? 17.5 : 12.5, y: 19)
      // 外接显示器：屏幕 + 支架
      ThumbnailBlock(radius: 1.5).frame(width: 30, height: 20).offset(x: 38, y: 9)
        .opacity(main ? 1 : 0.6)
      Rectangle().fill(Color(white: 0.55)).frame(width: 2.5, height: 6).offset(x: 51.75, y: 29)
      Capsule().fill(Color(white: 0.55)).frame(width: 11, height: 1.5).offset(x: 47.5, y: 34.5)
      if main {
        UnevenRoundedRectangle(
          bottomLeadingRadius: 1.2, bottomTrailingRadius: 1.2, style: .continuous
        )
        .fill(.black)
        .frame(width: 15, height: 3).offset(x: 45.5, y: 9)
      }
    }
  }
}

/// 跳动条和进度条的颜色：岛上那张播放卡片（封面、两道字、右边几根跳动条、下面一条进度），颜色照选项
struct MediaColorThumbnail: View {
  let color: Island.MediaColor

  var body: some View {
    let tint: Color =
      switch color {
      case .artwork: Color(nsColor: .systemOrange)
      case .accent: Style.brand
      case .white: .white
      }
    ThumbnailDesk {
      VStack(alignment: .leading, spacing: 4) {
        HStack(spacing: 4) {
          RoundedRectangle(cornerRadius: 2, style: .continuous)
            .fill(
              LinearGradient(
                colors: [.pink, .orange], startPoint: .topLeading, endPoint: .bottomTrailing)
            )
            .frame(width: 12, height: 12)
          VStack(alignment: .leading, spacing: 2) {
            Capsule().fill(.white.opacity(0.85)).frame(width: 16, height: 2)
            Capsule().fill(.white.opacity(0.4)).frame(width: 11, height: 2)
          }
          Spacer(minLength: 0)
          HStack(alignment: .center, spacing: 1.5) {
            ForEach([5.0, 9, 6, 8], id: \.self) { height in
              Capsule().fill(tint).frame(width: 1.5, height: height)
            }
          }
        }
        Capsule().fill(.white.opacity(0.2)).frame(height: 2)
          .overlay(alignment: .leading) { Capsule().fill(tint).frame(width: 26, height: 2) }
      }
      .padding(.horizontal, 6)
      .frame(width: 58, height: 28)
      .background(
        UnevenRoundedRectangle(bottomLeadingRadius: 7, bottomTrailingRadius: 7, style: .continuous)
          .fill(.black)
      )
      .offset(x: 7, y: 4)
    }
  }
}

/// 歌词：不显示（刘海两边只有封面和跳动条）/ 在播放卡片里 / 一直垂在刘海下面；强调色的是正在唱的那一句
struct LyricsThumbnail: View {
  let place: Lyrics.Place

  var body: some View {
    ThumbnailDesk {
      VStack(alignment: .leading, spacing: 4) {
        HStack(spacing: 4) {
          RoundedRectangle(cornerRadius: place == .card ? 2 : 1, style: .continuous)
            .fill(
              LinearGradient(
                colors: [.pink, .orange], startPoint: .topLeading, endPoint: .bottomTrailing)
            )
            .frame(width: place == .card ? 10 : 5, height: place == .card ? 10 : 5)
          if place == .card {
            VStack(alignment: .leading, spacing: 2) {
              Capsule().fill(.white.opacity(0.85)).frame(width: 16, height: 2)
              Capsule().fill(.white.opacity(0.4)).frame(width: 11, height: 2)
            }
          }
          Spacer(minLength: 0)
          HStack(alignment: .center, spacing: 1) {
            ForEach([3.0, 5, 4], id: \.self) { height in
              Capsule().fill(.white.opacity(0.7)).frame(width: 1, height: height)
            }
          }
        }
        switch place {
        case .off: EmptyView()
        case .card:
          VStack(alignment: .leading, spacing: 2.5) {
            Capsule().fill(Style.brand).frame(width: 34, height: 2.5)
            Capsule().fill(.white.opacity(0.3)).frame(width: 26, height: 2)
          }
          Capsule().fill(.white.opacity(0.2)).frame(height: 1.5)
        case .always:
          Capsule().fill(Style.brand).frame(width: 26, height: 2.5).frame(maxWidth: .infinity)
        }
      }
      .padding(.horizontal, place == .card ? 6 : 4)
      .frame(width: place == .card ? 58 : 44, height: Self.height(place))
      .background(
        UnevenRoundedRectangle(
          bottomLeadingRadius: place == .off ? 3 : 6, bottomTrailingRadius: place == .off ? 3 : 6,
          style: .continuous
        )
        .fill(.black)
      )
      .offset(x: place == .card ? 7 : 14, y: 4)
    }
  }

  private static func height(_ place: Lyrics.Place) -> CGFloat {
    switch place {
    case .off: 9
    case .card: 35
    case .always: 18
    }
  }
}

/// 日程开始时：照常（刘海两边挂着倒数）/ 边框（四边亮一圈，岛上挂一张能加入会议的卡）/ 全屏（暗下来，正中一张卡）
struct EventAlertThumbnail: View {
  let alert: NextEvent.StartAlert

  var body: some View {
    ThumbnailDesk {
      switch alert {
      case .normal:
        wings.offset(x: 22, y: 4)
      case .glow:
        RoundedRectangle(cornerRadius: 2, style: .continuous)
          .strokeBorder(Style.brand.opacity(0.35), lineWidth: 4)
          .frame(width: 72, height: 46)
        RoundedRectangle(cornerRadius: 2, style: .continuous)
          .strokeBorder(Style.brand, lineWidth: 1.5)
          .frame(width: 72, height: 46)
        card(width: 32).offset(x: 20, y: 4)
      case .full:
        Color.black.opacity(0.72).frame(width: 72, height: 46)
        card(width: 34).offset(x: 19, y: 13)
      }
    }
  }

  /// 刘海两边：左边日历的小色点、右边一道读数
  private var wings: some View {
    HStack(spacing: 0) {
      Circle().fill(Style.brand).frame(width: 3, height: 3).frame(width: 7)
      Spacer(minLength: 0)
      Capsule().fill(.white.opacity(0.85)).frame(width: 5, height: 1.5).frame(width: 7)
    }
    .frame(width: 28, height: 5)
    .background(
      UnevenRoundedRectangle(bottomLeadingRadius: 2, bottomTrailingRadius: 2, style: .continuous)
        .fill(.black))
  }

  /// 一张能加入会议的卡：两道字 + 强调色的「加入」按钮
  private func card(width: CGFloat) -> some View {
    VStack(alignment: .leading, spacing: 2.5) {
      Capsule().fill(.white.opacity(0.85)).frame(width: width * 0.55, height: 2)
      Capsule().fill(.white.opacity(0.4)).frame(width: width * 0.4, height: 2)
      Capsule().fill(Style.brand).frame(width: width * 0.45, height: 4)
    }
    .padding(4)
    .frame(width: width, alignment: .leading)
    .background(
      RoundedRectangle(cornerRadius: 3.5, style: .continuous).fill(Color(white: 0.08)))
  }
}

/// 切换 App 一排几个的缩略图：切换 App 的面板里一排摆几个图标（第二个选中）
struct EdgeSlotsThumbnail: View {
  let slots: Int

  var body: some View {
    let count = min(max(slots, 1), EdgeSlide.slotRange.upperBound)
    let spacing: CGFloat = count > 12 ? 1 : 2
    let icon = min(9, (58 - spacing * CGFloat(count - 1)) / CGFloat(count))
    ThumbnailDesk {
      HStack(spacing: spacing) {
        ForEach(0..<count, id: \.self) { index in
          RoundedRectangle(cornerRadius: icon * 0.25, style: .continuous)
            .fill(SwitcherSketch.colors[index % SwitcherSketch.colors.count])
            .frame(width: icon, height: icon)
            .overlay {
              if index == 1 {
                RoundedRectangle(cornerRadius: icon * 0.3, style: .continuous)
                  .strokeBorder(Color.white, lineWidth: 1).padding(-1.5)
              }
            }
        }
      }
      .padding(.horizontal, 4)
      .padding(.vertical, 4)
      .background(
        RoundedRectangle(cornerRadius: 4, style: .continuous).fill(Color.black.opacity(0.5))
      )
      .frame(width: ThumbnailMetrics.size.width, height: ThumbnailMetrics.size.height)
    }
    .frame(width: ThumbnailMetrics.size.width, height: ThumbnailMetrics.size.height)
    .clipShape(RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous))
    .accessibilityHidden(true)
  }
}

// MARK: 状态屏、提醒（缩小的告示、刘海上那张卡）

/// 缩略图里的一个表情：静止画面（没解好、没下好的画缩略图），不去下载；自己挑的系统表情画那个字；空的、熄屏样式画家族色块
struct EmojiSketch: View {
  let id: String
  var size: CGFloat
  /// 没表情时画不画家族色块（列表里的那一格）；false 时空着
  var plain = false
  /// 家族色块里的符号和颜色（提醒用闹钟）
  var plainSymbol = StatusPreset.plainSymbol
  var plainColor = Style.Family.statusScreen

  var body: some View {
    let symbol = StatusEmoji.canonical(id)
    if StatusEmoji.isCustom(symbol) {
      Text(symbol).font(.system(size: size * 0.82)).frame(width: size, height: size)
    } else if !symbol.isEmpty,
      let still = StatusEmoji.still(symbol) ?? StatusEmoji.thumbnail(symbol)
    {
      Image(decorative: still, scale: 1)
        .resizable()
        .interpolation(.high)
        .frame(width: size, height: size)
    } else if plain || !symbol.isEmpty {
      KindTile(symbol: plainSymbol, color: plainColor, size: size)
    } else {
      Color.clear.frame(width: size, height: size)
    }
  }
}

/// 缩小的状态屏：照四种样式画——熄屏纯黑；告示黑底、正中表情 + 两条字（+ 一条时间）；透出压暗（后面的桌面由调用的地方垫）；
/// 不遮屏只在菜单栏下面一颗胶囊。图里不写字（标题、说明、时间是几条横线）；大小跟着给的地方走（状态屏的样式卡、提醒的大卡）
struct StatusNoticeSketch: View {
  var look: StatusPreset.Look = .sign
  var symbol = "alarm-clock"
  var hasDetail = true
  var showsTime = true

  var body: some View {
    GeometryReader { proxy in
      let size = proxy.size
      let unit = size.height / 100
      ZStack {
        switch look {
        case .blackout: Color.black
        case .sign: Color(white: 0.07)
        case .dim: Color.black.opacity(0.6)
        case .clear: Color.clear
        }
        if look == .sign || look == .dim {
          VStack(spacing: 5 * unit) {
            if !symbol.isEmpty {
              EmojiSketch(id: symbol, size: 30 * unit)
                // 颜色很深的表情（开会的两个人影）垫一团柔和的亮光，同告示上的
                .background {
                  if StatusEmoji.dim.contains(StatusEmoji.canonical(symbol)) {
                    Circle().fill(.white.opacity(0.35)).blur(radius: 8 * unit)
                  }
                }
            }
            line(width: size.width * 0.34, height: max(2, 6 * unit), opacity: 0.92)
            if hasDetail {
              line(width: size.width * 0.24, height: max(1.5, 3.5 * unit), opacity: 0.5)
            }
            if showsTime {
              Capsule().fill(.white.opacity(0.3))
                .frame(width: size.width * 0.14, height: max(1.5, 3 * unit))
                .padding(.top, 2 * unit)
            }
          }
        }
        if look == .clear {
          HStack(spacing: 4 * unit) {
            if !symbol.isEmpty { EmojiSketch(id: symbol, size: 10 * unit) }
            line(width: size.width * 0.16, height: max(1.5, 3.5 * unit), opacity: 0.9)
          }
          .padding(.horizontal, 6 * unit)
          .frame(height: 15 * unit)
          .background(.black.opacity(0.78), in: Capsule())
          .frame(maxHeight: .infinity, alignment: .top)
          .padding(.top, 12 * unit)
        }
      }
      .frame(width: size.width, height: size.height)
      .clipped()
    }
  }

  private func line(width: CGFloat, height: CGFloat, opacity: Double) -> some View {
    Capsule().fill(.white.opacity(opacity)).frame(width: width, height: height)
  }
}

/// 「样式」的大卡：熄屏 / 告示 / 透出 / 不遮屏，在一小块桌面上画那个样子
struct StatusLookThumbnail: View {
  let look: StatusPreset.Look
  var symbol = "alarm-clock"

  var body: some View {
    ThumbnailDesk {
      ZStack(alignment: .topLeading) {
        ThumbnailBlock(radius: 3).frame(width: 40, height: 24).offset(x: 8, y: 10)
        StatusNoticeSketch(look: look, symbol: symbol, hasDetail: true, showsTime: look.hasClock)
      }
    }
  }
}

/// 「电源」的小缩略图：照常（闲着屏幕熄了、电脑睡了：月亮）/ 不睡眠（屏幕熄了、电脑醒着：咖啡杯）/ 屏幕常亮（亮着：太阳）
struct StatusPowerThumbnail: View {
  let power: StatusPreset.Power

  var body: some View {
    ThumbnailDesk {
      ZStack {
        Color.black.opacity(power == .displayOn ? 0 : 0.82)
        Image(systemName: symbol)
          .font(.system(size: 15, weight: .semibold))
          .foregroundStyle(power == .displayOn ? Style.brand : .white.opacity(0.9))
          .padding(5)
          .background(
            Circle().fill(power == .displayOn ? .white.opacity(0.85) : .white.opacity(0.12)))
      }
    }
  }

  private var symbol: String {
    switch power {
    case .normal: "moon.zzz.fill"
    case .awake: "cup.and.saucer.fill"
    case .displayOn: "sun.max.fill"
    }
  }
}

/// 「提醒方式」的大卡：小桌面 + 那种提醒，整个按卡的宽缩小（坐标按 190 宽摆）
struct ReminderAlertThumbnail: View {
  let alert: Reminder.Alert
  let reminder: Reminder

  @Environment(\.colorScheme) private var colorScheme

  var body: some View {
    GeometryReader { proxy in
      let scale = proxy.size.width / 190
      // 一小块屏幕：壁纸、菜单栏、一扇摆着的窗口
      ZStack(alignment: .topLeading) {
        LinearGradient(
          colors: AppearanceThumbnail.wallpaper(dark: colorScheme == .dark), startPoint: .top,
          endPoint: .bottom)
        Color(white: colorScheme == .dark ? 0 : 1, opacity: 0.35).frame(height: 7)
        ThumbnailBlock(radius: 4).frame(width: 150, height: 58).offset(x: 16, y: 18)
        GeometryReader { _ in ReminderAlertSketch(alert: alert, reminder: reminder) }
      }
      .frame(width: 190, height: proxy.size.height / scale)
      .scaleEffect(scale, anchor: .topLeading)
    }
  }
}

/// 提醒到点的四种样子（在一块 190 宽的小桌面上按真的比例摆）：刘海上一张卡 / 四边一圈强调色的光 + 那张卡 / 整屏压暗、正中一块底板 /
/// 进入状态屏（缩小的告示，画自带的「马上回来」）。缩略图把它整个缩小
private struct ReminderAlertSketch: View {
  let alert: Reminder.Alert
  let reminder: Reminder

  var body: some View {
    ZStack(alignment: .top) {
      switch alert {
      case .light:
        ReminderNotchCard(reminder: reminder)
      case .glow:
        Rectangle()
          .strokeBorder(Style.brand, lineWidth: 7)
          .blur(radius: 5)
          .opacity(0.9)
        ReminderNotchCard(reminder: reminder)
      case .full:
        Color.black.opacity(0.55)
        ReminderFullCard(reminder: reminder)
          .frame(maxHeight: .infinity)
      case .status:
        let preset = StatusPreset.builtIn.first { $0.id == "back" } ?? StatusPreset.builtIn[0]
        StatusNoticeSketch(
          look: preset.style, symbol: preset.symbol, hasDetail: preset.detail != nil,
          showsTime: preset.showsClock)
      }
    }
    .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
  }
}

/// 全屏提醒那块底板：表情、标题、说明，一排「稍后」三颗 +「知道了」
private struct ReminderFullCard: View {
  let reminder: Reminder

  var body: some View {
    VStack(spacing: 5) {
      EmojiSketch(
        id: reminder.symbol, size: 16, plain: true, plainSymbol: SettingsPage.reminders.symbol,
        plainColor: Style.Family.reminders)
      Capsule().fill(.white.opacity(0.92)).frame(width: 40, height: 3.5)
      Capsule().fill(.white.opacity(0.45)).frame(width: 28, height: 2.5)
      HStack(spacing: 3) {
        ForEach(0..<3, id: \.self) { _ in
          Capsule().fill(.white.opacity(0.2)).frame(width: 13, height: 7)
        }
        Capsule().fill(.white.opacity(0.85)).frame(width: 18, height: 7)
      }
      .padding(.top, 1)
    }
    .padding(.horizontal, 9)
    .padding(.vertical, 6)
    .background(RoundedRectangle(cornerRadius: 8, style: .continuous).fill(Color(white: 0.15)))
  }
}

/// 刘海上的提醒卡：左边图标、两行字、右边「稍后」「知道了」两颗，贴着屏幕上沿（同真的刘海岛长开的样子）。图里不写字
private struct ReminderNotchCard: View {
  let reminder: Reminder

  var body: some View {
    let shape = UnevenRoundedRectangle(
      bottomLeadingRadius: 11, bottomTrailingRadius: 11, style: .continuous)
    ZStack {
      shape.fill(.black)
      HStack(spacing: 6) {
        EmojiSketch(
          id: reminder.symbol, size: 20, plain: true,
          plainSymbol: SettingsPage.reminders.symbol, plainColor: Style.Family.reminders)
        VStack(alignment: .leading, spacing: 4) {
          Capsule().fill(.white.opacity(0.92)).frame(width: 44, height: 3.5)
          if reminder.detail != nil {
            Capsule().fill(.white.opacity(0.45)).frame(width: 32, height: 2.5)
          }
        }
        Spacer(minLength: 0)
        HStack(spacing: 3) {
          Capsule().fill(.white.opacity(0.22)).frame(width: 20, height: 10)
          Capsule().fill(.white.opacity(0.85)).frame(width: 22, height: 10)
        }
      }
      .padding(.horizontal, 9)
      .padding(.top, 4)
    }
    .frame(width: 156, height: 38)
  }
}

// MARK: 切换窗口（设置 › 程序坞预览 › 切换窗口 ›「外观与窗口」；触控板手势「切换 App」那一排的颜色也借它）

/// 摆出来的切换器：三种样式、按大小缩放、选中那格中性高亮（同真的 Style.selectedFill）
struct SwitcherSketch: View {
  struct Cell: Identifiable, Hashable {
    enum Kind: Hashable { case normal, minimized }
    let id: Int
    let app: Int
    var kind = Kind.normal
  }

  let look: SwitcherOptions.Look
  var scale: CGFloat = 1
  let cells: [Cell]
  var selected: Int? = nil

  static let colors: [Color] = [
    Color(nsColor: .systemBlue), Color(nsColor: .systemGreen), Color(nsColor: .systemOrange),
    Color(nsColor: .systemPurple), Color(nsColor: .systemPink), Color(nsColor: .systemTeal),
  ]

  /// 摆出来的窗口：0 甲 1 乙 2 甲的第二扇 3 丙
  static let sample = [
    Cell(id: 0, app: 0), Cell(id: 1, app: 1), Cell(id: 2, app: 0), Cell(id: 3, app: 2),
  ]

  var body: some View {
    Group {
      switch look {
      case .thumbnails:
        HStack(spacing: 3 * scale) { ForEach(cells) { thumbnail($0) } }
      case .icons:
        HStack(spacing: 3 * scale) { ForEach(cells) { icon($0) } }
      case .titles:
        VStack(alignment: .leading, spacing: 1.5 * scale) { ForEach(cells) { titleRow($0) } }
      }
    }
    .padding(5 * scale)
    .background(
      RoundedRectangle(cornerRadius: 8 * scale, style: .continuous)
        .fill(.regularMaterial)
        .shadow(color: .black.opacity(0.22), radius: 4 * scale, y: 1.5 * scale)
    )
  }

  private func color(_ cell: Cell) -> Color { Self.colors[cell.app % Self.colors.count] }

  private func thumbnail(_ cell: Cell) -> some View {
    VStack(spacing: 2 * scale) {
      ThumbnailBlock(radius: 2 * scale)
        .overlay(alignment: .top) {
          color(cell).frame(height: 3.5 * scale)
            .clipShape(.rect(topLeadingRadius: 2 * scale, topTrailingRadius: 2 * scale))
        }
        .frame(width: 28 * scale, height: 18 * scale)
        .overlay(alignment: .bottomTrailing) { badge(cell) }
      HStack(spacing: 2 * scale) {
        RoundedRectangle(cornerRadius: 1.5 * scale).fill(color(cell))
          .frame(width: 6 * scale, height: 6 * scale)
        Capsule().fill(Color.primary.opacity(0.3)).frame(width: 15 * scale, height: 2 * scale)
      }
    }
    .padding(2.5 * scale)
    .modifier(SketchCellState(cell: cell, selected: selected, scale: scale))
  }

  private func icon(_ cell: Cell) -> some View {
    RoundedRectangle(cornerRadius: 4 * scale, style: .continuous)
      .fill(color(cell))
      .frame(width: 16 * scale, height: 16 * scale)
      .overlay(alignment: .bottomTrailing) { badge(cell) }
      .padding(2.5 * scale)
      .modifier(SketchCellState(cell: cell, selected: selected, scale: scale))
  }

  private func titleRow(_ cell: Cell) -> some View {
    HStack(spacing: 3 * scale) {
      RoundedRectangle(cornerRadius: 1.5 * scale).fill(color(cell))
        .frame(width: 7 * scale, height: 7 * scale)
      Capsule().fill(Color.primary.opacity(0.35)).frame(width: 58 * scale, height: 2.5 * scale)
      Spacer(minLength: 0)
      Capsule().fill(Color.primary.opacity(0.18)).frame(width: 18 * scale, height: 2 * scale)
    }
    .frame(width: 106 * scale)
    .padding(.horizontal, 3 * scale)
    .padding(.vertical, 2 * scale)
    .modifier(SketchCellState(cell: cell, selected: selected, scale: scale))
  }

  /// 已最小化的：右下角一个小灰点
  @ViewBuilder private func badge(_ cell: Cell) -> some View {
    if cell.kind == .minimized {
      Circle()
        .fill(Color(nsColor: .secondaryLabelColor))
        .overlay(Circle().strokeBorder(.white, lineWidth: 0.6 * scale))
        .frame(width: 5.5 * scale, height: 5.5 * scale)
        .offset(x: 2 * scale, y: 2 * scale)
    }
  }
}

/// 一格的选中高亮、最小化变淡
private struct SketchCellState: ViewModifier {
  let cell: SwitcherSketch.Cell
  let selected: Int?
  let scale: CGFloat

  func body(content: Content) -> some View {
    let shape = RoundedRectangle(cornerRadius: 4 * scale, style: .continuous)
    content
      .opacity(cell.kind == .minimized ? 0.5 : 1)
      .background(shape.fill(selected == cell.id ? Style.selectedFill : .clear))
  }
}

/// 样式的大卡：小桌面上一个摆出来的切换器
struct SwitcherLookCard: View {
  let look: SwitcherOptions.Look

  var body: some View {
    LargeCardDesk {
      SwitcherSketch(
        look: look, scale: look == .titles ? 0.62 : 0.78, cells: SwitcherSketch.sample, selected: 1)
    }
  }
}

/// 大小：小 / 中 / 大一档档变大；自动是中间那档外面一圈虚线
struct SwitcherSizeThumbnail: View {
  let size: SwitcherOptions.Size

  var body: some View {
    let scale: CGFloat =
      switch size {
      case .small: 0.3
      case .medium, .auto: 0.4
      case .large: 0.5
      }
    ThumbnailDesk {
      SwitcherSketch(
        look: .thumbnails, scale: scale, cells: Array(SwitcherSketch.sample.prefix(3)), selected: 1
      )
      .overlay {
        if size == .auto {
          RoundedRectangle(cornerRadius: 4, style: .continuous)
            .strokeBorder(.white, style: StrokeStyle(lineWidth: 0.8, dash: [2, 1.5]))
            .padding(-3)
        }
      }
      .frame(width: ThumbnailMetrics.size.width, height: ThumbnailMetrics.size.height)
    }
  }
}

/// 显示在：两块屏（左边有菜单栏是主屏幕），切换器出在哪一块；鼠标的那张右边画指针，前台窗口的那张描一扇窗
struct SwitcherScreenThumbnail: View {
  let screen: SwitcherOptions.Screen
  @Environment(\.colorScheme) private var colorScheme

  var body: some View {
    HStack(spacing: 2) {
      ForEach(0..<2, id: \.self) { index in
        ZStack {
          LinearGradient(
            colors: AppearanceThumbnail.wallpaper(dark: colorScheme == .dark), startPoint: .top,
            endPoint: .bottom)
          // 只有主屏幕（左边）有菜单栏
          if index == 0 {
            Color(white: colorScheme == .dark ? 0 : 1, opacity: 0.35).frame(height: 4)
              .frame(maxHeight: .infinity, alignment: .top)
          }
          if index == 1, screen == .front {
            ThumbnailBlock(radius: 1.5).frame(width: 22, height: 15)
              .overlay(RoundedRectangle(cornerRadius: 1.5).strokeBorder(Style.brand, lineWidth: 1))
              .offset(y: -6)
          }
          if (index == 1) == (screen != .main) {
            RoundedRectangle(cornerRadius: 2, style: .continuous).fill(.regularMaterial)
              .frame(width: 22, height: 9)
              .shadow(color: .black.opacity(0.2), radius: 1)
              .offset(y: 6)
          }
          if index == 1, screen == .mouse {
            Image(systemName: "cursorarrow").font(.system(size: 7)).foregroundStyle(.black)
              .offset(x: 10, y: 14)
          }
        }
        .frame(width: (ThumbnailMetrics.size.width - 2) / 2, height: ThumbnailMetrics.size.height)
        .clipped()
      }
    }
  }
}

/// 松开修饰键后：切过去（选中那扇描一圈到最前面）/ 保持开着（切换器还在）
struct SwitcherReleaseThumbnail: View {
  let release: SwitcherOptions.Release

  var body: some View {
    ThumbnailDesk {
      ThumbnailBlock(radius: 2).frame(width: 30, height: 20).offset(x: 8, y: 9)
      ThumbnailBlock(radius: 2).frame(width: 30, height: 20)
        .overlay(
          RoundedRectangle(cornerRadius: 2).strokeBorder(Style.brand, lineWidth: 1.2)
            .opacity(release == .focus ? 1 : 0)
        )
        .offset(x: 32, y: 15)
      if release == .stay {
        SwitcherSketch(
          look: .thumbnails, scale: 0.36, cells: Array(SwitcherSketch.sample.prefix(3)), selected: 1
        )
        .frame(width: ThumbnailMetrics.size.width, height: ThumbnailMetrics.size.height)
        .offset(y: 4)
      }
    }
  }
}

/// 最小化和隐藏的：一排格子，淡的那格在中间 / 在最后 / 没有
struct SwitcherTuckedThumbnail: View {
  let tucked: SwitcherOptions.Tucked

  var body: some View {
    let cells: [SwitcherSketch.Cell] =
      switch tucked {
      case .show:
        [.init(id: 0, app: 0), .init(id: 4, app: 1, kind: .minimized), .init(id: 1, app: 2)]
      case .last:
        [.init(id: 0, app: 0), .init(id: 1, app: 2), .init(id: 4, app: 1, kind: .minimized)]
      case .hide: [.init(id: 0, app: 0), .init(id: 1, app: 2)]
      }
    ThumbnailDesk {
      SwitcherSketch(look: .thumbnails, scale: 0.42, cells: cells, selected: 0)
        .frame(width: ThumbnailMetrics.size.width, height: ThumbnailMetrics.size.height)
    }
  }
}
