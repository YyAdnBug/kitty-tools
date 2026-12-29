// 翻译历史（translations 表，与剪贴板共用一个库）：一次翻译记一条（按列表顺序第一个翻成功的服务的结果），
// 同原文 + 同目标语言只留最新一条（收藏状态保留）；超出条数上限时从最旧的非收藏开始删。
// 收藏就是生词本（Bob 也是收藏夹代替）：历史的「收藏」范围，导出 CSV / Anki 能导入的 TSV（设置 › 翻译）。
// 删除不确认，⌘Z 用 restore 原样插回（HistoryList 记着删掉的条目）。

import Foundation
import OSLog
import Observation

@Observable final class HistoryStore {
  struct Entry: Identifiable, Hashable {
    let id: UUID
    var source: String
    var target: Lang
    var result: String
    var service: String
    var createdAt: Date
    var favorite: Bool
  }

  /// 每次改动 +1：视图读它来刷新查询结果
  private(set) var revision = 0
  /// 清空过几次：历史列表的 ⌘Z 只插回同一次清空之后删掉的（清空像剪贴板的「立即清空」一样不能撤）
  @ObservationIgnored private(set) var clears = 0
  @ObservationIgnored private let db: Database
  /// 读「记录翻译历史」开没开（同步来的取消收藏照本机的规矩：关着历史时整条删）；单测换成临时偏好域
  @ObservationIgnored var defaults: UserDefaults = .standard

  init(db: Database) throws {
    self.db = db
    try db.execute(
      """
      CREATE TABLE IF NOT EXISTS translations(
        id TEXT PRIMARY KEY, source TEXT NOT NULL, target TEXT NOT NULL, result TEXT NOT NULL,
        service TEXT NOT NULL DEFAULT '', created_at REAL NOT NULL,
        favorite INTEGER NOT NULL DEFAULT 0, UNIQUE(source, target))
      """)
    try db.execute(
      "CREATE INDEX IF NOT EXISTS translations_created_at ON translations(created_at DESC)")
    try SyncLedger.prepare(db)
  }

  /// 存进库里的原文：去首尾空白、最多 1 万字（add、收藏按同一个规则找同一条）
  private static func stored(_ source: String) -> String {
    String(source.trimmingCharacters(in: .whitespacesAndNewlines).prefix(10_000))
  }

  /// 记一条；同样的原文 + 目标语言换成最新的译文（收藏标记保留）。
  /// continues（增量翻译）：这次会话之前写的那一条——原文又接长了，把它换成整篇，编号和收藏都不变（生词本按编号同步）；它已经被删了、
  /// 目标语言换了、原文不是从它接长的（中间改过）、整篇和已有的另一条撞上，就照常另记。
  /// 返回这次会话自己的那一条的编号；会话之前就有的（只更新了译文）返回 nil，之后不许换掉它
  @discardableResult
  func add(
    source: String, target: Lang, result: String, service: String, limit: Int,
    continues entry: UUID? = nil
  ) -> UUID? {
    let source = Self.stored(source)
    guard !source.isEmpty, !result.isEmpty else { return entry }
    let now = Date.now.timeIntervalSinceReferenceDate
    var own: UUID?
    write {
      try db.transaction {
        let existing = try db.query(
          "SELECT id FROM translations WHERE source = ? AND target = ?", [source, target.rawValue]
        ) { $0.text(0) }.first.flatMap { $0 }
        let previous = try entry.flatMap { entry in
          try db.query(
            "SELECT source FROM translations WHERE id = ? AND target = ?",
            [entry.uuidString, target.rawValue]
          ) { $0.text(0) }.first.flatMap { $0 }
        }
        if let entry, let previous, source.hasPrefix(previous),
          existing == nil || existing == entry.uuidString
        {
          try db.execute(
            "UPDATE translations SET source = ?, result = ?, service = ?, created_at = ? WHERE id = ?",
            [source, result, service, now, entry.uuidString])
          own = entry
        } else {
          let id = UUID()
          try db.execute(
            """
            INSERT INTO translations(id, source, target, result, service, created_at)
            VALUES (?, ?, ?, ?, ?, ?)
            ON CONFLICT(source, target) DO UPDATE SET
              result = excluded.result, service = excluded.service, created_at = excluded.created_at
            """,
            [id.uuidString, source, target.rawValue, result, service, now])
          own = existing == nil ? id : nil
        }
        if limit > 0 {
          try db.execute(
            """
            DELETE FROM translations WHERE favorite = 0 AND id NOT IN (
              SELECT id FROM translations WHERE favorite = 0 ORDER BY created_at DESC LIMIT ?)
            """, [limit])
        }
      }
    }
    return own
  }

