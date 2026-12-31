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

    /// <summary>键盘在浮窗里（mac isKeyWindow）；固定着、点到别的程序里去了的不算。</summary>
    public static bool HasKeyboard => _window is { IsVisible: true, HasKeyboard: true };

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
        OverlayHost.HideUnlessPinned();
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
            BeepIfCapturing();
            return;
        }

        _selectionBusy = true;
        try
        {
            // 自家浮层拿着键盘的先收起（不然读到的是自己）；键盘在别的程序里的不动：固定着的浮窗原地换成新的译文，不先没了再出来
            // （mac yieldKeyForSelection 只收是 key 的那块）
            if (OverlayHost.HasKeyboard)
            {
                OverlayHost.Hide(restoreForeground: false);
            }

            if (HasKeyboard)
            {
                _window?.Hide(restoreForeground: false);
            }

            // 取词时的前台：替换原文要粘回它，粘之前核对进程还是不是它（PLAN-v9-translate B7）。
            // 前台是便签、正文里选了字（PLAN-v13 第 8 批，同 mac「便签里划词」）：直接读选区，不发 Ctrl+C；替换照常粘回那扇便签窗口。
            var source = Foreground.Get();
            // 便签正文里没有选中的字：当没取到，不去读（那边的 Ctrl+C 不是选中的字）
            var editor = NoteEditing.Focused();
            var note = editor is { SelectedText.Length: > 0 } ? NoteSelection(editor) : null;
            var target = Foreground.IsOurs(source) && note is null
                ? null
                : new ReplaceTarget(string.Empty, source, Foreground.PidOf(source), note is null ? null : NoteReplacement(editor!));
            // 读别的程序的选区花了多久（慢了记日志，PLAN-v41 R212）
            long? reading = null;
            string? text = note;
            if (editor is null)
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
        OverlayHost.HideUnlessPinned();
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
    public static void ShowRecognized(string text)
    {
        // 原文记进剪贴板历史（PLAN §9.4）；没开「复制识别出的原文」时不覆盖剪贴板。
        OcrService.KeepRecognized(text);
        _window ??= new TranslateWindow();
        _window.ShowText(text, fromCopy: false);
    }

    /// <param name="ends">用户特意关的（见 TranslateWindow.Hide）；别的面板打开、开始截图这些让它让路的不算。</param>
    /// <param name="fades">原地淡出：只给「用户关掉」（自检用；程序自己收的当场没）。</param>
    public static void Hide(bool restoreForeground = false, bool ends = false, bool fades = false) => _window?.Hide(restoreForeground, ends, fades);

    /// <summary>剪贴板面板、启动器要出来：没固定的收起，固定着的留在原处（mac：没固定的丢了键盘自己收，固定着的不收）。</summary>
    public static void HideUnlessPinned()
    {
        if (!SettingsService.Current.TranslatePinned)
        {
            Hide(restoreForeground: false);
        }
    }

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
    /// 便签里划的词换成译文（一步撤销，换的是存的形式）：还是那条便签、选的还是那段字才换，不然给 false（同 mac NoteSelection.replace）。
    /// </summary>
    private static Func<string, bool> NoteReplacement(NoteEditor editor)
    {
        var (id, selected) = (editor.NoteId, editor.SelectedText);
        return text =>
        {
            if (id is null || editor.NoteId != id || editor.SelectedText != selected)
            {
                return false;
            }

            editor.InsertText(text);
            return true;
        };
    }

    /// <summary>译文写进剪贴板、记进剪贴板历史。</summary>
    private static bool CopyResult(string text)
    {
        if (!ClipboardWriter.WriteText(text))
        {
            return false;
        }

        ClipboardService.Instance?.MarkOwnWrite();
        ClipboardService.Instance?.Store.RecordOwnText(text);
        return true;
    }

    /// <summary>没换成：译文留在剪贴板，说一声为什么。</summary>
    private static bool CopyInstead(string text, string reason, NoticeTone tone)
    {
        if (CopyResult(text))
        {
            NoticeHost.ShowWith(T("已复制译文"), reason, tone, Glyphs.Copy, null);
        }
        else
        {
            NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着"), NoticeTone.Error);
        }

        return false;
    }

    /// <summary>
    /// 用译文换掉取词时选中的那段（浮窗「替换原文」、划词翻译并替换共用，PLAN-v70 R430，照 mac pasteBack）：便签里的直接换；别的程序切回去、
    /// 核对选中的还是原来那段（等译文的几秒里点到了别处，会粘进别的输入框）再粘，粘完看那段还选不选着（只读的网页、文档粘不进去）。
    /// UIA 读不到的程序照旧直接粘、当作成了。返回换成了没有；没换成的这里已经说过原因、译文也已经拷好。
    /// </summary>
    public static async Task<bool> ReplaceAsync(string text, ReplaceTarget target)
    {
        if (target.Note is { } replace)
        {
            return replace(text) || CopyInstead(text, T("便签里的原文已经改了，没有替换"), NoticeTone.Normal);
        }

        bool IsThere() => Foreground.PidOf(Foreground.Get()) == target.ProcessId;

        if (target.Window == default || Foreground.PidOf(target.Window) != target.ProcessId)
        {
            return CopyInstead(text, T("取词的窗口已经关了，没有替换"), NoticeTone.Normal);
        }

        // 浮窗收起后前台可能还没还回去；切不回去的交给 Paster 说（管理员窗口、没能切回）
        var before = IsThere() || Foreground.Restore(target.Window) ? await SelectionReader.CurrentAsync() : (SelectionReadKind.Unknown, null);
        if (!SelectionRead.StillSelects(target.Text, before.Kind, before.Text))
        {
            // 前台刚还回去，那边的焦点可能还没落好：等一下再认一次
            await Task.Delay(100);
            before = await SelectionReader.CurrentAsync();
        }

        if (!SelectionRead.StillSelects(target.Text, before.Kind, before.Text))
        {
            Log.Info("translate.replace-changed");
            return CopyInstead(text, T("选中的文字已经变了，没有替换"), NoticeTone.Warning);
        }

        if (!Paster.Paste(target.Window, () => CopyResult(text), ClipboardService.Instance, keepsPinned: true))
        {
            return false;
        }

        if (before.Kind == SelectionReadKind.Unknown || text == target.Text)
        {
            return true;
        }

        // 粘完那段还原样选着 = 没粘进去。读到变了就是成了，最多看 0.8 秒；用户换去别处就不看了
        for (var round = 0; round < 8; round++)
        {
            await Task.Delay(100);
            if (!IsThere() || await SelectionReader.CurrentAsync() != before)
            {
                return true;
            }
        }

        Log.Warn("translate.replace-unchanged");
        NoticeHost.ShowWith(T("已复制译文"), T("这里粘不进去，原文没有变"), NoticeTone.Warning, Glyphs.Copy, null);
        return false;
    }

    /// <summary>被「正在截图」拦下的响一声。</summary>
    private static void BeepIfCapturing()
    {
        if (ScreenshotSession.IsActive)
        {
            SystemSound.Beep();
        }
    }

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
            NoticeHost.ShowWith(T("已取消划词翻译并替换"), string.Empty, NoticeTone.Normal, Glyphs.Close, null);
            return;
        }

        if (_selectionBusy || ScreenshotSession.IsActive)
        {
            BeepIfCapturing();
            return;
        }

        // 前台是便签（PLAN-v13 第 8 批）：直接读选区、译完换掉选区，不经剪贴板；没选字的不去读
        var editor = NoteEditing.Focused();
        // 自家浮层在前台时先收起、把前台还给原来的程序：不然读到的、粘进去的都是自己。
        // 固定着的翻译浮窗收起后，替换完（成没成都算）不抢焦点地原样露回来（PLAN-v11 C5，同 mac）。
        var reappear = false;
        if (editor is null)
        {
            // 固定着、键盘在别的程序里的剪贴板面板不动（mac yieldKeyForSelection 只收是 key 的）
            if (OverlayHost.HasKeyboard)
            {
                OverlayHost.Hide(restoreForeground: true);
            }

            if (_window is { IsVisible: true } window && Foreground.IsOurs(Foreground.Get()))
            {
                reappear = SettingsService.Current.TranslatePinned;
                window.Hide(restoreForeground: true);
            }
        }

        // 取词期间再按一次就取消了，所以取词之前就放上去
        var cts = new CancellationTokenSource();
        _replace = cts;
        try
        {
            var source = Foreground.Get();
            var target = new ReplaceTarget(
                string.Empty, source, Foreground.PidOf(source), editor is { SelectedText.Length: > 0 } ? NoteReplacement(editor) : null);
            string? text;
            _selectionBusy = true;
            try
            {
                text = editor is null
                    ? await SelectionReader.ReadAsync(CancellationToken.None)
                    : target.Note is null ? null : NoteSelection(editor);
            }
            finally
            {
                // 取完词就放开，等网络时不挡别的热键。
                _selectionBusy = false;
            }

            if (cts.IsCancellationRequested)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                NoticeHost.Show(T("没有选中文字"), string.Empty, NoticeTone.Warning);
                return;
            }

            // 进行中的提示：一直挂到出结果（最多 60 秒），慢的服务几秒就收走的话看着像没在翻（mac tone: .progress）
            NoticeHost.ShowProgress(T("翻译中…"), T("再按一次快捷键取消"), double.NaN, Glyphs.TextTranslateFilled,
                new NoticeAction(T("取消"), () =>
                {
                    if (_replace == cts)
                    {
                        TranslateAndReplace();
                    }
                }));
            var result = TranslateSession.Rewrap(await TranslateCoordinator.TranslateOnceAsync(text, cts.Token), text);
            if (cts.IsCancellationRequested)
            {
                return;
            }

            // 往下是粘贴和核对：再按一次快捷键就是新的一次，不算取消
            _replace = null;
            // 等结果的几秒里前台换了程序、或自家窗口到了前台：只复制，不把那个程序拉回来
            var now = Foreground.Get();
            if (target.Note is null && (source == default || Foreground.IsOurs(now) || Foreground.PidOf(now) != target.ProcessId))
            {
                CopyInstead(result, T("前台已不是取词的程序，没有替换"), NoticeTone.Normal);
                return;
            }

            if (await ReplaceAsync(result, target with { Text = text }))
            {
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
                NoticeHost.Show(T("翻译失败"), ex is TranslateError ? ex.Message : ErrorText.For(ex), NoticeTone.Error, new NoticeAction(T("重试"), TranslateAndReplace));
            }
        }
        finally
        {
            if (_replace == cts)
            {
                _replace = null;
            }

            cts.Dispose();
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
}
