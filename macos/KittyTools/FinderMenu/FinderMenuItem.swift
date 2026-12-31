// 访达右键里的每一项放哪（2026-11-08 右键扩充拍板 A2 起每项能关；2026-12-09「访达右键下一版」A3 起每项三选一：第一层 /
// 收进「Kitty Tools ▸」/ 不显示）。两个偏好键各管一半，都注册默认值（跟着导出、同步）：
// - 「finderMenu<名字>」显示不显示（defaultOn；0.8.0 起就有，旧版本导出的文件、同步来的照认）；
// - 「finderMenuTop<名字>」显示时放不放第一层（defaultTop，12-09 A2：常用的、按类型才出的放第一层，其余收进去）。
// 扩展读同样的键（注册的默认值它读不到：没存过就用它自己抄的默认值，FinderLinkTests 读扩展源码比对）。
// 旧的「全部收进一个子菜单」（Prefs.finderMenuGrouped）和「移动到」「复制到」共用一个开关（Transfer）由 migrateLegacy 换成新的写法。
// 设置页的菜单预览（12-09 B1）按 layout 排，和扩展的 build 同一个排法。

import Foundation

nonisolated enum FinderMenuItem: String, CaseIterable {
  // rawValue 拼进偏好键，不能改
  case newFile = "NewFile"
  case copyPath = "CopyPath"
  case copyName = "CopyName"
  case copyText = "CopyText"
  /// 移动到（0.10.6 及以前也管复制到，见 migrateLegacy）
  case transfer = "Transfer"
  /// 复制到（2026-12-09 从 transfer 拆出来：一个放第一层、一个收进去）
  case copyTo = "CopyTo"
  case cut = "Cut"
  case deskAlias = "DeskAlias"
  case compress = "Compress"
  case extract = "Extract"
  case fixNames = "FixNames"
  case showHidden = "ShowHidden"
  case hide = "Hide"
  case hash = "Hash"
  case erase = "Erase"
  /// 转文字（插件「转文字」第 3 批，2026-12-03）
  case transcribe = "Transcribe"
  /// 「在“X”中打开」（2026-12-09 起能选放哪；列哪几个 App 照旧是设置里那张列表）
  case openWith = "OpenWith"
  /// 翻译图中文字（2026-12-09 E1：只在选中一张图时出现；归「翻译」，翻译关着时不出）
  case translateText = "TranslateText"
  /// 钉到屏幕（2026-12-09 E2：选中的都是图片时出现；钉图归「截图」，截图关着时不出）
  case pin = "Pin"
  /// 吸附到网格并整理（2026-12-18：空白处才有；IconCleanup）
  case cleanUp = "CleanUp"
  /// 识别二维码（issue #109，2026-12-24 用户拍板「默认不打开」：选中的都是图片时出现，只认码、不识字）
  case scanCode = "ScanCode"
  /// 选中东西时也能新建文件（2026-12-31）：选中的是一个文件夹就建在它里面，别的建在旁边
  case newBeside = "NewBeside"
  /// 自己的脚本（issue #126，2026-12-31）：开头写了 @kitty.finder 的，一个脚本一项；归「启动器」的脚本命令
  case scripts = "Scripts"

  /// 「钉到屏幕」一次最多钉几张
  static let maxPins = 5

  /// 三选一
  enum Placement: String, CaseIterable {
    case top, group, off
  }

  var prefsKey: String { "finderMenu" + rawValue }
  var topKey: String { "finderMenuTop" + rawValue }

  /// 没存过时显示不显示（拍板 A2：替身到桌面用的人少，默认关；E1–E4：隐藏文件、隐藏 / 扩展名、哈希、彻底删除也默认关；
  /// 识别二维码：拷贝图中文字碰到二维码已经拷它的内容，单独一项默认关）
  var defaultOn: Bool {
    ![.deskAlias, .showHidden, .hide, .hash, .erase, .scanCode].contains(self)
  }

  /// 没存过时放不放第一层（12-09 A2）：按类型才出的几项（用得上才出现）和新建文件、拷贝路径、移动到、压缩为在第一层；
  /// 「在“终端”中打开」这类写代码的人用的、默认关着的收进去
  var defaultTop: Bool {
    [
      .newFile, .copyPath, .copyText, .transfer, .compress, .extract, .fixNames, .transcribe,
    ].contains(self)
  }

  /// 设置里那一行：就是菜单里的叫法
  var title: LocalizedStringResource {
    switch self {
    case .newFile: "新建文件"
    case .copyPath: "拷贝路径"
    case .copyName: "拷贝名称"
    case .copyText: "拷贝图中文字"
    case .transfer: "移动到"
    case .copyTo: "复制到"
    case .cut: "剪切和粘贴"
    case .deskAlias: "发送替身到桌面"
    case .compress: "压缩为"
    case .extract: "解压到这里"
    case .fixNames: "修复乱码文件名"
    case .showHidden: "切换隐藏文件"
    case .hide: "隐藏和隐藏扩展名"
    case .hash: "拷贝哈希"
    case .erase: "彻底删除…"
    case .transcribe: "转文字"
    case .openWith: "在 App 中打开"
    case .translateText: "翻译图中文字"
    case .pin: "钉到屏幕"
    case .cleanUp: "吸附到网格并整理"
    case .scanCode: "识别二维码"
    case .newBeside: "选中时也能新建文件"
    case .scripts: "自己的脚本"
    }
  }

  /// 行尾 ⓘ 里的说明（12-09 B1：原来每行一句「在哪右键」的小字去掉，预览就是说明；做法、规则挪进 ⓘ）
  var info: LocalizedStringResource {
    switch self {
    case .newFile:
      "里面有文本文件、Markdown、Word 文档、Excel 表格、PPT 演示文稿，和模板文件夹里放的文件；「从剪贴板新建」把剪贴板里的图存成 PNG、文字存成文本文件；「自定义后缀…」建一个任意后缀的空文件。建好后在访达里选中它、直接改名（要「辅助功能」授权）；重名的自动加「 2」。"
    case .copyPath:
      "完整路径、不加引号，选了几个就一行一个，空白处是这个文件夹的路径，替身是原身的路径；按住 ⌥ 右键是终端里能直接用的写法。拷好后刘海岛说一声，剪贴板历史里也有。"
    case .copyName: "带扩展名，几样就一行一个；按住 ⌥ 右键不带扩展名。"
    case .copyText: "只在选中的都是图片时出现；有二维码就拷它的内容。"
    case .transfer, .copyTo:
      "送到下面的常用文件夹、插着的 U 盘和外接盘，或者另选一个。不会覆盖：重名的自动加「 2」；搬得久时刘海岛显示进度、能停下，做完能撤销。"
    case .cut: "剪切之后，到别的文件夹空白处右键「粘贴」，或者在访达里按 ⌥⌘V；又拷了别的东西，剪切就作废。"
    case .compress:
      "一键打成 zip、7z、tar.gz，「其他格式和选项…」里还有 tar.xz、dmg、iso 和压缩级别。zip 里的中文名到别的系统上解开也不乱码，也不夹带 Mac 的隐藏文件；包里不带访达的标签、替身和自定义图标。"
    case .extract:
      "只在选中的都是压缩包时出现，带密码的先问密码。只有一样东西就放在包旁边，几样就放进和包同名的文件夹；按住 ⌥ 右键是「解压到…」。"
    case .fixNames: "只在名字像「ÖÐÎÄ」「╓╨╬─」这种乱码时出现，改回中文；刘海岛上能撤销。"
    case .showHidden: "替你在访达里按 ⇧⌘.，要「辅助功能」授权。"
    case .hide: "隐藏 / 取消隐藏选中的东西，隐藏 / 显示扩展名。点开头的文件本来就隐藏，不出现「取消隐藏」；隐藏了的在访达里按 ⇧⌘. 就能看到。"
    case .hash: "只给文件算 SHA-256、MD5 或 SHA-1，拷进剪贴板；剪贴板里原来有校验值就顺带比一下。"
    case .deskAlias: "原件挪了也照样打得开。"
    case .erase: "不进废纸篓、删了找不回来；每次都先问。"
    case .transcribe: "只在选中的都是音频或视频时出现；文字存在它旁边的同名 .md。"
    case .openWith: "下面「在 App 中打开」里列的每个 App 一项，比如「在“终端”中打开」。"
    case .translateText: "只在选中一张图时出现：认出图里的字，在翻译浮窗里出译文；认出的原文也记进剪贴板历史。"
    case .pin: "只在选中的都是图片时出现：钉在鼠标所在屏幕的中央，几张依次错开，一次最多 \(Self.maxPins) 张。"
    case .cleanUp:
      "文件夹窗口和桌面的空白处右键：图标改成吸附到网格，再按名称从角上排满；按住 ⌥ 右键是按修改日期，最新的在前。只有图标视图能整理。要「控制访达」授权，第一次用时系统会问；刘海岛上能撤销。"
    case .scanCode: "只在选中的都是图片时出现：把二维码、条码的内容拷进剪贴板，是网址的在刘海岛上能点开。"
    case .newBeside: "选中一个文件夹时建在它里面，选中别的建在旁边；能建的和空白处的「新建文件」一样。"
    case .scripts: "每个右键脚本一项，选中的东西交给它处理。脚本开头写一行「@kitty.finder」就会列在这里。"
    }
  }

  /// 开着没有（放在第一层、收进去都算开着）
  @MainActor var isOn: Bool { placement() != .off }

  /// 现在放在哪（没存过按 defaultOn / defaultTop）
  func placement(_ defaults: UserDefaults = .standard) -> Placement {
    guard defaults.object(forKey: prefsKey) as? Bool ?? defaultOn else { return .off }
    return defaults.object(forKey: topKey) as? Bool ?? defaultTop ? .top : .group
  }

  /// 设置页的菜单预览右键的是什么（12-09 B1）
  enum Target: CaseIterable {
    case file, image, archive, blank
  }

  /// 菜单里的一项：哪一项、同一项里的第几个（「在“X”中打开」一个 App 一个，「隐藏」「隐藏扩展名」是两个）
  struct Entry: Hashable, Identifiable {
    let item: FinderMenuItem
    var index = 0
    var id: String { "\(item.rawValue).\(index)" }
  }

  /// 按类型才出、出了就排在第一层最前面的（12-09 A2：按相关性排；同扩展 build 里的 typeSpecific）
  var isTypeSpecific: Bool {
    [.extract, .copyText, .scanCode, .translateText, .pin, .transcribe, .fixNames].contains(self)
  }

  /// 右键 target 时有没有这一项（同扩展的 build：哪一项在哪种右键里出，那边改了这里跟着改）。剪切过才有的粘贴不算（跟着「剪切」）
  func appears(in target: Target) -> Bool {
    switch self {
    case .copyPath, .openWith: true
    case .newFile, .showHidden, .cleanUp: target == .blank
    case .copyText, .scanCode, .translateText, .pin: target == .image
    case .extract: target == .archive
    case .compress: target == .file || target == .image
    // 只在音频、视频上 / 名字像乱码时才出：四种里都没有
    case .transcribe, .fixNames: false
    // 哪种右键里出是每个脚本自己写的（layout 的 scripts 给的就是这种右键里有的那几个）
    case .scripts: true
    case .copyName, .transfer, .copyTo, .cut, .hash, .hide, .deskAlias, .erase, .newBeside:
      target != .blank
    }
  }

  /// 右键 target 时没有这一项的话，它什么时候才有（设置页那一行变灰时写在名字后面）；有就是 nil
  func absence(in target: Target) -> LocalizedStringResource? {
    guard !appears(in: target) else { return nil }
    switch self {
    case .newFile, .showHidden, .cleanUp: return "空白处才有"
    case .copyText, .scanCode, .translateText, .pin: return "图片才有"
    case .extract: return "压缩包才有"
    case .transcribe: return "音频、视频才有"
    case .fixNames: return "名字乱码时才有"
    case .compress where target == .archive: return "压缩包不出"
    default: return "选中东西时才有"
    }
  }

  /// 右键 target 时我们那几项怎么摆（同扩展的 build，那边改了这里跟着改）：第一层的（按类型才出的排最前）和收进
  /// 「Kitty Tools ▸」的；顺序是菜单里的顺序，出不出看 appears。apps 是「在 App 中打开」列了几个，scripts 是这种右键里有的
  /// 脚本（在脚本列表里的序号）
  static func layout(
    _ target: Target, apps: Int, scripts: [Int] = [], placement: (FinderMenuItem) -> Placement
  ) -> (top: [Entry], group: [Entry]) {
    arrange(
      order(apps: apps, scripts: scripts).filter { $0.item.appears(in: target) },
      placement: placement)
  }

  /// 菜单里的先后（同扩展的 build）
  static func order(apps: Int, scripts: [Int]) -> [Entry] {
    let open =
      (0..<apps).map { Entry(item: .openWith, index: $0) }
      + scripts.map { Entry(item: .scripts, index: $0) }
    return
      [
        newFile, newBeside, copyPath, copyName, copyText, scanCode, translateText,
        pin, transcribe, transfer, copyTo, cut,
      ]
      .map { Entry(item: $0) }
      + [Entry(item: .compress), Entry(item: .extract), Entry(item: .fixNames)] + open
      + [
        Entry(item: .hash), Entry(item: .hide), Entry(item: .hide, index: 1),
        Entry(item: .deskAlias), Entry(item: .showHidden), Entry(item: .cleanUp),
        Entry(item: .erase),
      ]
  }

  /// 按放哪分成两层：第一层里按类型才出的排在最前
  static func arrange(_ entries: [Entry], placement: (FinderMenuItem) -> Placement) -> (
    top: [Entry], group: [Entry]
  ) {
    var typed: [Entry] = []
    var top: [Entry] = []
    var group: [Entry] = []
    for entry in entries {
      switch placement(entry.item) {
      case .top where entry.item.isTypeSpecific: typed.append(entry)
      case .top: top.append(entry)
      case .group: group.append(entry)
      case .off: break
      }
    }
    return (typed + top, group)
  }

  /// 旧版本（0.10.6 及以前）的写法换成新的（Prefs.migrate 里调：启动时、导入设置时；AppDelegate.settingsImported：同步落下后）。
  /// 只看持久域，只认旧版本才写得出的样子，跑几遍都一样：
  /// - 开着「收进一个子菜单」、每一项「放不放第一层」又一个都没存过：每一项都收进去。那个键不删——新版本不读它，留着的话
  ///   退回旧版本、和旧版本的电脑同步时那边照旧收着；不删也不会反复迁移（迁移过 topKey 就都存着了）。同步来一个旧版本写的
  ///   「收进子菜单」，这台调过放哪的不会被冲掉（评审：删掉它、见一次迁一次的话，两台会来回打架）；导入旧版本的文件时整类先换掉、
  ///   topKey 都没了，照样迁移；
  /// - 「移动到」「复制到」原来是一个开关：关着、复制到又没存过，复制到也关上（新的设置页改「移动到」时总把复制到的开关明写
  ///   下来，写不出这个样子）。ponytail: 和旧版本的电脑同步时，旧版本那边关了又开，这边只有「移动到」跟着开、「复制到」还关着
  ///   （旧版本不认 CopyTo）；都升级了就没有这回事
  static func migrateLegacy(_ defaults: UserDefaults, domain: [String: Any]) {
    if domain[Prefs.finderMenuGrouped] as? Bool == true,
      !allCases.contains(where: { domain[$0.topKey] != nil })
    {
      for item in allCases { defaults.set(false, forKey: item.topKey) }
    }
    if domain[transfer.prefsKey] as? Bool == false, domain[copyTo.prefsKey] == nil {
      defaults.set(false, forKey: copyTo.prefsKey)
    }
  }
}
