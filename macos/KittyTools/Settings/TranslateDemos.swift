// 设置 › 翻译里还用着的小演示（2026-12-17「设置的演示」第 3 批起，mac-whisker/settings.md「设置的演示」）。2026-12-18 翻译页和
// 三个子页的演示改成右边的演示窗格（TranslatePane.swift），原来钉在页头的舞台删了；这里剩下：
// - 截图翻译那一行的两张缩略图（「长什么样」的二选一）
// - 「高级…」和服务详情页行尾 ⓘ 弹出框里的小舞台（D7）：面板大小、接起换行（前后对照）、服务的启用、讲解外文句子、附加要求，
//   和它们共用的缩小的浮窗、卡片（TranslateSketchPanel / TranslateSketchCard）
// 一切是摆出来的：不联网翻译、不写偏好。

import SwiftUI

// MARK: 摆出来的浮窗和卡片

/// 浮窗里的一张卡：行首服务色块（或真的服务图标）+ 几道字
struct TranslateSketchCard {
  enum Body {
    /// 译文两道字
    case plain
    /// 照附加要求改过的译文（形状不同、品牌色）
    case rewritten
    /// 讲解外文句子：一道译文 + 一排重点词（强调色的词 + 一道释义）+ 一道句型
    case explained
  }

  var tile: Color = Style.Family.translate
  var symbol = "text.bubble.fill"
  /// 真的服务（翻译服务那一段）：画它的图标
  var service: TranslateService? = nil
  var body: Body = .plain
  var lines: [CGFloat] = [0.7, 0.45]
  /// 底色闪一下（刚换上）
  var flash = false

  static let plainHeight: CGFloat = 19
  static let tallHeight: CGFloat = 31

  var height: CGFloat {
    switch body {
    case .explained: Self.tallHeight
    default: Self.plainHeight
    }
  }
}

/// 一块缩小的翻译浮窗：上面一格原文，下面几张卡；高度固定、内容贴上沿（换卡片时不上下跳）
struct TranslateSketchPanel: View {
  var cards: [TranslateSketchCard] = []
  var width: CGFloat = 170
  let height: CGFloat

  static let sourceHeight: CGFloat = 14

  /// 放得下这几张卡的高
  static func height(_ cards: [CGFloat]) -> CGFloat {
    8 + sourceHeight + 3 + cards.reduce(0, +)
      + CGFloat(max(cards.count - 1, 0)) * 3
  }

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: 8, style: .continuous)
    VStack(alignment: .leading, spacing: 3) {
      sourceBox
      ForEach(cards.indices, id: \.self) { index in
        TranslateSketchCardView(card: cards[index]).transition(.opacity)
      }
    }
    .padding(4)
    .frame(width: width, height: height, alignment: .top)
    .background(.regularMaterial, in: shape)
    .clipShape(shape)
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.22), radius: 6, y: 3)
  }

  /// 原文那一格：一道字
  private var sourceBox: some View {
    HStack(spacing: 4) {
      Capsule().fill(.primary.opacity(0.32)).frame(width: 92, height: 3)
      Rectangle().fill(Style.brand).frame(width: 1, height: 8)
      Spacer(minLength: 0)
    }
    .padding(.horizontal, 6)
    .frame(height: Self.sourceHeight)
    .background(.primary.opacity(0.06), in: RoundedRectangle(cornerRadius: 4, style: .continuous))
  }
}

private struct TranslateSketchCardView: View {
  let card: TranslateSketchCard

  var body: some View {
    HStack(alignment: .top, spacing: 5) {
      Group {
        if let service = card.service {
          ServiceTile(service: service, size: 10)
        } else {
          KindTile(symbol: card.symbol, color: card.tile, size: 10)
        }
      }
      content
      Spacer(minLength: 0)
    }
    .padding(.horizontal, 5)
    .padding(.vertical, 4.5)
    .frame(height: card.height, alignment: .top)
    .background(
      RoundedRectangle(cornerRadius: 4, style: .continuous)
        .fill(card.flash ? Style.brand.opacity(0.22) : Color.primary.opacity(0.05))
    )
  }

