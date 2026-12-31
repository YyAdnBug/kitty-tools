// 同步的两个接口（REVIEW R26；照 windows/reference/mac-sync/SyncLedger.swift 的 SyncSource）：
// - ISyncSource：一类数据怎么接进同步。片段与收藏、生词本、网页搜索、翻译服务各自的仓库（App 里的薄适配）实现它，
//   编出去 / 落回来的规则在 Core 的 ClipSync / VocabularySync / EngineSync / ServiceSync。
// - ISyncDevice：本机编号、文件夹的库编号、上一次写出去的 device.json 是第几轮（认出库被退回去了要用）。
// **账本和数据同一个事务**（SyncEngine 文件头「执行层必须守住的」）：Apply 落改动和存账本一起成、一起不成；
// 落改动没成就不存账本。
namespace KittyTools.Core.Sync;

public interface ISyncSource
{
    /// <summary>clips / vocabulary / engines / services / statuses / reminders / settings / windows-settings / windows-launcher。</summary>
    string Kind { get; }

    /// <summary>第一次合时认「同一条」的键（同样的内容只留文件夹里那条）；null = 不去重。</summary>
    string? JoinKey(string value);

    /// <summary>本机该同步的那份：编号 → 内容（键排好序；编 → 落 → 再编字节一样）。null = 这一类这一轮先不合
    /// （仓库没起来、面板里有还能撤销的删除）：当成空表交进去的话，账本里的每一条都成了「本机删了」，删到每一台。</summary>
    IReadOnlyDictionary<string, string>? Values();

    /// <summary>账本：没有、是别的库的 = null（第一次合）；读不出来抛错（这一类先不合：当成第一次合的话，本机上一轮
    /// 之后改的会被盖回去、删的被救回来）。</summary>
    SyncLedgerData? Ledger(string library);

    /// <summary>落合并出来的改动（编号 → 新内容，null = 不再留着），在同一个事务里存账本。
    /// 成了返回 null；没成返回原因（什么都没改，账本也没存）。</summary>
    string? Apply(IReadOnlyDictionary<string, string?> changes, SyncLedgerData ledger, string library);

    /// <summary>第一次合时本机原有的怎么办（mac syncJoin）：并在一起（默认），或者整个跟着别的电脑（设置，PLAN-v21）。</summary>
    JoinMode Join => JoinMode.Union;

    /// <summary>每条真正改的时刻（毫秒；mac syncChanged）：仓库记着的才给，没给的引擎用「现在」。在 Values 之后取。</summary>
    IReadOnlyDictionary<string, long>? Changed() => null;

    /// <summary>PLAN-v21 D3：文件夹里别的电脑还没有这一类、本机也没合过（没账本）时，这一类这一轮先不合也不写
    /// （settings：等文件夹里有了 Mac 的那份，免得 Mac 第一次加入时跟着这台、把 Mac 独有的设置清回默认）。</summary>
    bool WaitsForPeers => false;

    /// <summary>这一轮文件夹里别的电脑有没有某一类的文件（合这一类之前给一次，在 Values 之前）。</summary>
    void SeePeers(Func<string, bool> othersHave)
    {
    }
}

public interface ISyncDevice
{
    /// <summary>本机编号（大写 UUID）。</summary>
    string Id { get; }

    /// <summary>上一次同步的那个文件夹的库编号。</summary>
    string? Library { get; }

    /// <summary>记下这个文件夹的库编号；null = 不再用它（停止同步、换了文件夹），下一轮认到哪个就是哪个。</summary>
    void SetLibrary(string? library);

    /// <summary>库被退回去了：换一个新编号（旧编号那个子文件夹在别人眼里就是一台不再改动的电脑）。</summary>
    void Rotate();

    /// <summary>本机上一次写出去的 device.json 的 epoch（存在和数据同一个库里，从备份恢复时一起退回去）。</summary>
    int Epoch { get; }

    void SetEpoch(int epoch);

    /// <summary>认出库被退回去、换了编号，便签那几条却没跟着换（那一轮便签没合）：旧编号，便签能合的那一轮按它补认（PLAN-v13 复查）。</summary>
    string? NotesSwitchFrom { get; }

    void SetNotesSwitchFrom(string? oldId);
}
