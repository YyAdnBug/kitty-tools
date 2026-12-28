// 别的程序挂上刘海岛的一件进行中的事（issue #112，2026-12-24，PLAN §10「外部的实时活动」：字段、取值、写错时怎么办都在那张表里，
// 发布后只加不改）：kittytools://activity?id=…&title=…&body=…&progress=…&state=…（Dev 版 kittytools-dev://）。
// 这里只放纯函数，配单测（ActivityLinkTests）：拆网址，和现在挂着哪些的账（几个封顶、多久没更新收掉、移除过的）。
// 谁发来的、问不问、上岛在 PublicLinks.swift；标题、说明、点了打开什么这些字段和 notify 同一套（NotifyLink）。

import Foundation

nonisolated struct ActivityLink: Equatable, Sendable {
  /// 进行中、完成、失败、收掉不出提示。不写、不认识的当进行中（以后加的取值，旧版照样挂着）
  enum State: String, Sendable {
    case running, done, failed, end
  }

  /// 同一个来源里认同一件事用：不显示、不进日志
  let id: String
  let state: State
  /// 做到哪了 0…1；nil = 说不出来，只显示在进行
  let progress: Double?
  /// 标题（空串 = 没写）、说明、点了打开什么，结束时那条提示的声音和时长
  var notice: NotifyLink

  /// id 最长多少字节（再长的整条不认：截短的话两个会撞成一个）
  static let idLimit = 128

  /// 拆网址：主机名是 activity、有合规的 id 才算；别的字段写错当没写
  init?(_ url: URL) {
    guard let fields = NotifyLink.Fields(url, host: "activity"), let id = fields.value("id"),
      !id.isEmpty, id.utf8.count <= Self.idLimit
    else { return nil }
    self.id = id
    let state = fields.value("state").flatMap { State(rawValue: $0.lowercased()) } ?? .running
    self.state = state
    progress = fields.value("progress").flatMap(Double.init).flatMap {
      $0.isFinite ? min(max($0, 0), 1) : nil
    }
    notice = NotifyLink(fields)
    notice.level = state == .failed ? .error : .success
  }

  /// 现在挂着哪些（时间由调用方给）。上限只算挂着的，移除过的不算
  struct Ledger {
    struct Entry: Equatable {
      /// 岛上那个活动的编号：不用来源和 id 拼，外面起的字别和自家的编号撞
      let key = "external:" + UUID().uuidString
      let sender: PublicLinks.Sender
      var link: ActivityLink
      var updated: Date
      /// 改过、还没放上岛
      var isStale = true
      /// 你移除过：之后的更新只记时刻、不再挂上来，直到它结束或者太久没动静
      var isRemoved = false
    }

    /// 一个来源、全部来源同时最多挂几个
    static let perSource = 3
    static let total = 5
    /// 满了时，自己的里面多久没更新的让位（秒）：脚本被中断、没发结束的那种
    static let yieldAfter = 300.0
    /// 多久没更新收掉（秒）
    static let expiry = 3600.0

    private(set) var entries: [Entry] = []

    func entry(_ id: String, from source: String) -> Entry? {
      entries.first { $0.link.id == id && $0.sender.key == source }
    }

    /// 挂上 / 更新一个。nil = 满了、没收下；不然是给它让位的那个（没有是空的）
    mutating func update(_ link: ActivityLink, from sender: PublicLinks.Sender, at now: Date)
      -> [Entry]?
    {
      if let index = entries.firstIndex(where: {
        $0.link.id == link.id && $0.sender.key == sender.key
      }) {
        if entries[index].link != link { entries[index].isStale = true }
        entries[index].link = link
        entries[index].updated = now
        return []
      }
      var yielded: [Entry] = []
      let hung = entries.filter { !$0.isRemoved }
      let own = hung.filter { $0.sender.key == sender.key }
      if own.count >= Self.perSource || hung.count >= Self.total {
        guard let oldest = own.min(by: { $0.updated < $1.updated }),
          now.timeIntervalSince(oldest.updated) > Self.yieldAfter
        else { return nil }
        yielded = remove { $0.key == oldest.key }
      }
      entries.append(Entry(sender: sender, link: link, updated: now))
      return yielded
    }

    /// 拿走合条件的，交回拿走的那些
    @discardableResult mutating func remove(where matches: (Entry) -> Bool) -> [Entry] {
      let removed = entries.filter(matches)
      entries.removeAll { entry in removed.contains { $0.key == entry.key } }
      return removed
    }

    /// 太久没更新的
    mutating func expire(at now: Date) -> [Entry] {
      remove { now.timeIntervalSince($0.updated) > Self.expiry }
    }

    /// 你点了「移除」
    mutating func dismiss(_ key: String) {
      guard let index = entries.firstIndex(where: { $0.key == key }) else { return }
      entries[index].isRemoved = true
    }

    /// 该放上岛的：改过的，和岛上没有的（刘海岛插件刚添加）。交出去就算放上了
    mutating func takeStale(missing: (String) -> Bool) -> [Entry] {
      entries.indices.compactMap { index in
        let entry = entries[index]
        guard !entry.isRemoved, entry.isStale || missing(entry.key) else { return nil }
        entries[index].isStale = false
        return entry
      }
    }
  }
}
