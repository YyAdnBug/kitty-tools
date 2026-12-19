// 设置 › 启动器在右边演示窗格里的画面（2026-12-18 改右侧窗格，试点第二页；骨架在 SettingsDemoPane.swift，共用小件在 PaneParts.swift）。
// 一小块写实的桌面，启动器面板照现在的设置画：搜索框里打着「tq」（自带例子脚本「查天气」的关键词，英文界面是 weather），
// 下面一行行真样子的结果——天气（App 的真图标）、查天气（脚本，开着脚本命令时）、今日天气（快捷指令，开着搜索快捷指令时）、
// 中国天气网（书签，浏览器的真图标；开着浏览历史时多一条去过的网页）、用网页搜索的那一行（默认兜底的那个网站）——和底栏
// （选中那一项的种类、打开 ↩ · 操作 ⌘K）。停在哪一行描哪一块，有几行另摆上一样东西：
// - 面板位置：左下角一小块屏幕，画面板出现在哪（同那一行的缩略图）
// - 过程类，停在行上循环演：空搜索框里列出常用（清空搜索框 → 收藏下面列出常用）、应用别名（打 sh → 终端）、文件搜索
//   （open 报告 → 几个文件）、命令和别名（lock → 锁定屏幕）、启动器里的按键（⌘K → 操作菜单长出来）、
//   启用脚本命令（选中查天气按 ↩ → 面板收走、刘海上出结果）、拖脚本文件进来导入（落进虚线框 → 先看全文的那一张）
// - 脚本命令子页：怎么写（编辑器里那个例子脚本的开头几行）、让 AI 来写（对话里 AI 给的脚本）、脚本文件夹 / 其他文件夹（访达窗口）
// 关着的那一种（快捷指令、书签、脚本、常用）指着它时画一圈虚线在它该在的地方。
// 一切是摆出来的：不读真的 App、书签、脚本和授权，不写偏好；App 和浏览器图标是真的（只读），文件图标按类型取。

import SwiftUI
import UniformTypeIdentifiers

struct LauncherPane: View {
  let item: SettingsItem?
  /// 浏览器书签那一组里停在哪一家（Browsers.Browser.id）：书签那一行换成它的图标
  let detail: String?
  /// 过程类演到第几步（SettingsPaneCard 给；不是过程的行一直是 0）
  let step: Int
  @AppStorage(Prefs.launcherShowsFrequent) private var showsFrequent = true
  @AppStorage(Prefs.launcherShortcuts) private var searchesShortcuts = true
  @AppStorage(Prefs.launcherBrowserBookmarks) private var bookmarkIDs = Prefs.defaultBookmarkIDs
  @AppStorage(Prefs.launcherBrowserHistory) private var historyIDs = ""
  @AppStorage(Prefs.launcherScripts) private var scriptsOn = true
  @AppStorage(Prefs.launcherPanelPosition) private var position = "top"
  @AppStorage(Prefs.launcherWebSearchEngines) private var enginesData: Data?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  /// 画面里能被指的几块
  enum Spot: Hashable {
    case panel, position, frequent, alias, script, shortcut, bookmarks, web, files, command, keys
    case file, ai, folder, drop
  }

  // MARK: 每一行怎么讲

