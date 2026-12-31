// 浮层窗口露面、消失的那一下屏幕上不闪（2026-12-12，0.6.0 屏上逐帧核验 --overlay-screen-test 查出来的两类）：
// - WhenDrawn：先隐身（DWM cloak）再显示，等 XAML 画上第一帧、再过几次合成才显形，入场动画在显形之后才开始。直接显示时第一帧还没画上，
//   DWM 拿到的是窗口的底色——浅色一块白、深色一块黑：主界面每次打开都有一帧，便签那叠打开的便签连着几帧空白，录音条第一次打开
//   （Debug）黑了 0.7 秒才出按钮、上升动画的计时被头一次排版卡住、之后一跳。同 Notice.Reveal、NoteFly、截图遮罩的 SetCloaked，抽成一处。
// - HideNow：关窗口之前先关掉这扇窗口的 DWM 过渡、当场藏起来，再 Close。直接 Close 时内容先拆掉，系统收窗口的动画（约 130 ms 边缩边淡）
//   拿到的是空窗口：钉图、浮动便签关掉时一块白（深色先黑一帧再灰）缩下去；只关过渡不先藏（原来的 HudFrame.Close），控制条关掉偶尔还白一帧。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal static class WindowReveal
{
    /// <summary>显形前至少等几次合成（第一帧之后），且离第一帧至少多久（ms）；一直不来帧时最多藏多久（ms）。</summary>
    private const int FramesAfterFirst = 3;

    private const int MinimumMs = 40;

    private const int FallbackMs = 300;

    /// <summary>
    /// 隐身着调 <paramref name="show"/>（显示、拿前台都在这里做，隐身的窗口照样能拿前台），XAML 画上之后显形、再调 <paramref name="shown"/>（入场动画放这里）。
    /// 只淡内容的，先在 show 里把合成层的透明度设成 0：显形那一刻的画面还是隐身时画的，不然先满着闪一帧再从 0 淡入。
    /// fades：整扇（连同亚克力和阴影）淡入 0.12 s（PanelStandIn.FadeIn），内容就不用自己淡、也别先压成透明；rises：这扇从屏幕底边升上来。
    /// </summary>
    public static void WhenDrawn(Window window, Action show, Action? shown = null, bool fades = false, bool rises = false)
    {
        var hwnd = new HWND(WinRT.Interop.WindowNative.GetWindowHandle(window));
        long first = 0;
        var frames = 0;
        var revealed = false;
        DispatcherQueueTimer? fallback = null;

        void Reveal()
        {
            if (revealed)
            {
                return;
            }

            revealed = true;
            CompositionTarget.Rendering -= OnRendering;
            // 停了还要放手：计时器的 Tick 抓着这里的变量，变量又拿着计时器，窗口（连同 shown 里的东西）就再也回收不了
            fallback?.Stop();
            fallback = null;
            if (fades)
            {
                PanelStandIn.FadeIn(window, rises);
            }

            SetCloaked(hwnd, false);
            try
            {
                shown?.Invoke();
            }
            catch (Exception ex)
            {
                // 显形前窗口已经关了（控制条刚出来就停了）
                Log.Warn($"window.reveal-shown-failed {ex.GetType().Name}");
            }
        }

        void OnRendering(object? sender, object args)
        {
            if (first == 0)
            {
                first = Environment.TickCount64;
                return;
            }

            if (++frames >= FramesAfterFirst && Environment.TickCount64 - first >= MinimumMs)
            {
                Reveal();
            }
        }

        SetCloaked(hwnd, true);
        CompositionTarget.Rendering += OnRendering;
        try
        {
            show();
        }
        catch
        {
            CompositionTarget.Rendering -= OnRendering;
            SetCloaked(hwnd, false);
            throw;
        }

        fallback = window.DispatcherQueue.CreateTimer();
        fallback.Interval = TimeSpan.FromMilliseconds(FallbackMs);
        fallback.IsRepeating = false;
        fallback.Tick += (_, _) => Reveal();
        fallback.Start();
    }

    /// <summary>关掉这扇窗口的 DWM 过渡、当场藏起来（内容还在的时候）；接着就可以 Close。已经关了的窗口什么都不做。</summary>
    public static void HideNow(Window window)
    {
        try
        {
            DisableTransitions(window);
            PInvoke.ShowWindow(new HWND(WinRT.Interop.WindowNative.GetWindowHandle(window)), SHOW_WINDOW_CMD.SW_HIDE);
        }
        catch (Exception ex)
        {
            Log.Warn($"window.hide-now-failed {ex.GetType().Name}");
        }
    }

    /// <summary>关掉这扇窗口的 DWM 过渡（系统自己的「边缩边淡」）：收起、露面都是当场的，要淡我们自己淡。</summary>
    public static unsafe void DisableTransitions(Window window)
    {
        var disabled = 1;
        PInvoke.DwmSetWindowAttribute(
            new HWND(WinRT.Interop.WindowNative.GetWindowHandle(window)), DWMWINDOWATTRIBUTE.DWMWA_TRANSITIONS_FORCEDISABLED, &disabled, sizeof(int));
    }

    /// <summary>窗口看得见的框（物理像素，不含四周拉大小用的透明边）；量不到是 null。</summary>
    public static unsafe PixelRect? FrameOf(HWND hwnd)
    {
        RECT frame;
        return PInvoke.DwmGetWindowAttribute(hwnd, DWMWINDOWATTRIBUTE.DWMWA_EXTENDED_FRAME_BOUNDS, &frame, (uint)sizeof(RECT)).Succeeded
            ? new PixelRect(frame.left, frame.top, frame.right - frame.left, frame.bottom - frame.top)
            : null;
    }

    /// <summary>藏起来 / 露出来，不动它的前台和大小（窗口切换器收起时先藏、把前台交出去再隐藏）。</summary>
    /// <summary>隐身着（WhenDrawn 还没显形、别的虚拟桌面上的）。</summary>
    internal static unsafe bool IsCloaked(IntPtr hwnd)
    {
        uint cloaked = 0;
        return PInvoke.DwmGetWindowAttribute(new HWND(hwnd), DWMWINDOWATTRIBUTE.DWMWA_CLOAKED, &cloaked, sizeof(uint)).Succeeded && cloaked != 0;
    }

    internal static unsafe void SetCloaked(HWND hwnd, bool cloaked)
    {
        var value = cloaked ? 1 : 0;
        PInvoke.DwmSetWindowAttribute(hwnd, DWMWINDOWATTRIBUTE.DWMWA_CLOAK, &value, sizeof(int));
    }
}
