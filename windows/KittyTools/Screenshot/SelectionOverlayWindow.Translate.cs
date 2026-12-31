// 截图遮罩里的就地翻译（PLAN-v16 S1、PLAN-v64，mac SelectionView.translateInPlace）：截图翻译（框完松手自动翻）和工具栏的「翻译」都不收起遮罩——
// 选区上一条浅白扫光等待（1.1 s 一轮，减弱动态效果时只压暗），翻完把译文图贴回冻结帧的选区位置；已经画的标注留着（它们一直画在冻结帧上面），
// 人还在截图页，可以接着标注 / 复制 / 保存。特意选过「在浮窗里看」的人（TranslateScreenshotOverlay 是关的）照旧去翻译浮窗。
// 翻好几段先贴几段（扫光照扫），整张翻完再换成最后那张；图上已经有译文的（同一个选区再翻）不贴半截。这次没翻成的话先贴上的换回原文。
// 译文只属于翻的那个选区（PLAN-v18 S6，mac 758c4d44）：选区一变就停掉正在翻的、把原图贴回冻结帧；同一个选区再翻从原图翻（Core InPlaceOriginal）。
// 挪、拉、改尺寸的停下 0.4 秒后自动重翻（PLAN-v64，RetranslateSoon）；另框一个新的不接着翻（截图翻译框完照常自动翻），误拖太小又退回原来
// 那个选区的接着翻。
// 打码、不透明的矩形椭圆盖住的字不认、不发出去、不记进历史；翻的途中盖字的标注变了就停掉、松手后按新的重来（CoversChanged）。
// 认出来的字留着（_recognition）：换语言、换服务时选区和盖住的地方都没变就不再认一遍。
// 翻完总挂译文卡片（PLAN-v18 S7 S9，.TranslationCard.cs）：到 10 pt 也放不下的段图上留原文、译文进卡片；一段都没画时图回到原图。
// 点图上翻好的一段，卡片换成只看这一段的原文和译文（BlockPress、ShowBlock）。
// Esc、收起遮罩、右键重新框都停掉翻译（取消点在每段开头，取消后不再发新请求）。
// 这一次改走翻译浮窗、不改设置（PLAN-v49，mac f1cd7768，TranslateInPanelOnce）：译文卡片上和翻译 ▾ 里的「在浮窗里看」，和就地翻时只认出一个词
// （盖回去只是一个译词，浮窗里有词典释义、读音；选区停下自动重翻的不去，不然截图页自己没了）。跨屏的选区贴不回一块屏，也走浮窗。
using System.Diagnostics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace KittyTools;

internal sealed partial class SelectionOverlayWindow
{
    private const double SweepSeconds = 1.1;

    /// <summary>翻完的一份（卡片收了也留着，选区一变才丢）：放不下的段、全部译文、图上画没画、哪家翻的、每一段在屏幕上的哪（物理像素）。</summary>
    private sealed record PageTranslation(
        IReadOnlyList<(string Source, string Translation)> Leftovers, string Text, bool Toggles, string? Service,
        IReadOnlyList<(RectD Area, string Source, string Translation)> Blocks);

    private readonly InPlaceOriginal _untranslated = new();

    private CancellationTokenSource? _translateCts;
    private bool _translating;
    private long _translateStarted;

    private PageTranslation? _translation;

    /// <summary>卡片上正单独看着哪一段（_translation.Blocks 的下标）；null = 平常的卡片。</summary>
    private int? _shownBlock;

    /// <summary>这一次翻的时候盖住字的那几块（连正在拖的那块）。</summary>
    private IReadOnlyList<RectD> _translatingCovers = Array.Empty<RectD>();

    /// <summary>上一次认出来的字，和它是哪个选区、盖住了哪几块时认的。</summary>
    private (RectD Selection, IReadOnlyList<OverlayRect> Covered, ScreenshotTranslator.Recognized Value)? _recognition;

    /// <summary>上一次看到的选区（这块屏上的）：和它比才知道这一下动没动。</summary>
    private RectD? _followedSelection;

    /// <summary>等选区停下来再翻；不在等是 null。</summary>
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _retranslation;

    /// <summary>就地翻译中（选区上扫光）。</summary>
    public bool IsTranslating => _translating;

