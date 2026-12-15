// 剪贴板历史：内存列表（按复制时间新→旧）+ clips 表持久化。所有改动都走这里：先改数组，再写库。
// 同内容再次复制 = 把原条目挪到最前（保留 id、收藏、备注、收藏夹、OCR），不另起一条；删掉还没提交的也拿回来。
// 收藏夹（体检 A1）：收藏 = 默认收藏夹，clip_groups 是命名收藏夹（按 position 排，可拖动），归进收藏夹就是收藏。
// ⌘Z 撤销栈（体检 A2）：删除、删收藏夹、取消收藏后超期的条目一批一批压栈，面板收起、固定着闲够 2 分钟或退出 App 时才提交。
// 导入片段和文字收藏（设置 › 通用「导入」，adopt）：同样正文的不另起一条，只补标记；不能撤销。

import AppKit
import OSLog
import Observation

@Observable final class ClipboardStore {
  /// 普通历史的保留天数 / 图片占用上限；nil 或 0 表示不限（条数上限已去掉，体检 A4）
  struct Limits {
    var maxAge: TimeInterval?
    var imageBytes = 0

    init(maxAge: TimeInterval? = nil, imageBytes: Int = 0) {
      self.maxAge = maxAge
      self.imageBytes = imageBytes
    }

    /// 按设置里的两项（保留天数、图片占用 MB；0 = 永久 / 不限）
    init(days: Int, imageMB: Int) {
      self.init(
        maxAge: days > 0 ? TimeInterval(days) * 86_400 : nil, imageBytes: imageMB * 1_048_576)
    }

    /// 设置里的「保留普通历史」天数，0 = 永久
    static var days: Int { UserDefaults.standard.integer(forKey: Prefs.clipboardRetentionDays) }

    static var current: Limits {
      Limits(
        days: days, imageMB: UserDefaults.standard.integer(forKey: Prefs.clipboardImageBudgetMB))
    }
  }

  /// ⌘Z 撤销栈的一批（体检 A2）
  enum Undo {
    /// 删掉的条目：已从列表拿掉，commitDeletion 时才删库删图片
    case deleted([ClipItem])
    /// 删掉的收藏夹（已删库）、它原来的位置和里面的条目（条目还是收藏，只解除了归属）
    case group(ClipGroup, index: Int, members: [UUID])
    /// 取消收藏 / 移出片段后已经超过保留天数的条目（改动前的样子）：提交前不被清理，撤销时改回来
    case unretained([ClipItem])
  }

  private(set) var items: [ClipItem] = []
  /// 命名收藏夹，按 position（拖动排的顺序）
  private(set) var groups: [ClipGroup] = []
  /// 撤销栈：面板收起前（固定着时闲 2 分钟前）⌘Z 一批一批连着撤；面板收起、固定着闲够 2 分钟、退出 App 时
  /// commitDeletion 清空
  private(set) var undoStack: [Undo] = []
  var canUndo: Bool { !undoStack.isEmpty }
  @ObservationIgnored let images: ImageStore
  @ObservationIgnored private let db: Database
  /// 后台识字的子进程正在跑（截图历史补字看它，先让一轮：两边别同时各起一个，第七轮体检 N2 评审）
  @ObservationIgnored private(set) var isRecognizing = false
  /// 可能有置顶的条目（issue #88）：面板的 visibleItems 只在它为 true 时多扫一遍、把置顶的挪到最前，没人用置顶时不多花。
  /// 读库、同步落下时按实际算，别处只会由 false 变 true（删掉最后一条置顶后仍是 true，只是多扫一遍）
  @ObservationIgnored private(set) var mayHaveTopped = false
  /// 本次运行里识别失败的图片不再重试，下次启动再试
  @ObservationIgnored private var ocrFailed: Set<UUID> = []
  /// 搜索用的折叠文本缓存。改动条目内容（正文、备注、图片文字、来源）的地方都要清掉对应的键
  @ObservationIgnored private var searchKeys: [UUID: Search.Key] = [:]
  /// syncValues 的缓存：编号 → 上次交出去的那条和编出来的文本（同步每 20 秒问一次，几千条收藏每条都编一遍 JSON 要几十毫秒；
  /// 只给变了的重编，每次整个换成这次的）
  @ObservationIgnored private var syncEncoded: [String: (clip: SyncedClip, text: String?)] = [:]

  /// keyword（片段展开，2026-11-22）、top_at（置顶，issue #88）排在最后：旧版本的读写都写明列名、碰不到它们，打开新库照常能用
  private static let columns = """
    id, kind, text, file_paths, image_width, image_height, image_bytes, image_sha256, ocr_text,
    rich_type, source_name, source_bundle_id, copied_at, favorite, snippet, note, group_id, keyword,
    top_at
    """

  init(db: Database, images: ImageStore) throws {
    self.db = db
    self.images = images
    try db.execute(
      """
      CREATE TABLE IF NOT EXISTS clips(
        id TEXT PRIMARY KEY, kind TEXT NOT NULL, text TEXT, file_paths TEXT,
        image_width INTEGER, image_height INTEGER, image_bytes INTEGER, image_sha256 TEXT,
        ocr_text TEXT, rich_type TEXT, rich_data BLOB, source_name TEXT, source_bundle_id TEXT,
        copied_at REAL NOT NULL, -- Date.timeIntervalSinceReferenceDate，读写无精度损失
        favorite INTEGER NOT NULL DEFAULT 0,
        snippet INTEGER NOT NULL DEFAULT 0, note TEXT, group_id TEXT, keyword TEXT, top_at REAL)
      """)
    try db.execute("CREATE INDEX IF NOT EXISTS clips_copied_at ON clips(copied_at DESC)")
    try db.execute(
      """
      CREATE TABLE IF NOT EXISTS clip_groups(id TEXT PRIMARY KEY, name TEXT NOT NULL,
        created_at REAL NOT NULL, position INTEGER NOT NULL DEFAULT 0)
      """)
    try Self.migrate(db)
    try SyncLedger.prepare(db)
    try reload()
  }

  /// 旧库升级（幂等，每次启动都跑）：clip_groups 补 position 列（按创建时间排好）；
  /// 分组并进收藏（体检 A1）：已归组的条目都是收藏；clips 补 keyword 列（片段展开，2026-11-22；不升 user_version，
  /// 旧版本打开照常读写，它的 UPDATE、同步的 ON CONFLICT 都只动写明的列，关键词留着）
  static func migrate(_ db: Database) throws {
    let clipColumns = try db.query("PRAGMA table_info(clips)") { $0.text(1) }
    if !clipColumns.contains("keyword") {
      try db.execute("ALTER TABLE clips ADD COLUMN keyword TEXT")
    }
    // 置顶（issue #88）：同 keyword 不升 user_version
    if !clipColumns.contains("top_at") {
      try db.execute("ALTER TABLE clips ADD COLUMN top_at REAL")
    }
    // 置顶的一定是收藏：退回旧版本时取消过收藏的，回来不留半截置顶
    try db.execute("UPDATE clips SET top_at = NULL WHERE favorite = 0 AND top_at IS NOT NULL")
    let columns = try db.query("PRAGMA table_info(clip_groups)") { $0.text(1) }
    if !columns.contains("position") {
      try db.transaction {
        try db.execute("ALTER TABLE clip_groups ADD COLUMN position INTEGER NOT NULL DEFAULT 0")
        try db.execute(
          """
          UPDATE clip_groups SET position =
            (SELECT COUNT(*) FROM clip_groups AS g WHERE g.created_at < clip_groups.created_at)
          """)
      }
    }
    try db.execute("UPDATE clips SET favorite = 1 WHERE group_id IS NOT NULL AND favorite = 0")
  }

