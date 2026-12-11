// 设置项登记表（PLAN-v28 X3，照 mac Settings/SettingsIndex.swift，纯数据 + 匹配、排序的纯函数配单测）：设置里的每一行登记一项——
// 在哪一页、在页里哪儿（外面 / 推进去的子页 / 「高级」）、标题（和页面上那一行同一个字）、额外的搜索词、读写哪些设置（App 的 Settings 属性名）。
// - 侧栏搜索时最上面一组「设置项（N）」列对上的行（Matching），选一项就打开那一页 / 子页 / 高级、滚到那一行、描两秒强调色；
//   剪贴板面板、翻译浮窗这些地方的「设置…」也经它直达那一行。
// - 子页和「高级」最后一行的「恢复默认」只管登记在那里的设置（ResetKeys）；会当场删数据的上限和功能开关不管。
// - 视图上每一行调 Anchor("<id>", …)；单测读 App 的源码，查每一项都挂了、只挂了一次（SettingsIndexTests）。
// - 启动器里也搜得到（PLAN-v41 R209，mac 036e71c2 可发现性 S3）：两个字起、最多 3 行，排在全部结果最后（LauncherRows），Enter 落到那一行。
// - 搜索在原来三档后面多两档（PLAN-v41 R209，mac f0c40a27 S2）：照启动器的匹配（几个词、拼音、首字母、中文界面里打英文），
//   和不打空格的中文按顺序出现在标题里（「菜单图标」→「在菜单栏显示图标」）。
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
    };

    /// <summary>
    /// 推进去的子页（「高级」另算，见 <see cref="Advanced"/>）。功能、插件、应用、网页搜索、命令和别名、怎么写脚本是原来就有的；
    /// 同步、备份与导出导入、截图历史、查词与朗读、翻译历史、屏幕边缘是 PLAN-v28 X2 新的。
    /// </summary>
    public static readonly IReadOnlyList<SettingsSubpage> Subpages = new[]
    {
        new SettingsSubpage("general", "features", "功能"),
        new SettingsSubpage("general", "sync", "同步"),
        new SettingsSubpage("general", "backup", "备份与导出导入"),
        new SettingsSubpage("screenshot", "history", "截图历史"),
        new SettingsSubpage("translate", "lookup", "查词与朗读"),
        new SettingsSubpage("translate", "history", "翻译历史"),
        new SettingsSubpage("launcher", "apps", "应用"),
        new SettingsSubpage("launcher", "web", "网页搜索与快捷链接"),
        new SettingsSubpage("launcher", "scripts", "脚本命令"),
        new SettingsSubpage("launcher", "script-guide", "怎么写脚本"),
        new SettingsSubpage("launcher", "commands", "命令和别名"),
        new SettingsSubpage("notes", "deck", "屏幕边缘"),
        // PLAN-v29 M1（mac 在 通用 › 菜单栏，Windows 没有菜单栏那一组，§5 第 2 条）
        new SettingsSubpage("general", "home", "主界面"),
        // PLAN-v45（mac ExternalNoticesPage：通用「提示」最下面推进去）
        new SettingsSubpage("general", "external", "其他 App 发来的提示"),
        // PLAN-v33（mac CompressSkipPage：从「压缩和解压」推进去）
        new SettingsSubpage("finderMenu", "skip", "压缩时跳过"),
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

    /// <summary>登记的全部行（顺序 = 页面上的先后；搜索同一档里按它排）。</summary>
    public static readonly IReadOnlyList<SettingsItem> Items = Build();

    private static readonly Dictionary<string, SettingsItem> ById = Items.ToDictionary(item => item.Id, StringComparer.Ordinal);

    /// <summary>每项认的词算一次就够（每打一个字都要扫一遍全部）。</summary>
    private static readonly Dictionary<string, List<string>> WordsById = Items.ToDictionary(item => item.Id, item => ComputeWords(item).ToList(), StringComparer.Ordinal);

    private static readonly Dictionary<string, List<string>> PageWordsById = Items
        .GroupBy(item => item.Page)
        .ToDictionary(group => group.Key, group => group.SelectMany(item => WordsById[item.Id].Prepend(item.Title)).Distinct().ToList(), StringComparer.Ordinal);

    public static SettingsItem? Find(string id) => ById.GetValueOrDefault(id);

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
        => sub == Advanced ? T("高级") : T(Subpage(page, sub)?.Title ?? sub);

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
    /// 搜索中英都认（PLAN-v37 C，mac SettingsItem.titles）：标题、搜索词都拿当前语言、中文原文、英文三种说法去对。
    /// </summary>
    public static int? Rank(SettingsItem item, string query)
    {
        var text = query.Trim();
        if (text.Length == 0)
        {
            return null;
        }

        var titles = L10n.SearchForms(item.Title);
        if (titles.Any(title => title.StartsWith(text, StringComparison.CurrentCultureIgnoreCase)))
        {
            return 0;
        }

        if (titles.Any(title => title.Contains(text, StringComparison.CurrentCultureIgnoreCase)))
        {
            return 1;
        }

        if (Words(item).SelectMany(word => L10n.SearchForms(word))
            .Any(word => word.Contains(text, StringComparison.CurrentCultureIgnoreCase)))
        {
            return 2;
        }

        if (Loosely(item, text))
        {
            return 3;
        }

        return AppearsInOrder(text, titles) ? 4 : null;
    }

    /// <summary>
    /// 第 3 档：启动器的打分。只是某个名字中间夹着它（40 分）的，要带汉字或者至少 4 个字母才算——拼音是连写的全拼，「ai」「an」「ji」
    /// 这种两三个字母夹在几十行的拼音中间，侧栏会列出几乎所有页（mac 评审实测「an」多 163 行）；拼音开头、词的开头、首字母（≥ 50 分）照算。
    /// </summary>
    private static bool Loosely(SettingsItem item, string query)
    {
        if (!LauncherMatch.IsLongEnough(query))
        {
            return false;
        }

        var score = LauncherMatch.Score(query, Probe(item));
        return score >= 50 || (score > 0 && (query.Any(Pinyin.IsHan) || query.Count(character => !char.IsWhiteSpace(character)) >= 4));
    }

    /// <summary>
    /// 中文的字按顺序出现在某个标题里，中间能隔着别的字（「菜单图标」→「在菜单栏显示图标」）：用户照自己的说法打、不打空格。
    /// 3 个字起，一两个字按顺序认会搜出一大片；不带汉字的不认（英文交给拼音和首字母那一档）；夹着英文的不分大小写。
    /// </summary>
    public static bool AppearsInOrder(string query, IEnumerable<string> titles)
    {
        var wanted = LauncherMatch.Fold(query).Where(character => !char.IsWhiteSpace(character)).ToArray();
        if (wanted.Length < 3 || !query.Any(Pinyin.IsHan))
        {
            return false;
        }

        foreach (var title in titles)
        {
            var next = 0;
            foreach (var character in LauncherMatch.Fold(title))
            {
                if (character == wanted[next] && ++next == wanted.Length)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// 第 3 档拿来比的（同启动器 LauncherMatch.SearchTerms）：标题的当前语言、中文、英文、全拼，搜索词（两种语言）和首字母。
    /// 界面语言要重新打开才换，每项按语言各算一次（单测里会切英文）；启动器在后台线程也会搜，用并发字典。
    /// </summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(bool English, string Id), LauncherItem> Probes = new();

    private static LauncherItem Probe(SettingsItem item)
        => Probes.GetOrAdd((L10n.IsEnglish, item.Id), _ =>
        {
            var (names, initials) = LauncherMatch.SearchTerms(
                T(item.Title), item.Title, L10n.Has(item.Title) ? L10n.InEnglish(item.Title) : null,
                Words(item).SelectMany(word => L10n.SearchForms(word)).Distinct().ToList());
            return new LauncherItem { Names = names, Initials = initials };
        });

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
        var text = query.Trim();
        if (text.Length == 0)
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
        Row("general.login", null, "登录时自动打开", "开机,登录,自启,启动");
        // 「提示」一组（PLAN-v29 G1，mac a200851e）：「提示显示在」从高级挪来，另三行 id 同 mac
        // 「关闭刘海 / 关掉刘海」（PLAN-v41 复查 A10，mac f0c40a27 加在刘海岛页）：Windows 没有刘海岛页，对应的是「提示显示在」和顶部胶囊那三个开关
        Row("general.notice", null, "提示显示在", "提示,轻提示,通知,灵动岛,刘海,顶部,底部,关闭刘海,关掉刘海", "NoticePosition");
        Row("general.noticeLength", null, "提示停多久", "提示,轻提示,停留,多久", "NoticeLength");
        Row("general.hidesInFullScreen", null, "全屏时藏起来", "全屏,提示,游戏,视频", "NoticeHidesInFullScreen");
        Row("general.hidesFromCapture", null, "截图、录屏时藏起来", "截图,录屏,提示,共享屏幕", "NoticeHidesFromCapture");
        // 其他 App 发来的提示（PLAN-v45，id 和搜索词同 mac；设置是这台电脑自己的，不登记设置键）
        Row("general.externalNotices", "external", "接收其他 App 发来的提示", "外部推送,推送,通知,脚本,AI,命令行,kittytools,网址,url scheme,钩子,hooks");
        Row("general.externalSound", "external", "提示音", "声音,铃声,sound,外部推送");
        Row("general.externalFormat", "external", "怎么发", "网址,格式,例子,notify,url scheme,start");
        // 「顶部胶囊」一组（PLAN-v34；mac 是 island.nowPlaying / island.mediaColor，这里的页按 id 前缀认，归通用页）
        Row("general.capsuleRecording", null, "录屏、录音的计时", "顶部胶囊,灵动岛,刘海,活动,录屏,录音,计时,关闭刘海,关掉刘海", "CapsuleRecording");
        Row("general.capsuleReminder", null, "一小时内的提醒倒数", "顶部胶囊,灵动岛,刘海,活动,提醒,倒数,关闭刘海,关掉刘海", "CapsuleReminder");
        Row("general.capsuleNowPlaying", null, "正在播放", "顶部胶囊,灵动岛,刘海,活动,音乐,歌,媒体,播放,关闭刘海,关掉刘海", "CapsuleNowPlaying");
        Row("general.capsuleMediaColor", null, "跳动条和进度条的颜色", "顶部胶囊,正在播放,封面,颜色", "CapsuleMediaColor");
        Row("general.capsuleHoverExpands", null, "停在胶囊上自动展开", "顶部胶囊,灵动岛,刘海,悬停,停上去,自动展开", "IslandHoverExpands");
        Row("general.capsuleHoverDelay", null, "停多久展开", "顶部胶囊,悬停,自动展开,多久", "IslandHoverDelay");
        Row("general.microphone", null, "麦克风", "权限,授权,隐私");
        Row("general.sync", "sync", "在几台电脑之间同步", "OneDrive,云盘,WebDAV,服务器,多台,几台,另一台,同步文件夹");
        Row("general.syncSettings", "sync", "设置与快捷键", "同步设置,同步快捷键");
        Row("general.syncPeers", "sync", "其他电脑", "同步,另一台,电脑");
        Row("general.transfer", "backup", "设置与数据", "导出,导入,迁移,换电脑,配置");
        Row("general.backup", "backup", "每天自动备份", "备份");
        Row("general.restore", "backup", "已有的备份", "从备份恢复,恢复");
        Row("general.mirror", "backup", "另存一份到", "备份,文件夹,OneDrive");
        Row("general.uninstall", null, "从这台电脑移除 Kitty Tools…", "卸载,移除,删除");
        Row("general.squeeze", A, "呼出面板时挤压弹开", "挤压,弹开,动画,动效", "PanelSqueezeEntrance");
        Row("general.dataFolder", A, "数据目录", "数据,资源管理器,文件夹,目录");
        // 主界面（PLAN-v29 M1 M2，mac general.homeGrouped / homeTiles；「主界面的图标」单色 / 彩色 mac d59f21eb 删了，图标一律家族色的色块）
        Row("general.homeGrouped", "home", "按功能分组", "主界面,分组,分节", "HomeGrouped");
        // 放进主界面的命令是用户自己攒的：不登记 HomeCommands（「恢复默认」不该清掉它，PLAN-v45 R247，mac 5e563b04 U2）
        Row("general.homeTiles", "home", "主界面里的格子", "主界面,隐藏,排序,顺序,左键,托盘,命令,端口,IP", "HomeOrder", "HomeHidden");

        // 剪贴板
        Row("clipboard.retention", null, "保留普通历史", "历史,天数,保留,永久", "ClipboardRetentionDays");
        Row("clipboard.imageBudget", null, "图片最多占用", "图片,占用,空间", "ClipboardImageBudgetMB");
        Row("clipboard.imageUsage", null, "图片当前占用", "占用");
        // issue #66，Windows 独有；这台电脑自己的设置，不登记键（不跟着恢复默认，外面的行本来也没有恢复默认）
        Row("clipboard.winV", null, "用 Win+V 打开剪贴板", "Win+V,系统剪贴板,剪贴板历史,快捷键,接管,替代");
        // PLAN-v39（mac clipboard.style，issue #88）：外面那一页最上面一行
        Row("clipboard.style", null, "面板样式", "样式,卡片,横排,底部,列表,面板样式,一屏显示更多", "ClipboardStyle");
        Row("clipboard.pasteOnClick", null, "单击条目直接粘贴", "单击,双击,点击,粘贴", "ClipboardPasteOnClick");
        Row("clipboard.pastePlain", null, "默认粘贴为纯文本", "纯文本,格式", "ClipboardPastePlain");
        Row("clipboard.blockSensitive", null, "不记录疑似密钥和银行卡号", "密钥,银行卡,密码,敏感,隐私", "ClipboardBlockSensitive");
        Row("clipboard.autoClear", null, "自动清空普通历史", "清空,退出,锁屏,定时清空,自动删除,清空历史", "ClipboardClearOnQuit", "ClipboardClearOnLock");
        Row("clipboard.clearNow", null, "立即清空普通历史…", "清空,清空历史,一键清空,全部删除");
        Row("clipboard.excludedApps", null, "不记录这些应用里的复制", "排除,不记录,应用,程序");
        // PLAN-v29 C5（mac 89a2c699）：「显示透镜」改名，「透镜」留在搜索词里
        Row("clipboard.lens", A, "选中时原地展开预览", "透镜,预览", "ClipboardShowLens");
        Row("clipboard.imageRows", A, "列表里直接显示图片", "图片,缩略图,预览,大图", "ClipboardImageRows");
        Row("clipboard.linkPreview", A, "链接显示网页标题和图片", "链接,网页,标题", "LinkPreviews");
        Row("clipboard.panelPosition", A, "面板位置", "位置,跟随鼠标,上次位置,屏幕上方", "ClipboardPanelPosition");
        Row("clipboard.panelSize", A, "面板大小", "宽度,行数,恢复默认大小");
        Row("clipboard.ocr", A, "识别图片中的文字，用于搜索", "识别,文字,OCR", "ClipboardImageOcr");

        // 片段（PLAN-v29 C1，mac 0.10.6 从剪贴板页挪过来，id 同 mac；键照旧）
        Row("snippets.expand", null, "打关键词展开片段", "片段,关键词,展开,自动展开,缩写,文本扩展,文字替换", "ClipboardSnippetExpand");
        // PLAN-v30 §1（mac snippets.excluded，「高级」里）：片段自己的「不展开」名单；恢复默认管它（同 mac，有「撤销」）
        Row("snippets.excluded", A, "在这些应用里不展开片段", "不展开,密码管理器,终端,排除", "ClipboardSnippetExcluded");

        // 启动器
        Row("launcher.frequent", null, "空搜索框里列出常用", "常用,最近,使用记录,收藏", "LauncherShowsFrequent");
        Row("launcher.browsers", null, "浏览器书签与历史", "书签,浏览历史,浏览器,Edge,Chrome,Firefox,Brave");
        Row("launcher.fileSearch", null, "建了索引的位置", "文件,文件搜索,搜文件,找文件,open,find,索引,Windows 搜索,默认搜文件,直接搜文件,空格开头");
        Row("launcher.everything", null, "装了 Everything 并且它在运行时用它搜", "Everything,文件搜索", "LauncherUseEverything");
        Row("launcher.apps", null, "应用", "别名,应用别名,便携,隐藏的应用,应用文件夹");
        Row("launcher.webSearch", null, "网页搜索与快捷链接", "搜索,引擎,快捷链接,关键词,兜底");
        Row("launcher.scripts", null, "脚本命令", "脚本,AI,新建脚本,导入,工作流,workflow,自动化,Automation");
        Row("launcher.scriptsEnabled", "scripts", "启用脚本命令", "脚本", "LauncherScripts");
        Row("launcher.commands", null, "命令和别名", "命令,别名,系统命令");
        Row("launcher.keys", null, "启动器里的按键", "按键,速查");
        Row("launcher.romanInput", A, "呼出时切到英文输入法", "英文,输入法", "LauncherRomanInput");
        Row("launcher.panelPosition", A, "面板位置", "位置,跟随鼠标,上次位置,屏幕上方", "LauncherPanelPosition");
        Row("launcher.panelSize", A, "面板大小", "宽度,行数,恢复默认大小");
        Row("launcher.clearUsage", A, "使用记录", "清空使用记录,清空,常用");

        // 翻译
        Row("translate.first", null, "第一语言", "语言", "TranslateFirstLanguage");
        Row("translate.second", null, "第二语言", "语言", "TranslateSecondLanguage");
        Row("translate.services", null, "翻译服务", "服务,密钥,智谱,OpenAI,Anthropic,DeepL,Google,百度,有道,微软,火山,腾讯,AI,模型");
        Row("translate.copyToTranslate", null, "复制即译", "复制,连按两下,Ctrl+C,两次复制", "CopyTranslate", "TranslateCopyTwice");
        Row("translate.autoCopy", null, "自动复制译文", "自动复制", "TranslateAutoCopy");
        Row("translate.panelPosition", null, "浮窗位置", "位置,鼠标,屏幕上方", "TranslateWindowPosition");
        // PLAN-v41 R209（mac f0c40a27 可发现性 L1）：从「高级」挪到外面「行为」，盖回那一行改成两项的选单「截图翻译」；搜索词补 issue #74 的说法
        Row("translate.overlay", null, "截图翻译",
            "截图翻译,盖回,盖回原图,原图,原图翻译,覆盖,原位,原处,贴回,就地,浮窗,在浮窗里看,Overlay,On the Image,In Place", "TranslateScreenshotOverlay");
        Row("translate.copyRecognized", null, "截图翻译时复制识别出的原文", "截图翻译,原文,复制原文,识别", "TranslateCopyRecognized");
        Row("translate.keys", null, "翻译浮窗里的按键", "按键,速查");
        Row("translate.wordMode", "lookup", "查单个词时大模型按词典回答", "查词,词典,单词,音标,例句", "TranslateWordLookup");
        Row("translate.pronunciation", "lookup", "英文单词发音", "发音,真人发音,美音,英音,有道", "TranslateWordRecording", "TranslateWordAccent");
        Row("translate.speechSpeed", "lookup", "朗读速度", "朗读,速度,喇叭", "TranslateSpeechSpeed");
        Row("translate.history", "history", "记录翻译历史", "历史", "TranslateHistoryEnabled");
        Row("translate.historyLimit", "history", "历史最多保留", "历史,条数", "TranslateHistoryLimit");
        Row("translate.historyExport", "history", "导出和清空", "导出,CSV,Anki,清空,生词本,历史,清空历史");
        Row("translate.fontScale", A, "译文字号", "字号,大小", "TranslateFontScale");
        Row("translate.panelSize", A, "面板大小", "宽度,恢复默认大小");
        Row("translate.removeNewlines", A, "翻译前把同一段里的换行接起来", "换行,PDF", "TranslateJoinLines");

        // 截图
        Row("screenshot.saveFolder", null, "快速保存到", "保存,存储,目录,文件夹");
        Row("screenshot.copyAs", null, "截图拷贝为", "拷贝,复制,文件,PNG,对拷线,远程", "ScreenshotCopyAs");
        Row("screenshot.corners", null, "截图圆角", "圆角,直角", "ScreenshotCornerRadius");
        Row("screenshot.placement", null, "截完图放哪", "缩略图,角落,晾衣绳", "ShotPlacement");
        Row("screenshot.shutter", null, "截图时播放快门声", "快门,声音", "ScreenshotShutterSound");
        Row("screenshot.history", "history", "保留截图历史", "历史", "ShotHistory");
        Row("screenshot.historyDays", "history", "保留", "天数,保留多久", "ShotHistoryDays");
        Row("screenshot.historySize", "history", "最多占用", "占用,空间", "ShotHistoryMegabytes");
        Row("screenshot.historyOpen", "history", "打开或清空截图历史", "打开,清空,现在清空,清空历史,一键清空");
        Row("screenshot.keys", null, "框选、标注、长截图和录屏的按键", "按键,速查");
        Row("screenshot.editKeys", null, "改按键", "快捷键,改键");
        Row("screenshot.jpeg", A, "存成 JPG", "JPG,JPEG,格式,文件大小,压缩", "ScreenshotSavesJpeg");
        Row("screenshot.oneX", A, "高缩放的屏按 100% 大小存", "100%,一倍,缩小,尺寸,分辨率,文件大小,高分屏", "ScreenshotSavesOneX");
        Row("screenshot.cursor", A, "截图带上鼠标指针", "指针,鼠标指针,光标", "ScreenshotCursor");
        Row("screenshot.hideDesktop", A, "截图、录屏时隐藏桌面图标", "桌面图标,隐藏", "CaptureHideDesktopIcons");
        Row("screenshot.windowShadow", A, "窗口截图带阴影", "阴影,窗口", "ScreenshotWindowShadow");
        Row("screenshot.delay", A, "延时截图等几秒", "延时,倒数", "ScreenshotDelay");
        Row("screenshot.hint", A, "框选时显示操作提示", "提示", "ScreenshotShowsHint");
        Row("screenshot.loupe", A, "框选时的放大镜", "放大镜,取色,色值", "ScreenshotLoupe");
        Row("screenshot.toolbar", A, "工具栏位置", "工具栏,靠右,居中,录制条", "ScreenshotToolbarAlign");
        Row("screenshot.keepsColors", A, "框选时保持屏幕原色", "原色,压暗,取色", "ScreenshotKeepsColors");
        Row("screenshot.elements", A, "悬停时识别", "元素,识别,悬停,网页,浏览器", "ScreenshotFindsElements", "ScreenshotFindsWebElements");
        Row("screenshot.pinText", A, "钉图上的字可以直接选", "钉图,选字", "PinSelectsText");
        Row("screenshot.joinLines", A, "识字后把同一段里的换行接起来", "识字,换行,二维码,条码", "OcrJoinLines");

        // 录制
        Row("record.saveFolder", null, "保存到", "保存,文件夹");
        Row("record.sharpness", null, "清晰度", "分辨率,画质,文件大小", "RecordSharpness");
        Row("record.countdown", null, "开始前倒数", "倒数", "RecordCountdown");
        Row("record.cursor", null, "显示光标", "光标,指针", "RecordCursor");
        Row("record.systemSound", null, "系统声音", "声音,录屏", "RecordSystemSound");
        Row("record.microphone", null, "麦克风", "录屏,声音", "RecordMicrophone");
        Row("record.microphoneDevice", null, "录哪个麦克风", "麦克风,输入,设备,录音,耳机,话筒");
        Row("record.audioSource", null, "来源", "录音,系统声音,麦克风,来源", "AudioSource");
        Row("record.keys", null, "录屏和录音的按键", "按键,速查");
        Row("record.frameRate", A, "帧率", "fps", "RecordFps");
        Row("record.clicks", A, "显示点按", "点按,鼠标", "RecordClicks");
        Row("record.keysShown", A, "显示按键", "按键,胶囊", "RecordKeys");
        Row("record.keysMode", A, "显示按键时", "只显示快捷键", "RecordKeysShortcutsOnly");
        Row("record.hideDesktop", A, "截图、录屏时隐藏桌面图标", "桌面图标,隐藏", "CaptureHideDesktopIcons");
        Row("record.startsImmediately", A, "按快捷键后立即开始录音", "立即开始,控制条", "RecordInstantStart");

        // 便签
        Row("notes.fontSize", null, "正文字号", "字号,字体大小", "NotesFontSize");
        Row("notes.lineSpacing", null, "行距", "行高,间距", "NotesLineSpacing");
        Row("notes.markdown", null, "Markdown 样式", "Markdown,粗体,斜体,链接,代码块", "NotesMarkdown");
        Row("notes.openAll", null, "打开全部便签…", "全部便签,归档,最近删除");
        Row("notes.deckEnabled", "deck", "在屏幕边缘显示便签", "屏幕边缘,边缘,药丸,标签", "NotesDeckEnabled");
        Row("notes.deckEdge", "deck", "位置", "左边,右边,换边", "NotesDeckEdge");
        Row("notes.deckDisplay", "deck", "显示器", "屏幕,主显示器,所有显示器");
        Row("notes.deckStyle", "deck", "样式", "标签,色块", "NotesDeckStyle");
        Row("notes.deckSize", "deck", "大小", "药丸", "NotesDeckSize");
        Row("notes.deckSense", "deck", "感应范围", "感应,鼠标", "NotesDeckSense");
        Row("notes.deckAlwaysFanned", "deck", "一直展开", "展开", "NotesDeckAlwaysFanned");
        Row("notes.deckHidesPill", "deck", "不显示药丸", "药丸", "NotesDeckHidesPill");
        Row("notes.deckPreview", "deck", "悬停预览", "预览", "NotesDeckPreview");
        Row("notes.deckOpensOnHover", "deck", "悬停即打开", "悬停", "NotesDeckOpensOnHover");
        Row("notes.deckOverFullScreen", "deck", "盖在全屏程序上", "全屏", "NotesDeckOverFullScreen");
        Row("notes.deckNoteSize", "deck", "便签大小", "大小", "NotesDeckNoteSize");
        Row("notes.export", null, "导出为 Markdown", "导出,备份,Markdown");
        Row("notes.import", null, "从 Markdown 导入", "导入,Markdown");
        Row("notes.keys", null, "便签的按键", "按键,速查");

        // 不重排的页（PLAN-v28 §1.8）：行不挪，登记进搜索
        Row("reminders.list", null, "提醒", "定时,闹钟,喝水,休息,每天,每周,工作日,间隔");
        Row("reminders.snooze", null, "「稍后」推多久", "稍后,推迟", "RemindersSnoozeMinutes");
        // PLAN-v45 块 7 复查（mac reminders.focus + reminders.calls 合成一行，Windows 没有专注模式；搜索词同 mac search.reminders.calls）
        Row("reminders.calls", null, "开会、通话时，到点的提醒", "开会,通话,会议,麦克风,勿扰,专注,meeting,call,microphone,do not disturb",
            "RemindersDuringFocus", "RemindersDuringCalls");
        Row("statusScreen.list", null, "状态", "告示,清洁,擦屏幕,请勿触碰,马上回来");
        Row("statusScreen.entersFirst", null, "按快捷键直接进入排在最前面的状态", "进入,快捷键", "StatusScreenHotKeyEntersFirst");
        Row("statusScreen.animations", null, "告示上的动画", "动画,表情", "StatusScreenAnimations");
        // PLAN-v45 R247（mac 5e563b04 U10 statusEmojiDownloads）：状态屏页「动画」那一行；提醒页同一个设置不挂锚
        Row("statusScreen.emojiDownloads", null, "自动下载动画表情", "表情,下载,联网,动画,缩略图,network,thumbnail", "EmojiPackDownloads");
        Row("statusScreen.exitHint", null, "有人碰键盘或鼠标时显示怎么退出", "退出,Esc", "StatusScreenExitHint");
        Row("keepAwake.now", null, "保持唤醒", "awake,防息屏,防止睡眠,不睡眠,咖啡因");
        Row("keepAwake.display", null, "屏幕也不熄", "屏幕,熄屏", "KeepAwakeDisplay");
        Row("keepAwake.schedule", null, "按时段自动保持唤醒", "定时,时段,工作日,全天");
        // PLAN-v45（mac keepAwake.apps）：用户自己攒的名单，不登记键（「恢复默认」不该清掉它）
        Row("keepAwake.apps", null, "这些 App 开着时", "App,应用,程序,自动,开着,application,open,running");
        // PLAN-v31 插件（id 同 mac SettingsIndex：bluetoothSnooze.*、smoothScroll.*）；反向、边上的滚轮、停用名单不进恢复默认（同 mac resetKeys 只管两条滑块）
        Row("bluetoothSnooze.lidOnly", null, "只在合上盖子时关", "合盖,盖子", "BluetoothSnoozeLidOnly");
        Row("bluetoothSnooze.reopen", null, "醒来时重新打开蓝牙", "唤醒", "BluetoothSnoozeReopen");
        Row("smoothScroll.strength", null, "平滑程度", "平滑,惯性", "SmoothScrollStrength");
        Row("smoothScroll.distance", null, "滚动距离", "速度,距离", "SmoothScrollSpeed");
        Row("smoothScroll.reverseVertical", null, "鼠标上下反向", "反向,滚动方向");
        Row("smoothScroll.reverseHorizontal", null, "鼠标左右反向", "反向,横向");
        Row("smoothScroll.excluded", null, "在这些程序里停用", "停用,游戏,虚拟机,远程桌面,缩放,放大缩小");
        Row("smoothScroll.edges", null, "屏幕边上的滚轮", "边缘,左边,右边,上边,下边,亮度,音量,滚轮");
        // App 快捷键（插件，PLAN-v32，id 同 mac SettingsIndex appShortcuts.*）
        Row("appShortcuts.hold", null, "按住一个键叫出来", "按住,长按", "AppShortcutsHold");
        Row("appShortcuts.key", null, "按哪个键", "Ctrl,Alt,Shift,Win", "AppShortcutsHoldKey");
        Row("appShortcuts.delay", null, "按住多久", "多久", "AppShortcutsDelay");
        // PLAN-v33 插件；PLAN-v45 照 mac 2026-12-09「访达右键下一版」改成这几行（id 同 mac SettingsIndex：finderMenu.menu / items / icons /
        // trashAfterExtract；压缩时跳过是推进去的子页，id 照旧 finderMenu.skip；Windows 没有 folders、openWith、newFile 模板、keys）
        Row("finderMenu.menu", null, "资源管理器右键", "右键菜单,经典菜单,显示更多选项,子菜单,tar");
        Row("finderMenu.items", null, "右键菜单",
            "第一层,子菜单,收进,不显示,拷贝路径,复制路径,拷贝名称,图中文字,识字,翻译,钉图,钉到屏幕,移动到,复制到,压缩,解压,zip,7z,新建,文本文件,自定菜单",
            "FinderMenuNewFile", "FinderMenuCopyPath", "FinderMenuCopyName", "FinderMenuCopyText", "FinderMenuTranslateText", "FinderMenuPin",
            "FinderMenuTransfer", "FinderMenuCopyTo", "FinderMenuCompress", "FinderMenuExtract",
            "FinderMenuTopNewFile", "FinderMenuTopCopyPath", "FinderMenuTopCopyName", "FinderMenuTopCopyText", "FinderMenuTopTranslateText",
            "FinderMenuTopPin", "FinderMenuTopTransfer", "FinderMenuTopCopyTo", "FinderMenuTopCompress", "FinderMenuTopExtract");
        Row("finderMenu.icons", null, "菜单里显示图标", "图标,关闭图标,彩色,样式,统一,原生,系统菜单,对齐", "FinderMenuIcons");
        Row("finderMenu.skip", "skip", "压缩时跳过", "跳过,排除,node_modules,.git,忽略", "FinderCompressSkip");
        Row("finderMenu.trashAfterExtract", A, "解压后把压缩包移到回收站", "解压,回收站,删除压缩包", "FinderTrashAfterExtract");
        Row("hotkeys.shotTools", null, "截图时：标注工具", "截图,标注");
        Row("hotkeys.shotOutput", null, "截图时：出图和操作", "截图,钉图,长截图,识字");
        Row("hotkeys.panels", null, "面板里的按键", "速查,恢复默认,全部恢复默认,还原快捷键");
        Row("hotkeys.blocked", null, "在这些应用里停用", "停用,屏蔽,不响应,游戏,全屏");
        Row("about.autoCheck", null, "自动检查更新", "更新", "AutoCheckUpdates");
        Row("about.installOnQuit", null, "在后台下载新版本，退出时安装", "更新,下载", "UpdateInstallOnQuit");
        // 抢先体验（PLAN-v35 D5，id 和关键词同 mac SettingsIndex.aboutEarlyAccess）
        Row("about.earlyAccess", null, "抢先体验", "更新,预发布,测试版,beta", "UpdateEarlyAccess");

        return items;
    }
}
