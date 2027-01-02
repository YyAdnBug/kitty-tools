// 设置项登记表（PLAN-v28 X3，照 mac Settings/SettingsIndex.swift，纯数据 + 匹配、排序的纯函数配单测）：设置里的每一行登记一项——
// 在哪一页、在页里哪儿（外面 / 推进去的子页 / 「高级」）、标题（和页面上那一行同一个字）、额外的搜索词、读写哪些设置（App 的 Settings 属性名）。
// - 侧栏搜索时最上面一组「设置项（N）」列对上的行（Matching），选一项就打开那一页 / 子页 / 高级、滚到那一行、描两秒强调色；
//   剪贴板面板、翻译浮窗这些地方的「设置…」也经它直达那一行。
// - 子页和「高级」最后一行的「恢复默认」只管登记在那里的设置（ResetKeys）；会当场删数据的上限和功能开关不管。
// - 视图上每一行调 Anchor("<id>", …)；单测读 App 的源码，查每一项都挂了、只挂了一次（SettingsIndexTests）。
// - 启动器里也搜得到（PLAN-v41 R209，mac 036e71c2 可发现性 S3）：两个字起、最多 3 行，排在全部结果最后（LauncherRows），Enter 落到那一行。
// - 搜索在原来三档后面多两档（PLAN-v41 R209，mac f0c40a27 S2）：照启动器的匹配（几个词、拼音、首字母、中文界面里打英文），
//   和不打空格的中文按顺序出现在标题里（「菜单图标」→「在菜单栏显示图标」）。
// - 启动器里每打一个字都把整张表扫一遍（PLAN-v49 L3，mac c0771178 af032137）：标题、搜索词的几种说法折叠好存着（Forms），
//   各档都直接比折过的；开机闲下来在后台先算好（Prepare），第一次打字不等。
// 新加一行设置：这里加一项、那一行挂上锚。
namespace KittyTools.Core;

/// <summary>
/// 设置里的一行。Sub：null = 页面上；"advanced" = 那一页的「高级」；别的 = 那一页推进去的子页（SettingsIndex.Subpages 里的名字）。
/// Keys：这一行读写的设置（App Settings 的属性名），只给恢复默认用；按钮、状态行和用户自己攒的列表空着。
/// </summary>
public sealed record SettingsItem(string Id, string Page, string? Sub, string Title, IReadOnlyList<string> Keywords, IReadOnlyList<string> Keys);

/// <summary>推进去的子页：所在页、名字（窗口里认它）、标题。</summary>
public sealed record SettingsSubpage(string Page, string Name, string Title);

public static class SettingsIndex
{
    public const string Advanced = "advanced";

    /// <summary>侧栏「设置项」那一组最多列几条。</summary>
    public const int ResultLimit = 12;

