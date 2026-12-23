// 长截图状态行的先后、颜色、念不念（PLAN-v51，照 mac ScreenshotBatch7Tests 的 scrollStatusTones / scrollEscapeArmsAndIdleInterval）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ScrollStatusTests
{
    private static readonly ScrollStatus Bottom = new("已经滚到底了");

    private static ScrollStatus Of(
        ScrollStatus? notice = null, bool full = false, bool lost = false, bool auto = false, bool browsing = false, bool armed = false)
        => ScrollStatus.Of(armed, notice, full, lost, auto, browsing);

    [TestMethod]
    public void Hints_ArePlainAndSilent()
    {
        Assert.AreEqual(new ScrollStatus("在选区里滚动，或按空格自动滚动", Announces: false), Of());
        Assert.AreEqual(new ScrollStatus("自动滚动中，按空格或移出选区停止", Announces: false), Of(auto: true));
    }

    [TestMethod]
    public void FullAndLost()
    {
        // 最长了是正常结束：不变橙、要念，盖过对不上
        Assert.AreEqual(new ScrollStatus("已经最长了，按 Enter 拷贝"), Of(full: true, lost: true));
        Assert.AreEqual(new ScrollStatus("对不上了：往回滚一点，再慢慢滚", ScrollTone.Lost), Of(lost: true));
        // 自动滚动着对不上也要说
        Assert.AreEqual(ScrollTone.Lost, Of(lost: true, auto: true).Tone);
    }

    [TestMethod]
    public void NoticeStays_UnlessLostUnderAPlainOne()
    {
        // 到底了是平常色、要念；停在它上面又对不上时让位给橙字，到最长以后不让
        Assert.AreEqual((ScrollTone.Normal, true), (Bottom.Tone, Bottom.Announces));
        Assert.AreEqual(Bottom, Of(Bottom));
        Assert.AreEqual(Bottom, Of(Bottom, full: true, lost: true));
        Assert.AreEqual(ScrollTone.Lost, Of(Bottom, lost: true).Tone);
        // 橙色的提示照旧优先
        var stopped = new ScrollStatus("对不上，已停止自动滚动", ScrollTone.Lost);
        Assert.AreEqual(stopped, Of(stopped, lost: true));
        var failed = new ScrollStatus("截屏失败", ScrollTone.Warning);
        Assert.AreEqual(failed, Of(failed, lost: true));
    }

    [TestMethod]
    public void Browsing_OnlyCoversTheHints()
    {
        var browsing = new ScrollStatus("双击预览回到最新", Announces: false);
        Assert.AreEqual(browsing, Of(browsing: true));
        Assert.AreEqual(browsing, Of(auto: true, browsing: true));
        Assert.AreNotEqual(browsing, Of(full: true, browsing: true));
        Assert.AreNotEqual(browsing, Of(lost: true, browsing: true));
        Assert.AreNotEqual(browsing, Of(Bottom, browsing: true));
    }

    [TestMethod]
    public void ArmedEscape_CoversEverything()
        => Assert.AreEqual(
            new ScrollStatus("再按一次 Esc 放弃这张长图", ScrollTone.Danger),
            Of(Bottom, full: true, lost: true, auto: true, browsing: true, armed: true));
}
