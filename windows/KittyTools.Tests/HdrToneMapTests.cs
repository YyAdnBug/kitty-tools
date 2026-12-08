// HDR 屏截图不过曝（2026-12-08 用户反馈）：Core HdrToneMap 的 SDR 白读法、SDR 内容来回一个值不差、高光等比压、负值 / NaN / 无穷大。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class HdrToneMapTests
{
    /// <summary>一个像素在 HDR 合成里的样子：线性值，四舍五入到 Half（WGC 给的就是 Half）。</summary>
    private static Half[] Pixel(float r, float g, float b) => [(Half)r, (Half)g, (Half)b, (Half)1f];

    private static byte[] Convert(Half[] rgba, float whiteScale)
    {
        var bgra = new byte[rgba.Length];
        HdrToneMap.ConvertRow(rgba, whiteScale, bgra);
        return bgra;
    }

    [TestMethod]
    public void WhiteLevelIsAMultipleOfEightyNits()
    {
        Assert.AreEqual(1f, HdrToneMap.WhiteScale(1000));
        Assert.AreEqual(3f, HdrToneMap.WhiteScale(3000));
        Assert.AreEqual(6f, HdrToneMap.WhiteScale(6000));
        // 读不到、离谱的：不缩放
        Assert.AreEqual(1f, HdrToneMap.WhiteScale(0));
        Assert.AreEqual(1f, HdrToneMap.WhiteScale(100));
        Assert.AreEqual(1f, HdrToneMap.WhiteScale(1_000_000));
    }

    [TestMethod]
    public void SdrContentComesBackExactlyAtEveryBrightness()
    {
        // 「SDR 内容亮度」80、200、240、480 尼特，外加一个不整的：每个 8 位值放大、存成 Half、再换回来，一个不差
        foreach (var scale in new[] { 1f, 2.5f, 3f, 4.37f, 6f })
        {
            var rgba = new Half[256 * 4];
            for (var value = 0; value < 256; value++)
            {
                var linear = HdrToneMap.Decode((byte)value) * scale;
                rgba[value * 4] = (Half)linear;
                rgba[value * 4 + 1] = (Half)(HdrToneMap.Decode((byte)(255 - value)) * scale);
                rgba[value * 4 + 2] = (Half)linear;
                rgba[value * 4 + 3] = (Half)1f;
            }

            var bgra = Convert(rgba, scale);
            for (var value = 0; value < 256; value++)
            {
                Assert.AreEqual(value, bgra[value * 4], $"B {value} @ {scale}");
                Assert.AreEqual(255 - value, bgra[value * 4 + 1], $"G {255 - value} @ {scale}");
                Assert.AreEqual(value, bgra[value * 4 + 2], $"R {value} @ {scale}");
                Assert.AreEqual(255, bgra[value * 4 + 3]);
            }
        }
    }

    [TestMethod]
    public void WithoutDividingTheOldWayBlowsOutMidTones()
    {
        // 老读法碰到按 HDR 画的内容（不除 SDR 白、直接截）：240 尼特时 sRGB 160 的灰已经成了白——用户看到的过曝
        var gray = HdrToneMap.Decode(160) * 3f;
        Assert.AreEqual(255, HdrToneMap.Encode(gray));
        Assert.AreEqual(160, Convert(Pixel(gray, gray, gray), 3f)[0]);
    }

    [TestMethod]
    public void HighlightsKeepTheirHue()
    {
        // SDR 白 3.0，一个比它亮四倍的橙红高光：最亮的通道到 255，另两个等比缩，还是橙红（各自截会成 255, 255, 191 的浅黄）
        var white = 3f;
        var bgra = Convert(Pixel(4 * white, 2 * white, 0.5f * white), white);
        Assert.AreEqual(255, bgra[2]);
        Assert.AreEqual(HdrToneMap.Encode(0.5f), bgra[1]);
        Assert.AreEqual(HdrToneMap.Encode(0.125f), bgra[0]);
        // 刚好到 SDR 白的不动；白里带一点高光的还是白
        Assert.AreEqual(255, Convert(Pixel(white, white, white), white)[0]);
        CollectionAssert.AreEqual(new byte[] { 255, 255, 255, 255 }, Convert(Pixel(10 * white, 10 * white, 10 * white), white));
    }

    [TestMethod]
    public void OutOfRangeValuesAreSafe()
    {
        // 色域外的负值夹到 0；NaN 当 0；无穷大当最亮
        CollectionAssert.AreEqual(new byte[] { 0, 0, 255, 255 }, Convert(Pixel(1f, -0.2f, -1f), 1f));
        CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 255 }, Convert([Half.NaN, Half.NaN, Half.NaN, Half.NaN], 2f));
        var bgra = Convert([Half.PositiveInfinity, (Half)1f, (Half)0f, (Half)1f], 1f);
        Assert.AreEqual(255, bgra[2]);
        Assert.AreEqual(0, bgra[0]);
        // 白算不出来（0、负）时按 1
        CollectionAssert.AreEqual(Convert(Pixel(0.5f, 0.5f, 0.5f), 1f), Convert(Pixel(0.5f, 0.5f, 0.5f), 0f));
        // 两边长度不一样：只换短的那边那么多，不越界
        var shortRow = new byte[4];
        HdrToneMap.ConvertRow(new Half[12], 1f, shortRow);
        CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 255 }, shortRow);
    }
}
