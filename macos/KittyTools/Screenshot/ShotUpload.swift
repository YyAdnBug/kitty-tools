// 截图「上传并拷贝链接」（2026-12-19 拍板 U1–U3，PLAN §10「截图上传」；对标图床工具的 S3 / WebDAV 上传）：
// 角落的缩略图、晾衣绳、截图历史、钉图的右键「上传并拷贝链接」，和 设置 › 截图 › 上传「截完自动上传」，把截图存出去的那一份
// （ScreenshotOutput.Format：PNG，或设置里选的 JPG / 1 倍——和存储同一份，默认的 PNG 原样传、不另外重编）传到：
// - S3 兼容存储（AWS S3、Cloudflare R2、阿里云 OSS、腾讯云 COS、七牛、MinIO）：一次 PUT，AWS SigV4 签名自己算（CryptoKit 的
//   HMAC-SHA256、SHA256，零依赖）；虚拟主机风格（存储桶.主机）/ 路径风格（主机/存储桶，MinIO 多半要它）两种地址；填了「公开访问地址」
//   （自定义域名、CDN，对着存储桶的根）链接用它拼，不填用请求的那个地址。跳转一律不跟（签过名的请求头不交给别的主机）。
// - WebDAV：复用 Storage/WebDAV.swift 的客户端（先带 Basic、Digest 补一次、只给填的那个服务器递密码），一套单独的配置（不混用同步的
//   账号和文件夹）；先建好日期目录（MKCOL：已经有了就是一次 405）再 PUT。「公开访问地址」对着上传的那个文件夹，不填用 WebDAV 的
//   地址（多半要登录才看得到）。
// 对象名 = 前缀 / 年 / 月 / 日 / 时分秒-6 位随机.扩展名（本地时区；[a-z0-9] 6 位，同一秒里撞上的概率约二十亿分之一）。
// 传完把链接按「链接拷贝成」（网址 / Markdown / HTML）写进剪贴板（Paster.write(record: true)：本 App 生成的新文字，mac-native §5）；
// 刘海岛挂进度（百分比 + 细条，能取消）、传完说「链接已拷贝」、失败说原因（不带密钥、不带请求的网址）。
// 配置在偏好里（这台电脑自己的，不注册默认值：Prefs.shotUploadService 那一段），Secret / 密码只进钥匙串；日志只记大小和成败。
// 网络是 nonisolated async + URLSession（不缓存、不存 Cookie），算哈希、签名在主线程外（@concurrent 第 1 类：hash）。
// ponytail: 一次 PUT 传完、不分片（S3 单次 PUT 上限 5 GB，截图几百 KB 到几十 MB）；不做后台续传，App 退出就断了。
// 要传录屏这种大文件时再上 multipart upload + 后台 URLSession。

import CoreGraphics
import CryptoKit
import Foundation
import Synchronization

