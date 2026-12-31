// 打关键词展开片段（PLAN-v26 C5，照 mac 0.10.3 SnippetExpand；设置 › 片段「打关键词展开片段」（PLAN-v29 C1 起），默认开）：在任何程序里打出某条片段的关键词，
// 就换成那条片段（{cursor}、{input} 照样能用）。Windows 的做法：
// - 听键盘复用连按修饰键那一份 Raw Input（ModifierTapListener.RawKey：只听不拦，不装低级键盘钩子），**只在开关开着、片段这个功能开着（PLAN-v29 C1：剪贴板关着照常）、
//   至少一条片段有关键词时才注册**——没设关键词的人零开销（日志 snippet-typing.listening=False）。
// - 虚拟键按前台线程的键盘布局（ToUnicodeEx，不改系统的死键状态）换成字，只在内存里记最近几个字（Core SnippetKeyBuffer），
//   不存盘、不进日志；换了前台窗口就清空。自己 SendInput 发的键 hDevice 是 0，Raw Input 那边已经滤掉。
// - 前台输入法在中文（日文、韩文）模式（PLAN-v68，mac 0.12.1；以前这时一概不记）：以字母结尾的关键词打完还在组字，不展开；cap/ 这种字母会先攒着、
//   和最后那个符号一起上屏的，等屏幕上光标前面真是这几个字才展开（SnippetKeyword.MayCommitEarly + UIA，最多 16 次 × 20 ms），
//   读不到就不展开；全是符号、数字的照常。
// - 认出来之后、删字之前又按了别的键、换了前台窗口就不展开：照键数退格会删错字、删到别处去。
// - 认出来：不展开的——设置 › 片段 › 高级「在这些应用里不展开片段」里的程序（PLAN-v30 §1；原来借剪贴板「不记录」那张）、焦点是密码框（UIA IsPassword）、提权的窗口（UIPI，发不过去，什么都不做）、
//   我们自己的窗口（便签里的展开没做，ponytail）；展开：存下原来的剪贴板（存不全就不展开，提示一声）→ 写上片段（不进历史、Win+V、云剪贴板）→
//   等修饰键松开 → 再核一次没接着打字、没换窗口 → SendInput 退格删掉关键词、Ctrl+V → {cursor} 往左挪 → 1 秒后把原来的放回去（这期间别人写过就不放）。
//   慢的几步（开剪贴板、等修饰键）都在核之前：核完马上删。没粘成的当场放回。带 {input} 的：退格之后打开剪贴板面板、选中这条、在面板里填空再粘（目标还是原来那扇窗口）。
// ponytail: 不听鼠标，点到别处接着打不清空（换窗口才清）；同一扇窗口里换了输入框也不清。要准就加鼠标的 Raw Input 只看按键位。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Accessibility;

namespace KittyTools;

internal static partial class SnippetTyping
{
    private static readonly SnippetKeyBuffer Buffer = new();
    private static HashSet<string> _keywords = new(StringComparer.Ordinal);
    private static HWND _window;
    private static bool _listening;
    private static bool _expanding;

    /// <summary>真键盘按下了几次（修饰键不算）：认出关键词之后又按过就不删字。</summary>
    private static int _presses;

    /// <summary>等输入法把字都上屏：看几次、隔多久（mac SnippetExpander.waitTyped）。</summary>
    private const int TypedChecks = 16;
    private const int TypedCheckMs = 20;

    /// <summary>问一次光标前面的字最多等多久（mac 每次 0.1 秒；UIA 要跨进程走好几趟，放宽些）：那个程序没应声就当读不到。</summary>
    private const int TypedAskMs = 300;

    /// <summary>设置、片段、功能开关变了时重新看要不要听键盘（ShellRuntime 在启动和这几样变化时调）。</summary>
    public static void Refresh()
    {
        var store = ClipboardService.Instance?.Store;
        _keywords = store is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : store.Items.Where(item => item is { Kind: ClipKind.Text, Snippet: true, Keyword: not null }).Select(item => item.Keyword!)
                .ToHashSet(StringComparer.Ordinal);
        // 跟着片段这个功能（PLAN-v29 C1，mac SnippetExpander.isOn）：剪贴板关着照常展开
        var wanted = SettingsService.Current.ClipboardSnippetExpand && Features.IsOn(Feature.Snippets) && _keywords.Count > 0;
        if (wanted == _listening)
        {
            return;
        }

        _listening = wanted;
        Buffer.Reset();
        if (wanted)
        {
            ModifierTapListener.RawKey += OnKey;
        }
        else
        {
            ModifierTapListener.RawKey -= OnKey;
        }

        Log.Info($"snippet-typing.listening={wanted} keywords={_keywords.Count}");
    }

