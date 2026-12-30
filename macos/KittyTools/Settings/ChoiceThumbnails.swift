// 原来是开关、弹出菜单加一句说明，2026-12-30 改成缩略图的几行（用图代替说明文字）：叫出晾衣绳、悬停时识别、框选时保持屏幕原色、
// 只冻结鼠标所在的屏幕（设置 › 截图），选中时原地展开预览、列表里直接显示图片（设置 › 剪贴板）。画法同 ThumbnailRow.swift 后半：
// 72 × 46 的一小块桌面，图里不写字，强调色的是这一项说的那一块。

import SwiftUI

/// 叫出晾衣绳：放大的菜单栏上哪一段亮着（中间是刘海），下面垂着绳子；不用悬停的是一个键帽
struct ClotheslineRevealThumbnail: View {
  let reveal: Prefs.ClotheslineReveal

  var body: some View {
    ThumbnailDesk {
      Color.white.opacity(0.45).frame(height: 9)
      if reveal == .left || reveal == .whole { segment.offset(x: 0) }
      if reveal == .right || reveal == .whole { segment.offset(x: 43) }
      UnevenRoundedRectangle(
        bottomLeadingRadius: 2, bottomTrailingRadius: 2, style: .continuous
      )
      .fill(.black).frame(width: 14, height: 8).offset(x: 29, y: 0)
      if reveal == .off {
        Image(systemName: "command")
          .font(.system(size: 10, weight: .semibold))
          .foregroundStyle(Color(white: 0.25))
          .frame(width: 20, height: 18)
          .background(ThumbnailBlock(radius: 4))
          .offset(x: 26, y: 19)
      } else {
        rope
        ThumbnailCursor().offset(x: reveal == .right ? 58 : 12, y: 3)
      }
    }
  }

  private var segment: some View { Style.brand.frame(width: 29, height: 9) }

  @ViewBuilder private var rope: some View {
    Path { path in
      path.move(to: CGPoint(x: 6, y: 13))
      path.addQuadCurve(to: CGPoint(x: 66, y: 13), control: CGPoint(x: 36, y: 23))
    }
    .stroke(Color.white.opacity(0.95), lineWidth: 0.8)
    ThumbnailBlock(radius: 1.5).frame(width: 14, height: 11).rotationEffect(.degrees(4))
      .offset(x: 18, y: 19)
    ThumbnailBlock(radius: 1.5).frame(width: 14, height: 11).rotationEffect(.degrees(-3))
      .offset(x: 39, y: 19)
  }
}

/// 悬停时识别：指针停着的地方框出哪一块——整扇窗口 / 侧栏里的一项 / 网页里的一块
struct ElementDetectionThumbnail: View {
  let detection: ScreenshotTab.ElementDetection

  var body: some View {
    ThumbnailDesk {
      ThumbnailBlock(radius: 2.5).frame(width: 48, height: 31).offset(x: 12, y: 9)
      if detection == .web {
        // 浏览器：顶上一条地址栏，下面几块内容
        Capsule().fill(Color(white: 0.85)).frame(width: 30, height: 3).offset(x: 21, y: 12)
        ForEach(0..<2, id: \.self) { index in
          RoundedRectangle(cornerRadius: 1, style: .continuous).fill(Color(white: 0.82))
            .frame(width: 19, height: 17).offset(x: index == 0 ? 15 : 38, y: 19)
        }
        frame(width: 21, height: 19).offset(x: 37, y: 18)
        ThumbnailCursor().offset(x: 46, y: 26)
      } else {
        // 普通窗口：左边一列侧栏，右边内容
        ForEach(0..<4, id: \.self) { index in
          Capsule().fill(Color(white: 0.72)).frame(width: 10, height: 2)
            .offset(x: 15, y: 14.5 + CGFloat(index) * 6)
        }
        RoundedRectangle(cornerRadius: 1, style: .continuous).fill(Color(white: 0.85))
          .frame(width: 27, height: 23).offset(x: 30, y: 13)
        if detection == .windows {
          frame(width: 14, height: 6).offset(x: 13, y: 18.5)
          ThumbnailCursor().offset(x: 21, y: 21)
        } else {
          frame(width: 50, height: 33).offset(x: 11, y: 8)
          ThumbnailCursor().offset(x: 40, y: 21)
        }
      }
    }
  }

  private func frame(width: CGFloat, height: CGFloat) -> some View {
    RoundedRectangle(cornerRadius: 1.5, style: .continuous)
      .fill(Style.brand.opacity(0.18))
      .strokeBorder(Style.brand, lineWidth: 1.4)
      .frame(width: width, height: height)
  }
}

/// 框选时的屏幕：选区外压暗 / 原样
struct KeepsColorsThumbnail: View {
  let keeps: Bool

