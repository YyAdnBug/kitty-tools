// 启动器命令的快捷键（第三轮 D1；第五轮体检 H1 从 LauncherModel.swift 拆出）：偏好里那段 JSON 的读写、按快捷键直接跑一条命令、脚本的别名。
// 2026-12-24 起不只是命令（用户「按推荐做」，PLAN §10「自己设快捷键」）：启动器里搜得到的固定东西——App、网页搜索和快捷链接、没有全局动作的
// 内置动作（暂停记录、状态屏的一个状态…）、快捷指令——选中按 ⌘K「设置快捷键…」就地录（LauncherHotKeyPage），存在同一段 JSON 里，
// 编号的前缀不同（LauncherHotKeyItem）。旧版本读到不认识的前缀不注册、原样留着。
// 手势、鼠标键、命令快捷键、主界面格子（以后新加的也一样）跑命令都走 runHotKey：脚本还没读过时它先读、读完接着跑，各入口不用自己管。

import AppKit
import SwiftUI

/// 命令以外能设快捷键的几种，和偏好里的编号互换。编号发布后别改（跟着导出、同步走）
enum LauncherHotKeyItem: Equatable {
  /// bundle id
  case app(String)
  /// SearchEngine.id（网页搜索、快捷链接）
  case web(String)
  /// 内置动作的 id（LauncherItem.actions 的 target）；有全局动作的那些不在这里，直接设全局快捷键
  case action(String)
  /// 快捷指令的名字
  case shortcut(String)

  init?(_ id: String) {
    let rest = id.firstIndex(of: ":").map { String(id[id.index(after: $0)...]) } ?? ""
    guard !rest.isEmpty else { return nil }
    switch id.prefix(id.count - rest.count) {
    case "app:": self = .app(rest)
    case "web:": self = .web(rest)
    case "action:": self = .action(rest)
    case "shortcut:": self = .shortcut(rest)
    default: return nil
    }
  }

  var id: String {
    switch self {
    case .app(let bundleID): "app:" + bundleID
    case .web(let id): "web:" + id
    case .action(let target): "action:" + target
    case .shortcut(let name): "shortcut:" + name
    }
  }

  /// 给人看的名字（快捷键页「自己加的」、查重的提示）；东西不在了的写编号里的那一段
  var title: String {
    switch self {
    case .app(let bundleID):
      Self.appURL(bundleID).map { AppCatalog.systemName(path: $0.path) } ?? bundleID
    case .web(let id):
      WebSearch.engines.first { $0.id == id }?.displayName ?? String(localized: "删掉的网页搜索")
    case .action(let target):
      if let extra = MenuExtra(rawValue: target) {
        extra.title.replacing("…", with: "")
      } else if let item = LauncherItem.scriptActions.first(where: { $0.target == target }) {
        item.title
      } else {
        StatusPreset.load().first { LauncherItem.statusPresetPrefix + $0.id == target }?
          .displayTitle ?? String(localized: "删掉的状态")
      }
    case .shortcut(let name): name
    }
  }

  /// 快捷键页那一行的色块
  var tile: (symbol: String, color: Color) {
    switch self {
    case .app: ("app.fill", Style.Family.general)
    case .web: ("globe", Style.Family.search)
    case .action(let target):
      if let extra = MenuExtra(rawValue: target) {
        (extra.symbol, extra.color)
      } else if target.hasPrefix(LauncherItem.statusPresetPrefix) {
        (HotKeyAction.statusScreen.symbol, HotKeyAction.statusScreen.color)
      } else {
        ("terminal.fill", Style.Family.command)
      }
    case .shortcut: ("square.stack.3d.up.fill", Style.Family.command)
    }
  }

  /// 这台 Mac 上那个 App 在哪（没装 nil）
  static func appURL(_ bundleID: String) -> URL? {
    NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundleID)
  }
}

extension LauncherModel {
  // MARK: 命令的快捷键（第三轮 D1）

  /// 最多这么多条（文件、同步来的再多也不读）
  static let maxCommandHotKeys = 200

