// 窗口布局（插件，PLAN-v55）十九个动作和插件自己的符号：mac 用的是 SF 符号的窗格那一套（rectangle.lefthalf.inset.filled……，只许用在 Apple 平台），
// Segoe 里没有对应的，照那个样子自己拼——一圈边框里实心一块，摆到哪就实心在哪。格式同功能图标（24 格的路径数据，"F1 M…"，KindTile / MenuBitmaps 画）；
// 还原是 Segoe 往回的箭头。两两不同（快捷键页、启动器里一眼分得出，单测查）。mac 的三分之二借了半边实心的，这里画成真的三分之二。
using System.Globalization;

namespace KittyTools.Core;

public static class WindowLayoutGlyphs
{
    /// <summary>边框里面能放实心块的那一片（四周离边框 1.3 格）。</summary>
    private const double Left = 5;

    private const double Top = 7;
    private const double Width = 14;
    private const double Height = 10;

    /// <summary>两块挨着的留 1 格缝。</summary>
    private const double Half = (Width - 1) / 2;

    private const double HalfHeight = (Height - 1) / 2;
    private const double Third = (Width - 2) / 3;

    private static readonly string Ring = Frame(2, 20);

    /// <summary>插件的图标：四格窗格（mac rectangle.split.2x2.fill）。</summary>
    public static readonly string Plugin =
        "F1 " + Box(2, 4, 9.4, 7.4, 1.8) + Box(12.6, 4, 9.4, 7.4, 1.8) + Box(2, 12.6, 9.4, 7.4, 1.8) + Box(12.6, 12.6, 9.4, 7.4, 1.8);

    private static readonly Dictionary<string, string> Glyphs = new(StringComparer.Ordinal)
    {
        [WindowLayoutActions.LeftHalf] = Pane(0, 0, Half, Height),
        [WindowLayoutActions.RightHalf] = Pane(Half + 1, 0, Half, Height),
        [WindowLayoutActions.TopHalf] = Pane(0, 0, Width, HalfHeight),
        [WindowLayoutActions.BottomHalf] = Pane(0, HalfHeight + 1, Width, HalfHeight),
        [WindowLayoutActions.TopLeft] = Pane(0, 0, Half, HalfHeight),
        [WindowLayoutActions.TopRight] = Pane(Half + 1, 0, Half, HalfHeight),
        [WindowLayoutActions.BottomLeft] = Pane(0, HalfHeight + 1, Half, HalfHeight),
        [WindowLayoutActions.BottomRight] = Pane(Half + 1, HalfHeight + 1, Half, HalfHeight),
        [WindowLayoutActions.FirstThird] = Pane(0, 0, Third, Height),
        [WindowLayoutActions.CenterThird] = Pane(Third + 1, 0, Third, Height),
        [WindowLayoutActions.LastThird] = Pane((Third + 1) * 2, 0, Third, Height),
        [WindowLayoutActions.FirstTwoThirds] = Pane(0, 0, (Third * 2) + 1, Height),
        [WindowLayoutActions.LastTwoThirds] = Pane(Third + 1, 0, (Third * 2) + 1, Height),
        [WindowLayoutActions.Maximize] = Pane(0, 0, Width, Height),
        // 往左上、右下撑开的两个角（mac arrow.up.left.and.arrow.down.right.rectangle）
        [WindowLayoutActions.AlmostMaximize] = "F1 " + Ring + "M6 8L12 8L6 14ZM18 16L12 16L18 10Z",
        [WindowLayoutActions.Center] = Pane(4, 2.5, 6, 5),
        [WindowLayoutActions.Restore] = "\uE7A7",
        // 半边实心 + 往那边的箭头（mac rectangle.lefthalf.inset.filled.arrow.left）
        [WindowLayoutActions.PreviousDisplay] = "F1 " + Frame(8, 14) + Box(11, Top, 3.5, Height, 0.8) + "M1 12L6 8L6 16Z",
        [WindowLayoutActions.NextDisplay] = "F1 " + Frame(2, 14) + Box(9.5, Top, 3.5, Height, 0.8) + "M23 12L18 16L18 8Z",
    };

    /// <summary>这个动作的符号；不是窗口布局的给插件那个。</summary>
    public static string For(string action) => Glyphs.GetValueOrDefault(action, Plugin);

    /// <summary>一圈边框 + 里面实心一块（坐标从能放实心块的那一片的左上角算）。</summary>
    private static string Pane(double x, double y, double width, double height) => "F1 " + Ring + Box(Left + x, Top + y, width, height, 1);

    /// <summary>16 高、1.7 粗的圆角边框。</summary>
    private static string Frame(double x, double width) => Box(x, 4, width, 16, 3) + Box(x + 1.7, 5.7, width - 3.4, 12.6, 1.4, hole: true);

    /// <summary>一个圆角矩形；hole 反着画（非零填充里是挖掉的）。</summary>
    private static string Box(double x, double y, double width, double height, double radius, bool hole = false)
    {
        var (right, bottom) = (x + width, y + height);
        var clockwise = new[]
        {
            (x + radius, y), (right - radius, y), (right, y), (right, y + radius), (right, bottom - radius), (right, bottom), (right - radius, bottom),
            (x + radius, bottom), (x, bottom), (x, bottom - radius), (x, y + radius), (x, y), (x + radius, y),
        };
        var points = (hole ? Enumerable.Reverse(clockwise) : clockwise).Select(point => Number(point.Item1) + " " + Number(point.Item2)).ToArray();
        // 起点之后每条边是「直线到边的尽头、角上一段二次曲线（控制点是直角的顶点）」；反着走时先拐角再走边
        var path = "M" + points[0];
        for (var index = 1; index < points.Length; index += 3)
        {
            path += hole
                ? $"Q{points[index]} {points[index + 1]}L{points[index + 2]}"
                : $"L{points[index]}Q{points[index + 1]} {points[index + 2]}";
        }

        return path + "Z";
    }

    private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
