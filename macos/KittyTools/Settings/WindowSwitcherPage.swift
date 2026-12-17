// 设置 › 程序坞预览 › 切换窗口 ›「外观与窗口」（2026-12-15 拍板页 https://claude.ai/artifact/CH6mvPSgZDrQa9mTbeXpFz 全部按推荐，
// 对着 AltTab 的外观 / 控制 / 例外三页；子页的写法同 便签 ›「屏幕边缘」，SubpageForm）。三组：
// 「外观」——样式（缩略图 / App 图标 / 标题列表，第 2 批）、App 图标时「同一个 App 合成一格」、大小（自动 / 小 / 中 / 大）、
//   显示在（鼠标所在 / 前台窗口所在 / 主屏幕）、预览所选窗口（第 3 批；三种样式都行，要屏幕录制授权，没有时不盖）、松开修饰键后（切过去 / 保持开着）、排序；
// 「列哪些窗口」——别的桌面上的、别的屏幕上的、最小化和隐藏的（列出来 / 排在最后 / 不列）、没有窗口的 App；
// 「不列这些 App」——名单（写法同 快捷键 ›「在这些 App 里停用」：AppListRow、「＋ −」、⌫ 删除，从偏好现读再改、写回）；
// 「更多」（第 2 批，拍板 A6「更多自定义」，不占主设置页）——缩略图下面写窗口标题（只在缩略图样式列）、角标、出现前等多久。
// 偏好键和默认值在 Prefs（dockPreviewSwitcher*），切换器每次打开读一次（SwitcherOptions），这页不用通知谁。
// fixedExcluded：截图自检直接摆一份名单，不读不写偏好。

import SwiftUI

struct WindowSwitcherPage: View {
  var fixedExcluded: [String]?
  @AppStorage(Prefs.dockPreviewSwitcherLook) private var look = SwitcherOptions.Look.thumbnails
  @AppStorage(Prefs.dockPreviewSwitcherMerges) private var merges = false
  @AppStorage(Prefs.dockPreviewSwitcherTitles) private var showsTitles = true
  @AppStorage(Prefs.dockPreviewSwitcherBadges) private var showsBadges = true
  @AppStorage(Prefs.dockPreviewSwitcherDelay) private var delay = 0
  @AppStorage(Prefs.dockPreviewSwitcherPreview) private var preview = false
  @AppStorage(Prefs.dockPreviewSwitcherSize) private var size = SwitcherOptions.Size.auto
  @AppStorage(Prefs.dockPreviewSwitcherScreen) private var screen = SwitcherOptions.Screen.mouse
  @AppStorage(Prefs.dockPreviewSwitcherRelease) private var release = SwitcherOptions.Release.focus
  @AppStorage(Prefs.dockPreviewSwitcherOrder) private var order = SwitcherOptions.Order.recent
  @AppStorage(Prefs.dockPreviewSwitcherSpaces) private var otherSpaces = true
  @AppStorage(Prefs.dockPreviewSwitcherScreens) private var otherScreens = true
  @AppStorage(Prefs.dockPreviewSwitcherTucked) private var tucked = SwitcherOptions.Tucked.last
  @AppStorage(Prefs.dockPreviewSwitcherWindowless) private var windowless = false
  @State private var excluded: [String] = []
  @State private var selection: String?

  @State private var demo = SwitcherDemoFocus()

