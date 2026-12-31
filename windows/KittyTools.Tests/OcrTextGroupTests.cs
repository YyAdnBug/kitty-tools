// 识字分段：一列短标签一行一段、标题和下面的小字断开（期望值照 mac ScreenshotTests.labelColumnsAndHeadingsSplit；归一化的框换成 1000 × 1000 像素、左上原点）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class OcrTextGroupTests
{
    private static OcrLine Line(string text, double top, double width, double height = 0.03, double x = 0.05)
        => new(text, new RectD(x * 1000, (1 - top) * 1000, width * 1000, height * 1000));

    private static string Joined(params OcrLine[] lines) => string.Join("/", OcrText.Paragraphs(lines).Select(group => string.Join("+", group)));

    [TestMethod]
    public void LabelColumnsSplit()
    {
        var sidebar = new[] { Line("通用", 0.9, 0.052), Line("剪贴板", 0.84, 0.078), Line("程序坞预览", 0.78, 0.13), Line("启动器", 0.72, 0.078) };
        Assert.AreEqual("通用/剪贴板/程序坞预览/启动器", Joined(sidebar));
        // 行前粘着一个被认成字的图标：照样拆，那个字去掉、框收回对齐的那条边
        var icon = (OcrLine[])sidebar.Clone();
        icon[0] = Line("涼通用", 0.9, 0.082, x: 0.02);
        Assert.AreEqual("通用/剪贴板/程序坞预览/启动器", Joined(icon));
        var trimmed = OcrText.Groups(icon)[0][0].Box;
        Assert.AreEqual(50, trimmed.X, 0.1);
        Assert.AreEqual(102, trimmed.Right, 0.1);
        Assert.AreEqual("通用/剪贴板/程序坞预览/启动器", Joined(sidebar[0], sidebar[1], sidebar[2], Line("8启动器", 0.72, 0.128, 0.033, 0)));
        // 窄栏里折行的一段话（每行一样宽）、小写接着往下说的、逗号结尾的：不拆
        Assert.AreEqual(1, OcrText.Paragraphs(new[]
        {
            Line("窄栏里的一段话折成了", 0.9, 0.26), Line("好几行每一行都一样宽", 0.8475, 0.26),
            Line("行距也比较宽松一点儿", 0.795, 0.26), Line("最后一行短", 0.7425, 0.13),
        }).Count);
        Assert.AreEqual(1, OcrText.Paragraphs(new[]
        {
            Line("Short lines", 0.9, 0.11), Line("wrap in a very", 0.84, 0.14), Line("narrow column", 0.78, 0.13), Line("of text.", 0.72, 0.08),
        }).Count);
        Assert.AreEqual(1, OcrText.Paragraphs(new[] { Line("如果打开，", 0.9, 0.13), Line("就会这样", 0.84, 0.104), Line("挺好的", 0.78, 0.078) }).Count);
    }

    [TestMethod]
    public void HeadingsSplitFromTheSmallTextBelow()
    {
        Assert.AreEqual(2, OcrText.Paragraphs(new[]
        {
            Line("通用", 0.9, 0.06, 0.045), Line("外观、菜单栏图标、登录时打开、权限、设置的导出与导入", 0.85, 0.52),
        }).Count);
        Assert.AreEqual(2, OcrText.Paragraphs(new[] { Line("General", 0.9, 0.101, 0.045), Line("Appearance and login items", 0.85, 0.248) }).Count);
        // 中西文不比字号；框高低不齐但字号一样的、最后一行一个字的：不断
        Assert.AreEqual(1, OcrText.Paragraphs(new[] { Line("设置里打开这个开关之后", 0.9, 0.286, 0.032), Line("little utility list", 0.86, 0.166) }).Count);
        Assert.AreEqual(1, OcrText.Paragraphs(new[]
        {
            Line("《小王子》：真正重要的东西用眼睛", 0.9, 0.32, 0.06), Line("是看不见的。适合做下期封", 0.835, 0.24, 0.04), Line("面", 0.79, 0.02, 0.02),
        }).Count);
    }

    [TestMethod]
    public void IconsReadAsOneCharacterAreDropped()
    {
        static OcrLine At(string text, double width, double height) => new(text, new RectD(0, 0, width, height));
        static string Kept(params OcrLine[] lines) => string.Join("/", OcrText.DroppingIconLines(lines).Select(line => line.Text));
        // 图标：一个字、近似方、比正文高三成以上
        Assert.AreEqual("剪贴板/截图翻译/启动器", Kept(At("目", 44, 46), At("剪贴板", 90, 30), At("截图翻译", 120, 30), At("启动器", 90, 30)));
        // 正文大小的单字、窄高的大字、大号的两个字都是真字
        Assert.AreEqual("序/I/标题/正文一行/正文二行", Kept(
            At("序", 30, 31), At("I", 12, 60), At("标题", 100, 50), At("正文一行", 120, 30), At("正文二行", 120, 30)));
        Assert.AreEqual(string.Empty, Kept());
    }

    [TestMethod]
    public void LongWordAfterCjkStillCountsAsWrapped()
    {
        // 下一行以中文开头、后面跟着放不下的长词：上一行是被它挤断的，不是段落结尾
        OcrLine[] Lines(double word) => new[]
        {
            new OcrLine("This is a long line of text here", new RectD(0, 0, 500, 20)),
            new OcrLine("by agent.", new RectD(0, 24, 300, 20)),
            new OcrLine("见 total_merged_no_human_change", new RectD(0, 48, 480, 20),
                new[] { new OcrWord("见", new RectD(0, 48, 20, 20)), new OcrWord("total_merged_no_human_change", new RectD(30, 48, word, 20)) }),
        };
        Assert.AreEqual(1, OcrText.Paragraphs(Lines(450)).Count);
        Assert.AreEqual(2, OcrText.Paragraphs(Lines(150)).Count);
    }

    [TestMethod]
    public void JoiningLinesTakesOldLineEndings()
    {
        Assert.AreEqual("a\nb", OcrText.JoiningLines("a\r\rb"));
        Assert.AreEqual("hello world", OcrText.JoiningLines("hello\rworld"));
    }
}
