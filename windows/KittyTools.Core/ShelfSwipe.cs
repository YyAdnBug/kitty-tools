// 角落缩略图横扫甩走（PLAN-v42 R219，照 mac ShotShelf.swift 的 ShelfMover，手感 F2 31d0ceca / 1d07ba73）：纯函数，配单测 ScreenshotCardSwipeTests。
// 跟手（往右 1:1、往左越拉越沉）、松手时的手速、算不算甩走；叠放让位、弹回、甩走的弹簧参数也在这里（窗口那一半在 ScreenshotCard）。
// 单位：DIP 和秒。
namespace KittyTools.Core;

public static class ShelfSwipe
{
    /// <summary>拉过这么远，松手一定甩走（mac flingDistance）；过这道门槛、退回来触控板各轻轻一下。</summary>
    public const double FlingDistance = 50;

    /// <summary>往左拉最多拉出这么远（橡皮筋，拉 100 只走 20 多）。</summary>
    public const double LeftReach = 50;

    /// <summary>甩走：手速不到这么快按这么快走（DIP/秒），出屏前一路加速。</summary>
    public const double MinFling = 900;

    public const double FlingAcceleration = 2000;

    /// <summary>弹回：周期 0.35 s、阻尼比 0.75（= bounce 0.25，Whisker 的上限）；叠放让位：0.35 s / 0.8（被撞上去略冲过一点）。</summary>
    public const double BackPeriod = 0.35;

    public const double BackDamping = 0.75;

    public const double StackPeriod = 0.35;

    public const double StackDamping = 0.8;

    /// <summary>叠放让位时一张接一张晚这么久（秒），离新卡最近的先动。</summary>
    public const double Stagger = 0.04;

    /// <summary>横扫这么久没有新的一下就算松手（秒）：Windows 的触控板横向滚动没有「结束」那一下（mac 有手势的 phase）。</summary>
    public const double EndAfter = 0.12;

    /// <summary>跟手时卡片偏多少：往右 1:1，往左越拉越沉、不超过 LeftReach。</summary>
    public static double Followed(double swipe)
        => swipe >= 0 ? swipe : -(1 - 1 / (-swipe * 0.55 / LeftReach + 1)) * LeftReach;

    /// <summary>Followed 反过来：卡片偏了 offset，手指得走了多远（弹回半路再扫，从当时的位置接着跟）。</summary>
    public static double Unfollowed(double offset)
    {
        if (offset >= 0)
        {
            return offset;
        }

        var reached = Math.Min(-offset / LeftReach, 0.99);
        return -(1 / (1 - reached) - 1) * LeftReach / 0.55;
    }

    /// <summary>松手时的手速（DIP/秒）：最近 80 ms 里走了多远 ÷ 用了多久；停住再松手（这 80 ms 里没走）是 0。samples 是（时刻秒, 一共走了多远）。</summary>
    public static double Velocity(IReadOnlyList<(double Time, double Distance)> samples, double now)
    {
        var recent = samples.Where(sample => now - sample.Time <= 0.08).ToList();
        if (recent.Count < 2 || recent[^1].Time <= recent[0].Time)
        {
            return 0;
        }

        return (recent[^1].Distance - recent[0].Distance) / Math.Max(recent[^1].Time - recent[0].Time, 0.008);
    }

    /// <summary>松手算不算甩走：拖过 50，或拖过 16 且手速到 500/秒（轻轻一碰不算）。</summary>
    public static bool Flings(double swipe, double velocity) => swipe > FlingDistance || (swipe > 16 && velocity >= 500);
}
