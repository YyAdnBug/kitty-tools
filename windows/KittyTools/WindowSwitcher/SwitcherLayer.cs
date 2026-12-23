// 盖在活缩略图上面的一小块画（插件「窗口切换器」，PLAN-v55）：缩略图是一扇扇盖在面板上面的小窗（LiveThumbnail），XAML 画的角标、悬停的钮
// 在它们下面看不见，只好另画一层——一扇分层小窗（UpdateLayeredWindow，32 位预乘 alpha，同 Screenshot/ClotheslineLayer），内容用 Win2D 画。
// 只管画：整扇点穿，鼠标落到下面面板里去。面板在同一个位置放着真的 XAML 钮（只是被缩略图盖着看不见），点、悬停、提示、读屏都归它们。
// 角标一张卡一扇，悬停的三颗钮共用一扇（跟着鼠标换地方）。画好的那张位图（几 KB）留到下一次画或收起：淡入淡出时换个透明度再交一次，不重画。
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Windows.UI;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal sealed unsafe partial class SwitcherLayer : IDisposable
{
    private const string ClassName = "KittyTools.SwitcherLayer";
    private const uint WsPopup = 0x80000000;
    private const uint ExStyle = 0x00000008 /* TOPMOST */ | 0x00000080 /* TOOLWINDOW */ | 0x08000000 /* NOACTIVATE */ |
                                 0x00080000 /* LAYERED */ | 0x00000020 /* TRANSPARENT：点穿 */;

    private static readonly delegate* unmanaged[Stdcall]<HWND, uint, WPARAM, LPARAM, LRESULT> ProcPtr = &Proc;
    private static bool _registered;

    private readonly IntPtr _owner;
    private IntPtr _hwnd;

    /// <summary>画好的那张：装着位图的内存 DC、位图、多大。</summary>
    private IntPtr _dc;
    private IntPtr _bitmap;
    private Size32 _size;

    /// <summary>owner：盖在哪扇窗口上面（面板）。</summary>
    public SwitcherLayer(IntPtr owner) => _owner = owner;

    /// <summary>
    /// 画好、摆到屏幕上 (x, y)（物理像素）、提到最上面露出来；多大和 paint 里的单位都是 DIP，alpha 是整块的透明度。画不成就不露面。
    /// </summary>
    public void Show(int x, int y, double widthDip, double heightDip, double scale, byte alpha, Action<CanvasDrawingSession> paint)
    {
        if (!Ensure())
        {
            return;
        }

        Drop();
        var width = Math.Max(1, (int)Math.Ceiling(widthDip * scale));
        var height = Math.Max(1, (int)Math.Ceiling(heightDip * scale));
        var screenDc = GetDC(IntPtr.Zero);
        try
        {
            using var target = new CanvasRenderTarget(CanvasDevice.GetSharedDevice(), width, height, 96);
            using (var ds = target.CreateDrawingSession())
            {
                ds.Clear(Color.FromArgb(0, 0, 0, 0));
                ds.Transform = Matrix3x2.CreateScale((float)scale);
                paint(ds);
            }

            var pixels = target.GetPixelBytes();
            var info = new BitmapInfo
            {
                Size = 40, // sizeof(BITMAPINFOHEADER)
                Width = width,
                Height = -height,
                Planes = 1,
                BitCount = 32,
            };
            _bitmap = CreateDIBSection(screenDc, &info, 0, out var bits, IntPtr.Zero, 0);
            if (_bitmap == IntPtr.Zero || bits == IntPtr.Zero)
            {
                Hide();
                return;
            }

            Marshal.Copy(pixels, 0, bits, Math.Min(pixels.Length, width * height * 4));
            _dc = CreateCompatibleDC(screenDc);
            SelectObject(_dc, _bitmap);
            _size = new Size32 { Width = width, Height = height };
            var position = new Point32 { X = x, Y = y };
            if (!Submit(alpha, &position))
            {
                Hide();
                return;
            }

            // NOSIZE NOMOVE NOACTIVATE SHOWWINDOW NOOWNERZORDER
            SetWindowPos(_hwnd, -1 /* HWND_TOPMOST */, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0040 | 0x0200);
        }
        catch (Exception ex)
        {
            // 显卡掉了（驱动重置、远程桌面切换）：这一次不画，下次再试
            Log.Warn($"switcher.layer-draw-failed {ex.GetType().Name} {ex.HResult:X8}");
            Hide();
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    /// <summary>只换整块的透明度（淡入淡出的一步）；没画好过什么都不做。</summary>
    public void Fade(byte alpha)
    {
        if (_dc != IntPtr.Zero)
        {
            Submit(alpha, null);
        }
    }

    /// <summary>把画好的那张交给系统；position 是 null 就留在原处。</summary>
    private bool Submit(byte alpha, Point32* position)
    {
        var size = _size;
        var source = new Point32();
        var blend = new BlendFunction { SourceConstantAlpha = alpha, AlphaFormat = 1 /* AC_SRC_ALPHA */ };
        if (UpdateLayeredWindow(_hwnd, IntPtr.Zero, position, &size, _dc, &source, 0, &blend, 0x2 /* ULW_ALPHA */))
        {
            return true;
        }

        Log.Warn($"switcher.layer-update-failed {Marshal.GetLastWin32Error()}");
        return false;
    }

    private void Drop()
    {
        // 先放掉装着它的 DC，再删位图
        if (_dc != IntPtr.Zero)
        {
            DeleteDC(_dc);
            _dc = IntPtr.Zero;
        }

        if (_bitmap != IntPtr.Zero)
        {
            DeleteObject(_bitmap);
            _bitmap = IntPtr.Zero;
        }
    }

    public void Hide()
    {
        if (_hwnd != IntPtr.Zero)
        {
            ShowWindow(_hwnd, 0 /* SW_HIDE */);
        }
    }

    public void Dispose()
    {
        Drop();
        if (_hwnd != IntPtr.Zero)
        {
            DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }
    }

    private bool Ensure()
    {
        if (_hwnd != IntPtr.Zero)
        {
            return true;
        }

        if (!EnsureClass())
        {
            return false;
        }

        var module = PInvoke.GetModuleHandle(default(PCWSTR));
        _hwnd = (IntPtr)Native.CreateWindowEx(
            ExStyle, ClassName, string.Empty, WsPopup, 0, 0, 1, 1, new HWND((void*)_owner), IntPtr.Zero, new HINSTANCE(module.Value), (void*)0).Value;
        if (_hwnd == IntPtr.Zero)
        {
            Log.Warn($"switcher.layer-create-failed {Marshal.GetLastWin32Error()}");
            return false;
        }

        return true;
    }

    private static bool EnsureClass()
    {
        if (_registered)
        {
            return true;
        }

        var module = PInvoke.GetModuleHandle(default(PCWSTR));
        var windowClass = new WNDCLASSEXW
        {
            cbSize = (uint)sizeof(WNDCLASSEXW),
            lpfnWndProc = ProcPtr,
            hInstance = new HINSTANCE(module.Value),
        };
        fixed (char* className = ClassName)
        {
            windowClass.lpszClassName = new PCWSTR(className);
            if (PInvoke.RegisterClassEx(in windowClass) == 0)
            {
                Log.Warn($"switcher.layer-class-failed {Marshal.GetLastWin32Error()}");
                return false;
            }
        }

        _registered = true;
        return true;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static LRESULT Proc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
        => PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ClrUsed;
        public uint ClrImportant;
        public uint Colors;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point32
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Size32
    {
        public int Width;
        public int Height;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BlendFunction
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UpdateLayeredWindow(
        IntPtr hwnd, IntPtr destinationDc, Point32* position, Size32* size, IntPtr sourceDc, Point32* source,
        uint key, BlendFunction* blend, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr hwnd, int command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetDC(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial int ReleaseDC(IntPtr window, IntPtr dc);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateCompatibleDC(IntPtr dc);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateDIBSection(IntPtr dc, BitmapInfo* info, uint usage, out IntPtr bits, IntPtr section, uint offset);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr SelectObject(IntPtr dc, IntPtr obj);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr obj);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteDC(IntPtr dc);
}
