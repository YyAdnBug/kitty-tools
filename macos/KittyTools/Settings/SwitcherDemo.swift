// 设置 › 程序坞预览 › 切换窗口 ›「外观与窗口」这一页的大卡、缩略图，和摆出来的切换器（2026-12-17「设置的演示」第 1 批，
// mac-whisker/settings.md「设置的演示」）。原来页头下面那块舞台 2026-12-18 换成右边的演示窗格（DockPreviewPane.swift），这里只留
// 行右的大卡和缩略图，和它们共用的切换器格子（SwitcherSketch；触控板手势「切换 App」的缩略图借它的几种颜色）；
// 不读真的窗口、不发键、不写偏好。

import SwiftUI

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

// MARK: 这一页的大卡和缩略图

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
