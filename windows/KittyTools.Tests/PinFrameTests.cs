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
}
