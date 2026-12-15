// 启动器使用记录（launcher_usage 表，和剪贴板共用一个库）：每行 = (查询, 类型, 目标)。
// 查询为空的行是全局使用分（时间常数 14 天，给空查询的「常用」和排序加成）；非空的是「这个查询选过它」
// （时间常数 28 天：2026-11-10 论坛反馈「输 s 回车开了 Safari」，原来 3 天，一周开一次的 App 选过也等于没学；对标 Alfred 的
// 4 周窗口）。每用一次：分 = 衰减到现在的分 + 1（修旧版次数永不衰减，§11 #31）。
// 输入的开头也算（同日，对标 Raycast「打过的输入或它的开头」）：在「sha」下选过 Shadowrocket，输「s」「sh」时按一半算。
// 内存里一份字典，改动直接写库（修旧版另起线程整份覆盖写 JSON、可能乱序，§11 #29）。
// 收藏（体检 D13，launcher_favorites 表）：用户自己挑的，空查询排在「常用」上面，按加入顺序、⌥⌘↑↓ 调，最多 8 个
// （自己加的时候；全局同步时两台同时各加一个可以超过，都留着）；清空使用记录不动它。收藏接进全局同步（文件末尾）。

import Foundation
import OSLog

final class LauncherUsage {
  struct Entry: Equatable {
    var query: String
    var kind: LauncherItem.Kind
    var target: String
    /// 「常用」里显示的标题（网址、文件不在任何目录里，靠它还原）
    var title: String
    var score: Double
    var usedAt: Date
    /// 最后一次是从书签 / 快捷链接打开的（LauncherItem.listed）：启动器只在它还在那份列表里时列出来，
    /// 不当「用过的网址」自己找回来（issue #10）
    var listed = false
  }

  static let globalTimeConstant: TimeInterval = 14 * 86_400
  static let queryTimeConstant: TimeInterval = 28 * 86_400
  /// 超过就删掉分最低的（全局 / 查询各自计）
  static let globalLimit = 1024
  static let queryLimit = 1024

  /// 收藏的一项（按 kind + target 认，标题给网址 / 文件还原用）
  struct Favorite: Equatable {
    var kind: LauncherItem.Kind
    var target: String
    var title: String
  }

  /// 收藏最多几个：和空查询的行数一样，收藏满了就没有「常用」
  static let favoriteLimit = 8

  private(set) var entries: [String: Entry] = [:] {
    didSet { prefixCache = nil }
  }
  /// 输入的开头也算：这次输入（折叠后）是哪些记录的查询的开头（不含一字不差的那条），按条目分组。
  /// 每敲一个字要给几百个 App 各算一次加成，先把这一轮要看的记录挑出来；记录一变就作废
  private var prefixCache: (query: String, entries: [String: [Entry]])?
  /// 输入的开头对上的那些记录按几成算
  static let prefixWeight = 0.5
  /// 按顺序（加入先后，⌥⌘↑↓ 调过的按调过的）
  private(set) var favorites: [Favorite] = []
  private let db: Database

  init(db: Database) throws {
    self.db = db
    try SyncLedger.prepare(db)
    try db.execute(
      """
      CREATE TABLE IF NOT EXISTS launcher_usage(
        query TEXT NOT NULL, kind TEXT NOT NULL, target TEXT NOT NULL, title TEXT NOT NULL DEFAULT '',
        score REAL NOT NULL, used_at REAL NOT NULL, PRIMARY KEY(query, kind, target))
      """)
    // listed（issue #10，0.7.3）：带默认值的一列。旧版本的读写都写明列名、碰不到它（旧版本再记一次会写回默认的 0，
    // 只是又能当「用过的网址」搜到），所以不用别的迁移
    let columns = try db.query("PRAGMA table_info(launcher_usage)") { $0.text(1) }
    if !columns.contains("listed") {
      try db.execute("ALTER TABLE launcher_usage ADD COLUMN listed INTEGER NOT NULL DEFAULT 0")
    }
    let rows = try db.query(
      "SELECT query, kind, target, title, score, used_at, listed FROM launcher_usage"
    ) {
      row -> Entry? in
      guard let query = row.text(0), let kind = row.text(1).flatMap(LauncherItem.Kind.init),
        let target = row.text(2), let score = row.double(4), let usedAt = row.double(5)
      else { return nil }
      return Entry(
        query: query, kind: kind, target: target, title: row.text(3) ?? "", score: score,
        usedAt: Date(timeIntervalSinceReferenceDate: usedAt), listed: row.int(6) == 1)
    }
    for entry in rows.compactMap({ $0 }) { entries[Self.key(entry)] = entry }
    try db.execute(
      """
      CREATE TABLE IF NOT EXISTS launcher_favorites(
        kind TEXT NOT NULL, target TEXT NOT NULL, title TEXT NOT NULL DEFAULT '',
        position INTEGER NOT NULL, PRIMARY KEY(kind, target))
      """)
    favorites = try db.query(
      "SELECT kind, target, title FROM launcher_favorites ORDER BY position"
    ) { row -> Favorite? in
      guard let kind = row.text(0).flatMap(LauncherItem.Kind.init), let target = row.text(1)
      else { return nil }
      return Favorite(kind: kind, target: target, title: row.text(2) ?? "")
    }.compactMap { $0 }
  }

