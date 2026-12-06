// PLAN-v37 A：英文界面的查表（Core L10n / Loc.T / L10nTable.*）。照 mac LocalizationTests 的几样：占位符对得上、英文里没有汉字、
// 没有直撇号、各区不重复写同一个键；源码里 T("…") / L10n.Id(…, "…") 的字都有英文（mac sourceStringsAreInCatalog 的一半：
// 包上了的都要有英文；没包上的漏网检查等 B–E 抽完再开，见 PLAN-v37 §5）。
// 单测默认是中文（L10n 没 Start 过）；切英文的每个测试最后切回中文（MSTest 这里不并行跑）。
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static KittyTools.Core.Loc;

namespace KittyTools.Tests;

[TestClass]
public sealed class L10nTests
{
    [TestCleanup]
    public void BackToChinese()
    {
        L10n.Start(L10n.Chinese, Array.Empty<string>());
        L10n.Missing = null;
    }

    [TestMethod]
    public void ChineseIsTheLiteral()
    {
        Assert.IsFalse(L10n.IsEnglish);
        Assert.AreEqual("剪贴板", T("剪贴板"));
        Assert.AreEqual("已拷贝 3 条", T("已拷贝 {0} 条", 3));
        // 不带参数的不过 Format：字里的 { } 原样
        Assert.AreEqual("支持 {date} {time} {clipboard} {cursor} 等", T("支持 {date} {time} {clipboard} {cursor} 等"));
        Assert.AreEqual("11月3日", T("{0:M月d日}", new DateTime(2026, 11, 3)));
        Assert.AreEqual("截图", L10n.Id("action.screenshot", "截图"));
        Assert.AreEqual("剪贴板、启动器", L10n.List(new[] { "剪贴板", "启动器" }));
    }

    [TestMethod]
    public void EnglishLooksUpTheTable()
    {
        L10n.Start(L10n.English, Array.Empty<string>());
        Assert.IsTrue(L10n.IsEnglish);
        Assert.AreEqual("Clipboard", T("剪贴板"));
        // mac 的显式键：同一个中文、英文不一样
        Assert.AreEqual("Take Screenshot", L10n.Id("action.screenshot", "截图"));
        Assert.AreEqual("Screenshot", T("截图"));
        Assert.AreEqual("Auto", L10n.Id("appearance.system", "跟随系统"));
        Assert.AreEqual("Multicolor", L10n.Id("accent.system", "跟随系统"));
        Assert.AreEqual("System Language", L10n.Id("language.system", "跟随系统"));
        Assert.AreEqual("Clipboard, Launcher", L10n.List(new[] { "Clipboard", "Launcher" }));
        // 日期按界面语言：英文表里是 {0:MMM d}
        Assert.AreEqual("Nov 3", T("{0:M月d日}", new DateTime(2026, 11, 3)));
        // 不带参数的英文同样不过 Format
        StringAssert.Contains(T("网址里有 {query}：搜索，输入「关键词 空格 内容」时内容替换进 {query}。"), "{query}");
    }

    [TestMethod]
    public void EnglishPluralsFollowTheCount()
    {
        L10n.Start(L10n.English, Array.Empty<string>());
        // 整句分单复数（mac 的 one / other）
        Assert.AreEqual("1 feature is on", T("{0} 个功能都开着", 1));
        Assert.AreEqual("All 5 features are on", T("{0} 个功能都开着", 5));
        Assert.AreEqual("0 minutes ago", T("{0} 分钟前", 0));
        Assert.AreEqual("1 minute ago", T("{0} 分钟前", 1));
        Assert.AreEqual("1 minute ago", T("{0} 分钟前", 1L));
        // 一句里几个数各自分（mac 的 substitutions）
        Assert.AreEqual("1 item · Kept for 7 days", T("共 {0} 条 · 保留 {1} 天", 1, 7));
        Assert.AreEqual("3 items · Kept for 1 day", T("共 {0} 条 · 保留 {1} 天", 3, 1));
        // 数在第二个参数上
        Assert.AreEqual("Clipboard, 1 item", T("{0}，{1} 条", "Clipboard", 1));
        Assert.AreEqual("Clipboard, 2 items", T("{0}，{1} 条", "Clipboard", 2));
    }

    [TestMethod]
    public void PickKeepsEscapesAndNesting()
    {
        object?[] one = { 1 };
        object?[] two = { 2 };
        Assert.AreEqual("{0} item", L10n.Pick("{0|{0} item|{0} items}", one));
        Assert.AreEqual("{0} items", L10n.Pick("{0|{0} item|{0} items}", two));
        Assert.AreEqual("{{x}} {0} items", L10n.Pick("{{x}} {0|{0} item|{0} items}", two));
        Assert.AreEqual("plain {0}", L10n.Pick("plain {0}", one));
        // 分支里再有格式项
        Assert.AreEqual("{1} · {0} second", L10n.Pick("{0|{1} · {0} second|{1} · {0} seconds}", one));
        // 格式项紧挨着这一段的收尾：「{1}}」是 {1} 加收尾，不是转义的「}}」
        Assert.AreEqual("{0} xs; {1}", L10n.Pick("{0|{0} x; {1}|{0} xs; {1}}", two));
        Assert.AreEqual("{0:MMM d} {1} item", L10n.Pick("{0:MMM d} {1|{1} item|{1} items}", new object?[] { 5, 1 }));
        // 认不出的原样
        Assert.AreEqual("{0|only one}", L10n.Pick("{0|only one}", one));
    }

