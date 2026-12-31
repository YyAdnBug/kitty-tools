// 正在播放的歌词（PLAN-v67，mac Shell/Lyrics.swift；纯函数，配单测 IslandLyricsTests，期望值照 mac）：该不该问、问什么、挑哪一条、解析、播到哪该唱哪句。
// 取词、按句垂在刘海下面在 App 的 Shell/NoticeLyrics.cs。查的是 lrclib.net（免费、不用注册的歌词库）带时间的歌词。
// - **歌名、艺人、专辑、时长会发给 lrclib.net**：所以默认不显示、设置里写明、导入时说一声。浏览器里放的一律不查（标题是网页的，可能是私事），
//   没有艺人、30 秒以内、15 分钟以上的（提示音、播客）也不查。
// - 宁可没有，不放别人的词：时长差 3 秒以上的不要（同一首的现场版、MV 版词一样、时间不一样），「Track 7 · Unknown Artist」这种认不出是哪首的不问。
//   没有时间的词不要——不知道唱到哪。
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace KittyTools.Core;

/// <summary>一句：从第几秒开始唱；Text 是空的 = 这一段没有词（间奏）。</summary>
public readonly record struct LyricLine(double At, string Text);

/// <summary>拿什么去问。</summary>
public sealed record LyricsQuery(string Title, string Artist, string? Album, double Duration);

/// <summary>lrclib 的一条（别的字段不看）。</summary>
public sealed record LyricsRecord(string? TrackName, double? Duration, string? SyncedLyrics);

public static partial class IslandLyrics
{
    /// <summary>在哪显示（设置键 islandLyrics，存法同 mac）：不显示 / 在卡片里 / 在刘海下面。</summary>
    public const string Off = "off";
    public const string Card = "card";
    public const string Always = "always";
    public static readonly string[] Places = { Off, Card, Always };

    /// <summary>提前多少秒换到下一句：字淡着进来要约 0.3 秒，等到点才换看着总慢半拍。</summary>
    public const double Lead = 0.25;

    /// <summary>时长差多少秒以内才算同一个录音。</summary>
    public const double Tolerance = 3;

    public const int MaxLines = 500;

    /// <summary>一份词最多看这么多字（平常几千；解析在主线程）。</summary>
    public const int MaxText = 60_000;

    /// <summary>回来的 JSON 最多收这么大（搜索一次最多 20 条、每条带三份词，平常 200–400 KB）。</summary>
    public const int MaxBytes = 4 << 20;

    // MARK: 该不该问、问什么

    /// <summary>这一首拿什么去问；不该问的是 null（文件头写了哪些）。</summary>
    public static LyricsQuery? Query(string title, string? artist, string? album, double? duration, bool fromBrowser)
    {
        title = title.Trim();
        artist = artist?.Trim() ?? string.Empty;
        return fromBrowser || title.Length == 0 || artist.Length == 0 || duration is not (>= 30 and <= 900) || NamesNoSong(title, artist)
            ? null
            : new LyricsQuery(title, artist, string.IsNullOrEmpty(album) ? null : album, duration.Value);
    }

    /// <summary>没打标签的文件：艺人是「未知」，或者歌名只是第几轨——全世界没认出来的盘都叫这个名字，查到的一定是别人的词。</summary>
    public static bool NamesNoSong(string title, string artist)
        => artist.ToLowerInvariant() is "unknown" or "unknown artist" or "未知" or "未知艺人" or "未知艺术家" or "未知歌手" || Untitled().IsMatch(title);

    /// <summary>
    /// 放歌的是不是浏览器（系统媒体会话的 SourceAppUserModelId）：名字在表里的，和 Mozilla 那一家的（AUMID 是安装位置算出来的 16 位十六进制）。
    /// 装成应用的网页（Chrome._crx_…）也是浏览器。宁可多认：认成浏览器只是不查词。
    /// </summary>
    public static bool IsBrowser(string? appUserModelId)
    {
        if (string.IsNullOrWhiteSpace(appUserModelId))
        {
            return true;
        }

        var id = appUserModelId.Trim().ToLowerInvariant();
        return MozillaId().IsMatch(id) || BrowserIds.Any(name =>
            id == name || id == name + ".exe" || id.StartsWith(name + ".", StringComparison.Ordinal) || id.StartsWith(name + "_", StringComparison.Ordinal)) ||
            PublicLinkRules.IsBrowser(id.EndsWith(".exe", StringComparison.Ordinal) ? id : id + ".exe", Array.Empty<string>()) ||
            id.Contains("_crx_", StringComparison.Ordinal) || id.Contains("browser", StringComparison.Ordinal);
    }

