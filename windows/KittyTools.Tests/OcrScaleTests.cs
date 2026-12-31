// 识字前放大（2026-10-29）：按字高定倍数、封顶、双线性缩放。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class OcrScaleTests
{
    [TestMethod]
    public void Bands_CutOnBlankRowsAndCoverEverything()
    {
        // REVIEW G5：长图分段识字。空白行在 95、190：切在空白行之后；找不到空白（search 以内）就硬切在 100
        CollectionAssert.AreEqual(new[] { (0, 96), (96, 95), (191, 59) }, OcrScale.Bands(250, 100, 20, row => row is 95 or 190));
        CollectionAssert.AreEqual(new[] { (0, 100), (100, 100), (200, 50) }, OcrScale.Bands(250, 100, 20, _ => false));
        CollectionAssert.AreEqual(new[] { (0, 80) }, OcrScale.Bands(80, 100, 20, _ => true));
    }

    [TestMethod]
    public void BlankRow_IsOneColorAllTheWay()
    {
        // 3 像素宽、两行：第一行一种颜色（透明度不管），第二行最后一个像素差一点
        byte[] bgra = [9, 8, 7, 255, 9, 8, 7, 0, 9, 8, 7, 255, 9, 8, 7, 255, 9, 8, 7, 255, 9, 8, 6, 255];
        Assert.IsTrue(OcrScale.IsBlankRow(bgra, 12, 0));
        Assert.IsFalse(OcrScale.IsBlankRow(bgra, 12, 1));
    }

    [TestMethod]
    public void PadsWithTheMostCommonEdgeColor()
    {
        // 3 × 2，左上角一个别的颜色：四周补成多数的那种，原图原样在中间（REVIEW R350）
        var bgra = new byte[3 * 2 * 4];
        Array.Fill(bgra, (byte)200);
        bgra[0] = 7;
        var padded = OcrScale.Pad(bgra, 3, 2, 2);
        Assert.AreEqual(7 * 6 * 4, padded.Length);
        Assert.AreEqual(200, padded[0]);
        Assert.AreEqual(200, padded[^1]);
        Assert.AreEqual(7, padded[(2 * 7 + 2) * 4]);
        Assert.AreEqual(1, padded.Count(value => value == 7));
        Assert.AreEqual((1 + 32) * (1 + 32) * 4, OcrScale.Pad(new byte[4], 1, 1, 16).Length);
    }

    [TestMethod]
    public void OnlySmallImagesGetMarginAndRetries()
    {
        Assert.IsTrue(OcrScale.NeedsMargin(600, 24));
        Assert.IsFalse(OcrScale.NeedsMargin(64, 64));
        Assert.IsFalse(OcrScale.NeedsMargin(0, 24));
        CollectionAssert.AreEqual(new[] { 3.0, 4, 5, 6 }, OcrScale.Retries(80, 50, 10000).ToList());
        CollectionAssert.AreEqual(new[] { 3.0, 4 }, OcrScale.Retries(2000, 50, 9000).ToList());
        Assert.AreEqual(0, OcrScale.Retries(1200, 800, 10000).Count);
    }

    [TestMethod]
    public void ScalesSmallTextTowardsIdealHeight()
    {
        Assert.AreEqual(2.5, OcrScale.Factor(16, 600, 200, 10000), 1e-9);
    }

    [TestMethod]
    public void LeavesLargeTextAlone()
    {
        Assert.AreEqual(1, OcrScale.Factor(40, 600, 200, 10000));
        Assert.AreEqual(1, OcrScale.Factor(36, 600, 200, 10000));
        Assert.AreEqual(1, OcrScale.Factor(90, 600, 200, 10000));
    }

    [TestMethod]
    public void TriesDoubleWhenNothingWasRecognized()
    {
        Assert.AreEqual(2, OcrScale.Factor(0, 300, 40, 10000), 1e-9);
    }

    [TestMethod]
    public void CapsByFactorDimensionAndPixels()
    {
        Assert.AreEqual(OcrScale.MaxFactor, OcrScale.Factor(5, 100, 50, 10000), 1e-9);
        Assert.AreEqual(2, OcrScale.Factor(10, 5000, 100, 10000), 1e-9);
        // 3000 × 2000 放 2 倍是 2400 万像素：按 1600 万封顶。
        Assert.AreEqual(Math.Sqrt(16_000_000.0 / 6_000_000), OcrScale.Factor(20, 3000, 2000, 10000), 1e-9);
    }

    [TestMethod]
    public void ResizesBilinearly()
    {
        // 1 × 2 的黑白两格放大到 4 × 2：中间两列是过渡色，两头是原色。
        var source = new byte[] { 0, 0, 0, 255, 200, 200, 200, 255 };
        var result = OcrScale.Resize(source, 2, 1, 4, 2);
        Assert.AreEqual(4 * 2 * 4, result.Length);
        Assert.AreEqual(0, result[0]);
        Assert.AreEqual(50, result[4]);
        Assert.AreEqual(150, result[8]);
        Assert.AreEqual(200, result[12]);
        Assert.AreEqual(255, result[15]);
        CollectionAssert.AreEqual(result[..16], result[16..]);
    }
}
