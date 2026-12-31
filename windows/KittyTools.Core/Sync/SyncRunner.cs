// 同步的执行层（REVIEW R26：原来在 App 的 SyncFolder.cs 里，挪进 Core 才能拿临时文件夹整轮地测）。一轮怎么走（PLAN-v5 §4.3，
// 照 NoteSyncer.swift 去掉便签那部分）：
// 1. 线程池上读文件夹：标记、各台的 device.json 和这几类的文件（云盘里还没下载的占位文件不读，当没有）；
// 2. 认文件夹：不在了、标记还没下载下来、里面有别的东西 → 停；**记着的库编号和标记对不上、标记没了 → 停**（文件夹被换了、被清空了：
//    接着写就是和别人的库合在一起、或者另起一个库把别的电脑都晾在外面，mac NoteSyncFolder.check）；第一次用这个文件夹（没记着编号）时
//    有标记就用那个库，空的就新建一个。换文件夹、停止同步时由 Syncer 清掉记着的编号；
// 3. 文件夹里本机那份 device.json 的 epoch 比本机记着的大：库被退回去了（从备份恢复过）→ 换编号；
// 4. 一类一类：仓库给 null（没起来、面板里有能撤销的删除）跳过 → 线程池上合（SyncEngine.Round）→ 刹车 → 落地（仓库在同一个
//    事务里存账本；改动是空的、账本也没变就不落）→ 自己那份和文件夹里的字节不一样才记下要写。某一类出了问题只跳过它；
// 5. 有要写的：先在库里记 epoch +1，线程池上写各类文件，device.json 最后写（文件夹里的比库里的大才是被退回去了；没写成的话
//    文件夹里的小，不会认错）。没东西要写、device.json 也没变就一个文件都不写（云盘不用每 20 秒传一遍）。
// 刹车（照 mac NoteSyncer.merge）：别处要删掉本机的（trashing）加上本机自己一下删掉的（erasing），按删之前有几条算，超过 20 条
// 或（至少 5 条时）超过三成，这一类停下来等确认；「继续」只放行不超过当时那么多条的删除（allowance）。
// 设置那两类不刹：删一项 = 改回默认，没丢东西（同 mac）。
// 别的电脑的文件读不出来（还没下载完、写坏了、别的类别）：这一类先不合、说是哪台（mac NoteSyncer.merge）——不知道它删了什么；
// 第一次合时更不行：设置是整个跟着文件夹的，当成没有别人就把本机的写出去、回头盖掉对面的。更新版本写的：这一类停在「请更新」。
// 线程：调用方在 UI 线程上 await；Values / Ledger / Apply 回到调用方的线程（仓库只在 UI 线程上用），读写文件和合在线程池。
// 便签（PLAN-v13 第 3 批，notes 不为 null 时）：一轮里多一步，先后照 Core/Notes/NoteSyncPart.cs 文件头那张清单——认清文件夹之后、
// 别的几类合之前先认「便签库被退回去了」（要换编号就在写任何东西之前换）；别的几类合完再合便签、落下去、写自己的 notes/ 和 erased.json；
// 便签文件要动的那一轮同样算「写了东西」（epoch +1、device.json 最后写）。便签这部分出了问题只停它自己（同别的一类）。
using System.Text;
using KittyTools.Core.Notes;

namespace KittyTools.Core.Sync;

public sealed class SyncRoundResult
{
    /// <summary>idle / confirm（刹车，等确认）/ stopped。</summary>
    public string State { get; set; } = "idle";

    public string Message { get; set; } = string.Empty;

    /// <summary>刹车停下的几类：类别 → 这一轮要删几条（点「继续」时记成额度）。</summary>
    public Dictionary<string, int> Waiting { get; } = new(StringComparer.Ordinal);

    /// <summary>等着确认的只有便签。</summary>
    public bool OnlyNotesWait => Waiting.Count == 1 && Waiting.ContainsKey(NoteSyncFolder.NotesPart);

    /// <summary>别的电脑（device.json 里的名字，读不到名字就是编号）。</summary>
    public List<string> Devices { get; set; } = new();

    /// <summary>
    /// 别的电脑和它最后一次有改动的时刻（同 Devices 的先后；Seen 是那台子文件夹里最后一次有文件变的时候，UTC 毫秒，读不到是 0）：
    /// 设置 › 通用 › 同步「其他电脑」写「名字（x 前有改动）」（mac NoteSyncDisk.Peer.seen）。
    /// </summary>
    public List<SyncPeer> Peers { get; set; } = new();

    /// <summary>这一轮认出库被退回去了、换了编号。</summary>
    public bool Rotated { get; set; }

    /// <summary>这一轮重写了自己那份的几类。</summary>
    public List<string> Written { get; } = new();

