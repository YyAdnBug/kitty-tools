// 面板整扇淡入、淡出（PLAN-v74，照 mac OverlayPanel 的 alphaValue 和 fadeOutStandIn）。窗口自己淡不了：带系统亚克力的窗口不能改整扇的
// 透明度（一改材质就没了），以前只有里面的内容淡、底板一下子出来一下子没。这里换个办法：从屏幕上照一张下来盖上，淡的是盖上去的那张。
// - 露面（FadeIn）：露面前照下面板背后的样子盖在最上面，面板在底下显形，盖着的那张 0.12 s 缓出淡掉——看着就是整扇面板（亚克力、圆角、阴影、
//   内容）一起淡进来。WindowReveal.WhenDrawn(fades: true) 调它。
// - 关掉（Hide、Cover）：面板自己当场收走（键盘马上还给原来的程序，内容复位都不等），原地盖一张它这一刻的样子，0.10 s 缓入淡掉；
//   盖在面板上面的活缩略图也在照片里。只给「用户关掉」用（Esc、Ctrl+W、点别处、再按一次快捷键）；粘贴、打开设置、截图这些程序自己收的
//   当场没（mac hide），截图的冻结帧里不会有半透明的残影。系统关了动画效果时也当场没；露面照旧淡（mac 同）。
// 照的时候四周多带一圈放得下系统阴影，那一圈和背后一模一样，淡的时候只看得出阴影在变。
// 照片只压在面板上面一层（mac standIn.order(.above, relativeTo:)）：本来就比面板高的窗口（提示、录制控制条）照样露着、照样在动。
// 「不进截图」的窗口（截图卡片、录制控制条、别的程序自己设了的）照不出来，盖上去它会整块没了、淡完再出来：露在那一圈里的，这次不带圈；
// 正要出来的面板底下压着这样一扇时不盖，面板当场出来（Core StandInRules）。
// 往下沉的排在任务栏后面、只露到这块屏的底边（下面接着另一块屏时不滑过去），和升起时一样（PanelEntrance.Rise）。
// 盖着的那张点穿，一帧一步在后台线程上淡（跟着合成器的节拍，面板刚打开界面线程正忙时也不卡）。
// ponytail: 淡的那 0.1 s 里盖着的地方是定住的（底下正好在放视频时）；受版权保护的画面照出来是黑的，开在它上面会暗一下。
//           卡片样式往下沉的那种不带圈，四个角是方的。
using System.Diagnostics;
using System.Runtime.InteropServices;
using KittyTools.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal static partial class PanelStandIn
{
    /// <summary>四周多照多宽（DIP）：系统画的阴影大约这么宽。</summary>
    private const double Margin = 40;

    /// <summary>最近一次淡出着收起的是哪扇窗口、什么时候。</summary>
    private static (IntPtr Window, long At) _dismissed;

    /// <summary>
    /// 这扇刚淡出着收起、替身还在：又呼出时直接盖住它，不再淡入、不再挤压 / 升起（mac OverlayPanel.present 的 fades；不然连按两下快捷键，
    /// 旧的在淡出、新的又从透明淡进来，中间暗一下）。在 WindowReveal.WhenDrawn 之前问：等到显形就过了 150 毫秒了。
    /// </summary>
    public static bool JustDismissed(Window window)
        => _dismissed.Window == WinRT.Interop.WindowNative.GetWindowHandle(window) && Environment.TickCount64 - _dismissed.At <= 150;

    /// <summary>
    /// 收起一扇面板窗口：fades 时先盖上替身。sinks：同时往下沉（贴着屏幕底边的卡片样式，mac 沉四成高、时长两倍）。
    /// </summary>
    public static void Hide(Window window, bool fades, bool sinks = false)
    {
        if (fades)
        {
            _dismissed = (WinRT.Interop.WindowNative.GetWindowHandle(window), Environment.TickCount64);
            Cover(window, sinks);
        }

        // 系统自己收窗口的动画关掉：不然替身底下另有一扇在边缩边淡，程序收的那几种也不是当场没
        WindowReveal.DisableTransitions(window);
        window.AppWindow.Hide();
    }

    /// <summary>
    /// 收起之前盖一张它此刻的样子，定住不淡，调返回的动作才拿掉：接手的那扇窗口（快速记飞走的纸条）要画上几帧才露得出来，
    /// 不留着的话中间空好几帧。减弱动态效果时、照不成时什么都不盖。
    /// </summary>
    public static Action Hold(Window window)
    {
        if (Motion.Reduced || Area(window, entering: false, ring: true) is not { } area)
        {
            return static () => { };
        }

        var layer = new SwitcherLayer(IntPtr.Zero);
        if (!layer.CoverScreen(area, Above(window)))
        {
            layer.Dispose();
            return static () => { };
        }

        var held = true;
        return () =>
        {
            if (held)
            {
                held = false;
                layer.Dispose();
            }
        };
    }

    /// <summary>在这扇窗口此刻的位置盖一张它的样子、淡掉；调用方接着把窗口收走。减弱动态效果时、照不成时什么都不盖。</summary>
    public static void Cover(Window window, bool sinks = false)
    {
        if (Motion.Reduced || Area(window, entering: false, ring: !sinks) is not { } area)
        {
            return;
        }

        var center = (X: area.X + (area.Width / 2), Y: area.Y + (area.Height / 2));
        var bottom = sinks ? Displays.MonitorBoundsAt(center.X, center.Y).Bottom : 0;
        var taskbar = sinks ? PanelEntrance.TaskbarAt(center.X, center.Y) : IntPtr.Zero;
        Run(area, MotionCurves.FadeOutSeconds * (sinks ? 2 : 1), taskbar != IntPtr.Zero ? taskbar : Above(window), (layer, share) =>
        {
            // easeIn（贝塞尔 0.42, 0, 1, 1）按幂次算，处处差不到 2%
            var eased = Math.Pow(share, 1.7);
            var alpha = (byte)Math.Round((1 - eased) * byte.MaxValue);
            if (sinks)
            {
                var y = area.Y + (int)(area.Height * 0.4 * eased);
                layer.Fade(alpha, (area.X, y), bottom - y);
            }
            else
            {
                layer.Fade(alpha);
            }
        });
    }

    /// <summary>
    /// 这扇窗口正隐身着、马上要显形：先盖上它背后的样子，显形以后淡掉。rises：它从屏幕底边升上来，框以下到屏幕底边一起盖。
    /// 照不成就不盖，面板一下子出来。
    /// </summary>
    public static void FadeIn(Window window, bool rises = false)
    {
        if (Area(window, entering: true, ring: true, toBottom: rises) is { } area)
        {
            Run(area, MotionCurves.FadeInSeconds, Above(window), static (layer, share) => layer.Fade((byte)Math.Round(Math.Pow(1 - share, 1.7) * byte.MaxValue)));
        }
    }

    /// <summary>把屏幕上这一块照下来盖上（排在 behind 后面，0 = 最上面），seconds 秒里一帧一帧地走 step（share 0 → 1），走完拿掉。</summary>
    private static void Run(PixelRect area, double seconds, IntPtr behind, Action<SwitcherLayer, double> step)
    {
        var layer = new SwitcherLayer(IntPtr.Zero);
        if (!layer.CoverScreen(area, behind))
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

            // 走到头（全透明）再去排队拆：窗口只能在建它的线程上拆，那条线程这会儿正忙着复位、排第一屏，差最后一步的话会剩一层残影等它
            step(layer, 1);
            queue.TryEnqueue(layer.Dispose);
        });
    }

    /// <summary>
    /// 照哪一块：看得见的框，ring 时加一圈，裁在这块屏里（屏幕外面照出来是黑的）；跨着两块屏的、圈里有照不出来的窗口的只照框自己。
    /// 没露着、量不到、正要出来而底下压着照不出来的窗口（entering）是 null。
    /// </summary>
    private static PixelRect? Area(Window window, bool entering, bool ring, bool toBottom = false)
    {
        var hwnd = new HWND(WinRT.Interop.WindowNative.GetWindowHandle(window));
        if (!PInvoke.IsWindowVisible(hwnd) || WindowReveal.FrameOf(hwnd) is not { IsEmpty: false } frame)
        {
            return null;
        }

        var around = frame;
        var screen = Displays.MonitorBoundsAt(frame.X + (frame.Width / 2), frame.Y + (frame.Height / 2));
        if (ring && frame.X >= screen.Left && frame.Y >= screen.Top && frame.Right <= screen.Right && frame.Bottom <= screen.Bottom)
        {
            var scale = Displays.AtWindow(hwnd).Scale;
            var margin = MonitorLayout.Pixels(Margin, scale <= 0 ? 1 : scale);
            var (left, top) = (Math.Max(frame.X - margin, screen.Left), Math.Max(frame.Y - margin, screen.Top));
            var bottom = toBottom ? screen.Bottom : Math.Min(frame.Bottom + margin, screen.Bottom);
            around = new PixelRect(left, top, Math.Min(frame.Right + margin, screen.Right) - left, bottom - top);
        }

        return StandInRules.Reach(Below(hwnd), frame, around, entering) switch
        {
            StandInReach.Ring => around,
            StandInReach.Frame => frame,
            _ => null,
        };
    }

    /// <summary>面板上面紧挨着的那扇窗口：照片排在它后面，正好压在面板上面一层。面板不置顶、上面没有别的窗口时是 0（放到最上面）。</summary>
    private static IntPtr Above(Window window)
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        return PanelEntrance.IsTopmost(hwnd) ? GetWindow(hwnd, 3 /* GW_HWNDPREV */) : IntPtr.Zero;
    }

    /// <summary>面板下面看得见的窗口，从上到下。只问系统记着的，不碰别的程序。</summary>
    private static IEnumerable<StandInWindow> Below(IntPtr panel)
    {
        // 上限同 NoticeFullScreen：数的时候别的程序换了先后，GetWindow 可能绕回来
        var hwnd = GetWindow(panel, 2 /* GW_HWNDNEXT */);
        for (var count = 0; hwnd != IntPtr.Zero && count < 500; count++)
        {
            if (PInvoke.IsWindowVisible(new HWND(hwnd)) && !OpenWindows.IsCloaked(hwnd) && WindowReveal.FrameOf(new HWND(hwnd)) is { IsEmpty: false } frame)
            {
                var unseen = GetWindowDisplayAffinity(hwnd, out var affinity) != 0 && affinity != 0;
                yield return new StandInWindow(unseen ? Shape(hwnd, frame) : frame, unseen, !WindowList.MayBeClear(hwnd));
            }

            hwnd = GetWindow(hwnd, 2 /* GW_HWNDNEXT */);
        }
    }

    /// <summary>设了窗口区域的只算区域那一块：顶部提示的窗口比露着的胶囊大得多。</summary>
    private static unsafe PixelRect Shape(IntPtr hwnd, PixelRect frame)
    {
        // RECT：左、上、右、下，相对窗口左上角
        var box = stackalloc int[4];
        return GetWindowRgnBox(hwnd, box) != 0 && PInvoke.GetWindowRect(new HWND(hwnd), out var window)
            ? new PixelRect(window.left + box[0], window.top + box[1], box[2] - box[0], box[3] - box[1])
            : frame;
    }

    [LibraryImport("user32.dll")]
    private static unsafe partial int GetWindowRgnBox(IntPtr hwnd, int* box);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetWindow(IntPtr hwnd, uint command);

    [LibraryImport("user32.dll")]
    private static partial int GetWindowDisplayAffinity(IntPtr hwnd, out uint affinity);
}
