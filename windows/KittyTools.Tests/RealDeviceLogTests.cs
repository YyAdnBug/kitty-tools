// 0.6.0 真机日志查出来的（2026-12-12，REVIEW「0.6.0 真机反馈」之后那一节）：后台任务没人接的异常不算「意外退出」、crash-seen 按 UTC 比、
// 两个站的清单先回来的那份不比这一版新时再等另一个（GitCode 镜像停在旧版时不挡住 GitHub 的新版）。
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

    /// <summary>真机：GitCode 先回 0.4.0、正在跑 0.5.0，GitHub 晚一点回 0.6.0 → 用 GitHub 的那份，不说「已是最新」。</summary>
    [TestMethod]
    public async Task StaleMirrorDoesNotHideNewerPrimary()
    {
        var primary = new TaskCompletionSource<UpdateOffer?>();
        var task = UpdateReleases.FirstManifestAsync(_ => primary.Task, _ => Task.FromResult<UpdateOffer?>(Offer("0.4.0")), "0.5.0",
            TimeSpan.FromSeconds(30));
        await Task.Delay(50);
        Assert.IsFalse(task.IsCompleted, "手上那份不比这一版新：还在等另一个");
        primary.SetResult(Offer("0.6.0"));
        var (offer, fromMirror) = await task;
        Assert.AreEqual("0.6.0", offer!.Version);
        Assert.IsFalse(fromMirror);
    }

    /// <summary>另一个在 grace 里一直不回（国内打不开 GitHub）：到点用手上那份，另一个被取消。</summary>
    [TestMethod]
    public async Task SilentPrimaryFallsBackToMirrorAfterGrace()
    {
        var cancelled = false;
        var (offer, fromMirror) = await UpdateReleases.FirstManifestAsync(
            async token =>
            {
                try
                {
                    await Task.Delay(Timeout.Infinite, token);
                }
                catch (OperationCanceledException)
                {
                    cancelled = true;
                }

                return null;
            },
            _ => Task.FromResult<UpdateOffer?>(Offer("0.5.0")),
            "0.5.0",
            TimeSpan.FromMilliseconds(100));
        Assert.AreEqual("0.5.0", offer!.Version);
        Assert.IsTrue(fromMirror);
        await Task.Delay(50);
        Assert.IsTrue(cancelled);
    }

    /// <summary>先回来的就比这一版新：当场用它、不等另一个；另一个先回来但比它旧也不改。</summary>
    [TestMethod]
    public async Task NewerFirstAnswerWinsAtOnce()
    {
        var never = new TaskCompletionSource<UpdateOffer?>();
        var (offer, fromMirror) = await UpdateReleases.FirstManifestAsync(
            _ => never.Task, _ => Task.FromResult<UpdateOffer?>(Offer("0.6.0")), "0.5.0", TimeSpan.FromSeconds(30));
        Assert.AreEqual("0.6.0", offer!.Version);
        Assert.IsTrue(fromMirror);

        // 两份都不比这一版新、都回来了：取版本大的那份；一样大取先回来的
        var (same, sameFromMirror) = await UpdateReleases.FirstManifestAsync(
            async _ =>
            {
                await Task.Delay(30);
                return Offer("0.4.0");
            },
            _ => Task.FromResult<UpdateOffer?>(Offer("0.5.0")), "0.5.0", TimeSpan.FromSeconds(30));
        Assert.AreEqual("0.5.0", same!.Version);
        Assert.IsTrue(sameFromMirror);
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
            "0.5.0",
            TimeSpan.FromMilliseconds(10));
        Assert.AreEqual("0.5.0", offer!.Version);
        Assert.IsFalse(fromMirror);

        var (none, noneFromMirror) = await UpdateReleases.FirstManifestAsync(
            _ => Task.FromResult<UpdateOffer?>(null), _ => Task.FromException<UpdateOffer?>(new TaskCanceledException()), "0.5.0",
            TimeSpan.FromSeconds(1));
        Assert.IsNull(none);
        Assert.IsFalse(noneFromMirror);

        var (only, _) = await UpdateReleases.FirstManifestAsync(_ => Task.FromResult<UpdateOffer?>(Offer("0.6.0")), null, "0.5.0",
            TimeSpan.FromSeconds(1));
        Assert.AreEqual("0.6.0", only!.Version);
    }
}
