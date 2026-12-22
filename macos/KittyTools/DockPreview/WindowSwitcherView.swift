// 窗口切换器的面板内容（2026-12-14，拍板页「B」；2026-12-15 加强第 2 批加了两种样式）。三种样式（SwitcherOptions.Look）：
// - 缩略图（默认）：顶上一行是选中那扇的 App 图标 + 名字，下面是所有窗口的卡片（程序坞预览的 PreviewCard：缩略图 / 图标位 + 标题，
//   最小化 / 隐藏 / 别的桌面的角标，悬停出 ✕ − 和进出全屏），一排排居中往下排（DockPreviewLayout 排好的）。没有屏幕录制授权时只有
//   图标位和标题，最底下一行说明；
// - App 图标：顶上一行同上，下面一排排大图标（每扇窗口一个；「同一 App 合成一格」时一个 App 一个，右上角写有几扇），最下面一行写
//   选中那扇的标题。最小化、隐藏、没有窗口的图标淡一些，右下角一个小角标；不截图；
// - 标题列表：一列列「小图标 + 标题 + App 名」，没有顶上那一行；不截图。
// 选中的那张 / 那格 / 那行是中性选中高亮（Style.selectedFill，同启动器、剪贴板的选中行）；鼠标停上去就选中它，点一下切过去。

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
  var look = SwitcherOptions.Look.thumbnails
  /// 「更多自定义」：缩略图下面写不写标题、角标显不显示
  var showsTitles = true
  var showsBadges = true
  /// 标题列表的图标、字多大（跟着大小档位）
  var titleIcon: CGFloat = 20
  var titleFont: CGFloat = 13
  /// 同一 App 合成一格时每格有几扇（只记不止一扇的）
  var counts: [pid_t: Int] = [:]
  /// 打字搜索（第 3 批）：nil = 没在搜；搜着时顶上那一行换成搜索框
  var query: String?
  var onQuery: (String) -> Void = { _ in }
  /// 搜索框里的 ↩ / Esc / Tab / ↑↓（输入法组字时这些键归输入法，不会来）
  var onSearchCommand: (Selector) -> Bool = { _ in false }
  var onOpen: (Int) -> Void = { _ in }
  var onHover: (Int) -> Void = { _ in }
  var onClose: (Int) -> Void = { _ in }
  var onMinimize: (Int) -> Void = { _ in }
  var onFullScreen: (Int) -> Void = { _ in }
  /// 点了「允许屏幕录制后显示缩略图」
  var onGrant: () -> Void = {}

  var selectedEntry: Entry? { entries.indices.contains(selected) ? entries[selected] : nil }
}

struct WindowSwitcherView: View {
  let model: WindowSwitcherModel

  var body: some View {
    Group {
      switch model.look {
      case .thumbnails: thumbnails
      case .icons: icons
      case .titles: titles
      }
    }
    .padding(DockPreviewLayout.padding)
    .frame(minWidth: 0, maxWidth: .infinity, minHeight: 0, maxHeight: .infinity, alignment: .top)
  }

