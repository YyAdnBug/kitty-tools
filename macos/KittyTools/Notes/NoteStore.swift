// 便签仓库：数据目录里单独的库 notes.sqlite3（WAL，PRAGMA user_version 记表结构的版本），全部便签——连归档的和「最近删除」
// 里的——读进内存，改动都走这里：先改内存，再落盘。和剪贴板的库（kitty.sqlite3）、图片、备份互不相干：剪贴板的清理、
// 保留天数、锁屏清空、「重新开始」都碰不到便签（PLAN §10「便签」D①）。
// - 落盘：正文和标题是一个字一个字改的，先改内存、记成「没落盘」，停手 250 ms 落一次、连着改满 2 s 必落一次（saveDelay）；
//   别的改动（新建、换色、归档、固定、挪顺序、删除、放回、导入…）当场落，攒着的一起带下去。flush() = 现在就落：便签收起、
//   退出、锁屏、睡眠前由调用方调。写不成的不丢：留在「没落盘」的集合里，原因记在 saveProblem（界面读它），过一会儿自己
//   再试（retryDelay：5 秒起、每次翻倍、封顶 60 秒），下一次改动、下一次 flush 也会带上；退出前还落不下去要问用户
//   （flushBeforeQuit）。
// - 写进来的文字都先收拾一遍（Note.sanitized：去掉 NUL，标题截到上限）；修订号每次改动 +1（到顶为止），「改于」只在
//   标题 / 正文 / 颜色变时更新。要用到「现在」的改动都带一个 now 参数（默认 .now，单测传固定的；同剪贴板、翻译历史的仓库）。
// - 删除是软删（deletedAt），进「最近删除」留 trashDays 天，到期由 purgeExpired 真删。
// - 空白便签不越攒越多（第四轮体检 E11）：这次运行里新建的、关掉 / 换走 / 收回时标题正文都空的，直接永久删掉（left →
//   dropIfBlank，走 erase 留墓碑：同步那边照常）；以前留下的老空便签不动，「新建」先复用任意一条空白的（blankOrNew）。
// - 导出文件的第七类「便签」（SettingsArchive）：exportable 是没删的全部，adopt 按编号合并——本机被换掉的那一版不丢，
//   另存一条进「最近删除」。
// 搜索在内存里做（标题 + 正文，口径同剪贴板搜索）。和 sqlite 的 C 接口打交道的只有 Database。
// - 同步要的账（便签未来计划 A，2026-10-22；合并规则在 NoteSync）：本机改内容时版本钟自己那一格 +1、改状态 / 顺序时记
//   stateChangedAt / orderChangedAt（只往前走）；永久删除留墓碑（note_erased：被删那一版的钟和状态时刻，**不过期**——
//   一台不用了留下的旧文件夹里还有它，过期了就会回来；一条几十个字节）；这台电脑的编号（note_meta，跟着库走，硬件编号
//   对不上 = 迁移助理 / 时间机器搬到了新 Mac，换一个新的；从备份恢复也换，NotesBackup；同步时认出库被退回去了也换，
//   switchDevice）。**旧版本动过的行**：每次写库同时记 written_revision = 修订号，0.5.0 的 upsert 只推 revision、不碰它，
//   读库时对不上（或者是 0.6.0 之前的行，没有它）= 旧版本改过：钟补一格、状态 / 顺序时刻往前走一毫秒（同步时当本机改过，
//   和别的电脑同时改的走另存那条路，不被悄悄盖掉）。
//   这几样**都不升 user_version**：新加的是可空的列和新表，0.5.0 的读写写明列名、碰不到它们（同 tint 那一列的规矩）。
// 列表行、标签、预览卡上显示的推导结果（标题、摘要、任务进度）按便签缓存在这里（summary(of:)）：标题、正文没变就不重算。
// 便签墙上的卡片（字和量好的高，wallCard(of:markdown:)）同样缓存在这里：关掉全部便签窗口再开、换视图再换回来都不重建。
// 底下那行的字数（characterCount(of:)）也按便签缓存；正文超过 64 KB 时字数和任务进度停手 0.3 s 再算（第四轮体检 F4⑤）。

import Foundation
import OSLog
import Observation

@Observable final class NoteStore {
  nonisolated enum Failure: Error, Equatable, CustomStringConvertible {
    /// 库是更新版本的 Kitty Tools 写的（带读到的版本号）：不认识的表结构不能当成旧版去读写
    case newer(Int)

    var description: String {
      switch self {
      case .newer(let version):
        String(
          localized:
            "便签的数据是更新版本的 Kitty Tools 写的（数据版本 \(String(version))，这个版本只认到 \(String(NoteStore.schemaVersion))）"
        )
      }
    }
  }

  /// 导入（adopt）做了什么
  nonisolated struct Adoption: Equatable {
    /// 加进来的、换成文件里那一版的
    var added = 0
    var updated = 0
    /// 内容和本机的不一样、又没动的，为什么：不比本机的新、文件里写着以后的时间、本机那条在「最近删除」里
    /// （一样不一样都算）。对标排查 notes-windows-A4：原来都说成「和现在的一样」
    var older = 0
    var ahead = 0
    var trashed = 0
    /// 新加进来的那几条（导入后岛上「撤回导入」整批放进最近删除，第四轮体检 X6）
    var addedIDs: [String] = []
    /// 落没落下去：没落下去的还在内存里、留着重试（saveProblem），但这时不能说「导入好了」
    var saved = true
  }

  /// 等一段时间：落盘的两种等待（停手、失败后重试）都用它。默认是 Task.sleep；单测换成自己掌握的，不等真实时间
  typealias Wait = (TimeInterval) async throws -> Void

  /// 表结构的版本（PRAGMA user_version）：新库建好表就设成它。以后改表结构时 +1，在 prepare 里按读到的旧版本升级
  nonisolated static let schemaVersion = 1
  /// 「最近删除」里留几天
  nonisolated static let trashDays = 30
  /// 改正文 / 标题后停手多久落盘、连着改最多拖多久
  nonisolated static let quietDelay: TimeInterval = 0.25
  nonisolated static let maxDelay: TimeInterval = 2

