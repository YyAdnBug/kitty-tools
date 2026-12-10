// 剪贴板条目的按下手势：列表的行（ClipboardPanelView 的 ClipListRow）和卡片样式的卡（ClipShelfView，issue #88）共用一份，
// 2026-12-10 从 ClipListRow 里原样挪出来。
// 整块一个按下手势：拖开 6 pt 起 AppKit 拖放会话（ClipDrag，体检 D3；之后的鼠标事件归它，不改选中，放成了照常收起面板、
// 固定着不收），松手时没拖、挪了不到 6 pt、还在这一块里就算点按（model.click 看松手那个事件的连击数和 ⌘ ⇧；
// ⌃ 单击是右键菜单，不算）。不限按多久、挪 5 pt 照样算点按，同原来的按钮。按着的那一块变暗（同 .plain 按钮按住时的观感），
// 拖出去之后不暗。
// 不用 Button（美化与提速 P1–P2，例外写在 mac-clipboard §5）：每行一个按钮时它们都在键盘焦点链里，行一进一出、一挪位置，
// SwiftUI 就把整个面板的焦点链（每个能拿焦点的东西一个代理视图）重排一遍；焦点一直在搜索框、Tab 被拿去开筛选面板，
// 本来也走不到行上。也不用 onTapGesture：按住 0.75 s 以上、挪 5 pt 再松手都不算点，按下不变暗。
// 面板不是 key 时（固定着点过别的 App、点过 ⌘Y 大卡）第一下就生效，同原来的按钮（first mouse：allowsWindowActivationEvents）

import AppKit
import SwiftUI

struct ClipPress: ViewModifier {
  let item: ClipItem
  let form: ContentForm?
  let model: ClipboardPanelModel
  /// 松手时还在这一块里才算点按：列表的行只看高（随透镜开合变；行不知道自己多宽，宽给 .infinity），卡片是定宽定高
  let bounds: CGSize
  /// 这一下按着没有、已经起了拖放会话没有（手势结束或被 AppKit 接走后自动复位）
  @GestureState private var press = Press()

  struct Press: Equatable {
    var isDown = false
    var isDragging = false
  }

  /// 拖开这么远起拖放会话；挪得比它少松手算点按
  static let dragDistance: CGFloat = 6

  static func distance(_ translation: CGSize) -> CGFloat {
    (translation.width * translation.width + translation.height * translation.height).squareRoot()
  }

  func body(content: Content) -> some View {
    content
      .opacity(press.isDown && !press.isDragging ? 0.75 : 1)
      .gesture(
        DragGesture(minimumDistance: 0)
          .updating($press) { value, state, _ in
            state.isDown = true
            guard !state.isDragging, Self.distance(value.translation) >= Self.dragDistance
            else { return }
            state.isDragging = true
            ClipDrag.begin(
              model.dragItems(for: item),
              previews: [ClipDrag.preview(item, form: form, images: model.store.images)]
            ) { [model] in if !model.isPinned { model.hidePanel() } }
          }
          .onEnded { value in
            guard Self.distance(value.translation) < Self.dragDistance,
              value.location.x >= 0, value.location.y >= 0, value.location.x < bounds.width,
              value.location.y < bounds.height,
              NSApp.currentEvent?.modifierFlags.contains(.control) != true
            else { return }
            model.click(item)
          }
      )
      .allowsWindowActivationEvents()
  }
}
