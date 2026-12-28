// 识字对比试验：同一批截图，分别用 App 现在的识字路径（Windows.Media.Ocr + OcrScale 放大重认 + OcrText 整理，抄自 OcrService.RecognizeAsync）
// 和 PP-OCRv6 tiny / small（ONNX Runtime）认，量字错率、耗时、内存。一次运行只跑一个引擎（内存、冷启动各算各的）。
// 用法：OcrHarness --engine=win|tiny|small --root=<草稿目录> [--threads=N] [--repeat=3] [--detscale=1] [--tag=名字]
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using KittyTools.Core;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage;
using Windows.Storage.Streams;

var options = args.Where(a => a.StartsWith("--", StringComparison.Ordinal))
    .Select(a => a[2..].Split('=', 2))
    .ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : "1");
var engineName = options.GetValueOrDefault("engine", "win");
var root = options["root"];
var threads = int.Parse(options.GetValueOrDefault("threads", "0"));
var repeat = int.Parse(options.GetValueOrDefault("repeat", "3"));
var detScale = double.Parse(options.GetValueOrDefault("detscale", "1"), System.Globalization.CultureInfo.InvariantCulture);
var tag = options.GetValueOrDefault("tag", engineName + (threads > 0 ? $"-t{threads}" : string.Empty) + (detScale != 1 ? $"-d{detScale}" : string.Empty));
var only = options.GetValueOrDefault("only");
var boxes = options.ContainsKey("boxes");
var batch = int.Parse(options.GetValueOrDefault("batch", "6"));
var arena = options.GetValueOrDefault("arena", "1") == "1";
var shrink = options.GetValueOrDefault("shrink", "0") == "1";
var detModel = options.GetValueOrDefault("det", engineName);
var recModel = options.GetValueOrDefault("rec", engineName);

// 标准答案：<图的目录>/gt.json，{ 图名: [一行一行的字] }
var imageDir = options.GetValueOrDefault("images", Path.Combine(root, "fixtures"));
var gt = new Dictionary<string, string>();
using (var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(imageDir, "gt.json"))))
{
    foreach (var item in doc.RootElement.EnumerateObject())
    {
        gt[item.Name] = string.Join("\n", item.Value.EnumerateArray().Select(x => x.GetString()));
    }
}

// 图先全部解好放内存里（不算进识字的时间）
var images = new List<(string Name, byte[] Bgra, int Width, int Height)>();
foreach (var path in Directory.GetFiles(imageDir).Where(p => p.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)).Order())
{
    var name = Path.GetFileNameWithoutExtension(path);
    if (!gt.ContainsKey(name) || (only is not null && !name.StartsWith(only, StringComparison.Ordinal)))
    {
        continue;
    }

    var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path));
    using var stream = await file.OpenReadAsync();
    var decoder = await BitmapDecoder.CreateAsync(stream);
    var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, new BitmapTransform(),
        ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
    images.Add((name, pixels.DetachPixelData(), (int)decoder.PixelWidth, (int)decoder.PixelHeight));
}

if (boxes)
{
    var models = Path.Combine(root, "harness", "models");
    using var dictDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(models, "small_dict.json")));
    var dict = dictDoc.RootElement.EnumerateArray().Select(x => x.GetString()!).ToArray();
    using var checker = new PaddleOcr(Path.Combine(models, "small_det.onnx"), Path.Combine(models, "small_rec.onnx"), dict, 0.2f, 0.45f, 1.4f, 4, true, true) { Batch = 1 };
    var engine = OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("zh-Hans-CN"))!;
    await BoxCheck.RunAsync(root, images, checker, engine);
    return;
}

long Private()
{
    GC.Collect();
    GC.WaitForPendingFinalizers();
    GC.Collect();
    using var self = Process.GetCurrentProcess();
    return self.PrivateMemorySize64;
}

