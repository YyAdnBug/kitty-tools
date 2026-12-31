// 0.6.0 核验的自检（Windows 自己加的，PLAN-v31–v36 审查方拿不准的系统接口）：`--platform-probe=<目录>`（只在测试档）。
// 不发按键、不动别的程序、不改系统设置，结果写 report.md，跑完就退（退出码 0 = 都对，6 = 有不对的）：
// 1. 亮度（R138）：查一遍这台电脑的屏，DDC/CI 和 WMI 两条都走到（按 vtable 调的 COM 不崩），只读、不调；
// 2. 读菜单（R143）：给一扇自己的、没露出来的窗口挂一个经典菜单，MenuReader 读出来的逐条比，再执行一项、灰着的那项不执行；
//    再给一扇自己的 WinUI 窗口放一个 MenuBar，UI Automation 那一路找得到菜单栏、在时限里读完；
// 3. 正在播放（R156）：系统媒体会话的管理器拿不拿得到、现在有几个会话（不读歌名）；
// 4. 无线电（R139）：问一次授权、列出有没有蓝牙（只读，不开关）；
// 5. 动画表情包（R166）：真下一个（emoji-pack-1-win），读回缓存、像素解得开；再从连不上的地址下另一个：不报错、10 分钟内不再试；
// 6. 资源管理器右键（R146）：在测试档里添加插件 → 注册表三处写进去的样子记进报告 → 移除插件 → 三处都没了（键名带测试档的名字）。
// 7. 移到回收站再撤销（R129）：报告目录里自己建的一个文件、一个文件夹，移进回收站、按删除记录（$I）找回来、放回原处；系统文件夹不给移。
// 8. 真程序读菜单（0.6.0 真机反馈 App 快捷键「每个应用都读不到」）：自己起记事本、画图、资源管理器（开报告目录里的空文件夹）、计算器，
//    找到新冒出来的那扇窗口、不激活地露出来，MenuReader 直接读（不用按住键），记走了哪一路、各路几条、前几条；资源管理器再执行一次
//    「刷新」按钮（UI Automation Invoke）；另外各单独抓一张，和边框比大小（0.8.0，R358 一次截几扇窗口）。完了 WM_CLOSE 关掉这几扇窗口（资源管理器的窗口在用户的 explorer.exe 里：只关窗口），
//    自己起的进程还在的按 PID 结束。自带表那几行执行时发按键，这里不试（留给手测）。
// 9. AOT 下才会悄悄变的（0.6.0 真机反馈后的 AOT 核查）：从资源字典取值再转型（Theme.Corner / FontSize / Style、提示圆底上的符号，
//    取不到会退回兜底值、不报错）、WinTrust 读 exe 的签名者、录音设备带属性地列（蓝牙麦克风那句）、设置窗的分组框在建页中途 GC 之后
//    还连不连得上（SettingsUi.Keep）。Debug 和 Release 各跑一遍对数。
// 10. 菜单、下拉框弹出来的窗口（0.8.0，R477 第二遍）：WinUI 把它们放在单独的顶层窗口里，便签那叠靠 RunningProcesses.IsPanel 认「这是浮层、不收」；
//    自己开一扇小窗，弹一个右键菜单、展开一个下拉框，逐扇记类名和扩展样式。
// 11. 跳动条听声音（0.8.0，R402）：自己小声放一段纯音（不进系统媒体会话），走真的那条路（NoticeAudio → 进程回环）听自己：有高低、停了落到底、
//    换一首接着听、条没了 1 秒后那条线程自己收掉。会听到约 3 秒很轻的「嘟」。
// 12. 光标前的字（0.8.0，R410 打关键词展开）：自己起一个记事本、一个用临时资料夹的 Chrome（输入框、可编辑的正文各一次），光标用 UI Automation 放到末尾，
//    SnippetTyping 那条路读得出刚打的几个字、量多久；选着一段时给 null（不展开）。前台不是自己起的那扇就不读。开着记事本时跳过它（新记事本会接上用户的标签页）。
//    **不用 Edge**：临时资料夹也会自动登录 Windows 里的微软账号、开同步，把真实账号带进来；Chrome 用访客模式、关同步，跑完把临时资料夹删掉。
// 只跑其中几步：再加 `--platform-probe-only=<步名里的一段>`（比如 `apps` 只跑第 8 步）。
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Win32;
using Windows.Devices.Radios;
using Windows.Graphics.Imaging;
using Windows.Media.Control;
using Windows.Win32.Foundation;

namespace KittyTools;

internal static partial class PlatformProbe
{
    public const string ArgumentPrefix = "--platform-probe";

    public static bool IsRequested(string[] args)
        => Paths.IsTestProfile && args.Any(IsMain);

    /// <summary>`--platform-probe` / `--platform-probe=<目录>`（不是 `--platform-probe-only=`）。</summary>
    private static bool IsMain(string arg)
        => arg.StartsWith(ArgumentPrefix, StringComparison.OrdinalIgnoreCase) &&
           !arg.StartsWith(ArgumentPrefix + "-", StringComparison.OrdinalIgnoreCase);

    public static string? DirectoryFrom(string[] args)
    {
        var argument = args.FirstOrDefault(IsMain);
        if (argument is null)
        {
            return null;
        }

        var path = argument.Contains('=') ? argument[(argument.IndexOf('=') + 1)..] : string.Empty;
        return string.IsNullOrWhiteSpace(path) ? Path.Combine(Path.GetTempPath(), "kitty-platform-probe") : Path.GetFullPath(path);
    }

