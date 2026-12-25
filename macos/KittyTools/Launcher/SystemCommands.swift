// 启动器的系统命令（对标 Alfred System；PLAN §10 D2 2026-09-27 改为做，mac-whisker §6 启动器「系统命令」）：
// 固定命令（锁定屏幕、睡眠、清倒废纸篓…）各是一行 `.system`，中文名、拼音、Alfred 关键词、英文名都搜得到；
// 带对象的 quit / hide / forcequit / eject / kill / port 是「关键词 空格」模式，列正在运行的 App / 可推出的宗卷 /
// 后台进程 / 在监听的端口（同 open / find；kill、port 的进程见 Processes，异步列）。
// 这里只有目录、解析和只读的列举；真正执行在 SystemControl（启动器收起之后）。

import AppKit
import UniformTypeIdentifiers

/// 固定的系统命令。rawValue 是 Alfred 的关键词，也是使用记录里的 id（改名会丢记录）
enum SystemCommand: String, CaseIterable {
  case lock, sleep, sleepdisplays, screensaver, trash, emptytrash, logout, restart, shutdown
  case quitall, ejectall, volup, voldown, mute

  var title: String { String(localized: titleResource) }

  /// 标题用 macOS 自己的叫法（苹果菜单、访达、系统设置里的中文）；弹系统确认框的带「…」
  var titleResource: LocalizedStringResource {
    switch self {
    case .lock: "锁定屏幕"
    case .sleep: "睡眠"
    case .sleepdisplays: "关闭显示器"
    case .screensaver: "屏幕保护程序"
    case .trash: "打开废纸篓"
    case .emptytrash: "清倒废纸篓"
    case .logout: "退出登录…"
    case .restart: "重新启动…"
    case .shutdown: "关机…"
    case .quitall: "全部退出"
    case .ejectall: "推出全部磁盘"
    case .volup: "调高音量"
    case .voldown: "调低音量"
    case .mute: "切换静音"
    }
  }

  /// Alfred 的英文名：只进 names 参与匹配（「screen」能搜到屏幕保护程序、锁定屏幕）
  var english: String {
    switch self {
    case .lock: "Lock Screen"
    case .sleep: "Sleep"
    case .sleepdisplays: "Sleep Displays"
    case .screensaver: "Screen Saver"
    case .trash: "Show Trash"
    case .emptytrash: "Empty Trash"
    case .logout: "Log Out"
    case .restart: "Restart"
    case .shutdown: "Shut Down"
    case .quitall: "Quit All Applications"
    case .ejectall: "Eject All"
    case .volup: "Volume Up"
    case .voldown: "Volume Down"
    case .mute: "Toggle Mute"
    }
  }

  /// 口语里的叫法（「锁屏」「重启」「屏保」「注销」…）：连拼音、首字母一起只进 names / initials，不显示
  var synonyms: [String] {
    switch self {
    case .lock: ["锁屏"]
    case .sleep: ["休眠"]
    case .sleepdisplays: ["息屏", "关屏", "显示器睡眠"]
    case .screensaver: ["屏保"]
    case .trash: ["废纸篓", "回收站"]
    case .emptytrash: ["清空废纸篓", "清空回收站"]
    case .logout: ["注销"]
    case .restart: ["重启"]
    case .shutdown: ["关闭电脑"]
    case .quitall: ["退出全部", "关闭所有应用"]
    case .ejectall: ["推出所有", "弹出全部"]
    case .volup: ["音量加", "大声"]
    case .voldown: ["音量减", "小声"]
    case .mute: ["静音", "取消静音"]
    }
  }

  var symbol: String {
    switch self {
    case .lock: "lock.fill"
    case .sleep: "moon.fill"
    case .sleepdisplays: "display"
    case .screensaver: "sparkles.tv"
    case .trash: "trash"
    case .emptytrash: "trash.slash"
    case .logout: "rectangle.portrait.and.arrow.right"
    case .restart: "arrow.clockwise"
    case .shutdown: "power"
    case .quitall: "xmark.circle"
    case .ejectall: "eject.fill"
    case .volup: "speaker.wave.3.fill"
    case .voldown: "speaker.wave.1.fill"
    case .mute: "speaker.slash.fill"
    }
  }

  /// 不可撤销、要再按一次 ↩ 的：上膛后选中行的副标题（退出登录 / 重新启动 / 关机由 macOS 自己弹确认框）
  var confirmation: String? {
    switch self {
    case .emptytrash: String(localized: "再按 ↩ 清倒废纸篓，不能撤销")
    case .quitall: String(localized: "再按 ↩ 退出所有打开的 App")
    default: nil
    }
  }
}

