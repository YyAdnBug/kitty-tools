// 设置 › 全部插件 › 一个插件的介绍（2026-11-17 插件页改版 A5，PLAN §10「插件页改版」）：没添加的插件点进来看到的那一页，
// 启动器「添加…插件」也带到这里（G1）。页头（色块、名字、一句话）下面：「添加」那一行、能做什么（两三条）、怎么用（一句 +
// 它的全局动作和现在的键，自动列）、要的授权（一项一行，现查这台给没给）、关于（后台、同步）。不放截图（拍板 A5）；
// 看得见的插件（刘海岛、状态屏）最上面一块现成的小预览，一直演，「能做什么」里它演了的那条就不再写（2026-11-27 产品体检 L4）；
// 触控板手势（2026-12-09）、菜单栏收纳（2026-12-11）也放设置页那块演示舞台，只演几个例子，「能做什么」照旧全写。
// 添加了以后这一页留着，那一行换成「已添加」+「打开设置」。声明都在 Shell/Plugin.swift；没有刘海屏的 Mac 上刘海岛换一套说法
// （产品体检 A4，Feature.blurb(notch:) 这几个）。

import SwiftUI

struct PluginIntroPage: View {
  let plugin: Feature
  /// 截图自检给定的：各项授权给没给（nil = 现查）
  var granted: ((Permissions.Kind) -> Bool?)?
  /// 截图自检指定有没有刘海；nil = 看这台 Mac 的屏
  var notch: Bool?
  /// 截图自检：小预览不演，停在静止帧
  var stillPreview = false
  @AppStorage private var isAdded: Bool
  @Environment(\.dismiss) private var dismiss
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?
  /// 设置窗重新当 key 时重查授权（从系统设置回来）
  @State private var checks = 0
  /// 刘海岛那块舞台演哪一幕（同设置页的悬停预览，这里一进来就一直演）
  @State private var previewFocus = PreviewFocus()
  /// 触控板手势那块舞台：一进来就把那一轮一直轮着演
  @State private var gestureFocus = GestureDemoFocus()
  /// 菜单栏收纳那块舞台：同上
  @State private var tidyFocus = MenuBarTidyDemoFocus()
  @State private var dockFocus = DockPreviewDemoFocus()
  /// 提醒、启动台那两块舞台（「设置的演示」第 8 批）：同上
  @State private var remindersFocus = RemindersDemoFocus()
  @State private var launchpadFocus = LaunchpadDemoFocus()
  /// 访达右键、保持唤醒、转文字、睡眠关蓝牙、平滑滚动、App 快捷键、键位映射（「设置的演示」第 9 批）：同上
  @State private var finderFocus = FinderMenuDemoFocus()
  @State private var awakeFocus = KeepAwakeDemoFocus()
  @State private var transcribeFocus = TranscribeDemoFocus()
  @State private var bluetoothFocus = BluetoothSnoozeDemoFocus()
  @State private var smoothFocus = SmoothScrollDemoFocus()
  @State private var shortcutsFocus = AppShortcutsDemoFocus()
  @State private var remapFocus = KeyRemappingDemoFocus()
  /// 便签（「设置的演示」最后一批）：同上
  @State private var notesFocus = NotesDemoFocus()
  /// 窗口布局（2026-12-19）：同上
  @State private var layoutFocus = WindowLayoutDemoFocus()

  init(
    plugin: Feature, granted: ((Permissions.Kind) -> Bool?)? = nil, notch: Bool? = nil,
    stillPreview: Bool = false
  ) {
    self.plugin = plugin
    self.granted = granted
    self.notch = notch
    self.stillPreview = stillPreview
    _isAdded = AppStorage(wrappedValue: plugin.defaultOn, plugin.prefsKey)
  }

  /// 它的全局动作（快捷键页里归它的那几个）
  private var actions: [HotKeyAction] { HotKeyAction.allCases.filter { $0.feature == plugin } }

