// 菜单栏收纳在 macOS 27 上的第二种收起方式（PLAN §10「菜单栏收纳」D2「系统开关」，2026-12-10 用户「做 D2」）：直接拨
// 系统设置 › 菜单栏「允许在菜单栏中显示」里那个 App 的开关。比白名单（MenuBarAllowList）好在没有副作用：时钟、正在播放、专注模式、
// 麦克风提示照常；Kitty 不在「应用程序」里也能收。代价：改的是用户的系统设置；Kitty 在收着时崩了，那几个 App 要等 Kitty 再打开才回来。
// - 数据（2026-12-10 本机只读 + 写入探针，共享笔记 notes.md）：控制中心的偏好（组容器 group.com.apple.controlcenter）里
//   `trackedApplications` 是一段 Data，里面是二进制 plist 的数组、键值交替（Swift 编码非字符串键的字典）：键 `{bundle: {_0: id}}`，
//   值 `{isAllowed, location, menuItemLocations}`。只改值里的 `isAllowed`，别的一个字节不动；数组里没有的 App（系统还没记过它）拨不了。
// - 读写走 cfprefsd 的私有函数 `_CFPreferences{Copy,Set,Synchronize}…WithContainer`（CoreFoundation，按名字现取，取不到就没有
//   这种方式）。写完同步一下系统当场认（探针：图标当场消失，不用推菜单栏）。cfprefsd 第一次要用户在打开面板里选一次那份文件才肯读
//   （requestAccess），之后不用再选。#101：27.2.1 上即使回读一致，菜单栏也可能没变；能用只在 27.0.1 上验过（27.1、27.2.0 没验），
//   所以只在 27.0 上用，27.1 起不再访问这份偏好，包括恢复旧账。
// - **只拨自己关的**：Kitty 关过哪些记在账本 Prefs.menuBarTidySwitchedOff（这台 Mac 自己的，不注册默认值），先记账再写；打开只打开账上的。
//   用户自己在系统设置里关掉的 App 不碰。停（移除插件、退出、换回白名单）= 账上的全部打开、清账；启动时插件没添加着但账上还有（上次崩了）也打开。
// - 都是本机进程间的同步调用（读一次 1–80 ms），在主线程、只在要拨的那一刻调（MenuBarTidy 按「该关哪些」变了才来）。

import AppKit
import UniformTypeIdentifiers
import os