  /// 从库里读收藏夹和条目（启动时）
  func reload() throws {
    searchKeys = [:]
    groups = try db.query(
      "SELECT id, name, created_at FROM clip_groups ORDER BY position, created_at"
    ) {
      row in
      guard let id = row.text(0).flatMap(UUID.init(uuidString:)), let name = row.text(1),
        let created = row.double(2)
      else { return nil }
      return ClipGroup(id: id, name: name, createdAt: Date(timeIntervalSinceReferenceDate: created))
    }.compactMap { $0 }
    items = try db.query("SELECT \(Self.columns) FROM clips ORDER BY copied_at DESC, rowid DESC") {
      row in
      Self.decode(row)
    }.compactMap { $0 }
    mayHaveTopped = items.contains(where: \.isTopped)
  }

  /// 新采集到的内容入库（rich 是带格式文本的原始数据）。之后执行各项上限。
  /// 同内容的条目（列表里的，或删了还没提交的）挪到最前，不另起一条
  func record(_ new: ClipItem, rich: Data? = nil) {
    let index = items.firstIndex { $0.hasSameContent(as: new) }
    Log.clipboard.info(
      "记下：\(new.kind)\(new.richType.map { "（\($0.rawValue)）" } ?? "") · 来自 \(new.sourceBundleID ?? "-") · \(index == nil ? "新的一条" : "已有，挪到最前") · 共 \(items.count + (index == nil ? 1 : 0)) 条"
    )
    if var existing = index.map({ items.remove(at: $0) }) ?? reclaim(sameContentAs: new) {
      searchKeys[existing.id] = nil
      if existing.kind == .image, existing.id != new.id { images.delete(new.id) }
      existing.copiedAt = new.copiedAt
      existing.sourceName = new.sourceName
      existing.sourceBundleID = new.sourceBundleID
      // 带格式与否以最近一次复制为准
      existing.richType = new.richType
      insertByTime(existing)
      write {
        try db.execute(
          """
          UPDATE clips SET copied_at = ?, source_name = ?, source_bundle_id = ?, rich_type = ?,
            rich_data = ? WHERE id = ?
          """,
          [
            existing.copiedAt.timeIntervalSinceReferenceDate, existing.sourceName,
            existing.sourceBundleID,
            existing.richType?.rawValue, rich, existing.id.uuidString,
          ])
      }
    } else {
      insertByTime(new)
      write {
        let values = Self.encode(new) + [rich]
        let placeholders = Array(repeating: "?", count: values.count).joined(separator: ", ")
        try db.execute(
          "INSERT INTO clips(\(Self.columns), rich_data) VALUES (\(placeholders))", values)
      }
    }
    enforceLimits()
    if new.kind == .image { recognizePendingImages() }
  }

  /// 刚复制的按复制时间插到该在的位置（一般就是最前）：图片要先存好 PNG 才记，比它晚复制的文字可能已经先记了，插在最前
  /// 会压过那条文字、重启后又反过来（第四轮体检 E24①）。同一刻的排在已有的前面，和库里 copied_at DESC, rowid DESC 一致。
  /// 时钟往回调过时，比现在还晚的条目不算更新的：新记的至少排在它们前面（同 bump 插在最前）
  private func insertByTime(_ item: ClipItem, now: Date = .now) {
    items.insert(
      item,
      at: items.firstIndex { $0.copiedAt > now || $0.copiedAt <= item.copiedAt } ?? items.endIndex)
  }

  /// 本 App 自己写进剪贴板的一段文字（取色、截图翻译、识字、复制图中文字：Paster.write 让 watcher 跳过了）记进历史：
  /// 照样过「屏蔽敏感文本」；已有同样正文的条目只挪到最前（保留它的格式、来源），没有才新记一条
  func recordOwnText(_ text: String) {
    guard
      !(UserDefaults.standard.bool(forKey: Prefs.clipboardBlockSensitive)
        && ClipboardFilter.looksSensitive(text))
    else { return }
    if let existing = items.first(where: { $0.kind == .text && $0.text == text }) {
      bump(existing.id)
    } else {
      var item = ClipItem(kind: .text)
      item.text = text
      record(item)
    }
  }

  /// 本 App 自己写进剪贴板的文件（录屏卡点「拷贝」，C8-a）记进历史：没有来源；同样的文件已有就只挪到最前（record 按路径去重）
  func recordFiles(_ urls: [URL]) {
    var item = ClipItem(kind: .file)
    item.filePaths = urls.map(\.path)
    record(item)
  }

  /// 剪贴板这个功能开没开（2026-12-05 片段成了单独的功能）：关着时 historyText 一律没有——历史不再记新的，取到的会是关之前的
  /// 旧东西（同那类工具：往前数要开着剪贴板历史）。单测换成固定的
  @ObservationIgnored var historyOn: () -> Bool = { Feature.clipboard.isOn }

  /// 片段 {clipboard:N}：历史第 N 条文本（按全部历史、不看筛选，跳过图片、文件和片段：片段是模板不是复制来的字，刚粘过的
  /// 片段排在最前，不跳过的话 {clipboard:1} 会取到它自己）。剪贴板面板的粘贴、片段展开都用它；剪贴板关着时没有（展开成空）
  func historyText(_ n: Int) -> String? {
    guard n > 0, historyOn() else { return nil }
    return items.lazy.filter { $0.kind == .text && !$0.isSnippet }.dropFirst(n - 1).first?.text
  }

  /// 粘贴过的条目挪到最前
  func bump(_ id: UUID) {
    guard let index = items.firstIndex(where: { $0.id == id }) else { return }
    var item = items.remove(at: index)
    item.copiedAt = .now
    items.insert(item, at: 0)
    write {
      try db.execute(
        "UPDATE clips SET copied_at = ? WHERE id = ?",
        [item.copiedAt.timeIntervalSinceReferenceDate, id.uuidString])
    }
  }

  func delete(_ ids: Set<UUID>) {
    guard !ids.isEmpty else { return }
    purge(items.filter { ids.contains($0.id) })
    items.removeAll { ids.contains($0.id) }
  }

