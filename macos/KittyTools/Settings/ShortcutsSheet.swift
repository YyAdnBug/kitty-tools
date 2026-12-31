// 快捷键速查表（N11，mac-whisker §6 设置）：设置各页不写整段按键说明，只留一句话 +「查看全部快捷键…」
// （`ShortcutsButton`，哪一页都能直接放），点开是这张 sheet：左栏按设置页分类（20 pt 家族色块 + 页名，顶上搜索框），
// 右边只列选中那一类的几组（20 pt 家族色块 + 组名，Whisker 键帽）。从哪一页点开就停在哪一类（2026-10-26 用户报：
// 原来是一整条长表 + 顶上三排跳转胶囊，从哪页点开都停在最上面的剪贴板）；搜索框一打开就有焦点，打字跨类找
// （说明、按键、组名都算），↑↓ 换类，Esc 先清空搜索再关。
// 全局快捷键从 HotKeyAction 实时读（当前设的组合）；面板里的按键散在各面板的按键处理里、没有集中定义，
// 就集中写在本文件的 groups 里，每组注明对应的规则章节和代码。改了面板按键要同步这里（mac-whisker §10 第 7 条）。

import SwiftUI

/// 「查看全部快捷键…」文字按钮，自己管 sheet 的开关，任何设置页都能直接放；打开时停在按钮所在那一页的那一类
struct ShortcutsButton: View {
  @State private var isPresented = false
  /// 设置窗里有（SettingsRoot 放进环境）；截图自检单独渲染一页时没有
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?

  var body: some View {
    Button("查看全部快捷键…") { isPresented = true }
      .buttonStyle(.plain)
      .foregroundStyle(Style.brandInk)
      .pointerStyle(.link)
      .sheet(isPresented: $isPresented) { Self.sheet(page: navigation?.page).appAccent() }
  }

  /// 速查表 sheet（这个按钮和启动器的「快捷键速查表」共用），按打开时窗口的可用高度定高。page：停在哪一类
  static func sheet(page: SettingsPage? = nil) -> some View {
    ShortcutsSheet(page: page).frame(
      width: ShortcutsSheet.width,
      height: sheetHeight(available: NSApp.keyWindow?.contentLayoutRect.height ?? 548))
  }

  /// sheet 挂在设置窗工具栏下沿，不能比窗口内容区（去掉工具栏）高：设置窗默认 600、最小 460，工具栏约 52。
  /// 按打开时窗口的可用高度取，最高 520，最矮 360（内容在 ScrollView 里）
  static func sheetHeight(available: CGFloat) -> CGFloat {
    min(520, max(360, available - 16))
  }
}

struct ShortcutsSheet: View {
  /// 整张的宽（设置窗最窄 700，放得下）：左栏 168 + 右边，右边的卡片约 470 宽
  static let width: CGFloat = 680
  private static let sidebarWidth: CGFloat = 168

  @Environment(\.dismiss) private var dismiss
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @State private var selection: SettingsPage
  @State private var query: String
  @State private var searchFocused = false
  @Namespace private var highlight

  /// page：从哪一页点开就停在哪一类（不是速查表里的一类——快捷键页、启动器里打开的——停在第一类）；
  /// query：截图自检摆搜索中的样子
  init(page: SettingsPage? = nil, query: String = "") {
    let sections = Self.sections(Self.groups)
    _selection = State(
      initialValue: page.flatMap { sections.contains($0) ? $0 : nil } ?? sections.first ?? .general)
    _query = State(initialValue: query)
  }

  var body: some View {
    let groups = Self.groups
    let searching = !query.trimmingCharacters(in: .whitespaces).isEmpty
    let shown =
      searching ? Self.matching(groups, query: query) : groups.filter { $0.page == selection }
    VStack(spacing: 0) {
      header
      HStack(spacing: 0) {
        sidebar(Self.sections(groups), searching: searching)
        Hairline(vertical: true)
        ScrollView {
          VStack(alignment: .leading, spacing: 18) {
            ForEach(shown) { GroupCard(group: $0) }
          }
          .padding(.horizontal, 20)
          .padding(.vertical, 14)
          .frame(maxWidth: .infinity, alignment: .leading)
        }
        // 换一类从顶上看起；搜索中打字不回顶
        .id(searching ? "搜索" : selection.rawValue)
        .overlay {
          if shown.isEmpty {
            Text("没有匹配的快捷键").font(.callout).foregroundStyle(.secondary)
          }
        }
      }
      .overlay(alignment: .top) { Hairline() }
      HStack {
        Spacer()
        // 主按钮 = ↩（defaultAction）；Esc 靠下面那个看不见的 cancelAction 按钮（同欢迎引导）。焦点在搜索框里时
        // 这两个键由 command 接
        Button("完成") { dismiss() }
          .buttonStyle(BrandButtonStyle())
          .keyboardShortcut(.defaultAction)
      }
      .padding(.horizontal, 20)
      .frame(height: 52)
      .overlay(alignment: .top) { Hairline() }
    }
    .background {
      Button("关闭") { dismiss() }
        .keyboardShortcut(.cancelAction)
        .opacity(0)
        .frame(width: 0, height: 0)
        .accessibilityHidden(true)
    }
  }

  /// 页头：40 pt 色块 + 标题 + 说明
  private var header: some View {
    HStack(spacing: 12) {
      KindTile(symbol: SettingsPage.hotkeys.symbol, color: Style.Family.keyboard, size: 40)
      VStack(alignment: .leading, spacing: 2) {
        Text("快捷键速查").font(.title2.weight(.semibold))
        Text("标着「全局」的在任何 App 里都能按，可到 设置 › 快捷键 里改；其余是面板和设置窗里的按键。")
          .font(.callout).foregroundStyle(.secondary)
          .fixedSize(horizontal: false, vertical: true)
      }
      Spacer(minLength: 0)
    }
    .accessibilityElement(children: .combine)
    .padding(.horizontal, 20)
    .padding(.top, 18)
    .padding(.bottom, 14)
  }