enum SystemCommands {
  /// 带对象的命令：关键词 = Alfred 的（kill 是 Raycast 的 Kill Process，体检 D12；port 是同一份进程的端口视图，
  /// 对标 Raycast Port Manager，2026-10-08）
  /// nonisolated：「命令」表的提示行副标题（LauncherCommands.promptSubtitle）要读 noun
  nonisolated enum Verb: String, CaseIterable {
    case quit, hide, forcequit, eject, kill, port

    /// 列的是进程（Processes，在进程外异步列）
    var listsProcesses: Bool { self == .kill || self == .port }

    /// ↩ 的动作名（底栏主动作、⌘K 第一行）。port 的行按 kill（后台进程）或 quit（程序坞里的 App）办，
    /// 见 LauncherModel.rowVerb
    var title: String { String(localized: titleResource) }

    var titleResource: LocalizedStringResource {
      switch self {
      case .quit: "退出"
      case .hide: "隐藏"
      case .forcequit: "强制退出"
      case .eject: "推出"
      case .kill, .port:
        LocalizedStringResource("launcher.endProcess", defaultValue: "结束", comment: "动作：结束进程")
      }
    }

    /// ↩ 的图标，也是只输关键词时补全提示的色块（port 的 ↩ 取 kill / quit 的，它自己的只给提示用）
    var symbol: String {
      switch self {
      case .quit: "xmark.circle"
      case .hide: "eye.slash"
      case .forcequit: "xmark.octagon"
      case .eject: "eject"
      case .kill: "stop.circle"
      case .port: "network"
      }
    }

    /// 只输关键词时那一行补全提示
    var prompt: String {
      switch self {
      case .quit: String(localized: "退出正在运行的 App…")
      case .hide: String(localized: "隐藏 App…")
      case .forcequit: String(localized: "强制退出 App…")
      case .eject: String(localized: "推出磁盘…")
      case .kill: String(localized: "结束进程…")
      case .port: String(localized: "查看端口占用…")
      }
    }

    /// 提示行另外认的中文叫法和全拼（只算打了一半：LauncherMatch.promptMatch）
    var aliases: [String] {
      switch self {
      case .quit: ["退出", "退出应用", "tuichu"]
      case .hide: ["隐藏", "隐藏应用", "yincang"]
      case .forcequit: ["强制退出", "qiangzhituichu"]
      case .eject: ["推出", "推出磁盘", "弹出", "弹出磁盘", "tuichu", "tanchu"]
      case .kill: ["结束进程", "进程", "杀进程", "jieshujincheng", "jincheng"]
      case .port: ["端口", "端口占用", "查看端口", "duankou"]
      }
    }

    /// 补全提示里「关键词 空格 X」的 X
    var noun: String {
      switch self {
      case .eject: String(localized: "磁盘名")
      case .kill: String(localized: "进程名或 :端口")
      case .port: String(localized: "端口号或进程名")
      default: String(localized: "App 名")
      }
    }

    /// 只输了关键词时的分组标题
    var groupTitle: String {
      switch self {
      case .eject: String(localized: "可推出的磁盘")
      case .kill: String(localized: "后台进程")
      case .port: String(localized: "在监听的端口")
      default: String(localized: "正在运行的 App")
      }
    }
  }

  struct Request: Equatable {
    var verb: Verb
    /// 空 = 只输了关键词加空格，列全部
    var terms: [String]
  }

  static let finderPath = "/System/Library/CoreServices/Finder.app"

  /// 强制退出上膛后的副标题（↩ 上膛写 ↩，quit / hide 里 ⌘↩ 上膛写 ⌘↩）。name：port 的行标题是端口号，
  /// 副标题一换成这句就看不出是哪个进程了，所以写进提示里（别的模式标题就是名字，不用写）
  static func forceQuitConfirmation(key: String, name: String? = nil) -> String {
    guard let name else { return String(localized: "再按 \(key) 强制退出，没存的内容会丢失") }
    return String(localized: "再按 \(key) 强制退出「\(name)」，没存的内容会丢失")
  }

  /// kill / port 里 ⌘↩（SIGKILL）上膛后的副标题
  static func killConfirmation(name: String? = nil) -> String {
    guard let name else { return String(localized: "再按 ⌘↩ 强制结束，没存的内容会丢失") }
    return String(localized: "再按 ⌘↩ 强制结束「\(name)」，没存的内容会丢失")
  }

