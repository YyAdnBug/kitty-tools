// 「设置的演示」第 2 批（2026-12-17，剪贴板、片段、启动器三页）几段画面共用的小件：小面板（搜索条 + 几行）、一扇文档窗口、
// 刘海上的一条结果、舞台底下那一行说明（钉着的 PreviewStage 原来没有说明，新加的几段画在小桌面上，说明垫一块材质胶囊）。
// 规矩同 PagePreviews：都是线框，中性色块 + 一点强调色，不画真内容；打进搜索框的几个字母（关键词、别名）照原样画（同片段展开的演示）。

import SwiftUI

/// 小面板：搜索条（关键词胶囊、筛选胶囊、打进去的字、右边一排标签）+ 几行（行首色块、一道字、行尾小标记）
struct SketchPanel: View {
  struct Row: Hashable {
    var tile: Color
    var symbol: String
    var width: CGFloat = 0.55
    /// 行尾的小标记（收藏的星、收藏夹、只读的锁）
    var badge: String? = nil
    /// 字带格式（几段颜色、粗一点）：默认粘贴为纯文本那一段
    var rich = false
  }

  /// 打进搜索框的字（nil = 空的，画一道占位）
  var query: String? = nil
  /// 打字前面的关键词胶囊（网页搜索「关键词 空格 内容」的关键词）
  var keyword: String? = nil
  /// 打了字、但字是什么不要紧（快捷指令、网页的名字）：画一道深一点的字 + 光标
  var typed = false
  /// 搜索框里的筛选胶囊（按 Tab 筛出来的那一种的符号）
  var filter: String? = nil
  /// 搜索框右边一排标签的符号（收藏和收藏夹）；activeTab = 亮着的第几个
  var tabs: [String] = []
  var activeTab = 0
  var rows: [Row] = []
  /// 选中第几行（nil = 不选）
  var selected: Int? = 0
  /// 选中那一行底色闪一下（刚换上、刚粘贴）
  var flash = false
  /// 至少留几行的高（换筛选时面板不变高变矮）
  var slots = 0
  var width: CGFloat = 170

  nonisolated static let rowHeight: CGFloat = 14
  nonisolated static let searchHeight: CGFloat = 18

  /// 面板多高（摆在舞台上时算位置用；舞台的 stageSpot 在排版时调，不在主线程隔离里）
  nonisolated static func height(rows: Int) -> CGFloat {
    searchHeight + 1 + CGFloat(rows) * (rowHeight + 1) + 8
  }

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: 8, style: .continuous)
    VStack(alignment: .leading, spacing: 0) {
      searchBar
      Rectangle().fill(.primary.opacity(0.08)).frame(height: 0.5).padding(.bottom, 3)
      VStack(spacing: 1) {
        ForEach(rows.indices, id: \.self) { index in
          row(rows[index], selected: selected == index)
            .transition(.opacity)
        }
      }
      .padding(.horizontal, 4)
      Spacer(minLength: 0)
    }
    .frame(width: width, height: Self.height(rows: max(rows.count, slots)), alignment: .top)
    .background(.regularMaterial, in: shape)
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.22), radius: 6, y: 3)
  }

  private var searchBar: some View {
    HStack(spacing: 4) {
      Image(systemName: "magnifyingglass").font(.system(size: 7, weight: .semibold))
        .foregroundStyle(.tertiary)
      if let keyword {
        Text(verbatim: keyword)
          .font(.system(size: 7.5, weight: .semibold, design: .rounded))
          .foregroundStyle(Style.brandInk)
          .padding(.horizontal, 4)
          .frame(height: 11)
          .background(Style.brand.opacity(0.2), in: Capsule())
          .transition(.opacity)
      }
      if let filter {
        Image(systemName: filter).font(.system(size: 6, weight: .bold))
          .foregroundStyle(Style.brandInk)
          .frame(width: 16, height: 11)
          .background(Style.brand.opacity(0.22), in: Capsule())
          .transition(.scale.combined(with: .opacity))
      }
      if let query {
        Text(verbatim: query).font(.system(size: 8.5)).foregroundStyle(.primary)
          .lineLimit(1).fixedSize()
        // 光标（不闪）
        Rectangle().fill(Style.brand).frame(width: 1, height: 9)
      } else if typed {
        Capsule().fill(.primary.opacity(0.5)).frame(width: 34, height: 3)
        Rectangle().fill(Style.brand).frame(width: 1, height: 9)
      } else if filter == nil {
        Capsule().fill(.primary.opacity(0.14)).frame(width: 46, height: 3)
      }
      Spacer(minLength: 0)
      if !tabs.isEmpty {
        HStack(spacing: 3) {
          ForEach(tabs.indices, id: \.self) { index in
            let on = index == activeTab
            Image(systemName: tabs[index]).font(.system(size: 6, weight: .bold))
              .foregroundStyle(on ? AnyShapeStyle(Style.brandInk) : AnyShapeStyle(.secondary))
              .frame(width: 15, height: 11)
              .background(on ? Style.brand.opacity(0.24) : .primary.opacity(0.07), in: Capsule())
          }
        }
        .transition(.opacity)
      }
    }
    .padding(.horizontal, 7)
    .frame(height: Self.searchHeight)
  }

  private func row(_ row: Row, selected: Bool) -> some View {
    HStack(spacing: 5) {
      KindTile(symbol: row.symbol, color: row.tile, size: 10)
      if row.rich {
        HStack(spacing: 2) {
          Capsule().fill(Style.brand).frame(width: 30 * row.width, height: 4)
          Capsule().fill(Color(nsColor: .systemBlue)).frame(width: 50 * row.width, height: 4)
          Capsule().fill(.primary.opacity(0.4)).frame(width: 30 * row.width, height: 4)
        }
      } else {
        Capsule().fill(.primary.opacity(0.24)).frame(width: 110 * row.width, height: 3)
      }
      Spacer(minLength: 0)
      if let badge = row.badge {
        Image(systemName: badge).font(.system(size: 6, weight: .semibold))
          .foregroundStyle(Style.brand)
      }
    }
    .padding(.horizontal, 3)
    .frame(height: Self.rowHeight)
    .background {
      if selected {
        RoundedRectangle(cornerRadius: 3, style: .continuous)
          .fill(flash ? Style.brand.opacity(0.28) : Style.selectedFill)
      }
    }
  }
}

