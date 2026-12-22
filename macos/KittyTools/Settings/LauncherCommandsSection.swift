// 设置 › 启动器 › 命令和别名（2026-11-07 拍板 C3 C4，PLAN §10「脚本命令」；真机反馈嫌长，从启动器页挪进推进去的这一页，
// LauncherCommandsPage）：一张「名称 / 别名 / 启用」的表，分四组——我的脚本、自带脚本、关键词命令（open、kill、ip、cb、fy、
// 提醒、汇率…）、系统命令（lock、sleep…），组里按名字排（第二轮 C1：来这一页多半是管自己的脚本，我的排最前）；上面能搜，
// 一排筛选「全部 / 我的脚本 / 自带脚本 / 内置」和「只看开着的」。脚本的图标读不出来、下不下来时名字下面写橙字原因（B2）。
// 别名就是在启动器里要打的那个词：改了旧词不再认，清空就只能按名字搜；和别的命令、网页搜索的关键词撞了那一格描橙框
// （只打这个词时脚本排第一；后面接了空格和文字时内置命令先认，其次脚本，网页搜索的关键词最后）。关掉 = 不出现在搜索里、关键词也不认。只存改过的（LauncherCommands.Settings，跟着设置导出、同步）。
// 脚本那几行：点名字在访达中显示，右键编辑、（我的脚本）移到废纸篓。脚本命令整个关着时脚本那两组变灰。
// 一个自己的脚本都没有时，「我的脚本」组照样列出来，一行「还没有自己的脚本」带「用例子新建」（只在没搜、没筛「只看开着的」时）。
// 每条命令还能设一个快捷键（第三轮 D1，「快捷键」那一列：同快捷键页的录制框，窄一些；和全局快捷键、别的命令一起查重，
// 录错、注册不上的原因写在那一行下面）；按了直接跑，要参数 / 要确认 / 没看过全文的打开启动器做那一步（LauncherModel.runHotKey）。
// 开关、别名变了快捷键怎么跟：AppDelegate 看着偏好变化调 HotKeyCenter.reloadCommandsIfChanged（这一页不另外接）。
// 启动器 ⌘K「改别名…」推进来时（SettingsNavigation.focusedCommand）只列那一条（按 id，同名的复制品不跟着出来）、别名框拿着
// 焦点，上面一行「显示全部」；动一下搜索框或筛选就回到全部（第二轮 D1）。

import SwiftUI

struct LauncherCommandsSection: View {
  /// 脚本库（单测 / 截图自检给固定的）；nil = 只列内置的
  let library: ScriptLibrary?
  @AppStorage(Prefs.launcherCommandAliases) private var aliasesText = ""
  @AppStorage(Prefs.launcherCommandsOff) private var offText = ""
  @AppStorage(Prefs.launcherScripts) private var scriptsOn = true
  @AppStorage(Prefs.launcherWebSearchEngines) private var enginesData: Data?
  @AppStorage(Prefs.launcherAppAliases) private var appAliasesText = ""
  @State private var filter = ""
  @State private var scope = Scope.all
  @State private var onlyOn = false
  @FocusState private var focusedAlias: String?
  /// 「改别名…」要的那一行：只列它
  @State private var only: String?
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?
  @Environment(Island.self) private var island: Island?
  /// 快捷键的录制框要它（单测 / 截图自检里没有：那一列空着）
  @Environment(HotKeyCenter.self) private var center: HotKeyCenter?

  /// 上面那一排筛选
  enum Scope: CaseIterable {
    case all, mine, bundled, builtIn

    /// 一排分段控件，英文要短（短说法；组标题照旧是全称）
    var title: LocalizedStringResource {
      switch self {
      case .all: "全部"
      case .mine:
        LocalizedStringResource(
          "launcher.commands.mine", defaultValue: "我的脚本", comment: "命令表的筛选（短说法）：我的脚本")
      case .bundled:
        LocalizedStringResource(
          "launcher.commands.bundled", defaultValue: "自带脚本", comment: "命令表的筛选（短说法）：自带脚本")
      case .builtIn:
        LocalizedStringResource(
          "launcher.commands.builtIn", defaultValue: "内置", comment: "命令表的筛选：内置的命令")
      }
    }

