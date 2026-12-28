// PP-OCRv6 的检测 + 识别（ONNX Runtime）。照 PaddleX 的默认参数：
// 检测 DetResizeForTest（短边不足 64 才放大、长边封顶 4000、边长取 32 的倍数），ImageNet 均值方差按 BGR 顺序归一化，
// DB 后处理（阈值、框阈值、unclip 取模型自带的 inference.yml；连通域 → 凸包 → 最小外接旋转矩形，框里的平均概率打分，按 unclip 外扩）；
// 识别：旋转矩形按 get_rotate_crop_image 摆正抠出来，高 48、宽按比例（至少 320，右边补 0），(x/255-0.5)/0.5，CTC 贪心解码。
// 竖长条（高 ≥ 1.5 倍宽）Paddle 会转 90° 当竖排认，这里不转（屏幕截图里几乎没有竖排，转了反而把单个窄字认坏）。
using System.Diagnostics;
using System.Text;
using KittyTools.Core;
using Microsoft.ML.OnnxRuntime;

internal readonly record struct PaddleLine(string Text, float Score, RectD Box, RectD DetBox, IReadOnlyList<KittyTools.Core.OcrWord> Words);

/// <summary>一行的识别结果：字（含空格）、平均置信度、每个字的中心在行图里的横坐标。</summary>
internal readonly record struct RecResult(string Text, float Score, double[] Centers);

internal readonly record struct Pt(double X, double Y)
{
    public static Pt operator +(Pt a, Pt b) => new(a.X + b.X, a.Y + b.Y);

    public static Pt operator -(Pt a, Pt b) => new(a.X - b.X, a.Y - b.Y);

    public static Pt operator *(Pt a, double k) => new(a.X * k, a.Y * k);

    public double Length => Math.Sqrt(X * X + Y * Y);
}

/// <summary>四个角：左上、右上、右下、左下（get_mini_boxes 的顺序）。</summary>
internal readonly record struct Quad(Pt Tl, Pt Tr, Pt Br, Pt Bl)
{
    public double Width => Math.Max((Tr - Tl).Length, (Br - Bl).Length);

    public double Height => Math.Max((Bl - Tl).Length, (Br - Tr).Length);

    public RectD Bounds => RectD.FromLtrb(
        Math.Min(Math.Min(Tl.X, Tr.X), Math.Min(Br.X, Bl.X)), Math.Min(Math.Min(Tl.Y, Tr.Y), Math.Min(Br.Y, Bl.Y)),
        Math.Max(Math.Max(Tl.X, Tr.X), Math.Max(Br.X, Bl.X)), Math.Max(Math.Max(Tl.Y, Tr.Y), Math.Max(Br.Y, Bl.Y)));
}

internal sealed class PaddleOcr : IDisposable
{
    private static readonly float[] Mean = [0.485f, 0.456f, 0.406f];
    private static readonly float[] Std = [0.229f, 0.224f, 0.225f];

    private readonly InferenceSession _det;
    private readonly InferenceSession _rec;
    private readonly string[] _dict;
    private readonly float _thresh;
    private readonly float _boxThresh;
    private readonly float _unclip;
    private readonly string[] _detInput;
    private readonly string[] _recInput;
    private readonly RunOptions _run = new();

    /// <summary>检测前整张放大的倍数（1 = 照官方默认）；试验小字时用。</summary>
    public double DetScale { get; init; } = 1;

    /// <summary>识别一批几行（Paddle 默认 6；1 = 一行一跑）。</summary>
    public int Batch { get; init; } = 6;

    public double DetMs { get; private set; }

    public double RecMs { get; private set; }

    public int Lines { get; private set; }

    public PaddleOcr(string detPath, string recPath, string[] dict, float thresh, float boxThresh, float unclip, int threads, bool arena, bool shrink)
    {
        using var options = new SessionOptions { GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL };
        if (threads > 0)
        {
            options.IntraOpNumThreads = threads;
        }

        if (!arena)
        {
            options.EnableCpuMemArena = false;
            options.EnableMemoryPattern = false;
        }

        if (shrink)
        {
            // 每次跑完把 CPU 内存池缩回去（ORT 的 run 级配置）
            _run.AddRunConfigEntry("memory.enable_memory_arena_shrinkage", "cpu:0");
        }

        _det = new InferenceSession(detPath, options);
        _rec = new InferenceSession(recPath, options);
        _dict = dict;
        _thresh = thresh;
        _boxThresh = boxThresh;
        _unclip = unclip;
        _detInput = [_det.InputNames[0]];
        _recInput = [_rec.InputNames[0]];
    }