  /// 左栏：搜索框 + 一类一行（20 pt 色块 + 页名，同设置侧栏）。选中是中性的一块灰，换类时滑过去（snap）；搜索中不标选中。
  /// 设置窗最矮时九类放不下，类的那一列自己滚（搜索框不跟着滚）
  private func sidebar(_ sections: [SettingsPage], searching: Bool) -> some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
    return VStack(alignment: .leading, spacing: 0) {
      HStack(spacing: 6) {
        Image(systemName: "magnifyingglass")
          .font(.system(size: 12, weight: .medium))
          .foregroundStyle(.tertiary)
        // 对话框式输入框：一打开就拿焦点，直接打字就是搜
        CommandTextField(
          text: $query, placeholder: String(localized: "搜索快捷键"), isDialogField: true, fontSize: 13,
          onCommand: { command($0, sections: sections, searching: searching) },
          onFocusChange: { searchFocused = $0 })
      }
      .padding(.horizontal, 8)
      .frame(height: 28)
      .modifier(InputBox(isFocused: searchFocused))
      .padding(10)
      ScrollView {
        VStack(spacing: 2) {
          ForEach(sections) { page in
            let selected = !searching && page == selection
            Button {
              choose(page)
            } label: {
              HStack(spacing: 8) {
                KindTile(symbol: page.symbol, color: page.color, size: 20)
                Text(page.title)
                Spacer(minLength: 0)
              }
              .padding(.horizontal, 6)
              .frame(height: 28)
              .background {
                if selected {
                  shape.fill(Style.selectedFill)
                    .overlay(shape.contrastSelectionBorder())
                    .matchedGeometryEffect(id: "selection", in: highlight)
                }
              }
              .contentShape(.rect)
            }
            .buttonStyle(.plain)
            .accessibilityAddTraits(selected ? .isSelected : [])
          }
        }
        .padding([.horizontal, .bottom], 10)
      }
    }
    .frame(width: Self.sidebarWidth)
  }

  /// 点了一类（搜索中点也算：清掉搜索去那一类）
  private func choose(_ page: SettingsPage) {
    query = ""
    withAnimation(Style.Motion.snap.animation(reduced: reduceMotion)) { selection = page }
  }

  /// 搜索框里的键：↑↓ 换类（搜索中不动），↩ 搜索中不做事、没搜时同「完成」，Esc 先清空搜索再关
  private func command(_ selector: Selector, sections: [SettingsPage], searching: Bool) -> Bool {
    switch selector {
    case #selector(NSResponder.moveUp(_:)), #selector(NSResponder.moveDown(_:)):
      guard !searching, let index = sections.firstIndex(of: selection) else { return true }
      let next = index + (selector == #selector(NSResponder.moveUp(_:)) ? -1 : 1)
      if sections.indices.contains(next) { choose(sections[next]) }
      return true
    case #selector(NSResponder.insertNewline(_:)):
      if !searching { dismiss() }
      return true
    case #selector(NSResponder.cancelOperation(_:)):
      if query.isEmpty { dismiss() } else { query = "" }
      return true
    default:
      return false
    }
  }

  /// 左栏的类：各组所在的设置页，按组的先后、不重复
  static func sections(_ groups: [Group]) -> [SettingsPage] {
    var seen = Set<SettingsPage>()
    return groups.map(\.page).filter { seen.insert($0).inserted }
  }

  /// 一个全局动作的按法：键盘组合，再加设了它的鼠标键（快捷键页「鼠标按键」，issue #92）
  static func keys(of action: HotKeyAction, mouse: String? = nil) -> [String] {
    let bindings = MouseButtonBindings(
      text: mouse ?? UserDefaults.standard.string(forKey: Prefs.mouseButtonBindings) ?? "")
    let buttons = bindings.buttons.filter { bindings[$0] == .action(action) }
    return [action.hotKey?.display].compactMap { $0 } + buttons.map(\.display)
  }

  /// 搜索（空格分开的几个词都要对上，不分大小写）：每一行拿「组名 + 说明 + 按键」去对，全局快捷键拿「组名 + 动作名 +
  /// 当前组合」；词全在组名里的整组列出。一行都没对上的组不列。组名、说明、动作名都是当前语言的一份 + 中文原文一份
  /// （多语言拍板 D7：英文界面里打中文也找得到；中文界面里两份一样）
  static func matching(_ groups: [Group], query: String) -> [Group] {
    let words = query.split(whereSeparator: \.isWhitespace).map(String.init)
    guard !words.isEmpty else { return groups }
    func both(_ text: LocalizedStringResource) -> String {
      String(localized: text) + " " + text.chinese
    }
    return groups.compactMap { group in
      let title = both(group.title)
      func hits(_ text: String) -> Bool {
        words.allSatisfy { (title + " " + text).localizedStandardContains($0) }
      }
      if hits("") { return group }
      var group = group
      group.globals = group.globals.filter {
        hits(
          $0.rowTitle + " " + $0.titleResource.chinese + " "
            + keys(of: $0).joined(separator: " "))
      }
      group.entries = group.entries.filter {
        hits(both($0.text) + " " + $0.keys.joined(separator: " "))
      }
      return group.globals.isEmpty && group.entries.isEmpty ? nil : group
    }
  }

  /// 一行：说明 + 按键（keys 里每项是一种按法，多项之间写「/」；按键名里有字的（空格、双击、⌘方向键）写
  /// String(localized:)，修饰键符号留在最前）
  struct Entry: Hashable {
    let keys: [String]
    let text: LocalizedStringResource
    /// 指向别的功能的那一行（剪贴板的 ⌘T 翻译、启动器的 cb / fy、截图里按 R 录屏）：那个功能关着时不列
    let needs: Feature?

    init(_ keys: String..., text: LocalizedStringResource, needs: Feature? = nil) {
      self.keys = keys
      self.text = text
      self.needs = needs
    }

    /// LocalizedStringResource 不是 Hashable：按 key（中文原文）算，相等的必然 key 一样
    func hash(into hasher: inout Hasher) {
      hasher.combine(keys)
      hasher.combine(text.key)
      hasher.combine(needs)
    }
  }

  struct Group: Identifiable {
    let title: LocalizedStringResource
    let symbol: String
    let color: Color
    /// 归哪些功能（Feature，有一个开着就列）；空 = 按全局快捷键各自的功能，再空就总是列（设置那一组）
    var features: [Feature] = []
    /// 这一组的全局快捷键（排在最前，带「全局」标记）
    var globals: [HotKeyAction] = []
    /// 功能全关了也列（刘海岛：点刘海那一行归插件，提示怎么停住、收起那一行一直有用）
    var always = false
    var entries: [Entry]
    /// 中文原文（key）当 id：换语言不变
    var id: String { title.key }

    /// 归左栏的哪一类（同名的设置页）：头一个功能那一页（截图 · 框选归截图、钉图归截图、录屏录音归录制）；
    /// 不归功能的（刘海岛、设置）归通用
    var page: SettingsPage { (features.first ?? globals.first?.feature)?.page ?? .general }
  }

  /// 只列开着的功能（Feature；macOS 15 上没有启动台那一组）
  static var groups: [Group] { groups(enabled: Feature.enabled) }

  /// 单测喂集合：关着的功能的组不列；列出来的组里关着的功能的全局键、指向关着的功能的行也去掉
  static func groups(enabled: Set<Feature>) -> [Group] {
    allGroups.compactMap { group in
      let owners = group.features.isEmpty ? group.globals.compactMap(\.feature) : group.features
      guard group.always || owners.isEmpty || owners.contains(where: enabled.contains) else {
        return nil
      }
      var group = group
      // 剪贴板那一组只剩片段（2026-12-05）：组名、图标、归哪一页换成片段的
      if group.features == [.clipboard, .snippets], !enabled.contains(.clipboard) {
        // 筛选面板只剩形态、来源，⌘, 去的是 设置 › 片段：这两行换说法（Tab 那一行原来跟着剪贴板，下面会被滤掉）
        let entries = group.entries.map { entry in
          switch entry.keys {
          case ["Tab"]: Entry("Tab", text: "打开 / 关闭筛选面板（形态、来源）")
          case ["⌘,"]: Entry("⌘,", text: "打开 设置 › 片段")
          default: entry
          }
        }
        group = Group(
          title: SettingsPage.snippets.titleResource, symbol: SettingsPage.snippets.symbol,
          color: group.color, features: [.snippets], globals: group.globals, entries: entries)
      }
      group.globals = group.globals.filter { $0.feature.map(enabled.contains) ?? true }
      group.entries = group.entries.filter { $0.needs.map(enabled.contains) ?? true }
      return group
    }
  }

  /// 截图时能改的键（ShotKeys，设置 › 快捷键「截图时」）现在写成什么；清除了写「未设置」
  private static func key(_ shot: ShotKey) -> String { shot.label ?? String(localized: "未设置") }

  /// 启动台、主界面的「收起」（显式 key：翻译卡片上的「收起」是折叠，英文不同）
  private static let dismiss = LocalizedStringResource(
    "shortcuts.dismiss", defaultValue: "收起", comment: "速查表：收起启动台、主界面这类面板")

  /// 「截图 · 标注」的工具：还是默认的 1–0 就一行，改过就逐个列
  private static var toolEntries: [Entry] {
    guard !ShotKey.toolsAreDefault() else {
      return [
        Entry(
          "1–0",
          text: "1 矩形 · 2 椭圆 · 3 箭头 · 4 直线 · 5 画笔 · 6 荧光笔 · 7 文字 · 8 序号 · 9 打码 · 0 聚光灯；再按一次收起")
      ]
    }
    return ShotKey.tools.map { Entry(key($0), text: "\($0.title)（再按一次收起）") }
  }

  /// 每次打开现算：录屏组里「停止」那行写当前设的录屏快捷键、截图里能改的键写现在设的
  private static var allGroups: [Group] {
    [
      // mac-clipboard §4 面板交互表（Lens Bar，N1–N4）；代码在 ClipboardPanelModel。片段（2026-12-05 单独的功能）用同一块面板：
      // 剪贴板、片段哪个开着都列；只剩片段时组名换成「片段」、收藏和范围那几行不列（groups(enabled:)）
      Group(
        title: "剪贴板", symbol: HotKeyAction.clipboard.symbol, color: Style.Family.clipboard,
        features: [.clipboard, .snippets], globals: [.clipboard, .pasteNext, .snippets],
        entries: [
          Entry("↩", text: "粘贴选中的条目（双击同样，设置里可改成点一下就粘贴；多选时全是文本合并、全是文件一起粘贴，其余依次粘贴）"),
          Entry("⌥↩", text: "粘贴为纯文本（打开「默认粘贴为纯文本」后是保留格式粘贴）"),
          Entry("⌘↩", "⌘C", text: "只复制，不粘贴"),
          Entry("⌘1–9", text: "直接粘贴第 1–9 条"),
          Entry("↑↓", text: "移动选中，透镜跟着走"),
          Entry("⇧↑↓", text: "扩展多选（⇧ 单击选一段，⌘ 单击逐条勾选）"),
          Entry("Tab", text: "打开 / 关闭筛选面板（范围、收藏夹、类型、来源）", needs: .clipboard),
          Entry("⇧Tab", text: "在 全部 / 收藏 / 片段 之间切换", needs: .clipboard),
          Entry("⌘K", "→", text: "打开 / 关闭操作菜单（→ 要在搜索词末尾按；在「移到收藏夹 ›」上按 → 或 ↩ 进去）"),
          Entry("←", text: "操作菜单开着、过滤词为空时回上一级 / 关掉它"),
          Entry("⌫", text: "搜索框为空时：选中最后一个筛选标签，再按一次删掉"),
          Entry(String(localized: "空格"), "⌘Y", text: "放大预览 / 收回（空格要在搜索框没有字时按）"),
          Entry("⌘T", text: "翻译（文本，或识别出文字的图片）", needs: .translate),
          Entry("⌘O", text: "打开链接，或用默认 App 打开文件"),
          Entry("⌘R", text: "在访达中显示（文件）"),
          Entry("⌥⌘C", text: "复制文件路径（多个按换行分开）"),
          Entry("⌘D", text: "收藏 / 取消收藏（取消时也移出收藏夹）", needs: .clipboard),
          Entry("⌘E", text: "编辑"),
          Entry("⌘N", text: "新建片段", needs: .snippets),
          Entry("⌘⌫", text: "删除（管理收藏夹里是删掉选中的收藏夹，条目留在收藏里）"),
          Entry("⌘Z", text: "撤销（删除、删收藏夹，以及取消收藏后会被清理的；收起面板前可以一步步连着撤）"),
          Entry("⌘A", text: "全选（搜索框为空时）"),
          Entry("⌘P", text: "固定 / 取消固定（固定后点面板外面不收起）"),
          Entry("⌘,", text: "打开 设置 › 剪贴板"),
          Entry("Esc", text: "逐级退出：放大预览、菜单、对话框、待删标签、搜索词、多选，最后关闭（固定着也关）"),
          Entry("⌘W", text: "关闭（固定着也关；对话框开着时先关对话框）"),
          Entry(
            "↑↓", "↩", text: "管理收藏夹里：选择 / 给选中的改名（双击同样；输入框里有字时 ↩ 是新建）", needs: .clipboard),
        ]),
      // mac-whisker §6 启动器（N8–N10，体检第 5 批）；代码在 LauncherModel.handleCommand / handleKeyEquivalent
      Group(
        title: "启动器", symbol: HotKeyAction.launcher.symbol, color: Style.Family.command,
        globals: [.launcher],
        entries: [
          Entry("↩", text: "打开选中项（计算结果是粘贴；双击同样）"),
          Entry("⌘↩", text: "在访达中显示（find 搜到的是打开，计算结果只复制，网址用第二个浏览器打开）"),
          Entry("⌥↩", text: "在访达里搜索输入的文字"),
          Entry("⌃↩", text: "用第一个网页搜索搜输入的文字"),
          Entry("⌘K", "→", text: "打开 / 关闭操作菜单：选中项的全部操作（→ 要在搜索词末尾按；右键同一份）"),
          Entry("Tab", text: "补全（计算结果接着算、目录接着往下找）"),
          Entry("⇧Tab", "⌘↑", "⌫", text: "列文件夹时：回到上一级（⌫ 要在路径末尾的 / 后面按）"),
          Entry("⇧⌘.", text: "列文件夹时：显示 / 不显示隐藏的项目"),
          // 第七轮体检 N3：计算器那一行也算时区和日期（TimeQuery）；例子要真能解析（LocalizationTests.examplesParse）
          Entry("↩", text: "时区和日期：直接输「东京时间」「伦敦 3pm 是北京几点」「今天 + 30 天」「12月25日 星期几」，↩ 粘贴结果"),
          Entry("⌘C", text: "复制路径、网址或计算结果"),
          Entry("⇧⌘C", text: "把网址复制为 Markdown 链接"),
          Entry("⌘D", text: "加入 / 取消收藏（收藏排在空搜索框的最上面）"),
          Entry("⌥⌘↑↓", text: "空搜索框里调整选中的收藏的顺序"),
          Entry("⌘Y", text: "快速查看选中的文件"),
          Entry("⌘E", text: "编辑选中的脚本（自带的先复制一份到我的脚本）"),
          Entry("⌘1–9", text: "打开第 1–9 项"),
          Entry("↑↓", text: "移动选中"),
          Entry("⌘⌫", text: "从「常用」里移除"),
          Entry("⌘Z", text: "撤销移除"),
          Entry("⌘,", text: "打开 设置 › 启动器"),
          Entry("Esc", text: "先关预览和操作菜单，再撤掉待确认的命令，再清空搜索，最后关闭；脚本的全文 / 输出那一页回到结果（还在跑就停掉）"),
          Entry("↩", text: "脚本全文那一页：看过了，运行；输出那一页：粘贴全部输出（⌘C 复制）"),
          Entry("↑↓", text: "脚本全文 / 输出那一页：滚动正文（PageUp / PageDown 一屏）"),
          Entry("⌘R", text: "脚本输出那一页：用同样的参数再跑一次"),
          Entry("⌘W", text: "关闭"),
          Entry("open", text: "搜文件并打开（空格开头同样）"),
          Entry("find", text: "搜文件并在访达中显示"),
          Entry("cb", text: "在剪贴板历史里搜索", needs: .clipboard),
          Entry("sn", text: "在片段里搜索", needs: .snippets),
          Entry("fy", text: "翻译输入的文字（单个英文词另有词典释义）", needs: .translate),
        ]),
      // mac-whisker §6 启动器「系统命令」；代码在 SystemCommands / SystemControl。在启动器里输入关键词（中文名、拼音也行）
      Group(
        title: "系统命令", symbol: "power", color: Style.Family.command,
        features: [.launcher],
        entries: SystemCommand.allCases.map { command in
          let title = command.title.replacing("…", with: "")
          let text: LocalizedStringResource =
            command.confirmation != nil
            ? "\(title)（再按一次 ↩ 确认）"
            : [.logout, .restart, .shutdown].contains(command) ? "\(title)（弹系统确认框）" : "\(title)"
          return Entry(command.rawValue, text: text)
        } + [
          Entry("quit", text: "列出正在运行的 App：↩ 退出，⌘↩ 强制退出（再按一次确认）"),
          Entry("hide", text: "列出正在运行的 App：↩ 隐藏，⌘↩ 强制退出（再按一次确认）"),
          Entry("forcequit", text: "列出正在运行的 App：↩ 强制退出（再按一次确认）"),
          Entry("eject", text: "列出可推出的磁盘：↩ 推出"),
          Entry("kill", text: "列出后台进程（kill :端口 按端口列）：↩ 结束，⌘↩ 强制结束（再按一次确认）"),
          Entry("port", text: "列出在监听的端口：↩ 结束占用它的进程，⌘↩ 强制结束（再按一次确认）"),
          Entry("ip", text: "本机的局域网 / 内网地址和外网地址（外网要联网查）：↩ 粘贴，⌘↩ 只复制"),
          Entry("currency", text: "汇率换算；也可以直接输「100 美元 转 日元」（要联网取汇率）"),
        ]),
      // mac-translate「浮窗快捷键」「翻译浮窗」（N5–N6）；代码在 TranslateCoordinator.handleKeyEquivalent、SourceTextView
      Group(
        title: "翻译", symbol: SettingsPage.translate.symbol, color: Style.Family.translate,
        globals: [.selectionTranslate, .inputTranslate, .translateReplace, .screenshotTranslate],
        entries: [
          Entry("↩", text: "翻译"),
          Entry("⇧↩", "⌘↩", text: "换行"),
          Entry("⌘R", text: "重新翻译"),
          Entry("⌘D", text: "收藏这次翻译"),
          Entry("⌘1–9", text: "复制第 1–9 个结果"),
          Entry("⌘Y", text: "打开 / 关闭翻译历史"),
          Entry("⌘P", text: "固定 / 取消固定浮窗（固定后点别处不收起）"),
          Entry("⌘+", "⌘-", "⌘0", text: "放大 / 缩小 / 还原字号"),
          Entry("⌘,", text: "打开 设置 › 翻译"),
          Entry("Esc", "⌘W", text: "关闭（固定着也关；历史开着时 Esc 先关历史）"),
        ]),
      // mac-translate「翻译历史」（N7，体检 C6）；代码在 TranslateCoordinator.handleHistoryCommand、HistoryList.handleKeyEquivalent
      Group(
        title: "翻译 · 历史", symbol: "clock.arrow.circlepath", color: Style.Family.translate,
        features: [.translate],
        entries: [
          Entry("↑↓", text: "移动选中"),
          Entry("↩", text: "重新翻译这条（双击同样）"),
          Entry(
            "⌘K", "→",
            text: "打开 / 关闭操作菜单：这条的全部操作、导出、清空历史（→ 要在搜索词末尾按；在「导出 ›」上按 → 或 ↩ 进去）"),
          Entry("←", text: "操作菜单开着、过滤词为空时回上一级 / 关掉它"),
          Entry("⇧Tab", text: "在 全部 / 收藏 之间切换"),
          Entry("⌘C", text: "复制译文"),
          Entry("⇧⌘C", text: "复制原文"),
          Entry("⌘D", text: "收藏 / 取消收藏这条"),
          Entry("⌘⌫", text: "删除（⌘Z 撤销）"),
          Entry("Esc", text: "先关操作菜单，再清空搜索，最后回到浮窗"),
        ]),
      // mac-whisker §6 截图「待选」「框选 / 拖边」「键盘调整」；代码在 SelectionView.keyDown
      Group(
        title: "截图 · 框选", symbol: HotKeyAction.screenshot.symbol, color: Style.Family.screenshot,
        features: [.screenshot, .translate, .record],
        globals: [
          .screenshot, .screenshotLastRegion, .delayedScreenshot, .scrollScreenshot,
          .recognizeText, .pickColor,
        ],
        entries: [
          Entry("⇧", text: "锁定比例（新框是正方形）"),
          Entry("⌥", text: "从中心拉框"),
          Entry(String(localized: "空格"), text: "按住平移选区"),
          Entry("⌃", text: "暂停吸附"),
          Entry("⌘", text: "按住显示十字准线"),
          Entry(String(localized: "⌘单击"), text: "选几扇窗口，松开 ⌘ 一起截（空隙是透明的）"),
          Entry(String(localized: "滚轮"), text: "悬停时换大一块 / 小一块（窗口里的元素）"),
          Entry("Tab", text: "悬停时在「认元素 / 只认窗口」之间切"),
          Entry(key(.lastRegion), text: "选中上次的区域"),
          Entry(String(localized: "方向键"), text: "移动选区 1 像素（按住 ⇧ 10 像素）；先点一下边或角，就只动它"),
          Entry(String(localized: "⌘方向键"), text: "把那条边往外推（按住 ⇧ 10 像素）"),
          Entry(String(localized: "⌥方向键"), text: "把那条边往里收（按住 ⇧ 10 像素）"),
          Entry(key(.pickColor), text: "复制放大镜里的色值"),
          Entry(key(.hideBars), text: "隐藏 / 显示工具栏（按住工具栏左头的把手能拖开，双击回原位）"),
          Entry("Esc", text: "逐级退出，最后取消截图"),
        ]),
      // mac-whisker §6 截图「工具」「标注编辑」
      Group(
        title: "截图 · 标注", symbol: "pencil.tip.crop.circle", color: Style.Family.screenshot,
        features: [.screenshot],
        entries: toolEntries + [
          Entry("⇧", text: "画正方形、正圆、45° 线；拖角时保持比例"),
          Entry("⌥", text: "从中心画矩形、椭圆，或从中心改大小"),
          Entry("⌘+", "⌘-", text: "文字大一号 / 小一号（输入时、选中文字时）"),
          Entry(String(localized: "滚轮"), text: "在选中的标注上换粗细、字号"),
          Entry("⌫", text: "删除选中的标注"),
          Entry("⌘D", text: "复制一份选中的标注（按住 ⌥ 拖动同样）"),
          Entry(String(localized: "方向键"), text: "移动选中的标注"),
          Entry(key(.undo), key(.redo), text: "撤销 / 重做"),
        ]),
      // mac-whisker §6 截图「出图」
      Group(
        title: "截图 · 出图", symbol: "square.and.arrow.down.fill", color: Style.Family.screenshot,
        features: [.screenshot],
        entries: [
          Entry("↩", key(.copy), text: "拷贝（双击选区同样）"),
          Entry(key(.save), text: "快速保存"),
          Entry(key(.saveAs), text: "另存为…"),
          Entry(key(.pin), text: "钉在屏幕上"),
          Entry(key(.paste), text: "拷贝并贴进上次贴过的 App（第一次先选）"),
          Entry(key(.scroll), text: "长截图"),
          Entry(key(.record), text: "录屏（选区不变；有标注时不切）", needs: .record),
          Entry(key(.recognize), text: "识字：在图上选，没选就拷全部"),
        ]),
      // mac-overlay-panel §10 长截图；键表在 ScrollCaptureHUD.sessionKeys（长截图期间临时挂的快捷键，面板不当 key）
      Group(
        title: "长截图", symbol: "arrow.up.and.down.text.horizontal", color: Style.Family.screenshot,
        features: [.screenshot],
        entries: [
          Entry(String(localized: "空格"), text: "自动滚动 / 停下（要辅助功能授权）"),
          Entry("A", text: "标注（在长图上画，画完再出图）"),
          Entry("↩", "⌘C", text: "拷贝"),
          Entry("⌘S", text: "快速保存"),
          Entry("⇧⌘S", text: "另存为…"),
          Entry("Esc", text: "取消"),
        ]),
      // 截图历史（2026-10-26 拍板 C1）：全局的「截图历史」不设默认键，没设时那一行写「未设置」。
      // 窗口里的键在 ShotHistoryView
      Group(
        title: "截图历史", symbol: HotKeyAction.shotHistory.symbol, color: Style.Family.screenshot,
        features: [.screenshot], globals: [.shotHistory],
        entries: [
          Entry("↑↓", "←→", text: "在卡片之间挑（←→ 前一张 / 后一张，↑↓ 上下一行；搜索框里打字时让给它）"),
          Entry(
            String(localized: "⌘点"), String(localized: "⇧点"), text: "多选：⌘ 点一张加进来 / 去掉，⇧ 点从上一张连到这一张"),
          Entry("⌘A", text: "把现在列出来的全选上（筛选、搜索之外的不算）"),
          Entry("⇧↑↓", "⇧←→", text: "连着选过去（从现在这一张往那个方向长）"),
          Entry("↩", String(localized: "双击"), text: "改标注（录制的是用默认 App 打开）"),
          Entry("⌘C", text: "拷贝（画过标注的带标注；选着好几条时拷的是几个文件）"),
          Entry("⌘S", "⇧⌘S", text: "存储到快速保存目录（选着好几条就一起存）/ 另存为…（一条时）"),
          Entry("T", text: "钉到屏幕"),
          Entry("⌘O", text: "识字并拷贝"),
          Entry("⇧⌘R", text: "在访达中显示（存过盘的、录制的那几条才有）"),
          Entry("⌘F", text: "搜索（搜来源 App 和种类）"),
          Entry("⌘1", "⌘4", text: "换筛选：⌘1 全部、⌘2 截图、⌘3 长截图、⌘4 录制"),
          Entry("⌫", text: "删掉选中的（⌘Z 撤销）"),
          Entry(String(localized: "拖出去"), text: "发一份到别的 App 或文件夹（历史里那条还在）"),
        ]),
      // 晾衣绳（第十族，2026-10-26 拍板 C1 C3）：全局的「晾衣绳」不设默认键，没设时那一行写「未设置」。
      // 绳子上的动作在 ClotheslineView 的 CardMouse（面板永不当 key，没有按键）
      Group(
        title: "晾衣绳", symbol: HotKeyAction.clothesline.symbol, color: Style.Family.screenshot,
        features: [.screenshot], globals: [.clothesline],
        entries: [
          Entry(String(localized: "停在菜单栏"), text: "绳子滑下来（移开收起；截完图挂上去时也会自己滑下来）"),
          Entry(String(localized: "单击"), text: "拷贝那一张"),
          Entry(String(localized: "双击"), text: "改标注（在标注遮罩里打开）"),
          Entry(String(localized: "拖出去"), text: "发一份到别的 App 或文件夹（原图还挂着）；拖到废纸篓是取下"),
          Entry("✕", text: "取下（右键菜单里还有存储、钉图、从历史里删掉）"),
        ]),
      // 标注遮罩（2026-10-26：长截图按 A、截图历史里双击都用它）；代码在 ScrollCanvas.keyDown
      // 和 AnnotateOverlay.key
      Group(
        title: "标注", symbol: "pencil.tip.crop.circle", color: Style.Family.screenshot,
        features: [.screenshot],
        entries: [
          ShotKey.toolsAreDefault()
            ? Entry("1", "0", text: "十种标注工具（再按一次收起）")
            : Entry(key(.rectangle), key(.spotlight), text: "十种标注工具，各自的键见「截图 · 标注」（再按一次收起）"),
          Entry("⌫", text: "删除选中的标注"),
          Entry("⌘D", text: "复制选中的标注"),
          Entry(key(.undo), key(.redo), text: "撤销 / 重做"),
          Entry(String(localized: "空格"), text: "按住拖动平移画面"),
          Entry("⌘0", "⌘1", text: "适配 / 原始大小"),
          Entry("⌘+", "⌘-", text: "放大 / 缩小"),
          Entry("↩", key(.copy), text: "拷贝"),
          Entry(key(.save), text: "快速保存"),
          Entry(key(.saveAs), text: "另存为…"),
          Entry(key(.recognize), text: "识字并拷贝"),
          Entry("Esc", text: "收起工具 / 退出（画过要按两下）"),
        ]),
      // mac-whisker §6 截图「录屏」（录屏第 1、2 批）；框选、拖边、方向键同「截图 · 框选」，代码在 SelectionView.keyDown，
      // 倒数的 Esc 是 ScreenRecorder 临时注册的热键
      Group(
        title: "录屏", symbol: HotKeyAction.screenRecord.symbol, color: Style.Family.screenshot,
        globals: [.screenRecord, .recordPause],
        entries: [
          Entry("↩", text: "开始录制（双击选区同样）"),
          Entry("Esc", text: "框选时逐级退出，最后取消；倒数中取消"),
          Entry(
            HotKeyAction.screenRecord.hotKey?.display ?? "",
            text: "录制中停止并保存（点菜单栏的 ■ 计时、录屏控制条的 ■ 同样）"),
        ]),
      // mac-whisker §6 截图「录音」（录音第 5 批，AudioRecorder；手测反馈第 3 批：第一下先出控制条，设置 › 录制可改成
      // 按下立即开始）；录音不设默认键，没设时这两行的键帽是空的
      Group(
        title: "录音", symbol: HotKeyAction.audioRecord.symbol, color: Style.Family.screenshot,
        globals: [.audioRecord],
        entries: [
          Entry(
            HotKeyAction.audioRecord.hotKey?.display ?? "",
            text: "控制条开着、还没开始时开始录音（点控制条的 ● 同样）"),
          Entry(
            HotKeyAction.audioRecord.hotKey?.display ?? "",
            text: "录制中停止并保存（点菜单栏的 ■ 计时、录音控制条的 ■ 同样）"),
        ]),
      // mac-overlay-panel §9 钉图；代码在 PinView.keyDown / performKeyEquivalent。全局的「钉住剪贴板里的图或文字」（第二轮体检 F1；文字也能钉，issue #4）
      // 不设默认键，没设时那一行写「未设置」
      Group(
        title: "钉图", symbol: HotKeyAction.pinClipboard.symbol, color: Style.Family.screenshot,
        globals: [.pinClipboard, .pinsToggle, .pinsClose],
        entries: [
          Entry("⌘C", text: "拷贝"),
          Entry("A", text: "标注，点「完成」标到钉图上"),
          Entry("O", text: "识字并拷贝（翻译在右键菜单里）"),
          Entry("⌘S", text: "快速保存"),
          Entry("⇧⌘S", text: "另存为…"),
          Entry("⌘0", text: "原始大小（滚轮、捏合、拖边拖角缩放）"),
          Entry(String(localized: "方向键"), text: "微调位置（按住 ⇧ 一下 10 点）"),
          Entry("⌘W", "Esc", text: "关闭（双击同样）"),
        ]),
      // 便签（PLAN §10「便签」）：快速记一条的键在 NoteCaptureModel.handleKeyEquivalent 和 SourceTextView（提交模式）。
      // 新建便签、全部便签不设默认键，没设时那两行写「未设置」
      Group(
        title: "便签", symbol: HotKeyAction.noteAll.symbol, color: Style.Family.notes,
        globals: [.noteCapture, .noteNew, .noteAll, .noteDeck, .noteFromSelection],
        entries: [
          Entry("↩", text: "快速记一条里：记下"),
          Entry("⇧↩", "⌘↩", text: "快速记一条里：换行"),
          Entry("Tab", text: "快速记一条里：记成新便签时去填标题，再按一次（或 ↩）回到正文"),
          Entry("⌘1", text: "快速记一条里：记成新便签"),
          Entry("⌘2–9", text: "快速记一条里：接在最近改过的某一条便签后面"),
          Entry("Esc", text: "快速记一条里：清空并关闭（点面板外面、再按一次全局快捷键、⌘W 也是关闭，写了一半的留着）"),
        ]),
      // 屏幕边缘那叠里打开的便签（第 3 批）：⌘ 组合在 NoteDeckModel.handleKeyEquivalent，Esc 是面板的 cancelOperation（cancel），
      // 操作菜单开着时的方向键在 handleMenuKey。⌘⌫ 不写：在标题、正文里它就是输入框的删到行首。
      // 第 5 批：⌘T 任务、⌘F 便签内查找（同一处）；⌘Z / ⇧⌘Z 是面板直接动焦点所在输入框的撤销栈（OverlayPanel.undoRedo）；
      // 回车续行、Tab 缩进在正文编辑器里（NoteTextView.doCommand）。第 6 批：⌘ 点链接（NoteTextView.linkToOpen）。
      // 手测反馈第 4 批：⌘B ⌘I ⇧⌘X ⌘E 在正文编辑器里（NoteTextView.performKeyEquivalent，规则 NoteMarkdown.toggle），
      // 选中字时粘贴网址成链接（NoteTextView.paste）
      Group(
        title: "便签 · 屏幕边缘", symbol: "sidebar.right", color: Style.Family.notes,
        features: [.notes],
        entries: [
          Entry("Esc", "⌘W", text: "关掉打开的便签，那一列标签也一起收回，接着打字回到原来的 App"),
          Entry("⌘P", text: "固定 / 取消固定（固定的便签点别处不收起；浮在屏幕上的便签固定后一直在别的窗口上面，重启后回到原处）"),
          Entry(
            "⌘K",
            text: "操作菜单：固定、颜色、任务、归档、删除、浮在屏幕上、在「全部便签」里打开、导出为 Markdown、便签设置（↑↓ 选，↩ 执行，→ ← 进出「颜色」）"),
          Entry("⌘.", text: "换成下一种纸色"),
          Entry("⇧⌘A", text: "归档"),
          Entry("⌘T", text: "任务：光标所在的行（选了几行就是那几行）变成任务，再按一次变回普通行；点行首的方框打勾"),
          Entry("↩", "Tab", text: "正文里：任务行、列表行回车接着下一条，空的那条上回车退出列表；Tab / ⇧Tab 缩进、退回"),
          Entry("⌘F", text: "在这条便签里查找（Esc 先关查找条，再按才关便签）"),
          Entry("⌘Z", "⇧⌘Z", text: "撤销 / 重做打的字（勾任务、回车接出来的下一条也能撤）"),
          Entry("⌘", text: "按住它点正文里的链接：打开（网址和邮件地址；不按 ⌘ 是放光标）"),
          Entry("⌘B", "⌘I", text: "正文里：粗体、斜体（选区整段一种：不全是就全加上、原来有的并成一段；全都是就去掉、拆开；没选字插一对，光标在中间）"),
          Entry("⇧⌘X", "⌘E", text: "正文里：删除线（同上）、代码（只在没选字时插一对；代码块里不加）"),
          Entry("⌘V", text: "选中一段字时粘贴一个网址：粘成链接，字不变"),
          Entry(
            "⌘V",
            text: "正文里：剪贴板里是图片（截图、复制的图）时插一张；也可以把图片文件拖进来，或右键「插入图片…」"),
          Entry(
            "⌃↩",
            text: "正文里：弹出右键菜单（任务状态、文字颜色、格式：粗体、斜体、删除线、代码、链接、标题 1–3、引用、无序列表、有序列表、代码块、清除格式；插入图片…）"),
          Entry(text: "正文里右键：任务状态（五种）、文字颜色（红橙绿蓝紫灰 / 默认）；点在方框上只弹五种状态"),
          Entry("⌘,", text: "打开 设置 › 便签（打开的便签先收起）"),
          Entry("⌥", text: "按住它拖边上的药丸：换边、换高度"),
        ]),
      // 浮动便签（第 4 批）：面板的按键入口和那叠是同一份（Notes/NotePanel.swift → NoteSheetModel.handleKeyEquivalent），
      // 所以别的键（⌘P ⌘K ⌘. ⌘T ⌘F ⌘Z ⇧⌘A…）和上一组一样，这里只写不一样的几行
      Group(
        title: "便签 · 浮在屏幕上", symbol: NotesWindowModel.floatSymbol(isFloating: false),
        color: Style.Family.notes, features: [.notes],
        entries: [
          Entry("Esc", "⌘W", text: "收回边缘（固定着的也收），接着打字回到原来的 App"),
          Entry("⌘K", text: "操作菜单里的「收回边缘」；别的键同屏幕边缘里打开的便签"),
          Entry("⌘,", text: "打开 设置 › 便签（浮着的便签留在原处）"),
        ]),
      // 全部便签窗口里的键：NotesWindowView.shortcuts（看不见的按钮上挂着），动作在 NotesWindowModel；
      // ⌘⌫ 和 ⇧⌘Z、便签墙上收编辑卡的 ⌘W 是窗口的按键监听认的（NotesWindow.handlesKeyDown）；便签墙上的方向键、
      // ↩ / 空格、Esc 在 NotesWallView（onKeyPress / onExitCommand）；⌘B ⌘I ⇧⌘X ⌘E、粘贴成链接在正文编辑器里
      Group(
        title: "便签 · 全部便签", symbol: "rectangle.split.2x1", color: Style.Family.notes,
        features: [.notes],
        entries: [
          Entry("⌘1", "⌘2", text: "便签墙 / 列表（同工具栏上的切换；下次打开是上次用的那种）"),
          Entry("↑↓", "←→", text: "便签墙上：在卡片之间挑（↑↓ 同一列上下，←→ 旁边那列）"),
          Entry("↩", String(localized: "空格"), text: "便签墙上：把选中的那张放大成编辑卡，接着写"),
          Entry("Esc", "⌘W", text: "便签墙上：收回编辑卡（点旁边变暗的地方也行）；没开着编辑卡时 ⌘W 关窗口"),
          Entry("⌘N", text: "新建便签（便签墙上直接打开它的编辑卡）"),
          Entry("⌘F", text: "搜索便签；光标在正文里时是在这条便签里查找"),
          Entry("⌘T", text: "任务：正文里光标所在的行变成任务，再按一次变回普通行"),
          Entry("⌘⌫", text: "焦点在列表或便签墙上时：删除选中的便签，进「最近删除」（⌫ 也行；在最近删除里是永久删除，要确认）。光标在标题、正文里时是删到行首"),
          Entry("⌘Z", text: "放回刚删的便签（连着删了几条就一条条放回；光标在正文、标题、搜索框里时先撤销那里打的字）"),
          Entry("⇧⌘Z", text: "重做刚撤销的打字"),
          Entry("⌘", text: "按住它点正文里的链接：打开（网址和邮件地址；不按 ⌘ 是放光标）"),
          Entry("⌘B", "⌘I", text: "正文里：粗体、斜体（选区整段一种：不全是就全加上、原来有的并成一段；全都是就去掉、拆开；没选字插一对，光标在中间）"),
          Entry("⇧⌘X", "⌘E", text: "正文里：删除线（同上）、代码（只在没选字时插一对；代码块里不加）"),
          Entry("⌘V", text: "选中一段字时粘贴一个网址：粘成链接，字不变"),
          Entry(
            "⌃↩",
            text: "正文里：弹出右键菜单（任务状态、文字颜色、格式：粗体、斜体、删除线、代码、链接、标题 1–3、引用、无序列表、有序列表、代码块、清除格式；插入图片…）"),
          Entry(text: "正文里右键：任务状态（五种）、文字颜色（红橙绿蓝紫灰 / 默认）；点在方框上只弹五种状态"),
          Entry("⇧⌘A", text: "归档 / 取消归档"),
          Entry("⌘P", text: "固定 / 取消固定"),
          Entry("⌘.", text: "换成下一种纸色"),
          Entry("⌘,", text: "打开 设置 › 便签（同工具栏的「便签设置」）"),
        ]),
      // 提醒（PLAN §10「提醒」）：全局键不设默认，按了打开启动器、填好「提醒 」；全屏提醒上的按键在 ReminderScreenPanel。
      // 便签、提醒、状态屏、启动台这个顺序和设置侧栏一样（功能管理拍板 M3）
      Group(
        title: "提醒", symbol: HotKeyAction.reminderNew.symbol, color: Style.Family.reminders,
        globals: [.reminderNew],
        entries: [
          Entry(text: "在启动器里输入「提醒 10分钟 喝水」「提醒 明天9点 交周报」：↩ 建好（tx、remind 也行）"),
          Entry(text: "启动器里只输「提醒 」：列出全部提醒，↩ 打开 / 暂停那一条，⌘↩ 到设置里编辑"),
          Entry("↩", "Esc", text: "全屏提醒：知道了（出现后 1 秒内按的不算）"),
        ]),
      // mac-overlay-panel §11 状态屏。全局键不设默认，没设时那一行写「未设置」；它先出选状态的面板（设置里可改成直接
      // 进排在最前面的状态，那一行的名字跟着变，HotKeyAction.rowTitle）。面板里的按键在 StatusPicker.key；
      // 退出判断在 ExitHold（只按着 esc、或左键按在退出提示上满 2 秒）；设了退出密码时按住满了还要输密码（Passcode）
      Group(
        title: "状态屏", symbol: HotKeyAction.statusScreen.symbol, color: Style.Family.statusScreen,
        globals: [.statusScreen],
        entries: [
          Entry("←→", "↑↓", text: "选状态时：换一张（Tab、⇧Tab，或再按一次全局快捷键也行）"),
          Entry("1–9", text: "选状态时：直接进入第 1–9 个状态"),
          Entry("↩", text: "选状态时：进入选中的状态（单击卡片同样）"),
          Entry("Esc", "⌘W", text: "选状态时：不进了，关闭"),
          Entry("Esc", text: "进入之后按住 2 秒：退出"),
          Entry(text: "进入之后用鼠标按住屏幕底部的提示 2 秒：退出（动一下鼠标，提示就出现）"),
          Entry(text: "不遮屏时：用鼠标按住屏幕顶上的胶囊 2 秒，或点菜单栏图标里的「退出」"),
          Entry("0–9", text: "设了退出密码时：按住满 2 秒后输入密码（⌫ 删一位，Esc 不输了）"),
        ]),
      // 启动台（第八族，2026-10-18；mac-launchpad）。全局键默认不设，没设时那一行写「未设置」；
      // 面板里的按键入口在 LaunchpadPanel（⌘← / ⌘→ / ⌘W）和 LaunchpadView 的搜索框（doCommandBy）
      Group(
        title: "启动台", symbol: HotKeyAction.launchpad.symbol,
        color: Style.Family.launchpad, globals: [.launchpad],
        entries: [
          Entry("←→", "↑↓", text: "在图标之间挪选中（鼠标指着不高亮），到页边接着翻页"),
          Entry("↩", text: "打开选中的 App（鼠标单击同样；打开后启动台自己收起）"),
          Entry("⌘←", "⌘→", text: "到第一页 / 最后一页"),
          Entry(String(localized: "两指左右滑"), text: "翻页，跟手；鼠标滚轮上下滚也行，点底下的圆点跳页"),
          // 拖法（issue #76：拖动、文件夹、抖动在面板里没有任何提示，#44 的报告人也不知道能拖；LaunchpadModel「拖动」一节）
          Entry(
            String(localized: "拖动图标"),
            text: "换位置，别的图标会让开；拖到屏幕左右边上停一下翻页，拖过最后一页新开一页"),
          Entry(String(localized: "拖到图标正中"), text: "停一下再松手：建文件夹；拖到文件夹上就放进去"),
          Entry(String(localized: "拖到屏幕底边"), text: "启动台收起、露出程序坞：把这个 App 放进程序坞"),
          Entry(
            String(localized: "右键图标"),
            text: "在访达中显示、移到文件夹、从启动台隐藏、删除；文件夹能改名、解散"),
          Entry(
            String(localized: "按住图标约 1 秒"), "⌥",
            text: "抖动：App Store 装的 App 上有 ✕，点它删掉；Esc 或点空白处停（按住 ⌥ 的松开就停）"),
          Entry(text: "一打开就直接打字：搜 App 的中文名、拼音、首字母或英文名，文件夹里的也算"),
          Entry("↩", text: "搜索时：打开第一个（或方向键选中的）"),
          Entry("Esc", text: "先清空搜索，再按一次收起；点空白处也收起"),
          Entry("⌘W", text: Self.dismiss),
        ]),
      // 窗口切换器（程序坞预览这一族，2026-12-14）：面板里的按键在 WindowSwitcher.handle
      Group(
        title: "切换窗口", symbol: HotKeyAction.windowSwitcher.symbol,
        color: Style.Family.dockPreview, globals: [.windowSwitcher, .windowSwitcherApp],
        entries: [
          Entry(text: "按住修饰键连按 Tab 往后挑，加按 ⇧ 往前；松开就切到选中的那扇（按一下马上松开 = 切回上一扇；设置里能改成松开后保持开着）"),
          Entry("←→", "↑↓", text: "挪选中；鼠标停在一张上也选中它，点一下切过去"),
          Entry("↩", String(localized: "空格"), text: "切到选中的那扇（手势、鼠标键打开的没有要松开的键，用它）"),
          Entry("W", text: "关掉选中的窗口"),
          Entry("M", text: "最小化选中的窗口"),
          Entry("Q", text: "退出选中窗口的 App"),
          Entry("H", text: "隐藏选中窗口的 App，再按一下显示回来"),
          Entry("F", text: "切过去并进入或退出全屏"),
          Entry("1–9", text: "直接切到第几张"),
          Entry("/", text: "打字搜索窗口和 App（中文可以打拼音），↩ 切过去，Esc 清掉搜索"),
          Entry("`", "↓", text: "App 图标样式里同一个 App 合成一格时：在它的窗口里挑"),
          Entry(text: "滚轮上下翻排；悬停卡片时角上能关闭、最小化、进出全屏"),
          Entry("Esc", text: "不切了，收起"),
        ]),
      // 访达右键（2026-12-31）：弹出的菜单，FinderMenu/FinderMenuPopup
      Group(
        title: "访达右键", symbol: HotKeyAction.finderPopup.symbol, color: Style.Family.finderMenu,
        globals: [.finderPopup],
        entries: [
          Entry(text: "对着选中的东西；没选中时对着打开的文件夹，鼠标在桌面上时对着桌面"),
          Entry("⌥", text: "按住：拷贝路径换成终端写法、拷贝名称不带扩展名、解压到…自己选位置"),
        ]),
      // 保持唤醒（第一个插件，2026-11-12）：插件排在功能后面；没添加时这一组不列（按全局键的功能算）
      Group(
        title: "保持唤醒", symbol: HotKeyAction.keepAwake.symbol, color: Style.Family.keepAwake,
        globals: [.keepAwake],
        entries: [
          Entry(text: "按一下开始（无限期），再按一下停止；菜单栏「保持唤醒」里能选 30 分钟到 5 小时"),
          Entry(text: "在启动器里输入「awake 2小时」「保持唤醒 到18点」「awake 无限期」：↩ 开始；开着时第一行是停止"),
        ]),
      // App 快捷键（插件，2026-11-17，AppShortcuts/）：按住的那个键在 AppShortcuts（设置里能换，第一行写现在设的），
      // 留住后的按键在 AppShortcutsModel.command 和 AppShortcuts.keyEquivalent；全局键默认不设
      Group(
        title: "App 快捷键", symbol: HotKeyAction.appShortcuts.symbol, color: Style.Family.keyboard,
        globals: [.appShortcuts],
        entries: [
          Entry(
            AppShortcuts.currentHoldKey.symbol,
            text: "单独按住一会儿：弹出当前 App 菜单里的全部快捷键，松开就收（按哪个键、按多久在设置里改）"),
          Entry(text: "弹出后按着它再按别的键：这一下照常给 App，面板收起"),
          Entry(text: "点一行：执行它"),
          Entry(text: "点一下搜索框：留住，打字搜菜单里的名字（中文也认拼音和首字母）"),
          Entry("↑↓", text: "留住时：换选中的一行"),
          Entry("↩", text: "留住时：执行选中的那一行"),
          Entry(text: "留住时按列表里有的组合（比如 ⌘S）：执行那一项"),
          Entry("Esc", text: "先清空搜索，再按一次收起；点外面、切 App 也收起"),
        ]),
      // 转文字（插件，2026-12-03）：文字稿窗口里的键（TranscriptView）；全局键「转文字…」默认不设。
      // 按住说话（2026-12-19，HoldToTalk）：按哪个键现读设置（录的组合没录时写「设好的组合」）
      Group(
        title: "转文字", symbol: HotKeyAction.transcribe.symbol, color: Style.Family.screenshot,
        globals: [.transcribe],
        entries: [
          Entry(
            HoldToTalk.currentKeyLabel(),
            text: "单独按住说话，松开就把字粘进光标所在的地方（在设置里打开「按住说话」、换键；按得太短、按成组合键的不算）"),
          Entry("␣", text: "文字稿窗口里播放 / 暂停（不在查找框里时）"),
          Entry("⌘F", text: "在文字稿里查找"),
          Entry("⌘W", text: "关掉文字稿窗口"),
        ]),
      // 菜单栏收纳（插件，2026-12-09，MenuBarTidy/）：小箭头的点法在 MenuBarTidy.chevronClicked；两个全局键默认不设
      Group(
        title: "菜单栏收纳", symbol: HotKeyAction.menuBarTidy.symbol, color: Style.Family.menuBarTidy,
        globals: [
          .menuBarTidy, .menuBarTidyAll, .menuBarTidyPanel, .menuBarTidyProfile,
          .menuBarTidyPresent,
        ],
        entries: [
          Entry(text: "点菜单栏上的小箭头：露出收起的图标，再点一下收起；过一会儿自己收回"),
          Entry(String(localized: "⌥ 点"), text: "查看始终隐藏的图标"),
          Entry(String(localized: "右键"), text: "小箭头的菜单：收起、全部显示、设置"),
          Entry("←→", "↑↓", text: "面板里：挪选中；↩ 或空格打开它真的菜单"),
          Entry(text: "面板里：按图标右上角的字母直达；右键一个是它的右键菜单"),
        ]),
      // 窗口布局（插件，2026-12-19，WindowLayout/）：十九个全局键都在快捷键页「窗口布局」那一节，没有面板里的键
      Group(
        title: "窗口布局", symbol: SettingsPage.windowLayout.symbol,
        color: Style.Family.windowLayout, globals: HotKeyAction.windowLayoutActions,
        entries: [
          Entry(text: "摆的是前台 App 当前的窗口，避开菜单栏和程序坞；「还原窗口」回到第一次摆之前的样子"),
          Entry(text: "启动器里打「左半」「最大化」「居中」也能摆"),
        ]),
      // 刘海岛（mac-whisker S2，2026-10-26）：一直列；2026-11-13 起点刘海那一行和全局键归刘海岛插件，没添加时只剩提示那一行
      Group(
        title: "刘海岛", symbol: HotKeyAction.island.symbol, color: Style.Family.general,
        globals: [.island], always: true,
        entries: [
          Entry(
            text: "点刘海或在刘海上两指往下滑：打开——刘海两边挂着东西时是它的卡片，再往下滑一次轮到下一个，最后是快捷动作",
            needs: .island),
          Entry(text: "鼠标挪到弹出的提示上：停住、展开看全文和按钮；在岛上双指往上滑收起"),
        ]),
      // 主界面（2026-10-29，Shell/HomePanel.swift 的 Home.key / Home.command）：不属于哪个功能，一直列
      Group(
        title: "主界面", symbol: HotKeyAction.home.symbol, color: Style.Family.general,
        globals: [.home],
        entries: [
          Entry("←→", "↑↓", text: "在格子之间换（Tab、⇧Tab 也行）"),
          Entry("↩", String(localized: "空格"), text: "执行选中的那一格"),
          Entry("⌘,", text: "打开设置"),
          Entry("⌘Q", text: "退出 Kitty Tools"),
          Entry("Esc", "⌘W", text: Self.dismiss),
        ]),
      // mac-whisker §6 设置；代码在 SettingsWindow 的 SettingsCommands（主菜单「显示 › 返回」）
      Group(
        title: "设置", symbol: SettingsPage.general.symbol, color: Style.Family.general,
        entries: [
          Entry("⌘[", text: "从翻译服务、网页搜索、状态屏的状态的详情页返回列表")
        ]),
    ]
  }
}

