// 别的程序挂上刘海岛的活动（PLAN-v67，mac issue #112）：拆网址、记账。期望值照 mac ActivityLinkTests（Windows 不认 bundleId）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class NotifyActivityTests
{
    private const string Cli = "cli";
    private const string Kettu = "app:kettu";

    private static NotifyActivity? Link(string query) => NotifyActivity.Parse("kittytools://activity?" + query, "kittytools");

    private static NotifyActivity Running(string id, string title = "T") => Link($"id={id}&title={title}")!;

    [TestMethod]
    public void ParsesFields()
    {
        var full = Link("id=build-1&title=Build%20App&body=step+2&progress=0.4&state=running&openUrl=https%3A%2F%2Fa.com");
        Assert.IsNotNull(full);
        Assert.AreEqual("build-1", full.Id);
        Assert.AreEqual(NotifyActivity.Kind.Running, full.State);
        Assert.AreEqual(0.4, full.Progress);
        Assert.AreEqual("Build App", full.Notice.Title);
        Assert.AreEqual("step 2", full.Notice.Body);
        Assert.AreEqual(new Uri("https://a.com"), full.Notice.OpenUrl);
        var done = Link("id=1&state=DONE&sound=1&duration=99")!;
        Assert.AreEqual(NotifyActivity.Kind.Done, done.State);
        Assert.AreEqual(string.Empty, done.Notice.Title);
        Assert.AreEqual(NotifyLink.Kind.Success, done.Notice.Level);
        Assert.AreEqual(NotifyLink.Chime.Preferred, done.Notice.Sound);
        Assert.AreEqual(30.0, done.Notice.Duration);
        Assert.AreEqual(NotifyLink.Kind.Error, Link("id=1&state=failed")!.Notice.Level);
        Assert.AreEqual(NotifyActivity.Kind.End, Link("id=1&state=end")!.State);
        Assert.AreEqual(NotifyActivity.Kind.Running, Link("id=1&state=paused")!.State);
        Assert.AreEqual(NotifyLink.Kind.Success, Link("id=1&state=done&level=error")!.Notice.Level, "语气只看 state");
    }

    [TestMethod]
    public void BadIdsAreIgnored()
    {
        Assert.IsNull(Link("title=x"));
        Assert.IsNull(Link("id=&title=x"));
        Assert.IsNull(Link("id=%FF&title=x"));
        Assert.IsNotNull(Link("id=" + new string('a', 128)));
        Assert.IsNull(Link("id=" + new string('a', 129)));
        // 按字节算：43 个汉字 = 129 字节
        Assert.IsNull(Link("id=" + string.Concat(Enumerable.Repeat("%E7%8C%AB", 43))));
        Assert.AreEqual("猫 1", Link("id=%E7%8C%AB+1&title=x")!.Id);
        Assert.IsNull(Link("id=1&title=" + new string('x', 9000)));
        Assert.IsNull(NotifyActivity.Parse("kittytools://notify?id=1&title=x", "kittytools"), "两种网址不互认");
        Assert.IsNull(NotifyLink.Parse("kittytools://activity?id=1&title=x", "kittytools"));
    }

    [TestMethod]
    [DataRow("0", 0.0)]
    [DataRow("1", 1.0)]
    [DataRow("0.25", 0.25)]
    [DataRow("-3", 0.0)]
    [DataRow("60", 1.0)]
    [DataRow("1e-1", 0.1)]
    [DataRow("nan", null)]
    [DataRow("NaN", null)]
    [DataRow("Infinity", null)]
    [DataRow("1e999", null)]
    [DataRow("60%25", null)]
    [DataRow("half", null)]
    [DataRow("", null)]
    [DataRow("0,5", null)]
    public void ProgressIsClamped(string text, double? expected)
        => Assert.AreEqual(expected, Link("id=1&title=x&progress=" + text)!.Progress);

    [TestMethod]
    public void LedgerKeepsSourcesApart()
    {
        var ledger = new NotifyActivity.Ledger();
        Assert.AreEqual(0, ledger.Update(Running("a", "one"), Cli, 0)!.Count);
        Assert.AreEqual(0, ledger.Update(Running("a", "two"), Kettu, 0)!.Count);
        Assert.AreEqual(2, ledger.Entries.Count);
        var key = ledger.Find("a", Cli)!.Key;
        _ = ledger.Update(Running("a", "three"), Cli, 0);
        Assert.AreEqual(key, ledger.Find("a", Cli)!.Key, "更新的还是同一个活动");
        Assert.AreEqual("three", ledger.Find("a", Cli)!.Link.Notice.Title);
        Assert.AreEqual("two", ledger.Find("a", Kettu)!.Link.Notice.Title);
    }

    /// <summary>满了不收新的、更新照收；自己有 5 分钟没更新的就让位，不挤别的来源的。</summary>
    [TestMethod]
    public void LedgerLimits()
    {
        var ledger = new NotifyActivity.Ledger();
        foreach (var id in new[] { "a", "b", "c" })
        {
            Assert.IsNotNull(ledger.Update(Running(id), Cli, 0));
        }

        Assert.IsNull(ledger.Update(Running("d"), Cli, 0));
        Assert.IsNotNull(ledger.Update(Running("a"), Cli, 200_000));
        foreach (var id in new[] { "1", "2" })
        {
            Assert.IsNotNull(ledger.Update(Running(id), Kettu, 200_000));
        }

        // 总数满了：Kettu 自己的都新，命令行的虽然旧也不挤
        Assert.IsNull(ledger.Update(Running("3"), Kettu, 400_000));
        CollectionAssert.AreEqual(new[] { "b" }, ledger.Update(Running("d"), Cli, 400_000)!.Select(entry => entry.Link.Id).ToArray());
        Assert.AreEqual(5, ledger.Entries.Count);
    }

    [TestMethod]
    public void LedgerExpiresAndRemembersRemoved()
    {
        var ledger = new NotifyActivity.Ledger();
        _ = ledger.Update(Running("a"), Cli, 0);
        _ = ledger.Update(Running("b"), Cli, 1_800_000);
        Assert.AreEqual(2, ledger.TakeStale(_ => false).Count);
        Assert.AreEqual(0, ledger.TakeStale(_ => false).Count);
        // 内容没变的更新只记时刻，不用重新放上岛；岛上没有的（插件刚添加）要补
        _ = ledger.Update(Running("a"), Cli, 10_000);
        Assert.AreEqual(0, ledger.TakeStale(_ => false).Count);
        Assert.AreEqual(2, ledger.TakeStale(_ => true).Count);
        Assert.AreEqual(0, ledger.Expire(3_600_000).Count);
        CollectionAssert.AreEqual(new[] { "a" }, ledger.Expire(3_611_000).Select(entry => entry.Link.Id).ToArray());
        // 移除过的：更新不再挂上来，也不占名额
        ledger.Dismiss(ledger.Find("b", Cli)!.Key);
        _ = ledger.Update(Running("b", "again"), Cli, 3_700_000);
        Assert.AreEqual(0, ledger.TakeStale(_ => true).Count);
        foreach (var id in new[] { "1", "2", "3" })
        {
            Assert.IsNotNull(ledger.Update(Running(id), Cli, 3_700_000));
        }
    }
}
