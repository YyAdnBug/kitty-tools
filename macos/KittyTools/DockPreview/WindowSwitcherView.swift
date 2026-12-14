// 窗口切换器的面板内容（2026-12-14，拍板页「B」）：顶上一行是选中那扇的 App 图标 + 名字，下面是所有窗口的卡片（程序坞预览的
// PreviewCard：缩略图 / 图标位 + 标题，最小化 / 隐藏 / 别的桌面的角标，悬停出 ✕ −），一排排居中往下排（DockPreviewLayout 排好的）。
// 选中的那张是中性选中高亮（Style.selectedFill，同启动器、剪贴板的选中行）；鼠标停上去就选中它，点一下切过去。
// 每张卡片的标题前多一个小 App 图标（一块面板里有好几个 App）。没有屏幕录制授权时只有图标位和标题，最底下一行说明。

import AppKit
import SwiftUI

@Observable final class WindowSwitcherModel {
  struct Entry: Identifiable, Equatable {
    let window: DockWindow
    let pid: pid_t
    let appName: String
    var id: CGWindowID { window.id }
  }

  var entries: [Entry] = []
  var icons: [pid_t: NSImage] = [:]
  var images: [CGWindowID: CGImage] = [:]
  var closable: Set<CGWindowID> = []
  var selected = 0
  /// 选中换的时候怎么动（键盘挪 snap，按住连发、刚打开 instant；mac-whisker §4）
  var motion = Style.Motion.instant
  /// 每打开一次 +1：卡片那几排拿它当 id，换一批整个重建
  var generation = 0
  var plan = DockPreviewLayout.Plan(thumbs: [], lines: [], content: .zero, panel: .zero)
  var showsThumbnails = true
  var onOpen: (Int) -> Void = { _ in }
  var onHover: (Int) -> Void = { _ in }
  var onClose: (Int) -> Void = { _ in }
  var onMinimize: (Int) -> Void = { _ in }
  /// 点了「允许屏幕录制后显示缩略图」
  var onGrant: () -> Void = {}

  var selectedEntry: Entry? { entries.indices.contains(selected) ? entries[selected] : nil }
}

struct WindowSwitcherView: View {
  let model: WindowSwitcherModel

  var body: some View {
    VStack(spacing: 0) {
      header
      VStack(spacing: DockPreviewLayout.spacing) {
        ForEach(model.plan.lines, id: \.lowerBound) { line in
          HStack(alignment: .top, spacing: DockPreviewLayout.spacing) {
            ForEach(line, id: \.self) { index in
              if index < model.entries.count, index < model.plan.thumbs.count {
                card(index)
              }
            }
          }
        }
      }
      .id(model.generation)
      if !model.showsThumbnails {
        // 同程序坞预览（U12③）：点了去授权、面板收起
        Button(action: model.onGrant) {
          HStack(spacing: 2) {
            Text("允许屏幕录制后显示缩略图").lineLimit(1).truncationMode(.tail)
            Image(systemName: "chevron.right").font(.system(size: 9, weight: .semibold))
          }
          .font(.system(size: 11))
          .foregroundStyle(Style.brandInk)
          .frame(height: DockPreviewLayout.noteHeight)
          .frame(maxWidth: .infinity)
          .contentShape(.rect)
        }
        .buttonStyle(.plain)
        .pointerStyle(.link)
        .accessibilityLabel("允许屏幕录制")
        .accessibilityHint("去授权屏幕录制，允许后显示窗口的缩略图")
      }
    }
    .padding(DockPreviewLayout.padding)
    .frame(minWidth: 0, maxWidth: .infinity, minHeight: 0, maxHeight: .infinity, alignment: .top)
  }

  private var header: some View {
    HStack(spacing: 6) {
      if let entry = model.selectedEntry, let icon = model.icons[entry.pid] {
        Image(nsImage: icon).resizable().frame(width: 16, height: 16).accessibilityHidden(true)
      }
      Text(model.selectedEntry?.appName ?? "")
        .font(.system(size: 13, weight: .semibold))
        .lineLimit(1)
        .truncationMode(.tail)
    }
    .frame(maxWidth: .infinity)
    .frame(height: DockPreviewLayout.headerHeight, alignment: .top)
    .accessibilityElement(children: .combine)
  }

  private func card(_ index: Int) -> some View {
    let entry = model.entries[index]
    return PreviewCard(
      window: entry.window, appName: entry.appName, image: model.images[entry.id],
      icon: model.icons[entry.pid], size: model.plan.thumbs[index], compact: !model.showsThumbnails,
      closable: model.closable.contains(entry.id), hovered: false,
      selected: model.selected == index, motion: model.motion, titleIcon: model.icons[entry.pid],
      open: { model.onOpen(index) }, close: { model.onClose(index) },
      minimize: { model.onMinimize(index) }, onHover: { if $0 { model.onHover(index) } })
  }
}
