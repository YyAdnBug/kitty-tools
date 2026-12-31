// 顶部提示停多久、全屏时藏不藏（PLAN-v29 G1，照 mac Shell/Island.swift 的 dwell / DwellLength / hides，0.10.5 a200851e 产品体检 D4）。
// 设置 › 通用「提示」：停多久（短 / 标准 / 长）、全屏时藏起来；App 那一半在 Shell/Notice.cs。纯函数，配单测。
// 顶部胶囊收着那一行的标题、详情最宽多少（RowRoom，PLAN-v45 照 mac Island.rowRoom）。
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

    /// <summary>顶部胶囊最宽多少（mac Island.maxWidth）、收着那一行里详情平时最宽 / 压到最窄多少。</summary>
    public const double RowMaxWidth = 460;

    public const double RowDetailMax = 280;

    public const double RowDetailMin = 120;

    /// <summary>
    /// 顶部胶囊收着那一行的标题、详情最宽多少（mac Island.rowRoom，多语言第 9 批）：整行（左右各 18、前导 26、间距 10、进度条 56、
    /// 露出来的按钮——平时是第一个，挂着的那条是全部，按钮左右各 10、之间 8）不超过 RowMaxWidth。放不下时先把详情压到最窄 120，
    /// 还不够再截标题的尾巴（最窄 60）；放得下时标题不限（null）、详情 280。宽度都是量好的一行字宽：标题 semibold、详情 regular、
    /// 按钮的字 12 semibold（不含按钮的内边距）。
    /// </summary>
    public static (double? Title, double Detail) RowRoom(double titleWidth, double? detailWidth, IReadOnlyList<double> buttonWidths, bool fraction)
    {
        var budget = RowMaxWidth - 36 - 26 - 10;
        if (fraction)
        {
            budget -= 56 + 10;
        }

        if (buttonWidths.Count > 0)
        {
            budget -= buttonWidths.Sum(width => width + 20) + (buttonWidths.Count - 1) * 8 + 10;
        }

        if (detailWidth is not { } detail)
        {
            return (titleWidth <= budget ? null : Math.Max(budget, 60), RowDetailMax);
        }

        budget -= 10;
        var shown = Math.Min(detail, RowDetailMax);
        if (titleWidth + shown <= budget)
        {
            return (null, RowDetailMax);
        }

        var detailRoom = Math.Min(shown, Math.Max(RowDetailMin, budget - titleWidth));
        return (Math.Max(budget - detailRoom, 60), detailRoom);
    }

    /// <summary>
    /// 「全屏时藏起来」（mac Island.hides）：开着、前台窗口（看得见的边框，物理像素）盖满提示所在的那块屏（整块，含任务栏那条）才藏；
    /// 挂着的提醒照常出（mac issue #51：能关掉它的只有那条提示，藏起来就关不掉了）。前台是桌面、任务栏、我们自己的窗口时 foreground 给 null。
    /// 最大化的窗口只盖到任务栏上沿，不算全屏。岛自己按每块屏认（IsFullScreen）；这一条晾衣绳还在用。
    /// </summary>
    public static bool HidesInFullScreen(bool enabled, WorkArea? foreground, WorkArea screen, bool pinned)
        => enabled && !pinned && foreground is { } window &&
           window.Left <= screen.Left && window.Top <= screen.Top && window.Right >= screen.Right && window.Bottom >= screen.Bottom;

    /// <summary>
    /// 一扇普通窗口，从最上面往下数（App 的 NoticeFullScreen 给）：看得见的边框（物理像素）、有没有标题栏或能拉的边、是不是我们自己的 / 桌面 / 任务栏。
    /// </summary>
    public readonly record struct ScreenWindow(WorkArea Frame, bool HasFrame, bool IsShell);

    /// <summary>
    /// 这块屏是不是全屏（PLAN-v67，mac IslandFullScreen）：从上往下第一扇碰到这块屏的窗口盖满整块屏（含任务栏那条）、而且没有标题栏和能拉的边。
    /// - 放大到底的普通窗口不算：任务栏设成自动隐藏时它也盖满整块屏，但边框还在（进了全屏的浏览器、播放器、游戏会把边框去掉）；
    /// - 每块屏各看各的，前台在别的屏上不影响；
    /// - 上面盖着一扇普通窗口 = 你正在用那扇，不算；
    /// - 几扇窗口拼满（mac 的分屏全屏）：Windows 没有这一种，贴靠的窗口都带边框。
    /// </summary>
    public static bool IsFullScreen(IEnumerable<ScreenWindow> windows, WorkArea screen)
    {
        foreach (var window in windows)
        {
            var frame = window.Frame;
            if (frame.Right <= screen.Left || frame.Left >= screen.Right || frame.Bottom <= screen.Top || frame.Top >= screen.Bottom)
            {
                continue;
            }

            return !window.IsShell && !window.HasFrame &&
                   frame.Left <= screen.Left && frame.Top <= screen.Top && frame.Right >= screen.Right && frame.Bottom >= screen.Bottom;
        }

        return false;
    }

    /// <summary>
    /// 顶部胶囊的阴影拆成一叠圈（mac islandShadow：black <paramref name="opacity"/> / 模糊 <paramref name="blur"/>）：第 k 圈比形体每边大
    /// blur × k / count，填黑、透明度是返回的第 k − 1 个。叠起来，形体外面 d 处的黑 ≈ opacity × (1 − Φ(d / σ))，σ = blur / 2
    /// （高斯模糊照在形体边上的样子，每圈取中点）。透明窗口里不能用 LayerVisual + DropShadow（整块舞台变黑，见 Notice.cs），只好这样叠。
    /// </summary>
    public static double[] ShadowRings(int count, double blur, double opacity)
    {
        var sigma = blur / 2;
        var targets = new double[count + 1];
        for (var k = 0; k < count; k++)
        {
            var middle = blur * (k + 0.5) / count;
            targets[k] = opacity * (1 - NormalCdf(middle / sigma));
        }

        // 第 k 圈往外都盖着的那一段要 targets[k]：(1 − a_k) = (1 − T_k) / (1 − T_{k+1})
        var alphas = new double[count];
        for (var k = 0; k < count; k++)
        {
            alphas[k] = 1 - (1 - targets[k]) / (1 - targets[k + 1]);
        }

        return alphas;
    }

    /// <summary>标准正态分布的累积（Abramowitz–Stegun 7.1.26 的 erf，误差 &lt; 1.5e-7）。</summary>
    private static double NormalCdf(double x)
    {
        var z = Math.Abs(x) / Math.Sqrt(2);
        var t = 1 / (1 + 0.3275911 * z);
        var erf = 1 - (((((1.061405429 * t - 1.453152027) * t) + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t * Math.Exp(-z * z);
        return x >= 0 ? (1 + erf) / 2 : (1 - erf) / 2;
    }
}