  static func normalize(_ query: String) -> String {
    LauncherMatch.fold(query).split(whereSeparator: \.isWhitespace).joined(separator: " ")
  }

  static func decayed(_ score: Double, from usedAt: Date, to now: Date, timeConstant: TimeInterval)
    -> Double
  {
    score * exp(-max(0, now.timeIntervalSince(usedAt)) / timeConstant)
  }

  /// 执行成功后记一次：全局一行，有查询再记一行
  func record(_ item: LauncherItem, query: String, now: Date = .now) {
    let normalized = Self.normalize(query)
    for (query, timeConstant) in [
      ("", Self.globalTimeConstant), (normalized, Self.queryTimeConstant),
    ]
    where query == "" || !normalized.isEmpty {
      let key = Self.key(query, item.kind, item.target)
      let previous = entries[key].map {
        Self.decayed($0.score, from: $0.usedAt, to: now, timeConstant: timeConstant)
      }
      let entry = Entry(
        query: query, kind: item.kind, target: item.target, title: item.title,
        score: (previous ?? 0) + 1, usedAt: now, listed: item.listed)
      entries[key] = entry
      write(entry)
    }
    prune(now: now)
  }

  /// (全局使用分, 这个查询的使用分)，都已衰减到现在
  func boost(for item: LauncherItem, query: String, now: Date = .now) -> (
    global: Double, query: Double
  ) {
    let global = entries[Self.key("", item.kind, item.target)].map {
      Self.decayed($0.score, from: $0.usedAt, to: now, timeConstant: Self.globalTimeConstant)
    }
    let normalized = Self.normalize(query)
    guard !normalized.isEmpty else { return (global ?? 0, 0) }
    let decayed = { (entry: Entry) in
      Self.decayed(entry.score, from: entry.usedAt, to: now, timeConstant: Self.queryTimeConstant)
    }
    let exact = entries[Self.key(normalized, item.kind, item.target)].map(decayed) ?? 0
    let longer = longerQueries(normalized)[Self.key("", item.kind, item.target)] ?? []
    return (global ?? 0, exact + Self.prefixWeight * longer.map(decayed).reduce(0, +))
  }

  /// 在一字不差的这个输入下选过它（E8：这种才排到固定行前面；开头对上的不算）
  func chose(_ item: LauncherItem, query: String) -> Bool {
    let normalized = Self.normalize(query)
    return !normalized.isEmpty && entries[Self.key(normalized, item.kind, item.target)] != nil
  }

  /// 查询以这次输入开头、又比它长的记录，按「类型 + 目标」分组（键同全局那一行）
  private func longerQueries(_ normalized: String) -> [String: [Entry]] {
    if let prefixCache, prefixCache.query == normalized { return prefixCache.entries }
    var found: [String: [Entry]] = [:]
    for entry in entries.values
    where entry.query.count > normalized.count && entry.query.hasPrefix(normalized) {
      found[Self.key("", entry.kind, entry.target), default: []].append(entry)
    }
    prefixCache = (normalized, found)
    return found
  }

  /// 全局使用分最高的若干条（「常用」由调用方再按能否还原过滤）
  func top(_ limit: Int, now: Date = .now) -> [Entry] {
    entries.values.filter { $0.query.isEmpty }
      .sorted {
        Self.decayed($0.score, from: $0.usedAt, to: now, timeConstant: Self.globalTimeConstant)
          > Self.decayed($1.score, from: $1.usedAt, to: now, timeConstant: Self.globalTimeConstant)
      }
      .prefix(limit).map { $0 }
  }

