// 翻译服务的网络请求：JSON POST、SSE 流式读取、面向用户的错误信息（跟界面语言；服务商返回的原文不动）。
// 红线：错误信息和日志里不出现请求 URL、请求头和密钥。

import Foundation

nonisolated struct TranslateError: LocalizedError, Sendable, Equatable {
  /// 错误卡按它分（体检 C5，mac-whisker §3 语义色）：配置 / 密钥问题橙色、只给「打开设置」（直达这个服务的详情页）；
  /// 网络 / 服务错误红色、给「重试」（自建 AI 服务另给「打开设置」：地址可能填错）
  enum Kind: Sendable {
    /// 缺密钥、密钥不对、地址或模型没填 / 不存在（401 / 403 / 404、百度 52003 等）：重试没用，要去改设置
    case config
    /// 连不上、超时、断网（URLError）
    case network
    /// 服务端出错、太频繁、额度用完、空结果、截断、中断
    case service
    /// 词典里没有这个词：不是出错，一行灰字、不给「重试」（2026-12-30）
    case notFound
  }

  let message: String
  /// HTTP 状态码（400 / 422 时调用方会降级重试）
  var status: Int?
  var kind = Kind.service
  /// 服务端说明的原文（不截断、不带我们的前缀）：大模型请求看它决定要不要换一种参数重发（`AIService.retry`）
  var serverMessage: String?

  var errorDescription: String? { message }

  static let emptyResult = TranslateError(
    message: String(localized: "服务没有返回译文（输出额度可能被思考过程占满，可换非推理模型）"))
  /// 流正常结束但服务说输出到上限了（OpenAI 兼容 / 智谱 finish_reason = length，Anthropic stop_reason = max_tokens）：
  /// 已出来的半截照常显示，但不算完成（不写历史、不自动复制、不给替换原文；体检 B19）
  static let truncated = TranslateError(message: String(localized: "只翻了前一部分：超出这个服务单次输出上限"))
  /// 流正常结束但服务说是中途停下的（内容审核拦了、推理出错、资源不足）：和截断一样，半截照常显示、不算完成
  /// （2026-12-25，对标排查 translate-A1：原来只认截断，这些都当翻完了，「替换原文」把半截写回去）
  static let stopped = TranslateError(
    message: String(localized: "服务中途停下了，后面的没出来（内容审核或服务出错）"))
  /// 同上，一个字都没出
  static let refused = TranslateError(message: String(localized: "服务没有给译文（内容审核或服务出错）"))
  /// 这一段被服务拦下了（stopped / refused）：和断网、密钥不对不同，别的段照样翻得了
  var isRefusal: Bool { self == .stopped || self == .refused }
  /// 浮窗收起、换了新会话时没出完的卡片（点重试、或再按输入翻译热键重新打开时自动重跑）
  static let interrupted = TranslateError(message: String(localized: "已中断，点重试重新翻译"))
  /// 这台 Mac 断网了（不是哪一家连不上）：换一家也没用，错误卡不给「换一个免费服务」（产品体检 D2）
  static let offline = TranslateError(message: String(localized: "网络不可用"), kind: .network)

  /// 配置类错误（缺密钥、地址或模型没填）
  static func config(_ message: String) -> TranslateError {
    TranslateError(message: message, kind: .config)
  }
}

