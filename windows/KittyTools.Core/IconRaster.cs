// 小图标的光栅化（PLAN-v40 C2 C3）：单色托盘图标和各种角标（PLAN-v54，mac StatusItem 的 StatusIcon、BadgeDot）、托盘菜单项前面家族色的符号
// （mac 菜单项的 SF 符号）。Win32 的托盘图标和菜单只认位图，这里把功能图标的路径数据（FeatureIcons，24 格）、圆点算成每个像素的覆盖度
// （每像素 4×4 采样，抗锯齿），再按覆盖度把一种颜色叠到 BGRA 上。GDI 的 FillPath 不抗锯齿，所以自己算；Segoe 字形和数字由 App 用 GDI 画字
// 拿到覆盖度（Shell/MenuBitmaps.cs）。纯函数，配单测 PlanV40Tests。
namespace KittyTools.Core;

public static class IconRaster
{
    /// <summary>每像素每边的采样数（4×4 = 16 级覆盖度）。</summary>
    private const int Samples = 4;

    /// <summary>
    /// 路径数据铺满 size×size 时每个像素的覆盖度（0–255，行优先、从上往下）。viewBox：路径的坐标是几格（功能图标 24）；
    /// inset：四边各留几个像素（菜单项的符号不顶边）。没写 Z 的子路径填充时照样当成闭合（同 SVG）。
    /// </summary>
    public static byte[] Path(PathDataResult path, int size, double viewBox = 24, double inset = 0)
        => Placed(path, size, inset, inset, (size - inset * 2) / viewBox);

    /// <summary>
    /// 路径数据放在 (left, top)、每格 scale 个像素时每个像素的覆盖度：托盘图标右下角角标里的两竖、举手（PLAN-v54）。
    /// </summary>
    public static byte[] Placed(PathDataResult path, int size, double left, double top, double scale)
    {
        var edges = new List<(double X1, double Y1, double X2, double Y2)>();
        foreach (var figure in path.Figures)
        {
            (double X, double Y) Map(double x, double y) => (left + x * scale, top + y * scale);
            var start = Map(figure.StartX, figure.StartY);
            var current = start;
            void To((double X, double Y) next)
            {
                edges.Add((current.X, current.Y, next.X, next.Y));
                current = next;
            }

            foreach (var segment in figure.Segments)
            {
                switch (segment.Command)
                {
                    case PathCommand.Line:
                        To(Map(segment.X1, segment.Y1));
                        break;
                    case PathCommand.Quadratic:
                    {
                        var from = current;
                        var control = Map(segment.X1, segment.Y1);
                        var end = Map(segment.X2, segment.Y2);
                        for (var step = 1; step <= 8; step++)
                        {
                            var t = step / 8.0;
                            var u = 1 - t;
                            To((u * u * from.X + 2 * u * t * control.X + t * t * end.X, u * u * from.Y + 2 * u * t * control.Y + t * t * end.Y));
                        }

                        break;
                    }

                    default:
                    {
                        var from = current;
                        var first = Map(segment.X1, segment.Y1);
                        var second = Map(segment.X2, segment.Y2);
                        var end = Map(segment.X3, segment.Y3);
                        for (var step = 1; step <= 12; step++)
                        {
                            var t = step / 12.0;
                            var u = 1 - t;
                            To((
                                u * u * u * from.X + 3 * u * u * t * first.X + 3 * u * t * t * second.X + t * t * t * end.X,
                                u * u * u * from.Y + 3 * u * u * t * first.Y + 3 * u * t * t * second.Y + t * t * t * end.Y));
                        }

                        break;
                    }
                }
            }

            if (current != start)
            {
                To(start);
            }
        }

        return Cover(size, (x, y) =>
        {
            var winding = Winding(edges, x, y);
            return path.NonZero ? winding != 0 : winding % 2 != 0;
        });
    }

    /// <summary>圆点（圆心、半径都按像素）每个像素的覆盖度。</summary>
    public static byte[] Disc(int size, double centerX, double centerY, double radius)
        => Cover(size, (x, y) => (x - centerX) * (x - centerX) + (y - centerY) * (y - centerY) <= radius * radius);