    func contains(_ group: Row.Group) -> Bool {
      switch self {
      case .all: true
      case .mine: group == .mine
      case .bundled: group == .bundled
      case .builtIn: group == .keyword || group == .system
      }
    }
  }

  /// 表里的一行
  struct Row: Identifiable {
    enum Group: CaseIterable {
      case mine, bundled, keyword, system

      var title: LocalizedStringResource {
        switch self {
        case .mine: "我的脚本"
        case .bundled: "自带脚本"
        case .keyword: "关键词命令"
        case .system: "系统命令"
        }
      }
    }

    let id: String
    let title: String
    /// 标题的中文原文（内置命令、系统命令；脚本是头部另写的那种语言的标题）：英文界面里打中文也筛得到
    var original: String?
    /// 名字后面的小字（脚本的文件名）
    var detail: String?
    let symbol: String
    var icon: ScriptCommand.Icon?
    var iconDark: ScriptCommand.Icon?
    /// 原来的别名（关键词命令的关键词、脚本头部写的 keyword）
    let keyword: String?
    let group: Group
    var script: ScriptCommand?
  }

  private var settings: LauncherCommands.Settings {
    LauncherCommands.Settings(aliasesText: aliasesText, offText: offText)
  }

  /// 全部的行：我的脚本、自带脚本、关键词命令、系统命令，组里按名字排（纯函数，配单测）
  static func rows(scripts: [ScriptCommand]) -> [Row] {
    let keyword = LauncherCommands.builtIns.map {
      Row(
        id: $0.id, title: $0.title, original: $0.chinese, symbol: $0.symbol, keyword: $0.keyword,
        group: .keyword)
    }
    let system = SystemCommand.allCases.map {
      Row(
        id: LauncherCommands.systemID($0.rawValue), title: $0.title,
        original: $0.titleResource.chinese, symbol: $0.symbol, keyword: $0.rawValue, group: .system)
    }
    let scripts = scripts.map {
      Row(
        id: LauncherCommands.scriptID($0), title: $0.title, original: $0.otherTitle,
        detail: $0.fileName,
        symbol: "terminal.fill", icon: $0.icon, iconDark: $0.iconDark, keyword: $0.keyword,
        group: $0.isBundled ? .bundled : .mine, script: $0)
    }
    let all = scripts + keyword + system
    return Row.Group.allCases.flatMap { group in
      all.filter { $0.group == group }.sorted {
        $0.title.localizedStandardCompare($1.title) == .orderedAscending
      }
    }
  }

