// 窗口关掉以后真的放得掉（2026-12-25，KITTY_MEMORY_PROBE_WINDOWS 量出来的：开关 5 次就留着 5 扇，图、播放器都跟着留着）。
// Window 是原生对象：挂在它自己的 Closed / Activated 上、不摘的处理函数抓着窗口，或者窗口拿着计时器、计时器的 Tick 又抓着窗口
// （停了也一样），都成了 .NET 认不出的环，关掉的窗口再也回收不了。XAML 控件的事件、AppWindow 的事件没有这个毛病。
// 所以会关掉的窗口（不是藏起来留着下次用的那种），收尾、前台变化、自己的计时器都从这里走，关掉时一起摘掉。
// 用完就扔的一次性计时器不用走这里，但它的 Tick 里别抓着它自己：要停用 sender.Stop()，不写 timer.Stop()。
// （没到点的计时器没人拿着也照样会到：量过 40 个、中间一直强制回收，全到了。）
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace KittyTools;

internal static class WindowRelease
{
    /// <summary>窗口关掉时跑一次，然后自己摘掉。收尾之前先把里面设过的光标清掉（CursorHost.ClearAll，issue #127）。</summary>
    public static void OnClosed(Window window, Action release)
    {
        void Closed(object sender, WindowEventArgs args)
        {
            window.Closed -= Closed;
            CursorHost.ClearAll(window.Content);
            release();
        }

        window.Closed += Closed;
    }

    /// <summary>窗口拿到 / 丢了前台；关掉时摘掉。</summary>
    public static void OnActivated(Window window, Action<WindowActivationState> changed)
    {
        void Activated(object sender, WindowActivatedEventArgs args) => changed(args.WindowActivationState);

        window.Activated += Activated;
        OnClosed(window, () => window.Activated -= Activated);
    }

    /// <summary>窗口自己拿着的计时器（间隔、重复由调用方设）；关掉时停下、摘掉 tick。窗口关了以后别再建。</summary>
    public static DispatcherQueueTimer CreateTimer(Window window, Action tick)
    {
        void Tick(DispatcherQueueTimer sender, object args) => tick();

        var timer = window.DispatcherQueue.CreateTimer();
        timer.Tick += Tick;
        OnClosed(window, () =>
        {
            timer.Stop();
            timer.Tick -= Tick;
        });
        return timer;
    }
}
