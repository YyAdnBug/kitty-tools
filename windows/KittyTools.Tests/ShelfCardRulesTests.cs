// 角落缩略图的读屏名字、时长念法、滑出缓动（期望值照 mac ShelfCard.accessibilityName / ScreenRecorder.spoken / easeIn）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ShelfCardRulesTests
{
    [TestMethod]
    public void NamesAndDurations()
    {
        Assert.AreEqual("截图缩略图", ShelfCardRules.AccessibilityName(ShotKind.Shot, null));
        Assert.AreEqual("截图缩略图", ShelfCardRules.AccessibilityName(ShotKind.Scroll, null));
        Assert.AreEqual("GIF 动图", ShelfCardRules.AccessibilityName(ShotKind.Gif, 3));
        Assert.AreEqual("录屏，1 分 5 秒", ShelfCardRules.AccessibilityName(ShotKind.Video, 65));
        Assert.AreEqual("录音，8 秒", ShelfCardRules.AccessibilityName(ShotKind.Audio, 8));
        Assert.AreEqual("录屏", ShelfCardRules.AccessibilityName(ShotKind.Video, null));
        Assert.AreEqual("1 小时 0 分 5 秒", ShelfCardRules.Spoken(3605));
        Assert.AreEqual("3 分 0 秒", ShelfCardRules.Spoken(180));
        Assert.AreEqual("0 秒", ShelfCardRules.Spoken(-4));
    }

    [TestMethod]
    public void EaseInStartsSlowAndEndsAtOne()
    {
        Assert.AreEqual(0, ShelfCardRules.EaseIn(0), 1e-6);
        Assert.AreEqual(1, ShelfCardRules.EaseIn(1), 1e-6);
        // 缓入：前半段走得比时间少，一路单调
        Assert.IsTrue(ShelfCardRules.EaseIn(0.5) < 0.5);
        var last = 0.0;
        for (var p = 0.05; p <= 1; p += 0.05)
        {
            var now = ShelfCardRules.EaseIn(p);
            Assert.IsTrue(now >= last, $"p={p}");
            last = now;
        }

        // CSS ease-in 在 0.5 处约 0.315
        Assert.AreEqual(0.315, ShelfCardRules.EaseIn(0.5), 0.01);
    }
}