  var body: some View {
    let settings = settings
    let all = Self.rows(scripts: library?.scripts ?? [])
    let conflicts = LauncherCommands.conflicts(
      all.map { ($0.id, settings.alias($0.id, default: $0.keyword)) },
      engineKeywords: SearchEngineDetail.decode(enginesData).map(\.keyword),
      appAliases: AppAliases(text: appAliasesText).words)
    // 筛选和查重总是用完整列表，分批只限制创建编辑框、录制框和开关的数量。
    // ⌘K 直达在第一帧就只画目标，避免先建普通列表又把它拆掉。
    let requested = only ?? navigation?.focusedCommand
    let single = requested.flatMap { id in all.first { $0.id == id } }
    let shown =
      single.map { [$0] }
      ?? Self.filter(all, by: filter, scope: scope, onlyOn: onlyOn, settings: settings)
    Section {
      TextField("搜索命令", text: showingAll($filter), prompt: Text("按名字或别名找"))
        .textFieldStyle(.roundedBorder)
        .labelsHidden()
      HStack {
        Picker("显示", selection: showingAll($scope)) {
          ForEach(Scope.allCases, id: \.self) { Text($0.title).tag($0) }
        }
        .accentSegmented()
        .labelsHidden()
        .fixedSize()
        Spacer()
        Toggle("只看开着的", isOn: showingAll($onlyOn))
          .toggleStyle(.checkbox)
      }
      if let row = single {
        HStack {
          Text("只列出了「\(row.title)」").foregroundStyle(.secondary)
          Spacer()
          Button("显示全部") { only = nil }
        }
      }
      HStack {
        Text("名称")
        Spacer()
        Text("别名").frame(width: Self.aliasWidth, alignment: .leading)
        if center != nil {
          Text("快捷键").frame(width: Self.hotKeyWidth, alignment: .leading)
        }
        Text("启用").frame(width: Self.toggleWidth, alignment: .trailing)
      }
      .font(.system(size: Style.FontSize.caption, weight: .semibold))
      .foregroundStyle(.secondary)
      .accessibilityHidden(true)
      let emptyMine =
        library?.hasNoOwnScripts == true && single == nil && !onlyOn
        && filter.trimmingCharacters(in: .whitespaces).isEmpty && scope.contains(.mine)
      ForEach(Row.Group.allCases, id: \.self) { group in
        let rows = shown.filter { $0.group == group }
        if group == .mine, emptyMine {
          Text(group.title)
            .font(.system(size: Style.FontSize.caption, weight: .semibold))
            .foregroundStyle(.tertiary)
            .accessibilityAddTraits(.isHeader)
          HStack {
            Text("还没有自己的脚本").foregroundStyle(.secondary)
            Spacer()
            Button("用例子新建") { library?.newExample(island: island) }
          }
          .disabled(!scriptsOn)
        }
        if let start = shown.firstIndex(where: { $0.group == group }) {
          // 每组只让这个小视图观察批次。组内复用同一个 ForEach 和行 ID，追加时不重算筛选和冲突。
          CommandGroup(rows: rows, start: start, total: shown.count, emptyMine: emptyMine) { row in
            CommandRow(
              row: row, alias: aliasBinding(row), isOn: onBinding(row),
              conflicted: conflicts.contains(row.id), focus: $focusedAlias, center: center,
              refresh: { library?.refresh() }
            )
            .disabled(row.script != nil && !scriptsOn)
          }
        }
      }
      if shown.isEmpty, !emptyMine {
        Text(filter.isEmpty ? "这里还没有" : "没有找到「\(filter)」").foregroundStyle(.secondary)
      }
    } footer: {
      SectionFootnote(
        !shown.contains { conflicts.contains($0.id) }
          ? "别名就是在启动器里要打的那个词，改了以后原来的词不再认；清空就只能按名字搜。关掉的不出现在搜索里。"
          : "描了橙框的别名重复了（也算网页搜索的关键词和应用别名）：只打这个词时脚本排第一；后面接了空格和文字时，内置命令先认，其次脚本，网页搜索最后。改一个吧。")
    }
    .onAppear { focus(in: all) }
    .onChange(of: navigation?.focusedCommand) { focus(in: all) }
  }

  /// 搜索框、筛选被人动了：不再只列「改别名…」那一行
  private func showingAll<Value>(_ binding: Binding<Value>) -> Binding<Value> {
    Binding {
      binding.wrappedValue
    } set: {
      only = nil
      binding.wrappedValue = $0
    }
  }

  /// 启动器 ⌘K「改别名…」要的那一行：只列它，等这一行出来再把焦点给它的别名框
  private func focus(in rows: [Row]) {
    guard let id = navigation?.focusedCommand else { return }
    navigation?.focusedCommand = nil
    guard rows.contains(where: { $0.id == id }) else { return }
    only = id
    Task {
      await Task.yield()
      focusedAlias = id
    }
  }

  static let aliasWidth: CGFloat = 110
  static let hotKeyWidth: CGFloat = 116
  static let toggleWidth: CGFloat = 44

