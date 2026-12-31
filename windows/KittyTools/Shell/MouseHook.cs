// 低级鼠标钩子的那条线程（PLAN-v56）：全 App **长期装着的鼠标钩子（WH_MOUSE_LL）只有这一处**，平滑滚动（SmoothScroll/ScrollHook）
// 和鼠标按键（Shell/MouseButtonsHost）共用；谁要用就 Want，都不要了钩子摘掉、线程退出。以后别的功能要看全局的鼠标也接在这里，不另装一个
// （框选、录制、状态屏那几处是用时才装、用完就摘的短钩子，不并进来）。
// - 系统把**每一个**鼠标事件（挪动、点击、滚轮）都先交给这条线程、等它回话才往下送：回调里只做判断，活儿投给注入线程或界面线程；
//   不写日志、不碰窗口、不等锁。回调超时系统会把钩子摘掉（LowLevelHooksTimeout，1709 起最多 1 秒）、程序无从得知，所以每分钟、
//   醒来、解锁时换一个新的（先装新的再摘旧的，同状态屏的 InputBlock）——这就是「还装着没有」的检查。
// - **先让排在后面的钩子看原来的那一下**（mac 0.12.0 同，滚轮让出队首）：别的滚轮、鼠标键工具收到的是原样的那一格；它吞了就是它的，
//   这里不再平滑、不再做动作。
// - 哪个程序停用按**指针下面**那扇窗口算（ProgramsAt），不看前台：指针停在后面那扇窗口上拨滚轮、按中键，那一下是给那扇窗口的。
//   WindowFromPoint 只对自己线程的窗口问 WM_NCHITTEST，别的程序卡住了也不等它。
// - 认触控板（WheelOrigin）要知道此刻有没有手指搭着：滚轮有人要时登记精确式触控板的 Raw Input（0x0D / 0x05，只听不拦），挂在这条线程上
//   一扇只收消息的窗口上；来一条只记它的时刻，不读内容。
// 以管理员身份运行的程序在前台时，系统不把它的输入交给普通程序的低级钩子（UIPI）：那里滚轮、鼠标键都照系统原样，设置页写明。
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Windows.Win32.Foundation;

namespace KittyTools;

internal static unsafe partial class MouseHook
{
    /// <summary>谁要用这个钩子。</summary>
    [Flags]
    public enum Needs
    {
        None = 0,

        /// <summary>滚轮（平滑滚动插件）。</summary>
        Wheel = 1,

        /// <summary>中键、侧键（鼠标按键）。</summary>
        Buttons = 2,

        /// <summary>只想知道左键按着没有、指针在哪（LeftIsDown / Pointer）。</summary>
        Watch = 4,
    }

    /// <summary>指针下面那扇窗口是哪些程序的（exe 名）：最里面那层和它的顶层窗口，多半是同一个（UWP 的外框、网页内核是两个）；读不到是 null。Menu：那是一张菜单或下拉列表。</summary>
    internal readonly record struct Under(string? Inner, string? Outer, bool IsFront, bool IsOurs, bool Menu = false);

    [StructLayout(LayoutKind.Sequential)]
    internal struct MsllHookStruct
    {
        public int X;
        public int Y;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public nuint ExtraInfo;
    }

    private const int WhMouseLowLevel = 14;
    private const uint WmQuit = 0x0012;
    private const uint WmInput = 0x00FF;
    private const uint WmTimer = 0x0113;
    private const uint WmMouseMove = 0x0200;
    private const uint WmLButtonDown = 0x0201;
    private const uint WmLButtonUp = 0x0202;
    private const uint WmRButtonDown = 0x0204;
    private const uint WmMButtonDown = 0x0207;
    private const uint WmMButtonUp = 0x0208;
    private const uint WmMouseWheel = 0x020A;
    private const uint WmXButtonDown = 0x020B;
    private const uint WmXButtonUp = 0x020C;
    private const uint WmMouseHWheel = 0x020E;
    private const uint WmRefresh = 0x8001; // 这条线程上的自定义消息：换一个新钩子
    private const uint WmSync = 0x8002; // 要用的那几样变了：触控板的 Raw Input 跟着登记 / 撤掉
    private const uint RefreshMilliseconds = 60_000;
    private const long ProgramLifetime = 10_000; // 进程号会被系统再用：记 10 秒

