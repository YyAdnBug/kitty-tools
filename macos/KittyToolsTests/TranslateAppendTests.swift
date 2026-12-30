// 增量翻译：新带来的一段接不接、怎么接、翻好以前摆哪一份（TranslateAppend，用例和 Windows 的 TranslateAppendTests.cs 对着）；
// 浮窗里真走一遍（流是假的、不联网）：每次都发接长了的整篇、翻的途中不空不变短、翻着又接、没翻成留着上一次的、截断后再接、折叠和关掉的服务、
// 查词；历史接长了原地更新。原文都按复制即译带来的给：不自动复制（不碰真剪贴板）。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

struct TranslateAppendTests {
  private func step(_ source: String, _ piece: String, max: Int? = nil) -> TranslateAppend.Step {
    TranslateAppend.step(
      source, adding: piece, maxBytes: max ?? TranslateCoordinator.maxSourceBytes)
  }

  @Test func newTextStartsItsOwnParagraph() {
    #expect(TranslateAppend.source("A", adding: "B") == "A\n\nB")
    #expect(TranslateAppend.source("", adding: " B\r\n") == "B")
    #expect(TranslateAppend.source("a\rb\r\r", adding: "\r\nc\r\nd\r\n") == "a\nb\n\nc\nd")
  }

  @Test func theSamePieceTwiceIsNotAppended() {
    #expect(step("A", " A\r\n") == .repeats)
    #expect(step("A\r\rB\rb", "B\r\nb") == .repeats)
    #expect(step("A\n\nB", "A") == .append)  // 隔了一段的照接
    #expect(step("A\n\nxB", "B") == .append)  // 只是结尾几个字一样
    #expect(!TranslateAppend.repeats("A", "  ") && !TranslateAppend.repeats("", "A"))
  }

  @Test func theLimitCountsTheWholeText() {
    let source = String(repeating: "字", count: 10)
    // 10 个字 30 字节 + 空行 2 + 新的一段
    #expect(step(source, "abc", max: 35) == .append)
    #expect(step(source, "abcd", max: 35) == .tooLong)
    #expect(step(source, source, max: 35) == .repeats)  // 没接就不算超
    // 第一段自己太长由开会话那边说
    #expect(step(" \r", String(repeating: "a", count: 100), max: 35) == .append)
  }

  @Test func theEarlierTranslationStaysUntilTheNewOneCatchesUp() {
    let earlier = "他到了银行。"
    let whole = "他走到了河岸。\n\n水很深。"
    #expect(TranslateAppend.shown(earlier, "") == earlier)
    #expect(TranslateAppend.shown(earlier, "他走到") == earlier)
    #expect(TranslateAppend.shown(earlier, "他走到了河岸") == "他走到了河岸")  // 一样长就换
    #expect(TranslateAppend.shown(earlier, whole) == whole)
    #expect(TranslateAppend.shown("", "他") == "他" && TranslateAppend.shown("", "") == "")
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
    try await wait { card(index)?.state == .running(shows) }
  }