    /// <summary>就地翻译选区：裁出冻结帧（不带标注）→ 识字、逐段翻译、合成 → 贴回冻结帧。</summary>
    /// <param name="looksUp">只认出一个词时改去浮窗查词：人点的才去。</param>
    public async void TranslateInPlace(bool looksUp = true)
    {
        StopRetranslation();
        if (_translating || _session.Mode != ScreenshotMode.Capture || !_session.HasSelection || _session.SelectionScreen != _screen)
        {
            return;
        }

        if (_session.Spans)
        {
            // 跨屏的选区不能盖回（PLAN-v30 §4，X2：翻好的字贴回一块屏的冻结帧）
            if (looksUp)
            {
                TranslateInPanelOnce();
            }

            return;
        }

        if (_redaction is { IsCompleted: false })
        {
            // 一键打码还在识字：等它落下再翻，不然号码先发出去了
            RetranslateSoon();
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
        var area = new RectD(rect.Left, rect.Top, rect.Width, rect.Height);
        _translatingCovers = CoversOf(_draft is { } draft ? _document.Items.Append(draft) : _document.Items);
        var covered = _translatingCovers.Select(cover => OverlayPage.Covered(cover, area)).OfType<OverlayRect>().ToList();
        // 图上已经有译文的（同一个选区再翻）不贴半截：整张译文先变回一半原文是倒退，等全部回来再换
        var previews = _translation is null;
        var cts = new CancellationTokenSource();
        _translateCts = cts;
        _translating = true;
        _translateStarted = Environment.TickCount64;
        CompositionTarget.Rendering += OnTranslateFrame;
        _canvas.Invalidate();
        Log.Info($"screenshot.overlay-begin auto={!looksUp} covered={covered.Count}");
        var progress = T("截图翻译中…");
        var showsProgress = false;
        string[] hints;
        try
        {
            Func<string, bool>? prefersPanel = looksUp ? TranslateCoordinator.PrefersPanel : null;
            Func<byte[], Task>? show = !previews
                ? null
                : arrived =>
                {
                    if (ReferenceEquals(_translateCts, cts) && _screen.Bgra.Length > 0)
                    {
                        Cover(arrived, selection, rect, crop);
                    }

                    return Task.CompletedTask;
                };
            // 字号下限按点算：冻结帧每 DIP 几个像素（150 % 缩放是 1.5）
            var outcome = await ScreenshotTranslator.TranslateAsync(
                crop, rect.Width, rect.Height, _scale,
                (done, total) =>
                {
                    // 批数多过同时请求数才来：要翻好几轮的，屏幕顶上说翻到第几批
                    if (showsProgress)
                    {
                        NoticeHost.UpdateProgress(progress, $"{done}/{total}", double.NaN);
                    }
                    else
                    {
                        showsProgress = true;
                        NoticeHost.ShowProgress(progress, $"{done}/{total}", double.NaN, Glyphs.Translate);
                    }
                },
                cts.Token, prefersPanel: prefersPanel, covered: covered, target: _session.TranslateTarget,
                recognized: _recognition is { } last && last.Selection == selection && last.Covered.SequenceEqual(covered) ? last.Value : null,
                onRecognized: value => _recognition = (selection, covered, value),
                show: show);
            if (cts.IsCancellationRequested || _screen.Bgra.Length == 0 || _session.SelectionScreen != _screen || _session.Selection != selection)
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
                Cover(patch, selection, rect, crop);
            }
            else
            {
                // 这次一段都没画（全进了卡片）：图回到原图，没有可换的
                DropTranslation();
            }

            StopTranslating();
            ShowTranslationCard(
                outcome.Leftovers, outcome.Translation, toggles: outcome.Image is not null, outcome.Service,
                outcome.Blocks.Select(block => (OverlayPage.OnScreen(block.Area, area), block.Source, block.Translation)).ToList());
            hints = OverlayPage.Hints(outcome.Leftovers.Count, outcome.Failed, outcome.Image is not null).ToArray();
            // 出了卡片读屏要知道（顶部提示只是看的）
            Announce(string.Join(SelectionAnnouncement.Comma, hints));
            Log.Info($"screenshot.overlay-done leftovers={outcome.Leftovers.Count} failed={outcome.Failed} drew={outcome.Image is not null}");
        }
        catch (Exception) when (cts.IsCancellationRequested)
        {
            // 停它的那边管换不换回原文
            return;
        }
        catch (ScreenshotTranslator.Failure failure)
        {
            hints = new[] { failure.Message };
            // 没装识字组件、识字出错、没认出字、没有要翻的、没开服务、合成失败：遮罩顶上说一句，提示里也说（PLAN-v42 R220，mac 遮罩上和岛上各一遍）
            switch (failure.Kind)
            {
                case ScreenshotTranslator.FailureKind.NoEngine:
                    OcrService.SayNotInstalled();
                    break;
                case ScreenshotTranslator.FailureKind.Recognize:
                    NoticeHost.Show(T("文字识别失败"), T("请重试"), NoticeTone.Error);
                    break;
                case ScreenshotTranslator.FailureKind.NoText:
                    NoticeHost.Show(T("没有识别到文字"), T("可以把选区框大一些再试"), NoticeTone.Warning);
                    break;
                case ScreenshotTranslator.FailureKind.NothingToTranslate:
                    NoticeHost.Show(T("没有要翻译的文字"), T("认出来的是代码、网址，或者本来就是目标语言"), NoticeTone.Warning);
                    break;
                case ScreenshotTranslator.FailureKind.NoService:
                    NoticeHost.Show(T("翻译失败"), failure.Message, NoticeTone.Error);
                    break;
                case ScreenshotTranslator.FailureKind.Compose:
                    NoticeHost.Show(T("合成失败"), string.Empty, NoticeTone.Error);
                    break;
            }

            Fail();
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.overlay-failed {ex.GetType().Name}");
            // 遮罩顶上一句、提示里一句（mac 同）
            hints = new[] { ex is TranslateError ? ex.Message : T("翻译失败") };
            NoticeHost.Show(T("翻译失败"), ex is TranslateError ? ex.Message : string.Empty, NoticeTone.Error);
            Fail();
        }
        finally
        {
            if (showsProgress)
            {
                NoticeHost.HideIfShowing(progress);
            }

            if (ReferenceEquals(_translateCts, cts))
            {
                StopTranslating();
            }

            cts.Dispose();
        }

        Flash(string.Join(HintDot, hints), 1500);

        // 先贴上去的那几段没有下文了：换回原文，不留半截没有卡片、也换不回去的译文
        void Fail()
        {
            if (previews)
            {
                DropTranslation();
            }
        }
    }

