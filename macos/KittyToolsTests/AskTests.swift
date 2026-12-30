// 别的程序带按钮问你一句（issue #113）：单独授权、上岛、排队、撤权、过期、交回（PublicLinks+Ask），和通道（AskSocket：真的套接字，
// 两头都在测试宿主里）。岛是摆出来的（Island(showing:…)，不建窗口），偏好是临时域，来源是编的——不碰 Dev 版的名单和数据目录。
// 守住的一条：不管出什么事，都不能变成「点了某个按钮」，而且只交一次。

import AppKit
import Testing

@testable import KittyTools

struct AskTests {
  private static let cli = PublicLinks.Sender(
    key: PublicLinks.cliKey, name: nil, app: nil, bundleID: nil)
  private static let kettu = PublicLinks.Sender(
    key: "team:X:com.example.kettu", name: "Kettu", app: URL(filePath: "/Applications/Kettu.app"),
    bundleID: "com.example.kettu")

  /// 这会儿系统是什么样
  @MainActor private final class Mood {
    var isFocused = false
    var isAwake = true
  }

  @MainActor private final class Stage {
    let suite = TestDefaults.name("kitty-ask")
    let defaults: UserDefaults
    let island: Island
    let links: PublicLinks
    /// 各问收到的回答（按问的先后）
    var answers: [[AskWire.Answer]] = []
    let mood = Mood()
    /// 等着的那一头还在不在、交不交得出去
    var isAlive = true
    var delivers = true

    /// known：名单里 Kettu 的样子（nil = 不在名单里）
    init(allowed: Bool? = true, asks: Bool? = true, on: Bool = true) throws {
      defaults = try #require(UserDefaults(suiteName: suite))
      defaults.set(on, forKey: Prefs.externalNotices)
      if let allowed {
        PublicLinks.save(
          [kettu, cli].map {
            .init(
              key: $0.key, name: $0.name, path: $0.app?.path, allowed: allowed, asks: asks,
              lastSeen: .now)
          }, in: defaults)
      }
      island = Island(showing: nil, geometry: .notch(width: 200, height: 32))
      links = PublicLinks(
        island: island, defaults: defaults, isFocused: { [mood] in mood.isFocused },
        isAwake: { [mood] in mood.isAwake }, identify: { _ in nil })
    }

    /// 问一句，给出第几问
    @discardableResult func ask(
      _ title: String = "运行吗？", from sender: PublicLinks.Sender = kettu, timeout: Int = 600
    ) -> Int {
      let index = answers.count
      answers.append([])
      links.receive(
        AskWire(title: title, body: "git push", buttons: ["允许", "拒绝"], timeout: timeout),
        from: sender, isAlive: { [weak self] in self?.isAlive ?? false },
        reply: { [weak self] in
          self?.answers[index].append($0)
          return self?.delivers ?? false
        })
      return index
    }

    /// 当成已经出来好一会儿了（不真的等：全量并行跑时一等可能就是几十秒）
    func settle() { island.changedAt = .now - .seconds(2) }

    /// 答 Kitty 自己问的那条（允许 / 不允许）：真的点一下，岛先收起再跑
    func answerPrompt(_ index: Int) {
      island.perform(island.actions[index], checked: false)
    }

    var question: Island.Question? { island.content?.question }
    var source: PublicLinks.Source? { links.source(kettu.key) }

    /// 等到（最多 20 秒：机器忙的时候定时器晚很多）
    func until(_ done: () -> Bool) async throws {
      for _ in 0..<400 where !done() { try await Task.sleep(for: .milliseconds(50)) }
      #expect(done())
    }

    isolated deinit { TestDefaults.remove(suite) }
  }

  // MARK: 问、点、交回