nonisolated enum ShotUpload {
  /// 传到哪
  enum Service: String, CaseIterable, Sendable {
    case s3, webdav

    var title: String {
      switch self {
      case .s3: String(localized: "S3 兼容存储")
      case .webdav: "WebDAV"
      }
    }
  }

  /// S3 兼容存储的配置（Secret 在钥匙串 s3SecretKey）
  struct S3: Codable, Equatable, Sendable {
    var endpoint = ""
    var region = ""
    var bucket = ""
    var accessKeyID = ""
    var prefix = ""
    var publicURL = ""
    var pathStyle = false

    /// 接入地址：没写协议按 https；路径、查询串不要
    var endpointURL: URL? { ShotUpload.origin(endpoint) }
    var bucketName: String { bucket.trimmingCharacters(in: .whitespacesAndNewlines) }
    var keyID: String { accessKeyID.trimmingCharacters(in: .whitespacesAndNewlines) }
    /// 没填按 us-east-1（AWS、MinIO 的默认；R2 填 auto）
    var regionName: String {
      let region = region.trimmingCharacters(in: .whitespacesAndNewlines)
      return region.isEmpty ? "us-east-1" : region
    }
    var isComplete: Bool { endpointURL != nil && !bucketName.isEmpty && !keyID.isEmpty }
  }

  /// WebDAV 的配置（密码在钥匙串 davPasswordKey）
  struct DAV: Codable, Equatable, Sendable {
    var address = ""
    var user = ""
    var folder = ""
    var publicURL = ""

    /// 上传到的那个文件夹（以 / 结尾）：地址不是 http(s) 时 nil
    var folderURL: URL? { WebDAV.folder(address: address, path: folder) }
    var userName: String { user.trimmingCharacters(in: .whitespacesAndNewlines) }
    var isComplete: Bool { folderURL != nil && !userName.isEmpty }
  }

  /// 传完写进剪贴板的样子
  enum LinkFormat: String, CaseIterable, Sendable {
    case url, markdown, html

    func text(_ link: URL) -> String {
      switch self {
      case .url: link.absoluteString
      case .markdown: "![](\(link.absoluteString))"
      case .html: "<img src=\"\(link.absoluteString)\">"
      }
    }

    /// 设置里那一行的副标题、舞台上的链接胶囊：一小段样子（代码，不翻译；网址缩成「…」免得把选单挤到下一行）
    var sample: String {
      switch self {
      case .url: "https://…/a.png"
      case .markdown: "![](https://…/a.png)"
      case .html: "<img src=\"https://…/a.png\">"
      }
    }

    static func current(_ defaults: UserDefaults = .standard) -> LinkFormat {
      LinkFormat(rawValue: defaults.string(forKey: Prefs.shotUploadFormat) ?? "") ?? .url
    }
  }

  /// 配好、连同密钥的一份（上传时从偏好和钥匙串拼出来）
  enum Target: Sendable {
    case s3(S3, secret: String)
    case webdav(DAV, password: String)

    /// 岛上、设置里说的「传到哪」：主机名
    var host: String? {
      switch self {
      case .s3(let config, _): config.endpointURL?.host(percentEncoded: false)
      case .webdav(let config, _): config.folderURL?.host(percentEncoded: false)
      }
    }
  }

  static let s3SecretKey = "shotUpload.s3.secret"
  static let davPasswordKey = "shotUpload.webdav.password"

  // MARK: 偏好

  static func service(_ defaults: UserDefaults = .standard) -> Service {
    Service(rawValue: defaults.string(forKey: Prefs.shotUploadService) ?? "") ?? .s3
  }

  static func s3(_ defaults: UserDefaults = .standard) -> S3 {
    s3(defaults.data(forKey: Prefs.shotUploadS3))
  }

  static func dav(_ defaults: UserDefaults = .standard) -> DAV {
    dav(defaults.data(forKey: Prefs.shotUploadWebDAV))
  }

  /// 偏好里存的那段 JSON（@AppStorage 读到的）→ 配置；没存过、读不出来是空的
  static func s3(_ data: Data?) -> S3 {
    data.flatMap { try? JSONDecoder().decode(S3.self, from: $0) } ?? S3()
  }

  static func dav(_ data: Data?) -> DAV {
    data.flatMap { try? JSONDecoder().decode(DAV.self, from: $0) } ?? DAV()
  }

  static func store(_ config: S3, _ defaults: UserDefaults = .standard) {
    defaults.set(try? JSONEncoder().encode(config), forKey: Prefs.shotUploadS3)
  }

  static func store(_ config: DAV, _ defaults: UserDefaults = .standard) {
    defaults.set(try? JSONEncoder().encode(config), forKey: Prefs.shotUploadWebDAV)
  }

  /// 选的那一种填全了没有（不看钥匙串：设置页、截图自检不碰钥匙串；表单不填密钥存不了，缺了上传时再说）
  static func isConfigured(_ defaults: UserDefaults = .standard) -> Bool {
    destination(defaults) != nil
  }

  static func destination(_ defaults: UserDefaults = .standard) -> String? {
    destination(
      service(defaults), s3: defaults.data(forKey: Prefs.shotUploadS3),
      dav: defaults.data(forKey: Prefs.shotUploadWebDAV))
  }

  /// 传到哪（设置那一行的副标题、自动上传那一行说的地址、舞台）：S3「存储桶 · 主机」，WebDAV「主机/文件夹」；没填全是 nil。
  /// 收 @AppStorage 读到的值（设置页、截图自检的临时偏好域都走它）
  static func destination(_ service: Service, s3 s3Data: Data?, dav davData: Data?) -> String? {
    switch service {
    case .s3:
      let config = s3(s3Data)
      guard config.isComplete, let host = config.endpointURL?.host(percentEncoded: false) else {
        return nil
      }
      return "\(config.bucketName) · \(host)"
    case .webdav:
      let config = dav(davData)
      guard config.isComplete, let url = config.folderURL,
        let host = url.host(percentEncoded: false)
      else { return nil }
      let path = url.path(percentEncoded: false).trimmingCharacters(in: ["/"])
      return path.isEmpty ? host : "\(host)/\(path)"
    }
  }

  /// 选的那一种 + 钥匙串里的密钥；没填全、没存密钥是 nil
  static func target(
    _ defaults: UserDefaults = .standard, secret: (String) -> String? = Keychain.get
  ) -> Target? {
    switch service(defaults) {
    case .s3:
      let config = s3(defaults)
      guard config.isComplete, let key = secret(s3SecretKey), !key.isEmpty else { return nil }
      return .s3(config, secret: key)
    case .webdav:
      let config = dav(defaults)
      guard config.isComplete, let password = secret(davPasswordKey), !password.isEmpty else {
        return nil
      }
      return .webdav(config, password: password)
    }
  }

  // MARK: 地址（纯函数）

  /// 填的地址 → 网址：没写协议按 https；只认 http(s)、要有主机；用户名密码、查询串、末尾的 / 去掉（路径留着：CDN 可能带一段路径）
  static func base(_ text: String) -> URL? {
    var text = text.trimmingCharacters(in: .whitespacesAndNewlines)
    guard !text.isEmpty else { return nil }
    if !text.contains("://") { text = "https://" + text }
    guard var components = URLComponents(string: text),
      let scheme = components.scheme?.lowercased(), scheme == "http" || scheme == "https",
      components.host?.isEmpty == false
    else { return nil }
    components.scheme = scheme
    components.user = nil
    components.password = nil
    components.query = nil
    components.fragment = nil
    while components.path.hasSuffix("/") { components.path.removeLast() }
    return components.url
  }

  /// 同上，路径也去掉（S3 的接入地址）
  static func origin(_ text: String) -> URL? {
    guard let base = base(text),
      var components = URLComponents(url: base, resolvingAgainstBaseURL: false)
    else { return nil }
    components.path = ""
    return components.url
  }

  /// 前缀拆成一段段的文件夹名（空的、. 和 .. 去掉）
  static func folders(_ prefix: String) -> [String] {
    prefix.split(separator: "/").map { $0.trimmingCharacters(in: .whitespaces) }
      .filter { !$0.isEmpty && $0 != "." && $0 != ".." }
  }

  /// 对象名（一段一段）：前缀 / 年 / 月 / 日 / 时分秒-随机.扩展名
  static func objectKey(
    prefix: String, date: Date, ext: String, timeZone: TimeZone = .current,
    tag: String = randomTag()
  ) -> [String] {
    var calendar = Calendar(identifier: .gregorian)
    calendar.timeZone = timeZone
    let parts = calendar.dateComponents([.year, .month, .day, .hour, .minute, .second], from: date)
    func two(_ value: Int?) -> String { String(format: "%02d", value ?? 0) }
    let name = "\(two(parts.hour))\(two(parts.minute))\(two(parts.second))-\(tag).\(ext)"
    return folders(prefix) + [String(parts.year ?? 0), two(parts.month), two(parts.day), name]
  }

  static func randomTag() -> String {
    let letters = Array("abcdefghijklmnopqrstuvwxyz0123456789")
    return String((0..<6).map { _ in letters.randomElement() ?? "0" })
  }

  /// RFC 3986 不用转义的那几个（S3 的签名按它：字母数字和 - . _ ~，别的一律 %XX）
  private static let unreserved = CharacterSet(
    charactersIn: "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~")

  /// 对象名拼成网址里的路径（每段转义，段之间 /）
  static func encoded(_ key: [String]) -> String {
    key.map { $0.addingPercentEncoding(withAllowedCharacters: unreserved) ?? $0 }
      .joined(separator: "/")
  }

  /// PUT 到哪：路径风格「接入地址/存储桶/对象名」，虚拟主机风格「存储桶.接入地址的主机/对象名」
  static func requestURL(_ config: S3, key: [String]) -> URL? {
    guard let origin = config.endpointURL, let host = origin.host(percentEncoded: true),
      let scheme = origin.scheme, !config.bucketName.isEmpty
    else { return nil }
    let port = origin.port.map { ":\($0)" } ?? ""
    let path = encoded(key)
    if config.pathStyle {
      return URL(string: "\(scheme)://\(host)\(port)/\(encoded([config.bucketName]))/\(path)")
    }
    return URL(string: "\(scheme)://\(config.bucketName).\(host)\(port)/\(path)")
  }

  /// 拷进剪贴板的链接：填了公开访问地址拼它（对着存储桶的根），不填就是请求的地址
  static func link(_ config: S3, key: [String]) -> URL? {
    if let base = base(config.publicURL) {
      return URL(string: base.absoluteString + "/" + encoded(key))
    }
    return requestURL(config, key: key)
  }

  /// WebDAV 的链接：填了公开访问地址拼它（对着上传的那个文件夹），不填是文件在 WebDAV 上的地址
  static func link(_ config: DAV, key: [String]) -> URL? {
    if let base = base(config.publicURL) {
      return URL(string: base.absoluteString + "/" + encoded(key))
    }
    guard let folder = config.folderURL else { return nil }
    return URL(string: folder.absoluteString + encoded(key))
  }

  static func contentType(ext: String) -> String {
    switch ext {
    case "png": "image/png"
    case "jpg": "image/jpeg"
    default: "text/plain; charset=utf-8"
    }
  }

  // MARK: SigV4（纯函数，单测对着 AWS 文档的测试向量）

  enum SigV4 {
    /// 20150830T123600Z
    static func timestamp(_ date: Date) -> String {
      date.formatted(
        Date.VerbatimFormatStyle(
          format:
            "\(year: .defaultDigits)\(month: .twoDigits)\(day: .twoDigits)T\(hour: .twoDigits(clock: .twentyFourHour, hourCycle: .zeroBased))\(minute: .twoDigits)\(second: .twoDigits)Z",
          timeZone: .gmt, calendar: Calendar(identifier: .gregorian)))
    }

    /// 规范请求和签了哪些头：头名小写、值去掉两头空白（中间连着的空白并成一个），按名字排
    static func canonicalRequest(
      method: String, path: String, query: String = "", headers: [String: String],
      payloadHash: String
    ) -> (request: String, signedHeaders: String) {
      let normalized = headers.map { name, value in
        (
          name.lowercased(),
          value.split(whereSeparator: \.isWhitespace).joined(separator: " ")
        )
      }.sorted { $0.0 < $1.0 }
      let canonical = normalized.map { "\($0.0):\($0.1)\n" }.joined()
      let signed = normalized.map(\.0).joined(separator: ";")
      let request = [
        method, path.isEmpty ? "/" : path, query, canonical, signed, payloadHash,
      ].joined(separator: "\n")
      return (request, signed)
    }

    static func stringToSign(timestamp: String, scope: String, canonicalRequest: String) -> String {
      ["AWS4-HMAC-SHA256", timestamp, scope, hex(SHA256.hash(data: Data(canonicalRequest.utf8)))]
        .joined(separator: "\n")
    }

    /// 签名：AWS4 + Secret → 日期 → 区域 → 服务 → aws4_request 一路 HMAC，最后签 stringToSign
    static func signature(
      secret: String, day: String, region: String, service: String, stringToSign: String
    ) -> String {
      var key = SymmetricKey(data: Data("AWS4\(secret)".utf8))
      for part in [day, region, service, "aws4_request"] {
        key = SymmetricKey(
          data: Data(HMAC<SHA256>.authenticationCode(for: Data(part.utf8), using: key)))
      }
      return hex(HMAC<SHA256>.authenticationCode(for: Data(stringToSign.utf8), using: key))
    }

    /// 签好的请求头（含 Authorization、x-amz-date、x-amz-content-sha256；Host 由 URLSession 照网址发，只参与签名）
    static func headers(
      method: String, url: URL, contentType: String?, payloadHash: String, accessKey: String,
      secret: String, region: String, service: String = "s3", date: Date
    ) -> [String: String] {
      let stamp = timestamp(date)
      let day = String(stamp.prefix(8))
      var host = url.host(percentEncoded: true) ?? ""
      if let port = url.port { host += ":\(port)" }
      var headers = ["host": host, "x-amz-content-sha256": payloadHash, "x-amz-date": stamp]
      if let contentType { headers["content-type"] = contentType }
      let (request, signed) = canonicalRequest(
        method: method, path: url.path(percentEncoded: true), headers: headers,
        payloadHash: payloadHash)
      let scope = "\(day)/\(region)/\(service)/aws4_request"
      let signature = signature(
        secret: secret, day: day, region: region, service: service,
        stringToSign: stringToSign(timestamp: stamp, scope: scope, canonicalRequest: request))
      headers["host"] = nil
      headers["authorization"] =
        "AWS4-HMAC-SHA256 Credential=\(accessKey)/\(scope), SignedHeaders=\(signed), Signature=\(signature)"
      return headers
    }

    static func hex(_ bytes: some Sequence<UInt8>) -> String {
      bytes.map { String(format: "%02x", $0) }.joined()
    }
  }

  // MARK: 出错

  enum Failure: Error, Equatable, Sendable {
    /// 没填全、没存密钥、地址拼不出来
    case notConfigured
    /// 连不上（WebDAV.Failure 那套话）
    case network(String)
    /// S3 回的错：状态码和它 XML 里的 Code
    case rejected(status: Int, code: String?)
    case webdav(WebDAV.Failure)
    case cancelled
    /// 截图编不出来
    case encode

    var message: String {
      switch self {
      case .notConfigured: String(localized: "上传的设置不全")
      case .network(let text): text
      case .webdav(let failure): failure.message
      case .cancelled: String(localized: "已取消")
      case .encode: String(localized: "没能编码这张截图")
      case .rejected(let status, let code):
        switch code {
        case "InvalidAccessKeyId": String(localized: "没有这个 Access Key ID")
        case "SignatureDoesNotMatch": String(localized: "Secret 不对，签名对不上")
        case "AccessDenied": String(localized: "这对密钥没有写这个存储桶的权限")
        case "NoSuchBucket": String(localized: "没有这个存储桶")
        case "AuthorizationHeaderMalformed", "InvalidRegion", "IllegalLocationConstraintException":
          String(localized: "区域不对")
        case "PermanentRedirect", "TemporaryRedirect":
          String(localized: "存储桶不在这个接入地址上，看看区域和路径风格")
        case "RequestTimeTooSkewed": String(localized: "这台 Mac 的时间和服务器差太多")
        case "EntityTooLarge": String(localized: "文件太大，服务器不收")
        case let code?: String(localized: "服务器拒绝了（HTTP \(String(status)) · \(code)）")
        case nil:
          (300..<400).contains(status)
            ? String(localized: "存储桶不在这个接入地址上，看看区域和路径风格")
            : String(localized: "服务器出错（HTTP \(String(status))）")
        }
      }
    }

    /// 日志里的一句（只有种类和状态码，不带地址、系统给的原因）
    var logged: String {
      switch self {
      case .notConfigured: "not configured"
      case .network: "network"
      case .webdav(let failure):
        switch failure {
        case .offline: "webdav offline"
        case .status(let code): "webdav HTTP \(code)"
        default: "webdav \(failure)"
        }
      case .cancelled: "cancelled"
      case .encode: "encode"
      case .rejected(let status, let code): "HTTP \(status) \(code ?? "-")"
      }
    }

    /// 改设置才好的（地址、密钥、存储桶、权限、区域）：岛上给「打开设置」；连不上、服务器忙这种给「重试」
    var needsSettings: Bool {
      switch self {
      case .notConfigured: true
      case .network, .cancelled, .encode: false
      case .rejected(let status, let code):
        code != "RequestTimeTooSkewed" && (status < 500 && status != 429)
      case .webdav(let failure):
        switch failure {
        case .unauthorized, .forbidden, .notFound, .invalid, .exists: true
        default: false
        }
      }
    }
  }

  /// S3 出错时回的 XML 里的 <Code>
  static func errorCode(_ body: Data) -> String? {
    guard let text = String(data: body.prefix(4096), encoding: .utf8),
      let match = text.firstMatch(of: /<Code>([^<]{1,64})<\/Code>/)
    else { return nil }
    return String(match.output.1)
  }

  // MARK: 网络

  /// 上传用的会话：不缓存、不存 Cookie；单个请求 30 秒没动静算超时，整个最多 5 分钟
  static let session: URLSession = {
    let configuration = URLSessionConfiguration.ephemeral
    configuration.urlCache = nil
    configuration.requestCachePolicy = .reloadIgnoringLocalCacheData
    configuration.timeoutIntervalForRequest = 30
    configuration.timeoutIntervalForResource = 300
    return URLSession(configuration: configuration)
  }()

  /// 传一个文件，交回拷进剪贴板的链接。progress：发了多少（已发、一共，字节；在 URLSession 的线程上调）
  static func upload(
    _ data: Data, key: [String], type: String, to target: Target, session: URLSession = session,
    progress: (@Sendable (Int64, Int64) -> Void)? = nil
  ) async throws(Failure) -> URL {
    switch target {
    case .s3(let config, let secret):
      guard let url = requestURL(config, key: key), let link = link(config, key: key) else {
        throw .notConfigured
      }
      let request = await signed(
        "PUT", url, body: data, type: type, config: config, secret: secret)
      try await send(request, body: data, session: session, progress: progress)
      return link
    case .webdav(let config, let password):
      guard let folder = config.folderURL, let link = link(config, key: key), let name = key.last
      else { throw .notConfigured }
      let directory = key.dropLast().reduce(folder) {
        $0.appending(path: $1, directoryHint: .isDirectory)
      }
      let dav = WebDAV(
        account: WebDAV.Account(folder: directory, user: config.userName, password: password),
        session: session)
      do throws(WebDAV.Failure) {
        try await dav.makeFolders()
        try await dav.put(data, to: [name], type: type, progress: progress)
      } catch {
        if Task.isCancelled { throw .cancelled }
        throw .webdav(error)
      }
      return link
    }
  }

  /// 测试连接（设置里的「测试连接」）：往前缀 / 文件夹里写一个小文件、再试着删掉（删不掉不管：有的钥匙只给写），交回它的链接
  static func test(_ target: Target, session: URLSession = session) async throws(Failure) -> URL {
    let name = "kitty-tools-test.txt"
    let key: [String]
    switch target {
    case .s3(let config, _): key = folders(config.prefix) + [name]
    case .webdav: key = [name]
    }
    let link = try await upload(
      Data("Kitty Tools".utf8), key: key, type: contentType(ext: "txt"), to: target,
      session: session)
    switch target {
    case .s3(let config, let secret):
      if let url = requestURL(config, key: key) {
        let request = await signed(
          "DELETE", url, body: Data(), type: nil, config: config, secret: secret)
        _ = try? await session.data(for: request, delegate: Reporter(nil))
      }
    case .webdav(let config, let password):
      if let folder = config.folderURL {
        let dav = WebDAV(
          account: WebDAV.Account(folder: folder, user: config.userName, password: password),
          session: session)
        try? await dav.delete([name])
      }
    }
    return link
  }

  /// 签好名的请求（算整个文件的 SHA256：主线程外，第 1 类 hash）
  @concurrent private static func signed(
    _ method: String, _ url: URL, body: Data, type: String?, config: S3, secret: String
  ) async -> URLRequest {
    var request = URLRequest(url: url)
    request.httpMethod = method
    let headers = SigV4.headers(
      method: method, url: url, contentType: type,
      payloadHash: SigV4.hex(SHA256.hash(data: body)), accessKey: config.keyID, secret: secret,
      region: config.regionName, date: .now)
    for (name, value) in headers { request.setValue(value, forHTTPHeaderField: name) }
    return request
  }

  private static func send(
    _ request: URLRequest, body: Data, session: URLSession,
    progress: (@Sendable (Int64, Int64) -> Void)?
  ) async throws(Failure) {
    let result: (Data, URLResponse)
    do {
      result = try await session.upload(for: request, from: body, delegate: Reporter(progress))
    } catch {
      if Task.isCancelled || (error as? URLError)?.code == .cancelled { throw .cancelled }
      throw .network(WebDAV.failure(error).message)
    }
    guard let response = result.1 as? HTTPURLResponse else {
      throw .network(WebDAV.Failure.invalid.message)
    }
    guard (200..<300).contains(response.statusCode) else {
      throw .rejected(status: response.statusCode, code: errorCode(result.0))
    }
  }

  /// 报进度；跳转不跟（签过名的头不交给别的主机：3xx 原样交回，认成「存储桶不在这个接入地址上」）
  private nonisolated final class Reporter: NSObject, URLSessionTaskDelegate, Sendable {
    let progress: (@Sendable (Int64, Int64) -> Void)?

    init(_ progress: (@Sendable (Int64, Int64) -> Void)?) { self.progress = progress }

    func urlSession(
      _ session: URLSession, task: URLSessionTask, didSendBodyData bytesSent: Int64,
      totalBytesSent: Int64, totalBytesExpectedToSend: Int64
    ) {
      progress?(totalBytesSent, totalBytesExpectedToSend)
    }

    func urlSession(
      _ session: URLSession, task: URLSessionTask,
      willPerformHTTPRedirection response: HTTPURLResponse, newRequest request: URLRequest,
      completionHandler: @escaping @Sendable (URLRequest?) -> Void
    ) {
      completionHandler(nil)
    }
  }
}

