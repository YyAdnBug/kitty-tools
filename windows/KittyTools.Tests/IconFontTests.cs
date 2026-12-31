// 图标字体（PLAN-v75）：源码里写到的每个图标码点都要在字体里有字，不然界面上退回系统的那套图标、和别的不是一个样子。
// 扫 KittyTools 和 Core 的 .cs / .xaml；IconPaths.cs 和字体是同一次生成出来的，查它就等于查字体。
using System.Globalization;
using System.Text.RegularExpressions;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class IconFontTests
{
    /// <summary>
    /// 写成 \uE700、&amp;#xE700; 的，和直接写着的那个（看不见的）字符。E0xx、F8FF 是别处拿来做记号、判断范围的，不是图标。
    /// </summary>
    private static readonly Regex Icon = new(@"\\u([EF][0-9A-Fa-f]{3})|&#x([EF][0-9A-Fa-f]{3});|([\uE000-\uF8FE])", RegexOptions.CultureInvariant);

    [TestMethod]
    public void EveryIconIsInTheFont()
    {
        var root = L10nTests.WindowsRoot();
        var separator = Path.DirectorySeparatorChar;
        var seen = 0;
        var missing = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var path in new[] { "KittyTools", "KittyTools.Core" }
                     .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(root, folder), "*", SearchOption.AllDirectories))
                     .Where(path => path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".xaml", StringComparison.Ordinal))
                     .Where(path => !path.Contains($"{separator}obj{separator}") && !path.Contains($"{separator}bin{separator}")))
        {
            foreach (Match match in Icon.Matches(File.ReadAllText(path)))
            {
                var code = match.Groups[3].Success
                    ? match.Groups[3].Value[0]
                    : (char)int.Parse(match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                if (code is < (char)0xE100 or >= (char)0xF8FF)
                {
                    continue;
                }

                seen++;
                if (IconPaths.Of(code.ToString()) is null)
                {
                    missing.Add($"{Path.GetRelativePath(root, path)} {(int)code:X4}");
                }
            }
        }

        Assert.IsTrue(seen > 400, "没扫到源码");
        Assert.AreEqual(0, missing.Count, string.Join("\n", missing));
    }

    /// <summary>托盘菜单、右键菜单照路径画：每个都解析得了、都在 24 格里。</summary>
    [TestMethod]
    public void PathsStayInTheGrid()
    {
        for (var code = 0xE100; code < 0xF8FF; code++)
        {
            if (IconPaths.Of(((char)code).ToString()) is not { } data)
            {
                continue;
            }

            foreach (var figure in PathData.Parse(data).Figures)
            {
                Assert.IsTrue(figure.Closed && figure.StartX is >= 0 and <= 24 && figure.StartY is >= 0 and <= 24, $"{code:X4}");
            }
        }
    }
}
