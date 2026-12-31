// 入场时动窗口本身（PLAN-v74，照 mac OverlayPanel 的 squeezeIn / riseIn）：一根弹簧逐帧把窗口从 from 摆到 End，外框、阴影、亚克力一起走。
// - Squeeze：从窄一成、矮四分之一（顶边不动、左右居中）弹开，冲过头一点再回来（island）。设置 › 通用 › 动效「呼出面板时挤压弹开」。
// - Rise：剪贴板卡片样式从屏幕底边升起（glide），只挪不改大小。升着的时候排在任务栏后面，看着是从任务栏底下出来；停稳了再放回最前。
// 走着的时候内容要改高：改 End（mac setContentHeight 的 running.end），别另起一段。整扇的淡入是 PanelStandIn.FadeIn。
// 系统关了动画效果时两个都不动（mac 同：只淡入）。
// ponytail: 没有照 mac 夹到 60 帧——那是 mac 窗口服务器每帧重分配缓冲贵；这里高刷屏上掉帧再夹。
using System.Runtime.InteropServices;
using KittyTools.Core;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal sealed partial class PanelEntrance
{
    private readonly Window _window;
    private readonly FrameSpring _spring;
    private RectInt32 _from;
    private bool _behindTaskbar;

    public PanelEntrance(Window window)
    {
        _window = window;
        _spring = new FrameSpring(share =>
        {
            // 最后一步：弹簧已经自己停了
            if (!_spring!.IsRunning)
            {
                Stop();
                _window.AppWindow.MoveAndResize(End);
                return;
            }

            _window.AppWindow.MoveAndResize(new RectInt32(
                At(_from.X, End.X, share), At(_from.Y, End.Y, share), At(_from.Width, End.Width, share), At(_from.Height, End.Height, share)));
        });
    }

    public bool IsRunning => _spring.IsRunning;

    /// <summary>要停在哪（窗口的外框，物理像素）。走着的时候可以改。</summary>
    public RectInt32 End { get; set; }

    /// <summary>挤压弹开到此刻的框。</summary>
    public void Squeeze()
    {
        if (!Begin())
        {
            return;
        }

        var (width, height) = (End.Width * 9 / 10, End.Height * 3 / 4);
        _from = new RectInt32(End.X + ((End.Width - width) / 2), End.Y, width, height);
        WindowStage.Hold(_window, End.Width * 1.05, End.Height * 1.05);
        Go(MotionCurve.Island);
    }

    /// <summary>从屏幕底边升到此刻的框。</summary>
    public void Rise()
    {
        if (!Begin())
        {
            return;
        }

        var center = End.X + (End.Width / 2);
        var screen = Displays.MonitorBoundsAt(center, End.Y + (End.Height / 2));
        // 起点是整整往下一个面板高（离屏幕底边的那 8 还露在屏里）；下面另接着一块屏时只退到这块屏的底边，不闯到那块屏上去
        var drop = Displays.IsOnScreen(center, screen.Bottom + 1) ? Math.Max(0, screen.Bottom - End.Y - End.Height) : End.Height;
        _from = End with { Y = End.Y + drop };
        if (TaskbarAt(center, End.Y) is var taskbar && taskbar != IntPtr.Zero)
        {
            _behindTaskbar = true;
            Order((HWND)taskbar);
        }

        Go(MotionCurve.Glide);
    }

    /// <summary>当场摆到终点（开始拖、又呼出一次）；没在走就什么都不做。</summary>
    public void Finish()
    {
        var running = _spring.IsRunning;
        Stop();
        if (running)
        {
            _window.AppWindow.MoveAndResize(End);
        }
    }

    /// <summary>停在眼下（窗口马上要收走）。</summary>
    public void Stop()
    {
        _spring.Stop();
        if (_behindTaskbar)
        {
            _behindTaskbar = false;
            Order((HWND)new IntPtr(-1) /* HWND_TOPMOST */);
        }
    }

    private bool Begin()
    {
        Finish();
        var (position, size) = (_window.AppWindow.Position, _window.AppWindow.Size);
        End = new RectInt32(position.X, position.Y, size.Width, size.Height);
        return !Motion.Reduced;
    }

    private void Go(MotionCurve curve)
    {
        _window.AppWindow.MoveAndResize(_from);
        _spring.Start(0, 1, MotionCurves.Of(curve)!.Value);
    }

    private static int At(int from, int to, double share) => (int)Math.Round(from + ((to - from) * share));

    private void Order(HWND after) => PInvoke.SetWindowPos(
        new HWND(WinRT.Interop.WindowNative.GetWindowHandle(_window)), after, 0, 0, 0, 0,
        SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);

    /// <summary>
    /// 这块屏上的任务栏（主显示器一条，别的屏各一条）；没有（没开「在所有显示器上显示」、换了别的外壳）是 0。有程序全屏时系统把它取消置顶、
    /// 沉到最底下，也当没有：排到它后面的话面板会被全屏的窗口整个挡住。普通窗口压在它上面时一样（真机上碰到的：最大化的 Electron 窗口激活后，
    /// 不置顶、次序却在任务栏前面）：面板跟着排到那扇窗口后面，升起那一段一帧都看不见。
    /// </summary>
    internal static IntPtr TaskbarAt(int x, int y)
    {
        var monitor = PInvoke.MonitorFromPoint(new System.Drawing.Point(x, y), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        foreach (var name in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
        {
            var window = IntPtr.Zero;
            while ((window = FindWindowExW(IntPtr.Zero, window, name, null)) != IntPtr.Zero)
            {
                if (PInvoke.MonitorFromWindow((HWND)window, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST) == monitor)
                {
                    return IsTopmost(window) && !IsCovered(window, x, y) ? window : IntPtr.Zero;
                }
            }
        }

        return IntPtr.Zero;
    }

    /// <summary>这块屏上有没有看得见的普通窗口（不置顶的）排在任务栏前面。只看露在这块屏上的：最大化的窗口四周多出来的那几像素不算。</summary>
    private static bool IsCovered(IntPtr taskbar, int x, int y)
    {
        var screen = Displays.MonitorBoundsAt(x, y);
        var above = GetWindow(taskbar, 3 /* GW_HWNDPREV */);
        // 上限同 PanelStandIn.Below：数的时候别的程序换了先后，GetWindow 可能绕回来
        for (var count = 0; above != IntPtr.Zero && count < 500; count++)
        {
            if (!IsTopmost(above) && PInvoke.IsWindowVisible((HWND)above) && !OpenWindows.IsCloaked(above)
                && WindowReveal.FrameOf((HWND)above) is { IsEmpty: false } frame
                && frame.X < screen.Right && frame.Right > screen.Left && frame.Y < screen.Bottom && frame.Bottom > screen.Top)
            {
                return true;
            }

            above = GetWindow(above, 3 /* GW_HWNDPREV */);
        }

        return false;
    }

    internal static bool IsTopmost(IntPtr window) => (GetWindowLongPtr(window, -20 /* GWL_EXSTYLE */) & 0x8 /* WS_EX_TOPMOST */) != 0;

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static partial nint GetWindowLongPtr(IntPtr window, int index);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetWindow(IntPtr window, uint command);

    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindowExW(IntPtr parent, IntPtr after, string? className, string? title);
}
