// 设置 › 访达右键（第十一族，2026-11-08 拍板，PLAN §10「访达右键」；页头由 SettingsRoot 画，家族色石板蓝）。2026-12-09「访达右键下一版」
// B1 B2 起是这几组：
// 「访达右键」——系统里扩展开没开（FIFinderSyncController.isExtensionEnabled）和「去打开…」（拍板 D3：直接到 系统设置 › 通用 ›
//   登录项与扩展；15.0、15.1 的系统设置里没有入口，给一条终端命令和「拷贝命令」，不替用户跑）；开着却没在跑（安全软件拦下了，
//   issue #54，extensionState）时那一行是橙色 !、按钮「去重新打开…」，页脚说怎么放行、能拷贝扩展的位置，另有「重新启动访达…」
//   （12-09 C1，先问一遍）。「控制访达」（2026-11-17 拍板 A1）：访达工具栏按钮在 iCloud 云盘、网盘的文件夹里要它问访达选中了什么
//   ——没问过点「授权…」让系统问，拒绝过点「去打开…」，页脚说去哪打开、列表里没有时的 tccutil 命令；桌面或文稿同步在 iCloud 里时
//   多一行橙字（那里右键没有这些项）。「弹出访达右键菜单」的快捷键（2026-12-31，FinderMenuPopup）：那些地方按它就有菜单。
// 「右键菜单」——上面一块预览（FinderMenuPreview：切换右键文件 / 图片 / 压缩包 / 空白处，画出第一层和「Kitty Tools ▸」），接着一行
//   「菜单里显示图标」（Prefs.finderMenuIcons，issue #85，默认开；关掉后预览也不画图标），下面每一项一行：菜单里的图标和名字、ⓘ（做法、规则）、三选一（第一层 / 收进「Kitty Tools」/ 不显示，FinderMenuItem），改了预览跟着变。
//   「压缩为」下面一行「压缩时跳过 ›」（2026-11-13 拍板 Z1，Prefs.finderCompressSkip）推进 CompressSkipPage；页头画在自己的
//   NavigationStack 里，推进时一起换掉。页脚只说要授权的和删了找不回来的。
// 「「移动到」「复制到」的常用文件夹」——Prefs.finderTransferFolders（~ 开头的写法，默认桌面、文稿、下载）：加、移除、拖动排序。
// 「在 App 中打开」——列哪几个 App（菜单项照访达自己的写法「在“终端”中打开」）（Prefs.finderOpenWithApps，默认只有终端）：
//   加（这台 Mac 上的终端和编辑器 / 正在运行的 / 从「应用程序」里选）、移除；列表的写法同 剪贴板 › 不记录这些 App（从偏好现读再改、写回）。
// 页底「高级…」（12-09 B2，一年改一次的）：模板文件夹、在访达里用 ⌘X 剪切 ⌘V 移动（Prefs.finderMenuKeys，默认关，FinderKeys，
//   issue #33：开着又没有辅助功能授权时下面一行橙字 + 打开辅助功能设置的按钮）、解压后把压缩包移到废纸篓。功能关着时这些组变灰。
// 「右键菜单」组里那块能切右键的是什么的预览（下面每一项那一行跟着它变灰）；「高级…」在 ⓘ 里说。

import FinderSync
import SwiftUI
import UniformTypeIdentifiers

struct FinderMenuTab: View {
  /// 系统里扩展开没开（截图自检传固定的：屏外问不到真的状态）
  var extensionEnabled: Bool?
  /// 截图自检传固定的：打开了、访达却没把扩展跑起来（issue #54）
  var extensionStalled: Bool?
  /// 截图自检传固定的：控制访达的授权、桌面 / 文稿是不是同步在 iCloud 里
  var finderAutomation: Permissions.AutomationState?
  var desktopInICloud: Bool?
  /// 截图自检传固定的：辅助功能给没给（「⌘X 剪切、⌘V 移动」开着时下面那行橙字）
  var accessibilityTrusted: Bool?
  /// 「⌘X 剪切、⌘V 移动」授权有、拦截却没建起来（AppDelegate 给：FinderKeys.hasFailed）
  var keysFailed: () -> Bool = { false }
  /// 脚本库（右键里自己的脚本；截图自检给固定的）
  var library: ScriptLibrary?
  /// 截图自检：直接画「高级…」表单本身（sheet 画不进屏外截图）
  var drawsAdvanced = false
  /// 预览读每一项放哪的偏好域（截图自检传临时的，同页面的 defaultAppStorage）
  var defaults: UserDefaults = .standard
  /// 截图自检：一打开预览右键的是什么
  var startTarget = FinderMenuItem.Target.file
  /// 预览右键的是什么（nil：还没切过，用 startTarget）；下面每一项那一行跟着它变灰
  @State private var chosenTarget: FinderMenuItem.Target?
  private var previewTarget: FinderMenuItem.Target { chosenTarget ?? startTarget }
  /// 每一项放哪（nil：还没收到过偏好变了，现读 defaults）
  @State private var placements: [FinderMenuItem: FinderMenuItem.Placement]?
  /// 「重新启动访达…」的确认框
  @State private var confirmsRelaunch = false
  // 只拿上次的结果做初值。第一次进页时也不能在 @State 初值里同步问系统。
  @State private var system = Self.lastSystem
  private static var lastSystem: FinderSystemStatus?
  @State private var folders = Self.storedFolders
  @State private var folderSelection: String?
  @State private var apps = Self.storedApps
  /// 开始建页就准备「＋」的两个子菜单，结果只在末组里读，避免和最后一批控件挤在同一轮。
  @State private var appMenu = FinderAppMenu()
  @State private var selection: String?
  /// 刚拷贝的是哪一条命令 / 位置（按钮换成「已拷贝」）
  @State private var copied: String?
  /// 打开了、访达却没把扩展跑起来（readSystem）
  @State private var stalled = false
  @AppStorage(Prefs.finderCompressSkip) private var compressSkip = ""
  @AppStorage(Prefs.finderTrashAfterExtract) private var trashAfterExtract = false
  @AppStorage(Prefs.finderMenuKeys) private var keys = false
  @AppStorage(Prefs.finderMenuIcons) private var icons = true
  @AppStorage(Prefs.launcherCommandsOff) private var commandsOff = ""
  @AppStorage(Prefs.launcherScripts) private var scriptsOn = true
  /// 「弹出菜单」那一行的录制框（SettingsRoot 注入；截图自检里没有）
  @Environment(HotKeyCenter.self) private var center: HotKeyCenter?
  /// 设置窗重新当 key 时 +1：从系统设置给完辅助功能回来，「没有授权」那一行跟着重查
  @State private var accessChecks = 0
  /// 推进「压缩时跳过」用（截图自检单独画这一页时没有）
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?

