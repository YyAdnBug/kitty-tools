// 便签那叠的动效（R108，照 mac NoteDeckView 的出场、探出、倾斜、让位、打开的便签出场；曲线和时长在 Core 的 MotionCurves / NoteDeckLayout）。
// mac 0.11.0 的便签手感也用它：便签墙拖着的那张摆（RotateTo + swing 曲线）、纸条落进药丸（PopFrom、Swell）、点方框（PopFrom、RevealFromLeft）。
// 只动窗口里的内容（Composition 的手递 visual：Translation、RotationAngleInDegrees、Scale、Opacity、裁切），窗口本身不挪：
// 动画在合成器线程上跑，主线程正忙着排便签正文的那一下也不掉帧；画面上的变换不改布局和点击区（同 mac「只转画面」）。
// 曲线照 Shell/Motion.cs 的做法采样成关键帧（this.StartingValue 起：被打断时从现在的值接着走）；单独一份是为了不碰全 App 共用的 Motion.cs。
// 系统关了动画效果（Motion.Reduced）时：位移、倾斜直接设到终点，淡入淡出也不做（同 mac：标签直接出现 / 消失）。
using System.Globalization;
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;

namespace KittyTools;

internal static class NoteMotion
{
    private const int Steps = 24;

    /// <summary>这一下动不动画：系统开着动画效果，曲线不是 Instant。</summary>
    public static bool Animates(MotionCurve curve) => MotionCurves.Effective(curve, Motion.Reduced) is not null;

    /// <summary>元素的手递 visual（要动 Translation 的先打开它）。拿不到返回 null（调用方当没有动画）。</summary>
    private static Visual? VisualOf(UIElement element, bool translation)
    {
        try
        {
            if (translation)
            {
                ElementCompositionPreview.SetIsTranslationEnabled(element, true);
            }

            return ElementCompositionPreview.GetElementVisual(element);
        }
        catch (Exception ex)
        {
            Log.Warn($"notes.motion-failed {ex.GetType().Name}");
            return null;
        }
    }

    /// <summary>位移直接设成 value（停掉在跑的）。</summary>
    public static void SetTranslation(UIElement element, Vector3 value)
    {
        if (VisualOf(element, translation: true) is { } visual)
        {
            visual.StopAnimation("Translation");
            visual.Properties.InsertVector3("Translation", value);
        }
    }

    /// <summary>沿 curve 挪到 target（从现在的值接着走），晚 delay 开始；不动画时直接设。</summary>
    public static void TranslateTo(UIElement element, Vector3 target, MotionCurve curve, TimeSpan delay = default)
    {
        if (VisualOf(element, translation: true) is not { } visual)
        {
            return;
        }

        if (MotionCurves.Effective(curve, Motion.Reduced) is not { } spec)
        {
            visual.StopAnimation("Translation");
            visual.Properties.InsertVector3("Translation", target);
            return;
        }

        var animation = visual.Compositor.CreateVector3KeyFrameAnimation();
        animation.SetVector3Parameter("target", target);
        Fill(visual.Compositor, animation, spec, delay);
        visual.StartAnimation("Translation", animation);
    }

    /// <summary>位移按 fadeOut 那条 easeIn 走到 target（收回时标签滑回边外，同 mac：收回不用弹簧）；不动画时直接设。</summary>
    public static void TranslateOut(UIElement element, Vector3 target, double seconds)
    {
        if (VisualOf(element, translation: true) is not { } visual)
        {
            return;
        }

        visual.StopAnimation("Translation");
        if (Motion.Reduced)
        {
            visual.Properties.InsertVector3("Translation", target);
            return;
        }

        var animation = visual.Compositor.CreateVector3KeyFrameAnimation();
        animation.InsertKeyFrame(1f, target, EaseIn(visual.Compositor));
        animation.Duration = TimeSpan.FromSeconds(seconds);
        visual.StartAnimation("Translation", animation);
    }

