// 截图里浮着的一条栏、一个菜单底下的影子（PLAN-v63）：栏的底是半透明的，影子只能画在画布上，这里让它跟着栏一起长出来、淡入淡出
// （mac 的影子就在栏的图层上，PopView.setShown 一起动）。曲线、起点和 Motion.Grow / Motion.FadeOnCollapse 用同一份数。
using System.Diagnostics;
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

    /// <summary>影子画在哪（一条栏可以有几段）；收起以后停在最后那个地方淡掉。</summary>
    public List<RectD> Rects { get; } = new();

    /// <summary>栏开始长出来了（和 GrowFrom 同一刻、同一个锚点）：x 是锚在整条栏宽的几成，below = 挂在靠着的东西下面、从顶边长。</summary>
    public void Grow(double x, bool below, int delayMs = 0)
        => (_x, _y, _grewAt, _leftAt) = (x, below ? 0 : 1, Stopwatch.GetTimestamp() + delayMs * Stopwatch.Frequency / 1000, 0);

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
                _leftAt = Stopwatch.GetTimestamp();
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
        var since = (Stopwatch.GetTimestamp() - _grewAt) / (double)Stopwatch.Frequency;
        // 减弱动画时栏淡入 0.2 秒，菜单（收起时当场没的那种）当场出来
        var settle = !Motion.Reduced ? spring.SettleSeconds : leaves <= 0 ? 0 : MotionCurves.ReducedFadeSeconds;
        if (_grewAt == 0 || since >= settle)
        {
            Paint(ds, radius, 1, 0, 1);
            return 0;
        }

        if (since > 0)
        {
            var grown = Motion.Reduced ? 1 : MotionCurves.SpringProgress(spring, since);
            var opacity = Motion.Reduced
                ? ScrollPreview.CubicBezier(0.42, 0, 0.58, 1, since / MotionCurves.ReducedFadeSeconds)
                : ScrollPreview.EaseOut(since / MotionCurves.FadeInSeconds);
            Paint(ds, radius, from + (1 - from) * grown, (_y == 0 ? -away : away) * (1 - grown), opacity);
        }

        return settle - since;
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
