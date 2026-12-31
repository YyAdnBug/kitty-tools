// 荧光笔贴着字行画（PLAN-v63，mac 14def841 Screenshot/TextRow.swift）：鼠标那一处附近的一条图，看哪几行像素上有字，给出这行字的中线和高度。
// 只看像素、不识字：鼠标每动一下都要问一次。底色取这一条里最多的那种亮度，和它差得多的算墨；一整列几乎都是墨的（卡片的边、分栏线、
// 另一种底色）不算字。认不出（照片、花底、字太大）就是 null，荧光笔照旧按三档的高画。坐标是图里的物理像素，Height 是 DIP。
namespace KittyTools.Core;

/// <summary>MidY：这一行的中线（像素）；Height：荧光笔该多高（DIP，字的上下沿各留 2）。</summary>
public readonly record struct TextRow(double MidY, double Height)
{
    /// <summary>左右各看多远、上下各看多远（DIP）。</summary>
    private const double ReachX = 110, ReachY = 44;

    /// <summary>
    /// point（像素）那一处的字行；image 是 BGRA、一行 width × 4 字节，scale 是一个 DIP 几个像素。
    /// ponytail: 只比亮度：和底色亮度一样、只有色相不同的字认不出；要认就按三个通道分别比（同 mac）。
    /// </summary>
    public static TextRow? At(PointD point, ReadOnlySpan<byte> image, int width, int height, double scale)
    {
        var left = Math.Max(0, (int)Math.Floor(point.X - ReachX * scale));
        var top = Math.Max(0, (int)Math.Floor(point.Y - ReachY * scale));
        var right = Math.Min(width, (int)Math.Ceiling(point.X + ReachX * scale));
        var bottom = Math.Min(height, (int)Math.Ceiling(point.Y + ReachY * scale));
        var (across, down) = (right - left, bottom - top);
        if (across < 8 || down < 8 || point.X < left || point.X >= right || point.Y < top || point.Y >= bottom)
        {
            return null;
        }

        var gray = new byte[across * down];
        for (var y = 0; y < down; y++)
        {
            var line = image.Slice(((top + y) * width + left) * 4, across * 4);
            for (var x = 0; x < across; x++)
            {
                gray[y * across + x] = (byte)((line[x * 4] * 29 + line[x * 4 + 1] * 150 + line[x * 4 + 2] * 77) >> 8);
            }
        }

        if (Run(gray, across, down, (int)(point.Y - top), scale, top > 0, bottom < height) is not { } run)
        {
            return null;
        }

        return new TextRow(top + (run.From + run.To) / 2.0, Math.Round((run.To - run.From) / scale + 4, MidpointRounding.AwayFromZero));
    }

    /// <summary>
    /// 有墨的连续几行 [From, To)，离 row 最近的那一段；openTop / openBottom：这一条的上 / 下边不是图的边，碰到它的那段没看全、不算。
    /// </summary>
    private static (int From, int To)? Run(byte[] gray, int width, int height, int row, double scale, bool openTop, bool openBottom)
    {
        var histogram = new int[32];
        foreach (var value in gray)
        {
            histogram[value >> 3]++;
        }

        var paper = Array.IndexOf(histogram, histogram.Max()) * 8 + 4;
        // 底色不到三成：花底、照片，认不准
        if (histogram[paper / 8] * 10 < gray.Length * 3)
        {
            return null;
        }

        var columns = new int[width];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (Math.Abs(gray[y * width + x] - paper) > 48)
                {
                    columns[x]++;
                }
            }
        }

        // 隔不到 1 DIP 的缝（i 的点、横笔之间）连成一段
        var gap = (int)Math.Ceiling(scale);
        var runs = new List<(int From, int To)>();
        for (var y = 0; y < height; y++)
        {
            // 够两个像素就算这一行有墨
            var ink = 0;
            for (var x = 0; x < width && ink < 2; x++)
            {
                if (columns[x] * 10 < height * 8 && Math.Abs(gray[y * width + x] - paper) > 48)
                {
                    ink++;
                }
            }

            if (ink < 2)
            {
                continue;
            }

            if (runs.Count > 0 && y - runs[^1].To < gap)
            {
                runs[^1] = (runs[^1].From, y + 1);
            }
            else
            {
                runs.Add((y, y + 1));
            }
        }

        if (runs.Count == 0)
        {
            return null;
        }

        int Away((int From, int To) run) => row >= run.From && row < run.To ? 0 : Math.Min(Math.Abs(run.From - row), Math.Abs(run.To - 1 - row));
        var nearest = runs.MinBy(Away);
        return Away(nearest) <= 6 * scale && (nearest.To - nearest.From) / scale is >= 6 and <= 60 &&
               !(openTop && nearest.From == 0) && !(openBottom && nearest.To == height)
            ? nearest : null;
    }

    /// <summary>
    /// 从 start 拖到 end 的那条荧光笔：横着贴在这一行上，高度跟着字。拖得离开这一行太远（要斜着画、竖着画）是 null，照旧画。
    /// area 是选区，unit 是一个 DIP 几个像素。
    /// </summary>
    public Annotation? Mark(PointD start, PointD end, AnnotationStyle style, RectD area, double unit)
    {
        if (Math.Abs(end.Y - MidY) > Math.Max(Height * unit, Math.Abs(end.X - start.X) / 2))
        {
            return null;
        }

        var y = Math.Clamp(MidY, area.Y, area.Bottom);
        return new Annotation
        {
            Kind = AnnotationKind.Highlighter,
            Style = style with { Width = Height },
            From = new PointD(Math.Clamp(start.X, area.X, area.Right), y),
            To = new PointD(Math.Clamp(end.X, area.X, area.Right), y),
        };
    }
}