  /// 全部便签，连归档的和「最近删除」里的（顺序不作数，要顺序用下面几个视图）
  private(set) var notes: [Note] = [] {
    didSet { generation &+= 1 }
  }
  /// notes 变一次加一（不看着它变，界面看 notes）：用它算出来的东西拿它判断还能不能接着用（NotesWindowModel.notes）
  @ObservationIgnored private(set) var generation = 0
  /// 上次落盘没成的原因；都落下去了是 nil
  private(set) var saveProblem: String?
  #if DEBUG
    /// 量测用（TEST_RUNNER_KITTY_NOTES_PROBE=1 的 scale()）：三个视图一共被访问了几次——一次窗口更新要问好几遍
    /// （视图切换的计数、列表本身、快速记一条的候选）。不看着它变，只数；Release 里没有这一项
    @ObservationIgnored var viewReads = 0
    /// 单测用：折叠缓存里现在有几条（永久删掉的便签不许留在里面）
    var foldedEntries: Int { folded.count }
  #endif
  /// 图片目录（第 7 批行内图片，notes-images/）：AppDelegate 开完便签后设；nil = 图都画占位框、粘进来的存不了。
  /// 编辑器（NoteTextView.imageStore）和便签墙卡片（wallCard 的缩略图）都从这里拿——不另设一个进程里的单例
  /// （单测各给各的临时目录，互不打扰）
  @ObservationIgnored var images: NoteImageStore?
  @ObservationIgnored private let db: Database
  @ObservationIgnored private let wait: Wait
  /// 推导结果的缓存（summary(of:)）：编号 → 算的时候的标题、正文和结果
  @ObservationIgnored private var summaries:
    [String: (title: String, body: String, summary: Summary)] =
      [:]
  /// 底下那行字数的缓存（characterCount(of:)）：编号 → 算的时候的正文和字数
  @ObservationIgnored private var counts: [String: (body: String, count: Int)] = [:]
  /// 长正文推迟算的那几条（编号）、排着的那一次（见 characterCount(of:)）
  @ObservationIgnored private var deferred: Set<String> = []
  @ObservationIgnored private var settleTask: Task<Void, Never>?
  /// 推迟算的那几条停手后算好了：数变一次（推迟时读过它的界面跟着重画，拿到新的字数和任务进度）
  private(set) var settled = 0
  /// 便签墙卡片的缓存（wallCard(of:markdown:)）：编号 → 建的时候看的那几样和卡片
  @ObservationIgnored private var wallCards: [String: (key: WallCardKey, card: NoteWallCard)] = [:]
  /// 正文折叠结果的缓存（搜索用）：编号 → 折叠时的标题、正文和结果。比的是字本身（同 summaries：修订号到顶就不再变，
  /// 导入、读到被别的东西改过的库都可能带来到顶的修订号——按修订号认的话那条以后怎么改都搜旧字），没变时两边是同一块
  /// 存储、比较当场返回，不用逐处作废；永久删掉的在 remove 里清（不留下已删便签的正文）
  @ObservationIgnored private var folded: [String: (title: String, body: String, key: Search.Key)] =
    [:]
  /// 三个视图的缓存（都只跟 notes 有关）：按代数整批作废。便签多了以后一次窗口更新要问好几遍（视图切换的计数、
  /// 列表本身、快速记一条的候选），每一遍都 filter + sort；5000 条一遍两三毫秒，几遍就吃掉一帧（2026-10-21 量出来的）。
  /// 三个 getter 开头都读一下 notes：命中缓存时不读的话，同一代里只有第一个读的界面登记上「看着它变」，后读的（那叠扇开时
  /// 的标签列、窗口的分段计数）改了标题、新建、删除都不跟着变（第三轮体检 P4）
  @ObservationIgnored private var views = Views()
  private struct Views {
    var generation = -1
    var active: [Note]?
    var archived: [Note]?
    var trashed: [Note]?
  }
  /// 改了还没落盘的便签的编号：打字攒着的、上次没写成的；内存里已经没有的那些 = 要从库里删掉的
  @ObservationIgnored private var unsaved: Set<String> = []
  /// 这一串没落盘的打字改动里最早那次是什么时候（算「连着改满 maxDelay」用）
  @ObservationIgnored private var unsavedSince: Date?
  /// 停手后的那次落盘、失败后的那次重试（都只弱引用仓库：仓库放手时连接跟着关，不被它们拖住）
  @ObservationIgnored private var saveTask: Task<Void, Never>?
  @ObservationIgnored private var retryTask: Task<Void, Never>?
  /// 连着失败了几次（定下一次重试隔多久）
  @ObservationIgnored private var failures = 0
  /// 这台电脑的编号（同步时内容版本钟的格子、同步文件夹里自己那个子文件夹的名字）
  @ObservationIgnored private(set) var deviceID: String
  /// 永久删除的墓碑：编号 → 被删那一版的钟和状态时刻（不过期）。
  /// ponytail: 一直留着（一条几十个字节，删上万条也就几百 KB）；真多了再按「文件夹里已经没人有这条」清
  @ObservationIgnored private(set) var erased: [String: NoteSync.Tombstone] = [:]
  /// 墓碑改了还没落盘的编号（落盘时有墓碑就写、没有就删那一行）
  @ObservationIgnored private var unsavedTombstones: Set<String> = []
  /// 这次运行里新建的便签（create）：关掉、换走、收回时还是空白的就直接永久删掉（left，第四轮体检 E11）。
  /// 以前留下的老空便签不在里面、不动（blankOrNew 会复用它们）
  @ObservationIgnored private var createdThisRun: Set<String> = []
  /// 这条便签现在还开在哪儿吗（那叠里开着、浮着、全部便签窗口里选着；AppDelegate 接）：开着的空白便签不删
  @ObservationIgnored var isOpen: (String) -> Bool = { _ in false }
  /// 这条便签的正文框里还挂着没确认的组字（输入法拼音打到一半；组字期间字不交给仓库，晚到的提交要落回它）：先不删，
  /// 过 composingRecheck 再看（单测换成自己给的）
  @ObservationIgnored var isComposing: (String) -> Bool = {
    NoteSyncer.editingNotes().contains($0)
  }
  /// 这次运行里写进过同步文件夹的便签（NoteSyncer 写成了之后报）：这次运行里新建、还没写出去过的空白便签删掉时不留墓碑
  /// ——别的电脑不可能有它
  @ObservationIgnored private var publishedThisRun: Set<String> = []

  private static let columns = """
    id, title, body, color, created_at, modified_at, revision, archived, pinned, sort_order,
    deleted_at, tint, state_changed_at, clock, order_changed_at, written_revision
    """
  /// 有就更新、没有就插入（不用 INSERT OR REPLACE：那是删了再插，rowid 会变）
  private static let upsert = """
    INSERT INTO notes(\(columns)) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
    ON CONFLICT(id) DO UPDATE SET title = excluded.title, body = excluded.body,
      color = excluded.color, created_at = excluded.created_at,
      modified_at = excluded.modified_at, revision = excluded.revision,
      archived = excluded.archived, pinned = excluded.pinned, sort_order = excluded.sort_order,
      deleted_at = excluded.deleted_at, tint = excluded.tint,
      state_changed_at = excluded.state_changed_at, clock = excluded.clock,
      order_changed_at = excluded.order_changed_at, written_revision = excluded.written_revision
    """

  /// 建表、认版本、读表哪一步抛错都算打不开（NotesRecovery.open 接手）。host：这台电脑的硬件编号（单测传固定的）
  init(
    db: Database, wait: @escaping Wait = { try await Task.sleep(for: .seconds($0)) },
    host: String? = NoteStore.hostID()
  ) throws {
    self.db = db
    self.wait = wait
    try Self.prepare(db)
    deviceID = try Self.device(in: db, host: host)
    let tombstones = try db.query("SELECT id, clock, state_changed_at FROM note_erased") {
      ($0.text(0), $0.text(1), $0.int(2))
    }
    for case (let id?, let clock?, let state?) in tombstones {
      erased[id] = NoteSync.Tombstone(
        clock: NoteSync.clock(text: clock), state: Note.date(milliseconds: state))
    }
    let rows = try db.query("SELECT \(Self.columns) FROM notes ORDER BY rowid") { row in
      Self.decode(row).map { ($0, row.int(11) != nil, row.int(15)) }
    }.compactMap { $0 }
    let device = deviceID
    notes = rows.map { note, _, written in
      // 旧版本动过的行（0.6.0 之前的、0.5.0 改过的：written_revision 没有或者对不上）：算本机的一次改动
      guard written.map({ Int(clamping: $0) }) != note.revision else { return note }
      var touched = note
      touched.clock[device, default: 0] += 1
      touched.stateChangedAt = Note.stamp(note.stateTime.addingTimeInterval(0.001))
      touched.orderChangedAt = Note.stamp(note.orderTime.addingTimeInterval(0.001))
      touched.revision = Note.nextRevision(after: note.revision)
      return touched
    }
    // 旧版本（0.5.0）换过颜色的：tint 列里还留着当时的色值。记成没落盘，下一次落盘把它清掉——不然那边再换回原来那种，
    // 自定义的颜色又「活」过来。旧版本动过的行同样记成没落盘（补的钟、时刻落下去）
    unsaved = Set(
      rows.filter { note, tinted, written in
        (tinted && Note.customRGB(of: note.color) == nil)
          || written.map({ Int(clamping: $0) }) != note.revision
      }.map(\.0.id))
  }