// MARK: 上传一张截图（主线程：岛、剪贴板）

extension ShotUpload {
  static let progressTitle: LocalizedStringResource = "正在上传…"
  static let islandSymbol = "arrow.up.circle.fill"
  /// 截图历史那一列「上传并拷贝链接」的符号
  static let menuSymbol = "icloud.and.arrow.up"

  /// 上传一张截图、把链接拷进剪贴板（入口：右键「上传并拷贝链接」、截完自动上传）。png 是截图那条路上编好的 PNG（存出去的格式
  /// 在这里换，同存储）；preview 是岛上的小图。没配好（或钥匙串里没有密钥）：手动点的打开 设置 › 截图 › 上传，
  /// 自动的只出警告岛、给「打开设置」（不替用户开窗口）。几张一起传各传各的，岛上是最后那张的进度
  @MainActor static func run(
    _ png: Data, preview: CGImage?, island: Island, auto: Bool = false,
    defaults: UserDefaults = .standard, openSettings: @escaping @MainActor () -> Void
  ) {
    guard Feature.screenshot.isOn else { return }
    let settings = Island.Action("打开设置", opens: true) { openSettings() }
    guard let target = target(defaults) else {
      if auto {
        island.show(
          "没能自动上传", detail: "上传的设置不全，到 设置 › 截图 › 上传 里填", tone: .warning,
          actions: [settings])
      } else {
        openSettings()
      }
      return
    }
    let format = ScreenshotOutput.Format.current(defaults)
    let linkFormat = LinkFormat.current(defaults)
    let leading = preview.map(Island.thumbnail(of:)) ?? .tone
    let task = Task {
      guard let data = await ScreenshotOutput.exporting(png, as: format) else {
        island.show("上传失败", detail: "\(Failure.encode.message)", tone: .error)
        return
      }
      let key = objectKey(prefix: target.prefix, date: .now, ext: format.ext)
      let gate = PercentGate()
      let host = target.host
      let report: @Sendable (Int64, Int64) -> Void = { sent, total in
        guard total > 0 else { return }
        let percent = Int(min(100, sent * 100 / total))
        // 百分比变了才推（一次上传回调上百次）
        guard gate.changed(percent) else { return }
        Task { @MainActor in
          island.progress(
            progressTitle, detail: "\(ShelfCard.progressDetail(percent, note: host))",
            fraction: Double(percent) / 100)
        }
      }
      do throws(Failure) {
        let link = try await upload(
          data, key: key, type: contentType(ext: format.ext), to: target, progress: report)
        Log.screenshot.info("上传截图：\(data.count) 字节")
        Paster.write(string: linkFormat.text(link), record: true)
        island.show("链接已拷贝", detail: "\(link.absoluteString)", leading: leading)
      } catch .cancelled {
        island.dismiss(ifShowing: progressTitle)
      } catch {
        Log.screenshot.error("上传截图没成：\(error.logged)")
        let retry = Island.Action("重试") {
          run(png, preview: preview, island: island, defaults: defaults, openSettings: openSettings)
        }
        island.show(
          "上传失败", detail: "\(error.message)", tone: .error,
          actions: [error.needsSettings ? settings : retry])
      }
    }
    island.show(
      progressTitle, detail: target.host.map { "\($0)" }, tone: .progress, symbol: islandSymbol,
      actions: [Island.Action("取消") { task.cancel() }])
  }
}

/// 上一次推到岛上的百分比（进度回调在 URLSession 的线程上）
private nonisolated final class PercentGate: Sendable {
  private let last = Mutex(-1)

  func changed(_ percent: Int) -> Bool {
    last.withLock { old in
      defer { old = percent }
      return old != percent
    }
  }
}

nonisolated extension ShotUpload.Target {
  /// 对象名前面的那段（S3 的前缀；WebDAV 的文件夹已经在地址里）
  var prefix: String {
    switch self {
    case .s3(let config, _): config.prefix
    case .webdav: ""
    }
  }
}
