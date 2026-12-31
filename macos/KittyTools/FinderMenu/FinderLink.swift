// 访达扩展交过来的一次动作（第十一族「访达右键」，2026-11-08 拍板，PLAN §10「访达右键」）。扩展只画菜单（KittyToolsFinder/FinderMenu），
// 点了用 App 自己的网址把动作交过来：<App 的 bundle id>://finder?do=<动作>&key=<凭证>&…&file=/a&file=/b，动作是
// copy（拷贝路径）、name（拷贝名称）、ocr（拷贝图中文字）、qr（识别二维码，issue #109）、open（app=bundle id，用 App 打开）、new（template=自带的 id 或模板文件夹里的文件名，
// mine=1 是模板文件夹里的；file 是右键的文件夹）、suffix（自定义后缀，file 是文件夹）、templates（打开模板文件夹）、
// move / copyto（to=常用文件夹的路径，或 choose 另选）、cut（剪切）、paste（file 是右键的文件夹）、alias（发送替身到桌面）、zip / 7z / tgz（压缩成 zip、7z、tar.gz）、compressmore（其他格式和选项…：App 先弹面板）、extract（解压到这里；to=choose 是按住 ⌥ 的「解压到…」）、
// clip（从剪贴板新建，file 是右键的文件夹）、copy 带 style=shell 是按住 ⌥ 时的「拷贝路径（终端写法）」、name 带 style=stem 是「拷贝名称（不带扩展名）」，toomany（一次选了
// 超过上限，扩展交过来让 App 说一声，不带文件）、fixnames（修复乱码文件名）、hiddenfiles（切换隐藏文件）、hide / ext（on=1 / 0：隐藏、取消隐藏、隐藏 / 显示扩展名）、
// hash（algo=sha256 / md5 / sha1）、erase（彻底删除，先问）、settings（「Kitty Tools ▸」最后的「自定菜单…」：打开 设置 › 访达右键，不带文件；
// 2026-12-09「访达右键下一版」A4）、translate（翻译图中文字，E1）、pin（钉到屏幕，E2）、cleanup（吸附到网格并整理，2026-12-18：file 是右键的文件夹，
// by=name / date，at=x,y 是右键那一刻的鼠标位置，交给 IconCleanup）、script（自己的脚本，issue #126：script=脚本的路径，blank=1 是在空白处
// 点的、file 是那个文件夹，交给 FinderScripts）。move / copyto 的 to 也可以是插着的外接盘（D1）。
// 解析、拷贝的文字、交给别的 App 打开哪些都是纯函数（FinderLinkTests）；perform 做那一步：拷贝路径 / 名称走 Paster.write 并记进
// 剪贴板历史（mac-native §5：算本 App 生成的新文字），用 App 打开交给 NSWorkspace，新建文件交给 NewFile，整理文件交给 FileMoves，
// 压缩和解压交给 Archives，修复乱码文件名交给 NameRepair，隐藏的几样交给 FileFlags，哈希交给 FileHash。
// 谁都能打开这个网址（网页、别的 App），所以一层层挡：
// - 发送方必须是本团队签名的自家访达扩展（fromOwnExtension，2026-11-08 右键扩充拍板 A1，同 finder-menu 核对发送方签名；
//   冷启动和已在运行两种情况下，苹果事件里的发送方都是发网址的扩展本身，沙盒小程序实测）；
// - 凭证对得上（App 第一次启动时生成、存在偏好里的随机串，ensureKey；扩展从 App 的偏好里读）；
// - 功能开着、这一项在设置里开着；路径是绝对路径；要用的 App、常用文件夹在设置的列表里。
// 新建文件那边另有一层（模板路径上不认替身、不往 ~/Library 里建，见 NewFile 文件头）。
// 工具栏按钮（2026-11-17 拍板 A1）：访达不告诉扩展的位置（iCloud 云盘、网盘，系统在那里不给扩展右键项、工具栏按钮却在；苹果文档：
// 扩展管不到的位置 selectedItemURLs / targetedURL 都是 nil）扩展交过来的网址不带文件、带 finder=items / folder / auto，App 先核对
// 凭证（finderScope：别人借它让 App 去读访达不行），再用 AppleScript 问访达选中了什么、前面那个窗口是哪个文件夹（osascript，
// 进程外：第一次时系统问要不要让 Kitty Tools 控制访达，要等用户点；拒绝过的刘海岛带「打开系统设置」），换上文件再照常做——
// 后面的核对一样不少。同几家把动作放在访达工具栏上的工具问访达的做法。

import AppKit
import OSLog
import Security
import UniformTypeIdentifiers

