// 读回闪退记录（PLAN-v29 G6，照 mac App/CrashReport.swift 的 parse，0.10.5 e772f475 产品体检 P2）：Windows 读的是自己写的 logs\crash-*.log
// （App/CrashLog.cs：time / stage / version / os / exception 几行，然后 stack: 和 .NET 的调用栈，message: 在最后）。
// 读出异常类型、闪退的那一版、调用栈前 10 帧（一帧一行「序号  方法」，去掉「 in <路径>:line N」，140 字截断）——给闪退后的「反馈」预填
// （FeedbackLink.IssueUrl）。不读 message（可能带路径、用户的字）；stack: 之后不像一帧的行不收。纯函数，配单测。
using System.Text.RegularExpressions;

namespace KittyTools.Core;

public static partial class CrashLogText
{
    /// <summary>最多取几帧（反馈页的网址还会按长度再砍，FeedbackLink.IssueUrl）。</summary>
    public const int MaxFrames = 10;

    /// <summary>一帧最多多少字（泛型、异步状态机的方法名能有几百个字）。</summary>
    public const int MaxFrameLength = 140;

    /// <summary>一份闪退记录 → 预填的那几样；没有 exception 那一行（不是闪退记录、写到一半）的 null。</summary>
    public static FeedbackLink.Crash? Parse(string text)
    {
        string? exception = null;
        string? version = null;
        var frames = new List<string>();
        var inStack = false;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (inStack)
            {
                // message: 起是异常的说明（新写法放在调用栈后面），不读
                if (line.StartsWith("message:", StringComparison.Ordinal))
                {
                    break;
                }

                if (frames.Count < MaxFrames && Frame(line) is { } frame)
                {
                    frames.Add(Numbered(frames.Count, frame));
                }

                continue;
            }

            // 只认头一次出现的（旧写法 message 在调用栈前面，说明里的字不能顶掉它们）
            if (exception is null && line.StartsWith("exception:", StringComparison.Ordinal))
            {
                exception = line["exception:".Length..].Trim();
            }
            else if (version is null && line.StartsWith("version:", StringComparison.Ordinal))
            {
                version = line["version:".Length..].Trim();
            }
            else if (line == "stack:" && exception is not null)
            {
                inStack = true;
            }
        }

        if (string.IsNullOrEmpty(exception) || exception == "(null)")
        {
            return null;
        }

        return new FeedbackLink.Crash(exception, ShortVersion(version), frames);
    }

    /// <summary>
    /// 调用栈的一行 →「方法」：「   at A.B.C(String s) in C:\src\x.cs:line 42」→「A.B.C(String s)」，AOT 的「at A.B.C() + 0x1c」照留；
    /// 不是一帧（「--- End of stack trace from previous location ---」、空行）的 null。
    /// </summary>
    public static string? Frame(string line)
    {
        var text = line.Trim();
        if (!text.StartsWith("at ", StringComparison.Ordinal))
        {
            return null;
        }

        text = SourceLocation().Replace(text[3..], string.Empty).Trim();
        return text.Length == 0 ? null : text;
    }

    /// <summary>「序号  方法」，超过 MaxFrameLength 截断、末尾「…」。</summary>
    private static string Numbered(int index, string frame)
    {
        var line = $"{index}  {frame}";
        return line.Length > MaxFrameLength ? line[..(MaxFrameLength - 1)] + "…" : line;
    }

    /// <summary>
    /// 这份记录是不是真的让进程退了：后台任务没人接的异常（stage: task，TaskScheduler.UnobservedTaskException）进程照常跑着，
    /// 下次启动不该说「上次意外退出了」（0.6.0 真机：剪贴板卡片抛了 37 次、App 一直开着）；记录照留，排查时看得到。
    /// </summary>
    public static bool EndedProcess(string text)
        => !text.Split('\n').Any(line => line.TrimEnd('\r') == "stage: task");

    /// <summary>
    /// logs\crash-seen 里记的时刻（ISO 8601，带时区）→ UTC，好和文件的 LastWriteTimeUtc 比；读不出来是 MinValue（记录都算新的）。
    /// DateTime 比大小只比刻度、不看 Kind：以前拿本地时间和 UTC 比，东八、东九区上次问过之后 8、9 个小时里的新闪退不问，西边的反过来一份记录问好几次。
    /// </summary>
    public static DateTime SeenUtc(string? text)
        => text is not null && DateTime.TryParse(text.Trim(), System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed
            : DateTime.MinValue;

    /// <summary>旧记录写的是四段的程序集版本（0.5.0.0）：按三段写。</summary>
    private static string ShortVersion(string? version)
        => string.IsNullOrEmpty(version) ? "?"
            : Version.TryParse(version, out var parsed) && parsed.Build >= 0 ? parsed.ToString(3) : version;

    [GeneratedRegex(@" in .+:line \d+$")]
    private static partial Regex SourceLocation();
}
