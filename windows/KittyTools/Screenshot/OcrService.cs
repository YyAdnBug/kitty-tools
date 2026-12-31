// 识字的唯一入口。两个引擎：
// 1. 随包的 PP-OCRv6（PaddleOcr，PLAN-v59）：设置里的第一、第二语言它都认得就用它，不用装任何系统组件；
// 2. 系统的 Windows.Media.Ocr：退路——模型加载不了、这一次出错、用户的语言模型认不了（韩文、俄文……）时用。
//    超过 MaxImageDimension 先等比缩小；字太小时放大再认一遍、框得太小时补一圈背景（OcrScale，同 Text Grab）；中日韩文字之间的空格去掉。
//    长图切成 1280 行一段分开认、同时最多 3 段，接起来时去掉切断的和重了的（Core 的 OcrBands，PLAN-v64，mac 2026-12-30）：图越大
//    这个引擎看得越粗，小字先没了。随包的按原大检测，只在高过 4000 时自己按空白行切，不走这一套。
//    引擎按「设置里的第一 / 第二语言」挑（Core OcrLanguages）：用户语言的识字引擎里只有英文时，中文是识别不出来的，
//    要按没装组件处理，而不是随便拿一个引擎硬认（第二版 §2 P3）。
// 两个给的都是（字，行框 + 词框），按行框切段、段内接行交给 Core 的 OcrText（和 mac 的 OCR.paragraphs / joiningLines 同一套规则）。
// 认出来的像代码、终端输出就一行一行原样（开没开「接行」都是），换行、缩进、空行照图上的位置补回来（Core 的 OcrCode）。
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

    /// <summary>挑一个读得了用户语言的系统引擎（规则在 Core OcrLanguages，REVIEW R478）；没装返回 null，提示用 <see cref="ShowMissing"/>。</summary>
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

    /// <summary>
    /// 「没装某某识字组件」：说一声、写明去哪装，按钮「打开设置」（不自己弹系统设置，PLAN-v8 H14）。识字的每个入口都用这一句。
    /// 截图遮罩和长图标注盖满整屏、压在所有窗口上面：点了先让开，不然系统设置开在底下看不见。
    /// </summary>
    public static void ShowMissing()
    {
        var (first, second) = Languages();
        var missing = OcrLanguages.Missing(first, second);
        var name = missing == Lang.ZhHans ? L10n.Id("ocr.chinese", "中文") : missing.DisplayTitle();
        var open = NoticeActions.SystemSettings("ms-settings:regionlanguage");
        NoticeHost.Show(
            T("没装{0}识字组件", name),
            T("设置 › 时间和语言 › 语言和区域 › {0} › 语言选项 › 光学字符识别", name),
            NoticeTone.Warning,
            open with
            {
                Run = () =>
                {
                    ScreenshotSession.FinishCurrent();
                    LongAnnotateWindow.StepBack();
                    open.Run();
                },
            });
    }

    /// <summary>
    /// 识字抛了错：半路发现一个引擎都没有（随包的加载不了、系统的又没装）就照「没装」提示，别的说「文字识别失败」。
    /// </summary>
    public static void ShowFailed()
    {
        if (HasEngine)
        {
            NoticeHost.Show(T("文字识别失败"), T("请重试"), NoticeTone.Error);
        }
        else
        {
            ShowMissing();
        }
    }

    private static (Lang First, Lang Second) Languages()
        => Langs.Pair(SettingsService.Current.TranslateFirstLanguage, SettingsService.Current.TranslateSecondLanguage);

    /// <summary>同时最多认几段（同 mac）。</summary>
    private const int BandConcurrency = 3;

    /// <summary>
    /// 识一张图：文字（joined 时按段接好、段间 separator；认出来的像代码就一行一行原样，PLAN-v64）和一行行的框（像素、原点左上）。
    /// 高过两段的长图切段分开认，一段里一个字都没有就上下切两半再认。
    /// </summary>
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

        return (OcrCode.CodeText(lines) ?? OcrText.Text(lines, joined, separator), lines);
    }

    /// <summary>系统的识字：高过两段的长图切段分开认，一段里一个字都没有就上下切两半再认。</summary>
    private static async Task<IReadOnlyList<CoreOcrLine>> RecognizeWithSystemAsync(OcrEngine engine, byte[] bgra, int width, int height)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var rows = OcrBands.Rows(width, height);
        IReadOnlyList<CoreOcrLine> lines;
        if (rows.Count == 1)
        {
            lines = await RecognizeRowsAsync(engine, bgra, width, 0, height, 0);
        }
        else
        {
            var bands = new (double Bottom, IReadOnlyList<CoreOcrLine> Lines)[rows.Count];
            using var slots = new SemaphoreSlim(BandConcurrency);
            await Task.WhenAll(rows.Select(async (band, index) =>
            {
                await slots.WaitAsync();
                try
                {
                    bands[index] = (band.Top + band.Height, await RecognizeRowsAsync(PickEngine() ?? engine, bgra, width, band.Top, band.Height, 0));
                }
                finally
                {
                    slots.Release();
                }
            }));
            lines = OcrBands.Stitch(bands);
        }

        Log.Info($"ocr.recognize engine=windows ms={clock.ElapsedMilliseconds} size={width}x{height} bands={rows.Count} lines={lines.Count}");
        return lines;
    }

    /// <summary>长图的一段，或者一整张不长的图（框换成整张图的坐标）；一个字都没认出来、又不算矮的上下切两半再认，最多切 OcrBands.HalvingLimit 层。</summary>
    private static async Task<IReadOnlyList<CoreOcrLine>> RecognizeRowsAsync(OcrEngine engine, byte[] bgra, int width, int top, int height, int depth)
    {
        var stride = width * 4;
        var whole = top == 0 && height * stride == bgra.Length;
        var slice = whole ? bgra : await Task.Run(() => bgra.AsSpan(top * stride, height * stride).ToArray());
        var lines = await RecognizeBandAsync(engine, slice, width, height);
        if (lines.Count == 0 && depth < OcrBands.HalvingLimit && OcrBands.Halves(top, height) is { } halves)
        {
            var (upper, lower) = halves;
            return OcrBands.Stitch(new (double, IReadOnlyList<CoreOcrLine>)[]
            {
                (upper.Top + upper.Height, await RecognizeRowsAsync(engine, bgra, width, upper.Top, upper.Height, depth + 1)),
                (lower.Top + lower.Height, await RecognizeRowsAsync(engine, bgra, width, lower.Top, lower.Height, depth + 1)),
            });
        }

        return lines.Select(line => line with
        {
            Box = line.Box.Offset(0, top),
            Words = line.Words?.Select(word => word with { Box = word.Box.Offset(0, top) }).ToList(),
        }).ToList();
    }

    /// <summary>认一段（或者一整张不长的图）：缩到引擎的上限、补边、小字放大再认、框换回这一段的像素。</summary>
    private static async Task<IReadOnlyList<CoreOcrLine>> RecognizeBandAsync(OcrEngine engine, byte[] bgra, int width, int height)
    {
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

        return lines;
    }

    /// <summary>
    /// 等识字：过了 0.3 秒还没好，提示里先说「识别中…」（mac showIfSlow，常见的选区不到 0.2 秒，不闪这一下）。做完接着出结果提示的，原地换掉它；
    /// 不出结果提示的自己收（HideSlowNotice）。取消了当场收。UI 线程上调。
    /// 满屏密字要认十来秒：每秒报一次还在认（不报的话 60 秒兜底会收掉它），中间被别的提示顶掉的，等那条走了再出来。
    /// </summary>
    public static async Task<TResult> SayIfSlowAsync<TResult>(Task<TResult> work, CancellationToken cancellationToken = default)
    {
        if (await Task.WhenAny(work, Task.Delay(300)) == work || cancellationToken.IsCancellationRequested)
        {
            return await work;
        }

        var title = T("识别中…");
        NoticeHost.ShowProgress(title, string.Empty, double.NaN, Glyphs.Ocr);
        using var cancelled = cancellationToken.Register(HideSlowNotice);
        var bumped = false;
        while (await Task.WhenAny(work, Task.Delay(1000)) != work && !cancellationToken.IsCancellationRequested)
        {
            if (!NoticeHost.IsFreeFor(title))
            {
                bumped = true;
            }
            else if (bumped)
            {
                bumped = false;
                NoticeHost.ShowProgress(title, string.Empty, double.NaN, Glyphs.Ocr);
            }
            else
            {
                NoticeHost.UpdateProgress(title, string.Empty, double.NaN);
            }
        }

        return await work;
    }

    /// <summary>「识别中…」还露着就收起。</summary>
    public static void HideSlowNotice() => NoticeHost.HideIfShowing(T("识别中…"));

    /// <summary>
    /// 本 App 认出来的字写进剪贴板、记进剪贴板历史。剪贴板被别的程序占着没写成：说一声、交回 false，调用方就此停下，别再说「已复制」。
    /// </summary>
    public static bool CopyText(string text, string? html = null)
    {
        if (!ClipboardWriter.WriteText(text, html))
        {
            NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
            return false;
        }

        ClipboardService.Instance?.MarkOwnWrite();
        ClipboardService.Instance?.Store.RecordOwnText(text);
        return true;
    }

    /// <summary>
    /// 截图翻译、右键「翻译图中文字」认出来的原文：开着「复制识别出的原文」就当复制一次，没开的只记进剪贴板历史。
    /// 没写成也说一声，照样记、照样翻。
    /// </summary>
    public static void KeepRecognized(string text)
    {
        if (!SettingsService.Current.TranslateCopyRecognized || !CopyText(text))
        {
            ClipboardService.Instance?.Store.RecordOwnText(text);
        }
    }

    /// <summary>
    /// 识字前先认码（REVIEW R105，同 mac 识字的「二维码优先」）：图里有二维码 / 条码，就把内容（几个码一行一个）拷进剪贴板、
    /// 记进剪贴板历史、提示「已复制二维码」（没写进去就说没写进去），返回 true，不再识字；没有码返回 false，调用方照旧识字。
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

        if (!CopyText(text))
        {
            // 有码，只是没拷成：不再识字
            return true;
        }

        Log.Info($"ocr.codes-copied count={codes.Count} chars={text.Length}");
        NoticeHost.ShowWith(T("已复制二维码"), Excerpt(text.Replace('\n', ' ').Trim(), 30), NoticeTone.Success, Glyphs.QrCode, null);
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
