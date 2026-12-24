// 资源管理器右键的活排一条队（PLAN-v33，同 mac FileMoves.enqueue：移动复制、压缩解压一个一个做，后来的等着）：
// 超过 1 秒还没做完才在底部提示上挂「正在…」带进度条和「停止」（停当前这一个）；做完那一句由活自己给（返回一个 Action，在这里、进度不会再盖掉它之后才说）。
// 只在 UI 线程调；活里的重活自己放进 Task.Run，进度经 IProgress 回到 UI 线程。
using KittyTools.Infrastructure;

namespace KittyTools;

internal static class ExplorerQueue
{
    private static readonly SemaphoreSlim Line = new(1, 1);

    /// <summary>排上、做；title 是进度条那一行的标题（「正在压缩」）。work 返回做完要说的那一句（null = 不说）。</summary>
    public static async Task RunAsync(string title, Func<IProgress<(double Fraction, string Detail)>, CancellationToken, Task<Action?>> work)
    {
        await Line.WaitAsync();
        using var stop = new CancellationTokenSource();
        var started = Environment.TickCount64;
        var done = false;
        var shown = false;
        var cancel = new NoticeAction(T("停止"), stop.Cancel);
        var progress = new Progress<(double Fraction, string Detail)>(value =>
        {
            if (done || stop.IsCancellationRequested || Environment.TickCount64 - started < 1000)
            {
                return;
            }

            if (shown)
            {
                NoticeHost.UpdateProgress(title, value.Detail, value.Fraction);
                return;
            }

            shown = true;
            NoticeHost.ShowProgress(title, value.Detail, value.Fraction, cancel);
        });
        Action? report;
        try
        {
            report = await work(progress, stop.Token);
        }
        catch (Exception ex)
        {
            Log.Error("explorer.job-failed", ex);
            report = () => NoticeHost.Show(T("没做成"), ex.GetType().Name, NoticeTone.Error);
        }
        finally
        {
            done = true;
            Line.Release();
        }

        report?.Invoke();
    }

    /// <summary>进度那一行的小字：「42% · 1.2 GB / 2.9 GB」（同 mac ByteMeter）。</summary>
    public static string Detail(long done, long total)
    {
        var fraction = total > 0 ? Math.Clamp(done / (double)total, 0, 0.99) : 0;
        return total > 0
            ? $"{(int)(fraction * 100)}% · {Core.LauncherText.Memory(done)} / {Core.LauncherText.Memory(total)}"
            : T("准备中");
    }
}
