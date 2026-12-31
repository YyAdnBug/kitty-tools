// 盖在活缩略图上面的一小块画（插件「窗口切换器」，PLAN-v55）：缩略图是一扇扇盖在面板上面的小窗（LiveThumbnail），XAML 画的角标、悬停的钮
// 在它们下面看不见，只好另画一层——一扇分层小窗（UpdateLayeredWindow，32 位预乘 alpha，同 Screenshot/ClotheslineLayer），内容用 Win2D 画。
// 只管画：整扇点穿，鼠标落到下面面板里去。面板在同一个位置放着真的 XAML 钮（只是被缩略图盖着看不见），点、悬停、提示、读屏都归它们。
// 角标一张卡一扇，悬停的三颗钮共用一扇（跟着鼠标换地方）。画好的那张位图（几 KB）留到下一次画或收起：淡入淡出时换个透明度再交一次，不重画。
// 面板关掉时淡出的替身（Shell/PanelStandIn）也用它：不画，把屏幕上那一块照下来原地盖上（CoverScreen）。
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Core;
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

    /// <summary>位图里有没有每个像素自己的透明度（从屏幕照下来的没有）。</summary>
    private byte _alphaFormat;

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
            var bits = NewBitmap(screenDc, width, height, 1 /* AC_SRC_ALPHA */);
            if (bits == IntPtr.Zero)
            {
                Hide();
                return;
            }

            Marshal.Copy(pixels, 0, bits, Math.Min(pixels.Length, width * height * 4));
            if (!Reveal(x, y, alpha))
            {
                Hide();
            }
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

    /// <summary>
    /// 把屏幕上这一块（物理像素）此刻的样子照下来、原地盖上去；照不成是 false，不露面。behind：排在哪扇窗口后面（0 = 最上面）。
    /// </summary>
    public bool CoverScreen(PixelRect area, IntPtr behind = 0)
    {
        if (area.IsEmpty || !Ensure())
        {
            return false;
        }

        Drop();
        var screenDc = GetDC(IntPtr.Zero);
        try
        {
            return NewBitmap(screenDc, area.Width, area.Height, 0) != IntPtr.Zero &&
                   BitBlt(_dc, 0, 0, area.Width, area.Height, screenDc, area.X, area.Y, 0x00CC0020 /* SRCCOPY */) &&
                   Reveal(area.X, area.Y, byte.MaxValue, behind);
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    /// <summary>
    /// 只换整块的透明度（淡入淡出的一步），给了 at 时连位置一起挪，给了 height 时只露上面这么高（往屏幕底边外面沉的）；没画好过什么都不做。
    /// </summary>
    public void Fade(byte alpha, (int X, int Y)? at = null, int height = int.MaxValue)
    {
        if (_dc == IntPtr.Zero)
        {
            return;
        }

        var position = new Point32 { X = at?.X ?? 0, Y = at?.Y ?? 0 };
        Submit(alpha, at is null ? null : &position, height);
    }

    /// <summary>建一张空位图装进内存 DC（_bitmap、_dc、_size）；给出像素的地址，建不成是 0。</summary>
    private IntPtr NewBitmap(IntPtr screenDc, int width, int height, byte alphaFormat)
    {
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
            return IntPtr.Zero;
        }

        _dc = CreateCompatibleDC(screenDc);
        SelectObject(_dc, _bitmap);
        _size = new Size32 { Width = width, Height = height };
        _alphaFormat = alphaFormat;
        return bits;
    }

    /// <summary>把画好的那张摆到 (x, y) 露出来，排在 behind 后面（0 = 提到最上面）。</summary>
    private bool Reveal(int x, int y, byte alpha, IntPtr behind = 0)
    {
        var position = new Point32 { X = x, Y = y };
        const uint Flags = 0x0001 | 0x0002 | 0x0010 | 0x0040 | 0x0200; // NOSIZE NOMOVE NOACTIVATE SHOWWINDOW NOOWNERZORDER
        // behind 可能刚关掉，也可能是系统自己那一档的窗口（开始菜单、任务视图），排不进去就放到最上面
        return Submit(alpha, &position) &&
               ((behind != IntPtr.Zero && SetWindowPos(_hwnd, behind, 0, 0, 0, 0, Flags)) ||
                SetWindowPos(_hwnd, -1 /* HWND_TOPMOST */, 0, 0, 0, 0, Flags));
    }

    /// <summary>把画好的那张交给系统；position 是 null 就留在原处，height：只露上面这么高。</summary>
    private bool Submit(byte alpha, Point32* position, int height = int.MaxValue)
    {
        var size = _size with { Height = Math.Clamp(height, 1, _size.Height) };
        var source = new Point32();
        var blend = new BlendFunction { SourceConstantAlpha = alpha, AlphaFormat = _alphaFormat };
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
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool BitBlt(IntPtr target, int x, int y, int width, int height, IntPtr source, int sourceX, int sourceY, uint rop);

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