  static func point(_ item: SettingsItem?, detail: String?) -> PanePoint {
    switch item {
    case .launcherPanelPosition?:
      PanePoint(
        spot: Spot.position, tag: "出现在哪",
        note: "屏幕上方是鼠标所在屏幕的上方正中，跟随鼠标是光标旁边，上次位置是上次拖到的地方。")
    case .launcherFrequent?:
      PanePoint(
        spot: Spot.frequent, tag: "常用", note: "空搜索框里先列收藏（⌘D 加入），再列常用的；关掉就只列收藏。",
        beats: [900, 2200])
    case .launcherShortcuts?:
      PanePoint(spot: Spot.shortcut, tag: "快捷指令", note: "打快捷指令的名字就能运行，不带输入。")
    case .launcherBrowsers?:
      PanePoint(
        spot: Spot.bookmarks, tag: "书签和浏览历史",
        note: "浏览器里的书签也搜得到；开了「也搜浏览历史」，去过的网页排在书签后面。")
    case .launcherFileSearch?:
      PanePoint(
        spot: Spot.files, tag: "文件", note: "允许以后，「open 文件名」搜这几个文件夹里的文件并打开，「find」在访达中显示。",
        beats: [900, 2200])
    case .launcherAppAliases?:
      PanePoint(
        spot: Spot.alias, tag: "别名", note: "给 App 起个顺手的名字，打它就找到。", beats: [900, 2200])
    case .launcherWebSearch?:
      PanePoint(
        spot: Spot.web, tag: "网页搜索", note: "本地搜不到时用网站搜你打的字；打关键词、空格再打内容，直接在那个网站里搜。")
    case .launcherScripts?:
      PanePoint(spot: Spot.script, tag: "脚本", note: "自己写的脚本成了启动器里的一条命令，打关键词就跑。")
    case .launcherScriptsEnabled?:
      PanePoint(
        spot: Spot.script, tag: "脚本", note: "选中脚本按 ↩ 就跑；结果在刘海上看、粘贴出来，或者在面板里列出来。",
        beats: [900, 500, 2400])
    case .launcherScriptsGuide?:
      PanePoint(spot: Spot.file, tag: "开头几行", note: "脚本开头写几行注释（名字、关键词、结果给谁），它就成了启动器里的一条命令。")
    case .launcherScriptsAI?:
      PanePoint(spot: Spot.ai, tag: "AI 写的脚本", note: "把写法说明给 AI、说要做什么；它给的脚本拷下来，点「从剪贴板新建」。")
    case .launcherScriptsFolder?:
      PanePoint(spot: Spot.folder, tag: "脚本文件夹", note: "这个文件夹里的脚本都列进启动器；新建脚本也存在这里。")
    case .launcherScriptsOtherFolders?:
      PanePoint(spot: Spot.folder, tag: "共用文件夹", note: "几台 Mac 共用的文件夹（比如 iCloud 云盘里的）里的脚本也列出来，只读。")
    case .launcherScriptsImport?:
      PanePoint(
        spot: Spot.drop, tag: "拖到这里", note: "拖进来的脚本先给你看全文，点「导入」才放进脚本文件夹。",
        beats: [900, 700, 2200])
    case .launcherCommands?:
      PanePoint(
        spot: Spot.command, tag: "命令", note: "内置的命令和你的脚本都在这张表里：改别名、关掉、设快捷键。",
        beats: [900, 2200])
    case .launcherKeys?:
      PanePoint(
        spot: Spot.keys, tag: "按键", note: "↩ 打开选中的那一项，⌘K 看它能做的全部操作。", beats: [900, 500, 2200])
    default:
      PanePoint(title: "启动器现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  // MARK: 画面

  private static let size = SettingsPaneCard.picture
  private static let panelOrigin = CGPoint(x: 12, y: 15)
  private static let panelWidth: CGFloat = 232
  /// 面板底：同真面板的浅 / 深
  private static let panelFill = Style.dynamic(
    light: NSColor(white: 0.985, alpha: 1), dark: NSColor(white: 0.17, alpha: 1))
  /// 面板里的东西都在这几块里（指着面板、位置时不淡）
  private static let base: [AnyHashable] = [Spot.panel, Spot.position]

  var body: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      panel
      extras
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    // 改了设置：从原来的样子过渡到新的样子（行长出来、收走）；减弱动态效果时一下子换
    .animation(
      reduceMotion ? nil : Style.Motion.settle.curve,
      value: [
        "\(showsFrequent)", "\(searchesShortcuts)", bookmarkIDs, historyIDs, "\(scriptsOn)",
        position,
      ]
    )
    .accessibilityHidden(true)
  }

  // MARK: 搜索框里打的是什么、列出什么

  private enum Query { case weather, empty, alias, files, lock }

  private var query: Query {
    switch item {
    case .launcherFrequent?: step >= 1 ? .empty : .weather
    case .launcherAppAliases?: step >= 1 ? .alias : .empty
    case .launcherFileSearch?: step >= 1 ? .files : .empty
    case .launcherCommands?: step >= 1 ? .lock : .empty
    default: .weather
    }
  }

  /// 一行结果
  private enum Result: Hashable {
    case weatherApp, script, shortcut, bookmark, history, web
    case notes, screenshot, settings, calendar, finder
    case terminal, shortcutsApp, pdf, pages, keynote, lock
    /// 关着的那一种（指着它时）：一圈虚线
    case ghost(Spot)
  }

  private var bookmarks: Bool { !Browsers.ids(bookmarkIDs).isEmpty }
  /// 浏览历史只在那一家书签也开着时才搜
  private var history: Bool {
    let on = Browsers.ids(bookmarkIDs)
    return Browsers.ids(historyIDs).contains { on.contains($0) }
  }

  private var pointsScripts: Bool {
    item.map {
      [.launcherScripts, .launcherScriptsEnabled, .launcherScriptsOtherFolders].contains($0)
    }
      ?? false
  }

  private var results: [Result] {
    switch query {
    case .weather:
      var rows: [Result] = [.weatherApp]
      if scriptsOn { rows.append(.script) } else if pointsScripts { rows.append(.ghost(.script)) }
      if searchesShortcuts {
        rows.append(.shortcut)
      } else if item == .launcherShortcuts {
        rows.append(.ghost(.shortcut))
      }
      if bookmarks {
        rows.append(.bookmark)
        if history { rows.append(.history) }
      } else if item == .launcherBrowsers {
        rows.append(.ghost(.bookmarks))
      }
      rows.append(.web)
      return rows
    case .empty: return []
    case .alias: return [.terminal, .shortcutsApp, .web]
    case .files: return [.pdf, .pages, .keynote]
    case .lock: return [.lock, .web]
    }
  }

  /// 空搜索框：收藏两条，开着「列出常用」时下面三条常用
  private var favorites: [Result] { [.notes, .screenshot] }
  private var frequent: [Result] { [.settings, .calendar, .finder] }

  /// 选中的那一行：启用脚本命令时选中查天气（按 ↩ 跑它），别的选第一行
  private var selected: Result? {
    if item == .launcherScriptsEnabled, scriptsOn { return .script }
    return query == .empty ? .notes : results.first
  }

  /// 跑脚本那一下（第 2 步）：面板收走，刘海上出结果
  private var ranScript: Bool { item == .launcherScriptsEnabled && scriptsOn && step >= 2 }

  // MARK: 面板

  private var panel: some View {
    let shape = RoundedRectangle(cornerRadius: 10, style: .continuous)
    return VStack(spacing: 0) {
      searchBar
      Hairline()
      VStack(spacing: 0) {
        if query == .empty { emptyList } else { ForEach(results, id: \.self) { marked($0) } }
      }
      .padding(4)
      Hairline()
      footer
    }
    .frame(width: Self.panelWidth)
    .background(Self.panelFill, in: shape)
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.22), radius: 8, y: 3)
    .overlay(alignment: .bottomTrailing) {
      if item == .launcherKeys, step >= 2 { actionMenu }
    }
    .opacity(ranScript ? 0 : 1)
    .scaleEffect(ranScript ? 0.97 : 1, anchor: .top)
    .paneRing(Spot.panel)
    .offset(x: Self.panelOrigin.x, y: Self.panelOrigin.y)
  }

