// 翻译相关单测：语言解析、流式文本清洗、AI 服务地址 / 参数、局域网判断、翻译历史（存储、撤销删除、列表分组与选中）、
// 「翻译 ↩」胶囊的出现条件、服务 logo 都在 asset catalog 里、按地址 / 名字认厂商与官网图标（第 13 批）、结果卡片正文的高度上限、浮窗放得下前三张卡（2026-10-03）、
// 等待卡的循环动效只动图层的变换（第二轮体检第 1 批）、生成中光标的位置（第 1b 批）、历史行的时间补零（第 1c 批）；
// 体检第 4 批：复制即译过滤、自动复制按来源、截断与思考的流约定、错误种类、划词没取到、输入翻译再打开、⌘D 收藏、
// 历史 ⌘K 与分页、浮窗跟随鼠标、历史保留档位升级、朗读声线；
// 结果卡片的 Markdown（块级，2026-10-29）；划词取词什么时候不用 ⌘C 兜底（issue #81）；大模型参数被拒时怎么重发（2026-12-10）；
// 以及按需启用的联网冒烟测试（TEST_RUNNER_KITTY_LIVE_TRANSLATE=1，用内置智谱 key 真翻一句）。

import AVFoundation
import AppKit
import Carbon.HIToolbox
import Foundation
import Observation
import SwiftUI
import Synchronization
import Testing

@testable import KittyTools

struct LanguageTests {
  private func resolve(_ source: Lang?, _ target: Lang?, detected: Lang?) -> Lang.Plan {
    Lang.resolve(source: source, target: target, detected: detected, first: .zhHans, second: .en)
  }

  @Test func autoTargetUsesFirstAndSecondLanguage() {
    #expect(resolve(nil, nil, detected: .zhHans) == .init(from: nil, to: .en))
    #expect(resolve(nil, nil, detected: .zhHant) == .init(from: nil, to: .en))  // 简繁算同一种
    #expect(resolve(nil, nil, detected: .ja) == .init(from: nil, to: .zhHans))
    #expect(resolve(nil, nil, detected: nil) == .init(from: nil, to: .zhHans))  // 纯数字等
    // 源自动时不把本地检测结果发给服务，让服务自己识别
    #expect(resolve(nil, .ja, detected: .en) == .init(from: nil, to: .ja))
  }

  @Test func fixedTargetEqualToTextFallsBackToAuto() {
    // 源自动、目标日语、原文日语：改译第一语言并标记，界面写「原文已是日语」
    #expect(resolve(nil, .ja, detected: .ja) == .init(from: nil, to: .zhHans, fellBack: true))
    #expect(resolve(nil, .zhHans, detected: .zhHans) == .init(to: .en, fellBack: true))
    // 简体原文、目标繁体是用户要的转换，照做
    #expect(resolve(nil, .zhHant, detected: .zhHans) == .init(from: nil, to: .zhHant))
  }

  @Test func fixedSourceIsTrusted() {
    // 「英文 → 日语」照所选发出（原文不符只在界面提示，不改方向）
    #expect(resolve(.en, .ja, detected: .zhHans) == .init(from: .en, to: .ja))
    #expect(resolve(.en, nil, detected: .zhHans) == .init(from: .en, to: .zhHans))
    #expect(resolve(.zhHans, nil, detected: .ja) == .init(from: .zhHans, to: .en))
    // 旧设置留下的「英 → 英」：目标按自动处理
    #expect(resolve(.en, .en, detected: .en) == .init(from: .en, to: .zhHans))
  }

  @Test func preferredPairNeverRepeats() {
    #expect(Lang.pair(first: nil, second: nil) == (.zhHans, .en))
    #expect(Lang.pair(first: "ja", second: "ja") == (.ja, .en))
    #expect(Lang.pair(first: "en", second: "en") == (.en, .zhHans))
    #expect(Lang.pair(first: "zh-Hans", second: "zh-Hant") == (.zhHans, .en))
  }

  @Test func detection() {
    let preferred: [Lang] = [.zhHans, .en]
    #expect(Lang.detect("今天天气很好，我们去公园散步吧") == .zhHans)
    #expect(Lang.detect("The quick brown fox jumps over the lazy dog") == .en)
    #expect(Lang.detect("こんにちは、元気ですか") == .ja)
    // 短文本靠第一 / 第二语言的先验：不加先验时「你好」判成繁体、「API」判成意大利语，「猫」会译成中文
    #expect(Lang.detect("你好", preferring: preferred) == .zhHans)
    #expect(Lang.detect("猫", preferring: preferred) == .zhHans)
    #expect(Lang.detect("API", preferring: preferred) == .en)
    // 证据足够时先验不会盖过实际语言
    #expect(Lang.detect("東京", preferring: preferred) == .ja)
    #expect(Lang.detect("頭髮", preferring: preferred) == .zhHant)
    #expect(Lang.detect("Bonjour", preferring: preferred) == .fr)
    #expect(Lang.detect("12345", preferring: preferred) == nil)
    // 中文里夹英文词：只看中文部分（否则判成英语 / 德语，自动模式会中译中）
    #expect(Lang.detect("请帮我 review 一下这个 PR", preferring: preferred) == .zhHans)
    #expect(Lang.detect("iPhone 17 Pro Max 发布了", preferring: preferred) == .zhHans)
    #expect(Lang.detect("このアプリは iPhone で動く", preferring: preferred) == .ja)
    #expect(Lang.detect("The word 猫 means cat in Chinese", preferring: preferred) == .en)
    // X1 加的语言：整句认得出，先验也盖不过
    #expect(Lang.detect("Hôm nay trời đẹp, chúng ta đi dạo nhé", preferring: preferred) == .vi)
    #expect(Lang.detect("วันนี้อากาศดีมาก เราไปเดินเล่นกันเถอะ", preferring: preferred) == .th)
    #expect(Lang.detect("اليوم الطقس جميل جدا، لنذهب في نزهة", preferring: preferred) == .ar)
    #expect(
      Lang.detect("Bugün hava çok güzel, haydi yürüyüşe çıkalım", preferring: preferred) == .tr)
    #expect(
      Lang.detect("Vandaag is het mooi weer, laten we gaan wandelen", preferring: preferred) == .nl)
  }

  /// 每种语言的四个映射都齐（加语言漏了一处编不过，这里查原值和名字不重复、朗读码带地区）
  @Test func everyLanguageIsComplete() {
    #expect(Lang.allCases.count == 30)
    #expect(Set(Lang.allCases.map(\.englishName)).count == Lang.allCases.count)
    #expect(Set(Lang.allCases.map(\.chineseName)).count == Lang.allCases.count)
    #expect(Lang.allCases.allSatisfy { $0.speechCode.contains("-") })
  }
}

struct LongTextTests {
  private func joined(_ pieces: [LongText.Piece]) -> String {
    pieces.map { $0.text + $0.separator }.joined()
  }

  @Test func shortTextIsOnePiece() {
    let text = "Hello world.\n\nSecond paragraph."
    #expect(LongText.split(text, budget: 100) == [.init(text: text, separator: "")])
  }

  @Test func splitsAtParagraphsAndRejoins() {
    let paragraph = String(repeating: "这是一句很长的中文。", count: 30)  // 300 字
    let text = [paragraph, paragraph, paragraph].joined(separator: "\n\n")
    let pieces = LongText.split(text, budget: 614)
    #expect(pieces.count == 2)
    #expect(joined(pieces) == text)
    #expect(pieces[0].separator == "\n\n" && !pieces[0].text.hasSuffix("\n"))
    #expect(pieces.allSatisfy { LongText.weight($0.text) <= 614 })
  }

  @Test func longLineSplitsAtSentencesThenHard() {
    let sentence = "The quick brown fox jumps over the lazy dog. "  // 36 个非空白字，约 12
    let line = String(repeating: sentence, count: 20)
    let pieces = LongText.split(line, budget: 50)
    #expect(joined(pieces) == line)
    #expect(pieces.allSatisfy { LongText.weight($0.text) <= 50 && $0.text.hasSuffix(".") })
    // 一整句都没有句号：按空白硬切
    let run = String(repeating: "word ", count: 400)
    let hard = LongText.split(run, budget: 30)
    #expect(joined(hard) == run && hard.count > 1)
    #expect(hard.allSatisfy { LongText.weight($0.text) <= 30 && !$0.text.hasPrefix(" ") })
    // 3.14 这种句中的点不切
    #expect(
      LongText.split("Pi is 3.14 and e is 2.71. Next sentence here.", budget: 8).first?.text
        == "Pi is 3.14 and e is 2.71.")
  }

  @Test func weightCountsDenseScriptsHigher() {
    #expect(LongText.weight("你好世界") == 4)
    #expect(LongText.weight("abc def") == 2)
    #expect(LongText.weight("สวัสดี") == 6)
  }

  @Test func streamAppendsPiecesAndStopsOnError() async throws {
    let pieces = [LongText.Piece(text: "a", separator: "\n\n"), .init(text: "b", separator: "")]
    let request = TranslateRequest(text: "a\n\nb", from: nil, to: .zhHans)
    let stream = LongText.stream(request, pieces: pieces) { part in
      AsyncThrowingStream { continuation in
        continuation.yield("")  // 思考中
        continuation.yield(part.text.uppercased() + "1")
        continuation.yield(part.text.uppercased() + "12")
        continuation.finish()
      }
    }
    var seen: [String] = []
    for try await text in stream { seen.append(text) }
    #expect(seen == ["", "A1", "A12", "A12\n\n", "A12\n\nB1", "A12\n\nB12"])
    // 第二段被截断：前面的照给，截断照样抛出来
    let truncated = LongText.stream(request, pieces: pieces) { part in
      AsyncThrowingStream { continuation in
        continuation.yield(part.text)
        if part.text == "b" { continuation.finish(throwing: TranslateError.truncated) }
        continuation.finish()
      }
    }
    var last = ""
    await #expect(throws: TranslateError.truncated) {
      for try await text in truncated { last = text }
    }
    #expect(last == "a\n\nb")
  }

  /// 浮窗里的长文切成几段后每段照样是浮窗里的请求（附加要求只在浮窗里接：漏了的话原文一长附加要求就没了）
  @Test func piecesKeepInPanel() async throws {
    let pieces = [LongText.Piece(text: "a", separator: "\n\n"), .init(text: "b", separator: "")]
    for inPanel in [true, false] {
      let request = TranslateRequest(text: "a\n\nb", from: nil, to: .zhHans, inPanel: inPanel)
      let stream = LongText.stream(request, pieces: pieces) { part in
        AsyncThrowingStream { continuation in
          continuation.yield(part.inPanel ? "in" : "out")
          continuation.finish()
        }
      }
      var last = ""
      for try await text in stream { last = text }
      #expect(last == (inPanel ? "in\n\nin" : "out\n\nout"))
    }
  }

  @Test func onlyLanguageModelsSplit() {
    #expect(TranslateService.zhipu.outputTokens == 1024)
    #expect(TranslateService.builtin(.deepl).outputTokens == nil)
    var ai = TranslateService.newAI()
    ai.baseURL = "https://api.openai.com/v1"
    #expect(ai.outputTokens == nil)
    ai.baseURL = "https://api.deepseek.com"
    #expect(ai.outputTokens == 4096)
  }
}

struct StreamingTextTests {
  @Test func stripsLeadingThinkEvenWhenSplit() {
    var text = StreamingText()
    for piece in ["<thi", "nk>让我想想", "</think>\n\n你好"] { text.append(piece) }
    #expect(text.visible == "你好")
    var partial = StreamingText()
    partial.append("<th")
    #expect(partial.visible.isEmpty)  // 可能是开标签，先不显示
  }

  @Test func keepsInnerTagsAndStripsOuterQuotes() {
    var text = StreamingText()
    text.append("“你好，世界”")
    #expect(text.final == "你好，世界")
    var inner = StreamingText()
    inner.append("用 <think> 标签")
    #expect(inner.final == "用 <think> 标签")
    var quoted = StreamingText()
    quoted.append("\"a\" and \"b\"")
    #expect(quoted.final == "\"a\" and \"b\"")  // 不是整段包一层，不动
  }
}

