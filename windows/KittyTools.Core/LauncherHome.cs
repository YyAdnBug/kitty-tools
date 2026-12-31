// 启动器空查询的那一屏（纯函数，配单测；照 mac LauncherModel.home / groups、LauncherUsage.toggleFavorite）：
// 先「收藏」（按加入顺序，最多 8 个；还原不出来的——应用卸了、文件删了——藏起来、不删、不占名额），
// 再按全局使用分用「常用」补足到 8 行（和收藏重复的跳过）。两组各有一个 28 的分组标题。
// 常用一条都还原不出来时，「常用」先列系统记的最近运行过的应用（MostUsedApps，PLAN-v29 L1）。
namespace KittyTools.Core;

public readonly record struct LauncherGroup(int Row, string? Title);

public static class LauncherHome
{
    public const int FavoriteLimit = 8;

    public const int RecentLimit = 8;

    /// <summary>
    /// favorites：按顺序还原过的收藏（还原不出来的是 null，藏起来）；frequent：按分排好的常用（同样 null = 跳过）。
    /// 返回列表和其中前几条是收藏。
    /// </summary>
    public static (List<LauncherItem> Items, int FavoriteCount) Merge(
        IEnumerable<LauncherItem?> favorites, IEnumerable<LauncherItem?> frequent)
    {
        var items = new List<LauncherItem>();
        var seen = new HashSet<string>();
        foreach (var item in favorites)
        {
            if (item is not null && seen.Add(item.Id))
            {
                items.Add(item);
            }
        }

        var favoriteCount = items.Count;
        foreach (var item in frequent)
        {
            if (items.Count >= RecentLimit)
            {
                break;
            }

            if (item is not null && seen.Add(item.Id))
            {
                items.Add(item);
            }
        }

        return (items, favoriteCount);
    }

    /// <summary>分组标题：有收藏时「收藏」在第 0 行前；没有收藏、或收藏后面还有常用时「常用」排在收藏后面（mac groups）。</summary>
    public static List<LauncherGroup> Groups(int count, int favoriteCount)
    {
        var groups = new List<LauncherGroup>();
        if (count == 0)
        {
            return groups;
        }

        if (favoriteCount > 0)
        {
            groups.Add(new LauncherGroup(0, L10n.Id("launcher.group.favorites", "收藏")));
        }

        if (favoriteCount == 0 || count > favoriteCount)
        {
            groups.Add(new LauncherGroup(favoriteCount, T("常用")));
        }

        return groups;
    }

    /// <summary>Ctrl+D 加收藏：看得见的收藏已经满 8 个时不让加（藏起来的不占名额）。</summary>
    public static bool CanAddFavorite(int visibleFavorites) => visibleFavorites < FavoriteLimit;

    /// <summary>
    /// Ctrl+Alt+↑↓：和看得见的上一个 / 下一个换（mac swapFavorites：藏着的不挡着，换了看得出变化）。
    /// order 是全部收藏的目标（含藏着的），visible 是看得见的那几个；返回换好的顺序，换不了（到头了、不是收藏）返回 null。
    /// </summary>
    public static List<string>? Swap(IReadOnlyList<string> order, IReadOnlyList<string> visible, string target, int delta)
    {
        var at = visible.ToList().IndexOf(target);
        var neighbor = at + delta;
        if (at < 0 || neighbor < 0 || neighbor >= visible.Count)
        {
            return null;
        }

        var result = order.ToList();
        var from = result.IndexOf(target);
        var to = result.IndexOf(visible[neighbor]);
        if (from < 0 || to < 0)
        {
            return null;
        }

        (result[from], result[to]) = (result[to], result[from]);
        return result;
    }

    /// <summary>
    /// 使用记录里这一行算不算「用过的网址 / 文件」（mac usedLocations）：全局那一行、网址或路径、不是当前书签里的同一网址；
    /// 从书签 / 快捷链接打开的（listed，PLAN-v16 L2，issue #10）不在这里找回——还在的那份列表自己会列，浏览器里删了就该搜不到。
    /// </summary>
    public static bool IsUsedLocation(string query, string kind, string target, bool listed, ISet<string> bookmarked)
        => query.Length == 0 && kind is "url" or "path" && !listed && !bookmarked.Contains(target);

    /// <summary>「常用」里 listed 的那一行只从现在的书签 / 快捷链接里找（找不到就不列，记录留着，加回来照旧，副标题是书签那一行的）。</summary>
    public static LauncherItem? RestoreListed(LauncherKind kind, string target, IEnumerable<LauncherItem> listed)
        => listed.FirstOrDefault(item => item.Kind == kind && item.Target == target);

    /// <summary>
    /// 还原得出来的常用一条都没有（新装、清空过）时首页先列的应用（PLAN-v29 L1，mac LauncherModel.mostUsedApps，a200851e）：
    /// SystemUse 从大到小（Windows 是资源管理器记的最后一次运行，mac 是 Spotlight 记的、按天衰减的使用），没记过的（0）、本 App 自己不列；同分按标题。
    /// own：本 App 的 exe 路径（比 ResolvedExe 和 Target，不分大小写）。
    /// </summary>
    public static List<LauncherItem> MostUsedApps(IEnumerable<LauncherItem> apps, int limit, string? own)
        => apps.Where(app => app.Kind == LauncherKind.App && app.SystemUse > 0 &&
                             !(own is { Length: > 0 } &&
                               (string.Equals(app.ResolvedExe, own, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(app.Target, own, StringComparison.OrdinalIgnoreCase))))
            .OrderByDescending(app => app.SystemUse)
            .ThenBy(app => app.Title, StringComparer.Ordinal)
            .Take(Math.Max(0, limit))
            .ToList();
}