  /// 筛选：哪几组、只看开着的、搜索框（名字、别名、文件名里带着这几个字的，不分大小写）
  static func filter(
    _ rows: [Row], by text: String, scope: Scope = .all, onlyOn: Bool = false,
    settings: LauncherCommands.Settings
  ) -> [Row] {
    let rows = rows.filter { scope.contains($0.group) && (!onlyOn || settings.isOn($0.id)) }
    let needle = LauncherMatch.fold(text.trimmingCharacters(in: .whitespaces))
    guard !needle.isEmpty else { return rows }
    return rows.filter { row in
      [row.title, row.original, row.detail, settings.alias(row.id, default: row.keyword)]
        .compactMap { $0 }
        .contains { LauncherMatch.fold($0).contains(needle) }
    }
  }

  private func aliasBinding(_ row: Row) -> Binding<String> {
    // 显示存着的原样（打字时光标不跳）；比的时候才折叠
    Binding {
      let text = aliasesText
      guard !text.isEmpty else { return row.keyword ?? "" }
      return LauncherCommands.Settings(aliasesText: text, offText: "").aliases[row.id] ?? row
        .keyword ?? ""
    } set: { text in
      var settings = settings
      settings.setAlias(text, for: row.id, default: row.keyword)
      aliasesText = settings.aliasesText
    }
  }

  private func onBinding(_ row: Row) -> Binding<Bool> {
    Binding {
      let text = offText
      return text.isEmpty || LauncherCommands.Settings(aliasesText: "", offText: text).isOn(row.id)
    } set: { on in
      var settings = settings
      settings.set(on, for: row.id)
      offText = settings.offText
    }
  }
}

private struct CommandGroup<Content: View>: View {
  let rows: [LauncherCommandsSection.Row]
  let start: Int
  let total: Int
  let emptyMine: Bool
  let content: (LauncherCommandsSection.Row) -> Content
  @Environment(\.settingsBatch) private var batch

  var body: some View {
    let count =
      LauncherCommandsPage.limit(total: total, batch: batch?.value ?? .max, emptyMine: emptyMine)
      - start
    if count > 0, let group = rows.first?.group {
      Text(group.title)
        .font(.system(size: Style.FontSize.caption, weight: .semibold))
        .foregroundStyle(.tertiary)
        .accessibilityAddTraits(.isHeader)
      ForEach(rows.prefix(count), content: content)
    }
  }
}

/// 推进去的那一页：页头 + 那张表
struct LauncherCommandsPage: View {
  static let route = "page:launcher-commands"
  // 默认窗口里「我的脚本」空组的标题和新建提示占了两行，第八条命令在屏外（2026-12-16 页头不再重复标题，首屏多露一行）。
  private static func firstRows(emptyMine: Bool) -> Int { emptyMine ? 7 : 8 }
  private static let batchSize = 5

  private static func batches(for total: Int, emptyMine: Bool) -> Int {
    (max(0, total - firstRows(emptyMine: emptyMine)) + batchSize - 1) / batchSize
  }

  // 首屏之后均分，每批最多五行，别为最后一行单独重排整个表单。
  fileprivate static func limit(total: Int, batch: Int, emptyMine: Bool) -> Int {
    let firstRows = firstRows(emptyMine: emptyMine)
    let batches = batches(for: total, emptyMine: emptyMine)
    guard batch < batches else { return total }
    let remaining = total - firstRows
    return firstRows + batch * (remaining / batches) + min(batch, remaining % batches)
  }

  private var batches: Int {
    let count =
      (library?.scripts.count ?? 0) + LauncherCommands.builtIns.count + SystemCommand.allCases.count
    return Self.batches(for: count, emptyMine: library?.hasNoOwnScripts == true)
  }
  let library: ScriptLibrary?

