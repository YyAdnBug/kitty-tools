// 底部提示停多久、全屏时藏不藏（PLAN-v29 G1，照 mac Shell/Island.swift 的 dwell / DwellLength / hides，0.10.5 a200851e 产品体检 D4）。
// 设置 › 通用「提示」：停多久（短 / 标准 / 长）、全屏时藏起来；App 那一半在 Shell/Notice.cs。纯函数，配单测。
namespace KittyTools.Core;

public static class NoticeRules
{
    /// <summary>进行中（报得出百分比的）那条的兜底：一直挂着，不跟「提示停多久」变。</summary>
    public const double ProgressSeconds = 60;

    /// <summary>「提示停多久」三档（mac Island.DwellLength 的 rawValue，存进设置、同步的就是它）。</summary>
    public static readonly string[] Lengths = { "short", "standard", "long" };

    /// <summary>
    /// 一条提示停多久（秒，乘「提示停多久」的倍数之前）：只有标题 1.4、带详情 2、带说明的警告 4、出错 6、带按钮 6（1.4–2 秒来不及挪鼠标去点）。
    /// 出错原来 3、带说明的警告原来 2（mac 产品体检 D4：一句话加一行原因读不完）。
    /// </summary>
    public static double Dwell(bool error, bool warning, bool hasDetail, bool hasActions)
        => error ? 6 : warning && hasDetail && !hasActions ? 4 : hasActions ? 6 : hasDetail ? 2 : 1.4;

    /// <summary>「提示停多久」的倍数：短 0.6、标准 1、长 1.8（认不出的按标准）。</summary>
    public static double Scale(string? length) => length switch
    {
        "short" => 0.6,
        "long" => 1.8,
        _ => 1,
    };

    /// <summary>实际停多久（秒）：进行中的 60 秒兜底、不乘倍数；别的 Dwell × Scale。</summary>
    public static double Seconds(bool progress, bool error, bool warning, bool hasDetail, bool hasActions, string? length)
        => progress ? ProgressSeconds : Dwell(error, warning, hasDetail, hasActions) * Scale(length);

    /// <summary>
    /// 「全屏时藏起来」（mac Island.hides）：开着、前台窗口（看得见的边框，物理像素）盖满提示所在的那块屏（整块，含任务栏那条）才藏；
    /// 挂着的提醒照常出（mac issue #51：能关掉它的只有那条提示，藏起来就关不掉了）。前台是桌面、任务栏、我们自己的窗口时 foreground 给 null。
    /// 最大化的窗口只盖到任务栏上沿，不算全屏。
    /// </summary>
    public static bool HidesInFullScreen(bool enabled, WorkArea? foreground, WorkArea screen, bool pinned)
        => enabled && !pinned && foreground is { } window &&
           window.Left <= screen.Left && window.Top <= screen.Top && window.Right >= screen.Right && window.Bottom >= screen.Bottom;
}
