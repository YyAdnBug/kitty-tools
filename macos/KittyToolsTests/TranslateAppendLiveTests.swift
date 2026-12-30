// 增量翻译和附加请求参数对着本机的假服务真跑一遍（按需，几秒，不用密钥——本机地址不要、不连外网）：真的 URLSession、三种协议的请求体、断了重试、
// 截断、服务商不认的参数。假服务是 windows 分支上的 `windows/tools/fake-ai-server.py`（Python 标准库，只听 127.0.0.1）：
//   git show origin/windows:windows/tools/fake-ai-server.py > <临时目录>/fake-ai-server.py && python3 <那个文件> 18923
// 再带 TEST_RUNNER_KITTY_LIVE_APPEND=http://127.0.0.1:18923 跑这几条。它的译文是「译：」+ 原文转大写，原文最后一段里的记号定怎么答：
// SLOW 一段段慢慢出、CUT 出一半说到上限了、BREAK 第一次 503。
// 原文都按复制即译带来的给：不自动复制（不碰真剪贴板）；历史在内存里。

import Foundation
import Testing

@testable import KittyTools

private nonisolated let server = ProcessInfo.processInfo.environment["KITTY_LIVE_APPEND"]

@Suite(.serialized, .enabled(if: server != nil))
struct TranslateAppendLiveTests {
  /// 收到的请求体，按先后
  private func requests() async throws -> [[String: Any]] {
    let url = try #require(URL(string: (server ?? "") + "/requests"))
    let (data, _) = try await URLSession.shared.data(from: url)
    return try #require(JSONSerialization.jsonObject(with: data) as? [[String: Any]])
  }

