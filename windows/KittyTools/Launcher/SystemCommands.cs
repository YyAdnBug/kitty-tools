// 系统命令（照 mac SystemCommands，PLAN-v9-launcher R10 / L5）：锁定、睡眠、关闭显示器、屏幕保护程序、打开回收站、清空回收站、
// 注销、重启、关机、调高 / 调低音量、切换静音、切换深色模式（PLAN-v18 D8，mac 是自带的脚本 dark），一条一行。标题用 Windows 自己的叫法，副标题是英文关键词（和 mac 同一套，
// 两台电脑上手感一样）；英文名、口语叫法（锁屏、重启、屏保…）和拼音只进匹配。同分排在应用、网址、书签、内置动作后面。
// 不可撤销的（清空回收站、注销、重启、关机）第一下只上膛，同一个再按一次才执行（Windows 不像 mac 会自己弹确认框）。
// 不做「全部退出」「推出全部磁盘」（PLAN-v9 L5 已定）。目标 id 沿用旧的六个（使用记录按它累计），新加的用 mac 的关键词。
// 搜索中英都认（PLAN-v37 C，mac SystemCommands.items）：标题按界面语言，中文原文、口语叫法（连拼音、首字母）、关键词、英文名都进搜索名。
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;

namespace KittyTools;

internal static partial class SystemCommands
{
    public const string Lock = "lock";
    public const string Sleep = "sleep";
    public const string SleepDisplays = "sleepdisplays";
    public const string ScreenSaver = "screensaver";
    public const string Trash = "trash";
    public const string EmptyRecycleBin = "empty-recycle";
    public const string SignOut = "signout";
    public const string Restart = "restart";
    public const string Shutdown = "shutdown";
    public const string VolumeUp = "volup";
    public const string VolumeDown = "voldown";
    public const string Mute = "mute";
    public const string DarkMode = "darkmode";

    private sealed record Definition(
        string Target, string Title, string Keyword, string English, string[] Synonyms, string Glyph, string? Confirmation);

    private static readonly Definition[] Table =
    {
        new(Lock, "锁定", "lock", "Lock Screen", new[] { "锁屏", "锁定屏幕" }, Glyphs.Lock, null),
        new(Sleep, "睡眠", "sleep", "Sleep", new[] { "休眠" }, Glyphs.Sleep, null),
        new(SleepDisplays, "关闭显示器", "sleepdisplays", "Sleep Displays Turn Off Display", new[] { "息屏", "关屏", "显示器睡眠" }, Glyphs.Monitor, null),
        new(ScreenSaver, "屏幕保护程序", "screensaver", "Screen Saver", new[] { "屏保" }, Glyphs.ScreenSaver, null),
        new(Trash, "打开回收站", "trash", "Show Recycle Bin", new[] { "回收站", "废纸篓" }, Glyphs.Recycle, null),
        new(EmptyRecycleBin, "清空回收站", "emptytrash", "Empty Recycle Bin", new[] { "清倒废纸篓", "清空废纸篓" }, Glyphs.EmptyRecycleBin,
            "再按 Enter 清空回收站，不能撤销"),
        new(SignOut, "注销", "logout", "Sign Out Log Out", new[] { "退出登录", "登出" }, Glyphs.SignOut, "再按 Enter 注销，没存的内容会丢失"),
        new(Restart, "重启", "restart", "Restart", new[] { "重新启动" }, Glyphs.Refresh, "再按 Enter 重启，没存的内容会丢失"),
        new(Shutdown, "关机", "shutdown", "Shut Down", new[] { "关闭电脑" }, Glyphs.Shutdown, "再按 Enter 关机，没存的内容会丢失"),
        new(VolumeUp, "调高音量", "volup", "Volume Up", new[] { "音量加", "大声" }, Glyphs.VolumeUp, null),
        new(VolumeDown, "调低音量", "voldown", "Volume Down", new[] { "音量减", "小声" }, Glyphs.VolumeDown, null),
        new(Mute, "切换静音", "mute", "Toggle Mute", new[] { "静音", "取消静音" }, Glyphs.VolumeOff, null),
        new(DarkMode, "切换深色模式", "dark", "Toggle Dark Mode Appearance", new[] { "深色模式", "浅色模式", "暗色模式", "夜间模式" }, Glyphs.Contrast, null),
    };

    // 第一次用到时才建（标题按界面语言翻：别在 L10n.Start 之前建）
    private static List<LauncherItem>? _cached;

    private static List<LauncherItem> Cached => _cached ??= Table.Select(Command).ToList();

    public static List<LauncherItem> Items() => Cached;

