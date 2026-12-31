// 状态屏、全屏提醒、选状态的面板自己的几种动法（PLAN-v72，照 mac StatusScreenView / StatusPicker / Shake / Flick；数在 Core StatusScreenRules）。
// 曲线和共用的几样在 Motion.cs。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace KittyTools;

internal static partial class Motion
{
    /// <summary>
    /// 告示上的表情落下来（mac 出场的第一样）：从上方 drop 处、from 倍大、透明，三样同一根 pop 走到原位（落到位弹一下）。
    /// 调用方只在动画开着、没减弱动态效果时用。
    /// </summary>
    public static void DropIn(FrameworkElement element, double drop, double from)
        => WhenReady(element, visual =>
        {
            if (Reduced || MotionCurves.Of(MotionCurve.Pop) is not { } pop)
            {
                return;
            }

            var compositor = visual.Compositor;
            EnableTranslation(element);
            Anchor(visual, element, 0.5, 0.5);
            visual.Opacity = 0f;
            visual.Scale = new Vector3((float)from, (float)from, 1);
            visual.Properties.InsertVector3("Translation", new Vector3(0, (float)-drop, 0));
            visual.StartAnimation("Opacity", OpacityTo(compositor, 1f, pop));
            visual.StartAnimation("Scale", CurveTo(compositor, Vector3.One, pop));
            visual.StartAnimation("Translation", CurveTo(compositor, Vector3.Zero, pop));
        });

    /// <summary>透明度沿一根弹簧走到 to（冲过头的那一截夹在终点：透明度没有「比 1 还多」）。</summary>
    private static ScalarKeyFrameAnimation OpacityTo(Compositor compositor, float to, SpringSpec spec)
    {
        var animation = compositor.CreateScalarKeyFrameAnimation();
        animation.SetScalarParameter("target", to);
        animation.Duration = spec.Settle;
        var linear = compositor.CreateLinearEasingFunction();
        foreach (var sample in SpringEase.Samples(spec))
        {
            var progress = Math.Min(1, sample.Progress).ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
            animation.InsertExpressionKeyFrame((float)sample.At, $"this.StartingValue + (target - this.StartingValue) * {progress}", linear);
        }

        return animation;
    }

    /// <summary>淡到 to（0 / 1），沿 curve 从眼下的透明度接着走（选中圈、不遮屏胶囊里的字）；Instant、减弱动态效果时直接设（snap 那一类，mac 同）。</summary>
    public static void FadeAlong(FrameworkElement element, float to, MotionCurve curve)
        => WhenReady(element, visual =>
        {
            if (MotionCurves.Effective(curve, Reduced) is not { } spring)
            {
                visual.StopAnimation("Opacity");
                visual.Opacity = to;
                return;
            }

            visual.StartAnimation("Opacity", OpacityTo(visual.Compositor, to, spring));
        });

