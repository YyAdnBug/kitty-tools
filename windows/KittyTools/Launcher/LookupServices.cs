// 启动器的文件搜索（第三版 §6；PLAN-v25 改了范围、退路，加了 Everything 和最后一行的说明）：
// - 装了 Everything 并且它在运行（设置里能关）：用它搜（EverythingSearch，所有本地硬盘）；
// - 否则查 Windows 搜索的整个索引（OleDbFileSearch，按修改时间最多 500 条），去掉系统文件夹这些（FileSearchFilter），
//   常用文件夹里不在索引里的（比如桌面挪到了 D 盘、没加进索引）另外限时扫一遍并进来；
// - 索引用不了（服务没开）：限时扫常用文件夹（桌面、文档、下载、图片、视频、音乐、OneDrive 的真实位置），边扫边比；
// - 「搜索范围」里另加的文件夹（PLAN-v49 L2，mac issue #107）：上面那几样已经收着的不用管；没收着的（外接盘、网络盘、没让系统索引的盘）
//   另外扫：先把已经搜到的列出来，再一个文件夹一条线各扫各的，几秒封顶、再打字就撤；断了的网络盘卡住的是它自己那条线，不拖别的；
// - 只输关键词时列最近打开的文件（「最近使用」里的快捷方式解析成真文件）。
// 最后一行的说明（FileSearchHints.Pick）跟着结果一起回去。都在线程池里跑，结果回 UI 线程再显示。
// 进程、端口在 RunningProcesses，书签和历史在 BrowserData（PLAN-v9-launcher）。
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Enumeration;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

/// <summary>一次文件搜索的结果：路径（排好了，最多 20 条）、从哪来的、最后一行的说明（不用出是 null）。</summary>
internal sealed record FileSearchOutcome(List<string> Paths, FileSearchSource Source, LauncherItem? Hint);

internal static partial class FileSearch
{
    /// <summary>扫一趟目录的上限：最多看多少个条目、找到多少条就停、往下几层、最多扫多久。</summary>
    private readonly record struct WalkLimits(int Entries, int Matches, int Depth, TimeSpan Budget);

    /// <summary>常用文件夹（PLAN-v25 F6）：结果等着它一起出，只给 1 秒。</summary>
    private static readonly WalkLimits KnownLimits = new(50_000, 200, 8, TimeSpan.FromSeconds(1));

    /// <summary>另加的文件夹：别处搜到的已经先列出来了，外接盘、网络盘又慢，给得宽一些。</summary>
    private static readonly WalkLimits ScopeLimits = new(200_000, 200, 32, TimeSpan.FromSeconds(4));

    /// <summary>每个另加的文件夹最近一趟扫描：还没退出来的（卡在断了的网络盘上，撤不掉、只能等系统超时）这次先不扫它，免得一趟趟叠着卡。</summary>
    private static readonly ConcurrentDictionary<string, Task> Walking = new(StringComparer.OrdinalIgnoreCase);

    // KnownFolders.h 的 FOLDERID_Desktop、Documents、Downloads、Pictures、Videos、Music
    private static readonly Guid[] KnownFolderIds =
    {
        new("B4BFCC3A-DB2C-424C-B029-7FE99A87C641"),
        new("FDD39AD0-238F-46AF-ADB4-6C85480369C7"),
        new("374DE290-123F-4565-9164-39C4925E467B"),
        new("33E28130-4E1E-4676-835A-98395C3BC3BB"),
        new("18989B1D-99B5-455B-841C-AB7C74E4DDFC"),
        new("4BD8D571-6D19-48D3-BE97-422220080E43"),
    };