  /// 可撤销的删除：先从列表拿掉、压进撤销栈（不提交上一批），commitDeletion 时才真正删库删图片
  func deleteWithUndo(_ ids: Set<UUID>) {
    let batch = items.filter { ids.contains($0.id) }
    guard !batch.isEmpty else { return }
    undoStack.append(.deleted(batch))
    items.removeAll { ids.contains($0.id) }
  }

  /// ⌘Z：撤最近一批（删掉的按复制时间插回原位、删掉的收藏夹连归属一起回来、取消收藏的改回去），返回撤的是哪一批
  @discardableResult
  func undo() -> Undo? {
    guard let last = undoStack.popLast() else { return nil }
    switch last {
    case .deleted(let batch):
      for item in batch {
        items.insert(item, at: items.firstIndex { $0.copiedAt < item.copiedAt } ?? items.endIndex)
      }
    case .group(let group, let index, let members):
      // 删掉之后又建了（或改名成）同名的：条目并进那个，不出现两个同名收藏夹（第四轮体检 E24②）
      if let same = groups.first(where: { $0.name == group.name }) {
        assign(Set(members), to: same.id)
        break
      }
      groups.insert(group, at: min(index, groups.count))
      write {
        try db.execute(
          "INSERT INTO clip_groups(id, name, created_at) VALUES (?, ?, ?)",
          [group.id.uuidString, group.name, group.createdAt.timeIntervalSinceReferenceDate])
      }
      savePositions()
      assign(Set(members), to: group.id)
    case .unretained(let before):
      let groupIDs = Set(groups.map(\.id))
      // 一个事务改回去（第五轮体检 P4：全选 500 条取消收藏再 ⌘Z，原来是 500 次落盘）
      let old = Dictionary(before.map { ($0.id, $0) }) { first, _ in first }
      update(Set(old.keys)) { item in
        guard let was = old[item.id] else { return }
        item.favorite = was.favorite
        item.toppedAt = was.toppedAt
        item.isSnippet = was.isSnippet
        // 期间收藏夹被删掉（没撤销）就留在默认收藏
        item.groupID = was.groupID.flatMap { groupIDs.contains($0) ? $0 : nil }
      }
    }
    return last
  }

  /// 面板收起、退出 App 时：删掉的真正删库删文件，撤销栈清空（取消收藏后超期的条目下次清理时删）
  func commitDeletion() {
    for case .deleted(let batch) in undoStack { purge(batch) }
    undoStack = []
  }

  /// 删了还没提交的同内容条目：从撤销栈里拿回来（再复制一次等于自动撤销，不新建一条）
  private func reclaim(sameContentAs new: ClipItem) -> ClipItem? {
    for (index, entry) in undoStack.enumerated() {
      guard case .deleted(var batch) = entry,
        let hit = batch.firstIndex(where: { $0.hasSameContent(as: new) })
      else { continue }
      let item = batch.remove(at: hit)
      if batch.isEmpty { undoStack.remove(at: index) } else { undoStack[index] = .deleted(batch) }
      return item
    }
    return nil
  }

  /// 改条目的可编辑字段并落库（正文、收藏、备注、片段、收藏夹、关键词）。正文改了就丢掉格式
  /// 几条一起改时一个事务写下去（全选后批量收藏、移到收藏夹：逐条提交的话每条落一次盘，第四轮体检 F4①）
  func update(_ ids: Set<UUID>, _ change: (inout ClipItem) -> Void) {
    var changed: [ClipItem] = []
    for index in items.indices where ids.contains(items[index].id) {
      var item = items[index]
      change(&item)
      if item.text != items[index].text { item.richType = nil }
      // 不变式：置顶的一定是收藏（⌘D 取消收藏 = 同时取消置顶）
      if !item.favorite { item.toppedAt = nil }
      items[index] = item
      searchKeys[item.id] = nil
      changed.append(item)
      if item.isTopped { mayHaveTopped = true }
    }
    guard !changed.isEmpty else { return }
    write { try db.transaction { for item in changed { try saveEdits(item) } } }
  }

  /// 把一条的可编辑字段写进库（update、导入 adopt）。富文本没了就连数据一起清
  private func saveEdits(_ item: ClipItem) throws {
    try db.execute(
      """
      UPDATE clips SET text = ?, favorite = ?, note = ?, snippet = ?, group_id = ?, keyword = ?,
        top_at = ?, rich_type = ?, rich_data = CASE WHEN ? IS NULL THEN NULL ELSE rich_data END
        WHERE id = ?
      """,
      [
        item.text, item.favorite, item.note, item.isSnippet, item.groupID?.uuidString, item.keyword,
        item.toppedAt?.timeIntervalSinceReferenceDate, item.richType?.rawValue,
        item.richType?.rawValue, item.id.uuidString,
      ])
  }

  /// 置顶 / 取消置顶（issue #88）：全部已置顶 → 全部取消（仍是收藏、回到按时间的位置），否则全部置顶、顺手收藏。
  /// 一批置顶的同一个时刻（列表里同一刻的按复制时间排）。返回是不是置顶了
  @discardableResult
  func toggleTop(_ ids: Set<UUID>, now: Date = .now) -> Bool {
    let top = !items.filter { ids.contains($0.id) }.allSatisfy(\.isTopped)
    update(ids) { item in
      if top {
        item.favorite = true
        if item.toppedAt == nil { item.toppedAt = now }
      } else {
        item.toppedAt = nil
      }
    }
    return top
  }

  /// 全部已收藏 → 全部取消（同时移出收藏夹，备注不动），否则全部收藏。返回取消后超期的条数（见 changeRetention）
  @discardableResult
  func toggleFavorite(_ ids: Set<UUID>) -> Int {
    let favorite = !items.filter { ids.contains($0.id) }.allSatisfy(\.favorite)
    return changeRetention(ids) { item in
      item.favorite = favorite
      if !favorite { item.groupID = nil }
    }
  }

  /// 移出片段（体检 C1）：收藏、收藏夹、备注都不动。返回移出后超期的条数
  @discardableResult
  func removeFromSnippets(_ ids: Set<UUID>) -> Int {
    changeRetention(ids) { $0.isSnippet = false }
  }

  /// 改收藏 / 片段这类决定保留的字段。改完不再留下、又已超过保留天数的条目压进撤销栈：面板收起前（固定着时闲 2 分钟前）
  /// 不清理、⌘Z 能改回来。返回这样的条数（界面据此提示「超过 N 天，稍后会被清理」）
  @discardableResult
  func changeRetention(
    _ ids: Set<UUID>, limits: Limits = .current, now: Date = .now,
    _ change: (inout ClipItem) -> Void
  ) -> Int {
    let before = items.filter { ids.contains($0.id) }
    update(ids, change)
    guard let maxAge = limits.maxAge else { return 0 }
    let expired = before.filter { old in
      old.isRetained && now.timeIntervalSince(old.copiedAt) > maxAge
        && items.first { $0.id == old.id }?.isRetained == false
    }
    if !expired.isEmpty { undoStack.append(.unretained(expired)) }
    return expired.count
  }

