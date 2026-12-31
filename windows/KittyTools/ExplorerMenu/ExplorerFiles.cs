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
//   这种撤销时把拷过去的那份移到回收站，原件本来就还在。
// - 做完底部说一声，带「在资源管理器中显示」「撤销」（资源管理器的 Ctrl+Z 撤不回我们做的）：移动的挪回原处、用原来的名字，原处已经有同名的不动、照实说；
//   复制的把复制出来的移到回收站（能还原）。撤销的移动排进同一条队、同样能停。
// ponytail: 停止按文件算：一个很大的文件拷到一半停不下，等它拷完才停；要停在半中间得换 CopyFileEx 带回调。
// ponytail: 临时名不藏起来（Windows 上点开头的名字不算隐藏）；闪退留下的「.kitty-…」不自动清，用户看得见、能自己删。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static class ExplorerFiles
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

    /// <summary>Whole：跨盘移动里没拷全、原件没去动的那几样（落下的位置）；Kept：原件该删、没删掉的有几样。</summary>
    private sealed record Outcome(
        List<(string From, string To)> Done, HashSet<string> Whole, int Skipped, int Failed, int Links, int Kept, bool Stopped);

    /// <summary>「移动到 ▸」「复制到 ▸」最后的「选择文件夹…」：先选文件夹（选的记进最近选过的，下次子菜单里直接有它，同 mac FileMoves.remember），再搬。</summary>
    public static async Task ChooseAndTransferAsync(List<string> paths, bool move)
    {
        var existing = paths.Where(ExplorerMenuHost.Exists).ToList();
        if (existing.Count == 0)
        {
            NoticeHost.Show(move ? T("没有移动") : T("没有复制"), T("选中的东西不在了"), NoticeTone.Warning);
            return;
        }

        if (await ExplorerDialogs.PickFolderAsync() is not { } folder)
        {
            return;
        }

        ExplorerMenuHost.RememberFolder(folder);
        await TransferAsync(existing.Select(path => new Move(path, folder, null)).ToList(), move, undo: false);
    }

    /// <summary>子菜单里列的那一个文件夹 / 盘（ExplorerMenuHost 已经核对过它还列着）：不在了照实说，在就搬。</summary>
    public static async Task TransferToAsync(List<string> paths, bool move, string folder)
    {
        var existing = paths.Where(ExplorerMenuHost.Exists).ToList();
        if (existing.Count == 0)
        {
            NoticeHost.Show(move ? T("没有移动") : T("没有复制"), T("选中的东西不在了"), NoticeTone.Warning);
            return;
        }

        if (!Directory.Exists(folder))
        {
            NoticeHost.Show(move ? T("没有移动") : T("没有复制"), T("文件夹不在了"), NoticeTone.Warning);
            return;
        }

        await TransferAsync(existing.Select(path => new Move(path, folder, null)).ToList(), move, undo: false);
    }

    private static Task TransferAsync(List<Move> moves, bool move, bool undo)
        => ExplorerQueue.RunAsync(undo ? T("正在放回原处") : move ? T("正在移动") : T("正在复制"), async (progress, token) =>
        {
            var outcome = await Task.Run(() => Transfer(moves, move, progress, token));
            Log.Info($"explorer.transfer move={move} undo={undo} done={outcome.Done.Count} skipped={outcome.Skipped} failed={outcome.Failed} links={outcome.Links} whole={outcome.Whole.Count} kept={outcome.Kept} stopped={outcome.Stopped}");
            return () => Report(outcome, move, undo);
        });

    private static void Report(Outcome outcome, bool move, bool undo)
    {
        var targets = outcome.Done.Select(pair => pair.To).ToList();
        if (undo)
        {
            var left = outcome.Failed + outcome.Skipped;
            NoticeHost.Show(outcome.Done.Count > 0 ? T("已放回原处") : T("没能放回原处"),
                left > 0 ? T("{0} 项没能放回：原处已经有同名的了，或者已经不在了", left) : T("{0} 项", outcome.Done.Count),
                left > 0 ? NoticeTone.Warning : NoticeTone.Success,
                targets.Count > 0 ? new[] { NoticeActions.Reveal(targets[0]) } : Array.Empty<NoticeAction>());
            return;
        }

        var (title, detail) = ExplorerMenuRules.TransferReport(move, targets, outcome.Skipped, outcome.Failed);
        if (outcome.Stopped)
        {
            title = move ? T("已停止移动") : T("已停止复制");
        }

        if (outcome.Links > 0)
        {
            detail += " · " + T("{0} 个链接没拷", outcome.Links);
        }

        if (outcome.Whole.Count > 0)
        {
            detail += " · " + T("{0} 项没拷全，原件还在原处", outcome.Whole.Count);
        }

        if (outcome.Kept > 0)
        {
            detail += " · " + T("{0} 项的原件没删掉（只读或者正被占着）", outcome.Kept);
        }

        var actions = new List<NoticeAction>();
        if (targets.Count > 0)
        {
            actions.Add(NoticeActions.Reveal(targets[0]));
            var done = outcome.Done;
            actions.Add(new NoticeAction(T("撤销"), () => _ = move ? UndoMoveAsync(done, outcome.Whole) : UndoCopyAsync(targets)));
        }

        NoticeHost.Show(title, detail, outcome.Failed > 0 || outcome.Kept > 0 || outcome.Whole.Count > 0 ? NoticeTone.Warning : NoticeTone.Success, actions.ToArray());
    }

    /// <summary>撤销移动：挪回原处、用原来的名字（被占了的不动）；原件没去动的那几样，把拷过去的那份移到回收站。</summary>
    private static async Task UndoMoveAsync(List<(string From, string To)> done, HashSet<string> whole)
    {
        if (whole.Count > 0)
        {
            await UndoCopyAsync(whole.ToList());
        }

        var moved = done.Where(pair => !whole.Contains(pair.To)).ToList();
        if (moved.Count > 0)
        {
            await TransferAsync(moved.Select(pair => new Move(pair.To, Path.GetDirectoryName(pair.From) ?? pair.From, Path.GetFileName(pair.From))).ToList(),
                move: true, undo: true);
        }
    }

    /// <summary>撤销复制：复制出来的移到回收站（同 mac 移到废纸篓，能还原）。</summary>
    private static async Task UndoCopyAsync(List<string> copies)
    {
        var failed = await Task.Run(() => copies.Count(path => ExplorerMenuHost.Exists(path) && LauncherOpeners.Recycle(path) is not null));
        NoticeHost.Show(failed == copies.Count ? T("没能撤销复制") : T("已撤销复制"),
            failed > 0 ? T("{0} 项没能移到回收站", failed) : T("复制出来的 {0} 项移到了回收站", copies.Count),
            failed > 0 ? NoticeTone.Warning : NoticeTone.Normal);
    }

    // MARK: 在线程池里做

    private static Outcome Transfer(List<Move> moves, bool move, IProgress<(double Fraction, string Detail)> progress, CancellationToken token)
    {
        // 同一块盘上的移动是改名、一下就好，不去量（几十万个文件的文件夹量一遍要好几秒）
        var sizes = moves.Select(item => move && SameRoot(item.Source, item.Folder) ? 0 : SizeOf(item.Source)).ToList();
        var tally = new Tally { Total = sizes.Sum() };
        var done = new List<(string, string)>();
        var whole = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int skipped = 0, failed = 0, kept = 0;
        var stopped = false;
        for (var index = 0; index < moves.Count; index++)
        {
            var (source, folder, name) = moves[index];
            if (token.IsCancellationRequested)
            {
                stopped = true;
                break;
            }

            if (!ExplorerMenuHost.Exists(source) || !Directory.Exists(folder))
            {
                failed++;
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
                skipped++;
                continue;
            }

            var temp = Path.Combine(folder, ".kitty-" + Guid.NewGuid().ToString("N"));
            try
            {
                // 同一块盘上移动：改名（不行的话——挂在文件夹上的另一块盘——走拷贝）
                if (move && SameRoot(source, folder) && Land(source, target, isDir, name is null) is { } renamed)
                {
                    done.Add((source, renamed));
                    Advance(tally, sizes[index], progress);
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

                done.Add((source, landed));
                if (!complete)
                {
                    whole.Add(landed);
                }
                else if (move && !Remove(source, isDir))
                {
                    kept++;
                }
            }
            catch (OperationCanceledException)
            {
                Delete(temp, isDir);
                stopped = true;
                break;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Warn($"explorer.transfer-item-failed {ex.GetType().Name}");
                Delete(temp, isDir);
                failed++;
            }
        }

        return new Outcome(done, whole, skipped, failed, tally.Links, kept, stopped);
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

    /// <summary>拷一样（文件夹整棵）；文件夹里的链接不跟进去。按文件看停没停。</summary>
    private static void Copy(string source, string destination, bool isDir, Tally tally, IProgress<(double, string)> progress, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!isDir)
        {
            File.Copy(source, destination, overwrite: false);
            Advance(tally, new FileInfo(source).Length, progress);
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
                File.Copy(entry.FullName, target, overwrite: false);
                Advance(tally, ((FileInfo)entry).Length, progress);
            }
        }
    }

    private static void Advance(Tally tally, long bytes, IProgress<(double, string)> progress)
    {
        tally.Bytes += bytes;
        // 一秒报四次就够
        var now = Environment.TickCount64;
        if (now - tally.Reported < 250)
        {
            return;
        }

        tally.Reported = now;
        progress.Report((tally.Total > 0 ? Math.Min(0.99, tally.Bytes / (double)tally.Total) : 0, ExplorerQueue.Detail(tally.Bytes, tally.Total)));
    }

    /// <summary>多大（进度条用；读不到的当 0，链接不跟进去）。</summary>
    public static long SizeOf(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                return new FileInfo(path).Length;
            }

            return Directory.Exists(path)
                ? Walk(new DirectoryInfo(path)).OfType<FileInfo>().Sum(file => file.Length)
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
