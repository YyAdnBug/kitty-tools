// PLAN-v35 D5 抢先体验：版本号认「-」后缀、发布列表连预发布一起挑（只认 windows-v*）、清单和列表取新的、查到一半拨了开关按新口径重查、
// 关着时预发布不算数、退出时装不装。期望值照搬 mac KittyToolsTests/UpdaterTests.swift 的 isNewer 那几条、earlyAccessAlsoPicksPrereleases、
// prereleasesDontCountWhenEarlyAccessIsOff（tag 换成 windows-v*、资产名换成 Windows 的 zip）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class UpdateEarlyAccessTests
{
    private const string Sha = "0000000000000000000000000000000000000000000000000000000000000000";

    private static string Entry(string tag, bool prerelease = false, bool draft = false, bool zip = true)
    {
        var version = tag.StartsWith(UpdateReleases.TagPrefix, StringComparison.Ordinal) ? tag[UpdateReleases.TagPrefix.Length..] : tag;
        var name = UpdateManifest.AssetName(version, "x64");
        var assets = zip
            ? $$"""[{"name":"{{name}}","browser_download_url":"https://github.com/YyAdnBug/kitty-tools/releases/download/{{tag}}/{{name}}"},{"name":"{{name}}.sha256","browser_download_url":"https://github.com/YyAdnBug/kitty-tools/releases/download/{{tag}}/{{name}}.sha256"}]"""
            : "[]";
        return $$"""{"tag_name":"{{tag}}","html_url":"https://github.com/YyAdnBug/kitty-tools/releases/tag/{{tag}}","draft":{{(draft ? "true" : "false")}},"prerelease":{{(prerelease ? "true" : "false")}},"assets":{{assets}}}""";
    }

    private static string List(params string[] entries) => "[" + string.Join(",", entries) + "]";

    private static readonly UpdateOffer Manifest = new(
        "0.6.0", "https://github.com/YyAdnBug/kitty-tools/releases/tag/windows-v0.6.0",
        "https://github.com/YyAdnBug/kitty-tools/releases/download/windows-v0.6.0/KittyTools-0.6.0-windows-x64.zip",
        "https://github.com/YyAdnBug/kitty-tools/releases/download/windows-v0.6.0/KittyTools-0.6.0-windows-x64.zip.sha256",
        "KittyTools-0.6.0-windows-x64.zip", Sha, 123);

    private static readonly string WithBeta = List(Entry("windows-v0.7.0-beta.1", prerelease: true), Entry("windows-v0.6.0"));

    private static bool Allowed(string url) => true;

    [TestMethod]
    public void IsNewerKnowsPrereleaseSuffixes()
    {
        Assert.IsTrue(UpdateReleases.IsNewer("0.1.10", "0.1.9"));
        Assert.IsTrue(UpdateReleases.IsNewer("0.2.0", "0.1.0"));
        Assert.IsTrue(UpdateReleases.IsNewer("1.0.0", "0.9.9"));
        Assert.IsFalse(UpdateReleases.IsNewer("0.1.0", "0.1.0"));
        Assert.IsFalse(UpdateReleases.IsNewer("0.1.0", "0.2.0"));
        // 同号正式版比预发布新；后缀按数字比；预发布比旧的正式版新、比新的正式版旧（mac 同一组）
        Assert.IsTrue(UpdateReleases.IsNewer("0.11.0", "0.11.0-beta.2"));
        Assert.IsFalse(UpdateReleases.IsNewer("0.11.0-beta.2", "0.11.0"));
        Assert.IsTrue(UpdateReleases.IsNewer("0.11.0-beta.10", "0.11.0-beta.9"));
        Assert.IsFalse(UpdateReleases.IsNewer("0.11.0-beta.1", "0.11.0-beta.1"));
        Assert.IsTrue(UpdateReleases.IsNewer("0.11.0-beta.1", "0.10.5"));
        Assert.IsFalse(UpdateReleases.IsNewer("0.10.5-beta.1", "0.11.0"));
        Assert.IsTrue(UpdateReleases.IsNewer("0.11.1", "0.11.0-rc.1"));
    }

    [TestMethod]
    public void RunningVersionKeepsTheSuffixButNotTheCommit()
    {
        Assert.AreEqual(new AppVersion("0.7.0", "20261217.0630"), UpdateReleases.Running("0.7.0+20261217.0630", "0.0.0"));
        Assert.AreEqual(new AppVersion("0.7.0", "20261217.0630", Beta: true), UpdateReleases.Running("0.7.0+20261217.0630.beta", "0.0.0"));
        Assert.AreEqual(new AppVersion("0.6.0"), UpdateReleases.Running("0.6.0+3f9a2c1", "0.0.0"));
        Assert.AreEqual(new AppVersion("0.6.0"), UpdateReleases.Running(null, "0.6.0"));
        Assert.AreEqual(new AppVersion("0.6.0"), UpdateReleases.Running("not a version", "0.6.0"));
        Assert.AreEqual("0.7.0", UpdateReleases.CoreOf("0.7.0-beta.1"));
        Assert.AreEqual("0.7.0", UpdateReleases.CoreOf("0.7.0"));
    }

    [TestMethod]
    public void ListPicksPrereleasesOnlyWhenAsked()
    {
        // 预发布只在要的时候收，收进来的带着标记；资产按这台架构找
        var stable = UpdateReleases.Pick(WithBeta, "x64", prereleases: false, Allowed)!;
        Assert.AreEqual("0.6.0", stable.Version);
        Assert.IsFalse(stable.Prerelease);
        var beta = UpdateReleases.Pick(WithBeta, "x64", prereleases: true, Allowed)!;
        Assert.AreEqual("0.7.0-beta.1", beta.Version);
        Assert.IsTrue(beta.Prerelease);
        Assert.AreEqual("KittyTools-0.7.0-beta.1-windows-x64.zip", beta.AssetName);
        StringAssert.EndsWith(beta.HashUrl, ".zip.sha256");
        Assert.IsNull(beta.Sha256);
        Assert.IsNull(UpdateManifest.Parse("""{"version":"0.7.0-beta.1"}""", "x64", Allowed), "清单不收带后缀的版本号（预发布只从列表来）");

        // 只认 windows-v*：mac 的预发布、挂清单的固定预发布、草稿都不算
        var mixed = List(
            Entry("macos-v0.11.0-beta.1", prerelease: true), Entry("windows-update", prerelease: true),
            Entry("windows-v0.9.0", draft: true), Entry("windows-v0.6.0"));
        Assert.AreEqual("0.6.0", UpdateReleases.Pick(mixed, "x64", prereleases: true, Allowed)!.Version);
        // 白名单过不了的资产不收（版本照样报，点「更新」时去发布页）
        var untrusted = UpdateReleases.Pick(List(Entry("windows-v0.6.0")), "x64", prereleases: false, _ => false)!;
        Assert.IsNull(untrusted.ZipUrl);
        Assert.IsNull(UpdateReleases.Pick("[]", "x64", prereleases: true, Allowed));
        Assert.ThrowsExactly<InvalidOperationException>(() => UpdateReleases.Pick("{}", "x64", prereleases: true, Allowed));
    }

    private sealed class Offline : Exception
    {
    }

    private static async Task<(UpdateFound? Found, bool AskedList)> Latest(bool early, UpdateOffer? manifest, Func<string>? list)
    {
        var asked = false;
        var found = await UpdateReleases.LatestAsync(
            early,
            () => Task.FromResult(manifest),
            () =>
            {
                asked = true;
                return list is null ? throw new Offline() : Task.FromResult(list());
            },
            "x64",
            Allowed);
        return (found, asked);
    }

    [TestMethod]
    public async Task EarlyAccessAlsoPicksPrereleases()
    {
        // 开着：预发布 0.7.0-beta.1 比清单的 0.6.0 新
        var (beta, asked) = await Latest(true, Manifest, () => WithBeta);
        Assert.IsTrue(asked);
        Assert.AreEqual("0.7.0-beta.1", beta!.Version);
        Assert.IsNull(beta.Sha256);
        Assert.IsTrue(beta.Prerelease);
        // 关着：一个字不变（读到清单就不问列表；没清单时列表里的预发布跳过）
        var (stable, askedOff) = await Latest(false, Manifest, () => WithBeta);
        Assert.IsFalse(askedOff);
        Assert.AreEqual(Sha, stable!.Sha256);
        Assert.IsTrue(stable.FromManifest);
        Assert.AreEqual("0.6.0", (await Latest(false, null, () => WithBeta)).Found!.Version);
        // 开着、预发布比正式版旧（转正之后列表里还挂着的旧预发布）：用清单那份
        var oldBeta = List(Entry("windows-v0.6.0-beta.1", prerelease: true));
        Assert.AreEqual(Sha, (await Latest(true, Manifest, () => oldBeta)).Found!.Sha256);
        // 开着、列表连不上 / 解不出来：用清单那份；清单也没有才报错
        Assert.AreEqual("0.6.0", (await Latest(true, Manifest, null)).Found!.Version);
        Assert.AreEqual("0.6.0", (await Latest(true, Manifest, () => "{}")).Found!.Version);
        Assert.AreEqual("0.6.0", (await Latest(true, Manifest, () => "not json")).Found!.Version);
        await Assert.ThrowsExactlyAsync<Offline>(() => Latest(true, null, null));
        Assert.AreEqual("0.7.0-beta.1", (await Latest(true, null, () => WithBeta)).Found!.Version);
    }

    [TestMethod]
    public async Task SwitchingWhileCheckingChecksAgain()
    {
        // 开着查到一半关掉 → 按关着的口径再查一次，结果是正式版，列表只问了第一轮那一次
        var early = true;
        var listCalls = 0;
        var (found, endedEarly) = await UpdateReleases.SettledAsync(() => early, value => UpdateReleases.LatestAsync(
            value,
            () => Task.FromResult<UpdateOffer?>(Manifest),
            () =>
            {
                listCalls++;
                early = !early;
                return Task.FromResult(WithBeta);
            },
            "x64",
            Allowed));
        Assert.AreEqual("0.6.0", found!.Version);
        Assert.IsFalse(endedEarly);
        Assert.AreEqual(1, listCalls);
        // 没拨：一轮就完
        var rounds = 0;
        var (plain, endedPlain) = await UpdateReleases.SettledAsync(() => false, _ =>
        {
            rounds++;
            return Task.FromResult<UpdateFound?>(UpdateFound.From(Manifest));
        });
        Assert.AreEqual("0.6.0", plain!.Version);
        Assert.IsFalse(endedPlain);
        Assert.AreEqual(1, rounds);
    }

    [TestMethod]
    public void PrereleasesDontCountWhenEarlyAccessIsOff()
    {
        Assert.IsFalse(UpdateReleases.Counts(prerelease: true, earlyAccess: false));
        Assert.IsTrue(UpdateReleases.Counts(prerelease: true, earlyAccess: true));
        Assert.IsTrue(UpdateReleases.Counts(prerelease: false, earlyAccess: false));

        static bool Installs(string ready, bool prerelease, bool early, bool onQuit = true, string? skipped = null, string? available = null)
            => UpdateReleases.InstallsPrepared(ready, prerelease, available ?? ready, skipped, onQuit, early);

        Assert.IsFalse(Installs("0.7.0-beta.1", prerelease: true, early: false));
        Assert.IsTrue(Installs("0.7.0-beta.1", prerelease: true, early: true));
        Assert.IsTrue(Installs("0.6.0", prerelease: false, early: false));
        Assert.IsFalse(Installs("0.6.0", prerelease: false, early: false, onQuit: false));
        Assert.IsFalse(Installs("0.6.0", prerelease: false, early: false, skipped: "0.6.0"));
        // 下好的不是眼下发现的那一版（又出了更新的）：不装
        Assert.IsFalse(Installs("0.7.0-beta.1", prerelease: true, early: true, available: "0.6.0"));
        Assert.IsFalse(UpdateReleases.InstallsPrepared(null, false, "0.6.0", null, true, true));
    }
}