  /// 搜索框：打着的字 + 插入点（空着时写占位），文件搜索前面一个 open 的标记
  private var searchBar: some View {
    HStack(spacing: 5) {
      Image(systemName: "magnifyingglass").font(.system(size: 9, weight: .medium))
        .foregroundStyle(.secondary)
      if query == .files {
        Text(verbatim: "open").font(.system(size: 8, weight: .semibold))
          .foregroundStyle(Style.brandInk)
          .padding(.horizontal, 4)
          .frame(height: 13)
          .background(Style.brand.opacity(0.18), in: Capsule())
      }
      if let typed {
        typed.font(.system(size: 10.5)).lineLimit(1)
        Rectangle().fill(Style.brand).frame(width: 1, height: 11)
      } else {
        Text("搜索 App、算式；空格开头搜文件").font(.system(size: 8.5)).foregroundStyle(.tertiary)
          .lineLimit(1)
      }
      Spacer(minLength: 0)
    }
    .padding(.horizontal, 8)
    .frame(height: 23)
    .paneDim(in: Self.base + [Spot.frequent, Spot.alias, Spot.files, Spot.command])
  }

  /// 自带例子脚本「查天气」的关键词（同 ScriptLibrary.example：中文 tq，英文 weather）
  private static let keyword = LocalizedStringResource(
    "pane.launcher.query", defaultValue: "tq", comment: "设置演示：启动器搜索框里打的字（自带例子脚本「查天气」的关键词）")

