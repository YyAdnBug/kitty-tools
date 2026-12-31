// 写剪贴板和发 Ctrl+V / Ctrl+C。PLAN §5.5：
// 收起面板 → 还前台 → 等它真的到前台 → 写剪贴板 → 等修饰键松开 → 发 Ctrl+V。
// 目标窗口是管理员时只写剪贴板、不粘贴，轻提示让用户手动粘。
// 修饰键还按着就补发抬起（Ctrl+Alt+C / Ctrl+Shift+V 那种事故），详见 Core 的 ModifierRelease。
using System.Diagnostics;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Memory;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace KittyTools;

internal static unsafe class Paster
{
    public static bool PasteText(HWND target, string text)
        => Paste(target, () => ClipboardWriter.WriteText(text), ClipboardService.Instance, keepsPinned: true);

    /// <summary>
    /// 收起面板 → 还前台 → 写剪贴板（由 write 负责）→ 等修饰键 → 发 Ctrl+V。
    /// keepsPinned：不是从剪贴板面板里粘的（替换原文、脚本、启动器），固定着的剪贴板面板留在原处（mac 只收自己那块）。
    /// </summary>
    public static bool Paste(HWND target, Func<bool> write, ClipboardService? clipboard, bool keepsPinned = false)
    {
        var started = Stopwatch.GetTimestamp();
        if (keepsPinned)
        {
            OverlayHost.HideUnlessPinned();
        }
        else
        {
            OverlayHost.Hide(restoreForeground: false);
        }

        var targetPid = Foreground.PidOf(target);
        var targetElevated = Foreground.IsProcessElevated(targetPid);
        var selfElevated = Foreground.IsProcessElevated((uint)Environment.ProcessId);
        var adminBlocked = targetElevated && !selfElevated;

        if (target == default)
        {
            // REVIEW R56：没有目标（从托盘 / 设置窗打开面板，前台是自己）就只复制，不粘贴。
            if (!write())
            {
                NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
                return false;
            }

            clipboard?.MarkOwnWrite();
            Log.Info("paste.no-target");
            NoticeHost.Show(T("已复制"), T("没有可以粘贴的窗口"), NoticeTone.Success);
            return false;
        }

        var reached = Foreground.Restore(target);
        if (!reached)
        {
            // 没回到目标窗口就别发 Ctrl+V：那会粘进当时在前台的别的窗口（第二版 §2 第 3 条）。
            Log.Warn("paste.foreground-failed");
        }

        if (!write())
        {
            NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
            return false;
        }

        clipboard?.MarkOwnWrite();

        if (adminBlocked)
        {
            Log.Info("paste.admin-blocked");
            NoticeHost.Show(T("已复制"), T("目标窗口以管理员身份运行，请手动粘贴"), NoticeTone.Warning);
            return false;
        }

        if (!reached)
        {
            NoticeHost.Show(T("已复制"), T("没能切回原窗口，请手动粘贴"), NoticeTone.Warning);
            return false;
        }

        var sent = Keyboard.SendCtrlV();
        if (!sent)
        {
            NoticeHost.Show(T("没能粘贴"), T("系统没有接受 Ctrl+V"), NoticeTone.Error);
        }

        Log.Info($"paste.sent ok={sent} to={Log.Exe(ClipboardFormats.ProcessImage(targetPid))} {(Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency:F0}ms");
        return sent;
    }

    public static bool WriteText(string text) => ClipboardWriter.WriteText(text);

    /// <summary>片段里的 {cursor}：粘贴之后往左挪这么多下（第三版 §4）。</summary>
    public static void SendLeft(int count) => Keyboard.SendLeft(count);
}

internal static unsafe partial class Keyboard
{
    /// <summary>我们发的键带的 dwExtraInfo（'KTKB'）：Win+V 的钩子认出是自己发的、放过（App 快捷键真要发 Win+V 时不被截成剪贴板）。</summary>
    public const nuint OwnMarker = 0x4B544B42;

    /// <summary>Ctrl / Alt / Shift / Win 都按着时的虚拟键码（等它们松开用）。</summary>
    private static readonly int[] ModifierVirtualKeys =
    {
        0x11, 0x12, 0x10, 0x5B, 0x5C,
    };

