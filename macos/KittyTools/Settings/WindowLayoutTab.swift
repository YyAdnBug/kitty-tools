// 设置 › 窗口布局（插件，2026-12-19，拍板 W1–W5，PLAN §10「窗口布局」）。页头由 SettingsRoot 画（家族色陶土）。
// 页头下面钉着一块演示（WindowLayoutDemo）：打开先演一遍，停在「快捷键」那一行一直演。三组（缺辅助功能时「权限」在最上面）：
// 「窗口布局」——「快捷键 ›」（十九个动作的录制框只在快捷键页那一节，这里不另放，同各功能页的 HotKeysLink）+ 页脚说还能从哪儿摆；
// 「权限」——辅助功能（PluginPermissionSection；没有它摆不了）；最后「关于这个插件」（后台、同步、移除）。行为在 WindowLayout/。
// 没有别的设置：拍板只要动作和默认键，比例、间隙、重复按切换这些不做。
// 「快捷键 ›」下面按情况多一行（2026-12-19 审查）：别的摆窗口工具也在跑（同一个组合两边都响，橙字，不写它的名字）；
// 旁白开着（只带 ⌃⌥ 的键让给旁白，HotKeyAction.yieldsToVoiceOver）。打开页面、设置窗重新当 key 时看一次。

import SwiftUI

struct WindowLayoutTab: View {
  /// 截图自检传固定的；正常是 nil = 现问
  var trusted: Bool?
  /// 设置窗重新当 key 时 +1：「权限」组重查（从系统设置授权回来）
  @State private var accessChecks = 0
  /// 截图自检摆出那两行（nil = 现看）
  var fixed: (others: Bool, voiceOver: Bool)?
  /// 页头下面那块演示
  @State private var demo = WindowLayoutDemoFocus()
  @State private var others = false
  @State private var voiceOver = false

  var body: some View {
    VStack(spacing: 0) {
      WindowLayoutDemo()
        .padding(.horizontal, 20)
        .padding(.top, 10)
        .gatedPreview(by: .windowLayout)
      form
    }
    .environment(demo)
    .onAppear {
      demo.play([.tour])
      look()
    }
    .onSettingsBecameKey {
      accessChecks += 1
      look()
    }
  }

  private var form: some View {
    Form {
      permissions(at: .top)
      Section {
        // 改键：跳到快捷键页「窗口布局」那一节；停在这一行时舞台一直轮着演
        HotKeysLink(feature: .windowLayout)
          .demoHover(WindowLayoutDemoScene.tour)
          .gated(by: .windowLayout)
          .settingsAnchor(.windowLayoutHotKeys)
        if others {
          Text("另一个摆窗口的工具也在运行，同样的快捷键两边都会响；在那边关掉或改掉这些键")
            .foregroundStyle(.orange)
        }
        if voiceOver {
          Text("旁白开着：只带 ⌃⌥ 的键让给旁白，带 ⌘ 的照常").foregroundStyle(.secondary)
        }
      } header: {
        InfoHeader(
          "窗口布局",
          info:
            "按快捷键把前台 App 当前的窗口摆到半屏、四分之一、三分之一或三分之二，最大化、居中，或挪到上一块 / 下一块屏；摆的时候避开菜单栏和程序坞。「还原窗口」回到第一次摆之前的样子。旁白开着时，只带 ⌃⌥ 的键让给旁白（它的导航也用 ⌃⌥）。"
        )
      } footer: {
        Text("启动器里打「左半」「最大化」，菜单栏、触控板手势和鼠标按键里也能摆")
          .foregroundStyle(.secondary)
      }
      permissions(at: .bottom)
      PluginAboutSection(plugin: .windowLayout)
    }
    .formStyle(.grouped)
    .settingsScrollTarget()
  }

  /// 别的摆窗口工具在不在跑、旁白开没开
  private func look() {
    others = fixed?.others ?? WindowLayout.otherManagerRunning
    voiceOver = fixed?.voiceOver ?? NSWorkspace.shared.isVoiceOverEnabled
  }

  /// 「权限」组（辅助功能）；没给时画在最上面
  private func permissions(at placement: PluginPermissionPlacement) -> some View {
    PluginPermissionSection(
      plugin: .windowLayout, at: placement, checks: accessChecks,
      granted: trusted.map { value in { (_: Permissions.Kind) -> Bool? in value } })
  }
}
