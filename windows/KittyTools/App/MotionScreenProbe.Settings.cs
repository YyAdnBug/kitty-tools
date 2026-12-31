// 屏上逐帧自检（MotionScreenProbe）的设置窗、主界面、截图历史那几段。设置窗：换页（选中块先过去、下一拍整页换上，没有半透明的中间帧）、
// 页头总开关、开关带出的子行、推进子页和返回（都瞬时）、「高级…」表单、速查表、空列表的探头猫、新装的引导；主界面：出现、键盘挪选中、收起；截图历史：打开、关掉。
// 设置窗只在前台时才动（Motion 里 _active）：每段前把它拿到前台（自检自己的窗口，不发按键）。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static partial class MotionScreenProbe
{
    private static async Task SettingsAsync()
    {
        if (ShellRuntime.Instance is not { } shell)
        {
            return;
        }

        shell.ShowSettings(welcome: false, "clipboard");
        await Task.Delay(1500);
        if (shell.SettingsWindowForProbe is not { } settings)
        {
            Report.Append("\nsettings：设置窗没建出来，跳过。\n");
            return;
        }

        var handle = WinRT.Interop.WindowNative.GetWindowHandle(settings);
        _subject = handle;
        var area = Inflate(WindowRect(handle), 16, 16, 16, 16);

        async Task Step(string name, Action act, int holdMs)
        {
            // 设置窗不在前台时表单不滑、猫不动：先拿回前台
            Foreground.Restore(new Windows.Win32.Foundation.HWND(handle));
            await Task.Delay(250);
            await SegmentAsync(name, area, act, holdMs);
        }

        await Step("settings-01-page", () => settings.SelectPageForMotion("launcher"), 500);
        await Step("settings-02-page-back", () => settings.SelectPageForMotion("clipboard"), 500);
        await Step("settings-07-header-off", settings.ToggleHeaderForMotion, 700);
        await Step("settings-08-header-on", settings.ToggleHeaderForMotion, 700);
        await Step("settings-09-advanced", () => settings.OpenSubpageForMotion("clipboard", SettingsIndex.Advanced), 800);
        await Step("settings-10-advanced-done", () => settings.GoBackForProbe(), 800);
        settings.SelectPageForMotion("translate");
        await Task.Delay(200);
        await Step("settings-11-push", () => settings.OpenSubpageForMotion("translate", "history"), 600);
        await Step("settings-12-back", () => settings.GoBackForProbe(), 500);
        await Step("settings-13-sheet", () => settings.OpenShortcutsSheetForProbe("clipboard"), 800);
        await Step("settings-14-sheet-close", settings.CloseDialogsForProbe, 500);
        // 开关带出的子行：收起、再展开（高和透明度一起走，下面的行跟着让位）
        settings.OpenSubpageForMotion("screenshot", "history");
        await Task.Delay(300);
        await Step("settings-17-rows-fold", () => settings.ToggleRowForMotion("screenshot.history"), 600);
        await Step("settings-18-rows-unfold", () => settings.ToggleRowForMotion("screenshot.history"), 600);
        // 提醒列表整个空着：探头猫趴在框沿上（探头、眨眼）。新的配置里自带三条示例，这一段先当没有（只改内存里的，录完放回去）
        var reminders = SettingsService.Current.Reminders;
        SettingsService.Current.Reminders = [];
        // 设置窗不在前台时猫直接摆好、不动：录的时候别的程序可能正拿着焦点，这一段当它在前台
        var active = PeekingCat.Active;
        PeekingCat.Active = () => true;
        await Step("settings-15-cat", () => settings.SelectPageForMotion("reminders"), 2600);
        PeekingCat.Active = active;
        SettingsService.Current.Reminders = reminders;
        // 新装的引导：从顶上滑下来的表单（只看出来，不点「开始使用」，不改开机启动）
        await Step("settings-16-welcome", () => shell.ShowSettings(welcome: true), 1200);
        settings.CloseDialogsForProbe();
        settings.CloseForProbe();
        _subject = IntPtr.Zero;
        await Task.Delay(500);
    }

    /// <summary>设置窗里的小过渡：换强调色的白点、速查表换类时滑过去的选中块。</summary>
    private static async Task SmallAsync()
    {
        ShellRuntime.Instance?.ShowSettings(welcome: false, "general");
        await Task.Delay(1500);
        if (ShellRuntime.Instance?.SettingsWindowForProbe is not { } settings)
        {
            Report.Append("\nsmall：设置窗没建出来，跳过。\n");
            return;
        }

        var handle = WinRT.Interop.WindowNative.GetWindowHandle(settings);
        _subject = handle;
        var area = Inflate(WindowRect(handle), 0, 0, 0, 0);
        await SegmentAsync("small-01-accent", area, () => settings.PickAccentForProbe("green"), 600);
        settings.OpenShortcutsSheetForProbe("clipboard");
        await Task.Delay(1200);
        await SegmentAsync("small-02-sheet-select", area, () => ShortcutsSheet.SelectForProbe(3), 500);
        settings.CloseDialogsForProbe();
        settings.CloseForProbe();
        _subject = IntPtr.Zero;
    }

    private static async Task HomeAsync()
    {
        HomePanel.ShowAtCursor();
        await Task.Delay(800);
        var handle = HomePanel.HandleForProbe;
        if (handle == IntPtr.Zero)
        {
            Report.Append("\nhome：主界面没建出来，跳过。\n");
            return;
        }

        _subject = handle;
        var area = Inflate(WindowRect(handle), 24, 24, 24, 24);
        HomePanel.Hide(restoreForeground: false);
        await Task.Delay(500);
        await SegmentAsync("home-01-open", area, HomePanel.ShowAtCursor, 800);
        await SegmentAsync("home-02-right", area, () => HomePanel.ProbeMove(HomeMove.Right), 500);
        await SegmentAsync("home-03-down", area, () => HomePanel.ProbeMove(HomeMove.Down), 500);
        await SegmentAsync("home-04-close", area, () => HomePanel.Hide(restoreForeground: false), 400);
        _subject = IntPtr.Zero;
    }

    private static async Task HistoryAsync()
    {
        ShotHistoryWindow.ShowWindow();
        await Task.Delay(1200);
        if (ShotHistoryWindow.CurrentForProbe is not { } window)
        {
            Report.Append("\nhistory：截图历史窗口没建出来，跳过。\n");
            return;
        }

        var handle = WinRT.Interop.WindowNative.GetWindowHandle(window);
        var area = Inflate(WindowRect(handle), 16, 16, 16, 16);
        window.Close();
        await Task.Delay(600);
        await SegmentAsync("history-01-open", area, () =>
        {
            // 新建的这一扇不是置顶的、会被底板盖住：建出来马上提到最前
            ShotHistoryWindow.ShowWindow();
            _subject = ShotHistoryWindow.CurrentForProbe is { } shown ? WinRT.Interop.WindowNative.GetWindowHandle(shown) : IntPtr.Zero;
            Raise();
        }, 2500);
        await SegmentAsync("history-02-close", area, () => (ShotHistoryWindow.CurrentForProbe as ShotHistoryWindow)?.CloseLikeUserForProbe(), 500);
        _subject = IntPtr.Zero;
    }
}
