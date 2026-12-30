// 翻译浮窗的入口：划词 / 输入 / 复制即译 / 截图翻译 / 剪贴板里的「翻译」，还有不开浮窗的「划词翻译并替换」。
// 划词取到词之前不显示浮窗（先显示会抢走原窗口的焦点，选区就没了）。
// 复制即译三档（PLAN-v29 T3，同 mac 存法）：CopyTranslate = 每次复制；TranslateCopyTwice = 连按两下 Ctrl+C（CopyTranslate 关着时才起作用）——
// 只在这一档、翻译开着时订 ModifierTapListener.RawKey（键盘的 Raw Input，只听不拦），按键喂给 Core CopyTwice，复制来了问它是不是连按的那一次。
using KittyTools.Core;
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static class TranslateHost
{
    private static readonly CopyTwice Twice = new();
    private static TranslateWindow? _window;
    private static bool _copyTranslateHooked;
    private static bool _copyTwiceHooked;
    private static bool _selectionBusy;

    /// <summary>正在跑的「划词翻译并替换」：再按一次热键取消。</summary>
    private static CancellationTokenSource? _replace;

    public static bool IsVisible => _window?.IsVisible == true;

    /// <summary>浮窗上的「增量翻译」亮着（PLAN-v60 §1）。</summary>
    public static bool IsIncremental => _window?.IsIncremental == true;

    /// <summary>UI 截图自检用；正常入口不碰。</summary>
    public static Microsoft.UI.Xaml.Window? WindowForProbe => _window;

    /// <summary>正在「备份剪贴板 → Ctrl+C → 还原」取词：忙时忽略重复热键，截图也让路（第二版 §2 第 4 条）。</summary>
    public static bool IsSelectionBusy => _selectionBusy;

    public static void Initialize() => ApplyCopyTranslate();

    /// <summary>设置一变就调（ShellRuntime、设置页、浮窗的开关）：复制即译两档任一开着就挂剪贴板；连按两下那一档才听键盘。</summary>
    public static void ApplyCopyTranslate()
    {
        var service = ClipboardService.Instance;
        if (service is null)
        {
            return;
        }

        var settings = SettingsService.Current;
        var copies = settings.CopyTranslate || settings.TranslateCopyTwice;
        if (copies != _copyTranslateHooked)
        {
            if (copies)
            {
                service.TextCopied += OnTextCopied;
            }
            else
            {
                service.TextCopied -= OnTextCopied;
            }

            _copyTranslateHooked = copies;
        }

        // 每次复制那一档开着时每次都翻，用不着认连按（同 mac watchesCopyTwice）
        var twice = settings.TranslateCopyTwice && !settings.CopyTranslate && Features.IsOn(Feature.Translate);
        if (twice != _copyTwiceHooked)
        {
            if (twice)
            {
                ModifierTapListener.RawKey += OnRawKey;
            }
            else
            {
                ModifierTapListener.RawKey -= OnRawKey;
            }

            _copyTwiceHooked = twice;
        }
    }

    private static void OnRawKey(uint key, bool up) => Twice.Key(key, up, Environment.TickCount64);

    /// <summary>设置里换了第一 / 第二语言：浮窗收着的话，下次输入翻译照新语言重译（mac languageChanged）。</summary>
    public static void MarkLanguagesChanged() => _window?.MarkLanguagesChanged();

    /// <param name="press">全局快捷键按出来的那一下（慢了记日志，PLAN-v41 R212）；托盘、启动器打开的是 null，不记。</param>
    public static void ToggleInput(HotKeyPress? press = null)
    {
        _window ??= new TranslateWindow();
        _window.ToggleInput();
        if (_window.IsVisible)
        {
            LogLatency("input", press, null);
        }
    }

    /// <summary>快捷键按下到浮窗露出慢了（超过 150 ms）记一条（mac logLatency，issue #81：看慢在交过来之前、取词还是建浮窗）。</summary>
    private static void LogLatency(string entry, HotKeyPress? press, long? readingMs)
    {
        if (press is { } pressed && HotKeyLatency.Note(pressed, readingMs, Environment.TickCount64) is { } note)
        {
            Log.Info($"hotkey.translate-slow entry={entry} {note}");
        }
    }

    public static void ShowInput(bool missedSelection = false)
    {
        OverlayHost.Hide(restoreForeground: false);
        _window ??= new TranslateWindow();
        _window.ShowInput(missedSelection);
    }

    /// <param name="press">全局快捷键按出来的那一下（慢了记日志，PLAN-v41 R212）；别的入口是 null。</param>
    public static async void ShowSelection(HotKeyPress? press = null)
    {
        // 连按两次 Alt+E 时两次「备份剪贴板 → Ctrl+C → 还原」会交错，第二次备份到的是第一次
        // Ctrl+C 的结果，用户原来的剪贴板就丢了。忙时直接忽略（同 mac：忙时忽略重复热键）。
        if (_selectionBusy || ScreenshotSession.IsActive)
        {
            Log.Info("translate.selection-busy");
            return;
        }

        _selectionBusy = true;
        try
        {
            OverlayHost.Hide(restoreForeground: false);
            _window?.Hide(restoreForeground: false);
            // 取词时的前台：替换原文要粘回它，粘之前核对进程还是不是它（PLAN-v9-translate B7）。
            // 前台是便签、正文里选了字（PLAN-v13 第 8 批，同 mac「便签里划词」）：直接读选区，不发 Ctrl+C；替换照常粘回那扇便签窗口。
            var source = Foreground.Get();
            var note = NoteEditing.Focused() is { } editor && editor.SelectedText.Length > 0 ? NoteSelection(editor) : null;
            var target = Foreground.IsOurs(source) && note is null ? null : new ReplaceTarget(string.Empty, source, Foreground.PidOf(source));
            // 读别的程序的选区花了多久（慢了记日志，PLAN-v41 R212）
            long? reading = null;
            string? text = note;
            if (text is null)
            {
                var started = Environment.TickCount64;
                text = await SelectionReader.ReadAsync(CancellationToken.None);
                reading = Environment.TickCount64 - started;
            }

            _window ??= new TranslateWindow();
            if (string.IsNullOrWhiteSpace(text))
            {
                _window.ShowInput(missedSelection: true);
            }
            else
            {
                _window.ShowSelection(text, target is null ? null : target with { Text = text });
            }

            LogLatency("selection", press, reading);
        }
        catch (Exception ex)
        {
            Log.Error("translate.selection-failed", ex);
        }
        finally
        {
            _selectionBusy = false;
        }
    }

    public static void ShowText(string text, bool fromCopy = false)
    {
        OverlayHost.Hide(restoreForeground: false);
        _window ??= new TranslateWindow();
        _window.ShowText(text, fromCopy);
    }

    /// <summary>剪贴板面板里的 Ctrl+T：剪贴板面板留着，浮窗只露出（PLAN §7.4）。</summary>
    public static void ShowTextKeepOverlay(string text)
    {
        _window ??= new TranslateWindow();
        _window.ShowTextPassive(text);
    }

    /// <summary>
    /// 截图翻译：原文按设置记进剪贴板历史、或当成复制一次（F6）；浮窗照「浮窗位置」放（跟随鼠标 / 上次位置，D2 照 mac）。
    /// </summary>
    /// <param name="shot">截图翻译、截图工具栏的「翻译」交过来的那块图（浮窗上给「盖回原图」，PLAN-v41 R210）；钉图上的翻译没有。</param>
    public static void ShowRecognized(string text, TranslateOverlayShot? shot = null)
    {
        if (SettingsService.Current.TranslateCopyRecognized && ClipboardWriter.WriteText(text))
        {
            ClipboardService.Instance?.MarkOwnWrite();
        }

        // 原文记进剪贴板历史（PLAN §9.4）；没开「复制识别出的原文」时不覆盖剪贴板。
        ClipboardService.Instance?.Store.RecordOwnText(text);
        _window ??= new TranslateWindow();
        _window.ShowText(text, fromCopy: false);
        // 钉图归截图这个功能：截图关着时不给（mac translateInPanel）；增量翻译接起来的不止这一张图，也不给
        if (shot is not null && !_window.IsIncremental && Features.IsOn(Feature.Screenshot))
        {
            _window.SetOverlayShot(shot);
        }
    }

    /// <summary>
    /// 翻译浮窗上的「盖回原图」（PLAN-v41 R210，mac bbf72a35 / 6931460b overlayInPlace）：用截图翻译交过来的那张图走截图页里就地翻的同一套
    /// （ScreenshotTranslator），钉在框选的原处。原文在浮窗那一次已经记过历史，这次不再记、不再写剪贴板。慢了（0.3 s，mac showIfSlow）提示上说「正在盖回原图…」；
    /// 提示上的「以后都这样」才打开设置里的选单，不替人改设置（设置里已经是盖回时不给）。
    /// </summary>
    public static async void OverlayInPlace(TranslateOverlayShot shot)
    {
        // 浮窗开着时关掉了截图（钉图归它）：钉不上，别白翻一遍
        if (!Features.IsOn(Feature.Screenshot))
        {
            SystemSound.Beep();
            return;
        }

        _window?.Hide(restoreForeground: true);
        var finished = false;
        _ = SlowNoticeAsync();
        try
        {
            var outcome = await ScreenshotTranslator.TranslateAsync(
                shot.Bgra, shot.Width, shot.Height, shot.Scale, (_, _) => { }, CancellationToken.None, records: false);
            finished = true;
            // 合成要几秒：这期间又开始了截图，等框选收了再钉（同 mac untilCaptureEnds）
            while (ScreenshotSession.IsActive)
            {
                await Task.Delay(100);
            }

            if (outcome.Image is not { } image)
            {
                NoticeHost.Show(T("没盖回去"), T("{0} 段都放不下", outcome.Leftovers.Count), NoticeTone.Warning);
                return;
            }

            if (await ImageCodec.BgraToPngAsync(shot.Width, shot.Height, image) is not { } png)
            {
                NoticeHost.Show(T("合成失败"), string.Empty, NoticeTone.Error);
                return;
            }

            PinHost.Show(png, shot.Bounds);
            // 放不下的段没盖上：截图页里列在译文卡片上，钉图没有那张卡，只说一声
            var detail = outcome.Leftovers.Count == 0 ? T("钉在框选的原处") : T("有 {0} 段放不下，没盖上", outcome.Leftovers.Count);
            var settings = SettingsService.Current;
            var always = new NoticeAction(T("以后都这样"), () =>
            {
                settings.TranslateScreenshotOverlay = true;
                SettingsService.Save();
            });
            NoticeHost.Show(T("已盖回原图"), detail, NoticeTone.Success,
                settings.TranslateScreenshotOverlay ? Array.Empty<NoticeAction>() : new[] { always });
        }
        // 没成的原因照 mac overlayTranslate 的说法（每种只说一次）：没识别到字（警告 + 怎么办）、合成失败、翻译失败（带原因）
        catch (ScreenshotTranslator.Failure failure)
        {
            finished = true;
            switch (failure.Kind)
            {
                case ScreenshotTranslator.FailureKind.NoText:
                    NoticeHost.Show(T("没有识别到文字"), T("可以把选区框大一些再试"), NoticeTone.Warning);
                    break;
                // 识字出错（块 4 PLAN-v42 R220 分出来的一种，说法同截图页）
                case ScreenshotTranslator.FailureKind.Recognize:
                    NoticeHost.Show(T("文字识别失败"), T("请重试"), NoticeTone.Error);
                    break;
                case ScreenshotTranslator.FailureKind.Compose:
                    NoticeHost.Show(T("合成失败"), string.Empty, NoticeTone.Error);
                    break;
                // 没装识字组件：和截图翻译入口同一种说法、同一颗打开系统设置的按钮（ScreenshotSession.TranslateSelectionAsync）
                case ScreenshotTranslator.FailureKind.NoEngine:
                    NoticeHost.Show(
                        T("没装中文识字组件"),
                        T("设置 › 时间和语言 › 语言和区域 › 中文 › 语言选项 › 光学字符识别"),
                        NoticeTone.Warning,
                        NoticeActions.SystemSettings("ms-settings:regionlanguage"));
                    break;
                // 没有启用的翻译服务：原因原样说
                default:
                    NoticeHost.Show(T("翻译失败"), failure.Message, NoticeTone.Error);
                    break;
            }
        }
        catch (TranslateError error)
        {
            finished = true;
            NoticeHost.Show(T("翻译失败"), error.Message, NoticeTone.Error);
        }
        catch (Exception ex)
        {
            finished = true;
            Log.Error("translate.overlay-in-place-failed", ex);
            NoticeHost.Show(T("合成失败"), string.Empty, NoticeTone.Error);
        }

        async Task SlowNoticeAsync()
        {
            await Task.Delay(300);
            if (!finished)
            {
                // 进行中：一直挂着、带一条走动的进度条，直到结果那条换上（mac island.showIfSlow 是进度态，不是几秒就收的普通提示）
                NoticeHost.ShowProgress(T("正在盖回原图…"), string.Empty, double.NaN);
            }
        }
    }

    /// <param name="ends">用户特意关的（见 TranslateWindow.Hide）；别的面板打开、开始截图这些让它让路的不算。</param>
    public static void Hide(bool restoreForeground = false, bool ends = false) => _window?.Hide(restoreForeground, ends);

    /// <summary>长截图开始：固定着、压在选区上的浮窗先藏起来，拍完放回（CoveringWindows）；正在翻译的照常翻完。</summary>
    public static void StepAside(PixelBounds rect)
    {
        if (_window is { IsVisible: true } window)
        {
            CoveringWindows.StepAside(window, rect, () => window.IsVisible);
        }
    }

    public static void AuditAccessibility() => _window?.AuditAccessibility();

    /// <summary>启动 3 秒后预建翻译浮窗（第二版 §4.2）。</summary>
    public static void Prewarm()
    {
        try
        {
            _window ??= new TranslateWindow();
            Log.Info("translate.prewarmed");
        }
        catch (Exception ex)
        {
            Infrastructure.Log.Warn($"translate.prewarm-failed {ex.GetType().Name}");
        }
    }

    /// <summary>打开设置 › 翻译；serviceId 不为空时直达那个服务的详情（错误卡的「打开设置」，F14）。</summary>
    public static void OpenSettings(string? serviceId = null)
    {
        _window?.Hide(restoreForeground: false);
        if (serviceId is null)
        {
            // PLAN-v28 X9：落到「翻译服务」那一组
            ShellRuntime.Instance?.ShowSettingsItem("translate.services");
        }
        else
        {
            ShellRuntime.Instance?.ShowSettings(welcome: false, page: "translate", service: serviceId);
        }
    }

    /// <summary>便签正文里选的字（翻译用：图片令牌去掉，任务方框、标记照原样——同 mac 读的是存的形式）。</summary>
    private static string NoteSelection(NoteEditor editor) => NoteImages.Stripping(editor.SelectedText);

    /// <summary>
    /// 划词翻译并替换（静默，照 mac translateAndReplace，PLAN-v9-translate F7）：取词 → 第一个启用的服务翻译（等完整结果）→
    /// 补回原选区首尾的空白 → 粘回替换选区。不开浮窗，用轻提示报进度和结果；翻译期间再按一次热键取消。默认不设快捷键。
    /// 等结果的几秒里前台换了程序、或自家窗口到了前台，就只复制不粘（免得粘进别处）。
    /// </summary>
    public static async void TranslateAndReplace()
    {
        if (_replace is { } running)
        {
            running.Cancel();
            _replace = null;
            NoticeHost.Show(T("已取消划词翻译并替换"), string.Empty, NoticeTone.Normal);
            return;
        }

        if (_selectionBusy || ScreenshotSession.IsActive)
        {
            return;
        }

        // 前台是便签、正文里选了字（PLAN-v13 第 8 批）：读选区、译完直接换掉选区（不经剪贴板）
        if (NoteEditing.Focused() is { } noteEditor && noteEditor.SelectedText.Length > 0)
        {
            await ReplaceInNoteAsync(noteEditor);
            return;
        }

        // 自家浮层在前台时先收起、把前台还给原来的程序：不然读到的、粘进去的都是自己。
        // 固定着的翻译浮窗收起后，替换完（成没成都算）不抢焦点地原样露回来（PLAN-v11 C5，同 mac）。
        OverlayHost.Hide(restoreForeground: true);
        var reappear = false;
        if (_window is { IsVisible: true } window && Foreground.IsOurs(Foreground.Get()))
        {
            reappear = SettingsService.Current.TranslatePinned;
            window.Hide(restoreForeground: true);
        }

        try
        {
            var source = Foreground.Get();
            var pid = Foreground.PidOf(source);
            string? text;
            _selectionBusy = true;
            try
            {
                text = await SelectionReader.ReadAsync(CancellationToken.None);
            }
            finally
            {
                // 取完词就放开，等网络时不挡别的热键。
                _selectionBusy = false;
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                NoticeHost.Show(T("没有选中文字"), string.Empty, NoticeTone.Warning);
                return;
            }

            var cts = new CancellationTokenSource();
            _replace = cts;
            NoticeHost.Show(T("翻译中…"), T("再按一次快捷键取消"), NoticeTone.Normal,
                new NoticeAction(T("取消"), () =>
                {
                    if (_replace == cts)
                    {
                        TranslateAndReplace();
                    }
                }));
            try
            {
                var result = TranslateSession.Rewrap(await TranslateCoordinator.TranslateOnceAsync(text, cts.Token), text);
                if (cts.IsCancellationRequested)
                {
                    return;
                }

                var now = Foreground.Get();
                if (source == default || Foreground.IsOurs(now) || Foreground.PidOf(now) != pid)
                {
                    if (ClipboardWriter.WriteText(result))
                    {
                        ClipboardService.Instance?.MarkOwnWrite();
                        ClipboardService.Instance?.Store.RecordOwnText(result);
                    }

                    NoticeHost.Show(T("已复制译文"), T("前台已不是取词的程序，没有替换"), NoticeTone.Normal);
                    return;
                }

                // 失败时 Paster 自己会说原因（切不回去 / 管理员窗口 / 剪贴板被占）。
                if (Paster.Paste(source, () => ClipboardWriter.WriteText(result), ClipboardService.Instance))
                {
                    ClipboardService.Instance?.Store.RecordOwnText(result);
                    NoticeHost.Show(T("已替换为译文"), TranslateSession.Excerpt(result), NoticeTone.Success);
                }
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested)
            {
                // 取消时提示已经换成「已取消」了。
            }
            catch (Exception ex)
            {
                if (!cts.IsCancellationRequested)
                {
                    // 重试 = 再划一次：前台还是取词的程序（点提示不激活本 App），选区多半还在。
                    NoticeHost.Show(T("翻译失败"), ex.Message, NoticeTone.Error, new NoticeAction(T("重试"), TranslateAndReplace));
                }
            }
            finally
            {
                if (_replace == cts)
                {
                    _replace = null;
                }

                cts.Dispose();
            }
        }
        finally
        {
            if (reappear)
            {
                _window?.Reappear();
            }
        }
    }

    private static void OnTextCopied(string text)
    {
        // 每次复制都问一下（顺手消掉过期的连按）
        var twice = Twice.Copied(Environment.TickCount64);

        // REVIEW R57：翻译功能关着就别弹浮窗（托盘里那个开关这时候也是藏着的，关不掉）。状态屏里也不弹（PLAN-v12 N5，mac 同样）。
        if (!Features.IsOn(Feature.Translate) || StatusScreenHost.Active)
        {
            return;
        }

        var everyCopy = SettingsService.Current.CopyTranslate;
        if (!(everyCopy || (twice && SettingsService.Current.TranslateCopyTwice)) || string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        // 去重跟最近一次翻译的原文比，不管它是从哪个入口来的（F18，mac worthTranslating 的 translated）。
        // 连按两下 Ctrl+C 是用户特意要的：刚翻过的同一段也照翻（网址、路径、纯数字照旧不翻，PLAN-v29 T3 同 mac）。
        var (first, second) = TranslateServiceStore.Instance?.Languages ?? (Lang.ZhHans, Lang.En);
        if (!CopyTranslateRules.WorthTranslating(text, everyCopy ? _window?.LastSource(text) : null, first, second))
        {
            return;
        }

        ShowText(text, fromCopy: true);
    }

    /// <summary>便签里的「划词翻译并替换」：译完时还是那条便签、选的还是那段字才换（一步撤销，换的是存的形式）；不然只复制译文。</summary>
    private static async Task ReplaceInNoteAsync(NoteEditor editor)
    {
        var noteId = editor.NoteId;
        var selected = editor.SelectedText;
        var text = NoteSelection(editor);
        if (string.IsNullOrWhiteSpace(text))
        {
            NoticeHost.Show(T("没有选中文字"), string.Empty, NoticeTone.Warning);
            return;
        }

        var cts = new CancellationTokenSource();
        _replace = cts;
        NoticeHost.Show(T("翻译中…"), T("再按一次快捷键取消"), NoticeTone.Normal);
        try
        {
            var result = TranslateSession.Rewrap(await TranslateCoordinator.TranslateOnceAsync(text, cts.Token), text);
            if (cts.IsCancellationRequested)
            {
                return;
            }

            if (editor.NoteId == noteId && editor.SelectedText == selected)
            {
                editor.InsertText(result);
                ClipboardService.Instance?.Store.RecordOwnText(result);
                NoticeHost.Show(T("已替换为译文"), TranslateSession.Excerpt(result), NoticeTone.Success);
            }
            else if (ClipboardWriter.WriteText(result))
            {
                ClipboardService.Instance?.MarkOwnWrite();
                ClipboardService.Instance?.Store.RecordOwnText(result);
                NoticeHost.Show(T("已复制译文"), T("选区已经变了，没有替换"), NoticeTone.Normal);
            }
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            if (!cts.IsCancellationRequested)
            {
                NoticeHost.Show(T("翻译失败"), ex.Message, NoticeTone.Error);
            }
        }
        finally
        {
            if (_replace == cts)
            {
                _replace = null;
            }

            cts.Dispose();
        }
    }
}
