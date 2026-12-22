// 剪贴板面板的状态栏两半：列表样式的底栏（ClipboardPanelView.bottomBar）和卡片样式的顶栏（ClipShelfView）同一份，
// 2026-12-10（issue #88）从 ClipboardPanelView 原样挪出来。
// 左边 ClipBarStatus：（已暂停记录）条数 / 就地提示 / 多选动词 / 按住 ⌥、⌘ 的替代动作；右边 ClipBarControls：
// 粘贴 ↩ · 操作 ⌘K ｜ 齿轮 图钉。字号、颜色、按钮样式由外面那一条给（12 pt、secondary、.plain）。

import SwiftUI

enum ClipBar {
  /// ⌘K 里搜不到时说什么（第一级 / 「转换 ›」/「移到收藏夹 ›」）
  static func actionsEmptyText(_ model: ClipboardPanelModel) -> LocalizedStringResource {
    switch model.actionSubmenu {
    case nil: "没有匹配的操作"
    case ClipboardPanelModel.transformMenu: "没有匹配的转换"
    default: "没有匹配的收藏夹"
    }
  }

  /// 左边现在显示哪一种（换的时候 blurReplace、外面按它 .id）
  static func state(model: ClipboardPanelModel, count: Int, shownKeys: EventModifiers) -> String {
    if let toast = model.toast { return "toast \(toast)" }
    if !model.multiSelection.isEmpty { return "multi" }
    if count > 0, shownKeys.contains(.option) { return "option" }
    if count > 0, shownKeys.contains(.command) { return "command" }
    return "count"
  }

  /// 「动词 键帽」；primary：↩ 是品牌粉实心键帽（主按钮）；leadingKey：键帽在前（按住修饰键时的替代动作）；
  /// danger：删除这类，动词用危险色（mac-whisker §3「危险色」）
  static func hint(
    _ title: LocalizedStringResource, key: String, primary: Bool = false, leadingKey: Bool = false,
    danger: Bool = false
  ) -> some View {
    HStack(spacing: 6) {
      if leadingKey { KeyCap(key) }
      // 一行：英文的动词长，挤的时候截断，别从词中间折成两行
      Text(title).lineLimit(1)
        .foregroundStyle(danger ? AnyShapeStyle(Style.danger) : AnyShapeStyle(.primary))
      if !leadingKey {
        KeyCap(key, primary: primary)
      }
    }
    .contentShape(.rect)
  }
}

/// 状态栏左边：提示 / 多选动词 / 按住修饰键的替代动作 / 条数
struct ClipBarStatus: View {
  @Bindable var model: ClipboardPanelModel
  let count: Int
  let shownKeys: EventModifiers
  /// 面板根视图的坐标系名字：多选「收藏夹…」按钮报自己的左缘（收藏夹列表锚在它上方）
  let space: String
  @Binding var groupsButtonX: CGFloat
  /// 默认粘贴为纯文本：按住 ⌥ 的提示跟着换名字
  @AppStorage(Prefs.clipboardPastePlain) private var pastesPlain = false
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  var body: some View {
    if let toast = model.toast {
      BarNoticeView(notice: toast, undo: model.undoDelete) {
        model.openSetting(.clipboardBlockSensitive)
      }
    } else if !model.multiSelection.isEmpty {
      multiSelectVerbs
    } else if count > 0, shownKeys.contains(.option) {
      Button {
        model.pasteSelection(plainText: !pastesPlain)
      } label: {
        ClipBar.hint(model.alternatePasteTitle, key: "⌥↩", leadingKey: true)
      }
    } else if count > 0, shownKeys.contains(.command) {
      HStack(spacing: 12) {
        Button(action: { model.copySelection() }) {
          ClipBar.hint("仅复制", key: "⌘↩", leadingKey: true)
        }
        Text("·").foregroundStyle(.tertiary)
        HStack(spacing: 6) {
          KeyCap("⌘1–9")
          Text("直接粘贴")
        }
      }
    } else {
      HStack(spacing: 8) {
        // 菜单栏「暂停记录剪贴板」开着（D4）：复制的东西不会出现在这里，说一声
        if model.isRecordingPaused {
          Label("已暂停记录", systemImage: "pause.circle")
          Text("·").foregroundStyle(.tertiary)
        }
        // 换字只淡入淡出、不用 numericText / interpolate：那两种每变一次都逐帧重画变形、带模糊的字，画出来的字形位图
        // 留在系统的字形缓存里不还，用得越多常驻内存越高（2026-12-09 泄漏探针，mac-whisker §8）
        Text(countText)
          .contentTransition(.opacity)
          .animation(Style.Motion.snap.animation(reduced: reduceMotion), value: count)
      }
    }
  }