  /// 认版本、建表。读到的版本比认识的大就抛 Failure.newer，什么都不写；时间存整数毫秒（1970 年起）
  static func prepare(_ db: Database) throws {
    let found = try db.query("PRAGMA user_version") { $0.int(0) }.first.flatMap { $0 } ?? 0
    guard found <= schemaVersion else { throw Failure.newer(Int(found)) }
    try db.execute(
      """
      CREATE TABLE IF NOT EXISTS notes(
        id TEXT PRIMARY KEY, title TEXT NOT NULL DEFAULT '', body TEXT NOT NULL DEFAULT '',
        color INTEGER NOT NULL DEFAULT 0, created_at INTEGER NOT NULL,
        modified_at INTEGER NOT NULL, revision INTEGER NOT NULL DEFAULT 0,
        archived INTEGER NOT NULL DEFAULT 0, pinned INTEGER NOT NULL DEFAULT 0,
        sort_order REAL NOT NULL DEFAULT 0, deleted_at INTEGER)
      """)
    // 自定义纸色的色值（便签未来计划 B1，2026-10-22）：可空的一列。旧版本（0.5.0）的读写都写明列名、碰不到它，
    // 所以**不升 user_version**（升了 0.5.0 就整个打不开）。规矩：只加可空的列、旧版本读写都不碰它时不升；改含义才升
    let names = try db.query("PRAGMA table_info(notes)") { $0.text(1) }
    if !names.contains("tint") { try db.execute("ALTER TABLE notes ADD COLUMN tint INTEGER") }
    // 同步（便签未来计划 A）：状态改动的时刻、内容的版本钟两列；墓碑、写进同步文件夹的修订号、这台电脑的编号三张表。
    // 同上，都不升 user_version
    if !names.contains("state_changed_at") {
      try db.execute("ALTER TABLE notes ADD COLUMN state_changed_at INTEGER")
    }
    if !names.contains("clock") { try db.execute("ALTER TABLE notes ADD COLUMN clock TEXT") }
    if !names.contains("order_changed_at") {
      try db.execute("ALTER TABLE notes ADD COLUMN order_changed_at INTEGER")
    }
    if !names.contains("written_revision") {
      try db.execute("ALTER TABLE notes ADD COLUMN written_revision INTEGER")
    }
    try db.execute(
      """
      CREATE TABLE IF NOT EXISTS note_erased(
        id TEXT PRIMARY KEY, clock TEXT NOT NULL, state_changed_at INTEGER NOT NULL)
      """)
    try db.execute(
      "CREATE TABLE IF NOT EXISTS note_meta(key TEXT PRIMARY KEY, value TEXT NOT NULL)")
    if found < schemaVersion { try db.execute("PRAGMA user_version = \(schemaVersion)") }
  }

  /// 这台电脑的编号：库里记着、硬件编号也对得上就用它；没记过、或者硬件编号变了（迁移助理 / 时间机器 / 备份把库搬到了
  /// 另一台 Mac：两台用同一个编号会把各自的改动当成同一台的）就换一个新的、记下来。读不到硬件编号时不换
  static func device(in db: Database, host: String?) throws -> String {
    func stored(_ key: String) throws -> String? {
      try db.query("SELECT value FROM note_meta WHERE key = ?", [key]) { $0.text(0) }.first ?? nil
    }
    if let id = try stored("device"), try host == nil || stored("host") == host { return id }
    let id = UUID().uuidString
    try db.transaction {
      try db.execute("INSERT OR REPLACE INTO note_meta(key, value) VALUES ('device', ?)", [id])
      if let host {
        try db.execute("INSERT OR REPLACE INTO note_meta(key, value) VALUES ('host', ?)", [host])
      }
    }
    return id
  }

  /// 这台 Mac 的硬件编号（同「系统信息」里的硬件 UUID）；拿不到给 nil
  nonisolated static func hostID() -> String? {
    var uuid: uuid_t = (0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)
    // 0 秒 = 一直等（man gethostuuid）：最多等 1 秒
    var wait = timespec(tv_sec: 1, tv_nsec: 0)
    guard gethostuuid(&uuid, &wait) == 0 else { return nil }
    return UUID(uuid: uuid).uuidString
  }

  /// 从备份恢复（NotesBackup）：备份里的库是旧的、版本钟的计数退回去了——还用原来的电脑编号，恢复之后打的字会被恢复前
  /// 已经同步出去的那几版盖掉。在换上来之前把电脑编号从那份库里清掉（打开时换一个新编号）。备份是单个文件：可写打开、
  /// 不改成 WAL（旁边不留 -wal、-shm）；更早的备份没有这张表，删不成不算错
  nonisolated static func forgetDevice(inDatabaseAt url: URL) {
    guard let db = try? Database(path: url.path, wal: false) else { return }
    try? db.execute("DELETE FROM note_meta WHERE key = 'device'")
  }

  /// note_meta 里的一项（同步记的「写出去的是第几轮」等，NoteSyncer）。读不出来抛错（不当成没有：同步拿它认库被退回去了）
  func meta(_ key: String) throws -> String? {
    try db.query("SELECT value FROM note_meta WHERE key = ?", [key]) { $0.text(0) }.first ?? nil
  }

  /// 记下 note_meta 的一项（当场写进库）
  func setMeta(_ key: String, _ value: String) throws {
    try db.execute("INSERT OR REPLACE INTO note_meta(key, value) VALUES (?, ?)", [key, value])
  }

  /// 同步时认出库被退回去了（NoteSyncFolder.regressed：时间机器整个恢复了数据目录，本机那一格的计数比已经发出去的小）：
  /// 换一个新的电脑编号，bumping 里的每一条：**钟里去掉旧编号那一格**（那几个计数被重复用过，信不得：留着的话发出去的那版
  /// 会被当成它的前身、悄悄扔掉——单测抓到的），再记一笔新编号的改动（新编号那一格 +1、修订号 +1）。它们就和发出去的那几版
  /// 「各改各的」，恢复后打的字走另存那条路，两版都留下（代价：恢复之后没再改过的那几条，旧的样子也会另存一条进最近删除）。
  /// **先把那几条落盘、再记新编号**：反过来的话新编号记上了、那几条没落下去就退出，下次恢复后打的字没有新编号的改动、
  /// 会被发出去的那版悄悄盖掉；这样落下去了编号没记上，下一轮照样认出退回去了、再换一次（多一格，不丢字）。
  /// 便签没落下去返回 false（留在内存里照常重试；这一轮先不合），新编号写不进库抛错
  @discardableResult
  func switchDevice(bumping ids: Set<String>) throws -> Bool {
    let old = deviceID
    let id = UUID().uuidString
    for index in notes.indices where ids.contains(notes[index].id) {
      notes[index].clock[old] = nil
      notes[index].clock[id, default: 0] += 1
      notes[index].revision = Note.nextRevision(after: notes[index].revision)
      unsaved.insert(notes[index].id)
    }
    guard flush() else { return false }
    try db.execute("INSERT OR REPLACE INTO note_meta(key, value) VALUES ('device', ?)", [id])
    deviceID = id
    return true
  }

  // MARK: 视图

  /// 没归档、没删的，按顺序（按代数缓存，见 views）
  var active: [Note] {
    _ = notes  // 界面看着仓库变：命中缓存时也要登记（views、generation 都不被看着）
    #if DEBUG
      viewReads += 1
    #endif
    if views.generation != generation { views = Views(generation: generation) }
    if let cached = views.active { return cached }
    let value = Self.active(in: notes)
    views.active = value
    return value
  }

  /// 归档的，最近改过的在前
  var archived: [Note] {
    _ = notes  // 界面看着仓库变：命中缓存时也要登记（views、generation 都不被看着）
    #if DEBUG
      viewReads += 1
    #endif
    if views.generation != generation { views = Views(generation: generation) }
    if let cached = views.archived { return cached }
    let value = Self.archived(in: notes)
    views.archived = value
    return value
  }

