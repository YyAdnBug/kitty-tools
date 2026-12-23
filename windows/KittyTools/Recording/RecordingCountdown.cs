// 录屏倒数（第四版）：选区确认后按 设置 › 录制「开始前倒数」（0 / 3 / 5 秒，默认 3，PLAN-v9 R2）开始；
// 倒数就在录制条上（R6，同 mac：[3 秒后开始] ｜ [✕ 取消]，点数字马上开始），期间 Esc 也能取消；不倒数时直接开录。
// Esc 是临时挂的（Shell/EscapeKey，只挂这几秒；和延时截图、录音待录条叠成一摞，PLAN-v43 R229），倒数结束 / 取消立刻拿掉。
// 选区边框（RecordingFrame）从倒数开始就出，走蚂蚁线。倒数前先看麦克风、摄像头让不让用，等摄像头开起来（PLAN-v52，RecordCamera.PrepareAsync）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static class RecordingCountdown
{
    private static DispatcherQueueTimer? _timer;
    private static PixelBounds _region;
    private static IntPtr _window;
    private static int _remaining;
    private static int? _escape;

    /// <summary>选区中心那块屏的范围（倒数中变了就取消）。</summary>
    private static WorkArea _screen;

    /// <summary>第几次：等摄像头的时候取消了又重新来过，前一次醒来不接着走。</summary>
    private static int _attempt;

    /// <summary>临时 Esc 挂上了（倒数条的 ✕ 提示写不写「（Esc）」、开始时念不念「按 Esc 取消」，同 mac）。</summary>
    public static bool HoldsEscape => _escape is not null;

    public static bool Active { get; private set; }

    public static async void Start(PixelBounds region, IntPtr window = default)
    {
        if (Active)
        {
            return;
        }

        // 框选的时候更新开始装了（截图里按 R 切过来的也走这里）：不录，框选留下的摄像头小窗跟着收（mac beginRecording）
        if (RecordingHost.RefusesWhileUpdating(T("装好会自动重新打开，之后再录屏")))
        {
            RecordCamera.Close();
            return;
        }

        // 待录着的录音条这时就收（mac 确认选区那一刻）：录整屏时倒数条也在屏幕底部正中，会叠在一起
        if (AudioHost.IsArmed)
        {
            AudioHost.Stop();
        }

        _region = region;
        _window = window;
        _screen = ScreenOf(region);
        _remaining = SettingsService.Current.RecordCountdown is var seconds and (0 or 5) ? seconds : 3;
        var attempt = ++_attempt;
        Active = true;
        _escape = EscapeKey.Push(Cancel);
        // 倒数时就把选区框出来，走着蚂蚁线（同 mac）；录屏开始后接着用这一份，停成实线。
        RecordingFrame.Show(region, window, counting: _remaining > 0);
        try
        {
            await RecordCamera.PrepareAsync(region, window, RecordingAccess.RefusesMicrophone());
        }
        catch (Exception ex)
        {
            // 摄像头这一步出什么错都照样录
            Log.Warn($"record.camera-prepare-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
        }

        if (!Active || attempt != _attempt)
        {
            // 等摄像头的时候取消了
            return;
        }

        if (_remaining == 0)
        {
            Finish();
            Begin();
            return;
        }

        RecordingHud.ShowCountdown(region, _remaining);
        _timer = DispatcherQueue.GetForCurrentThread()!.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.IsRepeating = true;
        _timer.Tick += OnTick;
        _timer.Start();
    }

    private static void OnTick(DispatcherQueueTimer sender, object args)
    {
        _remaining--;
        if (_remaining > 0)
        {
            RecordingHud.Countdown(_remaining);
            return;
        }

        Finish();
        Begin();
    }

    /// <summary>录制条上点倒数的数字：不等了，马上开始。</summary>
    public static void StartNow()
    {
        if (!Active)
        {
            return;
        }

        Finish();
        Begin();
    }

    private static void Begin()
    {
        if (_window != IntPtr.Zero)
        {
            RecordingHost.StartWindow(_window);
        }
        else
        {
            RecordingHost.StartRegion(_region);
        }
    }

    private static WorkArea ScreenOf(PixelBounds region)
        => Displays.MonitorBoundsAt(region.Left + region.Width / 2, region.Top + region.Height / 2);

    /// <summary>倒数中被录的那块屏拔了、改了分辨率：取消，不带着旧的坐标开录（同 mac）；别的屏变了不管。</summary>
    public static void DisplaysChanged()
    {
        if (Active && ScreenOf(_region) != _screen)
        {
            Cancel();
        }
    }

    /// <summary>✕、Esc、再按录屏快捷键，和倒数中锁屏、睡眠（ShellRuntime，不在锁屏界面上开录）。</summary>
    public static void Cancel()
    {
        if (!Active)
        {
            return;
        }

        Finish();
        // 同 mac：取消不出提示，只念一句「已取消」
        RecordingHud.Say(T("已取消"));
        RecordingFrame.Hide();
        RecordingHud.Hide();
        RecordCamera.Close();
        // 开录前发现麦克风、摄像头没授权：没录成也打开设置页（同 mac，别留到下一次录完才跳出来）
        RecordingAccess.OpenPendingPage();
    }

    private static void Finish()
    {
        Active = false;
        _timer?.Stop();
        _timer = null;
        EscapeKey.Pop(_escape);
        _escape = null;
        Log.Info("record.countdown-end");
    }
}
