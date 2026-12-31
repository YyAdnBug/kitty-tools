// 屏上逐帧自检（MotionScreenProbe）的截图遮罩那几段（PLAN-v63）：合成的冻结帧、两块假窗口，不抓桌面、不挪真的光标。
// 压暗淡入 → 悬停到左边那扇（从光标那一点长出来）→ 滑到右边那扇 → 回到桌面（缩回去）→ 单击选中（手柄依次弹出、40 ms 后工具栏长出来）→
// 样式托盘长出来 / 换工具滑过去 / 淡掉 → 工具栏藏起（影子一起淡掉）/ 叫回来 → 取消（整扇淡掉）。看什么、期望多少写在 PLAN-v63 §7「自检」。遮罩会盖住主屏十来秒。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Graphics;

namespace KittyTools;

internal static partial class MotionScreenProbe
{
    private static async Task ShotAsync()
    {
        var screen = ScreenCapture.Synthetic();
        var bounds = screen.Bounds;
        int Px(double dip) => (int)Math.Round(dip * screen.Scale);
        // 两扇 300 × 200 的假窗口，中间隔 80；抓的那块把它们和下面的工具栏都框进去
        var (left, top) = (bounds.Left + bounds.Width / 2 - Px(340), bounds.Top + bounds.Height / 2 - Px(150));
        SnapWindow Fake(int x, int z) => new(new PixelBounds(x, top, x + Px(300), top + Px(200)), z, IntPtr.Zero);
        var (first, second) = (Fake(left, 0), Fake(left + Px(380), 1));
        PointD Middle(SnapWindow window)
            => new((window.Bounds.Left + window.Bounds.Right) / 2.0 - bounds.Left, (window.Bounds.Top + window.Bounds.Bottom) / 2.0 - bounds.Top);
        var desktop = new PointD(left + Px(340) - bounds.Left, top - Px(40) - bounds.Top);
        var area = new RectInt32(left - Px(700), top - Px(70), Px(1440), Px(420)); // 工具栏右边对着选区右边，往左伸得远

        var ground = _backdrop;
        _subject = IntPtr.Zero;
        ScreenshotSession? session = null;
        try
        {
            await SegmentAsync("shot-01-enter", area, () =>
            {
                session = ScreenshotSession.StartProbe(new List<FrozenScreen> { screen }, new List<SnapWindow> { first, second });
                session?.Overlays[0].ProbeHoverAt(desktop);
            }, 900);
            _backdrop = null; // 遮罩自己铺满整块屏，进去之后别让底板再盖上来
            if (session?.Overlays.FirstOrDefault() is not { } overlay)
            {
                Log.Warn("motion-screen.shot-not-started"); // 没开起来，或者 KITTY_MOTION_ONLY 没挑第一段
                return;
            }

            await SegmentAsync("shot-02-hover", area, () => overlay.ProbeHoverAt(Middle(first)), 800);
            await SegmentAsync("shot-03-glide", area, () => overlay.ProbeHoverAt(Middle(second)), 800);
            await SegmentAsync("shot-04-desktop", area, () => overlay.ProbeHoverAt(desktop), 800);
            overlay.ProbeHoverAt(Middle(first));
            await Task.Delay(800);
            await SegmentAsync("shot-05-pick", area, overlay.ProbePick, 900);
            await SegmentAsync("shot-06-tray", area, () => overlay.ProbeTool(AnnotationKind.Arrow), 800);
            await SegmentAsync("shot-07-switch", area, () => overlay.ProbeTool(AnnotationKind.Mosaic), 800);
            await SegmentAsync("shot-08-tray-leave", area, overlay.ProbeNoTool, 500);
            await SegmentAsync("shot-09-bars-leave", area, overlay.ProbeToggleBars, 500);
            await SegmentAsync("shot-10-bars-back", area, overlay.ProbeToggleBars, 800);
            await SegmentAsync("shot-11-cancel", area, () => session?.Cancel(), 400);
        }
        finally
        {
            _backdrop = ground;
            ScreenshotSession.FinishCurrent();
        }
    }
}
