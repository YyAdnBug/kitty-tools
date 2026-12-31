// 长图切段识字（纯函数，配单测；mac Clipboard/OCR.swift 的 bandRows / stitching，2026-12-30）：图越大引擎看得越粗，小字先没了，所以高过
// 两段的长图切成 1280 行一段分开认，相邻两段叠 96 行——切口上那一行在另一段里是完整的，接起来时去掉切断的和重了的。
// 一段里一个字都没认出来、又不算矮的，上下切两半再认（Halves）。怎么认、几段一起认在 App 的 OcrService。
namespace KittyTools.Core;

public static class OcrBands
{
    public const int BandHeight = 1280;

    public const int BandOverlap = 96;

    /// <summary>一个字都没认出来时最多往下切几层。</summary>
    public const int HalvingLimit = 3;

    /// <summary>
    /// 从上往下切成哪几段（起始行、行数）；不长的、横着的长条就整张一段。
    /// ponytail: 左右分栏的长图，切开以后是一段左栏一段右栏地接着（同 mac）；有人要再按栏排。
    /// </summary>
    public static List<(int Top, int Height)> Rows(int width, int height)
    {
        var result = new List<(int, int)>();
        if (height <= 2 * BandHeight || height <= width)
        {
            result.Add((0, height));
            return result;
        }

        for (var top = 0; top < height - BandOverlap; top += BandHeight - BandOverlap)
        {
            result.Add((top, Math.Min(BandHeight, height - top)));
        }

        return result;
    }

    /// <summary>这一段没认出字：上下切成哪两半再认（也叠着 BandOverlap 行）；已经够矮的不切，null。</summary>
    public static ((int Top, int Height) Upper, (int Top, int Height) Lower)? Halves(int top, int height)
    {
        if (height <= 4 * BandOverlap)
        {
            return null;
        }

        var half = (height + BandOverlap) / 2;
        return ((top, half), (top + height - half, half));
    }

    /// <summary>
    /// 各段的行接成一张图的（框都是整张图的像素，bottom 是那一段的下沿）：贴着下沿的一行是被切断的，不要——叠着的那一截装得下它，
    /// 下一段里是完整的（装不下的大字留着）；下一段里和上一段重了的也不要。
    /// </summary>
    public static List<OcrLine> Stitch(IReadOnlyList<(double Bottom, IReadOnlyList<OcrLine> Lines)> bands, double overlap = BandOverlap)
    {
        var result = new List<OcrLine>();
        var above = new List<OcrLine>();
        for (var index = 0; index < bands.Count; index++)
        {
            var kept = new List<OcrLine>();
            foreach (var line in bands[index].Lines)
            {
                var height = line.Box.Height;
                var cut = index < bands.Count - 1 && bands[index].Bottom - line.Box.Bottom < 0.15 * height && height < 0.8 * overlap;
                if (!cut && !above.Any(other => IsSameLine(other.Box, line.Box)))
                {
                    kept.Add(line);
                }
            }

            result.AddRange(kept);
            above = kept;
        }

        return result;
    }

    /// <summary>两段里认出来的是不是同一行：上下、左右都重了一半以上（按小的那个算）。</summary>
    private static bool IsSameLine(RectD a, RectD b)
    {
        var width = Math.Min(a.Right, b.Right) - Math.Max(a.X, b.X);
        var height = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Y, b.Y);
        return width >= 0.5 * Math.Min(a.Width, b.Width) && height >= 0.5 * Math.Min(a.Height, b.Height);
    }
}
