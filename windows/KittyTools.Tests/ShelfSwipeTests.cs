// PLAN-v42 R219：角落缩略图横扫（期望值照 mac ScreenshotTests.shelfSwipe）：往右 1:1、往左越拉越沉不超过 50；手速按最近 80 ms 算、
// 停住再松手是 0；拖过 50、或过 16 且手速到 500/秒算甩走，轻轻一碰不算。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ShelfSwipeTests
{
    [TestMethod]
    public void FollowsAndFlings()
    {
        Assert.AreEqual(30, ShelfSwipe.Followed(30));
        Assert.AreEqual(0, ShelfSwipe.Followed(0));
        var pulled = ShelfSwipe.Followed(-100);
        Assert.IsTrue(pulled < -20 && pulled > -30, $"往左拉 100 走了 {pulled}");
        Assert.IsTrue(ShelfSwipe.Followed(-10_000) > -ShelfSwipe.LeftReach);
        // 弹回半路接着扫：反过来算回手指的距离
        foreach (var swipe in new[] { -80.0, -20, 0, 35 })
        {
            Assert.AreEqual(swipe, ShelfSwipe.Unfollowed(ShelfSwipe.Followed(swipe)), 0.001);
        }

        var moving = new List<(double Time, double Distance)> { (1.00, 10), (1.04, 30) };
        Assert.AreEqual(500, ShelfSwipe.Velocity(moving, 1.04), 0.01);
        // 停了 0.1 s 再松手：这 80 ms 里只有松手那一下
        var held = moving.Append((1.14, 30)).ToList();
        Assert.AreEqual(0, ShelfSwipe.Velocity(held, 1.14));
        Assert.AreEqual(0, ShelfSwipe.Velocity(new List<(double Time, double Distance)>(), 1));

        Assert.IsTrue(ShelfSwipe.Flings(51, 0));
        Assert.IsTrue(ShelfSwipe.Flings(20, 600));
        Assert.IsFalse(ShelfSwipe.Flings(20, 300));
        Assert.IsFalse(ShelfSwipe.Flings(10, 2000));
        Assert.IsFalse(ShelfSwipe.Flings(-60, 0));
    }
}
