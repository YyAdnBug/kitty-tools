// 平滑滚动（插件，PLAN-v31、PLAN-v56，照 mac SmoothScroll/SmoothScroll.swift）的 UI 线程这一半：跟着插件添没添加起停（ScrollHook，钩子在
// Shell/MouseHook，和鼠标按键共用），把设置、停用平滑的程序、屏幕边上的滚轮（哪几条边、各块屏在哪）整份写给钩子线程。
// - 起停只有 Apply 一个口子：启动时、功能开关变了时（ShellRuntime）调；设置一变（SettingsService.Changed）、接拔屏幕（WM_DISPLAYCHANGE）时
//   只重写那一份；换前台时查一次是不是全屏游戏（HotKeyBlocker.ForegroundChanged）。哪个程序停用由钩子按指针下面那扇窗口现查，这里只给名单。
// - 不要授权（低级钩子普通程序就能装）；装不上（极少见）记成 Failed，设置页橙字。
// - 屏幕边上的滚轮（mac issue #71）：钩子认出一格就投回这里，音量发系统的音量键（同启动器 volup，出系统的音量浮窗），
//   亮度调指针下那块屏（Brightness，调完顶部轻提示写百分比）。这台电脑一块能调亮度的屏都没有时，「亮度」那一档当关（不吞滚轮）。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static partial class SmoothScrollHost
{
    public enum HookStatus
    {
        Off,
        Running,
        Failed,
    }

    private static bool _hooked;
    private static long _failedAt = -FailureWindow;
    private static DispatcherQueueTimer? _brightnessHide;

    /// <summary>注入线程多久之内又出错就不再起（毫秒）。</summary>
    private const long FailureWindow = 60_000;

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
            HotKeyBlocker.ForegroundChanged += _ => CheckGame();
            // 查完能不能调亮度：一块都不能时「亮度」那几条边不再吞滚轮
            Brightness.Probed += Push;
        }

        ScrollHook.FullScreenGame = ScrollHook.QueryFullScreenGame();
        ProbeBrightness();
        var ok = ScrollHook.Start(State(), EdgeScrolled, FramesFailed);
        Status = ok ? HookStatus.Running : HookStatus.Failed;
        Changed?.Invoke();
    }

    /// <summary>
    /// 刚添加（ShellRuntime.ApplyFeatures；启动时不走）：别的改滚轮的工具开着就说一声，两层平滑会叠在一起、两层反向会反回去。
    /// 第一次打开的欢迎引导里勾上的不说（mac 同）。
    /// </summary>
    public static void WarnOtherTools()
    {
        if (SettingsService.Current.OnboardingScreen is null && RunningOtherTools(ScrollSmoothing.OtherTools).FirstOrDefault() is { } other)
        {
            Log.Info("smooth-scroll.other-tool");
            NoticeHost.ShowWith(T("「{0}」也在处理鼠标滚轮", other), T("两边一起开会平滑两次、反向两次：留一边就好"), NoticeTone.Warning, Glyphs.Mouse, null);
        }
    }

    private static void Stop()
    {
        ScrollHook.Stop();
        if (Status != HookStatus.Off)
        {
            Status = HookStatus.Off;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// 注入线程出错退出了（滚轮这时已经是系统原样）：重起一次；一分钟里又出一次就停在「接不住滚轮」，免得每一格都丢在出错上。
    /// </summary>
    private static void FramesFailed()
    {
        if (ScrollHook.IsRunning)
        {
            // 排队等着的这一会儿已经重新起过了
            return;
        }

        ScrollHook.Stop();
        var now = Environment.TickCount64;
        var again = now - _failedAt < FailureWindow;
        _failedAt = now;
        if (!again || !Features.IsOn(Feature.SmoothScroll))
        {
            Apply();
            return;
        }

        Status = HookStatus.Failed;
        Changed?.Invoke();
    }

    /// <summary>设置、屏幕变了：整份重写给钩子线程（插件没添加时什么都不做）。</summary>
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
        return new ScrollHook.State(ReadSettings(settings), settings.SmoothScrollExcludedApps.ToArray(), edges, displays);
    }

    /// <summary>设置里的那几项（夹进范围：导入、同步来的值也许不在里面）。</summary>
    public static ScrollSettings ReadSettings(Settings settings) => new(
        Math.Clamp(settings.SmoothScrollStrength, 0, 100),
        Math.Clamp(settings.SmoothScrollSpeed, ScrollSettings.MinSpeed, ScrollSettings.MaxSpeed),
        settings.SmoothScrollReverseVertical,
        settings.SmoothScrollReverseHorizontal,
        settings.SmoothScrollAccelerates,
        settings.SmoothScrollHorizontal,
        ScrollSmoothing.ParseModifier(settings.SmoothScrollOptionAction),
        ScrollSmoothing.ParseModifier(settings.SmoothScrollControlAction),
        ScrollSmoothing.ParseMode(settings.SmoothScrollMode),
        settings.SmoothScrollCommandZooms);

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

    /// <summary>
    /// 此刻开着的、也会改鼠标的工具的名字（设置页现读）：tools 是认得出的那几个（滚轮的 ScrollSmoothing.OtherTools，鼠标键的
    /// MouseButtonRules.OtherTools）。
    /// </summary>
    public static List<string> RunningOtherTools(IReadOnlyList<(string Process, string Name)> tools)
    {
        var names = new List<string>();
        foreach (var (process, name) in tools)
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

    /// <summary>调完的亮度写在顶部轻提示上（进度条那一种：连拨时原地换数，不重新出场）；停手 1.5 秒收掉。</summary>
    private static void ShowBrightness(int? percent)
    {
        if (percent is not { } value)
        {
            NoticeHost.Show(T("这块屏调不了亮度"), T("外接显示器要在它自己的菜单里打开 DDC/CI"), NoticeTone.Normal);
            return;
        }

        NoticeHost.ShowProgress(T("亮度"), value + "%", value / 100.0, Glyphs.Brightness);
        if (_brightnessHide is null)
        {
            _brightnessHide = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _brightnessHide.Interval = TimeSpan.FromSeconds(1.5);
            _brightnessHide.IsRepeating = false;
            _brightnessHide.Tick += (_, _) => NoticeHost.HideIfShowing(T("亮度"));
        }

        _brightnessHide.Stop();
        _brightnessHide.Start();
    }

    // ---- 前台、屏幕

    /// <summary>换了前台：是不是全屏游戏这一刻查一次（之后注入线程最多一秒再查一次）。</summary>
    private static void CheckGame()
    {
        if (ScrollHook.IsRunning)
        {
            ScrollHook.FullScreenGame = ScrollHook.QueryFullScreenGame();
        }
    }

    private static void OnMessage(uint message, Windows.Win32.Foundation.WPARAM wParam, Windows.Win32.Foundation.LPARAM lParam)
    {
        // WM_DISPLAYCHANGE：屏幕边上的滚轮认的外沿跟上，重查能不能调亮度
        if (message == 0x007E && ScrollHook.IsRunning)
        {
            ProbeBrightness();
            Push();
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
    private static partial int GetCursorPos(out Point point);

    [LibraryImport("user32.dll")]
    private static partial IntPtr MonitorFromPoint(Point point, uint flags);
}
