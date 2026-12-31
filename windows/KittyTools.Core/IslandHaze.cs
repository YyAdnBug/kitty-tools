// 刘海岛换内容时糊多少（PLAN-v67，mac IslandView 的 Emerge / Melt / PullFade；纯函数，配单测 IslandHazeTests）：mac 上旧的、新的各糊各的
// （旧的 0 → 8、新的 8 → 0），这里在上面盖一层、把身后的一起糊（Shell/Motion.Island.cs IslandHazeLayer），所以每一刻的糊量是两份按各自看得见多少
// 摊出来的：只有旧的时是旧的那条，旧的淡没了就是新的那条，中间平滑地过去。
namespace KittyTools.Core;

/// <summary>新内容怎么来：哪条弹簧、晚多久（秒）；Hidden：走到几成之前一直看不见（点刘海打开的那种，mac PullFade 1 − 1.8a → 0.8）。</summary>
public readonly record struct HazeArrival(SpringSpec Spring, double Delay = 0, double Hidden = 0);

public static class IslandHaze
{
    /// <summary>内容（卡片、一行、垂下来的歌名）糊多少，刘海那一行里的小东西糊多少（mac blur radius）。</summary>
    public const double Content = 8;
    public const double Mark = 6;

    /// <summary>内容离开那一段（秒，easeIn）。</summary>
    public const double LeaveSeconds = 0.18;

    private const int Steps = 30;

    /// <summary>
    /// 整段采成关键帧：Seconds 一共多久，Keys 是（走到几成, 糊多少）。leaves：有旧的在退；comes：有新的在来（没有 = 只退场，最后停在最糊、
    /// 那时已经看不见了）。
    /// </summary>
    public static (double Seconds, IReadOnlyList<(double At, double Amount)> Keys) Frames(bool leaves, HazeArrival? comes, double radius)
    {
        var seconds = Math.Max(leaves ? LeaveSeconds : 0, comes is { } arrival ? arrival.Delay + arrival.Spring.SettleSeconds : 0);
        if (seconds <= 0)
        {
            return (0, Array.Empty<(double, double)>());
        }

        var keys = new List<(double, double)>(Steps + 1);
        for (var step = 0; step <= Steps; step++)
        {
            var at = step / (double)Steps;
            keys.Add((at, At(at * seconds, leaves, comes, radius)));
        }

        return (seconds, keys);
    }

    /// <summary>第 seconds 秒糊多少。</summary>
    public static double At(double seconds, bool leaves, HazeArrival? comes, double radius)
    {
        var (weight, sum) = (0.0, 0.0);
        if (leaves)
        {
            var gone = seconds >= LeaveSeconds ? 1 : ScrollPreview.CubicBezier(0.42, 0, 1, 1, Math.Max(seconds / LeaveSeconds, 0));
            weight += 1 - gone;
            sum += (1 - gone) * gone * radius;
        }

        if (comes is { } arrival)
        {
            var here = Math.Clamp(seconds <= arrival.Delay ? 0 : SpringEase.At(arrival.Spring, seconds - arrival.Delay), 0, 1);
            var seen = arrival.Hidden > 0 ? Math.Clamp((1 + arrival.Hidden) * here - arrival.Hidden, 0, 1) : here;
            weight += seen;
            sum += seen * (1 - here) * radius;
        }

        // 两样都看不见的那一刻：只退的停在最糊，还没来的先糊着
        return weight > 0.0001 ? sum / weight : radius;
    }
}
