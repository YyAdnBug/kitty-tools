// 识字的唯一入口。两个引擎：
// 1. 随包的 PP-OCRv6（PaddleOcr，PLAN-v59）：设置里的第一、第二语言它都认得就用它，不用装任何系统组件；
// 2. 系统的 Windows.Media.Ocr：退路——模型加载不了、这一次出错、用户的语言模型认不了（韩文、俄文……）时用。
//    超过 MaxImageDimension 先等比缩小；字太小时放大再认一遍、框得太小时补一圈背景（OcrScale，同 Text Grab）；中日韩文字之间的空格去掉。
//    引擎按「设置里的第一 / 第二语言」挑（Core OcrLanguages）：用户语言的识字引擎里只有英文时，中文是识别不出来的，
//    要按没装组件处理，而不是随便拿一个引擎硬认（第二版 §2 P3）。
// 两个给的都是（字，行框 + 词框），按行框切段、段内接行交给 Core 的 OcrText（和 mac 的 OCR.paragraphs / joiningLines 同一套规则）。
// 识字的几个入口（框选识字、截图工具栏、钉图、截图历史、长图标注）先过 CopyBarcodesAsync：有二维码 / 条码就拷码的内容（REVIEW R105）。
using KittyTools.Core;
using KittyTools.Core.Barcodes;
using KittyTools.Infrastructure;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;
using CoreOcrLine = KittyTools.Core.OcrLine;

namespace KittyTools;

internal static class OcrService
{
    /// <summary>有没有能用的引擎；随包的那个只看文件在不在、坏没坏，不为了判断去加载。</summary>
    public static bool HasEngine => UsesPaddle || PickEngine() is not null;

    /// <summary>这次识字用随包的引擎。测试档能用 KITTY_OCR_ENGINE=windows / paddle 强制一边（自检、排查用）。</summary>
    public static bool UsesPaddle
    {
        get
        {
            var forced = Paths.IsTestProfile ? Environment.GetEnvironmentVariable("KITTY_OCR_ENGINE") : null;
            var (first, second) = Languages();
            return forced != "windows" && PaddleOcr.Available &&
                   (forced == "paddle" || (OcrLanguages.BundledReads(first) && OcrLanguages.BundledReads(second)));
        }
    }

    /// <summary>马上要识字了（识字、截图翻译一开始框选）：先在后台把随包的引擎加载好。</summary>
    public static void Prewarm()
    {
        if (UsesPaddle)
        {
            PaddleOcr.Prewarm();
        }
    }

    /// <summary>装没装能用的识字组件，装着就记住（截图遮罩每次框选要问，建一个引擎十几毫秒；没装的每次重看，装好了马上认得）。</summary>
    public static bool Installed => _installed || (_installed = HasEngine);
    private static bool _installed;

    /// <summary>挑一个读得了用户语言的系统引擎（规则在 Core OcrLanguages，REVIEW R357）；没装返回 null，提示用 <see cref="ShowMissing"/>。</summary>
    private static OcrEngine? PickEngine()
    {
        try
        {
            var installed = OcrEngine.AvailableRecognizerLanguages;
            var tags = installed.Select(language => language.LanguageTag).ToList();
            var (first, second) = Languages();
            var readsSecond = (!L10n.IsEnglish && OcrLanguages.IsChinese(second)) ||
                              SettingsService.SystemLanguages().Any(tag => NewInstallDefaults.SystemLanguage(tag) == second);
            var picked = OcrLanguages.Pick(tags, first, second, readsSecond);
            // 换了才记：「认出来是乱码」的反馈，看这一行就知道用的哪个引擎、装了哪些
            var state = $"lang={picked ?? "none"} installed={string.Join(',', tags)}";
            if (state != _logged)
            {
                _logged = state;
                Log.Info($"ocr.engine {state}");
            }

            return picked is null ? null : OcrEngine.TryCreateFromLanguage(installed.First(language => language.LanguageTag == picked));
        }
        catch (Exception ex)
        {
            Log.Warn($"ocr.engine-failed {ex.GetType().Name}");
            return null;
        }
    }

