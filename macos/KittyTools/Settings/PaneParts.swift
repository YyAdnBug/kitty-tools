// 右边演示窗格（SettingsDemoPane.swift）几页画面共用的小件（2026-12-18 试点：剪贴板、启动器、通用）：一小块桌面（壁纸 + 菜单栏）、
// 一扇窗口的外框、App 的真图标（系统自带 App 的，只读）、文件类型的图标、截图里的风景、网页配图、键帽、关着时那一块的虚线框、
// 指针（StageCursor），和刘海上的一条提示（摆出来的岛 Island(showing:)：不建窗口、不读本机状态、不放声音）。
// 规矩同窗格：画真的、不画灰条；字是写实的假内容，走 String Catalog。

import SwiftUI
import UniformTypeIdentifiers

/// 一小块桌面：壁纸 + 顶上一条菜单栏（左边 Apple 标志和前台 App 的名字，右边 extras、Wi-Fi、电池、时间）
struct PaneDesk<Extras: View>: View {
  var size = SettingsPaneCard.picture
  /// 菜单栏右边、系统图标左边多摆的（Kitty Tools 的图标）
  @ViewBuilder var extras: Extras
  @Environment(\.colorScheme) private var colorScheme

  /// 菜单栏多高
  static var menuBar: CGFloat { 10 }

  var body: some View {
    let dark = colorScheme == .dark
    ZStack(alignment: .top) {
      LinearGradient(
        colors: AppearanceThumbnail.wallpaper(dark: dark), startPoint: .top, endPoint: .bottom)
      HStack(spacing: 5) {
        Image(systemName: "apple.logo").font(.system(size: 6.5))
        Text("访达").font(.system(size: 6.5, weight: .bold))
        Spacer(minLength: 0)
        extras
        Image(systemName: "wifi")
        Image(systemName: "battery.75percent")
        Text(verbatim: "10:24")
      }
      .font(.system(size: 6.5, weight: .medium))
      .foregroundStyle(dark ? .white.opacity(0.85) : .black.opacity(0.7))
      .padding(.horizontal, 7)
      .frame(height: Self.menuBar)
      .background(Color(white: dark ? 0 : 1, opacity: 0.35))
    }
    .frame(width: size.width, height: size.height)
  }
}

extension PaneDesk where Extras == EmptyView {
  init(size: CGSize = SettingsPaneCard.picture) { self.init(size: size) { EmptyView() } }
}

/// 一扇窗口：标题栏（红黄绿三个点、居中的标题）+ 内容；跟着外观换浅深
struct PaneWindow<Content: View>: View {
  var title: Text? = nil
  let size: CGSize
  /// 关窗那一下：红点按下去
  var closing = false
  @ViewBuilder var content: Content

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: 7, style: .continuous)
    VStack(spacing: 0) {
      HStack(spacing: 3) {
        Circle().fill(Color(nsColor: .systemRed).opacity(closing ? 0.55 : 0.85))
          .frame(width: 4.5, height: 4.5)
        Circle().fill(Color(nsColor: .systemYellow).opacity(0.85)).frame(width: 4.5, height: 4.5)
        Circle().fill(Color(nsColor: .systemGreen).opacity(0.85)).frame(width: 4.5, height: 4.5)
        Spacer(minLength: 0)
      }
      .padding(.horizontal, 5)
      .frame(maxWidth: .infinity, minHeight: 13, maxHeight: 13)
      .overlay {
        if let title {
          title.font(.system(size: 7, weight: .semibold))
            .foregroundStyle(Color(nsColor: .secondaryLabelColor))
            .lineLimit(1)
            .padding(.horizontal, 26)
        }
      }
      Hairline()
      content.frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
    }
    .frame(width: size.width, height: size.height)
    .background(Color(nsColor: .windowBackgroundColor), in: shape)
    .clipShape(shape)
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.25), radius: 7, y: 3)
  }
}

/// 一个 App 的图标（系统自带 App 的真图标，只读）；找不到时画一块色块 + 符号
struct PaneAppIcon: View {
  let bundle: String
  let symbol: String
  let color: Color

  var body: some View {
    if let image = AppIcons.icon(for: bundle) {
      Image(nsImage: image).resizable().interpolation(.high)
    } else {
      RoundedRectangle(cornerRadius: 3, style: .continuous).fill(color)
        .overlay(
          Image(systemName: symbol).font(.system(size: 7, weight: .semibold)).foregroundStyle(
            .white))
    }
  }
}

/// 一种文件的图标（访达里那种：PDF、文稿、脚本、文件夹；按类型取，不碰真的文件）
struct PaneFileIcon: View {
  let type: UTType

  var body: some View {
    Image(nsImage: NSWorkspace.shared.icon(for: type)).resizable().interpolation(.high)
  }
}

