// 设置侧栏「搜索设置」筛哪几页、停在哪一页（PLAN-v23 W4 W5，照 mac SettingsPage.matches / matching / page(for:current:)，纯函数配单测）：
// 页名或关键词包含搜的字就算对上；没添加的插件不进侧栏，但对上了它的词就算插件页对上（插件页里有它那一行，mac 插件页改版 A4；
// 原来落到通用页），落到插件页时描出那一行（HiddenMatch）。
// 停在哪：页名包含搜的字的优先（「录」停在录制、「唤醒」停在保持唤醒），一字不差的又在前（「快捷键」停在快捷键页，不停在排在前面的
// 「App 快捷键」）；否则当前页还在结果里就不动，不在就去第一个，一页都没有也不动。
// 搜索中英都认（PLAN-v37 C，mac SettingsPage.titles / searchWords，拍板 D7）：页名另有中文原文、英文、全拼（OtherTitles），
// 关键词每个都带上当前语言、中文、英文三种说法（Page 建）；英文界面里打中文、中文界面里打英文都停得到。
namespace KittyTools.Core;

/// <summary>侧栏的一页：标签、页名、关键词（顺序就是侧栏的顺序）。</summary>
public sealed record SettingsSearchPage(string Tag, string Title, IReadOnlyList<string> Keywords)
{
    /// <summary>页名的别的说法（中文原文、英文、全拼）：和 Title 一样算「页名对上」。</summary>
    public IReadOnlyList<string> OtherTitles { get; init; } = Array.Empty<string>();

    /// <summary>页名的全部说法：显示的在前。</summary>
    public IEnumerable<string> Titles => OtherTitles.Prepend(Title);
}

public static class SettingsSearch
{
    /// <summary>
    /// 侧栏一页的搜索词（PLAN-v37 C）：chinese 是页名的中文原文（页的身份），title 是显示的（英文界面里是英文）；
    /// 关键词是中文原文，每个都加上当前语言和英文的说法。
    /// </summary>
    public static SettingsSearchPage Page(string tag, string chinese, string title, IEnumerable<string> keywords)
        => new(tag, title, keywords.SelectMany(word => L10n.SearchForms(word)).Distinct().ToList())
        {
            OtherTitles = L10n.SearchForms(chinese).Append(Pinyin.For(chinese)?.Full ?? string.Empty)
                .Where(name => name.Length > 0 && name != title).Distinct().ToList(),
        };

    /// <summary>这一页对不对得上（空的、只有空白的算全对上）。</summary>
    public static bool Matches(SettingsSearchPage page, string query)
    {
        var text = query.Trim();
        return text.Length == 0 || page.Titles.Any(name => name.Contains(text, StringComparison.CurrentCultureIgnoreCase)) ||
               page.Keywords.Any(word => word.Contains(text, StringComparison.CurrentCultureIgnoreCase));
    }

    /// <summary>对上的页（侧栏列它们）：hidden（没添加的插件）不列，但对上了它就算插件页对上（mac SettingsPage.matching）。</summary>
    /// <remarks>ponytail: hidden 里也有这台电脑上用不了的插件（没盖子时的睡眠关蓝牙），搜它也落到插件页、那里没有它那一行；mac 不算这种。</remarks>
    public static List<string> Matching(IReadOnlyList<SettingsSearchPage> pages, string query, IReadOnlySet<string> hidden)
    {
        var wantsPlugins = pages.Any(page => hidden.Contains(page.Tag) && Matches(page, query));
        return pages
            .Where(page => !hidden.Contains(page.Tag) && (Matches(page, query) || page.Tag == "plugins" && wantsPlugins))
            .Select(page => page.Tag)
            .ToList();
    }

    /// <summary>
    /// 搜索落到插件页时描出哪一行（mac hiddenPlugin）：对上了的第一个没添加的插件（按页的先后）；搜的是插件页自己的词（插件、添加……）时不描。
    /// </summary>
    public static string? HiddenMatch(IReadOnlyList<SettingsSearchPage> pages, string query, IReadOnlySet<string> hidden)
    {
        var text = query.Trim();
        if (text.Length == 0 || (pages.FirstOrDefault(page => page.Tag == "plugins") is { } own && Matches(own, text)))
        {
            return null;
        }

        return pages.FirstOrDefault(page => hidden.Contains(page.Tag) && Matches(page, text))?.Tag;
    }

    /// <summary>
    /// 搜了 query 之后在那一页上落到哪一行（PLAN-v26 G1，同 mac 0.10.1 f0668a2a）：标题里有这个字的第一行，没有就说明里有的第一行；
    /// 都没有（只是页的关键词对上了）是 null，停在页顶。
    /// </summary>
    public static int? RowFor(IReadOnlyList<(string Title, string Detail)> rows, string query)
    {
        var text = query.Trim();
        if (text.Length == 0)
        {
            return null;
        }

        for (var pass = 0; pass < 2; pass++)
        {
            for (var index = 0; index < rows.Count; index++)
            {
                if ((pass == 0 ? rows[index].Title : rows[index].Detail).Contains(text, StringComparison.CurrentCultureIgnoreCase))
                {
                    return index;
                }
            }
        }

        return null;
    }

    /// <summary>搜了 query 之后停在哪一页。</summary>
    public static string PageFor(IReadOnlyList<SettingsSearchPage> pages, string query, string current, IReadOnlySet<string> hidden)
    {
        var text = query.Trim();
        var matches = Matching(pages, text, hidden);
        if (text.Length > 0)
        {
            var listed = pages.Where(page => matches.Contains(page.Tag)).ToList();
            var named = listed.FirstOrDefault(page => page.Titles.Any(name => name.Equals(text, StringComparison.CurrentCultureIgnoreCase)))
                ?? listed.FirstOrDefault(page => page.Titles.Any(name => name.Contains(text, StringComparison.CurrentCultureIgnoreCase)));
            if (named is not null)
            {
                return named.Tag;
            }
        }

        return matches.Contains(current) ? current : matches.FirstOrDefault() ?? current;
    }
}
