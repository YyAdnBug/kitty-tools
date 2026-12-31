// 冻结那一刻的顶层窗口（Z 序从上到下），给悬停、吸附用：看得见、没最小化、没被隐藏的窗口；
// 边界取 DWMWA_EXTENDED_FRAME_BOUNDS（不含看不见的拉伸边）。
// 冻结帧上没有的、指针碰不到的不算（PLAN-v50，mac keptOwnWindows / raisedOwnWindows）：设了「不进截图」的（自家的角落缩略图、晾衣绳卡片、
// 录制条，别的程序的同样拍不到）、点穿的（盖在屏幕上的边框、浮层）、提示的舞台（比形状大得多，框选就行）、不到 20 见方的、桌面本身——
// 不然悬停、单击落在一块看不见的窗口上。停在桌面上没有洞，单击选整块屏（mac 同）。整扇调成全透明的同样不算；铺满一块屏、只有零星几点东西的
// 透明窗口（语音输入、自动化工具）光看属性认不出，遮罩出来以后再单独看一眼（ScreenshotSession.DropIfClearAsync，PLAN-v63）。
using System.Runtime.InteropServices;

namespace KittyTools;

internal readonly record struct SnapWindow(PixelBounds Bounds, int Z, IntPtr Hwnd);

internal static unsafe partial class WindowList
{
    public static List<SnapWindow> Capture()
    {
        var result = new List<SnapWindow>();
        _result = result;
        var callback = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)&Collect;
        EnumWindows(callback, IntPtr.Zero);
        _result = null;
        return result;
    }

    private static List<SnapWindow>? _result;

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvStdcall) })]
    private static int Collect(IntPtr hwnd, IntPtr data)
    {
        try
        {
            // 录屏时盖在屏上的摄像头小窗、点按圈、按键胶囊、选区边框不算（PLAN-v52，mac 悬停窗口也选不到它们）：它们不在冻结帧里
            if (_result is null || !IsWindowVisible(hwnd) || IsIconic(hwnd) || hwnd == CameraBubble.Handle || LayeredLayer.Owns(hwnd) ||
                RecordingFrame.Owns(hwnd))
            {
                return 1;
            }

            if (DwmGetWindowAttribute(hwnd, 14, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
            {
                return 1;
            }

            PixelBounds bounds;
            if (DwmGetWindowAttribute(hwnd, 9, out RECT frame, Marshal.SizeOf<RECT>()) == 0)
            {
                bounds = new PixelBounds(frame.Left, frame.Top, frame.Right, frame.Bottom);
            }
            else if (GetWindowRect(hwnd, out var rect))
            {
                bounds = new PixelBounds(rect.Left, rect.Top, rect.Right, rect.Bottom);
            }
            else
            {
                return 1;
            }

            if (bounds.Width < 20 || bounds.Height < 20 ||
                (GetWindowDisplayAffinity(hwnd, out var affinity) && affinity == 0x11 /* WDA_EXCLUDEFROMCAPTURE */) ||
                (GetWindowLong(hwnd, -20 /* GWL_EXSTYLE */) & 0x20 /* WS_EX_TRANSPARENT */) != 0 ||
                (GetLayeredWindowAttributes(hwnd, out _, out var alpha, out var layered) && (layered & 2 /* LWA_ALPHA */) != 0 && alpha == 0) ||
                NoticeHost.IsStage(hwnd) || IsDesktop(hwnd))
            {
                return 1;
            }

            _result.Add(new SnapWindow(bounds, _result.Count, hwnd));
        }
        catch
        {
            // 枚举回调里不能抛。
        }

        return 1;
    }

    /// <summary>这扇窗口能不能透：分层的，或者没有自己的底图、全靠合成画的；别的窗口一定不透，不用单独看。</summary>
    public static bool MayBeClear(IntPtr hwnd)
        => (GetWindowLong(hwnd, -20 /* GWL_EXSTYLE */) & (0x00080000 /* WS_EX_LAYERED */ | 0x00200000 /* WS_EX_NOREDIRECTIONBITMAP */)) != 0;

    /// <summary>铺着壁纸和桌面图标的那一两扇窗口。</summary>
    private static bool IsDesktop(IntPtr hwnd)
    {
        var name = stackalloc char[32];
        return new ReadOnlySpan<char>(name, Math.Clamp(GetClassName(hwnd, name, 32), 0, 32)) is "Progman" or "WorkerW";
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial int EnumWindows(IntPtr callback, IntPtr data);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(IntPtr hwnd);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(IntPtr hwnd, out RECT rect);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowDisplayAffinity(IntPtr hwnd, out uint affinity);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetLayeredWindowAttributes(IntPtr hwnd, out uint key, out byte alpha, out uint flags);

    [LibraryImport("user32.dll", EntryPoint = "GetClassNameW")]
    private static partial int GetClassName(IntPtr hwnd, char* name, int max);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(IntPtr hwnd, int index);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out RECT value, int size);
}
