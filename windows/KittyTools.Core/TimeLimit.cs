// 可能不返回的系统调用（抓屏）放到另一根线程上跑，到点就不等了（mac ScreenCapture.within）。
namespace KittyTools.Core;

public static class TimeLimit
{
    /// <summary>
    /// 跑 work，等到 deadline（Environment.TickCount64）还没回来就抛 TimeoutException；work 抛的错原样抛出来。
    /// 叫不停它：那根线程留着，晚到的结果丢掉。
    /// </summary>
    public static T Within<T>(long deadline, Func<T> work)
    {
        var running = Task.Factory.StartNew(work, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        return Task.WaitAny(new Task[] { running }, (int)Math.Max(0, deadline - Environment.TickCount64)) < 0
            ? throw new TimeoutException()
            : running.GetAwaiter().GetResult();
    }
}