  /// 归进收藏夹就是收藏（不变式：有 groupID 的一定 favorite）；group 为 nil = 移出收藏夹，留在默认收藏
  func assign(_ ids: Set<UUID>, to group: UUID?) {
    update(ids) { item in
      item.groupID = group
      if group != nil { item.favorite = true }
    }
  }

  /// 标成片段（存为片段、新建片段碰上已有的同文条目）：移出片段时留着的关键词要是已经被别的片段用了，去掉它（它那时不起作用；
  /// 留着就成了两条片段一个关键词）
  func markSnippet(_ id: UUID) {
    let taken = Set(items.filter { $0.isSnippet && $0.id != id }.compactMap(\.keyword))
    update([id]) { item in
      item.isSnippet = true
      if let keyword = item.keyword, taken.contains(keyword) { item.keyword = nil }
    }
  }

  /// 存成片段：已有同样正文的条目就把它标成片段并置顶，否则新建
  func saveSnippet(_ text: String) {
    if let existing = items.first(where: { $0.kind == .text && $0.text == text }) {
      markSnippet(existing.id)
      bump(existing.id)
    } else {
      var item = ClipItem(kind: .text)
      item.text = text
      item.isSnippet = true
      record(item)
      // 删了还没提交的同一段被 record 拿回来了：它原来不是片段（record 按时间插，不一定在最前，按正文找）
      if let saved = items.first(where: { $0.kind == .text && $0.text == text }), !saved.isSnippet {
        markSnippet(saved.id)
      }
    }
  }

  /// 导入片段和文字收藏（设置的导出 / 导入，SettingsArchive）。收藏夹按名字对（去首尾空白）：已有同名的用它，没有的
  /// 新建在最后（names 是文件里收藏夹的顺序，空的也建）。条目按正文对：已有同样正文的（普通历史里的也算）只补标记——
  /// 收藏、片段取并集，原来没备注、没关键词、没归收藏夹的才用导入的——时间和位置不动；没有的新建，时间用导入的（不晚于 now）、
  /// 按时间插到该在的位置，没有来源。文件里正文重复的几条并成一条。先提交撤销栈：删了还没提交的同文条目不该被导入
  /// 变成两条，导入本身也不能 ⌘Z。写库放在一个事务里（几千条也只落一次盘）。返回新建了几条、给几条已有的补了标记
  @discardableResult
  func adopt(_ clips: [SettingsArchive.Clip], groups names: [String], now: Date = .now) -> (
    added: Int, updated: Int
  ) {
    commitDeletion()
    // 文件里正文重复的并成一条（顺序按第一次出现的）
    var merged: [SettingsArchive.Clip] = []
    var position: [String: Int] = [:]
    for clip in clips {
      if let index = position[clip.text] {
        merged[index].favorite = merged[index].favorite || clip.favorite
        merged[index].snippet = merged[index].snippet || clip.snippet
        merged[index].note = merged[index].note ?? clip.note
        merged[index].group = merged[index].group ?? clip.group
        merged[index].keyword = merged[index].keyword ?? clip.keyword
      } else {
        position[clip.text] = merged.count
        merged.append(clip)
      }
    }
    var existing: [String: UUID] = [:]
    for item in items.reversed() where item.kind == .text { existing[item.text ?? ""] = item.id }
    /// 已经被片段用了的关键词：文件里的撞上了就不带（本机的不动）
    var taken = Set(items.filter(\.isSnippet).compactMap(\.keyword))
    func free(_ keyword: String?) -> String? {
      guard let keyword, taken.insert(keyword).inserted else { return nil }
      return keyword
    }
    let trimmed = { (name: String) in name.trimmingCharacters(in: .whitespacesAndNewlines) }
    var (added, updated) = (0, 0)
    write {
      try db.transaction {
        var groupIDs: [String: UUID] = [:]
        for name in (names + merged.compactMap(\.group)).map(trimmed) where groupIDs[name] == nil {
          groupIDs[name] = (groups.first { $0.name == name } ?? createGroup(named: name))?.id
        }
        // 从旧到新一条条来：同一时刻的几条（文件里的时间只到秒；未来的时间都算现在），文件里靠前的后插入、排在前面
        for clip in merged.reversed() {
          let group = clip.group.flatMap { groupIDs[trimmed($0)] }
          guard let id = existing[clip.text], let current = items.first(where: { $0.id == id })
          else {
            var item = ClipItem(kind: .text, copiedAt: min(clip.copiedAt, now))
            item.text = clip.text
            item.note = clip.note
            item.isSnippet = clip.snippet
            item.keyword = clip.snippet ? free(clip.keyword) : nil
            item.groupID = group
            // 不变式：归了收藏夹的一定是收藏
            item.favorite = clip.favorite || group != nil
            // 同一时刻的后插入的在前，和库里 copied_at DESC, rowid DESC 的顺序一致（导入的是旧条目：按时间插，
            // 不像 insertByTime 那样把比现在还晚的当成现在）
            items.insert(
              item, at: items.firstIndex { $0.copiedAt <= item.copiedAt } ?? items.endIndex)
            let values = Self.encode(item)
            let placeholders = Array(repeating: "?", count: values.count).joined(separator: ", ")
            try db.execute("INSERT INTO clips(\(Self.columns)) VALUES (\(placeholders))", values)
            added += 1
            continue
          }
          var changed = current
          changed.isSnippet = current.isSnippet || clip.snippet
          changed.note = (current.note ?? "").isEmpty ? clip.note : current.note
          // 关键词同备注：本机这条没有才用文件里的（别的片段已经用了的不要）。本机这条原来不是片段、这次被标成片段：它留着的
          // 关键词也要过一遍（同 markSnippet）
          changed.keyword =
            if current.isSnippet {
              current.keyword ?? free(clip.keyword)
            } else if changed.isSnippet {
              free(current.keyword) ?? free(clip.keyword)
            } else {
              current.keyword
            }
          changed.groupID = current.groupID ?? group
          changed.favorite = current.favorite || clip.favorite || changed.groupID != nil
          guard changed != current, let index = items.firstIndex(where: { $0.id == id }) else {
            continue
          }
          // 直接写、出错往外抛（整个导入回滚）；不经过会吞错的 update
          items[index] = changed
          searchKeys[id] = nil
          try saveEdits(changed)
          updated += 1
        }
      }
    }
    return (added, updated)
  }

  /// 新建收藏夹（排在最后）：名称去空白，空名、超过 24 字或与已有的重名返回 nil
  @discardableResult
  func createGroup(named rawName: String) -> ClipGroup? {
    guard let name = validGroupName(rawName) else { return nil }
    let group = ClipGroup(id: UUID(), name: name, createdAt: .now)
    groups.append(group)
    write {
      try db.execute(
        "INSERT INTO clip_groups(id, name, created_at, position) VALUES (?, ?, ?, ?)",
        [
          group.id.uuidString, name, group.createdAt.timeIntervalSinceReferenceDate,
          groups.count - 1,
        ])
    }
    return group
  }

