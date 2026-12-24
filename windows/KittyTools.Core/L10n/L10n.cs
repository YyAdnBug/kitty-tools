// 界面语言和查表（PLAN-v37 A，照 mac Shell/InterfaceLanguage.swift + Localizable.xcstrings 的用法；规矩在 mac TRANSLATION.md，
// Windows 的写法在 PLAN-v37 §3）。
// - 只有简体中文和英文两份字：中文就是代码里的字面量（中文原文当键，代码读起来和以前一样），英文查生成的表（L10nTable.*.cs，
//   mac 导入的 + Windows 各区自己写的）；查不到原样显示中文，测试档里记一次日志（Missing）。
// - 语言启动时定一次（App 在 Settings.Load 之后、第一次取字之前调 Start），改了要重新打开才生效（同 mac：系统在第一次取字时定下）。
//   跟随系统 = 系统语言列表里第一个认得的：英语 → 英文，中文（简繁都算，繁体落回简体）→ 中文，一个都不认得 → 中文（开发语言）。
// - 带参数的用 .NET 的复合格式：T("已拷贝 {0} 条", n)，键里写 {0}（不拼接：英文语序不一样）。不带参数的 T("…") 不过 Format，
//   字里的 { } 原样；带参数的键里原有的 { } 写成 {{ }}。日期、数字按 Culture（界面是中文时 zh-CN、英文时 en-当地）格式化：
//   T("{0:M月d日}", date) 在英文表里写 "{0:MMM d}"。
// - 英文分单复数：表里写 {k|一个时|别的}（k 是那个数是第几个参数，两边可以再有 {0} 这些），格式化之前按第 k 个参数是不是 1 挑一边
//   （Pick）；同 mac 英文的 one / other（1 item / 2 items，0 items）。
// - 同一个中文、英文不一样的（动作「截图」Take Screenshot / 页名「截图」Screenshot）：L10n.Id("action.screenshot", "截图")，
//   id 照 mac 的显式键（<族>.<名>）。
// 存进设置、数据库、同步、导出、文件名之后还要认回来的字不翻（mac「存原文、显示时翻」），日志不翻。
// 日志里要记「弹了哪一句提示」时记的是模板原句（SourceOf，PLAN-v58）：填进去的文件名、内容不进日志。
using System.Globalization;
using System.Text;

namespace KittyTools.Core;

/// <summary>代码里写 T("中文")：全局 using static 进来的只有这一个名字（KittyTools、KittyTools.Core 两个工程的 csproj）。</summary>
public static class Loc
{
    /// <summary>界面上的一句：中文时原样，英文时查表（查不到原样）。</summary>
    public static string T(string chinese) => L10n.Translate(chinese);

    /// <summary>带参数的一句：键里写 {0} {1}，按界面语言的 Culture 格式化；英文分单复数的按参数挑（L10n.Pick）。</summary>
    public static string T(string chinese, params object?[] args) => L10n.Format(L10n.Translate(chinese), chinese, args);
}

public static class L10n
{
    /// <summary>设置里存的值（Settings.InterfaceLanguage，同 mac InterfaceLanguage 的 rawValue）：跟随系统、简体中文、English。</summary>
    public const string FollowSystem = "system";

    public const string Chinese = "zh-Hans";

    public const string English = "en";

    /// <summary>这次运行界面是不是英文（Start 定下，之后不变）。单测里默认中文。</summary>
    public static bool IsEnglish { get; private set; }

    /// <summary>界面语言对应的区域格式：中文 zh-CN；英文用系统的英文区域（en-GB 的人照旧日月年），系统不是英文时 en-US。</summary>
    public static CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("zh-CN");

    /// <summary>查不到英文时调一次（每个键一次；App 只在测试档接上日志）。</summary>
    public static Action<string>? Missing { get; set; }

    private static readonly HashSet<string> Reported = new(StringComparer.Ordinal);

    private static readonly Lazy<Dictionary<string, string>> Table = new(L10nTable.Build);

