// 设置页表单里第一屏以下的几组晚一帧再建（2026-12-15，用户「按理说切换页面应该是很快的」）：SwiftUI 的分组表单不是懒加载，
// 换页时整页每一行都现建、现量（剪贴板页约 160 ms、快捷键页约 250 ms，PLAN §10「设置焕新」末尾）。表单外面挂
// buildsLaterSections()，把看不到的那几组包进 LaterSections：页面先建看得见的、这一帧画出去，下面的等一帧再补。
// 设置窗不在前台时（截图自检也是：屏外窗口不是 key）一次建完，屏外画出来的就是整页；要落到某一行时（搜索、面板直达、
// 功能页的「快捷键 ›」）也一次建完——那边 150 ms 后就滚，晚建的那几组可能还没出来。

import SwiftUI

/// 一页表单里第一屏以下的那几组：表单外面挂了 buildsLaterSections() 时晚一帧建，没挂时照常
struct LaterSections<Content: View>: View {
  @ViewBuilder let content: Content
  @Environment(\.buildsLaterSections) private var builds

  var body: some View {
    if builds { content }
  }
}

extension View {
  /// 挂在分组表单外面：表单里的 LaterSections 等这一帧画出去再建
  func buildsLaterSections() -> some View { modifier(LaterSectionsHost()) }
}

private struct LaterSectionsHost: ViewModifier {
  @Environment(\.appearsActive) private var appearsActive
  /// 截图自检单独画一页时没有导航状态
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?
  @State private var later = false

  /// 要滚到页里某一行（搜索结果、直达、快捷键页的一节）：整页一次建完
  private var lands: Bool { navigation?.highlighted != nil || navigation?.focusedHotKeys != nil }

  func body(content: Content) -> some View {
    content
      .environment(\.buildsLaterSections, later || !appearsActive || lands)
      .task {
        // ponytail: 等一帧（16 ms，同 SettingsNavigation.pick）：先建的那半页这一帧先提交上屏
        try? await Task.sleep(for: .milliseconds(16))
        later = true
      }
  }
}

extension EnvironmentValues {
  /// 表单里第一屏以下的那几组现在建不建（LaterSectionsHost 写）；没挂的地方是 true
  @Entry var buildsLaterSections = true
}
