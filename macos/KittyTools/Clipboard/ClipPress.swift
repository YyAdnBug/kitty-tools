// 剪贴板条目的点按和拖出去：列表的行（ClipboardPanelView 的 ClipListRow）和卡片样式的卡（ClipShelfView，issue #88）共用一份。
// 手势本身在 Shell/RowPress.swift（启动器的文件行也用它）；这里只接上点按（model.click）和拖什么（model.dragItems，体检 D3）：
// 拖出去不改选中，放成了照常收起面板、固定着不收。
// 不用 Button 另有一层（美化与提速 P1–P2，例外写在 mac-clipboard §5）：每行一个按钮时它们都在键盘焦点链里，行一进一出、
// 一挪位置，SwiftUI 就把整个面板的焦点链（每个能拿焦点的东西一个代理视图）重排一遍；焦点一直在搜索框、Tab 被拿去开筛选面板，
// 本来也走不到行上

import SwiftUI

struct ClipPress: ViewModifier {
  let item: ClipItem
  let form: ContentForm?
  let model: ClipboardPanelModel
  /// 列表的行高随透镜开合变
  let bounds: CGSize

  func body(content: Content) -> some View {
    content.modifier(
      RowPress(bounds: bounds) {
        ClipDrag.begin(
          model.dragItems(for: item),
          previews: [ClipDrag.preview(item, form: form, images: model.store.images)]
        ) { [model] in if !model.isPinned { model.hidePanel() } }
      } click: {
        model.click(item)
      })
  }
}
