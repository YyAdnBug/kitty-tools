// 设置焕新 A2（2026-12-09）：功能页钉在页头下面那块实时预览里，剪贴板 / 启动器 / 翻译 / 便签 / 录制各画什么。
// 都是线框：中性色块 + 一点强调色，不画真内容；位置、样子读当前设置，改一项当场变（舞台和演的节奏在 SettingsPreview.swift）。
// 坐标按舞台的大小算（宽跟着窗口变，高 PreviewStage.height）。

import SwiftUI

/// 面板出现在哪（剪贴板、启动器、翻译浮窗三处同一组偏好值 top / mouse / last）：返回面板中心和指针位置（nil = 不画指针）
enum PanelSpot {
  static func place(_ position: String, panel: CGSize, in stage: CGSize) -> (
    center: CGPoint, cursor: CGPoint?, ghost: CGPoint?
  ) {
    let top = CGPoint(x: stage.width / 2, y: 14 + panel.height / 2)
    switch position {
    case "mouse":
      let cursor = CGPoint(x: stage.width * 0.58, y: 40)
      let center = CGPoint(
        x: min(cursor.x + 10 + panel.width / 2, stage.width - panel.width / 2 - 8),
        y: min(cursor.y + 6 + panel.height / 2, stage.height - panel.height / 2 - 6))
      return (center, cursor, nil)
    case "last":
      return (CGPoint(x: 18 + panel.width / 2, y: stage.height - 8 - panel.height / 2), nil, top)
    default:
      return (top, nil, nil)
    }
  }
}

/// 一块缩小的浮层：面板的材质 + 搜索条 + 几行（启动器行首是 App 色块、翻译是两张卡片；剪贴板用 ClipboardPanelSketch）
struct MiniPanel: View {
  enum Kind { case launcher, translate }
  let kind: Kind
  /// 翻译的字号（设置 › 翻译「字号」）：卡片里的字跟着变粗变高
  var fontScale = 1.0

  static func size(_ kind: Kind) -> CGSize {
    switch kind {
    case .launcher: CGSize(width: 140, height: 72)
    case .translate: CGSize(width: 132, height: 62)
    }
  }

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: 8, style: .continuous)
    VStack(alignment: .leading, spacing: 4) {
      switch kind {
      case .launcher:
        searchBar
        row(tile: Style.Family.command, width: 0.55, selected: true)
        row(tile: Style.Family.clipboard, width: 0.4)
        row(tile: Style.Family.translate, width: 0.48)
      case .translate:
        card(lines: [0.7, 0.45], tint: .primary.opacity(0.06))
        card(lines: [0.8, 0.55], tint: Style.brand.opacity(0.1))
      }
    }
    .padding(6)
    .frame(width: Self.size(kind).width, height: Self.size(kind).height, alignment: .top)
    .background(.regularMaterial, in: shape)
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.22), radius: 6, y: 3)
  }

  private var searchBar: some View {
    HStack(spacing: 4) {
      Image(systemName: "magnifyingglass").font(.system(size: 6, weight: .semibold))
        .foregroundStyle(.tertiary)
      Capsule().fill(.primary.opacity(0.14)).frame(width: 50, height: 3)
    }
    .frame(height: 10)
  }

  private func row(tile: Color, width: CGFloat, selected: Bool = false) -> some View {
    HStack(spacing: 5) {
      RoundedRectangle(cornerRadius: 2, style: .continuous).fill(tile).frame(width: 8, height: 8)
      Capsule().fill(.primary.opacity(0.22)).frame(width: 100 * width, height: 3)
      Spacer(minLength: 0)
    }
    .padding(.horizontal, 3)
    .frame(height: 12)
    .background {
      if selected {
        RoundedRectangle(cornerRadius: 3, style: .continuous).fill(Style.selectedFill)
      }
    }
  }

  private func card(lines: [CGFloat], tint: Color) -> some View {
    VStack(alignment: .leading, spacing: 4) {
      ForEach(lines.indices, id: \.self) { index in
        Capsule().fill(.primary.opacity(index == 0 ? 0.3 : 0.18)).frame(
          width: 110 * lines[index], height: 3 * fontScale)
      }
    }
    .padding(6)
    .frame(maxWidth: .infinity, alignment: .leading)
    .background(tint, in: RoundedRectangle(cornerRadius: 4, style: .continuous))
  }
}

/// 舞台上的指针（同缩略图里那个，大一点）
struct StageCursor: View {
  var body: some View {
    ThumbnailCursor().scaleEffect(1.6, anchor: .topLeading).frame(width: 10, height: 14)
  }
}

/// 便签那叠：屏幕边上一列标签（样式、大小照设置），opened 时一张便签从边上滑出来
struct NoteDeckSketch: View {
  let edge: NoteDeckOptions.Edge
  let style: NoteDeckOptions.TabStyle
  let size: NoteDeckOptions.Size
  /// 0 = 只有药丸，1 = 扇出一列标签，2 = 打开最上面那张
  let step: Int

  private static let papers: [Color] = [
    Color(red: 1, green: 0.86, blue: 0.42), Color(red: 1, green: 0.72, blue: 0.78),
    Color(red: 0.66, green: 0.83, blue: 1), Color(red: 0.72, green: 0.9, blue: 0.66),
  ]

