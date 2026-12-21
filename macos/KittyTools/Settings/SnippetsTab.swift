// 设置 › 片段（2026-12-05，片段从剪贴板里分出来成了单独的功能，PLAN §10「片段开关」；2026-12-21 起是插件，从 设置 › 插件 推进来，
// PLAN §10「设置删演示、片段改插件」）：第一组「片段」的快捷键；「关键词」一组是
// 打关键词展开片段（开关、设了关键词的片段、去授权、新建片段…，SnippetExpandSection，原来在剪贴板页）；「高级…」里是
// 「在这些 App 里不展开片段」（SnippetExcludedSection，原来在剪贴板的「高级…」）。偏好键照旧是 clipboardSnippet…（不改名：
// 改了会丢用户设的值，导出文件、同步里也认不得）。片段本身在剪贴板面板里管（剪贴板关着时面板里只剩片段）。最后「关于这个插件」
// （后台、同步、移除）。打关键词展开要的辅助功能只在那个开关开着时才要，「去授权」照旧挂在关键词那一组里（同访达右键的 ⌘X）。
import SwiftUI

struct SnippetsTab: View {
  let store: ClipboardStore
  /// 片段展开（设置页里刷新授权时让它重建拦截）；截图自检传 nil
  var expander: SnippetExpander?
  /// 截图自检直接画「高级…」表单（sheet 画不进屏外截图）
  var drawsAdvanced = false
  /// 新建 / 编辑一条片段：AppDelegate 打开面板里的编辑框（产品体检 B4）
  var editSnippet: (UUID?) -> Void = { _ in }

  var body: some View {
    form
      .advancedSheet(.snippets, inline: drawsAdvanced) {
        SnippetExcludedSection()
          .gated(by: .snippets)
      }
  }

  private var form: some View {
    // 关着时变灰的是展开和新建；「高级…」里那张名单同样
    Form {
      Section {
        // 「片段」的快捷键（默认没设）：跳到快捷键页那一节（产品体检 B5）
        HotKeysLink(feature: .snippets).gated(by: .snippets)
      }
      SnippetExpandSection(store: store, expander: expander, editSnippet: editSnippet)
        .gated(by: .snippets)
      Section {
      } footer: {
        AdvancedButton(page: .snippets)
      }
      PluginAboutSection(plugin: .snippets)
    }
    .formStyle(.grouped)
    .settingsScrollTarget()
  }
}