    /// <summary>绕 center（元素自己的坐标）转到 degrees；animated 是 false 或不动画时直接设。</summary>
    public static void RotateTo(UIElement element, float degrees, Vector2 center, MotionCurve curve, bool animated)
    {
        if (VisualOf(element, translation: false) is not { } visual)
        {
            return;
        }

        visual.CenterPoint = new Vector3(center, 0);
        if (!animated || MotionCurves.Effective(curve, Motion.Reduced) is not { } spec)
        {
            visual.StopAnimation("RotationAngleInDegrees");
            visual.RotationAngleInDegrees = degrees;
            return;
        }

        var animation = visual.Compositor.CreateScalarKeyFrameAnimation();
        animation.SetScalarParameter("target", degrees);
        Fill(visual.Compositor, animation, spec, TimeSpan.Zero);
        visual.StartAnimation("RotationAngleInDegrees", animation);
    }

    /// <summary>
    /// 绕 center 摆到 degrees，走 swing 那根真弹簧（MotionCurves.SwingProgress：冲过头、再摆一两下，约 0.94 s 停稳）：便签墙拖着的那张
    /// 松手 / 停手后摆正（mac 手感 F4）。从现在的角度接着走；系统关了动画效果时直接设。
    /// </summary>
    public static void SwingBack(UIElement element, float degrees, Vector2 center)
    {
        if (VisualOf(element, translation: false) is not { } visual)
        {
            return;
        }

        visual.CenterPoint = new Vector3(center, 0);
        if (MotionCurves.Effective(MotionCurve.Swing, Motion.Reduced) is null)
        {
            visual.StopAnimation("RotationAngleInDegrees");
            visual.RotationAngleInDegrees = degrees;
            return;
        }

        // 一个周期约 0.56 s，40 帧（每帧约 23 ms）看不出折线
        const int steps = 40;
        var seconds = MotionCurves.SwingSeconds;
        var compositor = visual.Compositor;
        var animation = compositor.CreateScalarKeyFrameAnimation();
        animation.SetScalarParameter("target", degrees);
        animation.Duration = TimeSpan.FromSeconds(seconds);
        var linear = compositor.CreateLinearEasingFunction();
        for (var step = 1; step <= steps; step++)
        {
            var t = step / (double)steps;
            var progress = (step == steps ? 1 : MotionCurves.SwingProgress(t * seconds)).ToString("0.####", CultureInfo.InvariantCulture);
            animation.InsertExpressionKeyFrame((float)t, $"this.StartingValue + (target - this.StartingValue) * {progress}", linear);
        }

        visual.StartAnimation("RotationAngleInDegrees", animation);
    }

    /// <summary>
    /// 从 from 倍沿 curve 弹回原大（绕 center，元素自己的坐标）：纸条落进药丸时那一道色条（0.3 倍）、点任务方框时新的方框（0.85 倍），
    /// mac 0.11.0 手感 F3 / G3。不动画时直接原大。
    /// </summary>
    public static void PopFrom(UIElement element, float from, Vector2 center, MotionCurve curve)
    {
        if (VisualOf(element, translation: false) is not { } visual)
        {
            return;
        }

        visual.CenterPoint = new Vector3(center, 0);
        visual.StopAnimation("Scale");
        if (MotionCurves.Effective(curve, Motion.Reduced) is not { } spec)
        {
            visual.Scale = Vector3.One;
            return;
        }

        // 先摆到起点：关键帧从 this.StartingValue（= 开始那一刻的值）走
        visual.Scale = new Vector3(from, from, 1);
        var animation = visual.Compositor.CreateVector3KeyFrameAnimation();
        animation.SetVector3Parameter("target", Vector3.One);
        Fill(visual.Compositor, animation, spec, TimeSpan.Zero);
        visual.StartAnimation("Scale", animation);
    }