/// 一扇文档窗口：几道字，粘进来的那一行（纯文本是一道灰的；带格式是几段颜色）底色淡淡闪一下
struct SketchDocument: View {
  enum Pasted: Equatable { case plain, rich }

  var pasted: Pasted? = nil
  var flash = false
  var size = CGSize(width: 116, height: 70)

  var body: some View {
    VStack(alignment: .leading, spacing: 5) {
      HStack(spacing: 2.5) {
        ForEach(0..<3, id: \.self) { _ in Circle().fill(.black.opacity(0.16)).frame(width: 4) }
      }
      .padding(.bottom, 2)
      Capsule().fill(.black.opacity(0.16)).frame(width: size.width * 0.62, height: 3)
      Capsule().fill(.black.opacity(0.16)).frame(width: size.width * 0.46, height: 3)
      Group {
        switch pasted {
        case .plain:
          Capsule().fill(.black.opacity(0.5)).frame(width: size.width * 0.58, height: 3.5)
        case .rich:
          HStack(spacing: 2) {
            Capsule().fill(Style.brand).frame(width: size.width * 0.16, height: 4.5)
            Capsule().fill(Color(nsColor: .systemBlue)).frame(width: size.width * 0.26, height: 4.5)
            Capsule().fill(.black.opacity(0.5)).frame(width: size.width * 0.16, height: 4.5)
          }
        case nil:
          Color.clear.frame(height: 4.5)
        }
      }
      .padding(2)
      .background(
        RoundedRectangle(cornerRadius: 2, style: .continuous)
          .fill(Style.brand.opacity(flash ? 0.25 : 0))
      )
      .animation(flash ? nil : Style.Curve.highlightOut, value: flash)
      .transition(.opacity)
    }
    .padding(8)
    .frame(width: size.width, height: size.height, alignment: .topLeading)
    .background(ThumbnailBlock(radius: 5))
  }
}

/// 刘海下面长出来的一条（脚本的结果、快捷指令跑完）：黑底胶囊，左边一个符号、右边一道字
struct SketchIslandLine: View {
  let symbol: String

  var body: some View {
    HStack(spacing: 6) {
      Image(systemName: symbol).font(.system(size: 8, weight: .semibold))
        .foregroundStyle(Style.brand)
      Capsule().fill(.white.opacity(0.75)).frame(width: 64, height: 3)
    }
    .padding(.horizontal, 10)
    .frame(height: 18)
    .background(.black, in: Capsule())
    // 深色里垫在深底上也看得出轮廓
    .overlay(Capsule().strokeBorder(.white.opacity(0.12), lineWidth: 0.5))
  }
}

/// 舞台底下那一行说明：小桌面上垫一块材质胶囊（字放不下先缩到 85% 再中间截断，同 DemoStage）
struct StageCaption: View {
  let text: Text

  var body: some View {
    text
      .font(.caption)
      .lineLimit(1)
      .minimumScaleFactor(0.85)
      .truncationMode(.middle)
      .fixedSize(horizontal: false, vertical: true)
      .padding(.horizontal, 9)
      .padding(.vertical, 2)
      .background(.regularMaterial, in: Capsule())
      .overlay(Capsule().hairlineBorder())
  }
}

/// 不画小桌面的几段（时间轴、容量条、名单、权限对比、文件夹）：铺一层控件底色盖住壁纸，上面视觉、下面一行说明（同 DemoStageShell）
struct StagePlainCanvas<Visual: View>: View {
  let caption: Text
  @ViewBuilder let visual: Visual

  var body: some View {
    VStack(spacing: 6) {
      visual.frame(maxWidth: .infinity, maxHeight: .infinity)
      caption
        .font(.caption)
        .lineLimit(1)
        .minimumScaleFactor(0.85)
        .truncationMode(.middle)
        .fixedSize(horizontal: false, vertical: true)
        .padding(.horizontal, 12)
    }
    .padding(.vertical, 8)
    .frame(maxWidth: .infinity, maxHeight: .infinity)
    .background(Color(nsColor: .controlBackgroundColor))
  }
}