var memStart = Private();
var clock = Stopwatch.StartNew();
OcrEngine? win = null;
PaddleOcr? paddle = null;
if (engineName == "win")
{
    win = OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("zh-Hans-CN")) ?? throw new InvalidOperationException("no zh-Hans OCR");
}
else
{
    var models = Path.Combine(root, "harness", "models");
    using var dictDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(models, recModel + "_dict.json")));
    var dict = dictDoc.RootElement.EnumerateArray().Select(x => x.GetString()!).ToArray();
    var boxThresh = detModel == "tiny" ? 0.4f : 0.45f;
    paddle = new PaddleOcr(Path.Combine(models, detModel + "_det.onnx"), Path.Combine(models, recModel + "_rec.onnx"), dict, 0.2f, boxThresh, 1.4f, threads, arena, shrink)
    {
        DetScale = detScale,
        Batch = batch,
    };
}

var loadMs = clock.Elapsed.TotalMilliseconds;
var memLoaded = Private();

async Task<string> RunAsync(byte[] bgra, int width, int height)
{
    if (win is not null)
    {
        return await WinOcr.RecognizeAsync(win, bgra, width, height);
    }

    return string.Join("\n", paddle!.Recognize(bgra, width, height).Select(line => line.Text));
}

// 第一次（冷）
clock.Restart();
await RunAsync(images[0].Bgra, images[0].Width, images[0].Height);
var firstMs = clock.Elapsed.TotalMilliseconds;

var results = new List<(string Name, string Text, double Ms, int Strict, int Loose, int GtStrict, int GtLoose, double DetMs, double RecMs, int Lines)>();
foreach (var (name, bgra, width, height) in images)
{
    string? text = null;
    var times = new List<double>();
    var dets = new List<double>();
    var recs = new List<double>();
    for (var i = 0; i < repeat; i++)
    {
        clock.Restart();
        var output = await RunAsync(bgra, width, height);
        times.Add(clock.Elapsed.TotalMilliseconds);
        dets.Add(paddle?.DetMs ?? 0);
        recs.Add(paddle?.RecMs ?? 0);
        text ??= output;
    }

    times.Sort();
    dets.Sort();
    recs.Sort();
    var truth = gt[name];
    results.Add((name, text!, times[times.Count / 2],
        Metrics.Distance(Metrics.Strict(text!), Metrics.Strict(truth)),
        Metrics.Distance(Metrics.Loose(text!), Metrics.Loose(truth)),
        Metrics.Strict(truth).Length, Metrics.Loose(truth).Length, dets[dets.Count / 2], recs[recs.Count / 2], paddle?.Lines ?? 0));
}

var memAfter = Private();
long peak;
using (var self = Process.GetCurrentProcess())
{
    peak = self.PeakWorkingSet64;
}

paddle?.Dispose();

// 结果
var outDir = Path.Combine(root, "results");
Directory.CreateDirectory(outDir);
using (var stream = File.Create(Path.Combine(outDir, tag + ".json")))
using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
{
    json.WriteStartObject();
    json.WriteString("tag", tag);
    json.WriteString("engine", engineName);
    json.WriteNumber("threads", threads);
    json.WriteNumber("batch", batch);
    json.WriteBoolean("arena", arena);
    json.WriteNumber("loadMs", loadMs);
    json.WriteNumber("firstMs", firstMs);
    json.WriteNumber("memStartMB", memStart / 1048576.0);
    json.WriteNumber("memLoadedMB", memLoaded / 1048576.0);
    json.WriteNumber("memAfterMB", memAfter / 1048576.0);
    json.WriteNumber("peakWorkingSetMB", peak / 1048576.0);
    json.WriteStartArray("images");
    foreach (var r in results)
    {
        json.WriteStartObject();
        json.WriteString("name", r.Name);
        json.WriteNumber("ms", r.Ms);
        json.WriteNumber("detMs", r.DetMs);
        json.WriteNumber("recMs", r.RecMs);
        json.WriteNumber("lines", r.Lines);
        json.WriteNumber("strict", r.Strict);
        json.WriteNumber("loose", r.Loose);
        json.WriteNumber("gtStrict", r.GtStrict);
        json.WriteNumber("gtLoose", r.GtLoose);
        json.WriteString("text", r.Text);
        json.WriteEndObject();
    }

    json.WriteEndArray();
    json.WriteEndObject();
}

