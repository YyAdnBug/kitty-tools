// 读前台程序的菜单、执行其中一项（插件「App 快捷键」和启动器搜菜单项，PLAN-v32；照 mac AppShortcuts/MenuShortcuts.swift 的 read / press，
// mac 走辅助功能 AXMenuBar，Windows 两路）：
// - 经典菜单（GetMenu：Win32、MFC 这类程序）：GetMenuItemInfo 一级级读，文字里 Tab 后面就是快捷键（Core MenuText.Classic）。
//   不发消息、只读窗口管理器里的菜单，对方卡住也不会卡我们；不发 WM_INITMENUPOPUP，所以靠它现做的子菜单（最近的文件）读到的是上次的样子。
// - UI Automation（没有经典菜单的：WinForms 的 MenuStrip、Qt、WPF……）：在窗口里往下找第一个菜单栏（跳过标题栏的系统菜单栏，
//   不进网页、编辑框、列表），读它下面已经建好的菜单项（Name、AcceleratorKey）。WPF、WinUI 的子菜单要打开才建，这时只读得到顶层
//   菜单名，算「没有能读的菜单」。浏览器和 Electron 的窗口（Chrome_WidgetWin_*、MozillaWindowClass）不问：问一次它们就为我们一直开着
//   辅助功能（变慢，同截图识别元素 PLAN-v26 S6 的取舍），它们也大多没有菜单栏。AccessKey（菜单开着时按的那个字母）不算快捷键、不收。
// - 有经典菜单的就不再问 UI Automation（它那边只多一份同样的顶层菜单名，白花时间）；结果照样过一遍 MenuText.Merge 去重。
// - 都在线程池上跑：UI Automation 要 MTA（同 ElementFinder）、连接 / 一次调用都设了时限；整次 1 秒封顶（mac budget），
//   到点没读完的列读到的那些、标「没读完」。每个菜单最多看 300 项、子菜单最多往下 3 层（同 mac）。
// - 执行（PressAsync）：按读时记下的位置一级级找回去、标题对得上才执行（读完之后菜单变了就不执行，同 mac）。经典菜单先像菜单要打开时
//   那样发 WM_INITMENU / WM_INITMENUPOPUP 让程序更新这一刻能不能用（MFC 这些就是这时更新灰不灰），灰着的不执行（「现在用不了」），
//   再 PostMessage WM_COMMAND（不等它回话：会弹对话框的命令要等对话框关了才回）；UI Automation 的调 Invoke。
// - 0.6.0 真机反馈「每个应用都读不到」：Windows 11 自带的记事本、画图是 WinUI 的菜单栏（下拉要打开才建，只读得到「文件 编辑 查看」），
//   资源管理器没有菜单栏，浏览器、Electron 不问——上面两路在一台 Windows 11 上几乎什么都读不到。另加两路（都不打开菜单、不发消息）：
//   · 窗口里带快捷键的按钮：找菜单栏的那一趟广度优先顺手看每个按钮类的元素（按钮、拆分按钮、菜单项、单选、复选、链接），
//     AcceleratorKey 有、或名字 / 提示末尾括着「(Ctrl+X)」的收进来（Core MenuText.Control），面板里一组「窗口里的按钮」；
//     执行时同样再走一趟、第几个、标题和快捷键对得上才按（Invoke，单选的 Select、开关的 Toggle）。这一趟最多看 600 个元素、往下 10 层、
//     占整次时限的 6 成，看不完不算「没读完」（只少列几个按钮）。
//   · 自带的常用快捷键表（Core AppShortcutsCatalog：资源管理器、记事本、画图、Chromium 系浏览器，只在没有经典菜单时）：执行时把那个组合
//     按一遍（先等修饰键松开，同粘贴的 Ctrl+V）——整个插件里只有这一路发按键。
// - Windows 11 的 UWP 程序前台是 ApplicationFrameHost 的框，程序名取框里那扇 CoreWindow 的进程。
// 日志里不写菜单的字；诊断记 exe 的文件名（不带路径）、走了哪一路、各路几条、错误的类型。
using System.Diagnostics;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal static partial class MenuReader
{
    /// <summary>整次读的上限（毫秒，同 mac budget 1 秒）。</summary>
    public const int BudgetMs = 1000;

    /// <summary>子菜单最多往下几层；一个菜单最多看多少项（同 mac）。</summary>
    private const int MaxDepth = 3;
    private const int MaxItems = 300;

    /// <summary>
    /// UI Automation 找菜单栏、看按钮时最多问多少个元素、往下几层（菜单栏一般在头两三层；画图工具栏里的按钮在第 7 层）；
    /// 这一趟占整次时限的几成（剩下的给读菜单栏）。
    /// </summary>
    private const int MaxVisited = 600;
    private const int MaxSearchDepth = 10;
    private const double ScanShare = 0.6;

    private const uint MiimState = 0x1;
    private const uint MiimId = 0x2;
    private const uint MiimSubmenu = 0x4;
    private const uint MiimString = 0x40;
    private const uint MiimFtype = 0x100;
    private const uint MftSeparator = 0x800;
    private const uint MfsDisabled = 0x3;
    private const uint WmCommand = 0x0111;
    private const int WmInitMenu = 0x0116;
    private const int WmInitMenuPopup = 0x0117;
    private const uint SmtoAbortIfHung = 0x0002;

    private static readonly string[] BrowserClasses = { "Chrome_WidgetWin_1", "Chrome_WidgetWin_0", "MozillaWindowClass" };

    /// <summary>执行的结果（mac Pressed）：执行了 / 找不回那一项（菜单变了）/ 程序没接（这一刻用不了、以管理员身份运行）。</summary>
    public enum Pressed
    {
        Pressed,
        Changed,
        Refused,
    }

    /// <summary>
    /// 一次读到的：菜单、程序名、exe 路径、程序图标（PNG，面板顶上那个；线程池上取，ShellIcons 在 UI 线程上会锁死）。
    /// ButtonsSeen：UI Automation 那一趟看到几个带快捷键的按钮（和别的路重了的合的时候去掉，这是去之前的数；自检看它）。
    /// </summary>
    public sealed record Result(MenuReading Reading, string AppName, string? ExePath, byte[]? Icon)
    {
        public int ButtonsSeen { get; init; }
    }

    /// <summary>hwnd 所在的顶层窗口（菜单挂在它上面）。</summary>
    public static unsafe IntPtr RootOf(IntPtr hwnd)
    {
        var root = PInvoke.GetAncestor(new HWND((void*)hwnd), GET_ANCESTOR_FLAGS.GA_ROOT);
        return root == default ? hwnd : (IntPtr)root.Value;
    }

    /// <summary>
    /// 窗口所属进程的 exe 完整路径；取不到 null。UWP 程序的框（ApplicationFrameWindow）属于 ApplicationFrameHost，取框里那扇 CoreWindow 的进程
    /// （计算器、设置这类；不然面板顶上写的是「Application Frame Host」，按应用停用也认不出）。
    /// </summary>
    public static unsafe string? ExeOf(IntPtr window)
    {
        var owner = window;
        if (ClassOf(window) == "ApplicationFrameWindow" &&
            FindWindowExW(window, IntPtr.Zero, "Windows.UI.Core.CoreWindow", null) is var core && core != IntPtr.Zero)
        {
            owner = core;
        }

        return ClipboardFormats.ProcessImage(Foreground.PidOf(new HWND((void*)owner)));
    }

    private static unsafe bool IsWindow(IntPtr window) => PInvoke.IsWindow(new HWND((void*)window));

    /// <summary>
    /// 读 hwnd 那扇窗口（取它的顶层窗口）的菜单。includesPlain：没有快捷键的项也收（启动器搜菜单项）；App 快捷键的面板只要有快捷键的。
    /// withIcon：顺手取程序图标（面板要，启动器的行按 exe 路径自己取）。取消了给 null。
    /// </summary>
    public static async Task<Result?> ReadAsync(IntPtr hwnd, bool includesPlain, bool withIcon, CancellationToken token)
    {
        var watch = Stopwatch.StartNew();
        var window = RootOf(hwnd);
        var exe = ExeOf(window);
        var name = exe is null ? string.Empty : ClipboardFormats.DisplayName(exe);
        var file = exe is null ? "?" : Path.GetFileName(exe);
        try
        {
            Task<byte[]?>? icon = null;
            if (withIcon && exe is { } path)
            {
                var scale = Displays.AtCursor().Scale;
                icon = Task.Run(() => ShellIcons.LoadPng(path, scale, 28), token);
            }

            var classic = await Task.Run(() => ReadClassic(window, includesPlain), token);
            MenuReading reading;
            string route;
            var (menus, catalogCount, controls) = (0, 0, 0);
            if (classic.HasBar)
            {
                route = "classic";
                reading = new MenuReading(MenuText.Merge(classic.Items, Array.Empty<MenuShortcut>()));
                menus = reading.Shortcuts.Count;
            }
            else
            {
                // 没有经典菜单：Windows 自带的程序、浏览器先拿自带的表，再看 UI Automation 读得到什么（浏览器不问）
                var catalog = AppShortcutsCatalog.For(exe is null ? null : Path.GetFileName(exe));
                catalogCount = catalog.Count;
                if (IsBrowser(window))
                {
                    route = "browser";
                    reading = new MenuReading(catalog, Unreadable: catalog.Count == 0);
                }
                else
                {
                    route = "automation";
                    var budget = BudgetMs - (int)watch.ElapsedMilliseconds;
                    var automation = Task.Run(() => ReadAutomation(window, includesPlain, budget), token);
                    var left = Math.Max(10, BudgetMs - (int)watch.ElapsedMilliseconds);
                    var first = await Task.WhenAny(automation, Task.Delay(left, token));
                    token.ThrowIfCancellationRequested();
                    if (first == automation)
                    {
                        var read = automation.Result;
                        var fromMenus = MenuText.Merge(Array.Empty<MenuShortcut>(), read.Items);
                        (menus, controls) = (fromMenus.Count, read.Controls.Count);
                        var all = MenuText.Combine(fromMenus, catalog, read.Controls);
                        reading = all.Count == 0 && !read.SawItems
                            ? new MenuReading(all, Finished: read.Finished, Unreadable: read.Finished)
                            : new MenuReading(all, Finished: read.Finished);
                    }
                    else
                    {
                        // 到点没读完（程序没响应）：有自带的表就先列它、标「没读完」。
                        // ponytail: 卡住的 COM 调用拿不回来，那条线自己等到 TransactionTimeout 再退出（同 SelectionReader）
                        route = "automation-timeout";
                        reading = new MenuReading(catalog, Finished: false);
                    }
                }
            }

            var png = icon is null ? null : await icon;
            // 日志可记 file：前台程序的 exe 名（chrome.exe），不带路径
            Log.Info($"app-shortcuts.read exe={file} class={ClassOf(window)} route={route} menu={menus} catalog={catalogCount} controls={controls} " +
                     $"count={reading.Shortcuts.Count} finished={reading.Finished} unreadable={reading.Unreadable} ms={watch.ElapsedMilliseconds}");
            return new Result(reading, name, exe, png) { ButtonsSeen = controls };
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception ex)
        {
            Log.Warn($"app-shortcuts.read-failed exe={file} {ex.GetType().Name} 0x{ex.HResult:X8}");
            return new Result(new MenuReading(Array.Empty<MenuShortcut>(), Finished: false), name, exe, null);
        }
    }

    // ---- 经典菜单

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct MenuItemInfo
    {
        public uint Size;
        public uint Mask;
        public uint Type;
        public uint State;
        public uint Id;
        public IntPtr SubMenu;
        public IntPtr Checked;
        public IntPtr Unchecked;
        public UIntPtr Data;
        public char* TypeData;
        public uint Length;
        public IntPtr Bitmap;
    }

    /// <summary>菜单里第 index 项：文字、子菜单、命令号、灰没灰；分隔线、读不出的给 null。</summary>
    private static unsafe (string Text, IntPtr SubMenu, uint Id, bool Disabled)? MenuItem(IntPtr menu, int index)
    {
        var info = new MenuItemInfo
        {
            Size = (uint)sizeof(MenuItemInfo),
            Mask = MiimFtype | MiimString | MiimSubmenu | MiimId | MiimState,
        };
        if (!GetMenuItemInfoW(menu, (uint)index, true, &info) || (info.Type & MftSeparator) != 0)
        {
            return null;
        }

        var text = string.Empty;
        if (info.Length > 0)
        {
            var length = (int)Math.Min(info.Length, 1024u);
            var buffer = stackalloc char[length + 1];
            var second = new MenuItemInfo
            {
                Size = (uint)sizeof(MenuItemInfo),
                Mask = MiimString,
                TypeData = buffer,
                Length = (uint)(length + 1),
            };
            if (GetMenuItemInfoW(menu, (uint)index, true, &second))
            {
                text = new string(buffer, 0, (int)Math.Min(second.Length, (uint)length));
            }
        }

        return (text, info.SubMenu, info.Id, (info.State & MfsDisabled) != 0);
    }

    private static unsafe (List<MenuShortcut> Items, bool HasBar) ReadClassic(IntPtr window, bool includesPlain)
    {
        var bar = GetMenu(window);
        var items = new List<MenuShortcut>();
        if (bar == IntPtr.Zero)
        {
            return (items, false);
        }

        void Walk(IntPtr menu, string top, List<string> path, List<int> location)
        {
            var count = Math.Min(GetMenuItemCount(menu), MaxItems);
            for (var index = 0; index < count; index++)
            {
                if (MenuItem(menu, index) is not { } item)
                {
                    continue;
                }

                var here = new List<int>(location) { index };
                var (title, keys, ellipsis) = MenuText.Classic(item.Text);
                if (item.SubMenu != IntPtr.Zero)
                {
                    if (path.Count < MaxDepth && title.Length > 0)
                    {
                        Walk(item.SubMenu, top, new List<string>(path) { title }, here);
                    }

                    continue;
                }

                if (title.Length == 0 || (keys.Length == 0 && !includesPlain))
                {
                    continue;
                }

                items.Add(new MenuShortcut(top, path, title, keys, here)
                {
                    HasEllipsis = ellipsis,
                    Source = MenuSource.Classic,
                    CommandId = item.Id,
                });
            }
        }

        var tops = Math.Min(GetMenuItemCount(bar), MaxItems);
        for (var index = 0; index < tops; index++)
        {
            // 顶层没有子菜单的（菜单栏上直接是一个命令，少见）不收（同 mac）
            if (MenuItem(bar, index) is { } top && top.SubMenu != IntPtr.Zero && MenuText.Classic(top.Text).Title is { Length: > 0 } title)
            {
                Walk(top.SubMenu, title, new List<string>(), new List<int> { index });
            }
        }

        return (items, true);
    }

    // ---- UI Automation

    /// <summary>UI Automation 那一路读到的：菜单栏里的项、窗口里带快捷键的按钮、读完没有、菜单栏下面有没有项。</summary>
    private sealed record AutomationRead(List<MenuShortcut> Items, List<MenuShortcut> Controls, bool Finished, bool SawItems);

    /// <summary>窗口的类名（认浏览器、任务栏、桌面）。</summary>
    public static unsafe string ClassOf(IntPtr window)
    {
        var buffer = stackalloc char[64];
        var length = PInvoke.GetClassName(new HWND((void*)window), buffer, 64);
        return new string(buffer, 0, Math.Max(0, length));
    }

    private static unsafe bool IsBrowser(IntPtr window) => BrowserClasses.Contains(ClassOf(window));

    private static unsafe string Text(BSTR value)
    {
        try
        {
            return value.ToString() ?? string.Empty;
        }
        finally
        {
            PInvoke.SysFreeString(value);
        }
    }

    /// <summary>
    /// 在线程池线程上读（同步）：广度优先走一趟，找第一个菜单栏、顺手收窗口里带快捷键的按钮，再读菜单栏下面已经建好的菜单项。
    /// 读不出、超时给 Finished = false（按钮那一趟看不完不算）。
    /// </summary>
    private static unsafe AutomationRead ReadAutomation(IntPtr window, bool includesPlain, int budgetMs)
    {
        var watch = Stopwatch.StartNew();
        var initialized = PInvoke.CoInitializeEx(null, COINIT.COINIT_MULTITHREADED).Succeeded;
        IUIAutomation* automation = null;
        IUIAutomationElement* root = null;
        IUIAutomationCacheRequest* request = null;
        IUIAutomationCondition* condition = null;
        IUIAutomationElement* bar = null;
        var items = new List<MenuShortcut>();
        var controls = new List<MenuShortcut>();
        var sawItems = false;
        var visited = 0;
        try
        {
            if (!Connect(window, budgetMs, out automation, out root, out condition, out request))
            {
                Log.Info($"app-shortcuts.uia-unavailable ms={watch.ElapsedMilliseconds}");
                return new AutomationRead(items, controls, false, false);
            }

            var found = new List<(string Title, string Keys)>();
            bar = Scan(root, condition, request, watch, (int)(budgetMs * ScanShare), found, keep: -1, out _, out visited);
            for (var index = 0; index < found.Count; index++)
            {
                controls.Add(new MenuShortcut(T("窗口里的按钮"), Array.Empty<string>(), found[index].Title, found[index].Keys, new[] { 0, index })
                {
                    Source = MenuSource.Control,
                });
            }

            if (bar is null)
            {
                Log.Info($"app-shortcuts.uia bar=False menu=0 controls={controls.Count} visited={visited} ms={watch.ElapsedMilliseconds}");
                return new AutomationRead(items, controls, watch.ElapsedMilliseconds < budgetMs, false);
            }

            var finished = true;
            var tops = Children(bar, condition, request);
            try
            {
                for (var index = 0; index < tops.Count; index++)
                {
                    if (watch.ElapsedMilliseconds >= budgetMs)
                    {
                        finished = false;
                        break;
                    }

                    var top = (IUIAutomationElement*)tops[index];
                    if (top->CachedControlType != UIA_CONTROLTYPE_ID.UIA_MenuItemControlTypeId)
                    {
                        continue;
                    }

                    var title = MenuText.Cleaned(MenuText.StripMnemonic(Text(top->CachedName)));
                    if (title.Length > 0 &&
                        WalkAutomation(top, title, new List<string>(), new List<int> { index }, condition, request, includesPlain, items, watch, budgetMs, ref finished))
                    {
                        sawItems = true;
                    }
                }
            }
            finally
            {
                foreach (var element in tops)
                {
                    ((IUIAutomationElement*)element)->Release();
                }
            }

            Log.Info($"app-shortcuts.uia bar=True menu={items.Count} saw={sawItems} controls={controls.Count} visited={visited} ms={watch.ElapsedMilliseconds}");
            return new AutomationRead(items, controls, finished, sawItems || items.Count > 0);
        }
        catch (Exception ex)
        {
            // 超时、对方没响应、窗口关了
            Log.Info($"app-shortcuts.uia-failed {ex.GetType().Name} 0x{ex.HResult:X8} visited={visited} ms={watch.ElapsedMilliseconds}");
            return new AutomationRead(items, controls, false, items.Count > 0);
        }
        finally
        {
            Release(bar);
            if (request is not null)
            {
                request->Release();
            }

            if (condition is not null)
            {
                condition->Release();
            }

            Release(root);
            if (automation is not null)
            {
                automation->Release();
            }

            if (initialized)
            {
                PInvoke.CoUninitialize();
            }
        }
    }

    private static unsafe void Release(IUIAutomationElement* element)
    {
        if (element is not null)
        {
            element->Release();
        }
    }

    /// <summary>一个元素在控件视图里的子元素（带着缓存的属性，指针放在 IntPtr 里）；用完调用方 Release 每一个。</summary>
    private static unsafe List<IntPtr> Children(IUIAutomationElement* element, IUIAutomationCondition* condition, IUIAutomationCacheRequest* request)
    {
        var result = new List<IntPtr>();
        var found = element->FindAllBuildCache(TreeScope.TreeScope_Children, condition, request);
        if (found is null)
        {
            return result;
        }

        try
        {
            var count = Math.Min(found->Length, MaxItems);
            for (var index = 0; index < count; index++)
            {
                var child = found->GetElement(index);
                if (child is not null)
                {
                    result.Add((IntPtr)child);
                }
            }
        }
        finally
        {
            found->Release();
        }

        return result;
    }

    /// <summary>
    /// 建 UI Automation、拿窗口的元素、控件视图的条件、要缓存的属性（名字、类型、AcceleratorKey、AutomationId、提示），设连接 / 调用的时限。
    /// 拿不全给 false（已经拿到的照样由调用方 Release）。
    /// </summary>
    private static unsafe bool Connect(
        IntPtr window, int budgetMs, out IUIAutomation* automation, out IUIAutomationElement* root, out IUIAutomationCondition* condition,
        out IUIAutomationCacheRequest* request)
    {
        root = null;
        condition = null;
        request = null;
        if (CUIAutomation.CreateInstance<IUIAutomation>(out automation).Failed || automation is null)
        {
            return false;
        }

        if (((IUnknown*)automation)->QueryInterface(out IUIAutomation2* second).Succeeded && second is not null)
        {
            var timeout = (uint)Math.Clamp(budgetMs, 50, 600);
            second->ConnectionTimeout = timeout;
            second->TransactionTimeout = timeout;
            second->Release();
        }

        root = automation->ElementFromHandle(new HWND((void*)window));
        condition = automation->ControlViewCondition;
        request = automation->CreateCacheRequest();
        if (root is null || condition is null || request is null)
        {
            return false;
        }

        request->AddProperty(UIA_PROPERTY_ID.UIA_NamePropertyId);
        request->AddProperty(UIA_PROPERTY_ID.UIA_ControlTypePropertyId);
        request->AddProperty(UIA_PROPERTY_ID.UIA_AcceleratorKeyPropertyId);
        request->AddProperty(UIA_PROPERTY_ID.UIA_AutomationIdPropertyId);
        request->AddProperty(UIA_PROPERTY_ID.UIA_HelpTextPropertyId);
        request->TreeFilter = condition;
        return true;
    }

    /// <summary>
    /// 从窗口往下广度优先走一趟（不进网页、编辑框、列表、树，同时限 / 个数 / 层数）：返回第一个菜单栏（跳过标题栏的系统菜单栏，调用方 Release，
    /// 不往它里面看），顺手把按钮类、带快捷键的元素按走到的先后记进 controls（Core MenuText.Control）。keep ≥ 0 时（执行那一项）
    /// 记到第 keep 个就停、把那个元素给 kept（调用方 Release）；stopAtBar（执行菜单栏里的一项）找到菜单栏就停。
    /// </summary>
    private static unsafe IUIAutomationElement* Scan(
        IUIAutomationElement* root, IUIAutomationCondition* condition, IUIAutomationCacheRequest* request, Stopwatch watch, int budgetMs,
        List<(string Title, string Keys)> controls, int keep, out IUIAutomationElement* kept, out int visited, bool stopAtBar = false)
    {
        var queue = new Queue<(IntPtr Element, int Depth, bool Owned)>();
        queue.Enqueue(((IntPtr)root, 0, false));
        visited = 0;
        kept = null;
        IUIAutomationElement* found = null;
        try
        {
            while (queue.Count > 0 && kept is null && !(stopAtBar && found is not null) && visited < MaxVisited && watch.ElapsedMilliseconds < budgetMs)
            {
                var (pointer, depth, owned) = queue.Dequeue();
                var element = (IUIAutomationElement*)pointer;
                try
                {
                    foreach (var raw in Children(element, condition, request))
                    {
                        var child = (IUIAutomationElement*)raw;
                        visited++;
                        var type = child->CachedControlType;
                        if (type == UIA_CONTROLTYPE_ID.UIA_MenuBarControlTypeId)
                        {
                            if (found is null && kept is null && Text(child->CachedAutomationId) != "SystemMenuBar")
                            {
                                found = child;
                                continue;
                            }

                            child->Release();
                            continue;
                        }

                        if (kept is null && IsCommand(type) &&
                            MenuText.Control(Text(child->CachedName), Text(child->CachedAcceleratorKey), Text(child->CachedHelpText)) is { } control)
                        {
                            controls.Add(control);
                            if (controls.Count - 1 == keep)
                            {
                                kept = child;
                                continue;
                            }
                        }

                        if (kept is null && depth + 1 < MaxSearchDepth && Descends(type))
                        {
                            queue.Enqueue((raw, depth + 1, true));
                            continue;
                        }

                        child->Release();
                    }
                }
                finally
                {
                    if (owned)
                    {
                        element->Release();
                    }
                }
            }
        }
        finally
        {
            while (queue.Count > 0)
            {
                var (pointer, _, owned) = queue.Dequeue();
                if (owned)
                {
                    ((IUIAutomationElement*)pointer)->Release();
                }
            }
        }

        return found;
    }

    /// <summary>按钮类的元素（窗口里带快捷键的按钮只看这几种：标签页、文字、列表项的名字是用户的内容）。</summary>
    private static unsafe bool IsCommand(UIA_CONTROLTYPE_ID type)
        => type is UIA_CONTROLTYPE_ID.UIA_ButtonControlTypeId or UIA_CONTROLTYPE_ID.UIA_SplitButtonControlTypeId or
            UIA_CONTROLTYPE_ID.UIA_MenuItemControlTypeId or UIA_CONTROLTYPE_ID.UIA_RadioButtonControlTypeId or
            UIA_CONTROLTYPE_ID.UIA_CheckBoxControlTypeId or UIA_CONTROLTYPE_ID.UIA_HyperlinkControlTypeId;

    /// <summary>找菜单栏时往不往这个元素里面看：网页、编辑框、列表、树、表格里不会有菜单栏，元素又多。</summary>
    private static unsafe bool Descends(UIA_CONTROLTYPE_ID type)
        => type is not (UIA_CONTROLTYPE_ID.UIA_DocumentControlTypeId or UIA_CONTROLTYPE_ID.UIA_EditControlTypeId or
            UIA_CONTROLTYPE_ID.UIA_ListControlTypeId or UIA_CONTROLTYPE_ID.UIA_TreeControlTypeId or
            UIA_CONTROLTYPE_ID.UIA_DataGridControlTypeId or UIA_CONTROLTYPE_ID.UIA_TableControlTypeId or
            UIA_CONTROLTYPE_ID.UIA_TextControlTypeId or UIA_CONTROLTYPE_ID.UIA_ImageControlTypeId);

    /// <summary>
    /// 一个菜单项下面的子项（中间隔着一层「菜单」容器的照样往下走，它不算一级路径、占一级位置）：有子项的往下、叶子收进来。
    /// 返回下面有没有菜单项（WPF、WinUI 没打开的菜单下面是空的）。
    /// </summary>
    private static unsafe bool WalkAutomation(
        IUIAutomationElement* menu, string top, List<string> path, List<int> location, IUIAutomationCondition* condition,
        IUIAutomationCacheRequest* request, bool includesPlain, List<MenuShortcut> items, Stopwatch watch, int budgetMs, ref bool finished)
    {
        var children = Children(menu, condition, request);
        var saw = false;
        try
        {
            for (var index = 0; index < children.Count; index++)
            {
                if (watch.ElapsedMilliseconds >= budgetMs)
                {
                    finished = false;
                    return saw;
                }

                var child = (IUIAutomationElement*)children[index];
                var type = child->CachedControlType;
                var here = new List<int>(location) { index };
                if (type == UIA_CONTROLTYPE_ID.UIA_MenuControlTypeId)
                {
                    saw |= WalkAutomation(child, top, path, here, condition, request, includesPlain, items, watch, budgetMs, ref finished);
                    continue;
                }

                if (type != UIA_CONTROLTYPE_ID.UIA_MenuItemControlTypeId)
                {
                    continue;
                }

                saw = true;
                var raw = MenuText.StripMnemonic(Text(child->CachedName));
                var title = MenuText.Cleaned(raw);
                if (title.Length == 0)
                {
                    continue;
                }

                // 下面还有菜单项的是子菜单：往下走；没有的是叶子
                if (path.Count < MaxDepth &&
                    WalkAutomation(child, top, new List<string>(path) { title }, here, condition, request, includesPlain, items, watch, budgetMs, ref finished))
                {
                    continue;
                }

                var keys = MenuText.Accelerator(Text(child->CachedAcceleratorKey)) ?? string.Empty;
                if (keys.Length == 0 && !includesPlain)
                {
                    continue;
                }

                items.Add(new MenuShortcut(top, path, title, keys, here)
                {
                    HasEllipsis = MenuText.EndsWithEllipsis(raw),
                    Source = MenuSource.Automation,
                });
            }
        }
        finally
        {
            foreach (var child in children)
            {
                ((IUIAutomationElement*)child)->Release();
            }
        }

        return saw;
    }

    // ---- 执行

    /// <summary>执行菜单里的一项（面板里点一行、Enter、留住时按它的组合，启动器里菜单项的 Enter）：在线程池上找、执行。</summary>
    public static unsafe Task<Pressed> PressAsync(IntPtr hwnd, MenuShortcut item) => Task.Run(() => Press(hwnd, item));

    private static unsafe Pressed Press(IntPtr hwnd, MenuShortcut item)
    {
        try
        {
            var window = RootOf(hwnd);
            if (!IsWindow(window))
            {
                return Pressed.Changed;
            }

            var pid = Foreground.PidOf(new HWND((void*)window));
            if (Foreground.IsProcessElevated(pid) && !Foreground.IsProcessElevated((uint)Environment.ProcessId))
            {
                // 以管理员身份运行的程序不收我们发的消息（UIPI）
                return Pressed.Refused;
            }

            return item.Source switch
            {
                MenuSource.Classic => PressClassic(window, item),
                MenuSource.Control => PressControl(window, item),
                MenuSource.Catalog => PressChord(window, item),
                _ => PressAutomation(window, item),
            };
        }
        catch (Exception ex)
        {
            Log.Warn($"app-shortcuts.press-failed {item.Source} {ex.GetType().Name} 0x{ex.HResult:X8}");
            return Pressed.Refused;
        }
    }

    /// <summary>
    /// 自带的表里的一行：前台还是那个程序（不是就切回去，切不回不按），把那个组合按一遍（Keyboard.SendChords：先等修饰键松开，同粘贴的 Ctrl+V）。
    /// 读不出组合的算菜单变了。
    /// </summary>
    private static unsafe Pressed PressChord(IntPtr window, MenuShortcut item)
    {
        if (MenuText.Chords(item.Keys) is not { } chords)
        {
            return Pressed.Changed;
        }

        if (RootOf((IntPtr)Foreground.Get().Value) != window && !Foreground.Restore(new HWND((void*)window)))
        {
            return Pressed.Refused;
        }

        return Keyboard.SendChords(chords) ? Pressed.Pressed : Pressed.Refused;
    }

    /// <summary>窗口里的一个按钮：同读的时候那样再走一趟，第几个、标题和快捷键都对得上才按（Invoke；单选按钮 Select、开关 Toggle）。</summary>
    private static unsafe Pressed PressControl(IntPtr window, MenuShortcut item)
    {
        if (item.Location.Count < 2)
        {
            return Pressed.Changed;
        }

        var initialized = PInvoke.CoInitializeEx(null, COINIT.COINIT_MULTITHREADED).Succeeded;
        IUIAutomation* automation = null;
        IUIAutomationElement* root = null;
        IUIAutomationCacheRequest* request = null;
        IUIAutomationCondition* condition = null;
        IUIAutomationElement* target = null;
        try
        {
            if (!Connect(window, 500, out automation, out root, out condition, out request))
            {
                return Pressed.Changed;
            }

            var found = new List<(string Title, string Keys)>();
            Release(Scan(root, condition, request, Stopwatch.StartNew(), BudgetMs, found, item.Location[1], out target, out _));
            if (target is null || found[^1] != (item.Title, item.Keys))
            {
                return Pressed.Changed;
            }

            return Activate(target) ? Pressed.Pressed : Pressed.Refused;
        }
        catch (Exception ex)
        {
            Log.Info($"app-shortcuts.control-press-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
            return Pressed.Refused;
        }
        finally
        {
            Release(target);
            if (request is not null)
            {
                request->Release();
            }

            if (condition is not null)
            {
                condition->Release();
            }

            Release(root);
            if (automation is not null)
            {
                automation->Release();
            }

            if (initialized)
            {
                PInvoke.CoUninitialize();
            }
        }
    }

    /// <summary>按一个元素：能 Invoke 的 Invoke，单选的 Select，开关的 Toggle；都不支持给 false。</summary>
    private static unsafe bool Activate(IUIAutomationElement* element)
    {
        var unknown = element->GetCurrentPattern(UIA_PATTERN_ID.UIA_InvokePatternId);
        if (unknown is not null)
        {
            try
            {
                if (unknown->QueryInterface(out IUIAutomationInvokePattern* invoke).Succeeded && invoke is not null)
                {
                    invoke->Invoke();
                    invoke->Release();
                    return true;
                }
            }
            finally
            {
                unknown->Release();
            }
        }

        unknown = element->GetCurrentPattern(UIA_PATTERN_ID.UIA_SelectionItemPatternId);
        if (unknown is not null)
        {
            try
            {
                if (unknown->QueryInterface(out IUIAutomationSelectionItemPattern* selection).Succeeded && selection is not null)
                {
                    selection->Select();
                    selection->Release();
                    return true;
                }
            }
            finally
            {
                unknown->Release();
            }
        }

        unknown = element->GetCurrentPattern(UIA_PATTERN_ID.UIA_TogglePatternId);
        if (unknown is not null)
        {
            try
            {
                if (unknown->QueryInterface(out IUIAutomationTogglePattern* toggle).Succeeded && toggle is not null)
                {
                    toggle->Toggle();
                    toggle->Release();
                    return true;
                }
            }
            finally
            {
                unknown->Release();
            }
        }

        return false;
    }

    private static unsafe Pressed PressClassic(IntPtr window, MenuShortcut item)
    {
        var bar = GetMenu(window);
        if (bar == IntPtr.Zero || item.Location.Count < 2)
        {
            return Pressed.Changed;
        }

        // 像菜单要打开时那样：先让程序更新这一刻能不能用（WM_INITMENU、各级 WM_INITMENUPOPUP），再看灰没灰
        SendMessageTimeoutW(window, WmInitMenu, bar, IntPtr.Zero, SmtoAbortIfHung, 300, out _);
        var menu = bar;
        for (var level = 0; level < item.Location.Count - 1; level++)
        {
            if (MenuItem(menu, item.Location[level]) is not { } parent || parent.SubMenu == IntPtr.Zero)
            {
                return Pressed.Changed;
            }

            SendMessageTimeoutW(window, WmInitMenuPopup, parent.SubMenu, (IntPtr)item.Location[level], SmtoAbortIfHung, 300, out _);
            menu = parent.SubMenu;
        }

        if (MenuItem(menu, item.Location[^1]) is not { } target || target.SubMenu != IntPtr.Zero ||
            MenuText.Classic(target.Text).Title != item.Title || target.Id != item.CommandId)
        {
            return Pressed.Changed;
        }

        if (target.Disabled)
        {
            return Pressed.Refused;
        }

        return PInvoke.PostMessage(new HWND((void*)window), WmCommand, new WPARAM(target.Id & 0xFFFF), default)
            ? Pressed.Pressed
            : Pressed.Refused;
    }

    private static unsafe Pressed PressAutomation(IntPtr window, MenuShortcut item)
    {
        var initialized = PInvoke.CoInitializeEx(null, COINIT.COINIT_MULTITHREADED).Succeeded;
        IUIAutomation* automation = null;
        IUIAutomationElement* root = null;
        IUIAutomationCacheRequest* request = null;
        IUIAutomationCondition* condition = null;
        IUIAutomationElement* current = null;
        try
        {
            if (!Connect(window, 500, out automation, out root, out condition, out request))
            {
                return automation is null ? Pressed.Refused : Pressed.Changed;
            }

            // 只要菜单栏（按钮那一路不在这里执行；找到菜单栏前记下的按钮扔掉）
            current = Scan(root, condition, request, Stopwatch.StartNew(), BudgetMs, new List<(string Title, string Keys)>(), keep: -1, out _, out _, stopAtBar: true);
            if (current is null)
            {
                return Pressed.Changed;
            }

            // 按读时记下的位置一级级往下（中间的「菜单」容器也占一级位置，同读的时候）
            foreach (var index in item.Location)
            {
                var children = Children(current, condition, request);
                IUIAutomationElement* next = index < children.Count ? (IUIAutomationElement*)children[index] : null;
                for (var other = 0; other < children.Count; other++)
                {
                    if (other != index)
                    {
                        ((IUIAutomationElement*)children[other])->Release();
                    }
                }

                current->Release();
                current = next;
                if (current is null)
                {
                    return Pressed.Changed;
                }
            }

            if (MenuText.Cleaned(MenuText.StripMnemonic(Text(current->CachedName))) != item.Title)
            {
                return Pressed.Changed;
            }

            var unknown = current->GetCurrentPattern(UIA_PATTERN_ID.UIA_InvokePatternId);
            if (unknown is null)
            {
                return Pressed.Refused;
            }

            try
            {
                if (unknown->QueryInterface(out IUIAutomationInvokePattern* invoke).Failed || invoke is null)
                {
                    return Pressed.Refused;
                }

                try
                {
                    invoke->Invoke();
                    return Pressed.Pressed;
                }
                finally
                {
                    invoke->Release();
                }
            }
            finally
            {
                unknown->Release();
            }
        }
        catch (Exception ex)
        {
            Log.Info($"app-shortcuts.uia-press-failed {ex.GetType().Name}");
            return Pressed.Refused;
        }
        finally
        {
            Release(current);
            if (request is not null)
            {
                request->Release();
            }

            if (condition is not null)
            {
                condition->Release();
            }

            Release(root);
            if (automation is not null)
            {
                automation->Release();
            }

            if (initialized)
            {
                PInvoke.CoUninitialize();
            }
        }
    }

    [LibraryImport("user32.dll")]
    private static unsafe partial IntPtr GetMenu(IntPtr window);

    [LibraryImport("user32.dll")]
    private static unsafe partial int GetMenuItemCount(IntPtr menu);

    [LibraryImport("user32.dll", EntryPoint = "GetMenuItemInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool GetMenuItemInfoW(IntPtr menu, uint item, [MarshalAs(UnmanagedType.Bool)] bool byPosition, MenuItemInfo* info);

    [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW", SetLastError = true)]
    private static unsafe partial IntPtr SendMessageTimeoutW(IntPtr window, int message, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);

    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindowExW(IntPtr parent, IntPtr after, string? className, string? title);
}
