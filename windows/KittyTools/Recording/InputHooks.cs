// 录屏的点按圈 / 按键胶囊（第四版第 3 批）：WH_MOUSE_LL + WH_KEYBOARD_LL 低级钩子，看按下和松开、按着时指针挪到哪（PLAN-v52 复查）；
// 注入的（我们的粘贴 / 片段 / 取词）跳过。钩子跑在单独线程 + 消息循环上，回调只把坐标 / 按键丢给 UI 线程（挪动直接写进
// RecordingEffects），画在 InputOverlay（屏上）和 WgcRecorder（录单个窗口时）。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static unsafe class InputHooks
{
    public const int WhMouseLowLevel = 14;
    public const int WhKeyboardLowLevel = 13;

    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;
    private const int WmMouseMove = 0x0200;
    private const int WmLButtonDown = 0x0201;
    private const int WmLButtonUp = 0x0202;
    private const int WmRButtonDown = 0x0204;
    private const int WmRButtonUp = 0x0205;
    private const int WmMButtonDown = 0x0207;
    private const int WmMButtonUp = 0x0208;
    private const int WmXButtonDown = 0x020B;
    private const int WmXButtonUp = 0x020C;
    private const uint LlkhfInjected = 0x10;
    private const uint LlmhfInjected = 0x01;

    private static IntPtr _mouseHook;
    private static IntPtr _keyboardHook;
    private static uint _threadId;
    private static Thread? _thread;
    private static bool _running;
    private static Action<int, int, int, bool>? _click;
    private static Action<string, bool>? _key;

    /// <summary>按着的键（只在钩子线程上碰）：低级钩子不说这一下是不是按住不放的重复，自己记。</summary>
    private static readonly bool[] Held = new bool[256];

    public static bool Active => _running;

    /// <summary>「显示按键时」选了「只显示快捷键」（PLAN-v9 R4；开始前在 UI 线程上设好，钩子线程只读）。</summary>
    public static bool ShortcutsOnly { get; set; }

    /// <summary>
    /// click 交出去的是屏幕坐标（物理像素）、哪颗键（0 左、1 右、2 中、3 和 4 侧键）、按下还是松开；key 是胶囊上写什么、是不是按住不放的重复。
    /// </summary>
    public static void Start(Action<int, int, int, bool> click, Action<string, bool> key)
    {
        if (_running)
        {
            return;
        }

        UIQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        _click = click;
        _key = key;
        _running = true;
        _thread = new Thread(Run) { IsBackground = true, Name = "kitty-input-hooks" };
        _thread.Start();
        Log.Info("record.input-hooks-start");
    }

    public static void Stop()
    {
        if (!_running)
        {
            return;
        }

        _running = false;
        if (_threadId != 0)
        {
            PostThreadMessageW(_threadId, 0x0012 /*WM_QUIT*/, IntPtr.Zero, IntPtr.Zero);
        }

        _thread?.Join(TimeSpan.FromSeconds(2));
        _thread = null;
        Log.Info("record.input-hooks-stop");
    }

    private static void Run()
    {
        _threadId = GetCurrentThreadId();
        Array.Clear(Held);
        _mouseHook = SetWindowsHookExW(WhMouseLowLevel, &MouseProc, IntPtr.Zero, 0);
        _keyboardHook = SetWindowsHookExW(WhKeyboardLowLevel, &KeyboardProc, IntPtr.Zero, 0);
        if (_mouseHook == IntPtr.Zero || _keyboardHook == IntPtr.Zero)
        {
            Log.Warn($"record.hooks-failed mouse={_mouseHook} key={_keyboardHook}");
            _running = false;
            return;
        }

        while (_running && GetMessageW(out var message, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref message);
            DispatchMessageW(ref message);
        }

        if (_mouseHook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_mouseHook);
            _mouseHook = IntPtr.Zero;
        }

        if (_keyboardHook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_keyboardHook);
            _keyboardHook = IntPtr.Zero;
        }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvStdcall) })]
    private static IntPtr MouseProc(int code, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (code >= 0 && _running)
            {
                var info = (MsllHookStruct*)lParam;
                var message = (int)wParam;
                // 屏幕坐标原样交出去，画到哪由画的那边算；被录区域外面的照记，画的时候裁掉（同 mac：按住拖进来就有圈）。
                // 以前这里减一次选区的原点、画的时候又减一次：选区不从屏幕左上角开始时圈画歪了（PLAN-v52）
                if ((info->Flags & LlmhfInjected) != 0)
                {
                    // 别的程序替用户点的不算
                }
                else if (message == WmMouseMove)
                {
                    if (RecordingEffects.Holding)
                    {
                        RecordingEffects.Move(info->Point.X, info->Point.Y);
                    }
                }
                else if (ButtonOf(message, info->MouseData) is { } button && _click is { } callback)
                {
                    DispatcherQueueFor(
                        callback, info->Point.X, info->Point.Y, button,
                        down: message is WmLButtonDown or WmRButtonDown or WmMButtonDown or WmXButtonDown);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"record.mouse-hook {ex.GetType().Name}");
        }

        return CallNextHookEx(_mouseHook, code, wParam, lParam);
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvStdcall) })]
    private static IntPtr KeyboardProc(int code, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (code >= 0 && _running)
            {
                var info = (KbdllHookStruct*)lParam;
                var message = (int)wParam;
                if ((info->Flags & LlkhfInjected) == 0 && message is WmKeyDown or WmSysKeyDown or WmKeyUp or WmSysKeyUp)
                {
                    var down = message is WmKeyDown or WmSysKeyDown;
                    ref var held = ref Held[info->VirtualKey & 0xFF];
                    var repeat = down && held;
                    held = down;
                    if (down && _key is { } callback && RecordingOverlay.KeycapText(info->VirtualKey, Modifiers(), ShortcutsOnly) is { } text)
                    {
                        DispatcherQueueForKey(callback, text, repeat);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"record.key-hook {ex.GetType().Name}");
        }

        return CallNextHookEx(_keyboardHook, code, wParam, lParam);
    }

    /// <summary>哪颗鼠标键：0 左、1 右、2 中、3 和 4 侧键（哪一颗写在 mouseData 的高 16 位）；不是按键的消息交回 null。</summary>
    private static int? ButtonOf(int message, uint mouseData) => message switch
    {
        WmLButtonDown or WmLButtonUp => 0,
        WmRButtonDown or WmRButtonUp => 1,
        WmMButtonDown or WmMButtonUp => 2,
        WmXButtonDown or WmXButtonUp => 2 + (int)(mouseData >> 16),
        _ => null,
    };

    /// <summary>此刻按着哪几个修饰键（不带左右的那个虚拟键两边都算）。写什么、显不显示的规则在 Core（RecordingOverlay.KeycapText）。</summary>
    private static HotKeyModifiers Modifiers()
        => (IsDown(0x11) ? HotKeyModifiers.Control : HotKeyModifiers.None) |
           (IsDown(0x12) ? HotKeyModifiers.Alt : HotKeyModifiers.None) |
           (IsDown(0x10) ? HotKeyModifiers.Shift : HotKeyModifiers.None) |
           (IsDown(0x5B) || IsDown(0x5C) ? HotKeyModifiers.Win : HotKeyModifiers.None);

    private static bool IsDown(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

    private static void DispatcherQueueFor(Action<int, int, int, bool> callback, int x, int y, int button, bool down)
    {
        UIQueue?.TryEnqueue(() => callback(x, y, button, down));
    }

    private static void DispatcherQueueForKey(Action<string, bool> callback, string text, bool repeat)
    {
        UIQueue?.TryEnqueue(() => callback(text, repeat));
    }

    internal static Microsoft.UI.Dispatching.DispatcherQueue? UIQueue { get; set; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MsllHookStruct
    {
        public Point Point;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KbdllHookStruct
    {
        public uint VirtualKey;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public IntPtr Hwnd;
        public uint Message;
        public IntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public Point Point;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookExW(int hook, delegate* unmanaged[Stdcall]<int, IntPtr, IntPtr, IntPtr> callback, IntPtr module, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")]
    private static extern int GetMessageW(out Msg message, IntPtr hwnd, uint min, uint max);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref Msg message);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessageW(ref Msg message);

    [DllImport("user32.dll")]
    private static extern bool PostThreadMessageW(uint threadId, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