  var body: some View {
    let scale: CGFloat =
      switch size {
      case .small: 0.85
      case .standard: 1
      case .large: 1.2
      }
    let leading = edge == .left
    HStack(alignment: .center, spacing: 6) {
      if !leading { Spacer(minLength: 0) }
      if !leading, step == 2 { note }
      ZStack(alignment: leading ? .leading : .trailing) {
        // 药丸
        Capsule().fill(.white.opacity(0.85)).frame(width: 4, height: 26)
          .opacity(step == 0 ? 1 : 0)
        VStack(alignment: leading ? .leading : .trailing, spacing: 4 * scale) {
          ForEach(Self.papers.indices, id: \.self) { index in
            tab(Self.papers[index], scale: scale, title: index == 0 ? 0.7 : 0.45)
          }
        }
        .opacity(step == 0 ? 0 : 1)
        .offset(x: step == 0 ? (leading ? -20 : 20) : 0)
      }
      if leading, step == 2 { note }
      if leading { Spacer(minLength: 0) }
    }
    .padding(.horizontal, 4)
  }

  private func tab(_ paper: Color, scale: CGFloat, title: CGFloat) -> some View {
    RoundedRectangle(cornerRadius: 3, style: .continuous)
      .fill(paper)
      .overlay(alignment: .leading) {
        if style == .tabs {
          Capsule().fill(.black.opacity(0.35)).frame(width: 26 * scale * title, height: 2)
            .padding(.leading, 5)
        }
      }
      .frame(width: (style == .tabs ? 40 : 14) * scale, height: 13 * scale)
      .shadow(color: .black.opacity(0.18), radius: 1.5, y: 1)
  }

  /// 打开的那张便签：纸色、几行字
  private var note: some View {
    VStack(alignment: .leading, spacing: 5) {
      Capsule().fill(.black.opacity(0.4)).frame(width: 50, height: 3)
      Capsule().fill(.black.opacity(0.22)).frame(width: 70, height: 3)
      Capsule().fill(.black.opacity(0.22)).frame(width: 58, height: 3)
    }
    .padding(8)
    .frame(width: 96, height: 70, alignment: .topLeading)
    .background(Self.papers[0], in: RoundedRectangle(cornerRadius: 5, style: .continuous))
    .shadow(color: .black.opacity(0.22), radius: 5, y: 2)
    .transition(.move(edge: edge == .left ? .leading : .trailing).combined(with: .opacity))
  }
}

/// 录制：一块框住的区域（强调色描边）、底下的录制条（红点 + 计时）、照设置画指针和按键胶囊；step 0 是倒数
struct RecordingSketch: View {
  let countdown: Int
  let showsCursor: Bool
  let shortcutsOnly: Bool
  /// 0 = 倒数（不倒数时同 1），1 = 录着
  let step: Int

  var body: some View {
    GeometryReader { proxy in
      let size = proxy.size
      let region = CGRect(x: size.width / 2 - 90, y: 16, width: 180, height: 74)
      ZStack {
        ThumbnailBlock(radius: 4).frame(width: 120, height: 40)
          .position(x: region.midX, y: region.midY - 8)
        Rectangle()
          .strokeBorder(Style.brand, style: StrokeStyle(lineWidth: 1, dash: [4, 3]))
          .frame(width: region.width, height: region.height)
          .position(x: region.midX, y: region.midY)
        if showsCursor {
          StageCursor().position(x: region.midX + 30, y: region.midY - 4)
        }
        if step == 0, countdown > 0 {
          Text(verbatim: "\(countdown)")
            .font(.system(size: 30, weight: .bold, design: .rounded))
            .foregroundStyle(.white)
            .shadow(color: .black.opacity(0.4), radius: 3)
            .position(x: region.midX, y: region.midY)
            .transition(.opacity.combined(with: .scale(scale: 1.3)))
        }
        // 按键胶囊（录制区域底下正中，同录屏时）：只显示快捷键时只有组合键
        Text(verbatim: shortcutsOnly ? "⌘ C" : "a b ⌘ C")
          .font(.system(size: 9, weight: .semibold, design: .rounded))
          .foregroundStyle(.white)
          .padding(.horizontal, 7)
          .frame(height: 16)
          .background(.black.opacity(0.7), in: Capsule())
          .position(x: region.midX, y: region.maxY - 12)
          .opacity(step == 1 ? 1 : 0)
        // 录制条
        HStack(spacing: 5) {
          Circle().fill(Color(nsColor: .systemRed)).frame(width: 6, height: 6)
          Text(verbatim: "0:07").font(.system(size: 9, weight: .medium).monospacedDigit())
            .foregroundStyle(.white)
          RoundedRectangle(cornerRadius: 2, style: .continuous).fill(.white.opacity(0.85))
            .frame(width: 7, height: 7)
        }
        .padding(.horizontal, 8)
        .frame(height: 18)
        .background(.black.opacity(0.75), in: Capsule())
        .position(x: region.midX, y: region.maxY + 14)
        .opacity(step == 1 ? 1 : 0)
      }
    }
  }
}
