// 设置 › 触控板手势 ›「高级…」里边缘滑动那四组的演示（2026-12-17「设置的演示」第 9 批，mac-whisker/settings.md「设置的演示」D7）：
// 「高级…」里不钉大舞台，每步距离、触感、细调三组的标题旁 ⓘ 点开是一块小舞台（演第一条设了动作的边；一条都没设时演左边、字是灰的）：
// - 每步距离：一根手指顺着边滑同样一段，边上每走一步亮一格刻度，右边一条格子亮几格就是走了几步（越小越灵敏，格子越密）；
// - 触感：同样滑过去，每一步落下的地方画一圈——轻柔小圈、层次每四步一个大圈、强劲每一步都大圈、关着不画；
// - 细调：滑四步，右边亮度 / 音量那一条照系统的十六格走——平常走四格，细调只走一格（每步四分之一格）。
// 「切换 App 一排几个」是每一行右边的小缩略图：切换 App 那一排摆几个图标。
// 一切是摆出来的：不碰触控板、不打触感、不写偏好。

import SwiftUI

/// 小触控板：手指顺着一条边滑了 progress（0 … 1）那么远；marks 是边上每一步的位置（0 … 1，按滑的这一段算），
/// mark 画什么由调用方给（刻度、触感的圈）
struct EdgeSlideSketch<Mark: View>: View {
  let edge: FingerGesture.Edge
  let progress: Double
  let marks: [Double]
  @ViewBuilder let mark: (Int) -> Mark

  static var size: CGSize { CGSize(width: 96, height: 60) }
  /// 滑的这一段占边长的多少
  static var span: Double { 0.7 }

  var body: some View {
    let size = Self.size
    let shape = RoundedRectangle(cornerRadius: 7, style: .continuous)
    ZStack(alignment: .topLeading) {
      shape.fill(Color.primary.opacity(0.03))
      // 那条边亮着
      edgeBar(size).fill(Style.brand.opacity(0.35))
      ForEach(marks.indices, id: \.self) { index in
        if marks[index] <= progress + 0.001 {
          mark(index).position(point(marks[index], size: size))
        }
      }
      DemoFinger(phase: .down, hot: true).position(point(progress, size: size))
    }
    .frame(width: size.width, height: size.height)
    .clipShape(shape)
    .overlay(shape.strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 1.2))
  }

  /// 那条边上一条细条
  private func edgeBar(_ size: CGSize) -> Path {
    let thick: CGFloat = 5
    let rect =
      switch edge {
      case .left: CGRect(x: 0, y: 0, width: thick, height: size.height)
      case .right: CGRect(x: size.width - thick, y: 0, width: thick, height: size.height)
      case .top: CGRect(x: 0, y: 0, width: size.width, height: thick)
      case .bottom: CGRect(x: 0, y: size.height - thick, width: size.width, height: thick)
      }
    return Path(rect)
  }

  /// 滑到 fraction 时手指在哪：竖边从下往上，横边从左往右（往上、往右是加）
  private func point(_ fraction: Double, size: CGSize) -> CGPoint {
    let start = (1 - Self.span) / 2
    let along = start + Self.span * fraction
    return switch edge {
    case .left: CGPoint(x: 8, y: size.height * (1 - along))
    case .right: CGPoint(x: size.width - 8, y: size.height * (1 - along))
    case .top: CGPoint(x: size.width * along, y: 8)
    case .bottom: CGPoint(x: size.width * along, y: size.height - 8)
    }
  }
}

/// 一条格子：count 格，亮 lit 格（可以是小数：最后一格亮一部分）；前 base 格是原来就亮着的（淡一点），滑过去加上的是实的
struct EdgeStepCells: View {
  let count: Int
  let lit: Double
  var base = 0
  var width: CGFloat = 120

  var body: some View {
    let spacing: CGFloat = count > 30 ? 0.5 : 1.5
    let cell = max(0.8, (width - spacing * CGFloat(count - 1)) / CGFloat(count))
    HStack(spacing: spacing) {
      ForEach(0..<count, id: \.self) { index in
        let fill = min(1, max(0, lit - Double(index)))
        RoundedRectangle(cornerRadius: min(1.5, cell / 2), style: .continuous)
          .fill(Color.primary.opacity(0.12))
          .overlay(alignment: .leading) {
            Rectangle().fill(index < base ? Style.brand.opacity(0.4) : Style.brand)
              .frame(width: cell * fill)
          }
          .clipShape(RoundedRectangle(cornerRadius: min(1.5, cell / 2), style: .continuous))
          .frame(width: cell, height: 12)
      }
    }
    .frame(width: width)
  }
}

/// 每步距离：滑同样一段（边长的 70%），走了几步（刻度、右边的格子）
struct EdgeStepDemo: View {
  let edge: FingerGesture.Edge
  let effect: EdgeEffect
  var staged: Int? = nil
  @AppStorage private var stored: Double

  init(edge: FingerGesture.Edge, effect: EdgeEffect, staged: Int? = nil) {
    self.edge = edge
    self.effect = effect
    self.staged = staged
    _stored = AppStorage(wrappedValue: 0, edge.stepKey)
  }

