// 窗口布局（插件，PLAN-v55；照 mac WindowLayout/WindowLayout.swift，2acf3a92 / 97bc73f8）的执行层：按快捷键把前台那扇窗口摆到半屏、三分之一、
// 最大化、另一块屏，或者还原到摆之前。算在哪是 Core WindowPlacement（纯的，单测），这里读写窗口。
// 和 mac 不同、Windows 自己要管的几样：
// - 窗口四周有一圈看不见的边（拉大小用的，约 7 像素）：算和比都用看得见的框（DWM 的扩展边框），写回去时把那圈加回来（Margins）。
//   按 GetWindowRect 摆的话两扇半屏中间会空出一条缝。
// - 最大化的窗口：框就算那块屏的工作区，另记取消最大化后的框；摆之前先取消最大化。「最大化」用系统的最大化（标题栏那颗钮跟着变、拖标题栏能拖下来），
//   没有最大化钮的窗口才是铺满工作区。
// - 两块屏缩放不同：窗口过去之后程序会按新的缩放自己改一遍大小，看不见的边也变了，所以过屏一律摆两遍（Apply）。
// - 以管理员身份运行的窗口，我们没提权时系统不让挪：说一声。全屏的、没摆过就还原、只有一块屏也说原因（Report，同 mac），别的摆不了只响一声。
// - 没有响应的程序：SetWindowPos 要等对方处理完，所以不在界面线程上做；一次做一扇，前一次还没做完最多等一秒。
// - 换到别的屏（PLAN-v74，mac 04818b54）：程序有时过一会儿才按新屏把自己改完，过 25 毫秒再核一次大小（Recheck），然后把窗口拿到最前——从托盘、
//   启动器摆的那扇不一定是前台的，落在那块屏别的窗口后面像是不见了。大小没变就只挪位置。
// - 「还原」要回去的地方现在够不着（那块屏拔掉了、屏的摆法换了）就大小照旧、在这块屏里居中；没还原成的账留着，能再按一次。
// - 任务视图、Alt+Tab 开着时不摆：看不见摆的是哪扇（mac 的调度中心）。
// - 大小不许改的窗口（没有拉大小的边框）只挪不改（同 PowerToys FancyZones）；有最小尺寸的摆不进去，照贴着的边对齐（Settled）。
// 摆哪扇：前台那扇；前台是我们的浮层、任务栏、桌面（从托盘、启动器点的）时是最后一个外部程序的。我们自己的普通窗口（设置、全部便签）照样能摆。
// 快捷键让路（YieldReason，同 mac 让给旁白）：修饰键恰好是 Ctrl+Alt 的，放大镜开着时让给它、键盘布局上用 AltGr 打得出字的让给打字；
// 前台一换看一眼放大镜和键盘布局变没变，变了重新注册快捷键。
// 日志只写动作名和结果，不写程序名、标题。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;

namespace KittyTools;

internal static partial class WindowLayoutHost
{
    private const int GwlStyle = -16;
    private const int GwlExStyle = -20;
    private const int DwmwaCloaked = 14;
    private const long WsCaption = 0x00C00000;
    private const long WsThickFrame = 0x00040000;
    private const long WsMaximizeBox = 0x00010000;
    private const long WsExToolWindow = 0x00000080;
    private const int SwShowMaximized = 3;
    private const int SwShowNoActivate = 4;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpNoOwnerZOrder = 0x0200;
    private const int AccessDenied = 5;

    private enum Outcome
    {
        Placed,

        /// <summary>已经是那个样子了：什么都不做，也不记账（同 mac）。</summary>
        Unchanged,

        /// <summary>前台没有能摆的窗口，或者它刚好关了。</summary>
        NoWindow,

        /// <summary>盖满整块屏的（游戏、放映、F11 的浏览器）。</summary>
        FullScreen,

        /// <summary>「还原窗口」：这扇没摆过。</summary>
        NotPlaced,

        /// <summary>只有一块屏，没有「另一块」。</summary>
        OneScreen,

        /// <summary>任务视图、Alt+Tab 开着。</summary>
        TaskView,

        /// <summary>程序没有响应，或者前一次还没做完。</summary>
        Busy,

        /// <summary>它以管理员身份运行，系统不让我们挪。</summary>
        Elevated,

        /// <summary>系统没答应（别的原因）。</summary>
        Refused,
    }

