// 用 Win+V 打开剪贴板（issue #66；设置 › 剪贴板「用 Win+V 打开剪贴板」，默认关，Windows 独有）。
// Win+V 归系统自带的剪贴板历史，RegisterHotKey 注册不上，只能用 WH_KEYBOARD_LL 低级钩子在系统之前把这一下吞掉；哪一下吞看 Core 的 WinVKey。
// 吞了 V 之后敲一下没分配的 vkE8（Keyboard.TapUnassigned）：不然松开 Win 时系统当成「单按了 Win」弹开始菜单。
// 起停由 HotKeyManager 管（同连按两下的监听）：设置开着、剪贴板功能开着、前台不在停用名单里、没在截图 / 录快捷键时才装着
// （状态屏期间热键不注销、钩子也还装着，键盘由排在前面的 InputBlock 吞掉，Win+V 按了也不做事）。
// 钩子跑在单独线程的消息循环上（同 EscapeKeyWatch），回调只算一下、往 UI 线程投动作，UI 线程忙时不会因为超时被系统摘掉。
// 管理员身份运行的窗口在前台时，低级钩子收不到它的按键（UIPI），Win+V 还是系统的（设置那一行的 ⓘ 写着）。
// 每次重注册热键（RegisterAll 先 UnregisterAll：截图结束、改快捷键、导入设置……）钩子都会关掉重装一遍，几毫秒。
// 0.6.0 真机反馈「第二下 Win+V 弹的是系统的，有时第一下就是」：低级钩子后装的先调，输入法这类后来装上的钩子排到我们前面，
// 把 V 吞了自己处理或者再发一遍；系统摘掉超时的钩子也不通知。所以换新钩子（先装新的再摘旧的，同平滑滚动）：
// Win 刚按下时换一个，等按到 V 我们排在最前面；前台一换、醒来、解锁也换一个，被摘掉了也能装回来（状态屏开着时不换，见 Refresh）。
// 别的程序再发出来的 V 照样认（WinVKey）。
// 每按一次 Win+V 记一行 winv.press（吞没吞、是不是注入的、还按着别的修饰键没有），只在按着 Win 时记，不记打字。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static unsafe class WinVHook
{
    private const int WhKeyboardLowLevel = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;
    private const uint WmQuit = 0x0012;
    /// <summary>投给钩子线程自己：敲 vkE8（不在钩子回调里发键）。</summary>
    private const uint WmTapMask = 0x8001; // WM_APP + 1
    /// <summary>投给钩子线程自己：换一个新钩子（排到低级钩子最前面；被系统摘了也装回来）。</summary>
    private const uint WmRefresh = 0x8002; // WM_APP + 2
    private const uint LlkhfInjected = 0x10;
    private const uint VkLeftWin = 0x5B;
    private const uint VkRightWin = 0x5C;

    private static IntPtr _hook;
    private static uint _threadId;
    private static Thread? _thread;
    private static volatile bool _running;
    private static WinVKey _keys = new();
    private static Action? _pressed;
    private static Microsoft.UI.Dispatching.DispatcherQueue? _queue;
    private static readonly ManualResetEventSlim Ready = new();

    /// <summary>在 UI 线程上调：on = 该不该装着；之后每按一次 Win+V，pressed 在 UI 线程上跑一次。</summary>
    public static void Set(bool on, Action pressed)
    {
        _pressed = pressed;
        if (on == _running)
        {
            return;
        }

        if (on)
        {
            Start();
        }
        else
        {
            Stop();
        }
    }

    /// <summary>醒来、解锁、前台换了（UI 线程）：换一个新钩子。</summary>
    public static void Refresh()
    {
        // 状态屏开着时不换：热键这期间不注销、钩子还装着，换了就排到状态屏的拦截（InputBlock）前面去了——全 App 只该它吞键盘。
        // 它比我们后装、每分钟自己换一次，一直在最前面；Win 按下那条路同样不换（KeyboardProc）
        if (_running && _threadId != 0 && !StatusScreenHost.Active)
        {
            PostThreadMessageW(_threadId, WmRefresh, IntPtr.Zero, IntPtr.Zero);
        }
    }

    private static void Start()
    {
        _queue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        _keys = new WinVKey();
        _running = true;
        Ready.Reset();
        // 回调在每一下按键的路上（全系统的），线程优先级拉高免得拖慢打字（同平滑滚动的钩子线程）
        _thread = new Thread(Run) { IsBackground = true, Name = "kitty-winv-hook", Priority = ThreadPriority.Highest };
        _thread.Start();
        // 等钩子线程拿到自己的线程号：紧接着 Stop 时 WM_QUIT 才发得到。
        Ready.Wait(TimeSpan.FromSeconds(1));
        if (_running)
        {
            HotKeyBlocker.ForegroundChanged -= OnForegroundChanged;
            HotKeyBlocker.ForegroundChanged += OnForegroundChanged;
            Log.Info("winv.hook-on");
        }
    }

    private static void OnForegroundChanged(IntPtr hwnd) => Refresh();

    private static void Stop()
    {
        HotKeyBlocker.ForegroundChanged -= OnForegroundChanged;
        _running = false;
        if (_threadId != 0)
        {
            PostThreadMessageW(_threadId, WmQuit, IntPtr.Zero, IntPtr.Zero);
        }

        _thread?.Join(TimeSpan.FromSeconds(2));
        _thread = null;
        _threadId = 0;
        Log.Info("winv.hook-off");
    }

    private static void Run()
    {
        _threadId = GetCurrentThreadId();
        _hook = SetWindowsHookExW(WhKeyboardLowLevel, &KeyboardProc, IntPtr.Zero, 0);
        if (_hook == IntPtr.Zero)
        {
            // 装不上就当没开：下次 Set(true)（设置一改、截图结束这些重注册的时候）再试。
            Log.Warn($"winv.hook-failed {Marshal.GetLastPInvokeError()}");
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
            var info = (KbdllHookStruct*)lParam;
            var message = (int)wParam;
            var down = message is WmKeyDown or WmSysKeyDown;
            var key = info->VirtualKey;
            // 回调时这一下的键的异步状态还没更新：按下时它还是「没按着」= 刚按下，不是按住的自动重复
            if (code >= 0 && _running && down && key is VkLeftWin or VkRightWin && !IsDown((int)key))
            {
                // 状态屏开着时不换（同 Refresh；这里只读一个布尔，晚一点看到也无妨）
                if (!StatusScreenHost.Active)
                {
                    PostThreadMessageW(_threadId, WmRefresh, IntPtr.Zero, IntPtr.Zero);
                }
            }
            else if (code >= 0 && _running && key == WinVKey.VkV && (down || message is WmKeyUp or WmSysKeyUp))
            {
                var injected = (info->Flags & LlkhfInjected) != 0;
                var winDown = IsDown((int)VkLeftWin) || IsDown((int)VkRightWin);
                var others = IsDown(0x10) || IsDown(0x11) || IsDown(0x12); // Shift / Ctrl / Alt
                var firstDown = down && !IsDown((int)key);
                var (swallow, fire) = _keys.Feed(key, down, (nuint)info->ExtraInfo == Keyboard.OwnMarker, winDown, others);
                if (fire)
                {
                    PostThreadMessageW(_threadId, WmTapMask, IntPtr.Zero, IntPtr.Zero);
                    if (_pressed is { } callback)
                    {
                        _queue?.TryEnqueue(() => callback());
                    }
                }

                // 吞掉的自动重复不记（吞了的键系统不更新它的异步状态，看着每下都像刚按下）
                if (firstDown && winDown && (fire || !swallow))
                {
                    // 日志在 UI 线程上写（回调里不碰文件锁）
                    _queue?.TryEnqueue(() => Log.Info($"winv.press fire={fire} swallow={swallow} injected={injected} mods={others}"));
                }

                if (swallow)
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
