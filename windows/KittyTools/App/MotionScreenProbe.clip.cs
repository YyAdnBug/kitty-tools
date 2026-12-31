// 屏上逐帧自检（MotionScreenProbe）里剪贴板后补的几段（PLAN-v68）：放大预览从选中的那一条长出来 → 换条目 → 按住连发 → 缩回去，
// 对话框落下来 → 报错那一行长出来 → 收起。期望值写在 PLAN-v68 §7「量出来该是多少」。
using KittyTools.Infrastructure;
using Windows.Graphics;

namespace KittyTools;

internal static partial class MotionScreenProbe
{
    private static async Task ClipboardMoreAsync(ClipboardPanel panel, string prefix, RectInt32 around)
    {
        // 大卡以面板为中心（卡片样式在面板上面那块），最大到工作区的九成：抓整个工作区
        var whole = new RectInt32(_work.Left, _work.Top, _work.Right - _work.Left, _work.Bottom - _work.Top);
        await SegmentAsync($"{prefix}-20-look", whole, () => panel.MotionStep("look"), 1200);
        await SegmentAsync($"{prefix}-21-look-down", whole, () => panel.MotionStep("down"), 700);
        await SegmentAsync($"{prefix}-22-look-held", whole, async () =>
        {
            for (var index = 0; index < 3; index++)
            {
                panel.MotionStep("repeat");
                await Task.Delay(33);
            }
        }, 400);
        await SegmentAsync($"{prefix}-23-look-close", whole, () => panel.MotionStep("look"), 600);
        // 卡片样式开对话框时面板往上长：也抓整个工作区
        var area = SettingsService.Current.ClipboardStyle == "cards" ? whole : around;
        await SegmentAsync($"{prefix}-24-dialog", area, () => panel.MotionStep("new-group"), 700);
        await SegmentAsync($"{prefix}-25-dialog-error", area, () => panel.MotionStep("bad-name"), 800);
        await SegmentAsync($"{prefix}-26-dialog-close", area, () => panel.MotionStep("close-dialog"), 700);
    }
}