    /// <summary>贴上译文（翻到一半的、整张的）：记下原图，换的那一下交叉淡变。</summary>
    private void Cover(byte[] patch, RectD selection, PixelBounds rect, byte[] original)
    {
        _untranslated.Remember(selection, rect.Left, rect.Top, rect.Width, rect.Height, original);
        _translatedPatch = patch;
        _translatedRect = rect;
        Paste(patch, rect);
    }

    /// <summary>图上贴着的译文（翻到一半的、整张的）换回原文，不出提示。</summary>
    private void DropTranslation()
    {
        _translatedPatch = null;
        _showingOriginal = false;
        if (!_untranslated.HasTranslation || _screen.Bgra.Length == 0)
        {
            return;
        }

        var before = _screen.Crop(_translatedRect);
        _untranslated.RestoreIfChanged(null, _screen.Bgra, _screen.Width);
        FrameChanged();
        CrossfadeFrom(before, _translatedRect);
    }

    private static List<RectD> CoversOf(IEnumerable<Annotation> items) => items.Select(item => item.Cover).OfType<RectD>().ToList();

    /// <summary>正在翻的时候盖住字的标注变了（盖上、挪开、撤销）：停掉这次、撤下贴了一半的，松手后按新的重认重翻。</summary>
    private void CoversChanged()
    {
        AbandonTranslation();
        Flash(T("打码变了，重新翻译"), 1500);
        RetranslateSoon();
    }

    /// <summary>停掉正在翻的；上一次只贴了一半（还没有一份完整的）就换回原文，不留半截。</summary>
    private void AbandonTranslation()
    {
        CancelTranslation();
        if (_translation is null)
        {
            DropTranslation();
        }
    }

    // MARK: 语言和服务

    /// <summary>翻译 ▾：译成什么语言、先用哪家服务，和这一次改在浮窗里看（mac toggleTranslateMenu）。跨屏的选区盖不回去，只有最后一项。</summary>
    private IReadOnlyList<HudMenu.Entry> TranslateEntries()
    {
        var entries = new List<HudMenu.Entry>();
        if (!_session.Spans && _translateButton?.Parent is StackPanel { Children.Count: 2 } pair)
        {
            entries.AddRange(TranslateOptions(FrameOf(pair), FrameOf((FrameworkElement)pair.Children[1])));
        }

        entries.Add(new(T("在浮窗里看"), TranslateInPanelOnce));
        return entries;
    }