  /// 「最近删除」里的，刚删的在前
  var trashed: [Note] {
    _ = notes  // 界面看着仓库变：命中缓存时也要登记（views、generation 都不被看着）
    #if DEBUG
      viewReads += 1
    #endif
    if views.generation != generation { views = Views(generation: generation) }
    if let cached = views.trashed { return cached }
    let value = Self.trashed(in: notes)
    views.trashed = value
    return value
  }

  /// 现算的三个视图（不走缓存）：缓存里存的就是它们算出来的，单测拿它当对照（「存下来和现算一样」）
  static func active(in notes: [Note]) -> [Note] {
    notes.filter(\.isActive).sorted(by: precedes)
  }
  static func archived(in notes: [Note]) -> [Note] {
    notes.filter { $0.isArchived && $0.deletedAt == nil }
      .sorted { ($0.modifiedAt, $0.id) > ($1.modifiedAt, $1.id) }
  }
  static func trashed(in notes: [Note]) -> [Note] {
    notes.filter { $0.deletedAt != nil }
      .sorted { ($0.deletedAt ?? .distantPast, $0.id) > ($1.deletedAt ?? .distantPast, $1.id) }
  }

  /// 导出文件里带的：没删的全部（含归档），按顺序
  var exportable: [Note] { notes.filter { $0.deletedAt == nil }.sorted(by: Self.precedes) }

  /// 正文里引用到的图片编号（含归档的、「最近删除」里的：它们都算「还被引用着」）。清理孤儿时用
  /// （NoteImageStore.purge）：一个文件没被任何便签引用满 30 天才删
  var referencedImages: Set<UUID> {
    var ids: Set<UUID> = []
    for note in notes where NoteImages.containsToken(note.body) {
      ids.formUnion(NoteImages.ids(in: note.body))
    }
    return ids
  }

  func note(_ id: String) -> Note? { notes.first { $0.id == id } }

  /// 一条便签显示用的推导结果（Note.displayTitle / preview / taskProgress：都要逐行扫正文、过 Markdown 的扫描器）
  struct Summary {
    let title: String
    let preview: String
    let progress: (done: Int, total: Int)?
  }

  /// 这条便签的推导结果，按便签缓存：列表的每一行、那叠的每张标签每次重画都要它们（300 条、正文 1–5 KB 现算一遍
  /// 约 40 ms，Debug；手测反馈第 3 批量的），标题和正文没变就不重算。比的是标题、正文本身（不是修订号：导入能带来
  /// 同一个修订号、不一样的字）——没变时两边是同一块存储，比较当场返回
  func summary(of note: Note) -> Summary {
    if let cached = summaries[note.id], cached.title == note.title, cached.body == note.body {
      return cached.summary
    }
    // 长正文正打着字：先用上次算的（自己起了标题的标题照常现算，便宜），停手再算（F4⑤）
    if let cached = summaries[note.id], deferring(note) {
      let own = !note.title.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
      return Summary(
        title: own ? note.displayTitle : cached.summary.title, preview: cached.summary.preview,
        progress: cached.summary.progress)
    }
    let summary = Summary(
      title: note.displayTitle, preview: note.preview, progress: note.taskProgress)
    summaries[note.id] = (note.title, note.body, summary)
    return summary
  }

  /// 正文超过它的便签，底下那行字数和任务进度不在打字路径上算（第四轮体检 F4⑤）：停手 settleDelay 再算
  nonisolated static let deferredBytes = 64 * 1024
  nonisolated static let settleDelay: TimeInterval = 0.3

  /// 底下那行的字数（NotesWindowModel.characterCount），按便签缓存：正文没变就是上次算的。
  /// ponytail: 正文超过 deferredBytes 时打字中先显示上次的数，停手 settleDelay 再算——1 MB 的正文算一次约 9 ms（-O，
  /// 带上万个颜色标记的约 76 ms），每个字都算就卡；要每个字都准，升级成编辑器按改动的那几行增量维护
  func characterCount(of note: Note) -> Int {
    if let cached = counts[note.id], cached.body == note.body { return cached.count }
    if let cached = counts[note.id], deferring(note) { return cached.count }
    let count = NotesWindowModel.characterCount(note.body)
    counts[note.id] = (note.body, count)
    return count
  }

  /// 这条正打着字、正文又长：推迟算，停手 settleDelay 后把它的缓存作废、settled 变一次（界面重画时现算）。
  /// 读一下 settled：调用的界面看着它
  private func deferring(_ note: Note) -> Bool {
    guard note.body.utf8.count > Self.deferredBytes else { return false }
    _ = settled
    deferred.insert(note.id)
    settleTask?.cancel()
    settleTask = Task { [weak self, wait] in
      try? await wait(Self.settleDelay)
      guard !Task.isCancelled, let self else { return }
      for id in deferred {
        counts[id] = nil
        summaries[id] = nil
      }
      deferred = []
      settled &+= 1
    }
    return true
  }

  /// 建一张卡片时看的几样（都没变就还是那张）：标题、正文、颜色、固定（标题给图钉让出一截）、Markdown 开关
  private struct WallCardKey: Equatable {
    let title: String
    let body: String
    let color: Int
    let isPinned: Bool
    let markdown: Bool

    init(_ note: Note, markdown: Bool) {
      (title, body, color, isPinned) = (note.title, note.body, note.color, note.isPinned)
      self.markdown = markdown
    }
  }

  /// 这条便签在便签墙上的卡片（NoteWallCard：卡片上的字和量好的高；建一张要排一遍字，Debug 约 1.5 ms——300 条全建
  /// 约 0.45 s，手测反馈第 6 批评审量的）。按便签缓存（同 summary：比的是字本身，没变时两边是同一块存储、当场返回）：
  /// 标题、正文、颜色、固定、Markdown 开关都没变就是上次建的。卡片顶上那张缩略图的高按**元数据**算（文件头，
  /// 主线程上读、按编号缓存）：墙的排法只看量出来的高，不等解码完
  func wallCard(of note: Note, markdown: Bool) -> NoteWallCard {
    if let card = cachedWallCard(of: note, markdown: markdown) { return card }
    let card = NoteWallCard.make(
      for: note, title: summary(of: note).title, markdown: markdown,
      sizes: { images?.pointSize(of: $0.id, ext: $0.ext) },
      url: { images?.url(for: $0.id, ext: $0.ext) })
    wallCards[note.id] = (WallCardKey(note, markdown: markdown), card)
    return card
  }

  /// 同上，建好了而且没过时才给，不建（便签墙排的时候：可见区以下的先按估计的高排）
  func cachedWallCard(of note: Note, markdown: Bool) -> NoteWallCard? {
    _ = imageArrivals  // 墙看着它：同步来的图到了，按「没图」建的卡片要重建
    guard let cached = wallCards[note.id], cached.key == WallCardKey(note, markdown: markdown)
    else { return nil }
    return cached.card
  }

  /// 同步拿下来的图到了几回（imagesArrived 加一）：便签墙排的时候、开着的正文编辑器都看着它（第三轮体检 B7）
  private(set) var imageArrivals = 0

  /// 同步把这几张图拷进了图片目录（NoteSyncer）：另一台贴的图，正文先合进来（墙当场按「没图」建了卡片、编辑器画了占位框），
  /// 图后到。引用它们的墙卡片作废，imageArrivals 变一次——墙重排、卡片出缩略图，开着的编辑器把占位框换成图
  func imagesArrived(_ ids: Set<UUID>) {
    guard !ids.isEmpty else { return }
    for note in notes where !ids.isDisjoint(with: NoteImages.ids(in: note.body)) {
      wallCards[note.id] = nil
    }
    imageArrivals &+= 1
  }

  /// 谁排在前面：order 小的；一样时（导入带来的）新建的在前，再一样按编号——顺序总是确定的。
  /// 三个视图按代数缓存（上面 views）：实测 5000 条 -O、一次窗口更新问 5 遍，现筛现排一遍 2.4 ms、几遍就 10 ms 上下，
  /// 缓存之后只第一遍算（2026-10-21 第二批调优）
  private static func precedes(_ a: Note, _ b: Note) -> Bool {
    if a.order != b.order { return a.order < b.order }
    if a.createdAt != b.createdAt { return a.createdAt > b.createdAt }
    return a.id < b.id
  }