    [TestMethod]
    public void MissingFallsBackToChineseAndReportsOnce()
    {
        L10n.Start(L10n.English, Array.Empty<string>());
        var reported = new List<string>();
        L10n.Missing = reported.Add;
        Assert.AreEqual("一句表里没有的话 PLAN-v37", T("一句表里没有的话 PLAN-v37"));
        Assert.AreEqual("一句表里没有的话 PLAN-v37", T("一句表里没有的话 PLAN-v37"));
        CollectionAssert.AreEqual(new[] { "一句表里没有的话 PLAN-v37" }, reported);
        // 显式键查不到：给中文
        Assert.AreEqual("中文", L10n.Id("test.notInTable", "中文"));
    }

    [TestMethod]
    public void BrokenTemplateDoesNotThrow()
    {
        // 参数号超了：退回原模板，不让界面崩
        Assert.AreEqual("坏的 {1}", L10n.Format("坏的 {1}", "坏的 {1}", new object?[] { 1 }));
        Assert.AreEqual("好的 1", L10n.Format("bad {3}", "好的 {0}", new object?[] { 1 }));
    }

    [TestMethod]
    public void SystemLanguageDecides()
    {
        // 跟随系统：列表里第一个认得的；繁体落回简体；都不认得是中文（同 mac Bundle.preferredLocalizations + 开发语言）
        Assert.IsTrue(L10n.Resolve(L10n.FollowSystem, new[] { "en-US" }));
        Assert.IsTrue(L10n.Resolve(null, new[] { "de-DE", "en-GB", "zh-Hans-CN" }));
        Assert.IsFalse(L10n.Resolve(L10n.FollowSystem, new[] { "zh-Hant-TW", "en-US" }));
        Assert.IsFalse(L10n.Resolve(L10n.FollowSystem, new[] { "zh-Hans-CN" }));
        Assert.IsFalse(L10n.Resolve(L10n.FollowSystem, new[] { "de-DE", "ja-JP" }));
        Assert.IsFalse(L10n.Resolve(L10n.FollowSystem, Array.Empty<string>()));
        // 自己选的盖过系统
        Assert.IsFalse(L10n.Resolve(L10n.Chinese, new[] { "en-US" }));
        Assert.IsTrue(L10n.Resolve(L10n.English, new[] { "zh-Hans-CN" }));
        // 认不出的存值当跟随系统
        Assert.AreEqual(L10n.FollowSystem, L10n.Normalize("fr"));
        Assert.AreEqual(L10n.FollowSystem, L10n.Normalize(null));
        Assert.AreEqual(L10n.English, L10n.Normalize("en"));
    }

    [TestMethod]
    public void UpgradeKeepsChinese()
    {
        // 升级、没选过、系统英文 → 定成中文（mac keepChineseOnUpgrade）
        Assert.AreEqual(L10n.Chinese, L10n.KeepChineseOnUpgrade(true, L10n.FollowSystem, new[] { "en-US", "zh-Hans-CN" }));
        Assert.AreEqual(L10n.Chinese, L10n.KeepChineseOnUpgrade(true, null, new[] { "en-US" }));
        // 新装跟系统
        Assert.IsNull(L10n.KeepChineseOnUpgrade(false, L10n.FollowSystem, new[] { "en-US" }));
        // 系统本来就是中文 / 别的语言（本来就落到中文）
        Assert.IsNull(L10n.KeepChineseOnUpgrade(true, L10n.FollowSystem, new[] { "zh-Hans-CN", "en-US" }));
        Assert.IsNull(L10n.KeepChineseOnUpgrade(true, L10n.FollowSystem, new[] { "ja-JP" }));
        // 自己选过的不动
        Assert.IsNull(L10n.KeepChineseOnUpgrade(true, L10n.English, new[] { "en-US" }));
    }

