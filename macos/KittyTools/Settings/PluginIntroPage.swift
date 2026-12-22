// 设置 › 全部插件 › 一个插件的介绍（2026-11-17 插件页改版 A5，PLAN §10「插件页改版」）：没添加的插件点进来看到的那一页，
// 启动器「添加…插件」也带到这里（G1）。页头（色块、名字、一句话）下面：一张静态图（PluginPicture）和「添加」那一行、最多三句话
// （能做什么两条、怎么用一句）、设了键的全局动作（自动列，最多 4 个）、要的授权（一项一行，现查这台给没给）、「更多」折着（剩下的一条、
// 剩下的动作、后台、同步）。2026-12-22 界面做减法 B3：原来从头到尾都是文字（拍板 A5 不放截图），看图就懂的不用读；
// 添加了以后这一页留着，那一行换成「已添加」+「打开设置」。声明都在 Shell/Plugin.swift；没有刘海屏的 Mac 上刘海岛换一套说法
// （产品体检 A4，Feature.blurb(notch:) 这几个）。

import SwiftUI

struct PluginIntroPage: View {
  let plugin: Feature
  /// 截图自检给定的：各项授权给没给（nil = 现查）
  var granted: ((Permissions.Kind) -> Bool?)?
  /// 截图自检指定有没有刘海；nil = 看这台 Mac 的屏
  var notch: Bool?
  @AppStorage private var isAdded: Bool
  @Environment(\.dismiss) private var dismiss
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?
  @State private var showsMore: Bool
  /// 设置窗重新当 key 时重查授权（从系统设置回来）
  @State private var checks = 0

  init(
    plugin: Feature, granted: ((Permissions.Kind) -> Bool?)? = nil, notch: Bool? = nil,
    showsMore: Bool = false
  ) {
    _showsMore = State(initialValue: showsMore)
    self.plugin = plugin
    self.granted = granted
    self.notch = notch
    _isAdded = AppStorage(wrappedValue: plugin.defaultOn, plugin.prefsKey)
  }

  /// 它的全局动作（快捷键页里归它的那几个）
  private var actions: [HotKeyAction] { HotKeyAction.allCases.filter { $0.feature == plugin } }

  var body: some View {
    let notch = notch ?? Island.hasHome
    let points = plugin.pluginPoints(notch: notch)
    // 外面只列设了键的前几个（窗口布局有 18 个、菜单栏收纳 5 个都没设），剩下的在「更多」里
    let main = Array(actions.filter { $0.hotKey != nil }.prefix(4))
    VStack(spacing: 0) {
      DetailHeader(
        title: plugin.page.titleResource, status: plugin.blurb(notch: notch), showsIcon: true
      ) {
        KindTile(symbol: plugin.page.symbol, color: plugin.page.color, size: 40)
      }
      Form {
        Section {
          // 分组表单给每行留的边去不掉，图做成卡片里圆角的一块
          PluginPicture(plugin: plugin, notch: notch)
            .clipShape(.rect(cornerRadius: Style.Radius.control, style: .continuous))
          LabeledContent {
            if isAdded {
              Button("打开设置") { navigation?.page = plugin.page }
            } else {
              Button("添加") { PluginsPage.add(plugin, navigation: navigation) }
                .buttonStyle(BrandButtonStyle())
            }
          } label: {
            Text(isAdded ? "已添加" : "这个插件还没添加")
            Text(
              isAdded
                ? "移除在它自己那一页的最下面；移除了设置和数据都留着"
                : "添加了才出现在菜单栏、主界面、快捷键和启动器里")
          }
        }
        Section {
          ForEach(Array(points.prefix(2).enumerated()), id: \.offset) { _, point in
            Text(plain: point)
          }
          if let howTo = plugin.pluginHowTo(notch: notch) { Text(plain: howTo) }
          // 窗口布局：别的摆窗口工具也在跑时先说一声（同一个组合两边都会响；不写它的名字）
          if plugin == .windowLayout, WindowLayout.otherManagerRunning {
            Text("另一个摆窗口的工具也在运行，同样的快捷键两边都会响；在那边关掉或改掉这些键")
              .foregroundStyle(.orange)
          }
          ForEach(main, id: \.self) { row($0) }
        }
        if !plugin.pluginPermissions.isEmpty {
          Section("要的授权") {
            ForEach(Array(plugin.pluginPermissions.enumerated()), id: \.offset) { _, permission in
              PluginPermissionRow(
                permission: permission, granted: (granted ?? { $0.isGranted })(permission.kind))
            }
          }
          .id(checks)
        }
        Section {
          // 不用 DisclosureGroup：独占一节时它把展开的几行叠成一块，副标题也没了
          Button {
            showsMore.toggle()
          } label: {
            HStack {
              Text("更多")
              Spacer()
              Image(systemName: "chevron.right")
                .font(.system(size: Style.FontSize.caption, weight: .semibold))
                .foregroundStyle(.tertiary)
                .rotationEffect(.degrees(showsMore ? 90 : 0))
            }
            .contentShape(.rect)
          }
          .buttonStyle(.plain)
          .accessibilityValue(showsMore ? "已展开" : "已折叠")
          if showsMore {
            ForEach(Array(points.dropFirst(2).enumerated()), id: \.offset) { _, point in
              Text(plain: point)
            }
            ForEach(actions.filter { !main.contains($0) }, id: \.self) { row($0) }
            // 长句写成那一行的副标题（同设置页的说明文字），不挤在右边
            if let background = plugin.pluginBackground {
              LabeledContent {
              } label: {
                Text("后台")
                Text(plain: background)
              }
            }
            LabeledContent {
            } label: {
              Text("同步")
              Text(
                plugin.syncsAddition ? "在一台 Mac 上添加，同步的几台都添加" : "只在这台 Mac 上添加，不跟着同步")
            }
          }
        }
      }
      .formStyle(.grouped)
    }
    .navigationTitle(plugin.title)
    .toolbar { SettingsBackButton { dismiss() } }
    .onSettingsBecameKey { checks += 1 }
  }

  private func row(_ action: HotKeyAction) -> some View {
    LabeledContent(action.title) {
      if let hotKey = action.hotKey {
        KeyCombo(hotKey.display)
      } else {
        Text("未设置").foregroundStyle(.tertiary)
      }
    }
  }
}
