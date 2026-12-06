// 剪贴板面板的范围和三种样子（PLAN-v29 C1，照 mac ClipboardPanelModel 的 showsHistory / showsSnippets / homeScope / scopes，fe98a71c）：
// 剪贴板、片段两个功能各自能关（片段的数据仍在剪贴板库里，界面仍是这块面板）。纯函数，配单测（PlanV29SnippetsTests）。
// - 两个都开着：同原来，范围 全部 → 收藏 → 片段。
// - 剪贴板关着、片段开着：只剩片段——范围锁在片段（它就是起点，不出范围标签），普通历史、只是收藏的都不列。
// - 片段关着：只是片段、不是收藏的不列（又是收藏的照收藏列），没有片段范围。
namespace KittyTools.Core;

/// <summary>剪贴板面板的范围（第三版 §4）。</summary>
public enum ClipScope
{
    All,
    Favorites,
    Snippets,
}

/// <summary>面板这一次呼出时的样子：剪贴板（历史）、片段两个功能开没开（呼出时按开关定）。</summary>
public readonly record struct ClipPanelMode(bool ShowsHistory, bool ShowsSnippets)
{
    public static readonly ClipPanelMode Both = new(true, true);

    /// <summary>范围的起点：复位、删掉范围标签、再选一次已选的范围都回到它。剪贴板关着时是片段。</summary>
    public ClipScope Home => ShowsHistory ? ClipScope.All : ClipScope.Snippets;

    /// <summary>这会儿能切的范围（Shift+Tab、筛选面板）。</summary>
    public IReadOnlyList<ClipScope> Scopes => (ShowsHistory, ShowsSnippets) switch
    {
        (true, true) => new[] { ClipScope.All, ClipScope.Favorites, ClipScope.Snippets },
        (true, false) => new[] { ClipScope.All, ClipScope.Favorites },
        _ => new[] { ClipScope.Snippets },
    };

    /// <summary>这一条在这个样子里看得到吗（不看范围）：只剩片段时只有片段；片段关着时只是片段、不是收藏的看不到。</summary>
    public bool Shows(bool snippet, bool favorite)
        => (ShowsHistory || snippet) && (ShowsSnippets || !snippet || favorite);

    /// <summary>Shift+Tab：在能切的范围里往下一个，到头绕回；只有一个时不动。</summary>
    public ClipScope Next(ClipScope scope)
    {
        var scopes = Scopes;
        for (var index = 0; index < scopes.Count; index++)
        {
            if (scopes[index] == scope)
            {
                return scopes[(index + 1) % scopes.Count];
            }
        }

        return Home;
    }

    /// <summary>这个样子里没有的范围换成起点（开关拨过之后、外面直接设范围时）。</summary>
    public ClipScope Normalize(ClipScope scope) => Scopes.Contains(scope) ? scope : Home;
}