struct AIServiceTests {
  @Test func endpoints() {
    let url = { (raw: String, proto: TranslateService.AIProtocol) in
      AIService.endpoint(raw, proto)?.absoluteString
    }
    #expect(
      url("https://api.openai.com/v1", .openai) == "https://api.openai.com/v1/chat/completions")
    #expect(url("api.deepseek.com", .openai) == "https://api.deepseek.com/v1/chat/completions")
    #expect(
      url("http://127.0.0.1:11434/v1/", .openai) == "http://127.0.0.1:11434/v1/chat/completions")
    #expect(
      url("https://x.com/v1/chat/completions", .openai) == "https://x.com/v1/chat/completions")
    #expect(
      url("https://r.openai.azure.com/openai/v1", .azure)
        == "https://r.openai.azure.com/openai/v1/chat/completions")
    #expect(
      url("https://api.ohmygpt.com/v1beta", .openai)
        == "https://api.ohmygpt.com/v1beta/chat/completions")
    #expect(url("", .anthropic) == "https://api.anthropic.com/v1/messages")
    #expect(url("", .openai) == nil)
  }

  @Test func maxTokensAndTiers() throws {
    let zhipu = try #require(URL(string: "https://open.bigmodel.cn/api/paas/v4/chat/completions"))
    let openAI = try #require(URL(string: "https://api.openai.com/v1/chat/completions"))
    let local = try #require(URL(string: "http://192.168.1.8:8000/v1/chat/completions"))
    #expect(AIService.maxTokens(zhipu, .openai) == 1024)
    #expect(AIService.maxTokens(openAI, .openai) == nil)
    #expect(AIService.maxTokens(local, .openai) == 4096)
    #expect(AIService.tiers(openAI, .openai, "gpt-4o").count == 1)  // 老模型什么都不带
    #expect(AIService.tiers(zhipu, .openai, "glm-4-flash").first?["thinking"] != nil)
    #expect(AIService.tiers(local, .openai, "qwen3").first?["chat_template_kwargs"] != nil)
    #expect(AIService.tiers(openAI, .openai, "gpt-5").last?.isEmpty == true)  // 最后一档兜底
  }

  /// 旧版模型网关不认我们多带的参数（2026-12-10 用户反馈，两句报错是原话）：思考参数被拒降一档（它报 500 也降），
  /// max_tokens 被拒去掉它；每一次请求的请求体照走一遍，锁住带什么、不带什么
  @Test func retriesWithoutRejectedParameters() throws {
    let gateway = try #require(URL(string: "https://llm.example.com/v1/chat/completions"))
    let tiers = AIService.tiers(gateway, .openai, "some-model")
    let base: [String: Any] = ["model": "some-model", "stream": true, "max_tokens": 4096]
    let reject = { (status: Int?, said: String) in
      TranslateError(message: "请求失败", status: status, serverMessage: said)
    }
    /// 照服务端的几次回复走一遍，交回每次发出去的请求体；nil 回复 = 这一次成功
    func walk(_ replies: [TranslateError?], canDrop: Bool = true) -> [[String: Any]] {
      var attempt = AIService.Attempt()
      var sent: [[String: Any]] = []
      for reply in replies {
        sent.append(
          AIService.requestBody(
            base, tier: tiers[attempt.tier], dropsMaxTokens: attempt.dropsMaxTokens))
        guard let reply,
          let next = AIService.retry(
            after: reply, attempt, model: "some-model", tiers: tiers.count,
            canDropMaxTokens: canDrop)
        else { break }
        attempt = next
      }
      return sent
    }

    // 报错 1：不认 reasoning_effort none，包成 500 → 第二次不带思考参数，max_tokens 照带
    let effort = reject(
      500,
      "litellm.APIConnectionError: Invalid reasoning effort: none Traceback (most recent call last):"
    )
    let first = walk([effort, nil])
    #expect(first.count == 2)
    #expect(first[0]["reasoning_effort"] as? String == "none")
    #expect(first[1]["reasoning_effort"] == nil && first[1]["max_tokens"] as? Int == 4096)

    // 报错 2：推理模型只认 max_completion_tokens → 去掉 max_tokens；接着 none 也不认（GPT-5）就再降一档
    let maxTokens = reject(
      400,
      "litellm.BadRequestError: OpenAIException - Unsupported parameter: 'max_tokens' is not "
        + "supported with this model. Use 'max_completion_tokens' instead.")
    let none = reject(400, "Unsupported value: 'reasoning_effort' does not support 'none'.")
    let second = walk([maxTokens, none, nil])
    #expect(second.count == 3)
    #expect(second[1]["max_tokens"] == nil && second[1]["reasoning_effort"] as? String == "none")
    #expect(second[2]["max_tokens"] == nil && second[2]["reasoning_effort"] == nil)
    #expect(
      second.allSatisfy { $0["model"] as? String == "some-model" && $0["stream"] as? Bool == true })
    #expect(second.allSatisfy { $0["max_completion_tokens"] == nil })

    // Anthropic 协议必填 max_tokens：不去掉，400 照常只降档
    let kept = walk([maxTokens, nil], canDrop: false)
    #expect(kept[1]["max_tokens"] as? Int == 4096 && kept[1]["reasoning_effort"] == nil)

    // 不重发的：到了最后一档、密钥 / 额度 / 超时 / 网关过载、没提到参数的 500、只是模型名里带关键词、
    // 自己的提示（「没有返回译文」里有「思考」）
    let retry = { (error: TranslateError, attempt: AIService.Attempt) in
      AIService.retry(
        after: error, attempt, model: "Kimi-K2-Thinking", tiers: 2, canDropMaxTokens: true)
    }
    #expect(retry(effort, AIService.Attempt(tier: 1, dropsMaxTokens: true)) == nil)
    for error in [
      reject(401, "Invalid reasoning effort"), reject(429, "Rate limit for reasoning models"),
      reject(503, "reasoning backend overloaded"), reject(500, "Internal server error"),
      reject(500, "model kimi-k2-thinking is overloaded"), TranslateError.emptyResult,
      TranslateError.truncated, TranslateError(message: "thinking 被关掉了", status: 500),
    ] {
      #expect(retry(error, AIService.Attempt()) == nil)
    }
    // 原来的规矩照旧：400 / 422 不看说明也降一档
    #expect(retry(reject(422, ""), AIService.Attempt()) == AIService.Attempt(tier: 1))
    // 模型名不带关键词时不动原话（名字只有一个字母也不会把「max_tokens」吃掉）
    #expect(
      AIService.retry(
        after: maxTokens, AIService.Attempt(), model: "m", tiers: 2, canDropMaxTokens: true)
        == AIService.Attempt(dropsMaxTokens: true))
  }

  /// 真的走一遍 chatStream（假网关 FakeGateway，不联网、不读钥匙串）：500「不认 none」→ 400「不认 max_tokens」→ 成功，
  /// 第二次翻译直接从记住的带法开始，只发一次；正文已经露出来以后流里再报错，不重发
  @Test func gatewayRetriesEndToEnd() async throws {
    let host = "g\(UUID().uuidString.prefix(8).lowercased()).kitty-gateway.test"
    let ok = #"data: {"choices":[{"delta":{"content":"你好"}}]}"# + "\n\ndata: [DONE]\n\n"
    FakeGateway.serve(
      host,
      [
        (
          500,
          #"{"error":{"message":"litellm.APIConnectionError: Invalid reasoning effort: none"}}"#
        ),
        (
          400,
          #"{"error":{"message":"litellm.BadRequestError: OpenAIException - Unsupported parameter: "#
            + #"'max_tokens' is not supported with this model. Use 'max_completion_tokens' instead."}}"#
        ),
        (200, ok), (200, ok),
      ])
    defer { FakeGateway.serve(host, nil) }
    let translate = { (host: String) in
      let url = URL(string: "https://\(host)/v1/chat/completions")!
      var last = ""
      for try await text in AIService.chatStream(
        url: url, headers: [:], body: ["model": "m", "stream": true, "max_tokens": 4096],
        tiers: AIService.tiers(url, .openai, "m"), model: "m", delta: AIService.openAIDelta)
      {
        last = text
      }
      return last
    }
    #expect(try await translate(host) == "你好")
    #expect(try await translate(host) == "你好")
    let sent = FakeGateway.bodies(host).map {
      (try? JSONSerialization.jsonObject(with: $0)) as? [String: Any] ?? [:]
    }
    try #require(sent.count == 4)
    #expect(sent[0]["reasoning_effort"] as? String == "none" && sent[0]["max_tokens"] != nil)
    #expect(sent[1]["reasoning_effort"] == nil && sent[1]["max_tokens"] != nil)
    for body in sent[2...] {
      #expect(body["reasoning_effort"] == nil && body["max_tokens"] == nil)
      #expect(body["model"] as? String == "m")
    }

    let broken = "b" + host.dropFirst()
    FakeGateway.serve(
      broken,
      [
        (
          200,
          #"data: {"choices":[{"delta":{"content":"半截"}}]}"# + "\n\n"
            + #"data: {"error":{"message":"reasoning stream broke"}}"# + "\n\n"
        ),
        (200, ok),
      ])
    defer { FakeGateway.serve(broken, nil) }
    await #expect(throws: TranslateError.self) { try await translate(broken) }
    #expect(FakeGateway.bodies(broken).count == 1)
  }

  /// OpenCode（Zen / Go）不带会话 ID 直接 400：只给 opencode.ai 加，一次运行里 ID 不变
  @Test func openCodeHeaders() {
    let headers = { (url: String) in AIService.openCodeHeaders(URL(string: url)!) }
    let go = headers("https://opencode.ai/zen/go/v1/chat/completions")
    #expect(UUID(uuidString: go["x-opencode-session"] ?? "") != nil)
    #expect(go["User-Agent"]?.wholeMatch(of: /KittyTools\/\d+(\.\d+)+/) != nil)
    #expect(headers("https://OpenCode.ai/zen/v1/messages") == go)
    for url in [
      "https://api.deepseek.com/v1/chat/completions", "https://notopencode.ai/v1",
      "http://127.0.0.1:8000/v1",
    ] {
      #expect(headers(url).isEmpty, "\(url)")
    }
  }

  /// 0.12.0 有过 TrustedRouter 预设，0.12.1 去掉了（PR #117 回退）：那一版存下的服务照样读得出来、编回去一字不差（同步按这个认）、
  /// 密钥账户名不变，请求和自己填地址的服务一样；菜单里不再有它，图标改取官网的
  @Test func removedPresetStillWorks() throws {
    let saved =
      #"{"aiProtocol":"openai","baseURL":"https://api.trustedrouter.com/v1","id":"ai:1a2b3c4d","isEnabled":true,"#
      + #""kind":"ai","model":"openai/gpt-6-luna","name":"TrustedRouter"}"#
    let service = try #require(SyncRecords.decodeExact(TranslateService.self, from: saved))
    #expect(service.account("apiKey") == "ai:1a2b3c4d.apiKey")
    #expect(!TranslateService.aiPresets.contains { $0.baseURL == service.baseURL })

    let url = try #require(AIService.endpoint(service.baseURL ?? "", .openai))
    #expect(url.absoluteString == "https://api.trustedrouter.com/v1/chat/completions")
    #expect(AIVendor(service: service) == nil)
    #expect(AIService.maxTokens(url, .openai) == 4096)
    let tiers = AIService.tiers(url, .openai, service.model ?? "")
    #expect(tiers.map { $0["reasoning_effort"] as? String } == ["none", nil])
    #expect(tiers.last?.isEmpty == true)
    #expect(ServiceTile.logo(for: service) == nil)
    #expect(ServiceIcons.site(for: service)?.absoluteString == "https://trustedrouter.com/")
  }

  @Test func localNetwork() {
    for host in [
      "http://localhost:1234", "http://127.0.0.1", "http://10.0.0.2", "http://172.20.1.1",
      "http://192.168.0.5", "http://nas.local", "http://mybox", "http://[::1]:8080",
    ] {
      #expect(HTTP.isLocalNetwork(URL(string: host)!), "\(host)")
    }
    for host in [
      "https://api.openai.com", "http://172.32.0.1", "https://8.8.8.8", "https://fcdn.example.com",
    ] {
      #expect(!HTTP.isLocalNetwork(URL(string: host)!), "\(host)")
    }
  }

  @Test(.enabled(if: ProcessInfo.processInfo.environment["KITTY_LIVE_TRANSLATE"] != nil))
  func liveZhipu() async throws {
    let request = TranslateRequest(text: "Hello, world", from: .en, to: .zhHans)
    var result = ""
    for try await text in TranslateService.zhipu.translate(request) { result = text }
    #expect(result.contains("你好"), "\(result)")
  }

  /// 截图盖回的合批（PR #69）：几段按行拼成一个请求，智谱交回的行数要对得上（对不上会整批改成逐段、多费一倍请求）
  @Test(.enabled(if: ProcessInfo.processInfo.environment["KITTY_LIVE_TRANSLATE"] != nil))
  func liveZhipuBatchKeepsLines() async throws {
    let texts = [
      "Pull requests", "Authored by me", "Review requests", "Open in Finder",
      "Show icon in menu bar", "When hidden, open Kitty Tools again to show Home.",
    ]
    let request = TranslateRequest(text: texts.joined(separator: "\n"), from: nil, to: .zhHans)
    var result = ""
    for try await text in TranslateService.zhipu.translate(request) { result = text }
    print("合批「\(texts.count) 段」→\n\(result)\n")
    #expect(AppDelegate.splitBatch(result, count: texts.count) != nil, "\(result)")
  }

  /// 截图盖回时网址、邮箱、@账号照原样（2026-12-30）：打印译文，看真的服务会不会改它们、改了拆开翻的结果（微软，不用密钥）
  @Test(.enabled(if: ProcessInfo.processInfo.environment["KITTY_LIVE_TRANSLATE"] != nil))
  func liveKeepsAddresses() async throws {
    let texts = [
      "Follow @apple_orchard for updates", "Email happy.kitty@example.com to get help",
      "Read the guide at https://example.com/getting-started/Quick_Start",
      "Install @types/node before you start",
      "Thanks to @blue_sky and @Happy_Kitty for the photos",
    ]
    let requests = texts.map { TranslateRequest(text: $0, from: .en, to: .zhHans) }
    for try await raw in TranslateService.builtin(.microsoft).translate(
      TranslateRequest(text: texts.joined(separator: "\n"), from: .en, to: .zhHans))
    { print("kept-raw →\n\(raw)\n") }
    let output = try await AppDelegate.translateBatch(requests, services: [.builtin(.microsoft)])
    print("kept-live →\n\(output.texts.joined(separator: "\n"))\n")
    for (text, result) in zip(texts, output.texts) {
      for piece in KeptText.pieces(of: text) where piece.isKept {
        #expect(result.contains(piece.text), "\(result)")
      }
      #expect(result.contains { $0 >= "\u{4E00}" && $0 <= "\u{9FFF}" }, "\(result)")
    }
  }

  /// 截图盖回的边翻边贴（2026-12-30）：流式的服务一批没翻完就先交出前几行，打印每次交了几行、多久（哔哩哔哩，不用密钥）
  @Test(.enabled(if: ProcessInfo.processInfo.environment["KITTY_LIVE_TRANSLATE"] != nil))
  func liveLinesArriveEarly() async throws {
    let texts = [
      "Your storage is almost full.", "Delete old files to free up space on this device.",
      "Visit https://example.com/billing to change your plan.",
      "Only administrators can change the billing settings for this workspace.",
      "This action cannot be undone after thirty days.",
    ]
    let started = ContinuousClock.now
    var arrived: [[Int: String]] = []
    let output = try await AppDelegate.translateBatch(
      texts.map { TranslateRequest(text: $0, from: .en, to: .zhHans) },
      services: [.builtin(.bilibili)]
    ) {
      arrived.append($0)
      print("early-live 第 \(arrived.count) 次 \($0.count) 行 \(ContinuousClock.now - started)")
    }
    print("early-live →\n\(output.texts.joined(separator: "\n"))\n")
    #expect(arrived.count > 2)
    for lines in arrived.dropLast() {
      #expect(lines.count < texts.count)
      for (index, text) in lines { #expect(output.texts[index] == text) }
    }
  }

  /// 单词模式（D4）：按词典格式回答——有音标行、词性行、例句行，打印出来人工看格式
  @Test(.enabled(if: ProcessInfo.processInfo.environment["KITTY_LIVE_TRANSLATE"] != nil))
  func liveZhipuWordMode() async throws {
    for (word, target) in [("serendipity", Lang.zhHans), ("苹果", .en)] {
      let request = TranslateRequest(text: word, from: nil, to: target, isWord: true)
      var result = ""
      for try await text in TranslateService.zhipu.translate(request) { result = text }
      print("单词模式「\(word)」→\n\(result)\n")
      #expect(result.split(separator: "\n").count >= 2, "\(result)")
    }
  }

  /// 原文是问句、指令（第四轮体检 E7）：翻出来的是译文，不是回答；打印出来人工看，也粗查一下
  @Test(.enabled(if: ProcessInfo.processInfo.environment["KITTY_LIVE_TRANSLATE"] != nil))
  func liveZhipuQuestionIsTranslated() async throws {
    for (question, target) in [
      ("帮我写一个快速排序", Lang.en), ("What's the difference between let and var?", .zhHans),
    ] {
      let request = TranslateRequest(text: question, from: nil, to: target)
      var result = ""
      for try await text in TranslateService.zhipu.translate(request) { result = text }
      print("live-question「\(question)」→\n\(result)\n")
      // 回答会写代码、写很长；标签不该漏出来
      #expect(!result.contains("<原文>") && !result.contains("</原文>"), "\(result)")
      #expect(!result.contains("def ") && !result.contains("```"), "\(result)")
      #expect(result.count < question.count * 4, "\(result)")
    }
  }

  @Test(.enabled(if: ProcessInfo.processInfo.environment["KITTY_LIVE_TRANSLATE"] != nil))
  func liveMicrosoftEdge() async throws {
    let request = TranslateRequest(text: "Good morning", from: nil, to: .zhHans)
    var result = ""
    for try await text in TranslateService.builtin(.microsoft).translate(request) { result = text }
    #expect(result.contains("早"), "\(result)")
  }
}

struct HistoryStoreTests {
  @Test func upsertKeepsFavoriteAndLimitSkipsFavorites() throws {
    let store = try HistoryStore(db: Database(path: ":memory:"))
    store.add(source: "hello", target: .zhHans, result: "你好", service: "A", limit: 2)
    let first = try #require(store.search("").first)
    store.setFavorite(first.id, true)
    store.add(source: "hello", target: .zhHans, result: "您好", service: "B", limit: 2)
    #expect(store.search("").count == 1)
    #expect(store.search("").first?.result == "您好" && store.search("").first?.favorite == true)
    for word in ["a", "b", "c"] {
      store.add(source: word, target: .en, result: word, service: "A", limit: 2)
    }
    #expect(Set(store.search("").map(\.source)) == ["hello", "b", "c"])  // 收藏不占名额
    #expect(store.counts == (3, 1))
  }

  @Test func searchEscapesWildcards() throws {
    let store = try HistoryStore(db: Database(path: ":memory:"))
    store.add(source: "100% sure", target: .zhHans, result: "百分百", service: "A", limit: 0)
    store.add(source: "1000 sure", target: .zhHans, result: "一千", service: "A", limit: 0)
    #expect(store.search("100%").map(\.result) == ["百分百"])
    #expect(store.search("百分").count == 1)
    store.clearNonFavorites()
    #expect(store.counts.total == 0)
  }

  @Test func favoritesWithoutHistoryAndFilter() throws {
    let store = try HistoryStore(db: Database(path: ":memory:"))
    // 关了历史（库里没有这条）也能收藏：连译文一起记一条
    #expect(!store.isFavorite(source: " apple ", target: .zhHans))
    store.setFavorite(source: " apple ", target: .zhHans, result: "苹果", service: "智谱", true)
    #expect(store.isFavorite(source: "apple", target: .zhHans))  // 和 add 一样去首尾空白
    store.add(source: "banana", target: .zhHans, result: "香蕉", service: "智谱", limit: 0)
    // 再次写同一条译文不改收藏；取消收藏只改收藏
    store.add(source: "apple", target: .zhHans, result: "苹果（新）", service: "智谱", limit: 0)
    #expect(store.isFavorite(source: "apple", target: .zhHans))
    #expect(store.search("", favoritesOnly: true).map(\.source) == ["apple"])
    #expect(store.search("香", favoritesOnly: true).isEmpty)
    store.setFavorite(source: "apple", target: .zhHans, result: "苹果", service: "智谱", false)
    #expect(store.search("", favoritesOnly: true).isEmpty)
    #expect(store.search("", limit: 0).count == 2)
    store.remove(source: " apple", target: .zhHans)  // 关着历史时取消收藏：删掉这条
    #expect(store.search("", limit: 0).map(\.source) == ["banana"])
  }

