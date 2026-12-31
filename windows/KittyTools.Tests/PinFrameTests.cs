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

    /// <summary>期望值照 mac PinLayoutTests.pinZoomButtonFoldsWhenNarrow：放得下三颗时有缩放，太窄只留透明度、关闭。</summary>
    [TestMethod]
    public void ZoomButtonFoldsWhenNarrow()
    {
        Assert.IsTrue(PinFrame.FitsZoomButton(400));
        Assert.IsTrue(PinFrame.FitsZoomButton(100));
        Assert.IsTrue(PinFrame.FitsZoomButton(90));
        Assert.IsFalse(PinFrame.FitsZoomButton(80));
    }

    /// <summary>
    /// 期望值照 mac PinLayoutTests.pinZoomSlider：一路拖、点 − / +、点百分比，每一步右上角都不动、百分比对得上，来回一趟不漂。
    /// 滑块的刻度是倍数的对数，两头是 10%、500%；换算和 PinWindow.SliderRow / Zoom 同一条路。
    /// </summary>
    [TestMethod]
    public void ZoomSliderKeepsTheTopRightCorner()
    {
        var start = new RectD(300, 200, 400, 300);
        var range = PinFrame.ZoomRange(start.Width, start.Height);
        var (low, high) = (Math.Log(range.Low), Math.Log(range.High));
        var (frame, scale) = (start, 1.0);

        void Expect(double wanted, double to, string step)
        {
            scale = Math.Clamp(to, range.Low, range.High);
            frame = PinFrame.Zoomed(frame, start.Width * scale, start.Height * scale, frame.Right, frame.Y);
            var landed = PinFrame.Landed(frame);
            Assert.AreEqual(Math.Round(wanted * 100), Math.Round(scale * 100), step);
            Assert.IsTrue(Math.Abs(landed.Width - start.Width * wanted) <= 1, $"{step}：{landed}");
            Assert.IsTrue(
                Math.Abs(landed.Left + landed.Width - start.Right) <= 1 && Math.Abs(landed.Top - start.Y) <= 1, $"{step}：{landed}");
        }

        void Drag(double wanted, double fraction, string step) => Expect(wanted, PinFrame.ZoomAt(low + (high - low) * fraction, range), step);

        // 正中间是两头的几何平均：√(0.1 × 5) ≈ 0.71
        Drag(0.71, 0.5, "拖到正中间");
        Drag(0.1, 0, "拖到最左");
        Expect(0.1, scale / 1.25, "到最小了再点缩小");
        Drag(5, 1, "拖到最右");
        Expect(5, scale * 1.25, "到最大了再点放大");
        Expect(1, 1, "点百分比");
        for (var step = 1; step <= 3; step++)
        {
            Expect(Math.Pow(1.25, step), scale * 1.25, $"放大第 {step} 下");
        }

        for (var step = 2; step >= 0; step--)
        {
            Expect(Math.Pow(1.25, step), scale / 1.25, $"再缩小到第 {step} 档");
        }

        Assert.AreEqual(PinFrame.Landed(start), PinFrame.Landed(frame), "来回一趟不漂");
        // 别处缩过一档，滑块再打开停在 80%
        Expect(0.8, scale / 1.25, "缩小一档");
        Assert.AreEqual(0.8, PinFrame.ZoomAt(Math.Log(scale), range), 1e-9);
    }

    [TestMethod]
    public void ZoomSliderIsLogarithmicAndStaysInRange()
    {
        var range = PinFrame.ZoomRange(400, 300);
        Assert.AreEqual((0.1, 5.0), range);
        // 正中间是两头的几何平均：√(0.1 × 5) ≈ 0.71；两头到头，出不了范围
        Assert.AreEqual(0.71, PinFrame.ZoomAt((Math.Log(0.1) + Math.Log(5)) / 2, range), 1e-9);
        Assert.AreEqual(0.1, PinFrame.ZoomAt(Math.Log(0.1), range), 1e-9);
        Assert.AreEqual(5, PinFrame.ZoomAt(Math.Log(5) + 1, range), 1e-9);
        Assert.AreEqual(1, PinFrame.ZoomAt(0, range), 1e-9);
        // 宽高都不小于 24；本来就比 24 小的不能再缩
        Assert.AreEqual(0.24, PinFrame.ZoomRange(100, 200).Low, 1e-9);
        Assert.AreEqual(0.48, PinFrame.ZoomRange(400, 50).Low, 1e-9);
        Assert.AreEqual(1, PinFrame.ZoomRange(20, 300).Low, 1e-9);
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
        // 期望值照 mac PinLayoutTests.pinZoomSlider：连点放大三下、缩小三下，每一下右上角差不过 1、宽差不过 1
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

    /// <summary>期望值照 mac ScreenshotBatch7Tests.pinResizeHandles（mac 的 y 朝上，这里上下对调）。</summary>
    [TestMethod]
    public void EdgesAndCornersResize()
    {
        var rect = new RectD(0, 0, 300, 200);
        SelectionHandle? Handle(double x, double y) => PinFrame.ResizeHandle(new PointD(x, y), rect);
        Assert.AreEqual(SelectionHandle.Left, Handle(3, 100));
        Assert.AreEqual(SelectionHandle.Right, Handle(297, 100));
        Assert.AreEqual(SelectionHandle.Top, Handle(150, 3));
        Assert.AreEqual(SelectionHandle.Bottom, Handle(150, 197));
        Assert.AreEqual(SelectionHandle.TopLeft, Handle(10, 10));
        Assert.AreEqual(SelectionHandle.TopRight, Handle(290, 10));
        Assert.AreEqual(SelectionHandle.BottomLeft, Handle(10, 190));
        Assert.AreEqual(SelectionHandle.BottomRight, Handle(290, 190));
        // 离角远了是边；再往里是挪
        Assert.AreEqual(SelectionHandle.Left, Handle(3, 20));
        Assert.IsNull(Handle(9, 100));
        Assert.IsNull(Handle(150, 100));
        Assert.IsNull(Handle(15, 15));
        // 很小的钉图中间一半还能挪
        var tiny = new RectD(0, 0, 24, 24);
        Assert.IsNull(PinFrame.ResizeHandle(new PointD(12, 12), tiny));
        Assert.IsNull(PinFrame.ResizeHandle(new PointD(7, 17), tiny));
        Assert.AreEqual(SelectionHandle.TopLeft, PinFrame.ResizeHandle(new PointD(5, 5), tiny));
        Assert.AreEqual(SelectionHandle.Right, PinFrame.ResizeHandle(new PointD(23, 12), tiny));
        // 150% 的屏上同一处（像素乘 1.5）
        Assert.AreEqual(SelectionHandle.TopLeft, PinFrame.ResizeHandle(new PointD(15, 15), new RectD(0, 0, 450, 300), 1.5));
    }

    /// <summary>期望值照 mac ScreenshotBatch7Tests.pinResizeKeepsTheOppositeSide（上下对调）。</summary>
    [TestMethod]
    public void ResizingKeepsTheOppositeSide()
    {
        var rect = new RectD(100, 100, 300, 200);
        Assert.AreEqual((1.5, 100.0, 200.0), PinFrame.Resize(SelectionHandle.Right, rect, new PointD(550, 999)));
        Assert.AreEqual((0.5, 250.0, 300.0), PinFrame.Resize(SelectionHandle.Top, rect, new PointD(0, 200)));
        Assert.AreEqual((2.0, 100.0, 100.0), PinFrame.Resize(SelectionHandle.BottomRight, rect, new PointD(700, 500)));
        Assert.AreEqual((1.0, 400.0, 300.0), PinFrame.Resize(SelectionHandle.TopLeft, rect, new PointD(100, 100)));
        var (factor, _, _) = PinFrame.Resize(SelectionHandle.BottomRight, rect, new PointD(0, 0));
        Assert.IsTrue(factor is > 0 and < 0.01, $"{factor}");
    }

    /// <summary>期望值照 mac ScreenshotBatch7Tests.pinFrameFollowsPointerWhileDragging。</summary>
    [TestMethod]
    public void FrameFollowsThePointerWhileDragging()
    {
        var stale = new RectD(100, 100, 300, 200);
        var mouse = new PointD(400, 260);
        Assert.AreEqual(new RectD(250, 170, 300, 200), PinFrame.Dragged(stale, new PointD(150, 90), mouse));
        Assert.AreEqual(stale, PinFrame.Dragged(stale, null, mouse));
    }

    [TestMethod]
    public void ArrowsNeverLoseThePin()
    {
        var screens = new[] { (new RectD(0, 0, 1920, 1080), 1.0), (new RectD(1920, 0, 2880, 1800), 1.5) };
        bool May(double fromX, double toX) => PinFrame.MayNudge(new RectD(fromX, 100, 200, 100), new RectD(toX, 100, 200, 100), screens);
        Assert.IsTrue(May(100, 99));
        // 左边只剩 12 点看得见：再往左就整个出去了，不动；往回照常
        Assert.IsTrue(May(-186, -187));
        Assert.IsFalse(May(-187, -188));
        Assert.IsTrue(May(-187, -186));
        // 跨到右边那块屏接着走；那块屏的 12 点是 18 个像素
        Assert.IsTrue(May(1900, 1910));
        Assert.IsFalse(May(4781, 4782));
        // 已经整个在外面的（屏拔了）往哪挪都行
        Assert.IsTrue(May(-900, -901));
        Assert.IsTrue(May(-900, -899));
    }

    [TestMethod]
    public void ScalingKeepsTheCenter()
    {
        Assert.AreEqual(new RectD(98, 99, 204, 102), PinFrame.Scaled(new RectD(100, 100, 200, 100), 1.02));
        var from = new RectD(0, 0, 100, 50);
        var to = new RectD(10, 20, 200, 100);
        Assert.AreEqual(from, PinFrame.Lerp(from, to, 0));
        Assert.AreEqual(to, PinFrame.Lerp(from, to, 1));
        Assert.AreEqual(new RectD(5, 10, 150, 75), PinFrame.Lerp(from, to, 0.5));
    }
}