  @MainActor @Test func answersOnce() throws {
    let stage = try Stage()
    stage.ask()
    #expect(stage.question?.title == "运行吗？" && stage.question?.body == "git push")
    #expect(stage.island.content?.origin?.key == Self.kettu.key)
    #expect(stage.island.actions.map(\.title) == ["允许", "拒绝"])
    // 点岛本身不算选
    #expect(stage.island.actions.map(\.opens) == [false, false])
    let actions = stage.island.actions
    actions[1].run()
    #expect(stage.answers == [[.button(1)]])
    #expect(
      stage.island.content == nil && stage.island.pinOwner == nil && stage.links.questions.isEmpty)
    // 连点别的、再点一次：都找不到它了
    actions[0].run()
    actions[1].run()
    stage.links.tend()
    #expect(stage.answers == [[.button(1)]])
    // 记进最近的提示：问的那句 + 点了哪个；没点之前不记
    #expect(stage.island.history.count == 1)
    #expect(stage.island.history.first?.content.title == "运行吗？")
    #expect(stage.island.history.first?.content.question == nil)
  }

  /// 刚出来 1 秒之内点的、键盘按的都不算；过了才算
  @MainActor @Test func firstSecondDoesNotCount() throws {
    let stage = try Stage()
    stage.ask()
    stage.island.perform(stage.island.actions[0])
    stage.island.perform(stage.island.actions[0], checked: false)
    #expect(stage.answers == [[]] && stage.question != nil)
    stage.settle()
    stage.island.perform(stage.island.actions[0])
    #expect(stage.answers == [[.button(0)]])
  }

  @MainActor @Test func closing() throws {
    let stage = try Stage()
    stage.ask()
    stage.settle()
    stage.island.close()
    #expect(stage.answers == [[.none(.closed)]] && stage.island.content == nil)
    stage.ask()
    stage.island.swipeAway()
    #expect(stage.answers.last == [.none(.closed)] && stage.island.pinOwner == nil)
  }

  /// 点下去的那一刻再核一遍：过期了、撤了（还没轮到看偏好变化）、锁了、那一头没了，都不是「点了」
  @MainActor @Test func checksAgainOnClick() async throws {
    var stage = try Stage()
    stage.ask(timeout: 1)
    let late = stage.island.actions
    try await Task.sleep(for: .milliseconds(1100))
    late[0].run()
    #expect(stage.answers == [[.none(.timeout)]])

    stage = try Stage()
    stage.ask()
    stage.defaults.set(false, forKey: Prefs.externalNotices)
    stage.island.actions[0].run()
    #expect(stage.answers == [[.none(.blocked)]])

    stage = try Stage()
    stage.ask()
    PublicLinks.save([], in: stage.defaults)
    stage.island.actions[0].run()
    #expect(stage.answers == [[.none(.blocked)]])

    stage = try Stage()
    stage.ask()
    stage.mood.isAwake = false
    stage.island.actions[0].run()
    #expect(stage.answers == [[.none(.unavailable)]])

    // 那一头已经断开、断开的事件还没到：什么都不交，也不记
    stage = try Stage()
    stage.ask()
    stage.isAlive = false
    stage.island.actions[0].run()
    #expect(stage.answers == [[]] && stage.links.questions.isEmpty)
    #expect(stage.island.history.isEmpty && stage.island.content == nil)

    // 没交出去：最近的提示里不能写点了
    stage = try Stage()
    stage.delivers = false
    stage.ask()
    stage.island.actions[0].run()
    #expect(stage.island.history.first?.content.detail == String(localized: "没有选择"))
  }

  // MARK: 单独授权

  /// 头一次来的：问一次能不能带按钮；允许了两样都记上、接着就出那一问
  @MainActor @Test func asksForButtonsFirst() throws {
    let stage = try Stage(allowed: nil)
    stage.ask()
    #expect(stage.question == nil && stage.island.content?.isPinned == true)
    // 图标是 Kitty 的、下面没有来源行：和它问的那张分得开
    #expect(stage.island.content?.origin == nil)
    #expect(stage.island.content?.leading == .source(NSApp.applicationIconImage))
    stage.answerPrompt(0)
    #expect(stage.source?.allowed == true && stage.source?.asks == true)
    stage.links.tend()
    #expect(stage.question != nil)
    stage.island.actions[0].run()
    #expect(stage.answers == [[.button(0)]])
  }

  @MainActor @Test func denyingButtons() throws {
    // 头一次来的：两样都不允许
    var stage = try Stage(allowed: nil)
    stage.ask()
    stage.answerPrompt(1)
    #expect(stage.answers == [[.none(.blocked)]])
    #expect(stage.source?.allowed == false && stage.source?.asks == false)
    // 以前允许过显示提示的：只关掉按钮，提示照收
    stage = try Stage(asks: nil)
    stage.ask()
    #expect(stage.question == nil)
    stage.answerPrompt(1)
    #expect(stage.source?.allowed == true && stage.source?.asks == false)
    stage.links.handle(try #require(URL(string: "kittytools://notify?title=Hi")), from: Self.kettu)
    #expect(stage.island.content?.title == "Hi")
    // 不再问、当场回掉
    stage.ask()
    #expect(stage.answers == [[.none(.blocked)], [.none(.blocked)]])
  }

  /// 允许显示提示 ≠ 允许带按钮：先问前一样，再问后一样
  @MainActor @Test func noticeAnswerIsNotButtonAnswer() throws {
    let stage = try Stage(allowed: nil)
    stage.links.handle(try #require(URL(string: "kittytools://notify?title=Hi")), from: Self.kettu)
    let first = stage.island.content
    stage.ask()
    // 正问着「想显示提示」：等着
    #expect(stage.island.content == first && stage.answers == [[]])
    stage.answerPrompt(0)
    #expect(stage.source?.allowed == true && stage.source?.asks == nil)
    // 提示不许丢，问题也还没有答案
    #expect(stage.answers == [[]] && stage.links.questions.count == 1)
    #expect(stage.question == nil)
  }

  /// 问允不允许的那条被关掉：这个来源排着的都没有选择，名单里什么都不记，下次再问
  @MainActor @Test func dismissedPrompt() throws {
    let stage = try Stage(asks: nil)
    stage.ask()
    stage.ask("第二句")
    stage.island.dismiss()
    stage.links.tend()
    #expect(stage.answers == [[.none(.closed)], [.none(.closed)]])
    #expect(stage.source?.asks == nil)
    stage.ask()
    #expect(stage.island.content?.isPinned == true && stage.question == nil)
  }

  // MARK: 不问的时候、排队

  @MainActor @Test func refusedOnArrival() throws {
    var stage = try Stage(on: false)
    stage.ask()
    #expect(stage.answers == [[.none(.unavailable)]])
    stage = try Stage(allowed: false)
    stage.ask()
    #expect(stage.answers == [[.none(.blocked)]])
    stage = try Stage()
    stage.mood.isAwake = false
    stage.ask()
    #expect(stage.answers == [[.none(.unavailable)]] && stage.island.history.isEmpty)
    // 专注模式：不弹，记进最近的提示
    stage.mood.isAwake = true
    stage.mood.isFocused = true
    stage.ask()
    #expect(stage.answers.last == [.none(.unavailable)] && stage.island.content == nil)
    #expect(stage.island.history.count == 1)
    // 卡片放不下的
    stage.mood.isFocused = false
    stage.ask(String(repeating: "\u{FDFD}", count: AskWire.titleLimit * 2))
    #expect(stage.answers.last == [.none(.unavailable)] && stage.question == nil)
  }

  /// 专注模式、锁屏在问着的时候才来：已经出来的专注模式不收，锁屏收
  @MainActor @Test func lockedWhileAsking() throws {
    let stage = try Stage()
    stage.ask()
    stage.mood.isFocused = true
    stage.links.tend()
    #expect(stage.answers == [[]] && stage.question != nil)
    stage.mood.isAwake = false
    stage.links.tend()
    #expect(stage.answers == [[.none(.unavailable)]] && stage.island.content == nil)
  }

  /// 一次一张，按先后；最多 3 问，再来的当场回 busy
  @MainActor @Test func queue() async throws {
    let stage = try Stage()
    for title in ["一", "二", "三", "四"] { stage.ask(title) }
    #expect(stage.answers == [[], [], [], [.none(.busy)]])
    #expect(stage.question?.title == "一")
    stage.island.actions[0].run()
    #expect(stage.question == nil)
    try await stage.until { stage.question?.title == "二" }
    // 中间那一头不等了：跳过它
    stage.links.abandon(stage.links.questions[1].id)
    stage.island.actions[1].run()
    #expect(stage.answers == [[.button(0)], [.button(1)], [], [.none(.busy)]])
    #expect(stage.links.questions.isEmpty)
  }

  /// 一模一样的两句也是两张卡：上一张的点击落不到下一张上，下一张照样有自己的 1 秒
  @MainActor @Test func sameWordsTwice() throws {
    let stage = try Stage()
    stage.ask()
    stage.ask()
    let first = stage.question?.id
    let old = stage.island.actions
    old[0].run()
    stage.links.tend()
    #expect(stage.question != nil && stage.question?.id != first)
    old[0].run()
    stage.island.perform(stage.island.actions[0])
    #expect(stage.answers == [[.button(0)], []])
  }

  @MainActor @Test func tooManyAsks() throws {
    let stage = try Stage()
    for _ in 0..<NotifyLink.Throttle.burst {
      stage.ask()
      stage.island.actions[1].run()
    }
    stage.ask()
    #expect(stage.answers.last == [.none(.busy)])
    // 只停带按钮的：普通提示另外数
    stage.links.handle(try #require(URL(string: "kittytools://notify?title=Hi")), from: Self.kettu)
    #expect(stage.island.content?.title == "Hi")
    // 别的来源不受影响
    stage.island.dismiss()
    stage.ask(from: Self.cli)
    #expect(stage.answers.last == [])
  }

  /// 提醒来了整个让出去，处理完再挂上（换一次、重新数 1 秒）；岛上有进行中的先排着；快到点的不拿出来
  @MainActor @Test func yieldsToOwnThings() async throws {
    let stage = try Stage()
    stage.ask()
    stage.island.pin(
      "喝水", detail: nil, symbol: "alarm.fill", actions: [], owner: ReminderCenter.pinOwner,
      onClose: {})
    #expect(stage.island.content?.title == "喝水")
    stage.links.tend()
    #expect(stage.island.pinOwner == ReminderCenter.pinOwner && stage.answers == [[]])
    stage.island.unpin(owner: ReminderCenter.pinOwner)
    stage.links.tend()
    #expect(stage.question != nil)
    stage.island.perform(stage.island.actions[0])
    #expect(stage.answers == [[]])
    stage.island.actions[0].run()
    #expect(stage.answers == [[.button(0)]])

    let busy = try Stage()
    busy.island.show("正在压缩", tone: .progress)
    busy.ask(timeout: 2)
    #expect(busy.question == nil && busy.answers == [[]])
    try await busy.until { busy.answers == [[.none(.timeout)]] }
  }

  /// 问着时来的普通提示先显示、收起后换回来；别的程序的提示等它完了再出
  @MainActor @Test func noticesWhileAsking() async throws {
    let stage = try Stage()
    stage.ask()
    stage.links.handle(try #require(URL(string: "kittytools://notify?title=Hi")), from: Self.cli)
    #expect(stage.question != nil)
    stage.island.show("已拷贝")
    #expect(stage.question == nil)
    stage.island.dismiss()
    #expect(stage.question != nil)
    // 看最近的提示：岛上只露几秒，全量并行跑时两次查看之间能隔几十秒
    let hasShown = { stage.island.history.contains { $0.content.title == "Hi" } }
    #expect(!hasShown())
    stage.island.actions[0].run()
    #expect(stage.answers == [[.button(0)]])
    try await stage.until(hasShown)
  }

  /// 正问着的那个程序又发来提示（Claude Code 等你几秒就发一条「需要你确认」）：只记进最近的提示，点完也不再弹出来
  @MainActor @Test func ownNoticesWhileAskingStayQuiet() throws {
    let stage = try Stage()
    stage.ask(from: Self.cli)
    stage.links.handle(try #require(URL(string: "kittytools://notify?title=Hi")), from: Self.cli)
    #expect(stage.question != nil)
    #expect(stage.island.history.map(\.content.title) == ["Hi"])
    stage.island.actions[0].run()
    #expect(stage.answers == [[.button(0)]] && stage.island.content == nil)
  }

  // MARK: 撤权、过期

  @MainActor @Test func revoking() async throws {
    var stage = try Stage()
    stage.ask()
    stage.ask("第二句")
    stage.defaults.set(false, forKey: Prefs.externalNotices)
    stage.links.defaultsChanged()
    #expect(stage.answers == [[.none(.blocked)], [.none(.blocked)]] && stage.island.content == nil)
    // 设置里移除：已经出来的收掉
    stage = try Stage()
    stage.ask()
    PublicLinks.save([], in: stage.defaults)
    stage.links.defaultsChanged()
    #expect(stage.answers == [[.none(.blocked)]] && stage.island.content == nil)
    // 只关「能带按钮」
    stage = try Stage()
    stage.ask()
    var sources = PublicLinks.sources(in: stage.defaults)
    for index in sources.indices { sources[index].asks = false }
    PublicLinks.save(sources, in: stage.defaults)
    stage.links.defaultsChanged()
    #expect(stage.answers == [[.none(.blocked)]])
    // 卡片上的「不再接收」
    stage = try Stage()
    stage.ask()
    stage.settle()
    stage.island.muteOrigin()
    #expect(stage.answers == [[.none(.blocked)]] && stage.island.content == nil)
    #expect(stage.source?.allowed == false && stage.source?.asks == true)
    // 来源的 App 退出：只收它的
    stage = try Stage()
    stage.ask()
    stage.ask(from: Self.cli)
    stage.links.senderQuit("/Applications/Kettu.app")
    stage.links.tend()
    #expect(stage.answers == [[.none(.blocked)], []] && stage.question != nil)
    // 小工具没了
    let id = try #require(stage.links.questions.first?.id)
    stage.links.abandon(id)
    #expect(stage.answers == [[.none(.blocked)], []] && stage.island.content == nil)
  }

  @MainActor @Test func expires() async throws {
    let stage = try Stage()
    stage.ask(timeout: 1)
    try await stage.until { stage.answers == [[.none(.timeout)]] }
    #expect(stage.island.content == nil && stage.links.questions.isEmpty)
  }

  /// 名单加了一项「能带按钮」：以前存下的照样读得出来（= 没问过）
  @Test func oldSourcesDecode() throws {
    let old = Data(#"[{"key":"cli","allowed":true,"lastSeen":0}]"#.utf8)
    let source = try #require(PublicLinks.decode(old).first)
    #expect(source.allowed && source.asks == nil)
  }

  @MainActor @Test func buttonRows() {
    #expect(Island.fitsRow(["允许一次", "这次会话都允许", "拒绝"]))
    #expect(!Island.fitsRow(Array(repeating: String(repeating: "字", count: 12), count: 3)))
  }

  /// 写满上限的中文放得下；一个字符就占几十个字宽的、满篇表情放不下（会把按钮挤出窗口）
  @MainActor @Test func cardRoom() {
    let title = String(repeating: "这", count: AskWire.titleLimit)
    let lines = String(repeating: "一\n", count: AskWire.bodyLines - 1)
    func body(_ character: String) -> String {
      lines + String(repeating: character, count: AskWire.bodyLimit - lines.count)
    }
    #expect(Island.fitsCard("运行吗？", nil))
    #expect(Island.fitsCard(title, body("说")) && Island.fitsCard(title, body("W")))
    #expect(!Island.fitsCard(title, body("\u{FDFD}")) && !Island.fitsCard(title, body("😀")))
  }
}

/// 通道：真的套接字，听的和连的都在测试宿主里（连上、写一行都不用等对面，读的时候一边等一边让主线程转）
struct AskSocketTests {
  @MainActor private final class Line {
    let path = FileManager.default.temporaryDirectory
      .appending(path: "k\(UInt32.random(in: 0...UInt32.max)).sock").path
    var trusted = true
    var received: [AskWire] = []
    var tokens: [Data] = []
    var peers: [AskPeer] = []
    var socket: AskSocket!

    init() {
      socket = AskSocket(
        path: path, trusts: { [unowned self] _ in trusted },
        receive: { [unowned self] wire, token, peer in
          received.append(wire)
          tokens.append(token)
          peers.append(peer)
        })
      socket.start()
    }

    func connect() throws -> Int32 {
      let fd = Darwin.socket(AF_UNIX, SOCK_STREAM, 0)
      let address = try #require(LocalPeer.address(path))
      try #require(LocalPeer.with(address) { Darwin.connect(fd, $0, $1) } == 0)
      return fd
    }

    /// 读到对面关掉为止；nil = 等了 20 秒还没关
    func readAll(_ fd: Int32) async throws -> String? {
      _ = fcntl(fd, F_SETFL, O_NONBLOCK)
      var text = Data()
      for _ in 0..<800 {
        var bytes = [UInt8](repeating: 0, count: 256)
        let count = read(fd, &bytes, bytes.count)
        if count == 0 {
          close(fd)
          return String(decoding: text, as: UTF8.self)
        }
        if count > 0 { text.append(contentsOf: bytes.prefix(count)) }
        if count < 0 { try await Task.sleep(for: .milliseconds(25)) }
      }
      return nil
    }

    func until(_ done: () -> Bool) async throws {
      for _ in 0..<800 where !done() { try await Task.sleep(for: .milliseconds(25)) }
      #expect(done())
    }
  }

  private static let wire = AskWire(title: "运行吗？", body: "a\nb", buttons: ["好"], timeout: 60)

  private func send(_ data: Data, to fd: Int32) {
    data.withUnsafeBytes { _ = write(fd, $0.baseAddress!, $0.count) }
  }

  @MainActor @Test func roundTrip() async throws {
    let line = Line()
    var info = stat()
    let found = stat(line.path, &info)
    #expect(found == 0 && info.st_mode & 0o777 == 0o600)
    let fd = try line.connect()
    let message = try #require(Self.wire.message)
    // 分两截到
    send(message.prefix(10), to: fd)
    try await Task.sleep(for: .milliseconds(100))
    #expect(line.received.isEmpty)
    send(message.dropFirst(10), to: fd)
    try await line.until { line.received == [Self.wire] }
    let peer = try #require(line.peers.first)
    #expect(peer.isAlive)
    #expect(peer.reply(.button(0)))
    // 只交一次
    #expect(!peer.reply(.button(0)) && !peer.isAlive)
    #expect(try await line.readAll(fd) == "0\n")
    // 认得出对面：这里两头都是测试宿主自己
    let token = try #require(line.tokens.first)
    #expect(PublicLinks.pid(auditToken: token) == getpid())
    let id = try #require(Bundle.main.bundleIdentifier)
    #expect(LocalPeer.signed(auditToken: token, as: id))
    #expect(!LocalPeer.signed(auditToken: token, as: id + ".ask"))
  }

  /// 不是自家小工具的：一个字都不收，当场断开
  @MainActor @Test func strangersAreHungUp() async throws {
    let line = Line()
    line.trusted = false
    let fd = try line.connect()
    #expect(try await line.readAll(fd) == "")
    #expect(line.received.isEmpty)
  }

  @MainActor @Test func badMessages() async throws {
    let line = Line()
    var fd = try line.connect()
    send(Data("{\"title\":\"x\"}\n".utf8), to: fd)
    #expect(try await line.readAll(fd) == "unavailable\n")
    // 一直没有换行：到上限就断（分两截写：一次写满了缓冲会卡住这边，而读的也是这个线程）
    fd = try line.connect()
    send(Data(repeating: 0x20, count: AskWire.maxMessage / 2), to: fd)
    try await Task.sleep(for: .milliseconds(200))
    send(Data(repeating: 0x20, count: AskWire.maxMessage / 2), to: fd)
    #expect(try await line.readAll(fd) == "")
    #expect(line.received.isEmpty)
  }

  /// 等着的那一头断开：当场知道
  @MainActor @Test func noticesHangUp() async throws {
    let line = Line()
    let fd = try line.connect()
    send(try #require(Self.wire.message), to: fd)
    try await line.until { !line.peers.isEmpty }
    var gone = false
    let peer = line.peers[0]
    peer.onGone = { gone = true }
    close(fd)
    // 断开的事件还没轮到，当场问也知道
    #expect(!peer.isAlive)
    try await line.until { gone }
    #expect(!peer.reply(.button(0)))
  }

  /// 停了：连着的断开、文件删掉、再连不上；能再起
  @MainActor @Test func stopsAndStarts() async throws {
    let line = Line()
    let fd = try line.connect()
    send(try #require(Self.wire.message), to: fd)
    try await line.until { !line.peers.isEmpty }
    line.socket.stop()
    #expect(try await line.readAll(fd) == "")
    #expect(!FileManager.default.fileExists(atPath: line.path))
    line.socket.start()
    let again = try line.connect()
    send(try #require(Self.wire.message), to: again)
    try await line.until { line.received.count == 2 }
    line.socket.stop()
    close(again)
    // 占着那个名字的不是套接字：不删它
    try Data("x".utf8).write(to: URL(filePath: line.path))
    line.socket.start()
    #expect(try String(contentsOfFile: line.path, encoding: .utf8) == "x")
    try FileManager.default.removeItem(atPath: line.path)
  }

  @Test func longPaths() {
    #expect(LocalPeer.address("/tmp/" + String(repeating: "a", count: 98)) != nil)
    #expect(LocalPeer.address("/tmp/" + String(repeating: "a", count: 99)) == nil)
  }

  // MARK: 是谁起的

  @Test(arguments: [
    ("/System/Applications/Utilities/Terminal.app/Contents/MacOS/Terminal", true),
    (
      "/Applications/Visual Studio Code.app/Contents/Frameworks/Code Helper (Plugin).app/Contents/MacOS/Code Helper (Plugin)",
      true
    ),
    ("/bin/zsh", false), ("", false), ("/usr/bin/login", false),
    // App 包里带的命令行工具：接着往上找是谁起的它
    ("/Applications/Xcode.app/Contents/Developer/usr/bin/git", false),
    ("/Applications/Kitty Tools.app/Contents/Helpers/kittytools", false),
    // 跑脚本的运行时，不是 App
    (
      "/opt/homebrew/Cellar/python@3.13/3.13.1/Frameworks/Python.framework/Versions/3.13/Resources/Python.app/Contents/MacOS/Python",
      false
    ),
  ]) func appProcesses(_ path: String, _ expected: Bool) {
    #expect(AskSocket.isApp(path) == expected)
  }

  /// 小工具 ← sh ← Xcode 里的 git ← zsh ← login ← 终端
  @Test func nearestApp() {
    let tree: [pid_t: (parent: pid_t, path: String)] = [
      9: (8, "/x/kittytools"), 8: (7, "/bin/sh"),
      7: (6, "/Applications/Xcode.app/Contents/Developer/usr/bin/git"), 6: (5, "/bin/zsh"),
      5: (4, ""), 4: (1, "/System/Applications/Utilities/Terminal.app/Contents/MacOS/Terminal"),
      // 父进程已经退出：归 launchd
      20: (1, "/x/kittytools"),
      // 读的时候乱了、转圈：停得下来
      30: (31, "/x/a"), 31: (30, "/x/b"),
    ]
    #expect(AskSocket.app(above: 9) { tree[$0] } == 4)
    #expect(AskSocket.app(above: 20) { tree[$0] } == nil)
    #expect(AskSocket.app(above: 30) { tree[$0] } == nil)
    #expect(AskSocket.app(above: 99) { tree[$0] } == nil)
  }
}