  /// 多选时：一排「动词 + 键帽」按钮；对象是勾选项里看得见的（model.targets，搜索 / 筛选换了列表后不算看不见的）。
  /// 「收藏夹…」打开收藏夹列表（ActionMenu，和 ⌘K 的「移到收藏夹」子列表同一份）
  @ViewBuilder private var multiSelectVerbs: some View {
    let items = model.targets
    let ids = Set(items.map(\.id))
    HStack(spacing: 12) {
      // 实在放不下时先截它（勾选标记看得见选了哪些），动词不截
      Text("已选 \(items.count) 条").lineLimit(1).layoutPriority(-1)
      Button(action: { model.pasteSelection() }) {
        ClipBar.hint(ClipboardPanelModel.PasteMode(items).verb, key: "↩", primary: true)
      }
      // 收藏、收藏夹是剪贴板的：只剩片段时没有（2026-12-05）
      if model.showsHistory {
        Button(action: { model.toggleFavorite(ids) }) {
          ClipBar.hint(items.allSatisfy(\.favorite) ? "取消收藏" : "收藏", key: "⌘D")
        }
        Button {
          model.palette = model.palette == .groups ? nil : .groups
        } label: {
          Text("收藏夹…").foregroundStyle(.primary).contentShape(.rect)
        }
        .onGeometryChange(for: CGFloat.self) {
          $0.frame(in: .named(space)).minX
        } action: {
          groupsButtonX = $0
        }
        .accessibilityAddTraits(model.palette == .groups ? .isSelected : [])
      }
      Button(action: { model.delete(ids) }) { ClipBar.hint("删除", key: "⌘⌫", danger: true) }
      Button(action: { model.multiSelection = [] }) { ClipBar.hint("取消", key: "Esc") }
    }
  }

  private var countText: LocalizedStringResource {
    let total = model.totalCount
    return count == total ? "\(total) 条" : "\(count) / \(total) 条"
  }
}

/// 状态栏右边：粘贴 ↩ · 操作 ⌘K ｜ 齿轮 图钉（没有条目时只有齿轮、图钉）
struct ClipBarControls: View {
  @Bindable var model: ClipboardPanelModel
  let count: Int
  @AppStorage(Prefs.clipboardHideOnUnfocus) private var hideOnUnfocus = true

  var body: some View {
    Group {
      if count > 0 {
        if model.multiSelection.isEmpty {
          Button {
            model.pasteSelection()
          } label: {
            ClipBar.hint("粘贴", key: "↩", primary: true)
          }
          .help("粘贴到当前 App（↩）")
        }
        Button {
          model.palette = model.palette == .actions ? nil : .actions
        } label: {
          ClipBar.hint("操作", key: "⌘K")
        }
        .help(model.cardsLayout ? "全部操作（⌘K）" : "全部操作（⌘K 或 →）")
        Hairline(vertical: true).frame(height: 16)
      }
      // 只剩片段时（剪贴板关着）⌘, 和齿轮去的是 设置 › 片段（AppDelegate 接 openSettings）：照实写（第七轮体检 U10）
      Button(
        model.showsHistory ? "剪贴板设置" : "片段设置", systemImage: "gearshape",
        action: model.openSettings
      )
      .labelStyle(.iconOnly)
      .help(model.showsHistory ? "剪贴板设置（⌘,）" : "片段设置（⌘,）")
      // 固定只管点外面不收起（Esc、⌘W 照样关）；和 ⌘P 同一个开关，底栏就地提示
      Button(
        hideOnUnfocus ? "固定面板" : "取消固定", systemImage: hideOnUnfocus ? "pin" : "pin.fill",
        action: model.togglePinned
      )
      .labelStyle(.iconOnly)
      .foregroundStyle(hideOnUnfocus ? AnyShapeStyle(.secondary) : AnyShapeStyle(Style.brandInk))
      .contentTransition(.symbolEffect(.replace))
      .help(hideOnUnfocus ? "固定面板（⌘P）" : "取消固定（⌘P）")
      .accessibilityAddTraits(hideOnUnfocus ? [] : .isSelected)
    }
    // 对话框开着时右边不接点击：点「粘贴」会收起面板、丢掉对话框里没保存的字，点「操作」会在对话框上面弹 ⌘K
    .disabled(model.dialog != nil)
  }
}

/// 没有条目时的样子（列表和卡片两种样式同一份，Shell/Style 的 EmptyState）：28 pt 符号 + 14 semibold 标题 + 说明 / 品牌粉文字按钮
struct ClipEmptyState: View {
  let model: ClipboardPanelModel

  var body: some View {
    if model.isEmptyGroup {
      EmptyState(symbol: "folder", title: "这个收藏夹还是空的") {
        Text("在别的条目上按 ⌘K，选「移到收藏夹」放进来").foregroundStyle(.secondary)
      }
    } else if model.isFiltered {
      EmptyState(symbol: "magnifyingglass", title: "没有匹配的条目") {
        Button("清除搜索和筛选", action: model.clearSearchAndFilters)
          .buttonStyle(.plain)
          .foregroundStyle(Style.brandInk)
          .pointerStyle(.link)
      }
    } else if model.scope == .favorites {
      EmptyState(symbol: "star", title: "还没有收藏") {
        Text("选中条目按 ⌘D 收藏；收藏不受保留天数影响").foregroundStyle(.secondary)
      }
    } else {
      EmptyState(symbol: "doc.on.clipboard", title: "还没有剪贴板历史") {
        Text("复制的文本、图片和文件会出现在这里").foregroundStyle(.secondary)
      }
    }
  }
}