  func renameGroup(_ id: UUID, to rawName: String) -> Bool {
    guard let index = groups.firstIndex(where: { $0.id == id }),
      let name = validGroupName(rawName, excluding: id)
    else { return false }
    groups[index].name = name
    write { try db.execute("UPDATE clip_groups SET name = ? WHERE id = ?", [name, id.uuidString]) }
    return true
  }

  /// 删除收藏夹：里面的条目留在默认收藏（只解除归属），不确认；压进撤销栈，⌘Z 连归属一起回来
  func deleteGroup(_ id: UUID) {
    guard let index = groups.firstIndex(where: { $0.id == id }) else { return }
    let members = items.filter { $0.groupID == id }.map(\.id)
    update(Set(members)) { $0.groupID = nil }
    undoStack.append(.group(groups.remove(at: index), index: index, members: members))
    write { try db.execute("DELETE FROM clip_groups WHERE id = ?", [id.uuidString]) }
    savePositions()  // 压实成 0…n-1：留着空洞的话，新建的排序号会和后面的撞上，重启后顺序变
  }

  /// 拖动排序：把收藏夹挪到 index（按挪之前的下标算，越界就放两头）
  func moveGroup(_ id: UUID, to index: Int) {
    guard let from = groups.firstIndex(where: { $0.id == id }) else { return }
    let group = groups.remove(at: from)
    groups.insert(group, at: min(max(index, 0), groups.count))
    savePositions()
  }

  private func savePositions() {
    write {
      try db.transaction {
        for (position, group) in groups.enumerated() {
          try db.execute(
            "UPDATE clip_groups SET position = ? WHERE id = ?", [position, group.id.uuidString])
        }
      }
    }
  }

  /// 空名、超过 24 字（输入框已经拦住，不截断）或重名返回 nil
  private func validGroupName(_ rawName: String, excluding id: UUID? = nil) -> String? {
    let name = rawName.trimmingCharacters(in: .whitespacesAndNewlines)
    guard !name.isEmpty, name.count <= ClipGroup.maxName,
      !groups.contains(where: { $0.name == name && $0.id != id })
    else { return nil }
    return name
  }

  /// 删库删图片（条目本身已经不在 items 里，或调用方随后移除）
  private func purge(_ doomed: [ClipItem]) {
    guard !doomed.isEmpty else { return }
    for item in doomed where item.kind == .image { images.delete(item.id) }
    for item in doomed { searchKeys[item.id] = nil }
    write {
      try db.transaction {
        for item in doomed {
          try db.execute("DELETE FROM clips WHERE id = ?", [item.id.uuidString])
        }
      }
    }
  }

  /// 按关键词过滤（Search.filter + 折叠文本缓存），顺序不变（新→旧）；空查询原样返回
  func search(_ query: String) -> [ClipItem] {
    Search.filter(items, query: query) { item in
      if let key = searchKeys[item.id] { return key }
      let key = Search.key(for: item)
      searchKeys[item.id] = key
      return key
    }
  }

  /// 把一条历史还原成剪贴板内容：文本（有格式就一起写）、图片（PNG）、文件（每个文件一个 item）
  func pasteboardItems(for item: ClipItem) -> [NSPasteboardItem] {
    switch item.kind {
    case .text:
      let pasteboardItem = NSPasteboardItem()
      pasteboardItem.setString(item.text ?? "", forType: .string)
      if let richType = item.richType, let rich = richData(for: item.id) {
        switch richType {
        case .rtf: pasteboardItem.setData(rich, forType: .rtf)
        case .html: pasteboardItem.setData(rich, forType: .html)
        case .rtfd:
          // 带图的一份 + 从它转出的 RTF：只认 RTF 的 App 也能带格式粘（图丢）
          pasteboardItem.setData(rich, forType: .rtfd)
          if let rtf = Self.rtf(fromRTFD: rich) { pasteboardItem.setData(rtf, forType: .rtf) }
        }
      }
      return [pasteboardItem]
    case .image:
      guard let png = try? Data(contentsOf: images.url(for: item.id)) else { return [] }
      let pasteboardItem = NSPasteboardItem()
      pasteboardItem.setData(png, forType: .png)
      return [pasteboardItem]
    case .file:
      return Paster.items(files: (item.filePaths ?? []).map { URL(filePath: $0) })
    }
  }

  /// RTFD 转成不带图的 RTF（X3）；解不出来是 nil
  static func rtf(fromRTFD data: Data) -> Data? {
    guard let text = NSAttributedString(rtfd: data, documentAttributes: nil) else { return nil }
    return text.rtf(from: NSRange(location: 0, length: text.length), documentAttributes: [:])
  }

  /// 带格式文本的原始数据（只在粘贴时读）
  private func richData(for id: UUID) -> Data? {
    let rows = try? db.query("SELECT rich_data FROM clips WHERE id = ?", [id.uuidString]) {
      $0.blob(0)
    }
    return rows?.first ?? nil
  }

  /// 按保留天数 / 普通图片总占用清理普通历史（收藏、片段不动；取消收藏后超期、还能 ⌘Z 的也先不动）。
  /// 返回删了几条（设置页改小上限时用刘海说一声）
  @discardableResult
  func enforceLimits(_ limits: Limits = .current, now: Date = .now) -> Int {
    let doomed = doomed(by: limits, now: now)
    delete(doomed)
    return doomed.count
  }

  /// 按这组上限会清掉几条、其中几张图片（只算不删：设置里改短保留天数、改小图片占用之前先问，第四轮体检 E4）
  func pruneCount(_ limits: Limits, now: Date = .now) -> (items: Int, images: Int) {
    let doomed = doomed(by: limits, now: now)
    return (doomed.count, items.count { $0.kind == .image && doomed.contains($0.id) })
  }

  /// enforceLimits 要删的那些（和 pruneCount 同一套条件）。图片只算普通图片（收藏 / 片段的不占额度，体检 B2），从最旧的
  /// 删起，最新的一张普通图片（刚复制的）这一轮不删
  private func doomed(by limits: Limits, now: Date) -> Set<UUID> {
    var undoable = Set<UUID>()
    for case .unretained(let before) in undoStack { undoable.formUnion(before.map(\.id)) }
    let ordinary = items.filter { !$0.isRetained && !undoable.contains($0.id) }
    var doomed = Set<UUID>()
    if let maxAge = limits.maxAge {
      doomed.formUnion(ordinary.filter { now.timeIntervalSince($0.copiedAt) > maxAge }.map(\.id))
    }
    if limits.imageBytes > 0 {
      let images = ordinary.filter { $0.image != nil && !doomed.contains($0.id) }
      var total = images.reduce(0) { $0 + ($1.image?.byteCount ?? 0) }
      for item in images.dropFirst().reversed() where total > limits.imageBytes {
        doomed.insert(item.id)
        total -= item.image?.byteCount ?? 0
      }
    }
    return doomed
  }

