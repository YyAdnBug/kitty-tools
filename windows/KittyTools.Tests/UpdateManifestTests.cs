// 更新清单 windows-update.json（PLAN-v18 L12，照 mac UpdaterTests 里清单那几条）：解析出这个架构的 zip、坏清单当读不到、
// 地址过不了白名单不认、403 / 429 认成限流；build-release.ps1、build-beta.ps1 写的文件名、键和 App 读的一样。
// PLAN-v58：构建号可选、测试版的清单（windows-beta.json）必须有。
using System.Runtime.CompilerServices;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class UpdateManifestTests
{
    private const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string Base = "https://github.com/YyAdnBug/kitty-tools/releases";

    private static string Manifest(string version = "0.2.0", string? x64Url = null, string sha = Hash, string page = Base + "/tag/windows-v0.2.0", long size = 1000, string extra = "")
        => $$"""
            {
              "version": "{{version}}",
              "page": "{{page}}",{{extra}}
              "x64": { "url": "{{x64Url ?? $"{Base}/download/windows-v{version}/KittyTools-{version}-windows-x64.zip"}}", "sha256": "{{sha}}", "size": {{size}} },
              "arm64": { "url": "{{Base}}/download/windows-v{{version}}/KittyTools-{{version}}-windows-arm64.zip", "sha256": "{{Hash}}", "size": 900 }
            }
            """;

    [TestMethod]
    public void Parse_TakesThisArchitecture()
    {
        var offer = UpdateManifest.Parse(Manifest(), "x64", UpdateTrust.IsAllowedDownloadUrl);
        Assert.IsNotNull(offer);
        Assert.AreEqual("0.2.0", offer.Version);
        Assert.AreEqual(Base + "/tag/windows-v0.2.0", offer.Page);
        Assert.AreEqual($"{Base}/download/windows-v0.2.0/KittyTools-0.2.0-windows-x64.zip", offer.ZipUrl);
        Assert.AreEqual(offer.ZipUrl + ".sha256", offer.HashUrl, "下载照旧核 zip 旁边的 .sha256");
        Assert.AreEqual("KittyTools-0.2.0-windows-x64.zip", offer.AssetName);
        Assert.AreEqual(1000, offer.Size);
        var arm = UpdateManifest.Parse(Manifest(), "arm64", UpdateTrust.IsAllowedDownloadUrl);
        Assert.AreEqual("KittyTools-0.2.0-windows-arm64.zip", arm?.AssetName);
        // 大写的哈希照认（统一成小写）
        Assert.AreEqual(Hash, UpdateManifest.Parse(Manifest(sha: Hash.ToUpperInvariant()), "x64", _ => true)?.Sha256);
    }

    [TestMethod]
    public void Parse_BadManifestIsUnreadable()
    {
        static UpdateOffer? Parse(string json, string arch = "x64") => UpdateManifest.Parse(json, arch, UpdateTrust.IsAllowedDownloadUrl);
        Assert.IsNull(Parse("not json"));
        Assert.IsNull(Parse("[]"));
        Assert.IsNull(Parse("{}"));
        Assert.IsNull(Parse(Manifest(version: "0.2.0-beta")), "版本号只有数字和点");
        Assert.IsNull(Parse(Manifest(sha: "abc")), "sha256 不是 64 位十六进制");
        Assert.IsNull(Parse(Manifest(page: "http://github.com/x")), "发布页要 https");
        Assert.IsNull(Parse(Manifest(size: 0)));
        Assert.IsNull(Parse(Manifest(x64Url: $"{Base}/download/windows-v0.2.0/KittyTools-0.2.0-windows-arm64.zip")), "名字和架构对不上");
        Assert.IsNull(Parse(Manifest(x64Url: "https://evil.example/KittyTools-0.2.0-windows-x64.zip")), "过不了白名单");
        Assert.IsNull(Parse(Manifest(x64Url: $"http://github.com/YyAdnBug/kitty-tools/releases/download/windows-v0.2.0/KittyTools-0.2.0-windows-x64.zip")));
        Assert.IsNull(Parse(Manifest(), "riscv"), "这个架构没有");
        Assert.IsNull(Parse("""{"version":"0.2.0","page":"https://github.com/x","x64":{"url":5}}"""));
    }

    [TestMethod]
    public void BuildNumberIsOptionalButBetaNeedsIt()
    {
        // 期望值照 mac parsesManifest 里构建号那几条：可选，一到三段数字的字符串才认、不对就当没有（这一版照样认）；测试版的清单必须有
        static UpdateOffer? Parse(string json, bool early = false)
            => UpdateManifest.Parse(json, "x64", UpdateTrust.IsAllowedDownloadUrl, beta: early);
        const string build = " \"build\": \"20261217.0630\",";
        var plain = Parse(Manifest())!;
        Assert.IsNull(plain.Build);
        Assert.IsFalse(plain.Beta);
        var built = Parse(Manifest(extra: build))!;
        Assert.AreEqual("20261217.0630", built.Build);
        Assert.AreEqual("0.2.0", UpdateFound.From(built).Name, "正式版只写版本号");
        foreach (var bad in new[] { "\"1.2.3.4\"", "\"abc\"", "\"\"", "20261217" })
        {
            var offer = Parse(Manifest(extra: $" \"build\": {bad},"));
            Assert.IsNotNull(offer, bad);
            Assert.IsNull(offer.Build, bad);
        }

        const string zip = Base + "/download/" + UpdateManifest.BetaTag + "/KittyTools-beta-windows-x64.zip";
        var beta = Parse(Manifest(x64Url: zip, extra: build), early: true)!;
        Assert.IsTrue(beta.Beta);
        Assert.AreEqual("0.2.0 (20261217.0630)", UpdateFound.From(beta).Name);
        Assert.AreEqual("KittyTools-beta-windows-x64.zip", beta.AssetName);
        Assert.IsNull(Parse(Manifest(x64Url: zip), early: true), "测试版没有构建号不认");
        // 两份清单的包名不一样，放错了文件的都不认
        Assert.IsNull(Parse(Manifest(extra: build), early: true));
        Assert.IsNull(Parse(Manifest(x64Url: zip, extra: build)));
    }

    [TestMethod]
    public void ManifestUrlIsAnAllowedDownload()
    {
        Assert.IsTrue(UpdateTrust.IsAllowedDownloadUrl(UpdateManifest.Url), "白名单本来就认 releases/download 下的地址");
        StringAssert.EndsWith(UpdateManifest.Url, "/releases/download/windows-update/windows-update.json");
        Assert.IsTrue(UpdateTrust.IsAllowedDownloadUrl(UpdateManifest.BetaUrl));
        StringAssert.EndsWith(UpdateManifest.BetaUrl, "/releases/download/windows-beta/windows-beta.json");
    }

    // GitCode 那份清单的签名（PLAN-gitcode）：mac 的 sign-manifest.swift selftest 用一把临时钥匙（CryptoKit P-256）签的测试向量，
    // 在 Mac 上已经用 openssl 交叉核对过；这里核 .NET 的 ECDsa 认 CryptoKit 写的 DER 签名和 SPKI 公钥。
    private const string TestKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE/CcmSn5GJI/lt+unzy63/pJvmpUULU0ZoVAzBmsQmm1VgClG193+88npTEb28CapygSKBo0Dp6NHu+G1t0jpXw==";
    private const string TestSample = "eyJ2ZXJzaW9uIjoiMC4zLjAiLCJwYWdlIjoiaHR0cHM6Ly9naXRjb2RlLmNvbS95eWFuZGJ1Zy9raXR0eS10b29scy9yZWxlYXNlcy93aW5kb3dzLXYwLjMuMCJ9";
    private const string TestSignature = "MEQCIBiMjQtYTEcsd0wNf60arM7MSP/pkDt3AxmM/5aZ1nzQAiBYDxIdNNixFz9dTzo9kM7p2L/YkTVDAKK6ZqaoWprV+w==";

    [TestMethod]
    public void VerifySignature_OnlyTheSignedBytes()
    {
        var sample = Convert.FromBase64String(TestSample);
        Assert.IsTrue(UpdateManifest.VerifySignature(sample, TestSignature, TestKey));
        Assert.IsTrue(UpdateManifest.VerifySignature(sample, TestSignature + "\n", TestKey), "sig 文件末尾的换行不算");
        var tampered = (byte[])sample.Clone();
        tampered[^2] ^= 1;
        Assert.IsFalse(UpdateManifest.VerifySignature(tampered, TestSignature, TestKey), "改了一个字节");
        Assert.IsFalse(UpdateManifest.VerifySignature(sample, null, TestKey));
        Assert.IsFalse(UpdateManifest.VerifySignature(sample, "不是 base64", TestKey));
        Assert.IsFalse(UpdateManifest.VerifySignature(sample, Convert.ToBase64String(new byte[70]), TestKey));
        Assert.IsFalse(UpdateManifest.VerifySignature(sample, TestSignature, ""), "没填公钥 = 一律不认");
        using var other = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
        Assert.IsFalse(
            UpdateManifest.VerifySignature(sample, TestSignature, Convert.ToBase64String(other.ExportSubjectPublicKeyInfo())),
            "别的钥匙");
        // 公钥末尾改一个字符：点不在曲线上，Windows 的 CNG 报 PlatformNotSupportedException（不是 CryptographicException）
        var broken = TestKey[..^4] + (TestKey[^4] == 'A' ? 'B' : 'A') + TestKey[^3..];
        Assert.IsFalse(UpdateManifest.VerifySignature(sample, TestSignature, broken), "公钥坏了");
    }

    [TestMethod]
    public void Parse_GitCodeManifest()
    {
        // publish-gitcode.sh 改写过地址的那份：zip 在 GitCode 上，白名单认
        const string gitcode = "https://gitcode.com/yyandbug/kitty-tools/releases";
        var json = Manifest(x64Url: $"{gitcode}/download/windows-v0.2.0/KittyTools-0.2.0-windows-x64.zip", page: gitcode + "/windows-v0.2.0");
        var offer = UpdateManifest.Parse(json, "x64", UpdateTrust.IsAllowedDownloadUrl);
        Assert.IsNotNull(offer);
        Assert.AreEqual(Hash, offer.Sha256);
        Assert.IsTrue(UpdateTrust.IsAllowedDownloadUrl(UpdateManifest.GitCodeUrl));
        Assert.IsTrue(UpdateTrust.IsAllowedDownloadUrl(UpdateManifest.GitCodeUrl + UpdateManifest.SignatureSuffix));
        Assert.AreEqual(UpdateManifest.GitCodeUrl, UpdateTrust.Mirror(UpdateManifest.Url));
    }

    [TestMethod]
    public void RateLimitStatuses()
    {
        Assert.IsTrue(UpdateManifest.IsRateLimited(403));
        Assert.IsTrue(UpdateManifest.IsRateLimited(429));
        Assert.IsFalse(UpdateManifest.IsRateLimited(404));
        Assert.IsFalse(UpdateManifest.IsRateLimited(500));
        StringAssert.Contains(UpdateManifest.RateLimitedText, "限流");
    }

    [TestMethod]
    public void BuildScriptWritesTheSameFile()
    {
        // 同 mac：打包脚本和 App 认同一个文件名、同样几个键。
        var script = File.ReadAllText(Path.Combine(WindowsRoot(), "build-release.ps1"));
        StringAssert.Contains(script, "'" + UpdateManifest.FileName + "'");
        StringAssert.Contains(script, "releases/download/" + UpdateManifest.ReleaseTag + "/" + UpdateManifest.FileName);
        foreach (var key in new[] { "version = $version", "page = ", "url = ", "sha256 = $hash", "size = " })
        {
            StringAssert.Contains(script, key);
        }

        // PLAN-v45 R243：这一版的摘要两个键，名字和 Parse 读的一样（同 mac manifestCarriesSummary 那一条）
        StringAssert.Contains(script, "$manifest['summary'] = [string]$entry.summary");
        StringAssert.Contains(script, "$manifest['summaryEn'] = [string]$entry.summaryEn");

        // 测试版频道（PLAN-v58，同 mac）：构建号写进包和清单，测试版的清单名、标签、包名两个脚本和 App 一样
        StringAssert.Contains(script, "$informational = \"$version+$BuildNumber\"");
        StringAssert.Contains(script, "$informational += '.beta'");
        StringAssert.Contains(script, "build = $BuildNumber");
        StringAssert.Contains(script, "\"$stem-windows-$($target.Label).zip\"");
        StringAssert.Contains(script, "$stem = 'KittyTools-beta'");
        Assert.AreEqual("KittyTools-beta-windows-arm64.zip", UpdateManifest.BetaAssetName("arm64"));
        var beta = File.ReadAllText(Path.Combine(WindowsRoot(), "build-beta.ps1"));
        StringAssert.Contains(beta, "\"KittyTools-beta-windows-$arch\"");
        foreach (var text in new[] { script, beta })
        {
            StringAssert.Contains(text, "$tag = '" + UpdateManifest.BetaTag + "'");
            StringAssert.Contains(text, "$manifestName = '" + UpdateManifest.BetaFileName + "'");
        }
    }

    [TestMethod]
    public void ManifestCarriesSummary()
    {
        // 期望值照 mac manifestCarriesSummary：中文界面读 summary、英文读 summaryEn（没有就不显示，不退回中文），只要第一句；
        // 老清单没有、类型不对、空的都只是没有摘要，那一版照样认
        string With(string extra) => Manifest().TrimEnd().TrimEnd('}') + extra + "}";
        var both = With(",\"summary\":\"截图历史能搜图里的字。还有别的。\",\"summaryEn\":\"Screenshot History can search text in images. And more.\"");
        Assert.AreEqual("截图历史能搜图里的字。", UpdateManifest.Parse(both, "x64", _ => true)?.Notes);
        Assert.AreEqual("Screenshot History can search text in images.", UpdateManifest.Parse(both, "x64", _ => true, english: true)?.Notes);
        var chineseOnly = With(",\"summary\":\"截图历史能搜图里的字。\"");
        Assert.IsNull(UpdateManifest.Parse(chineseOnly, "x64", _ => true, english: true)?.Notes);
        Assert.AreEqual("0.2.0", UpdateManifest.Parse(chineseOnly, "x64", _ => true, english: true)?.Version);
        foreach (var extra in new[] { "", ",\"summary\":42", ",\"summary\":[\"x\"]", ",\"summary\":\"   \"", ",\"summary\":null" })
        {
            var offer = UpdateManifest.Parse(With(extra), "x64", _ => true);
            Assert.IsNotNull(offer, extra);
            Assert.IsNull(offer.Notes, extra);
        }

        Assert.AreEqual("截图历史能搜图里的字。", UpdateFound.From(UpdateManifest.Parse(both, "x64", _ => true)!).Notes);
    }

    [TestMethod]
    public void NotesAreSanitized()
    {
        // 期望值照 mac notesAreSanitized
        Assert.IsNull(UpdateNotes.Notes(null));
        Assert.IsNull(UpdateNotes.Notes(" \n\t "));
        Assert.AreEqual("片段成了 单独的 功能。", UpdateNotes.Notes("片段成了\n单独的\u0007功能。新插件"));
        Assert.AreEqual("Kitty evil text", UpdateNotes.Notes("Kitty \u202Eevil\u200B text"));
        Assert.AreEqual("Needs Windows 10.0 or later.", UpdateNotes.Notes("Needs Windows 10.0 or later. Then more."));
        Assert.AreEqual("No full stop at all", UpdateNotes.Notes("No full stop at all"));
        Assert.AreEqual("Wow!", UpdateNotes.Notes("Wow! More"));
        Assert.AreEqual("👨\u200D👩\u200D👧 family", UpdateNotes.Notes("👨\u200D👩\u200D👧 family"), "零宽连接符留着");
        Assert.AreEqual("a\u0301\u0301\u0301b", UpdateNotes.Notes("a" + string.Concat(Enumerable.Repeat("\u0301", 1000)) + "b"), "组合附加符号最多留 3 个");
        Assert.AreEqual("e\u0301te\u0301", UpdateNotes.Notes("e\u0301te\u0301"));
        var longer = UpdateNotes.Notes(new string('长', 500))!;
        Assert.AreEqual(UpdateNotes.MaxNotes, new System.Globalization.StringInfo(longer).LengthInTextElements);
        Assert.IsTrue(longer.EndsWith('…'));
        Assert.AreEqual("短的", UpdateNotes.Brief("短的", 40));
        Assert.AreEqual(new string('字', 20) + "…", UpdateNotes.Brief(new string('字', 30), 40), "中文算两个");
        Assert.AreEqual(new string('a', 40) + "…", UpdateNotes.Brief(new string('a', 50), 40));
    }

    [TestMethod]
    public void DetailLeadsWithNotes()
    {
        // 同 mac availableDetailLeadsWithNotes：有句号接成两句（中文直接接、英文隔一个空格），截短了的用分号；没有摘要就是原来那句
        Assert.AreEqual("截图历史能搜图里的字。Kitty Tools 0.6.0 已发布", UpdateNotes.Detail("截图历史能搜图里的字。", "Kitty Tools 0.6.0 已发布"));
        Assert.AreEqual("Screenshot History can search text. Kitty Tools 0.6.0 is out", UpdateNotes.Detail("Screenshot History can search text.", "Kitty Tools 0.6.0 is out"));
        Assert.AreEqual("截图历史能搜图里的…；Kitty Tools 0.6.0 已发布", UpdateNotes.Detail("截图历史能搜图里的…", "Kitty Tools 0.6.0 已发布"));
        Assert.AreEqual("Kitty Tools 0.6.0 已发布", UpdateNotes.Detail(null, "Kitty Tools 0.6.0 已发布"));
        var detail = UpdateNotes.Detail(UpdateNotes.Notes(new string('长', 159) + "。"), "尾巴");
        Assert.IsTrue(detail.EndsWith("尾巴", StringComparison.Ordinal), "长摘要也放得下后面那句");
        Assert.IsTrue(detail[..^2].Sum(ch => ch < 128 ? 1 : 2) <= UpdateNotes.NoticeColumns + 4);
    }

    private static string WindowsRoot([CallerFilePath] string path = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, ".."));
}