  /// 偏好里那段 JSON → 编号 → 组合：读不出来的、过不了录制框规矩的（缺修饰键、通用编辑键）、连按两下的（命令的快捷键
  /// 只认组合）都丢掉。纯函数，配单测
  static func commandHotKeys(fromText text: String) -> [String: HotKey] {
    guard let data = text.data(using: .utf8),
      let decoded = try? JSONDecoder().decode([String: HotKey].self, from: data)
    else { return [:] }
    let usable = decoded.filter {
      !$0.key.isEmpty && $0.value.isUsable && $0.value.doubleTap == nil
    }
    return Dictionary(
      uniqueKeysWithValues: usable.sorted { $0.key < $1.key }.prefix(maxCommandHotKeys).map {
        ($0.key, $0.value)
      })
  }

  static func text(of hotKeys: [String: HotKey]) -> String {
    let encoder = JSONEncoder()
    encoder.outputFormatting = [.sortedKeys, .withoutEscapingSlashes]
    guard !hotKeys.isEmpty, let data = try? encoder.encode(hotKeys) else { return "" }
    return String(decoding: data, as: UTF8.self)
  }

  /// 一条命令给人看的名字（查重的提示里）：关键词命令、系统命令的名字，脚本的文件名，App 这些见 LauncherHotKeyItem
  static func commandTitle(_ id: String) -> String {
    if let item = LauncherHotKeyItem(id) { return item.title }
    if let builtIn = LauncherCommands.builtIns.first(where: { $0.id == id }) {
      return builtIn.title
    }
    let system = LauncherCommands.systemID("")
    if id.hasPrefix(system),
      let command = SystemCommand(rawValue: String(id.dropFirst(system.count)))
    {
      return command.title
    }
    return ((id.hasPrefix("bundled:") ? String(id.dropFirst("bundled:".count)) : id) as NSString)
      .lastPathComponent
  }

  /// 偏好里存着的（录制框、热键中心读）
  static func savedCommandHotKeys(_ defaults: UserDefaults = .standard) -> [String: HotKey] {
    commandHotKeys(fromText: defaults.string(forKey: Prefs.launcherCommandHotKeys) ?? "")
  }

  /// 改一条（nil = 清除）
  static func setCommandHotKey(
    _ hotKey: HotKey?, for id: String, _ defaults: UserDefaults = .standard
  ) {
    var all = savedCommandHotKeys(defaults)
    all[id] = hotKey
    defaults.set(text(of: all), forKey: Prefs.launcherCommandHotKeys)
  }

  /// 这条命令在这台 Mac 上有（关着的也算；录制框查重只算有的）
  func hasCommand(_ id: String) -> Bool {
    switch LauncherHotKeyItem(id) {
    case .app(let bundleID): return LauncherHotKeyItem.appURL(bundleID) != nil
    case .web(let engine): return engines().contains { $0.id == engine }
    case .action(let target):
      return MenuExtra(rawValue: target) != nil
        || LauncherItem.scriptActions.contains { $0.target == target }
        || actionState().statusPresets.contains {
          LauncherItem.statusPresetPrefix + $0.id == target
        }
    // 列表是呼出启动器时才在后台列的：还没列过的当它在，真没有的按下去岛上会说没运行成
    case .shortcut(let name): return shortcutNames.isEmpty || shortcutNames.contains(name)
    case nil: break
    }
    let system = LauncherCommands.systemID("")
    return LauncherCommands.builtIns.contains { $0.id == id }
      || (id.hasPrefix(system)
        && SystemCommand(rawValue: String(id.dropFirst(system.count))) != nil)
      || scripts().contains { LauncherCommands.scriptID($0) == id }
  }

