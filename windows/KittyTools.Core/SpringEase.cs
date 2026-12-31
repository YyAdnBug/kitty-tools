// 真弹簧怎么拿来做动画（PLAN-v62，配单测 SpringEaseTests）：曲线是 SwiftUI 的 .spring(duration:bounce:)，解析解在 MotionCurves.SpringState。
// 2026-12-31 之前这里是一条自己凑的「衰减 × 余弦」，走到 90% 只要 mac 的一半不到、冲过头是 mac 的 3–10 倍：全 App 动画和 mac 对不上的总根子。
// 时间一律是秒（不是 0–1）：duration 是「感知时长」，那时候弹簧还没停；动画要跑多久看 SpringSpec.SettleSeconds。
//   合成器里跑的（Motion.CurveTo）和 XAML 依赖动画（Motion.SpringFrames）用 Samples 采样成关键帧；逐帧自己设值的用 At / SpringRun（App 的 FrameSpring）。
namespace KittyTools.Core;

/// <summary>弹簧采样出来的一帧：At 是这一帧在整段里的位置（0–1），Progress 是从起点走到终点的几分之几，Carry 是一开始带着的速度
/// （每秒多少）在这一刻另外贡献多少（乘上那个速度加进去）。</summary>
public readonly record struct SpringSample(double At, double Progress, double Carry);

public static class SpringEase
{
    /// <summary>采多少帧：前密后疏（弯得厉害的是开头），24 帧和解析解最多差 1%。</summary>
    private const int Steps = 24;

    /// <summary>从静止的 0 走向 1，seconds 秒时走到哪；停稳了（SettleSeconds）就正好是 1。有回弹时中途会超过 1。</summary>
    public static double At(SpringSpec spec, double seconds)
        => seconds >= spec.SettleSeconds ? 1 : MotionCurves.SpringProgress(spec, seconds);

    /// <summary>从 from 走向 to，seconds 秒时在哪。</summary>
    public static double Lerp(double from, double to, SpringSpec spec, double seconds) => from + (to - from) * At(spec, seconds);

    /// <summary>整段（SettleSeconds）采样成关键帧，最后一帧正好在终点。</summary>
    public static IEnumerable<SpringSample> Samples(SpringSpec spec)
    {
        for (var step = 1; step < Steps; step++)
        {
            var at = Math.Pow(step / (double)Steps, 1.5);
            var seconds = at * spec.SettleSeconds;
            yield return new SpringSample(at, MotionCurves.SpringProgress(spec, seconds), MotionCurves.SpringState(spec, 0, 0, 1, seconds).Value);
        }

        yield return new SpringSample(1, 1, 0);
    }
}

/// <summary>正在走的一段弹簧：从 From、带着速度 Velocity（每秒）走向 To。半路换目标用 Turn：从那一刻的位置、带着那一刻的速度接着走
/// （SwiftUI 弹簧的样子，不会每换一次顿一下）。</summary>
public readonly record struct SpringRun(SpringSpec Spec, double From, double To, double Velocity = 0)
{
    public bool IsDone(double seconds) => seconds >= Spec.SettleSeconds;

    /// <summary>seconds 秒时在哪、多快；停稳了就是终点、不动。</summary>
    public (double Value, double Velocity) At(double seconds)
        => IsDone(seconds) ? (To, 0) : MotionCurves.SpringState(Spec, From, To, Velocity, seconds);

    /// <summary>走了 seconds 秒时改去 to（可以换一根弹簧）。</summary>
    public SpringRun Turn(SpringSpec spec, double to, double seconds)
    {
        var (value, velocity) = At(seconds);
        return new SpringRun(spec, value, to, velocity);
    }
}