  var body: some View {
    VStack(spacing: 0) {
      DetailHeader(title: "命令和别名", status: "改在启动器里要打的词，关掉用不上的") {
        KindTile(symbol: "command", color: Style.Family.text, size: 40)
      } trailing: {
        // 表里右键的「在主界面显示」看不见：页头行尾 ⓘ 里说一句
        InfoButton(
          "在表里右键一行，选「在主界面显示」：点菜单栏图标打开的主界面里多一格，点它就跑这条命令。", about: "在主界面显示"
        )
      }
      .revealsInfo()
      // 表单填满页头下方剩余空间。导航栈测量页头和占位，避免逐次探测表单的理想尺寸。
      Color.clear.overlay {
        Form { LauncherCommandsSection(library: library) }
          .formStyle(.grouped)
          .buildsLaterSections(batches: batches, settleEditors: true)
      }
    }
    .navigationTitle("命令和别名")
  }
}

/// 右边几列都是定宽，只有命令名伸缩。只按给定的宽度排一次，免得 HStack 逐列试探最小和最大尺寸。
private struct CommandColumns: Layout {
  let alias: CGFloat
  let recorder: CGFloat
  let toggle: CGFloat
  let rowHeight: CGFloat?

  // 名称前面是 20 pt 图标和 10 pt 间距，后面留出两处间距和 8 pt 最小空白。
  private var nameInsets: CGFloat { 30 + 28 }
  private var controls: CGFloat { alias + 10 + (recorder > 0 ? recorder + 10 : 0) + toggle }

  func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
    // 单行的高度由录制框确定，名称按最终宽度截断。表单探测理想尺寸时不需要先量标题和文件名。
    let width = proposal.width.flatMap { $0.isFinite ? $0 : nil } ?? controls + nameInsets
    if let rowHeight { return CGSize(width: width, height: rowHeight) }
    // 自定义图标可能异步补一行错误说明。没有录制框时也按内容本身取高度。
    let height = subviews.reduce(CGFloat.zero) { max($0, $1.sizeThatFits(.unspecified).height) }
    return CGSize(width: width, height: height)
  }

  func placeSubviews(
    in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()
  ) {
    let start = bounds.maxX - controls
    func put(_ index: Int, _ x: CGFloat, width: CGFloat? = nil) {
      subviews[index].place(
        at: CGPoint(x: x, y: bounds.midY), anchor: .leading,
        proposal: ProposedViewSize(width: width, height: nil))
    }
    put(0, bounds.minX)
    put(1, bounds.minX + 30, width: max(0, bounds.width - controls - nameInsets))
    put(2, start, width: alias)
    if recorder > 0 { put(3, start + alias + 10) }
    subviews[subviews.count - 1].place(
      at: CGPoint(x: bounds.maxX, y: bounds.midY), anchor: .trailing, proposal: .unspecified)
  }
}

// 保留系统开关和文本框，按命令行直接更新原生控件，减少追加每批时表单和焦点的重复排版。
// 行 ID 不变时保留控件，筛选、刷新或从其他地方改偏好后始终使用最新的绑定。
private struct CommandSwitch: NSViewRepresentable {
  let title: String
  @Binding var isOn: Bool
  @Environment(\.isEnabled) private var isEnabled

  func makeCoordinator() -> Coordinator { Coordinator($isOn) }

  func makeNSView(context: Context) -> NSSwitch {
    let control = NSSwitch()
    control.target = context.coordinator
    control.action = #selector(Coordinator.changed(_:))
    return control
  }

  func sizeThatFits(_ proposal: ProposedViewSize, nsView: NSSwitch, context: Context) -> CGSize? {
    nsView.intrinsicContentSize
  }

  func updateNSView(_ control: NSSwitch, context: Context) {
    context.coordinator.isOn = $isOn
    control.setAccessibilityLabel(String(localized: "启用「\(title)」"))
    if control.isEnabled != isEnabled { control.isEnabled = isEnabled }
    if (control.state == .on) != isOn { control.state = isOn ? .on : .off }
  }

  final class Coordinator: NSObject {
    var isOn: Binding<Bool>
    init(_ isOn: Binding<Bool>) { self.isOn = isOn }
    @objc func changed(_ sender: NSSwitch) { isOn.wrappedValue = sender.state == .on }
  }
}

private struct CommandAliasField: NSViewRepresentable {
  @Binding var text: String
  @Environment(\.isEnabled) private var isEnabled