    private static string? _logged;

    /// <summary>「没装某某识字组件」+「打开设置」：识字、截图翻译、钉图、截图历史、长图标注、资源管理器右键共用。</summary>
    public static void ShowMissing()
    {
        var (first, second) = Languages();
        var missing = OcrLanguages.Missing(first, second);
        var name = missing == Lang.ZhHans ? L10n.Id("ocr.chinese", "中文") : missing.DisplayTitle();
        // 不自己弹系统设置（PLAN-v8 H14）：提示上给「打开设置」
        NoticeHost.Show(
            T("没装{0}识字组件", name),
            T("设置 › 时间和语言 › 语言和区域 › {0} › 语言选项 › 光学字符识别", name),
            NoticeTone.Warning,
            NoticeActions.SystemSettings("ms-settings:regionlanguage"));
    }

    /// <summary>
    /// 识字抛了错：半路发现一个引擎都没有（随包的加载不了、系统的又没装）就照「没装」提示，别的说「识字失败」。
    /// </summary>
    public static void ShowFailed(Exception ex)
    {
        if (HasEngine)
        {
            NoticeHost.Show(T("识字失败"), ex.Message, NoticeTone.Error);
        }
        else
        {
            ShowMissing();
        }
    }

    private static (Lang First, Lang Second) Languages()
        => Langs.Pair(SettingsService.Current.TranslateFirstLanguage, SettingsService.Current.TranslateSecondLanguage);

    public static async Task<(string Text, IReadOnlyList<CoreOcrLine> Lines)> RecognizeAsync(
        byte[] bgra,
        int width,
        int height,
        bool joined = true,
        string separator = "\n")
    {
        var lines = UsesPaddle ? await PaddleOcr.RecognizeAsync(bgra, width, height) : null;
        if (lines is null)
        {
            // 拿字的入口都先看 HasEngine；走到这里还没有合适的，是一键打码：号码、邮箱用哪个引擎都认得，有就用
            var engine = PickEngine() ?? OcrEngine.TryCreateFromUserProfileLanguages();
            lines = engine is not null
                ? await RecognizeWithSystemAsync(engine, bgra, width, height)
                : await PaddleOcr.RecognizeAsync(bgra, width, height)
                  ?? throw new InvalidOperationException(T("没装可用的识字组件"));
        }

        return (OcrText.Text(lines, joined, separator), lines);
    }

    /// <summary>系统的识字。</summary>
    private static async Task<IReadOnlyList<CoreOcrLine>> RecognizeWithSystemAsync(OcrEngine engine, byte[] bgra, int width, int height)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var maximum = (int)OcrEngine.MaxImageDimension;
        var (pixels, scaledWidth, scaledHeight) = Fit(bgra, width, height, maximum);
        // 框得很小：先补一圈背景（OcrScale.Pad），框最后挪回来
        var margin = OcrScale.NeedsMargin(scaledWidth, scaledHeight) ? OcrScale.Margin : 0;
        if (margin > 0 && Math.Max(scaledWidth, scaledHeight) + margin * 2 <= maximum)
        {
            pixels = OcrScale.Pad(pixels, scaledWidth, scaledHeight, margin);
            scaledWidth += margin * 2;
            scaledHeight += margin * 2;
        }
        else
        {
            margin = 0;
        }

        var result = await RecognizeOnceAsync(engine, pixels, scaledWidth, scaledHeight);
        // 小字放大再认一遍（OcrScale）；放大后什么都没认出来就用第一遍的。框按放大倍数换回来。
        var scale = 1.0;
        var factor = OcrScale.Factor(AverageWordHeight(result), scaledWidth, scaledHeight, maximum);
        if (factor > 1)
        {
            await EnlargeAsync(factor);
        }

        // 小图还是一个字都没有：换几个倍数再认（OcrScale.Retries）
        foreach (var next in OcrScale.Retries(scaledWidth, scaledHeight, maximum))
        {
            if (result.Lines.Count > 0)
            {
                break;
            }

            await EnlargeAsync(next);
        }

