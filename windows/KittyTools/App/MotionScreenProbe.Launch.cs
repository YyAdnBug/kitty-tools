// 屏上逐帧自检里 launch 块（PLAN-v69）的那几段：启动器的列表 ↔ 录快捷键页 / 脚本输出页交叉淡变、路径模式的面包屑和眼睛、移到回收站的行淡掉
// 下面的顶上来、打不开那一行。只跑这几段：KITTY_MOTION_ONLY=launch-。期望值在 PLAN-v69 §7：
// - launch-02 / 03（进、出录快捷键页）：两块同时变，settle 0.24（约 0.32 s 停稳），中间帧两边都看得见，外框一路跟着变高 / 变矮；
// - launch-05（拨眼睛）：只有眼睛那一小块在动（pop），列表当场换好；
// - launch-06（从第一行绕到最后一行）：面包屑那一行原地不动，只有它下面的在滚（snap）；它的选中底当场没、列表里的当场在最后一行；
// - launch-07（拿掉一行）：那一行在原处淡掉、下面的往上走 40，settle；选中底不动；
// - launch-09 / 10（指针停在一行上、按着 Ctrl，结果又来了一遍）：一个像素都不变，悬停底和键帽不灭一下再亮。
// - launch-08（打不开）：28 高的一行淡入，下面的同时往下让，settle。
using KittyTools.Core;

namespace KittyTools;

internal static partial class MotionScreenProbe
{
    private static async Task LaunchAsync()
    {
        OverlayHost.Show(OverlayKind.Launcher);
        await Task.Delay(700);
        var rect = WindowRect(OverlayHost.HandleForProbe);
        _subject = OverlayHost.HandleForProbe;
        var area = Inflate(rect, 24, 24, 24, 0) with { Height = Math.Min(620, _work.Bottom - Math.Max(_work.Top, rect.Y - 24)) };
        if (OverlayHost.VisibleLauncher is not { } launcher)
        {
            Report.Append("\nlaunch：面板没开着，跳过。\n");
            return;
        }

        SetLauncher("记事本");
        await Task.Delay(700);
        await SegmentAsync("launch-01-actions", area, () => launcher.ProbeActions(), 500);
        launcher.ProbeActions();
        await Task.Delay(400);
        await SegmentAsync("launch-02-hotkey-open", area, launcher.ProbeEditHotKey, 800);
        await SegmentAsync("launch-03-hotkey-close", area, launcher.ProbeCloseHotKey, 800);

        // 系统自带的文件夹：截图里没有个人的东西
        SetLauncher(@"C:\Windows\");
        await Task.Delay(900);
        await SegmentAsync("launch-04-path-down", area, () => launcher.ProbeMove(1), 500);
        await SegmentAsync("launch-05-hidden", area, launcher.ProbeToggleHidden, 600);
        launcher.ProbeToggleHidden();
        await Task.Delay(300);
        SetLauncher(@"C:\Windows\");
        await Task.Delay(500);
        await SegmentAsync("launch-06-pinned", area, () => launcher.ProbeMove(-1), 600);
        SetLauncher(@"C:\Windows\Web\");
        await Task.Delay(700);
        // 第一行固定着，拿掉它下面的第一条
        launcher.ProbeMove(1);
        await Task.Delay(300);
        await SegmentAsync("launch-07-remove", area, launcher.ProbeRemoveSelected, 800);
        await SegmentAsync("launch-08-error", area, launcher.ProbeError, 800);
        SetLauncher(@"C:\Windows\");
        await Task.Delay(900);
        launcher.ProbeHover(3, keys: false);
        await Task.Delay(400);
        await SegmentAsync("launch-09-refresh-hover", area, launcher.ProbeRefresh, 500);
        launcher.ProbeHover(3, keys: true);
        await Task.Delay(500);
        await SegmentAsync("launch-10-refresh-keys", area, launcher.ProbeRefresh, 500);
        launcher.ProbeHover(3, keys: false);
        OverlayHost.Hide(restoreForeground: false);
        await Task.Delay(300);
    }
}