  var body: some View {
    SubpageForm(
      subpage: .dockPreviewSwitcher, status: Self.status(look: look, size: size),
      stage: AnyView(SwitcherDemo().gatedPreview(by: .dockPreview))
    ) {
      Section("外观") {
        // 主样式用整行大卡（「设置的演示」D3）
        ThumbnailRow(
          title: "样式",
          caption: look == .thumbnails ? "每扇窗口一张缩略图" : "不截图，不用屏幕录制授权",
          layout: .largeCards, options: SwitcherOptions.Look.allCases,
          name: { String(localized: $0.title) }, selection: $look
        ) { SwitcherLookCard(look: $0) }
        .demoHover(SwitcherDemoScene.look)
        .settingsAnchor(.dockPreviewSwitcherLook)
        if look == .icons {
          Toggle(isOn: $merges) {
            Text("同一个 App 合成一格")
            Text("按 ` 或 ↓ 在它的窗口里挑")
          }
          .demoHover(SwitcherDemoScene.look)
          .settingsAnchor(.dockPreviewSwitcherMerges)
        }
        ThumbnailRow(
          title: "大小", caption: Self.sizeCaption(size),
          options: [SwitcherOptions.Size.auto, .small, .medium, .large],
          name: { $0 == .auto ? String(localized: "自动") : String(localized: $0.title) },
          selection: $size
        ) { SwitcherSizeThumbnail(size: $0) }
        .demoHover(SwitcherDemoScene.look)
        .settingsAnchor(.dockPreviewSwitcherSize)
        ThumbnailRow(
          title: "显示在", caption: Self.screenCaption(screen),
          options: SwitcherOptions.Screen.allCases, name: Self.screenName, selection: $screen
        ) { SwitcherScreenThumbnail(screen: $0) }
        .demoHover(SwitcherDemoScene.screen)
        .settingsAnchor(.dockPreviewSwitcherScreen)
        Toggle(isOn: $preview) {
          Text("预览所选窗口")
          Text("选中的那扇在原来的位置盖一层图")
        }
        .demoHover(SwitcherDemoScene.preview)
        .settingsAnchor(.dockPreviewSwitcherPreview)
        ThumbnailRow(
          title: "松开修饰键后",
          caption: release == .stay ? "按 ↩ 或点一张才切过去" : "切到选中的窗口",
          options: SwitcherOptions.Release.allCases,
          name: { $0 == .focus ? String(localized: "切过去") : String(localized: "保持开着") },
          selection: $release
        ) { SwitcherReleaseThumbnail(release: $0) }
        .demoHover(SwitcherDemoScene.release)
        .settingsAnchor(.dockPreviewSwitcherRelease)
        Picker(selection: $order) {
          Text("最近用过").tag(SwitcherOptions.Order.recent)
          Text("按 App 分组").tag(SwitcherOptions.Order.app)
        } label: {
          Text("排序")
          if order == .app { Text("同一个 App 的窗口挨在一起") }
        }
        .demoHover(SwitcherDemoScene.order)
        .settingsAnchor(.dockPreviewSwitcherOrder)
      }
      Section("列哪些窗口") {
        Toggle("别的桌面上的", isOn: $otherSpaces)
          .demoHover(SwitcherDemoScene.filter(.spaces))
          .settingsAnchor(.dockPreviewSwitcherSpaces)
        Toggle(isOn: $otherScreens) {
          Text("别的屏幕上的")
          if !otherScreens { Text("只列切换器所在那块屏幕上的") }
        }
        .demoHover(SwitcherDemoScene.filter(.screens))
        .settingsAnchor(.dockPreviewSwitcherScreens)
        ThumbnailRow(
          title: "最小化和隐藏的", caption: Self.tuckedCaption(tucked),
          options: SwitcherOptions.Tucked.allCases, name: Self.tuckedName, selection: $tucked
        ) { SwitcherTuckedThumbnail(tucked: $0) }
        .demoHover(SwitcherDemoScene.filter(.tucked))
        .settingsAnchor(.dockPreviewSwitcherTucked)
        Toggle(isOn: $windowless) {
          Text("没有窗口的 App")
          Text("选中就打开它")
        }
        .demoHover(SwitcherDemoScene.filter(.windowless))
        .settingsAnchor(.dockPreviewSwitcherWindowless)
      }
      excludedSection
      Section("更多") {
        if look == .thumbnails {
          Toggle("缩略图下面写窗口标题", isOn: $showsTitles)
            .demoHover(SwitcherDemoScene.look)
            .settingsAnchor(.dockPreviewSwitcherTitles)
        }
        Toggle(isOn: $showsBadges) {
          Text("显示角标")
          Text("已最小化、已隐藏、在别的桌面这些")
        }
        .demoHover(SwitcherDemoScene.filter(.tucked))
        .settingsAnchor(.dockPreviewSwitcherBadges)
        Picker(selection: $delay) {
          ForEach(SwitcherOptions.delayChoices, id: \.self) { milliseconds in
            if milliseconds == 0 {
              Text("立刻").tag(milliseconds)
            } else {
              Text(DockPreviewTab.title(milliseconds)).tag(milliseconds)
            }
          }
        } label: {
          Text("出现前等多久")
          Text("快速按一下就松开时，面板不闪出来")
        }
        .demoHover(SwitcherDemoScene.delay)
        .settingsAnchor(.dockPreviewSwitcherDelay)
      }
    }
    .gated(by: .dockPreview)
    .environment(demo)
    .onAppear {
      excluded = fixedExcluded ?? Self.storedExcluded
      demo.play(SwitcherDemoScene.tour)
    }
    // 改了一行：不停在那一行上时也演一遍
    .onChange(of: look) { demo.changed(.look) }
    .onChange(of: merges) { demo.changed(.look) }
    .onChange(of: size) { demo.changed(.look) }
    .onChange(of: showsTitles) { demo.changed(.look) }
    .onChange(of: showsBadges) { demo.changed(.filter(.tucked)) }
    .onChange(of: screen) { demo.changed(.screen) }
    .onChange(of: preview) { demo.changed(.preview) }
    .onChange(of: release) { demo.changed(.release) }
    .onChange(of: order) { demo.changed(.order) }
    .onChange(of: otherSpaces) { demo.changed(.filter(.spaces)) }
    .onChange(of: otherScreens) { demo.changed(.filter(.screens)) }
    .onChange(of: tucked) { demo.changed(.filter(.tucked)) }
    .onChange(of: windowless) { demo.changed(.filter(.windowless)) }
    .onChange(of: delay) { demo.changed(.delay) }
    // 恢复默认、撤销、导入、同步落下了新的名单：页面跟上（同 快捷键 ›「在这些 App 里停用」）
    .task {
      guard fixedExcluded == nil else { return }
      for await _ in NotificationCenter.default.notifications(
        named: UserDefaults.didChangeNotification)
      {
        let stored = Self.storedExcluded
        if stored != excluded { excluded = stored }
      }
    }
  }