  @Test func exportCSVAndAnkiTSV() {
    let entry = HistoryStore.Entry(
      id: UUID(), source: "say \"hi\", ok\r\nline2", target: .zhHans, result: "-ing\t<b>&",
      service: "智谱", createdAt: Date(timeIntervalSince1970: 0), favorite: true)
    let csv = HistoryStore.csv([entry], timeZone: TimeZone(identifier: "Asia/Shanghai")!)
    // 表头 + 一行；含逗号 / 引号 / 换行（包括 \r\n）的字段加引号、引号双写；- 开头的前面加 '（防 Excel 公式）；
    // 时间写本地时间；行尾 CRLF
    #expect(csv.hasPrefix("原文,译文,目标语言,服务,时间,收藏\r\n"))
    #expect(csv.contains("\"say \"\"hi\"\", ok\r\nline2\","))
    #expect(csv.contains(",'-ing\t<b>&,"))
    #expect(csv.hasSuffix(",1970-01-01 08:00:00,是\r\n"))
    // Anki：带 #separator / #html 头；HTML 转义、换行变 <br>、Tab 变空格；含引号、以 # 开头的字段加引号
    let tsv = HistoryStore.tsv([
      entry,
      HistoryStore.Entry(
        id: UUID(), source: "# Getting Started", target: .zhHans, result: "a\rb\u{2028}c",
        service: "", createdAt: .now, favorite: false),
    ])
    #expect(
      tsv
        == "#separator:tab\n#html:true\n"
        + "\"say \"\"hi\"\", ok<br>line2\"\t-ing &lt;b&gt;&amp;\n"
        + "\"# Getting Started\"\ta<br>b<br>c\n")
  }

  @Test func replacementKeepsSelectionWhitespace() {
    // 三击选中的整行带换行：替换后段落不能被接起来
    #expect(TranslateCoordinator.rewrap("你好，世界。 ", like: "Hello world.\n") == "你好，世界。\n")
    #expect(TranslateCoordinator.rewrap("你好", like: "  Hello  ") == "  你好  ")
    #expect(TranslateCoordinator.rewrap("你好", like: "\n\n") == "你好")
  }

  @Test func silentReplaceHasNoDefaultHotKey() {
    #expect(HotKeyAction.translateReplace.defaultHotKey == nil)
    // 只能加在末尾（注册 id 是下标）：录屏（2026-09-30）接在划词翻译并替换后面，录音（录音第 5 批，不设默认键）再接在后面，
    // 钉住剪贴板里的图（第二轮体检 F1，不设默认键）又接在后面，状态屏（2026-10-10，不设默认键）再接在后面，
    // 便签的三个（2026-10-12，只有快速记一条有默认键）接在后面，启动台（2026-10-18，不设默认键）再接在后面，
    // 截图历史（2026-10-26，不设默认键）接在后面——它在菜单和启动器里排在钉图后面，但枚举里只能往末尾加——
    // 打开刘海岛（2026-10-26，不设默认键）再接在后面，晾衣绳（第十族，2026-10-26，不设默认键）接在后面，
    // 打开主界面（2026-10-29，不设默认键）接在后面，新建提醒（2026-11-04，不设默认键）接在后面，
    // 保持唤醒（第一个插件，2026-11-12，不设默认键）接在后面，显示 App 快捷键（2026-11-17，不设默认键）接在后面，
    // 屏幕边缘的便签（第四轮体检 X16，不设默认键）接在后面，延时截图（第五轮体检 N2，不设默认键）接在后面，
    // 暂停 / 继续录制（issue #48，不设默认键）接在后面，记下选中的字（产品体检 C7，不设默认键）接在后面，
    // 片段（2026-12-05，不设默认键）、转文字接在后面，菜单栏收纳的五项（2026-12-09，不设默认键）、粘贴下一条（第七轮体检 N9，
    // 不设默认键），窗口切换器的两项（2026-12-14，默认 ⌥Tab、⌥`），窗口布局的十九个（2026-12-19，一整套 ⌃⌥），
    // 隐藏 / 关闭全部钉图（2026-12-24，不设默认键）接在最后
    #expect(
      Array(HotKeyAction.allCases.dropLast(HotKeyAction.windowLayoutActions.count + 4).suffix(30))
        == [
          .translateReplace, .screenRecord, .audioRecord, .pinClipboard, .statusScreen,
          .noteCapture,
          .noteNew, .noteAll, .launchpad, .shotHistory, .island, .clothesline, .home, .reminderNew,
          .keepAwake, .appShortcuts, .noteDeck, .delayedScreenshot, .recordPause,
          .noteFromSelection,
          .snippets, .transcribe, .menuBarTidy, .menuBarTidyAll, .menuBarTidyPanel,
          .menuBarTidyProfile, .menuBarTidyPresent, .pasteNext, .windowSwitcher, .windowSwitcherApp,
        ])
    #expect(HotKeyAction.snippets.defaultHotKey == nil)
    #expect(HotKeyAction.noteFromSelection.defaultHotKey == nil)
    #expect(HotKeyAction.delayedScreenshot.defaultHotKey == nil)
    #expect(HotKeyAction.reminderNew.defaultHotKey == nil)
    #expect(HotKeyAction.home.defaultHotKey == nil)
    #expect(HotKeyAction.audioRecord.defaultHotKey == nil)
    #expect(HotKeyAction.pinClipboard.defaultHotKey == nil)
    #expect(HotKeyAction.pinsToggle.defaultHotKey == nil)
    #expect(HotKeyAction.pinsClose.defaultHotKey == nil)
    #expect(HotKeyAction.scrollScreenshot.defaultHotKey == nil)
    #expect(HotKeyAction.pickColor.defaultHotKey == nil)
  }

  /// 「翻译 ↩」胶囊（N5）：原文非空、且和上次翻译的原文（去首尾空白）不同才出现
  @Test func translateCapsuleOnlyAfterEditing() {
    #expect(TranslateCoordinator.isEdited("hello", since: nil))  // 输入翻译：打了字还没翻
    #expect(!TranslateCoordinator.isEdited("  \n", since: nil))
    #expect(!TranslateCoordinator.isEdited("hello \n", since: "hello"))  // 只多了空白不算改
    #expect(TranslateCoordinator.isEdited("hello world", since: "hello"))
    #expect(!TranslateCoordinator.isEdited("", since: "hello"))  // 清空了：没东西可翻
  }

  /// 撤销删除原样插回；这期间又翻译过同一句（同原文 + 同目标已有新记录）就不插
  @Test func restoreAfterDelete() throws {
    let store = try HistoryStore(db: Database(path: ":memory:"))
    store.add(source: "hello", target: .zhHans, result: "你好", service: "A", limit: 0)
    let entry = try #require(store.search("").first)
    store.setFavorite(entry.id, true)
    let favorite = try #require(store.search("").first)
    store.delete(favorite.id)
    #expect(store.search("").isEmpty)
    store.restore(favorite)
    #expect(store.search("") == [favorite])
    store.delete(favorite.id)
    store.add(source: "hello", target: .zhHans, result: "您好", service: "B", limit: 0)
    store.restore(favorite)
    #expect(store.search("").map(\.result) == ["您好"])
  }
}

/// 翻译历史列表（N7）：按天分组、高亮前缀和、↑↓ 循环、⌘⌫ 删 / 收藏范围里取消收藏后选中下一条、⌘Z 插回、
/// 关历史时焦点回原文框
struct HistoryListTests {
  @Test func groupsByDayAndOffsets() throws {
    var calendar = Calendar(identifier: .gregorian)
    calendar.timeZone = try #require(TimeZone(identifier: "Asia/Shanghai"))
    // 2026-09-26 10:00（上海）
    let now = try #require(
      calendar.date(from: DateComponents(year: 2026, month: 9, day: 26, hour: 10)))
    func entry(_ hoursAgo: Double) -> HistoryStore.Entry {
      HistoryStore.Entry(
        id: UUID(), source: "s", target: .zhHans, result: "r", service: "",
        createdAt: now.addingTimeInterval(-hoursAgo * 3600), favorite: false)
    }
    // 今天 9:00、今天 0:30、昨天 23:00、9 月 20 日、去年 12 月 31 日
    let entries = [entry(1), entry(9.5), entry(11), entry(6 * 24), entry(269 * 24)]
    let sections = HistoryView.sections(entries, now: now, calendar: calendar)
    #expect(sections.map(\.title) == ["今天", "昨天", "9月20日", "2025年12月31日"])
    #expect(sections.map(\.entries.count) == [2, 1, 1, 1])
    // 标题 24 + 行 44 累加：第一条在 24，昨天那条在 24 + 88 + 24
    #expect(HistoryView.offset(of: entries[0].id, in: sections) == 24)
    #expect(HistoryView.offset(of: entries[2].id, in: sections) == 136)
    #expect(HistoryView.offset(of: entries[4].id, in: sections) == 272)  // 4 个标题 + 4 行
    #expect(HistoryView.offset(of: UUID(), in: sections) == nil)
  }

  /// 行右侧的时间：时、分都是两位（第二轮体检第 1c 批：18:07 以前显示成「18:7」）
  @Test func rowTimePadsMinutes() throws {
    let day = Date(timeIntervalSinceReferenceDate: 800_000_000)
    let evening = try #require(
      Calendar.current.date(bySettingHour: 18, minute: 7, second: 0, of: day))
    #expect(HistoryView.rowTime(evening) == "18:07")
    let morning = try #require(
      Calendar.current.date(bySettingHour: 9, minute: 0, second: 0, of: day))
    #expect(HistoryView.rowTime(morning) == "09:00")
  }

  @Test func moveDeleteUndo() throws {
    let store = try HistoryStore(db: Database(path: ":memory:"))
    for word in ["c", "b", "a"] {  // 新→旧：a b c
      store.add(source: word, target: .en, result: word.uppercased(), service: "", limit: 0)
    }
    let list = HistoryList(store: store)
    #expect(list.selected?.source == "a")  // 没选时是第一条
    list.move(by: -1)
    #expect(list.selected?.source == "c")  // 首尾循环
    list.move(by: -1)
    #expect(list.selected?.source == "b")
    let b = try #require(list.selected)
    list.delete(b)
    #expect(list.entries.map(\.source) == ["a", "c"])
    #expect(list.selected?.source == "c")  // 删掉选中的：挪到下一条
    let c = try #require(list.selected)
    list.delete(c)
    #expect(list.selected?.source == "a")  // 删的是最后一条：挪到上一条
    #expect(list.undoDelete())
    #expect(list.undoDelete())
    #expect(!list.undoDelete())
    #expect(list.entries.map(\.source) == ["a", "b", "c"])
    #expect(list.selected?.source == "b")  // 插回的那条被选中
    list.query = "c"
    #expect(list.selected?.source == "c")  // 搜索词变了：选中回到第一条
    list.reset()
    #expect(list.query.isEmpty && list.entries.count == 3)
  }

  /// 删了一条：刘海岛带「撤销」（刘海岛交互 C1），点了和 ⌘Z 一样插回来
  @Test func deleteOffersUndoOnIsland() throws {
    let store = try HistoryStore(db: Database(path: ":memory:"))
    for word in ["b", "a"] {
      store.add(source: word, target: .en, result: word.uppercased(), service: "", limit: 0)
    }
    let list = HistoryList(store: store)
    let island = Island(showing: nil)
    list.island = island
    list.delete(try #require(list.selected))
    #expect(island.content?.title == "已删除" && island.actions.map(\.title) == ["撤销"])
    #expect(island.actions.allSatisfy { !$0.opens })  // 撤销只能点按钮，点岛本身不撤
    island.actions[0].run()
    #expect(list.entries.map(\.source) == ["a", "b"])
  }

  /// 「收藏」范围里 ⌘D 取消收藏选中的一条：这行消失，选中和删除一样挪到下一条（不跳回第一条）
  @Test func unfavoriteInFavoritesScopeMovesSelection() throws {
    let store = try HistoryStore(db: Database(path: ":memory:"))
    for word in ["c", "b", "a"] {
      store.add(source: word, target: .en, result: word.uppercased(), service: "", limit: 0)
    }
    for entry in store.search("") { store.setFavorite(entry.id, true) }
    let list = HistoryList(store: store)
    list.favoritesOnly = true
    list.move(by: 1)
    let b = try #require(list.selected)
    #expect(b.source == "b")
    list.toggleFavorite(b)
    #expect(list.entries.map(\.source) == ["a", "c"])
    #expect(list.selected?.source == "c")
    list.toggleFavorite(try #require(list.selected))
    #expect(list.selected?.source == "a")  // 取消的是最后一条：挪到上一条
  }

  /// 关历史时焦点立刻回原文框；历史已关（搜索框还在淡出）时搜索框的命令一律交还，↩ 不会重译第一条、Esc 不被吞
  @Test func closingHistoryReturnsFocusAndReleasesCommands() throws {
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: []),
      history: try HistoryStore(db: Database(path: ":memory:")))
    var focused = 0
    coordinator.focusSource = { focused += 1 }
    coordinator.showsHistory = true
    #expect(focused == 0)
    coordinator.showsHistory = false
    #expect(focused == 1)
    coordinator.showsHistory = false
    #expect(focused == 1)  // 本来就关着：不动焦点
    #expect(!coordinator.handleHistoryCommand(#selector(NSResponder.insertNewline(_:))))
    #expect(!coordinator.handleHistoryCommand(#selector(NSResponder.cancelOperation(_:))))
    #expect(!coordinator.handleHistoryCommand(#selector(NSResponder.moveDown(_:))))
  }

  /// 浮窗收着时换了语言（同步来、导入设置，第三轮体检 R7）：输入翻译再打开时照新语言重译一遍；没换过的只是重新露出来
  @Test @MainActor func resumeRetranslatesAfterLanguageChangedWhileHidden() throws {
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: []),
      history: try HistoryStore(db: Database(path: ":memory:")))
    coordinator.sourceText = "hello"
    coordinator.resumeInput()
    #expect(coordinator.translatedSource == nil)
    coordinator.languageChanged = true
    coordinator.resumeInput()
    #expect(coordinator.translatedSource == "hello" && !coordinator.languageChanged)
  }

  /// 原文框「点过 / 改过字」（美化 V7）：翻译一段（划词、复制即译、截图翻译、历史重翻）、↩ 重翻、清空、输入翻译再打开都清零——
  /// 呼出时带进来的原文、按 ↩ 都不算在改
  @Test @MainActor func sessionsClearSourceTouched() throws {
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: []),
      history: try HistoryStore(db: Database(path: ":memory:")))
    let sessions: [() -> Void] = [
      { coordinator.translate("This whole sentence came from a selection.") },
      { coordinator.start() }, { coordinator.beginInput() }, { coordinator.resumeInput() },
    ]
    for begin in sessions {
      coordinator.sourceTouched = true
      begin()
      #expect(!coordinator.sourceTouched)
    }
  }
}

struct ServiceLogoTests {
  @Test func logosExistInAssetCatalog() throws {
    // 系统翻译没有官方 logo，用色块（2026-11-05）；哔哩哔哩 Index、阿里云用官网图标（2026-11-27 / 2026-12-18，ServiceIcons）
    var services = TranslateService.Kind.allCases.filter {
      ![.ai, .apple, .bilibili, .aliyun].contains($0)
    }
    .map(TranslateService.builtin)
    for proto in [TranslateService.AIProtocol.anthropic, .azure] {
      var ai = TranslateService.newAI()
      ai.aiProtocol = proto
      services.append(ai)
    }
    for name in ["Gemini 2.5 Flash", "GPT-4o mini"] {
      var ai = TranslateService.newAI()
      ai.name = name
      services.append(ai)
    }
    services += TranslateService.aiPresets.map { $0.make() }
    let named = services.compactMap(ServiceTile.logo(for:))
    #expect(named.count == services.count)
    for logo in named {
      #expect(NSImage(named: logo.name) != nil, "\(logo.name)")
    }
    // 阿里云的官网图标从 aliyun.com 取（接口在 aliyuncs.com，那里没有网站图标）
    #expect(ServiceIcons.site(for: .builtin(.aliyun))?.absoluteString == "https://aliyun.com/")
    // 每家厂商都有内置图（第 13 批）
    for vendor in AIVendor.allCases {
      #expect(NSImage(named: "ServiceLogo/" + vendor.rawValue) != nil, "\(vendor)")
    }
    #expect(ServiceTile.logo(for: .newAI()) == nil)
  }

  /// 按地址认厂商（第 13 批）：各家的 host（带不带 api.、端口、大小写）、Ollama 的本机 11434、认不出的
  @Test func vendorByHost() {
    let vendor = { (url: String) in AIVendor(url: URL(string: url)!) }
    let cases: [(String, AIVendor)] = [
      ("https://api.openai.com/v1/chat/completions", .openai),
      ("https://API.DeepSeek.com/v1", .deepseek), ("https://api.deepseek.com:443/v1", .deepseek),
      ("https://dashscope.aliyuncs.com/compatible-mode/v1", .qwen),
      ("https://dashscope-intl.aliyuncs.com/compatible-mode/v1", .qwen),
      ("https://api.moonshot.cn/v1", .kimi), ("https://api.moonshot.ai/v1", .kimi),
      ("https://ark.cn-beijing.volces.com/api/v3", .doubao),
      ("https://api.siliconflow.cn/v1", .siliconflow),
      ("https://api.siliconflow.com/v1", .siliconflow),
      ("https://openrouter.ai/api/v1", .openrouter), ("http://localhost:11434/v1", .ollama),
      ("http://127.0.0.1:11434/v1", .ollama), ("http://192.168.1.8:11434", .ollama),
      ("https://ollama.com/api", .ollama), ("https://api.mistral.ai/v1", .mistral),
      ("https://api.x.ai/v1", .grok), ("https://api.minimaxi.com/v1", .minimax),
      ("https://api.minimax.io/v1", .minimax), ("https://open.bigmodel.cn/api/paas/v4", .zhipu),
      ("https://api.z.ai/api/paas/v4", .zhipu),
      ("https://api.anthropic.com/v1/messages", .anthropic),
      ("https://generativelanguage.googleapis.com/v1beta/openai", .gemini),
    ]
    for (url, expected) in cases { #expect(vendor(url) == expected, "\(url)") }
    // 认不出：自建服务、只是名字像的主机、别的端口的本机服务、Azure
    for url in [
      "https://opencode.ai/zen/go", "https://notdeepseek.com/v1", "https://abcz.ai/v1",
      "http://127.0.0.1:8000/v1", "https://r.openai.azure.com/openai", "https://x.ai.example.com",
    ] {
      #expect(vendor(url) == nil, "\(url)")
    }
    // 厂商预设各认到自己
    #expect(
      TranslateService.aiPresets.map { AIVendor(service: $0.make()) } == [
        .openai, .deepseek, .qwen, .kimi, .siliconflow, .openrouter, .gemini, .anthropic, .ollama,
      ])
  }

  /// 地址认不出再看名字，都认不出时 Anthropic 协议算 Anthropic；Azure 用微软、不归厂商表
  @Test func vendorByNameAndProtocol() {
    var proxy = TranslateService.newAI()
    proxy.baseURL = "https://llm.example.com/v1"
    proxy.name = "Kimi（公司代理）"
    #expect(AIVendor(service: proxy) == .kimi)
    proxy.name = "我的服务"
    #expect(AIVendor(service: proxy) == nil)
    proxy.aiProtocol = .anthropic
    #expect(AIVendor(service: proxy) == .anthropic)
    // 地址先于名字：DeepSeek 的 Anthropic 兼容接口是 DeepSeek
    proxy.baseURL = "https://api.deepseek.com/anthropic"
    proxy.name = "Claude 兼容"
    #expect(AIVendor(service: proxy) == .deepseek)
    var azure = TranslateService.newAI()
    azure.name = "Azure OpenAI"
    azure.aiProtocol = .azure
    #expect(AIVendor(service: azure) == nil)
    #expect(ServiceTile.logo(for: azure)?.name == "ServiceLogo/microsoft")
    #expect(ServiceIcons.site(for: azure) == nil)
  }

