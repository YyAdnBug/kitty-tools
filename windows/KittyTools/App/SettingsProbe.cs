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
// - i：「导入设置与数据」那个对话框（HANDTEST 4171–4176）：组一份带加密密钥的文件，在真的对话框上勾、输密码、点「导入」——
//   橙字、地址、各块跟着勾选收放，密码空着 / 输错 / 存不下备份 / 输对各一遍，备份只多一份；密钥是测试档凭据里的假值，跑完删掉。
// - n：便签这次用不了时只导便签（HANDTEST 4178）：起之前把测试档的 notes.sqlite3 换成打不开的文件，头 12 秒里在「便签的数据打不开」
//   上选「这次先不用便签」；KITTY_SETTINGS_PROBE_MAC 给一份带便签的导出文件。
// - j：HANDTEST 4145–4148、4179、4183：每周最后一天按不掉、推进「命令和别名」和打字不写 settings.json、搜索结果的色块和描边、
//   ⓘ 的说法跟着「自动复制译文」、新建脚本的关键词只取第一个词、动画表情浮层停在哪一段。
// - s：表单画在哪就点得到哪（2026-12-28 用户报「打开高级弹窗就卡死」）：设置窗在前台、走滑入动画，每一页的「高级…」和欢迎引导各开一次，
//   照画面上的位置点「完成」、点左沿都要点得到；收起后那一层不再挡着页面。会把设置窗带到前台约 20 秒。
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
            else if (role == "i")
            {
                await RunImportAsync(shell, Check);
            }
            else if (role == "n")
            {
                await RunNotesSkippedAsync(shell, Check);
            }
            else if (role == "j")
            {
                await RunLeftoversAsync(shell, Check, directory);
            }
            else if (role == "s")
            {
                await RunSheetsAsync(shell, Check, directory);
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

    private static async Task RunSheetsAsync(ShellRuntime shell, Action<bool, string> check, string directory)
    {
        var window = await ShowAsync(shell, "general");
        check(!Motion.Reduced, "系统开着动画效果（关着时不滑，这一份查不出来）");
        foreach (var page in SettingsWindow.PlacesForProbe().Where(place => place.Sub == SettingsIndex.Advanced).Select(place => place.Page).ToList())
        {
            window = await ShowAsync(shell, page);
            window.OpenSubpageForMotion(page, SettingsIndex.Advanced);
            await Task.Delay(900);
            Report($"{page} · 高级", window.SheetForProbe());
            if (page == "clipboard")
            {
                await WindowShot.SaveAsync(WinRT.Interop.WindowNative.GetWindowHandle(window), Path.Combine(directory, "sheet-clipboard.png"));
            }

            window.OpenSubpageForMotion(page, null);
            await Task.Delay(700);
            check(window.SheetForProbe() is null && !window.SheetBlocksForProbe, $"{page} · 高级 收起后不再挡着页面");
        }

        window.OpenOnboardingForProbe();
        await Task.Delay(900);
        Report("欢迎引导", window.SheetForProbe());
        window.CloseOnboardingForProbe();
        await Task.Delay(700);
        check(window.SheetForProbe() is null && !window.SheetBlocksForProbe, "欢迎引导 收起后不再挡着页面");

        void Report(string name, (bool Button, bool Edge)? sheet)
            => check(
                sheet is { Button: true, Edge: true },
                sheet is { } seen
                    ? $"{name}：照画面点最后那颗按钮{(seen.Button ? "点得到" : "点不到")}、点左沿{(seen.Edge ? "点得到" : "点不到")}"
                    : $"{name}：表单没开出来");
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
            check(window.RowMessageForProbe(launcher).StartsWith("和启动器里的「", StringComparison.Ordinal),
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

        // R462：和「截图历史」撞，点「改给这个」：它的清掉、存成启动器的；完了两边放回去
        var history = new HotKeyBinding(0x7A, HotKeyModifiers.Control | HotKeyModifiers.Alt | HotKeyModifiers.Shift);
        Invoke(window.RecorderForProbe(launcher));
        await Task.Delay(200);
        window.RecordKeyForProbe(launcher, history.VirtualKey, history.Modifiers);
        await Task.Delay(150);
        var take = window.ReassignForProbe(launcher);
        check(take is not null, $"R462 撞了键有「改给这个」：「{window.RowMessageForProbe(launcher)}」");
        take?.Invoke();
        await Task.Delay(400);
        check(SettingsDefaults.BindingFor(settings, launcher) == history && window.RecordingForProbe is null &&
              SettingsDefaults.BindingFor(settings, HotKeyActions.ShotHistory).VirtualKey == 0,
            "R462 点了「改给这个」：启动器拿到这个组合、截图历史清掉、停录");
        window.RestoreHotKeyForProbe(launcher);
        SettingsDefaults.SetBinding(settings, HotKeyActions.ShotHistory, history);
        SettingsService.Save();
        shell.HotKeys.RegisterAll(settings);
        await Task.Delay(300);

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
        check(Find<Border>(window.ContentForProbe, "悬停预览") is null, "D1 「悬停预览」没改过：页面上没有这一行");
        settings.NotesDeckPreview = false;
        SettingsService.Save();
        window.RebuildPageForProbe();
        await Task.Delay(300);
        check(Find<Border>(window.ContentForProbe, "悬停预览") is { } preview && !SettingsUi.IsOff(preview),
            "L5 改过的「悬停预览」列出来、能拨");
        settings.NotesDeckAlwaysFanned = false;
        settings.NotesDeckOpensOnHover = true;
        SettingsService.Save();
        window.RebuildPageForProbe();
        await Task.Delay(300);
        check(Find<Border>(window.ContentForProbe, "悬停预览") is { } offPreview && SettingsUi.IsOff(offPreview),
            "L5 「悬停即打开」开着：「悬停预览」灰");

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

    private static async Task RunImportAsync(ShellRuntime shell, Action<bool, string> check)
    {
        const string secret = "probe-secret-from-file";
        const string local = "probe-secret-local";
        const string password = "probe-pass-1";
        var settings = SettingsService.Current;
        var store = TranslateServiceStore.Instance!;

        // 文件那一份：历史留得少、关了一样保护、打开抢先体验、添加了便签；一个自己填地址的服务、一个关着的本机服务
        settings.ClipboardRetentionDays = 7;
        settings.TranslateHistoryLimit = 100;
        settings.ClipboardBlockSensitive = false;
        settings.UpdateEarlyAccess = true;
        Features.Set(Feature.Notes, true);
        var remote = store.AddCustomAi();
        (remote.Name, remote.BaseUrl, remote.Enabled) = ("探针远程", "https://llm.example.com/v1", true);
        var nearby = store.AddCustomAi();
        (nearby.Name, nearby.BaseUrl, nearby.Enabled) = ("探针本机", "http://192.168.1.5:11434", false);
        store.Save();
        store.SetSecret(remote, secret);
        try
        {
            var archive = ArchiveService.Decode(ArchiveService.Encode(ArchiveService.Build(Enum.GetValues<ArchiveSection>(), password)))!;
            check(archive.Secrets is not null, "文件里带着加密的密钥");

            // 这台现在：历史一直留、翻译历史不限、保护开着、没有抢先体验、便签没添加、密钥是另一个
            settings.ClipboardRetentionDays = 0;
            settings.TranslateHistoryLimit = 0;
            settings.ClipboardBlockSensitive = true;
            settings.UpdateEarlyAccess = false;
            settings.DailyBackup = true;
            Features.Set(Feature.Notes, false);
            SettingsService.Save();
            store.SetSecret(remote, local);

            var window = await ShowAsync(shell, "general");
            async Task<ContentDialog> OpenAsync()
            {
                NoticeHost.HideForProbe();
                _ = window.ReviewImportForProbe(archive);
                await Task.Delay(700);
                return window.DialogForProbe ?? throw new InvalidOperationException("导入对话框没出来");
            }

            static bool Shown(ContentDialog dialog, string text) => Texts(dialog).Any(line => line.Contains(text, StringComparison.Ordinal));
            static CheckBox Box(ContentDialog dialog, int index) => All<CheckBox>(dialog).ElementAt(index);
            static Button Primary(ContentDialog dialog) => All<Button>(dialog).First(button => button.Name == "PrimaryButton");
            async Task ToggleAsync(CheckBox box)
            {
                var peer = Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.CreatePeerForElement(box);
                ((Microsoft.UI.Xaml.Automation.Provider.IToggleProvider)peer.GetPattern(Microsoft.UI.Xaml.Automation.Peers.PatternInterface.Toggle)).Toggle();
                await Task.Delay(150);
            }

            int Backups() => ArchiveService.BackupFiles("Kitty Tools 导入前 *.json").Count;

            var dialog = await OpenAsync();
            var boxes = All<CheckBox>(dialog).ToList();
            var services = boxes.FindIndex(box => Texts(box).Any(line => line.StartsWith("翻译服务", StringComparison.Ordinal)));
            check(boxes.Count >= 3 && services > 0 && boxes.All(box => box.IsChecked == true), $"{boxes.Count} 类都勾着");
            check(Texts(dialog).Any(line => line.StartsWith("Kitty Tools ", StringComparison.Ordinal) &&
                                            line.Contains($"{DateTime.Now:yyyy年M月d日}", StringComparison.Ordinal)), "4176 页头写哪一版、什么时候导出的（本地时间）");
            check(Shown(dialog, "只留 7 天") && Shown(dialog, "只留 100 条"), "4174 橙字：历史留得更少的两样");
            check(Shown(dialog, "不记录疑似密钥") && Shown(dialog, "会打开抢先体验"), "4174 橙字：隐私保护变弱、抢先体验");
            check(Shown(dialog, "导入后会添加插件：便签"), "4174 会添加便签");
            var addresses = Texts(dialog).Where(line => line is "llm.example.com" or "192.168.1.5:11434").ToList();
            check(addresses.SequenceEqual(new[] { "llm.example.com", "192.168.1.5:11434" }), "4175 地址只写主机和端口、开着的在前");

            await ToggleAsync(Box(dialog, services));
            check(!Shown(dialog, "llm.example.com") && !Shown(dialog, "文件里带着加密的密钥"), "4173 不勾「翻译服务」：地址、密码一起收起");
            await ToggleAsync(Box(dialog, services));
            check(Shown(dialog, "llm.example.com") && Shown(dialog, "文件里带着加密的密钥"), "4173 再勾上又出来");
            await ToggleAsync(Box(dialog, 0));
            check(!Shown(dialog, "只留 7 天") && !Shown(dialog, "导入后会添加插件"), "4173 不勾「设置」：橙字和插件那行收起");
            for (var index = 1; index < boxes.Count; index++)
            {
                await ToggleAsync(Box(dialog, index));
            }

            check(!dialog.IsPrimaryButtonEnabled, "4173 一样都不勾：「导入」点不了");
            for (var index = 0; index < boxes.Count; index++)
            {
                await ToggleAsync(Box(dialog, index));
            }

            check(dialog.IsPrimaryButtonEnabled, "4173 勾回来：能点");
            var before = Backups();
            var box = All<PasswordBox>(dialog).First();
            for (var tries = 1; tries <= 2; tries++)
            {
                box.Password = $"wrong-{tries}";
                // 「密码变了」晚一拍到（到了会清掉橙字），隔一下再点，同真的打完字再点
                await Task.Delay(200);
                Invoke(Primary(dialog));
                await Task.Delay(1500);
                check(window.DialogForProbe is not null && Shown(dialog, "密码不对"), $"4171 输错第 {tries} 次：对话框不关、写「密码不对」");
                check(Backups() == before && settings.TranslateHistoryLimit == 0, $"4172 输错第 {tries} 次：没存备份、什么都没变");
            }

            // 存不下备份：把备份文件夹换成一个同名的文件
            var folder = ArchiveService.Folder;
            box.Password = password;
            Directory.Move(folder, folder + "-aside");
            await File.WriteAllTextAsync(folder, string.Empty);
            Invoke(Primary(dialog));
            await Task.Delay(1800);
            check(window.DialogForProbe is not null && NoticeHost.TextForProbe.StartsWith("没能先把现在的存一份", StringComparison.Ordinal) &&
                  settings.TranslateHistoryLimit == 0 && store.Secret(remote) == local, $"4172 存不下备份：对话框不关、什么都没变（{NoticeHost.TextForProbe}）");
            File.Delete(folder);
            Directory.Move(folder + "-aside", folder);

            NoticeHost.HideForProbe();
            Invoke(Primary(dialog));
            await Task.Delay(2200);
            check(window.DialogForProbe is null && NoticeHost.TextForProbe.StartsWith("已导入", StringComparison.Ordinal) && NoticeHost.TextForProbe.Contains("含密钥"),
                $"4172 输对：导进去、写「含密钥」（{NoticeHost.TextForProbe}）");
            check(Backups() == before + 1, "4172 「导入前」的备份只多一份");
            check(store.Secret(remote) == secret && settings.ClipboardRetentionDays == 7 && settings.TranslateHistoryLimit == 100 && Features.IsOn(Feature.Notes),
                "4172 密钥、设置、插件都换成文件里的");

            store.SetSecret(remote, local);
            dialog = await OpenAsync();
            Invoke(Primary(dialog));
            await Task.Delay(2200);
            check(window.DialogForProbe is null && NoticeHost.TextForProbe.StartsWith("已导入", StringComparison.Ordinal) && !NoticeHost.TextForProbe.Contains("含密钥"),
                $"4171 密码空着：照样导进去、没有「含密钥」（{NoticeHost.TextForProbe}）");
            check(store.Secret(remote) == local, "4171 密码空着：密钥没换");
        }
        finally
        {
            store.Remove(remote.Id);
            store.Remove(nearby.Id);
        }
    }

    private static async Task RunNotesSkippedAsync(ShellRuntime shell, Action<bool, string> check)
    {
        await Task.Delay(12000);
        check(NoteStore.Instance is null && NotesRecovery.Unavailable is not null, $"便签这次用不了（{NotesRecovery.Unavailable}）");
        var archive = ArchiveService.Decode(File.ReadAllText(Environment.GetEnvironmentVariable("KITTY_SETTINGS_PROBE_MAC")!))!;
        check(archive.Notes is { Count: > 0 }, $"文件里有便签（{archive.Notes?.Count}）");
        var window = await ShowAsync(shell, "general");
        NoticeHost.HideForProbe();
        _ = window.ReviewImportForProbe(ArchiveService.Only(archive, new List<ArchiveSection> { ArchiveSection.Notes }));
        await Task.Delay(700);
        var dialog = window.DialogForProbe!;
        check(Texts(dialog).Any(line => line.Contains("便签这次用不了", StringComparison.Ordinal)), "4178 对话框里先说这一类会跳过");
        Invoke(All<Button>(dialog).First(button => button.Name == "PrimaryButton"));
        await Task.Delay(1500);
        check(NoticeHost.TextForProbe == "没有导入 · 便签这次用不了", $"4178 说的是「{NoticeHost.TextForProbe}」，不是已导入");
    }

    /// <summary>「合并后复查补的」里设置窗口那几条：4145–4148、4179、4183。</summary>
    private static async Task RunLeftoversAsync(ShellRuntime shell, Action<bool, string> check, string directory)
    {
        static string Name(Microsoft.UI.Xaml.DependencyObject element) => Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(element);
        static void Toggle(Microsoft.UI.Xaml.Controls.Primitives.ToggleButton button)
        {
            var peer = Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.CreatePeerForElement(button);
            ((Microsoft.UI.Xaml.Automation.Provider.IToggleProvider)peer.GetPattern(Microsoft.UI.Xaml.Automation.Peers.PatternInterface.Toggle)).Toggle();
        }

        var settings = SettingsService.Current;
        var window = await ShowAsync(shell, "general");

        // ---- 4145 每周：最后一天按不掉
        var weekly = new Reminder
        {
            Id = Guid.NewGuid().ToString().ToUpperInvariant(),
            Title = "探针每周",
            Schedule = new ReminderSchedule { Kind = ReminderSchedule.Weekly, Days = new() { 2, 4, 6 }, Time = 600 },
        };
        check(ReminderCenter.AddAndAnnounce(weekly), "加了一条每周一三五");
        List<Microsoft.UI.Xaml.Controls.Primitives.ToggleButton> Days()
            => All<Microsoft.UI.Xaml.Controls.Primitives.ToggleButton>(window.ContentForProbe).Where(button => Name(button).StartsWith("星期", StringComparison.Ordinal)).ToList();
        Reminder Saved() => Reminders.Load(settings.Reminders).First(item => item.Id == weekly.Id);
        window.OpenDetailForProbe("reminders", weekly.Id);
        await Task.Delay(500);
        var days = Days();
        check(days.Count == 7 && days.Count(day => day.IsChecked == true) == 3, $"4145 详情页七天、勾着三天（{days.Count}）");
        foreach (var day in days.Where(day => day.IsChecked == true).ToList())
        {
            Toggle(day);
            await Task.Delay(120);
        }

        check(days.Count(day => day.IsChecked == true) == 1 && days[4].IsChecked == true, "4145 挨个按掉：最后那天（五）按不掉");
        await Task.Delay(900);
        window.CloseDetailForProbe();
        await Task.Delay(400);
        check(Saved().Schedule is { Kind: ReminderSchedule.Weekly } schedule && schedule.Days.SequenceEqual(new[] { 6 }), $"4145 存下来的是每周五（{string.Join(",", Saved().Schedule.Days)}）");
        window.OpenDetailForProbe("reminders", weekly.Id);
        await Task.Delay(500);
        check(Days().Count(day => day.IsChecked == true) == 1 && All<ComboBox>(window.ContentForProbe).Any(box => box.SelectedItem as string == "每周"), "4145 再进来还是「每周」那一天");

        // ---- 4146 推进「命令和别名」、打字不写设置
        window.CloseDetailForProbe();
        await Task.Delay(1500);
        var file = Paths.SettingsFile;
        DateTime Stamp() => File.GetLastWriteTimeUtc(file);
        window.OpenLauncherSubpageForProbe(null);
        await Task.Delay(1500);
        var stamp = Stamp();
        window.OpenLauncherSubpageForProbe("commands");
        await Task.Delay(1500);
        check(Stamp() == stamp, "4146 推进去：settings.json 没重写");
        var search = All<TextBox>(window.ContentForProbe).First(box => Name(box) == "搜索命令");
        var slowest = 0.0;
        foreach (var text in new[] { "f", "fy", "fy ", "锁", "锁屏", string.Empty })
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            search.Text = text;
            await Task.Delay(1);
            window.ContentForProbe.UpdateLayout();
            slowest = Math.Max(slowest, watch.Elapsed.TotalMilliseconds);
            await Task.Delay(350);
        }

        await Task.Delay(1000);
        check(Stamp() == stamp, $"4146 搜索框里打字：没重写（最慢一下 {slowest:F0} ms）");
        var alias = All<TextBox>(window.ContentForProbe).First(box => Name(box).Contains("别名", StringComparison.Ordinal) && box.Text.Length > 0);
        var old = alias.Text;
        alias.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);
        alias.Text = old + "x";
        await Task.Delay(200);
        search.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);
        await Task.Delay(1500);
        check(Stamp() != stamp, $"4146 改一个别名才写（{old} → {alias.Text}）");

        // ---- 4147 搜索结果的色块、停在插件页搜没添加的
        window.OpenLauncherSubpageForProbe(null);
        window.SearchForProbe("检查更新");
        await Task.Delay(500);
        var entry = All<Button>(window.Content).FirstOrDefault(button => Name(button).Contains("检查更新", StringComparison.Ordinal) && Name(button).Contains("关于", StringComparison.Ordinal));
        check(entry is not null, $"4147 搜「检查更新」：侧栏里有「关于」那几行（{(entry is null ? "没有" : Name(entry))}）");
        if (entry is not null)
        {
            var tile = All<Border>(entry).FirstOrDefault(border => border.Background is not null && border.ActualWidth is > 18 and < 22);
            var color = tile?.Background switch
            {
                Microsoft.UI.Xaml.Media.SolidColorBrush solid => solid.Color.ToString(),
                Microsoft.UI.Xaml.Media.GradientBrush gradient => string.Join(" → ", gradient.GradientStops.Select(stop => stop.Color.ToString())),
                _ => "?",
            };
            check(color.Contains("FF", StringComparison.Ordinal), $"4147 「关于」那行的色块颜色：{color}");
        }

        Features.Set(Feature.Notes, false);
        SettingsService.Save();
        foreach (var detail in new[] { false, true })
        {
            window.SearchForProbe(string.Empty);
            shell.ShowSettings(welcome: false, "plugins");
            await Task.Delay(500);
            if (detail)
            {
                window.OpenDetailForProbe("plugins", Features.Key(Feature.StatusScreen));
                await Task.Delay(400);
            }

            var from = $"{window.CurrentPageForProbe} / {window.DetailForProbe?.Id ?? "列表"}";
            window.SearchForProbe("便签");
            await Task.Delay(400);
            check(window.CurrentPageForProbe == "plugins" && window.DetailForProbe is null && window.RingingForProbe, $"4147 停在 {from} 搜没添加的「便签」：在插件列表（{window.CurrentPageForProbe} / {window.DetailForProbe?.Id ?? "列表"}）、那一行描着边");
        }

        window.SearchForProbe(string.Empty);

        // ---- 4148 ⓘ 的说法跟着「自动复制译文」变
        shell.ShowSettings(welcome: false, "translate");
        await Task.Delay(600);
        foreach (var on in new[] { true, false, true })
        {
            var toggle = All<ToggleSwitch>(window.ContentForProbe).First(item => Name(item) == "自动复制译文");
            toggle.IsOn = on;
            await Task.Delay(200);
            window.OpenInfoForProbe("translate.copyRecognized");
            await Task.Delay(400);
            var said = string.Concat(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(window.ContentForProbe.XamlRoot)
                .Where(popup => popup.Child is not null).SelectMany(popup => Texts(popup.Child)));
            check(said.Contains(on ? "译文出来后，剪贴板换成译文" : "Ctrl+V 能直接粘贴", StringComparison.Ordinal), $"4148 自动复制译文 {(on ? "开" : "关")}：ⓘ 说「{said}」");
            window.CloseInfoForProbe();
            await Task.Delay(300);
        }

        // ---- 4183 「新建脚本命令」的关键词只取第一个词
        window.OpenLauncherSubpageForProbe("scripts");
        await Task.Delay(500);
        window.OpenNewScriptForProbe();
        await Task.Delay(700);
        var dialog = window.DialogForProbe!;
        All<TextBox>(dialog).First(box => Name(box) == "关键词").Text = "my tool";
        await Task.Delay(300);
        var help = Texts(dialog).FirstOrDefault(line => line.StartsWith("建好后", StringComparison.Ordinal)) ?? string.Empty;
        check(help.Contains("输 my 就能跑", StringComparison.Ordinal), $"4183 关键词打「my tool」：底下说的是 my（{help}）");
        dialog.Hide();
        await Task.Delay(400);

        // ---- 4179 动画表情浮层
        var status = StatusScreenHost.Presets[0];
        window.OpenDetailForProbe("statusScreen", status.Id);
        await Task.Delay(600);
        var opener = All<Button>(window.ContentForProbe).First(button => Name(button).StartsWith("动画表情", StringComparison.Ordinal));
        Invoke(opener);
        await Task.Delay(120);
        Microsoft.UI.Xaml.FrameworkElement Panel() => Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(window.ContentForProbe.XamlRoot)
            .Select(popup => popup.Child).OfType<Microsoft.UI.Xaml.FrameworkElement>().First();
        List<Button> Categories() => All<Button>(Panel()).Where(button => button.ActualWidth is > 29 and < 31).ToList();
        string Active() => string.Join(",", Categories().Where(button => Microsoft.UI.Xaml.Automation.AutomationProperties.GetItemStatus(button).Length > 0).Select(Name));
        var last = Categories()[^1];
        // 屏外的表情不许一次画完：滚过去的时候最久的一帧（原来一次画 746 个、卡住四五秒）
        var longest = 0.0;
        var before = System.Diagnostics.Stopwatch.GetTimestamp();
        void Watch(object? sender, object args)
        {
            longest = Math.Max(longest, System.Diagnostics.Stopwatch.GetElapsedTime(before).TotalMilliseconds);
            before = System.Diagnostics.Stopwatch.GetTimestamp();
        }

        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += Watch;
        Invoke(last);
        await Task.Delay(1500);
        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= Watch;
        check(longest is > 0 and < 250, $"4179 滚过去不卡（最久一帧 {longest:F0} ms）");
        check(Active() == Name(last), $"4179 刚打开就点最后一段：停下来亮的是它（{Active()}）");
        var scroll = All<ScrollViewer>(Panel()).First(viewer => viewer.ScrollableHeight > 100);
        var where = scroll.VerticalOffset;
        await Task.Delay(1500);
        check(Math.Abs(scroll.VerticalOffset - where) < 1, $"4179 停住了（{where:F0} / {scroll.ScrollableHeight:F0}）");
        scroll.ChangeView(null, 0, null, true);
        await Task.Delay(500);
        var first = Active();
        scroll.ChangeView(null, scroll.ScrollableHeight, null, true);
        await Task.Delay(700);
        check(Active() == Name(last) && first != Active(), $"4179 自己滚到底：亮的是最后一段（顶上 {first} → 底下 {Active()}）");
        scroll.ChangeView(null, 0, null, true);
        await Task.Delay(400);
        var cells = All<Button>(Panel()).Where(button => button.ActualWidth is > 47 and < 49).ToList();
        var tops = cells.Take(18).Select(cell => cell.TransformToVisual(Panel()).TransformPoint(default)).GroupBy(point => Math.Round(point.Y)).ToList();
        var row = tops[0].Select(point => point.X).ToList();
        await WindowShot.SaveAsync(WinRT.Interop.WindowNative.GetWindowHandle(window), Path.Combine(directory, "emoji.png"));
        check(row.Count == 6, $"4179 一行 {row.Count} 个");
        check(Math.Abs(row[0] - (Panel().ActualWidth - row[^1] - 48)) <= 2, $"4179 左右留白：{row[0]:F0} / {Panel().ActualWidth - row[^1] - 48:F0}");
    }

    /// <summary>看得见的字（祖先收起的不算）。</summary>
    private static IEnumerable<string> Texts(Microsoft.UI.Xaml.DependencyObject root) => All<TextBlock>(root).Select(text => text.Text);

    /// <summary>可视树里的这一种元素，照先后；收起的那一块不看。</summary>
    private static IEnumerable<T> All<T>(Microsoft.UI.Xaml.DependencyObject root) where T : Microsoft.UI.Xaml.FrameworkElement
    {
        for (var index = 0; index < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(root, index);
            if (child is Microsoft.UI.Xaml.UIElement { Visibility: Microsoft.UI.Xaml.Visibility.Collapsed })
            {
                continue;
            }

            if (child is T found)
            {
                yield return found;
            }

            foreach (var inner in All<T>(child))
            {
                yield return inner;
            }
        }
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