  private var typed: Text? {
    switch query {
    case .weather: Text(Self.keyword)
    case .empty: nil
    case .alias: Text(verbatim: "sh")
    case .files: Text("报告")
    case .lock: Text(verbatim: "lock")
    }
  }

  /// 空搜索框：收藏、常用两组（关着「列出常用」时只有收藏；指着那一行时常用的地方一圈虚线）
  @ViewBuilder private var emptyList: some View {
    header("收藏")
    ForEach(favorites, id: \.self) { marked($0) }
    if showsFrequent {
      VStack(spacing: 0) {
        header("常用")
        ForEach(frequent, id: \.self) { row($0) }
      }
      .paneSpot(Spot.frequent, also: Self.base)
      .transition(.opacity)
    } else if item == .launcherFrequent {
      PaneGhost().frame(height: 30).padding(.top, 3).paneSpot(Spot.frequent)
    }
  }

  private func header(_ title: LocalizedStringResource) -> some View {
    Text(plain: title).font(.system(size: 6.5, weight: .semibold)).foregroundStyle(.tertiary)
      .frame(maxWidth: .infinity, alignment: .leading)
      .padding(.leading, 5)
      .frame(height: 11, alignment: .bottom)
      .paneDim(in: Self.base + [Spot.frequent])
  }

  /// 一行，挂上它被指的那一块
  @ViewBuilder private func marked(_ result: Result) -> some View {
    if let spot = spot(result) {
      row(result).paneSpot(spot, also: Self.base)
        .transition(.opacity.combined(with: .move(edge: .top)))
    } else {
      row(result).paneDim(in: Self.base + [Spot.keys])
        .transition(.opacity.combined(with: .move(edge: .top)))
    }
  }

  /// 各行自己被指的那一块（跑完脚本那一步描的是刘海上的结果）
  private func spot(_ result: Result) -> Spot? {
    switch result {
    case .script: ranScript ? nil : .script
    case .shortcut: .shortcut
    case .bookmark, .history: .bookmarks
    case .web: .web
    case .terminal: .alias
    case .pdf, .pages, .keynote: .files
    case .lock: .command
    case .ghost(let spot): spot
    default: nil
    }
  }

  @ViewBuilder private func row(_ result: Result) -> some View {
    if case .ghost = result {
      PaneGhost().frame(height: 18)
    } else {
      let isSelected = result == selected
      HStack(spacing: 5) {
        icon(result).frame(width: 13, height: 13)
        HStack(spacing: 4) {
          title(result).font(.system(size: 8.5, weight: .medium)).lineLimit(1)
          if let subtitle = subtitle(result) {
            subtitle.font(.system(size: 7.5)).foregroundStyle(.secondary).lineLimit(1)
          }
        }
        Spacer(minLength: 4)
        if item == .launcherScriptsOtherFolders, result == .script {
          Image(systemName: "lock.fill").font(.system(size: 6)).foregroundStyle(.tertiary)
        }
        kind(result).font(.system(size: 7)).foregroundStyle(.tertiary).lineLimit(1)
      }
      .padding(.horizontal, 5)
      .frame(height: 18)
      .background(
        RoundedRectangle(cornerRadius: 5, style: .continuous)
          .fill(isSelected ? Style.selectedFill : .clear)
      )
    }
  }