        async Task EnlargeAsync(double factor)
        {
            var largerWidth = (int)Math.Round(scaledWidth * factor);
            var largerHeight = (int)Math.Round(scaledHeight * factor);
            var larger = await Task.Run(() => OcrScale.Resize(pixels, scaledWidth, scaledHeight, largerWidth, largerHeight));
            var retry = await RecognizeOnceAsync(engine, larger, largerWidth, largerHeight);
            if (retry.Lines.Count > 0)
            {
                result = retry;
                scale = (double)largerWidth / scaledWidth;
            }
        }

        // 判成斜的时框是摆正之后的坐标：绕识字那张图的中心转回去（OcrScale.Unrotate，PLAN-v20 A1）。
        var angle = result.TextAngle ?? 0;
        var centerX = scaledWidth * scale / 2;
        var centerY = scaledHeight * scale / 2;
        RectD Straight(RectD box) => OcrScale.Unrotate(box, angle, centerX, centerY);
        // 换回原图的坐标：除掉放大、减掉补的边；补过边的不许伸到图外
        RectD Back(RectD box)
        {
            double X(double x) => margin == 0 ? x / scale : Math.Clamp(x / scale - margin, 0, width);
            double Y(double y) => margin == 0 ? y / scale : Math.Clamp(y / scale - margin, 0, height);
            return RectD.FromLtrb(X(box.X), Y(box.Y), X(box.Right), Y(box.Bottom));
        }

        var lines = new List<CoreOcrLine>();
        foreach (var line in result.Lines)
        {
            // 词拼回一行：被拆开的短词合回去（PLAN-v26 O1）
            var lineText = line.Words.Count > 0
                ? OcrText.JoinWords(line.Words.Select(word => (word.Text, word.BoundingRect.X, word.BoundingRect.X + word.BoundingRect.Width, word.BoundingRect.Height)).ToList())
                : line.Text;
            var text = OcrText.RemoveCjkSpaces(lineText.Trim());
            if (text.Length == 0)
            {
                continue;
            }

            var box = Straight(Union(line));
            // 各个词的框（截图翻译认行内代码块、判断被长词挤断的行；PLAN-v16 S1b）
            var words = line.Words
                .Select(word => Straight(new RectD(word.BoundingRect.X, word.BoundingRect.Y, word.BoundingRect.Width, word.BoundingRect.Height)))
                .Zip(line.Words, (box, word) => new KittyTools.Core.OcrWord(word.Text, Back(box)))
                .ToList();
            lines.Add(new CoreOcrLine(text, Back(box), words));
        }