  /// 图片占用：普通历史的（算进「图片最多占用」）和留下的（收藏 / 片段）分开算
  var imageUsage: (ordinary: Int, retained: Int) {
    items.reduce(into: (0, 0)) { sum, item in
      guard let bytes = item.image?.byteCount else { return }
      if item.isRetained { sum.1 += bytes } else { sum.0 += bytes }
    }
  }

  /// 退出 / 锁屏、设置里「立即清空」、开着「退出时清空」时的启动（上次闪退、强退没走到退出那一步）清空普通历史；返回删了几条。
  /// 先提交撤销栈：删掉的普通条目不能在清空后再 ⌘Z 回来，取消收藏后等清理的也一并清掉。
  /// 清完把 -wal 并回库里再截成空的：写进来时的那几帧还带着正文（库里的页由 secure_delete 清零，第四轮体检 E5）
  @discardableResult
  func clearOrdinary() -> Int {
    commitDeletion()
    let doomed = Set(items.filter { !$0.isRetained }.map(\.id))
    delete(doomed)
    write { try db.execute("PRAGMA wal_checkpoint(TRUNCATE)") }
    return doomed.count
  }

  /// 串行识别还没有文字的图片；设置关掉时不做
  func recognizePendingImages() {
    guard !isRecognizing, UserDefaults.standard.bool(forKey: Prefs.clipboardImageOCR),
      let next = items.first(where: {
        $0.kind == .image && $0.ocrText == nil && !ocrFailed.contains($0.id)
      })
    else { return }
    isRecognizing = true
    Task {
      // 在子进程里识（识字模型不留在 App 里）；它不成会自己退回进程内识
      let text = await OCR.recognizeTextInHelper(in: images.url(for: next.id))
      isRecognizing = false
      if let text, let index = items.firstIndex(where: { $0.id == next.id }) {
        items[index].ocrText = text
        searchKeys[next.id] = nil
        write {
          try db.execute(
            "UPDATE clips SET ocr_text = ? WHERE id = ?", [text, next.id.uuidString])
        }
      } else {
        ocrFailed.insert(next.id)
      }
      recognizePendingImages()
    }
  }

  /// 写库失败只记日志：内存里的列表仍是对的，下次启动以库为准
  private func write(_ body: () throws -> Void) {
    do { try body() } catch { Log.clipboard.error("剪贴板写库失败：\(Log.reason(error))") }
  }

  private static func encode(_ item: ClipItem) -> [Any?] {
    [
      item.id.uuidString, item.kind.rawValue, item.text,
      item.filePaths.flatMap { try? String(data: JSONEncoder().encode($0), encoding: .utf8) },
      item.image?.width, item.image?.height, item.image?.byteCount, item.image?.sha256,
      item.ocrText, item.richType?.rawValue, item.sourceName, item.sourceBundleID,
      item.copiedAt.timeIntervalSinceReferenceDate, item.favorite, item.isSnippet, item.note,
      item.groupID?.uuidString, item.keyword, item.toppedAt?.timeIntervalSinceReferenceDate,
    ]
  }

  private static func decode(_ row: Database.Row) -> ClipItem? {
    guard let id = row.text(0).flatMap(UUID.init(uuidString:)),
      let kind = row.text(1).flatMap(ClipItem.Kind.init(rawValue:)),
      let copiedAt = row.double(12)
    else { return nil }
    var item = ClipItem(
      id: id, kind: kind, copiedAt: Date(timeIntervalSinceReferenceDate: copiedAt))
    item.text = row.text(2)
    item.filePaths = row.text(3).flatMap {
      try? JSONDecoder().decode([String].self, from: Data($0.utf8))
    }
    if let width = row.int(4), let height = row.int(5), let bytes = row.int(6),
      let sha256 = row.text(7)
    {
      item.image = .init(
        width: Int(width), height: Int(height), byteCount: Int(bytes), sha256: sha256)
    }
    item.ocrText = row.text(8)
    item.richType = row.text(9).flatMap(ClipItem.RichType.init(rawValue:))
    item.sourceName = row.text(10)
    item.sourceBundleID = row.text(11)
    item.favorite = row.int(13) == 1
    item.isSnippet = row.int(14) == 1
    item.note = row.text(15)
    item.groupID = row.text(16).flatMap(UUID.init(uuidString:))
    item.keyword = row.text(17)
    if item.favorite {
      item.toppedAt = row.double(18).map(Date.init(timeIntervalSinceReferenceDate:))
    }
    return item
  }
}

// MARK: 同步（全局同步：片段、文字的收藏和收藏夹，PLAN §10「全局同步」B4）

extension ClipboardStore: SyncSource {
  /// 同步文件里的一条片段 / 收藏（编号 = 条目的编号）。复制时间不同步：每粘贴一次就变，会让别处同时改的备注输掉、
  /// 文件跟着重写；本机没有的新条目排在历史末尾（applySync）
  private nonisolated struct SyncedClip: Codable {
    var text: String
    var favorite: Bool
    var snippet: Bool
    var note: String?
    /// 所在的收藏夹（编号）
    var group: String?
    /// 片段的关键词（片段展开，2026-11-22）。没有时不写这一项：没设关键词的那几条编出来和 0.10.x 一字不差（账本的哈希不变、
    /// 不会被当成本机改了）；有关键词的那条旧版本解出来再编回去不一样（decodeExact），那一类整个不落、说先更新——
    /// 不会把关键词冲掉
    var keyword: String? = nil

    /// 一样吗（正文、备注按字节比：只换了写法也要重编、发出去）
    func same(as other: SyncedClip) -> Bool {
      favorite == other.favorite && snippet == other.snippet && group == other.group
        && keyword == other.keyword && SyncRecords.sameBytes(text, other.text)
        && (note.map { mine in other.note.map { SyncRecords.sameBytes(mine, $0) } ?? false }
          ?? (other.note == nil))
    }
  }

  /// 同步文件里的一个收藏夹（编号 = "group:" + 收藏夹的编号）；收藏夹的顺序单独一条（SyncRecords.orderID，编号数组）
  private nonisolated struct SyncedGroup: Codable {
    var name: String
    var created: Int64
  }

  private static let groupPrefix = "group:"

  var syncKind: SyncRecords.Kind { .clips }

  /// 第一次合：同样正文的片段 / 收藏、同名的收藏夹只留文件夹里那个
  var syncJoin: SyncRecords.Join {
    .union { value in
      let data = Data(value.utf8)
      if let clip = try? JSONDecoder().decode(SyncedClip.self, from: data) {
        return "clip:" + clip.text
      }
      return (try? JSONDecoder().decode(SyncedGroup.self, from: data)).map { "group:" + $0.name }
    }
  }

  /// 面板里有还能撤销的删除 / 取消收藏：还没落库，这一轮先不合
  var syncBusy: Bool { !undoStack.isEmpty }

  private static func encoded(_ value: some Encodable) -> String? {
    (try? SyncRecords.encoder.encode(value)).map { String(decoding: $0, as: UTF8.self) }
  }

