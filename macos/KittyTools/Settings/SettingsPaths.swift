// 说明里写到的「设置 › …」「系统设置 › …」给成能点的按钮（2026-12-30 用界面代替指路的文字）：ⓘ 的说明（InfoButton）和
// 橙字的提示下面各排一行，点了直接过去。路径从那段已经本地化好的字里认出来（中英两种界面都认），写说明时照常写路径，不用另外登记；
// 认不认得全在 SettingsPathsTests 里核对。

import SwiftUI

enum SettingsPaths {
  enum Target: Hashable {
    case page(SettingsPage)
    case item(SettingsItem)
    /// 系统设置里的一页（x-apple.systempreferences 后面那截）
    case system(String)
    /// 系统设置 › 隐私与安全性 里的一项
    case permission(Permissions.Kind)
  }

  struct Link: Hashable {
    /// 路径的最后一段：按钮上写的
    let name: String
    let target: Target

    var isSystem: Bool {
      switch target {
      case .page, .item: false
      case .system, .permission: true
      }
    }
  }

  /// 这段字里写到的路径，按出现的先后，同一处只要一次；同一个位置认最长的那条
  static func links(in text: String) -> [Link] {
    // 「设置 › 截图「截完图放哪」」和「设置 › 截图 › 截图历史」是同一种写法
    let text = text.replacing("「", with: " › ").replacing("“", with: "")
    let separator = " › "
    guard text.contains(separator) else { return [] }
    var links: [Link] = []
    var rest = Substring(text)
    while let mark = rest.range(of: separator) {
      let before = rest[..<mark.lowerBound]
      let after = rest[mark.upperBound...]
      let isSystem = before.hasSuffix(systemRoot)
      guard isSystem || before.hasSuffix(root) else {
        rest = after
        continue
      }
      let match = (isSystem ? systemEntries : ownEntries)
        .filter { after.hasPrefix($0.path) }
        .max { $0.path.count < $1.path.count }
      if let match {
        let link = Link(name: match.name, target: match.target)
        if !links.contains(link) { links.append(link) }
        rest = after.dropFirst(match.path.count)
      } else {
        rest = after
      }
    }
    return links
  }

  private typealias Entry = (path: String, name: String, target: Target)

  private static let root = String(localized: "设置")
  private static let systemRoot = String(localized: "系统设置")

  /// Kitty 的设置：每一页、每一行（子页里的行也写成「页 › 子页」，落到子页的第一行）
  private static let ownEntries: [Entry] = {
    var entries: [Entry] = SettingsPage.allCases.map { ($0.title, $0.title, .page($0)) }
    for item in SettingsItem.allCases {
      let title = String(localized: item.info.title)
      entries.append(("\(item.page.title) › \(title)", title, .item(item)))
      if case .subpage(let subpage) = item.place {
        let title = String(localized: subpage.title)
        let path = "\(item.page.title) › \(title)"
        if !entries.contains(where: { $0.path == path }) {
          entries.append((path, title, .item(item)))
        }
      }
    }
    return entries
  }()

  /// 系统设置：说明里写到过的那几页（x-apple.systempreferences 后面那截）
  private static let systemEntries: [Entry] = {
    let pages: [(LocalizedStringResource, String)] = [
      ("语言与地区", "com.apple.Localization-Settings.extension"),
      ("登录项与扩展", "com.apple.LoginItems-Settings.extension"),
      ("菜单栏", "com.apple.ControlCenter-Settings.extension"),
      ("声音", "com.apple.Sound-Settings.extension"),
      ("Spotlight", "com.apple.Spotlight-Settings.extension"),
      ("键盘", "com.apple.Keyboard-Settings.extension"),
      ("触控板", "com.apple.Trackpad-Settings.extension"),
      ("桌面与程序坞", "com.apple.Desktop-Settings.extension"),
      ("辅助功能", "com.apple.Accessibility-Settings.extension"),
    ]
    let general = String(localized: SettingsPage.general.titleResource)
    let privacy = Permissions.privacyPane
    let microphone = String(localized: "麦克风")
    let permissions: [(LocalizedStringResource, Permissions.Kind)] = [
      ("自动化", .automation), ("日历", .calendar), ("文件和文件夹", .filesAndFolders),
      ("完全磁盘访问权限", .fullDiskAccess),
    ]
    var entries: [Entry] = [(microphone, microphone, .permission(.microphone))]
    entries += pages.flatMap { page -> [Entry] in
      let title = String(localized: page.0)
      // 前两个在「通用」下面，别的都在最外层
      return [(title, title, .system(page.1)), ("\(general) › \(title)", title, .system(page.1))]
    }
    entries += permissions.map {
      let title = String(localized: $0.0)
      return ("\(privacy) › \(title)", title, .permission($0.1))
    }
    // 27.3 起「辅助功能」授权那一栏改了名：按钮上写的也跟着换
    let accessibility = Permissions.accessibilityPath
    entries.append(
      (
        accessibility, String(accessibility.dropFirst(privacy.count + 3)),
        .permission(.accessibility)
      ))
    entries.append((privacy, privacy, .system("com.apple.preference.security?Privacy")))
    return entries
  }()

  static func open(_ target: Target, in navigation: SettingsNavigation?) {
    switch target {
    case .page(let page): if !openPlugin(of: page, in: navigation) { navigation?.page = page }
    case .item(let item): if !openPlugin(of: item.page, in: navigation) { navigation?.open(item) }
    case .permission(let kind): kind.openSettings()
    case .system(let page):
      guard let url = URL(string: "x-apple.systempreferences:\(page)") else { return }
      NSWorkspace.shared.open(url)
    }
  }

  /// 没添加的插件没有自己的页：去插件页、亮出它那一行（同侧栏搜索）
  private static func openPlugin(of page: SettingsPage, in navigation: SettingsNavigation?) -> Bool
  {
    guard SettingsPage.absentPlugins().contains(page), let plugin = page.feature else {
      return false
    }
    navigation?.page = .plugins
    navigation?.focusedPlugin = plugin
    return true
  }
}

/// 一段说明里写到的路径，一条一个小按钮；没有路径时什么都不画。不在设置窗里时（没有导航）只列系统设置的
struct PathButtons: View {
  let text: String
  /// 点了以后先做的（ⓘ 收起自己那块说明）
  var willOpen: () -> Void = {}
  @Environment(SettingsNavigation.self) private var navigation: SettingsNavigation?

  var body: some View {
    let links = SettingsPaths.links(in: text).filter { navigation != nil || $0.isSystem }
    if !links.isEmpty {
      // 一段说明里最多两三条；放不下时一条一行
      ViewThatFits(in: .horizontal) {
        HStack(spacing: 6) { buttons(links) }
        VStack(alignment: .leading, spacing: 4) { buttons(links) }
      }
    }
  }

  private func buttons(_ links: [SettingsPaths.Link]) -> some View {
    ForEach(links, id: \.self) { link in
      Button {
        willOpen()
        SettingsPaths.open(link.target, in: navigation)
      } label: {
        HStack(spacing: 4) {
          Text(verbatim: link.name)
          Image(systemName: link.isSystem ? "arrow.up.forward" : "chevron.right")
            .imageScale(.small)
            .foregroundStyle(.secondary)
            .accessibilityHidden(true)
        }
      }
      .controlSize(.small)
      .help(link.isSystem ? "打开系统设置" : "")
    }
  }
}
