// 屏上逐帧自检（MotionScreenProbe）的录制那几段（PLAN-v66 §7 的期望值）：录音控制条从底边长出来、待录 → 录着往左长；录屏控制条倒数出现、跳一个数、
// 换成录制态往右长出 ■、点画笔往左展开、画三笔（画笔 / 箭头 / 矩形）留 2.5 秒淡掉、不画了收回一颗。KITTY_MOTION_ONLY=rec 只跑这几段。
// 只摆窗口，不真录、不开麦克风；画布露着的那几秒这一块点不到下面的程序。
using KittyTools.Core;
using Windows.Graphics;

namespace KittyTools;

internal static partial class MotionScreenProbe
{
    private static async Task RecordingAsync()
    {
        // 控制条平时不进截图：放开才抓得到
        Environment.SetEnvironmentVariable("KITTY_HUD_CAPTURE", "1");
        var scale = Displays.AtCursor().Scale;
        int Pixels(double dip) => (int)Math.Round(dip * scale);
        var area = new RectInt32(_work.Left + (_work.Width - Pixels(900)) / 2, _work.Bottom - Pixels(300), Pixels(900), Pixels(300));
        // 被录的区域在这一块的上半截：控制条摆在它下面
        var region = new PixelBounds(area.X + Pixels(200), area.Y + Pixels(20), area.X + Pixels(700), area.Y + Pixels(200));

        _subject = IntPtr.Zero;
        await SegmentAsync("rec-01-audio-appear", area, AudioHud.ShowPending, 900);
        _subject = AudioHud.HandleForProbe;
        await SegmentAsync("rec-02-audio-started", area, AudioHud.MarkStarted, 900);
        AudioHud.Hide();

        _subject = IntPtr.Zero;
        RecordPen.Open(region, IntPtr.Zero);
        await SegmentAsync("rec-03-countdown", area, () => RecordingHud.ShowCountdown(region, 3), 700);
        _subject = RecordingHud.HandleForProbe;
        await SegmentAsync("rec-04-number", area, () => RecordingHud.Countdown(2), 600);
        await SegmentAsync("rec-05-recording", area, () => RecordingHud.Show(region), 900);
        await SegmentAsync("rec-06-pen-open", area, () => RecordPen.Toggle(AnnotationKind.Pen), 700);
        await SegmentAsync("rec-07-pen-strokes", area, () =>
        {
            // 每段开头底板会提到最前面：重开一次，画布跟着回到它上面
            RecordPen.Stop();
            RecordPen.Toggle(AnnotationKind.Pen);
            RecordPen.InjectDemo();
        }, 3400);
        await SegmentAsync("rec-08-pen-close", area, RecordPen.Stop, 700);
        RecordingHud.Hide();
        RecordPen.Close();
        _subject = IntPtr.Zero;
        await Task.Delay(500);
    }
}
