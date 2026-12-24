// 日志里不记内容（PLAN-v58，照 mac LogTests.swift 的 contentStaysOutOfLogs）：扫 KittyTools 和 Core 的源码，每个 Log.Info / Warn / Error
// （和 Core 里的 log?.Invoke）写进去的式子，名字带 text / url / path / title / name / message 这些字眼、又不是个数、类型名、错误码的就报出来。
// 确实不是内容的，在那个文件里写一行「// 日志可记 <名字>：<为什么不是内容>」。自检（probe）那些前缀不查：平时不跑，诊断包里也看得出是自检。
// 顺带查每条的前缀都在 Core LogAreas 里登记过（没登记的会算到「通用」里）。
// 做法：先把源码变成骨架（注释没了、字符串只剩开头那个词、插值只剩花括号里的式子），再在骨架上拆式子，字符串里的引号、括号就不碍事。
// ponytail: 只看名字、不看类型：先存进一个看不出来的变量（var x = clip.Text）再记的查不出来；真漏过一次再加「往上找赋值」那一步。
using System.Text;
using System.Text.RegularExpressions;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class LogContentTests
{
    /// <summary>名字里有这些字眼的多半是用户的内容（service：用户给翻译服务起的名字）。</summary>
    private static readonly Regex Telling = new(
        "(?i:text|query|url|path|title|body|content|string|name|description|message|folder|file|exception|service)|(?:^|_)uri|Uri",
        RegexOptions.CultureInvariant);

    /// <summary>过一手还是原来的东西：看它前面的和括号里的。</summary>
    private static readonly Regex PassThrough = new(
        @"^(ToString|Join|Concat|Select|Take|Where|ToArray|ToList|Trim\w*|Replace|Substring|ToLower\w*|ToUpper\w*|First\w*|Last\w*|Value|Distinct|Order\w*|Reverse|Max|Min)$",
        RegexOptions.CultureInvariant);

    /// <summary>个数、错误码；LogName（写日志用的名字）、SourceOf（提示的原句）本来就是为日志挑过的。</summary>
    private static readonly Regex Harmless = new("^(Count|Length|HResult|nameof|LogName|SourceOf)$", RegexOptions.CultureInvariant);

    private static readonly Regex LogCall = new(@"(?<![\w.])(?:(?:Infrastructure\.)?Log\.(?:Info|Warn|Error)|log\?\.Invoke)\(", RegexOptions.CultureInvariant);

    private static readonly Regex Allowed = new(@"//\s*日志可记 (\w+)：", RegexOptions.CultureInvariant);

    private static readonly Regex Spaces = new(@"\s+", RegexOptions.CultureInvariant);

    private static readonly Regex Word = new(@"\G[A-Za-z0-9-]*", RegexOptions.CultureInvariant);

    /// <summary>骨架里的一个字符串：「"scroll"」或「$scroll(式子, )」。</summary>
    private static readonly Regex Literal = new(@"^[""$]([A-Za-z0-9-]*)[""(]", RegexOptions.CultureInvariant);

    private static readonly Regex LastName = new(@"(\w+)(<[^<>]*>)?$", RegexOptions.CultureInvariant);

    private static readonly Regex Dot = new(@"[?!]?\.$", RegexOptions.CultureInvariant);

    /// <summary>那条日志的话不是写在调用那里的：FileSearchHints.LogLine、SaveHotKeys 的参数、SyncRunner 传过来的（它自己的 log?.Invoke 照查）。</summary>
    private static readonly string[] WrittenElsewhere =
    [
        "KittyTools/Launcher/SearchIndexStatus.cs", "KittyTools/Settings/SettingsWindow.ShotKeys.cs", "KittyTools/Storage/SyncFolder.cs",
    ];

    [TestMethod]
    public void LogsCarryNoContent()
    {
        var found = Sources().SelectMany(source => Problems(source.File, source.Text)).ToList();
        Assert.AreEqual(0, found.Count, "日志里像是带了内容（确实不是的，在那个文件里写「// 日志可记 名字：理由」）：\n" + string.Join("\n", found));
    }

    [TestMethod]
    public void EveryPrefixIsRegistered()
    {
        var calls = 0;
        var unknown = new List<string>();
        foreach (var (file, text) in Sources())
        {
            foreach (var call in Calls(Skeleton(text)))
            {
                calls++;
                var prefixes = Prefixes(call.Arguments);
                if (prefixes.Count == 0 && !WrittenElsewhere.Contains(file))
                {
                    unknown.Add($"{file}:{call.Line} 不是字面量开头");
                }

                foreach (var prefix in prefixes.Where(prefix => LogAreas.Find(prefix) is null))
                {
                    unknown.Add($"{file}:{call.Line} {prefix}");
                }
            }
        }

        Assert.IsTrue(calls > 1000, $"只找到 {calls} 处，扫描器没找对");
        Assert.AreEqual(0, unknown.Count, "新的前缀要在 Core LogAreas 里登记：\n" + string.Join("\n", unknown));
    }

    /// <summary>扫描器自己找不找得到（mac scannerFindsContent）。</summary>
    [TestMethod]
    public void TheScannerFindsContent()
    {
        const string source = """
            // Log.Info($"clipboard.comment {item.Text}");
            Log.Info($"clipboard.recorded kind={item.Kind} chars={item.Text.Length} {string.Join(',', kinds)}");
            Log.Info($"clipboard.recorded {item.Text}");
            Log.Warn($"update.failed {error}");
            Log.Error($"update.failed {ex.GetType().Name} 0x{ex.HResult:X8}");
            Log.Error("db.failed", ex);
            Log.Info($"paste.sent to={(target is { } window ? window.Title : "-")} ok={path == other}");
            Log.Info($"scroll.speed {Name ?? "-"}"); // 日志可记 Name：哪一档速度
            log?.Invoke($"sync.done {string.Join(", ", files.Select(file => file.Path))}");
            Log.Info(open ? "home.opened" : $"home.closed {query.Trim()}");
            Log.Info($"ui-snapshots {name} saved");
            """;
        CollectionAssert.AreEqual(
            new[] { "x:3 Text", "x:4 error", "x:7 Title", "x:9 files", "x:9 Path", "x:10 query" },
            Problems("x", source).ToArray());
    }

    private static IEnumerable<(string File, string Text)> Sources()
    {
        var root = L10nTests.WindowsRoot();
        foreach (var path in new[] { "KittyTools", "KittyTools.Core" }
                     .SelectMany(folder => Directory.GetFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories)))
        {
            var file = Path.GetRelativePath(root, path).Replace('\\', '/');
            if (!file.Contains("/obj/", StringComparison.Ordinal) && !file.Contains("/bin/", StringComparison.Ordinal))
            {
                yield return (file, File.ReadAllText(path).Replace("\r\n", "\n"));
            }
        }
    }

    private static IEnumerable<string> Problems(string file, string source)
    {
        var allowed = Allowed.Matches(source).Select(match => match.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        foreach (var call in Calls(Skeleton(source)))
        {
            if (Prefixes(call.Arguments) is [var prefix, ..] && LogAreas.Find(prefix) == LogAreas.Probe)
            {
                continue;
            }

            var arguments = Split(call.Arguments, ",");
            if (call.Error && arguments.Count == 2)
            {
                // Error(话, ex)：第二个只写类型和错误码
                arguments.RemoveAt(1);
            }

            foreach (var suspect in arguments.SelectMany(Suspects))
            {
                if (!allowed.Contains(suspect))
                {
                    yield return $"{file}:{call.Line} {suspect}";
                }
            }
        }
    }

    /// <summary>骨架里的每个日志调用：第几行、是不是 Error、括号里的参数。</summary>
    private static IEnumerable<(int Line, bool Error, string Arguments)> Calls(string skeleton)
    {
        foreach (Match match in LogCall.Matches(skeleton))
        {
            var start = match.Index + match.Length;
            var end = start;
            for (var depth = 1; depth > 0 && end < skeleton.Length; end++)
            {
                depth += Nesting(skeleton[end]);
            }

            var line = skeleton[..match.Index].Count(c => c == '\n') + 1;
            yield return (line, match.Value.EndsWith("Error(", StringComparison.Ordinal), skeleton[start..(end - 1)]);
        }
    }

    /// <summary>这条日志开头的词；「条件 ? "a.b" : $"c.d"」两支都要，不是写在这里的给空的。</summary>
    private static List<string> Prefixes(string arguments)
    {
        var branches = Split(Spaces.Replace(Split(arguments, ",")[0], " ").Trim(), " ? ", " : ");
        return (branches.Count > 2 ? branches.Skip(1) : branches)
            .Select(branch => Literal.Match(branch))
            .Where(match => match.Success)
            .Select(match => match.Groups[1].Value)
            .ToList();
    }

    /// <summary>这个式子里像内容的名字。</summary>
    private static IEnumerable<string> Suspects(string expression)
    {
        var text = Spaces.Replace(expression, " ").Trim().TrimEnd('!').Trim();
        if (text.Length == 0 || text[0] == '"')
        {
            return Array.Empty<string>();
        }

        // 先拆开逗号：插值里有几个花括号，一个是比较、另一个照样要看
        if (Split(text, ",") is { Count: > 1 } several)
        {
            return several.SelectMany(Suspects);
        }

        // 箭头函数看函数体，?? 看两边，?: 只看两支（条件是真假）
        if (Split(text, "=>") is { Count: > 1 } lambda)
        {
            return Suspects(lambda[^1]);
        }

        if (Split(text, "??") is { Count: > 1 } either)
        {
            return either.SelectMany(Suspects);
        }

        if (Split(text, " ? ", " : ") is { Count: > 2 } branches)
        {
            return branches.Skip(1).SelectMany(Suspects);
        }

        if (text[0] == '!' || Split(text, " == ", " != ", " && ", " || ", " < ", " > ", " <= ", " >= ", " is ").Count > 1)
        {
            return Array.Empty<string>();
        }

        if (Split(text, " + ", " - ", " * ", " / ") is { Count: > 1 } terms)
        {
            return terms.SelectMany(Suspects);
        }

        var inside = string.Empty;
        if (text[^1] is ')' or ']')
        {
            var open = Opening(text);
            inside = text[(open + 1)..^1];
            text = text[..open].TrimEnd();
            if (text.Length == 0 || text[0] == '$')
            {
                // 光是一对括号，或者插值字符串：看里面
                return Suspects(inside);
            }
        }

        var match = LastName.Match(text);
        if (!match.Success)
        {
            return Array.Empty<string>();
        }

        var name = match.Groups[1].Value;
        var receiver = Dot.Replace(text[..match.Index].TrimEnd(), string.Empty);
        if (Harmless.IsMatch(name) || (name == "Name" && receiver.EndsWith("GetType()", StringComparison.Ordinal)))
        {
            return Array.Empty<string>();
        }

        if (PassThrough.IsMatch(name))
        {
            return Split(inside, ",").Prepend(receiver).SelectMany(Suspects);
        }

        var type = receiver is "string" or "String" || name is "string" or "String";
        var error = name == "Error" || (receiver.Length == 0 && name is "ex" or "e" or "error" or "err");
        return !type && (error || Telling.IsMatch(name)) ? new[] { name } : Array.Empty<string>();
    }

    /// <summary>在最外层拆开（括号里的不拆）。</summary>
    private static List<string> Split(string text, params string[] separators)
    {
        var parts = new List<string>();
        var start = 0;
        var depth = 0;
        var i = 0;
        while (i < text.Length)
        {
            depth += Nesting(text[i]);
            var at = i;
            var separator = depth == 0 ? separators.FirstOrDefault(item => string.CompareOrdinal(text, at, item, 0, item.Length) == 0) : null;
            if (separator is null)
            {
                i++;
                continue;
            }

            parts.Add(text[start..i]);
            i += separator.Length;
            start = i;
        }

        parts.Add(text[start..]);
        return parts;
    }

    /// <summary>text 以 ) 或 ] 收尾：和它配对的开头在哪。</summary>
    private static int Opening(string text)
    {
        var depth = 0;
        for (var i = text.Length - 1; i > 0; i--)
        {
            depth -= Nesting(text[i]);
            if (depth == 0)
            {
                return i;
            }
        }

        return 0;
    }

    private static int Nesting(char c) => c switch
    {
        '(' or '[' or '{' => 1,
        ')' or ']' or '}' => -1,
        _ => 0,
    };

    /// <summary>源码的骨架：行数不变，注释没了，字符 → ' '，字符串 → 「"开头那个词"」，插值 → 「$开头那个词(式子, 式子, )」。</summary>
    private static string Skeleton(string source)
    {
        var output = new StringBuilder(source.Length);
        var i = 0;
        while (i < source.Length)
        {
            if (At(source, i, "//"))
            {
                var end = source.IndexOf('\n', i);
                i = end < 0 ? source.Length : end;
                continue;
            }

            if (At(source, i, "/*"))
            {
                var end = source.IndexOf("*/", i + 2, StringComparison.Ordinal);
                end = end < 0 ? source.Length : end + 2;
                KeepLines(output, source[i..end]);
                i = end;
                continue;
            }

            if (source[i] == '\'')
            {
                output.Append("' '");
                i = L10nTests.SkipChar(source, i);
                continue;
            }

            var quote = i;
            while (quote < source.Length && source[quote] is '$' or '@')
            {
                quote++;
            }

            if (quote < source.Length && source[quote] == '"')
            {
                i = AppendString(output, source, i, quote);
                continue;
            }

            output.Append(source[i]);
            i++;
        }

        return output.ToString();
    }

    /// <summary>一段字符串（start 是 $、@ 或引号，quote 是引号）写进骨架，返回它后面的位置。</summary>
    private static int AppendString(StringBuilder output, string source, int start, int quote)
    {
        var prefix = source[start..quote];
        var verbatim = prefix.Contains('@');
        var opened = quote;
        while (opened < source.Length && source[opened] == '"')
        {
            opened++;
        }

        if (opened - quote >= 3 && !verbatim)
        {
            // 三引号的长字符串：日志里没有，整段跳过
            var close = source.IndexOf(source[quote..opened], opened, StringComparison.Ordinal);
            var after = close < 0 ? source.Length : close + opened - quote;
            output.Append("\"\"");
            KeepLines(output, source[start..after]);
            return after;
        }

        var interpolated = prefix.Contains('$');
        var word = Word.Match(source, quote + 1).Value;
        output.Append(interpolated ? $"${word}(" : $"\"{word}\"");
        var i = quote + 1;
        while (i < source.Length && (source[i] != '"' || (verbatim && At(source, i, "\"\""))))
        {
            if (source[i] == '"' || (source[i] == '\\' && !verbatim) || (interpolated && At(source, i, "{{")))
            {
                i += 2;
                continue;
            }

            if (interpolated && source[i] == '{')
            {
                // 冒号、逗号后面是格式，不看
                var end = L10nTests.SkipHole(source, i + 1);
                output.Append(Split(Skeleton(source[(i + 1)..(end - 1)]), ":", ",")[0]).Append(", ");
                i = end;
                continue;
            }

            if (source[i] == '\n')
            {
                output.Append('\n');
            }

            i++;
        }

        if (interpolated)
        {
            output.Append(')');
        }

        return i + 1;
    }

    private static bool At(string source, int i, string text) => string.CompareOrdinal(source, i, text, 0, text.Length) == 0;

    private static void KeepLines(StringBuilder output, string skipped) => output.Append('\n', skipped.Count(c => c == '\n'));
}
