// 剪贴板面板的范围标签：全部 · 收藏 · 各个收藏夹（按拖动顺序）· 片段，一排胶囊底的分段（issue #88 S1 先在卡片样式的顶栏做，
// 2026-12-16 起列表样式在设置里开着「搜索框右边显示收藏和收藏夹」时搜索线右边也放这一排，同一个视图）。点一下、⌘← ⌘→、⇧Tab 换；
// 放不下的（从后往前的收藏夹，再放不下整组）收进「更多 ▾」——摆几个由调用方按宽度算好传进来（ClipShelfView.middle）。
// 选中的品牌色字 + 粉底。右键一个标签出「管理收藏夹…」。摆着这一排时范围和收藏夹不变成搜索框里的粉色标签，Tab 筛选面板里
// 也不列（ClipboardPanelModel.tabsShown）。

import SwiftUI

struct ClipTabs: View {
  @Bindable var model: ClipboardPanelModel
  let tabs: [ClipboardPanelModel.ShelfTab]
  /// 摆出来的几个（tabs 的下标）；空的 = 整组收成一个写着当前标签的「全部 ▾」
  let shown: [Int]
  /// 有收进「更多 ▾」的
  let more: Bool
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  var body: some View {
    let current = model.shelfTab
    let hidden = tabs.indices.filter { !shown.contains($0) }.map { tabs[$0] }
    // 整组收起来时按钮上写当前标签（「全部 ▾」），否则写「更多 ▾」
    let moreTitle = shown.isEmpty ? model.title(of: current) : String(localized: "更多")
    return HStack(spacing: ClipShelfView.tabSpacing) {
      ForEach(shown.map { tabs[$0] }, id: \.self) { tab in
        tabButton(tab, on: tab == current)
      }
      if more {
        Menu {
          ForEach(hidden, id: \.self) { tab in
            Toggle(
              model.title(of: tab),
              isOn: Binding(get: { tab == current }, set: { _ in model.selectTab(tab) }))
          }
        } label: {
          // 箭头写在字里：菜单按钮的标签是图标 + 字的话图标被排到前面
          Text(verbatim: "\(moreTitle) ▾").lineLimit(1).frame(maxWidth: 140)
        }
        .menuStyle(.borderlessButton)
        .menuIndicator(.hidden)
        .fixedSize()
        .font(
          .system(
            size: Style.FontSize.body, weight: hidden.contains(current) ? .semibold : .regular)
        )
        .foregroundStyle(hidden.contains(current) ? Style.brandInk : Color.secondary)
        .padding(.horizontal, 9)
        .frame(height: 26)
        .background(
          Capsule().fill(hidden.contains(current) ? Style.brand.opacity(0.14) : .clear))
      }
    }
    .padding(ClipShelfView.segmentPadding / 2)
    .background(Capsule().fill(Style.inputFill))
    .accessibilityElement(children: .contain)
    .accessibilityLabel("范围")
    .animation(Style.Motion.snap.animation(reduced: reduceMotion), value: current)
  }

  private func tabButton(_ tab: ClipboardPanelModel.ShelfTab, on: Bool) -> some View {
    Button {
      model.selectTab(tab)
    } label: {
      HStack(spacing: 5) {
        Image(systemName: ClipShelfView.symbol(of: tab)).font(.system(size: 12))
        Text(model.title(of: tab))
          .font(.system(size: Style.FontSize.body, weight: on ? .semibold : .regular))
          .lineLimit(1)
          .frame(maxWidth: 120)
          .fixedSize(horizontal: true, vertical: false)
      }
      .padding(.horizontal, 11)
      .frame(height: 26)
      .foregroundStyle(on ? Style.brandInk : Color.secondary)
      .background(Capsule().fill(on ? Style.brand.opacity(0.14) : .clear))
      .contentShape(.capsule)
    }
    .buttonStyle(.plain)
    .accessibilityAddTraits(on ? .isSelected : [])
    // 改名、删除、排序都在「管理收藏夹」对话框里（拍板 2：这一排不放「+」，新建从 ⌘K「移到收藏夹 › 新建收藏夹…」）
    .contextMenu {
      Button("管理收藏夹…") { model.dialog = .manageGroups }
    }
  }
}