    public List<PaddleLine> Recognize(byte[] bgra, int width, int height)
    {
        var clock = Stopwatch.StartNew();
        var quads = Sort(Detect(bgra, width, height));
        DetMs = clock.Elapsed.TotalMilliseconds;
        clock.Restart();
        var crops = quads.Select(quad => Crop(bgra, width, height, quad)).ToList();
        var texts = new RecResult[crops.Count];
        // Paddle 的做法：按宽高比排序，相邻几行一批（补到这一批里最宽的那个比例）
        var order = Enumerable.Range(0, crops.Count).OrderBy(i => crops[i].Width / (double)crops[i].Height).ToList();
        for (var start = 0; start < order.Count; start += Batch)
        {
            var batch = order.Skip(start).Take(Batch).ToList();
            var decoded = RecognizeBatch(batch.Select(i => crops[i]).ToList());
            for (var k = 0; k < batch.Count; k++)
            {
                texts[batch[k]] = decoded[k];
            }
        }

        RecMs = clock.Elapsed.TotalMilliseconds;
        Lines = crops.Count;
        var lines = new List<PaddleLine>();
        for (var i = 0; i < quads.Count; i++)
        {
            var (pixels, cw, ch) = crops[i];
            var quad = quads[i];
            var profile = OcrShape.Ink(pixels, cw, ch);
            var ink = profile?.Bounds ?? (0, 0, cw, ch);
            var (spaced, centers) = profile is { } found
                ? OcrShape.Spaces(texts[i].Text, texts[i].Centers, found.Columns, Math.Max(3, 0.28 * (ink.Bottom - ink.Top)))
                : (texts[i].Text, texts[i].Centers);
            var fixedText = OcrShape.FullWidth(spaced);
            RectD Map(double left, double top, double right, double bottom)
            {
                Pt At(double x, double y) => quad.Tl + (quad.Tr - quad.Tl) * (x / cw) + (quad.Bl - quad.Tl) * (y / ch);
                return new Quad(At(left, top), At(right, top), At(right, bottom), At(left, bottom)).Bounds;
            }

            var words = OcrShape.Words(fixedText, centers, ink.Left, ink.Right)
                .Select(word => new KittyTools.Core.OcrWord(word.Text, Map(word.Left, ink.Top, word.Right, ink.Bottom)))
                .ToList();
            var text = OcrText.RemoveCjkSpaces(string.Join(' ', fixedText.Split(' ', StringSplitOptions.RemoveEmptyEntries)));
            if (text.Length > 0)
            {
                lines.Add(new PaddleLine(text, texts[i].Score, Map(ink.Left, ink.Top, ink.Right, ink.Bottom), quad.Bounds, words));
            }
        }

        return lines;
    }

