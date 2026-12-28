// AI 服务的附加请求参数（Translate/Providers/ExtraBody，用例和 Windows 的 ExtraBodyTests.cs 对着）：读和报错的位置、撞了听谁的、
// 并进请求体时用户写的字一个不变、长文切段的上限；另有短时缓存、导出导入、同步里不带它，和经假网关真发一遍。
// 三种协议经 AIService.chat 拼出来的请求体在 TranslateAppendLiveTests（按需，本机假服务）。

import Foundation
import Testing

@testable import KittyTools

struct ExtraBodyTests {
  private func problem(_ text: String) -> ExtraBody.Problem? {
    do throws(ExtraBody.Problem) {
      _ = try ExtraBody.read(text)
      return nil
    } catch {
      return error
    }
  }

  private func isSyntax(_ text: String) -> Bool {
    if case .syntax = problem(text) { true } else { false }
  }

  private func object(_ data: Data?) throws -> NSDictionary {
    let data = try #require(data)
    return try #require(JSONSerialization.jsonObject(with: data) as? NSDictionary)
  }

  @Test func emptyIsNothing() throws {
    for text in [nil, "", "  ", "\r\r", "{}", " { } "] {
      #expect(try ExtraBody.read(text) == nil)
      #expect(ExtraBody.cleaned(text) == nil)
    }
  }

  @Test func readsAnObject() throws {
    let text =
      "{\r  \"temperature\": 0.30,\r\n  \"top_p\": 1e-1,\n \"stop\": [\"。\"], \"thinking\": {\"type\": \"enabled\"}\r}\n"
    let extra = try #require(try ExtraBody.read(text))
    #expect(extra.names == ["temperature", "top_p", "stop", "thinking"])
    #expect(!extra.text.utf8.contains(0x0D) && extra.text.hasSuffix("}"))
    #expect(ExtraBody.cleaned("  {\"a\": 1}\r") == "{\"a\": 1}")
    #expect(ExtraBody.cleaned("{\"a\": }") == nil)
    #expect(
      try ExtraBody.read(#"{"a": [[], {}, [1, -0.5E+3, null, true, false, "\"\\\u4f60"]]}"#) != nil)
  }

  @Test func syntaxErrorsSayWhere() {
    #expect(problem("{\"temperature\": }") == .syntax(line: 1, column: 17))
    // 末尾逗号：停在后面的 }
    #expect(problem("{\r  \"top_p\": 0.5,\r}") == .syntax(line: 3, column: 1))
    // 中文引号；前面有汉字时按字数、不按字节数
    #expect(problem("{“top_p”: 1}") == .syntax(line: 1, column: 2))
    #expect(problem("{\"stop\": \"句号\"，\"n\": 1}") == .syntax(line: 1, column: 14))
    #expect(problem("{\"a\": 1") == .syntax(line: 1, column: 8))  // 没写完：停在末尾
    #expect(problem("\n\n {\"a\": x}") == .syntax(line: 3, column: 8))  // 前面的空行也算
    for text in [
      "{\"a\": 1} {}", "{\"a\": 1 // 注释\n}", "temperature: 0.3", "{'a': 1}", "{\"a\": 01}",
      "{\"a\": .5}", "{\"a\": 1.}", "{\"a\": +1}", "{\"a\": NaN}", "{\"a\": True}", "{\"a\" 1}",
      "{\"a\": [1,]}", "{\"a\": \"\\x\"}", "{\"a\": \"一行\n两行\"}", "{\"a\": \"没关", "{", "[",
      "{\"a\": 1}\u{A0}", String(repeating: "[", count: 3000),
    ] {
      #expect(isSyntax(text), "\(text.prefix(40))")
    }
    // 半个字（孤立的代理对）：在这里就拦下
    #expect(problem("{\n\"a\": \"\\ud800\"}") == .syntax(line: 2, column: 6))
  }

  @Test func onlyObjectsWithoutReservedOrRepeatedFields() throws {
    for text in ["[1]", "0.3", "\"temperature\"", "null", "[{\"a\": 1}]"] {
      #expect(problem(text) == .notObject, "\(text)")
    }
    for name in ["model", "messages", "stream", "system"] {
      #expect(problem("{\"top_p\": 1, \"\(name)\": 1}") == .reserved(name))
    }
    #expect(problem(#"{"mod\u0065l": "x"}"#) == .reserved("model"))  // 转义写的也认
    // 只管最外层、名字要一样
    let nested = #"{"stream_options": {"include_usage": true}, "metadata": {"model": "x"}}"#
    #expect(try ExtraBody.read(nested)?.names == ["stream_options", "metadata"])
    #expect(problem(#"{"top_p": 1, "top_p": 0.5}"#) == .duplicate("top_p"))
    #expect(problem(#"{"x": {"a": 1, "a": 2}}"#) == .duplicate("a"))
    #expect(problem(#"{"x": {"a": 1}, "a": 2}"#) == nil)  // 不同层同名不算
    #expect(
      problem("{\"a\": \"" + String(repeating: "x", count: ExtraBody.maxLength) + "\"}") == .tooLong
    )
  }

