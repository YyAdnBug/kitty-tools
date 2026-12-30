// 别的程序挂上刘海岛的活动（issue #112）：拆网址、记账（上限、让位、过期、移除过的）、入口（授权、合并更新、结束、撤权、发送方退出）。
// 岛是摆出来的（Island(showing:…)，不建窗口），偏好是临时域，来源是编的——不碰 Dev 版的名单。

import AppKit
import Testing

@testable import KittyTools

struct ActivityLinkTests {
  private func link(_ query: String) -> ActivityLink? {
    URL(string: "kittytools://activity?" + query).flatMap(ActivityLink.init)
  }

  private static let cli = PublicLinks.Sender(
    key: PublicLinks.cliKey, name: nil, app: nil, bundleID: nil)
  private static let kettu = PublicLinks.Sender(
    key: "team:X:com.example.kettu", name: "Kettu", app: URL(filePath: "/Applications/Kettu.app"),
    bundleID: "com.example.kettu")

  // MARK: 拆网址

  @Test func parsesFields() throws {
    let full = try #require(
      link(
        "id=build-1&title=Build%20App&body=step+2&progress=0.4&state=running&openUrl=https%3A%2F%2Fa.com&bundleId=com.a.b"
      ))
    #expect(full.id == "build-1")
    #expect(full.state == .running)
    #expect(full.progress == 0.4)
    #expect(full.notice.title == "Build App")
    #expect(full.notice.body == "step 2")
    #expect(full.notice.openURL == URL(string: "https://a.com"))
    #expect(full.notice.bundleID == "com.a.b")
    let done = try #require(link("id=1&state=DONE&sound=1&duration=99"))
    #expect(done.state == .done)
    #expect(done.notice.title.isEmpty)
    #expect(done.notice.level == .success)
    #expect(done.notice.sound == .preferred)
    #expect(done.notice.duration == 30)
    #expect(link("id=1&state=failed")?.notice.level == .error)
    #expect(link("id=1&state=end")?.state == .end)
    #expect(link("id=1&state=paused")?.state == .running)
    // 语气只看 state，不看 notify 的 level
    #expect(link("id=1&state=done&level=error")?.notice.level == .success)
  }

  /// id：没有、空的、太长的整条不认（不截短）；两种网址不互认
  @Test func badIDsAreIgnored() {
    #expect(link("title=x") == nil)
    #expect(link("id=&title=x") == nil)
    #expect(link("id=%FF&title=x") == nil)
    #expect(link("id=" + String(repeating: "a", count: 128)) != nil)
    #expect(link("id=" + String(repeating: "a", count: 129)) == nil)
    // 按字节算：43 个汉字 = 129 字节
    let long = String(repeating: "%E7%8C%AB", count: 43)
    #expect(link("id=" + long) == nil)
    #expect(link("id=1&title=" + String(repeating: "x", count: 9000)) == nil)
    #expect(URL(string: "kittytools://notify?id=1&title=x").flatMap(ActivityLink.init) == nil)
    #expect(URL(string: "kittytools://activity?id=1&title=x").flatMap(NotifyLink.init) == nil)
  }

  /// 进度：不是有限的数当没写，越界的夹住
  @Test(
    arguments: [
      ("0", 0.0), ("1", 1), ("0.25", 0.25), ("-3", 0), ("60", 1), ("1e-1", 0.1),
      ("nan", nil), ("inf", nil), ("-inf", nil), ("1e999", nil), ("60%25", nil), ("half", nil),
      ("", nil), ("0,5", nil),
    ] as [(String, Double?)])
  func progressIsClamped(_ text: String, _ expected: Double?) {
    #expect(link("id=1&title=x&progress=\(text)")?.progress == expected)
  }

  // MARK: 记账

  private func running(_ id: String, _ title: String = "T") throws -> ActivityLink {
    try #require(link("id=\(id)&title=\(title)"))
  }

  @Test func ledgerKeepsSourcesApart() throws {
    var ledger = ActivityLink.Ledger()
    let now = Date.now
    #expect(ledger.update(try running("a", "one"), from: Self.cli, at: now) == [])
    #expect(ledger.update(try running("a", "two"), from: Self.kettu, at: now) == [])
    #expect(ledger.entries.count == 2)
    let key = ledger.entry("a", from: Self.cli.key)?.key
    #expect(ledger.update(try running("a", "three"), from: Self.cli, at: now) == [])
    // 更新的还是同一个活动
    #expect(ledger.entry("a", from: Self.cli.key)?.key == key)
    #expect(ledger.entry("a", from: Self.cli.key)?.link.notice.title == "three")
    #expect(ledger.entry("a", from: Self.kettu.key)?.link.notice.title == "two")
  }

  /// 满了不收新的、更新照收；自己有 5 分钟没更新的就让位，不挤别的来源的
  @Test func ledgerLimits() throws {
    var ledger = ActivityLink.Ledger()
    let start = Date.now
    for id in ["a", "b", "c"] {
      #expect(ledger.update(try running(id), from: Self.cli, at: start) == [])
    }
    #expect(ledger.update(try running("d"), from: Self.cli, at: start) == nil)
    #expect(ledger.update(try running("a"), from: Self.cli, at: start + 200) == [])
    for id in ["1", "2"] {
      #expect(ledger.update(try running(id), from: Self.kettu, at: start + 200) == [])
    }
    // 总数满了：Kettu 自己的都新，命令行的虽然旧也不挤
    #expect(ledger.update(try running("3"), from: Self.kettu, at: start + 400) == nil)
    let yielded = ledger.update(try running("d"), from: Self.cli, at: start + 400)
    #expect(yielded?.map(\.link.id) == ["b"])
    #expect(ledger.entries.count == 5)
  }

  @Test func ledgerExpiresAndRemembersRemoved() throws {
    var ledger = ActivityLink.Ledger()
    let start = Date.now
    _ = ledger.update(try running("a"), from: Self.cli, at: start)
    _ = ledger.update(try running("b"), from: Self.cli, at: start + 1800)
    #expect(ledger.takeStale { _ in false }.count == 2)
    #expect(ledger.takeStale { _ in false }.isEmpty)
    // 内容没变的更新只记时刻，不用重新放上岛；岛上没有的（插件刚添加）要补
    _ = ledger.update(try running("a"), from: Self.cli, at: start + 10)
    #expect(ledger.takeStale { _ in false }.isEmpty)
    #expect(ledger.takeStale { _ in true }.count == 2)
    #expect(ledger.expire(at: start + 3600).isEmpty)
    #expect(ledger.expire(at: start + 3611).map(\.link.id) == ["a"])
    // 移除过的：更新不再挂上来，也不占名额
    let key = try #require(ledger.entry("b", from: Self.cli.key)?.key)
    ledger.dismiss(key)
    _ = ledger.update(try running("b", "again"), from: Self.cli, at: start + 3700)
    #expect(ledger.takeStale { _ in true }.isEmpty)
    for id in ["1", "2", "3"] {
      #expect(ledger.update(try running(id), from: Self.cli, at: start + 3700) == [])
    }
  }

  // MARK: 入口

  @MainActor private final class Stage {
    let suite = TestDefaults.name("kitty-activity")
    let defaults: UserDefaults
    let island: Island
    let links: PublicLinks

    init(
      allowed: [PublicLinks.Sender] = [cli, kettu], on: Bool = true, focused: Bool = false,
      identify: @escaping (Data) -> PublicLinks.Sender? = { _ in nil }
    ) throws {
      defaults = try #require(UserDefaults(suiteName: suite))
      defaults.set(on, forKey: Prefs.externalNotices)
      PublicLinks.save(
        allowed.map {
          .init(key: $0.key, name: $0.name, path: $0.app?.path, allowed: true, lastSeen: .now)
        }, in: defaults)
      island = Island(showing: nil, geometry: .notch(width: 200, height: 32))
      links = PublicLinks(
        island: island, defaults: defaults, isFocused: { focused }, identify: identify)
    }

    func send(_ query: String, from sender: PublicLinks.Sender = cli) throws {
      links.handle(try #require(URL(string: "kittytools://activity?" + query)), from: sender)
    }

    var titles: [String] { island.activities.map(\.title) }

    /// 等到合并的那一轮放上岛（最多 20 秒：机器忙的时候定时器晚很多）
    func until(_ done: (Island) -> Bool) async throws {
      for _ in 0..<400 where !done(island) { try await Task.sleep(for: .milliseconds(50)) }
      #expect(done(island))
    }

    isolated deinit { TestDefaults.remove(suite) }
  }

  /// 开始 → 更新（合并到每秒一次、留最后一次、开始的时刻不变）→ 完成：收掉活动、出一条普通提示
  @MainActor @Test func lifecycle() async throws {
    let stage = try Stage()
    try stage.send("id=1&title=Build&progress=0.1")
    let first = try #require(stage.island.activities.first)
    #expect(first.kind == .external)
    #expect(first.trailing == .fraction(0.1))
    #expect(first.origin == Island.Origin(name: nil, key: "cli"))
    try stage.send("id=1&title=Build&progress=0.2")
    try stage.send("id=1&body=almost&progress=0.9")
    // 还没到一秒：岛上不动
    #expect(stage.island.activities.first?.trailing == .fraction(0.1))
    try await stage.until { $0.activities.first?.trailing == .fraction(0.9) }
    let last = try #require(stage.island.activities.first)
    #expect(stage.island.activities.count == 1)
    #expect(last.trailing == .fraction(0.9))
    // 标题没写沿用原来的，说明是这一次的
    #expect(last.title == "Build")
    #expect(last.detail == "almost")
    #expect(last.started == first.started)
    #expect(last.id == first.id)
    try stage.send("id=1&state=done")
    #expect(stage.island.activities.isEmpty)
    #expect(stage.island.content?.title == "Build")
    #expect(stage.island.content?.detail == nil)
    #expect(stage.island.content?.tone == .success)
    #expect(stage.island.content?.origin?.key == "cli")
  }

  /// 没有的 id：end 什么都不做；完成 / 失败照样出一条（要自己带标题）；进行中没标题不认
  @MainActor @Test func unknownIDs() throws {
    let stage = try Stage()
    try stage.send("id=x&state=end")
    try stage.send("id=x&state=done")
    try stage.send("id=x&progress=0.5")
    #expect(stage.island.content == nil)
    #expect(stage.island.activities.isEmpty)
    try stage.send("id=x&state=failed&title=Deploy&body=exit%201")
    #expect(stage.island.content?.title == "Deploy")
    #expect(stage.island.content?.tone == .error)
  }

  /// 同一个 id 不同来源互不影响：命令行结束不了 Kettu 的
  @MainActor @Test func sourcesDoNotTouchEachOther() async throws {
    let stage = try Stage()
    try stage.send("id=1&title=A", from: Self.kettu)
    try stage.send("id=1&state=end")
    #expect(stage.titles == ["A"])
    try stage.send("id=1&title=B")
    try await stage.until { $0.activities.count == 2 }
    #expect(Set(stage.titles) == ["A", "B"])
    try stage.send("id=1&state=end", from: Self.kettu)
    #expect(stage.titles == ["B"])
    #expect(stage.island.content == nil)
  }

  /// 撤权：关总开关、设置里关掉 / 移除来源、卡片上「不再接收」、发送的 App 退出
  @MainActor @Test func revoking() throws {
    var stage = try Stage()
    try stage.send("id=1&title=A", from: Self.kettu)
    stage.links.defaultsChanged()
    #expect(stage.titles == ["A"])
    stage.defaults.set(false, forKey: Prefs.externalNotices)
    stage.links.defaultsChanged()
    #expect(stage.titles.isEmpty)

    stage = try Stage()
    try stage.send("id=1&title=A", from: Self.kettu)
    PublicLinks.save([], in: stage.defaults)
    stage.links.defaultsChanged()
    #expect(stage.titles.isEmpty)

    stage = try Stage()
    try stage.send("id=1&title=A", from: Self.kettu)
    stage.island.expandWing(stage.island.activity)
    #expect(stage.island.content?.origin?.name == "Kettu")
    stage.links.setAllowed(Self.kettu.key, false)
    #expect(stage.titles.isEmpty)
    #expect(stage.island.content == nil)
    try stage.send("id=1&title=A", from: Self.kettu)
    #expect(stage.titles.isEmpty)

    stage = try Stage()
    try stage.send("id=1&title=A", from: Self.kettu)
    stage.links.senderQuit("/Applications/Other.app")
    #expect(stage.titles == ["A"])
    stage.links.senderQuit("/Applications/Kettu.app")
    #expect(stage.titles.isEmpty)
  }

  /// 岛上还没换上的更新（一秒合并一次）等着时收掉了：到点那一轮不再把它连同图标挂回来（issue #125）。
  /// 一起等着的另一个来源那件挂上了 = 那一轮已经放过了
  @MainActor @Test(arguments: ["end", "done", "removed", "revoked", "quit"])
  func lateUpdatesStayDown(_ way: String) async throws {
    let stage = try Stage()
    try stage.send("id=1&title=A&progress=0.1", from: Self.kettu)
    let shown = try #require(stage.island.activities.first)
    #expect(shown.icon != nil && shown.mark == .icon(progress: 0.1))
    try stage.send("id=1&title=A&progress=0.2", from: Self.kettu)
    try stage.send("id=2&title=B")
    #expect(stage.island.activities.map(\.mark) == [.icon(progress: 0.1)])
    switch way {
    case "end", "done": try stage.send("id=1&state=\(way)", from: Self.kettu)
    case "removed": try #require(shown.actions.last).run()
    case "revoked": stage.links.setAllowed(Self.kettu.key, false)
    default: stage.links.senderQuit("/Applications/Kettu.app")
    }
    #expect(stage.titles.isEmpty)
    try await stage.until { !$0.activities.isEmpty }
    #expect(stage.titles == ["B"])
    #expect(stage.island.activities.map(\.mark) == [.symbol])
  }

  /// 同一个来源每次更新给的是同一张图标：不重新取、不重新解码
  @MainActor @Test func iconIsReused() async throws {
    let stage = try Stage()
    try stage.send("id=1&title=A&progress=0.1", from: Self.kettu)
    let icon = try #require(stage.island.activities.first?.icon)
    try stage.send("id=1&title=A", from: Self.kettu)
    try await stage.until { $0.activities.first?.mark == .icon(progress: nil) }
    #expect(stage.island.activities.first?.icon === icon)
  }

  /// 卡片上的按钮：没带网址只有「移除」；移除之后更新不再挂上来，完成的提示照出
  @MainActor @Test func removing() async throws {
    let stage = try Stage()
    try stage.send("id=1&title=A&progress=0.1&openUrl=https%3A%2F%2Fgithub.com")
    let shown = try #require(stage.island.activities.first)
    #expect(shown.actions.map(\.opens) == [true, false])
    shown.actions[1].run()
    #expect(stage.titles.isEmpty)
    // 移除过的不再挂上来；一起发的另一件挂上了 = 这一轮已经放过了
    try stage.send("id=1&title=A&progress=0.2")
    try stage.send("id=2&title=B")
    try await stage.until { !$0.activities.isEmpty }
    #expect(stage.titles == ["B"])
    try stage.send("id=1&state=done")
    #expect(stage.island.content?.title == "A")
  }

  /// 没问过的来源先问；同一件事的更新不重复问；允许后挂上最后发来的那条。关着时什么都不做
  @MainActor @Test func asksOnce() throws {
    let off = try Stage(allowed: [], on: false)
    try off.send("id=1&title=A")
    #expect(off.island.content == nil)

    let stage = try Stage(allowed: [])
    // 收掉一件没挂过的事不值得问
    try stage.send("id=0&state=end")
    #expect(stage.island.content == nil)
    try stage.send("id=1&title=A&progress=0.1")
    let question = try #require(stage.island.content)
    #expect(question.isPinned)
    #expect(stage.titles.isEmpty)
    // 你点了 × 收起它：之后的更新不再问
    stage.island.dismiss()
    try stage.send("id=1&title=A&progress=0.2")
    #expect(stage.island.content == nil)
    // 另一件事照样问，点允许挂上最后那条
    try stage.send("id=2&title=B&progress=0.1")
    #expect(stage.island.content == question)
    try stage.send("id=2&progress=0.7")
    let allow = try #require(stage.island.actions.first)
    stage.island.dismiss()
    allow.run()
    #expect(stage.titles == ["B"])
    #expect(stage.island.activities.first?.trailing == .fraction(0.7))
  }

  /// 没点、事情完了：同一个 id 下次再来照样问（脚本常用固定的 id）
  @MainActor @Test func asksAgainNextTime() throws {
    let stage = try Stage(allowed: [])
    for _ in 0..<2 {
      try stage.send("id=1&title=A")
      #expect(stage.island.content?.isPinned == true)
      stage.island.dismiss()
      try stage.send("id=1&title=A&progress=0.5")
      #expect(stage.island.content == nil)
      try stage.send("id=1&state=end")
      #expect(stage.island.content == nil)
    }
  }

  /// 专注模式开着：进行中的照挂（不出声、不弹），完成的只记进最近的提示；没问过的来源先不问
  @MainActor @Test func focusMode() throws {
    let stage = try Stage(focused: true)
    try stage.send("id=1&title=A")
    #expect(stage.titles == ["A"])
    try stage.send("id=1&state=done")
    #expect(stage.titles.isEmpty)
    #expect(stage.island.content == nil)
    #expect(stage.island.history.first?.content.title == "A")

    let unknown = try Stage(allowed: [], focused: true)
    try unknown.send("id=1&title=A")
    #expect(unknown.island.content == nil)
  }

  /// 按到的先后办：发送方一时认不出的「进行中」等着，后到、当场认得出的「完成」排在它后面——反过来活动会一直挂着
  @MainActor @Test func arrivalOrder() async throws {
    var misses = 0
    let stage = try Stage(identify: { token in
      if token == Data([1]), misses < 3 {
        misses += 1
        return nil
      }
      return Self.cli
    })
    stage.links.ready()
    for (token, query) in [(1, "id=1&title=A&progress=0.5"), (2, "id=1&state=done&body=ok")] {
      stage.links.arrive(
        [try #require(URL(string: "kittytools://activity?" + query))],
        token: Data([UInt8(token)]))
    }
    #expect(stage.island.content == nil)
    try await stage.until { $0.content != nil }
    #expect(misses == 3)
    #expect(stage.titles.isEmpty)
    // 标题是从前一条沿用的：说明「进行中」确实先办了
    #expect(stage.island.content?.title == "A")
    #expect(stage.island.content?.detail == "ok")
  }

  /// 浏览器打开的不理
  @MainActor @Test func browsersAreIgnored() throws {
    let safari = PublicLinks.Sender(
      key: "app:com.apple.Safari", name: "Safari", app: URL(filePath: "/Applications/Safari.app"),
      bundleID: "com.apple.Safari")
    let stage = try Stage(allowed: [safari])
    try stage.send("id=1&title=A", from: safari)
    #expect(stage.titles.isEmpty)
  }

  /// 不挤内置的：录制、长任务、日程、到点的提醒排在它前面；它的卡片开着时别的外来提示先等着
  @MainActor @Test func builtInActivitiesComeFirst() throws {
    let stage = try Stage()
    try stage.send("id=1&title=A")
    let external = try #require(stage.island.activities.first)
    for kind in [Island.Activity.Kind.record, .progress, .event, .heldReminder] {
      let mine = Island.Activity(
        id: "x", kind: kind, title: "x", symbol: "circle", started: .distantPast)
      #expect(Island.Activity.top([mine, external])?.id == "x")
    }
    for kind in [Island.Activity.Kind.awake, .reminder, .media, .focus] {
      let mine = Island.Activity(id: "x", kind: kind, title: "x", symbol: "circle")
      #expect(Island.Activity.top([mine, external])?.id == external.id)
    }
    // 普通提示不收掉它，它也不拦外来的提示；卡片开着（有「移除」）时拦
    stage.island.show("已保存")
    #expect(stage.titles == ["A"])
    stage.island.dismiss()
    #expect(!stage.island.holdsOutside)
    stage.island.expandWing(stage.island.activity)
    #expect(stage.island.holdsOutside)
  }

  /// 刘海岛插件没添加：进行中的不挂，完成的提示照出（标题还记得）；添加回来把还在跑的补上
  @MainActor @Test func withoutIslandPlugin() throws {
    let stage = try Stage()
    stage.island.hasExtras = false
    try stage.send("id=1&title=A&progress=0.5")
    try stage.send("id=2&title=B")
    #expect(stage.titles.isEmpty)
    try stage.send("id=1&state=done")
    #expect(stage.island.content?.title == "A")
    stage.island.hasExtras = true
    stage.links.defaultsChanged()
    #expect(stage.titles == ["B"])
  }
}
