// 截完图飞上晾衣绳的弹道（用户 2026-12-15 拍板 PLAN-v42 Q1「照 mac 飞过去」；照 mac Screenshot/FlyCard.swift 的 Toss 和 TossCardView，纯函数，配单测 ShotTossTests）：
// 横向按指数减速趋近终点（到终点时还在动），竖直是抛体——先往上冲到起点、终点里高的那个再往上 Rise，再落到终点（到的时候往下有速度）。
// 点是卡片顶边的中点，y 向下；单位是像素和秒（调用方按那块屏的缩放把 Rise 换成像素）。
// 卡片的样子跟着时间走：尺寸 0.45 s 从选区缩到落地那么大（三次缓出），圆角和投影头 0.18 s 长出来；最后三成的时间跟上绳子此刻的起伏（Follow），
// 落到的那一帧正好在绳子上那张卡的位置，带着 Velocity 交给绳子（横向速度变成起摆、往下的速度把绳子砸下去）。
namespace KittyTools.Core;

public readonly struct ShotTossPath
{
    /// <summary>飞多久（秒）、往上冲过高的那头多少（DIP，mac rise 18 点）、横向减速的快慢（越大越早到、到的时候越慢）。</summary>
    public const double Duration = 0.55;

    public const double Rise = 18;

    public const double Easing = 4;

    /// <summary>尺寸缩到落地那么大要多久、圆角和投影长出来要多久（秒，mac TossCardView / flyShrink）。</summary>
    public const double ShrinkSeconds = 0.45;

    public const double GrowSeconds = 0.18;

    /// <summary>最后这么多（占总时长）跟上绳子此刻的起伏。</summary>
    public const double FollowShare = 0.35;

    public PointD Start { get; }

    public PointD End { get; }

    /// <summary>竖直的重力（像素 / 秒²）和起飞时的竖直速度（负 = 往上）。</summary>
    public double Gravity { get; }

    public double Launch { get; }

    /// <param name="rise">往上冲过高的那头多少（像素）。</param>
    public ShotTossPath(PointD start, PointD end, double rise)
    {
        Start = start;
        End = end;
        var apex = Math.Min(start.Y, end.Y) - rise;
        var up = start.Y - apex;
        var down = end.Y - apex;
        var pace = (Math.Sqrt(2 * up) + Math.Sqrt(2 * down)) / Duration;
        Gravity = pace * pace;
        Launch = -Math.Sqrt(2 * Gravity * up);
    }

    /// <summary>t 秒时卡片顶边中点在哪（t 夹在 0…Duration）。</summary>
    public PointD Point(double t)
    {
        t = Math.Clamp(t, 0, Duration);
        var (share, _) = Across(t);
        return new PointD(Start.X + (End.X - Start.X) * share, Start.Y + Launch * t + 0.5 * Gravity * t * t);
    }

    /// <summary>t 秒时的速度（像素 / 秒，y 向下为正）：落到那一刻的就是交给绳子的速度。</summary>
    public VectorD Velocity(double t)
    {
        t = Math.Clamp(t, 0, Duration);
        var (_, rate) = Across(t);
        return new VectorD((End.X - Start.X) * rate, Launch + Gravity * t);
    }

    /// <summary>尺寸从选区缩到落地那么大走了多少（0…1，三次缓出）。</summary>
    public static double Shrink(double t) => 1 - Math.Pow(1 - Math.Clamp(t / ShrinkSeconds, 0, 1), 3);

    /// <summary>圆角、投影长出来多少（0…1，mac flyShrink：easeOut 0.18 s）。</summary>
    public static double Grow(double t) => ScrollPreview.EaseOut(t / GrowSeconds);

    /// <summary>跟上绳子起伏的份量（0…1）：最后 FollowShare 的时间里平滑地从 0 到 1（smoothstep）。</summary>
    public static double Follow(double t)
    {
        var late = Math.Clamp((t - Duration * (1 - FollowShare)) / (Duration * FollowShare), 0, 1);
        return late * late * (3 - 2 * late);
    }

    private static (double Share, double Rate) Across(double t)
    {
        var whole = 1 - Math.Exp(-Easing * Duration);
        return ((1 - Math.Exp(-Easing * t)) / whole, Easing * Math.Exp(-Easing * t) / whole);
    }
}

/// <summary>
/// 截完图飞到角落缩略图那一路（照 mac FlyCardView、Style.Curve.fly*）：两轴弹簧时长不同走出一道弧线——x spring(0.42, 回弹 0.10)、
/// y spring(0.50, 回弹 0.10)，尺寸 spring(0.45, 不回弹)，圆角和投影 0.18 s 缓出（同 ShotTossPath.Grow）。过了 mac 落地的那一刻
/// （0.45 s）、离终点不到一个像素就交给角落那张卡（Lands），最晚 HandOff 秒。
/// 转出来、压出来、剪出来的没有起点，在角落里整张从 PopFrom 弹到原大（PopScale，mac popsIn：pop 0.85 → 1 + 淡入）。
/// </summary>
public static class ShotGlide
{
    public const double SlideSeconds = 0.42;

    public const double RiseSeconds = 0.50;

    public const double FrameSeconds = 0.45;

    public const double Bounce = 0.10;

    /// <summary>最晚这时候交接：mac 0.45 s 落地、角标弹完再停 0.4 s 交给常驻缩略图；这里弹簧静下来就交，角标交给卡片自己弹。</summary>
    public const double HandOff = 0.75;

    /// <summary>角落里弹出来的从多大起（mac popsIn 0.85）。</summary>
    public const double PopFrom = 0.85;

    /// <summary>t 秒时能不能交接：过了 earliest 秒，最远的那一样（中心的横、竖，宽，高）离终点不到一个像素（还有 remaining 像素）。</summary>
    public static bool Lands(double t, double remaining, double earliest = FrameSeconds) => t >= HandOff || (t >= earliest && remaining < 1);

    /// <summary>角落里弹出来的 t 秒时多大（原大的几倍，pop 弹簧）。</summary>
    public static double PopScale(double t)
        => MotionCurves.Of(MotionCurve.Pop) is { } pop ? SpringEase.Lerp(PopFrom, 1, pop, t) : 1;

    /// <summary>
    /// SwiftUI spring(duration, bounce) 从 0 走到 1 的进度（阻尼比 1 − bounce；回弹时会略冲过 1 再回来）：
    /// 离终点的那一份按阻尼振子从静止放开算。
    /// </summary>
    public static double Progress(double t, double duration, double bounce)
    {
        if (t <= 0)
        {
            return 0;
        }

        var omega = 2 * Math.PI / duration;
        var damping = Math.Clamp(1 - bounce, 0.01, 1);
        double left;
        if (damping >= 1)
        {
            left = (1 + omega * t) * Math.Exp(-omega * t);
        }
        else
        {
            var damped = omega * Math.Sqrt(1 - damping * damping);
            left = Math.Exp(-damping * omega * t) * (Math.Cos(damped * t) + damping * omega / damped * Math.Sin(damped * t));
        }

        return 1 - left;
    }
}