  /// 出完（或报错）；等它收尾
  func end(_ text: String? = nil, error: TranslateError? = nil, _ index: Int = 0) async throws {
    let id = ids[index]
    try await wait { live[id] != nil }
    let stream = live.removeValue(forKey: id)
    if let text { stream?.yield(text) }
    stream?.finish(throwing: error)
    try await wait { card(index)?.isRunning != true }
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
  private var ab: String { "\(a)\n\n\(b)" }
  private var abc: String { "\(ab)\n\n\(c)" }

  /// 每家都收到接长了的整篇；翻的途中先摆着上一次的，新的一样长了才换；灭了就和原来一样
  @Test func sendsTheWholeText() async throws {
    let wire = try Wire(2)
    wire.bring(a)
    #expect(wire.card(0)?.state == .waiting && wire.card(0)?.isAppended == false)  // 第一段就是平常的翻译
    try await wire.end("甲甲甲", 0)
    try await wire.end("one", 1)
    wire.bring(b)
    #expect(wire.coordinator.sourceText == ab)
    #expect(wire.coordinator.translatedSource == ab && wire.coordinator.appends == 2)
    #expect(wire.card(0)?.state == .running("甲甲甲") && wire.card(1)?.state == .running("one"))
    #expect(wire.card(0)?.isAppended == true && wire.coordinator.primaryResult == nil)
    try await wire.say("乙", 0, shows: "甲甲甲")
    try await wire.say("乙乙乙", 0, shows: "乙乙乙")
    try await wire.end("乙乙乙\n\n丁", 0)
    try await wire.end("two", 1)
    #expect(wire.card(0)?.state == .done("乙乙乙\n\n丁") && wire.card(1)?.state == .done("two"))
    #expect(wire.card(0)?.earlier == "")
    #expect(wire.sent == [wire.ids[0]: [a, ab], wire.ids[1]: [a, ab]])
    // 灭了：新来的整个换掉，和原来一样
    wire.coordinator.toggleIncremental()
    wire.bring(c)
    #expect(wire.coordinator.sourceText == c && wire.card(0)?.state == .waiting)
  }

  /// 翻着的时候又来两段：手头那次停掉、连同后来的一起整篇翻，已经出来的字一直摆着
  @Test func appendsWhileTranslating() async throws {
    let wire = try Wire()
    wire.bring(a)
    try await wire.say("甲甲", shows: "甲甲")
    wire.bring(b)
    wire.bring(c)
    #expect(wire.card()?.state == .running("甲甲"))
    try await wire.wait { wire.sent[wire.ids[0]]?.last == abc }
    try await wire.say("乙", shows: "甲甲")
    try await wire.end("乙\n\n丙\n\n丁")
    #expect(wire.card()?.state == .done("乙\n\n丙\n\n丁"))
  }

  /// 没翻成：上一次的译文留着、能拷贝，「重试」发整篇；没翻成又接一段照样整篇；翻完再点「重新翻译」和平常一样从骨架来
  @Test func keepsTheEarlierTranslationOnFailure() async throws {
    let wire = try Wire()
    wire.bring(a)
    try await wire.end("甲甲")
    wire.bring(b)
    try await wire.say("半", shows: "甲甲")
    try await wire.end(error: .offline)
    #expect(wire.card()?.state == .failed(.offline) && wire.card()?.text == "甲甲")
    wire.coordinator.retry(wire.ids[0])
    #expect(wire.card()?.state == .running("甲甲"))
    try await wire.wait { wire.sent[wire.ids[0]]?.count == 3 }
    try await wire.end(error: .offline)
    wire.bring(c)
    #expect(wire.card()?.state == .running("甲甲"))
    try await wire.wait { wire.sent[wire.ids[0]]?.count == 4 }
    // 一个字没出：不能悄悄当成翻完了
    try await wire.end()
    #expect(wire.card()?.state == .failed(.emptyResult) && wire.card()?.text == "甲甲")
    wire.coordinator.retry(wire.ids[0])
    try await wire.wait { wire.sent[wire.ids[0]]?.count == 5 }
    try await wire.end("全")
    #expect(wire.card()?.state == .done("全") && wire.sent[wire.ids[0]] == [a, ab, ab, abc, abc])
    wire.coordinator.retry(wire.ids[0])
    #expect(wire.card()?.state == .waiting)
  }

  /// 截断的照平常标，不当主结果；再接一段就整篇重来、能补全
  @Test func aCutTranslationStartsOver() async throws {
    let wire = try Wire()
    wire.bring(a)
    try await wire.end("甲")
    wire.bring(b)
    try await wire.say("甲甲\n\n半", shows: "甲甲\n\n半")
    try await wire.end(error: .truncated)
    #expect(wire.card()?.state == .truncated("甲甲\n\n半") && wire.card()?.earlier == "")
    #expect(wire.coordinator.primaryResult == nil)
    wire.bring(c)
    #expect(wire.card()?.state == .running("甲甲\n\n半"))
    try await wire.end("甲\n\n乙\n\n丙")
    #expect(wire.card()?.state == .done("甲\n\n乙\n\n丙") && wire.sent[wire.ids[0]] == [a, ab, abc])
    #expect(wire.coordinator.primaryResult?.text == "甲\n\n乙\n\n丙")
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
    #expect(wire.coordinator.sourceText == ab && wire.card()?.state == .done("乙"))
    #expect(wire.coordinator.lastSource(for: "\(b)\n") == b)
    #expect(wire.coordinator.lastSource(for: a) == nil)
    #expect(wire.sent[wire.ids[0]] == [a, ab])
    // 没取到字这类提示不清空接好的
    #expect(wire.coordinator.keepsSource)
    wire.coordinator.showNotice("没有识别到文字")
    #expect(wire.coordinator.sourceText == ab && wire.card()?.text == "乙")
    // 「清空」：从头接，按钮还亮着
    wire.coordinator.beginInput()
    #expect(wire.coordinator.incremental && !wire.coordinator.keepsSource)
    wire.bring(c)
    try await wire.end("丙")
    #expect(wire.coordinator.sourceText == c && wire.card()?.state == .done("丙"))
  }

  /// 第一段只有一个词时照样查词，接上以后就是普通翻译，词典格式的释义不留着；原文改过的也是整篇；从历史里点一条整个换掉
  @Test func wordsEditsAndHistory() async throws {
    let wire = try Wire()
    wire.bring("hello")
    let looksUp = UserDefaults.standard.bool(forKey: Prefs.translateWordMode)
    #expect(wire.coordinator.isWordLookup == looksUp)
    try await wire.end("释义")
    wire.bring("world")
    #expect(!wire.coordinator.isWordLookup && wire.coordinator.dictionary == nil)
    #expect(wire.card()?.state == (looksUp ? .waiting : .running("释义")))
    try await wire.end("你好\n\n世界")
    wire.coordinator.sourceText = "hello there\n\nworld"
    wire.bring(a)
    #expect(wire.card()?.state == .running("你好\n\n世界"))
    try await wire.end("全部")
    #expect(
      wire.sent[wire.ids[0]] == ["hello", "hello\n\nworld", "hello there\n\nworld\n\n\(a)"])
    wire.coordinator.translate(b, fromCopy: true, appends: false)
    #expect(wire.coordinator.sourceText == b && wire.coordinator.incremental)
  }