  /// 这条命令此刻按快捷键能不能做事：开着；脚本在（这台 Mac 上有、脚本命令开着）；关键词命令的功能开着、还有别名（别名清空了
  /// 打不出它）；系统命令都在
  func canRunHotKey(_ id: String) -> Bool {
    switch LauncherHotKeyItem(id) {
    case .app: return hasCommand(id)
    case .shortcut: return shortcutsOn && hasCommand(id)
    // 网页搜索是打开启动器、填好「关键词 空格」：关键词清空了就打不出它
    case .web(let engine):
      return engines().contains { $0.id == engine && ($0.isQuicklink || !$0.keyword.isEmpty) }
    case .action(let target):
      guard hasCommand(id) else { return false }
      if let extra = MenuExtra(rawValue: target) {
        return extra.section?.feature.map(features.contains) != false
      }
      return target.hasPrefix(LauncherItem.statusPresetPrefix)
        ? features.contains(.statusScreen) : scriptsOn()
    case nil: break
    }
    return Self.canRun(id, settings: commandSettings(), scripts: scripts(), features: features)
  }

  /// 编号是脚本、开着，这一刻的列表里却没有它：App 重新打开后还没读过，或者读的时候那块盘没接上，也可能真的删了——
  /// 再读一遍才知道
  private func lacksScript(_ id: String) -> Bool {
    LauncherCommands.isScriptID(id) && scriptsOn() && commandSettings().isOn(id)
      && !canRunHotKey(id)
  }

  /// 热键中心注册哪些：此刻能做事的；脚本还没读过时，给脚本设的先都注册着（按了先读再跑，文件夹卡住时也有话说），
  /// 读完一遍再把不在的收掉（ScriptLibrary.onChange）
  func holdsHotKey(_ id: String) -> Bool {
    canRunHotKey(id) || (!scriptsLoaded() && lacksScript(id))
  }

  /// canRunHotKey 的本体（纯的：设置 › 触控板手势列能选的命令时不用建启动器面板）。scripts 是这台有的脚本（脚本命令关着时是空的）
  static func canRun(
    _ id: String, settings: LauncherCommands.Settings, scripts: [ScriptCommand],
    features: Set<Feature>
  ) -> Bool {
    guard settings.isOn(id) else { return false }
    if scripts.contains(where: { LauncherCommands.scriptID($0) == id }) { return true }
    if let builtIn = LauncherCommands.builtIns.first(where: { $0.id == id }) {
      let needs: Feature? =
        switch builtIn.keyword {
        case "cb": .clipboard
        case "sn": .snippets
        case "fy": .translate
        case "remind": .reminders
        default: nil
        }
      return needs.map(features.contains) != false
        && settings.alias(id, default: builtIn.keyword) != nil
    }
    return id.hasPrefix(LauncherCommands.systemID(""))
      && SystemCommand(rawValue: String(id.dropFirst(LauncherCommands.systemID("").count))) != nil
  }

  /// 「命令和别名」里给一条命令设的快捷键按下了（第三轮 D1）。脚本：从网上下载没看过的、要参数的（含列表）、写了 confirm 的
  /// 打开启动器，做在启动器里按 ↩ 的那一步（先看全文 / 填好「关键词 空格」/ 选中并上膛）；全文输出的打开启动器看输出；
  /// 别的直接跑（粘贴的粘进眼前的 App）。关键词命令打开启动器、填好「关键词 空格」。系统命令要确认的同脚本，别的直接做。
  /// 使用只记总数，不记在当时搜索框里的字上
  func runHotKey(_ id: String) {
    guard canRunHotKey(id) else {
      // 列表里没有这条脚本：先读一遍再说。别的是注册着、东西却刚没了（卸掉的 App）：响一声，别按了没反应
      return lacksScript(id) ? runAfterReading(id) : NSSound.beep()
    }
    if let item = LauncherHotKeyItem(id) { return runItem(item) }
    let settings = commandSettings()
    if let script = activeScripts.first(where: { LauncherCommands.scriptID($0) == id }) {
      let item = LauncherItem.script(script, alias: scriptAlias(script))
      let unreviewed = script.isDownloaded && !approvedScripts.contains(script.path)
      if unreviewed || script.takesInput || script.confirmation != nil {
        return showAndExecute(item, word: scriptAlias(script) ?? script.title)
      }
      if startWithoutPanel(script, arguments: []) { usage.record(item, query: "") }
      return
    }
    if let builtIn = LauncherCommands.builtIns.first(where: { $0.id == id }),
      let alias = settings.alias(id, default: builtIn.keyword)
    {
      guard showPanel() else { return }
      showsActions = false
      query = alias + " "
      return
    }
    let keyword = String(id.dropFirst(LauncherCommands.systemID("").count))
    guard let command = SystemCommand(rawValue: keyword),
      let item = systemItems.first(where: { $0.target == keyword })
    else { return }
    if command.confirmation != nil {
      return showAndExecute(item, word: settings.alias(id, default: keyword) ?? command.title)
    }
    usage.record(item, query: "")
    runWithoutPanel {
      close()
      perform(.command(command))
    }
  }

