// 小浮条（录音控制条、录屏控制条）的窗口外壳（0.1.0）：窗口就是浮条那么大，内容铺满；留着系统的细边框，
// 圆角、阴影、发丝线都由 DWM 画（同轻提示、截图卡片）。以前是「透明窗口里画一块圆角深色条」，
// 透明那层在用户机器上是白的，浮条外面多一圈白色容器（0.1.0 用户反馈）。
// 宽度跟着内容走（FitWidth，同 mac RecordingHUD）：以前录音条定死 400、录屏条 350，右边 / 两边空一大块（2026-12-08 用户反馈）。
// 按钮以外的地方按住能拖（EnableDrag，录屏条原来就能拖，录音条以前拖不动）。
using System.Runtime.InteropServices;
using KittyTools.Core;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal static partial class HudFrame
{
    /// <summary>置顶、不能改大小、不进 Alt+Tab、不抢焦点，8 圆角。在 Show 之前调。</summary>
    public static void Apply(Window window)
    {
        window.AppWindow.IsShownInSwitchers = false;
        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(true, false);
        window.AppWindow.SetPresenter(presenter);
        window.ExtendsContentIntoTitleBar = true;

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        // R22：显示但不抢焦点（用户接着打的字还在原来的程序里）。
        SetWindowLong(hwnd, -20, GetWindowLong(hwnd, -20) | 0x08000000 /* WS_EX_NOACTIVATE */);
        var round = 2; // DWMWCP_ROUND
        DwmSetWindowAttribute(hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, sizeof(int));
    }

    /// <summary>
    /// 关掉：先关掉这扇窗口的 DWM 过渡动画再 Close，当场消失（退场本来就不淡出，PLAN-v7 §1）。直接 Close 时 XAML 内容先拆掉，
    /// 系统收窗口的动画（约 80 ms、边缩边淡）拿到的是底下的白底——录音条、录屏条都是，--hud-close-test 量到控制条那块 77% 变白
    /// （2026-12-08 用户「先变白再消失」）。先隐身（DWM cloak）挡不住这段动画，量过。
    /// </summary>
    public static void Close(Window window)
    {
        if (Resizing.TryGetValue(window, out var running))
        {
            running.Timer.Stop();
            Resizing.Remove(window);
        }

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        var disabled = 1;
        DwmSetWindowAttribute(hwnd, 3 /* DWMWA_TRANSITIONS_FORCEDISABLED */, ref disabled, sizeof(int));
        window.Close();
    }

    /// <summary>去掉 Apply 加的 WS_EX_NOACTIVATE：这扇窗要拿前台（R74：状态屏「请勿触碰」鼠标那块屏的底板，不然前台的管理员程序照收键盘）。</summary>
    public static void AllowActivate(Window window)
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        SetWindowLong(hwnd, -20, GetWindowLong(hwnd, -20) & ~0x08000000);
    }

    /// <summary>客户区要摆成 <paramref name="client"/>（物理像素）时窗口该多大：把系统边框加回去，客户区位置不动。</summary>
    public static RectInt32 WithFrame(Window window, RectInt32 client)
    {
        var frameX = Math.Max(0, window.AppWindow.Size.Width - window.AppWindow.ClientSize.Width);
        var frameY = Math.Max(0, window.AppWindow.Size.Height - window.AppWindow.ClientSize.Height);
        return new RectInt32(
            client.X - frameX / 2, client.Y - frameY / 2, client.Width + frameX, client.Height + frameY);
    }

    /// <summary>
    /// 内容自己要多宽（DIP）：先排一遍版，再不给宽度限制量一遍（文字、按钮换了之后马上量得到）。
    /// 先排版是因为窗口露面前一次都没排过时，按钮的模板还没套上，量出来偏窄（录屏条倒数那一态实测 108，排过版是 178，字被裁掉两头）。
    /// </summary>
    public static double ContentWidth(FrameworkElement content)
    {
        content.UpdateLayout();
        content.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        return content.DesiredSize.Width;
    }

    /// <summary>
    /// 客户区的宽改成内容要的宽：右边线不动、左边伸缩，夹进所在屏的工作区（HudPlacement.RightAnchoredX）；宽度没变不动窗口。
    /// 高、上下位置不动。拖过之后照样按拖到的地方算。
    /// </summary>
    /// <param name="growRightDip">右边线这一次往右挪多少（DIP）：录屏倒数 → 录制时往右长出 ■（PLAN-v43，mac 00d6e777）。</param>
    public static void FitWidth(Window window, FrameworkElement content, double growRightDip = 0)
    {
        var appWindow = window.AppWindow;
        var display = Displays.AtWindow((HWND)WinRT.Interop.WindowNative.GetWindowHandle(window));
        var width = (int)Math.Ceiling(ContentWidth(content) * display.Scale);
        var client = appWindow.ClientSize;
        var shift = (int)Math.Round(growRightDip * display.Scale);
        if (width <= 0 || (width == client.Width && shift == 0))
        {
            return;
        }

        var frameX = Math.Max(0, appWindow.Size.Width - client.Width);
        var frameY = Math.Max(0, appWindow.Size.Height - client.Height);
        var left = appWindow.Position.X + frameX / 2;
        var top = appWindow.Position.Y + frameY / 2;
        var x = HudPlacement.RightAnchoredX(left + client.Width + shift, width, display.Work.Left, display.Work.Right);
        var target = WithFrame(window, new RectInt32(x, top, width, client.Height));
        if (Resizing.TryGetValue(window, out var running))
        {
            if (running.Target.Equals(target))
            {
                return;
            }

            running.Timer.Stop();
            Resizing.Remove(window);
        }

        // 宽度变了走 settle（mac：窗口帧走弹簧、右边线不动；这里 0.25 s 缓出）；减弱动态效果时当场换
        if (Motion.Reduced)
        {
            appWindow.MoveAndResize(target);
            return;
        }

        var from = new RectInt32(appWindow.Position.X, appWindow.Position.Y, appWindow.Size.Width, appWindow.Size.Height);
        var started = Environment.TickCount64;
        var timer = window.DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(15);
        timer.IsRepeating = true;
        Resizing.AddOrUpdate(window, new Resize(timer, target));
        timer.Tick += (_, _) =>
        {
            var t = Math.Min(1, (Environment.TickCount64 - started) / 250.0);
            var eased = 1 - Math.Pow(1 - t, 3);
            int Lerp(int a, int b) => a + (int)Math.Round((b - a) * eased);
            try
            {
                appWindow.MoveAndResize(new RectInt32(Lerp(from.X, target.X), target.Y, Lerp(from.Width, target.Width), target.Height));
            }
            catch
            {
                t = 1;
            }

            if (t >= 1)
            {
                timer.Stop();
                Resizing.Remove(window);
            }
        };
        timer.Start();
    }

    /// <summary>正在缓动的宽度（同一个目标不重开）。</summary>
    private sealed record Resize(Microsoft.UI.Dispatching.DispatcherQueueTimer Timer, RectInt32 Target);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Window, Resize> Resizing = new();

    /// <summary>
    /// 按住 <paramref name="surface"/> 上按钮以外的地方拖着窗口走（按钮自己吃掉按下，点按钮不会拖）。
    /// <paramref name="dropped"/>：真拖动过、松手时交回客户区的右边线和底边（物理像素），录制条、录音条按屏记下来（PLAN-v43，mac 拖过的位置这次运行有效）。
    /// </summary>
    public static void EnableDrag(Window window, UIElement surface, Action<PointInt32>? dropped = null)
    {
        var dragging = false;
        var moved = false;
        var offset = default(PointInt32);
        surface.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(null).Properties.IsLeftButtonPressed)
            {
                return;
            }

            dragging = true;
            moved = false;
            PInvoke.GetCursorPos(out var cursor);
            offset = new PointInt32(cursor.X - window.AppWindow.Position.X, cursor.Y - window.AppWindow.Position.Y);
            surface.CapturePointer(e.Pointer);
        };
        surface.PointerMoved += (_, _) =>
        {
            if (!dragging)
            {
                return;
            }

            PInvoke.GetCursorPos(out var cursor);
            window.AppWindow.Move(new PointInt32(cursor.X - offset.X, cursor.Y - offset.Y));
            moved = true;
        };
        surface.PointerReleased += (_, _) =>
        {
            if (dragging && moved && dropped is not null)
            {
                var appWindow = window.AppWindow;
                var client = appWindow.ClientSize;
                var left = appWindow.Position.X + Math.Max(0, appWindow.Size.Width - client.Width) / 2;
                var top = appWindow.Position.Y + Math.Max(0, appWindow.Size.Height - client.Height) / 2;
                dropped(new PointInt32(left + client.Width, top + client.Height));
            }

            dragging = false;
        };
        surface.PointerCaptureLost += (_, _) => dragging = false;
    }

    /// <summary>这扇窗口在哪块屏上。</summary>
    public static Displays.Display DisplayOf(Window window)
        => Displays.AtWindow((HWND)WinRT.Interop.WindowNative.GetWindowHandle(window));

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(IntPtr hwnd, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static partial int SetWindowLong(IntPtr hwnd, int index, int value);

    [LibraryImport("dwmapi.dll", EntryPoint = "DwmSetWindowAttribute")]
    private static partial int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