  var body: some View {
    // 截图自检单独画这一页时没有导航状态：给一个自己的栈（同通用页）
    if let navigation {
      NavigationStack(path: Bindable(navigation).path) { page }
    } else {
      NavigationStack { page }
    }
  }

  private var page: some View {
    VStack(spacing: 0) {
      PageHeader(page: .finderMenu)
      // 从系统设置打开扩展回来，设置窗重新当 key 时刷新那一行（同程序坞预览页的授权）
      form.onSettingsBecameKey { accessChecks += 1 }
        .task(id: accessChecks) { await readSystem() }
        .task(id: accessChecks) { await appMenu.refresh() }
    }
    .navigationTitle(SettingsPage.finderMenu.title)
    .navigationDestination(for: String.self) { route in
      Group {
        if route == CompressSkipPage.route { CompressSkipPage() }
        if route == FinderScriptsPage.route { FinderScriptsPage(library: library) }
      }
    }
  }

  private var form: some View {
    Form {
      Section {
        PermissionRow(
          title: "在系统设置里打开",
          detail: isStalled
            ? "打开了，但访达没有把它跑起来，右键里没有这几项" : "系统要你自己打开一次访达扩展，右键里才会出现这几项",
          symbol: "puzzlepiece.extension.fill", color: Style.Family.finderMenu,
          granted: (extensionEnabled ?? system?.enabled).map { $0 && !isStalled },
          button: isStalled ? "去重新打开…" : "去打开…"
        ) { Self.openExtensionSettings() }
        .gated(by: .finderMenu)
        PermissionRow(
          title: "控制访达",
          detail: "「吸附到网格并整理」、用快捷键弹出菜单要它；访达工具栏上的「Kitty Tools」按钮在 iCloud 云盘、网盘的文件夹里也要它，才知道你选中了什么",
          symbol: "gearshape.2.fill", color: Style.Family.finderMenu,
          granted: (finderAutomation ?? system?.automation).map { $0 == .granted },
          button: automationButton
        ) { requestFinderAutomation() }
        .gated(by: .finderMenu)
        if let center {
          HotKeyRow(target: .global(.finderPopup), center: center)
            .gated(by: .finderMenu)
        }
      } header: {
        InfoHeader(
          "访达右键",
          info:
            "在访达里右键文件、文件夹，或者文件夹窗口的空白处，就有下面开着的这几项；也能把「Kitty Tools」按钮放到访达的工具栏上（访达 › 显示 › 自定工具栏…，把它拖上去），点它是同样的几项。iCloud 云盘（包括同步到 iCloud 的桌面、文稿）和网盘的文件夹里，系统不在右键里显示这些项：设一个快捷键，按了在鼠标旁边弹出同样的几项，或者用工具栏按钮。"
        )
        .settingsAnchor(.finderMenu)
      } footer: {
        // 橙字是状态（扩展没在跑、控制访达拒绝过、桌面在 iCloud 里、旧系统没有那一项），照旧写在页脚
        let inICloud = desktopInICloud ?? system?.inICloud ?? false
        let denied = (finderAutomation ?? system?.automation) == .denied
        if isStalled || denied || inICloud || !Self.settingsHaveEntry {
          VStack(alignment: .leading, spacing: 6) {
            if isStalled { stalledHint }
            if denied { deniedHint }
            if inICloud { iCloudHint }
            if !Self.settingsHaveEntry { oldSystemHint }
          }
        }
      }
      Section {
        let installed = installedApps
        let scripts = shownScripts
        let menu = layout(apps: installed.count, scripts: scripts)
        FinderMenuPreview(
          target: Binding {
            previewTarget
          } set: {
            chosenTarget = $0
          }, top: menu.top,
          group: menu.group, apps: installed, scripts: scripts, icons: icons)
        // 第一次读到权限时还要换掉进度指示器，先只补开关和前几行。后面两张列表各一批。
        let items = Self.rows
        LaterSections {
          // 整个菜单带不带图标（issue #85）：紧跟在预览下面，拨了上面当场变
          SettingRow(
            title: "菜单里显示图标",
            info:
              "关掉后我们这几项一个图标都不带，子菜单里的文件夹、App 和文件类型也不带。macOS 15 上访达自己的右键项没有图标，关掉后字就排齐了。"
          ) {
            Toggle("菜单里显示图标", isOn: $icons)
              .toggleStyle(.accentSwitch)
          }
          .settingsAnchor(.finderIcons)
          menuItems(items.prefix(4))
        }
        LaterSections(2) { menuItems(items.dropFirst(4).prefix(7)) }
        LaterSections(3) { menuItems(items.dropFirst(11)) }
      } header: {
        InfoHeader(
          "右键菜单",
          info:
            "上面是在访达里右键时我们这几项的样子。每一项可以放在第一层、收进最后一项「Kitty Tools」，或者不显示；收进去的那一组最后是「自定菜单…」，点了回到这里。按住 ⌥ 右键：「拷贝路径」换成终端写法，「拷贝名称」不带扩展名，「解压到这里」换成「解压到…」。"
        )
        .settingsAnchor(.finderItems)
      } footer: {
        SectionFootnote("切换隐藏文件、建好新文件后直接改名要「辅助功能」授权；彻底删除不进废纸篓，删了找不回来。")
      }
      .gated(by: .finderMenu)
      LaterSections(4) {
        Section {
          folderList
        } header: {
          InfoHeader("「移动到」「复制到」的常用文件夹", info: "子菜单里按这个顺序列（拖动调整），后面接最近用「选择文件夹…」选过的 3 个；这次用不上的会变灰。")
            .settingsAnchor(.finderFolders)
            .listEditing {
              ListEditBar(
                removeTitle: "移除所选的文件夹", canRemove: folderSelection != nil, remove: removeFolder
              ) {
                Button {
                  chooseFolders()
                } label: {
                  Image(systemName: "plus")
                }
                .buttonStyle(.borderless)
                .help("添加文件夹")
              }
            }
        }
        .gated(by: .finderMenu)
      }
      LaterSections(5) {
        Section {
          appList
        } header: {
          InfoHeader(
            "在 App 中打开",
            info:
              "文件夹原样交给 App；文件交给认得它的 App，不认得的改成打开它所在的文件夹。脚本和可执行文件只交给编辑器，交给终端的是它所在的文件夹，不会运行它。选了几样时编辑器全打开，终端只开第一个。"
          )
          .settingsAnchor(.finderOpenWith)
          .listEditing {
            ListEditBar(
              removeTitle: "移除所选的 App", canRemove: selection != nil, remove: removeSelected
            ) {
              Menu {
                let tools = appMenu.tools
                if !tools.isEmpty {
                  Menu("这台 Mac 上的终端和编辑器") {
                    ForEach(tools, id: \.bundleID) { app in
                      Button(app.name) { add(app.bundleID) }.disabled(apps.contains(app.bundleID))
                    }
                  }
                }
                Menu("正在运行的 App") {
                  ForEach(appMenu.running, id: \.bundleID) { app in
                    Button(app.name) { add(app.bundleID) }.disabled(apps.contains(app.bundleID))
                  }
                }
                Button("选择 App…", action: chooseApps)
              } label: {
                Image(systemName: "plus")
              }
              .menuStyle(.borderlessButton)
              .menuIndicator(.hidden)
              .help("添加 App")
            }
          }
        }
        .gated(by: .finderMenu)
        Section {
        } footer: {
          AdvancedButton(page: .finderMenu)
        }
        PluginAboutSection(plugin: .finderMenu)
      }
    }
    .formStyle(.grouped)
    .settingsScrollTarget()
    .buildsLaterSections(batches: 5)
    .advancedSheet(.finderMenu, inline: drawsAdvanced) { advanced }
    .confirmationDialog("重新启动访达？", isPresented: $confirmsRelaunch) {
      // 结束访达的进程：同「强制退出」一类，危险色（mac-whisker §3）
      Button("重新启动访达", role: .destructive) { relaunchFinder() }
    } message: {
      Text("访达会马上重新打开。正在访达里拷贝、移动的会中断，可能留下没拷完的文件。")
    }
    // 同步、导入落下了新的列表：页面跟上（同剪贴板页的排除列表）
    .task {
      for await _ in NotificationCenter.default.notifications(
        named: UserDefaults.didChangeNotification)
      {
        // 每一项放哪变了（这一页的选单、同步、导入）：预览跟上
        let now = Self.placements(defaults)
        if placements != now { placements = now }
        let stored = Self.storedApps
        if stored != apps { apps = stored }
        let storedFolders = Self.storedFolders
        if storedFolders != folders { folders = storedFolders }
      }
    }
  }

