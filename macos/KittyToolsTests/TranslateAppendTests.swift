// 增量翻译：新带来的一段接不接、怎么接、每张卡还差哪一截（TranslateAppend，用例和 Windows 的 TranslateAppendTests.cs 对着）；
// 浮窗里真走一遍（流是假的、不联网）：只发新的一段、翻着又接、断了只重试那段、截断、折叠和关掉的服务、收着时照翻；历史接长了原地更新。
// 原文都按复制即译带来的给：不自动复制（不碰真剪贴板）。

import Foundation
import Testing

@testable import KittyTools

struct TranslateAppendTests {
  private let max = TranslateCoordinator.maxSourceBytes

  private func step(
    _ source: String, _ piece: String, _ translated: String?, continues: Bool = true,
    max: Int? = nil
  ) -> TranslateAppend.Step {
    TranslateAppend.step(
      source, adding: piece, translated: translated, continues: continues, maxBytes: max ?? self.max
    )
  }

  @Test func newTextStartsItsOwnParagraph() {
    #expect(TranslateAppend.source("A", adding: "B") == "A\n\nB")
    #expect(TranslateAppend.source("", adding: " B\r\n") == "B")
    #expect(TranslateAppend.source("a\rb\r\r", adding: "\r\nc\r\nd\r\n") == "a\nb\n\nc\nd")
    #expect(TranslateAppend.join("甲", "") == "甲" && TranslateAppend.join("", "乙") == "乙")
  }

  @Test func plansTheNextStep() {
    #expect(step("A", "B", "A") == .append)
    #expect(step("", "B", nil, continues: false) == .restart)  // 第一段
    #expect(step("  \r", "B", "A") == .restart)  // 清空过
    #expect(step("A 改过", "B", "A") == .restart)  // 改过还没翻
    #expect(step("stuff", "B", "stuff", continues: false) == .restart)  // 前面是查词
    #expect(step("A\r\rB", "C", "A\n\nB") == .append)  // 只是换行写法不一样，不算改过
  }

  @Test func theSamePieceTwiceIsNotAppended() {
    #expect(step("A", " A\r\n", "A") == .repeats)
    #expect(step("A\r\rB\rb", "B\r\nb", "A\n\nB\nb") == .repeats)
    #expect(step("A\n\nB", "A", "A\n\nB") == .append)  // 隔了一段的照接
    #expect(step("A\n\nxB", "B", "A\n\nxB") == .append)  // 只是结尾几个字一样
    #expect(!TranslateAppend.repeats("A", "  ") && !TranslateAppend.repeats("", "A"))
  }

  @Test func theLimitCountsTheWholeText() {
    let source = String(repeating: "字", count: 10)
    // 10 个字 30 字节 + 空行 2 + 新的一段
    #expect(step(source, "abc", source, max: 35) == .append)
    #expect(step(source, "abcd", source, max: 35) == .tooLong)
    #expect(step(source, source, source, max: 35) == .repeats)  // 没接就不算超
    // 第一段自己太长由开会话那边说
    #expect(
      step("", String(repeating: "a", count: 100), nil, continues: false, max: 35) == .restart)
  }

  @Test func eachCardTranslatesWhatItLacks() {
    let text = "A\n\nB\n\nC"
    #expect(TranslateAppend.pending(text, covered: 0) == text)
    #expect(TranslateAppend.pending(text, covered: 1) == "B\n\nC")  // 翻着 A 时接上了 B 和 C：一起翻
    #expect(TranslateAppend.pending(text, covered: 4) == "C")
    #expect(TranslateAppend.pending(text, covered: text.count) == "")
    #expect(TranslateAppend.pending(text, covered: 99) == "")
    #expect(TranslateAppend.retriesWhole(text, covered: text.count))  // 翻完了再点 = 要一份新的
    #expect(!TranslateAppend.retriesWhole(text, covered: 4))  // 断在 C：只重试 C
    #expect(!TranslateAppend.retriesWhole(text, covered: 0))
  }
}

/// 几个假的大模型服务：记下发给谁什么，回什么由用例一段段给
private final class Wire {
  let coordinator: TranslateCoordinator
  let services: TranslateServiceStore
  let history: HistoryStore
  let ids: [String]
  private(set) var sent: [String: [String]] = [:]
  private var live: [String: AsyncThrowingStream<String, any Error>.Continuation] = [:]

  init(_ count: Int = 1) throws {
    let list = (0..<count).map { _ in
      var ai = TranslateService.newAI()
      ai.isEnabled = true
      return ai
    }
    ids = list.map(\.id)
    services = TranslateServiceStore(services: list)
    history = try HistoryStore(db: Database(path: ":memory:"))
    coordinator = TranslateCoordinator(services: services, history: history)
    coordinator.collapsed = { [] }
    coordinator.flushFrame = 0
    coordinator.incremental = true
    // weak：用例完了 Wire 先放掉，排着的任务还会来要一次流
    coordinator.stream = { [weak self] service, request in
      self?.sent[service.id, default: []].append(request.text)
      return AsyncThrowingStream { self?.live[service.id] = $0 }
    }
  }

