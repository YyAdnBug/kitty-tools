// 开着的窗口（PLAN-v55）：窗口切换器和启动器搜窗口共用——列出来、记着前台换过来的先后、切过去、关掉、最小化。都在界面线程上调。
// 列哪些照系统的 Alt+Tab：看得见的顶层窗口，一个程序的主窗口和它的弹出窗口里只列最后用过的那扇（主窗口弹着对话框时列的是对话框，
// 切过去才点得着）；最后用过的是程序自己的浮动面板（工具窗）时往上算它的主人，不然主窗口跟着没了。工具窗、写明点了不激活的不列，
// 写明要上任务栏的一律列。我们自己的浮层都是工具窗，设置、全部便签这些普通窗口照列（同 mac）。
// 藏着的（DWM 的 cloaked）只列在别的虚拟桌面上的；商店应用挂起以后留着的空框也是藏着的，问系统它不在任何桌面上，不列。
// 看不见的也不列：整扇全透明的、只有几个像素大的（有的程序拿这种窗口收消息，偏偏写明了要上任务栏）。
// 列的时候一句都不问别的程序（标题、样式、框都是系统记着的），后台卡住的程序不会拖慢它。卡住的窗口系统另放一扇「没有响应」的替身盖在
// 原来那扇上面（类名 Ghost，归 dwm.exe）：只列替身，程序、先后都按原来那扇认——不然一个程序时有两扇、时有个不认识的程序。
// 同一个程序按 exe 的路径认，不按进程（一个程序常常好几个进程，任务栏也这么分组）；商店应用的框都属于 ApplicationFrameHost，按框上写的
// 应用编号认。名字、商店应用的图标先用启动器扫好的那份（开始菜单里的名字：「记事本」「微信」），没有再读 exe 的说明。
// 最近用过：插件添加着的时候记前台每换一次换到了谁（系统只给得出窗口的前后，置顶的永远在最前，说不准谁刚用过）。
// 日志只写做了什么、成没成，不写标题、程序名。
// ponytail: 名单里的商店应用，插件启动后还没露着被列到过就最小化了的，框里没有它自己那扇窗口，认不出 exe，会照列；真有人提再另找它的 exe。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml.Media;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;

namespace KittyTools;

internal static unsafe partial class OpenWindows
{
    /// <summary>一个程序：名字、exe 完整路径（取不到是 null）、开始菜单里的 logo（只有商店应用有）。</summary>
    internal sealed record App(string Name, string? Exe, byte[]? Logo);

    private const int GwlStyle = -16;
    private const int GwlExStyle = -20;

    /// <summary>顶层窗口给的是它的所有者（子窗口才是父窗口）。</summary>
    private const int GwlOwner = -8;

    private const long WsMinimizeBox = 0x00020000;
    private const long WsMaximizeBox = 0x00010000;
    private const long WsExTopmost = 0x00000008;
    private const long WsExTransparent = 0x00000020;
    private const long WsExToolWindow = 0x00000080;
    private const long WsExAppWindow = 0x00040000;
    private const long WsExNoActivate = 0x08000000;
    private const long WsExLayered = 0x00080000;

    /// <summary>边比这还短的（DIP）当看不见。mac 不到 100 的都不列，那是滤系统报上来的碎窗口；Windows 上有的播放器迷你条就这么矮，照系统列。</summary>
    private const double SmallestSide = 16;

    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;

    /// <summary>不等对方处理完（它可能卡着）。</summary>
    private const uint SwpAsync = 0x4000;

    private const uint WmClose = 0x0010;
    private const int SwMaximize = 3;
    private const int SwShowMinNoActive = 7;
    private const int SwRestore = 9;

    /// <summary>记多少扇（够用就行：关掉了的句柄也占着位置）。</summary>
    private const int RecentLimit = 256;

    /// <summary>列到过的程序（SwitcherEntry.App → 名字、exe、logo），每列一次更新一遍。</summary>
    private static readonly Dictionary<string, App> Apps = new(StringComparer.Ordinal);

    /// <summary>前台换过来的先后，最近的在前；记的是最上面的主人（在它的对话框里待过也算它）。</summary>
    private static readonly List<nint> Recent = new();

    private static bool _tracking;
    private static List<IntPtr>? _found;

    // ---- 最近用过