    /// <summary>等修饰键松开，最多 maxMs；还按着就按开头读到的状态补发它们的抬起。</summary>
    public static double WaitAndReleaseModifiers(int maxMs)
    {
        var started = Stopwatch.GetTimestamp();
        // 状态在函数开头读一次，作为参数传进纯函数 ModifierRelease.Plan。
        var control = IsDown(0x11);
        var alt = IsDown(0x12);
        var shift = IsDown(0x10);
        var leftWindows = IsDown(0x5B);
        var rightWindows = IsDown(0x5C);
        if (!control && !alt && !shift && !leftWindows && !rightWindows)
        {
            return 0;
        }

        var deadline = started + (long)(Stopwatch.Frequency * maxMs / 1000.0);
        while (Stopwatch.GetTimestamp() < deadline)
        {
            if (ModifierVirtualKeys.All(key => !IsDown(key)))
            {
                return (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
            }

            Thread.Sleep(5);
        }

        var plan = ModifierRelease.Plan(control, alt, shift, leftWindows, rightWindows);
        ReleaseModifiers(plan);
        return (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
    }

    /// <summary>按计划补发抬起：Alt 之前先敲一下没分配的 vkE8，免得目标窗口激活菜单栏。</summary>
    public static void ReleaseModifiers(IReadOnlyList<ModifierKey> plan)
    {
        Span<INPUT> inputs = stackalloc INPUT[1];
        foreach (var key in plan)
        {
            if (ModifierRelease.NeedsAltGuard(key))
            {
                TapUnassigned();
            }

            inputs[0] = KeyInput((VIRTUAL_KEY)ModifierRelease.VirtualKey(key), KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP);
            SendInputs(inputs);
        }

        if (plan.Count > 0)
        {
            Log.Info($"keys.modifiers-released {string.Join(',', plan)}");
        }
    }

    /// <summary>敲一下没分配的 vkE8（按下 + 抬起）。</summary>
    public static void TapUnassigned()
    {
        Span<INPUT> inputs = stackalloc INPUT[2];
        inputs[0] = KeyInput((VIRTUAL_KEY)ModifierRelease.TapVirtualKey, 0);
        inputs[1] = KeyInput((VIRTUAL_KEY)ModifierRelease.TapVirtualKey, KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP);
        SendInputs(inputs);
    }

    /// <summary>还前台失败时的兜底：先敲一下 vkE8 再 SetForegroundWindow（同 PLAN §5.4）。</summary>
    public static void TapAlt() => TapUnassigned();

    public static bool SendCtrlV() => SendCtrlCombo((VIRTUAL_KEY)0x56);

    /// <summary>
    /// 片段里的 {cursor}：粘贴之后往左挪这么多下（第三版 §4）。50 下一批发、批与批之间歇 8 ms（REVIEW R51：以前一下一次
    /// SendInput + Sleep(8)，最多 500 下，在 UI 线程上冻 4 秒）；真有程序一批吃不住，再把批改小。
    /// </summary>
    public static void SendLeft(int count)
    {
        const int Batch = 50;
        Span<INPUT> inputs = stackalloc INPUT[Batch * 2];
        var remaining = Math.Min(count, Core.SnippetRules.MaxCursorBackChars);
        while (remaining > 0)
        {
            var presses = Math.Min(Batch, remaining);
            for (var index = 0; index < presses; index++)
            {
                inputs[index * 2] = KeyInput((VIRTUAL_KEY)0x25, 0); // VK_LEFT
                inputs[index * 2 + 1] = KeyInput((VIRTUAL_KEY)0x25, KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP);
            }

            SendInputs(inputs[..(presses * 2)]);
            remaining -= presses;
            if (remaining > 0)
            {
                Thread.Sleep(8);
            }
        }
    }

    /// <summary>打关键词展开片段（PLAN-v26 C5）：删掉刚打的关键词，一次发完（关键词最多 32 个字）。</summary>
    public static void SendBackspaces(int count)
    {
        count = Math.Clamp(count, 0, Core.SnippetKeyword.MaxLength);
        Span<INPUT> inputs = stackalloc INPUT[Core.SnippetKeyword.MaxLength * 2];
        for (var index = 0; index < count; index++)
        {
            inputs[index * 2] = KeyInput((VIRTUAL_KEY)0x08, 0); // VK_BACK
            inputs[index * 2 + 1] = KeyInput((VIRTUAL_KEY)0x08, KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP);
        }

        SendInputs(inputs[..(count * 2)]);
    }

    /// <summary>按扫描码按一下键（按下 + 抬起）：主界面里直接打的那个字在启动器的搜索框里再按一遍，经过输入法（HomePanel.TypeIntoLauncher）。</summary>
    public static bool SendScanCode(uint scanCode)
    {
        Span<INPUT> inputs = stackalloc INPUT[2];
        inputs[0] = KeyInput(0, KEYBD_EVENT_FLAGS.KEYEVENTF_SCANCODE);
        inputs[0].Anonymous.ki.wScan = (ushort)scanCode;
        inputs[1] = inputs[0];
        inputs[1].Anonymous.ki.dwFlags |= KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP;
        return SendInputs(inputs) == 2;
    }

    public static bool SendCtrlC() => SendCtrlCombo((VIRTUAL_KEY)0x43);

    /// <summary>组合里的修饰键按下的先后（抬起倒过来）。</summary>
    private static readonly (HotKeyModifiers Flag, ushort Key)[] ChordModifiers =
    {
        (HotKeyModifiers.Control, 0x11), (HotKeyModifiers.Alt, 0x12), (HotKeyModifiers.Shift, 0x10), (HotKeyModifiers.Win, 0x5B),
    };

    /// <summary>
    /// App 快捷键自带的表里的一行（PLAN-v32 之后，0.6.0 真机反馈）：先等修饰键松开（同 Ctrl+V：按着 Ctrl 点的那一行，Ctrl 还按着），
    /// 再把组合一段段按一遍（修饰键按下、主键按下抬起、修饰键倒着抬起）。
    /// </summary>
    public static bool SendChords(IReadOnlyList<(HotKeyModifiers Modifiers, uint Key)> chords)
    {
        WaitAndReleaseModifiers(300);
        Span<INPUT> inputs = stackalloc INPUT[10];
        Span<ushort> held = stackalloc ushort[4];
        var ok = true;
        foreach (var (modifiers, key) in chords)
        {
            var count = 0;
            var heldCount = 0;
            foreach (var (flag, virtualKey) in ChordModifiers)
            {
                if ((modifiers & flag) != 0)
                {
                    held[heldCount++] = virtualKey;
                    inputs[count++] = KeyInput((VIRTUAL_KEY)virtualKey, 0);
                }
            }

            inputs[count++] = KeyInput((VIRTUAL_KEY)key, 0);
            inputs[count++] = KeyInput((VIRTUAL_KEY)key, KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP);
            for (var index = heldCount - 1; index >= 0; index--)
            {
                inputs[count++] = KeyInput((VIRTUAL_KEY)held[index], KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP);
            }

            ok &= SendInputs(inputs[..count]) == count;
        }

        return ok;
    }

    /// <summary>左右两边的修饰键（右 Ctrl、右 Alt、Win 是扩展键）：SendChordThrough 按此刻按着的那几颗抬起、再按回去。</summary>
    private static readonly (ushort Key, bool Extended)[] PhysicalModifiers =
    {
        (0xA2, false), (0xA3, true), (0xA4, false), (0xA5, true), (0xA0, false), (0xA1, false), (0x5B, true), (0x5C, true),
    };

    /// <summary>
    /// 鼠标键发一个组合（PLAN-v56）：「Alt+侧键 4」按下时 Alt 还按着，等不到松手——按着的修饰键先补抬起、组合发完再按回去，
    /// 一次 SendInput 发完（中间插不进用户的键），前后各敲一下没分配的 vkE8。不按回去的话，键盘自己的连发会把 Alt / Win 重新按下，
    /// 松手时激活菜单栏、弹出开始菜单；按着不放再点一下侧键也认不出那颗修饰键了。
    /// ponytail: 读状态和发出去之间隔着几微秒，正好在那一刻松手的话那颗修饰键会一直算按着，再按一下它就好；真有人碰上再在键盘钩子里跟。
    /// </summary>
    public static bool SendChordThrough((HotKeyModifiers Modifiers, uint Key) chord)
    {
        Span<INPUT> inputs = stackalloc INPUT[PhysicalModifiers.Length * 2 + 4 + 10];
        Span<int> held = stackalloc int[PhysicalModifiers.Length];
        var heldCount = 0;
        for (var index = 0; index < PhysicalModifiers.Length; index++)
        {
            if (IsDown(PhysicalModifiers[index].Key))
            {
                held[heldCount++] = index;
            }
        }

        var count = 0;
        if (heldCount > 0)
        {
            inputs[count++] = KeyInput((VIRTUAL_KEY)ModifierRelease.TapVirtualKey, 0);
            inputs[count++] = KeyInput((VIRTUAL_KEY)ModifierRelease.TapVirtualKey, KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP);
        }

        foreach (var index in held[..heldCount])
        {
            inputs[count++] = ModifierInput(PhysicalModifiers[index], up: true);
        }

        foreach (var (flag, virtualKey) in ChordModifiers)
        {
            if ((chord.Modifiers & flag) != 0)
            {
                inputs[count++] = KeyInput((VIRTUAL_KEY)virtualKey, 0);
            }
        }

        inputs[count++] = KeyInput((VIRTUAL_KEY)chord.Key, 0);
        inputs[count++] = KeyInput((VIRTUAL_KEY)chord.Key, KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP);
        for (var index = ChordModifiers.Length - 1; index >= 0; index--)
        {
            if ((chord.Modifiers & ChordModifiers[index].Flag) != 0)
            {
                inputs[count++] = KeyInput((VIRTUAL_KEY)ChordModifiers[index].Key, KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP);
            }
        }

        foreach (var index in held[..heldCount])
        {
            inputs[count++] = ModifierInput(PhysicalModifiers[index], up: false);
        }

        if (heldCount > 0)
        {
            inputs[count++] = KeyInput((VIRTUAL_KEY)ModifierRelease.TapVirtualKey, 0);
            inputs[count++] = KeyInput((VIRTUAL_KEY)ModifierRelease.TapVirtualKey, KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP);
        }

        return SendInputs(inputs[..count]) == count;
    }

    private static INPUT ModifierInput((ushort Key, bool Extended) modifier, bool up)
        => KeyInput((VIRTUAL_KEY)modifier.Key,
            (modifier.Extended ? KEYBD_EVENT_FLAGS.KEYEVENTF_EXTENDEDKEY : 0) | (up ? KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP : 0));

    /// <summary>要带扩展键标记的键：方向键、Home / End / PageUp / PageDown、PrtScn、Insert / Delete、Win，和音量、播放这些媒体键（0xA6–0xB7）。</summary>
    private static bool IsExtended(uint key) => key is >= 0x21 and <= 0x28 or >= 0x2C and <= 0x2E or 0x5B or 0x5C or >= 0xA6 and <= 0xB7;

    private static bool SendCtrlCombo(VIRTUAL_KEY key)
    {
        // 先等修饰键松开（最多 300 ms）；还按着就补发抬起，免得变成 Ctrl+Alt+V / Ctrl+Shift+V。
        WaitAndReleaseModifiers(300);
        Span<INPUT> inputs = stackalloc INPUT[4];
        inputs[0] = KeyInput((VIRTUAL_KEY)0x11, 0);
        inputs[1] = KeyInput(key, 0);
        inputs[2] = KeyInput(key, KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP);
        inputs[3] = KeyInput((VIRTUAL_KEY)0x11, KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP);
        return SendInputs(inputs) == 4;
    }

    public static bool IsDown(int vk) => (PInvoke.GetAsyncKeyState(vk) & 0x8000) != 0;

    /// <summary>
    /// 这个虚拟键在前台程序的键盘布局里是哪颗键（扫描码）；没有对应的键（vkE8）是 0。普通程序认虚拟键；远程桌面、虚拟机把扫描码原样送过去，
    /// 以前填 0，那边只收到后一半，粘贴变成打出一个 v（PLAN-v68，mac Paster 的「左 ⌘」设备位、按布局找 v 是同一件事）。
    /// </summary>
    private static ushort ScanOf(VIRTUAL_KEY key)
        => (ushort)(MapVirtualKeyExW((uint)key, 0, GetKeyboardLayout(PInvoke.GetWindowThreadProcessId(PInvoke.GetForegroundWindow(), null))) & 0xFF);

    [LibraryImport("user32.dll")]
    private static partial uint MapVirtualKeyExW(uint code, uint mapType, IntPtr layout);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetKeyboardLayout(uint thread);

    private static INPUT KeyInput(VIRTUAL_KEY key, KEYBD_EVENT_FLAGS flags) => new()
    {
        type = INPUT_TYPE.INPUT_KEYBOARD,
        Anonymous = new INPUT._Anonymous_e__Union
        {
            ki = new KEYBDINPUT
            {
                wVk = key,
                wScan = key == 0 ? (ushort)0 : ScanOf(key),
                // 有了扫描码，方向键这些得带扩展标记：不带的话远程那边是数字小键盘的 4、2
                dwFlags = flags | (IsExtended((uint)key) ? KEYBD_EVENT_FLAGS.KEYEVENTF_EXTENDEDKEY : 0),
                dwExtraInfo = OwnMarker,
            },
        },
    };

    private static uint SendInputs(ReadOnlySpan<INPUT> inputs)
    {
        fixed (INPUT* p = inputs)
        {
            return PInvoke.SendInput((uint)inputs.Length, p, (int)sizeof(INPUT));
        }
    }
}