nonisolated struct FinderLink: Equatable {
  enum Action: Equatable {
    /// shell：终端里能直接用的写法（要加引号的加单引号，几个用空格连起来）
    case copyPaths(shell: Bool)
    /// stem：不带扩展名
    case copyNames(stem: Bool)
    /// 认出图里的字（二维码的内容）拷进剪贴板
    case copyImageText
    /// 只认图里的二维码、条码，内容拷进剪贴板
    case scanCodes
    /// 音频、视频转成文字（插件「转文字」）
    case transcribe
    /// 扩展里一次选了超过 maxFiles 个
    case tooMany
    /// 交给这个 App 打开（bundle id）
    case open(app: String)
    /// 用模板在 files 那一个文件夹里新建（mine：模板文件夹里的文件名，否则随 App 的 NewFile.builtIn 里的 id）
    case newFile(template: String, mine: Bool)
    /// 问后缀、在 files 那一个文件夹里建空文件
    case customSuffix
    /// 打开模板文件夹
    case showTemplates
    /// 剪贴板里的图 / 文字存成文件，放进 files 那一个文件夹
    case newFromClipboard
    /// 移动 / 复制到 to；to 是 nil = 弹面板另选
    case transfer(move: Bool, to: URL?)
    case cut
    /// 把剪切的移进 files 那一个文件夹
    case paste
    case aliasToDesktop
    case compress(Archives.Format)
    /// 「其他格式和选项…」：先弹面板选格式、级别
    case compressWithOptions
    /// choose：按住 ⌥ 的「解压到…」，先选放在哪
    case extract(choose: Bool)
    case fixNames
    case toggleHiddenFiles
    case setHidden(Bool)
    case setExtensionHidden(Bool)
    case copyHash(FileHash.Kind)
    case erase
    /// 「自定菜单…」：打开 设置 › 访达右键
    case customize
    /// 认出图里的字、在翻译浮窗里翻（只翻第一张）
    case translateImageText
    /// 图片钉到屏幕
    case pinImages
    /// 吸附到网格并整理 files 那一个文件夹的窗口（或桌面）；at：右键那一刻的鼠标位置（主屏左上角原点）
    case cleanUp(byDate: Bool, at: CGPoint?)
    /// 自己的脚本（FinderScripts）；blank：在空白处点的，files 是那个文件夹
    case script(path: String, blank: Bool)

    /// 对应设置里的哪一项（nil：不归哪一项管，「在“X”中打开」跟着 App 列表）
    var item: FinderMenuItem? {
      switch self {
      case .copyPaths: .copyPath
      case .copyNames: .copyName
      case .copyImageText: .copyText
      case .scanCodes: .scanCode
      case .transcribe: .transcribe
      case .open: .openWith
      case .translateImageText: .translateText
      case .pinImages: .pin
      case .cleanUp: .cleanUp
      case .script: .scripts
      case .tooMany, .customize: nil
      case .newFile, .customSuffix, .showTemplates, .newFromClipboard: .newFile
      case .transfer(let move, _): move ? .transfer : .copyTo
      case .cut, .paste: .cut
      case .aliasToDesktop: .deskAlias
      case .compress, .compressWithOptions: .compress
      case .extract: .extract
      case .fixNames: .fixNames
      case .toggleHiddenFiles: .showHidden
      case .setHidden, .setExtensionHidden: .hide
      case .copyHash: .hash
      case .erase: .erase
      }
    }

    /// 设置里开着没有。新建文件有两项（空白处的、选中时的），开着一项就认：网址里不分是从哪一项点的
    @MainActor var isAllowed: Bool {
      guard let item else { return true }
      return item.isOn || (item == .newFile && FinderMenuItem.newBeside.isOn)
    }
  }

  let action: Action
  let files: [URL]

  static let host = "finder"
  /// 「拷贝图中文字」交给 App 做（识字要等模型、空闲回收这些在 AppDelegate；单测里是 nil）
  @MainActor static var copyImageText: (([URL]) -> Void)?
  /// 「识别二维码」：同上，只认码
  @MainActor static var scanCodes: (([URL]) -> Void)?
  /// 「转文字」交给 App 的转文字插件（单测里是 nil）
  @MainActor static var transcribe: (([URL]) -> Void)?
  /// 「自定菜单…」交给 App 打开 设置 › 访达右键（单测里是 nil）
  @MainActor static var customize: (() -> Void)?
  /// 「翻译图中文字」「钉到屏幕」交给 App（识字、翻译浮窗、钉图都在 AppDelegate；单测里是 nil）
  @MainActor static var translateImageText: ((URL) -> Void)?
  @MainActor static var pinImages: (([URL]) -> Void)?
  /// 自己的脚本交给启动器跑（LauncherModel.runFromFinder；单测里是 nil）
  @MainActor static var runScript: ((_ path: String, _ files: [URL], _ blank: Bool) -> Void)?
  /// 一次最多这么多个：访达里全选几万个文件再右键，网址长得离谱，拷贝的字也没人要
  static let maxFiles = 2000

  /// 解析网址；scheme 是本 App 的 bundle id，key 是偏好里的凭证，apps 是设置里「用 App 打开」的列表，folders 是常用文件夹，
  /// isVolume 认「移动到 / 复制到」的 to 是不是插着的外接盘（FileMoves.isExternalVolume；只看点的那一块，不挨个问别的卷）
  static func parse(
    _ url: URL, scheme: String, key: String?, apps: [String], folders: [URL] = [],
    isVolume: (URL) -> Bool = { _ in false }
  ) -> FinderLink? {
    guard url.scheme?.caseInsensitiveCompare(scheme) == .orderedSame, url.host() == host,
      let key, !key.isEmpty,
      let items = URLComponents(url: url, resolvingAgainstBaseURL: false)?.queryItems
    else { return nil }
    func one(_ name: String) -> String? {
      let values = items.filter { $0.name == name }
      return values.count == 1 ? values[0].value : nil
    }
    let paths = items.filter { $0.name == "file" }.compactMap(\.value)
    // 路径里不能有「.」「..」这一段：比路径时会被化简掉，确认框上的名字和真删的对不上（访达也不会给这种）
    guard one("key") == key, paths.count <= maxFiles,
      paths.allSatisfy({
        $0.hasPrefix("/") && !$0.contains("\0")
          && !$0.split(separator: "/").contains { $0 == "." || $0 == ".." }
      })
    else { return nil }
    let files = paths.map { URL(filePath: $0) }
    let action: Action
    switch one("do") {
    case "copy" where !files.isEmpty:
      action = .copyPaths(shell: one("style") == "shell")
    case "name" where !files.isEmpty:
      action = .copyNames(stem: one("style") == "stem")
    case "ocr" where !files.isEmpty:
      action = .copyImageText
    case "qr" where !files.isEmpty:
      action = .scanCodes
    case "transcribe" where !files.isEmpty:
      action = .transcribe
    case "toomany" where files.isEmpty:
      action = .tooMany
    case "open" where !files.isEmpty:
      guard let app = one("app"), apps.contains(app) else { return nil }
      action = .open(app: app)
    case "new" where files.count == 1:
      let mine = one("mine") == "1"
      guard var name = one("template"), NewFile.isPlainName(name) else { return nil }
      // 0.9.0 的扩展交的是自带模板的中文文件名（NewFile.legacyNames），换成 id 照认
      if !mine { name = NewFile.legacyNames[name] ?? name }
      guard mine || NewFile.builtIn.contains(name) else { return nil }
      action = .newFile(template: name, mine: mine)
    case "suffix" where files.count == 1:
      action = .customSuffix
    case "clip" where files.count == 1:
      action = .newFromClipboard
    case "templates" where files.isEmpty:
      action = .showTemplates
    case let verb? where (verb == "move" || verb == "copyto") && !files.isEmpty:
      // to 同 file：不能有「.」「..」这一段（字面化简后对得上、内核顺着替身解到别处的口子）
      guard let to = one("to"),
        !to.split(separator: "/").contains(where: { $0 == "." || $0 == ".." })
      else { return nil }
      if to == "choose" {
        action = .transfer(move: verb == "move", to: nil)
      } else {
        // 只认设置里的常用文件夹（按展开后的路径比）和插着的外接盘
        let wanted = FileMoves.plainPath(URL(filePath: to))
        let volume = URL(filePath: to, directoryHint: .isDirectory)
        guard
          let folder = folders.first(where: { FileMoves.plainPath($0) == wanted })
            ?? (isVolume(volume) ? volume : nil)
        else { return nil }
        action = .transfer(move: verb == "move", to: folder)
      }
    case "cut" where !files.isEmpty:
      action = .cut
    case "paste" where files.count == 1:
      action = .paste
    case "alias" where !files.isEmpty:
      action = .aliasToDesktop
    case "zip" where !files.isEmpty:
      action = .compress(.zip)
    case "7z" where !files.isEmpty:
      action = .compress(.sevenZip)
    case "tgz" where !files.isEmpty:
      action = .compress(.tarGz)
    case "compressmore" where !files.isEmpty:
      action = .compressWithOptions
    case "extract" where !files.isEmpty:
      let to = one("to")
      guard to == nil || to == "choose" else { return nil }
      action = .extract(choose: to == "choose")
    case "fixnames" where !files.isEmpty:
      action = .fixNames
    case "hiddenfiles":
      action = .toggleHiddenFiles
    case let verb? where (verb == "hide" || verb == "ext") && !files.isEmpty:
      guard let on = one("on"), on == "1" || on == "0" else { return nil }
      action = verb == "hide" ? .setHidden(on == "1") : .setExtensionHidden(on == "1")
    case "hash" where !files.isEmpty:
      guard let kind = one("algo").flatMap(FileHash.Kind.init(rawValue:)) else { return nil }
      action = .copyHash(kind)
    case "erase" where !files.isEmpty:
      action = .erase
    case "settings" where files.isEmpty:
      action = .customize
    case "translate" where !files.isEmpty:
      action = .translateImageText
    case "pin" where !files.isEmpty:
      action = .pinImages
    case "cleanup" where files.count == 1:
      let by = one("by")
      guard by == nil || by == "name" || by == "date" else { return nil }
      action = .cleanUp(byDate: by == "date", at: one("at").flatMap(point))
    case "script" where !files.isEmpty:
      // 是不是脚本文件夹里的、写没写 @kitty.finder，跑之前再认（runFromFinder）
      guard let path = one("script"), path.hasPrefix("/"), !path.contains("\0") else { return nil }
      action = .script(path: path, blank: one("blank") == "1")
    default:
      return nil
    }
    return FinderLink(action: action, files: files)
  }

  /// 「x,y」两个整数（右键那一刻的鼠标位置）；别的写法是 nil
  static func point(_ text: String) -> CGPoint? {
    let parts = text.split(separator: ",", omittingEmptySubsequences: false)
    guard parts.count == 2, let x = Int(parts[0]), let y = Int(parts[1]) else { return nil }
    return CGPoint(x: x, y: y)
  }

  /// 「拷贝路径」写什么：一个一行
  static func pathText(_ files: [URL]) -> String {
    files.map { $0.path(percentEncoded: false) }.joined(separator: "\n")
  }

  /// 「拷贝名称」写什么：带扩展名，一个一行；stem：去掉扩展名——只去系统认得的扩展名（「报告 v2.0 最终版」「Release v1.2」
  /// 的「.0 最终版」「.2」不是扩展名，同访达「隐藏扩展名」的口径），文件夹照原名，App 这类包去掉 .app
  static func nameText(
    _ files: [URL], stem: Bool = false, isDirectory: (URL) -> Bool = { _ in false }
  )
    -> String
  {
    files.map { file in
      let ext = file.pathExtension
      let known = !ext.isEmpty && UTType(filenameExtension: ext).map { !$0.isDynamic } == true
      return stem && known && !isDirectory(file)
        ? file.deletingPathExtension().lastPathComponent : file.lastPathComponent
    }.joined(separator: "\n")
  }

  /// 「拷贝路径（终端写法）」：只有字母、数字和 / . _ - + @ % : , = 的原样，别的整段加单引号（里面的单引号写成 '\''），
  /// 几个用空格连起来——粘进终端就是几个参数（同 shell 自己的写法）
  static func shellText(_ files: [URL]) -> String {
    let plain = Set("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789/._-+@%:,=")
    return files.map { file in
      let path = file.path(percentEncoded: false)
      return !path.isEmpty && path.allSatisfy(plain.contains)
        ? path : "'" + path.replacingOccurrences(of: "'", with: "'\\''") + "'"
    }.joined(separator: " ")
  }

  /// 交给 App 打开哪些：文件夹原样给；文件给那个 App 认得的（系统登记的它能开的类型），认不得的改给所在的文件夹，
  /// 几个落到同一个文件夹只给一次；不是编辑器的（终端这类）只给第一个——选了几十个文件时不弹出一串终端窗口
  /// （同 OpenInTerminal：终端只取第一个、编辑器全给）。**交过去就会被运行的文件**（runs：脚本、可执行文件、终端的配置——终端登记了
  /// .command、.tool、没有扩展名的可执行文件和 .terminal，给它就跑；.sh 它没登记）只交给编辑器（appEdits：这个 App
  /// 能开纯文本，同 ScriptLibrary.editor 的白名单），别的 App 拿到的是所在的文件夹：右键「用终端打开」是想在那里开终端
  static func targets(
    _ files: [URL], isDirectory: (URL) -> Bool, opens: (URL) -> Bool, runs: (URL) -> Bool,
    appEdits: Bool
  ) -> [URL] {
    var targets: [URL] = []
    for file in files {
      // 所在文件夹按路径取（deletingLastPathComponent 会带上结尾的「/」，和选中的同一个文件夹比不上、给两次）
      let parent = (file.path(percentEncoded: false) as NSString).deletingLastPathComponent
      let whole = isDirectory(file) || (opens(file) && (appEdits || !runs(file)))
      let target = whole ? file : URL(filePath: parent)
      if !targets.contains(target) { targets.append(target) }
      if !appEdits { break }
    }
    return targets
  }

  /// 第一次启动时生成凭证（已经有了就不动）。这台电脑自己的、不注册默认值：不跟着导出 / 导入、同步走
  @MainActor static func ensureKey(_ defaults: UserDefaults = .standard) {
    guard defaults.string(forKey: Prefs.finderMenuKey)?.isEmpty != false else { return }
    defaults.set(UUID().uuidString, forKey: Prefs.finderMenuKey)
  }

  /// 交过去会被运行的：脚本、可执行文件、终端的配置文件（里面能写启动时跑的命令）；还没解开的替身、符号链接看不出指着什么，也算
  static func runs(_ type: UTType?) -> Bool {
    guard let type else { return false }
    return type.conforms(to: .script) || type.conforms(to: .executable)
      || type.conforms(to: .resolvable)
      || type.identifier == "com.apple.terminal.settings"
  }

  /// 设置里加 App 时先列出来的常用终端和编辑器（装了的才列；bundle id）
  static let knownTools = [
    "com.apple.Terminal", "com.googlecode.iterm2", "dev.warp.Warp-Stable", "com.mitchellh.ghostty",
    "net.kovidgoyal.kitty", "org.alacritty", "com.github.wez.wezterm", "com.microsoft.VSCode",
    "com.microsoft.VSCodeInsiders", "com.todesktop.230313mzl4w4u92", "dev.zed.Zed",
    "com.sublimetext.4", "com.panic.Nova", "com.barebones.bbedit", "com.apple.dt.Xcode",
    "com.jetbrains.intellij", "com.jetbrains.pycharm", "com.jetbrains.WebStorm",
    "com.apple.TextEdit",
  ]

  /// 设置里「用 App 打开」的列表（bundle id；没存过是只有终端）
  @MainActor static var openWithApps: [String] {
    UserDefaults.standard.stringArray(forKey: Prefs.finderOpenWithApps)
      ?? Prefs.finderOpenWithDefault
  }

  /// 「拷贝路径」之后刘海岛上那一句的小字：一个是路径（主目录写成 ~），几个是「N 个路径」
  static func copiedDetail(_ files: [URL]) -> String {
    files.count == 1
      ? (files[0].path(percentEncoded: false) as NSString).abbreviatingWithTildeInPath
      : String(localized: "\(files.count) 个路径")
  }

  /// 替身换成原身以后的几条（originals）
  struct Originals: Equatable {
    /// 和选中的一一对应：替身换成了原身，找不到原身的还是替身自己
    var files: [URL]
    /// 换成了原身的有几个
    var found = 0
    /// 没换成的那几个（替身自己）
    var lost: [URL] = []
    /// 没换成是因为没有读替身的授权
    var denied = false
  }

  /// 替身换成它的原身（issue #129：替身文件自己的路径在终端、编辑器里用不了）；符号链接照原样，它自己的路径哪儿都能用。
  /// 在主线程外：替身在桌面上时第一次要等用户点系统的授权框，在网络盘上可能读很久
  @concurrent static func originals(_ files: [URL]) async -> Originals {
    var result = Originals(files: files)
    for (index, file) in files.enumerated() {
      do {
        guard let target = try AppCatalog.aliasTarget(file.path(percentEncoded: false)) else {
          continue
        }
        result.files[index] = URL(filePath: target)
        result.found += 1
      } catch {
        result.lost.append(file)
        // 读不了时系统报的是「不能写」那个码（27.3 实测），两个都认
        let code = (error as? CocoaError)?.code
        if code == .fileReadNoPermission || code == .fileWriteNoPermission { result.denied = true }
      }
    }
    return result
  }

  /// 拷完刘海岛上那一句：换成了原身、还是只有替身自己的，要看得出来
  static func copiedTitle(_ result: Originals, shell: Bool) -> LocalizedStringResource {
    if result.lost.count == result.files.count { return "已拷贝替身自己的路径" }
    if !result.lost.isEmpty { return "已拷贝路径，有的是替身自己的" }
    if result.found == result.files.count { return "已拷贝原身的路径" }
    if result.found > 0 { return "已拷贝路径，替身换成了原身的" }
    return shell ? "已拷贝终端写法的路径" : "已拷贝路径"
  }

  @MainActor static func copyPaths(_ files: [URL], shell: Bool, island: Island?) async {
    let result = await originals(files)
    Paster.write(string: shell ? shellText(result.files) : pathText(result.files), record: true)
    // 拷贝是转一手交给本 App 做的，访达那边看不出成没成：说一声（同几家成熟产品拷完的提示）
    let title = copiedTitle(result, shell: shell)
    if result.lost.isEmpty {
      island?.show(title, detail: "\(copiedDetail(result.files))")
    } else {
      showLost(title, result, island: island)
    }
  }

  /// 有替身没换成：说为什么，没授权的带「去授权」
  @MainActor private static func showLost(
    _ title: LocalizedStringResource, _ result: Originals, island: Island?
  ) {
    let reason: LocalizedStringResource = result.denied ? "没有读这个文件夹的授权" : "找不到原身"
    island?.show(
      title, detail: reason, tone: .warning,
      actions: result.denied ? [.settings(for: .filesAndFolders)] : [])
  }

  /// 「在“X”中打开」：替身、符号链接都先换成它指着的那个，再看交什么。系统交给 App 时本来就会解开它们（27.3 实测），照替身、
  /// 链接自己的类型看就看错了：指着脚本的会直接交给终端去跑，指着文件夹的让编辑器打开了替身所在的那个（issue #129）
  @MainActor static func open(_ files: [URL], with app: URL, island: Island?) async {
    let result = await originals(files.map(followingLink))
    let found = result.files.filter { !result.lost.contains($0) }
    if !result.lost.isEmpty {
      showLost(found.isEmpty ? "没能打开" : "有的没能打开", result, island: island)
    }
    guard !found.isEmpty else { return }
    NSWorkspace.shared.open(
      targets(found, app: app), withApplicationAt: app, configuration: .init()
    ) { _, error in
      // 只记错误码：错误说明里带着路径
      if let error { Log.finderMenu.error("用 App 打开失败：\(Log.reason(error))") }
    }
  }

  /// 它自己是符号链接就换成指着的那个；只是在链接文件夹里面的照原样
  static func followingLink(_ file: URL) -> URL {
    let values = try? file.resourceValues(forKeys: [.isSymbolicLinkKey])
    return values?.isSymbolicLink == true ? file.resolvingSymlinksInPath() : file
  }

  /// 这几个（已经不是替身、链接）交给这个 App 时给哪些：按系统登记的类型看
  @MainActor static func targets(_ files: [URL], app: URL) -> [URL] {
    let same = { (other: URL) in other.standardizedFileURL == app.standardizedFileURL }
    return targets(
      files,
      isDirectory: { (try? $0.resourceValues(forKeys: [.isDirectoryKey]))?.isDirectory == true },
      opens: { NSWorkspace.shared.urlsForApplications(toOpen: $0).contains(where: same) },
      runs: { runs((try? $0.resourceValues(forKeys: [.contentTypeKey]))?.contentType) },
      appEdits: NSWorkspace.shared.urlsForApplications(toOpen: .plainText).contains(where: same))
  }

  // MARK: 发送方

  /// 发这个网址的是不是自家的访达扩展：苹果事件里带着发送方的审计令牌，按它找到那个进程、核对签名
  @MainActor static func fromOwnExtension(_ event: NSAppleEventDescriptor?) -> Bool {
    guard let id = Bundle.main.bundleIdentifier,
      let token = event?.attributeDescriptor(forKeyword: AEKeyword(keySenderAuditTokenAttr))?.data
    else { return false }
    return signed(auditToken: token, as: id + ".finder")
  }

  /// 这个审计令牌对应的进程是本团队签名、id 是 identifier 的
  static func signed(auditToken: Data, as identifier: String) -> Bool {
    LocalPeer.signed(auditToken: auditToken, as: identifier)
  }

  // MARK: 弹框

  /// 正在弹着：再来一次（框落在后面时用户又点了一回）不再弹第二个
  @MainActor private static var asking = false

  /// 弹一个框（自定义后缀、zip 的密码；扩展是后台进程，框在 App 里弹），focus 是一打开就能输入的那个框。照 FilePanel：
  /// macOS 27 上激活常被系统驳回、框会开在访达后面，所以框弹出来后提到 .modalPanel 这一层、拿到最前；关了把前台还给原来的
  /// App。已经弹着一个时是 nil
  @MainActor static func ask(_ alert: NSAlert, focus: NSView) -> NSApplication.ModalResponse? {
    guard !asking else { return nil }
    asking = true
    defer { asking = false }
    alert.window.initialFirstResponder = focus
    let me = NSRunningApplication.current.processIdentifier
    let front = NSWorkspace.shared.frontmostApplication
    let previous = front?.processIdentifier == me ? nil : front
    NSApp.activate()
    if !NSApp.isActive { NSApp.activate(ignoringOtherApps: true) }
    // runModal 开始之后再提层级（之前设的会被它改回去）；模态循环里排队的块在主线程上跑
    let window = alert.window
    RunLoop.main.perform(inModes: [.modalPanel]) {
      MainActor.assumeIsolated {
        window.level = .modalPanel
        window.orderFrontRegardless()
        window.makeKey()
      }
    }
    let response = alert.runModal()
    // 原来就是本 App 在前面（扩展唤起 App 时先激活了它）：框都是从访达右键来的，还给访达
    (previous
      ?? NSRunningApplication.runningApplications(withBundleIdentifier: "com.apple.finder").first)?
      .activate()
    return response
  }

  // MARK: 做

  /// App 收到网址（AppDelegate.application(_:open:)，发送方已经核对过）：认得出来就做，认不出来什么都不做
  /// 工具栏按钮交过来、要 App 去问访达的：items 是选中的那几样，folder 是前面那个窗口的文件夹（新建、粘贴这类），
  /// auto 是选中的、没选中就是这个文件夹（拷贝路径、在“X”中打开，同右键空白处）
  enum FinderScope: String {
    case items, folder, auto
  }

  /// 网址是不是要 App 去问访达的那种：scheme、host、凭证都对上，只有一个 finder、不带文件才算（凭证不对就不去读访达）
  static func finderScope(_ url: URL, scheme: String, key: String?) -> FinderScope? {
    guard url.scheme?.caseInsensitiveCompare(scheme) == .orderedSame, url.host() == host,
      let key, !key.isEmpty,
      let items = URLComponents(url: url, resolvingAgainstBaseURL: false)?.queryItems,
      items.filter({ $0.name == "key" }).map(\.value) == [key],
      !items.contains(where: { $0.name == "file" })
    else { return nil }
    let scopes = items.filter { $0.name == "finder" }.compactMap(\.value)
    return scopes.count == 1 ? FinderScope(rawValue: scopes[0]) : nil
  }

  /// 换上问到的文件：去掉 finder，后面接 file（和扩展交过来的写法一样，接着照常核对）
  /// blank：没选中东西，换上的是前面那个窗口的文件夹（右键脚本要分得清）
  static func withFiles(_ url: URL, _ paths: [String], blank: Bool = false) -> URL? {
    guard var components = URLComponents(url: url, resolvingAgainstBaseURL: false) else {
      return nil
    }
    components.queryItems =
      (components.queryItems ?? []).filter { $0.name != "finder" && $0.name != "file" }
      + (blank ? [URLQueryItem(name: "blank", value: "1")] : [])
      + paths.map { URLQueryItem(name: "file", value: $0) }
    return components.url
  }

  /// 问访达的 AppleScript：先给最前面那个访达窗口显示的文件夹（不用 insertion location：「最近使用」、搜索结果这类窗口它给的是
  /// 桌面，新建、粘贴会悄悄落到桌面上，评审；窗口显示的不是文件夹、没有窗口都是空的），再给选中的每一样，都是 POSIX 路径、
  /// 每个后面跟一个 NUL（名字里什么字都可能有，换行也是）。选中的超过 maxFiles 只回一句 tooManyMark（几万个时一个个拼要拼很久）；
  /// 拼字用 text item delimiters 一次接起来（一个个 & 是平方级的）
  static let finderScript = """
    tell application "Finder"
      set folderPath to ""
      if (count of Finder windows) is 0 then set folderPath to "\(noWindowMark)"
      try
        set folderPath to POSIX path of ((target of Finder window 1) as alias)
      end try
      set picked to selection as alias list
      if (count of picked) > \(maxFiles) then return "\(tooManyMark)"
      set paths to {}
      repeat with anItem in picked
        set end of paths to POSIX path of anItem
      end repeat
      set AppleScript's text item delimiters to (character id 0)
      return folderPath & (character id 0) & (paths as text) & (character id 0)
    end tell
    """

  /// 一个访达窗口都没开着时 finderScript 在文件夹那里写的（不是路径：不以 / 开头）
  static let noWindowMark = "kitty-no-window"
  /// 选中的太多时 finderScript 回的那一句
  static let tooManyMark = "kitty-too-many"

  /// 访达给的文件夹路径结尾带「/」（POSIX path 的写法），去掉（同右键拷出来的样子、同右键交过来的路径）；根目录留着
  static func plain(_ path: String) -> String {
    var path = path
    while path.count > 1, path.hasSuffix("/") { path.removeLast() }
    return path
  }

  /// 这一次正在问访达（系统的授权框开着时又点了一下：不再问第二遍、不做两遍）
  @MainActor private static var askingFinder = false

  /// osascript 的输出拆成文件夹（空的是 nil）和选中的，路径结尾的「/」去掉；结尾 osascript 自己加的换行去掉
  static func finderAnswer(_ output: String) -> FinderAnswer {
    var text = Substring(output)
    if text.hasSuffix("\n") { text = text.dropLast() }
    let parts = text.split(separator: "\0", omittingEmptySubsequences: false).map(String.init)
    guard let first = parts.first else { return (nil, [], true) }
    return (
      first.hasPrefix("/") ? plain(first) : nil,
      parts.dropFirst().filter { !$0.isEmpty }.map(plain), first != noWindowMark
    )
  }

  /// folder：前面那个窗口显示的文件夹（不是文件夹、没有窗口是 nil）；hasWindow：开着访达窗口
  typealias FinderAnswer = (folder: String?, selection: [String], hasWindow: Bool)

  /// 问访达选中了什么、前面那个窗口是哪个文件夹，按 scope 挑出文件，换上再照常做（见文件头「工具栏按钮」）
  @MainActor static func performAskingFinder(_ url: URL, scope: FinderScope, island: Island?) async
  {
    guard let answer = await askFinder(island: island) else { return }
    let paths: [String] =
      switch scope {
      case .items: answer.selection
      case .folder: answer.folder.map { [$0] } ?? []
      case .auto: answer.selection.isEmpty ? answer.folder.map { [$0] } ?? [] : answer.selection
      }
    guard !paths.isEmpty else {
      let reason: LocalizedStringResource =
        scope == .items ? "先在访达里选中文件，再点工具栏按钮" : "访达最前面的窗口不是一个文件夹"
      island?.show("这一项没做成", detail: reason, tone: .warning)
      return
    }
    guard paths.count <= maxFiles else {
      island?.show("一次最多 \(maxFiles) 项", detail: "少选一些再点", tone: .warning)
      return
    }
    guard let rebuilt = withFiles(url, paths, blank: scope == .auto && answer.selection.isEmpty)
    else { return }
    perform(rebuilt, island: island)
  }

  /// 问访达选中了什么、前面那个窗口是哪个文件夹（工具栏按钮、弹出的菜单）；没问成的岛上说原因，是 nil
  @MainActor static func askFinder(island: Island?) async -> FinderAnswer? {
    guard !askingFinder else { return nil }
    askingFinder = true
    defer { askingFinder = false }
    // 第一次时系统的授权框要等用户点：给足时间（苹果事件自己 2 分钟超时）
    guard
      let result = try? await Subprocess.run(
        "/usr/bin/osascript", ["-e", finderScript], captures: true, timeout: .seconds(150))
    else {
      island?.show("没能问访达选中了什么", tone: .error)
      return nil
    }
    // 到点被停掉（授权框一直没人点、访达卡住）：标准错误是空的，单独说
    if result.signaled {
      island?.show("访达一直没有回答", detail: "系统问要不要允许控制访达的话，点允许再试一次", tone: .warning)
      return nil
    }
    if result.output.hasPrefix(tooManyMark) {
      island?.show("一次最多 \(maxFiles) 项", detail: "少选一些再点", tone: .warning)
      return nil
    }
    guard result.status == 0 else {
      if result.error.contains("-1743") || result.error.contains("-1744") {
        island?.show(
          "没有控制访达的授权",
          detail: "要它才知道你在访达里选中了什么：在 系统设置 › \(Permissions.privacyPane) › 自动化 里打开",
          tone: .warning, actions: [.settings(for: .automation)])
      } else if !result.error.contains("-128") {
        island?.show(
          "没能问访达选中了什么", detail: "\(Island.excerpt(result.error))", tone: .error)
      }
      return nil
    }
    return finderAnswer(result.output)
  }

  @MainActor static func perform(_ url: URL, island: Island?) {
    // 工具栏按钮在访达不告诉扩展的位置点的：先问访达，换上文件再走下面
    if Feature.finderMenu.isOn,
      let scope = finderScope(
        url, scheme: Bundle.main.bundleIdentifier ?? "",
        key: UserDefaults.standard.string(forKey: Prefs.finderMenuKey))
    {
      Task { await performAskingFinder(url, scope: scope, island: island) }
      return
    }
    // 发送方已经核对过是自家扩展：认不出来多半是菜单弹出来之后设置改过（列表、开关），说一声（不只是什么都不做）
    guard Feature.finderMenu.isOn,
      let link = parse(
        url, scheme: Bundle.main.bundleIdentifier ?? "",
        key: UserDefaults.standard.string(forKey: Prefs.finderMenuKey), apps: openWithApps,
        folders: FileMoves.folders, isVolume: FileMoves.isExternalVolume),
      link.action.isAllowed
    else {
      island?.show("这一项没做成", detail: "设置刚改过的话，再右键一次", tone: .warning)
      return
    }
    link.run(island: island)
  }

  /// 做这一项（右键交过来、核对过的，或者自己弹出的菜单里点的）
  @MainActor func run(island: Island?) {
    let link = self
    let maxFiles = Self.maxFiles
    Log.finderMenu.info("右键：\(Log.caseName(link.action)) · \(link.files.count) 个")
    switch link.action {
    case .copyPaths(let shell):
      Task { await Self.copyPaths(link.files, shell: shell, island: island) }
    case .copyNames(let stem):
      let text = Self.nameText(link.files, stem: stem) {
        let values = try? $0.resourceValues(forKeys: [.isDirectoryKey, .isPackageKey])
        return values?.isDirectory == true && values?.isPackage != true
      }
      Paster.write(string: text, record: true)
      // 可选参数里的三目只有第一个分支抽得进目录（第 8b 批实测）：先放进不是可选的 let
      let detail: LocalizedStringResource =
        link.files.count == 1 ? "\(text)" : "\(link.files.count) 个名称"
      island?.show("已拷贝名称", detail: detail)
    case .tooMany:
      island?.show("一次最多 \(maxFiles) 项", detail: "少选一些再右键", tone: .warning)
    case .open(let id):
      guard let app = NSWorkspace.shared.urlForApplication(withBundleIdentifier: id) else {
        island?.show("找不到要打开的 App", detail: "它可能被删掉或挪走了", tone: .warning)
        return
      }
      let existing = link.files.filter { FileManager.default.fileExists(atPath: $0.path) }
      guard !existing.isEmpty else {
        island?.show("选中的东西不在了", detail: "可能刚被移走或删掉", tone: .warning)
        return
      }
      Task { await Self.open(existing, with: app, island: island) }
    case .newFile(let name, let mine):
      NewFile.create(template: name, mine: mine, in: link.files[0], island: island)
    case .customSuffix:
      NewFile.askSuffix(in: link.files[0], island: island)
    case .showTemplates:
      NewFile.showTemplates()
    case .newFromClipboard:
      NewFile.fromClipboard(in: link.files[0], island: island)
    case .transfer(let move, let folder?):
      FileMoves.transfer(link.files, to: folder, move: move, island: island)
    case .transfer(let move, nil):
      FileMoves.chooseAndTransfer(link.files, move: move, island: island)
    case .cut:
      FileMoves.cut(link.files, island: island)
    case .paste:
      FileMoves.paste(into: link.files[0], island: island)
    case .aliasToDesktop:
      FileMoves.aliasToDesktop(link.files, island: island)
    case .compress(let format):
      Archives.compress(link.files, format: format, island: island)
    case .compressWithOptions:
      Archives.compressWithOptions(link.files, island: island)
    case .extract(let choose):
      if choose {
        Archives.chooseAndExtract(link.files, island: island)
      } else {
        Archives.extract(link.files, island: island)
      }
    case .copyImageText:
      Self.copyImageText?(link.files)
    case .scanCodes:
      Self.scanCodes?(link.files)
    case .transcribe:
      Self.transcribe?(link.files)
    case .fixNames:
      NameRepair.fix(link.files, island: island)
    case .toggleHiddenFiles:
      FileFlags.toggleHiddenFiles(island: island)
    case .setHidden(let hidden):
      FileFlags.setHidden(link.files, hidden, island: island)
    case .setExtensionHidden(let hidden):
      FileFlags.setExtensionHidden(link.files, hidden, island: island)
    case .copyHash(let kind):
      FileHash.copy(link.files, kind: kind, island: island)
    case .erase:
      FileMoves.erase(link.files, island: island)
    case .customize:
      Self.customize?()
    // 翻译图中文字归翻译、钉到屏幕归截图：功能关着不做（扩展本来就不出，菜单弹出来之后才关的）
    case .translateImageText:
      guard Feature.translate.isOn else {
        island?.show("这一项没做成", detail: "「翻译」在 Kitty Tools 里关着", tone: .warning)
        return
      }
      Self.translateImageText?(link.files[0])
    case .pinImages:
      guard Feature.screenshot.isOn else {
        island?.show("这一项没做成", detail: "「截图」在 Kitty Tools 里关着", tone: .warning)
        return
      }
      Self.pinImages?(link.files)
    case .cleanUp(let byDate, let point):
      Task {
        await IconCleanup.run(
          folder: link.files[0], at: point, order: byDate ? .date : .name, island: island)
      }
    case .script(let path, let blank):
      guard Feature.launcher.isOn, AppDelegate.scriptsOn else {
        island?.show("这一项没做成", detail: "「脚本命令」在 Kitty Tools 里关着", tone: .warning)
        return
      }
      Self.runScript?(path, link.files, blank)
    }
  }
}