  /// 留下来的文字条目（收藏、片段：图片和文件的不同步，B5）和收藏夹。带 NUL 的不同步（库里存的是截断的，重启后和账本
  /// 对不上，会被当成本机改了、把截断的那版传出去）
  func syncValues() -> [String: String] {
    var values: [String: String] = [:]
    var encoded: [String: (clip: SyncedClip, text: String?)] = [:]
    for item in items where item.kind == .text && item.isRetained {
      // 按字节找 NUL（Foundation 的 contains 每条都要桥成 NSString，几千条要二十来毫秒）
      guard let text = item.text, !text.utf8.contains(0), item.note?.utf8.contains(0) != true
      else { continue }
      let id = item.id.uuidString
      let clip = SyncedClip(
        text: text, favorite: item.favorite, snippet: item.isSnippet, note: item.note,
        // 关键词只给片段（同导出）：不再是片段的收藏留着的那个不起作用，发出去只会让旧版本那一类白停下
        group: item.groupID?.uuidString, keyword: item.isSnippet ? item.keyword : nil)
      let cached = syncEncoded[id]
      let value = cached?.clip.same(as: clip) == true ? cached?.text : Self.encoded(clip)
      encoded[id] = (clip, value)
      values[id] = value
    }
    syncEncoded = encoded
    let synced = groups.filter { !$0.name.contains("\0") }
    for group in synced {
      values[Self.groupPrefix + group.id.uuidString] = Self.encoded(
        SyncedGroup(
          name: group.name,
          created: Int64((group.createdAt.timeIntervalSince1970 * 1000).rounded())))
    }
    values[SyncRecords.orderID] = SyncRecords.orderValue(
      synced.map { Self.groupPrefix + $0.id.uuidString })
    return values
  }

  func syncLedger(library: String) throws -> SyncRecords.Ledger? {
    try SyncLedger.load(.clips, library: library, in: db)
  }

  func syncStopped() { syncEncoded = [:] }

