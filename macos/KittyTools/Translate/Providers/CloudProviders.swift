// 需要请求签名的云厂商翻译：火山引擎（HMAC-SHA256，类 SigV4）、腾讯云（TC3-HMAC-SHA256）、阿里云（ACS3-HMAC-SHA256，
// 2026-12-18）。签名是纯函数、时间由参数传入，单测用官方示例或独立实现算出的结果校验。

import Foundation

nonisolated enum Volcengine {
  static let host = "open.volcengineapi.com"
  static let query = "Action=TranslateText&Version=2020-06-01"

  static func stream(_ request: TranslateRequest, service: TranslateService)
    -> AsyncThrowingStream<String, Error>
  {
    guard let accessKey = service.secret("accessKey"), let secretKey = service.secret("secretKey")
    else { return Signing.missing("请先在设置里填写火山引擎的 Access Key 和 Secret Key") }
    return Signing.oneShot {
      var json: [String: Any] = ["TargetLanguage": code(request.to), "TextList": [request.text]]
      if let from = request.from { json["SourceLanguage"] = code(from) }
      let body = try JSONSerialization.data(withJSONObject: json)
      var urlRequest = URLRequest(url: URL(string: "https://\(host)/?\(query)")!)
      urlRequest.httpMethod = "POST"
      urlRequest.timeoutInterval = 30
      urlRequest.httpBody = body
      for (name, value) in headers(
        accessKey: accessKey, secretKey: secretKey, body: body, date: .now)
      {
        urlRequest.setValue(value, forHTTPHeaderField: name)
      }
      let object = try await HTTP.send(urlRequest, failure: failure)
      let list = object["TranslationList"] as? [[String: Any]]
      return list?.first?["Translation"] as? String ?? ""
    }
  }

  /// 火山把错误写在 ResponseMetadata.Error 里，签名不对这类回的是 400：先认它、再看状态码（对标排查 translate-A4）
  static func failure(_ object: [String: Any]) -> TranslateError? {
    guard let error = (object["ResponseMetadata"] as? [String: Any])?["Error"] as? [String: Any],
      let message = error["Message"] as? String
    else { return nil }
    // 签名、Access Key 类是配置错误（橙色、去设置）
    let code = error["Code"] as? String ?? ""
    let isKey = ["Signature", "AccessKey", "Auth"].contains { code.contains($0) }
    return TranslateError(
      message: String(localized: "火山翻译错误：\(String(message.prefix(160)))"),
      kind: isKey ? .config : .service)
  }

  /// 签名：规范请求（4 个头）→ 待签字符串 → 用 Secret Key 逐级派生（日期 → 区域 → 服务 → request）
  static func headers(accessKey: String, secretKey: String, body: Data, date: Date) -> [String:
    String]
  {
    let region = "cn-north-1"
    let service = "translate"
    let xDate = date.formatted(
      Date.VerbatimFormatStyle(
        format:
          "\(year: .padded(4))\(month: .twoDigits)\(day: .twoDigits)T\(hour: .twoDigits(clock: .twentyFourHour, hourCycle: .zeroBased))\(minute: .twoDigits)\(second: .twoDigits)Z",
        timeZone: .gmt, calendar: Calendar(identifier: .gregorian)))
    let shortDate = String(xDate.prefix(8))
    let bodyHash = Signing.sha256(body)
    let signedHeaders = "content-type;host;x-content-sha256;x-date"
    let canonicalRequest = [
      "POST", "/", query,
      "content-type:application/json\nhost:\(host)\nx-content-sha256:\(bodyHash)\nx-date:\(xDate)\n",
      signedHeaders, bodyHash,
    ].joined(separator: "\n")
    let scope = "\(shortDate)/\(region)/\(service)/request"
    let stringToSign = [
      "HMAC-SHA256", xDate, scope, Signing.sha256(Data(canonicalRequest.utf8)),
    ].joined(separator: "\n")
    var key = Data(secretKey.utf8)
    for part in [shortDate, region, service, "request"] { key = Signing.hmac(key, part) }
    let signature = Signing.hex(Signing.hmac(key, stringToSign))
    return [
      "Authorization":
        "HMAC-SHA256 Credential=\(accessKey)/\(scope), SignedHeaders=\(signedHeaders), Signature=\(signature)",
      "Content-Type": "application/json", "Host": host, "X-Content-Sha256": bodyHash,
      "X-Date": xDate,
    ]
  }

  static func code(_ lang: Lang) -> String {
    switch lang {
    case .zhHans: "zh"
    case .zhHant: "zh-Hant"
    case .nb: "no"
    default: lang.rawValue
    }
  }
}