    /// <summary>先摆成没露出来的样子（透明、沉下 rise），等着 Float 浮出来。</summary>
    public static void Sink(FrameworkElement element, float rise)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        EnableTranslation(element);
        visual.Opacity = 0f;
        visual.Properties.InsertVector3("Translation", new Vector3(0, Reduced ? 0 : rise, 0));
    }

    /// <summary>
    /// 浮出来 / 沉回去（状态屏的退出提示、密码框，mac hint / prompt）：透明度和位移走同一条——出来 easeOut 0.12、回去 easeIn 0.10，从眼下接着走；
    /// 减弱动态效果时不挪位。done：走完了（中途又换了方向的也会来，调用方自己看还要不要收）。
    /// </summary>
    public static void Float(FrameworkElement element, bool shown, float rise, Action? done = null)
    {
        try
        {
            var visual = ElementCompositionPreview.GetElementVisual(element);
            var compositor = visual.Compositor;
            EnableTranslation(element);
            var seconds = TimeSpan.FromSeconds(shown ? MotionCurves.FadeInSeconds : MotionCurves.FadeOutSeconds);
            var ease = shown
                ? compositor.CreateCubicBezierEasingFunction(new Vector2(0f, 0f), new Vector2(0.58f, 1f))
                : compositor.CreateCubicBezierEasingFunction(new Vector2(0.42f, 0f), new Vector2(1f, 1f));
            var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            var fade = compositor.CreateScalarKeyFrameAnimation();
            fade.InsertKeyFrame(1f, shown ? 1f : 0f, ease);
            fade.Duration = seconds;
            visual.StartAnimation("Opacity", fade);
            if (!Reduced)
            {
                var move = compositor.CreateVector3KeyFrameAnimation();
                move.InsertKeyFrame(1f, new Vector3(0, shown ? 0 : rise, 0), ease);
                move.Duration = seconds;
                visual.StartAnimation("Translation", move);
            }

            batch.End();
            if (done is not null)
            {
                batch.Completed += (_, _) => done();
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"motion.failed {ex.GetType().Name}");
            done?.Invoke();
        }
    }

    /// <summary>被挡下：左右晃一下（mac Shake：五段直线、共 0.4 s；拐点在 StatusScreenRules.ShakeKeys）。减弱动态效果时不晃。</summary>
    public static void Jolt(FrameworkElement element)
    {
        if (!Reduced)
        {
            WhenReady(element, visual =>
            {
                EnableTranslation(element);
                visual.StartAnimation("Translation", Keyed(visual.Compositor, StatusScreenRules.ShakeKeys, x => new Vector3((float)x, 0, 0)));
            });
        }
    }

    /// <summary>
    /// 状态屏的表情被碰时绕底边甩一下（mac Flick）：照 mac 真画出来的走（StatusScreenRules.FlickAngles / FlickScales）。减弱动态效果时不甩。
    /// </summary>
    public static void Flick(FrameworkElement element)
    {
        if (Reduced)
        {
            return;
        }

        WhenReady(element, visual =>
        {
            var compositor = visual.Compositor;
            Anchor(visual, element, 0.5, 1);
            var keys = StatusScreenRules.FlickAngles;
            var linear = compositor.CreateLinearEasingFunction();
            var turn = compositor.CreateScalarKeyFrameAnimation();
            foreach (var (seconds, degrees) in keys)
            {
                turn.InsertKeyFrame((float)(seconds / keys[^1].Seconds), (float)degrees, linear);
            }

            turn.Duration = TimeSpan.FromSeconds(keys[^1].Seconds);
            visual.StartAnimation("RotationAngleInDegrees", turn);
            visual.StartAnimation("Scale", Keyed(compositor, StatusScreenRules.FlickScales, scale => new Vector3((float)scale, (float)scale, 1)));
        });
    }

    /// <summary>一串「几秒时是多少」做成关键帧动画，两点之间按直线。</summary>
    private static Vector3KeyFrameAnimation Keyed(Compositor compositor, (double Seconds, double Value)[] keys, Func<double, Vector3> at)
    {
        var linear = compositor.CreateLinearEasingFunction();
        var animation = compositor.CreateVector3KeyFrameAnimation();
        foreach (var (seconds, value) in keys)
        {
            animation.InsertKeyFrame((float)(seconds / keys[^1].Seconds), at(value), linear);
        }

        animation.Duration = TimeSpan.FromSeconds(keys[^1].Seconds);
        return animation;
    }

    /// <summary>
    /// 字色换成 ink，跟着 curve 走过去（选状态的卡片选中 / 没选中的标题）。动的是这一段字自己的一份画刷（主题画刷全 App 共用、不能动它），
    /// 走完换回主题画刷。Instant、减弱动态效果时直接换。
    /// </summary>
    public static void InkTo(TextBlock text, Brush ink, MotionCurve curve)
    {
        if (MotionCurves.Effective(curve, Reduced) is not { } spring || !text.IsLoaded || text.Foreground is not SolidColorBrush from ||
            ink is not SolidColorBrush to || from.Color == to.Color)
        {
            text.Foreground = ink;
            return;
        }

        var brush = new SolidColorBrush(from.Color);
        text.Foreground = brush;
        var change = new ColorAnimation
        {
            To = to.Color,
            Duration = new Duration(spring.Settle),
            EnableDependentAnimation = true,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        Storyboard.SetTarget(change, brush);
        Storyboard.SetTargetProperty(change, "Color");
        var storyboard = new Storyboard();
        storyboard.Children.Add(change);
        storyboard.Completed += (_, _) =>
        {
            if (ReferenceEquals(text.Foreground, brush))
            {
                text.Foreground = ink;
            }
        };
        storyboard.Begin();
    }
}
