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

namespace KittyTools;

internal static partial class PlatformProbe
{
    public const string ArgumentPrefix = "--platform-probe";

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
        return string.IsNullOrWhiteSpace(path) ? Path.Combine(Path.GetTempPath(), "kitty-platform-probe") : Path.GetFullPath(path);
    }

    public static async Task RunAsync(string directory)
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
        await Step("亮度", () => BrightnessAsync(Check, Note));
        await Step("经典菜单", () => ClassicMenuAsync(Check, Note));
        await Step("UI Automation 菜单", () => AutomationMenuAsync(Check, Note));
        await Step("正在播放", () => MediaAsync(Check, Note));
        await Step("无线电", () => RadiosAsync(Check, Note));
        await Step("动画表情包", () => EmojiPackAsync(Check, Note));
        await Step("资源管理器右键", () => ExplorerMenuAsync(Check, Note));
        await Step("移到回收站再撤销", () => RecycleAsync(directory, Check, Note));

        report.Append($"\n不对的：{failures}\n");
        File.WriteAllText(Path.Combine(directory, "report.md"), report.ToString());
        Log.Info($"platform-probe.done failures={failures}");
        Environment.Exit(failures == 0 ? 0 : 6);

        async Task Step(string name, Func<Task> body)
        {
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
