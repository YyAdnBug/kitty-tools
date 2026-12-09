// 设置窗里的动效（2026-12-09 设置焕新 A7）：都很短，对标的几家也都只做这几样。
// - 换页只淡入 0.12 s（不位移；侧栏选中照旧瞬时）：`fadesIn()`
// - 推进子页从右边 12 pt 滑进来，0.24 s（settle）：`pushesIn()`，挂在各页 navigationDestination 的内容上；返回照旧瞬时
// - 开关带出的子行展开 0.24 s：开关的 Binding 写 `$x.revealsRows`
// - 快捷键页按下哪个键，那一行闪一下、1.2 s 淡掉：HotKeyRow 里（看 HotKeyCenter.fireCount）
// 减弱动态效果时：淡入照旧（只是透明度），滑入去掉位移，子行直接出来（Style.Motion 的减弱版）。
// 截图自检、设置窗不在前台时不淡不滑（appearsActive 是 false）：屏外画出来的就是停稳的样子。

import SwiftUI

extension View {
  /// 换页：新的一页淡入（挂在随页换 id 的那一层上）
  func fadesIn() -> some View { modifier(Arrival(offset: 0, animation: Style.Curve.fadeIn)) }

  /// 推进子页：从右边 12 pt 滑进来、同时淡入
  func pushesIn() -> some View {
    modifier(Arrival(offset: 12, animation: Style.Motion.settle.curve))
  }
}

private struct Arrival: ViewModifier {
  let offset: CGFloat
  let animation: Animation
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @State private var arrived = false

  func body(content: Content) -> some View {
    let still = arrived || !appearsActive
    content
      .opacity(still ? 1 : 0)
      .offset(x: still || reduceMotion ? 0 : offset)
      .onAppear {
        guard !arrived else { return }
        withAnimation(appearsActive ? animation : nil) { arrived = true }
      }
  }
}

extension Binding where Value == Bool {
  /// 开关带出子行：拨的时候子行 0.24 s 展开 / 收起（减弱动态效果时直接出来）
  var revealsRows: Binding<Bool> { animation(Style.Motion.settle.animation()) }
}