  private var thumbnails: some View {
    VStack(spacing: 0) {
      top
      rows { card($0) }
      if !model.showsThumbnails {
        // 同程序坞预览（U12③）：点了去授权、面板收起
        Button(action: model.onGrant) {
          HStack(spacing: 2) {
            Text("允许屏幕录制后显示缩略图").lineLimit(1).truncationMode(.tail)
            Image(systemName: "chevron.right").font(.system(size: 9, weight: .semibold))
          }
          .font(.system(size: Style.FontSize.caption))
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
  }

  private var icons: some View {
    VStack(spacing: 0) {
      top
      rows { iconCell($0) }
      // 选中那扇的标题（图标下面不各写一个，同系统的 ⌘Tab 只写选中的）
      Text(model.selectedEntry.map(Self.title) ?? "")
        .font(.system(size: Style.FontSize.body))
        .foregroundStyle(.secondary)
        .lineLimit(1)
        .truncationMode(.middle)
        .frame(maxWidth: .infinity)
        .frame(height: WindowSwitcher.iconFooter, alignment: .bottom)
        .accessibilityHidden(true)
    }
  }

  /// 一列列：每列是 plan.lines 里的一段（搜着时上面多一行搜索框）
  private var titles: some View {
    VStack(spacing: 0) {
      if model.query != nil { top }
      HStack(alignment: .top, spacing: DockPreviewLayout.spacing) {
        ForEach(model.plan.lines, id: \.lowerBound) { line in
          VStack(spacing: DockPreviewLayout.spacing) {
            ForEach(line, id: \.self) { index in
              if index < model.entries.count, index < model.plan.thumbs.count { titleRow(index) }
            }
          }
        }
      }
      .id(model.generation)
      empty
    }
  }

  /// 顶上那一行：搜着时是搜索框，不然是选中那扇的 App
  @ViewBuilder private var top: some View {
    if model.query != nil { searchField } else { header }
  }

  private var searchField: some View {
    HStack(spacing: 6) {
      Image(systemName: "magnifyingglass")
        .font(.system(size: 12, weight: .medium))
        .foregroundStyle(.secondary)
        .accessibilityHidden(true)
      CommandTextField(
        text: Binding {
          model.query ?? ""
        } set: {
          model.onQuery($0)
        },
        placeholder: String(localized: "搜索窗口和 App"), isDialogField: true,
        fontSize: Style.FontSize.body,
        onCommand: model.onSearchCommand)
    }
    .padding(.horizontal, 8)
    .frame(height: DockPreviewLayout.headerHeight - 4)
    .background(
      RoundedRectangle(cornerRadius: Style.Radius.mini, style: .continuous).fill(Style.controlFill)
    )
    .frame(height: DockPreviewLayout.headerHeight, alignment: .top)
    .accessibilityElement(children: .contain)
    .accessibilityLabel("搜索窗口")
  }

  /// 搜着、一个都没对上
  @ViewBuilder private var empty: some View {
    if model.query != nil, model.entries.isEmpty {
      Text("没有对上的窗口")
        .font(.system(size: Style.FontSize.body))
        .foregroundStyle(.secondary)
        .frame(maxWidth: .infinity)
        .frame(height: WindowSwitcher.emptyHeight)
    }
  }

  /// 一排排居中往下排
  private func rows<Cell: View>(@ViewBuilder _ cell: @escaping (Int) -> Cell) -> some View {
    VStack(spacing: DockPreviewLayout.spacing) {
      ForEach(model.plan.lines, id: \.lowerBound) { line in
        HStack(alignment: .top, spacing: DockPreviewLayout.spacing) {
          ForEach(line, id: \.self) { index in
            if index < model.entries.count, index < model.plan.thumbs.count { cell(index) }
          }
        }
      }
      empty
    }
    .id(model.generation)
  }

  private var header: some View {
    HStack(spacing: 6) {
      if let entry = model.selectedEntry, let icon = model.icons[entry.pid] {
        Image(nsImage: icon).resizable().frame(width: 16, height: 16).accessibilityHidden(true)
      }
      Text(model.selectedEntry?.appName ?? "")
        .font(.system(size: Style.FontSize.body, weight: .semibold))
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
      minimize: { model.onMinimize(index) }, onHover: { if $0 { model.onHover(index) } },
      showsTitle: model.showsTitles || !model.showsThumbnails, showsBadge: model.showsBadges,
      fullScreen: { model.onFullScreen(index) })
  }

  private func iconCell(_ index: Int) -> some View {
    let entry = model.entries[index]
    return IconCell(
      entry: entry, icon: model.icons[entry.pid], side: model.plan.thumbs[index].width,
      count: model.counts[entry.pid] ?? 1, showsBadge: model.showsBadges,
      selected: model.selected == index, motion: model.motion, open: { model.onOpen(index) },
      hover: { model.onHover(index) }, actions: actions(index))
  }

  private func titleRow(_ index: Int) -> some View {
    let entry = model.entries[index]
    return TitleRow(
      entry: entry, icon: model.icons[entry.pid], size: model.plan.thumbs[index],
      iconSide: model.titleIcon, font: model.titleFont, showsBadge: model.showsBadges,
      selected: model.selected == index, motion: model.motion, open: { model.onOpen(index) },
      hover: { model.onHover(index) }, actions: actions(index))
  }

  /// 旁白的动作（同 PreviewCard）：拿得到关闭钮的能关；露着的还能最小化、进出全屏
  private func actions(_ index: Int) -> CellActions {
    let entry = model.entries[index]
    let closable = model.closable.contains(entry.id)
    return CellActions(
      close: closable ? { model.onClose(index) } : nil,
      minimize: closable && entry.window.state == .shown ? { model.onMinimize(index) } : nil,
      fullScreen: closable && entry.window.state == .shown ? { model.onFullScreen(index) } : nil)
  }

  /// 卡片、格子、行上写的：窗口标题，没标题写 App 名
  static func title(_ entry: WindowSwitcherModel.Entry) -> String {
    entry.window.title.isEmpty ? entry.appName : entry.window.title
  }
}

/// 选中的那格 / 那行：中性选中高亮 + 高对比时描边，跟着键盘换（motion）
private struct SelectionBackground: ViewModifier {
  let selected: Bool
  let motion: Style.Motion
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  func body(content: Content) -> some View {
    content.background(
      RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
        .fill(selected ? Style.selectedFill : .clear)
        .overlay {
          if selected {
            RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
              .contrastSelectionBorder()
          }
        }
        .animation(motion.animation(reduced: reduceMotion), value: selected))
  }
}

/// 旁白的动作：nil 的不列
private struct CellActions {
  var close: (() -> Void)?
  var minimize: (() -> Void)?
  var fullScreen: (() -> Void)?
}

/// 悬停、点、旁白：App 图标、标题列表的格子都一样（缩略图卡片是 PreviewCard 自己的）
private struct SwitcherCellBehavior: ViewModifier {
  let entry: WindowSwitcherModel.Entry
  let selected: Bool
  /// 合成一格时这一格有几扇（旁白读出来）
  var count = 1
  let open: () -> Void
  let hover: () -> Void
  let actions: CellActions

  func body(content: Content) -> some View {
    content
      .contentShape(Rectangle())
      .onTapGesture(perform: open)
      .background { HoverTracker { if $0 { hover() } } }
      .accessibilityElement(children: .ignore)
      .accessibilityLabel(WindowSwitcherView.title(entry))
      .accessibilityValue(value)
      .accessibilityAddTraits(.isButton)
      .accessibilityAddTraits(selected ? .isSelected : [])
      .accessibilityAction(.default, open)
      .accessibilityActions {
        if let close = actions.close { Button("关闭窗口", action: close) }
        if let minimize = actions.minimize { Button("最小化窗口", action: minimize) }
        if let fullScreen = actions.fullScreen { Button("进入或退出全屏", action: fullScreen) }
      }
  }

  /// 「已最小化」，合成一格时再加「共 3 扇窗口」
  private var value: String {
    let windows = count > 1 ? String(localized: "共 \(count) 扇窗口") : nil
    return [entry.window.state.name, windows].compactMap(\.self).joined(
      separator: String(localized: "，"))
  }
}

/// App 图标样式的一格：图标在中间；最小化、隐藏、没有窗口的淡一些、右下角一个小角标；合成一格时右上角写有几扇
private struct IconCell: View {
  let entry: WindowSwitcherModel.Entry
  let icon: NSImage?
  /// 一格的边长（连四周）
  let side: CGFloat
  let count: Int
  let showsBadge: Bool
  let selected: Bool
  let motion: Style.Motion
  let open: () -> Void
  let hover: () -> Void
  let actions: CellActions

  var body: some View {
    let iconSide = side - WindowSwitcher.iconPadding * 2
    Group {
      if let icon {
        Image(nsImage: icon).resizable()
      } else {
        Image(systemName: "app.dashed").resizable().foregroundStyle(.tertiary)
      }
    }
    .frame(width: iconSide, height: iconSide)
    .opacity(entry.window.state == .shown || entry.window.state == .elsewhere ? 1 : 0.55)
    .frame(width: side, height: side)
    .overlay(alignment: .bottomTrailing) {
      if showsBadge, let symbol = Self.symbol(entry.window.state) {
        Image(systemName: symbol)
          .font(.system(size: 9, weight: .bold))
          .frame(width: 18, height: 18)
          .hudMark(Circle())
          .padding(3)
      }
    }
    .overlay(alignment: .topTrailing) {
      if count > 1 {
        Text(count, format: .number)
          .font(.system(size: Style.FontSize.caption, weight: .semibold).monospacedDigit())
          .padding(.horizontal, 5)
          .frame(minWidth: 18, minHeight: 18)
          .hudMark(Capsule())
          .padding(3)
      }
    }
    .modifier(SelectionBackground(selected: selected, motion: motion))
    .modifier(
      SwitcherCellBehavior(
        entry: entry, selected: selected, count: count, open: open, hover: hover, actions: actions))
  }

  /// 小角标的符号：最小化 −、隐藏（眼睛划掉）、在别的桌面（两块叠着）、没有窗口（虚线框）
  static func symbol(_ state: DockWindow.State) -> String? {
    switch state {
    case .shown: nil
    case .minimized: "minus"
    case .hidden: "eye.slash"
    case .elsewhere: "square.on.square"
    case .windowless: "circle.dashed"
    }
  }
}

/// 标题列表的一行：小图标 + 标题 + App 名（有标题时），右边角标
private struct TitleRow: View {
  let entry: WindowSwitcherModel.Entry
  let icon: NSImage?
  let size: CGSize
  let iconSide: CGFloat
  let font: CGFloat
  let showsBadge: Bool
  let selected: Bool
  let motion: Style.Motion
  let open: () -> Void
  let hover: () -> Void
  let actions: CellActions

  var body: some View {
    HStack(spacing: 8) {
      Group {
        if let icon {
          Image(nsImage: icon).resizable()
        } else {
          Image(systemName: "app.dashed").resizable().foregroundStyle(.tertiary)
        }
      }
      .frame(width: iconSide, height: iconSide)
      // 标题长时截标题，App 名（短）整个留着：不然它会被挤成一个字母
      Text(WindowSwitcherView.title(entry))
        .font(.system(size: font))
        .lineLimit(1)
        .truncationMode(.tail)
      if !entry.window.title.isEmpty {
        Text(entry.appName)
          .font(.system(size: Style.FontSize.caption))
          .foregroundStyle(.secondary)
          .lineLimit(1)
          .fixedSize()
      }
      Spacer(minLength: 4)
      if showsBadge, let name = entry.window.state.name {
        Text(name)
          .font(.system(size: Style.FontSize.caption, weight: .medium))
          .foregroundStyle(.secondary)
          .lineLimit(1)
          .fixedSize()
      }
    }
    .padding(.horizontal, 8)
    .frame(width: size.width, height: size.height)
    .modifier(SelectionBackground(selected: selected, motion: motion))
    .modifier(
      SwitcherCellBehavior(
        entry: entry, selected: selected, open: open, hover: hover, actions: actions))
  }
}
