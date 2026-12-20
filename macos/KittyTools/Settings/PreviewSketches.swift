// 「高级…」和详情页里 ⓘ 弹出框的小舞台共用的线框小件（2026-12-17「设置的演示」第 2 批起；页头的舞台 2026-12-18 改成右边的
// 演示窗格后只剩 ⓘ 在用）：小面板（搜索条 + 几行）、一扇文档窗口、刘海上的一条结果、不画小桌面的那种舞台（上面视觉、下面一行说明）。
// 都是线框：中性色块 + 一点强调色，不画真内容；打进搜索框的几个字母照原样画。

import SwiftUI

/// 小面板：搜索条（打进去的字）+ 几行（行首色块、一道字、行尾小标记）
struct SketchPanel: View {
  struct Row: Hashable {
    var tile: Color
    var symbol: String
    var width: CGFloat = 0.55
    /// 行尾的小标记（收藏的星、收藏夹、只读的锁）
    var badge: String? = nil
  }

  /// 打进搜索框的字（nil = 空的，画一道占位）
  var query: String? = nil
  var rows: [Row] = []
  /// 选中第几行（nil = 不选）
  var selected: Int? = 0
  /// 选中那一行底色闪一下（刚换上、刚粘贴）
  var flash = false
  /// 至少留几行的高（换筛选时面板不变高变矮）
  var slots = 0
  var width: CGFloat = 170

  private static let rowHeight: CGFloat = 14
  private static let searchHeight: CGFloat = 18

  /// 面板多高
  private static func height(rows: Int) -> CGFloat {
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
      if let query {
        Text(verbatim: query).font(.system(size: 8.5)).foregroundStyle(.primary)
          .lineLimit(1).fixedSize()
        // 光标（不闪）
        Rectangle().fill(Style.brand).frame(width: 1, height: 9)
      } else {
        Capsule().fill(.primary.opacity(0.14)).frame(width: 46, height: 3)
      }
      Spacer(minLength: 0)
    }
    .padding(.horizontal, 7)
    .frame(height: Self.searchHeight)
  }

  private func row(_ row: Row, selected: Bool) -> some View {
    HStack(spacing: 5) {
      KindTile(symbol: row.symbol, color: row.tile, size: 10)
      Capsule().fill(.primary.opacity(0.24)).frame(width: 110 * row.width, height: 3)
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

/// 一扇文档窗口：几道字，粘进来的那一行是一道深一点的
struct SketchDocument: View {
  var pasted = false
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
        if pasted {
          Capsule().fill(.black.opacity(0.5)).frame(width: size.width * 0.58, height: 3.5)
        } else {
          Color.clear.frame(height: 4.5)
        }
      }
      .padding(2)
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

/// 不画小桌面的那种舞台：铺一层控件底色，上面视觉、下面一行说明（Text，可以带「· 关着」的灰字）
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