    /// <summary>竖直方向鼓到 peak 再落回（1 → peak → 0.98 → 1，seconds 秒，绕 center）：纸条落进药丸时那排色条（mac NoteDeckPill.arrive 的 swell）。
    /// 系统关了动画效果时不鼓。</summary>
    public static void Swell(UIElement element, float peak, Vector2 center, double seconds)
    {
        if (Motion.Reduced || VisualOf(element, translation: false) is not { } visual)
        {
            return;
        }

        var compositor = visual.Compositor;
        var easeInOut = compositor.CreateCubicBezierEasingFunction(new Vector2(0.42f, 0), new Vector2(0.58f, 1));
        visual.CenterPoint = new Vector3(center, 0);
        var animation = compositor.CreateVector3KeyFrameAnimation();
        animation.InsertKeyFrame(0f, Vector3.One);
        animation.InsertKeyFrame(0.3f, new Vector3(1, peak, 1), EaseOut(compositor));
        animation.InsertKeyFrame(0.65f, new Vector3(1, 0.98f, 1), easeInOut);
        animation.InsertKeyFrame(1f, Vector3.One, easeInOut);
        animation.Duration = TimeSpan.FromSeconds(seconds);
        visual.StartAnimation("Scale", animation);
    }

    /// <summary>
    /// 从左往右露出来（晚 delay 开始，seconds 秒缓出）：点方框变成「完成」时对勾画出来（mac NoteTaskPop 的 strokeEnd 0 → 1）。
    /// 做法是给元素的手递 visual 挂一个裁切、右边的内缩从 width 收到 0。系统关了动画效果时调用方不调。
    /// </summary>
    public static void RevealFromLeft(UIElement element, float width, TimeSpan delay, double seconds)
    {
        if (VisualOf(element, translation: false) is not { } visual)
        {
            return;
        }

        var compositor = visual.Compositor;
        var clip = compositor.CreateInsetClip(0, 0, width, 0);
        visual.Clip = clip;
        var animation = compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(1f, 0f, EaseOut(compositor));
        animation.Duration = TimeSpan.FromSeconds(Math.Max(0.001, seconds));
        if (delay > TimeSpan.Zero)
        {
            animation.DelayTime = delay;
        }

        clip.StartAnimation("RightInset", animation);
    }

    /// <summary>透明度直接设（停掉在跑的）。</summary>
    public static void SetOpacity(UIElement element, float value)
    {
        if (VisualOf(element, translation: false) is { } visual)
        {
            visual.StopAnimation("Opacity");
            visual.Opacity = value;
        }
    }

    /// <summary>透明度淡到 to（seconds 秒，easeIn：淡出用；否则 easeOut），晚 delay 开始；系统关了动画效果时直接设。</summary>
    public static void FadeTo(UIElement element, float to, double seconds, bool easeIn, TimeSpan delay = default)
    {
        if (VisualOf(element, translation: false) is not { } visual)
        {
            return;
        }

        visual.StopAnimation("Opacity");
        if (Motion.Reduced)
        {
            visual.Opacity = to;
            return;
        }

        var compositor = visual.Compositor;
        var animation = compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(1f, to, easeIn ? EaseIn(compositor) : EaseOut(compositor));
        animation.Duration = TimeSpan.FromSeconds(Math.Max(0.001, seconds));
        if (delay > TimeSpan.Zero)
        {
            animation.DelayTime = delay;
        }

        visual.StartAnimation("Opacity", animation);
    }

    private static CompositionEasingFunction EaseIn(Compositor compositor)
        => compositor.CreateCubicBezierEasingFunction(new Vector2(0.42f, 0), new Vector2(1, 1));

    private static CompositionEasingFunction EaseOut(Compositor compositor)
        => compositor.CreateCubicBezierEasingFunction(new Vector2(0, 0), new Vector2(0.58f, 1));

    /// <summary>弹簧曲线（Core 的 SpringEase）采样成 Steps 个关键帧：this.StartingValue + (target − this.StartingValue) × p。</summary>
    private static void Fill(Compositor compositor, KeyFrameAnimation animation, SpringSpec spec, TimeSpan delay)
    {
        animation.Duration = spec.Period;
        if (delay > TimeSpan.Zero)
        {
            animation.DelayTime = delay;
        }

        var linear = compositor.CreateLinearEasingFunction();
        for (var step = 1; step <= Steps; step++)
        {
            var t = step / (double)Steps;
            var progress = SpringEase.Progress(t, spec.Bounce).ToString("0.####", CultureInfo.InvariantCulture);
            animation.InsertExpressionKeyFrame((float)t, $"this.StartingValue + (target - this.StartingValue) * {progress}", linear);
        }
    }
}
