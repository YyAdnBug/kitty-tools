// 字号六档（PLAN-v47 §4；照 mac StyleTests.fontSizesComeFromTheScale，界面做减法 A6）：界面里的字从 Theme.Size 取，源码里不写数字。
// 符号按各自的格子定，不算：往回找最近的一个控件，是 *Icon 就是符号。跟着格子大小算的（size * 0.5）也不算。
// 整个文件都不归它管的（顶部胶囊、截图工具栏和 HUD、录制条、缩略图、自检）列在 Exempt，单独几处写在 Allowed。
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class FontScaleTests
{
    /// <summary>六档：说明 12、正文 14、标题 16、小标题 20、大数字 28；等宽 12。</summary>
    private static readonly double[] Scale = { 12, 14, 16, 20, 28 };

    private static readonly string[] Exempt = { "Shell/Notice", "Screenshot/", "Recording/", "Settings/Thumbnails" };

    /// <summary>截图历史窗口在 Screenshot 里，但它是一扇普通的窗口，归六档管。</summary>
    private static readonly string[] Kept = { "Screenshot/ShotHistory" };

    /// <summary>文件 → 允许几处写数字的（写明为什么）。</summary>
    private static readonly Dictionary<string, int> Allowed = new(StringComparer.Ordinal);

    [TestMethod]
    public void TextSizesComeFromTheScale()
    {
        var root = Path.Combine(WindowsRoot(), "KittyTools");
        var assigned = new Regex(@"\b(?:FontSize\s*=|fontSize\s*:)\s*([^,;{}\n]*)");
        var number = new Regex(@"(?<![\w.])\d+(?:\.\d+)?(?![\w.])");
        var computed = new Regex(@"\*\s*0?\.\d|size\s*\*|side", RegexOptions.IgnoreCase);
        var control = new Regex(@"new\s+(\w*(?:Icon|TextBlock|TextBox|Button|Run|Paragraph|ComboBox|TickerText|CheckBox|RichEditBox))\b");
        var found = new List<string>();
        var checkedFiles = 0;
        foreach (var path in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var name = Path.GetRelativePath(root, path).Replace('\\', '/');
            if (name.StartsWith("obj/", StringComparison.Ordinal) || name.StartsWith("bin/", StringComparison.Ordinal) || name.Contains("Probe", StringComparison.Ordinal)
                || (Exempt.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)) && !Kept.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal))))
            {
                continue;
            }

            checkedFiles++;
            var lines = File.ReadAllLines(path);
            var here = new List<string>();
            for (var index = 0; index < lines.Length; index++)
            {
                if (lines[index].TrimStart().StartsWith("//", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (Match match in assigned.Matches(lines[index]))
                {
                    var value = match.Groups[1].Value;
                    if (!number.IsMatch(value) || computed.IsMatch(value))
                    {
                        continue;
                    }

                    var from = Math.Max(0, index - 14);
                    var before = string.Join('\n', lines[from..index]) + '\n' + lines[index][..match.Index];
                    var controls = control.Matches(before);
                    if (controls.Count > 0 && controls[^1].Groups[1].Value.EndsWith("Icon", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    here.Add($"{name}:{index + 1} {lines[index].Trim()}");
                }
            }

            if (here.Count > Allowed.GetValueOrDefault(name))
            {
                found.AddRange(here);
            }
        }

        Assert.IsTrue(checkedFiles > 150, "没扫到源码：目录不对？");
        Assert.AreEqual(string.Empty, string.Join('\n', found), "字号写了数字，从 Theme.Size 里取");
    }

    /// <summary>Styles.xaml 里留给 XAML 用的那几个键也都落在六档上（键帽 10.5 是写明的例外）。</summary>
    [TestMethod]
    public void StyleKeysStayOnTheScale()
    {
        var xaml = File.ReadAllText(Path.Combine(WindowsRoot(), "KittyTools", "Shell", "Styles.xaml"));
        var keys = Regex.Matches(xaml, @"x:Key=""Kitty\.FontSize\.(\w+)"">([\d.]+)<");
        Assert.IsTrue(keys.Count > 5);
        foreach (Match key in keys)
        {
            if (key.Groups[1].Value != "KeyCap")
            {
                Assert.IsTrue(Scale.Contains(double.Parse(key.Groups[2].Value, CultureInfo.InvariantCulture)), key.Value);
            }
        }
    }

    private static string WindowsRoot([CallerFilePath] string path = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, ".."));
}