  /// 忘掉一项的全部使用记录（全局和各个查询）：「常用」里 ⌘⌫。返回删掉的，⌘Z 用 restore 放回（体检 B38）
  @discardableResult func forget(_ item: LauncherItem) -> [Entry] {
    let forgotten = entries.filter { $0.value.kind == item.kind && $0.value.target == item.target }
    for key in forgotten.keys { entries[key] = nil }
    catchingErrors {
      try db.execute(
        "DELETE FROM launcher_usage WHERE kind = ? AND target = ?",
        [item.kind.rawValue, item.target])
    }
    return Array(forgotten.values)
  }

  /// 撤销 forget：原样写回（分和时间都是删之前的）
  func restore(_ forgotten: [Entry]) {
    for entry in forgotten {
      entries[Self.key(entry)] = entry
      write(entry)
    }
  }

  /// 设置 › 启动器「清空使用记录」：排序和「常用」从头学（收藏不动）
  func clearAll() {
    entries = [:]
    catchingErrors { try db.execute(Self.dropUsage) }
  }
  /// 使用记录整张表（里面有输入过的查询、打开过的网址和文件）；每日备份里也不留，用的是同一句（Backup.dropped）
  nonisolated static let dropUsage = "DELETE FROM launcher_usage"

  // MARK: 收藏

  func isFavorite(_ item: LauncherItem) -> Bool {
    favorites.contains { $0.kind == item.kind && $0.target == item.target }
  }

  /// 加入（排到最后）/ 取消收藏；满了不加，返回 false。visible：看得见的有几个（启动器给：这台还原不出来的收藏藏着、不删、
  /// 不占名额——全局同步时它们是别的 Mac 上有用的，删了会同步删掉每一台的；不给就按全部算）。
  /// ponytail: 藏着的会一直留着（卸掉的 App 那种越积越多），真碰到再加「清理这台没有的收藏」
  @discardableResult func toggleFavorite(_ item: LauncherItem, visible: Int? = nil) -> Bool {
    if isFavorite(item) {
      favorites.removeAll { $0.kind == item.kind && $0.target == item.target }
    } else {
      guard (visible ?? favorites.count) < Self.favoriteLimit else { return false }
      favorites.append(Favorite(kind: item.kind, target: item.target, title: item.title))
    }
    saveFavorites()
    return true
  }

  /// 两个收藏换位置（⌥⌘↑↓：启动器只和看得见的邻居换，中间藏着的不动）；有一个不是收藏返回 false
  @discardableResult func swapFavorites(_ a: LauncherItem, _ b: LauncherItem) -> Bool {
    guard
      let i = favorites.firstIndex(where: { $0.kind == a.kind && $0.target == a.target }),
      let j = favorites.firstIndex(where: { $0.kind == b.kind && $0.target == b.target })
    else { return false }
    favorites.swapAt(i, j)
    saveFavorites()
    return true
  }

  /// 最多 8 行，整张重写（一个事务）
  private func saveFavorites() {
    catchingErrors {
      try db.transaction {
        try db.execute("DELETE FROM launcher_favorites")
        for (position, favorite) in favorites.enumerated() {
          try db.execute(
            "INSERT INTO launcher_favorites(kind, target, title, position) VALUES (?, ?, ?, ?)",
            [favorite.kind.rawValue, favorite.target, favorite.title, position])
        }
      }
    }
  }

  private func prune(now: Date) {
    for (isGlobal, limit, timeConstant) in [
      (true, Self.globalLimit, Self.globalTimeConstant),
      (false, Self.queryLimit, Self.queryTimeConstant),
    ] {
      let group = entries.values.filter { $0.query.isEmpty == isGlobal }
      guard group.count > limit + 32 else { continue }  // 攒一些再删，不每次都排序
      let doomed = group.sorted {
        Self.decayed($0.score, from: $0.usedAt, to: now, timeConstant: timeConstant)
          < Self.decayed($1.score, from: $1.usedAt, to: now, timeConstant: timeConstant)
      }
      .prefix(group.count - limit)
      for entry in doomed {
        entries[Self.key(entry)] = nil
        catchingErrors {
          try db.execute(
            "DELETE FROM launcher_usage WHERE query = ? AND kind = ? AND target = ?",
            [entry.query, entry.kind.rawValue, entry.target])
        }
      }
    }
  }