  var body: some View {
    let notch = notch ?? Island.hasHome
    VStack(spacing: 0) {
      DetailHeader(
        title: plugin.page.titleResource, status: plugin.blurb(notch: notch), showsIcon: true
      ) {
        KindTile(symbol: plugin.page.symbol, color: plugin.page.color, size: 40)
      }
      Form {
        if Self.previewed.contains(plugin) { Section { preview } }
        Section {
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
        Section("能做什么") {
          ForEach(Array(plugin.pluginPoints(notch: notch).enumerated()), id: \.offset) { _, point in
            Text(plain: point)
          }
        }
        Section("怎么用") {
          if let howTo = plugin.pluginHowTo(notch: notch) { Text(plain: howTo) }
          // 窗口布局：别的摆窗口工具也在跑时先说一声（同一个组合两边都会响；不写它的名字）
          if plugin == .windowLayout, WindowLayout.otherManagerRunning {
            Text("另一个摆窗口的工具也在运行，同样的快捷键两边都会响；在那边关掉或改掉这些键")
              .foregroundStyle(.orange)
          }
          ForEach(actions, id: \.self) { action in
            LabeledContent(action.title) {
              if let hotKey = action.hotKey {
                KeyCombo(hotKey.display)
              } else {
                Text("未设置").foregroundStyle(.tertiary)
              }
            }
          }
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
        Section("关于") {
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
      .formStyle(.grouped)
    }
    .navigationTitle(plugin.title)
    .toolbar { SettingsBackButton { dismiss() } }
    .onSettingsBecameKey { checks += 1 }
  }

  /// 有演示的插件：都是设置页的演示舞台（2026-12-17 D8 起全部插件都有；新插件要同时加进来，
  /// SettingsDemosTests.everyPluginIntroHasDemo 查）
  static let previewed: Set<Feature> = [
    .island, .statusScreen, .trackpadGestures, .menuBarTidy, .dockPreview, .reminders, .launchpad,
    .finderMenu, .keepAwake, .transcribe, .bluetoothSnooze, .smoothScroll, .appShortcuts,
    .keyRemapping, .notes, .windowLayout,
  ]

  /// 最上面的小预览：只用现成的——刘海岛是设置页的悬停舞台（点刘海打开那一幕），状态屏是改状态时那块缩小的告示（自带的
  /// 「马上回来」）。减弱动态效果、设置窗不在前面时两块都停在静止帧；离开这一页就跟着视图放掉（表情的帧、摆出来的岛）
  @ViewBuilder private var preview: some View {
    switch plugin {
    case .island:
      PreviewStage(still: .notchClick, notch: notch)
        .environment(previewFocus)
        .onAppear { if !stillPreview { previewFocus.enter(.notchClick) } }
    case .statusScreen:
      // 和刘海岛的舞台一样高（120），居中：整行宽的话有三百多点高
      StatusPreview(
        preset: StatusPreset.builtIn.first { $0.id == "back" } ?? StatusPreset.builtIn[0],
        animated: !stillPreview
      )
      .frame(height: PreviewStage.height)
      .frame(maxWidth: .infinity)
    case .trackpadGestures:
      // 设置页那块演示舞台，照一组例子演（还没添加，没有设了的手势）
      TrackpadGesturesDemo(sample: true)
        .environment(gestureFocus)
        .onAppear { if !stillPreview { gestureFocus.play(GestureDemoScene.tour, loops: true) } }
    case .menuBarTidy:
      // 设置页那块演示舞台：收起、点小箭头、自动收回、麦克风（15–26 没有）一直轮着
      MenuBarTidyDemo(notch: notch)
        .environment(tidyFocus)
        .onAppear {
          if !stillPreview {
            tidyFocus.play(
              MenuBarTidyDemoScene.sample(capture: !MenuBarTidy.usesDividers), loops: true)
          }
        }
    case .dockPreview:
      // 设置页那块演示舞台：停在图标上弹出窗口、切换窗口，一直轮着
      DockPreviewDemo()
        .environment(dockFocus)
        .onAppear { if !stillPreview { dockFocus.play(DockPreviewDemoScene.tour, loops: true) } }
    case .reminders:
      // 设置页那块演示舞台（照示例提醒）：到点从刘海弹出、「稍后」、专注模式，一直轮着
      RemindersDemo(reminders: [], islandAdded: true)
        .environment(remindersFocus)
        .onAppear {
          if !stillPreview { remindersFocus.play([.list, .snooze, .focus], loops: true) }
        }
    case .launchpad:
      // 设置页那块演示舞台：捏合打开、几列几行、常用那一排、程序坞图标，一直轮着
      LaunchpadDemo()
        .environment(launchpadFocus)
        .onAppear {
          if !stillPreview { launchpadFocus.play(LaunchpadDemoScene.sample, loops: true) }
        }
    default:
      pluginStage
    }
  }

  /// 第 9 批的七块和最后一批的便签：都是设置页那块演示舞台，照一组例子一直轮着演（名单、偏好照这台 Mac 现在的）
  @ViewBuilder private var pluginStage: some View {
    switch plugin {
    case .finderMenu:
      FinderMenuDemo(
        folders: Self.stored(Prefs.finderTransferFolders) ?? Prefs.finderTransferDefault,
        apps: (Self.stored(Prefs.finderOpenWithApps) ?? Prefs.finderOpenWithDefault).filter {
          NSWorkspace.shared.urlForApplication(withBundleIdentifier: $0) != nil
        }
      )
      .environment(finderFocus)
      .onAppear { if !stillPreview { finderFocus.play(FinderMenuDemoScene.sample, loops: true) } }
    case .keepAwake:
      // 开一段 1 小时（同设置页「开始」的默认那一档）、屏幕也不熄、按时段（当成开着）
      KeepAwakeDemo(preset: 1, apps: [], sample: true)
        .environment(awakeFocus)
        .onAppear { if !stillPreview { awakeFocus.play(KeepAwakeDemoScene.sample, loops: true) } }
    case .transcribe:
      TranscribeDemo(sample: true)
        .environment(transcribeFocus)
        .onAppear {
          if !stillPreview { transcribeFocus.play(TranscribeDemoScene.sample, loops: true) }
        }
    case .bluetoothSnooze:
      BluetoothSnoozeDemo()
        .environment(bluetoothFocus)
        .onAppear {
          if !stillPreview { bluetoothFocus.play(BluetoothSnoozeDemoScene.tour, loops: true) }
        }
    case .smoothScroll:
      SmoothScrollDemo()
        .environment(smoothFocus)
        .onAppear { if !stillPreview { smoothFocus.play([.scroll], loops: true) } }
    case .appShortcuts:
      AppShortcutsDemo()
        .environment(shortcutsFocus)
        .onAppear { if !stillPreview { shortcutsFocus.play([.hold], loops: true) } }
    case .keyRemapping:
      // 还没设规则：演例子（Caps Lock → Esc）
      KeyRemappingDemo(rules: [])
        .environment(remapFocus)
        .onAppear {
          if !stillPreview { remapFocus.play(KeyRemappingDemoScene.scenes([]), loops: true) }
        }
    case .notes:
      // 设置页那块演示舞台：快速记一条飞进屏幕边上那叠、Markdown 样式、导出，一直轮着
      NotesDemo()
        .environment(notesFocus)
        .onAppear {
          if !stillPreview { notesFocus.play([.keys, .markdown, .exportMarkdown], loops: true) }
        }
    case .windowLayout:
      // 设置页那块演示舞台：居中、半屏、四分之一、三分之一、最大化、还原，一直轮着
      WindowLayoutDemo()
        .environment(layoutFocus)
        .onAppear { if !stillPreview { layoutFocus.play([.tour], loops: true) } }
    default:
      EmptyView()
    }
  }

  /// 偏好里的字符串数组（没存过是 nil）
  private static func stored(_ key: String) -> [String]? {
    UserDefaults.standard.stringArray(forKey: key)
  }
}