  // MARK: 右键菜单（12-09 B1）

  private func menuItems(_ items: ArraySlice<FinderMenuItem>) -> some View {
    ForEach(items, id: \.self) { item in
      ItemToggle(item, target: previewTarget)
      // 压缩时跳过的名字（2026-11-13 拍板 Z1 Z2）：跟在「压缩为」下面，开关和列表在推进去的那一页
      if item == .compress {
        SettingsPushRow(
          title: "压缩时跳过", symbol: "doc.zipper", color: Style.Family.finderMenu,
          detail: "\(CompressSkipPage.summary(compressSkip))"
        ) {
          navigation?.path = [CompressSkipPage.route]
        }
        // 缩进到名字那一列：它是「压缩为」的一项设置（同 启动器「也搜浏览历史」）
        .padding(.leading, 24)
        .settingsAnchor(.finderCompressSkip)
      }
      if item == .scripts {
        SettingsPushRow(
          title: "管理脚本", symbol: "terminal.fill", color: Style.Family.finderMenu,
          detail:
            "\(FinderScriptsPage.summary(library?.finderScripts ?? [], offText: commandsOff))"
        ) {
          navigation?.path = [FinderScriptsPage.route]
        }
        .padding(.leading, 24)
        .settingsAnchor(.finderScripts)
      }
    }
  }