    /// <summary>
    /// 跟着「命令」表（PLAN-v18 L2）：关掉的不出；改了别名的副标题写别名、按别名搜得到、原来的英文关键词不再认（名字、拼音照旧）。
    /// </summary>
    public static IEnumerable<LauncherItem> Items(LauncherCommandSettings settings)
    {
        foreach (var entry in Table)
        {
            var item = Cached.First(cached => cached.Target == entry.Target);
            var id = LauncherCommandTable.SystemId(entry.Keyword);
            if (!settings.IsOn(id))
            {
                continue;
            }

            var alias = settings.Alias(id, entry.Keyword);
            yield return alias == entry.Keyword
                ? item
                : item with
                {
                    Subtitle = alias ?? string.Empty,
                    Names = item.Names.Where(name => name != entry.Keyword).Concat(alias is null ? Array.Empty<string>() : new[] { alias }).ToList(),
                };
        }
    }

    /// <summary>「命令」表里系统那一组：编号、标题、原来的关键词、图标。</summary>
    public static IEnumerable<LauncherBuiltIn> Rows()
        => Table.Select(entry => new LauncherBuiltIn(LauncherCommandTable.SystemId(entry.Keyword), entry.Title, entry.Keyword, entry.Glyph));

    /// <summary>关键词对应的目标（命令快捷键用）。</summary>
    public static string? TargetOf(string keyword) => Table.FirstOrDefault(entry => entry.Keyword == keyword)?.Target;

    /// <summary>这一行（目标）在「命令」表里的编号。</summary>
    public static string? IdOf(string target)
        => Table.FirstOrDefault(entry => entry.Target == target) is { } entry ? LauncherCommandTable.SystemId(entry.Keyword) : null;

    public static LauncherItem? Find(string target) => Cached.FirstOrDefault(item => item.Target == target);

    /// <summary>上膛后选中行的副标题；不用确认的是 null。</summary>
    public static string? Confirmation(string target)
        => Table.FirstOrDefault(entry => entry.Target == target)?.Confirmation is { } text ? T(text) : null;

    public static string GlyphOf(string target) => Table.FirstOrDefault(entry => entry.Target == target)?.Glyph ?? Glyphs.Shutdown;

    public static bool Execute(string target, out string error)
    {
        error = string.Empty;
        try
        {
            switch (target)
            {
                case Lock:
                    return PInvoke.LockWorkStation();
                case Sleep:
                    return SetSuspendState(false, false, false);
                case SleepDisplays:
                    // 等按下的 Enter 抬起来再关：抬键的那一下会把刚关掉的显示器又叫醒。
                    _ = Task.Delay(600).ContinueWith(_ =>
                        PostMessageW(new IntPtr(0xFFFF), 0x0112, new IntPtr(0xF170), new IntPtr(2)));
                    return true;
                case ScreenSaver:
                    return StartScreenSaver(out error);
                case Trash:
                    Process.Start(new ProcessStartInfo("explorer.exe", "shell:RecycleBinFolder") { UseShellExecute = true });
                    return true;
                case EmptyRecycleBin:
                    _ = EmptyRecycleBinAsync();
                    return true;
                case SignOut:
                    return RunShutdown("/l");
                case Restart:
                    return RunShutdown("/r /t 0");
                case Shutdown:
                    return RunShutdown("/s /t 0");
                case VolumeUp:
                    PressKey(0xAF);
                    return true;
                case VolumeDown:
                    PressKey(0xAE);
                    return true;
                case Mute:
                    PressKey(0xAD);
                    return true;
                case DarkMode:
                    return ToggleDarkMode(out error);
                default:
                    error = T("不认识的系统命令");
                    return false;
            }
        }
        catch (Exception ex)
        {
            Log.Error("launcher.command-failed", ex);
            error = ErrorText.For(ex);
            return false;
        }
    }

    /// <summary>
    /// 清空回收站（mac emptyTrash）：先数一下，空的只说一声；清（几千个要好几秒）在线程池里，做完说清了几个。确认已经在启动器里做过（上膛）。
    /// 数不出来的照样清，清完不写几个。
    /// </summary>
    private static async Task EmptyRecycleBinAsync()
    {
        var (count, result) = await Task.Run(() =>
        {
            var info = new RecycleBinInfo { Size = (uint)Unsafe.SizeOf<RecycleBinInfo>() };
            var known = SHQueryRecycleBin(null, ref info) == 0;
            // SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND；本来就是空的会返回 E_UNEXPECTED
            return known && info.Items == 0 ? (0, unchecked((int)0x8000FFFF)) : (info.Items, EmptyRecycleBinNative(IntPtr.Zero, null, 0x1 | 0x2 | 0x4));
        });
        Log.Info($"launcher.empty-recycle items={count} code=0x{result:X8}");
        if (result == unchecked((int)0x8000FFFF))
        {
            NoticeHost.ShowWith(T("回收站是空的"), string.Empty, NoticeTone.Normal, Glyphs.Delete, null);
        }
        else if (Marshal.GetExceptionForHR(result) is { } problem)
        {
            NoticeHost.Show(T("没能清空回收站"), ErrorText.For(problem), NoticeTone.Error);
        }
        else
        {
            NoticeHost.ShowWith(T("已清空回收站"), count > 0 ? T("{0} 个项目", count) : string.Empty, NoticeTone.Success, Glyphs.Delete, null);
        }
    }

