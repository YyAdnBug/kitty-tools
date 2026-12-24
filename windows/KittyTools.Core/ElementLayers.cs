// 截图框选时悬停识别窗口里的元素（PLAN-v20 E1，照 mac Screenshot/ElementFinder.swift 的 layers / step，纯函数配单测）：
// 指针下面一层套一层的元素（按钮在列表里、列表在侧栏里、侧栏在窗口里），从最小的到整扇窗口排好；滚轮往上大一层、往下小一层，
// 最大到整扇窗口。只留：在窗口里面（夹进窗口）、不太小（宽高都至少 MinSide 像素）、和上一层不是几乎一样大（差不到 Merge 像素的当一层）。
// 坐标是物理像素（UIA 的 BoundingRectangle 就是屏幕物理像素，本 App 是按显示器 DPI 感知的）。
namespace KittyTools.Core;

public static class ElementLayers
{
    /// <summary>
    /// 一层的下限（DIP，PLAN-v26 S6，同 mac 0.10.0 239243d6 A1）：宽或高不到 16、或长边不到 20 的不算——文件名框 122×18、开关 36×16 算一层，
    /// 16×16 的图标不单算。按屏幕缩放换成像素。
    /// </summary>
    public const double MinShortSide = 16;

    public const double MinLongSide = 20;

    /// <summary>四条边都差不到这么多像素的两层当一层（嵌套的容器常常一样大）。</summary>
    public const int Merge = 4;

    /// <summary>
    /// 指针 (x, y) 下面的各层：从最小的元素到整扇窗口（window 永远是最后一层）。elements 是这扇窗口里元素的框（不用排序、可以有窗口外的）。
    /// 指针不在窗口里时只有窗口那一层。
    /// </summary>
    public static List<(int Left, int Top, int Right, int Bottom)> At(
        int x, int y, (int Left, int Top, int Right, int Bottom) window, IEnumerable<(int Left, int Top, int Right, int Bottom)> elements,
        double scale = 1)
    {
        var shortest = MinShortSide * scale;
        var longest = MinLongSide * scale;
        var layers = new List<(int Left, int Top, int Right, int Bottom)>();
        if (x < window.Left || x >= window.Right || y < window.Top || y >= window.Bottom)
        {
            return new List<(int, int, int, int)> { window };
        }

        foreach (var element in elements)
        {
            var clipped = (
                Left: Math.Max(element.Left, window.Left), Top: Math.Max(element.Top, window.Top),
                Right: Math.Min(element.Right, window.Right), Bottom: Math.Min(element.Bottom, window.Bottom));
            var width = clipped.Right - clipped.Left;
            var height = clipped.Bottom - clipped.Top;
            if (Math.Min(width, height) < shortest || Math.Max(width, height) < longest)
            {
                continue;
            }

            if (x >= clipped.Left && x < clipped.Right && y >= clipped.Top && y < clipped.Bottom)
            {
                layers.Add(clipped);
            }
        }

        layers.Add(window);
        layers = layers
            .OrderBy(rect => (long)(rect.Right - rect.Left) * (rect.Bottom - rect.Top))
            .ThenBy(rect => rect == window ? 1 : 0)
            .ToList();
        var merged = new List<(int Left, int Top, int Right, int Bottom)>();
        foreach (var layer in layers)
        {
            if (merged.Count > 0 && Same(merged[^1], layer))
            {
                // 一样大的两层留大的那个（窗口那层最后进来，总留下）
                merged[^1] = layer;
                continue;
            }

            merged.Add(layer);
        }

        return merged;
    }

    /// <summary>触控板攒够这么多才算一步（mac 24 点，换成滚轮的单位：一格 120 = 100 点）。</summary>
    private const int TouchpadStep = 29;

    /// <summary>
    /// 滚轮 / 触控板的一下算几步（mac ElementFinder.step）：滚轮一格（120 的倍数）一步；触控板一小点一小点来，攒够 TouchpadStep 才一步。
    /// 返回这次几步（1 往上、-1 往下、0 不动）和剩下攒着的量。
    /// </summary>
    public static (int Step, int Pending) Wheel(int delta, int pending)
    {
        if (delta % 120 == 0)
        {
            return (Math.Sign(delta), 0);
        }

        var total = pending + delta;
        return Math.Abs(total) < TouchpadStep ? (0, total) : (Math.Sign(total), 0);
    }

    /// <summary>换层（滚轮往上 delta = +1 大一层、往下 -1 小一层）：夹在 0 到最外层之间。</summary>
    public static int Step(int current, int delta, int count) => Math.Clamp(current + delta, 0, Math.Max(count - 1, 0));

    private static bool Same((int Left, int Top, int Right, int Bottom) a, (int Left, int Top, int Right, int Bottom) b)
        => Math.Abs(a.Left - b.Left) < Merge && Math.Abs(a.Top - b.Top) < Merge &&
           Math.Abs(a.Right - b.Right) < Merge && Math.Abs(a.Bottom - b.Bottom) < Merge;
}