  /// 搜索中英都认（D7）：显示的标题、中文原文和口语叫法（连拼音、首字母）、Alfred 关键词、英文名
  static let items: [LauncherItem] = SystemCommand.allCases.map { command in
    let chinese = [command.titleResource.chinese] + command.synonyms
    let pinyin = chinese.compactMap { AppCatalog.pinyin($0) }
    let names =
      [command.title] + chinese + [command.rawValue, command.english]
      + pinyin.map(\.full)
    return LauncherItem(
      kind: .system, target: command.rawValue, title: command.title, subtitle: command.rawValue,
      names: names.map(LauncherMatch.fold).reduce(into: []) {
        if !$0.contains($1) { $0.append($1) }
      },
      initials: [LauncherMatch.initials(command.english)] + pinyin.map(\.initials))
  }

  // MARK: 纯函数（配单测）

  /// 「quit 词」「hide 词」「forcequit 词」「eject 词」「kill 词」「port 词」；只输关键词不算（出补全提示，不抢同名 App），同 open / find。
  /// quitall / ejectall 是固定命令，不在这里
  static func request(for query: String) -> Request? {
    let lower = query.lowercased()
    for verb in Verb.allCases where lower.hasPrefix(verb.rawValue) {
      let rest = query.dropFirst(verb.rawValue.count)
      guard rest.first?.isWhitespace == true else { continue }
      return Request(verb: verb, terms: rest.split(whereSeparator: \.isWhitespace).map(String.init))
    }
    return nil
  }

  /// 单输（或拼到一半）quit / hide / forcequit / eject / kill / port，或打了中文叫法（「端口」「进程」「duankou」）时的
  /// 补全提示：正好是关键词的放最前，别的放本地结果后面（LauncherMatch.promptMatch，同文件搜索的 open / find）
  static func promptItems(for query: String) -> (exact: [LauncherItem], partial: [LauncherItem]) {
    var exact: [LauncherItem] = []
    var partial: [LauncherItem] = []
    for verb in Verb.allCases {
      let target = "system-" + verb.rawValue
      let item = LauncherItem(
        kind: .prompt, target: target, title: verb.prompt,
        subtitle: LauncherCommands.promptSubtitle(target, keyword: verb.rawValue) ?? "",
        completion: verb.rawValue + " ")
      switch LauncherMatch.promptMatch(query, keywords: [verb.rawValue], aliases: verb.aliases) {
      case .exact: exact.append(item)
      case .partial: partial.append(item)
      case nil: break
      }
    }
    return (exact, partial)
  }

  /// quit / hide / forcequit / quitall 列哪些 App：程序坞里的普通 App（菜单栏 App、后台进程不列，同 Alfred），
  /// 不含本 App；访达没有「退出」，只能隐藏
  static func lists(
    bundleID: String?, policy: NSApplication.ActivationPolicy, isCurrent: Bool, for verb: Verb
  ) -> Bool {
    policy == .regular && !isCurrent && (verb == .hide || bundleID != "com.apple.finder")
  }

  /// 这个路径上的 App 正在运行时（启动器 App 那一行的 ⌘K，产品体检 C1）：它自己报的包路径（退出、隐藏按这个找它；Safari 这类
  /// 经符号链接装的，报的可能是解开链接后的那个）和能做的几样——和带对象模式同一套 lists（不含本 App、菜单栏 App，访达只能隐藏），
  /// 已经隐藏着的不再给「隐藏」。不读 App 包：路径是 App 目录里扫出来的。同一个 App 开着几份时不给：分不清说的是哪一份，
  /// 去 quit / forcequit 里挑（那里一份一行）
  static func running(at path: String) -> (path: String, verbs: [Verb])? {
    let paths = [path, URL(filePath: path).resolvingSymlinksInPath().path]
    let current = ProcessInfo.processInfo.processIdentifier
    let apps = NSWorkspace.shared.runningApplications.filter {
      $0.bundleURL.map { paths.contains($0.path) } == true && $0.processIdentifier != current
    }
    guard apps.count == 1, let app = apps.first, let url = app.bundleURL else { return nil }
    let verbs = [Verb.quit, .hide, .forcequit].filter {
      lists(bundleID: app.bundleIdentifier, policy: app.activationPolicy, isCurrent: false, for: $0)
        && !($0 == .hide && app.isHidden)
    }
    return verbs.isEmpty ? nil : (url.path, verbs)
  }

