// 录屏时在画面上画的纯规则（PLAN-v66，照 mac Screenshot/RecordPen.swift；期望值照 mac RecordPenTests）：画笔 / 箭头 / 矩形从经过的点变成什么形状、
// 松手后留多久再淡掉、一笔伸到哪。样式就是截图标注那个工具上次的样式（AnnotationStyle.Remembered），几何也用标注的（Annotation）。
// 屏上一笔切成一格一格的小窗口（App 的 Recording/RecordPen.cs）：画的时候只重画变了的那几格，所以这里还要答「这一笔碰没碰到这一格」。
// 坐标是屏幕物理像素、原点左上；写着 Dip 的乘那块屏的缩放。时刻是毫秒、由调用方给。
namespace KittyTools.Core;

/// <summary>
/// 一笔此刻的样子（不可变：每动一下换一份，录制线程可能正拿着旧的）。Points 是经过的点；Constrained 是按着 Shift；EndedAt 是 0 = 还没松手。
/// </summary>
public sealed record PenMark(
    AnnotationKind Kind, AnnotationStyle Style, IReadOnlyList<PointD> Points, bool Constrained, double Scale, long EndedAt)
{
    /// <summary>线宽（物理像素）。</summary>
    public double Width => Style.LineWidth * Scale;
}

public static class RecordPenRules
{
    /// <summary>控制条上的先后。</summary>
    public static readonly AnnotationKind[] Tools = { AnnotationKind.Pen, AnnotationKind.Arrow, AnnotationKind.Rectangle };

    /// <summary>松手后留多久才开始淡（mac hold 2.5 秒）。</summary>
    public const int HoldMs = 2500;

    /// <summary>颜色底下那圈淡黑：四周各多出多少（DIP）、多不透明（浅底深底上都看得清）。</summary>
    public const double HaloDip = 1;

    public const double HaloAlpha = 0.22;

    /// <summary>屏上一格多大（物理像素）。</summary>
    public const int TilePixels = 256;

    /// <summary>
    /// 画出来的形状：画笔照手走（只点了一下也有，是一个点）；箭头、矩形从第一个点拖到最后一个点，没拖开的（箭头长度 0、矩形宽高都不到 1）是 null。
    /// </summary>
    public static Annotation? Shape(PenMark mark)
    {
        if (mark.Points.Count == 0)
        {
            return null;
        }

        var (first, last) = (mark.Points[0], mark.Points[^1]);
        var shape = Annotation.Drawn(mark.Kind, first, last, mark.Constrained, mark.Style);
        return mark.Kind switch
        {
            AnnotationKind.Pen => shape! with { Points = mark.Points },
            AnnotationKind.Arrow => shape!.From == shape.To ? null : shape,
            AnnotationKind.Rectangle => shape!.Rect.Width > mark.Scale || shape.Rect.Height > mark.Scale ? shape : null,
            _ => null,
        };
    }

    /// <summary>这一笔此刻多不透明：没松手、松手不到 2.5 秒是 1，之后淡掉；淡完了是 null。</summary>
    public static double? AlphaAt(PenMark mark, long now, bool reduced)
        => mark.EndedAt == 0 ? 1 : RecordingOverlay.FadeOut(now - mark.EndedAt - HoldMs, reduced);

    /// <summary>
    /// 从 before（上一次画出来的样子，没有是 null）到 now，屏上哪一块要重画。画笔只有最后那一截会变：加一个点，前一段的收尾从直线换成曲线，
    /// 再往前的不动；箭头、矩形是新旧两个的外框。
    /// </summary>
    public static RectD Changed(PenMark? before, PenMark now)
    {
        if (now.Kind != AnnotationKind.Pen)
        {
            return before is null ? Bounds(now, 0) : Union(Bounds(before, 0), Bounds(now, 0));
        }

        return Bounds(now, before is null ? 0 : Math.Max(0, before.Points.Count - 2));
    }

