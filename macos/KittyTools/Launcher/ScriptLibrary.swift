// 脚本命令从哪来（2026-11-07 拍板 A1 D1 D2，PLAN §10「脚本命令」）：数据目录里的默认文件夹 scripts，加上自己添加的文件夹
// （Prefs.scriptFolders，这台电脑自己的路径，不注册默认值、不导出；只读，不往里写，不扫子文件夹），最后是随 App 带的
// 自带脚本（Resources/scripts/script-*.sh，打进包里是平铺的；只读、跟着 App 更新，「命令」表里能关、能复制一份出来改）。
// 自己的排在自带的前面：同一个关键词时用自己的。
// 每次呼出启动器在主线程外重读一遍（几个小文件的开头，几毫秒；另加的文件夹可能在网络盘、同步盘上，碰它的都不在主线程，
// mac-native §3），读完换上、通知启动器按新的重搜；读的时候再要不重复起。读不成的记下原因（设置页列出来）。
// 不经过启动器就跑脚本的（手势、鼠标键、命令快捷键、主界面格子）：App 重新打开以后这里是空的，都由 LauncherModel.runHotKey
// 等 refresh(within:until:) 读到那条再跑（2026-12-25 用户：每次更新后脚本命令失效，点开插件页才好）。
// 几个文件夹各读各的，读完一个换上一个：断了的网络盘上那个一直不回来，别的照样更新（对标排查 scripts-A7），它那几条留着上一次的。
// ponytail: 每次呼出都整个重读，不比修改时间；脚本多到几百个、或文件夹在很慢的网络盘上时，改成按文件夹修改时间 + 文件修改时间认。

import AppKit
import UniformTypeIdentifiers

@Observable final class ScriptLibrary {
  nonisolated struct Problem: Hashable, Sendable {
    let path: String
    let problem: ScriptCommand.Problem
  }

  nonisolated struct Scan: Sendable {
    var scripts: [ScriptCommand] = []
    var problems: [Problem] = []
    /// 各文件（上面两样的 path）解开链接之后在哪：几个文件夹合起来时按它去重
    var targets: [String: String] = [:]
  }

  private(set) var scripts: [ScriptCommand] = []
  /// 写了 @kitty.finder 的：列在访达右键里，不进启动器、命令表、手势这些（FinderMenu/FinderScripts）
  private(set) var finderScripts: [ScriptCommand] = []
  private(set) var problems: [Problem] = []
  /// 读过一遍了（设置页在第一遍读完之前不说「没有脚本」）
  private(set) var isLoaded = false
  /// 另外添加的文件夹也都读过了：有一个卡着（断开的网络盘）就一直不是，给脚本设的快捷键先都注册着
  @ObservationIgnored private(set) var isComplete = false
  /// 换上新读的之后（启动器开着时重搜）；几个文件夹第一遍都读完时总要叫一次：没读过时先注册着的脚本快捷键要按真有的收一遍
  @ObservationIgnored var onChange: () -> Void = {}
  /// 要读哪几个（最近一次 refresh 给的）；下面几样的键是文件夹，nil = 自带的
  @ObservationIgnored private var folders: [URL] = []
  @ObservationIgnored private var bundled: [URL] = []
  /// 各自上一次读到的
  @ObservationIgnored private var scans: [URL?: Scan] = [:]
  /// 正在读的
  @ObservationIgnored private var reads: [URL?: Task<Void, Never>] = [:]
  /// 读的时候又要读的（刚添加了文件夹、导入、确认过）：这一遍读完再读一遍
  @ObservationIgnored private var again: Set<URL?> = []
  /// 读一份（单测换成一个不回来的）
  @ObservationIgnored var read: ([URL], [URL]) async -> Scan = {
    await ScriptLibrary.scan($0, bundled: $1)
  }

  init() {}

  /// 截图自检：固定的脚本和问题，不读文件夹
  init(scripts: [ScriptCommand], problems: [Problem] = []) {
    self.scripts = scripts.filter { $0.finder == nil }
    finderScripts = scripts.filter { $0.finder != nil }
    self.problems = problems
    isLoaded = true
    isComplete = true
  }