    /// <summary>页名（侧栏的那几个字）。</summary>
    public static readonly IReadOnlyDictionary<string, string> PageTitles = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["general"] = "通用",
        ["clipboard"] = "剪贴板",
        ["snippets"] = "片段",
        ["launcher"] = "启动器",
        ["translate"] = "翻译",
        ["screenshot"] = "截图",
        ["record"] = "录制",
        ["notes"] = "便签",
        ["reminders"] = "提醒",
        ["statusScreen"] = "状态屏",
        ["keepAwake"] = "保持唤醒",
        ["appShortcuts"] = "App 快捷键",
        ["hotkeys"] = "快捷键",
        ["about"] = "关于",
        ["plugins"] = "插件",
        // PLAN-v31 插件
        ["bluetoothSnooze"] = "睡眠关蓝牙",
        ["smoothScroll"] = "平滑滚动",
        // PLAN-v33 插件
        ["finderMenu"] = "资源管理器右键",
        // PLAN-v55 插件
        ["windowSwitcher"] = "窗口切换器",
        ["windowLayout"] = "窗口布局",
        // PLAN-v61 插件
        ["island"] = "刘海岛",
    };

    /// <summary>
    /// 推进去的子页（「高级」另算，见 <see cref="Advanced"/>）。功能、插件、应用、网页搜索、命令和别名、怎么写脚本是原来就有的；
    /// 同步、备份与导出导入、截图历史、查词与朗读、翻译历史、屏幕边缘是 PLAN-v28 X2 新的；框选与截取、翻译服务是 PLAN-v53 新的（mac 2026-12-16）。
    /// </summary>
    public static readonly IReadOnlyList<SettingsSubpage> Subpages = new[]
    {
        new SettingsSubpage("general", "features", "功能"),
        // PLAN-v44 复查（mac SettingsSubpage.generalPermissions）：Windows 只有麦克风一行
        new SettingsSubpage("general", "permissions", "权限"),
        new SettingsSubpage("general", "sync", "同步"),
        new SettingsSubpage("general", "backup", "备份与导出导入"),
        new SettingsSubpage("screenshot", "capture", "框选与截取"),
        new SettingsSubpage("screenshot", "history", "截图历史"),
        new SettingsSubpage("translate", "services", "翻译服务"),
        new SettingsSubpage("translate", "lookup", "查词与朗读"),
        new SettingsSubpage("translate", "history", "翻译历史"),
        new SettingsSubpage("launcher", "apps", "应用"),
        new SettingsSubpage("launcher", "web", "网页搜索与快捷链接"),
        new SettingsSubpage("launcher", "scripts", "脚本命令"),
        new SettingsSubpage("launcher", "script-guide", "怎么写脚本"),
        new SettingsSubpage("launcher", "commands", "命令和别名"),
        // PLAN-v49（mac SettingsSubpage.launcherFileScope，issue #107）
        new SettingsSubpage("launcher", "fileScope", "搜索范围"),
        new SettingsSubpage("notes", "deck", "屏幕边缘"),
        // PLAN-v29 M1；PLAN-v54 起同 mac「菜单栏」那一页：上面是托盘图标的样子和左键点它做什么，下面是主界面怎么排（原来叫「主界面」）
        new SettingsSubpage("general", "home", "托盘"),
        // PLAN-v45（mac ExternalNoticesPage：通用「提示」最下面推进去）
        new SettingsSubpage("general", "external", "其他 App 发来的提示"),
        // PLAN-v51（mac SettingsSubpage.screenshotUpload：截图页「截图历史」下面推进去）
        new SettingsSubpage("screenshot", "upload", "上传"),
        // PLAN-v33（mac CompressSkipPage：从「压缩和解压」推进去）
        new SettingsSubpage("finderMenu", "skip", "压缩时跳过"),
        // PLAN-v69（mac FinderScriptsPage：从「自己的脚本」下面「管理脚本 ›」推进去）
        new SettingsSubpage("finderMenu", "scripts", "自己的脚本"),
        // PLAN-v55（mac SettingsSubpage.dockPreviewSwitcher）
        new SettingsSubpage("windowSwitcher", "windows", "外观与窗口"),
        // PLAN-v61（mac SettingsSubpage.islandActions）
        new SettingsSubpage("island", "actions", "快捷动作"),
        // mac SettingsSubpage.islandMedia
        new SettingsSubpage("island", "media", "正在播放"),
    };

    /// <summary>子页的上一层（怎么写脚本 → 脚本命令；别的都回到页本身 = null）。</summary>
    public static string? Parent(string page, string sub) => (page, sub) switch
    {
        ("launcher", "script-guide") => "scripts",
        _ => null,
    };

    public static SettingsSubpage? Subpage(string page, string sub)
        => Subpages.FirstOrDefault(subpage => subpage.Page == page && subpage.Name == sub);

    /// <summary>恢复默认不碰的上限：改回默认可能当场删掉历史（它们改小时自己会先问，撤销也回不来）。</summary>
    public static readonly IReadOnlySet<string> Limits = new HashSet<string>(StringComparer.Ordinal)
    {
        "ClipboardRetentionDays", "ClipboardImageBudgetMB", "ShotHistoryDays", "ShotHistoryMegabytes", "TranslateHistoryLimit",
    };

    /// <summary>
    /// 删掉了的选项（PLAN-v53，mac 界面做减法 D1 的 SettingsItem.retired，用户「全部按建议删」）：没改过的人页面上、搜索里都没有这一行，效果就是默认值；
    /// 改过的人照旧看得到、改得了，改回默认以后换页回来、关掉设置窗再打开才没有（App 的 SettingsWindow.RetiredRow）。设置的键、导出、同步、恢复默认都照常。
    /// 名单只有这一份：页面、侧栏搜索、启动器搜设置都看它。以后再删选项加在这里、那一行改用 RetiredRow 建，别直接删键（改过的人会被悄悄改掉）。
    /// mac 的 30 项里 Windows 有的是这几项（别的是刘海、菜单栏收纳、快捷指令的，Windows 没有那几样）。
    /// </summary>
    public static readonly IReadOnlySet<string> Retired = new HashSet<string>(StringComparer.Ordinal)
    {
        // 刘海岛（mac islandMediaColor、islandHoverDelay）
        "island.mediaColor", "island.hoverDelay",
        "translate.historyLimit", "notes.deckPreview", "statusScreen.animations", "statusScreen.exitHint",
        // PLAN-v73（mac 3f5dfef9，用户「默认开启、开关没有必要」）：挤压弹开、截图翻译盖回原图、识字、叫出晾衣绳前停多久
        "general.squeeze", "translate.overlay", "screenshot.picksText", "screenshot.clotheslineDelay",
    };

    /// <summary>列不列这一行：删掉了的只在改过时列。changed：这一项设置和默认值不一样（App 那边读）。</summary>
    public static bool IsListed(SettingsItem item, Func<string, bool> changed)
        => !Retired.Contains(item.Id) || item.Keys.Any(changed);

    /// <summary>
    /// 标题用显式键的行（同一个中文、英文不一样，mac 的显式键）：设置项 id → 字串 id。「语言」这一行是 Language，翻译页那一组「语言」是 Languages。
    /// </summary>
    private static readonly Dictionary<string, string> TitleIds = new(StringComparer.Ordinal)
    {
        ["general.language"] = "general.language",
    };

    /// <summary>
    /// 英文搜索词的字串 id（mac 的 search.&lt;id&gt;，导进 L10nTable.Mac 的那一份）和 Windows 的设置项 id 不一样的几行：
    /// 片段那两行 mac 还用剪贴板时的键、「应用」是 mac 的应用别名、屏幕边缘那个总开关。别的都是 search. + id（Windows 独有的几行写在 L10nTable.Settings）。
    /// </summary>
    private static readonly Dictionary<string, string> SearchIds = new(StringComparer.Ordinal)
    {
        ["snippets.expand"] = "search.clipboard.snippetExpand",
        ["snippets.excluded"] = "search.clipboard.snippetExcluded",
        ["launcher.apps"] = "search.launcher.appAliases",
        ["notes.deckEnabled"] = "search.notes.deck",
        // Windows 原来登记成 finderMenu.skip（PLAN-v44 复查起同 mac 叫 compressSkip），英文词还在那个键上
        ["finderMenu.compressSkip"] = "search.finderMenu.skip",
        // 窗口切换器（PLAN-v55）：mac 归「程序坞预览」的「切换窗口」那一组
        ["windowSwitcher.look"] = "search.dockPreview.switcherLook",
        ["windowSwitcher.merges"] = "search.dockPreview.switcherMerges",
        ["windowSwitcher.size"] = "search.dockPreview.switcherSize",
        ["windowSwitcher.screen"] = "search.dockPreview.switcherScreen",
        ["windowSwitcher.preview"] = "search.dockPreview.switcherPreview",
        ["windowSwitcher.release"] = "search.dockPreview.switcherRelease",
        ["windowSwitcher.order"] = "search.dockPreview.switcherOrder",
        ["windowSwitcher.screens"] = "search.dockPreview.switcherScreens",
        ["windowSwitcher.excluded"] = "search.dockPreview.switcherExcluded",
    };

    /// <summary>登记的全部行（顺序 = 页面上的先后；搜索同一档里按它排）。</summary>
    public static readonly IReadOnlyList<SettingsItem> Items = Build();

    private static readonly Dictionary<string, SettingsItem> ById = Items.ToDictionary(item => item.Id, StringComparer.Ordinal);

    /// <summary>每项认的词算一次就够（每打一个字都要扫一遍全部）。</summary>
    private static readonly Dictionary<string, List<string>> WordsById = Items.ToDictionary(item => item.Id, item => ComputeWords(item).ToList(), StringComparer.Ordinal);

    /// <summary>每项的英文搜索词（mac search.&lt;id&gt; 那一串，逗号隔开）：不经 SearchForms 再查一遍表。</summary>
    private static readonly Dictionary<string, List<string>> EnglishById = Items.ToDictionary(item => item.Id, item => ComputeEnglish(item).ToList(), StringComparer.Ordinal);

    // 删掉了的选项不进页的词：没改过的人搜它的叫法，不会被带到一个找不到那一行的页（改过的由 Matching 列出来，那一页照样在侧栏里）
    private static readonly Dictionary<string, List<string>> PageWordsById = Items
        .Where(item => !Retired.Contains(item.Id))
        .GroupBy(item => item.Page)
        .ToDictionary(group => group.Key, group => group.SelectMany(item => WordsById[item.Id].Prepend(item.Title).Concat(EnglishById[item.Id])).Distinct().ToList(), StringComparer.Ordinal);

    public static SettingsItem? Find(string id) => ById.GetValueOrDefault(id);

    /// <summary>一行的标题（显示用，跟着界面语言）：登记表里存的是中文原文，用显式键的那几行按键取（TitleIds）。</summary>
    public static string DisplayTitle(SettingsItem item)
        => TitleIds.TryGetValue(item.Id, out var key) ? L10n.Id(key, item.Title) : T(item.Title);

    /// <summary>侧栏结果第二行写的位置：外面的只写页名；子页「截图 › 截图历史」；高级「剪贴板 · 高级」。</summary>
    public static string Location(SettingsItem item) => Location(item.Page, item.Sub);

    public static string Location(string page, string? sub)
    {
        var title = PageTitle(page);
        if (sub is null)
        {
            return title;
        }

        return sub == Advanced ? T("{0} · 高级", title) : $"{title} › {SubpageTitle(page, sub)}";
    }

    /// <summary>
    /// 页名（显示用，跟着界面语言；PLAN-v37）：PageTitles 里存的中文是页的身份（搜索、新功能标记按它认），显示时才翻。
    /// 「片段」这一页用 mac 的显式键 settings.page.snippets（Snippets；种类「片段」是单数 Snippet）。
    /// </summary>
    public static string PageTitle(string page)
    {
        var title = PageTitles.GetValueOrDefault(page, page);
        return page == "snippets" ? L10n.Id("settings.page.snippets", title) : T(title);
    }

    /// <summary>子页名（显示用）：「高级」和登记过的子页。</summary>
    public static string SubpageTitle(string page, string sub)
        => sub == Advanced ? T("高级")
            // 启动器 › 应用（别名、文件夹、隐藏的都在这一页）：英文要复数，「应用」单独一个字在 mac 表里是 App（复查启动器 5）
            : page == "launcher" && sub == "apps" ? L10n.Id("settings.subpage.launcherApps", "应用")
            : T(Subpage(page, sub)?.Title ?? sub);

    /// <summary>某一处（页面上 / 子页 / 高级）登记的行。</summary>
    public static IEnumerable<SettingsItem> In(string page, string? sub)
        => Items.Where(item => item.Page == page && item.Sub == sub);

    /// <summary>这一页有没有「高级」。</summary>
    public static bool HasAdvanced(string page) => Items.Any(item => item.Page == page && item.Sub == Advanced);

    /// <summary>
    /// 这一处的「恢复默认」管哪些设置：登记在这里的行读写的（按登记的先后、去重），去掉会删数据的上限和功能开关（feature.*）。
    /// 哪些能写回默认（这台电脑自己的面板大小、文件夹这些没有默认值）由 App 那边再筛。
    /// </summary>
    public static List<string> ResetKeys(string page, string? sub)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        return In(page, sub)
            .SelectMany(item => item.Keys)
            .Where(key => !Limits.Contains(key) && !key.StartsWith("feature.", StringComparison.Ordinal) && seen.Add(key))
            .ToList();
    }

    /// <summary>
    /// 对上了哪一档（越小越靠前）：0 标题以它开头、1 标题里有、2 只有搜索词里有；后两档是 mac 可发现性 S2 放宽的、排在最后：
    /// 3 照启动器的匹配（空格隔开的几个词各自对上、拼音、首字母、中文界面里打英文），4 不打空格的中文按顺序出现在标题里；null 没对上。
    /// 子页的名字算在这个子页第一行的搜索词里（搜「截图历史」落进那个子页）。
    /// 搜索中英都认（PLAN-v37 C，mac SettingsItem.titles）：标题、搜索词都拿当前语言、中文原文、英文三种说法去对；
    /// 搜索词另加 mac 那一串英文（EnglishWords，PLAN-v44 复查：中文词逐个查表几乎都查不到，Theme、Startup、lock 这些原来搜不到）。
    /// </summary>
    public static int? Rank(SettingsItem item, string query) => Rank(item, new LauncherQuery(query));

    /// <summary>同上，查询已经折好（对着整张表扫时用这个）。</summary>
    private static int? Rank(SettingsItem item, LauncherQuery query)
    {
        var text = query.Whole;
        if (text.Length == 0)
        {
            return null;
        }

        var forms = FormsOf(item);
        if (forms.Titles.Any(title => title.StartsWith(text, StringComparison.Ordinal)))
        {
            return 0;
        }

        if (forms.Titles.Any(title => title.Contains(text, StringComparison.Ordinal)))
        {
            return 1;
        }

        if (forms.Words.Any(word => word.Contains(text, StringComparison.Ordinal)))
        {
            return 2;
        }

        if (Loosely(forms.Probe, query))
        {
            return 3;
        }

        return InOrder(text, forms.Titles) ? 4 : null;
    }

    /// <summary>
    /// 一行折叠好、存着的几样（mac SettingsItem.prepared）：标题的几种说法（当前语言、中文、英文）、搜索词的几种说法（两种语言 + mac 那一串英文）、
    /// 第 3 档拿来比的（同启动器 LauncherMatch.SearchTerms：再加上全拼和首字母）。
    /// </summary>
    private sealed record Forms(string[] Titles, string[] Words, LauncherItem Probe);

    /// <summary>界面语言要重新打开才换，每项按语言各算一次（单测里会切英文）；启动器在后台线程也会搜，用并发字典。</summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(bool English, string Id), Forms> Prepared = new();

    private static Forms FormsOf(SettingsItem item)
        => Prepared.GetOrAdd((L10n.IsEnglish, item.Id), _ =>
        {
            var words = Words(item).SelectMany(word => L10n.SearchForms(word)).Concat(EnglishWords(item)).Distinct().ToList();
            var (names, initials) = LauncherMatch.SearchTerms(
                T(item.Title), item.Title, L10n.Has(item.Title) ? L10n.InEnglish(item.Title) : null, words);
            return new Forms(
                L10n.SearchForms(item.Title, TitleIds.GetValueOrDefault(item.Id)).Select(LauncherMatch.Fold).Distinct().ToArray(),
                words.Select(LauncherMatch.Fold).Distinct().ToArray(),
                new LauncherItem { Names = names, Initials = initials });
        });

    /// <summary>
    /// 开机闲下来在后台把整张表折一遍（mac prepareSearch）：折叠、拼音、中英两份加起来几十毫秒，第一次在启动器里打够两个字时不该等它。
    /// </summary>
    public static void Prepare()
    {
        foreach (var item in Items)
        {
            FormsOf(item);
        }
    }

    /// <summary>这一行的英文搜索词（mac 的 search.&lt;id&gt;，英文界面、中文界面都认，同 mac 英文界面里两份词都在）。</summary>
    public static IReadOnlyList<string> EnglishWords(SettingsItem item)
        => EnglishById.TryGetValue(item.Id, out var words) ? words : ComputeEnglish(item).ToList();

    private static IEnumerable<string> ComputeEnglish(SettingsItem item)
    {
        var key = SearchIds.GetValueOrDefault(item.Id) ?? "search." + item.Id;
        return L10n.Has(key)
            ? L10n.InEnglish(key).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : Enumerable.Empty<string>();
    }

    /// <summary>
    /// 第 3 档：启动器的打分。只是某个名字中间夹着它（40 分）的，要带汉字或者至少 4 个字母才算——拼音是连写的全拼，「ai」「an」「ji」
    /// 这种两三个字母夹在几十行的拼音中间，侧栏会列出几乎所有页（mac 评审实测「an」多 163 行）；拼音开头、词的开头、首字母（≥ 50 分）照算。
    /// </summary>
    private static bool Loosely(LauncherItem probe, LauncherQuery query)
    {
        if (!LauncherMatch.IsLongEnough(query.Whole))
        {
            return false;
        }

        var score = LauncherMatch.Score(query, probe);
        return score >= 50 ||
               (score > 0 && (query.Whole.Any(Pinyin.IsHan) || query.Whole.Count(character => !char.IsWhiteSpace(character)) >= 4));
    }

    /// <summary>
    /// 中文的字按顺序出现在某个标题里，中间能隔着别的字（「菜单图标」→「在菜单栏显示图标」）：用户照自己的说法打、不打空格。
    /// 3 个字起，一两个字按顺序认会搜出一大片；不带汉字的不认（英文交给拼音和首字母那一档）；夹着英文的不分大小写。
    /// </summary>
    public static bool AppearsInOrder(string query, IEnumerable<string> titles)
        => InOrder(LauncherMatch.Fold(query), titles.Select(LauncherMatch.Fold));

    /// <summary>同上，两边都折过。</summary>
    private static bool InOrder(string query, IEnumerable<string> titles)
    {
        if (!query.Any(Pinyin.IsHan))
        {
            return false;
        }

        var wanted = query.Where(character => !char.IsWhiteSpace(character)).ToArray();
        if (wanted.Length < 3)
        {
            return false;
        }

        foreach (var title in titles)
        {
            var next = 0;
            foreach (var character in title)
            {
                if (character == wanted[next] && ++next == wanted.Length)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>启动器里设置项那一行的目标前缀（接登记表的 id，mac settingPrefix）。</summary>
    public const string LauncherPrefix = "setting-";

    /// <summary>
    /// 启动器里对得上的设置项（PLAN-v41 R209，mac LauncherModel.settingRows）：和侧栏搜索同一个 Matching，两个字起（一个字对上的设置一大片）、
    /// 最多 3 行；pages 是侧栏此刻有的页（没添加的插件的页不在里面：它们有「添加…插件」那一行）。副标题写在哪（设置 › 翻译 · 高级），
    /// 行尾「设置」；没写「开着 / 关着」（截图翻译那两项选单存的也是开关，写「关着」会读成截图翻译关着，同 mac）。
    /// </summary>
    public static List<LauncherItem> LauncherRows(string typed, IReadOnlyList<string> pages, Func<SettingsItem, bool>? shown = null)
    {
        var text = typed.Trim();
        if (text.Length < 2)
        {
            return new List<LauncherItem>();
        }

        return Matching(text, pages, shown, limit: 3)
            .Select(item => new LauncherItem
            {
                Kind = LauncherKind.Prompt,
                Target = LauncherPrefix + item.Id,
                Title = T(item.Title),
                Subtitle = T("设置 › {0}", Location(item)),
                Note = L10n.Id("launcher.kind.settings", "设置"),
            })
            .ToList();
    }

    /// <summary>启动器那一行落到登记表的哪一项；不是设置项那一行是 null。</summary>
    public static SettingsItem? FromLauncher(string target)
        => target.StartsWith(LauncherPrefix, StringComparison.Ordinal) ? Find(target[LauncherPrefix.Length..]) : null;

    /// <summary>这一行认的搜索词（登记的 + 它是子页第一行时子页的名字、「高级」第一行时「高级」）。</summary>
    public static IReadOnlyList<string> Words(SettingsItem item)
        => WordsById.TryGetValue(item.Id, out var words) ? words : ComputeWords(item).ToList();

    private static IEnumerable<string> ComputeWords(SettingsItem item)
    {
        foreach (var word in item.Keywords)
        {
            yield return word;
        }

        if (item.Sub is { } sub && sub != Advanced && Items.First(other => other.Page == item.Page && other.Sub == sub) == item &&
            Subpage(item.Page, sub) is { } subpage)
        {
            yield return subpage.Title;
        }

        if (item.Sub == Advanced && Items.First(other => other.Page == item.Page && other.Sub == Advanced) == item)
        {
            yield return "高级";
        }
    }

    /// <summary>
    /// 搜索对上的行（侧栏最上面那一组）：标题打头的 &gt; 标题里有的 &gt; 只有搜索词里有的，同一档按侧栏的页序、页里按登记的先后。
    /// pages：侧栏此刻有的页（按侧栏顺序；没添加的插件、关着时也照列）；不在里面的页的行不列。shown：这台电脑上此刻有没有这一行（多屏才有的那种）。
    /// </summary>
    public static List<SettingsItem> Matching(string query, IReadOnlyList<string> pages, Func<SettingsItem, bool>? shown = null, int limit = ResultLimit)
    {
        var text = new LauncherQuery(query);
        if (text.Whole.Length == 0)
        {
            return new List<SettingsItem>();
        }

        return Items
            .Select((item, index) => (Item: item, Index: index, Page: IndexOf(pages, item.Page), Rank: Rank(item, text)))
            .Where(hit => hit.Rank is not null && hit.Page >= 0 && (shown?.Invoke(hit.Item) ?? true))
            .OrderBy(hit => hit.Rank)
            .ThenBy(hit => hit.Page)
            .ThenBy(hit => hit.Index)
            .Take(limit)
            .Select(hit => hit.Item)
            .ToList();
    }

    /// <summary>某一页的行认的全部字（侧栏筛页时并进页的关键词：页的词对上、或者这页的任一行对上都算这一页）。</summary>
    public static IReadOnlyList<string> PageWords(string page)
        => PageWordsById.TryGetValue(page, out var words) ? words : Array.Empty<string>();

    private static int IndexOf(IReadOnlyList<string> pages, string page)
    {
        for (var index = 0; index < pages.Count; index++)
        {
            if (pages[index] == page)
            {
                return index;
            }
        }

        return -1;
    }

    // ponytail: 一项一行排成表，好对着页面看；行多了再按页拆成几个文件。
    private static List<SettingsItem> Build()
    {
        var items = new List<SettingsItem>();

        void Row(string id, string? sub, string title, string keywords = "", params string[] keys)
        {
            var page = id[..id.IndexOf('.')];
            var words = keywords.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            items.Add(new SettingsItem(id, page, sub, title, words, keys));
        }

        const string A = Advanced;

        // 通用
        Row("general.features", null, "功能", "模块,关闭,停用,启用,不用");
        Row("general.plugins", null, "插件", "扩展,添加,全部插件");
        // 界面语言（PLAN-v37 A，id 和搜索词同 mac）：不登记设置键（这台电脑自己的，不归「恢复默认」管）
        Row("general.language", null, "语言", "英文,中文,English,界面语言");
        Row("general.appearance", null, "外观", "浅色,深色,暗黑,主题,跟随系统", "Theme");
        Row("general.accent", null, "强调色", "主题色,颜色", "Accent");
        Row("general.login", null, "登录时自动打开", "开机,登录,自启,启动,登录项");
        // 「提示」一组（PLAN-v29 G1，mac a200851e）：id 同 mac。「提示显示在」（general.notice）2026-12-30 删了，它的搜索词并到停多久这一行
        // 「关闭刘海 / 关掉刘海」（PLAN-v41 复查 A10，mac f0c40a27 加在刘海岛页）：Windows 没有刘海岛页，对应的是顶部胶囊那几个开关
        Row("general.noticeLength", null, "提示停多久", "提示,轻提示,停留,多久,通知,灵动岛,刘海,顶部,Toasts,Notifications", "NoticeLength");
        Row("general.hidesInFullScreen", null, "全屏时藏起来", "全屏,提示,游戏,视频", "NoticeHidesInFullScreen");
        Row("general.hidesFromCapture", null, "截图、录屏时藏起来", "截图,录屏,提示,共享屏幕", "NoticeHidesFromCapture");
        // 其他 App 发来的提示（PLAN-v45，id 和搜索词同 mac；设置是这台电脑自己的，不登记设置键）
        Row("general.externalNotices", "external", "接收其他 App 发来的提示", "外部推送,推送,通知,脚本,AI,命令行,kittytools,网址,url scheme,钩子,hooks");
        Row("general.externalSound", "external", "提示音", "声音,铃声,sound,外部推送");
        Row("general.externalFormat", "external", "怎么发", "网址,格式,例子,notify,activity,url scheme,start,PowerShell,Claude Code,Codex,hooks,脚本,命令行,进度,实时活动,按钮,等待,问我,确认,批准");
        // 权限（PLAN-v44 复查，mac GeneralPermissionsPage）：推进去的子页，Windows 只有麦克风这一行
        Row("general.microphone", "permissions", "麦克风", "权限,授权,隐私");
        Row("general.sync", "sync", "在几台电脑之间同步", "OneDrive,云盘,WebDAV,服务器,多台,几台,另一台,同步文件夹");
        Row("general.syncSettings", "sync", "设置与快捷键", "同步设置,同步快捷键");
        Row("general.syncPeers", "sync", "其他电脑", "同步,另一台,电脑");
        Row("general.transfer", "backup", "设置与数据", "导出,导入,迁移,换电脑,配置");
        Row("general.backup", "backup", "每天自动备份", "备份");
        Row("general.restore", "backup", "已有的备份", "从备份恢复,恢复");
        Row("general.mirror", "backup", "另存一份到", "备份,文件夹,云盘,OneDrive");
        Row("general.uninstall", null, "从这台电脑移除 Kitty Tools", "卸载,移除,删除");
        Row("general.squeeze", A, "呼出面板时挤压弹开", "挤压,弹开,动画,动效", "PanelSqueezeEntrance");
        Row("general.haptics", A, "触控板触感", "触感,震动,吸附,对齐", "Haptics");
        Row("general.dataFolder", A, "数据目录", "数据,资源管理器,文件夹,目录");
        // 托盘图标和主界面（PLAN-v29 M1 M2、PLAN-v54，mac 设置 › 通用 › 菜单栏）。「一键关闭」「左键菜单」是用户的原话（mac 2026-12-19）
        Row("general.iconStyle", "home", "图标样式", "托盘图标,任务栏图标,彩色,单色,灰色,黑白,剪影,图标颜色", "StatusItemStyle");
        Row("general.homeClick", "home", "左键点图标", "主界面,左键,左键菜单,弹出菜单,托盘图标,点图标,关闭主界面,不要主界面,一键关闭,空面板", "HomeOnLeftClick");
        Row("general.homeGrouped", "home", "按功能分组", "主界面,分组,分节", "HomeGrouped");
        // 放上来的启动器命令（HomeCommands）是用户攒的：不登记它，恢复默认只管顺序和隐藏、不拿掉它们（PLAN-v45 R247，mac 5e563b04 第七轮体检 U2）
        Row("general.homeTiles", "home", "主界面里的格子", "主界面,隐藏,排序,顺序,左键,托盘,命令,端口,IP", "HomeOrder", "HomeHidden");

        // 剪贴板（先后 = 页面上的先后：第一组、历史、粘贴、隐私、不记录的程序；搜索同一档里按它排）
        // issue #66，Windows 独有，在第一组「快捷键 ›」下面；这台电脑自己的设置，不登记键（不跟着恢复默认，外面的行本来也没有恢复默认）
        Row("clipboard.winV", null, "用 Win+V 打开剪贴板", "Win+V,系统剪贴板,剪贴板历史,快捷键,接管,替代");
        // PLAN-v39（mac clipboard.style，issue #88）：第一组面板位置上面那一行
        Row("clipboard.style", null, "面板样式", "样式,卡片,横排,底部,列表,面板样式,一屏显示更多", "ClipboardStyle");
        Row("clipboard.panelPosition", null, "面板位置", "位置,跟随鼠标,上次位置,屏幕上方", "ClipboardPanelPosition");
        // PLAN-v48（mac clipboard.listTabs，搜索词同 mac）：面板位置下面那一行
        Row("clipboard.listTabs", null, "搜索框右边显示收藏和收藏夹", "收藏,收藏夹,分组,标签,按钮,切换,范围,全部,片段", "ClipboardListTabs");
        // PLAN-v29 C5（mac 89a2c699）：「显示透镜」改名，「透镜」留在搜索词里
        Row("clipboard.lens", null, "选中时原地展开预览", "透镜,预览", "ClipboardShowLens");
        Row("clipboard.imageRows", null, "列表里直接显示图片", "图片,缩略图,预览,大图", "ClipboardImageRows");
        Row("clipboard.linkPreview", null, "链接显示网页标题和图片", "链接,网页,标题", "LinkPreviews");
        Row("clipboard.retention", null, "保留普通历史", "历史,天数,保留,永久", "ClipboardRetentionDays");
        Row("clipboard.imageBudget", null, "图片最多占用", "图片,占用,空间", "ClipboardImageBudgetMB");
        Row("clipboard.imageUsage", null, "图片当前占用", "占用");
        Row("clipboard.pasteOnClick", null, "单击条目直接粘贴", "单击,双击,点击,粘贴", "ClipboardPasteOnClick");
        Row("clipboard.pastePlain", null, "默认粘贴为纯文本", "纯文本,格式", "ClipboardPastePlain");
        Row("clipboard.blockSensitive", null, "不记录疑似密钥和银行卡号", "密钥,银行卡,密码,敏感,隐私", "ClipboardBlockSensitive");
        // 搜索词同 mac（照 issue 补的用户原话：定时清空、一键清空……）
        Row("clipboard.autoClear", null, "自动清空普通历史", "清空,退出,锁屏,定时清空,自动删除,清空历史", "ClipboardClearOnQuit", "ClipboardClearOnLock");
        Row("clipboard.clearNow", null, "立即清空普通历史…", "清空,清空历史,一键清空,全部删除");
        Row("clipboard.excludedApps", null, "不记录这些应用里的复制", "排除,不记录,应用,程序");
        Row("clipboard.panelSize", A, "面板大小", "宽度,行数,恢复默认大小");
        Row("clipboard.ocr", A, "识别图片中的文字，用于搜索", "识别,文字,OCR", "ClipboardImageOcr");

        // 片段（PLAN-v29 C1，mac 0.10.6 从剪贴板页挪过来，id 同 mac；键照旧）
        Row("snippets.expand", null, "打关键词展开片段", "片段,关键词,展开,自动展开,缩写,文本扩展,文字替换", "ClipboardSnippetExpand");
        // PLAN-v30 §1（mac snippets.excluded，「高级」里）：片段自己的「不展开」名单；恢复默认管它（同 mac，有「撤销」）
        Row("snippets.excluded", A, "在这些应用里不展开片段", "不展开,密码管理器,终端,排除", "ClipboardSnippetExcluded");

        // 启动器
        // 先后照页面（复查启动器 15：面板位置是页上第一行）；搜索词补齐 mac 的
        Row("launcher.panelPosition", null, "面板位置", "位置,跟随鼠标,上次位置,屏幕上方", "LauncherPanelPosition");
        Row("launcher.frequent", null, "空搜索框里列出常用", "常用,最近,使用记录,收藏", "LauncherShowsFrequent");
        Row("launcher.browsers", null, "浏览器书签与历史", "书签,浏览历史,浏览器,Edge,Chrome,Firefox,Brave,没找到书签");
        Row("launcher.fileSearch", null, "建了索引的位置", "文件,文件搜索,搜文件,找文件,open,find,空格开头,索引,Windows 搜索,默认搜文件,直接搜文件");
        Row("launcher.everything", null, "装了 Everything 并且它在运行时用它搜", "Everything,文件搜索", "LauncherUseEverything");
        // 名单是用户攒的、只留这台电脑：不登记设置键（不归「恢复默认」管）
        Row("launcher.fileScope", null, "搜索范围", "文件搜索,搜文件,范围");
        Row("launcher.fileFolders", "fileScope", "另外搜这些文件夹",
            "外接盘,移动硬盘,外置硬盘,固态硬盘,U 盘,网络盘,NAS,D 盘,自定义目录,搜索目录,搜索范围,文件搜索,搜文件");
        Row("launcher.apps", null, "应用", "别名,应用别名,便携,隐藏的应用,应用文件夹");
        Row("launcher.webSearch", null, "网页搜索与快捷链接", "搜索,引擎,搜索引擎,快捷链接,关键词,兜底");
        Row("launcher.scripts", null, "脚本命令", "脚本,AI,新建脚本,导入,工作流,workflow,自动化,Automation");
        Row("launcher.scriptsEnabled", "scripts", "启用脚本命令", "脚本,脚本命令", "LauncherScripts");
        // 脚本命令子页里的几行（复查 B9，id、标题、搜索词同 mac SettingsIndex.swift）
        Row("launcher.scriptsGuide", "scripts", "怎么写脚本", "脚本,写法,例子");
        Row("launcher.scriptsAI", "scripts", "让 AI 来写", "AI,脚本,剪贴板");
        Row("launcher.scriptsFolder", "scripts", "脚本文件夹", "脚本,新建脚本,文件夹");
        Row("launcher.scriptsOtherFolders", "scripts", "其他文件夹", "脚本,OneDrive,网盘,文件夹");
        Row("launcher.scriptsImport", "scripts", "把脚本文件拖到这里导入", "脚本,导入,拖");
        Row("launcher.commands", null, "命令和别名", "命令,别名,系统命令");
        Row("launcher.keys", null, "启动器里的按键", "按键,速查");
        Row("launcher.romanInput", A, "呼出时切到英文输入法", "英文,输入法", "LauncherRomanInput");
        Row("launcher.panelSize", A, "面板大小", "宽度,行数,恢复默认大小");
        // 标题照 mac 是那颗按钮的字（复查启动器 8）
        Row("launcher.clearUsage", A, "清空使用记录…", "使用记录,清空,常用");

        // 翻译
        Row("translate.first", null, "第一语言", "语言", "TranslateFirstLanguage");
        Row("translate.second", null, "第二语言", "语言", "TranslateSecondLanguage");
        // 整张列表在「翻译服务 ›」里（PLAN-v53，mac 2026-12-16 拍板 4）；锚点在那张列表的组标题「已添加的服务」上
        Row("translate.services", "services", "翻译服务", "服务,密钥,智谱,OpenAI,Anthropic,DeepL,Google,百度,有道,微软,火山,腾讯,哔哩哔哩,Index,阿里云,阿里翻译,机器翻译,AccessKey,AI,模型,附加参数,附加请求参数,请求参数,自定义参数,温度,temperature,top_p,max_tokens,reasoning_effort,enable_thinking,extra body");
        Row("translate.copyToTranslate", null, "复制即译", "复制,连按两下,Ctrl+C,两次复制", "CopyTranslate", "TranslateCopyTwice");
        Row("translate.autoCopy", null, "自动复制译文", "自动复制", "TranslateAutoCopy");
        Row("translate.panelPosition", null, "浮窗位置", "位置,鼠标,跟随鼠标,屏幕上方", "TranslateWindowPosition");
        // PLAN-v41 R209（mac f0c40a27 可发现性 L1）：从「高级」挪到外面「行为」，盖回那一行改成两项的选单「截图翻译」；搜索词补 issue #74 的说法
        Row("translate.overlay", null, "截图翻译",
            "截图翻译,盖回,盖回原图,原图,原图翻译,覆盖,原位,原处,贴回,就地,浮窗,在浮窗里看,截图工具栏,翻译按钮,Overlay,On the Image,In Place", "TranslateScreenshotOverlay");
        Row("translate.copyRecognized", null, "截图翻译时复制识别出的原文", "截图翻译,原文,复制原文,识别", "TranslateCopyRecognized");
        Row("translate.keys", null, "翻译浮窗里的按键", "按键,速查");
        Row("translate.wordMode", "lookup", "查单个词时大模型按词典回答（读音、词性、例句）", "查词,词典,单词,音标,例句", "TranslateWordLookup");
        Row("translate.pronunciation", "lookup", "英文单词发音", "发音,真人,真人发音,美音,英音,有道,系统声音", "TranslateWordRecording", "TranslateWordAccent");
        Row("translate.speechSpeed", "lookup", "朗读速度", "朗读,语速,慢速,速度,喇叭", "TranslateSpeechSpeed");
        Row("translate.history", "history", "记录翻译历史", "历史", "TranslateHistoryEnabled");
        Row("translate.historyLimit", "history", "历史最多保留", "历史,条数", "TranslateHistoryLimit");
        Row("translate.historyExport", "history", "导出和清空", "导出,CSV,Anki,清空,生词本,历史,清空历史");
        Row("translate.fontScale", A, "译文字号", "字号,大小", "TranslateFontScale");
        Row("translate.panelSize", A, "面板大小", "宽度,高度,恢复默认大小");
        Row("translate.removeNewlines", A, "翻译前把同一段里的换行接起来（适合 PDF 复制的文字）", "换行,PDF", "TranslateJoinLines");

        // 截图（先后 = 页面上的先后；PLAN-v53 照 mac 0.12.0 重排：框的时候看到什么、截下来的图长什么样归「框选与截取」，一年改一次的留在「高级」）
        Row("screenshot.placement", null, "截完图放哪", "缩略图,角落,晾衣绳", "ShotPlacement");
        Row("screenshot.clotheslineReveal", null, "叫出晾衣绳", "晾衣绳,屏幕顶边,悬停,触发范围,误触,热区,左边,左半边,右边,右半边,快捷键", "ClotheslineReveal");
        Row("screenshot.copyAs", null, "截图拷贝为", "拷贝,复制,文件,PNG,对拷线,远程", "ScreenshotCopyAs");
        Row("screenshot.picksText", null, "识字", "识字,选字,图上选字,提取文字,挑着拷,拷贝部分文字,OCR,识别文字", "ScreenshotPicksText");
        // 截图和录制共用一个文件夹（PLAN-v44 复查，同 mac）；这台电脑自己的路径，不登记键
        Row("screenshot.saveFolder", null, "快速保存到", "保存,存储,目录,文件夹");
        Row("screenshot.shutter", null, "截图时播放快门声", "快门,声音", "ScreenshotShutterSound");
        Row("screenshot.keys", null, "框选、标注、长截图和录屏的按键", "按键,速查");
        // 和上面那一行是同一行右边的那颗（mac 拍板 3：速查表和改键一行两个入口）
        Row("screenshot.editKeys", null, "截图里的快捷键…", "快捷键,改键,改按键");
        Row("screenshot.loupe", "capture", "框选时的放大镜", "放大镜,取色,色值", "ScreenshotLoupe");
        Row("screenshot.toolbar", "capture", "工具栏位置", "工具栏,靠右,居中,录制条", "ScreenshotToolbarAlign");
        Row("screenshot.elements", "capture", "悬停时识别", "元素,识别,悬停,窗口,网页,浏览器", "ScreenshotFindsElements", "ScreenshotFindsWebElements");
        Row("screenshot.keepsColors", "capture", "框选时保持屏幕原色", "原色,压暗,遮罩,取色", "ScreenshotKeepsColors");
        Row("screenshot.pointerScreen", "capture", "只冻结鼠标所在的屏幕", "冻结,屏幕,副屏,多屏,外接屏,显示器,视频", "CaptureFreezesPointerScreen");
        Row("screenshot.hint", "capture", "框选时显示操作提示", "提示", "ScreenshotShowsHint");
        Row("screenshot.corners", "capture", "截图圆角", "圆角,直角,四角,透明,半径", "ScreenshotCornerRadius");
        Row("screenshot.windowShadow", "capture", "窗口截图带阴影", "阴影,窗口,圆角,透明", "ScreenshotWindowShadow");
        Row("screenshot.cursor", "capture", "截图带上鼠标指针", "指针,鼠标指针,光标", "ScreenshotCursor");
        Row("screenshot.hideDesktop", "capture", "截图、录屏时隐藏桌面图标", "桌面图标,隐藏", "CaptureHideDesktopIcons");
        Row("screenshot.history", "history", "保留截图历史", "历史", "ShotHistory");
        Row("screenshot.historyDays", "history", "保留", "截图历史,天数,保留多久", "ShotHistoryDays");
        Row("screenshot.historySize", "history", "最多占用", "截图历史,占用,空间", "ShotHistoryMegabytes");
        // 打开、清空分两行登记（同 mac historyOpen / historyClear；页面上是同一行的左右两颗按钮）
        Row("screenshot.historyOpen", "history", "打开截图历史…", "截图历史,窗口,打开");
        Row("screenshot.historyClear", "history", "现在清空…", "清空,删除,截图历史,清空历史,一键清空");
        // PLAN-v51（mac dbb19d76）：前两行是这台电脑自己的状态，不登记键（不跟着恢复默认、导出、同步）
        Row("screenshot.uploadService", "upload", "传到哪", "上传,图床,链接,S3,R2,OSS,COS,七牛,MinIO,WebDAV,存储桶,Access Key,录屏上传,视频链接");
        Row("screenshot.uploadAuto", "upload", "截完自动上传", "自动上传,上传,图床,链接");
        Row("screenshot.uploadFormat", "upload", "链接拷贝成", "链接,网址,Markdown,HTML,图片链接,上传", "ShotUploadFormat");
        Row("screenshot.jpeg", A, "存成 JPG", "JPG,JPEG,格式,文件大小,压缩", "ScreenshotSavesJpeg");
        Row("screenshot.oneX", A, "高缩放的屏按 100% 大小存", "100%,一倍,1 倍,缩小,尺寸,分辨率,文件大小,高分屏", "ScreenshotSavesOneX");
        Row("screenshot.fileName", A, "截图文件名", "文件名,命名,改名,重命名,名字,日期,时间,应用名,规则,模板,前缀", "ScreenshotFileName");
        Row("screenshot.delay", A, "延时截图倒数", "延时,定时,倒数,计时器,等几秒", "ScreenshotDelay");
        Row("screenshot.clotheslineDelay", A, "叫出晾衣绳前停多久", "晾衣绳,悬停,停留,延迟,等多久", "ClotheslineRevealDelay");
        Row("screenshot.joinLines", A, "识字后把同一段里的换行接起来", "识字,换行,缩进,代码,二维码,条码", "OcrJoinLines");
        Row("screenshot.pinText", A, "钉图上的字可以直接选", "钉图,选字", "PinSelectsText");

        // 录制（先后 = 页面上的先后；id 同 mac：record.keysShown 是「显示按键时」，Windows 独有的「显示按键」开关是 record.showKeys）
        Row("record.sharpness", null, "清晰度", "分辨率,画质,文件大小", "RecordSharpness");
        Row("record.gifSize", null, "GIF 大小", "GIF,动图,清晰度,帧率,文件太大,文件大小,宽度,转成 GIF", "RecordGifSize");
        Row("record.countdown", null, "开始前倒数", "倒数", "RecordCountdown");
        Row("record.cursor", null, "显示光标", "光标,指针", "RecordCursor");
        Row("record.showKeys", null, "显示按键", "按键,胶囊", "RecordKeys");
        Row("record.keysShown", null, "显示按键时", "按键,只显示快捷键", "RecordKeysShortcutsOnly");
        Row("record.systemSound", null, "系统声音", "声音,录屏", "RecordSystemSound");
        Row("record.microphone", null, "麦克风", "录屏,声音,输入,话筒,录音", "RecordMicrophone");
        Row("record.audioSource", null, "来源", "录音,系统声音,麦克风,来源", "AudioSource");
        // 和截图的「快速保存到」是同一个（PLAN-v44 复查）；以前单独选过录屏文件夹的多一行（只在有的时候出，Find.Shown）
        Row("record.saveFolder", null, "保存到", "保存,文件夹");
        Row("record.separateFolder", null, "录屏、录音另存在", "保存,文件夹,录屏,录音");
        Row("record.microphoneDevice", null, "录哪个麦克风", "麦克风,输入,设备,录音,耳机,话筒");
        Row("record.keys", null, "录屏和录音的按键", "按键,速查");
        Row("record.frameRate", A, "帧率", "fps", "RecordFps");
        Row("record.clicks", A, "显示点按", "点按,鼠标", "RecordClicks");
        Row("record.hideDesktop", A, "截图、录屏时隐藏桌面图标", "桌面图标,隐藏", "CaptureHideDesktopIcons");
        Row("record.startsImmediately", A, "按快捷键后立即开始录音", "立即开始,控制条", "RecordInstantStart");

        // 便签
        Row("notes.fontSize", null, "正文字号", "字号,字体大小", "NotesFontSize");
        Row("notes.lineSpacing", null, "行距", "行高,间距", "NotesLineSpacing");
        Row("notes.markdown", null, "Markdown 样式", "Markdown,粗体,斜体,链接,代码块", "NotesMarkdown");
        // 行名同页上那一行「全部便签」（mac HotKeyAction.noteAll.title；按钮才是「打开全部便签…」，PLAN-v44 复查提醒便签 13）
        Row("notes.openAll", null, "全部便签", "打开全部便签,归档,最近删除");
        Row("notes.deckEnabled", "deck", "在屏幕边缘显示便签", "屏幕边缘,边缘,药丸,标签", "NotesDeckEnabled");
        Row("notes.deckEdge", "deck", "位置", "屏幕边缘,左边,右边,换边", "NotesDeckEdge");
        // 键同 mac（notesDeckDisplay）；这台电脑自己的、不同步，恢复默认读写不到它（SettingsSyncFields 没接）就不管
        Row("notes.deckDisplay", "deck", "显示器", "屏幕边缘,屏幕,主显示器,所有显示器", "NotesDeckDisplay");
        Row("notes.deckStyle", "deck", "样式", "标签,色块", "NotesDeckStyle");
        Row("notes.deckSize", "deck", "大小", "屏幕边缘,标签,药丸", "NotesDeckSize");
        Row("notes.deckSense", "deck", "感应范围", "感应,鼠标", "NotesDeckSense");
        // 「一直展开」「不显示药丸」两个开关合成的三选一（PLAN-v73，mac 3f5dfef9）：键还是原来两个
        Row("notes.deckRest", "deck", "平时显示", "药丸,不显示药丸,隐藏药丸,一直展开,常驻,不缩回去,屏幕边缘", "NotesDeckAlwaysFanned", "NotesDeckHidesPill");
        Row("notes.deckPreview", "deck", "悬停预览", "预览", "NotesDeckPreview");
        Row("notes.deckOpensOnHover", "deck", "悬停即打开", "悬停", "NotesDeckOpensOnHover");
        Row("notes.deckOverFullScreen", "deck", "盖在全屏程序上", "全屏", "NotesDeckOverFullScreen");
        Row("notes.deckNoteSize", "deck", "便签大小", "大小", "NotesDeckNoteSize");
        Row("notes.export", null, "导出为 Markdown", "导出,备份,Markdown");
        Row("notes.import", null, "从 Markdown 导入", "导入,Markdown");
        Row("notes.keys", null, "便签的按键", "按键,速查");

        // 不重排的页（PLAN-v28 §1.8）：行不挪，登记进搜索
        Row("reminders.list", null, "提醒", "定时,闹钟,倒计时,喝水,休息,每天,每周,工作日,间隔");
        Row("reminders.snooze", null, "「稍后」推多久", "稍后,推迟", "RemindersSnoozeMinutes");
        // PLAN-v45 块 7 复查（mac reminders.focus + reminders.calls 合成一行，Windows 没有专注模式；搜索词同 mac search.reminders.calls）
        Row("reminders.calls", null, "开会、通话时，到点的提醒", "开会,通话,会议,麦克风,勿扰,专注,meeting,call,microphone,do not disturb",
            "RemindersDuringFocus", "RemindersDuringCalls");
        Row("statusScreen.list", null, "状态", "告示,样式,清洁,擦屏幕,请勿触碰,马上回来");
        Row("statusScreen.entersFirst", null, "按快捷键直接进入排在最前面的状态", "进入,直接进入,预览卡片,快捷键", "StatusScreenHotKeyEntersFirst");
        Row("statusScreen.animations", null, "告示上的动画", "动画,表情,出场", "StatusScreenAnimations");
        // 提醒「图标」那一组也有这一行（同一个设置）：登记在状态屏这一处，搜到了落到这里（同 mac statusEmojiDownloads，PLAN-v45 R247 mac 5e563b04 U10）
        Row("statusScreen.emojiDownloads", null, "自动下载动画表情", "表情,下载,联网,动画,缩略图,network,thumbnail", "EmojiPackDownloads");
        Row("statusScreen.exit", null, "怎么退出", "退出,Esc");
        Row("statusScreen.exitHint", null, "有人碰键盘或鼠标时显示怎么退出", "退出,提示,Esc", "StatusScreenExitHint");
        // 行名同 mac（挂在「现在」组标题上，那一行的名字随状态换）；搜索词 mac 的两个之外留着 Windows 原来的几个说法
        Row("keepAwake.now", null, "现在", "时长,停止,awake,防息屏,防止睡眠,不睡眠,咖啡因");
        Row("keepAwake.display", null, "屏幕也不熄", "屏幕,熄屏", "KeepAwakeDisplay");
        Row("keepAwake.schedule", null, "按时段自动保持唤醒", "定时,时段,工作日,全天");
        // PLAN-v45（mac keepAwake.apps）：用户自己攒的名单，不登记键（「恢复默认」不该清掉它）
        Row("keepAwake.apps", null, "这些 App 开着时", "App,应用,程序,自动,开着,application,open,running");
        // PLAN-v56「自动停」（id 同 mac）
        Row("keepAwake.stopOnLock", null, "锁屏后停", "锁屏,离开,自动停,合盖,盒盖,合上盖子,lid closed,clamshell", "KeepAwakeStopOnLock");
        Row("keepAwake.lowBattery", null, "电量低时停", "电量,电池,节能模式,节电模式,省电,自动停", "KeepAwakeStopOnLowBattery", "KeepAwakeBatteryThreshold");
        // PLAN-v31 插件（id 同 mac SettingsIndex：bluetoothSnooze.*、smoothScroll.*）；反向、边上的滚轮、停用名单不进恢复默认（同 mac resetKeys 只管滚动模式和两条滑块）
        Row("bluetoothSnooze.lidOnly", null, "只在合上盖子时关", "合盖,盖子", "BluetoothSnoozeLidOnly");
        Row("bluetoothSnooze.reopen", null, "醒来时重新打开蓝牙", "唤醒", "BluetoothSnoozeReopen");
        Row("smoothScroll.mode", null, "滚动模式", "经典,柔和,刷新率", "SmoothScrollMode");
        Row("smoothScroll.strength", null, "平滑程度", "平滑,惯性", "SmoothScrollStrength");
        Row("smoothScroll.distance", null, "滚动距离", "速度,距离", "SmoothScrollSpeed");
        // PLAN-v56（id 同 mac；⌥ / ⌃ 在 Windows 上是 Alt / Win）
        Row("smoothScroll.acceleration", null, "快速拨时滚得更远", "加速,滚轮加速,快速滚动,连续快拨,越滚越快", "SmoothScrollAccelerates");
        Row("smoothScroll.horizontal", null, "左右滚动也平滑", "横向,左右,水平滚动", "SmoothScrollHorizontal");
        Row("smoothScroll.optionKey", null, "按住 Alt 时", "修饰键,快速滚动,精细滚动,滚慢", "SmoothScrollOptionAction");
        Row("smoothScroll.controlKey", null, "按住 Win 时", "修饰键,快速滚动,精细滚动,滚慢", "SmoothScrollControlAction");
        Row("smoothScroll.commandKey", null, "按住 Ctrl 时", "修饰键,滚轮缩放,平滑缩放,放大缩小,双指捏合,捏合缩放", "SmoothScrollCommandZooms");
        Row("smoothScroll.reverseVertical", null, "鼠标上下反向", "反向,滚动方向,自然滚动,滚轮反向");
        Row("smoothScroll.reverseHorizontal", null, "鼠标左右反向", "反向,横向");
        Row("smoothScroll.excluded", null, "在这些程序里停用", "停用,游戏,虚拟机,远程桌面,缩放,放大缩小");
        Row("smoothScroll.edges", null, "屏幕边上的滚轮", "边缘,左边,右边,上边,下边,亮度,音量,滚轮");
        // App 快捷键（插件，PLAN-v32，id 同 mac SettingsIndex appShortcuts.*）
        Row("appShortcuts.hold", null, "按住一个键叫出来", "按住,长按", "AppShortcutsHold");
        Row("appShortcuts.key", null, "按哪个键", "Ctrl,Alt,Shift,Win", "AppShortcutsHoldKey");
        Row("appShortcuts.delay", null, "按住多久", "多久", "AppShortcutsDelay");
        // 窗口切换器（插件，PLAN-v55，mac dockPreview.switcher*；行名里的 App 写成程序）
        Row("windowSwitcher.hotKeys", null, "切换窗口", "窗口切换,切换窗口,所有窗口,任务切换,Alt Tab,缩略图,这块屏幕,只列这块屏");
        Row("windowSwitcher.altTab", null, "换掉系统的 Alt+Tab", "Alt Tab,Alt+Tab,替换,切换器,接管,任务切换", "SwitcherReplacesAltTab");
        Row("windowSwitcher.look", "windows", "样式", "样式,缩略图,程序图标,标题,列表", "SwitcherLook");
        Row("windowSwitcher.merges", "windows", "同一个程序合成一格", "合并,分组,一个程序", "SwitcherMerges");
        Row("windowSwitcher.size", "windows", "大小", "大小,缩略图,自动,小,中,大", "SwitcherSize");
        Row("windowSwitcher.screen", "windows", "显示在", "屏幕,显示器,多屏,主屏幕,鼠标", "SwitcherScreen");
        Row("windowSwitcher.preview", "windows", "预览所选窗口", "预览,全尺寸,原来的位置", "SwitcherPreview");
        Row("windowSwitcher.release", "windows", "松开修饰键后", "松开,按住,保持开着", "SwitcherRelease");
        Row("windowSwitcher.order", "windows", "排序", "排序,分组,最近用过", "SwitcherOrder");
        Row("windowSwitcher.spaces", "windows", "别的桌面上的", "桌面,虚拟桌面,任务视图", "SwitcherSpaces");
        Row("windowSwitcher.screens", "windows", "别的屏幕上的", "屏幕,显示器,多屏", "SwitcherScreens");
        Row("windowSwitcher.tucked", "windows", "最小化的", "最小化,隐藏", "SwitcherTucked");
        // 「恢复默认」也清这份名单（同 mac、同 snippets.excluded）：提示上有「撤销」
        Row("windowSwitcher.excluded", "windows", "不列这些程序", "排除,不列,虚拟机,远程桌面,例外", "SwitcherExcludedApps");
        // 窗口布局（插件，PLAN-v55，id 同 mac SettingsIndex windowLayout.hotKeys）
        Row("windowLayout.hotKeys", null, "快捷键", "左半屏,右半屏,上半屏,下半屏,四分之一,三分之一,三分之二,最大化,居中,还原,换屏,分屏");
        // 刘海岛（插件，PLAN-v61；id 照 mac SettingsIndex island.*，「顶部胶囊」一组 2026-12-30 从通用页搬来，那几句叫法照旧认）
        Row("island.shape", null, "外形", "形态,刘海,胶囊,灵动岛,顶部胶囊,样式,外观", "IslandShape");
        Row("island.display", null, "显示在", "主显示器,所有显示器,外接显示器,多显示器,多屏,每块屏,显示器,没有刘海,假刘海", "IslandDisplay");
        Row("island.idleNotch", null, "空闲时也显示", "一直显示,常驻,常显,挡住,顶部胶囊,灵动岛,假刘海,黑色刘海,关闭刘海,关掉刘海", "IslandAlwaysShown");
        Row("island.notchClicks", null, "点刘海打开", "点击,打开,展开,误触", "IslandNotchClicks");
        Row("island.hoverExpands", null, "停在刘海上自动展开", "顶部胶囊,灵动岛,悬停,停上去,自动展开", "IslandHoverExpands");
        Row("island.hoverDelay", null, "停多久展开", "悬停,自动展开,多久", "IslandHoverDelay");
        Row("island.showsHistory", null, "列出最近的提示", "历史,通知,错过,最近", "IslandShowsHistory");
        Row("island.shelf", null, "文件暂存", "顶部胶囊,灵动岛,刘海,暂存,拖文件,文件架,附近共享,共享,临时存放,shelf", "IslandShelf");
        Row("island.actions", "actions", "快捷动作", "截图,录屏,录音,识字,排序,顺序,那一排", "IslandActionOrder", "IslandActionsOff");
        Row("island.recording", null, "录屏、录音的计时", "顶部胶囊,灵动岛,活动,录屏,录音,计时", "CapsuleRecording");
        Row("island.reminder", null, "一小时内的提醒倒数", "顶部胶囊,灵动岛,活动,提醒,倒数", "CapsuleReminder");
        Row("island.nowPlaying", "media", "在刘海上显示正在播放", "顶部胶囊,灵动岛,活动,音乐,歌,媒体,播放,封面,切歌", "CapsuleNowPlaying");
        Row("island.liveBars", "media", "跳动条跟着声音跳", "波形,频谱,节奏,音乐,动画", "IslandLiveBars");
        Row("island.lyrics", "media", "歌词", "歌词,唱到哪,逐句,桌面歌词,音乐", "IslandLyrics");
        Row("island.mediaColor", "media", "跳动条和进度条的颜色", "正在播放,封面,颜色", "CapsuleMediaColor");
        // PLAN-v33 插件；PLAN-v45 照 mac 2026-12-09「访达右键下一版」改成这几行（id 同 mac SettingsIndex：finderMenu.menu / items / icons /
        // compressSkip / trashAfterExtract；Windows 没有 folders、openWith、newFile 模板、keys）
        Row("finderMenu.menu", null, "资源管理器右键", "右键菜单,经典菜单,显示更多选项,子菜单,扩展,tar");
        Row("finderMenu.items", null, "右键菜单",
            "第一层,子菜单,收进,不显示,拷贝路径,复制路径,拷贝名称,图中文字,识字,翻译,钉图,钉到屏幕,移动到,复制到,压缩,解压,zip,7z,新建,文本文件,自定菜单,识别二维码,条形码,在旁边新建,终端写法,引号,不带扩展名,去掉扩展名",
            "FinderMenuNewFile", "FinderMenuCopyPath", "FinderMenuCopyName", "FinderMenuCopyText", "FinderMenuTranslateText", "FinderMenuPin",
            "FinderMenuTransfer", "FinderMenuCopyTo", "FinderMenuCompress", "FinderMenuExtract",
            "FinderMenuTopNewFile", "FinderMenuTopCopyPath", "FinderMenuTopCopyName", "FinderMenuTopCopyText", "FinderMenuTopTranslateText",
            "FinderMenuTopPin", "FinderMenuTopTransfer", "FinderMenuTopCopyTo", "FinderMenuTopCompress", "FinderMenuTopExtract",
            "FinderMenuScanCode", "FinderMenuNewBeside", "FinderMenuScripts", "FinderMenuTopScanCode", "FinderMenuTopNewBeside", "FinderMenuTopScripts",
            "FinderMenuCopyShellPath", "FinderMenuCopyStem", "FinderMenuTopCopyShellPath", "FinderMenuTopCopyStem");
        Row("finderMenu.icons", null, "菜单里显示图标", "图标,关闭图标,彩色,样式,统一,原生,系统菜单,对齐", "FinderMenuIcons");
        // 同 mac finderMenu.compressSkip：登记在页上「压缩为」下面「压缩时跳过 ›」那一行（子页里不登记，PLAN-v44 复查）
        Row("finderMenu.compressSkip", null, "压缩时跳过", "node_modules,.git,忽略,跳过,排除", "FinderCompressSkip");
        // PLAN-v69：登记在页上「自己的脚本」下面「管理脚本 ›」那一行
        Row("finderMenu.scripts", null, "管理脚本", "自己的脚本,自定义脚本,自定义菜单,自定义命令,python,命令,powershell,右键运行");
        Row("finderMenu.trashAfterExtract", A, "解压后把压缩包移到回收站", "解压,回收站,删除压缩包", "FinderTrashAfterExtract");
        // 用户会按自己的说法搜的动作：直接落到「关闭全部钉图」那一行（mac hotkeysPinsClose，PLAN-v65）
        Row("hotkeys.pinsClose", null, "关闭全部钉图", "取消钉图,取消全部钉图,取消所有钉图,关闭钉图,关闭所有钉图,一键关闭钉图,一键取消钉图,隐藏钉图,显示钉图");
        Row("hotkeys.shotTools", null, "截图时：标注工具", "截图,标注,放大镜标注,局部放大,聚光灯,打码");
        Row("hotkeys.shotOutput", null, "截图时：出图和操作",
            // 后半是用户找「截图翻译」「识字」那两行时会打的词：两行去掉了开关，搜它们落到这里改键（mac 0.12.1 同）
            "截图,钉图,长截图,识字,微调选区,像素微调,方向键,1像素,贴进应用,截图自动粘贴,截图翻译,截图工具栏,翻译按钮,提取文字,图上选字,盖回原图,原图翻译,覆盖,原位");
        // 自己加的（PLAN-v69，搜索词同 mac）。不登记设置键：「恢复默认」不清它们（同 mac 全部恢复默认）
        Row("hotkeys.custom", null, "自己加的", "自定义快捷键,应用快捷键,打开程序的快捷键,给程序设快捷键,打开应用,启动应用,命令快捷键,脚本快捷键,搜索快捷键");
        // 全屏游戏时停用快捷键（Windows 独有，mac「输密码时加按 ⌃」那个位置：截图时的两组和面板里的按键之间，单独一组）
        Row("hotkeys.fullscreen", null, "全屏游戏时停用快捷键", "全屏,游戏,演示,不响应,没反应", "HotKeyBlockFullscreen");
        Row("hotkeys.panels", null, "面板里的按键", "速查,恢复默认,全部恢复默认,还原快捷键");
        // 鼠标按键（PLAN-v56，搜索词同 mac）。不登记设置键：这台电脑自己的，「恢复默认」不该清掉它
        Row("hotkeys.mouse", null, "鼠标按键",
            "鼠标,中键,侧键,侧边键,鼠标键,按键,前进键,后退键,按键映射,鼠标按键映射,鼠标映射,侧键映射,改鼠标键,鼠标改键,鼠标侧键");
        Row("hotkeys.blocked", null, "在这些应用里停用", "停用,屏蔽,不响应,游戏,全屏");
        Row("about.autoCheck", null, "自动检查更新", "更新", "AutoCheckUpdates");
        Row("about.installOnQuit", null, "在后台下载新版本，退出时安装", "更新,下载", "UpdateInstallOnQuit");
        // 抢先体验（PLAN-v35 D5，id 和关键词同 mac SettingsIndex.aboutEarlyAccess）
        Row("about.earlyAccess", null, "抢先体验", "更新,预发布,测试版,beta", "UpdateEarlyAccess");

        return items;
    }
}