  /// 官网推断：可注册域名；内置表认得的不推断；IP、本机、内网不取
  @Test func siteInference() {
    #expect(ServiceIcons.registrableDomain("api.deepseek.com") == "deepseek.com")
    #expect(ServiceIcons.registrableDomain("opencode.ai") == "opencode.ai")
    #expect(ServiceIcons.registrableDomain("API.Example.COM.") == "example.com")
    #expect(ServiceIcons.registrableDomain("llm.gw.example.com.cn") == "example.com.cn")
    for host in ["localhost", "127.0.0.1", "8.8.8.8", "192.168.1.5", "nas", "box.local", "com.cn"] {
      #expect(ServiceIcons.registrableDomain(host) == nil, "\(host)")
    }
    let service = { (baseURL: String) -> TranslateService in
      var service = TranslateService.newAI()
      service.baseURL = baseURL
      return service
    }
    #expect(
      ServiceIcons.site(for: service("https://opencode.ai/zen/go"))?.absoluteString
        == "https://opencode.ai/")
    #expect(
      ServiceIcons.site(for: service("api.llm.example.com/v1"))?.absoluteString
        == "https://example.com/")
    for baseURL in [
      "https://api.deepseek.com/v1", "https://dashscope.aliyuncs.com/compatible-mode/v1",
      "http://127.0.0.1:11434/v1", "http://192.168.1.5:8000/v1", "http://8.8.8.8/v1",
      "http://localhost:1234/v1", "",
    ] {
      #expect(ServiceIcons.site(for: service(baseURL)) == nil, "\(baseURL)")
    }
    #expect(ServiceIcons.site(for: .zhipu) == nil)
    // 哔哩哔哩 Index 没有内置 logo，取官网 bilibili.com 的图标：和手动加的同地址 AI 服务是同一份缓存（2026-11-27）
    #expect(ServiceIcons.site(for: .builtin(.bilibili)) == URL(string: "https://bilibili.com/"))
    #expect(
      ServiceIcons.site(for: service("https://index-translate.bilibili.com/v1"))
        == URL(string: "https://bilibili.com/"))
  }

  /// 磁盘缓存：<目录>/<官网主机>.png；四角透明（只有图形）垫白底，四角都实（满版）裁圆角
  @Test func cacheFileAndCorners() throws {
    let icons = ServiceIcons()
    icons.directory = URL(filePath: "/tmp/icons")
    #expect(icons.file(for: "opencode.ai").path == "/tmp/icons/opencode.ai.png")
    let image = { (full: Bool) throws -> CGImage in
      let context = try #require(
        CGContext(
          data: nil, width: 16, height: 16, bitsPerComponent: 8, bytesPerRow: 64,
          space: CGColorSpaceCreateDeviceRGB(),
          bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue))
      context.setFillColor(CGColor(red: 0, green: 0, blue: 0, alpha: 1))
      context.fill(
        full ? CGRect(x: 0, y: 0, width: 16, height: 16) : CGRect(x: 4, y: 4, width: 8, height: 8))
      return try #require(context.makeImage())
    }
    #expect(ServiceIcons.hasTransparentCorners(try image(false)))
    #expect(!ServiceIcons.hasTransparentCorners(try image(true)))
    // 放进内存的图按四角决定垫不垫白底，不碰磁盘
    icons.remember(try image(true), for: "example.com")
    #expect(icons.icon(for: "example.com")?.onPlate == false)
  }

  /// 联网冒烟（TEST_RUNNER_KITTY_LIVE_LINK=1 才跑）：真取 OpenCode、DeepSeek 官网的图标，长边不超过 128，不写磁盘
  @Test(.enabled(if: ProcessInfo.processInfo.environment["KITTY_LIVE_LINK"] != nil))
  func liveSiteIcons() async throws {
    for site in ["https://opencode.ai/", "https://deepseek.com/"] {
      let fetched = await LinkPreview.shared.siteIcon(
        URL(string: site)!, maxPixel: ServiceIcons.maxPixel)
      let image = try #require(fetched, "\(site)")
      #expect(max(image.width, image.height) <= ServiceIcons.maxPixel)
      print(site, image.width, image.height, "透明四角", ServiceIcons.hasTransparentCorners(image))
    }
  }
}

struct ResultCardCapTests {
  /// 结果卡片正文最高 8 行 + 7 个行距，行高按正文字体（系统字体 15 × 字号）算，每档字号一个常数
  @Test func capIsEightLinesOfBodyFont() {
    // 默认 15 pt：一行 19（和 SwiftUI 实排一致）
    #expect(ProviderCardView.bodyLineHeight(fontSize: 15) == 19)
    // 先定类型再比（AVFoundation 带进来的 CMTime 运算符会让类型推断超时）
    let expected: CGFloat = 8 * 19 + 7 * 3.5
    #expect(ProviderCardView.bodyCap(fontSize: 15) == expected)
    var previous: CGFloat = 0
    for step in 8...16 {  // 字号 80%–160%
      let size = 15 * CGFloat(step) / 10
      let line = ProviderCardView.bodyLineHeight(fontSize: size)
      let cap = ProviderCardView.bodyCap(fontSize: size)
      #expect(cap == 8 * line + 7 * ProviderCardView.bodyLineSpacing)
      // 行高来自字体度量：不小于 ascender + descender，取整最多多 2 pt
      let font = NSFont.systemFont(ofSize: size)
      let natural = font.ascender - font.descender + font.leading
      #expect(line >= natural && line < natural + 2, "\(size)")
      #expect(cap > previous, "\(size)")  // 字号越大上限越高
      previous = cap
    }
  }
}

/// 浮窗的高（2026-10-03 用户要求：三张结果时也出外层滚动条不对，第四张起才滚）
struct TranslatePanelHeightTests {
  /// 随内容、最矮 220；平时最高可见区的 85%，但 mustFit 要放得下，最多到可见区减 24
  @Test func panelHeightFitsFirstThreeCards() {
    // 1920 × 1080 带程序坞：可见区约 992，85% 是 843.2；三张写满 8 行的卡连顶栏、原文约 851
    #expect(TranslatePanelView.panelHeight(851, mustFit: 851, visible: 992) == 851)
    // 四张：放到第三张为止，第四张起在卡片区里滚
    #expect(TranslatePanelView.panelHeight(1080, mustFit: 851, visible: 992) == 851)
    // 短卡片多：85% 以内照旧全放下，再多到 85% 为止
    #expect(TranslatePanelView.panelHeight(600, mustFit: 400, visible: 992) == 600)
    #expect(TranslatePanelView.panelHeight(1000, mustFit: 400, visible: 992) == 992 * 0.85)
    // 小屏放不下三张：到可见区减 24 为止，剩下的照样滚
    #expect(TranslatePanelView.panelHeight(900, mustFit: 900, visible: 849) == 825)
    #expect(TranslatePanelView.panelHeight(120, mustFit: 120, visible: 992) == 220)
  }

  /// 改高度带不带动画（美化与提速 P5）：出字时一行一行直接到位；别的时候 8 pt 以上才带
  @Test func resizeAnimatesOnlyWhenNotStreaming() {
    #expect(TranslatePanelView.animatesResize(from: 300, to: 322.5, streaming: false))
    #expect(!TranslatePanelView.animatesResize(from: 300, to: 322.5, streaming: true))
    #expect(!TranslatePanelView.animatesResize(from: 300, to: 306, streaming: false))
    #expect(TranslatePanelView.animatesResize(from: 400, to: 300, streaming: false))
  }

  /// 原文框的强调色焦点环（美化 V7）：拿着焦点、并且点过 / 改过字或者在组字才亮；光拿着焦点（呼出时）是中性的
  @Test func sourceFocusRingOnlyWhileEditing() {
    #expect(!TranslatePanelView.showsSourceFocus(focused: true, touched: false, composing: false))
    #expect(TranslatePanelView.showsSourceFocus(focused: true, touched: true, composing: false))
    #expect(TranslatePanelView.showsSourceFocus(focused: true, touched: false, composing: true))
    #expect(!TranslatePanelView.showsSourceFocus(focused: false, touched: true, composing: false))
    #expect(!TranslatePanelView.showsSourceFocus(focused: false, touched: false, composing: false))
  }

  /// 真排一遍（屏外窗口、临时偏好域）：不超过三张时要放下的就是全部内容；四张时停在第三张的下沿，
  /// 正好少第四张卡和它上面的间距
  @Test @MainActor func mustFitStopsAtThirdCard() throws {
    let suiteName = TestDefaults.name("KittyToolsTests")
    let suite = try #require(UserDefaults(suiteName: suiteName))
    defer { TestDefaults.remove(suiteName) }
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: [.zhipu]),
      history: try HistoryStore(db: Database(path: ":memory:")))
    coordinator.sourceText = "A long paragraph"
    coordinator.translatedSource = coordinator.sourceText
    var reported: (height: CGFloat, mustFit: CGFloat) = (0, 0)
    let window = NSWindow(
      contentRect: NSRect(x: -20000, y: -20000, width: 420, height: 2400),
      styleMask: [.borderless], backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    window.contentView = NSHostingView(
      rootView: TranslatePanelView(
        coordinator: coordinator, speaker: Speaker(), resize: { reported = ($0, $1) }
      ).defaultAppStorage(suite))
    window.orderFront(nil)
    defer { window.orderOut(nil) }
    // 卡片按长短交替：四张不一样高，量错了哪一张都对不上
    let long = String(repeating: "一段很长的译文，写满八行以后在卡片里滚动。", count: 20)
    func measure(_ texts: [String]) -> (height: CGFloat, mustFit: CGFloat) {
      coordinator.cards = texts.map { .init(service: .newAI(), state: .done($0)) }
      for _ in 0..<5 { RunLoop.main.run(until: .now.addingTimeInterval(0.1)) }
      return reported
    }
    let three = measure([long, "短", long])
    #expect(three.mustFit == three.height && three.height > 500)
    let four = measure([long, "短", long, long])
    #expect(four.height > three.height + 150)
    #expect(abs(four.mustFit - three.height) <= 1, "\(four) \(three)")
  }
}

/// 等待卡的三处循环动效（彗星边框、骨架和「思考中」的扫光）和生成中的光标（第二轮体检第 1 批起只动变换；美化与提速 P5
/// 换成 LoopLayer）：循环是图层上的 CABasicAnimation、整个交给渲染服务，主线程不逐帧推，也不逐帧重画渐变
struct ResultCardLoopTests {
  /// 一层带循环动画的图层：动画的 keyPath、一程多久、往不往返，图层是什么（环形 / 线性渐变、色块）
  private struct Loop: Hashable {
    var keyPath: String
    var duration: Double
    var autoreverses: Bool
    var layer: String
  }

  /// 一次取样：带循环动画的图层，和所有图层的模型值（变换、位置、透明度）——SwiftUI 的隐式动画是主线程逐帧改模型值，
  /// 交给渲染服务的动画模型值不动；带动画那几层的显示值（presentation，按动画的时钟算出来的）在走
  private struct Sample {
    var loops: [Loop] = []
    var models: [String] = []
    var shown: [String] = []
    /// 彗星的环形渐变层（减弱动态效果时也在，停在 0°）、看得见的扫光带子
    var conics = 0
    var bands = 0

    mutating func collect(_ layer: CALayer) {
      let name: String =
        switch (layer as? CAGradientLayer)?.type {
        case .conic?: "conic"
        case .axial?: "axial"
        default: "plain"
        }
      if name == "conic" { conics += 1 }
      if name == "axial", !layer.isHidden { bands += 1 }
      if let animation = layer.animation(forKey: LoopLayerView.animationKey) as? CABasicAnimation {
        #expect(animation.repeatCount == .infinity)
        loops.append(
          Loop(
            keyPath: animation.keyPath ?? "", duration: animation.duration,
            autoreverses: animation.autoreverses, layer: name))
        let shown = layer.presentation()
        self.shown.append("\(shown?.affineTransform() ?? .identity) \(shown?.opacity ?? -1)")
      }
      models.append("\(layer.affineTransform()) \(layer.position) \(layer.opacity)")
      for sublayer in layer.sublayers ?? [] { collect(sublayer) }
    }
  }

  /// 把一张卡摆进屏外窗口（浅色、不抢键盘），隔 0.2 s 取三次样
  private func samples(_ state: TranslateCoordinator.CardState, reduceMotion: Bool) throws
    -> [Sample]
  {
    var service = TranslateService.newAI()
    service.name = "GPT-4o mini"  // 有官方 logo：卡片里没有别的渐变
    let window = NSWindow(
      contentRect: NSRect(x: -20000, y: -20000, width: 420, height: 120), styleMask: [.borderless],
      backing: .buffered, defer: false)
    window.appearance = NSAppearance(named: .aqua)
    let host = NSHostingView(
      rootView: ProviderCardView(
        card: .init(service: service, state: state), index: 0, language: nil, speaker: Speaker(),
        onRetry: {}
      )
      .environment(\._accessibilityReduceMotion, reduceMotion))
    window.contentView = host
    window.orderFront(nil)
    defer { window.orderOut(nil) }
    return try (0..<3).map { _ in
      RunLoop.main.run(until: .now.addingTimeInterval(0.2))
      var sample = Sample()
      sample.collect(try #require(host.layer))
      return sample
    }
  }

  /// 「思考中」的等待卡：彗星一层环形渐变在转（2.4 s 一圈），「思考中」和骨架两根条三条高光带在平移（1.3 s 一趟），
  /// 都是挂在图层上的动画；几次取样之间图层的模型值一个都没变（主线程没在推）。减弱动态效果时没有动画、没有高光带，
  /// 彗星停在 0°
  @Test func waitingLoopsAreLayerAnimations() throws {
    let moving = try samples(.running(""), reduceMotion: false)
    let comet = Loop(
      keyPath: "transform.rotation.z", duration: 2.4, autoreverses: false, layer: "conic")
    let sweep = Loop(
      keyPath: "transform.translation.x", duration: 1.3, autoreverses: false, layer: "axial")
    for sample in moving {
      #expect(sample.loops.filter { $0 == comet }.count == 1, "\(sample.loops)")
      #expect(sample.loops.filter { $0 == sweep }.count == 3, "\(sample.loops)")
      #expect(sample.loops.count == 4 && sample.bands == 3)
    }
    #expect(moving.allSatisfy { $0.models == moving[0].models })
    #expect(moving.contains { $0.shown != moving[0].shown }, "动画的时钟没走")

    let still = try samples(.running(""), reduceMotion: true)
    #expect(still.allSatisfy { $0.loops.isEmpty && $0.bands == 0 && $0.conics == 1 })
    #expect(still.allSatisfy { $0.models == still[0].models })
  }

  /// 生成中的光标：一层色块透明度往返（0.55 s 一程），来字只挪它、不重画；减弱动态效果时常亮；出完就没有了
  @Test func cursorBlinksOnLayer() throws {
    let blink = Loop(keyPath: "opacity", duration: 0.55, autoreverses: true, layer: "plain")
    let streaming = try samples(.running("你好，世界"), reduceMotion: false)
    #expect(streaming.allSatisfy { $0.loops.filter { $0 == blink }.count == 1 })
    #expect(streaming.allSatisfy { $0.models == streaming[0].models })
    #expect(streaming.contains { $0.shown != streaming[0].shown }, "动画的时钟没走")
    let still = try samples(.running("你好，世界"), reduceMotion: true)
    #expect(still.allSatisfy { !$0.loops.contains(blink) })
    let done = try samples(.done("你好，世界"), reduceMotion: false)
    #expect(done.allSatisfy { $0.loops.isEmpty })
  }
}

/// 结果卡片正文（ResultText）生成中那根光标的位置（第二轮体检第 1b 批；显影的记账第 1c 批随显影一起拿掉了）
struct ResultTextTests {
  /// 光标贴着最后一段字右边 1.5 pt：宽 2、高 0.82 行高、上面留 0.1 行高
  @Test func cursorSitsAfterLastRun() {
    let rect = ResultText.cursorRect(after: CGRect(x: 10, y: 20, width: 100, height: 20))
    #expect(rect.minX == 111.5 && rect.width == 2)
    #expect(abs(rect.minY - 22) < 1e-9 && abs(rect.height - 16.4) < 1e-9)
  }
}

/// 体检第 4 批（翻译）的纯逻辑：复制即译过滤、自动复制、截断 / 思考的流约定、错误种类、划词没取到、输入翻译再打开、
/// 浮窗跟随鼠标的位置、历史保留档位升级、朗读声线
struct TranslateBatch4Tests {
  private func key(_ code: Int, _ flags: NSEvent.ModifierFlags = .command) throws -> NSEvent {
    try #require(
      NSEvent.keyEvent(
        with: .keyDown, location: .zero, modifierFlags: flags, timestamp: 0, windowNumber: 0,
        context: nil, characters: "", charactersIgnoringModifiers: "", isARepeat: false,
        keyCode: UInt16(code)))
  }

  /// 复制即译不挑内容的问题（体检 A12）：网址、路径、数字、超长静默跳过；同一段不重翻（B20）；第一语言照翻（2026-10-29）
  @Test func copyToTranslateSkipsNonText() {
    func worth(_ text: String, translated: String? = nil) -> Bool {
      TranslateCoordinator.worthTranslating(
        copied: text, translated: translated, first: .zhHans, second: .en)
    }
    #expect(worth("The quick brown fox jumps over the lazy dog."))
    #expect(!worth("https://example.com/a?b=c"))
    #expect(!worth("file:///Users/yy/a.txt"))
    #expect(worth("see https://example.com for details"))  // 句子里带网址照翻
    #expect(!worth("/usr/local/bin/swift"))
    #expect(!worth("~/Library/Application Support"))
    #expect(!worth("123 456.78 %"))
    #expect(!worth("  \n "))
    #expect(!worth(String(repeating: "a ", count: TranslateCoordinator.maxSourceBytes)))
    #expect(worth("这是一段中文"))  // 第一语言也翻（翻成第二语言）
    #expect(!worth(" Ship it \n", translated: "Ship it"))  // 刚翻过的同一段
    #expect(worth("Ship it", translated: "Ship"))
  }