  @ViewBuilder private var content: some View {
    switch card.body {
    case .plain:
      lines(card.lines, color: .primary)
    case .rewritten:
      lines([0.85, 0.3], color: Style.brand)
    case .explained:
      VStack(alignment: .leading, spacing: 3) {
        Capsule().fill(.primary.opacity(0.3)).frame(width: 70, height: 3)
        HStack(spacing: 6) {
          ForEach([12.0, 16, 10], id: \.self) { width in
            HStack(spacing: 2) {
              Capsule().fill(Style.brand.opacity(0.45)).frame(width: 11, height: 5)
              Capsule().fill(.primary.opacity(0.2)).frame(width: width, height: 3)
            }
          }
        }
        HStack(spacing: 3) {
          Image(systemName: "quote.opening").font(.system(size: 5, weight: .bold))
            .foregroundStyle(.secondary)
          Capsule().fill(.primary.opacity(0.14)).frame(width: 64, height: 3)
        }
        .frame(height: 5)
      }
    }
  }

  private func lines(_ widths: [CGFloat], color: Color) -> some View {
    VStack(alignment: .leading, spacing: 4) {
      ForEach(widths.indices, id: \.self) { index in
        Capsule().fill(color.opacity(index == 0 ? 0.3 : 0.18))
          .frame(width: 100 * widths[index], height: 3)
      }
    }
  }
}

// MARK: 截图翻译那一行的缩略图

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

// MARK: ⓘ 弹出框里的（「高级…」、服务详情页）

/// 面板大小：拖左右两边改宽度，拖下边改最高多高（三张卡放不下的时候露出来）
struct TranslatePanelSizeDemo: View {
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      DemoCanvas(caption: "拖浮窗的边 → 改宽度和最高多高") {
        // 不缩放（缩放不改排版的大小，会把下面那句说明挤出去）：窄一点、矮一点画，放不下的卡被浮窗下沿裁掉
        TranslateSketchPanel(
          cards: [
            TranslateSketchCard(), TranslateSketchCard(lines: [0.6, 0.35]),
            TranslateSketchCard(lines: [0.5, 0.3]),
          ],
          width: step >= 1 ? 170 : 130, height: step >= 2 ? 54 : 40
        )
        .overlay(alignment: step >= 2 ? .bottom : .trailing) {
          Image(systemName: step >= 2 ? "arrow.up.and.down" : "arrow.left.and.right")
            .font(.system(size: 9, weight: .bold))
            .foregroundStyle(Style.brand)
            .padding(3)
            .background(Circle().fill(Color(nsColor: .controlBackgroundColor)))
            .offset(x: step >= 2 ? 0 : 8, y: step >= 2 ? 4 : 0)
            .opacity(step == 0 ? 0 : 1)
        }
      }
    }
  }
}

/// 翻译前把换行接起来：PDF 里一行一断的原文，开着时接成一段再翻（译文两道长的），关着照断开的样子一行行翻（四道短的）
struct RemoveNewlinesDemo: View {
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      let caption: Text = .demoCaption(
        String(localized: "PDF 里断开的行"),
        result: on ? String(localized: "接成一段再翻") : String(localized: "一行一行地翻"))
      VStack(spacing: 6) {
        HStack(spacing: 12) {
          // 原文：四道短字，每行末尾一个换行符
          VStack(alignment: .leading, spacing: 5) {
            ForEach([0.8, 0.9, 0.7, 0.5], id: \.self) { fraction in
              HStack(spacing: 2) {
                Capsule().fill(.black.opacity(0.45)).frame(width: 48 * fraction, height: 3)
                Image(systemName: "return").font(.system(size: 5, weight: .bold))
                  .foregroundStyle(
                    on ? AnyShapeStyle(Style.brand) : AnyShapeStyle(Color.black.opacity(0.35)))
              }
            }
          }
          .padding(8)
          .frame(width: 80, height: 58, alignment: .topLeading)
          .background(ThumbnailBlock(radius: 5))
          Image(systemName: "arrow.right").font(.system(size: 11, weight: .bold))
            .foregroundStyle(step >= 1 ? AnyShapeStyle(Style.brand) : AnyShapeStyle(.tertiary))
          // 译文：接起来的是两道长的，没接的是四道短的
          VStack(alignment: .leading, spacing: 5) {
            ForEach(on ? [0.95, 0.6] : [0.45, 0.55, 0.4, 0.3], id: \.self) { fraction in
              Capsule().fill(Style.brand.opacity(0.6)).frame(width: 84 * fraction, height: 3)
            }
          }
          .padding(8)
          .frame(width: 100, height: 58, alignment: .topLeading)
          .background(ThumbnailBlock(radius: 5))
          .opacity(step >= 1 ? 1 : 0)
        }
        .frame(maxHeight: .infinity)
        caption.font(.caption).lineLimit(1).minimumScaleFactor(0.85)
      }
      .padding(.vertical, 8)
    }
  }
}

