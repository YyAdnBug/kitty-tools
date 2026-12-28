// 菜单栏收纳在 macOS 27 上的第二种收起方式（PLAN §10「菜单栏收纳」D2「系统开关」，2026-12-10 用户「做 D2」）：直接拨
// 系统设置 › 菜单栏「允许在菜单栏中显示」里那个 App 的开关。比白名单（MenuBarAllowList）好在没有副作用：时钟、正在播放、专注模式、
// 麦克风提示照常；Kitty 不在「应用程序」里也能收。代价：改的是用户的系统设置；Kitty 在收着时崩了，那几个 App 要等 Kitty 再打开才回来。
// - 数据（2026-12-10 本机只读 + 写入探针，共享笔记 notes.md）：控制中心的偏好（组容器 group.com.apple.controlcenter）里
//   `trackedApplications` 是一段 Data，里面是二进制 plist 的数组、键值交替（Swift 编码非字符串键的字典）：键 `{bundle: {_0: id}}`，
//   值 `{isAllowed, location, menuItemLocations}`。只改值里的 `isAllowed`，别的一个字节不动；数组里没有的 App（系统还没记过它）拨不了。
// - 读写走公开的 CFPreferences，domain 写那份文件的**绝对路径、去掉 .plist**（照 Disbar；2026-12-21 起）。原来用 cfprefsd 的私有
//   函数 `_CFPreferences…WithContainer`：#101 里 27.2.1 上回读一致、菜单栏却没变，27.1 起整个停用了。2026-12-20 本机 27.3（26C62）
//   写入探针：公开接口 + 路径 domain，关掉一个 App 1.5 s 内从菜单栏消失、16 s 后还藏着（白名单同时开着也照样），打开 1.5 s 内回来，
//   不用「先开再关」、不用重启系统菜单栏进程（探针在终端里跑，用的是终端自己的授权）。Kitty 自己（Dev 版测试宿主实测）没选过
//   那份文件时公开、私有两种读法都读不到，所以第一次仍要用户在打开面板里选一次（requestAccess，同 Thaw 的「菜单栏布局访问」）。
// - 回读一致不代表菜单栏变了（#101）：MenuBarTidy 拨完 2 秒用辅助功能看菜单栏上还画不画着关掉的 App，一个都没下去就打开再关一次，
//   还不行才换回白名单。
// - **只拨自己关的**：Kitty 关过哪些记在账本 Prefs.menuBarTidySwitchedOff（这台 Mac 自己的，不注册默认值），先记账再写；打开只打开账上的。
//   用户自己在系统设置里关掉的 App 不碰。停（移除插件、退出、换回白名单）= 账上的全部打开、清账；启动时插件没添加着但账上还有（上次崩了）也打开。
// - 都是本机进程间的同步调用（读一次 1–80 ms），在主线程、只在要拨的那一刻调（MenuBarTidy 按「该关哪些」变了才来）。

import AppKit
import UniformTypeIdentifiers
import os