  /// 不经过启动器跑一条脚本（快捷键、访达右键）：全文输出的打开启动器看输出，别的直接跑。false = 启动器叫不出来、没跑
  @discardableResult func startWithoutPanel(_ script: ScriptCommand, arguments: [String]) -> Bool {
    if script.mode == .full {
      guard showPanel() else { return false }
      showsActions = false
      // 它自己还在跑：start 会在岛上说「还在运行」，不动眼前那一页（清空搜索框会停掉它）
      if runningScripts[script.path] == nil {
        // 别的全文脚本的那一页还在跑：交给岛（跑完说一声带「看输出」），不停掉它（第 4 批评审）
        if let current = output, current.isRunning {
          output = nil
          detach(current.script)
        }
        query = ""
      }
    }
    runWithoutPanel { start(script, arguments: arguments) }
    return true
  }

  private func runAfterReading(_ id: String) {
    afterReading(id, title: Self.commandTitle(id)) { [unowned self] in
      canRunHotKey(id)
    } run: { [unowned self] in
      runHotKey(id)
    }
  }

  /// 先读脚本，读完接着跑一次。等着时再按同一条不算；超过 1 秒岛上说在读。到点还没读完（rereadScripts 的上限）就说清楚、这次
  /// 不跑了——过了很久才突然跑起来更吓人；读完了还是没有，说它不在了
  func afterReading(
    _ id: String, title: String, isReady: @escaping () -> Bool, run: @escaping () -> Void
  ) {
    guard awaitingScripts[id] == nil else { return }
    let progress: LocalizedStringResource = "正在读取脚本…"
    awaitingScripts[id] = Task { [weak self] in
      guard let self else { return }
      let isRead = await Island.whenSlow(after: .seconds(1)) { [weak self] in
        self?.island?.show(progress, tone: .progress, symbol: "terminal.fill")
      } work: {
        await self.rereadScripts(isReady)
      }
      awaitingScripts[id] = nil
      island?.dismiss(ifShowing: progress)
      if isReady() { return run() }
      NSSound.beep()
      if isRead {
        island?.show("「\(title)」不在了", detail: "脚本被删掉、改了名，或者那块盘没接上", tone: .warning)
      } else {
        island?.show(
          "脚本文件夹没有反应", detail: "可能在断开的网络盘上，「\(title)」这次没有运行", tone: .error)
      }
    }
  }

  /// 命令以外的：App 和快捷链接直接打开，网页搜索打开启动器、填好「关键词 空格」，内置动作、快捷指令直接做
  private func runItem(_ item: LauncherHotKeyItem) {
    switch item {
    case .app(let bundleID):
      guard let url = LauncherHotKeyItem.appURL(bundleID) else { return }
      let row = apps.first { $0.appBundleID == bundleID }
      runWithoutPanel {
        close()
        launch(url, row, query: "")
      }
    case .web(let id):
      guard let engine = engines().first(where: { $0.id == id }) else { return }
      guard engine.isQuicklink, let row = WebSearch.quicklinkItems(engines: [engine]).first else {
        guard showPanel() else { return }
        showsActions = false
        query = engine.keyword + " "
        return
      }
      guard let url = row.kind == .path ? URL(filePath: row.target) : URL(string: row.target) else {
        island?.show("打不开「\(row.title)」", tone: .error)
        return
      }
      runWithoutPanel {
        close()
        launch(url, row, query: "")
      }
    case .action(let target):
      // 这会儿没有这一项（暂停着时的「忽略下一次复制」、没在排队时的「停止粘贴队列」）：启动器里也不列
      if let extra = MenuExtra(rawValue: target), !extra.isAvailable(actionState()) {
        return NSSound.beep()
      }
      runWithoutPanel {
        close()
        runAction(target)
      }
    case .shortcut(let name):
      runWithoutPanel {
        close()
        SystemShortcuts.run(name, island: island)
      }
    }
  }

