// 截图翻译「原位覆盖」的单测（PLAN-v16 S1 / S1b，照 mac ScreenshotOverlayTests）：分段、字号拟合（正文统一一个字号）、行距照原文、
// 去字范围、不压到下一段、邻栏只认整个在右边的、列表记号另画、代码词的匹配；去字（只换字的像素）、取原文字色、行内代码块量出来的样子。
// PLAN-v29 T2（mac PR #69）加了分段前收拾行（数字和短词不剥、胶囊角标和异色图标剥掉、横排菜单拆开）和每段定方向、合批的单测。
// 量字用按字数估的假字体（汉字一个字号宽、别的 0.55）：mac 用真字体，断言挑的是和字体无关的那些。画字在 App 里（Win2D），这里不测。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ScreenshotOverlayTests
{
    private sealed class FakeMeasure : ITextMeasure
    {
        public int LineCount(string text, double width, double fontSize, OverlayCode? code)
            => Math.Max(1, (int)Math.Ceiling(Width(text, fontSize) / Math.Max(1, width)));

        public double Width(string text, double fontSize)
            => text.Sum(ch => OcrText.IsCjk(ch) ? fontSize : fontSize * 0.55);
    }

    private static readonly FakeMeasure Measure = new();

    private static OverlaySegment Segment(string text, OverlayRect box, double lineHeight, int lineCount = 1)
        => new() { Text = text, Box = box, LineHeight = lineHeight, LineCount = lineCount };

    private static List<OverlaySpan> Spans(OverlaySegment[] segments, string[] translations, double width, double height)
        => ScreenshotOverlay.Spans(segments, translations, width, height, Measure);

    [TestMethod]
    public void SegmentsMergeLinesIntoParagraphs()
    {
        // 左上原点的像素行框（mac 用的归一化左下原点换算过来：图 1000 × 500）
        var lines = new[]
        {
            new OcrLine("The quick brown fox", new RectD(100, 50, 800, 25)),
            new OcrLine("jumps over the dog", new RectD(100, 85, 800, 25)),
            new OcrLine("A second paragraph", new RectD(100, 200, 800, 25)),
        };
        var segments = ScreenshotOverlay.Segments(lines, 1000, 500);
        Assert.AreEqual(2, segments.Count);
        Assert.AreEqual("The quick brown fox jumps over the dog", segments[0].Text);
        // 行框并集、翻成左下原点
        Assert.AreEqual(100, segments[0].Box.MinX, 0.01);
        Assert.AreEqual(390, segments[0].Box.MinY, 0.01);
        Assert.AreEqual(800, segments[0].Box.Width, 0.01);
        Assert.AreEqual(60, segments[0].Box.Height, 0.01);
        Assert.AreEqual(25, segments[0].LineHeight, 0.01);
        Assert.AreEqual("A second paragraph", segments[1].Text);
    }

    [TestMethod]
    public void SegmentsJoinChineseWithoutSpacesAndKeepLatinWords()
    {
        var segments = ScreenshotOverlay.Segments(new[]
        {
            new OcrLine("敏捷的棕色狐狸", new RectD(10, 5, 80, 5), new[] { new OcrWord("敏", new RectD(10, 5, 5, 5)) }),
            new OcrLine("跳过了懒狗 total_count：", new RectD(10, 12, 80, 5),
                new[] { new OcrWord("跳", new RectD(10, 12, 5, 5)), new OcrWord("total_count：", new RectD(40, 12, 30, 5)) }),
        }, 100, 100);
        Assert.AreEqual("敏捷的棕色狐狸跳过了懒狗 total_count：", segments.Single().Text);
        // 词只收拉丁字母 / 数字那一截，框翻成左下原点
        var word = segments[0].Words.Single();
        Assert.AreEqual("total_count", word.Text);
        Assert.AreEqual(83, word.Box.MinY, 0.01);
    }

    /// <summary>Windows 的识字在行内代码块那里把一行切成三段「行」：同一排、挨着的接回一行；隔得远的两栏不接。</summary>
    [TestMethod]
    public void RowFragmentsAreMergedBackIntoOneLine()
    {
        var lines = new[]
        {
            new OcrLine("Use", new RectD(40, 100, 40, 22), new[] { new OcrWord("Use", new RectD(40, 100, 40, 22)) }),
            new OcrLine("max_size", new RectD(90, 99, 90, 24), new[] { new OcrWord("max_size", new RectD(90, 99, 90, 24)) }),
            new OcrLine("to limit how many", new RectD(186, 100, 300, 22)),
            new OcrLine("Next line", new RectD(40, 140, 200, 22)),
            new OcrLine("Far column", new RectD(700, 140, 150, 22)),
        };
        var merged = ScreenshotOverlay.MergeRowFragments(lines);
        Assert.AreEqual(3, merged.Count);
        Assert.AreEqual("Use max_size to limit how many", merged[0].Text);
        Assert.AreEqual(40, merged[0].Box.X);
        Assert.AreEqual(486, merged[0].Box.Right);
        Assert.AreEqual(2, merged[0].Words!.Count);
        Assert.AreEqual("Far column", merged[2].Text);
        // 识字给的顺序不是从左到右（实测）：照样按 x 接；接好的行按最早出现的那段排
        var shuffled = ScreenshotOverlay.MergeRowFragments(new[] { lines[3], lines[2], lines[0], lines[1] });
        Assert.AreEqual(2, shuffled.Count);
        Assert.AreEqual("Next line", shuffled[0].Text);
        Assert.AreEqual("Use max_size to limit how many", shuffled[1].Text);
    }

    [TestMethod]
    public void ListItemsStartNewParagraphsAndMeasureTheTextColumn()
    {
        var lines = new[]
        {
            new OcrLine("• first item", new RectD(69, 100, 800, 50)),
            new OcrLine("continues here", new RectD(101, 160, 700, 50)),
            new OcrLine("• second item", new RectD(69, 220, 800, 50)),
        };
        Assert.AreEqual(2, OcrText.Paragraphs(lines).Count);
        var segments = ScreenshotOverlay.Segments(lines, 1000, 1000);
        Assert.AreEqual(2, segments.Count);
        Assert.AreEqual(32, segments[0].Inset, 0.01);
        Assert.AreEqual("• ", OcrText.ListMarker("• first"));
        Assert.AreEqual("1. ", OcrText.ListMarker("1. first"));
        Assert.AreEqual("①", OcrText.ListMarker("①第一"));
        Assert.IsNull(OcrText.ListMarker("first"));
    }

    [TestMethod]
    public void ListMarkerWithoutSpace()
    {
        // PLAN-v18 S12（mac 43931601）：「1.」后面没有空格也算；紧跟着数字、点的不算。
        Assert.AreEqual("1.", OcrText.ListMarker("1.Alt+Shift+A截图"));
        Assert.AreEqual("2.", OcrText.ListMarker("2.等待该区域变成翻译之后的内容"));
        Assert.AreEqual("3)", OcrText.ListMarker("3)ESC"));
        Assert.IsNull(OcrText.ListMarker("1.5倍行距"));
        Assert.IsNull(OcrText.ListMarker("192.168.1.1 是网关"));
        Assert.IsNull(OcrText.ListMarker("1..."));
        Assert.IsNull(OcrText.ListMarker("3.14"));
    }

    [TestMethod]
    public void OrderedListWithoutSpacesSplits()
    {
        // mac orderedListWithoutSpacesSplits 的行框（Vision 归一化、左下原点）换成 1000 × 1000 像素、左上原点：
        // 「使用步骤」、三条记号后面没空格的有序列表、列表后面往左缩回去的一段正文，各成一段；折行接着写（缩进到正文列）的不断。
        static OcrLine Line(string text, double x, double y, double width, double height)
            => new(text, new RectD(x * 1000, (1 - y - height) * 1000, width * 1000, height * 1000));
        var shot = new[]
        {
            Line("使用步骤", 0.0218, 0.8313, 0.0963, 0.1039),
            Line("1.Alt+Shift+A截图", 0.0538, 0.5860, 0.1986, 0.1145),
            Line("2.等待该区域变成翻译之后的内容", 0.0523, 0.4363, 0.3560, 0.1264),
            Line("3.ESC关闭翻译", 0.0521, 0.2919, 0.1698, 0.1222),
            Line("这些步骤是直接在原地显示翻译之后的内容，不是单独显示一个框显示翻译之后的内容。", 0.0233, 0.0479, 0.9009, 0.1198),
        };
        Assert.AreEqual(5, OcrText.Paragraphs(shot).Count);
        var wrapped = new[]
        {
            Line("1.第一条写得很长很长很长很长很长", 0.05, 0.8, 0.4, 0.05),
            Line("接着往下写的折行", 0.075, 0.74, 0.2, 0.05),
            Line("2.第二条", 0.05, 0.68, 0.1, 0.05),
        };
        var paragraphs = OcrText.Paragraphs(wrapped);
        Assert.AreEqual(2, paragraphs.Count);
        CollectionAssert.AreEqual(new[] { "1.第一条写得很长很长很长很长很长", "接着往下写的折行" }, paragraphs[0]);
        CollectionAssert.AreEqual(new[] { "2.第二条" }, paragraphs[1]);
    }

    [TestMethod]
    public void ShortLineAfterALongWordIsNotAParagraphEnd()
    {
        // 「…agent.」后面一整行长的代码词：上一行剩下的地方放不下它，是被挤断的，不算段落结尾
        var lines = new[]
        {
            new OcrLine("This is a long line of text here", new RectD(0, 0, 500, 20)),
            new OcrLine("by agent.", new RectD(0, 24, 300, 20)),
            new OcrLine("total_merged_no_human_change", new RectD(0, 48, 480, 20),
                new[] { new OcrWord("total_merged_no_human_change", new RectD(0, 48, 480, 20)) }),
        };
        Assert.AreEqual(1, OcrText.Paragraphs(lines).Count);
    }

    [TestMethod]
    public void ShortTranslationKeepsTheOriginalSize()
    {
        var segment = Segment("原文", new OverlayRect(100, 400, 300, 30), 30);
        var spans = Spans(new[] { segment }, new[] { "短译文" }, 800, 600);
        Assert.AreEqual(1, spans.Count);
        var span = spans[0];
        Assert.AreEqual(30 * ScreenshotOverlay.FontPerLineHeight, span.FontSize, 0.01);
        Assert.AreEqual(segment.Box.MaxY, span.Frame.MaxY, 0.01);
        Assert.IsTrue(span.Erase.MinY < segment.Box.MinY && span.Erase.MaxY > segment.Box.MaxY);
        Assert.AreEqual(0, span.Frame.MinY);
    }

    [TestMethod]
    public void LongTranslationShrinksInsteadOfOverflowing()
    {
        var segment = Segment("原文", new OverlayRect(100, 400, 300, 30), 30);
        var spans = Spans(new[] { segment }, new[] { string.Concat(Enumerable.Repeat("这是一段很长的译文，得折成好几行才放得下。", 4)) }, 800, 600);
        Assert.AreEqual(1, spans.Count);
        var nominal = 30 * ScreenshotOverlay.FontPerLineHeight;
        Assert.IsTrue(spans[0].FontSize < nominal);
        // 最多缩到基准的四分之三，再多就借下方的空白
        Assert.IsTrue(spans[0].FontSize >= nominal * 0.75 - 0.01);
        Assert.IsTrue(spans[0].Frame.MinY < segment.Box.MinY);
    }

    [TestMethod]
    public void BodyParagraphsShareOneFontSize()
    {
        var segments = new[]
        {
            Segment("A heading", new OverlayRect(40, 900, 400, 60), 60),
            Segment("First paragraph", new OverlayRect(40, 700, 900, 130), 36, 3),
            Segment("Second paragraph", new OverlayRect(40, 500, 900, 140), 41, 3),
            Segment("Third", new OverlayRect(40, 400, 900, 39), 39),
        };
        var spans = Spans(segments, new[] { "标题", "第一段", "第二段", "第三段" }, 1000, 1000);
        Assert.AreEqual(4, spans.Count);
        Assert.AreEqual(1, spans.Skip(1).Select(span => span.FontSize).Distinct().Count());
        Assert.IsTrue(spans[0].FontSize > spans[1].FontSize * 1.3);
    }

    [TestMethod]
    public void IndentedParagraphBelowIsNotANeighbourColumn()
    {
        var upper = Segment("• total_comments_addressed: The number of evaluated comments …", new OverlayRect(69, 364, 1160, 421), 39, 8);
        var lower = Segment("max ), comment type (e.g., bug, security …", new OverlayRect(101, 206, 1113, 193), 40, 4);
        var spans = Spans(new[] { upper, lower }, new[] { string.Concat(Enumerable.Repeat("开发者处理过的已评估评论数，", 12)), "评论类型" }, 1231, 1034);
        Assert.AreEqual(2, spans.Count);
        Assert.IsTrue(spans[0].Frame.Width > upper.Box.Width * 0.95 - 32);
        Assert.AreEqual(spans[1].FontSize, spans[0].FontSize, 0.001);
    }

    /// <summary>不是中日韩文的译文沿用原文行距和基线；英文译成中文按字形顶边对齐，见 ScreenshotRegionsTests（对齐复查 R103，同 mac 5ef55b2f 改成英文译文）。</summary>
    [TestMethod]
    public void TranslationFollowsTheOriginalLinePitch()
    {
        var paragraph = Segment("Three lines of text", new OverlayRect(40, 600, 900, 142), 40, 3);
        var single = Segment("One line", new OverlayRect(40, 400, 900, 40), 40);
        var spans = Spans(new[] { paragraph, single }, new[] { "Three lines", "One line" }, 1000, 1000);
        Assert.AreEqual(2, spans.Count);
        Assert.AreEqual(51, spans[0].Pitch, 0.01);
        Assert.AreEqual(51, spans[1].Pitch, 0.01);
        Assert.IsTrue(spans[0].Baseline < 742 && spans[0].Baseline > 742 - 40);
        var measured = paragraph with { Baseline = 710, Pitch = 49 };
        var fromPixels = Spans(new[] { measured }, new[] { "Three lines" }, 1000, 1000);
        Assert.AreEqual(710, fromPixels[0].Baseline);
        Assert.AreEqual(49, fromPixels[0].Pitch);
    }

    [TestMethod]
    public void ListItemKeepsItsMarker()
    {
        var item = Segment("• total_comments_evaluated: The number", new OverlayRect(69, 400, 900, 91), 40, 2) with { Inset = 32 };
        var dropped = Spans(new[] { item }, new[] { "评论数" }, 1000, 600);
        Assert.AreEqual("•", dropped[0].Marker);
        Assert.AreEqual("评论数", dropped[0].Text);
        Assert.AreEqual(101, dropped[0].Frame.MinX);
        var tight = Spans(new[] { item }, new[] { "•评论数" }, 1000, 600);
        Assert.AreEqual("•", tight[0].Marker);
        Assert.AreEqual("评论数", tight[0].Text);
    }

    [TestMethod]
    public void CodeSpansMatchWholePhrases()
    {
        const string text = "maximum 和 max、max_size 以及 Total_count：total，授予 View Copilot Metrics 权限的 Copilot";
        var phrases = new IReadOnlyList<string>[] { new[] { "max" }, new[] { "total_count" }, new[] { "total" }, new[] { "View", "Copilot", "Metrics" } };
        var (result, ranges) = ScreenshotOverlay.CodeSpans(text, phrases);
        CollectionAssert.AreEqual(
            new[] { "max", "total_count", "total", "View\u00A0Copilot\u00A0Metrics" },
            ranges.Select(range => result.Substring(range.Start, range.Length)).ToArray());
        Assert.IsTrue(result.Contains("total_count：total", StringComparison.Ordinal) && !result.Contains("Total_count", StringComparison.Ordinal));
        Assert.IsTrue(result.EndsWith("权限的 Copilot", StringComparison.Ordinal));
        var (joined, joinedRanges) = ScreenshotOverlay.CodeSpans("每行 repos-1-day 报告", new IReadOnlyList<string>[] { new[] { "repos", "1-day" } });
        Assert.AreEqual("repos-1-day", joined.Substring(joinedRanges[0].Start, joinedRanges[0].Length));
    }

    [TestMethod]
    public void FrameStopsBeforeTheNextParagraph()
    {
        var upper = Segment("上面的原文", new OverlayRect(100, 500, 300, 30), 30);
        var lower = Segment("下面的原文", new OverlayRect(100, 400, 300, 30), 30);
        var spans = Spans(new[] { upper, lower }, new[] { string.Concat(Enumerable.Repeat("这一段译文很长，会想往下长。", 4)), "下面那段" }, 800, 600);
        Assert.AreEqual(2, spans.Count);
        Assert.IsTrue(spans[0].Frame.MinY > lower.Box.MaxY);
    }

    [TestMethod]
    public void WidenedTranslationStopsBeforeTheNextColumn()
    {
        var left = Segment("Left column text", new OverlayRect(40, 300, 200, 30), 30);
        var right = Segment("Right column text", new OverlayRect(260, 300, 200, 30), 30);
        var spans = Spans(new[] { left, right }, new[] { string.Concat(Enumerable.Repeat("左列这句译文很长，会想往右边放宽。", 3)), "右边那列" }, 600, 600);
        Assert.AreEqual(2, spans.Count);
        Assert.IsTrue(spans[0].Erase.MaxX <= right.Box.MinX);
        Assert.IsTrue(spans[0].Frame.MaxX <= right.Box.MinX);
        Assert.AreEqual(right.Box.MinX, spans[1].Frame.MinX, 0.01);
    }

    [TestMethod]
    public void EraseCoversTheTranslationWhenItGrowsPastTheParagraph()
    {
        var only = Segment("One line", new OverlayRect(100, 400, 300, 28), 28);
        var spans = Spans(new[] { only }, new[] { string.Concat(Enumerable.Repeat("译文比原文长很多，得多占几行。", 3)) }, 800, 600);
        Assert.AreEqual(1, spans.Count);
        Assert.IsTrue(spans[0].Erase.Height > only.Box.Height + 2);
        Assert.IsTrue(spans[0].Erase.MaxY >= only.Box.MaxY);
        Assert.IsTrue(spans[0].Erase.MinY < only.Box.MinY);
    }

    [TestMethod]
    public void SymbolOnlyParagraphsAreNotTranslated()
    {
        Assert.IsFalse(ScreenshotOverlay.HasTranslatableContent("——— ... !!!"));
        Assert.IsFalse(ScreenshotOverlay.HasTranslatableContent("• • •"));
        Assert.IsFalse(ScreenshotOverlay.HasTranslatableContent("   "));
        Assert.IsTrue(ScreenshotOverlay.HasTranslatableContent("Order shipped"));
        Assert.IsTrue(ScreenshotOverlay.HasTranslatableContent("订单已发货"));
        Assert.IsTrue(ScreenshotOverlay.HasTranslatableContent("第 12 条"));
        Assert.AreEqual(0, Spans(new[] { Segment("———", new OverlayRect(100, 400, 300, 30), 30) }, new[] { "———" }, 800, 600).Count);
    }

    [TestMethod]
    public void FrameStaysInsideTheImage()
    {
        var segment = Segment("右边贴边的一段", new OverlayRect(700, 400, 90, 30), 30);
        var spans = Spans(new[] { segment }, new[] { "贴在右边" }, 800, 600);
        Assert.AreEqual(1, spans.Count);
        Assert.IsTrue(spans[0].Frame.MaxX <= 800);
        Assert.IsTrue(spans[0].Erase.MaxX <= 800);
        Assert.IsTrue(spans[0].Erase.MinY >= 0);
    }

    [TestMethod]
    public void EmptyTranslationIsSkipped()
        => Assert.AreEqual(0, Spans(new[] { Segment("原文", new OverlayRect(100, 400, 300, 30), 30) }, new[] { "   " }, 800, 600).Count);

    [TestMethod]
    public void TextColourFallsBackOnLowContrast()
    {
        var dark = new OverlayRgb(0.1, 0.1, 0.1);
        Assert.AreEqual(new OverlayRgb(0.97, 0.97, 0.97), ScreenshotOverlay.TextColor(null, dark));
        Assert.AreEqual(new OverlayRgb(0.08, 0.08, 0.09), ScreenshotOverlay.TextColor(new OverlayRgb(0.9, 0.9, 0.9), OverlayRgb.Light));
        Assert.AreEqual(new OverlayRgb(0.6, 0.6, 0.6), ScreenshotOverlay.TextColor(new OverlayRgb(0.6, 0.6, 0.6), dark));
    }

    // ---- 像素：合成的小图（BGRA，左下原点画）

    private sealed class Canvas
    {
        public Canvas(int width, int height)
        {
            Width = width;
            Height = height;
            Bytes = new byte[width * height * 4];
        }

        public int Width { get; }

        public int Height { get; }

        public byte[] Bytes { get; }

        public void Fill(double x, double y, double width, double height, (int R, int G, int B) rgb)
        {
            for (var py = (int)y; py < (int)(y + height); py++)
            {
                for (var px = (int)x; px < (int)(x + width); px++)
                {
                    var offset = ((Height - 1 - py) * Width + px) * 4;
                    Bytes[offset] = (byte)rgb.B;
                    Bytes[offset + 1] = (byte)rgb.G;
                    Bytes[offset + 2] = (byte)rgb.R;
                    Bytes[offset + 3] = 255;
                }
            }
        }

        public OverlayPixels Pixels() => new(Bytes, Width, Height, Width * 4);
    }

    private static bool Near(OverlayPixels pixels, int x, int y, (int R, int G, int B) rgb)
    {
        var (r, g, b) = pixels.Raw(x, y);
        return Math.Abs(r - rgb.R) <= 4 && Math.Abs(g - rgb.G) <= 4 && Math.Abs(b - rgb.B) <= 4;
    }

    /// <summary>没认出代码块的段只去字：代码块的底、描边都留着，块里的白字换成块的底色；隔着空白的线不动；字色取正文的灰。</summary>
    [TestMethod]
    public void InpaintingKeepsInlineCodeAndTakesTheTextColour()
    {
        var canvas = new Canvas(420, 200);
        canvas.Fill(0, 0, 420, 200, (1, 4, 9));
        canvas.Fill(40, 90, 260, 40, (22, 27, 34));
        canvas.Fill(40, 128, 260, 2, (33, 38, 45));
        for (var x = 200; x < 290; x += 12)
        {
            canvas.Fill(x, 100, 4, 18, (230, 237, 243));
        }

        for (var x = 320; x < 400; x += 10)
        {
            canvas.Fill(x, 100, 4, 18, (139, 148, 158));
        }

        canvas.Fill(40, 170, 260, 2, (120, 120, 120));
        var image = canvas.Pixels();
        var composed = ScreenshotOverlay.Compose(
            image, new[] { Segment("inline code and text", new OverlayRect(50, 95, 360, 25), 25) }, new[] { "译" }, Measure);
        Assert.AreEqual(1, composed.Spans.Count);
        foreach (var (x, y) in new[] { (202, 110), (250, 105), (150, 125), (150, 92) })
        {
            Assert.IsTrue(Near(image, x, y, (22, 27, 34)), $"({x}, {y}) 是 {image.Raw(x, y)}");
        }

        Assert.IsTrue(Near(image, 150, 129, (33, 38, 45)));
        Assert.IsTrue(Near(image, 322, 110, (1, 4, 9)), $"{image.Raw(322, 110)}");
        Assert.IsTrue(image.Raw(150, 171).R > 100);
        // 译文的字色是原文正文的灰，不是白
        var color = composed.Spans[0].Color;
        Assert.IsTrue(color.Red * 255 is > 100 and <= 150, $"字色 {color}");
    }

    /// <summary>行内代码块跟着词走：原来的底框连字一起去掉；量出底色、描边、上下高度（基线 100 下 8 到上 30）。</summary>
    [TestMethod]
    public void CodeChipIsMeasuredAndClearedFromItsOldPlace()
    {
        var canvas = new Canvas(420, 200);
        canvas.Fill(0, 0, 420, 200, (1, 4, 9));
        canvas.Fill(250, 92, 150, 38, (22, 27, 34));
        canvas.Fill(250, 128, 150, 2, (33, 38, 45));
        for (var x = 262; x < 388; x += 12)
        {
            canvas.Fill(x, 100, 4, 18, (230, 237, 243));
        }

        var image = canvas.Pixels();
        var segment = Segment("foo_bar here", new OverlayRect(20, 95, 380, 30), 25) with
        {
            Words = new[] { new OverlayWord("foo_bar", new OverlayRect(260, 98, 130, 26)) },
        };
        var composed = ScreenshotOverlay.Compose(image, new[] { segment }, new[] { "foo_bar 在左边" }, Measure);
        Assert.AreEqual(1, composed.Spans.Count);
        var code = composed.Spans[0].Span.Code;
        Assert.IsNotNull(code);
        Assert.AreEqual("foo_bar", code.Phrases.Single().Single());
        Assert.AreEqual(22 / 255.0, code.Fill.Red, 0.01);
        Assert.IsNotNull(code.Border);
        Assert.AreEqual(2, code.BorderWidth);
        Assert.AreEqual(30, code.Above, 0.01);
        Assert.AreEqual(8, code.Below, 0.01);
        Assert.AreEqual(100, composed.Spans[0].Span.Baseline, 0.01);
        foreach (var (x, y) in new[] { (395, 110), (395, 129), (255, 95) })
        {
            Assert.IsTrue(Near(image, x, y, (1, 4, 9)), $"({x}, {y}) 是 {image.Raw(x, y)}");
        }
    }

    [TestMethod]
    public void BaselinesAreMeasuredFromPixels()
    {
        var canvas = new Canvas(200, 120);
        canvas.Fill(0, 0, 200, 120, (255, 255, 255));
        // 两行字：基线 80 和 40（x 高度那一截 80–90、40–50，上伸部再高一点）
        foreach (var baseline in new[] { 80, 40 })
        {
            for (var x = 10; x < 190; x += 6)
            {
                canvas.Fill(x, baseline, 3, 10, (20, 20, 20));
            }

            canvas.Fill(10, baseline, 3, 16, (20, 20, 20));
        }

        var rows = canvas.Pixels().TextRows(new OverlayRect(5, 30, 190, 70), 20);
        CollectionAssert.AreEqual(new[] { 80.0, 40.0 }, rows.Select(row => row.Baseline).ToArray());
        // 每行有字的排数：从基线到上伸部顶上 16 排
        CollectionAssert.AreEqual(new[] { 16.0, 16.0 }, rows.Select(row => row.Height).ToArray());
    }

    /// <summary>
    /// 多行的段按像素量字高（规则照 mac c8e486a1）：识字给的行框再高也不跟着大；取最高的一行（第二行没有上伸、下伸部，只有 10）；
    /// 量到的行数和段的行数对不上时不用，退回行框。
    /// </summary>
    [TestMethod]
    public void MultiLineInkComesFromPixels()
    {
        var canvas = new Canvas(200, 120);
        canvas.Fill(0, 0, 200, 120, (255, 255, 255));
        foreach (var baseline in new[] { 80, 40 })
        {
            for (var x = 10; x < 190; x += 6)
            {
                canvas.Fill(x, baseline, 3, 10, (20, 20, 20));
            }
        }

        // 第一行一个上伸部（到 96）、一个下伸部（到 76）：20 排
        canvas.Fill(10, 80, 3, 16, (20, 20, 20));
        canvas.Fill(16, 76, 3, 14, (20, 20, 20));

        var pixels = canvas.Pixels();
        var segment = Segment("Apply yourself now", new OverlayRect(5, 30, 190, 72), 30) with { LineCount = 2 };
        Assert.AreEqual(20.0, ScreenshotOverlay.Measure(segment, pixels).InkHeight);
        Assert.IsNull(ScreenshotOverlay.Measure(segment, pixels).InkMidY);
        Assert.IsNull(ScreenshotOverlay.Measure(segment with { LineCount = 3 }, pixels).InkHeight);
    }

    /// <summary>
    /// 英文里只认错了一个字（系统识字把「Start」认成「Sta 戊」，0.7.0 核验时量到）：字号和没认错时一样，不因为汉字比字母高被算小。
    /// Windows 自己加的：mac 的识字没这个毛病。
    /// </summary>
    [TestMethod]
    public void OneMisreadIdeographKeepsTheFontSize()
    {
        double Size(string source)
        {
            var body = Segment("A longer paragraph that sets the body size of this page", new OverlayRect(40, 300, 700, 40), 40, 3);
            var line = Segment(source, new OverlayRect(40, 100, 200, 24), 24) with { InkHeight = 18 };
            return ScreenshotOverlay.Spans(new[] { body, line }, new[] { "正文", "开机时启动" }, 800, 600, new TallIdeographs())
                .Single(span => span.Text == "开机时启动").FontSize;
        }

        Assert.AreEqual(Size("Start with Windows"), Size("Sta 戊 with Windows"), 0.01);
    }

    /// <summary>字形高度像真字体的假字体：汉字 0.95 个字号，英文 0.72。</summary>
    private sealed class TallIdeographs : ITextMeasure
    {
        public int LineCount(string text, double width, double fontSize, OverlayCode? code) => Measure.LineCount(text, width, fontSize, code);

        public double Width(string text, double fontSize) => Measure.Width(text, fontSize);

        public (int Lines, OverlayRect Bounds, bool SplitsWord) Ink(string text, double width, double fontSize, double pitch, bool bold)
            => (1, OverlayRect.FromEdges(0, 0, Width(text, fontSize), fontSize * (text.Any(OcrText.IsCjk) ? 0.95 : 0.72)), false);
    }

    // ---- PLAN-v29 T2（mac PR #69：876ffa2b 4f18e987 576b28a7）

    /// <summary>
    /// 分段前收拾行（mac numbersAndShortWordsStayInTheText 的合成版，不要真识字）：「macOS 15」的数字、「We will」的 We、「40%」不剥；
    /// 灰底胶囊里的计数 0 剥出来留在图上；行首异色的图标（被认成「I」的绿块）剥掉、左边对到正文第一个字；横排菜单按大空隙拆成三段、
    /// 夹在中间的下拉箭头丢掉。「字」是一道道 2 像素宽的竖笔（白底深灰，行框高 16），识字的行是左上原点的像素框。
    /// 手推的关键数：「15」那团 8 列宽、12 行高，不到高的 0.8 倍——不是胶囊；胶囊 36 列、三条横线全满；绿块 12 像素宽、和正文隔 12 列，
    /// 左边对到 x=43；「review」最后一笔在 129，剥掉胶囊后右边是 131。
    /// </summary>
    [TestMethod]
    public void PrepareKeepsNumbersAndShortWordsButStripsIconsAndBadges()
    {
        const int width = 240;
        const int height = 360;
        var canvas = new Canvas(width, height);
        canvas.Fill(0, 0, width, height, (255, 255, 255));
        var ink = (26, 26, 26);
        // 一个词：count 道竖笔（每道 2 像素宽、隔 2 像素，高 12）；y 是行框（高 16）的底边，左下原点
        OcrWord Word(string text, int x, int count, int y)
        {
            for (var stroke = 0; stroke < count; stroke++)
            {
                canvas.Fill(x + 4 * stroke, y + 2, 2, 12, ink);
            }

            return new OcrWord(text, new RectD(x, height - y - 16, 4 * count - 2, 16));
        }

        static OcrLine Line(string text, double left, double right, int y, IReadOnlyList<OcrWord>? words = null)
            => new(text, RectD.FromLtrb(left, height - y - 16, right, height - y), words);

        Word("Upgrade", 20, 14, 320);
        Word("to", 84, 4, 320);
        Word("macOS", 108, 10, 320);
        foreach (var x in new[] { 162, 165, 168 })
        {
            canvas.Fill(x, 322, 2, 12, ink);
        }

        Word("Needs", 20, 8, 272);
        Word("your", 60, 6, 272);
        Word("review", 92, 10, 272);
        canvas.Fill(146, 272, 36, 16, (214, 219, 224));
        canvas.Fill(160, 274, 2, 12, ink);
        canvas.Fill(166, 274, 2, 12, ink);
        var we = new[] { Word("We", 20, 4, 224), Word("will", 44, 6, 224), Word("release", 76, 10, 224) };
        Word("40%", 20, 6, 176);
        Word("faster", 52, 8, 176);
        canvas.Fill(20, 128, 12, 16, (63, 185, 80));
        var fix = new[]
        {
            new OcrWord("I", new RectD(20, height - 144, 12, 16)), Word("Fix", 44, 4, 128), Word("the", 68, 4, 128),
            Word("flaky", 92, 6, 128), Word("test", 124, 4, 128),
        };
        canvas.Fill(66, 46, 8, 5, ink);
        canvas.Fill(138, 46, 8, 5, ink);
        var menu = new[]
        {
            Word("Author", 20, 10, 40), new OcrWord("▾", new RectD(66, height - 56, 8, 16)), Word("Label", 100, 8, 40),
            new OcrWord("▾", new RectD(138, height - 56, 8, 16)), Word("Projects", 172, 12, 40),
        };
        var lines = new[]
        {
            Line("Upgrade to macOS 15", 20, 170, 320),
            Line("Needs your review 0", 20, 182, 272),
            Line("We will release the redesigned flow next week.", 20, 114, 224, we),
            Line("40% faster setup for new users.", 20, 82, 176),
            Line("I Fix the flaky test", 20, 138, 128, fix),
            Line("Author ▾ Label ▾ Projects", 20, 218, 40, menu),
        };
        var segments = ScreenshotOverlay.Prepare(lines, canvas.Pixels());
        var texts = segments.Select(segment => segment.Text).ToArray();
        CollectionAssert.AreEqual(
            new[]
            {
                "Upgrade to macOS 15", "Needs your review", "We will release the redesigned flow next week.", "40% faster setup for new users.",
                "Fix the flaky test", "Author", "Label", "Projects",
            },
            texts, string.Join(" | ", texts));
        Assert.AreEqual(131, segments[1].Box.MaxX, 0.01, "剥掉胶囊后右边对到 review 的最后一笔");
        Assert.AreEqual(43, segments[4].Box.MinX, 0.01, "剥掉绿色图标后左边对到 Fix");
        Assert.IsTrue(segments.All(segment => segment.Container is null && segment.LineCount == 1));
    }

    /// <summary>
    /// 截图盖回每段的方向（mac overlayRequestsPickDirectionPerSegment，PR #69 拍板第 4 条）：目标自动时不是第一语言的段译成第一语言、
    /// 第一语言的段留原文；整张都是第一语言照旧译第二语言；纯符号、纯数字不翻；浮窗里固定了目标的，已经是那种语言的段留原文。
    /// </summary>
    [TestMethod]
    public void OverlayRequestsPickDirectionPerSegment()
    {
        static string[] Plan(string[] texts, Lang? source = null, Lang? target = null)
            => OverlayRequests.Plan(texts, source, target, Lang.ZhHans, Lang.En)
                .Select(plan => plan is { } found ? $"{found.From?.Code() ?? "auto"}→{found.To.Code()}" : "-")
                .ToArray();
        var zh = Lang.ZhHans.Code();
        var en = Lang.En.Code();
        // 英文界面里夹着一段中文：中文那段不动，英文的译成中文（原来整张定一次方向，会整张翻成英文）
        CollectionAssert.AreEqual(
            new[] { $"auto→{zh}", "-", $"auto→{zh}", "-", "-" }, Plan(new[] { "Pull requests", "设置", "Open in Finder", "—", "42" }));
        // 整张都是中文：照旧译成英文
        CollectionAssert.AreEqual(new[] { $"auto→{en}", $"auto→{en}", "-" }, Plan(new[] { "设置", "通用", "—" }));
        // 中文里夹英文词（汉字多）算中文：留原文
        CollectionAssert.AreEqual(new[] { "-", $"auto→{zh}" }, Plan(new[] { "请帮我 review 一下这个 PR", "Settings" }));
        // 浮窗里固定了目标英语：已经是英语的段不动，别的译成英语
        CollectionAssert.AreEqual(new[] { "-", $"auto→{en}" }, Plan(new[] { "Settings", "设置" }, target: Lang.En));
        // 源语言也固定了：照用户选的，一段不跳
        CollectionAssert.AreEqual(new[] { $"{zh}→{en}", $"{zh}→{en}" }, Plan(new[] { "Settings", "设置" }, Lang.ZhHans, Lang.En));
    }

    /// <summary>合批（mac overlayBatchesGroupNeighboursWithSameDirection）：同方向、相邻的段按原顺序拼，每批不超过 6 段 / 1500 字节；按行分回去时行数对不上就算失败。</summary>
    [TestMethod]
    public void OverlayBatchesGroupNeighboursWithSameDirection()
    {
        LangPlan? zh = new LangPlan(null, Lang.ZhHans, false);
        LangPlan? en = new LangPlan(null, Lang.En, false);
        static string Show(List<List<int>> batches) => string.Join(" | ", batches.Select(batch => string.Join(",", batch)));
        var eight = Enumerable.Range(0, 8).Select(index => $"Item {index}").ToList();
        Assert.AreEqual("0,1,2,3,4,5 | 6,7", Show(OverlayRequests.Batches(eight, eight.Select(_ => zh).ToList())));
        // 不翻的段跳过；换了方向另起一批
        Assert.AreEqual("0,2 | 3 | 4", Show(OverlayRequests.Batches(new[] { "a", "-", "b", "c", "d" }, new[] { zh, null, zh, en, zh })));
        // 字节数到上限另起一批
        var long1000 = string.Concat(Enumerable.Repeat("word ", 200));
        Assert.AreEqual("0 | 1", Show(OverlayRequests.Batches(new[] { long1000, long1000 }, new[] { zh, zh })));
        CollectionAssert.AreEqual(new[] { "译文一", "译文二" }, OverlayRequests.SplitBatch("译文一\n\n  译文二 \n", 2));
        Assert.IsNull(OverlayRequests.SplitBatch("译文一 译文二", 2));
    }
}
