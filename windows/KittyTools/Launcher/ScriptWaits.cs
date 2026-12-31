// 不经过启动器就跑脚本的（快捷键、鼠标键、主界面格子、右键菜单）：App 刚重新打开、脚本还没读过，或者那块盘刚接上时，先读一遍、读完接着跑一次
// （PLAN-v69，照 mac LauncherModel+CommandHotKeys.swift 的 afterReading，cabaef73）。超过 1 秒提示「正在读取脚本…」；最多等 5 秒，
// 到点还没读完就说清楚、这次不跑了——过了很久才突然跑起来更吓人；读完了还是没有，说它不在了。等着时再按同一条不算
// （右键菜单交来的文件另外排着，不丢：LauncherModel.RunFromExplorer）。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static class ScriptWaits
{
    /// <summary>最多等这么久（.NET 的计时器不算睡着的时间：等的时候合了盖，醒来不会马上当成没反应）。</summary>
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    private static readonly HashSet<string> Waiting = new(StringComparer.Ordinal);

    /// <summary>key：同一条等着时再来不算；isReady：要的读到了没有；run：读到了接着做的。在界面线程上调。</summary>
    public static async Task AfterReading(string key, string title, Func<bool> isReady, Action run)
    {
        if (!Waiting.Add(key))
        {
            return;
        }

        var progress = T("正在读取脚本…");
        var complete = false;
        try
        {
            var read = ScriptLibrary.RefreshAsync(Limit, isReady);
            if (await Task.WhenAny(read, Task.Delay(1000)) != read)
            {
                NoticeHost.ShowWith(progress, string.Empty, NoticeTone.Normal, Glyphs.TerminalFilled, null);
            }

            complete = await read;
        }
        catch (Exception ex)
        {
            Log.Warn($"script.wait-failed {ex.GetType().Name}");
        }
        finally
        {
            Waiting.Remove(key);
        }

        NoticeHost.HideIfShowing(progress);
        if (isReady())
        {
            run();
            return;
        }

        Log.Info($"script.wait-missed complete={complete}");
        SystemSound.Beep();
        if (complete)
        {
            NoticeHost.Show(T("「{0}」不在了", title), T("脚本被删掉、改了名，或者那块盘没接上"), NoticeTone.Warning);
        }
        else
        {
            NoticeHost.Show(T("脚本文件夹没有反应"), T("可能在断开的网络盘上，「{0}」这次没有运行", title), NoticeTone.Error);
        }
    }
}
