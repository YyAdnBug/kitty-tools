// 0.6.0 真机日志查出来的（2026-12-12，REVIEW「0.6.0 真机反馈」之后那一节）：后台任务没人接的异常不算「意外退出」、crash-seen 按 UTC 比、
// 两个站的清单先回来一份以后再等另一个、取新的（GitCode 镜像停在旧版时不挡住 GitHub 的新版；规则和期望值 PLAN-v58 起照 mac
// UpdaterTests.newestManifestAcrossSites）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class RealDeviceLogTests
{
    private static UpdateOffer Offer(string version)
        => new(version, "https://github.com/YyAdnBug/kitty-tools/releases/tag/windows-v" + version,
            "https://github.com/YyAdnBug/kitty-tools/releases/download/windows-v" + version + "/a.zip",
            "https://github.com/YyAdnBug/kitty-tools/releases/download/windows-v" + version + "/a.zip.sha256",
            "a.zip", new string('0', 64), 1);

    /// <summary>真机那三份（stage: task）进程没退，不问；xaml / appdomain / initialize 的照问；没有 stage 那一行的（更旧的格式）当退了。</summary>
    [TestMethod]
    public void OnlyRecordsThatEndedTheProcessCount()
    {
        Assert.IsFalse(CrashLogText.EndedProcess("time: x\r\nstage: task\r\nversion: 0.6.0\r\nexception: System.NullReferenceException\r\nstack:\r\n"));
        Assert.IsTrue(CrashLogText.EndedProcess("time: x\nstage: xaml\nversion: 0.3.0.0\nexception: System.NullReferenceException\n"));
        Assert.IsTrue(CrashLogText.EndedProcess("stage: appdomain\nexception: System.InvalidOperationException\n"));
        Assert.IsTrue(CrashLogText.EndedProcess("exception: System.Exception\n"));
        Assert.IsTrue(CrashLogText.EndedProcess("stage: xaml\nmessage: stage: task\n"), "message 里像 stage 的那半行不算（要整行一样）");
    }

    /// <summary>crash-seen 记的是带时区的本地时刻：换成 UTC 再和文件的 LastWriteTimeUtc 比；旧文件、读不出来的都认。</summary>
    [TestMethod]
    public void SeenMarkerIsComparedInUtc()
    {
        var seen = CrashLogText.SeenUtc("2026-11-23T20:34:59.6518655+09:00");
        Assert.AreEqual(DateTimeKind.Utc, seen.Kind);
        Assert.AreEqual(new DateTime(2026, 11, 23, 11, 34, 59, DateTimeKind.Utc), seen.AddTicks(-(seen.Ticks % TimeSpan.TicksPerSecond)));
        // 东九区问过之后 3 小时的闪退（UTC 14:34）是新的；以前拿本地 20:34 和 UTC 14:34 比，当成旧的不问
        Assert.IsTrue(new DateTime(2026, 11, 23, 14, 34, 59, DateTimeKind.Utc) > seen);
        Assert.AreEqual(new DateTime(2026, 12, 1, 3, 0, 0, DateTimeKind.Utc), CrashLogText.SeenUtc("2026-12-01T03:00:00.0000000Z\r\n"));
        Assert.AreEqual(DateTime.MinValue, CrashLogText.SeenUtc(null));
        Assert.AreEqual(DateTime.MinValue, CrashLogText.SeenUtc("坏了"));
    }

    /// <summary>GitCode 马上回，GitHub 晚 50 毫秒回；github 是 null = GitHub 卡着，被取消了才完（那时叫 cancelled）。</summary>
    private static Task<(UpdateOffer? Offer, bool FromMirror)> Newest(
        string gitCode, string? github, TimeSpan grace, Action? cancelled = null)
        => UpdateReleases.FirstManifestAsync(
            async token =>
            {
                if (github is not null)
                {
                    await Task.Delay(50, token);
                    return Offer(github);
                }

                try
                {
                    await Task.Delay(Timeout.Infinite, token);
                }
                catch (OperationCanceledException)
                {
                    cancelled?.Invoke();
                }

                return null;
            },
            _ => Task.FromResult<UpdateOffer?>(Offer(gitCode)),
            grace);

    /// <summary>
    /// 头一份到了总要等一等另一个站，两份都到取版本号大的、一样新用先到的。不按秒数判断：晚到的只晚 50 毫秒、grace 给足。
    /// </summary>
    [TestMethod]
    public async Task NewestManifestAcrossSites()
    {
        var plenty = TimeSpan.FromMinutes(1);
        // 发版后 GitCode 还是上一版、先回，GitHub 的新版稍后到：用新的（先回来的那份比正在跑的新不新都一样等）
        var (newer, newerFromMirror) = await Newest("0.10.6", "0.11.0", plenty);
        Assert.AreEqual("0.11.0", newer!.Version);
        Assert.IsFalse(newerFromMirror);
        // 先到的那份更新：不被后到的旧版换掉
        var (kept, keptFromMirror) = await Newest("0.11.0", "0.10.6", plenty);
        Assert.AreEqual("0.11.0", kept!.Version);
        Assert.IsTrue(keptFromMirror);
        // 一样新：用先到的（记下的站照旧是先回的，国内记着 GitCode）
        var (same, sameFromMirror) = await Newest("0.11.0", "0.11.0", plenty);
        Assert.AreEqual("0.11.0", same!.Version);
        Assert.IsTrue(sameFromMirror);
    }

    /// <summary>GitHub 卡着（国内）：等过 grace 用 GitCode 那份，卡着的那个被取消。</summary>
    [TestMethod]
    public async Task SilentPrimaryFallsBackToMirrorAfterGrace()
    {
        var cancelled = new TaskCompletionSource();
        var (offer, fromMirror) = await Newest("0.9.0", null, TimeSpan.FromMilliseconds(100), () => cancelled.TrySetResult());
        Assert.AreEqual("0.9.0", offer!.Version);
        Assert.IsTrue(fromMirror);
        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }

    /// <summary>先回来的读不到（null、抛了）：等另一个，不限 grace；都读不到是 null；没有 mirror 时只问 primary。</summary>
    [TestMethod]
    public async Task MissingAnswersWaitForTheOther()
    {
        var (offer, fromMirror) = await UpdateReleases.FirstManifestAsync(
            async _ =>
            {
                await Task.Delay(150);
                return Offer("0.5.0");
            },
            _ => throw new HttpRequestException("坏了"),
            TimeSpan.FromMilliseconds(10));
        Assert.AreEqual("0.5.0", offer!.Version);
        Assert.IsFalse(fromMirror);

        var (none, noneFromMirror) = await UpdateReleases.FirstManifestAsync(
            _ => Task.FromResult<UpdateOffer?>(null), _ => Task.FromException<UpdateOffer?>(new TaskCanceledException()),
            TimeSpan.FromSeconds(1));
        Assert.IsNull(none);
        Assert.IsFalse(noneFromMirror);

        var (only, _) = await UpdateReleases.FirstManifestAsync(_ => Task.FromResult<UpdateOffer?>(Offer("0.6.0")), null,
            TimeSpan.FromSeconds(1));
        Assert.AreEqual("0.6.0", only!.Version);
    }
}
