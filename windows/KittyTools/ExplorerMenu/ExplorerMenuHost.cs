// 插件「资源管理器右键」（PLAN-v33，照 mac 访达右键：KittyToolsFinder/FinderMenu.swift 画菜单、FinderMenu/FinderLink.swift 收动作，1407f417 起）。
// - Apply：添加了就把菜单写进 HKCU\Software\Classes（ExplorerMenuRules.Layout；先问一次系统 tar 能做什么），移除了删干净（只写 HKCU、不要管理员）；
//   设置改了（哪几项出现）、exe 换了地方（便携版挪了文件夹）就重写，没变不碰注册表。真的改了才 SHChangeNotify 让资源管理器重读。
//   写法（PLAN-v76）：要的先在原处改好，多出来的最后才删，一个键不成不连累别的，没写全过几秒再来——原来先整个删掉再写，写不成右键里就整组没了。
//   键名只有 Paths.RunValueName 一套：安装版和便携版写的是同一处，后打开的那个换上自己的路径，不会出两份；挪了位置、重装以后打开一次就对。
//   菜单项的名字跟界面语言（ExplorerMenuRules.Layout 里 T，PLAN-v37 E，同 mac 访达右键跟语言）：换了语言要重新打开，重新打开后第一次 Apply
//   _written 是 null，照样整个重写一遍，注册表里就是新语言的字。
// - 每一项三选一（PLAN-v45，mac 2026-12-09「访达右键下一版」）：Placement 读两个开关（显示不显示、放不放第一层），翻译关着时「翻译图中文字」、
//   截图关着时「钉到屏幕」、没有 tar 时压缩解压一律当「不显示」（Listed）；菜单图标跟着 FinderMenuIcons。设置页的预览读同一个 Placement。
// - 块 7 复查（PLAN-v45 §7.1）：每一项的图标是 ExplorerIcons 画好的彩色方块 .ico（IconValue）；「移动到 ▸」「复制到 ▸」列桌面、文档、下载、
//   最近选过的（FinderRecentFolders）、插着的 U 盘和外接盘（ListDrives：启动时问一次，之后隐藏窗口收到 WM_DEVICECHANGE 的插上 / 拔掉再问，
//   变了就重写菜单；同 mac 挂上、推出时跟着换），点了先核对送到的那个还在列着（Targets）。问 tar、列盘、画图标都在第一次写菜单之前（ProbeAsync）。
// - Receive：右键起的「KittyTools.exe --explorer 动作 "%1"」一样一个进程，都经单实例管道转到这里（第一个起来的那个自己的那份在 Pending），
//   攒 0.3 秒（ExplorerMenuRules.BatchMilliseconds：上一个转来之后这么久没有新的）合成一批再做。插件没添加时交过来的不做、说一声。
// - PLAN-v69（mac 0.12.1）：自己的脚本（ScriptLibrary.FinderScripts，issue #126）一个一项，读到了、改了、开关了都重写菜单（MenuScripts）；点了交给
//   LauncherModel.RunFromExplorer——只认脚本文件夹里读到的那几个，别人拼的命令行带别的路径不跑。选中时也能新建（选中一个文件夹在它里面，别的在
//   旁边）；图片「识别二维码」（默认不显示，只认码）；「拷贝路径」把快捷方式换成原身的；外接盘改名、换盘符后菜单跟着换（切到资源管理器时再问一遍盘，
//   最多 5 秒一次——改卷标不发 WM_DEVICECHANGE）。
// - 拷贝路径 / 名称、新建文本文件、拷贝图中文字在这里；移动复制在 ExplorerFiles，压缩解压在 ExplorerArchives，排队和进度在 ExplorerQueue，
//   对话框在 ExplorerDialogs。日志只记动作和个数，不记路径。
using System.Diagnostics;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using Windows.Win32.Foundation;

namespace KittyTools;

internal static partial class ExplorerMenuHost
{
    private const string Classes = @"Software\Classes";

    /// <summary>这一次启动就是右键起的（第一个进程自己那一样）：外壳起好、管道开了以后交给 Receive。</summary>
    public static ExplorerRequest? Pending { get; set; }

    /// <summary>这台电脑的 tar 能做什么（问出来之前、问不出来按 Windows 10 那一版）。</summary>
    public static TarCaps Caps { get; private set; } = TarCaps.Baseline;

    /// <summary>tar --version 问过了（设置页说「正在检查…」用）。</summary>
    public static bool Probed { get; private set; }

    /// <summary>系统里没有 tar.exe（被删了、精简版系统）：压缩解压那几项不出。</summary>
    public static bool TarMissing { get; private set; }

    /// <summary>问完 tar 了：设置页正看着就重画。</summary>
    public static event Action? Changed;

    public static string TarPath => Path.Combine(Environment.SystemDirectory, "tar.exe");

    private static bool _probing;
    private static bool _hooked;

    /// <summary>注册表里现在是哪一版（Layout 拼成的一串；空 = 删干净了；null = 这次启动还没碰过，或者上一次没写全、没删干净）。</summary>
    private static string? _written;

    /// <summary>上一次写 / 删怎么样（诊断包用，只有个数）。</summary>
    private static string _lastWrite = "not yet";

    /// <summary>没写全、没删干净过几秒再来（最多连着三次；成了清零，之后设置一改照样再试）。</summary>
    private static DispatcherQueueTimer? _retry;
    private static int _retries;

    /// <summary>插着的 U 盘、外接盘（「移动到 ▸」「复制到 ▸」里列的；ListDrives 问出来的，换上在 UI 线程）。</summary>
    private static IReadOnlyList<TransferTarget> _drives = Array.Empty<TransferTarget>();

    /// <summary>桌面、文档、下载在哪（这次运行里问一次：挪了位置的按挪过去的）。</summary>
    private static IReadOnlyList<TransferTarget>? _favorites;

    /// <summary>攒着的几批：动作 + 送到哪（移动到 / 复制到点的那个文件夹；别的是 null）→ 路径。</summary>
    private static readonly Dictionary<(string Action, string? To), List<string>> Batch = new();
    private static DispatcherQueueTimer? _timer;

    /// <summary>启动时、功能开关改了、设置改了：添加着就写（没变不写），移除了删掉。只在 UI 线程调。</summary>
    public static void Apply()
    {
        if (!_hooked)
        {
            _hooked = true;
            SettingsService.Changed += Apply;
            // 插上 / 拔掉 U 盘（隐藏窗口是顶层窗口，收得到 WM_DEVICECHANGE 的广播）
            HiddenWindow.Message += OnHiddenMessage;
            ScriptLibrary.Changed += () => _ = ScriptsChangedAsync();
            HotKeyBlocker.ForegroundChanged += _ => OnForegroundChanged();
        }

        if (!Features.IsOn(Feature.FinderMenu))
        {
            // 这次启动第一次看（_written 是 null）也删一遍：上次没来得及删的（闪退、被结束）不留着
            if (_written != string.Empty)
            {
                Settle(Remove() ? string.Empty : null);
            }

            return;
        }

        if (!Probed)
        {
            if (!_probing)
            {
                _probing = true;
                _ = ProbeAsync();
            }

            return;
        }

        Write();
    }

