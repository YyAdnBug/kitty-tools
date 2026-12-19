// 状态屏几块演示共用的画法（2026-12-17「设置的演示」第 8 批，mac-whisker/settings.md「设置的演示」）：演示里的表情 DemoEmoji、
// 缩小的告示 StatusNoticeSketch（提醒详情页的缩略图、ⓘ 也用）、自动下载动画表情那一排格子（右边窗格 StatusScreenPane 借用）、
// 详情页（StatusPresetDetail）的样式、电源缩略图和几个 ⓘ 弹出框。设置 › 状态屏外面的行 2026-12-18 起在右边的演示窗格里
// （StatusScreenPane.swift）。
// 一切是摆出来的：不进入状态屏、不拦输入、不下载表情（DemoEmoji 只画已经有的静止画面或缩略图）、不写偏好。

import SwiftUI

// MARK: 几块共用的小件

/// 舞台里的一个表情：静止画面（没解好、没下好的画缩略图），不去下载；自己挑的系统表情画那个字；空的、熄屏样式画家族色块
struct DemoEmoji: View {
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
/// 不遮屏只在菜单栏下面一颗胶囊。图里不写字（标题、说明、时间是几条横线）；大小跟着给的地方走（缩略图、ⓘ 都用它）
struct StatusNoticeSketch: View {
  /// 标题 / 说明哪一条描强调色（ⓘ「标题和说明出现在哪」）
  enum Line { case title, detail }

  var look: StatusPreset.Look = .sign
  var symbol = "alarm-clock"
  var hasDetail = true
  var showsTime = true
  var highlight: Line? = nil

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
              DemoEmoji(id: symbol, size: 30 * unit)
                // 颜色很深的表情（开会的两个人影）垫一团柔和的亮光，同告示上的
                .background {
                  if StatusEmoji.dim.contains(StatusEmoji.canonical(symbol)) {
                    Circle().fill(.white.opacity(0.35)).blur(radius: 8 * unit)
                  }
                }
            }
            line(.title, width: size.width * 0.34, height: max(2, 6 * unit), opacity: 0.92)
            if hasDetail {
              line(.detail, width: size.width * 0.24, height: max(1.5, 3.5 * unit), opacity: 0.5)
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
            if !symbol.isEmpty { DemoEmoji(id: symbol, size: 10 * unit) }
            line(.title, width: size.width * 0.16, height: max(1.5, 3.5 * unit), opacity: 0.9)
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

  private func line(_ which: Line, width: CGFloat, height: CGFloat, opacity: Double) -> some View {
    Capsule()
      .fill(highlight == which ? Style.brand : .white.opacity(opacity))
      .frame(width: width, height: height)
      .overlay {
        if highlight == which {
          Capsule().strokeBorder(.white.opacity(0.9), lineWidth: 1).padding(-2.5)
        }
      }
  }
}

/// 「自动下载动画表情」（状态屏「动画」、提醒「图标」两处同一个偏好）：一排表情格子，选中的那格开着时一圈进度走满、
/// 表情换成清楚的会跳；关着时一直是糊一点的缩略图（右边窗格 StatusScreenPane 借用）
enum EmojiDownloadSketch {
  /// 演示用的三个：都不在包里（第一次用到时才下）
  static let ids = ["rocket", "party-popper", "black-cat"]

  struct Screen: View {
    let on: Bool
    /// 下了多少（0 … 1）
    let progress: Double
    let wiggle: Int

    var body: some View {
      HStack(spacing: 10) {
        ForEach(ids, id: \.self) { id in
          let selected = id == ids[1]
          let ready = selected && on && progress >= 1
          ZStack {
            RoundedRectangle(cornerRadius: 7, style: .continuous)
              .fill(Color(nsColor: .controlBackgroundColor).opacity(0.85))
            // 没下好的是缩略图：糊一点、淡一点
            DemoEmoji(id: id, size: 30)
              .blur(radius: ready || !selected ? 0 : 1.4)
              .saturation(ready || !selected ? 1 : 0.5)
              .opacity(ready || !selected ? 1 : 0.55)
              .scaleEffect(ready && wiggle % 2 == 1 ? 1.16 : 1)
              .rotationEffect(.degrees(ready && wiggle % 2 == 1 ? -9 : 0))
              .animation(Style.Motion.pop.curve, value: wiggle)
            if selected && on {
              Circle()
                .trim(from: 0, to: progress)
                .stroke(Style.brand, style: StrokeStyle(lineWidth: 2.5, lineCap: .round))
                .rotationEffect(.degrees(-90))
                .frame(width: 40, height: 40)
                .opacity(progress >= 1 ? 0 : 1)
                .animation(Style.Motion.glide.curve, value: progress)
            }
          }
          .frame(width: 48, height: 48)
          .overlay {
            if selected {
              RoundedRectangle(cornerRadius: 9, style: .continuous)
                .strokeBorder(Style.brand, lineWidth: 2)
                .padding(-3)
            }
          }
          .opacity(selected ? 1 : 0.6)
        }
      }
    }
  }
}

// MARK: 详情页（StatusPresetDetail）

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

/// ⓘ 里一块桌面（同舞台的小屏幕，画小一点）+ 下面一句「怎么做 → 会怎样」
struct StatusPopoverStage<Content: View>: View {
  let caption: Text
  @ViewBuilder let content: (CGSize) -> Content