  /// 落合并结果（先算好新的样子，库和账本一个事务写下去，成了才换进内存；有一条解不出来就整个不落，这一类停下说先更新（.newer）——
  /// 当成删了的话会一路删到每一台）：
  /// - 收藏夹先（条目要归进去）。和本机另一个同名的撞上：**编号小的留下**（几台挑的一样），另一个的条目归进留下的那个。
  /// - 别处删了 / 不再留着的：本机这条**取消收藏、移出片段和收藏夹**（还在历史里，按保留天数清理；不直接删行）。先落这些，
  ///   再落新来的。
  /// - 新来的 / 改了的：和本机同样正文的普通条目合成一条（备注没有就用本机的）；和本机另一条留下来的同正文的撞上：**编号小的
  ///   留下**，收藏、片段取并集，备注、收藏夹缺的补上（同 adopt）——输的那条本机删掉，下一轮它的删除和留下那条的改动传出去，
  ///   几台合到同一条（同一段文字只出现一次）。输的那条是第一次合时被去重掉的本机那条（这一轮刚清掉标记、没有墓碑）：标记照
  ///   清之前的取
  func applySync(_ changes: [String: String?], ledger: SyncRecords.Ledger, library: String)
    -> SyncApplied
  {
    var groupChanges: [(UUID, SyncedGroup?)] = []
    var clipChanges: [(UUID, SyncedClip?)] = []
    var groupOrder = groups.map { Self.groupPrefix + $0.id.uuidString }
    for (key, value) in changes {
      if key == SyncRecords.orderID {
        guard let value else { continue }
        guard let ids = SyncRecords.decodeExact([String].self, from: value) else { return .newer }
        groupOrder = ids
        continue
      }
      let isGroup = key.hasPrefix(Self.groupPrefix)
      guard let id = UUID(uuidString: isGroup ? String(key.dropFirst(Self.groupPrefix.count)) : key)
      else { return .newer }
      guard let value else {
        if isGroup { groupChanges.append((id, nil)) } else { clipChanges.append((id, nil)) }
        continue
      }
      // 解不出来、或者是更新版本写的（编回去不一样）：整个不落
      if isGroup {
        guard let group = SyncRecords.decodeExact(SyncedGroup.self, from: value) else {
          return .newer
        }
        groupChanges.append((id, group))
      } else {
        // 关键词不合这一版的规矩（更新的版本放宽了？）：同解不出来，整个不落——不收拾掉它，免得这台把收拾过的当成自己
        // 改的发出去、在每一台上抹掉
        guard let clip = SyncRecords.decodeExact(SyncedClip.self, from: value),
          clip.keyword.map(SnippetKeyword.isValid) ?? true
        else {
          return .newer
        }
        clipChanges.append((id, clip))
      }
    }
    // 先「不再留着」的、再新来的；同一类里按编号（几台的先后一样）
    func order<T>(_ a: (UUID, T?), _ b: (UUID, T?)) -> Bool {
      (a.1 == nil ? 0 : 1, a.0.uuidString) < (b.1 == nil ? 0 : 1, b.0.uuidString)
    }
    groupChanges.sort(by: order)
    clipChanges.sort(by: order)

    // 收藏夹
    var newGroups = groups
    var removedGroups: Set<UUID> = []
    /// 收藏夹编号 → 它的条目该归进的那个（同名撞上、被删了但还有同名的）
    var remap: [UUID: UUID] = [:]
    for (id, synced) in groupChanges {
      guard let synced else {
        newGroups.removeAll { $0.id == id }
        removedGroups.insert(id)
        continue
      }
      if let other = newGroups.first(where: { $0.id != id && $0.name == synced.name }) {
        if other.id.uuidString < id.uuidString {
          remap[id] = other.id
          newGroups.removeAll { $0.id == id }
          removedGroups.insert(id)
          continue
        }
        remap[other.id] = id
        newGroups.removeAll { $0.id == other.id }
        removedGroups.insert(other.id)
      }
      let group = ClipGroup(
        id: id, name: synced.name,
        createdAt: Date(timeIntervalSince1970: Double(synced.created) / 1000))
      if let index = newGroups.firstIndex(where: { $0.id == id }) {
        newGroups[index] = group
      } else {
        newGroups.append(group)
      }
    }
    // 被删的收藏夹还有同名的：条目归过去
    for id in removedGroups where remap[id] == nil {
      if let name = groups.first(where: { $0.id == id })?.name,
        let same = newGroups.first(where: { $0.name == name })
      {
        remap[id] = same.id
      }
    }
    // 按顺序那条排（不在里面的排在后面、按编号：几台排出来的一样）
    let byKey = Dictionary(
      newGroups.map { (Self.groupPrefix + $0.id.uuidString, $0) }, uniquingKeysWith: { a, _ in a })
    newGroups = SyncRecords.arranged(byKey.keys, by: groupOrder).compactMap { byKey[$0] }
    let groupIDs = Set(newGroups.map(\.id))
    func resolved(_ id: UUID?) -> UUID? {
      guard let id else { return nil }
      let target = remap[id] ?? id
      return groupIDs.contains(target) ? target : nil
    }

    // 条目：在格子里改（拿走 = 置空，新的、改了的接在最后），「编号 → 格子」「正文 → 格子」两张表代替逐条找——第一次合
    // 几千条收藏碰上几万条历史时逐条找是「改动数 × 条目数」，要卡好几秒。格子的先后就是原来数组的先后：同正文的照旧挑最前那条
    var slots: [ClipItem?] = items
    var slotOf: [UUID: Int] = [:]
    var textSlots: [String: [Int]] = [:]
    for (slot, item) in items.enumerated() {
      if slotOf[item.id] == nil { slotOf[item.id] = slot }
      if item.kind == .text, let text = item.text { textSlots[text, default: []].append(slot) }
    }
    var touched: [UUID: ClipItem] = [:]
    var removedItems: Set<UUID> = []
    /// 第一次合时被去重掉的本机那条（先走了清标记那一支）清掉之前的样子：同正文合成一条时从它取标记。有墓碑的是别处真删了 /
    /// 取消了的，不记（不然别处取消的标记会被带回来）
    var unretained: [UUID: ClipItem] = [:]
    for slot in slots.indices {
      guard var item = slots[slot], let group = item.groupID, !groupIDs.contains(group) else {
        continue
      }
      item.groupID = resolved(group)
      slots[slot] = item
      touched[item.id] = item
    }
    // 本机没有的新来的排在历史末尾：本机没复制过它，排在最前会压过刚复制的（⌘1、{clipboard:1} 取到它；第一次合时几百条
    // 一起盖在最前）。时间取本机最旧那条之前，几条之间按处理的先后（编号）各差 1 毫秒（第四轮体检 E10）。代价：时间是旧的，
    // 取消收藏 / 移出片段后它就是超过保留天数的普通历史，很快被清理（同本机取消一条很久以前的收藏）
    let oldest = items.lazy.map(\.copiedAt).min() ?? .now
    var arrivals = 0.0
    /// 拿走一格（这一条换到最后、并进别的、删掉）
    func take(_ slot: Int) -> ClipItem? {
      guard let item = slots[slot] else { return nil }
      slots[slot] = nil
      slotOf[item.id] = nil
      return item
    }
    for (id, synced) in clipChanges {
      let index = slotOf[id]
      guard let synced else {
        // 别处删了 / 不再留着：本机取消收藏、移出片段和收藏夹
        guard let index, var item = slots[index] else { continue }
        if ledger.erased[id.uuidString] == nil { unretained[id] = item }
        item.favorite = false
        item.toppedAt = nil
        item.isSnippet = false
        item.groupID = nil
        slots[index] = item
        touched[id] = item
        continue
      }
      var item: ClipItem
      if let index, let existing = take(index) {
        item = existing
      } else {
        arrivals += 1
        item = ClipItem(kind: .text, copiedAt: oldest.addingTimeInterval(-0.001 * arrivals))
        item.id = id
      }
      if item.text != synced.text { item.richType = nil }
      item.text = synced.text
      item.isSnippet = synced.snippet
      item.note = synced.note
      item.keyword = synced.keyword
      item.groupID = resolved(synced.group.flatMap(UUID.init(uuidString:)))
      item.favorite = synced.favorite || item.groupID != nil
      if !item.favorite { item.toppedAt = nil }
      // 正文一样的格子里还在的、不是这一条的第一个（格子里的正文不会变：改了正文的都换到了新的格子）
      let same = textSlots[synced.text]?.first { slots[$0] != nil && slots[$0]?.id != id }
      if let same, let other = take(same) {
        var keeper = other.isRetained && other.id.uuidString < id.uuidString ? other : item
        let loser = keeper.id == other.id ? item : unretained[other.id] ?? other
        keeper.favorite = keeper.favorite || loser.favorite
        keeper.isSnippet = keeper.isSnippet || loser.isSnippet
        keeper.note = keeper.note ?? loser.note
        keeper.keyword = keeper.keyword ?? loser.keyword
        keeper.groupID = keeper.groupID ?? loser.groupID
        keeper.favorite = keeper.favorite || keeper.groupID != nil
        keeper.toppedAt = keeper.toppedAt ?? loser.toppedAt
        keeper.copiedAt = max(keeper.copiedAt, loser.copiedAt)
        removedItems.insert(loser.id)
        touched[loser.id] = nil
        item = keeper
      }
      // 置顶只在这台 Mac（不同步）：对面取消了收藏，这里跟着取消置顶（不变式：置顶的一定是收藏）
      if !item.favorite { item.toppedAt = nil }
      slotOf[item.id] = slots.count
      if item.kind == .text, let text = item.text {
        textSlots[text, default: []].append(slots.count)
      }
      slots.append(item)
      touched[item.id] = item
    }
    // 同 (copiedAt, 编号) 倒序；编号的字符串只在同一刻时才拼（几万条每次都拼要几百毫秒）
    let newItems = slots.compactMap { $0 }.sorted {
      $0.copiedAt != $1.copiedAt ? $0.copiedAt > $1.copiedAt : $0.id.uuidString > $1.id.uuidString
    }

    do {
      try db.transaction {
        for id in removedGroups {
          try db.execute("DELETE FROM clip_groups WHERE id = ?", [id.uuidString])
        }
        for (index, group) in newGroups.enumerated() {
          try db.execute(
            """
            INSERT INTO clip_groups(id, name, created_at, position) VALUES (?, ?, ?, ?)
            ON CONFLICT(id) DO UPDATE SET name = excluded.name, position = excluded.position
            """,
            [
              group.id.uuidString, group.name, group.createdAt.timeIntervalSinceReferenceDate,
              index,
            ])
        }
        for id in removedItems { try db.execute("DELETE FROM clips WHERE id = ?", [id.uuidString]) }
        for item in touched.values where !removedItems.contains(item.id) {
          let values = Self.encode(item)
          let placeholders = Array(repeating: "?", count: values.count).joined(separator: ", ")
          try db.execute(
            """
            INSERT INTO clips(\(Self.columns)) VALUES (\(placeholders))
            ON CONFLICT(id) DO UPDATE SET text = excluded.text, favorite = excluded.favorite,
              snippet = excluded.snippet, note = excluded.note, group_id = excluded.group_id,
              keyword = excluded.keyword, top_at = excluded.top_at,
              copied_at = excluded.copied_at, rich_type = excluded.rich_type,
              rich_data = CASE WHEN excluded.rich_type IS NULL THEN NULL ELSE rich_data END
            """, values)
        }
        try SyncLedger.save(ledger, kind: .clips, library: library, in: db)
      }
    } catch {
      Log.clipboard.error("剪贴板同步写库失败：\(Log.reason(error))")
      return .failed
    }
    groups = newGroups
    items = newItems
    mayHaveTopped = items.contains(where: \.isTopped)
    for id in Set(touched.keys).union(removedItems) { searchKeys[id] = nil }
    return .saved
  }
}