  /// 默认文件夹：数据目录里的 scripts（不弹文件夹授权框；设置页给「在访达中打开」）
  nonisolated static var defaultFolder: URL {
    AppDelegate.supportDirectory.appending(path: "scripts", directoryHint: .isDirectory)
  }

  /// 自己添加的文件夹（换行分隔的路径）
  static var addedFolders: [URL] {
    (UserDefaults.standard.string(forKey: Prefs.scriptFolders) ?? "")
      .split(whereSeparator: \.isNewline).map {
        URL(filePath: String($0), directoryHint: .isDirectory)
      }
  }

  static var folders: [URL] { [defaultFolder] + addedFolders }

  /// 自带脚本的文件名前缀（打进包里和别的资源平铺在一起）
  nonisolated static let bundledPrefix = "script-"

  /// 包里的自带脚本：资源目录里 script- 开头、.sh 结尾的（App 跑着时不会变，列一次）
  nonisolated static let bundledFiles: [URL] = {
    guard let resources = Bundle.main.resourceURL,
      let names = try? FileManager.default.contentsOfDirectory(atPath: resources.path)
    else { return [] }
    return names.filter { $0.hasPrefix(bundledPrefix) && $0.hasSuffix(".sh") }.sorted()
      .map { resources.appending(path: $0) }
  }()

  /// 重读（在主线程外）；哪个文件夹正在读，它就不重复起
  func refresh(folders: [URL] = ScriptLibrary.folders, bundled: [URL] = ScriptLibrary.bundledFiles)
  {
    self.folders = folders
    self.bundled = bundled
    for folder in folders { load(folder) }
    load(nil)
  }

  private func load(_ folder: URL?) {
    guard reads[folder] == nil else {
      again.insert(folder)
      return
    }
    let bundled = folder == nil ? bundled : []
    reads[folder] = Task {
      let scan = await read(folder.map { [$0] } ?? [], bundled)
      reads[folder] = nil
      scans[folder] = scan
      publish()
      if again.remove(folder) != nil { load(folder) }
    }
  }

  /// 把现有的几份合起来换上：默认文件夹、自己添加的按顺序、自带的（自己的排在自带的前面）
  private func publish() {
    let order: [URL?] = folders + [nil]
    let scan = Self.merged(order.compactMap { scans[$0] })
    let own = scan.scripts.filter { $0.finder == nil }
    let finder = scan.scripts.filter { $0.finder != nil }
    let changed = own != scripts || finder != finderScripts || scan.problems != problems
    scripts = own
    finderScripts = finder
    problems = scan.problems
    // 默认文件夹和自带的都读过才算：另外添加的可能一直不回来
    if [folders.first, nil].allSatisfy({ scans[$0] != nil }) { isLoaded = true }
    let wasComplete = isComplete
    isComplete = order.allSatisfy { scans[$0] != nil }
    if changed || isComplete != wasComplete { onChange() }
  }

  /// 还没读过、也没在读才读
  func loadIfNeeded() {
    if !isLoaded, reads.isEmpty { refresh() }
  }

  /// 重读（正在读的那几个文件夹就等那一遍）、等读完，最多等 limit；要的已经读到了（isReady）就不等别的文件夹。
  /// false = 到点还有没读完的（在断开的网络盘上），那一遍接着读。按醒着的时间算（.suspending）：等的时候合了盖，
  /// 醒来不该马上当成没反应
  func refresh(within limit: Duration, until isReady: @escaping () -> Bool) async -> Bool {
    folders = Self.folders
    bundled = Self.bundledFiles
    let all: [URL?] = folders + [nil]
    for folder in all where reads[folder] == nil { load(folder) }
    let isDone = { all.allSatisfy { self.reads[$0] == nil } }
    let timer = Task { try await Task.sleep(for: limit, clock: .suspending) }
    for folder in all {
      Task {
        while let read = reads[folder] { await read.value }
        if isDone() || isReady() { timer.cancel() }
      }
    }
    try? await timer.value
    // 看读完了没有，不看计时器是不是到点的：主线程忙时两个会一起到
    return isDone()
  }

