// 便签图片裁切的几何（Core/Notes/NoteImageCrop.cs），照 mac NoteImageCropTests.swift 的「几何」那一节；mac 的坐标原点在左下角，
// 期望值换成左上角原点（y → 图高 − y − 高）。存新图、裁切层的按键鼠标不在这里。
using KittyTools.Core;
using KittyTools.Core.Notes;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class NoteImageCropTests
{
    [TestMethod]
    public void RatiosListAndOriginal()
    {
        var ratios = NoteImageCrop.Ratios(300, 200);
        CollectionAssert.AreEqual(new[] { "自由", "原比例", "1:1", "4:3", "3:4", "16:9", "9:16" }, ratios.Select(item => item.Title).ToArray());
        Assert.IsNull(ratios[0].Value);
        Assert.AreEqual(1.5, ratios[1].Value);
    }

    /// <summary>选比例：整张图里放得下的最大的框，中心对着现在的框、夹进图；反复换不会越换越小。</summary>
    [TestMethod]
    public void FittedIsTheLargestAroundTheCurrentCenter()
    {
        var whole = new RectD(0, 0, 400, 200);
        Assert.AreEqual(new RectD(100, 0, 200, 200), NoteImageCrop.Fitted(1, whole, whole));
        Assert.AreEqual(200, NoteImageCrop.Fitted(1, new RectD(350, 50, 40, 40), whole).X, "夹进图里");
        var wide = NoteImageCrop.Fitted(16.0 / 9, whole, whole);
        Assert.AreEqual(355.56, wide.Width, 0.01);
        Assert.AreEqual(200, wide.Height);
        var back = NoteImageCrop.Fitted(1, NoteImageCrop.Fitted(4.0 / 3, whole, whole), whole);
        Assert.AreEqual((200d, 200d), (back.Width, back.Height));
    }

    /// <summary>拖把手：自由时拖到哪是哪；锁比例时按比例；小过 16 像素停在上一个；越过对边翻过去。</summary>
    [TestMethod]
    public void ResizedKeepsRatioAndMinimum()
    {
        var whole = new RectD(0, 0, 400, 300);
        var start = new RectD(100, 100, 200, 100);
        var free = NoteImageCrop.Resized(start, start, SelectionHandle.TopRight, new PointD(350, 50), whole, null);
        Assert.AreEqual(new RectD(100, 50, 250, 150), free);
        var square = NoteImageCrop.Resized(start, start, SelectionHandle.TopRight, new PointD(350, 80), whole, 1);
        Assert.AreEqual(square.Width, square.Height);
        Assert.AreEqual((100d, 200d), (square.X, square.Bottom));
        Assert.AreEqual(free, NoteImageCrop.Resized(start, free, SelectionHandle.Right, new PointD(110, 150), whole, null), "10 像素宽：停在上一个");
        Assert.AreEqual(new RectD(40, 100, 60, 100), NoteImageCrop.Resized(start, start, SelectionHandle.Right, new PointD(40, 150), whole, null), "越过左边翻过去");
        // 图本身只有 10 像素高：最小边按图
        var small = new RectD(0, 0, 100, 10);
        Assert.AreEqual(new RectD(50, 0, 50, 10), NoteImageCrop.Resized(small, small, SelectionHandle.Left, new PointD(50, 5), small, null));
    }

    /// <summary>交出去的像素框：四条边各自取整、夹进图；整张图 = 没裁 = null。</summary>
    [TestMethod]
    public void PixelRectRoundsAndClamps()
    {
        Assert.IsNull(NoteImageCrop.PixelRect(new RectD(0, 0, 400, 300), 400, 300));
        Assert.AreEqual((10, 229, 101, 50), NoteImageCrop.PixelRect(new RectD(10.4, 229.4, 100.2, 50), 400, 300));
        Assert.AreEqual((0, 0, 95, 50), NoteImageCrop.PixelRect(new RectD(-5, -50, 100, 100), 400, 300));
        Assert.IsNull(NoteImageCrop.PixelRect(new RectD(10.2, 285, 0.2, 5), 400, 300));
    }
}
