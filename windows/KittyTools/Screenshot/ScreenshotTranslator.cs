// 截图翻译把译文盖回截图上（PLAN-v16 S1 / S1b，mac AppDelegate.overlayTranslate + ScreenshotOverlay.render）：
// 选区的像素 → 识字（带词框）→ 收拾行、按容器 / 字色 / 底色 / 分隔线 / 图标列分好段（ScreenshotOverlay.Prepare，对齐复查 R103、PLAN-v29 T2）
// → 翻译（PLAN-v29 T2 / mac 576b28a7：每段定方向，同方向相邻的段合批按行请求，对不上就逐段补；同时最多 3 个请求（PLAN-v18 S11 / mac a428a86c），
// 批数多过 3 才报「翻译中 i/n」、数的是批；纯符号段、本来就是目标语言的段不发请求、图上留原文）
// → Core 的 ScreenshotOverlay.Compose 量基线 / 代码块、排版、去字 → Win2D 按原文的字色把译文画上去（代码词在新位置重画底框）。
// 识字、合成、画字都在后台线程（Win2D 的共享设备不挑线程）；取消点在每批开头，取消后不再发新请求；一批翻不成，别的批也停。
// 原文照截图翻译那条路记进剪贴板历史（开了「复制识别出的原文」就当复制一次）；翻译历史记一条整段原文 + 翻了的段（不记碎片）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Text;
using Windows.Graphics.DirectX;
using Windows.UI;

namespace KittyTools;

internal static class ScreenshotTranslator
{
    private const string BodyFont = "Segoe UI";
    private const string CodeFont = "Cascadia Mono, Consolas";

    /// <summary>同时最多几个请求（同 mac 第二轮 G1：免费服务会限流，不全放出去；合批后批和逐段补的一起算）。</summary>
    private const int MaxConcurrent = 3;

    /// <summary>「做不了」是哪一种（浮窗上的「盖回原图」按它挑说法，不拿翻译过的消息比，PLAN-v41 复查 A3）。</summary>
    internal enum FailureKind
    {
        NoEngine,
        NoText,
        Compose,
        NoService,

        /// <summary>识字出错（不是没认出字，PLAN-v42 R220，mac 45c3232b U9）。</summary>
        Recognize,
    }

    /// <summary>翻译失败、取消之外的「做不了」：消息直接给遮罩上的提示。</summary>
    internal sealed class Failure(FailureKind kind, string message) : Exception(message)
    {
        public FailureKind Kind { get; } = kind;
    }

    /// <summary>
    /// 就地翻译交回的结果（mac ScreenshotOverlay.Outcome）：贴了译文的选区图（一段都没画时 null）、到字号下限也放不下的段（图上留原文，
    /// 译文进卡片）、翻了的段的译文（段间空一行，纯符号段、本来就是目标语言没翻的段不算；卡片的「拷贝译文」拷它）。
    /// PrefersPanel：只认出一个词，没翻，这一次改走翻译浮窗看词典释义（PLAN-v49，mac f1cd7768）。
    /// </summary>
    internal sealed record Outcome(
        byte[]? Image, IReadOnlyList<(string Source, string Translation)> Leftovers, string Translation, bool PrefersPanel = false);

