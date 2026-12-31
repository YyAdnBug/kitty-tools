// launch 块（启动器、App 快捷键面板）自己的几种动法（PLAN-v69，约定见 PLAN-v62 §4）：mac 的 Curve.hover、Curve.fadeIn、Curve.scroll 是 easeOut，
// 来回都是同一条；Motion.Fade 淡出用的是 easeIn（那是 mac 的 fadeOut），所以悬停底、按住 Ctrl 的键帽、脚本页的滚动不走它。
using System.Diagnostics;
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal static partial class Motion
{
    /// <summary>mac Style.Curve.hover：悬停底进出都是 easeOut 0.10 s。</summary>
    public const double HoverSeconds = 0.10;

    /// <summary>mac Style.Curve.scroll：键盘滚一段（脚本页的 ↑↓ / PageUp / PageDown）easeOut 0.15 s。</summary>
    public const double ScrollSeconds = 0.15;

    /// <summary>悬停底（mac Style.Curve.hover）：来回都是 easeOut 0.10；关了系统动画也照样淡（mac 同）。</summary>
    public static void Hover(FrameworkElement element, bool shown) => EaseOut(element, shown ? 1f : 0f, HoverSeconds);

    /// <summary>不透明度沿 easeOut 走到 to，出现、收起同一条（mac Style.Curve.hover / fadeIn 这一类；Fade 收起时是 easeIn）。</summary>
    public static void EaseOut(FrameworkElement element, float to, double seconds, int delayMs = 0)
        => WhenReady(element, visual =>
        {
            var compositor = visual.Compositor;
            var fade = compositor.CreateScalarKeyFrameAnimation();
            fade.InsertKeyFrame(1f, to, OutCurve(compositor));
            fade.Duration = TimeSpan.FromSeconds(seconds);
            fade.DelayTime = TimeSpan.FromMilliseconds(delayMs);
            visual.StartAnimation("Opacity", fade);
        });

    /// <summary>
    /// 按住 Ctrl 露出来的数字键帽（mac KeyCap 的 opacity + scaleEffect(0.9)，都是 Curve.fadeIn = easeOut 0.12）：出现、收起同一条，绕中心缩放。
    /// </summary>
    public static void KeyHint(FrameworkElement cap, bool shown, int delayMs)
    {
        EaseOut(cap, shown ? 1f : 0f, MotionCurves.FadeInSeconds, delayMs);
        WhenReady(cap, visual =>
        {
            var compositor = visual.Compositor;
            Anchor(visual, cap, 0.5, 0.5);
            var scale = shown ? 1f : 0.9f;
            var grow = compositor.CreateVector3KeyFrameAnimation();
            if (shown)
            {
                grow.InsertKeyFrame(0f, new Vector3(0.9f, 0.9f, 1));
            }

            grow.InsertKeyFrame(1f, new Vector3(scale, scale, 1), OutCurve(compositor));
            grow.Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds);
            grow.DelayTime = TimeSpan.FromMilliseconds(delayMs);
            visual.StartAnimation("Scale", grow);
        });
    }

    /// <summary>
    /// 不透明度沿一条弹簧走到 to（mac contentTransition(.opacity) + .animation(snap)：计算结果换字）；减弱动画时照 Curve.reduced 淡 0.2 s。
    /// from 给了就先摆到那里；走完调 done。
    /// </summary>
    public static void SpringFade(FrameworkElement element, float? from, float to, MotionCurve curve, Action? done = null)
        => WhenReady(element, visual =>
        {
            var compositor = visual.Compositor;
            visual.StopAnimation("Opacity");
            if (from is { } start)
            {
                visual.Opacity = start;
            }

            var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            if (MotionCurves.Effective(curve, Reduced) is { } spring)
            {
                visual.StartAnimation("Opacity", CurveTo(compositor, to, spring));
            }
            else
            {
                StartFade(visual, to, MotionCurves.ReducedFadeSeconds);
            }

            batch.End();
            if (done is not null)
            {
                batch.Completed += (_, _) => done();
            }
        });

    private static CompositionEasingFunction OutCurve(Compositor compositor)
        => compositor.CreateCubicBezierEasingFunction(new Vector2(0f, 0f), new Vector2(0.58f, 1f));

    /// <summary>正在走的滚动（一个 ScrollViewer 一段）：终点、停掉它。</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ScrollViewer, Scrolling> Scrolls = new();

    private sealed record Scrolling(double To, Action Stop);

    /// <summary>
    /// 键盘滚一段（mac withAnimation(Style.Curve.scroll)，easeOut 0.15）：接着上一段还没走完的终点往下算（连按不会原地踏步）；
    /// 减弱动画、已经在头尾时瞬时。horizontal：横着走（竖着拨滚轮、横着滚的那几排，一格也是这样滑过去）。
    /// </summary>
    public static void ScrollBy(ScrollViewer scroller, double delta, bool horizontal = false)
    {
        var from = horizontal ? scroller.HorizontalOffset : scroller.VerticalOffset;
        var running = Scrolls.TryGetValue(scroller, out var last) ? last : null;
        var to = Math.Clamp((running?.To ?? from) + delta, 0, horizontal ? scroller.ScrollableWidth : scroller.ScrollableHeight);
        running?.Stop();
        if (Reduced || Math.Abs(to - from) < 0.5)
        {
            Go(to);
            return;
        }

        var started = Stopwatch.GetTimestamp();
        void Go(double offset) => scroller.ChangeView(horizontal ? offset : null, horizontal ? null : offset, null, disableAnimation: true);

        void Stop()
        {
            CompositionTarget.Rendering -= Step;
            Scrolls.Remove(scroller);
        }

        void Step(object? sender, object args)
        {
            var progress = Math.Min(1, Stopwatch.GetElapsedTime(started).TotalSeconds / ScrollSeconds);
            // easeOut：同 cubic-bezier(0, 0, 0.58, 1) 差不到 2%，一条式子就够
            var eased = 1 - Math.Pow(1 - progress, 1.8);
            Go(from + (to - from) * eased);
            if (progress >= 1)
            {
                Stop();
            }
        }

        Scrolls.AddOrUpdate(scroller, new Scrolling(to, Stop));
        CompositionTarget.Rendering += Step;
    }

    /// <summary>ScrollBy 还没走完就停在眼下：自己要定位之前调（回到头上、追选中的那张），不然剩下的那段接着把它拉走。</summary>
    public static void StopScroll(ScrollViewer scroller)
    {
        if (Scrolls.TryGetValue(scroller, out var running))
        {
            running.Stop();
        }
    }
}