    /// <summary>SHQUERYRBINFO（x64 / ARM64 按 8 对齐）。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct RecycleBinInfo
    {
        public uint Size;
        public long Bytes;
        public long Items;
    }

    [LibraryImport("shell32.dll", EntryPoint = "SHQueryRecycleBinW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHQueryRecycleBin(string? root, ref RecycleBinInfo info);

    /// <summary>屏幕保护程序：照「设置 › 个性化 › 锁屏界面 › 屏幕保护程序」里选的那个跑；没选时说一声。</summary>
    private static bool StartScreenSaver(out string error)
    {
        error = string.Empty;
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop");
        var path = key?.GetValue("SCRNSAVE.EXE") as string;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(Environment.ExpandEnvironmentVariables(path)))
        {
            error = T("还没有选屏幕保护程序（设置 › 个性化 › 锁屏界面 › 屏幕保护程序）");
            return false;
        }

        Process.Start(new ProcessStartInfo(Environment.ExpandEnvironmentVariables(path), "/s") { UseShellExecute = false });
        return true;
    }

    private static bool RunShutdown(string arguments)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = "shutdown.exe",
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
        });
        return true;
    }

    /// <summary>
    /// 深色 / 浅色来回切：「设置 › 个性化 › 颜色」那两项（应用、Windows）一起写，再广播 ImmersiveColorSet，任务栏、开着的窗口跟着变。
    /// 提示写切成了哪个（mac 的 dark 脚本在岛上说一句）。自动化里不真跑（会改系统主题），只有 DarkModeToggle 的单测。
    /// </summary>
    private static bool ToggleDarkMode(out string error)
    {
        error = string.Empty;
        using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        if (key is null)
        {
            error = T("读不到主题设置");
            return false;
        }

        var (light, message) = BuiltinTools.DarkModeToggle(key.GetValue("AppsUseLightTheme") as int?);
        key.SetValue("AppsUseLightTheme", light, Microsoft.Win32.RegistryValueKind.DWord);
        key.SetValue("SystemUsesLightTheme", light, Microsoft.Win32.RegistryValueKind.DWord);
        _ = Task.Run(() => SendMessageTimeoutW(new IntPtr(0xFFFF), 0x001A, IntPtr.Zero, "ImmersiveColorSet", 0x0002, 1000, out _));
        NoticeHost.Show(message, string.Empty, NoticeTone.Success);
        return true;
    }

    /// <summary>音量键（扩展键）按一下：系统自己弹音量浮窗，看得到结果。</summary>
    internal static void PressKey(byte virtualKey)
    {
        const uint extended = 0x1;
        const uint keyUp = 0x2;
        KeybdEvent(virtualKey, 0, extended, 0);
        KeybdEvent(virtualKey, 0, extended | keyUp, 0);
    }

    private static LauncherItem Command(Definition entry)
    {
        var chinese = new[] { entry.Title }.Concat(entry.Synonyms).ToList();
        var pinyin = chinese.Select(text => Pinyin.For(text)).Where(value => value is not null).Select(value => value!.Value).ToList();
        var title = T(entry.Title);
        return new LauncherItem
        {
            Kind = LauncherKind.Command,
            Target = entry.Target,
            Title = title,
            Subtitle = entry.Keyword,
            Names = new[] { title }.Concat(chinese).Concat(new[] { entry.Keyword, entry.English, L10n.InEnglish(entry.Title) })
                .Select(LauncherMatch.Fold)
                .Concat(pinyin.Select(value => value.Full))
                .Where(name => name.Length > 0)
                .Distinct()
                .ToList(),
            Initials = new[] { LauncherMatch.Initials(entry.English) }
                .Concat(pinyin.Select(value => value.Initials))
                .Where(value => value.Length > 0)
                .Distinct()
                .ToList(),
            Priority = 1,
        };
    }

    [LibraryImport("powrprof.dll", EntryPoint = "SetSuspendState")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetSuspendState(
        [MarshalAs(UnmanagedType.Bool)] bool hibernate,
        [MarshalAs(UnmanagedType.Bool)] bool force,
        [MarshalAs(UnmanagedType.Bool)] bool disableWakeEvent);

    [LibraryImport("shell32.dll", EntryPoint = "SHEmptyRecycleBinW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int EmptyRecycleBinNative(IntPtr hwnd, string? path, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

    [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr SendMessageTimeoutW(IntPtr hwnd, int message, IntPtr wParam, string lParam, uint flags, uint timeout, out IntPtr result);

    [LibraryImport("user32.dll", EntryPoint = "keybd_event")]
    private static partial void KeybdEvent(byte virtualKey, byte scanCode, uint flags, nuint extraInfo);
}