  @Test func userFieldsWin() throws {
    let fields = { (text: String) in try #require(try ExtraBody.read(text)) }
    #expect(try !fields(#"{"temperature": 0}"#).ownsThinking)
    for name in [
      "thinking", "reasoning", "reasoning_effort", "enable_thinking", "thinking_budget",
      "chat_template_kwargs",
    ] {
      #expect(try fields("{\"\(name)\": null}").ownsThinking, "\(name)")
    }
    let completion = try fields(#"{"max_completion_tokens": 2000}"#)
    #expect(completion.ownsOutputLimit(.openai) && completion.ownsOutputLimit(.azure))
    #expect(!completion.ownsOutputLimit(.anthropic))  // 必填的 max_tokens 照发我们的
    #expect(try fields(#"{"max_tokens": 8000}"#).ownsOutputLimit(.anthropic))

    let extra = try fields(
      #"{"max_tokens": 100, "thinking": {"type": "enabled", "budget_tokens": 1024}, "user": null}"#)
    let body: [String: Any] = [
      "model": "m", "stream": true, "thinking": ["type": "disabled"], "max_tokens": 4096,
    ]
    #expect(
      try object(extra.merged(into: body)) == [
        "model": "m", "stream": true, "max_tokens": 100, "user": NSNull(),
        "thinking": ["type": "enabled", "budget_tokens": 1024] as NSDictionary,
      ] as NSDictionary)
  }

  /// 发出去的就是用户写的那几个字：解开再编的话 0.3 会变成 0.29999999999999999，很大的整数会变成 1e+21 这种写法
  @Test func numbersGoOutAsWritten() throws {
    let text =
      #"{"temperature": 0.3, "seed": 9007199254740993123456, "top_p": 1e-1, "logprobs": true}"#
    let extra = try #require(try ExtraBody.read(text))
    let data = try #require(extra.merged(into: ["model": "m", "logprobs": false]))
    #expect(String(decoding: data, as: UTF8.self) == #"{"model":"m","# + text.dropFirst())
  }

  @Test func longTextFollowsTheUsersLimit() throws {
    let tokens = { (text: String, aiProtocol: TranslateService.AIProtocol, standard: Int?) in
      try #require(try ExtraBody.read(text)).outputTokens(aiProtocol, standard: standard)
    }
    #expect(try tokens(#"{"top_p": 1}"#, .openai, 4096) == 4096)
    #expect(try tokens(#"{"max_tokens": 16000}"#, .openai, 4096) == 16000)
    #expect(try tokens(#"{"max_completion_tokens": 16000}"#, .openai, nil) == 16000)  // 官方地址原来不切
    #expect(try tokens(#"{"max_completion_tokens": 16000}"#, .anthropic, 4096) == 4096)
    #expect(try tokens(#"{"max_tokens": 10}"#, .openai, 4096) == ExtraBody.minOutputTokens)
    #expect(try tokens(#"{"max_tokens": "很多"}"#, .openai, 4096) == 4096)
    #expect(try tokens(#"{"max_tokens": -1}"#, .openai, nil) == nil)

    var service = TranslateService.newAI()
    service.baseURL = "https://api.deepseek.com"
    service.extraBody = #"{"max_tokens": 8192}"#
    #expect(service.outputTokens == 8192)
    service.extraBody = "{写错了"  // 偏好被手改坏了：当没写
    #expect(service.outputTokens == 4096)
  }

  /// 每一句都点得出是哪里（设置页框下的红字）
  @Test func problemsReadAsSentences() {
    #expect(
      ExtraBody.Problem.syntax(line: 1200, column: 3).message == "第 1200 行第 3 个字附近写错了，不是正确的 JSON。")
    #expect(ExtraBody.Problem.reserved("model").message == "「model」由程序填，不能写在这里。")
  }

  // MARK: 发请求

  /// 经假网关真的发一遍 chatStream：换带法时去掉的只是我们自己带的（思考档、max_tokens），用户写的每一次都在；
  /// 服务不认用户写的，报出来的就是它的原话
  @Test func rejectedParametersAreShownNotDropped() async throws {
    let host = "e\(UUID().uuidString.prefix(8).lowercased()).kitty-gateway.test"
    let url = URL(string: "https://\(host)/v1/chat/completions")!
    let said = "Unknown parameter: 'bogus_param'."
    let no = (400, #"{"error":{"message":"\#(said)"}}"#)
    FakeGateway.serve(host, [no, no, no, no])
    defer { FakeGateway.serve(host, nil) }
    let extra = try #require(
      try ExtraBody.read(#"{"bogus_param": 1, "temperature": 0.3, "max_tokens": 9000}"#))
    let stream = AIService.chatStream(
      url: url, headers: [:], body: ["model": "m", "stream": true],
      tiers: AIService.tiers(url, .openai, "m"), model: "m", extra: extra,
      delta: AIService.openAIDelta)
    await #expect { for try await _ in stream {} } throws: {
      ($0 as? TranslateError)?.message.contains(said) == true
    }
    let sent = FakeGateway.bodies(host)
    #expect(sent.count == 2)  // 我们的思考档换了一种带法再试过
    for body in sent {
      #expect(
        String(decoding: body, as: UTF8.self).hasSuffix(
          #""bogus_param": 1, "temperature": 0.3, "max_tokens": 9000}"#))
    }
    #expect(try object(sent.last)["reasoning_effort"] == nil)
  }

  /// 说明里提到 max_tokens、而那一项是用户写的：不去掉，照原话报
  @Test func usersOutputLimitIsNeverDropped() async throws {
    let host = "l\(UUID().uuidString.prefix(8).lowercased()).kitty-gateway.test"
    let url = URL(string: "https://\(host)/v1/chat/completions")!
    let no = (400, #"{"error":{"message":"max_tokens is too large: 999999"}}"#)
    FakeGateway.serve(host, [no, no, no])
    defer { FakeGateway.serve(host, nil) }
    let extra = try #require(try ExtraBody.read(#"{"max_tokens": 999999, "thinking": null}"#))
    let stream = AIService.chatStream(
      url: url, headers: [:], body: ["model": "m", "stream": true], tiers: [[:]], model: "m",
      extra: extra, delta: AIService.openAIDelta)
    await #expect { for try await _ in stream {} } throws: {
      ($0 as? TranslateError)?.message.contains("too large") == true
    }
    #expect(FakeGateway.bodies(host).count == 1)
  }

  /// 改了参数：5 分钟内的短时缓存不还旧结果
  @Test func changingParametersMissesTheCache() {
    var service = TranslateService.newAI()
    let request = TranslateRequest(text: "Hello", from: .en, to: .zhHans)
    var cache = TranslateCache()
    cache.store("你好", for: .init(service: service, request: request), now: .now)
    #expect(cache.text(for: .init(service: service, request: request), now: .now) == "你好")
    service.extraBody = #"{"temperature": 1}"#
    #expect(cache.text(for: .init(service: service, request: request), now: .now) == nil)
  }

  // MARK: 导出导入、同步

  @Test func exportedAndImported() throws {
    var service = TranslateService.newAI()
    service.extraBody = #"{"temperature": 0.3}"#
    var archive = SettingsArchive(
      version: "1", exportedAt: Date(timeIntervalSince1970: 1_800_000_000))
    let read = { (service: TranslateService) in
      archive.translateServices = [service]
      return try #require(try SettingsArchive.read(try archive.encoded()).translateServices?.first)
    }
    #expect(try read(service).extraBody == service.extraBody)
    // 键名和 Windows 一样；没写就没有这个键
    let encoder = JSONEncoder()
    #expect(String(decoding: try encoder.encode(service), as: UTF8.self).contains("\"extraBody\""))
    #expect(
      !String(decoding: try encoder.encode(TranslateService.newAI()), as: UTF8.self)
        .contains("extraBody"))
    // Windows 导出的文件换行是 \r\n 也读得了；写得不对的、不是自建 AI 服务的当没写
    var file = service
    file.extraBody = "{\r\n\"top_p\": 0.5\r\n}\r\n"
    #expect(try read(file).extraBody == "{\n\"top_p\": 0.5\n}")
    for bad in [#"{"model": "x"}"#, "{“a”: 1}", "[1]", "{}"] {
      file.extraBody = bad
      #expect(try read(file).extraBody == nil, "\(bad)")
    }
    var zhipu = TranslateService.zhipu
    zhipu.extraBody = service.extraBody
    #expect(try read(zhipu).extraBody == nil)

    // 文件里没有这一项（旧版本导出的、写错的）：留着本机写的；文件里有就用文件的
    var bare = service
    bare.extraBody = nil
    #expect(
      SettingsArchive.mergeServices([bare], into: [service]).first?.extraBody == service.extraBody)
    file.extraBody = #"{"top_p": 1}"#
    #expect(
      SettingsArchive.mergeServices([file], into: [service]).first?.extraBody == file.extraBody)
  }

