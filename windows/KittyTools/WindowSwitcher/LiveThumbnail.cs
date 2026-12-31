// 一扇窗口的活缩略图（插件「窗口切换器」，PLAN-v55）：切换器每张卡片上的那张图、「预览所选窗口」盖上去的那一层都是它。
// 系统的 DWM 缩略图（DwmRegisterThumbnail）直接由系统把那扇窗口此刻的画面画过来，不截图、不占我们的内存，一直是活的；但它只能画进
// 自己进程的一扇顶层窗口里，进不了 XAML。所以一张缩略图 = 一扇分层小窗（同 Screenshot/ShotFlash 的做法）：点穿、不激活、不进任务栏和
// Alt+Tab，圆角交给 DWM；拥有者是面板，一直盖在面板上面。整体透明度给小窗设（SetLayeredWindowAttributes），不用缩略图自己的那一个：
// 那是和小窗的黑底混，盖在别的窗口上会发黑。
// 最小化着的窗口系统给的是它最小化之前的最后一帧；一开机就最小化着、从来没露过面的，系统只有一条标题栏那么大的一块（MinWidth ×
// MinHeight 以下）——当没有，卡片画图标。
// 不设「不进截图」（设了它的分层窗口在用户那台机器上连屏幕上都不显示）：面板开着时本来就会进截图，和 mac 一样。
// ponytail: 每张建一扇小窗、收起就销毁（四十张约 8 ms）；要更快就留着复用。
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal sealed unsafe partial class LiveThumbnail : IDisposable
{
    private const string ClassName = "KittyTools.LiveThumbnail";
    private const uint WsPopup = 0x80000000;
    private const uint ExStyle = 0x00000008 /* TOPMOST */ | 0x00000080 /* TOOLWINDOW */ | 0x08000000 /* NOACTIVATE */ |
                                 0x00080000 /* LAYERED */ | 0x00000020 /* TRANSPARENT：点穿 */;

    private const int MinWidth = 200;
    private const int MinHeight = 50;

    /// <summary>圆角两档（DWM_WINDOW_CORNER_PREFERENCE）：卡片上的小图用小的，盖在窗口上的那一层和窗口自己一样大。Windows 10 上没有圆角。</summary>
    public const int SmallCorner = 3;

    public const int WindowCorner = 2;

    private static readonly delegate* unmanaged[Stdcall]<HWND, uint, WPARAM, LPARAM, LRESULT> ProcPtr = &Proc;
    private static HINSTANCE _instance;
    private static bool _registered;

    private readonly Rect _crop;
    private IntPtr _hwnd;
    private IntPtr _thumbnail;

    private LiveThumbnail(IntPtr hwnd, IntPtr thumbnail, Rect crop)
    {
        _hwnd = hwnd;
        _thumbnail = thumbnail;
        _crop = crop;
    }

    /// <summary>建一张，先不露面；系统给不出画面（窗口刚没了、从来没露过面的）是 null。owner：盖在哪扇窗口上面，没有给 0。</summary>
    public static LiveThumbnail? Create(IntPtr source, IntPtr owner, byte opacity, int corner)
    {
        if (!EnsureClass())
        {
            return null;
        }

        var hwnd = (IntPtr)Native.CreateWindowEx(
            ExStyle, ClassName, string.Empty, WsPopup, 0, 0, 1, 1, new HWND((void*)owner), IntPtr.Zero, _instance, (void*)0).Value;
        if (hwnd == IntPtr.Zero)
        {
            Log.Warn($"switcher.thumbnail-create-failed {Marshal.GetLastWin32Error()}");
            return null;
        }

        if (DwmRegisterThumbnail(hwnd, source, out var thumbnail) != 0)
        {
            DestroyWindow(hwnd);
            return null;
        }

        if (DwmQueryThumbnailSourceSize(thumbnail, out var size) != 0 || size.Width < MinWidth || size.Height < MinHeight)
        {
            DwmUnregisterThumbnail(thumbnail);
            DestroyWindow(hwnd);
            return null;
        }

        DwmSetWindowAttribute(hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, &corner, sizeof(int));
        var noBorder = 0xFFFFFFFEu; // DWMWA_COLOR_NONE
        DwmSetWindowAttribute(hwnd, 34 /* DWMWA_BORDER_COLOR */, &noBorder, sizeof(uint));
        SetLayeredWindowAttributes(hwnd, 0, opacity, 0x2 /* LWA_ALPHA */);
        // 窗口四周看不见的那一圈（拉大小用的）缩略图里也有，裁掉
        var insets = OpenWindows.Insets(source);
        return new LiveThumbnail(hwnd, thumbnail, new Rect
        {
            Left = (int)Math.Round(size.Width * insets.Left),
            Top = (int)Math.Round(size.Height * insets.Top),
            Right = size.Width - (int)Math.Round(size.Width * insets.Right),
            Bottom = size.Height - (int)Math.Round(size.Height * insets.Bottom),
        });
    }

    /// <summary>
    /// 摆到屏幕上这一块（物理像素），画面铺满。within：面板正在变大变小，只露它此刻框里的那部分（小窗不归面板裁）；一点都不在里面时藏着，
    /// 给出 false。
    /// </summary>
    public bool Place(PixelRect box, PixelRect? within = null)
    {
        if (_hwnd == IntPtr.Zero || box.IsEmpty)
        {
            return false;
        }

        var seen = box;
        var flags = NoZOrder | NoActivate | NoOwnerZOrder;
        if (within is { } frame)
        {
            var (left, top) = (Math.Max(box.X, frame.X), Math.Max(box.Y, frame.Y));
            seen = new PixelRect(left, top, Math.Min(box.Right, frame.Right) - left, Math.Min(box.Bottom, frame.Bottom) - top);
            if (seen.IsEmpty)
            {
                SetWindowPos(_hwnd, IntPtr.Zero, 0, 0, 0, 0, flags | NoSize | NoMove | HideWindowFlag);
                return false;
            }

            flags |= ShowWindowFlag;
        }

        // 两遍：小窗建在主屏上，挪到缩放不同的屏时系统可能把大小按缩放比改掉，第二遍已经在那块屏上了（没改的话第二遍什么都不做）
        for (var pass = 0; pass < 2; pass++)
        {
            SetWindowPos(_hwnd, IntPtr.Zero, seen.X, seen.Y, seen.Width, seen.Height, flags);
        }

        var properties = new Properties
        {
            Flags = 0x1 /* 目标框 */ | 0x2 /* 源框 */ | 0x4 /* 透明度 */ | 0x8 /* 可见 */,
            // 整张的框，露在小窗外面的由系统裁掉
            Destination = new Rect { Left = box.X - seen.X, Top = box.Y - seen.Y, Right = box.Right - seen.X, Bottom = box.Bottom - seen.Y },
            Source = _crop,
            Opacity = 255,
            Visible = 1,
        };
        DwmUpdateThumbnailProperties(_thumbnail, &properties);
        return true;
    }

    /// <summary>露出来，插在 after 正下面（TopMost = 最上面）。</summary>
    public void Show(IntPtr after)
        => SetWindowPos(_hwnd, after, 0, 0, 0, 0, NoSize | NoMove | NoActivate | ShowWindowFlag | NoOwnerZOrder);

    public const nint TopMost = -1;

    /// <summary>整扇的透明度（跟着面板淡入）。</summary>
    public void SetOpacity(byte opacity) => SetLayeredWindowAttributes(_hwnd, 0, opacity, 0x2 /* LWA_ALPHA */);

    public void Dispose()
    {
        if (_thumbnail != IntPtr.Zero)
        {
            DwmUnregisterThumbnail(_thumbnail);
            _thumbnail = IntPtr.Zero;
        }

        if (_hwnd != IntPtr.Zero)
        {
            DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }
    }

    private static bool EnsureClass()
    {
        if (_registered)
        {
            return true;
        }

        var module = PInvoke.GetModuleHandle(default(PCWSTR));
        _instance = new HINSTANCE(module.Value);
        var windowClass = new WNDCLASSEXW
        {
            cbSize = (uint)sizeof(WNDCLASSEXW),
            lpfnWndProc = ProcPtr,
            hInstance = _instance,
            // 画面到之前是黑的（整个进程只建这一个画刷，不释放）
            hbrBackground = new Windows.Win32.Graphics.Gdi.HBRUSH(CreateSolidBrush(0)),
        };
        fixed (char* className = ClassName)
        {
            windowClass.lpszClassName = new PCWSTR(className);
            if (PInvoke.RegisterClassEx(in windowClass) == 0)
            {
                Log.Warn($"switcher.thumbnail-class-failed {Marshal.GetLastWin32Error()}");
                return false;
            }
        }

        _registered = true;
        return true;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static LRESULT Proc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
        => PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);

    private const uint NoSize = 0x0001;
    private const uint NoMove = 0x0002;
    private const uint NoZOrder = 0x0004;
    private const uint NoActivate = 0x0010;
    private const uint ShowWindowFlag = 0x0040;
    private const uint HideWindowFlag = 0x0080;
    private const uint NoOwnerZOrder = 0x0200;

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Size32
    {
        public int Width;
        public int Height;
    }

    /// <summary>
    /// DWM_THUMBNAIL_PROPERTIES。头文件里按 1 字节对齐（45 字节），这里照 .NET 一向的写法用默认对齐（48 字节）：两种读法 Visible 都读出非零、
    /// SourceClientOnly 都读出 0——所以 SourceClientOnly 永远不能设。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Properties
    {
        public uint Flags;
        public Rect Destination;
        public Rect Source;
        public byte Opacity;
        public int Visible;
        public int SourceClientOnly;
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmRegisterThumbnail(IntPtr destination, IntPtr source, out IntPtr thumbnail);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmUnregisterThumbnail(IntPtr thumbnail);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmUpdateThumbnailProperties(IntPtr thumbnail, Properties* properties);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmQueryThumbnailSourceSize(IntPtr thumbnail, out Size32 size);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr hwnd, int attribute, void* value, int size);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateSolidBrush(uint color);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(IntPtr hwnd);
}
