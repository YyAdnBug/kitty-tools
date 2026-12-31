// 状态屏的输入拦截（PLAN-v12 N5，mac StatusScreen/InputBlock.swift 的 Windows 做法）：WH_KEYBOARD_LL + WH_MOUSE_LL 低级钩子，
// 键盘（含 Win 键、Alt+Tab、媒体键）、鼠标按键和滚轮全吞掉（回调返回 1），鼠标移动放行（退出提示靠它浮出、光标照常动）。
// 吞不掉的：Ctrl+Alt+Del（安全注意序列，正好当最后的出口）、Win+L、电源键、合盖、触屏的边缘手势、UAC 的安全桌面。
// 全 App 只有这里吞输入；状态屏的会话（StatusScreenHost）是唯一的调用方。
// 钩子跑在单独线程的消息循环上（同 InputHooks、EscapeKeyWatch）：回调只把事件丢给 UI 线程、马上返回，UI 线程忙也不会超时被系统摘掉。
// 系统摘钩子不发通知（PLAN-v72 §8）：会话每 5 秒 Refresh 一次（先装新的再摘旧的，中间不漏）；钩子线程另外每 0.2 秒看一眼系统的按键状态，
// 有键漏过去了（Core LeakWatch）当场换新钩子，漏的那一下照样交给会话——按住 Esc 两秒这条路不断；换了还漏就退出。锁屏时 Pause（登录界面要能用），解锁会话就结束了。
// 自检（Probe = true）：只吞带 ProbeMarker 的注入事件，真的键盘鼠标照常放行——测试和截图自检绝不能真的把人拦住（mac-overlay-panel §11）。
// 只拦键盘（pointer = false，PLAN-v29 Z1 不遮屏，mac InputBlock(pointer:)）：不装鼠标钩子，鼠标照常用、挪动也不报。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static unsafe class InputBlock
{
    /// <summary>自检发的事件带的 dwExtraInfo（"KITT"）：Probe 模式下只吞它。</summary>
    public const nuint ProbeMarker = 0x4B495454;

    private const int WhKeyboardLowLevel = 13;
    private const int WhMouseLowLevel = 14;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;
    private const int WmMouseMove = 0x0200;
    private const int WmLButtonDown = 0x0201;
    private const int WmLButtonUp = 0x0202;
    private const int WmMouseWheel = 0x020A;
    private const int WmMouseHWheel = 0x020E;
    private const uint LlkhfExtended = 0x01;
    private const uint LlkhfInjected = 0x10;

    /// <summary>UI 线程多久没报平安就放行（Heartbeat）。</summary>
    private const long AliveLimitMs = 5000;

    // 钩子线程上的自定义消息（WM_APP 起）：摘掉 / 装上 / 换一份新的。
    private const uint WmPause = 0x8001;
    private const uint WmResume = 0x8002;
    private const uint WmRefresh = 0x8003;
    private const uint WmTimer = 0x0113;

    /// <summary>隔多久看一眼有没有键漏过去（毫秒）。</summary>
    private const uint WatchMs = 200;

    /// <summary>换了新钩子以后这么久之内又漏：不是钩子被摘，是压根拦不住（前台是查不出来的提权程序之类），退出。</summary>
    private const long LeakAgainMs = 5000;

    private static IntPtr _keyboardHook;
    private static IntPtr _mouseHook;
    private static uint _threadId;
    private static Thread? _thread;
    private static volatile bool _running;
    private static volatile bool _swallowing;
    private static volatile bool _probe;
    private static volatile bool _pointer = true;
    private static long _lastMove;
    private static long _alive;

    /// <summary>上次有键漏过去是什么时候（只在钩子线程上用）。</summary>
    private static long _leakedAt;

    /// <summary>哪些键、鼠标键的按下是这里吞的（只在钩子线程上读写；Start 起线程之前、WmResume 时清）：只吞它们的松开。</summary>
    private static readonly bool[] KeysTaken = new bool[256];

    private static readonly bool[] ButtonsTaken = new bool[4];

    /// <summary>有没有键漏过去（只在钩子线程上用）。</summary>
    private static readonly LeakWatch Leaks = new();

    /// <summary>ButtonsTaken 各格的虚拟键（左、右、中、侧键 X1；X2 按 mouseData 换成 0x06）。</summary>
    private static readonly int[] ButtonKeys = { 0x01, 0x02, 0x04, 0x05 };
    private static Microsoft.UI.Dispatching.DispatcherQueue? _queue;
    private static Action<StatusInput>? _onInput;
    private static Action<int, int>? _onMove;
    private static Action? _onLost;
    private static readonly ManualResetEventSlim Ready = new();

    /// <summary>UI 线程上记着哪些键按着：算连发、算有没有修饰键（LL 钩子不给这两样）；5 秒没动静的不算（R70）。</summary>
    private static readonly HeldKeys Down = new();

    public static bool Active => _running;

    /// <summary>这一轮拦下了几个事件（自检看它）。只在 UI 线程上加。</summary>
    public static int Swallowed { get; private set; }

    /// <summary>
    /// 在 UI 线程上调：装上钩子，之后每个拦下的事件在 UI 线程上交给 onInput、鼠标移动（每 16 ms 最多一次）交给 onMove。
    /// pointer = false：只装键盘钩子（鼠标不拦、onMove 不会来）。装不上返回 false（会话就不进入）。lost：中途换新钩子（Refresh）装不上了，
    /// 在 UI 线程上说一声（会话马上退出：旧的那个多半也已经被系统摘了）。
    /// </summary>
    public static bool Start(
        Action<StatusInput> onInput, Action<int, int> onMove, bool probe = false, bool pointer = true, Action? lost = null)
    {
        if (_running)
        {
            return true;
        }

        _queue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        _onInput = onInput;
        _onMove = onMove;
        _onLost = lost;
        _probe = probe;
        _pointer = pointer;
        Down.Clear();
        Array.Clear(KeysTaken);
        Array.Clear(ButtonsTaken);
        Heartbeat();
        Swallowed = 0;
        _swallowing = true;
        _running = true;
        Ready.Reset();
        _thread = new Thread(Run) { IsBackground = true, Name = "kitty-input-block" };
        _thread.Start();
        Ready.Wait(TimeSpan.FromSeconds(2));
        if (!Installed)
        {
            Stop();
            return false;
        }

        Log.Info($"status.block-start probe={probe} pointer={pointer}");
        return true;
    }

    public static void Stop()
    {
        if (!_running)
        {
            return;
        }

        _running = false;
        _swallowing = false;
        if (_threadId != 0)
        {
            PostThreadMessageW(_threadId, 0x0012 /* WM_QUIT */, IntPtr.Zero, IntPtr.Zero);
        }

        _thread?.Join(TimeSpan.FromSeconds(2));
        _thread = null;
        _threadId = 0;
        _onInput = null;
        _onMove = null;
        _onLost = null;
        Down.Clear();
        Log.Info($"status.block-stop swallowed={Swallowed}");
    }

    /// <summary>锁屏、会话切走：摘掉钩子（登录界面要能用）。</summary>
    public static void Pause()
    {
        _swallowing = false;
        Down.Clear();
        Post(WmPause);
    }

    public static void Resume()
    {
        _swallowing = true;
        Post(WmResume);
    }

    /// <summary>要的钩子都装上了（只拦键盘时不看鼠标钩子）。</summary>
    private static bool Installed => _keyboardHook != IntPtr.Zero && (!_pointer || _mouseHook != IntPtr.Zero);

    /// <summary>换一份新钩子（系统万一因为超时摘掉了旧的，不会通知）：先装新的再摘旧的。</summary>
    public static void Refresh() => Post(WmRefresh);

    /// <summary>
    /// UI 线程报平安（会话每秒 Tick 一次）。超过 AliveLimitMs 没报 = UI 线程卡住了：放行，不再吞。按住 Esc、密码这些退出的判断都在 UI 线程上，
    /// 卡住时照吞的话谁也出不去（只剩 Ctrl+Alt+Del）；mac 的拦截挂在主线程上，卡住时系统自己停掉它，这里补上同样的保底。
    /// </summary>
    public static void Heartbeat() => Interlocked.Exchange(ref _alive, Environment.TickCount64);

    private static void Post(uint message)
    {
        if (_running && _threadId != 0)
        {
            PostThreadMessageW(_threadId, message, IntPtr.Zero, IntPtr.Zero);
        }
    }

    private static void Run()
    {
        _threadId = GetCurrentThreadId();
        Install();
        Ready.Set();
        if (!Installed)
        {
            Log.Warn($"status.block-hook-failed {Marshal.GetLastPInvokeError()}");
            Uninstall();
            return;
        }

        Leaks.Reset(IsDown);
        _leakedAt = 0;
        // 没挂窗口的定时器：消息落在这个线程的队列里，线程一结束系统就收走
        SetTimer(IntPtr.Zero, 0, WatchMs, IntPtr.Zero);
        while (_running && GetMessageW(out var message, IntPtr.Zero, 0, 0) > 0)
        {
            switch (message.Message)
            {
                case WmPause:
                    Uninstall();
                    break;
                case WmResume:
                    Array.Clear(KeysTaken);
                    Array.Clear(ButtonsTaken);
                    if (_keyboardHook == IntPtr.Zero)
                    {
                        Install();
                    }

                    Leaks.Reset(IsDown);
                    break;
                case WmRefresh:
                    Renew();
                    break;
                case WmTimer:
                    Watch();
                    break;
                default:
                    TranslateMessage(ref message);
                    DispatchMessageW(ref message);
                    break;
            }
        }

        Uninstall();
    }

    /// <summary>换一份新钩子：先装新的再摘旧的。装不上就说一声拦不住了（会话马上退出）。</summary>
    private static void Renew()
    {
        var (oldKeyboard, oldMouse) = (_keyboardHook, _mouseHook);
        if (oldKeyboard == IntPtr.Zero)
        {
            return;
        }

        Install();
        if (_keyboardHook != IntPtr.Zero && _keyboardHook != oldKeyboard)
        {
            UnhookWindowsHookEx(oldKeyboard);
        }

        if (_mouseHook != IntPtr.Zero && _mouseHook != oldMouse)
        {
            UnhookWindowsHookEx(oldMouse);
        }

        if (_keyboardHook == oldKeyboard || (_pointer && _mouseHook == oldMouse))
        {
            // Install 装不上时字段留着旧的
            Log.Warn("status.block-refresh-failed");
            _queue?.TryEnqueue(() => _onLost?.Invoke());
        }
    }

    /// <summary>
    /// 每 0.2 秒：有没有键漏过去。漏了 = 旧钩子已经被系统摘了：当场换新的，漏的那一下照样报给会话（按住 Esc 从这时算起；它的连发由新钩子吞掉、
    /// 松开放过去——按下已经给了前台程序）。刚换过又漏就是拦不住，说一声（会话马上退出）。UI 线程卡住而放行的那阵子、自检（真的键盘照常放行）不看。
    /// </summary>
    private static void Watch()
    {
        if (_probe || !_swallowing || _keyboardHook == IntPtr.Zero || Environment.TickCount64 - Interlocked.Read(ref _alive) >= AliveLimitMs)
        {
            return;
        }

        var leaked = Leaks.Check(IsDown, _pointer);
        if (leaked.Count == 0)
        {
            return;
        }

        var now = Environment.TickCount64;
        var again = _leakedAt != 0 && now - _leakedAt < LeakAgainMs;
        _leakedAt = now;
        Log.Warn($"status.block-leaked keys={leaked.Count} again={again}");
        if (again)
        {
            _queue?.TryEnqueue(() => _onLost?.Invoke());
            return;
        }

        // 旧钩子记的「按下是这里吞的」都不作数了：留着的话会吞掉这一下的松开，系统就一直当它按着
        Array.Clear(KeysTaken);
        Array.Clear(ButtonsTaken);
        Renew();
        GetCursorPos(out var cursor);
        foreach (var key in leaked)
        {
            if (key <= 0x06 && key != 0x03)
            {
                var kind = key == 0x01 ? StatusInputKind.LeftDown : StatusInputKind.Touch;
                _queue?.TryEnqueue(() => Deliver(new StatusInput(kind, X: cursor.X, Y: cursor.Y)));
                continue;
            }

            var scan = MapVirtualKeyW((uint)key, 4 /* MAPVK_VK_TO_VSC_EX */);
            _queue?.TryEnqueue(() => DeliverKey(down: true, key, (int)(scan & 0xFF), extended: (scan & 0xFF00) != 0));
        }
    }

    private static bool IsDown(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

    private static void Install()
    {
        var keyboard = SetWindowsHookExW(WhKeyboardLowLevel, &KeyboardProc, IntPtr.Zero, 0);
        var mouse = _pointer ? SetWindowsHookExW(WhMouseLowLevel, &MouseProc, IntPtr.Zero, 0) : IntPtr.Zero;
        if (keyboard != IntPtr.Zero)
        {
            _keyboardHook = keyboard;
        }

        if (mouse != IntPtr.Zero)
        {
            _mouseHook = mouse;
        }
    }

    private static void Uninstall()
    {
        if (_keyboardHook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_keyboardHook);
            _keyboardHook = IntPtr.Zero;
        }

        if (_mouseHook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_mouseHook);
            _mouseHook = IntPtr.Zero;
        }
    }

    /// <summary>这个事件吞不吞：暂停着、UI 线程卡住了（Heartbeat）不吞；自检时只吞带标记的。</summary>
    private static bool Claims(nuint extraInfo)
        => _swallowing && Environment.TickCount64 - Interlocked.Read(ref _alive) < AliveLimitMs && (!_probe || extraInfo == ProbeMarker);

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvStdcall) })]
    private static IntPtr KeyboardProc(int code, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            var info = (KbdllHookStruct*)lParam;
            // 自己拿前台时补的那一下 vkE8（Foreground.Restore → Paster.TapUnassigned，没分配的键）：放行、不报——
            // 吞了的话第二次 SetForegroundWindow 照样拿不到前台，还被当成一次触碰。
            if (code >= 0 && info->VirtualKey == ModifierRelease.TapVirtualKey && (info->Flags & LlkhfInjected) != 0)
            {
                return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
            }

            if (code >= 0 && Claims(info->ExtraInfo))
            {
                var message = (int)wParam;
                var down = message is WmKeyDown or WmSysKeyDown;
                if (down || message is WmKeyUp or WmSysKeyUp)
                {
                    var key = (int)info->VirtualKey;
                    var scan = (int)info->ScanCode;
                    var extended = (info->Flags & LlkhfExtended) != 0;
                    var slot = key & 0xFF;
                    // R71：进入之前就按着、按得久了系统在连发的键：系统早就当它按着（低级钩子里的异步状态还没算上这一下，
                    // 这里吞的按下也不会算进去）。连发照吞、不报给会话，但不记 KeysTaken——它的松开得放过去。
                    if (down && !KeysTaken[slot] && IsDown(key))
                    {
                        _queue?.TryEnqueue(() => Swallowed++);
                        return 1;
                    }

                    _queue?.TryEnqueue(() => DeliverKey(down, key, scan, extended));
                    // 进入之前就按着的键（选状态时按的 Enter、快捷键里的 Ctrl、提醒进来时正按着的 Shift）：按下已经交给了前台程序，
                    // 松开也放过去（照样报给会话），不然那个程序和系统的按键状态里它一直算按着。只吞按下也是这里吞的那些键的松开。
                    if (down)
                    {
                        KeysTaken[slot] = true;
                    }
                    else if (KeysTaken[slot])
                    {
                        KeysTaken[slot] = false;
                    }
                    else
                    {
                        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
                    }
                }

                return 1;
            }
        }
        catch
        {
            // 钩子回调里不能抛。
        }

        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvStdcall) })]
    private static IntPtr MouseProc(int code, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            var info = (MsllHookStruct*)lParam;
            var message = (int)wParam;
            if (code >= 0 && _swallowing)
            {
                var x = info->X;
                var y = info->Y;
                if (message == WmMouseMove)
                {
                    // 移动放行，只报给会话（每 16 ms 最多一次，1000 Hz 的鼠标也不会把 UI 线程的队列塞满）。
                    var now = Environment.TickCount64;
                    if (now - _lastMove >= 16)
                    {
                        _lastMove = now;
                        _queue?.TryEnqueue(() => _onMove?.Invoke(x, y));
                    }
                }
                else if (Claims(info->ExtraInfo))
                {
                    // 同键盘：按下也是这里吞的才吞松开，进入前就按着的（正在拖）松开放过去。
                    var button = message switch
                    {
                        WmLButtonDown or WmLButtonUp => 0,
                        0x0204 or 0x0205 => 1,
                        0x0207 or 0x0208 => 2,
                        0x020B or 0x020C => 3,
                        _ => -1,
                    };
                    var passes = false;
                    if (button >= 0)
                    {
                        if (message is not (WmLButtonUp or 0x0205 or 0x0208 or 0x020C))
                        {
                            // R71 同键盘：系统已经当这个键按着（按下不是这里吞的）就不记，松开放过去。
                            var vk = button == 3 && (info->MouseData >> 16) == 2 ? 0x06 : ButtonKeys[button];
                            if (!ButtonsTaken[button] && IsDown(vk))
                            {
                                _queue?.TryEnqueue(() => Swallowed++);
                                return 1;
                            }

                            ButtonsTaken[button] = true;
                        }
                        else if (ButtonsTaken[button])
                        {
                            ButtonsTaken[button] = false;
                        }
                        else
                        {
                            passes = true;
                        }
                    }

                    StatusInputKind? kind = message switch
                    {
                        WmLButtonDown => StatusInputKind.LeftDown,
                        WmLButtonUp => StatusInputKind.LeftUp,
                        WmMouseWheel or WmMouseHWheel => StatusInputKind.Scroll,
                        0x0204 or 0x0207 or 0x020B => StatusInputKind.Touch, // 右键、中键、侧键按下
                        _ => null, // 别的键松开：吞掉，不报
                    };
                    if (kind is { } value)
                    {
                        _queue?.TryEnqueue(() => Deliver(new StatusInput(value, X: x, Y: y)));
                    }
                    else
                    {
                        _queue?.TryEnqueue(() => Swallowed++);
                    }

                    return passes ? CallNextHookEx(IntPtr.Zero, code, wParam, lParam) : 1;
                }
            }
        }
        catch
        {
            // 钩子回调里不能抛。
        }

        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    /// <summary>UI 线程：按键补上连发、修饰键两样再交出去。</summary>
    private static void DeliverKey(bool down, int key, int scan, bool extended)
    {
        if (!_running)
        {
            return;
        }

        if (!down)
        {
            Down.Release(key);
            Deliver(new StatusInput(StatusInputKind.KeyUp, key, scan, extended));
            return;
        }

        var (repeat, modifiers) = Down.Press(key, Environment.TickCount64);
        Deliver(new StatusInput(StatusInputKind.KeyDown, key, scan, extended, repeat, modifiers));
    }

    private static void Deliver(StatusInput input)
    {
        Swallowed++;
        if (_running)
        {
            _onInput?.Invoke(input);
        }
    }

    /// <summary>
    /// 自检：发一个带标记的按键（默认按下再松开；只按下 / 只松开用来模拟按住）。Probe 模式下钩子吞掉它、真的输入照常放行；
    /// Swallowed 涨了就是拦住了。
    /// </summary>
    public static void SendProbeKey(ushort virtualKey, bool down = true, bool up = true)
    {
        var inputs = stackalloc RawInput[2];
        var count = 0;
        if (down)
        {
            inputs[count++] = new RawInput { Type = 1 /* INPUT_KEYBOARD */, VirtualKey = virtualKey, ExtraInfo = ProbeMarker };
        }

        if (up)
        {
            inputs[count++] = new RawInput { Type = 1, VirtualKey = virtualKey, Flags = 0x0002 /* KEYEVENTF_KEYUP */, ExtraInfo = ProbeMarker };
        }

        if (count > 0)
        {
            SendInput((uint)count, inputs, sizeof(RawInput));
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KbdllHookStruct
    {
        public uint VirtualKey;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MsllHookStruct
    {
        public int X;
        public int Y;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public nuint ExtraInfo;
    }

    /// <summary>INPUT（键盘那一支）：type 之后是联合体，按 MOUSEINPUT 最大的那一支占位（x64 / ARM64 都是 40 字节）。</summary>
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct RawInput
    {
        [FieldOffset(0)]
        public uint Type;

        [FieldOffset(8)]
        public ushort VirtualKey;

        [FieldOffset(10)]
        public ushort Scan;

        [FieldOffset(12)]
        public uint Flags;

        [FieldOffset(16)]
        public uint Time;

        [FieldOffset(24)]
        public nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public IntPtr Hwnd;
        public uint Message;
        public IntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public int X;
        public int Y;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookExW(int hook, delegate* unmanaged[Stdcall]<int, IntPtr, IntPtr, IntPtr> callback, IntPtr module, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern int GetMessageW(out Msg message, IntPtr hwnd, uint min, uint max);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref Msg message);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessageW(ref Msg message);

    [DllImport("user32.dll")]
    private static extern bool PostThreadMessageW(uint threadId, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, RawInput* inputs, int size);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll")]
    private static extern nuint SetTimer(IntPtr hwnd, nuint id, uint milliseconds, IntPtr callback);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKeyW(uint code, uint kind);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }
}
