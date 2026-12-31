// 截图里浮着的一条栏、一个菜单底下的影子（PLAN-v63）：栏的底是半透明的，影子只能画在画布上，这里让它跟着栏一起长出来、淡入淡出
// （mac 的影子就在栏的图层上，PopView.setShown 一起动）。曲线、起点和 Motion.Grow / Motion.FadeOnCollapse 用同一份数。
using System.Diagnostics;
using System.Numerics;
using KittyTools.Core;
using Microsoft.Graphics.Canvas;

namespace KittyTools;

/// <param name="from">从几倍长到原大。</param>
/// <param name="away">另从那条边外面多远滑回来。</param>
/// <param name="leaves">收起时淡出多久；0 = 当场没（菜单）。</param>
internal sealed class BarShade(double from, double away, SpringSpec spring, double leaves)
{
    private long _grewAt;
    private long _leftAt;
    private double _x;
    private double _y;

    /// <summary>栏正从旧位置、旧的宽滑到新的（换工具时的样式托盘）；没滑过是 null。</summary>
    private (SpringRun X, SpringRun Y, SpringRun Width, long At)? _slide;

    /// <summary>影子画在哪（一条栏可以有几段）；收起以后停在最后那个地方淡掉。</summary>
    public List<RectD> Rects { get; } = new();

    /// <summary>栏开始长出来了（和 GrowFrom 同一刻、同一个锚点）：x 是锚在整条栏宽的几成，below = 挂在靠着的东西下面、从顶边长。</summary>
    public void Grow(double x, bool below, int delayMs = 0)
        => (_x, _y, _grewAt, _leftAt, _slide) = (x, below ? 0 : 1, Stopwatch.GetTimestamp() + delayMs * Stopwatch.Frequency / 1000, 0, null);

    /// <summary>
    /// 只有一段的栏从 from 换到 to（mac StyleTray.move）：影子跟着滑，和 Motion.SlideFrom / WidthFrom 同一刻、同一条 settle。交回栏自己要从离
    /// to 多远、多快滑过来：上一段还没滑完又换，从眼下的位置带着速度接着走，不先跳到上一次的终点。
    /// </summary>
    public (double X, double Y, Vector3 Speed) Slide(RectD from, RectD to)
    {
        if (Motion.Reduced)
        {
            _slide = null;
            return default;
        }

        var settle = MotionCurves.Of(MotionCurve.Settle)!.Value;
        var (x, y) = (new SpringRun(settle, from.X, to.X), new SpringRun(settle, from.Y, to.Y));
        if (_slide is { } last && last.X.To == from.X && last.Y.To == from.Y)
        {
            var seconds = Stopwatch.GetElapsedTime(last.At).TotalSeconds;
            (x, y) = (last.X.Turn(settle, to.X, seconds), last.Y.Turn(settle, to.Y, seconds));
        }

        _slide = (x, y, new SpringRun(settle, from.Width, to.Width), Stopwatch.GetTimestamp());
        return (x.From - to.X, y.From - to.Y, new Vector3((float)x.Velocity, (float)y.Velocity, 0));
    }

    /// <summary>画这一帧；交回还要接着画多少秒（0 = 停稳了）。</summary>
    public double Draw(CanvasDrawingSession ds, bool shown, double radius)
    {
        if (Rects.Count == 0)
        {
            return 0;
        }

        if (!shown)
        {
            if (_leftAt == 0)
            {
                // 早算一帧：画布上的影子比栏晚一帧上屏，不早算的话最后一帧栏没了、影子还在
                _leftAt = Stopwatch.GetTimestamp() - Stopwatch.Frequency / 60;
            }

            var gone = leaves <= 0 ? 1 : Stopwatch.GetElapsedTime(_leftAt).TotalSeconds / leaves;
            if (gone >= 1)
            {
                Rects.Clear();
                return 0;
            }

            Paint(ds, radius, 1, 0, 1 - ScrollPreview.CubicBezier(0.42, 0, 1, 1, gone));
            return leaves * (1 - gone);
        }

        _leftAt = 0;
        var sliding = 0.0;
        if (_slide is { } slide)
        {
            var gone = Stopwatch.GetElapsedTime(slide.At).TotalSeconds;
            sliding = Math.Max(0, slide.X.Spec.SettleSeconds - gone);
            double Short(SpringRun run) => run.At(gone).Value - run.To;
            Rects[0] = Rects[0] with
            {
                X = Rects[0].X + Short(slide.X), Y = Rects[0].Y + Short(slide.Y), Width = Rects[0].Width + Short(slide.Width),
            };
        }

        var since = (Stopwatch.GetTimestamp() - _grewAt) / (double)Stopwatch.Frequency;
        // 减弱动画时栏淡入 0.2 秒，菜单（收起时当场没的那种）当场出来
        var settle = !Motion.Reduced ? spring.SettleSeconds : leaves <= 0 ? 0 : MotionCurves.ReducedFadeSeconds;
        if (_grewAt == 0 || since >= settle)
        {
            Paint(ds, radius, 1, 0, 1);
            return sliding;
        }

        if (since > 0)
        {
            var grown = Motion.Reduced ? 1 : MotionCurves.SpringProgress(spring, since);
            var opacity = Motion.Reduced
                ? ScrollPreview.CubicBezier(0.42, 0, 0.58, 1, since / MotionCurves.ReducedFadeSeconds)
                : ScrollPreview.EaseOut(since / MotionCurves.FadeInSeconds);
            Paint(ds, radius, from + (1 - from) * grown, (_y == 0 ? -away : away) * (1 - grown), opacity);
        }

        return Math.Max(sliding, settle - since);
    }

    private void Paint(CanvasDrawingSession ds, double radius, double scale, double shift, double opacity)
    {
        var (left, right) = (Rects.Min(rect => rect.X), Rects.Max(rect => rect.Right));
        var (top, bottom) = (Rects.Min(rect => rect.Y), Rects.Max(rect => rect.Bottom));
        var (x, y) = (left + (right - left) * _x, top + (bottom - top) * _y);
        foreach (var rect in Rects)
        {
            SelectionOverlayWindow.DrawSoftShadow(
                ds,
                new RectD(x + (rect.X - x) * scale, y + (rect.Y - y) * scale + shift, rect.Width * scale, rect.Height * scale),
                radius * scale, 9, 6, 0.35 * opacity);
        }
    }
}