  /// 一项一行，顺序同菜单里（扩展的 build）；归别的功能的那几项，那个功能开着才列（扩展也只在开着时出）
  private static var rows: [FinderMenuItem] {
    [
      .newFile, .newBeside, .copyPath, .copyName, .copyText, .scanCode,
      .translateText, .pin, .transcribe,
      .transfer, .copyTo, .cut, .compress, .extract, .fixNames, .openWith, .scripts, .hash, .hide,
      .deskAlias, .showHidden, .cleanUp, .erase,
    ].filter { featureOn($0) }
  }

  /// 归别的功能的那几项：翻译图中文字归翻译、钉到屏幕归截图、转文字归转文字插件（mac-native §1 功能开关）
  private static func featureOn(_ item: FinderMenuItem) -> Bool {
    switch item {
    case .translateText: Feature.translate.isOn
    case .pin: Feature.screenshot.isOn
    case .transcribe: Feature.transcribe.isOn
    case .scripts: Feature.launcher.isOn
    default: true
    }
  }

  /// 每一项放哪的快照：偏好变了、真有一项换了地方才换（设置窗挪一下也会发偏好变了的通知，别为它整页重算）
  private static func placements(_ defaults: UserDefaults) -> [FinderMenuItem: FinderMenuItem
    .Placement]
  {
    Dictionary(uniqueKeysWithValues: FinderMenuItem.allCases.map { ($0, $0.placement(defaults)) })
  }

  /// 「在 App 中打开」列的、这台 Mac 上找得到的 App（同扩展：找不到的不出）
  private var installedApps: [String] {
    apps.filter { NSWorkspace.shared.urlForApplication(withBundleIdentifier: $0) != nil }
  }

  /// 右键里会列的脚本（开着的）
  private var shownScripts: [FinderScript] {
    guard scriptsOn else { return [] }
    let settings = LauncherCommands.Settings(aliasesText: "", offText: commandsOff)
    return (library?.finderScripts ?? []).filter {
      settings.isOn(LauncherCommands.scriptID($0))
    }.compactMap { FinderScript($0) }
  }

  /// 预览里我们那几项怎么摆
  private func layout(apps: Int, scripts: [FinderScript]) -> (
    top: [FinderMenuItem.Entry], group: [FinderMenuItem.Entry]
  ) {
    let placements = placements ?? Self.placements(defaults)
    let kinds: [(ext: String, isFolder: Bool)] =
      switch previewTarget {
      case .file: [("txt", false)]
      case .image: [("png", false)]
      case .archive: [("zip", false)]
      case .blank: []
      }
    let matching = scripts.indices.filter { ScriptScope.matches(scripts[$0].when, kinds) }
    return FinderMenuItem.layout(previewTarget, apps: apps, scripts: matching) {
      Self.featureOn($0) ? placements[$0] ?? .off : .off
    }
  }

  // MARK: 高级（12-09 B2：一年改一次的几样）