    /// <summary>
    /// 按覆盖度把一种颜色「盖在上面」叠到 BGRA（行优先、每像素 4 字节）上。premultiplied：BGRA 是不是预乘过的
    /// （菜单项的位图是预乘的；托盘图标、.ico 的颜色位图是直通 alpha）。
    /// </summary>
    public static void Over(Span<byte> bgra, ReadOnlySpan<byte> coverage, byte r, byte g, byte b, bool premultiplied)
    {
        for (var index = 0; index < coverage.Length && index * 4 + 3 < bgra.Length; index++)
        {
            var source = coverage[index] / 255.0;
            if (source <= 0)
            {
                continue;
            }

            var pixel = bgra.Slice(index * 4, 4);
            var destination = pixel[3] / 255.0;
            var alpha = source + destination * (1 - source);
            if (premultiplied)
            {
                pixel[0] = Clamp(b * source + pixel[0] * (1 - source));
                pixel[1] = Clamp(g * source + pixel[1] * (1 - source));
                pixel[2] = Clamp(r * source + pixel[2] * (1 - source));
            }
            else
            {
                pixel[0] = Clamp((b * source + pixel[0] * destination * (1 - source)) / alpha);
                pixel[1] = Clamp((g * source + pixel[1] * destination * (1 - source)) / alpha);
                pixel[2] = Clamp((r * source + pixel[2] * destination * (1 - source)) / alpha);
            }

            pixel[3] = Clamp(alpha * 255);
        }
    }

    /// <summary>
    /// 按覆盖度挖掉（直通 alpha 的 BGRA：只减 alpha，颜色不动）：托盘图标的角标先挖一圈缝，和底下的图隔开（PLAN-v54）。
    /// </summary>
    public static void Erase(Span<byte> bgra, ReadOnlySpan<byte> coverage)
    {
        for (var index = 0; index < coverage.Length && index * 4 + 3 < bgra.Length; index++)
        {
            bgra[index * 4 + 3] = Clamp(bgra[index * 4 + 3] * (1 - coverage[index] / 255.0));
        }
    }

    /// <summary>
    /// 一张 size×size 的 BGRA（直通 alpha）绕正中缩到 scale（≤ 1）、整张透明度乘 opacity：托盘图标「呼吸」「弹一下」的一帧（PLAN-v74）。
    /// 双线性取样，颜色按 alpha 加权（不然透明处的黑会渗进边上）。
    /// </summary>
    public static byte[] Frame(ReadOnlySpan<byte> bgra, int size, double scale, double opacity)
    {
        var result = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var sourceX = ((x + 0.5 - (size / 2.0)) / scale) + (size / 2.0) - 0.5;
                var sourceY = ((y + 0.5 - (size / 2.0)) / scale) + (size / 2.0) - 0.5;
                var (left, top) = ((int)Math.Floor(sourceX), (int)Math.Floor(sourceY));
                double blue = 0, green = 0, red = 0, alpha = 0;
                for (var corner = 0; corner < 4; corner++)
                {
                    var (column, row) = (left + (corner & 1), top + (corner >> 1));
                    if (column < 0 || row < 0 || column >= size || row >= size)
                    {
                        continue;
                    }

                    var pixel = bgra.Slice(((row * size) + column) * 4, 4);
                    var weight = (1 - Math.Abs(sourceX - column)) * (1 - Math.Abs(sourceY - row)) * pixel[3];
                    blue += pixel[0] * weight;
                    green += pixel[1] * weight;
                    red += pixel[2] * weight;
                    alpha += weight;
                }

                if (alpha <= 0)
                {
                    continue;
                }

                var target = result.AsSpan(((y * size) + x) * 4, 4);
                target[0] = Clamp(blue / alpha);
                target[1] = Clamp(green / alpha);
                target[2] = Clamp(red / alpha);
                target[3] = Clamp(alpha * opacity);
            }
        }

        return result;
    }

    private static byte Clamp(double value) => (byte)Math.Clamp(Math.Round(value), 0, 255);

    /// <summary>每个像素 4×4 个采样点落在里面的比例。</summary>
    private static byte[] Cover(int size, Func<double, double, bool> inside)
    {
        var result = new byte[size * size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var hits = 0;
                for (var sy = 0; sy < Samples; sy++)
                {
                    for (var sx = 0; sx < Samples; sx++)
                    {
                        if (inside(x + (sx + 0.5) / Samples, y + (sy + 0.5) / Samples))
                        {
                            hits++;
                        }
                    }
                }

                result[y * size + x] = (byte)(hits * 255 / (Samples * Samples));
            }
        }

        return result;
    }

    /// <summary>点相对一圈边的环绕数（向上穿过、点在边左边 +1；向下穿过、在右边 −1）。</summary>
    private static int Winding(List<(double X1, double Y1, double X2, double Y2)> edges, double x, double y)
    {
        var winding = 0;
        foreach (var (x1, y1, x2, y2) in edges)
        {
            var side = (x2 - x1) * (y - y1) - (x - x1) * (y2 - y1);
            if (y1 <= y)
            {
                if (y2 > y && side > 0)
                {
                    winding++;
                }
            }
            else if (y2 <= y && side < 0)
            {
                winding--;
            }
        }

        return winding;
    }
}