    /// <summary>
    /// 常用文件夹的真实位置（PLAN-v25 F5）：已知文件夹（挪到 D 盘、OneDrive 备份了的都按挪过去的位置）+ OneDrive 的根
    /// （个人版、工作 / 学校版）。去掉被别的包含的、不存在的。线程池里调。
    /// </summary>
    public static List<string> KnownFolders()
    {
        var folders = new List<string>();
        foreach (var id in KnownFolderIds)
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
                    folders.Add(path);
                }
            }
            finally
            {
                Marshal.FreeCoTaskMem(pointer);
            }
        }

        foreach (var name in new[] { "OneDrive", "OneDriveConsumer", "OneDriveCommercial" })
        {
            if (Environment.GetEnvironmentVariable(name) is { Length: > 0 } path)
            {
                folders.Add(path);
            }
        }

        return FileSearchFilter.TopmostFolders(folders).Where(Directory.Exists).ToList();
    }

    /// <summary>
    /// 搜一次。useEverything：设置里的「装了 Everything 并且它在运行时用它搜」；folders：「搜索范围」里另加的文件夹（都由调用方在 UI 线程读好传进来）。
    /// firstBatch：另加的文件夹还要接着扫时，先交一次已经搜到的（没有就不交）。查询词全是文件名里不可能有的字符时返回空。
    /// </summary>
    public static async Task<FileSearchOutcome> SearchAsync(
        string query, bool useEverything, IReadOnlyList<string> folders, Action<FileSearchOutcome>? firstBatch, CancellationToken cancellationToken)
    {
        var tokens = FileSearchFilter.Tokens(query);
        if (tokens.Count == 0)
        {
            return new FileSearchOutcome(new List<string>(), FileSearchSource.Index, null);
        }

        var started = Stopwatch.GetTimestamp();
        var forceFallback = Environment.GetEnvironmentVariable("KITTY_FS_FORCE_FALLBACK") == "1";
        var systemDrive = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
        var results = new List<(int Score, string Path)>();
        var excluded = 0;
        var walked = 0;
        void Add(string path)
        {
            if (FileSearchFilter.IsExcluded(path, systemDrive, folders))
            {
                excluded++;
                return;
            }

            var score = LauncherCommands.ScoreFileName(Path.GetFileName(path.TrimEnd('\\')), tokens);
            if (score != int.MinValue)
            {
                results.Add((score, path));
            }
        }

        var source = FileSearchSource.Everything;
        FileIndexStatus? status = null;
        if (useEverything && !forceFallback && await EverythingSearch.SearchAsync(tokens, cancellationToken) is { } hits)
        {
            foreach (var hit in hits.Where(hit => hit.Folder.Length > 0))
            {
                Add(hit.Path);
            }
        }
        else
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Run(() =>
            {
                // 状态缓存 60 秒（第一次要几十毫秒：服务、索引目录、哪些位置在索引里）
                status = SearchIndexStatus.Get();
                if ((forceFallback ? null : OleDbFileSearch.Search(tokens)) is { } indexed)
                {
                    source = FileSearchSource.Index;
                    foreach (var path in indexed)
                    {
                        Add(path);
                    }

                    // F7：常用文件夹里不在索引里的，限时扫一遍并进来
                    walked = status.UncoveredFolders.Count > 0 ? Walk(status.UncoveredFolders, tokens, Add, KnownLimits, systemDrive, folders, cancellationToken) : 0;
                    return;
                }

                // F6：索引用不了，扫常用文件夹
                source = FileSearchSource.Walk;
                walked = Walk(KnownFolders(), tokens, Add, KnownLimits, systemDrive, folders, cancellationToken);
            }, cancellationToken);
        }

        // 另加的文件夹里上面没收着的：先把搜到的交出去，再扫
        var rest = await UncoveredAsync(folders, systemDrive, source, status, cancellationToken);
        if (rest.Count > 0)
        {
            if (results.Count > 0)
            {
                firstBatch?.Invoke(new FileSearchOutcome(Rank(results), source, null));
            }

            foreach (var path in await WalkScopesAsync(rest, tokens, systemDrive, folders, cancellationToken))
            {
                Add(path);
            }
        }

        var found = Rank(results);
        var from = source switch { FileSearchSource.Index => "oledb", FileSearchSource.Walk => "walk", _ => "everything" };
        Log.Info($"files.search source={from} ms={Elapsed(started):F0} hits={found.Count} excluded={excluded} walked={walked} scopes={rest.Count}/{folders.Count}");
        return new FileSearchOutcome(found, source, FileSearchHints.Pick(status, source, found.Count));
    }

    /// <summary>
    /// 另加的文件夹里眼下连着、而这次的来源没收着的（PLAN-v49 L2）：Everything 的库里有的、索引收了的、正好在刚扫过的常用文件夹里的都不用再扫。
    /// 连没连着只看盘符表，不碰盘。
    /// </summary>
    private static async Task<List<string>> UncoveredAsync(
        IReadOnlyList<string> folders, string systemDrive, FileSearchSource source, FileIndexStatus? status, CancellationToken cancellationToken)
    {
        var rest = new List<string>();
        if (folders.Count == 0)
        {
            return rest;
        }

        var walked = source switch
        {
            FileSearchSource.Index => status?.UncoveredFolders ?? Array.Empty<string>(),
            FileSearchSource.Walk => KnownFolders(),
            _ => Array.Empty<string>(),
        };
        foreach (var scope in FileScope.Scopes(folders, ConnectedDrives(), systemDrive))
        {
            var covered = source switch
            {
                FileSearchSource.Everything => await EverythingSearch.CoversAsync(scope, cancellationToken),
                FileSearchSource.Index => status?.CoveredScopes.Contains(scope, StringComparer.OrdinalIgnoreCase) == true,
                _ => false,
            };
            if (!covered && !walked.Any(folder => FileScope.Contains(folder, scope)))
            {
                rest.Add(scope);
            }
        }

        return rest;
    }

    /// <summary>设置里另加的文件夹（「搜索范围」），写法统一过。改的时候整张换掉（不就地改），所以线程池里读也行。</summary>
    public static IReadOnlyList<string> Folders()
        => SettingsService.Current.LauncherFileFolders is { Count: > 0 } folders
            ? folders.Select(FileScope.Normalize).Where(folder => folder.Length > 0).ToArray()
            : Array.Empty<string>();

    /// <summary>眼下有的盘（「C:\」这种）：只读盘符表，不碰盘（设置「搜索范围」那一页也用）。</summary>
    public static List<string> ConnectedDrives() => DriveInfo.GetDrives().Select(drive => drive.Name).ToList();

    /// <summary>
    /// 扫另加的文件夹：一个一条线，到点（ScopeLimits.Budget）就用已经找到的。同一个文件夹同时只有一条在碰盘：
    /// 上一趟（刚打的前几个字）撤了还没退出来时先等它（外接盘起转、慢的网络盘），到点还没退（断了的网络盘）才跳过。ponytail: 每打一个字（停 180 ms 后）都重扫；嫌慢就在一次呼出里记住扫过的名字。
    /// </summary>
    private static async Task<List<string>> WalkScopesAsync(
        IReadOnlyList<string> scopes, IReadOnlyList<string> tokens, string systemDrive, IReadOnlyList<string> folders, CancellationToken cancellationToken)
    {
        var found = new ConcurrentQueue<string>();
        var walks = scopes.Select(WalkOneAsync).ToList();
        await Task.WhenAny(Task.WhenAll(walks), Task.Delay(ScopeLimits.Budget + TimeSpan.FromMilliseconds(200), cancellationToken));
        cancellationToken.ThrowIfCancellationRequested();
        return found.ToList();

        async Task WalkOneAsync(string scope)
        {
            if (Walking.TryGetValue(scope, out var last) && !last.IsCompleted)
            {
                await Task.WhenAny(last, Task.Delay(ScopeLimits.Budget, cancellationToken));
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                if (!last.IsCompleted)
                {
                    Log.Info("files.scope-busy");
                    return;
                }
            }

            var walk = Task.Run(() => Walk(new[] { scope }, tokens, found.Enqueue, ScopeLimits, systemDrive, folders, cancellationToken), CancellationToken.None);
            Walking[scope] = walk;
            await walk;
        }
    }

    private static List<string> Rank(List<(int Score, string Path)> results)
        => results
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Path.Length)
            .Select(item => item.Path)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(20)
            .ToList();

    /// <summary>
    /// 最近打开的文件（mac「最近打开和下载的文件」）：%APPDATA%\Microsoft\Windows\Recent 里的快捷方式，解析成它指着的
    /// 文件 / 文件夹（还在的才要），按快捷方式的时间从新到旧。线程池里调（解析快捷方式走 COM）。
    /// </summary>
    public static List<string> Recent(int limit)
    {
        try
        {
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Microsoft", "Windows", "Recent");
            if (!Directory.Exists(folder))
            {
                return new List<string>();
            }

            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var link in Directory.EnumerateFiles(folder, "*.lnk")
                         .Select(path => (Path: path, Time: File.GetLastWriteTimeUtc(path)))
                         .OrderByDescending(item => item.Time)
                         .Take(limit * 3)
                         .Select(item => item.Path))
            {
                var target = Shortcuts.ResolveTarget(link);
                if (target is null || (!File.Exists(target) && !Directory.Exists(target)) || !seen.Add(target))
                {
                    continue;
                }

                result.Add(target);
                if (result.Count >= limit)
                {
                    break;
                }
            }

            return result;
        }
        catch
        {
            return new List<string>();
        }
    }

    /// <summary>
    /// 扫目录、边扫边比（PLAN-v25 F6）：跳过隐藏 / 系统的（默认的 AttributesToSkip）和 FileSearchFilter 不要的文件夹（点开头的、node_modules 这类），
    /// 没权限的跳过；层数、时间、条目数、条数先到哪个上限算哪个。返回看了多少个条目。
    /// ponytail: 每打一个字（停 180 ms 后）都重扫；要更快就在一次呼出里缓存扫过的名字。
    /// </summary>
    private static int Walk(
        IReadOnlyList<string> roots, IReadOnlyList<string> tokens, Action<string> add, WalkLimits limits,
        string systemDrive, IReadOnlyList<string> folders, CancellationToken cancellationToken)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(limits.Budget);
        var token = budget.Token;
        var visited = 0;
        var matches = 0;
        var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = limits.Depth, IgnoreInaccessible = true };
        foreach (var root in roots)
        {
            try
            {
                // 建的那一下就打开根目录：盘刚拔掉、文件夹删了在这里抛
                var entries = new FileSystemEnumerable<string>(root, static (ref FileSystemEntry entry) => entry.ToFullPath(), options)
                {
                    ShouldIncludePredicate = (ref FileSystemEntry entry) =>
                    {
                        if (++visited > limits.Entries)
                        {
                            throw new OperationCanceledException();
                        }

                        token.ThrowIfCancellationRequested();
                        return LauncherCommands.ScoreFileName(entry.FileName.ToString(), tokens) != int.MinValue;
                    },
                    // 进去也都会被滤掉的文件夹不进（同一条规矩）
                    ShouldRecursePredicate = (ref FileSystemEntry entry) =>
                        !FileSearchFilter.IsExcluded(Path.Join(entry.Directory, entry.FileName, "_"), systemDrive, folders),
                };
                foreach (var path in entries)
                {
                    add(path);
                    if (++matches >= limits.Matches)
                    {
                        return visited;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                return visited;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                Log.Warn($"files.walk-failed {ex.GetType().Name}");
            }
        }

        return visited;
    }

    private static double Elapsed(long started)
        => (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;

    [LibraryImport("shell32.dll", EntryPoint = "SHGetKnownFolderPath")]
    private static partial int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);
}
