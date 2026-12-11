// 平滑滚动的钩子和注入（插件，PLAN-v31 S1–S5；照 mac SmoothScroll/ScrollTap.swift 的行为，做法是 Windows 的）。两条线程：
// - 钩子线程（kitty-smooth-scroll-hook）：只有一个 WH_MOUSE_LL 低级鼠标钩子和它的消息循环。系统把**每一个**鼠标事件（挪动、点击、
//   滚轮）都先交给它、等它回话才往下送，所以回调里只做最少的事：滚轮按纯函数（ScrollSmoothing）定吞不吞，吞的交给注入线程；
//   鼠标按下只听不拦——看一眼「在滑吗」，在滑就投一个「停」，立刻放行（mac 0.10.5 企业微信点卡片卡顿的教训：拦截里任何一点耽搁
//   都会让每一下点击跟着晚）；挪动直接放行。这条线程不发事件、不碰窗口、不算帧，永远空着等下一个事件——回调超时系统会把钩子摘掉
//   （LowLevelHooksTimeout），醒来、解锁时 SmoothScrollHost 让它重装一个（先装新的再摘旧的，同状态屏的 InputBlock）。
// - 注入线程（kitty-smooth-scroll-frames）：拿钩子投来的指令（滑一格、反向的一格、停），一帧帧（约 120 帧 / 秒，高精度的可等待计时器）
//   用 SendInput 发滚轮，dwExtraInfo 带记号 'KTSC'。注入的事件回到钩子里带 LLMHF_INJECTED，原样放过（Decide 第一条），不会平滑两遍。
//   没在滑时它停在一个事件上等，不占 CPU。
// - 投给谁（mac issue #50）：每格记下光标下的顶层窗口；光标还在那扇窗口上时帧走 SendInput（系统照常送到光标下，触控板风格的程序、
//   WinUI 也认）；滑着时光标挪到了别的窗口，剩下那段改成 PostMessage(WM_MOUSEWHEEL) 投回拨那一格时光标下的那个窗口，不跟着光标走
//   （老式 Win32、浏览器认投来的滚轮；不认的程序剩下那截就停了，也不会滚到别的窗口里去）。
// - 屏幕边上的滚轮（mac issue #71）：顶在设了动作的那条外沿上时这一格整格吞掉，投回 UI 线程调亮度 / 音量（SmoothScrollHost）；
//   状态屏开着时不认边、那一格照常走（mac 5e563b04 U11）。
// - 停用：前台程序在名单里、自带的虚拟机远程桌面、全屏游戏 / 放映（SHQueryUserNotificationState，注入线程最多一秒查一次）时
//   不平滑、反向照旧（PLAN-v45 R245，mac issue #89）；我们自己的截图框选和长截图（它们按一格一格的滚轮换层、按物理方向算）时一概原样放过。
// 以管理员身份运行的程序在前台时，系统不把它的输入交给普通程序的低级钩子（UIPI）：那里照系统原样，设置页写明。
// ponytail: 帧率固定 120 帧 / 秒，不跟屏幕刷新对齐；高刷屏上看出顿挫再按 DwmGetCompositionTimingInfo 取刷新率。
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace KittyTools;

internal static unsafe partial class ScrollHook
{
    /// <summary>我们发出去的帧的 dwExtraInfo（'KTSC'，同 mac ownMarker）。</summary>
    public const nuint Marker = 0x4B545343;

    /// <summary>钩子线程读的那一份（UI 线程整份换；回调里只读一次）。</summary>
    internal sealed record State(ScrollSettings Settings, bool Excluded, IReadOnlySet<ScreenEdge> Edges, IReadOnlyList<WorkArea> Displays);

    private enum CommandKind
    {
        Halt,
        Flip,
        Smooth,
        GameCheck,
    }

    private readonly record struct Command(CommandKind Kind, bool Horizontal = false, double Amount = 0, int X = 0, int Y = 0, uint Time = 0);