nonisolated enum Tencent {
  static let host = "tmt.tencentcloudapi.com"

  static func stream(_ request: TranslateRequest, service: TranslateService)
    -> AsyncThrowingStream<String, Error>
  {
    guard let secretID = service.secret("secretId"), let secretKey = service.secret("secretKey")
    else {
      return Signing.missing("请先在设置里填写腾讯云的 SecretId 和 SecretKey")
    }
    return Signing.oneShot {
      let json: [String: Any] = [
        "SourceText": request.text, "Source": request.from.map(code) ?? "auto",
        "Target": code(request.to), "ProjectId": 0,
      ]
      let body = try JSONSerialization.data(withJSONObject: json)
      var urlRequest = URLRequest(url: URL(string: "https://\(host)")!)
      urlRequest.httpMethod = "POST"
      urlRequest.timeoutInterval = 30
      urlRequest.httpBody = body
      let timestamp = Int(Date.now.timeIntervalSince1970)
      for (name, value) in headers(
        secretID: secretID, secretKey: secretKey, body: body, timestamp: timestamp)
      {
        urlRequest.setValue(value, forHTTPHeaderField: name)
      }
      let object = try await HTTP.send(urlRequest)
      let response = object["Response"] as? [String: Any] ?? [:]
      if let error = response["Error"] as? [String: Any] {
        // AuthFailure.* 是 SecretId / SecretKey 的问题：配置错误。服务商的说明原样接在后面（不翻）
        let detail = String((error["Message"] as? String ?? String(localized: "未知")).prefix(160))
        throw TranslateError(
          message: String(localized: "腾讯翻译错误：\(detail)"),
          kind: (error["Code"] as? String ?? "").hasPrefix("AuthFailure") ? .config : .service)
      }
      return response["TargetText"] as? String ?? ""
    }
  }

  /// TC3-HMAC-SHA256：签名头 content-type;host；密钥派生 "TC3"+SecretKey → 日期(UTC) → tmt → tc3_request
  static func headers(secretID: String, secretKey: String, body: Data, timestamp: Int) -> [String:
    String]
  {
    let contentType = "application/json; charset=utf-8"
    let date = Date(timeIntervalSince1970: TimeInterval(timestamp)).formatted(
      Date.VerbatimFormatStyle(
        format: "\(year: .padded(4))-\(month: .twoDigits)-\(day: .twoDigits)", timeZone: .gmt,
        calendar: Calendar(identifier: .gregorian)))
    let canonicalRequest = [
      "POST", "/", "", "content-type:\(contentType)\nhost:\(host)\n", "content-type;host",
      Signing.sha256(body),
    ].joined(separator: "\n")
    let scope = "\(date)/tmt/tc3_request"
    let stringToSign = [
      "TC3-HMAC-SHA256", String(timestamp), scope, Signing.sha256(Data(canonicalRequest.utf8)),
    ].joined(separator: "\n")
    var key = Data(("TC3" + secretKey).utf8)
    for part in [date, "tmt", "tc3_request"] { key = Signing.hmac(key, part) }
    let signature = Signing.hex(Signing.hmac(key, stringToSign))
    return [
      "Authorization":
        "TC3-HMAC-SHA256 Credential=\(secretID)/\(scope), SignedHeaders=content-type;host, Signature=\(signature)",
      "Content-Type": contentType, "Host": host, "X-TC-Action": "TextTranslate",
      "X-TC-Timestamp": String(timestamp), "X-TC-Version": "2018-03-21",
      "X-TC-Region": "ap-beijing",
    ]
  }

  static func code(_ lang: Lang) -> String {
    switch lang {
    case .zhHans: "zh"
    case .zhHant: "zh-TW"
    case .nb: "no"
    default: lang.rawValue
    }
  }
}

