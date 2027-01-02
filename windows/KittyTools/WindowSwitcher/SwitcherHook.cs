// 窗口切换器（插件，PLAN-v55）的低级键盘钩子（照 Shell/WinVHook.cs；哪一下吞哪一下放在 Core SwitcherKeyGate，配单测）。
// 只在两种时候装着，平时没有：
// - 「换掉系统的 Alt+Tab」开着：Alt+Tab 归系统，RegisterHotKey 注册不上，只能在系统之前吞掉。起停由 HotKeyManager 管（同 Win+V）：
//   插件添加着、前台不在停用名单里、不是全屏游戏、没在截图 / 录快捷键时才算开；开关一拨、一有这些情形当场就还给系统。
// - 面板开着、打开它的修饰键还按着（Capture）：这时候 Alt+Tab、Alt+Esc、Alt+空格 都会先被系统拿走，键也得赶在别的程序之前收到。
//   从按下快捷键那一刻就算（还在列窗口、面板没露出来）：紧接着按的键不能落到前台程序里。自己的快捷键由宿主一进门就 Capture；
//   Alt+Tab 那条在回调里吞下 Tab 的同时就收着，宿主没开成会放开。面板露出来以前最多收 2 秒（Grace）：界面线程卡住、哪条路漏了放开，
//   也不能把整台电脑的键盘扣着。
// 都不要了隔一秒才摘：Esc、W 这些键我们吞了按下，抬起还没到；马上摘的话抬起会落到刚切过去的程序上（网页常常认 Esc 的抬起）。
// 这一秒里回调只把吞过的那几下的抬起吞掉，别的一律放过；一秒内又打开面板也不用重装。
// 钩子跑在单独线程的消息循环上，回调只判断、往界面线程投一句；进程一没（退出、崩了）系统当场把它摘掉。
// 管理员身份运行的窗口在前台时，低级钩子收不到它的按键（UIPI）：Alt+Tab 还是系统的（设置那一行写着）。
// 输入法这类后装的钩子会排到前面去：Alt 刚按下、前台一换、醒来、解锁时换一个新的（先装新的再摘旧的，同 Win+V）。
// 日志只记装上、摘掉，不记按键。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;

namespace KittyTools;

/// <summary>钩子告诉界面线程的一下键。Pressed：这一下之前按着的修饰键；At：按下的时刻（Environment.TickCount64）。</summary>
internal readonly record struct SwitcherKeyEvent(SwitcherKeySignal Signal, uint Key, HotKeyModifiers Pressed, bool Repeat, long At);

internal static unsafe class SwitcherHook
{
    private const int WhKeyboardLowLevel = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmSysKeyDown = 0x0104;
    private const uint WmQuit = 0x0012;

    /// <summary>投给钩子线程自己：敲 vkE8（不在钩子回调里发键）。</summary>
    private const uint WmTapMask = 0x8001; // WM_APP + 1

    /// <summary>投给钩子线程自己：换一个新钩子（排到低级钩子最前面；被系统摘了也装回来）。</summary>
    private const uint WmRefresh = 0x8002; // WM_APP + 2

    private static readonly TimeSpan Linger = TimeSpan.FromSeconds(1);

    private static IntPtr _hook;
    private static uint _threadId;
    private static Thread? _thread;
    private static volatile bool _running;
    private static volatile bool _replace;
    private static volatile bool _capturing;

    /// <summary>面板还没露出来时，收着的键盘最晚到这一刻为止（Environment.TickCount64）；露出来了是 long.MaxValue。</summary>
    private static long _until;

    private const long Grace = 2000;

    /// <summary>面板开着时照旧归它们的快捷键（本 App 别的功能的）；换上去以后不改，钩子线程放心读。</summary>
    private static volatile HashSet<HotKeyChord> _owned = new();

    private static SwitcherKeyGate _gate = new();
    private static DispatcherQueue? _queue;
    private static DispatcherQueueTimer? _later;
    private static readonly ManualResetEventSlim Ready = new();

    /// <summary>界面线程上收（宿主挂一次）。</summary>
    public static Action<SwitcherKeyEvent>? Signaled { get; set; }

    /// <summary>「换掉系统的 Alt+Tab」此刻算不算开（HotKeyManager.SyncListeners，界面线程）。</summary>
    public static void Replace(bool on)
    {
        if (on != _replace)
        {
            _replace = on;
            Sync();
        }
    }

