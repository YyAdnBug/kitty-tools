// 启动器文件搜索的说明行（PLAN-v25 F9、F15；纯函数，配单测）：
// - Pick：文件结果最后一行出哪一条（同 mac FileSearch.accessHint 的位置），只出一条，优先级 服务 > 正在建 > 暂停 > 有盘不在索引里 >
//   一个都没找到时说搜了哪些地方（mac spotlightItem，PLAN-v49 L2）；「有盘不在索引里」只在结果少于 FewResults 条时出（用户故意不收 D 盘的，
//   不该每次都看到；整块加进「搜索范围」的盘不算）；用着 Everything 时什么都不出。
// - Status：设置 › 启动器「建了索引的位置」那张卡的说明（同一套判断）；LogLine：--file-search-status 的一行日志（不含路径）。
// - FallbackItem：普通搜索上面一行都没有时、网页搜索下面那一行「在文件里搜「词」」（F15、PLAN-v41、PLAN-v49 L5.2），Enter 把输入框换成「空格 + 词」进文件搜索。
// 状态是 App 侧读的原值（SearchIndexStatus：服务、索引目录的 CatalogStatus / CatalogPausedReason 枚举、待建项数、哪些位置不在索引里）。
namespace KittyTools.Core;

/// <summary>Windows Search 服务（WSearch）的状态。</summary>
public enum IndexService
{
    Unknown,
    Running,
    Stopped,
    Disabled,
    Missing,
}

/// <summary>这次文件结果是从哪来的。</summary>
public enum FileSearchSource
{
    /// <summary>Windows 搜索的索引（可能并上了不在索引里的常用文件夹扫出来的）。</summary>
    Index,

    /// <summary>索引用不了，只扫了常用文件夹。</summary>
    Walk,

    Everything,
}

/// <summary>
/// 读到的索引状态。CatalogStatus / PausedReason 是 searchapi.h 的 CatalogStatus / CatalogPausedReason 原值（-1 = 没读到）；
/// ItemsToIndex、ItemCount -1 = 没读到；UncoveredDrives 是「D:」这种写法；UncoveredFolders 是常用文件夹里不在索引里的完整路径。
/// </summary>
public sealed record FileIndexStatus(
    IndexService Service,
    int CatalogStatus,
    int PausedReason,
    int ItemsToIndex,
    int ItemCount,
    IReadOnlyList<string> UncoveredDrives,
    IReadOnlyList<string> UncoveredFolders)
{
    /// <summary>「搜索范围」里另加的文件夹中已经在索引里的（PLAN-v49 L2）：查索引就有，不用再扫。</summary>
    public IReadOnlyList<string> CoveredScopes { get; init; } = Array.Empty<string>();
}

public static class FileSearchHints
{
    public const string FallbackTarget = "file-fallback";

    /// <summary>↩ 启用 Windows 搜索（以管理员身份跑 sc.exe）。</summary>
    public const string ServiceTarget = "file-hint:service";

    /// <summary>↩ 打开 设置 › 隐私和安全性 › 搜索 Windows。</summary>
    public const string SettingsTarget = "file-hint:settings";

    /// <summary>没什么可做的（这台电脑没有搜索服务）：↩ 只响一声。</summary>
    public const string NoneTarget = "file-hint:none";

    public const string HintPrefix = "file-hint:";

    /// <summary>「有盘不在索引里」那一条在结果少于这么多条时才出。</summary>
    public const int FewResults = 5;

    /// <summary>增量建索引时还剩这么多项以上才算「还在建」（零星几项是平常的）。</summary>
    public const int BusyThreshold = 1000;

    // searchapi.h CatalogStatus
    private const int StatusPaused = 1;
    private const int StatusRecovering = 2;
    private const int StatusFullCrawl = 3;
    private const int StatusIncrementalCrawl = 4;

    public static bool IsHint(string target) => target.StartsWith(HintPrefix, StringComparison.Ordinal);

    /// <summary>文件结果最后一行；不用出时是 null。resultCount：这次的文件结果条数（不含这一行）。</summary>
    public static LauncherItem? Pick(FileIndexStatus? status, FileSearchSource source, int resultCount)
    {
        switch (source)
        {
            case FileSearchSource.Everything:
                return null;
            case FileSearchSource.Walk:
                return status?.Service switch
                {
                    IndexService.Missing => Item(NoneTarget, T("这台电脑没有 Windows 搜索服务，只找了桌面、文档这几个文件夹"), T("结果可能不全")),
                    IndexService.Stopped or IndexService.Disabled => Item(ServiceTarget,
                        T("Windows 搜索服务没开，只找了桌面、文档这几个文件夹"), T("↩ 启用 Windows 搜索（要管理员确认）")),
                    _ => Item(SettingsTarget, T("Windows 搜索的索引现在用不了，只找了桌面、文档这几个文件夹"), T("↩ 打开搜索设置")),
                };
        }

        // 一个都没找到：说清搜了哪些地方、去哪里改（mac「打开 Spotlight 设置」那一行）
        var nothing = resultCount == 0
            ? Item(SettingsTarget, T("打开 Windows 搜索设置"), T("搜的是建了索引的位置和「搜索范围」里另加的文件夹，不含 build、dist 这类目录"))
            : null;
        if (status is null)
        {
            return nothing;
        }

        if (IsIndexing(status))
        {
            return Item(SettingsTarget,
                status.ItemsToIndex > 0 ? T("Windows 还在建索引（还剩约 {0}），结果可能不全", Items(status.ItemsToIndex)) : T("Windows 还在建索引，结果可能不全"),
                T("↩ 打开搜索设置看进度"));
        }

        if (IsPaused(status))
        {
            return Item(SettingsTarget, T("Windows 的索引暂停了{0}，新文件可能搜不到", PauseReason(status.PausedReason)), T("↩ 打开搜索设置"));
        }

        if (resultCount < FewResults && status.UncoveredDrives.Count > 0)
        {
            return Item(SettingsTarget, T("{0}不在 Windows 搜索的索引里，里面的文件搜不到", Quoted(status.UncoveredDrives)),
                T("↩ 打开搜索设置把它们加进索引；也能在 设置 › 启动器 ›「搜索范围」里另加"));
        }

        return nothing;
    }

