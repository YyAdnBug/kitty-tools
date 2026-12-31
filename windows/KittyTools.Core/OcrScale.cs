// 识字前放大（纯函数，配单测；2026-10-29 用户反馈「截图翻译识别的文字不准，mac 很准」）：
// Windows.Media.Ocr 对小字认得差，100% 缩放的屏幕上正文只有 12–16 像素高（mac 的 Retina 截出来是两倍像素）。
// 做法同 Text Grab：先认一遍、量平均字高，不到理想的 40 像素就按比例放大再认一遍；一个字都没认出来时放大两倍再试。
// 框得很小的图（一个词、一个按钮）字贴着边，引擎常常一个字都认不出：四周补一圈背景色，还是空的就换几个倍数再认（2026-12-30 用户反馈，REVIEW R350）。
// 只放大不缩小；倍数封顶 4，放大后不超过引擎的最大边长、也不超过 1600 万像素（BGRA 64 MB）。放大用双线性。
using System.Runtime.InteropServices;

namespace KittyTools.Core;

public static class OcrScale
{
    public const double IdealHeight = 40;

    public const double MaxFactor = 4;

    public const long MaxPixels = 16_000_000;

    /// <summary>放大倍数；1 = 不用放大（差不到 1.25 倍也不放，省一遍）。averageHeight 为 0 表示一个字都没认出来。</summary>
    public static double Factor(double averageHeight, int width, int height, int maxDimension)
    {
        if (width <= 0 || height <= 0)
        {
            return 1;
        }

        var factor = averageHeight > 0 ? IdealHeight / averageHeight : 2;
        factor = Math.Min(factor, MaxFactor);
        factor = Math.Min(factor, (double)maxDimension / Math.Max(width, height));
        factor = Math.Min(factor, Math.Sqrt((double)MaxPixels / ((long)width * height)));
        return factor < 1.25 ? 1 : factor;
    }

    /// <summary>补在四周的背景（像素）。</summary>
    public const int Margin = 16;

    /// <summary>短边不到这么多像素的图才补背景。</summary>
    public const int NarrowSide = 64;

    /// <summary>不超过这么多像素的图，什么都没认出来时才换倍数重试（6 倍后约 430 万像素，每遍几十毫秒）。</summary>
    public const int SmallPixels = 120_000;

    /// <summary>
    /// 换着试的倍数，认出来就停。引擎对字高很挑、没有规律：330 张小图（12–28 像素的单个词、边距 0–6）原来认出 224 张，
    /// 补背景 250 张，再换这几个倍数 298 张；其中全对的从 175 张到 250 张。
    /// </summary>
    private static readonly double[] RetryFactors = { 3, 4, 5, 6 };

    /// <summary>要不要先补一圈背景。</summary>
    public static bool NeedsMargin(int width, int height) => width > 0 && height > 0 && Math.Min(width, height) < NarrowSide;

    /// <summary>什么都没认出来时再试的倍数；图不小（真的没字的可能大）、放大后超过引擎边长的不试。</summary>
    public static IReadOnlyList<double> Retries(int width, int height, int maxDimension)
        => width <= 0 || height <= 0 || (long)width * height > SmallPixels
            ? Array.Empty<double>()
            : RetryFactors.Where(factor => Math.Max(width, height) * factor <= maxDimension).ToList();

    /// <summary>BGRA 四周补 margin 像素，颜色取最外一圈里最多的那种（多半就是背景）。</summary>
    public static byte[] Pad(byte[] bgra, int width, int height, int margin)
    {
        var source = MemoryMarshal.Cast<byte, int>(bgra.AsSpan(0, width * height * 4));
        var counts = new Dictionary<int, int>();
        var background = source[0];
        var most = 0;
        void Count(int color)
        {
            var count = counts[color] = counts.GetValueOrDefault(color) + 1;
            if (count > most)
            {
                most = count;
                background = color;
            }
        }

        for (var x = 0; x < width; x++)
        {
            Count(source[x]);
            Count(source[(height - 1) * width + x]);
        }

        for (var y = 0; y < height; y++)
        {
            Count(source[y * width]);
            Count(source[y * width + width - 1]);
        }

        var targetWidth = width + margin * 2;
        var result = new byte[targetWidth * (height + margin * 2) * 4];
        var target = MemoryMarshal.Cast<byte, int>(result.AsSpan());
        target.Fill(background);
        for (var y = 0; y < height; y++)
        {
            source.Slice(y * width, width).CopyTo(target[((y + margin) * targetWidth + margin)..]);
        }

        return result;
    }

