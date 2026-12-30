// 不用自己填 key 的服务（2026-11-05 拍板 S1 S2 的两个，2026-11-27 加了哔哩哔哩 Index）：
// - 系统翻译（AppleTranslation）：Translation 框架，离线、文字不出这台电脑。只有 macOS 26 起才能在视图外面建会话
//   （init(installedSource:target:)，只用已经下载的语言），15 上设置「+」里灰着写要 26（2026-12-13）、列表里有
//   （从别的 Mac 同步过来）时卡片说要 26。源语言「自动」时用检测出来的语言；语言没下载 → 配置类错误，告诉用户去系统设置下载。
// - 有道词典（YoudaoDict）：有道词典网页版的查词接口（一个普通的 GET、不签名、不冒充别的客户端），只查单词和短语：
//   英文词出美 / 英音标、各词性的释义、变形、一个双语例句，中文词出拼音和英文释义，写成和大模型单词卡同一个样子
//   （第一行读音，卡片上就有读音的小喇叭）。非官方接口：哪天改了格式就是「有道词典里没有这个词」，再来修。
//   不是单词的原文不开它的卡片（TranslateCoordinator.start），也不当主结果、不进静默替换（Kind.isDictionary）。
// - 哔哩哔哩 Index（BiliIndex，2026-11-27 用户要的）：B 站 Index 团队公开的免费大模型翻译接口（OpenAI 兼容、SSE 流式，
//   官方 README「免费公网 API」一节和官网 2026-10-04 的公告；key 是公开的固定值，不是密钥）。照智谱的写法：中文提示词、
//   原文包在 <原文> 标签里（Zhipu.messages——实测官方 README 那种「请将以下文本翻译为…」一句话的写法，原文是问句、指令时
//   它会去回答），单词模式、讲解、附加要求也走同一份；关思考按官方脚本传 chat_template_kwargs.enable_thinking = false。

import AppKit
import Translation

nonisolated enum AppleTranslation {
  /// 这台 Mac 能不能用（macOS 26 起）
  static var isAvailable: Bool {
    if #available(macOS 26, *) { true } else { false }
  }

  /// 系统的翻译服务刚起来的约 0.3 秒里，下载好的语言也报「没下载」（同类 App 在 26.3 上实测，2026-12-30）：答「没下载」（nil）的
  /// 隔 0.3 秒再问，连着 6 次都这么说才信。真没下载时那句提示晚 1.5 秒出来
  static func settled<Answer>(
    interval: Duration = .milliseconds(300), _ ask: () async throws -> Answer?
  ) async throws -> Answer? {
    for _ in 0..<5 {
      if let answer = try await ask() { return answer }
      try await Task.sleep(for: interval)
    }
    return try await ask()
  }

  /// 系统设置的「语言与地区」：「翻译语言」没有直达的锚点，按钮在那一页的页底
  @MainActor static func openLanguageSettings() {
    NSWorkspace.shared.open(
      URL(string: "x-apple.systempreferences:com.apple.Localization-Settings.extension")!)
  }

  static func stream(_ request: TranslateRequest, service: TranslateService)
    -> AsyncThrowingStream<String, Error>
  {
    Signing.oneShot {
      guard #available(macOS 26, *) else {
        throw TranslateError.config(String(localized: "系统翻译要 macOS 26 或更新"))
      }
      guard let from = request.from ?? Lang.detect(request.text) else {
        throw TranslateError(message: String(localized: "认不出原文是什么语言，在浮窗顶上选一下源语言"))
      }
      let source = Locale.Language(identifier: from.rawValue)
      let target = Locale.Language(identifier: request.to.rawValue)
      let translated: String? = try await settled {
        switch await LanguageAvailability().status(from: source, to: target) {
        case .installed: break
        case .supported: return nil
        case .unsupported:
          throw TranslateError(
            message: String(localized: "系统翻译不支持\(from.title)译\(request.to.title)"))
        @unknown default: break
        }
        let session = TranslationSession(installedSource: source, target: target)
        do {
          return try await session.translate(request.text).targetText
        } catch is CancellationError {
          throw CancellationError()
        } catch  where TranslationError.notInstalled ~= error {
          return nil
        } catch {
          throw TranslateError(message: String(localized: "系统翻译出错：\(error.localizedDescription)"))
        }
      }
      guard let translated else {
        throw TranslateError.config(
          String(
            localized:
              "系统翻译还没下载\(from.title)和\(request.to.title)：到 系统设置 › 通用 › 语言与地区 › 翻译语言 里下载"
          ))
      }
      return translated
    }
  }
}