  // MARK: 改动

  /// 新建一条，排在最前；颜色接着上一条新建的往下轮
  @discardableResult
  func create(body: String = "", title: String = "", now: Date = .now) -> Note {
    Log.notes.info("新建一条 · 共 \(notes.count + 1) 条")
    let now = Note.stamp(now)
    // 同一刻建的几条里取后加进来的那条
    let latest = notes.enumerated().max {
      ($0.element.createdAt, $0.offset) < ($1.element.createdAt, $1.offset)
    }?.element
    let note = Note(
      id: UUID().uuidString, title: Note.sanitized(title: title),
      body: Note.sanitized(text: body),
      color: latest.map { Note.nextPreset(after: $0.color) } ?? 0, createdAt: now,
      modifiedAt: now, order: top, stateChangedAt: now, orderChangedAt: now,
      clock: [deviceID: 1])
    notes.append(note)
    unsaved.insert(note.id)
    createdThisRun.insert(note.id)
    flush()
    return note
  }

  /// 「新建便签」用的那一条：没归档没删的里有本机建的空白便签（标题、正文都没有；这次运行里建的，或者版本钟里只有本机
  /// 那一格——另一台同步来的不用，它在那边可能正开着）就用它（不在最前面就挪到最前面），不然新建一条——连点几次「新建」
  /// 不会攒出一串空便签。全部便签窗口、屏幕边缘那叠（标签列下的「+」、全局动作）共用
  func blankOrNew(now: Date = .now) -> Note {
    let list = active
    let device = deviceID
    let local = { (note: Note) in
      self.createdThisRun.contains(note.id) || note.clock.keys.allSatisfy { $0 == device }
    }
    guard let blank = list.first(where: { Self.isBlank($0) && local($0) }) else {
      return create(now: now)
    }
    if blank.id != list.first?.id { move(blank.id, to: 0, now: now) }
    return note(blank.id) ?? blank
  }

  private static func isBlank(_ note: Note) -> Bool { note.title.isEmpty && note.body.isEmpty }

  /// 正文框里挂着组字的便签，过多久再看一次能不能删
  nonisolated static let composingRecheck: TimeInterval = 0.5

  /// 这几条写进同步文件夹了（NoteSyncer 一轮写成之后）
  func published(_ ids: Set<String>) { publishedThisRun.formUnion(ids) }

  /// 一条便签从界面上下来了（关掉、换走、收回；第四轮体检 E11）：晚一拍看——这次运行里新建的、标题正文都空、没归档
  /// 没删、也没开在别处（拖出来浮着、全部便签窗口里选着），就永久删掉（dropIfBlank）。晚一拍是因为「从那叠里收掉、
  /// 浮出去」「换走、又被复用」这类交接里，它先下来、再在别处开起来
  func left(_ id: String) {
    guard createdThisRun.contains(id) else { return }
    Task { [weak self] in self?.dropIfBlank(id) }
  }

  /// 这次运行里新建的空白便签（没归档没删、没开在别处）永久删掉：不进「最近删除」，走 erase——写进过同步文件夹的留墓碑
  /// （同步时告诉别的电脑，别处还留着的那份不会被合回来），没写出去过的不留（别处不可能有它）。正文框里还挂着组字的
  /// 先不删（拼音打到一半就换走 / 收起：输入法晚到的提交要落回它），过 composingRecheck 再看一次。返回这一下删没删
  @discardableResult
  func dropIfBlank(_ id: String, now: Date = .now) -> Bool {
    guard createdThisRun.contains(id), let note = note(id), note.isActive, Self.isBlank(note),
      !isOpen(id)
    else { return false }
    if isComposing(id) {
      Task { [weak self, wait] in
        try? await wait(Self.composingRecheck)
        self?.dropIfBlank(id)
      }
      return false
    }
    createdThisRun.remove(id)
    // ponytail: 墓碑只增不减（一条几十个字节，见 erased）。写出去过才留，就算每次都写出去了，一次运行里新建又丢掉的
    // 空白便签也就几条；真多了再按「文件夹里已经没人有这条」清
    erase([id], now: now, tombstones: publishedThisRun.contains(id))
    return true
  }

  /// 改正文 / 标题：打字时每个字调一次，攒着等停手再落盘
  func setBody(_ body: String, of id: String, now: Date = .now) {
    let body = Note.sanitized(text: body)
    if mutate(id, now: now, { $0.body = body }) { scheduleSave(at: now) }
  }

  func setTitle(_ title: String, of id: String, now: Date = .now) {
    let title = Note.sanitized(title: title)
    if mutate(id, now: now, { $0.title = title }) { scheduleSave(at: now) }
  }

  /// 换纸色：当场落盘。live：取色面板边拖边变的那一串，同打字攒着等停手再落（拖一下落一次盘太多）
  func setColor(_ color: Int, of id: String, now: Date = .now, live: Bool = false) {
    guard mutate(id, now: now, { $0.color = Note.clamped(color: color) }) else { return }
    if live { scheduleSave(at: now) } else { flush() }
  }

  /// 归档 / 取消归档；取消归档的排回最前。toFront 是 false 时回到原来的位置（撤销刚做的归档：归档不动顺序，
  /// 岛上的「取消归档」、全部便签窗口的 ⌘Z，第四轮体检 U6）
  func setArchived(_ archived: Bool, of id: String, now: Date = .now, toFront: Bool = true) {
    Log.notes.info(archived ? "归档一条" : "取消归档一条")
    let front = top
    update(id, now: now) { note in
      guard note.isArchived != archived else { return }
      note.isArchived = archived
      if !archived, toFront { note.order = front }
    }
  }

  func setPinned(_ pinned: Bool, of id: String, now: Date = .now) {
    update(id, now: now) { $0.isPinned = pinned }
  }

  /// 挪顺序：把一条没归档、没删的挪成 active 里的第 index 个（挪完之后的下标，越界就放两头）。只改它自己的 order
  /// （取两边中间的值）；两边挨得太近、中间取不出值时（同一处连着插五十来次，或者导入带来了一样的 order）整列重排成 0、1、2…
  func move(_ id: String, to index: Int, now: Date = .now) {
    var list = active
    guard let from = list.firstIndex(where: { $0.id == id }) else { return }
    let note = list.remove(at: from)
    let target = min(max(index, 0), list.count)
    guard target != from else { return }
    let before = target > 0 ? list[target - 1].order : nil
    let after = target < list.count ? list[target].order : nil
    let order: Double
    switch (before, after) {
    case (nil, nil): return
    case (nil, let after?): order = after - 1
    case (let before?, nil): order = before + 1
    case (let before?, let after?): order = (before + after) / 2
    }
    if let before, let after, !(before < order && order < after) {
      list.insert(note, at: target)
      for (position, item) in list.enumerated() {
        mutate(item.id, now: now) { $0.order = Double(position) }
      }
      flush()
    } else {
      update(id, now: now) { $0.order = order }
    }
  }

  /// 删除：进「最近删除」（留 trashDays 天，restore 放回），不真删
  func delete(_ id: String, now: Date = .now) {
    Log.notes.info("删一条（进最近删除）")
    update(id, now: now) { note in
      if note.deletedAt == nil { note.deletedAt = Note.stamp(now) }
    }
  }

  /// 从「最近删除」放回原处
  func restore(_ id: String, now: Date = .now) { update(id, now: now) { $0.deletedAt = nil } }

  /// 永久删除：不进「最近删除」，找不回来（留一块墓碑，同步时告诉别的电脑）
  func erase(_ id: String, now: Date = .now) { erase([id], now: now) }

