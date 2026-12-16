// 菜单栏收纳的搜索（PLAN §10「菜单栏收纳」D9，第 4 批）：启动器和面板里搜菜单栏图标，连它们菜单里打开过的项。
// - 图标：设置页扫到的每个 App 的每个图标一行（收着的、露着的都算），按 App 名字配（中文认拼音）。
// - 菜单里的项：图标的菜单是点开时才建的，没法事先列；从面板 / 启动器打开过一次的，MenuBarTidy 当场读一遍记下来
//   （MenuBarSections.cleanMenu 收拾过、只记标题），以后直接搜得到。只打 App 名字时不列它菜单里的每一项（几十行挤掉别的结果）：
//   至少一个词要对上那一项的标题，别的词对上 App 名字或上级菜单（「clash 全局」）。
// - 行的种类是 LauncherItem.Kind.menuBarItem（目标见那里）；排在本地结果后面，不当默认选中的第一行（同前台 App 的菜单项）。

import AppKit

enum MenuBarSearch {
  /// 最多列几行（同前台 App 的菜单项）
  static let limit = 5

  /// 一行和它配的时候用的：标题的名字、缩写，App 名字和上级菜单（折叠过、含拼音）
  struct Row {
    let item: LauncherItem
    let context: [String]
  }

  /// 图标一个一行；names：bundle id#第几个 → 显示的名字（同面板），paths：App 的路径（画图标）
  static func iconRows(
    _ icons: [(key: String, name: String)], paths: [String: String],
    resources: [String: LocalizedStringResource] = [:]
  ) -> [Row] {
    icons.compactMap { key, name in
      guard let (bundle, _) = MenuBarSections.iconKey(key) else { return nil }
      let aliases = name == "Wi-Fi" ? ["wifi", "Wi‑Fi"] : []
      let terms = LauncherItem.searchTerms(name, resources[key], aliases: aliases)
      var item = LauncherItem(
        kind: .menuBarItem, target: key, title: name, subtitle: String(localized: "菜单栏图标"),
        names: terms.names, initials: terms.initials)
      item.payload = paths[bundle]
      return Row(item: item, context: [])
    }
  }

  /// 记下来的菜单项一项一行：标题是最后一级，副标题「App › 上级菜单」
  static func menuRows(
    _ menus: [String: [[String]]], names: [String: String], paths: [String: String]
  ) -> [Row] {
    menus.sorted { $0.key < $1.key }.flatMap { key, entries -> [Row] in
      guard let (bundle, _) = MenuBarSections.iconKey(key), let app = names[key] else { return [] }
      return entries.compactMap { path -> Row? in
        guard let title = path.last else { return nil }
        let terms = LauncherItem.searchTerms(title, chinese: nil, english: nil)
        var item = LauncherItem(
          kind: .menuBarItem, target: key + "\n" + path.joined(separator: "\u{1F}"), title: title,
          subtitle: ([app] + path.dropLast()).joined(separator: " › "), names: terms.names,
          initials: terms.initials)
        item.payload = paths[bundle]
        let context = ([app] + path.dropLast()).flatMap { segment in
          [LauncherMatch.fold(segment), AppCatalog.pinyin(segment).map(\.full)].compactMap { $0 }
        }
        return Row(item: item, context: context)
      }
    }
  }

  /// 按查询挑出来、排好。图标：照普通结果配名字；菜单项：至少一个词对上标题，别的词对上 App 名字或上级菜单
  static func matched(_ rows: [Row], query: String, limit: Int = limit) -> [LauncherItem] {
    let tokens = LauncherMatch.tokens(query).map(String.init)
    guard !tokens.isEmpty else { return [] }
    let scored = rows.enumerated().compactMap { index, row -> (LauncherItem, Double, Int)? in
      guard row.item.target.contains("\n") else {
        let score = LauncherMatch.score(query, item: row.item)
        return score > 0 ? (row.item, score + 1, index) : nil
      }
      var titled: [String] = []
      for token in tokens {
        if LauncherMatch.score(token, item: row.item) > 0 {
          titled.append(token)
        } else if !row.context.contains(where: { $0.contains(LauncherMatch.fold(token)) }) {
          return nil
        }
      }
      guard !titled.isEmpty else { return nil }
      return (row.item, LauncherMatch.score(titled.joined(separator: " "), item: row.item), index)
    }
    // 同分时图标在前（score + 1）、再按原来的先后
    return scored.sorted { $0.1 != $1.1 ? $0.1 > $1.1 : $0.2 < $1.2 }.prefix(limit).map(\.0)
  }

  /// 启动器那一行的目标 → 哪个图标（bundle id#第几个）、要按菜单里的哪一项（nil = 只打开菜单）
  static func target(_ target: String) -> (key: String, path: [String]?)? {
    let parts = target.split(separator: "\n", maxSplits: 1).map(String.init)
    guard let key = parts.first, MenuBarSections.iconKey(key) != nil else { return nil }
    let path = parts.count > 1 ? parts[1].components(separatedBy: "\u{1F}") : nil
    return (key, path?.isEmpty == false ? path : nil)
  }
}
