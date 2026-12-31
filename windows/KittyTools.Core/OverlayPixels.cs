// 截图翻译原位覆盖的像素那一半（照 mac ScreenshotOverlay 的 Pixels / Snapshot / TileModes，纯函数配单测）：
// BGRA 各 8 位、不透明（截图）的一块像素；坐标按左下原点（和覆盖层的几何一致），读写时换行号。
// 去字（只换字的像素，用左右上下最近的非字像素插值补）、每小块的底色、每行的基线、行内代码块、段框外一圈的底色都在这里。
// PLAN-v29 T2（mac PR #69：876ffa2b、4f18e987）加了分段前收拾行、切段用的那几个像素判断：墨迹高度、左边的图标、行首图标和
// 行尾角标、左右边界对到字上、横贯的分隔线；去字的门槛在深底暗字时自适应，isBlank 不许跨过竖直边框。
namespace KittyTools.Core;

public sealed class OverlayPixels
{
    private readonly byte[] _bytes;

    public OverlayPixels(byte[] bgra, int width, int height, int stride)
    {
        _bytes = bgra;
        Width = width;
        Height = height;
        Stride = stride;
    }

    public int Width { get; }

    public int Height { get; }

    public int Stride { get; }

    /// <summary>底下那份字节（BGRA）。</summary>
    public byte[] Bytes => _bytes;

    /// <summary>改之前的一份拷贝：判断哪些是字、取底色都看它。</summary>
    public OverlayPixels Snapshot() => new((byte[])_bytes.Clone(), Width, Height, Stride);

