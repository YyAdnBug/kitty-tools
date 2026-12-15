// 屏上逐帧自检（MotionScreenProbe）量帧的那一半：每帧的外框、亮度、和最后一帧差多少、内容错开几像素，再把帧按时间拼成一张图。
// 错开几像素：最后一帧外框里（往里收 34）亮度变化大的点（文字、分隔线的边）当样本，每帧在 ±32 里上下、左右各找一个让样本对得最齐的偏移；
// 窗口底（亚克力）是平的、不进样本，所以量的是里面的内容，不是窗口。
using System.Globalization;

namespace KittyTools;

internal static partial class MotionScreenProbe
{
    private const double SheetFromMs = -20;
    private const int MaxSheetFrames = 42;
    private const int Reach = 32;
    private const int Inset = 34;

    private static async Task AnalyzeAsync(string name, List<ScreenStrip.Frame> frames, double at, int width, int height)
    {
        Report.Append($"## {name}\n\n");
        if (frames.Count == 0)
        {
            Report.Append("没抓到帧。\n\n");
            Summary.Append($"| {name} | 0 | — | — | — | — | — |\n");
            return;
        }

        var lumas = frames.Select(frame => Luma(frame.Pixels)).ToList();
        var final = lumas[^1];
        var first = lumas[0];
        // 差只在变过的那一块里算（哪一帧和最后一帧差过 12 的点的范围，放大 8）：卡片上的选中圈这种小地方，整块平均下来看不出动没动
        var region = ChangedRegion(lumas, width, height);
        var finalBox = Box(frames[^1].Pixels, width, height);
        var samples = EdgeSamples(final, width, height, finalBox);
        var rows = new List<(double Ms, string Box, double Light, double Diff, int Dy, double DyRes, int Dx, double DxRes)>();
        double? start = null;
        var lastMoving = -1;
        for (var index = 0; index < frames.Count; index++)
        {
            var ms = frames[index].Ms - at;
            var diff = MeanDiff(lumas[index], final, width, region);
            if (start is null && MeanDiff(lumas[index], first, width, region) > 1.0)
            {
                start = ms;
            }

            if (diff > 1.0)
            {
                lastMoving = index;
            }

            var box = Box(frames[index].Pixels, width, height);
            var light = MeanLight(frames[index].Pixels, width, box);
            var (dy, dyRes) = diff > 0.5 ? BestShift(lumas[index], final, width, height, samples, vertical: true) : (0, 0);
            var (dx, dxRes) = diff > 0.5 ? BestShift(lumas[index], final, width, height, samples, vertical: false) : (0, 0);
            rows.Add((ms, box is { } b ? $"{b.Left},{b.Top},{b.Right},{b.Bottom}" : "—", light, diff, dy, dyRes, dx, dxRes));
        }

        var settled = lastMoving + 1 < frames.Count ? frames[lastMoving + 1].Ms - at : (double?)null;
        var moved = rows.Where(row => row.Ms >= -1).ToList();
        string Range(Func<(double Ms, string Box, double Light, double Diff, int Dy, double DyRes, int Dx, double DxRes), int> pick)
            => moved.Count == 0 ? "—" : $"{moved.Min(pick)}…{moved.Max(pick)}";

        var lit = moved.Where(row => row.Box != "—").ToList();
        Summary.Append($"| {name} | {frames.Count} | {(start is { } s && settled is { } e ? (e - s).ToString("0", CultureInfo.InvariantCulture) : "—")} | " +
                       $"{(settled is { } done ? done.ToString("0", CultureInfo.InvariantCulture) : "没停稳")} | {Range(row => row.Dy)} | {Range(row => row.Dx)} | " +
                       $"{(lit.Count == 0 ? "—" : $"{lit.Min(row => row.Light):0} / {lit.Max(row => row.Light):0}")} |\n");

        // 拼图：事件前一帧起到停稳后 50 ms（最多 MaxSheetFrames 帧），最后一帧总带上
        var until = (settled ?? double.MaxValue) + 50;
        var picked = Enumerable.Range(0, frames.Count)
            .Where(index => frames[index].Ms - at >= SheetFromMs && frames[index].Ms - at <= until)
            .Take(MaxSheetFrames).ToList();
        if (picked.Count == 0 || picked[^1] != frames.Count - 1)
        {
            picked.Add(frames.Count - 1);
        }

        var factor = Math.Max(1, (int)Math.Ceiling(width / 900.0));
        var (smallWidth, smallHeight) = (width / factor, height / factor);
        var columns = smallWidth <= 450 ? 6 : smallWidth <= 900 ? 3 : 2;
        var sheet = picked.Select(index => new ScreenStrip.Frame(frames[index].Ms, Shrink(frames[index].Pixels, width, height, factor))).ToList();
        await ScreenStrip.SaveSheetAsync(Path.Combine(_directory, name + ".png"), sheet, smallWidth, smallHeight, columns);

        Report.Append($"{frames.Count} 帧；图 {name}.png 是第 {string.Join(" ", picked.Select(index => index.ToString(CultureInfo.InvariantCulture)))} 帧" +
                      $"（缩到 1/{factor}，每行 {columns} 张）；动起来在 {(start is { } st ? st.ToString("0", CultureInfo.InvariantCulture) : "—")} ms，" +
                      $"停稳在 {(settled is { } fin ? fin.ToString("0", CultureInfo.InvariantCulture) : "—")} ms；对齐样本 {samples.Count} 个；差在 {region.Left},{region.Top},{region.Right},{region.Bottom} 里算\n\n");
        Report.Append("| # | ms | 外框 | 亮 | 差 | dy | dx |\n|---|---|---|---|---|---|---|\n");
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            Report.Append(CultureInfo.InvariantCulture, $"| {index} | {row.Ms:0} | {row.Box} | {row.Light:0} | {row.Diff:0.0} | ")
                .Append(row.Diff > 0.5 ? $"{row.Dy} ({row.DyRes:0})" : "·").Append(" | ")
                .Append(row.Diff > 0.5 ? $"{row.Dx} ({row.DxRes:0})" : "·").Append(" |\n");
        }

