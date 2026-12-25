// 启动器系统命令单测：目录（符号、保留关键词）、匹配（Alfred 关键词、中文名 / 口语 / 拼音）、带对象模式的解析与
// 列举过滤、执行流程（面板先收起、不记使用、不可撤销的要再按一次）。执行只走注入的 perform，从不真锁屏、关机。

import AppKit
import Testing

@testable import KittyTools

struct SystemCommandsTests {
  private func model() throws -> (LauncherModel, LauncherUsage) {
    let usage = try LauncherUsage(db: Database(path: ":memory:"))
    return (LauncherModel(usage: usage, apps: []), usage)
  }

  private func app(_ title: String, chinese: String? = nil) -> LauncherItem {
    let pinyin = chinese.flatMap(AppCatalog.pinyin)
    return LauncherItem(
      kind: .app, target: "/Applications/\(title).app", title: chinese ?? title, subtitle: title,
      names: [chinese, title, pinyin?.full].compactMap { $0.map(LauncherMatch.fold) })
  }

  @Test func catalog() {
    #expect(SystemCommands.items.count == SystemCommand.allCases.count)
    #expect(Set(SystemCommands.items.map(\.title)).count == SystemCommand.allCases.count)
    #expect(SystemCommands.items.allSatisfy { $0.kind == .system && $0.subtitle == $0.target })
    for symbol in SystemCommand.allCases.map(\.symbol) + SystemCommands.Verb.allCases.map(\.symbol)
    {
      #expect(NSImage(systemSymbolName: symbol, accessibilityDescription: nil) != nil, "\(symbol)")
    }
    // 带对象的关键词不能被网页搜索占掉
    for verb in SystemCommands.Verb.allCases {
      #expect(WebSearch.reservedKeywords[verb.rawValue] != nil, "\(verb)")
    }
    #expect(SystemCommand.allCases.filter { $0.confirmation != nil } == [.emptytrash, .quitall])
  }

  @Test func matching() throws {
    let (model, _) = try model()
    func first(_ query: String) -> String? {
      model.query = query
      return model.results.first.map { $0.kind == .system ? $0.target : $0.title }
    }
    #expect(first("lock") == "lock")
    #expect(first("sleep") == "sleep")  // 关键词完全相同的排在 sleepdisplays 前面
    #expect(first("sleepd") == "sleepdisplays")
    #expect(first("锁屏") == "lock")
    #expect(first("suoding") == "lock")
    #expect(first("重启") == "restart")
    #expect(first("屏保") == "screensaver")
    #expect(first("qdfzl") == "emptytrash")
    // screen：屏幕保护程序（英文名开头）、锁定屏幕（英文名词首）都在；和「截图」同分时标题短的在前，用多了自己排上来
    model.query = "screen"
    #expect(model.results.contains { $0.target == "screensaver" })
    #expect(model.results.contains { $0.target == "lock" })
  }

  @Test func requestParsing() {
    typealias Request = SystemCommands.Request
    #expect(SystemCommands.request(for: "quit") == nil)  // 只输关键词：补全提示，不进模式
    #expect(SystemCommands.request(for: "quit ") == Request(verb: .quit, terms: []))
    #expect(SystemCommands.request(for: "Quit  saf") == Request(verb: .quit, terms: ["saf"]))
    #expect(SystemCommands.request(for: "quitall") == nil)  // 固定命令
    #expect(SystemCommands.request(for: "forcequit 微信") == Request(verb: .forcequit, terms: ["微信"]))
    #expect(SystemCommands.request(for: "eject ") == Request(verb: .eject, terms: []))
    #expect(SystemCommands.request(for: "hider x") == nil)
    let prompts = SystemCommands.promptItems(for: "quit")
    #expect(prompts.exact.map(\.completion) == ["quit "])
    #expect(SystemCommands.promptItems(for: "ej").partial.map(\.target) == ["system-eject"])
    // 中文叫法和全拼（2026-11-04）：只算打了一半，排在本地结果后面
    let partial = { SystemCommands.promptItems(for: $0).partial.map(\.target) }
    #expect(partial("端口") == ["system-port"])
    #expect(partial("duankou") == ["system-port"])
    #expect(partial("进程") == ["system-kill"])
    #expect(partial("强制") == ["system-forcequit"])
    #expect(partial("弹出") == ["system-eject"])
    #expect(partial("tuichu") == ["system-quit", "system-eject"])  // 退出、推出同音
    #expect(SystemCommands.promptItems(for: "端口").exact.isEmpty)
    #expect(partial("k").isEmpty && partial("口").isEmpty)
  }

