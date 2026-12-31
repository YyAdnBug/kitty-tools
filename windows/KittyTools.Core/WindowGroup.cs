// 按住 Ctrl 点几扇窗口、松开一起截（PLAN-v63，mac ffe360b4 WindowShot.swift 的 covered / fits、ScreenCapture.screenCovers；纯函数，配单测）。
namespace KittyTools.Core;

public static class WindowGroup
{
    /// <summary>窗口的影子往外多宽（DIP，mac WindowShot.margins）：冻结帧里挡着的窗口那一圈是它投下的影子，只换窗口那一块的话影子会留在图上。</summary>
    public const double ShadowTop = 30, ShadowSide = 48, ShadowBottom = 64;

    /// <summary>
    /// 排在 index 那扇前面、属于别的进程的窗口盖住它的几块（像素，相对那扇窗口的左上角）。windows 从前到后，owners 和它一一对应（0 = 不知道）；
    /// 同一个进程的（工具提示、弹出菜单）不算，不知道归谁的也不算。
    /// </summary>
    public static List<RectD> Covered(int index, IReadOnlyList<RectD> windows, IReadOnlyList<uint> owners, double scale)
    {
        var result = new List<RectD>();
        if (index < 0 || index >= windows.Count || index >= owners.Count || owners[index] == 0)
        {
            return result;
        }

        var window = windows[index];
        for (var front = 0; front < index; front++)
        {
            if (owners[front] == 0 || owners[front] == owners[index])
            {
                continue;
            }

            var shade = windows[front];
            var left = Math.Max(shade.X - ShadowSide * scale, window.X);
            var top = Math.Max(shade.Y - ShadowTop * scale, window.Y);
            var right = Math.Min(shade.Right + ShadowSide * scale, window.Right);
            var bottom = Math.Min(shade.Bottom + ShadowBottom * scale, window.Bottom);
            if (right > left && bottom > top)
            {
                result.Add(new RectD(left - window.X, top - window.Y, right - left, bottom - top));
            }
        }

        return result;
    }

    /// <summary>几扇窗口的外框：选区就是它。</summary>
    public static RectD Union(IReadOnlyList<RectD> windows)
        => RectD.FromLtrb(
            windows.Min(rect => rect.X), windows.Min(rect => rect.Y), windows.Max(rect => rect.Right), windows.Max(rect => rect.Bottom));

    /// <summary>盖住整块屏的窗口：单独看一小张是不是透明的（语音输入、自动化工具每块屏铺一扇），不然单击只选得中整块屏。</summary>
    public static bool CoversAScreen(RectD window, IEnumerable<RectD> screens)
        => screens.Any(screen => window.X <= screen.X && window.Y <= screen.Y && window.Right >= screen.Right && window.Bottom >= screen.Bottom);

    /// <summary>
    /// 单独截的这张（缩成 16 × 16 的 alpha，256 格）像不像一扇窗口：有东西的格子过半，且每一行、每一列都有。几乎全透明的（受保护的内容、
    /// 透明悬浮窗）、一边整条空着的不像；圆角、弹出框的箭头、半透明的侧栏都算像。
    /// </summary>
    public static bool Fits(IReadOnlyList<byte> alpha)
    {
        const int side = 16;
        var solid = Enumerable.Range(0, side * side).Where(index => alpha[index] > 24).ToList();
        return solid.Count * 2 >= side * side && solid.Select(index => index % side).Distinct().Count() == side &&
               solid.Select(index => index / side).Distinct().Count() == side;
    }

    /// <summary>
    /// 一张 BGRA 图按面积平均缩成 16 × 16 的 alpha（弹出框的小箭头只占一格的一部分，只取格子中心那一点会漏掉）。
    /// ponytail: 大图每格最多抽 32 × 32 个点来平均，整屏那么大也只看二十几万个点。
    /// </summary>
    public static byte[] AlphaGrid(ReadOnlySpan<byte> bgra, int width, int height)
    {
        const int side = 16;
        var grid = new byte[side * side];
        for (var row = 0; row < side; row++)
        {
            for (var column = 0; column < side; column++)
            {
                var (left, right) = (column * width / side, Math.Max(column * width / side + 1, (column + 1) * width / side));
                var (top, bottom) = (row * height / side, Math.Max(row * height / side + 1, (row + 1) * height / side));
                var (stepX, stepY) = (Math.Max(1, (right - left) / 32), Math.Max(1, (bottom - top) / 32));
                long sum = 0;
                var count = 0;
                for (var y = top; y < bottom && y < height; y += stepY)
                {
                    for (var x = left; x < right && x < width; x += stepX)
                    {
                        sum += bgra[(y * width + x) * 4 + 3];
                        count++;
                    }
                }

                grid[row * side + column] = count == 0 ? (byte)0 : (byte)(sum / count);
            }
        }

        return grid;
    }
}