    /// <summary>
    /// 选区（BGRA，宽 × 高）→ 贴了译文的同尺寸 BGRA 和放不下的段。pixelsPerPoint：冻结帧每 DIP 几个像素（字号下限 10 pt 按它换成像素）。
    /// progress(翻完几批, 共几批) 在调用线程上回调，只在批数多过同时请求数（要翻好几轮）时调。
    /// </summary>
    /// <param name="records">原文记不记进剪贴板历史（翻译浮窗上的「盖回原图」传 false：浮窗那一次记过了，PLAN-v41 R210 / mac 6931460b）。</param>
    /// <param name="prefersPanel">认出来的原文要不要改走浮窗（截图页里就地翻传；浮窗上点的「盖回原图」是人选的，不传、照盖）。</param>
    public static async Task<Outcome> TranslateAsync(
        byte[] bgra, int width, int height, double pixelsPerPoint, Action<int, int> progress, CancellationToken cancellationToken,
        bool records = true, Func<string, bool>? prefersPanel = null)
    {
        if (!OcrService.HasEngine)
        {
            throw new Failure(FailureKind.NoEngine, T("没装可用的识字组件"));
        }

        // 识字出错和没认出字分开说（PLAN-v42 R220，mac 45c3232b U9）：出错「识别失败」，没字「没有识别到文字」，取消不说；
        // 提示由调用方按 Kind 说（截图页遮罩上和提示里各一遍，翻译浮窗的「盖回原图」只在提示里说一遍）
        string text;
        IReadOnlyList<OcrLine> lines;
        try
        {
            (text, lines) = await OcrService.RecognizeAsync(bgra, width, height, joined: true, separator: "\n\n");
        }
        catch (Exception ex) when (ex is not OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            Log.Warn($"screenshot.overlay-ocr-failed {ex.GetType().Name}");
            throw OcrService.HasEngine
                ? new Failure(FailureKind.Recognize, T("识别失败"))
                : new Failure(FailureKind.NoEngine, T("没装可用的识字组件"));
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (lines.Count == 0 || string.IsNullOrWhiteSpace(text))
        {
            throw new Failure(FailureKind.NoText, T("没有识别到文字"));
        }

        // 改走浮窗的不在这里记：浮窗那条路自己会再识一遍、记一次
        if (prefersPanel?.Invoke(text) == true)
        {
            return new Outcome(null, Array.Empty<(string, string)>(), string.Empty, PrefersPanel: true);
        }

        // 原文记进剪贴板历史；开着「截图翻译时复制识别出的原文」就当复制一次（同一块图第二次识不再记、不再写）
        if (records)
        {
            if (SettingsService.Current.TranslateCopyRecognized && ClipboardWriter.WriteText(text))
            {
                ClipboardService.Instance?.MarkOwnWrite();
            }

            ClipboardService.Instance?.Store.RecordOwnText(text);
        }
        // 先按闭合容器和字色分段（标签、按钮不并进正文），每段顺手量好；只读选区的像素，扫一遍图放后台
        var segments = await Task.Run(() => ScreenshotOverlay.Prepare(lines, new OverlayPixels(bgra, width, height, width * 4)), cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (segments.Count == 0)
        {
            throw new Failure(FailureKind.NoText, T("没有识别到文字"));
        }

        var translations = await TranslateSegmentsAsync(segments, text, progress, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var (image, leftovers) = await Task.Run(() => Render(bgra, width, height, segments, translations, pixelsPerPoint), cancellationToken);
        // 卡片的「拷贝译文」只拷翻了的段（mac 576b28a7）
        var all = string.Join("\n\n", translations.Select(translation => translation.Trim()).Where(translation => translation.Length > 0));
        if (image is null && leftovers.Count == 0)
        {
            throw new Failure(FailureKind.Compose, T("合成失败"));
        }

        return new Outcome(image, leftovers.Select(index => (segments[index].Text, translations[index].Trim())).ToList(), all);
    }

    /// <summary>
    /// 逐段翻译（PLAN-v29 T2，mac translateSegments 576b28a7）：每段定方向（OverlayRequests.Plan），同方向、相邻的段合成一批按行请求，
    /// 交回的行数对不上就在这一批里逐段补；一批一个任务，同时最多 3 个（批和逐段补的都算在里面）；每个请求按顺序试启用的服务。
    /// 哪一批所有服务都失败，整张图失败、其余的停。不翻的段（纯符号、本来就是目标语言的）交回空串：图上留原文、不进卡片。
    /// 批数多过 3（要翻好几轮）才报「翻译中… i/n」，数的是批。
    /// </summary>
    private static async Task<List<string>> TranslateSegmentsAsync(
        IReadOnlyList<OverlaySegment> segments, string source, Action<int, int> progress, CancellationToken cancellationToken)
    {
        // 没折叠的服务先试（PLAN-v22 D6）
        var services = TranslateCoordinator.ReplaceServices();
        if (services.Count == 0)
        {
            throw new Failure(FailureKind.NoService, T("没有启用的翻译服务，先在设置 › 翻译里开一个"));
        }

        var settings = SettingsService.Current;
        var (first, second) = Langs.Pair(settings.TranslateFirstLanguage, settings.TranslateSecondLanguage);
        var texts = segments.Select(segment => segment.Text).ToList();
        // 拉丁字母的段交给系统的语言识别（有锁），段多时放后台认
        var plans = await Task.Run(() => OverlayRequests.Plan(
            texts, Langs.FromCode(settings.TranslateSource), Langs.FromCode(settings.TranslateTarget), first, second,
            LanguageRecognizer.Recognize), cancellationToken);
        var results = Enumerable.Repeat(string.Empty, segments.Count).ToArray();
        var batches = OverlayRequests.Batches(texts, plans);
        if (batches.Count == 0)
        {
            return results.ToList();
        }

        var outputs = new (IReadOnlyList<string> Texts, TranslateServiceConfig Service)[batches.Count];
        var showsProgress = batches.Count > MaxConcurrent;
        var finished = 0;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var slots = new SemaphoreSlim(MaxConcurrent);
        var token = stop.Token;

        async Task RunBatchAsync(int index)
        {
            await slots.WaitAsync(token);
            try
            {
                token.ThrowIfCancellationRequested();
                var requests = batches[index].Select(at => new TranslateRequest(texts[at], plans[at]!.Value.From, plans[at]!.Value.To)).ToList();
                outputs[index] = await TranslateBatchAsync(requests, services, token);
                if (showsProgress)
                {
                    progress(Interlocked.Increment(ref finished), batches.Count);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // 这一批哪个服务都没翻成：别的批也不翻了（整张图要么全盖、要么不盖）
                stop.Cancel();
                throw;
            }
            finally
            {
                slots.Release();
            }
        }

        if (showsProgress)
        {
            progress(0, batches.Count);
        }

        var tasks = Enumerable.Range(0, batches.Count).Select(RunBatchAsync).ToList();
        try
        {
            await Task.WhenAll(tasks);
        }
        catch
        {
            // 报第一批真的出错的（不是被叫停的那几批）；用户取消照旧是取消
            cancellationToken.ThrowIfCancellationRequested();
            if (tasks.FirstOrDefault(task => task.IsFaulted)?.Exception?.InnerException is { } failed)
            {
                throw failed;
            }

            throw;
        }

        for (var index = 0; index < batches.Count; index++)
        {
            foreach (var (at, text) in batches[index].Zip(outputs[index].Texts))
            {
                results[at] = text;
            }
        }

        // 和浮窗那条一样记一份翻译历史（整段原文 + 翻了的段），方向和服务按第一批
        if (settings.TranslateHistoryEnabled && plans[batches[0][0]] is { } head)
        {
            TranslationHistory.Instance?.Add(
                TranslateCoordinator.Preprocess(source, joinLines: false), head.From?.Code(), head.To.Code(),
                string.Join("\n\n", results.Select(text => text.Trim()).Where(text => text.Length > 0)), outputs[0].Service.Name,
                settings.TranslateHistoryLimit);
        }

        return results.ToList();
    }

    /// <summary>
    /// 一批：几段按行拼成一个请求，交回的行数对得上就按行分回去；对不上（或这批只有一段）就在这一批里逐段翻，不另开并发。
    /// 合批请求出错（PLAN-v42 R220，mac 45c3232b E18）：试过的服务里有一家被截断（批太长，逐段更短、补得回来；截断的不一定是最后一家）
    /// 才逐段补，别的错（断网、密钥不对、服务报错、没有译文）逐段再来一遍也一样错，直接报，不白等两倍时间。
    /// 取消照样往外抛；逐段时一段所有服务都失败就抛。
    /// </summary>
    private static async Task<(IReadOnlyList<string> Texts, TranslateServiceConfig Service)> TranslateBatchAsync(
        IReadOnlyList<TranslateRequest> requests, IReadOnlyList<TranslateServiceConfig> services, CancellationToken token)
    {
        if (requests.Count > 1)
        {
            var joined = string.Join("\n", requests.Select(request => request.Text.ReplaceLineEndings(" ")));
            var failures = new List<Exception>();
            try
            {
                var batch = await TranslateOneAsync(new TranslateRequest(joined, requests[0].From, requests[0].To), services, token, failures);
                if (OverlayRequests.SplitBatch(batch.Text, requests.Count) is { } lines)
                {
                    return (lines, batch.Service);
                }

                Log.Info($"screenshot.overlay-batch-split kind={batch.Service.Kind} segments={requests.Count}");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.Info($"screenshot.overlay-batch-failed error={(ex as TranslateError)?.Kind.ToString() ?? ex.GetType().Name}");
                if (!OverlayRetry.RetriesSegments(failures, failure => ReferenceEquals(failure, TranslateError.Truncated)))
                {
                    throw;
                }
            }
        }

        var texts = new List<string>(requests.Count);
        TranslateServiceConfig? used = null;
        foreach (var request in requests)
        {
            var output = await TranslateOneAsync(request, services, token);
            texts.Add(output.Text);
            used ??= output.Service;
        }

        return (texts, used ?? services[0]);
    }

    /// <summary>
    /// 一个请求按顺序试启用的服务，交回第一个翻成的（空结果算失败）；都失败就抛最后一个错。failures：每个服务失败时各记一个
    /// （合批那条路要知道有没有哪家截断过，E18）。
    /// </summary>
    private static async Task<(string Text, TranslateServiceConfig Service)> TranslateOneAsync(
        TranslateRequest request, IReadOnlyList<TranslateServiceConfig> services, CancellationToken token,
        List<Exception>? failures = null)
    {
        Exception failure = new TranslateError(T("翻译失败"));
        foreach (var service in services)
        {
            try
            {
                var latest = string.Empty;
                await foreach (var piece in TranslateServiceStore.Translate(service, request, token).WithCancellation(token))
                {
                    latest = piece;
                }

                token.ThrowIfCancellationRequested();
                if (latest.Trim().Length == 0)
                {
                    throw TranslateError.EmptyResult;
                }

                return (latest, service);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.Info($"screenshot.overlay-next kind={service.Kind} error={(ex as TranslateError)?.Kind.ToString() ?? ex.GetType().Name}");
                failures?.Add(ex);
                failure = ex;
            }
        }

        throw failure;
    }

    /// <summary>
    /// 合成：去字（Core）+ 画字（Win2D）。坐标：Core 是左下原点，Win2D 是左上原点，y 换一下。
    /// 返回贴了译文的图（一段都没画时 null）和放不下的段的下标（纯符号段不算）。
    /// </summary>
    internal static (byte[]? Image, List<int> Leftovers) Render(
        byte[] bgra, int width, int height, IReadOnlyList<OverlaySegment> segments, IReadOnlyList<string> translations,
        double pixelsPerPoint = 1)
    {
        var device = CanvasDevice.GetSharedDevice();
        var measure = new Win2DMeasure(device);
        var pixels = new OverlayPixels((byte[])bgra.Clone(), width, height, width * 4);
        var (composed, leftovers) = ScreenshotOverlay.Compose(pixels, segments, translations, measure, pixelsPerPoint);
        leftovers = leftovers.Where(index => ScreenshotOverlay.HasTranslatableContent(segments[index].Text)).ToList();
        if (composed.Count == 0)
        {
            return (null, leftovers);
        }

        using var target = new CanvasRenderTarget(device, width, height, 96, DirectXPixelFormat.B8G8R8A8UIntNormalized, CanvasAlphaMode.Premultiplied);
        using (var source = CanvasBitmap.CreateFromBytes(device, pixels.Bytes, width, height, DirectXPixelFormat.B8G8R8A8UIntNormalized))
        using (var ds = target.CreateDrawingSession())
        {
            ds.DrawImage(source);
            ds.TextAntialiasing = CanvasTextAntialiasing.Grayscale;
            foreach (var (span, color) in composed)
            {
                DrawSpan(ds, device, span, ToColor(color), span.Code?.Text is { } codeText ? ToColor(codeText) : ToColor(color), height);
            }
        }

        return (target.GetPixelBytes(), leftovers);
    }

    private static Color ToColor(OverlayRgb rgb)
        => Color.FromArgb(255, (byte)Math.Round(rgb.Red * 255), (byte)Math.Round(rgb.Green * 255), (byte)Math.Round(rgb.Blue * 255));

    /// <summary>
    /// 一行行画在原文的行上：第一行的基线和原文第一行齐平，往下每行隔一个原文的行距（等行距排版，基线在行顶下 0.8 行距）。
    /// 先把这一段所有代码词的底框画完再画字：底框比行高，后画的底框会压住上一行字的下伸部。
    /// </summary>
    private static void DrawSpan(CanvasDrawingSession ds, CanvasDevice device, OverlaySpan span, Color color, Color codeColor, int height)
    {
        var baselineTop = height - span.Baseline;
        var lineBaseline = (float)(span.Pitch * 0.8);
        using var layout = Layout(device, span.Text, span.Frame.Width, span.FontSize, span.Code, span.Pitch, color, codeColor, span.Bold);
        // 容器里的段只画在容器里面（对齐复查 R103）：字不压到边框上
        using var clipped = span.Clip is { } clipRect
            ? ds.CreateLayer(1, new Windows.Foundation.Rect(clipRect.MinX, height - clipRect.MaxY, clipRect.Width, clipRect.Height))
            : null;
        var origin = new System.Numerics.Vector2((float)span.Frame.MinX, (float)(baselineTop - lineBaseline));
        if (span.Code is { } code)
        {
            var fill = ToColor(code.Fill);
            foreach (var (start, length) in ScreenshotOverlay.CodeSpans(span.Text, code.Phrases).Ranges)
            {
                foreach (var region in layout.GetCharacterRegions(start, length))
                {
                    var bounds = region.LayoutBounds;
                    var line = Math.Max(0, (int)Math.Floor((bounds.Y + bounds.Height / 2) / span.Pitch));
                    var baseline = baselineTop + line * span.Pitch;
                    var right = bounds.X + bounds.Width - (region.CharacterIndex + region.CharacterCount == start + length ? code.Padding : 0);
                    var rect = new Windows.Foundation.Rect(
                        span.Frame.MinX + bounds.X - code.Padding,
                        baseline - code.Above * span.Scale,
                        Math.Max(1, right - bounds.X + 2 * code.Padding),
                        (code.Above + code.Below) * span.Scale);
                    var radius = (float)Math.Min(rect.Height / 2, rect.Height * 0.24);
                    ds.FillRoundedRectangle(rect, radius, radius, fill);
                    if (code.Border is { } border && code.BorderWidth > 0)
                    {
                        var inset = code.BorderWidth / 2;
                        var stroke = new Windows.Foundation.Rect(rect.X + inset, rect.Y + inset, Math.Max(0, rect.Width - 2 * inset), Math.Max(0, rect.Height - 2 * inset));
                        ds.DrawRoundedRectangle(stroke, Math.Max(0, radius - (float)inset), Math.Max(0, radius - (float)inset), ToColor(border), (float)code.BorderWidth);
                    }
                }
            }
        }

        if (span.Marker is { } marker)
        {
            using var markerLayout = Layout(device, marker, 10_000, span.FontSize, null, span.Pitch, color, color);
            ds.DrawTextLayout(markerLayout, (float)span.Source.MinX, origin.Y, color);
        }

        ds.DrawTextLayout(layout, origin, color);
    }

    /// <summary>量和画共用的一份排版：正文系统字体（容器里的标题用粗体）；代码词等宽字体、小一点、自己的颜色，前后各让出一个留白的宽度。</summary>
    internal static CanvasTextLayout Layout(
        CanvasDevice device, string text, double width, double fontSize, OverlayCode? code, double pitch, Color color, Color codeColor,
        bool bold = false)
    {
        var format = new CanvasTextFormat
        {
            FontFamily = BodyFont,
            FontSize = (float)Math.Max(1, fontSize),
            FontWeight = bold ? Microsoft.UI.Text.FontWeights.Bold : Microsoft.UI.Text.FontWeights.Normal,
            WordWrapping = CanvasWordWrapping.Wrap,
        };
        if (pitch > 0)
        {
            format.LineSpacingMode = CanvasLineSpacingMode.Uniform;
            format.LineSpacing = (float)pitch;
            format.LineSpacingBaseline = (float)(pitch * 0.8);
        }

        var layout = new CanvasTextLayout(device, text, format, (float)Math.Max(1, width), 1_000_000);
        format.Dispose();
        if (code is not null)
        {
            foreach (var (start, length) in ScreenshotOverlay.CodeSpans(text, code.Phrases).Ranges)
            {
                layout.SetFontFamily(start, length, CodeFont);
                layout.SetFontSize(start, length, (float)(fontSize * ScreenshotOverlay.CodeScale));
                layout.SetColor(start, length, codeColor);
                // 代码串前一个字后面、最后一个字后面各让出一个留白的宽度：底框不压到旁边的字
                if (start > 0)
                {
                    layout.SetCharacterSpacing(start - 1, 1, 0, (float)code.Padding, 0);
                }

                layout.SetCharacterSpacing(start + length - 1, 1, 0, (float)code.Padding, 0);
            }
        }

        return layout;
    }

    /// <summary>量字：和画同一份排版（折法一致）。自检（OverlayTranslateProbe）也用它看排出来的字号。</summary>
    internal sealed class Win2DMeasure(CanvasDevice device) : ITextMeasure
    {
        private static readonly Color Black = Color.FromArgb(255, 0, 0, 0);

        /// <summary>字的上伸部占字号的多少（「Ag国」的墨迹顶到基线；量一次）。</summary>
        private double? _ascent;

        /// <summary>正文字体的大写字高占字号的多少（「H」的墨迹顶到基线；量一次）。</summary>
        private double? _capHeight;

        public int LineCount(string text, double width, double fontSize, OverlayCode? code)
        {
            using var layout = Layout(device, text, width, fontSize, code, 0, Black, Black);
            return Math.Max(1, layout.LineCount);
        }

        public double Width(string text, double fontSize)
        {
            using var layout = Layout(device, text, 10_000, fontSize, null, 0, Black, Black);
            return layout.LayoutBounds.Width;
        }

        /// <summary>最长那行的宽（DirectWrite 的宽不算行尾空格）。</summary>
        public double Extent(string text, double width, double fontSize, OverlayCode? code)
        {
            using var layout = Layout(device, text, width, fontSize, code, 0, Black, Black);
            return Math.Min(width, layout.LayoutBounds.Width);
        }

        /// <summary>
        /// 折行有没有把一个拉丁词拆开（PLAN-v18 S8）：DirectWrite 一个词放不下一行时按字母断，行数照算成放得下。
        /// 看每个断行处两边的字：都是字母 / 数字（不是汉字）就是拆了词。断行处按字符区块换行认（LineMetrics 有 bool 字段，
        /// AOT 下 CsWinRT 封送不了这个数组）。
        /// </summary>
        public bool SplitsWord(string text, double width, double fontSize, OverlayCode? code)
        {
            if (text.Length < 2)
            {
                return false;
            }

            using var layout = Layout(device, text, width, fontSize, code, 0, Black, Black);
            return SplitsWord(layout, text);
        }

        /// <summary>
        /// 排好之后字形墨迹的外接框（对齐复查 R103）：等行距排版，第一行的基线在行顶下 0.8 行距（同 Layout / DrawSpan），
        /// DrawBounds 换成「以第一行基线为 0、向上为正」。不给行距（0）时按 1.3 个字号排，只看一行时没有差别。
        /// </summary>
        public (int Lines, OverlayRect Bounds, bool SplitsWord) Ink(string text, double width, double fontSize, double pitch, bool bold)
        {
            var spacing = pitch > 0 ? pitch : Math.Max(1, fontSize) * 1.3;
            using var layout = Layout(device, text, width, fontSize, null, spacing, Black, Black, bold);
            var drawn = layout.DrawBounds;
            var baseline = spacing * 0.8;
            var bounds = drawn.Width > 0 && drawn.Height > 0
                ? new OverlayRect(drawn.X, baseline - drawn.Y - drawn.Height, drawn.Width, drawn.Height)
                : default;
            return (Math.Max(1, layout.LineCount), bounds, text.Length >= 2 && SplitsWord(layout, text));
        }

        /// <summary>Segoe UI 的大写字高（H 的墨迹顶到基线）：量一次，量出离谱的值就用 0.7。</summary>
        public double CapHeight(double fontSize)
        {
            if (_capHeight is null)
            {
                var top = Ink("H", 10_000, 100, 200, false).Bounds.MaxY / 100;
                _capHeight = top is > 0.5 and < 0.9 ? top : 0.7;
            }

            return fontSize * _capHeight.Value;
        }

        private static bool SplitsWord(CanvasTextLayout layout, string text)
        {
            if (layout.LineCount < 2)
            {
                return false;
            }

            var regions = layout.GetCharacterRegions(0, text.Length);
            for (var index = 1; index < regions.Length; index++)
            {
                var at = regions[index].CharacterIndex;
                if (regions[index].LayoutBounds.Y > regions[index - 1].LayoutBounds.Y + 0.5 &&
                    at > 0 && at < text.Length && IsWordChar(text[at - 1]) && IsWordChar(text[at]))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>等行距排版时第一行的基线在行顶下 0.8 行距（Layout 那样设的），墨迹顶到它的距离就是上伸部。</summary>
        public double Ascent(double fontSize)
        {
            if (_ascent is null)
            {
                using var layout = Layout(device, "Ag国", 10_000, 100, null, 200, Black, Black);
                _ascent = Math.Clamp((160 - layout.DrawBounds.Top) / 100, 0.6, 1.2);
            }

            return fontSize * _ascent.Value;
        }

        private static bool IsWordChar(char ch) => char.IsLetterOrDigit(ch) && !OcrText.IsCjk(ch);
    }
}