    /// <summary>启动时定这次运行的语言（App 里一次；单测里切英文用它，测完切回中文）。</summary>
    public static void Start(string? choice, IReadOnlyList<string> systemLanguages)
    {
        IsEnglish = Resolve(choice, systemLanguages);
        Culture = IsEnglish
            ? CultureInfo.CurrentCulture.TwoLetterISOLanguageName == "en" ? CultureInfo.CurrentCulture : CultureInfo.GetCultureInfo("en-US")
            : CultureInfo.GetCultureInfo("zh-CN");
        DayFirst = IsEnglish && Culture.DateTimeFormat.MonthDayPattern.TrimStart().StartsWith('d');
    }

    /// <summary>英文区域是日在月前的（en-GB、en-AU、en-IN）：英文表里的日期写的是美式「MMM d」，格式化前换成「d MMM」。</summary>
    private static bool DayFirst { get; set; }

    /// <summary>
    /// 「{0:MMM d}」→「{0:d MMM}」、「MMM d, yyyy」→「d MMM yyyy」、「dddd, MMM d」→「dddd d MMM」（mac 的日期跟 locale：en-GB「Tuesday 8 Dec」）。
    /// 英文表只写这几种美式写法（月份全写的「MMMM」不在表里，换了会错）；截图历史的组标题是「M/d」「M/d/yyyy」（PLAN-v50）。
    /// </summary>
    public static string DayFirstDates(string template) => template
        .Replace("MMM d, yyyy", "d MMM yyyy", StringComparison.Ordinal)
        .Replace("MMM d", "d MMM", StringComparison.Ordinal)
        .Replace("dddd, d MMM", "dddd d MMM", StringComparison.Ordinal)
        .Replace("{0:M/d", "{0:d/M", StringComparison.Ordinal);

    /// <summary>选 choice、系统语言列表是 system 时界面是不是英文（mac InterfaceLanguage.resolved）。</summary>
    public static bool Resolve(string? choice, IReadOnlyList<string> system) => choice switch
    {
        English => true,
        Chinese => false,
        _ => SystemIsEnglish(system),
    };

