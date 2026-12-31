// 一扇点穿的分层小窗口（PLAN-v52 复查）：录屏时盖在屏上的点按圈、按键胶囊（InputOverlay）、画的线（RecordPen），选区边框的发光（RecordingFrame）各用几扇。
// Win2D 画好，UpdateLayeredWindow 逐像素透明地交给系统（同 CameraBubble、ReminderGlow）；点穿、不激活、不进任务栏和 Alt+Tab、一直在最前面。
// 录屏录得到它（所见即所得，同 mac）：不设「不进截图录屏」（这台机器上分层窗口设了它连屏幕上都不显示）。截图拍屏的那一下由 CaptureCover
// 叫露着的这些全变透明，拍完放回来；截图的窗口列表跳过它们（Owns）。都在 UI 线程上用。
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Windows.UI;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal sealed unsafe partial class LayeredLayer
{
    private const uint WsPopup = 0x80000000;
    private const uint ExStyle = 0x00000008 /* TOPMOST */ | 0x00000080 /* TOOLWINDOW */ | 0x08000000 /* NOACTIVATE */ |
                                 0x00080000 /* LAYERED */ | 0x00000020 /* TRANSPARENT：点穿 */;

    private const string ClassName = "KittyTools.LayeredLayer";

    private static readonly delegate* unmanaged[Stdcall]<HWND, uint, WPARAM, LPARAM, LRESULT> ProcPtr = &Proc;
    private static readonly List<LayeredLayer> All = new();
    private static bool _registered;

    private IntPtr _hwnd;
    private bool _visible;
    private PixelRect _frame;
    private object? _stamp;
    private double _opacity = 1;
    private CanvasRenderTarget? _canvas;
    private byte[]? _pixels;
    private IntPtr _bitmap;
    private IntPtr _bits;
    private int _width;
    private int _height;

    /// <summary>是不是这里的窗口（截图的窗口列表跳过：它们不在冻结帧里，悬停也选不到）。</summary>
    public static bool Owns(IntPtr hwnd) => RecordPen.Owns(hwnd) || All.Exists(layer => layer._hwnd == hwnd);

    /// <summary>露出来时排在哪扇窗口后面（0 = 最前面）：录屏画的线垫在画布后面，不会压到控制条上。</summary>
    public IntPtr Behind { get; init; }

    /// <summary>有没有露着的碰到 area（截图只在拍得到它们时才要让开）。</summary>
    public static bool Meets(PixelRect area) => All.Exists(layer => layer._visible && RecordCameraRules.Overlaps(layer._frame, area));

    /// <summary>该让开了 / 该露回来了（CaptureCover）。</summary>
    public static void RefreshCover()
    {
        foreach (var layer in All)
        {
            layer.Fade();
        }
    }

    /// <summary>整扇的不透明度（边框的发光会呼吸）。</summary>
    public void SetOpacity(double opacity)
    {
        if (opacity != _opacity)
        {
            _opacity = opacity;
            Fade();
        }
    }

    /// <summary>只换整体透明度，不重画。</summary>
    private void Fade()
    {
        if (_visible)
        {
            var blend = Blend();
            UpdateLayeredWindow(_hwnd, IntPtr.Zero, null, null, IntPtr.Zero, null, 0, &blend, 0x2 /* ULW_ALPHA */);
        }
    }

    /// <summary>
    /// 画一遍、摆到 window（屏幕物理像素），没露着就露出来。draw 里用屏幕坐标；clip 外面的裁掉（整个在外面就藏起来）；
    /// stamp 说的是画的什么，和上次一样、地方也没变就不重画。交回：是不是刚露出来的（它到了最前面，要压在它上面的得再提一次）。
    /// </summary>
    public bool Paint(PixelRect window, PixelRect clip, object stamp, Action<CanvasDrawingSession> draw)
    {
        var (left, top) = (Math.Max(window.X, clip.X), Math.Max(window.Y, clip.Y));
        var target = new PixelRect(left, top, Math.Min(window.Right, clip.Right) - left, Math.Min(window.Bottom, clip.Bottom) - top);
        if (target.IsEmpty)
        {
            Hide();
            return false;
        }

        if ((_visible && target == _frame && stamp.Equals(_stamp)) || !Ensure())
        {
            return false;
        }

        try
        {
            if (!Reserve(target.Width, target.Height) || _canvas is not { } canvas || _pixels is not { } pixels)
            {
                return false;
            }

            using (var ds = canvas.CreateDrawingSession())
            {
                ds.Clear(Color.FromArgb(0, 0, 0, 0));
                ds.Transform = Matrix3x2.CreateTranslation(-target.X, -target.Y);
                draw(ds);
            }

            canvas.GetPixelBytes(pixels.AsBuffer(), 0, 0, target.Width, target.Height);
            var row = target.Width * 4;
            for (var y = 0; y < target.Height; y++)
            {
                Marshal.Copy(pixels, y * row, _bits + y * _width * 4, row);
            }

            Present(target);
        }
        catch (Exception ex)
        {
            // 显卡掉了（驱动重置、远程桌面切换）：丢掉这一套，下一帧重建
            Log.Warn($"record.layer-draw-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
            Release();
            return false;
        }

        (_frame, _stamp) = (target, stamp);
        if (_visible)
        {
            return false;
        }

        _visible = true;
        SetWindowPos(
            _hwnd, Behind != IntPtr.Zero ? Behind : -1 /* HWND_TOPMOST */, 0, 0, 0, 0,
            0x0001 | 0x0002 | 0x0010 | 0x0040 /* NOSIZE NOMOVE NOACTIVATE SHOWWINDOW */);
        return true;
    }

    public IntPtr Handle => _hwnd;

    /// <summary>露着就提到最前面。</summary>
    public void Raise()
    {
        if (_visible)
        {
            SetWindowPos(_hwnd, -1, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        }
    }

    /// <summary>藏起来；窗口和画布留着下次用。</summary>
    public void Hide()
    {
        if (_visible)
        {
            _visible = false;
            _stamp = null;
            ShowWindow(_hwnd, 0 /* SW_HIDE */);
        }
    }

    /// <summary>收掉：窗口、画布都放掉。</summary>
    public void Close()
    {
        Hide();
        Release();
        All.Remove(this);
        if (_hwnd != IntPtr.Zero)
        {
            DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }
    }

    private BlendFunction Blend()
        => new() { SourceConstantAlpha = (byte)(CaptureCover.Covered ? 0 : Math.Round(255 * _opacity)), AlphaFormat = 1 /* AC_SRC_ALPHA */ };

    private void Present(PixelRect target)
    {
        var screenDc = GetDC(IntPtr.Zero);
        var memoryDc = CreateCompatibleDC(screenDc);
        var previous = SelectObject(memoryDc, _bitmap);
        try
        {
            var position = new Point32 { X = target.X, Y = target.Y };
            var size = new Size32 { Width = target.Width, Height = target.Height };
            var source = new Point32();
            var blend = Blend();
            if (!UpdateLayeredWindow(_hwnd, screenDc, &position, &size, memoryDc, &source, 0, &blend, 0x2 /* ULW_ALPHA */))
            {
                Log.Warn($"record.layer-update-failed {Marshal.GetLastWin32Error()}");
            }
        }
        finally
        {
            SelectObject(memoryDc, previous);
            DeleteDC(memoryDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    /// <summary>画布和交给系统的位图不够大才重建，每次多备一点（胶囊越打越长）。</summary>
    private bool Reserve(int width, int height)
    {
        if (_canvas is not null && width <= _width && height <= _height)
        {
            return true;
        }

        Release();
        (_width, _height) = ((width + 127) / 128 * 128, (height + 31) / 32 * 32);
        var screenDc = GetDC(IntPtr.Zero);
        try
        {
            var info = new BitmapInfo { Size = 40, Width = _width, Height = -_height, Planes = 1, BitCount = 32 };
            _bitmap = CreateDIBSection(screenDc, &info, 0, out _bits, IntPtr.Zero, 0);
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, screenDc);
        }

        if (_bitmap == IntPtr.Zero || _bits == IntPtr.Zero)
        {
            Release();
            return false;
        }

        _pixels = new byte[_width * _height * 4];
        _canvas = new CanvasRenderTarget(CanvasDevice.GetSharedDevice(), _width, _height, 96);
        return true;
    }

    private void Release()
    {
        _canvas?.Dispose();
        _canvas = null;
        _pixels = null;
        (_width, _height) = (0, 0);
        if (_bitmap != IntPtr.Zero)
        {
            DeleteObject(_bitmap);
            _bitmap = IntPtr.Zero;
            _bits = IntPtr.Zero;
        }
    }

    private bool Ensure()
    {
        if (_hwnd != IntPtr.Zero)
        {
            return true;
        }

        var instance = new HINSTANCE(PInvoke.GetModuleHandle(default(PCWSTR)).Value);
        if (!_registered)
        {
            var windowClass = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = ProcPtr,
                hInstance = instance,
            };
            fixed (char* className = ClassName)
            {
                windowClass.lpszClassName = new PCWSTR(className);
                if (PInvoke.RegisterClassEx(in windowClass) == 0)
                {
                    Log.Warn($"record.layer-class-failed {Marshal.GetLastWin32Error()}");
                    return false;
                }
            }

            _registered = true;
        }

        _hwnd = (IntPtr)Native.CreateWindowEx(
            ExStyle, ClassName, string.Empty, WsPopup, 0, 0, 1, 1, default, IntPtr.Zero, instance, (void*)0).Value;
        if (_hwnd == IntPtr.Zero)
        {
            Log.Warn($"record.layer-create-failed {Marshal.GetLastWin32Error()}");
            return false;
        }

        All.Add(this);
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
    private static partial bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr hwnd, int command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(IntPtr hwnd);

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
