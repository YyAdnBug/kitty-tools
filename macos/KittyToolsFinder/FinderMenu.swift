// 访达扩展（第十一族「访达右键」，2026-11-08 拍板，PLAN §10「访达右键」）：在访达的右键菜单第一层加几项。
// - 选中文件 / 文件夹右键：「拷贝路径」「拷贝名称」、「拷贝图中文字」（选中的都是图片时）、「识别二维码」（同上，默认不显示，issue #109）、「翻译图中文字」（只选中一张图、「翻译」开着时）、
//   「钉到屏幕」（选中的都是图片、「截图」开着时，2026-12-09 E1 E2）、设置里选的每个 App 一项「在“X”中打开」（默认只有终端；叫法照访达
//   自己的「在“照片”中打开」）、「移动到 ▸」「复制到 ▸」（常用文件夹 + 插着的 U 盘和外接盘（12-09 D1）+ 选择文件夹…）、「剪切」、「压缩为 ▸」（ZIP、7Z、TAR.GZ、
//   其他格式和选项…——App 弹面板）、
//   「解压到这里」（选中的都是压缩包时）、「修复乱码文件名」（选中的有名字像乱码、还原得出来的时候）、「隐藏」/「取消隐藏」、
//   「隐藏扩展名」/「显示扩展名」（看选中的现在是什么样；读不到就当没隐藏）、「拷贝哈希 ▸」（选中的都是文件时）、
//   「发送替身到桌面」、「彻底删除…」（App 那边先问）。
//   按住 ⌥ 右键时「拷贝路径」「拷贝名称」换成终端写法、不带扩展名，「解压到这里」换成「解压到…」；「移动到」「复制到」里这次用不上的文件夹变灰，后面接最近
//   用「选择文件夹…」选过的。侧边栏右键当空白处。点不成的（列表变了、一次超过上限）交给 App 在刘海岛上说原因。
// - 文件夹空白处右键：最前面「新建文件 ▸」（自带五种、模板文件夹里放的每个文件、「自定义后缀…」、「打开模板文件夹」），
//   「从剪贴板新建」（剪贴板里的图存成 PNG、文字存成 .txt，App 看剪贴板）；剪切过、剪贴板还没换过时多一项「粘贴 N 项」
//   （选中的是一个文件夹时右键它也有「粘贴 N 项到这个文件夹」），然后「拷贝路径」「在“X”中打开」「切换隐藏文件」，对着的是这个文件夹；
//   「吸附到网格并整理」（2026-12-18，按住 ⌥ 是按修改日期）：访达不告诉扩展窗口是什么视图，列表 / 分栏 / 画廊视图里也出，App 那边说；
//   侧边栏右键不出。别的 App 的「打开」「存储」面板里也出这份菜单，那里不出「新建文件」「切换隐藏文件」和这一项（inPanel）。右键那一刻的鼠标位置一起交过去（App 认是桌面还是哪一扇窗口，见 App 的 IconCleanup）。
// 每一项放哪由设置定（2026-12-09「访达右键下一版」A1–A4；App 的 FinderMenuItem）：第一层 / 收进最后一项「Kitty Tools ▸」/ 不显示。
// 默认第一层是按类型才出的那一项（排最前）和新建文件、拷贝路径、移动到、压缩为，其余收进去；「Kitty Tools ▸」末尾「自定菜单…」打开设置。
// - 访达工具栏按钮「Kitty Tools」（2026-11-17 拍板 A1；用户在 访达 › 显示 › 自定工具栏… 里拖上去，系统不让替他放）：有选中的
//   同右键选中的东西，没选中同右键空白处。iCloud 云盘（包括同步的桌面、文稿）、网盘这类文件提供程序管的文件夹里系统不给扩展
//   右键项，工具栏按钮却在；那里访达不告诉扩展选中了什么、在哪个文件夹（苹果文档：扩展管不到的位置 selectedItemURLs /
//   targetedURL 是 nil），菜单照全的列（blind：按类型才出的几项也列上，App 那边会说不合适），点了交过去的网址不带文件、带
//   finder=items / folder / auto，App 自己问访达（要「控制访达」的授权，第一次用时系统问；App 的 FinderLink 文件头）。
// 默认开关照 2026-11-08 右键扩充拍板 A2，默认放哪照 2026-12-09 A2。
// 扩展只画菜单、不碰文件（拍板 C2）：点了用 App 自己的网址把动作交给常驻菜单栏的 Kitty Tools，
// <App 的 bundle id>://finder?do=<动作>&key=<凭证>&…&file=/a，App 那边是 FinderLink（网址的写法在那边的文件头）；
// App 被退出了的话网址会把它打开。凭证、开关、「用 App 打开」的列表从 App 的偏好里读，模板文件夹只为列菜单读一下
// （Finder.entitlements 的两条只读例外，没有别的）；功能关着（或者 App 还没生成凭证）时一项都不加。
// 图标：每一项都带（没图标的项文字会和带图标的错开一截）。设置里关掉「菜单里显示图标」（App 的 Prefs.finderMenuIcons，issue #85）时
// 交出去之前整棵菜单的图标都去掉（withoutIcons）：macOS 15 上访达自己的项没有图标，这样字就齐了。
// 交给访达的图一律先画成 16 pt 的 1x / 2x 小位图、按名字缓存（icon）：
// NSWorkspace 给的文件 / App 图标带着 32 种尺寸，菜单项跨进程交给访达时整个编过去——一个 App 图标 72 MB、一个文件夹图标 36 MB，
// 编一次 20–90 ms（2026-11-08 实测，右键菜单出来慢的根源）；小位图约 10 KB。扩展一起来就把菜单搭一遍（warmUp），
// 符号字体、App 的位置这些第一次要几十毫秒的先备好。我们自己的每一项都是彩色方块里一个白色符号（tile，
// 2026-11-08 用户在三种样子里选的；颜色按类分，见 Tint），「在“X”中打开」、常用文件夹、新建文件的类型用它们自己的图标。
// 拷贝路径、新建文件的符号是自己画的（icons/finder/，swift icons/build-icons.swift finder 生成到本 target 的 Assets.xcassets）。
// 看所有位置（directoryURLs 是根目录和每个挂着的卷，见 watchVolumes）；拿不到对着什么、废纸篓的空白处不出菜单；iCloud 云盘、网盘这类文件提供程序管的文件夹里系统不给扩展菜单。
// 要用户在 系统设置 › 通用 › 登录项与扩展 里打开它（App 设置 › 访达右键 有「去打开…」）。
// 菜单文字（多语言第 8b 批）：本 target 自己一份 String Catalog（Localizable.xcstrings），跟 App 的界面语言——App 在
// 设置 › 通用「语言」里选了的就用它（读 App 偏好里的 AppleLanguages，只读），没选跟系统；只有简体中文和英文两份字（text）。
// ponytail: 这个 target 用 Swift 5 语言模式（Config/Finder.xcconfig），FinderSync 加上并发标注后改回 6。

import AppKit
import FinderSync
import Security
import UniformTypeIdentifiers
import os

/// 交给 App 失败这类记一笔（扩展没有界面，Console 里按 subsystem 看）
private let log = Logger(subsystem: "com.yy.kitty-tools.native", category: "finder")

/// 名字像不像乱码、还原成什么：App 的 NameRepair 原样抄过来（FinderLinkTests 逐字比对 BEGIN / END 之间）
// BEGIN NameRepair
nonisolated enum NameRepair {
  /// 名字像乱码、能还原成中日韩文字时给出还原后的名字；不像、还原不了是 nil
  static func repair(_ name: String) -> String? {
    let name = name.precomposedStringWithCanonicalMapping
    guard !name.unicodeScalars.contains(where: isCJK) else { return nil }
    var runs: [Int] = []
    var current = 0
    for scalar in name.unicodeScalars {
      if scalar.isASCII {
        if current > 0 { runs.append(current) }
        current = 0
      } else {
        current += 1
      }
    }
    if current > 0 { runs.append(current) }
    for (wrong, right, unit) in tries
    where runs.contains(where: { $0 >= 2 * unit }) && runs.allSatisfy({ $0 % unit == 0 }) {
      guard let bytes = name.data(using: wrong),
        right == .utf8 || String(data: bytes, encoding: .utf8) == nil,
        let fixed = String(data: bytes, encoding: right), fixed != name, looksRight(fixed)
      else { continue }
      return fixed
    }
    return nil
  }

  /// 还原出来的像样：有中日韩文字，非 ASCII 的全是中日韩文字和全角符号，没有控制字符、/、:
  private static func looksRight(_ name: String) -> Bool {
    let scalars = name.unicodeScalars
    return scalars.contains(where: isCJK)
      && scalars.allSatisfy { $0.isASCII ? $0.value >= 0x20 && $0 != "/" && $0 != ":" : isCJK($0) }
  }

  /// 中日韩文字、假名、谚文、中日韩标点、全角符号
  private static func isCJK(_ scalar: Unicode.Scalar) -> Bool {
    switch scalar.value {
    case 0x3000...0x303F, 0x3040...0x30FF, 0x3400...0x4DBF, 0x4E00...0x9FFF, 0xAC00...0xD7AF,
      0xF900...0xFAFF, 0xFF00...0xFFEF, 0x20000...0x2FA1F:
      true
    default: false
    }
  }

  private static func encoding(_ cf: CFStringEncodings) -> String.Encoding {
    String.Encoding(
      rawValue: CFStringConvertEncodingToNSStringEncoding(CFStringEncoding(cf.rawValue)))
  }

  /// 依次试：（被当成的错编码，本来的编码，一个字几个错字）。UTF-8 校验更严，先试；中文这一路按 GB2312（EUC-CN）读
  private static let tries: [(String.Encoding, String.Encoding, Int)] = {
    let gb2312 = encoding(.EUC_CN)
    let cp437 = encoding(.dosLatinUS)
    return [
      (.windowsCP1252, .utf8, 3), (.isoLatin1, .utf8, 3), (.macOSRoman, .utf8, 3),
      (cp437, gb2312, 2), (.macOSRoman, gb2312, 2), (.windowsCP1252, gb2312, 2),
      (.isoLatin1, gb2312, 2),
    ]
  }()
}
// END NameRepair

