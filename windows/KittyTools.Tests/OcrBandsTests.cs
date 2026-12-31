// 长图切段识字（Core OcrBands）：切成哪几段、各段认出来的行怎么接。样本和期望值照 mac OCRBandTests（41cd47d1），mac 的 y 原点在左下、
// 这里在左上，已经翻过来。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class OcrBandsTests
{
    [TestMethod]
    public void OnlyTallImagesAreCut()
    {
        // 期望值照 mac bandRows：普通截图、横着的长条不切
        CollectionAssert.AreEqual(new[] { (0, 1800) }, OcrBands.Rows(2880, 1800));
        CollectionAssert.AreEqual(new[] { (0, 3000) }, OcrBands.Rows(6000, 3000));
        CollectionAssert.AreEqual(new[] { (0, 2560) }, OcrBands.Rows(1400, 2560));
        foreach (var height in new[] { 2561, 3000, 12_000, 30_000 })
        {
            var rows = OcrBands.Rows(1400, height);
            Assert.AreEqual(0, rows[0].Top);
            Assert.AreEqual(height, rows[^1].Top + rows[^1].Height);
            Assert.IsTrue(rows.All(row => row.Height is <= OcrBands.BandHeight and > OcrBands.BandOverlap), $"{height}");
            for (var index = 1; index < rows.Count; index++)
            {
                Assert.AreEqual(OcrBands.BandOverlap, rows[index - 1].Top + rows[index - 1].Height - rows[index].Top, $"{height}");
            }
        }
    }

    [TestMethod]
    public void EmptyBandsAreHalved()
    {
        Assert.AreEqual(((0, 688), (592, 688)), OcrBands.Halves(0, 1280));
        Assert.IsNull(OcrBands.Halves(0, 384));
        Assert.IsNotNull(OcrBands.Halves(0, 385));
    }

    [TestMethod]
    public void BandsAreStitched()
    {
        // 期望值照 mac stitching：整张 1000 行，上一段管到 500 行、下一段从 400 行开始
        static OcrLine Line(string text, double y, double height = 30, double x = 0)
            => new(text, new RectD(x, 1000 - y - height, 400, height));
        static string Stitch(OcrLine[] above, OcrLine[] below)
            => string.Concat(OcrBands.Stitch(new (double, IReadOnlyList<OcrLine>)[] { (500, above), (1000, below) }, 100).Select(line => line.Text));

        // 两段都看全的只留一份；上一段切断的（贴着下沿）用下一段里完整的；下一段里切断的（贴着上沿）用上一段的
        Assert.AreEqual("一二三四五", Stitch(
            new[] { Line("一", 700), Line("二", 580), Line("三", 540), Line("半", 500, 12) },
            new[] { Line("二半", 580, 18), Line("三", 541), Line("四", 490), Line("五", 300) }));
        // 并排的另一栏不算同一行
        Assert.AreEqual("左右", Stitch(new[] { Line("左", 540) }, new[] { Line("左", 540), Line("右", 540, x: 500) }));
        // 比叠着的那一截还高的大字：两段都切断了，留上一段的，不能两头都丢
        Assert.AreEqual("大", Stitch(new[] { Line("大", 500, 200) }, new[] { Line("大", 440, 160) }));
        // 最后一段的下沿是图的底边，不算切断
        Assert.AreEqual("底", Stitch(Array.Empty<OcrLine>(), new[] { Line("底", 0) }));
    }
}
