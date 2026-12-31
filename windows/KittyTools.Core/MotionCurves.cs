// 动效的九条曲线（纯数据，配单测）：参数照 mac 的 Style.swift `Motion` 搬过来（swing 是 mac 0.11.0 手感 R0 加的，track 是 PLAN-v62 补的）。
// duration / bounce 同 SwiftUI 的 Spring(duration:bounce:)：固有周期 duration、阻尼比 1 − bounce。duration 是「感知时长」，
// 那时候还没停稳；动画跑多久、什么时候算走完用 SpringSpec.SettleSeconds。怎么采样成动画在 SpringEase。
// 减弱动态效果时：snap / glide / swing 直接不做动画，其余只留 0.2 s 的淡入淡出。
namespace KittyTools.Core;

public enum MotionCurve
{
    /// <summary>按键连发、结果刷新、拖动、放大镜跟随、粘贴时收起面板：不做动画。</summary>
    Instant,
    /// <summary>拖动中跟着手走（mac interactiveSpring，几乎是瞬时的）：用它而不是不动画，松手时接上的那条弹簧才带得上拖动的速度。</summary>
    Track,
    /// <summary>键盘驱动的选中高亮、范围胶囊、键帽依次出现。</summary>
    Snap,
    /// <summary>指针驱动的位移：截图悬停洞、工具滑块、语言胶囊互换。</summary>
    Glide,
    /// <summary>高度变化、内容交叉淡变、列表插入删除、折叠。</summary>
    Settle,
    /// <summary>小东西出现：对勾、手柄、色块、钉图。</summary>
    Pop,
    /// <summary>刘海岛长出来、飞行卡片落地。</summary>
    Island,
    /// <summary>刘海岛缩回。</summary>
    Retract,
    /// <summary>
    /// 拿得起来的物件（纸、卡片、照片）绕一个支点摆：便签墙拖着的那张按手速歪、停下冲过一点再摆正（mac 手感 R0 / F4）。
    /// 不受「回弹不超过 0.25」的限制，边界写死（mac-whisker §4）：只给纸、卡片、照片这类物件（控件、面板、列表、提示一律不用）；
    /// 只在用户动它、或它刚落位时摆，1.5 s 内停，不循环；只动变换。
    /// </summary>
    Swing,
}

/// <summary>一条曲线的弹簧定义（duration 秒、bounce 0–1）。</summary>
public readonly record struct SpringSpec(double Duration, double Bounce)
{
    /// <summary>Composition 的 DampingRatio：bounce 越大越弹。</summary>
    public double DampingRatio => 1 - Bounce;

    public TimeSpan Period => TimeSpan.FromSeconds(Duration);

    /// <summary>
    /// 从静止出发走到离终点不到千分之一（以后都不再超出）要几秒：动画的时长、「走完了再收起 / 拿掉」都用它，不用 Duration
    /// （bounce 0 时 Duration 那一刻还差 1.4%，有回弹的那时候正冲过头）。snap 0.23、settle 0.35、glide 0.36、pop 0.50、island 0.63、swing 1.24。
    /// </summary>
    public double SettleSeconds
    {
        get
        {
            var natural = 2 * Math.PI / Math.Max(Duration, 1e-4);
            var zeta = Math.Clamp(DampingRatio, 0.05, 1);
            // 临界阻尼：(1 + x)·e^(−x) = 0.001 的 x；欠阻尼：包络 e^(−ζωt) / √(1 − ζ²) = 0.001（阻尼比贴近 1 时那个分母趋于 0，按临界的算）
            return (zeta > 0.99 ? 9.2334 : Math.Log(1000 / Math.Sqrt(1 - zeta * zeta)) / zeta) / natural;
        }
    }

    public TimeSpan Settle => TimeSpan.FromSeconds(SettleSeconds);
}

public static class MotionCurves
{
    /// <summary>减弱动态效果时，淡入淡出统一用这个时长。</summary>
    public const double ReducedFadeSeconds = 0.2;

    public const double FadeInSeconds = 0.12;

    public const double FadeOutSeconds = 0.10;

    /// <summary>录屏、录音控制条换形态、暂停 / 继续、换图的淡变（mac Style.Beat.crossfade）。</summary>
    public const double CrossfadeSeconds = 0.18;