  static func sizeCaption(_ size: SwitcherOptions.Size) -> LocalizedStringResource {
    switch size {
    case .auto: "窗口多时自动变小"
    case .small: "一排放得下更多"
    case .medium: "缩略图看得清，也不占地方"
    case .large: "缩略图最大"
    }
  }

  static func screenName(_ screen: SwitcherOptions.Screen) -> String {
    switch screen {
    case .mouse: String(localized: "鼠标所在")
    case .front: String(localized: "前台窗口")
    case .main: String(localized: "主屏幕")
    }
  }

  static func screenCaption(_ screen: SwitcherOptions.Screen) -> LocalizedStringResource {
    switch screen {
    case .mouse: "鼠标所在的屏幕"
    case .front: "前台窗口所在的屏幕"
    case .main: "有菜单栏的那块屏幕"
    }
  }

  static func tuckedName(_ tucked: SwitcherOptions.Tucked) -> String {
    switch tucked {
    case .show: String(localized: "列出来")
    case .last: String(localized: "排在最后")
    case .hide: String(localized: "不列")
    }
  }

  static func tuckedCaption(_ tucked: SwitcherOptions.Tucked) -> LocalizedStringResource {
    switch tucked {
    case .show: "和别的窗口一样按顺序列"
    case .last: "淡一点，排在最后面"
    case .hide: "切换器里看不到它们"
    }
  }

  private var excludedSection: some View {
    Section {
      List(selection: $selection) {
        if excluded.isEmpty {
          Text("没有不列的 App").foregroundStyle(.secondary)
        }
        ForEach(excluded, id: \.self) { AppListRow(bundleID: $0).tag($0) }
      }
      .listStyle(.plain)
      .scrollContentBackground(.hidden)
      .orderedListFrame(rows: excluded.count)
      .onDeleteCommand(perform: removeSelected)
      .demoHover(SwitcherDemoScene.excluded)
      ListEditBar(
        removeTitle: "移除所选的 App", canRemove: selection != nil, remove: removeSelected
      ) {
        Menu {
          Menu("正在运行的 App") {
            ForEach(AppListRow.runningApps, id: \.bundleID) { app in
              Button(app.name) { add(app.bundleID) }.disabled(excluded.contains(app.bundleID))
            }
          }
          Button("选择 App…") {
            AppListRow.chooseApps(prompt: "不列", message: "选择的 App 的窗口不出现在切换器里").forEach(add)
          }
        } label: {
          Image(systemName: "plus")
        }
        .menuStyle(.borderlessButton)
        .menuIndicator(.hidden)
        .help("添加 App")
      }
    } header: {
      Text("不列这些 App")
        .settingsAnchor(.dockPreviewSwitcherExcluded)
    } footer: {
      SectionFootnote("比如虚拟机、远程桌面：它们的窗口不出现在切换器里。")
    }
  }

  /// 页头下面那一句、推进行的行尾：「缩略图 · 自动大小」
  static func status(look: SwitcherOptions.Look, size: SwitcherOptions.Size)
    -> LocalizedStringResource
  {
    "\(String(localized: look.title)) · \(String(localized: size.title))"
  }

  private static var storedExcluded: [String] {
    UserDefaults.standard.stringArray(forKey: Prefs.dockPreviewSwitcherExcluded) ?? []
  }

  /// 改名单：从偏好现读再改、写回（同剪贴板「不记录」：页面上那份可能还没跟上同步刚落下的）
  private func change(_ edit: (inout [String]) -> Void) {
    guard fixedExcluded == nil else { return }
    var list = Self.storedExcluded
    edit(&list)
    UserDefaults.standard.set(list, forKey: Prefs.dockPreviewSwitcherExcluded)
    excluded = list
  }

  private func add(_ bundleID: String) {
    change { if !$0.contains(bundleID) { $0.append(bundleID) } }
  }

  private func removeSelected() {
    guard let id = selection else { return }
    change { $0.removeAll { $0 == id } }
    selection = nil
  }
}

extension SwitcherOptions.Look {
  var title: LocalizedStringResource {
    switch self {
    case .thumbnails: "缩略图"
    case .icons: "App 图标"
    case .titles: "标题列表"
    }
  }
}

extension SwitcherOptions.Size {
  /// 页头那一句里的叫法（选单里自动就写「自动」）
  var title: LocalizedStringResource {
    switch self {
    case .auto: "自动大小"
    case .small: "小"
    case .medium: "中"
    case .large: "大"
    }
  }
}