  /// 滑这一段走几步
  private var count: Int {
    max(1, Int(EdgeSlideSketch<EmptyView>.span / EdgeSlide.step(stored: stored, effect: effect)))
  }

  var body: some View {
    let count = count
    DemoStepper(last: 2, staged: staged) { step in
      let progress = Double(step) / 2
      DemoCanvas(
        caption: "滑同样一段 → 走 \(count) 步", captionTone: effect == .off ? .secondary : .primary
      ) {
        HStack(spacing: 16) {
          EdgeSlideSketch(
            edge: edge, progress: progress,
            marks: (1...count).map { Double($0) / Double(count) }
          ) { _ in
            Circle().fill(Style.brand).frame(width: 3, height: 3)
          }
          EdgeStepCells(count: count, lit: Double(count) * progress)
        }
        .animation(Style.Motion.settle.curve, value: step)
      }
    }
  }
}

/// 触感：滑过去，每一步落下的地方画一圈（轻柔小圈、层次每四步一个大圈、强劲都是大圈、关着不画）
struct EdgeHapticsDemo: View {
  let edge: FingerGesture.Edge
  let effect: EdgeEffect
  var staged: Int? = nil
  @AppStorage private var stored: String

  init(edge: FingerGesture.Edge, effect: EdgeEffect, staged: Int? = nil) {
    self.edge = edge
    self.effect = effect
    self.staged = staged
    _stored = AppStorage(wrappedValue: EdgeHaptics.layered.rawValue, edge.hapticsKey)
  }

  private var haptics: EdgeHaptics { EdgeHaptics(rawValue: stored) ?? .layered }

  /// 第几步（从 0 数）那一下多重：0 不震、1 轻、2 重
  static func strength(_ haptics: EdgeHaptics, step: Int) -> Int {
    switch haptics {
    case .off: 0
    case .light: 1
    case .layered: (step + 1) % 4 == 0 ? 2 : 1
    case .strong: 2
    }
  }

  private var caption: LocalizedStringResource {
    switch haptics {
    case .off: "滑过一步 → 不震"
    case .light: "滑过一步 → 轻轻震一下"
    case .layered: "每滑四步 → 重重震一下"
    case .strong: "滑过一步 → 重重震一下"
    }
  }

  var body: some View {
    let steps = 8
    DemoStepper(last: 2, staged: staged) { step in
      let progress = Double(step) / 2
      DemoCanvas(
        caption: caption,
        captionTone: effect == .off || haptics == .off ? .secondary : .primary
      ) {
        EdgeSlideSketch(
          edge: edge, progress: progress, marks: (1...steps).map { Double($0) / Double(steps) }
        ) { index in
          let strength = Self.strength(haptics, step: index)
          Circle()
            .strokeBorder(Style.brand.opacity(strength == 2 ? 0.9 : 0.6), lineWidth: 1.2)
            .frame(width: strength == 2 ? 15 : 8, height: strength == 2 ? 15 : 8)
            .opacity(strength == 0 ? 0 : 1)
        }
        .animation(Style.Motion.settle.curve, value: step)
      }
    }
  }
}

/// 细调：滑四步，亮度 / 音量那一条（系统的十六格）平常走四格、细调走一格；不是亮度、音量的边细调不管用（灰字）
struct EdgeFineDemo: View {
  let edge: FingerGesture.Edge
  let effect: EdgeEffect
  var staged: Int? = nil
  @AppStorage private var fine: Bool

  init(edge: FingerGesture.Edge, effect: EdgeEffect, staged: Int? = nil) {
    self.edge = edge
    self.effect = effect
    self.staged = staged
    _fine = AppStorage(wrappedValue: false, edge.fineKey)
  }

  var body: some View {
    let fine = fine && effect.hasFineAdjust
    let steps = 4
    DemoStepper(last: 2, staged: staged) { step in
      let progress = Double(step) / 2
      DemoCanvas(
        caption: Self.caption(fine: fine), captionTone: effect.hasFineAdjust ? .primary : .secondary
      ) {
        HStack(spacing: 14) {
          EdgeSlideSketch(
            edge: edge, progress: progress, marks: (1...steps).map { Double($0) / Double(steps) }
          ) { _ in
            Circle().fill(Style.brand).frame(width: 3, height: 3)
          }
          VStack(spacing: 6) {
            Image(systemName: effect == .volume ? "speaker.wave.2.fill" : "sun.max.fill")
              .font(.system(size: 11, weight: .semibold))
              .foregroundStyle(.secondary)
            // 系统亮度、音量是十六格，细调一步四分之一格
            EdgeStepCells(
              count: 16, lit: 4 + Double(steps) * progress * (fine ? 0.25 : 1), base: 4, width: 130)
          }
        }
        .animation(Style.Motion.settle.curve, value: step)
      }
    }
  }
}

extension EdgeFineDemo {
  /// 三目里的两个字只有第一个抽得进目录（TRANSLATION.md 二）：分开写
  fileprivate static func caption(fine: Bool) -> LocalizedStringResource {
    if fine { return "滑四步 → 只走一格" }
    return "滑四步 → 走四格"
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
