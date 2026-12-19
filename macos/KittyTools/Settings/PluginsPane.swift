// 插件页和插件介绍页的右边窗格（2026-12-18 右侧窗格推到全部页）：停在一个插件那一行、或者推进到它的介绍页，画它自己那一页
// 现在的样子（各页 *Pane 没停在任何行时的那一张：这个插件用起来是什么样）。没停过任何一行时画列表最上面那一个。
// 不另画一套：画面就是那一页的窗格画面，没添加的插件也照样画（插件页没有功能开关，不变灰）。

import SwiftUI

struct PluginsPane: View {
  /// 停着的插件（Feature.rawValue）；nil = 没停过
  let detail: String?
  let step: Int

  /// 卡片画哪个插件：停着的那个，没停过就是列表最上面那一个
  static func plugin(_ detail: String?) -> Feature? {
    if let detail, let plugin = Feature(rawValue: detail), plugin.isPlugin { return plugin }
    return PluginsPage.groups(added: Feature.enabled).first?.plugins.first
  }

  static func point(detail: String?) -> PanePoint {
    guard let plugin = plugin(detail) else { return PanePoint() }
    return PanePoint(
      title: plugin.page.titleResource,
      note: detail == nil
        ? "停在左边一个插件上，这里画它用起来的样子。" : plugin.blurb(notch: Island.hasHome))
  }

  var body: some View {
    if let plugin = Self.plugin(detail) {
      PaneContent.picture(plugin.page, item: nil, detail: nil, step: step)
    }
  }
}