        Log.Info($"ocr.recognize engine=windows ms={clock.ElapsedMilliseconds} size={width}x{height} lines={lines.Count}");
        return lines;
    }

    /// <summary>
    /// 识字前先认码（REVIEW R105，同 mac 识字的「二维码优先」）：图里有二维码 / 条码，就把内容（几个码一行一个）拷进剪贴板、
    /// 记进剪贴板历史、提示「已复制二维码」，返回 true，不再识字；没有码返回 false，调用方照旧识字。
    /// 认码不用识字组件，所以放在「没装识字组件」的检查之前。在后台线程认，最多 1.5 秒（BarcodeReader 自己卡）。
    /// </summary>
    public static async Task<bool> CopyBarcodesAsync(byte[] bgra, int width, int height)
    {
        IReadOnlyList<string> codes;
        try
        {
            codes = await Task.Run(() => BarcodeReader.Read(bgra, width, height));
        }
        catch (Exception ex)
        {
            // 认码出错不挡识字：当没码
            Log.Error("ocr.barcode-failed", ex);
            return false;
        }

        // 码里可以有 U+0000：剪贴板的文字在 NUL 处就断了，历史里却是全文；先去掉，两边一样（REVIEW R105 审查第 5 条）
        var text = string.Join("\n", codes).Replace("\0", string.Empty, StringComparison.Ordinal);
        if (text.Length == 0)
        {
            return false;
        }

        if (ClipboardWriter.WriteText(text))
        {
            ClipboardService.Instance?.MarkOwnWrite();
            ClipboardService.Instance?.Store.RecordOwnText(text);
        }

        Log.Info($"ocr.codes-copied count={codes.Count} chars={text.Length}");
        NoticeHost.Show(T("已复制二维码"), Excerpt(text.Replace('\n', ' ').Trim(), 30), NoticeTone.Success);
        return true;
    }

    /// <summary>前 length 个字加「…」；切点正好在一个 emoji（代理对）中间时少取一个，不留半个字符。</summary>
    internal static string Excerpt(string text, int length)
    {
        if (text.Length <= length)
        {
            return text;
        }

        var cut = char.IsLowSurrogate(text[length]) ? length - 1 : length;
        return text[..cut] + "…";
    }

    /// <summary>
    /// 长图识字（长图标注的「识字并拷贝」，REVIEW G5）：比引擎上限高的按空白行切段分开认、文字首尾接上；不高的同 RecognizeAsync。
    /// </summary>
    public static async Task<string> RecognizeTallAsync(byte[] bgra, int width, int height, bool joined)
    {
        var maximum = (int)OcrEngine.MaxImageDimension;
        if (height <= maximum)
        {
            return (await RecognizeAsync(bgra, width, height, joined)).Text;
        }

        var stride = width * 4;
        var parts = new List<string>();
        foreach (var (top, rows) in OcrScale.Bands(height, maximum, 400, row => OcrScale.IsBlankRow(bgra, stride, row)))
        {
            var slice = new byte[rows * stride];
            System.Buffer.BlockCopy(bgra, top * stride, slice, 0, slice.Length);
            var (text, _) = await RecognizeAsync(slice, width, rows, joined);
            if (!string.IsNullOrWhiteSpace(text))
            {
                parts.Add(text.Trim());
            }
        }

        return string.Join("\n", parts);
    }

    /// <summary>每次解码、识字的那一段有多少行（截图历史复查 C9）：4K 宽的长截图一段约 30 MB，整张解要上百 MB。</summary>
    private const int FileBandRows = 2000;

    /// <summary>
    /// 后台识字用（剪贴板的图片、截图历史）：file 是 PNG / JPG 的全部字节，按段解码、一段一段认，行首尾接上；攒够 maxCharacters 个字就停。
    /// 解不开、认的时候出错就抛出去。宽过系统识字上限的按比例缩到上限；段尾往上 400 行里找一行空白切（同 RecognizeTallAsync，找不到硬切）。
    /// </summary>
    public static async Task<string> RecognizeFileAsync(byte[] file, int maxCharacters)
    {
        using var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream))
        {
            writer.WriteBytes(file);
            await writer.StoreAsync();
            writer.DetachStream();
        }

        stream.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(stream);
        var max = OcrEngine.MaxImageDimension;
        var width = decoder.PixelWidth;
        var height = decoder.PixelHeight;
        if (width > max)
        {
            height = (uint)Math.Max(1, Math.Round(height * (double)max / width));
            width = max;
        }

        var parts = new List<string>();
        var characters = 0;
        var stride = (int)width * 4;
        for (uint top = 0; top < height && characters < maxCharacters;)
        {
            var rows = Math.Min((uint)FileBandRows, height - top);
            using var bitmap = await decoder.GetSoftwareBitmapAsync(
                BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
                new BitmapTransform
                {
                    ScaledWidth = width,
                    ScaledHeight = height,
                    InterpolationMode = BitmapInterpolationMode.Fant,
                    Bounds = new BitmapBounds { X = 0, Y = top, Width = width, Height = rows },
                },
                ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
            var pixels = new byte[stride * (int)rows];
            var buffer = new Windows.Storage.Streams.Buffer((uint)pixels.Length);
            bitmap.CopyToBuffer(buffer);
            using (var reader = DataReader.FromBuffer(buffer))
            {
                reader.ReadBytes(pixels);
            }

            // 不是最后一段：从段尾往上 400 行里找一行空白，在那儿切（别把一行字切成两半），下一段从切口接着解
            var cut = (int)rows;
            if (top + rows < height)
            {
                for (var row = cut - 1; row > Math.Max(0, cut - 400); row--)
                {
                    if (OcrScale.IsBlankRow(pixels, stride, row))
                    {
                        cut = row + 1;
                        break;
                    }
                }
            }

            var slice = cut == rows ? pixels : pixels[..(cut * stride)];
            var (text, _) = await RecognizeAsync(slice, (int)width, cut, joined: false);
            if (text.Trim() is { Length: > 0 } found)
            {
                parts.Add(found);
                characters += found.Length;
            }

            top += (uint)cut;
        }

        return string.Join('\n', parts);
    }

    private static async Task<OcrResult> RecognizeOnceAsync(OcrEngine engine, byte[] pixels, int width, int height)
    {
        using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(
            BufferFrom(pixels), BitmapPixelFormat.Bgra8, width, height, BitmapAlphaMode.Premultiplied);
        return await engine.RecognizeAsync(bitmap);
    }

    /// <summary>
    /// 一串中日韩文字里第 index 个字属于哪个词（双击选词，TextPicker.Press 的 segment）：识字一个字给一个框，断词用系统的
    /// WordsSegmenter；断不了就只认那一个字。
    /// </summary>
    public static (int Start, int Length) WordAt(string text, int index)
    {
        try
        {
            var token = new Windows.Data.Text.WordsSegmenter("zh-Hans").GetTokenAt(text, (uint)index).SourceTextSegment;
            return ((int)token.StartPosition, (int)token.Length);
        }
        catch (Exception ex)
        {
            Log.Warn($"ocr.segment-failed {ex.GetType().Name}");
            return (index, 1);
        }
    }

    /// <summary>认出来的字的平均高度（像素）；一个都没有时 0。中日韩文字一个字就是一个 word。</summary>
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

    private static RectD Union(Windows.Media.Ocr.OcrLine line)
    {
        double left = double.MaxValue, top = double.MaxValue, right = 0, bottom = 0;
        var any = false;
        foreach (var word in line.Words)
        {
            any = true;
            var rect = word.BoundingRect;
            left = Math.Min(left, rect.X);
            top = Math.Min(top, rect.Y);
            right = Math.Max(right, rect.Right);
            bottom = Math.Max(bottom, rect.Bottom);
        }

        return any ? RectD.FromLtrb(left, top, right, bottom) : default;
    }

    private static (byte[] Pixels, int Width, int Height) Fit(byte[] bgra, int width, int height, int maximum)
    {
        if (width <= maximum && height <= maximum)
        {
            return (bgra, width, height);
        }

        var scale = Math.Min((double)maximum / width, (double)maximum / height);
        var targetWidth = Math.Max(1, (int)(width * scale));
        var targetHeight = Math.Max(1, (int)(height * scale));
        var pixels = new byte[targetWidth * targetHeight * 4];
        for (var y = 0; y < targetHeight; y++)
        {
            var sourceY = Math.Min(height - 1, y * height / targetHeight);
            for (var x = 0; x < targetWidth; x++)
            {
                var sourceX = Math.Min(width - 1, x * width / targetWidth);
                var source = (sourceY * width + sourceX) * 4;
                var destination = (y * targetWidth + x) * 4;
                pixels[destination] = bgra[source];
                pixels[destination + 1] = bgra[source + 1];
                pixels[destination + 2] = bgra[source + 2];
                pixels[destination + 3] = bgra[source + 3];
            }
        }

        return (pixels, targetWidth, targetHeight);
    }

    private static IBuffer BufferFrom(byte[] bytes)
    {
        var writer = new DataWriter();
        writer.WriteBytes(bytes);
        return writer.DetachBuffer();
    }
}
