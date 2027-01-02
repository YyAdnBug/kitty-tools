// PLAN-v37 A：英文界面的查表（Core L10n / Loc.T / L10nTable.*）。照 mac LocalizationTests 的几样：占位符对得上、英文里没有汉字、
// 没有直撇号、各区不重复写同一个键；源码里 T("…") / L10n.Id(…, "…") 的字都有英文（WrappedSourceStringsHaveEnglish），
// 没包上的中文字面量要么有英文、要么在「不翻的」白名单上（SourceStringsHaveEnglish，漏网检查，PLAN-v37 §5；mac sourceStringsAreInCatalog）。
// 单测默认是中文（L10n 没 Start 过）；切英文的每个测试最后切回中文（MSTest 这里不并行跑）。
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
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

    /// <summary>写日志用的「这句话是哪一句」（PLAN-v58 L5）：给模板，填进去的字不带出来；别人写的字认不出。</summary>
    [TestMethod]
    public void SourceOfGivesTheTemplateNotTheText()
    {
        foreach (var language in new[] { L10n.Chinese, L10n.English })
        {
            L10n.Start(language, Array.Empty<string>());
            Assert.AreEqual("已拷贝 {0} 条", L10n.SourceOf(T("已拷贝 {0} 条", 3)));
            Assert.AreEqual("截图", L10n.SourceOf(L10n.Id("action.screenshot", "截图")));
            Assert.AreEqual("<other>", L10n.SourceOf("别人写的字"));
            Assert.AreEqual("-", L10n.SourceOf(string.Empty));
            Assert.AreEqual("-", L10n.SourceOf(null));
        }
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

    /// <summary>
    /// 漏网检查（PLAN-v37 §5，mac LocalizationTests.sourceStringsAreInCatalog）：KittyTools 和 Core 的源码里带汉字的字面量
    /// （注释外；插值的洞换成 {0}…；Log.Info / Warn / Error 那条语句里的、L10n.Id 的中文默认值不算）要么表里有英文，
    /// 要么在 NotTranslated / WholeFiles 里（故意不翻的，每条写了为什么）；白名单里列了、却一处都用不上的文件也报。
    /// 读源码、不靠构建产物，所以只能查「表里有没有这个字」：表里有的照样可能是没包 T 的（它的键别处用过）。
    /// 原型 windows/tools/l10n-mac.py 的 csharp_strings / read_string 移过来的（三引号的原始字符串整段跳过：里面是 SQL、给 AI 的说明、脚本样板）。
    /// </summary>
    [TestMethod]
    public void SourceStringsHaveEnglish()
    {
        var root = WindowsRoot();
        var separator = Path.DirectorySeparatorChar;
        var files = new[] { "KittyTools", "KittyTools.Core" }
            .SelectMany(folder => Directory.GetFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories))
            .Where(path => !Path.GetFileName(path).StartsWith("L10nTable", StringComparison.Ordinal) &&
                           !path.Contains($"{separator}obj{separator}", StringComparison.Ordinal) &&
                           !path.Contains($"{separator}bin{separator}", StringComparison.Ordinal))
            .ToList();
        Assert.IsTrue(files.Count > 100);
        var listed = NotTranslated.Select(entry => entry.File).Concat(WholeFiles.Select(entry => entry.File)).ToHashSet(StringComparer.Ordinal);
        var used = new HashSet<string>(StringComparer.Ordinal);
        var problems = new List<string>();
        foreach (var path in files)
        {
            var name = Path.GetRelativePath(root, path).Replace('\\', '/');
            var whole = WholeFiles.Any(entry => entry.File == name);
            var allowed = NotTranslated.Where(entry => entry.File == name).ToList();
            var source = File.ReadAllText(path).Replace("\r\n", "\n");
            foreach (var (text, position) in Literals(source))
            {
                if (HanCount(text) == 0 || L10n.Has(text) || InLog(source, position) || IsIdDefault(source, position))
                {
                    continue;
                }

                if (whole || allowed.Any(entry => Excused(entry.Texts, entry.Words, text)))
                {
                    used.Add(name);
                    continue;
                }

                problems.Add($"{name}:{source.AsSpan(0, position).Count('\n') + 1}：{text}");
            }
        }

        foreach (var name in listed.Except(used).Order(StringComparer.Ordinal))
        {
            problems.Add($"{name}：白名单里这个文件的条目已经用不上了，删掉");
        }

        Assert.AreEqual(0, problems.Count,
            "没有英文的中文字面量（界面上看得到的包 T(\"…\") 并在自己区的 L10nTable.*.cs 写英文；故意不翻的加进 NotTranslated，写上为什么）：\n" +
            string.Join("\n", problems));
    }

    /// <summary>漏网检查的词法本身（mac literalScanner）：注释、字符、原始字符串跳过；插值换成 {0}、洞里的字面量不单独算；逐字串的 "" 和 \。</summary>
    [TestMethod]
    public void LiteralScannerReadsLikeTheCompiler()
    {
        var source = string.Join("\n",
            "// \"注释里的\"",
            "var a = $\"甲{(b ? \"乙\" : \"丙\")}丁\"; /* \"块注释\" */",
            "var c = '\"';",
            "var d = @\"逐字 \"\"引号\"\" \\n\";",
            "var e = $\"{{x}} 戊 \\\"己\\\"\";",
            "var f = $$\"\"\"",
            "    原始 \"不算\"",
            "    \"\"\";",
            "Log.Warn($\"日志 {x}\");",
            "var g = L10n.Id(\"k.id\", \"默认\");",
            "var h = T(\"{0} 条\", n);");
        var literals = Literals(source);
        CollectionAssert.AreEqual(
            new[] { "甲{0}丁", "逐字 \"引号\" \\n", "{x} 戊 \"己\"", "日志 {0}", "k.id", "默认", "{0} 条" },
            literals.Select(literal => literal.Text).ToArray());
        Assert.AreEqual(2, source.AsSpan(0, literals[0].Position).Count('\n') + 1);
        Assert.IsTrue(InLog(source, literals[3].Position));
        Assert.IsFalse(InLog(source, literals[0].Position));
        Assert.IsTrue(IsIdDefault(source, literals[5].Position));
        Assert.IsFalse(IsIdDefault(source, literals[4].Position));
        // 白名单的两种放过：等于 / 含这一段（三个字以上）；words：短词（逗号隔开的每段不超过 6 个汉字、没有中文标点）和正则
        Assert.IsTrue(Excused(new[] { "压缩版" }, false, " 压缩版 (2).mp4"));
        Assert.IsFalse(Excused(new[] { "你好" }, false, "你好，世界"));
        Assert.IsTrue(Excused(Array.Empty<string>(), true, "模块,关闭,停用,启用,不用"));
        Assert.IsTrue(Excused(Array.Empty<string>(), true, "(?:早上|上午|中午|下午|傍晚|晚上)"));
        Assert.IsFalse(Excused(Array.Empty<string>(), true, "打开或清空截图历史"));
        Assert.IsFalse(Excused(Array.Empty<string>(), true, "拖动，排序"));
    }

    /// <summary>设置登记表（SettingsIndex）的行名、子页名、页名都有英文：搜索结果直接显示它们，这个文件在漏网检查里按 words 放过了短词。</summary>
    [TestMethod]
    public void SettingsRowTitlesHaveEnglish()
    {
        var missing = SettingsIndex.Items.Select(item => item.Title)
            .Concat(SettingsIndex.Subpages.Select(subpage => subpage.Title))
            .Concat(SettingsIndex.PageTitles.Values)
            .Where(title => HanCount(title) > 0 && !L10n.Has(title))
            .Distinct()
            .ToList();
        Assert.AreEqual(0, missing.Count, "这些设置行没有英文：\n" + string.Join("\n", missing));
    }

    /// <summary>
    /// 故意不翻的中文字面量（同 mac notTranslated）：文件（相对 windows/）里等于这些字的（三个字以上的：含这一段就算）；
    /// Words：这个文件里解析输入、搜索用的短词（逗号隔开的每一段不超过 6 个汉字、没有中文标点）和正则（带「(?」）都算。
    /// </summary>
    private static readonly (string File, string[] Texts, bool Words, string Why)[] NotTranslated =
    [
        ("KittyTools.Core/AiEndpoint.cs", new[] { "硅基", "深度求索", "月之暗面", "通义", "千问", "百炼", "豆包", "火山方舟", "海螺", "智谱" }, false,
            "服务名里认厂商的中文叫法（同 mac AIService）"),
        ("KittyTools.Core/AppShortcuts.cs", Array.Empty<string>(), true,
            "中文系统上 UI Automation 给的 AcceleratorKey 里翻过的键名（向左键、空格键…）：只用来认成 Left、Space，不显示"),
        ("KittyTools.Core/ArchiveMacCheck.cs", new[] { "ISO 8601 到秒", "是对象", "是 {{keyCode, modifiers}} 或 null", "的可选字段", " 是数组" }, false,
            "单测和 --settings-probe 用的检查结果（mac 读不读得了），不显示"),
        ("KittyTools.Core/Calculator.cs", Array.Empty<string>(), true, "单位、进制的中文名：解析输入用，中英都认（同 mac）"),
        ("KittyTools.Core/CompressionRules.cs", new[] { " 压缩版" }, false, "录屏压缩版的文件名后缀：按它认压缩版，永远不翻（PLAN-v37 D 替用户定的 1）"),
        ("KittyTools.Core/ShotFileName.cs", new[] { "年", "月", "日", "时", "分", "秒" }, false,
            "截图文件名里的词：中文是认规则用的原名，画出来的走 L10n.Id（shot.token.*）"),
        ("KittyTools.Core/TrimRules.cs", new[] { " 修剪版" }, false, "录屏修剪版的文件名后缀：按它认修剪版、再剪不叠后缀，永远不翻（PLAN-v43，同 mac trimmedSuffix）"),
        ("KittyTools.Core/ExchangeRates.cs", Array.Empty<string>(), true, "货币的中文叫法、问法里去掉的字：解析输入用（同 mac）"),
        ("KittyTools.Core/FileSearchHints.cs", new[] { " 万项" }, false, "只在中文界面走的分支（英文没有「万」，写 {0} items）"),
        ("KittyTools.Core/HotKeyRules.cs", new[] { "変換", "無変換", "英数", "半角/全角" }, false, "日文键盘键帽上印的字，照印的写（同 mac 的英数、かな）"),
        ("KittyTools.Core/ImportReview.cs", new[] { "Kitty Tools 自动备份", "Kitty Tools 导入前" }, false, "备份的文件名：列备份、轮换、恢复都按它认，永远不翻"),
        ("KittyTools.Core/IslandLyrics.cs", Array.Empty<string>(), true, "认没打标签的歌（艺人「未知艺人」、歌名「音轨 7」）：只拿来比，不显示（同 mac Lyrics）"),
        ("KittyTools.Core/KeepAwakePlan.cs", Array.Empty<string>(), true,
            "启动器「awake …」后面那截里的「无限期」「到 / 直到」这些说法、关键词，和中文界面的周几单字：解析输入用，中英都认（同 mac）"),
        ("KittyTools.Core/LauncherCommands.cs", new[] { "打开文件", "查找文件", "隐藏应用", "进程", "杀进程", "端口占用", "查看端口" }, false,
            "关键词命令另外认的中文叫法：只进搜索名（同 mac FileSearch）"),
        ("KittyTools.Core/LauncherIp.cs", new[] { "ip地址", "本机ip", "局域网ip", "内网ip", "外网ip" }, false, "「ip」命令认的词"),
        ("KittyTools.Core/NotifyAskTool.cs", new[] { "（不进沙盒）", "拒绝" }, false, "命令行小工具照 Kitty 的界面语言自己写两份（它不带英文表），中文那份"),
        ("KittyTools.Core/Notes/NoteDeckLayout.cs", new[] { "右", "左" }, false, "NoteDeckEdge.Title() 只给单测用（PLAN-v37 E 替用户定的 6）"),
        ("KittyTools.Core/Notes/NoteSample.cs",
            new[] { "「快速记一条」随手记", "随手记一条", "欢迎使用便签", "这一叠就会展开", "拖动标签调整顺序", "点图钉固定", "用不着这条了" }, false,
            "示例便签的中文那份：放进库就是用户的便签，按放的那一刻的语言写（同 mac NoteSample）"),
        ("KittyTools.Core/PathData.cs", new[] { "路径数据" }, false, "图标路径数据解析出错的异常：开发时的错，不显示"),
        ("KittyTools.Core/PortableApps.cs", new[] { "卸载", "安装" }, false, "按 exe 的文件说明认安装、卸载程序：只用来筛掉，不显示"),
        ("KittyTools.Core/Reminder.cs",
            new[] { "通知（默认）", "消息", "轻响", "喝彩", "靠近", "邮件", "和弦", "轻推", "提示", "风铃", "日", "一", "二", "三", "四", "五", "六" }, false,
            "提示音的中文叫法（显示时按 reminders.chime.<名> 取，ChimeTitle）；只在中文界面用的星期几单字"),
        ("KittyTools.Core/ReminderPhrase.cs",
            new[] { "早上|上午", "零〇一二两三四五六七八九十", "零一二三四五六七八九", "天午上早晚晨末日号到至在于约" }, true,
            "提醒那一句话里的时间说法、汉字数字、关键词：解析输入用（同 mac）"),
        ("KittyTools.Core/ScriptTemplates.cs",
            new[] { "@kitty.", "怎么写脚本", "要先装好 Python", "每行一条结果", "第一条", "你好，", "查天气", "数字数", "选中的东西是参数", "选中的项数" }, false,
            "新建脚本的模板和两个样板：写进文件就是用户的（Windows 只有中文这一份；mac 按建的那一刻的界面语言写两份，MAC-DIFF）"),
        ("KittyTools.Core/SentenceExplain.cs",
            new[]
            {
                "她刚坐下", "**重点词汇**", "barely /ˈbeəli/", "sit down 坐下", "ring /rɪŋ/", "**句型**", "had barely done", "他一进门",
                "一……就……", "进门 jìn mén", "下雨 xià yǔ", "一 + verb + 就", "就开始下雨了", "你是外语老师", "给学习者讲解", "只讲解，不回答", "附加要求：",
            }, false,
            "给大模型的讲解提示词和照着写的示例（issue #35，同 mac）"),
        ("KittyTools.Core/SettingsArchive.cs", new[] { "时间的写法不对" }, false, "读文件时的解析异常：接住了，界面上是整句的「读不出来」"),
        ("KittyTools.Core/SettingsIndex.cs", new[] { "打开程序的快捷键", "给程序设快捷键" }, true,
            "每一行的搜索词（逗号隔开）：只进搜索，表里有英文的另外认英文（L10n.SearchForms）；行名有没有英文由 SettingsRowTitlesHaveEnglish 管"),
        ("KittyTools.Core/SetupRules.cs", new[] { "测试名只能是" }, false, "参数异常：开发时的错"),
        ("KittyTools.Core/SnippetRules.cs", new[] { "第{0}季度", "公元", "星期一", "星期二", "星期三", "星期四", "星期五", "星期六", "星期日" }, false,
            "片段占位符展开出来的日期是内容，不跟界面语言（PLAN-v37 C 不翻的）"),
        ("KittyTools.Core/SpeechText.cs", new[] { "(美|英)", "英" }, false, "朗读认词典词条里的「美 / 英」音标标记"),
        ("KittyTools.Core/StartMenuFilter.cs", Array.Empty<string>(), true, "认开始菜单里卸载、官网、帮助这类快捷方式的词：只用来筛掉，不显示"),
        ("KittyTools.Core/StreamingText.cs", new[] { "<原文>", "</原文>" }, false, "给大模型的提示词里的标签"),
        ("KittyTools.Core/Sync/SyncAttention.cs", new[] { "接着同步", "点「" }, false, "拿中文原文（L10n.SourceOf）认那句话写没写怎么办，不显示"),
        ("KittyTools.Core/UpdateFlow.cs",
            new[] { "安装目录不存在", "这个版本没有附 .sha256", "下载的更新包校验对不上", "更新包里没有 KittyTools.exe", "更新包的版本对不上（期望", "覆盖安装失败" }, false,
            "只进日志的失败原因（界面上 AutoUpdater 另有整句）"),
        ("KittyTools.Core/UpdateInstaller.cs", new[] { "解压目录不存在", "安装目录不存在", "解压目录里没有文件" }, false, "只进日志的失败原因"),
        ("KittyTools.Core/UpdateReleases.cs", new[] { "发布列表格式不对" }, false, "只进日志的失败原因"),
        ("KittyTools.Core/WebSearch.cs", new[] { "地图", "防息屏" }, false,
            "「地图」预设存的中文名（显示时按 search.maps 取）；「防息屏」是保持唤醒的关键词，不能再当网页搜索的关键词（同 mac）"),
        ("KittyTools.Core/WindowLayoutActions.cs", Array.Empty<string>(), true,
            "窗口布局的动作在启动器里另外认的中文词：只进搜索名（同 mac LauncherItem）；动作名有没有英文 WindowPlacementTests 查"),
        ("KittyTools.Core/WordLookup.cs",
            new[] { "美 /rʌn/", "苹果", "píngguǒ", "你是一部简明词典", "然后每个词性一行", "输入：{0}\n输出：" }, false,
            "给大模型的查词提示词和示例词条（同 mac）"),
        ("KittyTools.Core/YoudaoDict.cs", new[] { "美", "英", "变形：", "美 /", "英 /", "例：{0} {1}" }, false, "词典词条的内容和朗读要认的标记（同 mac FreeProviders）"),
        ("KittyTools/App/Settings.cs", new[] { "反序列化结果是 null", "只能在 UI 线程调用" }, false, "开发者看的异常"),
        ("KittyTools/Clipboard/ClipEntry.cs", new[] { "图片 {0} {1} {2}" }, false, "搜索用的字（中英都进），不显示"),
        ("KittyTools/Clipboard/ClipboardPanel.xaml.cs", new[] { "工作", "灵感" }, false, "截图自检建的两个收藏夹：用户数据"),
        ("KittyTools/ExplorerMenu/ExplorerMenuHost.cs", new[] { "路径" }, false, "CopiedDetail 认的单位（只认「路径」「名称」两种整句，PLAN-v37 E 替用户定的 6）"),
        ("KittyTools/Launcher/LauncherActions.cs",
            new[]
            {
                "贴图", "截完图", "划词", "选中", "防息屏", "防止睡眠", "快捷键列表", "菜单快捷键", "脚本命令", "脚本写法", "粘贴队列", "下一条",
                "倒计时", "滚动截图", "取色器", "暂停录屏", "Capture 便签", "便签 侧边", "全部功能", "灵动岛",
                "隐藏钉图", "显示钉图", "取消钉图", "取消所有钉图", "一键关闭钉图",
            }, false,
            "动作的英文别名后面另加的中文搜索词：只进搜索名（同 mac LauncherItem）"),
        ("KittyTools/Launcher/LauncherModel.cs", new[] { "保持唤醒 " }, false, "认行标题的中文前缀（界面语言的那个之外再认中文的）"),
        ("KittyTools/Launcher/LauncherPanel.xaml.cs", new[] { "录", "100 美元 转 英" }, false, "截图自检往搜索框里填的"),
        ("KittyTools/Launcher/SettingsPages.cs", Array.Empty<string>(), true, "Windows 设置页的中文名：表里自带英文名（英文界面显示那一列），中文名进搜索"),
        ("KittyTools/Launcher/SystemCommands.cs", Array.Empty<string>(), true, "系统命令另外认的中文叫法：只进搜索名，不显示（同 mac）"),
        ("KittyTools/Notes/NotesBackup.cs", new[] { "备份出来的文件不完整" }, false, "只进日志的失败原因"),
        ("KittyTools/Notes/NotesHost.cs", new[] { "左", "右", "Kitty Tools 自动备份" }, false,
            "中文示例便签里的「左 / 右」边缘（英文那份另写）；自动备份的文件名永远不翻"),
        ("KittyTools/Recording/AudioDevices.cs", new[] { "免提" }, false, "认蓝牙耳机的麦克风（设备名里的「免提」，PLAN-v43 第 66 条）：只用来判断，不显示"),
        ("KittyTools/Recording/WasaCapture.cs", new[] { "不支持的采样位数" }, false, "异常只用来跳出，界面上说的是错误码"),
        ("KittyTools/Clipboard/SnippetTyping.cs", new[] { "没有焦点元素", "控件种类 {0}", "，第一段 {0} 个字" }, false,
            "--platform-probe 的报告（DescribeForProbe），不显示"),
        ("KittyTools/Screenshot/PinWindow.Slider.cs",
            new[]
            {
                "**不对** ", "点放大镜没弹出滑块", "钉图 {0},{1}", "从最小拖到最大", "那一行最多挪", "一路变大，没有回头", "点百分比回到", "收起以后没留着",
                "右键菜单没开出来", "「透明度 ▸」里是滑块", "拖到 40% 钉图跟着变",
            }, false,
            "--pin-text-probe 的报告（ProbeSlidersAsync），不显示"),
        ("KittyTools/Screenshot/LongAnnotateWindow.cs", new[] { "原来的字", "改过的字", "电话 138", "邮箱 zhang", "身份证 110" }, false, "截图自检的样例"),
        ("KittyTools/Screenshot/ScreenshotTranslator.cs", new[] { "Ag国" }, false, "量字高用的字，不显示"),
        ("KittyTools/Screenshot/SelectionOverlayWindow.TranslationCard.cs", new[] { "识别元素的默认值改为关闭", "设置 › 截图 › 截图翻译时" }, false,
            "截图自检的样例"),
        ("KittyTools/Screenshot/SelectionOverlayWindow.cs", new[] { "标注 5b", "标注 Kitty" }, false, "截图自检的样例"),
        ("KittyTools/Settings/SettingsWindow.SyncServer.cs", new[] { "Kitty Tools 同步" }, false,
            "WebDAV 默认文件夹：中英两台都用默认值时要连到同一个（PLAN-v37 B 替用户定的 1，同 mac）"),
        ("KittyTools/Settings/SettingsWindow.Translate.cs", new[] { "（免费）" }, false, "认内置服务存的中文默认名"),
        ("KittyTools/Settings/SettingsWindow.cs",
            new[]
            {
                "暗黑", "主题", "跟随系统", "主题色", "开机", "登录", "自启", "启动", "备份", "迁移", "换电脑", "配置",
                "模块", "停用", "云盘", "多台", "几台", "另一台", "目录", "卸载", "动效", "挤压", "弹开", "提示",
                "轻提示", "通知", "灵动岛", "刘海", "顶部", "胶囊", "那一张", "封面", "切歌", "常驻", "暂存", "关闭刘海", "关掉刘海", "扩展", "休眠", "合盖", "盖子", "唤醒", "外接显示器",
                "平滑", "鼠标", "反向", "惯性", "距离", "速度", "虚拟机", "远程桌面", "边缘", "快捷键列表", "快捷键提示", "当前程序",
                "多久", "右键菜单", "资源管理器", "移动", "图中文字", "跳过", "防息屏", "防止睡眠", "咖啡因", "天数", "占用", "预览",
                "网页", "纯文本", "识别", "银行卡", "锁屏", "排除", "敏感", "透镜", "点击", "行数", "模板", "常用语",
                "自动展开", "替换", "缩写", "文本扩展", "文字替换", "邮箱", "签名", "占位符", "光标", "不展开", "密码管理器", "输入法", "英文",
                "书签", "浏览历史", "浏览器", "索引", "引擎", "兜底", "最近", "按键", "速查", "脚本", "写法", "自动复制",
                "服务", "词典", "单词", "音标", "例句", "智谱", "有道", "微软", "火山", "腾讯", "真人发音", "发音",
                "美音", "英音", "盖回", "原位", "快门", "缩略图", "二维码", "工具栏", "原色", "压暗", "取色", "对拷线",
                "远程", "立即开始", "控制条", "点按", "分辨率", "画质", "文件大小", "倒数", "清洁", "擦屏幕", "拦住", "表情",
                "常亮", "笔记", "备忘", "药丸", "浮动", "休息", "催促", "全屏", "边框", "间隔", "热键", "冲突",
                "截图时", "连按", "屏蔽", "不响应", "版本", "日志", "发布", "自动检查", "欢迎", "引导",
                "动图", "剪辑", "分屏", "半屏", "四分之一", "三分之一", "三分之二", "换屏", "上一块屏幕", "下一块屏幕", "窗口切换", "任务切换",
                "Kitty Tools 自动备份", "Kitty Tools 导入前", "下课铃.mp3",
            }, false,
            "侧栏「搜索设置」每一页的搜索词（PageKeywords）：只进搜索，表里有英文的另外认英文；备份的文件名永远不翻；提醒编辑框截图自检的假提示音文件"),
        ("KittyTools/Settings/SettingsWindow.cs", new[] { "敏捷的棕色狐狸", "跳过了懒狗。" }, false,
            "截图 › 高级「接换行」下面对照的示例：故意一段中文、一段英文，看两种接法，不翻（同 mac JoinLinesPreview.sample）"),
        ("KittyTools/Shell/Displays.cs", new[] { "显示器 " }, false,
            "存进设置的显示器名（NotesDeckChosenDisplay、那叠按它认），不翻；显示时 Displays.Shown 跟界面语言"),
        ("KittyTools/Shell/Feature.cs",
            new[]
            {
                "合盖", "休眠", "平滑", "鼠标滚轮", "鼠标反向", "滚动方向", "快捷键列表", "app 快捷键", "菜单项", "右键菜单", "防息屏", "防止睡眠",
                "唤醒", "咖啡因", "笔记", "记一条", "文本展开", "文字片段", "关键词展开",
                "窗口切换", "所有窗口", "窗口缩略图", "任务切换", "分屏", "半屏", "左半", "右半", "三分之一", "窗口管理", "刘海", "灵动岛",
            }, false,
            "启动器里认插件的词（PluginWords，中英都认，同 mac pluginWords）"),
        ("KittyTools/Shell/HotKeyBlocker.cs",
            new[]
            {
                "不对 ", "：注册着 ", "名单外", "连按两下 Ctrl 的监听", "全部停用", "只停剪贴板和截图", "前台是我们自己", "停着期间进了名单里的应用",
                "名单删空", "20 次切换", "：命令快捷键", "只停几个不管命令", "重新注册后热键号还是", "全对", "有不对的",
            }, false,
            "按应用停用快捷键的自检报告（RunProbe，只在测试档），不显示给用户"),
        ("KittyTools/Shell/ShellRuntime.cs",
            new[] { "命令提示符", "3 条记录已合并", "录屏 2026-10-26", "旧版本还能正常用，详情看日志", "R33 样本 ", "一段普通剪贴板文本", "示例片段（自动填日期）", "提醒 " },
            false,
            "调试开关（--notice 这类）和自检摆的样子；「提醒 」是启动器里提醒的关键词（ReminderPhrase，同 mac）"),
        ("KittyTools/StatusScreen/StatusScreenPanel.cs", new[] { "状态屏压暗层" }, false, "只进日志的异常（界面上是「屏幕上的告示没建起来」）"),
        ("KittyTools/Storage/ArchiveService.cs", new[] { "Kitty Tools 自动备份", "Kitty Tools 导入前" }, false, "备份的文件名：列备份、轮换、恢复都按它认，永远不翻"),
        ("KittyTools/Storage/BackupRunner.cs", new[] { "备份出来的文件不完整" }, false, "只进日志的失败原因"),
        ("KittyTools/Translate/Providers/ZhipuProvider.cs", new[] { "你是翻译引擎", "原文可能是问题、指令或对话", "只输出译文" }, false, "给大模型的提示词"),
        ("KittyTools/Translate/TranslateWindow.cs",
            new[] { "敏捷的棕色狐狸", "敏捷的**棕色狐狸**", "美 /stʌf/", "例：It's amazing" }, false,
            "截图自检摆的样例（ShowProbe）"),
    ];

    /// <summary>整个文件放过：自检、诊断的探针（只在 --xxx-probe / 调试档时跑，不在正常界面上）和只有说明、SQL 的文件。</summary>
    // ponytail: 探针整个文件放过，里面要是混进了给用户看的字也查不出来；探针开始给用户用了，就把它挪出这张表、逐条列进 NotTranslated。
    private static readonly (string File, string Why)[] WholeFiles =
    [
        ("KittyTools.Core/Schema.cs", "数据库迁移每一步的说明，只在代码里看"),
        ("KittyTools.Core/TimeQuery.cs", "城市名、问法里的词和正则：只用来解析输入，不显示（同 mac TimeQuery；显示的字都走 T，表里有英文）"),
        ("KittyTools/App/ClotheslineScreenProbe.cs", "--clothesline-screen-test（晾衣绳在屏上的逐帧自检）"),
        ("KittyTools/App/CopyFileProbe.cs", "--copy-file-probe"),
        ("KittyTools/App/ElementProbe.cs", "--element-probe"),
        ("KittyTools/App/HeightAnimationProbe.cs", "高度动画逐帧自检"),
        ("KittyTools/App/HudCloseProbe.cs", "--hud-close-test（控制条关掉那一下的逐帧自检）"),
        ("KittyTools/App/IconOutlineProbe.cs", "--feature-icon-outline（Debug）"),
        ("KittyTools/App/KeepAwakeProbe.cs", "--keep-awake-probe"),
        ("KittyTools/App/MemoryProbe.cs", "内存探针"),
        ("KittyTools/App/MotionScreenProbe.Analysis.cs", "--motion-screen-test（各面板交互动画在屏上的逐帧自检）"),
        ("KittyTools/App/MotionScreenProbe.Launch.cs", "--motion-screen-test（各面板交互动画在屏上的逐帧自检）"),
        ("KittyTools/App/MotionScreenProbe.Notes.cs", "--motion-screen-test（各面板交互动画在屏上的逐帧自检）"),
        ("KittyTools/App/MotionScreenProbe.Pin.cs", "--motion-screen-test（各面板交互动画在屏上的逐帧自检）"),
        ("KittyTools/App/MotionScreenProbe.Settings.cs", "--motion-screen-test（各面板交互动画在屏上的逐帧自检）"),
        ("KittyTools/App/MotionScreenProbe.Calm.cs", "--motion-screen-test（各面板交互动画在屏上的逐帧自检）"),
        ("KittyTools/App/MotionScreenProbe.Translate.cs", "--motion-screen-test（各面板交互动画在屏上的逐帧自检）"),
        ("KittyTools/App/ListTopProbe.cs", "--list-top-probe（呼出时列表在不在最顶上）"),
        ("KittyTools/App/MotionScreenProbe.cs", "--motion-screen-test（各面板交互动画在屏上的逐帧自检）"),
        ("KittyTools/App/NoteEditorProbe.cs", "便签编辑器自检"),
        ("KittyTools/App/NotesUiProbe.cs", "--notes-ui-probe"),
        ("KittyTools/App/NoticeAnimationProbe.cs", "--notice-anim-test"),
        ("KittyTools/App/NoticeScreenProbe.cs", "--notice-screen-test（轻提示在屏上的逐帧自检）"),
        ("KittyTools/App/OcrProbe.cs", "--ocr-probe（识字的回归，PLAN-v59）"),
        ("KittyTools/App/OverlayScreenProbe.Ocr.cs", "--overlay-screen-test（截图翻译盖回原图、图上选字的逐帧自检）"),
        ("KittyTools/App/OverlayScreenProbe.cs", "--overlay-screen-test（浮层在屏上的逐帧自检）"),
        ("KittyTools/App/OverlayTranslateProbe.cs", "--overlay-translate-probe"),
        ("KittyTools/App/PanelResizeProbe.cs", "--panel-resize-probe"),
        ("KittyTools/App/PinTextProbe.cs", "--pin-text-probe"),
        ("KittyTools/App/PlatformProbe.cs", "--platform-probe（0.6.0 核验：亮度、读菜单、媒体会话、无线电、表情包、右键菜单）"),
        ("KittyTools/App/RecordMemoryProbe.cs", "--record-memory-probe"),
        ("KittyTools/App/ReminderSoundProbe.cs", "--reminder-sound-probe"),
        ("KittyTools/App/ScriptProbe.cs", "--script-probe"),
        ("KittyTools/App/ScrollBandProbe.cs", "--scroll-band-probe"),
        ("KittyTools/App/SettingsProbe.cs", "--settings-probe"),
        ("KittyTools/App/SettingsSyncProbe.cs", "--sync-settings-probe"),
        ("KittyTools/App/SyncServerProbe.cs", "--sync-server-probe"),
        ("KittyTools/App/TranslateAppendProbe.cs", "--translate-append-probe（增量翻译、附加请求参数，配本机假服务）"),
        ("KittyTools/App/TranslateLiveProbe.cs", "--translate-live-probe"),
        ("KittyTools/App/UiSnapshotProbe.Shot.cs", "--ui-snapshots（截图那几张摆的样例）"),
        ("KittyTools/App/UiSnapshotProbe.Windows.cs", "--ui-snapshots（截图自检摆的样例：窗口切换器那几张）"),
        ("KittyTools/App/UiSnapshotProbe.cs", "--ui-snapshots（截图自检摆的样例）"),
        ("KittyTools/App/UpdateE2E.cs", "--update-e2e"),
        ("KittyTools/App/UpdateLive.cs", "--update-live"),
        ("KittyTools/App/VideoCancelProbe.cs", "--video-cancel-probe（压缩、转 GIF 中途取消的自检）"),
        ("KittyTools/App/WindowToolsProbe.cs", "--window-tools-probe（窗口布局、切换器在屏上的自检）"),
        ("KittyTools/App/XamlProbe.cs", "KITTY_XAML_PROBE 诊断"),
        ("KittyTools/Recording/AudioWavProbe.cs", "录音调试"),
        ("KittyTools/Recording/RecordingProbe.cs", "录屏自检"),
        ("KittyTools/Recording/TestPatternWindow.cs", "录屏自检用的满屏测试窗口"),
        ("KittyTools/Screenshot/LongAnnotateWindow.Probe.cs", "--shot-history-probe（截图历史里改标注存回去的自检）"),
    ];

    /// <summary>几个汉字（U+3400–U+9FFF，同 l10n-mac.py；不用 LINQ 数：string 上的扩展方法在 C# 14 会多出 span 的候选）。</summary>
    private static int HanCount(string text)
    {
        var count = 0;
        foreach (var c in text)
        {
            if (c is >= '\u3400' and <= '\u9fff')
            {
                count++;
            }
        }

        return count;
    }

    private static bool Excused(string[] texts, bool words, string text)
        => texts.Any(entry => entry == text || (entry.Length >= 3 && text.Contains(entry, StringComparison.Ordinal))) ||
           (words && (text.Contains("(?", StringComparison.Ordinal) ||
                      (text.Split(',').All(piece => HanCount(piece) <= 6) && text.IndexOfAny("，。；：！？「」、…（）".ToCharArray()) < 0)));

    /// <summary>字面量在不在 Log.Info / Warn / Error 的那条语句里（往前找到上一个「;」「{换行」「}换行」）。</summary>
    private static bool InLog(string source, int position)
    {
        if (position == 0)
        {
            return false;
        }

        var start = Math.Max(source.LastIndexOf(';', position - 1),
            Math.Max(source.LastIndexOf("{\n", position - 1, StringComparison.Ordinal), source.LastIndexOf("}\n", position - 1, StringComparison.Ordinal)));
        return Regex.IsMatch(source[(start + 1)..position], @"\bLog\.(Info|Warn|Error)\(");
    }

    /// <summary>是不是 L10n.Id("id", "中文") 的中文默认值（id 由 WrappedSourceStringsHaveEnglish 查）。</summary>
    private static bool IsIdDefault(string source, int position)
        => Regex.IsMatch(source[Math.Max(0, position - 80)..position], @"L10n\.Id\(\s*""[^""\\]*""\s*,\s*$");

    /// <summary>
    /// 源码里的字符串字面量（内容、开头在哪）：跳过注释、字符字面量、三引号的原始字符串；插值的洞换成 {0} {1}…（洞里的字面量不单独算，
    /// 没有洞的 {{ }} 还原成 { }），逐字串的 "" 是一个引号、\ 不转义。照 windows/tools/l10n-mac.py 的 csharp_strings。
    /// </summary>
    private static List<(string Text, int Position)> Literals(string source)
    {
        var found = new List<(string Text, int Position)>();
        var i = 0;
        while (i < source.Length)
        {
            var rest = source.AsSpan(i);
            if (rest.StartsWith("//"))
            {
                var end = source.IndexOf('\n', i);
                i = end < 0 ? source.Length : end;
                continue;
            }

            if (rest.StartsWith("/*"))
            {
                var end = source.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = end < 0 ? source.Length : end + 2;
                continue;
            }

            if (source[i] == '\'')
            {
                i = SkipChar(source, i);
                continue;
            }

            var start = i;
            var prefix = string.Empty;
            while (i < source.Length && (source[i] == '$' || source[i] == '@') && prefix.Length < 3)
            {
                prefix += source[i];
                i++;
            }

            if (!prefix.Contains('@') && source.AsSpan(i).StartsWith("\"\"\""))
            {
                var quotes = i;
                while (quotes < source.Length && source[quotes] == '"')
                {
                    quotes++;
                }

                var close = source.IndexOf(source[i..quotes], quotes, StringComparison.Ordinal);
                i = close < 0 ? source.Length : close + (quotes - i);
                continue;
            }

            if (i < source.Length && source[i] == '"')
            {
                var (text, after) = ReadString(source, i + 1, prefix.Contains('$'), prefix.Contains('@'));
                found.Add((text, start));
                i = after;
                continue;
            }

            i = prefix.Length == 0 ? start + 1 : i;
        }

        return found;
    }

    /// <summary>从开头引号的下一个字读到收尾引号，返回内容和收尾引号之后的位置（l10n-mac.py read_string）。</summary>
    private static (string Text, int After) ReadString(string source, int i, bool interpolated, bool verbatim)
    {
        var text = new StringBuilder();
        var holes = 0;
        while (i < source.Length)
        {
            var c = source[i];
            if (c == '"')
            {
                if (verbatim && i + 1 < source.Length && source[i + 1] == '"')
                {
                    text.Append('"');
                    i += 2;
                    continue;
                }

                break;
            }

            if (!verbatim && c == '\\' && i + 1 < source.Length)
            {
                var escape = source[i + 1];
                text.Append(escape switch { 'n' => '\n', 't' => '\t', 'r' => '\r', '0' => '\0', _ => escape });
                i += 2;
                continue;
            }

            if (interpolated && c == '{')
            {
                if (i + 1 < source.Length && source[i + 1] == '{')
                {
                    text.Append("{{");
                    i += 2;
                    continue;
                }

                i = SkipHole(source, i + 1);
                text.Append('{').Append(holes++).Append('}');
                continue;
            }

            if (interpolated && c == '}' && i + 1 < source.Length && source[i + 1] == '}')
            {
                text.Append("}}");
                i += 2;
                continue;
            }

            text.Append(c);
            i++;
        }

        var result = text.ToString();
        return (interpolated && holes == 0 ? result.Replace("{{", "{").Replace("}}", "}") : result, i + 1);
    }

    /// <summary>跳过插值的洞（里面的字符串、字符、括号），返回收尾「}」之后的位置（l10n-mac.py skip_hole）。</summary>
    internal static int SkipHole(string source, int i)
    {
        var depth = 0;
        while (i < source.Length)
        {
            var c = source[i];
            if (c == '"')
            {
                var one = i >= 1 ? source[i - 1] : ' ';
                var two = i >= 2 ? source.Substring(i - 2, 2) : string.Empty;
                (_, i) = ReadString(source, i + 1, one == '$' || two is "$@" or "@$", one == '@');
                continue;
            }

            if (c == '\'')
            {
                i = SkipChar(source, i);
                continue;
            }

            if (c is '(' or '{' or '[')
            {
                depth++;
            }
            else if (c is ')' or ']')
            {
                depth--;
            }
            else if (c == '}')
            {
                if (depth == 0)
                {
                    return i + 1;
                }

                depth--;
            }

            i++;
        }

        return i;
    }

    /// <summary>字符字面量 'x' / '\'' 之后的位置。</summary>
    internal static int SkipChar(string source, int i)
    {
        var j = i + 1;
        while (j < source.Length && source[j] != '\'')
        {
            j += source[j] == '\\' ? 2 : 1;
        }

        return j + 1;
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

    internal static string WindowsRoot([CallerFilePath] string path = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, ".."));
}
