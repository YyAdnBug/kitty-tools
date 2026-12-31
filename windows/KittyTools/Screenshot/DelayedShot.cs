// 延时截图（PLAN-v26 S2，照 mac 0.10.1 10875af2）：全局动作「延时截图」（delayedScreenshot，不设默认键；托盘、主界面、启动器里都有）。
// 按下后倒数 设置 › 截图「延时截图倒数」（5 / 10，默认 5，mac screenshotDelay）再冻结屏幕、进框选——用来截只在悬停时出现的提示、展开的菜单。
// 倒数用录屏那一套（mac ShotCountdown）：鼠标所在屏底部正中一条 [5 秒后开始] ｜ [✕]（RecordingHud 的倒数态，另开一条），数字每秒弹一下，
// 点数字马上截；✕ / Esc / 再按一次快捷键取消，取消不出提示。倒数中开始了别的框选，这一次就不要了（ScreenshotSession.Freeze）。
// Esc 是临时挂的（Shell/EscapeKey，同录屏倒数；和录音待录条叠成一摞，PLAN-v43 R229），只挂倒数那几秒。
// 到点先收掉那一条再冻结；它本来也「不进截图」。这几秒里别的提示照常弹（要截的可能就是它）。
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static class DelayedShot
{
    private static DispatcherQueueTimer? _timer;
    private static int _remaining;
    private static int? _escape;

    public static bool Active { get; private set; }

    /// <summary>临时 Esc 挂上了（倒数条的 ✕ 提示写不写「（Esc）」、开始时念不念「按 Esc 取消」，同 mac）。</summary>
    public static bool HoldsEscape => _escape is not null;

    /// <summary>快捷键 / 托盘 / 主界面 / 启动器：没在倒数就开始，在倒数就取消（再按一次取消，同 mac）。</summary>
    public static void Toggle()
    {
        if (Active)
        {
            Cancel();
            return;
        }

        // 正在框选、长截图：响一声不开始（mac isCapturing）
        if (ScreenshotSession.IsActive || ScrollingCapture.Active)
        {
            Log.Info("screenshot.delayed-refused capturing");
            SystemSound.Beep();
            return;
        }

        _remaining = SettingsService.Current.ScreenshotDelay is 10 ? 10 : 5;
        Active = true;
        _escape = EscapeKey.Push(Cancel);
        Log.Info($"screenshot.delayed start={_remaining}");
        RecordingHud.ShowShotCountdown(_remaining);
        _timer = DispatcherQueue.GetForCurrentThread()!.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.IsRepeating = true;
        _timer.Tick += (_, _) =>
        {
            _remaining--;
            if (_remaining > 0)
            {
                RecordingHud.ShotCountdown(_remaining);
                return;
            }

            _ = CaptureAsync();
        };
        _timer.Start();
    }

    /// <summary>点了数字：不等了，马上截。</summary>
    public static void Now()
    {
        if (Active)
        {
            _ = CaptureAsync();
        }
    }

    public static void Cancel()
    {
        if (!Active)
        {
            return;
        }

        Finish();
        Log.Info("screenshot.delayed cancelled");
    }

    private static async Task CaptureAsync()
    {
        Finish();
        // 等 DWM 合成过没有那一条的画面（旧版 Win10 上「不进截图」设不成）；点数字来的也让那一下点击先走完，它的窗口已经关了
        await Task.Delay(50);
        // 倒数中进了状态屏（PLAN-v45 R247，mac 5e563b04 E13）：不开框选（状态屏吞了 Esc，框选会关不掉）
        if (StatusScreenHost.Active)
        {
            Log.Info("screenshot.delayed-skipped status-screen");
            return;
        }

        ScreenshotSession.Start(ScreenshotMode.Capture);
    }

    private static void Finish()
    {
        Active = false;
        _timer?.Stop();
        _timer = null;
        EscapeKey.Pop(_escape);
        _escape = null;
        RecordingHud.HideShotCountdown();
    }
}
