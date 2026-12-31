// 同步停了什么时候说（SyncAttention，照 mac 0.10.1 U1 的 NoteSyncServerTests 那几条口径）。
using KittyTools.Core.Sync;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static KittyTools.Core.Loc;

namespace KittyTools.Tests;

[TestClass]
public sealed class SyncAttentionTests
{
    private static TimeSpan Minutes(double minutes) => TimeSpan.FromMinutes(minutes);

    [TestMethod]
    public void NeedsYou_ToldAtOnce_OncePerKind()
    {
        var attention = new SyncAttention();
        Assert.IsTrue(attention.Stopped(SyncAttention.Unauthorized, Minutes(0)));
        Assert.IsTrue(attention.NeedsAttention);
        Assert.IsFalse(attention.Stopped(SyncAttention.Unauthorized, Minutes(1)), "同一段停着里同一种只说一次");
        Assert.IsTrue(attention.Stopped(SyncAttention.NotTheFolder, Minutes(2)), "换了一种要你处理的再说");
    }

    [TestMethod]
    public void Others_WaitQuietSpan_ThenOnce()
    {
        var attention = new SyncAttention();
        Assert.IsFalse(attention.Stopped(null, Minutes(0)));
        Assert.IsFalse(attention.Stopped(null, Minutes(29)));
        Assert.IsFalse(attention.NeedsAttention);
        Assert.IsTrue(attention.Stopped(null, Minutes(30)));
        Assert.IsTrue(attention.NeedsAttention);
        Assert.IsFalse(attention.Stopped(null, Minutes(60)), "别的几种合起来算一种");
    }

    [TestMethod]
    public void Recovered_StartsOver()
    {
        var attention = new SyncAttention();
        attention.Stopped(SyncAttention.Forbidden, Minutes(0));
        attention.Recovered();
        Assert.IsFalse(attention.NeedsAttention);
        Assert.IsTrue(attention.Stopped(SyncAttention.Forbidden, Minutes(1)), "好了之后再停从头算");
        attention.Recovered();
        Assert.IsFalse(attention.Stopped(null, Minutes(100)), "从这一次停下开始数，不是从上一段");
    }

    /// <summary>设置页那一行橙字：短句换成写了怎么办的，已经写全的原样，只有原因的前面接「上一轮没同步成」。</summary>
    [TestMethod]
    public void Detail_SaysWhatToDo()
    {
        Assert.AreEqual("找不到同步文件夹：没接上、被挪走或删了，找到了自己接着同步", SyncAttention.Detail(T("文件夹不在了"), server: false));
        StringAssert.StartsWith(SyncAttention.Detail(T("同步文件夹还没下载完"), server: false), "同步文件夹里有文件还没下载到这台电脑");
        StringAssert.StartsWith(SyncAttention.Detail(T("同步文件夹还没下载完"), server: true), "服务器上有文件还没拿下来");
        StringAssert.Contains(SyncAttention.Detail(T(SyncRunner.NewerFormat), server: false), "先更新这台电脑上的");
        StringAssert.Contains(SyncAttention.Detail(T(SyncRunner.ForeignFolder), server: false), "先停止同步");
        Assert.AreEqual("上一轮没同步成：同步文件夹写不进去", SyncAttention.Detail(T("同步文件夹写不进去"), server: false));
        var busy = T("服务器说请求太多，{0:HH:mm} 后接着同步", new DateTime(2026, 12, 31, 9, 30, 0));
        Assert.AreEqual(busy, SyncAttention.Detail(busy, server: true));
    }

    [TestMethod]
    public void Classify_RunnerMessages()
    {
        Assert.AreEqual(SyncAttention.Newer, SyncAttention.Classify(SyncRunner.NewerFormat));
        Assert.AreEqual(SyncAttention.Newer, SyncAttention.Classify(ClipSync.Unreadable));
        Assert.AreEqual(SyncAttention.NotTheFolder, SyncAttention.Classify(SyncRunner.ForeignFolder));
        Assert.IsNull(SyncAttention.Classify("文件夹不在了"));
        Assert.IsNull(SyncAttention.Classify("同步文件夹还没下载完"));
        Assert.IsTrue(SyncAttention.NeedsYou(SyncAttention.NoPassword));
        Assert.IsFalse(SyncAttention.NeedsYou(null));
        Assert.AreEqual("同步文件夹还没下载完", SyncAttention.Notice(null, "同步文件夹还没下载完"));
    }
}