/// 一组：20 pt 家族色块 + 组名，下面白底卡片里一行一个（全局快捷键排最前），行高 30、行间发丝线
private struct GroupCard: View {
  let group: ShortcutsSheet.Group

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    VStack(alignment: .leading, spacing: 8) {
      HStack(spacing: 8) {
        KindTile(symbol: group.symbol, color: group.color, size: 20)
        Text(plain: group.title).font(.system(size: 13, weight: .semibold))
      }
      .accessibilityElement(children: .combine)
      .accessibilityAddTraits(.isHeader)
      VStack(spacing: 0) {
        ForEach(group.globals, id: \.self) { action in
          row(divided: action != group.globals.first) {
            HStack(spacing: 6) {
              Text(action.rowTitle)
              Text("全局")
                .font(.system(size: 10, weight: .semibold))
                .foregroundStyle(.secondary)
                .padding(.horizontal, 5)
                .padding(.vertical, 1)
                .background(Style.controlFill, in: .rect(cornerRadius: Style.Radius.mini))
            }
          } keys: {
            // 当前设的组合和设了这个动作的鼠标键（issue #92）（UserDefaults；sheet 开着时改不了快捷键，不用观察）
            let keys = ShortcutsSheet.keys(of: action)
            if keys.isEmpty {
              Text("未设置").foregroundStyle(.tertiary)
            } else {
              KeyAlternatives(keys: keys)
            }
          }
        }
        ForEach(group.entries, id: \.self) { entry in
          row(divided: !group.globals.isEmpty || entry != group.entries.first) {
            Text(plain: entry.text)
          } keys: {
            KeyAlternatives(keys: entry.keys)
          }
        }
      }
      .background(.background, in: shape)
      .overlay(shape.hairlineBorder())
    }
  }

  private func row(
    divided: Bool, @ViewBuilder label: () -> some View, @ViewBuilder keys: () -> some View
  ) -> some View {
    HStack(spacing: 12) {
      label().fixedSize(horizontal: false, vertical: true)
      Spacer(minLength: 12)
      keys()
    }
    .padding(.horizontal, 12)
    .padding(.vertical, 6)
    .frame(minHeight: 30)
    .overlay(alignment: .top) {
      if divided { Hairline().padding(.horizontal, 12) }
    }
    .accessibilityElement(children: .combine)
  }
}

/// 几种按法并排，中间「/」
private struct KeyAlternatives: View {
  let keys: [String]

  var body: some View {
    HStack(spacing: 6) {
      ForEach(keys, id: \.self) { key in
        HStack(spacing: 6) {
          if key != keys.first { Text("/").foregroundStyle(.tertiary) }
          KeyCombo(key)
        }
      }
    }
  }
}