nonisolated enum MenuBarSystemSwitch {
  private static var key: CFString { "trackedApplications" as CFString }

  /// 组容器的根目录（cfprefsd 认的 container）和那份偏好文件
  static var containerURL: URL {
    FileManager.default.homeDirectoryForCurrentUser.appending(
      path: "Library/Group Containers/group.com.apple.controlcenter")
  }
  static var fileURL: URL {
    containerURL.appending(path: "Library/Preferences/group.com.apple.controlcenter.plist")
  }

  /// CFPreferences 的 domain：那份文件的绝对路径、去掉 .plist
  private static var domain: CFString { fileURL.deletingPathExtension().path as CFString }

  /// 27 上用（15–26 用分隔线，不碰这份偏好）。公开接口验过 27.3，私有接口验过 27.0.1；28 没验，先不试
  static func supports(_ version: OperatingSystemVersion) -> Bool {
    version.majorVersion == 27
  }

  /// 这台系统上有这种方式
  static let isAvailable = supports(ProcessInfo.processInfo.operatingSystemVersion)

  /// 升级后第一次启动插件就换回默认方式。旧账要留给用户核对，不能当成已经恢复。
  static func fallBackIfUnavailable(_ defaults: UserDefaults, available: Bool = isAvailable) -> Bool
  {
    guard !available, defaults.string(forKey: Prefs.menuBarTidyEngine) == "systemSwitch" else {
      return false
    }
    defaults.removeObject(forKey: Prefs.menuBarTidyEngine)
    return true
  }

  /// 现在的 trackedApplications：先同步一下（从 cfprefsd 重新读，不拿进程里缓存的旧样子）；cfprefsd 不肯给（还没选过那份文件）nil
  static func read() -> Data? {
    guard isAvailable,
      CFPreferencesSynchronize(domain, kCFPreferencesCurrentUser, kCFPreferencesAnyHost)
    else { return nil }
    return CFPreferencesCopyValue(key, domain, kCFPreferencesCurrentUser, kCFPreferencesAnyHost)
      as? Data
  }

  enum WriteResult { case written, stale, failed }

  /// 写回去。base：算这一份时读到的；写之前再读一次，别人（系统菜单栏进程、用户在系统设置里）刚改过就不写（.stale，调用方
  /// 重读重算）。写完同步、读回来核对改的那几项（别的字段系统会接着改，不按整段比）
  static func write(
    _ data: Data, over base: Data, expecting changes: [String: Bool], willWrite: () -> Void = {}
  ) -> WriteResult {
    guard let current = read() else { return .failed }
    guard current == base else { return .stale }
    // 只有真的要写才记账。读不到或别人刚关掉的 App 不能算到 Kitty 头上。
    willWrite()
    CFPreferencesSetValue(
      key, data as CFData, domain, kCFPreferencesCurrentUser, kCFPreferencesAnyHost)
    guard CFPreferencesSynchronize(domain, kCFPreferencesCurrentUser, kCFPreferencesAnyHost),
      let after = read().flatMap(allowed(in:)),
      changes.allSatisfy({ after[$0.key] == $0.value })
    else { return .failed }
    return .written
  }

  /// denied：文件选对了系统还是不给读；unsupported：读得到、解不开（系统换了写法），或者这台系统上没有这种方式
  enum Access { case granted, cancelled, denied, unsupported }

  /// 正开着的那个选文件的窗口：设置页和刘海岛上各有一个按钮，再点一下拿到最前，不叠第二个
  @MainActor private static weak var picking: NSOpenPanel?

  /// 读得到就直接交回结果，读不到先让用户选那份文件。文件选对了仍可能读不到，这时再选也没用。
  /// 窗口走 FilePanel：从刘海岛上点时 Kitty 不在前台，自己 activate + runModal 在 27 上会开在别的窗口后面
  @MainActor static func requestAccess(_ done: @escaping (Access) -> Void) {
    guard isAvailable else { return done(.unsupported) }
    if let data = read() { return done(allowed(in: data) != nil ? .granted : .unsupported) }
    if let picking, picking.isVisible { return picking.makeKeyAndOrderFront(nil) }
    let panel = NSOpenPanel()
    panel.message = String(
      localized: "请选中「group.com.apple.controlcenter.plist」，让 Kitty Tools 能拨系统设置里菜单栏的开关")
    panel.prompt = String(localized: "允许")
    panel.allowedContentTypes = [.propertyList]
    panel.directoryURL = fileURL.deletingLastPathComponent()
    panel.canChooseDirectories = false
    panel.allowsMultipleSelection = false
    picking = panel
    FilePanel.begin(panel) { response in
      guard response == .OK, let url = panel.url,
        url.standardizedFileURL.path == fileURL.standardizedFileURL.path
      else { return done(.cancelled) }
      _ = url.startAccessingSecurityScopedResource()
      guard let data = read() else { return done(.denied) }
      done(allowed(in: data) != nil ? .granted : .unsupported)
    }
  }

  // MARK: - 纯函数（单测锁住）

  /// 每个记着的 App 的开关。键值损坏时不能拿一份残缺的名单去清恢复账；同一个 App 记了两条的（同类工具遇到过），都开着才算开着。
  static func allowed(in data: Data) -> [String: Bool]? {
    decode(data)?.allowed
  }

  /// 至少有一条记着「开」的。同一个 App 记了一条开、一条关时图标照样露着（同类工具 27.3 上遇到过）：要不要关看这个，
  /// 不看 allowed——当它已经关着就再也收不掉了
  static func open(in data: Data) -> Set<String> {
    guard let items = decode(data)?.items else { return [] }
    return Set(
      stride(from: 0, to: items.count - 1, by: 2).compactMap { index in
        (items[index + 1] as? [String: Any])?["isAllowed"] as? Bool == true
          ? bundle(of: items[index]) : nil
      })
  }

  /// 系统设置里关着它（一条开着的都没有）；读不到、系统没记过它 false
  static func isOff(_ bundle: String) -> Bool {
    guard let data = read() else { return false }
    return allowed(in: data)?[bundle] == false && !open(in: data).contains(bundle)
  }

  /// 把这几个 App 的开关拨成给的样子，别的原样；有一个都没变 / 解不出来 nil
  static func setting(_ changes: [String: Bool], in data: Data) -> Data? {
    guard var items = decode(data)?.items else { return nil }
    var changed = false
    for index in stride(from: 0, to: items.count - 1, by: 2) {
      guard let bundle = bundle(of: items[index]), let want = changes[bundle],
        var value = items[index + 1] as? [String: Any], value["isAllowed"] as? Bool != want
      else { continue }
      value["isAllowed"] = want
      items[index + 1] = value
      changed = true
    }
    guard changed else { return nil }
    return try? PropertyListSerialization.data(fromPropertyList: items, format: .binary, options: 0)
  }

  /// 这一次该关哪些、该开哪些（纯函数）。hide：此刻该藏的；switchedOff：账上 Kitty 关着的；allowed：系统里现在的开关。
  /// 关：该藏、现在开着的（用户自己关掉的不算 Kitty 关的）；开：账上的、不该藏了的。open：至少有一条开着的（open(in:)）。
  /// 返回要写的变化和新的账
  static func plan(
    hide: Set<String>, switchedOff: Set<String>, allowed: [String: Bool], open: Set<String> = []
  ) -> (changes: [String: Bool], switchedOff: Set<String>) {
    var changes: [String: Bool] = [:]
    var ledger = switchedOff
    for bundle in hide where allowed[bundle] == true || open.contains(bundle) {
      changes[bundle] = false
      ledger.insert(bundle)
    }
    for bundle in switchedOff.subtracting(hide) {
      if allowed[bundle] == false { changes[bundle] = true }
      ledger.remove(bundle)
    }
    return (changes, ledger)
  }

  /// 该藏的这些 App 要拨哪几条开关：一般就是它自己那条。装在别的 App 里的小助手没有自己的一条，系统把它记在外层 App 那条的
  /// menuItemLocations 里（同类工具的记录）：拨外层的——那条管着的（外层自己、别的小助手）有要露着的（shown）、不止一条列着它的不动。
  /// 要藏的是外层自己、里面的小助手要露着时也不拨：一关两个都没了（Thaw #1991）
  static func switches(for hide: Set<String>, shown: Set<String>, in data: Data) -> Set<String> {
    guard let (items, allowed) = decode(data) else { return hide }
    var owners: [String: Set<String>] = [:]
    var covers: [String: Set<String>] = [:]
    /// 外层那条连带管着的小助手（没有自己一条的）
    var wards: [String: Set<String>] = [:]
    for index in stride(from: 0, to: items.count, by: 2) {
      guard let owner = bundle(of: items[index]),
        let places = (items[index + 1] as? [String: Any])?["menuItemLocations"] as? [Any]
      else { continue }
      covers[owner, default: [owner]].formUnion(places.compactMap(bundle(of:)))
      for helper in places.compactMap(bundle(of:)) where allowed[helper] == nil {
        owners[helper, default: []].insert(owner)
        wards[owner, default: []].insert(helper)
      }
    }
    return Set(
      hide.compactMap { app in
        guard wards[app]?.isDisjoint(with: shown) != false else { return nil }
        guard let owner = owners[app], owner.count == 1, let outer = owner.first,
          covers[outer]?.isDisjoint(with: shown) == true
        else { return app }
        return outer
      })
  }

  /// Kitty 关着的、有图标的这几个。bundle 换成管着它的那条开关：没有自己一条的小助手算外层的（同 switches）
  static func closed(
    _ apps: [(bundle: String, pid: pid_t)], ledger: Set<String>, in data: Data
  ) -> [(bundle: String, pid: pid_t)] {
    let allowed = allowed(in: data) ?? [:]
    return apps.compactMap { app in
      let bundle =
        allowed[app.bundle] == nil
        ? switches(for: [app.bundle], shown: [], in: data).first ?? app.bundle : app.bundle
      return allowed[bundle] == false && ledger.contains(bundle) ? (bundle, app.pid) : nil
    }
  }

  /// 系统是不是没认刚关的那几个（fresh）：Kitty 关掉、有图标的（off）一个都没从菜单栏上下去。drawn：菜单栏上此刻画着的。
  /// nil = 这次看不出来：菜单栏一格都没读到（系统菜单栏进程正忙、没授权），或刚关的还没读到图标（它刚打开）
  static func isIgnored(
    _ off: [(bundle: String, pid: pid_t)], fresh: Set<String>, drawn: Set<pid_t>
  ) -> Bool? {
    guard !drawn.isEmpty, off.contains(where: { fresh.contains($0.bundle) }) else { return nil }
    return off.allSatisfy { drawn.contains($0.pid) }
  }

  private static func decode(_ data: Data) -> (items: [Any], allowed: [String: Bool])? {
    guard
      let items = try? PropertyListSerialization.propertyList(from: data, format: nil) as? [Any],
      items.count % 2 == 0
    else { return nil }
    var map: [String: Bool] = [:]
    for index in stride(from: 0, to: items.count, by: 2) {
      guard let key = items[index] as? [String: Any] else { return nil }
      // 其他类型的标识原样保留，只解按 bundle 存的记录。
      guard key["bundle"] != nil else { continue }
      guard let bundle = bundle(of: key), !bundle.isEmpty,
        let allowed = (items[index + 1] as? [String: Any])?["isAllowed"] as? NSNumber,
        CFGetTypeID(allowed) == CFBooleanGetTypeID()
      else { return nil }
      map[bundle] = (map[bundle] ?? true) && allowed.boolValue
    }
    guard items.isEmpty || !map.isEmpty else { return nil }
    return (items, map)
  }

  private static func bundle(of key: Any) -> String? {
    ((key as? [String: Any])?["bundle"] as? [String: Any])?["_0"] as? String
  }

  // MARK: - 账本

  static func ledger(_ defaults: UserDefaults) -> Set<String> {
    Set(defaults.stringArray(forKey: Prefs.menuBarTidySwitchedOff) ?? [])
  }

  /// 账上此刻还关着的；读不了时说不准，整本账都算
  static func stillOff(_ defaults: UserDefaults) -> Set<String> {
    let ledger = ledger(defaults)
    guard !ledger.isEmpty, let now = read().flatMap(allowed(in:)) else { return ledger }
    return ledger.filter { now[$0] == false }
  }

  /// 存账并当场落盘（先记账再拨开关：拨完就崩、账却没落下的话，那个 App 就没人打开了）
  static func saveLedger(_ ledger: Set<String>, _ defaults: UserDefaults) {
    if ledger.isEmpty {
      defaults.removeObject(forKey: Prefs.menuBarTidySwitchedOff)
    } else {
      defaults.set(ledger.sorted(), forKey: Prefs.menuBarTidySwitchedOff)
    }
    defaults.synchronize()
  }

  /// 按账打开：读回来确认开着了的（和系统已经不记的）从账上去掉，还关着的留在账上。返回还关着的（nil = 账上没有了）。
  /// 读不了（没访问权、cfprefsd 不肯）时账原样留着
  @MainActor @discardableResult static func restore(_ defaults: UserDefaults = .standard)
    -> [String]?
  {
    let ledger = ledger(defaults)
    guard !ledger.isEmpty else { return nil }
    guard isAvailable else { return ledger.sorted() }
    guard let data = read(), let allowed = allowed(in: data) else {
      Log.menuBarTidy.error("menubar-tidy: 读不了系统开关，Kitty 关掉的没打开回来")
      return ledger.sorted()
    }
    let plan = plan(hide: [], switchedOff: ledger, allowed: allowed)
    if !plan.changes.isEmpty, let next = setting(plan.changes, in: data) {
      var result = write(next, over: data, expecting: plan.changes)
      // 读和写之间系统刚改过：重读重算一次
      if result == .stale, let fresh = read(), let freshAllowed = Self.allowed(in: fresh) {
        let again = Self.plan(hide: [], switchedOff: ledger, allowed: freshAllowed)
        if let retry = setting(again.changes, in: fresh) {
          result = write(retry, over: fresh, expecting: again.changes)
        }
      }
      if result != .written { Log.menuBarTidy.error("menubar-tidy: 系统开关没打开回来") }
    }
    guard let now = read().flatMap(allowed(in:)) else { return ledger.sorted() }
    let left = ledger.filter { now[$0] == false }
    saveLedger(left, defaults)
    return left.isEmpty ? nil : left.sorted()
  }

  /// 账上那几个 App 的名字（岛上说还关着哪几个）
  @MainActor static func names(_ bundles: [String]) -> String {
    ListFormatter.localizedString(
      byJoining: bundles.map { bundle in
        NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundle).map {
          FileManager.default.displayName(atPath: $0.path)
            .replacingOccurrences(of: ".app", with: "")
        } ?? bundle
      })
  }
}
