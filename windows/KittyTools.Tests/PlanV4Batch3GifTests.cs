// 转 GIF 的单测：GIF 结构（头 / 循环扩展 / 两帧 / 尾）、缩放和帧数（三档）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class GifWriterTests
{
    private static byte[] Frame(int width, int height, byte b, byte g, byte r)
    {
        var bgra = new byte[width * height * 4];
        for (var index = 0; index < bgra.Length; index += 4)
        {
            bgra[index] = b;
            bgra[index + 1] = g;
            bgra[index + 2] = r;
            bgra[index + 3] = 255;
        }

        return bgra;
    }

    [TestMethod]
    public void WritesGif89aWithLoopAndFrames()
    {
        using var stream = new MemoryStream();
        using (var writer = new GifWriter(stream, 8, 8, 10))
        {
            writer.AddFrame(Frame(8, 8, 0, 0, 255));
            writer.AddFrame(Frame(8, 8, 0, 255, 0));
            writer.Finish();
        }

        var bytes = stream.ToArray();
        CollectionAssert.AreEqual("GIF89a"u8.ToArray(), bytes[..6]);
        Assert.AreEqual(0x3B, bytes[^1]);
        Assert.AreEqual(2, Count(bytes, new byte[] { 0x2C }));
        Assert.IsTrue(Contains(bytes, "NETSCAPE2.0"u8));
    }

    [TestMethod]
    public void EmptyGifStillValid()
    {
        using var stream = new MemoryStream();
        using (var writer = new GifWriter(stream, 4, 4))
        {
            writer.Finish();
        }

        var bytes = stream.ToArray();
        CollectionAssert.AreEqual("GIF89a"u8.ToArray(), bytes[..6]);
        Assert.AreEqual(0x3B, bytes[^1]);
    }

    private static int Count(byte[] haystack, byte[] needle)
    {
        var count = 0;
        for (var index = 0; index <= haystack.Length - needle.Length; index++)
        {
            var match = true;
            for (var inner = 0; inner < needle.Length; inner++)
            {
                if (haystack[index + inner] != needle[inner])
                {
                    match = false;
                    break;
                }
            }

            if (match)
            {
                count++;
            }
        }

        return count;
    }

    private static bool Contains(byte[] haystack, ReadOnlySpan<byte> needle)
        => haystack.AsSpan().IndexOf(needle) >= 0;
}

[TestClass]
public sealed class GifRulesTests
{
    /// <summary>PLAN-v43 起照 mac VideoExportTests.sizeCapsWidthAt960：宽超过 960 才缩、高取偶数（原来是长边 800）。</summary>
    [TestMethod]
    public void CapsWidthAt960()
    {
        Assert.AreEqual((960, 540), GifRules.TargetSize(1280, 720));
        Assert.AreEqual((960, 624), GifRules.TargetSize(3420, 2224));
        // 按比例算出奇数高时取偶数
        Assert.AreEqual((960, 320), GifRules.TargetSize(3000, 1001));
        // 不比原片大：本来就不宽的原样
        Assert.AreEqual((960, 540), GifRules.TargetSize(960, 540));
        Assert.AreEqual((640, 1200), GifRules.TargetSize(640, 1200));
        Assert.AreEqual((1, 1), GifRules.TargetSize(0, 0));
    }

    /// <summary>PLAN-v43 起照 mac VideoExportTests.framesAt15fpsUpTo60Seconds（原来 10 fps、多一帧）。</summary>
    [TestMethod]
    public void FramesAt15FpsUpTo60Seconds()
    {
        Assert.AreEqual(30, GifRules.FrameCount(2));
        // 超过 60 s 只转前 60 s
        Assert.AreEqual(900, GifRules.FrameCount(95.4));
        // 浮点误差别多出或少掉一帧：1.4 s 是 21 帧
        Assert.AreEqual(21, GifRules.FrameCount(1.4));
        // 不到一帧也给一帧；什么都没有就没有
        Assert.AreEqual(1, GifRules.FrameCount(0.03));
        Assert.AreEqual(0, GifRules.FrameCount(0));
    }

    /// <summary>三档（PLAN-v76，mac VideoExportTests.sizesDriveFramesAndWidth）：中就是原来的 960 / 15 fps；帧数、尺寸跟着档走，比这一档窄的原样。</summary>
    [TestMethod]
    public void SizesDriveFramesAndWidth()
    {
        var sizes = new[] { GifSize.Small, GifSize.Medium, GifSize.Large };
        CollectionAssert.AreEqual(
            new[] { (640, 360), (960, 540), (1440, 810) }, sizes.Select(size => GifRules.TargetSize(2560, 1440, size)).ToArray());
        Assert.AreEqual((800, 601), GifRules.TargetSize(800, 601, GifSize.Large));
        CollectionAssert.AreEqual(new[] { 20, 30, 40 }, sizes.Select(size => GifRules.FrameCount(2, size)).ToArray());
        CollectionAssert.AreEqual(new[] { 600, 900, 1200 }, sizes.Select(size => GifRules.FrameCount(95, size)).ToArray());
        CollectionAssert.AreEqual(new[] { 10, 7, 5 }, sizes.Select(size => GifRules.FrameDelay(size)).ToArray());
        // 没存过、存了不认识的都是中；存了就用存的
        Assert.AreEqual(GifSize.Medium, GifRules.Size(null));
        Assert.AreEqual(GifSize.Medium, GifRules.Size("huge"));
        CollectionAssert.AreEqual(sizes, sizes.Select(size => GifRules.Size(GifRules.Key(size))).ToArray());
        Assert.AreEqual("小（最宽 640）", GifRules.MenuTitle(GifSize.Small));
        Assert.AreEqual("大（最宽 1440）", GifRules.MenuTitle(GifSize.Large));
    }

    [TestMethod]
    public void NearestScaleCopiesCorners()
    {
        var source = new byte[]
        {
            1, 2, 3, 255, 4, 5, 6, 255,
            7, 8, 9, 255, 10, 11, 12, 255,
        };
        var scaled = GifRules.NearestScale(source, 2, 2, 4, 4);
        Assert.AreEqual(4 * 4 * 4, scaled.Length);
        Assert.AreEqual(1, scaled[0]);
        Assert.AreEqual(4, scaled[3 * 4]);
        Assert.AreEqual(7, scaled[12 * 4]);
        Assert.AreEqual(10, scaled[15 * 4]);
    }
}
