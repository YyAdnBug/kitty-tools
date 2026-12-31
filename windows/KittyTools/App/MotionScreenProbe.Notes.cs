// 屏上逐帧自检（MotionScreenProbe）的便签那几段（PLAN-v71）：便签墙挑一张 / 勾上几张 / 重排 / 放大成编辑卡 / 收回 / 换成列表 / 空的样子；
// 屏幕边缘那叠扇出 / 预览卡 / 打开 / 收回；浮出去 / 收回边缘。测试档里放几条示例便签（NotesUiProbe.Seed），
// 只改内存里的设置，跑完放回去。只跑这一块：KITTY_MOTION_ONLY=notes。
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;
using Windows.Graphics;

namespace KittyTools;

internal static partial class MotionScreenProbe
{
    private static async Task NotesAsync()
    {
        if (NoteStore.Instance is not { } store)
        {
            Report.Append("\nnotes：便签库没开，跳过。\n");
            return;
        }

        var ids = NotesUiProbe.Seed(store);
        var settings = SettingsService.Current;
        var (layout, enabled) = (settings.NotesWindowLayout, settings.NotesDeckEnabled);
        settings.NotesWindowLayout = "wall";
        try
        {
            await NotesWindowSegmentsAsync(store, ids);
            settings.NotesDeckEnabled = true;
            NoteDeck.Refresh();
            await Task.Delay(1200);
            await NotesDeckSegmentsAsync(ids);
        }
        finally
        {
            NoteDeckBay.ProbeHold = false;
            NotesWindow.CloseIfOpen();
            (settings.NotesWindowLayout, settings.NotesDeckEnabled) = (layout, enabled);
            NoteDeck.Refresh();
            _subject = IntPtr.Zero;
        }
    }

    private static async Task NotesWindowSegmentsAsync(NoteStore store, List<string> ids)
    {
        NotesWindow.ShowWindow();
        await Task.Delay(1200);
        if (NotesWindow.ProbeInstance is not { } window)
        {
            Report.Append("\nnotes：全部便签窗口没开出来，跳过。\n");
            return;
        }

        window.AppWindow.MoveAndResize(new RectInt32(_work.Left + 60, _work.Top + 60, Math.Min(1100, _work.Width - 120), Math.Min(760, _work.Height - 120)));
        await Task.Delay(900);
        var handle = WinRT.Interop.WindowNative.GetWindowHandle(window);
        _subject = handle;
        var area = WindowRect(handle);
        // 选中底、立正走 snap；重排走 settle；放大 glide、收回 settle；批量那一条从窗口底边升上来 settle
        await SegmentAsync("notes-01-wall-select", area, () => window.ProbeWallKey(NoteWall.Direction.Right), 500);
        await SegmentAsync("notes-02-wall-mark", area, () => window.ProbeMark(ids.Take(3).ToList()), 700);
        await SegmentAsync("notes-03-wall-unmark", area, () => window.ProbeMark(null), 700);
        await SegmentAsync("notes-04-wall-reorder", area, () => store.SetPinned(ids[5], true), 700);
        store.SetPinned(ids[5], false);
        await Task.Delay(700);
        await SegmentAsync("notes-05-wall-open", area, () => window.ProbeExpand(ids[2]), 700);
        await SegmentAsync("notes-06-wall-close", area, () => window.ProbeCollapse(), 700);
        await SegmentAsync("notes-07-layout-list", area, () => window.ProbeToggleLayout(), 700);
        await SegmentAsync("notes-08-list-empty", area, () => window.ProbeScope(NotesScope.All, "zzzz"), 700);
        await SegmentAsync("notes-09-list-back", area, () => window.ProbeScope(NotesScope.All, string.Empty), 700);
        window.Close();
        _subject = IntPtr.Zero;
        await Task.Delay(600);
    }

    private static async Task NotesDeckSegmentsAsync(List<string> ids)
    {
        if (NoteDeck.ProbeBay is not { } bay)
        {
            Report.Append("\nnotes：那叠没建出来（没有显示器），跳过。\n");
            return;
        }

        NoteDeckBay.ProbeHold = true;
        // 一整条屏幕边：标签列、预览卡、打开的便签都在里面
        var width = Math.Min(620, _work.Width);
        var left = NoteDeckOptions.Read(edge: SettingsService.Current.NotesDeckEdge).Edge == NoteDeckEdge.Left;
        var area = new RectInt32(left ? _work.Left : _work.Right - width, _work.Top, width, _work.Height);
        await SegmentAsync("notes-11-deck-fan", area, () => bay.PillEntered(altDown: false), 900);
        // 每段开头底板会提到最前面：那叠的窗口不止一扇，扇出来以后别再提了
        var ground = _backdrop;
        _backdrop = null;
        await SegmentAsync("notes-12-deck-preview", area, () => bay.Hover(ids[1], inside: true), 900);
        bay.Hover(ids[1], inside: false);
        await SegmentAsync("notes-13-deck-open", area, () => bay.TapTab(ids[1]), 900);
        await SegmentAsync("notes-14-deck-close", area, () => bay.CloseSheet(byKeyboard: true), 900);
        // 从打开的便签里脱出来（右上角「浮在屏幕上」）：带着那张纸的位置，窗口就在那附近长出来
        var screen = new RectInt32(_work.Left, _work.Top, _work.Width, _work.Height);
        await SegmentAsync("notes-15-float", screen, () => NoteFloats.Float(ids[3], new Core.RectD(_work.Right - 520, 520, 440, 370), dragging: false), 900);
        await SegmentAsync("notes-16-tuck", screen, () => NoteFloats.Tuck(ids[3]), 900);
        _backdrop = ground;
        NoteDeckBay.ProbeHold = false;
    }
}