  /// 几份合成一份：同一个文件（添加了两次、符号链接）只留靠前的那条
  private static func merged(_ scans: [Scan]) -> Scan {
    var result = Scan()
    var seen = Set<String>()
    for scan in scans {
      let isNew = { (path: String) in seen.insert(scan.targets[path] ?? path).inserted }
      result.scripts += scan.scripts.filter { isNew($0.path) }
      result.problems += scan.problems.filter { isNew($0.path) }
    }
    return result
  }

  /// 等都读完（单测）
  func loading() async { while let read = reads.values.first { await read.value } }

  /// 读几个文件夹：每个文件只读开头（ScriptCommand.headerBytes），不进子文件夹；同一个文件出现两次（添加了默认文件夹
  /// 自己、符号链接）只算一次。按文件名排
  @concurrent static func scan(_ folders: [URL], bundled: [URL] = []) async -> Scan {
    var scan = Scan()
    var seen = Set<String>()
    let manager = FileManager.default
    for folder in folders {
      guard
        let files = try? manager.contentsOfDirectory(
          at: folder, includingPropertiesForKeys: [.isRegularFileKey],
          options: [.skipsHiddenFiles, .skipsSubdirectoryDescendants])
      else { continue }
      for file in files.sorted(by: { $0.lastPathComponent < $1.lastPathComponent }) {
        // 符号链接看它指向的（别的工具装脚本常用链接）
        let target = file.resolvingSymlinksInPath()
        guard (try? target.resourceValues(forKeys: [.isRegularFileKey]))?.isRegularFile == true
        else { continue }
        let path = target.path
        guard seen.insert(path).inserted else { continue }
        scan.targets[file.path] = path
        guard let head = readHead(file) else {
          scan.problems.append(Problem(path: file.path, problem: .unreadable))
          continue
        }
        switch ScriptCommand.parse(head, path: file.path) {
        case .success(var script):
          script.isDownloaded = ScriptRunner.isDownloaded(file)
          if script.isDownloaded { script.dropUntrustedIcons() }
          scan.scripts.append(script)
        case .failure(let problem): scan.problems.append(Problem(path: file.path, problem: problem))
        case nil: break
        }
      }
    }
    // 自带的：随 App 签过名，不看下载标记
    for file in bundled {
      guard let head = readHead(file),
        case .success(var script)? = ScriptCommand.parse(head, path: file.path)
      else { continue }
      script.isBundled = true
      scan.scripts.append(script)
    }
    return scan
  }

  private nonisolated static func readHead(_ file: URL) -> String? {
    guard let handle = try? FileHandle(forReadingFrom: file) else { return nil }
    defer { try? handle.close() }
    guard let data = try? handle.read(upToCount: ScriptCommand.headerBytes) else { return nil }
    return String(decoding: data, as: UTF8.self)
  }
}

// MARK: 设置页用的：文件夹、新建、导入（拍板 A1 A2）

extension ScriptLibrary {
  /// 默认文件夹（不在就建）：设置页「在访达中打开」「新建脚本」「导入」都往这里放
  @discardableResult static func ensureDefaultFolder() -> URL {
    try? FileManager.default.createDirectory(at: defaultFolder, withIntermediateDirectories: true)
    return defaultFolder
  }

  /// 加一个文件夹（已经有的不重复）
  static func addFolder(_ url: URL) {
    let path = url.path(percentEncoded: false)
    var paths = addedFolders.map { $0.path(percentEncoded: false) }
    guard !paths.contains(path), path != defaultFolder.path(percentEncoded: false) else { return }
    paths.append(path)
    UserDefaults.standard.set(paths.joined(separator: "\n"), forKey: Prefs.scriptFolders)
  }

  static func removeFolder(_ url: URL) {
    let paths = addedFolders.map { $0.path(percentEncoded: false) }
      .filter { $0 != url.path(percentEncoded: false) }
    UserDefaults.standard.set(paths.joined(separator: "\n"), forKey: Prefs.scriptFolders)
  }

