// 录屏的选区边框（2026-10-29 用户反馈：开录后选区的边框就没了，不知道在录哪）。照 mac ScreenRecorder.showFrame：
// 倒数一开始就出、停止 / 放弃 / 取消那一刻收；选区外一圈 2 的截图强调色（品牌粉）实线（RecordingFrameRules）。
// 贴着屏幕边、外面放不下的那一侧：录屏收进选区里面画（线不进录屏，整屏、最大化的窗口也看得出在录哪；mac 是不画，
// 用户反馈「还是没有边框」后改的），这几条要设「不进截图 / 录屏」，设不上（老系统）就照 mac 不画；长截图一律只画外面。
// mac 倒数时走蚂蚁线、录制中带呼吸发光、暂停时灰色虚线；这里只画静止的实线，暂停时换成灰色（PLAN-v43 R230，mac systemGray）。
// 蚂蚁线、虚线、发光做不到：四条细窗口只能整条填一种颜色，透明的大窗口在用户机器上是白的（MAC-DIFF）。
// 四条细窗口各占一条边，纯色靠窗口类的背景画刷（不建 XAML、不自己画）；WS_EX_LAYERED | WS_EX_TRANSPARENT 让鼠标点穿，
// 不激活、不进任务栏和 Alt+Tab。
// 「不进截图 / 录屏」（WDA_EXCLUDEFROMCAPTURE）只设在收进选区里面的那几条上：用户机器上（2026-10-29 实测，对照条
// 看不到）设了它的这种分层窗口连屏幕上都不显示，四条全设时边框整个看不见。选区外的线本来就不在录屏 / 长截图裁的范围里。
// 录的是一扇窗口时（WGC 跟着窗口录），每 200 ms 按窗口现在的位置重摆。
// 长截图也用它（同 mac ScrollCapture 的 ScrollBorderView）：另一套四条，录屏时也能截长图，两套各管各的。
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal static unsafe partial class RecordingFrame
{
    private const string ClassName = "KittyTools.RecordingFrame";
    private const uint WsPopup = 0x80000000;
    private const uint WsExFlags = 0x00000008 /* TOPMOST */ | 0x00000080 /* TOOLWINDOW */ |
                                   0x08000000 /* NOACTIVATE */ | 0x00080000 /* LAYERED */ | 0x00000020 /* TRANSPARENT */;

    private static readonly delegate* unmanaged[Stdcall]<HWND, uint, WPARAM, LPARAM, LRESULT> WndProcPtr = &WndProc;
    private static readonly Frame Recording = new("record", insideAtEdges: true);
    private static readonly Frame Scrolling = new("scroll", insideAtEdges: false);
    private static HINSTANCE _instance;
    private static bool _registered;

    /// <summary>录屏：倒数开始时出（倒数过就已经在了，录屏开始时再调是空操作）。window 不是 0 时跟着那扇窗口走。</summary>
    public static void Show(PixelBounds region, IntPtr window = default) => Recording.Show(region, window);

    public static void Hide() => Recording.Hide();

    /// <summary>长截图：选区收起、开始滚时出，完成 / 放弃时收。</summary>
    public static void ShowScrolling(PixelBounds region) => Scrolling.Show(region, IntPtr.Zero);

    public static void HideScrolling() => Scrolling.Hide();

    /// <summary>长截图对不上时边框变橙、接上了换回粉色（REVIEW G2，mac ScrollBorderView）。</summary>
    public static void SetScrollingLost(bool lost) => Scrolling.SetTint(OrangeStrips, lost);

    /// <summary>录屏暂停时边框换成灰色、继续时换回粉色（PLAN-v43 R230，mac ScrollBorderView.setPaused）。</summary>
    public static void SetRecordingPaused(bool paused) => Recording.SetTint(GrayStrips, paused);

    /// <summary>画橙色 / 灰色的那几条（WM_ERASEBKGND 里查）：窗口类的画刷是粉色，录屏、长截图两套共用，不能改类。</summary>
    private static readonly HashSet<nint> OrangeStrips = new();
    private static readonly HashSet<nint> GrayStrips = new();
    private static IntPtr _orangeBrush;
    private static IntPtr _grayBrush;

    private sealed class Frame
    {
        private readonly string _name;
        private readonly bool _insideAtEdges;
        private readonly IntPtr[] _strips = new IntPtr[4];
        private bool _shown;
        private IntPtr _window;
        private PixelBounds _region;
        private DispatcherQueueTimer? _follow;

        public Frame(string name, bool insideAtEdges)
        {
            _name = name;
            _insideAtEdges = insideAtEdges;
        }

        public void Show(PixelBounds region, IntPtr window)
        {
            if (_shown || !EnsureClass())
            {
                return;
            }

            _shown = true;
            _window = window;
            var created = 0;
            for (var i = 0; i < _strips.Length; i++)
            {
                var hwnd = (IntPtr)Native.CreateWindowEx(
                    WsExFlags, ClassName, string.Empty, WsPopup, 0, 0, 0, 0, default, IntPtr.Zero, _instance, (void*)0).Value;
                _strips[i] = hwnd;
                if (hwnd == IntPtr.Zero)
                {
                    // 日志可记 _name：哪一圈边框（Border(…) 传进来的那几个词）
                    Log.Warn($"record.frame-create-failed {_name} {Marshal.GetLastWin32Error()}");
                    continue;
                }

                created++;
                if (!SetLayeredWindowAttributes(hwnd, 0, 255, 0x2 /* LWA_ALPHA */))
                {
                    Log.Warn($"record.frame-layered-failed {_name} {Marshal.GetLastWin32Error()}");
                }
            }

            Place(window != IntPtr.Zero && WindowBounds(window) is { } bounds ? bounds : region);
            if (window != IntPtr.Zero)
            {
                _follow = DispatcherQueue.GetForCurrentThread()!.CreateTimer();
                _follow.Interval = TimeSpan.FromMilliseconds(200);
                _follow.IsRepeating = true;
                _follow.Tick += (_, _) =>
                {
                    if (WindowBounds(_window) is { } moved && moved != _region)
                    {
                        Place(moved);
                    }
                };
                _follow.Start();
            }

            Log.Info($"record.frame-shown {_name} created={created}");
        }

        public void SetTint(HashSet<nint> strips, bool on)
        {
            foreach (var hwnd in _strips)
            {
                if (hwnd == IntPtr.Zero || (on ? !strips.Add(hwnd) : !strips.Remove(hwnd)))
                {
                    continue;
                }

                InvalidateRect(hwnd, IntPtr.Zero, true);
            }
        }

        public void Hide()
        {
            if (!_shown)
            {
                return;
            }

            SetTint(OrangeStrips, false);
            SetTint(GrayStrips, false);

            _shown = false;
            _window = IntPtr.Zero;
            _follow?.Stop();
            _follow = null;
            for (var i = 0; i < _strips.Length; i++)
            {
                if (_strips[i] != IntPtr.Zero)
                {
                    DestroyWindow(_strips[i]);
                    _strips[i] = IntPtr.Zero;
                }
            }
        }

        private void Place(PixelBounds region)
        {
            _region = region;
            var monitor = PInvoke.MonitorFromPoint(
                new System.Drawing.Point(region.Left + region.Width / 2, region.Top + region.Height / 2),
                MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
            var info = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
            if (monitor == default || !PInvoke.GetMonitorInfo(monitor, ref info))
            {
                return;
            }

            var strips = RecordingFrameRules.Strips(
                region.Left, region.Top, region.Right, region.Bottom,
                info.rcMonitor.left, info.rcMonitor.top, info.rcMonitor.right, info.rcMonitor.bottom,
                Displays.ScaleOf(monitor), insideAtEdges: _insideAtEdges);
            // 坐标不算隐私：真机上边框没出来时，看日志就知道是没建出来、摆错了地方，还是四条都是空的。
            Log.Info($"record.frame-place {_name} region={region.Left},{region.Top},{region.Right},{region.Bottom} " +
                     $"screen={info.rcMonitor.left},{info.rcMonitor.top},{info.rcMonitor.right},{info.rcMonitor.bottom} " +
                     $"strips={string.Join(' ', strips.Select(strip => strip.IsEmpty ? "-" : $"{strip.X},{strip.Y},{strip.Width}x{strip.Height}"))}");
            for (var i = 0; i < _strips.Length; i++)
            {
                var hwnd = _strips[i];
                if (hwnd == IntPtr.Zero)
                {
                    continue;
                }

                var strip = strips[i];
                if (strip.IsEmpty)
                {
                    ShowWindow(hwnd, 0 /* SW_HIDE */);
                    continue;
                }

                // 收进选区里面的线要「不进录屏」，设不上就不画；选区外的线不设（设了在用户机器上屏幕上也看不见）。
                // 跟着窗口走时同一条可能从外面挪到里面，每次都重设。
                var inside = strip.X >= region.Left && strip.Y >= region.Top &&
                             strip.X + strip.Width <= region.Right && strip.Y + strip.Height <= region.Bottom;
                if (!SetWindowDisplayAffinity(hwnd, inside ? 0x11u /* WDA_EXCLUDEFROMCAPTURE */ : 0u /* WDA_NONE */))
                {
                    Log.Warn($"record.frame-affinity-failed {_name} inside={inside} {Marshal.GetLastWin32Error()}");
                    if (inside)
                    {
                        ShowWindow(hwnd, 0 /* SW_HIDE */);
                        continue;
                    }
                }

                if (!SetWindowPos(hwnd, new IntPtr(-1) /* HWND_TOPMOST */, strip.X, strip.Y, strip.Width, strip.Height,
                        0x0010 /* SWP_NOACTIVATE */ | 0x0040 /* SWP_SHOWWINDOW */))
                {
                    Log.Warn($"record.frame-pos-failed {_name} {Marshal.GetLastWin32Error()}");
                }
            }
        }
    }

    /// <summary>窗口看得见的边界（DWMWA_EXTENDED_FRAME_BOUNDS，不含看不见的拉伸边，同 WindowList）；窗口没了返回 null。</summary>
    private static PixelBounds? WindowBounds(IntPtr window)
        => DwmGetWindowAttribute(window, 9, out RECT frame, sizeof(RECT)) == 0 && frame.right > frame.left
            ? new PixelBounds(frame.left, frame.top, frame.right, frame.bottom)
            : null;

    private static bool EnsureClass()
    {
        if (_registered)
        {
            return true;
        }

        var module = PInvoke.GetModuleHandle(default(PCWSTR));
        _instance = new HINSTANCE(module.Value);
        var color = Theme.Shot.Accent;
        var windowClass = new WNDCLASSEXW
        {
            cbSize = (uint)sizeof(WNDCLASSEXW),
            lpfnWndProc = WndProcPtr,
            hInstance = _instance,
            // 画刷整个进程只建这一个，不释放。
            hbrBackground = new HBRUSH(CreateSolidBrush((uint)(color.R | (color.G << 8) | (color.B << 16)))),
        };
        fixed (char* className = ClassName)
        {
            windowClass.lpszClassName = new PCWSTR(className);
            if (PInvoke.RegisterClassEx(in windowClass) == 0)
            {
                Log.Warn($"record.frame-class-failed {Marshal.GetLastWin32Error()}");
                return false;
            }
        }

        _registered = true;
        return true;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static LRESULT WndProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        if (msg == 0x0014 /* WM_ERASEBKGND */ && OrangeStrips.Contains((nint)hwnd.Value) && GetClientRect((IntPtr)hwnd.Value, out var client))
        {
            if (_orangeBrush == IntPtr.Zero)
            {
                // systemOrange（同面板状态行的橙字）；整个进程只建这一个，不释放
                _orangeBrush = CreateSolidBrush(255 | (159 << 8) | (10 << 16));
            }

            FillRect((IntPtr)(nint)wParam.Value, in client, _orangeBrush);
            return new LRESULT(1);
        }

        if (msg == 0x0014 /* WM_ERASEBKGND */ && GrayStrips.Contains((nint)hwnd.Value) && GetClientRect((IntPtr)hwnd.Value, out var paused))
        {
            if (_grayBrush == IntPtr.Zero)
            {
                // systemGray（深色，142, 142, 147）；同上只建一个
                _grayBrush = CreateSolidBrush(142 | (142 << 8) | (147 << 16));
            }

            FillRect((IntPtr)(nint)wParam.Value, in paused, _grayBrush);
            return new LRESULT(1);
        }

        return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetClientRect(IntPtr hwnd, out RECT rect);

    [LibraryImport("user32.dll")]
    private static partial int FillRect(IntPtr hdc, in RECT rect, IntPtr brush);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool InvalidateRect(IntPtr hwnd, IntPtr rect, [MarshalAs(UnmanagedType.Bool)] bool erase);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateSolidBrush(uint color);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr hwnd, int command);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(IntPtr hwnd);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out RECT value, int size);

    // LibraryImport 的源生成器认不出 CsWin32 生成的 RECT（SYSLIB1051），这里自己声明一个（同 WindowList）。
    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int left;
        public int top;
        public int right;
        public int bottom;
    }
}