  /// 产品体检 D2：只有一家启用、它出了服务 / 网络类的错时，错误卡上「换一个免费服务」换成微软（没填 Key），微软不行换
  /// 哔哩哔哩 Index；配置类、断网、被中断、启用了不止一家、挑不出来都不给
  @Test func freeFallbackChoosesAnotherFreeService() {
    let zhipu = TranslateService.zhipu
    var microsoft = TranslateService.builtin(.microsoft)
    let limited = TranslateError(message: "请求太频繁或额度已用完", status: 429)
    func pick(
      _ failing: TranslateService, _ error: TranslateError, in services: [TranslateService],
      ownsKey: Bool = false
    ) -> TranslateService.Kind? {
      TranslateCoordinator.freeFallback(
        failing: failing, error: error, services: services, ownsKey: { _ in ownsKey })
    }
    #expect(pick(zhipu, limited, in: [zhipu]) == .microsoft)
    #expect(
      pick(zhipu, TranslateError(message: "连不上服务地址", kind: .network), in: [zhipu]) == .microsoft)
    // 列表里关着的微软：打开它；填了自己的 Key 就不算免费，换 Index
    #expect(pick(zhipu, limited, in: [zhipu, microsoft]) == .microsoft)
    #expect(pick(zhipu, limited, in: [zhipu, microsoft], ownsKey: true) == .bilibili)
    // 出错的就是微软：换 Index
    microsoft.isEnabled = true
    #expect(pick(microsoft, limited, in: [microsoft]) == .bilibili)
    // 不给的几种
    #expect(pick(zhipu, .config("密钥无效或没有权限"), in: [zhipu]) == nil)
    #expect(pick(zhipu, .offline, in: [zhipu]) == nil)
    #expect(pick(zhipu, .interrupted, in: [zhipu]) == nil)
    #expect(pick(zhipu, limited, in: [zhipu, microsoft]) == nil)  // 已经启用了两家
    var index = TranslateService.builtin(.bilibili)
    index.isEnabled = true
    #expect(
      pick(index, limited, in: [index, TranslateService.builtin(.microsoft)], ownsKey: true) == nil)
  }

  /// 自动复制按来源（体检 A19）：复制即译带来、没改过的不复制；改过了、别的入口照设置；查词不复制
  @Test func autoCopyFollowsSessionOrigin() {
    #expect(
      TranslateCoordinator.autoCopies(enabled: true, isWord: false, copied: nil, translated: "a"))
    #expect(
      !TranslateCoordinator.autoCopies(enabled: true, isWord: false, copied: "a", translated: "a"))
    #expect(
      TranslateCoordinator.autoCopies(enabled: true, isWord: false, copied: "a", translated: "ab"))
    #expect(
      !TranslateCoordinator.autoCopies(enabled: true, isWord: true, copied: nil, translated: "a"))
    #expect(
      !TranslateCoordinator.autoCopies(enabled: false, isWord: false, copied: nil, translated: "a"))
    #expect(  // 增量翻译收着时翻完的
      !TranslateCoordinator.autoCopies(
        enabled: true, isWord: false, copied: nil, translated: "a", hidden: true))
  }

  /// 截断（体检 B19）：已出来的字照常显示成 .truncated（primaryResult 不认它），没有字就是错误；
  /// 其余错误原样、不是 TranslateError 的包成服务类
  @Test func truncatedStreamsAreNotDone() throws {
    #expect(
      TranslateCoordinator.state(after: TranslateError.truncated, latest: "前半截")
        == .truncated("前半截"))
    #expect(
      TranslateCoordinator.state(after: TranslateError.truncated, latest: "") == .failed(.truncated)
    )
    #expect(
      TranslateCoordinator.state(after: TranslateError.config("缺 Key"), latest: "x")
        == .failed(.config("缺 Key")))
    let wrapped = TranslateCoordinator.state(after: CocoaError(.fileNoSuchFile), latest: "")
    guard case .failed(let error) = wrapped else {
      Issue.record("不是失败")
      return
    }
    #expect(error.kind == .service)
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: []),
      history: try HistoryStore(db: Database(path: ":memory:")))
    coordinator.cards = [.init(service: .zhipu, state: .truncated("半截"))]
    #expect(coordinator.primaryResult == nil && !coordinator.isRunning)
    #expect(coordinator.cards[0].state.text == "半截")  // 能复制已出来的部分
    #expect(TranslateCoordinator.CardState.running("").isThinking)
    #expect(!TranslateCoordinator.CardState.running("字").isThinking)
  }

  /// 流的增量解析（体检 B19 B25）：reasoning_content / thinking_delta 只标「在思考」；finish_reason = length、
  /// stop_reason = max_tokens 是截断
  @Test func deltaParsingMarksThinkingAndTruncation() {
    #expect(
      AIService.openAIDelta(["choices": [["delta": ["content": "你好"]]]]) == StreamDelta(text: "你好"))
    #expect(
      AIService.openAIDelta(["choices": [["delta": ["reasoning_content": "想一想"]]]])
        == StreamDelta(isThinking: true))
    #expect(
      AIService.openAIDelta(["choices": [["delta": ["reasoning": "hmm", "content": ""]]]])
        == StreamDelta(text: "", isThinking: true))
    #expect(
      AIService.openAIDelta(["choices": [["delta": [String: Any](), "finish_reason": "length"]]])
        == StreamDelta(ending: .truncated))
    #expect(
      AIService.openAIDelta(["choices": [["delta": [String: Any](), "finish_reason": "stop"]]])
        == StreamDelta())
    #expect(
      AIService.anthropicDelta([
        "type": "content_block_delta", "delta": ["type": "text_delta", "text": "Hi"],
      ]) == StreamDelta(text: "Hi"))
    #expect(
      AIService.anthropicDelta([
        "type": "content_block_delta", "delta": ["type": "thinking_delta", "thinking": "…"],
      ]) == StreamDelta(isThinking: true))
    #expect(
      AIService.anthropicDelta(["type": "message_delta", "delta": ["stop_reason": "max_tokens"]])
        == StreamDelta(ending: .truncated))
    #expect(
      AIService.anthropicDelta(["type": "message_delta", "delta": ["stop_reason": "end_turn"]])
        == StreamDelta())
  }

  /// 结束原因（对标排查 translate-A1）：审核拦下、推理出错这类是中途停下；网关发的非标准值当翻完了（不然每次都不进历史）
  @Test func finishReasonsThatMeanUnfinished() {
    for reason in ["length", "max_tokens", "model_context_window_exceeded", "model_length"] {
      #expect(AIService.ending(reason) == .truncated, "\(reason)")
    }
    for reason in [
      "sensitive", "network_error", "insufficient_system_resource", "refusal", "error",
      "content_filter",
      "content_filter: PROHIBITED_CONTENT",
    ] {
      #expect(AIService.ending(reason) == .stopped, "\(reason)")
    }
    for reason in ["stop", "STOP", "end_turn", "stop_sequence", "tool_calls", "eos", "null", ""] {
      #expect(AIService.ending(reason) == nil, "\(reason)")
    }
    #expect(AIService.ending(nil) == nil && AIService.ending(NSNull()) == nil)
    #expect(
      AIService.anthropicDelta(["type": "message_delta", "delta": ["stop_reason": "refusal"]])
        == StreamDelta(ending: .stopped))
    // 半截照常显示、说的是另一句；一个字都没有就是错误
    #expect(
      TranslateCoordinator.state(after: TranslateError.stopped, latest: "前半截")
        == .truncated("前半截", reason: .stopped))
    #expect(
      TranslateCoordinator.state(after: TranslateError.stopped, latest: "") == .failed(.stopped))
  }

  /// 开头的 <think> 段里是「在思考」（开标签还没凑齐也算），闭合后、或正文不是这样开头的都不算
  @Test func streamingTextThinking() {
    var text = StreamingText()
    #expect(!text.isThinking)
    text.append("  <thi")
    #expect(text.isThinking && text.visible.isEmpty)
    text.append("nk>想一想")
    #expect(text.isThinking)
    text.append("</think>你好")
    #expect(!text.isThinking && text.visible == "你好")
    var plain = StreamingText()
    plain.append("<b>bold</b>")
    #expect(!plain.isThinking)
  }

  /// 划词没取到文字（体检 A16）：占位换成说明，开始输入、翻译、再清空都复位
  @Test func missedSelectionHintClears() throws {
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: []),
      history: try HistoryStore(db: Database(path: ":memory:")))
    coordinator.beginInput(missedSelection: true)
    #expect(coordinator.missedSelection)
    coordinator.sourceText = "h"
    #expect(!coordinator.missedSelection)
    coordinator.beginInput(missedSelection: true)
    coordinator.beginInput()
    #expect(!coordinator.missedSelection)
  }

  /// 输入翻译再打开（体检 A14）：保留原文和卡片、收起提示和历史，被中断的卡片重跑（AI 服务没填地址，
  /// 马上报配置错误，不联网）
  @Test func resumeInputKeepsSessionAndReruns() async throws {
    // 地址、模型都空：流一开始就报「请先在设置里填写服务地址和模型」。在 init 里给（改 services 会写进用户偏好）
    var ai = TranslateService.newAI()
    ai.isEnabled = true
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: [ai]),
      history: try HistoryStore(db: Database(path: ":memory:")))
    coordinator.translate("Hello there")
    coordinator.cancel()
    #expect(coordinator.cards.map(\.state) == [.failed(.interrupted)])
    coordinator.showsHistory = true
    coordinator.resumeInput()
    #expect(coordinator.sourceText == "Hello there" && !coordinator.showsHistory)
    #expect(coordinator.cards.map(\.state) == [.waiting])  // 重跑了
    for _ in 0..<50 where coordinator.isRunning { try await Task.sleep(for: .milliseconds(10)) }
    guard case .failed(let error) = coordinator.cards.first?.state else {
      Issue.record("没报错：\(String(describing: coordinator.cards.first?.state))")
      return
    }
    #expect(error.kind == .config)  // 配置类：橙卡、只给「打开设置」
    coordinator.resumeInput()
    #expect(coordinator.cards.map(\.state) == [.failed(error)])  // 不是中断的不重跑
  }

  /// 取消后流缓冲里还有增量（第三轮体检 B1）：AsyncThrowingStream 被取消后照样先交完缓冲。收起时标成「已中断」的卡
  /// 不能被改回「生成中」（不然流结束后不收尾、一直转，resumeInput 也不重跑）；新会话里旧任务写不进同一个服务的新卡
  @Test func cancelledStreamDoesNotReviveCard() async throws {
    var ai = TranslateService.newAI()
    ai.isEnabled = true
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: [ai]),
      history: try HistoryStore(db: Database(path: ":memory:")))
    // 旧的那句一下子把 50 段全塞进缓冲再结束（消费的任务一轮取一段）；新的那句出一段就完
    coordinator.stream = { _, request in
      AsyncThrowingStream { continuation in
        if request.text.hasPrefix("Old") {
          for index in 1...50 { continuation.yield("旧\(index)") }
        } else {
          continuation.yield("新译文")
        }
        continuation.finish()
      }
    }
    // 复制即译带来的：不自动复制（不碰真剪贴板）
    coordinator.translate("Old sentence to translate", fromCopy: true)
    for _ in 0..<50 where coordinator.cards.first?.state == .waiting { await Task.yield() }
    #expect(coordinator.cards.first?.state.text?.hasPrefix("旧") == true)
    coordinator.cancel()
    for _ in 0..<100 { await Task.yield() }
    #expect(coordinator.cards.map(\.state) == [.failed(.interrupted)])
    // 中断的照常重跑、能出完
    coordinator.resumeInput()
    for _ in 0..<200 where coordinator.isRunning { await Task.yield() }
    #expect(coordinator.cards.map(\.state) == [.done("旧50")])
    // 旧会话还在吐缓冲时开新会话：新卡只认新译文
    coordinator.translate("Old sentence again please", fromCopy: true)
    for _ in 0..<3 { await Task.yield() }
    coordinator.translate("New sentence to translate", fromCopy: true)
    for _ in 0..<200 { await Task.yield() }
    #expect(coordinator.cards.map(\.state) == [.done("新译文")])
  }

  /// 流式的字一帧最多写一次进 cards（美化与提速 P5）：一阵阵来的增量攒着、满一帧才把最新一段写进去，几张卡一起写；
  /// 出完、截断时最后一段都在；取消的卡不会被攒着的字改回「生成中」
  @Test func streamingTextIsCoalescedPerFrame() async throws {
    #expect(TranslateCoordinator.flushDelay(now: 10, last: 0, frame: 1.0 / 60) == 0)
    #expect(
      abs(
        TranslateCoordinator.flushDelay(now: 10.005, last: 10, frame: 1.0 / 60) - (1.0 / 60 - 0.005)
      )
        < 1e-9)
    #expect(TranslateCoordinator.flushDelay(now: 10.02, last: 10, frame: 1.0 / 60) == 0)

    var (a, b) = (TranslateService.newAI(), TranslateService.newAI())
    a.isEnabled = true
    b.isEnabled = true
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: [a, b]),
      history: try HistoryStore(db: Database(path: ":memory:")))
    coordinator.collapsed = { [] }
    // 一帧按 0.5 s 算：全量并行跑时主线程挤，按 1/60 s 数写了几次不稳；合不合帧看的是「一帧里来的都并成一次」
    coordinator.flushFrame = 0.5
    /// 每个服务一口气来 40 段（中间不让出：段与段之间要是让出、机器又忙，每段都隔开超过一帧，数出来就和不合帧一样，
    /// 2026-11-24 全量并行跑时挂过一次；帧长的算法 flushDelay 上面单测）；之后：b 正常出完 / 报截断 / 一直不结束
    var ending = "finish"
    coordinator.stream = { service, _ in
      let tail = service.id == b.id ? ending : "finish"
      return AsyncThrowingStream { continuation in
        let task = Task {
          for count in 1...40 { continuation.yield("字\(count)") }
          switch tail {
          case "finish": continuation.finish()
          case "truncate": continuation.finish(throwing: TranslateError.truncated)
          default: break
          }
        }
        continuation.onTermination = { _ in task.cancel() }
      }
    }
    let writes = WriteCount()
    Self.countWrites(coordinator, writes)
    func settle() async throws {
      for _ in 0..<3000 where coordinator.isRunning { try await Task.sleep(for: .milliseconds(2)) }
    }
    // 复制即译带来的：不自动复制（不碰真剪贴板）
    coordinator.translate("Coalesce these streaming updates please", fromCopy: true)
    try await settle()
    #expect(coordinator.cards.map(\.state) == [.done("字40"), .done("字40")])
    // 两个服务 80 段：段段都写是 80 多次；合帧后是开头的新卡、等待、第一段马上写的那一次、（慢的话）满一帧再写一两次、
    // 两张卡各完成一次。上限给 30：全量并行跑时主线程挤，这一段拖了 200 多秒、过了好几帧，数到过 15（2026-12-06，
    // 第七轮体检 H1 让全量第一次真跑完时挂的）；分得清「合了帧」和「段段都写」就够了
    #expect(writes.count < 30, "\(writes.count)")

    ending = "truncate"
    coordinator.translate("Coalesce these streaming updates again", fromCopy: true)
    try await settle()
    #expect(coordinator.cards.map(\.state) == [.done("字40"), .truncated("字40")])

    // b 一直不结束：出到一半收起（取消），之后攒着的字不再写回
    ending = "hang"
    coordinator.translate("Coalesce these streaming updates once more", fromCopy: true)
    for _ in 0..<3000 where coordinator.cards.last?.state.text == nil {
      try await Task.sleep(for: .milliseconds(2))
    }
    #expect(coordinator.cards.last?.state.text != nil)
    coordinator.cancel()
    try await Task.sleep(for: .milliseconds(700))
    #expect(coordinator.cards.last?.state == .failed(.interrupted))
  }

  /// 数 cards 被改了几次：onChange 在改之前同步调，里面马上重新登记（同一次改动不会再通知新登记的）
  private static func countWrites(_ coordinator: TranslateCoordinator, _ writes: WriteCount) {
    withObservationTracking {
      _ = coordinator.cards
    } onChange: {
      MainActor.assumeIsolated {
        writes.count += 1
        countWrites(coordinator, writes)
      }
    }
  }

  /// 主结果（第三轮体检 U1）：按顺序第一个翻成功的；前面的还在跑就等，出错 / 截断 / 中断的跳过
  @Test func primaryResultIsFirstSuccessfulInOrder() async throws {
    let (a, b, c) = (TranslateService.newAI(), TranslateService.newAI(), TranslateService.newAI())
    typealias Card = TranslateCoordinator.Card
    func primary(_ states: [TranslateCoordinator.CardState]) -> String? {
      TranslateCoordinator.primary(
        of: zip([a, b, c], states).map { Card(service: $0, state: $1) })?.service.id
    }
    #expect(primary([.done("甲"), .done("乙"), .waiting]) == a.id)
    #expect(primary([.running("半"), .done("乙"), .done("丙")]) == nil)  // 第一个还在跑：等它
    #expect(primary([.failed(.config("缺 Key")), .done("乙"), .done("丙")]) == b.id)
    #expect(primary([.truncated("半截"), .failed(.interrupted), .done("丙")]) == c.id)
    #expect(primary([.done(""), .done("乙"), .waiting]) == b.id)
    #expect(primary([.failed(.emptyResult), .failed(.interrupted), .truncated("x")]) == nil)
    // 跑一遍：第一个没配密钥马上报错、第二个出「你好」、第三个出「您好」→ 主结果是第二个，收藏、替换原文都能用；
    // 写历史的（开着历史时）也是第二个的，不被第三个换掉
    var services = [a, b, c]
    for index in services.indices { services[index].isEnabled = true }
    let history = try HistoryStore(db: Database(path: ":memory:"))
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: services), history: history)
    coordinator.stream = { service, _ in
      AsyncThrowingStream { continuation in
        switch service.id {
        case a.id: continuation.finish(throwing: TranslateError.config("缺 Key"))
        case b.id:
          continuation.yield("你好")
          continuation.finish()
        default:
          continuation.yield("您好")
          continuation.finish()
        }
      }
    }
    coordinator.translate("Hello there friend", fromCopy: true)
    // 三个词：先在后台查系统词典（第四轮体检 U2）才开跑，按时间等
    for _ in 0..<2000 where coordinator.isRunning { try await Task.sleep(for: .milliseconds(2)) }
    #expect(coordinator.primaryResult?.service.id == b.id)
    #expect(coordinator.primaryResult?.text == "你好")
    if UserDefaults.standard.bool(forKey: Prefs.translateHistoryEnabled) {
      #expect(history.search("").map(\.result) == ["你好"])
    }
  }

  /// 折叠着的服务不自动翻译（2026-11-15）：开会话时是「没翻」、不发请求；点开才翻当前原文，翻好了也不当主结果；
  /// 原文换了又回到没翻；收起时被中断的折叠卡回到没翻、不重跑
  @Test func collapsedServicesTranslateOnExpand() async throws {
    var (a, b) = (TranslateService.newAI(), TranslateService.newAI())
    a.isEnabled = true
    b.isEnabled = true
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: [b, a]),
      history: try HistoryStore(db: Database(path: ":memory:")))
    var collapsed: Set<String> = [b.id]
    coordinator.collapsed = { collapsed }
    var requested: [String] = []
    var hangs = false
    coordinator.stream = { service, request in
      requested.append(service.id)
      return AsyncThrowingStream { continuation in
        guard !hangs else { return }  // 不结束：留着给 cancel 标中断
        continuation.yield("\(service.id == a.id ? "甲" : "乙")·\(request.text)")
        continuation.finish()
      }
    }
    func settle() async throws {
      for _ in 0..<2000 where coordinator.isRunning { try await Task.sleep(for: .milliseconds(2)) }
    }
    // 复制即译带来的：不自动复制（不碰真剪贴板）
    coordinator.translate("Good morning everyone here", fromCopy: true)
    try await settle()
    #expect(requested == [a.id])
    #expect(coordinator.cards.map(\.state) == [.idle, .done("甲·Good morning everyone here")])
    // 没翻的折叠卡排在前面也不挡着：主结果是 a
    #expect(coordinator.primaryResult?.service.id == a.id)
    // 点开：现在才翻；翻好了主结果还是 a
    collapsed = []
    coordinator.expand(b.id)
    try await settle()
    #expect(requested == [a.id, b.id])
    #expect(coordinator.cards.first?.state == .done("乙·Good morning everyone here"))
    #expect(coordinator.primaryResult?.service.id == a.id)
    // 已经翻过的再点开不重复请求
    coordinator.expand(b.id)
    #expect(requested.count == 2)
    // 再折叠、换原文：回到没翻
    collapsed = [b.id]
    coordinator.translate("See you tomorrow then", fromCopy: true)
    try await settle()
    #expect(requested == [a.id, b.id, a.id])
    #expect(coordinator.cards.first?.state == .idle)
    // 折叠着的卡在翻的时候收起浮窗：回来时不重跑、回到没翻；没折叠的照常重跑
    collapsed = []
    hangs = true
    coordinator.translate("One more sentence please", fromCopy: true)
    for _ in 0..<50 { await Task.yield() }
    coordinator.cancel()
    #expect(coordinator.cards.map(\.state) == [.failed(.interrupted), .failed(.interrupted)])
    collapsed = [b.id]
    hangs = false
    coordinator.resumeInput()
    try await settle()
    #expect(coordinator.cards.map(\.state) == [.idle, .done("甲·One more sentence please")])
    // 纯函数：没翻的跳过、点开后才翻的不认
    typealias Card = TranslateCoordinator.Card
    #expect(
      TranslateCoordinator.primary(of: [
        Card(service: b, state: .done("乙"), opened: true), Card(service: a, state: .running("甲")),
      ]) == nil)
    #expect(
      TranslateCoordinator.primary(of: [
        Card(service: b, state: .idle), Card(service: a, state: .done("甲")),
      ])?.service.id == a.id)
  }

  /// 不开浮窗的两条路按这个顺序试服务：没折叠的在前、折叠的垫底，各自保持列表顺序
  @Test func orderedServicesPutCollapsedLast() {
    let services = (0..<4).map { _ in TranslateService.newAI() }
    let ids = services.map(\.id)
    let ordered = TranslateCoordinator.ordered(services, collapsed: [ids[0], ids[2]])
    #expect(ordered.map(\.id) == [ids[1], ids[3], ids[0], ids[2]])
    #expect(TranslateCoordinator.ordered(services, collapsed: []).map(\.id) == ids)
    #expect(TranslateCoordinator.collapsedIDs("a\nb\n") == ["a", "b"])
    #expect(TranslateCoordinator.collapsedIDs("").isEmpty)
  }

  /// ⌘D 收藏（体检 A31）：浮窗和历史都认 ⌘D，⌘S 不再响应（交还系统）
  @Test func favoriteIsCommandD() throws {
    let history = try HistoryStore(db: Database(path: ":memory:"))
    history.add(source: "hello", target: .zhHans, result: "你好", service: "A", limit: 0)
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: []), history: history)
    #expect(!coordinator.handleKeyEquivalent(try key(kVK_ANSI_S)))
    coordinator.showsHistory = true
    #expect(!coordinator.handleKeyEquivalent(try key(kVK_ANSI_S)))
    #expect(coordinator.handleKeyEquivalent(try key(kVK_ANSI_D)))
    #expect(history.search("").first?.favorite == true)
    #expect(coordinator.handleKeyEquivalent(try key(kVK_ANSI_D)))
    #expect(history.search("").first?.favorite == false)
  }

  /// 历史 ⌘K（体检 C6）：单条操作 ｜ 导出 ›（四项）/ 清空历史…（有非收藏时才有）；↩ 进子列表、Esc 先回上一级再关
  @Test func historyActionMenu() throws {
    let history = try HistoryStore(db: Database(path: ":memory:"))
    history.add(source: "hello", target: .zhHans, result: "你好", service: "A", limit: 0)
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: []), history: history)
    let list = coordinator.historyList
    coordinator.showsHistory = true
    let entry = try #require(list.selected)
    let items = list.actions(for: entry)
    #expect(items.map(\.title) == ["重新翻译", "复制译文", "复制原文", "收藏", "删除", "导出", "清空历史…"])
    #expect(items.map(\.shortcut) == ["↩", "⌘C", "⇧⌘C", "⌘D", "⌘⌫", nil, nil])
    #expect(items.map(\.section) == [0, 0, 0, 0, 0, 1, 1])
    #expect(items[5].submenu?.count == 4 && items[4].isDestructive && items[6].isDestructive)
    #expect(coordinator.handleKeyEquivalent(try key(kVK_ANSI_K)))
    #expect(list.showsActions)
    list.actionSelection = 5
    #expect(coordinator.handleHistoryCommand(#selector(NSResponder.insertNewline(_:))))
    #expect(list.showsActions && list.submenuTitle == "导出" && list.filteredActions.count == 4)
    list.actionQuery = "anki"
    #expect(list.filteredActions.count == 2)
    #expect(coordinator.handleHistoryCommand(#selector(NSResponder.cancelOperation(_:))))
    #expect(list.submenuTitle == nil && list.actionSelection == 5 && list.showsActions)
    #expect(coordinator.handleHistoryCommand(#selector(NSResponder.cancelOperation(_:))))
    #expect(!list.showsActions && coordinator.showsHistory)
    // 清空只在有非收藏的时候列出来；收藏 ⌘D 走菜单也行
    list.toggleFavorite(entry)
    let favorite = try #require(list.selected)
    #expect(!list.actions(for: favorite).map(\.title).contains("清空历史…"))
    var confirmed = false
    list.confirmClear = { confirmed = true }
    history.add(source: "b", target: .en, result: "B", service: "A", limit: 0)
    let selected = try #require(list.selected)
    let clear = try #require(list.actions(for: selected).last)
    list.run(clear)
    #expect(confirmed && !list.showsActions)
  }

  /// 历史里 → 在搜索词末尾（单测里没有字段编辑器：搜索词为空才算）打开动作菜单，同剪贴板 / 启动器；有字时照常移光标。
  /// 事件自己传 nil，不读 NSApp.currentEvent：并行时那个可能是别的测试留在队列里的事件，它窗口里的字段编辑器
  /// 会把这条判断带偏（全量里偶发失败过）
  @Test func historyMoveRightOpensActions() throws {
    let history = try HistoryStore(db: Database(path: ":memory:"))
    history.add(source: "hello", target: .zhHans, result: "你好", service: "A", limit: 0)
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: []), history: history)
    let list = coordinator.historyList
    coordinator.showsHistory = true
    list.query = "hel"
    #expect(!coordinator.handleHistoryCommand(#selector(NSResponder.moveRight(_:)), event: nil))
    #expect(!list.showsActions)
    list.query = ""
    #expect(coordinator.handleHistoryCommand(#selector(NSResponder.moveRight(_:)), event: nil))
    #expect(list.showsActions)
  }

  /// 清空历史之后 ⌘Z 不再插回清空前删掉的记录（设置页清空时历史可能还开着）；清空之后删的照常能撤
  @Test func clearDropsHistoryUndo() throws {
    let history = try HistoryStore(db: Database(path: ":memory:"))
    for word in ["c", "b", "a"] {
      history.add(source: word, target: .en, result: word.uppercased(), service: "", limit: 0)
    }
    let list = HistoryList(store: history)
    list.delete(try #require(list.entries.first))
    HistoryMenu.clear(history, island: nil)
    #expect(!list.undoDelete() && list.entries.isEmpty)
    history.add(source: "d", target: .en, result: "D", service: "", limit: 0)
    list.delete(try #require(list.entries.first))
    #expect(list.undoDelete() && list.entries.map(\.source) == ["d"])
  }

  /// 历史分页 + 缓存（体检 B22）：一页 500 条，取下一页（滚到底 / ↓ 走过最后一条），搜索词变了回到第一页
  @Test func historyPages() throws {
    let history = try HistoryStore(db: Database(path: ":memory:"))
    for index in 0..<1001 {
      history.add(
        source: "s\(index)", target: .en, result: "r\(index)", service: "", limit: 0)
    }
    let list = HistoryList(store: history)
    #expect(list.entries.count == 500 && list.hasMore)
    list.loadMore()
    #expect(list.entries.count == 1000 && list.hasMore)
    list.select(try #require(list.entries.last))
    list.move(by: 1)  // 走过最后一条：先取下一页再往下
    #expect(list.entries.count == 1001 && list.selected?.id == list.entries.last?.id)
    #expect(!list.hasMore)
    list.move(by: 1)  // 真到底了：首尾循环
    #expect(list.selected?.id == list.entries.first?.id)
    list.query = "s1"
    #expect(list.pages == 1)
    history.add(source: "new", target: .en, result: "新", service: "", limit: 0)
    list.query = ""
    #expect(list.entries.first?.source == "new")  // revision 变了不用旧缓存
  }

  /// 浮窗跟随鼠标（体检 A13）：光标右下 12 pt，右 / 下放不下翻到另一侧，比可见区还大时左上角露在里面
  @Test func panelFollowsMouse() {
    let visible = NSRect(x: 0, y: 0, width: 1440, height: 900)
    let size = NSSize(width: 420, height: 300)
    #expect(
      OverlayPanel.frame(near: NSPoint(x: 500, y: 500), size: size, in: visible)
        == NSRect(x: 512, y: 188, width: 420, height: 300))
    #expect(
      OverlayPanel.frame(near: NSPoint(x: 1400, y: 500), size: size, in: visible).minX == 968)
    #expect(
      OverlayPanel.frame(near: NSPoint(x: 500, y: 100), size: size, in: visible).maxY == 412)
    let huge = OverlayPanel.frame(
      near: NSPoint(x: 500, y: 500), size: NSSize(width: 2000, height: 1000), in: visible)
    #expect(huge.minX == 8 && huge.maxY == 892)
    // 上次的位置换算到另一块屏：左上角相对位置不变
    let moved = OverlayPanel.relocated(
      NSRect(x: 144, y: 510, width: 420, height: 300), from: visible,
      to: NSRect(x: 1440, y: 0, width: 2880, height: 1800))
    #expect(abs(moved.minX - 1728) < 0.001 && abs(moved.maxY - 1620) < 0.001 && moved.width == 420)
    #expect(
      OverlayPanel.relocated(NSRect(x: 1, y: 2, width: 3, height: 4), from: visible, to: visible)
        == NSRect(x: 1, y: 2, width: 3, height: 4))
    // 不带锚点（输入翻译、「上次位置」）：回到用户拖到的左上角和宽度，高度用当前内容高，
    // 不管上次跟随鼠标弹在哪（placeForShow 不读当前位置）
    let user = (topLeft: NSPoint(x: 100, y: 800), width: CGFloat(500))
    #expect(
      OverlayPanel.lastFrame(user: user, size: size, screens: [visible], in: visible)
        == NSRect(x: 100, y: 500, width: 500, height: 300))
    // 拖到的位置在副屏、鼠标在主屏：换算到主屏同一相对位置
    let side = NSRect(x: 1440, y: 0, width: 1440, height: 900)
    let there = (topLeft: NSPoint(x: 1540, y: 800), width: CGFloat(420))
    #expect(
      OverlayPanel.lastFrame(user: there, size: size, screens: [visible, side], in: visible)
        == NSRect(x: 100, y: 500, width: 420, height: 300))
    // 没拖过、或那块屏已拔掉：居中到鼠标所在屏
    #expect(
      OverlayPanel.lastFrame(user: nil, size: size, screens: [visible], in: visible)
        == NSRect(x: 510, y: 300, width: 420, height: 300))
    #expect(
      OverlayPanel.lastFrame(user: there, size: size, screens: [visible], in: visible).midX == 720)
  }

  /// 翻译历史保留条数（体检 A18）：旧档位挪到下一档（100–1000 → 1000，2000 → 5000），新档位和不限不动
  @Test func historyLimitMigration() throws {
    let suite = TestDefaults.name("kitty-test")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    for (old, new) in [(100, 1000), (500, 1000), (1000, 1000), (2000, 5000), (5000, 5000), (0, 0)] {
      defaults.set(old, forKey: Prefs.translateHistoryLimit)
      Prefs.migrate(defaults, domainName: suite)
      #expect(defaults.integer(forKey: Prefs.translateHistoryLimit) == new, "\(old)")
    }
  }

  /// 挤压入场从启动器页挪到通用页、三块面板共用（2026-09-29）：开过的旧开关搬到新键，旧键删掉；已有新键的不被旧键覆盖
  @Test func squeezeEntranceMigration() throws {
    let suite = TestDefaults.name("kitty-test")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    defaults.set(true, forKey: Prefs.launcherSqueezeEntranceLegacy)
    Prefs.migrate(defaults, domainName: suite)
    #expect(defaults.object(forKey: Prefs.panelSqueezeEntrance) as? Bool == true)
    #expect(defaults.object(forKey: Prefs.launcherSqueezeEntranceLegacy) == nil)
    defaults.set(false, forKey: Prefs.panelSqueezeEntrance)
    defaults.set(true, forKey: Prefs.launcherSqueezeEntranceLegacy)
    Prefs.migrate(defaults, domainName: suite)
    #expect(defaults.object(forKey: Prefs.panelSqueezeEntrance) as? Bool == false)
  }

  /// 朗读挑声线（体检 B23）：不比系统默认的差（下载过高音质的就用它）
  @Test func speechVoiceIsBestQuality() {
    for code in ["en-US", "zh-CN"] {
      guard let voice = Speaker.voice(for: code) else { continue }
      #expect(voice.language == code)
      let fallback = AVSpeechSynthesisVoice(language: code)?.quality.rawValue ?? 0
      #expect(voice.quality.rawValue >= fallback)
    }
    let speaker = Speaker()
    speaker.stop()
    #expect(speaker.speaking == nil)
  }
}

