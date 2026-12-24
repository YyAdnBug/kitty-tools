// 启动器里搜前台程序的菜单项（PLAN-v32，照 mac Launcher/MenuSearch.swift，第五轮体检 N3 10875af2；归 App 快捷键插件，
// 插件没添加时没有这一组）。纯函数，配单测 AppShortcutsTests：
// - 行（Rows）：一项一行，标题是菜单里的样子（去掉了助记符和「…」），副标题「程序 › 菜单 › 子菜单」、有快捷键的接「 · Ctrl+S」；
//   没有快捷键的项也收。行首是那个程序的图标（IconPath = 它的 exe）。路径各段的搜索名（折叠过、含拼音）另记在 Row 上。
// - 配（Matched）：每个词都要对上标题或路径里的一段，至少一个词对上标题（只打「文件」不把文件菜单整个列出来），按标题的匹配分排，
//   最多 Limit 行；
// - 排（Place）：排在本地结果后面、浏览历史前面；本地结果一条都没有时排到兜底的网页搜索后面——菜单项不当默认选中的第一行
//   （Enter 不会误按下菜单里的命令）。
namespace KittyTools.Core;

public static class MenuSearch
{
    /// <summary>菜单项那一行的 Target 前缀（后面是 MenuShortcut.Id）。</summary>
    public const string Prefix = "menu:";

    /// <summary>最多列几行：排在本地结果后面，别把浏览历史、兜底搜索挤出可见区。</summary>
    public const int Limit = 5;

    /// <summary>读到的菜单多久内不重读（同一个窗口）；启动器收起这么久之后丢掉（毫秒，同 mac staleAfter 30 秒）。</summary>
    public const long StaleAfterMs = 30_000;

    /// <summary>启动器里的一行和它指回的菜单项、路径各段的搜索名。</summary>
    public sealed record Row(LauncherItem Item, MenuShortcut Shortcut, IReadOnlyList<string> PathNames);

    /// <summary>读到的菜单 → 一项一行。</summary>
    public static List<Row> Rows(IReadOnlyList<MenuShortcut> shortcuts, string appName, string? appPath)
    {
        var cache = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        List<string> Names(string segment)
        {
            if (!cache.TryGetValue(segment, out var names))
            {
                names = new List<string> { LauncherMatch.Fold(segment) };
                if (Pinyin.For(segment) is { } pinyin)
                {
                    names.Add(pinyin.Full);
                }

                names = names.Where(name => name.Length > 0).ToList();
                cache[segment] = names;
            }

            return names;
        }

        var rows = new List<Row>(shortcuts.Count);
        foreach (var shortcut in shortcuts)
        {
            var path = string.Join(" › ", new[] { appName, shortcut.Menu }.Concat(shortcut.Path).Where(part => part.Length > 0));
            var names = new List<string> { LauncherMatch.Fold(shortcut.Title) };
            var initials = new List<string> { LauncherMatch.Initials(shortcut.Title) };
            if (Pinyin.For(shortcut.Title) is { } pinyin)
            {
                names.Add(pinyin.Full);
                initials.Add(pinyin.Initials);
            }

            var item = new LauncherItem
            {
                Kind = LauncherKind.MenuItem,
                Target = Prefix + shortcut.Id,
                Title = shortcut.Title,
                Subtitle = shortcut.Keys.Length == 0 ? path : path + " · " + shortcut.Keys,
                Names = names.Where(name => name.Length > 0).Distinct().ToList(),
                Initials = initials.Where(value => value.Length > 0).Distinct().ToList(),
                IconPath = appPath,
            };
            var pathNames = new[] { shortcut.Menu }.Concat(shortcut.Path).SelectMany(segment => Names(segment)).ToList();
            rows.Add(new Row(item, shortcut, pathNames));
        }

        return rows;
    }

    /// <summary>按查询挑出来、排好（文件头「配」）：分高的在前，同分标题短的在前，再按菜单里的先后。</summary>
    public static List<Row> Matched(IReadOnlyList<Row> rows, string query, int limit = Limit)
    {
        var tokens = LauncherMatch.Tokens(query);
        if (tokens.Length == 0)
        {
            return new List<Row>();
        }

        // 每个词折好的那份只做一遍（mac af032137：几百项每项每个词各折一次）
        var words = tokens.Select(token => (Text: token, Alone: new[] { token }, Query: new LauncherQuery(token))).ToArray();
        var scored = new List<(Row Row, double Score, int Index)>();
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            bool InPath(string token) => row.PathNames.Any(name => name.Contains(token, StringComparison.Ordinal));

            // 先粗筛（只看包含，几百项每打一个字都完整打分太慢）：每个词都在标题的名字、缩写或路径里出现过
            if (!words.All(word => LauncherMatch.MayMatch(word.Alone, row.Item) || InPath(word.Text)))
            {
                continue;
            }

            var titled = new List<string>();
            var rejected = false;
            foreach (var word in words)
            {
                if (LauncherMatch.Score(word.Query, row.Item) > 0)
                {
                    titled.Add(word.Text);
                }
                else if (!InPath(word.Text))
                {
                    rejected = true;
                    break;
                }
            }

            if (rejected || titled.Count == 0)
            {
                continue;
            }

            scored.Add((row, LauncherMatch.Score(string.Join(" ", titled), row.Item), index));
        }

        return scored
            .OrderByDescending(entry => entry.Score)
            .ThenBy(entry => entry.Row.Item.Title.Length)
            .ThenBy(entry => entry.Index)
            .Take(limit)
            .Select(entry => entry.Row)
            .ToList();
    }

    /// <summary>菜单项排进结果（文件头「排」）：head 是本地结果那一段，tail 是浏览历史、补全提示、兜底搜索那一段。</summary>
    public static List<T> Place<T>(IReadOnlyList<T> head, IReadOnlyList<T> menus, IReadOnlyList<T> tail)
        => head.Count == 0
            ? tail.Concat(menus).ToList()
            : head.Concat(menus).Concat(tail).ToList();
}