  func bring(_ text: String) { coordinator.translate(text, fromCopy: true) }

  func card(_ index: Int = 0) -> TranslateCoordinator.Card? {
    coordinator.cards.first { $0.id == ids[index] }
  }

  /// 出一段字，等它到卡片上
  func say(_ text: String, _ index: Int = 0, shows: String) async throws {
    try await wait { live[ids[index]] != nil }
    live[ids[index]]?.yield(text)
    try await wait { card(index)?.state.text == shows }
  }

  /// 出完（或报错）；等这一截收尾
  func end(_ text: String? = nil, error: TranslateError? = nil, _ index: Int = 0) async throws {
    let id = ids[index]
    try await wait { live[id] != nil }
    let stream = live.removeValue(forKey: id)
    if let text { stream?.yield(text) }
    stream?.finish(throwing: error)
    try await wait { live[id] != nil || card(index)?.isRunning != true }
  }

  func wait(_ done: () -> Bool) async throws {
    for _ in 0..<3000 where !done() { try await Task.sleep(for: .milliseconds(2)) }
    try #require(done(), "等不到：\(coordinator.cards.map(\.state))")
  }
}

extension TranslateCoordinator.Card {
  fileprivate var isRunning: Bool {
    switch state {
    case .waiting, .running: true
    default: false
    }
  }
}

struct TranslateAppendSessionTests {
  private let a = "First sentence here."
  private let b = "Second sentence here."
  private let c = "Third sentence here."

  @Test func sendsOnlyTheNewPiece() async throws {
    let wire = try Wire(2)
    wire.bring(a)
    try await wire.end("甲", 0)
    try await wire.end("one", 1)
    wire.bring(b)
    #expect(wire.coordinator.sourceText == "\(a)\n\n\(b)")
    #expect(wire.coordinator.translatedSource == wire.coordinator.sourceText)
    #expect(wire.coordinator.appends == 2)
    // 新的还没出来时前面的译文一直摆着，新的接在后面出
    #expect(wire.card(0)?.state == .running("甲") && wire.card(1)?.state == .running("one"))
    #expect(wire.coordinator.primaryResult == nil)
    try await wire.say("乙", 0, shows: "甲\n\n乙")
    try await wire.end("乙乙", 0)
    try await wire.end("two", 1)
    #expect(wire.card(0)?.state == .done("甲\n\n乙乙") && wire.card(1)?.state == .done("one\n\ntwo"))
    #expect(wire.sent == [wire.ids[0]: [a, b], wire.ids[1]: [a, b]])
    // ⌘R：整篇重翻
    wire.coordinator.start(fresh: true)
    #expect(wire.card(0)?.state == .waiting)
    try await wire.wait { wire.sent[wire.ids[0]]?.count == 3 }
    #expect(wire.sent[wire.ids[0]]?.last == "\(a)\n\n\(b)")
    // 灭了：新来的整个换掉，和原来一样
    wire.coordinator.toggleIncremental()
    wire.bring(c)
    #expect(wire.coordinator.sourceText == c && wire.card(0)?.state == .waiting)
    #expect(wire.card(0)?.settled == "")
  }

  /// 翻着的时候又来两段：手头那段不打断，翻完把后来的一起翻
  @Test func appendsWhileTranslating() async throws {
    let wire = try Wire()
    wire.bring(a)
    try await wire.say("甲", shows: "甲")
    wire.bring(b)
    wire.bring(c)
    #expect(wire.card()?.state == .running("甲") && wire.sent[wire.ids[0]] == [a])
    try await wire.end("甲甲")
    #expect(wire.card()?.state == .running("甲甲"))
    #expect(wire.sent[wire.ids[0]] == [a, "\(b)\n\n\(c)"])
    try await wire.end("乙丙")
    #expect(wire.card()?.state == .done("甲甲\n\n乙丙"))
  }

