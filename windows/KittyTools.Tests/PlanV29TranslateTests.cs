// PLAN-v29 第 3 批：复制即译「连按两下 Ctrl+C」的按键状态机（CopyTwice，Windows 自己的认法）、错误卡「换一个免费服务」挑哪一家
// （TranslateSession.FreeFallback，期望值照搬 mac TranslateTests.freeFallbackChoosesAnotherFreeService 003b3778）。
// 短时缓存的纯值部分在 TranslateCacheTests（R125）；接线（浮窗再翻不请求、Ctrl+R 绕过、锁屏 / 清空历史后不命中）在手测 2255–2258。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PlanV29TranslateTests
{
    private const uint Ctrl = 0x11;
    private const uint Shift = 0x10;
    private const uint C = 0x43;

    /// <summary>按着 Ctrl 点一下 C（at 时按下 C）。</summary>
    private static void CtrlC(CopyTwice twice, long at, bool releaseCtrl = true)
    {
        twice.Key(Ctrl, up: false, at - 20);
        twice.Key(C, up: false, at);
        twice.Key(C, up: true, at + 40);
        if (releaseCtrl)
        {
            twice.Key(Ctrl, up: true, at + 60);
        }
    }

    // ---- T3 连按两下 Ctrl+C

    [TestMethod]
    public void TwoQuickCtrlCArmTheNextCopy()
    {
        var twice = new CopyTwice();
        CtrlC(twice, 1000);
        Assert.IsFalse(twice.Copied(1050), "第一次复制不翻");
        CtrlC(twice, 1300);
        Assert.IsTrue(twice.Copied(1350), "第二次复制翻");
        Assert.IsFalse(twice.Copied(1400), "问过就消掉");
    }

    [TestMethod]
    public void HoldingCtrlAndTappingCTwiceCounts()
    {
        var twice = new CopyTwice();
        twice.Key(Ctrl, up: false, 0);
        twice.Key(C, up: false, 100);
        twice.Key(C, up: true, 150);
        twice.Key(Ctrl, up: false, 200); // Ctrl 按住的自动重复
        twice.Key(C, up: false, 300);
        Assert.IsTrue(twice.Copied(320));
    }

    [TestMethod]
    public void SlowOrRepeatedOrModifiedDoesNotCount()
    {
        // 隔得太久
        var slow = new CopyTwice();
        CtrlC(slow, 0);
        CtrlC(slow, CopyTwice.MaxGap + 1);
        Assert.IsFalse(slow.Copied(CopyTwice.MaxGap + 50));

        // 按住 Ctrl+C 不放：C 的自动重复不算
        var held = new CopyTwice();
        held.Key(Ctrl, up: false, 0);
        held.Key(C, up: false, 10);
        held.Key(C, up: false, 300);
        held.Key(C, up: false, 330);
        Assert.IsFalse(held.Copied(350));

        // Ctrl+Shift+C 两次
        var shifted = new CopyTwice();
        shifted.Key(Shift, up: false, 0);
        CtrlC(shifted, 100);
        CtrlC(shifted, 300);
        Assert.IsFalse(shifted.Copied(350));

        // 只按 C（没按 Ctrl）
        var plain = new CopyTwice();
        plain.Key(C, up: false, 0);
        plain.Key(C, up: true, 50);
        plain.Key(C, up: false, 100);
        Assert.IsFalse(plain.Copied(150));
    }

    [TestMethod]
    public void OtherKeyBetweenVoids_ThenCountsAfresh()
    {
        var twice = new CopyTwice();
        CtrlC(twice, 0);
        twice.Key(0x56, up: false, 100); // V
        twice.Key(0x56, up: true, 120);
        CtrlC(twice, 200);
        Assert.IsFalse(twice.Copied(250), "中间按了别的键");
        CtrlC(twice, 400);
        Assert.IsTrue(twice.Copied(450), "作废那一次之后从头数：200、400 这两下算");

        // 成了就从头数：第三下不接着算
        CtrlC(twice, 600);
        Assert.IsFalse(twice.Copied(650));
    }

    [TestMethod]
    public void CopyAfterSettleDoesNotCount()
    {
        var twice = new CopyTwice();
        CtrlC(twice, 0);
        CtrlC(twice, 200);
        Assert.IsFalse(twice.Copied(200 + CopyTwice.Settle + 1));
    }

    // ---- T4 换一个免费服务

    private static string? Pick(
        string failingId, (string Id, string Kind, bool Enabled)[] services, bool switchable = true, bool ownsKey = false)
    {
        var kind = services.First(service => service.Id == failingId).Kind;
        return TranslateSession.FreeFallback(failingId, kind, switchable, services, () => ownsKey);
    }

    [TestMethod]
    public void FreeFallbackChoosesAnotherFreeService()
    {
        var zhipu = ("zhipu", "zhipu", true);
        var microsoft = ("microsoft", "microsoft", false);
        Assert.AreEqual("microsoft", Pick("zhipu", new[] { zhipu }));
        // 列表里关着的微软：打开它；填了自己的 Key 就不算免费，换 Index
        Assert.AreEqual("microsoft", Pick("zhipu", new[] { zhipu, microsoft }));
        Assert.AreEqual("bilibili", Pick("zhipu", new[] { zhipu, microsoft }, ownsKey: true));
        // 出错的就是微软：换 Index
        Assert.AreEqual("bilibili", Pick("microsoft", new[] { ("microsoft", "microsoft", true) }));
        // 自建 AI 也给
        Assert.AreEqual("microsoft", Pick("ai:12345678", new[] { ("ai:12345678", "ai", true) }));
    }

    [TestMethod]
    public void FreeFallbackNotOffered()
    {
        var zhipu = ("zhipu", "zhipu", true);
        // 配置类、断网、被中断
        Assert.IsNull(Pick("zhipu", new[] { zhipu }, switchable: false));
        // 已经启用了两家
        Assert.IsNull(Pick("zhipu", new[] { zhipu, ("microsoft", "microsoft", true) }));
        // Index 出错、微软填了自己的 Key：没得换
        Assert.IsNull(Pick("bilibili", new[] { ("bilibili", "bilibili", true), ("microsoft", "microsoft", false) }, ownsKey: true));
        // 启用着的只有别的那家（出错的这张卡是刚关掉的）
        Assert.IsNull(Pick("zhipu", new[] { ("zhipu", "zhipu", false), ("deepl", "deepl", true) }));
    }
}