  private func write(_ entry: Entry) {
    catchingErrors {
      try db.execute(
        """
        INSERT OR REPLACE INTO launcher_usage(query, kind, target, title, score, used_at, listed)
        VALUES (?, ?, ?, ?, ?, ?, ?)
        """,
        [
          entry.query, entry.kind.rawValue, entry.target, entry.title, entry.score,
          entry.usedAt.timeIntervalSinceReferenceDate, entry.listed,
        ])
    }
  }

  /// 写库失败只记日志：内存里的记录仍可用，下次启动以库为准
  private func catchingErrors(_ body: () throws -> Void) {
    do { try body() } catch { Log.launcher.error("启动器使用记录写库失败：\(Log.reason(error))") }
  }

  private static func key(_ entry: Entry) -> String { key(entry.query, entry.kind, entry.target) }
  private static func key(_ query: String, _ kind: LauncherItem.Kind, _ target: String) -> String {
    query + "\n" + kind.rawValue + "\n" + target
  }
}

// MARK: 同步（全局同步：启动器收藏，PLAN §10「全局同步」B9）

extension LauncherUsage: SyncSource {
  /// 同步文件里的一个收藏（编号 = 类型 + 目标的哈希：同一个 App / 网址每台都是同一个编号）；顺序单独一条（SyncRecords.orderID）
  private nonisolated struct Synced: Codable {
    var kind: String
    var target: String
    var title: String
  }

  private static func syncID(kind: String, target: String) -> String {
    SyncRecords.hash(kind + "\u{0}" + target)
  }

  private static func syncID(_ favorite: Favorite) -> String {
    syncID(kind: favorite.kind.rawValue, target: favorite.target)
  }

  var syncKind: SyncRecords.Kind { .launcher }
  /// 编号由内容推出来，同一个收藏各台的编号本来就一样，不用另外去重
  var syncJoin: SyncRecords.Join { .union { _ in nil } }
  var syncBusy: Bool { false }

  func syncValues() -> [String: String] {
    var values: [String: String] = [
      SyncRecords.orderID: SyncRecords.orderValue(favorites.map(Self.syncID))
    ]
    for favorite in favorites {
      let synced = Synced(
        kind: favorite.kind.rawValue, target: favorite.target, title: favorite.title)
      if let data = try? SyncRecords.encoder.encode(synced) {
        values[Self.syncID(favorite)] = String(decoding: data, as: UTF8.self)
      }
    }
    return values
  }

  func syncLedger(library: String) throws -> SyncRecords.Ledger? {
    try SyncLedger.load(.launcher, library: library, in: db)
  }

  /// 落合并结果：按顺序那条排；不卡 8 个（两台同时各加一个都留着）；库和账本一个事务；有一条解不出来（或者是更新版本写的、
  /// 编号和内容对不上）整个不落
  func applySync(_ changes: [String: String?], ledger: SyncRecords.Ledger, library: String)
    -> SyncApplied
  {
    var list = Dictionary(
      favorites.map { (Self.syncID($0), $0) }, uniquingKeysWith: { first, _ in first })
    var order = favorites.map(Self.syncID)
    for (id, value) in changes {
      if id == SyncRecords.orderID {
        guard let value else { continue }
        guard let ids = SyncRecords.decodeExact([String].self, from: value) else { return .newer }
        order = ids
        continue
      }
      guard let value else {
        list[id] = nil
        continue
      }
      guard let synced = SyncRecords.decodeExact(Synced.self, from: value),
        let kind = LauncherItem.Kind(rawValue: synced.kind),
        Self.syncID(kind: synced.kind, target: synced.target) == id
      else { return .newer }
      list[id] = Favorite(kind: kind, target: synced.target, title: synced.title)
    }
    let ordered = SyncRecords.arranged(list.keys, by: order).compactMap { list[$0] }
    do {
      try db.transaction {
        try db.execute("DELETE FROM launcher_favorites")
        for (position, favorite) in ordered.enumerated() {
          try db.execute(
            "INSERT INTO launcher_favorites(kind, target, title, position) VALUES (?, ?, ?, ?)",
            [favorite.kind.rawValue, favorite.target, favorite.title, position])
        }
        try SyncLedger.save(ledger, kind: .launcher, library: library, in: db)
      }
    } catch {
      Log.launcher.error("启动器收藏同步写库失败：\(Log.reason(error))")
      return .failed
    }
    favorites = ordered
    return .saved
  }
}
