// 设置焕新 A2（2026-12-09）：功能页钉在页头下面那块实时预览里，剪贴板 / 启动器 / 翻译 / 便签 / 录制各画什么。
// 都是线框：中性色块 + 一点强调色，不画真内容；位置、样子读当前设置，改一项当场变（舞台和演的节奏在 SettingsPreview.swift）。
// 坐标按舞台的大小算（宽跟着窗口变，高 PreviewStage.height）。

import SwiftUI

/// 面板出现在哪（剪贴板、启动器、翻译浮窗三处同一组偏好值 top / mouse / last）：返回面板中心和指针位置（nil = 不画指针）
nonisolated enum PanelSpot {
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

/// 便签那叠：屏幕边上一列标签（样式、大小照设置），opened 时一张便签从边上滑出来。
/// 「设置的演示」最后一批（NotesDemos.swift）另给：一直展开、不显示药丸（收着时画什么）、打开的便签多大、指针停在第几张、
/// 停着时旁边的预览卡；不给时同原来的样子
struct NoteDeckSketch: View {
  let edge: NoteDeckOptions.Edge
  let style: NoteDeckOptions.TabStyle
  let size: NoteDeckOptions.Size
  /// 0 = 只有药丸，1 = 扇出一列标签，2 = 打开最上面那张
  let step: Int
  /// 一直展开：收着时也是一列标签
  var alwaysFanned = false
  /// 不显示药丸：收着时边上什么都不画
  var hidesPill = false
  /// 打开的便签多大
  var noteSize = NoteDeckOptions.NoteSize.medium
  /// 指针停在第几张标签上（描一圈强调色、往外探一点）
  var hovered: Int? = nil
  /// 停着的那张旁边冒出预览卡（开头几行）
  var peek = false

  static let papers: [Color] = [
    Color(red: 1, green: 0.86, blue: 0.42), Color(red: 1, green: 0.72, blue: 0.78),
    Color(red: 0.66, green: 0.83, blue: 1), Color(red: 0.72, green: 0.9, blue: 0.66),
  ]

  /// 大小那一档的缩放（舞台的 stageSpot 在排版时调：nonisolated）
  nonisolated static func scale(_ size: NoteDeckOptions.Size) -> CGFloat {
    switch size {
    case .small: 0.85
    case .standard: 1
    case .large: 1.2
    }
  }

  /// 一张标签多宽
  nonisolated static func tabWidth(_ style: NoteDeckOptions.TabStyle, size: NoteDeckOptions.Size)
    -> CGFloat
  {
    (style == .tabs ? 40 : 14) * scale(size)
  }

  /// 第几张标签的中心离那一列中心多远（纵向；一列四张，papers 的张数）
  nonisolated static func tabOffset(_ index: Int, size: NoteDeckOptions.Size) -> CGFloat {
    (CGFloat(index) - 1.5) * 17 * scale(size)
  }

  /// 打开的便签在舞台上多大（同真的四档的比例，缩到舞台里）
  static func noteFrame(_ size: NoteDeckOptions.NoteSize) -> CGSize {
    switch size {
    case .small: CGSize(width: 78, height: 56)
    case .medium: CGSize(width: 96, height: 70)
    case .large: CGSize(width: 112, height: 82)
    case .extraLarge: CGSize(width: 128, height: 94)
    }
  }

  var body: some View {
    let scale = Self.scale(size)
    let leading = edge == .left
    let fanned = step >= 1 || alwaysFanned
    HStack(alignment: .center, spacing: 6) {
      if !leading { Spacer(minLength: 0) }
      if !leading { beside }
      ZStack(alignment: leading ? .leading : .trailing) {
        // 药丸
        Capsule().fill(.white.opacity(0.85)).frame(width: 4, height: 26)
          .opacity(fanned || hidesPill ? 0 : 1)
        VStack(alignment: leading ? .leading : .trailing, spacing: 4 * scale) {
          ForEach(Self.papers.indices, id: \.self) { index in
            tab(Self.papers[index], scale: scale, title: index == 0 ? 0.7 : 0.45)
              .overlay {
                if hovered == index {
                  RoundedRectangle(cornerRadius: 3, style: .continuous)
                    .strokeBorder(Style.brand, lineWidth: 1.5)
                }
              }
              .offset(x: hovered == index ? (leading ? 3 : -3) : 0)
          }
        }
        .opacity(fanned ? 1 : 0)
        .offset(x: fanned ? 0 : (leading ? -20 : 20))
      }
      if leading { beside }
      if leading { Spacer(minLength: 0) }
    }
    .padding(.horizontal, 4)
  }

  /// 标签旁边：打开的那张便签，或者停着那张的预览卡
  @ViewBuilder private var beside: some View {
    if step == 2 {
      note
    } else if peek, let hovered {
      previewCard.offset(y: Self.tabOffset(hovered, size: size))
    }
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

  /// 打开的那张便签：纸色、几行字（多大照「便签大小」）
  private var note: some View {
    let frame = Self.noteFrame(noteSize)
    let scale = frame.width / 96
    return VStack(alignment: .leading, spacing: 5 * scale) {
      Capsule().fill(.black.opacity(0.4)).frame(width: 50 * scale, height: 3)
      Capsule().fill(.black.opacity(0.22)).frame(width: 70 * scale, height: 3)
      Capsule().fill(.black.opacity(0.22)).frame(width: 58 * scale, height: 3)
    }
    .padding(8)
    .frame(width: frame.width, height: frame.height, alignment: .topLeading)
    .background(Self.papers[0], in: RoundedRectangle(cornerRadius: 5, style: .continuous))
    .shadow(color: .black.opacity(0.22), radius: 5, y: 2)
    .transition(.move(edge: edge == .left ? .leading : .trailing).combined(with: .opacity))
  }

  /// 停在标签上时旁边那张预览卡：纸色、开头三行
  private var previewCard: some View {
    VStack(alignment: .leading, spacing: 4) {
      Capsule().fill(.black.opacity(0.4)).frame(width: 34, height: 2.5)
      Capsule().fill(.black.opacity(0.22)).frame(width: 46, height: 2.5)
      Capsule().fill(.black.opacity(0.22)).frame(width: 38, height: 2.5)
    }
    .padding(7)
    .frame(width: 64, height: 36, alignment: .topLeading)
    .background(
      Self.papers[hovered ?? 0].opacity(0.96),
      in: RoundedRectangle(cornerRadius: 4, style: .continuous)
    )
    .shadow(color: .black.opacity(0.2), radius: 4, y: 2)
    .transition(.scale(scale: 0.9).combined(with: .opacity))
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
    // 录制区域：舞台正中、顶上 16，180 × 74（中心 y 53、下沿 90）。按舞台宽度摆用 StagePlace，不用 GeometryReader（同 panelStage）
    StagePlace {
      ThumbnailBlock(radius: 4).frame(width: 120, height: 40)
        .stageSpot { CGPoint(x: $0.width / 2, y: 45) }
      Rectangle()
        .strokeBorder(Style.brand, style: StrokeStyle(lineWidth: 1, dash: [4, 3]))
        .frame(width: 180, height: 74)
        .stageSpot { CGPoint(x: $0.width / 2, y: 53) }
      if showsCursor {
        StageCursor().stageSpot { CGPoint(x: $0.width / 2 + 30, y: 49) }
      }
      if step == 0, countdown > 0 {
        Text(verbatim: "\(countdown)")
          .font(.system(size: 30, weight: .bold, design: .rounded))
          .foregroundStyle(.white)
          .shadow(color: .black.opacity(0.4), radius: 3)
          .stageSpot { CGPoint(x: $0.width / 2, y: 53) }
          .transition(.opacity.combined(with: .scale(scale: 1.3)))
      }
      // 按键胶囊（录制区域底下正中，同录屏时）：只显示快捷键时只有组合键
      Text(verbatim: shortcutsOnly ? "⌘ C" : "a b ⌘ C")
        .font(.system(size: 9, weight: .semibold, design: .rounded))
        .foregroundStyle(.white)
        .padding(.horizontal, 7)
        .frame(height: 16)
        .background(.black.opacity(0.7), in: Capsule())
        .opacity(step == 1 ? 1 : 0)
        .stageSpot { CGPoint(x: $0.width / 2, y: 78) }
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
      .opacity(step == 1 ? 1 : 0)
      .stageSpot { CGPoint(x: $0.width / 2, y: 104) }
    }
  }
}
