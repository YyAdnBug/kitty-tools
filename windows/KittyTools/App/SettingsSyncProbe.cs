// 设置同步的实机自检（PLAN-v21 第 2 批，只在测试档）：`--sync-settings-probe=<目录>`，同步文件夹用 KITTY_SYNC_SETTINGS_FOLDER
// 给的临时文件夹（不碰真的同步文件夹）。KITTY_SYNC_SETTINGS_ROLE 定这一份做什么：
// - a：开同步（文件夹、设置与快捷键都勾上），改主题、快捷键、关一个功能、改一项 Windows 独有的，合两轮；查只有 Windows 时没写 settings.json；
// - b：开同步合两轮，查 a 的那几项都跟过来了；
// - mac：在文件夹里照 mac 的规矩写一台假 Mac 的 settings.json（Core 的 SyncRunner + 一个照 mac 合的内存仓库，不起同步），
//   有一项 Mac 独有的、一个 mac 写法的快捷键、主题是浅色；
// - a2：再合两轮，查跟着 Mac 换了主题、Mac 独有的那两项透传进了自己那份 settings.json、Windows 的快捷键没变。
// - guard：同步文件夹出了事时停不停得住（PLAN-v71 手测 5008–5010、5013）：合好以后挪空、挪回来、标记换成别组的、整个删掉、停止同步换一个文件夹，
//   每一步查说了什么、空文件夹里没冒出新东西、本机的便签和设置一项没动。只动 KITTY_SYNC_SETTINGS_FOLDER 和它旁边两个（名字后面加 -away、-new）。
// 启动器收藏（第 3 批）：a 收藏两个、挪一下顺序，b 查顺序一样；假 Mac 另写一份 launcher.json，a2 查它一个字节都没变（Windows 不读不写）。
// 每份把结果写进 <目录>\report-<角色>.md（每轮多久、各项的值、对照表有没有没接上读写的），跑完就退。
using System.Diagnostics;
using System.Text;
using KittyTools.Core;
using KittyTools.Core.Sync;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static class SettingsSyncProbe
{
    public const string ArgumentPrefix = "--sync-settings-probe";

    private const string ProbeStatusId = "5A1E5A1E-0000-4000-8000-000000000123";

    private const string MacHotKey = "{\"keyCode\":0,\"modifiers\":2048}";

    private const string MacLauncherText =
        "{\"erased\":[],\"format\":1,\"kind\":\"launcher\",\"records\":[{\"clock\":\"" + FakeDevice.MacId + ":1\",\"id\":\"~order\",\"modified\":1,\"value\":\"[]\"}]}";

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
        return string.IsNullOrWhiteSpace(path) ? Path.Combine(Path.GetTempPath(), "kitty-sync-settings-probe") : Path.GetFullPath(path);
    }

    public static async Task RunAsync(string directory)
    {
        Directory.CreateDirectory(directory);
        var role = Environment.GetEnvironmentVariable("KITTY_SYNC_SETTINGS_ROLE") ?? "a";
        var folder = Environment.GetEnvironmentVariable("KITTY_SYNC_SETTINGS_FOLDER");
        var report = new StringBuilder($"# 设置同步自检：{role}（{Paths.DataDirectory}）\n\n");
        var failures = 0;
        void Check(bool ok, string text)
        {
            failures += ok ? 0 : 1;
            report.Append(ok ? "- ok " : "- **不对** ").Append(text).Append('\n');
        }

        try
        {
            await Task.Delay(2500);
            Check(!SettingsSyncFields.Missing.Any(), "对照表每一项都接上了读写" + string.Join("、", SettingsSyncFields.Missing));
            if (string.IsNullOrEmpty(folder) || !Path.IsPathRooted(folder))
            {
                Check(false, "KITTY_SYNC_SETTINGS_FOLDER 没给（要一个临时文件夹的绝对路径）");
                return;
            }

            Directory.CreateDirectory(folder);
            if (role == "mac")
            {
                await WriteFakeMacAsync(folder, report);
                return;
            }

            if (Syncer.Instance is not { } syncer)
            {
                Check(false, "没有 Syncer");
                return;
            }

            if (role == "guard")
            {
                await RunGuardAsync(syncer, folder, Check, text => report.Append("- ").Append(text).Append('\n'));
                return;
            }

            var settings = SettingsService.Current;
            settings.SyncFolder = folder;
            settings.SyncEnabled = true;
            settings.SyncSettings = true;
            settings.SyncLauncher = true;
            SettingsService.Save();
            var theme = SettingsSyncMap.FindShared("pref:appearance")!;
            var record = SettingsSyncMap.FindShared("pref:feature.record")!;
            var recent = SettingsSyncMap.FindWindows("pref:LauncherRecentPrograms")!;
            var launcher = SettingsSyncMap.HotKey(HotKeyActions.Launcher);
            if (role == "a")
            {
                settings.Theme = "dark";
                SettingsDefaults.SetBinding(settings, HotKeyActions.Launcher, new HotKeyBinding(0x20, HotKeyModifiers.Control | HotKeyModifiers.Alt));
                settings.Features ??= new Dictionary<string, bool>();
                settings.Features["recording"] = false;
                settings.LauncherRecentPrograms = false;
                // R123：状态这一类带着「不遮屏、不拦鼠标」（自带的清洁键盘）和一条不显示时间的告示，整类落得下、传得过去
                var presets = StatusPresets.BuiltIn().ToList();
                presets.Add(new StatusPreset { Id = ProbeStatusId, Title = "自检告示", Symbol = "alarm-clock", Style = StatusPresets.Sign, ShowsTime = false });
                settings.StatusScreenPresets = presets;
                SettingsService.Save();
                if (LauncherFavorites.Instance is { } favorites)
                {
                    favorites.Toggle("https://example.com/kitty-probe-1", "Url", "自检网址一");
                    favorites.Toggle("https://example.com/kitty-probe-2", "Url", "自检网址二");
                    var both = new[] { "https://example.com/kitty-probe-1", "https://example.com/kitty-probe-2" };
                    favorites.Move("https://example.com/kitty-probe-2", both, -1);
                }
                await Task.Delay(300);
            }

            for (var round = 1; round <= 2; round++)
            {
                var watch = Stopwatch.StartNew();
                await syncer.RoundAsync();
                report.Append($"- 第 {round} 轮 {watch.ElapsedMilliseconds} ms，状态 {syncer.Status.State} {syncer.Status.Message}\n");
                await Task.Delay(500);
            }

            var me = SyncDevice.Instance?.Id ?? string.Empty;
            var ownSettings = Path.Combine(folder, SyncDisk.KindPath(me, SettingsSync.Kind));
            var ownWindows = Path.Combine(folder, SyncDisk.KindPath(me, SettingsSync.WindowsKind));
            string Value(SettingKey key) => SettingsSyncFields.Read(SettingsService.Current, key)?.Encode() ?? "（没有）";
            report.Append($"- 主题 {Value(theme)}，录制功能 {Value(record)}，最近用过的程序 {Value(recent)}，启动器的键 {Value(launcher)}\n");
            var titles = string.Join("、", LauncherFavorites.Instance?.Load().Select(item => item.Title) ?? Array.Empty<string>());
            report.Append($"- 启动器收藏：{titles}\n");
            report.Append($"- 存过的键 {SettingsService.Current.SyncStoredKeys?.Count ?? 0} 项；透传 {SettingsService.Current.SyncPassthrough?.Count ?? 0} 项\n");
            switch (role)
            {
                case "a":
                    Check(!File.Exists(ownSettings), "只有 Windows：没写 settings.json");
                    Check(File.Exists(ownWindows) && File.ReadAllText(ownWindows).Contains("hotkey:launcher"), "windows-settings.json 里有启动器的键");
                    break;
                case "b":
                    Check(Value(theme) == "\"dark\"", "主题跟着 a");
                    Check(Value(record) == "false", "录制功能跟着 a 关了");
                    Check(Value(recent) == "false", "Windows 独有的跟着 a");
                    Check(Value(launcher) == "\"Ctrl+Alt+Space\"", "快捷键跟着 a");
                    Check(!File.Exists(ownSettings), "还没有 Mac：没写 settings.json");
                    Check(titles == "自检网址二、自检网址一", "启动器收藏跟着 a，顺序也一样");
                    var statuses = StatusPresets.Load(SettingsService.Current.StatusScreenPresets);
                    Check(statuses.FirstOrDefault(preset => preset.Id == "keys") is { Style: StatusPresets.Clear, BlocksPointer: false },
                        "状态跟着 a：清洁键盘是不遮屏、不拦鼠标（R123）");
                    Check(statuses.FirstOrDefault(preset => preset.Id == ProbeStatusId) is { Style: StatusPresets.Sign, ShowsTime: false },
                        "状态跟着 a：自检告示不显示时间（R123）");
                    break;
                case "a2":
                    Check(Value(theme) == "\"light\"", "第一次和 Mac 合：主题跟着 Mac");
                    Check(Value(launcher) == "\"Ctrl+Alt+Space\"", "Windows 的快捷键不跟 Mac 走");
                    var text = File.Exists(ownSettings) ? File.ReadAllText(ownSettings) : string.Empty;
                    Check(text.Contains("pref:islandHaptics") && text.Contains("hotkey:noteAll"), "Mac 独有的那两项透传进了自己那份 settings.json");
                    Check(!text.Contains("LauncherRecentPrograms") && !text.Contains("hotkey:launcher"), "Windows 独有的不进 settings.json");
                    var macLauncher = Path.Combine(folder, SyncDisk.KindPath(FakeDevice.MacId, "launcher"));
                    Check(File.Exists(macLauncher) && File.ReadAllText(macLauncher) == MacLauncherText, "假 Mac 的 launcher.json 一个字节都没变");
                    Check(!File.Exists(Path.Combine(folder, SyncDisk.KindPath(me, "launcher"))), "Windows 不写 launcher.json");
                    break;
            }
        }
        catch (Exception ex)
        {
            Check(false, $"出错 {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            report.Append(failures == 0 ? "\n全部通过。\n" : $"\n{failures} 项不对。\n");
            await File.WriteAllTextAsync(Path.Combine(directory, $"report-{role}.md"), report.ToString());
            Log.Info($"settings-sync-probe done role={role} failures={failures}");
            Environment.Exit(failures == 0 ? 0 : 1);
        }
    }

    private static async Task RunGuardAsync(Syncer syncer, string folder, Action<bool, string> check, Action<string> note)
    {
        var settings = SettingsService.Current;
        var store = NoteStore.Instance!;
        var away = folder + "-away";
        var fresh = folder + "-new";
        if (Directory.EnumerateFileSystemEntries(folder).Any() || Directory.Exists(away) || Directory.Exists(fresh))
        {
            check(false, "要一个空文件夹，旁边不能有 -away、-new");
            return;
        }

        settings.SyncFolder = folder;
        settings.SyncEnabled = true;
        settings.SyncSettings = true;
        settings.SyncLauncher = true;
        settings.Theme = "dark";
        SettingsService.Save();
        for (var index = 0; index < 8; index++)
        {
            store.Create($"守门自检 {index}");
        }

        store.Flush();
        int Notes() => store.Book.All.Count(item => item.DeletedAt is null);
        static int Files(string path) => Directory.Exists(path) ? Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Count() : -1;
        async Task<string> RoundAsync(string what)
        {
            await syncer.RoundAsync(manual: true);
            await Task.Delay(500);
            note($"{what}：{syncer.Status.State}「{syncer.Status.Message}」，便签 {Notes()} 条，文件夹里 {Files(folder)} 个文件");
            return syncer.Status.Message ?? string.Empty;
        }

        await RoundAsync("第一轮");
        await RoundAsync("第二轮");
        var notes = Notes();
        var files = Files(folder);
        var stamp = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).ToDictionary(path => path, File.GetLastWriteTimeUtc);
        check(notes >= 8 && files >= 8, $"合好了：便签 {notes} 条、文件 {files} 个");

        // 5008：挪空，留一个空文件夹
        Directory.Move(folder, away);
        Directory.CreateDirectory(folder);
        var emptied = await RoundAsync("挪空以后");
        await RoundAsync("再来一轮");
        check(emptied.Contains("同步记录被换掉或删了", StringComparison.Ordinal), "说同步记录被换掉或删了");
        check(Files(folder) == 0, "空文件夹里没冒出新东西");
        check(Notes() == notes && settings.Theme == "dark" && settings.SyncEnabled, "本机的便签、设置没动，同步还开着");
        Directory.Delete(folder);
        Directory.Move(away, folder);
        await RoundAsync("挪回来");
        check(syncer.Status.Message.Length == 0 && Notes() == notes, "接着同步");

        // 5009：标记换成别的一组的
        var marker = Path.Combine(folder, SyncFolderRules.MarkerFile);
        var original = File.ReadAllText(marker);
        var library = System.Text.RegularExpressions.Regex.Match(original, "[0-9A-F]{8}-[0-9A-F-]{27}").Value;
        File.WriteAllText(marker, original.Replace(library, Guid.NewGuid().ToString("D").ToUpperInvariant(), StringComparison.Ordinal));
        store.Create("换了标记以后写的");
        store.Flush();
        var swapped = await RoundAsync("标记换成别组的");
        check(library.Length > 0 && swapped.Contains("同步记录被换掉或删了", StringComparison.Ordinal), "同样停住");
        check(Files(folder) == files && Notes() == notes + 1 && settings.Theme == "dark", "文件夹、便签、设置都没动");
        File.WriteAllText(marker, original);

        // 5010：整个删掉（挪走，效果一样）
        Directory.Move(folder, away);
        var gone = await RoundAsync("整个没了");
        check(!Directory.Exists(folder), "没有自己建回来");
        check(gone.Length > 0 && Notes() == notes + 1, "停下来说了原因，便签没动");

        // 5013：正合着就停止同步，换一个空文件夹（照设置页那两处的做法）
        Directory.Move(away, folder);
        var running = syncer.RoundAsync(manual: true);
        syncer.ForgetServer();
        settings.SyncEnabled = false;
        SettingsService.Save();
        await running;
        var before = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).ToDictionary(path => path, File.GetLastWriteTimeUtc);
        Directory.CreateDirectory(fresh);
        syncer.ForgetServer();
        settings.SyncFolder = fresh;
        settings.SyncEnabled = true;
        SettingsService.Save();
        store.Create("换了文件夹以后写的");
        store.Flush();
        await syncer.RoundAsync();
        await syncer.RoundAsync();
        await Task.Delay(500);
        var after = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).ToDictionary(path => path, File.GetLastWriteTimeUtc);
        note($"换文件夹：{syncer.Status.State}「{syncer.Status.Message}」，新的里 {Files(fresh)} 个文件，旧的里 {after.Count} 个（停之前 {stamp.Count}）");
        check(before.Count == after.Count && before.All(item => after.TryGetValue(item.Key, out var time) && time == item.Value), "旧文件夹里不再动");
        check(Files(fresh) >= notes + 2, "新文件夹里全写上了");
    }

    /// <summary>照 mac 的规矩写一台假 Mac：一项一条、第一次合跟着已有的（这里它是第一台）。</summary>
    private static async Task WriteFakeMacAsync(string folder, StringBuilder report)
    {
        var mac = new FakeMac();
        mac.Map["pref:appearance"] = "\"light\"";
        mac.Map["pref:islandHaptics"] = "false";
        mac.Map["hotkey:noteAll"] = MacHotKey;
        var result = await new SyncRunner(new FakeDevice(), new ISyncSource[] { mac }, "Probe Mac")
            .RunAsync(folder, new Dictionary<string, int>(), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        // mac 的启动器收藏那一类（Windows 不碰）：照 mac 文件的样子原样放一份，a2 回头看它变没变
        File.WriteAllText(Path.Combine(folder, SyncDisk.KindPath(FakeDevice.MacId, "launcher")), MacLauncherText);
        report.Append($"- 假 Mac 合了一轮：{result.State}；它的设置 {mac.Map.Count} 项（{string.Join("、", mac.Map.Keys.Order(StringComparer.Ordinal))}）\n");
    }

    private sealed class FakeDevice : ISyncDevice
    {
        public const string MacId = "00000000-0000-4000-8000-00000000AC01";

        public string Id { get; private set; } = MacId;

        public string? Library { get; private set; }

        public int Epoch { get; private set; }

        public string? NotesSwitchFrom => null;

        public void SetLibrary(string? library) => Library = library;

        public void Rotate() => Id = Guid.NewGuid().ToString("D").ToUpperInvariant();

        public void SetEpoch(int epoch) => Epoch = epoch;

        public void SetNotesSwitchFrom(string? oldId)
        {
        }
    }

    private sealed class FakeMac : ISyncSource
    {
        public Dictionary<string, string> Map { get; } = new(StringComparer.Ordinal);

        public string Kind => SettingsSync.Kind;

        public JoinMode Join => JoinMode.Adopt;

        public string? JoinKey(string value) => null;

        public IReadOnlyDictionary<string, string>? Values() => new Dictionary<string, string>(Map, StringComparer.Ordinal);

        public SyncLedgerData? Ledger(string library) => null;

        public string? Apply(IReadOnlyDictionary<string, string?> changes, SyncLedgerData ledger, string library)
        {
            foreach (var (id, value) in changes)
            {
                if (value is null)
                {
                    Map.Remove(id);
                }
                else
                {
                    Map[id] = value;
                }
            }

            return null;
        }
    }
}