    public bool Contains(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

    /// <summary>y 按左下原点：数据里第 0 行是图像顶部。预乘的除回去；全透明按白算。</summary>
    public (int R, int G, int B) Raw(int x, int y)
    {
        var offset = (Height - 1 - y) * Stride + x * 4;
        int alpha = _bytes[offset + 3];
        if (alpha <= 4)
        {
            return (255, 255, 255);
        }

        int b = _bytes[offset], g = _bytes[offset + 1], r = _bytes[offset + 2];
        if (alpha >= 255)
        {
            return (r, g, b);
        }

        return (Math.Min(255, r * 255 / alpha), Math.Min(255, g * 255 / alpha), Math.Min(255, b * 255 / alpha));
    }

    public OverlayRgb Color(int x, int y)
    {
        var (r, g, b) = Raw(x, y);
        return new OverlayRgb(r / 255.0, g / 255.0, b / 255.0);
    }

    public void Write(OverlayRgb color, int x, int y)
    {
        var offset = (Height - 1 - y) * Stride + x * 4;
        _bytes[offset] = (byte)Math.Round(Math.Clamp(color.Blue, 0, 1) * 255);
        _bytes[offset + 1] = (byte)Math.Round(Math.Clamp(color.Green, 0, 1) * 255);
        _bytes[offset + 2] = (byte)Math.Round(Math.Clamp(color.Red, 0, 1) * 255);
        _bytes[offset + 3] = 255;
    }

    /// <summary>一块像素里出现最多的颜色（按 5 位量化分桶，桶里取平均）。</summary>
    public OverlayRgb? Mode(int x0, int x1, int y0, int y1)
    {
        var counts = new Dictionary<int, (int Count, int Red, int Green, int Blue)>();
        for (var y = Math.Max(0, y0); y < Math.Min(Height, y1); y++)
        {
            for (var x = Math.Max(0, x0); x < Math.Min(Width, x1); x++)
            {
                var (r, g, b) = Raw(x, y);
                var key = ((r >> 3) << 10) | ((g >> 3) << 5) | (b >> 3);
                counts.TryGetValue(key, out var old);
                counts[key] = (old.Count + 1, old.Red + r, old.Green + g, old.Blue + b);
            }
        }

        if (counts.Count == 0)
        {
            return null;
        }

        var best = counts.Values.MaxBy(value => value.Count);
        var n = best.Count * 255.0;
        return new OverlayRgb(best.Red / n, best.Green / n, best.Blue / n);
    }

    /// <summary>
    /// 字框里和底色差过门槛的像素中最常见的颜色（对齐复查 R103，mac foreground(in:background:)）：只用来在容器里按字色分段；
    /// 隔一个像素看一个，抗锯齿的边按 5 位颜色分桶；一个都没有 null。
    /// </summary>
    public OverlayRgb? Foreground(OverlayRect box, OverlayRgb background)
    {
        var x0 = Math.Max(0, Down(box.MinX));
        var x1 = Math.Min(Width, Up(box.MaxX));
        var y0 = Math.Max(0, Down(box.MinY));
        var y1 = Math.Min(Height, Up(box.MaxY));
        if (x1 <= x0 || y1 <= y0)
        {
            return null;
        }

        // 只数笔画芯（离底色最远的那几成）：Windows 的识字框贴着墨迹、1 倍屏的细笔画抗锯齿多（ClearType 还带彩边），
        // 一行短字（段落的最后一行）照 mac 数全部墨迹，众数会是抗锯齿的浅色，被「字色变了」切成单独一段（0.6.0 核验，MAC-DIFF）
        var farthest = 0.0;
        for (var y = y0; y < y1; y += 2)
        {
            for (var x = x0; x < x1; x += 2)
            {
                farthest = Math.Max(farthest, Color(x, y).Distance(background));
            }
        }

        var limit = Math.Max(ScreenshotOverlay.InkLimit, farthest * 0.6);
        var counts = new Dictionary<int, (int Count, OverlayRgb Color)>();
        for (var y = y0; y < y1; y += 2)
        {
            for (var x = x0; x < x1; x += 2)
            {
                var pixel = Color(x, y);
                if (pixel.Distance(background) <= limit)
                {
                    continue;
                }

                var (r, g, b) = Raw(x, y);
                var key = ((r >> 3) << 10) | ((g >> 3) << 5) | (b >> 3);
                counts.TryGetValue(key, out var old);
                counts[key] = (old.Count + 1, pixel);
            }
        }

        return counts.Count == 0 ? null : counts.Values.MaxBy(value => value.Count).Color;
    }

    internal TileModes Tiles(int x0, int x1, int y0, int y1, double lineHeight)
    {
        var tile = Math.Max(6, (int)Math.Round(lineHeight, MidpointRounding.AwayFromZero));
        var columns = (x1 - x0 + tile - 1) / tile;
        var rows = (y1 - y0 + tile - 1) / tile;
        var modes = new OverlayRgb[Math.Max(0, columns * rows)];
        for (var ty = 0; ty < rows; ty++)
        {
            for (var tx = 0; tx < columns; tx++)
            {
                modes[ty * columns + tx] = Mode(
                    x0 + tx * tile, Math.Min(x1, x0 + (tx + 1) * tile), y0 + ty * tile, Math.Min(y1, y0 + (ty + 1) * tile)) ?? OverlayRgb.Light;
            }
        }

        return new TileModes(x0, y0, tile, columns, modes);
    }

    internal readonly record struct TileModes(int X0, int Y0, int Tile, int Columns, OverlayRgb[] Modes)
    {
        public OverlayRgb At(int x, int y) => Modes[((y - Y0) / Tile) * Columns + (x - X0) / Tile];
    }

    private static int Down(double value) => (int)Math.Floor(value);

    private static int Up(double value) => (int)Math.Ceiling(value);

    private static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    /// <summary>
    /// 把范围里原文的字去掉（写进 this），判断看 original，返回原文的字色（取不到 null）。
    /// ① 每一小块（边长约一个行高）出现最多的颜色当这一块的底色；② 和所在小块的底色差过门槛的像素算字（clearFills 时和页面底
    /// 有一点不一样的也算：代码块的底框连字一起去掉），再往外扩一两像素；③ 字的像素用同一行左右、同一列上下最近的非字像素插值补上。
    /// </summary>
    /// <param name="sampling">字色只在这块里取（原文的段框；PLAN-v18 S8 / mac 30c71710：去字的范围可能伸到旁边的图标上）；null = 不取。</param>
    /// <param name="protecting">这些框（图上留原文的段）里一个像素都不动。</param>
    /// <param name="outside">段外面的底色：字在一块色块里（选中的按钮）时，原文框外面和它一样的像素不算字。</param>
    public OverlayRgb? Inpaint(
        OverlayRect rect, OverlayPixels original, double lineHeight, OverlayRgb background, bool clearFills,
        OverlayRect? sampling = null, IReadOnlyList<OverlayRect>? protecting = null, OverlayRgb? outside = null)
    {
        var x0 = Math.Max(0, Down(rect.MinX));
        var x1 = Math.Min(Width, Up(rect.MaxX));
        var y0 = Math.Max(0, Down(rect.MinY));
        var y1 = Math.Min(Height, Up(rect.MaxY));
        var w = x1 - x0;
        var h = y1 - y0;
        if (w <= 0 || h <= 0)
        {
            return null;
        }

        var modes = original.Tiles(x0, x1, y0, y1, lineHeight);
        // 深底暗灰的小字（深色侧栏的「No saved views」）和底只差不到 0.16：原文框里最浓的像素差在 0.08–0.30 之间时，
        // 这一段的门槛降到它的 0.45 倍（不低于 0.075），不然擦不干净留残影（mac PR #69）
        var threshold = ScreenshotOverlay.InkLimit;
        if (sampling is { } measured)
        {
            double strongest = 0;
            for (var y = Math.Max(y0, Down(measured.MinY)); y < Math.Min(y1, Up(measured.MaxY)); y += 2)
            {
                for (var x = Math.Max(x0, Down(measured.MinX)); x < Math.Min(x1, Up(measured.MaxX)); x += 2)
                {
                    strongest = Math.Max(strongest, original.Color(x, y).Distance(modes.At(x, y)));
                }
            }

            if (strongest is > 0.08 and < 0.30)
            {
                threshold = Math.Max(0.075, Math.Min(threshold, strongest * 0.45));
            }
        }

        var ink = new bool[w * h];
        var samples = new List<(double, OverlayRgb)>();
        for (var y = y0; y < y1; y++)
        {
            for (var x = x0; x < x1; x++)
            {
                var color = original.Color(x, y);
                var local = modes.At(x, y);
                var distance = color.Distance(local);
                if (distance > threshold)
                {
                    ink[(y - y0) * w + (x - x0)] = true;
                    if (local.Distance(background) < 0.06 && sampling is { } source && source.Contains(x, y))
                    {
                        samples.Add((distance, color));
                    }
                }
                else if (clearFills && color.Distance(background) > ScreenshotOverlay.FillLimit)
                {
                    ink[(y - y0) * w + (x - x0)] = true;
                }
            }
        }

        var radius = Math.Max(1, Round(lineHeight * 0.04));
        var mask = Dilate(ink, w, h, radius);
        // 字在一块色块里（底色和段外面的不一样）时，原文框外面和段外底色一样的像素不是字（mac 43931601：按钮周围晕开一圈）
        if (outside is { } around && around.Distance(background) > 0.12 && sampling is { } own)
        {
            for (var y = y0; y < y1; y++)
            {
                for (var x = x0; x < x1; x++)
                {
                    if (!own.Contains(x, y) && original.Color(x, y).Distance(around) < ScreenshotOverlay.InkLimit)
                    {
                        mask[(y - y0) * w + (x - x0)] = false;
                    }
                }
            }
        }

        // 留原文的段一个像素都不动（扩毛边扩进去的也撤掉）
        foreach (var kept in protecting ?? Array.Empty<OverlayRect>())
        {
            var kx0 = Math.Max(x0, Down(kept.MinX));
            var kx1 = Math.Min(x1, Up(kept.MaxX));
            var ky0 = Math.Max(y0, Down(kept.MinY));
            var ky1 = Math.Min(y1, Up(kept.MaxY));
            for (var y = ky0; y < ky1; y++)
            {
                for (var x = kx0; x < kx1; x++)
                {
                    mask[(y - y0) * w + (x - x0)] = false;
                }
            }
        }
        var fills = new OverlayRgb?[w * h];
        for (var y = 0; y < h; y++)
        {
            var x = 0;
            while (x < w)
            {
                if (!mask[y * w + x])
                {
                    x++;
                    continue;
                }

                var end = x;
                while (end < w && mask[y * w + end])
                {
                    end++;
                }

                OverlayRgb? left = x > 0 ? original.Color(x0 + x - 1, y0 + y) : null;
                OverlayRgb? right = end < w ? original.Color(x0 + end, y0 + y) : null;
                for (var i = x; i < end; i++)
                {
                    fills[y * w + i] = Blend(left, right, (double)(i - x + 1) / (end - x + 1));
                }

                x = end;
            }
        }

        for (var x = 0; x < w; x++)
        {
            var y = 0;
            while (y < h)
            {
                if (!mask[y * w + x])
                {
                    y++;
                    continue;
                }

                var end = y;
                while (end < h && mask[end * w + x])
                {
                    end++;
                }

                OverlayRgb? low = y > 0 ? original.Color(x0 + x, y0 + y - 1) : null;
                OverlayRgb? high = end < h ? original.Color(x0 + x, y0 + end) : null;
                for (var i = y; i < end; i++)
                {
                    var vertical = Blend(low, high, (double)(i - y + 1) / (end - y + 1));
                    var horizontal = fills[i * w + x];
                    var color = (horizontal, vertical) switch
                    {
                        ({ } a, { } b) => Blend(a, b, 0.5) ?? a,
                        ({ } a, null) => a,
                        (null, { } b) => b,
                        _ => clearFills ? background : modes.At(x0 + x, y0 + i),
                    };
                    Write(color, x0 + x, y0 + i);
                }

                y = end;
            }
        }

        return ScreenshotOverlay.Dominant(samples);
    }

    private static OverlayRgb? Blend(OverlayRgb? a, OverlayRgb? b, double t) => (a, b) switch
    {
        ({ } first, { } second) => new OverlayRgb(
            first.Red + (second.Red - first.Red) * t,
            first.Green + (second.Green - first.Green) * t,
            first.Blue + (second.Blue - first.Blue) * t),
        ({ } first, null) => first,
        (null, { } second) => second,
        _ => null,
    };

    /// <summary>掩码往外扩 radius 像素（先横后竖，方形）。</summary>
    private static bool[] Dilate(bool[] mask, int width, int height, int radius)
    {
        var rows = new bool[mask.Length];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (!mask[y * width + x])
                {
                    continue;
                }

                for (var i = Math.Max(0, x - radius); i <= Math.Min(width - 1, x + radius); i++)
                {
                    rows[y * width + i] = true;
                }
            }
        }