    /// <summary>一块屏：整块、工作区（y 往上，见 Core WindowPlacement）、缩放。</summary>
    private readonly record struct Screen(RectD Frame, RectD Visible, double Scale);

    /// <summary>这一刻接着的几块屏；Height 是主屏的高（屏幕坐标和 y 往上的互换用它）。</summary>
    private sealed record Desk(IReadOnlyList<Screen> Screens, IReadOnlyList<RectD> Frames, int Primary, double Height)
    {
        /// <summary>界面线程上调（枚举显示器用的是一份共用的收集表）。</summary>
        public static Desk Now()
        {
            var displays = Displays.All();
            var primary = Math.Max(displays.FindIndex(display => display.Primary), 0);
            double height = displays[primary].Bounds.Height;
            RectD Up(WorkArea area) => WindowPlacement.Flipped(new RectD(area.Left, area.Top, area.Width, area.Height), height);
            var screens = displays.Select(display => new Screen(Up(display.Bounds), Up(display.Work), display.Scale)).ToList();
            return new Desk(screens, screens.Select(screen => screen.Frame).ToList(), primary, height);
        }

        public RectD Flip(RectD rect) => WindowPlacement.Flipped(rect, Height);

        /// <summary>窗口算在哪块屏上；一块都不沾是主屏。</summary>
        public int IndexOf(RectD rect) => WindowPlacement.ScreenOf(rect, Frames) ?? Primary;

        public Screen ScreenOf(RectD rect) => Screens[IndexOf(rect)];
    }

    /// <summary>窗口此刻的样子，和系统给的整个框（带四周看不见的边；真的最大化时拿它当取消最大化后的框）。</summary>
    private readonly record struct Look(WindowFrame Frame, RectD Outer);

    /// <summary>一次摆一扇：快捷键连着按、程序慢的时候，后一次等前一次做完；记账也只在拿着它时碰。</summary>
    private static readonly SemaphoreSlim Gate = new(1, 1);

    private static readonly WindowRestores<IntPtr> Restores = new();

    private static bool _running;

    // ---- 起停（插件添加 / 移除）

    /// <summary>添加了：看着放大镜和键盘布局；移除了：不看、记的账全忘。没变什么都不做（快捷键注册不注册由 HotKeyManager 看功能开关）。</summary>
    public static void Apply()
    {
        var on = Features.IsOn(Feature.WindowLayout);
        if (on == _running)
        {
            return;
        }

        _running = on;
        if (on)
        {
            HotKeyBlocker.ForegroundChanged += OnForegroundChanged;
        }
        else
        {
            HotKeyBlocker.ForegroundChanged -= OnForegroundChanged;
            _ = ForgetAsync();
        }

        Log.Info(on ? "window-layout.start" : "window-layout.stop");
    }

    private static async Task ForgetAsync()
    {
        await Gate.WaitAsync();
        try
        {
            Restores.ForgetAll();
        }
        finally
        {
            Gate.Release();
        }
    }

    // ---- 摆

    /// <summary>做一个动作（快捷键、托盘、启动器、鼠标按键都到这里；界面线程）。</summary>
    public static void Perform(string action) => _ = PerformAsync(action);

    private static async Task PerformAsync(string action)
    {
        try
        {
            var window = Target();
            var outcome = Outcome.NoWindow;
            var crossed = false;
            if (InTaskView())
            {
                outcome = Outcome.TaskView;
            }
            else if (window != IntPtr.Zero)
            {
                var desk = Desk.Now();
                outcome = Outcome.Busy;
                if (await Gate.WaitAsync(TimeSpan.FromSeconds(1)))
                {
                    try
                    {
                        (outcome, crossed) = await Task.Run(() => (Place(action, window, desk, out var moved), moved));
                    }
                    finally
                    {
                        Gate.Release();
                    }
                }
            }

            if (crossed && outcome == Outcome.Placed)
            {
                Foreground.Restore((Windows.Win32.Foundation.HWND)window);
            }

            Report(action, outcome);
        }
        catch (Exception ex)
        {
            Log.Warn($"window-layout.failed {ex.GetType().Name}");
            SystemSound.Beep();
        }
    }

