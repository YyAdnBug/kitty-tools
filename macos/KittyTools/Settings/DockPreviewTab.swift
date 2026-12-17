// 设置 › 程序坞预览（第九族，2026-10-22；拍板 A2 A3 D1）。三组：
// 「程序坞预览」——停在图标上时弹出（2026-12-14，默认开）、停多久再弹出、按 ⌘Tab 时也显示，页脚说怎么用；
// 「切换窗口」（2026-12-14 窗口切换器，WindowSwitcher）——两个快捷键（默认 ⌥Tab、⌥`）、「换掉系统的 ⌘Tab」（默认关；打开时
//   上一组的「按 ⌘Tab 时也显示」不列，AppDelegate.applyCommandTab）、「外观与窗口 ›」推进子页（2026-12-15，WindowSwitcherPage：
//   大小、显示在、松开后、排序、列哪些、不列的 App），一句怎么用；清掉快捷键就是不用它；
// 「权限」——辅助功能（缺了不能用）、屏幕录制（缺了只列标题、没有缩略图），PluginPermissionSection（插件页改版 C2：缺的时候
//   排到最上面）；这台 Mac 上有私有接口取不到时，组下面橙字说少了什么（别的桌面上的窗口不列、切窗口可能不准）；
// 最后「关于这个插件」（后台、同步、移除）。
// 第一组里另有「停多久再弹出」（2026-11-06 用户要的，Prefs.dockPreviewDelay，默认 0.4 秒）和「按 ⌘Tab 时也显示」
// （2026-11-06 拍板 C2，Prefs.dockPreviewCmdTab，默认开）、「点图标收起前台 App」（issue #75，Prefs.dockPreviewClickHide，默认关）
// 和它的「收起方式」（隐藏 / 最小化，Prefs.dockPreviewClickStyle，默认隐藏）、「有多扇窗口时」全部收起 / 只收最前面的
// （只在最小化时列出）/ 不收（Prefs.dockPreviewClickMultiple，默认全部收起），这两行开关关着时变灰；功能关着时都变灰。
// 程序坞预览那一组的缩略图大小、列哪些窗口还是定死的（拍板 C1 C5）。页头画在自己的 NavigationStack 里（家族色青），推进子页时一起换掉。
// 页头下面钉着一块演示（2026-12-17「设置的演示」第 1 批，DockPreviewDemo）：打开先演停在图标上和切换窗口，停在哪一行演哪一段；
// 「收起方式」是两张缩略图（隐藏 / 最小化）。

import SwiftUI

struct DockPreviewTab: View {
  /// 设置窗重新当 key 时 +1：「权限」组重查（从系统设置授权回来）
  @State private var accessChecks = 0
  @AppStorage(Prefs.dockPreviewDelay) private var delay = 400
  @AppStorage(Prefs.dockPreviewCmdTab) private var cmdTab = true
  @AppStorage(Prefs.dockPreviewHover) private var hover = true
  @AppStorage(Prefs.dockPreviewReplaceCmdTab) private var replaceCmdTab = false
  @Environment(HotKeyCenter.self) private var center: HotKeyCenter?
  /// 「切换窗口」那一节的「新」（0.11.1，WhatsNew）
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?
  @AppStorage(Prefs.dockPreviewClickHide) private var clickHide = false
  @AppStorage(Prefs.dockPreviewClickStyle) private var clickStyle = DockClick.Style.hide.rawValue
  @AppStorage(Prefs.dockPreviewClickMultiple) private var clickMultiple = DockClick.Multiple.all
    .rawValue
  /// 取不到的私有接口（截图自检传固定的；正常是 nil = 现问）
  var missing: [String]?

  @AppStorage(Prefs.dockPreviewSwitcherSize) private var switcherSize = SwitcherOptions.Size.auto
  @AppStorage(Prefs.dockPreviewSwitcherLook) private var switcherLook = SwitcherOptions.Look
    .thumbnails
  /// 页头下面那块演示（「设置的演示」第 1 批，DockPreviewDemo）
  @State private var demo = DockPreviewDemoFocus()

  var body: some View {
    // 截图自检单独画这一页时没有导航状态：给一个自己的栈
    if let navigation {
      NavigationStack(path: Bindable(navigation).path) { page }
    } else {
      NavigationStack { page }
    }
  }