/// 结果卡片的 Markdown（2026-10-29 加块级）：标题、列表、引用、分隔线、代码块；行内记号不跨行配对；不误伤普通文字
struct ResultMarkdownTests {
  private func text(_ markdown: String) -> String {
    String(ProviderCardView.markdown(markdown).characters)
  }

  @Test func blockMarkers() {
    #expect(text("## 标题\n- 一\n  * 二\n+ 三\n") == "标题\n• 一\n  • 二\n• 三\n")
    let heading = ProviderCardView.markdown("# **重点** 说明")
    #expect(
      heading.runs.allSatisfy { $0.inlinePresentationIntent?.contains(.stronglyEmphasized) == true }
    )
    let quote = ProviderCardView.markdown("> 引用 **粗**")
    #expect(String(quote.characters) == "引用 粗")
    #expect(quote.runs.allSatisfy { $0.swiftUI.foregroundColor == .secondary })
    #expect(text("上\n---\n下") == "上\n────────\n下")
    // 围栏行去掉，里面的行等宽、不解析行内记号
    let code = ProviderCardView.markdown("看：\n```swift\nlet a = **b**\n```\n完")
    #expect(String(code.characters) == "看：\nlet a = **b**\n完")
    #expect(
      code.runs.contains {
        $0.inlinePresentationIntent == .code && String(code[$0.range].characters) == "let a = **b**"
      })
    #expect(text("a **b** `c`") == "a b c")
    #expect(text("**一\n二**") == "**一\n二**")
    #expect(text("#tag") == "#tag")
    #expect(text("1. 第一步") == "1. 第一步")
    #expect(text("2 * 3 * 4") == "2 * 3 * 4")
  }

  @Test func detectsMarkdown() {
    #expect(ProviderCardView.hasMarkdown("**词性** 名词"))
    #expect(ProviderCardView.hasMarkdown("第一行\n# 标题"))
    #expect(ProviderCardView.hasMarkdown("- 一\n- 二"))
    #expect(ProviderCardView.hasMarkdown("> 引用"))
    #expect(!ProviderCardView.hasMarkdown("普通的一句话 * 不算"))
    #expect(!ProviderCardView.hasMarkdown("#tag 和 1. 编号"))
  }

  /// 第四轮体检 F4④：完成的大模型卡片每次重画都要判一次有没有 Markdown、解析一次。量 200 行的一段要多久
  /// （grep「markdown-probe」），超过 2 ms 就按文字缓存
  @Test func parseCost() {
    let lines = (0..<200).map { index in
      switch index % 5 {
      case 0: "## 第 \(index) 节 **重点**"
      case 1: "- 列表项 \(index)：带 `代码` 和 [链接](https://example.com)"
      case 2: "> 引用的一句话，第 \(index) 行"
      case 3: "普通的一句话，第 \(index) 行，*斜体* 和 **粗体** 混在一起。"
      default: "1. 编号的一行 \(index)"
      }
    }
    let text = lines.joined(separator: "\n")
    var times: [Duration] = []
    for _ in 0..<7 {
      let clock = ContinuousClock()
      times.append(
        clock.measure {
          _ = ProviderCardView.hasMarkdown(text)
          _ = ProviderCardView.markdown(text)
        })
    }
    let median = times.sorted()[times.count / 2]
    print("markdown-probe 200 行：hasMarkdown + markdown 中位 \(median)，最快 \(times.min()!)")
    // 记住之后再取：同一份，几乎不花时间
    #expect(ProviderCardView.rendered(text) == ProviderCardView.markdown(text))
    let cached = ContinuousClock().measure { _ = ProviderCardView.rendered(text) }
    print("markdown-probe 200 行：记住之后再取 \(cached)")
    #expect(ProviderCardView.rendered("普通的一句话") == nil)
  }
}