    private const int WhMouseLowLevel = 14;
    private const int WmLButtonDown = 0x0201;
    private const int WmRButtonDown = 0x0204;
    private const int WmMButtonDown = 0x0207;
    private const int WmMouseWheel = 0x020A;
    private const int WmXButtonDown = 0x020B;
    private const int WmMouseHWheel = 0x020E;
    private const uint LlmhfInjected = 0x01;
    private const uint LlmhfLowerIlInjected = 0x02;
    private const uint WmRefresh = 0x8001; // 钩子线程上的自定义消息：换一个新钩子
    private const uint WmQuit = 0x0012;
    private const double FrameSeconds = 1.0 / 120;

    private static volatile State _state = new(new ScrollSettings(), false, new HashSet<ScreenEdge>(), Array.Empty<WorkArea>());
    private static volatile bool _running;
    private static volatile bool _sliding;
    private static volatile bool _game;
    private static volatile int _seen;
    private static long _lastGameCheck;
    private static IntPtr _hook;
    private static uint _hookThreadId;
    private static Thread? _hookThread;
    private static Thread? _frameThread;
    private static readonly ConcurrentQueue<Command> Commands = new();
    private static readonly AutoResetEvent Wake = new(false);
    private static readonly ManualResetEventSlim Ready = new();
    private static Microsoft.UI.Dispatching.DispatcherQueue? _queue;
    private static Action<ScreenEdge, int>? _edgeScrolled;

    // 注入线程自己的（只在那条线程上碰）
    private static ScrollMotion _motion;
    private static WheelBounce _bounce;
    private static long _lastTick;
    private static long _lastGameQuery;

    /// <summary>钩子装上了、正在听。</summary>
    public static bool IsRunning => _running;

    /// <summary>全屏游戏 / 放映在前台（UI 线程换前台时、注入线程最多一秒查一次）。</summary>
    public static bool FullScreenGame
    {
        get => _game;
        set => _game = value;
    }

    /// <summary>
    /// 在 UI 线程上调：起两条线程、装钩子。edgeScrolled 在 UI 线程上调（屏幕边上拨了一格：哪条边、调高 +1 / 调低 -1）。
    /// 钩子装不上返回 false（线程都收掉）。
    /// </summary>
    public static bool Start(State state, Action<ScreenEdge, int> edgeScrolled)
    {
        if (_running)
        {
            return true;
        }

        _queue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        _edgeScrolled = edgeScrolled;
        _state = state;
        Commands.Clear();
        _seen = 0;
        _running = true;
        Ready.Reset();
        _hookThread = new Thread(RunHook) { IsBackground = true, Name = "kitty-smooth-scroll-hook", Priority = ThreadPriority.Highest };
        _hookThread.Start();
        Ready.Wait(TimeSpan.FromSeconds(2));
        if (_hook == IntPtr.Zero)
        {
            Log.Warn("smooth-scroll.hook-failed");
            Stop();
            return false;
        }

        _frameThread = new Thread(RunFrames) { IsBackground = true, Name = "kitty-smooth-scroll-frames", Priority = ThreadPriority.AboveNormal };
        _frameThread.Start();
        Log.Info("smooth-scroll.start");
        return true;
    }

    public static void Stop()
    {
        if (!_running && _hookThread is null)
        {
            return;
        }

        _running = false;
        if (_hookThreadId != 0)
        {
            PostThreadMessageW(_hookThreadId, WmQuit, IntPtr.Zero, IntPtr.Zero);
        }

        Wake.Set();
        _hookThread?.Join(TimeSpan.FromSeconds(2));
        _frameThread?.Join(TimeSpan.FromSeconds(2));
        _hookThread = null;
        _frameThread = null;
        _hookThreadId = 0;
        _sliding = false;
        Log.Info("smooth-scroll.stop");
    }

    /// <summary>设置、前台停没停用、屏幕边上的滚轮变了（UI 线程整份换）。</summary>
    public static void Update(State state) => _state = state;

    /// <summary>醒来、解锁时：换一个新钩子（系统万一因为超时摘掉了旧的，不会通知）。</summary>
    public static void Refresh()
    {
        if (_running && _hookThreadId != 0)
        {
            PostThreadMessageW(_hookThreadId, WmRefresh, IntPtr.Zero, IntPtr.Zero);
        }
    }

    /// <summary>此刻前台是不是全屏游戏 / 放映（D3D 独占全屏、演示模式；同 设置 › 快捷键 的全屏游戏）。</summary>
    public static bool QueryFullScreenGame() => SHQueryUserNotificationState(out var state) == 0 && HotKeyBlock.IsFullscreenGame(state);