/// 阿里云机器翻译通用版（TranslateGeneral，API 版本 2018-10-12；2026-12-18 用户要的「阿里云翻译」）：AccessKey ID + Secret、
/// V3 签名，参数放表单正文（规范查询串是空的）。官方文档：每月前 100 万字符免费（主账号，子账号共享），超出按量计费；
/// 一次最多 5000 字符；QPS 50。
/// ponytail: 接入点写死华东 1（杭州）。国际站账号要新加坡（mt.ap-southeast-1）时再加「地域」：它决定请求发到哪，
/// 要进 SettingsArchive 的 routing（只给阿里云这一种算，旧文件里的密钥才不会解不开）
nonisolated enum Aliyun {
  static let host = "mt.cn-hangzhou.aliyuncs.com"
  static let limit = 5000

  static func stream(_ request: TranslateRequest, service: TranslateService)
    -> AsyncThrowingStream<String, Error>
  {
    guard let keyID = service.secret("accessKeyId"),
      let keySecret = service.secret("accessKeySecret")
    else { return Signing.missing("请先在设置里填写阿里云的 AccessKey ID 和 AccessKey Secret") }
    guard request.text.count <= limit else { return Signing.tooLong(limit) }
    return Signing.oneShot {
      let body = Signing.form([
        ("FormatType", "text"), ("Scene", "general"),
        ("SourceLanguage", request.from.map(code) ?? "auto"), ("TargetLanguage", code(request.to)),
        ("SourceText", request.text),
      ])
      var urlRequest = URLRequest(url: URL(string: "https://\(host)/")!)
      urlRequest.httpMethod = "POST"
      urlRequest.timeoutInterval = 30
      urlRequest.httpBody = body
      let nonce = UUID().uuidString.replacing("-", with: "").lowercased()
      for (name, value) in headers(
        keyID: keyID, keySecret: keySecret, body: body, date: .now, nonce: nonce)
      {
        urlRequest.setValue(value, forHTTPHeaderField: name)
      }
      // 不走 HTTP.send：阿里云的错误不在 error 字段里，4xx 也要读出 Code 才知道是密钥错了还是限流
      let (data, response) = try await HTTP.perform {
        try await URLSession.shared.data(for: urlRequest)
      }
      let object = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any] ?? [:]
      return try translation(status: (response as? HTTPURLResponse)?.statusCode ?? 0, object)
    }
  }

  /// 这次请求的全部头：签名用的几个（名字小写）+ Authorization
  static func headers(keyID: String, keySecret: String, body: Data, date: Date, nonce: String)
    -> [String: String]
  {
    var headers = [
      "host": host, "content-type": "application/x-www-form-urlencoded",
      "x-acs-action": "TranslateGeneral", "x-acs-version": "2018-10-12",
      "x-acs-date": date.formatted(.iso8601), "x-acs-signature-nonce": nonce,
      "x-acs-content-sha256": Signing.sha256(body),
    ]
    headers["Authorization"] = authorization(
      keyID: keyID, keySecret: keySecret, query: "", signed: headers)
    return headers
  }

  /// ACS3-HMAC-SHA256：规范请求 = 方法、路径「/」、规范查询串、要签的头（名字小写排好、「名:值」各占一行）、头名用「;」连起来、
  /// 正文哈希（即 x-acs-content-sha256）；待签字符串 = 算法名 + 规范请求的 SHA-256；签名直接用 AccessKey Secret 做 HMAC-SHA256
  static func authorization(
    keyID: String, keySecret: String, query: String, signed: [String: String]
  )
    -> String
  {
    let names = signed.keys.sorted()
    let canonicalHeaders = names.map {
      "\($0):\(signed[$0, default: ""].trimmingCharacters(in: .whitespaces))\n"
    }
    let canonicalRequest = [
      "POST", "/", query, canonicalHeaders.joined(), names.joined(separator: ";"),
      signed["x-acs-content-sha256", default: ""],
    ].joined(separator: "\n")
    let stringToSign = "ACS3-HMAC-SHA256\n" + Signing.sha256(Data(canonicalRequest.utf8))
    let signature = Signing.hex(Signing.hmac(Data(keySecret.utf8), stringToSign))
    return "ACS3-HMAC-SHA256 Credential=\(keyID),SignedHeaders=\(names.joined(separator: ";")),"
      + "Signature=\(signature)"
  }

  /// 回来的 JSON → 译文：成功是 Code 200（数字）带 Data.Translated；网关的错（AccessKey、签名、限流）是字符串的 Code、HTTP 4xx，
  /// 机器翻译自己的错是 5 位数的 Code。没有 JSON 的（网关 5xx）按状态码报
  static func translation(status: Int, _ object: [String: Any]) throws -> String {
    let code = (object["Code"] as? String) ?? (object["Code"] as? Int).map(String.init)
    if code == "200" {
      return (object["Data"] as? [String: Any])?["Translated"] as? String ?? ""
    }
    throw error(code: code ?? String(status), message: object["Message"] as? String)
  }

  /// 错误码 → 用户看得懂的中文（mac-translate §3）：AccessKey、没开通、没权限、地域是配置错误（橙色、去设置）；欠费、限流、
  /// 服务出错是服务类（红色、重试，唯一的服务时给「换一个免费服务」）。认不出的接上服务商的原话（前 160 字，不翻）
  static func error(code: String, message: String?) -> TranslateError {
    switch code {
    case "InvalidAccessKeyId.NotFound", "InvalidAccessKeyId.Inactive", "InvalidAccessKeyId":
      return .config(String(localized: "阿里云的 AccessKey ID 不对或已停用"))
    case "SignatureDoesNotMatch", "IncompleteSignature":
      return .config(String(localized: "阿里云的 AccessKey Secret 不对"))
    case "10010":
      return .config(String(localized: "这个阿里云账号还没有开通机器翻译，先到阿里云控制台开通"))
    case "10009", "Forbidden.RAM", "Forbidden.NoPermission", "NoPermission", "Forbidden":
      return .config(String(localized: "这个 AccessKey 没有机器翻译的权限：RAM 用户要授权 AliyunMTFullAccess"))
    case "10013": return TranslateError(message: String(localized: "阿里云账号欠费，或者还没有开通机器翻译"))
    case "10005": return TranslateError(message: String(localized: "阿里云翻译不支持这个语言方向"))
    case "10006": return TranslateError(message: String(localized: "阿里云翻译认不出原文是哪种语言"))
    case "10008":
      return TranslateError(message: String(localized: "原文超过这个服务的长度上限（\(limit) 字）"))
    case "10001": return TranslateError(message: String(localized: "阿里云翻译请求超时，请重试"))
    case "10002", "10007", "10011", "10012", "19999":
      return TranslateError(message: String(localized: "阿里云翻译系统出错，请重试"))
    case "InvalidTimeStamp.Expired", "InvalidTimeStamp.Format":
      return TranslateError(message: String(localized: "这台 Mac 的时间不准，校准后再试"))
    case _ where code.hasPrefix("Throttling"):
      return TranslateError(message: String(localized: "请求太频繁，稍后再试"))
    case _ where code.contains("Region"):
      return .config(String(localized: "阿里云的地域不对：这里用的是华东 1（杭州）的接入点"))
    default:
      guard let message, !message.isEmpty else {
        return TranslateError(message: String(localized: "阿里云翻译出错（错误码 \(code)）"))
      }
      // 服务商的说明原样接在后面（不翻）
      let detail = String(message.prefix(160))
      return TranslateError(message: String(localized: "阿里云翻译出错（错误码 \(code)）：\(detail)"))
    }
  }

  /// 语言码（官方「支持的语言及代码」）：繁体 zh-tw、挪威语 no；乌克兰语表里没有，照发 uk，不支持时服务说 10005
  static func code(_ lang: Lang) -> String {
    switch lang {
    case .zhHans: "zh"
    case .zhHant: "zh-tw"
    case .nb: "no"
    default: lang.rawValue
    }
  }
}
