// 资源管理器右键「压缩为 ▸ ZIP、TAR.GZ、7Z、其他格式和选项…」「解压到这里」「解压到…」（PLAN-v33，照 mac FinderMenu/Archives.swift：
// 2026-11-08 右键扩充第 2 批，TAR.GZ 38eaacb1，整体优化 61de1774 / 117dba19，格式扩充 d074953d / 2970faa2 / 4cbe71b3）。
// 都交给系统自带的 tar.exe（System32；另起进程，停得住），参数、名字、出错的说法是 Core TarArchives 的纯函数。和 mac 一样的：
// - 压缩：一样东西叫「名字.zip」，几样叫「归档.zip」，放在第一样所在的文件夹、重名加「 (2)」（加在 .tar.gz 整个扩展名前面）；
//   不同文件夹里的同名东西包里只放得下一个，不打；Mac 的杂文件（__MACOSX、._*、.DS_Store）不放进去；「压缩时跳过」的名字在任意一层都不放
//   （自己走一遍目录找出确切的路径、转义后交给 tar -X；选中的那几样自己不跳）。先打成纯 ASCII 的临时名，打完改成正式名字（不覆盖）。
// - 「其他格式和选项…」：格式（这台电脑的 tar 写得了的）、级别、分别压缩每一项、压完把原件移到回收站（先检查压缩包能完整解开：解到标准输出扔掉；
//   有被「压缩时跳过」的、没通过检查的原件不动，照实说；顶部提示带「放回原件」）。ZIP 不能设密码（Core TarArchives 文件头）。
// - 解压：先解进目标文件夹里一个隐藏的临时文件夹，里面只有一样就把它放到旁边，几样就把临时文件夹改成包的名字（同 mac / 归档实用工具），
//   重名加「 (2)」；出错、停了只删临时文件夹。
//   分卷的 RAR 不解（TarArchives.IsRarVolume：tar 只解得出第一卷里的，还照样说成功）。包旁边放不下（只读、没权限）时顶部提示带
//   「放到下载」「选择位置…」。设置里开了「解压后把压缩包移到回收站」就移，带「放回压缩包」。
// - 几个包一起解是一批（PLAN-v76，mac Archives.Extraction）：一条进度（「2/5 · 42%」）、一个「停止」停整批、最后只说一句，没解成的写出是哪个、为什么。
//   带密码的先跳过、别的接着解；回头问一次密码，挨个拿它试，打不开的再问，一直到都开了或者取消。问的时候不占着队，后面排的接着做。
//   离上一次点右键、回答密码没过几秒就直接弹框；过了（前面排着别的、包大）先出一条带「输入密码…」的提示，停半分钟，收起以后从最近的提示里点也行：
//   那时 App 已经不在前台，直接弹的框会压在别的窗口底下、拿不到键盘。密码只在内存里，不写设置、不进日志。
// Windows 自己的：
// - 网上下载来的包带着「来自网络」的标记（Zone.Identifier 数据流）：解出来的每个文件也写上（资源管理器自己解 zip 也这么做；系统 tar 不管，
//   不写的话包里的程序打开时不再有 SmartScreen 的提醒）。mac 上系统 tar 自己带过去，不用管。
// - 进度：看 tar 进程读了多少字节（GetProcessIoCounters）：压缩时对着要读的文件总大小，解压、检查时对着压缩包的大小（mac 看 tar -v 和读到包的第几个字节）。
// - 名字：系统 tar 按 ANSI 代码页读命令行和清单（Core TarArchives 文件头）：tar 的当前目录用进程的工作目录给（Unicode 的），命令行里只剩相对的名字；
//   代码页里没有的字（emoji 这类）先查出来、照实说「先改个名」。「压缩时跳过」里带这种字的路径交不过去，那几样照压不跳。
// - 名字（PLAN-v69，mac formClashes / NameRepair）：Mac 打的包里拆开存的字（「が」「한」）解出来合回一个字的写法（Core Recomposed，逐层改、不跟链接、
//   已经有同名的就不动）；zip 里只差大小写的两份（src\Readme.md 和 src\README.md）NTFS 上只剩后一个、tar 照样说成功：数出来照实说一句，
//   这时开着「解压后移到回收站」也不移原包。
// ponytail: 只数 zip 的（目录一次就读得出来）；tar 那几种要整个解一遍才列得出，不数。mac 会把被盖掉的另存一份「 2」，这里只说一声。
// ponytail: 密码放在 tar 的命令行上（--passphrase，同 mac：tar 只认它和终端输入），本机同一个用户的进程看得到。
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static partial class ExplorerArchives
{
    /// <summary>怎么压（一键压缩是标准级别、不分开、不移原件）。</summary>
    public sealed record Choice(ArchiveFormat Format, ArchiveLevel Level = ArchiveLevel.Normal, bool Separately = false, bool TrashOriginals = false);

    private sealed record TarRun(int ExitCode, string Errors, bool Stopped);

    /// <summary>一个包的结果：成了的包、原件移到回收站的那几样；没成的原因；原件没动的原因。</summary>
    private sealed record Packed(string? Archive, string? Failure, List<RecycledItem> Recycled, string? Kept, bool Stopped);

    private sealed record Unpacked(string? Result, string? Failure, bool AsksPassword, bool Unwritable, bool Stopped, RecycledItem? Recycled, bool ArchiveKept, int Clashes = 0);

    /// <summary>
    /// 一批解压：选中的那几个、放到哪（null = 各自旁边）、解完移不移到回收站。Results：已经有了结果的；Stopped：点了「停止」，没轮到的不做了；
    /// Asked：上一次用户点右键、答密码是什么时候（离现在近才直接弹框）。只在 UI 线程上改。
    /// </summary>
    private sealed class Extraction(List<string> archives, string? into, bool trash)
    {
        public readonly List<string> Archives = archives;
        public readonly string? Into = into;
        public readonly bool Trash = trash;
        public readonly List<(string Archive, Unpacked Result)> Results = new();
        public bool Stopped;
        public long Asked = Environment.TickCount64;

        public string FolderFor(string archive) => Into ?? Path.GetDirectoryName(archive) ?? archive;
    }

    /// <summary>几个包里的第几个：进度条按整批走，小字前面写「2/5」（mac run 的 tell）。</summary>
    private sealed class Nth(IProgress<(double Fraction, string Detail)> whole, int index, int count) : IProgress<(double Fraction, string Detail)>
    {
        public void Report((double Fraction, string Detail) value)
            => whole.Report(((index + value.Fraction) / count, $"{index + 1}/{count} · {value.Detail}"));
    }

    private static TarCaps Caps => ExplorerMenuHost.Caps;

    // MARK: 压缩

    public static async Task CompressWithOptionsAsync(List<string> paths)
    {
        var items = await Task.Run(() => Present(paths));
        if (items.Count == 0)
        {
            NoticeHost.Show(T("没有压缩"), T("选中的东西不在了"), NoticeTone.Warning);
            return;
        }

        if (await ExplorerDialogs.AskCompressAsync(items) is { } choice)
        {
            await CompressAsync(items, choice);
        }
    }

    /// <summary>
    /// done：只打一个包、打成了时交给它去说（刘海岛的暂存，PLAN-v67），不出平常那条提示。into：包放到这个文件夹（null = 第一样旁边）；
    /// 有一个位置写不了就先说一声、整批不做，提示上能换个地方整批重做（mac compress / compressEach 的 elsewhere）。
    /// </summary>
    public static async Task CompressAsync(List<string> paths, Choice choice, Action<string>? done = null, string? into = null)
    {
        var items = await Task.Run(() => Present(paths));
        if (items.Count == 0)
        {
            NoticeHost.Show(T("没有压缩"), T("选中的东西不在了"), NoticeTone.Warning);
            return;
        }

        if (ExplorerMenuHost.TarMissing || !TarArchives.Writable(Caps).Contains(choice.Format))
        {
            NoticeHost.Show(T("没有压缩"), T("这台电脑自带的 tar 打不了 {0}", TarArchives.Title(choice.Format)), NoticeTone.Warning);
            return;
        }

        var skip = TarArchives.SkipNames(SettingsService.Current.FinderCompressSkip);
        var packs = choice.Separately && items.Count > 1 ? items.Select(item => new List<string> { item }).ToList() : new List<List<string>> { items };
        await ExplorerQueue.RunAsync(T("正在压缩"), async (progress, token) =>
        {
            var folders = packs.Select(pack => FolderFor(pack, into)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (await Task.Run(() => folders.FirstOrDefault(folder => !CanWrite(folder))) is { } blocked)
            {
                Log.Info("explorer.compress-unwritable");
                return () => NoticeHost.Show(T("没有压缩"), T("这个位置是只读的，或者没有权限写"), NoticeTone.Warning,
                    Elsewhere(blocked, place => _ = CompressAsync(items, choice, done, place)));
            }

            var results = new List<Packed>();
            foreach (var pack in packs)
            {
                if (token.IsCancellationRequested)
                {
                    break;
                }

                results.Add(await Task.Run(() => Pack(pack, FolderFor(pack, into), choice, skip, progress, token)));
                if (results[^1].Stopped)
                {
                    break;
                }
            }

            Log.Info($"explorer.compressed format={TarArchives.Key(choice.Format)} packs={packs.Count} made={results.Count(result => result.Archive is not null)}");
            return () =>
            {
                if (done is not null && results is [{ Archive: { } made }])
                {
                    done(made);
                }
                else
                {
                    ReportPacks(results, packs.Count);
                }
            };
        });
    }

    /// <summary>还在的那几样（盘根不算：没有名字、整个盘不这样打）。</summary>
    private static List<string> Present(List<string> paths)
        => paths.Where(path => ExplorerMenuHost.Exists(path) && Path.GetFileName(path.TrimEnd('\\')).Length > 0)
            .Select(path => path.TrimEnd('\\'))
            .ToList();

    /// <summary>包放在哪：另选了就是那里，不然是第一样所在的文件夹。</summary>
    private static string FolderFor(List<string> items, string? into) => into ?? Path.GetDirectoryName(items[0]) ?? items[0];

    /// <summary>这个文件夹里建不建得了文件（建一个空的、关掉就没了）：权限、只读的盘、断开的网络盘一试就知道，不用自己算。</summary>
    private static bool CanWrite(string folder)
    {
        try
        {
            using var probe = new FileStream(Path.Combine(folder, ".kitty-" + Guid.NewGuid().ToString("N")), FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 1, FileOptions.DeleteOnClose);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>写不了时换个地方重做的两个按钮（mac elsewhere，拍板 B1）：「放到下载」（写不了的就是它时不给）、「选择位置…」。</summary>
    private static NoticeAction[] Elsewhere(string blocked, Action<string> redo)
    {
        var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        var choose = new NoticeAction(T("选择位置…"), async () =>
        {
            if (await ExplorerDialogs.PickFolderAsync() is { } folder)
            {
                redo(folder);
            }
        });
        return string.Equals(blocked.TrimEnd('\\'), downloads, StringComparison.OrdinalIgnoreCase)
            ? new[] { choose }
            : new[] { new NoticeAction(T("放到下载"), () => redo(downloads)), choose };
    }

    private static Packed Failed(string reason) => new(null, reason, new List<RecycledItem>(), null, false);

    private static Packed Pack(List<string> items, string folder, Choice choice, List<string> skip, IProgress<(double, string)> progress, CancellationToken token)
    {
        var names = items.Select(item => Path.GetFileName(item)).ToList();
        if (TarArchives.Clash(names) is { } clash)
        {
            return Failed(T("「{0}」重名：不同文件夹里的同名东西，包里只放得下一个", clash));
        }

        var groups = items.GroupBy(item => Path.GetDirectoryName(item) ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => string.Equals(group.Key, folder, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .Select(group => (group.Key, (IReadOnlyList<string>)group.Select(item => Path.GetFileName(item)).ToList()))
            .ToList();
        var lines = TarArchives.ListLines(groups, folder);
        if (lines.FirstOrDefault(line => !Representable(line)) is { } bad)
        {
            return Failed(T("「{0}」的名字里有系统 tar 认不了的字，先改个名再压缩", Path.GetFileName(bad.TrimEnd('\\'))));
        }

        var (total, skipped) = Scan(groups, skip, token);
        var stamp = ".kitty-" + Guid.NewGuid().ToString("N");
        var temp = stamp + TarArchives.Extension(choice.Format);
        var list = stamp + ".list";
        var excludes = skipped.Count > 0 ? stamp + ".skip" : null;
        var tempPath = Path.Combine(folder, temp);
        try
        {
            File.WriteAllBytes(Path.Combine(folder, list), Ansi.GetBytes(string.Join('\n', lines) + "\n"));
            if (excludes is not null)
            {
                // 代码页里没有的字交不过去（换成「?」会被当成通配）：那几样照压不跳
                var escaped = skipped.Select(TarArchives.Escaped).Where(Representable);
                File.WriteAllBytes(Path.Combine(folder, excludes), Ansi.GetBytes(string.Join('\n', escaped) + "\n"));
            }

            var archiveName = TarArchives.ArchiveName(names, choice.Format);
            var run = RunTar(TarArchives.CompressArguments(choice.Format, temp, list, excludes, choice.Level, TarArchives.VolumeName(archiveName, choice.Format)),
                folder, total, progress, token);
            if (run.Stopped)
            {
                return new Packed(null, null, new List<RecycledItem>(), null, true);
            }

            if (run.ExitCode != 0 || !File.Exists(tempPath))
            {
                Log.Warn($"explorer.compress-failed exit={run.ExitCode}");
                return Failed(TarArchives.Failure(run.Errors, extract: false, Caps));
            }

            // 移原件之前先检查包能完整解开（同 mac packChecked）
            string? kept = null;
            if (choice.TrashOriginals)
            {
                var check = RunTar(TarArchives.VerifyArguments(temp), folder, new FileInfo(tempPath).Length, progress, token, discardOutput: true, label: T("正在检查压缩包"));
                kept = check.Stopped ? T("停了，原件没动")
                    : check.ExitCode != 0 ? T("压缩包没通过检查，原件没动")
                    : skipped.Count > 0 ? T("有按「压缩时跳过」没放进包里的，原件没动")
                    : null;
            }

            var suffix = TarArchives.Extension(choice.Format);
            var landed = ExplorerFiles.Land(tempPath,
                Path.Combine(folder, ExplorerMenuRules.FreeName(archiveName, candidate => ExplorerMenuHost.Exists(Path.Combine(folder, candidate)), suffix)),
                isDir: false);
            if (landed is null)
            {
                return Failed(T("没能放到旁边"));
            }

            var recycled = new List<RecycledItem>();
            if (choice.TrashOriginals && kept is null)
            {
                var left = 0;
                string? problem = null;
                for (var index = 0; index < items.Count; index++)
                {
                    if (token.IsCancellationRequested)
                    {
                        // 停在半截：移走的能「放回原件」，没轮到的还在原处
                        kept = T("停了，还有 {0} 样原件没动", left + items.Count - index);
                        break;
                    }

                    ExplorerQueue.Step(progress, index, items.Count);
                    if (LauncherOpeners.Recycle(items[index], out var record) is { } reason)
                    {
                        left++;
                        problem ??= reason;
                    }
                    else if (record is not null)
                    {
                        recycled.Add(record);
                    }
                }

                kept ??= left > 0 ? T("{0}（{1}）", T("有 {0} 样没能移到回收站", left), problem) : null;
            }

            return new Packed(landed, null, recycled, kept, false);
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            Log.Warn($"explorer.tar-start-failed {ex.NativeErrorCode}");
            return Failed(T("系统的 tar 没能运行"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"explorer.compress-io {ex.GetType().Name}");
            return Failed(ErrorText.For(ex));
        }
        finally
        {
            ExplorerFiles.Delete(Path.Combine(folder, list), isDir: false);
            if (excludes is not null)
            {
                ExplorerFiles.Delete(Path.Combine(folder, excludes), isDir: false);
            }

            ExplorerFiles.Delete(tempPath, isDir: false);
        }
    }

    /// <summary>
    /// 要读多少字节（进度条用），和「压缩时跳过」要跳的确切路径（tar 里的写法：选中那一样的名字开头、「\」分隔，Escaped 换成「/」）。
    /// 选中的那几样自己不跳；跳了的不进去、不算大小；链接不跟进去（tar 也不跟）。
    /// </summary>
    private static (long Total, List<string> Skipped) Scan(List<(string Folder, IReadOnlyList<string> Names)> groups, List<string> skip, CancellationToken token)
    {
        long total = 0;
        var skipped = new List<string>();
        void Walk(DirectoryInfo directory, string relative)
        {
            IEnumerable<FileSystemInfo> entries;
            try
            {
                entries = directory.EnumerateFileSystemInfos().ToList();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return;
            }

            foreach (var entry in entries)
            {
                token.ThrowIfCancellationRequested();
                var path = relative + "\\" + entry.Name;
                if (skip.Any(pattern => TarArchives.SkipMatches(entry.Name, pattern)))
                {
                    skipped.Add(path);
                    continue;
                }

                if (entry is FileInfo file)
                {
                    total += file.Length;
                }
                else if (entry is DirectoryInfo child && child.LinkTarget is null)
                {
                    Walk(child, path);
                }
            }
        }

        try
        {
            foreach (var (folder, names) in groups)
            {
                foreach (var name in names)
                {
                    var full = Path.Combine(folder, name);
                    if (File.Exists(full))
                    {
                        total += new FileInfo(full).Length;
                    }
                    else if (Directory.Exists(full))
                    {
                        Walk(new DirectoryInfo(full), name);
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            // 停了：tar 那一步马上就会看到
        }

        return (total, skipped);
    }

    private static void ReportPacks(List<Packed> results, int count)
    {
        var made = results.Where(result => result.Archive is not null).ToList();
        var recycled = made.SelectMany(result => result.Recycled).ToList();
        var actions = new List<NoticeAction>();
        if (made.Count > 0)
        {
            actions.Add(NoticeActions.Reveal(made[0].Archive!));
        }

        if (recycled.Count > 0)
        {
            actions.Add(new NoticeAction(T("放回原件"), () => _ = PutBackAsync(recycled, T("已放回原件"))));
        }

        var kept = made.Select(result => result.Kept).FirstOrDefault(reason => reason is not null);
        if (count == 1)
        {
            var only = results.FirstOrDefault();
            if (only is null || only.Stopped)
            {
                NoticeHost.Show(T("已停止压缩"), string.Empty, NoticeTone.Normal);
            }
            else if (only.Failure is { } failure)
            {
                NoticeHost.Show(T("没能压缩"), failure, NoticeTone.Error);
            }
            else
            {
                var detail = T("「{0}」", Path.GetFileName(only.Archive)) + " · " + LauncherText.Memory(ExplorerFiles.SizeOf(only.Archive!));
                // 只移了一部分的说没移的那几样（mac kept）；移走的能放回
                detail += kept is not null ? " · " + kept : recycled.Count > 0 ? " · " + T("原件移到了回收站") : string.Empty;
                NoticeHost.Show(T("已压缩"), detail, kept is not null ? NoticeTone.Warning : NoticeTone.Success, actions.ToArray());
            }

            return;
        }

        // 分别压缩（同 mac reportEach）：没做完的也把做好的那几样原件去了哪说清楚
        var moved = kept is not null ? " · " + kept : recycled.Count > 0 ? " · " + T("做好的那几样原件移到了回收站") : string.Empty;
        var failed = results.Count(result => result.Failure is not null);
        if (results.Any(result => result.Stopped) || results.Count < count)
        {
            NoticeHost.Show(T("已停止压缩"), T("压好了 {0} 个", made.Count) + moved, NoticeTone.Normal, actions.ToArray());
        }
        else if (failed > 0)
        {
            NoticeHost.Show(T("没能全部压缩"), T("{0} 个压缩包 · {1} 个没压成：{2}", made.Count, failed, results.First(result => result.Failure is not null).Failure) + moved,
                NoticeTone.Warning, actions.ToArray());
        }
        else
        {
            NoticeHost.Show(T("已分别压缩"),
                T("{0} 个压缩包", made.Count) + (kept is not null ? " · " + kept : recycled.Count > 0 ? " · " + T("原件移到了回收站") : string.Empty),
                kept is not null ? NoticeTone.Warning : NoticeTone.Success, actions.ToArray());
        }
    }

    /// <summary>「放回原件」「放回压缩包」：从回收站挪回原处（不覆盖，同 PLAN-v30 启动器的撤销）。title：放回之后那一句（「已放回原件」）。</summary>
    private static async Task PutBackAsync(List<RecycledItem> items, string title)
    {
        var problems = await Task.Run(() => items.Select(LauncherOpeners.PutBack).OfType<string>().ToList());
        if (problems.Count == 0)
        {
            NoticeHost.Show(title, items.Count == 1 ? T("「{0}」", Path.GetFileName(items[0].Original)) : T("{0} 样", items.Count), NoticeTone.Success,
                NoticeActions.Reveal(items[0].Original));
            return;
        }

        NoticeHost.Show(T("有 {0} 样没能放回", problems.Count), problems[0], NoticeTone.Warning);
    }

    // MARK: 解压

    public static async Task ChooseAndExtractAsync(List<string> paths)
    {
        if (await ExplorerDialogs.PickFolderAsync() is { } folder)
        {
            Extract(paths, folder);
        }
    }

    /// <summary>「解压到这里」（into = null：压缩包旁边）、「解压到…」：选中的几个是一批，排一个活。</summary>
    public static void Extract(List<string> paths, string? into)
    {
        if (ExplorerMenuHost.TarMissing)
        {
            NoticeHost.Show(T("没有解压"), T("这台电脑上没有系统自带的 tar"), NoticeTone.Warning);
            return;
        }

        // 选了几样时菜单只看右键的那一样：一起选中的别的文件不算（mac Archives.start 的 filter(isArchive)）。只看名字，不碰盘
        var suffixes = TarArchives.ReadableSuffixes(Caps);
        var archives = paths.Where(path => TarArchives.Suffix(Path.GetFileName(path), suffixes) is not null).ToList();
        if (archives.Count == 0)
        {
            NoticeHost.Show(T("没有解压"), T("压缩包不在了，或者不是这台电脑能解的格式"), NoticeTone.Warning);
            return;
        }

        _ = RunAsync(new Extraction(archives, into, SettingsService.Current.FinderTrashAfterExtract), archives, null);
    }

    /// <summary>
    /// 解这一批里的 archives（头一回是全部、没有密码；之后是还锁着的那几个、拿着刚给的密码）：挨个解，要密码的、密码不对的先记着、接着解下一个，
    /// 做完再一起问（mac run）。停了的、没有锁着的了就说结果。
    /// </summary>
    private static async Task RunAsync(Extraction batch, List<string> archives, string? password)
    {
        var locked = new List<string>();
        var opened = false;
        var finished = 0;
        var again = password is not null;
        // 中途出了没料到的错：队列说「没做成」，别再来问密码
        batch.Stopped = true;
        var title = archives.Count == 1 ? T("正在解压「{0}」…", Path.GetFileName(archives[0])) : T("正在解压 {0} 个压缩包…", archives.Count);
        await ExplorerQueue.RunAsync(title, async (progress, token) =>
        {
            foreach (var archive in archives)
            {
                var step = archives.Count == 1 ? progress : new Nth(progress, finished, archives.Count);
                var unpacked = await Task.Run(() => Unpack(archive, batch.FolderFor(archive), password, batch.Trash, step, token));
                if (unpacked.Stopped)
                {
                    break;
                }

                finished++;
                if (unpacked.AsksPassword)
                {
                    locked.Add(archive);
                }
                else
                {
                    opened |= unpacked.Result is not null;
                    batch.Results.Add((archive, unpacked));
                }
            }

            batch.Stopped = finished < archives.Count;
            Log.Info($"explorer.extracted count={archives.Count} done={finished} made={batch.Results.Count(item => item.Result.Result is not null)} locked={locked.Count} again={again}");
            return batch.Stopped || locked.Count == 0 ? () => Conclude(batch) : null;
        });
        if (!batch.Stopped && locked.Count > 0)
        {
            await UnlockAsync(batch, locked, wrong: again && !opened);
        }
    }

    /// <summary>还锁着的那几个（mac unlock）：用户刚点过右键、刚答过密码就直接问，不然先说一声，点「输入密码…」再问。</summary>
    private static async Task UnlockAsync(Extraction batch, List<string> locked, bool wrong)
    {
        if (Environment.TickCount64 - batch.Asked <= AskNowMilliseconds)
        {
            await AskAsync(batch, locked, wrong);
            return;
        }

        var (title, detail) = TarArchives.PasswordNotice(locked.Select(archive => Path.GetFileName(archive)).ToList(), wrong, Told(batch));
        var asked = false;
        NoticeHost.ShowFor(30, title, detail, NoticeTone.Normal, new NoticeAction(T("输入密码…"), () =>
        {
            // 露着的和最近的提示里的是同一个：点过一次就不再问第二遍
            if (!asked)
            {
                asked = true;
                _ = AskAsync(batch, locked, wrong);
            }
        }, Opens: true));
    }

    private static async Task AskAsync(Extraction batch, List<string> locked, bool wrong)
    {
        if (await ExplorerDialogs.AskPasswordAsync(locked.Select(archive => Path.GetFileName(archive)).ToList(), wrong) is { } password)
        {
            batch.Asked = Environment.TickCount64;
            await RunAsync(batch, locked, password);
        }
        else if (batch.Results.Count == 0)
        {
            // 一个都没解、自己取消的：说一声没有解压就行
            NoticeHost.Show(T("没有解压"), batch.Archives.Count == 1 ? T("「{0}」", Path.GetFileName(batch.Archives[0])) : T("{0} 个压缩包", batch.Archives.Count), NoticeTone.Normal);
        }
        else
        {
            batch.Results.AddRange(locked.Select(archive => (archive, Failure(T("没有输入密码")))));
            Conclude(batch);
        }
    }

    /// <summary>这一批已经有了结果的，写成 Core 认的样子（写不了的位置也算没成）。</summary>
    private static List<UnpackResult> Told(Extraction batch)
        => batch.Results.Select(item => new UnpackResult(
            Path.GetFileName(item.Archive), item.Result.Unwritable ? T("这个位置是只读的，或者没有权限写") : item.Result.Failure, item.Result.Clashes)).ToList();

    /// <summary>解完说一声（mac conclude）：只选了一个的照 ReportUnpack；几个的只说一句，没成的写出是哪个；停了的说做好了几个。</summary>
    private static void Conclude(Extraction batch)
    {
        if (batch.Archives.Count == 1)
        {
            ReportUnpack(batch);
            return;
        }

        var told = Told(batch);
        var made = batch.Results.Where(item => item.Result.Result is not null).Select(item => item.Result).ToList();
        var recycled = made.Select(result => result.Recycled).OfType<RecycledItem>().ToList();
        var blocked = batch.Results.Where(item => item.Result.Unwritable).Select(item => item.Archive).ToList();
        var actions = new List<NoticeAction>();
        if (made.Count > 0)
        {
            actions.Add(NoticeActions.Reveal(made[0].Result!));
        }

        if (recycled.Count > 0)
        {
            actions.Add(new NoticeAction(T("放回压缩包"), () => _ = PutBackAsync(recycled, T("已放回压缩包"))));
        }

        if (batch.Stopped)
        {
            var failures = told.Where(result => result.Failure is not null).Select(result => (result.Name, result.Failure!)).ToList();
            var detail = string.Join(" · ", new[]
            {
                made.Count > 0 ? T("做好了 {0} 个", made.Count) : null,
                ExplorerMenuRules.Problems(failures, batch.Archives.Count),
            }.OfType<string>());
            NoticeHost.Show(T("已停止解压"), detail, NoticeTone.Normal, actions.ToArray());
            return;
        }

        if (blocked.Count > 0)
        {
            // 写不了的那几个换个地方再解；一个都没成、都是写不了的，两个按钮都给
            var elsewhere = Elsewhere(batch.FolderFor(blocked[0]), place => Extract(blocked, place));
            if (blocked.Count == batch.Results.Count)
            {
                NoticeHost.Show(T("没有解压这 {0} 个压缩包", blocked.Count), T("这个位置是只读的，或者没有权限写"), NoticeTone.Warning, elsewhere);
                return;
            }

            actions.Add(elsewhere[^1]);
        }

        var (title, said, tone) = TarArchives.UnpackSummary(told, recycled.Count > 0, made.Any(result => result.ArchiveKept));
        NoticeHost.Show(title, said, tone switch
        {
            UnpackTone.Success => NoticeTone.Success,
            UnpackTone.Error => NoticeTone.Error,
            _ => NoticeTone.Warning,
        }, actions.ToArray());
    }

    /// <summary>离用户点右键、答密码多久以内直接弹密码框（这时 App 还拿得到键盘）。</summary>
    private const long AskNowMilliseconds = 5000;

    private static Unpacked Failure(string? reason) => new(null, reason, false, false, false, null, false);

    /// <summary>读包开头那几十个字节看是不是分卷的；读不出来当不是（照常解，tar 会说读不出来）。</summary>
    private static bool IsRarVolume(string archive)
    {
        try
        {
            using var stream = File.OpenRead(archive);
            var head = new byte[64];
            return TarArchives.IsRarVolume(head.AsSpan(0, stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>解一个（线程池里）。在不在、认不认得、名字交不交得给系统 tar、是不是分卷的 RAR 先看，说得出原因的不动手。</summary>
    private static Unpacked Unpack(
        string archive, string destination, string? password, bool trash, IProgress<(double Fraction, string Detail)> progress, CancellationToken token)
    {
        if (token.IsCancellationRequested)
        {
            return new Unpacked(null, null, false, false, true, null, false);
        }

        var name = Path.GetFileName(archive);
        var parent = Path.GetDirectoryName(archive) ?? archive;
        var suffixes = TarArchives.ReadableSuffixes(Caps);
        if (!File.Exists(archive) || TarArchives.Suffix(name, suffixes) is null)
        {
            return Failure(T("压缩包不在了，或者不是这台电脑能解的格式"));
        }

        // tar 的当前目录是目标文件夹里的临时文件夹：包就在目标文件夹里时只写「..\名字」，命令行里没有长路径
        var argument = string.Equals(destination.TrimEnd('\\'), parent.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) ? @"..\" + name : archive;
        if (!Representable(argument))
        {
            return Failure(T("名字里有系统 tar 认不了的字，先改个名再解压"));
        }

        if (password is not null && !Representable(password))
        {
            // 命令行交不过去（会变成别的字，怎么输都不对）：说清楚，不再问
            return Failure(T("密码里有系统 tar 认不了的字，这里解不开"));
        }

        if (name.EndsWith(".rar", StringComparison.OrdinalIgnoreCase) && IsRarVolume(archive))
        {
            return Failure(T("分卷的 RAR（.part1.rar 这种）这里解不开"));
        }

        var work = Path.Combine(destination, ".kitty-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(work);
            File.SetAttributes(work, FileAttributes.Directory | FileAttributes.Hidden);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 动手之前先看放不放得下（同 mac unwritable：不然 tar 只说一句打不开）
            ExplorerFiles.Delete(work, isDir: true);
            return new Unpacked(null, null, false, true, false, null, false);
        }

        var keep = false;
        try
        {
            var run = RunTar(TarArchives.ExtractArguments(argument, password), work, new FileInfo(archive).Length, progress, token);
            if (run.Stopped)
            {
                return new Unpacked(null, null, false, false, true, null, false);
            }

            if (run.ExitCode != 0)
            {
                Log.Warn($"explorer.extract-failed exit={run.ExitCode}");
                return TarArchives.AsksPassword(run.Errors)
                    ? new Unpacked(null, null, true, false, false, null, false)
                    : Failure(TarArchives.Failure(run.Errors, extract: true, Caps, TarArchives.Suffix(name, suffixes)));
            }

            MarkOfTheWeb(archive, work);
            Recompose(work);
            var entries = Directory.EnumerateFileSystemEntries(work).ToList();
            if (entries.Count == 0)
            {
                return Failure(T("压缩包里是空的"));
            }

            string? result;
            if (entries.Count == 1)
            {
                // 只有一样：放到旁边
                var only = entries[0];
                var isDir = Directory.Exists(only);
                result = ExplorerFiles.Land(only, Path.Combine(destination, ExplorerFiles.FreeName(Path.GetFileName(only), destination, isDir)), isDir);
            }
            else
            {
                // 几样：临时文件夹就是结果，改成包的名字
                File.SetAttributes(work, FileAttributes.Directory);
                var stem = TarArchives.Stem(name, suffixes);
                stem = TarArchives.Recomposed(stem) ?? stem;
                result = ExplorerFiles.Land(work, Path.Combine(destination, ExplorerFiles.FreeName(stem, destination, isDir: true)), isDir: true);
                keep = result is not null;
            }

            if (result is null)
            {
                return Failure(T("没能放到压缩包旁边"));
            }

            var clashes = CountClashes(archive);
            RecycledItem? recycled = null;
            var archiveKept = false;
            // 有被盖掉的：原包里才有全的，不移走
            if (trash && clashes == 0)
            {
                archiveKept = LauncherOpeners.Recycle(archive, out recycled) is not null;
            }

            return new Unpacked(result, null, false, false, false, recycled, archiveKept, clashes);
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            Log.Warn($"explorer.tar-start-failed {ex.NativeErrorCode}");
            return Failure(T("系统的 tar 没能运行"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"explorer.extract-io {ex.GetType().Name}");
            return Failure(ErrorText.For(ex));
        }
        finally
        {
            if (!keep)
            {
                ExplorerFiles.Delete(work, isDir: true);
            }
        }
    }

    /// <summary>只选了一个包的那一句。</summary>
    private static void ReportUnpack(Extraction batch)
    {
        var archive = batch.Archives[0];
        var name = Path.GetFileName(archive);
        if (batch.Stopped)
        {
            NoticeHost.Show(T("已停止解压"), T("「{0}」", name), NoticeTone.Normal);
            return;
        }

        var result = batch.Results[0].Result;
        if (result.Unwritable)
        {
            // 同 mac 拍板 B1：只读的盘、没有写权限的文件夹，换个地方再做。说的是这一次写不了的那个位置（另选的也写不了时
            // 不能还说「压缩包旁边」），写不了的就是下载文件夹时不再给「放到下载」
            NoticeHost.Show(T("没有解压「{0}」", name), T("这个位置是只读的，或者没有权限写"), NoticeTone.Warning,
                Elsewhere(batch.FolderFor(archive), place => Extract(batch.Archives, place)));
            return;
        }

        if (result.Failure is { } failure)
        {
            NoticeHost.Show(T("没能解压「{0}」", name), failure, NoticeTone.Error);
            return;
        }

        var actions = new List<NoticeAction> { NoticeActions.Reveal(result.Result!) };
        var detail = T("「{0}」", Path.GetFileName(result.Result));
        if (result.Recycled is { } recycled)
        {
            detail += " · " + T("压缩包移到了回收站");
            actions.Add(new NoticeAction(T("放回压缩包"), () => _ = PutBackAsync(new List<RecycledItem> { recycled }, T("已放回压缩包"))));
        }
        else if (result.ArchiveKept)
        {
            detail += " · " + T("压缩包没能移到回收站");
        }

        if (result.Clashes > 0)
        {
            detail = T("有 {0} 个文件在这块盘上和别的重名，只留下了一个", result.Clashes);
        }

        NoticeHost.Show(T("已解压"), detail, result.ArchiveKept || result.Clashes > 0 ? NoticeTone.Warning : NoticeTone.Success, actions.ToArray());
    }

    /// <summary>zip 里只差大小写、解出来只剩一个的有几个（Core CaseClashes）；不是 zip、读不出目录的是 0。</summary>
    private static int CountClashes(string archive)
    {
        if (!archive.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        try
        {
            using var zip = System.IO.Compression.ZipFile.OpenRead(archive);
            return TarArchives.CaseClashes(zip.Entries.Select(entry => entry.FullName.Replace('\\', '/')));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
        {
            Log.Warn($"explorer.clashes-failed {ex.GetType().Name}");
            return 0;
        }
    }

    /// <summary>
    /// 解出来的名字里拆开存的字合回去（Core Recomposed）：先里后外，一层一层改；链接只改它自己的名字、不进去（它指着的在临时文件夹外面）；
    /// 旁边已经有合好的同名的不动。改不了的跳过。
    /// </summary>
    private static void Recompose(string folder)
    {
        List<FileSystemInfo> entries;
        try
        {
            entries = new DirectoryInfo(folder).EnumerateFileSystemInfos().ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var entry in entries)
        {
            var isFolder = (entry.Attributes & FileAttributes.Directory) != 0;
            if (isFolder && (entry.Attributes & FileAttributes.ReparsePoint) == 0)
            {
                Recompose(entry.FullName);
            }

            if (TarArchives.Recomposed(entry.Name) is not { } name)
            {
                continue;
            }

            var target = Path.Combine(folder, name);
            if (ExplorerMenuHost.Exists(target))
            {
                continue;
            }

            try
            {
                if (isFolder)
                {
                    Directory.Move(entry.FullName, target);
                }
                else
                {
                    File.Move(entry.FullName, target);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Warn($"explorer.recompose-failed {ex.GetType().Name}");
            }
        }
    }

    /// <summary>
    /// 包带着「来自网络」的标记（Zone.Identifier 数据流，浏览器下载时写的）：解出来的每个文件也写上同样的（同资源管理器自己解 zip），
    /// 包里的程序打开时照样有 SmartScreen 的提醒。没有标记、盘不支持数据流（FAT32 的 U 盘）、写不上的跳过。
    /// </summary>
    private static void MarkOfTheWeb(string archive, string folder)
    {
        string zone;
        try
        {
            zone = File.ReadAllText(archive + ":Zone.Identifier");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return;
        }

        if (!zone.Contains("ZoneId", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var marked = 0;
        // 包里的链接不跟：写到链接上等于写到它指着的、解压文件夹外面的那个文件
        foreach (var file in ExplorerFiles.Walk(new DirectoryInfo(folder)).OfType<FileInfo>().Where(file => !ExplorerFiles.IsLink(file)))
        {
            try
            {
                File.WriteAllText(file.FullName + ":Zone.Identifier", zone);
                marked++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                // 只读的文件这类：跳过
            }
        }

        Log.Info($"explorer.motw marked={marked}");
    }

    // MARK: 跑 tar

    /// <summary>
    /// 跑一次系统 tar（当前目录 directory），每 0.25 秒看一眼它读了多少字节报进度（对着 total），停了就结束它。discardOutput：把标准输出读走扔掉
    /// （检查压缩包时每一样都解到标准输出）。标准错误留着认原因（里面有文件名：只拿来比对，不进日志）。起不来抛 Win32Exception。
    /// </summary>
    private static TarRun RunTar(List<string> arguments, string directory, long total, IProgress<(double, string)> progress, CancellationToken token,
        bool discardOutput = false, string? label = null)
    {
        var start = new ProcessStartInfo(ExplorerMenuHost.TarPath)
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true,
            RedirectStandardOutput = discardOutput,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start) ?? throw new System.ComponentModel.Win32Exception();
        // 万一要从标准输入问什么（密码这类），读到的是结尾，不会一直等
        process.StandardInput.Close();
        var errors = process.StandardError.ReadToEndAsync();
        var output = discardOutput ? process.StandardOutput.BaseStream.CopyToAsync(Stream.Null) : Task.CompletedTask;
        while (!process.WaitForExit(250))
        {
            if (token.IsCancellationRequested)
            {
                try
                {
                    process.Kill();
                    process.WaitForExit();
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    // 已经退了
                }

                return new TarRun(-1, string.Empty, true);
            }

            if (total > 0 && GetProcessIoCounters(process.Handle, out var counters))
            {
                var read = (long)Math.Min(counters.ReadTransferCount, (ulong)total);
                var fraction = Math.Min(0.99, read / (double)total);
                progress.Report((fraction, label is null ? ExplorerQueue.Detail(read, total) : $"{label} · {(int)(fraction * 100)}%"));
            }
        }

        process.WaitForExit();
        try
        {
            output.Wait();
        }
        catch (AggregateException)
        {
            // 管道断了：不影响退出码
        }

        return new TarRun(process.ExitCode, errors.Result, false);
    }

    // MARK: 代码页

    private static readonly Lazy<Encoding> AnsiEncoding = new(() =>
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding((int)GetACP(), EncoderFallback.ExceptionFallback, DecoderFallback.ReplacementFallback);
    });

    /// <summary>系统的 ANSI 代码页（tar 按它读命令行和清单）；没有的字抛 EncoderFallbackException（先用 Representable 筛过）。GetBytes 不带 BOM。</summary>
    private static Encoding Ansi => AnsiEncoding.Value;

    /// <summary>这段字放进系统 tar 的命令行、清单里会不会走样（代码页里有没有）。</summary>
    private static bool Representable(string text)
    {
        try
        {
            Ansi.GetBytes(text);
            return true;
        }
        catch (EncoderFallbackException)
        {
            return false;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetProcessIoCounters(IntPtr process, out IoCounters counters);

    [LibraryImport("kernel32.dll")]
    private static partial uint GetACP();
}

/// <summary>提示：停多久自己说了算的那一种（「输入密码…」要停半分钟）。只有这里用，归 island 块的 Notice.cs 里有了同样的就删掉这份。</summary>
internal sealed partial class NoticeHost
{
    /// <summary>同 Show，停 seconds 秒（mac content.dwell）：平常带按钮的几秒就收，在别处忙着会没看见。</summary>
    public static void ShowFor(double seconds, string title, string detail, NoticeTone tone, params NoticeAction[] actions)
    {
        _current ??= new NoticeHost();
        _current.ShowCore(title, detail, tone, null, actions, seconds);
    }
}