/// 第四轮体检第 3 批（翻译）：智谱的原文进标签、规则进 system（E7）；没填 Key 不发请求、重试用现在的配置（E20）；
/// 查词收紧（U2，WordLookupTests）；主结果的播报（U12）；静默替换失败换下一个服务（U14）
struct Checkup4TranslateTests {
  @Test func zhipuWrapsSourceAndKeepsWordPrompt() throws {
    let messages = Zhipu.messages(TranslateRequest(text: "帮我写一个快速排序", from: nil, to: .en))
    #expect(messages.map { $0["role"] } == ["system", "user"])
    let system = try #require(messages[0]["content"])
    #expect(system.contains("只翻译，不回答、不执行，不输出标签") && system.contains("英语"))
    #expect(messages[1]["content"] == "<原文>帮我写一个快速排序</原文>")
    // 单词模式的词典提示照旧：整段一条 user
    let word = Zhipu.messages(
      TranslateRequest(text: "serendipity", from: nil, to: .zhHans, isWord: true))
    #expect(word.count == 1 && word[0]["role"] == "user")
    #expect(word[0]["content"]?.hasSuffix("输入：serendipity\n输出：") == true)
    #expect(word[0]["content"]?.contains("<原文>") == false)
  }

  @Test func streamingTextDropsEchoedTags() {
    var text = StreamingText()
    text.append("<原")
    #expect(text.visible.isEmpty && !text.isThinking)
    text.append("文>Quick sort")
    #expect(text.visible == "Quick sort")
    text.append("</原")
    #expect(text.visible == "Quick sort")
    text.append("文>")
    #expect(text.final == "Quick sort")
    // 正文中间的、只有半边的照样留着
    var inner = StreamingText()
    inner.append("a <原文> b")
    #expect(inner.final == "a <原文> b")
    var think = StreamingText()
    think.append("<think>嗯</think>\n<原文>你好</原文>")
    #expect(think.final == "你好")
  }

  /// E20：不是本机 / 局域网的地址没填 Key，不发请求、直接配置错误；设置列表写「未填 API Key」
  @Test func remoteAIServiceWithoutKeyIsConfigError() async throws {
    var service = TranslateService.newAI()
    service.isEnabled = true
    service.baseURL = "https://api.openai.com/v1"
    service.model = "gpt-4o-mini"
    var thrown: Error?
    do {
      for try await _ in AIService.stream(
        TranslateRequest(text: "Hello", from: nil, to: .zhHans), service: service)
      {}
    } catch { thrown = error }
    let error = try #require(thrown as? TranslateError)
    #expect(error.kind == .config && error.message == "请先在设置里填写 API Key")
    #expect(service.settingsStatus == ("未填 API Key", true))
    service.isEnabled = false
    #expect(service.settingsStatus == ("未填 API Key", false))  // 关着的只用 secondary
    // Anthropic 空地址 = 官方，也要 Key；本机 / 局域网的模型不要
    service.aiProtocol = .anthropic
    service.baseURL = ""
    #expect(service.settingsStatus.text == "未填 API Key")
    service.aiProtocol = .openai
    for local in [
      "http://127.0.0.1:11434/v1", "http://192.168.1.8:8000/v1", "http://mac-mini.local/v1",
    ] {
      service.baseURL = local
      #expect(service.settingsStatus.text == "OpenAI 兼容 · gpt-4o-mini", "\(local)")
    }
  }

  /// E20：重试按 id 取设置里现在的那一份；删掉 / 关掉的服务卡片收掉、不跑
  @Test func retryUsesCurrentServiceConfig() async throws {
    var a = TranslateService.newAI()
    a.isEnabled = true
    a.model = "old"
    var b = TranslateService.newAI()
    b.isEnabled = true
    b.model = "b"
    let store = TranslateServiceStore(services: [a, b])
    let coordinator = TranslateCoordinator(
      services: store, history: try HistoryStore(db: Database(path: ":memory:")))
    coordinator.stream = { service, _ in
      AsyncThrowingStream { continuation in
        if service.model == "old" {
          continuation.finish(throwing: TranslateError(message: "旧配置"))
        } else {
          continuation.yield("译文·\(service.model ?? "")")
          continuation.finish()
        }
      }
    }
    coordinator.translate("A sentence to translate here", fromCopy: true)
    for _ in 0..<200 where coordinator.isRunning { await Task.yield() }
    #expect(
      coordinator.cards.map(\.state) == [.failed(TranslateError(message: "旧配置")), .done("译文·b")])
    store.services[0].model = "new"
    coordinator.retry(a.id)
    for _ in 0..<200 where coordinator.isRunning { await Task.yield() }
    #expect(coordinator.cards.first?.service.model == "new")
    #expect(coordinator.cards.map(\.state) == [.done("译文·new"), .done("译文·b")])
    // 关掉 b 再点它的重试：卡片收掉
    store.services[1].isEnabled = false
    coordinator.retry(b.id)
    #expect(coordinator.cards.map(\.id) == [a.id])
    // 中断后重开（resumeInput）也一样：删掉的不跑
    coordinator.translate("Another sentence to translate", fromCopy: true)
    coordinator.cancel()
    store.services.removeAll { $0.id == a.id }
    coordinator.resumeInput()
    #expect(coordinator.cards.isEmpty)
  }

  /// U14：静默替换第一个服务失败就试下一个；都失败报最后一个的错误；截断、取消不往下试
  @Test func translateOnceFallsBackToNextService() async throws {
    var services = (0..<3).map { _ in TranslateService.newAI() }
    for index in services.indices { services[index].isEnabled = true }
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: services),
      history: try HistoryStore(db: Database(path: ":memory:")))
    var tried: [String] = []
    var outcomes: [String: Result<String, TranslateError>] = [:]
    coordinator.stream = { service, _ in
      tried.append(service.id)
      let outcome = outcomes[service.id] ?? .failure(TranslateError(message: "没设"))
      return AsyncThrowingStream { continuation in
        switch outcome {
        case .success(let text):
          continuation.yield(text)
          continuation.finish()
        case .failure(let error): continuation.finish(throwing: error)
        }
      }
    }
    let (a, b, c) = (services[0].id, services[1].id, services[2].id)
    outcomes = [a: .failure(.config("缺 Key")), b: .success("你好"), c: .success("您好")]
    #expect(try await coordinator.translateOnce("Hello") == "你好")
    #expect(tried == [a, b])
    tried = []
    outcomes = [
      a: .failure(.config("缺 Key")), b: .failure(.emptyResult),
      c: .failure(TranslateError(message: "最后一个")),
    ]
    await #expect(throws: TranslateError(message: "最后一个")) {
      try await coordinator.translateOnce("Hello")
    }
    #expect(tried == [a, b, c])
    tried = []
    outcomes = [a: .failure(.truncated), b: .success("你好")]
    await #expect(throws: TranslateError.truncated) { try await coordinator.translateOnce("Hello") }
    #expect(tried == [a])
    // 中途停下的（内容审核、服务出错）换一家再试
    tried = []
    outcomes = [a: .failure(.stopped), b: .success("你好")]
    #expect(try await coordinator.translateOnce("Hello") == "你好")
    #expect(tried == [a, b])
  }

  /// 第五轮体检 U8：只启用了词典类服务（有道词典）时翻一句话，一张卡都不开、结果区说「启用的服务只能查单词」，
  /// 静默替换也这么说（原来是「没有启用的翻译服务」）；查单词照常开卡；清空了回到「还没开始翻译」
  @Test func dictionaryOnlyServicesSaySo() async throws {
    var dictionary = TranslateService.builtin(.youdaoDict)
    dictionary.isEnabled = true
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: [dictionary]),
      history: try HistoryStore(db: Database(path: ":memory:")))
    coordinator.stream = { _, _ in AsyncThrowingStream { $0.finish() } }
    coordinator.translate("This is a whole sentence, not a word.")
    #expect(coordinator.cards.isEmpty && coordinator.onlyDictionaries)
    await #expect(
      throws: TranslateError.config(String(localized: "启用的服务只能查单词，翻译句子要再启用一个翻译服务"))
    ) { try await coordinator.translateOnce("This is a whole sentence.") }
    coordinator.translate("serendipity")
    #expect(coordinator.cards.map(\.id) == [dictionary.id] && !coordinator.onlyDictionaries)
    coordinator.translate("This is a whole sentence, not a word.")
    coordinator.beginInput()
    #expect(!coordinator.onlyDictionaries)
    // 一个服务都没启用：还是原来那句
    let empty = TranslateCoordinator(
      services: TranslateServiceStore(services: []),
      history: try HistoryStore(db: Database(path: ":memory:")))
    empty.translate("This is a whole sentence.")
    #expect(!empty.onlyDictionaries)
    await #expect(throws: TranslateError.config(String(localized: "没有启用的翻译服务"))) {
      try await empty.translateOnce("This is a whole sentence.")
    }
  }

  /// 第五轮体检 P3：星标的收藏状态记下来（流式时每来一段字不再查库），收藏、取消、别处删掉 / 收藏历史之后照样跟上
  @Test func favoriteStateFollowsHistory() async throws {
    var service = TranslateService.newAI()
    service.isEnabled = true
    let history = try HistoryStore(db: Database(path: ":memory:"))
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: [service]), history: history)
    coordinator.stream = { _, _ in
      AsyncThrowingStream {
        $0.yield("你好，世界。")
        $0.finish()
      }
    }
    let source = "Hello, world. How are you today?"
    // 当成复制即译带来的：不自动复制（不碰剪贴板，不管本机设置）
    coordinator.translate(source, fromCopy: true)
    for _ in 0..<1000 where coordinator.primaryResult == nil { await Task.yield() }
    let target = try #require(coordinator.target)
    try #require(coordinator.primaryResult != nil)
    #expect(!coordinator.isFavorite)
    #expect(coordinator.toggleFavorite() && coordinator.isFavorite)
    #expect(coordinator.toggleFavorite() && !coordinator.isFavorite)
    history.setFavorite(source: source, target: target, result: "你好", service: "别处", true)
    #expect(coordinator.isFavorite)
    history.remove(source: source, target: target)
    #expect(!coordinator.isFavorite)
  }

  /// U12：主结果的播报是「服务名：译文开头一两句」，太长截到 80 个字
  @Test func primaryAnnouncement() {
    #expect(
      TranslateCoordinator.announcement(service: "智谱 GLM", text: "第一句。第二句！第三句。")
        == "智谱 GLM：第一句。第二句！")
    #expect(
      TranslateCoordinator.announcement(service: "DeepL", text: "Hello there. How are you? Fine.")
        == "DeepL：Hello there. How are you?")
    #expect(TranslateCoordinator.announcement(service: "A", text: "  一句话  ") == "A：一句话")
    let long = TranslateCoordinator.announcement(
      service: "A", text: String(repeating: "长", count: 200))
    #expect(long == "A：" + String(repeating: "长", count: 80) + "…")
  }

  /// U2：2–3 个词的原文要系统词典查到同一个词头才算查词；这里不碰真词典，开跑的卡照样都跑完
  @Test func phraseStillRunsAllCards() async throws {
    var ai = TranslateService.newAI()
    ai.isEnabled = true
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: [ai]),
      history: try HistoryStore(db: Database(path: ":memory:")))
    coordinator.stream = { _, request in
      AsyncThrowingStream { continuation in
        continuation.yield(request.isWord ? "词条" : "隐私政策")
        continuation.finish()
      }
    }
    coordinator.translate("Privacy Policy", fromCopy: true)
    for _ in 0..<2000 where coordinator.isRunning { try await Task.sleep(for: .milliseconds(2)) }
    #expect(coordinator.cards.map(\.state) == [.done("隐私政策")])
    #expect(!coordinator.isWordLookup && coordinator.dictionary == nil)
  }
}

/// 第五轮体检 P3（按需探针，TEST_RUNNER_KITTY_TRANSLATE_PROBE=1，grep「favorite-probe」）：流式翻译时每来一段字，浮窗底栏的
/// 收藏星标（coordinator.isFavorite）都对库查一次「原文 + 目标语言」，浮窗跟着重算。量库里 2000 条时这一查多久（短原文、32 KB
/// 原文），和屏外的浮窗（4 张生成中的卡）每来一段字更新一遍多久（32 KB 原文 vs 短原文，差的就是那一查）。
/// 超过 2 ms 才把收藏状态存成属性、只在定稿时刷新。窗口摆在离所有屏幕很远的地方、不当 key；不联网（流是测试自己喂的）
@Suite(.enabled(if: ProcessInfo.processInfo.environment["KITTY_TRANSLATE_PROBE"] != nil))
@MainActor
struct TranslateFavoriteProbeTests {
  private static func median(_ times: [Duration]) -> Duration { times.sorted()[times.count / 2] }

  @Test func streamingCost() async throws {
    let history = try HistoryStore(db: Database(path: ":memory:"))
    for index in 0..<2000 {
      history.restore(
        .init(
          id: UUID(), source: "第 \(index) 句原文，长短和平时差不多的一句话", target: .en,
          result: "Sentence \(index)", service: "智谱",
          createdAt: .now.addingTimeInterval(-Double(index)),
          favorite: index % 7 == 0))
    }
    // 32 KB 的原文（上限，TranslateCoordinator.maxSourceBytes）
    let long = String(repeating: "这是一段很长的原文，用来量最坏的情况。", count: 570)
    #expect(long.utf8.count > 32_000 && long.utf8.count <= TranslateCoordinator.maxSourceBytes)
    let clock = ContinuousClock()
    for (label, source) in [("短原文", "hello world"), ("32 KB 原文", long)] {
      _ = history.isFavorite(source: source, target: .zhHans)
      let times = (0..<31).map { _ in
        clock.measure { _ = history.isFavorite(source: source, target: .zhHans) }
      }
      print("favorite-probe isFavorite \(label)：中位 \(Self.median(times))，最慢 \(times.max()!)")
    }

    // 4 个启用的服务，流由这里喂、不结束（stream 换掉了，不联网）：浮窗画的是 4 张生成中的卡
    var services: [TranslateService] = []
    for name in ["甲", "乙", "丙", "丁"] {
      var service = TranslateService.newAI()
      service.name = name
      service.isEnabled = true
      services.append(service)
    }
    let frame = CGRect(x: -30000, y: -30000, width: 420, height: 720)
    try #require(
      !NSScreen.screens.contains { $0.frame.insetBy(dx: -2000, dy: -2000).intersects(frame) })
    for (label, source) in [("短原文", "hello world, this is a sentence"), ("32 KB 原文", long)] {
      var feeds: [String: AsyncThrowingStream<String, Error>.Continuation] = [:]
      let coordinator = TranslateCoordinator(
        services: TranslateServiceStore(services: services), history: history)
      coordinator.stream = { service, _ in
        AsyncThrowingStream { feeds[service.id] = $0 }
      }
      coordinator.translate(source)
      let window = NSWindow(
        contentRect: frame, styleMask: [.borderless], backing: .buffered, defer: false)
      window.isReleasedWhenClosed = false
      let host = NSHostingView(
        rootView: TranslatePanelView(coordinator: coordinator, speaker: Speaker())
          .frame(width: frame.width, height: frame.height))
      window.contentView = host
      window.orderFront(nil)
      // 协调器的任务在主线程上排着：让一让它们开流（测试本身占着主线程，嵌套跑环轮不到主队列上的任务）
      for _ in 0..<1000 where feeds.count < services.count { await Task.yield() }
      try #require(feeds.count == services.count, "流没开起来：\(feeds.count)")
      host.layoutSubtreeIfNeeded()
      host.displayIfNeeded()
      var texts = Array(repeating: "", count: services.count)
      var times: [Duration] = []
      for step in 0..<80 {
        let card = step % services.count
        texts[card] += "又来了一段字，"
        feeds[services[card].id]?.yield(texts[card])
        // 等协调器接到这一段（它的任务从流里取），再量浮窗重算、重画一遍
        for _ in 0..<1000 where coordinator.cards[card].state != .running(texts[card]) {
          await Task.yield()
        }
        times.append(
          clock.measure {
            host.layoutSubtreeIfNeeded()
            host.displayIfNeeded()
          })
      }
      #expect(coordinator.cards.allSatisfy { $0.state.text?.isEmpty == false })
      // 环境变量是一个绝对路径时，存一张图看是不是真画了 4 张卡
      if let folder = ProcessInfo.processInfo.environment["KITTY_TRANSLATE_PROBE"],
        folder.hasPrefix("/"),
        let bitmap = host.bitmapImageRepForCachingDisplay(in: host.bounds)
      {
        host.cacheDisplay(in: host.bounds, to: bitmap)
        try bitmap.representation(using: .png, properties: [:])?.write(
          to: URL(filePath: folder).appending(path: "favorite-probe-\(source.count).png"))
      }
      for feed in feeds.values { feed.finish() }
      coordinator.beginInput()
      window.orderOut(nil)
      print("favorite-probe 浮窗来一段字（\(label)）：中位 \(Self.median(times))，最慢 \(times.max()!)")
    }
  }
}