  @ViewBuilder private func icon(_ result: Result) -> some View {
    switch result {
    case .weatherApp:
      PaneAppIcon(bundle: "com.apple.weather", symbol: "cloud.sun.fill", color: .blue)
    case .script:
      Text(verbatim: "⛅").font(.system(size: 10)).frame(width: 13, height: 13)
    case .shortcut, .shortcutsApp:
      PaneAppIcon(bundle: "com.apple.shortcuts", symbol: "square.stack.3d.up.fill", color: .pink)
    case .bookmark, .history:
      let browser = Browsers.all.first { $0.id == detail } ?? Browsers.all[0]
      PaneAppIcon(bundle: browser.bundleID, symbol: "safari", color: .blue)
    case .web: KindTile(symbol: "magnifyingglass", color: Style.Family.search, size: 13)
    case .notes: PaneAppIcon(bundle: "com.apple.Notes", symbol: "note.text", color: .yellow)
    case .screenshot:
      PaneAppIcon(
        bundle: "com.apple.screenshot.launcher", symbol: "camera.viewfinder", color: .gray)
    case .settings:
      PaneAppIcon(bundle: "com.apple.systempreferences", symbol: "gearshape.fill", color: .gray)
    case .calendar: PaneAppIcon(bundle: "com.apple.iCal", symbol: "calendar", color: .red)
    case .finder: PaneAppIcon(bundle: "com.apple.finder", symbol: "face.smiling", color: .blue)
    case .terminal: PaneAppIcon(bundle: "com.apple.Terminal", symbol: "terminal", color: .black)
    case .pdf: PaneFileIcon(type: .pdf)
    case .pages: PaneFileIcon(type: UTType("com.apple.iwork.pages.sffpages") ?? .rtf)
    case .keynote: PaneFileIcon(type: UTType("com.apple.iwork.keynote.sffkey") ?? .presentation)
    case .lock: KindTile(symbol: "lock.fill", color: Style.Family.command, size: 13)
    case .ghost: EmptyView()
    }
  }

  private func title(_ result: Result) -> Text {
    switch result {
    case .weatherApp: Text("天气")
    case .script:
      Text(
        LocalizedStringResource(
          "pane.launcher.script", defaultValue: "查天气",
          comment: "设置演示：自带例子脚本的名字（同 ScriptLibrary.example）"))
    case .shortcut: Text("今日天气")
    case .bookmark: Text("天气预报")
    case .history: Text("北京天气 15 天")
    case .web: Text("用\(engineName)搜索")
    case .notes: Text("备忘录")
    case .screenshot: Text("截屏")
    case .settings: Text("系统设置")
    case .calendar:
      Text(
        LocalizedStringResource(
          "pane.launcher.calendar", defaultValue: "日历", comment: "设置演示：日历 App 的名字"))
    case .finder: Text("访达")
    case .terminal: Text("终端")
    case .shortcutsApp: Text("快捷指令")
    case .pdf: Text("2026 Q4 报告.pdf")
    case .pages: Text("季度报告草稿.pages")
    case .keynote: Text("年度报告.key")
    case .lock: Text("锁定屏幕")
    case .ghost: Text(verbatim: "")
    }
  }

  private func subtitle(_ result: Result) -> Text? {
    switch result {
    case .bookmark: Text(verbatim: "weather.com.cn")
    case .history: Text(verbatim: "weather.com.cn")
    case .terminal: Text("别名 \("sh")")
    case .pdf: Text("文稿")
    case .pages: Text("桌面")
    case .keynote: Text("iCloud 云盘")
    case .lock: Text(verbatim: "lock")
    case .script: Text(Self.keyword)
    default: nil
    }
  }

