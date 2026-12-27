// 设置 › 快捷键（N13）：按 剪贴板与启动器 / 翻译 / 截图与录制 / 便签 / 提醒 / 状态屏 / 启动台 / 刘海岛 / 主界面 分组（HotKeyAction.sections，和菜单栏分节同名同序），每行 = 20 pt 家族色块 +
// 动作名（HotKeyAction.rowTitle：状态屏那一行照它的键实际做的事写，默认「选一个状态进入」）+ 输入框式录制器（HotKeyRecorder）；
// 注册失败（-9868 等）或录制时的提示用 systemOrange 小字写在那一行下面；连按两下缺辅助功能授权时再给一个「去授权」；
// 默认键在这台的键盘布局下会吞字母、没设键的（第五轮体检 E9，HotKeyAction.withheldNote）也写一行。
// 全局的下面是「截图时」两组（2026-11-06 拍板 A3，ShotKeys）：标注工具、出图和操作，只在截图框选和标注里有效；
// 截图功能关着时不列，录屏那一行跟着录制功能。
// 剪贴板、启动器、翻译浮窗里的按键不写进页里，一句话 +「查看全部快捷键…」打开速查表（N11）；这一组页脚右边「全部恢复默认」
// 管整页的键（第五轮体检 U5：先存一份旧的，岛上给「撤销」；issue #67 之前只管截图时的、放在截图那组底下，删掉的全局键点了不回来）。
// 「输密码时加按 ⌃」（2026-12-04，issue #27 第三轮，HotKeyCenter.applyFallbacks）一行开关在速查表那一组前面。
// 再往下「鼠标按键」（MouseButtonsSection，issue #92，2026-12-13）：中键、侧键各做什么；最下面「在这些 App 里停用」
// （HotKeyBlockSection，2026-11-10），鼠标键也跟着它让出。
// 功能页第一组的「快捷键 ›」（HotKeysLink，产品体检 B5）点过来时滚到那一族的那一节、节标题描一圈强调色（navigation.focusedHotKeys，
// 同「全部插件」的 focusedPlugin）：录制框只在这一页，功能页上不另放。
// 顶上一排分段按钮分四类（2026-12-20 用户：快捷键太多、要滚到底；Kind）：文字与搜索、截图与录制（连「截图时」两组）、插件——
// 和侧栏同一套分组，一节归它原本打头那一项的功能在侧栏的组（HotKeyAction.sectionLead：片段是插件，它那一项在「剪贴板与启动器」
// 节里，归文字与搜索）；不归哪个功能的（打开主界面）和整页的设置（输密码时加 ⌃、面板里的按键和
// 「全部恢复默认」、鼠标按键、停用的 App）在「通用」。空了的一类不出；换一类滚回顶上。搜索、「快捷键 ›」直达时先换到那一类。
// 「自己加的」（2026-12-24 用户「按推荐做」，PLAN §10「自己设快捷键」）：在启动器里用 ⌘K「设置快捷键…」给 App、命令、脚本、网页搜索、
// 状态设的键，只列设过的（没设的不摆出来，免得又是一长串），能改能清；东西不在了的橙字标出来。「全部恢复默认」不清它们。

import SwiftUI

struct HotkeysTab: View {
  let center: HotKeyCenter
  /// 那一行为什么空着（E9；截图自检摆出橙字时换掉，不碰真的偏好和键盘布局）
  var withheld: (HotKeyAction) -> String? = { $0.withheldNote }
  /// 「鼠标按键」那一节列脚本命令用（nil = 只列内置的命令）
  var library: ScriptLibrary? = nil
  /// 鼠标按键的拦截（nil = 截图自检：不读授权、不看别的工具）
  var mouse: MouseButtons? = nil
  @Environment(Island.self) private var island: Island?
  /// 截图自检单独画一页时没有导航状态
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?
  @AppStorage(Prefs.hotkeysSecureInputFallback) private var secureInputFallback = true
  /// 先看哪一类（截图自检摆别的类）
  var startKind: Kind = .text
  /// 点过的那一类（nil = startKind）
  @State private var picked: Kind?

  /// 顶上那排分段按钮的一类（和侧栏的分组同名）
  enum Kind: CaseIterable {
    case text, capture, plugins, general

    var title: LocalizedStringResource {
      switch self {
      case .text: SettingsPage.SidebarSection.text.title
      case .capture: SettingsPage.SidebarSection.capture.title
      case .plugins: SettingsPage.plugins.titleResource
      case .general: SettingsPage.general.titleResource
      }
    }

