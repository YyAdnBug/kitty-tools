// 快速记一条存好后，一张纸条从面板的正文处飞进屏幕边那叠的药丸（mac 0.11.0 手感 F3，Notes/NoteFly.swift；长相在 mac-whisker/notes.md
// 「快速记一条」）。一路怎么飞在 Core 的 NoteDeckLayout.Flight（x、y 两轴时长不同走出一道弧线，尺寸缩成药丸里一道色条那么大，
// 纸色在 0.4 s 里换成色条色），0.65 s 落进去；落点和落进去的那一下在 NoteDeck.Landing / NoteDeckPillWindow.Arrive。不出声、没有角标。
// Windows 的做法（同 ShotFlash、RecordingFrame）：纸条就是一扇 Win32 分层小窗，点穿、不激活、不进任务栏和 Alt+Tab、圆角交给 DWM
// （缩小到色条那么大时换成小圆角）；每 16 ms 挪一次、改一次大小，底色在 WM_ERASEBKGND 里按这扇窗这一刻的颜色填；落进去就销毁。
// 没用 mac 那块起终点并集大小的透明窗：WinUI 的透明窗在用户机器上是白的、也接鼠标（Notice 的透明舞台要一整套 DWM 设置才透得出去）。
// ponytail: 纸条上不写字、没有阴影（mac 在头 0.2 s 里淡掉的标题、摘要、顶上那道色带和阴影）；要的话在 WM_PAINT 里 DrawText，
// 或者换成 Notice 那种透明舞台。每帧在界面线程上挪一次窗口（只有这 0.65 s，面板刚收起、主线程闲着）。
// 系统关了动画效果、读屏开着时调用方不飞，照旧出提示（NoteCaptureWindow.FlyAway）。
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal static unsafe partial class NoteFly
{
    private const string ClassName = "KittyTools.NoteFly";
    private const uint WsPopup = 0x80000000;
    private const uint WsExFlags = 0x00000008 /* TOPMOST */ | 0x00000080 /* TOOLWINDOW */ |
                                   0x08000000 /* NOACTIVATE */ | 0x00080000 /* LAYERED */ | 0x00000020 /* TRANSPARENT */;

    /// <summary>缩到比这么多 DIP 还窄 / 矮时，DWM 的圆角从大的（8）换成小的（4）：落进去时是一道 6 × 10 的色条。</summary>
    private const double SmallCornerDip = 24;

    private static readonly delegate* unmanaged[Stdcall]<HWND, uint, WPARAM, LPARAM, LRESULT> WndProcPtr = &WndProc;

    /// <summary>每扇纸条这一刻的底色（COLORREF，WM_ERASEBKGND 里查）：同时飞两张（连记两条）时各填各的。</summary>
    private static readonly Dictionary<nint, uint> Fills = new();
    private static HINSTANCE _instance;
    private static bool _registered;

    /// <summary>纸条从 start 飞到 end（物理像素：面板的正文那一块、药丸里那一道），color 是便签的纸色（Note.Color），scale 是那块屏的缩放。
    /// 落进去时调 land；窗口建不成时当场调（那一道照样弹出来）。</summary>
    public static void Fly(int color, RectD start, RectD end, double scale, Action land)
    {
        var hwnd = IntPtr.Zero;
        try
        {
            if (EnsureClass())
            {
                hwnd = (IntPtr)Native.CreateWindowEx(
                    WsExFlags, ClassName, string.Empty, WsPopup,
                    (int)Math.Round(start.X), (int)Math.Round(start.Y), Math.Max((int)Math.Round(start.Width), 1),
                    Math.Max((int)Math.Round(start.Height), 1), default, IntPtr.Zero, _instance, (void*)0).Value;
                if (hwnd == IntPtr.Zero)
                {
                    Log.Warn($"notes.fly-create-failed {Marshal.GetLastWin32Error()}");
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"notes.fly-failed {ex.GetType().Name}");
        }

        if (hwnd == IntPtr.Zero)
        {
            land();
            return;
        }

        var tone = NotePaper.Of(color).Tone(Theme.EffectiveTheme == ElementTheme.Dark);
        // 按 Stopwatch 算走到哪（TickCount64 一格 15.6 ms，一帧一帧会时快时慢）
        var clock = Stopwatch.StartNew();
        var small = false;
        Corner(hwnd, 2 /* DWMWCP_ROUND */);
        SetLayeredWindowAttributes(hwnd, 0, 255, 0x2 /* LWA_ALPHA */);

        void Step()
        {
            var (frame, tint) = NoteDeckLayout.Flight(start, end, clock.Elapsed.TotalSeconds);
            Fills[hwnd] = ColorRef(NotePaper.Mix(tone.Strip, tone.Paper, tint));
            if (!small && Math.Min(frame.Width, frame.Height) < SmallCornerDip * scale)
            {
                small = true;
                Corner(hwnd, 3 /* DWMWCP_ROUNDSMALL */);
            }

            SetWindowPos(
                hwnd, IntPtr.Zero, (int)Math.Round(frame.X), (int)Math.Round(frame.Y), Math.Max((int)Math.Round(frame.Width), 1),
                Math.Max((int)Math.Round(frame.Height), 1), 0x0010 /* SWP_NOACTIVATE */ | 0x0004 /* SWP_NOZORDER */);
            InvalidateRect(hwnd, IntPtr.Zero, true);
            UpdateWindow(hwnd);
        }

        // 收尾只做一次
        var done = false;
        void Finish(DispatcherQueueTimer ticker)
        {
            if (done)
            {
                return;
            }

            done = true;
            ticker.Stop();
            Fills.Remove(hwnd);
            DestroyWindow(hwnd);
            try
            {
                land();
            }
            catch (Exception ex)
            {
                Log.Warn($"notes.fly-land-failed {ex.GetType().Name}");
            }
        }

        var timer = DispatcherQueue.GetForCurrentThread()!.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(16);
        timer.IsRepeating = true;
        timer.Tick += (_, _) =>
        {
            try
            {
                if (clock.Elapsed.TotalSeconds >= NoteDeckLayout.FlightSeconds)
                {
                    Finish(timer);
                    return;
                }

                Step();
            }
            catch (Exception ex)
            {
                Log.Warn($"notes.fly-step-failed {ex.GetType().Name}");
                Finish(timer);
            }
        };
        Step();
        ShowWindow(hwnd, 4 /* SW_SHOWNOACTIVATE */);
        timer.Start();
    }

    /// <summary>0xRRGGBB → GDI 的 COLORREF（0x00BBGGRR）。</summary>
    private static uint ColorRef(int rgb) => (uint)(((rgb & 0xFF) << 16) | (rgb & 0xFF00) | ((rgb >> 16) & 0xFF));

    private static void Corner(IntPtr hwnd, int preference)
        => DwmSetWindowAttribute(hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, &preference, sizeof(int));

    private static bool EnsureClass()
    {
        if (_registered)
        {
            return true;
        }

        var module = PInvoke.GetModuleHandle(default(PCWSTR));
        _instance = new HINSTANCE(module.Value);
        // 不要类的背景画刷：底色每扇窗、每一帧不一样，在 WM_ERASEBKGND 里自己填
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
                Log.Warn($"notes.fly-class-failed {Marshal.GetLastWin32Error()}");
                return false;
            }
        }

        _registered = true;
        return true;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static LRESULT WndProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        if (msg == 0x0014 /* WM_ERASEBKGND */ && Fills.TryGetValue((nint)hwnd.Value, out var fill) && GetClientRect((IntPtr)hwnd.Value, out var client))
        {
            var brush = CreateSolidBrush(fill);
            FillRect((IntPtr)(nint)wParam.Value, in client, brush);
            DeleteObject(brush);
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

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UpdateWindow(IntPtr hwnd);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateSolidBrush(uint color);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr handle);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);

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
    private static partial int DwmSetWindowAttribute(IntPtr hwnd, int attribute, int* value, int size);

    // LibraryImport 的源生成器认不出 CsWin32 生成的 RECT（SYSLIB1051），这里自己声明一个（同 RecordingFrame）。
    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int left;
        public int top;
        public int right;
        public int bottom;
    }
}