/// 关着的那一块会在哪：一圈虚线（指着它时才摆，让描圈有地方落）
struct PaneGhost: View {
  var radius: CGFloat = 5

  var body: some View {
    RoundedRectangle(cornerRadius: radius, style: .continuous)
      .strokeBorder(.secondary, style: StrokeStyle(lineWidth: 0.8, dash: [2.5, 2]))
  }
}

/// 刘海上的一条提示：一座摆出来的岛（不建窗口、不读本机状态）缩小了画，只露刘海那一截。content 是 nil 时只剩画出来的刘海
struct PaneNotice: View {
  let content: Island.Content?
  var scale: CGFloat = 0.55

  /// 刘海上那一条大概多大（描圈用：岛的画布比它大得多）
  static let notice = CGSize(width: 140, height: 30)

  private static let geometry = Island.Geometry.notch(width: Island.drawnNotchWidth, height: 24)

  var body: some View {
    let size = Self.geometry.windowSize
    let island = Island(
      showing: content, geometry: Self.geometry, drawnNotch: true, idleNotch: true)
    IslandView(island: island)
      // 换了一条：画面从头来（新的一座岛）
      .id(content.map { "\($0.title)|\($0.detail ?? "")|\($0.tone)" } ?? "")
      .frame(width: size.width, height: size.height)
      .scaleEffect(scale, anchor: .top)
      .frame(width: size.width * scale, height: 56, alignment: .top)
      .transition(.opacity)
  }
}

/// 一张截图里的风景：天、太阳、两道山（截图条、卡片里的图）
struct PanePhoto: View {
  var body: some View {
    GeometryReader { proxy in
      let size = proxy.size
      ZStack {
        LinearGradient(
          colors: [
            Color(red: 0.55, green: 0.76, blue: 0.98), Color(red: 0.98, green: 0.86, blue: 0.74),
          ],
          startPoint: .top, endPoint: .bottom)
        Circle().fill(Color(red: 1, green: 0.92, blue: 0.6))
          .frame(width: size.height * 0.32)
          .position(x: size.width * 0.72, y: size.height * 0.34)
        Ellipse().fill(Color(red: 0.42, green: 0.66, blue: 0.48))
          .frame(width: size.width * 1.1, height: size.height * 0.8)
          .position(x: size.width * 0.25, y: size.height * 1.05)
        Ellipse().fill(Color(red: 0.3, green: 0.55, blue: 0.4))
          .frame(width: size.width * 0.9, height: size.height * 0.6)
          .position(x: size.width * 0.85, y: size.height * 1.08)
      }
      .clipped()
    }
  }
}

/// 网页的配图：一座雪山（链接条、链接卡）
struct PaneWebHero: View {
  var body: some View {
    GeometryReader { proxy in
      let size = proxy.size
      ZStack {
        LinearGradient(
          colors: [
            Color(red: 0.2, green: 0.36, blue: 0.5), Color(red: 0.16, green: 0.42, blue: 0.36),
          ],
          startPoint: .top, endPoint: .bottom)
        Path { path in
          path.move(to: CGPoint(x: size.width * 0.05, y: size.height))
          path.addLine(to: CGPoint(x: size.width * 0.45, y: size.height * 0.25))
          path.addLine(to: CGPoint(x: size.width * 0.95, y: size.height))
          path.closeSubpath()
        }
        .fill(Color(red: 0.86, green: 0.9, blue: 0.94))
      }
      .clipped()
    }
  }
}

/// 窗格画面里的小键帽：主按钮强调色实心；按下去暗一点、沉一点
struct PaneKey: View {
  let text: String
  var primary = false
  var pressed = false

  var body: some View {
    Text(verbatim: text)
      .font(.system(size: 7, weight: .semibold, design: .rounded))
      .foregroundStyle(primary ? AnyShapeStyle(Style.onBrand) : AnyShapeStyle(.secondary))
      .padding(.horizontal, 3)
      .frame(minWidth: 12, minHeight: 11)
      .background(
        RoundedRectangle(cornerRadius: 3, style: .continuous)
          .fill(primary ? AnyShapeStyle(Style.brand) : AnyShapeStyle(Style.controlFill))
      )
      .overlay(
        RoundedRectangle(cornerRadius: 3, style: .continuous).fill(
          .black.opacity(pressed ? 0.25 : 0))
      )
      .offset(y: pressed ? 0.5 : 0)
  }
}

/// 画面上的指针（同行右缩略图里那个 ThumbnailCursor，大一点）
struct StageCursor: View {
  var body: some View {
    ThumbnailCursor().scaleEffect(1.6, anchor: .topLeading).frame(width: 10, height: 14)
  }
}