  /// 文件夹里一个还没用过的名字：「新脚本.sh」「新脚本 2.sh」…
  nonisolated static func freeURL(in folder: URL, name: String) -> URL {
    let base = (name as NSString).deletingPathExtension
    let ext = (name as NSString).pathExtension
    var url = folder.appending(path: name)
    var index = 2
    while FileManager.default.fileExists(atPath: url.path(percentEncoded: false)) {
      url = folder.appending(path: ext.isEmpty ? "\(base) \(index)" : "\(base) \(index).\(ext)")
      index += 1
    }
    return url
  }

  /// 新建脚本表单里「用什么写」（第三轮 D2）：#! 那一行、注释符号、扩展名
  nonisolated enum Language: String, CaseIterable, Sendable {
    case zsh, javascript, applescript, python

    var title: String {
      switch self {
      case .zsh: "zsh"
      case .javascript: "JavaScript"
      case .applescript: "AppleScript"
      case .python: "Python"
      }
    }

    var shebang: String {
      switch self {
      case .zsh: "#!/bin/zsh"
      case .javascript: "#!/usr/bin/osascript -l JavaScript"
      case .applescript: "#!/usr/bin/osascript"
      case .python: "#!/usr/bin/env python3"
      }
    }

    var comment: String {
      switch self {
      case .zsh, .python: "#"
      case .javascript: "//"
      case .applescript: "--"
      }
    }

    var fileExtension: String {
      switch self {
      case .zsh: "sh"
      case .javascript: "js"
      case .applescript: "applescript"
      case .python: "py"
      }
    }
  }

  /// 新建脚本表单生成的文件（第三轮 D2）：#!、开头几行元数据、几行写法提示，和一段按选的语言、结果方式能直接跑的示例。
  /// english：提示和示例写英文（新建那一刻界面的语言；写进文件就是用户自己的，以后不跟着换）。纯函数，配单测
  nonisolated static func template(
    title: String, keyword: String?, mode: ScriptCommand.Mode, language: Language,
    finder: Bool = false, english: Bool = InterfaceLanguage.isEnglish
  ) -> String {
    let c = language.comment
    if finder {
      let hints =
        english
        ? [
          "\(c) @kitty.description What this script does",
          c,
          "\(c) It’s listed when you right-click in Finder. After @kitty.finder you can say when: files, folders, blank (empty space), or extensions like png jpg",
          "\(c) What you selected comes in as arguments, one path each; it runs in the folder they’re in",
          "\(c) To confirm before running, add “\(c) @kitty.confirm Really run it?”",
        ]
        : [
          "\(c) @kitty.description 这一行写它是做什么的",
          c,
          "\(c) 在访达里右键时列出来；@kitty.finder 后面能写什么时候出：files 选中文件、folders 选中文件夹、blank 空白处，或者扩展名，如 png jpg",
          "\(c) 选中的东西是参数，一个一个路径；在它们所在的文件夹里跑",
          "\(c) 要先确认再跑就加一行「\(c) @kitty.confirm 真的要跑吗？」",
        ]
      return
        ([
          language.shebang, "\(c) @kitty.title \(title)", "\(c) @kitty.finder",
          "\(c) @kitty.mode \(mode.rawValue)",
        ] + hints + ["", finderSample(mode, language, english: english), ""]).joined(
          separator: "\n")
    }
    var lines = [language.shebang, "\(c) @kitty.title \(title)"]
    if let keyword { lines.append("\(c) @kitty.keyword \(keyword)") }
    if english {
      lines += [
        "\(c) @kitty.mode \(mode.rawValue)",
        "\(c) @kitty.description What this script does",
        c,
        "\(c) To take an argument, add a line “\(c) @kitty.argument1 City”; type “keyword London” in the Launcher and “London” is the first argument",
        mode == .list
          ? "\(c) If the results don’t depend on what you type, add “\(c) @kitty.filter”: it runs once and the Launcher filters what you type"
          : "\(c) To confirm before running, add “\(c) @kitty.confirm Press ↩ again to run”",
        "\(c) For other fields, see Settings › Launcher › Script Commands › “How to Write Scripts”",
      ]
      if language == .python {
        lines.append("\(c) Needs python3 (run python3 --version in Terminal to check)")
      }
      if mode == .list {
        lines.append(
          "\(c) One result per line: a title, a Tab, a note; ↩ pastes the selected title")
      }
    } else {
      lines += [
        "\(c) @kitty.mode \(mode.rawValue)",
        "\(c) @kitty.description 这一行写它是做什么的",
        c,
        "\(c) 要参数就加一行「\(c) @kitty.argument1 城市」，在启动器里输「关键词 空格 北京」，「北京」是第一个参数",
        // 列表打字时就跑，确认不了（写了 confirm 的列表读不成；第 3 批评审）
        mode == .list
          ? "\(c) 结果不随输入变的，加一行「\(c) @kitty.filter」：只跑一次，打的字由启动器过滤"
          : "\(c) 要先确认再跑就加一行「\(c) @kitty.confirm 再按 ↩ 运行」",
        "\(c) 别的字段看 设置 › 启动器 › 脚本命令「怎么写脚本」",
      ]
      if language == .python { lines.append("\(c) 要先装好 python3（终端里输 python3 --version 看看）") }
      if mode == .list { lines.append("\(c) 每行一条结果：标题、一个 Tab、说明；↩ 粘贴选中那条的标题") }
    }
    return (lines + ["", sample(mode, language, english: english), ""]).joined(separator: "\n")
  }