  @Test func promptMatchRule() {
    let match = { LauncherMatch.promptMatch($0, keywords: ["port"], aliases: ["端口", "duankou"]) }
    #expect(match("port") == .exact && match(" PORT ") == .exact)
    #expect(match("po") == .partial && match("端") == .partial && match("duan") == .partial)
    #expect(match("p") == nil && match("ports") == nil && match("") == nil && match("口") == nil)
    #expect(FileSearch.promptItems(for: "文件").partial.map(\.target) == ["file-open"])
    #expect(FileSearch.promptItems(for: "查找").partial.map(\.target) == ["file-find"])
    #expect(LauncherModel.translatePrompts(for: "翻译").partial.first?.completion == "fy ")
    #expect(LauncherModel.translatePrompts(for: "fy").exact.first?.completion == "fy ")
    #expect(LauncherModel.clipItem("").subtitle.contains("cb 空格 关键词"))
  }

  @Test func targetFilters() {
    let lists = { SystemCommands.lists(bundleID: $0, policy: $1, isCurrent: $2, for: $3) }
    #expect(lists("com.apple.Safari", .regular, false, .quit))
    #expect(!lists("com.apple.finder", .regular, false, .quit))  // 访达没有「退出」
    #expect(!lists("com.apple.finder", .regular, false, .forcequit))
    #expect(lists("com.apple.finder", .regular, false, .hide))
    #expect(!lists("com.example.menubar", .accessory, false, .quit))  // 菜单栏 App 不列
    #expect(!lists("com.yy.kitty-tools.native", .regular, true, .hide))  // 不含本 App
    let ejectable = {
      SystemCommands.isEjectable(root: $0, browsable: $1, ejectable: $2, removable: $3, local: $4)
    }
    #expect(!ejectable(true, true, false, false, true))  // 启动宗卷
    #expect(!ejectable(false, true, false, false, true))  // 内置的另一个分区
    #expect(ejectable(false, true, true, true, true))  // 磁盘映像 / U 盘
    #expect(ejectable(false, true, false, false, false))  // 网络宗卷
    #expect(!ejectable(false, false, true, true, true))  // 访达里看不见的
  }

  @Test func runningAppRowsDoNotReadBundles() {
    // 名字来自 NSRunningApplication（已是中文名），副标题是包名；拼音、包名、首字母都能搜
    let notes = SystemCommands.appItem(name: "备忘录", path: "/System/Applications/Notes.app")
    #expect(notes.kind == .app && notes.title == "备忘录" && notes.subtitle == "Notes")
    for query in ["备忘", "beiwang", "notes", "bwl"] {
      #expect(LauncherMatch.score(query, item: notes) > 0, "\(query)")
    }
    let local = SystemCommands.appItem(name: "Demo", path: "/Users/me/Desktop/Demo.app")
    // 不在标准目录里：副标题是所在位置（体检 A25，以前写「应用程序」）
    #expect(local.subtitle == "/Users/me/Desktop" && local.names == ["demo"])
  }

  @Test func finderCanOnlyBeHidden() throws {
    let (model, _) = try model()
    let finder = LauncherItem(
      kind: .app, target: SystemCommands.finderPath, title: "访达", subtitle: "Finder",
      names: ["访达", "finder"])
    var performed: [SystemControl.Action] = []
    model.commandTargets = { _ in [finder] }
    model.perform = { performed.append($0) }
    model.query = "hide "
    let row = try #require(model.selectedItem)
    #expect(model.commandReturnAction(for: row) == nil)
    #expect(!model.actions.contains { $0.shortcut == "⌘↩" })
    model.execute(row)
    #expect(performed == [.hide(SystemCommands.finderPath)])
  }