    // ---- 钩子线程

    private static void RunHook()
    {
        _hookThreadId = GetCurrentThreadId();
        _hook = SetWindowsHookExW(WhMouseLowLevel, &MouseProc, IntPtr.Zero, 0);
        Ready.Set();
        if (_hook == IntPtr.Zero)
        {
            return;
        }

        while (_running && GetMessageW(out var message, IntPtr.Zero, 0, 0) > 0)
        {
            if (message.Message == WmRefresh)
            {
                var fresh = SetWindowsHookExW(WhMouseLowLevel, &MouseProc, IntPtr.Zero, 0);
                if (fresh != IntPtr.Zero)
                {
                    UnhookWindowsHookEx(_hook);
                    _hook = fresh;
                }
            }
        }

        UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static IntPtr MouseProc(int code, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (code >= 0)
            {
                var message = (int)wParam;
                if (message is WmMouseWheel or WmMouseHWheel)
                {
                    if (Swallows(message == WmMouseHWheel, (MsllHookStruct*)lParam))
                    {
                        return 1;
                    }
                }
                else if (_sliding && message is WmLButtonDown or WmRButtonDown or WmMButtonDown or WmXButtonDown)
                {
                    // 只听：点一下停掉正在滑的那一段，点击照常往下送
                    Post(new Command(CommandKind.Halt));
                }
            }
        }
        catch
        {
            // 钩子回调里不能抛。
        }

        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    /// <summary>一个滚轮事件：吞不吞（吞的已经投给注入线程或 UI 线程）。</summary>
    private static bool Swallows(bool horizontal, MsllHookStruct* info)
    {
        // 注入的（我们自己的帧、别的程序发的）原样放过：不平滑、不反向、不停
        if ((info->Flags & (LlmhfInjected | LlmhfLowerIlInjected)) != 0)
        {
            return false;
        }

        var state = _state;
        var notched = (short)(info->MouseData >> 16) is var raw && raw != 0 && raw % ScrollSmoothing.Notch == 0;
        if ((_seen & (notched ? 1 : 2)) == 0)
        {
            // 起来后第一个一格一格的、第一个不是的各记一行（真机核对触控板发的 delta，REVIEW R137）：交给 UI 线程写日志，不在钩子里碰文件
            _seen |= notched ? 1 : 2;
            var delta = (int)raw;
            _queue?.TryEnqueue(() => Log.Info($"smooth-scroll.first-wheel notched={notched} delta={delta} horizontal={horizontal}"));
        }

        var wheel = new WheelInput(
            (short)(info->MouseData >> 16), horizontal,
            Alt: Down(0x12 /* VK_MENU */), Shift: Down(0x10 /* VK_SHIFT */), Control: Down(0x11 /* VK_CONTROL */));
        // 截图框选、长截图在跑：它们一格一格地换层、自己认真滚轮，按物理方向算（读的是 UI 线程上的状态，差一两毫秒无妨）——整个放过、不反向；
        // 停用的程序（名单、自带的、全屏游戏）只是不平滑，反向照旧（PLAN-v45 R245，mac issue #89）
        var ours = ScreenshotSession.IsActive || ScrollingCapture.Active;
        var excluded = state.Excluded || _game || ours;
        if (_game && Environment.TickCount64 - Interlocked.Read(ref _lastGameCheck) > 1000)
        {
            // 全屏游戏退出了全屏、前台没换：注入线程再查一次
            Interlocked.Exchange(ref _lastGameCheck, Environment.TickCount64);
            Post(new Command(CommandKind.GameCheck));
        }

        // 状态屏开着时屏幕边的滚轮不调档（PLAN-v45 R247，mac 5e563b04 U11：音量键会被状态屏的拦截吞掉、还算碰了一下）
        if (state.Edges.Count > 0 && !StatusScreenHost.Active && ScrollSmoothing.EdgeStep(wheel, excluded) is { } step &&
            ScrollSmoothing.EdgeAt(info->X, info->Y, state.Displays, state.Edges) is { } edge)
        {
            _queue?.TryEnqueue(() => _edgeScrolled?.Invoke(edge, step));
            return true;
        }

        var decision = ours ? WheelDecision.Pass : ScrollSmoothing.Decide(wheel, state.Settings, excluded);
        if (_sliding && ScrollSmoothing.Halts(wheel, decision))
        {
            Post(new Command(CommandKind.Halt));
        }

        if (decision.Action == WheelAction.Pass)
        {
            return false;
        }

        Post(new Command(decision.Action == WheelAction.Flip ? CommandKind.Flip : CommandKind.Smooth, horizontal, decision.Amount, info->X, info->Y, info->Time));
        return true;
    }

    private static bool Down(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

    private static void Post(Command command)
    {
        Commands.Enqueue(command);
        Wake.Set();
    }

    // ---- 注入线程

    private static void RunFrames()
    {
        // 高精度的可等待计时器（Windows 10 1803 起）；建不起来退回普通的（约 15.6 ms 一跳，帧稀一点）
        var timer = CreateWaitableTimerExW(IntPtr.Zero, IntPtr.Zero, 0x2 /* CREATE_WAITABLE_TIMER_HIGH_RESOLUTION */, 0x1F0003 /* TIMER_ALL_ACCESS */);
        if (timer == IntPtr.Zero)
        {
            timer = CreateWaitableTimerExW(IntPtr.Zero, IntPtr.Zero, 0, 0x1F0003);
        }

        _motion = default;
        _bounce = default;
        try
        {
            while (_running)
            {
                if (_motion.IsIdle)
                {
                    _sliding = false;
                    Wake.WaitOne();
                }

                Drain();
                if (!_running || _motion.IsIdle)
                {
                    continue;
                }

                _sliding = true;
                Tick();
                WaitFrame(timer);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"smooth-scroll.frames-failed {ex.GetType().Name}");
        }
        finally
        {
            _sliding = false;
            _motion = default;
            if (timer != IntPtr.Zero)
            {
                CloseHandle(timer);
            }
        }
    }

    private static void Drain()
    {
        while (Commands.TryDequeue(out var command))
        {
            switch (command.Kind)
            {
                case CommandKind.Halt:
                    _motion = default;
                    break;
                case CommandKind.Flip:
                    // 反过来的那一格当场发掉（不平滑）；滑着的那一段先停（Halts）
                    SendWheel(command.Horizontal, (int)command.Amount);
                    break;
                case CommandKind.Smooth:
                    CheckGame();
                    if (_game || !_bounce.Accept(command.Horizontal, command.Amount, command.Time / 1000.0))
                    {
                        // 抖的那一格也吞掉：交给系统的话它会按原样反着滚一下
                        break;
                    }

                    var wasIdle = _motion.IsIdle;
                    _motion.Add(command.Horizontal ? command.Amount : 0, command.Horizontal ? 0 : command.Amount, TargetAt(command.X, command.Y));
                    if (wasIdle)
                    {
                        // 从停着开始滑：这一帧当场放（拨下去马上动）
                        _lastTick = Stopwatch.GetTimestamp() - (long)(FrameSeconds * Stopwatch.Frequency);
                    }

                    break;
                case CommandKind.GameCheck:
                    CheckGame();
                    break;
            }
        }
    }

    /// <summary>最多一秒查一次全屏游戏（进了全屏、出了全屏而前台没换时跟上）。</summary>
    private static void CheckGame()
    {
        var now = Environment.TickCount64;
        if (now - _lastGameQuery < 1000)
        {
            return;
        }

        _lastGameQuery = now;
        _game = QueryFullScreenGame();
        if (_game)
        {
            _motion = default;
        }
    }

    private static void Tick()
    {
        var now = Stopwatch.GetTimestamp();
        var dt = (double)(now - _lastTick) / Stopwatch.Frequency;
        _lastTick = now;
        var (dx, dy) = _motion.Step(dt, _state.Settings.Tau);
        if (dy != 0)
        {
            Emit(false, dy);
        }

        if (dx != 0)
        {
            Emit(true, dx);
        }
    }

    private static void WaitFrame(IntPtr timer)
    {
        if (timer == IntPtr.Zero)
        {
            Thread.Sleep(8);
            return;
        }

        var due = -(long)(FrameSeconds * 10_000_000); // 相对时间，100 ns 为单位
        if (SetWaitableTimer(timer, &due, 0, IntPtr.Zero, IntPtr.Zero, 0) != 0)
        {
            WaitForSingleObject(timer, 100);
        }
        else
        {
            Thread.Sleep(8);
        }
    }

    /// <summary>拨那一格时光标下的窗口（最里面那一层和它的顶层窗口）。WindowFromPoint 可能等那个程序回话：在这条线程上，不碍着钩子。</summary>
    private static ScrollTarget TargetAt(int x, int y)
    {
        var window = WindowFromPoint(new Point(x, y));
        return new ScrollTarget(window == IntPtr.Zero ? IntPtr.Zero : GetAncestor(window, 2 /* GA_ROOT */), window, x, y);
    }

    /// <summary>发一帧：光标还在那扇窗口上走 SendInput；挪走了投回原来的窗口（mac issue #50）。</summary>
    private static void Emit(bool horizontal, int units)
    {
        var target = _motion.Target;
        if (target.Root != 0 && GetCursorPos(out var cursor) != 0)
        {
            var under = WindowFromPoint(cursor);
            var root = under == IntPtr.Zero ? IntPtr.Zero : GetAncestor(under, 2);
            if (root != target.Root && target.Window != 0)
            {
                // wParam：高 16 位 delta、低 16 位按着的键（只可能是 Shift：Ctrl、Alt 按着的不平滑）；lParam：屏幕坐标
                var keys = Down(0x10) ? 0x0004u /* MK_SHIFT */ : 0u;
                var wParam = (nint)(((uint)(short)Math.Clamp(units, short.MinValue, short.MaxValue) << 16) | keys);
                var lParam = (nint)(((uint)(ushort)(short)target.Y << 16) | (ushort)(short)target.X);
                PostMessageW(target.Window, (uint)(horizontal ? WmMouseHWheel : WmMouseWheel), wParam, lParam);
                return;
            }
        }

        SendWheel(horizontal, units);
    }

    private static void SendWheel(bool horizontal, int units)
    {
        var input = new INPUT { type = INPUT_TYPE.INPUT_MOUSE };
        input.Anonymous.mi = new MOUSEINPUT
        {
            mouseData = unchecked((uint)units),
            dwFlags = horizontal ? MOUSE_EVENT_FLAGS.MOUSEEVENTF_HWHEEL : MOUSE_EVENT_FLAGS.MOUSEEVENTF_WHEEL,
            dwExtraInfo = Marker,
        };
        PInvoke.SendInput(1, &input, Marshal.SizeOf<INPUT>());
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

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial IntPtr SetWindowsHookExW(int hook, delegate* unmanaged[Stdcall]<int, IntPtr, IntPtr, IntPtr> callback, IntPtr module, uint threadId);

    [LibraryImport("user32.dll")]
    private static partial int UnhookWindowsHookEx(IntPtr hook);

    [LibraryImport("user32.dll")]
    private static partial IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

    [LibraryImport("user32.dll")]
    private static partial int GetMessageW(out Msg message, IntPtr hwnd, uint min, uint max);

    [LibraryImport("user32.dll")]
    private static partial int PostThreadMessageW(uint threadId, uint message, IntPtr wParam, IntPtr lParam);

    [LibraryImport("user32.dll")]
    private static partial int PostMessageW(IntPtr hwnd, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int virtualKey);

    [LibraryImport("user32.dll")]
    private static partial int GetCursorPos(out Point point);

    [LibraryImport("user32.dll")]
    private static partial IntPtr WindowFromPoint(Point point);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetAncestor(IntPtr hwnd, uint flags);

    [LibraryImport("kernel32.dll")]
    private static partial uint GetCurrentThreadId();

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr CreateWaitableTimerExW(IntPtr attributes, IntPtr name, uint flags, uint access);

    [LibraryImport("kernel32.dll")]
    private static partial int SetWaitableTimer(IntPtr timer, long* dueTime, int period, IntPtr completion, IntPtr argument, int resume);

    [LibraryImport("kernel32.dll")]
    private static partial uint WaitForSingleObject(IntPtr handle, uint milliseconds);

    [LibraryImport("kernel32.dll")]
    private static partial int CloseHandle(IntPtr handle);

    [LibraryImport("shell32.dll")]
    private static partial int SHQueryUserNotificationState(out int state);
}
