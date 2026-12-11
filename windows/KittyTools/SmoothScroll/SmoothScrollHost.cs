// 平滑滚动（插件，PLAN-v31，照 mac SmoothScroll/SmoothScroll.swift）的 UI 线程这一半：跟着插件添没添加起停钩子（ScrollHook），把设置、
// 「前台程序停没停用」、屏幕边上的滚轮（哪几条边、各块屏在哪）整份写给钩子线程。
// - 起停只有 Apply 一个口子：启动时、功能开关变了时（ShellRuntime）调；设置一变（SettingsService.Changed）、换前台（SetWinEventHook，
//   进程外回调、不轮询）、接拔屏幕（WM_DISPLAYCHANGE）时只重写那一份。插件移除 = 钩子摘掉、两条线程退出。
// - 不要授权（低级钩子普通程序就能装）；装不上（极少见）记成 Failed，设置页橙字。醒来、解锁时让钩子线程换一个新钩子
//   （回调超时被系统摘掉的话不会通知）。
// - 屏幕边上的滚轮（mac issue #71）：钩子认出一格就投回这里，音量发系统的音量键（同启动器 volup，出系统的音量浮窗），
//   亮度调指针下那块屏（Brightness，调完底部轻提示写百分比）。这台电脑一块能调亮度的屏都没有时，「亮度」那一档当关（不吞滚轮）。
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static unsafe partial class SmoothScrollHost
{
    public enum HookStatus
    {
        Off,
        Running,
        Failed,
    }

    private static IntPtr _foregroundHook;
    private static bool _hooked;
    private static string? _frontExe;
    private static bool _frontOurs;
    private static DispatcherQueueTimer? _brightnessHide;

    public static HookStatus Status { get; private set; }

    /// <summary>状态变了（设置页的橙字跟着换）。</summary>
    public static event Action? Changed;

    /// <summary>照插件开关起 / 停（启动时、功能开关变了时）：没变不动。</summary>
    public static void Apply()
    {
        var added = Features.IsOn(Feature.SmoothScroll);
        if (!added)
        {
            Stop();
            return;
        }

        if (ScrollHook.IsRunning)
        {
            Push();
            return;
        }

        if (!_hooked)
        {
            _hooked = true;
            SettingsService.Changed += Push;
            HiddenWindow.Message += OnMessage;
            // 查完能不能调亮度：一块都不能时「亮度」那几条边不再吞滚轮
            Brightness.Probed += Push;
        }

        if (_foregroundHook == IntPtr.Zero)
        {
            _foregroundHook = SetWinEventHook(3 /* EVENT_SYSTEM_FOREGROUND */, 3, IntPtr.Zero, &OnForeground, 0, 0, 0 /* WINEVENT_OUTOFCONTEXT */);
        }

        Front(GetForegroundWindow());
        ProbeBrightness();
        var ok = ScrollHook.Start(State(), EdgeScrolled);
        Status = ok ? HookStatus.Running : HookStatus.Failed;
        Changed?.Invoke();
    }

    private static void Stop()
    {
        if (_foregroundHook != IntPtr.Zero)
        {
            UnhookWinEvent(_foregroundHook);
            _foregroundHook = IntPtr.Zero;
        }

        ScrollHook.Stop();
        if (Status != HookStatus.Off)
        {
            Status = HookStatus.Off;
            Changed?.Invoke();
        }
    }

    /// <summary>设置、前台、屏幕变了：整份重写给钩子线程（插件没添加时什么都不做）。</summary>
    private static void Push()
    {
        if (ScrollHook.IsRunning)
        {
            ScrollHook.Update(State());
        }
    }

    private static ScrollHook.State State()
    {
        var settings = SettingsService.Current;
        var edges = new HashSet<ScreenEdge>();
        foreach (var edge in Enum.GetValues<ScreenEdge>())
        {
            var effect = Effect(edge);
            if (effect == EdgeEffect.Volume || (effect == EdgeEffect.Brightness && Brightness.Supported != false))
            {
                edges.Add(edge);
            }
        }

        var displays = edges.Count == 0
            ? Array.Empty<WorkArea>()
            : ScreenCapture.Monitors().Select(monitor => new WorkArea(monitor.Bounds.Left, monitor.Bounds.Top, monitor.Bounds.Right, monitor.Bounds.Bottom)).ToArray();
        // 前台是我们自己的窗口时照常平滑（截图框选、长截图在钩子里另认）
        var excluded = !_frontOurs && ScrollSmoothing.IsExcluded(_frontExe, settings.SmoothScrollExcludedApps, fullScreenGame: false);
        return new ScrollHook.State(ReadSettings(settings), excluded, edges, displays);
    }

    /// <summary>设置里的那几项（夹进范围：导入、同步来的值也许不在里面）。</summary>
    public static ScrollSettings ReadSettings(Settings settings) => new(
        Math.Clamp(settings.SmoothScrollStrength, 0, 100),
        Math.Clamp(settings.SmoothScrollSpeed, ScrollSettings.MinSpeed, ScrollSettings.MaxSpeed),
        settings.SmoothScrollReverseVertical,
        settings.SmoothScrollReverseHorizontal);

    /// <summary>屏幕这条边上拨滚轮做什么（设置里存的）。</summary>
    public static EdgeEffect Effect(ScreenEdge edge) => ScrollSmoothing.ParseEffect(EdgeValue(SettingsService.Current, edge));

    public static string EdgeValue(Settings settings, ScreenEdge edge) => edge switch
    {
        ScreenEdge.Left => settings.SmoothScrollEdgeLeft,
        ScreenEdge.Right => settings.SmoothScrollEdgeRight,
        ScreenEdge.Top => settings.SmoothScrollEdgeTop,
        _ => settings.SmoothScrollEdgeBottom,
    };

    public static void SetEdge(Settings settings, ScreenEdge edge, EdgeEffect effect)
    {
        var value = ScrollSmoothing.EffectValue(effect);
        switch (edge)
        {
            case ScreenEdge.Left:
                settings.SmoothScrollEdgeLeft = value;
                break;
            case ScreenEdge.Right:
                settings.SmoothScrollEdgeRight = value;
                break;
            case ScreenEdge.Top:
                settings.SmoothScrollEdgeTop = value;
                break;
            default:
                settings.SmoothScrollEdgeBottom = value;
                break;
        }
    }

    /// <summary>查一遍这台电脑的屏能不能调亮度（插件起来时、设置页打开时、换屏后）。</summary>
    public static void ProbeBrightness()
    {
        var monitors = ScreenCapture.Monitors()
            .Select(monitor => MonitorFromPoint(new Point(monitor.Bounds.Left + 1, monitor.Bounds.Top + 1), 2 /* MONITOR_DEFAULTTONEAREST */))
            .Where(handle => handle != IntPtr.Zero)
            .ToList();
        Brightness.Probe(monitors);
    }

    /// <summary>此刻开着的、也会改鼠标滚轮的工具的名字（设置页现读）。</summary>
    public static List<string> RunningOtherTools()
    {
        var names = new List<string>();
        foreach (var (process, name) in ScrollSmoothing.OtherTools)
        {
            var found = System.Diagnostics.Process.GetProcessesByName(process);
            if (found.Length > 0)
            {
                names.Add(name);
            }

            foreach (var item in found)
            {
                item.Dispose();
            }
        }

        return names;
    }

    // ---- 屏幕边上的滚轮

    private static void EdgeScrolled(ScreenEdge edge, int step)
    {
        // 钩子线程上认的那一下之后才进的状态屏：这里再挡一次（R247）
        if (StatusScreenHost.Active)
        {
            return;
        }

        switch (Effect(edge))
        {
            case EdgeEffect.Volume:
                // 系统的音量键：一格一档（2%），出系统的音量浮窗（同启动器 volup / voldown）
                SystemCommands.PressKey(step > 0 ? (byte)0xAF : (byte)0xAE);
                break;
            case EdgeEffect.Brightness:
                if (GetCursorPos(out var cursor) == 0)
                {
                    return;
                }

                var monitor = MonitorFromPoint(cursor, 2);
                Brightness.Step(monitor, step, ShowBrightness);
                break;
        }
    }

    /// <summary>调完的亮度写在底部轻提示上（进度条那一种：连拨时原地换数，不重新出场）；停手 1.5 秒收掉。</summary>
    private static void ShowBrightness(int? percent)
    {
        if (percent is not { } value)
        {
            NoticeHost.Show(T("这块屏调不了亮度"), T("外接显示器要在它自己的菜单里打开 DDC/CI"), NoticeTone.Normal);
            return;
        }

        NoticeHost.ShowProgress(T("亮度"), value + "%", value / 100.0);
        // ponytail: 1.5 秒后直接收掉提示；这期间要是换上了别的提示也会一起收掉（少见：别的提示多半是出错，会再出）。
        if (_brightnessHide is null)
        {
            _brightnessHide = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _brightnessHide.Interval = TimeSpan.FromSeconds(1.5);
            _brightnessHide.IsRepeating = false;
            _brightnessHide.Tick += (_, _) => NoticeHost.HideNow();
        }

        _brightnessHide.Stop();
        _brightnessHide.Start();
    }

    // ---- 前台、屏幕、醒来

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static void OnForeground(IntPtr hook, uint e, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        try
        {
            Front(hwnd);
            Push();
        }
        catch (Exception ex)
        {
            Log.Warn($"smooth-scroll.front-failed {ex.GetType().Name}");
        }
    }

    /// <summary>记下前台程序的 exe 名、是不是我们自己；全屏游戏这一刻查一次（之后钩子那边最多一秒再查一次）。</summary>
    private static void Front(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        _ = GetWindowThreadProcessId(hwnd, out var pid);
        _frontOurs = pid == (uint)Environment.ProcessId;
        _frontExe = _frontOurs ? null : ClipboardFormats.ProcessImage(pid) is { } path ? Path.GetFileName(path) : null;
        ScrollHook.FullScreenGame = !_frontOurs && ScrollHook.QueryFullScreenGame();
    }

    private static void OnMessage(uint message, Windows.Win32.Foundation.WPARAM wParam, Windows.Win32.Foundation.LPARAM lParam)
    {
        if (!ScrollHook.IsRunning)
        {
            return;
        }

        switch (message)
        {
            case 0x007E: // WM_DISPLAYCHANGE：屏幕边上的滚轮认的外沿跟上，重查能不能调亮度
                ProbeBrightness();
                Push();
                break;
            case 0x0218 when wParam.Value is 7 or 0x12: // WM_POWERBROADCAST 醒来
            case 0x02B1 when wParam.Value == 8: // WM_WTSSESSION_CHANGE 解锁
                ScrollHook.Refresh();
                break;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;

        public Point(int x, int y) => (X, Y) = (x, y);
    }

    [LibraryImport("user32.dll")]
    private static partial IntPtr SetWinEventHook(
        uint eventMin, uint eventMax, IntPtr module, delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, int, int, uint, uint, void> callback,
        uint process, uint thread, uint flags);

    [LibraryImport("user32.dll")]
    private static partial int UnhookWinEvent(IntPtr hook);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [LibraryImport("user32.dll")]
    private static partial int GetCursorPos(out Point point);

    [LibraryImport("user32.dll")]
    private static partial IntPtr MonitorFromPoint(Point point, uint flags);
}