    private static void Report(string action, Outcome outcome)
    {
        Log.Info($"window-layout.perform {action} {outcome}");
        switch (outcome)
        {
            case Outcome.Placed or Outcome.Unchanged:
                break;
            case Outcome.Elevated:
                NoticeHost.Show(T("摆不了这扇窗口"), T("它是以管理员身份运行的，Kitty Tools 挪不动它"), NoticeTone.Warning);
                break;
            case Outcome.FullScreen:
                if (SettingsService.Current.NoticeHidesInFullScreen)
                {
                    // 它正全屏着，「全屏时藏起来」开着时这一条多半出不来：照旧响一声，别什么都没有
                    SystemSound.Beep();
                }

                Refuse(T("全屏的窗口摆不了"), T("退出全屏再按一次"));
                break;
            case Outcome.NotPlaced:
                Refuse(T("没有可还原的位置"), T("用窗口布局摆过、还没还原的窗口才能还原"));
                break;
            case Outcome.OneScreen:
                Refuse(T("移不到别的屏幕"), T("现在只有一块屏幕"));
                break;
            default:
                SystemSound.Beep();
                break;
        }
    }

    /// <summary>光响一声猜不出为什么的（PLAN-v76 R546，mac WindowLayout.refuse）：岛上写原因，不响。</summary>
    private static void Refuse(string title, string detail)
        => NoticeHost.ShowWith(title, detail, NoticeTone.Warning, WindowLayoutGlyphs.Plugin, null);

    /// <summary>
    /// 摆哪扇：前台那扇；前台是任务栏、桌面、我们自己的浮层（启动器、托盘菜单）或者没有时，最后一个外部程序的那扇，再没有就 z 序里最上面那扇。
    /// </summary>
    private static unsafe IntPtr Target()
    {
        var front = (IntPtr)Foreground.Get().Value;
        if (Placeable(front))
        {
            return front;
        }

        var last = HotKeyBlocker.LastAppWindow;
        return Placeable(last) ? last : RunningProcesses.TopAppWindow();
    }

    /// <summary>藏着的（DWM 的 cloaked：在别的虚拟桌面上、挂起的商店应用）不算：看不见，不该悄悄挪它。</summary>
    private static bool Placeable(IntPtr window)
        => window != IntPtr.Zero && IsWindowVisible(window) && !IsIconic(window) && !RunningProcesses.IsShellWindow(window) &&
           !(OwnerOf(window) == (uint)Environment.ProcessId && ((long)GetWindowLongPtrW(window, GwlExStyle) & WsExToolWindow) != 0) &&
           !(DwmGetWindowAttribute(window, DwmwaCloaked, out int cloaked, sizeof(int)) == 0 && cloaked != 0);

    /// <summary>前台是任务视图 / Alt+Tab 的那一层（Windows 11 / 10 两个类名）。</summary>
    private static unsafe bool InTaskView()
    {
        var name = stackalloc char[40];
        var length = GetClassNameW((IntPtr)Foreground.Get().Value, name, 40);
        return new string(name, 0, length) is "XamlExplorerHostIslandWindow" or "MultitaskingViewFrame";
    }

    private static uint OwnerOf(IntPtr window)
    {
        GetWindowThreadProcessId(window, out var pid);
        return pid;
    }

