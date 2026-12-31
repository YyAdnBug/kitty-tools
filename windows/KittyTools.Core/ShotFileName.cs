// 截图文件叫什么（设置 › 截图 › 高级「截图文件名」，照 mac ShotFileName）：一句带花括号的规则，出文件的那一刻换成当时的日期、时间、
// 正在用的程序；留空 = 默认的「截图 2026-09-24 22.46.10」。管存储、另存为的建议名、拖出去、拷贝成文件、共享；录屏、录音不跟。
// 中英两种写法都认：规则跟着同步到界面语言不一样的另一台电脑上。纯函数，配单测。
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace KittyTools.Core;

public static partial class ShotFileName
{
    /// <summary>能填的词：中文、英文（和译文表 shot.token.* 一致，单测对着）。先后同「插入」菜单。</summary>
    public static readonly IReadOnlyList<(string Id, string Chinese, string English)> Tokens = new[]
    {
        ("shot.token.date", "日期", "date"), ("shot.token.time", "时间", "time"), ("shot.token.app", "App", "app"),
        ("shot.token.year", "年", "year"), ("shot.token.month", "月", "month"), ("shot.token.day", "日", "day"),
        ("shot.token.hour", "时", "hour"), ("shot.token.minute", "分", "minute"), ("shot.token.second", "秒", "second"),
    };

    /// <summary>文件名最多这么多 UTF-8 字节（mac 的上限，规则跟着同步，两边起出来的一样长）；NTFS 是 255 个 UTF-16 字，更宽。</summary>
    private const int MaxBytes = 200;

    /// <summary>这个词填进规则里的样子（跟界面语言）。</summary>
    public static string Text((string Id, string Chinese, string English) token) => "{" + L10n.Id(token.Id, token.Chinese) + "}";

    /// <summary>默认的规则，写成规则的样子（输入框里灰着的那一句）。</summary>
    public static string Standard => $"{Noun} {Text(Tokens[0])} {Text(Tokens[1])}";

    /// <summary>前缀跟着存的那一刻的界面语言（mac shot.fileName：Screenshot）；存下来就是用户的文件名，之后不拿它认东西。</summary>
    private static string Noun => L10n.Id("shot.fileName", "截图");

    /// <summary>
    /// 规则 → 文件名（不带扩展名）。认不出的花括号原样留着；文件名不收的字符换成「-」，不以「.」开头结尾，最多 200 字节；
    /// Windows 的保留名（CON、COM1…）后面补「-」。什么都不剩就用默认的。
    /// </summary>
    // ponytail: 「/」「\」也换成「-」，不当成子文件夹（mac 同）；要按月分文件夹时再在快速存储那里建
    public static string Name(string? rule, DateTime date, string? app)
    {
        var day = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var clock = date.ToString("HH.mm.ss", CultureInfo.InvariantCulture);
        rule ??= string.Empty;
        var filled = Token().Replace(rule.Length > 300 ? rule[..300] : rule, match => Id(match.Groups[1].Value) switch
        {
            "shot.token.date" => day,
            "shot.token.time" => clock,
            "shot.token.app" => app ?? string.Empty,
            "shot.token.year" => day[..4],
            "shot.token.month" => day[5..7],
            "shot.token.day" => day[8..],
            "shot.token.hour" => clock[..2],
            "shot.token.minute" => clock[3..5],
            "shot.token.second" => clock[6..],
            _ => match.Value,
        });

        var name = new StringBuilder(filled.Length);
        foreach (var letter in filled)
        {
            var kept = "/\\:|?*\"<>".Contains(letter) || char.IsControl(letter) ? '-' : letter;
            if (kept != ' ' || name.Length == 0 || name[^1] != ' ')
            {
                name.Append(kept);
            }
        }

        var trimmed = Trim(name.ToString());
        while (Encoding.UTF8.GetByteCount(trimmed) > MaxBytes)
        {
            // 按用户看到的一个字去掉，表情不会剩半个
            var last = StringInfo.ParseCombiningCharacters(trimmed)[^1];
            trimmed = trimmed[..last];
        }

        trimmed = Trim(trimmed);
        return trimmed.Length == 0 ? $"{Noun} {day} {clock}" : Reserved().IsMatch(trimmed) ? Guarded(trimmed) : trimmed;
    }

    private static string? Id(string word)
        => Tokens.FirstOrDefault(token => word.Equals(token.Chinese, StringComparison.OrdinalIgnoreCase) ||
            word.Equals(token.English, StringComparison.OrdinalIgnoreCase)).Id;

    private static string Trim(string name)
    {
        var (start, end) = (0, name.Length);
        while (start < end && Edge(name[start]))
        {
            start++;
        }

        while (end > start && Edge(name[end - 1]))
        {
            end--;
        }

        return name[start..end];
        static bool Edge(char letter) => letter == '.' || char.IsWhiteSpace(letter);
    }

    /// <summary>「CON」「con.备份」这样的，系统当设备名、文件建不出来：第一个点前面补「-」。</summary>
    private static string Guarded(string name)
    {
        var dot = name.IndexOf('.');
        return dot < 0 ? name + "-" : name[..dot] + "-" + name[dot..];
    }

    [GeneratedRegex(@"\{([^{}]+)\}")]
    private static partial Regex Token();

    [GeneratedRegex(@"^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³])\s*(\.|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Reserved();
}