    /// <summary>面板开着、打开它的修饰键还按着：键都先到这里（界面线程）。shown：面板已经露出来了；没有的最多收 Grace 这么久。</summary>
    public static void Capture(HashSet<HotKeyChord> owned, bool shown)
    {
        _owned = owned;
        Volatile.Write(ref _until, shown ? long.MaxValue : Environment.TickCount64 + Grace);
        _capturing = true;
        Sync();
    }

    /// <summary>面板露出来了：还按着的话一直收到松开。</summary>
    public static void Confirm() => Volatile.Write(ref _until, long.MaxValue);

    public static void Release()
    {
        if (_capturing)
        {
            _capturing = false;
            Sync();
        }
    }

    public static bool IsRunning => _running;

    /// <summary>醒来、解锁、前台换了（界面线程）：换一个新钩子。状态屏开着时不换（同 WinVHook：全 App 只该它的拦截吞键盘）。</summary>
    public static void Refresh()
    {
        if (_running && _replace && _threadId != 0 && !StatusScreenHost.Active)
        {
            PostThreadMessageW(_threadId, WmRefresh, IntPtr.Zero, IntPtr.Zero);
        }
    }

    private static void Sync()
    {
        _later?.Stop();
        if (_replace || _capturing)
        {
            if (!_running)
            {
                Start();
            }
        }
        else if (_running)
        {
            if (_later is null)
            {
                _later = DispatcherQueue.GetForCurrentThread().CreateTimer();
                _later.Interval = Linger;
                _later.IsRepeating = false;
                _later.Tick += (_, _) =>
                {
                    if (!_replace && !_capturing)
                    {
                        Stop();
                    }
                };
            }

            _later.Start();
        }
    }

    private static void Start()
    {
        // 上一次装不上、自己退了的线程
        _thread = null;
        _threadId = 0;
        _queue = DispatcherQueue.GetForCurrentThread();
        _gate = new SwitcherKeyGate();
        _running = true;
        Ready.Reset();
        // 回调在每一下按键的路上（全系统的），线程优先级拉高免得拖慢打字（同 WinVHook）
        _thread = new Thread(Run) { IsBackground = true, Name = "kitty-switcher-hook", Priority = ThreadPriority.Highest };
        _thread.Start();
        // 等它装好：打开面板时紧接着就要靠它收键
        Ready.Wait(TimeSpan.FromSeconds(1));
        if (_running)
        {
            HotKeyBlocker.ForegroundChanged -= OnForegroundChanged;
            HotKeyBlocker.ForegroundChanged += OnForegroundChanged;
            Log.Info("switcher.hook-on");
        }
    }

    private static void OnForegroundChanged(IntPtr hwnd) => Refresh();

    private static void Stop()
    {
        if (!_running)
        {
            return;
        }

        HotKeyBlocker.ForegroundChanged -= OnForegroundChanged;
        _running = false;
        if (_threadId != 0)
        {
            PostThreadMessageW(_threadId, WmQuit, IntPtr.Zero, IntPtr.Zero);
        }

        _thread?.Join(TimeSpan.FromSeconds(2));
        _thread = null;
        _threadId = 0;
        Log.Info("switcher.hook-off");
    }