    /// <summary>问一次 tar --version（另起进程、在线程池里，几十毫秒），列一遍外接盘、缺的图标画好，再写菜单。</summary>
    private static async Task ProbeAsync()
    {
        _drives = DriveTargets(await Task.Run(() => ListDrives()));
        // 自己的脚本先读到（最多等 5 秒：另加的文件夹可能在断开的网络盘上）再写第一次：不然每次启动都先把上次那几项拿掉、再放回来
        if (Listed(ExplorerItem.Scripts))
        {
            await ScriptLibrary.RefreshAsync(TimeSpan.FromSeconds(5), () => ScriptLibrary.IsComplete);
        }

        await ExplorerIcons.EnsureAsync(ScriptEmoji());
        var (missing, text) = await Task.Run<(bool Missing, string? Text)>(() =>
        {
            if (!File.Exists(TarPath))
            {
                return (true, null);
            }

            try
            {
                var start = new ProcessStartInfo(TarPath)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
                start.ArgumentList.Add("--version");
                using var process = Process.Start(start);
                if (process is null)
                {
                    return (false, null);
                }

                var output = process.StandardOutput.ReadToEndAsync();
                process.StandardError.ReadToEnd();
                if (!process.WaitForExit(5000))
                {
                    process.Kill();
                    return (false, null);
                }

                return (false, output.Result);
            }
            catch (Exception ex)
            {
                Log.Warn($"explorer.tar-probe-failed {ex.GetType().Name}");
                return (false, null);
            }
        });
        TarMissing = missing;
        Caps = TarCaps.Parse(text) ?? TarCaps.Baseline;
        Probed = true;
        Log.Info($"explorer.tar missing={missing} version={Caps.Major}.{Caps.Minor} lzma={Caps.Lzma} bz2={Caps.Bz2} zstd={Caps.Zstd}");
        Changed?.Invoke();
        Apply();
    }

    /// <summary>某一项开没开（键同 mac finderMenu&lt;名字&gt;）。</summary>
    public static bool IsOn(ExplorerItem item) => IsOn(SettingsService.Current, item);

    public static void Set(ExplorerItem item, bool on)
    {
        Put(SettingsService.Current, item, on);
        SettingsService.Save();
    }

    /// <summary>读某一份设置（导出、导入用的那一份不一定是当前的）。</summary>
    public static bool IsOn(Settings settings, ExplorerItem item) => item switch
    {
        ExplorerItem.NewFile => settings.FinderMenuNewFile,
        ExplorerItem.CopyPath => settings.FinderMenuCopyPath,
        ExplorerItem.CopyName => settings.FinderMenuCopyName,
        ExplorerItem.CopyText => settings.FinderMenuCopyText,
        ExplorerItem.Transfer => settings.FinderMenuTransfer,
        ExplorerItem.Compress => settings.FinderMenuCompress,
        ExplorerItem.CopyTo => settings.FinderMenuCopyTo,
        ExplorerItem.TranslateText => settings.FinderMenuTranslateText,
        ExplorerItem.Pin => settings.FinderMenuPin,
        ExplorerItem.ScanCode => settings.FinderMenuScanCode,
        ExplorerItem.NewBeside => settings.FinderMenuNewBeside,
        ExplorerItem.Scripts => settings.FinderMenuScripts,
        ExplorerItem.CopyShellPath => settings.FinderMenuCopyShellPath,
        ExplorerItem.CopyStem => settings.FinderMenuCopyStem,
        _ => settings.FinderMenuExtract,
    };

    /// <summary>显示时放不放第一层（mac finderMenuTop&lt;名字&gt;；没存过按 ExplorerMenuRules.DefaultTop）。</summary>
    public static bool IsTop(Settings settings, ExplorerItem item)
        => settings.FinderMenuTop?.TryGetValue(ExplorerMenuRules.Key(item), out var top) == true ? top : ExplorerMenuRules.DefaultTop(item);

    /// <summary>改某一份设置的「放不放第一层」（不存）。</summary>
    public static void PutTop(Settings settings, ExplorerItem item, bool top)
    {
        settings.FinderMenuTop ??= new Dictionary<string, bool>(StringComparer.Ordinal);
        settings.FinderMenuTop[ExplorerMenuRules.Key(item)] = top;
    }

    /// <summary>
    /// 这一项此刻能不能有（右键菜单、设置页的预览和那一行都看它，同 mac「扩展、设置页、App 三处都看功能开关」）：归别的功能的——
    /// 翻译图中文字归「翻译」、钉到屏幕归「截图」（mac featureOn）——那个功能关着时没有；没有 tar 时没有压缩、解压。
    /// </summary>
    public static bool Listed(ExplorerItem item) => item switch
    {
        ExplorerItem.TranslateText => Features.IsOn(Feature.Translate),
        ExplorerItem.Pin => Features.IsOn(Feature.Screenshot),
        ExplorerItem.Compress or ExplorerItem.Extract => !TarMissing,
        // 自己的脚本归启动器的「脚本命令」
        ExplorerItem.Scripts => ScriptsOn,
        _ => true,
    };

    /// <summary>「脚本命令」开着（启动器开着、设置里没关）：关着时右键里没有自己的脚本，设置那一页说一声、带「去打开」。</summary>
    public static bool ScriptsOn => Features.IsOn(Feature.Launcher) && SettingsService.Current.LauncherScripts;

    /// <summary>现在列在右键里的脚本：读到的、开着的（开没开在「命令」表那份设置里，同 mac AppDelegate.finderScripts）。</summary>
    public static IReadOnlyList<ExplorerScript> MenuScripts()
    {
        if (!ScriptsOn)
        {
            return Array.Empty<ExplorerScript>();
        }

        var settings = LauncherCommandKeys.Settings;
        return ScriptLibrary.FinderScripts.Where(script => settings.IsOn(LauncherCommandKeys.ScriptId(script)))
            .Select(script => new ExplorerScript(script.Path, script.Title, script.Finder ?? Array.Empty<string>(),
                script.Icon is ScriptIcon.Emoji emoji ? ExplorerMenuRules.EmojiIcon(emoji.Text) : ExplorerMenuRules.ScriptIcon))
            .ToList();
    }

    private static List<string> ScriptEmoji()
        => MenuScripts().Select(script => script.Icon).Where(key => ExplorerMenuRules.EmojiOf(key) is not null).ToList();

    /// <summary>脚本读完一遍、有变化：新出现的表情图标画好，菜单跟着重写。</summary>
    private static async Task ScriptsChangedAsync()
    {
        if (!Probed || !Features.IsOn(Feature.FinderMenu))
        {
            return;
        }

        await ExplorerIcons.EnsureAsync(ScriptEmoji());
        Apply();
        Changed?.Invoke();
    }

    /// <summary>现在放哪（右键菜单和设置页的预览都读它）：设置里的三选一，这台电脑上此刻不能有的（Listed）当「不显示」。</summary>
    public static ExplorerPlacement Placement(ExplorerItem item) => Listed(item) ? SettingPlacement(item) : ExplorerPlacement.Off;

    /// <summary>设置里存的三选一（设置页的选单显示它）。</summary>
    public static ExplorerPlacement SettingPlacement(ExplorerItem item)
        => ExplorerMenuRules.Placement(IsOn(SettingsService.Current, item), IsTop(SettingsService.Current, item));

    /// <summary>
    /// 设置页改了一项放哪（同 mac ItemToggle.placement 的 set）：只写变了的那个键（同步不会把没变的当成刚改的）；
    /// 关掉时不动放哪，再打开回到原来那一层。
    /// </summary>
    public static void SetPlacement(ExplorerItem item, ExplorerPlacement placement)
    {
        var settings = SettingsService.Current;
        var on = placement != ExplorerPlacement.Off;
        if (IsOn(settings, item) != on)
        {
            Put(settings, item, on);
        }

        if (on && IsTop(settings, item) != (placement == ExplorerPlacement.Top))
        {
            PutTop(settings, item, placement == ExplorerPlacement.Top);
        }

        SettingsService.Save();
    }