  @ViewBuilder private var advanced: some View {
    Section("新建文件") {
      LabeledContent {
        HStack(spacing: 8) {
          InfoButton("放进这个文件夹的文件，右键「新建文件 ▸」里就多一项，新建时照它拷一份。", about: "模板文件夹")
          Button("在访达中显示") { NewFile.showTemplates() }
        }
      } label: {
        Text("模板文件夹")
        Text("放进去的任何文件，右键「新建文件」里就多一项")
      }
      .revealsInfo()
      .settingsAnchor(.finderNewFile)
    }
    .gated(by: .finderMenu)
    Section("整理文件") {
      // 访达里的 ⌘X / ⌘V（FinderKeys，issue #33，默认关）
      SettingRow(
        title: "在访达里用 ⌘X 剪切、⌘V 移动", subtitle: "和右键「剪切」是同一个剪切",
        info:
          "剪切之后按 ⌘V 是移动，没剪切时照常粘贴。只管按给访达的：改名、搜索时照常剪切粘贴，别的 App 不受影响；⌘V 的移动是访达自己做的（同 ⌥⌘V），重名时访达会问，撤销按 ⌘Z。要「辅助功能」授权。",
        isNew: navigation.map {
          WhatsNew.marks(section: "在访达里用 ⌘X 剪切、⌘V 移动", of: .finderMenu, in: $0.fresh)
        } ?? false
      ) {
        Toggle("在访达里用 ⌘X 剪切、⌘V 移动", isOn: $keys.revealsRows)
          .toggleStyle(.accentSwitch)
      }
      .onChange(of: keys) { WhatsNew.touch(section: "在访达里用 ⌘X 剪切、⌘V 移动", of: .finderMenu) }
      // 表单开着时从系统设置回来，当 key 的是表单不是设置窗（onSettingsBecameKey 不来）：App 回到前台时重查授权
      .onReceive(
        NotificationCenter.default.publisher(for: NSApplication.didBecomeActiveNotification)
      ) {
        _ in accessChecks += 1
      }
      .settingsAnchor(.finderKeys)
      // 开关关着时不去查授权
      if keys {
        let trusted = accessibilityTrusted ?? Permissions.isAccessibilityTrusted
        if !trusted || keysFailed() {
          LabeledContent {
            Button(Permissions.Kind.accessibility.settingsTitle) {
              Permissions.Kind.accessibility.openSettings()
            }
          } label: {
            // 授权显示有、拦截建不起来（系统记的那份是旧的、被别的软件拦了）：同 设置 › 刘海岛「音量和亮度」那句
            Text(
              plain: trusted
                ? "授权显示给了，却接不住这两个键：在系统设置里把 Kitty Tools 的「辅助功能」关掉再打开"
                : Permissions.lacking("没有「辅助功能」授权，接不住这两个键")
            )
            .foregroundStyle(.orange)
          }
          .id(accessChecks)
        }
      }
    }
    .gated(by: .finderMenu)
    Section("压缩和解压") {
      // 解压后把压缩包移到废纸篓（2026-11-17 拍板 B2，默认关）
      SettingRow(
        title: "解压后把压缩包移到废纸篓", subtitle: "解压成功了才移；在废纸篓里能放回原处",
        info: "右键「解压到这里」「解压到…」解压好了，压缩包挪进废纸篓；解压出错时留在原处。"
      ) {
        Toggle("解压后把压缩包移到废纸篓", isOn: $trashAfterExtract)
          .toggleStyle(.accentSwitch)
      }
      .settingsAnchor(.finderTrashAfterExtract)
    }
    .gated(by: .finderMenu)
  }

  // MARK: 常用文件夹

  private var folderList: some View {
    List(selection: $folderSelection) {
      if folders.isEmpty {
        Text("没有常用文件夹：子菜单里只有最近选过的和「选择文件夹…」").foregroundStyle(.secondary)
      }
      ForEach(folders, id: \.self) { FolderRow(path: $0).tag($0) }
        .onMove { from, to in changeFolders { $0.move(fromOffsets: from, toOffset: to) } }
    }
    .listStyle(.plain)
    .scrollContentBackground(.hidden)
    .orderedListFrame(rows: folders.count)
    .onDeleteCommand(perform: removeFolder)
  }

  private static var storedFolders: [String] {
    UserDefaults.standard.stringArray(forKey: Prefs.finderTransferFolders)
      ?? Prefs.finderTransferDefault
  }

  /// 改列表：从偏好现读再改、写回
  private func changeFolders(_ edit: (inout [String]) -> Void) {
    var list = Self.storedFolders
    edit(&list)
    UserDefaults.standard.set(list, forKey: Prefs.finderTransferFolders)
    folders = list
  }

  private func removeFolder() {
    guard let path = folderSelection else { return }
    changeFolders { $0.removeAll { $0 == path } }
    folderSelection = nil
  }

  /// 选文件夹（可多选），存成 ~ 开头的写法
  private func chooseFolders() {
    let panel = NSOpenPanel()
    panel.canChooseFiles = false
    panel.canChooseDirectories = true
    panel.allowsMultipleSelection = true
    panel.prompt = String(localized: "添加")
    panel.message = String(localized: "选择的文件夹会出现在访达右键的「移动到」「复制到」里")
    guard panel.runModal() == .OK else { return }
    changeFolders { list in
      for url in panel.urls {
        let path = (url.path(percentEncoded: false) as NSString).abbreviatingWithTildeInPath
        if !list.contains(path) { list.append(path) }
      }
    }
  }

  // MARK: 系统设置里的扩展

  /// 15.2 起系统设置里才有访达扩展的入口（15.0、15.1 被 Apple 无意去掉了，开发者论坛 DTS 的说法）
  static var settingsHaveEntry: Bool {
    ProcessInfo.processInfo.isOperatingSystemAtLeast(
      OperatingSystemVersion(majorVersion: 15, minorVersion: 2, patchVersion: 0))
  }

  /// 扩展的 id = App 的 id 加 .finder
  static var extensionID: String {
    "\(Bundle.main.bundleIdentifier ?? "com.yy.kitty-tools.native").finder"
  }

  /// 15.0、15.1 上打开扩展的终端命令
  static var enableCommand: String { "pluginkit -e use -i \(extensionID)" }

  /// 清掉「控制访达」这类自动化授权记录的终端命令（只清本 App 的）
  static var resetAutomationCommand: String {
    "tccutil reset AppleEvents \(Bundle.main.bundleIdentifier ?? "com.yy.kitty-tools.native")"
  }

  /// 包里那个扩展的位置（放行安全软件时要它）
  static var extensionPath: String {
    Bundle.main.builtInPlugInsURL?.appending(path: "KittyToolsFinder.appex").path(
      percentEncoded: false)
      ?? "Kitty Tools.app/Contents/PlugIns/KittyToolsFinder.appex"
  }

