// 日志的一行、日志文件留多久、日志窗口怎么读怎么筛（PLAN-v58，照 mac App/LogFile.swift + Shell/LogWindow.swift，c9ad87b9）。
// - 一行四列、Tab 隔开：「2026-12-14 14:02:11.204<Tab>I<Tab>screenshot<Tab>screenshot.region 812x430」——本地时间、级别 I / W / E、
//   功能（写的时候按话的前缀查 LogAreas）、话。话里的换行、Tab 换成空格：一条永远只占一行。
// - 0.6.0 及以前的旧行「时刻 [INFO] 话」也读得回来（功能同样按前缀查）：装上新版那几天，日志窗口里旧文件照样能看。
// - 留 7 天（今天算一天）；全部加起来超过 50 MB 先删日期比今天还晚的（系统时钟调到过未来时写的）、再删最旧的，今天的不删；
//   一天写到 20 MB 就停（多半是哪里在循环里记日志）。崩溃记录 crash-*.log 另留 30 天，不算进 50 MB。别的文件一律不认、不删。
// 纯函数，配单测 LogLineTests；写文件的在 App/Log.cs。
using System.Buffers;
using System.Globalization;
using System.Text;

namespace KittyTools.Core;

/// <summary>写进文件的就是这个字母。</summary>
public enum LogLevel
{
    Info = 'I',
    Warn = 'W',
    Error = 'E',
}

public sealed record LogLine
{
    private const string StampFormat = "yyyy-MM-dd HH:mm:ss.fff";

    /// <summary>Swift 的 isNewline 那几个 + Tab（mac LogLine.init）。</summary>
    private static readonly SearchValues<char> Breaks = SearchValues.Create("\t\n\v\f\r\u0085\u2028\u2029");

    public LogLine(string stamp, LogLevel level, string area, string message)
    {
        Stamp = stamp;
        Level = level;
        Area = area;
        Message = OneLine(message);
    }

    /// <summary>此刻的一条：功能按话的前缀查（LogAreas.Of）。</summary>
    public LogLine(DateTime now, LogLevel level, string message)
        : this(StampOf(now), level, LogAreas.Of(message), message)
    {
    }

    /// <summary>「2026-12-14 14:02:11.204」，正好 23 个字符。</summary>
    public string Stamp { get; }

    public LogLevel Level { get; }

    public string Area { get; }

    public string Message { get; }

    /// <summary>日志窗口第一列：只要时分秒毫秒，日子在顶上选着。</summary>
    public string Clock => Stamp[11..];

    public string Text => $"{Stamp}\t{(char)Level}\t{Area}\t{Message}";

    /// <summary>不跟系统的历法走（泰国、日本的系统日历写出来的年份不是公历）。</summary>
    public static string StampOf(DateTime time) => time.ToString(StampFormat, CultureInfo.InvariantCulture);

    /// <summary>是四列的新格式；0.6.0 及以前的旧行、旧日志里换了行的后半截不是（诊断包只收新的）。</summary>
    public static bool IsCurrent(string line) => line.Length > StampFormat.Length && line[StampFormat.Length] == '\t';

    /// <summary>读回来；不是这个格式的行（手改过、写到一半、旧日志里换了行的后半截）是 null。</summary>
    public static LogLine? Parse(string line)
    {
        var parts = line.Split('\t', 4);
        if (parts.Length == 4)
        {
            return parts[0].Length == StampFormat.Length && parts[1] is "I" or "W" or "E"
                ? new LogLine(parts[0], (LogLevel)parts[1][0], parts[2], parts[3])
                : null;
        }

        return ParseOld(line);
    }

    /// <summary>0.6.0 及以前：「2026-12-14 14:02:11.204 [INFO] tray.added」。</summary>
    private static LogLine? ParseOld(string line)
    {
        var start = StampFormat.Length;
        var end = line.IndexOf("] ", StringComparison.Ordinal);
        if (end < start + 2 || line[start] != ' ' || line[start + 1] != '[')
        {
            return null;
        }

        LogLevel? level = line[(start + 2)..end] switch
        {
            "INFO" => LogLevel.Info,
            "WARN" => LogLevel.Warn,
            "ERROR" => LogLevel.Error,
            _ => null,
        };
        var message = line[(end + 2)..];
        return level is { } known ? new LogLine(line[..start], known, LogAreas.Of(message), message) : null;
    }

    private static string OneLine(string message)
    {
        if (message.AsSpan().IndexOfAny(Breaks) < 0)
        {
            return message;
        }

        var output = new StringBuilder(message.Length);
        foreach (var c in message.Replace("\r\n", "\n", StringComparison.Ordinal))
        {
            output.Append(Breaks.Contains(c) ? ' ' : c);
        }

        return output.ToString();
    }
}

public static class LogRetention
{
    public const int KeepDays = 7;

    public const long MaxTotalBytes = 50L << 20;

    /// <summary>ponytail: 一天 20 MB 之后整天不再记（mac 同）；真遇到正常用一天就写满的，改成按小时分文件。</summary>
    public const long MaxDayBytes = 20L << 20;

    public const int CrashKeepDays = 30;

    private const string Prefix = "kitty-";
    private const string CrashPrefix = "crash-";
    private const string Extension = ".log";

    public static string FileName(DateOnly day) => Prefix + day.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + Extension;