    /// <summary>`--platform-probe-only=<一段>`：只跑步名（中文名或下面的英文短名）里带这一段的那几步；没给就全跑。</summary>
    public static string? OnlyFrom(string[] args)
    {
        const string prefix = ArgumentPrefix + "-only=";
        var argument = args.FirstOrDefault(arg => arg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        return argument is null ? null : argument[prefix.Length..];
    }

    public static async Task RunAsync(string directory, string? only = null)
    {
        Directory.CreateDirectory(directory);
        var report = new StringBuilder("# 系统接口（0.6.0 核验）\n\n");
        var failures = 0;
        void Check(bool ok, string text)
        {
            failures += ok ? 0 : 1;
            report.Append(ok ? "- ok " : "- **不对** ").Append(text).Append('\n');
        }

        void Note(string text) => report.Append("- ").Append(text).Append('\n');

        await Task.Delay(1500);
        await Step("亮度 brightness", () => BrightnessAsync(Check, Note));
        await Step("经典菜单 classic-menu", () => ClassicMenuAsync(Check, Note));
        await Step("UI Automation 菜单 uia-menu", () => AutomationMenuAsync(Check, Note));
        await Step("正在播放 media", () => MediaAsync(Check, Note));
        await Step("无线电 radios", () => RadiosAsync(Check, Note));
        await Step("动画表情包 emoji", () => EmojiPackAsync(Check, Note));
        await Step("资源管理器右键 explorer-menu", () => ExplorerMenuAsync(Check, Note));
        await Step("移到回收站再撤销 recycle", () => RecycleAsync(directory, Check, Note));
        await Step("真程序读菜单 apps", () => AppsAsync(directory, Check, Note));
        await Step("AOT 下的转型和签名 aot", () => AotAsync(Check, Note));
        await Step("弹出来的窗口 popups", () => PopupsAsync(Check, Note));
        await Step("跳动条听声音 bars", () => BarsAsync(directory, Check, Note));

        await Step("光标前的字 caret", () => CaretAsync(directory, Check, Note));

        report.Append($"\n不对的：{failures}\n");
        File.WriteAllText(Path.Combine(directory, "report.md"), report.ToString());
        Log.Info($"platform-probe.done failures={failures}");
        Environment.Exit(failures == 0 ? 0 : 6);

        async Task Step(string name, Func<Task> body)
        {
            if (only is { Length: > 0 } && !name.Contains(only, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            report.Append($"\n## {name}\n\n");
            try
            {
                await body();
            }
            catch (Exception ex)
            {
                Check(false, $"抛了 {ex.GetType().Name} 0x{ex.HResult:X8}");
            }
        }
    }

    private static async Task BrightnessAsync(Action<bool, string> check, Action<string> note)
    {
        var done = new TaskCompletionSource();
        void OnProbed() => done.TrySetResult();
        Brightness.Probed += OnProbed;
        try
        {
            SmoothScrollHost.ProbeBrightness();
            var finished = await Task.WhenAny(done.Task, Task.Delay(15000)) == done.Task;
            check(finished, $"查完了（{(finished ? "15 秒内" : "15 秒没回来")}）");
            note($"能调亮度的屏：{Brightness.Supported?.ToString() ?? "没查完"}（DDC/CI 先问，答了就不走 WMI）");
            // DDC/CI 答了时 Probe 不走 WMI：单独走一次（按 vtable 调 IWbemLocator / IWbemServices / IEnumWbemClassObject），只读
            var wmi = Brightness.ReadWmiForProbe();
            var wmiDone = await Task.WhenAny(wmi, Task.Delay(15000)) == wmi;
            check(wmiDone && !wmi.IsFaulted, $"WMI 读亮度走完了、没抛：{(wmiDone && !wmi.IsFaulted ? wmi.Result?.ToString() ?? "这台的屏不支持（null）" : "没回来 / 抛了")}");
        }
        finally
        {
            Brightness.Probed -= OnProbed;
        }
    }

    private static async Task ClassicMenuAsync(Action<bool, string> check, Action<string> note)
    {
        var window = new Window { Title = "Kitty Tools 菜单自检" };
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        var bar = CreateMenu();
        var file = CreatePopupMenu();
        AppendMenuW(file, 0, 101, "&Save\tCtrl+S");
        AppendMenuW(file, 0, 102, "Save &As...\tCtrl+Shift+S");
        AppendMenuW(file, 0x800 /* MF_SEPARATOR */, 0, null);
        AppendMenuW(file, 0, 103, "E&xit");
        AppendMenuW(file, 0x1 /* MF_GRAYED */, 104, "&Print\tCtrl+P");
        var edit = CreatePopupMenu();
        AppendMenuW(edit, 0, 201, "撤销(&U)\tCtrl+Z");
        var advanced = CreatePopupMenu();
        AppendMenuW(advanced, 0, 301, "&Upper\tCtrl+Shift+U");
        AppendMenuW(edit, 0x10 /* MF_POPUP */, (nuint)advanced, "&Advanced");
        AppendMenuW(bar, 0x10, (nuint)file, "&File");
        AppendMenuW(bar, 0x10, (nuint)edit, "编辑(&E)");
        check(SetMenu(hwnd, bar), "SetMenu 挂上");
        try
        {
            var read = await MenuReader.ReadAsync(hwnd, includesPlain: true, withIcon: false, CancellationToken.None);
            check(read is not null, "读回来了");
            if (read is null)
            {
                return;
            }

            var lines = read.Reading.Shortcuts
                .Select(item => $"{item.Menu} › {string.Join(" › ", item.Path.Append(item.DisplayTitle))} [{item.Keys}] #{item.CommandId} @{string.Join('.', item.Location)}")
                .ToList();
            foreach (var line in lines)
            {
                note(line);
            }

            check(read.Reading.Finished && !read.Reading.Unreadable, "读完了、不是「读不了」");
            check(lines.Count == 6, $"条数 6（实际 {lines.Count}：没快捷键的 Exit 收、分隔线不收、灰着的 Print 照样列）");
            var save = read.Reading.Shortcuts.FirstOrDefault(item => item.Title == "Save");
            check(save is { Keys: "Ctrl+S", CommandId: 101, Menu: "File" }, "Save：Ctrl+S、命令号 101、在 File 下（助记符去掉）");
            check(read.Reading.Shortcuts.Any(item => item is { Title: "Save As", HasEllipsis: true, Keys: "Ctrl+Shift+S" }), "Save As…：去掉「…」记成 HasEllipsis");
            check(read.Reading.Shortcuts.Any(item => item.Title == "撤销" && item.Menu == "编辑"), "「撤销(&U)」「编辑(&E)」去掉 (&U) 这种助记符");
            check(read.Reading.Shortcuts.Any(item => item.Title == "Upper" && item.Path.SequenceEqual(new[] { "Advanced" })), "子菜单里的 Upper 带着路径 Advanced");

            if (save is not null)
            {
                check(await MenuReader.PressAsync(hwnd, save) == MenuReader.Pressed.Pressed, "执行 Save：发了 WM_COMMAND");
            }

            if (read.Reading.Shortcuts.FirstOrDefault(item => item.Title == "Print") is { } print)
            {
                check(await MenuReader.PressAsync(hwnd, print) == MenuReader.Pressed.Refused, "灰着的 Print 不执行");
            }
        }
        finally
        {
            SetMenu(hwnd, IntPtr.Zero);
            DestroyMenu(bar);
            window.Close();
        }
    }

    private static async Task AutomationMenuAsync(Action<bool, string> check, Action<string> note)
    {
        var menuBar = new MenuBar();
        var fileItem = new MenuBarItem { Title = "File" };
        var save = new MenuFlyoutItem { Text = "Save" };
        save.KeyboardAccelerators.Add(new Microsoft.UI.Xaml.Input.KeyboardAccelerator
        {
            Key = Windows.System.VirtualKey.S,
            Modifiers = Windows.System.VirtualKeyModifiers.Control,
        });
        fileItem.Items.Add(save);
        menuBar.Items.Add(fileItem);
        menuBar.Items.Add(new MenuBarItem { Title = "Edit" });
        var root = new Grid();
        root.Children.Add(menuBar);
        var window = new Window { Title = "Kitty Tools 菜单自检 2", Content = root };
        // 摆到屏幕外、不激活：XAML 要建起来 UIA 树里才有菜单栏
        window.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(-32000, -32000, 400, 200));
        window.AppWindow.Show(activateWindow: false);
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        try
        {
            await Task.Delay(800);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var read = await MenuReader.ReadAsync(hwnd, includesPlain: true, withIcon: false, CancellationToken.None);
            check(read is not null, $"读回来了（{watch.ElapsedMilliseconds} ms，时限 {MenuReader.BudgetMs} ms）");
            if (read is not null)
            {
                note($"条数 {read.Reading.Shortcuts.Count}、读完了 {read.Reading.Finished}、读不了 {read.Reading.Unreadable}" +
                     "（WinUI 的菜单没展开时下拉里的项不在 UIA 树里，这里只看找得到菜单栏、不崩不超时）");
                foreach (var item in read.Reading.Shortcuts)
                {
                    note($"{item.Menu} › {item.DisplayTitle} [{item.Keys}]");
                }

                check(watch.ElapsedMilliseconds < MenuReader.BudgetMs + 500, "没超过时限");
            }
        }
        finally
        {
            window.Close();
        }
    }

    private static async Task PopupsAsync(Action<bool, string> check, Action<string> note)
    {
        const string popup = "Microsoft.UI.Content.PopupWindowSiteBridge";
        var button = new Button { Content = "菜单" };
        var choice = new ComboBox { ItemsSource = new[] { "一", "二", "三", "四", "五" }, SelectedIndex = 0 };
        // 截图里打字的框：右键、选中几个字都不出系统的菜单（R477，手测 5285、5286）
        var bare = new TextBox { Text = "几个字", ContextFlyout = null, SelectionFlyout = null };
        var plain = new TextBox { Text = "几个字" };
        var root = new StackPanel { Children = { button, choice, bare, plain } };
        var window = new Window { Title = "Kitty Tools 弹出窗口自检", Content = root };
        var work = Displays.AtCursor().Work;
        window.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(work.Right - 260, work.Bottom - 160, 240, 140));
        window.AppWindow.Show(activateWindow: false);
        try
        {
            await Task.Delay(500);
            check(bare.ContextFlyout is null && bare.SelectionFlyout is null,
                $"输入框本地设成 null 盖得过样式里的菜单（没设的那个：{plain.ContextFlyout?.GetType().Name ?? "无"} / {plain.SelectionFlyout?.GetType().Name ?? "无"}）");
            var menu = new MenuFlyout { Items = { new MenuFlyoutItem { Text = "第一项" }, new MenuFlyoutItem { Text = "第二项" } } };
            menu.ShowAt(button);
            await LookAsync("右键菜单");
            menu.Hide();
            await Task.Delay(300);
            choice.IsDropDownOpen = true;
            await LookAsync("下拉框");
            choice.IsDropDownOpen = false;
            await Task.Delay(300);
        }
        finally
        {
            window.Close();
        }

        async Task LookAsync(string what)
        {
            await Task.Delay(400);
            var shown = TopWindows(popup).Where(IsWindowVisible).ToList();
            note($"{what}：看得见的弹出窗口 {shown.Count} 扇，前台是自己的 {Foreground.IsOurs(Foreground.Get())}");
            foreach (var hwnd in shown.Where(hwnd => Foreground.IsOurs((Windows.Win32.Foundation.HWND)hwnd)))
            {
                check(RunningProcesses.IsPanel(hwnd), $"{what}的窗口算浮层");
            }
        }
    }

    private static async Task AotAsync(Action<bool, string> check, Action<string> note)
    {
        foreach (var (key, expected) in new[] { ("Kitty.Corner.Window", 8.0), ("Kitty.Corner.Card", 8.0), ("Kitty.Corner.Capsule", 999.0) })
        {
            var radius = Theme.Corner(key).TopLeft;
            check(radius == expected, $"Theme.Corner({key}) = {radius}（Styles.xaml 里是 {expected}，取不到退回 4）");
        }

        foreach (var (key, expected) in new[] { ("Kitty.FontSize.Search", 20.0), ("Kitty.FontSize.KeyCap", 10.5), ("Kitty.FontSize.Brand", 26.0) })
        {
            var size = Theme.FontSize(key);
            check(size == expected, $"Theme.FontSize({key}) = {size}（Styles.xaml 里是 {expected}，取不到退回 14）");
        }

        foreach (var key in new[] { "AccentButtonStyle", "DefaultButtonStyle", "DefaultMenuFlyoutPresenterStyle", "DefaultFlyoutPresenterStyle", "Kitty.CardStyle", "Kitty.InputStyle" })
        {
            check(Theme.Style(key) is not null, $"Theme.Style({key}) 取得到");
        }

        foreach (var key in new[] { "InfoBarInformationalIconGlyph", "InfoBarWarningIconGlyph" })
        {
            var found = Application.Current.Resources.TryGetValue(key, out var value);
            check(found && value is string { Length: > 0 }, $"{key} 转得成字符串（取到的：{(found ? value?.GetType().Name ?? "null" : "没有")}）");
        }

        var dotnet = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "dotnet.exe");
        if (File.Exists(dotnet))
        {
            var publisher = PublicLinks.Publisher(dotnet);
            check(!string.IsNullOrEmpty(publisher), $"WinTrust 读得出 dotnet.exe 的签名者：{publisher ?? "null"}");
        }
        else
        {
            note("没有 dotnet.exe，签名者那条没测");
        }

        var cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        check(PublicLinks.Publisher(cmd) is null, "cmd.exe（目录签名，exe 本身不带）给 null");

        var microphones = await AudioDevices.MicrophonesAsync();
        var inUse = await AudioDevices.InUseAsync(null);
        note($"录音设备 {microphones.Count} 个；这一次会用的：{(inUse is { } used ? $"有（蓝牙：{used.Bluetooth}）" : "没有")}");

        // 设置窗的分组框（SettingsUi.GroupCards）按托管对象认行：建好一页、连成组之前来一次 GC，行还认不认得出来
        // （推进行里那张卡没有别的托管引用，包装被收掉后从 Button.Content 取回来的是新包装）。
        var rows = RowsForProbe();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        SettingsUi.GroupCards(rows, rows.Spacing);
        var joined = rows.Children.Select(child => child switch
        {
            Button { Content: Border inner } => inner.CornerRadius,
            Border card => card.CornerRadius,
            _ => default,
        }).ToList();
        note("GC 之后连成组的圆角（上左 / 下左）：" + string.Join("、", joined.Select(radius => $"{radius.TopLeft}/{radius.BottomLeft}")));
        check(joined.Count == 4 && joined[0].BottomLeft == 0 && joined[1] is { TopLeft: 0, BottomLeft: 0 } && joined[3].TopLeft == 0,
            "建页中途 GC 过，四行（推进行、普通行混着）照样连成一个框（只有第一行上边、最后一行下边是圆角）");
    }

