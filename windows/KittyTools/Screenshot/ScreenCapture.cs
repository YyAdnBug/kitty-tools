// 冻结帧：按下热键先把每块显示器 BitBlt 成 32 位 BGRA（物理像素、自上而下），
// 之后框选、裁剪、放大镜都只读这一帧，不会出现「框完再截」时画面已经变了。
// 受保护内容（DRM）截出来是黑的；HDR 按 SDR，见 PLAN §9.1 的 ponytail。
// 带上鼠标指针（PLAN-v11 F5，mac X8，设置 › 截图，默认关）：按快捷键那一刻的指针，BitBlt 完画进鼠标所在那块屏的冻结帧
// （GetCursorInfo + DrawIconEx，指针藏着时不画）。
using System.Runtime.InteropServices;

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
    public static List<FrozenScreen> CaptureAll(bool withCursor = false, bool pointerScreenOnly = false, bool recording = false)
    {
        // 晾衣绳的绳子那一层不进截图（卡片小窗本来就不进，绳子是分层窗口、设不了「不进截图」）：拍之前藏起来
        ClotheslineLayer.HideForCapture();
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

            var bgra = Capture(bounds, cursor);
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

    private static List<IntPtr>? _collected;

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

    /// <summary>
    /// 截图历史「改标注」（PLAN-v8 第 3 批）的冻结帧：鼠标所在那块屏大小，深灰底，原图 1:1 摆在正中。
    /// 比这块屏还大的（长截图）返回 null。<paramref name="placed"/> 是图在这块屏里的位置（物理像素）。
    /// </summary>
    internal static FrozenScreen? CanvasAtCursor(byte[] bgra, int width, int height, out Core.RectD placed)
    {
        placed = default;
        Windows.Win32.PInvoke.GetCursorPos(out var cursor);
        var monitor = (IntPtr)Windows.Win32.PInvoke.MonitorFromPoint(
            cursor, Windows.Win32.Graphics.Gdi.MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST).Value;
        var (bounds, scale) = MonitorOf(monitor);
        if (width <= 0 || height <= 0 || width > bounds.Width || height > bounds.Height ||
            bgra.Length < width * height * 4)
        {
            return null;
        }

        var canvas = new byte[bounds.Width * bounds.Height * 4];
        for (var index = 0; index < canvas.Length; index += 4)
        {
            canvas[index] = 0x20;
            canvas[index + 1] = 0x20;
            canvas[index + 2] = 0x20;
            canvas[index + 3] = 0xFF;
        }

        var left = (bounds.Width - width) / 2;
        var top = (bounds.Height - height) / 2;
        for (var row = 0; row < height; row++)
        {
            Buffer.BlockCopy(bgra, row * width * 4, canvas, ((top + row) * bounds.Width + left) * 4, width * 4);
        }

        placed = new Core.RectD(left, top, width, height);
        return new FrozenScreen { Index = 0, Bounds = bounds, Scale = scale, Bgra = canvas };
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

    /// <summary>截屏幕上一块（物理像素）；给高度动画探针逐帧看窗口边缘用。</summary>
    internal static byte[]? CaptureRegion(PixelBounds bounds)
    {
        ClotheslineLayer.HideForCapture();
        // 长截图一帧接一帧地拍：录屏时盖在屏上的那几样一直让开，停拍一会儿自己露回来
        CaptureCover.Hide(bounds);
        return Capture(bounds);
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

    private static byte[]? Capture(PixelBounds bounds, CursorShot? cursor = null)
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
            if (!BitBlt(memoryDc, 0, 0, bounds.Width, bounds.Height, screenDc, bounds.Left, bounds.Top, 0x00CC0020))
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