  /// 扩展的三种样子（issue #54）：没打开；打开着（在跑，或者访达没开着、看不出来）；打开了、访达开着，扩展却没在跑——
  /// 系统设置里照旧是打开的，右键里一项都没有（安全软件在它第一次跑起来时拦下了、之后一直不让跑）
  enum ExtensionState { case off, on, stalled }

  /// 纯函数：系统记着打开没有、访达在不在跑、扩展在不在跑
  static func extensionState(elected: Bool, finderRunning: Bool, extensionRunning: Bool)
    -> ExtensionState
  {
    guard elected else { return .off }
    return finderRunning && !extensionRunning ? .stalled : .on
  }

  private var isStalled: Bool { extensionStalled ?? stalled }

  /// 屏外截图提供的值优先；实际查询只做一次。切页、重新激活时旧任务的结果不再写回。
  private func readSystem() async {
    guard extensionEnabled == nil || finderAutomation == nil || desktopInICloud == nil else {
      return
    }
    guard
      let status = await FinderSystemReader.shared.read(
        enabled: extensionEnabled, automation: finderAutomation, inICloud: desktopInICloud),
      !Task.isCancelled
    else { return }
    Self.lastSystem = status
    system = status
    guard extensionStalled == nil, extensionEnabled == nil, status.enabled,
      Self.extensionMissing
    else {
      stalled = false
      return
    }
    // 访达刚打开扩展还来不及拉起进程。三秒后重查，期间也可能已经关掉扩展。
    do { try await Task.sleep(for: .seconds(3)) } catch { return }
    guard
      let latest = await FinderSystemReader.shared.read(
        enabled: nil, automation: status.automation, inICloud: status.inICloud),
      !Task.isCancelled
    else { return }
    Self.lastSystem = latest
    system = latest
    stalled = latest.enabled && Self.extensionMissing
  }

  private static var extensionMissing: Bool {
    let running = { !NSRunningApplication.runningApplications(withBundleIdentifier: $0).isEmpty }
    return extensionState(
      elected: true, finderRunning: running(finderID),
      extensionRunning: running(extensionID)) == .stalled
  }

  static func openExtensionSettings() {
    FIFinderSyncController.showExtensionManagementInterface()
  }

  /// 访达的 bundle id（控制访达的授权按它查）
  nonisolated static let finderID = "com.apple.finder"

  /// 桌面或文稿同步在 iCloud 里（系统设置 › Apple 账户 › iCloud 云盘「桌面与文稿文件夹」）：那里右键没有我们的项。
  /// 两路都看：访达自己记的那两个开关（FXICloudDriveDesktop / Documents，只读），文件夹本身是不是 iCloud 的。
  /// ponytail: 开发机没开这项同步，两路都没在开着的机器上验过；有人说橙字该出没出再查
  nonisolated static var desktopInICloud: Bool {
    let finder = UserDefaults(suiteName: "com.apple.finder")
    if finder?.bool(forKey: "FXICloudDriveDesktop") == true
      || finder?.bool(forKey: "FXICloudDriveDocuments") == true
    {
      return true
    }
    return [FileManager.SearchPathDirectory.desktopDirectory, .documentDirectory].contains { kind in
      FileManager.default.urls(for: kind, in: .userDomainMask).first.map {
        FileManager.default.isUbiquitousItem(at: $0)
      } == true
    }
  }

  private var automationButton: LocalizedStringResource {
    (finderAutomation ?? system?.automation) == .denied ? "去打开…" : "授权…"
  }

  /// 没问过：跑一句真要访达回答的 AppleScript（数访达窗口；「return name」AppleScript 自己就答了、不发事件，系统不问，评审），
  /// 让系统弹「想控制“访达”」的框（进程外，要等用户点）；拒绝过：系统设置里手动打开
  private func requestFinderAutomation() {
    guard (finderAutomation ?? system?.automation) != .denied else {
      return Permissions.Kind.automation.openSettings()
    }
    Task {
      _ = try? await Subprocess.run(
        "/usr/bin/osascript", ["-e", "tell application \"Finder\" to count Finder windows"],
        captures: true,
        timeout: .seconds(150))
      accessChecks += 1
    }
  }

  private var iCloudHint: some View {
    Text("你的桌面、文稿同步在 iCloud 里：那里右键没有这些项，用上面的快捷键弹出菜单，或者把「Kitty Tools」按钮放到访达工具栏上。")
      .font(.caption)
      .foregroundStyle(Color(nsColor: .systemOrange))
      .frame(maxWidth: .infinity, alignment: .leading)
      .padding(.horizontal, 10)
  }

  private var oldSystemHint: some View {
    hint(copying: Self.enableCommand, button: "拷贝命令") {
      Text("这台 Mac 的系统设置里没有访达扩展的入口（macOS 15.2 起才有）：在终端里运行「\(Self.enableCommand)」打开它。")
    }
  }

  /// 扩展打开了却没在跑（issue #54）：多半是安全软件在它第一次跑起来时拦下了，之后一直不让跑；系统那边照旧记着「打开了」
  private var stalledHint: some View {
    VStack(alignment: .leading, spacing: 6) {
      hint(copying: Self.extensionPath, button: "拷贝位置") {
        Text(
          "访达扩展没在运行。先试「重新启动访达…」；还不行多半是安全软件在它第一次运行时拦下了：在安全软件的拦截记录或信任列表里放行「KittyToolsFinder」（位置可以拷贝），再点「去重新打开…」把 Kitty Tools 关掉、重新打开。"
        )
      }
      Button("重新启动访达…") { confirmsRelaunch = true }
        .controlSize(.small)
        .padding(.horizontal, 10)
    }
  }