    /// <summary>在线程池里做、拿着 Gate：读窗口、算、摆、记账。crossed：摆到别的屏上去了。</summary>
    private static Outcome Place(string action, IntPtr window, Desk desk, out bool crossed)
    {
        crossed = false;
        if (!IsWindow(window) || !IsWindowVisible(window) || IsIconic(window))
        {
            return Outcome.NoWindow;
        }

        if (IsHungAppWindow(window))
        {
            return Outcome.Busy;
        }

        var owner = OwnerOf(window);
        if (!Environment.IsPrivilegedProcess && Foreground.IsProcessElevated(owner))
        {
            return Outcome.Elevated;
        }

        // 关掉了的、换了主人的（句柄会被系统再用给别的窗口）先扔掉
        Restores.Forget(entry => !IsWindow(entry.Window) || OwnerOf(entry.Window) != entry.Owner);
        if (Read(window, desk) is not { } look)
        {
            return Outcome.NoWindow;
        }

        var style = (long)GetWindowLongPtrW(window, GwlStyle);
        var current = look.Frame;
        var at = desk.IndexOf(current.Rect);
        var screen = desk.Screens[at];
        // 上次就是我们摆成这样的不算全屏：没有标题栏的窗口在没有任务栏的屏上铺满以后正好盖住整块屏，不然连还原都按不了
        if (Restores.Before(window, current) == current &&
            WindowPlacement.IsFullScreen(current.Rect, screen.Frame, current.Maximized, (style & WsCaption) == WsCaption))
        {
            return Outcome.FullScreen;
        }

        var sizable = (style & WsThickFrame) != 0;
        WindowFrame wanted;
        if (action == WindowLayoutActions.Restore)
        {
            if (Restores.Saved(window) is not { } before)
            {
                return Outcome.NotPlaced;
            }

            // 原来的地方够不着了（那块屏拔掉了）：在现在这块屏上照原来的大小居中；最大化着的就在这块屏上最大化，取消最大化后的框也收进来
            var back = WindowPlacement.Restored(before.Rect, desk.Frames, screen.Visible);
            wanted = before.Restored is not { } normal ? new WindowFrame(back)
                : back == before.Rect ? before
                : new WindowFrame(screen.Visible, WindowPlacement.Restored(normal, desk.Frames, screen.Visible));
        }
        else if (action is WindowLayoutActions.PreviousDisplay or WindowLayoutActions.NextDisplay)
        {
            if (WindowPlacement.Neighbor(at, desk.Frames, next: action == WindowLayoutActions.NextDisplay) is not { } other)
            {
                return Outcome.OneScreen;
            }

            // 最大化着的到那边也最大化，取消最大化后的框一起换算过去
            var target = desk.Screens[other];
            wanted = current.Restored is { } restored
                ? new WindowFrame(target.Visible, Moved(restored, screen, target))
                : new WindowFrame(Moved(current.Rect, screen, target));
        }
        else if (WindowPlacement.Frame(action, screen.Visible, current.Rect) is { } rect)
        {
            wanted = action == WindowLayoutActions.Maximize && (style & WsMaximizeBox) != 0
                ? new WindowFrame(rect, current.Restored ?? look.Outer)
                : new WindowFrame(rect);
        }
        else
        {
            return Outcome.NoWindow;
        }

        // 最大化着按「居中」算出来还是整块工作区：不为它取消最大化
        var restoring = action == WindowLayoutActions.Restore;
        if (wanted == current || (current.Maximized && wanted.Rect == current.Rect))
        {
            if (restoring)
            {
                Restores.Forget(window);
            }

            return Outcome.Unchanged;
        }

        var origin = Restores.Before(window, current);
        crossed = desk.IndexOf(wanted.Rect) != at;
        // 换到别的屏时大小限制不一样，差一点也重写
        var resize = crossed || current.Maximized || Restores.NeedsResize(window, current, wanted.Rect);
        var outcome = Apply(window, sizable && resize, current, wanted, desk);
        if (outcome != Outcome.Placed)
        {
            return outcome;
        }

        if (crossed && !wanted.Maximized)
        {
            Recheck(window, sizable, wanted.Rect, desk);
        }

        if (restoring)
        {
            Restores.Forget(window);
        }
        else
        {
            // 读不回来的记要的那个：不当成手动挪过
            Restores.Record(window, owner, origin, Read(window, desk)?.Frame ?? wanted, wanted.Rect);
        }

        return outcome;
    }

    /// <summary>
    /// 换屏后过一会儿再核一次大小（mac recheck，25 毫秒）：没对上时先只写大小，写得进去才整个重摆；写不进去的是最小尺寸、固定大小，
    /// 已经对齐好了，别再挪出去又挪回来。
    /// </summary>
    private static void Recheck(IntPtr window, bool sizable, RectD wanted, Desk desk)
    {
        Thread.Sleep(25);
        if (!sizable || Read(window, desk) is not { } now || WindowPlacement.SizeMatches(now.Frame.Rect, wanted))
        {
            return;
        }

        // 左上角先不动（y 往上，上沿 = Y + 高）
        var rect = now.Frame.Rect;
        if (!Move(window, new RectD(rect.X, rect.Y + rect.Height - wanted.Height, wanted.Width, wanted.Height), resize: true, desk))
        {
            return;
        }

        PInvoke.DwmFlush();
        if (Read(window, desk) is { } tried && (tried.Frame.Rect.Width != rect.Width || tried.Frame.Rect.Height != rect.Height))
        {
            Apply(window, sizable, tried.Frame, new WindowFrame(wanted), desk);
        }
    }