  @Test func targetModeRunsOnceWithoutRecording() throws {
    let (model, usage) = try model()
    let safari = app("Safari")
    let notes = app("Notes", chinese: "备忘录")
    var listed: [SystemCommands.Verb] = []
    var performed: [SystemControl.Action] = []
    var hides = 0
    model.commandTargets = {
      listed.append($0)
      return [safari, notes]
    }
    model.perform = { performed.append($0) }
    model.hidePanel = { hides += 1 }
    model.query = "quit"
    #expect(model.results.first?.target == "system-quit")
    model.query = "quit "
    #expect(model.groupTitle == "正在运行的 App")
    #expect(model.results.map(\.title) == ["Safari", "备忘录"])
    model.query = "quit bei"
    #expect(model.results.map(\.title) == ["备忘录"])
    #expect(model.groupTitle == nil)
    #expect(listed == [.quit])  // 进模式时列一次，打字只过滤
    let target = try #require(model.selectedItem)
    #expect(String(localized: model.primaryAction(for: target).title) == "退出")
    #expect(model.commandReturnAction(for: target).map { String(localized: $0.title) } == "强制退出")
    // 危险色：退出不算，⌘↩ 的强制退出算（⌘K 里那一行跟着标成危险）
    #expect(!model.isDangerous(target, commandKey: false))
    #expect(model.isDangerous(target, commandKey: true))
    #expect(model.actions.map(\.isDestructive).prefix(2) == [false, true])
    #expect(model.copyTitle(for: target).map { String(localized: $0) } == "复制路径")
    model.execute(target)
    #expect(performed == [.quit(notes.target)] && hides == 1)
    #expect(usage.entries.isEmpty)  // 退出过的 App 不在普通搜索里加分
    model.query = "hide "
    model.execute(try #require(model.results.first))
    #expect(performed.last == .hide(safari.target) && listed == [.quit, .hide])
    // 同一个 App 开着两份：各一行，动的是选中的那一份（对标排查 scripts-A10）
    let copies = [41, 42].map {
      SystemCommands.appItem(name: "备忘录", path: "/A/Notes.app", pid: $0)
    }
    #expect(copies[0].id != copies[1].id && copies[1].subtitle == "PID 42")
    model.commandRequest = SystemCommands.request(for: "quit ")
    model.runTarget(copies[1], .quit)
    #expect(performed.last == .quit("/A/Notes.app", pid: 42))
    model.query = "eject "
    #expect(model.groupTitle == "可推出的磁盘" && listed.last == .eject)
  }

  @Test func irreversibleCommandsNeedSecondPress() throws {
    let (model, usage) = try model()
    var performed: [SystemControl.Action] = []
    var hides = 0
    model.perform = { performed.append($0) }
    model.hidePanel = { hides += 1 }
    model.query = "emptytrash"
    let trash = try #require(model.results.first)
    #expect(trash.target == "emptytrash")
    // 没上膛：「运行」不是危险色；上了膛等着再按一次：↩（底栏主动作、⌘K 第一行）换危险色，⌘↩ 不相干
    #expect(
      !model.isDangerous(trash, commandKey: false) && model.actions.first?.isDestructive == false)
    model.execute(trash)
    #expect(performed.isEmpty && hides == 0 && model.isArmed(trash))
    #expect(model.alternateSubtitle(for: trash) == "再按 ↩ 清倒废纸篓，不能撤销")
    #expect(String(localized: model.primaryAction(for: trash).title) == "确认清倒废纸篓")
    #expect(
      model.isDangerous(trash, commandKey: false) && !model.isDangerous(trash, commandKey: true))
    #expect(model.actions.first?.isDestructive == true)
    // Esc 先撤掉上膛，搜索词还在
    #expect(model.handleCommand(#selector(NSResponder.cancelOperation(_:))))
    #expect(model.query == "emptytrash" && !model.isArmed(trash))
    #expect(!model.isDangerous(trash, commandKey: false))
    model.execute(trash)
    model.execute(trash)
    #expect(performed == [.command(.emptytrash)] && hides == 1)
    #expect(!usage.entries.isEmpty)
    // 不用确认的直接执行；用过的进「常用」
    model.query = "lock"
    model.execute(try #require(model.results.first))
    #expect(performed.last == .command(.lock) && hides == 2)
    model.query = ""
    #expect(model.results.contains { $0.kind == .system && $0.target == "lock" })
    // forcequit 的 ↩：打字撤掉上膛，要重新按两下
    let safari = app("Safari")
    model.commandTargets = { _ in [safari] }
    model.query = "forcequit "
    model.execute(try #require(model.results.first))
    #expect(performed.count == 2)
    #expect(model.alternateSubtitle(for: safari) == SystemCommands.forceQuitConfirmation(key: "↩"))
    model.query = "forcequit s"
    // forcequit 里 ↩ 就是强制退出：没上膛也是危险色
    #expect(model.isDangerous(try #require(model.results.first), commandKey: false))
    model.execute(try #require(model.results.first))
    #expect(performed.count == 2)
    model.execute(try #require(model.results.first))
    #expect(performed.last == .forceQuit(safari.target))
    // quit 里的 ⌘↩（⌘K 菜单第二行同一段代码）：也要再按一次
    model.query = "quit "
    model.selection = 0
    let force = try #require(model.actions.first { $0.shortcut == "⌘↩" })
    #expect(force.title == "强制退出" && force.isDestructive)
    force.run()
    #expect(performed.count == 3)
    #expect(model.actions.first { $0.shortcut == "⌘↩" }?.title == "确认强制退出")
    try #require(model.actions.first { $0.shortcut == "⌘↩" }).run()
    #expect(performed.last == .forceQuit(safari.target) && performed.count == 4)
  }

  // MARK: 产品体检 B3 中文叫法接空格

  /// 带汉字的叫法后面接空格换成关键词；全拼、不接空格的、关掉的、别名改过 / 清空的不换
  @Test func spokenKeywords() {
    let none = LauncherCommands.Settings()
    let spoken = { LauncherCommands.spoken($0, settings: none) }
    #expect(spoken("退出 微信") == "quit 微信")
    #expect(spoken("退出 ") == "quit ")
    #expect(spoken("强制退出 微信") == "forcequit 微信")
    #expect(spoken("隐藏应用 访达") == "hide 访达")
    #expect(spoken("弹出 U盘") == "eject U盘")
    #expect(spoken("进程 node") == "kill node")
    #expect(spoken("端口 3000") == "port 3000")
    #expect(spoken("文件 报告") == "open 报告")
    #expect(spoken("查找文件 报告 2025") == "find 报告 2025")
    #expect(spoken("在访达中显示　报告") == "find　报告")  // 全角空格也算
    for query in ["退出", "退出微信", "tuichu 微信", "wenjian 报告", "quit 微信", "打开 报告", " 文件 报告"] {
      #expect(spoken(query) == nil, "\(query)")
    }
    #expect(LauncherCommands.spoken("退出 微信", settings: .init(off: ["builtin:quit"])) == nil)
    #expect(
      LauncherCommands.spoken("退出 微信", settings: .init(aliases: ["builtin:quit": "q"])) == nil)
    #expect(LauncherCommands.spoken("文件 报告", settings: .init(aliases: ["builtin:open": ""])) == nil)
    // 改的是别的命令：不影响这一条
    #expect(
      LauncherCommands.spoken("进程 x", settings: .init(aliases: ["builtin:quit": "q"])) == "kill x")
  }

  /// 进模式同英文关键词；整句对得上 App、内置动作的让给它们；用户把别的命令的别名改成这个词时听用户的
  @Test func spokenKeywordsYieldToApps() throws {
    let scanner = app("PortScan", chinese: "端口扫描器")
    let model = LauncherModel(
      usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [scanner])
    let wechat = app("WeChat", chinese: "微信")
    var performed: [SystemControl.Action] = []
    model.commandTargets = { $0 == .eject ? [] : [wechat] }
    model.perform = { performed.append($0) }
    model.query = "退出 "
    #expect(model.commandRequest?.verb == .quit && model.results == [wechat])
    model.query = "退出 微"
    #expect(model.commandRequest == .init(verb: .quit, terms: ["微"]))
    model.execute(try #require(model.selectedItem))
    #expect(performed == [.quit(wechat.target)])
    model.query = "推出 "
    #expect(model.commandRequest?.verb == .eject)
    // App 优先：「端口 扫描」是那个 App，不是 port；「退出 kitty」是退出 Kitty Tools 那一行
    model.query = "端口 扫描"
    #expect(model.commandRequest == nil && model.results.first?.id == scanner.id)
    model.query = "端口 3000"
    #expect(model.commandRequest == .init(verb: .port, terms: ["3000"]))
    model.query = "退出 kitty"
    #expect(model.commandRequest == nil && model.results.first?.target == MenuExtra.quit.rawValue)
    model.query = "文件 季度"
    #expect(model.fileRequest == .init(mode: .open, terms: ["季度"]))
    // 用户把 hide 的别名改成「退出」：「退出 微信」是隐藏
    model.commandSettings = { .init(aliases: ["builtin:hide": "退出"]) }
    model.query = "退出 微信"
    #expect(model.commandRequest?.verb == .hide)
    // 关掉 quit：中文叫法也不认
    model.commandSettings = { .init(off: ["builtin:quit"]) }
    model.query = "退出 微信"
    #expect(model.commandRequest == nil)
  }

  // MARK: 产品体检 C1 App 那一行的退出 / 隐藏 / 强制退出

  /// 在运行的 App：⌘K 里有退出、隐藏、强制退出（危险色）；退出、隐藏直接做、收起；强制退出先上膛，↩ 才放行。
  /// 没在运行的不出；带对象模式里不另加（那里的 ↩ / ⌘↩ 就是这几样）
  @Test func runningAppActions() throws {
    let wechat = app("WeChat", chinese: "微信")
    let model = LauncherModel(
      usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [wechat])
    var performed: [SystemControl.Action] = []
    var hides = 0
    // runningApp 是 @MainActor 的闭包（算 Sendable）：换一个新的，不改它抓着的变量
    func running(_ verbs: [SystemCommands.Verb]?) {
      model.runningApp = { path in verbs.map { (path: "/real" + path, verbs: $0) } }
    }
    running([.quit, .hide, .forcequit])
    model.perform = { performed.append($0) }
    model.hidePanel = { hides += 1 }
    model.query = "weixin"
    let row = try #require(model.selectedItem)
    let control = { (title: String) in model.actions(for: row).first { $0.title == title } }
    #expect(control("退出")?.isDestructive == false && control("隐藏")?.isDestructive == false)
    #expect(control("强制退出")?.isDestructive == true)
    model.run(try #require(control("退出")))
    #expect(performed == [.quit("/real" + wechat.target)] && hides == 1)
    model.query = "weixin"
    model.run(try #require(control("隐藏")))
    #expect(performed.last == .hide("/real" + wechat.target) && hides == 2)
    model.query = "weixin"
    model.run(try #require(control("强制退出")))
    #expect(performed.count == 2 && hides == 2 && model.isArmed(row))
    #expect(model.alternateSubtitle(for: row) == "再按 ↩ 强制退出，没存的内容会丢失")
    #expect(String(localized: model.primaryAction(for: row).title) == "确认强制退出")
    #expect(model.isDangerous(row, commandKey: false))
    model.execute(row)
    #expect(performed.last == .forceQuit("/real" + wechat.target) && hides == 3)
    // 访达这类只能隐藏的只给隐藏；没在运行的什么都不加，↩ 照旧打开
    model.query = "weixin"
    running([.hide])
    #expect(control("隐藏") != nil && control("退出") == nil && control("强制退出") == nil)
    running(nil)
    #expect(["退出", "隐藏", "强制退出"].allSatisfy { control($0) == nil })
    running([.quit, .hide, .forcequit])
    model.commandTargets = { _ in [wechat] }
    model.query = "quit "
    let target = try #require(model.selectedItem)
    #expect(!model.actions(for: target).contains { $0.title == "隐藏" })
  }
}
