// 自检档：`--capture-probe=wallpaper|blink`（issue #121：装了第三方壁纸时，截桌面拍到的是系统原来的壁纸）。只写日志（grep `capture-probe`），不存屏幕内容。
// wallpaper：起来后 5 秒内按 Win + D 露出桌面。比三种抓法——srccopy（现在的）、captureblt（多带一个标志）、wgc（Windows.Graphics.Capture 抓整块屏）：
//   1. 桌面上本来就有第三方壁纸的话，前两种各和 wgc 差百分之几的像素（real 那几行）；
//   2. 自己摆三块纯色小窗，不用装任何壁纸软件：static = 壁纸软件放静态图的位置（图标底下、系统壁纸上面，GDI 画），
//      dynamic = 同一个位置、D3D 交换链画（动态壁纸），pin = 顶层、调淡的分层窗口（调淡的钉图，PLAN-v50 R269 第 2 条）。
//      control 是一块普通的置顶窗口，哪种抓法都该拍得到：它是 no 就说明摆歪了、被挡了，这一轮不算数。
//   每种抓法一行：拍没拍到、中位 / 最大毫秒；最后一行 verdict 对静态、动态、钉图各说一个：拍得到它的抓法里最省事的那种。
// blink：3 秒后每 0.5 秒带 CAPTUREBLT 抓一次、共 10 次，再不带标志抓 10 次。人盯着鼠标指针看闪不闪（系统带这个标志抓时会先藏指针，程序量不到）。
// 桌面那一层怎么找、小窗怎么挂，照 Lively 源码里抄的微软说明：Win11 24H2 起 Progman 不留画面（WS_EX_NOREDIRECTIONBITMAP），图标是分层子窗口，
// 壁纸要自己建一扇分层子窗口夹在图标和系统壁纸之间；以前的系统是挂到图标后面那扇 WorkerW 里。
// 小窗挂在资源管理器的窗口下面，我们的界面线程卡住桌面也跟着没反应：所以有总时限，到点直接退出，窗口由系统收走。
// ponytail: dynamic 只摆了微软说明里推荐的那种（blt 模式的交换链）；浏览器内核、DirectComposition 画的壁纸没摆，靠 real 那几行在真机器上看。
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct3D11;
using Windows.Win32.Graphics.Dxgi;
using Windows.Win32.Graphics.Dxgi.Common;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.System.Com;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal static partial class CaptureProbe
{
    private const int LimitMs = 60_000;
    private const int PatchSide = 120;
    private const int PatchGap = 20;

    // COLORREF：0x00BBGGRR
    private const uint StaticColor = 0x008C1EE6;
    private const uint DynamicColor = 0x005AC81E;
    private const uint ControlColor = 0x00C83C1E;
    private const uint White = 0x00FFFFFF;
    private const uint Black = 0x00000000;

    /// <summary>50% 的白盖在 ControlColor 上是什么样：线性混合时会亮一些，比的时候放得宽。</summary>
    private const uint PinColor = 0x00E6AFA5;

    private static readonly string[] Methods = ["srccopy", "captureblt", "wgc"];

    /// <summary>四块小窗在屏幕上的位置（物理像素）；Pin 盖着 Control 的右半边。</summary>
    private readonly record struct Spot(PixelBounds Static, PixelBounds Dynamic, PixelBounds Control, PixelBounds Pin);

    /// <summary>一种抓法每次都拍到了哪几块。</summary>
    private readonly record struct Seen(bool Control, bool Static, bool Dynamic, bool Pin);

    private static async Task WallpaperAsync()
    {
        using var limit = new Timer(_ => Environment.Exit(8), null, LimitMs, Timeout.Infinite);
        await Task.Delay(5000);

        var screens = ScreenCapture.Monitors();
        // 要赶在 0x052C 和自己的小窗之前数：只数别人的
        var foreign = ForeignWallpapers();
        var (parent, after, raised) = DesktopLayer();
        await Task.Delay(500);
        Log.Info($"capture-probe wallpaper os={Environment.OSVersion.Version.Build} raised={raised} layer={parent != IntPtr.Zero} " +
                 $"foreign={foreign.Count} foreignLayered={foreign.Layered} screens={screens.Count}");

        for (var index = 0; index < screens.Count; index++)
        {
            await CompareRealAsync(index, screens[index].Bounds);
        }

        var primary = screens.FindIndex(screen => screen.Bounds.Contains(0, 0));
        if (primary < 0 || parent == IntPtr.Zero || FindSpot(screens[primary].Bounds) is not { } spot)
        {
            // 桌面没露出来，或者没找到放壁纸的那一层（上面那行 layer=False）
            Log.Info("capture-probe wallpaper verdict=no-desktop");
            return;
        }

        var windows = new List<IntPtr>();
        VideoPatch? video = null;
        try
        {
            var childStyle = raised ? 0x00080000u /* LAYERED */ : 0u;
            windows.Add(Patch("Static", StaticColor, childStyle, parent, after, spot.Static, 255));
            var surface = Patch("Dynamic", Black, childStyle, parent, after, spot.Dynamic, 255);
            windows.Add(surface);
            video = surface == IntPtr.Zero ? null : VideoPatch.Create(surface);
            windows.Add(Patch("Control", ControlColor, 0, IntPtr.Zero, new IntPtr(-1) /* HWND_TOPMOST */, spot.Control, 255));
            windows.Add(Patch("Pin", White, 0x00080000u, IntPtr.Zero, new IntPtr(-1), spot.Pin, 128));
            video?.Present();
            await Task.Delay(500);
            Log.Info($"capture-probe wallpaper patches={windows.Count(window => window != IntPtr.Zero)}/4 swapchain={video is not null}");

            var seen = new Dictionary<string, Seen>();
            for (var index = 0; index < screens.Count; index++)
            {
                foreach (var method in Methods)
                {
                    var result = await MeasureAsync(method, index, screens[index].Bounds, index == primary ? spot : null, video);
                    if (index == primary)
                    {
                        seen[method] = result;
                    }
                }
            }

            Log.Info($"capture-probe wallpaper verdict={Verdict(seen, video is not null)}");
        }
        finally
        {
            video?.Dispose();
            foreach (var window in windows.Where(window => window != IntPtr.Zero))
            {
                DestroyWindow(window);
            }

            // 老系统上小窗的残影会留在壁纸上，叫那一层重画
            RedrawWindow(parent, IntPtr.Zero, IntPtr.Zero, 0x0001 | 0x0004 | 0x0080 /* INVALIDATE | ERASE | ALLCHILDREN */);
        }
    }

    private static async Task BlinkAsync()
    {
        await Task.Delay(3000);
        var screens = ScreenCapture.Monitors();
        foreach (var rop in new[] { ScreenCapture.SrcCopy | ScreenCapture.CaptureBlt, ScreenCapture.SrcCopy })
        {
            Log.Info($"capture-probe blink captureblt={rop != ScreenCapture.SrcCopy} begin");
            for (var round = 0; round < 10; round++)
            {
                foreach (var screen in screens)
                {
                    ScreenCapture.CaptureForProbe(screen.Bounds, rop);
                }

                await Task.Delay(500);
            }
        }

        Log.Info("capture-probe blink done");
    }

    /// <summary>
    /// 三样各由哪种抓法拍得到（从省事到费事，取第一个；none = 都不行，- = 没摆出来）。srccopy = 现在就拍得到，根因不在抓屏函数；
    /// invalid = 普通的置顶窗口都没拍到，这一轮不算数。
    /// </summary>
    private static string Verdict(Dictionary<string, Seen> seen, bool hasVideo)
    {
        if (!seen["srccopy"].Control || !seen["captureblt"].Control)
        {
            return "invalid";
        }

        return $"static={First(item => item.Static)} dynamic={(hasVideo ? First(item => item.Dynamic) : "-")} pin={First(item => item.Pin)}";

        string First(Func<Seen, bool> caught) => Methods.FirstOrDefault(method => caught(seen[method])) ?? "none";
    }

    /// <summary>一种抓法在一块屏上连抓几次：每次都拍到才算 yes；时间记中位和最大。</summary>
    private static async Task<Seen> MeasureAsync(
        string method, int index, PixelBounds bounds, Spot? spot, VideoPatch? video)
    {
        // wgc 每次都新建设备（真用起来也是这样），连着建太多系统会偶尔起不来（REVIEW 里记过），少跑几次
        var rounds = method == "wgc" ? 5 : 10;
        var times = new List<double>();
        var failed = 0;
        var (control, still, moving, pin) = (100, 100, 100, 100);
        // 连着两次抓不到就不等了（wgc 起不来时一次要等 3 秒，总时限就那么多）
        for (var round = 0; round < rounds && failed < 2; round++)
        {
            video?.Present();
            await Task.Delay(100);
            var began = Stopwatch.GetTimestamp();
            var bgra = await GrabAsync(method, bounds);
            if (bgra is null)
            {
                failed++;
                continue;
            }

            times.Add(Stopwatch.GetElapsedTime(began).TotalMilliseconds);
            if (spot is { } at)
            {
                // Control 的右半边被 Pin 盖着，只看左半边
                control = Math.Min(control, Share(bgra, bounds, at.Control with { Right = at.Pin.Left }, ControlColor, 24));
                still = Math.Min(still, Share(bgra, bounds, at.Static, StaticColor, 24));
                moving = Math.Min(moving, Share(bgra, bounds, at.Dynamic, DynamicColor, 24));
                pin = Math.Min(pin, Share(bgra, bounds, at.Pin, PinColor, 60));
            }
        }

        times.Sort();
        var taken = times.Count > 0;
        Log.Info($"capture-probe wallpaper method={method} screen={index} size={bounds.Width}x{bounds.Height} failed={failed} " +
                 (taken ? $"ms={times[times.Count / 2]:F0}/{times[^1]:F0}" : "ms=-") +
                 (taken && spot is not null
                     ? $" control={YesNo(control)} static={YesNo(still)} dynamic={(video is null ? "-" : YesNo(moving))} pin={YesNo(pin)}"
                     : string.Empty));
        return taken && spot is not null ? new Seen(control >= 60, still >= 60, video is not null && moving >= 60, pin >= 60) : default;
    }

    /// <summary>大半是那个颜色 = yes，几乎没有 = no；中间的写百分数（桌面图标压着一部分、只画了一半）。</summary>
    private static string YesNo(int share) => share >= 60 ? "yes" : share <= 10 ? "no" : $"{share}%";

    /// <summary>真的桌面（不管有没有第三方壁纸）：两种 BitBlt 各和 wgc 差多少。动态壁纸两次抓的不是同一帧，有几成差别是正常的。</summary>
    private static async Task CompareRealAsync(int index, PixelBounds bounds)
    {
        var reference = await GrabAsync("wgc", bounds);
        var plain = await GrabAsync("srccopy", bounds);
        var layered = await GrabAsync("captureblt", bounds);
        Log.Info($"capture-probe wallpaper real screen={index} srccopy-vs-wgc={Difference(plain, reference)} " +
                 $"captureblt-vs-wgc={Difference(layered, reference)} srccopy-vs-captureblt={Difference(plain, layered)}");
    }

    private static string Difference(byte[]? a, byte[]? b)
    {
        if (a is null || b is null || a.Length != b.Length)
        {
            return "-";
        }

        var changed = 0;
        for (var offset = 0; offset < a.Length; offset += 4)
        {
            if (Math.Abs(a[offset] - b[offset]) > 16 || Math.Abs(a[offset + 1] - b[offset + 1]) > 16 || Math.Abs(a[offset + 2] - b[offset + 2]) > 16)
            {
                changed++;
            }
        }

        return $"{changed * 100.0 / (a.Length / 4):F1}%";
    }

    /// <summary>area 往里收 8 像素，隔 6 像素取一个点，百分之几是 color（每个通道差 tolerance 以内）。</summary>
    private static int Share(byte[] bgra, PixelBounds screen, PixelBounds area, uint color, int tolerance)
    {
        var (red, green, blue) = ((int)(color & 0xFF), (int)((color >> 8) & 0xFF), (int)((color >> 16) & 0xFF));
        var (hits, total) = (0, 0);
        for (var y = area.Top + 8; y < area.Bottom - 8; y += 6)
        {
            for (var x = area.Left + 8; x < area.Right - 8; x += 6)
            {
                var offset = ((y - screen.Top) * screen.Width + (x - screen.Left)) * 4;
                total++;
                if (Math.Abs(bgra[offset] - blue) <= tolerance && Math.Abs(bgra[offset + 1] - green) <= tolerance &&
                    Math.Abs(bgra[offset + 2] - red) <= tolerance)
                {
                    hits++;
                }
            }
        }

        return total == 0 ? 0 : hits * 100 / total;
    }

    private static async Task<byte[]?> GrabAsync(string method, PixelBounds bounds)
    {
        if (method != "wgc")
        {
            return ScreenCapture.CaptureForProbe(
                bounds, method == "captureblt" ? ScreenCapture.SrcCopy | ScreenCapture.CaptureBlt : ScreenCapture.SrcCopy);
        }

        // 整段放后台、限 3 秒：有人记到过系统的抓屏服务要两分钟才报超时，不能卡在界面线程上
        var monitor = MonitorAt(bounds);
        var grab = Task.Run(() => GrabWithWgcAsync(monitor, bounds));
        if (await Task.WhenAny(grab, Task.Delay(3000)) != grab)
        {
            Log.Warn("capture-probe wallpaper wgc-timeout");
            return null;
        }

        return await grab;
    }

    /// <summary>WGC 抓一块屏的第一帧；建不起来、大小和屏幕对不上返回 null。</summary>
    private static async Task<byte[]?> GrabWithWgcAsync(IntPtr monitor, PixelBounds bounds)
    {
        try
        {
            using var context = D3DContext.Create(out _);
            if (context is null || WgcInterop.ForMonitor(monitor) is not { } item)
            {
                return null;
            }

            if (item.Size.Width != bounds.Width || item.Size.Height != bounds.Height)
            {
                Log.Warn($"capture-probe wallpaper wgc-size {item.Size.Width}x{item.Size.Height} screen={bounds.Width}x{bounds.Height}");
                return null;
            }

            using var canvas = CanvasDevice.CreateFromDirect3D11Device(context.WinRt);
            var arrived = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var pool = Direct3D11CaptureFramePool.CreateFreeThreaded(context.WinRt, DirectXPixelFormat.B8G8R8A8UIntNormalized, 1, item.Size);
            pool.FrameArrived += (sender, _) =>
            {
                try
                {
                    using var frame = sender.TryGetNextFrame();
                    if (frame is null || arrived.Task.IsCompleted)
                    {
                        return;
                    }

                    using var surface = frame.Surface;
                    using var bitmap = CanvasBitmap.CreateFromDirect3D11Surface(canvas, surface);
                    arrived.TrySetResult(bitmap.GetPixelBytes());
                }
                catch (Exception ex)
                {
                    arrived.TrySetException(ex);
                }
            };
            using var session = pool.CreateCaptureSession(item);
            try
            {
                session.IsCursorCaptureEnabled = false;
                session.IsBorderRequired = false;
            }
            catch
            {
                // 老系统没有这两个属性：抓的时候屏幕边上闪一下黄框
            }

            session.StartCapture();
            return await Task.WhenAny(arrived.Task, Task.Delay(2500)) == arrived.Task ? await arrived.Task : null;
        }
        catch (Exception ex)
        {
            Log.Warn($"capture-probe wallpaper wgc-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
            return null;
        }
    }

    private static unsafe IntPtr MonitorAt(PixelBounds bounds)
        => (IntPtr)PInvoke.MonitorFromPoint(
            new System.Drawing.Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST).Value;

    /// <summary>
    /// 壁纸软件放窗口的那一层：挂在谁下面、排在哪扇后面、是不是 24H2 起的新结构。发 0x052C 让资源管理器把图标和壁纸分成两层
    /// （没写进文档，壁纸软件都这么做；分开以后一直到资源管理器重启都是分开的，看不出区别）。
    /// </summary>
    private static (IntPtr Parent, IntPtr After, bool Raised) DesktopLayer()
    {
        var progman = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Progman", null);
        if (progman == IntPtr.Zero)
        {
            return default;
        }

        var raised = (Native.GetWindowLong(progman, -20 /* GWL_EXSTYLE */) & 0x00200000 /* NOREDIRECTIONBITMAP */) != 0;
        SendMessageTimeoutW(progman, 0x052C, new IntPtr(0xD), new IntPtr(1), 0, 1000, out _);
        if (raised)
        {
            return (progman, FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null), true);
        }

        var icons = IntPtr.Zero;
        for (var count = 0; count < 200 && (icons = FindWindowEx(IntPtr.Zero, icons, "WorkerW", null)) != IntPtr.Zero; count++)
        {
            if (FindWindowEx(icons, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
            {
                return (FindWindowEx(IntPtr.Zero, icons, "WorkerW", null), IntPtr.Zero, false);
            }
        }

        return default;
    }

    /// <summary>桌面那一层里看得见的、不是资源管理器自己的窗口有几扇，其中几扇是分层的。</summary>
    private static (int Count, int Layered) ForeignWallpapers()
    {
        var progman = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Progman", null);
        GetWindowThreadProcessId(progman, out var explorer);
        var parents = new List<IntPtr> { progman };
        // 新结构里铺壁纸的 WorkerW 在 Progman 下面，老结构里是顶层的
        foreach (var owner in new[] { IntPtr.Zero, progman })
        {
            parents.AddRange(Children(owner, "WorkerW"));
        }

        var found = parents.Where(parent => parent != IntPtr.Zero).SelectMany(parent => Children(parent, null)).Distinct().Where(window =>
        {
            GetWindowThreadProcessId(window, out var process);
            return process != explorer && IsWindowVisible(window);
        }).ToList();
        return (found.Count, found.Count(window => (Native.GetWindowLong(window, -20) & 0x00080000) != 0));
    }

    private static List<IntPtr> Children(IntPtr parent, string? className)
    {
        var result = new List<IntPtr>();
        var after = IntPtr.Zero;
        while (result.Count < 200 && (after = FindWindowEx(parent, after, className, null)) != IntPtr.Zero)
        {
            result.Add(after);
        }

        return result;
    }

    /// <summary>离主屏中间最近的一块空地：三块小窗排一行，底下全是桌面。</summary>
    private static Spot? FindSpot(PixelBounds screen)
    {
        const int width = PatchSide * 3 + PatchGap * 2;
        var places = new List<(int X, int Y)>();
        for (var y = screen.Top + 40; y + PatchSide < screen.Bottom - 40; y += 60)
        {
            for (var x = screen.Left + 40; x + width < screen.Right - 40; x += 60)
            {
                places.Add((x, y));
            }
        }

        var (middleX, middleY) = (screen.Left + (screen.Width - width) / 2, screen.Top + (screen.Height - PatchSide) / 2);
        foreach (var (left, top) in places.OrderBy(place => Math.Abs(place.X - middleX) + Math.Abs(place.Y - middleY)))
        {
            var open = true;
            for (var y = 0; open && y <= PatchSide; y += 40)
            {
                for (var x = 0; open && x <= width; x += 40)
                {
                    open = IsDesktopAt(left + x, top + y);
                }
            }

            if (open)
            {
                var step = PatchSide + PatchGap;
                var control = Square(left + step * 2, top);
                return new Spot(Square(left, top), Square(left + step, top), control, control with { Left = control.Left + PatchSide / 2 });
            }
        }

        return null;

        static PixelBounds Square(int x, int y) => new(x, y, x + PatchSide, y + PatchSide);
    }

    private static unsafe bool IsDesktopAt(int x, int y)
    {
        var root = PInvoke.GetAncestor(PInvoke.WindowFromPoint(new System.Drawing.Point(x, y)), GET_ANCESTOR_FLAGS.GA_ROOT);
        var name = stackalloc char[32];
        return new ReadOnlySpan<char>(name, Math.Clamp(GetClassName((IntPtr)root.Value, name, 32), 0, 32)) is "Progman" or "WorkerW";
    }

    /// <summary>一块纯色小窗。parent 是零 = 顶层小窗，否则是它的子窗口；带 LAYERED 的按 alpha 调透明度。</summary>
    private static unsafe IntPtr Patch(string kind, uint color, uint exStyle, IntPtr parent, IntPtr after, PixelBounds at, byte alpha)
    {
        var instance = new HINSTANCE(PInvoke.GetModuleHandle(default(PCWSTR)).Value);
        var className = "KittyTools.CaptureProbe." + kind;
        var windowClass = new WNDCLASSEXW
        {
            cbSize = (uint)sizeof(WNDCLASSEXW),
            lpfnWndProc = &PatchProc,
            hInstance = instance,
            // 自检跑完就退，画刷和窗口类跟着进程走
            hbrBackground = new HBRUSH(CreateSolidBrush(color)),
        };
        fixed (char* pointer = className)
        {
            windowClass.lpszClassName = new PCWSTR(pointer);
            if (PInvoke.RegisterClassEx(in windowClass) == 0)
            {
                Log.Warn($"capture-probe wallpaper class-failed {kind} {Marshal.GetLastWin32Error()}");
                return IntPtr.Zero;
            }
        }

        var origin = new System.Drawing.Point(0, 0);
        uint style;
        if (parent == IntPtr.Zero)
        {
            style = 0x80000000; // WS_POPUP
            exStyle |= 0x00000008 | 0x00000080 | 0x08000000; // TOPMOST | TOOLWINDOW | NOACTIVATE
        }
        else
        {
            style = 0x40000000; // WS_CHILD
            exStyle |= 0x00000004; // NOPARENTNOTIFY：别去打扰资源管理器
            PInvoke.ClientToScreen(new HWND(parent), &origin);
        }

        var window = (IntPtr)Native.CreateWindowEx(
            exStyle, className, string.Empty, style, at.Left - origin.X, at.Top - origin.Y, at.Width, at.Height,
            new HWND(parent), IntPtr.Zero, instance, (void*)0).Value;
        if (window == IntPtr.Zero)
        {
            Log.Warn($"capture-probe wallpaper window-failed {kind} {Marshal.GetLastWin32Error()}");
            return IntPtr.Zero;
        }

        if ((exStyle & 0x00080000) != 0)
        {
            SetLayeredWindowAttributes(window, 0, alpha, 0x2 /* LWA_ALPHA */);
        }

        SetWindowPos(
            window, after, at.Left - origin.X, at.Top - origin.Y, at.Width, at.Height, 0x0010 | 0x0040 /* NOACTIVATE | SHOWWINDOW */);
        return window;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static LRESULT PatchProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
        => PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);

    /// <summary>拿交换链往小窗上画纯色（DynamicColor）。做不成（没有显卡、交换链建不出来）就没有 dynamic 这一项。</summary>
    private sealed unsafe class VideoPatch : IDisposable
    {
        private readonly D3DContext _context;
        private IDXGISwapChain1* _swap;
        private ID3D11RenderTargetView* _view;

        private VideoPatch(D3DContext context) => _context = context;

        public static VideoPatch? Create(IntPtr window)
        {
            if (D3DContext.Create(out _) is not { } context)
            {
                return null;
            }

            var patch = new VideoPatch(context);
            try
            {
                patch.Attach(window);
                return patch;
            }
            catch (Exception ex)
            {
                Log.Warn($"capture-probe wallpaper swapchain-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
                patch.Dispose();
                return null;
            }
        }

        private void Attach(IntPtr window)
        {
            IDXGIDevice* device = null;
            IDXGIAdapter* adapter = null;
            IDXGIFactory2* factory = null;
            ID3D11Texture2D* buffer = null;
            try
            {
                var iid = typeof(IDXGIDevice).GUID;
                _context.Device->QueryInterface(&iid, (void**)&device).ThrowOnFailure();
                device->GetAdapter(&adapter);
                Require(adapter);
                iid = typeof(IDXGIFactory2).GUID;
                adapter->GetParent(&iid, (void**)&factory);
                Require(factory);
                // Width / Height 是 0：照窗口的大小
                var description = new DXGI_SWAP_CHAIN_DESC1
                {
                    Format = DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM,
                    SampleDesc = new DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
                    BufferUsage = DXGI_USAGE.DXGI_USAGE_RENDER_TARGET_OUTPUT,
                    BufferCount = 1,
                    SwapEffect = DXGI_SWAP_EFFECT.DXGI_SWAP_EFFECT_DISCARD,
                };
                IDXGISwapChain1* swap = null;
                factory->CreateSwapChainForHwnd((IUnknown*)_context.Device, new HWND(window), &description, null, null, &swap);
                Require(swap);
                _swap = swap;
                iid = typeof(ID3D11Texture2D).GUID;
                swap->GetBuffer(0, &iid, (void**)&buffer);
                Require(buffer);
                ID3D11RenderTargetView* view = null;
                _context.Device->CreateRenderTargetView((ID3D11Resource*)buffer, null, &view);
                Require(view);
                _view = view;
            }
            finally
            {
                if (buffer is not null)
                {
                    buffer->Release();
                }

                if (factory is not null)
                {
                    factory->Release();
                }

                if (adapter is not null)
                {
                    adapter->Release();
                }

                if (device is not null)
                {
                    device->Release();
                }
            }

            static void Require(void* pointer)
            {
                if (pointer is null)
                {
                    throw new InvalidOperationException();
                }
            }
        }

        public void Present()
        {
            var color = stackalloc float[4];
            color[0] = (DynamicColor & 0xFF) / 255f;
            color[1] = ((DynamicColor >> 8) & 0xFF) / 255f;
            color[2] = ((DynamicColor >> 16) & 0xFF) / 255f;
            color[3] = 1;
            _context.Context->ClearRenderTargetView(_view, color);
            _swap->Present(0, default);
        }

        public void Dispose()
        {
            if (_view is not null)
            {
                _view->Release();
                _view = null;
            }

            if (_swap is not null)
            {
                _swap->Release();
                _swap = null;
            }

            _context.Dispose();
        }
    }

    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindowEx(IntPtr parent, IntPtr after, string? className, string? title);

    [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW")]
    private static partial IntPtr SendMessageTimeoutW(IntPtr window, int message, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(IntPtr window);

    [LibraryImport("user32.dll", EntryPoint = "GetClassNameW")]
    private static unsafe partial int GetClassName(IntPtr window, char* name, int max);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetLayeredWindowAttributes(IntPtr window, uint key, byte alpha, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RedrawWindow(IntPtr window, IntPtr rect, IntPtr region, uint flags);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateSolidBrush(uint color);
}