  /// 重新启动访达（12-09 C1，同几家「菜单不出来」时教的第一步）：结束访达的进程，系统马上把它重新开起来、窗口自己回来，
  /// 访达起来时把打开着的扩展重新跑起来。正在访达里拷贝、移动的会停下，所以先问（confirmsRelaunch）。过几秒再看一眼扩展在不在跑
  private func relaunchFinder() {
    Task {
      _ = try? await Subprocess.run("/usr/bin/killall", ["Finder"], timeout: .seconds(5))
      // 访达没起来时看不出扩展在不在跑（extensionState 当没事）：等它起来再给它 3 秒把扩展跑起来，最多等 10 秒
      for _ in 0..<20
      where NSRunningApplication.runningApplications(withBundleIdentifier: Self.finderID).isEmpty {
        try? await Task.sleep(for: .milliseconds(500))
      }
      try? await Task.sleep(for: .seconds(3))
      accessChecks += 1
    }
  }

  /// 控制访达拒绝过：去哪打开；系统设置的列表里没有 Kitty Tools 时（拒绝是别的软件替你点的），用 tccutil 清掉再问一次
  private var deniedHint: some View {
    hint(copying: Self.resetAutomationCommand, button: "拷贝命令") {
      Text(
        "「控制访达」拒绝过：点「去打开…」，在 系统设置 › \(Permissions.privacyPane) › 自动化 里展开 Kitty Tools、打开「访达」。列表里没有 Kitty Tools 的话，在终端里运行「\(Self.resetAutomationCommand)」清掉记录，再回来点「授权…」重新问。"
      )
    }
  }

  /// 页脚里一行橙字 + 一个拷贝按钮（拷贝过的那条按钮换成「已拷贝」）
  private func hint(
    copying value: String, button: LocalizedStringResource, @ViewBuilder text: () -> Text
  ) -> some View {
    HStack(alignment: .firstTextBaseline, spacing: 8) {
      text()
        .font(.caption)
        .foregroundStyle(Color(nsColor: .systemOrange))
        .textSelection(.enabled)
        // 外面再套一层 VStack 时（扩展没在跑那一段）不让它截成一行
        .fixedSize(horizontal: false, vertical: true)
        .frame(maxWidth: .infinity, alignment: .leading)
      Button(copied == value ? "已拷贝" : button) {
        Paster.write(string: value)
        copied = value
      }
      .controlSize(.small)
    }
    .padding(.horizontal, 10)
  }

  // MARK: 用 App 打开

  private var appList: some View {
    List(selection: $selection) {
      if apps.isEmpty {
        Text("右键里不列「在“X”中打开」").foregroundStyle(.secondary)
      }
      ForEach(apps, id: \.self) { AppListRow(bundleID: $0).tag($0) }
        .onMove { from, to in change { $0.move(fromOffsets: from, toOffset: to) } }
    }
    .listStyle(.plain)
    .scrollContentBackground(.hidden)
    .orderedListFrame(rows: apps.count)
    .onDeleteCommand(perform: removeSelected)
  }

  private static var storedApps: [String] { FinderLink.openWithApps }

  /// 改列表：从偏好现读再改、写回（页面上那份可能还没跟上同步刚落下的）
  private func change(_ edit: (inout [String]) -> Void) {
    var list = Self.storedApps
    edit(&list)
    UserDefaults.standard.set(list, forKey: Prefs.finderOpenWithApps)
    apps = list
  }

  private func add(_ bundleID: String) {
    change { list in
      if !list.contains(bundleID) { list.append(bundleID) }
    }
  }

  private func removeSelected() {
    guard let id = selection else { return }
    change { $0.removeAll { $0 == id } }
    selection = nil
  }

  /// 从「应用程序」里选（可多选），按 App 包的 bundle ID 加进来
  private func chooseApps() {
    AppListRow.chooseApps(prompt: "添加", message: "选择的 App 会出现在访达右键里：在“这个 App”中打开")
      .forEach(add)
  }

}

/// 访达右键里一项放哪（FinderMenuItem：第一层 / 收进「Kitty Tools」/ 不显示；名字、说明都从它取）
private struct ItemToggle: View {
  let item: FinderMenuItem
  /// 预览右键的是什么：这种右键里没有这一项时，名字和图标变灰、后面写它什么时候才有（选单照样能改）
  let target: FinderMenuItem.Target
  @AppStorage private var isOn: Bool
  @AppStorage private var isTop: Bool
  /// 改「移动到」时把「复制到」的开关明写下来：0.10.6 及以前两个是一个开关，「移动到关着、复制到没存过」留给迁移认旧写法
  /// （FinderMenuItem.migrateLegacy）
  @AppStorage private var copyToOn: Bool

  init(_ item: FinderMenuItem, target: FinderMenuItem.Target) {
    self.item = item
    self.target = target
    _isOn = AppStorage(wrappedValue: item.defaultOn, item.prefsKey)
    _isTop = AppStorage(wrappedValue: item.defaultTop, item.topKey)
    _copyToOn = AppStorage(
      wrappedValue: FinderMenuItem.copyTo.defaultOn, FinderMenuItem.copyTo.prefsKey)
  }