  /// 原文或译文包含关键词（不区分大小写），新→旧，最多 limit 条（0 = 不限，导出用）；favoritesOnly 只看收藏
  func search(_ query: String, favoritesOnly: Bool = false, limit: Int = 200) -> [Entry] {
    let trimmed = query.trimmingCharacters(in: .whitespaces)
    let pattern =
      "%"
      + trimmed.replacing("\\", with: "\\\\").replacing("%", with: "\\%").replacing(
        "_", with: "\\_")
      + "%"
    var conditions: [String] = []
    if !trimmed.isEmpty {
      conditions.append("(source LIKE ?1 ESCAPE '\\' OR result LIKE ?1 ESCAPE '\\')")
    }
    if favoritesOnly { conditions.append("favorite = 1") }
    var sql = "SELECT id, source, target, result, service, created_at, favorite FROM translations "
    if !conditions.isEmpty { sql += "WHERE " + conditions.joined(separator: " AND ") + " " }
    sql += "ORDER BY created_at DESC"
    if limit > 0 { sql += " LIMIT \(limit)" }
    let rows = try? db.query(sql, trimmed.isEmpty ? [] : [pattern]) { row -> Entry? in
      guard let id = row.text(0).flatMap(UUID.init(uuidString:)), let source = row.text(1),
        let target = row.text(2).flatMap(Lang.init(rawValue:)), let result = row.text(3),
        let created = row.double(5)
      else { return nil }
      return Entry(
        id: id, source: source, target: target, result: result, service: row.text(4) ?? "",
        createdAt: Date(timeIntervalSinceReferenceDate: created), favorite: row.int(6) == 1)
    }
    return (rows ?? []).compactMap { $0 }
  }

  var counts: (total: Int, favorites: Int) {
    let row = try? db.query("SELECT count(*), coalesce(sum(favorite), 0) FROM translations") {
      (Int($0.int(0) ?? 0), Int($0.int(1) ?? 0))
    }
    return row?.first ?? (0, 0)
  }

  func setFavorite(_ id: UUID, _ favorite: Bool) {
    write {
      try db.execute(
        "UPDATE translations SET favorite = ? WHERE id = ?", [favorite, id.uuidString])
    }
  }

  /// 这次翻译（原文 + 实际目标语言）收藏了没有：浮窗的星标、⌘D
  func isFavorite(source: String, target: Lang) -> Bool {
    let rows = try? db.query(
      "SELECT favorite FROM translations WHERE source = ? AND target = ?",
      [Self.stored(source), target.rawValue]
    ) { $0.int(0) == 1 }
    return rows?.first ?? false
  }

  /// 这一条收藏了没有（增量翻译：这次会话自己写的那一条）
  func isFavorite(_ id: UUID) -> Bool {
    let rows = try? db.query(
      "SELECT favorite FROM translations WHERE id = ?", [id.uuidString]
    ) { $0.int(0) == 1 }
    return rows?.first ?? false
  }