    private static unsafe void OnKey(uint key, bool up)
    {
        // 只按 Shift、Ctrl、Alt、Win、Caps Lock 不出字
        if (!up && key is not (>= 0x10 and <= 0x12 or 0x14 or 0x5B or 0x5C or >= 0xA0 and <= 0xA5))
        {
            _presses++;
        }

        if (up || _expanding)
        {
            return;
        }

        var window = PInvoke.GetForegroundWindow();
        if (window != _window)
        {
            _window = window;
            Buffer.Reset();
        }

        if (window == default || Foreground.IsOurs(window))
        {
            return;
        }

        var thread = PInvoke.GetWindowThreadProcessId(window, null);
        var composing = ChineseImeMode(window);
        var control = Down(0x11);
        var alt = Down(0x12);
        var win = Down(0x5B) || Down(0x5C);
        var characters = Characters(key, thread);
        if (Buffer.Press(SnippetKeyBuffer.Classify(key, control, alt, win, characters), _keywords) is { } keyword)
        {
            // 输入法里以字母结尾的：打完还在组字，屏幕上不是这几个字
            if (!composing || !char.IsLetter(keyword[^1]))
            {
                _ = ExpandAsync(keyword, window, _presses, checksScreen: composing && SnippetKeyword.MayCommitEarly(keyword));
            }
        }
    }

    /// <param name="presses">认出关键词那一刻的 <see cref="_presses"/>。</param>
    /// <param name="checksScreen">删字之前先看光标前面真是这几个字（开着输入法、字母可能还没上屏）。</param>
    private static async Task ExpandAsync(string keyword, HWND window, int presses, bool checksScreen)
    {
        if (ClipboardService.Instance?.Store is not { } store ||
            store.Items.FirstOrDefault(item => item is { Kind: ClipKind.Text, Snippet: true } && item.Keyword == keyword) is not { } entry)
        {
            return;
        }

        var pid = Foreground.PidOf(window);
        if (Foreground.IsProcessElevated(pid) && !Foreground.IsProcessElevated((uint)Environment.ProcessId))
        {
            Log.Info("snippet-typing.skip reason=elevated");
            return;
        }

        // 片段自己的名单（PLAN-v30 §1，mac clipboardSnippetExcluded；原来借剪贴板「不记录」那张）
        if (ClipboardSourceRules.IsExcluded(ClipboardFormats.ProcessImage(pid), SettingsService.Current.ClipboardSnippetExcluded ?? new List<string>()))
        {
            Log.Info("snippet-typing.skip reason=excluded");
            return;
        }

        if (await Task.Run(FocusIsPassword))
        {
            Log.Info("snippet-typing.skip reason=password");
            return;
        }

        if (Expander.InputsOf(entry).Count == 0 && ClipboardFormats.SnapshotLoses())
        {
            // 展开要借剪贴板粘贴再还原；剪贴板里是 CAD 图元这类还原不回去的东西时不展开，关键词原样留着（issue #68 D2）
            Log.Info("snippet-typing.skip reason=unrestorable");
            NoticeHost.Show(T("片段没展开"), T("展开要借用剪贴板，里面的 CAD 图元这类内容借完放不回去"), NoticeTone.Normal);
            return;
        }

        if (checksScreen && !await WaitTypedAsync(keyword))
        {
            Log.Info("snippet-typing.skip reason=not-on-screen");
            return;
        }

        if (!StillThere(window, presses))
        {
            return;
        }

        _expanding = true;
        int? borrowed = null;
        try
        {
            var asks = Expander.InputsOf(entry).Count > 0;
            var cursorBack = 0;
            if (!asks)
            {
                // 刚复制完就打关键词：那一次复制先记进历史，再借剪贴板
                ClipboardService.Instance.RecordPending();
                if (Expander.Of(entry, store, new Dictionary<string, string>()) is not { } expanded)
                {
                    return;
                }

                cursorBack = expanded.CursorBackChars;
                borrowed = Borrow(expanded.Text);
                if (borrowed is null)
                {
                    return;
                }
            }

            // 修饰键还按着（Shift 打的分号）就等它松开，免得退格变成 Shift+Backspace
            Keyboard.WaitAndReleaseModifiers(300);
            // 上面几步都卡着界面线程，这期间敲的键还排在队里：让它们先进来（WM_INPUT 排在投递的消息后面，Task.Yield 等不到它），再核一次，核完马上删
            await Task.Delay(1);
            if (!StillThere(window, presses))
            {
                return;
            }

            Keyboard.SendBackspaces(keyword.Length);
            if (asks)
            {
                // 带 {input}：在剪贴板面板里填空再粘（面板记下的目标就是这扇窗口）
                OverlayHost.Show(OverlayKind.Clipboard);
                OverlayHost.VisibleClipboard?.AskInputsFor(entry.Id);
                Log.Info("snippet-typing.expand inputs=True");
                return;
            }

            if (!Keyboard.SendCtrlV())
            {
                Log.Warn("snippet-typing.paste-refused");
                NoticeHost.Show(T("片段没展开"), T("系统没有接受 Ctrl+V"), NoticeTone.Error);
                return;
            }

            // 等目标程序把剪贴板里的读走再放回
            if (borrowed is { } round)
            {
                borrowed = null;
                _ = ClipboardService.ReturnAgainAsync(round, ClipboardBorrow<ClipboardSnapshot>.RestoreDelayMs);
            }

            if (cursorBack > 0)
            {
                await Task.Delay(80);
                Paster.SendLeft(cursorBack);
            }

            store.Bump(entry.Id);
            Log.Info($"snippet-typing.expand ok=True to={Log.Exe(ClipboardFormats.ProcessImage(pid))} cursor={cursorBack > 0}");
        }
        catch (Exception ex)
        {
            Log.Warn($"snippet-typing.failed {ex.GetType().Name}");
        }
        finally
        {
            // 借了、没粘出去：当场放回（mac Paster.restore）
            if (borrowed is not null)
            {
                ClipboardFormats.ReturnBorrowed();
            }

            _expanding = false;
            Buffer.Reset();
        }
    }