    private static void Run()
    {
        _threadId = GetCurrentThreadId();
        _hook = SetWindowsHookExW(WhKeyboardLowLevel, &KeyboardProc, IntPtr.Zero, 0);
        if (_hook == IntPtr.Zero)
        {
            // 装不上就当没开：下次要用时再试；面板照样能开，键盘走面板自己的
            Log.Warn($"switcher.hook-failed {Marshal.GetLastPInvokeError()}");
            _running = false;
            Ready.Set();
            return;
        }

        Ready.Set();

        while (_running && GetMessageW(out var message, IntPtr.Zero, 0, 0) > 0)
        {
            if (message.Hwnd == IntPtr.Zero && message.Message == WmTapMask)
            {
                Keyboard.TapUnassigned();
                continue;
            }

            if (message.Hwnd == IntPtr.Zero && message.Message == WmRefresh)
            {
                var fresh = SetWindowsHookExW(WhKeyboardLowLevel, &KeyboardProc, IntPtr.Zero, 0);
                if (fresh != IntPtr.Zero)
                {
                    UnhookWindowsHookEx(_hook);
                    _hook = fresh;
                }

                continue;
            }

            TranslateMessage(ref message);
            DispatchMessageW(ref message);
        }

        UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvStdcall) })]
    private static IntPtr KeyboardProc(int code, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (code >= 0 && _running)
            {
                var info = (KbdllHookStruct*)lParam;
                var key = info->VirtualKey;
                var down = (int)wParam is WmKeyDown or WmSysKeyDown;
                // 回调时这一下的键的异步状态还没更新：Alt 按下时它还是「没按着」= 刚按下，不是按住的自动重复。
                // 状态屏开着时不换（同 Refresh；这里只读一个布尔，晚一点看到也无妨）
                if (_replace && down && SwitcherKeyGate.ModifierOf(key) == HotKeyModifiers.Alt && !IsDown((int)key) && !StatusScreenHost.Active)
                {
                    PostThreadMessageW(_threadId, WmRefresh, IntPtr.Zero, IntPtr.Zero);
                }

                var pressed = Pressed();
                var capturing = _capturing && Environment.TickCount64 < Volatile.Read(ref _until);
                var verdict = _gate.Feed(
                    key, down, (nuint)info->ExtraInfo == Keyboard.OwnMarker, pressed, _replace, capturing, static chord => _owned.Contains(chord));
                if (verdict.Signal != SwitcherKeySignal.None)
                {
                    if (verdict.Signal == SwitcherKeySignal.Open && !verdict.Repeat)
                    {
                        // 吞了 Tab，程序只看见 Alt 按下又松开：敲一下没分配的键，不然它的菜单栏会亮起来（菜单开着时前台也换不过去）
                        PostThreadMessageW(_threadId, WmTapMask, IntPtr.Zero, IntPtr.Zero);
                    }

                    var signal = new SwitcherKeyEvent(verdict.Signal, key, pressed, verdict.Repeat, Environment.TickCount64);
                    // 只在打开的那一下写：别的时候界面线程可能正好在放开，写回去就把键盘扣住了
                    var opens = verdict.Signal == SwitcherKeySignal.Open;
                    if (opens)
                    {
                        Volatile.Write(ref _until, signal.At + Grace);
                        _capturing = true;
                    }
                    else if (verdict.Signal == SwitcherKeySignal.Released && (pressed & ~SwitcherKeyGate.ModifierOf(key)) == HotKeyModifiers.None)
                    {
                        // 修饰键全松开了：界面线程卡住、迟迟不来放开时，最多再收 Grace 这么久，不一直把键盘吞着
                        Volatile.Write(ref _until, Math.Min(Volatile.Read(ref _until), signal.At + Grace));
                    }

                    if (_queue?.TryEnqueue(() => Deliver(signal)) != true && opens)
                    {
                        // 没人收了（正在退出）
                        _capturing = false;
                    }
                }

                if (verdict.Swallow)
                {
                    return 1;
                }
            }
        }
        catch
        {
            // 钩子回调里不能抛。
        }

        return CallNextHookEx(_hook, code, wParam, lParam);
    }

    /// <summary>界面线程上交给宿主；插件刚移除、宿主不收了的，把回调里先收着的键盘还回去。</summary>
    private static void Deliver(SwitcherKeyEvent signal)
    {
        // 快速按两次 Alt+Tab 不算「连按两下 Alt」
        ModifierTapListener.Interrupt();
        if (Signaled is { } handler)
        {
            handler(signal);
        }
        else
        {
            Release();
        }
    }

    /// <summary>此刻按着哪些修饰键（左右都算）。</summary>
    public static HotKeyModifiers Pressed()
        => (IsDown(0x11) ? HotKeyModifiers.Control : HotKeyModifiers.None) |
           (IsDown(0x12) ? HotKeyModifiers.Alt : HotKeyModifiers.None) |
           (IsDown(0x10) ? HotKeyModifiers.Shift : HotKeyModifiers.None) |
           (IsDown(0x5B) || IsDown(0x5C) ? HotKeyModifiers.Win : HotKeyModifiers.None);

    private static bool IsDown(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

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
    private static extern short GetAsyncKeyState(int virtualKey);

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