  /// 浮窗里收藏 / 取消：没有这条（关了历史、还没写进去）就连译文一起记一条，返回新记的那条的编号
  @discardableResult
  func setFavorite(
    source: String, target: Lang, result: String, service: String, _ favorite: Bool
  ) -> UUID? {
    let source = Self.stored(source)
    guard !source.isEmpty, !result.isEmpty else { return nil }
    let id = UUID()
    var isNew = false
    write {
      try db.execute(
        """
        INSERT INTO translations(id, source, target, result, service, created_at, favorite)
        VALUES (?, ?, ?, ?, ?, ?, ?)
        ON CONFLICT(source, target) DO UPDATE SET favorite = excluded.favorite
        """,
        [
          id.uuidString, source, target.rawValue, result, service,
          Date.now.timeIntervalSinceReferenceDate, favorite,
        ])
      isNew =
        try db.query("SELECT 1 FROM translations WHERE id = ?", [id.uuidString]) { _ in true }
        .first ?? false
    }
    return isNew ? id : nil
  }

  /// 导入生词本（设置的导出 / 导入，SettingsArchive）：没有这条（同原文 + 同目标语言）就按原来的时间记一条收藏
  /// （不晚于 now）；已有的只标成收藏，译文和时间不动。目标语言不认识的跳过。返回新增了几条
  @discardableResult
  func adoptFavorites(_ words: [SettingsArchive.Word], now: Date = .now) -> Int {
    let before = counts.total
    write {
      try db.transaction {
        for word in words {
          let source = Self.stored(word.source)
          guard !source.isEmpty, !word.result.isEmpty, let target = Lang(rawValue: word.target)
          else { continue }
          try db.execute(
            """
            INSERT INTO translations(id, source, target, result, service, created_at, favorite)
            VALUES (?, ?, ?, ?, ?, ?, 1)
            ON CONFLICT(source, target) DO UPDATE SET favorite = 1
            """,
            [
              UUID().uuidString, source, target.rawValue, word.result, word.service,
              min(word.createdAt, now).timeIntervalSinceReferenceDate,
            ])
        }
      }
    }
    return counts.total - before
  }

  /// 按「原文 + 目标语言」删一条（关着历史时取消收藏）
  func remove(source: String, target: Lang) {
    write {
      try db.execute(
        "DELETE FROM translations WHERE source = ? AND target = ?",
        [Self.stored(source), target.rawValue])
    }
  }

  func delete(_ id: UUID) {
    write { try db.execute("DELETE FROM translations WHERE id = ?", [id.uuidString]) }
  }

  /// ⌘Z 撤销删除：按原样插回（同一个 id、时间、收藏）。这期间又翻译过同一句（已有同原文 + 同目标的记录）就不插
  func restore(_ entry: Entry) {
    write {
      try db.execute(
        """
        INSERT OR IGNORE INTO translations(id, source, target, result, service, created_at, favorite)
        VALUES (?, ?, ?, ?, ?, ?, ?)
        """,
        [
          entry.id.uuidString, entry.source, entry.target.rawValue, entry.result, entry.service,
          entry.createdAt.timeIntervalSinceReferenceDate, entry.favorite,
        ])
    }
  }

  /// 清空非收藏的历史
  func clearNonFavorites() {
    clears += 1
    write { try db.execute(Self.dropNonFavorites) }
  }
  /// 留下的只有收藏（生词本）；每日备份里也只留它们，用的是同一句（Backup.dropped）
  nonisolated static let dropNonFavorites = "DELETE FROM translations WHERE favorite = 0"

  // MARK: 导出（纯函数，配单测）

