// 增量翻译和附加请求参数对着本机的假服务真跑一遍（按需，几秒，不用密钥——本机地址不要、不连外网）：真的 URLSession、三种协议的请求体、断了重试、
// 截断、服务商不认的参数。假服务是 windows 分支上的 `windows/tools/fake-ai-server.py`（Python 标准库，只听 127.0.0.1）：
//   git show origin/windows:windows/tools/fake-ai-server.py > <临时目录>/fake-ai-server.py && python3 <那个文件> 18923
// 再带 TEST_RUNNER_KITTY_LIVE_APPEND=http://127.0.0.1:18923 跑这几条。它的译文是「译：」+ 原文转大写，原文里的记号定怎么答：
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

  /// 三家服务一起：各自只收到新的那段；翻着又接；一段断了只重试那段；截断的不拦后面的；整篇重翻
  @Test func eachServiceOnlyGetsTheNewPiece() async throws {
    try await reset()
    let kinds = [TranslateService.AIProtocol.openai, .azure, .anthropic]
    let names = kinds.map { "\($0)" }
    let coordinator = try coordinator(kinds.map { service("\($0)", $0) })
    coordinator.translate("Slow first SLOW piece.", fromCopy: true)
    for _ in 0..<2000 where coordinator.cards.first?.text?.isEmpty != false {
      try await Task.sleep(for: .milliseconds(5))
    }
    coordinator.translate("Second piece here.", fromCopy: true)
    coordinator.translate("Third piece here.", fromCopy: true)
    #expect(coordinator.cards.allSatisfy { $0.state.text?.hasPrefix("译：") == true })
    try await settle(coordinator)
    let first = "译：SLOW FIRST SLOW PIECE.\n\n译：SECOND PIECE HERE.\n\nTHIRD PIECE HERE."
    #expect(coordinator.cards.map(\.state) == names.map { _ in .done(first) })
    coordinator.translate("This will BREAK once.", fromCopy: true)
    try await settle(coordinator)
    #expect(coordinator.cards.allSatisfy { $0.text == first })
    for card in coordinator.cards {
      guard case .failed(let error) = card.state else {
        Issue.record("\(card.state)")
        continue
      }
      #expect(error.status == 503)
    }
    for name in names {
      coordinator.retry(try #require(coordinator.cards.first { $0.service.name == name }).id)
    }
    try await settle(coordinator)
    let second = first + "\n\n译：THIS WILL BREAK ONCE."
    #expect(coordinator.cards.map(\.state) == names.map { _ in .done(second) })
    coordinator.translate("CUT this one short.", fromCopy: true)
    // 等这一段都发出去、出了字再接（马上接的话两段会合成一段发，那是对的）
    for _ in 0..<2000 where coordinator.cards.contains(where: { $0.text == second }) {
      try await Task.sleep(for: .milliseconds(5))
    }
    coordinator.translate("Last piece here.", fromCopy: true)
    try await settle(coordinator)
    for card in coordinator.cards {
      guard case .truncated(let text, let reason) = card.state else {
        Issue.record("\(card.state)")
        continue
      }
      #expect(text.hasPrefix(second) && text.hasSuffix("LAST PIECE HERE.") && reason == .truncated)
    }
    let received = try await requests()
    for name in names {
      #expect(
        received.filter { $0["model"] as? String == name }.map(text) == [
          "Slow first SLOW piece.", "Second piece here.\n\nThird piece here.",
          "This will BREAK once.", "This will BREAK once.",
          "CUT this one short.", "Last piece here.",
        ], "\(name)")
    }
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