    /// <summary>译文卡片上的「语言和服务」：开着时再点一下收起。</summary>
    private void ToggleCardOptions(Button button)
    {
        if (!ClosesMenu(T("语言和服务")))
        {
            var frame = FrameOf(button);
            PresentMenu(T("语言和服务"), TranslateOptions(frame, frame).ToList(), frame);
        }
    }

    /// <summary>
    /// 盖回原图的两项选择（mac translateOptions）：译成什么语言（只管这一次截图）、先用哪家服务（记住）；点开是下一级菜单，挂在同一个地方。
    /// 开着的服务只有一家时没有第二项。
    /// </summary>
    private IEnumerable<HudMenu.Entry> TranslateOptions(RectD anchor, RectD owner)
    {
        yield return new(
            T("译成：{0}…", _session.TranslateTarget?.DisplayTitle() ?? T("自动")),
            () =>
            {
                var settings = SettingsService.Current;
                var (first, second) = Langs.Pair(settings.TranslateFirstLanguage, settings.TranslateSecondLanguage);
                ShowLanguages(OverlayPage.Languages(_session.TranslateTarget, first, second), more: false, anchor, owner);
            });
        var services = TranslateCoordinator.ReplaceServices();
        if (services.Count > 1)
        {
            var preferred = services.Find(service => service.Id == SettingsService.Current.TranslateOverlayService);
            yield return new(
                T("服务：{0}…", preferred is null ? T("按设置里的顺序") : TranslateCardView.DisplayName(preferred.Name)),
                () => PresentMenu(
                    T("语言和服务"),
                    services.Select(service => new HudMenu.Entry(
                            TranslateCardView.DisplayName(service.Name), () => ChooseTranslateService(service), Checked: service == preferred))
                        .Prepend(new(T("按设置里的顺序"), () => ChooseTranslateService(null), Checked: preferred is null))
                        .ToList(),
                    anchor, owner));
        }
    }

    private void ShowLanguages(IReadOnlyList<Lang> listed, bool more, RectD anchor, RectD owner)
    {
        var current = _session.TranslateTarget;
        HudMenu.Entry Row(Lang? lang) => new(lang?.DisplayTitle() ?? T("自动"), () => ChooseTranslateTarget(lang), Checked: lang == current);
        var entries = listed.Select(lang => Row(lang)).ToList();
        if (!more)
        {
            entries.Insert(0, Row(null));
            entries.Add(new(
                T("更多…"),
                () => ShowLanguages(Enum.GetValues<Lang>().Where(lang => !listed.Contains(lang)).ToList(), more: true, anchor, owner)));
        }

        PresentMenu(T("语言和服务"), entries, anchor, owner);
    }

    private void ChooseTranslateTarget(Lang? target)
    {
        Log.Info($"screenshot.overlay-target lang={target?.Code() ?? "auto"}");
        _session.TranslateTarget = target;
        TranslateAgain();
    }

    private void ChooseTranslateService(TranslateServiceConfig? service)
    {
        Log.Info($"screenshot.overlay-service kind={service?.Kind ?? "auto"}");
        SettingsService.Current.TranslateOverlayService = service?.Id;
        SettingsService.Save();
        TranslateAgain();
    }

    /// <summary>换了语言、服务：正在翻的停掉，马上按新的翻（字不重认）。</summary>
    private void TranslateAgain()
    {
        AbandonTranslation();
        TranslateInPlace();
    }

    // MARK: 点一段看原文

    /// <summary>
    /// 按下的这一点在翻好的一段上：交回没拖开就松手时做什么——卡片换成只看这一段的原文和译文，又点它就回到平常的卡片；拖开了照旧是挪选区。
    /// 不在任何一段上是 null（SelectionOverlayWindow.cs 的按下那里接，shot 块的 _blockPress）。
    /// </summary>
    private Action? BlockPress(PointD point)
        => BlockAt(point) is { } index ? () => ShowBlock(index == _shownBlock ? null : index) : null;

    private int? BlockAt(PointD point) => _translation is { } translation ? OverlayPage.BlockAt(translation.Blocks.Select(block => block.Area).ToList(), point) : null;