        var result = new bool[mask.Length];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (!rows[y * width + x])
                {
                    continue;
                }

                for (var j = Math.Max(0, y - radius); j <= Math.Min(height - 1, y + radius); j++)
                {
                    result[j * width + x] = true;
                }
            }
        }

        return result;
    }

    /// <summary>
    /// 段里每一行字的基线和墨迹高度（像素、原点左下，从上往下；mac textRows）：每一排数有多少字的像素，按空白的排切成一行行，
    /// 每行里字最密的那一截的下沿就是基线，这一行有字的排数就是墨迹高度（识字的行框量不准：带行内代码块的行，框会被撑高）。
    /// </summary>
    public List<(double Baseline, double Height)> TextRows(OverlayRect box, double lineHeight)
    {
        var result = new List<(double Baseline, double Height)>();
        var x0 = Math.Max(0, Down(box.MinX));
        var x1 = Math.Min(Width, Up(box.MaxX));
        var y0 = Math.Max(0, Down(box.MinY));
        var y1 = Math.Min(Height, Up(box.MaxY));
        if (x1 <= x0 || y1 <= y0)
        {
            return result;
        }

        var modes = Tiles(x0, x1, y0, y1, lineHeight);
        var counts = new int[y1 - y0];
        for (var y = y0; y < y1; y++)
        {
            for (var x = x0; x < x1; x++)
            {
                if (Color(x, y).Distance(modes.At(x, y)) > ScreenshotOverlay.InkLimit)
                {
                    counts[y - y0]++;
                }
            }
        }

        var peak = counts.Max();
        if (peak <= 0)
        {
            return result;
        }

        var rows = new List<(int Low, int High)>();
        int? top = null;
        for (var y = y1 - 1; y >= y0 - 1; y--)
        {
            var busy = y >= y0 && counts[y - y0] * 100 > peak;
            if (busy && top is null)
            {
                top = y;
            }

            if (!busy && top is { } start)
            {
                rows.Add((y + 1, start));
                top = null;
            }
        }

        foreach (var (low, high) in rows)
        {
            if (high - low + 1 < lineHeight * 0.25)
            {
                continue;
            }

            var densest = 0;
            for (var y = low; y <= high; y++)
            {
                densest = Math.Max(densest, counts[y - y0]);
            }

            for (var y = low; y <= high; y++)
            {
                if (counts[y - y0] * 2 >= densest)
                {
                    result.Add((y, high - low + 1));
                    break;
                }
            }
        }

        return result;
    }

    /// <summary>
    /// 段里哪些词在行内代码块里、代码块长什么样（取第一个量到的；mac Snapshot.code）：词框中间那一半出现最多的颜色和页面底不一样，
    /// 而且从词中间往两边走能在段框附近走到页面底的，就是代码块。落在已经量过的代码块里的词归进那一块，整串一起认。
    /// </summary>
    public OverlayCode? Code(IReadOnlyList<OverlayWord> words, OverlayRect segment, IReadOnlyList<double> baselines, double lineHeight, OverlayRgb background)
    {
        var chips = new List<(int Left, int Right, int Bottom, int Top, List<string> Words)>();
        OverlayCode? style = null;
        var reach = Round(lineHeight);
        var leftLimit = Round(segment.MinX) - reach;
        var rightLimit = Round(segment.MaxX) + reach;
        bool IsFill(int x, int y) => Contains(x, y) && Color(x, y).Distance(background) > ScreenshotOverlay.FillLimit;
        foreach (var word in words)
        {
            var bx0 = Round(word.Box.MinX);
            var bx1 = Round(word.Box.MaxX);
            var by0 = Round(word.Box.MinY);
            var by1 = Round(word.Box.MaxY);
            var middle = (by0 + by1) / 2;
            var center = (bx0 + bx1) / 2;
            var existing = chips.FindIndex(chip => center >= chip.Left && center < chip.Right && middle >= chip.Bottom && middle <= chip.Top);
            if (existing >= 0)
            {
                chips[existing].Words.Add(word.Text);
                continue;
            }

            var quarter = (bx1 - bx0) / 4;
            if (bx1 - bx0 < 4 || by1 - by0 < 2 || Mode(bx0 + quarter, bx1 - quarter, by0, by1) is not { } fill ||
                fill.Distance(background) <= ScreenshotOverlay.FillLimit || fill.Distance(background) >= 0.5)
            {
                continue;
            }

            var left = center;
            while (left > leftLimit && IsFill(left - 1, middle))
            {
                left--;
            }

            var right = center;
            while (right < rightLimit && IsFill(right, middle))
            {
                right++;
            }

            // 走到了段框外一个行高还没碰到页面底：是一整片面板，不是代码块
            if (left <= leftLimit || right >= rightLimit || right - left < (bx1 - bx0) / 2)
            {
                continue;
            }

            bool HasInk(int x)
            {
                for (var y = Math.Max(0, by0); y < Math.Min(Height, by1); y++)
                {
                    if (Color(x, y).Distance(fill) > ScreenshotOverlay.InkLimit)
                    {
                        return true;
                    }
                }

                return false;
            }

            var firstInk = left;
            while (firstInk < right && !HasInk(firstInk))
            {
                firstInk++;
            }

            var lastInk = right - 1;
            while (lastInk > firstInk && !HasInk(lastInk))
            {
                lastInk--;
            }

            var probe = firstInk - left >= 2 ? (left + firstInk) / 2 : (lastInk + 1 + right) / 2;
            int Edge(int step)
            {
                var y = middle;
                while (Math.Abs(y + step - middle) <= reach * 2 && IsFill(probe, y + step) && Color(probe, y + step).Distance(fill) <= 0.02)
                {
                    y += step;
                }

                var rim = 0;
                while (rim < 4 && IsFill(probe, y + step) && Color(probe, y + step).Distance(fill) > 0.02)
                {
                    y += step;
                    rim++;
                }

                return y;
            }

            var top = Edge(1);
            var bottom = Edge(-1);
            chips.Add((left, right, bottom, top, new List<string> { word.Text }));
            if (style is not null)
            {
                continue;
            }

            var baseline = baselines.Cast<double?>().FirstOrDefault(value => value > bottom && value <= top + 1)
                           ?? word.Box.MaxY - word.Box.Height * ScreenshotOverlay.Drop;
            var rimColor = Color(probe, top);
            OverlayRgb? border = null;
            double borderWidth = 0;
            if (rimColor.Distance(fill) > 0.02)
            {
                border = rimColor;
                var y = top;
                while (y > bottom && Color(probe, y).Distance(rimColor) <= 0.03 && borderWidth < 4)
                {
                    borderWidth++;
                    y--;
                }
            }

            var samples = new List<(double, OverlayRgb)>();
            for (var y = Math.Max(0, by0); y < Math.Min(Height, by1); y++)
            {
                for (var x = firstInk; x <= Math.Max(firstInk, lastInk); x++)
                {
                    var color = Color(x, y);
                    var distance = color.Distance(fill);
                    if (distance > ScreenshotOverlay.InkLimit)
                    {
                        samples.Add((distance, color));
                    }
                }
            }

            style = new OverlayCode
            {
                Fill = fill,
                Border = border,
                BorderWidth = borderWidth,
                Text = ScreenshotOverlay.Dominant(samples),
                Padding = (Math.Max(0, firstInk - left) + Math.Max(0, right - 1 - lastInk)) / 2.0,
                Above = top + 1 - baseline,
                Below = baseline - bottom,
            };
        }

        if (chips.Count == 0 || style is null)
        {
            return null;
        }

        return style with { Phrases = chips.Select(chip => (IReadOnlyList<string>)chip.Words).ToList() };
    }

    /// <summary>
    /// 这块（除去 except 那块）是不是空的（PLAN-v18 S8 / mac isBlank）：每隔 2 像素看一个，和底色差过 0.12 的不到 3%。
    /// 译文伸出原文的地方要先问它：图标、色点、开关不是字、识字框看不见，排过去去字会把它们擦掉。
    /// 还不能跨过竖直的边框（mac PR #69）：弹窗、卡片 1 像素的描边占不到 3%，所以每一列都查（隔列会漏掉奇数列上的线），
    /// 一列（除去 except）四分之三以上的高度不是底色（差过 0.055）就算撞到边框。
    /// 另按 tile × tile 的小格看，有一格三成以上不是底色也不算空（mac 2026-12-30）：大块里的一个小图标占整块不到 3%，译文会盖上去；
    /// 一条 1 pt 的细线在 8 pt 的格子里不到三成，照旧放过。
    /// ponytail: 格子不错开，正好跨在四格当中的 8 pt 小圆点还是会漏；真遇到再按半格错开多看一遍（同 mac）。
    /// </summary>
    public bool IsBlank(OverlayRect area, OverlayRect except, OverlayRgb background, int tile)
    {
        var x0 = Math.Max(0, Down(area.MinX));
        var x1 = Math.Min(Width, Up(area.MaxX));
        var y0 = Math.Max(0, Down(area.MinY));
        var y1 = Math.Min(Height, Up(area.MaxY));
        if (x1 <= x0 || y1 <= y0)
        {
            return true;
        }

        var total = 0;
        var inked = 0;
        var tilesAcross = (x1 - x0 - 1) / tile + 1;
        var tiles = new (int Total, int Inked)[tilesAcross * ((y1 - y0 - 1) / tile + 1)];
        var columnSamples = Math.Max(1, (y1 - y0 + 1) / 2);
        for (var x = x0; x < x1; x++)
        {
            var counts = (x - x0) % 2 == 0;
            var looked = 0;
            var border = 0;
            for (var y = y0; y < y1; y += 2)
            {
                if (except.Contains(x, y))
                {
                    continue;
                }

                looked++;
                var distance = Color(x, y).Distance(background);
                if (counts)
                {
                    ref var cell = ref tiles[(y - y0) / tile * tilesAcross + (x - x0) / tile];
                    total++;
                    cell.Total++;
                    if (distance > 0.12)
                    {
                        inked++;
                        cell.Inked++;
                    }
                }

                if (distance > 0.055)
                {
                    border++;
                }
            }

            if (looked >= Math.Max(4, columnSamples / 2) && border * 100 >= looked * 75)
            {
                return false;
            }
        }

        // 大半落在原文那块（except）里的格子剩不下几个像素，不看
        var enough = tile * tile / 8;
        return inked * 100 <= total * 3 && !tiles.Any(cell => cell.Total >= enough && cell.Inked * 100 > cell.Total * 30);
    }

    // ---- 分段前收拾行、切段用的像素判断（mac PR #69：876ffa2b，4f18e987 修正）

    /// <summary>单行字框里墨迹（和底色差过 0.16）的竖直范围：高度和中线（不含识字框上下的余量）；墨迹不到框高的 35% 时 null。</summary>
    public (double Height, double MidY)? InkMetrics(OverlayRect box, OverlayRgb background)
    {
        var x0 = Math.Max(0, Down(box.MinX));
        var x1 = Math.Min(Width, Up(box.MaxX));
        var y0 = Math.Max(0, Down(box.MinY));
        var y1 = Math.Min(Height, Up(box.MaxY));
        if (x1 <= x0 || y1 <= y0)
        {
            return null;
        }

        var low = y1;
        var high = y0 - 1;
        var step = Math.Max(1, (x1 - x0) / 80);
        for (var y = y0; y < y1; y++)
        {
            for (var x = x0; x < x1; x += step)
            {
                if (Color(x, y).Distance(background) > ScreenshotOverlay.InkLimit)
                {
                    low = Math.Min(low, y);
                    high = Math.Max(high, y);
                    break;
                }
            }
        }

        if (high < low)
        {
            return null;
        }

        var height = high - low + 1.0;
        return height >= box.Height * 0.35 ? (height, (low + high) / 2.0 + 0.5) : null;
    }

    /// <summary>
    /// 字框左边紧挨着有没有一个单独的图标（侧栏菜单项左边那列）：左边 2.2 个行高里有不是底色的像素，而且那一列在框的上下外面是底色；
    /// 弹窗、卡片的竖直边框会上下贯穿出去，不算图标。
    /// </summary>
    public bool HasLeadingIcon(OverlayRect box, double lineHeight, OverlayRgb background)
    {
        var x0 = Math.Max(0, Down(box.MinX - lineHeight * 2.2));
        var x1 = Math.Min(Width, Up(box.MinX - Math.Max(2, lineHeight * 0.15)));
        var y0 = Math.Max(0, Down(box.MinY - lineHeight * 0.15));
        var y1 = Math.Min(Height, Up(box.MaxY + lineHeight * 0.15));
        if (x1 - x0 < 4 || y1 - y0 < 4)
        {
            return false;
        }

        var reach = Math.Max(3, (int)(lineHeight * 0.25));
        var above = Math.Min(Height - 1, y1 + reach);
        var below = Math.Max(0, y0 - reach);
        var total = 0;
        var inked = 0;
        var isolated = false;
        for (var x = x0; x < x1; x += 2)
        {
            var column = 0;
            for (var y = y0; y < y1; y += 2)
            {
                total++;
                if (Color(x, y).Distance(background) > 0.10)
                {
                    inked++;
                    column++;
                }
            }

            if (column > 0 && !(Color(x, above).Distance(background) > 0.06 && Color(x, below).Distance(background) > 0.06))
            {
                isolated = true;
            }
        }

        return isolated && inked >= 4 && inked * 1000 >= total * 12 && inked * 100 <= total * 80;
    }

    /// <summary>这一列（隔一行看一个）有没有和底色差过 limit 的像素。</summary>
    private bool Busy(int x, int y0, int y1, OverlayRgb background, double limit)
    {
        for (var y = y0; y < y1; y += 2)
        {
            if (Color(x, y).Distance(background) > limit)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>这一列有没有正文颜色的笔画（和底色差过 0.12、和字色差不到 0.28）。</summary>
    private bool HasInkColumn(int x, int y0, int y1, OverlayRgb background, OverlayRgb ink)
    {
        for (var y = y0; y < y1; y += 2)
        {
            var color = Color(x, y);
            if (color.Distance(background) > 0.12 && color.Distance(ink) < 0.28)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 剥掉行首的图标之后，从 startX 往右跳过第一团像素（图标）和它后面的空，交回正文第一个字的左边（留 1 像素）；
    /// 2.5 个行高里找不到清楚的空就 null。
    /// </summary>
    public double? SkipLeadingGlyph(OverlayRect box, double startX, OverlayRgb background)
    {
        var x0 = Math.Max(0, Down(startX));
        var x1 = Math.Min(Width, Up(box.MaxX));
        var y0 = Math.Max(0, Down(box.MinY));
        var y1 = Math.Min(Height, Up(box.MaxY));
        if (x1 - x0 < 8 || y1 <= y0)
        {
            return null;
        }

        var limit = Math.Min(x1, x0 + Round(box.Height * 2.5));
        var x = x0;
        while (x < limit && !Busy(x, y0, y1, background, 0.10))
        {
            x++;
        }

        if (x >= limit)
        {
            return null;
        }

        while (x < limit && Busy(x, y0, y1, background, 0.10))
        {
            x++;
        }

        var gapStart = x;
        while (x < limit && !Busy(x, y0, y1, background, 0.10))
        {
            x++;
        }

        if (x >= limit || x - gapStart < Math.Max(2, (int)(box.Height * 0.12)))
        {
            return null;
        }

        return Math.Max(gapStart + 1, x - 1);
    }

    /// <summary>
    /// 框的左边误包进了一个异色的图标（绿色 PR 图标、灰色折叠钮）：从左往右按空隙切成几团，第一团像图标那么宽、和第二团隔着明显的空、
    /// 而且几乎没有正文的颜色（同色的首字母「I am」、正文边上抗锯齿的灰边不算），就交回正文第一团的左边；不然 null。
    /// </summary>
    public double? TrimLeadingForeignColor(OverlayRect box, OverlayRgb background, OverlayRgb ink)
    {
        var x0 = Math.Max(0, Down(box.MinX));
        var x1 = Math.Min(Width, Up(box.MaxX));
        var y0 = Math.Max(0, Down(box.MinY));
        var y1 = Math.Min(Height, Up(box.MaxY));
        if (x1 - x0 < 12 || y1 <= y0)
        {
            return null;
        }

        var limit = Math.Min(x1, x0 + Round(box.Height * 2.6));
        var bridge = Math.Max(2, Round(box.Height * 0.08));
        var minimumGap = Math.Max(4, Round(box.Height * 0.16));
        var widestIcon = Round(box.Height * 1.8);
        var clusters = new List<(int Start, int End, int Busy, int Ink)>();
        (int Start, int End, int Busy, int Ink)? current = null;
        var empty = 0;
        for (var x = x0; x < limit; x++)
        {
            var busy = 0;
            var same = 0;
            for (var y = y0; y < y1; y += 2)
            {
                var color = Color(x, y);
                if (color.Distance(background) <= 0.08)
                {
                    continue;
                }

                busy++;
                if (color.Distance(ink) <= 0.28)
                {
                    same++;
                }
            }

            if (busy > 0)
            {
                empty = 0;
                current = current is { } growing
                    ? (growing.Start, x, growing.Busy + busy, growing.Ink + same)
                    : (x, x, busy, same);
            }
            else if (current is { } closing && ++empty > bridge)
            {
                clusters.Add(closing);
                current = null;
                if (clusters.Count >= 2)
                {
                    break;
                }
            }
        }

        if (current is { } last)
        {
            clusters.Add(last);
        }

        if (clusters.Count < 2)
        {
            return null;
        }

        var (first, second) = (clusters[0], clusters[1]);
        if (second.Start - first.End - 1 < minimumGap || first.End - first.Start + 1 > widestIcon ||
            first.Ink * 100 >= first.Busy * 25 || second.Ink <= 0)
        {
            return null;
        }

        return Math.Max(first.End + 2, second.Start - 1);
    }

    /// <summary>
    /// 行尾单独的一团（计数角标「Needs your review 0」）：从右往左跳过末尾那一团，左边隔着至少 minGap 的空时，交回正文最后一笔的右边
    /// 和那一团的列范围；不然 null。
    /// </summary>
    public (double TextEnd, int BadgeLeft, int BadgeRight)? TrimTrailingCluster(OverlayRect box, OverlayRgb background, double minGap)
    {
        var x0 = Math.Max(0, Down(box.MinX));
        var x1 = Math.Min(Width, Up(box.MaxX));
        var y0 = Math.Max(0, Down(box.MinY));
        var y1 = Math.Min(Height, Up(box.MaxY));
        if (x1 - x0 < 12 || y1 <= y0)
        {
            return null;
        }

        var limit = Math.Max(x0, x1 - Round(box.Height * 3.5));
        var x = x1 - 1;
        while (x > limit && !Busy(x, y0, y1, background, 0.05))
        {
            x--;
        }

        if (x <= limit)
        {
            return null;
        }

        var badgeRight = x;
        var badgeLeft = x;
        var empty = 0;
        // 胶囊里面可以有一两列的细空
        var breakAt = Math.Max(3, Round(minGap));
        while (x > limit)
        {
            if (Busy(x, y0, y1, background, 0.05))
            {
                empty = 0;
                badgeLeft = x;
            }
            else if (++empty >= breakAt)
            {
                break;
            }

            x--;
        }

        if (empty < breakAt)
        {
            return null;
        }

        while (x > x0 && !Busy(x, y0, y1, background, 0.05))
        {
            x--;
        }

        if (x <= x0 || badgeLeft - x < minGap)
        {
            return null;
        }

        return (Math.Min(badgeLeft - 2, x + 2), badgeLeft, badgeRight);
    }

    /// <summary>
    /// 这几列是不是一个填了色的胶囊 / 圆点（行尾的计数角标）：不比高窄多少，非底色那几行的上四分之一、正中、下四分之一三条横线都 85% 以上填满。
    /// 光秃秃的数字过不去：「1」太窄，「10」「15」中间那几条横线上有空；只看占比分不开，1 倍小字的抗锯齿会把整个字框染上。
    /// </summary>
    public bool IsCapsule(int left, int right, OverlayRect box, OverlayRgb background)
    {
        var x0 = Math.Max(0, left);
        var x1 = Math.Min(Width - 1, right);
        var y0 = Math.Max(0, Down(box.MinY));
        var y1 = Math.Min(Height, Up(box.MaxY));
        if (x1 < x0 || y1 <= y0)
        {
            return false;
        }

        bool Filled(int x, int y) => Color(x, y).Distance(background) > 0.05;
        int Hits(int y)
        {
            var hits = 0;
            for (var x = x0; x <= x1; x++)
            {
                hits += Filled(x, y) ? 1 : 0;
            }

            return hits;
        }

        var low = -1;
        var high = -1;
        for (var y = y0; y < y1; y++)
        {
            if (Hits(y) > 0)
            {
                low = low < 0 ? y : low;
                high = y;
            }
        }

        var width = x1 - x0 + 1;
        if (low < 0 || high <= low || width < 0.8 * (high - low + 1))
        {
            return false;
        }

        return new[] { 0.25, 0.5, 0.75 }.All(fraction => Hits(low + Round((high - low) * fraction)) >= 0.85 * width);
    }

    /// <summary>右边界切在同色的字上（「Awaiting approval」漏出「roval」）：顺着同色的笔画往右补到一段空（最多 maxStep）。</summary>
    public double ExtendRightThroughText(double rightX, double minY, double maxY, double maxStep, OverlayRgb background, OverlayRgb ink)
    {
        var start = Math.Min(Width - 1, Math.Max(0, Round(rightX)));
        var limit = Math.Min(Width - 1, start + Round(maxStep));
        var y0 = Math.Max(0, Down(minY));
        var y1 = Math.Min(Height, Up(maxY));
        if (limit <= start || y1 <= y0)
        {
            return rightX;
        }

        // 边上确实压着同色的笔画才往外补：不然会无故撞到右边的图标
        if (!HasInkColumn(start, y0, y1, background, ink) && !HasInkColumn(start + 1, y0, y1, background, ink))
        {
            return rightX;
        }

        var wordBreak = Math.Max(4, Round((maxY - minY) * 0.22));
        var last = start;
        var empty = 0;
        for (var x = start; x <= limit; x++)
        {
            if (HasInkColumn(x, y0, y1, background, ink))
            {
                last = x;
                empty = 0;
            }
            else if (++empty >= wordBreak)
            {
                break;
            }
        }

        return Math.Min(Width, last + 2);
    }

    /// <summary>左边界切在同色的字上（首字母「N」被切掉半个）：顺着同色的笔画往左补到一段空（最多 maxStep）。</summary>
    public double ExtendLeftThroughText(double leftX, double minY, double maxY, double maxStep, OverlayRgb background, OverlayRgb ink)
    {
        var start = Math.Min(Width - 1, Math.Max(0, Round(leftX)));
        var limit = Math.Max(0, start - Round(maxStep));
        var y0 = Math.Max(0, Down(minY));
        var y1 = Math.Min(Height, Up(maxY));
        if (start <= limit || y1 <= y0)
        {
            return leftX;
        }

        if (!HasInkColumn(start, y0, y1, background, ink) && !HasInkColumn(start - 1, y0, y1, background, ink))
        {
            return leftX;
        }

        var first = start;
        var empty = 0;
        for (var x = start; x >= limit; x--)
        {
            if (HasInkColumn(x, y0, y1, background, ink))
            {
                first = x;
                empty = 0;
            }
            else if (++empty >= 3)
            {
                break;
            }
        }

        return Math.Max(0, first - 2);
    }

    /// <summary>上下两行（upper 在上）之间的空里有没有一条横贯的分隔线：某一排七成以上不是底色（差过 0.035）。</summary>
    public bool HasHorizontalSeparator(OverlayRect upper, OverlayRect lower, OverlayRgb background)
    {
        var top = Math.Min(Height, Down(upper.MinY));
        var bottom = Math.Max(0, Up(lower.MaxY));
        if (top - bottom < 2)
        {
            return false;
        }

        var x0 = Math.Max(0, Down(Math.Min(upper.MinX, lower.MinX)));
        var x1 = Math.Min(Width, Up(Math.Max(upper.MaxX, lower.MaxX)));
        if (x1 - x0 < 20)
        {
            return false;
        }

        var step = Math.Max(1, (x1 - x0) / 40);
        for (var y = bottom; y < top; y++)
        {
            var total = 0;
            var busy = 0;
            for (var x = x0; x < x1; x += step)
            {
                total++;
                busy += Color(x, y).Distance(background) > 0.035 ? 1 : 0;
            }

            if (total > 0 && busy * 100 >= total * 70)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 一段原文的底色（mac background(of:erasing:)）：原文框外贴身那一圈八成以上是同一种颜色就是它；不够八成再看框里贴边那一圈
    /// （1x 截图里按钮只比字框大一两个像素）；两圈都不够还按去字范围外面那一圈。
    /// </summary>
    public OverlayRgb Background(OverlayRect box, OverlayRect erase)
        => Ring(box, minimumShare: 0.8) ?? Ring(box, inside: true, minimumShare: 0.8) ?? Ring(erase) ?? OverlayRgb.Light;

    /// <summary>
    /// 框外一圈的采样，出现最多的那种颜色：原文的底色（不用亮度中位数：列表第一行常常整行都是行内代码块）。
    /// minimumShare：这种颜色占不到这么多就当没取到；inside：改采框里面贴边的那一圈（往里缩 1 像素）。
    /// </summary>
    public OverlayRgb? Ring(OverlayRect box, bool inside = false, double minimumShare = 0)
    {
        var outset = inside ? -1 : Math.Max(3, box.Height * 0.12);
        var x0 = Down(box.MinX - outset);
        var x1 = Up(box.MaxX + outset);
        var y0 = Down(box.MinY - outset);
        var y1 = Up(box.MaxY + outset);
        if (x1 <= x0 || y1 <= y0)
        {
            return null;
        }

        var stepX = Math.Max(1, (x1 - x0) / 40);
        var stepY = Math.Max(1, (y1 - y0) / 40);
        var counts = new Dictionary<int, (int Count, int Red, int Green, int Blue)>();
        void Collect(int x, int y)
        {
            if ((!inside && box.Contains(x, y)) || !Contains(x, y))
            {
                return;
            }

            var (r, g, b) = Raw(x, y);
            var key = ((r >> 3) << 10) | ((g >> 3) << 5) | (b >> 3);
            counts.TryGetValue(key, out var old);
            counts[key] = (old.Count + 1, old.Red + r, old.Green + g, old.Blue + b);
        }

        for (var x = x0; x < x1; x += stepX)
        {
            Collect(x, y0);
            Collect(x, y1 - 1);
        }

        for (var y = y0; y < y1; y += stepY)
        {
            Collect(x0, y);
            Collect(x1 - 1, y);
        }

        if (counts.Count == 0)
        {
            return null;
        }

        var best = counts.Values.MaxBy(value => value.Count);
        if (best.Count < minimumShare * counts.Values.Sum(value => value.Count))
        {
            return null;
        }

        var n = best.Count * 255.0;
        return new OverlayRgb(best.Red / n, best.Green / n, best.Blue / n);
    }
}