  private func reset() async throws {
    _ = try await URLSession.shared.data(from: try #require(URL(string: (server ?? "") + "/reset")))
  }

  private func service(
    _ model: String, _ aiProtocol: TranslateService.AIProtocol = .openai, extra: String? = nil
  ) -> TranslateService {
    var service = TranslateService.newAI()
    service.isEnabled = true
    service.name = model
    service.model = model
    service.baseURL = (server ?? "") + "/v1"
    service.aiProtocol = aiProtocol
    service.extraBody = extra
    return service
  }

  private func text(_ request: [String: Any]) -> String {
    (request["messages"] as? [[String: Any]])?.last?["content"] as? String ?? ""
  }

  private func coordinator(_ list: [TranslateService]) throws -> TranslateCoordinator {
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: list),
      history: try HistoryStore(db: Database(path: ":memory:")))
    coordinator.collapsed = { [] }
    coordinator.incremental = true
    return coordinator
  }

  private func settle(_ coordinator: TranslateCoordinator) async throws {
    for _ in 0..<4000 where coordinator.isRunning { try await Task.sleep(for: .milliseconds(5)) }
    #expect(!coordinator.isRunning)
  }

  /// 三家服务一起：各自收到的都是接长了的整篇；翻的途中卡片不空、不变短；翻着又接；断了留着上一次的、重试发整篇；截断后再接能补全；
  /// 历史只有一条、收藏还在
  @Test func everyServiceGetsTheWholeText() async throws {
    try await reset()
    let kinds = [TranslateService.AIProtocol.openai, .azure, .anthropic]
    let names = kinds.map { "\($0)" }
    let coordinator = try coordinator(kinds.map { service("\($0)", $0) })
    // 每 2 毫秒看一眼：接上以后哪张卡空过、变短过（和接上那一刻比；翻完换成更短的不算）
    var floors: [String: Int] = [:]
    var dips: [String] = []
    let watch = Task {
      while !Task.isCancelled {
        for card in coordinator.cards {
          let length = card.text?.utf16.count ?? 0
          if let floor = floors[card.id], length < floor {
            dips.append("\(card.service.name) \(length) < \(floor)")
          }
        }
        try? await Task.sleep(for: .milliseconds(2))
      }
    }
    defer { watch.cancel() }
    func bring(_ text: String) {
      for card in coordinator.cards { floors[card.id] = card.text?.utf16.count ?? 0 }
      coordinator.translate(text, fromCopy: true)
    }
    func whole(_ pieces: String...) -> String { pieces.joined(separator: "\n\n") }
    func translated(_ text: String) -> String { "译：" + text.uppercased() }
    let (a, b, c) = ("First piece here.", "Slow second SLOW piece.", "Third piece here.")
    bring(a)
    try await settle(coordinator)
    #expect(coordinator.cards.allSatisfy { $0.state == .done(translated(a)) })
    coordinator.toggleFavorite()
    // 翻着又接：第二段在慢慢出，出到比上一次长了再来第三段
    bring(b)
    for _ in 0..<2000
    where coordinator.cards.contains(where: { ($0.text?.count ?? 0) <= translated(a).count }) {
      try await Task.sleep(for: .milliseconds(5))
    }
    bring(c)
    try await settle(coordinator)
    let abc = whole(a, b, c)
    #expect(coordinator.cards.map(\.state) == names.map { _ in .done(translated(abc)) })
    // 断一次：上一次的留着，重试发整篇
    let d = "This will BREAK once."
    bring(d)
    try await settle(coordinator)
    #expect(coordinator.cards.allSatisfy { $0.text == translated(abc) })
    for card in coordinator.cards {
      guard case .failed(let error) = card.state else {
        Issue.record("\(card.state)")
        continue
      }
      #expect(error.status == 503)
    }
    for card in coordinator.cards { coordinator.retry(card.id) }
    try await settle(coordinator)
    let abcd = whole(abc, d)
    #expect(coordinator.cards.map(\.state) == names.map { _ in .done(translated(abcd)) })
    // 截断：假服务只给一半；再接一段整篇重来
    let e = "CUT this one short."
    floors = [:]  // 只给一半，本来就会变短
    coordinator.translate(e, fromCopy: true)
    try await settle(coordinator)
    for card in coordinator.cards {
      guard case .truncated(let text, .truncated) = card.state else {
        Issue.record("\(card.state)")
        continue
      }
      #expect(translated(whole(abcd, e)).hasPrefix(text) && !text.isEmpty)
    }
    let f = "Last piece here."
    bring(f)
    try await settle(coordinator)
    let all = whole(abcd, e, f)
    #expect(coordinator.cards.map(\.state) == names.map { _ in .done(translated(all)) })
    #expect(dips == [])
    let received = try await requests()
    for name in names {
      #expect(
        received.filter { $0["model"] as? String == name }.map(text) == [
          a, whole(a, b), abc, abcd, abcd, whole(abcd, e), all,
        ], "\(name)")
    }
    guard UserDefaults.standard.bool(forKey: Prefs.translateHistoryEnabled) else { return }
    let entries = coordinator.history.search("")
    #expect(entries.count == 1 && entries.first?.favorite == true)
    #expect(entries.first?.source == all && entries.first?.result == translated(all))
  }

  /// 请求体里真的带着用户写的，撞了听用户的；服务商不认的原话摆出来、不悄悄去掉再发
  @Test func extraParametersReachTheService() async throws {
    try await reset()
    let extra =
      #"{"temperature": 0.3, "max_tokens": 900, "thinking": {"type": "enabled"}, "logprobs": true}"#
    let request = TranslateRequest(text: "Hello there my friend", from: nil, to: .zhHans)
    for aiProtocol in [TranslateService.AIProtocol.openai, .azure, .anthropic] {
      let service = service("\(aiProtocol)", aiProtocol, extra: extra)
      var last = ""
      for try await text in service.translate(request) { last = text }
      #expect(last == "译：HELLO THERE MY FRIEND")
    }
    let received = try await requests()
    #expect(received.compactMap { $0["model"] as? String } == ["openai", "azure", "anthropic"])
    for body in received {
      #expect(body["temperature"] as? Double == 0.3 && body["max_tokens"] as? Int == 900)
      #expect((body["thinking"] as? [String: String]) == ["type": "enabled"])
      #expect(body["logprobs"] as? Bool == true && body["stream"] as? Bool == true)
      #expect(body["reasoning_effort"] == nil && body["enable_thinking"] == nil)
    }
    try await reset()
    let bad = service("bad", extra: #"{"bogus_param": 1}"#)
    await #expect {
      for try await _ in bad.translate(request) {}
    } throws: {
      ($0 as? TranslateError)?.message.contains("Unknown parameter: 'bogus_param'.") == true
    }
    #expect(try await requests().allSatisfy { $0["bogus_param"] as? Int == 1 })
  }
}
