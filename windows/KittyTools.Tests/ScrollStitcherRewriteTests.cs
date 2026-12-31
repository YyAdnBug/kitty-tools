// 长截图拼接 0.12.0 那几步的单测（PLAN-v51 C1）：照 mac ScrollStitcherRewriteTests.swift 逐条搬样张和期望值——「网页模型清单」那样的
// 表格页面（吸顶表头 + 斑马纹 + 每条记录一个小色块 + 小数像素滚动），每条记录只有一个单色小块不同的表格，整页重复、只有一列行号能区分的
// 宽表：对得上的接在对的位移上，两帧没有重叠的一律报对不上、不误接。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ScrollStitcherRewriteTests
{
    private const int Width = 160;
    private const int Height = 200;
    private const int Header = 24;
    private const int Scrollbar = 8;
    private const int PageRows = 4000;

    /// <summary>固定种子的 SplitMix64（同 mac 测试的 SeededGenerator）。</summary>
    private sealed class Rng(ulong state)
    {
        private ulong _state = state;

        public ulong Next()
        {
            _state += 0x9E3779B97F4A7C15;
            var z = _state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
            return z ^ (z >> 31);
        }
    }

    // —— 样张。页面一个像素一个灰度（mac 三个通道一样）。

    /// <summary>
    /// 模型清单页：每 16 行一条记录——两行浅灰的斑马底（第一行上有分隔线）+ 8 行高的「型号」色块，位置和深浅随记录号变化。
    /// 色块里同一列上下一样（像文字那样纵向连续）。blockWidth 16 是窄色块：大片共同的白底会把逐像素吻合率抬过九成。
    /// </summary>
    private static readonly byte[] Page = MakePage(80);

    private static readonly byte[] NarrowPage = MakePage(16);

    /// <summary>窄色块那一页，白底换成浅灰（#F9F9F9）：大片平坦的浅灰同样不能当证据。</summary>
    private static readonly byte[] GrayNarrowPage = Array.ConvertAll(NarrowPage, value => value == 255 ? (byte)249 : value);

    /// <summary>色块里每个像素各是各的噪声：小数像素重画后逐字节对不上，要靠行签名那一步接。</summary>
    private static readonly byte[] NoisyPage = MakeNoisyPage();

    /// <summary>斑马底和分隔线。</summary>
    private static byte[] Striped()
    {
        var page = new byte[Width * PageRows];
        Array.Fill(page, (byte)255);
        for (var y = 0; y < PageRows; y++)
        {
            if (y % 16 >= 2)
            {
                continue;
            }

            for (var x = 0; x < Width; x++)
            {
                var line = y % 16 == 0 && x is >= 4 and < Width - Scrollbar - 4 && x % 3 == 0;
                page[y * Width + x] = (byte)(line ? 210 : 244);
            }
        }

        return page;
    }

    private static byte Noise(Rng rng, int gray) => (byte)Math.Clamp(gray + (int)(rng.Next() % 41) - 20, 0, 255);

    private static byte[] MakePage(int blockWidth)
    {
        var page = Striped();
        for (var record = 0; record < PageRows / 16; record++)
        {
            var left = 8 + record * 37 % (Width - Scrollbar - blockWidth - 10);
            var gray = 40 + record * 53 % 160;
            var rng = new Rng((ulong)record * 7919 + 99);
            for (var x = left; x < left + blockWidth; x++)
            {
                var value = Noise(rng, gray);
                for (var row = 4; row < 12; row++)
                {
                    page[(record * 16 + row) * Width + x] = value;
                }
            }
        }

        return page;
    }

    private static byte[] MakeNoisyPage()
    {
        var page = Striped();
        var rng = new Rng(99);
        for (var y = 0; y < PageRows; y++)
        {
            if (y % 16 is < 4 or >= 12)
            {
                continue;
            }

            var record = y / 16;
            var left = 8 + record * 37 % (Width - Scrollbar - 90);
            for (var x = left; x < left + 80; x++)
            {
                page[y * Width + x] = Noise(rng, 40 + record * 53 % 160);
            }
        }

        return page;
    }

    private static int Gray(int value) => unchecked((int)0xFF000000) | value * 0x010101;

    /// <summary>滚到 offset 的一帧的像素：带半像素时每行是相邻两行的平均（像网页按小数位置重画），最上面盖着吸顶表头。</summary>
    private static int[] FramePixels(double offset, byte[] page)
    {
        var top = (int)offset;
        var mixed = offset != top;
        var pixels = new int[Width * Height];
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                var index = (top + y) * Width + x;
                var value = mixed ? (page[index] + page[index + Width]) / 2 : page[index];
                if (y < Header)
                {
                    value = y is >= 8 and < 14 && x is >= 10 and < 60 && (x * 7 + y) % 5 == 0 ? 230 : 60;
                }

                pixels[y * Width + x] = Gray(value);
            }
        }

        return pixels;
    }

    private static ScrollFrame Frame(double offset, byte[] page) => new(Width, Height, FramePixels(offset, page), Scrollbar);

    private static string Attempts(ScrollCanvas canvas) => string.Join(", ", canvas.LastAttempts);

    /// <summary>对不上：不接，也不是「画面没动」，长图高度不变。</summary>
    private static void ExpectLost(ScrollCanvas canvas, ScrollFrame next, string what, ScrollDirection? direction = null)
    {
        var before = canvas.Height;
        Assert.IsFalse(canvas.Append(next, direction), $"{what} 误接成 {canvas.LastShift}：{Attempts(canvas)}");
        Assert.AreEqual(ScrollStep.Lost, canvas.Step, what);
        Assert.AreEqual(before, canvas.Height, what);
    }

    // —— 斑马表

    [TestMethod]
    public void StitchesZebraTableExactly()
    {
        // 整像素滚动逐像素核对：最上面是吸顶表头，往下是页面正文，对得上说明没接错行。
        var canvas = new ScrollCanvas(Frame(0, Page));
        foreach (var offset in new[] { 32, 64, 96, 128, 160, 192 })
        {
            Assert.IsTrue(canvas.Append(Frame(offset, Page)), $"滚到 {offset} 没对上：{Attempts(canvas)}");
        }

        var result = canvas.Compose();
        Assert.AreEqual(192 + Height, result.Height);
        for (var y = Header; y < result.Height; y++)
        {
            for (var x = 0; x < Width - Scrollbar; x++)
            {
                if (result.Pixels[y * Width + x] != Gray(Page[y * Width + x]))
                {
                    Assert.Fail($"第一处不一致在第 {y} 行");
                }
            }
        }
    }

    /// <summary>每一帧都要接上，长图长度差不出一两行（接错行会多 / 少一条记录）。</summary>
    private static void StitchHalfPixels(byte[] page)
    {
        var canvas = new ScrollCanvas(Frame(0, page));
        foreach (var offset in new[] { 41.5, 83, 124.5, 166, 207.5, 249, 290.5, 332, 373.5 })
        {
            var before = canvas.Height;
            Assert.IsTrue(canvas.Append(Frame(offset, page)), $"滚到 {offset} 没对上：{Attempts(canvas)}");
            Assert.IsTrue(canvas.Height > before, $"滚到 {offset} 没长");
        }

        Assert.IsTrue(Math.Abs(canvas.Height - (373 + Height)) <= 3, $"长图 {canvas.Height} 行，应约 {373 + Height}");
    }

    [TestMethod]
    public void StitchesZebraTableAtHalfPixels() => StitchHalfPixels(Page);

    [TestMethod]
    public void StitchesNarrowZebraTableAtHalfPixels() => StitchHalfPixels(NarrowPage);

    [TestMethod]
    [DataRow(764.5)]
    [DataRow(1828.5)]
    public void RejectsDisjointZebraFrames(double offset)
    {
        // 两帧正文完全没有重叠（滚太快）时不能接：接错会让整张长图的顺序乱掉，宁可报对不上。
        ExpectLost(new ScrollCanvas(Frame(0, Page)), Frame(offset, Page), $"滚到 {offset}");
    }

    [TestMethod]
    public void StitchesZebraTableAcrossHalfRecord()
    {
        var canvas = new ScrollCanvas(Frame(0, Page));
        Assert.IsTrue(canvas.Append(Frame(113.5, Page)), $"0 → 113.5 没对上：{Attempts(canvas)}");
        Assert.IsTrue(canvas.LastShift is 113 or 114, $"滚了 {canvas.LastShift} 行");
    }

    [TestMethod]
    public void NoisyZebraTableAcrossHalfRecordUsesSignature()
    {
        // 这一页前面几步都接不上，专门锁住行签名那一步还在。
        var canvas = new ScrollCanvas(Frame(0, NoisyPage));
        var prepared = canvas.Prepare(Frame(113.5, NoisyPage));
        Assert.AreEqual(Height, canvas.Height, "准备一帧不动画布");
        Assert.IsTrue(canvas.Apply(prepared), $"0 → 113.5 没对上：{Attempts(canvas)}");
        Assert.IsTrue(canvas.LastShift is 113 or 114, $"滚了 {canvas.LastShift} 行");
        Assert.AreEqual("sig", canvas.LastAttempts[^1].Step);
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void ShortHalfPixelOverlap(bool up, bool mixedFirst)
    {
        // 正文 176 行，跳过 136 行只剩约 40 行重叠，进不了行签名要的四分之一屏；混色在前一帧、后一帧，往下、往上四种组合。
        var from = (up ? 136 : 0) + (mixedFirst ? 0.5 : 0);
        var to = (up ? 0 : 136) + (mixedFirst ? 0 : 0.5);
        var canvas = new ScrollCanvas(Frame(from, NoisyPage));
        Assert.IsTrue(canvas.Append(Frame(to, NoisyPage)), $"{from} → {to} 没对上：{Attempts(canvas)}");
        Assert.AreEqual(Height + 136, canvas.Height);
        Assert.AreEqual(up ? -136 : 136, canvas.LastShift);
        Assert.AreEqual("half", canvas.LastAttempts[^1].Step);
    }

    [TestMethod]
    public void HalfPixelAtBottomOfTable()
    {
        // 前一帧停在 5688.5，最后一帧到底是 5856：还重叠约 632 行，分段和签名都认不出重复的笔画，半像素核对也不能把重叠长的候选排除。
        const int height = 880;
        static ScrollFrame Table(int offset, bool mixed)
        {
            var gray = new int[Width * (height + 1)];
            Array.Fill(gray, 255);
            for (var y = 80; y <= height; y++)
            {
                var row = offset + y - 80;
                var line = row % 64;
                if (line is < 16 or >= 48)
                {
                    continue;
                }

                for (var x = 0; x < Width; x++)
                {
                    // 只有左边的行号随记录变化。
                    var number = x < 32 ? row / 64 : 0;
                    gray[y * Width + x] = (x * 11 + line * 3 + number * 7) % 23 < 9 ? 30 + line % 16 : 250;
                }
            }

            var pixels = new int[Width * height];
            for (var index = 0; index < pixels.Length; index++)
            {
                pixels[index] = Gray(mixed && index >= 80 * Width ? (gray[index] + gray[index + Width]) / 2 : gray[index]);
            }

            return new ScrollFrame(Width, height, pixels, Scrollbar);
        }

        var upper = Table(5688, mixed: true);
        var lower = Table(5856, mixed: false);
        foreach (var (first, next, shift) in new[] { (upper, lower, 168), (lower, upper, -168) })
        {
            var canvas = new ScrollCanvas(first);
            Assert.IsTrue(canvas.Append(next), $"{shift} 没对上：{Attempts(canvas)}");
            Assert.AreEqual(height + 168, canvas.Height, $"{shift}");
            Assert.AreEqual(shift, canvas.LastShift);
            Assert.AreEqual("half", canvas.LastAttempts[^1].Step, $"{shift}");
        }
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(-1)]
    public void SignatureRefusesShiftAgainstHeading(int heading)
    {
        ScrollDirection? direction = heading switch { 1 => ScrollDirection.Down, -1 => ScrollDirection.Up, _ => null };
        // 期望值照 mac signatureRefusesShiftAgainstHeading：改一个像素，半像素那一步整块核对过不了，只剩行签名认得出 113；
        // 自动滚动正往上滚时，签名认出来的往下的位移不接（日志照记）。
        var pixels = FramePixels(113.5, NoisyPage);
        pixels[50 * Width + 80] ^= 0x808080;
        var next = new ScrollFrame(Width, Height, pixels, Scrollbar);
        var canvas = new ScrollCanvas(Frame(0, NoisyPage));
        if (heading < 0)
        {
            ExpectLost(canvas, next, "反着滚", direction);
        }
        else
        {
            Assert.IsTrue(canvas.Append(next, direction), Attempts(canvas));
            Assert.IsTrue(canvas.LastShift is 113 or 114, $"滚了 {canvas.LastShift} 行");
            Assert.AreEqual("sig", canvas.LastAttempts[^1].Step);
        }

        Assert.IsTrue(canvas.LastAttempts.Any(attempt => attempt.Step == "sig" && attempt.Dy is 113 or 114), Attempts(canvas));
    }

    [TestMethod]
    public void ExactHalfPixelStillCorrectsHeading()
    {
        // 期望值照 mac exactHalfPixelStillCorrectsHeading：逐像素对得上的不拦——应用真的往反方向动了，照实接
        var canvas = new ScrollCanvas(Frame(0, NoisyPage));
        Assert.IsTrue(canvas.Append(Frame(113.5, NoisyPage), ScrollDirection.Up), Attempts(canvas));
        Assert.AreEqual(113, canvas.LastShift);
        Assert.AreEqual("half", canvas.LastAttempts[^1].Step);
    }

    [TestMethod]
    public void RejectsInconsistentHalfPixelOverlap()
    {
        // 在重叠区的另一端只改一个像素：不许靠大量共同的背景掩盖矛盾。拒接后原样的那一帧还接得上。
        var pixels = FramePixels(136.5, NoisyPage);
        pixels[(Header + 34) * Width + Width - Scrollbar - 1] ^= 128;
        var canvas = new ScrollCanvas(Frame(0, NoisyPage));
        ExpectLost(canvas, new ScrollFrame(Width, Height, pixels, Scrollbar), "改了一个像素");
        Assert.IsTrue(canvas.Append(Frame(136.5, NoisyPage)), Attempts(canvas));
        Assert.AreEqual(Height + 136, canvas.Height);
    }

    // —— 窄色块：大片共同的白底、浅灰底不算证据

    [TestMethod]
    [DataRow(764.5)]
    [DataRow(997.5)]
    [DataRow(1009.5)]
    [DataRow(1828.5)]
    [DataRow(2780.5)]
    public void NarrowSignatureRejectsDisjointFrames(double offset)
    {
        // 直接测行签名这一层：「九成像素吻合」的判据就在这里，不受前面几步接不接的影响。
        Assert.IsNull(ScrollOverlap.MatchDisplacement(Frame(0, NarrowPage), Frame(offset, NarrowPage)), $"滚到 {offset} 误接");
    }

    [TestMethod]
    [DataRow(1733.5)]
    [DataRow(1735.5)]
    public void GrayNarrowRejectsDisjointFrames(double offset)
    {
        // 行签名这一层（249 当成有内容时会误接 −11 / −9）和走完整个拼接，都不能接。
        var (first, next) = (Frame(0, GrayNarrowPage), Frame(offset, GrayNarrowPage));
        Assert.IsNull(ScrollOverlap.MatchDisplacement(first, next), $"滚到 {offset} 误接");
        ExpectLost(new ScrollCanvas(first), next, $"滚到 {offset}");
    }

    [TestMethod]
    public void NarrowSignatureSweepRejectsDisjointFrames()
    {
        // 没有重叠的位移挨个扫一遍：接不上可以，误接会让长图里出现重复的内容。
        var first = Frame(0, NarrowPage);
        for (var offset = 220.5; offset < 3600; offset += 40)
        {
            Assert.IsNull(ScrollOverlap.MatchDisplacement(first, Frame(offset, NarrowPage)), $"滚到 {offset} 误接");
        }
    }

    [TestMethod]
    [DataRow(272.5)]
    [DataRow(2544.5)]
    [DataRow(2576.5)]
    public void RejectsFalseFuzzyLead(double offset)
    {
        // 恰好错开整条记录：容差投票的第一名超过第二名两倍，笔画仍然对不上。
        ExpectLost(new ScrollCanvas(Frame(0, NarrowPage)), Frame(offset, NarrowPage), $"滚到 {offset}");
    }

    // —— 每条记录只有一个单色小块不同

    private static readonly int[] ChipColors =
        [1, 2, 3, 4, 5, 1, 6, 7, 0, 3, 2, 3, 4, 1, 2, 2, 4, 2, 7, 0, 6, 2, 4, 5, 6, 3, 0, 4, 7, 7, 2, 6];

    /// <summary>
    /// 每条记录的文字和底色都相同，只有一个连续 10 行、宽 4 像素的色块不同（只差蓝色那个通道）；periodic：色块三种颜色轮着来。
    /// 色块超过整行投票的重复上限，按整条记录滚动时文字还会留在原处。
    /// </summary>
    private static ScrollFrame ChipFrame(int offset, bool periodic = false)
    {
        var pixels = new int[Width * Height];
        Array.Fill(pixels, Gray(255));
        for (var y = Header; y < Height; y++)
        {
            var row = y - Header + offset;
            var color = periodic ? row / 16 % 3 : ChipColors[row / 16];
            if (row % 16 < 10)
            {
                for (var x = 8; x < 12; x++)
                {
                    pixels[y * Width + x] = unchecked((int)0xFFFFFF00) | (20 + 30 * color);
                }

                continue;
            }

            for (var x = 24; x < 140; x++)
            {
                if ((x * 7 + row % 16) % 13 < 4)
                {
                    pixels[y * Width + x] = Gray(36);
                }
            }
        }

        return new ScrollFrame(Width, Height, pixels, Scrollbar);
    }

    [TestMethod]
    public void StitchesSingleChipRows()
    {
        var canvas = new ScrollCanvas(ChipFrame(0));
        ExpectLost(canvas, ChipFrame(259), "滚到 259");
        var previous = 0;
        // 0 → 80 恰好首尾各有一条记录同色，去掉后正文里只剩四块重叠。
        foreach (var offset in new[] { 80, 0, 37, 69, 37, 0, 80 })
        {
            Assert.IsTrue(canvas.Append(ChipFrame(offset)), $"从 {previous} 滚到 {offset} 没对上：{Attempts(canvas)}");
            Assert.AreEqual(offset - previous, canvas.LastShift, $"从 {previous} 滚到 {offset}");
            previous = offset;
        }

        // 来回滚了一趟，长图还是第一帧 + 滚到 80 那一帧的最后 80 行。
        CollectionAssert.AreEqual(
            ChipFrame(0).Pixels.Concat(ChipFrame(80).Pixels.Skip((Height - 80) * Width)).ToArray(), canvas.Compose().Pixels);
    }

    [TestMethod]
    public void RejectsAmbiguousChipPattern()
    {
        // 色块三种颜色轮着来：好几个位移都成立，不能靠票多、也不能靠滚动方向挑。
        foreach (var direction in new ScrollDirection?[] { null, ScrollDirection.Down, ScrollDirection.Up })
        {
            ExpectLost(new ScrollCanvas(ChipFrame(0, periodic: true)), ChipFrame(11, periodic: true), $"滚到 11 {direction}", direction);
        }
    }

    // —— 整页重复，只有几个像素能区分

    [TestMethod]
    public void RejectsDifferentGlyphsWithIdenticalBrightness()
    {
        // 在同一 16 像素段里把笔画横移，亮度和不变：分段复核的几个位移全是零误差，会把 +9 错认成 −31。拒接后还要能从原来的那一帧继续拼。
        static ScrollFrame Table(int offset, bool changed)
        {
            const int width = 640;
            var pixels = new int[width * Height];
            Array.Fill(pixels, Gray(255));
            for (var y = 0; y < Height; y++)
            {
                var row = (y + offset) % 40;
                if (row >= 16)
                {
                    continue;
                }

                for (var x = 0; x < width; x++)
                {
                    if (x < 24 ? (changed ? x < 6 : x is >= 8 and < 14) : (x * 7 + row * 3) % 41 < 12)
                    {
                        pixels[y * width + x] = Gray(42);
                    }
                }
            }

            return new ScrollFrame(width, Height, pixels);
        }

        var canvas = new ScrollCanvas(Table(0, changed: false));
        ExpectLost(canvas, Table(9, changed: true), "换了字");
        Assert.AreEqual(0, canvas.LastShift);
        Assert.IsTrue(canvas.Append(Table(9, changed: false), ScrollDirection.Down), Attempts(canvas));
        Assert.AreEqual(Height + 9, canvas.Height);
    }

    [TestMethod]
    [DataRow(32)]
    [DataRow(901)]
    public void ChecksNarrowColumnAcrossWideTable(int column)
    {
        // 宽表里大部分文字完全重复，只有一列里的几个像素能区分记录。那一列在左边、在第 800 像素以外：共同的笔画不能稀释差异，
        // 取样也不会漏掉最右那几列。
        ScrollFrame Table(int offset, bool changed, bool half)
        {
            const int width = 1024;
            var gray = new int[width * (Height + 1)];
            Array.Fill(gray, 255);
            for (var y = 0; y <= Height; y++)
            {
                var row = y + offset;
                if (row % 20 is < 4 or >= 14)
                {
                    continue;
                }

                for (var x = 0; x < width; x++)
                {
                    if (x >= column && x < column + 6 ? changed : (x * 7 + row / 20 * 3) % 13 < 4)
                    {
                        gray[y * width + x] = 42;
                    }
                }
            }

            var pixels = new int[width * Height];
            for (var index = 0; index < pixels.Length; index++)
            {
                pixels[index] = Gray(half ? (gray[index] + gray[index + width]) / 2 : gray[index]);
            }

            return new ScrollFrame(width, Height, pixels);
        }

        var first = Table(0, changed: false, half: false);
        foreach (var changed in new[] { false, true })
        {
            // 回到整像素时混色在上一帧，倒过来还得认出同一个重叠区。
            var next = Table(41, changed, half: true);
            var forward = ScrollOverlap.MatchDisplacement(first, next);
            var backward = ScrollOverlap.MatchDisplacement(next, first);
            if (changed)
            {
                Assert.IsNull(forward);
                Assert.IsNull(backward);
                continue;
            }

            Assert.IsTrue(forward is { Dy: 41 or 42 }, $"往下 {forward?.Dy}");
            Assert.IsTrue(backward is { Dy: -41 or -42 }, $"往上 {backward?.Dy}");
        }
    }
}