  /// 断了：前面的留着、拷贝朗读都还在，「重试」只发没翻成的那段；又接上来的跟着一起补
  @Test func retriesOnlyWhatFailed() async throws {
    let wire = try Wire()
    wire.bring(a)
    try await wire.end("甲")
    wire.bring(b)
    try await wire.say("半", shows: "甲\n\n半")
    try await wire.end(error: .offline)
    #expect(wire.card()?.state == .failed(.offline) && wire.card()?.text == "甲")
    wire.coordinator.retry(wire.ids[0])
    #expect(wire.card()?.state == .running("甲"))
    try await wire.end(error: .offline)
    wire.bring(c)
    try await wire.end("乙丙")
    #expect(wire.card()?.state == .done("甲\n\n乙丙"))
    #expect(wire.sent[wire.ids[0]] == [a, b, b, "\(b)\n\n\(c)"])
    // 翻完了再点「重新翻译」：整篇从头
    wire.coordinator.retry(wire.ids[0])
    #expect(wire.card()?.state == .waiting)
    try await wire.wait { wire.sent[wire.ids[0]]?.count == 5 }
    #expect(wire.sent[wire.ids[0]]?.last == "\(a)\n\n\(b)\n\n\(c)")
    // 新的一段一个字没出：不能悄悄当成翻完了
    try await wire.end("全")
    wire.bring("Fourth sentence here.")
    try await wire.end()
    #expect(wire.card()?.state == .failed(.emptyResult) && wire.card()?.text == "全")
  }

  /// 截断的那段留着半截、后面照翻，整张卡标着「有一段只翻了前一部分」，不当主结果
  @Test func aCutPieceDoesNotStopTheRest() async throws {
    let wire = try Wire()
    wire.bring(a)
    try await wire.end("甲")
    wire.bring(b)
    try await wire.say("半", shows: "甲\n\n半")
    wire.bring(c)
    try await wire.end(error: .truncated)
    try await wire.end("丙")
    #expect(wire.card()?.state == .truncated("甲\n\n半\n\n丙") && wire.card()?.isJoined == true)
    #expect(wire.sent[wire.ids[0]] == [a, b, c])
    #expect(wire.coordinator.primaryResult == nil)
  }

  /// 同一段连着来、接上就太长：都不动；复制即译的去重比的是最后那一段
  @Test func ignoresRepeatsAndOverflow() async throws {
    let wire = try Wire()
    wire.bring(a)
    try await wire.end("甲")
    wire.bring(b)
    try await wire.end("乙")
    wire.bring(" \(b)\n")
    wire.bring(String(repeating: "字", count: 11_000))
    #expect(wire.coordinator.sourceText == "\(a)\n\n\(b)" && wire.card()?.state == .done("甲\n\n乙"))
    #expect(wire.coordinator.lastSource(for: "\(b)\n") == b)
    #expect(wire.coordinator.lastSource(for: a) == nil)
    #expect(wire.sent[wire.ids[0]] == [a, b])
    // 没取到字这类提示不清空接好的
    #expect(wire.coordinator.keepsSource)
    wire.coordinator.showNotice("没有识别到文字")
    #expect(wire.coordinator.sourceText == "\(a)\n\n\(b)" && wire.card()?.text == "甲\n\n乙")
    // 「清空」：从头接，按钮还亮着
    wire.coordinator.beginInput()
    #expect(wire.coordinator.incremental && !wire.coordinator.keepsSource)
    wire.bring(c)
    try await wire.end("丙")
    #expect(wire.coordinator.sourceText == c && wire.card()?.state == .done("丙"))
  }

  /// 单个词不查词、不走单词模式；原文改过还没翻的整篇重翻；从历史里点一条整个换掉
  @Test func wordsEditsAndHistory() async throws {
    let wire = try Wire()
    wire.bring("hello")
    #expect(!wire.coordinator.isWordLookup && wire.coordinator.cards.count == 1)
    try await wire.end("你好")
    wire.bring("world")
    try await wire.end("世界")
    #expect(wire.card()?.state == .done("你好\n\n世界"))
    wire.coordinator.sourceText = "hello there\n\nworld"
    wire.bring(a)
    #expect(wire.card()?.state == .waiting)
    try await wire.end("全部")
    #expect(wire.sent[wire.ids[0]] == ["hello", "world", "hello there\n\nworld\n\n\(a)"])
    wire.coordinator.translate(b, fromCopy: true, appends: false)
    #expect(wire.coordinator.sourceText == b && wire.coordinator.incremental)
  }

  /// 接上时照设置里现在的服务对一遍：关掉的收走，新开的补上、从头翻，折叠着的不翻、点开再补上缺的
  @Test func cardsFollowTheSettings() async throws {
    let wire = try Wire(3)
    wire.services.services[2].isEnabled = false
    wire.bring(a)
    try await wire.end("甲", 0)
    try await wire.end("one", 1)
    #expect(wire.coordinator.cards.map(\.id) == Array(wire.ids[0..<2]))
    wire.services.services[0].isEnabled = false
    wire.services.services[2].isEnabled = true
    wire.coordinator.collapsed = { [id = wire.ids[1]] in [id] }
    wire.bring(b)
    #expect(wire.coordinator.cards.map(\.id) == Array(wire.ids[1...]))
    #expect(wire.card(1)?.state == .idle && wire.card(2)?.state == .waiting)
    try await wire.end("全", 2)
    #expect(wire.sent[wire.ids[2]] == ["\(a)\n\n\(b)"])
    wire.coordinator.expand(wire.ids[1])
    #expect(wire.card(1)?.state == .running("one"))
    try await wire.end("two", 1)
    #expect(wire.card(1)?.state == .done("one\n\ntwo") && wire.sent[wire.ids[1]] == [a, b])
  }