/// 设置里系统翻译那一行说没说「没下载翻译语言」（2026-12-30）：问系统是异步的，这里记着上一次的答案，设置打开、回到前台时再问
@Observable final class AppleLanguages {
  static let shared = AppleLanguages()
  /// 第一、第二语言之间翻不了：至少有一种没下载
  private(set) var isMissing = false

  func refresh() async {
    guard AppleTranslation.isAvailable else { return }
    let pair = Lang.preferredPair
    let source = Locale.Language(identifier: pair.second.rawValue)
    let target = Locale.Language(identifier: pair.first.rawValue)
    do {
      isMissing =
        try await AppleTranslation.settled {
          await LanguageAvailability().status(from: source, to: target) == .supported ? nil : true
        } == nil
    } catch {}  // 任务取消了（设置关了、换了语言）：不知道就不改
  }
}

nonisolated enum YoudaoDict {
  static func stream(_ request: TranslateRequest, service: TranslateService)
    -> AsyncThrowingStream<String, Error>
  {
    Signing.oneShot {
      let query = request.text.trimmingCharacters(in: .whitespacesAndNewlines)
      var components = URLComponents(string: "https://dict.youdao.com/jsonapi")!
      // 只要英汉、汉英和双语例句三节（整份 130 KB，这样 5 KB）
      components.queryItems = [
        URLQueryItem(name: "q", value: query),
        URLQueryItem(
          name: "dicts", value: #"{"count":99,"dicts":[["ec","ce","blng_sents_part"]]}"#),
      ]
      var urlRequest = URLRequest(url: components.url!)
      urlRequest.timeoutInterval = 30
      let (data, response) = try await HTTP.perform { [urlRequest] in
        try await HTTP.session(for: urlRequest.url!).data(for: urlRequest)
      }
      let object = try? JSONSerialization.jsonObject(with: data) as? [String: Any]
      try HTTP.check(response, object ?? [:])
      guard let object, let entry = entry(object) else {
        throw TranslateError(message: String(localized: "有道词典里没有这个词"), kind: .notFound)
      }
      return entry
    }
  }

  /// 把接口返回的词条写成单词卡的样子（纯函数，配单测）：
  /// 英汉 = 「美 /…/  英 /…/」+ 每个词性一行 + 变形 + 「例：英文 中文」；汉英 = 拼音 + 「n. name；…」。都没有时 nil。
  /// 「美」「英」「变形：」「例：」是格式里的标记（朗读按它们认读音行、例句，这段字还存进翻译历史），不跟界面语言变；
  /// 只在显示的地方换成当前语言的字（DictionaryCardView.label、单词卡的读音行）
  static func entry(_ object: [String: Any]) -> String? {
    var lines: [String] = []
    if let word = ((object["ec"] as? [String: Any])?["word"] as? [[String: Any]])?.first {
      let phonetics = [("美", word["usphone"]), ("英", word["ukphone"])].compactMap { label, value in
        (value as? String).flatMap { $0.isEmpty ? nil : "\(label) /\($0)/" }
      }
      if !phonetics.isEmpty { lines.append(phonetics.joined(separator: "  ")) }
      for tr in word["trs"] as? [[String: Any]] ?? [] {
        if let line = (firstLine(tr)?["i"] as? [Any])?.compactMap({ $0 as? String }).first,
          !line.isEmpty
        {
          lines.append(line)
        }
      }
      let forms = (word["wfs"] as? [[String: Any]] ?? []).compactMap { item -> String? in
        guard let wf = item["wf"] as? [String: Any], let name = wf["name"] as? String,
          let value = wf["value"] as? String
        else { return nil }
        return "\(name) \(value)"
      }
      if lines.count > (phonetics.isEmpty ? 0 : 1), !forms.isEmpty {
        lines.append("变形：" + forms.joined(separator: "；"))
      }
    } else if let word = ((object["ce"] as? [String: Any])?["word"] as? [[String: Any]])?.first {
      if let phone = word["phone"] as? String, !phone.isEmpty { lines.append(phone) }
      for tr in word["trs"] as? [[String: Any]] ?? [] {
        guard let line = firstLine(tr) else { continue }
        // i 是字符串和 {"#text": "name"} 混着的数组
        let text = (line["i"] as? [Any] ?? []).map { item in
          (item as? String) ?? ((item as? [String: Any])?["#text"] as? String) ?? ""
        }.joined().trimmingCharacters(in: .whitespaces)
        guard !text.isEmpty else { continue }
        let pos = (line["pos"] as? String).map { $0 + " " } ?? ""
        lines.append(pos + text)
      }
    }
    // 只有读音、没有释义的不算查到
    guard lines.contains(where: { !$0.hasPrefix("美 /") && !$0.hasPrefix("英 /") }) else {
      return nil
    }
    if let pair =
      ((object["blng_sents_part"] as? [String: Any])?["sentence-pair"] as? [[String: Any]])?
      .first, let sentence = pair["sentence"] as? String,
      let translation = pair["sentence-translation"] as? String
    {
      lines.append("例：\(sentence) \(translation)")
    }
    return lines.joined(separator: "\n")
  }

  /// trs 里一条的 tr[0].l
  private static func firstLine(_ tr: [String: Any]) -> [String: Any]? {
    ((tr["tr"] as? [[String: Any]])?.first)?["l"] as? [String: Any]
  }
}

nonisolated enum BiliIndex {
  static let endpoint = URL(string: "https://index-translate.bilibili.com/v1/chat/completions")!
  /// 公开的固定 key（官方说明是公开免费的接口，用户 2026-11-27 给的；实测服务端不校验它）：照常写在请求头里，
  /// 不进钥匙串、不算密钥（设置里没有密钥那一节，导出也不带它）
  static let publicKey = "bili"
  /// /v1/models 写这三种规模最多输出 4096 个 token（传多了 400「请求参数或格式有误」，实测）；长文照 LongText 切段
  static let maxTokens = 4096

  static func stream(_ request: TranslateRequest, service: TranslateService)
    -> AsyncThrowingStream<String, Error>
  {
    let body = body(request, service: service)
    // 只有一档：开着思考时正文前面会多出一段只有闭标签的 </think>（实测），StreamingText 去不掉；
    // 哪天不认这个参数报 400 就照常报错，不退到不关思考那一档出脏字
    return AIService.chatStream(
      url: endpoint, headers: ["Authorization": "Bearer \(publicKey)"], body: body,
      tiers: [["chat_template_kwargs": ["enable_thinking": false]]],
      model: body["model"] as? String ?? "", delta: AIService.openAIDelta)
  }

  /// 请求体（不含关思考那一档，纯函数配单测）。temperature 0：官方脚本和它给浏览器插件的本地代理都是这么请求的（贪心解码）
  static func body(_ request: TranslateRequest, service: TranslateService) -> [String: Any] {
    [
      "model": service.builtinModel ?? TranslateService.indexModels[0], "max_tokens": maxTokens,
      "stream": true, "temperature": 0,
      "messages": Zhipu.messages(
        request, explain: service.explains(request), extra: service.extraPrompt(for: request)),
    ]
  }
}