  /// CSV（Excel / Numbers 打开）：RFC 4180，带表头；时间写本地时间。字段含逗号、引号、换行时加引号、
  /// 引号双写；以 = + - @ 开头的前面加 '，免得 Excel 当成公式（「-ing」会变成 #NAME?、「+1」变成 1）
  static func csv(_ entries: [Entry], timeZone: TimeZone = .current) -> String {
    let time = Date.VerbatimFormatStyle(
      format:
        "\(year: .defaultDigits)-\(month: .twoDigits)-\(day: .twoDigits) \(hour: .twoDigits(clock: .twentyFourHour, hourCycle: .zeroBased)):\(minute: .twoDigits):\(second: .twoDigits)",
      timeZone: timeZone, calendar: Calendar(identifier: .gregorian))
    // 表头、语言名、服务名、「是」跟导出那一刻的界面语言（只写出去、不读回来）；时间是固定格式
    let header = [
      String(localized: "translate.csv.source", defaultValue: "原文"),
      String(localized: "translate.csv.result", defaultValue: "译文"),
      String(localized: "translate.csv.target", defaultValue: "目标语言"),
      String(localized: "translate.csv.service", defaultValue: "服务"),
      String(localized: "translate.csv.time", defaultValue: "时间"),
      String(localized: "translate.csv.favorite", defaultValue: "收藏"),
    ]
    let favorite = String(localized: "translate.csv.yes", defaultValue: "是")
    let rows: [[String]] = entries.map { entry in
      [
        entry.source, entry.result, entry.target.title,
        TranslateService.displayName(stored: entry.service),
        entry.createdAt.formatted(time), entry.favorite ? favorite : "",
      ]
    }
    let lines: [String] = ([header] + rows).map { row in
      row.map(csvField).joined(separator: ",")
    }
    return lines.joined(separator: "\r\n") + "\r\n"
  }

  private static func csvField(_ field: String) -> String {
    var field = field
    if let first = field.unicodeScalars.first, "=+-@".unicodeScalars.contains(first) {
      field = "'" + field
    }
    // 按 Unicode 标量查：Swift 把 \r\n 当成一个字符，按字符查不出来
    guard field.unicodeScalars.contains(where: { ",\"\n\r".unicodeScalars.contains($0) }) else {
      return field
    }
    return "\"" + field.replacing("\"", with: "\"\"") + "\""
  }

  /// TSV（Anki 导入：正面原文、背面译文）。带 #separator / #html 头，按 Anki 的解析规则转义：
  /// 字段按 HTML 写（& < > 转实体、各种换行写成 <br>、Tab 换空格）；以 " 或 # 开头、含 " 的字段加引号、引号双写
  /// （Anki 把 # 开头的行当注释丢掉，不成对的引号会把后面几条吞成一张卡）
  static func tsv(_ entries: [Entry]) -> String {
    let rows = entries.map { entry in
      [entry.source, entry.result].map(ankiField).joined(separator: "\t")
    }
    return (["#separator:tab", "#html:true"] + rows).joined(separator: "\n") + "\n"
  }

  private static func ankiField(_ text: String) -> String {
    var html = text.replacing("&", with: "&amp;").replacing("<", with: "&lt;").replacing(
      ">", with: "&gt;")
    html = html.replacing("\t", with: " ")
    html = html.replacing(/\r\n|\r|\n|\u{2028}|\u{2029}/, with: "<br>")
    guard html.hasPrefix("\"") || html.hasPrefix("#") || html.contains("\"") else { return html }
    return "\"" + html.replacing("\"", with: "\"\"") + "\""
  }

  private func write(_ body: () throws -> Void) {
    do {
      try body()
      revision += 1
    } catch {
      Log.translate.error("翻译历史写库失败：\(Log.reason(error))")
    }
  }
}

// MARK: 同步（全局同步：生词本，PLAN §10「全局同步」B6）

extension HistoryStore: SyncSource {
  /// 同步文件里的一个生词（收藏的那条翻译；编号 = 这条的编号）
  private nonisolated struct SyncedWord: Codable {
    var source: String
    var target: String
    var result: String
    var service: String
    /// 时间（毫秒）
    var created: Int64
  }

  var syncKind: SyncRecords.Kind { .vocabulary }

  /// 第一次合：同原文 + 同目标语言的只留文件夹里那条
  var syncJoin: SyncRecords.Join {
    .union { value in
      (try? JSONDecoder().decode(SyncedWord.self, from: Data(value.utf8))).map {
        $0.source + "\u{0}" + $0.target
      }
    }
  }

  var syncBusy: Bool { false }

