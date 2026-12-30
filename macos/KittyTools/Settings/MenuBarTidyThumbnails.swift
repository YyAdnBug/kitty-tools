// 设置 › 菜单栏收纳里多选一的缩略图（2026-12-17「设置的演示」第 6 批，mac-whisker/settings.md「设置的演示」）：
// 新出现的图标（常显 / 收起 / 问我）、面板布局（紧凑横条 / 五列网格）、面板位置（小箭头下面 / 指针旁边 / 屏幕上方）、
// 「高级…」里的图标间距（标准 / 紧凑 / 更紧 / 最紧）。画法同 ThumbnailRow 后半那些：一小块桌面，顶上放大一截菜单栏右端
// （同「图标样式」那几张），图里不写字；强调色的那一个是这一项说的图标。

import SwiftUI

/// 放大的一截菜单栏：右端对齐，内容自己排
private struct TidyBand<Content: View>: View {
  var spacing: CGFloat = 3
  @ViewBuilder let content: Content
  @Environment(\.colorScheme) private var colorScheme

  var body: some View {
    let dark = colorScheme == .dark
    HStack(spacing: spacing) { content }
      .foregroundStyle(dark ? Color.white : Color.black)
      .frame(maxWidth: .infinity, alignment: .trailing)
      .padding(.trailing, 4)
      .frame(height: TidyThumb.band)
      .background(Color(white: dark ? 0 : 1, opacity: 0.45))
  }
}

/// 几张缩略图共用的小件
enum TidyThumb {
  /// 放大那截菜单栏多高
  static let band: CGFloat = 13

  /// 菜单栏上一个别人家的图标
  static func icon(_ opacity: Double = 0.55) -> some View {
    RoundedRectangle(cornerRadius: 1.5, style: .continuous).frame(width: 6, height: 6)
      .opacity(opacity)
  }

  /// 小箭头（收着 ‹）
  static var chevron: some View {
    Image(systemName: "chevron.left").font(.system(size: 6, weight: .bold))
  }

  /// 时钟那一截
  static var clock: some View {
    Capsule().frame(width: 10, height: 3).opacity(0.55)
  }

  /// 这一项说的那一个：强调色
  static var star: some View {
    Image(systemName: "sparkle").font(.system(size: 7, weight: .bold)).foregroundStyle(Style.brand)
  }

  /// 面板里的一格
  static func tile(_ size: CGFloat) -> some View {
    RoundedRectangle(cornerRadius: 1.2, style: .continuous)
      .fill(Color.black.opacity(0.35))
      .frame(width: size, height: size)
  }
}

/// 新出现的图标：常显 = 小箭头右边多一个；收起 = 缩在小箭头左边（淡、虚线圈）；问我 = 刘海岛上问一句，没答之前常显（15–26 先收着）
struct MenuBarNewAppsThumbnail: View {
  let choice: MenuBarSections.NewApps
  var legacy = false

  private var isHidden: Bool { choice == .hidden || choice == .ask && legacy }

  var body: some View {
    ThumbnailDesk {
      ThumbnailBlock().frame(width: 30, height: 18).offset(x: 8, y: 22)
      TidyBand {
        if isHidden {
          TidyThumb.star.opacity(0.35)
            .background(
              Circle().strokeBorder(
                Style.brand, style: StrokeStyle(lineWidth: 0.6, dash: [1.5, 1])
              )
              .frame(width: 10, height: 10))
        }
        TidyThumb.chevron
        if !isHidden { TidyThumb.star }
        TidyThumb.icon()
        TidyThumb.icon()
        TidyThumb.clock
      }
      if choice == .ask {
        HStack(spacing: 3) {
          Circle().fill(Style.brand).frame(width: 4, height: 4)
          Spacer(minLength: 0)
          Circle().fill(Color(nsColor: .systemGreen)).frame(width: 4, height: 4)
          Circle().fill(Color.white.opacity(0.6)).frame(width: 4, height: 4)
        }
        .padding(.horizontal, 4)
        .frame(width: 30, height: 8)
        .background(.black, in: Capsule())
        .offset(x: 21, y: TidyThumb.band + 2)
      }
    }
  }
}

