// 访达右键「自己的脚本」（issue #126，2026-12-31 用户「脚本也一起做」；PLAN §10「访达右键」）：脚本命令（Launcher/ScriptCommand）开头写了
// @kitty.finder 的，不进启动器，改列在访达右键里，一个脚本一项；后面能写什么时候出（files / folders / blank 和扩展名，ScriptScope）。
// - 扩展在沙盒里读不了脚本文件夹：App 把开着的右键脚本写成一份小名单放进偏好（Prefs.finderScripts，FinderScript.publish：路径、名字、
//   图标、什么时候出），扩展照着画。这台电脑自己的，不注册默认值、不导出不同步。脚本重读、「命令」开关变了、访达到前台时更新。
// - 点了扩展交回脚本的路径，App 只认脚本文件夹里读到的、写了 @kitty.finder 的那几个（runFromFinder）；选中的东西当参数原样交给它
//   （不经过 shell 拼字，空格、引号不用转），工作目录是选中的那个文件夹、或者选中的东西所在的文件夹。下载来的先看全文、
//   写了 confirm 的先问、「停止」、结果交给谁，都是启动器那一套（LauncherModel+Scripts）。

import AppKit

// BEGIN ScriptScope（KittyToolsFinder/FinderMenu.swift 里逐字抄了一份，FinderLinkTests 比对）
/// 右键脚本什么时候出：when 是 @kitty.finder 后面写的（files、folders、blank 和扩展名）
nonisolated enum ScriptScope {
  /// 空的哪里都出；空白处（selected 是空的）看有没有写 blank；选中的每一样都要对得上
  static func matches(_ when: [String], _ selected: [(ext: String, isFolder: Bool)]) -> Bool {
    if when.isEmpty { return true }
    if selected.isEmpty { return when.contains("blank") }
    return selected.allSatisfy {
      $0.isFolder ? when.contains("folders") : when.contains("files") || when.contains($0.ext)
    }
  }
}
// END ScriptScope

nonisolated extension ScriptScope {
  /// @kitty.finder 后面的字：空格、逗号隔开，扩展名带不带点都行，单数也认；什么都没写、写了 any 是哪里都出
  static func parse(_ value: String) -> [String] {
    let words = value.lowercased().split { $0.isWhitespace || ",，、".contains($0) }.map {
      word -> String in
      switch word {
      case "file": "files"
      case "folder", "dir", "dirs": "folders"
      default: String(word.drop { $0 == "." })
      }
    }.filter { !$0.isEmpty }
    return words.contains("any") ? [] : words
  }

  /// App 这边看选中的是什么（扩展那边只看路径的写法）：App 这类包算文件
  static func items(_ files: [URL]) -> [(ext: String, isFolder: Bool)] {
    files.map { file in
      let values = try? file.resourceValues(forKeys: [.isDirectoryKey, .isPackageKey])
      return (
        file.pathExtension.lowercased(), values?.isDirectory == true && values?.isPackage != true
      )
    }
  }
}

/// 名单里的一条
nonisolated struct FinderScript: Equatable {
  let path: String
  let title: String
  /// SF 符号的名字或一个 emoji；图片、网址的扩展读不到，画默认的
  var icon: String?
  let when: [String]

  init?(_ script: ScriptCommand) {
    guard let when = script.finder else { return nil }
    path = script.path
    title = script.title
    self.when = when
    switch script.icon {
    case .emoji(let text), .symbol(let text): icon = text
    default: icon = nil
    }
  }

  init?(_ stored: [String: Any]) {
    guard let path = stored["path"] as? String, let title = stored["title"] as? String,
      let when = stored["when"] as? [String]
    else { return nil }
    self.path = path
    self.title = title
    self.when = when
    icon = stored["icon"] as? String
  }

  private var stored: [String: Any] {
    var stored: [String: Any] = ["path": path, "title": title, "when": when]
    stored["icon"] = icon
    return stored
  }

  static func saved(_ defaults: UserDefaults = .standard) -> [FinderScript] {
    (defaults.array(forKey: Prefs.finderScripts) as? [[String: Any]] ?? []).compactMap(
      FinderScript.init)
  }

  /// 写给扩展；没变不写（偏好一变就会叫到这里）
  static func publish(_ scripts: [ScriptCommand], to defaults: UserDefaults = .standard) {
    let list = scripts.compactMap { FinderScript($0) }
    guard list != saved(defaults) else { return }
    defaults.set(list.map(\.stored), forKey: Prefs.finderScripts)
  }

  /// 脚本在哪个文件夹里跑：选中的正好是一个文件夹（空白处就是它）时是它，别的是第一样东西所在的文件夹
  static func directory(for files: [URL]) -> String? {
    guard let first = files.first else { return nil }
    if files.count == 1, ScriptScope.items(files)[0].isFolder {
      return first.path(percentEncoded: false)
    }
    return (first.path(percentEncoded: false) as NSString).deletingLastPathComponent
  }
}

extension LauncherModel {
  /// 在访达右键里点了一条脚本。blank：在空白处点的，files 是那个文件夹（脚本不收参数，在它里面跑）
  func runFromFinder(_ path: String, files: [URL], blank: Bool) {
    guard var script = finderScripts().first(where: { $0.path == path }) else {
      // App 刚重新打开、脚本还没读过：读完再跑
      return afterReading(
        path, title: ((path as NSString).lastPathComponent as NSString).deletingPathExtension
      ) { [unowned self] in
        finderScripts().contains { $0.path == path }
      } run: { [unowned self] in
        runFromFinder(path, files: files, blank: blank)
      }
    }
    guard ScriptScope.matches(script.finder ?? [], blank ? [] : ScriptScope.items(files)) else {
      island?.show("「\(script.title)」不处理选中的东西", detail: "它只在写明的几种文件上用", tone: .warning)
      return
    }
    script.directory = FinderScript.directory(for: files)
    let arguments = blank ? [] : files.map { $0.path(percentEncoded: false) }
    if script.isDownloaded, !approvedScripts.contains(path) {
      guard showPanel() else { return }
      return showReview(script, arguments: arguments)
    }
    if let confirmation = script.confirmation, runningScripts[path] == nil {
      let alert = NSAlert()
      alert.messageText = String(localized: "运行「\(script.title)」？")
      // 只写了 @kitty.confirm、没写哪一句的，默认那句说的是启动器里按两次 ↩
      alert.informativeText =
        confirmation != ScriptCommand.confirmation("", title: script.title)
        ? confirmation
        : blank ? "" : String(localized: "选中的 \(files.count) 项会交给它。")
      let run = alert.addButton(withTitle: String(localized: "运行"))
      alert.addButton(withTitle: String(localized: "取消")).keyEquivalent = "\u{1b}"
      guard FinderLink.ask(alert, focus: run) == .alertFirstButtonReturn else { return }
    }
    startWithoutPanel(script, arguments: arguments)
  }
}
