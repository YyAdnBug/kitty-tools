// 访达右键里的每一项放哪（2026-11-08 右键扩充拍板 A2 起每项能关；2026-12-09「访达右键下一版」A3 起每项三选一：第一层 /
// 收进「Kitty Tools ▸」/ 不显示）。两个偏好键各管一半，都注册默认值（跟着导出、同步）：
// - 「finderMenu<名字>」显示不显示（defaultOn；0.8.0 起就有，旧版本导出的文件、同步来的照认）；
// - 「finderMenuTop<名字>」显示时放不放第一层（defaultTop，12-09 A2：常用的、按类型才出的放第一层，其余收进去）。
// 扩展读同样的键（注册的默认值它读不到：没存过就用它自己抄的默认值，FinderLinkTests 读扩展源码比对）。
// 旧的「全部收进一个子菜单」（Prefs.finderMenuGrouped）和「移动到」「复制到」共用一个开关（Transfer）由 migrateLegacy 换成新的写法。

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

  /// 三选一
  enum Placement: String, CaseIterable {
    case top, group, off
  }

  var prefsKey: String { "finderMenu" + rawValue }
  var topKey: String { "finderMenuTop" + rawValue }

  /// 没存过时显示不显示（拍板 A2：替身到桌面用的人少，默认关；E1–E4：隐藏文件、隐藏 / 扩展名、哈希、彻底删除也默认关）
  var defaultOn: Bool { ![.deskAlias, .showHidden, .hide, .hash, .erase].contains(self) }

  /// 没存过时放不放第一层（12-09 A2）：按类型才出的几项（用得上才出现）和新建文件、拷贝路径、移动到、压缩为在第一层；
  /// 「在“终端”中打开」这类写代码的人用的、默认关着的收进去
  var defaultTop: Bool {
    [.newFile, .copyPath, .copyText, .transfer, .compress, .extract, .fixNames, .transcribe]
      .contains(self)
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
    }
  }

  /// 设置里那一行的小字：在哪右键
  var detail: LocalizedStringResource {
    switch self {
    case .newFile: "文件夹窗口的空白处右键"
    case .copyPath: "右键文件、文件夹，或者文件夹窗口的空白处"
    case .copyName: "右键文件、文件夹；几样就一行一个，带扩展名"
    case .copyText: "右键图片：认出图里的字拷进剪贴板，有二维码就拷它的内容；只在选中的都是图片时出现"
    case .transfer: "右键文件、文件夹：送到下面的常用文件夹，或者另选一个"
    case .copyTo: "右键文件、文件夹：复制一份到下面的常用文件夹，或者另选一个"
    case .cut: "剪切之后，到别的文件夹空白处（或者右键那个文件夹）「粘贴」，或者在访达里按 ⌥⌘V"
    case .deskAlias: "在桌面上放一个替身，原件挪了也照样打得开"
    case .compress: "右键文件、文件夹：一键打成 zip、7z、tar.gz；「其他格式和选项…」里还有 tar.xz、dmg、iso 和压缩级别"
    case .extract: "右键 zip、7z、rar、tar.gz、iso、dmg 这类压缩包；带密码的 zip、dmg 会先问密码"
    case .fixNames: "只在名字像「ÖÐÎÄ」「╓╨╬─」这种乱码时出现，改回中文"
    case .showHidden: "文件夹窗口的空白处右键：替你在访达里按 ⇧⌘.，要「辅助功能」授权"
    case .hide: "右键文件、文件夹：隐藏 / 取消隐藏它，隐藏 / 显示扩展名"
    case .hash: "右键文件：算 SHA-256、MD5 或 SHA-1 拷进剪贴板；剪贴板里原来有校验值就顺带比一下"
    case .erase: "不进废纸篓、删了找不回来；一定先问一遍"
    case .transcribe: "右键音频、视频：转成文字，存在它旁边的同名 .md；只在选中的都是音频或视频、添加了「转文字」插件时出现"
    case .openWith: "下面列的每个 App 一项，比如「在“终端”中打开」"
    }
  }

  /// 开着没有（放在第一层、收进去都算开着）
  @MainActor var isOn: Bool { placement() != .off }

  /// 现在放在哪（没存过按 defaultOn / defaultTop）
  func placement(_ defaults: UserDefaults = .standard) -> Placement {
    guard defaults.object(forKey: prefsKey) as? Bool ?? defaultOn else { return .off }
    return defaults.object(forKey: topKey) as? Bool ?? defaultTop ? .top : .group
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