    /// <summary>换到另一块屏上的框：先按两块屏的缩放换成那边的像素（看着一样大），再按比例放。</summary>
    private static RectD Moved(RectD rect, Screen from, Screen to)
    {
        var ratio = to.Scale / from.Scale;
        var moved = WindowPlacement.Transferred(
            WindowPlacement.Rescaled(rect, from.Frame, ratio), WindowPlacement.Rescaled(from.Visible, from.Frame, ratio), to.Visible,
            WindowPlacement.EdgeTolerance * to.Scale);
        return new RectD(Math.Round(moved.X), Math.Round(moved.Y), Math.Round(moved.Width), Math.Round(moved.Height));
    }

    /// <summary>
    /// 摆成 wanted。最大化看的是「取消最大化后的框」在哪块屏上，已经最大化着的要先放到那边再最大化。不是最大化的：摆一遍、读回来；
    /// 过屏时程序会按那块屏的缩放自己改大小，一律再摆一遍；两遍还不对的（有最小尺寸、不许改大小）照贴着的边对齐。
    /// </summary>
    private static Outcome Apply(IntPtr window, bool sizable, WindowFrame current, WindowFrame wanted, Desk desk)
    {
        if (wanted.Restored is { } restored)
        {
            return (!current.Maximized || SetPlacement(window, restored, SwShowNoActivate, desk)) &&
                   SetPlacement(window, restored, SwShowMaximized, desk)
                ? Outcome.Placed
                : Failed();
        }

        if (current.Maximized)
        {
            // 取消最大化时直接放到要去的地方，不先闪回原来的大小
            if (!SetPlacement(window, wanted.Rect, SwShowNoActivate, desk))
            {
                return Failed();
            }

            PInvoke.DwmFlush();
        }

        var target = desk.ScreenOf(wanted.Rect);
        var rescaled = desk.ScreenOf(current.Rect).Scale != target.Scale;
        for (var pass = 1; ; pass++)
        {
            if (!Move(window, wanted.Rect, sizable, desk))
            {
                return Failed();
            }

            // 等一帧：扩展边框是 DWM 那边的，刚摆完读到的可能还是旧的
            PInvoke.DwmFlush();
            if (Read(window, desk) is not { } now)
            {
                return Outcome.Placed;
            }

            var actual = now.Frame.Rect;
            var fits = WindowPlacement.SizeMatches(actual, wanted.Rect);
            if (fits && (pass > 1 || !rescaled))
            {
                return Outcome.Placed;
            }

            if (pass < 2)
            {
                continue;
            }

            var settled = WindowPlacement.Settled(actual, wanted.Rect, target.Visible);
            if (settled != actual)
            {
                Move(window, settled, resize: false, desk);
            }

            return Outcome.Placed;
        }
    }

    private static Outcome Failed() => Marshal.GetLastPInvokeError() == AccessDenied ? Outcome.Elevated : Outcome.Refused;

    /// <summary>把看得见的框放到 frame：四周看不见的边现读（每块屏的缩放不同，宽窄不同）。</summary>
    private static bool Move(IntPtr window, RectD frame, bool resize, Desk desk)
    {
        var (left, top, right, bottom) = Margins(window);
        var rect = desk.Flip(frame);
        return SetWindowPos(
            window, IntPtr.Zero, (int)Math.Round(rect.X) - left, (int)Math.Round(rect.Y) - top,
            (int)Math.Round(rect.Width) + left + right, (int)Math.Round(rect.Height) + top + bottom,
            SwpNoZOrder | SwpNoActivate | SwpNoOwnerZOrder | (resize ? 0 : SwpNoSize));
    }

    /// <summary>四周看不见的边各多宽（像素）；读不到、离谱（窗口正在动，两边读到的不是同一刻）的当没有。</summary>
    private static (int Left, int Top, int Right, int Bottom) Margins(IntPtr window)
    {
        if (!GetWindowRect(window, out var outer) ||
            DwmGetWindowAttribute(window, 9 /* DWMWA_EXTENDED_FRAME_BOUNDS */, out Rect frame, Marshal.SizeOf<Rect>()) != 0)
        {
            return default;
        }

        var (left, top, right, bottom) = (frame.Left - outer.Left, frame.Top - outer.Top, outer.Right - frame.Right, outer.Bottom - frame.Bottom);
        return left is >= 0 and <= 64 && top is >= 0 and <= 64 && right is >= 0 and <= 64 && bottom is >= 0 and <= 64
            ? (left, top, right, bottom)
            : default;
    }

