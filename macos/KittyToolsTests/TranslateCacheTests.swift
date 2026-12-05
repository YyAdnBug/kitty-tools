// 翻译短时缓存（issue #70，TranslateCache）：5 分钟过期、50 条上限丢最久没用到的、键对不上不命中；
// 浮窗里同一次请求再翻不再请求服务，「重新翻译」、⌘R（start(fresh:)）绕过，出错、截断不存，配置改了、清空历史、锁屏后不命中。
// 流是假的，不联网；复制即译来的原文不自动复制（不碰真剪贴板）。

import Foundation
import Testing

@testable import KittyTools

struct TranslateCacheTests {
  private func key(_ text: String, to: Lang = .zhHans) -> TranslateCache.Key {
    .init(service: .zhipu, request: TranslateRequest(text: text, from: nil, to: to))
  }

  @Test func expiresAndKeepsTheRecentFifty() {
    var cache = TranslateCache()
    let start = ContinuousClock.now
    cache.store("你好", for: key("hello"), now: start)
    #expect(cache.text(for: key("hello"), now: start + .seconds(299)) == "你好")
    // 从存进去算，命中不续期
    #expect(cache.text(for: key("hello"), now: start + .seconds(300)) == nil)
    #expect(cache.count == 0)
    // 别的目标语言、别的配置都对不上
    cache.store("你好", for: key("hello"), now: start)
    #expect(cache.text(for: key("hello", to: .ja), now: start) == nil)
    var other = TranslateService.zhipu
    other.model = "glm-4.7-flash"
    #expect(
      cache.text(for: .init(service: other, request: key("hello").request), now: start) == nil)
    // 满 50 条丢最久没用到的：第 0 条刚用过，丢的是第 1 条
    cache.removeAll()
    for index in 0..<50 {
      cache.store("\(index)", for: key("w\(index)"), now: start + .seconds(index))
    }
    #expect(cache.text(for: key("w0"), now: start + .seconds(60)) == "0")
    cache.store("新", for: key("new"), now: start + .seconds(61))
    #expect(cache.count == 50)
    #expect(cache.text(for: key("w1"), now: start + .seconds(62)) == nil)
    #expect(cache.text(for: key("w0"), now: start + .seconds(62)) == "0")
    #expect(cache.text(for: key("new"), now: start + .seconds(62)) == "新")
  }

  @Test func panelReusesFinishedResults() async throws {
    var ai = TranslateService.newAI()
    ai.isEnabled = true
    let services = TranslateServiceStore(services: [ai])
    let history = try HistoryStore(db: Database(path: ":memory:"))
    let coordinator = TranslateCoordinator(services: services, history: history)
    coordinator.collapsed = { [] }
    var calls = 0
    var reply: (text: String, error: TranslateError?) = ("译文", nil)
    coordinator.stream = { _, _ in
      calls += 1
      let (text, error) = reply
      return AsyncThrowingStream { continuation in
        if !text.isEmpty { continuation.yield(text) }
        continuation.finish(throwing: error)
      }
    }
    func translate(_ text: String) async throws {
      coordinator.translate(text, fromCopy: true)
      for _ in 0..<2000 where coordinator.isRunning { try await Task.sleep(for: .milliseconds(2)) }
    }

    try await translate("A sentence to translate")
    #expect(calls == 1)
    // 再翻同一句：不请求，卡片当场是完整的结果
    coordinator.translate("A sentence to translate", fromCopy: true)
    #expect(coordinator.cards.map(\.state) == [.done("译文")])
    #expect(calls == 1)
    // 卡片「重新翻译」、⌘R 绕过并换新
    reply.text = "新译文"
    coordinator.retry(ai.id)
    for _ in 0..<2000 where coordinator.isRunning { try await Task.sleep(for: .milliseconds(2)) }
    #expect(calls == 2)
    coordinator.start(fresh: true)
    for _ in 0..<2000 where coordinator.isRunning { try await Task.sleep(for: .milliseconds(2)) }
    #expect(calls == 3)
    try await translate("A sentence to translate")
    #expect(calls == 3)
    #expect(coordinator.cards.map(\.state) == [.done("新译文")])
    // 配置改了（模型）：对不上
    services.services[0].model = "another-model"
    try await translate("A sentence to translate")
    #expect(calls == 4)

    // 出错、截断的不存
    reply = ("", .offline)
    try await translate("Something that fails")
    try await translate("Something that fails")
    #expect(calls == 6)
    reply = ("半截", .truncated)
    try await translate("Something that is cut")
    #expect(coordinator.cards.map(\.state) == [.truncated("半截")])
    try await translate("Something that is cut")
    #expect(calls == 8)

    // 清空翻译历史、锁屏（forgetCache）之后不命中
    reply = ("译文", nil)
    try await translate("Kept for a while")
    history.clearNonFavorites()
    try await translate("Kept for a while")
    #expect(calls == 10)
    coordinator.forgetCache()
    try await translate("Kept for a while")
    #expect(calls == 11)
  }
}
