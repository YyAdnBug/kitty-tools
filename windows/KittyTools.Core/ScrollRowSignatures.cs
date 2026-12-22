// 长截图拼接的逐行签名（PLAN-v51 C1，照 mac 0.12.0 Screenshot/ScrollRowSignatures.swift 逐函数搬，规格 reference/mac-0.12/c1-upload-scroll.md A4）：
// 把一行像素压成 16 个水平分区的亮度 / 色度，再纵向 [1, 2, 1] / 4 平滑。ScrollStitcher 那几步（整行、分段、连续段、容差投票）都对不上时，
// ScrollOverlap 拿它粗筛位移：网页停在小数像素上时逐字节没有一行相同，平滑后的分区特征却几乎不变；重复的表格行、聊天消息也分得出来。
// 和 mac 不一样的只有一处：mac 每一帧都算，这里走到兜底才算（ScrollFrame.Signatures），结果一样。
namespace KittyTools.Core;

/// <summary>一帧所有行的签名：Bands / Chroma 按行 × 分区连着存，Grad 每行一个。只看比较的列，第 0 行是图的顶行。</summary>
public sealed class ScrollRowSignatures
{
    /// <summary>一行分几个水平分区：太密抗不动小数像素的抖动，太疏分不出表格行里的字。</summary>
    public const int Partitions = 16;

    /// <summary>每分区取几个点（一行 128 个，密一点才看得到行号、短字这种窄区别）。</summary>
    private const int Samples = 8;

    /// <summary>所有分区都算（ActiveBands 一个在动的都没有时也是它）。</summary>
    private const int All = (1 << Partitions) - 1;

    public ScrollRowSignatures(int[] pixels, int width, int height, int compared)
    {
        Height = height;
        const int total = Partitions * Samples;
        var x0 = Math.Min(4, Math.Max(1, compared / 16));
        var span = Math.Max(16, compared - x0);
        var columns = new int[total];
        for (var i = 0; i < total; i++)
        {
            columns[i] = Math.Min(compared - 1, x0 + span * (i * 2 + 1) / (total * 2));
        }

        var bands = new int[height * Partitions];
        var chroma = new int[height * Partitions];
        var grad = new int[height];
        for (var y = 0; y < height; y++)
        {
            var row = y * width;
            var edges = 0;
            var previous = -1;
            for (var i = 0; i < total; i++)
            {
                var pixel = pixels[row + columns[i]];
                var (blue, green, red) = (pixel & 0xFF, (pixel >> 8) & 0xFF, (pixel >> 16) & 0xFF);
                var light = red + 2 * green + blue;
                bands[y * Partitions + i / Samples] += light;
                chroma[y * Partitions + i / Samples] += red + green - 2 * blue;
                edges += previous < 0 ? 0 : Math.Abs(light - previous);
                previous = light;
            }

            // 8 个点的和取平均（算术右移，负的色度也往下取整，同 mac）；梯度是一整行相邻两点的平均差。
            for (var k = y * Partitions; k < (y + 1) * Partitions; k++)
            {
                bands[k] >>= 3;
                chroma[k] >>= 3;
            }

            grad[y] = edges / (total - 1);
        }

        Bands = Smooth(bands, height, Partitions);
        Chroma = Smooth(chroma, height, Partitions);
        Grad = Smooth(grad, height, 1);
    }

    public int Height { get; }

    /// <summary>每行 16 个分区平滑过的亮度（R + 2G + B，0–1020）。</summary>
    public int[] Bands { get; }

    /// <summary>每行 16 个分区平滑过的色度差（R + G − 2B，可负）。</summary>
    public int[] Chroma { get; }

    /// <summary>整行的水平梯度：相邻两个取样点亮度差的平均（有字、有边的行大）。</summary>
    public int[] Grad { get; }

    /// <summary>纵向 [1, 2, 1] / 4；首行、末行夹到自己（所以比的时候跳过帧的首尾两行）。</summary>
    private static int[] Smooth(int[] values, int height, int stride)
    {
        var result = new int[values.Length];
        for (var y = 0; y < height; y++)
        {
            var (above, below) = (Math.Max(0, y - 1) * stride, Math.Min(height - 1, y + 1) * stride);
            for (var k = 0; k < stride; k++)
            {
                result[y * stride + k] = (values[above + k] + 2 * values[y * stride + k] + values[below + k]) >> 2;
            }
        }

        return result;
    }

    /// <summary>
    /// 两行（a 的第 ay 行、b 的第 by 行）差多少，越小越像：mask 里每个分区 (|亮度差| + |色度差|) / 3、最多算 48（一两个分区被光标、
    /// 悬浮按钮改掉时不至于把整行撑爆），除以分区数，再加梯度差的一半（最多 24）。
    /// </summary>
    public static int MaskedDiff(ScrollRowSignatures a, int ay, ScrollRowSignatures b, int by, int mask, int count)
    {
        var sum = 0;
        for (var i = 0; i < Partitions; i++)
        {
            if ((mask & (1 << i)) != 0)
            {
                sum += Math.Min((LightDiff(a, ay, b, by, i) + ColorDiff(a, ay, b, by, i)) / 3, 48);
            }
        }

        return sum / Math.Max(1, count) + Math.Min(Math.Abs(a.Grad[ay] - b.Grad[by]) >> 1, 24);
    }

    /// <summary>在动的分区（固定侧栏、留白不算）：亮度或色度差出 9 以上的行到 4%（至少 4 行）；一个都没有时当全在动。</summary>
    public static (int Mask, int Count) ActiveBands(ScrollRowSignatures a, ScrollRowSignatures b, int top, int bottom)
    {
        var enough = Math.Max(4, Math.Max(1, bottom - top) * 4 / 100);
        int mask = 0, count = 0;
        for (var i = 0; i < Partitions; i++)
        {
            var changed = 0;
            for (var y = top; y < bottom; y++)
            {
                changed += LightDiff(a, y, b, y, i) > 9 || ColorDiff(a, y, b, y, i) > 9 ? 1 : 0;
            }

            if (changed >= enough)
            {
                mask |= 1 << i;
                count++;
            }
        }

        return count == 0 ? (All, Partitions) : (mask, count);
    }

    /// <summary>
    /// 从头、从尾数起一直没动的行（吸顶栏、底栏），各最多三成：一个分区都没变，或只变了一个、整行也差得不多（光标在闪）。
    /// </summary>
    public static (int Top, int Bottom) StaticMargins(ScrollRowSignatures a, ScrollRowSignatures b)
    {
        var height = a.Height;
        int Edge(bool fromBottom)
        {
            var rows = 0;
            while (rows < height * 30 / 100)
            {
                var y = fromBottom ? height - 1 - rows : rows;
                var changed = Enumerable.Range(0, Partitions)
                    .Count(i => LightDiff(a, y, b, y, i) > 10 || ColorDiff(a, y, b, y, i) > 10);
                if (changed > 1 || (changed == 1 && MaskedDiff(a, y, b, y, All, Partitions) > 30))
                {
                    break;
                }

                rows++;
            }

            return rows;
        }

        return (Edge(false), Edge(true));
    }

    private static int LightDiff(ScrollRowSignatures a, int ay, ScrollRowSignatures b, int by, int band)
        => Math.Abs(a.Bands[ay * Partitions + band] - b.Bands[by * Partitions + band]);

    private static int ColorDiff(ScrollRowSignatures a, int ay, ScrollRowSignatures b, int by, int band)
        => Math.Abs(a.Chroma[ay * Partitions + band] - b.Chroma[by * Partitions + band]);
}