    private List<Quad> Detect(byte[] bgra, int width, int height)
    {
        var ratio = Math.Min(width, height) < 64 ? 64.0 / Math.Min(width, height) : 1;
        ratio *= DetScale;
        var rw = (int)(width * ratio);
        var rh = (int)(height * ratio);
        if (Math.Max(rw, rh) > 4000)
        {
            var down = 4000.0 / Math.Max(rw, rh);
            rw = (int)(rw * down);
            rh = (int)(rh * down);
        }

        rw = Math.Max((int)Math.Round(rw / 32.0) * 32, 32);
        rh = Math.Max((int)Math.Round(rh / 32.0) * 32, 32);
        var pixels = rw == width && rh == height ? bgra : OcrScale.Resize(bgra, width, height, rw, rh);
        var plane = rw * rh;
        var data = new float[3 * plane];
        for (var i = 0; i < plane; i++)
        {
            for (var c = 0; c < 3; c++)
            {
                data[c * plane + i] = (pixels[i * 4 + c] / 255f - Mean[c]) / Std[c];
            }
        }

        float[] prob;
        int mapW, mapH;
        using (var input = OrtValue.CreateTensorValueFromMemory(data, [1, 3, rh, rw]))
        using (var outputs = _det.Run(_run, _detInput, [input], _det.OutputNames))
        {
            var shape = outputs[0].GetTensorTypeAndShape().Shape;
            mapH = (int)shape[^2];
            mapW = (int)shape[^1];
            prob = outputs[0].GetTensorDataAsSpan<float>().ToArray();
        }

        var quads = new List<Quad>();
        var seen = new bool[prob.Length];
        var stack = new Stack<int>();
        var rowMin = new int[mapH];
        var rowMax = new int[mapH];
        var rowStamp = new int[mapH];
        for (var start = 0; start < prob.Length; start++)
        {
            if (seen[start] || prob[start] <= _thresh)
            {
                continue;
            }

            int minY = int.MaxValue, maxY = -1;
            seen[start] = true;
            stack.Push(start);
            while (stack.Count > 0)
            {
                var index = stack.Pop();
                var x = index % mapW;
                var y = index / mapW;
                minY = Math.Min(minY, y);
                maxY = Math.Max(maxY, y);
                if (rowStamp[y] != start + 1)
                {
                    rowStamp[y] = start + 1;
                    rowMin[y] = x;
                    rowMax[y] = x;
                }
                else
                {
                    rowMin[y] = Math.Min(rowMin[y], x);
                    rowMax[y] = Math.Max(rowMax[y], x);
                }
                for (var dy = -1; dy <= 1; dy++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        var nx = x + dx;
                        var ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= mapW || ny >= mapH)
                        {
                            continue;
                        }

                        var next = ny * mapW + nx;
                        if (!seen[next] && prob[next] > _thresh)
                        {
                            seen[next] = true;
                            stack.Push(next);
                        }
                    }
                }
            }

            var points = new List<Pt>();
            for (var r = minY; r <= maxY; r++)
            {
                if (rowStamp[r] == start + 1)
                {
                    points.Add(new Pt(rowMin[r], r));
                    points.Add(new Pt(rowMax[r], r));
                }
            }

            var box = MinAreaRect(points);
            if (Math.Min(box.Width, box.Height) < 3)
            {
                continue;
            }

            if (Score(prob, mapW, mapH, box) < _boxThresh)
            {
                continue;
            }

            // unclip：多边形外扩 d = 面积 × 比例 ÷ 周长；矩形外扩后再取最小外接矩形还是同方向、每边多 d
            var w = (box.Tr - box.Tl).Length;
            var h = (box.Bl - box.Tl).Length;
            var d = w * h * _unclip / (2 * (w + h));
            var u = w > 0 ? (box.Tr - box.Tl) * (1 / w) : new Pt(1, 0);
            var v = h > 0 ? (box.Bl - box.Tl) * (1 / h) : new Pt(0, 1);
            var grown = Order([box.Tl - u * d - v * d, box.Tr + u * d - v * d, box.Br + u * d + v * d, box.Bl - u * d + v * d]);
            if (Math.Min(w + 2 * d, h + 2 * d) < 5)
            {
                continue;
            }

