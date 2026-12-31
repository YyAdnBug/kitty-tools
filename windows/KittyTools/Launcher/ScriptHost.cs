// 跑一条脚本命令并把结果交出去（PLAN-v18 L1，mac LauncherModel.start / deliver）：超过 1 秒没跑完出「正在运行「…」」带「停止」；
// 跑完按 mode：岛上一行（默认）/ 粘贴到前台应用 / 复制（记进剪贴板历史）/ 不显示。出错写最后一行错误输出（没有就写退出码）、
// 超时、停了、起不来的原因，带「看输出」（叫出启动器看那一次的全部输出，只留最近一次的）。下载来的先看全文、全部输出（mode full）
// 在启动器里原地显示（LauncherModel.Scripts，PLAN-v41 复查 MD:74）。
// 同一条还在跑时不再起一份，说一声、给「停止」（PLAN-v69，mac runningScripts）；全部输出的、右键菜单跑的也记在这里；退出 App 时停掉还在跑的。
// 右键菜单又交来的文件不丢：排着，跑完接着跑一次（Leave）——资源管理器一样起一个进程，机器忙时一次选的会分成两批到。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32.Foundation;

namespace KittyTools;

internal static class ScriptHost
{
    /// <summary>正在跑的（按脚本的路径）。只在界面线程上动。</summary>
    private static readonly Dictionary<string, CancellationTokenSource> Running = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 开始跑一条（跑完要 End）；它自己还在跑给 null，已经说了一声、给了「停止」（原来那条「正在运行」会被换掉，这里再给一个）。
    /// </summary>
    public static CancellationTokenSource? Begin(ScriptCommand script)
    {
        if (Running.TryGetValue(script.Path, out var running))
        {
            NoticeHost.Show(T("「{0}」还在运行", script.Title), T("等它跑完，或者点「停止」"), NoticeTone.Normal, new NoticeAction(T("停止"), running.Cancel));
            return null;
        }

        return Running[script.Path] = new CancellationTokenSource();
    }

    public static bool IsRunning(string path) => Running.ContainsKey(path);

    /// <summary>跑完了（停了、没起来也算）：右键菜单排着的接着跑；这一次是用户停掉的，排着的也不要了。</summary>
    public static void End(ScriptCommand script)
    {
        var stopped = Running.Remove(script.Path, out var stop) && stop.IsCancellationRequested;
        var left = TakeLeft(script.Path);
        if (left.Count > 0 && !stopped)
        {
            Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()?.TryEnqueue(
                () => LauncherModel.Instance?.RunFromExplorer(script.Path, left, blank: false));
        }
    }

    /// <summary>右键菜单交来、那条脚本这会儿接不上（正在读、正在问、正在跑）的文件。只在界面线程上动。</summary>
    private static readonly Dictionary<string, List<string>> Left = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>排着；它正在跑时说一声（正在读、正在问的，不打断眼前那一句）。</summary>
    public static void Leave(string path, IReadOnlyList<string> files)
    {
        if (!Left.TryGetValue(path, out var left))
        {
            Left[path] = left = new List<string>();
        }

        left.AddRange(files.Except(left, StringComparer.OrdinalIgnoreCase).Take(ExplorerMenuRules.MaxItems - left.Count).ToList());
        if (Running.TryGetValue(path, out var running))
        {
            NoticeHost.Show(T("「{0}」还在运行", Path.GetFileNameWithoutExtension(path)), T("又交来的 {0} 项排在后面，跑完接着做", left.Count),
                NoticeTone.Normal, new NoticeAction(T("停止"), running.Cancel));
        }
    }

    /// <summary>排着的拿出来（拿走就没了）。</summary>
    public static List<string> TakeLeft(string path) => Left.Remove(path, out var left) ? left : new List<string>();

    /// <summary>退出 App：还在跑的连同它们起的子进程一起停（mac 退出时同）。</summary>
    public static void StopAll()
    {
        foreach (var stop in Running.Values.ToList())
        {
            stop.Cancel();
        }

        ScriptRunner.KillAll();
    }

    /// <summary>
    /// 跑一条看过（或不用看）的脚本、按模式交结果。pasteTarget：呼出启动器之前的前台窗口（粘贴模式往那里粘）。
    /// 从网上下载的先看全文、全部输出那一页都在启动器里（LauncherModel.Scripts，PLAN-v41 复查 MD:74），不经过这里。
    /// </summary>
    public static void Run(ScriptCommand script, IReadOnlyList<string> arguments, HWND pasteTarget) => _ = RunAsync(script, arguments, pasteTarget);

