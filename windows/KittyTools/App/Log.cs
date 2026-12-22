// 日志：%LOCALAPPDATA%\KittyTools\logs\kitty-YYYYMMDD.log（PLAN-v58，照 mac App/Log.swift + LogFile.swift，2026-12-14 日志方案）。
// 一行四列：时刻、级别 I / W / E、功能、话（Core LogLine）；功能按话的前缀查 Core LogAreas，新起前缀在那里登记。留 7 天、加起来 50 MB、
// 一天 20 MB，崩溃记录 crash-*.log 留 30 天（Core LogRetention）。设置 › 关于「查看日志」（LogWindow）、「导出诊断包…」（Diagnostics）读的就是这里。
// 平时就全记：每个用户动作、每个后台活一行，出错都记；高频的（鼠标移动、每次轮询、滚动每一帧、拖动中的每一步）只记开始、结束和汇总。
// 红线：只记事件和数字——不记剪贴板内容、原文译文、搜索词、便签正文、文件名和路径、窗口标题、网址、请求头、密钥；别的程序记 exe 名；
// 异常只记类型和 HRESULT（Error(话, ex)），不记原话。单测 LogContentTests 扫源码守着：花括号里带 text / url / path / name 这类字眼的，
// 要在旁边写一行「日志可记 <名字>：<为什么不是内容>」。
using System.Text;
using KittyTools.Core;

namespace KittyTools.Infrastructure;

internal static class Log
{
    private static readonly object Gate = new();

    /// <summary>
    /// 常驻的那个文件（REVIEW R50：以前每行都 File.AppendAllText，在调用方的线程上开、写、关一次，装了杀毒软件的机器上每次几毫秒）。
    /// AutoFlush：每行都交给系统，闪退也不丢；文件共享读写删，开着时照样能看、能清。
    /// ponytail: 还是在调用方的线程上写（一行几微秒）；量出来还卡再换成后台队列。
    /// </summary>
    private static StreamWriter? _writer;

    /// <summary>_writer 是哪一天的文件：写之前看一眼，跨天就换新文件、顺手清过期的（常驻托盘几周不重启也会换）。</summary>
    private static DateOnly _day;

    private static LogQuota? _quota;

    private static bool _enabled;

    /// <summary>
    /// 开始写，第一行是哪一版、哪种包、什么架构、什么系统：在读设置之前写，启动半路就崩了也知道是哪一版。
    /// 开着哪些功能、几块屏这些要等外壳起好（ShellLog.Start）。
    /// </summary>
    public static void Initialize()
    {
        lock (Gate)
        {
            _enabled = true;
        }

        Info($"app.start {FeedbackInfo.Running()}");
    }

    /// <summary>别的程序写进日志的名字：exe 名（chrome.exe），完整路径里可能有用户名。</summary>
    public static string Exe(string? path) => string.IsNullOrEmpty(path) ? "-" : Path.GetFileName(path);

    public static void Info(string message) => Write(LogLevel.Info, message);

    /// <summary>卸载前不再写日志、关掉文件，免得数据目录被挪走时日志还开着（REVIEW R25）。</summary>
    public static void Shutdown()
    {
        lock (Gate)
        {
            _enabled = false;
            Close();
        }
    }

    public static void Warn(string message) => Write(LogLevel.Warn, message);

    public static void Error(string message) => Write(LogLevel.Error, message);

    public static void Error(string message, Exception ex)
        => Write(LogLevel.Error, $"{message} {ex.GetType().Name} 0x{ex.HResult:X8}");

    private static void Write(LogLevel level, string message)
    {
        try
        {
            var now = DateTime.Now;
            var line = new LogLine(now, level, message);
            var day = DateOnly.FromDateTime(now);
            lock (Gate)
            {
                if (!_enabled)
                {
                    return;
                }

                if (_writer is null || day != _day)
                {
                    Open(day);
                }

                if (_quota!.Admit(line) is { } text)
                {
                    _writer!.Write(text);
                }
            }
        }
        catch
        {
            // 写不进去（磁盘满、目录被删）不影响功能：下一条重新打开再试
            lock (Gate)
            {
                Close();
            }
        }
    }

    /// <summary>换到 day 那一天的文件（在 Gate 里调）。</summary>
    private static void Open(DateOnly day)
    {
        Close();
        Directory.CreateDirectory(Paths.LogsDirectory);
        var path = Path.Combine(Paths.LogsDirectory, LogRetention.FileName(day));
        var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        _quota = new LogQuota(stream.Length);
        _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
        _day = day;
        Cleanup(day);
    }

    private static void Close()
    {
        try
        {
            _writer?.Dispose();
        }
        catch
        {
            // 收尾那一下写不进去：文件照样放手
        }

        _writer = null;
    }

    /// <summary>清掉过期的日志和崩溃记录；清不掉就算了，不挡这一行往下写。</summary>
    private static void Cleanup(DateOnly today)
    {
        try
        {
            var files = new DirectoryInfo(Paths.LogsDirectory).GetFiles("*.log");
            foreach (var name in LogRetention.Expired(files.Select(file => (file.Name, file.Length)), today)
                         .Concat(LogRetention.ExpiredCrashes(files.Select(file => file.Name), today)))
            {
                try
                {
                    File.Delete(Path.Combine(Paths.LogsDirectory, name));
                }
                catch
                {
                    // 某个旧文件删不掉就算了
                }
            }
        }
        catch
        {
            // 列不出来：下次换日再清
        }
    }
}