    /// <summary>卡片单独看哪一段；null = 平常的卡片。</summary>
    private void ShowBlock(int? index)
    {
        // 按下到松手之间结果可能换过一份（重翻回来了），段数变少的就当没点中
        _shownBlock = index is { } at && at < (_translation?.Blocks.Count ?? 0) ? at : null;
        if (_shownBlock is not null)
        {
            Log.Info("screenshot.overlay-block");
        }

        PlaceTranslationCard();
        UpdateCursor();
    }

    /// <summary>Esc：正单独看着一段就回到平常的卡片。</summary>
    private bool EscapeShownBlock()
    {
        if (_shownBlock is null)
        {
            return false;
        }

        ShowBlock(null);
        return true;
    }

    /// <summary>正单独看的那一段描一圈（mac blockOutline：1.5 截图强调色、外扩 3、圆角 4）。</summary>
    private void DrawShownBlock(CanvasDrawingSession ds)
    {
        if (_shownBlock is not { } index || _translation is not { } translation)
        {
            return;
        }

        var dip = ToDip(translation.Blocks[index].Area);
        ds.DrawRoundedRectangle(
            new Windows.Foundation.Rect(dip.X - 3, dip.Y - 3, dip.Width + 6, dip.Height + 6), 4, 4, Theme.Shot.Accent, 1.5f);
    }

    // MARK: 选区动了

    /// <summary>
    /// 翻过的选区动了：停下 0.4 秒后重翻（mac retranslateSoon）。手还按着、在画标注、在打字、开着菜单时接着等；切去录屏、在图上选字、
    /// 选区没了、拉到跨屏了就算了。
    /// </summary>
    private void RetranslateSoon()
    {
        StopRetranslation();
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(400);
        timer.Tick += (_, _) =>
        {
            if (_session.Mode != ScreenshotMode.Capture || !_session.HasSelection || _session.SelectionScreen != _screen ||
                _session.Spans || _pickingText)
            {
                StopRetranslation();
                return;
            }

            if (_drag != DragKind.None || _draggingChrome || _draft is not null || _textEditor is not null || _sizeEditing ||
                _menu is not null || _redaction is { IsCompleted: false })
            {
                return;
            }

            Log.Info("screenshot.overlay-settled");
            TranslateInPlace(looksUp: false);
        };
        _retranslation = timer;
        timer.Start();
    }

    private void StopRetranslation()
    {
        _retranslation?.Stop();
        _retranslation = null;
    }

    /// <summary>误拖、太小又退回了翻过的那个选区：接着翻（E6 评审）。</summary>
    private void ResumeInterruptedTranslation()
    {
        if (_retranslation is not null)
        {
            TranslateInPlace(looksUp: false);
        }
    }

    /// <summary>选区变了（ScreenshotSession.SetSelection / ClearSelection）：停掉正在翻的，贴着的译文换回原图、说一声，停下来再翻。</summary>
    public void OnSelectionChanged()
    {
        UpdateSpanChrome();
        RectD? current = _session.HasSelection && _session.SelectionScreen == _screen ? _session.Selection : null;
        if (current == _followedSelection)
        {
            return;
        }

        _followedSelection = current;
        var carried = _translating || _translation is not null || _untranslated.HasTranslation || _retranslation is not null;
        if (carried)
        {
            CancelTranslation();
        }

        // 标着的字贴着原来的选区：选区一动就退出选字（PLAN-v50）
        StopPickingText();
        if (_screen.Bgra.Length > 0 && _untranslated.RestoreIfChanged(current, _screen.Bgra, _screen.Width))
        {
            Log.Info("screenshot.overlay-restored");
            _translatedPatch = null;
            _showingOriginal = false;
            FrameChanged();
            // 框一个新的选区不接着翻；挪、拉、改尺寸的停下就重翻
            Flash(
                _drag == DragKind.Draw ? T("选区变了，已换回原文") : current is null ? T("已换回原文") : T("选区变了，停下后重新翻译"),
                1500);
        }

        // 卡片只属于翻的那个选区
        _translation = null;
        CloseTranslationCard(restoreTranslation: false);
        if (carried && current is not null)
        {
            RetranslateSoon();
        }
    }

    // MARK: 在浮窗里看