        Report.Append('\n');
    }

    private static byte[] Luma(byte[] bgra)
    {
        var luma = new byte[bgra.Length / 4];
        for (var index = 0; index < luma.Length; index++)
        {
            var offset = index * 4;
            luma[index] = (byte)((bgra[offset + 2] * 77 + bgra[offset + 1] * 150 + bgra[offset] * 29) >> 8);
        }

        return luma;
    }

    /// <summary>和底板颜色差得多的像素的范围（隔一个点看一个）；整块都是底板时是 null。</summary>
    private static (int Left, int Top, int Right, int Bottom)? Box(byte[] bgra, int width, int height)
    {
        int left = width, top = height, right = -1, bottom = -1;
        for (var y = 0; y < height; y += 2)
        {
            for (var x = 0; x < width; x += 2)
            {
                var index = (y * width + x) * 4;
                if (Math.Abs(bgra[index + 2] - Ground.R) + Math.Abs(bgra[index + 1] - Ground.G) + Math.Abs(bgra[index] - Ground.B) <= 24)
                {
                    continue;
                }

                (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
            }
        }

        return right < 0 ? null : (left, top, right, bottom);
    }

    private static double MeanLight(byte[] bgra, int width, (int Left, int Top, int Right, int Bottom)? box)
    {
        if (box is not { } b)
        {
            return 0;
        }

        double sum = 0;
        var count = 0;
        for (var y = b.Top; y <= b.Bottom; y += 2)
        {
            for (var x = b.Left; x <= b.Right; x += 2)
            {
                var index = (y * width + x) * 4;
                sum += 0.299 * bgra[index + 2] + 0.587 * bgra[index + 1] + 0.114 * bgra[index];
                count++;
            }
        }

        return count == 0 ? 0 : sum / count;
    }

    /// <summary>哪一帧和最后一帧差过 12 的点（隔 4 个看一个）的范围，四周放大 8；都没差过时是整块。</summary>
    private static (int Left, int Top, int Right, int Bottom) ChangedRegion(List<byte[]> lumas, int width, int height)
    {
        var final = lumas[^1];
        int left = width, top = height, right = -1, bottom = -1;
        foreach (var luma in lumas)
        {
            for (var y = 0; y < height; y += 4)
            {
                for (var x = 0; x < width; x += 4)
                {
                    var index = y * width + x;
                    if (Math.Abs(luma[index] - final[index]) > 12)
                    {
                        (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
                    }
                }
            }
        }

        return right < 0
            ? (0, 0, width - 1, height - 1)
            : (Math.Max(0, left - 8), Math.Max(0, top - 8), Math.Min(width - 1, right + 8), Math.Min(height - 1, bottom + 8));
    }

    private static double MeanDiff(byte[] a, byte[] b, int width, (int Left, int Top, int Right, int Bottom) region)
    {
        long sum = 0;
        var count = 0;
        for (var y = region.Top; y <= region.Bottom; y += 2)
        {
            for (var x = region.Left; x <= region.Right; x += 2)
            {
                var index = y * width + x;
                sum += Math.Abs(a[index] - b[index]);
                count++;
            }
        }

        return count == 0 ? 0 : sum / (double)count;
    }

    /// <summary>最后一帧外框里（往里收 Inset）亮度变化大的点；太多时隔着取，最多约 24000 个。</summary>
    private static List<int> EdgeSamples(byte[] luma, int width, int height, (int Left, int Top, int Right, int Bottom)? box)
    {
        var samples = new List<int>();
        if (box is not { } b)
        {
            return samples;
        }

        var (left, top) = (Math.Max(b.Left + Inset, Reach + 1), Math.Max(b.Top + Inset, Reach + 1));
        var (right, bottom) = (Math.Min(b.Right - Inset, width - Reach - 2), Math.Min(b.Bottom - Inset, height - Reach - 2));
        for (var y = top; y <= bottom; y += 2)
        {
            for (var x = left; x <= right; x += 2)
            {
                var index = y * width + x;
                if (Math.Abs(luma[index] - luma[index - 1]) + Math.Abs(luma[index] - luma[index - width]) > 40)
                {
                    samples.Add(index);
                }
            }
        }

        if (samples.Count > 24000)
        {
            var stride = samples.Count / 24000 + 1;
            samples = samples.Where((_, position) => position % stride == 0).ToList();
        }

        return samples;
    }

    /// <summary>这一帧的内容相对最后一帧错开多少（负 = 偏上 / 偏左）和那时的平均差。</summary>
    private static (int Shift, double Residual) BestShift(byte[] frame, byte[] final, int width, int height, List<int> samples, bool vertical)
    {
        if (samples.Count == 0)
        {
            return (0, 0);
        }

        var best = (Shift: 0, Residual: double.MaxValue);
        for (var shift = -Reach; shift <= Reach; shift++)
        {
            var step = vertical ? shift * width : shift;
            long sum = 0;
            foreach (var index in samples)
            {
                sum += Math.Abs(final[index] - frame[index + step]);
            }

            var residual = sum / (double)samples.Count;
            if (residual < best.Residual - 0.01 || (Math.Abs(residual - best.Residual) <= 0.01 && Math.Abs(shift) < Math.Abs(best.Shift)))
            {
                best = (shift, residual);
            }
        }

        return best;
    }

    /// <summary>按 factor × factor 求平均缩小（拼图用）。</summary>
    private static byte[] Shrink(byte[] bgra, int width, int height, int factor)
    {
        if (factor <= 1)
        {
            return bgra;
        }

        var (smallWidth, smallHeight) = (width / factor, height / factor);
        var small = new byte[smallWidth * smallHeight * 4];
        var area = factor * factor;
        for (var y = 0; y < smallHeight; y++)
        {
            for (var x = 0; x < smallWidth; x++)
            {
                int b = 0, g = 0, r = 0;
                for (var dy = 0; dy < factor; dy++)
                {
                    var row = ((y * factor + dy) * width + x * factor) * 4;
                    for (var dx = 0; dx < factor; dx++)
                    {
                        b += bgra[row + dx * 4];
                        g += bgra[row + dx * 4 + 1];
                        r += bgra[row + dx * 4 + 2];
                    }
                }

                var index = (y * smallWidth + x) * 4;
                (small[index], small[index + 1], small[index + 2], small[index + 3]) = ((byte)(b / area), (byte)(g / area), (byte)(r / area), 255);
            }
        }

        return small;
    }
}
