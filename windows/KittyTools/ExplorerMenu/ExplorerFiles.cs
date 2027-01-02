// 资源管理器右键「移动到 ▸」「复制到 ▸」（PLAN-v33，照 mac FinderMenu/FileMoves.swift：2026-11-08 右键扩充第 1 批，撤销 2026-11-17 拍板 B4）。
// 子菜单列桌面、文档、下载、最近选过的、插着的盘（PLAN-v45 复查 §7.1 #13，同 mac；列法在 ExplorerMenuRules.TransferTargets），点了直接搬（TransferToAsync）；
// 最后「选择文件夹…」弹系统的选文件夹框（ExplorerDialogs.PickFolderAsync），选的记进最近选过的。
// 守住「不丢用户的东西」（同 mac）：
// - 不覆盖：名字在真正动手时才算，重名加「 (2)」（Windows 的写法，ExplorerMenuRules.FreeName；不分大小写）；落到正式名字那一步用「目标已存在就失败」的
//   File.Move / Directory.Move，算完到落下之间别人占了就再让一个名字。
// - 同一块盘上移动 = 直接改名。跨盘移动、复制 = 先拷到目标文件夹里一个临时名「.kitty-…」，拷完改成正式名字，移动的这时才删原件；
//   「停止」、出错只删临时名，原件、别人的文件都不碰。原件删不掉（只读、被占着）照实说。
// - 文件夹里的联接点、符号链接不跟进去（会绕回自己）、不拷，做完说几个没拷；OneDrive 这类云文件照常拷（它们不是链接）。
// - 跨盘移动：有没拷的链接，或者拷完再数一遍、原件里比拷过去的多（拷的时候有程序往里写了新的），原件一样都不删、照实说（mac move 拷完核对）；
//   这种、还有原件没删掉的，撤销时把拷过去的那份移到回收站，原件本来就还在；原件后来没了，拷过去的就是唯一的一份，照常挪回去；
//   原件只剩一部分（删到一半）两边都不动。
// - 整块盘、系统文件夹、桌面文档这些和用户文件夹本身不给移动、可以复制（LauncherOpeners.CanMove，mac protection）。
// - 做完底部说一声（写搬到了哪个文件夹；没成的写是哪几样、为什么），带「在资源管理器中显示」「撤销」（资源管理器的 Ctrl+Z 撤不回我们做的）：移动的挪回原处、用原来的名字，原处已经有同名的不动、照实说；
//   复制的把复制出来的移到回收站（能还原）。撤销排进同一条队、同样能停。
// - 停在半截（PLAN-v76，mac 2027-01-01）：写清移了几项、几项没动，「撤销」只放回真动了的。一个大文件拷到一半也停得下（CopyFileEx 带回调，进度按字节走），
//   半截的那份系统自己删。
// - 界面线程上不碰盘：在不在、量大小、改名、拷、删、移到回收站都在线程池里（几千样、网络盘上不卡）。
// - 没有回收站的盘（U 盘、网络上的文件夹）上不「移到回收站」：系统那时是直接永久删掉、一声不出（Recycle）。
// ponytail: 临时名不藏起来（Windows 上点开头的名字不算隐藏）；闪退留下的「.kitty-…」不自动清，用户看得见、能自己删。
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static partial class ExplorerFiles
{
    /// <summary>一样要搬的：从哪、搬进哪个文件夹、叫什么（null = 原名，重名让一个；撤销时给原来的名字，被占了就不搬）。</summary>
    private sealed record Move(string Source, string Folder, string? Name);

    private sealed class Tally
    {
        public long Bytes;
        public long Total;
        public int Links;
        public long Reported;
    }

    /// <summary>搬好的一样。OriginalLeft：移动的、原件还在原处（没拷全没去动它，或者没删掉）。</summary>
    private sealed record Landed(string From, string To, bool OriginalLeft);

    /// <summary>
    /// Whole：跨盘移动里没拷全、原件没去动的有几样；Kept：原件该删、没删掉的有几样；Failures：没成的各是哪样、为什么；
    /// Left：停在半截时还在原处没动的有几样（没成的也算，null = 不是停的）；Gone：一样都没轮到就已经都不在了。
    /// </summary>
    private sealed record Outcome(
        List<Landed> Done, int Whole, int Skipped, List<(string Name, string Reason)> Failures, int Links, int Kept, int? Left, bool Gone);

    /// <summary>「移动到 ▸」「复制到 ▸」最后的「选择文件夹…」：先选文件夹（选的记进最近选过的，下次子菜单里直接有它，同 mac FileMoves.remember），再搬。</summary>
    public static async Task ChooseAndTransferAsync(List<string> paths, bool move)
    {
        if (!await Task.Run(() => paths.Any(ExplorerMenuHost.Exists)))
        {
            NoticeHost.Show(move ? T("没有移动") : T("没有复制"), T("选中的东西不在了"), NoticeTone.Warning);
            return;
        }

        if (await ExplorerDialogs.PickFolderAsync() is not { } folder)
        {
            return;
        }

        ExplorerMenuHost.RememberFolder(folder);
        await TransferToAsync(paths, move, folder);
    }

    /// <summary>提示里这个文件夹叫什么：子菜单里列着的用那里的名字（「桌面」「E 盘的卷标」），不然是文件夹名。</summary>
    private static string Place(string folder)
        => ExplorerMenuHost.Targets().FirstOrDefault(target => ExplorerMenuRules.SameFolder(target.Path, folder))?.Title ?? ExplorerMenuRules.FolderName(folder);

    /// <summary>搬到 folder（子菜单里列的那一个，ExplorerMenuHost 已经核对过它还列着；或者刚选的）：排上队，轮到时它不在了照实说。</summary>
    public static Task TransferToAsync(List<string> paths, bool move, string folder)
        => ExplorerQueue.RunAsync(move ? T("正在移动") : T("正在复制"), async (progress, token) =>
        {
            var place = Place(folder);
            var outcome = await Task.Run(() => Directory.Exists(folder)
                ? Transfer(paths.Select(path => new Move(path, folder, null)).ToList(), move, progress, token)
                : null);
            if (outcome is null)
            {
                return () => NoticeHost.Show(
                    move ? T("没有移动") : T("没有复制"), T("「{0}」不在了（删掉、改了名，或者那块盘没接上）", place), NoticeTone.Warning);
            }

            Log.Info($"explorer.transfer move={move} done={outcome.Done.Count} skipped={outcome.Skipped} failed={outcome.Failures.Count} links={outcome.Links} whole={outcome.Whole} kept={outcome.Kept} stopped={outcome.Left is not null} gone={outcome.Gone}");
            return () => Report(outcome, paths.Count, move, place);
        });

    private static void Report(Outcome outcome, int total, bool move, string place)
    {
        var targets = outcome.Done.Select(item => item.To).ToList();
        var failed = outcome.Failures.Count;
        var (title, detail) = ExplorerMenuRules.TransferReport(
            move, place, targets, outcome.Skipped, failed, ExplorerMenuRules.Problems(outcome.Failures, total), outcome.Left, outcome.Gone);
        foreach (var note in new[]
        {
            outcome.Links > 0 ? T("{0} 个链接没拷", outcome.Links) : null,
            outcome.Whole > 0 ? T("{0} 项没拷全，原件还在原处", outcome.Whole) : null,
            outcome.Kept > 0 ? T("{0} 项的原件没删掉（只读或者正被占着）", outcome.Kept) : null,
        })
        {
            detail += note is null ? string.Empty : detail.Length == 0 ? note : " · " + note;
        }

        var actions = new List<NoticeAction>();
        if (targets.Count > 0)
        {
            actions.Add(NoticeActions.Reveal(targets[0]));
            var done = outcome.Done;
            actions.Add(new NoticeAction(T("撤销"), () => _ = move ? UndoMoveAsync(done) : UndoCopyAsync(targets)));
        }

        var clean = failed == 0 && outcome.Kept == 0 && outcome.Whole == 0;
        var tone = outcome.Left is not null ? (clean ? NoticeTone.Normal : NoticeTone.Warning)
            : targets.Count > 0 ? (clean ? NoticeTone.Success : NoticeTone.Warning)
            : failed > 0 && !outcome.Gone ? NoticeTone.Error
            : NoticeTone.Warning;
        NoticeHost.Show(title, detail, tone, actions.ToArray());
    }

    /// <summary>
    /// 撤销移动（mac undoMove）：排一个活、一条提示、一个「停止」。挪回原处、用原来的名字，被占了的、已经不在了的不动。
    /// </summary>
    private static Task UndoMoveAsync(List<Landed> items)
        => ExplorerQueue.RunAsync(T("正在撤销移动…"), async (progress, token) =>
        {
            var (back, leftBehind, problem) = await Task.Run(() => MoveBack(items, progress, token));
            var rest = items.Count - back;
            var stopped = rest > 0 && token.IsCancellationRequested;
            Log.Info($"explorer.undo-move items={items.Count} back={back} left={leftBehind} stopped={stopped}");
            return () =>
            {
                if (stopped)
                {
                    NoticeHost.Show(T("已停止撤销"), T("挪回了 {0} 项", back), NoticeTone.Normal);
                }
                else if (rest > 0)
                {
                    NoticeHost.Show(back == 0 ? T("没能撤销移动") : T("撤销了 {0} 项，{1} 项没挪回去", back, rest),
                        problem ?? T("原处已经有同名的，或者挪过去的又被挪走、改了名"), NoticeTone.Warning);
                }
                else if (leftBehind > 0)
                {
                    NoticeHost.Show(T("已撤销移动"), T("{0} 项挪回来了，那边的没能删掉（只读的盘、上了锁，或者没有权限）", leftBehind), NoticeTone.Warning);
                }
                else
                {
                    NoticeHost.Show(T("已撤销移动"), items.Count == 1 ? T("「{0}」", Path.GetFileName(items[0].From)) : T("{0} 项挪回了原处", items.Count),
                        NoticeTone.Normal, NoticeActions.Reveal(items[0].From));
                }
            };
        });

    /// <summary>
    /// 挪回去（线程池里）。原件还在的：拷过去的那份是多出来的，移到回收站就算放回；原件后来没了，它就是唯一的一份，照常挪回去；
    /// 原件比它少（删原件删到一半）的两边都不动——这时移走它会丢东西。
    /// </summary>
    private static (int Back, int LeftBehind, string? Problem) MoveBack(
        List<Landed> items, IProgress<(double Fraction, string Detail)> progress, CancellationToken token)
    {
        var back = 0;
        var failures = new List<(string Name, string Reason)>();
        var moves = new List<Move>();
        for (var index = 0; index < items.Count && !token.IsCancellationRequested; index++)
        {
            var item = items[index];
            if (!item.OriginalLeft || !ExplorerMenuHost.Exists(item.From))
            {
                moves.Add(new Move(item.To, Path.GetDirectoryName(item.From) ?? item.From, Path.GetFileName(item.From)));
            }
            else if (!ExplorerMenuHost.Exists(item.To))
            {
                continue;
            }
            else if (!Matches(item.To, item.From, Directory.Exists(item.To)))
            {
                failures.Add((ExplorerMenuRules.FolderName(item.From), T("原处只剩一部分，两边都没动")));
            }
            else if (Recycle(item.To, out _) is { } error)
            {
                failures.Add((ExplorerMenuRules.FolderName(item.From), error));
            }
            else
            {
                back++;
            }
        }

        var outcome = Transfer(moves, move: true, progress, token);
        failures.AddRange(outcome.Failures);
        return (back + outcome.Done.Count, outcome.Whole + outcome.Kept, ExplorerMenuRules.Problems(failures, items.Count));
    }

    /// <summary>撤销复制：复制出来的移到回收站（同 mac 移到废纸篓，能还原）；已经不在了的不算。几千样也不卡，排进同一条队、能停。</summary>
    private static Task UndoCopyAsync(List<string> copies)
        => ExplorerQueue.RunAsync(T("正在撤销复制…"), async (progress, token) =>
        {
            var (back, tried, problem) = await Task.Run(() =>
            {
                var moved = 0;
                var index = 0;
                var failures = new List<(string Name, string Reason)>();
                for (; index < copies.Count && !token.IsCancellationRequested; index++)
                {
                    ExplorerQueue.Step(progress, index, copies.Count);
                    if (!ExplorerMenuHost.Exists(copies[index]))
                    {
                        continue;
                    }

                    if (Recycle(copies[index], out _) is { } error)
                    {
                        failures.Add((ExplorerMenuRules.FolderName(copies[index]), error));
                    }
                    else
                    {
                        moved++;
                    }
                }

                return (moved, index, ExplorerMenuRules.Problems(failures, copies.Count));
            });
            Log.Info($"explorer.undo-copy items={copies.Count} back={back} stopped={tried < copies.Count}");
            return () =>
            {
                if (tried < copies.Count)
                {
                    NoticeHost.Show(T("已停止撤销"), back == 0 ? string.Empty : T("复制出来的 {0} 项移到了回收站", back), NoticeTone.Normal);
                }
                else if (back == copies.Count)
                {
                    NoticeHost.Show(T("已撤销复制"), T("复制出来的 {0} 项移到了回收站", back), NoticeTone.Normal);
                }
                else
                {
                    NoticeHost.Show(back == 0 ? T("没能撤销复制") : T("撤销了 {0} 项，{1} 项没动", back, copies.Count - back),
                        problem ?? T("复制出来的已经被挪走、改了名，或者没有权限"), NoticeTone.Warning);
                }
            };
        });

    /// <summary>
    /// 移到回收站（右键这边都走它）；没成给原因。那块盘没有回收站（U 盘、网络上的文件夹）时不动、照实说：系统的「移到回收站」在那里是直接永久删掉，
    /// 一声不出，提示却写着「移到了回收站」（PLAN-v76）。
    /// ponytail: 固定的盘上把回收站设成「不移到回收站」、或者东西大得放不下时，系统照样直接删；这里移的都有另一份在（复制出来的、核对过的包、解好了的包）。
    /// </summary>
    internal static string? Recycle(string path, out RecycledItem? recycled)
    {
        recycled = null;
        return HasBin(path) ? LauncherOpeners.Recycle(path, out recycled) : T("这块盘没有回收站");
    }

    private static bool HasBin(string path)
    {
        try
        {
            return Path.GetPathRoot(path) is { Length: > 0 } root && new DriveInfo(root).DriveType is DriveType.Fixed or DriveType.Ram;
        }
        catch (ArgumentException)
        {
            // \\服务器\共享：不是盘符
            return false;
        }
    }

    // MARK: 在线程池里做

    private static Outcome Transfer(List<Move> moves, bool move, IProgress<(double Fraction, string Detail)> progress, CancellationToken token)
    {
        // 同一块盘上的移动是改名、一下就好，不去量（几十万个文件的文件夹量一遍要好几秒）；不给移的（整块盘）更不去量
        bool Blocked(Move item) => move && item.Name is null && !LauncherOpeners.CanMove(item.Source);
        var sizes = moves.Select(item => (move && SameRoot(item.Source, item.Folder)) || Blocked(item) ? 0 : SizeOf(item.Source, token)).ToList();
        var tally = new Tally { Total = sizes.Sum() };
        var done = new List<Landed>();
        var failures = new List<(string Name, string Reason)>();
        int whole = 0, skipped = 0, kept = 0, gone = 0;
        int? left = null;
        for (var index = 0; index < moves.Count; index++)
        {
            var (source, folder, name) = moves[index];
            void Fail(string reason) => failures.Add((name ?? ExplorerMenuRules.FolderName(source), reason));
            if (token.IsCancellationRequested)
            {
                left = failures.Count + moves.Count - index;
                break;
            }

            if (tally.Total == 0)
            {
                // 都在同一块盘上（改名，没有字节可数）：报第几项
                ExplorerQueue.Step(progress, index, moves.Count);
            }

            if (!Directory.Exists(folder))
            {
                Fail(T("文件夹不在了"));
                continue;
            }

            if (!ExplorerMenuHost.Exists(source))
            {
                gone++;
                Fail(T("选中的东西不在了"));
                continue;
            }

            if (Blocked(moves[index]))
            {
                Fail(T("整块盘、系统文件夹、主目录不能移动，可以复制"));
                continue;
            }

            if (name is null && !ExplorerMenuRules.Movable(source, folder, move))
            {
                skipped++;
                continue;
            }

            var isDir = Directory.Exists(source);
            var target = Path.Combine(folder, name ?? FreeName(Path.GetFileName(source.TrimEnd('\\')), folder, isDir));
            if (name is not null && ExplorerMenuHost.Exists(target))
            {
                Fail(T("原处已经有同名的了，没有覆盖"));
                continue;
            }

            var temp = Path.Combine(folder, ".kitty-" + Guid.NewGuid().ToString("N"));
            try
            {
                // 同一块盘上移动：改名（不行的话——挂在文件夹上的另一块盘——走拷贝）
                if (move && SameRoot(source, folder) && Land(source, target, isDir, name is null) is { } renamed)
                {
                    done.Add(new Landed(source, renamed, false));
                    continue;
                }

                var links = tally.Links;
                Copy(source, temp, isDir, tally, progress, token);
                // 移动的拷完再数一遍（拷过去的那份还叫临时名，别的程序碰不着它）
                var complete = !move || (tally.Links == links && Matches(source, temp, isDir));
                var landed = Land(temp, target, isDir, name is null);
                if (landed is null)
                {
                    Delete(temp, isDir);
                    skipped++;
                    continue;
                }

                var removed = complete && move && Remove(source, isDir);
                done.Add(new Landed(source, landed, move && !removed));
                whole += complete ? 0 : 1;
                kept += complete && move && !removed ? 1 : 0;
            }
            catch (OperationCanceledException)
            {
                Delete(temp, isDir);
                left = failures.Count + moves.Count - index;
                break;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Warn($"explorer.transfer-item-failed {ex.GetType().Name}");
                Delete(temp, isDir);
                Fail(ErrorText.For(ex));
            }
        }

        return new Outcome(done, whole, skipped, failures, tally.Links, kept, left, gone > 0 && gone == moves.Count);
    }

    /// <summary>原件里的都在拷过去的那份里了（数得上）：自己就是链接的、数不全的不算。</summary>
    private static bool Matches(string source, string copy, bool isDir)
    {
        try
        {
            if (IsLink(isDir ? new DirectoryInfo(source) : new FileInfo(source)))
            {
                return false;
            }

            return !isDir || Walk(new DirectoryInfo(source), skipsUnreadable: false).Count() <= Walk(new DirectoryInfo(copy), skipsUnreadable: false).Count();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"explorer.count-failed {ex.GetType().Name}");
            return false;
        }
    }

    /// <summary>联接点、符号链接（OneDrive 的占位文件也带着重解析的标记，但没有指向哪里，不算）。</summary>
    internal static bool IsLink(FileSystemInfo entry) => entry.Attributes.HasFlag(FileAttributes.ReparsePoint) && entry.LinkTarget is not null;

    /// <summary>一棵文件夹里的每一样（隐藏的、系统的也算）：链接照样给出来、不跟进去——.NET 自己的递归会跟，绕成圈时没完，还会走到文件夹外面去。</summary>
    internal static IEnumerable<FileSystemInfo> Walk(DirectoryInfo folder, bool skipsUnreadable = true)
    {
        foreach (var entry in folder.EnumerateFileSystemInfos("*", new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = skipsUnreadable }))
        {
            yield return entry;
            if (entry is DirectoryInfo inner && !IsLink(inner))
            {
                foreach (var deeper in Walk(inner, skipsUnreadable))
                {
                    yield return deeper;
                }
            }
        }
    }

    internal static string FreeName(string name, string folder, bool isDir)
        => ExplorerMenuRules.FreeName(name, candidate => ExplorerMenuHost.Exists(Path.Combine(folder, candidate)), folder: isDir);

    /// <summary>同一个盘根（C:\、\\服务器\共享）：大多数时候能直接改名；挂在文件夹上的盘改名会失败，Land 给 null、改走拷贝。</summary>
    private static bool SameRoot(string a, string b)
        => string.Equals(Path.GetPathRoot(a), Path.GetPathRoot(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 改名落到 target（目标已存在就失败，不覆盖）。撞上了、retry 时让一个名字再试一次；不在同一块盘上（ERROR_NOT_SAME_DEVICE）给 null，调用方改走拷贝。
    /// 返回落下的位置（压缩、解压落正式名字也用它）。
    /// </summary>
    internal static string? Land(string from, string target, bool isDir, bool retry = true)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                if (isDir)
                {
                    Directory.Move(from, target);
                }
                else
                {
                    File.Move(from, target, overwrite: false);
                }

                return target;
            }
            catch (IOException ex) when (ex.HResult == unchecked((int)0x80070011))
            {
                return null;
            }
            catch (IOException) when (retry && attempt == 0 && ExplorerMenuHost.Exists(target))
            {
                var folder = Path.GetDirectoryName(target) ?? target;
                target = Path.Combine(folder, FreeName(Path.GetFileName(target), folder, isDir));
            }
        }

        return null;
    }

    /// <summary>拷一样（文件夹整棵）；文件夹里的链接不跟进去。</summary>
    private static void Copy(
        string source, string destination, bool isDir, Tally tally, IProgress<(double Fraction, string Detail)> progress, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!isDir)
        {
            CopyFile(source, destination, tally, progress, token);
            return;
        }

        Directory.CreateDirectory(destination);
        foreach (var entry in new DirectoryInfo(source).EnumerateFileSystemInfos())
        {
            token.ThrowIfCancellationRequested();
            var target = Path.Combine(destination, entry.Name);
            if (IsLink(entry))
            {
                tally.Links++;
                continue;
            }

            if (entry is DirectoryInfo folder)
            {
                Copy(folder.FullName, target, true, tally, progress, token);
            }
            else
            {
                CopyFile(entry.FullName, target, tally, progress, token);
            }
        }
    }

    /// <summary>
    /// 拷一个文件（目标已经在就失败）：和 File.Copy 走的是同一个系统调用，多带一个回调——按字节报进度，点了「停止」当场停，拷到一半的那份系统自己删掉。
    /// </summary>
    private static unsafe void CopyFile(string source, string target, Tally tally, IProgress<(double Fraction, string Detail)> progress, CancellationToken token)
    {
        var handle = GCHandle.Alloc(new Copying(tally, progress, token));
        try
        {
            var callback = (IntPtr)(delegate* unmanaged[Stdcall]<long, long, long, long, uint, uint, IntPtr, IntPtr, IntPtr, uint>)&OnCopied;
            if (!CopyFileExW(LongPath(source), LongPath(target), callback, GCHandle.ToIntPtr(handle), IntPtr.Zero, CopyFailIfExists))
            {
                var error = Marshal.GetLastPInvokeError();
                throw error switch
                {
                    ErrorRequestAborted when token.IsCancellationRequested => (Exception)new OperationCanceledException(token),
                    ErrorAccessDenied => new UnauthorizedAccessException(),
                    _ => new IOException($"CopyFileEx {error}", unchecked((int)0x80070000) | error),
                };
            }
        }
        finally
        {
            handle.Free();
        }

        tally.Bytes += new FileInfo(source).Length;
    }

    /// <summary>正在拷的那个文件（交给系统回调认的）。</summary>
    private sealed record Copying(Tally Tally, IProgress<(double Fraction, string Detail)> Progress, CancellationToken Token);

    /// <summary>CopyFileEx 每拷一块叫一次（就在拷的那条线程上）：0 接着拷，1 停下、删掉拷了一半的。异常不能漏出去（会整个退出）。</summary>
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static uint OnCopied(
        long size, long copied, long streamSize, long streamCopied, uint stream, uint reason, IntPtr from, IntPtr to, IntPtr data)
    {
        try
        {
            if (GCHandle.FromIntPtr(data).Target is Copying job)
            {
                if (job.Token.IsCancellationRequested)
                {
                    return 1;
                }

                Advance(job.Tally, job.Tally.Bytes + copied, job.Progress);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"explorer.copy-progress-failed {ex.GetType().Name}");
        }

        return 0;
    }

    /// <summary>一秒报四次就够。</summary>
    private static void Advance(Tally tally, long bytes, IProgress<(double Fraction, string Detail)> progress)
    {
        var now = Environment.TickCount64;
        if (now - tally.Reported < 250)
        {
            return;
        }

        tally.Reported = now;
        progress.Report((tally.Total > 0 ? Math.Min(0.99, bytes / (double)tally.Total) : 0, ExplorerQueue.Detail(bytes, tally.Total)));
    }

    /// <summary>超过 260 字的路径加上「\\?\」（File.Copy 自己会加，直接调系统的要自己来）；短的原样。</summary>
    private static string LongPath(string path)
    {
        if (path.Length < 248 || path.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            return path;
        }

        path = Path.GetFullPath(path);
        return path.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + path[2..] : @"\\?\" + path;
    }

    private const uint CopyFailIfExists = 0x1;
    private const int ErrorAccessDenied = 5;
    private const int ErrorRequestAborted = 1235;

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CopyFileExW(string from, string to, IntPtr progress, IntPtr data, IntPtr cancel, uint flags);

    /// <summary>多大（进度条用；读不到的当 0，链接不跟进去）；量到一半停了给量到的那些。</summary>
    public static long SizeOf(string path, CancellationToken token = default)
    {
        try
        {
            if (File.Exists(path))
            {
                return new FileInfo(path).Length;
            }

            return Directory.Exists(path)
                ? Walk(new DirectoryInfo(path)).TakeWhile(_ => !token.IsCancellationRequested).OfType<FileInfo>().Sum(file => file.Length)
                : 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    /// <summary>删掉（跨盘移动拷完后的原件、停了出错后的临时名）：只读的先去掉只读再删一次；还删不掉给 false（照实说，或者留着）。</summary>
    internal static bool Remove(string path, bool isDir)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                if (isDir)
                {
                    Directory.Delete(path, recursive: true);
                }
                else
                {
                    File.Delete(path);
                }

                return true;
            }
            catch (UnauthorizedAccessException) when (attempt == 0)
            {
                ClearReadOnly(path, isDir);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Warn($"explorer.delete-original-failed {ex.GetType().Name}");
                return false;
            }
        }

        return !ExplorerMenuHost.Exists(path);
    }

    private static void ClearReadOnly(string path, bool isDir)
    {
        try
        {
            IEnumerable<FileSystemInfo> items = isDir
                ? Walk(new DirectoryInfo(path)).Append(new DirectoryInfo(path))
                : new FileSystemInfo[] { new FileInfo(path) };
            foreach (var item in items)
            {
                if (item.Attributes.HasFlag(FileAttributes.ReadOnly))
                {
                    item.Attributes &= ~FileAttributes.ReadOnly;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"explorer.clear-readonly-failed {ex.GetType().Name}");
        }
    }

    /// <summary>删临时名（停了、出错了）：只碰我们自己起的那个「.kitty-…」，不在了就算了。</summary>
    internal static void Delete(string path, bool isDir)
    {
        if (isDir ? Directory.Exists(path) : File.Exists(path))
        {
            Remove(path, isDir);
        }
    }
}
