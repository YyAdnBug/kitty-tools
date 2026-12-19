// 设置 › 刘海岛还留在行上的演示（2026-12-17「设置的演示」第 5 批，mac-whisker/settings.md「设置的演示」；2026-12-18 起停在行上的
// 画面挪进右边的演示窗格，IslandPane.swift）：「显示在」「跳动条和进度条的颜色」「日程开始时」三张缩略图，「高级…」里触感、模糊四周、
// 细边在行尾 ⓘ 里演（表单盖着页面，看不到窗格），和缩略图那几行随选项换的副标题。
// 一切是摆出来的：不给触感、不写偏好。

import SwiftUI

// MARK: 缩略图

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

// MARK: ⓘ 弹出框里的（「高级…」）

/// 岛的一小块黑：刘海那种平顶、下面两个圆角（收着时是一条，展开成卡片）
private struct IslandBlob: View {
  var size: CGSize
  var outlined = false

  var body: some View {
    let shape = UnevenRoundedRectangle(
      bottomLeadingRadius: min(size.height / 2, 14), bottomTrailingRadius: min(size.height / 2, 14),
      style: .continuous)
    shape.fill(.black)
      .overlay(shape.stroke(.white.opacity(outlined ? 0.5 : 0), lineWidth: 1))
      .frame(width: size.width, height: size.height)
  }
}

/// 触感反馈：左边岛上切到下一首（封面换了），右边触控板——开着时轻轻一下（一圈波纹），关着没动静
struct IslandHapticsDemo: View {
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      let caption: Text =
        on
        ? .demoCaption(String(localized: "切歌、展开时"), result: String(localized: "触控板轻轻一下"))
        : .demoCaption(String(localized: "切歌、展开时"), result: String(localized: "触控板不动"))
      StagePlainCanvas(caption: caption) {
        HStack(spacing: 22) {
          HStack(spacing: 0) {
            RoundedRectangle(cornerRadius: 3, style: .continuous)
              .fill(
                LinearGradient(
                  colors: step == 0 ? [.pink, .orange] : [.teal, .blue], startPoint: .topLeading,
                  endPoint: .bottomTrailing)
              )
              .frame(width: 14, height: 14)
              .frame(width: 26)
            Spacer(minLength: 0)
            Image(systemName: "forward.fill").font(.system(size: 9, weight: .semibold))
              .foregroundStyle(.white.opacity(step == 1 ? 0.95 : 0))
              .frame(width: 26)
          }
          .frame(width: 104, height: 22)
          .background(IslandBlob(size: CGSize(width: 104, height: 22)))
          DemoHapticRipple(
            enabled: on && step == 1, pulse: step == 1 ? 0.85 : 0,
            size: CGSize(width: 84, height: 52))
        }
      }
    }
  }
}

/// 展开时模糊四周：一块小桌面（窗口、几行字），岛长成卡片；开着时卡片四周一圈化开、看不清，关着照旧清楚
struct IslandBlurDemo: View {
  let on: Bool
  var staged: Int? = nil
  @Environment(\.colorScheme) private var colorScheme

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      let caption: Text =
        on
        ? .demoCaption(String(localized: "展开时"), result: String(localized: "四周模糊"))
        : .demoCaption(String(localized: "展开时"), result: String(localized: "四周照旧清楚"))
      let open = step == 1
      StagePlainCanvas(caption: caption) {
        ZStack(alignment: .top) {
          LinearGradient(
            colors: AppearanceThumbnail.wallpaper(dark: colorScheme == .dark), startPoint: .top,
            endPoint: .bottom)
          // 桌面上的三扇窗口：顶上一条颜色、几行字
          HStack(spacing: 10) {
            ForEach([Color.pink, .teal, .orange], id: \.self) { color in
              VStack(alignment: .leading, spacing: 4) {
                color.frame(height: 6)
                ForEach([0.8, 0.55, 0.7], id: \.self) { width in
                  Capsule().fill(.black.opacity(0.45)).frame(width: 50 * width, height: 3)
                    .padding(.leading, 6)
                }
              }
              .frame(width: 64, height: 46, alignment: .top)
              .background(ThumbnailBlock(radius: 4))
              .clipShape(RoundedRectangle(cornerRadius: 4, style: .continuous))
            }
          }
          .padding(.top, 16)
          // 化开的一圈：卡片四周的颜色和字糊成一片，越往外越清楚（屏外画不出真的模糊，用一层渐变的雾代替）
          Ellipse()
            .fill(
              RadialGradient(
                colors: [fog, fog.opacity(0.85), fog.opacity(0)], center: .center,
                startRadius: 10, endRadius: 92)
            )
            .frame(width: 210, height: 120)
            .offset(y: -40)
            .opacity(on && open ? 1 : 0)
          IslandBlob(size: open ? CGSize(width: 96, height: 36) : CGSize(width: 44, height: 8))
        }
        // 雾那一层比桌面高：贴着上边摆，多出来的裁掉
        .frame(width: 230, height: 70, alignment: .top)
        .clipShape(RoundedRectangle(cornerRadius: 6, style: .continuous))
      }
    }
  }

  /// 雾的颜色：浅色桌面上是一层发白的毛玻璃，深色上是一层灰
  private var fog: Color { Color(white: colorScheme == .dark ? 0.3 : 0.96) }
}

/// 描一圈细边：深色桌面上展开的岛——开着时一圈细边看得清轮廓，关着黑的融进黑的里
struct IslandOutlineDemo: View {
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      let caption: Text =
        on
        ? .demoCaption(
          String(localized: "深色桌面上"),
          result: String(
            localized: "island.demo.outline", defaultValue: "描一圈细边",
            comment: "设置演示的说明：深色桌面上 → 描一圈细边（短说法）"))
        : .demoCaption(String(localized: "深色桌面上"), result: String(localized: "轮廓融进去"))
      let open = step == 1
      StagePlainCanvas(caption: caption) {
        ZStack(alignment: .top) {
          LinearGradient(
            colors: [Color(white: 0.1), Color(white: 0.04)], startPoint: .top, endPoint: .bottom)
          IslandBlob(
            size: open ? CGSize(width: 110, height: 40) : CGSize(width: 50, height: 9),
            outlined: on && open)
        }
        .frame(width: 230, height: 70)
        .clipShape(RoundedRectangle(cornerRadius: 6, style: .continuous))
      }
    }
  }
}

// MARK: 行上的几句（缩略图那几行的副标题，随选项换；别写成三元式：抽字会漏）

enum IslandDemoText {
  static func display(_ display: Island.Display) -> LocalizedStringResource {
    if display == .main { return "主显示器没有刘海时，在菜单栏正中画一个" }
    return "挂在有刘海的那块屏上"
  }

  static func mediaColor(_ color: Island.MediaColor) -> LocalizedStringResource {
    switch color {
    case .artwork: "封面的颜色：跟着每首歌的封面变"
    case .accent: "跟着强调色"
    case .white: "一律白色"
    }
  }

  static func eventAlert(_ alert: NextEvent.StartAlert) -> LocalizedStringResource {
    switch alert {
    case .normal: "刘海上照常倒数，开始后挂 5 分钟"
    case .glow: "四边亮一圈，刘海上一张卡能加入会议"
    case .full: "每块屏一张全屏卡，能加入会议"
    }
  }
}
