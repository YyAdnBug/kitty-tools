// 菜单栏收纳（插件，2026-12-09 立项，PLAN §10「菜单栏收纳」）的纯函数：三段名单怎么存、新出现的 App 归哪段、这一刻该放行哪些。
// 执行层在 MenuBarTidy.swift；这里不碰系统，单测直接喂值（MenuBarSectionsTests）。
// - 27 上系统只认 App（一个 App 的几个图标一起收、一起出），所以名单按 bundle id 记、不按图标位置记：重启、换屏、系统升级后照样对得上
//   （各家 issue 里最多的「布局乱了」在这里不存在）。
// - 放行名单 = 在跑的 App 里这一刻不该藏的 + Kitty 自己；没什么要藏时不开白名单（开着会连带藏掉正在播放、麦克风提示这些系统图标）。

import CoreGraphics
import Foundation

nonisolated enum MenuBarSections {
  /// 一个 App 的图标放在哪段
  enum Section: String, CaseIterable, Codable, Sendable {
    /// 一直在菜单栏上
    case shown
    /// 收起：点小箭头、按快捷键时露出来
    case hidden
    /// 始终隐藏：⌥ 点小箭头、「全部展开」时才露出来
    case alwaysHidden
  }

  /// 新出现的 App（第一次见到它在菜单栏上有图标）归哪段（设置「新出现的图标」）
  enum NewApps: String, CaseIterable, Sendable {
    case shown, hidden
    /// 刘海岛上问一句；没答之前算常显
    case ask
  }

  /// 收起 / 展开到哪一步
  enum State: Equatable, Sendable {
    /// 「收起」「始终隐藏」都藏着
    case collapsed
    /// 露出「收起」的，「始终隐藏」照旧藏着
    case expanded
    /// 全部露出来（⌥ 点小箭头、麦克风 / 摄像头刚开始用时）
    case expandedAll
  }

  /// 这一刻要不要开白名单、放行哪些（排好序：比较「名单变没变」时不受顺序影响）
  struct Plan: Equatable, Sendable {
    var holds: Bool
    var allowed: [String]

    static let none = Plan(holds: false, allowed: [])
  }

  /// 输入法、VPN 这类系统的旧式图标：没写进名单时也算常显（27.0.1 实测放行 bundle id 就留下）
  static let systemExtras: Set<String> = [
    "com.apple.TextInputMenuAgent", "com.apple.systemuiserver",
  ]

  // MARK: - 存法

  /// 偏好里存的是一段 JSON：{bundle id: 段}；读不出来、认不得的段当没写（= 常显）
  static func decode(_ text: String) -> [String: Section] {
    guard let data = text.data(using: .utf8),
      let raw = try? JSONSerialization.jsonObject(with: data) as? [String: String]
    else { return [:] }
    var map: [String: Section] = [:]
    for (bundle, value) in raw where isBundleID(bundle) {
      if let section = Section(rawValue: value) { map[bundle] = section }
    }
    return map
  }

  /// 键排好序：同一份名单编出来字节一样（导出、比较都不受字典顺序影响）
  static func encode(_ map: [String: Section]) -> String {
    let raw = map.filter { isBundleID($0.key) }.mapValues(\.rawValue)
    guard let data = try? JSONSerialization.data(withJSONObject: raw, options: [.sortedKeys]) else {
      return ""
    }
    return String(decoding: data, as: UTF8.self)
  }

  /// 像个 bundle id（导入的文件是不可信输入）：不空、不太长、只有字母数字和 .-_
  static func isBundleID(_ text: String) -> Bool {
    guard !text.isEmpty, text.utf8.count <= 255 else { return false }
    return text.unicodeScalars.allSatisfy {
      ($0.isASCII && CharacterSet.alphanumerics.contains($0)) || $0 == "." || $0 == "-" || $0 == "_"
    }
  }

  // MARK: - 归哪段

  /// 没写进名单的 App 算哪段：全算常显（新出现的那一刻由 placement 决定要不要写进去）
  static func section(of bundle: String, in map: [String: Section]) -> Section {
    map[bundle] ?? .shown
  }

  /// 第一次见到一个有图标的 App 时写进名单的段；nil = 先不写（要问，或者是第一次扫：已有的一律常显，不替用户藏）
  static func placement(rule: NewApps, firstScan: Bool) -> Section? {
    if firstScan { return .shown }
    switch rule {
    case .shown: return .shown
    case .hidden: return .hidden
    case .ask: return nil
    }
  }

  // MARK: - 放行哪些

  /// 这一刻的放行名单。running：在跑的 App 的 bundle id；own：Kitty 自己（小箭头和 Kitty 的图标一直在）；
  /// revealing：从面板里点开、临时放出来的那几个（收着时也放行，菜单关了再收回去）
  static func plan(
    running: some Sequence<String>, sections: [String: Section], state: State, own: String,
    revealing: Set<String> = []
  ) -> Plan {
    let hides: Set<Section> =
      switch state {
      case .collapsed: [.hidden, .alwaysHidden]
      case .expanded: [.alwaysHidden]
      case .expandedAll: []
      }
    var allowed = Set<String>()
    var hidesSomething = false
    for bundle in running where bundle != own {
      if hides.contains(section(of: bundle, in: sections)), !revealing.contains(bundle) {
        hidesSomething = true
      } else {
        allowed.insert(bundle)
      }
    }
    guard hidesSomething else { return .none }
    allowed.insert(own)
    return Plan(holds: true, allowed: allowed.sorted())
  }

  /// 小箭头点一下之后到哪一步：收着 → 露出「收起」的；露着 → 收起。⌥ 点：收着 → 全部露出来
  static func toggled(_ state: State, all: Bool) -> State {
    switch state {
    case .collapsed: all ? .expandedAll : .expanded
    case .expanded: all ? .expandedAll : .collapsed
    case .expandedAll: .collapsed
    }
  }

  // MARK: - 别的收纳工具

  /// 认得出的别的菜单栏收纳工具（bundle id 开头）：它们在跑时不收，两边的白名单 / 分隔线会互相顶掉。
  /// ponytail: 只认得这几个常见的（Bartender、Ice、Thaw、Hidden Bar、SaneBar、Dozer、Vanilla）；别的认不出就照常收
  static let rivals = [
    "com.surteesstudios.Bartender", "com.jordanbaird.Ice", "com.stonerl.Thaw",
    "com.dwarvesv.minimalbar", "com.sanebar.app", "com.mortennn.Dozer", "net.matthewpalmer.Vanilla",
  ]

  static func isRival(_ bundle: String) -> Bool {
    rivals.contains { bundle.hasPrefix($0) }
  }

  /// 系统只认装在「应用程序」文件夹里的 App 的放行（27.0.1 实测：放在别处的照样被藏）
  static func isInApplications(_ path: String) -> Bool {
    path.hasPrefix("/Applications/") || path.hasPrefix("/System/")
  }

  // MARK: - 15–26：两条分隔线

  /// 两条分隔线这一刻多宽：nil = 露着（画细线、按内容宽），数 = 撑开把它左边的推出屏幕。宽度照 Hidden Bar：最宽那块屏的两倍、
  /// 500–10,000 点（系统给状态栏项的长度封顶 10,000）
  static func dividerLengths(_ state: State, widestScreen: CGFloat) -> (
    hidden: CGFloat?, always: CGFloat?
  ) {
    let push = max(500, min(2 * widestScreen, 10_000))
    switch state {
    // 收起那条撑开时，始终隐藏那条本来就在它左边、一起出了屏，不用再撑
    case .collapsed: return (push, nil)
    case .expanded: return (nil, push)
    case .expandedAll: return (nil, nil)
    }
  }

  /// 一个 App 的图标有没有被刘海挡住（15–26：放不下的图标落在刘海后面、系统不画；27 由系统的「«」管）。
  /// frames、notches 都是辅助功能的坐标（左上角为原点）；只看和刘海那一块有没有重叠，推出屏幕的（我们收起的）不算
  static func coveredByNotch(_ frames: [CGRect], notches: [CGRect]) -> Bool {
    frames.contains { frame in
      notches.contains { notch in
        frame.width > 0 && frame.maxX > notch.minX && frame.minX < notch.maxX
          && frame.minY < notch.maxY + 4 && frame.maxY > notch.minY - 4
      }
    }
  }

  // MARK: - 面板（第 3 批）

  /// 点小箭头做什么（设置「点小箭头」）
  enum Click: String, CaseIterable, Sendable {
    /// 在菜单栏上露出来
    case bar
    /// 打开收起图标的面板
    case panel
    /// 有刘海的屏上用面板（露出来的会挤到刘海后面），别的屏在菜单栏上露出来
    case auto
  }

  /// 面板开在哪（快捷键、菜单、启动器打开的；点小箭头的一律挂在小箭头下面）
  enum PanelPlace: String, CaseIterable, Sendable {
    case chevron, pointer, top
  }

  /// 字母直达：每个图标一个字母，先取名字的第一个字母（中文名先转成拼音），撞了取名字里下一个，再不行按 A–Z 补；
  /// 26 个用完的没有。键在面板里不带修饰键按
  static func hints(for names: [String]) -> [Character?] {
    var used = Set<Character>()
    var result: [Character?] = Array(repeating: nil, count: names.count)
    let letters = names.map { name -> [Character] in
      let latin = name.applyingTransform(.toLatin, reverse: false) ?? name
      let plain = latin.applyingTransform(.stripDiacritics, reverse: false) ?? latin
      return plain.uppercased().filter { $0.isASCII && $0.isLetter }
    }
    // 先给每个名字的第一个字母，再轮到名字里别的字母，最后 A–Z：前面的名字不会抢走后面名字的首字母
    for (index, word) in letters.enumerated() {
      if let first = word.first, !used.contains(first) {
        result[index] = first
        used.insert(first)
      }
    }
    let alphabet = (UInt8(ascii: "A")...UInt8(ascii: "Z")).map { Character(UnicodeScalar($0)) }
    for (index, word) in letters.enumerated() where result[index] == nil {
      if let next = (word + alphabet).first(where: { !used.contains($0) }) {
        result[index] = next
        used.insert(next)
      }
    }
    return result
  }

  /// 面板里的一组：自己起名的分组在前（按名字排），然后「收起」「始终隐藏」；空的组不出
  struct PanelGroup: Equatable, Sendable {
    /// nil = 段名（收起 / 始终隐藏，界面上翻）；有字 = 用户起的分组名
    var name: String?
    var section: Section
    var items: [String]
  }

  /// 把面板里的图标（编号、App、段）按分组排好
  static func panelGroups(
    _ items: [(id: String, bundle: String, section: Section)], groups: [String: String]
  ) -> [PanelGroup] {
    var named: [String: [String]] = [:]
    var hidden: [String] = []
    var always: [String] = []
    for item in items {
      if let name = groups[item.bundle] {
        named[name, default: []].append(item.id)
      } else if item.section == .alwaysHidden {
        always.append(item.id)
      } else {
        hidden.append(item.id)
      }
    }
    let custom = named.keys.sorted { $0.localizedStandardCompare($1) == .orderedAscending }.map {
      PanelGroup(name: $0, section: .hidden, items: named[$0] ?? [])
    }
    return
      (custom + [
        PanelGroup(name: nil, section: .hidden, items: hidden),
        PanelGroup(name: nil, section: .alwaysHidden, items: always),
      ]).filter { !$0.items.isEmpty }
  }

  /// 分组名单存法：{bundle id: 分组名} 的 JSON；名字去掉首尾空白、最多 40 个字，空的不算
  static func decodeGroups(_ text: String) -> [String: String] {
    guard let data = text.data(using: .utf8),
      let raw = try? JSONSerialization.jsonObject(with: data) as? [String: String]
    else { return [:] }
    var map: [String: String] = [:]
    for (bundle, name) in raw where isBundleID(bundle) {
      if let clean = groupName(name) { map[bundle] = clean }
    }
    return map
  }

  static func encodeGroups(_ map: [String: String]) -> String {
    let clean = map.filter { isBundleID($0.key) }.compactMapValues(groupName)
    guard let data = try? JSONSerialization.data(withJSONObject: clean, options: [.sortedKeys])
    else {
      return ""
    }
    return String(decoding: data, as: UTF8.self)
  }

  /// 收拾一个分组名：去首尾空白、换行，截到 40 个字；空的 nil
  static func groupName(_ text: String) -> String? {
    let trimmed = text.components(separatedBy: .newlines).joined(separator: " ")
      .trimmingCharacters(in: .whitespaces)
    return trimmed.isEmpty ? nil : String(trimmed.prefix(40))
  }

  /// 展开后过多久自己收回（设置的档；0 = 不自动收回）
  static let rehideChoices = [5, 10, 30, 0]
}