  func syncValues() -> [String: String] {
    let rows =
      (try? db.query(
        "SELECT id, source, target, result, service, created_at FROM translations WHERE favorite = 1"
      ) { row -> (String, SyncedWord)? in
        guard let id = row.text(0), let source = row.text(1), let target = row.text(2),
          let result = row.text(3), let created = row.double(5)
        else { return nil }
        let milliseconds = Int64(
          (Date(timeIntervalSinceReferenceDate: created).timeIntervalSince1970 * 1000).rounded())
        return (
          id,
          SyncedWord(
            source: source, target: target, result: result, service: row.text(4) ?? "",
            created: milliseconds)
        )
      }) ?? []
    var values: [String: String] = [:]
    // 带 NUL 的不同步（库里存的是截断的，重启后和账本对不上）
    for case (let id, let word)? in rows where !(word.source + word.result).contains("\0") {
      if let data = try? SyncRecords.encoder.encode(word) {
        values[id] = String(decoding: data, as: UTF8.self)
      }
    }
    return values
  }

  func syncLedger(library: String) throws -> SyncRecords.Ledger? {
    try SyncLedger.load(.vocabulary, library: library, in: db)
  }

  /// 落合并结果（库和账本一个事务；有一条解不出来就整个不落，这一类停下说先更新（.newer））：别处不再收藏的，本机取消收藏（还在历史里；关着历史时整条删）；
  /// 新来的 / 改了的记成收藏，同原文 + 同目标语言的普通记录让位（一句话只留一条）。和本机另一条**收藏的**撞上：**编号小的
  /// 留下**（几台挑的一样）——本机那条小就不落来的这条（它的编号本机删掉，下一轮这个删除传出去），来的小就换掉本机那条
  func applySync(_ changes: [String: String?], ledger: SyncRecords.Ledger, library: String)
    -> SyncApplied
  {
    var words: [(String, SyncedWord?)] = []
    for (id, value) in changes {
      guard let value else {
        words.append((id, nil))
        continue
      }
      guard let word = SyncRecords.decodeExact(SyncedWord.self, from: value) else {
        return .newer
      }
      words.append((id, word))
    }
    // 先取消收藏的、再新来的；同一类里按编号（几台的先后一样）
    words.sort { ($0.1 == nil ? 0 : 1, $0.0) < ($1.1 == nil ? 0 : 1, $1.0) }
    // 关着历史时取消收藏 = 整条删（同 TranslateCoordinator.toggleFavorite：留着就成了「关了历史却有历史」）
    let unfavorite =
      defaults.bool(forKey: Prefs.translateHistoryEnabled)
      ? "UPDATE translations SET favorite = 0 WHERE id = ?"
      : "DELETE FROM translations WHERE id = ?"
    do {
      try db.transaction {
        for (id, word) in words {
          guard let word else {
            try db.execute(unfavorite, [id])
            continue
          }
          let kept = try db.query(
            """
            SELECT id FROM translations WHERE source = ? AND target = ? AND id <> ? AND favorite = 1
            """, [word.source, word.target, id]
          ) { $0.text(0) }.compactMap { $0 }.filter { $0 < id }
          if !kept.isEmpty {
            try db.execute("DELETE FROM translations WHERE id = ?", [id])
            continue
          }
          let created =
            Date(timeIntervalSince1970: Double(word.created) / 1000).timeIntervalSinceReferenceDate
          try db.execute(
            "DELETE FROM translations WHERE source = ? AND target = ? AND id <> ?",
            [word.source, word.target, id])
          try db.execute(
            """
            INSERT INTO translations(id, source, target, result, service, created_at, favorite)
            VALUES (?, ?, ?, ?, ?, ?, 1)
            ON CONFLICT(id) DO UPDATE SET source = excluded.source, target = excluded.target,
              result = excluded.result, service = excluded.service, created_at = excluded.created_at,
              favorite = 1
            """, [id, word.source, word.target, word.result, word.service, created])
        }
        try SyncLedger.save(ledger, kind: .vocabulary, library: library, in: db)
      }
    } catch {
      Log.translate.error("生词本同步写库失败：\(Log.reason(error))")
      return .failed
    }
    revision += 1
    return .saved
  }
}