  var body: some View {
    VStack(spacing: 6) {
      DemoDesk(window: 1, menuBar: 6) { size in content(size) }
        .frame(width: 190, height: 70)
        .clipShape(RoundedRectangle(cornerRadius: 6, style: .continuous))
      caption
        .font(.caption)
        .lineLimit(1)
        .minimumScaleFactor(0.85)
    }
    .padding(.vertical, 8)
  }
}

/// 「鼠标和触控板也拦」：不遮屏时指针去点后面的窗口——拦着时指针上一个停用标、点不进去；不拦时窗口亮一下
struct StatusPointerDemo: View {
  let blocks: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      StatusPopoverStage(
        caption: .demoCaption(
          String(localized: "不遮屏时点窗口"),
          result: blocks ? String(localized: "点不进去") : String(localized: "照常能点"))
      ) { size in
        ZStack(alignment: .topLeading) {
          StatusNoticeSketch(look: .clear, symbol: "glowing-star", showsTime: false)
          RoundedRectangle(cornerRadius: 4, style: .continuous)
            .strokeBorder(Style.brand, lineWidth: 1.5)
            .frame(width: 150, height: 58)
            .offset(x: 16, y: 18)
            .opacity(step >= 1 && !blocks ? 1 : 0)
          ZStack(alignment: .bottomTrailing) {
            DemoPointer()
            if blocks && step >= 1 {
              Image(systemName: "nosign")
                .font(.system(size: 9, weight: .bold))
                .foregroundStyle(Color(nsColor: .systemOrange))
                .background(Circle().fill(.white).padding(-1))
                .offset(x: 8, y: 6)
            }
          }
          .position(x: step >= 1 ? size.width * 0.5 : size.width * 0.8, y: size.height * 0.62)
        }
        .frame(width: size.width, height: size.height)
      }
    }
  }
}

/// 「显示时间」：告示下面那一行时间（开着有、关着没有）
struct StatusClockDemo: View {
  let shows: Bool

  var body: some View {
    StatusPopoverStage(
      caption: .demoCaption(
        String(localized: "告示下面"),
        result: shows ? String(localized: "写几点开始、过了多久") : String(localized: "不写时间"))
    ) { _ in
      StatusNoticeSketch(look: .sign, symbol: "alarm-clock", hasDetail: false, showsTime: shows)
    }
  }
}

/// 「自动结束」：一圈倒数走完，告示收起（不结束：圈一直不走）
struct StatusAutoEndDemo: View {
  let minutes: Int
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: minutes == 0 ? 0 : 2, staged: staged) { step in
      StatusPopoverStage(
        caption: minutes == 0
          ? .demoCaption(String(localized: "不自动结束"), result: String(localized: "要自己按住 Esc 退出"))
          : .demoCaption(
            String(localized: "过了 \(minutes) 分钟"), result: String(localized: "自己退出状态屏"))
      ) { size in
        ZStack {
          if step < 2 {
            StatusNoticeSketch(
              look: .sign, symbol: "alarm-clock", hasDetail: false, showsTime: true
            )
            .transition(.opacity)
          }
          // 右上角一圈倒数
          Circle()
            .trim(from: 0, to: minutes == 0 ? 1 : 1 - Double(step) / 2)
            .stroke(
              minutes == 0 ? Color.white.opacity(0.35) : Style.brand,
              style: StrokeStyle(lineWidth: 2, lineCap: .round)
            )
            .rotationEffect(.degrees(-90))
            .frame(width: 14, height: 14)
            .position(x: size.width - 14, y: 18)
            .opacity(step < 2 ? 1 : 0)
        }
        .frame(width: size.width, height: size.height)
      }
    }
  }
}

/// 「标题」「说明」：出现在告示正中的哪一条（描强调色）
struct StatusTextDemo: View {
  let line: StatusNoticeSketch.Line

  var body: some View {
    StatusPopoverStage(
      caption: .demoCaption(
        line == .title ? String(localized: "标题") : String(localized: "说明"),
        result: line == .title ? String(localized: "告示正中的大字") : String(localized: "标题下面一行小字"))
    ) { _ in
      StatusNoticeSketch(
        look: .sign, symbol: "alarm-clock", hasDetail: true, showsTime: false, highlight: line)
    }
  }
}