    private static volatile Needs _needs;
    private static volatile bool _leftDown;
    private static long _pointer;
    private static IntPtr _hook;
    private static uint _threadId;
    private static Thread? _thread;
    private static DispatcherQueue? _queue;
    private static bool _listens;
    private static readonly ManualResetEventSlim Ready = new();

    // 只在钩子线程上碰
    private static IntPtr _window;
    private static bool _touchpad;
    private static readonly Dictionary<uint, (string? Exe, long At)> Programs = new();

    /// <summary>钩子装上了、正在听。</summary>
    public static bool IsRunning => _hook != IntPtr.Zero;

    /// <summary>左键按着没有（Want(Watch, true) 之后才跟得上）。只读，给「用户是不是在拖东西」这类判断用。</summary>
    public static bool LeftIsDown => _leftDown;

    /// <summary>指针在哪（物理像素；同上）。</summary>
    public static (int X, int Y) Pointer
    {
        get
        {
            var packed = Interlocked.Read(ref _pointer);
            return ((int)(packed >> 32), unchecked((int)packed));
        }
    }

    /// <summary>
    /// 要 / 不要这一样（界面线程上调）：第一样要用时起线程装钩子，都不要了摘掉。装不上（极少见）返回 false，这一样不算要，调用方下次再要时再试。
    /// </summary>
    public static bool Want(Needs need, bool on)
    {
        var next = on ? _needs | need : _needs & ~need;
        if (next == Needs.None)
        {
            _needs = next;
            Stop();
            return true;
        }

        if (!IsRunning && !Start())
        {
            return false;
        }

        _needs = next;
        PostThreadMessageW(_threadId, WmSync, IntPtr.Zero, IntPtr.Zero);
        return true;
    }

    private static bool Start()
    {
        _queue = DispatcherQueue.GetForCurrentThread();
        if (!_listens)
        {
            _listens = true;
            HiddenWindow.Message += OnMessage;
        }

        _leftDown = false;
        Ready.Reset();
        _thread = new Thread(Run) { IsBackground = true, Name = "kitty-mouse-hook", Priority = ThreadPriority.Highest };
        _thread.Start();
        Ready.Wait(TimeSpan.FromSeconds(2));
        if (IsRunning)
        {
            return true;
        }

        Stop();
        return false;
    }

    private static void Stop()
    {
        if (_thread is null)
        {
            return;
        }

        if (_threadId != 0)
        {
            PostThreadMessageW(_threadId, WmQuit, IntPtr.Zero, IntPtr.Zero);
        }

        _thread.Join(TimeSpan.FromSeconds(2));
        _thread = null;
        _threadId = 0;
    }

    /// <summary>醒来、解锁：马上换一个新钩子，不等那一分钟。</summary>
    private static void OnMessage(uint message, WPARAM wParam, LPARAM lParam)
    {
        if (IsRunning && (message == 0x0218 && wParam.Value is 7 or 0x12 || message == 0x02B1 && wParam.Value == 8))
        {
            PostThreadMessageW(_threadId, WmRefresh, IntPtr.Zero, IntPtr.Zero);
        }
    }

    // ---- 钩子线程