            Pt Scale(Pt p) => new(Math.Clamp(Math.Round(p.X / mapW * width), 0, width), Math.Clamp(Math.Round(p.Y / mapH * height), 0, height));
            quads.Add(new Quad(Scale(grown.Tl), Scale(grown.Tr), Scale(grown.Br), Scale(grown.Bl)));
        }

        return quads;
    }

    /// <summary>凸包（单调链）→ 旋转卡壳找面积最小的外接矩形 → 按 get_mini_boxes 排好四个角。</summary>
    private static Quad MinAreaRect(List<Pt> points)
    {
        var sorted = points.Distinct().OrderBy(p => p.X).ThenBy(p => p.Y).ToList();
        if (sorted.Count < 3)
        {
            var minX = sorted.Min(p => p.X);
            var maxX = sorted.Max(p => p.X);
            var minY = sorted.Min(p => p.Y);
            var maxY = sorted.Max(p => p.Y);
            return new Quad(new Pt(minX, minY), new Pt(maxX, minY), new Pt(maxX, maxY), new Pt(minX, maxY));
        }

        static double Cross(Pt o, Pt a, Pt b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
        var hull = new List<Pt>();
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
        Pt[] best = [];
        for (var i = 0; i < hull.Count; i++)
        {
            var edge = hull[(i + 1) % hull.Count] - hull[i];
            var length = edge.Length;
            if (length == 0)
            {
                continue;
            }

            var ux = edge * (1 / length);
            var uy = new Pt(-ux.Y, ux.X);
            double minU = double.MaxValue, maxU = double.MinValue, minV = double.MaxValue, maxV = double.MinValue;
            foreach (var p in hull)
            {
                var pu = p.X * ux.X + p.Y * ux.Y;
                var pv = p.X * uy.X + p.Y * uy.Y;
                minU = Math.Min(minU, pu);
                maxU = Math.Max(maxU, pu);
                minV = Math.Min(minV, pv);
                maxV = Math.Max(maxV, pv);
            }

            var area = (maxU - minU) * (maxV - minV);
            if (area < bestArea)
            {
                bestArea = area;
                best = [ux * minU + uy * minV, ux * maxU + uy * minV, ux * maxU + uy * maxV, ux * minU + uy * maxV];
            }
        }

        return Order(best);
    }

    /// <summary>get_mini_boxes 的排角：按 x 排，左边两个里 y 小的是左上，右边两个里 y 小的是右上。</summary>
    private static Quad Order(Pt[] corners)
    {
        var byX = corners.OrderBy(p => p.X).ToArray();
        var (tl, bl) = byX[0].Y <= byX[1].Y ? (byX[0], byX[1]) : (byX[1], byX[0]);
        var (tr, br) = byX[2].Y <= byX[3].Y ? (byX[2], byX[3]) : (byX[3], byX[2]);
        return new Quad(tl, tr, br, bl);
    }

    /// <summary>box_score_fast：框（四边形）里的平均概率。</summary>
    private static double Score(float[] prob, int mapW, int mapH, Quad box)
    {
        var bounds = box.Bounds;
        var x0 = Math.Clamp((int)Math.Floor(bounds.X), 0, mapW - 1);
        var x1 = Math.Clamp((int)Math.Ceiling(bounds.Right), 0, mapW - 1);
        var y0 = Math.Clamp((int)Math.Floor(bounds.Y), 0, mapH - 1);
        var y1 = Math.Clamp((int)Math.Ceiling(bounds.Bottom), 0, mapH - 1);
        Pt[] poly = [box.Tl, box.Tr, box.Br, box.Bl];
        double sum = 0;
        var count = 0;
        for (var y = y0; y <= y1; y++)
        {
            for (var x = x0; x <= x1; x++)
            {
                if (Inside(poly, new Pt(x, y)))
                {
                    sum += prob[y * mapW + x];
                    count++;
                }
            }
        }

        return count == 0 ? 0 : sum / count;
    }

    private static bool Inside(Pt[] poly, Pt p)
    {
        // 凸四边形（顺时针或逆时针都行）：各条边的叉积同号或为 0
        var sign = 0;
        for (var i = 0; i < poly.Length; i++)
        {
            var a = poly[i];
            var b = poly[(i + 1) % poly.Length];
            var cross = (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
            var s = Math.Abs(cross) < 1e-9 ? 0 : Math.Sign(cross);
            if (s == 0)
            {
                continue;
            }

            if (sign == 0)
            {
                sign = s;
            }
            else if (s != sign)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>PaddleOCR 的 sorted_boxes：先按左上角的 y、再按 x；y 差不到 10 像素的算同一行、按左右排。</summary>
    private static List<Quad> Sort(List<Quad> boxes)
    {
        var list = boxes.OrderBy(box => box.Tl.Y).ThenBy(box => box.Tl.X).ToList();
        for (var i = 0; i < list.Count - 1; i++)
        {
            for (var j = i; j >= 0; j--)
            {
                if (Math.Abs(list[j + 1].Tl.Y - list[j].Tl.Y) < 10 && list[j + 1].Tl.X < list[j].Tl.X)
                {
                    (list[j], list[j + 1]) = (list[j + 1], list[j]);
                }
                else
                {
                    break;
                }
            }
        }

        return list;
    }

    /// <summary>get_rotate_crop_image：把四边形摆正抠出来（BGRA，双线性，越界取边上的像素）。</summary>
    private static (byte[] Pixels, int Width, int Height) Crop(byte[] bgra, int width, int height, Quad quad)
    {
        var cw = Math.Max(1, (int)quad.Width);
        var ch = Math.Max(1, (int)quad.Height);
        var result = new byte[cw * ch * 4];
        var axisU = quad.Tr - quad.Tl;
        var axisV = quad.Bl - quad.Tl;
        for (var y = 0; y < ch; y++)
        {
            for (var x = 0; x < cw; x++)
            {
                var p = quad.Tl + axisU * ((x + 0.5) / cw) + axisV * ((y + 0.5) / ch) - new Pt(0.5, 0.5);
                var px = Math.Clamp(p.X, 0, width - 1);
                var py = Math.Clamp(p.Y, 0, height - 1);
                var ix = Math.Min(width - 2, (int)px);
                var iy = Math.Min(height - 2, (int)py);
                if (ix < 0 || iy < 0)
                {
                    continue;
                }

                var fx = px - ix;
                var fy = py - iy;
                var a = (iy * width + ix) * 4;
                var b = a + 4;
                var c = a + width * 4;
                var d = c + 4;
                var o = (y * cw + x) * 4;
                for (var k = 0; k < 4; k++)
                {
                    var top = bgra[a + k] + (bgra[b + k] - bgra[a + k]) * fx;
                    var bottom = bgra[c + k] + (bgra[d + k] - bgra[c + k]) * fx;
                    result[o + k] = (byte)Math.Round(top + (bottom - top) * fy);
                }
            }
        }

        return (result, cw, ch);
    }

    private List<RecResult> RecognizeBatch(List<(byte[] Pixels, int Width, int Height)> crops)
    {
        const int H = 48;
        var maxRatio = Math.Max(320.0 / H, crops.Max(crop => crop.Width / (double)crop.Height));
        var imgW = (int)(H * maxRatio);
        var plane = H * imgW;
        var data = new float[crops.Count * 3 * plane];
        var resizedWidths = new int[crops.Count];
        for (var n = 0; n < crops.Count; n++)
        {
            var (pixels, cw, ch) = crops[n];
            var resizedW = Math.Min(imgW, (int)Math.Ceiling(H * (cw / (double)ch)));
            resizedWidths[n] = resizedW;
            var resized = OcrScale.Resize(pixels, cw, ch, resizedW, H);
            var offset = n * 3 * plane;
            for (var y = 0; y < H; y++)
            {
                for (var x = 0; x < resizedW; x++)
                {
                    var source = (y * resizedW + x) * 4;
                    for (var c = 0; c < 3; c++)
                    {
                        data[offset + c * plane + y * imgW + x] = (resized[source + c] / 255f - 0.5f) / 0.5f;
                    }
                }
            }
        }

        using var input = OrtValue.CreateTensorValueFromMemory(data, [crops.Count, 3, H, imgW]);
        using var outputs = _rec.Run(_run, _recInput, [input], _rec.OutputNames);
        var shape = outputs[0].GetTensorTypeAndShape().Shape;
        var steps = (int)shape[1];
        var classes = (int)shape[2];
        var probs = outputs[0].GetTensorDataAsSpan<float>();
        var results = new List<RecResult>();
        for (var n = 0; n < crops.Count; n++)
        {
            var text = new StringBuilder();
            var first = new List<int>();
            var lastFrame = new List<int>();
            var last = -1;
            double total = 0;
            var kept = 0;
            for (var t = 0; t < steps; t++)
            {
                var row = probs.Slice((n * steps + t) * classes, classes);
                var best = 0;
                for (var k = 1; k < classes; k++)
                {
                    if (row[k] > row[best])
                    {
                        best = k;
                    }
                }

                if (best != 0 && best != last)
                {
                    var symbol = best - 1 < _dict.Length ? _dict[best - 1] : " ";
                    text.Append(symbol);
                    for (var s = 0; s < symbol.Length; s++)
                    {
                        first.Add(t);
                        lastFrame.Add(t);
                    }

                    total += row[best];
                    kept++;
                }
                else if (best != 0 && best == last && lastFrame.Count > 0)
                {
                    lastFrame[^1] = t;
                }

                last = best;
            }

            // 帧 → 行图的横坐标：一帧占输入宽 imgW / steps，输入里有字的是前 resizedW 列，再按行图宽缩回去
            var toCrop = imgW / (double)steps * crops[n].Width / resizedWidths[n];
            var centers = first.Select((f, k) => (f + lastFrame[k] + 1) / 2.0 * toCrop).ToArray();
            results.Add(new RecResult(text.ToString(), kept == 0 ? 0 : (float)(total / kept), centers));
        }

        return results;
    }

    public void Dispose()
    {
        _det.Dispose();
        _rec.Dispose();
        _run.Dispose();
    }
}