    /// <summary>BGRA 双线性缩放（像素中心对齐）。</summary>
    public static byte[] Resize(byte[] bgra, int width, int height, int targetWidth, int targetHeight)
    {
        var result = new byte[targetWidth * targetHeight * 4];
        var xRatio = (double)width / targetWidth;
        var yRatio = (double)height / targetHeight;
        for (var y = 0; y < targetHeight; y++)
        {
            var sourceY = Math.Max(0, (y + 0.5) * yRatio - 0.5);
            var y0 = Math.Min(height - 1, (int)sourceY);
            var y1 = Math.Min(height - 1, y0 + 1);
            var fy = sourceY - y0;
            for (var x = 0; x < targetWidth; x++)
            {
                var sourceX = Math.Max(0, (x + 0.5) * xRatio - 0.5);
                var x0 = Math.Min(width - 1, (int)sourceX);
                var x1 = Math.Min(width - 1, x0 + 1);
                var fx = sourceX - x0;
                var a = (y0 * width + x0) * 4;
                var b = (y0 * width + x1) * 4;
                var c = (y1 * width + x0) * 4;
                var d = (y1 * width + x1) * 4;
                var output = (y * targetWidth + x) * 4;
                for (var k = 0; k < 4; k++)
                {
                    var top = bgra[a + k] + (bgra[b + k] - bgra[a + k]) * fx;
                    var bottom = bgra[c + k] + (bgra[d + k] - bgra[c + k]) * fx;
                    result[output + k] = (byte)Math.Round(top + (bottom - top) * fy);
                }
            }
        }

        return result;
    }

    /// <summary>
    /// 识字认出图里的字是斜的（OcrResult.TextAngle，顺时针的度数）时，词和行的框是按「摆正之后」的图给的，不是原图的坐标
    /// （PLAN-v20 A1 实测：长图切成 4000 行一条识字，横条纹的底色让它判成斜了 1.3°，号码的框往左偏了 38 像素，打码盖歪、号码露出半截）。
    /// 这里把框的四个角绕图的中心（cx, cy）顺时针转回 angle 度，取外接矩形（只会比字大一点，不会漏）。y 朝下。
    /// </summary>
    public static RectD Unrotate(RectD box, double angle, double cx, double cy)
    {
        if (Math.Abs(angle) < 0.01)
        {
            return box;
        }

        var radians = angle * Math.PI / 180;
        var (sin, cos) = Math.SinCos(radians);
        double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
        foreach (var (x, y) in new[] { (box.X, box.Y), (box.Right, box.Y), (box.X, box.Bottom), (box.Right, box.Bottom) })
        {
            var dx = x - cx;
            var dy = y - cy;
            var rx = cx + dx * cos - dy * sin;
            var ry = cy + dx * sin + dy * cos;
            left = Math.Min(left, rx);
            top = Math.Min(top, ry);
            right = Math.Max(right, rx);
            bottom = Math.Max(bottom, ry);
        }

        return RectD.FromLtrb(left, top, right, bottom);
    }

    /// <summary>这一行像素（stride 字节）是不是一种颜色：长图切段的切口找这种行。</summary>
    public static bool IsBlankRow(ReadOnlySpan<byte> bgra, int stride, int row)
    {
        var line = bgra.Slice(row * stride, stride);
        for (var offset = 4; offset < stride; offset += 4)
        {
            if (line[offset] != line[0] || line[offset + 1] != line[1] || line[offset + 2] != line[2])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// 比识字引擎的上限（MaxImageDimension）还高的长图切成几段分开认（REVIEW G5：整张等比缩下去字就糊了）：每段不超过 maxBand 行，
    /// 切口从段尾往上 search 行以内找一行空白（isBlank），找不到就硬切。返回各段的 (起始行, 行数)，首尾相接、盖满整张。
    /// </summary>
    public static List<(int Top, int Height)> Bands(int height, int maxBand, int search, Func<int, bool> isBlank)
    {
        var bands = new List<(int Top, int Height)>();
        var top = 0;
        while (top < height)
        {
            var end = Math.Min(height, top + Math.Max(1, maxBand));
            if (end < height)
            {
                for (var row = end - 1; row > Math.Max(top, end - search); row--)
                {
                    if (isBlank(row))
                    {
                        end = row + 1;
                        break;
                    }
                }
            }

            bands.Add((top, end - top));
            top = end;
        }

        return bands;
    }
}
