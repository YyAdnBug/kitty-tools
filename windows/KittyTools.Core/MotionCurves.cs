// 动效的八条曲线（纯数据，配单测）：参数照 mac 的 Style.swift `Motion` 搬过来（第八条 swing 是 mac 0.11.0 手感 R0 加的）。
// duration / bounce 是感知参数；Windows 的 Composition 弹簧用
// DampingRatio = 1 − bounce、Period = duration（近似换算，肉眼对一下）。
// 减弱动态效果时：snap / glide / swing 直接不做动画，其余只留 0.2 s 的淡入淡出。
namespace KittyTools.Core;

public enum MotionCurve
{
    /// <summary>按键连发、结果刷新、拖动、放大镜跟随、粘贴时收起面板：不做动画。</summary>
    Instant,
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
}

public static class MotionCurves
{
    /// <summary>减弱动态效果时，淡入淡出统一用这个时长。</summary>
    public const double ReducedFadeSeconds = 0.2;

    public const double FadeInSeconds = 0.12;

    public const double FadeOutSeconds = 0.10;

    public static SpringSpec? Of(MotionCurve curve) => curve switch
    {
        MotionCurve.Instant => null,
        MotionCurve.Snap => new SpringSpec(0.16, 0.15),
        MotionCurve.Glide => new SpringSpec(0.26, 0.10),
        MotionCurve.Settle => new SpringSpec(0.24, 0),
        MotionCurve.Pop => new SpringSpec(0.32, 0.25),
        MotionCurve.Island => new SpringSpec(0.42, 0.22),
        MotionCurve.Retract => new SpringSpec(0.34, 0),
        MotionCurve.Swing => new SpringSpec(0.5, 0.55),
        _ => null,
    };

    /// <summary>减弱动态效果时这条曲线还动不动（snap / glide / swing 变成直接设值，其余只淡入淡出）。</summary>
    public static bool RunsWhenReduced(MotionCurve curve)
        => curve is not (MotionCurve.Instant or MotionCurve.Snap or MotionCurve.Glide or MotionCurve.Swing);

    /// <summary>要用的弹簧；减弱动态效果时一律返回 null（调用方只做淡入淡出 / 直接设值）。</summary>
    public static SpringSpec? Effective(MotionCurve curve, bool reduced)
        => reduced || curve == MotionCurve.Instant ? null : Of(curve);

    /// <summary>
    /// swing 那根弹簧真实的样子（SwiftUI Spring(duration: 0.5, bounce: 0.55)：固有周期 0.5 s、阻尼比 0.45），从静止出发 seconds 秒时
    /// 走到哪：冲过头约 20%（0.28 s）、退回去约 4%、再冲过不到 1%，约 0.94 s 停稳。便签墙拖着的那张松手 / 停手后摆正用（mac 手感 F4：
    /// 「冲过竖直一点再摆两下停正」）。拖着追手速时照旧用 SpringEase 的近似（它起步就有速度，跟得上一下下换目标；真弹簧从静止起步要慢一拍）。
    /// </summary>
    public static double SwingProgress(double seconds)
    {
        if (seconds <= 0)
        {
            return 0;
        }

        var spec = Of(MotionCurve.Swing)!.Value;
        var natural = 2 * Math.PI / spec.Duration;
        var zeta = spec.DampingRatio;
        var damped = natural * Math.Sqrt(1 - zeta * zeta);
        var decay = Math.Exp(-zeta * natural * seconds);
        return 1 - decay * (Math.Cos(damped * seconds) + zeta * natural / damped * Math.Sin(damped * seconds));
    }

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
