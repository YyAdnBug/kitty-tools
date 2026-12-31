// 刘海岛自己的几种动法（PLAN-v67；曲线和数值照 mac Shell/Style.swift 的 Curve.island…、IslandView.swift）。都在合成器里跑。
// - 弹簧的定义在这里（Bloom / Grow / Resize / EmergeSpring …），用在 Notice*.cs；mac 的 .smooth(duration: d) = 弹簧 d / 0。
// - 内容进出：Emerge / Leave（.9 倍、顶边正中不动），刘海那一行里的小东西 Melt（.85 倍、原地），跟着手推完那一下 PullIn（mac PullFade 反着走）。
//   mac 都还有一层模糊（8 / 6 → 0），这里没有（MAC-DIFF）：WinUI 要先把内容抓成表面再套效果画刷，抓的那帧不同步就闪，做坏了提示整个空白。
using System.Globalization;
using System.Numerics;
using KittyTools.Core;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;

namespace KittyTools;

internal static partial class Motion
{
    /// <summary>展开成大面（卡片、那一张、别的程序问的那张）：冲过头约 7% 再落回，只给大面。</summary>
    public static readonly SpringSpec IslandBloom = new(0.38, 0.39);

    /// <summary>长开（提示那一行、一瞥、露面）：没有手势的动量，回弹小。</summary>
    public static readonly SpringSpec IslandGrow = new(0.42, 0.12);

    /// <summary>内容晚这么久才来（毫秒）、收起时形体比内容晚这么久（毫秒）。</summary>
    public const int IslandEmergeDelay = 60;
    public const int IslandRetractLag = 30;

    /// <summary>内容离开多久（秒，easeIn）。</summary>
    public const double IslandLeaveSeconds = 0.18;

    /// <summary>大面自己展开前先缩一下的那一拍（秒，easeIn）。</summary>
    public const double IslandDipSeconds = 0.085;

    private static readonly SpringSpec IslandEmergeSpring = new(0.28, 0);

    private static CompositionEasingFunction EaseIn(Compositor compositor)
        => compositor.CreateCubicBezierEasingFunction(new Vector2(0.42f, 0f), new Vector2(1f, 1f));

    /// <summary>内容来：晚 60 ms，从 .9 放大、淡入，顶边（top）正中不动（mac Emerge，smooth .28）。关了动画效果时只淡入 0.2 秒、不晚。</summary>
    public static void IslandEmerge(FrameworkElement element, double centerX, double top)
        => IslandCome(element, 0.9f, IslandEmergeSpring, IslandEmergeDelay, centerX, top, 0);

    /// <summary>刘海那一行里的小东西来：从 .85 放大、淡入，原地（mac Melt，settle）。</summary>
    public static void IslandMelt(FrameworkElement element, double centerX, double centerY)
        => IslandCome(element, 0.85f, MotionCurves.Of(MotionCurve.Settle)!.Value, 0, centerX, centerY, 0);

    /// <summary>
    /// 点刘海、往下滑打开：内容和形体同一条弹簧、不晚（mac PullFade 从 1 到 0：大小 1 − .1a、透明度 1 − 1.8a，推到 55% 才开始看得见）。
    /// </summary>
    public static void IslandPullIn(FrameworkElement element, SpringSpec spring, double centerX, double top)
        => IslandCome(element, 0.9f, spring, 0, centerX, top, 0.8);

    /// <summary>hidden：进度走到几成之前一直看不见（0 = 从头淡入）。</summary>
    private static void IslandCome(FrameworkElement element, float from, SpringSpec spring, int delayMs, double centerX, double centerY, double hidden)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        visual.StopAnimation("Opacity");
        visual.StopAnimation("Scale");
        visual.Opacity = 0;
        visual.Scale = Vector3.One;
        if (Reduced)
        {
            StartFade(visual, 1f, MotionCurves.ReducedFadeSeconds);
            return;
        }

        var fade = compositor.CreateScalarKeyFrameAnimation();
        var linear = compositor.CreateLinearEasingFunction();
        foreach (var sample in SpringEase.Samples(spring))
        {
            // 0.8 = 1.8 − 1：1 − 1.8 (1 − p)
            var alpha = hidden > 0 ? 1.8 * sample.Progress - hidden : sample.Progress;
            fade.InsertKeyFrame((float)sample.At, (float)Math.Clamp(alpha, 0, 1), linear);
        }

