// 更新装好后重新打开的记录 → 日志（PLAN-v73 R465，照 mac UpdaterTests.relaunchRecordTellsWhatHappened）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class UpdateRelaunchTests
{
    private const long Now = 1000;

    private static RelaunchResult Result(string record) => UpdateRelaunch.Read(record, Now).Result;

    [TestMethod]
    public void RecordTellsWhatHappened()
    {
        Assert.AreEqual(RelaunchResult.Interrupted, Result(string.Empty));
        // 开起来的那一刻，旧进程多半还没写下「起来了」
        Assert.AreEqual(RelaunchResult.Reopened, Result("try 998\n"));
        Assert.AreEqual(RelaunchResult.Reopened, Result("try 998\nexit 0\n"));
        Assert.AreEqual(RelaunchResult.Reopened, Result("try 940\nexit 0\n"));
        // 过了一分钟才开的，是用户自己打开的
        Assert.AreEqual(RelaunchResult.NeverStarted, Result("try 939\nexit 0\n"));
        Assert.AreEqual(RelaunchResult.Interrupted, Result("try 700\n"));
        Assert.AreEqual(RelaunchResult.Interrupted, Result("try 997\nexit 32\n"));
    }

    [TestMethod]
    public void CountsFailuresAndCodes()
    {
        var retried = UpdateRelaunch.Read("try 996\nexit 32\ntry 997\nexit 5\ntry 997\nexit 32\ntry 998\nexit 0\n", Now);
        Assert.AreEqual(RelaunchResult.Reopened, retried.Result);
        Assert.AreEqual(2L, retried.Seconds);
        Assert.AreEqual(3, retried.Failures);
        CollectionAssert.AreEqual(new[] { 5, 32 }, retried.Codes.ToArray());

        var failed = string.Concat(Enumerable.Repeat("try 900\nexit 5\n", UpdateRelaunch.Tries));
        Assert.AreEqual(RelaunchResult.OpenFailed, Result(failed));
    }
}