  /// 不进同步：发出去的和没写时一字不差，落下来时本机写的还在；第一次合去重时搬给留下的那个
  @Test func neverSynced() throws {
    let suite = TestDefaults.name("extra-body")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    var service = TranslateService.newAI()
    service.baseURL = "https://llm.example.com/v1"
    service.model = "m1"
    let store = TranslateServiceStore(services: [.zhipu, service])
    let sync = TranslateServiceSync(store: store, defaults: defaults)
    let before = sync.syncValues()
    store.services[1].extraBody = #"{"temperature": 0.3}"#
    #expect(sync.syncValues() == before)

    let ledger = SyncRecords.Ledger()
    let encode = { (service: TranslateService) in
      String(decoding: try SyncRecords.encoder.encode(service), as: UTF8.self)
    }
    // 别的电脑改了模型
    var changed = service
    changed.model = "m2"
    #expect(
      sync.applySync([service.id: try encode(changed)], ledger: ledger, library: "L") == .saved)
    #expect(store.services[1].model == "m2")
    #expect(store.services[1].extraBody == #"{"temperature": 0.3}"#)
    // 别处新来的一个：没有
    var other = TranslateService.newAI()
    other.baseURL = "https://other.example.com/v1"
    #expect(sync.applySync([other.id: try encode(other)], ledger: ledger, library: "L") == .saved)
    #expect(store.services.first { $0.id == other.id }?.extraBody == nil)
    // 第一次合去重：同协议、同地址、同模型的只留文件夹里那个，本机写的搬过去；留下的那个已经写过就不盖
    var kept = TranslateService.newAI()
    kept.baseURL = service.baseURL
    kept.model = "m2"
    let merged: [String: String?] = [service.id: nil, kept.id: try encode(kept)]
    #expect(sync.applySync(merged, ledger: ledger, library: "L") == .saved)
    #expect(!store.services.contains { $0.id == service.id })
    #expect(store.services.first { $0.id == kept.id }?.extraBody == #"{"temperature": 0.3}"#)
    // 带着它的是以后的版本写的：整类停下，不落、不把别人写的清掉
    var newer = kept
    newer.extraBody = #"{"top_p": 1}"#
    #expect(sync.applySync([kept.id: try encode(newer)], ledger: ledger, library: "L") == .newer)
  }
}
