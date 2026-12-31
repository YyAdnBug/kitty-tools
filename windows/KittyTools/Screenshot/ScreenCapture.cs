// 冻结帧：按下热键先把每块显示器 BitBlt 成 32 位 BGRA（物理像素、自上而下），
// 之后框选、裁剪、放大镜都只读这一帧，不会出现「框完再截」时画面已经变了。
// 受保护内容（DRM）截出来是黑的。开着 HDR 的屏不用 BitBlt（它把按 HDR 画的内容——HDR 视频、浏览器里的 HDR 图、游戏——
// 不除 SDR 白直接截断，一片过曝，2026-12-08 用户反馈）：走 HdrCapture（WGC 抓浮点帧、按那块屏的 SDR 白换回 sRGB），抓不到才退回 BitBlt。
// 带上鼠标指针（PLAN-v11 F5，mac X8，设置 › 截图，默认关）：按快捷键那一刻的指针，BitBlt 完画进鼠标所在那块屏的冻结帧
// （GetCursorInfo + DrawIconEx，指针藏着时不画）。
using System.Runtime.InteropServices;
using KittyTools.Core;

namespace KittyTools;

internal readonly record struct PixelBounds(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;

    public int Height => Bottom - Top;

    public bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;
}

internal sealed class FrozenScreen
{
    public required int Index { get; init; }

    public required PixelBounds Bounds { get; init; }

    public required double Scale { get; init; }

    public required byte[] Bgra { get; set; }

    public int Width => Bounds.Width;

    public int Height => Bounds.Height;

    /// <summary>
    /// 会话结束时把像素放掉：这块「宽 × 高 × 4」的数组在大对象堆里，
    /// 光等 GC 就是「截一次图多 32 MB、关掉不还」（第二版 §2 第 6 条）。
    /// 调用之后不能再画这一帧。
    /// </summary>
    public void ReleasePixels() => Bgra = Array.Empty<byte>();

    public byte[] Crop(PixelBounds rect)
    {
        var left = Math.Clamp(rect.Left, 0, Width);
        var top = Math.Clamp(rect.Top, 0, Height);
        var right = Math.Clamp(rect.Right, left, Width);
        var bottom = Math.Clamp(rect.Bottom, top, Height);
        var width = right - left;
        var height = bottom - top;
        var result = new byte[width * height * 4];
        for (var row = 0; row < height; row++)
        {
            Buffer.BlockCopy(
                Bgra,
                ((top + row) * Width + left) * 4,
                result,
                row * width * 4,
                width * 4);
        }

        return result;
    }

    /// <summary>放大镜取色：物理像素坐标（屏内），返回 #RRGGBB。</summary>
    /// <summary>(x, y) 那个像素的颜色（夹在屏内；放大镜的色块、中心格描边按它的亮度挑黑白）。</summary>
    public (byte R, byte G, byte B) ColorAt(int x, int y)
    {
        x = Math.Clamp(x, 0, Width - 1);
        y = Math.Clamp(y, 0, Height - 1);
        var index = (y * Width + x) * 4;
        return (Bgra[index + 2], Bgra[index + 1], Bgra[index]);
    }

    public string HexAt(int x, int y)
    {
        x = Math.Clamp(x, 0, Width - 1);
        y = Math.Clamp(y, 0, Height - 1);
        var index = (y * Width + x) * 4;
        return $"#{Bgra[index + 2]:X2}{Bgra[index + 1]:X2}{Bgra[index]:X2}";
    }
}

internal static unsafe partial class ScreenCapture
{
    /// <param name="pointerScreenOnly">
    /// 设置 › 截图「只冻结鼠标所在的屏幕」（mac captureFreezesPointerScreen，2026-12-20）：只截鼠标那块屏，别的屏不截、不盖遮罩、照常显示。
    /// 认不出鼠标在哪块屏（刚拔屏）时照旧截每块。
    /// </param>
    /// <param name="recording">GDI 那条退路的录屏一帧帧来拿：盖在屏上的摄像头小窗、点按圈、按键胶囊要录进去，不让开（PLAN-v52）。</param>
    /// <param name="hdr">
    /// 开着 HDR 的屏走 HdrCapture（截图用；每块 HDR 屏要开一路 WGC，约 100 ms，所以每 33 ms 抓一次的 GDI 录屏不开它）；没开 HDR 的屏照旧。
    /// </param>
    public static List<FrozenScreen> CaptureAll(
        bool withCursor = false, bool pointerScreenOnly = false, bool recording = false, bool hdr = false)
    {
        // 晾衣绳的绳子那一层不进截图（卡片小窗本来就不进，绳子是分层窗口、设不了「不进截图」）：拍之前藏起来
        ClotheslineLayer.HideForCapture();
        // 截完正飞着的那张也不进；录屏时不藏（录屏录的是屏上看得到的样子）
        if (!recording)
        {
            ShotToss.HideForCapture();
        }

        var cursor = withCursor ? CurrentCursor() : null;
        var monitors = new List<IntPtr>();
        _collected = monitors;
        var callback = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr, RECT*, IntPtr, int>)&CollectMonitor;
        EnumDisplayMonitors(IntPtr.Zero, null, callback, IntPtr.Zero);
        _collected = null;
        if (pointerScreenOnly && monitors.Count > 1)
        {
            Windows.Win32.PInvoke.GetCursorPos(out var point);
            var pointer = (IntPtr)Windows.Win32.PInvoke.MonitorFromPoint(
                point, Windows.Win32.Graphics.Gdi.MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONULL).Value;
            if (monitors.Contains(pointer))
            {
                monitors = new List<IntPtr> { pointer };
            }
        }