    /// <summary>没跑成的那一句（停了、超时、起不来、输出太多、退出码不是 0 时最后一行错误输出）；跑成了是 null。</summary>
    public static string? Failure(ScriptRunner.Outcome outcome, ScriptCommand script) => outcome.End switch
    {
        ScriptRunner.End.Stopped => L10n.Id("script.stopped", "已停止"),
        ScriptRunner.End.TimedOut => T("跑了 {0} 秒还没完；脚本里写 @kitty.timeout 能改", script.Limit),
        ScriptRunner.End.FailedToStart => outcome.Reason ?? L10n.Id("script.failedToStart", "起不来"),
        ScriptRunner.End.TooMuchOutput => T("输出太多，停掉了"),
        _ when outcome.ExitCode != 0 => ScriptText.LastLine(outcome.Error) ?? ScriptText.LastLine(outcome.Output) ?? T("退出码 {0}", outcome.ExitCode),
        _ => null,
    };

    /// <summary>「看输出」（mac Island.Action("看输出")）：什么都没输出的不给。</summary>
    public static NoticeAction[] ViewOutput(ScriptRunner.Outcome outcome, ScriptCommand script, IReadOnlyList<string> arguments)
    {
        var page = LauncherModel.OutputPage(outcome, script, arguments);
        if (page.Payload.Length == 0)
        {
            return Array.Empty<NoticeAction>();
        }

        LauncherModel.LastOutput = page;
        return new[] { new NoticeAction(T("看输出"), () => LauncherModel.ShowOutput(page), Opens: true) };
    }

    private static async Task RunAsync(ScriptCommand script, IReadOnlyList<string> arguments, HWND pasteTarget)
    {
        if (Begin(script) is not { } stop)
        {
            return;
        }

        var progress = T("正在运行「{0}」", script.Title);
        var finished = false;
        var queue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        _ = Task.Delay(1000).ContinueWith(_ => queue?.TryEnqueue(() =>
        {
            if (!finished)
            {
                NoticeHost.ShowWith(progress, string.Empty, NoticeTone.Normal, Glyphs.TerminalFilled, null, new NoticeAction(T("停止"), stop.Cancel));
            }
        }), TaskScheduler.Default);

        var watch = System.Diagnostics.Stopwatch.StartNew();
        ScriptRunner.Outcome outcome;
        try
        {
            outcome = await ScriptRunner.RunAsync(script, arguments, stop.Token);
        }
        finally
        {
            finished = true;
            End(script);
        }

        Log.Info($"script.run end={outcome.End} code={outcome.ExitCode} ms={watch.ElapsedMilliseconds} mode={script.Mode}");
        if (Failure(outcome, script) is { } failure)
        {
            var stopped = outcome.End == ScriptRunner.End.Stopped;
            NoticeHost.Show(stopped ? T("「{0}」停了", script.Title) : T("「{0}」没成", script.Title), failure,
                stopped ? NoticeTone.Normal : NoticeTone.Error, stopped ? Array.Empty<NoticeAction>() : ViewOutput(outcome, script, arguments));
            return;
        }

        var payload = ScriptText.Payload(outcome.Output);
        switch (script.Mode)
        {
            case ScriptMode.Paste or ScriptMode.Copy when payload.Length == 0:
                NoticeHost.Show(T("「{0}」没有输出", script.Title), string.Empty, NoticeTone.Warning);
                break;
            case ScriptMode.Paste:
                NoticeHost.HideIfShowing(progress);
                Paster.PasteText(pasteTarget, payload);
                break;
            case ScriptMode.Copy:
                if (ClipboardWriter.WriteText(payload))
                {
                    ClipboardService.Instance?.MarkOwnWrite();
                    ClipboardService.Instance?.Store.RecordOwnText(payload);
                    NoticeHost.Show(T("已复制「{0}」的输出", script.Title), LauncherText.FirstLine(payload), NoticeTone.Success);
                }
                else
                {
                    NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
                }

                break;
            case ScriptMode.None:
                NoticeHost.HideIfShowing(progress);
                break;
            default:
                // 输出的最后一行是标题，脚本的名字在下面（mac deliver .island）；没有输出只说跑了
                if (ScriptText.LastLine(outcome.Output) is { } line)
                {
                    NoticeHost.Show(line, script.Title, NoticeTone.Success);
                }
                else
                {
                    NoticeHost.ShowWith(T("已运行「{0}」", script.Title), string.Empty, NoticeTone.Success, Glyphs.TerminalFilled, null);
                }

                break;
        }
    }
}