nonisolated enum MenuBarSystemSwitch {
  private typealias CopyFn =
    @convention(c) (CFString, CFString, CFString, CFString, CFString) ->
    Unmanaged<CFPropertyList>?
  private typealias SetFn =
    @convention(c) (
      CFString, CFPropertyList?, CFString, CFString, CFString, CFString
    ) -> Void
  private typealias SyncFn =
    @convention(c) (CFString, CFString, CFString, CFString) -> DarwinBoolean

  private static var domain: CFString { "group.com.apple.controlcenter" as CFString }
  private static var key: CFString { "trackedApplications" as CFString }

  /// 组容器的根目录（cfprefsd 认的 container）和那份偏好文件
  static var containerURL: URL {
    FileManager.default.homeDirectoryForCurrentUser.appending(
      path: "Library/Group Containers/group.com.apple.controlcenter")
  }
  static var fileURL: URL {
    containerURL.appending(path: "Library/Preferences/group.com.apple.controlcenter.plist")
  }

  /// #101：文件授权、函数存在、进程内能读回都不能证明系统采用了改动。只认验过的 27.0，别的版本在验证前不试写。
  static func supports(_ version: OperatingSystemVersion) -> Bool {
    version.majorVersion == 27 && version.minorVersion == 0
  }

  private static let functions: (copy: CopyFn, set: SetFn, sync: SyncFn)? = {
    guard supports(ProcessInfo.processInfo.operatingSystemVersion),
      let handle = dlopen(
        "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation", RTLD_NOW),
      let copy = dlsym(handle, "_CFPreferencesCopyValueWithContainer"),
      let set = dlsym(handle, "_CFPreferencesSetValueWithContainer"),
      let sync = dlsym(handle, "_CFPreferencesSynchronizeWithContainer")
    else { return nil }
    return (
      unsafeBitCast(copy, to: CopyFn.self), unsafeBitCast(set, to: SetFn.self),
      unsafeBitCast(sync, to: SyncFn.self)
    )
  }()

  /// 这台系统上有这种方式（系统版本和私有函数都要满足）
  static var isAvailable: Bool { functions != nil }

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
    guard let functions else { return nil }
    let container = containerURL.path as CFString
    guard
      functions.sync(domain, kCFPreferencesCurrentUser, kCFPreferencesAnyHost, container).boolValue
    else { return nil }
    return functions.copy(
      key, domain, kCFPreferencesCurrentUser, kCFPreferencesAnyHost, container)?
      .takeRetainedValue() as? Data
  }

  enum WriteResult { case written, stale, failed }

  /// 写回去。base：算这一份时读到的；写之前再读一次，别人（系统菜单栏进程、用户在系统设置里）刚改过就不写（.stale，调用方
  /// 重读重算）。写完同步、读回来核对改的那几项（别的字段系统会接着改，不按整段比）
  static func write(
    _ data: Data, over base: Data, expecting changes: [String: Bool], willWrite: () -> Void = {}
  ) -> WriteResult {
    guard let functions, let current = read() else { return .failed }
    guard current == base else { return .stale }
    // 只有真的要写才记账。读不到或别人刚关掉的 App 不能算到 Kitty 头上。
    willWrite()
    let container = containerURL.path as CFString
    functions.set(
      key, data as CFData, domain, kCFPreferencesCurrentUser, kCFPreferencesAnyHost, container)
    guard
      functions.sync(domain, kCFPreferencesCurrentUser, kCFPreferencesAnyHost, container).boolValue,
      let after = read().flatMap(allowed(in:)),
      changes.allSatisfy({ after[$0.key] == $0.value })
    else { return .failed }
    return .written
  }

  enum Access { case granted, cancelled, denied }

  /// 文件选对了仍可能读不到系统开关，这时再选文件也没用。
  @MainActor static func requestAccess() -> Access {
    guard isAvailable else { return .denied }
    if read().flatMap(allowed(in:)) != nil { return .granted }
    let panel = NSOpenPanel()
    panel.message = String(
      localized: "请选中「group.com.apple.controlcenter.plist」，让 Kitty Tools 能拨系统设置里菜单栏的开关")
    panel.prompt = String(localized: "允许")
    panel.allowedContentTypes = [.propertyList]
    panel.directoryURL = fileURL.deletingLastPathComponent()
    panel.canChooseDirectories = false
    panel.allowsMultipleSelection = false
    NSApp.activate()
    guard panel.runModal() == .OK, let url = panel.url,
      url.standardizedFileURL.path == fileURL.standardizedFileURL.path
    else { return .cancelled }
    _ = url.startAccessingSecurityScopedResource()
    return read().flatMap(allowed(in:)) != nil ? .granted : .denied
  }

  // MARK: - 纯函数（单测锁住）

  /// 每个记着的 App 的开关。键值损坏或重复时不能拿一份残缺的名单去清恢复账。
  static func allowed(in data: Data) -> [String: Bool]? {
    decode(data)?.allowed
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
  /// 关：该藏、现在开着的（用户自己关掉的不算 Kitty 关的）；开：账上的、不该藏了的。返回要写的变化和新的账
  static func plan(hide: Set<String>, switchedOff: Set<String>, allowed: [String: Bool]) -> (
    changes: [String: Bool], switchedOff: Set<String>
  ) {
    var changes: [String: Bool] = [:]
    var ledger = switchedOff
    for bundle in hide where allowed[bundle] == true {
      changes[bundle] = false
      ledger.insert(bundle)
    }
    for bundle in switchedOff.subtracting(hide) {
      if allowed[bundle] == false { changes[bundle] = true }
      ledger.remove(bundle)
    }
    return (changes, ledger)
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
      guard let bundle = bundle(of: key), !bundle.isEmpty, map[bundle] == nil,
        let allowed = (items[index + 1] as? [String: Any])?["isAllowed"] as? NSNumber,
        CFGetTypeID(allowed) == CFBooleanGetTypeID()
      else { return nil }
      map[bundle] = allowed.boolValue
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