// BEGIN ScriptScope（抄的 App 的 FinderMenu/FinderScripts.swift，逐字一样，FinderLinkTests 比对）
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

final class FinderMenu: FIFinderSync {
  /// App 的 id：扩展的 id 是 App 的 id 加 .finder（Debug、Release 各认各的），App 拿它当网址的 scheme
  private static let appID =
    (Bundle.main.bundleIdentifier.map { ($0 as NSString).deletingPathExtension })
    ?? "com.yy.kitty-tools.native"

  /// App 的偏好（只读例外）。ponytail: 下面三个键名和默认值、网址的写法、maxFiles 抄的 App 的 Feature.finderMenu.prefsKey
  /// （defaultOn 是关）、Prefs.finderMenuKey、Prefs.finderOpenWithApps、FinderLink，那边改了这里跟着改（FinderLinkTests 读这个文件比对）
  private static let appDefaults = UserDefaults(suiteName: appID)

  /// 功能开着、App 生成过凭证才出菜单
  private static var key: String? {
    guard let defaults = appDefaults, defaults.bool(forKey: "feature.finderMenu") else {
      return nil
    }
    return defaults.string(forKey: "finderMenuKey").flatMap { $0.isEmpty ? nil : $0 }
  }

  /// 某一项开没开（App 的 FinderMenuItem：键「finderMenu<名字>」；注册的默认值不在偏好文件里、扩展读不到，没存过就用
  /// 这里抄的默认值 on，FinderLinkTests 读这个文件比对）
  private static func shows(_ key: String, default on: Bool) -> Bool {
    appDefaults?.object(forKey: key) as? Bool ?? on
  }

  /// 关掉「菜单里显示图标」时（App 的 Prefs.finderMenuIcons，没存过 = 带）：每一层的图标都去掉——同一个菜单里有的带有的不带，
  /// 字会错开（见文件头），所以子菜单里的文件夹、App、文件类型的图标也不留。搭菜单照旧带图标（warmUp 备好的缓存不动），
  /// 交给访达之前才去掉；工具栏按钮自己的图不在菜单里
  @discardableResult private static func withoutIcons(_ menu: NSMenu) -> NSMenu {
    guard !shows("finderMenuIcons", default: true) else { return menu }
    for item in menu.items {
      item.image = nil
      if let submenu = item.submenu { withoutIcons(submenu) }
    }
    return menu
  }

  /// 真的主目录（沙盒里 FileManager / ~ 给的是容器）
  private static var home: String? {
    getpwuid(getuid())?.pointee.pw_dir.map { String(cString: $0) }
  }

  /// 「移动到」「复制到」子菜单里列的：常用文件夹（App 的 Prefs.finderTransferFolders，~ 开头的写法），后面接最近用
  /// 「选择文件夹…」选过的（Prefs.finderRecentFolders，最多 3 个，常用里有的不重复列）。ponytail: 键名和默认值抄的 App 那边，
  /// 去重和条数同 App 的 FileMoves.folders
  private static var transferFolders: [URL] {
    guard let home else { return [] }
    let expand = { (path: String) in
      path == "~" || path.hasPrefix("~/") ? home + path.dropFirst() : path
    }
    let favorites =
      (appDefaults?.stringArray(forKey: "finderTransferFolders")
      ?? ["~/Desktop", "~/Documents", "~/Downloads"]).map(expand)
    let recent = (appDefaults?.stringArray(forKey: "finderRecentFolders") ?? []).map(expand)
      .filter { !favorites.contains($0) }.prefix(3)
    return (favorites + recent).map { URL(filePath: $0, directoryHint: .isDirectory) }
  }

  /// 插着的 U 盘、外接盘（2026-12-09「访达右键下一版」D1，接在「移动到」「复制到」的常用文件夹后面）：挂上、推出、改名时
  /// 跟着换（watchVolumes），不在右键时现查（卡住的网络盘不拖慢右键）
  private static var externalVolumes: [URL] = []

  /// 「移动到」「复制到」子菜单里一项一项列的：常用文件夹、最近选过的、外接盘（点的时候按序号对回来）。常用 / 最近里
  /// 已经有这块盘的根就不再列一遍
  private static var transferTargets: [URL] {
    let folders = transferFolders
    let listed = Set(folders.map(plain))
    return folders + externalVolumes.filter { !listed.contains(plain($0)) }
  }

  /// 剪切了、剪贴板还没换过的有几样（App 的 FileMoves.cut 记的；剪贴板换过了就不列「粘贴」，同 Windows）
  private static var cutCount: Int {
    guard let defaults = appDefaults,
      defaults.object(forKey: "finderCutChange") as? Int == NSPasteboard.general.changeCount
    else { return 0 }
    return defaults.integer(forKey: "finderCutCount")
  }

  /// 「移动到」「复制到」子菜单里「选择文件夹…」的 tag
  private static let chooseTag = 999

  /// 这份菜单是工具栏按钮在访达不告诉扩展的位置弹的（见文件头）：点了交过去的网址带 finder=…、不带文件。
  /// 每次搭菜单都重设，点的总是最后搭的那一份（菜单一次只开一个）
  private static var blind = false

  /// 这份菜单是侧边栏右键弹的（当空白处，对着的是那一项；「吸附到网格并整理」不出：整理的是窗口里的图标）
  private static var sidebar = false

  /// 右键那一刻鼠标在哪（屏幕坐标，主屏左上角是原点、往下是正，同访达脚本里窗口的 bounds）：「吸附到网格并整理」交给 App
  /// 认是桌面还是哪一扇窗口。点菜单项时鼠标在菜单上，所以搭菜单时记
  private static var clickPoint: CGPoint?

  /// 这份菜单是别的 App 的「打开」「存储」面板里弹的（系统在那里也出访达扩展的菜单）：「新建文件」「切换隐藏文件」「吸附到
  /// 网格并整理」不出——做完要把访达叫到前面，面板里看着「桌面」时整理的是真的桌面（App 只认访达的窗口）
  private static var inPanel = false

  /// 指针点得到的那扇窗口是不是别的 App 的。windowNumber 自己跳过点得穿的窗口（程序坞那扇盖满全屏的）；桌面、菜单栏、
  /// 程序坞不在普通窗口的层级里，都当访达。只读窗口是谁的、在哪一层，沙盒里能用、不要授权（27.3 实测约 0.2 ms）。
  /// 用键盘叫出来的菜单（⌃↩）指针不在菜单对着的地方，当访达
  private static func isInPanel() -> Bool {
    let ago = {
      CGEventSource.secondsSinceLastEventType(.combinedSessionState, eventType: $0)
    }
    guard min(ago(.rightMouseDown), ago(.leftMouseDown)) <= ago(.keyDown) else { return false }
    let number = NSWindow.windowNumber(at: NSEvent.mouseLocation, belowWindowWithWindowNumber: 0)
    guard number > 0,
      let window =
        (CGWindowListCopyWindowInfo(.optionIncludingWindow, CGWindowID(number))
        as? [[String: Any]])?.first,
      let layer = window[kCGWindowLayer as String] as? Int,
      (NSWindow.Level.normal.rawValue...NSWindow.Level.modalPanel.rawValue).contains(layer),
      let owner = window[kCGWindowOwnerPID as String] as? pid_t
    else { return false }
    return NSRunningApplication(processIdentifier: owner)?.bundleIdentifier != "com.apple.finder"
  }

  /// 记下右键那一刻的鼠标位置（见 clickPoint）
  private static func noteClickPoint() {
    let mouse = NSEvent.mouseLocation
    clickPoint = NSScreen.screens.first.map { CGPoint(x: mouse.x, y: $0.frame.maxY - mouse.y) }
  }

  /// 一次最多交这么多个：再多 App 不认，这里先响一声
  private static let maxFiles = 2000

  /// 包着这个扩展的 App（…/Kitty Tools.app/Contents/PlugIns/KittyToolsFinder.appex 往上三级）：网址直接投给它，不让
  /// LaunchServices 按 scheme 去找——别的 App 也能声明同一个 scheme，机器上也可能有好几份（挂着的 DMG、构建目录里的）
  private static let appURL = Bundle.main.bundleURL.deletingLastPathComponent()
    .deletingLastPathComponent().deletingLastPathComponent()

  /// 随 App 的五个模板：id 就是扩展名，点了交给 App 的是它（ponytail: 抄的 App 的 NewFile.builtIn，文件在 App 包里，
  /// 扩展只列名字）
  private static let builtIn = ["txt", "md", "docx", "xlsx", "pptx"]

  /// 自带模板在菜单里的名字（App 那边建出来的文件名用同样几个字：NewFile.fileName）
  private static func builtInTitle(_ id: String) -> String {
    switch id {
    case "txt": text("文本文件")
    case "docx": text("Word 文档")
    case "xlsx": text("Excel 表格")
    case "pptx": text("PPT 演示文稿")
    case "md": "Markdown"
    default: id
    }
  }

  /// 这一份菜单用哪种语言（搭菜单时定下，见 build）
  private static var locale = Locale(identifier: "zh-Hans")

  /// 同 App 的 InterfaceLanguage：App 自己选了语言时，它偏好域里的 AppleLanguages 就是那一种；没选时同一个键读到的是系统的
  /// 语言列表（读不到就按扩展自己的）。只有简体中文和英文两份字：不是英文的都是中文（繁体也落回简体，同 App）
  private static var preferredLocale: Locale {
    let picked = Bundle.preferredLocalizations(
      from: Bundle.main.localizations,
      forPreferences: appDefaults?.stringArray(forKey: "AppleLanguages"))
    return Locale(identifier: picked.first?.hasPrefix("en") == true ? "en" : "zh-Hans")
  }

