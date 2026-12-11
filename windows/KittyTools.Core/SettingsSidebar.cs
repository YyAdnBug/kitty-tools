// 设置侧栏的分组和新装默认开哪些功能（PLAN-v16 G2，照 mac SettingsPage.groups / sidebar、Feature.seedNewInstall，纯函数配单测）：
// 通用 ｜ 文字与搜索（剪贴板、片段、启动器、翻译）｜ 截图与录制 ｜ 插件 ｜ 快捷键、关于；中间两组带小标题、能收起，
// 别的组不写标题。关着的功能不在原来的组里，照侧栏顺序挪进最底下的「已关闭（N）」组（默认收起）。
// mac 的「桌面」组（启动台、程序坞预览）Windows 没有。
// 插件（PLAN-v28 D2，mac 2026-11-23 插件侧栏改版 L1）：侧栏里只有一行「插件」，各插件的页（PLAN-v44 复查起便签、提醒、状态屏也是，照 mac）
// 不进侧栏，从插件页推进去，侧栏亮「插件」那一行（SidebarPage）；没添加的哪儿都不出（也不进「已关闭」）。
namespace KittyTools.Core;

/// <summary>侧栏的一组：标题（null = 不画）、组里的页；IsOff 是最底下「已关闭」那组。</summary>
public sealed record SidebarGroup(string? Title, IReadOnlyList<string> Pages, bool IsOff = false);

public static class SettingsSidebar
{
    /// <summary>侧栏的页（顺序就是侧栏的顺序，同 mac）。</summary>
    public static readonly IReadOnlyList<IReadOnlyList<string>> Groups = new IReadOnlyList<string>[]
    {
        new[] { "general" },
        new[] { "clipboard", "snippets", "launcher", "translate" },
        new[] { "screenshot", "record" },
        new[] { "plugins" },
        new[] { "hotkeys", "about" },
    };

    public static IEnumerable<string> AllPages => Groups.SelectMany(group => group);

    /// <summary>插件页和各插件的页（同 PluginCatalog.Keys）：侧栏里都是「插件」那一行（SidebarPage）。</summary>
    public static readonly IReadOnlyList<string> PluginPages = PluginCatalog.Keys.Prepend("plugins").ToList();

    /// <summary>侧栏里代表这一页的那一行（mac SettingsPage.sidebarPage）：插件的页是「插件」，别的页是自己。</summary>
    public static string SidebarPage(string page) => PluginPages.Contains(page) ? "plugins" : page;

    /// <summary>组标题；通用、快捷键与关于不写。</summary>
    public static string? GroupTitle(string page) => page switch
    {
        "clipboard" or "snippets" or "launcher" or "translate" => "文字与搜索",
        "screenshot" or "record" => "截图与录制",
        _ => null,
    };

    /// <summary>
    /// 侧栏这一刻怎么分组（mac SettingsPage.sidebar）：只留 pages 里有的（搜索匹配的；插件的页算「插件」那一行），空了的组不画；
    /// 关着的功能（off）挪进最底下的「已关闭（N）」。插件的页不在 Groups 里，不进「已关闭」。
    /// </summary>
    public static List<SidebarGroup> Build(IReadOnlyCollection<string> pages, IReadOnlySet<string> off)
    {
        var listed = pages.Select(SidebarPage).ToHashSet();
        var shown = Groups
            .Select(group => group.Where(page => listed.Contains(page) && !off.Contains(page)).ToList())
            .Where(kept => kept.Count > 0)
            .Select(kept => new SidebarGroup(GroupTitle(kept[0]), kept))
            .ToList();
        var closed = AllPages.Where(page => pages.Contains(page) && off.Contains(page)).ToList();
        if (closed.Count > 0)
        {
            shown.Add(new SidebarGroup($"已关闭（{closed.Count}）", closed, IsOff: true));
        }

        return shown;
    }

    /// <summary>
    /// 一组展开没有：搜索时都展开；「已关闭」默认收起，点开过、或者当前页就在里面时展开。带标题的组照记下的收没收（PLAN-v44 同 mac：
    /// 当前页在里面也能收起；跳到收起的组里的页时那组自己展开，是换页时把它从「收起了」里拿掉——SettingsWindow.RememberPage）。
    /// </summary>
    public static bool IsExpanded(SidebarGroup group, bool searching, IReadOnlySet<string> collapsed, bool showsOff, string current)
        => searching || (group.IsOff
            ? showsOff || group.Pages.Contains(current)
            : group.Title is not { } title || !collapsed.Contains(title));

    /// <summary>
    /// 新装默认开着的（mac Feature.core，PLAN-v16 §3 V4）：剪贴板、启动器、翻译、截图，PLAN-v29 C1 加了片段、G4 加了录制（mac 0.10.5 ed4e96ca
    /// 产品体检 A5：关着时截图工具栏没有录屏钮、像是不能录屏）。功能键名。
    /// </summary>
    public static readonly IReadOnlySet<string> CoreFeatures = new HashSet<string> { "clipboard", "snippets", "launcher", "translate", "screenshot", "recording" };

    /// <summary>
    /// 新装第一次启动把每个功能的开关明写进设置：CoreFeatures 开、别的关；已经写了的不动（mac seedNewInstall）。
    /// 默认值本身不变（没存过 = 开），所以导入老电脑的文件、加入同步时没动过的开关不会被悄悄换成这台的默认。
    /// featureKeys 是没存过时开着的那些（App Features.AllKeys：功能，加上从功能转过来、照旧「没存过 = 添加着」的便签、提醒、状态屏）；
    /// 别的插件没存过就是没添加，不用写。
    /// </summary>
    public static Dictionary<string, bool> SeedNewInstall(IEnumerable<string> featureKeys, IReadOnlyDictionary<string, bool>? stored)
    {
        var result = stored is null ? new Dictionary<string, bool>() : new Dictionary<string, bool>(stored);
        foreach (var key in featureKeys)
        {
            result.TryAdd(key, CoreFeatures.Contains(key));
        }

        return result;
    }
}