  private var placement: Binding<FinderMenuItem.Placement> {
    Binding {
      isOn ? (isTop ? .top : .group) : .off
    } set: { placement in
      // 只写变了的那个键（同步不会把没变的当成刚改的）；关掉时不动放哪：再打开回到原来那一层
      if isOn != (placement != .off) {
        if item == .transfer, placement == .off { copyToOn = copyToOn }
        isOn = placement != .off
      }
      if placement != .off, isTop != (placement == .top) { isTop = placement == .top }
    }
  }

  /// 左边是菜单里那个图标和名字（同预览），右边 ⓘ（做法、规则）和三选一；原来那句「在哪右键」的小字不要了：上面的预览就是说明。
  /// 预览切到的那种右键里没有这一项时变灰，名字后面写它什么时候才有（切换时下面跟着变，一看就知道切的是什么）
  var body: some View {
    row
  }

  private var row: some View {
    LabeledContent {
      HStack(spacing: 8) {
        InfoButton(item.info, about: item.title)
        Picker(selection: placement) {
          Text("第一层").tag(FinderMenuItem.Placement.top)
          Text("收进「Kitty Tools」").tag(FinderMenuItem.Placement.group)
          Text("不显示").tag(FinderMenuItem.Placement.off)
        } label: {
          Text(item.title)
        }
        .labelsHidden()
        // 定宽：几行的 ⓘ 和选单对齐（中文「收进「Kitty Tools」」最宽）
        .frame(width: 200, alignment: .trailing)
      }
    } label: {
      let absence = item.absence(in: target)
      HStack(spacing: 8) {
        FinderMenuTile(symbol: FinderMenuItem.Entry(item: item).symbol, color: item.tint)
          .opacity(absence == nil ? 1 : 0.4)
        Text(item.title)
          .foregroundStyle(absence == nil ? .primary : .secondary)
        if let absence {
          Text(plain: absence)
            .font(.subheadline)
            .foregroundStyle(.tertiary)
        }
      }
    }
    .revealsInfo()
  }
}

/// 常用文件夹的一行：访达里的图标和名字，小字是路径；这台 Mac 上没有的写出来
private struct FolderRow: View {
  let path: String

  var body: some View {
    let full = FileMoves.expand(path)
    let exists = FileManager.default.fileExists(atPath: full)
    HStack(spacing: 8) {
      Image(nsImage: NSWorkspace.shared.icon(forFile: full)).resizable().frame(
        width: 16, height: 16)
      Text(FileManager.default.displayName(atPath: full))
        .lineLimit(1)
        .truncationMode(.tail)
      (exists ? Text(verbatim: path) : Text("这台 Mac 上没有"))
        .foregroundStyle(.secondary)
        .lineLimit(1)
        .truncationMode(.middle)
      Spacer(minLength: 0)
    }
    .frame(height: OrderedList.rowHeight - 8)
    .help(path)
    .accessibilityElement(children: .combine)
  }
}

private nonisolated struct FinderSystemStatus: Sendable, Equatable {
  let enabled: Bool
  let automation: Permissions.AutomationState
  let inICloud: Bool
}

/// 串行读系统状态，避免冷启动 FinderSync 的同步 IPC 挡住首帧，也避免来回切页时并发询问。
/// 只返回值，不碰窗口、SwiftUI 或授权请求。已给定的值（截图、复查扩展）不再查。
private actor FinderSystemReader {
  static let shared = FinderSystemReader()

  func read(enabled: Bool?, automation: Permissions.AutomationState?, inICloud: Bool?)
    -> FinderSystemStatus?
  {
    guard !Task.isCancelled else { return nil }
    let elected = enabled ?? FIFinderSyncController.isExtensionEnabled
    guard !Task.isCancelled else { return nil }
    let permission = automation ?? Permissions.automation(FinderMenuTab.finderID)
    guard !Task.isCancelled else { return nil }
    return FinderSystemStatus(
      enabled: elected, automation: permission,
      inICloud: inICloud ?? FinderMenuTab.desktopInICloud)
  }
}

/// 只传回名称和标识符。NSRunningApplication、URL 和 SwiftUI 的 Menu 不跨隔离域。
@Observable private final class FinderAppMenu {
  private(set) var tools: [(bundleID: String, name: String)] = []
  private(set) var running: [(bundleID: String, name: String)] = []

  func refresh() async {
    let result = await Self.scan()
    guard !Task.isCancelled else { return }
    tools = result.tools
    running = result.running
  }

  @concurrent private static func scan() async -> (
    tools: [(bundleID: String, name: String)], running: [(bundleID: String, name: String)]
  ) {
    (installedTools, AppListRow.runningApps)
  }

  /// 这台 Mac 上装着的常用终端和编辑器（FinderLink.knownTools 里找得到的，同几家成熟产品加 App 时给的预设）
  private nonisolated static var installedTools: [(bundleID: String, name: String)] {
    FinderLink.knownTools.compactMap { id in
      NSWorkspace.shared.urlForApplication(withBundleIdentifier: id).map { url in
        var name = FileManager.default.displayName(atPath: url.path(percentEncoded: false))
        if name.hasSuffix(".app") { name.removeLast(4) }
        return (id, name)
      }
    }
  }

}
