// 截图遮罩里的就地翻译（PLAN-v16 S1，mac SelectionView.translateInPlace）：设置 › 翻译「截图翻译时把译文直接盖回截图上」开着时，
// 截图翻译（框完松手自动翻）和工具栏的「翻译」都不收起遮罩——选区上一条浅白扫光等待（1.1 s 一轮，减弱动态效果时只压暗），
// 翻完把译文图贴回冻结帧的选区位置；已经画的标注留着（它们一直画在冻结帧上面），人还在截图页，可以接着标注 / 复制 / 保存。
// Esc、收起遮罩、右键重新框都停掉翻译（取消点在每段开头，取消后不再发新请求）。
// 译文只属于翻的那个选区（PLAN-v18 S6，mac 758c4d44）：选区一变就把原图贴回冻结帧、提示「选区变了，已换回原文」；
// 同一个选区再翻从原图翻；翻到一半选区换了，这份译文不贴（Core InPlaceOriginal）。
// 翻完总挂译文卡片（PLAN-v18 S7 S9，.TranslationCard.cs）：到 10 pt 也放不下的段图上留原文、译文进卡片；一段都没画时图回到原图。
// 还没翻完就动了选区（拖边、挪、重新框）：停掉这次（PLAN-v42 R220，mac 45c3232b E6）——原来翻的时候新选区不翻（截图翻译框完也不自动翻），
// 翻完回来的结果选区对不上又被扔掉，两头落空。停了以后截图翻译重新框的那一下照常自动翻；误拖一下、太小又退回原来那个选区的接着翻。
// 这一次改走翻译浮窗、不改设置（PLAN-v49，mac f1cd7768，TranslateInPanelOnce）：译文卡片上的「在浮窗里看」，和就地翻时只认出一个词
// （盖回去只是一个译词，浮窗里有词典释义、读音）。
using System.Diagnostics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace KittyTools;

internal sealed partial class SelectionOverlayWindow
{
    private const double SweepSeconds = 1.1;

    private readonly InPlaceOriginal _untranslated = new();

    private CancellationTokenSource? _translateCts;
    private bool _translating;
    private long _translateStarted;

    /// <summary>正在翻的是哪个选区（选区一动就停掉这次，E6）。</summary>
    private RectD _translatingSelection;

    /// <summary>这一下鼠标操作打断的就地翻译翻的是哪个选区（E6 评审）：误拖、太小又退回它时，截图翻译接着翻。每次按下鼠标清掉。</summary>
    private RectD? _interruptedTranslation;

    /// <summary>就地翻译中（选区上扫光）。</summary>
    public bool IsTranslating => _translating;