    private static Look? Read(IntPtr window, Desk desk)
    {
        if (!GetWindowRect(window, out var rect))
        {
            return null;
        }

        var outer = desk.Flip(new RectD(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top));
        if (IsZoomed(window))
        {
            // 最大化的窗口四周伸出屏外几像素：框按那块屏的工作区算
            return new Look(new WindowFrame(desk.ScreenOf(outer).Visible, Normal(window, desk) ?? outer), outer);
        }

        var (left, top, right, bottom) = Margins(window);
        var frame = new RectD(rect.Left + left, rect.Top + top, rect.Right - rect.Left - left - right, rect.Bottom - rect.Top - top - bottom);
        return new Look(new WindowFrame(desk.Flip(frame)), outer);
    }

    /// <summary>取消最大化后的框（系统记的那个，带看不见的边）。它按「工作区坐标」记：任务栏在上边、左边时和屏幕坐标差一截。</summary>
    private static RectD? Normal(IntPtr window, Desk desk)
    {
        var placement = new Placement { Length = (uint)Marshal.SizeOf<Placement>() };
        if (!GetWindowPlacement(window, ref placement))
        {
            return null;
        }

        var normal = placement.Normal;
        var rect = desk.Flip(new RectD(normal.Left, normal.Top, normal.Right - normal.Left, normal.Bottom - normal.Top));
        var (x, y) = WorkOffset(desk.ScreenOf(rect));
        return rect with { X = rect.X + x, Y = rect.Y - y };
    }

    private static bool SetPlacement(IntPtr window, RectD outer, int show, Desk desk)
    {
        var placement = new Placement { Length = (uint)Marshal.SizeOf<Placement>() };
        if (!GetWindowPlacement(window, ref placement))
        {
            return false;
        }

        var (x, y) = WorkOffset(desk.ScreenOf(outer));
        var rect = desk.Flip(outer);
        var (left, top) = ((int)Math.Round(rect.X - x), (int)Math.Round(rect.Y - y));
        placement.Flags = 0;
        placement.Show = show;
        placement.Normal = new Rect { Left = left, Top = top, Right = left + (int)Math.Round(rect.Width), Bottom = top + (int)Math.Round(rect.Height) };
        return SetWindowPlacement(window, ref placement);
    }

    /// <summary>这块屏的工作区比整块屏往右、往下让了多少（任务栏在左边、上边时不是 0）。这里 y 往上，RectD.Bottom 是上沿。</summary>
    private static (double X, double Y) WorkOffset(Screen screen)
        => (screen.Visible.X - screen.Frame.X, screen.Frame.Bottom - screen.Visible.Bottom);

    // ---- 快捷键让路

    /// <summary>放大镜开着；装着哪几种键盘布局（上一次看的）。</summary>
    private static bool _magnifier;

    private static IntPtr[] _layouts = Array.Empty<IntPtr>();

    /// <summary>截图自检：设置页、介绍页上的提醒都当该出来（只管画，不真的让键）。</summary>
    internal static bool NotesForProbe { get; set; }

    /// <summary>放大镜此刻开着（设置页那行次要字；上一次看的，前台换了、注册快捷键时都会看）。</summary>
    public static bool MagnifierOn => _magnifier || NotesForProbe;

    /// <summary>
    /// 这个组合此刻该让给谁（给用户看的一句），不让是 null。只有修饰键恰好是 Ctrl+Alt 的才让（WindowLayoutActions.YieldsCtrlAlt）：
    /// 放大镜开着时全让（它的平移、换视图、停靠都是 Ctrl+Alt，同 mac 让给旁白）；键盘布局上 AltGr（= Ctrl+Alt）加这个键打得出字的让给打字。
    /// </summary>
    public static string? YieldReason(HotKeyBinding binding)
    {
        if (binding.VirtualKey == 0 || !WindowLayoutActions.YieldsCtrlAlt(binding.Modifiers))
        {
            return null;
        }

        if (_magnifier)
        {
            return T("放大镜开着，这个键让给它（它的导航也是 Ctrl+Alt）；关掉放大镜就回来");
        }

        return _layouts.Any(layout => AltGrTypes(binding.VirtualKey, layout))
            ? T("装着的键盘布局里有用 AltGr 加这个键打字的，让给它；要用就换一个组合")
            : null;
    }

