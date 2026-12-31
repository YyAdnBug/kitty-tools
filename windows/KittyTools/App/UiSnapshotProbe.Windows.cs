// 截图自检（UiSnapshotProbe）里「windows」那一块的画面（PLAN-v55）：窗口切换器的面板、设置里两个插件的页。
// 面板真的开出来拍（WindowShot 只抓那一扇），列的窗口是编的，程序是系统自带的几个（要真的图标）。活缩略图是盖在面板上面的
// 另外几扇小窗，这样拍不到，编的窗口也没有：卡片里画的是图标位；真的缩略图、角标、悬停的钮看手测。
// 不装钩子、不注册快捷键、不动别的窗口。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Graphics;

namespace KittyTools;

internal static partial class UiSnapshotProbe
{
    /// <summary>面板：三种样式、合成一格、搜着、没对上，浅 / 深各一张。</summary>
    private static async Task ShootSwitcherAsync(string directory)
    {
        if (!Wanted("windowswitcher"))
        {
            return;
        }

        var system = Environment.SystemDirectory;
        var explorer = OpenWindows.RememberForProbe(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"));
        var notepad = OpenWindows.RememberForProbe(Path.Combine(system, "notepad.exe"));
        var terminal = OpenWindows.RememberForProbe(Path.Combine(system, "cmd.exe"));
        var tasks = OpenWindows.RememberForProbe(Path.Combine(system, "Taskmgr.exe"));
        static SwitcherEntry Sample(string app, string title, double width, double height, SwitcherState state = SwitcherState.Shown)
            => new(0, app, OpenWindows.AppFor(app)?.Name ?? string.Empty, title, state, new RectD(0, 0, width, height));

        var windows = new[]
        {
            Sample(notepad, "待办.txt - 记事本", 900, 700),
            Sample(explorer, "下载", 1200, 760),
            Sample(terminal, "命令提示符", 1000, 560),
            Sample(notepad, "一个很长很长的文件名，长到这一行放不下要在末尾截断.txt - 记事本", 700, 900),
            Sample(tasks, string.Empty, 1100, 800, SwitcherState.Elsewhere),
            Sample(explorer, "图片", 1920, 1040, SwitcherState.Minimized),
        };
        var display = Displays.AtCursor();
        SwitcherScene Scene(SwitcherLook look, IReadOnlyList<SwitcherEntry> entries, bool searching = false, bool merged = false)
        {
            var options = new SwitcherOptions { Look = look };
            var plan = SwitcherLayout.Plan(entries.Select(entry => entry.Size).ToList(), options,
                display.Work.Width / display.Scale * SwitcherLayout.WidthShare, display.Work.Height / display.Scale * SwitcherLayout.HeightShare);
            var counts = merged ? new Dictionary<string, int> { [notepad] = 2, [explorer] = 2 } : new Dictionary<string, int>();
            return new SwitcherScene(entries, plan, SwitcherLayout.Arrange(plan, look, searching), options, counts, entries.Count > 1 ? 1 : entries.Count - 1, searching);
        }

        var shots = new (string Name, SwitcherScene Scene)[]
        {
            ("thumbnails", Scene(SwitcherLook.Thumbnails, windows)),
            ("icons", Scene(SwitcherLook.Icons, windows)),
            ("merged", Scene(SwitcherLook.Icons, windows.DistinctBy(window => window.App).ToList(), merged: true)),
            ("titles", Scene(SwitcherLook.Titles, windows)),
            ("search", Scene(SwitcherLook.Thumbnails, windows.Take(1).ToList(), searching: true)),
            ("empty", Scene(SwitcherLook.Thumbnails, Array.Empty<SwitcherEntry>(), searching: true)),
        };
        var theme = SettingsService.Current.Theme;
        try
        {
            foreach (var dark in new[] { false, true })
            {
                SettingsService.Current.Theme = dark ? "dark" : "light";
                foreach (var (name, scene) in shots)
                {
                    var panel = new WindowSwitcherPanel();
                    panel.Open(display.Work, display.Scale, scene);
                    await Task.Delay(1000);
                    await WindowShot.SaveAsync(panel.Handle, Path.Combine(directory, $"windowswitcher-{name}-{(dark ? "dark" : "light")}.png"));
                    panel.Vanish(fades: false);
                    panel.Finish();
                    panel.Close();
                }
            }
        }
        finally
        {
            SettingsService.Current.Theme = theme;
        }
    }

    /// <summary>
    /// 设置 › 窗口布局（平常的、两句提醒都亮着的）、窗口切换器和它的「外观与窗口」，整页；没添加时窗口布局的介绍页（带那句橙字）。
    /// 没添加的插件页进不来：只在内存里标成已添加、拍完还原（同 settings-v44 那一段）——
    /// 中间不能存设置，存了外壳会真的注册快捷键；换页会存「上次停的页」，所以先把它设成要去的那页。
    /// </summary>
    private static async Task ShootWindowPagesAsync(SettingsWindow settings, bool dark, string directory)
    {
        if (!Paths.IsTestProfile || !Wanted("settings-v55"))
        {
            return;
        }

        var features = SettingsService.Current.Features;
        var lastPage = SettingsService.Current.SettingsLastPage;
        void Mark(bool added) => SettingsService.Current.Features = new Dictionary<string, bool>(features ?? new Dictionary<string, bool>())
        {
            [Features.Key(Feature.WindowLayout)] = added,
            [Features.Key(Feature.WindowSwitcher)] = added,
        };
        async Task ShootAsync(string name, string page, string? sub = null)
        {
            SettingsService.Current.SettingsLastPage = page;
            settings.OpenSubpageForProbe(page, sub);
            await RenderWindowAsync(settings, "settings-v55-" + name, dark, directory);
        }

        try
        {
            // 键盘布局先看过一遍：不然窗口布局那一页打开时当成刚换了布局，会去重新注册快捷键
            WindowLayoutHost.RefreshYields();
            settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 2000));
            WindowLayoutHost.NotesForProbe = true;
            Mark(added: false);
            SettingsService.Current.SettingsLastPage = "plugins";
            settings.FocusPlugin(Features.Key(Feature.WindowLayout));
            await RenderWindowAsync(settings, "settings-v55-intro", dark, directory);
            Mark(added: true);
            await ShootAsync("windowLayout-notes", "windowLayout");
            WindowLayoutHost.NotesForProbe = false;
            await ShootAsync("windowLayout", "windowLayout");
            await ShootAsync("windowSwitcher", "windowSwitcher");
            await ShootAsync("windowSwitcher-windows", "windowSwitcher", "windows");
            Log.Info($"ui-snapshots v55 switcher-hook={SwitcherHook.IsRunning}");
        }
        finally
        {
            WindowLayoutHost.NotesForProbe = false;
            SettingsService.Current.Features = features;
            SettingsService.Current.SettingsLastPage = lastPage;
        }
    }
}