  /// 接上时用设置里现在的服务：关掉的收走，新开的补上，折叠着的不发、点开时翻整篇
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
    #expect(wire.sent[wire.ids[2]] == [ab] && wire.sent[wire.ids[1]] == [a])
    wire.coordinator.expand(wire.ids[1])
    try await wire.end("both", 1)
    #expect(wire.card(1)?.state == .done("both") && wire.sent[wire.ids[1]] == [a, ab])
  }

  /// 中断（特意关掉浮窗）再打开：接着摆上一次的译文，重跑发整篇
  @Test func resumesTheWholeText() async throws {
    let wire = try Wire()
    wire.bring(a)
    try await wire.end("甲甲")
    wire.bring(b)
    try await wire.say("半", shows: "甲甲")
    wire.coordinator.incremental = false
    wire.coordinator.cancel()
    #expect(wire.card()?.state == .failed(.interrupted) && wire.card()?.text == "甲甲")
    wire.coordinator.resumeInput()
    #expect(wire.card()?.state == .running("甲甲"))
    try await wire.wait { wire.sent[wire.ids[0]]?.count == 3 }  // 等新的流来了再出字，不然出到停掉的那条上
    try await wire.end("乙")
    #expect(wire.card()?.state == .done("乙") && wire.sent[wire.ids[0]] == [a, ab, ab])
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
    try await wire.end("甲\n\n乙")
    #expect(wire.history.search("").count == 2)
    let whole = try #require(wire.history.search("First").first)
    #expect(whole.id == own.id && whole.favorite && whole.source == ab)
    #expect(whole.result == "甲\n\n乙")
    // 从已有的那条接下去（它的译文在短时缓存里，当场就有）：那条原样留着，另记一条
    wire.coordinator.translate(c, fromCopy: true, appends: false)
    #expect(wire.card()?.state == .done("旧"))
    wire.bring("Fourth sentence here.")
    try await wire.end("旧\n\n丁")
    #expect(wire.history.search("").count == 3)
    #expect(Set(wire.history.search("Third").map(\.result)) == ["旧", "旧\n\n丁"])
  }
}