    /// <summary>这一笔（从第 from 个点起）连淡黑那一圈伸到哪。</summary>
    private static RectD Bounds(PenMark mark, int from)
    {
        if (mark.Points.Count == 0)
        {
            return default;
        }

        var points = mark.Points.Skip(from);
        if (mark.Kind != AnnotationKind.Pen)
        {
            points = Shape(mark) switch
            {
                null => Array.Empty<PointD>(),
                { Kind: AnnotationKind.Arrow } arrow => new[] { arrow.From, arrow.To },
                var box => new[] { new PointD(box.Rect.X, box.Rect.Y), new PointD(box.Rect.Right, box.Rect.Bottom) },
            };
        }

        double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
        foreach (var point in points)
        {
            (left, top) = (Math.Min(left, point.X), Math.Min(top, point.Y));
            (right, bottom) = (Math.Max(right, point.X), Math.Max(bottom, point.Y));
        }

        var reach = Reach(mark);
        return right < left ? default : RectD.FromLtrb(left - reach, top - reach, right + reach, bottom + reach);
    }

    /// <summary>画出来的比经过的点往外多伸多少：半个线宽（箭头是头的半宽）+ 淡黑那一圈 + 抗锯齿的一个像素。</summary>
    private static double Reach(PenMark mark)
        => (mark.Kind == AnnotationKind.Arrow
               ? Math.Max(mark.Width, Annotation.ArrowWing(mark.Points[0], mark.Points[^1], mark.Width))
               : mark.Width / 2) + HaloDip * mark.Scale + 1;

    private static RectD Union(RectD one, RectD other)
        => one.Width <= 0 ? other
            : other.Width <= 0 ? one
            : RectD.FromLtrb(
                Math.Min(one.X, other.X), Math.Min(one.Y, other.Y), Math.Max(one.Right, other.Right), Math.Max(one.Bottom, other.Bottom));

    /// <summary>area 碰到的几格（按屏幕坐标排死的格子，左上角可以是负的）。</summary>
    public static IEnumerable<PixelRect> Tiles(RectD area)
    {
        if (area.Width <= 0 || area.Height <= 0)
        {
            yield break;
        }

        static int First(double at) => (int)Math.Floor(at / TilePixels);
        static int Last(double at) => (int)Math.Ceiling(at / TilePixels) - 1;
        for (var row = First(area.Y); row <= Last(area.Bottom); row++)
        {
            for (var column = First(area.X); column <= Last(area.Right); column++)
            {
                yield return new PixelRect(column * TilePixels, row * TilePixels, TilePixels, TilePixels);
            }
        }
    }

    /// <summary>这一笔画没画到这一格上：矩形的中间、箭头外框里空着的角不用建窗口（宁可多算，不少算）。</summary>
    public static bool Touches(PenMark mark, PixelRect tile)
    {
        if (Shape(mark) is not { } shape)
        {
            return false;
        }

        var reach = Reach(mark);
        if (shape.Kind == AnnotationKind.Rectangle)
        {
            var box = shape.Rect;
            var outside = tile.Right <= box.X - reach || tile.X >= box.Right + reach || tile.Bottom <= box.Y - reach || tile.Y >= box.Bottom + reach;
            var inside = tile.X >= box.X + reach && tile.Right <= box.Right - reach && tile.Y >= box.Y + reach && tile.Bottom <= box.Bottom - reach;
            return !outside && !inside;
        }

        // 格子外接圆够不够得着哪一截线
        var center = new PointD(tile.X + tile.Width / 2.0, tile.Y + tile.Height / 2.0);
        var far = reach + Math.Sqrt((double)tile.Width * tile.Width + (double)tile.Height * tile.Height) / 2;
        if (shape.Kind == AnnotationKind.Arrow)
        {
            return ToSegment(center, shape.From, shape.To) <= far;
        }

        var points = mark.Points;
        if (points.Count == 1)
        {
            return ToSegment(center, points[0], points[0]) <= far;
        }

        for (var index = 1; index < points.Count; index++)
        {
            if (ToSegment(center, points[index - 1], points[index]) <= far)
            {
                return true;
            }
        }

        return false;
    }

    private static double ToSegment(PointD point, PointD from, PointD to)
    {
        var (dx, dy) = (to.X - from.X, to.Y - from.Y);
        var length = dx * dx + dy * dy;
        var t = length <= 0 ? 0 : Math.Clamp(((point.X - from.X) * dx + (point.Y - from.Y) * dy) / length, 0, 1);
        var (x, y) = (point.X - from.X - t * dx, point.Y - from.Y - t * dy);
        return Math.Sqrt(x * x + y * y);
    }
}