    private static readonly string[] BrowserIds =
    {
        "chrome", "google.chrome", "msedge", "microsoftedge", "microsoft.microsoftedge", "firefox", "mozilla.firefox", "brave", "opera", "operastable", "operagxstable",
        "vivaldi", "chromium", "arc", "thebrowsercompany.arc", "yandex", "ucbrowser", "maxthon", "sogouexplorer", "360se", "360chrome", "duckduckgo",
    };

    // MARK: 问的地址、回来的

    public const string Host = "https://lrclib.net/api/";

    public static string Url(string path, params (string Name, string Value)[] items)
        => Host + path + "?" + string.Join('&', items.Select(item => item.Name + "=" + Uri.EscapeDataString(item.Value)));

    /// <summary>先按歌名 + 艺人 + 专辑 + 时长问准的。</summary>
    public static string GetUrl(LyricsQuery query)
    {
        var items = new List<(string, string)>
        {
            ("track_name", query.Title), ("artist_name", query.Artist),
            ("duration", Math.Round(query.Duration, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture)),
        };
        if (query.Album is { } album)
        {
            items.Add(("album_name", album));
        }

        return Url("get", items.ToArray());
    }

    /// <summary>没有准的再搜一遍、按时长挑。</summary>
    public static string SearchUrl(LyricsQuery query) => Url("search", ("track_name", Plain(query.Title)), ("artist_name", query.Artist));

