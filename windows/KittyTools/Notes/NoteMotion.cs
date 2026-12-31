// 便签那叠的动效（R108，照 mac NoteDeckView 的出场、探出、倾斜、让位、打开的便签出场；曲线和时长在 Core 的 MotionCurves / NoteDeckLayout）。
// mac 0.11.0 的便签手感也用它：便签墙拖着的那张摆（Swing：swing 那根真弹簧，换目标带着速度）、纸条落进药丸（PopFrom、Swell）、点方框（PopFrom、RevealFromLeft）。
// 只动窗口里的内容（Composition 的手递 visual：Translation、RotationAngleInDegrees、Scale、Opacity、裁切），窗口本身不挪：
// 动画在合成器线程上跑，主线程正忙着排便签正文的那一下也不掉帧；画面上的变换不改布局和点击区（同 mac「只转画面」）。
// 曲线走 Shell/Motion.cs 的 FillCurve / SpringFrames（this.StartingValue 起：被打断时从现在的值接着走）。
// 系统关了动画效果（Motion.Reduced）时：位移、倾斜直接设到终点，淡入淡出也不做（同 mac：标签直接出现 / 消失）。
// 例外 FrameTo（便签墙编辑卡那块纸长出来 / 缩回去）：要真的改大小（圆角、描边、阴影不变形），是 XAML 的依赖动画，在界面线程上跑。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media.Animation;

namespace KittyTools;

internal static class NoteMotion
{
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