  private var page: some View {
    VStack(spacing: 0) {
      PageHeader(page: .dockPreview)
      DockPreviewDemo()
        .padding(.horizontal, 20)
        .padding(.top, 10)
        .gatedPreview(by: .dockPreview)
      // 从系统设置授权回来，设置窗重新当 key 时重查「权限」组（同通用页；只认设置窗自己，F3）
      form.onSettingsBecameKey { accessChecks += 1 }
    }
    .environment(demo)
    .onAppear { demo.play(DockPreviewDemoScene.tour) }
    // 改了一行：不停在那一行上时也演一遍
    .onChange(of: hover) { demo.changed(.hover) }
    .onChange(of: delay) { demo.changed(.hover) }
    .onChange(of: cmdTab) { demo.changed(.cmdTab) }
    .onChange(of: clickHide) { demo.changed(.click) }
    .onChange(of: clickStyle) { demo.changed(.click) }
    .onChange(of: clickMultiple) { demo.changed(.click) }
    .onChange(of: replaceCmdTab) { demo.changed(.switcher) }
    .navigationTitle(SettingsPage.dockPreview.title)
    .navigationDestination(for: String.self) { route in
      Group {
        if SettingsSubpage(route: route) == .dockPreviewSwitcher { WindowSwitcherPage() }
      }
    }
  }

  private var form: some View {
    Form {
      permissions(at: .top)
      Section {
        Toggle(isOn: $hover) {
          Text("停在图标上时弹出")
          Text("关掉后只用下面的切换窗口")
        }
        .gated(by: .dockPreview)
        .demoHover(DockPreviewDemoScene.hover)
        .settingsAnchor(.dockPreviewHover)
        SettingRow(
          title: "停多久再弹出",
          info: "鼠标在程序坞的图标上停这么久才弹出，弹出后移到别的图标上马上换。点一张切到那扇窗口，悬停时点左上角的 ✕ 关掉它。最小化的、隐藏的和别的桌面上的窗口也列出来。"
        ) {
          Picker("停多久再弹出", selection: $delay) {
            ForEach(Prefs.dockPreviewDelayChoices, id: \.self) { milliseconds in
              Text(Self.title(milliseconds)).tag(milliseconds)
            }
          }
        }
        .gated(by: .dockPreview)
        .disabled(!hover)
        .demoHover(DockPreviewDemoScene.hover)
        .settingsAnchor(.dockPreviewDelay)
        if !replaceCmdTab {
          Toggle(isOn: $cmdTab) {
            Text("按 ⌘Tab 时也显示")
            Text("切换 App 时，在切换器上方显示选中那个 App 的窗口")
          }
          .gated(by: .dockPreview)
          .demoHover(DockPreviewDemoScene.cmdTab)
          .settingsAnchor(.dockPreviewCmdTab)
        }
        Toggle(isOn: $clickHide) {
          Text("点图标收起前台 App")
          Text("点已经在前台的 App 的图标就把它收起来，再点一下回来")
        }
        .gated(by: .dockPreview)
        .demoHover(DockPreviewDemoScene.click)
        .settingsAnchor(.dockPreviewClickHide)
        // 导入的文件写了认不出的值时显示成隐藏（同 DockClick.style）
        ThumbnailRow(
          title: "收起方式",
          caption: minimizes ? "窗口缩进程序坞，只收当前桌面上的" : "没有动画，别的桌面上的窗口也一起收",
          options: [DockClick.Style.hide, .minimize],
          name: { $0 == .minimize ? String(localized: "最小化") : String(localized: "隐藏") },
          selection: Binding {
            DockClick.Style(rawValue: clickStyle) ?? .hide
          } set: {
            clickStyle = $0.rawValue
          }
        ) { DockClickStyleThumbnail(style: $0) }
        .gated(by: .dockPreview)
        .disabled(!clickHide)
        .demoHover(DockPreviewDemoScene.click)
        .settingsAnchor(.dockPreviewClickStyle)
        // 「只收最前面的」只有最小化做得到（隐藏是整个 App 一起藏），隐藏时不列、存着它也显示成全部收起（同 DockClick.frontOnly）
        Picker(selection: multipleSelection) {
          Text("全部收起").tag(DockClick.Multiple.all)
          if minimizes {
            Text("只收最前面的").tag(DockClick.Multiple.front)
          }
          Text("不收").tag(DockClick.Multiple.ignore)
        } label: {
          Text("有多扇窗口时")
          if multipleSelection.wrappedValue == .front {
            Text("双击收起全部")
          } else if multipleSelection.wrappedValue == .ignore {
            Text("只有一扇窗口的 App 才收")
          }
        }
        .gated(by: .dockPreview)
        .disabled(!clickHide)
        .demoHover(DockPreviewDemoScene.click)
        .settingsAnchor(.dockPreviewClickMultiple)
      } header: {
        Text("程序坞预览")
      }
      // 窗口切换器（2026-12-14）：快捷键就是开关，清掉就不用
      Section {
        if let center {
          HotKeyRow(target: .global(.windowSwitcher), center: center)
            .demoHover(DockPreviewDemoScene.switcher)
          HotKeyRow(target: .global(.windowSwitcherApp), center: center)
            .demoHover(DockPreviewDemoScene.switcher)
        }
        Toggle(isOn: $replaceCmdTab) {
          Text("换掉系统的 ⌘Tab")
          if WindowServer.canReplaceCommandTab {
            Text("⌘Tab 也打开这个切换器；退出 Kitty Tools 时还给系统")
          } else {
            Text("这台 Mac 上用不了")
          }
        }
        .disabled(!WindowServer.canReplaceCommandTab)
        .demoHover(DockPreviewDemoScene.switcher)
        .settingsAnchor(.dockPreviewReplaceCmdTab)
        SettingsPushRow(
          subpage: .dockPreviewSwitcher,
          isNew: navigation.map { SettingsItem.subpageIsNew(.dockPreviewSwitcher, fresh: $0.fresh) }
            ?? false,
          value: WindowSwitcherPage.status(look: switcherLook, size: switcherSize)
        ) {
          navigation?.path = [SettingsSubpage.dockPreviewSwitcher.route]
        }
        .demoHover(DockPreviewDemoScene.switcher)
      } header: {
        NewTitle("切换窗口", page: .dockPreview, fresh: navigation?.fresh ?? [])
      } footer: {
        SectionFootnote(
          "按住修饰键连按 Tab 挑一扇窗口，松开就切过去。W 关掉、M 最小化、Q 退出 App、H 隐藏 App、F 全屏、1–9 直接切到第几张、/ 搜索，Esc 不切。")
      }
      .gated(by: .dockPreview)
      .settingsAnchor(.dockPreviewSwitcher)
      permissions(at: .bottom)
      PluginAboutSection(plugin: .dockPreview)
    }
    .formStyle(.grouped)
    .settingsScrollTarget()
  }