  // MARK: 就地设快捷键（2026-12-24）

  /// 列表换成的录制页：给哪一行录、录的是哪一个
  struct HotKeyEdit {
    let item: LauncherItem
    let target: KeyTarget
    /// 录制框停录用（同设置窗换页）：收起面板、Esc、打字离开这一页时当场停下监听、恢复热键，不等视图拆掉
    let session = SettingsPageSession(appearsActive: true)
  }

  /// 这一行能设快捷键的话，录的是哪一个：有全局动作的设全局快捷键，App、命令、脚本、网页搜索和快捷链接、别的内置动作、快捷指令存进
  /// 命令那一段。会消失的（文件、剪贴板条目、窗口、菜单项…）和在 quit / hide 这些模式里列的 nil
  func hotKeyTarget(of item: LauncherItem) -> KeyTarget? {
    func target(_ item: LauncherHotKeyItem, _ title: String) -> KeyTarget {
      .command(id: item.id, title: title)
    }
    if let id = commandID(of: item) {
      // 关键词命令那一行的标题是一句用法，写命令的名字
      return .command(id: id, title: item.kind == .prompt ? Self.commandTitle(id) : item.title)
    }
    switch item.kind {
    case .app:
      guard commandRequest == nil, let id = item.appBundleID, !id.isEmpty else { return nil }
      return target(.app(id), item.title)
    case .action:
      if !item.isStatusPreset, let action = item.hotKeyAction { return .global(action) }
      return target(.action(item.target), item.title)
    case .system:
      return SystemShortcuts.name(fromTarget: item.target).map { target(.shortcut($0), $0) }
    case .prompt:
      return engines().first { !$0.isQuicklink && $0.id == item.target }
        .map { target(.web($0.id), $0.displayName) }
    case .url, .path:
      return engines().first {
        $0.isQuicklink && WebSearch.quicklinkTarget($0) == (item.kind, item.target)
      }.map { target(.web($0.id), $0.displayName) }
    default: return nil
    }
  }

  /// ⌘K「设置快捷键…」：列表换成录制页，一出来就开始录
  func editHotKey(_ item: LauncherItem, _ target: KeyTarget) {
    hotKeyNote = nil
    hotKeyEdit = HotKeyEdit(item: item, target: target)
  }

  /// 离开录制页（Esc、收起面板、打字）
  func closeHotKeyEdit() {
    guard let edit = hotKeyEdit else { return }
    edit.session.pause()
    hotKeyEdit = nil
    hotKeyNote = nil
  }

  /// 打开启动器、打 word、选中那一行按一下 ↩（上膛、补关键词、先看全文都在 execute 里）
  private func showAndExecute(_ item: LauncherItem, word: String) {
    guard showPanel() else { return }
    // ⌘K 菜单开着时收起：不然上了膛的那句压在菜单下面，菜单第一项（执行）再按一下 ↩ 就跑了（第 4 批评审）
    showsActions = false
    query = word
    guard let index = results.firstIndex(where: { $0.id == item.id }) else { return }
    selection = index
    execute(results[index])
  }

  /// 启动器没开着时直接做：close() 会记「执行过」（下次收起清掉查询），没开着就不该记
  private func runWithoutPanel(_ work: () -> Void) {
    let wasShown = isShown
    work()
    if !wasShown { executed = false }
  }

  /// 一条脚本此刻的别名：「命令」表里改过的用改过的，没改过的是头部写的 keyword
  func scriptAlias(_ script: ScriptCommand) -> String? {
    commandSettings().alias(LauncherCommands.scriptID(script), default: script.keyword)
  }
}
