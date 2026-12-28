// 各家翻译接口的签名与语言码单测。期望值来自官方文档示例（百度、阿里云）或独立的 Python 实现（有道、火山、腾讯、阿里云），
// 不是拿本实现自己算的结果回填。

import Foundation
import Testing

@testable import KittyTools

struct ProviderSigningTests {
  @Test func baiduMatchesOfficialExample() {
    // 百度翻译开放平台文档示例：appid=2015063000000001, q=apple, salt=1435660288, 密钥=12345678
    #expect(
      Baidu.sign(appID: "2015063000000001", text: "apple", salt: "1435660288", secret: "12345678")
        == "f89f9594663708c1605f3d736d01d2d4")
  }

  @Test func youdaoTruncatesLongInput() {
    let text = "这是一段超过二十个字的中文文本，用来测试有道签名的截断规则是否正确"
    #expect(
      Youdao.sign(
        appKey: "app123", text: text, salt: "salt-789", time: "1790000000", secret: "secret456")
        == "460d2560f033e6e5421c6dac276a5eedff8ff116a18054c0a1fb7c0caddde8ab")
  }

  /// 长度按 UTF-16 数（对标排查 translate-A6）：\r\n 是 2 个，不是 1 个
  @Test func youdaoCountsUTF16() {
    let text = "0123456789\r\nabcdefghij"
    #expect(
      Youdao.sign(appKey: "k", text: text, salt: "s", time: "1", secret: "x")
        == Signing.sha256(Data("k012345678922abcdefghijs1x".utf8)))
    // 17 个字、但 21 个单元：也要截
    let hindi = String(repeating: "हिं", count: 7)
    #expect(hindi.count == 7 && hindi.utf16.count == 21)
    let input =
      String(decoding: Array(hindi.utf16).prefix(10), as: UTF16.self) + "21"
      + String(decoding: Array(hindi.utf16).suffix(10), as: UTF16.self)
    #expect(
      Youdao.sign(appKey: "k", text: hindi, salt: "s", time: "1", secret: "x")
        == Signing.sha256(Data("k\(input)s1x".utf8)))
  }

  @Test func volcengineSignature() {
    let headers = Volcengine.headers(
      accessKey: "AKLTexample", secretKey: "secretExample==",
      body: Data(#"{"TargetLanguage":"zh","TextList":["Hello"]}"#.utf8),
      date: Date(timeIntervalSince1970: 1_790_000_000))
    #expect(headers["X-Date"] == "20260921T141320Z")
    #expect(
      headers["Authorization"]
        == "HMAC-SHA256 Credential=AKLTexample/20260921/cn-north-1/translate/request, "
        + "SignedHeaders=content-type;host;x-content-sha256;x-date, "
        + "Signature=b4cb639f34c3dfde96cf8f999f0b73c489dfdd13ddb97c584ac223d61aaa9de7")
  }

  @Test func tencentSignature() {
    let headers = Tencent.headers(
      secretID: "AKIDexample", secretKey: "tencentSecret",
      body: Data(#"{"SourceText":"Hello","Source":"auto","Target":"zh","ProjectId":0}"#.utf8),
      timestamp: 1_790_000_000)
    #expect(
      headers["Authorization"]
        == "TC3-HMAC-SHA256 Credential=AKIDexample/2026-09-21/tmt/tc3_request, "
        + "SignedHeaders=content-type;host, "
        + "Signature=b2508c75f3a556c695d9ad2be875ee2c23d68274afc02489fe9ea255693d9403")
    #expect(headers["X-TC-Action"] == "TextTranslate" && headers["X-TC-Timestamp"] == "1790000000")
  }

  /// 阿里云 V3 签名文档「固定参数示例」（RunInstances，参数在查询串、正文为空）：Authorization 逐字对上
  @Test func aliyunMatchesOfficialExample() {
    let empty = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"
    let authorization = Aliyun.authorization(
      keyID: "YourAccessKeyId", keySecret: "YourAccessKeySecret",
      query: "ImageId=win2019_1809_x64_dtc_zh-cn_40G_alibase_20230811.vhd&RegionId=cn-shanghai",
      signed: [
        "host": "ecs.cn-shanghai.aliyuncs.com", "x-acs-action": "RunInstances",
        "x-acs-content-sha256": empty, "x-acs-date": "2023-10-26T10:22:32Z",
        "x-acs-signature-nonce": "3156853299f313e23d1673dc12e1703d", "x-acs-version": "2014-05-26",
      ])
    #expect(
      authorization
        == "ACS3-HMAC-SHA256 Credential=YourAccessKeyId,"
        + "SignedHeaders=host;x-acs-action;x-acs-content-sha256;x-acs-date;x-acs-signature-nonce;x-acs-version,"
        + "Signature=06563a9e1b43f5dfe96b81484da74bceab24a1d853912eee15083a6f0f3283c0")
  }

  /// 机器翻译这次真发的头（参数在表单正文、content-type 也签）：期望值是独立的 Python 实现算的
  @Test func aliyunSignature() {
    let body = Signing.form([
      ("FormatType", "text"), ("Scene", "general"), ("SourceLanguage", "auto"),
      ("TargetLanguage", "zh"), ("SourceText", "Hello"),
    ])
    #expect(
      String(decoding: body, as: UTF8.self)
        == "FormatType=text&Scene=general&SourceLanguage=auto&TargetLanguage=zh&SourceText=Hello")
    let headers = Aliyun.headers(
      keyID: "LTAIexample", keySecret: "aliyunSecret", body: body,
      date: Date(timeIntervalSince1970: 1_790_000_000), nonce: "3156853299f313e23d1673dc12e1703d")
    #expect(headers["x-acs-date"] == "2026-09-21T14:13:20Z")
    #expect(
      headers["x-acs-content-sha256"]
        == "69ed466d05668a53bfc7c326a99b8facc83b8711da998335a4241b36ffe2b939")
    #expect(
      headers["Authorization"]
        == "ACS3-HMAC-SHA256 Credential=LTAIexample,SignedHeaders=content-type;host;x-acs-action;"
        + "x-acs-content-sha256;x-acs-date;x-acs-signature-nonce;x-acs-version,"
        + "Signature=6da1f1911d9daa65eb9098207b92b2cee6a3a3a20d853979c0e0c48953c744b2")
  }

  /// 阿里云回来的 JSON：成功取 Data.Translated；网关的错（字符串 Code、HTTP 4xx）和机器翻译的错（5 位数 Code）分配置 / 服务
  @Test func aliyunResponses() throws {
    let ok: [String: Any] = [
      "Code": 200, "Message": "success", "Data": ["Translated": "你好", "WordCount": "5"],
    ]
    #expect(try Aliyun.translation(status: 200, ok) == "你好")
    func failure(_ status: Int, _ object: [String: Any]) -> TranslateError? {
      do {
        _ = try Aliyun.translation(status: status, object)
        return nil
      } catch { return error as? TranslateError }
    }
    let wrongKey = failure(
      404, ["Code": "InvalidAccessKeyId.NotFound", "Message": "Specified access key is not found."])
    #expect(wrongKey == .config("阿里云的 AccessKey ID 不对或已停用"))
    #expect(failure(400, ["Code": "SignatureDoesNotMatch"])?.kind == .config)
    #expect(failure(200, ["Code": 10010, "Message": "账号没有开通服务"])?.kind == .config)
    #expect(failure(403, ["Code": "Forbidden.RAM"])?.kind == .config)
    #expect(failure(400, ["Code": "InvalidRegionId"])?.kind == .config)
    // 欠费、限流、服务出错是服务类：唯一的服务时错误卡给「换一个免费服务」
    #expect(failure(200, ["Code": 10013])?.kind == .service)
    #expect(failure(400, ["Code": "Throttling.User"])?.message == "请求太频繁，稍后再试")
    #expect(failure(200, ["Code": 10005])?.message == "阿里云翻译不支持这个语言方向")
    #expect(failure(502, [:])?.message == "阿里云翻译出错（错误码 502）")
    #expect(
      failure(400, ["Code": "Unknown.Thing", "Message": "boom"])?.message
        == "阿里云翻译出错（错误码 Unknown.Thing）：boom")
  }

  @Test func languageCodes() {
    #expect(Baidu.code(nil) == "auto" && Baidu.code(.zhHant) == "cht" && Baidu.code(.ja) == "jp")
    #expect(Youdao.code(.zhHans) == "zh-CHS" && Youdao.code(.en) == "en")
    // DeepL：源只收基础码，目标要带变体（旧版共用一张映射，繁体丢失）
    #expect(DeepL.sourceCode(.zhHant) == "ZH" && DeepL.sourceCode(.pt) == "PT")
    #expect(DeepL.targetCode(.zhHant) == "ZH-HANT" && DeepL.targetCode(.en) == "EN-US")
    #expect(Microsoft.code(.zhHans) == "zh-Hans" && Tencent.code(.zhHant) == "zh-TW")
    #expect(Google.code(.zhHans) == "zh-CN" && Volcengine.code(.zhHant) == "zh-Hant")
    #expect(
      Aliyun.code(.zhHans) == "zh" && Aliyun.code(.zhHant) == "zh-tw" && Aliyun.code(.nb) == "no")
    #expect(Aliyun.code(.id) == "id" && Aliyun.code(.el) == "el" && Aliyun.code(.he) == "he")
    // X1 加的语言：百度用自己的三字母码，挪威语在百度 / 有道 / Google / 火山 / 腾讯叫 no、在微软 / DeepL 叫 nb
    #expect(Baidu.code(.vi) == "vie" && Baidu.code(.ar) == "ara" && Baidu.code(.nb) == "nor")
    #expect(Baidu.code(.th) == "th" && Baidu.code(.he) == "heb" && Baidu.code(.ms) == "may")
    #expect(Youdao.code(.nb) == "no" && Google.code(.nb) == "no" && Volcengine.code(.nb) == "no")
    #expect(
      Microsoft.code(.nb) == "nb" && DeepL.targetCode(.nb) == "NB" && Tencent.code(.vi) == "vi")
  }

  @Test func formEncodingEscapesReservedCharacters() {
    let body = String(decoding: Signing.form([("q", "a&b=c+d 中")]), as: UTF8.self)
    #expect(body == "q=a%26b%3Dc%2Bd%20%E4%B8%AD")
  }

  /// 服务列表只放加进来的（体检 B21）：从没存过时只有智谱（启用）；存过的原样用、删掉的内置服务不补回来，
  /// 「+」里列出没加的内置服务；删内置服务不碰钥匙串（加回来密钥还在）
  @Test func storeKeepsOnlyAddedServices() {
    #expect(TranslateServiceStore.defaults.map(\.id) == ["zhipu"])
    #expect(TranslateServiceStore.defaults.map(\.isEnabled) == [true])
    let ai = TranslateService.newAI()
    let store = TranslateServiceStore(services: [.builtin(.baidu), ai])
    #expect(store.services.map(\.id) == ["baidu", ai.id])  // 不再自动补齐 8 个内置
    // 11 个没加的内置（系统翻译只在 macOS 26 起列出来，2026-11-05；2026-11-27 加了哔哩哔哩 Index，2026-12-18 加了阿里云）
    #expect(
      store.missingBuiltins.count == (AppleTranslation.isAvailable ? 11 : 10)
        && !store.missingBuiltins.contains(.baidu))
    #expect(!store.missingBuiltins.contains(.ai))
    // 传进来的列表怎么改都不写用户的偏好（详情页的输入框会把绑定写一遍，曾经这样盖掉过 Dev 版的真实列表）
    let saved = UserDefaults.standard.data(forKey: "translateServices")
    store.services.removeAll()
    store.remove(ai.id)
    #expect(UserDefaults.standard.data(forKey: "translateServices") == saved)
  }

  /// 智谱两档免费纯文本模型（体检 A17）：旧的识图模型 glm-4.6v-flash 和不认识的值回落第一档
  @Test func zhipuModelsAreFreeTextModels() {
    #expect(TranslateService.zhipuModels == ["glm-4-flash", "glm-4.7-flash"])
    #expect(TranslateService.zhipuModel("glm-4.7-flash") == "glm-4.7-flash")
    #expect(TranslateService.zhipuModel("glm-4.6v-flash") == "glm-4-flash")
    #expect(TranslateService.zhipuModel(nil) == "glm-4-flash")
  }

  /// 「+ › AI 服务」的厂商预设（D15）：地址经 AIService.endpoint 补全成各家的对话接口，模型留空、默认关
  @Test func aiPresetsResolveEndpoints() throws {
    var endpoints: [String] = []
    for preset in TranslateService.aiPresets {
      let service = preset.make()
      #expect(service.kind == .ai && service.name == preset.name && !service.isEnabled)
      #expect(service.model == "")
      let url = AIService.endpoint(service.baseURL ?? "", service.aiProtocol ?? .openai)
      endpoints.append(try #require(url).absoluteString)
    }
    #expect(
      endpoints == [
        "https://api.openai.com/v1/chat/completions",
        "https://api.deepseek.com/v1/chat/completions",
        "https://dashscope.aliyuncs.com/compatible-mode/v1/chat/completions",
        "https://api.moonshot.cn/v1/chat/completions",
        "https://api.siliconflow.cn/v1/chat/completions",
        "https://openrouter.ai/api/v1/chat/completions",
        "https://api.trustedrouter.com/v1/chat/completions",
        "https://api.martllm.com/v1/chat/completions",
        "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions",
        "https://api.anthropic.com/v1/messages", "http://127.0.0.1:11434/v1/chat/completions",
      ])
    #expect(Set(TranslateService.aiPresets.map(\.id)).count == TranslateService.aiPresets.count)
  }

  /// 百度 / 有道的错误码译成中文（体检 B24）；密钥类是配置错误（橙色、去设置）
  @Test func providerErrorCodesAreReadable() {
    #expect(Baidu.error(code: "52003") == .config("App ID 或密钥不对"))
    #expect(
      Baidu.error(code: "54001").kind == .config && Baidu.error(code: "90107").kind == .config)
    #expect(Baidu.error(code: "54003").message == "请求太频繁，稍后再试")
    #expect(Baidu.error(code: "54003").kind == .service)
    #expect(Baidu.error(code: "58002").kind == .config)
    #expect(Baidu.error(code: "12345").message == "百度翻译出错（错误码 12345）")
    #expect(Youdao.error(code: "108") == .config("应用 ID 或应用密钥不对"))
    #expect(Youdao.error(code: "202").kind == .config && Youdao.error(code: "101").kind == .config)
    #expect(Youdao.error(code: "401").message == "有道翻译账户已欠费")
    #expect(Youdao.error(code: "999").message == "有道翻译出错（错误码 999）")
    // 缺密钥、HTTP 401 / 404 也是配置类；网络错误、5xx 不是
    #expect(TranslateError.config("x").kind == .config)
    #expect((HTTP.userFacing(URLError(.timedOut)) as? TranslateError)?.kind == .network)
  }
}