  /// 清空「最近删除」：里面的全部永久删除（一个事务）。返回删了几条
  @discardableResult
  func emptyTrash(now: Date = .now) -> Int {
    let ids = Set(notes.filter { $0.deletedAt != nil }.map(\.id))
    Log.notes.info("清空最近删除：\(ids.count) 条")
    erase(ids, now: now)
    return ids.count
  }

  /// 退出前落不下去时用户怎么选
  nonisolated enum QuitChoice { case retry, quitAnyway, cancel }

  /// 退出前把攒着的改动落下去（AppDelegate.applicationShouldTerminate）。落不下去就问（ask 拿到的是原因）：再试一次 /
  /// 仍要退出 / 取消——不悄悄丢。返回能不能退：都落下去了、或者用户说仍要退出是 true，取消是 false。
  /// 没有要落的就不问
  func flushBeforeQuit(ask: (String) -> QuitChoice) -> Bool {
    while !flush() {
      switch ask(saveProblem ?? String(localized: "原因不明")) {
      case .retry: continue
      case .quitAnyway: return true
      case .cancel: return false
      }
    }
    return true
  }

  /// 「最近删除」里放了超过 trashDays 天的真删（启动后、换日时调）。返回删了几条
  @discardableResult
  func purgeExpired(now: Date = .now) -> Int {
    let cutoff = now.addingTimeInterval(-Double(Self.trashDays) * 86_400)
    let expired = notes.filter { note in note.deletedAt.map { $0 < cutoff } ?? false }
    erase(Set(expired.map(\.id)), now: now)
    return expired.count
  }

  /// tombstones 是 false：不留墓碑（这次运行里新建、从没写进同步文件夹的空白便签，dropIfBlank）
  private func erase(_ ids: Set<String>, now: Date, tombstones: Bool = true) {
    let doomed = notes.filter { ids.contains($0.id) }
    guard !doomed.isEmpty else { return }
    remove(doomed, tombstones: [:], leavesTombstones: tombstones)
    flush()
  }

  /// 从内存里拿掉这几条（落盘时从库里删），各留一块墓碑：被删那一版的钟和状态时刻（同步时压住它和它的前身，NoteSync），
  /// 再并上传进来的（同步时压住它的那块）和本机原来就有的
  private func remove(
    _ doomed: [Note], tombstones: [String: NoteSync.Tombstone], leavesTombstones: Bool = true
  ) {
    let ids = Set(doomed.map(\.id))
    notes.removeAll { ids.contains($0.id) }
    for note in doomed {
      summaries[note.id] = nil
      wallCards[note.id] = nil
      folded[note.id] = nil
      counts[note.id] = nil
      guard leavesTombstones else { continue }
      var tombstone = NoteSync.Tombstone(clock: note.clock, state: note.stateTime)
      for other in [tombstones[note.id], erased[note.id]].compactMap({ $0 }) {
        tombstone = tombstone.merged(with: other)
      }
      erased[note.id] = tombstone
      unsavedTombstones.insert(note.id)
    }
    unsaved.formUnion(ids)
  }

  /// 这条又有了（导入、同步加回来的）：墓碑拿掉
  private func revive(_ id: String) {
    guard erased[id] != nil else { return }
    erased[id] = nil
    unsavedTombstones.insert(id)
  }

  /// 排到最前用的 order：比现有的都小 1
  private var top: Double { (notes.map(\.order).min() ?? 0) - 1 }

  /// 改一条，只改内存、记成没落盘：真的变了才算——修订号 +1；标题 / 正文 / 颜色变了就把「改于」记成 now、版本钟
  /// 自己那一格 +1；归档 / 固定 / 删除变了就记 stateChangedAt、顺序变了记 orderChangedAt（都只往前走：至少比这条上一次
  /// 晚 1 毫秒——看过别的电脑同步来的再改，一定比它晚，NoteSync）。返回变没变
  @discardableResult
  private func mutate(_ id: String, now: Date = .now, _ change: (inout Note) -> Void) -> Bool {
    guard let index = notes.firstIndex(where: { $0.id == id }) else { return false }
    return mutate(at: index, now: now, change)
  }

  /// 一次改几条（全部便签窗口的多选、整批撤回导入，第四轮体检 X6）：一条条改内存（先按编号建一次下标），最后一个事务落盘——
  /// 几千条也只写一次库（评审 A7：原来一条一个事务）
  func updateAll(_ ids: [String], now: Date = .now, _ change: (inout Note) -> Void) {
    let positions = Dictionary(
      notes.indices.map { (notes[$0].id, $0) }, uniquingKeysWith: { first, _ in first })
    var changed = false
    for id in ids {
      if let index = positions[id], mutate(at: index, now: now, change) { changed = true }
    }
    if changed { flush() }
  }

  /// 永久删除一批（一个事务；最近删除里多选的「永久删除」）
  func erase(all ids: Set<String>, now: Date = .now) { erase(ids, now: now) }

  @discardableResult
  private func mutate(at index: Int, now: Date, _ change: (inout Note) -> Void) -> Bool {
    let old = notes[index]
    let id = old.id
    var note = old
    change(&note)
    guard note != old else { return false }
    if (note.title, note.body, note.color) != (old.title, old.body, old.color) {
      note.modifiedAt = Note.stamp(now)
      note.clock[deviceID, default: 0] += 1
    }
    if (note.isArchived, note.isPinned, note.deletedAt)
      != (old.isArchived, old.isPinned, old.deletedAt)
    {
      note.stateChangedAt = Note.stamp(max(now, old.stateTime.addingTimeInterval(0.001)))
    }
    if note.order != old.order {
      note.orderChangedAt = Note.stamp(max(now, old.orderTime.addingTimeInterval(0.001)))
    }
    note.revision = Note.nextRevision(after: note.revision)
    notes[index] = note
    unsaved.insert(id)
    return true
  }

  /// 改一条（不动标题、正文、颜色的那些改动）并当场落盘
  private func update(_ id: String, now: Date = .now, _ change: (inout Note) -> Void) {
    if mutate(id, now: now, change) { flush() }
  }

  // MARK: 落盘

  /// 现在就把没落盘的都写下去（一个事务）。返回成没成：不成的留着、原因记进 saveProblem，过一会儿自己再试
  /// （下一次改动、再调一次 flush 也会带上），不悄悄丢
  @discardableResult
  func flush() -> Bool {
    saveTask?.cancel()
    saveTask = nil
    retryTask?.cancel()
    retryTask = nil
    unsavedSince = nil
    guard !unsaved.isEmpty || !unsavedTombstones.isEmpty else { return true }
    do {
      try db.transaction {
        // 内存里还有的写上，已经没有的（永久删除、到期清理的）从库里删
        var gone = unsaved
        for note in notes where unsaved.contains(note.id) {
          try db.execute(Self.upsert, Self.encode(note))
          gone.remove(note.id)
        }
        for id in gone { try db.execute("DELETE FROM notes WHERE id = ?", [id]) }
        for id in unsavedTombstones {
          if let tombstone = erased[id] {
            try db.execute(
              "INSERT OR REPLACE INTO note_erased(id, clock, state_changed_at) VALUES (?, ?, ?)",
              [id, NoteSync.text(of: tombstone.clock), Note.milliseconds(tombstone.state)])
          } else {
            try db.execute("DELETE FROM note_erased WHERE id = ?", [id])
          }
        }
      }
      unsaved = []
      unsavedTombstones = []
      failures = 0
      if saveProblem != nil { saveProblem = nil }
      return true
    } catch {
      saveProblem = "\(error)"
      failures += 1
      Log.notes.error("便签没存上（留着重试）：\(Log.reason(error))")
      retryTask = after(Self.retryDelay(afterFailures: failures))
      return false
    }
  }

  /// 打字之后还要等多久落盘（纯函数）：elapsed 是这一串没落盘的改动里最早那次到现在过了多久。停手 quietDelay 就落；
  /// 一直在改时从最早那次算起不拖过 maxDelay——返回 0 = 现在就落
  nonisolated static func saveDelay(elapsed: TimeInterval) -> TimeInterval {
    max(0, min(quietDelay, maxDelay - elapsed))
  }