  /// 正在运行的 App 那一行：名字（LaunchServices 给的，已是中文名）、图标都从 NSRunningApplication 来，
  /// 不读 App 包里的文件——桌面 / 文稿 / 下载里跑着的 App（本地编译、解压出来的）读一下就会弹文件夹授权框
  /// pid：同一个 App 开着几份时才给，副标题写进程号
  static func appItem(name: String, path: String, pid: Int32? = nil) -> LauncherItem {
    let fileName = URL(filePath: path).deletingPathExtension().lastPathComponent
    let pinyin = AppCatalog.pinyin(name)
    let names = [name, fileName, pinyin?.full].compactMap { $0.map(LauncherMatch.fold) }
    var item = LauncherItem(
      kind: .app, target: path, title: name,
      subtitle: pid.map { "PID \($0)" }
        ?? (fileName != name ? fileName : AppCatalog.location(of: path)),
      names: names.reduce(into: []) { if !$0.contains($1) { $0.append($1) } },
      initials: [LauncherMatch.initials(fileName), pinyin?.initials].compactMap { $0 })
    item.pid = pid
    return item
  }

  /// 能推出的宗卷：不是启动宗卷、访达里看得见，并且可推出、可移除或不在本机（网络宗卷）
  static func isEjectable(
    root: Bool?, browsable: Bool?, ejectable: Bool?, removable: Bool?, local: Bool?
  ) -> Bool {
    root != true && browsable != false
      && (ejectable == true || removable == true || local == false)
  }

  // MARK: 列举（只读）

  static func runningApps(for verb: Verb) -> [NSRunningApplication] {
    let current = ProcessInfo.processInfo.processIdentifier
    return NSWorkspace.shared.runningApplications.filter {
      lists(
        bundleID: $0.bundleIdentifier, policy: $0.activationPolicy,
        isCurrent: $0.processIdentifier == current, for: verb)
    }
  }

  /// 隐藏宗卷列举时就跳过（Xcode 模拟器运行时这类磁盘映像也报「可推出」，不跳过「推出全部」会把它卸掉）
  static func volumes() -> [URL] {
    let keys: [URLResourceKey] = [
      .volumeIsRootFileSystemKey, .volumeIsBrowsableKey, .volumeIsEjectableKey,
      .volumeIsRemovableKey, .volumeIsLocalKey, .volumeLocalizedNameKey,
    ]
    let mounted = FileManager.default.mountedVolumeURLs(
      includingResourceValuesForKeys: keys, options: [.skipHiddenVolumes])
    return (mounted ?? []).filter { url in
      guard let values = try? url.resourceValues(forKeys: Set(keys)) else { return false }
      return isEjectable(
        root: values.volumeIsRootFileSystem, browsable: values.volumeIsBrowsable,
        ejectable: values.volumeIsEjectable, removable: values.volumeIsRemovable,
        local: values.volumeIsLocal)
    }
  }

  static func volumeName(_ url: URL) -> String {
    (try? url.resourceValues(forKeys: [.volumeLocalizedNameKey]).volumeLocalizedName)
      ?? url.lastPathComponent
  }

  /// 带对象模式的行：App 行（图标先放进 LauncherIcons 的缓存，行里不按路径读；中文名 / 拼音能搜；前台 App 排第一，
  /// 其余按名字）、宗卷行（按类型取通用宗卷图标，不碰宗卷本身）；Tab 补成「关键词 名字」
  static func targets(for verb: Verb) -> [LauncherItem] {
    guard !verb.listsProcesses else { return [] }  // 进程在进程外异步列（Processes）
    let items: [LauncherItem]
    if verb == .eject {
      items = volumes().map { url in
        let name = volumeName(url)
        return LauncherItem(
          kind: .path, target: url.path, title: name, subtitle: url.path,
          names: [LauncherMatch.fold(name)], contentType: .volume)
      }
    } else {
      let front = NSWorkspace.shared.frontmostApplication?.processIdentifier
      let apps = runningApps(for: verb)
      let copies = Dictionary(grouping: apps) { $0.bundleURL?.path }.mapValues(\.count)
      items =
        apps
        .sorted { a, b in
          let (aFront, bFront) = (a.processIdentifier == front, b.processIdentifier == front)
          if aFront != bFront { return aFront }
          return (a.localizedName ?? "").localizedStandardCompare(b.localizedName ?? "")
            == .orderedAscending
        }
        .compactMap { app -> LauncherItem? in
          guard let url = app.bundleURL else { return nil }
          if let icon = app.icon { LauncherIcons.remember(icon, for: url.path) }
          return appItem(
            name: app.localizedName ?? url.deletingPathExtension().lastPathComponent,
            path: url.path, pid: copies[url.path, default: 1] > 1 ? app.processIdentifier : nil)
        }
    }
    var seen = Set<String>()
    return items.filter { seen.insert($0.id).inserted }.map {
      var item = $0
      item.completion = verb.rawValue + " " + item.title
      return item
    }
  }
}