/// 真排一遍（屏外窗口、临时偏好域）：接上一段时两张长卡都滚到最后、新的出来接着跟（不流式的服务也是）；自己往上翻了的那张不拽回去
struct TranslateAppendScrollTests {
  @Test @MainActor func cardsFollowTheEnd() throws {
    let suiteName = TestDefaults.name("KittyToolsTests")
    let suite = try #require(UserDefaults(suiteName: suiteName))
    defer { TestDefaults.remove(suiteName) }
    var services: [TranslateService] = [.newAI(), .builtin(.google)]
    for index in services.indices { services[index].isEnabled = true }
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: services),
      history: try HistoryStore(db: Database(path: ":memory:")))
    coordinator.sourceText = "A long paragraph"
    coordinator.translatedSource = coordinator.sourceText
    let window = NSWindow(
      contentRect: NSRect(x: -20000, y: -20000, width: 420, height: 1200),
      styleMask: [.borderless], backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    window.contentView = NSHostingView(
      rootView: TranslatePanelView(coordinator: coordinator, speaker: Speaker())
        .defaultAppStorage(suite))
    window.orderFront(nil)
    defer { window.orderOut(nil) }
    func show(_ states: [TranslateCoordinator.CardState], earlier: String = "") {
      coordinator.cards = zip(services, states).map {
        .init(service: $0, state: $1, earlier: earlier, isAppended: !earlier.isEmpty)
      }
      for _ in 0..<5 { RunLoop.main.run(until: .now.addingTimeInterval(0.06)) }
    }
    /// 卡片里滚得动的那两个，从上到下；还差多少到底
    func cards() throws -> [NSScrollView] {
      func inner(_ view: NSView) -> [NSScrollView] {
        view.subviews.flatMap { ($0 as? NSScrollView).map { [$0] + inner($0) } ?? inner($0) }
      }
      let cap = ProviderCardView.bodyCap(fontSize: 15)
      let found = inner(try #require(window.contentView))
        .filter { abs($0.frame.height - cap) < 1 }
        .sorted { $0.convert(NSPoint.zero, to: nil).y > $1.convert(NSPoint.zero, to: nil).y }
      try #require(found.count == 2)
      return found
    }
    func below(_ scroll: NSScrollView) -> CGFloat {
      (scroll.documentView?.frame.height ?? 0) - scroll.documentVisibleRect.maxY
    }
    let long = String(repeating: "一段很长的译文，写满八行以后在卡片里滚动。", count: 12)
    show([.done(long), .done(long)])
    for scroll in try cards() { #expect(below(scroll) > 40) }  // 翻完的长结果从开头看
    show([.running(long), .running(long)], earlier: long)
    for scroll in try cards() { #expect(below(scroll) <= 1) }
    // 用户把第一张翻回开头：新的出来不拽它，第二张接着跟
    let first = try cards()[0]
    first.contentView.scroll(to: .zero)
    first.reflectScrolledClipView(first.contentView)
    for _ in 0..<3 { RunLoop.main.run(until: .now.addingTimeInterval(0.06)) }
    show([.running(long + long), .done(long + long)], earlier: long)
    let after = try cards()
    #expect(after[0].documentVisibleRect.minY < 1)
    #expect(below(after[1]) <= 1)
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