        var screens = new List<FrozenScreen>();
        var deadline = Environment.TickCount64 + FreezeTimeoutMs;
        var index = 0;
        foreach (var monitor in monitors)
        {
            var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(monitor, ref info))
            {
                continue;
            }

            var dpiX = 96u;
            var dpiY = 96u;
            GetDpiForMonitor(monitor, 0, ref dpiX, ref dpiY);
            var bounds = new PixelBounds(
                info.rcMonitor.Left, info.rcMonitor.Top, info.rcMonitor.Right, info.rcMonitor.Bottom);
            if (!recording)
            {
                // 录屏时盖在屏上的摄像头小窗、点按圈、按键胶囊也不进截图（同 mac）：拍的这一下让开，拍完马上露回来
                CaptureCover.Hide(bounds);
            }

            // 让开之后才开 HDR 那一路：它的第一帧就是让开以后合成的
            byte[]? Grab() => (hdr ? CaptureHdr(monitor, bounds, withCursor) : null) ?? Capture(bounds, cursor);
            // 显卡驱动卡住时 BitBlt、开 HDR 那一路都可能不返回，在 UI 线程上直接调就整个程序跟着卡死：到点抛 TimeoutException。
            // 录屏那条退路在自己的线程上一帧帧地抓，不设时限。
            // ponytail: 等的时候 UI 线程停着（以前抓的时候也停着），最多 5 秒；要不停就得把 ScreenshotSession.Start 改成 async
            var bgra = recording ? Grab() : TimeLimit.Within(deadline, Grab);
            if (bgra is null)
            {
                continue;
            }