    /// <summary>
    /// 跟随系统时是不是英文：语言列表（BCP 47，zh-Hans-CN、en-GB 这种）从前往后第一个认得的——en 开头是英文，zh 开头（含繁体）是中文；
    /// 一个都不认得（只有德语、日语）是中文（开发语言，同 mac 没有那种语言的字时落回 zh-Hans）。
    /// </summary>
    public static bool SystemIsEnglish(IReadOnlyList<string> system)
    {
        foreach (var language in system)
        {
            if (language.StartsWith("en", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (language.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return false;
    }

    /// <summary>
    /// 升级保持中文（mac InterfaceLanguage.keepChineseOnUpgrade）：带英文的版本第一次打开、是升级（设置文件在）、没自己选过、
    /// 按系统会落到英文 → 定成简体中文。返回要存的值；null = 不动。
    /// </summary>
    public static string? KeepChineseOnUpgrade(bool upgrading, string? stored, IReadOnlyList<string> system)
        => upgrading && (stored is null or FollowSystem) && SystemIsEnglish(system) ? Chinese : null;

    /// <summary>设置里存的值收拾一下：认不出的（手改坏了、以后的版本加了别的语言）当跟随系统。</summary>
    public static string Normalize(string? stored) => stored is Chinese or English ? stored : FollowSystem;

    /// <summary>当前语言的那一句（不带参数的模板）。</summary>
    public static string Translate(string chinese) => Remember(IsEnglish ? Lookup(chinese) ?? Miss(chinese, chinese) : chinese, chinese);

    /// <summary>显式 id 的一句（同一个中文、英文不一样时，mac 的显式键）：中文时就是 chinese。</summary>
    public static string Id(string id, string chinese) => Remember(IsEnglish ? Lookup(id) ?? Miss(id, chinese) : chinese, chinese);

    /// <summary>显式 id、带参数。</summary>
    public static string Id(string id, string chinese, params object?[] args) => Format(Id(id, chinese), chinese, args);

    /// <summary>并列的几个名字连成一串（mac joinedAsList，显式键 list.enumeration）：中文「剪贴板、启动器」，英文「Clipboard, Launcher」。</summary>
    public static string List(IEnumerable<string> names) => string.Join(Id("list.enumeration", "、"), names);

    /// <summary>几句话并成一句（mac joinedAsClauses，显式键 list.semicolon）：中文「；」，英文「; 」。</summary>
    public static string Clauses(IEnumerable<string> parts) => string.Join(Id("list.semicolon", "；"), parts);

    /// <summary>不管界面是什么语言，这一句的英文（没有就原样）：中文界面里打英文也搜得到（启动器、设置搜索，C 部分用）。</summary>
    public static string InEnglish(string chinese) => Lookup(chinese) ?? chinese;

    /// <summary>表里有没有这一句的英文（单测：T 里的字都有英文）。</summary>
    public static bool Has(string key) => Lookup(key) is not null;

    /// <summary>
    /// 搜索认的几种说法（PLAN-v37 C，mac 拍板 D7「搜索中英都认」）：当前语言的、中文原文、英文（表里有才有），去重、按这个先后。
    /// 中文界面里打英文、英文界面里打中文都对得上。id 不是 null 时按显式键取当前语言和英文（「截图」动作 Take Screenshot）。
    /// 不带汉字的（OCR、Everything、设置搜索的英文词）不当成漏翻的字去报（Translate 查不到会记一次 Missing）。
    /// </summary>
    public static IReadOnlyList<string> SearchForms(string chinese, string? id = null)
    {
        var forms = new List<string>(3);
        var current = id is not null ? Id(id, chinese) : HasHan(chinese) ? Translate(chinese) : chinese;
        foreach (var form in new[] { current, chinese, Lookup(id ?? chinese) })
        {
            if (!string.IsNullOrEmpty(form) && !forms.Contains(form))
            {
                forms.Add(form);
            }
        }

        return forms;
    }

    /// <summary>最近给出去的字各是哪一句（SourceOf 用）；满了从头盖。</summary>
    private static readonly (string? Shown, string Chinese)[] Recent = new (string?, string)[256];

    private static int _recentAt;

    private static string Remember(string shown, string chinese)
    {
        lock (Recent)
        {
            Recent[_recentAt] = (shown, chinese);
            _recentAt = (_recentAt + 1) % Recent.Length;
        }

        return shown;
    }

    /// <summary>
    /// 界面上这句话是哪一句 T 出来的：给中文原句，带参数的给模板（「已拷贝 {0} 条」）——写日志用（PLAN-v58 L5，mac 记的是
    /// LocalizedStringResource 的 key），填进去的字不带出来。不是 T 出来的（别人写的字）、太久以前的给 &lt;other&gt;。
    /// ponytail: 只认最近 256 句；提示都是当场拼、当场弹，认不出的多了再改成按表反查。
    /// </summary>
    public static string SourceOf(string? shown)
    {
        if (string.IsNullOrEmpty(shown))
        {
            return "-";
        }

        lock (Recent)
        {
            for (var back = 1; back <= Recent.Length; back++)
            {
                var entry = Recent[(_recentAt - back + Recent.Length) % Recent.Length];
                if (entry.Shown == shown)
                {
                    return entry.Chinese;
                }
            }
        }

        return "<other>";
    }

    private static bool HasHan(string text) => text.Any(c => c is >= '\u3400' and <= '\u9FFF');

    /// <summary>同上，空格连成一串（速查表这种「拼起来再 Contains」的搜索用）。</summary>
    public static string SearchText(string chinese) => string.Join(' ', SearchForms(chinese));

    private static string? Lookup(string key) => Table.Value.TryGetValue(key, out var english) ? english : null;

    private static string Miss(string key, string fallback)
    {
        if (Missing is { } report)
        {
            bool first;
            lock (Reported)
            {
                first = Reported.Add(key);
            }

            if (first)
            {
                report(key);
            }
        }

        return fallback;
    }

    /// <summary>
    /// 按 Culture 格式化；英文的模板先挑单复数。模板坏了（括号对不上、参数号超了）不让界面崩：退回中文模板，再不行原样。
    /// </summary>
    public static string Format(string template, string chinese, object?[] args)
    {
        try
        {
            var picked = Pick(template, args);
            return Remember(string.Format(Culture, DayFirst ? DayFirstDates(picked) : picked, args), chinese);
        }
        catch (FormatException)
        {
            Miss("format:" + chinese, chinese);
            try
            {
                return Remember(string.Format(Culture, chinese, args), chinese);
            }
            catch (FormatException)
            {
                return template;
            }
        }
    }

    /// <summary>
    /// 把模板里的 {k|一个时|别的} 换成其中一边（第 k 个参数是 1 / -1 时左边，别的右边）；两边里可以再有 {0} 这样的格式项和 {{ }}。
    /// 没有这种写法的原样返回。ponytail: 两边的字里不能有「|」（mac 导入时查过，Windows 自己写的照这个）；要别的语言的更多复数形式再换成 CLDR 规则。
    /// </summary>
    public static string Pick(string template, object?[] args)
    {
        if (template.IndexOf('|') < 0)
        {
            return template;
        }

        var output = new StringBuilder(template.Length);
        for (var i = 0; i < template.Length; i++)
        {
            var c = template[i];
            if ((c == '{' || c == '}') && i + 1 < template.Length && template[i + 1] == c)
            {
                output.Append(c).Append(c);
                i++;
                continue;
            }

            if (c == '{')
            {
                if (TryPlural(template, i, args, out var chosen, out var end))
                {
                    output.Append(Pick(chosen, args));
                    i = end;
                    continue;
                }

                // 普通的格式项：原样抄到它的「}」（{0}} 这种后面紧跟的「}」不当成转义）
                var close = template.IndexOf('}', i);
                if (close < 0)
                {
                    output.Append(template, i, template.Length - i);
                    break;
                }

                output.Append(template, i, close - i + 1);
                i = close;
                continue;
            }

            output.Append(c);
        }

        return output.ToString();
    }

    /// <summary>从 start（一个「{」）读 {k|a|b}：成了给出挑中的那一边和收尾的「}」在哪。</summary>
    private static bool TryPlural(string template, int start, object?[] args, out string chosen, out int end)
    {
        chosen = string.Empty;
        end = start;
        var i = start + 1;
        var digits = i;
        while (i < template.Length && char.IsAsciiDigit(template[i]))
        {
            i++;
        }

        if (i == digits || i >= template.Length || template[i] != '|' ||
            !int.TryParse(template.AsSpan(digits, i - digits), NumberStyles.None, CultureInfo.InvariantCulture, out var index))
        {
            return false;
        }

        var forms = new List<string>(2);
        var form = new StringBuilder();
        var depth = 0;
        for (i++; i < template.Length; i++)
        {
            var c = template[i];
            // 先认格式项的收尾：「{1}}」是 {1} 加上这一段的「}」，不是转义的「}}」
            if (c == '}' && depth > 0)
            {
                depth--;
                form.Append(c);
                continue;
            }

            if ((c == '{' || c == '}') && i + 1 < template.Length && template[i + 1] == c)
            {
                form.Append(c).Append(c);
                i++;
                continue;
            }

            if (c == '{')
            {
                depth++;
            }
            else if (c == '}')
            {
                forms.Add(form.ToString());
                if (forms.Count != 2)
                {
                    return false;
                }

                chosen = IsOne(index < args.Length ? args[index] : null) ? forms[0] : forms[1];
                end = i;
                return true;
            }
            else if (c == '|' && depth == 0)
            {
                forms.Add(form.ToString());
                form.Clear();
                continue;
            }

            form.Append(c);
        }

        return false;
    }

    /// <summary>英文的「一个」：整数 1 或 -1（浮点 1.0 也算，.NET 把它印成「1」）。</summary>
    private static bool IsOne(object? value) => value switch
    {
        int number => Math.Abs((long)number) == 1,
        long number => number is 1 or -1,
        uint number => number == 1,
        ulong number => number == 1,
        short number => number is 1 or -1,
        ushort number => number == 1,
        byte number => number == 1,
        sbyte number => number is 1 or -1,
        double number => Math.Abs(number) == 1,
        float number => Math.Abs(number) == 1,
        decimal number => Math.Abs(number) == 1,
        _ => false,
    };
}