    /// <summary>记不记前台换过来的先后（窗口切换器插件添加 / 移除）。</summary>
    public static void Track(bool on)
    {
        if (on == _tracking)
        {
            return;
        }

        _tracking = on;
        if (on)
        {
            HotKeyBlocker.ForegroundChanged += Touch;
            Touch((IntPtr)Foreground.Get().Value);
        }
        else
        {
            HotKeyBlocker.ForegroundChanged -= Touch;
            Recent.Clear();
            Apps.Clear();
        }
    }

    private static void Touch(IntPtr window)
    {
        var root = RootOf(window);
        if (root == IntPtr.Zero)
        {
            return;
        }

        Recent.Remove(root);
        Recent.Insert(0, root);
        if (Recent.Count > RecentLimit)
        {
            Recent.RemoveAt(Recent.Count - 1);
        }
    }

    /// <summary>按最近用过排（规则在 Core SwitcherRules）：windows 是 List 给的，从上到下。</summary>
    public static List<SwitcherEntry> Ordered(IReadOnlyList<SwitcherEntry> windows, bool tuckedLast = false)
    {
        // 前台换过来的通知可能还没到：先把此刻的前台挪到最前
        Touch((IntPtr)Foreground.Get().Value);
        var byRoot = windows.ToLookup(window => (nint)RootOf(window.Id), window => window.Id);
        var ranks = SwitcherRules.Ranks(windows, Recent.SelectMany(root => byRoot[root]).ToList());
        return SwitcherRules.Ordered(windows, ranks, SwitcherRules.RecentApps(windows, ranks), tuckedLast);
    }

    /// <summary>window（前台那扇之类）在列出来的里面是哪一扇：它自己，或者和它同一个主人的。</summary>
    public static SwitcherEntry? Find(IReadOnlyList<SwitcherEntry> windows, IntPtr window)
    {
        var root = RootOf(window);
        return root == IntPtr.Zero ? null : windows.FirstOrDefault(entry => RootOf(entry.Id) == root);
    }

    private static IntPtr RootOf(IntPtr window) => window == IntPtr.Zero ? IntPtr.Zero : GetAncestor(Real(window), 3 /* GA_ROOTOWNER */);

    /// <summary>「没有响应」的替身 → 它顶着的那扇；别的窗口给它自己。</summary>
    private static IntPtr Real(IntPtr window) => Counterpart(window, ghost: true) is var real && real != IntPtr.Zero ? real : window;

    /// <summary>ghost：window 是替身，问它顶着谁；不是：window 卡住了，问它的替身是谁。没有是 0。</summary>
    private static IntPtr Counterpart(IntPtr window, bool ghost)
    {
        try
        {
            return ghost ? HungWindowFromGhostWindow(window) : GhostWindowFromHungWindow(window);
        }
        catch (EntryPointNotFoundException)
        {
            // 系统没写在文档里的两个函数（Vista 起一直有）：哪天没了就当没有替身
            return IntPtr.Zero;
        }
    }

    // ---- 列