/// 面板布局：紧凑横条 = 一条小格子；五列网格 = 两排大格子、下面带名字
struct MenuBarGridThumbnail: View {
  let grid: Bool

  var body: some View {
    ThumbnailDesk {
      TidyBand {
        TidyThumb.chevron
        TidyThumb.icon()
        TidyThumb.clock
      }
      Group {
        if grid {
          VStack(spacing: 2.5) {
            ForEach(0..<2, id: \.self) { _ in
              HStack(spacing: 2) {
                ForEach(0..<5, id: \.self) { _ in
                  VStack(spacing: 1) {
                    TidyThumb.tile(5)
                    Capsule().fill(Color.black.opacity(0.25)).frame(width: 5, height: 1)
                  }
                }
              }
            }
          }
          .padding(3)
        } else {
          HStack(spacing: 2) {
            ForEach(0..<6, id: \.self) { _ in TidyThumb.tile(4) }
          }
          .padding(2.5)
        }
      }
      .background(ThumbnailBlock(radius: 2))
      .offset(x: grid ? 24 : 28, y: TidyThumb.band + 2)
    }
  }
}

/// 面板位置：小箭头下面 / 指针旁边 / 屏幕上方正中（离菜单栏有一截，OverlayPanel.frame(atTopOf:)）
struct MenuBarPanelPlaceThumbnail: View {
  let place: MenuBarSections.PanelPlace

  var body: some View {
    ThumbnailDesk {
      TidyBand {
        TidyThumb.chevron
        TidyThumb.icon()
        TidyThumb.clock
      }
      let panel = HStack(spacing: 2) { ForEach(0..<4, id: \.self) { _ in TidyThumb.tile(4) } }
        .padding(2.5)
        .background(ThumbnailBlock(radius: 2))
      switch place {
      case .chevron:
        panel.offset(x: 34, y: TidyThumb.band + 2)
      case .pointer:
        ThumbnailCursor().offset(x: 14, y: 26)
        panel.offset(x: 21, y: 30)
      case .top:
        panel.offset(x: 23, y: TidyThumb.band + 7)
      }
    }
  }
}

/// 图标间距：同样六个图标，越往后挨得越近
struct MenuBarSpacingThumbnail: View {
  let level: MenuBarSpacing.Level

  var body: some View {
    let spacing: CGFloat =
      switch level {
      case .standard: 6
      case .compact: 4
      case .tighter: 2.5
      case .tightest: 1
      }
    ThumbnailDesk {
      TidyBand(spacing: spacing) {
        ForEach(0..<6, id: \.self) { _ in TidyThumb.icon() }
        TidyThumb.clock
      }
    }
  }
}

/// 点小箭头：有刘海时用面板（放大的菜单栏中间一块刘海）/ 一律打开面板 / 在菜单栏上露出来（小箭头右边多出几个）
struct MenuBarClickThumbnail: View {
  let click: MenuBarSections.Click

  var body: some View {
    ThumbnailDesk {
      TidyBand {
        if click == .bar { ForEach(0..<3, id: \.self) { _ in TidyThumb.star } }
        TidyThumb.chevron
        TidyThumb.icon()
        TidyThumb.clock
      }
      if click == .auto {
        UnevenRoundedRectangle(
          bottomLeadingRadius: 2.5, bottomTrailingRadius: 2.5, style: .continuous
        )
        .fill(.black).frame(width: 18, height: 11).offset(x: 14, y: 0)
      }
      if click != .bar {
        HStack(spacing: 3) { ForEach(0..<3, id: \.self) { _ in TidyThumb.star } }
          .padding(4)
          .background(ThumbnailBlock(radius: 2.5))
          .offset(x: 28, y: TidyThumb.band + 3)
      }
    }
  }
}