    /// <summary>设置页那张卡的说明：文字 + 是不是配置问题（橙字）。status 是 null = 还没读到 / 读不出来。</summary>
    public static (string Text, bool Problem) Status(FileIndexStatus? status)
    {
        if (status is null)
        {
            return (T("读不出 Windows 搜索的状态"), false);
        }

        switch (status.Service)
        {
            case IndexService.Missing:
                return (T("这台电脑没有 Windows 搜索服务：只能找桌面、文档这几个文件夹"), true);
            case IndexService.Stopped:
                return (T("Windows 搜索服务没开：只能找桌面、文档这几个文件夹"), true);
            case IndexService.Disabled:
                return (T("Windows 搜索服务被禁用了：只能找桌面、文档这几个文件夹"), true);
        }

        // 后面接的「 · 已编入约 N 项」（PLAN-v37 C：整句带参数，两段各自翻）
        string WithItems(string text) => status.ItemCount >= 0 ? T("{0} · 已编入约 {1}", text, Items(status.ItemCount)) : text;
        if (IsIndexing(status))
        {
            return (status.ItemsToIndex > 0 ? T("正在建索引，还剩约 {0}", Items(status.ItemsToIndex)) : T("正在建索引"), false);
        }

        if (IsPaused(status))
        {
            return (WithItems(T("索引暂停了{0}", PauseReason(status.PausedReason))), false);
        }

        if (status.UncoveredDrives.Count > 0)
        {
            return (WithItems(T("{0}不在索引里，里面的文件搜不到", Quoted(status.UncoveredDrives))), true);
        }

        return (WithItems(T("正常")), false);
    }

    /// <summary>日志一行（不写路径：常用文件夹只记个数，盘只记盘符）。</summary>
    public static string LogLine(FileIndexStatus? status)
        => status is null
            ? "files.status unknown"
            : $"files.status service={status.Service} catalog={status.CatalogStatus} paused={status.PausedReason} " +
              $"pending={status.ItemsToIndex} items={status.ItemCount} drives-out={string.Join(',', status.UncoveredDrives)} " +
              $"folders-out={status.UncoveredFolders.Count}";

    /// <summary>普通搜索兜底那一组的第一行（F15）：只在出兜底的时候、输入够长时加。</summary>
    public static LauncherItem FallbackItem(string query) => new()
    {
        Kind = LauncherKind.Prompt,
        Target = FallbackTarget,
        // 字照 mac FileSearch.searchItem（PLAN-v41 MAC-DIFF 对齐）：「在文件里搜「x」」，没有副标题
        Title = T("在文件里搜「{0}」", query),
        Completion = " " + query,
    };

    private static bool IsIndexing(FileIndexStatus status)
        => status.CatalogStatus is StatusRecovering or StatusFullCrawl ||
           (status.CatalogStatus == StatusIncrementalCrawl && status.ItemsToIndex >= BusyThreshold);

    /// <summary>暂停了、而且还有一堆没建（没什么要建时暂停不影响搜索，不提）。</summary>
    private static bool IsPaused(FileIndexStatus status)
        => status.CatalogStatus == StatusPaused && status.ItemsToIndex >= BusyThreshold;

    /// <summary>searchapi.h CatalogPausedReason → 括号里的原因；不认识的不写。</summary>
    private static string PauseReason(int reason) => reason switch
    {
        1 or 2 or 3 => T("（电脑正忙）"),
        4 => T("（在用电池）"),
        5 => T("（内存不够）"),
        6 => T("（磁盘空间不够）"),
        8 => T("（你正在用电脑，空闲时会接着建）"),
        10 => T("（Windows 正在更新）"),
        _ => string.Empty,
    };

    /// <summary>项数：「2000 项」，1 万以上「1.2 万项」；英文界面「12,000 items」（没有「万」，PLAN-v37 C）。</summary>
    public static string Items(int value)
        => value >= 10_000 && !L10n.IsEnglish
            ? (value / 10_000.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " 万项"
            : T("{0} 项", value);

    /// <summary>「D:」「E:」，多于 3 个写前 3 个 +「等」。</summary>
    private static string Quoted(IReadOnlyList<string> names)
        => T("「{0}」", string.Join(L10n.Id("list.quoted", "」「"), names.Take(3))) + (names.Count > 3 ? L10n.Id("list.etc", "等") : string.Empty);

    private static LauncherItem Item(string target, string title, string subtitle) => new()
    {
        Kind = LauncherKind.Prompt,
        Target = target,
        Title = title,
        Subtitle = subtitle,
    };
}