    [TestMethod]
    public void EnglishCultureFollowsTheUserWhenEnglish()
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-GB");
            L10n.Start(L10n.English, Array.Empty<string>());
            Assert.AreEqual("en-GB", L10n.Culture.Name);
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            L10n.Start(L10n.English, Array.Empty<string>());
            Assert.AreEqual("en-US", L10n.Culture.Name);
            L10n.Start(L10n.Chinese, Array.Empty<string>());
            Assert.AreEqual("zh-CN", L10n.Culture.Name);
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    /// <summary>每一区的表：占位符只用键里有的、英文里没有汉字、没有直撇号（mac LocalizationTests 同样几条）。</summary>
    [TestMethod]
    public void TablesAreWellFormed()
    {
        var index = new Regex(@"\{(\d+)");
        foreach (var (part, entries) in L10nTable.Parts())
        {
            foreach (var (key, english) in entries)
            {
                Assert.IsFalse(string.IsNullOrEmpty(english), $"{part}：{key} 的英文是空的");
                var keyArgs = index.Matches(key).Select(match => match.Groups[1].Value).ToHashSet();
                // 显式键（action.screenshot 这种 id）的参数在代码里的中文默认值里，键本身没有：不比
                if (!Regex.IsMatch(key, @"^[a-z][A-Za-z0-9]*(\.[A-Za-z0-9]+)+$"))
                {
                    foreach (Match match in index.Matches(english))
                    {
                        Assert.IsTrue(keyArgs.Contains(match.Groups[1].Value), $"{part}：「{key}」的英文用了键里没有的 {{{match.Groups[1].Value}}}");
                    }
                }

                Assert.IsFalse(Regex.IsMatch(english, @"[㐀-鿿]"), $"{part}：「{key}」的英文里有汉字：{english}");
                if (part != "Mac")
                {
                    Assert.IsFalse(Regex.IsMatch(english, @"[A-Za-z]'[A-Za-z]"), $"{part}：「{key}」的英文用了直撇号：{english}");
                    // 格式化一遍不抛（单复数的写法、括号都对）：按数挑完，再拿不看格式串的参数格式化（{0:t} 这种日期格式给数会抛）
                    if (keyArgs.Count > 0)
                    {
                        var count = keyArgs.Select(int.Parse).Max() + 1;
                        var numbers = Enumerable.Range(0, count).Select(n => (object?)n).ToArray();
                        var any = Enumerable.Range(0, count).Select(_ => (object?)new AnyArgument()).ToArray();
                        _ = string.Format(CultureInfo.InvariantCulture, L10n.Pick(english, numbers), any);
                    }
                }
            }
        }
    }

    /// <summary>Windows 自己的几区之间同一个键只写一次（并行抽字时两区各写一条，后叠的会悄悄盖掉先叠的）。</summary>
    [TestMethod]
    public void WindowsTablesDoNotRepeat()
    {
        var seen = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (part, entries) in L10nTable.Parts().Where(part => part.Part != "Mac"))
        {
            foreach (var (key, _) in entries)
            {
                Assert.IsTrue(seen.TryAdd(key, part), $"「{key}」在 {seen.GetValueOrDefault(key)} 和 {part} 两区都写了");
            }
        }
    }

    /// <summary>
    /// 源码里包上了的字都有英文：KittyTools 和 Core 里 T("…")、L10n.Id("id", "…") 的字面量（显式键看 id）。
    /// 也不许 T($"…")：插值出来的字永远查不到表（写成 T("… {0} …", x)）。
    /// </summary>
    [TestMethod]
    public void WrappedSourceStringsHaveEnglish()
    {
        var root = WindowsRoot();
        var files = new[] { "KittyTools", "KittyTools.Core" }
            .SelectMany(folder => Directory.GetFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories))
            .Where(path => !Path.GetFileName(path).StartsWith("L10n", StringComparison.Ordinal))
            .ToList();
        var call = new Regex(@"(?<![\w.])(?:Loc\.)?T\(\s*(\$?@?)""((?:[^""\\]|\\.)*)""");
        var explicitKey = new Regex(@"L10n\.Id\(\s*""([^""]+)""");
        var missing = new List<string>();
        foreach (var path in files)
        {
            var text = StripComments(File.ReadAllText(path));
            foreach (Match match in call.Matches(text))
            {
                var name = Path.GetFileName(path);
                Assert.AreEqual(string.Empty, match.Groups[1].Value, $"{name}：T 里写了插值或逐字字符串：{match.Value}");
                var key = Regex.Unescape(match.Groups[2].Value);
                if (Regex.IsMatch(key, @"[㐀-鿿]") && !L10n.Has(key))
                {
                    missing.Add($"{name}：{key}");
                }
            }

            foreach (Match match in explicitKey.Matches(text))
            {
                if (!L10n.Has(match.Groups[1].Value))
                {
                    missing.Add($"{Path.GetFileName(path)}：{match.Groups[1].Value}");
                }
            }
        }

        Assert.AreEqual(0, missing.Count, "这些包上了却没有英文（写进自己区的 L10nTable.*.cs）：\n" + string.Join("\n", missing.Distinct()));
    }

    /// <summary>去掉 // 和 /* */ 注释（行尾注释里带引号的、网址里的 // 不动）。</summary>
    private static string StripComments(string text)
        => Regex.Replace(text, @"(?m)^\s*//[^\n]*$|(?<!:)//[^""\n]*$|/\*[\s\S]*?\*/", string.Empty);

    /// <summary>格式化时不管格式串是什么都给一个字（只查模板本身）。</summary>
    private sealed class AnyArgument : IFormattable
    {
        public string ToString(string? format, IFormatProvider? formatProvider) => "x";

        public override string ToString() => "x";
    }

    private static string WindowsRoot([CallerFilePath] string path = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, ".."));
}