    private static void Run()
    {
        _threadId = GetCurrentThreadId();
        // 只收消息的窗口（系统自带的窗口类）：触控板的 Raw Input 要一扇窗口才能在后台收。线程退出时系统一起收走
        _window = (IntPtr)Native.CreateWindowEx(0, "STATIC", "KittyTools.Mouse", 0, 0, 0, 0, 0, new HWND(new IntPtr(-3)), default, default, (void*)0).Value;
        var hook = SetWindowsHookExW(WhMouseLowLevel, &MouseProc, IntPtr.Zero, 0);
        _hook = hook;
        Ready.Set();
        if (hook == IntPtr.Zero)
        {
            return;
        }

        SetTimer(IntPtr.Zero, 0, RefreshMilliseconds, IntPtr.Zero);
        while (GetMessageW(out var message, IntPtr.Zero, 0, 0) > 0)
        {
            switch (message.Message)
            {
                case WmTimer when message.Hwnd == IntPtr.Zero:
                case WmRefresh when message.Hwnd == IntPtr.Zero:
                    var fresh = SetWindowsHookExW(WhMouseLowLevel, &MouseProc, IntPtr.Zero, 0);
                    if (fresh != IntPtr.Zero)
                    {
                        UnhookWindowsHookEx(_hook);
                        _hook = fresh;
                    }

                    break;
                case WmSync when message.Hwnd == IntPtr.Zero:
                    ListenTouchpad((_needs & Needs.Wheel) != 0);
                    break;
                default:
                    if (message.Message == WmInput)
                    {
                        ScrollHook.Touched(message.Time);
                    }

                    // WM_INPUT 也要交给窗口过程，系统在那里收拾它
                    DispatchMessageW(in message);
                    break;
            }
        }

        ListenTouchpad(false);
        UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
        Programs.Clear();
    }

