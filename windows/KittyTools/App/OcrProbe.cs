// 识字的自检（PLAN-v59 §3.7）：`--ocr-probe=<图的目录>`（只在测试档），以后换模型、调参数拿它回归。
// 目录里是 *.png / *.jpg 和 gt.json（{ 图名: [一行一行的字] }），就拿 windows/reference/ppocr/fixtures 跑。每张图随包的 PP-OCR 和系统识字各认一遍
// （走真的 OcrService，引擎用 KITTY_OCR_ENGINE 切），量：字错率（严格 = 只去空白；宽松 = 再把全半角、引号方向、破折号当成一样；带空格 = 空格也算字，
// 看补的空格多不多）、耗时、行数、段数、行框和系统识字的交并比、一键打码找到几处；再把每行单独框紧了认一遍（用户框一行、框一个词的样子）。
// 结果写 report.md 和 <图名>-boxes.png（绿 = 系统的行框，红 = PP-OCR 的行框，蓝 = PP-OCR 的词框，黄 = 打码），写在 --ocr-probe-out=<目录>，
// 没给就在 %TEMP%\kitty-ocr-probe。验收数不够时退出码 6，跑完就退。
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Text;
using Windows.Graphics.DirectX;
using Windows.UI;

namespace KittyTools;

internal static class OcrProbe
{
    private const string ArgumentPrefix = "--ocr-probe=";
    private const string OutputPrefix = "--ocr-probe-out=";

    /// <summary>「引擎用不了」的退出码：--smoke 和这个探针共用（1–5 在 ShellRuntime 里都有主了）。</summary>
    public const int FailedExitCode = 6;

    private const string SampleText = "识字自检 Kitty Tools 2026";

    public static string? DirectoryFrom(string[] args)
        => Paths.IsTestProfile ? Argument(args, ArgumentPrefix) : null;

    private static string? Argument(string[] args, string prefix)
        => args.FirstOrDefault(arg => arg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) is { } found && found.Length > prefix.Length
            ? Path.GetFullPath(found[prefix.Length..])
            : null;

    private sealed record Picture(string Name, string[] Truth, byte[] Bgra, int Width, int Height);

    private sealed record Result(IReadOnlyList<OcrLine> Lines, double Milliseconds)
    {
        public string Text => string.Join('\n', Lines.Select(line => line.Text));
    }

