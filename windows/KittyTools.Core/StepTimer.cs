// 一轮活里各步用了多少毫秒：只记最慢的那一步和总共多久（读剪贴板慢了记一行日志用，PLAN-v76 panels R519，mac ClipboardWatcher 的 ReadTimer）。
using System.Diagnostics;

namespace KittyTools.Core;

public sealed class StepTimer
{
    private readonly Func<long> _now;
    private readonly long _start;
    private long _last;

    /// <param name="milliseconds">现在几毫秒（单测给假的）；不给用系统的高精度计时。</param>
    public StepTimer(Func<long>? milliseconds = null)
    {
        _now = milliseconds ?? (() => (long)Stopwatch.GetElapsedTime(0).TotalMilliseconds);
        _start = _last = _now();
    }

    /// <summary>最慢的那一步。</summary>
    public (string Name, long Ms) Slowest { get; private set; } = ("-", 0);

    public long Total => _now() - _start;

    /// <summary>上一次到现在的这一段算这一步的；同一步记几次各算各的。</summary>
    public void Mark(string step)
    {
        var now = _now();
        if (now - _last > Slowest.Ms)
        {
            Slowest = (step, now - _last);
        }

        _last = now;
    }
}