  /// 连着失败 count 次之后隔多久再试（纯函数）：5 秒起，每次翻倍，封顶 60 秒
  nonisolated static func retryDelay(afterFailures count: Int) -> TimeInterval {
    min(5 * pow(2, Double(min(max(count, 1), 8) - 1)), 60)
  }

  /// 排一次落盘（上一次排的作废）；到点了就当场落
  private func scheduleSave(at now: Date) {
    let since = unsavedSince ?? now
    let delay = Self.saveDelay(elapsed: now.timeIntervalSince(since))
    guard delay > 0 else {
      flush()
      return
    }
    saveTask?.cancel()
    unsavedSince = since
    saveTask = after(delay)
  }

  /// 等 delay 之后落一次盘；这期间被取消（又有新的改动、已经落过了）、仓库放手了就什么都不做
  private func after(_ delay: TimeInterval) -> Task<Void, Never> {
    Task { [weak self, wait] in
      try? await wait(delay)
      guard !Task.isCancelled else { return }
      self?.flush()
    }
  }

  // MARK: 搜索

  /// 在给的这些里搜（一般是 active / archived / trashed）：标题和正文，空白分词、每个词都要命中，不分大小写、全半角、
  /// 变音符号（分词和折叠用剪贴板搜索现成的，Search）；顺序不变，空查询原样返回。
  /// 正文折叠一遍不便宜（5000 条 -O 一遍约 1 秒），按编号把结果存下来、标题正文没变就接着用（folded，同 ClipboardStore.searchKeys）：
  /// 换搜索词、同一次更新里重画、搜着的时候在正文里打字（只有那一条的字变）都只折变过的。
  /// 正文里的图片令牌先整段去掉：搜「image」「png」或者编号里的十六进制不该命中带图的便签（F19）；
  /// 颜色的标记也去掉（第 8 批）：搜「red」「blue」不该命中只是上了色的便签
  func search(_ query: String, in notes: [Note]) -> [Note] {
    Self.matching(query, in: notes) { foldedKey(of: $0) }
  }

  /// 搜索的折叠缓存整个放掉（空闲回收：AppDelegate 真放掉关着的全部便签窗口时调）。5000 条、每条几 KB 时它和正文差不多大；
  /// 下次搜第一个字再折一遍全库（同第一次搜索）
  func dropSearchCache() { folded = [:] }

  /// 纯函数版（不走缓存的现折；单测和量测的对照）
  static func search(_ query: String, in notes: [Note]) -> [Note] {
    matching(query, in: notes) { note in
      Search.Key(
        bytes: Search.fold(
          note.title + "\n" + NoteMarkdown.strippingColors(from: NoteImages.stripping(note.body))))
    }
  }

  /// 这条便签折叠后的标题 + 正文（去图、去色），按「编号 + 标题、正文」缓存
  private func foldedKey(of note: Note) -> Search.Key {
    if let cached = folded[note.id], cached.title == note.title, cached.body == note.body {
      return cached.key
    }
    let key = Search.Key(
      bytes: Search.fold(
        note.title + "\n" + NoteMarkdown.strippingColors(from: NoteImages.stripping(note.body))))
    folded[note.id] = (note.title, note.body, key)
    return key
  }

  private static func matching(
    _ query: String, in notes: [Note], key: (Note) -> Search.Key
  ) -> [Note] {
    let tokens = Search.tokens(query).map(Search.fold)
    guard !tokens.isEmpty else { return notes }
    return notes.filter { note in
      let bytes = key(note).bytes
      return tokens.allSatisfy { Search.contains(bytes, $0) }
    }
  }

  /// 正文里第一处命中（全部便签窗口从搜索结果打开一条时标出来，第三轮体检 U3）：口径同 search——在去掉图片（令牌，或编辑器
  /// 里代替它的附件字符 U+FFFC）、颜色标记之后的字上按 Search.options 找每个词，取最靠前的一处，再换回 text 里的位置
  /// （UTF-16；夹在中间的标记算在里面）。text 是存的正文、编辑器里的字都行；没有词、只在标题里命中是 nil
  static func firstMatch(of query: String, in text: String) -> NSRange? {
    let tokens = Search.tokens(query)
    guard !tokens.isEmpty else { return nil }
    let source = text as NSString
    var images = NoteImages.matches(in: source).map(\.range)
    if text.utf16.contains(0xFFFC) {
      for index in 0..<source.length where source.character(at: index) == 0xFFFC {
        images.append(NSRange(location: index, length: 1))
      }
      images.sort { $0.location < $1.location }
    }
    // 去色在去了图的字上认（同 search：先去图、再去色）
    let (plain, toSource) = removing(images, from: source)
    let (bare, toPlain) = removing(NoteMarkdown.colorMarkers(in: plain as String), from: plain)
    guard
      let hit = tokens.map({ bare.range(of: $0, options: Search.options) })
        .filter({ $0.location != NSNotFound }).min(by: { $0.location < $1.location })
    else { return nil }
    let start = toSource(toPlain(hit.location))
    let end = toSource(toPlain(NSMaxRange(hit) - 1)) + 1
    return NSRange(location: start, length: end - start)
  }

  /// text 去掉这几段（从前到后、不重叠）之后的字，和「去掉之后的位置 → text 里的位置」
  private static func removing(_ ranges: [NSRange], from text: NSString) -> (
    NSString, (Int) -> Int
  ) {
    guard !ranges.isEmpty else { return (text, { $0 }) }
    let result = NSMutableString(string: text)
    for range in ranges.reversed() { result.deleteCharacters(in: range) }
    return (
      result,
      { offset in
        var position = offset
        for range in ranges {
          guard range.location <= position else { break }
          position += range.length
        }
        return position
      }
    )
  }

  // MARK: 导出文件