    public static async Task RunAsync(string directory)
    {
        var output = Argument(Environment.GetCommandLineArgs(), OutputPrefix) ?? Path.Combine(Path.GetTempPath(), "kitty-ocr-probe");
        Directory.CreateDirectory(output);
        var report = new StringBuilder("# 识字自检（PLAN-v59 §3.7）\n\n");
        var failures = 0;
        void Check(bool ok, string text)
        {
            failures += ok ? 0 : 1;
            report.Append(ok ? "- ok " : "- **不对** ").Append(text).Append('\n');
        }

        try
        {
            var pictures = await LoadAsync(directory);
            Force("paddle");
            var load = PaddleOcr.CheckLoads();
            var first = await RecognizeAsync(pictures[0], 1);
            report.Append($"线程 {Environment.GetEnvironmentVariable("KITTY_OCR_THREADS") ?? "默认"}，建会话 {load:F0} ms，第一张（连建会话）{first.Milliseconds:F0} ms\n\n");
            report.Append("| 图 | 字数 | PP-OCR 错（严格 / 宽松 / 带空格） | 耗时 | 行 | 段 | 打码 | 系统识字错（严格 / 宽松） | 耗时 | 行 | 段 | 打码 | 行框交并比 |\n");
            report.Append("|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
            var paddle = new List<Result>();
            var windows = new List<Result>();
            var overlaps = new List<double>();
            foreach (var picture in pictures)
            {
                Force("paddle");
                var ours = await RecognizeAsync(picture, 3);
                Force("windows");
                var system = await RecognizeAsync(picture, 3);
                paddle.Add(ours);
                windows.Add(system);
                var matched = ours.Lines.Select(line => system.Lines.Select(other => Overlap(other.Box, line.Box)).DefaultIfEmpty().Max()).Where(value => value > 0.1).ToList();
                overlaps.AddRange(matched);
                var (mine, theirs) = (Errors(picture, ours), Errors(picture, system));
                report.Append($"| {picture.Name} | {mine.Length} | {mine.Strict} / {mine.Loose} / {mine.Spaced} | {ours.Milliseconds:F0} | {ours.Lines.Count} | {OcrText.Groups(ours.Lines).Count} | {Redaction.Boxes(ours.Lines).Count} | " +
                              $"{theirs.Strict} / {theirs.Loose} | {system.Milliseconds:F0} | {system.Lines.Count} | {OcrText.Groups(system.Lines).Count} | {Redaction.Boxes(system.Lines).Count} | {Median(matched):F2} |\n");
                await DrawBoxesAsync(picture, ours.Lines, system.Lines, Path.Combine(output, $"{picture.Name}-boxes.png"));
            }

            report.Append('\n');
            var rate = Rate(pictures, paddle);
            var systemRate = Rate(pictures, windows);
            Check(rate.Strict <= 0.01, $"总字错率 {rate.Strict:P2}（宽松 {rate.Loose:P2}、带空格 {rate.Spaced:P2}），要 ≤ 1%；系统识字 {systemRate.Strict:P1}（宽松 {systemRate.Loose:P1}）");
            Check(Median(overlaps) >= 0.9, $"行框和系统识字的交并比中位数 {Median(overlaps):F2}（{overlaps.Count} 行），要 ≥ 0.9");
            report.Append($"- 一张图的耗时中位数：PP-OCR {Median(paddle.Select(result => result.Milliseconds)):F0} ms，系统识字 {Median(windows.Select(result => result.Milliseconds)):F0} ms\n");
            for (var index = 0; index < pictures.Count; index++)
            {
                if (pictures[index].Name.Contains("redact", StringComparison.Ordinal))
                {
                    Check(Redaction.Boxes(paddle[index].Lines).Count == 4, $"{pictures[index].Name}：一键打码找到 {Redaction.Boxes(paddle[index].Lines).Count} 处，要 4 处");
                }
            }

            Force("paddle");
            await TightAsync(pictures, paddle, report);
            var (alone, between, behind) = await InterleavedAsync();
            Check(between < behind / 2, $"后台在认一张大图（{behind:F0} ms）时插一张小图：{between:F0} ms（单独认 {alone:F0} ms），不用等它认完");
            report.Append("\n## 认出来的字（和答案不一样的行）\n\n");
            for (var index = 0; index < pictures.Count; index++)
            {
                Differences(pictures[index], paddle[index], report);
            }

            // 缩进、空行、分列都是照行框的位置算的（OcrCode、OcrTable，PLAN-v64），换了引擎框会变：两边的都写出来看
            report.Append("\n## 排成代码、表格的（PP-OCR，后面是系统识字）\n");
            for (var index = 0; index < pictures.Count; index++)
            {
                foreach (var lines in new[] { paddle[index].Lines, windows[index].Lines })
                {
                    if ((OcrCode.CodeText(lines) ?? (OcrTable.Rows(lines) is { } rows ? OcrTable.Tsv(rows) : null)) is { } laid)
                    {
                        report.Append($"\n{pictures[index].Name}\n\n```\n{laid}\n```\n");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Check(false, $"出错 {ex.GetType().Name} {ex.Message}");
        }
        finally
        {
            report.Append($"\n**{(failures == 0 ? "全过" : $"{failures} 条不对")}**\n");
            await File.WriteAllTextAsync(Path.Combine(output, "report.md"), report.ToString());
            Log.Info($"ocr-probe done failures={failures}");
            Environment.Exit(failures == 0 ? 0 : FailedExitCode);
        }
    }

    /// <summary>--smoke、内存探针用：自己画一行字真认一遍，认对了才算（打出来的包缺模型、缺 DLL、模型和字表不是一套都在这儿露馅）。</summary>
    public static async Task<bool> SampleReadsAsync()
    {
        try
        {
            var load = PaddleOcr.CheckLoads();
            var (bgra, width, height) = DrawSample(640, 180);
            var lines = await PaddleOcr.RecognizeAsync(bgra, width, height);
            var ok = lines is { Count: 3 } && lines.All(line => line.Text == SampleText);
            Log.Info($"smoke.ocr ok={ok} load={load:F0}ms lines={lines?.Count ?? -1}");
            return ok;
        }
        catch (Exception ex)
        {
            Log.Error("smoke.ocr-failed", ex);
            return false;
        }
    }

    /// <summary>白底黑字，同一句话 14 / 20 / 32 像素轮着排，排满为止（640 × 180 是三行）。</summary>
    public static (byte[] Bgra, int Width, int Height) DrawSample(int width, int height)
    {
        using var target = new CanvasRenderTarget(CanvasDevice.GetSharedDevice(), width, height, 96, DirectXPixelFormat.B8G8R8A8UIntNormalized, CanvasAlphaMode.Premultiplied);
        using (var session = target.CreateDrawingSession())
        {
            session.Clear(Color.FromArgb(255, 255, 255, 255));
            var sizes = new[] { 14f, 20f, 32f };
            var top = 20f;
            for (var index = 0; top + sizes[index % 3] * 1.5f < height; index++)
            {
                var size = sizes[index % 3];
                using var format = new CanvasTextFormat { FontFamily = "Microsoft YaHei UI", FontSize = size };
                session.DrawText(SampleText, 24, top, Color.FromArgb(255, 32, 32, 32), format);
                top += size * 2.2f;
            }
        }

        return (target.GetPixelBytes(), width, height);
    }

    /// <summary>整屏密字（2560 × 1440、58 行长句）：认得最慢的那种，--notice-screen-test 的「识别中…」拿它量。</summary>
    public static (byte[] Bgra, int Width, int Height) DrawDense()
    {
        const int width = 2560, height = 1440;
        const string sentence = "整屏密字 The quick brown fox jumps over 13 lazy dogs，每行都写满：日志 2026-12-31 17:44:27 smoke.ok；";
        using var target = new CanvasRenderTarget(CanvasDevice.GetSharedDevice(), width, height, 96, DirectXPixelFormat.B8G8R8A8UIntNormalized, CanvasAlphaMode.Premultiplied);
        using (var session = target.CreateDrawingSession())
        using (var format = new CanvasTextFormat { FontFamily = "Microsoft YaHei UI", FontSize = 15, WordWrapping = CanvasWordWrapping.NoWrap })
        {
            session.Clear(Color.FromArgb(255, 255, 255, 255));
            for (var line = 0; line < 58; line++)
            {
                session.DrawText($"{line:00} " + sentence + sentence + sentence, 20, 12 + line * 24, Color.FromArgb(255, 32, 32, 32), format);
            }
        }

        return (target.GetPixelBytes(), width, height);
    }

    private static void Force(string engine) => Environment.SetEnvironmentVariable("KITTY_OCR_ENGINE", engine);

    private static async Task<List<Picture>> LoadAsync(string directory)
    {
        using var truth = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(directory, "gt.json")));
        var pictures = new List<Picture>();
        foreach (var path in Directory.GetFiles(directory).Where(path => Path.GetExtension(path) is ".png" or ".jpg").Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileNameWithoutExtension(path);
            if (truth.RootElement.TryGetProperty(name, out var lines) && await ImageCodec.PngToBgraAsync(await File.ReadAllBytesAsync(path)) is { } image)
            {
                pictures.Add(new Picture(name, lines.EnumerateArray().Select(line => line.GetString()!).ToArray(), image.Bgra, image.Width, image.Height));
            }
        }

        return pictures;
    }

    private static async Task<Result> RecognizeAsync(Picture picture, int times)
    {
        IReadOnlyList<OcrLine> lines = [];
        var clocks = new List<double>();
        for (var run = 0; run < times; run++)
        {
            var clock = Stopwatch.StartNew();
            (_, lines) = await OcrService.RecognizeAsync(picture.Bgra, picture.Width, picture.Height, joined: false);
            clocks.Add(clock.Elapsed.TotalMilliseconds);
        }

        return new Result(lines, Median(clocks));
    }

    /// <summary>每行单独框紧了再认（四周留 0 / 3 / 8 像素），和整张认的比：用户只框一行、一个按钮时的样子。</summary>
    private static async Task TightAsync(List<Picture> pictures, List<Result> whole, StringBuilder report)
    {
        report.Append("\n## 只框一行\n\n| 四周留 | 行数 | 和整张认的一样 | 一个字都没认出 |\n|---|---|---|---|\n");
        var differences = new StringBuilder("\n四周留 3 像素时不一样的：\n\n");
        foreach (var margin in new[] { 0, 3, 8 })
        {
            var (total, same, empty) = (0, 0, 0);
            for (var index = 0; index < pictures.Count; index++)
            {
                var picture = pictures[index];
                // 一张最多 20 行（fixtures 里最多的那张正好 20）：整屏的图逐行重认要一分多钟
                foreach (var line in whole[index].Lines.Take(20))
                {
                    var left = Math.Max(0, (int)line.Box.X - margin);
                    var top = Math.Max(0, (int)line.Box.Y - margin);
                    var width = Math.Min(picture.Width, (int)Math.Ceiling(line.Box.Right) + margin) - left;
                    var height = Math.Min(picture.Height, (int)Math.Ceiling(line.Box.Bottom) + margin) - top;
                    var crop = new byte[width * height * 4];
                    for (var y = 0; y < height; y++)
                    {
                        Buffer.BlockCopy(picture.Bgra, ((top + y) * picture.Width + left) * 4, crop, y * width * 4, width * 4);
                    }

                    var (text, _) = await OcrService.RecognizeAsync(crop, width, height, joined: false);
                    total++;
                    same += Squeeze(text) == Squeeze(line.Text) ? 1 : 0;
                    empty += text.Length == 0 ? 1 : 0;
                    if (margin == 3 && Squeeze(text) != Squeeze(line.Text))
                    {
                        differences.Append($"- {picture.Name}：单独框 `{text}`，整张 `{line.Text}`\n");
                    }
                }
            }

            report.Append($"| {margin} | {total} | {same} | {empty} |\n");
        }

        report.Append(differences);
    }

    /// <summary>后台在认一张四十来行的图时插一张三行的（用户按了识字）：小图单独认多久、插进去多久、大图一共多久。</summary>
    private static async Task<(double Alone, double Between, double Behind)> InterleavedAsync()
    {
        var small = DrawSample(640, 180);
        var large = DrawSample(640, 2400);
        await PaddleOcr.RecognizeAsync(small.Bgra, small.Width, small.Height);
        var clock = Stopwatch.StartNew();
        await PaddleOcr.RecognizeAsync(small.Bgra, small.Width, small.Height);
        var alone = clock.Elapsed.TotalMilliseconds;
        clock.Restart();
        var background = PaddleOcr.RecognizeAsync(large.Bgra, large.Width, large.Height);
        await Task.Delay(300);
        var started = clock.Elapsed.TotalMilliseconds;
        await PaddleOcr.RecognizeAsync(small.Bgra, small.Width, small.Height);
        var between = clock.Elapsed.TotalMilliseconds - started;
        await background;
        return (alone, between, clock.Elapsed.TotalMilliseconds);
    }

    private static (int Strict, int Loose, int Spaced, int Length) Errors(Picture picture, Result result)
    {
        var truth = string.Join('\n', picture.Truth);
        return (Distance(Squeeze(result.Text), Squeeze(truth)), Distance(Loosen(result.Text), Loosen(truth)),
            Distance(Spaced(result.Text), Spaced(truth)), Squeeze(truth).Length);
    }

    private static (double Strict, double Loose, double Spaced) Rate(List<Picture> pictures, List<Result> results)
    {
        var errors = pictures.Zip(results, Errors).ToList();
        double length = errors.Sum(error => error.Length);
        return (errors.Sum(error => error.Strict) / length, errors.Sum(error => error.Loose) / length, errors.Sum(error => error.Spaced) / length);
    }

    /// <summary>答案里没有、认出来有的行（整行比，去掉空白；空白不一样的也列出来）。</summary>
    private static void Differences(Picture picture, Result result, StringBuilder report)
    {
        foreach (var line in result.Lines.Where(line => !picture.Truth.Any(truth => Spaced(truth) == Spaced(line.Text))))
        {
            var nearest = picture.Truth.MinBy(truth => Distance(Spaced(truth), Spaced(line.Text)));
            report.Append($"- {picture.Name}：`{line.Text}`，答案 `{nearest}`\n");
        }
    }

    private static string Squeeze(string text) => string.Concat(text.Where(ch => !char.IsWhiteSpace(ch)));

    private static string Spaced(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>只看字认没认对：全半角、引号方向、破折号的写法不算错。</summary>
    private static string Loosen(string text) => string.Concat(text.Normalize(NormalizationForm.FormKC).Where(ch => !char.IsWhiteSpace(ch)).Select(ch => ch switch
    {
        '\u201C' or '\u201D' => '"',
        '\u2018' or '\u2019' => '\'',
        '\u2014' or '\u2013' => '-',
        '\u3002' => '.',
        '\u30FB' or '\u2022' => '\u00B7',
        _ => ch,
    }));

    /// <summary>编辑距离。</summary>
    private static int Distance(string a, string b)
    {
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var corner = row[0];
            row[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var above = row[j];
                row[j] = Math.Min(Math.Min(row[j - 1], above) + 1, corner + (a[i - 1] == b[j - 1] ? 0 : 1));
                corner = above;
            }
        }

        return row[^1];
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        return sorted.Count == 0 ? 0 : sorted[sorted.Count / 2];
    }

    private static double Overlap(RectD a, RectD b)
    {
        var width = Math.Min(a.Right, b.Right) - Math.Max(a.X, b.X);
        var height = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Y, b.Y);
        return width <= 0 || height <= 0 ? 0 : width * height / (a.Width * a.Height + b.Width * b.Height - width * height);
    }

    private static async Task DrawBoxesAsync(Picture picture, IReadOnlyList<OcrLine> ours, IReadOnlyList<OcrLine> system, string path)
    {
        var canvas = (byte[])picture.Bgra.Clone();
        foreach (var line in system)
        {
            Outline(canvas, picture, line.Box, 0, 0xFF00AA00);
        }

        foreach (var line in ours)
        {
            Outline(canvas, picture, line.Box, 0, 0xFFDC0000);
            foreach (var word in line.Words ?? [])
            {
                Outline(canvas, picture, word.Box, 1, 0xFF0050FF);
            }
        }

        foreach (var box in Redaction.Boxes(ours))
        {
            Outline(canvas, picture, box, -3, 0xFFFFC800);
        }

        if (await ImageCodec.BgraToPngAsync(picture.Width, picture.Height, canvas) is { } png)
        {
            await File.WriteAllBytesAsync(path, png);
        }
    }

    private static void Outline(byte[] canvas, Picture picture, RectD box, double inset, uint argb)
    {
        var left = Math.Clamp((int)Math.Round(box.X + inset), 0, picture.Width - 1);
        var right = Math.Clamp((int)Math.Round(box.Right - inset) - 1, 0, picture.Width - 1);
        var top = Math.Clamp((int)Math.Round(box.Y + inset), 0, picture.Height - 1);
        var bottom = Math.Clamp((int)Math.Round(box.Bottom - inset) - 1, 0, picture.Height - 1);
        void Put(int x, int y) => BitConverter.TryWriteBytes(canvas.AsSpan((y * picture.Width + x) * 4, 4), argb);
        for (var x = left; x <= right; x++)
        {
            Put(x, top);
            Put(x, bottom);
        }

        for (var y = top; y <= bottom; y++)
        {
            Put(left, y);
            Put(right, y);
        }
    }
}