  /// 右键脚本能直接跑的示例：说选中了几项
  nonisolated static func finderSample(
    _ mode: ScriptCommand.Mode, _ language: Language, english: Bool = false
  ) -> String {
    if mode == .none { return sample(mode, language, english: english) }
    let label = english ? "Items selected: " : "选中的项数："
    return switch language {
    case .zsh:
      "for file in \"$@\"; do\n  print -r -- \"$file\"\ndone\nprint -r -- \"\(label)$#\""
    case .javascript: "function run(argv) {\n  return `\(label)${argv.length}`\n}"
    case .applescript: "on run argv\n  return \"\(label)\" & (count of argv)\nend run"
    case .python: "import sys\n\nprint(f\"\(label){len(sys.argv) - 1}\")"
    }
  }

  /// 能直接跑的示例：岛上 / 粘贴 / 复制 / 全文打一句话，列表列两条，不显示的放一声提示音
  nonisolated static func sample(
    _ mode: ScriptCommand.Mode, _ language: Language, english: Bool = false
  ) -> String {
    // 列表的四个词中间不能有空格（zsh 的 printf 按空格切）
    let (hello, comma, first, one, second, two) =
      english
      ? ("Hello", ", ", "First", "Note-1", "Second", "Note-2")
      : ("你好", "，", "第一条", "说明一", "第二条", "说明二")
    return switch (language, mode) {
    case (.zsh, .list): "printf '%s\\t%s\\n' \(first) \(one) \(second) \(two)"
    case (.zsh, .full): "print -r -- \"\(hello)\(comma)$(id -un)\"\nsw_vers"
    case (.zsh, .none): "afplay /System/Library/Sounds/Glass.aiff"
    case (.zsh, _): "print -r -- \"\(hello)\(comma)$(id -un)\""
    case (.javascript, .list):
      "function run(argv) {\n  return [\"\(first)\\t\(one)\", \"\(second)\\t\(two)\"].join(\"\\n\")\n}"
    case (.javascript, .none):
      "function run(argv) {\n  const app = Application.currentApplication()\n  app.includeStandardAdditions = true\n  app.beep()\n}"
    case (.javascript, _): "function run(argv) {\n  return \"\(hello)\"\n}"
    case (.applescript, .list):
      "on run argv\n  return \"\(first)\" & tab & \"\(one)\" & linefeed & \"\(second)\" & tab & \"\(two)\"\nend run"
    case (.applescript, .none): "on run argv\n  beep\nend run"
    case (.applescript, _): "on run argv\n  return \"\(hello)\"\nend run"
    case (.python, .list): "print(\"\(first)\\t\(one)\")\nprint(\"\(second)\\t\(two)\")"
    case (.python, .none):
      "import subprocess\n\nsubprocess.run([\"afplay\", \"/System/Library/Sounds/Glass.aiff\"])"
    case (.python, _):
      "import getpass\n\nprint(f\"\(hello)\(comma){getpass.getuser()}\")"
    }
  }