    /// <summary>
    /// 元素的布局位置刚挪开了 -shift：从它**现在画在**的地方（正走着的位移 + shift）沿 curve 滑回 0。连着重排几次、让位滑到一半就松手，
    /// 都从半路接着走，不跳。speed：一开始带着的速度（每秒多少像素；拖着的卡片松手时手的速度，mac 松手那条 glide 接上拖动的速度）。
    /// 不动画时直接在新位置。
    /// </summary>
    public static void SlideFrom(UIElement element, Vector2 shift, MotionCurve curve, Vector2 speed = default)
    {
        if (VisualOf(element, translation: true) is not { } visual)
        {
            return;
        }

        if (MotionCurves.Effective(curve, Motion.Reduced) is not { } spec)
        {
            visual.StopAnimation("Translation");
            visual.Properties.InsertVector3("Translation", Vector3.Zero);
            return;
        }

        var compositor = visual.Compositor;
        var animation = compositor.CreateVector3KeyFrameAnimation();
        animation.SetVector3Parameter("shift", new Vector3(shift, 0));
        animation.SetVector3Parameter("speed", new Vector3(speed, 0));
        animation.Duration = spec.Settle;
        var linear = compositor.CreateLinearEasingFunction();
        animation.InsertExpressionKeyFrame(0f, "this.StartingValue + shift", linear);
        foreach (var sample in SpringEase.Samples(spec))
        {
            var left = (1 - sample.Progress).ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
            var carry = sample.Carry.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
            animation.InsertExpressionKeyFrame((float)sample.At, $"(this.StartingValue + shift) * ({left}) + speed * ({carry})", linear);
        }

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
    /// 绕 center 摆成一个姿势：转到 degrees、竖直挪 y、放大到 scale，三样一起沿 curve 走（便签墙的卡片立正、抬起来、斜回去，mac WallCard：
    /// 悬停 / 拖着是 glide、选中是 snap）；curve 是 null、不动画时直接摆好。
    /// </summary>
    public static void PoseTo(UIElement element, float degrees, float y, float scale, Vector2 center, MotionCurve? curve)
    {
        var motion = curve ?? MotionCurve.Instant;
        RotateTo(element, degrees, center, motion, animated: true);
        TranslateTo(element, new Vector3(0, y, 0), motion);
        if (VisualOf(element, translation: false) is not { } visual)
        {
            return;
        }

        var target = new Vector3(scale, scale, 1);
        if (MotionCurves.Effective(motion, Motion.Reduced) is not { } spec)
        {
            visual.StopAnimation("Scale");
            visual.Scale = target;
            return;
        }

        var animation = visual.Compositor.CreateVector3KeyFrameAnimation();
        animation.SetVector3Parameter("target", target);
        Fill(visual.Compositor, animation, spec, TimeSpan.Zero);
        visual.StartAnimation("Scale", animation);
    }

    /// <summary>每个在摆的元素这一段弹簧从哪、带着多大的速度、几时出发、往哪摆（换目标时按 MotionCurves.SpringState 算出这一刻的角度和速度）。</summary>
    private sealed class SwingState
    {
        public double From;
        public double To;
        public double Velocity;
        public long Started;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<UIElement, SwingState> Swings = new();

    /// <summary>
    /// 绕 center 摆到 degrees，走 swing 那根真弹簧（Composition 的 SpringScalarNaturalMotionAnimation：Period 0.5 s、阻尼比 0.45，
    /// 同 SwiftUI Spring(duration: 0.5, bounce: 0.55)）：便签墙拖着的那张追手速、停手 / 松手后摆正（mac 手感 F4）。**换目标时带着这一刻的速度**
    /// （mac SwiftUI 弹簧的样子：甩着突然停下，先顺着原来的方向再走一点才回头）——合成器不报正在跑的动画的速度，按上一段的起点、速度、
    /// 出发了多久用解析解算（MotionCurves.SpringState）。系统关了动画效果时直接设。
    /// </summary>
    public static void Swing(UIElement element, float degrees, Vector2 center)
    {
        if (VisualOf(element, translation: false) is not { } visual)
        {
            return;
        }

        visual.CenterPoint = new Vector3(center, 0);
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        if (MotionCurves.Effective(MotionCurve.Swing, Motion.Reduced) is not { } spec)
        {
            Swings.Remove(element);
            visual.StopAnimation("RotationAngleInDegrees");
            visual.RotationAngleInDegrees = degrees;
            return;
        }

        // 这一刻在哪、多快：上一段还在的话按它算，没有就是静止在现在的角度
        var (angle, velocity) = Swings.TryGetValue(element, out var last)
            ? MotionCurves.SpringState(spec, last.From, last.To, last.Velocity, System.Diagnostics.Stopwatch.GetElapsedTime(last.Started, now).TotalSeconds)
            : (visual.RotationAngleInDegrees, 0d);
        Swings.AddOrUpdate(element, new SwingState { From = angle, To = degrees, Velocity = velocity, Started = now });
        var animation = visual.Compositor.CreateSpringScalarAnimation();
        animation.Period = spec.Period;
        animation.DampingRatio = (float)spec.DampingRatio;
        animation.FinalValue = degrees;
        // 不设 InitialValue：从合成器里这一刻的角度接着走（和算的那份差一点也不跳），只把速度接上
        animation.InitialVelocity = (float)velocity;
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

    /// <summary>在长 / 缩的一块：左、上、宽、高和透明度各一根弹簧。</summary>
    private sealed class Growing
    {
        private readonly double[] _sides = new double[4];

        public Growing(FrameworkElement element)
        {
            // 弱引用：表里的值别抓着自己的键
            var target = new WeakReference<FrameworkElement>(element);
            Sides = Enumerable.Range(0, 4).Select(side => new FrameSpring(value =>
            {
                _sides[side] = value;
                if (side == 3 && target.TryGetTarget(out var view))
                {
                    Place(view, new RectD(_sides[0], _sides[1], _sides[2], _sides[3]));
                }
            })).ToArray();
            Fade = new FrameSpring(value =>
            {
                if (target.TryGetTarget(out var view))
                {
                    view.Opacity = Math.Clamp(value, 0, 1);
                }
            });
        }

        public FrameSpring[] Sides { get; }

        public FrameSpring Fade { get; }
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, Growing> Frames = new();

    /// <summary>
    /// 摆在 Canvas 里的一块从 from 长 / 缩到 to（位置和大小一起，沿 curve 的弹簧；是真的改大小，不是缩放：圆角、描边、阴影不跟着变形），
    /// fadeOut 时同时沿同一条弹簧淡掉：便签墙的编辑卡那块纸从卡片长到中央、收回时缩回去（mac NotesWallView WallSheetPaper）。
    /// 每帧自己设（FrameSpring），四个数在同一帧里一起到：交给 XAML 的动画时位置走合成器、大小走界面线程，头几帧位置还在半路、大小已经
    /// 到头。from 就是眼下的位置时接着眼下的速度走（半路点开 / 收回，mac 弹簧换目标）。系统关了动画效果、curve 是 Instant 时直接到 to。
    /// 透明度走 XAML 的 Opacity（这块纸用着 XAML 的 Translation 投阴影，合成器那边一样不碰，PLAN-v45 复查 B1）。
    /// </summary>
    public static void FrameTo(FrameworkElement element, RectD from, RectD to, MotionCurve curve, bool fadeOut = false)
    {
        var growing = Frames.GetValue(element, key => new Growing(key));
        var spec = MotionCurves.Effective(curve, Motion.Reduced);
        var midway = growing.Sides[0].IsRunning && from == FrameOf(element);
        if (spec is null || !midway)
        {
            foreach (var side in growing.Sides)
            {
                side.Stop();
            }
        }

        growing.Fade.Stop();
        element.Opacity = spec is null && fadeOut ? 0 : 1;
        if (spec is not { } spring)
        {
            Place(element, to);
            return;
        }

        Place(element, from);
        foreach (var (side, start, end) in new[]
                 {
                     (0, from.X, to.X), (1, from.Y, to.Y), (2, from.Width, to.Width), (3, from.Height, to.Height),
                 })
        {
            growing.Sides[side].Start(start, end, spring);
        }

        if (fadeOut)
        {
            growing.Fade.Start(1, 0, spring);
        }
    }

    /// <summary>这一刻画在哪、多大（FrameTo 走到一半时是半路的样子）：半路换目标时从这里接着走。</summary>
    public static RectD FrameOf(FrameworkElement element) => new(
        Microsoft.UI.Xaml.Controls.Canvas.GetLeft(element), Microsoft.UI.Xaml.Controls.Canvas.GetTop(element), element.Width, element.Height);

    private static void Place(FrameworkElement element, RectD rect)
    {
        Microsoft.UI.Xaml.Controls.Canvas.SetLeft(element, rect.X);
        Microsoft.UI.Xaml.Controls.Canvas.SetTop(element, rect.Y);
        element.Width = Math.Max(rect.Width, 1);
        element.Height = Math.Max(rect.Height, 1);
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

    /// <summary>透明度沿 curve 走到 to（增删时进来 / 走掉的那几张、交叉淡变：mac 默认的淡入淡出跟着那条弹簧）；系统关了动画效果时
    /// 换成 0.2 s 的 easeInOut（fadesWhenReduced，mac Style.Curve.reduced：全部便签窗口里的）或直接设（那叠里的）。晚 delay 开始。</summary>
    public static void FadeAlong(UIElement element, float to, MotionCurve curve, bool fadesWhenReduced = false, TimeSpan delay = default)
    {
        if (VisualOf(element, translation: false) is not { } visual)
        {
            return;
        }

        if (MotionCurves.Effective(curve, Motion.Reduced) is not { } spec)
        {
            visual.StopAnimation("Opacity");
            if (!fadesWhenReduced || !Motion.Reduced)
            {
                visual.Opacity = to;
                return;
            }

            var plain = visual.Compositor.CreateScalarKeyFrameAnimation();
            plain.InsertKeyFrame(1f, to, visual.Compositor.CreateCubicBezierEasingFunction(new Vector2(0.42f, 0), new Vector2(0.58f, 1)));
            plain.Duration = TimeSpan.FromSeconds(MotionCurves.ReducedFadeSeconds);
            visual.StartAnimation("Opacity", plain);
            return;
        }

        var animation = visual.Compositor.CreateScalarKeyFrameAnimation();
        animation.SetScalarParameter("target", to);
        Fill(visual.Compositor, animation, spec, delay);
        visual.StartAnimation("Opacity", animation);
    }

    /// <summary>上面那条走完要多久（拆掉、收起要等它）：弹簧停稳为止，系统关了动画效果时 0.2 s。</summary>
    public static double Seconds(MotionCurve curve)
        => MotionCurves.Effective(curve, Motion.Reduced)?.SettleSeconds ?? (Motion.Reduced ? MotionCurves.ReducedFadeSeconds : 0);

    private static CompositionEasingFunction EaseIn(Compositor compositor)
        => compositor.CreateCubicBezierEasingFunction(new Vector2(0.42f, 0), new Vector2(1, 1));

    private static CompositionEasingFunction EaseOut(Compositor compositor)
        => compositor.CreateCubicBezierEasingFunction(new Vector2(0, 0), new Vector2(0.58f, 1));

    /// <summary>弹簧曲线（Motion.FillCurve），晚 delay 开始。</summary>
    private static void Fill(Compositor compositor, KeyFrameAnimation animation, SpringSpec spec, TimeSpan delay)
    {
        Motion.FillCurve(compositor, animation, spec, false);
        if (delay > TimeSpan.Zero)
        {
            animation.DelayTime = delay;
        }
    }
}
