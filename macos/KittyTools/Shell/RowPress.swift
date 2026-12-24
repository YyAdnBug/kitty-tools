// 面板里一行 / 一张卡的按下手势，点按和拖出去是同一下：剪贴板的条目（ClipPress）、启动器的文件行（issue #114）共用。
// 拖开 6 pt 时调一次 drag（在里面起 AppKit 拖放会话，ClipDrag；之后的鼠标事件归它），松手时没拖、挪了不到 6 pt、
// 还在这一块里就算点按（click 里看松手那个事件的连击数和 ⌘ ⇧；⌃ 单击是右键菜单，不算）。不限按多久、挪 5 pt 照样算点按，
// 同按钮。按着的那一块变暗（同 .plain 按钮按住时的观感），拖出去之后不暗。
// 不用 Button：按钮把按下整个接走，拖不出去。也不用 onTapGesture：按住 0.75 s 以上、挪 5 pt 再松手都不算点，按下不变暗。
// 用它的地方自己补读屏的「按钮」特征和「按下」动作（Button 自带的那两样）。
// 面板不是 key 时（固定着点过别的 App、点过 ⌘Y 大卡）第一下就生效，同按钮（first mouse：allowsWindowActivationEvents）

import AppKit
import SwiftUI

struct RowPress: ViewModifier {
  /// 松手时还在这一块里才算点按：列表的行只看高（行不知道自己多宽，宽给 .infinity），卡片是定宽定高
  let bounds: CGSize
  let drag: () -> Void
  let click: () -> Void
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
            drag()
          }
          .onEnded { value in
            guard Self.distance(value.translation) < Self.dragDistance,
              value.location.x >= 0, value.location.y >= 0, value.location.x < bounds.width,
              value.location.y < bounds.height,
              NSApp.currentEvent?.modifierFlags.contains(.control) != true
            else { return }
            click()
          }
      )
      .allowsWindowActivationEvents()
  }
}