    /// 一个功能的快捷键归哪一类：插件、侧栏的那一组；不归哪个功能的（打开主界面）在通用
    init(_ feature: Feature?) {
      // 按它那几项所在那一节打头的功能归（HotKeyAction.sectionLead：片段是插件，那一项在「剪贴板与启动器」节里，归文字与搜索）
      let lead =
        feature.flatMap { owner in HotKeyAction.allCases.first { $0.feature == owner }?.sectionLead
        } ?? feature
      self =
        if lead?.isPlugin == true {
          .plugins
        } else if lead?.page.section == .text {
          .text
        } else if lead?.page.section == .capture {
          .capture
        } else {
          .general
        }
    }

    /// 这一页的设置项在哪一类（搜索直达时先换过去）；不是这一页的 nil
    init?(_ item: SettingsItem) {
      switch item {
      case .hotkeysPinsClose, .hotkeysShotTools, .hotkeysShotOutput: self = .capture
      case .hotkeysCustom, .hotkeysPanels, .hotkeysBlocked, .hotkeysSecureInput, .hotkeysMouse:
        self = .general
      default: return nil
      }
    }
  }

  /// 有东西的那几类（通用一直有；截图开着时截图与录制至少有「截图时」两组）
  private var kinds: [Kind] {
    let filled = Set(HotKeyAction.sections.map { Kind($0.actions.first?.feature) })
    return Kind.allCases.filter {
      filled.contains($0) || $0 == .general || ($0 == .capture && Feature.screenshot.isOn)
    }
  }

  /// 此刻显示的那一类：点过的、或者起始那类没了（功能关掉了）时退到第一类
  private var shown: Kind {
    let wanted = picked ?? startKind
    return kinds.contains(wanted) ? wanted : kinds[0]
  }

  var body: some View {
    VStack(spacing: 0) {
      Picker(
        "分类",
        selection: Binding {
          shown
        } set: {
          picked = $0
        }
        .nextFrame
      ) {
        ForEach(kinds, id: \.self) { Text($0.title).tag($0) }
      }
      .accentSegmented()
      .labelsHidden()
      // 窄的时候往里缩（不出页面两边）
      .padding(.horizontal, 20)
      .padding(.top, 12)
      list
    }
    // 搜索、「快捷键 ›」直达：先换到那一行 / 那一节所在的类，表单等 0.15 s 再滚
    .onChange(of: navigation?.highlighted, initial: true) { _, item in
      if let kind = item.flatMap(Kind.init) { picked = kind }
    }
    .onChange(of: navigation?.focusedHotKeys, initial: true) { _, feature in
      if let feature { picked = Kind(feature) }
    }
  }

  private var list: some View {
    ScrollViewReader { proxy in
      form
        .task(id: navigation?.focusedHotKeys) {
          guard let feature = navigation?.focusedHotKeys,
            let key = HotKeyAction.sections.first(where: { Self.holds($0, feature) })?.key
          else { return }
          // 等节标题排好再滚。切走后不要让旧任务滚动或清掉下一次直达的描边。
          do { try await Task.sleep(for: .milliseconds(150)) } catch { return }
          guard !Task.isCancelled, navigation?.focusedHotKeys == feature else { return }
          proxy.scrollTo(key, anchor: .top)
          do { try await Task.sleep(for: .seconds(2)) } catch { return }
          if !Task.isCancelled, navigation?.focusedHotKeys == feature {
            navigation?.focusedHotKeys = nil
          }
        }
    }
  }

  /// 这一节里有没有这个功能的快捷键
  private static func holds(_ section: HotKeyAction.Section, _ feature: Feature) -> Bool {
    section.actions.contains { $0.feature == feature }
  }

  private var form: some View {
    let shown = shown
    let sections = HotKeyAction.sections.filter { Kind($0.actions.first?.feature) == shown }
    return Form {
      // 先建前两组。剩下的全局快捷键、截图时的键、其他设置分开补，避免一次建几十个录制框。
      ForEach(sections.prefix(Self.firstScreen), id: \.title, content: globalSection)
      LaterSections {
        ForEach(sections.dropFirst(Self.firstScreen), id: \.title, content: globalSection)
      }
      switch shown {
      case .capture: shotSections
      case .general: generalSections
      case .text, .plugins: EmptyView()
      }
    }
    .formStyle(.grouped)
    .settingsScrollTarget()
    .buildsLaterSections(batches: 3)
    // 换一类：从顶上看起，分批重新建
    .id(shown)
  }

  /// 换到这页时先建的几组全局快捷键（默认大小的窗口里看得见的）
  private static let firstScreen = 2