var strictTotal = results.Sum(r => r.Strict) / (double)results.Sum(r => r.GtStrict);
var looseTotal = results.Sum(r => r.Loose) / (double)results.Sum(r => r.GtLoose);
Console.WriteLine($"{tag}: strict CER {strictTotal:P1}, loose CER {looseTotal:P1}, load {loadMs:F0} ms, first {firstMs:F0} ms, " +
                  $"median per image {results.Select(r => r.Ms).Order().ElementAt(results.Count / 2):F0} ms, " +
                  $"private {memStart / 1048576.0:F0} → {memLoaded / 1048576.0:F0} → {memAfter / 1048576.0:F0} MB, peak WS {peak / 1048576.0:F0} MB");
foreach (var r in results)
{
    Console.WriteLine($"  {r.Name,-20} {r.Ms,7:F0} ms (det {r.DetMs:F0} rec {r.RecMs:F0}, {r.Lines} lines)  strict {r.Strict,3}/{r.GtStrict,-4} loose {r.Loose,3}/{r.GtLoose}");
}

internal static class WinOcr
{
    /// <summary>OcrService.RecognizeAsync 的识字那一段（引擎固定简体中文、不接行，同 App 默认）。</summary>
    public static async Task<string> RecognizeAsync(OcrEngine engine, byte[] bgra, int width, int height)
    {
        var maximum = (int)OcrEngine.MaxImageDimension;
        var result = await RecognizeOnceAsync(engine, bgra, width, height);
        var factor = OcrScale.Factor(AverageWordHeight(result), width, height, maximum);
        if (factor > 1)
        {
            var largerWidth = (int)Math.Round(width * factor);
            var largerHeight = (int)Math.Round(height * factor);
            var larger = OcrScale.Resize(bgra, width, height, largerWidth, largerHeight);
            var retry = await RecognizeOnceAsync(engine, larger, largerWidth, largerHeight);
            if (retry.Lines.Count > 0)
            {
                result = retry;
            }
        }

        var lines = new List<string>();
        foreach (var line in result.Lines)
        {
            var lineText = line.Words.Count > 0
                ? OcrText.JoinWords(line.Words.Select(word => (word.Text, word.BoundingRect.X, word.BoundingRect.X + word.BoundingRect.Width, word.BoundingRect.Height)).ToList())
                : line.Text;
            var text = OcrText.RemoveCjkSpaces(lineText.Trim());
            if (text.Length > 0)
            {
                lines.Add(text);
            }
        }

        return OcrText.Text(lines.Select(text => new KittyTools.Core.OcrLine(text, default)).ToList(), joined: false);
    }

    private static async Task<OcrResult> RecognizeOnceAsync(OcrEngine engine, byte[] pixels, int width, int height)
    {
        var writer = new DataWriter();
        writer.WriteBytes(pixels);
        using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(), BitmapPixelFormat.Bgra8, width, height, BitmapAlphaMode.Premultiplied);
        return await engine.RecognizeAsync(bitmap);
    }

    private static double AverageWordHeight(OcrResult result)
    {
        double total = 0;
        var count = 0;
        foreach (var line in result.Lines)
        {
            foreach (var word in line.Words)
            {
                total += word.BoundingRect.Height;
                count++;
            }
        }

        return count == 0 ? 0 : total / count;
    }
}

internal static class Metrics
{
    /// <summary>贴出去的样子：只去掉空白。</summary>
    public static string Strict(string text) => new(text.Where(ch => !char.IsWhiteSpace(ch)).ToArray());

    /// <summary>只看字认没认对：全半角、引号、破折号、句号这些写法不算错（NFKC + 几个映射），再去空白。</summary>
    public static string Loose(string text)
    {
        var builder = new StringBuilder();
        foreach (var ch in text.Normalize(NormalizationForm.FormKC))
        {
            if (char.IsWhiteSpace(ch))
            {
                continue;
            }

            builder.Append(ch switch
            {
                '“' or '”' or '„' or '″' => '"',
                '‘' or '’' or '′' => '\'',
                '—' or '–' or '−' or '‐' or '‑' => '-',
                '〜' => '~',
                '・' or '•' => '·',
                '。' => '.',
                _ => ch,
            });
        }

        return builder.ToString();
    }

    public static int Distance(string a, string b)
    {
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
        {
            previous[j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }
}