    /// <summary>四行：两个推进行、两个普通行，建完只把外层交出去（不留局部变量，GC 时只剩界面树和分组表认它们）。</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static StackPanel RowsForProbe()
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(SettingsUi.PushRow("一", string.Empty, null, false, () => { }));
        panel.Children.Add(SettingsUi.Card("二", string.Empty));
        panel.Children.Add(SettingsUi.PushRow("三", string.Empty, null, false, () => { }));
        panel.Children.Add(SettingsUi.Card("四", string.Empty));
        return panel;
    }

    private static async Task MediaAsync(Action<bool, string> check, Action<string> note)
    {
        var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        check(manager is not null, "RequestAsync 拿到管理器（没有包身份、不弹框）");
        if (manager is not null)
        {
            var sessions = manager.GetSessions();
            note($"现在的媒体会话：{sessions.Count} 个，当前会话：{(manager.GetCurrentSession() is null ? "没有" : "有")}");
        }
    }

    private static async Task BarsAsync(string directory, Action<bool, string> check, Action<string> note)
    {
        // 三个泛音的长音：五根条里至少两三根有高低
        const int rate = 44_100;
        var path = Path.Combine(directory, "bars-tone.wav");
        using (var writer = new BinaryWriter(File.Create(path)))
        {
            var samples = rate * 12;
            writer.Write("RIFF"u8);
            writer.Write(36 + samples * 2);
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(rate);
            writer.Write(rate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(samples * 2);
            for (var index = 0; index < samples; index++)
            {
                var at = 2 * Math.PI * index / rate;
                writer.Write((short)((Math.Sin(at * 220) + Math.Sin(at * 880) + Math.Sin(at * 3520)) * 6_000));
            }
        }

        var player = new Windows.Media.Playback.MediaPlayer { Volume = 0.05 };
        player.CommandManager.IsEnabled = false;
        player.Source = Windows.Media.Core.MediaSource.CreateFromUri(new Uri(path));
        var bars = new NoticeBars();
        var window = new Window { Content = new Grid { Children = { bars } } };
        window.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(-3000, -3000, 200, 120));
        window.AppWindow.Show(activateWindow: false);
        try
        {
            await Task.Delay(400);
            var app = Path.GetFileName(Paths.ExecutablePath);
            var before = NoticeAudio.ThreadsForProbe;
            player.Play();
            bars.Show(moving: true, shown: true, Microsoft.UI.Colors.White);
            NoticeAudio.Play((app, 1));
            check(bars.WantsSound, "条露着、要听");
            var loudest = await PeakAsync(2500);
            note($"放着时五根最高：{string.Join("、", loudest.Select(value => value.ToString("0.00")))}");
            check(loudest.Max() > 0.3, "放着的时候条有高低");
            check(!NoticeAudio.Unsupported && !NoticeAudio.HearsNothing, "没说开不了、没说听不到");

            player.Pause();
            await Task.Delay(1500);
            var quiet = await PeakAsync(500);
            check(quiet.Max() < 0.2, $"停了以后落到底（{quiet.Max():0.00}）");

            player.Play();
            NoticeAudio.Play((app, 2));
            check((await PeakAsync(1500)).Max() > 0.3, "换了一首接着听");
            check(NoticeAudio.ThreadsForProbe == before + 1, $"只有一条线程在听（{NoticeAudio.ThreadsForProbe - before}）");

            bars.Show(moving: false, shown: true, Microsoft.UI.Colors.White);
            NoticeAudio.Play(null);
            player.Pause();
            await Task.Delay(1800);
            check(NoticeAudio.ThreadsForProbe == before, $"条不要了，那条线程收掉了（还有 {NoticeAudio.ThreadsForProbe - before}）");
            check(NoticeAudio.Current is null, "不听了，条摆回静止的样子");
        }
        finally
        {
            NoticeAudio.Play(null);
            window.Close();
            player.Dispose();
        }

        async Task<double[]> PeakAsync(int milliseconds)
        {
            var peak = new double[SoundBands.Count];
            for (var until = Environment.TickCount64 + milliseconds; Environment.TickCount64 < until;)
            {
                await Task.Delay(30);
                for (var band = 0; NoticeAudio.Current is { } heights && band < peak.Length; band++)
                {
                    peak[band] = Math.Max(peak[band], heights[band]);
                }
            }

            return peak;
        }
    }

    private static async Task RadiosAsync(Action<bool, string> check, Action<string> note)
    {
        var access = await Radio.RequestAccessAsync();
        note($"RequestAccessAsync：{access}");
        var radios = await Radio.GetRadiosAsync();
        check(radios is not null, "GetRadiosAsync 列得出");
        if (radios is not null)
        {
            note("无线电：" + string.Join("、", radios.Select(radio => $"{radio.Kind} {radio.State}")));
        }

        note($"睡眠关蓝牙这台可用（有盖子）：{Features.IsAvailable(Feature.BluetoothSnooze)}");
        var outputs = BluetoothSnoozeHost.OutputTechnologiesForProbe();
        note($"接着的屏的连接类型：{string.Join("、", outputs.Select(value => "0x" + value.ToString("X")))}，算外接屏：{BluetoothSnoozeRules.HasExternalDisplay(outputs)}");
    }

    private static async Task EmojiPackAsync(Action<bool, string> check, Action<string> note)
    {
        if (EmojiPack.Catalog is not { } catalog)
        {
            check(false, "对照表读不出来");
            return;
        }

        var ids = catalog.Entries.Where(entry => EmojiPackCatalog.BundledFile(entry.Id) is null).Select(entry => entry.Id).ToList();
        check(ids.Count > 2, $"对照表里能下的 {ids.Count} 个，tag {catalog.Tag}");
        var id = ids.Contains("rocket") ? "rocket" : ids[0];
        var symbol = StatusEmojiCatalog.PackPrefix + id;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var first = await EmojiPack.LoadAsync(symbol);
        check(first is not null, $"下了 {id}：{first?.Bytes.Length ?? 0} 字节、{watch.ElapsedMilliseconds} ms、{first?.Sheet.Count ?? 0} 帧");
        var cached = Path.Combine(EmojiPack.Folder, id + ".png");
        check(File.Exists(cached), "缓存里有 emoji-pack\\<编号>.png");
        if (first is { } loaded)
        {
            using var stream = new MemoryStream(loaded.Bytes).AsRandomAccessStream();
            var decoder = await BitmapDecoder.CreateAsync(stream);
            using var bitmap = await decoder.GetSoftwareBitmapAsync();
            check(bitmap.PixelWidth > 0 && bitmap.PixelHeight > 0, $"BitmapDecoder 解得开：{bitmap.PixelWidth} × {bitmap.PixelHeight}");
            var before = File.GetLastWriteTimeUtc(cached);
            await Task.Delay(1100);
            watch.Restart();
            var again = await EmojiPack.LoadAsync(symbol);
            check(again is not null && File.GetLastWriteTimeUtc(cached) > before, $"第二次从缓存读（{watch.ElapsedMilliseconds} ms），碰了修改时间");
        }

        // 连不上的地址（只在测试档认）：另一个编号下不成，给 null 不抛；10 分钟内再用到不再试（日志只有一条下载失败）
        var other = ids.First(candidate => candidate != id);
        Environment.SetEnvironmentVariable(EmojiPackRemote.TestServerVariable, "http://127.0.0.1:9/");
        try
        {
            watch.Restart();
            var failed = await EmojiPack.LoadAsync(StatusEmojiCatalog.PackPrefix + other);
            check(failed is null, $"连不上时给 null（{watch.ElapsedMilliseconds} ms）");
            watch.Restart();
            var retry = await EmojiPack.LoadAsync(StatusEmojiCatalog.PackPrefix + other);
            check(retry is null && watch.ElapsedMilliseconds < 200, $"10 分钟内不再试（{watch.ElapsedMilliseconds} ms 就回了）");
            note($"画的字：{EmojiPack.Glyph(StatusEmojiCatalog.PackPrefix + other) is { Length: > 0 }}（没下好时画系统表情的那个字）");
        }
        finally
        {
            Environment.SetEnvironmentVariable(EmojiPackRemote.TestServerVariable, null);
        }
    }

    private static async Task ExplorerMenuAsync(Action<bool, string> check, Action<string> note)
    {
        var name = Paths.RunValueName;
        check(name != "KittyTools" && name != "KittyTools.Dev", $"键名 {name} 不是正式版 / Dev 版的");
        Features.Set(Feature.FinderMenu, true);
        // 先问 tar 的版本（另起进程），问完才写
        for (var waited = 0; waited < 10000 && !ExplorerMenuHost.Probed; waited += 100)
        {
            await Task.Delay(100);
        }

        await Task.Delay(300);
        // PLAN-v45：第一层一项一个「name_a… / name_b…」，收进去的在「name_z」；三处各数我们的子键（ExplorerMenuRules.IsOurs）
        var dump = new StringBuilder();
        var found = 0;
        foreach (var context in Enum.GetValues<ExplorerMenuRules.Context>())
        {
            var shellPath = @"Software\Classes\" + ExplorerMenuRules.ShellKey(context);
            using var shell = Registry.CurrentUser.OpenSubKey(shellPath);
            var ours = shell?.GetSubKeyNames().Where(sub => ExplorerMenuRules.IsOurs(sub, name)).ToList() ?? new List<string>();
            if (ours.Count == 0)
            {
                continue;
            }

            found++;
            foreach (var sub in ours)
            {
                using var key = shell!.OpenSubKey(sub);
                if (key is not null)
                {
                    Dump(key, @"HKCU\" + shellPath + @"\" + sub, dump);
                }
            }
        }

        check(found == Enum.GetValues<ExplorerMenuRules.Context>().Length, $"三处都写了（{found}）");
        report(dump);
        Features.Set(Feature.FinderMenu, false);
        await Task.Delay(300);
        var left = Enum.GetValues<ExplorerMenuRules.Context>().Count(context =>
        {
            using var shell = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + ExplorerMenuRules.ShellKey(context));
            return shell?.GetSubKeyNames().Any(sub => ExplorerMenuRules.IsOurs(sub, name)) == true;
        });
        check(left == 0, "移除插件后三处都没了");

        void report(StringBuilder text) => note("写进去的样子：\n\n```\n" + text + "```");


        static void Dump(RegistryKey key, string path, StringBuilder text)
        {
            text.Append('[').Append(path).Append("]\n");
            foreach (var value in key.GetValueNames())
            {
                text.Append("  ").Append(value.Length == 0 ? "(默认)" : value).Append(" = ").Append(key.GetValue(value)).Append('\n');
            }

            foreach (var sub in key.GetSubKeyNames())
            {
                using var child = key.OpenSubKey(sub);
                if (child is not null)
                {
                    Dump(child, path + @"\" + sub, text);
                }
            }
        }
    }

    private static async Task RecycleAsync(string directory, Action<bool, string> check, Action<string> note)
    {
        var file = Path.Combine(directory, "回收站自检.txt");
        var folder = Path.Combine(directory, "回收站自检文件夹");
        await File.WriteAllTextAsync(file, "probe");
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "里面.txt"), "probe");
        foreach (var path in new[] { file, folder })
        {
            check(LauncherOpeners.CanRecycle(path), $"{Path.GetFileName(path)} 给移");
            var problem = LauncherOpeners.Recycle(path, out var recycled);
            check(problem is null && recycled is not null, $"{Path.GetFileName(path)} 移进回收站、找到了删除记录（{problem ?? "没出错"}）");
            check(!File.Exists(path) && !Directory.Exists(path), "原处没了");
            if (recycled is null)
            {
                continue;
            }

            note($"删除记录 {Path.GetFileName(recycled.Info)}，数据 {Path.GetFileName(recycled.Data)}");
            var back = LauncherOpeners.PutBack(recycled);
            check(back is null && (File.Exists(path) || Directory.Exists(path)), $"撤销：放回原处（{back ?? "没出错"}）");
            check(!File.Exists(recycled.Info) && !File.Exists(recycled.Data) && !Directory.Exists(recycled.Data), "回收站里那一条和删除记录都没了");
        }

        check(File.Exists(Path.Combine(folder, "里面.txt")), "文件夹里的东西跟着回来了");
        foreach (var kept in new[] { Environment.GetFolderPath(Environment.SpecialFolder.Desktop), Environment.GetFolderPath(Environment.SpecialFolder.Windows), "C:\\" })
        {
            check(!LauncherOpeners.CanRecycle(kept), $"{kept} 不给移");
        }

        File.Delete(file);
        Directory.Delete(folder, recursive: true);
    }

    private static async Task AppsAsync(string directory, Action<bool, string> check, Action<string> note)
    {
        var folder = Path.Combine(directory, "KittyProbeApps");
        Directory.CreateDirectory(folder);
        // 程序、参数、它的顶层窗口类、要不要读到窗口里的按钮、找不到窗口 / 读到 0 条算不算错（计算器只看 UWP 的框认不认得出程序名）
        var apps = new (string Exe, string Arguments, string Class, bool Buttons, bool Required)[]
        {
            ("notepad.exe", string.Empty, "Notepad", false, true),
            ("mspaint.exe", string.Empty, "MSPaintApp", true, true),
            ("explorer.exe", $"\"{folder}\"", "CabinetWClass", true, true),
            ("calc.exe", string.Empty, "ApplicationFrameWindow", false, false),
        };
        foreach (var app in apps)
        {
            var before = TopWindows(app.Class);
            using var process = Process.Start(new ProcessStartInfo(app.Exe, app.Arguments) { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Minimized });
            // 新冒出来、看得见、过一会儿还在的那扇（System32 的 notepad.exe 是个转给新记事本的壳，它自己那扇不可见的「Notepad」一闪就没）
            var window = IntPtr.Zero;
            for (var waited = 0; waited < 12000 && window == IntPtr.Zero; waited += 200)
            {
                await Task.Delay(200);
                var fresh = TopWindows(app.Class).FirstOrDefault(handle => !before.Contains(handle) && IsWindowVisible(handle));
                if (fresh != IntPtr.Zero && waited >= 1000)
                {
                    window = fresh;
                }
            }

            if (window == IntPtr.Zero)
            {
                if (app.Required)
                {
                    check(false, $"{app.Exe}：10 秒内没冒出新的 {app.Class} 窗口");
                }
                else
                {
                    note($"{app.Exe}：没冒出新的 {app.Class} 窗口（这台的它不是 UWP 的框），跳过");
                }

                EndOwn(process);
                continue;
            }

            try
            {
                // 不激活地露出来（最小化的资源管理器 UI Automation 里只有标题栏）、等它建好
                ShowWindow(window, 4 /* SW_SHOWNOACTIVATE */);
                await Task.Delay(2500);
                var watch = Stopwatch.StartNew();
                var read = await MenuReader.ReadAsync(window, includesPlain: false, withIcon: false, CancellationToken.None);
                if (read is null)
                {
                    check(false, $"{app.Exe}：读回 null");
                    continue;
                }

                var shortcuts = read.Reading.Shortcuts;
                int Count(MenuSource source) => shortcuts.Count(item => item.Source == source);
                var exe = Path.GetFileName(read.ExePath ?? "?");
                note($"{app.Exe}（{app.Class}）→ 认成 {exe}：共 {shortcuts.Count} 条（经典菜单 {Count(MenuSource.Classic)}、UIA 菜单栏 {Count(MenuSource.Automation)}、" +
                     $"自带的表 {Count(MenuSource.Catalog)}、窗口里的按钮 {Count(MenuSource.Control)}，UIA 看到带快捷键的按钮 {read.ButtonsSeen} 个、和表重的去掉了），" +
                     $"读完 {read.Reading.Finished}、读不了 {read.Reading.Unreadable}、{watch.ElapsedMilliseconds} ms");
                foreach (var item in shortcuts.Where(item => item.Source != MenuSource.Catalog).Take(12))
                {
                    note($"  {item.Source}：{item.Menu} › {item.DisplayTitle} [{item.Keys}]");
                }

                if (app.Required)
                {
                    check(shortcuts.Count > 0, $"{app.Exe}：读得出快捷键（{shortcuts.Count} 条）");
                }
                else
                {
                    // 计算器只看程序名认对没有（没有自带的表、按钮上不写快捷键，读到 0 条是对的）
                    note($"{app.Exe}：{shortcuts.Count} 条（只看程序名）");
                }
                check(read.Reading.Finished, $"{app.Exe}：在时限里读完");
                check(!string.Equals(exe, "ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase), $"{app.Exe}：程序名不是 ApplicationFrameHost（{exe}）");
                if (app.Buttons)
                {
                    check(read.ButtonsSeen > 0, $"{app.Exe}：UI Automation 读到窗口里带快捷键的按钮（{read.ButtonsSeen} 个）");
                }

                // 一次截几扇窗口（R358）：单独抓的那张和 DWM 报的边框差不过 2 像素、像一扇窗口，被挡住的那块才换得上。只比大小，不存图
                if (RecordingFrame.WindowBounds(window) is { } frame)
                {
                    using var alone = await WindowShadowShot.GrabAsync(window);
                    var fits = alone is not null && WindowGroup.Fits(WindowGroup.AlphaGrid(WindowShadowShot.Pixels(alone), alone.PixelWidth, alone.PixelHeight));
                    check(alone is not null && Math.Abs(alone.PixelWidth - (frame.Right - frame.Left)) <= 2 && Math.Abs(alone.PixelHeight - (frame.Bottom - frame.Top)) <= 2 && fits,
                        $"{app.Exe}：单独抓的 {alone?.PixelWidth}×{alone?.PixelHeight}，边框 {frame.Right - frame.Left}×{frame.Bottom - frame.Top}，像一扇窗口 {fits}");
                }

                // 资源管理器：留下来的按钮（「详细信息」这种单选的视图按钮）再走一趟找回来、按一下（Select；不发按键）
                if (app.Exe == "explorer.exe" && shortcuts.FirstOrDefault(item => item.Source == MenuSource.Control) is { } button)
                {
                    check(await MenuReader.PressAsync(window, button) == MenuReader.Pressed.Pressed, $"资源管理器：再走一趟找回「{button.Title}」按钮、按了");
                }
            }
            finally
            {
                PostMessageW(window, 0x0010 /* WM_CLOSE */, IntPtr.Zero, IntPtr.Zero);
                await Task.Delay(1500);
                EndOwn(process);
            }
        }

        // 关了窗口自己起的那个进程还在（记事本、画图的启动器）：只按这个 PID 结束
        static void EndOwn(Process? process)
        {
            try
            {
                if (process is { HasExited: false })
                {
                    process.Kill();
                }
            }
            catch (InvalidOperationException)
            {
                // 已经退了
            }
        }
    }

    private static async Task CaretAsync(string directory, Action<bool, string> check, Action<string> note)
    {
        const string Typed = "cap/";
        var folder = Path.GetFullPath(Path.Combine(directory, "KittyProbeCaret"));
        Directory.CreateDirectory(folder);
        var text = Path.Combine(folder, "caret.txt");
        File.WriteAllText(text, "第一行\r\n开头 " + Typed);
        string Page(string name, string body)
        {
            var path = Path.Combine(folder, name);
            File.WriteAllText(path, "<!DOCTYPE html><meta charset=utf-8><title>Kitty Tools 光标自检</title>" + body);
            return new Uri(path).AbsoluteUri;
        }

        var box = Page("box.html", $"<textarea id=t rows=5 cols=40 autofocus>第一行\n开头 {Typed}</textarea><script>t.focus();t.setSelectionRange(t.value.length,t.value.length)</script>");
        var rich = Page("rich.html", $"<div id=t contenteditable style='border:1px solid;padding:20px'>开头 {Typed}</div><script>t.focus();getSelection().selectAllChildren(t);getSelection().collapseToEnd()</script>");
        var chrome = @"C:\Program Files\Google\Chrome\Application\chrome.exe";
        string Browser(string url, string profile)
            => $"--user-data-dir=\"{Path.Combine(folder, profile)}\" --guest --disable-sync --no-first-run --no-default-browser-check --new-window \"{url}\"";
        foreach (var (name, exe, arguments, type, select) in new[]
                 {
                     ("记事本", "notepad.exe", $"\"{text}\"", "Notepad", true),
                     ("Chrome 输入框", chrome, Browser(box, "a"), "Chrome_WidgetWin_1", false),
                     ("Chrome 可编辑的正文", chrome, Browser(rich, "b"), "Chrome_WidgetWin_1", false),
                 })
        {
            var before = TopWindows(type);
            if (type == "Notepad" && before.Any(IsWindowVisible))
            {
                note($"{name}：用户开着，跳过");
                continue;
            }

            if (Path.IsPathRooted(exe) && !File.Exists(exe))
            {
                note($"{name}：没装，跳过");
                continue;
            }

            using var process = Process.Start(new ProcessStartInfo(exe, arguments) { UseShellExecute = true });
            var window = IntPtr.Zero;
            for (var waited = 0; waited < 15000 && window == IntPtr.Zero; waited += 200)
            {
                await Task.Delay(200);
                window = waited < 1000 ? IntPtr.Zero : TopWindows(type).FirstOrDefault(handle => !before.Contains(handle) && IsWindowVisible(handle));
            }

            try
            {
                await Task.Delay(2500);
                if (window != IntPtr.Zero && (IntPtr)Foreground.Get() != window)
                {
                    // 不用 Foreground.Restore：它拿不到时会点一下 Alt，自检不发按键
                    Windows.Win32.PInvoke.SetForegroundWindow(new HWND(window));
                    await Task.Delay(500);
                }

                if (window == IntPtr.Zero || (IntPtr)Foreground.Get() != window)
                {
                    note($"{name}：窗口没出来 / 没拿到前台，跳过");
                    continue;
                }

                if (select)
                {
                    check(await Task.Run(() => SnippetTyping.CaretToEndForProbe(0)), $"{name}：光标放到末尾");
                }

                // 第一次读要让那边把无障碍树建起来，单独记；后面几次才是平常的
                var times = new List<long>();
                string? read = null;
                for (var round = 0; round < 6 || (round < 60 && read != Typed); round++)
                {
                    var watch = Stopwatch.StartNew();
                    read = await Task.Run(() => SnippetTyping.BeforeCaretForProbe(Typed.Length));
                    times.Add(watch.ElapsedMilliseconds);
                    await Task.Delay(100);
                    if (round is 0 or 6 or 20 or 59)
                    {
                        note($"{name}：第 {round} 次之后，{await Task.Run(SnippetTyping.DescribeForProbe)}");
                    }
                }

                await WindowShot.SaveAsync(window, Path.Combine(directory, $"caret-{Array.IndexOf(new[] { "记事本", "Chrome 输入框", "Chrome 可编辑的正文" }, name)}.png"));
                check(read == Typed, $"{name}：读出光标前的 {Typed.Length} 个字（{(read is null ? "读不到" : read == Typed ? "对" : $"{read.Length} 个字、不对")}），{string.Join('、', times.Take(12))} ms、共 {times.Count} 次（一次最多等 300）");
                note($"{name}：{await Task.Run(SnippetTyping.DescribeForProbe)}");
                if (select)
                {
                    await Task.Run(() => SnippetTyping.CaretToEndForProbe(2));
                    await Task.Delay(200);
                    check(await Task.Run(() => SnippetTyping.BeforeCaretForProbe(Typed.Length)) is null, $"{name}：选着一段时给 null（不展开）");
                }
            }
            finally
            {
                if (window != IntPtr.Zero)
                {
                    PostMessageW(window, 0x0010 /* WM_CLOSE */, IntPtr.Zero, IntPtr.Zero);
                }

                await Task.Delay(1500);
                try
                {
                    if (process is { HasExited: false })
                    {
                        process.Kill(entireProcessTree: true);
                    }
                }
                catch (InvalidOperationException)
                {
                    // 已经退了
                }
            }
        }

        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            note("临时资料夹还占着，没删掉");
        }
    }

    /// <summary>这个类名的所有顶层窗口。</summary>
    private static HashSet<IntPtr> TopWindows(string className)
    {
        var result = new HashSet<IntPtr>();
        var after = IntPtr.Zero;
        while ((after = FindWindowExW(IntPtr.Zero, after, className, null)) != IntPtr.Zero && result.Count < 200)
        {
            result.Add(after);
        }

        return result;
    }

    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindowExW(IntPtr parent, IntPtr after, string? className, string? title);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr window, int command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(IntPtr window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [LibraryImport("user32.dll")]
    private static partial IntPtr CreateMenu();

    [LibraryImport("user32.dll")]
    private static partial IntPtr CreatePopupMenu();

    [LibraryImport("user32.dll", EntryPoint = "AppendMenuW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AppendMenuW(IntPtr menu, uint flags, nuint id, string? text);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetMenu(IntPtr window, IntPtr menu);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyMenu(IntPtr menu);
}
