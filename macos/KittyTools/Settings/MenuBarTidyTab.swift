// 设置 › 菜单栏收纳（插件，2026-12-09，PLAN §10「菜单栏收纳」）。页头由 SettingsRoot 画（家族色梅子紫）。几组：
// 收不起来时最上面一行橙字说为什么（不在「应用程序」里、另一个收纳工具在跑）；缺辅助功能时「权限」在最上面；
// 「菜单栏上的图标」——在菜单栏上有图标的 App 一行一个，各选常显 / 收起 / 始终隐藏（27 上系统按 App 收，D5），没在运行的
//   名单里那几个折在下面；「收起和展开」——新出现的图标归哪段、几秒收回、切 App 时收回、小箭头、麦克风摄像头；
// 「出了问题」——全部改回常显、打开 系统设置 › 菜单栏（要永久不显示的去那里关，D17）；最后「关于这个插件」。行为在 MenuBarTidy/。

import SwiftUI

struct MenuBarTidyTab: View {
  let tidy: MenuBarTidy
  /// 截图自检传固定的；正常是 nil = 现问
  var trusted: Bool?
  /// 设置窗重新当 key 时 +1：「权限」组重查、重新读一遍菜单栏
  @State private var accessChecks = 0
  @AppStorage(Prefs.menuBarTidyNewApps) private var newApps = MenuBarSections.NewApps.shown.rawValue
  @AppStorage(Prefs.menuBarTidyRehide) private var rehide = 10
  @AppStorage(Prefs.menuBarTidyCollapseOnSwitch) private var collapseOnSwitch = false
  @AppStorage(Prefs.menuBarTidyChevron) private var chevron = true
  @AppStorage(Prefs.menuBarTidyCaptureExpands) private var captureExpands = true

  var body: some View {
    form
      .onSettingsBecameKey {
        accessChecks += 1
        if tidy.isRunning { tidy.scan() }
      }
  }

  private var form: some View {
    Form {
      if let block = tidy.block {
        Section {
          Label {
            Text(plain: Self.blockWording(block))
          } icon: {
            Image(systemName: "exclamationmark.triangle.fill")
          }
          .foregroundStyle(.orange)
        }
      }
      permissions(at: .top)
      appsSection
      Section {
        SettingRow(
          title: "新出现的图标", info: "第一次添加这个插件时菜单栏上已有的 App 一律常显；以后新出现的照这里放。选「问我」时刘海岛上问一句，没答之前算常显。"
        ) {
          Picker("新出现的图标", selection: $newApps) {
            Text("常显").tag(MenuBarSections.NewApps.shown.rawValue)
            Text(plain: Self.hiddenTitle).tag(MenuBarSections.NewApps.hidden.rawValue)
            Text("问我").tag(MenuBarSections.NewApps.ask.rawValue)
          }
        }
        .gated(by: .menuBarTidy)
        .settingsAnchor(.menuBarTidyNewApps)
        SettingRow(title: "展开后自动收回", subtitle: "指针在菜单栏上、有菜单开着时会等一等") {
          Picker("展开后自动收回", selection: $rehide) {
            ForEach(MenuBarSections.rehideChoices, id: \.self) { seconds in
              Text(Self.rehideTitle(seconds)).tag(seconds)
            }
          }
        }
        .gated(by: .menuBarTidy)
        .settingsAnchor(.menuBarTidyRehide)
        Toggle("切换 App 时收回", isOn: $collapseOnSwitch)
          .gated(by: .menuBarTidy)
          .settingsAnchor(.menuBarTidyCollapseOnSwitch)
        Toggle(isOn: $chevron) {
          Text("在菜单栏上显示小箭头")
          Text("关掉后用快捷键、主界面或菜单展开")
        }
        .gated(by: .menuBarTidy)
        .settingsAnchor(.menuBarTidyChevron)
        SettingRow(
          title: "麦克风、摄像头开始用时展开", subtitle: "让系统的提示露出来",
          info: "收着时系统会把「谁在用麦克风、摄像头」的提示也一起藏起来。开始用的那一刻全部展开一次，之后照常收回；屏幕角上的小圆点一直都在。"
        ) {
          Toggle("麦克风、摄像头开始用时展开", isOn: $captureExpands).toggleStyle(.switch)
        }
        .gated(by: .menuBarTidy)
        .settingsAnchor(.menuBarTidyCaptureExpands)
      } header: {
        InfoHeader(
          "收起和展开",
          info:
            "点菜单栏上的小箭头露出收起的图标，再点一下收起；⌥ 点连始终隐藏的一起露出来，右键是菜单。快捷键默认没设，到 设置 › 快捷键 里设。"
        )
      }
      Section {
        LabeledContent {
          HStack(spacing: 8) {
            Button("全部改回常显") { tidy.showEverything() }
              .disabled(!tidy.sections.values.contains { $0 != .shown })
            Button("打开系统设置") { Self.openSystemSettings() }
          }
        } label: {
          Text("出了问题")
          Text("要某个图标永远不出现，去 系统设置 › 菜单栏 里关掉它")
        }
        .gated(by: .menuBarTidy)
        .settingsAnchor(.menuBarTidyReset)
      }
      permissions(at: .bottom)
      PluginAboutSection(plugin: .menuBarTidy)
    }
    .formStyle(.grouped)
    .settingsScrollTarget()
  }

  // MARK: - 菜单栏上的图标

