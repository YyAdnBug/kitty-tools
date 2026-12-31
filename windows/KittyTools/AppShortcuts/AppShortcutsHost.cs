// App 快捷键（插件，PLAN-v32；照 mac AppShortcuts/AppShortcuts.swift，0e7badb0 / 35ec00ac / 88231297，第五轮体检 P1）：单独按住一个修饰键
// 一会儿（默认 Ctrl、1 秒；能换成 Alt、Shift、Win，0.6 / 1 / 2 秒），弹出前台程序菜单里的全部快捷键；松开就收。
// - 怎么认「单独按住」：键盘用现成的 Raw Input（ModifierTapListener.RawKey：只听不拦、滤掉程序自己发的键），只在插件添加着、
//   「按住一个键叫出来」开着时订；修饰键的变化喂 Core ModifierHold，普通键按下就作废这一次（mac 的 quiet）。按住的那一刻起另挂一个
//   低级鼠标钩子（只看、不拦，到点或作废就摘）：按了鼠标键、滚了滚轮、指针挪出 30 DIP 就当场作废、取消在读的菜单（mac P1：
//   按着 Ctrl 点链接、Ctrl+滚轮缩放的人不该被盖住）。到点时再确认一遍：那个键还单独按着、鼠标键没按着、指针没挪远、前台还是那扇窗口、
//   不是本 App 的窗口、任务栏 / 桌面，截图框选、状态屏没开着，前台程序没在「按应用停用快捷键」里停了全部或停了「显示 App 快捷键」，
//   不是全屏游戏。
// - 什么时候读：单独按住 0.3 秒起在线程池上读（MenuReader，整次 1 秒封顶），到点时一般已经读完；每次现读、不缓存（mac F1）。
//   读回来、还单独按着就在没露面的面板里先排好版（AppShortcutsWindow.Prepare，mac 52c83d2e prepare），到点只露出来；没弹成的放掉（Discard）。
// - 低级鼠标钩子挂在 UI 线程上：系统每一下鼠标都要等这条线程回话，它忙着排版时整机鼠标跟着卡，超过 LowLevelHooksTimeout 系统还会悄悄
//   摘掉钩子（之后点外面收不掉，复查 B2）。所以 UI 线程要忙的那几下不挂：排版前摘掉按住时那个、排完再挂回去；看外面点击的那个等面板画出
//   第一帧再挂。ponytail: 排版那一下（几十到几百毫秒）里的点击、滚轮看不到，到点时只按「鼠标键还按着、指针挪远了没」再核一遍；
//   要一下都不漏得接到 Shell/MouseHook 的那条线程上。
// - 弹出来时不拿键盘（WS_EX_NOACTIVATE）：按着那个键再按别的键 = 那个快捷键照常给程序、面板收起；按着它再按住别的修饰键只亮带它们的行
//   （mac F2）；松开那个键、点了外面也收。按的是 Alt / Win / Shift 时，弹出来的那一刻敲一下没分配的 vkE8（Keyboard.TapUnassigned）：
//   不然松开 Alt 会选中程序的菜单栏、松开 Win 会打开开始菜单、单按 Shift 会切输入法的中英文。
// - 点一行 = 执行它（先收起面板，再按读时的位置找回去执行，MenuReader.PressAsync；mac D3）。点面板别处（多半是搜索框）= 留住：
//   面板拿到键盘（这一下是用户点的，系统让它当前台），能搜、↑↓、Enter，松开那个键不收；按列表里有的组合 = 执行那一项，别的 Ctrl / Alt
//   组合只收起（编辑搜索框的照常给搜索框）；Esc 先清空搜索再收起；点了外面、切走了也收（mac D1 D2）。留住时执行之前先把前台还给那个程序。
// - 快捷键页的「显示 App 快捷键」（默认没设；托盘、启动器、主界面里也有这一项）：直接打开成留住的样子（Toggle）；从托盘、主界面点的
//   （前台是任务栏或本 App），用最后一个外部程序（HotKeyBlocker.LastAppWindow）。
// 日志里不写菜单的字、程序名、按了什么键。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal static partial class AppShortcutsHost
{
    /// <summary>单独按住多久开始读菜单：过了「Ctrl + 键」的正常间隔（同 mac readAfter）。</summary>
    private const int ReadAfterMs = 300;

    /// <summary>按着时指针挪出这么远（DIP）就作废（同 mac maxDrift）。</summary>
    private const double MaxDrift = 30;

    /// <summary>不算「程序」的系统窗口：任务栏、桌面（读不到菜单，按着 Ctrl 也不弹）。</summary>
    private static readonly string[] ShellClasses =
    {
        "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "NotifyIconOverflowWindow", "Progman", "WorkerW", "Windows.UI.Core.CoreWindow",
    };

    private static ModifierHold _hold = new();
    private static readonly HashSet<HoldKey> Held = new();
    private static bool _listening;

    /// <summary>这一次按住在做的事（等到点、读菜单）；松开、作废时取消。</summary>
    private static CancellationTokenSource? _pending;

    /// <summary>快捷键打开时读菜单的那一次：和按住的那套分开，松开修饰键不取消它（mac opening）。</summary>
    private static CancellationTokenSource? _opening;

    private static AppShortcutsWindow? _window;

    /// <summary>面板这一次是哪扇窗口的（执行时往它发）。</summary>
    private static IntPtr _shownWindow;

    private static string _shownApp = string.Empty;

    public static bool IsRunning { get; private set; }

    /// <summary>此刻设的那个键（面板上「再按住 Ctrl 试试」、设置页、速查表读它）。</summary>
    public static HoldKey CurrentHoldKey => HoldKeys.Parse(SettingsService.Current.AppShortcutsHoldKey);

    // ---- 起停（插件添加 / 移除）

    public static unsafe void Start()
    {
        if (IsRunning)
        {
            return;
        }

        IsRunning = true;
        Apply();
        Log.Info("app-shortcuts.start");
    }

    public static unsafe void Stop()
    {
        if (!IsRunning)
        {
            return;
        }

        IsRunning = false;
        Apply();
        Cancel();
        _opening?.Cancel();
        _opening = null;
        _window?.HidePanel(restoreForeground: false);
        Log.Info("app-shortcuts.stop");
    }

    /// <summary>设置变了（按住开关）：该听就订键盘、不该听就退订（ShellRuntime 在设置存了之后调）。</summary>
    public static unsafe void Apply()
    {
        var want = IsRunning && SettingsService.Current.AppShortcutsHold;
        if (want == _listening)
        {
            return;
        }

        _listening = want;
        Held.Clear();
        _hold = new ModifierHold();
        Cancel();
        if (want)
        {
            ModifierTapListener.RawKey += OnRawKey;
        }
        else
        {
            ModifierTapListener.RawKey -= OnRawKey;
        }
    }

    // ---- 按住

    /// <summary>真键盘的每一下（UI 线程）：修饰键喂状态机，普通键按下作废这一次、收起没拿键盘的面板。</summary>
    private static unsafe void OnRawKey(uint key, bool up)
    {
        var now = Environment.TickCount64;
        if (HoldKeys.FromVirtualKey(key) is { } modifier)
        {
            // 按住的自动重复：状态没变，不喂
            if (up ? !Held.Remove(modifier) : !Held.Add(modifier))
            {
                return;
            }

            ModifiersChanged(now);
            return;
        }

        if (up)
        {
            return;
        }

        // 按着那个键再按别的键：这一下照常到程序（我们只听），没拿键盘的面板收起
        if (_window is { IsPeeking: true } peeking)
        {
            peeking.HidePanel(restoreForeground: false, fades: true);
        }

        if (_hold.Interrupt(Held.Count > 0, now) is { Began: false })
        {
            Cancel();
        }
    }

    private static unsafe void ModifiersChanged(long now)
    {
        var key = CurrentHoldKey;
        // 弹出来、还没留住，那个键还按着：又按住的修饰键只用来挑亮哪几行（mac F2），面板不收；松开那个键照常交给状态机收起
        if (_window is { IsPeeking: true } peeking && Held.Contains(key))
        {
            peeking.SetHeldModifiers(Held.Where(held => held != key).Select(held => HoldKeys.Name(held)).ToHashSet());
            return;
        }

        switch (_hold.Handle(Held, key, now))
        {
            case { Began: true } began:
                Begin(began.At, key);
                break;
            case { Began: false }:
                Cancel();
                if (_window is { IsPeeking: true } shown)
                {
                    shown.HidePanel(restoreForeground: false, fades: true);
                }

                break;
        }
    }

    /// <summary>这一次按住：从什么时候、哪个键、对着哪扇窗口、指针在哪（物理像素）、这块屏的缩放。</summary>
    private sealed record HoldState(long Since, HoldKey Key, IntPtr Window, int X, int Y, double Scale);

    /// <summary>开始单独按住那个键：0.3 秒起读菜单，到点再确认一遍、弹出来。</summary>
    private static unsafe void Begin(long since, HoldKey key)
    {
        Cancel();
        if (_opening is not null || _window?.IsVisible == true || !SettingsService.Current.AppShortcutsHold)
        {
            return;
        }

        var front = Foreground.Get();
        if (!Allowed(front))
        {
            return;
        }

        PInvoke.GetCursorPos(out var cursor);
        var hold = new HoldState(since, key, (IntPtr)front.Value, cursor.X, cursor.Y, Displays.AtCursor().Scale);
        var cts = new CancellationTokenSource();
        _pending = cts;
        MouseWatch.Start(hold.X, hold.Y, MaxDrift * hold.Scale, inside: null, onBreak: Cancel);
        _ = RunAsync(hold, cts);
    }

    private static async Task RunAsync(HoldState hold, CancellationTokenSource cts)
    {
        try
        {
            await Task.Delay(ReadAfterMs, cts.Token);
            // 被作废的那一次醒来：别再 Cancel，_pending 可能已经是新的一次按住（PLAN-v45 R247，mac 52c83d2e）
            if (_pending != cts)
            {
                return;
            }

            if (!Holding(hold))
            {
                Cancel();
                return;
            }

            var result = await MenuReader.ReadAsync(hold.Window, includesPlain: false, withIcon: true, cts.Token);
            if (cts.IsCancellationRequested || _pending != cts)
            {
                // 这一次已经被作废了（作废的那一方收拾过）；别再 Cancel：_pending 可能已经是新的一次按住（mac 52c83d2e）
                return;
            }

            if (result is null || !Holding(hold))
            {
                Cancel();
                return;
            }

            // 到点前先排好（mac prepare）：排版在 UI 线程上同步做，这时摘掉按住期间的鼠标钩子，排完再挂回去（见文件头）
            MouseWatch.Stop();
            _window ??= new AppShortcutsWindow(Perform, Unwatch);
            _window.Prepare(result, hold.Window, HoldKeys.Name(CurrentHoldKey), openedByKey: false);
            MouseWatch.Start(hold.X, hold.Y, MaxDrift * hold.Scale, inside: null, onBreak: Cancel);
            var left = HoldKeys.Delay(SettingsService.Current.AppShortcutsDelay) - (Environment.TickCount64 - hold.Since);
            if (left > 0)
            {
                await Task.Delay((int)left, cts.Token);
            }

            if (_pending != cts)
            {
                return;
            }

            if (!Holding(hold))
            {
                Cancel();
                return;
            }

            _pending = null;
            MouseWatch.Stop();
            // 松开 Alt / Win / Shift 时不让系统和程序把它当成单按了一下（选中菜单栏、开始菜单、切输入法）
            if (hold.Key != HoldKey.Control)
            {
                Keyboard.TapUnassigned();
            }

            Present(result, hold.Window);
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <summary>
    /// 这一次还算数：那个键还单独按着（这一次没结束过），鼠标键没按着（按着它拖东西），指针没挪远，前台还是那扇窗口，此刻能弹。
    /// 按过键、点过鼠标、滚过滚轮在发生的那一刻就作废了（OnRawKey、MouseWatch）。
    /// </summary>
    private static unsafe bool Holding(HoldState hold)
    {
        if (_hold.Since != hold.Since || Held.Count != 1 || !Held.Contains(hold.Key) || MouseButtonsDown())
        {
            return false;
        }

        PInvoke.GetCursorPos(out var cursor);
        var dx = cursor.X - hold.X;
        var dy = cursor.Y - hold.Y;
        if (Math.Sqrt((dx * dx) + (dy * dy)) > MaxDrift * hold.Scale)
        {
            return false;
        }

        var front = Foreground.Get();
        return (IntPtr)front.Value == hold.Window && Allowed(front);
    }

    private static unsafe bool MouseButtonsDown()
        => (PInvoke.GetAsyncKeyState(0x01) & 0x8000) != 0 || (PInvoke.GetAsyncKeyState(0x02) & 0x8000) != 0 ||
           (PInvoke.GetAsyncKeyState(0x04) & 0x8000) != 0;

    /// <summary>
    /// 能对着这扇窗口弹：不是本 App 的、不是任务栏 / 桌面，截图框选、状态屏没开着，没在「按应用停用快捷键」里停了它，不是全屏游戏。
    /// </summary>
    private static unsafe bool Allowed(HWND front)
    {
        if (front == default || Foreground.IsOurs(front) || ScreenshotSession.IsActive || StatusScreenHost.Active ||
            ShellClasses.Contains(MenuReader.ClassOf((IntPtr)front.Value)))
        {
            return false;
        }

        if (HotKeyBlocker.FullscreenGameNow())
        {
            return false;
        }

        var exe = MenuReader.ExeOf((IntPtr)front.Value) is { } path ? Path.GetFileName(path) : null;
        var known = SettingsDefaults.DefaultHotKeys.Select(definition => definition.Action).ToList();
        return HotKeyBlock.RuleFor(exe, SettingsService.Current.HotKeyBlockedApps, known)?.Blocks(HotKeyActions.AppShortcuts) != true;
    }

    /// <summary>作废这一次按住：不等了、读到一半的不要了、排好没弹的放掉、摘掉鼠标钩子。</summary>
    private static unsafe void Cancel()
    {
        _pending?.Cancel();
        _pending = null;
        _window?.Discard();
        if (_window?.IsPeeking != true)
        {
            MouseWatch.Stop();
        }
    }

    // ---- 面板

    /// <summary>快捷键打开（Toggle）：排好、直接留住（拿键盘，点外面由失去激活收起，不挂钩子）。</summary>
    private static unsafe void Show(MenuReader.Result result, IntPtr window)
    {
        _window ??= new AppShortcutsWindow(Perform, Unwatch);
        _shownWindow = window;
        _shownApp = result.AppName;
        _window.ShowPanel(result, window, HoldKeys.Name(CurrentHoldKey), staying: true, openedByKey: true);
    }

    /// <summary>
    /// 按住到点：把排好的露出来（没拿键盘）。点外面收起、点面板留住（面板自己的 PointerPressed 也认，这里是点在外面那一半）的钩子
    /// 等面板画出第一帧再挂（复查 B2：挂在排版、头一帧之前，UI 线程忙着时整机鼠标跟着卡、钩子会被系统摘掉）。
    /// </summary>
    private static unsafe void Present(MenuReader.Result result, IntPtr window)
    {
        _window ??= new AppShortcutsWindow(Perform, Unwatch);
        _shownWindow = window;
        _shownApp = result.AppName;
        var panel = _window;
        if (panel.IsPrepared)
        {
            panel.Present(staying: false);
        }
        else
        {
            panel.ShowPanel(result, window, HoldKeys.Name(CurrentHoldKey), staying: false, openedByKey: false);
        }

        var frames = 0;
        void OnFrame(object? sender, object e)
        {
            // 第一下是这一帧排版之前，第二下时头一帧已经画出去了
            if (++frames < 2)
            {
                return;
            }

            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= OnFrame;
            if (ReferenceEquals(_window, panel) && panel.IsPeeking)
            {
                MouseWatch.Start(0, 0, double.MaxValue, inside: panel.Contains, onBreak: () => _window?.HidePanel(restoreForeground: false, fades: true));
            }
        }

        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += OnFrame;
    }

    /// <summary>面板收起了、留住了（拿到键盘，点外面由失去激活收起）：摘掉看外面点击的钩子。</summary>
    private static unsafe void Unwatch() => MouseWatch.Stop();

    /// <summary>执行一行：先收起面板（留住的把前台还给那个程序），再按那个菜单项；找不回、用不了的说一声（mac perform / press）。</summary>
    private static async void Perform(MenuShortcut item)
    {
        var target = _shownWindow;
        var app = _shownApp.Length > 0 ? _shownApp : Core.L10n.Id("appShortcuts.thisApp", "这个程序");
        _window?.HidePanel(restoreForeground: true);
        await Press(target, item, app);
    }

    /// <summary>按菜单里的一项（面板里点一行、启动器里菜单项的 Enter）：菜单变了按不了、这一刻用不了就说一声。</summary>
    public static async Task Press(IntPtr target, MenuShortcut item, string app)
    {
        var pressed = await MenuReader.PressAsync(target, item);
        Log.Info($"app-shortcuts.press source={item.Source} result={pressed}");
        switch (pressed)
        {
            case MenuReader.Pressed.Changed:
                NoticeHost.Show(T("没能执行「{0}」", item.Title), T("{0}的菜单变了", app), NoticeTone.Warning);
                break;
            case MenuReader.Pressed.Refused:
                NoticeHost.Show(T("「{0}」现在用不了", item.Title), string.Empty, NoticeTone.Warning);
                break;
        }
    }

    /// <summary>
    /// 快捷键页的「显示 App 快捷键」（托盘、启动器、主界面里同一项）：开着就收起，还在读就不要了，不然读前台程序、直接留住。
    /// 前台是本 App、任务栏时用最后一个外部程序。
    /// </summary>
    public static async void Toggle()
    {
        if (_window?.IsVisible == true)
        {
            _window.HidePanel(restoreForeground: true, fades: true);
            return;
        }

        if (_opening is { } reading)
        {
            reading.Cancel();
            _opening = null;
            return;
        }

        Cancel();
        var window = ToggleTarget();
        if (window == IntPtr.Zero)
        {
            NoticeHost.ShowWith(T("先切到要看的程序，再打开 App 快捷键"), string.Empty, NoticeTone.Normal, Glyphs.Menu, null);
            return;
        }

        var cts = new CancellationTokenSource();
        _opening = cts;
        var result = await MenuReader.ReadAsync(window, includesPlain: false, withIcon: true, cts.Token);
        if (_opening != cts || result is null)
        {
            return;
        }

        _opening = null;
        Show(result, window);
    }

    /// <summary>启动器搜菜单项对着哪扇窗口：呼出启动器之前的前台；是本 App、任务栏、桌面时 0。</summary>
    public static unsafe IntPtr MenuTarget(HWND front)
        => front == default || Foreground.IsOurs(front) || ShellClasses.Contains(MenuReader.ClassOf((IntPtr)front.Value))
            ? IntPtr.Zero
            : (IntPtr)front.Value;

    /// <summary>快捷键打开时对着哪扇窗口：前台；前台是本 App、任务栏、桌面时用最后一个外部程序；都没有给 0。</summary>
    private static unsafe IntPtr ToggleTarget()
    {
        var front = Foreground.Get();
        var window = (IntPtr)front.Value;
        return front == default || Foreground.IsOurs(front) || ShellClasses.Contains(MenuReader.ClassOf(window))
            ? HotKeyBlocker.LastAppWindow
            : window;
    }

    // ---- 鼠标

    /// <summary>
    /// 低级鼠标钩子（只看、不拦，同 Translate/OutsideClickHook 的写法）：按住期间看鼠标键、滚轮、指针挪出 drift（物理像素）——有动静就 onBreak；
    /// 面板没拿键盘地开着时看点在哪——点在外面 onBreak，点在面板上交给面板自己（PointerPressed → 留住）。只在 UI 线程上 Start / Stop，
    /// 回调也在 UI 线程（装钩子的线程），只判断、动作丢回队列。
    /// </summary>
    private static partial class MouseWatch
    {
        private const int WhMouseLl = 14;
        private const int WmMouseMove = 0x0200;
        private const int WmMouseWheel = 0x020A;
        private const int WmMouseHWheel = 0x020E;

        private static IntPtr _hook;
        private static int _x;
        private static int _y;
        private static double _drift;
        private static Func<int, int, bool>? _inside;
        private static Action? _onBreak;
        private static Microsoft.UI.Dispatching.DispatcherQueue? _dispatcher;

        public static unsafe void Start(int x, int y, double drift, Func<int, int, bool>? inside, Action onBreak)
        {
            Stop();
            (_x, _y, _drift, _inside, _onBreak) = (x, y, drift, inside, onBreak);
            _dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
            var module = PInvoke.GetModuleHandle(default(PCWSTR));
            _hook = SetWindowsHookEx(WhMouseLl, (IntPtr)(delegate* unmanaged[Stdcall]<int, WPARAM, LPARAM, LRESULT>)&Callback,
                module, 0);
            if (_hook == IntPtr.Zero)
            {
                Log.Warn($"app-shortcuts.mouse-hook-failed {Marshal.GetLastWin32Error()}");
            }
        }

        public static unsafe void Stop()
        {
            if (_hook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hook);
                _hook = IntPtr.Zero;
            }

            _onBreak = null;
            _inside = null;
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvStdcall) })]
        private static unsafe LRESULT Callback(int code, WPARAM wParam, LPARAM lParam)
        {
            try
            {
                if (code >= 0 && _onBreak is { } onBreak)
                {
                    var message = (int)wParam.Value;
                    var point = *(Point*)lParam.Value;
                    var broke = message switch
                    {
                        WmMouseMove => _inside is null && Math.Sqrt(Math.Pow(point.X - _x, 2) + Math.Pow(point.Y - _y, 2)) > _drift,
                        WmMouseWheel or WmMouseHWheel => _inside is null,
                        // 鼠标键按下（左、右、中、侧键）：按住期间一律作废；面板开着时点在外面才算
                        0x0201 or 0x0204 or 0x0207 or 0x020B => _inside is not { } inside || !inside(point.X, point.Y),
                        _ => false,
                    };
                    if (broke)
                    {
                        _onBreak = null;
                        _dispatcher?.TryEnqueue(() => onBreak());
                    }
                }
            }
            catch
            {
                // 钩子回调里不能抛出去
            }

            return new LRESULT((nint)CallNextHookEx(IntPtr.Zero, code, (IntPtr)wParam.Value, (IntPtr)lParam.Value));
        }

        [StructLayout(LayoutKind.Sequential)]
        private unsafe struct Point
        {
            public int X;
            public int Y;
        }

        [LibraryImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
        private static unsafe partial IntPtr SetWindowsHookEx(int idHook, IntPtr lpfn, IntPtr hmod, uint threadId);

        [LibraryImport("user32.dll", EntryPoint = "UnhookWindowsHookEx", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static unsafe partial bool UnhookWindowsHookEx(IntPtr hook);

        [LibraryImport("user32.dll", EntryPoint = "CallNextHookEx", SetLastError = true)]
        private static unsafe partial IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
    }
}
