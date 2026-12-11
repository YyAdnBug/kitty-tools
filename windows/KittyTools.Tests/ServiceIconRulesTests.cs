// 翻译服务的官网图标（PLAN-v41 复查 MD:106，Core ServiceIconRules）：期望值照 mac KittyToolsTests/TranslateTests.swift 的
// siteInference / cacheFileAndCorners 和 LinkPreviewTests 的 fetchesOnlyPublicHarmlessLinks（只取「公网」那一半）、parsesOpenGraphAndIcons。
// mac 的联网冒烟（liveSiteIcons）没有搬：真机手测。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ServiceIconRulesTests
{
    private static Uri? Ai(string baseUrl, string protocol = "openai")
        => ServiceIconRules.Site("ai", protocol, baseUrl, "我的服务");

    [TestMethod]
    public void RegistrableDomainDropsSubdomainsAndSkipsPrivateHosts()
    {
        Assert.AreEqual("deepseek.com", ServiceIconRules.RegistrableDomain("api.deepseek.com"));
        Assert.AreEqual("opencode.ai", ServiceIconRules.RegistrableDomain("opencode.ai"));
        Assert.AreEqual("example.com", ServiceIconRules.RegistrableDomain("API.Example.COM."));
        Assert.AreEqual("example.com.cn", ServiceIconRules.RegistrableDomain("llm.gw.example.com.cn"));
        foreach (var host in new[] { "localhost", "127.0.0.1", "8.8.8.8", "192.168.1.5", "nas", "box.local", "com.cn" })
        {
            Assert.IsNull(ServiceIconRules.RegistrableDomain(host), host);
        }
    }

    [TestMethod]
    public void SiteOnlyForServicesWithoutBuiltinLogo()
    {
        Assert.AreEqual("https://opencode.ai/", Ai("https://opencode.ai/zen/go")?.ToString());
        Assert.AreEqual("https://example.com/", Ai("api.llm.example.com/v1")?.ToString());
        // 内置表认得的（DeepSeek、通义的地址、本机 11434 = Ollama）不推断；IP、本机、内网、空地址不取
        foreach (var baseUrl in new[]
                 {
                     "https://api.deepseek.com/v1", "https://dashscope.aliyuncs.com/compatible-mode/v1",
                     "http://127.0.0.1:11434/v1", "http://192.168.1.5:8000/v1", "http://8.8.8.8/v1",
                     "http://localhost:1234/v1", string.Empty,
                 })
        {
            Assert.IsNull(Ai(baseUrl), baseUrl);
        }

        Assert.IsNull(ServiceIconRules.Site("zhipu", null, null, "智谱"));
        Assert.IsNull(ServiceIconRules.Site("ai", "azure", "https://x.openai.azure.com", "Azure OpenAI"));
        // 哔哩哔哩 Index 没有内置 logo，取官网 bilibili.com 的图标：和手动加的同地址 AI 服务是同一份缓存
        Assert.AreEqual("https://bilibili.com/", ServiceIconRules.Site("bilibili", null, null, "哔哩哔哩 Index")?.ToString());
        Assert.AreEqual("https://bilibili.com/", Ai("https://index-translate.bilibili.com/v1")?.ToString());
    }

    [TestMethod]
    public void OnlyPublicHttpIsFetched()
    {
        foreach (var link in new[]
                 {
                     "https://github.com/apple/swift", "https://8.8.8.8/", "https://cdn.example.com/a.png?Signature=x",
                     "https://opengraph.githubassets.com/7b3088f1e7c031be5fc601b914e7ee7da958299184067e56e2f7ba1f7f91e3a0/swiftlang/swift",
                 })
        {
            Assert.IsTrue(ServiceIconRules.IsPublicHttp(new Uri(link)), link);
        }

        foreach (var link in new[]
                 {
                     "ftp://example.com/a", "http://localhost:3000", "http://localhost.:80", "http://nas/",
                     "http://printer.local/", "https://jira.corp/browse/A-1", "http://192.168.1.1/", "http://10.0.0.8/",
                     "http://172.20.1.1/", "http://127.0.0.1:8080/", "http://169.254.1.1/", "http://100.64.0.1/",
                     "http://[::1]/", "http://[fd00::1]/", "http://0x7f.0.0.1/", "http://0177.0.0.1/",
                     "https://user:pass@example.com/",
                 })
        {
            Assert.IsFalse(ServiceIconRules.IsPublicHttp(new Uri(link)), link);
        }
    }

    [TestMethod]
    public void IconsPreferTouchIconsAndLargerSizes()
    {
        var page = new Uri("https://example.com/posts/1");
        const string html = """
            <html><head>
            <link rel="icon" href="/favicon.svg" type="image/svg+xml">
            <link rel="shortcut icon" href="/favicon-32.png">
            <link rel="apple-touch-icon" href="https://cdn.example.com/touch.png">
            </head><body><link rel="icon" href="/late.png"></body></html>
            """;
        // apple-touch-icon 优先，SVG 跳过，</head> 后面的不算
        CollectionAssert.AreEqual(
            new[] { "https://cdn.example.com/touch.png", "https://example.com/favicon-32.png" },
            ServiceIconRules.IconCandidates(html, page).Select(url => url.ToString()).ToArray());
        const string sized = """
            <link rel="icon" href="/a.ico"><link rel="icon" sizes="32x32" href="/32.png">
            <link rel="icon" sizes="16x16 192x192" href="/192.png">
            <link rel="apple-touch-icon" sizes="76x76" href="/76.png"><link rel="apple-touch-icon" sizes="180x180" href="/180.png">
            """;
        CollectionAssert.AreEqual(
            new[] { "/180.png", "/76.png", "/192.png", "/32.png", "/a.ico" },
            ServiceIconRules.IconCandidates(sized, page).Select(url => url.AbsolutePath).ToArray());
        Assert.AreEqual(0, ServiceIconRules.IconCandidates("<title>x</title>", page).Count);
    }

    [TestMethod]
    public void CacheFileAgeAndCorners()
    {
        Assert.AreEqual("opencode.ai.png", ServiceIconRules.FileName("opencode.ai"));
        var now = new DateTime(2026, 12, 11, 8, 0, 0, DateTimeKind.Utc);
        Assert.IsTrue(ServiceIconRules.NeedsRefresh(null, now));
        Assert.IsFalse(ServiceIconRules.NeedsRefresh(now.AddDays(-6.9), now));
        Assert.IsTrue(ServiceIconRules.NeedsRefresh(now.AddDays(-7), now));

        // 四角透明（只有图形）垫白底；四角都实（满版）裁圆角
        static byte[] Image(bool full)
        {
            var pixels = new byte[16 * 16 * 4];
            for (var y = 0; y < 16; y++)
            {
                for (var x = 0; x < 16; x++)
                {
                    if (full || (x is >= 4 and < 12 && y is >= 4 and < 12))
                    {
                        pixels[((y * 16) + x) * 4 + 3] = 255;
                    }
                }
            }

            return pixels;
        }

        Assert.IsTrue(ServiceIconRules.HasTransparentCorners(Image(false), 16, 16));
        Assert.IsFalse(ServiceIconRules.HasTransparentCorners(Image(true), 16, 16));
        Assert.IsTrue(ServiceIconRules.HasTransparentCorners(Array.Empty<byte>(), 16, 16));
    }
}
