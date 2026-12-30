// 跑一条脚本命令并把结果交出去（PLAN-v18 L1，mac LauncherModel.runScript）：超过 1 秒没跑完出「正在运行「…」」带「停止」；
// 跑完按 mode：岛上一行（默认）/ 粘贴到前台应用 / 复制（记进剪贴板历史）/ 不显示。出错写最后一行错误输出（没有就写退出码）、
// 超时、停了、起不来的原因。下载来的先看全文、全部输出（mode full）在启动器里原地显示（LauncherModel.Scripts，PLAN-v41 复查 MD:74）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32.Foundation;

namespace KittyTools;

internal static class ScriptHost
{
    /// <summary>
    /// 跑一条看过（或不用看）的脚本、按模式交结果。pasteTarget：呼出启动器之前的前台窗口（粘贴模式往那里粘）。
    /// 从网上下载的先看全文、全部输出那一页都在启动器里（LauncherModel.Scripts，PLAN-v41 复查 MD:74），不经过这里。
    /// </summary>
    public static void Run(ScriptCommand script, IReadOnlyList<string> arguments, HWND pasteTarget) => _ = RunAsync(script, arguments, pasteTarget);

    /// <summary>没跑成的那一句（停了、超时、起不来、输出太多、退出码不是 0 时最后一行错误输出）；跑成了是 null。</summary>
    public static string? Failure(ScriptRunner.Outcome outcome, ScriptCommand script) => outcome.End switch
    {
        ScriptRunner.End.Stopped => L10n.Id("script.stopped", "已停止"),
        ScriptRunner.End.TimedOut => T("超过 {0} 秒没跑完，停掉了", script.Limit),
        ScriptRunner.End.FailedToStart => outcome.Reason ?? L10n.Id("script.failedToStart", "起不来"),
        ScriptRunner.End.TooMuchOutput => T("输出太多，停掉了"),
        _ when outcome.ExitCode != 0 => ScriptText.LastLine(outcome.Error) ?? ScriptText.LastLine(outcome.Output) ?? T("退出码 {0}", outcome.ExitCode),
        _ => null,
    };

    private static async Task RunAsync(ScriptCommand script, IReadOnlyList<string> arguments, HWND pasteTarget)
    {
        using var stop = new CancellationTokenSource();
        var finished = false;
        var queue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        _ = Task.Delay(1000).ContinueWith(_ => queue?.TryEnqueue(() =>
        {
            if (!finished)
            {
                NoticeHost.Show(T("正在运行「{0}」", script.Title), string.Empty, NoticeTone.Normal, new NoticeAction(T("停止"), stop.Cancel));
            }
        }), TaskScheduler.Default);

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var outcome = await ScriptRunner.RunAsync(script, arguments, stop.Token);
        finished = true;
        Log.Info($"script.run end={outcome.End} code={outcome.ExitCode} ms={watch.ElapsedMilliseconds} mode={script.Mode}");
        if (Failure(outcome, script) is { } failure)
        {
            NoticeHost.Show(outcome.End == ScriptRunner.End.Stopped ? T("「{0}」停了", script.Title) : T("「{0}」没成", script.Title), failure,
                outcome.End == ScriptRunner.End.Stopped ? NoticeTone.Normal : NoticeTone.Error);
            return;
        }

        var payload = ScriptText.Payload(outcome.Output);
        switch (script.Mode)
        {
            case ScriptMode.Paste when payload.Length > 0:
                Paster.PasteText(pasteTarget, payload);
                break;
            case ScriptMode.Copy when payload.Length > 0:
                if (ClipboardWriter.WriteText(payload))
                {
                    ClipboardService.Instance?.MarkOwnWrite();
                    ClipboardService.Instance?.Store.RecordOwnText(payload);
                    NoticeHost.Show(T("已复制"), LauncherText.FirstLine(payload), NoticeTone.Success);
                }

                break;
            case ScriptMode.None:
                break;
            default:
                NoticeHost.Show(script.Title, ScriptText.LastLine(outcome.Output) ?? T("完成"), NoticeTone.Success);
                break;
        }
    }
}
