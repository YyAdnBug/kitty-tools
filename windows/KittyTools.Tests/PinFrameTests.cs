// 钉图开多大、开在哪（复查 B5，期望值照 mac PinBoard.restoredFrame 的单测口径）：同比例照原样；长截图按图的比例、太高缩到可见区九成；
// 顶边对齐选区、底边不出可见区。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PinFrameTests
{
    private static readonly WorkArea Visible = new(0, 0, 1920, 1040);

    [TestMethod]
    public void OnlyWindowShotsCarryAShadowMargin()
    {
        // 窗口截图：四周各多 32 像素（差一两个像素算取整）
        Assert.AreEqual(32, PinFrame.ShadowMargin(864, 664, 800, 600, 32));
        Assert.AreEqual(32, PinFrame.ShadowMargin(862, 662, 800, 600, 32));
        // 窗口有一半在屏外：框是裁过的，图比它更大
        Assert.AreEqual(48, PinFrame.ShadowMargin(1296, 1096, 700, 1000, 48));
        // 框选的一样大、长截图只多高、裁过的更小
        Assert.AreEqual(0, PinFrame.ShadowMargin(800, 600, 800, 600, 32));
        Assert.AreEqual(0, PinFrame.ShadowMargin(800, 9000, 800, 600, 32));
        Assert.AreEqual(0, PinFrame.ShadowMargin(400, 300, 800, 600, 32));
    }

    [TestMethod]
    public void SameAspectStaysPut()
    {
        Assert.AreEqual((100, 200, 400, 300), PinFrame.Restored(400, 300, 100, 200, 400, 300, Visible));
        // 选区 400 × 301、图 400 × 300：差不到一个像素，不动
        Assert.AreEqual((100, 200, 400, 301), PinFrame.Restored(400, 300, 100, 200, 400, 301, Visible));
    }

    [TestMethod]
    public void LongShotKeepsItsAspectAndFitsNinetyPercent()
    {
        // 图 800 × 4000（1:5），选区宽 400：高 2000 超过可见区九成 936 → 936 高、187 宽，顶边对齐选区（100 ≤ 1040 − 936）
        Assert.AreEqual((100, 100, 187, 936), PinFrame.Restored(800, 4000, 100, 100, 400, 300, Visible));
    }

    [TestMethod]
    public void BottomStaysInsideTheVisibleArea()
    {
        // 图 400 × 1000，选区宽 200 → 高 500；顶边 500 时底边 1000 没出界，照放
        Assert.AreEqual((10, 500, 200, 500), PinFrame.Restored(400, 1000, 10, 500, 200, 100, Visible));
        // 顶边 700 时底边会出界，往上挪到 1040 − 500
        Assert.AreEqual((10, 540, 200, 500), PinFrame.Restored(400, 1000, 10, 700, 200, 100, Visible));
    }

    [TestMethod]
    public void WindowBodyIsNotSquashed()
    {
        // 带阴影的窗口截图去掉阴影边之后 1000 × 600，选区记的是 1000 × 640：按图的比例开 1000 × 600
        Assert.AreEqual((50, 60, 1000, 600), PinFrame.Restored(1000, 600, 50, 60, 1000, 640, Visible));
    }

    [TestMethod]
    public void ZoomingDoesNotDrift()
    {
        // 期望值照 mac ScreenshotBatch7Tests.pinZoomDoesNotDrift：以中心放大 6 档再缩小 6 档，位置和大小都差不过 1
        var frame = new RectD(-20000.3, -20000.6, 300.5, 200.3);
        var start = PinFrame.Landed(frame);
        for (var step = 0; step < 6; step++)
        {
            frame = PinFrame.Zoomed(frame, frame.Width * 1.25, frame.Height * 1.25, frame.MidX, frame.MidY);
        }

        Assert.IsTrue(PinFrame.Landed(frame).Width > start.Width * 3);
        for (var step = 0; step < 6; step++)
        {
            frame = PinFrame.Zoomed(frame, frame.Width / 1.25, frame.Height / 1.25, frame.MidX, frame.MidY);
        }

        var end = PinFrame.Landed(frame);
        Assert.IsTrue(Math.Abs(end.Left - start.Left) <= 1 && Math.Abs(end.Top - start.Top) <= 1, $"{start} → {end}");
        Assert.IsTrue(Math.Abs(end.Width - start.Width) <= 1 && Math.Abs(end.Height - start.Height) <= 1, $"{start} → {end}");
    }

    [TestMethod]
    public void ZoomButtonsKeepTheCornerUnderThePointer()
    {
        // 期望值照 mac PinLayoutTests.pinZoomButtonsFoldWhenNarrow：连点放大三下、缩小三下，每一下右上角差不过 1、宽差不过 1
        var frame = new RectD(300.4, 200.6, 400.5, 260.2);
        var corner = (Right: frame.Right, Top: frame.Y);
        var width = frame.Width;
        foreach (var factor in new[] { 1.25, 1.25, 1.25, 0.8, 0.8, 0.8 })
        {
            width *= factor;
            frame = PinFrame.Zoomed(frame, frame.Width * factor, frame.Height * factor, frame.Right, frame.Y);
            var landed = PinFrame.Landed(frame);
            Assert.IsTrue(Math.Abs(landed.Left + landed.Width - corner.Right) <= 1, $"{landed}");
            Assert.IsTrue(Math.Abs(landed.Top - corner.Top) <= 1, $"{landed}");
            Assert.IsTrue(Math.Abs(landed.Width - width) <= 1, $"{landed}");
        }
    }
}
