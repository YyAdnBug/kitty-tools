// 截完图飞上晾衣绳的弹道（ShotTossPath，照 mac ClotheslineTests.tossLandsExactlyWhileMoving）：落到的那一帧正好在终点、还在动（往下、横向没停），
// 最高点在两头里高的那个再往上 Rise；尺寸、圆角、跟绳子起伏的进度都从 0 走到 1。
using KittyTools.Core;

namespace KittyTools.Tests;

[TestClass]
public sealed class ShotTossTests
{
    [TestMethod]
    public void TossLandsExactlyWhileMoving()
    {
        var toss = new ShotTossPath(new PointD(700, 500), new PointD(200, 80), ShotTossPath.Rise);
        var end = toss.Point(ShotTossPath.Duration);
        Assert.AreEqual(200, end.X, 0.001);
        Assert.AreEqual(80, end.Y, 0.001);
        Assert.AreEqual(new PointD(700, 500), toss.Point(0));
        var arrival = toss.Velocity(ShotTossPath.Duration);
        Assert.IsTrue(arrival.Y > 0, "落到时该往下走");
        Assert.IsTrue(arrival.X < -100, "落到时横向还在往左走");
        var apex = -toss.Launch / toss.Gravity;
        Assert.AreEqual(80 - ShotTossPath.Rise, toss.Point(apex).Y, 0.001);

        // 起点比终点高（选区在屏幕顶上）：先往上冲过起点 Rise，再落下来
        var above = new ShotTossPath(new PointD(100, 20), new PointD(300, 80), ShotTossPath.Rise);
        Assert.AreEqual(20 - ShotTossPath.Rise, above.Point(-above.Launch / above.Gravity).Y, 0.001);
        Assert.AreEqual(80, above.Point(ShotTossPath.Duration).Y, 0.001);
        Assert.IsTrue(above.Velocity(ShotTossPath.Duration).Y > 0);
    }

    /// <summary>飞到角落那一路的弹簧（mac flySlide / flyRise / flyFrame）：从 0 起，回弹的略冲过头（不到一成），到交接的时刻离终点不到千分之一。</summary>
    [TestMethod]
    public void GlideSpringsSettleBeforeHandOff()
    {
        Assert.AreEqual(0, ShotGlide.Progress(0, ShotGlide.SlideSeconds, ShotGlide.Bounce));
        var peak = Enumerable.Range(1, 300).Select(step => ShotGlide.Progress(step / 400.0, ShotGlide.RiseSeconds, ShotGlide.Bounce)).Max();
        Assert.IsTrue(peak is > 1 and < 1.1, $"回弹 0.10 略冲过头：{peak}");
        Assert.IsTrue(Enumerable.Range(1, 300).All(step => ShotGlide.Progress(step / 400.0, ShotGlide.FrameSeconds, 0) <= 1), "尺寸不回弹");
        foreach (var duration in new[] { ShotGlide.SlideSeconds, ShotGlide.RiseSeconds, ShotGlide.FrameSeconds })
        {
            Assert.AreEqual(1, ShotGlide.Progress(ShotGlide.HandOff, duration, duration == ShotGlide.FrameSeconds ? 0 : ShotGlide.Bounce), 1e-3);
        }

        Assert.IsTrue(
            ShotGlide.Progress(0.2, ShotGlide.SlideSeconds, ShotGlide.Bounce) > ShotGlide.Progress(0.2, ShotGlide.RiseSeconds, ShotGlide.Bounce),
            "横着走得比竖着快：走出一道弧线");
    }

    /// <summary>交接：mac 0.45 s 落地；那时候离终点还有一两个像素以上的再等一等，最晚 HandOff。角落里弹出来的不用等到 0.45 s。</summary>
    [TestMethod]
    public void HandsOffOnceItIsWithinAPixel()
    {
        Assert.IsFalse(ShotGlide.Lands(0.3, 0));
        Assert.IsFalse(ShotGlide.Lands(0.5, 5));
        Assert.IsTrue(ShotGlide.Lands(0.5, 0.5));
        Assert.IsTrue(ShotGlide.Lands(ShotGlide.HandOff, 5));
        Assert.IsTrue(ShotGlide.Lands(0.3, 0.5, 0.12));
    }

    /// <summary>角落里弹出来（mac popsIn：pop 0.85 → 1）：略冲过头一点点，停稳了正好是 1。</summary>
    [TestMethod]
    public void PopsFromEightyFivePercent()
    {
        Assert.AreEqual(0.85, ShotGlide.PopScale(0), 1e-9);
        var peak = Enumerable.Range(1, 200).Select(step => ShotGlide.PopScale(step / 400.0)).Max();
        Assert.IsTrue(peak is > 1.001 and < 1.02, $"pop 略冲过头：{peak}");
        Assert.AreEqual(1, ShotGlide.PopScale(1), 1e-9);
    }

    [TestMethod]
    public void CardShrinksGrowsCornersAndFollowsTheRopeLate()
    {
        Assert.AreEqual(0, ShotTossPath.Shrink(0));
        Assert.AreEqual(1, ShotTossPath.Shrink(ShotTossPath.ShrinkSeconds), 1e-9);
        Assert.IsTrue(ShotTossPath.Shrink(0.1) > 0.5, "三次缓出：头 0.1 秒就缩了一半多");
        Assert.AreEqual(1, ShotTossPath.Grow(ShotTossPath.GrowSeconds), 1e-9);
        Assert.AreEqual(0, ShotTossPath.Follow(ShotTossPath.Duration * 0.6));
        Assert.AreEqual(1, ShotTossPath.Follow(ShotTossPath.Duration), 1e-9);
        Assert.IsTrue(ShotTossPath.Follow(ShotTossPath.Duration * 0.8) is > 0 and < 1);
    }
}