/// 服务详情页「启用」：开着时浮窗里多一张它的卡（排在列表里的位置），关着时那里空着
struct ServiceEnableDemo: View {
  let service: TranslateService
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      let caption: Text =
        on
        ? .demoCaption(String(localized: "启用"), result: String(localized: "浮窗里多一张它的卡"))
        : .demoCaption(String(localized: "启用"), result: nil, unset: .off)
      VStack(spacing: 6) {
        TranslateSketchPanel(
          cards: [
            TranslateSketchCard(tile: Style.Family.general, symbol: "globe")
          ] + (on && step >= 1 ? [TranslateSketchCard(service: service, flash: step == 1)] : []),
          width: 190, height: TranslateSketchPanel.height([19, 19])
        )
        .frame(maxHeight: .infinity)
        caption.font(.caption).lineLimit(1).minimumScaleFactor(0.85)
      }
      .padding(.vertical, 8)
    }
  }
}

/// 讲解外文句子：浮窗里查一句外文，这个服务的卡先出译文；开着时卡片再长出一排重点词和一道句型，关着只有译文
struct ExplainSentencesDemo: View {
  let service: TranslateService
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      StagePlainCanvas(
        caption: .demoCaption(
          String(localized: "查一句外文"),
          result: on ? String(localized: "多出重点词和句型") : String(localized: "只给译文"))
      ) {
        TranslateSketchPanel(
          cards: step >= 1
            ? [
              TranslateSketchCard(
                service: service, body: on && step >= 2 ? .explained : .plain,
                flash: on && step == 2)
            ] : [],
          width: 190, height: TranslateSketchPanel.height([TranslateSketchCard.tallHeight])
        )
      }
    }
  }
}

/// 附加要求：一张写着要求的便条递进卡片，译文换个样子（品牌色）；没写时便条是虚线的
struct ExtraPromptDemo: View {
  let written: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 3, staged: staged) { step in
      let caption: Text =
        written
        ? .demoCaption(String(localized: "写了附加要求"), result: String(localized: "译文照着改"))
        : .demoCaption(String(localized: "附加要求"), result: nil)
      VStack(spacing: 6) {
        HStack(spacing: 10) {
          HStack(spacing: 4) {
            Image(systemName: "pencil.line").font(.system(size: 9, weight: .semibold))
              .foregroundStyle(written ? AnyShapeStyle(Style.brand) : AnyShapeStyle(.tertiary))
            VStack(alignment: .leading, spacing: 4) {
              Capsule().fill(.black.opacity(written ? 0.45 : 0.12)).frame(width: 40, height: 3)
              Capsule().fill(.black.opacity(written ? 0.25 : 0.08)).frame(width: 28, height: 3)
            }
          }
          .padding(7)
          .background(ThumbnailBlock(radius: 4))
          .overlay {
            if !written {
              RoundedRectangle(cornerRadius: 4, style: .continuous)
                .strokeBorder(.secondary, style: StrokeStyle(lineWidth: 0.8, dash: [3, 2]))
            }
          }
          .scaleEffect(written && step == 1 ? 1.08 : 1)
          Image(systemName: "arrow.right").font(.system(size: 11, weight: .bold))
            .foregroundStyle(
              written && step >= 1 ? AnyShapeStyle(Style.brand) : AnyShapeStyle(.tertiary))
          TranslateSketchPanel(
            cards: [
              TranslateSketchCard(
                body: written && step >= 2 ? .rewritten : .plain, flash: written && step == 2)
            ],
            width: 150, height: TranslateSketchPanel.height([19])
          )
        }
        .frame(maxHeight: .infinity)
        caption.font(.caption).lineLimit(1).minimumScaleFactor(0.85)
      }
      .padding(.vertical, 8)
    }
  }
}
