// 崩溃记录（PLAN-v6 第 7 批）：三个入口（Application / AppDomain / TaskScheduler）都写 logs\crash-<时间>.log；
// 只写版本、系统版本、异常类型 / 堆栈，不写剪贴板、原文、URL、请求头、密钥。
// 下次启动发现有新的崩溃记录，问一次「上次意外退出了」+「反馈」（PLAN-v29 G6，mac 0.10.5 e772f475 产品体检 P2；后台任务没人接的异常
// 进程没退，记录照写、不问，CrashLogText.EndedProcess）：点了先把诊断包导到桌面、在资源管理器里选中（PLAN-v58，mac 4329292c 日志方案 D2：
// 里面有这次闪退的摘要和之前的日志；附不附用户定），再打开新建问题的页面，预填环境信息、异常和调用栈前 10 帧（Core CrashLogText 读回来、
// FeedbackLink.IssueUrl 拼）。不自动上传。message 写在最后、不进反馈页和诊断包（可能带路径、用户的字）。
// mac 5e563b04 U5：提示正露着带按钮的（自家的、外来的都算，NoticeHost.HoldsAny）时等它走了再出，每秒看一次、最多等 30 秒；
// 上一次更新清单是 GitCode 先回来的（UpdateService.FromGitCode，多半打不开 GitHub）按钮换成「拷贝崩溃信息」：同样先导出诊断包，
// 再把同一段标题和正文（帧不砍，FeedbackInfo.CrashText）写进剪贴板、记进剪贴板历史。
using System.Globalization;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static class CrashLog
{
    private static readonly object Gate = new();
    private static DateTime _lastSeen;

    /// <summary>启动后晚一点再问（拿着它：局部的计时器没到点就可能被回收）。</summary>
    private static DispatcherQueueTimer? _offerTimer;

    /// <summary>message：异常自己的说明不顶用时换成它（XAML 抛上来的）；只进崩溃记录，不进日志、反馈页和诊断包。</summary>
    public static void Record(string stage, Exception? exception, string? message = null)
    {
        try
        {
            Directory.CreateDirectory(Paths.LogsDirectory);
            var path = Path.Combine(
                Paths.LogsDirectory, "crash-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".log");
            // 后台任务没人接的异常包在 AggregateException 里、它自己没有调用栈：记里面那一个（PLAN-v29 G6，反馈页要看得到前几帧）
            var shown = exception is AggregateException aggregate && aggregate.Flatten().InnerExceptions.FirstOrDefault() is { } inner
                ? inner
                : exception;
            // 读回来的格式见 Core CrashLogText：exception、version 各一行，stack: 后面是调用栈，message: 放最后
            var text = $"""
                time: {DateTime.Now:O}
                stage: {stage}
                version: {FeedbackInfo.App.Name}
                os: {Environment.OSVersion.VersionString}
                exception: {shown?.GetType().FullName ?? "(null)"}
                stack:
                {shown?.StackTrace}
                message: {message ?? shown?.Message}
                """;
            lock (Gate)
            {
                File.WriteAllText(path, text, System.Text.Encoding.UTF8);
            }

            Log.Error($"crash.recorded {stage} {shown?.GetType().Name}");
        }
        catch
        {
            // 崩溃日志写不出来不能影响退出。
        }
    }

    /// <summary>启动时检查：比上次看到的新崩溃就问一次（标记存在 logs\crash-seen 里）。只在 UI 线程调。</summary>
    public static void CheckOnStartup()
    {
        try
        {
            Directory.CreateDirectory(Paths.LogsDirectory);
            var seenPath = Path.Combine(Paths.LogsDirectory, "crash-seen");
            _lastSeen = CrashLogText.SeenUtc(File.Exists(seenPath) ? File.ReadAllText(seenPath) : null);
            // 比上次问过的新、而且真让进程退了的那份（后台任务没人接的异常不算，CrashLogText.EndedProcess）
            var (latest, latestText) = Directory.EnumerateFiles(Paths.LogsDirectory, "crash-*.log")
                .Select(path => new FileInfo(path))
                .Where(info => info.LastWriteTimeUtc > _lastSeen)
                .OrderByDescending(info => info.LastWriteTimeUtc)
                .Select(info => (Info: info, Text: File.ReadAllText(info.FullName)))
                .FirstOrDefault(found => CrashLogText.EndedProcess(found.Text));
            if (latest is null)
            {
                return;
            }

            File.WriteAllText(seenPath, DateTime.Now.ToString("O"), System.Text.Encoding.UTF8);
            var crash = CrashLogText.Parse(latestText);
            // 晚 8 秒再问（同 mac）：错开启动时「已更新到」那条，也不挡启动
            var queue = DispatcherQueue.GetForCurrentThread();
            if (queue is null)
            {
                Offer(crash);
                return;
            }

            _offerTimer = queue.CreateTimer();
            _offerTimer.Interval = TimeSpan.FromSeconds(8);
            _offerTimer.IsRepeating = false;
            var waited = 0;
            _offerTimer.Tick += (timer, _) =>
            {
                // 手上正有带按钮的、进行中的、挂着的提示（同步问的、「撤销」、别的程序推来的带按钮的……）：每秒再看一次，最多等 30 秒，
                // 不顶掉它（PLAN-v45 R247，mac 5e563b04 U5 只要带按钮就等；HoldsOutside 不算外来的，复查 A10）
                if (NoticeHost.HoldsAny && waited++ < 30)
                {
                    timer.Interval = TimeSpan.FromSeconds(1);
                    timer.Start();
                    return;
                }

                _offerTimer = null;
                Offer(crash);
            };
            _offerTimer.Start();
        }
        catch (Exception ex)
        {
            Log.Warn($"crash.check-failed {ex.GetType().Name}");
        }
    }

    /// <summary>
    /// 「上次意外退出了」+「反馈」：先导出诊断包（资源管理器里选中），再打开预填好的新建问题页面（浏览器在最前）。
    /// 更新走 GitCode 的换成「拷贝崩溃信息」（mac 5e563b04 U5）：同样先导出，再拷进剪贴板，说一声。
    /// </summary>
    private static void Offer(FeedbackLink.Crash? crash)
    {
        var action = UpdateService.FromGitCode
            ? new NoticeAction(T("拷贝崩溃信息"), () => _ = Diagnostics.ExportAsync(exported =>
            {
                var text = FeedbackInfo.CrashText(exported, crash);
                if (!ClipboardWriter.WriteText(text))
                {
                    NoticeHost.Show(T("没能拷贝"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
                    return;
                }

                // 本 App 给出的新文字：同时记进剪贴板历史（mac Paster.write(record: true)）
                ClipboardService.Instance?.MarkOwnWrite();
                ClipboardService.Instance?.Store.RecordOwnText(text);
                NoticeHost.Show(T("已拷贝崩溃信息"), exported ? T("诊断包在资源管理器里选中了") : string.Empty, NoticeTone.Success);
                Log.Info($"crash.copied frames={crash?.Frames.Count ?? 0}");
            }))
            : new NoticeAction(T("反馈"), () => _ = Diagnostics.ExportAsync(exported =>
            {
                LauncherOpeners.Start(FeedbackInfo.IssueUrl(exported, crash));
                Log.Info($"crash.feedback frames={crash?.Frames.Count ?? 0}");
            }), Opens: true);
        NoticeHost.Show(T("上次意外退出了"), string.Empty, NoticeTone.Warning, action);
    }
}
