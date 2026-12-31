// 录制控制条、录音控制条的宽跟着内容走（PLAN-v66，mac RecordingHUD.refit / place）：右边线不动、往左长 / 缩，夹进工作区；窗口的框走 settle 那根弹簧，
// 半路又变了宽从眼下的位置、带着眼下的速度接着走，右边线按正要去的地方算、不按走到一半的算。内容贴着窗口右边排，每一拍 ✕ 和圆钮都在原地。
// 只管左右：上下是谁在动（拖、录音条从底边长出来）就跟着谁。没露面、系统关了动画效果时当场换。
// 逐帧设窗口的框，跟着屏幕刷新走（同 FrameSpring；这里是左右两条边一起走，所以自己拿着两根 SpringRun）。
using System.Diagnostics;
using KittyTools.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace KittyTools;

internal sealed class HudWidth(Window window, FrameworkElement content)
{
    /// <summary>里面一直按多宽摆着（DIP）：比最宽的那一态（录音条录着、麦克风名字全写出来）宽就行，窗口露出它右边的一截（WindowStage）。</summary>
    private const double StageDip = 720;

    /// <summary>露面之前调：窗口往左长的时候里面一个像素不动。</summary>
    public void Prepare() => WindowStage.Keep(window, StageDip * HudFrame.DisplayOf(window).Scale, right: true);

    private (SpringRun Left, SpringRun Right)? _run;
    private long _started;

    /// <summary>按内容此刻要的宽摆。growRightDip：右边线这一次往右挪多少（DIP，倒数 → 录制时往右长出 ■）。</summary>
    public void Fit(double growRightDip = 0)
    {
        var appWindow = window.AppWindow;
        var display = HudFrame.DisplayOf(window);
        var width = (int)Math.Ceiling(HudFrame.ContentWidth(content) * display.Scale);
        var shift = (int)Math.Round(growRightDip * display.Scale);
        // 正在走的按终点算
        var (left, right) = _run is { } going ? ((int)going.Left.To, (int)going.Right.To) : Edges();
        if (width <= 0 || (width == right - left && shift == 0))
        {
            return;
        }

        var to = HudPlacement.RightAnchoredX(right + shift, width, display.Work.Left, display.Work.Right);
        if (Motion.Reduced || !appWindow.IsVisible)
        {
            Stop();
            Place(to, to + width);
            return;
        }

        var settle = MotionCurves.Of(MotionCurve.Settle)!.Value;
        if (_run is { } run)
        {
            var seconds = Stopwatch.GetElapsedTime(_started).TotalSeconds;
            _run = (run.Left.Turn(settle, to, seconds), run.Right.Turn(settle, to + width, seconds));
        }
        else
        {
            _run = (new SpringRun(settle, left, to), new SpringRun(settle, right, to + width));
            CompositionTarget.Rendering += OnRendering;
        }

        _started = Stopwatch.GetTimestamp();
    }

    /// <summary>停在眼下（收起之前）。</summary>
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

        var seconds = Stopwatch.GetElapsedTime(_started).TotalSeconds;
        if (run.Left.IsDone(seconds))
        {
            Stop();
        }

        try
        {
            Place((int)Math.Round(run.Left.At(seconds).Value), (int)Math.Round(run.Right.At(seconds).Value));
        }
        catch
        {
            // 窗口已经关了
            Stop();
        }
    }

    /// <summary>客户区此刻的左右两条边（屏幕物理像素）。</summary>
    private (int Left, int Right) Edges()
    {
        var appWindow = window.AppWindow;
        var left = appWindow.Position.X + Math.Max(0, appWindow.Size.Width - appWindow.ClientSize.Width) / 2;
        return (left, left + appWindow.ClientSize.Width);
    }

    private void Place(int left, int right)
    {
        var appWindow = window.AppWindow;
        var frame = Math.Max(0, appWindow.Size.Width - appWindow.ClientSize.Width);
        appWindow.MoveAndResize(new RectInt32(left - frame / 2, appWindow.Position.Y, right - left + frame, appWindow.Size.Height));
    }
}