  private var appsSection: some View {
    Section {
      if tidy.apps.isEmpty {
        Text(tidy.isScanning ? "正在读菜单栏…" : "还没读到菜单栏上的图标")
          .foregroundStyle(.secondary)
      }
      ForEach(tidy.apps) { app in
        appRow(
          bundle: app.bundleID, name: Self.displayName(app), count: app.count,
          outside: app.outsideApplications,
          icon: NSRunningApplication(processIdentifier: app.pid)?.icon)
      }
      let absent = tidy.sections.keys.filter { bundle in
        !tidy.apps.contains { $0.bundleID == bundle }
      }
      .sorted()
      if !absent.isEmpty {
        DisclosureGroup {
          ForEach(absent, id: \.self) { bundle in
            appRow(
              bundle: bundle, name: Self.installedName(bundle), count: 0, outside: false,
              icon: Self.installedIcon(bundle))
          }
        } label: {
          // 没有辅助功能授权时一个都读不到：名单里的全在这里，不能说成「没在运行」
          if tidy.apps.isEmpty {
            Text("名单里的（\(absent.count)）")
          } else {
            Text("没在运行的（\(absent.count)）")
          }
        }
      }
    } header: {
      InfoHeader(
        "菜单栏上的图标",
        info:
          "按 App 收：一个 App 有几个图标就一起收、一起出（系统只认 App）。名单按 App 记，不按位置，重启、换显示器后照样对得上。Wi‑Fi、电池、控制中心、时钟这些系统图标一直在；收着时系统还会连带藏起正在播放、专注模式的图标。"
      )
    }
    .gated(by: .menuBarTidy)
    .settingsAnchor(.menuBarTidyApps)
  }

  private func appRow(bundle: String, name: String, count: Int, outside: Bool, icon: NSImage?)
    -> some View
  {
    LabeledContent {
      Picker(selection: binding(for: bundle)) {
        Text("常显").tag(MenuBarSections.Section.shown)
        Text(plain: Self.hiddenTitle).tag(MenuBarSections.Section.hidden)
        Text("始终隐藏").tag(MenuBarSections.Section.alwaysHidden)
      } label: {
        Text(verbatim: name)
      }
      .labelsHidden()
      .fixedSize()
    } label: {
      HStack(spacing: 8) {
        Group {
          if let icon {
            Image(nsImage: icon).resizable()
          } else {
            Image(systemName: "app.dashed").resizable().foregroundStyle(.secondary)
          }
        }
        .frame(width: 20, height: 20)
        VStack(alignment: .leading, spacing: 1) {
          Text(verbatim: name).lineLimit(1).truncationMode(.tail)
          if outside {
            Text("装在「应用程序」外面，收着时总是被藏").foregroundStyle(.orange)
          } else if count > 1 {
            Text("\(count) 个图标，一起收")
          }
        }
      }
    }
  }

  private func binding(for bundle: String) -> Binding<MenuBarSections.Section> {
    Binding {
      MenuBarSections.section(of: bundle, in: tidy.sections)
    } set: {
      tidy.setSection($0, for: bundle)
    }
  }

  // MARK: - 字

  /// 段名「收起」：别处的「收起」是动词（Collapse），这里是一段的名字，显式 key 分开
  static let hiddenTitle = LocalizedStringResource(
    "menuBarTidy.section.hidden", defaultValue: "收起", comment: "菜单栏收纳的一段：点小箭头才露出来的图标")

  static func blockWording(_ block: MenuBarTidy.Block) -> LocalizedStringResource {
    switch block {
    case .unavailable: "这台 Mac 上收不了菜单栏图标"
    case .outsideApplications: "把 Kitty Tools 挪进「应用程序」文件夹才能收起：放在别处时系统会把它自己的图标也一起藏掉"
    case .rival: "另一个收纳菜单栏图标的 App 正在运行：两个一起用会互相顶掉，先不收起"
    }
  }

  static func rehideTitle(_ seconds: Int) -> String {
    seconds == 0
      ? String(localized: "不自动收回")
      : String(
        localized: "menuBarTidy.seconds", defaultValue: "\(seconds) 秒", comment: "展开后几秒自动收回：10 秒")
  }

  /// 系统的两个旧式图标换成看得懂的名字；别的用 App 自己的名字
  static func displayName(_ app: MenuBarItems.App) -> String {
    switch app.bundleID {
    case "com.apple.TextInputMenuAgent": String(localized: "输入法")
    case "com.apple.systemuiserver": String(localized: "系统菜单（VPN 等）")
    default: app.name
    }
  }

  /// 没在运行的：装着的 App 取它在访达里的名字，找不到就写 bundle id
  static func installedName(_ bundle: String) -> String {
    guard let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundle) else {
      return bundle
    }
    return FileManager.default.displayName(atPath: url.path).replacingOccurrences(
      of: ".app", with: "")
  }

  static func installedIcon(_ bundle: String) -> NSImage? {
    NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundle).map {
      NSWorkspace.shared.icon(forFile: $0.path)
    }
  }

  static func openSystemSettings() {
    if let url = URL(string: "x-apple.systempreferences:com.apple.ControlCenter-Settings.extension")
    {
      NSWorkspace.shared.open(url)
    }
  }

  /// 「权限」组（辅助功能）；没给时画在最上面
  private func permissions(at placement: PluginPermissionPlacement) -> some View {
    PluginPermissionSection(
      plugin: .menuBarTidy, at: placement, checks: accessChecks,
      granted: trusted.map { value in { (_: Permissions.Kind) -> Bool? in value } })
  }
}
