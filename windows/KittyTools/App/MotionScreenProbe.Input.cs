// 逐帧自检：面板整扇的出入场（PLAN-v74）。KITTY_MOTION_ONLY=panel 只跑这几段。看什么：
// - panel-01 / 03（用户关掉）：外框当场不变小，亮度约 0.10 s 里平滑走到底板的样子，中间没有空帧、没有闪一下；减弱动态效果时下一帧就没。
// - panel-02（挤压弹开）：外框从宽 0.9、高 0.75 弹到原大，冲过头一点再回来，约 0.5 s 停稳；顶边一直不动。
// - panel-04 / 05（卡片样式）：外框的上边从屏幕底边升到位，约 0.36 s；关掉时往下沉四成、0.20 s 里淡掉。
using KittyTools.Infrastructure;

namespace KittyTools;

internal static partial class MotionScreenProbe
{
    private static async Task PanelAsync()
    {
        var settings = SettingsService.Current;
        settings.ClipboardStyle = "list";
        HomePanel.ShowAtCursor();
        await Task.Delay(800);
        _subject = HomePanel.HandleForProbe;
        var home = Inflate(WindowRect(HomePanel.HandleForProbe), 48, 48, 48, 48);
        await SegmentAsync("panel-01-home-dismiss", home, () => HomePanel.Hide(restoreForeground: false, fades: true), 500);

        OverlayHost.Show(OverlayKind.Launcher);
        await Task.Delay(800);
        _subject = OverlayHost.HandleForProbe;
        var launcher = Inflate(WindowRect(OverlayHost.HandleForProbe), 48, 48, 48, 48);
        OverlayHost.Hide(restoreForeground: false);
        await Task.Delay(500);
        settings.PanelSqueezeEntrance = true;
        await SegmentAsync("panel-02-squeeze", launcher, () => OverlayHost.Show(OverlayKind.Launcher), 1200);
        settings.PanelSqueezeEntrance = false;
        await SegmentAsync("panel-03-dismiss", launcher, () => OverlayHost.Hide(restoreForeground: false, fades: true), 500);
        await Task.Delay(300);

        settings.ClipboardStyle = "cards";
        OverlayHost.Show(OverlayKind.Clipboard);
        await Task.Delay(1000);
        var cards = Inflate(WindowRect(OverlayHost.HandleForProbe), 0, 48, 0, 200);
        cards.Width = Math.Min(cards.Width, 1400);
        OverlayHost.Hide(restoreForeground: false);
        await Task.Delay(500);
        _backdropBehindTaskbar = true;
        _subject = IntPtr.Zero;
        await SegmentAsync("panel-04-rise", cards, () => OverlayHost.Show(OverlayKind.Clipboard), 900);
        // 任务栏被普通窗口压着时底板在最前面：下沉前面板要再提到它上面
        _subject = OverlayHost.HandleForProbe;
        await SegmentAsync("panel-05-sink", cards, () => OverlayHost.Hide(restoreForeground: false, fades: true), 600);
        _backdropBehindTaskbar = false;
        _subject = IntPtr.Zero;
        settings.ClipboardStyle = "list";
    }
}