    /// <summary>译文卡片、翻译 ▾ 里的「在浮窗里看」（放不下、选区太小、要对比几家时用）。</summary>
    private void TranslateInPanelOnce()
    {
        CancelTranslation();
        _ = TranslateInPanelOnceAsync(CancellationToken.None);
    }

    /// <summary>这一次改走翻译浮窗、不改设置（mac translateInPanelOnce）：图换回没贴译文的那张再交出去，标注照旧叠上。</summary>
    private async Task TranslateInPanelOnceAsync(CancellationToken cancellationToken)
    {
        _translation = null;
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

    /// <summary>停掉就地翻译（和等着重翻的）：Esc 收起截图、右键重新框、这块屏被清掉时都要调。</summary>
    public void CancelTranslation()
    {
        StopRetranslation();
        _translateCts?.Cancel();
        StopTranslating();
    }

    private void StopTranslating()
    {
        _translateCts = null;
        if (!_translating)
        {
            return;
        }

        _translating = false;
        CompositionTarget.Rendering -= OnTranslateFrame;
        _canvas.Invalidate();
    }

    /// <summary>翻译、认字等着的每一帧：扫光往前走；顺手看盖住字的标注变没变（正拖着的那块等它落下）。</summary>
    private void OnTranslateFrame(object? sender, object args)
    {
        if (_translating && _draft is null && !CoversOf(_document.Items).SequenceEqual(_translatingCovers))
        {
            CoversChanged();
            return;
        }

        if (!Motion.Reduced)
        {
            _canvas.Invalidate();
        }
    }

    /// <summary>顶部提示临时换成一句（mac flashHint，几段之间写「 · 」）：有选区时也看得见，到点淡出。</summary>
    private void Flash(string text, int milliseconds) => ShowHint(text.Split(HintDot), milliseconds / 1000.0, flashing: true);

    /// <summary>把译文图贴回冻结帧的选区位置；冻结帧的位图、画好的标注缓存（马赛克读的是冻结帧）重建。</summary>
    /// <param name="fades">换掉的那块原样留着淡出去（mac crossfadeImage：译文盖上去、看原文 / 换回译文）；马上要拿它出图的不淡。</param>
    private void Paste(byte[] patch, PixelBounds rect, bool fades = true)
    {
        var before = fades ? _screen.Crop(rect) : null;
        InPlaceOriginal.Paste(_screen.Bgra, _screen.Width, patch, rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
        FrameChanged();
        if (before is not null)
        {
            CrossfadeFrom(before, rect);
        }
    }

    /// <summary>换掉的那块（before）盖在新的上面淡出去。</summary>
    private void CrossfadeFrom(byte[] before, PixelBounds rect)
    {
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

        // 四角跟着选区的圆角（mac translatingPulse.cornerRadius）
        var rect = ToDip(selection);
        using var shape = CanvasGeometry.CreateRoundedRectangle(ds, rect, SelectionRadius, SelectionRadius);
        ds.FillGeometry(shape, Color.FromArgb(26, 0, 0, 0));
        if (Motion.Reduced)
        {
            return;
        }

        var band = Math.Max(60, rect.Width * 0.5);
        var distance = rect.Width + band;
        // mac 的 easeInEaseOut（0.42, 0, 0.58, 1）
        var eased = ScrollPreview.CubicBezier(
            0.42, 0, 0.58, 1, (Environment.TickCount64 - _translateStarted) / 1000.0 / SweepSeconds % 1);
        var left = rect.X - band + eased * distance;
        using var layer = ds.CreateLayer(1, shape);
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

    /// <summary>逐帧自检：只摆出扫光，不真的翻。</summary>
    internal void ShowProbeSweep(bool on)
    {
        if (!on)
        {
            StopTranslating();
            return;
        }

        _translating = true;
        _translateStarted = Environment.TickCount64;
        CompositionTarget.Rendering += OnTranslateFrame;
        _canvas.Invalidate();
    }

    /// <summary>逐帧自检：选区贴上一块浅灰的「译文」（走真的那条路，换的那一下交叉淡变）。</summary>
    internal void ShowProbeCover()
    {
        var rect = ScreenshotOutput.SelectionPixels(_screen, _session.Selection);
        var original = _screen.Crop(rect);
        var patch = new byte[original.Length];
        Array.Fill(patch, (byte)0xE0);
        Cover(patch, _session.Selection, rect, original);
    }
}