  /// 菜单上的一段字：按这一份菜单的语言从本 target 的目录里取
  private static func text(_ resource: LocalizedStringResource, in locale: Locale = locale)
    -> String
  {
    var resource = resource
    resource.locale = locale
    return String(localized: resource)
  }

  /// 用户的模板文件夹：App 数据目录里的「新建文件模板」（ponytail: 抄的 NewFile.folderName）。沙盒里 FileManager 给的
  /// home 是容器，这里要真的 home
  private static var templatesFolder: URL? {
    guard let home = getpwuid(getuid())?.pointee.pw_dir else { return nil }
    return URL(filePath: String(cString: home))
      .appending(path: "Library/Application Support/\(appID)/新建文件模板", directoryHint: .isDirectory)
  }

  /// 模板文件夹里的（隐藏文件不算），按名字排
  private static var myTemplates: [URL] {
    guard let folder = templatesFolder else { return [] }
    return
      ((try? FileManager.default.contentsOfDirectory(
        at: folder, includingPropertiesForKeys: nil, options: .skipsHiddenFiles)) ?? [])
      .sorted {
        $0.lastPathComponent.localizedStandardCompare($1.lastPathComponent) == .orderedAscending
      }
  }

  /// 模板文件夹里的那几项 tag 从这里起
  private static let mineTag = 100

  /// 「拷贝哈希 ▸」的几种（tag 是序号；ponytail: 抄的 App 的 FileHash.Kind，FinderLinkTests 比对）
  private static let hashes = [("sha256", "SHA-256"), ("md5", "MD5"), ("sha1", "SHA-1")]

  /// 「解压到这里」认的扩展名（ponytail: 抄的 App 的 Archives.suffixes，FinderLinkTests 比对）
  private static let archiveSuffixes = [
    ".zip", ".7z", ".tar", ".tar.gz", ".tgz", ".tar.xz", ".txz", ".tar.bz2", ".tbz", ".tbz2", ".gz",
    ".bz2", ".rar", ".tar.lzma", ".tlz", ".tar.lz", ".tar.z", ".taz", ".cpio", ".cpgz", ".xar",
    ".xz", ".z", ".lz", ".lzma", ".aar", ".iso", ".dmg", ".cdr",
  ]

  private static func isArchive(_ url: URL) -> Bool {
    let name = url.lastPathComponent.lowercased()
    return archiveSuffixes.contains { name.hasSuffix($0) && name.count > $0.count }
  }