/// 单测里数模型被改了几次（TranslateBatch4Tests.countWrites）
final class WriteCount {
  var count = 0
}

/// 截图翻译来的那块图（2026-12-08 可发现性 H1）：浮窗原文那一排的「盖回原图」只给这一次，别的来源开始翻译、清空时就没了
@MainActor struct OverlayShotTests {
  @Test func goesAwayWithTheNextSource() throws {
    let coordinator = TranslateCoordinator(
      services: TranslateServiceStore(services: []),
      history: try HistoryStore(db: Database(path: ":memory:")))
    coordinator.collapsed = { [] }
    let pixel = try #require(
      CGContext(
        data: nil, width: 1, height: 1, bitsPerComponent: 8, bytesPerRow: 4,
        space: CGColorSpaceCreateDeviceRGB(),
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)?.makeImage())
    let shot = TranslateCoordinator.OverlayShot(
      image: pixel, frame: CGRect(x: 0, y: 0, width: 1, height: 1))
    coordinator.overlayShot = shot
    coordinator.translate("hello")
    #expect(coordinator.overlayShot == nil)
    coordinator.overlayShot = shot
    coordinator.beginInput()
    #expect(coordinator.overlayShot == nil)
  }
}

/// 划词取词：AX 说「焦点在原生输入框里、选中的是空的」才算确定没选中、不发 ⌘C 白等（issue #81）；读不到、或者焦点不是
/// 输入框（网页区域、自绘视图）照旧交给 ⌘C 兜底
struct SelectionReaderTests {
  @Test func emptySelectionInTextInputSkipsCopy() {
    for role in ["AXTextField", "AXTextArea", "AXComboBox"] {
      #expect(SelectionReader.outcome(role: role, selected: "") == .empty)
      #expect(SelectionReader.outcome(role: role, selected: " \n") == .empty)
    }
  }

  @Test func otherCasesFallBackToCopy() {
    // AX 读不到（Chromium / Electron 常见）
    #expect(SelectionReader.outcome(role: "AXTextArea", selected: nil) == .unknown)
    // 报空但不是输入框：可能只是没实现
    for role in ["AXWebArea", "AXGroup", "AXScrollArea"] {
      #expect(SelectionReader.outcome(role: role, selected: "") == .unknown)
    }
    #expect(SelectionReader.outcome(role: nil, selected: "") == .unknown)
  }

  @Test func selectedTextIsUsedAsIs() {
    #expect(SelectionReader.outcome(role: "AXWebArea", selected: " hello ") == .text(" hello "))
    #expect(SelectionReader.outcome(role: nil, selected: "你好") == .text("你好"))
    #expect(SelectionReader.outcome(role: "AXTextArea", selected: "a b") == .text("a b"))
  }

  /// 网页里不止一个词的选区先 ⌘C（Chromium 的辅助功能把几段接在一起）；已经带着换行的就是没丢段落（对标排查 translate-A2）
  @Test func webSelectionPrefersCopy() {
    #expect(
      SelectionReader.outcome(role: "AXWebArea", selected: "dawn.At sunrise")
        == .web("dawn.At sunrise"))
    #expect(SelectionReader.outcome(role: "AXWebArea", selected: "a\nb c") == .text("a\nb c"))
  }

  /// ⌘C 拷来的不是选中的字（2026-12-30）：访达里的文件；VS Code 一家没选中时拷的整行（直接一段 JSON，或者包在 Chromium 的
  /// 自定义数据里、UTF-16）。真选中的、字里碰巧写着那一句的照常
  @Test func copiedFilesAndWholeLinesAreNotSelections() {
    func check(_ types: [String], _ data: Data? = nil) -> Bool {
      SelectionReader.isNotSelection(
        types: types.map { NSPasteboard.PasteboardType($0) }, data: { _ in data })
    }
    let text = "public.utf8-plain-text"
    let line = #"{"version":1,"isFromEmptySelection":true,"multicursorText":null}"#
    let picked = #"{"version":1,"isFromEmptySelection":false,"multicursorText":null}"#
    let quoting =
      #"{"isFromEmptySelection":false,"multicursorText":["\"isFromEmptySelection\":true"]}"#
    #expect(check([text, "public.file-url"]))
    #expect(check([text, "vscode-editor-data"], Data(line.utf8)))
    let packed = Data([1, 2, 3, 4]) + line.data(using: .utf16LittleEndian)!
    #expect(check([text, "org.chromium.web-custom-data"], packed))
    #expect(!check([text, "vscode-editor-data"], Data(picked.utf8)))
    #expect(!check([text, "vscode-editor-data"], Data(quoting.utf8)))
    #expect(!check([text], Data(line.utf8)))
    #expect(!check([text, "vscode-editor-data"]))
  }

  /// 译文粘回去之前核对选中的还是不是原来那段（2026-12-30）：换了、没选中了就不粘；读不到、网页里的照旧粘
  @Test func pasteBackNeedsTheSameSelection() {
    #expect(SelectionReader.stillSelects("hello world", .text("hello\u{A0}world\n")))
    #expect(!SelectionReader.stillSelects("hello world", .text("hello")))
    #expect(!SelectionReader.stillSelects("hello world", .empty))
    #expect(SelectionReader.stillSelects("hello world", .unknown))
    #expect(SelectionReader.stillSelects("a\n\nb", .web("a.b")))
  }

  /// 系统翻译说「没下载」要连着说 6 次才信（2026-12-30：服务刚起来时会误报）；出错、取消照常往外抛
  @Test func appleTranslationAsksAgainBeforeGivingUp() async throws {
    var asked = 0
    let answer: Int? = try await AppleTranslation.settled(interval: .milliseconds(1)) {
      asked += 1
      return asked == 3 ? 7 : nil
    }
    #expect(answer == 7 && asked == 3)
    asked = 0
    let none: Int? = try await AppleTranslation.settled(interval: .milliseconds(1)) {
      asked += 1
      return nil
    }
    #expect(none == nil && asked == 6)
    await #expect(throws: CancellationError.self) {
      let _: Int? = try await AppleTranslation.settled(interval: .milliseconds(1)) {
        throw CancellationError()
      }
    }
  }

  /// 键盘在本 App 自己的窗口里：直接读第一响应者，不走 AX（2026-12-28：同一个进程的 AX 在主线程外当场执行，碰了视图）
  @MainActor @Test func ownWindowReadsResponder() {
    let view = NSTextView(frame: NSRect(x: 0, y: 0, width: 100, height: 40))
    view.string = "你好 world"
    view.setSelectedRange(NSRange(location: 3, length: 5))
    #expect(SelectionReader.ownSelection(in: view) == .text("world"))
    view.setSelectedRange(NSRange(location: 3, length: 0))
    #expect(SelectionReader.ownSelection(in: view) == .empty)
    // 不是文本视图（列表、按钮、能选的说明文字）：交给 ⌘C
    #expect(SelectionReader.ownSelection(in: NSButton()) == .unknown)
    #expect(SelectionReader.ownSelection(in: nil) == .unknown)
  }

  /// 设置里的输入框和密码框（真的 SwiftUI 控件，屏外、不当 key）：输入框的字读得到，密码框的字段编辑器里是明文，绝不给出来
  @MainActor @Test func ownPasswordFieldIsNeverRead() throws {
    func outcome(_ field: some View) throws -> (SelectionReader.Outcome, String) {
      let window = NSWindow(
        contentRect: NSRect(x: -20000, y: -20000, width: 200, height: 60), styleMask: [.titled],
        backing: .buffered, defer: false)
      window.isReleasedWhenClosed = false
      defer { window.close() }
      let host = NSHostingView(rootView: field.frame(width: 160))
      window.contentView = host
      host.layoutSubtreeIfNeeded()
      func find(_ view: NSView) -> NSTextField? {
        (view as? NSTextField) ?? view.subviews.lazy.firstNonNil(find)
      }
      let input = try #require(find(host))
      #expect(window.makeFirstResponder(input))
      let editor = try #require(window.firstResponder as? NSTextView)
      editor.selectAll(nil)
      return (SelectionReader.ownSelection(in: editor), editor.string)
    }
    let (plain, _) = try outcome(TextField("", text: .constant("visible")))
    #expect(plain == .text("visible"))
    let (secret, _) = try outcome(SecureField("", text: .constant("not-a-real-secret")))
    #expect(secret == .empty)
  }
}

/// 对标排查（2026-12-25）：流里的行、错误说明、只有 </think> 的输出、原文自带的引号
struct TranslateReplyTests {
  @Test func linesSplitOnNewlineOnly() {
    var lines = HTTP.Lines()
    var out = Array("data: a\u{2028}b\u{85}c\r\n\ndata: d".utf8).compactMap { lines.append($0) }
    out.append(lines.rest())
    #expect(out == ["data: a\u{2028}b\u{85}c", "", "data: d"])
  }

  @Test func errorBodiesAreReadable() throws {
    func said(_ json: String, failed: Bool = true) -> String? {
      HTTP.message(
        in: try? JSONSerialization.jsonObject(with: Data(json.utf8)), failed: failed)
    }
    #expect(said(#"{"message":"Quota exceeded"}"#) == "Quota exceeded")
    #expect(said(#"{"code":20012,"message":"no model","data":null}"#) == "no model")
    #expect(said(#"[{"error":{"code":400,"message":"bad key"}}]"#, failed: false) == "bad key")
    #expect(said(#"{"detail":"nope"}"#) == "nope")
    #expect(said(#"{"detail":[{"loc":["body"],"msg":"field required"}]}"#) == "field required")
    // 成了的只认 error：正常内容里也会有 message
    #expect(said(#"{"message":"ok"}"#, failed: false) == nil)
  }

  /// 整条流一行 data: 都没有：错误照它说的报，整个回来的译文照用，网页说地址不对
  @Test func wholeRepliesInsteadOfStream() throws {
    #expect(throws: TranslateError.self) { try HTTP.whole(#"{"code":1,"message":"no"}"#) }
    #expect {
      try HTTP.whole("<!DOCTYPE html><html></html>")
    } throws: {
      ($0 as? TranslateError)?.kind == .config
    }
    let reply = #"{"choices":[{"message":{"content":"你好"},"finish_reason":"stop"}]}"#
    let payload = try #require(try HTTP.whole(reply))
    let object = try #require(
      try JSONSerialization.jsonObject(with: Data(payload.utf8)) as? [String: Any])
    #expect(AIService.openAIDelta(object) == StreamDelta(text: "你好", isWhole: true))
    // 逐段给的不是整篇；最后一帧带着空的 message 也不拿它换掉前面的
    #expect(!AIService.openAIDelta(["choices": [["message": ["content": ""]]]]).isWhole)
    #expect(try HTTP.whole(": keep-alive\n") == nil)
  }

  @Test func volcengineSignatureErrorIsConfig() {
    let error = Volcengine.failure([
      "ResponseMetadata": ["Error": ["Code": "SignatureDoesNotMatch", "Message": "bad"]]
    ])
    #expect(error?.kind == .config)
    #expect(Volcengine.failure(["TranslationList": []]) == nil)
  }

  @Test func closingThinkTagAlone() {
    var text = StreamingText(source: "Hello")
    text.append("先想一想，Hello 是")
    #expect(text.visible == "先想一想，Hello 是")
    text.append("问候</think>\n你好")
    #expect(text.visible == "你好" && text.final == "你好")
    // 原文里本来就有
    var quoted = StreamingText(source: "The </think> tag")
    quoted.append("</think> 这个标签")
    #expect(quoted.final == "</think> 这个标签")
  }

  @Test func quotesFromSourceAreKept() {
    var text = StreamingText(source: "<原文>\"Hello, world.\"</原文>")
    text.append("“你好，世界。”")
    #expect(text.final == "“你好，世界。”")
    var plain = StreamingText(source: "Hello, world.")
    plain.append("“你好，世界。”")
    #expect(plain.final == "你好，世界。")
  }
}

/// 快捷键叫出翻译浮窗慢了记的那句（issue #81）：超过 150 ms 才记，按下到回调 / 取词 / 回调到露出分开写
struct TranslateLatencyNoteTests {
  @Test func fastPressesAreNotLogged() {
    let press = HotKeyCenter.Press(pressed: 100, fired: 100.01)
    #expect(AppDelegate.latencyNote(press, shown: 100.149) == nil)
  }

  @Test func slowPressesAreSplit() {
    let press = HotKeyCenter.Press(pressed: 100, fired: 100.2)
    #expect(
      AppDelegate.latencyNote(press, shown: 100.25)
        == "共 250 ms：按下到回调 200 ms，回调到露出 50 ms")
    #expect(
      AppDelegate.latencyNote(press, reading: 0.53, shown: 100.8)
        == "共 800 ms：按下到回调 200 ms，其中取词 530 ms，回调到露出 600 ms")
  }

  /// Carbon 事件的时刻和 ProcessInfo.systemUptime 是同一个钟（开机以来的秒数），两边才能相减
  @Test func carbonEventTimeSharesUptimeClock() {
    #expect(abs(GetCurrentEventTime() - ProcessInfo.processInfo.systemUptime) < 0.05)
  }
}

// MARK: 假的模型网关

/// 拦下发往 `*.kitty-gateway.test`的请求（URLSession.shared 认登记过的 URLProtocol），记下请求体，按排好的回复
/// （状态码 + 正文）一个个回；没排回复的主机连不上
nonisolated final class FakeGateway: URLProtocol {
  private static let hosts = Mutex<[String: (replies: [(Int, String)], bodies: [Data])]>([:])

  /// 几条用例同时在用，登记一次、不注销（先跑完的注销了，别的就发去真网络了；它只认 .kitty-gateway.test）
  private static let isRegistered = URLProtocol.registerClass(FakeGateway.self)

  static func serve(_ host: String, _ replies: [(Int, String)]?) {
    precondition(isRegistered)
    hosts.withLock { $0[host] = replies.map { ($0, []) } }
  }
  static func bodies(_ host: String) -> [Data] { hosts.withLock { $0[host]?.bodies ?? [] } }

  override class func canInit(with request: URLRequest) -> Bool {
    request.url?.host()?.hasSuffix(".kitty-gateway.test") == true
  }
  override class func canonicalRequest(for request: URLRequest) -> URLRequest { request }
  override func stopLoading() {}

  override func startLoading() {
    let host = request.url?.host() ?? ""
    let body = request.httpBody ?? request.httpBodyStream.map(Self.read) ?? Data()
    let reply = Self.hosts.withLock { hosts -> (Int, String)? in
      guard var entry = hosts[host], !entry.replies.isEmpty else { return nil }
      entry.bodies.append(body)
      let reply = entry.replies.removeFirst()
      hosts[host] = entry
      return reply
    }
    guard let url = request.url, let (status, text) = reply else {
      client?.urlProtocol(self, didFailWithError: URLError(.cannotConnectToHost))
      return
    }
    let type = status == 200 ? "text/event-stream" : "application/json"
    let response = HTTPURLResponse(
      url: url, statusCode: status, httpVersion: "HTTP/1.1", headerFields: ["Content-Type": type])!
    client?.urlProtocol(self, didReceive: response, cacheStoragePolicy: .notAllowed)
    client?.urlProtocol(self, didLoad: Data(text.utf8))
    client?.urlProtocolDidFinishLoading(self)
  }

  /// 走 URLProtocol 时请求体常常换成了流
  private static func read(_ stream: InputStream) -> Data {
    stream.open()
    defer { stream.close() }
    var data = Data()
    var buffer = [UInt8](repeating: 0, count: 4096)
    while case let count = stream.read(&buffer, maxLength: buffer.count), count > 0 {
      data.append(buffer, count: count)
    }
    return data
  }
}