nonisolated enum HTTP {
  /// 本机 / 局域网上的大模型可能很慢，给更长的空闲超时
  static func session(for url: URL) -> URLSession {
    isLocalNetwork(url) ? localSession : URLSession.shared
  }

  private static let localSession: URLSession = {
    let configuration = URLSessionConfiguration.default
    configuration.timeoutIntervalForRequest = 180
    return URLSession(configuration: configuration)
  }()

  /// extra：用户写的附加请求参数，并进 json 最外层
  static func request(
    _ url: URL, headers: [String: String], json: [String: Any], extra: ExtraBody? = nil
  ) -> URLRequest {
    var request = URLRequest(url: url)
    request.httpMethod = "POST"
    request.timeoutInterval = isLocalNetwork(url) ? 180 : 30
    request.setValue("application/json", forHTTPHeaderField: "Content-Type")
    for (name, value) in headers { request.setValue(value, forHTTPHeaderField: name) }
    request.httpBody =
      extra?.merged(into: json) ?? (try? JSONSerialization.data(withJSONObject: json))
    return request
  }

  /// 一次性请求，返回解析好的 JSON。failure：这家自己的错误写法，先于状态码认
  static func send(
    _ request: URLRequest, failure: ([String: Any]) -> TranslateError? = { _ in nil }
  ) async throws -> [String: Any] {
    let (data, response) = try await perform {
      try await session(for: request.url!).data(for: request)
    }
    let json = try? JSONSerialization.jsonObject(with: data)
    let object = json as? [String: Any] ?? [:]
    if let error = failure(object) { throw error }
    try check(response, json)
    return object
  }

  /// 按字节切行：只认 \n（行尾的 \r 去掉）。`AsyncBytes.lines` 把 U+2028、U+2029、U+0085 也当换行，译文里带着它们时
  /// 那一条 JSON 会被切成两半、解不开就丢了一截（对标排查 translate-B7）
  struct Lines {
    private var line: [UInt8] = []

    /// 凑齐一行时给出来
    mutating func append(_ byte: UInt8) -> String? {
      guard byte == UInt8(ascii: "\n") else {
        line.append(byte)
        return nil
      }
      return rest()
    }

    /// 最后没有换行的那半行
    mutating func rest() -> String {
      defer { line.removeAll(keepingCapacity: true) }
      if line.last == UInt8(ascii: "\r") { line.removeLast() }
      return String(decoding: line, as: UTF8.self)
    }
  }

  /// 整条流一行 `data:` 都没有时回来的是什么（对标排查 translate-A4）：错误就照它说的报；网关不理 stream、整个回了一份 JSON
  /// 就把它当一段交出去；网页说地址不对。不看响应的类型：有的网关类型写成 JSON、正文照样是 `data:` 流
  static func whole(_ body: String) throws -> String? {
    let text = body.trimmingCharacters(in: .whitespacesAndNewlines)
    if text.hasPrefix("<") {
      throw TranslateError.config(String(localized: "这个地址回的是网页，不是翻译结果：检查服务地址"))
    }
    guard let json = try? JSONSerialization.jsonObject(with: Data(text.utf8)) else { return nil }
    if let said = message(in: json, failed: (json as? [String: Any])?["choices"] == nil) {
      throw TranslateError(message: said, serverMessage: said)
    }
    return text
  }

  /// SSE：逐行给出 `data:` 之后的内容（遇到 [DONE] 结束）
  static func events(_ request: URLRequest) async throws -> AsyncThrowingStream<String, Error> {
    let (bytes, response) = try await perform {
      try await session(for: request.url!).bytes(for: request)
    }
    if let http = response as? HTTPURLResponse, !(200..<300).contains(http.statusCode) {
      var body = Data()
      for try await byte in bytes.prefix(maxWhole) { body.append(byte) }
      try check(response, try? JSONSerialization.jsonObject(with: body))
    }
    return AsyncThrowingStream { continuation in
      let task = Task {
        do {
          var lines = Lines()
          var other = ""  // 还没见过 data: 时攒着的别的行
          var isStream = false
          /// 返回 false：到 [DONE] 了
          func take(_ line: String) -> Bool {
            guard line.hasPrefix("data:") else {
              if !isStream, other.utf8.count < maxWhole { other += line + "\n" }
              return true
            }
            isStream = true
            let payload = line.dropFirst(5).trimmingCharacters(in: .whitespaces)
            if payload == "[DONE]" { return false }
            continuation.yield(payload)
            return true
          }
          var ended = false
          for try await byte in bytes {
            guard let line = lines.append(byte) else { continue }
            if !take(line) {
              ended = true
              break
            }
          }
          if !ended { _ = take(lines.rest()) }
          if !isStream, let payload = try whole(other) { continuation.yield(payload) }
          continuation.finish()
        } catch {
          continuation.finish(throwing: userFacing(error))
        }
      }
      continuation.onTermination = { _ in task.cancel() }
    }
  }

  /// 不是流的回应最多看这么多
  private static let maxWhole = 1 << 20

  /// 2xx 也可能在 JSON 里带 error 字段
  static func check(_ response: URLResponse, _ json: Any?) throws {
    let status = (response as? HTTPURLResponse)?.statusCode ?? 0
    let succeeded = (200..<300).contains(status)
    let serverMessage = message(in: json, failed: !succeeded)
    guard succeeded, serverMessage == nil else {
      throw TranslateError(
        message: describe(status: status, serverMessage: serverMessage), status: status,
        kind: [401, 403, 404].contains(status) ? .config : .service, serverMessage: serverMessage)
    }
  }

  /// 错误 JSON 里的说明：error.message → 字符串 error → 顶层 message；最外层是数组的（Gemini 的兼容接口）看第一个。
  /// failed：已经知道这一次没成（状态码不对、流里一行都没有），另认没有 error 的几种写法：DeepL、硅基流动的顶层 message，
  /// FastAPI 的 detail（一句话，或者一串 {msg}）。成了的只认 error，免得把正常内容里的 message 当错误
  static func message(in json: Any?, failed: Bool = false) -> String? {
    if let list = json as? [Any] { return message(in: list.first, failed: failed) }
    guard let object = json as? [String: Any] else { return nil }
    if let error = object["error"] as? [String: Any], let message = error["message"] as? String {
      return message
    }
    if let error = object["error"] as? String, !error.isEmpty { return error }
    if object["error"] != nil, let message = object["message"] as? String { return message }
    guard failed else { return nil }
    for key in ["message", "detail", "msg"] {
      if let said = object[key] as? String, !said.isEmpty { return said }
    }
    let details = (object["detail"] as? [[String: Any]] ?? []).compactMap { $0["msg"] as? String }
    return details.isEmpty ? nil : details.joined(separator: "; ")
  }

  private static func describe(status: Int, serverMessage: String?) -> String {
    let base =
      switch status {
      case 401, 403: String(localized: "密钥无效或没有权限")
      case 404: String(localized: "服务地址或模型不存在")
      case 429: String(localized: "请求太频繁或额度已用完")
      case 456: String(localized: "额度已用完")  // DeepL
      // 状态码不是数量：插成字符串，免得加千分位
      case 500...: String(localized: "服务暂时不可用（\(String(status))）")
      default: String(localized: "请求失败（\(String(status))）")
      }
    guard let serverMessage, !serverMessage.isEmpty else { return base }
    // 服务商的说明原样接在后面（不翻）
    return String(localized: "\(base)：\(String(serverMessage.prefix(160)))")
  }

  /// 发请求一律包这一层：连不上、超时、断网报成统一的网络错误（`.network`），不让原始 URLError 被包成服务类错误
  static func perform<T>(_ body: () async throws -> T) async throws -> T {
    do { return try await body() } catch { throw userFacing(error) }
  }

  static func userFacing(_ error: Error) -> Error {
    guard let urlError = error as? URLError else { return error }
    if urlError.code == .cancelled { return CancellationError() }
    let message =
      switch urlError.code {
      case .timedOut: String(localized: "请求超时，请检查网络或服务地址")
      case .notConnectedToInternet, .networkConnectionLost: TranslateError.offline.message
      case .cannotFindHost, .cannotConnectToHost, .dnsLookupFailed: String(localized: "连不上服务地址")
      case .secureConnectionFailed, .serverCertificateUntrusted:
        String(localized: "HTTPS 连接失败（证书问题）")
      default: String(localized: "网络错误（\(String(urlError.code.rawValue))）")
      }
    return TranslateError(message: message, kind: .network)
  }

  /// 本机或局域网地址：回环、私网 / 链路本地 IP、localhost、*.local、不带点的主机名
  static func isLocalNetwork(_ url: URL) -> Bool {
    guard let host = url.host()?.lowercased() else { return false }
    if host == "localhost" || host.hasSuffix(".local") || !host.contains(".") && !host.contains(":")
    {
      return true
    }
    if host == "::1" || host.hasPrefix("fe80:") || host.hasPrefix("fc") || host.hasPrefix("fd") {
      return host.contains(":")
    }
    let parts = host.split(separator: ".").compactMap { Int($0) }
    guard parts.count == 4 else { return false }
    switch (parts[0], parts[1]) {
    case (127, _), (10, _), (192, 168), (169, 254): return true
    case (172, 16...31): return true
    default: return false
    }
  }
}