    /// <summary>改某一份设置（不存）。</summary>
    public static void Put(Settings settings, ExplorerItem item, bool on)
    {
        switch (item)
        {
            case ExplorerItem.NewFile:
                settings.FinderMenuNewFile = on;
                break;
            case ExplorerItem.CopyPath:
                settings.FinderMenuCopyPath = on;
                break;
            case ExplorerItem.CopyName:
                settings.FinderMenuCopyName = on;
                break;
            case ExplorerItem.CopyText:
                settings.FinderMenuCopyText = on;
                break;
            case ExplorerItem.Transfer:
                settings.FinderMenuTransfer = on;
                break;
            case ExplorerItem.Compress:
                settings.FinderMenuCompress = on;
                break;
            case ExplorerItem.CopyTo:
                settings.FinderMenuCopyTo = on;
                break;
            case ExplorerItem.TranslateText:
                settings.FinderMenuTranslateText = on;
                break;
            case ExplorerItem.Pin:
                settings.FinderMenuPin = on;
                break;
            case ExplorerItem.ScanCode:
                settings.FinderMenuScanCode = on;
                break;
            case ExplorerItem.NewBeside:
                settings.FinderMenuNewBeside = on;
                break;
            case ExplorerItem.Scripts:
                settings.FinderMenuScripts = on;
                break;
            case ExplorerItem.CopyShellPath:
                settings.FinderMenuCopyShellPath = on;
                break;
            case ExplorerItem.CopyStem:
                settings.FinderMenuCopyStem = on;
                break;
            default:
                settings.FinderMenuExtract = on;
                break;
        }
    }

    private static void Write()
    {
        var keys = ExplorerMenuRules.Layout(Paths.RunValueName, Paths.ProductName, Paths.ExecutablePath, Placement,
            TarArchives.Writable(Caps).Contains(ArchiveFormat.SevenZip), TarArchives.ExtractExtensions(Caps), Targets(),
            SettingsService.Current.FinderMenuIcons ? IconValue : null, MenuScripts());
        var signature = string.Join('\n', keys.SelectMany(key => key.Values.Select(pair => key.Path + "|" + pair.Key + "=" + pair.Value)));
        if (signature == _written)
        {
            return;
        }

        var changed = false;
        var failed = 0;
        try
        {
            using var classes = Registry.CurrentUser.CreateSubKey(Classes, writable: true);
            foreach (var key in keys)
            {
                try
                {
                    changed |= WriteKey(classes, key);
                }
                catch (Exception ex)
                {
                    failed++;
                    Log.Warn($"explorer.menu-write-failed {ex.GetType().Name}");
                }
            }
        }
        catch (Exception ex)
        {
            failed++;
            Log.Warn($"explorer.menu-open-failed {ex.GetType().Name}");
        }

        var swept = Sweep(ExplorerMenuRules.Kept(keys));
        changed |= swept.Changed;
        failed += swept.Failed;
        _lastWrite = $"{keys.Count} keys, {failed} failed";
        Log.Info($"explorer.menu-written keys={keys.Count} failed={failed} changed={changed}");
        if (changed)
        {
            Notify();
        }

        Settle(failed == 0 ? signature : null);
    }

    /// <summary>记下注册表里现在是哪一版；null = 没写全、没删干净：过 3 秒再来一遍，连着三次还不成就等下一次设置改了、重新打开。</summary>
    private static void Settle(string? signature)
    {
        _written = signature;
        if (signature is not null)
        {
            _retries = 0;
            return;
        }

        if (_retries >= 3)
        {
            return;
        }

        _retries++;
        if (_retry is null)
        {
            _retry = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _retry.Interval = TimeSpan.FromSeconds(3);
            _retry.IsRepeating = false;
            _retry.Tick += (_, _) => Apply();
        }

        _retry.Start();
    }