  /// 导入（设置的导出 / 导入里「便签」那一类；entries 是 SettingsArchive.read 查过的）。按编号合并：
  /// - 本机没有的加进来，文件里的时间、颜色、归档、固定、顺序、修订号都照搬（时间不晚于现在）；
  /// - 本机有的，文件里那条改得更晚才整条换成文件里的样子（修订号取两边大的再 +1），否则不动。**被换掉的那一版不丢**：
  ///   文字和文件里的不一样时，另存成一条新便签（新编号）放进「最近删除」，留 trashDays 天——导入不让任何一段本机的
  ///   文字无声消失；
  /// - 文件里「改于」比现在还晚的（那台电脑的钟快，时间信不过）：本机已有就不换，只在本机没有时加进来——不然这种文件
  ///   每导一次都赢一次；
  /// - 本机那条在「最近删除」里的不动（删了的不被导入悄悄救回来，要用就自己放回）；本机独有的不动。
  /// 一个事务落盘；没落下去时 saved 是 false（内容在内存里、留着重试）
  /// contentOnly：这几条只取内容（标题、正文、颜色），归档 / 固定 / 顺序留本机的——Markdown 导入时「改于」是按文件的
  /// 修改时间算的那几条（在别的编辑器里改过正文，文件头里的状态是导出那一刻的，第四轮体检 E18）
  @discardableResult
  func adopt(
    _ entries: [SettingsArchive.NoteEntry], contentOnly: Set<String> = [], now: Date = .now
  ) -> Adoption {
    let now = Note.stamp(now)
    var result = Adoption()
    var offsets: [String: Int] = [:]
    for (offset, note) in notes.enumerated() { offsets[note.id] = offset }
    for entry in Self.newestEntries(entries) {
      let isAhead = entry.modifiedAt > Note.milliseconds(now)
      let modified = min(Note.date(milliseconds: entry.modifiedAt), now)
      let title = Note.sanitized(title: entry.title)
      let body = Note.sanitized(text: entry.body)
      let color = entry.noteColor
      let order = entry.order.isFinite ? entry.order : 0
      guard let offset = offsets[entry.id] else {
        offsets[entry.id] = notes.count
        // 导进来的算本机的一次改动（版本钟自己那一格）：和别的电脑同步来的同一条不一样时走冲突那条路，不被悄悄盖掉。
        // 永久删过的（有墓碑）接着墓碑里的钟往上数：从 1 重新数会被别处还留着的那版当成「被盖过」、计数也重复用了
        var clock = erased[entry.id]?.clock ?? [:]
        clock[deviceID, default: 0] += 1
        notes.append(
          Note(
            id: entry.id, title: title, body: body, color: color,
            createdAt: min(Note.date(milliseconds: entry.createdAt), now), modifiedAt: modified,
            revision: min(max(entry.revision, 0), Note.maxRevision), isArchived: entry.archived,
            isPinned: entry.pinned, order: order, stateChangedAt: now, orderChangedAt: now,
            clock: clock))
        revive(entry.id)
        unsaved.insert(entry.id)
        result.added += 1
        result.addedIDs.append(entry.id)
        continue
      }
      let old = notes[offset]
      guard old.deletedAt == nil else {
        result.trashed += 1
        continue
      }
      // 标题、正文、颜色和本机的一模一样（只是「改于」晚：拷来拷去、被别的程序碰过的文件，E18）：整条不动
      guard (title, body, color) != (old.title, old.body, old.color) else { continue }
      guard !isAhead else {
        result.ahead += 1
        continue
      }
      guard modified > old.modifiedAt else {
        result.older += 1
        continue
      }
      var note = old
      note.title = title
      note.body = body
      note.color = color
      note.modifiedAt = modified
      note.revision = Note.nextRevision(after: max(old.revision, entry.revision))
      if !contentOnly.contains(entry.id) {
        note.isArchived = entry.archived
        note.isPinned = entry.pinned
        note.order = order
      }
      if (title, body, color) != (old.title, old.body, old.color) {
        note.clock[deviceID, default: 0] += 1
      }
      if (note.isArchived, note.isPinned) != (old.isArchived, old.isPinned) {
        note.stateChangedAt = Note.stamp(max(now, old.stateTime.addingTimeInterval(0.001)))
      }
      if note.order != old.order {
        note.orderChangedAt = Note.stamp(max(now, old.orderTime.addingTimeInterval(0.001)))
      }
      notes[offset] = note
      unsaved.insert(entry.id)
      result.updated += 1
      // 被换掉的那一版：有文字、而且和文件里的不一样，就留一份在「最近删除」里
      if (old.title, old.body) != (title, body), !(old.title.isEmpty && old.body.isEmpty) {
        let copy = Note(
          id: UUID().uuidString, title: old.title, body: old.body, color: old.color,
          createdAt: old.createdAt, modifiedAt: old.modifiedAt, isArchived: old.isArchived,
          isPinned: old.isPinned, order: old.order, deletedAt: now, stateChangedAt: now,
          orderChangedAt: now, clock: [deviceID: 1])
        notes.append(copy)
        unsaved.insert(copy.id)
      }
    }
    result.saved = flush()
    return result
  }

  /// 同一个编号来了几条（访达里复制一份又改了、多选了两个导出文件夹、单条导出过两次）：只留「改于」最晚的那条，
  /// 一样晚留前面那条（纯函数）。顺序照留下的那几条在原来的位置
  static func newestEntries(_ entries: [SettingsArchive.NoteEntry]) -> [SettingsArchive.NoteEntry] {
    var best: [String: Int] = [:]
    for (index, entry) in entries.enumerated() {
      if let kept = best[entry.id], entries[kept].modifiedAt >= entry.modifiedAt { continue }
      best[entry.id] = index
    }
    return entries.enumerated().filter { best[$0.element.id] == $0.offset }.map(\.element)
  }

  // MARK: 同步（便签未来计划 A；合并规则在 NoteSync，执行层在同步文件夹那几批）

  /// 把一轮合并的结果落下去（一个事务）。merges：编号 → NoteSync.merge 合出来的（这一轮没变的可以不传）；tombstones：这一轮
  /// 读到的墓碑（并好的，本机因此真删时记进本机的墓碑）。**合的时候本机那条是哪个修订号（Merge.base）对不上就跳过**：
  /// 合完到落下去之间本机又改了（打了字、删了、永久删了），不拿旧的盖它，下一轮再合。
  /// - 合出来是 nil、本机有：真删（留墓碑）；
  /// - 和本机那条不一样：换上（「改于」、钟、时刻、修订号都照合出来的——这不是本机的改动，不另 +1）；本机没有：加上，
  ///   墓碑拿掉；
  /// - 冲突里输了的那几版（copies）：本机还没有、本机和这一轮都没有它的墓碑（永久删过）的才加。
  /// 返回落没落下去（没落下去的留在内存里、照常重试）
  @discardableResult
  func applySync(
    _ merges: [String: NoteSync.Merge], tombstones: [String: NoteSync.Tombstone]
  ) -> Bool {
    var offsets: [String: Int] = [:]
    for (offset, note) in notes.enumerated() { offsets[note.id] = offset }
    var doomed: [Note] = []
    var copies: [Note] = []
    for (id, merge) in merges.sorted(by: { $0.key < $1.key }) {
      guard offsets[id].map({ notes[$0].revision }) == merge.base else { continue }
      copies += merge.copies
      guard let note = merge.note else {
        if let offset = offsets[id] { doomed.append(notes[offset]) }
        continue
      }
      if let offset = offsets[id] {
        guard notes[offset] != note else { continue }
        notes[offset] = note
      } else {
        offsets[id] = notes.count
        notes.append(note)
        revive(id)
      }
      unsaved.insert(id)
    }
    for copy in copies
    where offsets[copy.id] == nil && erased[copy.id] == nil && tombstones[copy.id] == nil {
      offsets[copy.id] = notes.count
      notes.append(copy)
      unsaved.insert(copy.id)
    }
    if !doomed.isEmpty { remove(doomed, tombstones: tombstones) }
    return flush()
  }

  // MARK: 库里的一行

  private static func encode(_ note: Note) -> [Any?] {
    [
      note.id, note.title, note.body, Note.storedPreset(of: note.color),
      Note.milliseconds(note.createdAt), Note.milliseconds(note.modifiedAt), note.revision,
      note.isArchived, note.isPinned, note.order, note.deletedAt.map(Note.milliseconds),
      Note.storedTint(of: note.color), note.stateChangedAt.map(Note.milliseconds),
      note.clock.isEmpty ? nil : NoteSync.text(of: note.clock),
      note.orderChangedAt.map(Note.milliseconds), note.revision,
    ]
  }

  /// 库文件也可能被别的东西改过：颜色、修订号夹进范围，不是有限数的顺序当 0。纸色 = color 列（预设）+ tint 列（自定义的
  /// 色值连同写入时的预设，Note.color(stored:tint:) 合起来）
  private static func decode(_ row: Database.Row) -> Note? {
    guard let id = row.text(0), let created = row.int(4), let modified = row.int(5) else {
      return nil
    }
    let order = row.double(9) ?? 0
    return Note(
      id: id, title: row.text(1) ?? "", body: row.text(2) ?? "",
      color: Note.color(
        stored: Int(clamping: row.int(3) ?? 0), tint: row.int(11).map { Int(clamping: $0) }),
      createdAt: Note.date(milliseconds: created), modifiedAt: Note.date(milliseconds: modified),
      revision: min(max(Int(clamping: row.int(6) ?? 0), 0), Note.maxRevision),
      isArchived: row.int(7) == 1, isPinned: row.int(8) == 1, order: order.isFinite ? order : 0,
      deletedAt: row.int(10).map(Note.date(milliseconds:)),
      stateChangedAt: row.int(12).map(Note.date(milliseconds:)),
      orderChangedAt: row.int(14).map(Note.date(milliseconds:)),
      clock: row.text(13).map(NoteSync.clock(text:)) ?? [:])
  }
}
