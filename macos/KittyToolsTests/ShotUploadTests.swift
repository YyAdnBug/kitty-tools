// 截图上传（Screenshot/ShotUpload.swift，2026-12-19）的纯函数：SigV4 对着 AWS 文档公开的测试向量（Signature Version 4
// 测试套件的 get-vanilla、S3 文档 PUT Object 那个例子）核对规范请求、stringToSign、签名；对象名、链接的拼法（路径风格 /
// 虚拟主机 / 公开访问地址、WebDAV）、三种拷贝格式、S3 的出错、配置读出来的「传到哪」。不发真请求，不碰钥匙串和用户偏好。

import CryptoKit
import Foundation
import Testing

@testable import KittyTools

struct ShotUploadTests {
  private typealias SigV4 = ShotUpload.SigV4

  /// SigV4 测试套件 get-vanilla（AKIDEXAMPLE、us-east-1、service、2015-08-30 12:36:00 UTC）
  @Test func getVanillaVector() {
    let emptyHash = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"
    let (request, signed) = SigV4.canonicalRequest(
      method: "GET", path: "/",
      headers: ["Host": "example.amazonaws.com", "X-Amz-Date": "20150830T123600Z"],
      payloadHash: emptyHash)
    #expect(
      request
        == "GET\n/\n\nhost:example.amazonaws.com\nx-amz-date:20150830T123600Z\n\nhost;x-amz-date\n"
        + emptyHash)
    #expect(signed == "host;x-amz-date")
    #expect(
      SigV4.hex(SHA256.hash(data: Data(request.utf8)))
        == "bb579772317eb040ac9ed261061d46c1f17a8133879d6129b6e1c25292927e63")
    let scope = "20150830/us-east-1/service/aws4_request"
    let toSign = SigV4.stringToSign(
      timestamp: "20150830T123600Z", scope: scope, canonicalRequest: request)
    #expect(
      toSign
        == "AWS4-HMAC-SHA256\n20150830T123600Z\n\(scope)\nbb579772317eb040ac9ed261061d46c1f17a8133879d6129b6e1c25292927e63"
    )
    #expect(
      SigV4.signature(
        secret: "wJalrXUtnFEMI/K7MDENG+bPxRfiCYEXAMPLEKEY", day: "20150830", region: "us-east-1",
        service: "service", stringToSign: toSign)
        == "5fa00fa31553b73ebf1942676e86291e8372ff2a2260956d9b8aae1d763fbf31")
    #expect(SigV4.timestamp(Date(timeIntervalSince1970: 1_440_938_160)) == "20150830T123600Z")
  }

  /// S3 文档「签名计算示例」的 PUT Object（examplebucket、/test$file.text、"Welcome to Amazon S3."）
  @Test func s3PutObjectVector() {
    let body = Data("Welcome to Amazon S3.".utf8)
    let hash = SigV4.hex(SHA256.hash(data: body))
    #expect(hash == "44ce7dd67c959e0d3524ffac1771dfbba87d2b6b4b4e99e42034a8b803f8b072")
    // 对象名里的 $ 转义成 %24（字母数字和 - . _ ~ 以外的都转）
    #expect(ShotUpload.encoded(["test$file.text"]) == "test%24file.text")
    let (request, signed) = SigV4.canonicalRequest(
      method: "PUT", path: "/test%24file.text",
      headers: [
        "Date": "Fri, 24 May 2013 00:00:00 GMT", "Host": "examplebucket.s3.amazonaws.com",
        "x-amz-content-sha256": hash, "x-amz-date": "20130524T000000Z",
        "x-amz-storage-class": "REDUCED_REDUNDANCY",
      ], payloadHash: hash)
    #expect(signed == "date;host;x-amz-content-sha256;x-amz-date;x-amz-storage-class")
    #expect(
      SigV4.hex(SHA256.hash(data: Data(request.utf8)))
        == "9e0e90d9c76de8fa5b200d8c849cd5b8dc7a3be3951ddb7f6a76b4158342019d")
    let toSign = SigV4.stringToSign(
      timestamp: "20130524T000000Z", scope: "20130524/us-east-1/s3/aws4_request",
      canonicalRequest: request)
    #expect(
      SigV4.signature(
        secret: "wJalrXUtnFEMI/K7MDENG/bPxRfiCYEXAMPLEKEY", day: "20130524", region: "us-east-1",
        service: "s3", stringToSign: toSign)
        == "98ad721746da40c64f1a55b78f14c238d841ea1380cd77a1b5971af0ece108bd")
  }

  /// 拼好的请求头：签了内容类型、主机（带端口）、哈希、时间；Authorization 和同一套函数算出来的一致；Host 不放进请求头
  @Test func signedHeaders() throws {
    let url = try #require(URL(string: "http://127.0.0.1:9000/shots/a%20b.png"))
    let date = Date(timeIntervalSince1970: 1_440_938_160)
    let headers = SigV4.headers(
      method: "PUT", url: url, contentType: "image/png", payloadHash: "abc", accessKey: "AKID",
      secret: "secret", region: "auto", date: date)
    #expect(headers["host"] == nil)
    #expect(headers["x-amz-date"] == "20150830T123600Z")
    #expect(headers["x-amz-content-sha256"] == "abc")
    let (request, signed) = SigV4.canonicalRequest(
      method: "PUT", path: "/shots/a%20b.png",
      headers: [
        "host": "127.0.0.1:9000", "content-type": "image/png", "x-amz-content-sha256": "abc",
        "x-amz-date": "20150830T123600Z",
      ], payloadHash: "abc")
    #expect(signed == "content-type;host;x-amz-content-sha256;x-amz-date")
    let scope = "20150830/auto/s3/aws4_request"
    let signature = SigV4.signature(
      secret: "secret", day: "20150830", region: "auto", service: "s3",
      stringToSign: SigV4.stringToSign(
        timestamp: "20150830T123600Z", scope: scope, canonicalRequest: request))
    #expect(
      headers["authorization"]
        == "AWS4-HMAC-SHA256 Credential=AKID/\(scope), SignedHeaders=\(signed), Signature=\(signature)"
    )
  }

  /// 对象名：前缀（去掉空段、. 和 ..）/ 年 / 月 / 日 / 时分秒-随机.扩展名，按给的时区
  @Test func objectKey() throws {
    let gmt = try #require(TimeZone(identifier: "GMT"))
    let date = Date(timeIntervalSince1970: 1_797_694_212)  // 2026-12-19 15:30:12 UTC
    #expect(
      ShotUpload.objectKey(
        prefix: " /shots//a/../ ", date: date, ext: "png", timeZone: gmt, tag: "k3x9q2")
        == ["shots", "a", "2026", "12", "19", "153012-k3x9q2.png"])
    #expect(
      ShotUpload.objectKey(prefix: "", date: date, ext: "jpg", timeZone: gmt, tag: "abcdef")
        == ["2026", "12", "19", "153012-abcdef.jpg"])
    let tag = ShotUpload.randomTag()
    #expect(tag.count == 6 && tag.allSatisfy { $0.isLowercase || $0.isNumber })
    #expect(ShotUpload.encoded(["截图 1", "a+b"]) == "%E6%88%AA%E5%9B%BE%201/a%2Bb")
  }

  /// 请求的地址和链接：虚拟主机（存储桶.主机）/ 路径风格（主机/存储桶）、没写协议按 https、端口留着；
  /// 填了公开访问地址链接拼它（末尾的 / 去掉、路径留着）
  @Test func s3Links() throws {
    let key = ["shots", "2026", "a b.png"]
    var config = ShotUpload.S3(
      endpoint: "s3.us-east-1.amazonaws.com/ignored?x=1", region: "", bucket: " pics ",
      accessKeyID: "AKID")
    #expect(config.isComplete && config.regionName == "us-east-1")
    #expect(
      ShotUpload.requestURL(config, key: key)?.absoluteString
        == "https://pics.s3.us-east-1.amazonaws.com/shots/2026/a%20b.png")
    #expect(ShotUpload.link(config, key: key) == ShotUpload.requestURL(config, key: key))
    config.endpoint = "http://minio.local:9000"
    config.pathStyle = true
    #expect(
      ShotUpload.requestURL(config, key: key)?.absoluteString
        == "http://minio.local:9000/pics/shots/2026/a%20b.png")
    config.publicURL = "cdn.example.com/img/"
    #expect(
      ShotUpload.link(config, key: key)?.absoluteString
        == "https://cdn.example.com/img/shots/2026/a%20b.png")
    // 填不全：没有接入地址 / 存储桶 / Access Key ID
    #expect(!ShotUpload.S3(endpoint: "ftp://x", bucket: "b", accessKeyID: "k").isComplete)
    #expect(!ShotUpload.S3(endpoint: "https://x", bucket: " ", accessKeyID: "k").isComplete)
    #expect(ShotUpload.requestURL(ShotUpload.S3(), key: key) == nil)
  }

  /// 虚拟主机风格拼不成时自动按路径风格（同 AWS SDK）：存储桶名带点又走 https（证书对不上）、接入地址是 IP；
  /// IPv6 字面地址的方括号留着，签名的 Host 也带方括号
  @Test func pathStyleFallbacks() throws {
    let key = ["a.png"]
    var dotted = ShotUpload.S3(
      endpoint: "https://s3.example.com", bucket: "my.pics", accessKeyID: "AKID")
    #expect(dotted.usesPathStyle)
    #expect(
      ShotUpload.requestURL(dotted, key: key)?.absoluteString
        == "https://s3.example.com/my.pics/a.png")
    dotted.endpoint = "http://s3.example.com"
    #expect(!dotted.usesPathStyle)
    #expect(
      ShotUpload.requestURL(dotted, key: key)?.absoluteString
        == "http://my.pics.s3.example.com/a.png")
    let ipv4 = ShotUpload.S3(endpoint: "http://192.168.1.9:9000", bucket: "pics", accessKeyID: "k")
    #expect(
      ShotUpload.requestURL(ipv4, key: key)?.absoluteString == "http://192.168.1.9:9000/pics/a.png")
    let ipv6 = ShotUpload.S3(endpoint: "http://[::1]:9000", bucket: "pics", accessKeyID: "k")
    let url = try #require(ShotUpload.requestURL(ipv6, key: key))
    #expect(url.absoluteString == "http://[::1]:9000/pics/a.png")
    let headers = SigV4.headers(
      method: "PUT", url: url, contentType: nil, payloadHash: "abc", accessKey: "k",
      secret: "s", region: "us-east-1", date: Date(timeIntervalSince1970: 0))
    let (request, _) = SigV4.canonicalRequest(
      method: "PUT", path: "/pics/a.png",
      headers: [
        "host": "[::1]:9000", "x-amz-content-sha256": "abc", "x-amz-date": "19700101T000000Z",
      ], payloadHash: "abc")
    let signature = SigV4.signature(
      secret: "s", day: "19700101", region: "us-east-1", service: "s3",
      stringToSign: SigV4.stringToSign(
        timestamp: "19700101T000000Z", scope: "19700101/us-east-1/s3/aws4_request",
        canonicalRequest: request))
    #expect(headers["authorization"]?.hasSuffix("Signature=\(signature)") == true)
  }

  /// 存进偏好之前：地址里的用户名密码、查询串去掉（偏好里不留明文密钥）；带用户名密码的表单不收（hasCredentials）
  @Test func normalizedBeforeStoring() {
    #expect(ShotUpload.hasCredentials("https://me:pw@dav.example.com/dav/"))
    #expect(ShotUpload.hasCredentials("me@dav.example.com"))
    #expect(!ShotUpload.hasCredentials("https://dav.example.com/dav/?a=1"))
    let s3 = ShotUpload.S3(
      endpoint: " https://me:pw@s3.example.com/x?token=1 ", region: " auto ", bucket: " pics ",
      accessKeyID: " AKID ", prefix: "/shots//2026/", publicURL: "cdn.example.com/img/?token=abc"
    ).normalized
    #expect(s3.endpoint == "https://s3.example.com")
    #expect(s3.publicURL == "https://cdn.example.com/img")
    #expect(s3.region == "auto" && s3.bucket == "pics" && s3.accessKeyID == "AKID")
    #expect(s3.prefix == "shots/2026")
    let dav = ShotUpload.DAV(
      address: "https://me:pw@dav.example.com/dav/?token=1#x", user: " me ", folder: " 图 ",
      publicURL: ""
    ).normalized
    #expect(dav.address == "https://dav.example.com/dav/")
    #expect(dav.user == "me" && dav.folder == "图" && dav.publicURL.isEmpty)
  }

  /// 钥匙串里的 WebDAV 密码只给同一个服务器上的同一个账号接着用：换主机、端口、用户名、https 降成 http 都要重填；
  /// http 升到 https 算同一个（同 WebDAV.sameServer）
  @Test func davPasswordStaysWithItsServer() {
    let saved = ShotUpload.DAV(address: "http://dav.example.com/dav/", user: "me", folder: "a")
    var draft = saved
    draft.folder = "b"
    #expect(draft.sameAccount(as: saved))
    draft.address = "https://dav.example.com/dav/"
    #expect(draft.sameAccount(as: saved))
    #expect(!saved.sameAccount(as: draft))  // https 存着、改成 http：降级不算
    draft.address = "https://evil.example.com/dav/"
    #expect(!draft.sameAccount(as: saved))
    draft = saved
    draft.address = "http://dav.example.com:8080/dav/"
    #expect(!draft.sameAccount(as: saved))
    draft = saved
    draft.user = "you"
    #expect(!draft.sameAccount(as: saved))
    #expect(!ShotUpload.DAV().sameAccount(as: ShotUpload.DAV()))
  }

  /// 偏好里存的 JSON 缺键（以后加了字段、旧版本存的）照样读得出来，缺的按默认
  @Test func decodesMissingKeys() throws {
    let s3 = try JSONDecoder().decode(
      ShotUpload.S3.self, from: Data(#"{"endpoint":"https://s3.example.com","bucket":"pics"}"#.utf8)
    )
    #expect(s3.endpoint == "https://s3.example.com" && s3.bucket == "pics")
    #expect(s3.accessKeyID.isEmpty && !s3.pathStyle)
    let dav = try JSONDecoder().decode(ShotUpload.DAV.self, from: Data(#"{"user":"me"}"#.utf8))
    #expect(dav.user == "me" && dav.address.isEmpty)
    // 存出去再读回来一样
    let full = ShotUpload.S3(
      endpoint: "e", region: "r", bucket: "b", accessKeyID: "k", prefix: "p", publicURL: "u",
      pathStyle: true)
    #expect(try JSONDecoder().decode(ShotUpload.S3.self, from: JSONEncoder().encode(full)) == full)
  }

  /// WebDAV：链接是文件在服务器上的地址；填了公开访问地址拼它（对着上传的那个文件夹）
  @Test func davLinks() {
    let key = ["2026", "12", "19", "153012-abcdef.png"]
    var config = ShotUpload.DAV(
      address: "https://dav.example.com/remote.php/dav/", user: "me", folder: "Kitty Tools")
    #expect(config.isComplete)
    #expect(
      ShotUpload.link(config, key: key)?.absoluteString
        == "https://dav.example.com/remote.php/dav/Kitty%20Tools/2026/12/19/153012-abcdef.png")
    config.publicURL = "https://img.example.com/"
    #expect(
      ShotUpload.link(config, key: key)?.absoluteString
        == "https://img.example.com/2026/12/19/153012-abcdef.png")
    #expect(!ShotUpload.DAV(address: "dav.example.com", user: "me").isComplete)
    #expect(!ShotUpload.DAV(address: "https://dav.example.com", user: " ").isComplete)
  }

  @Test func linkFormats() throws {
    let link = try #require(URL(string: "https://img.example.com/a.png"))
    #expect(ShotUpload.LinkFormat.url.text(link) == "https://img.example.com/a.png")
    #expect(ShotUpload.LinkFormat.markdown.text(link) == "![](https://img.example.com/a.png)")
    #expect(ShotUpload.LinkFormat.html.text(link) == "<img src=\"https://img.example.com/a.png\">")
    #expect(ShotUpload.contentType(ext: "png") == "image/png")
    #expect(ShotUpload.contentType(ext: "jpg") == "image/jpeg")
  }

  /// S3 出错时 XML 里的 Code → 一句话；改设置才好的给「打开设置」，连不上、服务器忙给「重试」
  @Test func failures() {
    let body = Data(
      "<?xml version=\"1.0\"?><Error><Code>SignatureDoesNotMatch</Code><Message>…</Message></Error>"
        .utf8)
    #expect(ShotUpload.errorCode(body) == "SignatureDoesNotMatch")
    #expect(ShotUpload.errorCode(Data("<html>nope</html>".utf8)) == nil)
    let signature = ShotUpload.Failure.rejected(status: 403, code: "SignatureDoesNotMatch")
    #expect(signature.needsSettings)
    #expect(!signature.message.isEmpty)
    #expect(!ShotUpload.Failure.rejected(status: 503, code: "SlowDown").needsSettings)
    #expect(!ShotUpload.Failure.rejected(status: 403, code: "RequestTimeTooSkewed").needsSettings)
    #expect(!ShotUpload.Failure.rejected(status: 400, code: "RequestTimeout").needsSettings)
    #expect(ShotUpload.Failure.rejected(status: 400, code: "InvalidArgument").needsSettings)
    #expect(!ShotUpload.Failure.network("连不上").needsSettings)
    #expect(ShotUpload.Failure.webdav(.unauthorized).needsSettings)
    #expect(!ShotUpload.Failure.webdav(.busy(retryAfter: nil)).needsSettings)
  }

  /// 偏好里的配置 → 传到哪；钥匙串里没有密钥时拼不出 Target（注入的取密钥函数，不碰真钥匙串；临时偏好域）
  @Test func destinationAndTarget() throws {
    let s3 = ShotUpload.S3(endpoint: "https://s3.example.com", bucket: "pics", accessKeyID: "AKID")
    let dav = ShotUpload.DAV(address: "https://dav.example.com/dav/", user: "me", folder: "图")
    let s3Data = try JSONEncoder().encode(s3)
    let davData = try JSONEncoder().encode(dav)
    #expect(ShotUpload.destination(.s3, s3: s3Data, dav: nil) == "pics · s3.example.com")
    #expect(ShotUpload.destination(.webdav, s3: s3Data, dav: davData) == "dav.example.com/dav/图")
    #expect(ShotUpload.destination(.webdav, s3: s3Data, dav: nil) == nil)
    #expect(ShotUpload.destination(.s3, s3: Data("bad".utf8), dav: nil) == nil)

    let suite = TestDefaults.name("kitty-test-upload")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    #expect(ShotUpload.service(defaults) == .s3)
    #expect(!ShotUpload.isConfigured(defaults))
    ShotUpload.store(s3, defaults)
    #expect(ShotUpload.s3(defaults) == s3)
    #expect(ShotUpload.isConfigured(defaults))
    #expect(ShotUpload.target(defaults, secret: { _ in nil }) == nil)
    let target = ShotUpload.target(defaults) { $0 == ShotUpload.s3SecretKey ? "secret" : nil }
    #expect(target?.host == "s3.example.com")
    defaults.set(ShotUpload.Service.webdav.rawValue, forKey: Prefs.shotUploadService)
    #expect(!ShotUpload.isConfigured(defaults))
    ShotUpload.store(dav, defaults)
    #expect(ShotUpload.target(defaults) { $0 == ShotUpload.davPasswordKey ? "pw" : nil } != nil)
    #expect(ShotUpload.LinkFormat.current(defaults) == .url)
  }
}