    /// <summary>「kitty-20261214.log」→ 那一天；别的文件（用户自己放的、以后的格式）是 null。</summary>
    public static DateOnly? DayOf(string name)
        => name.Length == Prefix.Length + 8 + Extension.Length ? DayIn(name, Prefix) : null;

    /// <summary>
    /// 该删的日志：比今天早 KeepDays 天及以上的；剩下的加起来还超过 maxTotalBytes，先删日期比今天晚的（从最晚的开始）、
    /// 再删最旧的，今天的不删。
    /// </summary>
    public static IReadOnlyList<string> Expired(IEnumerable<(string Name, long Bytes)> files, DateOnly today, long maxTotalBytes = MaxTotalBytes)
    {
        var known = files
            .Select(file => (file.Name, file.Bytes, Day: DayOf(file.Name)))
            .Where(file => file.Day is not null)
            .Select(file => (file.Name, file.Bytes, Day: file.Day!.Value))
            .OrderBy(file => file.Day)
            .ToList();
        var cutoff = today.AddDays(1 - KeepDays);
        var doomed = known.Where(file => file.Day < cutoff).Select(file => file.Name).ToList();
        var kept = known.Where(file => file.Day >= cutoff).ToList();
        var total = kept.Sum(file => file.Bytes);
        var order = kept.Where(file => file.Day > today).Reverse().Concat(kept.Where(file => file.Day < today));
        foreach (var file in order)
        {
            if (total <= maxTotalBytes)
            {
                break;
            }

            doomed.Add(file.Name);
            total -= file.Bytes;
        }

        return doomed;
    }

    /// <summary>该删的崩溃记录（crash-yyyyMMdd-HHmmss.log）：留 30 天；crash-seen 这类别的名字不动。</summary>
    public static IReadOnlyList<string> ExpiredCrashes(IEnumerable<string> names, DateOnly today)
        => names.Where(name => DayIn(name, CrashPrefix) is { } day && day < today.AddDays(1 - CrashKeepDays)).ToList();

    private static DateOnly? DayIn(string name, string prefix)
        => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) &&
           name.Length >= prefix.Length + 8 &&
           DateOnly.TryParseExact(name.AsSpan(prefix.Length, 8), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day
            : null;
}

/// <summary>
/// 一天写到上限就停（mac LogFile.append）：Admit 给回真正要写进文件的那一行（连换行）；到了上限的那一刻换成一句 log.full，之后是 null。
/// used：文件里已经有多少字节（重新打开 App 接着今天的写）。
/// </summary>
public sealed class LogQuota
{
    private readonly long _limit;
    private long _used;
    private bool _full;

    public LogQuota(long used, long limit = LogRetention.MaxDayBytes)
    {
        _limit = limit;
        _used = used;
        _full = used >= limit;
    }

    public string? Admit(LogLine line)
    {
        if (_full)
        {
            return null;
        }

        var text = line.Text + Environment.NewLine;
        if (_used + Encoding.UTF8.GetByteCount(text) > _limit)
        {
            _full = true;
            text = new LogLine(line.Stamp, LogLevel.Warn, LogAreas.App, $"log.full limitKB={_limit >> 10}, the rest of today is dropped").Text +
                Environment.NewLine;
        }

        _used += Encoding.UTF8.GetByteCount(text);
        return text;
    }
}

/// <summary>日志窗口：从文件里接着往后读、按功能 / 问题 / 搜索筛。</summary>
public static class LogView
{
    /// <summary>
    /// 一天最多看后面这么多行。
    /// ponytail: 超过就只看得到最后这些（mac 同）；真有人一天写满了，再改成按页往前读。
    /// </summary>
    public const int MaxLines = 20_000;

    /// <summary>第一次读很大的一天：只读后面这么多字节（一行按 200 字节估）。</summary>
    private const long FirstBytes = MaxLines * 200L;

    /// <summary>从上次读到的地方（第一次是 0）读到最后一个换行；写到一半的那行下一次再读。返回新读到的行（最多最后 MaxLines 行）和下一次从哪读。</summary>
    public static (IReadOnlyList<LogLine> Lines, long Offset) Read(Stream stream, long offset, long firstBytes = FirstBytes)
    {
        var length = stream.Length;
        if (offset == 0)
        {
            offset = Math.Max(0, length - firstBytes);
        }

        if (length <= offset)
        {
            return (Array.Empty<LogLine>(), length);
        }

        stream.Seek(offset, SeekOrigin.Begin);
        var bytes = new byte[length - offset];
        var read = stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
        var end = bytes.AsSpan(0, read).LastIndexOf((byte)'\n');
        if (end < 0)
        {
            return (Array.Empty<LogLine>(), offset);
        }

        var lines = Encoding.UTF8.GetString(bytes, 0, end).Split('\n')
            .Select(line => LogLine.Parse(line.TrimEnd('\r')))
            .OfType<LogLine>()
            .TakeLast(MaxLines)
            .ToList();
        return (lines, offset + end + 1);
    }

    /// <summary>area 是空的 = 全部功能；problemsOnly = 只看 W 和 E；搜索不分大小写，查话和功能（mac LogViewerModel.filter）。</summary>
    public static bool Matches(LogLine line, string area, bool problemsOnly, string query)
    {
        var words = query.Trim();
        return (area.Length == 0 || line.Area == area)
            && (!problemsOnly || line.Level != LogLevel.Info)
            && (words.Length == 0 || line.Message.Contains(words, StringComparison.OrdinalIgnoreCase)
                || line.Area.Contains(words, StringComparison.OrdinalIgnoreCase));
    }
}
