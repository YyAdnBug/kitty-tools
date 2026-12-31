// 剪贴板要用、别处没有的几种动法（PLAN-v68，照 mac 0.12.1 的 ClipboardPanelView / ClipRowView / QuickLookView / PreviewView）。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;

namespace KittyTools;

internal static partial class Motion
{
    /// <summary>透镜换内容（mac Style.Curve.lens，easeOut 0.16）。</summary>
    public const double LensSeconds = 0.16;

    /// <summary>
    /// 换上来的内容：淡入、从往下 rise 处升回原位，都是 easeOut、seconds 秒（列表的透镜 0.16，放大预览的正文 0.12）。关了动画效果时当场换。
    /// </summary>
    public static void RiseIn(FrameworkElement element, float rise, double seconds)
    {
        if (Reduced)
        {
            return;
        }

        // 刚放进可视树的先压成透明，免得按原样闪一帧
        ElementCompositionPreview.GetElementVisual(element).Opacity = 0f;
        WhenReady(element, visual =>
        {
            StartFade(visual, 1f, seconds);
            EnableTranslation(element);
            visual.Properties.InsertVector3("Translation", new Vector3(0, rise, 0));
            var move = visual.Compositor.CreateVector3KeyFrameAnimation();
            move.InsertKeyFrame(1f, Vector3.Zero, Easing(visual.Compositor, 1f));
            move.Duration = TimeSpan.FromSeconds(seconds);
            visual.StartAnimation("Translation", move);
        });
    }

    /// <summary>
    /// 透明度沿一条曲线走到 to（mac 没写自己的过渡、跟着那次 transaction 走的 .opacity）：instant 当场到位；关了动画效果时按那条曲线的规矩
    /// （snap / glide 当场，settle / pop 淡 0.2 秒）。done 走完才叫（中途又换了目标也会叫，调用方自己认还作不作数）。
    /// </summary>
    public static void FadeTo(FrameworkElement element, float to, MotionCurve curve, Action? done = null)
        => WhenReady(element, visual =>
        {
            if (MotionCurves.Effective(curve, Reduced) is null && !(Reduced && MotionCurves.RunsWhenReduced(curve)))
            {
                visual.StopAnimation("Opacity");
                visual.Opacity = to;
                done?.Invoke();
                return;
            }

            var batch = visual.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            if (Reduced)
            {
                StartFade(visual, to, MotionCurves.ReducedFadeSeconds);
            }
            else
            {
                visual.StartAnimation("Opacity", CurveTo(visual.Compositor, to, MotionCurves.Of(curve)!.Value));
            }

            batch.End();
            if (done is not null)
            {
                batch.Completed += (_, _) => done();
            }
        });

    /// <summary>从透明沿一条曲线淡进来（FadeTo 的从头来）。</summary>
    public static void FadeUp(FrameworkElement element, MotionCurve curve)
    {
        ElementCompositionPreview.GetElementVisual(element).Opacity = 0f;
        FadeTo(element, 1f, curve);
    }

    /// <summary>让出去的那一块：easeIn 淡出 seconds 秒（mac removal: .opacity.animation(.easeIn)），走完调 done（这时再从树上拿掉）。</summary>
    public static void FadeAway(FrameworkElement element, double seconds, Action done)
    {
        if (element.XamlRoot is null)
        {
            done();
            return;
        }

        try
        {
            var visual = ElementCompositionPreview.GetElementVisual(element);
            var batch = visual.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            StartFade(visual, 0f, seconds);
            batch.End();
            batch.Completed += (_, _) => done();
        }
        catch (Exception ex)
        {
            Log.Warn($"motion.failed {ex.GetType().Name}");
            done();
        }
    }

    /// <summary>同 <see cref="SlideFrom(FrameworkElement, double, double, MotionCurve, Vector3)"/>，曲线自己给、可以晚一点开始（按住 Ctrl 时给键帽让位）。</summary>
    public static void SlideFrom(FrameworkElement element, double dx, SpringSpec spring, int delayMs = 0)
        => WhenReady(element, visual =>
        {
            EnableTranslation(element);
            visual.StopAnimation("Translation");
            if (Reduced)
            {
                visual.Properties.InsertVector3("Translation", Vector3.Zero);
                return;
            }

            visual.Properties.InsertVector3("Translation", new Vector3((float)dx, 0, 0));
            var move = CurveTo(visual.Compositor, Vector3.Zero, spring);
            move.DelayTime = TimeSpan.FromMilliseconds(delayMs);
            visual.StartAnimation("Translation", move);
        });

    /// <summary>从 from 大小弹出来再鼓一下（mac 收藏星：.scaleEffect(0.4 → 1) pop + symbolEffect(.bounce)），同时淡入。</summary>
    public static void CheerIn(FrameworkElement element, float from)
    {
        FadeUp(element, MotionCurve.Pop);
        Cheer(element, 0, from);
    }

    /// <summary>SlideTo 着的元素此刻竖着偏了多少（合成器不报走到哪，按解析解算；同 SlideTo 换目标时）。</summary>
    public static double SlidY(FrameworkElement element)
    {
        if (Slides.TryGetValue(element, out var slide) && slide.Y is { } run)
        {
            return run.At(System.Diagnostics.Stopwatch.GetElapsedTime(slide.Started).TotalSeconds).Value;
        }

        ElementCompositionPreview.GetElementVisual(element).Properties.TryGetVector3("Translation", out var rest);
        return rest.Y;
    }
}