  /// 行右边的种类（同真面板的说法）
  private func kind(_ result: Result) -> Text {
    switch result {
    case .script:
      Text(
        LocalizedStringResource("launcher.kind.script", defaultValue: "脚本", comment: "启动器行右侧的类型"))
    case .shortcut: Text("快捷指令")
    case .bookmark: Text("书签")
    case .history: Text("历史")
    case .web:
      Text(
        LocalizedStringResource("launcher.kind.search", defaultValue: "搜索", comment: "启动器行右侧的类型"))
    case .pdf: Text(verbatim: "PDF")
    case .pages: Text(verbatim: "Pages")
    case .keynote: Text(verbatim: "Keynote")
    case .lock:
      Text(
        LocalizedStringResource("launcher.kind.system", defaultValue: "系统", comment: "启动器行右侧的类型"))
    case .ghost: Text(verbatim: "")
    default:
      Text(LocalizedStringResource("launcher.kind.app", defaultValue: "应用", comment: "启动器行右侧的类型"))
    }
  }

  /// 兜底的那个网站的名字（网页搜索列表里开着兜底的第一个；没存过列表 = 按地区的默认）
  private var engineName: String {
    let engines = SearchEngineDetail.decode(enginesData)
    guard let engine = (engines.isEmpty ? WebSearch.defaults : engines).first(where: \.enabled)
    else { return "Google" }
    return WebSearch.presetTitle(id: engine.id, name: engine.name).map { String(localized: $0) }
      ?? engine.name
  }

  /// 底栏：选中那一项的种类 ｜ 打开 ↩ · 操作 ⌘K（演 ⌘K 时按下去）；跑脚本时 ↩ 按下去
  private var footer: some View {
    let enter = item == .launcherScriptsEnabled && step == 1
    let command = item == .launcherKeys && step == 1
    return HStack(spacing: 4) {
      if let selected {
        icon(selected).frame(width: 10, height: 10)
        kind(selected)
      }
      Spacer()
      Text("打开")
      PaneKey(text: "↩", primary: true, pressed: enter)
      Text(verbatim: "·").foregroundStyle(.tertiary)
      Text("操作")
      PaneKey(text: "⌘K", pressed: command)
    }
    .font(.system(size: 7.5))
    .foregroundStyle(.secondary)
    .padding(.horizontal, 8)
    .frame(height: 16)
    .paneSpot(Spot.keys, also: Self.base + [Spot.script])
  }

