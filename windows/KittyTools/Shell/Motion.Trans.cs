// 翻译浮窗自己的动法（PLAN-v70 R432，数照 mac 0.12.1 Style.Curve）。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;

namespace KittyTools;

internal static partial class Motion
{
    /// <summary>mac Curve.crossfade 的曲线（easeInOut）。</summary>
    private static CompositionEasingFunction InOut(Compositor compositor)
        => compositor.CreateCubicBezierEasingFunction(new Vector2(0.42f, 0f), new Vector2(0.58f, 1f));

    /// <summary>
    /// 新旧叠着淡变的一半（mac Curve.crossfade，easeInOut 0.18 s：结果卡的正文换状态）：show 时从 0 淡到 1（fromZero 关着时从眼下的透明度
    /// 接着），否则从眼下的透明度淡到 0；走完调 done（出了错也调）。只动透明度，系统关了动画效果时照旧（mac 同）。
    /// </summary>
    public static void Dissolve(FrameworkElement element, bool show, bool fromZero = true, Action? done = null)
        => WhenReady(element, visual =>
        {
            try
            {
                var compositor = visual.Compositor;
                var fade = compositor.CreateScalarKeyFrameAnimation();
                if (show && fromZero)
                {
                    fade.InsertKeyFrame(0f, 0f);
                }

                fade.InsertKeyFrame(1f, show ? 1f : 0f, InOut(compositor));
                fade.Duration = TimeSpan.FromSeconds(MotionCurves.CrossfadeSeconds);
                var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
                visual.StartAnimation("Opacity", fade);
                batch.End();
                batch.Completed += (_, _) => done?.Invoke();
            }
            catch (Exception ex)
            {
                Log.Warn($"motion.dissolve-failed {ex.GetType().Name}");
                done?.Invoke();
            }
        });

    /// <summary>一个元素正从旧位置滑过来的那一段（<see cref="SlideOn"/>）。</summary>
    private sealed class Shift
    {
        public SpringRun X;
        public SpringRun Y;
        public long Started;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, Shift> Shifts = new();

    /// <summary>
    /// 同 SlideFrom（布局已经摆好，从差多少的地方滑过来），另外记下这一段：没滑完又挪了一次，起点加上 <see cref="ShiftOf"/>，
    /// 就从眼下看得见的位置接着走，不先跳回去（mac 的弹簧半路换终点）。
    /// ponytail: 只接着位置、不接着速度，换向那一下比 mac 硬一点点；看得出来再给 SlideFrom 加速度。
    /// </summary>
    public static void SlideOn(FrameworkElement element, double dx, double dy, MotionCurve curve)
    {
        if (MotionCurves.Effective(curve, Reduced) is { } spring)
        {
            var shift = Shifts.GetValue(element, static _ => new Shift());
            shift.X = new SpringRun(spring, dx, 0);
            shift.Y = new SpringRun(spring, dy, 0);
            shift.Started = System.Diagnostics.Stopwatch.GetTimestamp();
        }
        else
        {
            Shifts.Remove(element);
        }

        SlideFrom(element, dx, dy, curve);
    }

    /// <summary>这个元素眼下还差多少没滑到（没在滑是 0）。</summary>
    public static (double X, double Y) ShiftOf(FrameworkElement? element)
    {
        if (element is null || !Shifts.TryGetValue(element, out var shift))
        {
            return (0, 0);
        }

        var seconds = System.Diagnostics.Stopwatch.GetElapsedTime(shift.Started).TotalSeconds;
        return (shift.X.At(seconds).Value, shift.Y.At(seconds).Value);
    }
}
