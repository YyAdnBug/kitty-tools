// 识字认代码（Core OcrCode）：换行、缩进、空行补回来，哪些算代码、哪些是人话。样本和期望值照 mac ScreenshotTests（41cd47d1：
// codeKeepsLinesAndIndentation、codeLinesForTranslation、recognizesCodeButNotProse）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class OcrCodeTests
{
    private static OcrLine Line(double x, double width, double y, double height, string text) => new(text, new RectD(x, y, width, height));

    [TestMethod]
    public void CodeKeepsLinesAndIndentation()
    {
        // 框照真的识字结果写（等宽字、像素，左边界和行高都会歪一点）；期望值照 mac
        var swift = new[]
        {
            Line(38, 276, 46, 26, "import Foundation"), Line(40, 256, 122, 24, "struct Counter {"),
            Line(72, 210, 162, 22, "var value = 0"), Line(70, 580, 236, 30, "mutating func add(_ n: Int) > Int f"),
            Line(104, 291, 271, 31, "guard n > 0 else {"), Line(134, 196, 314, 22, "return value"),
            Line(104, 162, 390, 22, "value += n"), Line(104, 194, 426, 24, "return value"),
        };
        Assert.AreEqual(
            "import Foundation\n\nstruct Counter {\n  var value = 0\n\n  mutating func add(_ n: Int) > Int f\n    guard n > 0 else {\n" +
            "      return value\n\n    value += n\n    return value",
            OcrCode.CodeText(swift));

        // 4 个空格一级，字之间多认出空格（load (path）时照样对得上
        var python = new[]
        {
            Line(38, 375, 44, 30, "def load (path, retries=3):"), Line(98, 345, 78, 26, "for i in range (retries):"),
            Line(153, 59, 115, 23, "try:"), Line(211, 304, 144, 30, "with open (path) as f:"),
            Line(272, 272, 180, 24, "return json. load (f)"), Line(154, 290, 212, 27, "except OSError as e:"),
            Line(214, 286, 246, 32, "print (\"retry\", i, e)"), Line(98, 160, 282, 22, "return None"),
        };
        Assert.AreEqual(
            "def load (path, retries=3):\n    for i in range (retries):\n        try:\n            with open (path) as f:\n" +
            "                return json. load (f)\n        except OSError as e:\n            print (\"retry\", i, e)\n    return None",
            OcrCode.CodeText(python));

        // 左右两块：只保住换行
        var split = swift.Take(3).Append(Line(420, 100, 162, 22, "// 计数")).ToList();
        Assert.IsFalse(OcrCode.CodeText(split)!.Contains("  ", StringComparison.Ordinal));
    }

    [TestMethod]
    public void CodeButNotProse()
    {
        Assert.IsTrue(OcrCode.LooksLikeCode(new[] { "$ git status", "On branch main", "nothing to commit" }));
        Assert.IsTrue(OcrCode.LooksLikeCode(new[] { "\"name\": \"kitty\",", "\"version\": \"1.2.3\",", "\"scripts\": 1" }));
        Assert.IsTrue(OcrCode.LooksLikeCode(new[] { "<ul>", "<li>One</li>", "</ul>" }));
        Assert.IsTrue(OcrCode.LooksLikeCode(new[] { "PORT=8080", "LOG_LEVEL=debug", "HOST=localhost" }));
        foreach (var prose in new[]
                 {
                     new[] { "The quick brown fox jumps", "over the lazy dog. It then", "returns home (again)." },
                     new[] { "会议时间：周三下午 3 点", "地点：三楼会议室", "议题：下一版的安排" },
                     new[] { "If you want to continue:", "1. Open Settings", "2. Choose General", "3. Turn it on" },
                     new[] { "$100 off today", "Free shipping on all orders", "Ends Sunday" },
                     new[] { "Name", "Date Modified", "Size", "Kind" },
                     Array.Empty<string>(),
                 })
        {
            Assert.IsFalse(OcrCode.LooksLikeCode(prose), string.Join(" / ", prose));
        }

        Assert.IsNull(OcrCode.CodeText(Array.Empty<OcrLine>()));
        // 只有一行命令：没有行距可算，照原样给
        Assert.AreEqual("$ npm install", OcrCode.CodeText(new[] { Line(10, 50, 40, 20, "$ npm install") }));
    }

    [TestMethod]
    public void CodeLinesForTranslation()
    {
        foreach (var code in new[]
                 {
                     "let total = items.count", "return value;", "$ git status", "user@mac ~ % ls -la", "<li>One</li>", "}", "foo.bar(baz);",
                 })
        {
            Assert.IsTrue(OcrCode.IsCodeLine(code), code);
        }

        foreach (var prose in new[]
                 {
                     "// reset the counter before the next run", "# install the dependencies", "<!-- shown only on phones -->",
                     "* returns the number of items", "The seller shall deliver the goods within thirty days;", "甲方应于三十日内付款；",
                     "% of users who came back", "Open Settings and choose General", "",
                 })
        {
            Assert.IsFalse(OcrCode.IsCodeLine(prose), prose);
        }
    }
}
