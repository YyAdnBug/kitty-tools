// 面板被用户关掉时淡出（PLAN-v74，照 mac OverlayPanel.fadeOutStandIn）：面板自己当场收走（键盘马上还给原来的程序，内容复位都不等），
// 原地盖一张它这一刻的样子，0.10 s 缓入淡掉。以前写的「退场不淡出：要放弃系统亚克力」指的是淡面板自己；替身是从屏幕上照下来的，
// 亚克力、圆角、阴影、盖在上面的活缩略图都在里面，照的时候四周多带一圈，那一圈和背后一模一样，淡的时候只看得出阴影在退。
// 只给「用户关掉」用（Esc、Ctrl+W、点别处、再按一次快捷键）；粘贴、打开设置、截图这些程序自己收的照旧当场没（mac hide），
// 截图的冻结帧里不会有半透明的残影。系统关了动画效果时也当场没。
// ponytail: 那一圈底下正好在放视频时，淡的 0.1 s 里那一圈是定住的；卡片样式往下沉的那种不带圈，四个角是方的。
using System.Diagnostics;
using KittyTools.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal static class PanelStandIn
{
    /// <summary>四周多照多宽（DIP）：系统画的阴影大约这么宽。</summary>
    private const double Margin = 40;

    /// <summary>正在淡的那一张和它的计时（计时器没人拿着会被回收，淡到一半停住）。</summary>
    private static SwitcherLayer? _layer;
    private static DispatcherQueueTimer? _timer;

    /// <summary>收起一扇面板窗口：fades 时先盖上替身。sinks：同时往下沉（贴着屏幕底边的卡片样式，mac 沉四成高、时长两倍）。</summary>
    public static void Hide(Window window, bool fades, bool sinks = false)
    {
        if (fades)
        {
            Cover(window, sinks);
        }

        // 系统自己收窗口的动画关掉：不然替身底下另有一扇在边缩边淡，程序收的那几种也不是当场没
        WindowReveal.DisableTransitions(window);
        window.AppWindow.Hide();
    }

    /// <summary>在这扇窗口此刻的位置盖一张它的样子、淡掉；调用方接着把窗口收走。减弱动态效果时、照不成时什么都不盖。</summary>
    public static void Cover(Window window, bool sinks = false)
    {
        if (Motion.Reduced || Area(window, sinks) is not { } area)
        {
            return;
        }

        Drop();
        var layer = new SwitcherLayer(IntPtr.Zero);
        if (!layer.CoverScreen(area))
        {
            layer.Dispose();
            return;
        }

        var seconds = MotionCurves.FadeOutSeconds * (sinks ? 2 : 1);
        var started = Stopwatch.GetTimestamp();
        _layer = layer;
        _timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(8);
        _timer.Tick += (_, _) =>
        {
            var share = Stopwatch.GetElapsedTime(started).TotalSeconds / seconds;
            if (share >= 1)
            {
                Drop();
                return;
            }

            // easeIn（贝塞尔 0.42, 0, 1, 1）按幂次算，处处差不到 2%
            var eased = Math.Pow(share, 1.7);
            layer.Fade((byte)Math.Round((1 - eased) * byte.MaxValue), sinks ? (area.X, area.Y + (int)(area.Height * 0.4 * eased)) : null);
        };
        _timer.Start();
    }

    private static void Drop()
    {
        _timer?.Stop();
        _timer = null;
        _layer?.Dispose();
        _layer = null;
    }

    /// <summary>照哪一块：看得见的框加一圈，裁在这块屏里（屏幕外面照出来是黑的）；跨着两块屏的只照框自己。没露着、量不到是 null。</summary>
    private static PixelRect? Area(Window window, bool sinks)
    {
        var hwnd = new HWND(WinRT.Interop.WindowNative.GetWindowHandle(window));
        if (!PInvoke.IsWindowVisible(hwnd) || WindowReveal.FrameOf(hwnd) is not { IsEmpty: false } frame)
        {
            return null;
        }

        var screen = Displays.MonitorBoundsAt(frame.X + (frame.Width / 2), frame.Y + (frame.Height / 2));
        var scale = Displays.AtWindow(hwnd).Scale;
        var margin = MonitorLayout.Pixels(Margin, scale <= 0 ? 1 : scale);
        if (sinks || frame.X < screen.Left || frame.Y < screen.Top || frame.Right > screen.Right || frame.Bottom > screen.Bottom)
        {
            return frame;
        }

        var (left, top) = (Math.Max(frame.X - margin, screen.Left), Math.Max(frame.Y - margin, screen.Top));
        return new PixelRect(
            left, top, Math.Min(frame.Right + margin, screen.Right) - left, Math.Min(frame.Bottom + margin, screen.Bottom) - top);
    }
}
