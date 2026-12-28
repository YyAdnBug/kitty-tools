// 框的核对（--boxes）：同一张图，App 现在的 Windows 识字给的行框 / 词框（照 OcrService：词框并成行框、斜了转回去、放大重认按倍数换回）
// 对 PP-OCR 收紧到墨迹的行框和按 CTC 推出来的词框：每一行找交并比最大的那行，报交并比和高度比；再看 OcrText.Groups 分出几段、
// Redaction.Boxes 找到几处号码、钉图选字全选出来的字。画一张图：绿 = Windows 行框，红 = PP-OCR 行框，蓝 = PP-OCR 词框，黄 = 打码区域。
using KittyTools.Core;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage;
using Windows.Storage.Streams;
using CoreOcrLine = KittyTools.Core.OcrLine;

internal static class BoxCheck
{
    public static async Task RunAsync(string root, List<(string Name, byte[] Bgra, int Width, int Height)> images, PaddleOcr paddle, OcrEngine win)
    {
        var outDir = Path.Combine(root, "results", "boxes");
        Directory.CreateDirectory(outDir);
        var allIouTight = new List<double>();
        var allIouDet = new List<double>();
        var allHeightTight = new List<double>();
        var allHeightDet = new List<double>();
        foreach (var (name, bgra, width, height) in images)
        {
            var winLines = await WinLinesAsync(win, bgra, width, height);
            var paddleLines = paddle.Recognize(bgra, width, height);
            var core = paddleLines.Select(line => new CoreOcrLine(line.Text, line.Box, line.Words)).ToList();
            var iouTight = new List<double>();
            var iouDet = new List<double>();
            foreach (var line in paddleLines)
            {
                var best = winLines.Select(w => (Line: w, Iou: Iou(w.Box, line.Box))).OrderByDescending(x => x.Iou).FirstOrDefault();
                if (best.Iou <= 0.1)
                {
                    continue;
                }

                iouTight.Add(best.Iou);
                iouDet.Add(Iou(best.Line.Box, line.DetBox));
                allHeightTight.Add(line.Box.Height / best.Line.Box.Height);
                allHeightDet.Add(line.DetBox.Height / best.Line.Box.Height);
            }

            allIouTight.AddRange(iouTight);
            allIouDet.AddRange(iouDet);
            var redactWin = Redaction.Boxes(winLines, 2026);
            var redactPaddle = Redaction.Boxes(core, 2026);
            var words = PinTextSelection.Flatten(core);
            var selected = words.Count == 0 ? string.Empty : PinTextSelection.Text(words, 0, words.Count - 1);
            Console.WriteLine($"{name,-20} lines win {winLines.Count,2} pp {paddleLines.Count,2} | paragraphs win {OcrText.Groups(winLines).Count,2} pp {OcrText.Groups(core).Count,2} | " +
                              $"IoU tight {Median(iouTight):F2} det {Median(iouDet):F2} | redact win {redactWin.Count} pp {redactPaddle.Count} | words {words.Count}");
            if (name.StartsWith("16_", StringComparison.Ordinal) || name.StartsWith("01_", StringComparison.Ordinal))
            {
                Console.WriteLine("   pin select-all: " + selected.Replace("\n", " ⏎ "));
                foreach (var box in redactPaddle)
                {
                    Console.WriteLine($"   redact pp {box.X:F0},{box.Y:F0} {box.Width:F0}x{box.Height:F0}");
                }

                foreach (var box in redactWin)
                {
                    Console.WriteLine($"   redact win {box.X:F0},{box.Y:F0} {box.Width:F0}x{box.Height:F0}");
                }
            }

            var canvas = (byte[])bgra.Clone();
            foreach (var line in winLines)
            {
                Draw(canvas, width, height, line.Box, 0, 170, 0);
            }

            foreach (var line in paddleLines)
            {
                Draw(canvas, width, height, line.Box, 220, 0, 0);
                foreach (var word in line.Words)
                {
                    Draw(canvas, width, height, Inset(word.Box, 1), 0, 80, 255);
                }
            }

            foreach (var box in redactPaddle)
            {
                Draw(canvas, width, height, Inset(box, -3), 255, 200, 0);
            }

            await SavePngAsync(Path.Combine(outDir, name + ".png"), canvas, width, height);
        }

        Console.WriteLine($"ALL: IoU with Windows boxes — tight median {Median(allIouTight):F2}, det box median {Median(allIouDet):F2}; " +
                          $"height ratio — tight {Median(allHeightTight):F2}, det box {Median(allHeightDet):F2} (n={allIouTight.Count})");
    }

