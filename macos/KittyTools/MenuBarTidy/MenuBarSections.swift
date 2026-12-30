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

  /// 15–26：App 重开以后图标跑到左边那几段去了（有的不让系统记位置，重开一律排到最左），该挪回哪段；往右跑的是系统照记着的
  /// 位置摆的，不管。was：原来在哪段（没记过 nil），now：重开后在哪段（没量到 nil）。
  /// isNew：第一次见到的，was 是照设置给它定的（home），在哪边都挪过去
  static func strayed(was: Section?, now: Section?, isNew: Bool = false) -> Section? {
    if isNew { return now == nil || was == now ? nil : was }
    guard let was, let now, let before = Section.allCases.firstIndex(of: was),
      let after = Section.allCases.firstIndex(of: now), after > before
    else { return nil }
    return was
  }

  /// 15–26：没记过的图标是不是真的第一次出现。系统把没见过的排在最左；左边还有早就在的（old：窗口号），是系统记得它的位置，
  /// 用户以前摆过（升级、换电脑以后才第一次打开的），别挪。
  /// ponytail: 收着的里面排在最左的那一个（升级上来还没记过、后来才打开的）分不清，照新的算，会挪出来；要分清得先给每个图标
  /// 记一份「升级之前就见过」的名单
  static func isNew(_ item: StatusWindow, in all: [StatusWindow], old: Set<CGWindowID>) -> Bool {
    !all.contains {
      $0.id != item.id && old.contains($0.id) && $0.frame.maxX <= item.frame.minX + 1
    }
  }

  /// 15–26：一个图标记着的段这一次怎么改。没记过的记现在的；全部重记时（learning：用户刚 ⌘ 拖过）照现在的，跑了位、等着挪回去、
  /// 还落在那儿的（strayedTo）除外——那不是用户放的
  static func remembered(
    _ was: Section?, now: Section, learning: Bool, strayedTo: Section?
  ) -> Section {
    guard let was else { return now }
    return learning && strayedTo != now ? now : was
  }

  /// 设置和面板共用的归类动作。
  static func moveTitle(_ section: Section, always: Bool) -> LocalizedStringResource {
    switch section {
    case .shown: "移到常显"
    case .hidden: "移到收起"
    case .alwaysHidden: always ? "移到始终隐藏" : "开启并移到始终隐藏"
    }
  }

  enum LoanAction { case none, reclassify, restore }

  static func loanAction(borrowed: String?, moving key: String) -> LoanAction {
    guard let borrowed else { return .none }
    return borrowed == key ? .reclassify : .restore
  }

  /// 从 15–26 升到 27：那边分段只体现在位置上，27 的名单是空的，照记着的（places：iconKey 或系统图标的标识 → 段）写一份，不然
  /// 收起的全露出来（Ice #1006）。一个 App 的几个图标取露得最多的那一段；系统菜单栏进程名下认不出是谁的不管
  static func list(from places: [String: Section]) -> [String: Section] {
    var list: [String: Section] = [:]
    for (key, section) in places {
      guard let bundle = iconKey(key)?.bundle ?? extraKey(key).map(systemBundle),
        isBundleID(bundle), !systemHosts.contains(bundle),
        extraKey(bundle) == nil || systemNumber(bundle: bundle) != nil
      else { continue }
      list[bundle] = strayed(was: section, now: list[bundle]) ?? list[bundle] ?? section
    }
    return list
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

  /// 15–26：第一次见到的图标归哪段（设置「新出现的图标」）。系统把它排在最左，不挪就落进收起、开着始终隐藏时落进始终隐藏。
  /// 问我：没答之前留在收起里（先挪出来、答了再挪回去，指针要跳两次），系统摆在右边的不动
  static func home(rule: NewApps, now: Section) -> Section {
    switch rule {
    case .shown: .shown
    case .hidden: .hidden
    case .ask: now == .shown ? .shown : .hidden
    }
  }

  // MARK: - 放行哪些

  /// 这一刻的放行名单。running：在跑的 App 的 bundle id；own：Kitty 自己（小箭头和 Kitty 的图标一直在）；
  /// revealing：从面板里点开、临时放出来的、条件满足的、刚打开先露一下的那几个（收着时也放行）；
  /// hiding：演示模式时的敏感 App（第 5 批 D11）——什么状态都藏，revealing 也放不出来；ahead：名单里一直显示、此刻不一定在跑的，也先放行——
  /// 图标在它放行之前就建好的话，系统不摆出来（别家 27 上实测），等我们看见它启动再放行就晚了
  static func plan(
    running: some Sequence<String>, sections: [String: Section], state: State, own: String,
    revealing: Set<String> = [], hiding: Set<String> = [], ahead: Set<String> = []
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
      if hiding.contains(bundle)
        || (hides.contains(section(of: bundle, in: sections)) && !revealing.contains(bundle))
      {
        hidesSomething = true
      } else {
        allowed.insert(bundle)
      }
    }
    guard hidesSomething else { return .none }
    allowed.insert(own)
    allowed.formUnion(ahead.subtracting(hiding))
    return Plan(holds: true, allowed: allowed.sorted())
  }

  /// 手上这份名单（old）换成 next 有没有必要：只是有 App 退了的话不用，多放着它没关系。反复重启的小助手会让系统菜单栏进程一直忙着
  /// 换名单，别家在 27 上见过点图标都没反应
  static func covers(_ old: Plan, _ next: Plan, running: some Sequence<String>) -> Bool {
    guard old.holds, next.holds else { return false }
    let have = Set(old.allowed)
    return have.isSuperset(of: next.allowed)
      && have.subtracting(next.allowed).isDisjoint(with: running)
  }

  /// 小箭头点一下之后到哪一步：收着 → 露出「收起」的；露着 → 收起。⌥ 点：收着 → 全部露出来
  static func toggled(_ state: State, all: Bool) -> State {
    switch state {
    case .collapsed: all ? .expandedAll : .expanded
    case .expanded: all ? .expandedAll : .collapsed
    case .expandedAll: .collapsed
    }
  }

  /// 点菜单栏空白处之后到哪一步（照 Ice 0.6.2）：收着 → 露出「收起」的；露着、开着「始终隐藏」→ 连它一起露；全露着 → 收起
  static func emptyClicked(_ state: State, always: Bool) -> State {
    switch state {
    case .collapsed: .expanded
    case .expanded: always ? .expandedAll : .collapsed
    case .expandedAll: .collapsed
    }
  }

  /// 点菜单栏空白处这一下做什么
  enum EmptyClick: Equatable {
    /// 不做：面板开着，这一下是去关它的（面板自己点外面就收）
    case none
    /// 打开收起图标的面板
    case panel
    /// 在菜单栏上换到这一步
    case move(State)
  }

  /// 点空白处（照 Thaw：跟着「点小箭头」那一项，2026-12-18 用户）：该用面板（panel：有刘海的屏上、或选了「打开面板」）时收着
  /// 就开面板——在刘海屏上原地展开，露出来的挤到刘海后面、被系统收进「«」，看着像点了没反应；露着（悬停、滚动、快捷键展开的）
  /// 照 emptyClicked 往下走。panelOpen：点下去时面板开着或刚被这一下关掉
  static func emptyClick(_ state: State, always: Bool, panel: Bool, panelOpen: Bool) -> EmptyClick {
    if panelOpen { return .none }
    if panel, state == .collapsed { return .panel }
    return .move(emptyClicked(state, always: always))
  }

  /// 「始终隐藏」那一段关着（默认，照 Ice 0.11.3）时，名单里记成始终隐藏的算收起：点小箭头就露出来
  static func effective(_ map: [String: Section], always: Bool) -> [String: Section] {
    always ? map : map.mapValues { $0 == .alwaysHidden ? .hidden : $0 }
  }

  // MARK: - 照 Ice：Kitty 图标就是界线（2026-12-12 用户「尽量保持和 ice 的操作一样」）

  /// 第一次添加时（27）：Kitty 图标左边的 App 都收起，右边的常显（Ice 第一次打开时它左边的全收起）。boundary：Kitty 图标的左边沿
  /// （和 frames 同一根 x 轴）。一个 App 有图标在右边就算常显；已经记成收起 / 始终隐藏的不动；输入法、SystemUIServer 不收
  static func firstLayout(
    _ apps: [(bundle: String, frames: [CGRect])], boundary: CGFloat, existing: [String: Section]
  ) -> [String: Section] {
    var next = existing
    for app in apps where !systemExtras.contains(app.bundle) {
      // 系统溢出收着的、还没摆好的看不出在哪边
      let frames = app.frames.filter(isPlaced)
      guard !frames.isEmpty, section(of: app.bundle, in: existing) == .shown else { continue }
      next[app.bundle] = isLeft(frames, of: boundary) ? .hidden : .shown
    }
    return next
  }

  /// 按住 ⌘ 把一个 App 的图标拖完（27）：从右边拖到 Kitty 图标左边 = 收起（本来是始终隐藏的不变），从左边拖到右边 = 常显；
  /// 没越过 Kitty（只点了一下、在同一边换个位置）不变 nil——27 上新图标一律排在最左，左边本来就有常显的
  static func dropped(wasLeft: Bool, isLeft: Bool, current: Section) -> Section? {
    guard wasLeft != isLeft else { return nil }
    if isLeft { return current == .shown ? .hidden : nil }
    return current == .shown ? nil : .shown
  }

  /// 图标全在界线左边（留 1 点的误差：紧挨着的那个不算越过）
  static func isLeft(_ frames: [CGRect], of boundary: CGFloat) -> Bool {
    frames.allSatisfy { $0.maxX <= boundary + 1 }
  }

  /// 15–26：自家图标在系统记位置那根轴上的位置（离屏幕右边多远，越大越靠左）。按此刻的左沿算，加 1 就一定在它左边；
  /// 系统存的旧值只在建的那一刻作数，之后系统图标一多实际位置就被挤动（2026-12-17 用户在 26 上：竖线照旧值摆到了 Kitty 右边，
  /// 一收起连 Kitty 一起推走），量不到才用存的；都没有 nil
  static func anchorPosition(stored: Double?, frame: CGRect?, screenMaxX: CGFloat) -> Double? {
    if let frame, frame.width > 0 { return Double(screenMaxX - frame.minX) }
    return stored
  }

  /// 15–26：重摆挡着自家图标的线之后两条线各记在哪（离屏幕右边多远，越大越靠左）：只动挡着的那条，另一条照原来记的；
  /// 竖线紧贴自家图标左边（anchor + 1），双线要在竖线左边，不在就挪到竖线紧左边。原来没记过、也不用挪的照旧 nil
  static func reseated(
    hidden: Double?, always: Double?, anchor: Double, hiddenBehind: Bool, alwaysBehind: Bool
  ) -> (hidden: Double?, always: Double?) {
    let nextHidden = hiddenBehind ? anchor + 1 : hidden
    guard let always else {
      return (nextHidden, alwaysBehind ? (nextHidden ?? anchor + 1) + 1 : nil)
    }
    let floor = (nextHidden ?? anchor + 1) + 1
    return (nextHidden, alwaysBehind || always < floor ? floor : always)
  }

  /// 15–26：自家图标（画着的小箭头）落在了某条分隔线左边——这时撑开那条线会把它一起推出屏幕、再也点不开
  /// （2026-12-17 用户在 26 上报的）。同 Ice 的 enforceControlItemOrder、Thaw 2 的 storedHiddenPositionIsOrdered：系统自己会存出
  /// 颠倒的顺序。线和图标不在同一条菜单栏上（换屏的那一下）、量不到都算没有
  static func controlBehind(lines: [CGRect], control: CGRect?, screens: [CGRect] = []) -> Bool {
    guard let control, control.width > 0 else { return false }
    return lines.contains {
      $0.width > 0 && abs($0.midY - control.midY) < 30 && control.minX < $0.maxX - 1
        && !isElsewhere(control, from: [$0], screens: screens)
    }
  }

  /// 连着看到自家图标挡在线左边几秒了。线缩回以后才看出它报的是别的屏上的位置（elsewhere）时先停在原数：清零的话马上又收起，线一撑开
  /// 又看着像挡着，几秒闪一轮
  static func behindTicks(_ ticks: Int, behind: Bool, elsewhere: Bool) -> Int {
    behind ? ticks + 1 : elsewhere && ticks >= 2 ? ticks : 0
  }

  /// 几块屏左右并排时，这个框和这几条线不在同一块屏上：点进另一块屏、睡醒后的一两秒，同一排的状态栏项会报着不同屏上的位置（别家 26 上的
  /// 日志），横坐标比不出谁左谁右。有线撑开着时，被推出去的图标本来就会落进左边那块屏的坐标里，那时只认在线右边那块屏上的。
  /// 只看横坐标：辅助功能和屏幕的纵坐标不是一个原点
  static func isElsewhere(_ frame: CGRect, from lines: [CGRect], screens: [CGRect]) -> Bool {
    func on(_ screen: CGRect, _ frame: CGRect) -> Bool {
      screen.minX < frame.maxX && frame.maxX <= screen.maxX
    }
    let here = screens.filter { screen in lines.contains { on(screen, $0) } }
    guard let edge = lines.map(\.maxX).max(), !here.isEmpty,
      screens.contains(where: { on($0, frame) }), !here.contains(where: { on($0, frame) })
    else { return false }
    return lines.allSatisfy { $0.width < 100 } || frame.midX > edge
  }

  /// 15–26：两条线此刻实际在系统记位置那根轴上的哪儿（右沿离屏幕右边多远 + 1，越大越靠左；同系统自己记的写法）。系统只在用户拖它自己时
  /// 才更新存的值，别的图标挪进挪出后旧值就不对了（别家 26.5 实测存着 524、实际 616），照旧值重建，一直显示的会落到线左边、重启后就
  /// 收起来了。thin：竖线不撑开时多宽——撑开着时双线被多推走了一截，要扣掉。量不准（竖线右沿不在屏上）nil；只有双线量不准（报着别的
  /// 屏上的、不在竖线左边）的，双线那个 nil
  static func linePositions(
    hidden: CGRect, always: CGRect?, thin: CGFloat, screens: [CGRect]
  ) -> (hidden: Double, always: Double?)? {
    guard hidden.width > 0,
      let right = screens.first(where: {
        $0.contains(CGPoint(x: hidden.maxX - 1, y: hidden.midY))
      })?.maxX,
      // 最右边总有时钟：贴着屏幕右边的是还没摆好
      right - hidden.maxX > 20
    else { return nil }
    let line = Double(right - hidden.maxX) + 1
    guard let always, always.width > 0, abs(always.midY - hidden.midY) < 30 else {
      return (line, nil)
    }
    let edge = always.maxX + max(0, hidden.width - thin)
    let isBeside = edge < hidden.maxX && screens.contains { $0.maxX == right && $0.minX < edge }
    return (line, isBeside ? Double(right - edge) + 1 : nil)
  }

  /// 15–26：两条线左右反了（‖ 整条在 | 右边）。系统自己会恢复出颠倒的顺序，竖线撑开着时新建双线也可能落到它右边；这时「收起」那一段
  /// 不存在，往里挪什么都报「挪不动」，收起时「始终隐藏」的反而露着（2026-12-22 用户 26.7.4 的录屏）。撑开的那条照样比得出
  /// （它的右沿不动）；量不到、不在同一条菜单栏上都不算
  static func linesCrossed(hidden: CGRect?, always: CGRect?, screens: [CGRect] = []) -> Bool {
    guard let hidden, let always, hidden.width > 0, always.width > 0 else { return false }
    return abs(hidden.midY - always.midY) < 30 && always.minX >= hidden.maxX - 1
      && (always.width >= 100 || !isElsewhere(always, from: [hidden], screens: screens))
  }

  /// 两条线记下的位置（离屏幕右边多远，越大越靠左）按先后排好再写回：双线的一定更大；缺一个的照旧
  static func orderedPositions(hidden: Double?, always: Double?) -> (
    hidden: Double?, always: Double?
  ) {
    guard let hidden, let always, hidden > always else { return (hidden, always) }
    return (always, hidden)
  }

  /// 15–26 换排时盖在菜单栏上那张静止图盖哪儿（MenuBarCurtain；屏幕坐标，原点左下）：菜单栏那一条，从刘海 / 刘海岛的右沿到屏幕右边
  /// （岛自己会动，盖住就只剩半截；没有岛就整条）。菜单栏自动隐藏时可用区到顶，没有这一条，nil
  static func curtain(screen: CGRect, visible: CGRect, island: CGRect?) -> CGRect? {
    let height = screen.maxY - visible.maxY
    let left = max(screen.minX, island?.maxX.rounded(.up) ?? screen.minX)
    guard height >= 20, screen.maxX - left >= 40 else { return nil }
    return CGRect(x: left, y: visible.maxY, width: screen.maxX - left, height: height)
  }

  // MARK: - 别的收纳工具

  /// 认得出的别的菜单栏收纳工具（bundle id 开头）：它们在跑时不收，两边的白名单 / 分隔线会互相顶掉。
  /// ponytail: 只认得这几个常见的（Bartender、Ice、Thaw、Hidden Bar、SaneBar、Dozer、Vanilla，和 26 / 27 上新出的 Pelmet、Punkto、
  /// CapyBar、barX、holzBar、Icemelt、Frost、Chest、Cabinet、OverflowBar、MenuBarHider、Bar27）；别的认不出就照常收。
  /// Disbar 不算：它只藏 27.3 那个「系统与App保护覆盖」图标，1.2 起用系统开关，不碰白名单
  static let rivals = [
    "com.surteesstudios.Bartender", "com.jordanbaird.Ice", "com.stonerl.Thaw",
    "com.dwarvesv.minimalbar", "com.sanebar.app", "com.mortennn.Dozer", "net.matthewpalmer.Vanilla",
    "app.fif7y.Pelmet", "org.thaw.punkto", "app.capybar.CapyBar",
    "dev.messerschmidt.barx", "com.holzcloud.holzBar", "com.pnikolaidis.icemelt",
    "dev.frost.Frost", "app.boringbar.chest", "app.local.cabinet", "com.overflowbar.",
    "com.sava.MenuBarHider", "com.attila-krb.Bar27",
  ]

  static func isRival(_ bundle: String) -> Bool {
    rivals.contains { bundle.hasPrefix($0) }
  }

  /// 系统只认装在「应用程序」文件夹里的 App 的放行（27.0.1 实测：放在别处的照样被藏）
  static func isInApplications(_ path: String) -> Bool {
    path.hasPrefix("/Applications/") || path.hasPrefix("/System/")
  }

  // MARK: - 15–26：分隔线（竖线紧贴 Kitty 图标左边；双线「始终隐藏」开着才有，在竖线左边）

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

  /// 图标在哪段：在 ‖ 左边 = 始终隐藏，在 | 左边 = 收起，别的 = 常显。按线的**右沿**比：线往左撑，右沿不动，图标还在滑、系统给撑开的
  /// 线另设了上限时也不会认错（原来比左沿：左沿一撑一缩差几千点，26 上图标要滑约半秒，这时读到的整段都被当成常显）
  static func section(of frame: CGRect, hidden: CGRect, always: CGRect?) -> Section {
    if let always, frame.midX < always.maxX { return .alwaysHidden }
    return frame.midX < hidden.maxX ? .hidden : .shown
  }

  /// 系统把它摆上菜单栏了没有：没读到的、溢出收着的是空的；刚建好的头一两秒在原点（NSStatusItem.placedFrame）——x = 0 那里是
  /// 苹果菜单，不会真有图标
  static func isPlaced(_ frame: CGRect) -> Bool { !frame.isEmpty && frame.minX != 0 }

  /// 被点的那条线此刻是不是撑开的那条（占着菜单栏左边的空白：点它算点空白处）。展开着、开着始终隐藏时撑开的是 ‖
  static func dividerIsWide(_ state: State, always: Bool) -> Bool {
    let lengths = dividerLengths(state, widestScreen: 0)
    return (always ? lengths.always : lengths.hidden) != nil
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

  /// 设置「面板位置」：从菜单栏（点空白处、悬停、往下拉）和别处（快捷键、菜单、启动器）打开的都照它；点小箭头的一律挂在小箭头下面
  enum PanelPlace: String, CaseIterable, Sendable {
    case chevron, pointer, top
  }

  /// 面板是从哪打开的
  enum PanelOpener: CaseIterable, Sendable {
    /// 点小箭头、它的右键菜单
    case arrow
    /// 点菜单栏空白处、悬停、往下拉
    case menuBar
    /// 快捷键、菜单、启动器
    case elsewhere
  }

  /// 这一次开在哪：挂在图标下面 / 指针旁边 / 指针那块屏的上方正中
  enum PanelSpot: Equatable, Sendable {
    case below(CGRect)
    case near(CGPoint)
    case top
  }

  /// 「小箭头下面」挂在谁下面：小箭头，它关着就是 Kitty 图标（2026-12-24 用户「Kitty 图标下面那条也做了」）。Kitty 图标藏着、还没
  /// 摆上的不算；被拖进收起那段的也不算——撑开的线把它推出了屏幕，那个位置可能正落在左边那块屏里
  static func panelAnchor(chevron: CGRect?, kitty: CGRect?, lines: [CGRect]) -> CGRect? {
    if let chevron { return chevron }
    guard let kitty, isPlaced(kitty), !controlBehind(lines: lines, control: kitty) else {
      return nil
    }
    return kitty
  }

  /// icon：挂在谁下面（panelAnchor）；screen：指针那块屏。选「小箭头下面」、可两个图标都没有或在别的屏上时：从菜单栏打开的在
  /// 指针旁边（手就在那儿），别处打开的两个都没有才在屏幕上方
  static func panelSpot(
    _ place: PanelPlace, by opener: PanelOpener, icon: CGRect?, pointer: CGPoint,
    screen: CGRect?
  ) -> PanelSpot {
    switch (opener, place) {
    case (.arrow, _), (.elsewhere, .chevron):
      // 27 上每块屏各画一份小箭头，量得到的只有一块屏上的：点的是别的屏上那份就开在手边（dimble #26）
      if opener == .arrow, let icon, let screen, !screen.intersects(icon) { return .near(pointer) }
      return icon.map(PanelSpot.below) ?? .top
    case (.menuBar, .chevron):
      guard let icon, screen?.intersects(icon) == true else { return .near(pointer) }
      return .below(icon)
    case (_, .pointer): return .near(pointer)
    case (_, .top): return .top
    }
  }

  /// 指针正往面板那边去（两次看之间近了 8 点以上）。悬停、往下拉开的面板指针离开就收，可开在屏幕上方正中时离菜单栏有一截：
  /// 移过去的路上不算离开
  static func approaches(_ panel: CGRect, from: CGPoint, to: CGPoint) -> Bool {
    func distance(_ point: CGPoint) -> CGFloat {
      hypot(
        max(panel.minX - point.x, 0, point.x - panel.maxX),
        max(panel.minY - point.y, 0, point.y - panel.maxY))
    }
    return distance(to) < distance(from) - 8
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

  /// 启动器另含常显图标。先分范围，分组、搜索和执行都不能把始终隐藏的带进普通面板。
  enum Scope: String {
    case normal, alwaysHidden, launcher

    func includes(_ section: Section?, notched: Bool = false) -> Bool {
      guard let section else { return false }
      switch self {
      case .normal: return section == .hidden || (section == .shown && notched)
      case .alwaysHidden: return section == .alwaysHidden
      case .launcher: return section != .alwaysHidden
      }
    }
  }

  static func panelGroups(
    _ items: [(id: String, bundle: String, section: Section)], groups: [String: String],
    scope: Scope = .normal
  ) -> [PanelGroup] {
    var named: [String: [String]] = [:]
    var other: [String] = []
    for item in items where scope.includes(item.section) {
      if let name = groups[item.bundle] {
        named[name, default: []].append(item.id)
      } else {
        other.append(item.id)
      }
    }
    let section: Section = scope == .alwaysHidden ? .alwaysHidden : .hidden
    var result = named.keys.sorted { $0.localizedStandardCompare($1) == .orderedAscending }.map {
      PanelGroup(name: $0, section: section, items: named[$0] ?? [])
    }
    if !other.isEmpty { result.append(PanelGroup(name: nil, section: section, items: other)) }
    return result
  }

  // MARK: - 设置页的三排（2026-12-17 全局优化 A2：用户「不会操作」，照 Ice / Thaw 的布局页直接拖）

  /// 设置页布局里的一格：27 上一个 App（系统只按 App 收），15–26 上一个图标（按它在哪条线左边分段，能一个个挪）
  struct Tile: Equatable, Sendable, Identifiable {
    /// 「bundle id#序号」（iconKey）
    let id: String
    let bundle: String
    let index: Int
    let section: Section
    /// 名单里有、此刻没在菜单栏上（27）：排在那一排末尾、半透明，照样能拖
    var absent = false
    /// 系统定死的，不能拖、悬停出小锁。27：系统菜单栏进程托管、不能单独收的系统图标（systemHosts 名下剩下的那些：正在播放、
    /// 专注模式……；用系统开关收时全部），白名单一直放行，固定在「一直显示」；15–26：系统不让挪的那几个（pinned）
    var fixed = false
  }

  /// 27 上 Wi‑Fi、电池、控制中心、时钟这些系统图标挂在哪个进程下面（能单独收的那几个由 separatingSystemItems 拆出去）：27.3 是系统菜单栏进程 MenuBarAgent（2026-12-21 本机辅助功能
  /// 实测，设置页原来列成「MenuBarAgent，4 个图标，一起收」一格灰网格），更早的 27 是控制中心。白名单把系统图标编号全放行
  /// （MenuBarAllowList），收不了。布局里照 15–26 一个图标一格列出来（2026-12-20 用户「27 上不展示系统的图标，26 就可以」）
  static let systemHosts: Set<String> = ["com.apple.MenuBarAgent", "com.apple.controlcenter"]

  /// 15–26 上系统不让挪的（第几个图标）：时钟、控制中心钉在最右边，屏幕共享拖了松手就弹回去。⌘-拖它们只会白试好几秒、
  /// 指针跟着藏起来，最后报「挪不动」（2026-12-24 用户 26 上拖时钟的录屏）。名单照 Thaw 2.2（15–26 那一版）；Ice 还列了 Siri，
  /// Thaw 去掉了，不收。26 上能加好几个控制中心，钉住的是最右边那个
  static func pinned(_ app: MenuBarItems.App) -> Set<Int> {
    if app.bundleID == "com.apple.SSMenuAgent" { return Set(0..<app.count) }
    guard systemHosts.contains(app.bundleID) else { return [] }
    return Set(
      ["clock", "controlcenter"].compactMap { key in
        app.identifiers.filter { extraKey($0.value) == key }.keys.max()
      })
  }

  /// apps：此刻在菜单栏上有图标的 App（按名字排好）。scanned：15–26 扫描那一刻每个图标在哪段（iconKey → 段，没读到位置的不列），
  /// pinned 是里面系统不让挪的那几个的 iconKey；
  /// 27 传 nil，按名单 list 一个 App 一格，名单里没在跑的接在后面。「始终隐藏」关着时那一段并进收起（同 effective）。
  /// installed：卸载了的不列（2026-12-30 用户：删掉的 App 在这几排里剩一个空图标）；名单不删它，装回来还在原来那一排
  static func tiles(
    apps: [(bundle: String, count: Int)], scanned: [String: Section]?, pinned: Set<String> = [],
    list: [String: Section], always: Bool, installed: (String) -> Bool = { _ in true }
  ) -> [Tile] {
    func fold(_ section: Section) -> Section {
      always || section != .alwaysHidden ? section : .hidden
    }
    guard let scanned else {
      let running = Set(apps.map(\.bundle))
      let present = apps.flatMap { app in
        guard systemHosts.contains(app.bundle) else {
          return [
            Tile(
              id: iconKey(app.bundle, 0), bundle: app.bundle, index: 0,
              section: fold(section(of: app.bundle, in: list)))
          ]
        }
        return (0..<app.count).map {
          Tile(
            id: iconKey(app.bundle, $0), bundle: app.bundle, index: $0, section: .shown, fixed: true
          )
        }
      }
      // 系统图标不列成「没在运行」：收着的由 separatingSystemItems 补上，露着却没读到的是用户在系统设置里关掉了
      let absent = list.filter {
        !running.contains($0.key) && !systemHosts.contains($0.key)
          && systemNumber(bundle: $0.key) == nil && installed($0.key)
      }.sorted {
        $0.key < $1.key
      }.map {
        Tile(
          id: iconKey($0.key, 0), bundle: $0.key, index: 0, section: fold($0.value), absent: true)
      }
      return present + absent
    }
    return apps.flatMap { app in
      (0..<app.count).compactMap { index in
        let id = iconKey(app.bundle, index)
        return scanned[id].map {
          Tile(
            id: id, bundle: app.bundle, index: index, section: fold($0), fixed: pinned.contains(id))
        }
      }
    }
  }

  // MARK: - 27 上能单独收的系统图标（2026-12-21 用户「把 Wi‑Fi、电池做成能拖进收起吧」）

  /// 系统菜单的辅助功能标识（com.apple.menuextra.…）去掉前缀、连字符，转小写；不是系统菜单 nil
  static func extraKey(_ identifier: String?) -> String? {
    let prefix = "com.apple.menuextra."
    guard let identifier, identifier.lowercased().hasPrefix(prefix) else { return nil }
    return identifier.dropFirst(prefix.count).lowercased().replacingOccurrences(of: "-", with: "")
  }

  /// 白名单里系统图标的编号（allowedSystemItems；别的编号照旧全放行）。系统菜单栏进程里 MenuBarSystemItemIdentifier 的声明
  /// 顺序是 battery、bluetooth、clock、displays、keyboard、volume、wifi（27.3 本机读它的 Swift 反射）；0 电池、2 时钟、6 Wi‑Fi、
  /// 8 控制中心 holzBar、OnlySwitch、ellipsis 在 27.0–27.2 实测过，1 蓝牙、3 显示器、5 声音照 ellipsis 量的「0–6 和公开的
  /// AEMenuBarItem 顺序一样」，本机没量（白名单是并集，开着的 Kitty 放行全部时量不了）。4（keyboard）不知道是键盘亮度还是
  /// 输入法、屏幕镜像各家说法不一，都不收
  static let systemItemNumbers: [String: Int] = [
    "battery": 0, "bluetooth": 1, "clock": 2, "display": 3, "sound": 5, "wifi": 6,
    "controlcenter": 8,
  ]

  /// 能单独收的系统图标在名单里记成的「bundle id」：com.apple.menuextra.<名字>（同它的辅助功能标识，撞不上真的 App）
  static func systemBundle(_ key: String) -> String { "com.apple.menuextra." + key }

  /// 名单里这一项是能单独收的系统图标：它在白名单里的编号
  static func systemNumber(bundle: String) -> Int? {
    extraKey(bundle).flatMap { systemItemNumbers[$0] }
  }

  /// 白名单放行的系统图标编号：0..<64 全放行（Hidden Bar 实测 27.0 上够了），去掉 running 里有、allowed 里没有的系统图标
  static func allowedSystemItems(running: some Sequence<String>, allowed: [String]) -> [Int] {
    let allowed = Set(allowed)
    let hidden = Set(running.filter { !allowed.contains($0) }.compactMap(systemNumber(bundle:)))
    return (0..<64).filter { !hidden.contains($0) }
  }

  /// 27、用白名单收时设置页、面板、搜索看的那份：系统菜单栏进程（systemHosts）名下能单独收的系统图标拆成各自一个「App」
  /// （bundle 是 systemBundle、一格），进程名下剩下的照旧、一个不剩就不要了。hidden：名单里不在一直显示的系统图标——收着时
  /// 系统菜单栏可能不再列出它（没量过），照样补一格（进程号用读到的系统菜单栏进程，没读到用 host），设置页和面板里才不会没了它
  static func separatingSystemItems(
    _ apps: [MenuBarItems.App], hidden: [String], host: pid_t?
  ) -> [MenuBarItems.App] {
    var result: [MenuBarItems.App] = []
    var seen = Set<String>()
    var owner = host
    for app in apps {
      guard systemHosts.contains(app.bundleID) else {
        result.append(app)
        continue
      }
      owner = app.pid
      var kept: [Int] = []
      var split: [MenuBarItems.App] = []
      for index in 0..<app.count {
        guard let key = extraKey(app.identifiers[index]), systemItemNumbers[key] != nil,
          seen.insert(key).inserted
        else {
          kept.append(index)
          continue
        }
        split.append(
          MenuBarItems.App(
            bundleID: systemBundle(key), name: app.extras[index]?.name ?? key, pid: app.pid,
            count: 1, outsideApplications: false,
            frames: app.frames.indices.contains(index) ? [app.frames[index]] : [],
            extras: app.extras[index].map { [0: $0] } ?? [:],
            identifiers: app.identifiers[index].map { [0: $0] } ?? [:]))
      }
      if !kept.isEmpty {
        result.append(
          MenuBarItems.App(
            bundleID: app.bundleID, name: app.name, pid: app.pid, count: kept.count,
            outsideApplications: app.outsideApplications,
            frames: kept.filter { app.frames.indices.contains($0) }.map { app.frames[$0] },
            extras: Dictionary(
              uniqueKeysWithValues: kept.enumerated().compactMap { new, old in
                app.extras[old].map { (new, $0) }
              }),
            identifiers: Dictionary(
              uniqueKeysWithValues: kept.enumerated().compactMap { new, old in
                app.identifiers[old].map { (new, $0) }
              })))
      }
      result += split
    }
    guard let owner else { return result }
    for bundle in hidden {
      guard let key = extraKey(bundle), systemItemNumbers[key] != nil, seen.insert(key).inserted
      else { continue }
      let extra = MenuBarItems.Extra.resolve(identifier: bundle, label: nil)
      result.append(
        MenuBarItems.App(
          bundleID: systemBundle(key), name: extra?.name ?? key, pid: owner, count: 1,
          outsideApplications: false, extras: extra.map { [0: $0] } ?? [:],
          identifiers: [0: bundle]))
    }
    return result
  }

  /// 系统菜单栏进程的两扇窗口是不是同一条菜单栏（同一块屏；自动隐藏时整条滑到屏幕上沿外面，高低差几十点）
  static func isSameBar(_ a: CGRect, _ b: CGRect) -> Bool {
    a.width > 0 && abs(a.minX - b.minX) <= 2 && abs(a.width - b.width) <= 2
      && abs(a.minY - b.minY) < 60
  }

  /// 菜单那一层（101）的窗口里有没有刚开的：一直挂着的不算菜单开着（有的 App 总有一扇在那一层）——不然永远不自动收回、
  /// 借出来的图标永远不还。seen 记每一扇第一次看到的时刻，挂满 patience 就不算
  static func freshPopUps(
    _ ids: [UInt32], seen: inout [UInt32: Date], now: Date, patience: TimeInterval = 600
  ) -> Bool {
    seen = seen.filter { ids.contains($0.key) }
    for id in ids where seen[id] == nil { seen[id] = now }
    return seen.values.contains { now.timeIntervalSince($0) < patience }
  }

  /// 27 上画着的某个系统图标（按辅助功能标识认，同一个进程名下好几格分不出序号）：这块屏菜单栏上恰好一格、没被别的盖住、没在刘海后面
  static func systemSlot(
    _ key: String, in drawn: [(identifier: String?, frame: CGRect)], strip: CGRect,
    notches: [CGRect]
  ) -> CGRect? {
    let mine = drawn.filter {
      extraKey($0.identifier) == key && strip.contains(CGPoint(x: $0.frame.midX, y: $0.frame.midY))
    }
    guard mine.count == 1 else { return nil }
    let slot = mine[0].frame
    let hits = drawn.filter { $0.frame.intersection(slot).width > slot.width / 2 }
    return hits.count == 1 && isShown(slot, strips: [strip], notches: notches) ? slot : nil
  }

  /// 条件和新启动只放行收起的。用户明确点开的始终隐藏项单独放行。
  static func automatic(_ ids: Set<String>, in sections: [String: Section]) -> Set<String> {
    ids.filter { sections[$0] == .hidden }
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

  // MARK: - 收起的顺序

  /// 收起 / 始终隐藏的顺序（2026-12-21 用户「做收起排序」）：设置页那两排里拖出来的，存的是格子 id（iconKey）的 JSON 数组。
  /// 面板、搜索、刘海岛那一排都按它排；只管 Kitty 自己画的，不动真菜单栏（27 上挪不了，「一直显示」那排不排）。
  /// 读的时候从严：不是「bundle id#序号」的、重复的丢掉，最多 maxOrder 个（导入的文件也走这里）
  static func decodeOrder(_ text: String) -> [String] {
    guard let data = text.data(using: .utf8),
      let raw = try? JSONSerialization.jsonObject(with: data) as? [String]
    else { return [] }
    return cleanOrder(raw)
  }

  static func encodeOrder(_ order: [String]) -> String {
    let clean = cleanOrder(order)
    guard !clean.isEmpty, let data = try? JSONSerialization.data(withJSONObject: clean) else {
      return ""
    }
    return String(decoding: data, as: UTF8.self)
  }

  private static func cleanOrder(_ raw: [String]) -> [String] {
    var seen: Set<String> = []
    return Array(
      raw.filter { key in
        guard let parts = iconKey(key), isBundleID(parts.bundle) else { return false }
        return seen.insert(key).inserted
      }.prefix(maxOrder))
  }

  /// ponytail: 卸掉的 App 留在顺序里不清，超过这么多从最旧的（排在后面的）丢；要清就在 App 卸掉时顺手删
  static let maxOrder = 300

  /// 按顺序排：一个图标先找自己的 id，27 上一个 App 一格（id 是 bundle#0）的再找 App 那一格，它的几个图标跟着 App 走；
  /// 都没排过的接在后面，彼此照原来的先后（稳定）
  static func ordered<T>(
    _ items: [T], by order: [String], key: (T) -> (bundle: String, index: Int)
  ) -> [T] {
    guard !order.isEmpty else { return items }
    let rank = Dictionary(order.enumerated().map { ($1, $0) }, uniquingKeysWith: min)
    func place(_ item: T) -> Int {
      let (bundle, index) = key(item)
      return rank[iconKey(bundle, index)] ?? rank[iconKey(bundle, 0)] ?? Int.max
    }
    return items.enumerated().sorted {
      let (a, b) = (place($0.element), place($1.element))
      return a != b ? a < b : $0.offset < $1.offset
    }.map(\.element)
  }

  /// 把 moving 排进这一排的第 index 格（这一排去掉 moving 之后数，越界的夹到两头）；row 是这一排现在的顺序，从别的排
  /// 拖来的不在里面。返回要存的整串（这一排在前，原来记着的别的照旧接在后面）
  static func reordered(_ row: [String], moving: String, at index: Int, previous: [String])
    -> [String]
  {
    var next = row.filter { $0 != moving }
    next.insert(moving, at: min(max(index, 0), next.count))
    let placed = Set(next)
    return next + previous.filter { !placed.contains($0) }
  }

  /// 收拾一个分组名：去首尾空白、换行，截到 40 个字；空的 nil
  static func groupName(_ text: String) -> String? {
    let trimmed = text.components(separatedBy: .newlines).joined(separator: " ")
      .trimmingCharacters(in: .whitespaces)
    return trimmed.isEmpty ? nil : String(trimmed.prefix(40))
  }

  /// 展开后过多久自己收回（设置的档；rehideOnClick = 点别处时，0 = 不自动收回）
  static let rehideChoices = [5, 10, 30, rehideOnClick, 0]
  static let rehideOnClick = -1

  /// 悬停多久展开（秒，设置的档；Ice 0.10.4 起能调）
  static let hoverChoices = [0.2, 0.4, 0.7, 1.0, 1.5]

  // MARK: - 第 5 批：按条件露出（D10）

  /// 一个 App 什么时候收着也露出来（满足任意一条就露）
  enum Condition: Hashable, Sendable {
    /// 它在前台时
    case frontmost
    /// 电量低于这个百分比、没在充电时
    case batteryBelow(Int)
    /// 在充电时
    case charging
    /// 断网时
    case offline
    /// 专注模式开着时（nil = 哪个都算，否则是那个模式的编号）
    case focus(String?)
    /// 日历里此刻有日程在进行时（开会）
    case meeting
    /// 接着外接显示器时
    case externalDisplay

    /// 存成的字（偏好里一个 App 一组）
    var code: String {
      switch self {
      case .frontmost: "frontmost"
      case .batteryBelow(let percent): "battery<\(percent)"
      case .charging: "charging"
      case .offline: "offline"
      case .focus(nil): "focus"
      case .focus(let id?): "focus:" + id
      case .meeting: "meeting"
      case .externalDisplay: "external"
      }
    }

    init?(code: String) {
      switch code {
      case "frontmost": self = .frontmost
      case "charging": self = .charging
      case "offline": self = .offline
      case "focus": self = .focus(nil)
      case "meeting": self = .meeting
      case "external": self = .externalDisplay
      default:
        if code.hasPrefix("battery<"), let percent = Int(code.dropFirst(8)),
          (1...99).contains(percent)
        {
          self = .batteryBelow(percent)
        } else if code.hasPrefix("focus:"), code.count > 6, code.count < 200 {
          self = .focus(String(code.dropFirst(6)))
        } else {
          return nil
        }
      }
    }
  }

  /// 电量那一条能选的档
  static let batteryChoices = [10, 20, 30, 50]

  /// 此刻的情况（MenuBarSignals 读的；条件里没用到的那几样不读，留着默认值）
  struct Signals: Equatable, Sendable {
    var frontmost: String?
    /// 内建电池的电量（没有电池 nil）
    var battery: Int?
    var charging = false
    var online = true
    /// 开着的专注模式的编号（没开 nil）
    var focus: String?
    var meeting = false
    var externalDisplay = false
  }

  static func isMet(_ condition: Condition, bundle: String, signals: Signals) -> Bool {
    switch condition {
    case .frontmost: signals.frontmost == bundle
    case .batteryBelow(let percent):
      !signals.charging && (signals.battery.map { $0 < percent } ?? false)
    case .charging: signals.charging
    case .offline: !signals.online
    case .focus(nil): signals.focus != nil
    case .focus(let id?): signals.focus == id
    case .meeting: signals.meeting
    case .externalDisplay: signals.externalDisplay
    }
  }

  /// 条件满足、此刻该露出来的 App
  static func conditionsMet(_ conditions: [String: [Condition]], signals: Signals) -> Set<String> {
    Set(
      conditions.compactMap { bundle, list in
        list.contains { isMet($0, bundle: bundle, signals: signals) } ? bundle : nil
      })
  }

  /// 条件的存法：{bundle id: ["frontmost", "battery<20", …]} 的 JSON；认不出的那一条丢掉
  static func decodeConditions(_ text: String) -> [String: [Condition]] {
    guard let data = text.data(using: .utf8),
      let raw = try? JSONSerialization.jsonObject(with: data) as? [String: [String]]
    else { return [:] }
    var map: [String: [Condition]] = [:]
    for (bundle, codes) in raw where isBundleID(bundle) {
      var list: [Condition] = []
      for condition in codes.compactMap(Condition.init(code:)) where !list.contains(condition) {
        list.append(condition)
      }
      if !list.isEmpty { map[bundle] = list }
    }
    return map
  }

  static func encodeConditions(_ map: [String: [Condition]]) -> String {
    let raw = map.filter { isBundleID($0.key) && !$0.value.isEmpty }.mapValues { $0.map(\.code) }
    guard let data = try? JSONSerialization.data(withJSONObject: raw, options: [.sortedKeys]) else {
      return ""
    }
    return String(decoding: data, as: UTF8.self)
  }

  // MARK: - 第 5 批：配置档

  /// 一套「收起哪些」：名字（空的是默认那一套）、三段名单、什么时候自动换过去（nil = 只手动换）
  struct Profile: Equatable, Sendable {
    var name: String
    var sections: [String: Section]
    var trigger: Condition?
  }

  /// 配置档能用的自动切换条件（按 App 的那几条里和某个 App 无关的）
  static func isProfileTrigger(_ condition: Condition) -> Bool {
    switch condition {
    case .externalDisplay, .focus, .charging, .offline, .meeting: true
    case .frontmost, .batteryBelow: false
    }
  }

  /// 存法：[{name, sections, trigger}] 的 JSON；名字收拾过、不重复，默认那一套（空名字）总在第一个
  /// 最多几套（连默认那套）：读的时候多的不要，加的时候到了就说
  static let maxProfiles = 20

  static func decodeProfiles(_ text: String) -> [Profile] {
    guard let data = text.data(using: .utf8),
      let raw = try? JSONSerialization.jsonObject(with: data) as? [[String: Any]]
    else { return [] }
    var profiles: [Profile] = []
    for entry in raw.prefix(maxProfiles) {
      let name = (entry["name"] as? String).flatMap(groupName) ?? ""
      guard !profiles.contains(where: { $0.name == name }),
        let sections = entry["sections"] as? [String: String]
      else { continue }
      let trigger = (entry["trigger"] as? String).flatMap(Condition.init(code:))
      profiles.append(
        Profile(
          name: name,
          sections: sections.reduce(into: [:]) { map, pair in
            if isBundleID(pair.key), let section = Section(rawValue: pair.value) {
              map[pair.key] = section
            }
          },
          trigger: name.isEmpty ? nil : trigger.flatMap { isProfileTrigger($0) ? $0 : nil }))
    }
    return profiles.sorted { $0.name.isEmpty && !$1.name.isEmpty }
  }

  static func encodeProfiles(_ profiles: [Profile]) -> String {
    let raw: [[String: Any]] = profiles.map { profile in
      var entry: [String: Any] = [
        "name": profile.name, "sections": profile.sections.mapValues(\.rawValue),
      ]
      if let trigger = profile.trigger { entry["trigger"] = trigger.code }
      return entry
    }
    guard let data = try? JSONSerialization.data(withJSONObject: raw, options: [.sortedKeys]) else {
      return ""
    }
    return String(decoding: data, as: UTF8.self)
  }

  /// 此刻该自动换到哪一套：第一个条件满足的有名字的那套；都不满足回默认（空名字）
  static func autoProfile(_ profiles: [Profile], signals: Signals) -> String {
    profiles.first { profile in
      !profile.name.isEmpty
        && profile.trigger.map { isMet($0, bundle: "", signals: signals) } == true
    }?.name ?? ""
  }

  // MARK: - 第 4 批：记下来的图标菜单（D9）

  /// 一个图标菜单最多记多少条、多少层；标题多长就不记（多半是剪贴板内容、通知、网速这类会变的字）
  static let menuLimit = 150
  static let menuDepth = 3
  static let menuTitleLimit = 60

  /// 读到的一个图标菜单（一项一条路径，从上往下）收拾一遍再记：标题去首尾空白和结尾的「…」，空的、太长的不要
  /// （路径上哪一段太长整条都不要）；最多 menuDepth 层；同一条只留一个；最多 menuLimit 条
  static func cleanMenu(_ paths: [[String]]) -> [[String]] {
    var seen = Set<[String]>()
    var result: [[String]] = []
    for path in paths where !path.isEmpty && path.count <= menuDepth {
      let cleaned = path.map(menuTitle)
      guard
        !cleaned.contains(where: {
          $0.isEmpty || $0.count > menuTitleLimit || $0.contains("\u{1F}")
        }),
        seen.insert(cleaned).inserted
      else { continue }
      result.append(cleaned)
      if result.count == menuLimit { break }
    }
    return result
  }

  /// 菜单项的标题（按它找回去时也这么比）：去首尾空白、换行和结尾的「…」「...」
  static func menuTitle(_ title: String) -> String {
    var text = title.components(separatedBy: .newlines).joined(separator: " ")
      .trimmingCharacters(in: .whitespaces)
    for tail in ["…", "..."] where text.hasSuffix(tail) {
      text = String(text.dropLast(tail.count)).trimmingCharacters(in: .whitespaces)
    }
    return text
  }

  /// 这一次读到的、这次运行里上一次读到的、已经记下的合起来，该记成什么（nil = 一条都不剩）：
  /// - 只新记两次打开都一样的项：会变的（剪贴板条目、网速、通知）留不下来（评审：60 字的上限拦不住剪贴板内容）
  /// - 这次读空了：什么都不动（菜单先出「载入中」、读到一半的 App）
  /// - 这次读完了：已经记下、这次菜单里没有了的拿掉；没读完（到点了）：已经记下的一条不丢
  static func rememberedMenu(
    existing: [[String]]?, previous: [[String]]?, read: [[String]], finished: Bool
  ) -> [[String]]? {
    let read = cleanMenu(read)
    guard !read.isEmpty else { return existing }
    let known = existing ?? []
    let stable = previous.map { previous in read.filter(previous.contains) } ?? []
    let kept =
      finished
      ? read.filter { stable.contains($0) || known.contains($0) }
      : known + stable.filter { !known.contains($0) }
    let clean = cleanMenu(kept)
    return clean.isEmpty ? nil : clean
  }

  /// 不记菜单的 App：菜单里放的是剪贴板内容、密码条目、日程这类私密又会变的东西（bundle id 以这些开头），和剪贴板
  /// 「不记录的 App」（excluded，精确的 bundle id）
  static let privateMenuApps = [
    "com.agilebits.", "com.1password.", "com.bitwarden.", "com.apple.Passwords", "org.p0deje.Maccy",
    "com.wiheads.paste", "com.fiplab.", "com.flexibits.", "com.mowglii.", "com.tapbots.pastebot",
    "com.tencent.xinWeChat", "ru.keepcoder.Telegram", "com.apple.controlcenter",
    // 单独收的系统图标：菜单按进程里的序号读，几个系统图标同一个进程，读不准
    "com.apple.menuextra.",
  ]

  static func remembersMenu(of bundle: String, excluded: Set<String>) -> Bool {
    !excluded.contains(bundle) && !privateMenuApps.contains { bundle.hasPrefix($0) }
  }

  /// 用户后来排除的 App 也要从旧记录和上次读取的临时记录里去掉。
  static func permittedMenus(_ menus: [String: [[String]]], enabled: Bool, excluded: Set<String>)
    -> [String: [[String]]]
  {
    guard enabled else { return [:] }
    return menus.filter { key, _ in
      guard let (bundle, _) = iconKey(key) else { return false }
      return remembersMenu(of: bundle, excluded: excluded)
    }
  }

  /// 记下来的全部：「bundle id#第几个图标」→ 那个菜单里的各条路径。JSON，读的时候照样收拾一遍（偏好文件谁都能改）
  static func decodeMenus(_ text: String) -> [String: [[String]]] {
    guard let data = text.data(using: .utf8),
      let raw = try? JSONSerialization.jsonObject(with: data) as? [String: [[String]]]
    else { return [:] }
    var menus: [String: [[String]]] = [:]
    for (key, paths) in raw {
      guard let (bundle, _) = iconKey(key), isBundleID(bundle) else { continue }
      let clean = cleanMenu(paths)
      if !clean.isEmpty { menus[key] = clean }
    }
    return menus
  }

  static func encodeMenus(_ menus: [String: [[String]]]) -> String {
    guard let data = try? JSONSerialization.data(withJSONObject: menus, options: [.sortedKeys])
    else { return "" }
    return String(decoding: data, as: UTF8.self)
  }

  /// 面板、搜索里一个图标的编号「bundle id#第几个」（那个 App 的图标从左到右数）
  static func iconKey(_ bundle: String, _ index: Int) -> String { "\(bundle)#\(index)" }

  /// 「bundle id#第几个」拆开；不是这个样子的 nil
  static func iconKey(_ key: String) -> (bundle: String, index: Int)? {
    guard let mark = key.lastIndex(of: "#"), let index = Int(key[key.index(after: mark)...]),
      index >= 0
    else { return nil }
    return (String(key[..<mark]), index)
  }

  // MARK: - 第 4 批：展开方式（悬停、点空白处、滚动、系统图标那一段）

  /// 菜单栏那一条上这一点空着没有（不在 App 的菜单、任何图标、刘海上；occupied 是这些东西的位置，辅助功能的坐标）
  static func isEmpty(_ point: CGPoint, strip: CGRect, occupied: [CGRect]) -> Bool {
    strip.contains(point) && !occupied.contains { $0.insetBy(dx: -4, dy: -2).contains(point) }
  }

  /// 菜单栏上被占着的地方：前台 App 的菜单标题、图标。菜单没读到（那个 App 忙着没答上来，或报的位置不在菜单栏上——Firefox 这样过，
  /// Thaw #1028）时左半条都算占着，图标一个都没读到时整条都算：不然点它的菜单、点图标都成了「点空白处」
  static func taken(menus: [CGRect], items: [CGRect], strips: [CGRect]) -> [CGRect] {
    // 没量到位置的是 .zero，正好落在主屏左上角：当没读到
    let menus = menus.filter { !$0.isEmpty }
    let items = items.filter { !$0.isEmpty }
    let known = menus.contains { menu in strips.contains { $0.intersects(menu) } }
    let unknown = strips.compactMap { strip -> CGRect? in
      if !items.contains(where: { $0.intersects(strip) }) { return strip }
      return known ? nil : strip.divided(atDistance: strip.width / 2, from: .minXEdge).slice
    }
    return unknown + replicated(menus, across: strips) + items
  }

  /// 前台 App 的菜单标题：辅助功能只给活动那块屏菜单栏上的位置，别的屏上同样位置也是它的菜单（每块屏一份菜单栏），照着平移过去
  static func replicated(_ menus: [CGRect], across strips: [CGRect]) -> [CGRect] {
    menus.flatMap { menu -> [CGRect] in
      guard let home = strips.first(where: { $0.contains(CGPoint(x: menu.midX, y: menu.midY)) })
      else { return [menu] }
      return [menu]
        + strips.filter { $0 != home }.map {
          menu.offsetBy(dx: $0.minX - home.minX, dy: $0.minY - home.minY)
        }
    }
  }

  /// 27 上白名单收着时点了没反应的那一段（D5）：这条菜单栏上最左边那个系统图标（时钟、电池、Wi‑Fi、控制中心……）
  /// 到右端；这条上没有系统图标 nil
  static func systemZone(_ system: [CGRect], strip: CGRect) -> CGRect? {
    guard let left = system.filter({ $0.intersects(strip) && $0.width > 0 }).map(\.minX).min()
    else { return nil }
    return CGRect(x: left - 4, y: strip.minY, width: strip.maxX - left + 4, height: strip.height)
  }

  /// 用户可能把系统菜单拖到了左边。指针停在中间的第三方图标、Kitty 或小箭头上时不能放开整排。
  static func shouldRelease(at point: CGPoint, strip: CGRect, system: [CGRect], others: [CGRect])
    -> Bool
  {
    guard systemZone(system, strip: strip)?.contains(point) == true else { return false }
    return !others.contains { $0.intersects(strip) && $0.minX <= point.x && point.x < $0.maxX }
  }

  /// 在菜单栏上滚动：一次手势里手指往下拉够 travel 点 = 展开，往上推够 = 收起；一次手势只算一下，停 gap 秒算下一次
  struct Scroll: Equatable {
    var travel: CGFloat = 0
    var last: TimeInterval = -.infinity
    var fired = false
    static let threshold: CGFloat = 8
    static let gap: TimeInterval = 0.3
  }

  enum ScrollIntent: Equatable { case expand, collapse }

  /// natural：系统的「自然滚动」（事件的 isDirectionInvertedFromDevice）——开着时手指往下滑 deltaY 是正的，关着时是负的
  static func scroll(
    _ state: inout Scroll, deltaY: CGFloat, natural: Bool, at time: TimeInterval
  ) -> ScrollIntent? {
    if time - state.last > Scroll.gap { state = Scroll() }
    state.last = time
    guard !state.fired else { return nil }
    state.travel += natural ? deltaY : -deltaY
    guard abs(state.travel) >= Scroll.threshold else { return nil }
    state.fired = true
    return state.travel > 0 ? .expand : .collapse
  }

  // MARK: - 面板点开一个图标（2026-12-12，照开源的 Thaw、Dimble：只读了源码、没拷）

  /// #97 旧版「有新窗口就记成按」认不出弹错位置的 Electron 窗口。只认用户明确选的兼容名单。
  enum Activation: Equatable { case click, accessibility }

  static func activation(for bundle: String, overrides: [String]) -> Activation {
    overrides.contains(bundle) ? .accessibility : .click
  }

  /// 15–26「只借一个」这次运行里成没成过，按 App 记：一个 App 拖不动（它忙着、不接这一下）不等于别的也不行。原来记成一个总的
  /// 开关，有一个没借成，以后点谁都整段展开（2026-12-25）。两个都没成、又一个都没成过的，当这台上借不了，不再每个 App 先白等一两秒
  struct Borrowing {
    private var failed: Set<String> = []
    private var works = false

    func skips(_ bundle: String) -> Bool { failed.contains(bundle) || !works && failed.count > 1 }

    mutating func note(_ bundle: String, worked: Bool) {
      if worked {
        works = true
        failed.remove(bundle)
      } else {
        failed.insert(bundle)
      }
    }
  }

  /// 27 收着时为一个刚打开的 App 整排放开一下（MenuBarTidy.letBuild）：wait 是 noticeLaunch 这一次等了几秒，轮不到放的 nil，
  /// 给出来的记下、同样的不再放。名单里的按这一次打开（进程）记：按 App 记的话，有一次图标出得晚、两次都没等到，后来重开它也不再试。
  /// 没见过的一个 App 只放一次
  static func buildAttempt(_ bundle: String, pid: Int32, wait: Int, known: Bool) -> String? {
    if known { return wait == 4 || wait == 8 ? "\(bundle)#\(pid)#\(wait)" : nil }
    return wait == 4 ? bundle : nil
  }

  /// 面板上那一格（扫描时它那个 App 有 count 个图标、它是第 index 个、叫 extra）现在是第几个：个数和名字都没变就还是它；变了的
  /// 按名字找，同名的不止一个、没有名字的认不准 nil
  static func iconIndex<Name: Equatable>(
    _ index: Int, of count: Int, extra: Name?, now: Int, extras: [Int: Name]
  ) -> Int? {
    if now == count, extras[index] == extra { return index }
    guard let extra else { return nil }
    let same = extras.filter { $0.value == extra }
    return same.count == 1 ? same.first?.key : nil
  }

  /// 借用指针之后，它此刻是不是在用户手里（手动过，不再放回原处）。自己发的事件只会把它留在菜单栏那一条里、或者夹在屏幕左右两边；
  /// 在别处就是手挪的。拿不准的算没动：多放一次只是跳一下，不放的话指针就丢在菜单栏上了。坐标都以左上角为原点
  static func isHand(at pointer: CGPoint?, screens: [CGRect]) -> Bool {
    guard let pointer, let screen = screens.first(where: { $0.contains(pointer) }) else {
      return false
    }
    return pointer.y > screen.minY + 50 && pointer.x > screen.minX + 2
      && pointer.x < screen.maxX - 2
  }

  /// 15–26：这个图标此刻真的露在菜单栏上——正中落在画着菜单栏的那一条里、不在刘海后面。展开了也放不下的（刘海屏上
  /// 收起的一多就挤到刘海后面、屏幕外）不算：对着它按，它的菜单、弹出框开到屏幕左下角去（2026-12-13 用户 15.7.3 报）
  static func isShown(_ frame: CGRect, strips: [CGRect], notches: [CGRect]) -> Bool {
    frame.width > 0 && frame.height > 0
      && strips.contains { $0.contains(CGPoint(x: frame.midX, y: frame.midY)) }
      && !coveredByNotch([frame], notches: notches)
  }

  /// 27：这个 App 的第 index 个图标在用户那块屏的菜单栏上画着的那一格——正中在那一条里、不在刘海后面、不和别的 App 的格子
  /// 叠在一起（收进 « 的图标报的是 « 的框，Thaw 记的「幻影」）。每块屏各画一份，只认这一块的；不在、看不见 nil
  static func visibleSlot(
    index: Int, of pid: Int32, in drawn: [(pid: Int32, frame: CGRect)], strip: CGRect,
    notches: [CGRect], expectedCount: Int? = nil
  ) -> CGRect? {
    let mine = drawn.filter {
      $0.pid == pid && strip.contains(CGPoint(x: $0.frame.midX, y: $0.frame.midY))
    }
    .map(\.frame).sorted { $0.minX < $1.minX }
    // 同一个 App 有图标没画出来时，不能再按原来的序号选。
    guard expectedCount == nil || expectedCount == mine.count, mine.indices.contains(index) else {
      return nil
    }
    let slot = mine[index]
    // 同一个进程也可能有两格一起被收进溢出箭头，不能只排除别的 PID。
    let hits = drawn.filter { $0.frame.intersection(slot).width > slot.width / 2 }
    return hits.count == 1 && isShown(slot, strips: [strip], notches: notches) ? slot : nil
  }

  /// 27：菜单栏放不下、被系统收进「«」的是哪几个进程：它们报的都是「«」的框，叠在一起
  static func overflowed(in drawn: [(pid: Int32, frame: CGRect)], strip: CGRect) -> Set<Int32> {
    let slots = drawn.filter { strip.contains(CGPoint(x: $0.frame.midX, y: $0.frame.midY)) }
    return Set(
      slots.filter { slot in
        slots.count { $0.frame.intersection(slot.frame).width > slot.frame.width / 2 } > 1
      }.map(\.pid))
  }

  /// 27 刘海屏：最左边那一格顶到刘海边上，菜单栏满了。27.2 上再放不下的整个不见，辅助功能答没有、也没有「«」（Hidden Bar #645）：
  /// 这时没画着的不能当它没有图标
  static func isFull(_ drawn: [CGRect], strip: CGRect, notches: [CGRect]) -> Bool {
    let slots = drawn.filter { strip.contains(CGPoint(x: $0.midX, y: $0.midY)) }
    guard let edge = notches.filter({ $0.intersects(strip) }).map(\.maxX).max(),
      let first = slots.map(\.minX).min()
    else { return false }
    return first - edge < 40
  }

  /// 位置停了：读到了，而且和上一次读到的一样。
  static func settled(_ previous: CGRect?, _ current: CGRect?) -> Bool {
    current != nil && current == previous
  }

  // MARK: - 15–26 临时挪一个图标（2026-12-13，照 Ice；执行层在 MenuBarMover）

  /// 菜单栏上的一个图标窗口（25 层；全局坐标，左上角为原点，同辅助功能）
  struct StatusWindow: Equatable, Sendable {
    let id: UInt32
    let pid: Int32
    let frame: CGRect
    var onScreen = true

    func matches(_ previous: StatusWindow) -> Bool {
      id == previous.id && pid == previous.pid && abs(frame.midY - previous.frame.midY) <= 3
    }

    /// 推出屏幕的窗口仍然可能出现在 optionOnScreenOnly 里。只允许它参与借位和归还。
    func inMenuBar(
      _ strip: CGRect, displays: [CGRect], divider: Bool, includingOffscreen: Bool,
      notches: [CGRect] = []
    ) -> Self? {
      let center = CGPoint(x: frame.midX, y: frame.midY)
      var window = self
      window.onScreen = onScreen && strip.contains(center)
      if !window.onScreen {
        // 刘海只盖住几列像素时，系统也可能把整扇图标窗口标成屏外；整扇都挤到刘海左边、放不下的也一样。
        // 它仍可作为移动源。保留 onScreen = false，不能在这里直接点它。
        let obscured =
          !onScreen && strip.contains(center)
          && notches.contains { $0.intersects(strip) && frame.minX < $0.maxX }
        guard includingOffscreen,
          divider || obscured || !displays.contains(where: { $0.contains(center) })
        else { return nil }
      }
      return window.belongs(to: strip, divider: divider) ? window : nil
    }

    /// 撑开的自家分隔线可以很宽，别把其它悬浮窗、另一块屏上的图标混进来。
    func belongs(to strip: CGRect, divider: Bool) -> Bool {
      guard id > 0, pid > 0, !frame.isEmpty, frame.width <= (divider ? 10032 : strip.width),
        frame.height >= 12, frame.height <= strip.height + 3,
        abs(frame.minY - strip.minY) <= 3, frame.maxX <= strip.maxX + 3
      else { return false }
      return !onScreen || divider || strip.contains(CGPoint(x: frame.midX, y: frame.midY))
    }
  }

  /// 落在邻居的哪一边
  enum Side: Equatable, Sendable { case leftOf, rightOf }

  /// 15–26 的两条线：| 是收起的线、‖ 是始终隐藏的线
  enum Line: Equatable, Sendable { case hidden, always }

  /// 15–26 换排时把图标挪到哪条线的哪边，按顺序试，落对了就停。往「收起」挪有两条边界：从始终隐藏过来（往右走）先试
  /// ‖ 右边，从一直显示过来（往左走）先试 | 左边，不成再试另一条——「收起」是空的时两条线挨着，落在一条线的边上会落到
  /// 另一条线外面去（2026-12-21 用户 26 上「始终隐藏的图标拖不到收起，报挪不动」）
  static func boundaries(to section: Section, from current: Section?) -> [(line: Line, side: Side)]
  {
    switch section {
    case .shown: [(.hidden, .rightOf)]
    case .alwaysHidden: [(.always, .leftOf)]
    case .hidden:
      current == .alwaysHidden
        ? [(.always, .rightOf), (.hidden, .leftOf)] : [(.hidden, .leftOf), (.always, .rightOf)]
    }
  }

  /// 辅助功能报的是按钮，窗口还含两边留白。中心要对得上，同一进程有两扇都对得上的不猜；一扇都没有时放宽到偏 10 点
  /// （26 上有的窗口两边留白不一样宽，中心差到约 8 点，Thaw #672），中心要在那一扇里。
  /// 26 起菜单栏图标的窗口都记在控制中心名下（Thaw 的注释；2026-12-21 用户 26.7.4 的诊断包里挪图标全是「没找到窗口或分隔线」）：
  /// 进程对得上的一扇都没有时只按位置认，同样恰好一扇才算
  static func statusWindow(of pid: Int32, near frame: CGRect, in windows: [StatusWindow])
    -> StatusWindow?
  {
    guard !frame.isEmpty else { return nil }
    func within(_ distance: CGFloat) -> [StatusWindow] {
      windows.filter {
        abs($0.frame.midX - frame.midX) <= distance && abs($0.frame.midY - frame.midY) <= 4
          && abs($0.frame.width - frame.width) <= 32
          && $0.frame.minX <= frame.midX && frame.midX <= $0.frame.maxX
      }
    }
    let close = within(4)
    let near = close.isEmpty ? within(10) : close
    let mine = near.filter { $0.pid == pid }
    let matches = mine.isEmpty ? near : mine
    return matches.count == 1 ? matches.first : nil
  }

  /// 这一扇是不是自家的一条线。26 上窗口号可能对不上（窗口归控制中心），按它在屏幕上的框再认一次；认漏了，撑开的线会因为太宽被
  /// belongs 筛掉，挪回去的邻居就错成线右边的那个。撑开的两边报的宽可能不一样（系统给它另设上限），右沿对得上就是
  static func isLine(_ frame: CGRect, lines: [CGRect]) -> Bool {
    lines.contains {
      abs($0.midY - frame.midY) <= 4
        && (abs($0.midX - frame.midX) <= 4 && abs($0.width - frame.width) <= 32
          || min($0.width, frame.width) >= 500 && abs($0.maxX - frame.maxX) <= 4)
    }
  }

  /// 点开一个图标要先露出哪一段（借不出来、改在原处点时用）
  static func revealing(_ section: Section, from state: State) -> State {
    switch section {
    case .shown: state
    case .hidden: state == .collapsed ? .expanded : state
    case .alwaysHidden: .expandedAll
    }
  }

  /// 菜单栏上的一点（屏幕坐标）拉回它那块屏里。菜单栏自动隐藏、全屏时整条可能滑到屏幕上沿外面，图标跟着：那一点哪块屏都不在，
  /// 或者落在摆在它上面的那块屏的底边。顶边离它最近的那块才是它的
  static func inScreen(_ point: CGPoint, screens: [CGRect]) -> CGPoint {
    let tops = screens.filter { $0.minX <= point.x && point.x < $0.maxX }.map(\.maxY)
    guard let top = tops.min(by: { abs($0 - point.y) < abs($1 - point.y) }) else { return point }
    return CGPoint(x: point.x, y: min(point.y, top - 1))
  }

  /// 屏幕坐标（左下角为原点）换成窗口列表、辅助功能的坐标（左上角为原点，以主屏的顶边为 0）；top 是主屏的 maxY
  static func topLeft(_ rect: CGRect, top: CGFloat) -> CGRect {
    CGRect(x: rect.minX, y: top - rect.maxY, width: rect.width, height: rect.height)
  }

  /// 点击前只看屏上的窗口，目标必须是这里唯一的一扇。试借位时也用这一份判断是否已经可见。
  static func clickable(
    _ target: StatusWindow, in windows: [StatusWindow], strip: CGRect,
    blocked: [CGRect]
  ) -> Bool {
    let center = CGPoint(x: target.frame.midX, y: target.frame.midY)
    let hits = windows.filter { $0.onScreen && $0.frame.contains(center) }
    return target.onScreen && hits.count == 1 && hits.first == target
      && isShown(target.frame, strips: [strip], notches: blocked)
  }

  /// 一扇窗口是不是挂在这条菜单栏下面：顶边贴着菜单栏下沿、往下伸出去、不到半条菜单栏宽（托盘面板、弹出框）。
  /// ponytail: 按位置猜，离菜单栏超过 24 点、或比半条菜单栏还宽的弹窗认不出；要准得问辅助功能窗口的角色
  /// 窄得像一条线的不算：共用键鼠的软件在屏幕边上放的感应条，不然它一直在、就一直不自动收回（Hidden Bar #548）；
  /// 顶边可以高出屏幕一截：27 上有的弹窗连着外框一起算
  static func hangs(_ frame: CGRect, under strip: CGRect) -> Bool {
    frame.minY >= strip.minY - strip.height && frame.minY <= strip.maxY + 24
      && frame.maxY > strip.maxY + 8 && frame.width >= 8 && frame.width <= strip.width / 2
      && strip.minX <= frame.midX && frame.midX <= strip.maxX
  }

  /// 点开一个图标后新出来的一扇窗口算不算它的弹窗：挂在菜单栏下面、横向罩住图标。点了打开的主窗口不算，不然窗口开多久图标就借多久
  static func isPopup(_ frame: CGRect, icon: CGRect, strip: CGRect) -> Bool {
    hangs(frame, under: strip) && frame.minX - 40 <= icon.midX && icon.midX <= frame.maxX + 40
  }

  /// 挪到哪：竖线（|）右边、落进去以后整个图标在 limit（刘海、前台 App 菜单的右沿）右边的那些里最靠左的一扇——落在它左边，
  /// 占的就是它左边那一格（菜单栏靠右排，插进去的左边那些往左让）。一扇都放不下 nil
  static func dropTarget(
    width: CGFloat, in windows: [StatusWindow], rightOf line: CGFloat, clearOf limit: CGFloat,
    excluding id: UInt32
  ) -> StatusWindow? {
    windows.filter {
      $0.onScreen && $0.id != id && $0.frame.minX >= line && $0.frame.minX - width >= limit
    }
    .min { $0.frame.minX < $1.frame.minX }
  }

  /// 挪回哪：挪之前它右边紧挨着的那扇（落回它左边）；它在最右边就左边那扇（落回它右边）。屏幕外的窗口会互相压着（15.7 上量到
  /// 压住 19 点，PR #116）：压在它身上的不算邻居，照那条边放回去贴不齐，会当成没挪成、一趟趟重拖
  static func returnSpot(for id: UInt32, in windows: [StatusWindow]) -> (
    neighbor: UInt32, side: Side
  )? {
    let sorted = windows.sorted { $0.frame.minX < $1.frame.minX }
    guard let index = sorted.firstIndex(where: { $0.id == id }) else { return nil }
    let frame = sorted[index].frame
    if let right = sorted.dropFirst(index + 1).first(where: { $0.frame.minX >= frame.maxX - 2 }) {
      return (right.id, .leftOf)
    }
    if let left = sorted.prefix(index).last(where: { $0.frame.maxX <= frame.minX + 2 }) {
      return (left.id, .rightOf)
    }
    return nil
  }

  /// 挪到了：落在左边 = 它的右沿贴着邻居的左沿，右边反过来（差 slack 点以内也算）
  static func landed(_ frame: CGRect, _ side: Side, of neighbor: CGRect, slack: CGFloat = 2) -> Bool
  {
    guard abs(frame.midY - neighbor.midY) <= 4 else { return false }
    return switch side {
    case .leftOf: abs(frame.maxX - neighbor.minX) <= slack
    case .rightOf: abs(frame.minX - neighbor.maxX) <= slack
    }
  }

  /// 松手以后一次次读到的两个框（图标、邻居），这一趟落没落对；nil = 还在滑，再等。26 上控制中心让邻居滑着让位，约半秒（用户录屏
  /// 逐帧量的，Thaw 的注释也这么写）：贴上了当场算成；没贴上的要等两个都停住（连着 stillReads 次没变）再下结论
  struct Landing {
    private let screens: [CGRect]
    private var last: [CGRect?] = []
    private var still = 0
    static let stillReads = 10

    init(screens: [CGRect] = []) { self.screens = screens }

    mutating func read(_ frame: CGRect?, _ side: Side, of neighbor: CGRect?) -> Bool? {
      if let frame, let neighbor, landed(frame, side, of: neighbor) { return true }
      // 报的还是指针被夹住的那一点：没摆好，不算停住
      if let frame, isAtLeftEdge(frame, screens: screens) { return nil }
      still = last == [frame, neighbor] ? still + 1 : 0
      last = [frame, neighbor]
      guard still >= Self.stillReads else { return nil }
      guard let frame, let neighbor else { return false }
      // 停住了还差一点：两扇之间塞不下别的图标就是挨着
      return landed(frame, side, of: neighbor, slack: 8)
    }
  }

  /// 压在一块屏左上角：那里是苹果菜单，不会真有图标。往屏幕外拖的时候系统把指针夹在这里，图标的窗口跟着报这一点，松手后还要
  /// 等一阵才报真的位置（别家的日志：26 上 (0, 16)、(3, 22)，15 上往右拖是右沿 1511）。screens 和 frame 都是左上角为原点的坐标：
  /// 上下叠着的屏，一块的左沿会落在另一块的图标那一截里，要连着看是不是这块屏的菜单栏
  static func isAtLeftEdge(_ frame: CGRect, screens: [CGRect]) -> Bool {
    screens.contains {
      frame.minX < $0.minX + 8 && frame.maxX > $0.minX && (0..<50).contains(frame.midY - $0.minY)
    }
  }

  /// 26 起两种按法都试过、第一种又重来了一趟（15 只有一种，也给三趟），它还停在原处：系统不让挪，不再试（藏指针、发事件都白搭）。
  /// 挪动过又落错地方的不算，照旧重来
  static func refuses(attempt: Int, start: CGRect?, now: CGRect?) -> Bool {
    guard attempt >= 2, let start, let now else { return false }
    return abs(now.midX - start.midX) <= 1
  }

  /// 松手的那一点：邻居的左沿 / 右沿。inset：26 上往要落的那一侧让 1 点——正好落在边上，系统两边都可能挑（录屏里同一个落点
  /// 两种结果都有；Thaw #923、#1035 同样让 1 点）
  static func dropX(_ side: Side, of neighbor: CGRect, inset: CGFloat) -> CGFloat {
    side == .leftOf ? neighbor.minX - inset : neighbor.maxX + inset
  }
}
