// 平滑滚动的判断和注入（插件，PLAN-v31 S1–S5、PLAN-v56；照 mac SmoothScroll/ScrollTap.swift 的行为，做法是 Windows 的）。两条线程：
// - 钩子线程（Shell/MouseHook 的那一条，和鼠标按键共用）：滚轮按纯函数（ScrollSmoothing）定吞不吞，吞的交给注入线程；鼠标按下只看一眼
//   「在滑吗」，在滑就投一个「停」，点击照常放行（mac 0.10.5 企业微信点卡片卡顿的教训：钩子里任何一点耽搁都会让每一下点击跟着晚）。
//   这里不发事件、不碰窗口、不算帧。
// - 注入线程（kitty-smooth-scroll-frames）：拿钩子投来的指令（滑一格、反向的一格、停），一帧帧（跟着拨滚轮的那块屏的垂直同步，ScreenPulse；
//   等不到时用高精度的可等待计时器按它的刷新率走，最多 240）用 SendInput 发滚轮，dwExtraInfo 带记号 'KTSC'。注入的事件回到钩子里带 LLMHF_INJECTED，原样放过，不会平滑两遍。
//   没在滑时它停在一个事件上等，不占 CPU。它出错退出了，钩子马上不再吞滚轮（没人发了），UI 线程重起一次（SmoothScrollHost）。
// - 投给谁（mac issue #50）：每格记下光标下的顶层窗口；光标还在那扇窗口上时帧走 SendInput（系统照常送到光标下，触控板风格的程序、
//   WinUI 也认）；滑着时光标挪到了别的窗口，剩下那段改成 PostMessage(WM_MOUSEWHEEL) 投回拨那一格时光标下的那个窗口，不跟着光标走
//   （老式 Win32、浏览器认投来的滚轮；不认的程序剩下那截就停了，也不会滚到别的窗口里去）。
// - 屏幕边上的滚轮（mac issue #71）：顶在设了动作的那条外沿上时这一格整格吞掉，投回 UI 线程调亮度 / 音量（SmoothScrollHost）；
//   状态屏开着时不认边、那一格照常走（mac 5e563b04 U11）。
// - 停用：**指针下面**那扇窗口的程序在名单里、是自带的虚拟机远程桌面、是前台的全屏游戏 / 放映（SHQueryUserNotificationState，注入线程最多
//   一秒查一次），或者这台电脑正被远程桌面连着（对面已经平滑过）时，不平滑、反向照旧（PLAN-v45 R245，mac issue #89）；我们自己的截图框选
//   和长截图（它们按一格一格的滚轮换层、按物理方向算）时一概原样放过。
// - 有菜单开着（前台程序在菜单里，或指针下面就是菜单、下拉列表）时不平滑、反向照旧：它们一格挪一项，几十个小步会跳过几十项；滑着时菜单
//   弹出来，剩下那截扔掉（PLAN-v74，mac 2026-12-25）。
// - 按住 Ctrl 平滑缩放（设置里选了才有，PLAN-v74，mac 2026-12-30 的 ⌘）：这一格吞掉，换成一小步一小步的滚轮——Ctrl 还真按着，程序收到的就是
//   「Ctrl + 一小格」，加起来正好一格。认零头的程序（地图、设计工具、看图、网页自己处理缩放的）连着变，按整格攒的（浏览器缩放整页）和原来一样
//   一档一档。mac 发的是触控板捏合；Windows 上注入触控板手势要 Windows 11 新加的接口、会和真的触控板抢，注入触摸会把指针藏起来，都没用。
//   松开 Ctrl 剩下那截不发（发出去就成滚动了；mac 能滑完）；挪到别的窗口从头来；自己的窗口照旧原样。
// - 修饰键：帧是注入的，程序读到的修饰键就是此刻按着的那几个，没有公开的办法去掉（mac 的帧能清空）。所以滑到一半按下 Ctrl 就停
//   （接着发就成缩放了）；按着 Alt / Win 滚快滚慢时补敲一下没人用的键，松开时不激活菜单栏、不弹开始菜单。
using System.Collections.Concurrent;
using System.Diagnostics;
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

    /// <summary>钩子线程读的那一份（UI 线程整份换；回调里只读一次）。Excluded：停用平滑的程序（exe 名）。</summary>
    internal sealed record State(ScrollSettings Settings, IReadOnlyList<string> Excluded, IReadOnlySet<ScreenEdge> Edges, IReadOnlyList<WorkArea> Displays);

    private enum CommandKind
    {
        Halt,
        Flip,
        Smooth,
        Zoom,
        GameCheck,
    }

    /// <summary>Front：那一格落在前台窗口上（全屏游戏只管前台那一扇）；Held：按着 Alt / Win 拨的；Shift：按着 Shift 拨的（左右滚）；Notches：几格（0 = 高分辨率滚轮）。</summary>
    private readonly record struct Command(
        CommandKind Kind, bool Horizontal = false, double Amount = 0, int X = 0, int Y = 0, uint Time = 0, bool Front = false, bool Held = false, bool Shift = false,
        int Notches = 0);

    private const uint WmMouseWheel = 0x020A;
    private const uint WmMouseHWheel = 0x020E;
    private const uint LlmhfInjected = 0x01;
    private const uint LlmhfLowerIlInjected = 0x02;

    private static volatile State _state = new(new ScrollSettings(), Array.Empty<string>(), new HashSet<ScreenEdge>(), Array.Empty<WorkArea>());
    private static volatile bool _running;
    private static volatile bool _sliding;
    private static volatile bool _game;
    private static volatile int _seen;
    private static Thread? _frameThread;
    private static readonly ConcurrentQueue<Command> Commands = new();
    private static readonly AutoResetEvent Wake = new(false);
    private static Microsoft.UI.Dispatching.DispatcherQueue? _queue;
    private static Action<ScreenEdge, int>? _edgeScrolled;
    private static Action? _failed;

    // 钩子线程自己的（只在那条线程上碰）
    private static WheelOrigin _origin;
    private static long _lastGameCheck;

    // 注入线程自己的（只在那条线程上碰）
    private static ScrollMotion _motion;
    private static WheelBounce _bounce;
    private static WheelFlicks _flicks;
    private static GlideMode _mode;
    private static bool _zooming;
    private static int _zoomNotches;
    private static double _frameSeconds = 1.0 / 60;
    private static IntPtr _monitor;
    private static long _monitorAt;
    private static long _lastTick;
    private static bool _clockLogged;
    private static long _lastGameQuery;
    private static long _lastTap;
    private static bool _shift;

    /// <summary>添加着、钩子装上了、正在听。</summary>
    public static bool IsRunning => _running;

    /// <summary>全屏游戏 / 放映在前台（UI 线程换前台时、注入线程最多一秒查一次）。</summary>
    public static bool FullScreenGame
    {
        get => _game;
        set => _game = value;
    }

    /// <summary>
    /// 在 UI 线程上调：要钩子、起注入线程。edgeScrolled 在 UI 线程上调（屏幕边上拨了一格：哪条边、调高 +1 / 调低 -1）。
    /// failed 也在 UI 线程上调：注入线程出错退出了，这时滚轮已经原样放过，要调用方 Stop 再决定起不起。钩子装不上返回 false。
    /// </summary>
    public static bool Start(State state, Action<ScreenEdge, int> edgeScrolled, Action failed)
    {
        if (_running)
        {
            return true;
        }

        _queue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        (_edgeScrolled, _failed) = (edgeScrolled, failed);
        _state = state;
        Commands.Clear();
        _seen = 0;
        if (!MouseHook.Want(MouseHook.Needs.Wheel, true))
        {
            Log.Warn("smooth-scroll.hook-failed");
            return false;
        }

        _running = true;
        _frameThread = new Thread(RunFrames) { IsBackground = true, Name = "kitty-smooth-scroll-frames", Priority = ThreadPriority.AboveNormal };
        _frameThread.Start();
        Log.Info("smooth-scroll.start");
        return true;
    }

    public static void Stop()
    {
        // 不看 _running：注入线程出错退出时它已经是 false，钩子那一份还没还
        if (_frameThread is null)
        {
            return;
        }

        MouseHook.Want(MouseHook.Needs.Wheel, false);
        _running = false;
        Wake.Set();
        _frameThread?.Join(TimeSpan.FromSeconds(2));
        _frameThread = null;
        _sliding = false;
        Log.Info("smooth-scroll.stop");
    }

    /// <summary>设置、停用名单、屏幕边上的滚轮变了（UI 线程整份换）。</summary>
    public static void Update(State state) => _state = state;

    /// <summary>此刻前台是不是全屏游戏 / 放映（D3D 独占全屏、演示模式；同 设置 › 快捷键 的全屏游戏）。</summary>
    public static bool QueryFullScreenGame() => SHQueryUserNotificationState(out var state) == 0 && HotKeyBlock.IsFullscreenGame(state);

    // ---- 钩子线程（MouseHook 调）

    /// <summary>触控板上有手指（精确式触控板的 Raw Input 来了一条）。</summary>
    internal static void Touched(uint time) => _origin.Touch(time);

    /// <summary>鼠标哪颗键按下了：停掉正在滑的那一段，点击照常往下送。插件没添加时也会调到：那时从来不在滑。</summary>
    internal static void Pressed()
    {
        if (_sliding)
        {
            Post(new Command(CommandKind.Halt));
        }
    }

    /// <summary>一个滚轮事件：吞不吞（吞的已经投给注入线程或 UI 线程）。</summary>
    internal static bool Swallows(bool horizontal, MouseHook.MsllHookStruct* info)
    {
        // 注入线程没在跑（出错退出了，等着重起）：吞了也没人发，原样放过，滚轮不能跟着失灵。
        // 注入的（我们自己的帧、别的程序发的）也原样放过：不平滑、不反向、不停
        if (!_running || (info->Flags & (LlmhfInjected | LlmhfLowerIlInjected)) != 0)
        {
            return false;
        }

        var delta = (int)(short)(info->MouseData >> 16);
        var wheel = new WheelInput(
            delta, horizontal, Alt: Down(0x12 /* VK_MENU */), Shift: Down(0x10 /* VK_SHIFT */), Control: Down(0x11 /* VK_CONTROL */),
            Win: Down(0x5B /* VK_LWIN */) || Down(0x5C /* VK_RWIN */), Touchpad: _origin.IsTouchpad(delta, info->Time));
        NoteFirst(wheel);
        // 截图框选、长截图在跑：它们一格一格地换层、自己认真滚轮，按物理方向算（读的是 UI 线程上的状态，差一两毫秒无妨）——整个放过、不反向；
        // 触控板的也整个放过
        if (wheel.Touchpad || ScreenshotSession.IsActive || ScrollingCapture.Active)
        {
            if (_sliding && ScrollSmoothing.Halts(wheel, WheelDecision.Pass))
            {
                Post(new Command(CommandKind.Halt));
            }

            return false;
        }

        var state = _state;
        var under = MouseHook.ProgramsAt(info->X, info->Y);
        var game = _game && under.IsFront;
        if (game && Environment.TickCount64 - _lastGameCheck > 1000)
        {
            // 全屏游戏退出了全屏、前台没换：注入线程再查一次
            _lastGameCheck = Environment.TickCount64;
            Post(new Command(CommandKind.GameCheck));
        }

        // 停用的程序只是不平滑，反向照旧（PLAN-v45 R245，mac issue #89）。我们自己的窗口照常平滑；这台电脑正被远程桌面连着时，
        // 送来的滚轮对面已经平滑过了；菜单、下拉列表开着时一格原样给它
        var excluded = GetSystemMetrics(0x1000 /* SM_REMOTESESSION */) != 0 || under.Menu || MouseHook.MenuIsOpen() ||
                       (!under.IsOurs && (ScrollSmoothing.IsExcluded(under.Inner, state.Excluded, game) ||
                                          ScrollSmoothing.IsExcluded(under.Outer, state.Excluded, game)));

        // 状态屏开着时屏幕边的滚轮不调档（PLAN-v45 R247，mac 5e563b04 U11：音量键会被状态屏的拦截吞掉、还算碰了一下）
        if (state.Edges.Count > 0 && !StatusScreenHost.Active && ScrollSmoothing.EdgeStep(wheel, excluded) is { } step &&
            ScrollSmoothing.EdgeAt(info->X, info->Y, state.Displays, state.Edges) is { } edge)
        {
            _queue?.TryEnqueue(() => _edgeScrolled?.Invoke(edge, step));
            return true;
        }

        var notches = wheel.Notched ? Math.Abs(delta) / ScrollSmoothing.Notch : 0;
        if (!under.IsOurs && ScrollSmoothing.ZoomStep(wheel, state.Settings, excluded) is { } zoom)
        {
            Post(new Command(CommandKind.Zoom, Amount: zoom, X: info->X, Y: info->Y, Time: info->Time, Front: under.IsFront, Notches: notches));
            return true;
        }

        var decision = ScrollSmoothing.Decide(wheel, state.Settings, excluded);
        if (_sliding && ScrollSmoothing.Halts(wheel, decision))
        {
            Post(new Command(CommandKind.Halt));
        }

        if (decision.Action == WheelAction.Pass)
        {
            return false;
        }

        Post(new Command(
            decision.Action == WheelAction.Flip ? CommandKind.Flip : CommandKind.Smooth, horizontal, decision.Amount, info->X, info->Y, info->Time,
            under.IsFront, wheel.Alt || wheel.Win, wheel.Shift, notches));
        return true;
    }

    /// <summary>
    /// 添加之后第一个整格的、第一个高分辨率滚轮的、第一个触控板的各记一行（真机核对各种设备发的 delta，REVIEW R137）：交给 UI 线程写日志，
    /// 不在钩子里碰文件。
    /// </summary>
    private static void NoteFirst(WheelInput wheel)
    {
        var kind = wheel.Touchpad ? 4 : wheel.Notched ? 1 : 2;
        if ((_seen & kind) != 0)
        {
            return;
        }

        _seen |= kind;
        _queue?.TryEnqueue(() => Log.Info(
            $"smooth-scroll.first-wheel from={(kind == 4 ? "touchpad" : kind == 1 ? "notched" : "hires")} delta={wheel.Delta} horizontal={wheel.Horizontal}"));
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
        _flicks = default;
        (_zooming, _zoomNotches, _clockLogged) = (false, 0, false);
        try
        {
            while (_running)
            {
                if (_motion.IsIdle)
                {
                    _sliding = false;
                    if (_zoomNotches > 0)
                    {
                        Log.Info($"smooth-scroll.zoom notches={_zoomNotches}");
                        _zoomNotches = 0;
                    }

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
            // 先不吞滚轮（Swallows 看这一个），再叫 UI 线程收拾
            _running = false;
            Log.Warn($"smooth-scroll.frames-failed {ex.GetType().Name}");
            _queue?.TryEnqueue(() => _failed?.Invoke());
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
                    if (_game && command.Front)
                    {
                        // 刚进全屏的游戏：滑着的停下，这一格丢掉，下一格起原样给它
                        _motion = default;
                        break;
                    }

                    if (!_bounce.Accept(command.Horizontal, command.Amount, command.Time / 1000.0))
                    {
                        // 抖的那一格也吞掉：交给系统的话它会按原样反着滚一下
                        break;
                    }

                    if (command.Held && Environment.TickCount64 - _lastTap > 200)
                    {
                        _lastTap = Environment.TickCount64;
                        Keyboard.TapUnassigned();
                    }

                    if (command.Shift != _shift || _zooming)
                    {
                        // 方向换了（按下、松开了 Shift）、刚才是缩放：上一段剩下的不和这一格加在一起
                        _motion = default;
                        (_shift, _zooming) = (command.Shift, false);
                    }

                    var settings = _state.Settings;
                    var target = TargetAt(command.X, command.Y);
                    var (dx, dy) = command.Horizontal ? (command.Amount, 0.0) : (0.0, command.Amount);
                    // 连着快拨越滚越远：高分辨率滚轮能自己转很久、按着滚快 / 滚慢的已经定了倍数，都不再加
                    var boost = settings.Accelerates && command.Notches > 0 && !command.Held
                        ? _flicks.Factor(dx, dy, command.Time / 1000.0, target, command.Notches)
                        : 1;
                    _mode = settings.ModeFor(command.Notches > 0);
                    Slide(command, dx * boost, dy * boost, target);
                    break;
                case CommandKind.Zoom:
                    CheckGame();
                    if (_game && command.Front)
                    {
                        _motion = default;
                        break;
                    }

                    if (!_bounce.Accept(false, command.Amount, command.Time / 1000.0))
                    {
                        break;
                    }

                    if (!_zooming)
                    {
                        // 滑着时按下 Ctrl 拨的：上一段滚动剩下的扔掉
                        _motion = default;
                        (_shift, _zooming) = (false, true);
                    }

                    // 缩放一直用经典曲线：柔和那条是按滚动的点数调的
                    _mode = GlideMode.Classic;
                    _zoomNotches += Math.Max(1, command.Notches);
                    Slide(command, 0, command.Amount, TargetAt(command.X, command.Y));
                    break;
                case CommandKind.GameCheck:
                    CheckGame();
                    break;
            }
        }
    }

    /// <summary>装进这一格；从停着开始滑的，第一帧当场放（拨下去马上动）。</summary>
    private static void Slide(Command command, double dx, double dy, ScrollTarget target)
    {
        _frameSeconds = FrameSecondsAt(command.X, command.Y);
        var wasIdle = _motion.IsIdle;
        _motion.Add(dx, dy, target);
        if (wasIdle)
        {
            _lastTick = Stopwatch.GetTimestamp() - (long)(_frameSeconds * Stopwatch.Frequency);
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
    }

    /// <summary>
    /// 多久一帧：跟着拨滚轮的那块屏的刷新率（ScrollSmoothing.FrameRate，mac 0.12.1 同）。同一块屏 10 秒内不重查——换了刷新率、醒来都跟得上，
    /// 不用听通知。这块屏的刷新信号也在这里跟上（ScreenPulse）；比 MaxFrameRate 还快的不跟。
    /// </summary>
    private static double FrameSecondsAt(int x, int y)
    {
        var monitor = MonitorFromPoint(new Point(x, y), 2 /* MONITOR_DEFAULTTONEAREST */);
        var now = Environment.TickCount64;
        if (monitor == _monitor && now - _monitorAt < 10_000)
        {
            return _frameSeconds;
        }

        (_monitor, _monitorAt) = (monitor, now);
        var info = new MonitorInfoEx { Size = (uint)sizeof(MonitorInfoEx) };
        var mode = new DevMode { Size = (ushort)sizeof(DevMode) };
        var known = GetMonitorInfoW(monitor, &info) != 0 && EnumDisplaySettingsW(&info.Device, 0xFFFFFFFF /* ENUM_CURRENT_SETTINGS */, &mode) != 0;
        ScreenPulse.Follow(known && mode.Frequency <= ScrollSmoothing.MaxFrameRate ? new string((char*)&info.Device) : null);
        return 1 / ScrollSmoothing.FrameRate(known ? mode.Frequency : 0);
    }

    private static void Tick()
    {
        if (Down(0x11 /* VK_CONTROL */) != _zooming || Down(0x10 /* VK_SHIFT */) != _shift || MouseHook.MenuIsOpen())
        {
            // 滑到一半按下 Ctrl：剩下那截不接着发（发出去就成缩放了；反过来缩放到一半松开，发出去就成滚动了）；按下、松开 Shift 同样停
            // （上下、左右是程序看此刻的 Shift 定的，会往另一边窜）；菜单弹出来了也停
            _motion = default;
            return;
        }

        var now = Stopwatch.GetTimestamp();
        var dt = (double)(now - _lastTick) / Stopwatch.Frequency;
        _lastTick = now;
        var (dx, dy) = _motion.Step(dt, _state.Settings.Tau, _mode, _frameSeconds);
        if (dy != 0)
        {
            Emit(false, dy);
        }

        if (dx != 0)
        {
            Emit(true, dx);
        }
    }

    /// <summary>
    /// 等到该发下一帧：跟着这块屏的垂直同步，刷新之后过三成帧长再发（mac ScrollClock 同）——自己计时的话和刷新错着走，每隔一阵有一帧没动、下一帧
    /// 动两份。信号没来（屏灭了、虚拟机、远程）由定时器接手，按这块屏的周期自己走；放多少一直按真实 dt 算，两种来回换也不会累积。
    /// </summary>
    private static void WaitFrame(IntPtr timer)
    {
        bool followed;
        do
        {
            followed = ScreenPulse.Wait(TimeSpan.FromSeconds(ScrollSmoothing.PulseTimeout(_frameSeconds)));
        }
        while (followed && ScrollSmoothing.SkipsPulse(SinceTick(), _frameSeconds));

        if (!_clockLogged)
        {
            _clockLogged = true;
            Log.Info($"smooth-scroll.clock vsync={followed} hz={1 / _frameSeconds:F0}");
        }

        // 用定时器走时，发这一帧用掉的时间扣掉，免得一帧比一帧晚
        Pause(timer, followed ? _frameSeconds * ScrollSmoothing.DeliveryPhase : Math.Clamp(_frameSeconds - SinceTick(), 0.0005, _frameSeconds));
    }

    /// <summary>离上一帧多少秒。</summary>
    private static double SinceTick() => (double)(Stopwatch.GetTimestamp() - _lastTick) / Stopwatch.Frequency;

    private static void Pause(IntPtr timer, double seconds)
    {
        if (timer == IntPtr.Zero)
        {
            Thread.Sleep(8);
            return;
        }

        // 负的是相对时间，100 ns 为单位
        var due = -(long)(seconds * 10_000_000);
        if (SetWaitableTimer(timer, &due, 0, IntPtr.Zero, IntPtr.Zero, 0) != 0)
        {
            WaitForSingleObject(timer, 100);
        }
        else
        {
            Thread.Sleep(8);
        }
    }

    /// <summary>拨那一格时光标下的窗口（最里面那一层和它的顶层窗口）。</summary>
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
            if (root != target.Root && _zooming)
            {
                // 缩放到一半挪到别的窗口上：剩下的不要（投回去的话按着的 Ctrl 不一定认）
                _motion = default;
                return;
            }

            if (root != target.Root && target.Window != 0)
            {
                // wParam：高 16 位 delta、低 16 位按着的键（只可能是 Shift：按着 Ctrl 的不平滑，这里没有 Alt、Win 的位）；lParam：屏幕坐标
                var keys = Down(0x10) ? 0x0004u /* MK_SHIFT */ : 0u;
                var wParam = (nint)(((uint)(short)Math.Clamp(units, short.MinValue, short.MaxValue) << 16) | keys);
                var lParam = (nint)(((uint)(ushort)(short)target.Y << 16) | (ushort)(short)target.X);
                PostMessageW(target.Window, horizontal ? WmMouseHWheel : WmMouseWheel, wParam, lParam);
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
        if (PInvoke.SendInput(1, &input, Marshal.SizeOf<INPUT>()) == 0)
        {
            // 发不出去了（切到了锁屏、管理员授权那个桌面）：剩下的不攒着，回来时不再接着滚
            _motion = default;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;

        public Point(int x, int y) => (X, Y) = (x, y);
    }

    /// <summary>MONITORINFOEXW：只用得上大小和设备名（32 个字，从 Device 起）。</summary>
    [StructLayout(LayoutKind.Explicit, Size = 104)]
    private struct MonitorInfoEx
    {
        [FieldOffset(0)]
        public uint Size;

        [FieldOffset(40)]
        public ushort Device;
    }

    /// <summary>DEVMODEW：只用得上大小和刷新率。</summary>
    [StructLayout(LayoutKind.Explicit, Size = 220)]
    private struct DevMode
    {
        [FieldOffset(68)]
        public ushort Size;

        [FieldOffset(184)]
        public uint Frequency;
    }

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int index);

    [LibraryImport("user32.dll")]
    private static partial IntPtr MonitorFromPoint(Point point, uint flags);

    [LibraryImport("user32.dll")]
    private static partial int GetMonitorInfoW(IntPtr monitor, MonitorInfoEx* info);

    [LibraryImport("user32.dll")]
    private static partial int EnumDisplaySettingsW(ushort* device, uint mode, DevMode* settings);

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