  private func globalSection(_ section: HotKeyAction.Section) -> some View {
    Section {
      ForEach(section.actions, id: \.self) { action in
        let row = HotKeyRow(target: .global(action), center: center, withheld: withheld)
        // 用户会按自己的说法搜的动作（「取消所有钉图」）：直接落到这一行
        if action == .pinsClose { row.settingsAnchor(.hotkeysPinsClose) } else { row }
      }
    } header: {
      Text(section.title)
        .id(section.key)
        .settingsHighlight(navigation?.focusedHotKeys.map { Self.holds(section, $0) } ?? false)
    }
  }

  /// 截图与录制那一类在全局快捷键下面的两组：截图时的键
  @ViewBuilder private var shotSections: some View {
    if Feature.screenshot.isOn {
      LaterSections(2) {
        Section {
          ForEach(ShotKey.tools, id: \.self) {
            HotKeyRow(target: .shot($0), center: center, withheld: withheld)
          }
        } header: {
          Text("截图时：标注工具")
            .settingsAnchor(.hotkeysShotTools)
          Text("只在截图框选和标注里有效，单个键也行")
        }
      }
      LaterSections(3) {
        Section {
          ForEach(ShotKey.others.filter(\.feature.isOn), id: \.self) {
            HotKeyRow(target: .shot($0), center: center, withheld: withheld)
          }
        } header: {
          Text("截图时：出图和操作")
            .settingsAnchor(.hotkeysShotOutput)
        } footer: {
          SectionFootnote("↩ 拷贝、Esc 退出、⌫ 删除标注、方向键微调、⌘D 复制标注固定不改。")
        }
      }
    }
  }

  /// 自己加的：启动器关着时这些键都不响应，整组不列
  @ViewBuilder private var customSection: some View {
    if Feature.launcher.isOn {
      // 键存在偏好里、不可观察：录上、清掉、同步落下后热键中心 reload 会把 generation 加一，跟着重列
      let _ = center.generation
      let rows = LauncherModel.savedCommandHotKeys().keys
        .map { (id: $0, title: LauncherModel.commandTitle($0)) }
        .sorted { $0.title.localizedStandardCompare($1.title) == .orderedAscending }
      Section {
        if rows.isEmpty {
          Text("还没有自己加的快捷键").foregroundStyle(.secondary)
        }
        ForEach(rows, id: \.id) {
          HotKeyRow(target: .command(id: $0.id, title: $0.title), center: center)
        }
      } header: {
        Text("自己加的").settingsAnchor(.hotkeysCustom)
      } footer: {
        SectionFootnote("在启动器里选中 App、命令、网页搜索这些，按 ⌘K 选「设置快捷键…」，就会列在这里。")
      }
    }
  }

  /// 通用那一类在打开主界面下面的几组：自己加的、输密码时加 ⌃、速查表和「全部恢复默认」、鼠标按键、停用的 App
  private var generalSections: some View {
    LaterSections(2) {
      customSection
      Section {
        SettingRow(
          title: "输密码时加按 ⌃", subtitle: "别的 App 在输密码时，只带 ⌥ 的快捷键加按 ⌃ 照样能用",
          info:
            "别的 App 的密码框拿着键盘时（系统开着安全输入），系统不把只带 ⌥ 的字母、数字、符号快捷键交给任何 App，免得被偷看密码。打开后，那段时间里每个这样的快捷键临时多一个加 ⌃ 的组合（⌥C 那时按 ⌃⌥C），安全输入关了就撤掉，平时不占这些组合；和别的快捷键撞了的不加。终端开着「安全键盘输入」时不加：它会一直开着，加的组合就一直占着。"
        ) {
          Toggle("输密码时加按 ⌃", isOn: $secureInputFallback)
            .toggleStyle(.accentSwitch)
        }
        // 拨了马上按新的开关挂上或撤掉（正挡着的时候）
        .settingsAnchor(.hotkeysSecureInput)
      }
      Section {
        LabeledContent {
          ShortcutsButton()
        } label: {
          Text("面板里的按键")
          Text("剪贴板、启动器、翻译浮窗和截图里按什么键，都在速查表里")
        }
        .settingsAnchor(.hotkeysPanels)
      } footer: {
        HStack(alignment: .firstTextBaseline) {
          SectionFootnote(
            "点录制框后按下新组合，或者快速连按两下 ⌘ ⌥ ⌃ ⇧ 中的一个；Esc 取消，⌫ 清除，右键可恢复默认。连按两下要「辅助功能」授权。")
          Spacer(minLength: 8)
          Button("全部恢复默认", action: resetAll)
            .buttonStyle(.plain)
            .foregroundStyle(Style.brandInk)
            .pointerStyle(.link)
            .font(.subheadline)
        }
      }
      MouseButtonsSection(
        center: center, library: library, mouse: mouse,
        fixedStatus: mouse == nil ? .off : nil, fixedOthers: mouse == nil ? [] : nil)
      HotKeyBlockSection(center: center)
    }
  }