    /// <summary>一个键照 key 写好：值一样的不写，多出来的值去掉；返回动没动。</summary>
    private static bool WriteKey(RegistryKey classes, MenuKey key)
    {
        using var sub = classes.CreateSubKey(key.Path, writable: true);
        var changed = false;
        foreach (var name in sub.GetValueNames().Where(name => !key.Values.Keys.Contains(name, StringComparer.OrdinalIgnoreCase)))
        {
            sub.DeleteValue(name, throwOnMissingValue: false);
            changed = true;
        }

        foreach (var (name, value) in key.Values)
        {
            if (sub.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is not string old || old != value)
            {
                sub.SetValue(name, value, RegistryValueKind.String);
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>删掉三处的菜单（插件移除、卸载时；UninstallCleanup 在 WinUI 之前调，这里不碰设置和界面）。</summary>
    public static bool Remove()
    {
        var (changed, failed) = Sweep(new HashSet<string>());
        _lastWrite = $"removed, {failed} failed";
        if (changed)
        {
            Notify();
        }

        return failed == 0;
    }

    /// <summary>
    /// 三处 shell 下我们写的（第一层的一项一个动词、「Kitty Tools ▸」，还有 0.6.0 之前全收在一个「verb」下面的那种，ExplorerMenuRules.IsOurs）里，
    /// 不在 kept 里的删掉；一个删不掉的记着、接着删别的。别的软件的不碰。
    /// </summary>
    private static (bool Changed, int Failed) Sweep(HashSet<string> kept)
    {
        var changed = false;
        var failed = 0;
        foreach (var context in Enum.GetValues<ExplorerMenuRules.Context>())
        {
            var path = ExplorerMenuRules.ShellKey(context);
            try
            {
                using var shell = Registry.CurrentUser.OpenSubKey(Classes + "\\" + path, writable: true);
                if (shell is not null)
                {
                    Sweep(shell, path, kept, top: true, ref changed, ref failed);
                }
            }
            catch (Exception ex)
            {
                failed++;
                Log.Warn($"explorer.menu-remove-failed {ex.GetType().Name}");
            }
        }

        return (changed, failed);
    }

    private static void Sweep(RegistryKey parent, string path, HashSet<string> kept, bool top, ref bool changed, ref int failed)
    {
        foreach (var name in parent.GetSubKeyNames().Where(name => !top || ExplorerMenuRules.IsOurs(name, Paths.RunValueName)))
        {
            var full = path + "\\" + name;
            try
            {
                if (!kept.Contains(full))
                {
                    parent.DeleteSubKeyTree(name, throwOnMissingSubKey: false);
                    changed = true;
                    continue;
                }

                using var sub = parent.OpenSubKey(name, writable: true);
                if (sub is not null)
                {
                    Sweep(sub, full, kept, top: false, ref changed, ref failed);
                }
            }
            catch (Exception ex)
            {
                failed++;
                Log.Warn($"explorer.menu-remove-failed {ex.GetType().Name}");
            }
        }
    }

    // MARK: 诊断包（PLAN-v76，mac finderExtensionLines）

    /// <summary>「Explorer menu」一节里 App 自己知道的（UI 线程上调）：添加没添加、系统 tar、上一次写得怎么样。</summary>
    public static IReadOnlyList<string> DiagnosticsState() => new[]
    {
        $"added: {(Features.IsOn(Feature.FinderMenu) ? "yes" : "no")}",
        $"tar: {(!Probed ? "not checked" : TarMissing ? "missing" : $"{Caps.Major}.{Caps.Minor}")}",
        "last write: " + _lastWrite,
    };

    /// <summary>注册表里实际登记着的（线程池里调）；读不了写 unknown 和错误的种类。只有数字，不带路径（Core DiagnosticsPackage.ExplorerMenu）。</summary>
    public static IReadOnlyList<string> Registered()
    {
        try
        {
            var found = new List<MenuEntry>();
            foreach (var context in Enum.GetValues<ExplorerMenuRules.Context>())
            {
                using var shell = Registry.CurrentUser.OpenSubKey(Classes + "\\" + ExplorerMenuRules.ShellKey(context));
                if (shell is null)
                {
                    continue;
                }

                // Dev 版、自检写的也是 KittyTools 开头：算「别的名字的」
                foreach (var name in shell.GetSubKeyNames().Where(name => name.StartsWith("KittyTools", StringComparison.OrdinalIgnoreCase)))
                {
                    var commands = new List<string>();
                    Commands(shell, name, commands);
                    found.Add(new MenuEntry(context, ExplorerMenuRules.IsOurs(name, Paths.RunValueName), commands));
                }
            }

            return DiagnosticsPackage.ExplorerMenu(found, Paths.ExecutablePath, File.Exists);
        }
        catch (Exception ex)
        {
            return new[] { $"registered: unknown ({ex.GetType().Name})" };
        }
    }

    /// <summary>这个键和它下面所有 command 键里的命令行。</summary>
    private static void Commands(RegistryKey parent, string name, List<string> commands)
    {
        using var key = parent.OpenSubKey(name);
        if (key is null)
        {
            return;
        }

        if (string.Equals(name, "command", StringComparison.OrdinalIgnoreCase) && key.GetValue(null) is string command)
        {
            commands.Add(command);
        }

        foreach (var child in key.GetSubKeyNames())
        {
            Commands(key, child, commands);
        }
    }

    /// <summary>告诉资源管理器关联变了（SHCNE_ASSOCCHANGED）：开着的窗口里右键也跟上。</summary>
    private static void Notify() => SHChangeNotify(0x08000000 /* SHCNE_ASSOCCHANGED */, 0 /* SHCNF_IDLIST */, IntPtr.Zero, IntPtr.Zero);

    // MARK: 图标、移动到 / 复制到列的文件夹和盘

    /// <summary>
    /// 图标的键 → 注册表里的 Icon 值：每一项、「自定菜单…」「选择文件夹…」是 ExplorerIcons 画好的 .ico（没画成的用 App 图标），「Kitty Tools ▸」是 App 图标；
    /// 桌面、文档、下载用系统自己那个文件夹的图标（它们 desktop.ini 里写的 imageres.dll 那几个），最近选过的是文件夹图标，盘是系统的盘图标（同 mac 用访达的图标）。
    /// </summary>
    private static string? IconValue(string key) => key switch
    {
        ExplorerMenuRules.GroupIcon => Paths.ExecutablePath + ",0",
        "Desktop" => SystemIcon("imageres.dll", -183),
        "Documents" => SystemIcon("imageres.dll", -112),
        "Downloads" => SystemIcon("imageres.dll", -184),
        ExplorerMenuRules.FolderIcon => StockIcon(3 /* SIID_FOLDER */),
        "DriveRemovable" => StockIcon(7 /* SIID_DRIVEREMOVE */),
        "DriveFixed" => StockIcon(8 /* SIID_DRIVEFIXED */),
        _ => File.Exists(ExplorerIcons.PathOf(key)) ? ExplorerIcons.PathOf(key) : Paths.ExecutablePath + ",0",
    };

    private static string SystemIcon(string file, int id) => Path.Combine(Environment.SystemDirectory, file) + "," + id;

    private static readonly Dictionary<uint, string?> StockIcons = new();

    /// <summary>系统某一种图标在哪个文件的第几个（SHGetStockIconInfo 的 SHGSI_ICONLOCATION，不取图标本身）；问不到不带图标。</summary>
    private static unsafe string? StockIcon(uint id)
    {
        if (!StockIcons.TryGetValue(id, out var value))
        {
            var info = new StockIconInfo { Size = (uint)sizeof(StockIconInfo) };
            value = SHGetStockIconInfo(id, 0 /* SHGSI_ICONLOCATION */, &info) == 0
                ? new string(info.Path) + "," + info.Icon
                : null;
            StockIcons[id] = value;
        }

        return value;
    }

    /// <summary>「移动到 ▸」「复制到 ▸」现在列哪几个（写菜单、点了核对都用它；同 mac FileMoves.folders + 外接盘）。</summary>
    internal static IReadOnlyList<TransferTarget> Targets()
        => ExplorerMenuRules.TransferTargets(_favorites ??= Favorites(), SettingsService.Current.FinderRecentFolders, _drives);

    /// <summary>桌面、文档、下载（同 mac finderTransferDefault；mac 能在设置里改这一组，Windows 没有那一组设置，固定这三个）。</summary>
    private static List<TransferTarget> Favorites()
    {
        var list = new List<TransferTarget>();
        foreach (var (id, title, icon) in new[]
                 {
                     (new Guid("B4BFCC3A-DB2C-424C-B029-7FE99A87C641"), T("桌面"), "Desktop"),
                     (new Guid("FDD39AD0-238F-46AF-ADB4-6C85480369C7"), T("文档"), "Documents"),
                     (new Guid("374DE290-123F-4565-9164-39C4925E467B"), T("下载"), "Downloads"),
                 })
        {
            var copy = id;
            if (SHGetKnownFolderPath(ref copy, 0, IntPtr.Zero, out var pointer) != 0 || pointer == IntPtr.Zero)
            {
                continue;
            }

            try
            {
                if (Marshal.PtrToStringUni(pointer) is { Length: > 0 } path)
                {
                    list.Add(new TransferTarget(title, path, icon));
                }
            }
            finally
            {
                Marshal.FreeCoTaskMem(pointer);
            }
        }

        return list;
    }

    /// <summary>
    /// 用「选择文件夹…」选了一个（ExplorerFiles）：记进最近选过的（这台电脑自己的，不导出、不同步，同 mac finderRecentFolders 不注册默认值），
    /// 存了设置菜单就跟着重写。
    /// </summary>
    public static void RememberFolder(string folder)
    {
        var settings = SettingsService.Current;
        var list = ExplorerMenuRules.RecentFolders(settings.FinderRecentFolders, folder);
        if (settings.FinderRecentFolders is { } old && old.SequenceEqual(list, StringComparer.Ordinal))
        {
            return;
        }

        settings.FinderRecentFolders = list;
        SettingsService.Save();
    }

    /// <summary>
    /// 插上 / 拔掉东西（WM_DEVICECHANGE 的 DBT_DEVICEARRIVAL / DBT_DEVICEREMOVECOMPLETE）：再列一遍盘（插件移除着也列，几毫秒；再添加时不用重问，
    /// 变了 Apply 也只在添加着时写）。
    /// </summary>
    private static void OnHiddenMessage(uint message, WPARAM wParam, LPARAM lParam)
    {
        if (message == 0x0219 && (uint)wParam.Value is 0x8000 or 0x8004 && Probed)
        {
            _ = RefreshDrivesAsync();
        }
    }

    /// <summary>上一次因为切到资源管理器问盘的时刻、正在问。</summary>
    private static long _drivesAskedAt;
    private static bool _askingDrives;

    /// <summary>问着的时候又插上 / 拔掉了：问完再问一遍。</summary>
    private static bool _askDrivesAgain;

    /// <summary>
    /// 换了前台（切到资源管理器）：再问一遍盘（在里面改了 U 盘的名字、换了盘符，系统不通知我们；没有列着外接盘时不问），再读一遍脚本文件夹
    /// （刚改的、刚加的脚本下一次右键就有，mac 访达到前台时同样）。都在后台，最多 5 秒一次，插件移除着时不做。
    /// </summary>
    private static void OnForegroundChanged()
    {
        if (!Probed || !Features.IsOn(Feature.FinderMenu) || Environment.TickCount64 - _drivesAskedAt < 5000)
        {
            return;
        }

        _drivesAskedAt = Environment.TickCount64;
        if (_drives.Count > 0)
        {
            _ = RefreshDrivesAsync();
        }

        if (ScriptsOn)
        {
            ScriptLibrary.Refresh();
        }
    }

    private static async Task RefreshDrivesAsync()
    {
        if (_askingDrives)
        {
            _askDrivesAgain = true;
            return;
        }

        _askingDrives = true;
        try
        {
            do
            {
                _askDrivesAgain = false;
                var drives = DriveTargets(await Task.Run(() => ListDrives()));
                if (!drives.SequenceEqual(_drives))
                {
                    _drives = drives;
                    Log.Info($"explorer.drives count={drives.Count}");
                    Apply();
                }
            }
            while (_askDrivesAgain);
        }
        finally
        {
            _askingDrives = false;
        }
    }

    /// <summary>
    /// 插着的 U 盘和外接盘（线程池里调；同 mac isExternalVolume）：不是系统盘、写得了、准备好了（读卡器里没卡的不算），
    /// 可移动的盘（U 盘、存储卡）都算，固定盘只算接在 USB、1394、SD 上的（移动硬盘；内置盘、挂上的 VHD 不算——同 mac 不列磁盘映像）。
    /// 网络盘、光驱不碰（不去问卡住的网络盘）。只给盘符、卷标、是不是可移动的，菜单里的名字在 UI 线程上拼（DriveTargets）。
    /// </summary>
    private static List<(string Root, string Label, bool Removable)> ListDrives()
    {
        var system = Path.GetPathRoot(Environment.SystemDirectory) ?? string.Empty;
        var list = new List<(string, string, bool)>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                // DriveType 只问 GetDriveType，不碰盘本身
                var root = drive.Name;
                var removable = drive.DriveType == DriveType.Removable;
                if (string.Equals(root, system, StringComparison.OrdinalIgnoreCase) || root.Length < 2 ||
                    !(removable || (drive.DriveType == DriveType.Fixed && IsExternalBus(root))))
                {
                    continue;
                }

                // IsReady 先看（读卡器里没卡时不弹「驱动器中没有磁盘」，.NET 替它关了严重错误框），再看是不是只读的卷
                if (!drive.IsReady ||
                    !GetVolumeInformation(root, IntPtr.Zero, 0, IntPtr.Zero, IntPtr.Zero, out var flags, IntPtr.Zero, 0) ||
                    (flags & 0x00080000 /* FILE_READ_ONLY_VOLUME */) != 0)
                {
                    continue;
                }

                list.Add((root, drive.VolumeLabel, removable));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 问的这一刻被拔掉了
            }
        }

        return list;
    }

    /// <summary>盘在菜单里的名字：同资源管理器「卷标 (E:)」，没有卷标时「U 盘 (E:)」「本地磁盘 (E:)」。</summary>
    private static IReadOnlyList<TransferTarget> DriveTargets(List<(string Root, string Label, bool Removable)> drives)
        => drives.Select(drive => new TransferTarget(
            $"{(drive.Label.Length > 0 ? drive.Label : drive.Removable ? T("U 盘") : T("本地磁盘"))} ({drive.Root[..2]})",
            drive.Root, drive.Removable ? "DriveRemovable" : "DriveFixed")).ToList();

    /// <summary>
    /// 固定盘是不是接在外面的总线上（IOCTL_STORAGE_QUERY_PROPERTY 的 StorageDeviceProperty，STORAGE_DEVICE_DESCRIPTOR 偏移 28 的 BusType）：
    /// USB 7、1394 4、SD 0xC、MMC 0xD。打开卷不要读写权限、不要管理员。
    /// ponytail: 雷电接的 NVMe 盒子报 NVMe（同内置盘），认不出来、不列；要列得再看 RemovableMedia / 热插拔策略。
    /// </summary>
    private static bool IsExternalBus(string root)
    {
        using var volume = CreateFile(@"\\.\" + root[..2], 0, 3 /* FILE_SHARE_READ | FILE_SHARE_WRITE */, IntPtr.Zero, 3 /* OPEN_EXISTING */, 0, IntPtr.Zero);
        if (volume.IsInvalid)
        {
            return false;
        }

        // STORAGE_PROPERTY_QUERY：PropertyId 0 = StorageDeviceProperty，QueryType 0 = PropertyStandardQuery
        var query = new byte[12];
        var output = new byte[1024];
        if (!DeviceIoControl(volume, 0x002D1400 /* IOCTL_STORAGE_QUERY_PROPERTY */, query, query.Length, output, output.Length, out var returned, IntPtr.Zero) ||
            returned < 32)
        {
            return false;
        }

        return System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(output.AsSpan(28)) is 4 or 7 or 0xC or 0xD;
    }

    // MARK: 收请求

    /// <summary>外壳起好、管道开了：这次启动自己带来的那一样也交进来。</summary>
    public static void ReceivePending()
    {
        if (Pending is { } request)
        {
            Pending = null;
            Receive(request);
        }
    }

    /// <summary>管道转来的一份（UI 线程）：并进同一个动作的那一批，0.3 秒没有新的就做。</summary>
    public static void Receive(ExplorerRequest request)
    {
        if (!Batch.TryGetValue((request.Action, request.To), out var paths))
        {
            Batch[(request.Action, request.To)] = paths = new List<string>();
        }

        foreach (var path in request.Paths)
        {
            if (paths.Count < ExplorerMenuRules.MaxItems + 1 && !paths.Contains(path, StringComparer.OrdinalIgnoreCase))
            {
                paths.Add(path);
            }
        }

        if (_timer is null)
        {
            _timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _timer.Interval = TimeSpan.FromMilliseconds(ExplorerMenuRules.BatchMilliseconds);
            _timer.IsRepeating = false;
            _timer.Tick += (_, _) => Flush();
        }

        _timer.Stop();
        _timer.Start();
    }

    private static void Flush()
    {
        var batch = Batch.ToList();
        Batch.Clear();
        foreach (var ((action, to), paths) in batch)
        {
            Run(action, to, paths);
        }
    }

    private static void Run(string action, string? to, List<string> paths)
    {
        Log.Info($"explorer.run {action} count={paths.Count}");
        if (!Features.IsOn(Feature.FinderMenu))
        {
            NoticeHost.Show(T("资源管理器右键没添加"), T("在 设置 › 插件 里添加后再用"), NoticeTone.Warning, NoticeActions.AppSettings("plugins"));
            Apply();
            return;
        }

        if (paths.Count > ExplorerMenuRules.MaxItems)
        {
            NoticeHost.Show(T("一次最多 {0} 项", ExplorerMenuRules.MaxItems), T("少选一些再右键"), NoticeTone.Warning);
            return;
        }

        if (action == ExplorerMenuRules.Customize)
        {
            // 「自定菜单…」：落到 设置 › 资源管理器右键「右键菜单」那一组、描一圈（同 mac FinderLink.customize → SettingsItem.finderItems）
            ShellRuntime.Instance?.ShowSettingsItem("finderMenu.items");
            return;
        }

        if (action is ExplorerMenuRules.Script or ExplorerMenuRules.ScriptHere && !ScriptsOn)
        {
            NoticeHost.Show(T("这一项没做成"), T("「脚本命令」在 Kitty Tools 里关着"), NoticeTone.Warning);
            Apply();
            return;
        }

        if (ItemFor(action) is { } item && !IsOn(item))
        {
            // 菜单还没跟上设置（刚关掉这一项）：同 mac 那一句
            NoticeHost.Show(T("这一项没做成"), T("设置刚改过的话，再右键一次"), NoticeTone.Warning);
            Apply();
            return;
        }

        switch (action)
        {
            case ExplorerMenuRules.CopyPath or ExplorerMenuRules.CopyShellPath:
                _ = CopyPathsAsync(paths, shell: action == ExplorerMenuRules.CopyShellPath);
                break;
            case ExplorerMenuRules.NewBeside:
                _ = NewBesideAsync(paths);
                break;
            case ExplorerMenuRules.ScanCode:
                _ = CopyFromImagesAsync(paths, onlyCodes: true);
                break;
            case ExplorerMenuRules.Script or ExplorerMenuRules.ScriptHere when to is { } script:
                LauncherModel.Instance?.RunFromExplorer(script, paths, blank: action == ExplorerMenuRules.ScriptHere);
                break;
            case ExplorerMenuRules.CopyName:
                var names = ExplorerMenuRules.NameText(paths);
                Copy(names, T("已拷贝名称"), paths.Count == 1 ? names : T("{0} 个名称", paths.Count));
                break;
            case ExplorerMenuRules.CopyStem:
                _ = CopyStemsAsync(paths);
                break;
            case ExplorerMenuRules.NewText:
                NewTextFile(paths[0]);
                break;
            case ExplorerMenuRules.CopyText:
                _ = CopyFromImagesAsync(paths, onlyCodes: false);
                break;
            case ExplorerMenuRules.MoveTo or ExplorerMenuRules.CopyTo when to is { } folder:
                // 子菜单里列的那一个：只认现在还列着的（同 mac parse 只认常用文件夹和插着的外接盘；拔掉了的盘、别人拼的命令行不认）
                if (!Targets().Any(target => ExplorerMenuRules.SameFolder(target.Path, folder)))
                {
                    NoticeHost.Show(T("这一项没做成"), T("设置刚改过的话，再右键一次"), NoticeTone.Warning);
                    Apply();
                    break;
                }

                _ = ExplorerFiles.TransferToAsync(paths, action == ExplorerMenuRules.MoveTo, folder);
                break;
            case ExplorerMenuRules.MoveTo or ExplorerMenuRules.CopyTo:
                // 「选择文件夹…」
                _ = ExplorerFiles.ChooseAndTransferAsync(paths, move: action == ExplorerMenuRules.MoveTo);
                break;
            case ExplorerMenuRules.Zip:
                _ = ExplorerArchives.CompressAsync(paths, new ExplorerArchives.Choice(ArchiveFormat.Zip));
                break;
            case ExplorerMenuRules.TarGz:
                _ = ExplorerArchives.CompressAsync(paths, new ExplorerArchives.Choice(ArchiveFormat.TarGz));
                break;
            case ExplorerMenuRules.SevenZip:
                _ = ExplorerArchives.CompressAsync(paths, new ExplorerArchives.Choice(ArchiveFormat.SevenZip));
                break;
            case ExplorerMenuRules.CompressMore:
                _ = ExplorerArchives.CompressWithOptionsAsync(paths);
                break;
            case ExplorerMenuRules.ExtractHere:
                ExplorerArchives.Extract(paths, into: null);
                break;
            case ExplorerMenuRules.ExtractTo:
                _ = ExplorerArchives.ChooseAndExtractAsync(paths);
                break;
            case ExplorerMenuRules.TranslateText:
                // 只选一张图时才出（MultiSelectModel = Single）；级联里那个不管用时交过来几张也只翻第一张（同 mac）
                _ = TranslateImageTextAsync(paths[0]);
                break;
            case ExplorerMenuRules.Pin:
                _ = PinImagesAsync(paths);
                break;
        }
    }

    private static ExplorerItem? ItemFor(string action) => action switch
    {
        ExplorerMenuRules.CopyPath => ExplorerItem.CopyPath,
        ExplorerMenuRules.CopyName => ExplorerItem.CopyName,
        ExplorerMenuRules.CopyShellPath => ExplorerItem.CopyShellPath,
        ExplorerMenuRules.CopyStem => ExplorerItem.CopyStem,
        ExplorerMenuRules.CopyText => ExplorerItem.CopyText,
        ExplorerMenuRules.NewText => ExplorerItem.NewFile,
        ExplorerMenuRules.NewBeside => ExplorerItem.NewBeside,
        ExplorerMenuRules.ScanCode => ExplorerItem.ScanCode,
        ExplorerMenuRules.Script or ExplorerMenuRules.ScriptHere => ExplorerItem.Scripts,
        ExplorerMenuRules.MoveTo => ExplorerItem.Transfer,
        ExplorerMenuRules.CopyTo => ExplorerItem.CopyTo,
        ExplorerMenuRules.TranslateText => ExplorerItem.TranslateText,
        ExplorerMenuRules.Pin => ExplorerItem.Pin,
        ExplorerMenuRules.ExtractHere or ExplorerMenuRules.ExtractTo => ExplorerItem.Extract,
        ExplorerMenuRules.Zip or ExplorerMenuRules.TarGz or ExplorerMenuRules.SevenZip or ExplorerMenuRules.CompressMore => ExplorerItem.Compress,
        _ => null,
    };

    // MARK: 拷贝、新建

    /// <summary>拷进剪贴板、记进剪贴板历史（mac Paster.write(record: true)），底部说一声（拷贝是转一手做的，资源管理器那边看不出成没成）。</summary>
    private static void Copy(string text, string title, string detail, NoticeTone tone = NoticeTone.Success, NoticeAction[]? actions = null)
    {
        if (!ClipboardWriter.WriteText(text))
        {
            NoticeHost.Show(T("没能拷贝"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
            return;
        }

        ClipboardService.Instance?.MarkOwnWrite();
        ClipboardService.Instance?.Store.RecordOwnText(text);
        NoticeHost.Show(title, LauncherText.MiddleEllipsis(detail, 80), tone, actions ?? Array.Empty<NoticeAction>());
    }

    /// <summary>
    /// 「拷贝路径」：快捷方式换成它的原身（mac copyPaths，issue #129：.lnk 自己的路径在终端、编辑器里用不了）；找不到原身的照给它自己的、说一声。
    /// 在线程池里解（快捷方式可能在网络盘上）。shell：「拷贝路径（终端写法）」，写法不同、别的一样。
    /// </summary>
    private static async Task CopyPathsAsync(List<string> paths, bool shell = false)
    {
        var (resolved, found, lost) = await Task.Run(() =>
        {
            var list = new List<string>(paths.Count);
            var hits = 0;
            var misses = 0;
            foreach (var path in paths)
            {
                if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
                {
                    list.Add(path);
                    continue;
                }

                string? target = null;
                try
                {
                    target = Shortcuts.ResolveTarget(path) is { Length: > 0 } raw ? Environment.ExpandEnvironmentVariables(raw) : null;
                }
                catch (Exception ex)
                {
                    Log.Warn($"explorer.shortcut-failed {ex.GetType().Name}");
                }

                if (target is not null && Exists(target))
                {
                    list.Add(target);
                    hits++;
                }
                else
                {
                    list.Add(path);
                    misses++;
                }
            }

            return (list, hits, misses);
        });
        var title = shell && found == 0 && lost == 0 ? T("已拷贝终端写法的路径") : ExplorerMenuRules.CopiedPathTitle(paths.Count, found, lost);
        Copy(shell ? ExplorerMenuRules.ShellText(resolved) : ExplorerMenuRules.PathText(resolved), title, lost > 0 ? T("找不到原身") : ExplorerMenuRules.CopiedDetail(resolved, "路径"),
            lost > 0 ? NoticeTone.Warning : NoticeTone.Success);
    }

    /// <summary>「拷贝名称（不带扩展名）」：是不是文件夹要看盘，在线程池里（几千样、网络盘上不卡）。</summary>
    private static async Task CopyStemsAsync(List<string> paths)
    {
        var stems = await Task.Run(() => ExplorerMenuRules.StemText(paths, Directory.Exists, IsKnownExtension));
        Copy(stems, T("已拷贝名称"), paths.Count == 1 ? stems : T("{0} 个名称", paths.Count));
    }

    /// <summary>系统认得的扩展名（注册表里登记过「.docx」）：不带扩展名时只去掉这种。</summary>
    private static bool IsKnownExtension(string extension)
    {
        try
        {
            using var key = Registry.ClassesRoot.OpenSubKey(extension);
            return key is not null;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or IOException or ArgumentException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>选中时「在旁边新建文本文件」「新建文本文件到这个文件夹」：选中一个文件夹建在它里面，别的建在第一样旁边。</summary>
    private static async Task NewBesideAsync(List<string> paths)
    {
        var folder = await Task.Run(() => ExplorerMenuRules.BesideFolder(paths, Directory.Exists));
        if (folder is not null)
        {
            NewTextFile(folder);
        }
    }

    /// <summary>「拷贝图中文字」一次最多几张（Windows 自带的识字一张要一两秒）；「识别二维码」只认码，同 mac 50 张。</summary>
    private const int MaxTextImages = 20;
    private const int MaxCodeImages = 50;

    /// <summary>
    /// 「拷贝图中文字」「识别二维码」（mac copyRecognizedText(inFiles:onlyCodes:)，2026-11-17 拍板 C1、issue #109）：排进右键那条队（ExplorerQueue），
    /// 超过 1 秒挂「正在识别…」带「3/12」的进度和「停止」，停了什么都不拷。一张张来：先认码（有二维码 / 条码就是它的内容），没有码才识字
    /// （onlyCodes 不识字）；几张图的字之间空一行，几个码一个一行。没能读的（读不了、太大、还没从云盘下载、识字出错）、超过一次最多几张的
    /// 都写在结果里，不悄悄跳过。只认码、正好认出一个网址时提示上多一个「打开 域名」，点了才打开（码是别人给的，不自动开）。
    /// ponytail: 转正走 ImageCodec.AnyToPngAsync，JPEG 照片多编一遍 PNG 再解（一张几百毫秒）；嫌慢时给 PngToBgraAsync 也加转正、直接出像素。
    /// </summary>
    private static async Task CopyFromImagesAsync(List<string> paths, bool onlyCodes)
    {
        var images = await Task.Run(() => paths.Where(IsImage).ToList());
        if (images.Count == 0)
        {
            NoticeHost.Show(T("选中的不是图片"), T("右键 PNG、JPG 这类图片再试"), NoticeTone.Warning);
            return;
        }

        var limit = onlyCodes ? MaxCodeImages : MaxTextImages;
        var picked = images.Take(limit).ToList();
        await ExplorerQueue.RunAsync(onlyCodes ? T("正在识别二维码…") : T("正在识别图里的文字…"), async (progress, token) =>
        {
            var texts = new List<string>();
            var codesOnly = true;
            var unread = 0;
            for (var index = 0; index < picked.Count && !token.IsCancellationRequested; index++)
            {
                progress.Report((index / (double)picked.Count, $"{index}/{picked.Count}"));
                if (await ReadImageAsync(picked[index]) is not { } png || await ImageCodec.PngToBgraAsync(png.Png) is not { } image)
                {
                    unread++;
                    continue;
                }

                var codes = await ReadCodesAsync(image.Bgra, image.Width, image.Height);
                if (codes is { Count: > 0 })
                {
                    texts.AddRange(onlyCodes ? codes : new[] { string.Join("\r\n", codes) });
                    continue;
                }

                if (onlyCodes)
                {
                    unread += codes is null ? 1 : 0;
                    continue;
                }

                codesOnly = false;
                if (!OcrService.HasEngine)
                {
                    return OcrService.ShowMissing;
                }

                try
                {
                    var (text, _) = await OcrService.RecognizeAsync(image.Bgra, image.Width, image.Height, joined: SettingsService.Current.OcrJoinLines);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        texts.Add(text.Trim());
                    }
                }
                catch (Exception ex)
                {
                    Log.Error("explorer.ocr-failed", ex);
                    unread++;
                }
            }

            var stopped = token.IsCancellationRequested;
            Log.Info($"explorer.recognized onlyCodes={onlyCodes} images={picked.Count} found={texts.Count} unread={unread} stopped={stopped}");
            return () => ReportRecognized(texts, onlyCodes, codesOnly, unread, picked.Count, images.Count > picked.Count ? limit : null, stopped);
        });
    }

    /// <summary>做完那一句（同 mac copyRecognizedText 的 finish）。limit：超过了一次最多几张（没超是 null）。</summary>
    private static void ReportRecognized(List<string> texts, bool onlyCodes, bool codesOnly, int unread, int count, int? limit, bool stopped)
    {
        if (stopped)
        {
            NoticeHost.Show(T("已停止识别"), T("什么都没拷"), NoticeTone.Normal);
            return;
        }

        var notRead = unread > 0 && limit is { } most ? T("有 {0} 张没能读；一次最多认 {1} 张，后面的没认", unread, most)
            : unread > 0 ? T("有 {0} 张没能读（读不了、文件太大，或者还没从云盘下载）", unread)
            : limit is { } top ? T("一次最多认 {0} 张，后面的没认", top)
            : null;
        if (texts.Count == 0)
        {
            var none = onlyCodes ? T("没有识别到二维码") : T("没有识别到文字");
            NoticeHost.Show(unread < count ? none : count == 1 ? T("没能读这张图") : T("这几张图都没能读"),
                count == 1 && unread == 1 ? T("读不了、文件太大，或者还没从云盘下载") : unread < count ? notRead ?? string.Empty : string.Empty, NoticeTone.Warning);
            return;
        }

        var text = string.Join(onlyCodes ? "\r\n" : "\r\n\r\n", texts);
        var title = onlyCodes && texts.Count > 1 ? T("已复制 {0} 个二维码", texts.Count)
            : codesOnly ? T("已复制二维码")
            : texts.Count > 1 ? T("已复制 {0} 张图里的文字", texts.Count)
            : T("已复制识别的文字");
        var actions = onlyCodes && ExplorerMenuRules.OnlyWebLink(texts) is { } link
            ? new[] { new NoticeAction(T("打开 {0}", ExplorerMenuRules.HostLabel(link)), () => LauncherOpeners.Start(link), Opens: true) }
            : Array.Empty<NoticeAction>();
        Copy(text, title, notRead ?? OcrService.Excerpt(text.Replace('\r', ' ').Replace('\n', ' ').Trim(), 30),
            notRead is null ? NoticeTone.Success : NoticeTone.Warning, actions);
    }

    /// <summary>图里的码（在线程池里认）；认码自己出错给 null。码里可以有 U+0000：剪贴板的文字在它那里就断了，去掉（同 OcrService.CopyBarcodesAsync）。</summary>
    private static async Task<List<string>?> ReadCodesAsync(byte[] bgra, int width, int height)
    {
        try
        {
            var found = await Task.Run(() => Core.Barcodes.BarcodeReader.Read(bgra, width, height));
            return found.Select(code => code.Replace("\0", string.Empty, StringComparison.Ordinal)).Where(code => code.Length > 0).ToList();
        }
        catch (Exception ex)
        {
            Log.Error("explorer.scan-failed", ex);
            return null;
        }
    }

    /// <summary>
    /// 空白处「新建文本文件」（mac NewFile.create 的「文本文件」）：建一个空的「文本文件.txt」（重名加「 (2)」），在资源管理器里选中它、进改名
    /// （SHOpenFolderAndSelectItems 的 OFASI_EDIT，同资源管理器自己的「新建」）。在别的程序的「打开」「另存为」对话框里右键时只建、说一声：
    /// 去选中它会弹一扇资源管理器窗口盖在对话框上（mac 在面板里不出这一项，静态动词认不出在哪右键，只能这样）。
    /// </summary>
    private static void NewTextFile(string folder)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                var name = ExplorerMenuRules.FreeName(ExplorerMenuRules.NewTextName, candidate => Exists(Path.Combine(folder, candidate)));
                var path = Path.Combine(folder, name);
                using (new FileStream(path, FileMode.CreateNew, FileAccess.Write))
                {
                }

                if (InFileDialog())
                {
                    NoticeHost.Show(T("已新建「{0}」", name), string.Empty, NoticeTone.Success);
                }
                else
                {
                    SelectForRename(path);
                }

                return;
            }
            catch (IOException) when (attempt < 2 && Directory.Exists(folder))
            {
                // 算完名字到建之间别人占了：再找一个
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Error("explorer.new-file-failed", ex);
                NoticeHost.Show(T("没能新建文件"), ErrorText.For(ex), NoticeTone.Error);
                return;
            }
        }
    }

    public static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    /// <summary>前台是不是一扇对话框（#32770，「打开」「另存为」都是它）：右键点了到这里不到半秒，前台还是右键的那扇窗口。</summary>
    private static unsafe bool InFileDialog()
    {
        var name = stackalloc char[16];
        var length = Windows.Win32.PInvoke.GetClassName(Windows.Win32.PInvoke.GetForegroundWindow(), name, 16);
        return length > 0 && new ReadOnlySpan<char>(name, length).SequenceEqual("#32770");
    }

    /// <summary>在资源管理器里选中它、进改名（打开着那个文件夹的窗口就用它）。选不中也不要紧：文件建好了。</summary>
    private static void SelectForRename(string path)
    {
        var folder = ILCreateFromPath(Path.GetDirectoryName(path) ?? path);
        var item = ILCreateFromPath(path);
        try
        {
            if (folder != IntPtr.Zero && item != IntPtr.Zero)
            {
                var result = SHOpenFolderAndSelectItems(folder, 1, new[] { item }, 0x0001 /* OFASI_EDIT */);
                if (result < 0)
                {
                    Log.Warn($"explorer.select-failed 0x{result:X8}");
                }
            }
        }
        finally
        {
            if (item != IntPtr.Zero)
            {
                ILFree(item);
            }

            if (folder != IntPtr.Zero)
            {
                ILFree(folder);
            }
        }
    }

    /// <summary>右键交过来的这一样是不是识得了字的图片（扩展名，同「拷贝图中文字」）。</summary>
    private static bool IsImage(string path)
        => File.Exists(path) && ExplorerMenuRules.ImageExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 读一张图片文件解成 PNG，按照片里记的方向转正（复查 A5，同 mac OCR.image(at:)：手机竖着拍的照片原始像素是横的，不转的话钉上去是横的、
    /// 竖排的字也认不出）；太大的不读（解成像素要好几百 MB）；还没从云盘下载的不读（OneDrive 这类按需下载的占位文件一读就整个下载，
    /// 同 mac 跳过 iCloud 里没下载的，复查 §7.1 #62）。读不了给 null。
    /// </summary>
    private static async Task<DecodedImage?> ReadImageAsync(string path)
    {
        try
        {
            // FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS（云文件的占位）、FILE_ATTRIBUTE_OFFLINE；看属性、看大小都不会让它下载
            if (((int)File.GetAttributes(path) & (0x00400000 | 0x00001000)) != 0 || new FileInfo(path).Length > 64L * 1024 * 1024)
            {
                return null;
            }

            return await ImageCodec.AnyToPngAsync(await File.ReadAllBytesAsync(path), upright: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// 「翻译图中文字」（PLAN-v45，mac AppDelegate.translateText(inImage:) 2026-12-09 E1）：同钉图上的「翻译」——认出图里的字、
    /// 在翻译浮窗里出译文（原文按设置记进剪贴板历史，TranslateHost.ShowRecognized）。翻译关着时不做（菜单弹出来之后才关的）。
    /// </summary>
    private static async Task TranslateImageTextAsync(string path)
    {
        if (!Features.IsOn(Feature.Translate))
        {
            NoticeHost.Show(T("这一项没做成"), T("「翻译」在 Kitty Tools 里关着"), NoticeTone.Warning);
            return;
        }

        if (!IsImage(path))
        {
            NoticeHost.Show(T("选中的不是图片"), T("右键 PNG、JPG 这类图片再试"), NoticeTone.Warning);
            return;
        }

        if (!OcrService.HasEngine)
        {
            OcrService.ShowMissing();
            return;
        }

        if (await ReadImageAsync(path) is not { } image || await ImageCodec.PngToBgraAsync(image.Png) is not { } pixels)
        {
            NoticeHost.Show(T("没能读这张图"), T("读不了、文件太大，或者还没从云盘下载"), NoticeTone.Warning);
            return;
        }

        try
        {
            var (text, _) = await OcrService.SayIfSlowAsync(
                OcrService.RecognizeAsync(pixels.Bgra, pixels.Width, pixels.Height, joined: SettingsService.Current.OcrJoinLines));
            if (string.IsNullOrWhiteSpace(text))
            {
                NoticeHost.Show(T("没有识别到文字"), string.Empty, NoticeTone.Warning);
                return;
            }

            OcrService.HideSlowNotice();
            TranslateHost.ShowRecognized(text.Trim());
        }
        catch (Exception ex)
        {
            Log.Warn($"explorer.translate-failed {ex.GetType().Name}");
            OcrService.ShowFailed();
        }
    }

    /// <summary>
    /// 「钉到屏幕」（PLAN-v45，mac AppDelegate.pinImages(inFiles:) 2026-12-09 E2）：先挑出图片再数，一次最多 MaxPins 张，
    /// 钉在鼠标所在屏的正中、让开已有的钉图依次往右下错开（PinHost.Centered，同 mac）；读不了的跳过、照实说。
    /// 钉图归「截图」：截图关着时不做（菜单弹出来之后才关的，同 mac FinderLink.perform）。
    /// </summary>
    private static async Task PinImagesAsync(List<string> paths)
    {
        if (!Features.IsOn(Feature.Screenshot))
        {
            NoticeHost.Show(T("这一项没做成"), T("「截图」在 Kitty Tools 里关着"), NoticeTone.Warning);
            return;
        }

        var images = await Task.Run(() => paths.Where(IsImage).ToList());
        var picked = images.Take(ExplorerMenuRules.MaxPins).ToList();
        var capped = images.Count > picked.Count;
        var missed = 0;
        foreach (var path in picked)
        {
            if (await ReadImageAsync(path) is not { } image)
            {
                missed++;
                continue;
            }

            PinHost.Show(image.Png, PinHost.Centered(image.Width, image.Height));
        }

        var limit = ExplorerMenuRules.MaxPins;
        if (picked.Count == 0 || missed == picked.Count)
        {
            NoticeHost.Show(T("没能钉到屏幕"), images.Count == 0 ? T("选中的不是图片") : T("读不了、文件太大，或者还没从云盘下载"), NoticeTone.Warning);
        }
        else if (missed > 0)
        {
            NoticeHost.Show(T("有 {0} 张没钉上", missed),
                capped ? T("读不了、文件太大或者还没从云盘下载；一次最多钉 {0} 张，后面的也没钉", limit) : T("读不了、文件太大，或者还没从云盘下载"),
                NoticeTone.Warning);
        }
        else if (capped)
        {
            NoticeHost.Show(T("一次最多钉 {0} 张", limit), T("后面的没钉"), NoticeTone.Normal);
        }

        Log.Info($"explorer.pin count={picked.Count - missed}");
    }

    [LibraryImport("shell32.dll")]
    private static partial void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

    [LibraryImport("shell32.dll", EntryPoint = "ILCreateFromPathW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr ILCreateFromPath(string path);

    [LibraryImport("shell32.dll")]
    private static partial void ILFree(IntPtr pidl);

    [LibraryImport("shell32.dll")]
    private static partial int SHOpenFolderAndSelectItems(IntPtr folder, uint count, [In] IntPtr[] items, uint flags);

    [LibraryImport("shell32.dll", EntryPoint = "SHGetKnownFolderPath")]
    private static partial int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);

    /// <summary>SHSTOCKICONINFO（x64 上 cbSize 后面补 4 个字节再到 hIcon，顺序排的结构体自己对齐）。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct StockIconInfo
    {
        public uint Size;
        public IntPtr Handle;
        public int SystemImageIndex;
        public int Icon;
        public fixed char Path[260];
    }

    [LibraryImport("shell32.dll")]
    private static unsafe partial int SHGetStockIconInfo(uint id, uint flags, StockIconInfo* info);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeviceIoControl(
        SafeFileHandle device, uint code, byte[] input, int inputSize, [Out] byte[] output, int outputSize, out int returned, IntPtr overlapped);

    /// <summary>只问卷的标志（名字、序号、文件系统都不要，传空）。</summary>
    [LibraryImport("kernel32.dll", EntryPoint = "GetVolumeInformationW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetVolumeInformation(
        string root, IntPtr name, int nameSize, IntPtr serial, IntPtr maxComponent, out uint flags, IntPtr fileSystem, int fileSystemSize);
}