            screens.Add(new FrozenScreen
            {
                Index = index++,
                Bounds = bounds,
                Scale = Math.Max(1.0, dpiX / 96.0),
                Bgra = bgra,
            });
        }

        if (!recording)
        {
            CaptureCover.Show();
        }

        return screens.OrderBy(screen => screen.Bounds.Left).ThenBy(screen => screen.Bounds.Top).ToList();
    }

    /// <summary>EnumDisplayMonitors 当场回调，一根线程一份：录屏的线程和截图可能同时在列。</summary>
    [ThreadStatic]
    private static List<IntPtr>? _collected;

    /// <summary>几块屏一共最多抓多久（mac ScreenCapture.freezeTimeout）。平常几十毫秒，HDR 屏一百多。</summary>
    private const int FreezeTimeoutMs = 5000;

    /// <summary>
    /// 开着 HDR 的屏（HdrCapture）：指针由 WGC 自己画（withCursor）。没开 HDR、抓不到返回 null。
    /// 关那一路（放帧池、D3D 设备）要十几毫秒，放到线程池上做，不挡着遮罩出来。
    /// </summary>
    private static byte[]? CaptureHdr(IntPtr monitor, PixelBounds bounds, bool withCursor)
    {
        if (HdrCapture.Open(monitor, bounds, withCursor) is not { } hdr)
        {
            return null;
        }

        var pixels = hdr.Read(bounds);
        _ = Task.Run(hdr.Dispose);
        return pixels;
    }

    /// <summary>每块显示器的整块范围（物理像素，含任务栏）和缩放，按左上排（状态屏每屏一张面板）。不抓屏。</summary>
    public static List<(PixelBounds Bounds, double Scale)> Monitors()
    {
        var monitors = new List<IntPtr>();
        _collected = monitors;
        var callback = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr, RECT*, IntPtr, int>)&CollectMonitor;
        EnumDisplayMonitors(IntPtr.Zero, null, callback, IntPtr.Zero);
        _collected = null;

        var result = new List<(PixelBounds Bounds, double Scale)>();
        foreach (var monitor in monitors)
        {
            var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(monitor, ref info))
            {
                continue;
            }

            var dpiX = 96u;
            var dpiY = 96u;
            GetDpiForMonitor(monitor, 0, ref dpiX, ref dpiY);
            result.Add((
                new PixelBounds(info.rcMonitor.Left, info.rcMonitor.Top, info.rcMonitor.Right, info.rcMonitor.Bottom),
                Math.Max(1.0, dpiX / 96.0)));
        }

        return result.OrderBy(item => item.Bounds.Left).ThenBy(item => item.Bounds.Top).ToList();
    }

    /// <summary>
    /// R33 截图自检用的假冻结帧：主屏大小，深灰底上几块浅一点的「窗口」，不含任何真实的屏幕内容，
    /// 截出来的图可以直接推到公开的 windows-shots。
    /// </summary>
    internal static FrozenScreen Synthetic()
    {
        var monitor = (IntPtr)Windows.Win32.PInvoke.MonitorFromPoint(
            new System.Drawing.Point(0, 0), Windows.Win32.Graphics.Gdi.MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY).Value;
        var (bounds, scale) = MonitorOf(monitor);
        var width = Math.Max(800, bounds.Width);
        var height = Math.Max(600, bounds.Height);
        bounds = new PixelBounds(bounds.Left, bounds.Top, bounds.Left + width, bounds.Top + height);
        var bgra = new byte[width * height * 4];
        var blocks = new[]
        {
            (0.08, 0.10, 0.42, 0.55, (byte)0x3A, (byte)0x3C, (byte)0x44),
            (0.35, 0.30, 0.40, 0.45, (byte)0xE8, (byte)0xE8, (byte)0xEC),
            (0.62, 0.15, 0.30, 0.30, (byte)0x2F, (byte)0x6F, (byte)0xD6),
        };
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                byte b = 0x33, g = 0x2D, r = 0x2B;
                foreach (var (left, top, w, h, bb, gg, rr) in blocks)
                {
                    if (x >= left * width && x < (left + w) * width && y >= top * height && y < (top + h) * height)
                    {
                        (b, g, r) = (bb, gg, rr);
                    }
                }

                var index = (y * width + x) * 4;
                bgra[index] = b;
                bgra[index + 1] = g;
                bgra[index + 2] = r;
                bgra[index + 3] = 255;
            }
        }

        return new FrozenScreen { Index = 0, Bounds = bounds, Scale = scale, Bgra = bgra };
    }

    private static (PixelBounds Bounds, double Scale) MonitorOf(IntPtr monitor)
    {
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(monitor, ref info);
        var dpiX = 96u;
        var dpiY = 96u;
        GetDpiForMonitor(monitor, 0, ref dpiX, ref dpiY);
        return (new PixelBounds(info.rcMonitor.Left, info.rcMonitor.Top, info.rcMonitor.Right, info.rcMonitor.Bottom),
            Math.Max(1.0, dpiX / 96.0));
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvStdcall) })]
    private static int CollectMonitor(IntPtr monitor, IntPtr hdc, RECT* clip, IntPtr data)
    {
        _collected?.Add(monitor);
        return 1;
    }

    /// <summary>截屏幕上一块（物理像素）；给高度动画探针逐帧看窗口边缘用。开着 HDR 的屏上按 HDR 画的内容会过曝（长截图走 HdrCapture）。</summary>
    internal static byte[]? CaptureRegion(PixelBounds bounds)
    {
        MakeWay(bounds);
        return Capture(bounds);
    }

    /// <summary>拍 bounds 这一块之前，设不了「不进截图」的那几样让开（长截图读 HdrCapture 时自己调）。</summary>
    internal static void MakeWay(PixelBounds bounds)
    {
        ClotheslineLayer.HideForCapture();
        ShotToss.HideForCapture();
        // 长截图一帧接一帧地拍：录屏时盖在屏上的那几样一直让开，停拍一会儿自己露回来
        CaptureCover.Hide(bounds);
    }

    /// <summary>此刻的指针：句柄、热点对准的屏幕位置（物理像素）和热点偏移；指针藏着（打字时、触屏）返回 null。</summary>
    private static CursorShot? CurrentCursor()
    {
        var info = new CURSORINFO { cbSize = (uint)sizeof(CURSORINFO) };
        if (!GetCursorInfo(ref info) || (info.flags & CursorShowing) == 0 || info.hCursor == IntPtr.Zero)
        {
            return null;
        }

        var hotX = 0;
        var hotY = 0;
        if (GetIconInfo(info.hCursor, out var icon))
        {
            hotX = (int)icon.xHotspot;
            hotY = (int)icon.yHotspot;
            // GetIconInfo 交出来的两张位图归调用方删。
            if (icon.hbmMask != IntPtr.Zero)
            {
                DeleteObject(icon.hbmMask);
            }

            if (icon.hbmColor != IntPtr.Zero)
            {
                DeleteObject(icon.hbmColor);
            }
        }

        return new CursorShot(info.hCursor, info.ptScreenPos.X, info.ptScreenPos.Y, hotX, hotY);
    }

    private sealed record CursorShot(IntPtr Handle, int X, int Y, int HotX, int HotY);

    /// <summary>自检（CaptureProbe wallpaper / blink，issue #121）：换一个光栅码截一块，别的和截图走的一样；不藏我们自己的窗口。</summary>
    internal static byte[]? CaptureForProbe(PixelBounds bounds, uint rop) => Capture(bounds, null, rop);

    private static byte[]? Capture(PixelBounds bounds, CursorShot? cursor = null, uint rop = SrcCopy)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return null;
        }

        var screenDc = GetDC(IntPtr.Zero);
        if (screenDc == IntPtr.Zero)
        {
            return null;
        }

        IntPtr memoryDc = IntPtr.Zero;
        IntPtr bitmap = IntPtr.Zero;
        IntPtr previous = IntPtr.Zero;
        try
        {
            memoryDc = CreateCompatibleDC(screenDc);
            if (memoryDc == IntPtr.Zero)
            {
                return null;
            }

            var info = new BITMAPINFO
            {
                bmiHeader = new BITMAPINFOHEADER
                {
                    biSize = (uint)sizeof(BITMAPINFOHEADER),
                    biWidth = bounds.Width,
                    biHeight = -bounds.Height,
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = 0,
                },
            };
            bitmap = CreateDIBSection(screenDc, &info, 0, out var bits, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero || bits == IntPtr.Zero)
            {
                return null;
            }

            previous = SelectObject(memoryDc, bitmap);
            if (!BitBlt(memoryDc, 0, 0, bounds.Width, bounds.Height, screenDc, bounds.Left, bounds.Top, rop))
            {
                return null;
            }

            // 指针画在它所在的那块屏上（落在屏外的部分 GDI 自己裁掉）。
            if (cursor is not null && bounds.Contains(cursor.X, cursor.Y))
            {
                DrawIconEx(
                    memoryDc, cursor.X - cursor.HotX - bounds.Left, cursor.Y - cursor.HotY - bounds.Top,
                    cursor.Handle, 0, 0, 0, IntPtr.Zero, DiNormal);
                GdiFlush();
            }

            var bytes = new byte[bounds.Width * bounds.Height * 4];
            new ReadOnlySpan<byte>((void*)bits, bytes.Length).CopyTo(bytes);
            // GDI 的 32 位 DIB 里 alpha 是垃圾值，统一置不透明。
            for (var index = 3; index < bytes.Length; index += 4)
            {
                bytes[index] = 255;
            }

            return bytes;
        }
        finally
        {
            if (memoryDc != IntPtr.Zero && previous != IntPtr.Zero)
            {
                SelectObject(memoryDc, previous);
            }

            if (bitmap != IntPtr.Zero)
            {
                DeleteObject(bitmap);
            }

            if (memoryDc != IntPtr.Zero)
            {
                DeleteDC(memoryDc);
            }

            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    internal const uint SrcCopy = 0x00CC0020;

    /// <summary>和 SrcCopy 或起来用：连分层窗口一起拍。截图现在没带，带不带等自检量完再定（issue #121）。</summary>
    internal const uint CaptureBlt = 0x40000000;

    private const uint CursorShowing = 0x00000001;
    private const uint DiNormal = 0x0003;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CURSORINFO
    {
        public uint cbSize;
        public uint flags;
        public IntPtr hCursor;
        public POINT ptScreenPos;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ICONINFO
    {
        public int fIcon;
        public uint xHotspot;
        public uint yHotspot;
        public IntPtr hbmMask;
        public IntPtr hbmColor;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public uint biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public uint biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        public uint bmiColors;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial int EnumDisplayMonitors(IntPtr hdc, RECT* clip, IntPtr callback, IntPtr data);

    [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

    [LibraryImport("shcore.dll")]
    private static partial int GetDpiForMonitor(IntPtr monitor, int dpiType, ref uint dpiX, ref uint dpiY);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetDC(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial int ReleaseDC(IntPtr window, IntPtr dc);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateCompatibleDC(IntPtr dc);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateDIBSection(
        IntPtr dc, BITMAPINFO* info, uint usage, out IntPtr bits, IntPtr section, uint offset);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr SelectObject(IntPtr dc, IntPtr obj);

    [LibraryImport("gdi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool BitBlt(
        IntPtr destination, int x, int y, int width, int height, IntPtr source, int sourceX, int sourceY, uint rop);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr obj);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteDC(IntPtr dc);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorInfo(ref CURSORINFO info);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetIconInfo(IntPtr icon, out ICONINFO info);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DrawIconEx(
        IntPtr dc, int x, int y, IntPtr icon, int width, int height, uint step, IntPtr brush, uint flags);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GdiFlush();
}