    /// <summary>此刻开着的窗口，从上到下。excluded：不列的程序（exe 文件名，同别的名单）。</summary>
    public static List<SwitcherEntry> List(IReadOnlyList<string> excluded)
    {
        var found = new List<IntPtr>();
        _found = found;
        EnumWindows((IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)&Collect, IntPtr.Zero);
        _found = null;

        var catalog = Catalog();
        var processes = new Dictionary<uint, string>();
        var result = new List<SwitcherEntry>();
        void* desktops = null;
        try
        {
            foreach (var window in found)
            {
                // 卡住的窗口由它的替身来列；替身列不列、算哪个程序照原来那扇
                var real = Real(window);
                if (Counterpart(window, ghost: false) != IntPtr.Zero || !Switchable(real) || IsClear(window) ||
                    StateOf(window, ref desktops) is not { } state)
                {
                    continue;
                }

                var frame = FrameOf(window);
                if (state != SwitcherState.Minimized && Math.Min(frame.Width, frame.Height) < SmallestSide * GetDpiForWindow(window) / 96)
                {
                    continue;
                }

                var key = AppOf(real, processes, catalog);
                var app = Apps[key];
                if (!ClipboardSourceRules.IsExcluded(app.Exe, excluded))
                {
                    result.Add(new SwitcherEntry(window, key, app.Name, TitleOf(window), state, frame));
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"windows.list-failed {ex.GetType().Name}");
        }
        finally
        {
            if (desktops != null)
            {
                ((delegate* unmanaged[Stdcall]<void*, uint>)(*(void***)desktops)[2])(desktops);
            }
        }

        return result;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvStdcall) })]
    private static int Collect(IntPtr window, IntPtr data)
    {
        try
        {
            if (IsWindowVisible(window))
            {
                _found?.Add(window);
            }
        }
        catch
        {
            // 枚举回调里不能抛。
        }

        return 1;
    }

    /// <summary>系统的 Alt+Tab 列不列它（见文件头）。</summary>
    private static bool Switchable(IntPtr window)
    {
        if (RunningProcesses.IsShellWindow(window))
        {
            return false;
        }

        var style = (long)GetWindowLongPtrW(window, GwlExStyle);
        if ((style & WsExAppWindow) != 0)
        {
            return true;
        }

        if ((style & (WsExToolWindow | WsExNoActivate)) != 0)
        {
            return false;
        }

        // 最后用过的那扇藏起来了、是工具窗：它自己不列，往上找到列得出来的主人
        var last = GetLastActivePopup(RootOf(window));
        for (var step = 0; step < 16 && last != IntPtr.Zero && last != window; step++)
        {
            if (IsWindowVisible(last) && ((long)GetWindowLongPtrW(last, GwlExStyle) & (WsExToolWindow | WsExNoActivate)) == 0)
            {
                break;
            }

            last = GetWindowLongPtrW(last, GwlOwner);
        }

        return last == window;
    }

    /// <summary>整扇全透明：看得见的样式、什么都看不见。</summary>
    private static bool IsClear(IntPtr window)
        => ((long)GetWindowLongPtrW(window, GwlExStyle) & WsExLayered) != 0 &&
           GetLayeredWindowAttributes(window, out _, out var alpha, out var flags) && (flags & 0x2 /* LWA_ALPHA */) != 0 && alpha == 0;

    /// <summary>露着 / 已最小化 / 在别的桌面；藏着又不在别的桌面上的（商店应用的空框）给 null，不列。</summary>
    private static SwitcherState? StateOf(IntPtr window, ref void* desktops)
    {
        if (DwmGetWindowAttribute(window, 14 /* DWMWA_CLOAKED */, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
        {
            return (cloaked & 2 /* DWM_CLOAKED_SHELL */) != 0 && OnOtherDesktop(window, ref desktops) ? SwitcherState.Elsewhere : null;
        }

        return IsIconic(window) ? SwitcherState.Minimized : SwitcherState.Shown;
    }

    /// <summary>
    /// 在别的虚拟桌面上（系统公开的 IVirtualDesktopManager）：不在这个桌面，又说得出在哪个桌面。desktops 是用到才建的那一个对象，
    /// 列完放掉——资源管理器重启以后老的就问不动了。
    /// </summary>
    private static bool OnOtherDesktop(IntPtr window, ref void* desktops)
    {
        if (desktops == null)
        {
            var clsid = new Guid("AA509086-5CA9-4C25-8F95-589D3C07B48A");
            var iid = new Guid("A5CD92FF-29BE-454C-8D04-D82879FB3F1B");
            void* created = null;
            if (PInvoke.CoCreateInstance(&clsid, null, CLSCTX.CLSCTX_INPROC_SERVER, &iid, &created).Failed || created == null)
            {
                return false;
            }

            desktops = created;
        }

        var self = desktops;
        var table = *(void***)self;
        var here = 0;
        var desktop = Guid.Empty;
        return ((delegate* unmanaged[Stdcall]<void*, IntPtr, int*, int>)table[3])(self, window, &here) >= 0 && here == 0 &&
               ((delegate* unmanaged[Stdcall]<void*, IntPtr, Guid*, int>)table[4])(self, window, &desktop) >= 0 && desktop != Guid.Empty;
    }

    /// <summary>
    /// 看得见的框（物理像素）；最小化着的是还原以后的（还原成最大化的算那块屏的工作区）。还原以后的框按工作区坐标记，
    /// 任务栏在上边、左边时差一截——只拿来看比例、算在哪块屏上，不换算。
    /// </summary>
    private static RectD FrameOf(IntPtr window)
    {
        if (!IsIconic(window))
        {
            return DwmGetWindowAttribute(window, 9 /* DWMWA_EXTENDED_FRAME_BOUNDS */, out Rect frame, Marshal.SizeOf<Rect>()) == 0
                ? RectD.FromLtrb(frame.Left, frame.Top, frame.Right, frame.Bottom)
                : default;
        }

        if (RestoresToMaximized(window, out var normal))
        {
            var work = Displays.AtWindow(new HWND((void*)window)).Work;
            return RectD.FromLtrb(work.Left, work.Top, work.Right, work.Bottom);
        }

        return RectD.FromLtrb(normal.Left, normal.Top, normal.Right, normal.Bottom);
    }

    private static bool RestoresToMaximized(IntPtr window, out Rect normal)
    {
        var placement = new Placement { Length = (uint)Marshal.SizeOf<Placement>() };
        normal = GetWindowPlacement(window, ref placement) ? placement.Normal : default;
        return (placement.Flags & 2 /* WPF_RESTORETOMAXIMIZED */) != 0;
    }

    private static string TitleOf(IntPtr window)
    {
        var buffer = stackalloc char[512];
        var length = GetWindowTextW(window, buffer, 512);
        return length <= 0 ? string.Empty : new string(buffer, 0, length).ReplaceLineEndings(" ").Trim();
    }

    // ---- 是哪个程序

    /// <summary>启动器扫好的应用：商店应用按编号（aumid:…），桌面应用按 exe（几个快捷方式指着同一个 exe 的认不准，不用）。</summary>
    private static Dictionary<string, LauncherItem?> Catalog()
    {
        var result = new Dictionary<string, LauncherItem?>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in AppCatalog.Instance?.Apps ?? Array.Empty<LauncherItem>())
        {
            if (item.AliasKey is { } key && key.StartsWith("aumid:", StringComparison.Ordinal))
            {
                result[key] = item;
            }
            else if (item.ResolvedExe is { Length: > 0 } exe)
            {
                result[exe] = result.ContainsKey(exe) ? null : item;
            }
        }

        return result;
    }

    /// <summary>窗口是哪个程序的：给 SwitcherEntry.App 用的键，名字、exe、logo 记进 Apps。</summary>
    private static string AppOf(IntPtr window, Dictionary<uint, string> processes, Dictionary<string, LauncherItem?> catalog)
    {
        if (MenuReader.ClassOf(window) == "ApplicationFrameWindow" && WindowAppId(window) is { } frameId)
        {
            var store = "aumid:" + frameId.ToLowerInvariant();
            // 最小化、挂起时里面那扇不在框里，给出来的是框自己的程序：不算
            var inner = MenuReader.ExeOf(window);
            Remember(store, inner?.EndsWith(@"\ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase) == true ? null : inner,
                catalog.GetValueOrDefault(store));
            return store;
        }

        GetWindowThreadProcessId(window, out var pid);
        if (processes.TryGetValue(pid, out var known))
        {
            return known;
        }

        var exe = ClipboardFormats.ProcessImage(pid);
        var key = exe?.ToLowerInvariant() ?? $"pid:{pid}";
        // 记事本、终端、画图这些是装在 WindowsApps 里的桌面程序：开始菜单里的名字和图标按应用编号找
        var item = exe is null ? null
            : exe.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) && ProcessAppId(pid) is { } id ? catalog.GetValueOrDefault("aumid:" + id)
            : catalog.GetValueOrDefault(exe);
        Remember(key, exe, item);
        processes[pid] = key;
        return key;
    }

    private static void Remember(string key, string? exe, LauncherItem? item)
    {
        Apps.TryGetValue(key, out var before);
        var name = item?.Title ?? before?.Name ?? (exe is null ? string.Empty : ClipboardFormats.DisplayName(exe));
        // 桌面应用的图标现取 exe 里的（按要的尺寸，清楚）；扫好的那张是启动器的尺寸
        var logo = item?.AliasKey?.StartsWith("aumid:", StringComparison.Ordinal) == true ? item.IconData : null;
        Apps[key] = new App(name, exe ?? before?.Exe, logo ?? before?.Logo);
    }

    /// <summary>截图自检：编的窗口也要有真的图标和名字；给出 SwitcherEntry.App 用的键。</summary>
    internal static string RememberForProbe(string exe)
    {
        var key = exe.ToLowerInvariant();
        Remember(key, exe, null);
        return key;
    }

    /// <summary>商店应用的框上写着的应用编号；没写、读不到是 null。</summary>
    private static string? WindowAppId(IntPtr window)
    {
        var iid = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"); // IPropertyStore
        void* store = null;
        if (SHGetPropertyStoreForWindow(window, &iid, &store) < 0 || store == null)
        {
            return null;
        }

        var table = *(void***)store;
        var key = new PropertyKey { Format = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 }; // System.AppUserModel.ID
        var value = default(PropVariant);
        try
        {
            return ((delegate* unmanaged[Stdcall]<void*, PropertyKey*, PropVariant*, int>)table[5])(store, &key, &value) >= 0 &&
                   value.Type == 31 /* VT_LPWSTR */ && value.Text != null && new string(value.Text) is { Length: > 0 } id
                ? id
                : null;
        }
        finally
        {
            PropVariantClear(&value);
            ((delegate* unmanaged[Stdcall]<void*, uint>)table[2])(store);
        }
    }

    /// <summary>打包的桌面程序的应用编号；不是打包的是 null。</summary>
    private static string? ProcessAppId(uint pid)
    {
        var process = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, 0, pid);
        if (process == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var buffer = stackalloc char[256];
            var length = 256u;
            return GetApplicationUserModelId(process, &length, buffer) == 0 && length > 1 ? new string(buffer, 0, (int)length - 1) : null;
        }
        finally
        {
            CloseHandle(process);
        }
    }

    /// <summary>列到过的一个程序（启动器那一行的图标用）；没列到过是 null。</summary>
    public static App? AppFor(string key) => Apps.GetValueOrDefault(key);

    /// <summary>程序图标，画成 dip 大；已经有就直接给，没有先给 null、取到了回调（取不到就一直没有）。</summary>
    public static ImageSource? Icon(string key, double scale, double dip, Action<ImageSource> ready)
        => Apps.GetValueOrDefault(key) is { } app && (app.Exe is not null || app.Logo is not null)
            ? ClipIcons.WindowIcon(key, app.Exe, app.Logo, scale, dip, ready)
            : null;

    // ---- 动它

    public static bool Exists(IntPtr window) => IsWindow(window);

    /// <summary>
    /// 切过去：最小化着的先还原，在别的桌面上的系统会跟着换过去（没换的跟一会儿，见 Follow）；这个桌面上的过一会儿再看一眼压没压着
    /// （见 RaiseLater）。窗口已经关了是 false。以管理员身份运行的
    /// 窗口我们还原不了，换系统自己切窗口的那个接口；普通办法没能把它拿到最前时也用它再来一次。
    /// </summary>
    public static bool Focus(IntPtr window)
    {
        _following?.Stop();
        if (!IsWindow(window))
        {
            return false;
        }

        var away = IsCloaked(window);
        if (IsIconic(window) && !ShowWindowAsync(window, SwRestore))
        {
            SwitchToThisWindow(window, 1);
        }

        var reached = Foreground.Restore(new HWND((void*)window));
        if (!reached)
        {
            SwitchToThisWindow(window, 1);
            reached = (IntPtr)Foreground.Get().Value == window;
        }

        if (_tracking && reached)
        {
            // 前台换过来的通知晚一点才到，马上又按一次时先后就对了（mac recency.used）
            Touch(window);
        }

        if (away)
        {
            Follow(window);
        }
        else if (reached)
        {
            RaiseLater(window);
        }

        return reached;
    }

    private static Microsoft.UI.Dispatching.DispatcherQueueTimer? _following;

    /// <summary>
    /// 切到前台了、键盘也在它身上，却还被别的程序的窗口压着（对面程序自己又往上抬了一次）：0.15 秒后看一眼，压着就再抬一次
    /// （PLAN-v76 R543，mac WindowFollow.raiseIfCovered）。用户这时已经去了别处、又切了另一扇就不动。
    /// </summary>
    private static void RaiseLater(IntPtr window)
    {
        var timer = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread().CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(150);
        timer.IsRepeating = false;
        timer.Tick += (_, _) =>
        {
            if (RootOf((IntPtr)Foreground.Get().Value) != RootOf(window) || !SwitcherRules.IsCovered(window, InFront()))
            {
                return;
            }

            // 它就是前台那扇，只是叠放的先后不对：只换先后；以管理员身份运行的窗口系统不让我们动，用系统自己切窗口的那个接口
            if (!SetWindowPos(window, IntPtr.Zero /* HWND_TOP */, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoActivate | SwpAsync))
            {
                SwitchToThisWindow(window, 1);
            }

            Log.Warn("windows.raise-again");
        };
        _following = timer;
        timer.Start();
    }

    /// <summary>此刻屏上的普通窗口，从最前到最后（置顶的、工具窗、点得穿的、看不见的不算：它们本来就在上面，或者挡不住什么）。</summary>
    private static List<(nint Id, uint Process, RectD Frame)> InFront()
    {
        var found = new List<IntPtr>();
        _found = found;
        EnumWindows((IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)&Collect, IntPtr.Zero);
        _found = null;
        var result = new List<(nint Id, uint Process, RectD Frame)>();
        foreach (var window in found)
        {
            const long skipped = WsExTopmost | WsExTransparent | WsExToolWindow | WsExNoActivate;
            if (((long)GetWindowLongPtrW(window, GwlExStyle) & skipped) == 0 && !IsIconic(window) && !IsCloaked(window) && !IsClear(window))
            {
                GetWindowThreadProcessId(window, out var process);
                result.Add((window, process, FrameOf(window)));
            }
        }

        return result;
    }

    /// <summary>
    /// 刚切到别的桌面上的一扇：每 0.1 秒看它露出来没有（照 mac WindowFollow）。0.6 秒还没露出来再切一次，1.5 秒还没有响一声；
    /// 它到过前台、用户又去了别的窗口就不管了。
    /// </summary>
    private static void Follow(IntPtr window)
    {
        var tick = 0;
        var wasFront = false;
        _following?.Stop();
        var timer = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread().CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(100);
        timer.Tick += (sender, _) =>
        {
            tick++;
            var front = RootOf((IntPtr)Foreground.Get().Value) == RootOf(window);
            if (!IsWindow(window) || !IsCloaked(window) || (wasFront && !front))
            {
                sender.Stop();
                Log.Info($"windows.follow tick={tick} arrived={IsWindow(window) && !IsCloaked(window)}");
                return;
            }

            wasFront |= front;
            if (tick == 6)
            {
                SwitchToThisWindow(window, 1);
            }
            else if (tick >= 15)
            {
                sender.Stop();
                Log.Warn($"windows.follow-stuck front={front}");
                SystemSound.Beep();
            }
        };
        _following = timer;
        timer.Start();
    }

    /// <summary>系统把它藏着（在别的虚拟桌面上、商店应用挂起了）。</summary>
    internal static bool IsCloaked(IntPtr window)
        => DwmGetWindowAttribute(window, 14 /* DWMWA_CLOAKED */, out int cloaked, sizeof(int)) == 0 && cloaked != 0;

    /// <summary>不切了，前台还给原来那扇；它已经关了、（刚才）最小化了就不管，由系统挑下一扇。</summary>
    public static void GiveBack(IntPtr window)
    {
        if (IsWindow(window) && !IsIconic(window))
        {
            Foreground.Restore(new HWND((void*)window));
        }
    }

    /// <summary>请它关掉（同点它的关闭钮，没存的由它自己问）；系统不让（管理员窗口）、已经没了是 false。</summary>
    public static bool Close(IntPtr window) => PostMessageW(window, WmClose, IntPtr.Zero, IntPtr.Zero);

    /// <summary>最小化；没有最小化钮的（多半是对话框，缩下去就是左下角一小条）不动它，给 false。</summary>
    public static bool Minimize(IntPtr window) => Has(window, WsMinimizeBox) && ShowWindowAsync(window, SwShowMinNoActive);

    /// <summary>还原，不管原来是最小化还是最大化。</summary>
    public static bool Restore(IntPtr window) => ShowWindowAsync(window, SwRestore);

    /// <summary>最大化着就还原，不是就最大化；不能最大化的给 false。</summary>
    public static bool ToggleMaximized(IntPtr window) => Has(window, WsMaximizeBox) && ShowWindowAsync(window, IsZoomed(window) ? SwRestore : SwMaximize);

    private static bool Has(IntPtr window, long style) => ((long)GetWindowLongPtrW(window, GwlStyle) & style) != 0;

    // ---- 活缩略图要的

    /// <summary>
    /// 窗口四周看不见的边（拉大小用的）占整扇的几分之几：缩略图连它一起给，画出来是一圈空的，按这个裁掉。用比例不用像素——
    /// 自己不管缩放的程序，系统给的缩略图是没放大的尺寸，和我们量到的不是同一种像素。
    /// </summary>
    public static (double Left, double Top, double Right, double Bottom) Insets(IntPtr window)
    {
        if (IsIconic(window))
        {
            // 最小化着的量不到：按还原以后的大小估（最大化的四周各伸出去一圈，别的左、右、下）
            var maximized = RestoresToMaximized(window, out var normal);
            var dpi = GetDpiForWindow(window);
            double edge = GetSystemMetricsForDpi(32 /* SM_CXSIZEFRAME */, dpi) + GetSystemMetricsForDpi(92 /* SM_CXPADDEDBORDER */, dpi);
            var work = Displays.AtWindow(new HWND((void*)window)).Work;
            double width = maximized ? work.Width + (edge * 2) : normal.Right - normal.Left;
            double height = maximized ? work.Height + (edge * 2) : normal.Bottom - normal.Top;
            return width > edge * 4 && height > edge * 4
                ? maximized ? (edge / width, edge / height, edge / width, edge / height) : ((edge - 1) / width, 0, (edge - 1) / width, (edge - 1) / height)
                : default;
        }

        if (!GetWindowRect(window, out var outer) || outer.Right <= outer.Left || outer.Bottom <= outer.Top ||
            DwmGetWindowAttribute(window, 9, out Rect frame, Marshal.SizeOf<Rect>()) != 0)
        {
            return default;
        }

        double wide = outer.Right - outer.Left;
        double tall = outer.Bottom - outer.Top;
        var insets = ((frame.Left - outer.Left) / wide, (frame.Top - outer.Top) / tall, (outer.Right - frame.Right) / wide, (outer.Bottom - frame.Bottom) / tall);
        // 窗口正在动时两边读到的不是同一刻，离谱的当没有
        static bool Sane(double share) => share is >= 0 and < 0.2;
        return Sane(insets.Item1) && Sane(insets.Item2) && Sane(insets.Item3) && Sane(insets.Item4) ? insets : default;
    }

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

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid Format;
        public uint Id;
    }

    /// <summary>PROPVARIANT（64 位上 24 字节），只读字符串那一种。</summary>
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropVariant
    {
        [FieldOffset(0)]
        public ushort Type;

        [FieldOffset(8)]
        public char* Text;
    }

    [LibraryImport("user32.dll")]
    private static partial int EnumWindows(IntPtr callback, IntPtr data);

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
    private static partial IntPtr GetAncestor(IntPtr window, uint flags);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetLastActivePopup(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetWindowLongPtrW(IntPtr window, int index);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(IntPtr window, out uint pid);

    [LibraryImport("user32.dll")]
    private static partial int GetWindowTextW(IntPtr window, char* text, int size);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(IntPtr window, out Rect rect);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowPlacement(IntPtr window, ref Placement placement);

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetricsForDpi(int index, uint dpi);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindowAsync(IntPtr window, int command);

    [LibraryImport("user32.dll")]
    private static partial void SwitchToThisWindow(IntPtr window, int altTab);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    private static partial IntPtr HungWindowFromGhostWindow(IntPtr ghost);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GhostWindowFromHungWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetLayeredWindowAttributes(IntPtr window, out uint key, out byte alpha, out uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr window, int attribute, out Rect value, int size);

    [LibraryImport("shell32.dll")]
    private static partial int SHGetPropertyStoreForWindow(IntPtr window, Guid* iid, void** store);

    [LibraryImport("ole32.dll")]
    private static partial int PropVariantClear(PropVariant* value);

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr OpenProcess(uint access, int inherit, uint pid);

    [LibraryImport("kernel32.dll")]
    private static partial int CloseHandle(IntPtr handle);

    [LibraryImport("kernel32.dll")]
    private static partial int GetApplicationUserModelId(IntPtr process, uint* length, char* id);
}
