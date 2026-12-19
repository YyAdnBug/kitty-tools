// 设置 › 通用 › 备份与导出导入里导出 / 导入表单顶上那一条（2026-12-17「设置的演示」第 7 批，mac-whisker/settings.md「设置的演示」）：
// 勾上的几类飞进文件（导入是飞进这台 Mac），没勾的留在原处、淡着；带密钥时文件上一把锁。同步、备份两个子页外面的行 2026-12-18 起
// 改成右边的演示窗格（GeneralSubpagePane.swift）。
// 一切是摆出来的：不碰文件、不写偏好；勾了哪几类由表单传进来。

import SwiftUI

// MARK: 导出 / 导入表单

/// 导出 / 导入表单顶上那一条：左边是这台 Mac（导出）或文件（导入），勾上的那几类飞到右边（文件 / 这台 Mac），没勾的留在左边、淡着；
/// 导出勾了「包含翻译服务的密钥」时文件上一把锁。下面一句说明
struct TransferPreview: View {
  /// 表单里列的几类（先后照它）
  let sections: [SettingsArchive.Section]
  let chosen: Set<SettingsArchive.Section>
  /// 导入（左边是文件、右边是这台 Mac）
  var importing = false
  /// 导出时密钥加了锁再写进去
  var sealed = false
  @Namespace private var space
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  /// 每一类的符号和颜色
  static func chip(_ section: SettingsArchive.Section) -> (symbol: String, color: Color) {
    switch section {
    case .preferences: ("gearshape.fill", Style.Family.general)
    case .hotkeys: ("command", Style.Family.keyboard)
    case .services: ("globe", Style.Family.translate)
    case .engines: ("magnifyingglass", Style.Family.search)
    case .clips: (SettingsPage.clipboard.symbol, Style.Family.clipboard)
    case .vocabulary: ("book.closed.fill", Style.Family.translate)
    case .notes: (SettingsPage.notes.symbol, Style.Family.notes)
    }
  }

  var body: some View {
    let left = sections.filter { !chosen.contains($0) }
    let right = sections.filter(chosen.contains)
    VStack(spacing: 6) {
      HStack(spacing: 14) {
        holder(file: importing, sections: left, dim: true)
        Image(systemName: "arrow.right")
          .font(.system(size: 12, weight: .semibold))
          .foregroundStyle(right.isEmpty ? Color.secondary : Style.brand)
        holder(file: !importing, sections: right, dim: false)
      }
      Text(caption)
        .font(.caption)
        .foregroundStyle(.secondary)
        .lineLimit(1)
        .minimumScaleFactor(0.85)
    }
    .frame(maxWidth: .infinity)
    .padding(.vertical, 10)
    .background(
      Color(nsColor: .controlBackgroundColor),
      in: RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    )
    .overlay(RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous).hairlineBorder())
    .animation(Style.Motion.glide.animation(reduced: reduceMotion), value: chosen)
    .animation(Style.Motion.pop.animation(reduced: reduceMotion), value: sealed)
    .accessibilityHidden(true)
  }

  private var caption: LocalizedStringResource {
    if importing { return "勾上的几类 → 并进这台 Mac" }
    if sealed { return "勾上的几类 → 写进文件，密钥上锁" }
    return "勾上的几类 → 写进这个文件"
  }

  /// 一边：文件（纸）或这台 Mac（屏幕），里面摆这一边的几类
  private func holder(file: Bool, sections: [SettingsArchive.Section], dim: Bool) -> some View {
    let grid = LazyVGrid(
      columns: Array(repeating: GridItem(.fixed(14), spacing: 4), count: 4), spacing: 4
    ) {
      ForEach(sections) { section in
        let chip = Self.chip(section)
        KindTile(symbol: chip.symbol, color: chip.color, size: 14)
          .opacity(dim ? 0.45 : 1)
          .matchedGeometryEffect(id: section, in: space)
      }
    }
    .frame(width: 68, height: 32, alignment: .topLeading)
    return Group {
      if file {
        grid
          .padding(6)
          .background(ThumbnailBlock(radius: 5))
          .overlay(alignment: .bottomTrailing) {
            if sealed && !importing {
              Image(systemName: "lock.fill")
                .font(.system(size: 11, weight: .semibold))
                .foregroundStyle(Style.brand)
                .background(Circle().fill(Color(nsColor: .controlBackgroundColor)).padding(-3))
                .offset(x: 4, y: 4)
                .transition(.scale.combined(with: .opacity))
            }
          }
      } else {
        VStack(spacing: 2) {
          grid
            .padding(6)
            .background(
              RoundedRectangle(cornerRadius: 4, style: .continuous).fill(
                Color.primary.opacity(0.06))
            )
            .overlay(
              RoundedRectangle(cornerRadius: 4, style: .continuous)
                .strokeBorder(Color.secondary.opacity(0.55), lineWidth: 1)
            )
          RoundedRectangle(cornerRadius: 1, style: .continuous)
            .fill(Color.secondary.opacity(0.55))
            .frame(width: 96, height: 2.5)
        }
      }
    }
  }
}