    /// <summary>滚轮有人要时听精确式触控板有没有手指搭着，不要了撤掉。没有触控板的电脑登记了也没有消息来。</summary>
    private static void ListenTouchpad(bool wanted)
    {
        if (wanted == _touchpad || _window == IntPtr.Zero)
        {
            return;
        }

        var device = new RawInputDevice
        {
            UsagePage = 0x0D, // 数字化仪
            Usage = 0x05, // 触控板
            Flags = wanted ? 0x100u /* RIDEV_INPUTSINK */ : 0x1u /* RIDEV_REMOVE */,
            Target = wanted ? _window : IntPtr.Zero,
        };
        if (RegisterRawInputDevices(&device, 1, (uint)sizeof(RawInputDevice)) != 0)
        {
            _touchpad = wanted;
            return;
        }

        var error = Marshal.GetLastPInvokeError();
        // 日志可记 error：Win32 的错误码
        _queue?.TryEnqueue(() => Log.Warn($"smooth-scroll.touchpad-failed on={wanted} error={error}"));
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static IntPtr MouseProc(int code, IntPtr wParam, IntPtr lParam)
    {
        // 别的工具先看原来的那一下；它吞了（非 0）就是它的
        var next = CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        try
        {
            if (code >= 0 && Handle((uint)wParam, (MsllHookStruct*)lParam, taken: next != IntPtr.Zero))
            {
                return 1;
            }
        }
        catch
        {
            // 钩子回调里不能抛。
        }

        return next;
    }

    /// <summary>一个鼠标事件归不归我们（true = 吞掉）。taken：别的钩子已经吞了，只跟着记状态。</summary>
    private static bool Handle(uint message, MsllHookStruct* info, bool taken)
    {
        switch (message)
        {
            case WmMouseMove:
                if ((_needs & Needs.Watch) != 0)
                {
                    Interlocked.Exchange(ref _pointer, ((long)info->X << 32) | (uint)info->Y);
                }

                return false;
            case WmMouseWheel:
            case WmMouseHWheel:
                return !taken && (_needs & Needs.Wheel) != 0 && ScrollHook.Swallows(message == WmMouseHWheel, info);
            case WmLButtonDown:
                _leftDown = true;
                ScrollHook.Pressed();
                return false;
            case WmLButtonUp:
                _leftDown = false;
                return false;
            case WmRButtonDown:
                ScrollHook.Pressed();
                return false;
            case WmMButtonDown:
            case WmXButtonDown:
                ScrollHook.Pressed();
                return MouseButtonsHost.Pressed(Number(message, info), info, taken);
            case WmMButtonUp:
            case WmXButtonUp:
                return MouseButtonsHost.Released(Number(message, info));
            default:
                return false;
        }
    }

    /// <summary>第几颗键（从 1 数，同 MouseButton）：中键 3，XBUTTON1 / 2 是侧键 4 / 5（mouseData 的高 16 位）。</summary>
    private static int Number(uint message, MsllHookStruct* info)
        => message is WmMButtonDown or WmMButtonUp ? MouseButton.Middle : MouseButton.Middle + (int)(info->MouseData >> 16);

    /// <summary>指针下面那扇窗口是哪些程序的。只在钩子线程上调；没见过的进程当场查一次（几十微秒），记 10 秒。</summary>
    internal static Under ProgramsAt(int x, int y)
    {
        var window = WindowFromPoint(new Point(x, y));
        if (window == IntPtr.Zero)
        {
            return default;
        }

        _ = GetWindowThreadProcessId(window, out var inner);
        _ = GetWindowThreadProcessId(GetAncestor(window, 2 /* GA_ROOT */), out var outer);
        _ = GetWindowThreadProcessId(GetForegroundWindow(), out var front);
        return new Under(Program(inner), Program(outer), front == inner || front == outer, inner == (uint)Environment.ProcessId, IsMenu(window));
    }

    private static bool IsMenu(IntPtr window)
    {
        var name = stackalloc char[16];
        var length = GetClassNameW(window, name, 16);
        return ScrollSmoothing.IsMenuClass(new string(name, 0, length));
    }

    /// <summary>
    /// 前台程序的菜单开着（菜单栏、右键菜单、系统菜单；mac 听系统的菜单开合通知）。只读共享的状态、不等那个程序，哪条线程都能调。
    /// ponytail: 自己画菜单的程序（浏览器、WinUI）看不出来；它们的菜单按像素滚，平滑着也不会跳过几十项。
    /// </summary>
    internal static bool MenuIsOpen()
    {
        var info = new GuiThreadInfo { Size = (uint)sizeof(GuiThreadInfo) };
        // GUI_INMENUMODE | GUI_SYSTEMMENUMODE | GUI_POPUPMENUMODE
        return GetGUIThreadInfo(0, &info) != 0 && (info.Flags & 0x1C) != 0;
    }

    private static string? Program(uint process)
    {
        var now = Environment.TickCount64;
        if (Programs.TryGetValue(process, out var known) && now - known.At < ProgramLifetime)
        {
            return known.Exe;
        }

        if (Programs.Count > 64)
        {
            Programs.Clear();
        }

        var exe = ClipboardFormats.ProcessImage(process) is { } path ? System.IO.Path.GetFileName(path) : null;
        Programs[process] = (exe, now);
        return exe;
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

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;

        public Point(int x, int y) => (X, Y) = (x, y);
    }

    /// <summary>GUITHREADINFO（64 位）：只用得上大小和标志。</summary>
    [StructLayout(LayoutKind.Sequential, Size = 72)]
    private struct GuiThreadInfo
    {
        public uint Size;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDevice
    {
        public ushort UsagePage;
        public ushort Usage;
        public uint Flags;
        public IntPtr Target;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial IntPtr SetWindowsHookExW(int hook, delegate* unmanaged[Stdcall]<int, IntPtr, IntPtr, IntPtr> callback, IntPtr module, uint threadId);

    [LibraryImport("user32.dll")]
    private static partial int UnhookWindowsHookEx(IntPtr hook);

    [LibraryImport("user32.dll")]
    private static partial IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

    [LibraryImport("user32.dll")]
    private static partial int GetMessageW(out Msg message, IntPtr hwnd, uint min, uint max);

    [LibraryImport("user32.dll")]
    private static partial IntPtr DispatchMessageW(in Msg message);

    [LibraryImport("user32.dll")]
    private static partial int PostThreadMessageW(uint threadId, uint message, IntPtr wParam, IntPtr lParam);

    [LibraryImport("user32.dll")]
    private static partial nuint SetTimer(IntPtr hwnd, nuint id, uint milliseconds, IntPtr callback);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial int RegisterRawInputDevices(RawInputDevice* devices, uint count, uint size);

    [LibraryImport("user32.dll")]
    private static partial IntPtr WindowFromPoint(Point point);

    [LibraryImport("user32.dll")]
    private static partial int GetClassNameW(IntPtr hwnd, char* name, int capacity);

    [LibraryImport("user32.dll")]
    private static partial int GetGUIThreadInfo(uint thread, GuiThreadInfo* info);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetAncestor(IntPtr hwnd, uint flags);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [LibraryImport("kernel32.dll")]
    private static partial uint GetCurrentThreadId();
}