  /// 设置里选的 App（bundle id，这台 Mac 上找得到的）。找过的记着（问一次 LaunchServices 要几毫秒），App 被删了再找
  private static var openWithApps: [(id: String, url: URL)] {
    (appDefaults?.stringArray(forKey: "finderOpenWithApps") ?? ["com.apple.Terminal"])
      .compactMap { id in
        if let url = appURLs[id], FileManager.default.fileExists(atPath: url.path) {
          return (id, url)
        }
        let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: id)
        appURLs[id] = url
        return url.map { (id, $0) }
      }
  }
  private static var appURLs: [String: URL] = [:]

  /// App 写给这里的右键脚本（App 的 FinderScript：path、title、icon、when）；启动器、脚本命令关着时没有
  private static var scripts: [(path: String, title: String, icon: String?, when: [String])] {
    guard featureOn("feature.launcher"), shows("launcherScripts", default: true) else { return [] }
    return (appDefaults?.array(forKey: "finderScripts") as? [[String: Any]] ?? []).compactMap {
      guard let path = $0["path"] as? String, let title = $0["title"] as? String,
        let when = $0["when"] as? [String]
      else { return nil }
      return (path, title, $0["icon"] as? String, when)
    }
  }

  /// 脚本的图标：SF 符号画成方块，emoji 直接画，没写、不认识的是终端那个
  private static func scriptIcon(_ name: String?) -> NSImage? {
    guard let name else { return tile("terminal.fill", color: Tint.hide) }
    if let symbol = tile(name, color: Tint.hide) { return symbol }
    guard name.unicodeScalars.contains(where: { $0.value >= 0x2100 }) else {
      return tile("terminal.fill", color: Tint.hide)
    }
    return icon("emoji:" + name) {
      let size = NSSize(width: 16, height: 16)
      let art = NSImage(size: size, flipped: false) { rect in
        let text = NSAttributedString(
          string: name, attributes: [.font: NSFont.systemFont(ofSize: 13)])
        let box = text.size()
        text.draw(at: NSPoint(x: (rect.width - box.width) / 2, y: (rect.height - box.height) / 2))
        return true
      }
      return bitmap(art, size: size, template: false)
    }
  }

  override init() {
    super.init()
    Self.watchVolumes()
    Task { @MainActor in Self.warmUp() }
  }

  private static var watching = false

  /// 看的位置：根目录和每个挂着的卷的根，挂上、推出时跟着换。只看 / 和 /Volumes 不行：访达不跨卷往下认，U 盘、磁盘映像、
  /// 网络盘上就没有菜单（2026-12-21 改成那样，12-25 改回来）。被看着的根在侧边栏里画的是扩展所属 App 的图标，所以 App 的
  /// Info.plist 里另给了外接盘的符号（CFBundleSymbolName）。
  /// 推出的那块从通知里认、主动去掉：那一刻系统可能还列着它，照着再交一遍等于没变，访达自己已经不看它了，再插回来就没有菜单。
  /// 改名时不重新交：访达自己跟着改名的卷走，那一刻系统列的还是旧名字，交过去反而丢菜单；只把「移动到」里那块换成新名字
  private static func watchVolumes() {
    let update = { (ejected: URL?) in
      let volumes =
        (FileManager.default.mountedVolumeURLs(
          includingResourceValuesForKeys: nil, options: [.skipHiddenVolumes]) ?? [])
        .filter { volume in ejected.map { plain($0) != plain(volume) } ?? true }
      FIFinderSyncController.default().directoryURLs = Set([URL(filePath: "/")] + volumes)
      // 外接盘：只问本地的卷（网络盘服务器卡住时去问它会一直等，扩展跟着起不来、右键出不来），条件同 App 的
      // FileMoves.isExternalVolume：不是启动盘、能推出、本地、写得了、访达里看得见，而且答得上来是不是内置的（磁盘映像答不上来）
      let local = localMountPoints()
      let keys: Set<URLResourceKey> = [
        .volumeIsRootFileSystemKey, .volumeIsEjectableKey, .volumeIsInternalKey, .volumeIsLocalKey,
        .volumeIsReadOnlyKey, .volumeIsBrowsableKey,
      ]
      externalVolumes = volumes.filter { url in
        guard local.contains(plain(url)) else { return false }
        let v = try? url.resourceValues(forKeys: keys)
        return v?.volumeIsRootFileSystem != true && v?.volumeIsEjectable == true
          && v?.volumeIsInternal != nil && v?.volumeIsLocal == true
          && v?.volumeIsReadOnly != true && v?.volumeIsBrowsable == true
      }
    }
    update(nil)
    guard !watching else { return }
    watching = true
    let center = NSWorkspace.shared.notificationCenter
    center.addObserver(forName: NSWorkspace.didMountNotification, object: nil, queue: .main) { _ in
      update(nil)
    }
    center.addObserver(forName: NSWorkspace.didUnmountNotification, object: nil, queue: .main) {
      update($0.userInfo?[NSWorkspace.volumeURLUserInfoKey] as? URL)
    }
    center.addObserver(
      forName: NSWorkspace.didRenameVolumeNotification, object: nil, queue: .main
    ) {
      guard let old = $0.userInfo?[NSWorkspace.oldVolumeURLUserInfoKey] as? URL,
        let new = $0.userInfo?[NSWorkspace.volumeURLUserInfoKey] as? URL
      else { return }
      externalVolumes = externalVolumes.map { plain($0) == plain(old) ? new : $0 }
    }
  }

  /// 本地卷的挂载点（比路径用的写法 plain）：getfsstat 带 MNT_NOWAIT，用内核记着的，不去问卷本身——卡住的网络盘不会把扩展拖住
  private static func localMountPoints() -> Set<String> {
    let count = getfsstat(nil, 0, MNT_NOWAIT)
    guard count > 0 else { return [] }
    var mounts: [statfs] = Array(repeating: .init(), count: Int(count))
    let size = Int32(MemoryLayout<statfs>.stride * mounts.count)
    let got = mounts.withUnsafeMutableBufferPointer { getfsstat($0.baseAddress, size, MNT_NOWAIT) }
    guard got > 0 else { return [] }
    var points = Set<String>()
    for mount in mounts.prefix(Int(got)) where mount.f_flags & UInt32(MNT_LOCAL) != 0 {
      points.insert(plain(URL(filePath: mountPath(mount), directoryHint: .isDirectory)))
    }
    return points
  }

  /// 挂载点的路径（statfs 里那个定长的 C 字符串）
  private static func mountPath(_ mount: statfs) -> String {
    var name = mount.f_mntonname
    return withUnsafeBytes(of: &name) { bytes in
      String(decoding: bytes.prefix { $0 != 0 }, as: UTF8.self)
    }
  }

  /// 扩展刚起来：把两种菜单各搭一遍（不交出去），第一次右键时图标、符号字体、App 的位置都已经备好
  private static func warmUp() {
    _ = build(container: 0, selected: [])
    _ = build(container: containerTag, selected: [])
  }

  // 工具栏按钮：名字、悬停时的说明、图（模板图，系统按工具栏的样子上色）
  override var toolbarItemName: String { "Kitty Tools" }

  // 这两个访达在 XPC 的线程上要（-[FIFinderSyncExtension begin]，2026-12-15 崩溃报告），同时主线程可能正在 warmUp：
  // 都不碰搭菜单用的那几个静态变量（locale、icons）——两个线程一起写同一个字典，扩展当场闪退
  override var toolbarItemToolTip: String {
    Self.text("Kitty Tools：对选中的东西，或者这个文件夹", in: Self.preferredLocale)
  }

  override var toolbarItemImage: NSImage { Self.toolbarImage }

  /// 同别的交给访达的图：先画成小位图（见文件头），模板图（系统按工具栏的样子上色）。静态 let 只初始化一次、线程安全
  private static let toolbarImage: NSImage = {
    guard
      let symbol = NSImage(systemSymbolName: "pawprint", accessibilityDescription: "Kitty Tools")?
        .withSymbolConfiguration(.init(pointSize: 14, weight: .regular))
    else { return NSImage() }
    let size = NSSize(width: 18, height: 18)
    let art = NSImage(size: size, flipped: false) { rect in
      let glyph = symbol.size
      symbol.draw(
        in: NSRect(
          x: (rect.width - glyph.width) / 2, y: (rect.height - glyph.height) / 2,
          width: glyph.width, height: glyph.height))
      return true
    }
    return bitmap(art, size: size, template: true)
  }()

  /// 工具栏按钮的菜单（见文件头）：功能关着时一行灰字说明（不然点了什么都没有）；不套「Kitty Tools ▸」（本来就在按钮里），
  /// 收进去的那几项接在后面
  private static func toolbarMenu() -> NSMenu {
    locale = preferredLocale
    blind = false
    sidebar = false
    inPanel = false
    noteClickPoint()
    guard key != nil else {
      let menu = NSMenu()
      menu.addItem(withTitle: text("访达右键在 Kitty Tools 里关着"), action: nil, keyEquivalent: "")
      return menu
    }
    let controller = FIFinderSyncController.default()
    let selected = controller.selectedItemURLs() ?? []
    let menu: NSMenu
    if !selected.isEmpty {
      menu = build(container: 0, selected: selected, flat: true)
    } else if let target = controller.targetedURL() {
      guard !inTrash(target) else {
        let menu = NSMenu()
        menu.addItem(withTitle: text("废纸篓里没有这些项"), action: nil, keyEquivalent: "")
        return menu
      }
      menu = build(container: containerTag, selected: [], flat: true)
    } else {
      blind = true
      menu = build(container: 0, selected: [], flat: true)
    }
    // 设置里把这几项都关了：说一声（不然点开是空的）
    if menu.items.isEmpty {
      menu.addItem(withTitle: text("访达右键里的项都关着"), action: nil, keyEquivalent: "")
    }
    return withoutIcons(menu)
  }

  // 访达在主线程上要菜单、点菜单项
  override func menu(for menuKind: FIMenuKind) -> NSMenu? {
    if menuKind == .toolbarItemMenu { return Self.toolbarMenu() }
    Self.blind = false
    Self.sidebar = menuKind == .contextualMenuForSidebar
    Self.noteClickPoint()
    guard Self.key != nil else { return nil }
    Self.inPanel = Self.isInPanel()
    // 空白处右键对着的是这个文件夹：记在每一项的 tag 里（菜单项要跨进程交给访达，只有 tag 带得回来）。
    // 不能点的时候再看「有没有选中的」：窗口里选着文件、却在空白处右键时，选中的那几样还在
    let container: Int
    switch menuKind {
    case .contextualMenuForItems: container = 0
    // 侧边栏右键当空白处：对着的是那一项（targetedURL）
    case .contextualMenuForContainer, .contextualMenuForSidebar: container = Self.containerTag
    default: return nil
    }
    let clock = ContinuousClock()
    let start = clock.now
    // 拿不到对着什么（搜索结果、「最近使用」的空白处这类）就不出菜单：出了点了也没反应。废纸篓的空白处也不出
    // （新建、粘贴到废纸篓里没意义）
    let controller = FIFinderSyncController.default()
    let selected = container == 0 ? controller.selectedItemURLs() ?? [] : []
    if container == 0 {
      guard !selected.isEmpty else { return nil }
    } else {
      guard let target = controller.targetedURL(), !Self.inTrash(target) else { return nil }
    }
    let menu = Self.build(container: container, selected: selected)
    // 手测量耗时：log stream --level debug --predicate 'subsystem == "com.yy.kitty-tools.native"'
    let elapsed = (clock.now - start) / .milliseconds(1)
    log.debug("菜单搭好用了 \(elapsed, format: .fixed(precision: 1)) ms")
    return menu.items.isEmpty ? nil : Self.withoutIcons(menu)
  }

  /// 是文件夹、不是 App 这类包（只看路径的写法和扩展名，不碰文件）
  private static func isFolder(_ url: URL) -> Bool {
    url.hasDirectoryPath
      && UTType(filenameExtension: url.pathExtension).map { $0.conforms(to: .package) } != true
  }

  /// 选中东西时新建在哪：选中一个文件夹（不算 App 这类包）就是它里面，别的是第一个所在的文件夹
  private static func besideFolder(of selected: [URL]) -> URL? {
    if selected.count == 1, isFolder(selected[0]) { return selected[0] }
    return selected.first?.deletingLastPathComponent()
  }

  /// 是音频或视频（只看扩展名，不碰文件）。nonisolated：交给 allSatisfy 的函数引用不在主线程隔离里（第七轮体检 H2 的警告）
  nonisolated private static func isMedia(_ url: URL) -> Bool {
    guard !url.hasDirectoryPath, let type = UTType(filenameExtension: url.pathExtension) else {
      return false
    }
    return type.conforms(to: .audiovisualContent)
  }

  /// 转文字插件添加着、这台 Mac 支持（macOS 26 起的 Apple 芯片；App 那边 Transcriber.isAvailable 更严，转不了时它会说）
  private static var transcribeOn: Bool {
    #if arch(x86_64)
      return false
    #else
      guard #available(macOS 26, *) else { return false }
      return appDefaults?.bool(forKey: "feature.transcribe") == true
    #endif
  }

  /// App 的一个功能开着没有（App 的 Feature：键「feature.<名字>」；翻译、截图是默认开的那几个，没存过就当开着）
  private static func featureOn(_ key: String) -> Bool {
    appDefaults?.object(forKey: key) as? Bool ?? true
  }

  /// 是图片（只看扩展名，不碰文件）：系统读得了的图片，不算 SVG 这类矢量图（读不成位图）。nonisolated 同 isMedia
  nonisolated private static func isImage(_ url: URL) -> Bool {
    guard !url.hasDirectoryPath, let type = UTType(filenameExtension: url.pathExtension) else {
      return false
    }
    return type.conforms(to: .image) && !type.conforms(to: .svg)
  }

  /// 在不在废纸篓里（主目录的 .Trash，别的卷上的 .Trashes）
  private static func inTrash(_ url: URL) -> Bool {
    let path = url.standardizedFileURL.path(percentEncoded: false)
    return path.contains("/.Trashes/") || path.hasSuffix("/.Trashes")
      || home.map { path == $0 + "/.Trash" || path.hasPrefix($0 + "/.Trash/") } == true
  }

  /// 一项放哪（App 的 FinderMenuItem：显示不显示、放不放第一层两个键；没存过用这里抄的默认值，FinderLinkTests 比对）。nil = 不显示
  private static func slot(_ key: String, default on: Bool, _ topKey: String, default top: Bool)
    -> Slot?
  {
    guard shows(key, default: on) else { return nil }
    return shows(topKey, default: top) ? .top : .group
  }

  /// 第一层，还是收进「Kitty Tools ▸」（2026-12-09「访达右键下一版」A1–A3）
  private enum Slot { case top, group }

  /// 搭菜单（2026-12-09 A1–A4）：放第一层的在前（按类型才出的几项——解压到这里、拷贝图中文字、转文字、修复乱码文件名——排最前，
  /// 用得上才出现），收进去的放进最后一项「Kitty Tools ▸」、末尾「自定菜单…」；没有收进去的就不出这一项。
  /// flat：工具栏按钮的菜单（本来就在按钮里），不套「Kitty Tools ▸」，收进去的接在后面。
  /// 不加分隔线：macOS 26 上扩展菜单里的分隔线会画成一行空白（2026-09 开发者论坛，没解答）
  private static func build(container: Int, selected: [URL], flat: Bool = false) -> NSMenu {
    locale = preferredLocale
    var typed: [NSMenuItem] = []
    var top: [NSMenuItem] = []
    var group: [NSMenuItem] = []
    func put(_ item: NSMenuItem, _ slot: Slot?, typeSpecific: Bool = false) {
      switch slot {
      case .top?: typeSpecific ? typed.append(item) : top.append(item)
      case .group?: group.append(item)
      case nil: break
      }
    }
    let items = container == 0
    // blind（工具栏按钮、访达不告诉扩展的位置）：看不到选中的是什么，空白处的项和按类型才出的项都列上
    let blind = Self.blind
    let cutSlot = slot("finderMenuCut", default: true, "finderMenuTopCut", default: false)
    if !items || blind {
      if !inPanel {
        let new = NSMenuItem(title: text("新建文件"), action: nil, keyEquivalent: "")
        new.submenu = Self.newFileMenu()
        new.image = Self.tile("kitty.finder.new.file", custom: true, color: Tint.create)
        put(new, slot("finderMenuNewFile", default: true, "finderMenuTopNewFile", default: true))
      }
      // 剪切过才有，有就放第一层（剪切本身收在哪都一样：接着要做的就是粘贴）
      if cutSlot != nil, Self.cutCount > 0 {
        put(
          make(
            "粘贴 \(Self.cutCount) 项", #selector(paste(_:)), symbol: "doc.on.clipboard.fill",
            color: Tint.organize), .top)
      }
    }
    // 选中东西时也能新建（2026-12-31）：选中的是一个文件夹就建在它里面，别的建在旁边
    if items, !blind, !inPanel, let folder = Self.besideFolder(of: selected), !inTrash(folder),
      let slot = slot(
        "finderMenuNewBeside", default: true, "finderMenuTopNewBeside", default: false)
    {
      let inside = selected.count == 1 && folder == selected[0]
      let new = NSMenuItem(
        title: inside ? text("新建文件到这个文件夹") : text("在旁边新建文件"), action: nil, keyEquivalent: "")
      new.submenu = Self.newFileMenu(beside: true)
      new.image = Self.tile("kitty.finder.new.file", custom: true, color: Tint.create)
      put(new, slot)
    }
    // 按住 ⌥ 右键：拷贝路径换成终端里能直接用的写法、拷贝名称不带扩展名（同访达按住 ⌥ 换项的习惯；菜单项跨进程交出去不带
    // 「备选项」，只能在搭菜单这一刻看修饰键）
    let option = NSEvent.modifierFlags.contains(.option)
    let copy = NSMenuItem(
      title: option ? text("拷贝路径（终端写法）") : text("拷贝路径"),
      action: option ? #selector(copyShellPath(_:)) : #selector(copyPath(_:)), keyEquivalent: "")
    copy.tag = container
    copy.image = Self.tile("kitty.finder.copy.path", custom: true, color: Tint.copy)
    put(copy, slot("finderMenuCopyPath", default: true, "finderMenuTopCopyPath", default: true))
    if items {
      put(
        make(
          option ? "拷贝名称（不带扩展名）" : "拷贝名称",
          option ? #selector(copyStem(_:)) : #selector(copyName(_:)), symbol: "tag.fill",
          color: Tint.copy),
        slot("finderMenuCopyName", default: true, "finderMenuTopCopyName", default: false))
    }
    // 拷贝图中文字（2026-11-17 拍板 C1）：选中的都是图片时才出现
    if items, blind || (!selected.isEmpty && selected.allSatisfy(Self.isImage)) {
      put(
        make("拷贝图中文字", #selector(copyImageText(_:)), symbol: "text.viewfinder", color: Tint.copy),
        slot("finderMenuCopyText", default: true, "finderMenuTopCopyText", default: true),
        typeSpecific: true)
      // 识别二维码（issue #109，2026-12-24）：只认码、不识字；默认不显示
      put(
        make("识别二维码", #selector(scanCodes(_:)), symbol: "qrcode", color: Tint.copy),
        slot("finderMenuScanCode", default: false, "finderMenuTopScanCode", default: false),
        typeSpecific: true)
    }
    // 翻译图中文字（12-09 E1）：只在选中一张图时（翻译浮窗一次翻一段），「翻译」开着
    if items, Self.featureOn("feature.translate"),
      blind || (selected.count == 1 && Self.isImage(selected[0]))
    {
      put(
        make("翻译图中文字", #selector(translateImageText(_:)), symbol: "translate", color: Tint.copy),
        slot(
          "finderMenuTranslateText", default: true, "finderMenuTopTranslateText", default: false),
        typeSpecific: true)
    }
    // 钉到屏幕（12-09 E2）：选中的都是图片，「截图」开着（钉图归截图）
    if items, Self.featureOn("feature.screenshot"),
      blind || (!selected.isEmpty && selected.allSatisfy(Self.isImage))
    {
      put(
        make("钉到屏幕", #selector(pinImages(_:)), symbol: "pin.fill", color: Tint.pin),
        slot("finderMenuPin", default: true, "finderMenuTopPin", default: false),
        typeSpecific: true)
    }
    // 转文字（插件「转文字」，2026-12-03）：添加了插件、选中的都是音频或视频时才出现
    if items, Self.transcribeOn, blind || (!selected.isEmpty && selected.allSatisfy(Self.isMedia)) {
      put(
        make("转文字", #selector(transcribe(_:)), symbol: "captions.bubble", color: Tint.media),
        slot("finderMenuTranscribe", default: true, "finderMenuTopTranscribe", default: true),
        typeSpecific: true)
    }
    if items {
      let move = make(
        "移动到", nil, symbol: "arrowshape.turn.up.right.fill", color: Tint.organize)
      move.submenu = Self.transferMenu(#selector(moveTo(_:)), move: true, selected: selected)
      put(move, slot("finderMenuTransfer", default: true, "finderMenuTopTransfer", default: true))
      let copying = make(
        "复制到", nil, symbol: "plus.square.fill.on.square.fill", color: Tint.organize)
      copying.submenu = Self.transferMenu(#selector(copyTo(_:)), move: false, selected: selected)
      put(copying, slot("finderMenuCopyTo", default: true, "finderMenuTopCopyTo", default: false))
      put(make("剪切", #selector(cut(_:)), symbol: "scissors", color: Tint.organize), cutSlot)
      // 右键的是一个文件夹、剪切过：直接粘进它里面（不用先打开它，同 Windows 右键文件夹的「粘贴」）；同「粘贴 N 项」放第一层
      if cutSlot != nil, Self.cutCount > 0, selected.count == 1, Self.isFolder(selected[0]),
        !Self.inTrash(selected[0])
      {
        put(
          make(
            "粘贴 \(Self.cutCount) 项到这个文件夹", #selector(pasteInto(_:)),
            symbol: "doc.on.clipboard.fill", color: Tint.organize), .top)
      }
    }
    // 选中的都是压缩包时不出「压缩为」（12-09 A2：用不上的藏起来）
    if items, blind || !(!selected.isEmpty && selected.allSatisfy({ Self.isArchive($0) })) {
      let formats = NSMenu()
      formats.addItem(withTitle: "ZIP", action: #selector(compressZip(_:)), keyEquivalent: "")
      formats.addItem(withTitle: "7Z", action: #selector(compress7z(_:)), keyEquivalent: "")
      formats.addItem(withTitle: "TAR.GZ", action: #selector(compressTarGz(_:)), keyEquivalent: "")
      // 少见的格式和选项收进 App 的面板（2026-11-25 格式扩充拍板 U1）；不加分隔线（macOS 26 上会画成空白行）
      formats.addItem(
        withTitle: text("其他格式和选项…"), action: #selector(compressMore(_:)),
        keyEquivalent: "")
      // 「压缩为」：访达自己的「压缩“X”」在同一个菜单里，两项都叫压缩分不开
      let compress = make("压缩为", nil, symbol: "doc.zipper", color: Tint.archive)
      compress.submenu = formats
      put(
        compress, slot("finderMenuCompress", default: true, "finderMenuTopCompress", default: true))
    }
    if blind || (!selected.isEmpty && selected.allSatisfy({ Self.isArchive($0) })) {
      // 按住 ⌥：换成「解压到…」，自己选放在哪（同「拷贝路径（终端写法）」的 ⌥ 习惯；2026-11-17 拍板 B3）
      put(
        make(
          option ? "解压到…" : "解压到这里", option ? #selector(extractTo(_:)) : #selector(extract(_:)),
          symbol: "archivebox.fill", color: Tint.archive),
        slot("finderMenuExtract", default: true, "finderMenuTopExtract", default: true),
        typeSpecific: true)
    }
    if selected.contains(where: { NameRepair.repair($0.lastPathComponent) != nil }) {
      put(
        make("修复乱码文件名", #selector(fixNames(_:)), symbol: "wand.and.stars", color: Tint.repair),
        slot("finderMenuFixNames", default: true, "finderMenuTopFixNames", default: true),
        typeSpecific: true)
    }
    let openWith = slot(
      "finderMenuOpenWith", default: true, "finderMenuTopOpenWith", default: false)
    for (index, app) in Self.openWithApps.enumerated() where openWith != nil {
      let item = NSMenuItem(
        title: Self.openTitle(app.url), action: #selector(open(_:)), keyEquivalent: "")
      item.tag = container + index
      item.image = Self.fileIcon(app.url.path)
      put(item, openWith)
    }
    // 自己的脚本（issue #126）：App 写在偏好里的名单（FinderScripts），一个脚本一项；空白处、选中的是什么照脚本写的
    if let slot = slot("finderMenuScripts", default: true, "finderMenuTopScripts", default: false) {
      let picked = selected.map { ($0.pathExtension.lowercased(), Self.isFolder($0)) }
      for (index, script) in Self.scripts.enumerated()
      where blind || ScriptScope.matches(script.when, picked) {
        let item = NSMenuItem(
          title: script.title, action: #selector(runScript(_:)), keyEquivalent: "")
        item.tag = container + index
        item.image = Self.scriptIcon(script.icon)
        put(item, slot)
      }
    }
    if blind || (!selected.isEmpty && !selected.contains(where: \.hasDirectoryPath)) {
      let kinds = NSMenu()
      for (index, kind) in Self.hashes.enumerated() {
        kinds.addItem(withTitle: kind.1, action: #selector(copyHash(_:)), keyEquivalent: "").tag =
          index
      }
      let hash = make("拷贝哈希", nil, symbol: "number", color: Tint.hash)
      hash.submenu = kinds
      put(hash, slot("finderMenuHash", default: false, "finderMenuTopHash", default: false))
    }
    let hide = slot("finderMenuHide", default: false, "finderMenuTopHide", default: false)
    if hide != nil {
      for item in Self.visibilityItems(for: selected) { put(item, hide) }
    }
    if items {
      put(
        make("发送替身到桌面", #selector(alias(_:)), symbol: "link", color: Tint.alias),
        slot("finderMenuDeskAlias", default: false, "finderMenuTopDeskAlias", default: false))
    }
    if (!items || blind) && !inPanel {
      let toggle = make(
        "切换隐藏文件", #selector(toggleHidden(_:)), symbol: "eye.fill", color: Tint.hide)
      toggle.tag = container
      put(
        toggle,
        slot("finderMenuShowHidden", default: false, "finderMenuTopShowHidden", default: false))
    }
    // 吸附到网格并整理（2026-12-18）：空白处才有，侧边栏、别的 App 的面板里不出；按住 ⌥ 是按修改日期（最新的在前）
    if (!items || blind) && !sidebar && !inPanel {
      put(
        make(
          option ? "吸附到网格并按修改日期整理" : "吸附到网格并整理",
          option ? #selector(cleanUpByDate(_:)) : #selector(cleanUp(_:)),
          symbol: "square.grid.3x3.fill", color: Tint.hide),
        slot("finderMenuCleanUp", default: true, "finderMenuTopCleanUp", default: false))
    }
    if items {
      put(
        make("彻底删除…", #selector(erase(_:)), symbol: "trash.slash.fill", color: Tint.erase),
        slot("finderMenuErase", default: false, "finderMenuTopErase", default: false))
    }
    let menu = NSMenu()
    for item in typed + top { menu.addItem(item) }
    guard !group.isEmpty else { return menu }
    // 「自定菜单…」：打开 设置 › 访达右键（12-09 A4，同 Windows 11 右键菜单最底下的「自定菜单」）
    let settings = make(
      "自定菜单…", #selector(customize(_:)), symbol: "slider.horizontal.3", color: Tint.hide)
    if flat {
      for item in group + [settings] { menu.addItem(item) }
    } else {
      let submenu = NSMenu()
      for item in group + [settings] { submenu.addItem(item) }
      let kitty = menu.addItem(withTitle: "Kitty Tools", action: nil, keyEquivalent: "")
      kitty.image = tile("pawprint.fill", color: Tint.brand)
      kitty.submenu = submenu
    }
    return menu
  }

  /// 「隐藏」/「取消隐藏」（点开头的本来就隐藏，不算）和「隐藏扩展名」/「显示扩展名」（有扩展名的才算）：
  /// 都已经是那样了才出反过来的那个
  private static func visibilityItems(for selected: [URL]) -> [NSMenuItem] {
    let flag = { (url: URL, key: URLResourceKey) in
      (try? url.resourceValues(forKeys: [key]))?.allValues[key] as? Bool == true
    }
    var items: [NSMenuItem] = []
    let plain = selected.filter { !$0.lastPathComponent.hasPrefix(".") }
    if !plain.isEmpty {
      let hidden = plain.allSatisfy { flag($0, .isHiddenKey) }
      items.append(
        make(
          hidden ? "取消隐藏" : "隐藏",
          hidden ? #selector(FinderMenu.unhideItems(_:)) : #selector(FinderMenu.hideItems(_:)),
          symbol: hidden ? "eye.fill" : "eye.slash.fill", color: Tint.hide))
    }
    let named = selected.filter { !$0.pathExtension.isEmpty }
    if !named.isEmpty {
      let hidden = named.allSatisfy { flag($0, .hasHiddenExtensionKey) }
      items.append(
        make(
          hidden ? "显示扩展名" : "隐藏扩展名",
          hidden
            ? #selector(FinderMenu.showExtensions(_:)) : #selector(FinderMenu.hideExtensions(_:)),
          // textformat.abc 在中文系统上画成「甲乙丙」：同「隐藏」用眼睛，套一个圈分开
          symbol: hidden ? "eye.circle.fill" : "eye.slash.circle.fill", color: Tint.hide))
    }
    return items
  }

  /// 做一项（还没放进菜单），图标是 color 的方块里一个白色的系统符号
  private static func make(
    _ title: LocalizedStringResource, _ action: Selector?, symbol: String, color: NSColor
  ) -> NSMenuItem {
    let item = NSMenuItem(title: text(title), action: action, keyEquivalent: "")
    item.image = tile(symbol, color: color)
    return item
  }

  /// 加一项，图标是 color 的方块里一个白色的系统符号
  @discardableResult private static func add(
    _ title: LocalizedStringResource, _ action: Selector?, symbol: String, color: NSColor,
    to menu: NSMenu
  ) -> NSMenuItem {
    let item = menu.addItem(withTitle: text(title), action: action, keyEquivalent: "")
    item.image = tile(symbol, color: color)
    return item
  }

  /// 每一类的颜色（彩色方块，2026-11-08 用户在三种样子里选的 A：方块里白色符号，访达高亮那一行的蓝底上也看得清；
  /// 彩色符号直接压在蓝底上看不清）。取浅色外观下的系统色，画成位图后深浅色都用这一份
  private enum Tint {
    static let brand = rgb(255, 77, 126)  // 收起来的「Kitty Tools ▸」：品牌粉（AccentColor）
    static let copy = rgb(0, 122, 255)  // 拷贝：蓝
    static let create = rgb(52, 199, 89)  // 新建：绿
    static let organize = rgb(255, 149, 0)  // 移动、复制、剪切、粘贴：橙
    static let archive = rgb(162, 132, 94)  // 压缩、解压：棕
    static let repair = rgb(175, 82, 222)  // 修复乱码：紫
    static let hash = rgb(48, 176, 199)  // 哈希：青
    static let hide = rgb(142, 142, 147)  // 隐藏、扩展名、选择文件夹：灰
    static let alias = rgb(88, 86, 214)  // 替身：靛
    static let erase = rgb(255, 59, 48)  // 彻底删除：红
    static let media = rgb(255, 45, 85)  // 转文字：录制的粉红
    static let pin = rgb(88, 86, 214)  // 钉到屏幕：靛（同替身，两样很少一起出）

    static func rgb(_ red: CGFloat, _ green: CGFloat, _ blue: CGFloat) -> NSColor {
      NSColor(srgbRed: red / 255, green: green / 255, blue: blue / 255, alpha: 1)
    }
  }

  /// 彩色方块图标（16 pt、圆角 4、上浅下深的渐变、一道很淡的描边），中间白色符号（9.5 pt 半粗；自己画的只有一种粗细，大一号；太宽的缩进 11 pt 见方）；
  /// custom：自己画的符号（Assets.xcassets/FinderIcons），否则是系统符号。画成位图、按名字缓存
  private static func tile(_ name: String, custom: Bool = false, color: NSColor) -> NSImage? {
    icon("tile:" + name) {
      let source =
        custom
        ? NSImage(named: name) : NSImage(systemSymbolName: name, accessibilityDescription: nil)
      guard
        let glyph = source?.withSymbolConfiguration(
          NSImage.SymbolConfiguration(pointSize: custom ? 10.5 : 9.5, weight: .semibold)
            .applying(.init(paletteColors: [.white])))
      else { return nil }
      let size = NSSize(width: 16, height: 16)
      let art = NSImage(size: size, flipped: false) { rect in
        let shape = NSBezierPath(
          roundedRect: rect.insetBy(dx: 0.25, dy: 0.25), xRadius: 4, yRadius: 4)
        NSGradient(
          starting: color.blended(withFraction: 0.18, of: .white) ?? color,
          ending: color.blended(withFraction: 0.08, of: .black) ?? color)?
          .draw(in: shape, angle: -90)
        NSColor.black.withAlphaComponent(0.12).setStroke()
        shape.lineWidth = 0.5
        shape.stroke()
        let fit = min(1, 11 / max(glyph.size.width, glyph.size.height, 1))
        let width = glyph.size.width * fit
        let height = glyph.size.height * fit
        glyph.draw(
          in: NSRect(
            x: rect.midX - width / 2, y: rect.midY - height / 2, width: width, height: height))
        return true
      }
      return bitmap(art, size: size, template: false)
    }
  }

  /// 画好的小位图，按名字缓存（见文件头：交出去的图越小越快）
  private static var icons: [String: NSImage] = [:]
  private static func icon(_ key: String, make: () -> NSImage?) -> NSImage? {
    if let cached = icons[key] { return cached }
    let made = make()
    icons[key] = made
    return made
  }

  /// 常用文件夹在访达里的名字（按路径记着：文件夹在卡住的网络盘上时，不让每次右键都等它；点的时候也用这一份对标题）
  private static var names: [String: String] = [:]
  private static func displayName(_ path: String) -> String {
    if let name = names[path] { return name }
    let name =
      inHome(path)
      ? FileManager.default.displayName(atPath: path) : (path as NSString).lastPathComponent
    names[path] = name
    return name
  }

  /// 是主目录下面第一层（桌面、文稿、下载这些）：只有这几个去取访达里的名字和图标。更深的不碰——扩展在沙盒里，去看
  /// 文稿、桌面里面的东西可能让系统替它要一次文件夹授权（评审提醒；没实测，宁可用名字最后一段和通用的文件夹图标）
  private static func inHome(_ path: String) -> Bool {
    home.map { (path as NSString).deletingLastPathComponent == $0 } == true
  }

  /// 常用文件夹的图标：主目录第一层的用它自己的，别的用通用的文件夹图标（见 inHome）
  private static func folderIcon(_ path: String) -> NSImage? {
    inHome(path)
      ? fileIcon(path)
      : icon("type:folder") {
        bitmap(
          NSWorkspace.shared.icon(for: .folder), size: NSSize(width: 16, height: 16),
          template: false)
      }
  }

  /// 文件、文件夹、App 的图标：画成 16 pt 的小位图（按路径缓存）
  private static func fileIcon(_ path: String) -> NSImage? {
    icon("file:" + path) {
      bitmap(
        NSWorkspace.shared.icon(forFile: path), size: NSSize(width: 16, height: 16), template: false
      )
    }
  }

  /// 画成 1x、2x 两张位图的图
  private static func bitmap(_ source: NSImage, size: NSSize, template: Bool) -> NSImage {
    let image = NSImage(size: size)
    for scale in [1.0, 2.0] {
      guard
        let rep = NSBitmapImageRep(
          bitmapDataPlanes: nil, pixelsWide: Int((size.width * scale).rounded(.up)),
          pixelsHigh: Int((size.height * scale).rounded(.up)), bitsPerSample: 8, samplesPerPixel: 4,
          hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0,
          bitsPerPixel: 0)
      else { continue }
      rep.size = size
      NSGraphicsContext.saveGraphicsState()
      NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
      source.draw(in: NSRect(origin: .zero, size: size))
      NSGraphicsContext.restoreGraphicsState()
      image.addRepresentation(rep)
    }
    image.isTemplate = template
    return image
  }

  /// 「移动到 ▸」「复制到 ▸」：常用文件夹、最近选过的、插着的外接盘（访达里的名字和图标），这次用不上的变灰，最后「选择文件夹…」
  private static func transferMenu(_ action: Selector, move: Bool, selected: [URL]) -> NSMenu {
    let menu = NSMenu()
    menu.autoenablesItems = false
    // 只按路径的字面比（不碰文件、不解开替身：见 inHome；几千个选中的时候也快）。比不准的（替身、大小写写法不同）
    // 照样可点，App 那边会说原因；一次超过上限的不比，点了 App 会说「一次最多」
    let sources =
      selected.count > maxFiles
      ? nil : selected.map { (plain($0), plain($0.deletingLastPathComponent())) }
    let volumes = Set(externalVolumes)
    for (index, folder) in transferTargets.enumerated() {
      let path = folder.path(percentEncoded: false)
      let item = menu.addItem(
        withTitle: displayName(path), action: action, keyEquivalent: "")
      item.tag = index
      // 外接盘用它自己的图标（盘、U 盘）
      item.image = volumes.contains(folder) ? fileIcon(path) : folderIcon(path)
      item.isEnabled = sources.map { usable(folder, sources: $0, move: move) } ?? true
    }
    add("选择文件夹…", action, symbol: "ellipsis", color: Tint.hide, to: menu).tag = chooseTag
    return menu
  }

  /// 这个文件夹这次用不用得上（用不上的变灰，同几家成熟产品）：选中的都是它自己或它的上层、移动时都已经在里面。
  /// 文件夹不在了这里不查（不碰文件，见上），点了 App 会说。同 App 的 FileMoves.movable（那边解开替身再比）
  private static func usable(
    _ folder: URL, sources: [(path: String, parent: String)], move: Bool
  ) -> Bool {
    let destination = plain(folder)
    return sources.contains { source in
      destination != source.path
        && !destination.hasPrefix(source.path == "/" ? "/" : source.path + "/")
        && (!move || source.parent != destination)
    }
  }

  /// 比路径用的写法：标准化、去掉结尾的「/」、小写（APFS 默认不分大小写）
  private nonisolated static func plain(_ url: URL) -> String {
    var path = url.standardizedFileURL.path(percentEncoded: false)
    while path.count > 1, path.hasSuffix("/") { path.removeLast() }
    return path.lowercased()
  }

  /// 「新建文件 ▸」：自带五种（图标按类型取）、模板文件夹里的（图标按文件取）、自定义后缀、打开模板文件夹。
  /// beside：选中东西时的那一份（建在哪看 besideFolder），记在 tag 里
  private static func newFileMenu(beside: Bool = false) -> NSMenu {
    let menu = NSMenu()
    let base = beside ? besideTag : 0
    let add = { (title: String, tag: Int, icon: NSImage?) in
      let item = menu.addItem(withTitle: title, action: #selector(create(_:)), keyEquivalent: "")
      item.tag = base + tag
      item.image = icon
    }
    for (index, ext) in builtIn.enumerated() {
      add(
        builtInTitle(ext), index,
        icon("type:" + ext) {
          bitmap(
            NSWorkspace.shared.icon(for: UTType(filenameExtension: ext) ?? .data),
            size: NSSize(width: 16, height: 16), template: false)
        })
    }
    let mine = myTemplates
    for (index, title) in titles(mine).enumerated() {
      add(title, mineTag + index, fileIcon(mine[index].path))
    }
    // 剪贴板里有什么由 App 看（扩展不读剪贴板的内容）
    let clip = menu.addItem(
      withTitle: text("从剪贴板新建"), action: #selector(createFromClipboard(_:)), keyEquivalent: "")
    clip.tag = base
    clip.image = tile("doc.on.clipboard.fill", color: Tint.create)
    let custom = menu.addItem(
      withTitle: text("自定义后缀…"), action: #selector(createCustom(_:)), keyEquivalent: "")
    custom.tag = base
    custom.image = tile("character.cursor.ibeam", color: Tint.create)
    menu.addItem(
      withTitle: text("打开模板文件夹"), action: #selector(showTemplates(_:)), keyEquivalent: ""
    ).image = icon("type:folder") {
      bitmap(
        NSWorkspace.shared.icon(for: .folder), size: NSSize(width: 16, height: 16),
        template: false)
    }
    return menu
  }

  /// 模板文件夹里那几项的标题：文件去掉扩展名（文件夹照原名，「项目 v1.2」不截）；去掉后撞名的写全名
  private static func titles(_ urls: [URL]) -> [String] {
    let stems = urls.map { url in
      (try? url.resourceValues(forKeys: [.isDirectoryKey]))?.isDirectory == true
        ? url.lastPathComponent : url.deletingPathExtension().lastPathComponent
    }
    return zip(urls, stems).map { url, stem in
      stems.filter { $0 == stem }.count > 1 ? url.lastPathComponent : stem
    }
  }

  /// 「在“终端”中打开」「在“Visual Studio Code”中打开」：照访达自己给 App 的写法（「在“照片”中打开」）
  private static func openTitle(_ app: URL) -> String {
    var name = FileManager.default.displayName(atPath: app.path)
    if name.hasSuffix(".app") { name.removeLast(4) }
    return text("在“\(name)”中打开")
  }

  /// 空白处那份菜单的 tag 从这里起（App 不会有这么多个）
  private static let containerTag = 10_000

  /// 选中东西时「新建文件 ▸」里的 tag 从这里起
  private static let besideTag = 20_000

  /// 右键对着的东西：在选中的东西上右键是选中的那几样；空白处是这个文件夹
  private static func targets(container: Bool) -> [URL] {
    let controller = FIFinderSyncController.default()
    if container { return controller.targetedURL().map { [$0] } ?? [] }
    return controller.selectedItemURLs() ?? []
  }

  @objc private func copyPath(_ sender: AnyObject?) {
    let tag = (sender as? NSMenuItem)?.tag ?? 0
    hand("copy", app: nil, container: tag >= Self.containerTag)
  }

  /// 自己的脚本：交过去的是它的路径，App 只认脚本文件夹里的那几个
  @objc private func runScript(_ sender: AnyObject?) {
    guard let tag = (sender as? NSMenuItem)?.tag else { return }
    let container = tag >= Self.containerTag
    let index = container ? tag - Self.containerTag : tag
    let scripts = Self.scripts
    // 菜单弹出来之后名单变了（同新建文件）
    guard scripts.indices.contains(index), scripts[index].title == (sender as? NSMenuItem)?.title
    else { return hand("stale", files: []) }
    hand(
      "script",
      extra: [URLQueryItem(name: "script", value: scripts[index].path)]
        + (container ? [URLQueryItem(name: "blank", value: "1")] : []), container: container)
  }

  @objc private func open(_ sender: AnyObject?) {
    let apps = Self.openWithApps
    guard let tag = (sender as? NSMenuItem)?.tag else { return }
    let container = tag >= Self.containerTag
    let index = container ? tag - Self.containerTag : tag
    guard apps.indices.contains(index) else { return }
    hand("open", app: apps[index].id, container: container)
  }

  @objc private func copyName(_ sender: AnyObject?) {
    hand("name", container: false)
  }

  @objc private func copyShellPath(_ sender: AnyObject?) {
    let tag = (sender as? NSMenuItem)?.tag ?? 0
    hand(
      "copy", extra: [URLQueryItem(name: "style", value: "shell")],
      container: tag >= Self.containerTag)
  }

  @objc private func copyStem(_ sender: AnyObject?) {
    hand("name", extra: [URLQueryItem(name: "style", value: "stem")], container: false)
  }

  @objc private func copyImageText(_ sender: AnyObject?) {
    hand("ocr", container: false)
  }

  @objc private func scanCodes(_ sender: AnyObject?) {
    hand("qr", container: false)
  }

  @objc private func transcribe(_ sender: AnyObject?) {
    hand("transcribe", container: false)
  }

  /// 翻译浮窗是不激活 App 也能用的浮层（同划词翻译）：不激活，关掉后前台还在访达
  @objc private func translateImageText(_ sender: AnyObject?) {
    hand("translate", container: false)
  }

  /// 钉图是浮在上面的，不用激活 App（前台留在访达）
  @objc private func pinImages(_ sender: AnyObject?) {
    hand("pin", container: false)
  }

  @objc private func moveTo(_ sender: AnyObject?) {
    transfer("move", sender)
  }

  @objc private func copyTo(_ sender: AnyObject?) {
    transfer("copyto", sender)
  }

  /// 移动 / 复制：tag 是常用文件夹的序号（点的时候重新读一遍，对不上就响一声），选择文件夹…交给 App 弹面板（要激活）
  private func transfer(_ action: String, _ sender: AnyObject?) {
    guard let tag = (sender as? NSMenuItem)?.tag else { return }
    let to: String
    if tag == Self.chooseTag {
      to = "choose"
    } else {
      // 点的时候重新读一遍：菜单弹出来之后设置里改过列表，序号就对不上了，名字也对上才搬
      let folders = Self.transferTargets
      guard folders.indices.contains(tag),
        Self.displayName(folders[tag].path(percentEncoded: false))
          == (sender as? NSMenuItem)?.title
      else {
        // 菜单弹出来之后列表变了：交给 App 说一声（它认不出这个动作，会说「再右键一次」）
        hand("stale", files: [])
        return
      }
      to = folders[tag].path(percentEncoded: false)
    }
    hand(action, extra: [URLQueryItem(name: "to", value: to)], container: false)
  }

  @objc private func cut(_ sender: AnyObject?) {
    hand("cut", container: false)
  }

  @objc private func paste(_ sender: AnyObject?) {
    hand("paste", container: true)
  }

  @objc private func pasteInto(_ sender: AnyObject?) {
    hand("paste", container: false)
  }

  @objc private func createFromClipboard(_ sender: AnyObject?) {
    handNew("clip", sender)
  }

  @objc private func alias(_ sender: AnyObject?) {
    hand("alias", container: false)
  }

  @objc private func copyHash(_ sender: AnyObject?) {
    guard let tag = (sender as? NSMenuItem)?.tag, Self.hashes.indices.contains(tag) else { return }
    hand(
      "hash", extra: [URLQueryItem(name: "algo", value: Self.hashes[tag].0)], container: false)
  }

  @objc private func hideItems(_ sender: AnyObject?) {
    hand("hide", extra: [URLQueryItem(name: "on", value: "1")], container: false)
  }

  @objc private func unhideItems(_ sender: AnyObject?) {
    hand("hide", extra: [URLQueryItem(name: "on", value: "0")], container: false)
  }

  @objc private func hideExtensions(_ sender: AnyObject?) {
    hand("ext", extra: [URLQueryItem(name: "on", value: "1")], container: false)
  }

  @objc private func showExtensions(_ sender: AnyObject?) {
    hand("ext", extra: [URLQueryItem(name: "on", value: "0")], container: false)
  }

  @objc private func toggleHidden(_ sender: AnyObject?) {
    hand("hiddenfiles", container: true)
  }

  @objc private func cleanUp(_ sender: AnyObject?) {
    cleanUp(by: "name")
  }

  @objc private func cleanUpByDate(_ sender: AnyObject?) {
    cleanUp(by: "date")
  }

  /// 不激活 App：做完访达还在前面
  private func cleanUp(by order: String) {
    let at = Self.clickPoint.map {
      [URLQueryItem(name: "at", value: "\(Int($0.x.rounded())),\(Int($0.y.rounded()))")]
    }
    hand("cleanup", extra: [URLQueryItem(name: "by", value: order)] + (at ?? []), container: true)
  }

  /// 打开 设置 › 访达右键（要激活 App，设置窗才到前面）
  @objc private func customize(_ sender: AnyObject?) {
    hand("settings", files: [])
  }

  /// 确认框由 App 弹：要激活 App，框才能直接用键盘
  @objc private func erase(_ sender: AnyObject?) {
    hand("erase", container: false)
  }

  @objc private func compressZip(_ sender: AnyObject?) {
    hand("zip", container: false)
  }

  @objc private func compress7z(_ sender: AnyObject?) {
    hand("7z", container: false)
  }

  @objc private func compressTarGz(_ sender: AnyObject?) {
    hand("tgz", container: false)
  }

  /// 面板由 App 弹：要激活 App，框才能直接用键盘（hand 的 activates）
  @objc private func compressMore(_ sender: AnyObject?) {
    hand("compressmore", container: false)
  }

  @objc private func extract(_ sender: AnyObject?) {
    hand("extract", container: false)
  }

  /// 选放在哪的面板由 App 弹：要激活 App（hand 看 to=choose）
  @objc private func extractTo(_ sender: AnyObject?) {
    hand("extract", extra: [URLQueryItem(name: "to", value: "choose")], container: false)
  }

  @objc private func fixNames(_ sender: AnyObject?) {
    hand("fixnames", container: false)
  }

  /// 新建文件的那几样：建在右键的文件夹里，或者（选中东西时的那一份）建在选中的旁边、里面
  private func handNew(_ action: String, _ sender: AnyObject?, extra: [URLQueryItem] = []) {
    guard let tag = (sender as? NSMenuItem)?.tag, tag >= Self.besideTag else {
      return hand(action, extra: extra, container: true)
    }
    let folder = Self.besideFolder(of: Self.targets(container: false))
    hand(action, extra: extra, files: folder.map { [$0] } ?? [])
  }

  @objc private func create(_ sender: AnyObject?) {
    guard var tag = (sender as? NSMenuItem)?.tag else { return }
    if tag >= Self.besideTag { tag -= Self.besideTag }
    let name: String
    var extra = [URLQueryItem]()
    if tag >= Self.mineTag {
      // 点的时候重新列一遍：菜单弹出来之后文件夹里加了、删了东西，序号就对不上了，标题也对上才建
      let mine = Self.myTemplates
      let index = tag - Self.mineTag
      guard mine.indices.contains(index), Self.titles(mine)[index] == (sender as? NSMenuItem)?.title
      else {
        // 菜单弹出来之后列表变了：交给 App 说一声（它认不出这个动作，会说「再右键一次」）
        hand("stale", files: [])
        return
      }
      name = mine[index].lastPathComponent
      extra.append(URLQueryItem(name: "mine", value: "1"))
    } else {
      guard Self.builtIn.indices.contains(tag) else { return }
      name = Self.builtIn[tag]
    }
    handNew("new", sender, extra: [URLQueryItem(name: "template", value: name)] + extra)
  }

  /// 问后缀的框由 App 弹（扩展是后台进程，弹不出窗口）：要激活 App，框才能直接打字
  @objc private func createCustom(_ sender: AnyObject?) {
    handNew("suffix", sender)
  }

  @objc private func showTemplates(_ sender: AnyObject?) {
    hand("templates", files: [])
  }

  private func hand(
    _ action: String, app: String? = nil, extra: [URLQueryItem] = [], container: Bool
  ) {
    // 工具栏按钮在访达不告诉扩展的位置（blind）：不带文件，让 App 去问访达。切换隐藏文件不看文件，照常交
    if Self.blind, action != "hiddenfiles" {
      let scope =
        ["copy", "open", "script"].contains(action) ? "auto" : container ? "folder" : "items"
      hand(action, app: app, extra: extra + [URLQueryItem(name: "finder", value: scope)], files: [])
      return
    }
    hand(action, app: app, extra: extra, files: Self.targets(container: container))
  }

  /// 交给 App。拷贝、新建文件、搬文件不激活它（菜单栏 App，激活了只会把前台从访达抢走）；用 X 打开、打开模板文件夹要激活：
  /// macOS 14 起不在前台的 App 叫别的 App 打开时，那个 App 不一定能到前面（协作式激活），这一下是用户在访达里点的，
  /// App 借着它把前台交给要打开的 App；自定义后缀、选择文件夹…要激活，框 / 面板才能直接用
  /// 投给哪一份 App：正在运行的那一份（同 id、本团队签名）；没在运行才投给包着这个扩展的那份。机器上有两份时（挂着新版的
  /// 磁盘映像），系统用的可能是另一份里的扩展：投给它的话会再起一个进程，它让位给正在运行的那份时这次动作就丢了（评审实测）。
  /// 核对不了签名（沙盒里查不了那个进程）就照旧投给包着扩展的那份
  private static var target: URL {
    let text =
      "identifier \"\(appID)\" and anchor apple generic and certificate leaf[subject.OU] = \"HTX9F4KG39\""
    var requirement: SecRequirement?
    guard SecRequirementCreateWithString(text as CFString, [], &requirement) == errSecSuccess,
      let requirement
    else { return appURL }
    for app in NSRunningApplication.runningApplications(withBundleIdentifier: appID) {
      var code: SecCode?
      guard let url = app.bundleURL,
        SecCodeCopyGuestWithAttributes(
          nil, [kSecGuestAttributePid: app.processIdentifier] as CFDictionary, [], &code)
          == errSecSuccess,
        let code, SecCodeCheckValidity(code, [], requirement) == errSecSuccess
      else { continue }
      return url
    }
    return appURL
  }

  private func hand(_ action: String, app: String? = nil, extra: [URLQueryItem] = [], files: [URL])
  {
    guard let key = Self.key,
      !files.isEmpty
        || ["templates", "toomany", "stale", "hiddenfiles", "settings"].contains(action)
        || extra.contains(where: { $0.name == "finder" })
    else {
      return
    }
    // 太多了：交给 App 在刘海岛上说一声（扩展自己弹不出东西）
    guard files.count <= Self.maxFiles else {
      hand("toomany", files: [])
      return
    }
    var link = URLComponents()
    link.scheme = Self.appID
    link.host = "finder"
    link.queryItems =
      [URLQueryItem(name: "do", value: action), URLQueryItem(name: "key", value: key)]
      + (app.map { [URLQueryItem(name: "app", value: $0)] } ?? []) + extra
      + files.map { URLQueryItem(name: "file", value: $0.path) }
    guard let url = link.url else { return }
    let chooses = extra.contains { $0.name == "to" && $0.value == "choose" }
    let activates =
      ["open", "suffix", "templates", "erase", "compressmore", "settings"].contains(action)
      || chooses
    let configuration = NSWorkspace.OpenConfiguration()
    configuration.activates = activates
    // 沙盒里也能直接投给指定的 App，前提是它登记了这个 scheme（App 的 CFBundleURLTypes；没登记的系统回
    // kLSAppDoesNotClaimTypeErr，2026-11-08 用沙盒里的小程序实测）。不退回按 scheme 找：那样会被别的 App 截走，
    // 第一次其实送到了的话还会做两遍。只记错误码：错误说明里带着网址（凭证和路径）
    NSWorkspace.shared.open([url], withApplicationAt: Self.target, configuration: configuration) {
      _, error in
      if let error { log.error("交给 App 失败：\((error as NSError).code)") }
    }
  }
}