    /// <summary>OcrService.RecognizeAsync 给行和词的那一段（简体中文引擎）。</summary>
    private static async Task<List<CoreOcrLine>> WinLinesAsync(OcrEngine engine, byte[] bgra, int width, int height)
    {
        var result = await OnceAsync(engine, bgra, width, height);
        var scale = 1.0;
        var count = result.Lines.Sum(line => line.Words.Count);
        var average = count == 0 ? 0 : result.Lines.Sum(line => line.Words.Sum(word => word.BoundingRect.Height)) / count;
        var factor = OcrScale.Factor(average, width, height, (int)OcrEngine.MaxImageDimension);
        if (factor > 1)
        {
            var lw = (int)Math.Round(width * factor);
            var lh = (int)Math.Round(height * factor);
            var retry = await OnceAsync(engine, OcrScale.Resize(bgra, width, height, lw, lh), lw, lh);
            if (retry.Lines.Count > 0)
            {
                result = retry;
                scale = (double)lw / width;
            }
        }

        var angle = result.TextAngle ?? 0;
        RectD Straight(RectD box) => OcrScale.Unrotate(box, angle, width * scale / 2, height * scale / 2);
        var lines = new List<CoreOcrLine>();
        foreach (var line in result.Lines)
        {
            var lineText = line.Words.Count > 0
                ? OcrText.JoinWords(line.Words.Select(word => (word.Text, word.BoundingRect.X, word.BoundingRect.X + word.BoundingRect.Width, word.BoundingRect.Height)).ToList())
                : line.Text;
            var text = OcrText.RemoveCjkSpaces(lineText.Trim());
            if (text.Length == 0)
            {
                continue;
            }

            double left = double.MaxValue, top = double.MaxValue, right = 0, bottom = 0;
            foreach (var word in line.Words)
            {
                left = Math.Min(left, word.BoundingRect.X);
                top = Math.Min(top, word.BoundingRect.Y);
                right = Math.Max(right, word.BoundingRect.X + word.BoundingRect.Width);
                bottom = Math.Max(bottom, word.BoundingRect.Y + word.BoundingRect.Height);
            }

            var box = Straight(RectD.FromLtrb(left, top, right, bottom));
            var words = line.Words.Select(word => Straight(new RectD(word.BoundingRect.X, word.BoundingRect.Y, word.BoundingRect.Width, word.BoundingRect.Height)))
                .Zip(line.Words, (b, word) => new KittyTools.Core.OcrWord(word.Text, RectD.FromLtrb(b.X / scale, b.Y / scale, b.Right / scale, b.Bottom / scale)))
                .ToList();
            lines.Add(new CoreOcrLine(text, RectD.FromLtrb(box.X / scale, box.Y / scale, box.Right / scale, box.Bottom / scale), words));
        }

        return lines;
    }

    private static async Task<OcrResult> OnceAsync(OcrEngine engine, byte[] pixels, int width, int height)
    {
        var writer = new DataWriter();
        writer.WriteBytes(pixels);
        using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(), BitmapPixelFormat.Bgra8, width, height, BitmapAlphaMode.Premultiplied);
        return await engine.RecognizeAsync(bitmap);
    }

    private static double Iou(RectD a, RectD b)
    {
        var w = Math.Min(a.Right, b.Right) - Math.Max(a.X, b.X);
        var h = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Y, b.Y);
        if (w <= 0 || h <= 0)
        {
            return 0;
        }

        var inter = w * h;
        return inter / (a.Width * a.Height + b.Width * b.Height - inter);
    }

    private static double Median(List<double> values)
    {
        if (values.Count == 0)
        {
            return double.NaN;
        }

        var sorted = values.Order().ToList();
        return sorted[sorted.Count / 2];
    }

    private static RectD Inset(RectD box, double by) => RectD.FromLtrb(box.X + by, box.Y + by, box.Right - by, box.Bottom - by);

    private static void Draw(byte[] canvas, int width, int height, RectD box, byte r, byte g, byte b)
    {
        var x0 = Math.Clamp((int)Math.Round(box.X), 0, width - 1);
        var y0 = Math.Clamp((int)Math.Round(box.Y), 0, height - 1);
        var x1 = Math.Clamp((int)Math.Round(box.Right) - 1, 0, width - 1);
        var y1 = Math.Clamp((int)Math.Round(box.Bottom) - 1, 0, height - 1);
        void Put(int x, int y)
        {
            var i = (y * width + x) * 4;
            canvas[i] = b;
            canvas[i + 1] = g;
            canvas[i + 2] = r;
            canvas[i + 3] = 255;
        }

        for (var x = x0; x <= x1; x++)
        {
            Put(x, y0);
            Put(x, y1);
        }

        for (var y = y0; y <= y1; y++)
        {
            Put(x0, y);
            Put(x1, y);
        }
    }

    private static async Task SavePngAsync(string path, byte[] bgra, int width, int height)
    {
        var folder = await StorageFolder.GetFolderFromPathAsync(Path.GetFullPath(Path.GetDirectoryName(path)!));
        var file = await folder.CreateFileAsync(Path.GetFileName(path), CreationCollisionOption.ReplaceExisting);
        using var stream = await file.OpenAsync(FileAccessMode.ReadWrite);
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)width, (uint)height, 96, 96, bgra);
        await encoder.FlushAsync();
    }
}
