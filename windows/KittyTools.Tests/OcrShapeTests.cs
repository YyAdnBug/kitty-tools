// 识字第三步（PLAN-v59 §3.2）：墨迹框、补空格、切词、全半角。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class OcrShapeTests
{
    private static byte[] Image(int width, int height, (byte B, byte G, byte R) background)
    {
        var bgra = new byte[width * height * 4];
        for (var i = 0; i < bgra.Length; i += 4)
        {
            (bgra[i], bgra[i + 1], bgra[i + 2], bgra[i + 3]) = (background.B, background.G, background.R, 255);
        }

        return bgra;
    }

    private static void Paint(byte[] bgra, int width, int left, int top, int right, int bottom, (byte B, byte G, byte R) color)
    {
        for (var y = top; y < bottom; y++)
        {
            for (var x = left; x < right; x++)
            {
                (bgra[(y * width + x) * 4], bgra[(y * width + x) * 4 + 1], bgra[(y * width + x) * 4 + 2]) = (color.B, color.G, color.R);
            }
        }
    }

    [TestMethod]
    [DataRow(255, 255, 255, 0, 0, 0)]
    [DataRow(30, 30, 30, 220, 220, 220)]
    [DataRow(200, 80, 20, 255, 255, 255)]
    [DataRow(60, 60, 230, 255, 255, 255)]
    public void Ink_IsTheTightBoxOnAnyBackground(int b, int g, int r, int inkB, int inkG, int inkR)
    {
        var bgra = Image(60, 24, ((byte)b, (byte)g, (byte)r));
        Paint(bgra, 60, 10, 6, 14, 18, ((byte)inkB, (byte)inkG, (byte)inkR));
        Paint(bgra, 60, 40, 8, 50, 20, ((byte)inkB, (byte)inkG, (byte)inkR));
        var ink = OcrShape.Ink(bgra, 60, 24, [12, 45])!.Value;
        Assert.AreEqual((10, 6, 50, 20), (ink.Left, ink.Top, ink.Right, ink.Bottom));
        Assert.IsTrue(ink.Columns[10] && ink.Columns[13] && !ink.Columns[14] && !ink.Columns[39] && ink.Columns[49]);
    }

    [TestMethod]
    public void Ink_IgnoresFaintNoise()
    {
        Assert.IsNull(OcrShape.Ink(Image(20, 20, (255, 255, 255)), 20, 20, []));
        Assert.IsNull(OcrShape.Ink(new byte[4], 1, 1, []));
        var bgra = Image(40, 20, (255, 255, 255));
        Paint(bgra, 40, 2, 2, 5, 5, (220, 220, 220));
        Assert.IsNull(OcrShape.Ink(bgra, 40, 20, []));
        // 有了真的字，淡的那块照样不算
        Paint(bgra, 40, 20, 8, 30, 14, (0, 0, 0));
        Assert.AreEqual(20, OcrShape.Ink(bgra, 40, 20, [])!.Value.Left);
    }

    [TestMethod]
    public void Ink_LeavesOutTheFrameAroundTheText()
    {
        // 字在 20–60 × 14–26，第一个字、最后一个字的中心 26、54；胶囊的四个角、下面一条横线、左边一条竖线都不算
        var white = ((byte)255, (byte)255, (byte)255);
        var black = ((byte)0, (byte)0, (byte)0);
        var bgra = Image(80, 40, white);
        Paint(bgra, 80, 20, 14, 60, 26, black);
        foreach (var (left, top) in new[] { (0, 0), (74, 0), (0, 37), (74, 37) })
        {
            Paint(bgra, 80, left, top, left + 6, top + 3, black);
        }

        Assert.AreEqual((20, 14, 60, 26), Box(bgra, 26, 54));
        Paint(bgra, 80, 0, 36, 80, 38, black);
        Paint(bgra, 80, 3, 0, 5, 40, black);
        Assert.AreEqual((20, 14, 60, 26), Box(bgra, 26, 54));
        // 不碰边的横线照算
        Paint(bgra, 80, 30, 30, 50, 31, black);
        Assert.AreEqual((20, 14, 60, 31), Box(bgra, 26, 54));
    }

    [TestMethod]
    public void Ink_KeepsLettersThatTouchTheEdge()
    {
        var white = ((byte)255, (byte)255, (byte)255);
        var black = ((byte)0, (byte)0, (byte)0);
        // 检测的框切得紧：左边是「浙」的三点水（碰着左边、不在中间），右边是贴着右下角的句号
        var bgra = Image(100, 30, white);
        Paint(bgra, 100, 0, 3, 5, 7, black);
        Paint(bgra, 100, 7, 3, 80, 27, black);
        Paint(bgra, 100, 92, 22, 100, 28, black);
        Assert.AreEqual((0, 3, 100, 28), Box(bgra, 12, 95, 100, 30));
        // 顶满整张的字
        var full = Image(20, 20, white);
        Paint(full, 20, 8, 0, 12, 20, black);
        Assert.AreEqual((8, 0, 12, 20), Box(full, 10, 10, 20, 20));
    }

    [TestMethod]
    public void Arrow_IsAFlatV()
    {
        static OcrInk Ink(int width, int height) => new(0, 0, width, height, []);
        Assert.IsTrue(OcrShape.IsArrow("V", Ink(9, 4)));
        Assert.IsTrue(OcrShape.IsArrow("v", Ink(20, 11)));
        Assert.IsFalse(OcrShape.IsArrow("V", Ink(11, 10)));
        Assert.IsFalse(OcrShape.IsArrow("w", Ink(18, 9)));
        Assert.IsFalse(OcrShape.IsArrow("Vim", Ink(30, 10)));
    }

    private static (int, int, int, int) Box(byte[] image, double first, double last, int width = 80, int height = 40)
    {
        var ink = OcrShape.Ink(image, width, height, [first, last])!.Value;
        return (ink.Left, ink.Top, ink.Right, ink.Bottom);
    }

    /// <summary>每个字 8 列墨迹、隔 gap(k) 列空白排成一行：centers 和 columns 对得上。</summary>
    private static (double[] Centers, OcrInk Ink) Layout(string text, Func<int, int> gap)
    {
        var columns = new List<bool>();
        var centers = new double[text.Length];
        for (var k = 0; k < text.Length; k++)
        {
            columns.AddRange(Enumerable.Repeat(false, k == 0 ? 0 : gap(k)));
            centers[k] = columns.Count + 4;
            columns.AddRange(Enumerable.Repeat(true, 8));
        }

        return (centers, new OcrInk(0, 0, columns.Count, 20, columns.ToArray()));
    }

    [TestMethod]
    public void Spaces_BringsBackTheGapsBetweenDigitGroups()
    {
        // 四位一组的卡号，模型把组间的窄空格丢了；墨迹高 20 → 空 5.6 列才算，挨着 1 的 7.6 列
        const string card = "6222021234567891233";
        var (centers, ink) = Layout(card, k => k % 4 == 0 ? 8 : 2);
        var (text, spaced) = OcrShape.Spaces(card, centers, ink);
        Assert.AreEqual("6222 0212 3456 7891 233", text);
        Assert.AreEqual(text.Length, spaced.Length);
        Assert.AreEqual((centers[3] + centers[4]) / 2, spaced[4]);
        Assert.AreEqual(1, Redaction.Boxes([new OcrLine(text, new RectD(0, 0, 400, 20))]).Count);
    }

    [TestMethod]
    public void Spaces_LeavesEverythingElseAlone()
    {
        // 「1」两边本来就空：6 列不算，8 列才算
        Assert.AreEqual("2011", OcrShape.Spaces("2011", Layout("2011", _ => 6 - 1).Centers, Layout("2011", _ => 6 - 1).Ink).Text);
        var ones = Layout("1112", _ => 7);
        Assert.AreEqual("1112", OcrShape.Spaces("1112", ones.Centers, ones.Ink).Text);
        // 字母、标点旁边再空也不补：等宽字体、冒号本来就空，模型自己给得出空格
        foreach (var line in new[] { "Release", "08:00", "8-2-4031", "1,024", "...", "周6" })
        {
            var (centers, ink) = Layout(line, k => char.IsAsciiDigit(line[k]) && char.IsAsciiDigit(line[k - 1]) ? 2 : 9);
            Assert.AreEqual(line, OcrShape.Spaces(line, centers, ink).Text);
        }

        // 已经有空格的不再加
        var kept = Layout("12 34", _ => 9);
        Assert.IsFalse(OcrShape.Spaces("12 34", kept.Centers, kept.Ink).Text.Contains("  ", StringComparison.Ordinal));
    }

    [TestMethod]
    public void Words_SplitsCjkByCharacterAndLatinByRun()
    {
        // 一格 10 列、墨迹占中间 8 列，空格那一格全空
        const string text = "打开 App设置。";
        var (centers, ink) = Cells(text);
        var words = OcrShape.Words(text, centers, ink);
        CollectionAssert.AreEqual(new[] { "打", "开", "App", "设", "置", "。" }, words.Select(word => word.Text).ToArray());
        Assert.AreEqual((1.0, 9.0), (words[0].Left, words[0].Right));
        Assert.AreEqual((31.0, 59.0), (words[2].Left, words[2].Right));
        Assert.AreEqual((81.0, 89.0), (words[^1].Left, words[^1].Right));
        Assert.AreEqual(0, OcrShape.Words(string.Empty, [], ink).Count);
        // 两个 char 的 emoji 不拆开
        CollectionAssert.AreEqual(
            new[] { "好", "\U0001F600" }, OcrShape.Words("好\U0001F600", [5, 15, 15], ink).Select(word => word.Text).ToArray());
    }

    [TestMethod]
    public void Words_CutInTheBlankEvenWhenCentersAreOff()
    {
        // 模型给的字中心差几列（最多一帧，约行高的六分之一）：号码的框还是从第一个数字的墨迹起，一键打码盖得全
        var columns = new bool[60];
        Array.Fill(columns, true, 2, 14);
        Array.Fill(columns, true, 24, 30);
        var ink = new OcrInk(2, 0, 54, 20, columns);
        foreach (var off in new[] { -3, 0, 3 })
        {
            var words = OcrShape.Words("号 138", [9 + off, 17 + off, 28 + off, 38 + off, 48 + off], ink);
            Assert.AreEqual((2.0, 16.0), (words[0].Left, words[0].Right), $"off={off}");
            Assert.AreEqual((24.0, 54.0), (words[1].Left, words[1].Right), $"off={off}");
        }

        // 不隔空格：断在离中点最近的空白，不断在「川」自己的笔画之间（那段更宽）
        columns = new bool[40];
        foreach (var stroke in new[] { 1, 8, 15, 19, 26, 33 })
        {
            columns[stroke] = columns[stroke + 1] = true;
        }

        var rivers = OcrShape.Words("川川", [9, 27], new OcrInk(1, 0, 35, 20, columns));
        Assert.AreEqual((17.0, 19.0), (rivers[0].Right, rivers[1].Left));
        // 字挨着字、没有空白：断在中点
        columns = Enumerable.Repeat(true, 20).ToArray();
        var touching = OcrShape.Words("画画", [5, 15], new OcrInk(0, 0, 20, 10, columns));
        Assert.AreEqual((10.0, 10.0), (touching[0].Right, touching[1].Left));
    }

    private static (double[] Centers, OcrInk Ink) Cells(string text)
    {
        var columns = new bool[text.Length * 10];
        for (var k = 0; k < text.Length; k++)
        {
            Array.Fill(columns, text[k] != ' ', k * 10 + 1, 8);
        }

        return (Enumerable.Range(0, text.Length).Select(k => k * 10 + 5.0).ToArray(), new OcrInk(1, 0, text.Length * 10 - 1, 10, columns));
    }

    [TestMethod]
    [DataRow("看看?", "看看？")]
    [DataRow("(周六)前交", "（周六）前交")]
    [DataRow("第42行(见下)", "第42行（见下）")]
    [DataRow("getUserInfo(user_id)时", "getUserInfo(user_id)时")]
    [DataRow("晚上8:00到9:30", "晚上8:00到9:30")]
    [DataRow("共1,299条", "共1,299条")]
    [DataRow("约3.14倍", "约3.14倍")]
    [DataRow("版本v2.14.0修复了", "版本v2.14.0修复了")]
    [DataRow("你好,世界!", "你好，世界！")]
    [DataRow("时间:8:00", "时间：8:00")]
    [DataRow("报告并处置.", "报告并处置。")]
    [DataRow("Hello, world! (ok)", "Hello, world! (ok)")]
    public void FullWidth_OnlyNextToCjk(string text, string expected) => Assert.AreEqual(expected, OcrShape.FullWidth(text));
}
