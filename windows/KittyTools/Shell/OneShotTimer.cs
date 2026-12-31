// 过一会儿做一次（动画走完再拆、兜底、停一拍再说）：一次性的计时器都从这里走。
// DispatcherQueueTimer 没有人拿着就活不过下一次垃圾回收，到点什么都不发生——2026-12-31 量的：40 个、中间强制回收，一个都没触发
//（自己拿着自己的除外，但那是 .NET 认不出的环，窗口跟着放不掉，见 WindowRelease）。这里替它拿到触发为止。
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static class OneShotTimer
{
    private static readonly HashSet<DispatcherQueueTimer> Waiting = [];

    /// <summary>delay 之后在 queue 那条线程上做一次 action（取消不了；要能取消的自己拿着计时器）。</summary>
    public static void Run(DispatcherQueue queue, TimeSpan delay, Action action)
    {
        var timer = queue.CreateTimer();
        timer.Interval = delay;
        timer.IsRepeating = false;
        timer.Tick += (sender, _) =>
        {
            sender.Stop();
            lock (Waiting)
            {
                Waiting.Remove(sender);
            }

            action();
        };
        lock (Waiting)
        {
            Waiting.Add(timer);
        }

        timer.Start();
    }

    /// <summary>自检：还等着触发的有几个。</summary>
    internal static int Pending
    {
        get
        {
            lock (Waiting)
            {
                return Waiting.Count;
            }
        }
    }
}