  /// 新建脚本的文件名：关键词（只留字母、数字、短横线、下划线），没写关键词用名字（去掉 / 和开头的点）；扩展名按语言
  nonisolated static func newFileName(title: String, keyword: String?, language: Language)
    -> String
  {
    let safe = (keyword ?? "").filter {
      $0.isASCII && ($0.isLetter || $0.isNumber || $0 == "-" || $0 == "_")
    }
    var name = safe.isEmpty ? title.replacing("/", with: "-") : safe
    while name.hasPrefix(".") { name.removeFirst() }
    return (name.isEmpty ? untitled : name) + "." + language.fileExtension
  }

  /// 起不出名字时的文件名（起名那一刻界面的语言：新文件就是用户自己的）
  nonisolated static var untitled: String {
    InterfaceLanguage.isEnglish ? "New Script" : "新脚本"
  }

  /// 例子：查天气（带一个参数，岛上显示一行；说明页、没有自己的脚本时那一行「用例子新建」）。按界面语言给一份（英文的关键词是
  /// weather、天气用英文）：建出来的文件就是用户自己的，以后不跟着换语言；说明页、设置里那句「输「tq 空格 北京」试试」跟着同一个语言
  nonisolated static var example: String {
    InterfaceLanguage.isEnglish ? englishExample : chineseExample
  }

  nonisolated static let chineseExample = """
    #!/bin/zsh
    # @kitty.title 查天气
    # @kitty.keyword tq
    # @kitty.icon ⛅
    # @kitty.argument1 城市
    # @kitty.description 输入「tq 空格 城市」，提示里显示天气

    city="$1"
    curl -sS --max-time 10 "https://wttr.in/${city// /+}?format=3&lang=zh" || {
      print -u2 "没查到：检查一下网络"
      exit 1
    }
    """

  nonisolated static let englishExample = """
    #!/bin/zsh
    # @kitty.title Weather
    # @kitty.keyword weather
    # @kitty.icon ⛅
    # @kitty.argument1 City
    # @kitty.description Type “weather <city>” to see the weather in a notice

    city="$1"
    curl -sS --max-time 10 "https://wttr.in/${city// /+}?format=3" || {
      print -u2 "Couldn’t get the weather: check your network"
      exit 1
    }
    """

  /// 例子存成的文件名
  nonisolated static var exampleFileName: String {
    InterfaceLanguage.isEnglish ? "weather.sh" : "查天气.sh"
  }

  /// 新建查天气的例子：存成「查天气.sh」（重名加数字）、用编辑器打开、重读，岛上说怎么试
  func newExample(island: Island?) {
    let url = Self.freeURL(in: Self.ensureDefaultFolder(), name: Self.exampleFileName)
    guard (try? Self.example.write(to: url, atomically: true, encoding: .utf8)) != nil else {
      island?.show("没建成「\(Self.exampleFileName)」", detail: "脚本文件夹写不进去", tone: .error)
      return
    }
    Self.edit(url.path(percentEncoded: false))
    refresh()
    island?.show(
      "已新建「\(url.lastPathComponent)」", detail: "在启动器里输「tq 空格 北京」试试", actions: [.reveal(url)])
  }

  /// 读完了、一个自己的脚本都没有（自带的不算）：设置里出「还没有自己的脚本」那一行
  var hasNoOwnScripts: Bool {
    isLoaded && finderScripts.isEmpty && !scripts.contains { !$0.isBundled }
  }

  /// 新建一个脚本（表单填的），存进默认文件夹（重名加数字）、用编辑器打开；返回它的位置
  static func newScript(
    title: String, keyword: String?, mode: ScriptCommand.Mode, language: Language,
    finder: Bool = false
  ) -> URL? {
    let name = newFileName(title: title, keyword: keyword, language: language)
    let url = freeURL(in: ensureDefaultFolder(), name: name)
    let text = template(
      title: title, keyword: keyword, mode: mode, language: language, finder: finder)
    guard (try? text.write(to: url, atomically: true, encoding: .utf8)) != nil else { return nil }
    edit(url.path(percentEncoded: false))
    return url
  }