    public static SpringSpec? Of(MotionCurve curve) => curve switch
    {
        MotionCurve.Instant => null,
        MotionCurve.Track => new SpringSpec(0.15, 0.14),
        MotionCurve.Snap => new SpringSpec(0.16, 0.15),
        MotionCurve.Glide => new SpringSpec(0.26, 0.10),
        MotionCurve.Settle => new SpringSpec(0.24, 0),
        MotionCurve.Pop => new SpringSpec(0.32, 0.25),
        MotionCurve.Island => new SpringSpec(0.42, 0.22),
        MotionCurve.Retract => new SpringSpec(0.34, 0),
        MotionCurve.Swing => new SpringSpec(0.5, 0.55),
        _ => null,
    };

    /// <summary>减弱动态效果时这条曲线还动不动（track / snap / glide / swing 变成直接设值，其余只淡入淡出）。</summary>
    public static bool RunsWhenReduced(MotionCurve curve)
        => curve is not (MotionCurve.Instant or MotionCurve.Track or MotionCurve.Snap or MotionCurve.Glide or MotionCurve.Swing);

    /// <summary>面板跟着内容改高的那根（mac Style.Curve.panelTaller / panelShorter）：变高 0.18 s、变矮 0.14 s，不回弹。</summary>
    public static SpringSpec PanelHeight(double from, double to) => new(to >= from ? 0.18 : 0.14, 0);

    /// <summary>要用的弹簧；减弱动态效果时一律返回 null（调用方只做淡入淡出 / 直接设值）。</summary>
    public static SpringSpec? Effective(MotionCurve curve, bool reduced)
        => reduced || curve == MotionCurve.Instant ? null : Of(curve);

    /// <summary>
    /// 一根真弹簧（SwiftUI Spring(duration:bounce:)：固有周期 duration、阻尼比 1 − bounce；bounce 0 是临界阻尼）的解析解：从 from、
    /// 带着速度 velocity（每秒）出发走向 to，seconds 秒时在哪、速度多少。便签墙拖着的那张摆（换目标时带着这一刻的速度接着走，
    /// mac SwiftUI 弹簧的样子）、快速记一条的纸条飞（x / y 是 bounce 0.10 的弹簧，mac NoteFly）都用它。
    /// </summary>
    public static (double Value, double Velocity) SpringState(SpringSpec spec, double from, double to, double velocity, double seconds)
    {
        if (seconds <= 0 || spec.Duration <= 0)
        {
            return (from, velocity);
        }

        var natural = 2 * Math.PI / spec.Duration;
        var zeta = Math.Clamp(spec.DampingRatio, 0, 1);
        var offset = from - to;
        if (zeta >= 1)
        {
            // 临界阻尼：x = to + (A + Ct)·e^(−ωt)，C = v0 + ωA
            var c = velocity + natural * offset;
            var fall = Math.Exp(-natural * seconds);
            return (to + (offset + c * seconds) * fall, fall * (velocity - natural * c * seconds));
        }

        var damped = natural * Math.Sqrt(1 - zeta * zeta);
        var b = (velocity + zeta * natural * offset) / damped;
        var decay = Math.Exp(-zeta * natural * seconds);
        var (sin, cos) = Math.SinCos(damped * seconds);
        return (to + decay * (offset * cos + b * sin),
            decay * ((-zeta * natural * offset + damped * b) * cos + (-zeta * natural * b - damped * offset) * sin));
    }

    /// <summary>真弹簧从静止的 0 出发走向 1，seconds 秒时走到哪（SpringState 的特例）。</summary>
    public static double SpringProgress(SpringSpec spec, double seconds) => SpringState(spec, 0, 1, 0, seconds).Value;

    /// <summary>
    /// swing 那根弹簧真实的样子（SwiftUI Spring(duration: 0.5, bounce: 0.55)：固有周期 0.5 s、阻尼比 0.45），从静止出发 seconds 秒时
    /// 走到哪：冲过头约 20%（0.28 s）、退回去约 4%、再冲过不到 1%，约 0.94 s 停稳（mac 手感 F4：「冲过竖直一点再摆两下停正」）。
    /// </summary>
    public static double SwingProgress(double seconds) => SpringProgress(Of(MotionCurve.Swing)!.Value, seconds);

    /// <summary>swing 摆到看不出还在动（离终点的包络不到 0.5%）要多久：约 0.94 s（mac 规矩「1.5 s 内停」）。</summary>
    public static double SwingSeconds
    {
        get
        {
            var spec = Of(MotionCurve.Swing)!.Value;
            return Math.Log(200) / (spec.DampingRatio * 2 * Math.PI / spec.Duration);
        }
    }
}