    /// <summary>get 回一条、search 回一串；拆不开是空的。</summary>
    public static List<LyricsRecord> Records(ReadOnlyMemory<byte> json)
    {
        var records = new List<LyricsRecord>();
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Array)
            {
                records.AddRange(root.EnumerateArray().Select(One));
            }
            else if (root.ValueKind == JsonValueKind.Object)
            {
                records.Add(One(root));
            }
        }
        catch (JsonException)
        {
            // 当没有
        }

        return records;

        static LyricsRecord One(JsonElement item)
        {
            string? Text(string name)
                => item.ValueKind == JsonValueKind.Object && item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
            double? duration = item.ValueKind == JsonValueKind.Object && item.TryGetProperty("duration", out var seconds) &&
                               seconds.ValueKind == JsonValueKind.Number && seconds.TryGetDouble(out var number) ? number : null;
            return new LyricsRecord(Text("trackName"), duration, Text("syncedLyrics"));
        }
    }

    /// <summary>服务器说歇多久（秒）：没说、说得不像话时按一分钟，最多一小时。</summary>
    public static double RestSeconds(string? header)
        => double.TryParse(header, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && double.IsFinite(seconds) && seconds > 0
            ? Math.Min(seconds + 1, 3600)
            : 60;

    /// <summary>歌名后面的附注（(feat. …)、（Live）、- Remastered 2011）搜的时候去掉；整个都是附注的原样。</summary>
    public static string Plain(string title)
    {
        // 搜索结果里的歌名是外来的、可能长得离谱
        title = title.Length > 300 ? title[..300] : title;
        var bracket = title.IndexOfAny(new[] { '(', '（', '[', '【' });
        var cut = bracket < 0 ? title : title[..bracket];
        var dash = cut.IndexOf(" -", StringComparison.Ordinal);
        while (dash >= 0)
        {
            if (dash + 2 < cut.Length && char.IsWhiteSpace(cut[dash + 2]))
            {
                cut = cut[..dash];
                break;
            }

            dash = cut.IndexOf(" -", dash + 2, StringComparison.Ordinal);
        }

        cut = cut.Trim();
        return cut.Length == 0 ? title : cut;
    }

    /// <summary>挑一条：有时间的、时长差 3 秒以内的、歌名对得上的，取时长最近的。一条都没有是 null。simplify：繁体转简体（系统的，App 给）。</summary>
    public static List<LyricLine>? Pick(IEnumerable<LyricsRecord> records, LyricsQuery query, Func<string, string>? simplify = null)
    {
        var wanted = Key(Plain(query.Title), simplify);
        foreach (var record in records
                     .Where(record =>
                     {
                         var name = Key(Plain(record.TrackName ?? string.Empty), simplify);
                         return Gap(record) <= Tolerance && name.Length > 0 &&
                                (name.Contains(wanted, StringComparison.Ordinal) || wanted.Contains(name, StringComparison.Ordinal));
                     })
                     .OrderBy(Gap))
        {
            var lines = Parse(record.SyncedLyrics ?? string.Empty);
            if (lines.Any(line => line.Text.Length > 0))
            {
                return lines;
            }
        }

        return null;

        double Gap(LyricsRecord record) => Math.Abs((record.Duration ?? double.PositiveInfinity) - query.Duration);
    }

    /// <summary>比歌名用：只留字和数字、不分大小写、全角半角、繁简、声调。</summary>
    private static string Key(string title, Func<string, string>? simplify)
    {
        var plain = simplify?.Invoke(title) ?? title;
        var key = new StringBuilder();
        foreach (var rune in plain.Normalize(NormalizationForm.FormKD).EnumerateRunes())
        {
            if (Rune.IsLetterOrDigit(rune))
            {
                key.Append(Rune.ToLowerInvariant(rune).ToString());
            }
        }

        return key.ToString();
    }

    // MARK: 解析、挑哪一句

    /// <summary>
    /// 解 LRC：一行可以有几个时间（副歌），[offset:±毫秒] 正的是提前；[ar:…] 这类说明不要，行里逐字的 &lt;mm:ss.xx&gt; 去掉。
    /// 外来的字：一句最多 200 个字、最多 MaxLines 句，控制字符去掉。空行是间奏，短的不算（上一句接着留着）：不然刘海下面那一条收一下又弹出来。
    /// </summary>
    public static List<LyricLine> Parse(string text)
    {
        var lines = new List<LyricLine>();
        var offset = 0.0;
        foreach (var range in SplitLines(text.Length > MaxText ? text[..MaxText] : text))
        {
            var rest = range.TrimStart();
            if (Offset().Match(rest) is { Success: true } tag)
            {
                offset = double.Parse(tag.Groups[1].Value, CultureInfo.InvariantCulture) / 1000;
                continue;
            }

            var times = new List<double>();
            while (Stamp().Match(rest) is { Success: true } stamp)
            {
                times.Add(double.Parse(stamp.Groups[1].Value, CultureInfo.InvariantCulture) * 60 +
                          double.Parse(stamp.Groups[2].Value.Replace(':', '.'), CultureInfo.InvariantCulture));
                rest = rest[stamp.Length..].TrimStart();
            }

            if (times.Count == 0)
            {
                continue;
            }

            var words = string.Concat(Word().Replace(rest, string.Empty).Where(letter => !char.IsControl(letter))).Trim();
            if (new StringInfo(words) is { LengthInTextElements: > 200 } info)
            {
                words = info.SubstringByTextElements(0, 200);
            }

            lines.AddRange(times.Select(at => new LyricLine(at, words)));
            if (lines.Count >= MaxLines)
            {
                break;
            }
        }

        var sorted = lines.Take(MaxLines).Select(line => line with { At = Math.Max(line.At - offset, 0) }).OrderBy(line => line.At).ToList();
        return sorted.Where((line, index) => line.Text.Length > 0 || index + 1 >= sorted.Count || sorted[index + 1].At - line.At >= 5).ToList();
    }

    private static IEnumerable<string> SplitLines(string text)
        => text.Split(new[] { "\r\n", "\n", "\r", "\u2028", "\u2029", "\u0085" }, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>播到 position 时正唱着第几句（提前 Lead 换）；还没开始唱是 −1。</summary>
    public static int Index(IReadOnlyList<LyricLine> lines, double position)
    {
        for (var index = lines.Count - 1; index >= 0; index--)
        {
            if (lines[index].At <= position + Lead)
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>还有几秒换到下一句；没有下一句、不在走（暂停、缓冲、没有进度）是 null。</summary>
    public static double? UntilNext(IReadOnlyList<LyricLine> lines, MediaSnapshot snapshot, DateTime now)
    {
        if (!snapshot.IsPlaying || snapshot.Rate <= 0 || MediaRules.Position(snapshot, now) is not { } position)
        {
            return null;
        }

        var next = Index(lines, position) + 1;
        return next < lines.Count ? (lines[next].At - Lead - position) / snapshot.Rate : null;
    }

    /// <summary>垂着的这一句停几秒：到下一句换上来再多一点（不然两句中间收一下又出来）；后面空着很久的最多停 8 秒。</summary>
    public static double Stay(double? untilNext) => Math.Min(untilNext ?? 8, 8) + 0.4;

    [GeneratedRegex(@"^(audio ?)?(track|untitled|音轨|曲目)[ _]*\d+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Untitled();

    [GeneratedRegex(@"^\[offset:\s*([+-]?\d{1,6})\s*\]", RegexOptions.CultureInvariant)]
    private static partial Regex Offset();

    [GeneratedRegex(@"^\[(\d{1,3}):(\d{1,2}(?:[.:]\d{1,3})?)\]", RegexOptions.CultureInvariant)]
    private static partial Regex Stamp();

    [GeneratedRegex(@"<\d{1,3}:\d{1,2}(?:[.:]\d{1,3})?>", RegexOptions.CultureInvariant)]
    private static partial Regex Word();

    [GeneratedRegex("^[0-9a-f]{16}$", RegexOptions.CultureInvariant)]
    internal static partial Regex MozillaId();
}