  func makeCoordinator() -> Coordinator { Coordinator($text) }

  func makeNSView(context: Context) -> NSTextField {
    let field = NSTextField()
    field.bezelStyle = .roundedBezel
    field.font = .monospacedSystemFont(ofSize: Style.FontSize.code, weight: .regular)
    field.placeholderString = String(localized: "无")
    field.usesSingleLineMode = true
    field.cell?.isScrollable = true
    field.delegate = context.coordinator
    return field
  }

  // 列宽固定，别名长度不参与表单测宽。高度跟随系统圆角输入框。
  func sizeThatFits(_ proposal: ProposedViewSize, nsView: NSTextField, context: Context) -> CGSize?
  {
    CGSize(width: LauncherCommandsSection.aliasWidth, height: nsView.intrinsicContentSize.height)
  }

  func updateNSView(_ field: NSTextField, context: Context) {
    context.coordinator.text = $text
    if field.isEnabled != isEnabled { field.isEnabled = isEnabled }
    // 不回写同一个值，也不打断输入法组字。
    if field.stringValue != text, (field.currentEditor() as? NSTextView)?.hasMarkedText() != true {
      field.stringValue = text
    }
  }

  final class Coordinator: NSObject, NSTextFieldDelegate {
    var text: Binding<String>
    init(_ text: Binding<String>) { self.text = text }

    func controlTextDidChange(_ notification: Notification) {
      guard let field = notification.object as? NSTextField else { return }
      text.wrappedValue = field.stringValue
    }
  }
}

/// 表里的一行：图标 + 名字（脚本另有文件名），别名输入框（撞了描橙框），快捷键录制框，开关；录错、注册不上的原因写在下面
private struct CommandRow: View {
  let row: LauncherCommandsSection.Row
  @Binding var alias: String
  @Binding var isOn: Bool
  let conflicted: Bool
  var focus: FocusState<String?>.Binding
  let center: HotKeyCenter?
  /// 复制、移到废纸篓之后重读脚本库
  var refresh: () -> Void = {}
  /// 录快捷键时的提示（缺修饰键、重复）
  @State private var message: String?
  @Environment(Island.self) private var island: Island?

  var body: some View {
    VStack(alignment: .leading, spacing: 4) {
      // 分组表单反复探测行宽时只量外框。带自定义图标的脚本要给第二行提示留出空间。
      if center != nil && row.icon == nil && row.iconDark == nil {
        Color.clear.frame(height: HotKeyRecorder.height).overlay { line }
      } else {
        line
      }
      if let problem {
        Text(problem)
          .font(.system(size: Style.FontSize.caption))
          .foregroundStyle(Color(nsColor: .systemOrange))
          .fixedSize(horizontal: false, vertical: true)
          .frame(maxWidth: .infinity, alignment: .trailing)
      }
    }
  }

  /// 先录制时的提示、再注册不上的原因（开着的才看）
  private var problem: String? {
    message ?? (isOn ? center?.failureMessage(forCommand: row.id) : nil)
  }