        fade.Duration = spring.Settle;
        fade.DelayTime = TimeSpan.FromMilliseconds(delayMs);
        visual.StartAnimation("Opacity", fade);
        visual.CenterPoint = new Vector3((float)centerX, (float)centerY, 0);
        visual.Scale = new Vector3(from, from, 1);
        var zoom = CurveTo(compositor, Vector3.One, spring);
        zoom.DelayTime = TimeSpan.FromMilliseconds(delayMs);
        visual.StartAnimation("Scale", zoom);
    }

    /// <summary>内容走：淡掉、缩到 to，0.18 秒缓入（mac 退场；刘海那一行里的小东西 to = .85、走 settle 那么久）。从眼下的样子接着走。</summary>
    public static void IslandLeave(FrameworkElement element, double centerX, double centerY, float to = 0.9f)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        var ease = EaseIn(compositor);
        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1f, 0f, ease);
        fade.Duration = TimeSpan.FromSeconds(IslandLeaveSeconds);
        visual.StartAnimation("Opacity", fade);
        if (Reduced)
        {
            return;
        }

        visual.CenterPoint = new Vector3((float)centerX, (float)centerY, 0);
        var shrink = compositor.CreateVector3KeyFrameAnimation();
        shrink.InsertKeyFrame(1f, new Vector3(to, to, 1), ease);
        shrink.Duration = TimeSpan.FromSeconds(IslandLeaveSeconds);
        visual.StartAnimation("Scale", shrink);
    }

    /// <summary>
    /// 透明度跟着形体的那条弹簧走（mac 同一个事务里的 .opacity：展开时才露出来的说明、按钮，整座岛露面 / 收起，阴影）：从 from（不给就是眼下的）到 to。
    /// 关了动画效果时 0.2 秒。
    /// </summary>
    public static void IslandFollow(Visual visual, float to, SpringSpec spring, float? from = null, int delayMs = 0)
    {
        if (from is { } start)
        {
            visual.StopAnimation("Opacity");
            visual.Opacity = start;
        }

        if (Reduced)
        {
            StartFade(visual, to, MotionCurves.ReducedFadeSeconds);
            return;
        }

        var compositor = visual.Compositor;
        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.SetScalarParameter("target", to);
        var linear = compositor.CreateLinearEasingFunction();
        foreach (var sample in SpringEase.Samples(spring))
        {
            // 弹过头的那一截夹住：透明度没有「超过 1」
            var progress = sample.Progress.ToString("0.######", CultureInfo.InvariantCulture);
            fade.InsertExpressionKeyFrame((float)sample.At, $"Clamp(this.StartingValue + (target - this.StartingValue) * {progress}, 0, 1)", linear);
        }

        fade.Duration = spring.Settle;
        fade.DelayTime = TimeSpan.FromMilliseconds(delayMs);
        visual.StartAnimation("Opacity", fade);
    }

    /// <summary>换个样子的淡变：easeInOut（mac playState、reduced：暂停时封面暗一半、进度圈出现 / 没了）。还没进可视树的当场摆好。</summary>
    public static void IslandDim(FrameworkElement element, float to, double seconds)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        if (element.XamlRoot is null)
        {
            visual.StopAnimation("Opacity");
            visual.Opacity = to;
            return;
        }

        var fade = visual.Compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1f, to, visual.Compositor.CreateCubicBezierEasingFunction(new Vector2(0.42f, 0f), new Vector2(0.58f, 1f)));
        fade.Duration = TimeSpan.FromSeconds(seconds);
        visual.StartAnimation("Opacity", fade);
    }

    /// <summary>细进度条往前走一小段（mac progress = linear .2）：左边不动、横着拉到 fraction；seconds = 0、关了动画效果时直接到位。</summary>
    public static void IslandFill(FrameworkElement bar, double fraction, double seconds)
    {
        var visual = ElementCompositionPreview.GetElementVisual(bar);
        visual.CenterPoint = Vector3.Zero;
        if (seconds <= 0 || Reduced || bar.XamlRoot is null)
        {
            visual.StopAnimation("Scale.X");
            visual.Scale = new Vector3((float)fraction, 1, 1);
            return;
        }

        var grow = visual.Compositor.CreateScalarKeyFrameAnimation();
        grow.InsertKeyFrame(1f, (float)fraction, visual.Compositor.CreateLinearEasingFunction());
        grow.Duration = TimeSpan.FromSeconds(seconds);
        visual.StartAnimation("Scale.X", grow);
    }

    /// <summary>
    /// 点到岛本身：整座缩到 .96（0.08 秒三次曲线）再弹回（0.26 秒里走 Spring.snappy = .5 / .15 那条，到点正好回到 1），顶边正中不动（mac Press）。
    /// 关了动画效果时不缩。
    /// </summary>
    public static void IslandPress(FrameworkElement stage, Vector2 top)
    {
        if (Reduced)
        {
            return;
        }

        const double down = 0.08;
        const double back = 0.26;
        var snappy = new SpringSpec(0.5, 0.15);
        var visual = ElementCompositionPreview.GetElementVisual(stage);
        var compositor = visual.Compositor;
        visual.CenterPoint = new Vector3(top.X, top.Y, 0);
        var press = compositor.CreateVector3KeyFrameAnimation();
        press.InsertKeyFrame(0f, Vector3.One);
        press.InsertKeyFrame((float)(down / (down + back)), new Vector3(0.96f, 0.96f, 1f),
            compositor.CreateCubicBezierEasingFunction(new Vector2(0.33f, 0f), new Vector2(0.67f, 1f)));
        var linear = compositor.CreateLinearEasingFunction();
        var whole = MotionCurves.SpringProgress(snappy, back);
        for (var step = 1; step <= 10; step++)
        {
            var scale = (float)(0.96 + 0.04 * MotionCurves.SpringProgress(snappy, back * step / 10) / whole);
            press.InsertKeyFrame((float)((down + back * step / 10) / (down + back)), new Vector3(scale, scale, 1f), linear);
        }

        press.Duration = TimeSpan.FromSeconds(down + back);
        visual.StartAnimation("Scale", press);
    }

    /// <summary>
    /// 进行中的前导呼吸（mac symbolEffect(.breathe.pulse)：一边慢慢放大一边淡，一直循环）：0.6 秒一程来回，淡到 .55、放大到 1.08。
    /// on = false 时停在原样。关了动画效果时不动。
    /// </summary>
    public static void IslandBreathe(FrameworkElement element, bool on)
    {
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        visual.StopAnimation("Opacity");
        visual.StopAnimation("Scale");
        visual.Opacity = 1f;
        visual.Scale = Vector3.One;
        if (!on || Reduced)
        {
            return;
        }

        visual.CenterPoint = new Vector3((float)(element.Width / 2), (float)(element.Height / 2), 0);
        var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.42f, 0f), new Vector2(0.58f, 1f));
        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(0f, 1f);
        fade.InsertKeyFrame(0.5f, 0.55f, ease);
        fade.InsertKeyFrame(1f, 1f, ease);
        var swell = compositor.CreateVector3KeyFrameAnimation();
        swell.InsertKeyFrame(0f, Vector3.One);
        swell.InsertKeyFrame(0.5f, new Vector3(1.08f, 1.08f, 1), ease);
        swell.InsertKeyFrame(1f, Vector3.One, ease);
        foreach (var (name, animation) in new (string, KeyFrameAnimation)[] { ("Opacity", fade), ("Scale", swell) })
        {
            animation.Duration = TimeSpan.FromSeconds(1.2);
            animation.IterationBehavior = AnimationIterationBehavior.Forever;
            visual.StartAnimation(name, animation);
        }
    }

    /// <summary>形体往里缩的那一拍用的动画（easeIn，mac anticipation）。</summary>
    public static Vector2KeyFrameAnimation IslandDip(Compositor compositor, Vector2 to)
    {
        var animation = compositor.CreateVector2KeyFrameAnimation();
        animation.InsertKeyFrame(1f, to, EaseIn(compositor));
        animation.Duration = TimeSpan.FromSeconds(IslandDipSeconds);
        return animation;
    }
}
