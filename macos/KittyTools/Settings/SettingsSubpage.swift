// 设置里推进去的子页（设置改版 S1，2026-11-18，规格 SPEC §1.3）：一页里同一主题 4 项以上、或者本身是一组状态的，外面留一行
// 推进行（行尾写现在的状态），点进去是这一页。路由一律 "sub:<页>.<名>"（navigation.path 里的一项），翻译服务、网页搜索的
// id 不会以它开头。子页 = 页头（一句现在的状态；子页名在工具栏里）+ 分组表单，工具栏「‹ 返回」，最后一组页脚右边
// 「恢复默认」（只管这一页里登记的偏好键，SettingsReset）。

import SwiftUI

enum SettingsSubpage: String, CaseIterable, Identifiable {
  case generalPermissions = "general.permissions"
  case generalSync = "general.sync"
  case generalBackup = "general.backup"
  case generalMenuBar = "general.menuBar"
  case generalExternal = "general.external"
  case screenshotCapture = "screenshot.capture"
  case screenshotHistory = "screenshot.history"
  case screenshotUpload = "screenshot.upload"
  case translateServices = "translate.services"
  case translateLookup = "translate.lookup"
  case translateHistory = "translate.history"
  case launcherScripts = "launcher.scripts"
  case notesDeck = "notes.deck"
  case dockPreviewSwitcher = "dockPreview.switcher"
  case islandActions = "island.actions"
  case islandMedia = "island.media"
  case islandCalendar = "island.calendar"
  case islandLevels = "island.levels"
  case islandFocus = "island.focus"
  case islandNotices = "island.notices"

  var id: String { rawValue }

  var page: SettingsPage {
    switch self {
    case .generalPermissions, .generalSync, .generalBackup, .generalMenuBar, .generalExternal:
      .general
    case .screenshotCapture, .screenshotHistory, .screenshotUpload: .screenshot
    case .translateServices, .translateLookup, .translateHistory: .translate
    case .launcherScripts: .launcher
    case .notesDeck: .notes
    case .dockPreviewSwitcher: .dockPreview
    case .islandActions, .islandMedia, .islandCalendar, .islandLevels, .islandFocus, .islandNotices:
      .island
    }
  }

  var title: LocalizedStringResource {
    switch self {
    case .generalPermissions: "权限"
    case .generalSync: "同步"
    case .generalBackup: "备份与导出导入"
    case .generalMenuBar: "菜单栏"
    case .generalExternal: "其他 App 发来的提示"
    case .screenshotCapture: "框选与截取"
    case .screenshotHistory: "截图历史"
    case .screenshotUpload: "上传"
    case .translateServices: "翻译服务"
    case .translateLookup: "查词与朗读"
    case .translateHistory: "翻译历史"
    case .launcherScripts: "脚本命令"
    case .notesDeck: "屏幕边缘"
    case .dockPreviewSwitcher: "外观与窗口"
    case .islandActions: "快捷动作"
    case .islandMedia: "正在播放"
    case .islandCalendar: "日程与月历"
    case .islandLevels: "音量与亮度"
    case .islandFocus: "专注模式"
    case .islandNotices: "系统提示"
    }
  }

  /// 推进行行首、子页页头的色块（2026-12-09 设置焕新 A4：推进到一组东西的行带图标，标「这是谁」）。
  /// 页内的子页用这一页的家族色、各自换符号；通用和刘海岛的子页各管一摊，颜色照系统设置里同类的那一行挑
  var symbol: String {
    switch self {
    case .generalPermissions: "hand.raised.fill"
    case .generalSync: "arrow.triangle.2.circlepath"
    case .generalBackup: "clock.arrow.circlepath"
    case .generalMenuBar: "menubar.rectangle"
    case .generalExternal: "app.badge.fill"
    case .screenshotCapture: "viewfinder"
    case .screenshotHistory: "photo.on.rectangle.angled"
    case .screenshotUpload: "icloud.and.arrow.up"
    case .translateServices: "square.stack.3d.up.fill"
    case .translateLookup: "character.book.closed.fill"
    case .translateHistory: "clock.fill"
    case .launcherScripts: "terminal.fill"
    case .notesDeck: "sidebar.right"
    case .dockPreviewSwitcher: "rectangle.on.rectangle"
    case .islandActions: "bolt.fill"
    case .islandMedia: "music.note"
    case .islandCalendar: "calendar"
    case .islandLevels: "speaker.wave.2.fill"
    case .islandFocus: "moon.fill"
    case .islandNotices: "bell.badge.fill"
    }
  }

  var color: Color {
    switch self {
    case .generalPermissions: Style.Family.clipboard
    case .generalSync: Style.Family.url
    case .generalBackup: Style.Family.translate
    case .generalMenuBar: Style.Family.search
    case .generalExternal: Style.Family.command
    case .islandActions: Style.Family.keyboard
    case .islandMedia: Style.Family.screenshot
    case .islandCalendar: Style.Family.reminders
    case .islandLevels: Style.Family.general
    case .islandFocus: Style.Family.search
    case .islandNotices: Style.Family.command
    default: page.color
    }
  }

  /// navigation.path 里的那一项
  var route: String { "sub:" + rawValue }

  init?(route: String) {
    guard route.hasPrefix("sub:") else { return nil }
    self.init(rawValue: String(route.dropFirst("sub:".count)))
  }

  /// 岛上、搜索结果里说的位置：「通用 › 权限」
  var location: String { "\(page.title) › \(String(localized: title))" }

  /// 这一页「恢复默认」管的键
  var resetKeys: [String] {
    SettingsReset.keys(of: SettingsItem.allCases.filter { $0.place == .subpage(self) })
  }
}

extension SettingsPage {
  /// 这一页「高级…」表单底栏的「恢复默认」管的键（空的就不放那个按钮）
  var advancedResetKeys: [String] {
    SettingsReset.keys(
      of: SettingsItem.allCases.filter { $0.page == self && $0.place == .advanced })
  }
}

/// 一个子页的骨架：页头、分组表单（滚到搜到的那一行）、工具栏的「‹ 返回」、最后一组页脚右边的「恢复默认」
struct SubpageForm<Content: View>: View {
  let subpage: SettingsSubpage
  /// 页头下面那一句：现在的状态
  let status: LocalizedStringResource
  var statusIsProblem = false
  /// 钉在页头下面的悬停预览（刘海岛的几个子页）：页里挂 .previews 的行停着时演它
  var preview: PreviewScene?
  /// 钉在页头下面的演示舞台（DemoStage 那一类，「设置的演示」）：页里挂 .demoHover 的行停着时演它
  var stage: AnyView?
  @ViewBuilder let content: Content
  @Environment(\.dismiss) private var dismiss
  @State private var previewFocus = PreviewFocus()

  var body: some View {
    VStack(spacing: 0) {
      DetailHeader(title: subpage.title, status: status, isProblem: statusIsProblem) {
        KindTile(symbol: subpage.symbol, color: subpage.color, size: 40)
      }
      if let preview { PreviewStage(still: preview).pinned() }
      if let stage { stage.padding(.horizontal, 20).padding(.top, 10) }
      Form {
        content
        let keys = subpage.resetKeys
        if !keys.isEmpty {
          Section {
          } footer: {
            HStack {
              Spacer()
              ResetDefaultsButton(keys: keys, place: subpage.location)
            }
          }
        }
      }
      .formStyle(.grouped)
      .settingsScrollTarget()
    }
    .environment(previewFocus)
    .navigationTitle(String(localized: subpage.title))
    .toolbar { SettingsBackButton { dismiss() } }
  }
}