  /// 这一页的键（全局的和截图时的）全部换回默认（U5；issue #67）：先存一份旧的，岛上「已恢复默认」带「撤销」，撤销时整份放回。
  /// 本来就都是默认的不弹岛
  private func resetAll() {
    let before = HotKeyAction.resetAll()
    reloadKeys()
    guard !before.isEmpty else { return }
    island?.show(
      "已恢复默认", detail: "\(before.count) 个快捷键", tone: .success,
      symbol: "arrow.counterclockwise.circle.fill",
      actions: [
        .init("撤销") {
          HotKeyAction.restore(before)
          reloadKeys()
        }
      ])
  }

  /// 各行的录制框跟着 generation 重读；热键停着时（正在录的那一行、截图框选、状态屏）只记下，停的那一方结束时按新的注册
  private func reloadKeys() {
    center.reloadUnlessSuspended()
  }
}

/// 功能页第一组的「快捷键 ›」（产品体检 B5）：行尾是这一族主快捷键的键帽（只读，没设就不画），点了换到快捷键页、
/// 滚到这一族那一节描一圈。不在功能页上另放录制框（两处各一个，改了一处另一处要跟）
struct HotKeysLink: View {
  let feature: Feature
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?

  var body: some View {
    SettingsPushRow(
      title: SettingsPage.hotkeys.titleResource, symbol: SettingsPage.hotkeys.symbol,
      color: SettingsPage.hotkeys.color,
      keys: HotKeyAction.primary(of: feature)?.hotKey?.display
    ) {
      navigation?.page = .hotkeys
      navigation?.focusedHotKeys = feature
    }
  }
}

/// 一行快捷键：色块 + 名字（出问题时下面一行橙字）+ 录制器。插件页第一组也用它（产品体检 A4：启动台、没有刘海时的刘海岛
/// 添加了就落到这一行）：给了 label 就不画色块、行名写 label（页头已经是这个插件的色块）
struct HotKeyRow: View {
  let target: KeyTarget
  let center: HotKeyCenter
  var withheld: (HotKeyAction) -> String? = { $0.withheldNote }
  var label: LocalizedStringResource? = nil
  @State private var message: HotKeyNote?
  /// 刚按下这一行的键：底下亮一块强调色，1.2 s 淡掉（设置焕新 A7）
  @Environment(SettingsPageSession.self) private var session: SettingsPageSession?
  @State private var flashed = false
  /// 主界面藏掉的格子（右键「在主界面显示」，issue #60）
  @AppStorage(Prefs.homeHidden) private var homeHidden = ""

  /// 插件页第一组那一行的行名（显式 key：页名「快捷键」英文是复数）
  static let pluginLabel = LocalizedStringResource(
    "plugin.hotKey", defaultValue: "快捷键", comment: "插件设置页第一组那一行：打开这个插件的快捷键录制框")

  var body: some View {
    row
      // 按下这一行的快捷键：先一下子亮起来，再淡掉
      .background {
        RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
          .fill(Style.brand.opacity(0.16))
          .padding(-6)
          .opacity(flashed ? 1 : 0)
      }
      .onChange(of: center.fireCount) {
        guard session?.active != false, case .global(let action) = target,
          center.lastFired == action
        else { return }
        flashed = true
        Task {
          // 等亮起来那一帧画出去再淡（只让出一下的话，亮和灭可能并进同一帧）
          try? await Task.sleep(for: .milliseconds(40))
          withAnimation(Style.Curve.rowFlash) { flashed = false }
        }
      }
      // 右键「在主界面显示」（issue #60；#59 以后的「拷贝网址」到时候并排放在这里）：主界面里列的动作才有。录制框自己的右键菜单
      // （恢复默认、清除）照旧，点在录制框上出它的
      .contextMenu {
        // App、网页搜索这些不是命令，主界面放不下它们（Home.pinnedCommands）
        if case .command(let id, _) = target, LauncherHotKeyItem(id) == nil {
          Toggle(
            "在主界面显示",
            isOn: Binding {
              Home.pinnedCommands().contains(id)
            } set: {
              Home.setPinned(id, $0)
            })
        } else if case .global(let action) = target, !Home.unlisted.contains(action),
          !Home.fixed.contains(action)
        {
          Toggle(
            "在主界面显示",
            isOn: Binding {
              !Home.Layout.ids(homeHidden).contains(action.rawValue)
            } set: { isOn in
              let hidden = Set(Home.Layout.ids(homeHidden))
              homeHidden = Home.Layout.text(
                hidden: isOn
                  ? hidden.subtracting([action.rawValue]) : hidden.union([action.rawValue]))
            })
        }
      }
  }