  var body: some View {
    ZStack(alignment: .topLeading) {
      ThumbnailDesk {
        ThumbnailBlock(radius: 2.5).frame(width: 46, height: 29).offset(x: 13, y: 10)
        HStack(spacing: 3) {
          ForEach(Array([Color.red, .orange, .green, .blue].enumerated()), id: \.offset) {
            $0.element.frame(width: 7, height: 16)
          }
        }
        .clipShape(RoundedRectangle(cornerRadius: 1, style: .continuous))
        .offset(x: 18, y: 16)
      }
      if !keeps {
        Path { path in
          path.addRect(CGRect(origin: .zero, size: ThumbnailMetrics.size))
          path.addRect(Self.selection)
        }
        .fill(.black.opacity(0.5), style: FillStyle(eoFill: true))
      }
      Rectangle().strokeBorder(.white, lineWidth: 1)
        .shadow(color: .black.opacity(0.5), radius: 0.5)
        .frame(width: Self.selection.width, height: Self.selection.height)
        .offset(x: Self.selection.minX, y: Self.selection.minY)
    }
  }

  private static let selection = CGRect(x: 25, y: 13, width: 22, height: 22)
}

/// 冻结哪几块屏：框选中的屏压暗、画着选区；没冻的那块照常放视频
struct FrozenScreensThumbnail: View {
  let onlyPointer: Bool

  var body: some View {
    ThumbnailDesk {
      screen(frozen: true).offset(x: 5, y: 12)
      screen(frozen: !onlyPointer).offset(x: 38, y: 12)
      Rectangle().strokeBorder(.white, lineWidth: 0.9).frame(width: 14, height: 9)
        .offset(x: 10, y: 16)
      ThumbnailCursor().offset(x: 23, y: 24)
    }
  }

  private func screen(frozen: Bool) -> some View {
    VStack(spacing: 0) {
      ThumbnailBlock(radius: 1.5)
        .overlay {
          if frozen {
            RoundedRectangle(cornerRadius: 1.5, style: .continuous).fill(.black.opacity(0.55))
          } else {
            Image(systemName: "play.fill").font(.system(size: 8)).foregroundStyle(Style.brand)
          }
        }
        .frame(width: 29, height: 19)
      Rectangle().fill(Color(white: 0.55)).frame(width: 2.5, height: 4)
      Capsule().fill(Color(white: 0.55)).frame(width: 10, height: 1.5)
    }
  }
}

/// 剪贴板列表里选中的那一条：只高亮 / 原地展开成一张大卡
struct ClipboardLensThumbnail: View {
  let expands: Bool

  var body: some View {
    ThumbnailDesk {
      ThumbnailBlock(radius: 2.5).frame(width: 46, height: 36).offset(x: 13, y: 7)
      VStack(alignment: .leading, spacing: 2) {
        line(24)
        VStack(alignment: .leading, spacing: 2) {
          line(28, lit: true)
          if expands {
            line(32, lit: true)
            line(20, lit: true)
          }
        }
        .padding(.horizontal, 2)
        .frame(width: 42, height: expands ? 17 : 6, alignment: .leading)
        .background(
          RoundedRectangle(cornerRadius: 1.5, style: .continuous).fill(Style.brand)
        )
        .padding(.horizontal, -2)
        line(20)
        if !expands {
          line(30)
          line(16)
        }
      }
      .frame(width: 38, height: 32, alignment: .topLeading)
      .offset(x: 17, y: 9)
    }
  }

  private func line(_ width: CGFloat, lit: Bool = false) -> some View {
    Capsule().fill(lit ? Style.onBrand.opacity(0.9) : Color(white: 0.72))
      .frame(width: width, height: 2).padding(.vertical, 1)
  }
}

/// 剪贴板列表里的图片：行首一个小方块 / 一张小图
struct ClipboardImageRowsThumbnail: View {
  let shows: Bool

  var body: some View {
    ThumbnailDesk {
      ThumbnailBlock(radius: 2.5).frame(width: 46, height: 36).offset(x: 13, y: 7)
      VStack(alignment: .leading, spacing: 4) {
        row(26)
        if shows {
          picture.frame(width: 34, height: 15)
        } else {
          HStack(spacing: 3) {
            picture.frame(width: 5, height: 5)
            Capsule().fill(Color(white: 0.72)).frame(width: 18, height: 2)
          }
        }
        row(22)
        if !shows { row(28) }
      }
      .frame(width: 38, height: 32, alignment: .topLeading)
      .offset(x: 17, y: 10)
    }
  }

  private func row(_ width: CGFloat) -> some View {
    HStack(spacing: 3) {
      RoundedRectangle(cornerRadius: 1, style: .continuous).fill(Color(white: 0.82))
        .frame(width: 5, height: 5)
      Capsule().fill(Color(white: 0.72)).frame(width: width, height: 2)
    }
  }

  /// 一张照片：天和山
  private var picture: some View {
    GeometryReader { proxy in
      let size = proxy.size
      LinearGradient(
        colors: [Style.brand.opacity(0.55), Style.brand], startPoint: .top, endPoint: .bottom)
      Path { path in
        path.move(to: CGPoint(x: 0, y: size.height))
        path.addLine(to: CGPoint(x: size.width * 0.35, y: size.height * 0.4))
        path.addLine(to: CGPoint(x: size.width * 0.55, y: size.height * 0.7))
        path.addLine(to: CGPoint(x: size.width * 0.72, y: size.height * 0.5))
        path.addLine(to: CGPoint(x: size.width, y: size.height))
        path.closeSubpath()
      }
      .fill(.white.opacity(0.85))
    }
    .clipShape(RoundedRectangle(cornerRadius: 1.2, style: .continuous))
  }
}
