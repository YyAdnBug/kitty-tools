// 设置窗交互的自检（PLAN-v23，只在测试档）：`--settings-probe=<目录>`，KITTY_SETTINGS_PROBE_ROLE 定这一份做什么。不发按键、不点鼠标，
// 走和用户操作同一条路（SettingsWindow.Probe.cs 的几个口子）：
// - a：关窗时把停在哪页记进 settings.json（换页不写，PLAN-v53）；挪窗口、拉大小、关窗后记下位置，再打开不挪回正中；最小尺寸；搜索停在哪页（W4–W6）；从别处跳页清掉搜索词（W7）；
//   跳到收起的组里的页那组展开并记住（W8）；子页回上一层（W3）；开着对话框时不换页（W9）。最后停在录制页、关窗。
// - b：同一个测试档再起一次，打开设置窗：停在 a 最后的那页、窗口在 a 记下的位置和大小（W1 W2）。
// - h：快捷键录制（第 2 批 H1–H9）：用 UIA 的 Invoke 点录制框和 ⓧ，「按下的键」走 RecordKey（算好修饰键之后那条路），不发真的按键；
//   录着时全局热键全停、结束注册回来；撞键的三种话；ⓧ 录着时取消；录完焦点回到录制框；Delete 清除；占位字；窗口失活就停。
// - l：列表和跟着开关变的行（第 3 批 L1 L3–L5）：状态、翻译服务的列表按 Alt + ↑ / Delete / Enter（走 ListViewItem 收到键以后那条路），
//   挪完焦点还在列表里；快门声关着时「试听」灰；截图历史关着时两行不显示；便签边缘两对互斥的开关；删掉了的选项没改过不列、改过照旧在。
// - e：导出导入互通（REVIEW R80–R82）：真的 ArchiveService.Build（七类）写出去，按 mac 的必填字段查（Core ArchiveMacCheck），
//   读回来再导一遍不出错；KITTY_SETTINGS_PROBE_MAC 给一份 mac 的导出文件（单测的 Fixtures/mac-archive-9acd4306.json）时，
//   走真的 Apply 导进测试档：状态、提醒按 id 并进来，关着的服务导进来还关着，快捷链接和兜底开关都在，mac 的设置和快捷键不碰。
// - x：给 mac 真读的样本（REVIEW R104）：在空的测试档里配齐（快捷键含截图键 Ctrl+Alt+A、截图时的键、网页搜索含快捷链接、一个关着的翻译服务、
//   状态、提醒、片段和分组、生词、便签），走设置窗「导出」同一条路（ArchiveService.Build 七类 + WriteFile）写 <目录>\windows-archive.json。
// 每份把结果写进 <目录>\report-<角色>.md，跑完就退（有不对的退出码 1）。
using System.Text;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal static class SettingsProbe
{
    public const string ArgumentPrefix = "--settings-probe";

    public static bool IsRequested(string[] args)
        => Paths.IsTestProfile && args.Any(arg => arg.StartsWith(ArgumentPrefix, StringComparison.OrdinalIgnoreCase));

    public static string? DirectoryFrom(string[] args)
    {
        var argument = args.FirstOrDefault(arg => arg.StartsWith(ArgumentPrefix, StringComparison.OrdinalIgnoreCase));
        if (argument is null)
        {
            return null;
        }

        var path = argument.Contains('=') ? argument[(argument.IndexOf('=') + 1)..] : string.Empty;
        return string.IsNullOrWhiteSpace(path) ? Path.Combine(Path.GetTempPath(), "kitty-settings-probe") : Path.GetFullPath(path);
    }

    public static async Task RunAsync(string directory)
    {
        Directory.CreateDirectory(directory);
        // 建完马上读页面上的东西：一次建全
        SettingsWindow.BuildsAtOnce = true;
        var role = Environment.GetEnvironmentVariable("KITTY_SETTINGS_PROBE_ROLE") is { Length: > 0 } value ? value : "a";
        var report = new StringBuilder($"# 设置窗交互（PLAN-v23，角色 {role}）\n\n");
        var failures = 0;
        void Check(bool ok, string text)
        {
            failures += ok ? 0 : 1;
            report.Append(ok ? "- ok " : "- **不对** ").Append(text).Append('\n');
        }

        await Task.Delay(1500);
        try
        {
            if (ShellRuntime.Instance is not { } shell)
            {
                Check(false, "ShellRuntime 没起来");
            }
            else if (role == "b")
            {
                await RunSecondAsync(shell, Check);
            }
            else if (role == "h")
            {
                await RunHotKeysAsync(shell, Check);
            }
            else if (role == "l")
            {
                await RunListsAsync(shell, Check);
            }
            else if (role == "e")
            {
                RunArchive(Check, report);
            }
            else if (role == "x")
            {
                RunExport(Check, report, directory);
            }
            else
            {
                await RunFirstAsync(shell, Check, report);
            }
        }
        catch (Exception ex)
        {
            Check(false, $"出错 {ex.GetType().Name}: {ex.Message}");
        }

        report.Append(failures == 0 ? "\n全部通过。\n" : $"\n{failures} 项不对。\n");
        await File.WriteAllTextAsync(Path.Combine(directory, $"report-{role}.md"), report.ToString());
        Log.Info($"settings-probe done role={role} failures={failures}");
        Environment.Exit(failures == 0 ? 0 : 1);
    }

    private static async Task<SettingsWindow> ShowAsync(ShellRuntime shell, string? page)
    {
        shell.ShowSettings(welcome: false, page);
        await Task.Delay(400);
        return shell.SettingsWindowForProbe ?? throw new InvalidOperationException("设置窗没建出来");
    }

    private static string SavedText() => File.Exists(Paths.SettingsFile) ? File.ReadAllText(Paths.SettingsFile) : string.Empty;

    private static async Task RunFirstAsync(ShellRuntime shell, Action<bool, string> check, StringBuilder report)
    {
        var settings = SettingsService.Current;
        var window = await ShowAsync(shell, "record");
        // 换页不写（PLAN-v53，mac 2026-12-15）：关窗、失去前台、退出时才记
        check(window.CurrentPageForProbe == "record" && settings.SettingsLastPage != "record", "W1 换到录制页：换页时不写 settingsLastPage");

        // W2：挪、拉大小，关窗时记下；再打开留在原处
        var scale = Windows.Win32.PInvoke.GetDpiForWindow((Windows.Win32.Foundation.HWND)WinRT.Interop.WindowNative.GetWindowHandle(window)) / 96.0;
        var area = DisplayArea.GetFromWindowId(window.AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        var wanted = new Windows.Graphics.RectInt32(area.X + 37, area.Y + 23, (int)(860 * scale), (int)(620 * scale));
        window.AppWindow.MoveAndResize(wanted);
        await Task.Delay(300);
        window.CloseForProbe();
        await Task.Delay(300);
        check(settings.SettingsLastPage == "record" && SavedText().Contains("\"settingsLastPage\": \"record\"", StringComparison.Ordinal),
            "W1 关窗：settings.json 记下 settingsLastPage = record");
        var bounds = settings.SettingsWindowBounds;
        check(bounds is [var x, var y, var w, var h] && x == wanted.X && y == wanted.Y && w == wanted.Width && h == wanted.Height &&
              SavedText().Contains("settingsWindowBounds", StringComparison.Ordinal),
            $"W2 挪到 ({wanted.X}, {wanted.Y})、拉成 {wanted.Width} × {wanted.Height} 后关窗：记下了 {(bounds is null ? "null" : string.Join(",", bounds))}");
        window = await ShowAsync(shell, null);
        check(window.AppWindow.Position.X == wanted.X && window.AppWindow.Position.Y == wanted.Y,
            $"W2 再打开留在原处（{window.AppWindow.Position.X}, {window.AppWindow.Position.Y}），没挪回正中");
        window.AppWindow.Resize(new Windows.Graphics.SizeInt32(200, 150));
        await Task.Delay(300);
        var small = window.AppWindow.Size;
        check(small.Width >= (int)(700 * scale) - 2 && small.Height >= (int)(460 * scale) - 2,
            $"W2 拉到 200 × 150：停在最小 {small.Width} × {small.Height}（缩放 {scale:0.##}，最小 700 × 460）");
        window.AppWindow.MoveAndResize(wanted);
        await Task.Delay(300);

        // W4–W6：搜索停在哪页
        foreach (var (query, expected, why) in new[]
                 {
                     ("录", "record", "页名里有「录」的录制（通用、快捷键也对上）"),
                     ("唤醒", "plugins", "没添加的插件的词算插件页，那里有它一行"),
                     ("打开主界面", "hotkeys", "快捷键页带全部动作名"),
                     ("引导", "about", "关于页有「欢迎」「引导」"),
                     ("快捷键", "hotkeys", "页名等于搜的字"),
                 })
        {
            window.SearchForProbe(query);
            await Task.Delay(150);
            check(window.CurrentPageForProbe == expected, $"W4–W6 搜「{query}」停在 {window.CurrentPageForProbe}（要 {expected}：{why}）");
        }

        // W7：从别处跳到一页，旧搜索词把它筛掉了：清掉
        window.SearchForProbe("剪贴板");
        await Task.Delay(150);
        window = await ShowAsync(shell, "about");
        check(window.CurrentPageForProbe == "about" && window.SearchTextForProbe.Length == 0,
            $"W7 搜着「剪贴板」从托盘打开关于页：停在 {window.CurrentPageForProbe}，搜索框「{window.SearchTextForProbe}」");

        // W8：跳到收起的组里的页
        settings.SettingsCollapsedGroups = new List<string> { "截图与录制" };
        SettingsService.Save();
        window = await ShowAsync(shell, "screenshot");
        check(settings.SettingsCollapsedGroups?.Contains("截图与录制") != true,
            "W8 收起「截图与录制」后跳到截图页：那组展开并记住");

        // W3：子页回上一层
        window = await ShowAsync(shell, "general");
        window.OpenFeaturesPageForProbe();
        await Task.Delay(150);
        var inFeatures = window.SubpageForProbe == "features";
        var back = window.GoBackForProbe();
        check(inFeatures && back && window.SubpageForProbe is null && window.CurrentPageForProbe == "general",
            "W3 通用 › 功能 回上一层：回到通用");
        check(!window.GoBackForProbe(), "W3 不在子页时回上一层什么都不做");
        if (TranslateServiceStore.Instance?.Services.FirstOrDefault() is { } service)
        {
            window = await ShowAsync(shell, "translate");
            window.OpenServiceDetailForProbe(service.Id);
            await Task.Delay(150);
            // PLAN-v53：服务列表收进「翻译服务」子页，详情再深一层
            var inDetail = window.SubpageForProbe == "service:" + service.Id;
            var toList = window.GoBackForProbe() && window.SubpageForProbe == "translate:services";
            check(inDetail && toList && window.GoBackForProbe() && window.SubpageForProbe is null && window.CurrentPageForProbe == "translate",
                "W3 翻译服务详情 → 翻译服务 → 翻译，一层一层退");
        }
        else
        {
            report.Append("- 没有翻译服务，详情回上一层没测\n");
        }

        window = await ShowAsync(shell, "launcher");
        window.OpenLauncherSubpageForProbe("script-guide");
        await Task.Delay(150);
        var guide = window.SubpageForProbe == "launcher:script-guide";
        window.GoBackForProbe();
        var scripts = window.SubpageForProbe == "launcher:scripts";
        window.GoBackForProbe();
        check(guide && scripts && window.SubpageForProbe is null && window.CurrentPageForProbe == "launcher",
            "W3 怎么写脚本 → 脚本命令 → 启动器，一层一层退");

        // W9：开着对话框时不换页
        window = await ShowAsync(shell, "general");
        var dialog = window.OpenDialogForProbe();
        await Task.Delay(400);
        window = await ShowAsync(shell, "about");
        check(window.CurrentPageForProbe == "general", $"W9 开着对话框时从托盘打开关于页：留在 {window.CurrentPageForProbe}");
        dialog.Hide();
        await Task.Delay(300);

        // 给 b：停在录制页、关窗记下位置
        window = await ShowAsync(shell, "record");
        window.CloseForProbe();
        await Task.Delay(300);
        report.Append($"\n给角色 b：最后的页 {settings.SettingsLastPage}，位置 {string.Join(",", settings.SettingsWindowBounds ?? new List<int>())}\n");
    }

    private static void Invoke(Button? button)
    {
        if (button is null)
        {
            return;
        }

        var peer = Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.FromElement(button)
                   ?? Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.CreatePeerForElement(button);
        if (peer?.GetPattern(Microsoft.UI.Xaml.Automation.Peers.PatternInterface.Invoke) is Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider invoke)
        {
            invoke.Invoke();
        }
    }

    private static string BoxText(Button? box) => box?.Content switch
    {
        TextBlock text => text.Text,
        Microsoft.UI.Xaml.Controls.Panel panel => "键帽:" + panel.Children.Count,
        _ => string.Empty,
    };

    private static async Task RunHotKeysAsync(ShellRuntime shell, Action<bool, string> check)
    {
        var settings = SettingsService.Current;
        var launcher = HotKeyActions.Launcher;
        // 默认键多半被这台电脑上正在用的那份 Kitty Tools 占着（注册不上）：给「截图历史」一个没人用的组合，保证停 / 恢复看得出来
        SettingsDefaults.SetBinding(settings, HotKeyActions.ShotHistory, new HotKeyBinding(0x7A, HotKeyModifiers.Control | HotKeyModifiers.Alt | HotKeyModifiers.Shift));
        SettingsService.Save();
        shell.HotKeys.RegisterAll(settings);
        var window = await ShowAsync(shell, "hotkeys");
        var before = shell.HotKeys.RegisteredCountForProbe;
        var original = SettingsDefaults.BindingFor(settings, launcher);
        check(before > 0, $"开始前注册着 {before} 个全局热键");

        // H1 H5 H6：点录制框开始录
        Invoke(window.RecorderForProbe(launcher));
        await Task.Delay(200);
        check(window.RecordingForProbe == launcher && shell.HotKeys.HeldForProbe && shell.HotKeys.RegisteredCountForProbe == 0,
            $"H1 点了启动器的录制框：在录、全局热键全停（注册着 {shell.HotKeys.RegisteredCountForProbe} 个）");
        check(BoxText(window.RecorderForProbe(launcher)) == "按下快捷键…", $"H5 录着时框里「{BoxText(window.RecorderForProbe(launcher))}」");
        check(window.ClearButtonForProbe(launcher)?.Visibility == Microsoft.UI.Xaml.Visibility.Visible, "H6 录着时 ⓧ 在");

        // H3：撞键
        window.RecordKeyForProbe(launcher, 'C', HotKeyModifiers.Alt);
        await Task.Delay(150);
        check(window.RecordingForProbe == launcher && window.RowMessageForProbe(launcher) == "和「剪贴板历史」重复" &&
              SettingsDefaults.BindingFor(settings, launcher) == original,
            $"H3 录 Alt+C：「{window.RowMessageForProbe(launcher)}」，接着录、键没变");
        var recordWasOn = Features.IsOn(Feature.Recording);
        Features.Set(Feature.Recording, false);
        window.RecordKeyForProbe(launcher, 'R', HotKeyModifiers.Alt);
        await Task.Delay(150);
        check(window.RowMessageForProbe(launcher) == $"和「录屏」重复（{Features.Title(Feature.Recording)}已关闭）",
            $"H3 录制关着时录 Alt+R：「{window.RowMessageForProbe(launcher)}」");
        Features.Set(Feature.Recording, recordWasOn);
        var commands = settings.LauncherCommandHotKeys;
        var kill = LauncherCommandKeys.Rows.FirstOrDefault()?.Id;
        if (kill is not null)
        {
            settings.LauncherCommandHotKeys = new Dictionary<string, string> { [kill] = "Ctrl+Alt+J" };
            window.RecordKeyForProbe(launcher, 'J', HotKeyModifiers.Control | HotKeyModifiers.Alt);
            await Task.Delay(150);
            check(window.RowMessageForProbe(launcher).StartsWith("和启动器命令「", StringComparison.Ordinal),
                $"H3 和启动器命令撞：「{window.RowMessageForProbe(launcher)}」");
            settings.LauncherCommandHotKeys = commands;
        }

        // H6：录着时点 ⓧ = 取消
        Invoke(window.ClearButtonForProbe(launcher));
        await Task.Delay(300);
        check(window.RecordingForProbe is null && SettingsDefaults.BindingFor(settings, launcher) == original &&
              !shell.HotKeys.HeldForProbe && shell.HotKeys.RegisteredCountForProbe == before,
            $"H6 录着时点 ⓧ：取消了、键没变，热键注册回来 {shell.HotKeys.RegisteredCountForProbe} 个");

        // H1 H9：录上一个新组合
        Invoke(window.RecorderForProbe(launcher));
        await Task.Delay(200);
        window.RecordKeyForProbe(launcher, 'K', HotKeyModifiers.Control | HotKeyModifiers.Alt);
        await Task.Delay(400);
        var saved = SettingsDefaults.BindingFor(settings, launcher);
        var box = window.RecorderForProbe(launcher);
        check(window.RecordingForProbe is null && saved == new HotKeyBinding('K', HotKeyModifiers.Control | HotKeyModifiers.Alt) &&
              !shell.HotKeys.HeldForProbe && shell.HotKeys.RegisteredCountForProbe > 0,
            $"H1 录上 Ctrl+Alt+K：存了、停录、热键注册回来 {shell.HotKeys.RegisteredCountForProbe} 个");
        check(box is not null && box.FocusState != Microsoft.UI.Xaml.FocusState.Unfocused,
            $"H9 录完整页重建后焦点在启动器的录制框上（{box?.FocusState}）");
        check(box?.ContextFlyout is MenuFlyout menu && menu.Items.OfType<MenuFlyoutItem>().Select(item => item.Text).SequenceEqual(new[] { "恢复默认", "清除" }),
            "H7 右键菜单：恢复默认、清除");
        window.RestoreHotKeyForProbe(launcher);
        await Task.Delay(300);
        check(SettingsDefaults.BindingFor(settings, launcher) == original, "右键「恢复默认」换回默认键");

        // H8：Delete 清除；H5 没键时的占位
        Invoke(window.RecorderForProbe(launcher));
        await Task.Delay(200);
        window.RecordKeyForProbe(launcher, HotKeyRules.VkDelete, HotKeyModifiers.None);
        await Task.Delay(400);
        check(SettingsDefaults.BindingFor(settings, launcher).VirtualKey == 0 && window.RecordingForProbe is null,
            "H8 录着时按 Delete：清除了、停录");
        check(BoxText(window.RecorderForProbe(launcher)) == "按下快捷键" &&
              window.ClearButtonForProbe(launcher)?.Visibility == Microsoft.UI.Xaml.Visibility.Collapsed,
            $"H5 H6 没键时框里「{BoxText(window.RecorderForProbe(launcher))}」、ⓧ 不出");
        window.RestoreHotKeyForProbe(launcher);
        await Task.Delay(300);

        // H2：设置窗失去前台就停
        Invoke(window.RecorderForProbe(launcher));
        await Task.Delay(200);
        var other = new Microsoft.UI.Xaml.Window { Title = "settings-probe" };
        other.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(40, 40, 320, 200));
        other.Activate();
        await Task.Delay(600);
        check(window.RecordingForProbe is null && !shell.HotKeys.HeldForProbe && shell.HotKeys.RegisteredCountForProbe == before,
            $"H2 录着时别的窗口到前台：停录，热键注册回来 {shell.HotKeys.RegisteredCountForProbe} 个");
        other.Close();
        await Task.Delay(200);
        check(SettingsDefaults.BindingFor(settings, launcher) == original, "最后启动器的键还是默认");
    }

    /// <summary>页里读屏名字是 title（或「title，说明」）的那个元素（卡、按钮）。</summary>
    private static T? Find<T>(Microsoft.UI.Xaml.DependencyObject root, string title) where T : Microsoft.UI.Xaml.FrameworkElement
    {
        if (root is T element && Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(element) is var name &&
            (name == title || name.StartsWith(title + "，", StringComparison.Ordinal)))
        {
            return element;
        }

        for (var index = 0; index < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root); index++)
        {
            if (Find<T>(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(root, index), title) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private static async Task RunListsAsync(ShellRuntime shell, Action<bool, string> check)
    {
        var settings = SettingsService.Current;
        Features.Set(Feature.StatusScreen, true);
        Features.Set(Feature.Notes, true);
        var window = await ShowAsync(shell, "statusScreen");
        const string statuses = "状态（拖动排序）";
        var before = StatusScreenHost.Presets.Select(preset => preset.Id).ToList();
        check(window.ListForProbe(statuses) is { } list && list.Items.Count == before.Count && before.Count >= 3,
            $"L1 状态是一个能拖的列表（{before.Count} 行）");
        var moved = window.ListKeyForProbe(statuses, 1, Windows.System.VirtualKey.Up, alt: true);
        await Task.Delay(500);
        var after = StatusScreenHost.Presets.Select(preset => preset.Id).ToList();
        var first = window.ListForProbe(statuses)?.Items[0] as ListViewItem;
        check(moved && after.Count == before.Count && after[0] == before[1] && after[1] == before[0],
            "L1 第二行按 Alt + ↑：挪到第一行");
        check(first?.FocusState is not (null or Microsoft.UI.Xaml.FocusState.Unfocused), $"L1 挪完焦点在新的第一行上（{first?.FocusState}）");
        var deleted = window.ListKeyForProbe(statuses, 2, Windows.System.VirtualKey.Delete, alt: false);
        await Task.Delay(400);
        check(deleted && StatusScreenHost.Presets.Count == before.Count - 1 && StatusScreenHost.Presets.All(preset => preset.Id != after[2]),
            "L1 自带的、没改过的状态按 Delete：直接删了（不问）");
        var firstStatus = StatusScreenHost.Presets[0].Id;
        var opened = window.ListKeyForProbe(statuses, 0, Windows.System.VirtualKey.Enter, alt: false);
        await Task.Delay(500);
        check(opened && window.DetailForProbe == ("statusScreen", firstStatus), "L1 第一行按 Enter：推进那一个的详情页（E1）");

        // PLAN-v23 E1：详情页改了就存；标题空着时存的留原来的、页头橙字；Alt + ← 回列表
        if (window.DetailTextBoxForProbe("标题") is { } statusTitle)
        {
            var original = StatusScreenHost.Presets[0].Title;
            statusTitle.Text = "探针改的标题";
            await Task.Delay(700);
            check(StatusScreenHost.Presets[0].Title == "探针改的标题", "E1 状态详情：改了标题停手就存（不用点保存）");
            statusTitle.Text = string.Empty;
            await Task.Delay(700);
            check(StatusScreenHost.Presets[0].Title == "探针改的标题" && window.DetailStatusForProbe?.StartsWith("标题空着", StringComparison.Ordinal) == true,
                "E1 状态详情：标题清空时存的留原来的、页头写「标题空着…」");
            statusTitle.Text = original;
            await Task.Delay(700);
        }
        else
        {
            check(false, "E1 状态详情：找不到「标题」框");
        }

        window.GoBackForProbe();
        await Task.Delay(300);
        check(window.DetailForProbe is null && window.ListForProbe(statuses) is not null, "E1 Alt + ←：从详情回到状态列表");
        check(!window.ListKeyForProbe(statuses, 0, Windows.System.VirtualKey.Up, alt: true), "L1 第一行按 Alt + ↑：什么都不做（上移是灰的）");

        if (TranslateServiceStore.Instance is { Services.Count: >= 2 } store)
        {
            window = await ShowAsync(shell, "translate");
            window.OpenSubpageForMotion("translate", "services");
            await Task.Delay(300);
            var services = store.Services.Select(service => service.Id).ToList();
            window.ListKeyForProbe("翻译服务（拖动排序）", 0, Windows.System.VirtualKey.Down, alt: true);
            await Task.Delay(400);
            check(store.Services[0].Id == services[1] && store.Services[1].Id == services[0], "L1 翻译服务第一行按 Alt + ↓：挪到第二");
            window.ListKeyForProbe("翻译服务（拖动排序）", 1, Windows.System.VirtualKey.Up, alt: true);
            await Task.Delay(400);
            check(store.Services[0].Id == services[0], "L1 再按 Alt + ↑ 挪回去");
        }

        // L3 快门声
        settings.ScreenshotShutterSound = false;
        SettingsService.Save();
        window = await ShowAsync(shell, "screenshot");
        window.RebuildPageForProbe();
        await Task.Delay(300);
        check(Find<Button>(window.ContentForProbe, "试听快门声") is { IsEnabled: false }, "L3 快门声关着：「试听」是灰的");
        settings.ScreenshotShutterSound = true;
        SettingsService.Save();
        window.RebuildPageForProbe();
        await Task.Delay(300);
        check(Find<Button>(window.ContentForProbe, "试听快门声") is { IsEnabled: true }, "L3 快门声开着：「试听」能点");
        // L4 截图历史（子页里）
        settings.ShotHistory = false;
        SettingsService.Save();
        window.OpenSubpageForMotion("screenshot", "history");
        await Task.Delay(300);
        check(Find<Border>(window.ContentForProbe, "保留") is null or { Visibility: Microsoft.UI.Xaml.Visibility.Collapsed } &&
              Find<Border>(window.ContentForProbe, "最多占用") is null or { Visibility: Microsoft.UI.Xaml.Visibility.Collapsed },
            "L4 截图历史关着：「保留」「最多占用」不显示");
        settings.ShotHistory = true;
        SettingsService.Save();
        window.RebuildPageForProbe();
        await Task.Delay(300);
        check(Find<Border>(window.ContentForProbe, "保留") is { Visibility: Microsoft.UI.Xaml.Visibility.Visible }, "L4 截图历史开着：两行回来");

        // L5 便签边缘
        settings.NotesDeckEnabled = true;
        settings.NotesDeckAlwaysFanned = true;
        settings.NotesDeckOpensOnHover = false;
        // 「悬停预览」是删掉了的选项：没改过的人页面上没有它（PLAN-v53）
        settings.NotesDeckPreview = true;
        SettingsService.Save();
        window = await ShowAsync(shell, "notes");
        window.OpenSubpageForMotion("notes", "deck");
        await Task.Delay(300);
        check(Find<Border>(window.ContentForProbe, "不显示药丸") is not null && Find<Border>(window.ContentForProbe, "悬停预览") is null, "D1 「悬停预览」没改过：页面上没有这一行");
        settings.NotesDeckPreview = false;
        SettingsService.Save();
        window.RebuildPageForProbe();
        await Task.Delay(300);
        check(Find<Border>(window.ContentForProbe, "不显示药丸") is { } pill && SettingsUi.IsOff(pill) &&
              Find<Border>(window.ContentForProbe, "悬停预览") is { } preview && !SettingsUi.IsOff(preview),
            "L5 「一直展开」开着：「不显示药丸」灰、改过的「悬停预览」列出来、能拨");
        settings.NotesDeckAlwaysFanned = false;
        settings.NotesDeckOpensOnHover = true;
        SettingsService.Save();
        window.RebuildPageForProbe();
        await Task.Delay(300);
        check(Find<Border>(window.ContentForProbe, "不显示药丸") is { } shownPill && !SettingsUi.IsOff(shownPill) &&
              Find<Border>(window.ContentForProbe, "悬停预览") is { } offPreview && SettingsUi.IsOff(offPreview),
            "L5 「悬停即打开」开着：「悬停预览」灰、「不显示药丸」能拨");

        // REVIEW R100：建好了能从外面直接打开那一条的编辑框；满 50 条不加
        var reminder = new Reminder
        {
            Id = Guid.NewGuid().ToString().ToUpperInvariant(), Title = "探针提醒",
            Schedule = new ReminderSchedule { Kind = ReminderSchedule.Once, Date = ReminderTime.FromUtc(DateTime.UtcNow.AddHours(3)) },
        };
        var added = ReminderCenter.AddAndAnnounce(reminder);
        check(added && Reminders.Load(settings.Reminders).Any(item => item.Id == reminder.Id), "R100 AddAndAnnounce：加上了");
        shell.OpenReminder(reminder.Id);
        await Task.Delay(800);
        window = shell.SettingsWindowForProbe!;
        check(window.DetailForProbe == ("reminders", reminder.Id), "R100 OpenReminder：打开 设置 › 提醒 并推进那一条的详情页（E1）");
        window.CloseDetailForProbe();
        await Task.Delay(300);
        var full = Reminders.Load(settings.Reminders);
        while (full.Count < Reminders.MaxCount)
        {
            full.Add(new Reminder { Id = Guid.NewGuid().ToString().ToUpperInvariant(), Title = $"填满 {full.Count}", Schedule = reminder.Schedule, IsOn = false });
        }

        settings.Reminders = full;
        SettingsService.Save();
        var extra = new Reminder { Id = Guid.NewGuid().ToString().ToUpperInvariant(), Title = "第 51 条", Schedule = reminder.Schedule };
        check(!ReminderCenter.AddAndAnnounce(extra) && Reminders.Load(settings.Reminders).Count == Reminders.MaxCount, "R100 满 50 条：说满了、不加");
    }

    private static void RunExport(Action<bool, string> check, StringBuilder report, string directory)
    {
        var settings = SettingsService.Current;

        // 快捷键：截图改成 Ctrl+Alt+A（issue #29 放开的那种），截图时的键改一个、清一个
        var shot = settings.HotKeys.FirstOrDefault(hotkey => hotkey.Action == HotKeyActions.Screenshot);
        check(shot is not null && HotKeyRules.Validate('A', HotKeyModifiers.Control | HotKeyModifiers.Alt).Ok, "截图键能设成 Ctrl+Alt+A");
        if (shot is not null)
        {
            shot.VirtualKey = 'A';
            shot.Modifiers = (uint)(HotKeyModifiers.Control | HotKeyModifiers.Alt);
        }

        settings.ScreenshotKeys = new Dictionary<string, string> { ["pin"] = "Ctrl+P", ["record"] = string.Empty };

        // 网页搜索：默认几个 + 一个带关键词的 + 一个快捷链接（没有 {query}），兜底开关各不一样
        var engines = WebSearch.Defaults().ToList();
        engines.Add(new SearchEngine { Id = "custom-mdn", Name = "MDN", Keyword = "mdn", UrlTemplate = "https://developer.mozilla.org/search?q={query}", Fallback = true });
        engines.Add(new SearchEngine { Id = "custom-inbox", Name = "收件箱", Keyword = "mail", UrlTemplate = "https://mail.example.com/inbox", Fallback = false });
        settings.LauncherSearchEngines = engines;

        // 状态：自带三个 + 自己加的一个（新表情、透出、自动结束）
        var presets = StatusPresets.BuiltIn().ToList();
        presets.Add(new StatusPreset
        {
            Id = "WIN-MEETING", Title = "开会中", Detail = "一小时后回来", Symbol = "party-popper", Style = StatusPresets.Dim,
            Power = StatusPresets.DisplayOn, AutoEndMinutes = 60,
        });
        settings.StatusScreenPresets = presets;

        // 提醒：工作日的轻提示、一次性的进状态屏
        settings.Reminders = new List<Reminder>
        {
            new()
            {
                Id = "WIN-R1", Title = "喝水", Detail = "起来走走", Symbol = "droplet",
                Schedule = new ReminderSchedule { Kind = ReminderSchedule.Interval, Time = 9 * 60, Until = 18 * 60, Every = 45, Days = ReminderSchedule.Workdays.ToList() },
            },
            new()
            {
                Id = "WIN-R2", Title = "周会", Symbol = "office-worker", Alert = Reminder.Status, StatusID = "WIN-MEETING",
                Schedule = new ReminderSchedule { Kind = ReminderSchedule.Weekly, Time = 14 * 60 + 30, Days = new List<int> { 2 } },
            },
        };
        SettingsService.Save();

        // 翻译服务：加一个关着的 DeepL、一个开着的谷歌
        if (TranslateServiceStore.Instance is { } services)
        {
            services.AddBuiltin(TranslateKinds.Google).Enabled = true;
            services.AddBuiltin(TranslateKinds.DeepL).Enabled = false;
            services.Save();
        }

        // 片段（带分组和备注）、一条收藏的普通文字
        if (ClipboardService.Instance?.Store is { } clips)
        {
            clips.AdoptTextClips(new List<(string Text, bool Favorite, DateTimeOffset? CopiedAt)>
            {
                ("https://github.com/YyAdnBug/kitty-tools", true, DateTimeOffset.UtcNow.AddHours(-2)),
            });
            var group = clips.CreateGroup("回复模板");
            if (clips.AddSnippet("你好 {cursor}，收到，我看一下。", "客气的回复") is { } snippet && group is not null)
            {
                clips.MoveToGroup(snippet.Id, group.Id);
            }

            clips.AddSnippet("今天是 {date}", null);
        }

        // 生词：两条收藏、一条没收藏（不该导出）
        if (TranslationHistory.Instance is { } history)
        {
            var now = DateTimeOffset.Now;
            history.InsertForProbe("serendipity", "zh-Hans", "意外发现珍宝的运气；机缘巧合", "智谱 GLM（免费）", now.AddDays(-2), true);
            history.InsertForProbe("ephemeral", "zh-Hans", "短暂的；转瞬即逝的", "谷歌翻译", now.AddHours(-3), true);
            history.InsertForProbe("Hello, world", "zh-Hans", "你好，世界", "谷歌翻译", now.AddMinutes(-5), false);
        }

        // 便签：任务五种状态、Markdown、文字颜色、固定、纸色
        if (NoteStore.Instance is { } notes)
        {
            var first = notes.Create("# 周末\n☐ 买菜\n◧ 打扫房间\n▣ 交水电费\n☑ 洗车\n☒ 看电影", "周末要做的");
            notes.SetColor(first.Id, 3);
            notes.SetPinned(first.Id, true);
            var second = notes.Create("**结论**：下周一上线\n- 前端改两处\n[重点]{red}：先同步给测试\n```\ngit log --oneline -5\n```", "会议纪要");
            notes.SetColor(second.Id, 5);
            notes.Create("没有标题的一条", string.Empty);
            notes.Flush();
        }

        var all = Enum.GetValues<ArchiveSection>();
        var archive = ArchiveService.Build(all);
        var path = Path.Combine(directory, "windows-archive.json");
        check(ArchiveService.WriteFile(path, archive) == path, $"写出 {path}");
        var text = File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        var problems = ArchiveMacCheck.Problems(text);
        check(problems.Count == 0, $"按 mac 的必填字段查：{(problems.Count == 0 ? "没问题" : string.Join(" / ", problems))}");
        check(archive.TranslateServices?.Any(service => service.Id == TranslateKinds.DeepL && service.IsEnabled == false) == true, "关着的 DeepL 在里面");
        check(archive.SearchEngines?.Any(engine => engine.Id == "custom-inbox") == true, "快捷链接在里面");
        check(archive.Clips?.Count(clip => clip.Snippet == true) == 2 && archive.ClipGroups?.Contains("回复模板") == true, "两条片段和分组在里面");
        check(archive.Vocabulary?.Count == 2, $"生词 {archive.Vocabulary?.Count ?? 0} 条（要 2）");
        check(archive.Notes?.Count == 4, $"便签 {archive.Notes?.Count ?? 0} 条（要 4：配的 3 条 + 新档自己建的欢迎便签）");
        check(text.Contains("Ctrl+Alt+A", StringComparison.Ordinal) && text.Contains("WIN-MEETING", StringComparison.Ordinal) &&
              text.Contains("WIN-R2", StringComparison.Ordinal), "截图键、自己加的状态、提醒都写进去了");
        report.Append($"- 文件 {text.Length} 字\n");
    }

    private static void RunArchive(Action<bool, string> check, StringBuilder report)
    {
        var settings = SettingsService.Current;
        var all = Enum.GetValues<ArchiveSection>();
        var text = ArchiveService.Encode(ArchiveService.Build(all));
        var problems = ArchiveMacCheck.Problems(text);
        check(problems.Count == 0, $"R80 真的 Build（七类）写出去 mac 读得了（{text.Length} 字）：{(problems.Count == 0 ? "没问题" : string.Join(" / ", problems))}");
        check(!text.Contains("\\u", StringComparison.Ordinal) && text.Contains("智谱", StringComparison.Ordinal), "R85 中文原样写、不转义");
        var theme = settings.Theme;
        var archive = ArchiveService.Decode(text);
        var (_, error) = archive is null ? (null, "读不出") : ArchiveService.Apply(archive, null);
        check(error is null && archive!.AppliesWindowsSettings && settings.Theme == theme, $"读回来再导一遍：{error ?? "没出错"}");

        // R84：原来导出没带的那些（快门声、帧率、便签字号、翻译浮窗位置……）跟着同步那张表走
        settings.ScreenshotShutterSound = false;
        settings.RecordFps = 60;
        settings.NotesFontSize = 17;
        settings.TranslateWindowPosition = PanelPositions.Mouse;
        SettingsService.Save();
        var exported = ArchiveService.Encode(ArchiveService.Build(new[] { ArchiveSection.Preferences }));
        settings.ScreenshotShutterSound = true;
        settings.RecordFps = 30;
        settings.NotesFontSize = 13;
        settings.TranslateWindowPosition = PanelPositions.Top;
        SettingsService.Save();
        var (_, again) = ArchiveService.Decode(exported) is { } back ? ArchiveService.Apply(back, null) : (null, "读不出");
        check(again is null && !settings.ScreenshotShutterSound && settings.RecordFps == 60 && settings.NotesFontSize == 17 &&
              settings.TranslateWindowPosition == PanelPositions.Mouse && exported.Contains("\"pref:", StringComparison.Ordinal),
            $"R84 导出带上同步表里的设置、导回来都回来了（快门声 {settings.ScreenshotShutterSound}、帧率 {settings.RecordFps}、" +
            $"便签字号 {settings.NotesFontSize}、浮窗位置 {settings.TranslateWindowPosition}）");

        if (Environment.GetEnvironmentVariable("KITTY_SETTINGS_PROBE_MAC") is not { Length: > 0 } macPath || !File.Exists(macPath))
        {
            report.Append("- 没给 KITTY_SETTINGS_PROBE_MAC，mac 的文件没导\n");
            return;
        }

        var hotkeysBefore = string.Join(",", settings.HotKeys.Select(hotkey => $"{hotkey.Action}={hotkey.VirtualKey}:{hotkey.Modifiers}"));
        var mac = ArchiveService.Decode(File.ReadAllText(macPath));
        check(mac is not null && !mac.AppliesWindowsSettings && mac.MacLists is not null, "R81 mac 的文件（对象形式的快捷键）读得进来");
        if (mac is null)
        {
            return;
        }

        var (outcome, macError) = ArchiveService.Apply(mac, null);
        check(macError is null, $"导 mac 的文件：{macError ?? "没出错"}（新增服务 {outcome.ServicesAdded}、搜索 {outcome.EnginesAdded}、片段 {outcome.ClipsAdded}、便签 {outcome.NotesAdded}）");
        check(StatusScreenHost.Presets.Any(preset => preset.Id == "meeting" && preset.Title == "开会中"), "R82 mac 的状态「开会中」并进来了");
        check(settings.Reminders?.Any(reminder => reminder.Id == "MAC-R1") == true, "R82 mac 的提醒并进来了");
        check(TranslateServiceStore.Instance?.Find("deepl") is { Enabled: false }, "R82 mac 上关着的 DeepL 导进来还关着");
        var engines = settings.LauncherSearchEngines ?? new List<KittyTools.Core.SearchEngine>();
        check(engines.FirstOrDefault(engine => engine.Id == "custom-mail") is { UrlTemplate: "https://mail.example.com/inbox", Fallback: false } &&
              engines.FirstOrDefault(engine => engine.Id == "google") is { Fallback: true },
            "R82 快捷链接（没有 {query}）导进来了，兜底开关照文件");
        check(settings.Theme == theme, "mac 的 appearance 不碰 Windows 的外观");
        check(hotkeysBefore == string.Join(",", settings.HotKeys.Select(hotkey => $"{hotkey.Action}={hotkey.VirtualKey}:{hotkey.Modifiers}")),
            "mac 的快捷键不碰 Windows 的快捷键");
    }

    private static async Task RunSecondAsync(ShellRuntime shell, Action<bool, string> check)
    {
        var settings = SettingsService.Current;
        var bounds = settings.SettingsWindowBounds;
        var window = await ShowAsync(shell, null);
        check(window.CurrentPageForProbe == "record", $"W1 重启后打开设置：停在 {window.CurrentPageForProbe}（要 record）");
        var position = window.AppWindow.Position;
        var size = window.AppWindow.Size;
        check(bounds is [var x, var y, var w, var h] && position.X == x && position.Y == y && size.Width == w && size.Height == h,
            $"W2 重启后打开：({position.X}, {position.Y}) {size.Width} × {size.Height}，记的是 {(bounds is null ? "null" : string.Join(",", bounds))}");
    }
}
