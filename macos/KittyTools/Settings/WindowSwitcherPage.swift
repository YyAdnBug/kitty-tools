// 设置 › 程序坞预览 › 切换窗口 ›「外观与窗口」（2026-12-15 拍板页 https://claude.ai/artifact/CH6mvPSgZDrQa9mTbeXpFz 全部按推荐，
// 对着 AltTab 的外观 / 控制 / 例外三页；子页的写法同 便签 ›「屏幕边缘」，SubpageForm）。三组：
// 「外观」——大小（自动 / 小 / 中 / 大）、显示在（鼠标所在 / 前台窗口所在 / 主屏幕）、松开修饰键后（切过去 / 保持开着）、排序；
// 「列哪些窗口」——别的桌面上的、别的屏幕上的、最小化和隐藏的（列出来 / 排在最后 / 不列）、没有窗口的 App；
// 「不列这些 App」——名单（写法同 快捷键 ›「在这些 App 里停用」：AppListRow、「＋ −」、⌫ 删除，从偏好现读再改、写回）。
// 偏好键和默认值在 Prefs（dockPreviewSwitcher*），切换器每次打开读一次（SwitcherOptions），这页不用通知谁。
// fixedExcluded：截图自检直接摆一份名单，不读不写偏好。

import SwiftUI

struct WindowSwitcherPage: View {
  var fixedExcluded: [String]?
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

  var body: some View {
    SubpageForm(subpage: .dockPreviewSwitcher, status: Self.status(size: size, order: order)) {
      Section("外观") {
        Picker("大小", selection: $size) {
          Text("自动").tag(SwitcherOptions.Size.auto)
          Text("小").tag(SwitcherOptions.Size.small)
          Text("中").tag(SwitcherOptions.Size.medium)
          Text("大").tag(SwitcherOptions.Size.large)
        }
        .settingsAnchor(.dockPreviewSwitcherSize)
        Picker("显示在", selection: $screen) {
          Text("鼠标所在的屏幕").tag(SwitcherOptions.Screen.mouse)
          Text("前台窗口所在的屏幕").tag(SwitcherOptions.Screen.front)
          Text("主屏幕").tag(SwitcherOptions.Screen.main)
        }
        .settingsAnchor(.dockPreviewSwitcherScreen)
        Picker(selection: $release) {
          Text("切过去").tag(SwitcherOptions.Release.focus)
          Text("保持开着").tag(SwitcherOptions.Release.stay)
        } label: {
          Text("松开修饰键后")
          if release == .stay { Text("按 ↩ 或点一张才切过去") }
        }
        .settingsAnchor(.dockPreviewSwitcherRelease)
        Picker(selection: $order) {
          Text("最近用过").tag(SwitcherOptions.Order.recent)
          Text("按 App 分组").tag(SwitcherOptions.Order.app)
        } label: {
          Text("排序")
          if order == .app { Text("同一个 App 的窗口挨在一起") }
        }
        .settingsAnchor(.dockPreviewSwitcherOrder)
      }
      Section("列哪些窗口") {
        Toggle("别的桌面上的", isOn: $otherSpaces)
          .settingsAnchor(.dockPreviewSwitcherSpaces)
        Toggle(isOn: $otherScreens) {
          Text("别的屏幕上的")
          if !otherScreens { Text("只列切换器所在那块屏幕上的") }
        }
        .settingsAnchor(.dockPreviewSwitcherScreens)
        Picker("最小化和隐藏的", selection: $tucked) {
          Text("列出来").tag(SwitcherOptions.Tucked.show)
          Text("排在最后").tag(SwitcherOptions.Tucked.last)
          Text("不列").tag(SwitcherOptions.Tucked.hide)
        }
        .settingsAnchor(.dockPreviewSwitcherTucked)
        Toggle(isOn: $windowless) {
          Text("没有窗口的 App")
          Text("选中就打开它")
        }
        .settingsAnchor(.dockPreviewSwitcherWindowless)
      }
      excludedSection
    }
    .gated(by: .dockPreview)
    .onAppear { excluded = fixedExcluded ?? Self.storedExcluded }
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

  /// 页头下面那一句、推进行的行尾：「自动大小 · 最近用过」
  static func status(size: SwitcherOptions.Size, order: SwitcherOptions.Order)
    -> LocalizedStringResource
  {
    switch (size, order) {
    case (.auto, .recent): "自动大小 · 最近用过"
    case (.small, .recent): "小 · 最近用过"
    case (.medium, .recent): "中 · 最近用过"
    case (.large, .recent): "大 · 最近用过"
    case (.auto, .app): "自动大小 · 按 App 分组"
    case (.small, .app): "小 · 按 App 分组"
    case (.medium, .app): "中 · 按 App 分组"
    case (.large, .app): "大 · 按 App 分组"
    }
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