  /// 剪贴板里的一段文字是不是一个脚本（AI 给回来的）：去掉两头空白和 Markdown 代码块的 ``` 围栏，第一行是 #! 才算。
  /// 纯函数，配单测
  nonisolated static func scriptText(fromClipboard text: String) -> String? {
    var lines = text.trimmingCharacters(in: .whitespacesAndNewlines)
      .split(omittingEmptySubsequences: false, whereSeparator: \.isNewline).map(String.init)
    if lines.first?.hasPrefix("```") == true { lines.removeFirst() }
    if lines.last?.hasPrefix("```") == true { lines.removeLast() }
    let script = lines.joined(separator: "\n").trimmingCharacters(in: .whitespacesAndNewlines)
    return script.hasPrefix("#!") ? script + "\n" : nil
  }

  /// 从剪贴板新建时起的文件名：关键词.sh，没写关键词用「新脚本.sh」（只留字母、数字、短横线、下划线）
  nonisolated static func suggestedName(for text: String) -> String {
    var keyword = ""
    if case .success(let script)? = ScriptCommand.parse(text, path: "/x.sh") {
      keyword = script.keyword ?? ""
    }
    let safe = keyword.filter {
      $0.isASCII && ($0.isLetter || $0.isNumber || $0 == "-" || $0 == "_")
    }
    return (safe.isEmpty ? untitled : safe) + ".sh"
  }

  /// 存一段看过的脚本（导入、从剪贴板新建）：默认文件夹里起一个没用过的名字。自己写出来的文件不带下载标记
  static func save(_ data: Data, name: String) -> URL? {
    let url = freeURL(in: ensureDefaultFolder(), name: name)
    return (try? data.write(to: url, options: .atomic)) == nil ? nil : url
  }

  /// 自带的复制一份到默认文件夹（去掉 script- 前缀），用编辑器打开；返回复制出来的位置。开头的两种语言只留复制那一刻
  /// 界面的那一种（localizedCopy：复制出来的是用户自己的，看到的名字就是改的那一行）
  static func copyBundled(_ script: ScriptCommand) -> URL? {
    let name = String(script.fileName.dropFirst(bundledPrefix.count))
    let url = freeURL(in: ensureDefaultFolder(), name: name.isEmpty ? script.fileName : name)
    guard let data = FileManager.default.contents(atPath: script.path),
      let text = String(data: data, encoding: .utf8),
      (try? localizedCopy(text).write(to: url, atomically: true, encoding: .utf8)) != nil
    else { return nil }
    // 从下载的 DMG 装的 App，包里的文件可能带着隔离标记；复制出来的是自己的，不用再看一眼
    var copy = url
    var values = URLResourceValues()
    values.quarantineProperties = nil
    try? copy.setResourceValues(values)
    edit(url.path(percentEncoded: false))
    return url
  }

