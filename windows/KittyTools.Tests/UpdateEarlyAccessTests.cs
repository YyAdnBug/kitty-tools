// PLAN-v58 测试版频道（抢先体验）：新旧按「版本号，一样再比构建号」、正在跑的是哪一版从 ProductVersion 读、发布列表里的预发布一律跳过、
// 开着时另问测试版的清单和正式版那份取新的、查到一半拨了开关按新口径重查、关着时测试版不算数、退出时装不装、隔多久查一次。
// 期望值照抄 mac KittyToolsTests/UpdaterTests.swift 的 comparesVersionsNumerically、earlyAccessAlsoReadsBetaManifest、
// checksMoreOftenWithEarlyAccess、prereleasesDontCountWhenEarlyAccessIsOff（标签换成 windows-beta，包名换成 Windows 的 zip）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class UpdateEarlyAccessTests
{
    private const string Sha = "0000000000000000000000000000000000000000000000000000000000000000";
    private const string Releases = "https://github.com/YyAdnBug/kitty-tools/releases/";

    /// <summary>发布列表里的一条。</summary>
    private static string Entry(string tag, bool prerelease = false, bool draft = false)
    {
        var version = tag.StartsWith(UpdateReleases.TagPrefix, StringComparison.Ordinal) ? tag[UpdateReleases.TagPrefix.Length..] : tag;
        var name = UpdateManifest.AssetName(version, "x64");
        var assets = $$"""[{"name":"{{name}}","browser_download_url":"{{Releases}}download/{{tag}}/{{name}}"},{"name":"{{name}}.sha256","browser_download_url":"{{Releases}}download/{{tag}}/{{name}}.sha256"}]""";
        return $$"""{"tag_name":"{{tag}}","html_url":"{{Releases}}tag/{{tag}}","draft":{{(draft ? "true" : "false")}},"prerelease":{{(prerelease ? "true" : "false")}},"assets":{{assets}}}""";
    }

    private static string List(params string[] entries) => "[" + string.Join(",", entries) + "]";

    /// <summary>一份清单读出来的样子（beta：测试版那份）；认不出是 null。</summary>
    private static UpdateOffer? Offer(string version, string? build, bool beta = false)
    {
        var tag = beta ? UpdateManifest.BetaTag : UpdateReleases.TagPrefix + version;
        var name = beta ? UpdateManifest.BetaAssetName("x64") : UpdateManifest.AssetName(version, "x64");
        var extra = build is null ? string.Empty : ",\"build\":\"" + build + "\"";
        return UpdateManifest.Parse(
            $$"""{"x64":{"url":"{{Releases}}download/{{tag}}/{{name}}","sha256":"{{Sha}}","size":1},"version":"{{version}}"{{extra}},"page":"{{Releases}}tag/{{tag}}"}""",
            "x64", UpdateTrust.IsAllowedDownloadUrl, beta: beta);
    }

    private static UpdateFound Found(string version, bool prerelease, string? build = null)
        => new(version, null, null, null, null, null, prerelease, FromManifest: true, Build: build);

    [TestMethod]
    public void ComparesVersionThenBuild()
    {
        static bool Newer(string version, string? build, string current, string? currentBuild)
            => UpdateReleases.IsNewer(version, build, current, currentBuild);

        Assert.IsTrue(Newer("0.1.10", null, "0.1.9", null));
        Assert.IsTrue(Newer("0.2.0", null, "0.1.0", null));
        Assert.IsTrue(Newer("1.0.0", null, "0.9.9", null));
        Assert.IsFalse(Newer("0.1.0", null, "0.1.0", null));
        Assert.IsFalse(Newer("0.1.0", null, "0.2.0", null));
        // 构建号：先比版本号，一样才比它；哪边没有就当一样（老清单、API 那条路、自己编的）
        Assert.IsTrue(Newer("0.12.0", "20261217.0930", "0.12.0", "20261217.0630"));
        Assert.IsFalse(Newer("0.12.0", "20261217.0630", "0.12.0", "20261217.0630"));
        Assert.IsTrue(Newer("0.12.0", "20261218.0005", "0.12.0", "20261217.2355"));
        Assert.IsTrue(Newer("0.12.0", "20261217.0630", "0.12.0", "1"));
        Assert.IsFalse(Newer("0.11.1", "20261220.0000", "0.12.0", "1"));
        Assert.IsTrue(Newer("0.12.1", "1", "0.12.0", "20261220.0000"));
        Assert.IsFalse(Newer("0.12.0", "20261217.0630", "0.12.0", null));
        Assert.IsFalse(Newer("0.12.0", null, "0.12.0", "20261217.0630"));
    }

    [TestMethod]
    public void RunningVersionReadsBuildAndChannel()
    {
        Assert.AreEqual(new AppVersion("0.7.0", "20261217.0630"), UpdateReleases.Running("0.7.0+20261217.0630", "0.0.0"));
        Assert.AreEqual(new AppVersion("0.7.0", "20261217.0630", Beta: true), UpdateReleases.Running("0.7.0+20261217.0630.beta", "0.0.0"));
        // 0.6.0 及以前、自己编的：「+」后面是提交号，没有构建号
        Assert.AreEqual(new AppVersion("0.6.0"), UpdateReleases.Running("0.6.0+3f9a2c1", "0.0.0"));
        Assert.AreEqual(new AppVersion("0.6.0"), UpdateReleases.Running(null, "0.6.0"));
        Assert.AreEqual(new AppVersion("0.6.0"), UpdateReleases.Running("not a version", "0.6.0"));
        // 界面上怎么写：正式版只写版本号，测试版带构建号
        Assert.AreEqual("0.7.0", new AppVersion("0.7.0", "20261217.0630").Name);
        Assert.AreEqual("0.7.0 (20261217.0630)", new AppVersion("0.7.0", "20261217.0630", Beta: true).Name);
    }

    [TestMethod]
    public void ListSkipsPrereleases()
    {
        // 只认 windows-v* 的正式版：mac 的、挂清单的固定预发布、测试版那个 release、旧式的预发布、草稿都不算；版本号最大的那个，资产按这台架构找
        var found = UpdateReleases.Pick(
            List(
                Entry("windows-beta", prerelease: true), Entry("windows-update", prerelease: true), Entry("windows-v0.9.0", prerelease: true),
                Entry("windows-v0.8.0", draft: true), Entry("windows-v0.7.0-beta.1"), Entry("macos-v0.12.0"), Entry("windows-v0.5.0"),
                Entry("windows-v0.6.0"), Entry("windows-v0.4.0")),
            "x64", UpdateTrust.IsAllowedDownloadUrl)!;
        Assert.AreEqual("0.6.0", found.Version);
        Assert.IsFalse(found.Prerelease);
        Assert.AreEqual("KittyTools-0.6.0-windows-x64.zip", found.AssetName);
        StringAssert.EndsWith(found.HashUrl, ".zip.sha256");
        Assert.IsNull(found.Sha256);
        Assert.IsNull(found.Build);
        Assert.IsNull(UpdateReleases.Pick(List(Entry("windows-v0.13.0", prerelease: true)), "x64", UpdateTrust.IsAllowedDownloadUrl));
        // 白名单过不了的资产不收（版本照样报，点「更新」时去发布页）
        var untrusted = UpdateReleases.Pick(List(Entry("windows-v0.6.0")), "x64", _ => false)!;
        Assert.IsNull(untrusted.ZipUrl);
        Assert.IsNull(untrusted.Plan);
        Assert.IsNull(UpdateReleases.Pick("[]", "x64", _ => true));
        Assert.ThrowsExactly<InvalidOperationException>(() => UpdateReleases.Pick("{}", "x64", _ => true));
    }

    private sealed class Offline : Exception
    {
    }

    /// <summary>stable / beta：两份清单怎么答（null = 没问到、认不出）；发布列表一律连不上。另给回问没问测试版的清单。</summary>
    private static async Task<(UpdateFound? Found, bool AskedBeta)> Latest(bool early, UpdateOffer? stable, UpdateOffer? beta)
    {
        var asked = false;
        var found = await UpdateReleases.LatestAsync(
            early,
            () => Task.FromResult(stable),
            () =>
            {
                asked = true;
                return Task.FromResult(beta);
            },
            () => throw new Offline(),
            "x64",
            UpdateTrust.IsAllowedDownloadUrl);
        return (found, asked);
    }

    [TestMethod]
    public async Task EarlyAccessAlsoReadsBetaManifest()
    {
        var stable = Offer("0.12.0", "20261220.0100");
        // 开着：测试版比正式版新（版本号大，或者同号、构建号大）就用测试版
        var newer = Offer("0.12.1", "20261221.0300", beta: true);
        var (beta, asked) = await Latest(true, stable, newer);
        Assert.IsTrue(asked);
        Assert.IsTrue(beta!.Prerelease);
        Assert.AreEqual("0.12.1 (20261221.0300)", beta.Name);
        Assert.AreEqual(Sha, beta.Sha256);
        Assert.IsTrue((await Latest(true, stable, Offer("0.12.0", "20261221.0300", beta: true))).Found!.Prerelease);
        // 下载、核对用的：固定名字的包，连构建号一起核
        Assert.AreEqual("KittyTools-beta-windows-x64.zip", beta.Plan!.AssetName);
        Assert.AreEqual("20261221.0300", beta.Plan.Build);
        // 同号的正式版后打包（构建号大）：用正式版
        var (back, _) = await Latest(true, stable, Offer("0.12.0", "20261219.2300", beta: true));
        Assert.IsFalse(back!.Prerelease);
        Assert.AreEqual("0.12.0", back.Name);
        // 测试版清单没问到 / 认不出（没有构建号）：用正式版
        Assert.IsNull(Offer("0.13.0", null, beta: true));
        Assert.IsFalse((await Latest(true, stable, null)).Found!.Prerelease);
        // 正式版那头一个都没问到（清单没有、API 也不成）：有测试版就用它，没有照旧报错
        Assert.IsTrue((await Latest(true, null, newer)).Found!.Prerelease);
        await Assert.ThrowsExactlyAsync<Offline>(() => Latest(true, null, null));
        // 关着：不问测试版的清单
        var (plain, askedOff) = await Latest(false, stable, newer);
        Assert.IsFalse(askedOff);
        Assert.AreEqual("0.12.0", plain!.Version);
        Assert.IsFalse(plain.Prerelease);
    }

    [TestMethod]
    public async Task SwitchingWhileCheckingChecksAgain()
    {
        // 开着查到一半关掉 → 这次的结果不算，按关着的口径再查：正式版，测试版清单只问了第一轮那一次
        var early = true;
        var betaCalls = 0;
        var (found, endedEarly) = await UpdateReleases.SettledAsync(() => early, value => UpdateReleases.LatestAsync(
            value,
            () => Task.FromResult(Offer("0.12.0", "20261220.0100")),
            () =>
            {
                betaCalls++;
                early = false;
                return Task.FromResult(Offer("0.12.1", "20261221.0300", beta: true));
            },
            () => throw new Offline(),
            "x64",
            UpdateTrust.IsAllowedDownloadUrl));
        Assert.IsFalse(found!.Prerelease);
        Assert.IsFalse(endedEarly);
        Assert.AreEqual(1, betaCalls);
        // 没拨：一轮就完
        var rounds = 0;
        var (plain, endedPlain) = await UpdateReleases.SettledAsync(() => false, _ =>
        {
            rounds++;
            return Task.FromResult<UpdateFound?>(Found("0.6.0", false));
        });
        Assert.AreEqual("0.6.0", plain!.Version);
        Assert.IsFalse(endedPlain);
        Assert.AreEqual(1, rounds);
    }

    [TestMethod]
    public void ChecksMoreOftenWithEarlyAccess()
    {
        Assert.AreEqual(TimeSpan.FromSeconds(86_400), UpdateReleases.Interval(earlyAccess: false));
        Assert.AreEqual(TimeSpan.FromSeconds(14_400), UpdateReleases.Interval(earlyAccess: true));
    }

    [TestMethod]
    public void PrereleasesDontCountWhenEarlyAccessIsOff()
    {
        Assert.IsFalse(UpdateReleases.Counts(prerelease: true, earlyAccess: false));
        Assert.IsTrue(UpdateReleases.Counts(prerelease: true, earlyAccess: true));
        Assert.IsTrue(UpdateReleases.Counts(prerelease: false, earlyAccess: false));

        static bool Installs(UpdateFound ready, bool early, bool onQuit = true, string? skipped = null, string? available = null)
            => UpdateReleases.InstallsPrepared(ready, available ?? ready.Name, skipped, onQuit, early);

        var beta = Found("0.11.0", prerelease: true);
        var stable = Found("0.10.5", prerelease: false);
        Assert.IsFalse(Installs(beta, early: false));
        Assert.IsTrue(Installs(beta, early: true));
        Assert.IsTrue(Installs(stable, early: false));
        Assert.IsFalse(Installs(stable, early: false, onQuit: false));
        Assert.IsFalse(Installs(stable, early: false, skipped: "0.10.5"));
        // 下好的不是眼下发现的那一版（又出了更新的）：不装
        Assert.IsFalse(Installs(beta, early: true, available: "0.10.5"));
        Assert.IsFalse(UpdateReleases.InstallsPrepared(null, "0.10.5", null, true, true));

        // 测试版按带构建号的名字认：同号的两版不是同一个包，跳过一版不连累下一版
        var first = Found("0.12.0", prerelease: true, "20261217.0630");
        var second = Found("0.12.0", prerelease: true, "20261217.0930");
        Assert.AreEqual("0.12.0 (20261217.0630)", first.Name);
        Assert.AreNotEqual(first.Name, second.Name);
        Assert.IsTrue(UpdateReleases.IsNewer(second, first));
        Assert.IsFalse(Installs(first, early: true, skipped: "0.12.0 (20261217.0630)"));
        Assert.IsTrue(Installs(second, early: true, skipped: "0.12.0 (20261217.0630)"));
    }
}