  private var row: some View {
    HStack(spacing: 10) {
      if let appIcon {
        Image(nsImage: appIcon).resizable().frame(width: 20, height: 20)
          .accessibilityHidden(true)
      } else if label == nil {
        KindTile(symbol: symbol, color: color, size: 20)
          .accessibilityHidden(true)
      }
      VStack(alignment: .leading, spacing: 2) {
        if let label { Text(plain: label) } else { Text(title) }
        // 要多说一句的（粘贴下一条：什么时候用得着）
        if label == nil, case .global(let action) = target, let note = action.rowNote {
          Text(plain: note)
            .font(.subheadline)
            .foregroundStyle(.secondary)
            .fixedSize(horizontal: false, vertical: true)
        }
        // 录制时的提示和注册不上的原因都写（录上连按两下时两样可能同时有：提醒 + 缺授权）
        ForEach(problems, id: \.text) { HotKeyNoteText(note: $0).font(.subheadline) }
        // 连按两下缺辅助功能授权（拍板 B1）：给了之后热键中心自己重新注册，这一行跟着变
        if case .global(let action) = target, center.needsAccessibility(action) {
          Button("去授权") { Permissions.grant(.accessibility) }
            .buttonStyle(.plain)
            .foregroundStyle(Style.brandInk)
            .pointerStyle(.link)
            .font(.subheadline)
        }
      }
      Spacer(minLength: 8)
      HotKeyRecorder(target: target, center: center, message: $message)
    }
  }

  private var title: String {
    switch target {
    case .global(let action): action.rowTitle
    case .shot(let key): key.title
    case .command(_, let title): title
    // 快捷键页不列触控板手势发的键、鼠标键（鼠标键在自己那一节）、按住说话（在设置 › 转文字）
    case .gesture, .mouse, .mouseKeys, .holdToTalk: target.title
    }
  }

  /// 打开 App 的那几行画它自己的图标
  private var appIcon: NSImage? {
    guard case .command(let id, _) = target, case .app(let bundleID)? = LauncherHotKeyItem(id)
    else { return nil }
    return LauncherHotKeyItem.appURL(bundleID).flatMap { LauncherIcons.icon(for: $0.path) }
  }

  private var symbol: String {
    if case .command(let id, _) = target, let item = LauncherHotKeyItem(id) {
      return item.tile.symbol
    }
    return switch target {
    case .global(let action): action.symbol
    case .shot(let key): key.symbol
    case .command, .gesture: "terminal.fill"
    case .mouse, .mouseKeys: "computermouse.fill"
    case .holdToTalk: HoldToTalk.symbol
    }
  }

  private var color: Color {
    if case .command(let id, _) = target, let item = LauncherHotKeyItem(id) {
      return item.tile.color
    }
    return switch target {
    case .global(let action): action.color
    case .shot: Style.Family.screenshot
    case .command, .gesture: Style.Family.command
    case .mouse, .mouseKeys: Style.Family.keyboard
    case .holdToTalk: Style.Family.screenshot
    }
  }

  /// 先录制时的提示、再注册不上的原因、再为什么默认没占（E9）/ 东西不在了，一样的只写一次
  private var problems: [HotKeyNote] {
    // 键存在偏好里、不可观察：录上、清掉、导入后热键中心 reload 会把 generation 加一，跟着重算
    _ = center.generation
    var reasons: [String?] = []
    switch target {
    case .global(let action): reasons = [center.failureMessage(for: action), withheld(action)]
    case .command(let id, _):
      reasons = [
        center.failureMessage(forCommand: id),
        center.knowsCommand(id) ? nil : String(localized: "这台 Mac 上找不到它了，按了没反应，可以清掉"),
      ]
    default: break
    }
    var seen = Set<String>()
    return ([message] + reasons.map { $0.map { HotKeyNote(text: $0) } })
      .compactMap(\.self).filter { seen.insert($0.text).inserted }
  }
}
