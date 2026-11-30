// 状态屏的一个「状态」（PLAN §10「状态屏」Z3 Z4）：标题、说明、图标、样式、电源、自动结束六项，加一个不变的 id；
// 不遮屏另有「鼠标和触控板也拦」（issue #60），告示、透出另有「显示时间」（issue #61）。
// 自带三个：清洁屏幕、请勿触碰、马上回来；用户改过的整张列表存在一个偏好键里（Prefs.statusScreenPresets，JSON），
// 没存过 / 解不出 / 为空时用自带的。读出来和导入的都过 sanitized：文件、偏好里的值按不可信输入对待。
// 图标是一个动画表情（Z15a，清单在 StatusEmoji.swift）：字段还叫 symbol、JSON 里的键不变，存的是表情 id；
// 第 5 批之前存的是系统符号名，sanitized 里换过来。
// 设置 › 状态屏改列表用的几个纯函数（加、删、挪、恢复自带的、详情页改一个）和列表行的摘要也在这里。
// nonisolated：设置导出文件里的值（SettingsArchive.Value，不绑主线程）要编解码它。

import Foundation

nonisolated struct StatusPreset: Codable, Hashable, Identifiable {
  /// 样式（Z5）。类型不叫 Style：免得在这个类型里把全 App 的设计刻度 `Style` 挡住
  enum Look: String, Codable, CaseIterable {
    /// 熄屏：纯黑，什么都不显示
    case blackout
    /// 告示：深色底 + 大字
    case sign
    /// 透出：屏幕压暗 + 大字
    case dim
    /// 不遮屏（2026-11-28 issue #60）：屏幕照常显示，只拦键盘（和可选的鼠标触控板），顶部一枚小胶囊说怎么退出。
    /// 存的时候写成透出 + clear 键（encode）：旧版本认不得这个样式，读成透出照样能用，不会整张列表解不出
    case clear

    var titleResource: LocalizedStringResource {
      switch self {
      case .blackout: "熄屏"
      case .sign: "告示"
      case .dim: "透出"
      case .clear: "不遮屏"
      }
    }
    var title: String { String(localized: titleResource) }

    /// 告示下面有没有那一行「几点开始 · 已经多久」（issue #61：只有告示、透出有；熄屏什么都不显示，不遮屏的胶囊上没有）
    var hasClock: Bool { self == .sign || self == .dim }

    /// 设置里选中这一种时下面的一句话
    var explanation: String {
      switch self {
      case .blackout: String(localized: "纯黑，什么都不显示，适合擦屏幕")
      case .sign: String(localized: "黑底大字，看不到屏幕内容")
      case .dim: String(localized: "屏幕压暗，还看得见后面的窗口")
      case .clear: String(localized: "屏幕照常显示，只拦键盘")
      }
    }
  }

  enum Power: String, Codable, CaseIterable {
    /// 照常：按系统设置睡眠、熄屏
    case normal
    /// 不睡眠（显示器照常熄）
    case awake
    /// 屏幕常亮（电脑也不睡眠）
    case displayOn

    var titleResource: LocalizedStringResource {
      switch self {
      case .normal: "照常"
      case .awake: "不睡眠"
      case .displayOn: "屏幕常亮"
      }
    }
    var title: String { String(localized: titleResource) }
  }

  /// 启动器使用记录、收藏按它认（改了会丢记录）：自带的固定 clean / busy / back
  var id: String
  var title: String
  var detail: String?
  /// 表情 id（StatusEmoji.ids 里的一个）或自己挑的系统表情（那个字，StatusEmoji.isCustom）；空 = 不要图标。
  /// 字段名和 JSON 里的键是第 5 批之前留下的（那时是系统符号名）。自己挑的系统表情在 JSON 里另放在 emoji 键、symbol 写空
  /// （encode）：0.7.x 落同步之前会收拾一遍、把认不得的 symbol 置空再当本机改动传回来，放在 symbol 里会把别的 Mac 上挑的抹掉；
  /// 放在它不认识的键里，它的同步认出「更新版本写的」，这一类先停、不动数据（mac-native §2 decodeExact）
  var symbol: String
  /// 没选图标的状态在菜单栏子菜单、启动器、设置列表里垫的系统符号：「只有几行字」（菜单项没图会和别的行对不齐）。
  /// 不用 textformat：它在中文系统上画成「格式」两个字（mac-whisker §3「图标」，设置页的截图自检里看到的就是）
  static let plainSymbol = "text.alignleft"
  var style: Look
  var power: Power
  /// 几分钟后自动结束（autoEndChoices 里的一个）；0 = 不结束
  var autoEndMinutes: Int
  /// 鼠标和触控板也拦（只在不遮屏样式里有得选；别的样式一直拦）。键盘一直拦（issue #60 拍板 B2）
  var blocksPointer = true

  /// 告示下面那一行「几点开始 · 已经多久 / 还剩多久」显示不显示（issue #61，2026-11-30：不想让人看出离开了多久）。
  /// 只在告示、透出里有得选；别的样式收拾成默认值（开）
  var showsTime = true

  /// 这一次告示下面有没有那一行时间
  var showsClock: Bool { style.hasClock && showsTime }

  /// 这一次拦不拦鼠标和触控板
  var stopsPointer: Bool { style != .clear || blocksPointer }

  /// 设置里样式下面那一句（不遮屏分拦不拦鼠标）
  var styleExplanation: String {
    if style == .clear, blocksPointer { return String(localized: "屏幕照常显示，拦住键盘、鼠标和触控板") }
    return style.explanation
  }

  static let autoEndChoices = [0, 5, 15, 30, 60]
  static let maxCount = 20
  static let maxTitle = 30
  static let maxDetail = 60
  /// id 的长度上限（它会进启动器的使用记录）
  static let maxID = 64

  /// 第 5 批之前图标是系统符号（20 个里选），现在是动画表情：意思对得上的换成对应的表情（旧名 → 表情 id；
  /// hourglass、zzz 两个旧名正好就是现在的 id，不用换），对不上的（刀叉、走路、摄像机、锤子、下载、警告、静音铃、耳机、
  /// 手柄）就是没选
  static let legacySymbols = [
    "sparkles": "glowing-star", "hand.raised.fill": "raised-hand", "clock.fill": "alarm-clock",
    "moon.fill": "sleeping-face", "cup.and.saucer.fill": "hot-beverage", "phone.fill": "telephone",
    "person.2.fill": "busts", "terminal.fill": "robot", "bolt.fill": "high-voltage",
  ]

  /// 存着的图标值 → 现在的表情 id（纯函数）：清单里的、自己挑的系统表情原样留着，旧的系统符号名换成对应的表情，其余不认识的置空
  static func emoji(for symbol: String) -> String {
    StatusEmoji.isValid(symbol) ? StatusEmoji.canonical(symbol) : legacySymbols[symbol] ?? ""
  }

  private enum CodingKeys: String, CodingKey {
    case id, title, detail, symbol, style, power, autoEndMinutes, emoji, clear, pointer, time
  }

  init(
    id: String, title: String, detail: String? = nil, symbol: String, style: Look, power: Power,
    autoEndMinutes: Int, blocksPointer: Bool = true, showsTime: Bool = true
  ) {
    self.id = id
    self.title = title
    self.detail = detail
    self.symbol = symbol
    self.style = style
    self.power = power
    self.autoEndMinutes = autoEndMinutes
    self.blocksPointer = blocksPointer
    self.showsTime = showsTime
  }

  /// 和自动生成的一样严（缺一个必需的键整个解不出），另外认 emoji 键：有就是自己挑的系统表情
  init(from decoder: Decoder) throws {
    let c = try decoder.container(keyedBy: CodingKeys.self)
    id = try c.decode(String.self, forKey: .id)
    title = try c.decode(String.self, forKey: .title)
    detail = try c.decodeIfPresent(String.self, forKey: .detail)
    symbol = try c.decode(String.self, forKey: .symbol)
    style = try c.decode(Look.self, forKey: .style)
    power = try c.decode(Power.self, forKey: .power)
    autoEndMinutes = try c.decode(Int.self, forKey: .autoEndMinutes)
    if let emoji = try c.decodeIfPresent(String.self, forKey: .emoji) { symbol = emoji }
    // 不遮屏：style 里写的是透出（给旧版本看的），clear 键说它其实是不遮屏
    if try c.decodeIfPresent(Bool.self, forKey: .clear) == true { style = .clear }
    blocksPointer = try c.decodeIfPresent(Bool.self, forKey: .pointer) ?? true
    showsTime = try c.decodeIfPresent(Bool.self, forKey: .time) ?? true
  }

  /// 图标是 0.7.1 认得的那 16 个之一（或没有）的状态编出来和以前一个字节不差（旧版本照常同步它）；别的（新加的 12 个、
  /// 动画表情包里的、系统表情）symbol 写空、图标放在 emoji 键
  func encode(to encoder: Encoder) throws {
    var c = encoder.container(keyedBy: CodingKeys.self)
    let custom = !symbol.isEmpty && !StatusEmoji.legacyIDs.contains(symbol)
    try c.encode(id, forKey: .id)
    try c.encode(title, forKey: .title)
    try c.encodeIfPresent(detail, forKey: .detail)
    try c.encode(custom ? "" : symbol, forKey: .symbol)
    // 不遮屏写成透出 + clear、pointer 两个键：别的样式编出来和以前一个字节不差（旧版本照常同步它们）；不遮屏的那一条
    // 旧版本读成透出，它的同步认出多了键、这一类先停、不动数据（mac-native §2 decodeExact）
    try c.encode(style == .clear ? Look.dim : style, forKey: .style)
    try c.encode(power, forKey: .power)
    try c.encode(autoEndMinutes, forKey: .autoEndMinutes)
    if custom { try c.encode(symbol, forKey: .emoji) }
    if style == .clear {
      try c.encode(true, forKey: .clear)
      try c.encode(blocksPointer, forKey: .pointer)
    }
    // 不显示时间才写 time 键（issue #61）：显示时间的（以前的全部）编出来和以前一个字节不差；旧版本读到不显示时间的照样显示，
    // 它的同步认出多了键、这一类先停（同上）
    if !showsTime { try c.encode(false, forKey: .time) }
  }

  /// 自带的四个（存进偏好、同步、导出的就是这份中文原文：拍板 D6 存原文、显示时翻。显示用 displayTitle / displayDetail，
  /// 按 id + 标题是不是自带标题的某种语言写法认出没改过的那几个）
  static let builtIn = [
    StatusPreset(
      id: "clean", title: "清洁屏幕", detail: nil, symbol: "glowing-star", style: .blackout,
      power: .normal, autoEndMinutes: 5),
    StatusPreset(
      id: "busy", title: "请勿触碰", detail: "电脑正在跑任务，别动键盘和鼠标", symbol: "raised-hand",
      style: .dim, power: .displayOn, autoEndMinutes: 0),
    StatusPreset(
      id: "back", title: "马上回来", detail: nil, symbol: "alarm-clock", style: .sign, power: .awake,
      autoEndMinutes: 0),
    // issue #60（2026-11-28）：擦键盘时屏幕照常显示、只拦键盘，5 分钟兜底自动结束；鼠标留着，用它按住胶囊就能退出
    StatusPreset(
      id: "keys", title: "清洁键盘", detail: nil, symbol: "glowing-star", style: .clear,
      power: .normal, autoEndMinutes: 5, blocksPointer: false),
  ]

  /// 把一张列表收拾成能用的（纯函数）：标题去首尾空白、换行当空格，空的整条丢掉、超过 30 字截断；说明同样收拾、最多 60 字、
  /// 空了就是没有；图标是旧的系统符号名的换成对应的表情、不在清单里的置空（emoji(for:)）；自动结束不是可选值的当「不结束」；
  /// id 为空、太长、重复的丢掉（留先出现的）；最多 20 个。结果可能是空的——用的地方（decode）退回自带的
  static func sanitized(_ presets: [StatusPreset]) -> [StatusPreset] {
    var seen: Set<String> = []
    var result: [StatusPreset] = []
    for var preset in presets {
      preset.title = String(oneLine(preset.title).prefix(maxTitle))
      guard !preset.title.isEmpty, !preset.id.isEmpty, preset.id.count <= maxID,
        seen.insert(preset.id).inserted
      else { continue }
      let detail = String(oneLine(preset.detail ?? "").prefix(maxDetail))
      preset.detail = detail.isEmpty ? nil : detail
      preset.symbol = emoji(for: preset.symbol)
      if !autoEndChoices.contains(preset.autoEndMinutes) { preset.autoEndMinutes = 0 }
      // 只有不遮屏才分拦不拦鼠标：别的样式收拾成默认值，内存里的和存下来再读回来的一样
      if preset.style != .clear { preset.blocksPointer = true }
      // 时间同理：只有告示、透出才分显示不显示
      if !preset.style.hasClock { preset.showsTime = true }
      result.append(preset)
      if result.count == maxCount { break }
    }
    return result
  }

  private static func oneLine(_ text: String) -> String {
    text.components(separatedBy: .newlines).joined(separator: " ")
      .trimmingCharacters(in: .whitespaces)
  }

  /// 偏好里存的数据 → 列表：没存过、解不出、收拾完一个不剩，都用自带的
  static func decode(_ data: Data?) -> [StatusPreset] {
    guard let data, let stored = try? JSONDecoder().decode([StatusPreset].self, from: data) else {
      return builtIn
    }
    let presets = sanitized(stored)
    return presets.isEmpty ? builtIn : presets
  }

  static func load(_ defaults: UserDefaults = .standard) -> [StatusPreset] {
    decode(defaults.data(forKey: Prefs.statusScreenPresets))
  }

  /// 导入时并进本机的列表：按 id 更新和添加、顺序先照文件里的，本机独有的接在后面（不删：那是用户自己写的东西，
  /// 同翻译服务、网页搜索两张列表的做法）；超过 maxCount 的由 sanitized 截掉后面的
  static func merged(_ incoming: [StatusPreset], into local: [StatusPreset]) -> [StatusPreset] {
    sanitized(incoming + local.filter { kept in !incoming.contains { $0.id == kept.id } })
  }

  /// 存进偏好的数据：收拾过的列表的 JSON
  static func encoded(_ presets: [StatusPreset]) -> Data? {
    try? JSONEncoder().encode(sanitized(presets))
  }

  static func save(_ presets: [StatusPreset], to defaults: UserDefaults = .standard) {
    defaults.set(encoded(presets), forKey: Prefs.statusScreenPresets)
  }

  // MARK: 设置 › 状态屏（纯函数；存之前 encoded 再收拾一遍）

  /// 「几分钟后自动结束」的叫法：「不结束」「5 分钟」「1 小时」
  static func autoEndTitle(_ minutes: Int) -> String {
    minutes == 0
      ? String(localized: "不结束")
      : minutes % 60 == 0
        ? String(localized: "\(minutes / 60) 小时") : String(localized: "\(minutes) 分钟")
  }

  /// 列表行的一行小字：样式 · 时间 · 电源 · 自动结束，显示时间、照常、不结束的那一段不写（「透出 · 屏幕常亮」
  /// 「熄屏 · 5 分钟后结束」「告示 · 不显示时间 · 不睡眠」）
  var summary: String {
    let time = style.hasClock && !showsTime ? String(localized: "不显示时间") : nil
    let power = power == .normal ? nil : power.title
    let end =
      autoEndMinutes == 0
      ? nil
      : String(
        localized: "statusScreen.endsAfter",
        defaultValue: "\(Self.autoEndTitle(autoEndMinutes))后结束",
        comment: "状态列表行的摘要：几分钟后自动结束（%@ 是「5 分钟」「1 小时」）")
    return [style.title, time, power, end].compactMap { $0 }.joined(separator: " · ")
  }

  /// 新加的状态：标题「新状态」（存进去就是用户的，按加的那一刻的语言写）、告示样式、不睡眠、不自动结束、不带图标
  static func new(id: String = UUID().uuidString) -> StatusPreset {
    StatusPreset(
      id: id, title: String(localized: "新状态"), detail: nil, symbol: "", style: .sign,
      power: .awake, autoEndMinutes: 0)
  }

  /// 加到末尾；已经有 maxCount 个就不加
  static func adding(_ preset: StatusPreset, to list: [StatusPreset]) -> [StatusPreset] {
    list.count < maxCount ? list + [preset] : list
  }

  /// 删掉一个；至少留一个（只剩一个时不删）
  static func removing(_ id: String, from list: [StatusPreset]) -> [StatusPreset] {
    list.count > 1 ? list.filter { $0.id != id } : list
  }

  /// 上移（-1）/ 下移（+1）一格；到头了、找不到都原样返回
  static func moving(_ id: String, by offset: Int, in list: [StatusPreset]) -> [StatusPreset] {
    guard let index = list.firstIndex(where: { $0.id == id }), list.indices.contains(index + offset)
    else { return list }
    var list = list
    list.swapAt(index, index + offset)
    return list
  }

  /// 列表里缺的自带状态（按 id 认：改过标题的也算还在）
  static func missingBuiltIns(in list: [StatusPreset]) -> [StatusPreset] {
    builtIn.filter { preset in !list.contains { $0.id == preset.id } }
  }

  /// 恢复自带的状态：缺的补到末尾，已有的不动；补到 maxCount 为止
  static func restoringBuiltIns(in list: [StatusPreset]) -> [StatusPreset] {
    Array((list + missingBuiltIns(in: list)).prefix(maxCount))
  }

  /// 删之前要不要确认：和自带的一模一样的不用（「恢复自带的状态」能原样加回来），自己加的、改过的要。
  /// 标题、说明是自带那段话的中文或英文写法都算没改过（英文界面里把标题框改成「Clean Screen」也还是原样）
  var isPristine: Bool {
    guard let original = Self.builtIn.first(where: { $0.id == id }) else { return false }
    var normalized = self
    if Self.builtInTitle(id).map(Self.spellings)?.contains(title) == true {
      normalized.title = original.title
    }
    if let detail, Self.builtInDetail(id).map(Self.spellings)?.contains(detail) == true {
      normalized.detail = original.detail
    }
    return normalized == original
  }

  // MARK: 自带的三个显示时翻（存的照旧是中文）

  /// 自带的标题（中文原文就是 builtIn 里存的；函数直接 return switch：赋给可选值的 switch 里的字只有第一个抽得进目录）
  static func builtInTitle(_ id: String) -> LocalizedStringResource? {
    switch id {
    case "clean": "清洁屏幕"
    case "busy": "请勿触碰"
    case "back": "马上回来"
    case "keys": "清洁键盘"
    default: nil
    }
  }

  static func builtInDetail(_ id: String) -> LocalizedStringResource? {
    switch id {
    case "busy": "电脑正在跑任务，别动键盘和鼠标"
    default: nil
    }
  }

  /// 一段自带的话有哪几种写法（中文原文、英文）：存着的是其中一种就算没改过
  static func spellings(_ text: LocalizedStringResource) -> [String] {
    [text.chinese, text.english]
  }

  /// 没改过的自带标题（存的是中文或英文写法）：按界面语言显示；改过的、自己加的是 nil
  var builtInTitle: LocalizedStringResource? {
    Self.builtInTitle(id).flatMap { Self.spellings($0).contains(title) ? $0 : nil }
  }

  /// 显示的标题：没改过的自带标题按界面语言翻（「清洁屏幕」在英文界面是 Clean Screen），别的照存的写
  var displayTitle: String { builtInTitle.map { String(localized: $0) } ?? title }

  /// 显示的说明（同 displayTitle）
  var displayDetail: String? {
    guard let detail, let text = Self.builtInDetail(id), Self.spellings(text).contains(detail)
    else { return detail }
    return String(localized: text)
  }

  /// 启动器里的标题：没改过的自带标题带上中英两种写法（中文界面里打英文也搜得到），别的是存的那段（%@，不翻）
  var titleResource: LocalizedStringResource { builtInTitle ?? "\(title)" }

  /// 详情页改了一个：按 id 换掉。标题只有空白时留着原来的标题——空标题存不下（sanitized 会把整条丢掉），
  /// 而输入框里删光了重打是常事
  static func updating(_ list: [StatusPreset], with draft: StatusPreset) -> [StatusPreset] {
    list.map { stored in
      guard stored.id == draft.id else { return stored }
      var next = draft
      if oneLine(draft.title).isEmpty { next.title = stored.title }
      return next
    }
  }

  /// 详情页里正在改的这一份有什么问题（页头的橙字；nil = 没问题）。不拦着改：存进去的是收拾过的
  var problem: String? {
    let title = Self.oneLine(title)
    if title.isEmpty { return String(localized: "还没填标题") }
    if title.count > Self.maxTitle {
      return String(localized: "标题最多 \(Self.maxTitle) 个字，后面的不会保存")
    }
    if Self.oneLine(detail ?? "").count > Self.maxDetail {
      return String(localized: "说明最多 \(Self.maxDetail) 个字，后面的不会保存")
    }
    return nil
  }
}