  private var line: some View {
    CommandColumns(
      alias: LauncherCommandsSection.aliasWidth,
      recorder: center == nil ? 0 : LauncherCommandsSection.hotKeyWidth,
      toggle: LauncherCommandsSection.toggleWidth,
      rowHeight: center != nil && row.icon == nil && row.iconDark == nil
        ? HotKeyRecorder.height : nil
    ) {
      icon
      if row.script == nil {
        Text(row.title).lineLimit(1)
      } else {
        VStack(alignment: .leading, spacing: 1) {
          HStack(spacing: 6) {
            Text(row.title).lineLimit(1).truncationMode(.tail)
            if let detail = row.detail {
              Text(detail)
                .font(.system(size: Style.FontSize.caption))
                .foregroundStyle(.secondary)
                .lineLimit(1)
                .truncationMode(.middle)
            }
          }
          if let iconProblem {
            Text(iconProblem)
              .font(.system(size: Style.FontSize.caption))
              .foregroundStyle(Color(nsColor: .systemOrange))
              .lineLimit(1)
              .truncationMode(.tail)
          }
        }
        .contentShape(.rect)
        // 点脚本的名字在访达中显示（拍板 C3）；悬停有提示、读屏能当动作用（第三轮评审：原来事先看不出来）
        .onTapGesture { reveal() }
        .help("在访达中显示")
        .accessibilityActions { Button("在访达中显示", action: reveal) }
      }
      CommandAliasField(text: $alias)
        .focused(focus, equals: row.id)
        .overlay {
          if conflicted {
            RoundedRectangle(cornerRadius: 5, style: .continuous)
              .strokeBorder(Color(nsColor: .systemOrange), lineWidth: 1.5)
              .allowsHitTesting(false)
          }
        }
        .accessibilityLabel("「\(row.title)」的别名")
        .accessibilityValue(conflicted ? String(localized: "\(alias)，和别的重复了") : alias)
      if let center {
        HotKeyRecorder(
          target: .command(id: row.id, title: row.title), center: center, message: $message,
          width: LauncherCommandsSection.hotKeyWidth)
      }
      // NSSwitch 跟不了强调色（Shell/Accent.swift 文件头的 ponytail）；用它是为了直达末行时走 target/action、不把上一批行的绑定写回偏好
      CommandSwitch(title: row.title, isOn: $isOn)
        .controlSize(.mini)
    }
    .opacity(isOn ? 1 : 0.55)
    .contextMenu {
      // 放到主界面（issue #60 第 3 批）：点那一格 = 按这条命令的快捷键
      Toggle(
        "在主界面显示",
        isOn: Binding {
          Home.pinnedCommands().contains(row.id)
        } set: {
          Home.setPinned(row.id, $0)
        })
      Divider()
      if let script = row.script {
        Button("在访达中显示", action: reveal)
        if script.isBundled {
          // 复制出来的那份和自带的同一个关键词：把自带的关掉，启动器里只剩自己那份（拍板 D2「用你的」）
          Button("复制一份到我的脚本") {
            if ScriptLibrary.copyBundled(script) != nil {
              isOn = false
              refresh()
            }
          }
        } else {
          // 自带的在 App 包里，不在原地改（复制一份再改）
          Button("编辑脚本") { ScriptLibrary.edit(script.path) }
          Divider()
          Button("移到废纸篓", role: .destructive) { recycle(script) }
        }
      }
    }
  }

  /// 移到废纸篓：岛上说一声、带「撤销」挪回原处（第五轮体检 U5①，同启动器 ⌘K「移到废纸篓」）
  private func recycle(_ script: ScriptCommand) {
    let original = URL(filePath: script.path)
    Task {
      do {
        // 只移一样：按原网址查不到（网址的写法差一点）就取唯一那一项
        let moved = try await NSWorkspace.shared.recycle([original])
        let trashed = moved[original] ?? moved.values.first
        refresh()
        island?.show(
          "已移到废纸篓「\(script.title)」", symbol: "trash.circle.fill",
          actions: trashed.map {
            [LauncherModel.putBack($0, to: original, island: island, done: refresh)]
          }
            ?? [])
      } catch {
        refresh()
        island?.show("没能移到废纸篓", detail: "\(error.localizedDescription)", tone: .error)
      }
    }
  }

  private func reveal() {
    guard let script = row.script else { return }
    NSWorkspace.shared.activateFileViewerSelecting([URL(filePath: script.path)])
  }

  @ViewBuilder private var icon: some View {
    let fallback = KindTile(symbol: row.symbol, color: Style.Family.text, size: 20)
    if let icon = row.icon {
      ScriptIconView(icon: icon, dark: row.iconDark, size: 20, fallback: fallback)
    } else {
      fallback
    }
  }

  /// 脚本的图标读不出来、下不下来的原因（B2）
  private var iconProblem: String? {
    [row.icon, row.iconDark].compactMap { $0.flatMap(ScriptIcons.shared.failure(for:)) }.first
  }
}
