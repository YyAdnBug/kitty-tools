// 翻译跟上 mac 0.12.0（PLAN-v49）：阿里云翻译的签名、回包、错误码、语言码、图标、同步和导出。
// 期望值照 mac ProviderSigningTests（官方文档示例、独立的 Python 实现）和 SettingsArchiveTests.aliyunServiceTravels，不是拿本实现算出来回填的。
using System.Text;
using System.Text.Json;
using KittyTools.Core;
using KittyTools.Core.Sync;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PlanV49TranslateTests
{
    /// <summary>阿里云 V3 签名文档「固定参数示例」（RunInstances，参数在查询串、正文为空）：Authorization 逐字对上（mac aliyunMatchesOfficialExample）。</summary>
    [TestMethod]
    public void AliyunMatchesOfficialExample()
    {
        Assert.AreEqual(
            "ACS3-HMAC-SHA256 Credential=YourAccessKeyId," +
            "SignedHeaders=host;x-acs-action;x-acs-content-sha256;x-acs-date;x-acs-signature-nonce;x-acs-version," +
            "Signature=06563a9e1b43f5dfe96b81484da74bceab24a1d853912eee15083a6f0f3283c0",
            AliyunTranslate.Authorization(
                "YourAccessKeyId",
                "YourAccessKeySecret",
                "ImageId=win2019_1809_x64_dtc_zh-cn_40G_alibase_20230811.vhd&RegionId=cn-shanghai",
                new Dictionary<string, string>
                {
                    ["host"] = "ecs.cn-shanghai.aliyuncs.com",
                    ["x-acs-action"] = "RunInstances",
                    ["x-acs-content-sha256"] = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855",
                    ["x-acs-date"] = "2023-10-26T10:22:32Z",
                    ["x-acs-signature-nonce"] = "3156853299f313e23d1673dc12e1703d",
                    ["x-acs-version"] = "2014-05-26",
                }));
    }

    /// <summary>机器翻译这次真发的头：参数在表单正文、content-type 也签（mac aliyunSignature）。</summary>
    [TestMethod]
    public void AliyunSignsWhatIsSent()
    {
        var body = AliyunTranslate.Body("Hello", null, "zh-Hans");
        Assert.AreEqual(
            "FormatType=text&Scene=general&SourceLanguage=auto&TargetLanguage=zh&SourceText=Hello", Encoding.UTF8.GetString(body));

        var headers = AliyunTranslate.Headers(
            "LTAIexample", "aliyunSecret", body, DateTimeOffset.FromUnixTimeSeconds(1_790_000_000), "3156853299f313e23d1673dc12e1703d");
        Assert.AreEqual("2026-09-21T14:13:20Z", headers["x-acs-date"]);
        Assert.AreEqual("69ed466d05668a53bfc7c326a99b8facc83b8711da998335a4241b36ffe2b939", headers["x-acs-content-sha256"]);
        Assert.AreEqual(
            "ACS3-HMAC-SHA256 Credential=LTAIexample,SignedHeaders=content-type;host;x-acs-action;" +
            "x-acs-content-sha256;x-acs-date;x-acs-signature-nonce;x-acs-version," +
            "Signature=6da1f1911d9daa65eb9098207b92b2cee6a3a3a20d853979c0e0c48953c744b2",
            headers["Authorization"]);
        // 发请求时 Content-Type 用的是同一个常量：签的和发的一字不差
        Assert.AreEqual(AliyunTranslate.ContentType, headers["content-type"]);
    }

    /// <summary>成功取 Data.Translated；网关的错（字符串 Code、HTTP 4xx）和机器翻译的错（5 位数 Code）分配置 / 服务（mac aliyunResponses）。</summary>
    [TestMethod]
    public void AliyunResponses()
    {
        var (text, none) = AliyunTranslate.Read(
            200, Json("""{"Code":200,"Message":"success","Data":{"Translated":"你好","WordCount":"5"}}"""));
        Assert.AreEqual("你好", text);
        Assert.IsNull(none);

        static AliyunTranslate.Problem Failure(int status, string json)
        {
            var (translated, problem) = AliyunTranslate.Read(status, Json(json));
            Assert.IsNull(translated);
            Assert.IsNotNull(problem);
            return problem;
        }

        Assert.AreEqual(
            new AliyunTranslate.Problem("阿里云的 AccessKey ID 不对或已停用", IsConfig: true),
            Failure(404, """{"Code":"InvalidAccessKeyId.NotFound","Message":"Specified access key is not found."}"""));
        Assert.IsTrue(Failure(400, """{"Code":"SignatureDoesNotMatch"}""").IsConfig);
        Assert.IsTrue(Failure(200, """{"Code":10010,"Message":"账号没有开通服务"}""").IsConfig);
        Assert.IsTrue(Failure(403, """{"Code":"Forbidden.RAM"}""").IsConfig);
        Assert.IsTrue(Failure(400, """{"Code":"InvalidRegionId"}""").IsConfig);
        // 欠费、限流、服务出错是服务类：唯一的服务时错误卡给「换一个免费服务」
        Assert.IsFalse(Failure(200, """{"Code":10013}""").IsConfig);
        Assert.AreEqual("请求太频繁，稍后再试", Failure(400, """{"Code":"Throttling.User"}""").Message);
        Assert.AreEqual("阿里云翻译不支持这个语言方向", Failure(200, """{"Code":10005}""").Message);
        Assert.AreEqual("原文超过这个服务的长度上限（5000 字）", Failure(200, """{"Code":10008}""").Message);
        Assert.AreEqual("阿里云翻译出错（错误码 502）", Failure(502, "{}").Message);
        Assert.AreEqual(
            "阿里云翻译出错（错误码 Unknown.Thing）：boom", Failure(400, """{"Code":"Unknown.Thing","Message":"boom"}""").Message);
        // 网关回的不是 JSON（5xx 的网页）：照状态码说
        Assert.AreEqual(
            new AliyunTranslate.Problem("阿里云翻译出错（错误码 503）", IsConfig: false), AliyunTranslate.Read(503, null).Error);
    }

    [TestMethod]
    public void AliyunLanguageCodes()
    {
        Assert.AreEqual("auto", AliyunTranslate.Code(null));
        Assert.AreEqual("zh", AliyunTranslate.Code("zh-Hans"));
        Assert.AreEqual("zh-tw", AliyunTranslate.Code("zh-Hant"));
        Assert.AreEqual("no", AliyunTranslate.Code("nb"));
        Assert.AreEqual("id", AliyunTranslate.Code("id"));
        Assert.AreEqual("el", AliyunTranslate.Code("el"));
        Assert.AreEqual("he", AliyunTranslate.Code("he"));
    }

    /// <summary>导出带它的两格密钥（账户名 aliyun.＜字段＞）、同步里一字不差地来回、不带密钥（mac aliyunServiceTravels）。</summary>
    [TestMethod]
    public void AliyunServiceTravels()
    {
        const string value = """{"id":"aliyun","isEnabled":false,"kind":"aliyun","name":"阿里云翻译"}""";
        var plan = ServiceSync.Plan(new Dictionary<string, string?> { ["aliyun"] = value }, Array.Empty<SyncService>(), out var failure);
        Assert.IsNull(failure);
        Assert.IsNotNull(plan);
        Assert.AreEqual(value, ServiceSync.Service(plan.Services.Single()));

        var services = new List<SettingsArchive.ArchiveService>
        {
            new() { Id = "aliyun", Kind = "aliyun", Name = "阿里云翻译", IsEnabled = false },
        };
        var secrets = new Dictionary<string, string>
        {
            ["aliyun.accessKeyId"] = "LTAI-明文",
            ["aliyun.accessKeySecret"] = "secret-明文",
        };
        var opened = ArchiveCrypto.Unseal(ArchiveCrypto.Seal(secrets, "correct horse 电池", services), "correct horse 电池", services);
        Assert.IsNotNull(opened);
        CollectionAssert.AreEquivalent(secrets.ToList(), opened.ToList());

        // mac 认得这个种类（导出给 mac 的文件里有它照样读得了）；要自己填密钥，不标「免费」；图标从官网取
        Assert.IsTrue(ArchiveMacCheck.ServiceKinds.Contains("aliyun"));
        Assert.IsFalse(TranslateSession.IsFreeKind("aliyun"));
        Assert.AreEqual("https://aliyun.com/", ServiceIconRules.Site("aliyun", null, null, "阿里云翻译")?.ToString());
    }

    /// <summary>讲解卡的喇叭只读第一行译文（mac SentenceExplainTests.explanationCardsReadOnlyTheTranslation，字符串照抄）。</summary>
    [TestMethod]
    public void ExplanationCardsReadOnlyTheTranslation()
    {
        var (_, entry) = SentenceExplain.Example(Lang.ZhHans);
        Assert.AreEqual("她刚坐下，电话就又响了。", SpeechText.ForCard(entry, wordStyle: false, explanation: true));
        // 模型常不空行，第一行译文后面直接接粗体标题
        Assert.AreEqual("委员会还没决定。",
            SpeechText.ForCard("委员会还没决定。\n**重点词汇**\n- yet 还", wordStyle: false, explanation: true));
        // 有的模型先写一行标题：跳过只有标题的行
        Assert.AreEqual("如果我早知道，就早走了。",
            SpeechText.ForCard("**译文**\n如果我早知道，**就**早走了。\n**重点词汇**", wordStyle: false, explanation: true));
        Assert.AreEqual("只有一段", SpeechText.ForCard("只有一段", wordStyle: false, explanation: true));
    }

    /// <summary>截图页里就地翻只认出一个词时改走浮窗（期望值照 mac singleWordsGoToThePanel）：查词关着时不改；句子照盖。</summary>
    [TestMethod]
    public void SingleWordsGoToThePanel()
    {
        Assert.IsTrue(WordLookup.PrefersPanel("serendipity", wordMode: true, dictionary: false));
        Assert.IsTrue(WordLookup.PrefersPanel("翻译", wordMode: true, dictionary: false));
        Assert.IsTrue(WordLookup.PrefersPanel("serendipity", wordMode: false, dictionary: true), "大模型不按词典回答，开着词典服务也算");
        Assert.IsFalse(WordLookup.PrefersPanel("Open the settings to choose a service.", wordMode: true, dictionary: true));
        Assert.IsFalse(WordLookup.PrefersPanel("Sign in", wordMode: true, dictionary: true), "没有系统词典，词组照盖");
        Assert.IsFalse(WordLookup.PrefersPanel("serendipity", wordMode: false, dictionary: false));
    }

    /// <summary>原文框一行起步、最多四行，字的上下各留 6（mac sourceBoxFitsItsText：空的 = 一行 + 12，很长 = 四行 + 12）。</summary>
    [TestMethod]
    public void SourceBoxIsOneToFourLines()
    {
        var (least, most) = TranslateSession.SourceHeights(20);
        Assert.AreEqual(20 + 12, least);
        // 多给的 1 是取整的余量：四行放得下、不出滚动条，第五行放不下
        Assert.AreEqual((4 * 20) + 12 + 1, most);
    }

    /// <summary>顶栏胶囊里的语言名：英文的简繁中文用短说法，别的、中文界面都是全称（mac Lang.shortTitle，字照 mac 英文表）。</summary>
    [TestMethod]
    public void LanguagePillsUseShortNames()
    {
        Assert.AreEqual("简体中文", Lang.ZhHans.ShortTitle());
        Assert.AreEqual("繁体中文", Lang.ZhHant.ShortTitle());
        L10n.Start(L10n.English, Array.Empty<string>());
        try
        {
            Assert.AreEqual("Chinese", Lang.ZhHans.ShortTitle());
            Assert.AreEqual("Trad. Chinese", Lang.ZhHant.ShortTitle());
            Assert.AreEqual("Simplified Chinese", Lang.ZhHans.DisplayTitle());
            Assert.AreEqual("Japanese", Lang.Ja.ShortTitle());
        }
        finally
        {
            L10n.Start(L10n.Chinese, Array.Empty<string>());
        }
    }

    private static JsonElement? Json(string text) => JsonDocument.Parse(text).RootElement;
}
