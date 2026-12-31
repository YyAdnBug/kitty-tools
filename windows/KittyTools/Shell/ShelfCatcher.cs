// 顶部胶囊的文件暂存：认出「拖着文件靠近屏幕顶部正中」、把文件接住（PLAN-v57 R321，mac Shell/Island+Shelf.swift 里监听和当拖放目标的那一半；
// 规格 windows/reference/mac-0.12/g-island-notes.md G2、G3 和「一之二」）。画面在 NoticeShelf.cs，规矩在 Core IslandShelf。
// - 怎么知道有人在拖：SetWinEventHook 听「别的程序有窗口抓住了鼠标」（进程外回调，不轮询）。OLE 拖放进行着时抓着鼠标的是 OLE 自己那扇
//   类名 CLIPBRDWNDCLASS 的窗口——微软没写进文档，Mozilla 缺陷 100180 和一个同类开源程序都是这么认的，**没在真机验过**（PLAN-v57 §3 R321）。
//   类名对上才起一个 40 毫秒的表看指针在哪，拖完就停：平时没有定时器，空闲 CPU 是 0。拖选文字、拖窗口、拖浏览器标签都不是它，
//   那时不许往指针下面塞窗口（浏览器拖标签时会问指针下面最上面是谁，多一扇窗口标签就掉出来了）。
// - 指针进了「附近」、胶囊这会儿让得开（NoticeHost.TakesShelf），才把一扇 Win32 小窗摆上去：1/255 透明的分层窗口（同 NoteDeckSense：
//   看不见、碰得到），登记成 OLE 拖放目标。DragEnter 里有 CF_HDROP 才开那一格；拖的是文字、图片、邮件附件就把小窗收走，这一次拖放不再摆，
//   下面的窗口照样能放。
// - 开了那一格，小窗盖住整张卡片、一直到工作区顶边：指针在小窗上 = 该松手了（亮强调色）。离开又不在附近满 1.5 秒收，回来不收；
//   松开了还没放进来的等 300 毫秒（松开和放下谁先到说不准）。
// - 放下时说「快捷方式」或「复制」，绝不说「移动」（资源管理器收到移动会删掉原件）。拖影交给系统的 IDropTargetHelper 画，和在资源管理器里一样，
//   下面那行小字写「放进暂存」。
// - IDropTarget 是手写的虚表，调对方的接口用函数指针（AOT 不许反射；写法同 SmoothScroll/Brightness.cs 调 WMI）。
// - 日志只写个数和做了什么，不写文件名、路径。
// ponytail: WinUI / UWP 自己的拖放不一定经过 OLE 那扇窗口，那种认不出；管理员身份运行的程序拖不进来（系统的限制）。
//   要认得更全得装低级鼠标钩子，每一下鼠标都进我们的进程，不值得。
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal static unsafe partial class ShelfCatcher
{
    private const string ClassName = "KittyTools.ShelfCatcher";

    /// <summary>OLE 拖放时抓着鼠标的那扇窗口的类名。</summary>
    private const string DragClass = "CLIPBRDWNDCLASS";

    private const uint EventCaptureStart = 0x0008;
    private const uint EventCaptureEnd = 0x0009;
    private const uint WsPopup = 0x80000000;
    private const uint WsExFlags = 0x00000008 /* TOPMOST */ | 0x00000080 /* TOOLWINDOW */ |
                                   0x08000000 /* NOACTIVATE */ | 0x00080000 /* LAYERED */;

    private const int EPointer = unchecked((int)0x80004003);
    private const int ENoInterface = unchecked((int)0x80004002);

    /// <summary>离开那一格、又不在附近满这么久就收（mac 1.5 s）；松开了还没放进来的等这么久（mac 300 ms）。</summary>
    private const long AwayMs = 1500;

    private const long ReleaseMs = 300;

    private static readonly Guid IidUnknown = new("00000000-0000-0000-C000-000000000046");
    private static readonly Guid IidDropTarget = new("00000122-0000-0000-C000-000000000046");
    private static readonly Guid ClsidDragDropHelper = new("4657278A-411B-11D2-839A-00C04FD918D0");
    private static readonly Guid IidDropTargetHelper = new("4657278B-411B-11D2-839A-00C04FD918D0");
    private static readonly delegate* unmanaged[Stdcall]<HWND, uint, WPARAM, LPARAM, LRESULT> WndProcPtr = &WndProc;

    private static HINSTANCE _instance;
    /// <summary>拖着的指针这会儿在小窗上（就是在那一格上）。</summary>
    public static bool IsInside => _receiving && _inside;

    private static IntPtr _hook;
    private static IntPtr _hwnd;

    /// <summary>窗口或拖放目标建不出来（极少见）：不再试，这项功能就只剩启动器那条和已经放着的。</summary>
    private static bool _failed;
    private static bool _shown;
    private static DispatcherQueue? _queue;
    private static DispatcherQueueTimer? _watch;
    private static DispatcherQueueTimer? _shield;

    /// <summary>系统画拖影的帮手（IDropTargetHelper），拿不到就没有拖影、照样能放。</summary>
    private static void* _helper;

    /// <summary>正拖着的那一次：OLE 那扇窗口和它的线程；0 = 没有人在拖。</summary>
    private static IntPtr _drag;
    private static uint _dragThread;

    /// <summary>那一格为这一次拖放开着；指针在小窗上；这一次拖的东西不收。</summary>
    private static bool _receiving;
    private static bool _inside;
    private static bool _refused;

    private static ShelfDrop _effect;
    private static List<string> _files = new();

    /// <summary>拖着的那份数据（写过「放进暂存」那行小字，离开时要还原），多留了一个引用。</summary>
    private static void* _described;
    private static long _awaySince;
    private static long _releasedAt;
    private static bool _seen;

    /// <summary>启动时、设置变了：开关开着才听；不然摘掉，手上的收干净。</summary>
    public static void Apply()
    {
        var wanted = SettingsService.Current.IslandShelf && Features.IsOn(Feature.Island);
        if (wanted == (_hook != IntPtr.Zero))
        {
            return;
        }

        if (wanted)
        {
            _queue ??= DispatcherQueue.GetForCurrentThread();
            _hook = SetWinEventHook(EventCaptureStart, EventCaptureEnd, IntPtr.Zero, &OnCapture, 0, 0, 0x0002 /* OUTOFCONTEXT | SKIPOWNPROCESS */);
        }
        else
        {
            UnhookWinEvent(_hook);
            _hook = IntPtr.Zero;
            Finish();
        }

        Log.Info($"shelf.watch on={_hook != IntPtr.Zero}");
    }

    /// <summary>
    /// 点了那一排上的东西、卡片收起以后，原来那块地方再接住一个双击间隔的点击：双击的第二下不能落到下面的窗口上
    /// （最大化窗口的标题栏一双击就还原了，mac 同）。
    /// </summary>
    public static void Shield(PixelRect card)
    {
        if (_queue is null || !Show(card))
        {
            return;
        }

        if (_shield is null)
        {
            _shield = _queue.CreateTimer();
            _shield.IsRepeating = false;
            _shield.Tick += (_, _) =>
            {
                if (_drag == IntPtr.Zero)
                {
                    HideWindow();
                }
            };
        }

        _shield.Stop();
        _shield.Interval = TimeSpan.FromMilliseconds(GetDoubleClickTime());
        _shield.Start();
    }

    /// <summary>别的程序有窗口抓住 / 放开了鼠标（在界面线程上，晚几毫秒到）：只看是不是 OLE 拖放那扇。</summary>
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static void OnCapture(IntPtr hook, uint e, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        try
        {
            if (e == EventCaptureEnd)
            {
                if (hwnd == _drag)
                {
                    // 收尾交给表的下一跳：放下的那一声可能还在路上
                    _drag = IntPtr.Zero;
                }

                return;
            }

            if (_hook == IntPtr.Zero || _queue is null || !IsDragWindow(hwnd))
            {
                return;
            }

            Finish();
            (_drag, _dragThread) = (hwnd, thread);
            if (!_seen)
            {
                _seen = true;
                Log.Info("shelf.drag-seen");
            }

            if (_watch is null)
            {
                _watch = _queue.CreateTimer();
                _watch.Interval = TimeSpan.FromMilliseconds(40);
                _watch.IsRepeating = true;
                _watch.Tick += (_, _) => Watch();
            }

            _watch.Start();
        }
        catch (Exception ex)
        {
            Log.Warn($"shelf.capture-failed {ex.GetType().Name}");
        }
    }

    private static bool IsDragWindow(IntPtr hwnd)
    {
        const int size = 32;
        var buffer = stackalloc char[size];
        var length = PInvoke.GetClassName(new HWND((void*)hwnd), buffer, size);
        return new ReadOnlySpan<char>(buffer, Math.Max(0, length)).SequenceEqual(DragClass);
    }

    /// <summary>那一次拖放还在不在：OLE 那扇窗口还抓着鼠标（鼠标、触摸都算）；问不到时看鼠标键还按没按着。</summary>
    private static bool Dragging()
    {
        if (_drag == IntPtr.Zero)
        {
            return false;
        }

        var info = new GuiThreadInfo { Size = (uint)sizeof(GuiThreadInfo) };
        return GetGUIThreadInfo(_dragThread, ref info) ? info.Capture == _drag : Keyboard.IsDown(0x01) || Keyboard.IsDown(0x02);
    }

    /// <summary>拖着的时候每 40 毫秒一眼：还拖没拖着、指针在哪、小窗该摆该收。</summary>
    private static void Watch()
    {
        var now = Environment.TickCount64;
        if (!Dragging())
        {
            _releasedAt = _releasedAt == 0 ? now : _releasedAt;
            if (!_receiving || now - _releasedAt >= ReleaseMs)
            {
                Finish();
            }

            return;
        }

        _releasedAt = 0;
        if (!PInvoke.GetCursorPos(out var cursor))
        {
            return;
        }

        var display = Displays.AtPoint(cursor.X, cursor.Y);
        var near = IslandShelf.Near(IslandShelf.Zone(display.Work, display.Scale), display.Scale);
        var close = IslandShelf.Contains(near, cursor.X, cursor.Y);
        var card = NoticeHost.ShelfFrame;
        if (_receiving)
        {
            // 跟着卡片走，顺便重新提到最前（胶囊悬停时会把自己提到最前）
            Show(card ?? near);
            if (_inside || close)
            {
                _awaySince = 0;
                return;
            }

            _awaySince = _awaySince == 0 ? now : _awaySince;
            if (now - _awaySince >= AwayMs)
            {
                // 这一次拖放还没完：回到附近还能再开
                _receiving = false;
                _awaySince = 0;
                HideWindow();
                Log.Info("shelf.left");
                NoticeHost.AbandonShelf(left: true);
            }

            return;
        }

        // 那一排本来就开着：整张卡片都算附近
        PixelRect? target = card is { } open && IslandShelf.Contains(open, cursor.X, cursor.Y) ? open : close ? near : null;
        if (!_refused && target is { } rect && NoticeHost.TakesShelf(cursor.X, cursor.Y))
        {
            Show(rect);
        }
        else
        {
            HideWindow();
        }
    }

    /// <summary>这一次拖放完了（放下、松开、取消，或者开关关了）：表停下、小窗收走；那一格还开着（没放进来）就让胶囊收掉。</summary>
    private static void Finish()
    {
        _watch?.Stop();
        HideWindow();
        Undescribe();
        _drag = IntPtr.Zero;
        _awaySince = _releasedAt = 0;
        _inside = _refused = false;
        if (_receiving)
        {
            _receiving = false;
            Log.Info("shelf.not-dropped");
            NoticeHost.AbandonShelf(left: false);
        }
    }

    /// <summary>小窗摆到 rect（物理像素）、提到最前；建不出来是 false。</summary>
    private static bool Show(PixelRect rect)
    {
        if (_failed || !EnsureWindow())
        {
            return false;
        }

        _shown = true;
        return SetWindowPos(_hwnd, new IntPtr(-1) /* HWND_TOPMOST */, rect.X, rect.Y, rect.Width, rect.Height, 0x0010 | 0x0040 /* NOACTIVATE | SHOWWINDOW */);
    }

    private static void HideWindow()
    {
        if (_shown)
        {
            _shown = false;
            ShowWindow(_hwnd, 0 /* SW_HIDE */);
        }
    }

    /// <summary>第一次用到才建：分层小窗 + 登记成拖放目标。之后一直留着（藏着的窗口不花 CPU）。</summary>
    private static bool EnsureWindow()
    {
        if (_hwnd != IntPtr.Zero)
        {
            return true;
        }

        _failed = true;
        var module = PInvoke.GetModuleHandle(default(PCWSTR));
        _instance = new HINSTANCE(module.Value);
        var windowClass = new WNDCLASSEXW
        {
            cbSize = (uint)sizeof(WNDCLASSEXW),
            lpfnWndProc = WndProcPtr,
            hInstance = _instance,
        };
        fixed (char* className = ClassName)
        {
            windowClass.lpszClassName = new PCWSTR(className);
            if (PInvoke.RegisterClassEx(in windowClass) == 0)
            {
                Log.Warn($"shelf.class-failed {Marshal.GetLastWin32Error()}");
                return false;
            }
        }

        var hwnd = (IntPtr)Native.CreateWindowEx(
            WsExFlags, ClassName, string.Empty, WsPopup, 0, 0, 0, 0, default, IntPtr.Zero, _instance, (void*)0).Value;
        if (hwnd == IntPtr.Zero)
        {
            Log.Warn($"shelf.window-failed {Marshal.GetLastWin32Error()}");
            return false;
        }

        SetLayeredWindowAttributes(hwnd, 0, 1, 0x2 /* LWA_ALPHA */);
        // RegisterDragDrop 要这条线程 OleInitialize 过（WinUI 多半已经做了，再来一次只是加个计数）
        OleInitialize(IntPtr.Zero);
        var registered = RegisterDragDrop(hwnd, CreateTarget());
        if (registered < 0)
        {
            Log.Warn($"shelf.register-failed 0x{registered:X8}");
            DestroyWindow(hwnd);
            return false;
        }

        var (clsid, iid) = (ClsidDragDropHelper, IidDropTargetHelper);
        void* helper = null;
        if (PInvoke.CoCreateInstance(&clsid, null, CLSCTX.CLSCTX_INPROC_SERVER, &iid, &helper).Succeeded)
        {
            _helper = helper;
        }

        _hwnd = hwnd;
        _failed = false;
        return true;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static LRESULT WndProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
        => msg == 0x0021 /* WM_MOUSEACTIVATE */ ? new LRESULT(3 /* MA_NOACTIVATE */) : PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);

    // ---- IDropTarget（ole32 调，都在界面线程上）

    /// <summary>一个没有状态的 COM 对象：第一格是虚表。跟着进程走，不放。</summary>
    private static IntPtr CreateTarget()
    {
        var table = (void**)NativeMemory.Alloc(8, (nuint)sizeof(void*));
        table[0] = (delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)&QueryInterface;
        table[1] = (delegate* unmanaged[Stdcall]<void*, uint>)&Count;
        table[2] = (delegate* unmanaged[Stdcall]<void*, uint>)&Count;
        table[3] = (delegate* unmanaged[Stdcall]<void*, void*, uint, DropPoint, uint*, int>)&DragEnter;
        table[4] = (delegate* unmanaged[Stdcall]<void*, uint, DropPoint, uint*, int>)&DragOver;
        table[5] = (delegate* unmanaged[Stdcall]<void*, int>)&DragLeave;
        table[6] = (delegate* unmanaged[Stdcall]<void*, void*, uint, DropPoint, uint*, int>)&Drop;
        // 第 8 格当对象本身：里面存虚表的地址
        table[7] = table;
        return (IntPtr)(&table[7]);
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static int QueryInterface(void* self, Guid* iid, void** result)
    {
        if (iid == null || result == null)
        {
            return EPointer;
        }

        var known = *iid == IidUnknown || *iid == IidDropTarget;
        *result = known ? self : null;
        return known ? 0 : ENoInterface;
    }

    /// <summary>AddRef / Release：一直在，不用数。</summary>
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static uint Count(void* self) => 1;

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static int DragEnter(void* self, void* data, uint keys, DropPoint point, uint* effect)
    {
        try
        {
            *effect = (uint)Enter(data, (ShelfDrop)(*effect & 7));
            if (_helper != null)
            {
                ((delegate* unmanaged[Stdcall]<void*, IntPtr, void*, DropPoint*, uint, int>)(*(void***)_helper)[3])(_helper, _hwnd, data, &point, *effect);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"shelf.enter-failed {ex.GetType().Name}");
            _refused = true;
            *effect = 0;
        }

        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static int DragOver(void* self, uint keys, DropPoint point, uint* effect)
    {
        *effect = (uint)_effect;
        if (_helper != null)
        {
            ((delegate* unmanaged[Stdcall]<void*, DropPoint*, uint, int>)(*(void***)_helper)[5])(_helper, &point, *effect);
        }

        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static int DragLeave(void* self)
    {
        try
        {
            if (_helper != null)
            {
                ((delegate* unmanaged[Stdcall]<void*, int>)(*(void***)_helper)[4])(_helper);
            }

            Undescribe();
            _inside = false;
            if (_receiving)
            {
                _queue?.TryEnqueue(() => NoticeHost.TargetShelf(false));
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"shelf.leave-failed {ex.GetType().Name}");
        }

        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static int Drop(void* self, void* data, uint keys, DropPoint point, uint* effect)
    {
        try
        {
            *effect = (uint)_effect;
            if (_helper != null)
            {
                ((delegate* unmanaged[Stdcall]<void*, void*, DropPoint*, uint, int>)(*(void***)_helper)[6])(_helper, data, &point, *effect);
            }

            Undescribe();
            if (_effect == ShelfDrop.None)
            {
                return 0;
            }

            // 等对方那边的拖放走完再动界面。先收小窗再填：岛要看指针下面是不是自己
            var files = _files;
            _queue?.TryEnqueue(() =>
            {
                _receiving = false;
                Finish();
                NoticeHost.DropShelf(files);
            });
        }
        catch (Exception ex)
        {
            Log.Warn($"shelf.drop-failed {ex.GetType().Name}");
            *effect = 0;
        }

        return 0;
    }

    /// <summary>
    /// 拖着的东西进了小窗。不是文件、都在临时目录里、对方只许移动：不收，小窗下一跳收走（这会儿还在对方的调用里，不藏）。
    /// 界面的事排到这一次调用之后做，不让拖的那一边等。
    /// </summary>
    private static ShelfDrop Enter(void* data, ShelfDrop allowed)
    {
        _effect = IslandShelf.Effect(allowed);
        _files = _effect == ShelfDrop.None || data == null ? new() : ReadFiles(data);
        if (_files.Count == 0)
        {
            _effect = ShelfDrop.None;
            _refused = true;
            return _effect;
        }

        _inside = true;
        _awaySince = 0;
        Describe(data);
        if (_receiving)
        {
            _queue?.TryEnqueue(() => NoticeHost.TargetShelf(true));
        }
        else
        {
            _receiving = true;
            Log.Info($"shelf.opened files={_files.Count}");
            _queue?.TryEnqueue(() =>
            {
                // 排着的这一会儿已经松手 / 取消了就不开了
                if (_receiving)
                {
                    NoticeHost.BeginShelfDrop();
                }
            });
        }

        return _effect;
    }

    /// <summary>拖着的是哪些文件（CF_HDROP）：认不出路径的、临时目录里的（别的程序临时给的一次性副本）不要，够 30 个就停。</summary>
    private static List<string> ReadFiles(void* data)
    {
        var files = new List<string>();
        var format = new FormatEtc { Format = 15 /* CF_HDROP */, Aspect = 1 /* DVASPECT_CONTENT */, Index = -1, Medium = 1 /* TYMED_HGLOBAL */ };
        var medium = default(StgMedium);
        if (((delegate* unmanaged[Stdcall]<void*, FormatEtc*, StgMedium*, int>)(*(void***)data)[3])(data, &format, &medium) < 0)
        {
            return files;
        }

        try
        {
            var temporary = IslandShelf.Key(Path.GetTempPath());
            var count = DragQueryFile(medium.Handle, 0xFFFFFFFF, null, 0);
            var skipped = 0;
            for (var index = 0u; index < count && files.Count < IslandShelf.Limit; index++)
            {
                var length = DragQueryFile(medium.Handle, index, null, 0);
                if (length is 0 or > 32767)
                {
                    continue;
                }

                var buffer = new char[length + 1];
                fixed (char* chars = buffer)
                {
                    DragQueryFile(medium.Handle, index, chars, length + 1);
                }

                if (IslandShelf.Key(new string(buffer, 0, (int)length)) is { } key && (temporary is null || !IslandShelf.IsTemporary(key, temporary)))
                {
                    files.Add(key);
                }
                else
                {
                    skipped++;
                }
            }

            if (skipped > 0)
            {
                Log.Info($"shelf.skipped count={skipped}");
            }
        }
        finally
        {
            ReleaseStgMedium(&medium);
        }

        return files;
    }

    /// <summary>拖影下面那行小字写「放进暂存」（不写的话系统按效果写「链接」）。记着这份数据，离开时还原。</summary>
    private static void Describe(void* data)
    {
        Undescribe();
        SetDescription(data, 6 /* DROPIMAGE_LABEL */, T("放进暂存"));
        ((delegate* unmanaged[Stdcall]<void*, uint>)(*(void***)data)[1])(data);
        _described = data;
    }

    private static void Undescribe()
    {
        if (_described == null)
        {
            return;
        }

        var data = _described;
        _described = null;
        SetDescription(data, -1 /* DROPIMAGE_INVALID */, string.Empty);
        ((delegate* unmanaged[Stdcall]<void*, uint>)(*(void***)data)[2])(data);
    }

    /// <summary>DROPDESCRIPTION：一个 int 的种类 + 两段 260 个字（消息、插进去的词）。对方不让写就算了。</summary>
    private static void SetDescription(void* data, int type, string message)
    {
        const int maxPath = 260;
        var memory = GlobalAlloc(0x0042 /* GMEM_MOVEABLE | GMEM_ZEROINIT */, sizeof(int) + maxPath * 2 * sizeof(char));
        if (memory == IntPtr.Zero)
        {
            return;
        }

        var bytes = (byte*)GlobalLock(memory);
        if (bytes == null)
        {
            GlobalFree(memory);
            return;
        }

        *(int*)bytes = type;
        message.AsSpan(0, Math.Min(message.Length, maxPath - 1)).CopyTo(new Span<char>(bytes + sizeof(int), maxPath));
        GlobalUnlock(memory);
        var format = new FormatEtc { Format = DescriptionFormat, Aspect = 1, Index = -1, Medium = 1 };
        var medium = new StgMedium { Medium = 1, Handle = memory };
        // 最后一个参数 TRUE：写成了内存归对方；没写成自己放
        if (((delegate* unmanaged[Stdcall]<void*, FormatEtc*, StgMedium*, int, int>)(*(void***)data)[7])(data, &format, &medium, 1) < 0)
        {
            GlobalFree(memory);
        }
    }

    private static readonly ushort DescriptionFormat = (ushort)RegisterClipboardFormat("DropDescription");

    // ---- Win32

    /// <summary>POINTL，按值传。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct DropPoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FormatEtc
    {
        public ushort Format;
        public IntPtr Device;
        public uint Aspect;
        public int Index;
        public uint Medium;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StgMedium
    {
        public uint Medium;
        public IntPtr Handle;
        public IntPtr Release;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        public uint Size;
        public uint Flags;
        public IntPtr Active;
        public IntPtr Focus;
        public IntPtr Capture;
        public IntPtr MenuOwner;
        public IntPtr MoveSize;
        public IntPtr Caret;
        public int CaretLeft;
        public int CaretTop;
        public int CaretRight;
        public int CaretBottom;
    }

    [LibraryImport("user32.dll")]
    private static partial IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr module,
        delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, int, int, uint, uint, void> callback, uint process, uint thread, uint flags);

    [LibraryImport("user32.dll")]
    private static partial int UnhookWinEvent(IntPtr hook);

    [LibraryImport("user32.dll", EntryPoint = "GetGUIThreadInfo")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);

    [LibraryImport("user32.dll")]
    private static partial uint GetDoubleClickTime();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr hwnd, int command);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(IntPtr hwnd);

    [LibraryImport("user32.dll", EntryPoint = "RegisterClipboardFormatW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterClipboardFormat(string name);

    [LibraryImport("ole32.dll")]
    private static partial int OleInitialize(IntPtr reserved);

    [LibraryImport("ole32.dll")]
    private static partial int RegisterDragDrop(IntPtr hwnd, IntPtr target);

    [LibraryImport("ole32.dll")]
    private static partial void ReleaseStgMedium(StgMedium* medium);

    [LibraryImport("shell32.dll", EntryPoint = "DragQueryFileW")]
    private static partial uint DragQueryFile(IntPtr drop, uint index, char* name, uint size);

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr GlobalAlloc(uint flags, nuint size);

    [LibraryImport("kernel32.dll")]
    private static partial void* GlobalLock(IntPtr memory);

    [LibraryImport("kernel32.dll")]
    private static partial int GlobalUnlock(IntPtr memory);

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr GlobalFree(IntPtr memory);
}