  /// 自带脚本复制出去的那份：开头的 @kitty.<字段>.en 去掉；英文界面里先把它的值换到 @kitty.<字段> 那一行上。
  /// 正文（按 KITTY_LANGUAGE 挑输出的话）不动。纯函数，配单测
  nonisolated static func localizedCopy(_ text: String, english: Bool = InterfaceLanguage.isEnglish)
    -> String
  {
    let lines = text.split(omittingEmptySubsequences: false, whereSeparator: \.isNewline)
    let localized = /^(\s*(?:#|\/\/|--)\s*@kitty\.)([A-Za-z0-9]+)(\.en)?(\s.*)?$/
    var values: [String: String] = [:]
    for line in lines {
      if let match = String(line).wholeMatch(of: localized), match.3 != nil,
        ScriptCommand.localizedKeys.contains(String(match.2))
      {
        values[String(match.2)] = match.4.map { String($0).trimmingCharacters(in: .whitespaces) }
      }
    }
    var result: [String] = []
    for line in lines.map(String.init) {
      guard let match = line.wholeMatch(of: localized),
        ScriptCommand.localizedKeys.contains(String(match.2))
      else {
        result.append(line)
        continue
      }
      if match.3 != nil { continue }
      if english, let value = values[String(match.2)], !value.isEmpty {
        result.append(match.1 + match.2 + " " + value)
      } else {
        result.append(line)
      }
    }
    return result.joined(separator: "\n")
  }

  /// 打开脚本给人改（第二轮 D4）：用这个文件的默认 App（装了别的编辑器、给 .sh 设了默认的就用它）；默认的不是能开纯文本的
  /// App（终端、Python Launcher 这类一开就跑了），或者没有，退回默认的纯文本编辑器
  static func edit(_ path: String) {
    let url = URL(filePath: path)
    let workspace = NSWorkspace.shared
    guard
      let editor = editor(
        workspace.urlForApplication(toOpen: url),
        among: workspace.urlsForApplications(toOpen: .plainText),
        fallback: workspace.urlForApplication(toOpen: .plainText))
    else { return workspace.activateFileViewerSelecting([url]) }
    NSWorkspace.shared.open(
      [url], withApplicationAt: editor, configuration: NSWorkspace.OpenConfiguration()
    ) { _, _ in }
  }

  /// 用哪个 App 打开脚本来改：默认的那个也在「能开纯文本」的名单里（编辑器、文本编辑…）才用它，名单外的（终端、
  /// Python Launcher）一开就把脚本跑了，用 fallback。白名单而不是列终端：没见过的终端也挡得住
  nonisolated static func editor(_ own: URL?, among editors: [URL], fallback: URL?) -> URL? {
    guard let own, editors.contains(where: { $0.standardizedFileURL == own.standardizedFileURL })
    else { return fallback }
    return own
  }
}

extension LauncherItem {
  /// 脚本命令的一行（拍板 C1）：标题、别名、包名、拼音都搜得到；副标题写 description，没有就写包名或所在文件夹的名字
  /// （默认文件夹写「我的脚本」）；命令家族紫的色块，头部写了图标的用它的。要参数的（B2）Tab / ↩ 补「别名 空格」
  /// （没有别名补标题）
  static func script(_ script: ScriptCommand, alias: String?) -> LauncherItem {
    let pinyin = AppCatalog.pinyin(script.title)
    let folder =
      script.isBundled
      ? String(localized: "launcher.bundledScripts", defaultValue: "自带", comment: "脚本的来处：随 App 带的")
      : script.folder == ScriptLibrary.defaultFolder.path(percentEncoded: false).trimmingSuffix("/")
        ? String(localized: "我的脚本") : (script.folder as NSString).lastPathComponent
    // 头部另写了一种语言的标题（自带脚本）：那一个和它的拼音也搜得到（D7）
    let other = script.otherTitle
    let otherPinyin = other.flatMap(AppCatalog.pinyin)
    var item = LauncherItem(
      kind: .script, target: script.path, title: script.title,
      subtitle: script.summary ?? script.package ?? folder,
      names: [script.title, alias, script.package, pinyin?.full, other, otherPinyin?.full]
        .compactMap { $0.map(LauncherMatch.fold) },
      initials: [
        LauncherMatch.initials(script.title), pinyin?.initials,
        other.map(LauncherMatch.initials), otherPinyin?.initials,
      ].compactMap { $0 },
      completion: script.takesInput ? (alias ?? script.title) + " " : nil)
    item.scriptIcon = script.icon
    item.scriptIconDark = script.iconDark
    return item
  }
}

extension String {
  fileprivate func trimmingSuffix(_ suffix: String) -> String {
    hasSuffix(suffix) ? String(dropLast(suffix.count)) : self
  }
}

extension LauncherItem {
  /// 列表脚本给出的结果行（含「正在运行…」那一行）是不是这条脚本的
  nonisolated func isResult(of script: ScriptCommand) -> Bool {
    kind == .scriptResult && target.hasPrefix(script.path + "\n")
  }
}