    /// <summary>就地翻译选区：裁出冻结帧（不带标注）→ 识字、逐段翻译、合成 → 贴回冻结帧。</summary>
    public async void TranslateInPlace()
    {
        // 跨屏的选区不能盖回（PLAN-v30 §4，X2：翻好的字贴回一块屏的冻结帧）
        if (_translating || !_session.HasSelection || _session.SelectionScreen != _screen || RefusedBySpan())
        {
            return;
        }

        CommitText();
        // 图要换成译文：标着的字对不上了
        StopPickingText();
        var rect = ScreenshotOutput.SelectionPixels(_screen, _session.Selection);
        if (rect.Width < 2 || rect.Height < 2)
        {
            return;
        }

        var selection = _session.Selection;
        var crop = _untranslated.OriginalFor(selection) ?? _screen.Crop(rect);
        var cts = new CancellationTokenSource();
        _translateCts = cts;
        _translatingSelection = selection;
        _translating = true;
        _translateStarted = Environment.TickCount64;
        if (!Motion.Reduced)
        {
            CompositionTarget.Rendering += OnTranslateFrame;
        }

        _canvas.Invalidate();
        Log.Info("screenshot.overlay-begin");
        string message;
        try
        {
            // 字号下限按点算：冻结帧每 DIP 几个像素（150 % 缩放是 1.5）
            // 翻的时候只有扫光，不写翻到第几段（mac）
            var outcome = await ScreenshotTranslator.TranslateAsync(crop, rect.Width, rect.Height, _scale, static (_, _) => { }, cts.Token, prefersPanel: TranslateCoordinator.PrefersPanel);
            if (cts.IsCancellationRequested || _screen.Bgra.Length == 0)
            {
                return;
            }

            // 翻的时候选区被换掉了（框选和工具栏这时本来不动，防万一）：这份译文贴不回去
            if (_session.SelectionScreen != _screen || _session.Selection != selection)
            {
                return;
            }

            // 只认出一个词：扫光留到遮罩收起（浮窗那条路还要再识一遍字）；这期间动了选区、按了 Esc 照样算停掉
            if (outcome.PrefersPanel)
            {
                Log.Info("screenshot.overlay-word-to-panel");
                await TranslateInPanelOnceAsync(cts.Token);
                return;
            }

            // 原来的卡片等结果回来再换（这次失败的话它和图上的译文都照旧）；新卡片挂上前先不算「在看原文」
            _showingOriginal = false;
            if (outcome.Image is { } patch)
            {
                _untranslated.Remember(selection, rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top, crop);
                _translatedPatch = patch;
                _translatedRect = rect;
                Paste(patch, rect);
            }
            else
            {
                // 这次一段都没画（全进了卡片）：图回到原图，没有可换的
                if (_untranslated.HasTranslation)
                {
                    Paste(crop, rect);
                    _untranslated.Clear();
                }

                _translatedPatch = null;
            }

            ShowTranslationCard(outcome.Leftovers, outcome.Translation, toggles: outcome.Image is not null);
            message = SelectionChrome.TranslatedHint(outcome.Leftovers.Count, outcome.Image is not null);
            // 出了卡片读屏要知道（顶部提示只是看的）
            Announce(message);
            Log.Info($"screenshot.overlay-done leftovers={outcome.Leftovers.Count} drew={outcome.Image is not null}");
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (ScreenshotTranslator.Failure failure)
        {
            message = failure.Message;
            // 识字出错、没认出字：遮罩顶上说一句，提示里也说（PLAN-v42 R220，mac recognizeForTranslation 遮罩上和岛上各一遍）
            switch (failure.Kind)
            {
                case ScreenshotTranslator.FailureKind.Recognize:
                    NoticeHost.Show(T("文字识别失败"), T("请重试"), NoticeTone.Error);
                    break;
                case ScreenshotTranslator.FailureKind.NoText:
                    NoticeHost.Show(T("没有识别到文字"), T("可以把选区框大一些再试"), NoticeTone.Warning);
                    break;
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.overlay-failed {ex.GetType().Name}");
            // 人还在截图页：只在遮罩顶上说一句（不另弹屏幕底部的提示，同 Failure 里识字以外的几种）
            message = ex is TranslateError ? ex.Message : T("翻译失败");
        }
        finally
        {
            if (ReferenceEquals(_translateCts, cts))
            {
                StopTranslating();
            }

            cts.Dispose();
        }

        Flash(message, 1500);
    }

    /// <summary>译文卡片上的「在浮窗里看」（放不下、选区太小时用）。</summary>
    private void TranslateInPanelOnce() => _ = TranslateInPanelOnceAsync(CancellationToken.None);

    /// <summary>这一次改走翻译浮窗、不改设置（mac translateInPanelOnce）：图换回没贴译文的那张再交出去，标注照旧叠上。</summary>
    private async Task TranslateInPanelOnceAsync(CancellationToken cancellationToken)
    {
        CloseTranslationCard(restoreTranslation: false);
        if (_untranslated.OriginalFor(_session.Selection) is { } original)
        {
            Paste(original, _translatedRect, fades: false);
            _untranslated.Clear();
            _translatedPatch = null;
            // 位图平时等下一次画再重建；这里马上就要拿它出图
            _bitmap = CanvasBitmap.CreateFromBytes(
                _canvas, _screen.Bgra, _screen.Width, _screen.Height, Windows.Graphics.DirectX.DirectXPixelFormat.B8G8R8A8UIntNormalized);
        }

        await _session.TranslateInPanelAsync(cancellationToken);
    }

    /// <summary>按下鼠标：上一下打断的那次不再认（E6）。</summary>
    private void ForgetInterruptedTranslation() => _interruptedTranslation = null;

    /// <summary>误拖、太小又退回了原来那个选区：截图翻译时它正是刚才被打断的那次，接着翻（E6 评审）。</summary>
    private void ResumeInterruptedTranslation(RectD restored)
    {
        if (_session.AutoTranslate && _session.Mode == ScreenshotMode.Capture && _interruptedTranslation == restored)
        {
            _interruptedTranslation = null;
            TranslateInPlace();
        }
    }

    /// <summary>停掉就地翻译：Esc 收起截图、右键重新框、这块屏被清掉时都要调。</summary>
    public void CancelTranslation()
    {
        if (_translateCts is { } cts)
        {
            cts.Cancel();
        }

        StopTranslating();
    }

    private void StopTranslating()
    {
        _translateCts = null;
        CompositionTarget.Rendering -= OnTranslateFrame;
        if (!_translating)
        {
            return;
        }

        _translating = false;
        _canvas.Invalidate();
    }

    private void OnTranslateFrame(object? sender, object args) => _canvas.Invalidate();

    /// <summary>顶部提示临时换成一句（mac flashHint，几段之间写「 · 」）：有选区时也看得见，到点淡出。</summary>
    private void Flash(string text, int milliseconds) => ShowHint(text.Split(HintDot), milliseconds / 1000.0, flashing: true);

    /// <summary>选区变了（ScreenshotSession.SetSelection / ClearSelection）：这块屏上贴着的译文换回原图，说一声。</summary>
    public void OnSelectionChanged()
    {
        UpdateSpanChrome();
        RectD? current = _session.HasSelection && _session.SelectionScreen == _screen ? _session.Selection : null;
        // 还在翻就动了选区：停掉这次，记下翻的是哪个（E6）
        if (_translating && current != _translatingSelection)
        {
            _interruptedTranslation = _translatingSelection;
            CancelTranslation();
        }

        // 标着的字贴着原来的选区：选区一动就退出选字（PLAN-v50）
        if (_pickingText && current != _pickedSelection)
        {
            StopPickingText();
        }

        // 卡片只属于翻的那个选区：和换回原文同时收（图马上整块换回原图，不用先换回译文）
        if (_card is not null && current != _cardSelection)
        {
            CloseTranslationCard(restoreTranslation: false);
        }

        if (_screen.Bgra.Length == 0 || !_untranslated.RestoreIfChanged(current, _screen.Bgra, _screen.Width))
        {
            return;
        }

        Log.Info("screenshot.overlay-restored");
        _translatedPatch = null;
        FrameChanged();
        Flash(T("选区变了，已换回原文"), 1500);
    }

    /// <summary>把译文图贴回冻结帧的选区位置；冻结帧的位图、画好的标注缓存（马赛克读的是冻结帧）重建。</summary>
    /// <param name="fades">换掉的那块原样留着淡出去（mac crossfadeImage：译文盖上去、看原文 / 换回译文）；马上要拿它出图的不淡。</param>
    private void Paste(byte[] patch, PixelBounds rect, bool fades = true)
    {
        var before = fades ? _screen.Crop(rect) : null;
        InPlaceOriginal.Paste(_screen.Bgra, _screen.Width, patch, rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
        FrameChanged();
        if (before is null)
        {
            return;
        }

        _swapped = CanvasBitmap.CreateFromBytes(
            _canvas, before, rect.Right - rect.Left, rect.Bottom - rect.Top,
            Windows.Graphics.DirectX.DirectXPixelFormat.B8G8R8A8UIntNormalized);
        _swappedRect = new Windows.Foundation.Rect(
            rect.Left / _scale, rect.Top / _scale, (rect.Right - rect.Left) / _scale, (rect.Bottom - rect.Top) / _scale);
        _swappedAt = Stopwatch.GetTimestamp();
        Animate(SwapSeconds);
    }

    /// <summary>交叉淡变多久（mac Style.Beat.crossfade）。只动透明度，减弱动态效果时照样淡。</summary>
    private const double SwapSeconds = 0.18;

    /// <summary>刚被换掉的那块原样，正盖在新的上面淡出去；没在淡是 null。</summary>
    private CanvasBitmap? _swapped;
    private Windows.Foundation.Rect _swappedRect;
    private long _swappedAt;

    /// <summary>画在冻结帧上面、压暗和标注下面。</summary>
    private void DrawSwap(CanvasDrawingSession ds)
    {
        if (_swapped is not { } swapped)
        {
            return;
        }

        var left = 1 - Since(_swappedAt) / SwapSeconds;
        if (left > 0)
        {
            ds.DrawImage(swapped, _swappedRect, swapped.Bounds, (float)left);
            return;
        }

        swapped.Dispose();
        _swapped = null;
    }

    private void FrameChanged()
    {
        _bitmap?.Dispose();
        _bitmap = null;
        _swapped?.Dispose();
        _swapped = null;
        _layer?.Dispose();
        _layer = null;
        _layerItems = null;
        _canvas.Invalidate();
    }

    /// <summary>
    /// 翻译中、在图上选字的认字中：选区先压暗一点（白底上白光叠白也看得出），再一条浅白渐变从左扫到右（1.1 s 一轮，缓进缓出）；
    /// 减弱动态效果时不扫，只留压暗那一层。
    /// </summary>
    private void DrawTranslating(CanvasDrawingSession ds, RectD selection)
    {
        if (!_translating && !(_pickingText && !_textReady))
        {
            return;
        }

        var rect = new Windows.Foundation.Rect(
            selection.X / _scale, selection.Y / _scale, selection.Width / _scale, selection.Height / _scale);
        ds.FillRectangle(rect, Color.FromArgb(26, 0, 0, 0));
        if (Motion.Reduced)
        {
            return;
        }

        var band = Math.Max(60, rect.Width * 0.5);
        var distance = rect.Width + band;
        var t = (Environment.TickCount64 - _translateStarted) / 1000.0 / SweepSeconds % 1;
        var eased = t < 0.5 ? 2 * t * t : 1 - Math.Pow(-2 * t + 2, 2) / 2;
        var left = rect.X - band + eased * distance;
        using var layer = ds.CreateLayer(1, rect);
        using var brush = new CanvasLinearGradientBrush(ds, new[]
        {
            new CanvasGradientStop { Position = 0, Color = Color.FromArgb(0, 255, 255, 255) },
            new CanvasGradientStop { Position = 0.5f, Color = Color.FromArgb(140, 255, 255, 255) },
            new CanvasGradientStop { Position = 1, Color = Color.FromArgb(0, 255, 255, 255) },
        })
        {
            StartPoint = new System.Numerics.Vector2((float)left, 0),
            EndPoint = new System.Numerics.Vector2((float)(left + band), 0),
        };
        ds.FillRectangle(new Windows.Foundation.Rect(left, rect.Y, band, rect.Height), brush);
    }
}