  private var minimizes: Bool { DockClick.Style(rawValue: clickStyle) == .minimize }

  /// 「有多扇窗口时」：认不出的值按全部收起；隐藏时「只收最前面的」也按全部收起
  private var multipleSelection: Binding<DockClick.Multiple> {
    Binding {
      let value = DockClick.Multiple(rawValue: clickMultiple) ?? .all
      return value == .front && !minimizes ? .all : value
    } set: {
      clickMultiple = $0.rawValue
    }
  }

  /// 「权限」组（Shell/Plugin.swift 的声明：辅助功能、屏幕录制）；缺授权时画在最上面（插件页改版 C2）。页脚：这台 Mac 上
  /// 取不到的私有接口
  private func permissions(at placement: PluginPermissionPlacement) -> some View {
    PluginPermissionSection(
      plugin: .dockPreview, at: placement, checks: accessChecks,
      // 截图自检（给了 missing）不查宿主的授权，按给了画
      granted: missing == nil ? nil : { _ in true }
    ) {
      let missing = missing ?? WindowServer.missing
      if !missing.isEmpty {
        // 接口名普通人看不懂：说后果，名字放在悬停提示里
        Text("这台 Mac 上有的系统接口用不了：\(WindowServer.consequences(of: missing).joinedAsClauses())。")
          .font(.caption)
          .foregroundStyle(Color(nsColor: .systemOrange))
          .frame(maxWidth: .infinity, alignment: .leading)
          .padding(.horizontal, 10)
          .help(missing.joinedAsList())
      }
    }
  }

  /// 「0.4 秒」「1 秒」
  static func title(_ milliseconds: Int) -> String {
    let seconds = (Double(milliseconds) / 1000).formatted(.number.precision(.fractionLength(0...1)))
    return String(
      localized: "dockPreview.seconds", defaultValue: "\(seconds) 秒", comment: "程序坞预览停多久再弹出：0.4 秒")
  }
}
