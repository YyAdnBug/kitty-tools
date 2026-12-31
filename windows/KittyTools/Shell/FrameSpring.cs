// 一根逐帧走的弹簧（PLAN-v62）：窗口的高这类合成器动不了、只能每帧自己设值的东西用它（启动器 / 剪贴板面板、主界面、翻译浮窗、快速记一条）。
// 跟着屏幕刷新走（CompositionTarget.Rendering），不用 16 ms 的定时器：高刷屏上定时器和刷新对不上，看着一顿一顿。
// 还在走的时候又换了目标：从眼下的位置、带着眼下的速度接着走（mac OverlayPanel.setContentHeight：弹簧中途换目标接着速度）。
using System.Diagnostics;
using KittyTools.Core;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed class FrameSpring(Action<double> apply)
{
    private SpringRun? _run;
    private long _started;
    private int _lead;

    public bool IsRunning => _run is not null;

    /// <summary>从 from（没在走的时候用；在走就从眼下的位置）走到 to。lead：先在原地等几帧再走（WindowStage.Hold 交回来的）；已经在走就不停下来等。</summary>
    public void Start(double from, double to, SpringSpec spec, int lead = 0)
    {
        if (_run is { } running)
        {
            _run = running.Turn(spec, to, Stopwatch.GetElapsedTime(_started).TotalSeconds);
        }
        else
        {
            _run = new SpringRun(spec, from, to);
            _lead = lead;
            CompositionTarget.Rendering += OnRendering;
        }

        _started = Stopwatch.GetTimestamp();
    }

    /// <summary>停在眼下（要到终点的调用方自己接着设）。</summary>
    public void Stop()
    {
        if (_run is not null)
        {
            _run = null;
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    private void OnRendering(object? sender, object e)
    {
        if (_run is not { } run)
        {
            return;
        }

        if (_lead > 0)
        {
            _lead--;
            _started = Stopwatch.GetTimestamp();
            return;
        }

        var seconds = Stopwatch.GetElapsedTime(_started).TotalSeconds;
        if (run.IsDone(seconds))
        {
            Stop();
        }

        apply(run.At(seconds).Value);
    }
}
