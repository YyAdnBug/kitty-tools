// 屏上逐帧自检（MotionScreenProbe）的提醒、状态屏那几段（PLAN-v72）：告示进来（淡入 + 出场）→ 碰一下（晃、甩、提示浮出、眼睛）→ 按住到一半松开
// （进度环）→ 退出（淡掉）；透出、不遮屏同样各走一遍；选状态的面板打开、换下一张；全屏提醒出来 / 收掉、边框亮起 / 呼吸 / 收掉。
// 状态屏一律 probe: true 进（只吞自己发的带标记的键，真的键盘鼠标照常放行）；选状态的面板只看打开和换选中，不从它进入（那条路是真拦）。
// 看什么、期望多少写在 PLAN-v72 §7「自检」。屏幕会被盖住十几秒、前台被拿走，跑之前跟用户说一声。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Graphics;

namespace KittyTools;

internal static partial class MotionScreenProbe
{
    private static async Task CalmAsync()
    {
        var scale = Displays.AtCursor().Scale;
        var bounds = ScreenCapture.Monitors().Select(monitor => monitor.Bounds)
            .First(item => _work.Left >= item.Left && _work.Left < item.Right && _work.Top >= item.Top && _work.Top < item.Bottom);
        int Px(double dip) => (int)Math.Round(dip * scale);
        RectInt32 Middle(double width, double height, int top)
            => new(bounds.Left + (bounds.Width - Px(width)) / 2, top, Px(width), Px(height));
        var center = Middle(1000, 560, bounds.Top + (bounds.Height - Px(560)) / 2);
        var bottom = Middle(360, 130, bounds.Bottom - Px(130));
        var above = Middle(480, 70, _work.Top);
        var presets = StatusPresets.BuiltIn();
        // 每一段开头会把底板提到最上面（Raise）：状态屏自己铺满整块屏，进去之后别让底板再盖上来
        var ground = _backdrop;
        _subject = IntPtr.Zero;
        // 只看选状态的面板：万一这一档设着「直接进入」，按快捷键就真的进去了
        SettingsService.Current.StatusScreenHotKeyEntersFirst = false;

        foreach (var style in new[] { StatusPresets.Sign, StatusPresets.Dim, StatusPresets.Clear })
        {
            var preset = presets.First(item => item.Style == style);
            var area = style == StatusPresets.Clear ? above : center;
            var hint = style == StatusPresets.Clear ? above : bottom;
            try
            {
                await SegmentAsync($"calm-{style}-01-enter", area, () => StatusScreenHost.Enter(preset, probe: true), 1800);
                _backdrop = null;
                if (!StatusScreenHost.Active)
                {
                    Report.Append($"\ncalm-{style}：没进得去，后面几段跳过。\n");
                    continue;
                }

                if (style == StatusPresets.Clear)
                {
                    // 进来露 3 秒就收着了，上一段量完、出图往往已经过了这个点：碰一下重新展开，等它自己收
                    await SegmentAsync($"calm-{style}-02-tuck", area, () => InputBlock.SendProbeKey(0x41), 3900);
                }

                await SegmentAsync($"calm-{style}-03-touch", area, () => InputBlock.SendProbeKey(0x41), 900);
                await Task.Delay(3200);
                await SegmentAsync($"calm-{style}-04-hint", hint, () => InputBlock.SendProbeKey(0x41), 3600);
                await SegmentAsync($"calm-{style}-05-hold", hint, async () =>
                {
                    InputBlock.SendProbeKey(ExitHold.Escape, down: true, up: false);
                    await Task.Delay(1200);
                    InputBlock.SendProbeKey(ExitHold.Escape, down: false, up: true);
                }, 700);
                await SegmentAsync($"calm-{style}-06-exit", area, () => StatusScreenHost.Exit(StatusExitReason.Held), 600);
                await Task.Delay(600);
            }
            finally
            {
                _backdrop = ground;
                StatusScreenHost.Exit(StatusExitReason.Quit);
            }
        }

        await SegmentAsync("calm-picker-01-open", center, StatusPicker.ToggleOrEnterFirst, 700);
        if (StatusPicker.IsVisible)
        {
            _backdrop = null;
            // 开着时再按一次快捷键 = 选中下一张：圈淡过去、卡片放大、标题换字色
            await SegmentAsync("calm-picker-02-next", center, StatusPicker.ToggleOrEnterFirst, 600);
            StatusPicker.Hide();
            _backdrop = ground;
        }

        var content = new ReminderScreen.Content("喝水", "站起来走一走", "hot-beverage", 20, new[] { 5, 15, 60 }, null);
        await SegmentAsync("calm-reminder-01-show", center, () => ReminderScreen.Show(content, static () => { }, static _ => { }), 1600);
        // 收掉那几段：底板不再提上来，不然先把要看的那扇盖住了
        _backdrop = null;
        await SegmentAsync("calm-reminder-02-dismiss", center, ReminderScreen.Dismiss, 500);
        _backdrop = ground;
        var edge = new RectInt32(bounds.Left, bounds.Top, Px(400), Px(60));
        await SegmentAsync("calm-glow-01-show", edge, ReminderGlow.Show, 3000);
        _backdrop = null;
        await SegmentAsync("calm-glow-02-dismiss", edge, ReminderGlow.Dismiss, 400);
        _backdrop = ground;
    }
}