    /// <summary>这一轮有没合完的：正在编辑的先没换 / 没写、文件夹里有没下载完或读不出来的、有到期要删的共用图。
    /// 这时文件夹看着没变也不能跳过下一轮（同 mac：合了、有计划、有不稳的文件都不记成「安静」）。</summary>
    public bool Unsettled { get; set; }

    /// <summary>认清了文件夹（标记、库编号、有没有被退回去）才往下走（PLAN-v19 V3）：连服务器时到了这一步才把写进镜像的送上去，
    /// 停在认文件夹之前的（不在了、还没下载完、里面有别的东西、更新的格式）这一轮不送。</summary>
    public bool FolderOk { get; set; }

    public SyncRoundResult Stop(string message)
    {
        State = "stopped";
        Message = message;
        return this;
    }
}

/// <summary>别的一台电脑：名字、最后一次有改动的时刻（UTC 毫秒，0 = 不知道）。</summary>
public sealed record SyncPeer(string Name, long Seen);

public sealed class SyncRunner(
    ISyncDevice device, IReadOnlyList<ISyncSource> sources, string deviceName, Action<string>? log = null,
    NoteSyncPart? notes = null)
{
    /// <summary>停下时的那句（中文原文当键：用的地方一律 T(NewerFormat)，SyncAttention.Classify 也按翻好的比，PLAN-v37 B）。</summary>
    public const string NewerFormat = "同步文件夹是新版本写的，请更新 Kitty Tools";

    /// <summary>同 NewerFormat：用的地方 T(ForeignFolder)。</summary>
    public const string ForeignFolder = "这个文件夹里已经有别的东西了";

    /// <summary>记着的库编号和文件夹里的标记对不上，或者标记没了（mac Problem.notTheFolder）：用的地方 T(ReplacedFolder)。</summary>
    public const string ReplacedFolder = "同步文件夹里的同步记录被换掉或删了：先停止同步，再选一个新的空文件夹（每台电脑都换过去）";

    /// <summary>同上，连服务器时说的那句（Syncer 换上）。</summary>
    public const string ReplacedServer = "服务器上那个文件夹里的同步记录被换掉或删了：先停止同步，再连一个新的空文件夹（每台电脑都换过去）";

    // ponytail: 四类都没给「真正改的时刻」（剪贴板的复制时间不是改动时间，mac 也不拿它当改于），所以 changed 交空表：
    // 改于用「这一轮发现它变了」的现在（不晚于 now，SyncEngine 里取 min）。以后仓库记了每一项真正改的时刻，再从这里传进去。
    private static readonly Dictionary<string, long> NoChanged = new(StringComparer.Ordinal);

    public static string Title(string kind) => kind switch
    {
        ClipSync.Kind => T("片段与收藏"),
        VocabularySync.Kind => T("生词本"),
        EngineSync.Kind => T("网页搜索"),
        ServiceSync.Kind => T("翻译服务"),
        NoteSyncFolder.NotesPart => T("便签"),
        StatusPresetSync.Kind => T("状态屏的状态"),
        ReminderSync.Kind => T("提醒"),
        SettingsSync.Kind or SettingsSync.WindowsKind => T("设置与快捷键"),
        LauncherFavoriteSync.Kind => T("启动器收藏"),
        _ => kind,
    };

    /// <summary>合一轮。incomplete：文件夹里有这一轮没拿到的（连服务器时超了请求数，PLAN-v19），当成有没下载完的——共用的图一张不删、
    /// 这一轮不算合完。current：读文件夹的这一会儿同步被关掉、换了文件夹就是 false，这一轮作废、什么都不记不写。</summary>
    public async Task<SyncRoundResult> RunAsync(
        string folder, IReadOnlyDictionary<string, int> allowance, long now, bool incomplete = false, Func<bool>? current = null)
    {
        var result = new SyncRoundResult { Unsettled = incomplete };
        var disk = new SyncDisk(folder);
        var kinds = sources.Select(source => source.Kind).ToList();
        // 便签：写进文件夹的必须是落下去了的
        var notesSaved = notes?.Flush() ?? true;
        var snapshot = await Task.Run(() => Snapshot.Read(disk, kinds, notes is not null));
        if (current?.Invoke() == false)
        {
            result.Unsettled = true;
            return result;
        }

        if (incomplete && snapshot.Notes is { } partial)
        {
            partial.Pending = true;
        }

        if (!snapshot.Usable)
        {
            return result.Stop(T("文件夹不在了"));
        }

        var library = snapshot.Library;
        if (library is null && snapshot.MarkerNewer)
        {
            // 标记是更新的格式写的：整轮不动
            return result.Stop(T(NewerFormat));
        }

        if (library is null && snapshot.MarkerPending)
        {
            return result.Stop(T("同步文件夹还没下载完"));
        }

        if (device.Library is { Length: > 0 } remembered && remembered != library)
        {
            log?.Invoke($"sync.folder-replaced marker={(library is null ? "gone" : "other")}");
            return result.Stop(T(ReplacedFolder));
        }

        if (library is null)
        {
            if (snapshot.Foreign)
            {
                return result.Stop(T(ForeignFolder));
            }

            library = Guid.NewGuid().ToString("D").ToUpperInvariant();
            var marker = SyncFolderRules.Marker(library);
            if (!await Task.Run(() => disk.WriteText(SyncFolderRules.MarkerFile, marker)))
            {
                return result.Stop(T("同步文件夹写不进去"));
            }

            if (current?.Invoke() == false)
            {
                result.Unsettled = true;
                return result;
            }

            if (snapshot.Notes is { } fresh)
            {
                // 刚新建的标记：便签那部分读的时候还没有它
                fresh.Folder.Marker = new NoteSyncFolder.Marker(library);
                fresh.MarkerUnreadable = false;
            }
        }

        if (device.Library != library)
        {
            device.SetLibrary(library);
        }

        // 认出库被退回去了（从旧备份恢复过）：文件夹里本机的 epoch 比本机记着的大，就换一个新编号。
        // 便签另外按钟认（便签库可能单独被恢复过）：要换编号就连那几条便签一起换（先落盘再换），都在写任何东西之前。
        var folderEpoch = snapshot.Epoch(device.Id);
        // 自己的 device.json 读不出来（云盘把它变回了占位）：认不清有没有被退回去，这一轮不换编号、也不重写它（同 mac 整轮停：这里别的几类照常合）
        var ownBroken = snapshot.BrokenDevices.Contains(device.Id);
        // 本机记的是 0（恢复的是开同步之前的备份）也算：正常新装的，文件夹里没有自己的编号，folderEpoch 就是 0
        var rolledBack = !ownBroken && folderEpoch > device.Epoch;
        string? notesProblem = notes is null ? null : NotesBlocked(snapshot, notesSaved);
        var oldId = device.Id;
        var notesReady = notes is not null && notesProblem is null;
        var bump = notesReady
            ? Bumped(notes!, snapshot.Notes!.Folder, oldId, rolledBack)
            : new HashSet<string>(StringComparer.Ordinal);
        if (bump.Count > 0)
        {
            log?.Invoke($"sync.notes-regressed count={bump.Count}");
            var newId = Guid.NewGuid().ToString("D").ToUpperInvariant();
            if (!notes!.SwitchDevice(bump, oldId, newId))
            {
                // 那几条没落下去：这一轮便签先不合（留在内存里照常重试），下一轮再认一遍
                notesProblem = T("便签没存上");
                if (rolledBack)
                {
                    device.Rotate();
                    device.SetNotesSwitchFrom(device.NotesSwitchFrom ?? oldId);
                }
            }
        }
        else if (rolledBack)
        {
            device.Rotate();
            if (!notesReady)
            {
                // 便签这一轮没合（没勾、功能关着、没准备好）：编号是两边共用的，别的几类得换；记下旧编号，便签能合的那一轮再按它认一遍
                //（mac 这时不换编号、留着证据；Windows 一个编号两边用，只好记下来）
                device.SetNotesSwitchFrom(device.NotesSwitchFrom ?? oldId);
            }
        }
        else if (notesReady && device.NotesSwitchFrom is { } pending && pending != device.Id)
        {
            // 上回换了编号、便签那几条没跟着换：按旧编号补认（和自己那份不一样的、没有的都算），落下去了才清掉记着的旧编号
            var late = Bumped(notes!, snapshot.Notes!.Folder, pending, rolledBack: true);
            if (late.Count == 0 || notes!.SwitchDevice(late, pending, device.Id))
            {
                log?.Invoke($"sync.notes-late-switch count={late.Count}");
                device.SetNotesSwitchFrom(null);
            }
            else
            {
                notesProblem = T("便签没存上");
            }
        }

        if (rolledBack || device.Id != oldId)
        {
            // 日志可记 folderEpoch：文件夹里记的第几轮（数字）
            log?.Invoke($"sync.epoch-rollback folder={folderEpoch} local={device.Epoch}");
            device.SetLibrary(library);
            folderEpoch = snapshot.Epoch(device.Id);
            result.Rotated = true;
        }

        result.FolderOk = true;
        result.Peers = snapshot.Peers
            .Where(peer => peer.Key != device.Id)
            .Select(peer => new SyncPeer(peer.Value.Name is { Length: > 0 } name ? name : T("没写名字的一台"), peer.Value.Seen))
            .OrderBy(peer => peer.Name, StringComparer.CurrentCulture)
            .ToList();
        result.Devices = result.Peers.Select(peer => peer.Name).ToList();

        var writes = new Dictionary<string, string>(StringComparer.Ordinal);
        string? trouble = null;
        foreach (var source in sources)
        {
            var step = await MergeAsync(
                source, snapshot, library, allowance.TryGetValue(source.Kind, out var allowed) ? allowed : 0, now);
            if (step.Braked > 0)
            {
                result.Waiting[source.Kind] = step.Braked;
            }
            else if (step.Problem is not null)
            {
                log?.Invoke($"sync.kind-stopped {source.Kind}");
                trouble ??= step.Problem;
            }
            else if (step.Write is not null)
            {
                writes[source.Kind] = step.Write;
            }
        }

        // 便签：别的几类合完再合（合、刹车、落下去、算出要写的）
        NoteSyncFolder.PublishPlan? notePlan = null;
        if (notes is not null)
        {
            if (notesProblem is null)
            {
                var step = await MergeNotes(notes, snapshot.Notes!, library,
                    allowance.TryGetValue(NoteSyncFolder.NotesPart, out var allowed) ? allowed : 0, now);
                if (step.Braked > 0)
                {
                    result.Waiting[NoteSyncFolder.NotesPart] = step.Braked;
                }
                else
                {
                    notesProblem = step.Problem;
                    notePlan = step.Plan;
                    result.Unsettled |= step.Unsettled;
                }
            }

            if (notesProblem is not null)
            {
                log?.Invoke("sync.kind-stopped notes");
                trouble ??= notesProblem;
            }
        }

        var touchesNotes = notePlan is { TouchesNotes: true };
        var imagesOnly = notePlan is { IsEmpty: false, TouchesNotes: false };

        // 第几轮：只在真的写了东西时 +1；不往小里写（文件夹里的大说明上面已经换过编号了）。
        var next = Math.Max(device.Epoch, folderEpoch) + (writes.Count > 0 || touchesNotes ? 1 : 0);
        var deviceText = SyncFolderRules.DeviceJson(next, deviceName);
        var me = device.Id;
        if (writes.Count > 0 || touchesNotes || imagesOnly || (!ownBroken && snapshot.DeviceText(me) != deviceText))
        {
            if (device.Epoch != next)
            {
                device.SetEpoch(next);
            }

            var zone = notes?.Zone ?? TimeZoneInfo.Local;
            var imagesDirectory = notes?.ImagesDirectory;
            var written = await Task.Run(() =>
            {
                // 哪一样没写成（被占着）别的照写，只是不写 device.json：它最后写，写了就是「这一轮都在这儿了」（同 mac write）
                var allOk = true;
                foreach (var (kind, text) in writes)
                {
                    allOk &= disk.WriteText(SyncDisk.KindPath(me, kind), text);
                }

                List<string>? notesWritten = null;
                HashSet<Guid>? downloaded = null;
                List<string>? purged = null;
                if (notePlan is { IsEmpty: false } plan)
                {
                    var (ok, done, arrived, deleted) = NoteSyncDisk.Write(disk, me, plan, imagesDirectory, zone);
                    (notesWritten, downloaded, purged) = (done, arrived, deleted);
                    allOk &= ok;
                }

                if (!allOk)
                {
                    return (false, notesWritten, downloaded, purged);
                }

                // device.json 最后写（前面都写成了、内容变了才写；读不出来的那份不覆盖——上面没认它有没有被退回去）
                var deviceOk = ownBroken || snapshot.DeviceText(me) == deviceText || disk.WriteText(SyncDisk.DevicePath(me), deviceText);
                return (deviceOk, notesWritten, downloaded, purged);
            });
            if (notes is not null)
            {
                NotesWritten(notes, written.Item2, written.Item3, written.Item4);
            }

            if (!written.Item1)
            {
                return result.Stop(await Task.Run(() => disk.IsUsable) ? T("同步文件夹写不进去") : T("文件夹不在了"));
            }

            result.Written.AddRange(writes.Keys.OrderBy(kind => kind, StringComparer.Ordinal));
            if (touchesNotes)
            {
                result.Written.Add(NoteSyncFolder.NotesPart);
            }
        }

        if (result.Waiting.Count > 0)
        {
            result.State = "confirm";
            // 便签是放进「最近删除」、不是删掉，单独一种说法（mac NoteSyncer 的两处 wait）
            var count = result.Waiting.Values.Sum();
            result.Message = result.OnlyNotesWait
                ? T("这一轮要把 {0} 条便签放进「最近删除」", count)
                : T("这一轮要删掉 {0} 条{1}里的东西", count, L10n.List(result.Waiting.Keys.Select(Title).Distinct()));
            return result;
        }

        return trouble is null ? result : result.Stop(trouble);
    }

    /// <summary>一类合到哪了：Braked &gt; 0 = 刹车；Problem = 这一类停了；Write = 自己那份要重写成什么（null = 不用写）。</summary>
    private readonly record struct KindStep(int Braked, string? Problem, string? Write);

    private sealed record Merged(SyncOutcome? Outcome, string? Problem, string OwnText, string LedgerText);

    private async Task<KindStep> MergeAsync(
        ISyncSource source, Snapshot snapshot, string library, int allowance, long now)
    {
        var kind = source.Kind;
        bool OthersHave(string other) => snapshot.Peers.Any(pair =>
            pair.Key != device.Id && pair.Value.Files.TryGetValue(other, out var text) && text is not null);

        source.SeePeers(OthersHave);
        // 仓库还没起来（或这一轮先别合）：这一类这一轮不合，当成空表交进去会把账本里的全当成删了。
        if (source.Values() is not { } values)
        {
            log?.Invoke($"sync.kind-skipped {kind}");
            return default;
        }

        SyncLedgerData? ledger;
        try
        {
            ledger = source.Ledger(library);
        }
        catch (Exception ex)
        {
            log?.Invoke($"sync.ledger-unreadable {kind} {ex.GetType().Name}");
            return new KindStep(0, T("{0}的同步记录读不出来", Title(kind)), null);
        }

        // PLAN-v21 D3：别的电脑还没有这一类、本机也没合过，先不写
        if (source.WaitsForPeers && ledger is null && !OthersHave(kind))
        {
            log?.Invoke($"sync.kind-waiting {kind}");
            return default;
        }

        var me = device.Id;
        var changed = source.Changed() ?? NoChanged;
        var join = source.Join;
        var merged = await Task.Run(() => Merge(kind, values, ledger, snapshot, me, now, source.JoinKey, changed, join));
        if (merged.Outcome is not { } outcome)
        {
            return new KindStep(0, merged.Problem, null);
        }

        var deleting = outcome.Trashing + outcome.Erasing;
        if (kind is not (SettingsSync.Kind or SettingsSync.WindowsKind) &&
            SyncFolderRules.ShouldBrake(deleting, outcome.Alive + outcome.Erasing) && deleting > allowance)
        {
            log?.Invoke($"sync.brake {kind} deleting={deleting} allowance={allowance}");
            return new KindStep(deleting, null, null);
        }

        // 编出来的自己那份太大（别的电脑读不进来）：这一类不合、不写，说清楚。
        if (Encoding.UTF8.GetByteCount(merged.OwnText) > SyncFile.MaxBytes)
        {
            return new KindStep(0, T("{0}超过 {1} MB，同步不了", Title(kind), SyncFile.MaxBytes >> 20), null);
        }

        var ledgerChanged = ledger is null || SyncLedgerText.Encode(ledger) != merged.LedgerText;
        if (outcome.Changes.Count > 0 || ledgerChanged)
        {
            string? failure;
            try
            {
                failure = source.Apply(outcome.Changes, outcome.Ledger, library);
            }
            catch (Exception ex)
            {
                log?.Invoke($"sync.apply-failed {kind} {ex.GetType().Name}");
                failure = T("{0}没存上", Title(kind));
            }

            if (failure is not null)
            {
                log?.Invoke($"sync.apply-refused {kind}");
                return new KindStep(0, failure, null);
            }
        }

        // 按字节比（只换了写法的改动也要写）。
        return new KindStep(0, null, snapshot.File(me, kind) == merged.OwnText ? null : merged.OwnText);
    }

    private Merged Merge(
        string kind, IReadOnlyDictionary<string, string> values, SyncLedgerData? ledger, Snapshot snapshot,
        string me, long now, Func<string, string?> joinKey, IReadOnlyDictionary<string, long> changed, JoinMode join)
    {
        // 自己那份读不出来照常合（引擎接着见过的最大往上数）；更新版本写的整类不合。
        SyncFileData? own = null;
        if (snapshot.File(me, kind) is { } ownText)
        {
            var file = SyncFile.Decode(ownText, kind);
            if (file is { IsNewer: true })
            {
                return new Merged(null, T(NewerFormat), string.Empty, string.Empty);
            }

            own = ToData(file, kind);
        }

        var others = new List<SyncFileData>();
        foreach (var (id, peer) in snapshot.Peers.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (id == me || !peer.Files.TryGetValue(kind, out var text))
            {
                continue;
            }

            if (text is null)
            {
                if (peer.Unreadable.Contains(kind))
                {
                    return new Merged(null, PeerUnreadable(kind, peer), string.Empty, string.Empty);
                }

                continue;
            }

            var file = SyncFile.Decode(text, kind);
            if (file is { IsNewer: true })
            {
                return new Merged(null, T(NewerFormat), string.Empty, string.Empty);
            }

            if (ToData(file, kind) is { } data)
            {
                others.Add(data);
            }
            else
            {
                return new Merged(null, PeerUnreadable(kind, peer), string.Empty, string.Empty);
            }
        }

        var outcome = SyncEngine.Round(values, changed, ledger, own, others, me, now, join, joinKey);
        return new Merged(outcome, null, ToFile(kind, outcome.Own).Encode(), SyncLedgerText.Encode(outcome.Ledger));
    }

    /// <summary>别的一台的那份读不出来：这一类先不合，说是哪台（名字也读不出来时说「另一台电脑」）。</summary>
    private string PeerUnreadable(string kind, Snapshot.Peer peer)
    {
        log?.Invoke($"sync.peer-unreadable kind={kind}");
        return peer.Name is { Length: > 0 } name
            ? T("「{0}」那份同步记录还读不出来（多半是还没下载完），读到了自己接着同步", name)
            : T("另一台电脑那份同步记录还读不出来（多半是还没下载完），读到了自己接着同步");
    }

    // ---- 便签（PLAN-v13 第 3 批）----

    /// <summary>便签这部分这一轮能不能合：没落下去、标记读不出来（还在下载）、自己的 device.json 读不出来 → 停（认清文件夹之前不换编号、不合）。</summary>
    private string? NotesBlocked(Snapshot snapshot, bool saved)
    {
        if (!saved)
        {
            return T("便签没存上");
        }

        if (snapshot.Notes is not { } part || part.MarkerUnreadable || snapshot.BrokenDevices.Contains(device.Id))
        {
            return T("同步文件夹还没下载完");
        }

        return null;
    }

    /// <summary>要换编号的几条：钟认出来的（Regressed），整个库的 epoch 被退回去时再加上和自己那份不一样的。</summary>
    private static HashSet<string> Bumped(NoteSyncPart part, NoteSyncFolder.Folder folder, string me, bool rolledBack)
    {
        var local = part.Notes();
        var bump = NoteSyncFolder.Regressed(local, folder, me);
        if (rolledBack && folder.Devices.TryGetValue(me, out var own))
        {
            foreach (var note in local)
            {
                // 自己那份里没有的也算（同 mac：own.notes[id] != note 在没有时也成立）：恢复之后在别处被永久删了、本机又改过的那条，不换编号就会被墓碑压住
                if (!own.Notes.TryGetValue(note.Id, out var written) || written != note)
                {
                    bump.Add(note.Id);
                }
            }
        }

        return bump;
    }

    private readonly record struct NoteStep(int Braked, string? Problem, NoteSyncFolder.PublishPlan? Plan, bool Unsettled = false);

    /// <summary>合便签：Round → 刹车 → 正在编辑的先不换 → 落下去 → 写的计划（正在编辑的也先不写）+ 共用图片的清理。</summary>
    private async Task<NoteStep> MergeNotes(NoteSyncPart part, NoteSyncSnapshot snapshot, string library, int allowance, long now)
    {
        var local = part.Notes();
        var erased = part.Erased();
        var folder = snapshot.Folder;
        var round = await Task.Run(() => NoteSyncFolder.Round(local, erased, folder, library, now));
        if (round.Stop is { } stop)
        {
            return new NoteStep(0, stop.Kind switch
            {
                NoteSyncFolder.StopKind.NewerFormat => T(NewerFormat),
                NoteSyncFolder.StopKind.UnreadableTombstones => T("同步文件夹还没下载完"),
                _ => T(ReplacedFolder),
            }, null);
        }

        if (round.Brakes && round.Trashing > allowance)
        {
            log?.Invoke($"sync.brake notes deleting={round.Trashing} allowance={allowance}");
            return new NoteStep(round.Trashing, null, null);
        }

        // 正在编辑的先不换、也先不写出去——只限这一轮要换的那几条（同 mac：held = 正在编辑 ∩ 要合的）；没人动过的照常写出去
        var editing = part.Editing();
        var held = editing.Where(round.Merges.ContainsKey).ToHashSet(StringComparer.Ordinal);
        foreach (var id in held)
        {
            round.Merges.Remove(id);
        }

        if (round.Merges.Count > 0 && !part.Apply(round.Merges, round.Tombstones))
        {
            return new NoteStep(0, T("便签没存上"), null);
        }

        var after = part.Notes();
        // 冲突另存了一版（PLAN-v29 N2，mac 4322f41d D7）：这一轮新出现、落下去了的第一条，提示里「查看」打开它
        if (part.Copied is { } copied)
        {
            var before = local.Select(note => note.Id).ToHashSet(StringComparer.Ordinal);
            var present = after.Select(note => note.Id).ToHashSet(StringComparer.Ordinal);
            // 别的电脑先合出冲突、另存好传过来的那一版：它发来的版本钟已经盖过本机这条，这里合不出冲突，本机这条是被直接换掉的，
            // 同样说一次（mac 只在合出冲突的那台说，MAC-DIFF）。认法：这一轮换掉的本机那几条里，有一条按它的内容推出来的编号就是它
            var replaced = round.Merges.Keys.Where(before.Contains).ToList();
            var arrived = after
                .Where(note => note.DeletedAt is not null && !before.Contains(note.Id) && replaced.Count > 0)
                .Where(note => replaced.Any(id => NoteSync.CopyId(id, NoteSync.ContentHash(note)) == note.Id))
                .Select(note => note.Id);
            if (round.Merges.Values.SelectMany(merge => merge.Copies).Select(copy => copy.Id).Concat(arrived)
                    .FirstOrDefault(id => !before.Contains(id) && present.Contains(id)) is { } first)
            {
                copied(first);
            }
        }

        var afterErased = part.Erased();
        var me = device.Id;
        folder.Devices.TryGetValue(me, out var own);
        var localImages = NoteSyncDisk.LocalImages(part.ImagesDirectory);
        var plan = await Task.Run(() => NoteSyncFolder.Publish(after, afterErased, own, localImages, folder.Images));
        plan.Writes.RemoveAll(note => held.Contains(note.Id));
        var unsettled = held.Count > 0 || snapshot.Pending || !NoteSyncFolder.IsReadable(folder);
        if (part.ImagesDirectory is not null && part.ReadLedger is { } read && part.WriteLedger is { } write)
        {
            try
            {
                var referenced = new HashSet<Guid>();
                foreach (var note in after)
                {
                    if (NoteImages.ContainsToken(note.Body))
                    {
                        referenced.UnionWith(NoteImages.Ids(note.Body));
                    }
                }

                referenced.UnionWith(NoteSyncFolder.ReferencedImages(folder));
                var localIds = localImages.Select(NoteImageRules.Identifier).OfType<Guid>().ToHashSet();
                var purge = NoteSyncFolder.ImagePurge(folder.Images, referenced, localIds,
                    NoteSyncFolder.LedgerFrom(read()), NoteSyncFolder.IsReadable(folder) && !snapshot.Pending, now);
                plan.ImageDeletes = purge.Deletes.ToList();
                unsettled |= purge.Due is not null;
                write(NoteSyncFolder.LedgerText(purge.Ledger));
            }
            catch (Exception ex)
            {
                // 账读不出来：这一轮一张不删
                log?.Invoke($"sync.notes-ledger-unreadable {ex.GetType().Name}");
            }
        }

        return new NoteStep(0, null, plan, unsettled);
    }

    /// <summary>写完：写成了的便签告诉仓库，拿下来的图告诉编辑器，删成了的共用图从账上去掉。</summary>
    private void NotesWritten(NoteSyncPart part, List<string>? written, HashSet<Guid>? downloaded, List<string>? purged)
    {
        if (written is { Count: > 0 })
        {
            part.Published?.Invoke(written);
        }

        if (downloaded is { Count: > 0 })
        {
            part.ImagesArrived?.Invoke(downloaded);
        }

        if (purged is { Count: > 0 } && part.ReadLedger is { } read && part.WriteLedger is { } write)
        {
            try
            {
                var ledger = NoteSyncFolder.LedgerFrom(read());
                foreach (var name in purged)
                {
                    ledger.Remove(name);
                }

                write(NoteSyncFolder.LedgerText(ledger));
            }
            catch (Exception ex)
            {
                log?.Invoke($"sync.notes-ledger-failed {ex.GetType().Name}");
            }
        }
    }

    /// <summary>读出来的一份 → 引擎要的样子；结构不对、有一条不是规范写法（decodeExact）= null。</summary>
    private static SyncFileData? ToData(SyncFile? file, string kind)
    {
        if (file is null || file.IsNewer || !file.Records.All(record => SyncEngine.DecodeExact(record.Value)))
        {
            return null;
        }

        var data = new SyncFileData();
        foreach (var record in file.Records)
        {
            data.Records[record.Id] = new SyncValue { Value = record.Value, Clock = record.Clock, Modified = record.Modified };
        }

        foreach (var erased in file.Erased)
        {
            data.Erased[erased.Id] = erased.Clock;
        }

        return data;
    }

    public static SyncFile ToFile(string kind, SyncFileData data)
    {
        var file = new SyncFile { Kind = kind };
        foreach (var (id, value) in data.Records)
        {
            file.Records.Add(new SyncRecord { Id = id, Clock = value.Clock, Modified = value.Modified, Value = value.Value });
        }

        foreach (var (id, clock) in data.Erased)
        {
            file.Erased.Add(new SyncErased { Id = id, Clock = clock });
        }

        return file;
    }

    /// <summary>一轮开始时读到的文件夹（线程池上读，之后只读不改）。</summary>
    private sealed class Snapshot
    {
        /// <summary>便签那部分（notes 不为 null 时读）。</summary>
        public NoteSyncSnapshot? Notes { get; private init; }

        /// <summary>每台的 device.json 有、却读不出来：自己的那份这样时便签不合，别的电脑的这样时共用的图一张不删。</summary>
        public HashSet<string> BrokenDevices { get; } = new(StringComparer.Ordinal);

        public bool Usable { get; private init; }

        public string? Library { get; private init; }

        /// <summary>标记有、却读不出来（还没下载完、写到一半）。</summary>
        public bool MarkerPending { get; private init; }

        /// <summary>标记是更新的格式写的。</summary>
        public bool MarkerNewer { get; private init; }

        public bool Foreign { get; private init; }

        public Dictionary<string, Peer> Peers { get; } = new(StringComparer.Ordinal);

        public sealed class Peer
        {
            public string? DeviceText { get; init; }

            public string? Name { get; init; }

            public int Epoch { get; init; }

            /// <summary>这台子文件夹里最后一次有文件变的时刻（UTC 毫秒；0 = 读不到）。</summary>
            public long Seen { get; init; }

            public Dictionary<string, string?> Files { get; } = new(StringComparer.Ordinal);

            /// <summary>有这个文件、却读不出来的几类（占位文件、被占着、太大）。</summary>
            public HashSet<string> Unreadable { get; } = new(StringComparer.Ordinal);
        }

        public int Epoch(string device) => Peers.TryGetValue(device, out var peer) ? peer.Epoch : 0;

        public string? DeviceText(string device) => Peers.TryGetValue(device, out var peer) ? peer.DeviceText : null;

        public string? File(string device, string kind)
            => Peers.TryGetValue(device, out var peer) && peer.Files.TryGetValue(kind, out var text) ? text : null;

        public static Snapshot Read(SyncDisk disk, IReadOnlyList<string> kinds, bool notes = false)
        {
            if (!disk.IsUsable)
            {
                return new Snapshot();
            }

            var library = disk.Marker();
            // ParseMarker 只认格式 1，更新的格式按便签的读法认
            var newer = library is null && disk.ReadText(SyncFolderRules.MarkerFile) is { } marker &&
                        NoteSyncFolder.MarkerFrom(Encoding.UTF8.GetBytes(marker)) is { Format: > NoteSyncFolder.Format };
            var listed = disk.ListDevices();
            var ids = listed ?? new List<string>();
            var snapshot = new Snapshot
            {
                Usable = true,
                Library = library,
                MarkerNewer = newer,
                MarkerPending = library is null && !newer && disk.Exists(SyncFolderRules.MarkerFile),
                Foreign = library is null && disk.LooksForeign(),
                Notes = notes ? NoteSyncDisk.Read(disk, ids) : null,
            };
            // 共用的图删不删先看「读清楚了没有」（NoteSyncSnapshot.Pending）：电脑列不出来、谁的 device.json 读不出来或刚改过，都不算清楚
            var unclear = listed is null;
            foreach (var id in ids)
            {
                var text = disk.ReadText(SyncDisk.DevicePath(id));
                var parsed = text is null ? null : SyncFolderRules.ParseDevice(text);
                if (disk.Exists(SyncDisk.DevicePath(id)))
                {
                    if (parsed is null)
                    {
                        snapshot.BrokenDevices.Add(id);
                    }

                    unclear |= parsed is null || SyncDisk.JustChanged(Path.Combine(disk.Root, SyncDisk.DevicePath(id)));
                }

                if (snapshot.Notes?.Folder.Devices.TryGetValue(id, out var noteDevice) == true)
                {
                    noteDevice.Name = parsed?.Name;
                    noteDevice.Epoch = parsed?.Epoch;
                }

                var peer = new Peer { DeviceText = text, Name = parsed?.Name, Epoch = parsed?.Epoch ?? 0, Seen = disk.LastChange(id) };
                foreach (var kind in kinds)
                {
                    var path = SyncDisk.KindPath(id, kind);
                    peer.Files[kind] = disk.ReadText(path);
                    if (peer.Files[kind] is null && disk.Exists(path))
                    {
                        peer.Unreadable.Add(kind);
                    }
                }

                snapshot.Peers[id] = peer;
            }

            if (unclear && snapshot.Notes is { } part)
            {
                part.Pending = true;
            }

            return snapshot;
        }
    }
}
