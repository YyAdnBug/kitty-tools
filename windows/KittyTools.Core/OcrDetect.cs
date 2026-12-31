// 识字第一步「哪里有字」（纯函数，配单测；PLAN-v59 §3.2，原型在 reference/ppocr/harness/PaddleOcr.cs）：PP-OCRv6 检测模型的前后处理，照 PaddleOCR 的默认参数。
//   图 → InputSize 定缩到多大 → Input 归一化成模型要的张量 →（模型给出一张「这里是字」的概率图）→ Boxes 找出一行一行的斜框 → Sort 排成阅读顺序
//   → Crop 把每个框摆正抠出来，交给识别（OcrCtc）。
// 和 PaddleOCR 不一样的：连通域只取每行最左、最右的像素算凸包（够算外接矩形，不走轮廓）；外扩直接按矩形外扩（矩形外扩后再取最小外接矩形还是同方向的矩形）；
// 竖长条不转 90° 当竖排认（截图里几乎没有竖排，转了反而把单个窄字认坏）；抠图用双线性（原版立方插值）。
using System.Runtime.InteropServices;

namespace KittyTools.Core;

/// <summary>可能斜着的一个框，四个角按 左上、右上、右下、左下（PaddleOCR get_mini_boxes 的顺序），图的像素、左上原点。</summary>
public readonly record struct OcrQuad(PointD TopLeft, PointD TopRight, PointD BottomRight, PointD BottomLeft)
{
    /// <summary>摆正以后的宽、高：对边里长的那条（get_rotate_crop_image）。</summary>
    public double Width => Math.Max(Length(TopLeft, TopRight), Length(BottomLeft, BottomRight));

    public double Height => Math.Max(Length(TopLeft, BottomLeft), Length(TopRight, BottomRight));

    public RectD Bounds => RectD.FromLtrb(
        Math.Min(Math.Min(TopLeft.X, TopRight.X), Math.Min(BottomRight.X, BottomLeft.X)),
        Math.Min(Math.Min(TopLeft.Y, TopRight.Y), Math.Min(BottomRight.Y, BottomLeft.Y)),
        Math.Max(Math.Max(TopLeft.X, TopRight.X), Math.Max(BottomRight.X, BottomLeft.X)),
        Math.Max(Math.Max(TopLeft.Y, TopRight.Y), Math.Max(BottomRight.Y, BottomLeft.Y)));

    /// <summary>摆正抠出来的那张图（width × height）里的一块，在原图上是哪里（斜框取外接矩形）。</summary>
    public RectD Map(double left, double top, double right, double bottom, int width, int height)
    {
        var (a, b, c, d) = (At(left / width, top / height), At(right / width, top / height), At(right / width, bottom / height), At(left / width, bottom / height));
        return new OcrQuad(a, b, c, d).Bounds;
    }

    /// <summary>框里横着走 u、竖着走 v（0–1）的那一点。</summary>
    public PointD At(double u, double v) => new(
        TopLeft.X + (TopRight.X - TopLeft.X) * u + (BottomLeft.X - TopLeft.X) * v,
        TopLeft.Y + (TopRight.Y - TopLeft.Y) * u + (BottomLeft.Y - TopLeft.Y) * v);

    private static double Length(PointD a, PointD b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}

public static class OcrDetect
{
    /// <summary>短边不到这么多像素才放大。</summary>
    public const int MinSide = 64;

    /// <summary>长边最多这么多像素，再大就缩（缩了小字会糊，所以高的图先切段，见 OcrService）。</summary>
    public const int MaxSide = 4000;

    /// <summary>概率图上大于它算有字；整个框的平均概率不到 BoxThreshold 的丢掉（模型自带的 inference.yml）。</summary>
    public const float PixelThreshold = 0.2f;

    public const float BoxThreshold = 0.45f;

    /// <summary>模型给的是收缩过的字心，按 面积 × 它 ÷ 周长 往外扩回来。</summary>
    public const double Unclip = 1.4;

    /// <summary>上沿差不到这么多像素的算同一行，按左右排。</summary>
    private const double SameRow = 10;

    /// <summary>ImageNet 的均值、方差，按 BGR 的顺序用（PaddleOCR 就是这么喂的）。每个通道 256 个值先算好查表。</summary>
    private static readonly float[][] Normalized = BuildNormalized([0.485f, 0.456f, 0.406f], [0.229f, 0.224f, 0.225f]);

    private static float[][] BuildNormalized(float[] mean, float[] deviation)
        => Enumerable.Range(0, 3).Select(c => Enumerable.Range(0, 256).Select(value => (value / 255f - mean[c]) / deviation[c]).ToArray()).ToArray();

    /// <summary>喂给检测模型的尺寸（DetResizeForTest）：短边不足 64 才放大、长边封顶 4000、都取 32 的倍数（银行家舍入，和 Python 的 round 一样）。</summary>
    public static (int Width, int Height) InputSize(int width, int height)
    {
        var shorter = Math.Max(1, Math.Min(width, height));
        var ratio = shorter < MinSide ? (double)MinSide / shorter : 1;
        var w = (int)(width * ratio);
        var h = (int)(height * ratio);
        if (Math.Max(w, h) > MaxSide)
        {
            var down = (double)MaxSide / Math.Max(w, h);
            w = (int)(w * down);
            h = (int)(h * down);
        }

        return (Snap(w), Snap(h));

        static int Snap(int side) => Math.Max((int)Math.Round(side / 32.0) * 32, 32);
    }

    /// <summary>BGRA → 1 × 3 × 高 × 宽 的张量（先 B 一整面，再 G、R）。</summary>
    public static float[] Input(ReadOnlySpan<byte> bgra, int width, int height)
    {
        var plane = width * height;
        var data = new float[3 * plane];
        var (blue, green, red) = (Normalized[0], Normalized[1], Normalized[2]);
        for (int i = 0, p = 0; i < plane; i++, p += 4)
        {
            data[i] = blue[bgra[p]];
            data[plane + i] = green[bgra[p + 1]];
            data[2 * plane + i] = red[bgra[p + 2]];
        }

        return data;
    }

    /// <summary>概率图（mapWidth × mapHeight）→ 原图（width × height）上的一个个框，没排序。</summary>
    public static List<OcrQuad> Boxes(ReadOnlySpan<float> map, int mapWidth, int mapHeight, int width, int height)
    {
        var quads = new List<OcrQuad>();
        var seen = new bool[map.Length];
        var stack = new Stack<int>();
        // 每一行在这一块里最左、最右的像素；stamp 记这一行是给哪一块用的，省得每块清一遍
        var rowMin = new int[mapHeight];
        var rowMax = new int[mapHeight];
        var rowStamp = new int[mapHeight];
        for (var start = 0; start < map.Length; start++)
        {
            if (seen[start] || map[start] <= PixelThreshold)
            {
                continue;
            }

            int minY = int.MaxValue, maxY = -1;
            seen[start] = true;
            stack.Push(start);
            while (stack.Count > 0)
            {
                var index = stack.Pop();
                var (y, x) = Math.DivRem(index, mapWidth);
                minY = Math.Min(minY, y);
                maxY = Math.Max(maxY, y);
                if (rowStamp[y] != start + 1)
                {
                    rowStamp[y] = start + 1;
                    rowMin[y] = rowMax[y] = x;
                }
                else
                {
                    rowMin[y] = Math.Min(rowMin[y], x);
                    rowMax[y] = Math.Max(rowMax[y], x);
                }

                // 八个方向都算连着
                for (var ny = Math.Max(0, y - 1); ny <= Math.Min(mapHeight - 1, y + 1); ny++)
                {
                    for (var nx = Math.Max(0, x - 1); nx <= Math.Min(mapWidth - 1, x + 1); nx++)
                    {
                        var next = ny * mapWidth + nx;
                        if (!seen[next] && map[next] > PixelThreshold)
                        {
                            seen[next] = true;
                            stack.Push(next);
                        }
                    }
                }
            }

            var points = new List<PointD>();
            for (var row = minY; row <= maxY; row++)
            {
                points.Add(new PointD(rowMin[row], row));
                points.Add(new PointD(rowMax[row], row));
            }

            var box = MinAreaRect(points);
            if (Math.Min(box.Width, box.Height) < 3 || Score(map, mapWidth, mapHeight, box) < BoxThreshold)
            {
                continue;
            }

            var grown = Grow(box);
            if (Math.Min(grown.Width, grown.Height) < 5)
            {
                continue;
            }

            PointD Scale(PointD p) => new(
                Math.Clamp(Math.Round(p.X / mapWidth * width), 0, width),
                Math.Clamp(Math.Round(p.Y / mapHeight * height), 0, height));
            quads.Add(new OcrQuad(Scale(grown.TopLeft), Scale(grown.TopRight), Scale(grown.BottomRight), Scale(grown.BottomLeft)));
        }

        return quads;
    }

    /// <summary>框往外扩（unclip）：每边多 面积 × 1.4 ÷ 周长。</summary>
    public static OcrQuad Grow(OcrQuad box)
    {
        var (w, h) = (box.Width, box.Height);
        if (w <= 0 || h <= 0)
        {
            return box;
        }

        var distance = w * h * Unclip / (2 * (w + h));
        // 沿着框自己的横、竖两个方向
        var (ux, uy) = ((box.TopRight.X - box.TopLeft.X) / w * distance, (box.TopRight.Y - box.TopLeft.Y) / w * distance);
        var (vx, vy) = ((box.BottomLeft.X - box.TopLeft.X) / h * distance, (box.BottomLeft.Y - box.TopLeft.Y) / h * distance);
        return Order(
        [
            new PointD(box.TopLeft.X - ux - vx, box.TopLeft.Y - uy - vy),
            new PointD(box.TopRight.X + ux - vx, box.TopRight.Y + uy - vy),
            new PointD(box.BottomRight.X + ux + vx, box.BottomRight.Y + uy + vy),
            new PointD(box.BottomLeft.X - ux + vx, box.BottomLeft.Y - uy + vy),
        ]);
    }

    /// <summary>一堆点的最小外接矩形（可以是斜的）：凸包，再拿每条边当底比面积。</summary>
    public static OcrQuad MinAreaRect(IReadOnlyList<PointD> points)
    {
        var sorted = points.Distinct().OrderBy(p => p.X).ThenBy(p => p.Y).ToList();
        if (sorted.Count < 3)
        {
            var bounds = RectD.FromLtrb(sorted.Min(p => p.X), sorted.Min(p => p.Y), sorted.Max(p => p.X), sorted.Max(p => p.Y));
            return new OcrQuad(new(bounds.X, bounds.Y), new(bounds.Right, bounds.Y), new(bounds.Right, bounds.Bottom), new(bounds.X, bounds.Bottom));
        }

        static double Cross(PointD o, PointD a, PointD b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
        var hull = new List<PointD>();
        foreach (var pass in new[] { sorted, Enumerable.Reverse(sorted).ToList() })
        {
            var startCount = hull.Count;
            foreach (var p in pass)
            {
                while (hull.Count >= startCount + 2 && Cross(hull[^2], hull[^1], p) <= 0)
                {
                    hull.RemoveAt(hull.Count - 1);
                }

                hull.Add(p);
            }

            hull.RemoveAt(hull.Count - 1);
        }

        var bestArea = double.MaxValue;
        PointD[] best = [];
        for (var i = 0; i < hull.Count; i++)
        {
            var (from, to) = (hull[i], hull[(i + 1) % hull.Count]);
            var length = Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y));
            if (length == 0)
            {
                continue;
            }

            var (ux, uy) = ((to.X - from.X) / length, (to.Y - from.Y) / length);
            double minU = double.MaxValue, maxU = double.MinValue, minV = double.MaxValue, maxV = double.MinValue;
            foreach (var p in hull)
            {
                var u = p.X * ux + p.Y * uy;
                var v = p.Y * ux - p.X * uy;
                (minU, maxU) = (Math.Min(minU, u), Math.Max(maxU, u));
                (minV, maxV) = (Math.Min(minV, v), Math.Max(maxV, v));
            }

            var area = (maxU - minU) * (maxV - minV);
            if (area < bestArea)
            {
                bestArea = area;
                PointD Corner(double u, double v) => new(ux * u - uy * v, uy * u + ux * v);
                best = [Corner(minU, minV), Corner(maxU, minV), Corner(maxU, maxV), Corner(minU, maxV)];
            }
        }

        return Order(best);
    }

    /// <summary>四个角排成 左上、右上、右下、左下（get_mini_boxes）：按 x 分成左边两个、右边两个，各自 y 小的在上。</summary>
    private static OcrQuad Order(PointD[] corners)
    {
        var byX = corners.OrderBy(p => p.X).ToArray();
        var (topLeft, bottomLeft) = byX[0].Y <= byX[1].Y ? (byX[0], byX[1]) : (byX[1], byX[0]);
        var (topRight, bottomRight) = byX[2].Y <= byX[3].Y ? (byX[2], byX[3]) : (byX[3], byX[2]);
        return new OcrQuad(topLeft, topRight, bottomRight, bottomLeft);
    }

    /// <summary>框里的平均概率（box_score_fast）。</summary>
    private static double Score(ReadOnlySpan<float> map, int mapWidth, int mapHeight, OcrQuad box)
    {
        var bounds = box.Bounds;
        var left = Math.Clamp((int)Math.Floor(bounds.X), 0, mapWidth - 1);
        var right = Math.Clamp((int)Math.Ceiling(bounds.Right), 0, mapWidth - 1);
        var top = Math.Clamp((int)Math.Floor(bounds.Y), 0, mapHeight - 1);
        var bottom = Math.Clamp((int)Math.Ceiling(bounds.Bottom), 0, mapHeight - 1);
        ReadOnlySpan<PointD> corners = [box.TopLeft, box.TopRight, box.BottomRight, box.BottomLeft];
        double sum = 0;
        var count = 0;
        for (var y = top; y <= bottom; y++)
        {
            for (var x = left; x <= right; x++)
            {
                if (Inside(corners, x, y))
                {
                    sum += map[y * mapWidth + x];
                    count++;
                }
            }
        }

        return count == 0 ? 0 : sum / count;
    }

    /// <summary>点在不在凸四边形里（边上也算）：对四条边都在同一侧。</summary>
    private static bool Inside(ReadOnlySpan<PointD> corners, double x, double y)
    {
        var side = 0;
        for (var i = 0; i < corners.Length; i++)
        {
            var (a, b) = (corners[i], corners[(i + 1) % corners.Length]);
            var cross = (b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X);
            if (Math.Abs(cross) < 1e-9)
            {
                continue;
            }

            if (side != 0 && Math.Sign(cross) != side)
            {
                return false;
            }

            side = Math.Sign(cross);
        }

        return true;
    }

    /// <summary>
    /// 阅读顺序（sorted_boxes）：从上到下；上沿差不到 10 像素的算同一行，从左到右。
    /// ponytail: 两栏的版面会左一行右一行交替着读，要按栏读得先按列聚类（PLAN-v59 §6）。
    /// </summary>
    public static List<OcrQuad> Sort(IEnumerable<OcrQuad> boxes)
    {
        var list = boxes.OrderBy(box => box.TopLeft.Y).ThenBy(box => box.TopLeft.X).ToList();
        for (var i = 0; i < list.Count - 1; i++)
        {
            for (var j = i; j >= 0 && Math.Abs(list[j + 1].TopLeft.Y - list[j].TopLeft.Y) < SameRow && list[j + 1].TopLeft.X < list[j].TopLeft.X; j--)
            {
                (list[j], list[j + 1]) = (list[j + 1], list[j]);
            }
        }

        return list;
    }

    /// <summary>把一个框摆正抠出来（get_rotate_crop_image）：BGRA，双线性，伸到图外的取边上的像素。</summary>
    public static (byte[] Bgra, int Width, int Height) Crop(byte[] bgra, int width, int height, OcrQuad quad)
    {
        var cropWidth = Math.Max(1, (int)quad.Width);
        var cropHeight = Math.Max(1, (int)quad.Height);
        var result = new byte[cropWidth * cropHeight * 4];
        // 正着的框、大小没变：一行一行拷，不用逐点插值（截图里绝大多数是这种）
        if (quad.TopLeft.Y == quad.TopRight.Y && quad.TopLeft.X == quad.BottomLeft.X && quad.BottomRight.X == quad.TopRight.X && quad.BottomRight.Y == quad.BottomLeft.Y &&
            quad.TopLeft.X + cropWidth <= width && quad.TopLeft.Y + cropHeight <= height)
        {
            var (left, top) = ((int)quad.TopLeft.X, (int)quad.TopLeft.Y);
            for (var y = 0; y < cropHeight; y++)
            {
                Buffer.BlockCopy(bgra, ((top + y) * width + left) * 4, result, y * cropWidth * 4, cropWidth * 4);
            }

            return (result, cropWidth, cropHeight);
        }

        var source = MemoryMarshal.Cast<byte, uint>(bgra.AsSpan(0, width * height * 4));
        var target = MemoryMarshal.Cast<byte, uint>(result.AsSpan());
        for (var y = 0; y < cropHeight; y++)
        {
            for (var x = 0; x < cropWidth; x++)
            {
                var point = quad.At((x + 0.5) / cropWidth, (y + 0.5) / cropHeight);
                var px = Math.Clamp(point.X - 0.5, 0, width - 1);
                var py = Math.Clamp(point.Y - 0.5, 0, height - 1);
                var (x0, y0) = ((int)px, (int)py);
                var (x1, y1) = (Math.Min(width - 1, x0 + 1), Math.Min(height - 1, y0 + 1));
                target[y * cropWidth + x] = Blend(
                    source[y0 * width + x0], source[y0 * width + x1], source[y1 * width + x0], source[y1 * width + x1], px - x0, py - y0);
            }
        }

        return (result, cropWidth, cropHeight);
    }

    private static uint Blend(uint a, uint b, uint c, uint d, double fx, double fy)
    {
        uint result = 0;
        for (var shift = 0; shift < 32; shift += 8)
        {
            double Channel(uint pixel) => (pixel >> shift) & 0xFF;
            var top = Channel(a) + (Channel(b) - Channel(a)) * fx;
            var bottom = Channel(c) + (Channel(d) - Channel(c)) * fx;
            result |= (uint)Math.Round(top + (bottom - top) * fy) << shift;
        }

        return result;
    }
}