    /// <summary>窗口布局里有没有键此刻让给了 AltGr（设置页那行次要字）。</summary>
    public static bool YieldsToAltGr
        => !_magnifier && WindowLayoutActions.Ids.Any(action => YieldReason(SettingsDefaults.EffectiveBinding(SettingsService.Current, action)) is not null);

    /// <summary>看一眼放大镜和键盘布局，和上次不一样是 true（注册快捷键之前、前台换了的时候；界面线程）。</summary>
    public static bool RefreshYields()
    {
        var magnifier = ScreenReader.ToolRunning(@"Software\Microsoft\ScreenMagnifier", "Magnify");
        var layouts = KeyboardLayouts();
        if (magnifier == _magnifier && layouts.AsSpan().SequenceEqual(_layouts))
        {
            return false;
        }

        (_magnifier, _layouts) = (magnifier, layouts);
        return true;
    }

    /// <summary>
    /// 放大镜没有「开了 / 关了」的通知，开的时候它自己的工具条会到前台、关掉也会换前台，趁这时看一眼；键盘布局装了、删了同样。
    /// </summary>
    private static void OnForegroundChanged(IntPtr window) => CheckYields();

    /// <summary>看一眼该不该让，变了就重新注册快捷键（前台换了、打开它的设置页时）。</summary>
    public static void CheckYields()
    {
        if (RefreshYields())
        {
            Log.Info($"window-layout.yields magnifier={_magnifier} layouts={_layouts.Length}");
            ShellRuntime.Instance?.HotKeys.Reregister();
        }
    }

    private static unsafe IntPtr[] KeyboardLayouts()
    {
        var layouts = new IntPtr[16];
        fixed (IntPtr* buffer = layouts)
        {
            return layouts[..Math.Clamp(GetKeyboardLayoutList(layouts.Length, buffer), 0, layouts.Length)];
        }
    }

    /// <summary>在这种键盘布局上按着 AltGr（系统当成 Ctrl + 右 Alt）加这个键打得出字、或者是死键。</summary>
    private static unsafe bool AltGrTypes(uint key, IntPtr layout)
    {
        var state = stackalloc byte[256];
        new Span<byte>(state, 256).Clear();
        foreach (var held in new[] { 0x11, 0x12, 0xA2, 0xA5 }) // Ctrl、Alt、左 Ctrl、右 Alt
        {
            state[held] = 0x80;
        }

        var buffer = stackalloc char[8];
        // 第 4 位：不改系统的死键状态
        var count = ToUnicodeEx(key, MapVirtualKeyExW(key, 0, layout), state, buffer, 8, 4, layout);
        return count < 0 || (count > 0 && !char.IsControl(buffer[0]));
    }

    // ---- 别的摆窗口工具

    /// <summary>别的摆窗口工具也在运行（设置页、介绍页打开、设置窗回到前台时看）：同样的快捷键会撞。</summary>
    public static bool OtherManagerRunning()
        => NotesForProbe || WindowLayoutActions.OtherManagerRunning(
            ClipboardFormats.SnapshotProcesses().Values.Select(process => Path.GetFileNameWithoutExtension(process.Name)));

    // ---- 系统接口

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    /// <summary>WINDOWPLACEMENT。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Placement
    {
        public uint Length;
        public uint Flags;
        public int Show;
        public int MinX;
        public int MinY;
        public int MaxX;
        public int MaxY;
        public Rect Normal;
    }

    [LibraryImport("user32.dll")]
    private static unsafe partial int GetClassNameW(IntPtr window, char* name, int capacity);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(IntPtr window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(IntPtr window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsZoomed(IntPtr window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsHungAppWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(IntPtr window, out uint pid);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetWindowLongPtrW(IntPtr window, int index);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(IntPtr window, out Rect rect);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr window, int attribute, out Rect value, int size);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowPlacement(IntPtr window, ref Placement placement);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPlacement(IntPtr window, ref Placement placement);

    [LibraryImport("user32.dll")]
    private static unsafe partial int GetKeyboardLayoutList(int count, IntPtr* layouts);

    [LibraryImport("user32.dll")]
    private static partial uint MapVirtualKeyExW(uint code, uint mapType, IntPtr layout);

    [LibraryImport("user32.dll")]
    private static unsafe partial int ToUnicodeEx(uint key, uint scan, byte* state, char* buffer, int size, uint flags, IntPtr layout);
}
