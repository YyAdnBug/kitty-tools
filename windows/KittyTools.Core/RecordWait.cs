// 等录制线程开起来、写完文件的那几下（PLAN-v66，mac 对标排查 recording-A5「钟用睡着不走的」）：按醒着的时间算。
// 停止、转存的那几秒里电脑睡了，醒来原来会当场算超时——界面线程上等的时候 COM 按开机多久算还剩几毫秒，睡着的时间也算进去——
// 明明还在写就报「没能存进」。切成一小段一小段地等：睡过去的只吃掉那一小段。
namespace KittyTools.Core;

public static class RecordWait
{
    private const int SliceMs = 200;

    /// <summary>最多等 seconds 秒（醒着的），wait 是「等这么多毫秒，等到了交回 true」。</summary>
    public static bool Awake(int seconds, Func<int, bool> wait)
    {
        for (var left = seconds * 1000; left > 0; left -= SliceMs)
        {
            if (wait(SliceMs))
            {
                return true;
            }
        }

        return false;
    }
}