  /// ⌘K：面板右下角长出操作菜单（同真面板锚在右下）
  private var actionMenu: some View {
    let shape = RoundedRectangle(cornerRadius: 7, style: .continuous)
    return VStack(alignment: .leading, spacing: 0) {
      menuRow("打开", key: "↩", selected: true)
      menuRow("在访达中显示", key: "⌘↩")
      menuRow("加入收藏", key: "⌘D")
      menuRow("拷贝路径", key: "⌥⌘C")
    }
    .padding(3)
    .frame(width: 118)
    .background(.regularMaterial, in: shape)
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.25), radius: 6, y: 2)
    .padding(.trailing, 6)
    .padding(.bottom, 20)
    .transition(.scale(scale: 0.8, anchor: .bottomTrailing).combined(with: .opacity))
    .paneSpot(Spot.keys, also: Self.base)
  }

  private func menuRow(_ title: LocalizedStringResource, key: String, selected: Bool = false)
    -> some View
  {
    HStack(spacing: 4) {
      Text(plain: title).font(.system(size: 7.5)).lineLimit(1)
      Spacer(minLength: 4)
      Text(verbatim: key).font(.system(size: 7, design: .rounded)).foregroundStyle(.secondary)
    }
    .padding(.horizontal, 5)
    .frame(height: 15)
    .background(
      RoundedRectangle(cornerRadius: 4, style: .continuous)
        .fill(selected ? Style.selectedFill : .clear))
  }

  // MARK: 按行另摆的

  @ViewBuilder private var extras: some View {
    switch item {
    case .launcherPanelPosition?: positionMap
    case .launcherScriptsEnabled?:
      if ranScript {
        PaneNotice(content: Self.scriptResult)
          .frame(width: Self.size.width)
          // 描圈落在刘海上那一条上（岛的画布比它大得多）
          .overlay(alignment: .top) {
            Color.clear.frame(width: PaneNotice.notice.width, height: PaneNotice.notice.height)
              .paneSpot(Spot.script)
          }
          .transition(.opacity)
      }
    case .launcherScriptsGuide?: guideWindow.offset(x: 96, y: 64)
    case .launcherScriptsAI?: aiWindow.offset(x: 94, y: 58)
    case .launcherScriptsFolder?: folderWindow(shared: false).offset(x: 100, y: 78)
    case .launcherScriptsOtherFolders?: folderWindow(shared: true).offset(x: 100, y: 78)
    case .launcherScriptsImport?: importScene
    default: EmptyView()
    }
  }

  /// 面板出现在哪：左下角一小块屏幕（同那一行的缩略图，放大一点）
  private var positionMap: some View {
    PanelPositionThumbnail(position: position)
      .frame(width: 72, height: 46)
      .scaleEffect(1.25, anchor: .topLeading)
      .frame(width: 90, height: 57.5, alignment: .topLeading)
      .clipShape(RoundedRectangle(cornerRadius: 5, style: .continuous))
      .overlay(RoundedRectangle(cornerRadius: 5, style: .continuous).hairlineBorder())
      .shadow(color: .black.opacity(0.25), radius: 5, y: 2)
      .paneSpot(Spot.position)
      .offset(x: 12, y: Self.size.height - 68)
  }

  /// 跑完查天气：刘海上的那一行（摆的，不是真的天气）
  private static var scriptResult: Island.Content {
    var content = Island.Content(
      title: "北京：⛅ +12°C", tone: .info, symbol: "cloud.sun.fill", leading: .tone)
    content.dwell = 3600
    return content
  }

  /// 让 AI 写、拖进来导入的那个脚本的名字（摆出来的）
  private static var ratesTitle: String {
    String(
      localized: "pane.launcher.rates", defaultValue: "查汇率", comment: "设置演示：AI 写的、拖进来导入的那个例子脚本的名字")
  }

  /// 例子脚本的开头几行（同「用例子新建」建出来的那一份）
  private static var exampleLines: [String] {
    Array(ScriptLibrary.example.split(separator: "\n", omittingEmptySubsequences: false).prefix(7))
      .map(String.init)
  }

  /// 编辑器里的例子脚本：开头那几行 # @kitty.… 是描圈的那一块
  private var guideWindow: some View {
    let lines = Self.exampleLines
    return PaneWindow(
      title: Text(verbatim: String(localized: Self.keyword) + ".sh"),
      size: CGSize(width: 152, height: 106)
    ) {
      VStack(alignment: .leading, spacing: 1.5) {
        code(lines.first ?? "", color: .secondary)
        VStack(alignment: .leading, spacing: 1.5) {
          ForEach(Array(lines.dropFirst().prefix(5).enumerated()), id: \.offset) {
            code($0.element, color: Color(nsColor: .systemGreen))
          }
        }
        .paneSpot(Spot.file)
        code("city=\"$1\"", color: .primary)
      }
      .padding(5)
    }
  }

  private func code(_ line: String, color: Color) -> some View {
    Text(verbatim: line).font(.system(size: 6, design: .monospaced)).foregroundStyle(color)
      .lineLimit(1)
  }

  /// 和 AI 的对话：你贴的写法说明 + 一句要做什么，它回一个写好的脚本
  private var aiWindow: some View {
    PaneWindow(title: Text(verbatim: "AI"), size: CGSize(width: 156, height: 118)) {
      VStack(alignment: .trailing, spacing: 4) {
        Text("（写法说明）……帮我写个查汇率的脚本")
          .font(.system(size: 6.5)).lineLimit(2)
          .foregroundStyle(Style.onBrand)
          .padding(.horizontal, 5).padding(.vertical, 3)
          .background(Style.brand, in: RoundedRectangle(cornerRadius: 6, style: .continuous))
          .frame(maxWidth: 120, alignment: .trailing)
        VStack(alignment: .leading, spacing: 1.5) {
          code("#!/bin/zsh", color: .secondary)
          code("# @kitty.title " + Self.ratesTitle, color: Color(nsColor: .systemGreen))
          code("# @kitty.keyword hl", color: Color(nsColor: .systemGreen))
          code("curl -s \"…/rates?from=$1\"", color: .primary)
        }
        .padding(5)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(Style.controlFill, in: RoundedRectangle(cornerRadius: 6, style: .continuous))
        .paneSpot(Spot.ai)
      }
      .padding(6)
    }
  }

  /// 访达里的脚本文件夹（共用的那个在 iCloud 云盘里，名字前一朵云）
  private func folderWindow(shared: Bool) -> some View {
    let files: [(String, UTType)] = [
      (String(localized: Self.keyword) + ".sh", .shellScript), ("hl.py", .pythonScript),
      ("fy.js", .javaScript),
    ]
    return PaneWindow(
      title: shared ? Text("共用脚本") : Text(verbatim: "scripts"), size: CGSize(width: 146, height: 88)
    ) {
      VStack(alignment: .leading, spacing: 2) {
        HStack(spacing: 3) {
          Image(systemName: shared ? "icloud" : "folder").font(.system(size: 6.5))
          Group { if shared { Text("iCloud 云盘") } else { Text("脚本命令") } }.font(.system(size: 6.5))
        }
        .foregroundStyle(.secondary)
        ForEach(files, id: \.0) { file in
          HStack(spacing: 4) {
            PaneFileIcon(type: file.1).frame(width: 12, height: 12)
            Text(verbatim: file.0).font(.system(size: 7.5))
            Spacer(minLength: 0)
            if shared {
              Image(systemName: "lock.fill").font(.system(size: 5.5)).foregroundStyle(.tertiary)
            }
          }
        }
      }
      .padding(6)
    }
    .paneSpot(Spot.folder)
  }

  /// 拖脚本文件进来：落进虚线框（亮起来），然后先看全文的那一张
  private var importScene: some View {
    ZStack(alignment: .topLeading) {
      if step >= 2 {
        PaneWindow(title: Text("导入「\("hl.py")」？"), size: CGSize(width: 150, height: 96)) {
          VStack(alignment: .leading, spacing: 1.5) {
            code("#!/usr/bin/env python3", color: .secondary)
            code("# @kitty.title " + Self.ratesTitle, color: Color(nsColor: .systemGreen))
            code("# @kitty.keyword hl", color: Color(nsColor: .systemGreen))
            Spacer(minLength: 0)
            HStack(spacing: 4) {
              Spacer()
              Text("取消").font(.system(size: 7)).padding(.horizontal, 6).frame(height: 12)
                .background(Style.controlFill, in: Capsule())
              Text("导入").font(.system(size: 7, weight: .semibold)).foregroundStyle(Style.onBrand)
                .padding(.horizontal, 6).frame(height: 12)
                .background(Style.brand, in: Capsule())
            }
          }
          .padding(5)
        }
        .paneSpot(Spot.drop)
        .transition(.scale(scale: 0.92).combined(with: .opacity))
        .offset(x: 96, y: 70)
      } else {
        RoundedRectangle(cornerRadius: 8, style: .continuous)
          .fill(step >= 1 ? Style.brand.opacity(0.12) : Color(nsColor: .windowBackgroundColor))
          .overlay(
            RoundedRectangle(cornerRadius: 8, style: .continuous)
              .strokeBorder(
                step >= 1 ? Style.brand : .secondary,
                style: StrokeStyle(lineWidth: 1, dash: [3, 2.5]))
          )
          .overlay {
            Text("把脚本文件拖到这里导入").font(.system(size: 7)).foregroundStyle(.secondary)
              .multilineTextAlignment(.center).padding(.horizontal, 8)
          }
          .frame(width: 132, height: 56)
          .paneSpot(Spot.drop)
          .offset(x: 110, y: 106)
        VStack(spacing: 2) {
          PaneFileIcon(type: .pythonScript).frame(width: 24, height: 24)
          Text(verbatim: "hl.py").font(.system(size: 6.5))
        }
        .overlay(alignment: .bottomTrailing) { StageCursor().offset(x: 6, y: 8) }
        .offset(x: step >= 1 ? 162 : 40, y: step >= 1 ? 118 : 128)
      }
    }
  }
}