    /// <summary>认出关键词之后没再按过键、前台还是那扇窗口：这时照键数退格才删得对。</summary>
    private static bool StillThere(HWND window, int presses)
    {
        var reason = _presses != presses ? "typed-on" : PInvoke.GetForegroundWindow() != window ? "switched" : null;
        if (reason is not null)
        {
            Log.Info($"snippet-typing.skip reason={reason}");
        }

        return reason is null;
    }

    /// <summary>
    /// 借剪贴板：存下用户原来的 → 写上这段 → 记上账，返回这一轮的号。存不全、写不进去都不借（提示过了），关键词还没删、原样留着。
    /// </summary>
    private static int? Borrow(string text)
    {
        if (ClipboardFormats.CaptureSnapshot() is not { } original)
        {
            Log.Info("snippet-typing.skip reason=not-saved");
            NoticeHost.Show(T("片段没展开"), T("展开要借用剪贴板，里面原来的内容这次没存下来"), NoticeTone.Normal);
            return null;
        }

        var wrote = ClipboardWriter.WriteText(text, borrowed: true);
        int? round = null;
        // 没写成、可是已经清空了的（剪贴板的主人成了我们）也算借了，下面当场放回；连打开都没打开的没动过，不用放
        if (wrote || PInvoke.GetClipboardOwner() == HiddenWindow.Hwnd)
        {
            ClipboardService.Instance?.MarkOwnWrite();
            round = ClipboardFormats.Lend(original, PInvoke.GetClipboardSequenceNumber());
        }

        if (wrote)
        {
            return round;
        }

        ClipboardFormats.ReturnBorrowed();
        Log.Warn("snippet-typing.write-failed");
        NoticeHost.Show(T("片段没展开"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
        return null;
    }

    /// <summary>等光标前面变成这个关键词（键先到这里、后到那个程序，输入法还要上屏）；读不到那几个字、那个程序没应声马上是 false。</summary>
    private static async Task<bool> WaitTypedAsync(string keyword)
    {
        for (var check = 0; check < TypedChecks; check++)
        {
            var asked = Task.Run(() => TextBeforeCaret(keyword.Length));
            if (await Task.WhenAny(asked, Task.Delay(TypedAskMs)) != asked || await asked is not { } typed)
            {
                return false;
            }

            if (typed == keyword)
            {
                return true;
            }

            await Task.Delay(TypedCheckMs);
        }

        return false;
    }

    /// <summary>
    /// 焦点元素光标前面 length 个字（UIA 的文字模式）；选中了一段、读不到是 null，前面还没有这么多字是空的（最后那个键可能还没到）。在线程池里调。
    /// </summary>
    private static unsafe string? TextBeforeCaret(int length)
    {
        var initialized = PInvoke.CoInitializeEx(null, COINIT.COINIT_MULTITHREADED).Succeeded;
        IUIAutomation* automation = null;
        IUIAutomationElement* focused = null;
        IUnknown* unknown = null;
        IUIAutomationTextPattern* pattern = null;
        IUIAutomationTextRangeArray* ranges = null;
        IUIAutomationTextRange* range = null;
        try
        {
            if (CUIAutomation.CreateInstance<IUIAutomation>(out automation).Failed || automation is null)
            {
                return null;
            }

            focused = automation->GetFocusedElement();
            unknown = focused is null ? null : focused->GetCurrentPattern(UIA_PATTERN_ID.UIA_TextPatternId);
            if (unknown is null || unknown->QueryInterface(out pattern).Failed || pattern is null)
            {
                return null;
            }

            ranges = pattern->GetSelection();
            range = ranges is null || ranges->Length <= 0 ? null : ranges->GetElement(0);
            // 有一段选中的字：不知道打的字在哪一头
            if (range is null || Text(range, 1).Length > 0)
            {
                return null;
            }

            var moved = range->MoveEndpointByUnit(
                TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start, TextUnit.TextUnit_Character, -length);
            return moved == -length ? Text(range, length) : string.Empty;
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            Release(range);
            Release(ranges);
            Release(pattern);
            Release(unknown);
            Release(focused);
            Release(automation);
            if (initialized)
            {
                PInvoke.CoUninitialize();
            }
        }
    }

    /// <summary>自检用（--platform-probe 第 12 步）：同一条路读光标前面 length 个字；调的那边先看前台是不是自己起的那扇窗口。</summary>
    internal static string? BeforeCaretForProbe(int length) => TextBeforeCaret(length);

    /// <summary>自检用：焦点元素是什么、有没有文字模式、几段选区、选中的那段多长（不读别的字）。</summary>
    internal static unsafe string DescribeForProbe()
    {
        PInvoke.CoInitializeEx(null, COINIT.COINIT_MULTITHREADED);
        if (CUIAutomation.CreateInstance<IUIAutomation>(out var automation).Failed || automation is null || automation->GetFocusedElement() is var focused && focused is null)
        {
            return "没有焦点元素";
        }

        var type = (int)focused->CurrentControlType;
        var unknown = focused->GetCurrentPattern(UIA_PATTERN_ID.UIA_TextPatternId);
        if (unknown is null || unknown->QueryInterface(out IUIAutomationTextPattern* pattern).Failed || pattern is null)
        {
            return $"控件种类 {type}，没有文字模式";
        }

        var ranges = pattern->GetSelection();
        var count = ranges is null ? -1 : ranges->Length;
        return $"控件种类 {type}，选区 {count} 段" + (count > 0 ? $"，第一段 {Text(ranges->GetElement(0), 40).Length} 个字" : string.Empty);
    }

    /// <summary>自检用：把焦点元素的光标放到全文末尾（UIA 的 Select，不发按键）；selected 大于 0 时从末尾往回选中这么多字。</summary>
    internal static unsafe bool CaretToEndForProbe(int selected)
    {
        PInvoke.CoInitializeEx(null, COINIT.COINIT_MULTITHREADED);
        if (CUIAutomation.CreateInstance<IUIAutomation>(out var automation).Failed || automation is null)
        {
            return false;
        }

        var focused = automation->GetFocusedElement();
        var unknown = focused is null ? null : focused->GetCurrentPattern(UIA_PATTERN_ID.UIA_TextPatternId);
        if (unknown is null || unknown->QueryInterface(out IUIAutomationTextPattern* pattern).Failed || pattern is null)
        {
            return false;
        }

        var all = pattern->DocumentRange;
        all->MoveEndpointByRange(TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start, all, TextPatternRangeEndpoint.TextPatternRangeEndpoint_End);
        if (selected > 0)
        {
            all->MoveEndpointByUnit(TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start, TextUnit.TextUnit_Character, -selected);
        }

        all->Select();
        Release(all);
        Release(pattern);
        Release(unknown);
        Release(focused);
        Release(automation);
        return true;
    }

    private static unsafe string Text(IUIAutomationTextRange* range, int length)
    {
        var text = range->GetText(length);
        try
        {
            return text.ToString() ?? string.Empty;
        }
        finally
        {
            PInvoke.SysFreeString(text);
        }
    }

    private static unsafe void Release(void* com)
    {
        if (com is not null)
        {
            ((IUnknown*)com)->Release();
        }
    }

    /// <summary>按前台线程的键盘布局把虚拟键换成字（ToUnicodeEx 第 4 位：不改死键状态）；死键的第一下、换不出来的是空串。</summary>
    private static unsafe string Characters(uint key, uint thread)
    {
        var state = stackalloc byte[256];
        foreach (var vk in new[] { 0x10, 0x11, 0x12, 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5 })
        {
            state[vk] = Down(vk) ? (byte)0x80 : (byte)0;
        }

        state[0x14] = (byte)(GetKeyState(0x14) & 1); // Caps Lock 的开关
        var layout = GetKeyboardLayout(thread);
        var scan = MapVirtualKeyExW(key, 0, layout);
        var buffer = stackalloc char[8];
        var count = ToUnicodeEx(key, scan, state, buffer, 8, 4, layout);
        return count > 0 ? new string(buffer, 0, count) : string.Empty;
    }

    private static bool Down(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

    /// <summary>前台的输入法开着、在中文（本地语言）模式：字母先攒着组字。问不到时当不是。</summary>
    private static unsafe bool ChineseImeMode(HWND window)
    {
        var ime = ImmGetDefaultIMEWnd((IntPtr)window.Value);
        if (ime == IntPtr.Zero)
        {
            return false;
        }

        nuint open = 0;
        nuint mode = 0;
        const uint ImeControl = 0x0283;
        if (SendMessageTimeoutW(ime, ImeControl, 0x5 /* IMC_GETOPENSTATUS */, 0, 0x2 /* SMTO_ABORTIFHUNG */, 50, &open) == 0 || open == 0)
        {
            return false;
        }

        return SendMessageTimeoutW(ime, ImeControl, 0x1 /* IMC_GETCONVERSIONMODE */, 0, 0x2, 50, &mode) != 0 && (mode & 1) != 0;
    }

    /// <summary>焦点是不是密码框（UIA IsPassword，自家和别的程序的都认）；问不到当不是。在线程池里调。录屏的按键胶囊也问它（RecordingHost）。</summary>
    internal static unsafe bool FocusIsPassword()
    {
        var initialized = PInvoke.CoInitializeEx(null, COINIT.COINIT_MULTITHREADED).Succeeded;
        try
        {
            if (CUIAutomation.CreateInstance<IUIAutomation>(out var automation).Failed || automation is null)
            {
                return false;
            }

            try
            {
                var focused = automation->GetFocusedElement();
                if (focused is null)
                {
                    return false;
                }

                try
                {
                    return focused->CurrentIsPassword;
                }
                finally
                {
                    focused->Release();
                }
            }
            finally
            {
                automation->Release();
            }
        }
        catch (Exception)
        {
            return false;
        }
        finally
        {
            if (initialized)
            {
                PInvoke.CoUninitialize();
            }
        }
    }

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);

    [LibraryImport("user32.dll")]
    private static partial short GetKeyState(int key);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetKeyboardLayout(uint thread);

    [LibraryImport("user32.dll")]
    private static partial uint MapVirtualKeyExW(uint code, uint mapType, IntPtr layout);

    [LibraryImport("user32.dll")]
    private static unsafe partial int ToUnicodeEx(uint key, uint scan, byte* state, char* buffer, int size, uint flags, IntPtr layout);

    [LibraryImport("imm32.dll")]
    private static partial IntPtr ImmGetDefaultIMEWnd(IntPtr window);

    [LibraryImport("user32.dll")]
    private static unsafe partial IntPtr SendMessageTimeoutW(IntPtr window, uint message, nuint wParam, nint lParam, uint flags, uint timeout, nuint* result);
}
