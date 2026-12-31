// 面板整扇淡入、淡出（PLAN-v74，照 mac OverlayPanel 的 alphaValue 和 fadeOutStandIn）。窗口自己淡不了：带系统亚克力的窗口不能改整扇的
// 透明度（一改材质就没了），以前只有里面的内容淡、底板一下子出来一下子没。这里换个办法：从屏幕上照一张下来盖上，淡的是盖上去的那张。
// - 露面（FadeIn）：露面前照下面板背后的样子盖在最上面，面板在底下显形，盖着的那张 0.12 s 缓出淡掉——看着就是整扇面板（亚克力、圆角、阴影、
//   内容）一起淡进来。WindowReveal.WhenDrawn(fades: true) 调它。
// - 关掉（Hide、Cover）：面板自己当场收走（键盘马上还给原来的程序，内容复位都不等），原地盖一张它这一刻的样子，0.10 s 缓入淡掉；
//   盖在面板上面的活缩略图也在照片里。只给「用户关掉」用（Esc、Ctrl+W、点别处、再按一次快捷键）；粘贴、打开设置、截图这些程序自己收的
//   当场没（mac hide），截图的冻结帧里不会有半透明的残影。系统关了动画效果时也当场没；露面照旧淡（mac 同）。
// 照的时候四周多带一圈放得下系统阴影，那一圈和背后一模一样，淡的时候只看得出阴影在变。
// 盖着的那张点穿，一帧一步在后台线程上淡（跟着合成器的节拍，面板刚打开界面线程正忙时也不卡）。
// ponytail: 淡的那 0.1 s 里盖着的地方是定住的（底下正好在放视频时）；受版权保护的画面照出来是黑的，开在它上面会暗一下。
//           卡片样式往下沉的那种不带圈，四个角是方的。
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

    /// <summary>
    /// 收起一扇面板窗口：fades 时先盖上替身。sinks：同时往下沉（贴着屏幕底边的卡片样式，mac 沉四成高、时长两倍）。
    /// </summary>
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
        if (Motion.Reduced || Area(window, ring: !sinks) is not { } area)
        {
            return;
        }

        Run(area, MotionCurves.FadeOutSeconds * (sinks ? 2 : 1), (layer, share) =>
        {
            // easeIn（贝塞尔 0.42, 0, 1, 1）按幂次算，处处差不到 2%
            var eased = Math.Pow(share, 1.7);
            layer.Fade((byte)Math.Round((1 - eased) * byte.MaxValue), sinks ? (area.X, area.Y + (int)(area.Height * 0.4 * eased)) : null);
        });
    }

    /// <summary>
    /// 这扇窗口正隐身着、马上要显形：先盖上它背后的样子，显形以后淡掉。rises：它从屏幕底边升上来，框以下到屏幕底边一起盖。
    /// 照不成就不盖，面板一下子出来。
    /// </summary>
    public static void FadeIn(Window window, bool rises = false)
    {
        if (Area(window, ring: true, toBottom: rises) is { } area)
        {
            Run(area, MotionCurves.FadeInSeconds, static (layer, share) => layer.Fade((byte)Math.Round(Math.Pow(1 - share, 1.7) * byte.MaxValue)));
        }
    }

    /// <summary>把屏幕上这一块照下来盖上，seconds 秒里一帧一帧地走 step（share 0 → 1），走完拿掉。</summary>
    private static void Run(PixelRect area, double seconds, Action<SwitcherLayer, double> step)
    {
        var layer = new SwitcherLayer(IntPtr.Zero);
        if (!layer.CoverScreen(area))
        {
            layer.Dispose();
            return;
        }

        var queue = DispatcherQueue.GetForCurrentThread();
        var started = Stopwatch.GetTimestamp();
        _ = Task.Run(() =>
        {
            while (Stopwatch.GetElapsedTime(started).TotalSeconds / seconds is var share && share < 1)
            {
                step(layer, share);
                if (PInvoke.DwmFlush().Failed)
                {
                    Thread.Sleep(8);
                }
            }

            // 窗口只能在建它的线程上拆
            queue.TryEnqueue(layer.Dispose);
        });
    }

    /// <summary>照哪一块：看得见的框，ring 时加一圈，裁在这块屏里（屏幕外面照出来是黑的）；跨着两块屏的只照框自己。没露着、量不到是 null。</summary>
    private static PixelRect? Area(Window window, bool ring, bool toBottom = false)
    {
        var hwnd = new HWND(WinRT.Interop.WindowNative.GetWindowHandle(window));
        if (!PInvoke.IsWindowVisible(hwnd) || WindowReveal.FrameOf(hwnd) is not { IsEmpty: false } frame)
        {
            return null;
        }

        var screen = Displays.MonitorBoundsAt(frame.X + (frame.Width / 2), frame.Y + (frame.Height / 2));
        if (!ring || frame.X < screen.Left || frame.Y < screen.Top || frame.Right > screen.Right || frame.Bottom > screen.Bottom)
        {
            return frame;
        }

        var scale = Displays.AtWindow(hwnd).Scale;
        var margin = MonitorLayout.Pixels(Margin, scale <= 0 ? 1 : scale);
        var (left, top) = (Math.Max(frame.X - margin, screen.Left), Math.Max(frame.Y - margin, screen.Top));
        var bottom = toBottom ? screen.Bottom : Math.Min(frame.Bottom + margin, screen.Bottom);
        return new PixelRect(left, top, Math.Min(frame.Right + margin, screen.Right) - left, bottom - top);
    }
}