  /// 中断（特意关掉浮窗）再打开：只补没翻完的那段；换目标语言是整篇重翻
  @Test func resumesFromWhereItStopped() async throws {
    let wire = try Wire()
    wire.bring(a)
    try await wire.end("甲")
    wire.bring(b)
    try await wire.say("半", shows: "甲\n\n半")
    wire.coordinator.incremental = false
    wire.coordinator.cancel()
    #expect(wire.card()?.state == .failed(.interrupted) && wire.card()?.text == "甲")
    wire.coordinator.resumeInput()
    try await wire.wait { wire.sent[wire.ids[0]]?.count == 3 }  // 等新的流来了再出字，不然出到停掉的那条上
    try await wire.end("乙")
    #expect(wire.card()?.state == .done("甲\n\n乙") && wire.sent[wire.ids[0]] == [a, b, b])
  }

  /// 历史只有整篇一条，收藏还在；会话之前就有的那条不动
  @Test func historyKeepsOneEntry() async throws {
    guard UserDefaults.standard.bool(forKey: Prefs.translateHistoryEnabled) else { return }
    let wire = try Wire()
    wire.bring(c)
    try await wire.end("旧")
    wire.coordinator.beginInput()  // 清空：下面是新的一次
    wire.bring(a)
    try await wire.end("甲")
    let own = try #require(wire.history.search("First").first)
    wire.coordinator.toggleFavorite()
    #expect(wire.coordinator.isFavorite)
    wire.bring(b)
    #expect(wire.coordinator.isFavorite)  // 还没翻完：星还亮着
    try await wire.end("乙")
    #expect(wire.history.search("").count == 2)
    let whole = try #require(wire.history.search("First").first)
    #expect(whole.id == own.id && whole.favorite && whole.source == "\(a)\n\n\(b)")
    #expect(whole.result == "甲\n\n乙")
    // 从已有的那条接下去（它的译文在短时缓存里，当场就有）：那条原样留着，另记一条
    wire.coordinator.translate(c, fromCopy: true, appends: false)
    #expect(wire.card()?.state == .done("旧"))
    wire.bring("Fourth sentence here.")
    try await wire.end("丁")
    #expect(wire.history.search("").count == 3)
    #expect(Set(wire.history.search("Third").map(\.result)) == ["旧", "旧\n\n丁"])
  }
}

struct HistoryAppendTests {
  @Test func growsInPlace() throws {
    let store = try HistoryStore(db: Database(path: ":memory:"))
    func add(_ source: String, _ result: String, _ entry: UUID?, to target: Lang = .zhHans) -> UUID?
    {
      store.add(
        source: source, target: target, result: result, service: "A", limit: 0, continues: entry)
    }
    let first = try #require(add("A", "甲", nil))
    store.setFavorite(first, true)
    #expect(add("A\n\nB", "甲\n\n乙", first) == first)
    #expect(add("A\n\nB", "甲乙", first) == first)  // 整篇重翻：换译文
    #expect(store.search("").map(\.result) == ["甲乙"] && store.isFavorite(first))
    // 中间改过、换了目标语言：另记，原来那条留着
    let edited = try #require(add("X\n\nB", "改", first))
    #expect(edited != first)
    #expect(add("A\n\nB\n\nC", "abc", first, to: .en) != first)
    #expect(store.counts.total == 3)
    // 接长以后和已有的另一条撞上：更新那一条，两条都在，之后不许再换掉它
    let other = try #require(add("A\n\nB\n\nD", "旧", nil))
    #expect(add("A\n\nB\n\nD", "新", first) == nil)
    #expect(store.search("").first { $0.id == other }?.result == "新")
    #expect(store.search("").first { $0.id == first }?.source == "A\n\nB")
    // 那条被删了：另记一条
    store.remove(source: "A\n\nB", target: .zhHans)
    let again = try #require(add("A\n\nB\n\nE", "戊", first))
    #expect(again != first && !store.isFavorite(first))
    // 浮窗里收藏一条还没写进去的：返回新记的编号；已经有的返回 nil
    #expect(
      store.setFavorite(source: "new", target: .en, result: "n", service: "A", true) != nil)
    #expect(
      store.setFavorite(source: "new", target: .en, result: "n", service: "A", false) == nil)
  }
}
